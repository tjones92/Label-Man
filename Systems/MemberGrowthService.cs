using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Phase 5 of SimTools/BandMemberSimulationDirective.md (§4.10, §4.11): growth, decline and personality drift.
/// <para>
/// <b>Closed form.</b> Work adds to <see cref="Musician.effectiveHours"/> (additive, so chunking a year can't change
/// the sum); each axis is then RECOMPUTED from state, never accumulated:
/// <c>axis = formation + (ceiling - formation) x (1 - exp(-effectiveHours / H)) - decline(age, road, substance)</c>.
/// There is no gig simulation for AI acts, so a year's hours come from the act's state (§4.10's work proxy): an
/// unsigned working act plays the rooms of its scene most nights (the Hamburg case), a signed act tours on its chart
/// evidence and cuts sessions per release, a held act is idle. Plasticity falls with age, so work moves the young.
/// </para>
/// <para>
/// <b>Shadow first</b> (<c>--shadow-musician-growth</c>): hours accrue and the grown values are computed and logged,
/// but nothing live is written. <b>Live</b> (<c>--enable-musician-growth</c>) writes the axes, re-anchors
/// <see cref="Musician.technicalSkill"/> on the primary axis, drifts personality within +/-.2 of the generated values,
/// and re-derives the act's stats and disposition.
/// </para>
/// </summary>
public static class MemberGrowthService {
	/// <summary>Effective hours for ~63% of a person's headroom. Hamburg was ~3,000 stage hours over two years.</summary>
	public const float HoursScale = 3000f;
	public const float ClubRoomHours = 900f, OtherRoomHours = 450f, RoadHoursAtFullLoad = 900f, SessionHoursPerRelease = 40f;
	public const float RehearsalHours = 150f;
	public const float KindResidency = 1.0f, KindRoad = 0.65f, KindSession = 0.45f, KindRehearsal = 0.35f;
	/// <summary>Effective hours for ~63% of the headroom in stagecraft and in studio craft (LiveTouringDirective §3.1).</summary>
	public const float StageHoursScale = 2000f, StudioHoursScale = 600f;

	// Decline (§4.10): voices fade after the mid-thirties, faster for road-worn ones; hands after fifty; creativity
	// peaks around thirty.
	public const float VocalDeclinePerYear = 0.006f, VocalDeclineStartAge = 34f;
	public const float InstrumentalDeclinePerYear = 0.004f, InstrumentalDeclineStartAge = 50f;
	public const float CreativityDeclinePerYear = 0.004f, CreativityDeclineStartAge = 32f, CreativityDeclineCap = 0.06f;

	// Personality drift (§4.11): bounded, annual, from state.
	public const float DriftBound = 0.20f, DriftRate = 0.25f;
	public const float EgoFromFame = 0.60f, LoyaltyPerTenureYear = 0.01f, TemperamentPerRoadYear = 0.02f, ReliabilityPerSubstance = 0.30f;
	/// <summary>A trait move past this re-derives the act's disposition.</summary>
	public const float DispositionStep = 0.05f;

	public sealed class GrowthRow {
		public float hours, weightedHours, technicalNow, technicalGrown, vocalPowerGrown, vocalControlGrown, instrumentalGrown, creativityGrown;
		internal float rawTechnicalShift, rawCreativityShift; // grown minus formation, before the population centring
	}

	// ---- population centring (sized on bms5-obs-1001, §14) -------------------------------------------------
	// Growth makes the young better than the field; it must not make the field better than it was. Unchecked, the
	// shadow's mean grown-minus-live skill rose +.0055 then +.011 a year (act base quality +.003, +.006). So each
	// pass takes the population's mean shift from formation and every live value is written relative to it: who
	// grew is unchanged, the average is held. Live writes wait for the end of the pass so the centre is this
	// year's, not last year's.
	private static float technicalCentre, creativityCentre;
	private static double passTechnicalShift, passCreativityShift;
	private static int passCount;
	private static readonly List<(SimulatedArtist Act, Musician Person, GrowthRow Row, int Year)> pendingWrites = new();

	public static float TechnicalCentre => technicalCentre;
	public static float CreativityCentre => creativityCentre;

	public static void RestoreCentres(float technical, float creativity) { technicalCentre = technical; creativityCentre = creativity; }

	// Stagecraft and studio craft are centred over AI acts only, and only once they grow (--ai-live-growth).
	private static float stageCentre, studioCentre;
	private static double passStageShift, passStudioShift;
	private static int passCraftCount;
	public static float StageCentre => stageCentre;
	public static float StudioCentre => studioCentre;
	public static void RestoreCraftCentres(float stage, float studio) { stageCentre = stage; studioCentre = studio; }

