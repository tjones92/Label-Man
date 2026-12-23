using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What a stretch of work was (LiveTouringDirective.md §3.2). Indexes <see cref="Musician.hoursByKind"/> in saves:
/// add at the end.</summary>
public enum WorkKind { ClubSet, Residency, OneNighter, Rehearsal, Recording, SessionWork, Lesson }

/// <summary>One pair's time on stage and in the room together (§3.4). <see cref="peak"/> is the most they have had, so a
/// reunited pair comes back faster than a new one.</summary>
public sealed class LineUpPair {
	public string a;
	public string b;
	public float hours;
	public float peak;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool playedToday;
}

/// <summary>
/// LiveTouringDirective.md Phase 1: musicians learn from the work they actually do, on the day they do it
/// (--musician-work, the player's acts). Skill stays closed form: work only adds hours, and every value is recomputed
/// from them by <see cref="MemberGrowthService"/>. Rust and time played together live here too. Draws nothing.
/// The hours a day brings are counted off the January pass through <see cref="Musician.liveCovered"/>, so nothing
/// counts twice.
/// </summary>
public static class MusicianWorkService {
	/// <summary>Learning credit for one hour: playing, voice, stagecraft, studio craft (§3.2's table, proposed).</summary>
	public static (float Playing, float Voice, float Stage, float Studio) Weights(WorkKind kind) => kind switch {
		WorkKind.ClubSet => (1.0f, 1.0f, 0.8f, 0f),
		WorkKind.Residency => (1.0f, 1.0f, 0.8f, 0f),
		WorkKind.OneNighter => (0.7f, 0.7f, 1.0f, 0f),
		WorkKind.Rehearsal => (MemberGrowthService.KindRehearsal, MemberGrowthService.KindRehearsal, 0.2f, 0.1f),
		WorkKind.Recording => (MemberGrowthService.KindSession, MemberGrowthService.KindSession, 0f, 1.0f),
		WorkKind.SessionWork => (0.6f, 0f, 0f, 1.0f),
		_ => (0f, 0f, 0f, 0f)
	};

	// Weekly hours of the working life around the dated nights. A signed act with nothing booked keeps the rooms it had
	// unsigned (the same yearly total the January pass credits a seeking act), so signing never slows anyone down.
	public const float ResidencyWeekHours = 23f;
	public const float TourWeekHours = 12f;
	public const float RehearsalWeekHours = MemberGrowthService.RehearsalHours / 52f;

	// Tired people learn less (§3.2), on the existing road fatigue level.
	public const float TiredFrom = 2f, SpentAt = 5f, SpentLearning = 0.1f;
	/// <summary>Playing beside people better than you lifts learning by up to this.</summary>
	public const float CompanyLift = 0.15f, CompanyGap = 0.30f;

	// Rust (§3.3, proposed): nothing for two weeks, audible by six months, a year away costs a green player .20 of
	// tonight's performance and a seasoned one .05. Twenty hours of work take back four fifths.
	public const int RustGraceDays = 14, RustFullDays = 365;
	public const float RustShape = 0.6f, RustRecoveryHours = 20f, RustGreenCost = 0.20f, RustSeasonedCost = 0.05f;
	public const float StageRustCost = 0.10f;

	// Tightness (§3.4): 250 shared hours holds together and puts on a decent show (27%); 1,000 is tight (71%); 2,000,
	// a long hard apprenticeship, is nearly as tight as a band gets (92%). Author's correction, 2026-12-23.
	public const float PairTightHours = 800f, PairFadePerDay = 0.001f, PairReturnGain = 3f, DrummerWeight = 1.5f;
	/// <summary>The line-up term in live performance runs from this (strangers) to 1 (tight), where the skill-similarity
	/// term it replaces sits near .9.</summary>
	public const float UntightTerm = 0.6f;

	/// <summary>The band-life year work counts toward: the one the last year-end pass opened.</summary>
	public static int GrowthYear(int calendarYear) => BandLifeService.LastAnnualYear >= 0 ? BandLifeService.LastAnnualYear + 1 : calendarYear;