	// ---- writers who get better (--writer-growth, LiveTouringDirective §3.9) ---------------------------------------
	/// <summary>Lessons for ~63% of a writer's headroom: the tenth song teaches more than the hundredth.</summary>
	public const float WriterLessonScale = 25f;
	// Writers' growth is written relative to the average writer's, so the best rise by others starting lower.
	private static float writerCentre;
	public static float WriterCentre => writerCentre;
	public static void RestoreWriterCentre(float writers) => writerCentre = writers;

	private static float RawWriting(Musician m) => m.ceilingWriting <= 0f ? 0f :
		Mathf.Max(0f, m.ceilingWriting - m.formationWriting) * (1f - Mathf.Exp(-m.writerLessons / WriterLessonScale));

	/// <summary>A writer learns from a song finished or heard back; craft moves at once.</summary>
	public static void WriterLesson(Musician m, float lessons, int year) {
		if (!BandLife.WriterGrowth || m == null) return;
		MemberAxesService.EnsureWriting(m, year);
		m.writerLessons += lessons;
		SetWriterGain(m, RawWriting(m) - writerCentre);
	}

	/// <summary>Creativity is the aged value plus this gain; what clamping cannot apply is not remembered as applied.</summary>
	private static void SetWriterGain(Musician m, float gain) {
		float aged = m.creativity - m.writerGain;
		m.creativity = Mathf.Clamp(aged + gain, 0f, 1f);
		m.writerGain = m.creativity - aged;
	}

	/// <summary>
	/// Weekly: the average writer's growth, weighted by how much each one writes, is taken off everybody. So the world's
	/// songs hold their level, and whoever learns less than the rest ends up weaker than they would have been.
	/// </summary>
	public static void RecentreWriters(IReadOnlyList<(Musician Writer, float Weight)> writers, int year) {
		if (!BandLife.WriterGrowth || writers.Count == 0) return;
		double sum = 0, weight = 0;
		foreach (var (m, w) in writers) {
			MemberAxesService.EnsureWriting(m, year);
			sum += RawWriting(m) * w;
			weight += w;
		}
		if (weight <= 0) return;
		writerCentre = (float)(sum / weight);
		foreach (var (m, _) in writers) SetWriterGain(m, RawWriting(m) - writerCentre);
	}

	internal static void ResetForProbe() { technicalCentre = creativityCentre = stageCentre = studioCentre = writerCentre = 0f; passTechnicalShift = passCreativityShift = passStageShift = passStudioShift = 0; passCount = passCraftCount = 0; pendingWrites.Clear(); }

	/// <summary>End of the band-life pass: fix this year's centres, then apply every live write held during the pass.</summary>
	public static void EndPass(bool weekly = false) {
		if (passCraftCount > 0) {
			stageCentre = (float)(passStageShift / passCraftCount);
			studioCentre = (float)(passStudioShift / passCraftCount);
		}
		passStageShift = passStudioShift = 0; passCraftCount = 0;
		if (passCount > 0) {
			technicalCentre = (float)(passTechnicalShift / passCount);
			creativityCentre = (float)(passCreativityShift / passCount);
		}
		passTechnicalShift = passCreativityShift = 0; passCount = 0;
		var touched = new HashSet<SimulatedArtist>();
		foreach (var (act, person, row, year) in pendingWrites) {
			row.technicalGrown = Mathf.Clamp(person.formationTechnical + row.rawTechnicalShift - technicalCentre, 0f, 1f);
			row.creativityGrown = Mathf.Clamp(person.formationCreativity + row.rawCreativityShift - creativityCentre, 0f, 1f);
			float before = person.instrumentalSkill + person.vocalPower + person.technicalSkill + person.stagePresence + person.studioEfficiency;
			bool moved = Write(person, row);
			WriteCraft(person);
			// Weekly steps are too small for the annual threshold, so any change counts; drift stays January's.
			if (weekly) moved = before != person.instrumentalSkill + person.vocalPower + person.technicalSkill + person.stagePresence + person.studioEfficiency;
			else moved |= Drift(person, act, year) || (BandLife.AiLiveGrowth && !act.isPlayerOwned);
			if (moved) touched.Add(act);
		}
		pendingWrites.Clear();
		foreach (SimulatedArtist act in touched) {
			act.RecalculateStats();
			if (!weekly && act.evolution != null) ArtistEvolutionService.DeriveDisposition(act, act.evolution);
		}
	}

	/// <summary>One act's year, after the band-life life events (only people still present work). Returns per-person
	/// rows for telemetry when a growth mode is on; null otherwise.</summary>
	public static Dictionary<Musician, GrowthRow> OnActYear(SimulatedArtist a, List<Musician> present, float roadLoad,
		int releasesNow, int year, bool recordRows = true) {
		if (!BandLife.GrowthShadow || a == null || present == null || present.Count == 0) return null;
		bool live = BandLife.GrowthEnabled;
		bool needRows = recordRows || live;
		var rows = recordRows ? new Dictionary<Musician, GrowthRow>() : null;
		bool dated = BandLife.MusicianWork && a.isPlayerOwned;
		(float hours, float weighted) = Hours(a, roadLoad, releasesNow);
		// A player act's days are credited as they pass; what is left of its year is the time before it was signed.
		if (dated) (hours, weighted) = SeekingHours(a);
		foreach (Musician m in present) {
			if (m.axesVersion == 0) MemberAxesService.EnsureAxes(m, a, year);
			if (m.axesVersion == 0) continue;
			BaselineCreativity(m, year);
			bool works = m.lifeState == MemberLifeState.Active || (m.lifeState == MemberLifeState.StudioOnly);
			// An act with no allowance (unsigned, not seeking a deal) still plays the rooms: credit what it played.
			float memberHours = hours, memberWeighted = weighted;
			if (hours <= 0f && LocalScenes.RoomGrowthCredit) {
				memberHours = LocalSceneRoomService.Realized(a.artistId, m.personId, year).StageHours;
				memberWeighted = memberHours * KindResidency;
			}
			float left = 1f - (m.liveYear == year ? Mathf.Clamp(m.liveCovered, 0f, 1f) : 0f);
			memberHours *= left; memberWeighted *= left;
            if (m.lifeState == MemberLifeState.Active) LocalSceneRoomService.AttributeBudget(a.artistId, m.personId, year, memberHours);
			// Work for other acts (sessions, house-band sets) is practice too, on top of the act's own allowance.
			if (SessionEmploymentService.EmploymentGrowth && m.lifeState == MemberLifeState.Active) {
				float studio = SessionEmploymentService.Sessions(m.personId, year) * SessionEmploymentService.HoursPerSession;
				float backed = LocalSceneRoomService.Backing(m.personId, year).Hours;
				memberHours += studio + backed;
				memberWeighted += studio * KindSession + backed * KindResidency;
			}
			float personHours = m.lifeState == MemberLifeState.StudioOnly ? SessionHoursPerRelease * releasesNow * KindSession * left : memberWeighted;
			if (works) m.effectiveHours += personHours * m.developmentRate * Plasticity(m.GetAge(year));
			if (works && (dated || (BandLife.AiLiveGrowth && !a.isPlayerOwned))) CreditCraft(m, a, roadLoad, releasesNow, year, left);
			if (m.liveYear == year) m.liveCovered = 0f;
			if (needRows) {
				GrowthRow row = Grown(m, year);
				row.hours = works ? memberHours : 0f;
				row.weightedHours = works ? personHours : 0f;
				if (rows != null) rows[m] = row;
				passTechnicalShift += row.rawTechnicalShift;
				passCreativityShift += row.rawCreativityShift;
				passCount++;
				AccumulateCraft(a, m);
				if (live) pendingWrites.Add((a, m, row, year));
			} else {
				float g = 1f - Mathf.Exp(-m.effectiveHours / HoursScale);
				float inst = Mathf.Clamp(m.formationInstrumental + Mathf.Max(0f, m.ceilingInstrumental - m.formationInstrumental) * g
					- InstrumentalDeclinePerYear * DeclineYears(m, year, InstrumentalDeclineStartAge), 0f, 1f);
				float vocalDecline = VocalDeclinePerYear * DeclineYears(m, year, VocalDeclineStartAge) * (1f + m.roadYears / 8f);
				float vp = Mathf.Clamp(m.formationVocalPower + Mathf.Max(0f, m.ceilingVocal - m.formationVocalPower) * g - vocalDecline, 0f, 1f);
				float vc = Mathf.Clamp(m.formationVocalControl + Mathf.Max(0f, m.ceilingVocal - m.formationVocalControl) * g - 0.5f * vocalDecline, 0f, 1f);
				bool singer = MemberAxesService.IsSinger(m);
				float primaryNow = singer ? 0.5f * (vp + vc) : inst;
				float primaryFormed = singer ? 0.5f * (m.formationVocalPower + m.formationVocalControl) : m.formationInstrumental;
				passTechnicalShift += primaryNow - primaryFormed;
				passCreativityShift += -Mathf.Min(CreativityDeclineCap, CreativityDeclinePerYear * DeclineYears(m, year, CreativityDeclineStartAge));
				passCount++;
				AccumulateCraft(a, m);
			}
		}
		return rows;
	}