	/// <summary>Start a new week's tally of hours on stage.</summary>
	public static void StartWeek(Musician m, int week) {
		if (m.workWeek == week) return;
		m.workWeek = week;
		m.weekStageHours = 0f;
	}

	/// <summary>A dated set as it is played (--musician-work): the player's acts only.</summary>
	public static void CreditSet(SimulatedArtist act, ICollection<string> personIds, float hours, bool residency, int day, int calendarYear, bool loudRoom = false) {
		if (!BandLife.MusicianWork || act == null || !act.isPlayerOwned) return;
		int year = GrowthYear(calendarYear);
		SeedPairs(act, year);
		var present = act.members.Where(m => m.isActive && personIds.Contains(m.personId)).ToList();
		foreach (Musician m in present) { StartWeek(m, day / 7); m.weekStageHours += hours; }
		var kind = residency ? WorkKind.Residency : WorkKind.ClubSet;
		Credit(act, present, kind, hours, year);
		// Singing over a loud floor costs more than the same set in a quiet one.
		if (loudRoom && BandLife.RehearsalRoom)
			foreach (Musician m in present) if (RehearsalRoomRules.Sings(m))
				m.voiceWear = Mathf.Min(1f, m.voiceWear + hours * RehearsalRoomRules.VoicePerHour(kind) * RehearsalRoomRules.VoiceCare(m) * RehearsalRoomRules.LoudRoomExtra);
	}

	public static float TiredFactor(Musician m) => BandLife.RehearsalRoom ? RehearsalRoomRules.Learning(m.dawnTiredness)
		: Mathf.Clamp(1f - (m.fatigue - TiredFrom) / (SpentAt - TiredFrom), SpentLearning, 1f);

	private static float Rate(Musician m, int year) =>
		m.developmentRate * MemberGrowthService.Plasticity(m.GetAge(year)) * TiredFactor(m);

	private static void Tally(Musician m, WorkKind kind, float hours) {
		int kinds = Enum.GetValues<WorkKind>().Length;
		if (m.hoursByKind == null || m.hoursByKind.Length < kinds) Array.Resize(ref m.hoursByKind, kinds);
		m.hoursByKind[(int)kind] += hours;
		if (BandLife.RehearsalRoom) RehearsalRoomRules.Wear(m, kind, hours);
	}

	/// <summary>A week with a teacher and the practising it asks for.</summary>
	public static void Lesson(SimulatedArtist act, Musician m, LessonSubject subject, float hours, int year) {
		MemberGrowthService.Prepare(m, act, year);
		float taught = hours * Rate(m, year);
		if (subject == LessonSubject.Voice) m.effectiveHours += taught;
		else if (subject == LessonSubject.Movement) m.stageHours += taught;
		else RehearsalRoomRules.LearnToRead(m, hours * 2f * m.developmentRate * TiredFactor(m), year);
		m.dayPlayHours += hours;
		Tally(m, WorkKind.Lesson, hours);
		MemberGrowthService.ApplyNow(m, year);
		act.RecalculateStats();
	}

	/// <summary>A date on somebody else's record: studio craft, reading and a little playing.</summary>
	public static void Session(SimulatedArtist act, Musician m, float hours, int year) {
		MemberGrowthService.Prepare(m, act, year);
		var (playing, _, _, studio) = Weights(WorkKind.SessionWork);
		m.effectiveHours += hours * playing * Rate(m, year);
		m.studioHours += hours * studio * Rate(m, year);
		RehearsalRoomRules.LearnToRead(m, hours * 0.8f, year);
		m.dayPlayHours += hours;
		Tally(m, WorkKind.SessionWork, hours);
		MemberGrowthService.ApplyNow(m, year);
		act.RecalculateStats();
	}

	private static float CompanyFactor(Musician m, IReadOnlyList<Musician> present) {
		float sum = 0f; int n = 0;
		foreach (Musician o in present) if (o != m) { sum += o.formationTechnical; n++; }
		if (n == 0) return 1f;
		return 1f + CompanyLift * Mathf.Clamp((sum / n - m.formationTechnical) / CompanyGap, 0f, 1f);
	}