	/// <summary>--ai-live-growth: one week's share of an AI act's year, from the same trailing-year picture and the same
	/// rates the January pass uses, so a steady year ends where it would have. Ends with <see cref="EndPass"/>.</summary>
	public static void OnActWeek(SimulatedArtist a, List<Musician> present, float roadLoad, int releasesNow, int year) {
		if (!BandLife.AiLiveGrowth || a == null || a.isPlayerOwned || present == null) return;
		(_, float weighted) = Hours(a, roadLoad, releasesNow);
		foreach (Musician m in present) {
			Prepare(m, a, year);
			if (m.axesVersion == 0) continue;
			if (m.liveYear != year) { m.liveYear = year; m.liveCovered = 0f; }
			float share = Mathf.Min(1f / 52f, 1f - m.liveCovered);
			if (share <= 0f) continue;
			m.liveCovered += share;
			float yearHours = m.lifeState == MemberLifeState.StudioOnly ? SessionHoursPerRelease * releasesNow * KindSession : weighted;
			m.effectiveHours += yearHours * share * m.developmentRate * Plasticity(m.GetAge(year));
			CreditCraft(m, a, roadLoad, releasesNow, year, share);
			GrowthRow row = Grown(m, year);
			passTechnicalShift += row.rawTechnicalShift;
			passCreativityShift += row.rawCreativityShift;
			passCount++;
			AccumulateCraft(a, m);
			pendingWrites.Add((a, m, row, year));
		}
	}

	private static (float Hours, float Weighted) SeekingHours(SimulatedArtist a) {
		float room = BandLifeService.IsClubFamilyGenre(a.primaryGenre) ? ClubRoomHours : OtherRoomHours;
		return (room + RehearsalHours, room * KindResidency + RehearsalHours * KindRehearsal);
	}

	/// <summary>Make a person ready to take credit: axes, craft ceilings and the growth origin.</summary>
	public static void Prepare(Musician m, SimulatedArtist a, int year) {
		if (m.axesVersion == 0) MemberAxesService.EnsureAxes(m, a, year);
		MemberAxesService.EnsureCraft(m, year);
		BaselineCreativity(m, year);
	}

	private static void CreditCraft(Musician m, SimulatedArtist a, float roadLoad, int releasesNow, int year, float share) {
		MemberAxesService.EnsureCraft(m, year);
		bool signed = !string.IsNullOrEmpty(a.labelId) && !a.isPlayerOwned;
		float live = m.lifeState == MemberLifeState.StudioOnly ? 0f : signed ? RoadHoursAtFullLoad * roadLoad
			: a.isPlayerOwned || a.prospectMarketStatus == ProspectMarketStatus.Seeking ? SeekingHours(a).Hours - RehearsalHours : 0f;
		bool working = signed || a.isPlayerOwned || a.prospectMarketStatus == ProspectMarketStatus.Seeking;
		float rehearsal = working ? RehearsalHours : 0f;
		float studio = SessionHoursPerRelease * Mathf.Min(releasesNow, 6);
		var road = MusicianWorkService.Weights(signed ? WorkKind.OneNighter : WorkKind.ClubSet);
		var room = MusicianWorkService.Weights(WorkKind.Rehearsal);
		var booth = MusicianWorkService.Weights(WorkKind.Recording);
		float rate = m.developmentRate * Plasticity(m.GetAge(year)) * share;
		m.stageHours += (live * road.Stage + rehearsal * room.Stage) * rate;
		m.studioHours += (studio * booth.Studio + rehearsal * room.Studio) * rate;
	}

	private static float Toward(float formation, float ceiling, float hours, float scale) =>
		formation + Mathf.Max(0f, ceiling - formation) * (1f - Mathf.Exp(-hours / scale));

	private static void AccumulateCraft(SimulatedArtist a, Musician m) {
		if (!BandLife.AiLiveGrowth || a.isPlayerOwned || m.craftVersion == 0) return;
		passStageShift += Toward(m.formationStage, m.ceilingStage, m.stageHours, StageHoursScale) - m.formationStage;
		passStudioShift += Toward(m.formationStudio, m.ceilingStudio, m.studioHours, StudioHoursScale) - m.formationStudio;
		passCraftCount++;
	}

	private static void WriteCraft(Musician m) {
		if (m.craftVersion == 0 || (m.stageHours <= 0f && m.studioHours <= 0f)) return;
		m.stagePresence = Mathf.Clamp(Toward(m.formationStage, m.ceilingStage, m.stageHours, StageHoursScale) - stageCentre, 0f, 1f);
		m.studioEfficiency = Mathf.Clamp(Toward(m.formationStudio, m.ceilingStudio, m.studioHours, StudioHoursScale) - studioCentre, 0f, 1f);
	}

	/// <summary>Recompute one person's live values from their hours, at once (--musician-work).</summary>
	public static void ApplyNow(Musician m, int year) {
		if (!BandLife.GrowthEnabled || m.axesVersion == 0) return;
		Write(m, Grown(m, year));
		WriteCraft(m);
	}

	/// <summary>The year's paid live hours (road for a signed act, room work for one seeking a deal): Hours less the
	/// sessions and rehearsal, which pay nothing at the door.</summary>
	public static float LiveHours(SimulatedArtist a, float roadLoad) =>
		!string.IsNullOrEmpty(a.labelId) ? RoadHoursAtFullLoad * roadLoad
		: a.prospectMarketStatus == ProspectMarketStatus.Seeking ? (BandLifeService.IsClubFamilyGenre(a.primaryGenre) ? ClubRoomHours : OtherRoomHours)
		: 0f;

	/// <summary>The year's raw and kind-weighted hours from the act's state.</summary>
	public static (float Hours, float Weighted) Hours(SimulatedArtist a, float roadLoad, int releasesNow) {
		float sessions = SessionHoursPerRelease * Mathf.Min(releasesNow, 6);
		if (!string.IsNullOrEmpty(a.labelId)) {
			float road = RoadHoursAtFullLoad * roadLoad;
			return (road + sessions + RehearsalHours, road * KindRoad + sessions * KindSession + RehearsalHours * KindRehearsal);
		}
		if (a.prospectMarketStatus == ProspectMarketStatus.Seeking) {
			float room = BandLifeService.IsClubFamilyGenre(a.primaryGenre) ? ClubRoomHours : OtherRoomHours;
			return (room + RehearsalHours, room * KindResidency + RehearsalHours * KindRehearsal);
		}
		return (0f, 0f);
	}

	/// <summary>How readily work becomes skill at an age: full until 20, falling through the twenties and early thirties.</summary>
	public static float Plasticity(int age) => age <= 20 ? 1f : age <= 26 ? 1f - 0.25f * (age - 20) / 6f :
		age <= 35 ? 0.75f - 0.45f * (age - 26) / 9f : age <= 50 ? 0.30f - 0.20f * (age - 35) / 15f : 0.05f;

	/// <summary>The growth origin: today's values are the formation values, and decline counts only the years after
	/// this one (a 45-year-old singer's voice already sounds 45; switching growth on must not age it again).</summary>
	private static void BaselineCreativity(Musician m, int year) {
		if (m.growthOriginYear == 0) m.growthOriginYear = year;
		if (m.formationCreativity > 0f || m.creativity <= 0f) return;
		m.formationCreativity = m.creativity;
	}

	/// <summary>Years of decline past a start age, counted from the growth origin rather than from birth.</summary>
	private static float DeclineYears(Musician m, int year, float startAge) {
		int origin = m.growthOriginYear > 0 ? m.growthOriginYear : year;
		float now = Mathf.Max(0f, m.GetAge(year) - startAge);
		float then = Mathf.Max(0f, m.GetAge(origin) - startAge);
		return now - then;
	}