	/// <summary>
	/// Put <paramref name="hours"/> of one kind of work into everyone present, together. Skills are recomputed at once, so
	/// the act is different that evening.
	/// </summary>
	public static void Credit(SimulatedArtist act, IReadOnlyList<Musician> present, WorkKind kind, float hours, int year,
		RehearsalFocus? focus = null, float learn = 1f) {
		if (act == null || present == null || present.Count == 0 || hours <= 0f) return;
		var (playing, voice, stage, studio) = Weights(kind);
		var factors = present.Select(m => {
			MemberGrowthService.Prepare(m, act, year);
			return m.developmentRate * MemberGrowthService.Plasticity(m.GetAge(year)) * TiredFactor(m) * CompanyFactor(m, present) * learn;
		}).ToArray();
		bool audience = kind is WorkKind.ClubSet or WorkKind.Residency or WorkKind.OneNighter;
		for (int i = 0; i < present.Count; i++) {
			Musician m = present[i];
			bool singer = MemberAxesService.IsSinger(m);
			float harmony = focus == RehearsalFocus.Harmonies && singer ? 2f : 1f;
			m.effectiveHours += hours * (singer ? voice : playing) * factors[i] * harmony;
			m.stageHours += hours * stage * factors[i];
			m.studioHours += hours * (focus == RehearsalFocus.StudioPrep ? 0.5f : studio) * factors[i];
			if (BandLife.RehearsalRoom && kind is WorkKind.Recording) RehearsalRoomRules.LearnToRead(m, hours * 0.2f, year);
			m.dayPlayHours += hours;
			if (audience) m.dayStageHours += hours;
			Tally(m, kind, hours);
			MemberGrowthService.ApplyNow(m, year);
		}
		PlayTogether(act, present, hours);
		// Extra time on the pairs the week is for: the whole band, or whoever joined last.
		if (focus == RehearsalFocus.TightenSet) PlayTogether(act, present, hours);
		if (focus == RehearsalFocus.BreakIn) {
			Musician newest = present.OrderByDescending(m => m.joinedYear).ThenByDescending(m => m.personId, StringComparer.Ordinal).First();
			foreach (Musician other in present) if (other != newest) {
				var pair = new[] { newest, other };
				PlayTogether(act, pair, hours); PlayTogether(act, pair, hours);
			}
		}
		act.RecalculateStats();
	}

	// ---- rust --------------------------------------------------------------------------------------------

	private static float RustCurve(int idleDays) =>
		idleDays <= RustGraceDays ? 0f : Mathf.Pow(Mathf.Min(1f, (idleDays - RustGraceDays) / (float)(RustFullDays - RustGraceDays)), RustShape);

	/// <summary>The end of one day: hands and stage nerve rust or come back by what the day held.</summary>
	public static void EndDay(Musician m) {
		(m.handRust, m.handIdleDays) = Step(m.handRust, m.handIdleDays, m.dayPlayHours);
		(m.stageRust, m.stageIdleDays) = Step(m.stageRust, m.stageIdleDays, m.dayStageHours);
		m.dayPlayHours = m.dayStageHours = 0f;
	}

	private static (float Rust, int Idle) Step(float rust, int idle, float hours) {
		if (hours > 0f) return (rust * Mathf.Exp(-hours * Mathf.Log(5f) / RustRecoveryHours), 0);
		idle++;
		return (Mathf.Min(1f, rust + RustCurve(idle) - RustCurve(idle - 1)), idle);
	}

	/// <summary>What rust takes off this person's playing or singing tonight. Never touches learned skill.</summary>
	public static float HandPenalty(Musician m) {
		if (m.handRust <= 0f) return 0f;
		float seasoned = Mathf.Clamp(Mathf.Max((m.technicalSkill - 0.4f) / 0.3f, m.roadYears / 3f), 0f, 1f);
		return m.handRust * Mathf.Lerp(RustGreenCost, RustSeasonedCost, seasoned);
	}

	public static float StagePenalty(Musician m) => m.stageRust * StageRustCost;