	/// <summary>The grown values for a person now, computed from state. Writes nothing.</summary>
	public static GrowthRow Grown(Musician m, int year) {
		float g = 1f - Mathf.Exp(-m.effectiveHours / HoursScale);
		float inst = m.formationInstrumental + Mathf.Max(0f, m.ceilingInstrumental - m.formationInstrumental) * g
			- InstrumentalDeclinePerYear * DeclineYears(m, year, InstrumentalDeclineStartAge);
		float vocalDecline = VocalDeclinePerYear * DeclineYears(m, year, VocalDeclineStartAge) * (1f + m.roadYears / 8f);
		float vp = m.formationVocalPower + Mathf.Max(0f, m.ceilingVocal - m.formationVocalPower) * g - vocalDecline;
		float vc = m.formationVocalControl + Mathf.Max(0f, m.ceilingVocal - m.formationVocalControl) * g - 0.5f * vocalDecline;
		inst = Mathf.Clamp(inst, 0f, 1f); vp = Mathf.Clamp(vp, 0f, 1f); vc = Mathf.Clamp(vc, 0f, 1f);
		bool singer = MemberAxesService.IsSinger(m);
		float primaryNow = singer ? 0.5f * (vp + vc) : inst;
		float primaryFormed = singer ? 0.5f * (m.formationVocalPower + m.formationVocalControl) : m.formationInstrumental;
		float techShift = primaryNow - primaryFormed;
		float creativityShift = -Mathf.Min(CreativityDeclineCap, CreativityDeclinePerYear * DeclineYears(m, year, CreativityDeclineStartAge));
		float creativityBase = m.formationCreativity > 0f ? m.formationCreativity : m.creativity;
		// The shadow reports against last pass's centre; a live write is re-centred at the end of the pass.
		return new GrowthRow { technicalNow = m.technicalSkill, vocalPowerGrown = vp, vocalControlGrown = vc, instrumentalGrown = inst,
			technicalGrown = Mathf.Clamp(m.formationTechnical + techShift - technicalCentre, 0f, 1f),
			creativityGrown = Mathf.Clamp(creativityBase + creativityShift - creativityCentre, 0f, 1f),
			rawTechnicalShift = techShift, rawCreativityShift = creativityShift };
	}

	private static bool IsPracticingSinger(Musician m) => MemberAxesService.IsSinger(m) && (m.effectiveHours > 0 || m.roadYears > 0);

	private static bool Write(Musician m, GrowthRow row) {
		bool moved = Math.Abs(m.technicalSkill - row.technicalGrown) > 0.0005f || Math.Abs(m.creativity - m.writerGain - row.creativityGrown) > 0.0005f;
		m.instrumentalSkill = row.instrumentalGrown;
		m.vocalPower = row.vocalPowerGrown;
		if (ActCareerArcs.Enabled && IsPracticingSinger(m)) m.vocalControl = row.vocalControlGrown;
		m.technicalSkill = row.technicalGrown;
		// --writer-growth: what writing has taught sits on top of the aged value. Zero with the switch off.
		float gain = BandLife.WriterGrowth && m.ceilingWriting > 0f ? RawWriting(m) - writerCentre : 0f;
		moved |= Math.Abs(gain - m.writerGain) > 0.0005f;
		m.creativity = Mathf.Clamp(row.creativityGrown + gain, 0f, 1f);
		m.writerGain = m.creativity - row.creativityGrown;
		return moved;
	}

	/// <summary>Personality drift (§4.11): each trait moves a quarter of the way toward a target set by the person's
	/// state, and never further than .2 from what they were generated with. Returns whether any trait crossed a step.</summary>
	public static bool Drift(Musician m, SimulatedArtist a, int year) {
		if (!m.traitsBaselined) {
			m.traitsBaselined = true;
			m.generatedEgo = m.ego; m.generatedLoyalty = m.loyalty; m.generatedTemperament = m.temperament; m.generatedReliability = m.reliability;
		}
		int tenure = Mathf.Max(0, year - m.joinedYear);
		bool stepped = false;
		m.ego = Move(m.ego, m.generatedEgo, m.generatedEgo + EgoFromFame * m.personalRecognition, ref stepped);
		m.loyalty = Move(m.loyalty, m.generatedLoyalty, m.generatedLoyalty + LoyaltyPerTenureYear * tenure, ref stepped);
		m.temperament = Move(m.temperament, m.generatedTemperament, m.generatedTemperament - TemperamentPerRoadYear * m.roadYears, ref stepped);
		m.reliability = Move(m.reliability, m.generatedReliability, m.generatedReliability - ReliabilityPerSubstance * m.substanceLoad, ref stepped);
		return stepped;
	}

	private static float Move(float now, float generated, float target, ref bool stepped) {
		float bounded = Mathf.Clamp(target, generated - DriftBound, generated + DriftBound);
		float next = Mathf.Clamp(now + (bounded - now) * DriftRate, 0f, 1f);
		if (Mathf.Floor(next / DispositionStep) != Mathf.Floor(now / DispositionStep)) stepped = true;
		return next;
	}
}