	// ---- time played together ------------------------------------------------------------------------------

	private static LineUpPair PairOf(List<LineUpPair> pairs, string x, string y) {
		if (string.CompareOrdinal(x, y) > 0) (x, y) = (y, x);
		foreach (LineUpPair p in pairs) if (p.a == x && p.b == y) return p;
		var added = new LineUpPair { a = x, b = y };
		pairs.Add(added);
		return added;
	}

	/// <summary>Hours two members can be taken to have already, from how long both have been in the act.</summary>
	private static float TenureHours(Musician x, Musician y, int year) =>
		(Mathf.Max(0, year - Mathf.Max(x.joinedYear, y.joinedYear)) + 0.25f) * (MemberGrowthService.ClubRoomHours + MemberGrowthService.RehearsalHours)
		* RehearsalRoomRules.Diligence(0.5f * (RehearsalRoomRules.Seriousness(x) + RehearsalRoomRules.Seriousness(y)));

	/// <summary>An act coming onto the books brings the time its members already had together.</summary>
	public static void SeedPairs(SimulatedArtist act, int year) {
		if (act.playedTogether != null) return;
		var people = act.members.Where(m => m.isActive).ToList();
		act.playedTogether = new List<LineUpPair>();
		for (int i = 0; i < people.Count; i++)
			for (int j = i + 1; j < people.Count; j++) {
				LineUpPair p = PairOf(act.playedTogether, people[i].personId, people[j].personId);
				p.hours = p.peak = TenureHours(people[i], people[j], year);
			}
	}

	private static void PlayTogether(SimulatedArtist act, IReadOnlyList<Musician> present, float hours) {
		if (act.playedTogether == null) return;
		for (int i = 0; i < present.Count; i++)
			for (int j = i + 1; j < present.Count; j++) {
				LineUpPair p = PairOf(act.playedTogether, present[i].personId, present[j].personId);
				float gain = p.hours < p.peak ? Mathf.Min(hours * PairReturnGain, Mathf.Max(hours, p.peak - p.hours)) : hours;
				p.hours += gain;
				p.peak = Mathf.Max(p.peak, p.hours);
				p.playedToday = true;
			}
	}

	/// <summary>Pairs that did not play today lose a little. Two years apart halves it.</summary>
	public static void EndDay(SimulatedArtist act) {
		if (act.playedTogether == null) return;
		foreach (LineUpPair p in act.playedTogether) {
			if (!p.playedToday) p.hours *= 1f - PairFadePerDay;
			p.playedToday = false;
		}
	}

	private static float PairShare(float hours) => 1f - Mathf.Exp(-hours / PairTightHours);

	private static float Mean(List<Musician> people, Func<Musician, Musician, float> hours) {
		float total = 0f, weights = 0f;
		for (int i = 0; i < people.Count; i++)
			for (int j = i + 1; j < people.Count; j++) {
				float w = people[i].primaryRole == MusicianRole.Drums || people[j].primaryRole == MusicianRole.Drums ? DrummerWeight : 1f;
				total += w * PairShare(hours(people[i], people[j]));
				weights += w;
			}
		return weights > 0f ? total / weights : 1f;
	}

	/// <summary>0..1: how much this line-up has played as itself, from the pairs on the books.</summary>
	public static float Tightness(SimulatedArtist act) {
		var people = act.members.Where(m => m.isActive).ToList();
		return Mean(people, (x, y) => {
			string a = x.personId, b = y.personId;
			if (string.CompareOrdinal(a, b) > 0) (a, b) = (b, a);
			return act.playedTogether?.FirstOrDefault(p => p.a == a && p.b == b)?.hours ?? 0f;
		});
	}

	/// <summary>The same measure from tenure alone, for acts with no dated work (--ai-line-up-tightness).</summary>
	public static float EstimatedTightness(SimulatedArtist act, int year) =>
		Mean(act.members.Where(m => m.isActive).ToList(), (x, y) => TenureHours(x, y, year));

	public static float Term(float tightness) => Mathf.Lerp(UntightTerm, 1f, tightness);
}
