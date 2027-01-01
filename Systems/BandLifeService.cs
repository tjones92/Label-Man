using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>One thing that happened (or would have happened) to a person or an act. Telemetry and the Band Room
/// both read these; every field is a sim fact, never prose.</summary>
public sealed class BandLifeEvent {
	public int year;
	/// <summary>Chart week the event was emitted (0 outside a running world).</summary>
	public int week;
	public string artistId, stageName, personId, personName, otherPersonId;
	public string eventType;
	public DepartureKind kind;
	public StrainCause cause;
	/// <summary>Why a whole act ended (§1.5): feud, called-it-a-day, voice-lost, folded. Null on other events.</summary>
	public string endCause;
	public float strain;
	public bool everCharted;
	public bool chartedThisYear;
	public LineupConstitution constitution;
	public DeathChannel channel;
	/// <summary>True when the event changed the world; false when it is an observe-only would-be.</summary>
	public bool applied;
	public bool playerOwned;
	public int age;
	public string detail;
}

/// <summary>One year of the annual pass, summarised. Phase 2 sizes the breaker and fits rates from these.</summary>
public sealed class BandLifeAnnualSummary {
	public int year;
	public int actsInScope, groupActs, chartedGroupActs, edges, secretEdges, brewing, ultimatums;
	public float meanStrain, maxStrain, meanMorale;
	public int strainDepartures, breakerCap, breakerDeferred, cooldownDeferred, aiConcessions;
	public readonly int[] departuresByKind = new int[Enum.GetValues(typeof(DepartureKind)).Length];
	public readonly int[] departuresByCause = new int[Enum.GetValues(typeof(StrainCause)).Length];
	public readonly int[] deathsByChannel = new int[Enum.GetValues(typeof(DeathChannel)).Length];
	public int deathsCharting, drafted, draftedCharting, draftEligible, draftReturns;
	public int exhaustion, substanceOnsets, busts, marriages, children, couples, coupleBreakups, affairs, discoveries;
	public int jailed, injuries, breakdowns, lifeReturns; // §16 life exits (their departures are in departuresByKind)
	public int quietDissolutionsCharted, quietDissolutionsNeverCharted;
	public int strainDeparturesCharted, strainDeparturesNeverCharted, actsLosingMemberCharted, actsLosingMemberNeverCharted;
	public int poolSize, poolEntries, poolExpired, replacements, replacementsFromPool, spinOuts, dissolutions, recombinations;
	public int leavingMemberOptions;
}

/// <summary>
/// The band-member simulation's annual pass (SimTools/BandMemberSimulationDirective.md §4). ONE implementation
/// with a scope switch (§6): observe-only measures the whole world and writes only new state; roster scope
/// changes only the player's acts; world scope changes everyone. Nothing here draws from the population or
/// global stream: every chance is a keyed draw on the world seed (<see cref="BandLife.Unit"/>).
/// <para>
/// The pass runs once per year at the population lifecycle's year rollover, over every working act in scope.
/// Strain is a LEVEL, not a sum (§2.14): it relaxes each year, so the thresholds compare a level to a level and
/// a long-lived band is not certain to split. Departures move through visible stages -- Brewing, Ultimatum,
/// Departure (§2.15) -- so the player gets a warning and a window, and AI acts are resolved by a default policy.
/// </para>
/// </summary>
public static class BandLifeService {
	// ==== strain (calibrated in Phase 2 against the observe run) ======================================
	/// <summary>Share of last year's strain that is still there this year. Strain is a level, not a sum.</summary>
	public const float StrainRetention = 0.60f;
	public const float BrewingStrain = 0.45f;
	public const float UltimatumStrain = 0.65f;
	public const float DepartureStrain = 0.85f;
	public const float EdgeEpsilon = 0.01f;
	/// <summary>Good morale delays the stages; bad morale speeds them (§4.5 consumer 1).</summary>
	public const float MoraleStageShift = 0.5f;
	public const float SolventCohesionWeight = 0.30f;
	/// <summary>How much of a year's success and resting cohesion actually absorbs incoming strain.</summary>
	public const float SolventScale = 0.77f;
	/// <summary>Overall level of the pairwise terms (not Burnout). Fitted offline with SimTools/fit_band_life_strain.py
	/// on the 2026-10-07 observe decade: charting groups lose a member to strain at ~10% a year, never-charted groups
	/// rarely (they dissolve quietly), and no cause takes more than ~30% of departures.</summary>
	public const float StrainScale = 1.45f;

	// The first fit (credit .6, spotlight .4, friction .015) left credit and spotlight an order of magnitude under the
	// static personality terms, so any uniform scale-up made Direction and Reliability win every departure. The event
	// terms carry the tail; the static terms are the background they land on.
	public const float CreditMoneyWeight = 2.0f;
	public const float SpotlightWeight = 2.5f;
	public const float DirectionWeight = 0.25f;
	public const float ProjectFrictionWeight = 0.054f;
	public const float ReliabilityWeight = 0.30f;
	public const float SubstanceReliabilityWeight = 0.95f;
	public const float BurnoutWeight = 0.35f;
	public const float PartnerOutsiderWeight = 0.10f;
	public const float RivalryWeight = 0.06f;
	public const float RivalryToDirection = 0.10f;
	public const float RivalryToCredit = 0.05f;
	/// <summary>Sidemen are employees: their strain rarely passes Brewing (§4.3).</summary>
	public const float SidemanStrainScale = 0.50f;
	public const float NameOwnedStrainScale = 0.60f;

	// ==== departures ===================================================================================
	public const int MemberChangeCooldownYears = 1;
	/// <summary>--continuous-band-life: weeks a stage is held before it escalates, and the lineup-change cooldown (one annual pass).</summary>
	public const int StageHoldWeeks = 52;
	/// <summary>A solo debut that isn't anonymous: the member's own name has to carry a record.</summary>
	public const float SoloLaunchBar = 0.05f;
	public const float SoloSpotlightShare = BandLife.DefaultSoloGateShare;
	/// <summary>Annual cap on APPLIED strain-driven AI departures. A circuit breaker, not the rate: set at roughly
	/// twice the would-be rate the Phase 2 observe run measured. Deaths, the draft and life events are uncapped.</summary>
	public static int BreakerAnnualCap = 700;
	/// <summary>Of the vacancies the formation servo fills while the pool can staff one, the share built from pooled people.</summary>
	public const float RecombinationShare = 0.25f;

	// ==== life events ====================================================================================
	/// <summary>Fitted on the 2026-10-07 observe decades: .30 cost 3.5-4.5% of charting groups a member to service by
	/// 1968 against the reference set's ~2.75% (3 of 109 acts; wide error). The year shape follows the induction table.</summary>
	public const float DraftActExposure = 0.18f;
	/// <summary>Halved from .0006: travel alone gave 12-14 charting deaths over 1960-65 against ~7 in the reference.</summary>
	public const float TravelDeathRate = 0.00030f;
	public const float IllnessDeathRate = 0.00012f;
	public const float MisadventureDeathRate = 0.00008f;
	public const float SubstanceDeathRate = 0.060f; // with the habit draw: ~15 deaths a seed, nearly all 1968-69 (offline Monte Carlo over the world-run onsets)
	public const float SubstanceDeathThreshold = 0.50f;
	public const float SubstanceOnsetRate = 0.05f;
	/// <summary>Once using, the yearly chance of carrying on, before reliability and the era ramp. Without it a single
	/// onset only decayed and nobody ever reached the bust or death thresholds: the late-decade channel was dead.</summary>
	public const float SubstancePersistence = 0.80f;
	public const float ExhaustionRate = 0.012f;
	/// <summary>The exhaustion rate on the fatigue level (Phase 4f). Fatigue sits below lifetime road years for anyone who
	/// rests, so the rate is 1.5x: on bms5-obs-1001 that puts expected exits at about half the old count and flat, with
	/// charting acts near their old rate (they rest least).</summary>
	public const float FatigueExhaustionRate = 0.018f;
	// ==== road fatigue (§4.16, Phase 4f) ================================================================
	/// <summary>Share of the fatigue level an act sheds over a fully rested year, before wear and success.</summary>
	public const float FatigueRecovery = 0.80f;
	/// <summary>Burnout is the slowing rate: each lifetime road year slows recovery.</summary>
	public const float FatigueWear = 0.08f;
	/// <summary>Success motivates: it speeds recovery, bounded so a hit act on a heavy schedule still accumulates.</summary>
	public const float FatigueSuccess = 1.0f;
	/// <summary>An old world's fatigue starts at this share of the lifetime road years, so a load doesn't retire its
	/// veterans in a single January.</summary>
	public const float FatigueSeedFromRoadYears = 0.50f;
	public const float MarriageRate = 0.07f;
	public const float ChildrenRate = 0.12f;
	public const float InBandCoupleRate = 0.010f;
	public const float CoupleBreakupRate = 0.25f;
	public const float AffairRate = 0.05f;
	public const float AffairDiscoveryRate = 0.35f;

	// ==== life exits (§16, --enable-life-exits) ===========================================================
	// Sized offline on the bms5-on2-1001 member log (1967-68) against ~480 departures a year; the comment on each is
	// the expected count a year in 1968, all acts (charted in brackets).
	/// <summary>Jazz's substance era: flat at the decade mean of the ramp, so its decade exposure is unchanged but the
	/// heroin era doesn't wait for 1965. A full 1.0 would have added ~30% to early-decade users.</summary>
	public const float JazzSubstanceEra = 0.61f;
	public const float BustRate = 0.45f;              // 47 busts (15)
	public const float BustLoadFloor = 0.15f;
	public const float BustJailShare = 0.50f;         // 24 jailed (8); the rest are fined
	public const float InjuryRate = 0.003f;           // 23 (11): the non-fatal side of the travel channel, 10x its rate
	public const float InjuryCareerEndingShare = 0.30f;
	public const float BreakdownRate = 0.02f;         // 3 (2)
	public const float DayJobRate = 0.005f;           // 80 (4); ~115 before 1965
	public const float FamilyRate = 0.0007f;          // 44 (5)
	public const float SchoolRate = 0.016f;           // 25 (1)
	public const float DevoutShare = 0.20f;
	public const float ChurchRate = 0.0025f;          // 8 (2)
	public const float SessionSkillBar = 0.68f;
	public const float SessionRate = 0.016f;          // 35 (6)

	// ==== morale =========================================================================================
	public const float MoraleMin = -0.30f, MoraleMax = 0.20f, MoraleRelax = 0.70f;
	public const float MoraleTop40 = 0.10f, MoraleCharted = 0.04f, MoraleFlop = 0.007f, MoraleRoad = 0.04f;
	public const float MoraleHoneymoon = 0.10f, MoraleAcrimony = -0.08f, MoraleDeath = -0.25f, MoraleService = -0.06f;

	// ==== state ==========================================================================================
	private static int lastAnnualYear = -1;
	private static int formationDebt;
	private static int formationCredit;
	private static readonly Dictionary<int, int> appliedStrainDeparturesByYear = new();
	private static readonly Dictionary<string, bool> devoutCache = new(StringComparer.Ordinal);
	private static ulong devoutCacheSeed;
	private static bool devoutCacheValid;
	private static readonly List<SimulatedArtist> weeklyActsBuffer = new();
	private static readonly List<DepartureCandidate> weeklyCandidatesBuffer = new();
	private static readonly float[] strainIncomingBuffer = new float[7];
	private static float[] strainCreditSharesBuffer = new float[16];
	private static readonly Dictionary<Musician, (MemberRelation Edge, Musician Other)> stageWorstBuffer = new();
	private static readonly Comparison<SimulatedArtist> compareArtistOrdinal = (x, y) => StringComparer.Ordinal.Compare(x.artistId, y.artistId);

	private static bool IsDevout(string personId) {
		ulong seed = BandLife.WorldSeed;
		if (!devoutCacheValid || devoutCacheSeed != seed) {
			devoutCache.Clear();
			devoutCacheSeed = seed;
			devoutCacheValid = true;
		}
		if (devoutCache.TryGetValue(personId, out bool value)) return value;
		value = BandLife.Unit(personId + "|devout") < DevoutShare;
		devoutCache[personId] = value;
		return value;
	}

	private static Musician FindPresent(List<Musician> present, string personId) {
		for (int i = 0; i < present.Count; i++)
			if (present[i].personId == personId) return present[i];
		return null;
	}

	private static BandLifeEvidence SnapshotAt(List<BandLifeEvidence> ring, int target) {
		for (int i = ring.Count - 1; i >= 0; i--)
			if (ring[i].week <= target) return ring[i];
		return null;
	}

	public static event Action<BandLifeEvent> OnEvent;
	public static event Action<BandLifeAnnualSummary> OnAnnualSummary;

	/// <summary>Calibration telemetry (Phase 2): the RAW, unweighted strain terms of every pair each year, so the
	/// weights, retention and thresholds can be fitted by replaying the level offline instead of by decade runs.
	/// Raised only when something subscribes; costs nothing otherwise.</summary>
	public static event Action<PairTermRow> OnPairTerms;
	public sealed class PairTermRow {
		public int year; public string artistId; public bool everCharted; public int chartedNow, top40Now;
		public LineupConstitution constitution; public string personA, personB;
		public float creditRaw, spotlightRaw, directionRaw, projectFriction, reliabilityRaw, substanceRaw, outsiderRaw, rivalry;
		public float scale, workFactor, solvent, strainBefore, strainAfter;
		public float creditShareA, creditShareB, temperamentA, temperamentB, loyaltyA, loyaltyB, egoA, egoB, ambitionA, ambitionB;
		public float reliabilityA, reliabilityB, substanceA, substanceB, spotA, spotB, recognitionA, recognitionB, wealthA, wealthB;
		public bool soloViableA, soloViableB, writerA, writerB, leadA, leadB;
		public bool burnoutRow; public float burnoutRaw, morale; public string burnoutDefaultA, burnoutDefaultB;
	}

	/// <summary>Calibration telemetry (Phases 4e, 4f, 5): one row per person per act-year, after life events. Opt-in.</summary>
	public static event Action<MemberYearRow> OnMemberYear;
	public sealed class MemberYearRow {
		public int year, age, chartedNow, top40Now, releasesNow; public string artistId, personId; public bool everCharted, signed;
		public LineupConstitution constitution; public MemberLifeState lifeState; public bool lead, writer;
		public float roadLoad, roadYears, fatigue, temperament, reliability, ego, ambition, loyalty, creativity, studioEfficiency;
		public float personalRecognition, actFame, substanceLoad, wealth, income, writerIncome, liveIncome;
		public float hours, weightedHours, effectiveHours, technicalNow, technicalGrown, vocalPowerGrown, instrumentalGrown, creativityGrown;
	}

	private static void EmitMemberYears(ActYear ctx, Dictionary<Musician, MemberGrowthService.GrowthRow> growth) {
		if (OnMemberYear == null) return;
		SimulatedArtist a = ctx.artist;
		foreach (Musician m in ctx.present) {
			MemberGrowthService.GrowthRow g = growth != null && growth.TryGetValue(m, out var row) ? row : null;
			OnMemberYear(new MemberYearRow {
				year = ctx.year, age = m.GetAge(ctx.year), chartedNow = ctx.chartedNow, top40Now = ctx.top40Now, releasesNow = ctx.releasesNow,
				artistId = a.artistId, personId = m.personId, everCharted = ctx.everCharted, signed = !string.IsNullOrEmpty(a.labelId),
				constitution = ctx.constitution, lifeState = m.lifeState, lead = m.isLeadVocalist, writer = m.isPrimaryWriter,
				roadLoad = ctx.roadLoad, roadYears = m.roadYears, fatigue = m.fatigue, temperament = m.temperament, reliability = m.reliability,
				ego = m.ego, ambition = m.ambition, loyalty = m.loyalty, creativity = m.creativity, studioEfficiency = m.studioEfficiency,
				personalRecognition = m.personalRecognition, actFame = ctx.fame, substanceLoad = m.substanceLoad, wealth = m.wealth,
				income = m.lastYearIncome, writerIncome = m.lastYearWriterIncome, liveIncome = m.lastYearLiveIncome,
				hours = g?.hours ?? 0f, weightedHours = g?.weightedHours ?? 0f, effectiveHours = m.effectiveHours,
				technicalNow = m.technicalSkill, technicalGrown = g?.technicalGrown ?? m.technicalSkill,
				vocalPowerGrown = g?.vocalPowerGrown ?? m.vocalPower, instrumentalGrown = g?.instrumentalGrown ?? m.instrumentalSkill,
				creativityGrown = g?.creativityGrown ?? m.creativity
			});
		}
	}

	public static int LastAnnualYear => lastAnnualYear;
	public static int FormationDebt => formationDebt;
	public static int FormationCredit => formationCredit;

	private sealed class ActYear {
		public SimulatedArtist artist;
		public int year;
		/// <summary>The chart week for the weekly pass; -1 for the annual pass.</summary>
		public int week = -1;
		/// <summary>The scene day for the player's daily pass; -1 otherwise.</summary>
		public int day = -1;
		public bool apply;
		public LineupConstitution constitution;
		public List<Musician> present;
		public int chartedNow, top40Now, breakoutsNow, releasesNow, unitsNow;
		public float roadLoad, success, money, fame, restingCohesion, workFactor;
		public bool everCharted;
		public bool honeymoon;
	}

	private sealed class DepartureCandidate {
		public ActYear ctx;
		public Musician leaver;
		public Musician complainer;
		public DepartureKind kind;
		public StrainCause cause;
		public float strain;
		public bool strainDriven;
		public DeathChannel channel;
	}

	// ======================================================================================================
	// ENTRY
	// ======================================================================================================

	/// <summary>
	/// Called at the population lifecycle's year rollover with the NEW year; processes the year that just
	/// ended. A no-op unless the annual pass is active (observe, roster or world scope).
	/// </summary>
	public static void OnYearBoundary(int newYear) {
		if (!BandLife.AnnualPassActive || ArtistManager.Instance == null) return;
		int year = newYear - 1;
		if (year <= lastAnnualYear) return;
		lastAnnualYear = year;
		// --continuous-band-life: the weekly pass has been counting this year's stages and departures.
		var summary = BandLife.ContinuousStrain && weeklySummary?.year == year ? weeklySummary : new BandLifeAnnualSummary { year = year };
		weeklySummary = null;

		if (BandLife.ServiceDeaths) CheckServiceDeaths(year, week: -1, summary);
		ReturnDraftees(year, summary);
		var candidates = new List<DepartureCandidate>();
		var acts = ArtistManager.Instance.GetAllArtists()
			.Where(InScope).OrderBy(a => a.artistId, StringComparer.Ordinal).ToList();
		var contexts = new List<ActYear>(acts.Count);
		foreach (SimulatedArtist artist in acts) {
			ActYear ctx = BuildContext(artist, year);
			contexts.Add(ctx);
			ProcessAct(ctx, summary, candidates);
		}
		ResolveDepartures(candidates, summary);
		MemberGrowthService.EndPass();
		SessionEmploymentService.OnYearEnd(year);
		foreach (PooledPerson gone in PersonPool.ExpireStale(year)) {
			summary.poolExpired++;
			Emit(new BandLifeEvent { year = year, personId = gone.person.personId, personName = gone.person.FullName,
				artistId = gone.lastArtistId, stageName = gone.lastStageName, eventType = "pool-expired", applied = true,
				age = gone.person.GetAge(year) });
		}
		WorkMigrationService.OnYearEnd(year);
		ContactNetworkService.Prune();
		if (BandLife.SustainedHitSolvent > 0f)
			foreach (ActYear ctx in contexts) UpdateHitTenure(ctx.artist, ctx.top40Now > 0);
		foreach (ActYear ctx in contexts) Snapshot(ctx.artist);
		Summarize(contexts, summary);
		OnAnnualSummary?.Invoke(summary);
	}

	// ======================================================================================================
	// THE WEEKLY PASS (--continuous-band-life)
	// ======================================================================================================

	/// <summary>Weekly strain retention: 52 steps keep what one annual step keeps.</summary>
	public static readonly float WeeklyRetention = Mathf.Pow(StrainRetention, 1f / 52f);
	/// <summary>Weekly gain on a pair's excess strain. A constant excess E then reaches E after 52 weeks from nothing and
	/// settles at E / (1 - StrainRetention), exactly as the annual step does.</summary>
	public static readonly float WeeklyGain = (1f - WeeklyRetention) / (1f - StrainRetention);
	public const int EvidenceSnapshotWeeks = 4;
	private static BandLifeAnnualSummary weeklySummary;
	private static int lastWeeklyWeek = -1;

	/// <summary>
	/// Called every chart week after the year rollover. With --continuous-band-life, every group in scope accrues one
	/// week of pair strain from its trailing-year evidence and climbs the stage ladder, and a member whose strain crosses
	/// the departure threshold leaves this week. Same terms, thresholds, AI policy, cooldown and breaker as the annual
	/// pass; only the clock changes. A no-op otherwise.
	/// </summary>
	public static void OnWeek(int year, int week) {
		if (!BandLife.ContinuousStrain || ArtistManager.Instance == null || week <= lastWeeklyWeek) return;
		lastWeeklyWeek = week;
		if (weeklySummary == null || weeklySummary.year != year) weeklySummary = new BandLifeAnnualSummary { year = year };
		bool lifeExits = BandLife.WeeklyLifeExits;
		if (lifeExits) {
			if (BandLife.ServiceDeaths) CheckServiceDeaths(year, week, weeklySummary);
			ReturnAway(year, weeklySummary, m => m.lifeStateUntilWeek > 0 && m.lifeStateUntilWeek <= week);
		}
		if (week == BandLife.ForceSoloWeek) ForceSolo(year, week);
		var candidates = weeklyCandidatesBuffer;
		candidates.Clear();
		var acts = weeklyActsBuffer;
		acts.Clear();
		foreach (SimulatedArtist candidate in ArtistManager.Instance.GetAllArtists())
			if (InScope(candidate)) acts.Add(candidate);
		acts.Sort(compareArtistOrdinal);
		for (int i = 0; i < acts.Count; i++) {
			SimulatedArtist a = acts[i];
			LineupConstitution constitution = ConstitutionOf(a);
			bool solo = constitution == LineupConstitution.Solo;
			if (solo && !lifeExits && !BandLife.AiLiveGrowth && !BandLife.AiTouring) continue;
			ActYear ctx = BuildWeeklyContext(a, year, week, constitution);
			// --ai-live-growth: this week's share of the act's year.
			MemberGrowthService.OnActWeek(a, ctx.present, ctx.roadLoad, ctx.releasesNow, year);
			// --ai-touring (Phase 8): cheap weekly touring outcome estimate, off by default until decade test passes.
			AiTouringService.OnActWeek(a, ctx.present, ctx.roadLoad, ctx.releasesNow, year, week);
			if (PlayerDailyClock && a.isPlayerOwned) continue;   // the desk runs these every day (OnPlayerDay)
			if (solo && !lifeExits) continue;
			int candidatesBefore = candidates.Count;
			// --weekly-life-exits: deaths, the draft and the life exits roll this week, for solo acts too.
			if (lifeExits) WeeklyLifeExitPass(ctx, weeklySummary, candidates);
			if (solo || ctx.present.Count < 2) continue;
			AccrueStrain(ctx, WeeklyRetention, WeeklyGain, emitPairs: false);
			EvaluateStages(ctx, weeklySummary, candidates, week);
			if (BandLife.ActDecides && ctx.apply && !a.isPlayerOwned && candidates.Count == candidatesBefore) ActDecision(ctx, weeklySummary);
		}
		if (BandLife.AiLiveGrowth) MemberGrowthService.EndPass(weekly: true);
		if (candidates.Count > 0) ResolveDepartures(candidates, weeklySummary, year, week);
		candidates.Clear();
		acts.Clear();
	}

	// ======================================================================================================
	// THE ACT DECIDES (--act-decides, Band Breakup Expansion §1.2 / §1.5)
	// ======================================================================================================

	/// <summary>Whether this group's end belongs to the act decision rather than the lifecycle's clock (§1.5): an AI group
	/// whose lineup band life changes. Solo acts keep the lifecycle's Retired exit; the player's acts are the player's.</summary>
	public static bool ActDecidesGroupEnd(SimulatedArtist a) =>
		BandLife.ActDecides && a != null && !a.isPlayerOwned && ArtistManager.IsGroupAct(a) && Applies(a);

	/// <summary>Weekly hazard of a feud split at full force (every member sour, no success to hold them).</summary>
	public const float FeudWeeklyMax = 0.03f;
	/// <summary>Weekly hazard of calling it a day at a full commercial verdict and a full will to quit.</summary>
	public const float CalledItADayWeeklyMax = 0.008f;
	/// <summary>Weeks without a deal that count as a full "nobody wants us" (the lifecycle's inactivity horizon).</summary>
	public const float UnsignedVerdictWeeks = 78f;
	/// <summary>A verdict below this never rolls: two flops in a row, or about a year unsigned after a deal.</summary>
	public const float VerdictFloor = 0.5f;
	/// <summary>A deal is still hope: while signed, flops count at this weight, so a signed act needs three flops in a row to
	/// reach the verdict floor. (At full weight, 105 of 166 ends in a 104-week run came while signed, on two flops.)</summary>
	public const float SignedFlopWeight = 0.6f;

	/// <summary>
	/// The act-level decision (§1.2): not one member leaving, the group deciding it is over. Two ends:
	/// <list type="bullet">
	/// <item><b>feud</b> (Band only): most of the members sour, or a founding pair that holds the voice between them
	/// fractures. Success holds a feuding band together, as it holds a pair.</item>
	/// <item><b>called it a day</b> (§1.5): a commercial verdict (flops, being dropped, weeks without a deal, unrecouped debt
	/// while working) weighed against each member's outside pull (age, a family, no money, session work, a solo name, school)
	/// and their ambition and loyalty. It can fire while signed. A name-owned act's owner retires the name on the same
	/// verdict; a leader-and-sidemen act ends only when the leader gives up.</item>
	/// </list>
	/// Only acts that once held a deal reach a commercial verdict: a never-signed act is unsigned, not a flop, as in the
	/// lifecycle's own exit. Keyed draws per act-week, like the departure ladder.
	/// </summary>
	private static void ActDecision(ActYear ctx, BandLifeAnnualSummary summary) {
		SimulatedArtist a = ctx.artist;
		if (ctx.constitution == LineupConstitution.Solo || ctx.present.Count < 2) return;
		ulong keyPrefix = 0UL;
		bool keyReady = false;
		ulong KeyPrefix() {
			if (!keyReady) { keyPrefix = BandLife.UnitPrefix($"{a.artistId}|{ctx.year}|{ctx.week}|act-decides"); keyReady = true; }
			return keyPrefix;
		}

		// The feud: only co-founders can vote a band out. Sidemen revolt by being fired; a name-owned act's members quit one
		// by one; a duo ends on a departure.
		if (ctx.constitution == LineupConstitution.Band) {
			float feud = FeudForce(ctx, false, out _);
			if (feud > 0f) {
				double loyaltySum = 0d;
				for (int i = 0; i < ctx.present.Count; i++) loyaltySum += ctx.present[i].loyalty;
				float loyalty = (float)(loyaltySum / ctx.present.Count);
				float held = Unit01(1f - ctx.success / 0.35f * 0.8f);
				if (BandLife.ChanceAfter(KeyPrefix(), "|feud", FeudWeeklyMax * feud * feud * (1.3f - loyalty) * held)) {
					FeudForce(ctx, true, out string feudWhy);
					EndAct(a, ctx.year, $"the members fell out ({feudWhy})", summary, "feud");
					return;
				}
			}
		}

		float verdict = CommercialVerdict(ctx, false, out _);
		if (verdict < VerdictFloor) return;
		float will;
		string cause = "called-it-a-day", why = "the band called it a day";
		switch (ctx.constitution) {
			case LineupConstitution.NameOwned:
				// The owner's call, not a mood: the name is spent when it no longer sells.
				will = 0.5f;
				cause = "owner-retired-the-name";
				why = "the owner retired the name";
				break;
			case LineupConstitution.LeaderAndSidemen:
				Musician leader = null;
				for (int i = 0; i < ctx.present.Count; i++) if (ctx.present[i].isBandLeader) { leader = ctx.present[i]; break; }
				if (leader == null) return;
				will = WillToQuit(ctx, leader);
				why = $"{leader.FullName} called it a day";
				break;
			default:
				double willSum = 0d;
				for (int i = 0; i < ctx.present.Count; i++) willSum += WillToQuit(ctx, ctx.present[i]);
				will = (float)(willSum / ctx.present.Count);
				break;
		}
		float hazard = CalledItADayWeeklyMax * verdict * verdict * will * (ctx.everCharted ? 0.5f : 1f);
		if (!BandLife.ChanceAfter(KeyPrefix(), "|day", hazard)) return;
		CommercialVerdict(ctx, true, out string verdictWhy);
		EndAct(a, ctx.year, $"{why} ({verdictWhy})", summary, cause);
	}

	/// <summary>0..1: how far a band has turned on itself. Most members at Brewing or worse (the sour share, when over
	/// half), or 0.7 when two founders who hold over half the voice weight between them sit on a Brewing edge and both are
	/// past Content. 0 otherwise: one feud is the departure ladder's business.</summary>
	private static float FeudForce(ActYear ctx, bool needWhy, out string why) {
		why = null;
		int n = ctx.present.Count;
		int sourCount = 0;
		int founderSourCount = 0;
		for (int i = 0; i < n; i++) {
			Musician m = ctx.present[i];
			if (m.departureStage != DepartureStage.Content) {
				sourCount++;
				if (m.isFoundingMember) founderSourCount++;
			}
		}
		float sour = sourCount / (float)n;
		float force = sour > 0.5f ? sour : 0f;
		if (force > 0f && needWhy) why = $"{sourCount} of {n} unhappy";
		if (founderSourCount < 2 || force >= 0.7f) return force;
		double totalSum = 0d;
		for (int i = 0; i < n; i++) totalSum += VoiceWeight(ctx.present[i], ctx.artist);
		float total = (float)totalSum;
		for (int i = 0; i < n; i++) {
			Musician x = ctx.present[i];
			if (!x.isFoundingMember || x.departureStage == DepartureStage.Content) continue;
			for (int j = i + 1; j < n; j++) {
				Musician y = ctx.present[j];
				if (!y.isFoundingMember || y.departureStage == DepartureStage.Content) continue;
				MemberRelation e = FindEdge(ctx.artist, x, y);
				if (e == null || e.strain < BrewingStrain) continue;
				if ((VoiceWeight(x, ctx.artist) + VoiceWeight(y, ctx.artist)) / total <= 0.5f) continue;
				if (needWhy) why = $"{x.FullName} and {y.FullName} fell out";
				return 0.7f;
			}
		}
		return force;
	}

	/// <summary>0..1: the market's verdict on an act that once held a deal. The worse of the flop run and the time since
	/// the last deal, plus unrecouped debt carried while working the road, plus low morale. A Top 40 hit in the trailing
	/// year voids it; any chart entry halves it.</summary>
	private static float CommercialVerdict(ActYear ctx, bool needWhy, out string why) {
		SimulatedArtist a = ctx.artist;
		why = null;
		if (a.contractSequence <= 0 || ctx.top40Now > 0) return 0f;
		int flopRun = Mathf.Max(a.consecutiveFlops, a.contractConsecutiveFlops);
		bool signed = !string.IsNullOrEmpty(a.labelId);
		float flops = Unit01(flopRun / 3f) * (signed ? SignedFlopWeight : 1f);
		float dropped = signed ? 0f : Unit01(a.weeksContinuouslyUnowned / UnsignedVerdictWeeks);
		// Unrecouped while working: the road and the records go on and the statement still shows nothing coming to them.
		float owed = Mathf.Max(0f, a.unrecoupedAdvance);
		float debt = signed && owed > 0f
			? owed / (owed + Mathf.Max(0f, a.totalRoyaltyEarnings) + 500f) * Unit01(0.3f + ctx.roadLoad) : 0f;
		float lowMorale = Unit01(a.morale / MoraleMin);
		float verdict = Mathf.Max(flops, dropped) + 0.25f * debt + 0.15f * lowMorale;
		if (ctx.chartedNow > 0) verdict *= 0.5f;
		if (needWhy) {
			why = $"{flopRun} flops, {(signed ? "signed" : $"{a.weeksContinuouslyUnowned} wk unsigned")}" +
				(debt > 0.05f ? $", ${owed:0} unrecouped" : "");
		}
		return Unit01(verdict);
	}

	private static float Unit01(float x) => Mathf.Clamp(x, 0f, 1f);

	/// <summary>0..1: one member's readiness to give it up. Outside pull (age past 22, a family, no money, a session
	/// player's skill, a solo name, a teenager's school) against what keeps them at it (ambition and loyalty): the bar band
	/// that plays on for years is high ambition, high loyalty and nothing pulling it home.</summary>
	private static float WillToQuit(ActYear ctx, Musician m) {
		int age = m.GetAge(ctx.year);
		float pull = 0.35f * Unit01((age - 22) / 12f);
		if (m.hasChildren) pull += 0.35f;
		else if (m.partner?.state == PartnerState.Married) pull += 0.2f;
		pull += 0.3f * (1f - MemberWealthService.Norm(m));
		if (m.technicalSkill >= SessionSkillBar) pull += 0.3f * (m.technicalSkill - SessionSkillBar) / (1f - SessionSkillBar);
		if (IsSoloViable(m, ctx.artist, ctx.year)) pull += 0.3f;
		if (age <= 20) pull += 0.2f;
		float stay = 0.5f * m.ambition + 0.5f * m.loyalty;
		return Unit01(0.5f + Unit01(pull) - stay);
	}

	// ======================================================================================================
	// THE PLAYER'S DAILY PASS (--continuous-band-life, with the desk's clock running)
	// ======================================================================================================

	public const int DaysPerYear = 364;
	/// <summary>Daily strain retention and gain: 364 steps keep and add what one annual step does.</summary>
	public static readonly float DailyRetention = Mathf.Pow(StrainRetention, 1f / DaysPerYear);
	public static readonly float DailyGain = (1f - DailyRetention) / (1f - StrainRetention);
	/// <summary>Set by the player's desk while its day clock runs. The player's acts then accrue strain, climb the stage ladder
	/// and (with --weekly-life-exits) roll their life exits every morning, so nothing lands on a fixed day of the week; the
	/// weekly pass leaves them alone. Headless runs have no desk and keep every act on the weekly pass.</summary>
	public static bool PlayerDailyClock;
	private static int lastPlayerDay = -1;

	/// <summary>
	/// Called from the desk at the start of each day (<paramref name="day"/> is the scene day). One day of the weekly pass's
	/// work for the player's own acts only, each hazard at its daily equivalent and keyed on the day. A no-op without
	/// --continuous-band-life.
	/// </summary>
	public static void OnPlayerDay(int day, int calendarYear) {
		if (!BandLife.ContinuousStrain || !PlayerDailyClock || ArtistManager.Instance == null || day <= lastPlayerDay) return;
		lastPlayerDay = day;
		// The band-life year is the one the last year-end pass opened, not the calendar's: the first days of January can
		// arrive before the week that runs the rollover.
		int year = lastAnnualYear >= 0 ? lastAnnualYear + 1 : calendarYear, week = CurrentWeek;
		if (weeklySummary == null || weeklySummary.year != year) weeklySummary = new BandLifeAnnualSummary { year = year };
		bool lifeExits = BandLife.WeeklyLifeExits;
		var candidates = new List<DepartureCandidate>();
		foreach (SimulatedArtist a in ArtistManager.Instance.GetAllArtists()
			.Where(a => a != null && a.isPlayerOwned && InScope(a)).OrderBy(a => a.artistId, StringComparer.Ordinal)) {
			LineupConstitution constitution = ConstitutionOf(a);
			bool solo = constitution == LineupConstitution.Solo;
			if (solo && !lifeExits) continue;
			ActYear ctx = BuildWeeklyContext(a, year, week, constitution);
			ctx.day = day;
			if (lifeExits) WeeklyLifeExitPass(ctx, weeklySummary, candidates);
			if (solo || ctx.present.Count < 2) continue;
			AccrueStrain(ctx, DailyRetention, DailyGain, emitPairs: false);
			EvaluateStages(ctx, weeklySummary, candidates, week);
		}
		if (candidates.Count > 0) ResolveDepartures(candidates, weeklySummary, year, week);
	}

	/// <summary>The act's trailing-year evidence: its counters now, less the oldest snapshot inside the last 52 weeks.</summary>
	private static ActYear BuildWeeklyContext(SimulatedArtist a, int year, int week, LineupConstitution constitution) {
		int nowCharted = a.charted, nowTop40 = a.top40Hits, nowBreakouts = a.regionalBreakouts, nowReleases = a.totalReleases, nowUnits = a.totalUnitsSold;
		a.bandLifeEvidence ??= new List<BandLifeEvidence>();
		List<BandLifeEvidence> ring = a.bandLifeEvidence;
		if (ring.Count == 0 || week - ring[^1].week >= EvidenceSnapshotWeeks)
			ring.Add(new BandLifeEvidence { week = week, charted = nowCharted, top40 = nowTop40, breakouts = nowBreakouts, releases = nowReleases, units = nowUnits });
		int lag = BandLife.RoyaltyLagWeeks;
		while (ring.Count > 1 && week - ring[1].week >= 52 + lag) ring.RemoveAt(0);
		BandLifeEvidence from = SnapshotAt(ring, week - 52) ?? ring[0];
		var present = new List<Musician>(a.members.Count);
		for (int i = 0; i < a.members.Count; i++) {
			Musician m = a.members[i];
			if (m != null && m.isActive && m.observedGoneYear == 0 &&
				m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly)
				present.Add(m);
		}
		var ctx = new ActYear {
			artist = a, year = year, week = week, apply = Applies(a), constitution = constitution,
			present = present,
			chartedNow = Mathf.Max(0, nowCharted - from.charted),
			top40Now = Mathf.Max(0, nowTop40 - from.top40),
			breakoutsNow = Mathf.Max(0, nowBreakouts - from.breakouts),
			releasesNow = Mathf.Max(0, nowReleases - from.releases),
			unitsNow = Mathf.Max(0, nowUnits - from.units),
			everCharted = nowCharted > 0,
			restingCohesion = a.groupCohesion,
			honeymoon = a.honeymoonUntilWeek >= week,
		};
		FillDerived(ctx, a);
		if (lag > 0) {
			// --band-life-royalty-lag: the money the members can see is the trailing year that closed `lag` weeks ago.
			BandLifeEvidence end = SnapshotAt(ring, week - lag), start = SnapshotAt(ring, week - lag - 52) ?? ring[0];
			int accounted = end == null ? 0 : Mathf.Max(0, end.units - start.units);
			ctx.money = Mathf.Clamp(accounted / 150000f, 0f, 1f);
		}
		return ctx;
	}

	private static bool InScope(SimulatedArtist a) =>
		a != null && a.lifecycleStatus == ArtistLifecycleStatus.Active && a.observedEndYear == 0 &&
		a.members != null && a.members.Count > 0 &&
		(BandLife.ObservingWorld || (BandLife.RosterChurn && a.isPlayerOwned));

	/// <summary>Whether this act's lineup actually changes (rather than being measured).</summary>
	public static bool Applies(SimulatedArtist a) => a != null && (BandLife.WorldChurn || (BandLife.RosterChurn && a.isPlayerOwned));

	public const float HitTenureCap = 3f, HitTenureFade = 0.5f;

	/// <summary>--sustained-hit-solvent: a year with a Top 40 hit adds one to the act's tenure (cap 3); a year without halves it.</summary>
	private static void UpdateHitTenure(SimulatedArtist a, bool hit) =>
		a.hitTenure = hit ? Mathf.Min(HitTenureCap, a.hitTenure + 1f) : a.hitTenure * HitTenureFade;

	private static void Snapshot(SimulatedArtist a) {
		a.bandLifeYear = lastAnnualYear;
		a.chartedAtYearStart = a.charted;
		a.top40AtYearStart = a.top40Hits;
		a.breakoutsAtYearStart = a.regionalBreakouts;
		a.releasesAtYearStart = a.totalReleases;
		a.unitsAtYearStart = a.totalUnitsSold;
		if (a.writingPartnerships != null)
			foreach (WritingPartnership p in a.writingPartnerships) p.coCreditsAtYearStart = p.coCredits;
	}

	/// <summary>An old save, or an act seen for the first time mid-career, starts its yearly evidence from now
	/// rather than reading its whole lifetime as one year.</summary>
	public static void BaselineSnapshots(IEnumerable<SimulatedArtist> artists) {
		foreach (SimulatedArtist a in artists) if (a != null && a.bandLifeYear < 0 && a.totalReleases > 0) Snapshot(a);
	}

	// ======================================================================================================
	// CONTEXT
	// ======================================================================================================

	public static LineupConstitution ConstitutionOf(SimulatedArtist a) {
		int active = a.members?.Count(m => m != null && m.isActive) ?? 0;
		if (a.type is ArtistType.SoloMale or ArtistType.SoloFemale || active <= 1) return LineupConstitution.Solo;
		if (a.type == ArtistType.Duo || active == 2) return LineupConstitution.Duo;
		if (a.instrumentalPerformance && a.members.Any(m => m.isActive && m.isBandLeader)) return LineupConstitution.LeaderAndSidemen;
		if (a.type == ArtistType.VocalGroup && a.manager == ManagerArchetype.Svengali) return LineupConstitution.NameOwned;
		return LineupConstitution.Band;
	}

	private static ActYear BuildContext(SimulatedArtist a, int year) {
		var ctx = new ActYear {
			artist = a, year = year, apply = Applies(a), constitution = ConstitutionOf(a),
			present = a.members.Where(m => m != null && m.isActive && m.observedGoneYear == 0 &&
				m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly).ToList(),
			chartedNow = Mathf.Max(0, a.charted - a.chartedAtYearStart),
			top40Now = Mathf.Max(0, a.top40Hits - a.top40AtYearStart),
			breakoutsNow = Mathf.Max(0, a.regionalBreakouts - a.breakoutsAtYearStart),
			releasesNow = Mathf.Max(0, a.totalReleases - a.releasesAtYearStart),
			unitsNow = Mathf.Max(0, a.totalUnitsSold - a.unitsAtYearStart),
			everCharted = a.charted > 0,
			restingCohesion = a.groupCohesion,
			honeymoon = a.honeymoonUntilYear >= year,
		};
		FillDerived(ctx, a);
		return ctx;
	}

	/// <summary>Success, money, fame and road load from the context's evidence counts (both passes).</summary>
	private static void FillDerived(ActYear ctx, SimulatedArtist a) {
		ctx.success = Mathf.Min(0.35f, (ctx.chartedNow > 0 ? 0.12f : 0f) + (ctx.top40Now > 0 ? 0.12f : 0f) +
			(ctx.breakoutsNow > 0 ? 0.06f : 0f) + 0.03f * Mathf.Min(2, ctx.top40Now));
		ctx.money = Mathf.Clamp(ctx.unitsNow / 150000f, 0f, 1f);
		ctx.fame = Mathf.Clamp(a.publicRecognition * 2.5f, 0f, 1f);
		ctx.roadLoad = RoadLoad(a, ctx);
		ctx.workFactor = 0.3f + ctx.roadLoad;
	}

	/// <summary>
	/// The annual road and room load an act carried, 0..1. There is no gig simulation for AI acts, so this is
	/// read from the act's state (§4.10's work proxy): a signed act tours on its chart evidence, an unsigned
	/// working act plays the rooms of its scene, a held act is idle. The player's own bookings override it.
	/// </summary>
	private static float RoadLoad(SimulatedArtist a, ActYear ctx) {
		float booked = PlayerRoadLoad?.Invoke(a) ?? -1f;
		if (booked >= 0f) return Mathf.Clamp(booked, 0f, 1f);
		if (!string.IsNullOrEmpty(a.labelId))
			return Mathf.Clamp(0.30f + 0.25f * Mathf.Min(1, ctx.chartedNow) + 0.25f * Mathf.Min(1, ctx.top40Now) +
				0.10f * Mathf.Min(1, ctx.breakoutsNow), 0f, 0.95f);
		if (a.prospectMarketStatus == ProspectMarketStatus.Seeking) return IsClubFamily(a.primaryGenre) ? 0.45f : 0.25f;
		return 0.08f;
	}

	/// <summary>The player's booked road load for one of their acts, or a negative number for "not the player's
	/// act / nothing booked". Set by PlayerDesk; null in headless runs.</summary>
	public static Func<SimulatedArtist, float> PlayerRoadLoad;

	private static GenreFamily FamilyOf(Genre g) => GenreCatalog.TryGet(g, out var p) ? p.Family : GenreFamily.Pop;

	public static bool IsClubFamilyGenre(Genre g) => IsClubFamily(g);

	private static bool IsClubFamily(Genre g) => FamilyOf(g) is GenreFamily.Rock or GenreFamily.RhythmAndSoul or
		GenreFamily.Blues or GenreFamily.Jazz or GenreFamily.Country;

	/// <summary>The region model holds only US regions; a British act exists only as a British identity.</summary>
	private static bool IsBritishAct(SimulatedArtist a) =>
		a.formationPrimaryGenre is Genre.BritishInvasion or Genre.BritishBeat or Genre.BritishPop or Genre.BritishBlues or Genre.Skiffle ||
		a.primaryGenre is Genre.BritishInvasion or Genre.BritishBeat or Genre.BritishPop or Genre.BritishBlues or Genre.Skiffle;

	// ======================================================================================================
	// THE PASS, PER ACT
	// ======================================================================================================

	private static void ProcessAct(ActYear ctx, BandLifeAnnualSummary summary, List<DepartureCandidate> candidates) {
		SimulatedArtist a = ctx.artist;
		// A studio-only member makes the records and stays home for the dates.
		foreach (Musician m in ctx.present) {
			float load = m.lifeState == MemberLifeState.StudioOnly ? 0f : ctx.roadLoad;
			LocalSceneRoomService.AttributeRoadBudget(a.artistId, m.personId, ctx.year, load * MemberGrowthService.RoadHoursAtFullLoad);
			UpdateFatigue(m, load, ctx.success);
			m.roadYears += load;
		}
		MemberWealthService.OnActYear(a, ctx.present, ctx.constitution, ctx.roadLoad, ctx.year);
		LifeEvents(ctx, summary, candidates);
		var growth = MemberGrowthService.OnActYear(a, ctx.present, ctx.roadLoad, ctx.releasesNow, ctx.year, recordRows: OnMemberYear != null);
		MemberIdentityService.OnActYear(a, ctx.present, ctx.year);
		EmitMemberYears(ctx, growth);
		if (ctx.present.Count == 0) return;
		UpdateMorale(ctx);
		if (ctx.constitution != LineupConstitution.Solo) {
			Romance(ctx, summary);
			// --continuous-band-life: strain and stages run every week (OnWeek); the annual pass keeps romance and rivalry.
			if (!BandLife.ContinuousStrain) AccrueStrain(ctx, StrainRetention, 1f, emitPairs: true);
			AccrueRivalry(ctx);
			if (!BandLife.ContinuousStrain) EvaluateStages(ctx, summary, candidates, -1);
		}
		if (a.relations != null) {
			a.relations.RemoveAll(e => e.strain < EdgeEpsilon && e.rivalry < EdgeEpsilon && !e.secret);
			if (a.relations.Count == 0) a.relations = null;
		}
	}

	/// <summary>The road wear a hazard reads. The annual pass reads the stocks it has just updated with the year's load. The
	/// weekly and daily passes read what that pass would see if it ran today: the stock (or, before a person's first pass,
	/// the seed it would give them) with one more trailing year of road load applied. Without it, nobody wore out in 1960.</summary>
	private static float FatigueAt(ActYear ctx, Musician m) {
		if (ctx.week < 0) return m.fatigue;
		float load = m.lifeState == MemberLifeState.StudioOnly ? 0f : ctx.roadLoad;
		float f = m.fatigueBaselined ? m.fatigue : m.roadYears * FatigueSeedFromRoadYears;
		float recovery = FatigueRecovery / (1f + FatigueWear * m.roadYears) * (1f + FatigueSuccess * ctx.success);
		return Mathf.Max(0f, f * (1f - Mathf.Clamp(recovery * (1f - load), 0f, 1f)) + load);
	}

	private static float RoadYearsAt(ActYear ctx, Musician m) =>
		ctx.week < 0 || m.lifeState == MemberLifeState.StudioOnly ? m.roadYears : m.roadYears + ctx.roadLoad;

	/// <summary>
	/// Road fatigue (§4.16): a level with a sink, not a counter. A road year adds its load; rest is the only sink, and
	/// it heals more slowly the more a person has toured (burnout) and a little faster when the act is winning. Kept in
	/// every scope (it moves nothing until --enable-road-fatigue points the exhaustion hazard at it).
	/// </summary>
	private static void UpdateFatigue(Musician m, float load, float success) {
		if (!m.fatigueBaselined) {
			m.fatigueBaselined = true;
			m.fatigue = m.roadYears * FatigueSeedFromRoadYears;
		}
		float recovery = FatigueRecovery / (1f + FatigueWear * m.roadYears) * (1f + FatigueSuccess * success);
		m.fatigue = Mathf.Max(0f, m.fatigue * (1f - Mathf.Clamp(recovery * (1f - load), 0f, 1f)) + load);
	}

	// ---- life events (§4.8) -----------------------------------------------------------------------------

	private static void LifeEvents(ActYear ctx, BandLifeAnnualSummary summary, List<DepartureCandidate> candidates) {
		SimulatedArtist a = ctx.artist;
		int year = ctx.year;
		foreach (Musician m in ctx.present.ToList()) {
			string k = $"{m.personId}|{year}";
			int age = m.GetAge(year);

			// Substance (§4.8): ramps up from 1965, keyed to unreliability, fame and the scene.
			float personalFame = Mathf.Max(Mathf.Clamp(m.personalRecognition * 4f, 0f, 1f), ctx.fame * 0.6f);
			// Wealth reader 4 (§4.15): money, not the fame proxy, is what buys the habit.
			float exposure = MemberWealthService.Readers
				? Mathf.Max(MemberWealthService.SubstanceExposure(m, personalFame), ctx.fame * 0.6f) : personalFame;
			float era = SubstanceEra(year, a.primaryGenre);
			float onset = SubstanceOnsetRate * (1f - m.reliability) * (0.3f + exposure) * SceneSubstance(a.primaryGenre) *
				era * (0.5f + ctx.roadLoad);
			bool usingNow = m.substanceLoad >= 0.05f;
			float carryOn = usingNow ? Mathf.Clamp(SubstancePersistence * (0.6f + 0.8f * (1f - m.reliability)), 0f, 1f) * era : 0f;
			if (BandLife.Chance(k + "|substance", onset)) {
				bool first = m.substanceLoad < 0.05f;
				m.substanceLoad = Mathf.Clamp(m.substanceLoad + 0.15f + 0.15f * BandLife.Unit(k + "|dose"), 0f, 1f);
				if (first) { summary.substanceOnsets++; EmitPerson(ctx, m, "substance-onset", detail: F(m.substanceLoad)); }
			} else if (BandLife.Chance(k + "|substance-continues", carryOn)) {
				// Habit: a smaller dose on top of what is already there.
				m.substanceLoad = Mathf.Clamp(m.substanceLoad + 0.10f + 0.10f * BandLife.Unit(k + "|dose-continued"), 0f, 1f);
			} else if (m.substanceLoad > 0f) {
				m.substanceLoad = Mathf.Max(0f, m.substanceLoad * 0.85f - 0.01f);
			}
			if (m.substanceLoad > SubstanceDeathThreshold) m.substanceHeavyYears++;
			// With life exits on, the bust is rolled after the draft (below) and can put the member in jail.
			if (!BandLife.LifeExits && m.substanceLoad > 0.35f && BandLife.Chance(k + "|bust", 0.05f * m.substanceLoad * (0.3f + exposure))) {
				summary.busts++;
				EmitPerson(ctx, m, "bust", detail: F(m.substanceLoad));
				NotifyPlayer(ctx, m, "bust", DepartureKind.None, StrainCause.Reliability);
			}

			if (BandLife.WeeklyLifeExits) {
				// The weekly pass (OnWeek) rolls the exits; the year only counts who was eligible for the draft.
				if (DraftEligible(m, age, a)) summary.draftEligible++;
			} else if (ExitHazards(ctx, m, k, age, personalFame, exposure, era, summary, candidates)) continue;

			// Marriage and children: a partner off the road pulls toward home; a father is draft-exempt.
			bool single = m.partner == null || m.partner.state is PartnerState.Divorced or PartnerState.Separated;
			float ageRamp = age < 20 ? 0.2f : age <= 30 ? 1f : age <= 40 ? 0.5f : 0.15f;
			if (single && BandLife.Chance(k + "|marry", MarriageRate * ageRamp)) {
				bool partnerMale = BandLife.Unit(k + "|partner-sex") < (m.isMale ? 0.03f : 0.97f);
				m.partner = new MusicianPartner {
					name = People.FirstName($"{BandLife.WorldSeed}|{k}|partner", People.BackgroundOf(m), !partnerMale, elder: false), isMale = partnerMale,
					sinceYear = year, state = PartnerState.Married,
					sitsInOnSessions = BandLife.Chance(k + "|sits-in", 0.20f)
				};
				summary.marriages++;
				EmitPerson(ctx, m, "marriage", detail: m.partner.name);
				NotifyPlayer(ctx, m, "marriage", DepartureKind.None, StrainCause.Outsider);
			} else if (!single && m.partner.state == PartnerState.Married && !m.hasChildren &&
				BandLife.Chance(k + "|children", ChildrenRate)) {
				m.hasChildren = true;
				summary.children++;
				EmitPerson(ctx, m, "children");
			}
		}
	}

	private static bool DraftEligible(Musician m, int age, SimulatedArtist a) =>
		m.isMale && age >= 19 && age <= 26 && !m.hasChildren && !IsBritishAct(a);

	/// <summary>An annual hazard as one of <paramref name="steps"/> equal steps: that many draws leave the same survival as
	/// one annual draw.</summary>
	internal static float PeriodHazard(float annual, int steps) =>
		annual <= 0f ? 0f : annual >= 1f ? 1f : steps <= 1 ? annual : (float)(1.0 - Math.Pow(1.0 - annual, 1.0 / steps));   // double: a daily rate is ~1e-6

	/// <summary>The hazard for the pass this context belongs to: the player's daily pass (364 steps), the weekly pass (52),
	/// or the annual pass, which gets its rate untouched.</summary>
	private static float StepHazard(ActYear ctx, float annual) =>
		ctx.day >= 0 ? PeriodHazard(annual, DaysPerYear) : ctx.week >= 0 ? PeriodHazard(annual, 52) : annual;

	/// <summary>One keyed draw of an annual hazard at this context's clock. The annual and weekly passes use the plain keyed
	/// draw; the daily pass uses the finer one, because a daily rate can sit below the plain draw's 2^-24 step.</summary>
	private static bool RollHazard(ActYear ctx, string key, float annual) =>
		ctx.day >= 0 ? BandLife.ChanceFine(key, 1.0 - Math.Pow(1.0 - Mathf.Clamp(annual, 0f, 1f), 1.0 / DaysPerYear))
			: BandLife.Chance(key, StepHazard(ctx, annual));

	private static bool RollHazard(ActYear ctx, ulong keyPrefix, string keySuffix, float annual) =>
		ctx.day >= 0 ? BandLife.ChanceFineAfter(keyPrefix, keySuffix, 1.0 - Math.Pow(1.0 - Mathf.Clamp(annual, 0f, 1f), 1.0 / DaysPerYear))
			: BandLife.ChanceAfter(keyPrefix, keySuffix, StepHazard(ctx, annual));

	/// <summary>
	/// --weekly-life-exits: one week of deaths, the draft, busts, exhaustion and the §16 life exits for every act in scope,
	/// solo acts included. Inputs are the act's trailing-year evidence and the person's state as the last annual pass left
	/// it; each hazard is its annual rate converted to a week, keyed on the week.
	/// </summary>
	private static void WeeklyLifeExitPass(ActYear ctx, BandLifeAnnualSummary summary, List<DepartureCandidate> candidates) {
		SimulatedArtist a = ctx.artist;
		float era = SubstanceEra(ctx.year, a.primaryGenre);
		bool wealthReaders = MemberWealthService.Readers;
		float ctxFame60 = ctx.fame * 0.6f;
		for (int i = 0; i < ctx.present.Count; ) {
			Musician m = ctx.present[i];
			string k = ctx.day >= 0 ? $"{m.personId}|{ctx.year}|d{ctx.day}" : $"{m.personId}|{ctx.year}|w{ctx.week}";
			ulong kp = BandLife.UnitPrefix(k);
			int age = m.GetAge(ctx.year);
			float personalFame = Mathf.Max(Mathf.Clamp(m.personalRecognition * 4f, 0f, 1f), ctxFame60);
			float exposure = wealthReaders
				? Mathf.Max(MemberWealthService.SubstanceExposure(m, personalFame), ctxFame60) : personalFame;
			bool removed = ExitHazards(ctx, m, k, kp, age, personalFame, exposure, era, summary, candidates);
			if (!removed || (i < ctx.present.Count && ReferenceEquals(ctx.present[i], m))) i++;
		}
	}

	/// <summary>The exits a year (or, under --weekly-life-exits, a week) can bring: death, the draft, a bust, exhaustion and
	/// the §16 life exits. True when the person left the lineup. The annual pass passes the annual rates untouched.</summary>
	private static bool ExitHazards(ActYear ctx, Musician m, string k, int age, float personalFame, float exposure, float era,
		BandLifeAnnualSummary summary, List<DepartureCandidate> candidates) =>
		ExitHazards(ctx, m, k, BandLife.UnitPrefix(k), age, personalFame, exposure, era, summary, candidates);

	private static bool ExitHazards(ActYear ctx, Musician m, string k, ulong kp, int age, float personalFame, float exposure, float era,
		BandLifeAnnualSummary summary, List<DepartureCandidate> candidates) {
		SimulatedArtist a = ctx.artist;
		int year = ctx.year;
		bool weekly = ctx.week >= 0;
		{
			// Death (§4.8.2): four channels, rare early, the substance channel rising late. The 27 Club is an
			// outcome of where these inputs peak together, never a term keyed on age.
			float successTier = ctx.top40Now > 0 ? 1f : ctx.chartedNow > 0 ? 0.5f : 0f;
			float travel = TravelDeathRate * ctx.roadLoad * (0.3f + 2f * successTier);
			float illness = IllnessDeathRate * Mathf.Exp((age - 40) / 8f);
			float misadventure = MisadventureDeathRate * (0.5f + personalFame);
			float substance = m.substanceLoad > SubstanceDeathThreshold
				? SubstanceDeathRate * (m.substanceLoad - SubstanceDeathThreshold) * (1 + m.substanceHeavyYears) * era
				: 0f;
			float death = travel + illness + misadventure + substance;
			if (RollHazard(ctx, kp, "|death", death)) {
				float pick = BandLife.UnitAfter(kp, "|death-channel") * death;
				DeathChannel channel = (pick -= travel) < 0f ? DeathChannel.Travel : (pick -= illness) < 0f ? DeathChannel.Illness :
					(pick -= misadventure) < 0f ? DeathChannel.Misadventure : DeathChannel.Substance;
				m.lifeState = MemberLifeState.Deceased;
				m.deathYear = year;
				m.deathChannel = channel;
				summary.deathsByChannel[(int)channel]++;
				if (ctx.everCharted) summary.deathsCharting++;
				ctx.present.Remove(m);
				candidates.Add(new DepartureCandidate { ctx = ctx, leaver = m, kind = DepartureKind.Death, channel = channel });
				return true;
			}

			// The draft (§4.8.1): the real induction curve, scaled by one exposure factor.
			if (DraftEligible(m, age, a)) {
				if (!weekly) summary.draftEligible++;
				if (RollHazard(ctx, kp, "|draft", DraftActExposure * DraftCurve.Hazard(year))) {
					m.lifeState = MemberLifeState.Drafted;
					m.lifeStateUntilYear = year + 2;
					if (weekly) m.lifeStateUntilWeek = ctx.week + 104;
					summary.drafted++;
					if (ctx.everCharted) summary.draftedCharting++;
					ctx.present.Remove(m);
					candidates.Add(new DepartureCandidate { ctx = ctx, leaver = m, kind = DepartureKind.Service });
					return true;
				}
			}

			// Busts (§16): police attention follows the habit and the name. Half the busts end in a year inside.
			if (BandLife.LifeExits && m.substanceLoad >= BustLoadFloor &&
				RollHazard(ctx, kp, "|bust", BustRate * m.substanceLoad * (0.3f + exposure) * BustClimate(a, year))) {
				summary.busts++;
				EmitPerson(ctx, m, "bust", detail: F(m.substanceLoad));
				NotifyPlayer(ctx, m, "bust", DepartureKind.None, StrainCause.Reliability);
				if (BandLife.ChanceAfter(kp, "|jailed", BustJailShare)) {
					summary.jailed++;
					LifeExit(ctx, m, DepartureKind.Busted, StrainCause.Reliability, candidates, MemberLifeState.Jailed, year + 1);
					return true;
				}
			}

			// Exhaustion: the road wears a short fuse down. A writer or studio hand stays for the records.
			// Phase 4f: the hazard reads the recovering fatigue level, not the lifetime counter (§4.16).
			float wear = BandLife.RoadFatigue ? FatigueAt(ctx, m) : RoadYearsAt(ctx, m);
			float exhaustion = (BandLife.RoadFatigue ? FatigueExhaustionRate : ExhaustionRate) * wear * (1f - m.temperament) *
				Mathf.Clamp((age - 18) / 16f, 0.2f, 1.3f);
			if (m.lifeState == MemberLifeState.Active && RollHazard(ctx, kp, "|exhaustion", exhaustion)) {
				summary.exhaustion++;
				// Wealth reader 1: a member who can afford it stops touring rather than quitting (the 1966 Beatles).
				bool studioRole = ctx.constitution != LineupConstitution.Solo && (m.isPrimaryWriter || m.studioEfficiency > 0.6f) ||
					MemberWealthService.CanAffordStudioOnly(m);
				if (studioRole) {
					m.lifeState = MemberLifeState.StudioOnly;
					EmitPerson(ctx, m, "studio-only", kind: DepartureKind.StudioOnly, cause: StrainCause.Burnout);
					NotifyPlayer(ctx, m, "studio-only", DepartureKind.StudioOnly, StrainCause.Burnout);
				} else {
					m.lifeState = MemberLifeState.Retired;
					ctx.present.Remove(m);
					candidates.Add(new DepartureCandidate { ctx = ctx, leaver = m, kind = DepartureKind.LifeEvent, cause = StrainCause.Burnout });
					return true;
				}
			}

			return BandLife.LifeExits && TryLifeExit(ctx, m, kp, age, successTier, summary, candidates);
		}
	}

	private static float SubstanceEra(int year) => year <= 1964 ? 0.25f : year switch {
		1965 => 0.40f, 1966 => 0.60f, 1967 => 0.85f, _ => 1.0f
	};

	/// <summary>The era ramp, except that with life exits on Jazz runs flat at its decade mean (§16.2).</summary>
	private static float SubstanceEra(int year, Genre g) =>
		BandLife.LifeExits && FamilyOf(g) == GenreFamily.Jazz ? JazzSubstanceEra : SubstanceEra(year);

	/// <summary>How hard the police are looking: London's Drug Squad from 1966, a flat climate in the US.</summary>
	private static float BustClimate(SimulatedArtist a, int year) => !IsBritishAct(a) ? 1.0f : year >= 1966 ? 1.6f : 0.5f;

	/// <summary>The LSD years, for the substance side of a breakdown.</summary>
	private static float Psychedelia(int year) => year >= 1967 ? 1.0f : year == 1966 ? 0.5f : 0f;

	/// <summary>Faith and the scene it lives in: who might leave the music for the church.</summary>
	private static float FaithScene(Genre g) => FamilyOf(g) switch {
		GenreFamily.Gospel => 1.0f,
		GenreFamily.RhythmAndSoul => 0.6f,
		GenreFamily.Country or GenreFamily.Blues => 0.4f,
		_ => 0.1f
	};

	/// <summary>
	/// The life exits after exhaustion (§16), at most one a person a year: injury, breakdown, the church, session
	/// work, a steady job, family, school. Each is a keyed hazard on what the sim already knows about the person; a
	/// group-only exit doesn't apply to a solo act, whose unknown quitting is already a quiet dissolution.
	/// </summary>
	private static bool TryLifeExit(ActYear ctx, Musician m, ulong kp, int age, float successTier,
		BandLifeAnnualSummary summary, List<DepartureCandidate> candidates) {
		SimulatedArtist a = ctx.artist;
		int year = ctx.year;
		bool group = ctx.constitution != LineupConstitution.Solo;
		bool active = m.lifeState == MemberLifeState.Active;

		// Injury: most road crashes didn't kill anyone. Same inputs as the travel death channel.
		if (active && RollHazard(ctx, kp, "|injury", InjuryRate * ctx.roadLoad * (0.3f + 2f * successTier))) {
			summary.injuries++;
			if (BandLife.ChanceAfter(kp, "|injury-career", InjuryCareerEndingShare))
				LifeExit(ctx, m, DepartureKind.Injured, StrainCause.Burnout, candidates, MemberLifeState.Retired);
			else
				LifeExit(ctx, m, DepartureKind.Injured, StrainCause.Burnout, candidates, MemberLifeState.Injured, year + 1);
			return true;
		}

		// Breakdown: the habit in the acid years, or the pressure of a name on a worn-out short fuse. A writer or studio
		// hand stays for the records (Brian Wilson, 1964); anyone else is gone (Barrett, Spence).
		float shortFuse = (1f - m.temperament) * (1f - m.temperament);
		float acid = 3f * Mathf.Max(0f, m.substanceLoad - 0.25f) * Psychedelia(year);
		float pressure = Mathf.Clamp(FatigueAt(ctx, m) / 3f, 0f, 1f) * ctx.fame;
		if (active && RollHazard(ctx, kp, "|breakdown", BreakdownRate * shortFuse * (acid + pressure))) {
			summary.breakdowns++;
			if (group && (m.isPrimaryWriter || m.studioEfficiency > 0.6f)) {
				m.lifeState = MemberLifeState.StudioOnly;
				EmitPerson(ctx, m, "studio-only", kind: DepartureKind.StudioOnly, cause: StrainCause.Burnout, detail: "breakdown");
				NotifyPlayer(ctx, m, "studio-only", DepartureKind.StudioOnly, StrainCause.Burnout);
				return false;
			}
			LifeExit(ctx, m, DepartureKind.Breakdown, StrainCause.Burnout, candidates, MemberLifeState.Retired);
			return true;
		}

		// The church: a devout few, mostly from the gospel side of the street; a habit can be what sends them.
		if (IsDevout(m.personId) &&
			RollHazard(ctx, kp, "|church", ChurchRate * FaithScene(a.primaryGenre) * (1f + 2f * m.substanceLoad) * (age >= 22 ? 1f : 0.5f))) {
			LifeExit(ctx, m, DepartureKind.Church, StrainCause.Direction, candidates, MemberLifeState.Retired);
			return true;
		}
		if (!group || !active) return false;

		// Session work: a strong player in an act going nowhere takes the steady studio money. Sidemen are pros already.
		if (m.technicalSkill >= SessionSkillBar) {
			float skill = (m.technicalSkill - SessionSkillBar) / (1f - SessionSkillBar);
			float p = SessionRate * skill * (1f - ctx.fame) * (ctx.chartedNow > 0 ? 0.3f : 1f) *
				(1f - Mathf.Clamp(m.personalRecognition * 10f, 0f, 1f)) * (m.isLeadVocalist ? 0.3f : 1f) *
				(ctx.constitution == LineupConstitution.LeaderAndSidemen && !m.isBandLeader ? 1.5f : 1f);
			if (RollHazard(ctx, kp, "|session", p)) {
				LifeExit(ctx, m, DepartureKind.SessionWork, StrainCause.CreditAndMoney, candidates);
				return true;
			}
		}

		// A steady job: the band isn't paying and the factory is. The early-decade exit for unknown acts.
		if (ctx.chartedNow == 0) {
			float ageJob = age < 18 ? 0.2f : age <= 21 ? 0.7f : age <= 30 ? 1f : age <= 40 ? 0.6f : 0.3f;
			float jobEra = year <= 1964 ? 1f : year switch { 1965 => 0.9f, 1966 => 0.8f, _ => 0.7f };
			float p = DayJobRate * (1f - MemberWealthService.Norm(m)) * (ctx.everCharted ? 0.3f : 1f) * ageJob *
				(1.2f - m.ambition) * jobEra * (string.IsNullOrEmpty(a.labelId) ? 1f : 0.6f);
			if (RollHazard(ctx, kp, "|day-job", p)) {
				LifeExit(ctx, m, DepartureKind.DayJob, StrainCause.CreditAndMoney, candidates, MemberLifeState.Retired);
				return true;
			}
		}

		// Family: a parent's illness, the family business, a household that needs them home.
		bool married = m.partner?.state == PartnerState.Married;
		float famAge = age < 22 ? 0.5f : age <= 30 ? 1f : age <= 45 ? 1.4f : 1f;
		float home = m.hasChildren ? 1.5f : married ? 1.2f : 1f;
		if (RollHazard(ctx, kp, "|family", FamilyRate * famAge * home * (ctx.everCharted ? 0.5f : 1f))) {
			LifeExit(ctx, m, DepartureKind.Family, StrainCause.Outsider, candidates);
			return true;
		}

		// School: parents pull a teenager out; at 18-20 it's college, and in the draft years a student deferment.
		if (age <= 20) {
			float deferment = m.isMale && age >= 18 && year >= 1965 && year <= 1968 && !IsBritishAct(a) ? 1.4f : 1f;
			float p = SchoolRate * (ctx.everCharted ? 0.3f : 1f) * (1f - 0.5f * m.ambition) * deferment;
			if (RollHazard(ctx, kp, "|school", p)) {
				LifeExit(ctx, m, DepartureKind.School, StrainCause.Outsider, candidates, MemberLifeState.Retired);
				return true;
			}
		}
		return false;
	}

	/// <summary>A life exit leaves the lineup now and is resolved with the other non-strain departures. A temporary
	/// absence carries the year the person comes back, exactly as the draft does.</summary>
	private static void LifeExit(ActYear ctx, Musician m, DepartureKind kind, StrainCause cause, List<DepartureCandidate> candidates,
		MemberLifeState state = MemberLifeState.Active, int untilYear = 0) {
		m.lifeState = state;
		if (IsAwayState(state)) {
			m.lifeStateUntilYear = untilYear;
			// Weekly exits: the same term counted from this week, not from the year-end pass.
			if (ctx.week >= 0) m.lifeStateUntilWeek = ctx.week + 52 * (untilYear - ctx.year);
		}
		ctx.present.Remove(m);
		candidates.Add(new DepartureCandidate { ctx = ctx, leaver = m, kind = kind, cause = cause });
	}

	/// <summary>Away for a while and coming back: the draft, a jail term, an injury.</summary>
	private static bool IsAwayState(MemberLifeState s) => s is MemberLifeState.Drafted or MemberLifeState.Jailed or MemberLifeState.Injured;

	private static float SceneSubstance(Genre g) => FamilyOf(g) switch {
		GenreFamily.Rock or GenreFamily.Jazz or GenreFamily.Blues => 1.6f,
		GenreFamily.RhythmAndSoul or GenreFamily.Country => 1.0f,
		GenreFamily.Gospel or GenreFamily.Classical or GenreFamily.NonMusic => 0.3f,
		_ => 0.7f
	};

	/// <summary>Historical chance that a man inducted in <paramref name="inductedYear"/> dies in service over his
	/// two-year term (WorldEventsDirective §4: National Archives casualty totals × 30% draftee share, split evenly
	/// between the induction year and the year before, over Data/DraftInductions.csv).</summary>
	public static float ServiceDeathTermChance(int inductedYear) => inductedYear switch {
		1964 => 325f / 112386f,
		1965 => 1256f / 230991f,
		1966 => 2688f / 382010f,
		1967 => 4289f / 228263f,
		1968 => 4352f / 296406f,
		1969 => 2724f / 283586f,
		_ => 0f
	};

	/// <summary>Per-step service-death hazard spread across a two-year draft term (104 weeks or 2 annual checks).</summary>
	public static double ServiceDeathStepHazard(int inductedYear, bool weekly) {
		double term = ServiceDeathTermChance(inductedYear);
		if (term <= 0) return 0;
		return 1.0 - Math.Pow(1.0 - term, 1.0 / (weekly ? 104.0 : 2.0));
	}

	/// <summary>A drafted member of one of the player's acts died in service (only under --enable-service-deaths). The world-events
	/// card brings the player the news.</summary>
	public static Action<SimulatedArtist, Musician, int> OnPlayerServiceDeath;

	/// <summary>One man's death in service: his state, the act's history and line-up, and the news.</summary>
	internal static void RecordServiceDeath(Musician m, SimulatedArtist old, bool inPool, int year, int week, BandLifeAnnualSummary summary) {
		m.lifeState = MemberLifeState.Deceased;
		m.isActive = false;
		m.deathYear = year;
		m.deathChannel = DeathChannel.Service;
		m.lifeStateUntilWeek = 0;
		if (summary != null) summary.deathsByChannel[(int)DeathChannel.Service]++;
		if (old != null) {
			old.careerEvents ??= new List<string>();
			old.careerEvents.Add($"{year}: {m.FullName} killed in service");
			if (!inPool) {
				old.alumni ??= new List<AlumniRecord>();
				old.alumni.Add(new AlumniRecord {
					personId = m.personId, name = m.FullName, role = m.primaryRole, joinedYear = m.joinedYear,
					leftYear = year, reason = "Killed in service", departureKind = DepartureKind.Death,
					wasLeadVocalist = m.isLeadVocalist, wasWriter = m.isPrimaryWriter
				});
				GroupWriterRealism.OnPresenceChanged(old);
				AfterLineupChange(old, year, 0f);
			}
		}
		// Emit BEFORE taking from PersonPool so PlayerDesk.OnBandLifeSignal can resolve the person record.
		Emit(new BandLifeEvent {
			year = year, week = week, artistId = old?.artistId, stageName = old?.stageName,
			personId = m.personId, personName = m.FullName, eventType = "departure",
			kind = DepartureKind.Death, channel = DeathChannel.Service, detail = "service",
			applied = true, playerOwned = old?.isPlayerOwned == true
		});
		if (inPool) PersonPool.Take(m.personId);
		if (old?.isPlayerOwned == true) OnPlayerServiceDeath?.Invoke(old, m, year);
	}

	/// <summary>Rolls keyed service-death hazards for every drafted man (both dormant on-roster voices and men held in
	/// PersonPool). Runs BEFORE ReturnDraftees / ReturnAway so a dead draftee is never returned to the lineup.</summary>
	internal static int CheckServiceDeaths(int year, int week, BandLifeAnnualSummary summary) {
		if (!BandLife.ServiceDeaths) return 0;
		bool weekly = week >= 0;
		int deaths = 0;
		bool Dies(Musician m) {
			if (m == null || m.lifeState != MemberLifeState.Drafted) return false;
			if (weekly ? m.lifeStateUntilWeek <= 0 : m.lifeStateUntilWeek != 0) return false;
			int inducted = m.lifeStateUntilYear > 0 ? m.lifeStateUntilYear - 2 : year;
			double hazard = ServiceDeathStepHazard(inducted, weekly);
			if (hazard <= 0) return false;
			string key = weekly ? $"{m.personId}|service-death|w|{week}" : $"{m.personId}|service-death|y|{year}";
			return BandLife.ChanceFine(key, hazard);
		}
		if (ArtistManager.Instance != null)
			foreach (SimulatedArtist a in ArtistManager.Instance.GetAllArtists().OrderBy(x => x.artistId, StringComparer.Ordinal))
				if (a?.members != null)
					foreach (Musician m in a.members.OrderBy(x => x.personId, StringComparer.Ordinal).ToList())
						if (Dies(m)) { RecordServiceDeath(m, a, inPool: false, year, week, summary); deaths++; }
		foreach (PooledPerson p in PersonPool.Ordered().ToList())
			if (Dies(p.person)) {
				RecordServiceDeath(p.person, p.lastArtistId != null ? ArtistManager.Instance?.GetArtist(p.lastArtistId) : null, inPool: true, year, week, summary);
				deaths++;
			}
		return deaths;
	}

	/// <summary>Draftees whose two years are up come home -- and, with life exits (§16), the jailed and the injured
	/// whose year is up: back to their act if it still exists and still wants them, otherwise into the pool as a free
	/// agent.</summary>
	private static void ReturnDraftees(int year, BandLifeAnnualSummary summary) =>
		// A term set by the weekly pass (--weekly-life-exits) ends on its week, not here.
		ReturnAway(year, summary, m => m.lifeStateUntilWeek == 0 && m.lifeStateUntilYear <= year);

	internal static void ReturnAway(int year, BandLifeAnnualSummary summary, Func<Musician, bool> due) {
		// Observe scope (or a voice the act waited for): the person never left the lineup; they simply come back to it.
		foreach (SimulatedArtist a in ArtistManager.Instance.GetAllArtists())
			if (a?.members != null)
				foreach (Musician m in a.members)
					if (IsAwayState(m.lifeState) && due(m)) { CountReturn(m, summary); GroupWriterRealism.OnPresenceChanged(a); }
		if (PersonPool.Count == 0) return;
		List<PooledPerson> returning = null;
		foreach (PooledPerson p in PersonPool.Ordered()) {
			if (IsAwayState(p.person.lifeState) && due(p.person)) (returning ??= new List<PooledPerson>()).Add(p);
		}
		if (returning == null) return;
		foreach (PooledPerson p in returning) {
			Musician m = p.person;
			MemberLifeState wasAway = m.lifeState;
			CountReturn(m, summary);
			SimulatedArtist old = ArtistManager.Instance.GetArtist(p.lastArtistId);
			bool wanted = old != null && old.lifecycleStatus == ArtistLifecycleStatus.Active && Applies(old) && SceneSourceService.CanJoinFromPool(m, old) &&
				(old.members.Count(x => x.isActive) < 4 || BandLife.Chance($"{m.personId}|{year}|rejoin", 0.5f));
			if (!wanted) { p.sinceYear = year; p.leftAs = DepartureKind.None; continue; }
			PersonPool.Take(m.personId);
			AlumniRecord stint = old.alumni?.LastOrDefault(r => r.personId == m.personId);
			JoinAct(m, old, stint?.role ?? m.primaryRole, stint?.wasLeadVocalist == true, stint?.wasWriter == true, year);
			old.alumni?.Remove(stint);
			old.careerEvents.Add(wasAway switch {
				MemberLifeState.Jailed => $"{year}: {m.FullName} out of jail and back",
				MemberLifeState.Injured => $"{year}: {m.FullName} back on their feet",
				_ => $"{year}: {m.FullName} back from the service"
			});
			AfterLineupChange(old, year, MoraleHoneymoon * 0.5f);
			Emit(new BandLifeEvent { year = year, artistId = old.artistId, stageName = old.stageName, personId = m.personId,
				personName = m.FullName, eventType = wasAway == MemberLifeState.Drafted ? "draft-return" : "life-return",
				detail = wasAway.ToString(), applied = true, playerOwned = old.isPlayerOwned });
		}
	}

	private static void CountReturn(Musician m, BandLifeAnnualSummary summary) {
		if (m.lifeState == MemberLifeState.Drafted) summary.draftReturns++; else summary.lifeReturns++;
		m.lifeState = MemberLifeState.Active;
		m.lifeStateUntilWeek = 0;
	}

	// ---- morale (§4.5) ------------------------------------------------------------------------------------

	private static void UpdateMorale(ActYear ctx) {
		SimulatedArtist a = ctx.artist;
		int flops = Mathf.Max(0, ctx.releasesNow - ctx.chartedNow);
		float m = a.morale * MoraleRelax
			+ MoraleTop40 * Mathf.Min(2, ctx.top40Now) + MoraleCharted * Mathf.Min(3, ctx.chartedNow)
			- MoraleFlop * Mathf.Min(4, flops)
			- (ctx.roadLoad > 0.65f ? MoraleRoad : 0f);
		a.morale = Mathf.Clamp(m, MoraleMin, MoraleMax);
	}

	// ---- romance (§4.9) -------------------------------------------------------------------------------------

	private static void Romance(ActYear ctx, BandLifeAnnualSummary summary) {
		SimulatedArtist a = ctx.artist;
		int year = ctx.year;
		List<Musician> people = ctx.present;
		for (int i = 0; i < people.Count; i++) for (int j = i + 1; j < people.Count; j++) {
			Musician x = people[i], y = people[j];
			string pk = $"{PairKey(x, y)}|{year}";
			bool couple = x.partner?.personId == y.personId && y.partner?.personId == x.personId &&
				x.partner.state is PartnerState.Married or PartnerState.Seeing;
			if (couple) {
				if (BandLife.Chance(pk + "|couple-end", CoupleBreakupRate)) {
					x.partner.state = PartnerState.Separated; y.partner.state = PartnerState.Separated;
					MemberRelation e = Edge(a, x, y);
					AddStrain(e, StrainCause.Romance, 0.50f, year);
					foreach (Musician z in people) if (z != x && z != y) {
						AddStrain(Edge(a, x, z), StrainCause.Romance, 0.08f, year);
						AddStrain(Edge(a, y, z), StrainCause.Romance, 0.08f, year);
					}
					summary.coupleBreakups++;
					EmitPair(ctx, x, y, "couple-ended", StrainCause.Romance, e.strain);
				} else {
					a.morale = Mathf.Min(MoraleMax, a.morale + 0.03f);
				}
				continue;
			}
			bool xFree = x.partner == null || x.partner.state is PartnerState.Divorced or PartnerState.Separated;
			bool yFree = y.partner == null || y.partner.state is PartnerState.Divorced or PartnerState.Separated;
			int together = Mathf.Max(1, year - Mathf.Max(x.joinedYear, y.joinedYear));
			if (xFree && yFree) {
				float mixed = x.isMale != y.isMale ? 1f : 0.25f;
				if (BandLife.Chance(pk + "|couple", InBandCoupleRate * Mathf.Sqrt(together) * mixed)) {
					x.partner = new MusicianPartner { name = y.FullName, personId = y.personId, isMale = y.isMale, sinceYear = year, state = PartnerState.Seeing };
					y.partner = new MusicianPartner { name = x.FullName, personId = x.personId, isMale = x.isMale, sinceYear = year, state = PartnerState.Seeing };
					summary.couples++;
					// Most acts of the era kept a same-sex relationship from the press: it stays rumour (§9 open item).
					EmitPair(ctx, x, y, x.isMale == y.isMale ? "couple-rumoured" : "couple", StrainCause.Romance, 0f);
				}
			}
			// An affair: one member with another member's partner. Created secret, carrying no strain until found.
			TryAffair(ctx, x, y, pk + "|xy", summary);
			TryAffair(ctx, y, x, pk + "|yx", summary);
		}
		// Discovery: road time and press attention bring it out.
		if (a.relations != null)
			foreach (MemberRelation e in a.relations.Where(r => r.secret).ToList()) {
				if (!BandLife.Chance($"{e.personA}|{e.personB}|{year}|discover", AffairDiscoveryRate * (0.5f + ctx.roadLoad + ctx.fame))) continue;
				DiscoverAffair(a, e, year, ctx, summary);
			}
	}

	private static void TryAffair(ActYear ctx, Musician a, Musician b, string key, BandLifeAnnualSummary summary) {
		if (b.partner == null || b.partner.state is not (PartnerState.Married or PartnerState.Seeing)) return;
		if (b.partner.personId == a.personId) return;
		MemberRelation existing = FindEdge(ctx.artist, a, b);
		if (existing?.secret == true) return;
		float hazard = AffairRate * (1f - a.loyalty) * a.ego * ctx.roadLoad * (0.3f + ctx.fame);
		if (!BandLife.Chance(key + "|affair", hazard)) return;
		MemberRelation e = Edge(ctx.artist, a, b);
		e.secret = true;
		e.secretAgainstPersonId = b.personId;
		e.lastEventYear = ctx.year;
		summary.affairs++;
		EmitPair(ctx, a, b, "affair", StrainCause.Romance, 0f);
		NotifyPlayer(ctx, a, "affair-secret", DepartureKind.None, StrainCause.Romance, b);
	}

	/// <summary>The affair comes out: the wronged member's partnership ends and Romance strain spikes on the edge.
	/// Also the Band Room's "tell him" verb.</summary>
	public static void DiscoverAffair(SimulatedArtist a, MemberRelation e, int year) => DiscoverAffair(a, e, year, null, null);

	private static void DiscoverAffair(SimulatedArtist a, MemberRelation e, int year, ActYear ctx, BandLifeAnnualSummary summary) {
		e.secret = false;
		Musician wronged = a.members.FirstOrDefault(m => m.personId == e.secretAgainstPersonId);
		Musician other = a.members.FirstOrDefault(m => m.personId == e.Other(e.secretAgainstPersonId));
		if (wronged?.partner != null) wronged.partner.state = wronged.partner.state == PartnerState.Married ? PartnerState.Divorced : PartnerState.Separated;
		AddStrain(e, StrainCause.Romance, 0.60f, year);
		if (summary != null) summary.discoveries++;
		var evt = new BandLifeEvent { year = year, artistId = a.artistId, stageName = a.stageName, personId = wronged?.personId,
			personName = wronged?.FullName, otherPersonId = other?.personId, eventType = "affair-discovered",
			cause = StrainCause.Romance, strain = e.strain, applied = true, playerOwned = a.isPlayerOwned,
			everCharted = a.charted > 0, constitution = ConstitutionOf(a) };
		Emit(evt);
		if (a.isPlayerOwned) OnPlayerSignal?.Invoke(evt);
	}

	// ---- strain (§4.4) -------------------------------------------------------------------------------------

	/// <summary>One step of pair strain. The annual pass steps with (StrainRetention, 1); the weekly pass with the 52nd root of
	/// the retention and the gain that makes 52 weeks of the same evidence land on the annual level.</summary>
	private static void AccrueStrain(ActYear ctx, float retention, float gain, bool emitPairs) {
		SimulatedArtist a = ctx.artist;
		List<Musician> people = ctx.present;
		int count = people.Count;
		double totalRecognitionSum = 0d;
		float minTemp = count > 0 ? people[0].temperament : 1f;
		Musician leader = null;
		if (strainCreditSharesBuffer.Length < count) strainCreditSharesBuffer = new float[count * 2];
		for (int i = 0; i < count; i++) {
			Musician m = people[i];
			totalRecognitionSum += m.personalRecognition;
			if (m.temperament < minTemp) minTemp = m.temperament;
			if (leader == null && m.isBandLeader) leader = m;
			strainCreditSharesBuffer[i] = CompositionCatalogService.GetStintCreditShare(m.personId, a);
		}
		float totalRecognition = (float)totalRecognitionSum;
		leader ??= people[0];
		bool hasSpotDenom = totalRecognition > 0.005f;
		float equalSpot = 1f / count;
		// --sustained-hit-solvent: prior hit years add to the success that holds the group together (exactly ctx.success when off).
		float held = ctx.success + BandLife.SustainedHitSolvent * a.hitTenure;
		float cohesionSolvent = ctx.restingCohesion * SolventCohesionWeight;
		float solvent = (held + cohesionSolvent) * SolventScale;
		float scale = ctx.constitution switch {
			LineupConstitution.LeaderAndSidemen => SidemanStrainScale,
			LineupConstitution.NameOwned => NameOwnedStrainScale,
			_ => 1f
		} * (ctx.honeymoon ? 0.5f : 1f);
		float scaleWorkFactor = scale * ctx.workFactor * StrainScale;
		float projectFriction = ProjectFrictionWeight * Mathf.Sqrt(ctx.releasesNow);
		bool isLeaderAndSidemen = ctx.constitution == LineupConstitution.LeaderAndSidemen;
		bool wealthReaders = MemberWealthService.Readers;
		bool spotlightTenureExempt = BandLife.SpotlightTenureExempt && a.hitTenure > 0f;
		float moneyFactor = 0.25f + 0.75f * ctx.money;
		bool emitNow = emitPairs && OnPairTerms != null;

		var incoming = strainIncomingBuffer;
		for (int i = 0; i < count; i++) for (int j = i + 1; j < count; j++) {
			Musician x = people[i], y = people[j];
			// Leader and sidemen: only the leader's edges exist; sidemen are employees, not partners.
			if (isLeaderAndSidemen && x != leader && y != leader) continue;
			Array.Clear(incoming, 0, incoming.Length);

			// Each cause is computed RAW (unweighted) and then weighted, so calibration can replay the level offline.
			// CreditAndMoney: this act's credit share gap (the per-stint ledger), felt by the member with less,
			// in proportion to how much they want it -- a contented sideman generates nothing.
			float shareX = strainCreditSharesBuffer[i];
			float shareY = strainCreditSharesBuffer[j];
			float resentY = Mathf.Max(0f, shareX - shareY) * y.ambition * y.ego * (0.3f + 0.7f * y.creativity);
			float resentX = Mathf.Max(0f, shareY - shareX) * x.ambition * x.ego * (0.3f + 0.7f * x.creativity);
			float creditRaw = Mathf.Max(resentX, resentY) * moneyFactor
				+ MemberWealthService.WealthGapGrievance(x, y); // wealth reader 2: the money grievance

			// Spotlight: has the public learned one name? Read on spotlight SHARE, never raw recognition (§2.4).
			float spotX = hasSpotDenom ? x.personalRecognition / totalRecognition : equalSpot;
			float spotY = hasSpotDenom ? y.personalRecognition / totalRecognition : equalSpot;
			float spotlightRaw = Mathf.Abs(spotX - spotY) * Mathf.Max(x.ego, y.ego) * ctx.fame;

			// Direction: until identity lives on people (Phase 7), the distance between what each member brings to
			// the act's experimental appetite and its commercial pragmatism.
			float dExp = (0.5f * x.musicalVersatility + 0.4f * x.creativity + 0.1f * x.ego) - (0.5f * y.musicalVersatility + 0.4f * y.creativity + 0.1f * y.ego);
			float dPrag = (0.4f * x.reliability + 0.3f * (1f - x.creativity) + 0.3f * x.loyalty) - (0.4f * y.reliability + 0.3f * (1f - y.creativity) + 0.3f * y.loyalty);
			float directionRaw = Mathf.Sqrt(dExp * dExp + dPrag * dPrag) * (0.5f + Mathf.Max(x.creativity, y.creativity));
			// Phase 7: once identity lives on people, half of Direction is the distance between what they want to be.
			directionRaw = MemberIdentityService.DirectionRaw(directionRaw, x, y);

			// Reliability: sign fixed (§2.10) -- high temperament is even-tempered, so the DRAMA term is (1 - t).
			float reliabilityRaw = Mathf.Max(1f - x.reliability, 1f - y.reliability) * Mathf.Max(1f - x.temperament, 1f - y.temperament);
			float substanceRaw = Mathf.Max(x.substanceLoad, y.substanceLoad);

			// Outsider: a partner who sits in on the sessions.
			float outsiderRaw = x.partner?.sitsInOnSessions == true && x.partner.state == PartnerState.Married ||
				y.partner?.sitsInOnSessions == true && y.partner.state == PartnerState.Married ? 1f : 0f;

			MemberRelation existing = FindEdge(a, x, y);
			float rivalry = existing?.rivalry ?? 0f;
			incoming[(int)StrainCause.CreditAndMoney] = CreditMoneyWeight * creditRaw + rivalry * RivalryToCredit;
			incoming[(int)StrainCause.Spotlight] = SpotlightWeight * spotlightRaw;
			incoming[(int)StrainCause.Direction] = DirectionWeight * directionRaw + projectFriction + rivalry * RivalryToDirection;
			incoming[(int)StrainCause.Reliability] = ReliabilityWeight * reliabilityRaw + SubstanceReliabilityWeight * substanceRaw;
			incoming[(int)StrainCause.Outsider] = PartnerOutsiderWeight * outsiderRaw;
			float strainBefore = existing?.strain ?? 0f;

			float total = 0f;
			for (int c = 0; c < incoming.Length; c++) { incoming[c] *= scaleWorkFactor; total += incoming[c]; }
			// --spotlight-tenure-exempt (Band Breakup Expansion §1.1): years of hits hold a group together, but not against a
			// lead the public already knows by name. A Spotlight edge with a solo-viable lead keeps only this year's success.
			float pairHeld = held, pairBase = solvent;
			if (spotlightTenureExempt && IsSpotlightEdgeWithSoloLead(ctx, x, y, incoming)) {
				pairHeld = ctx.success;
				pairBase = (pairHeld + cohesionSolvent) * SolventScale;
			}
			// Wealth reader 1: the act's success absorbs less of a rich member's strain -- they don't need the band.
			float pairSolvent = wealthReaders
				? (pairHeld * MemberWealthService.SuccessSolventFactor(x, y) + cohesionSolvent) * SolventScale
				: pairBase;
			float excess = Mathf.Max(0f, total - pairSolvent);
			if (emitNow)
				OnPairTerms(new PairTermRow {
					year = ctx.year, artistId = a.artistId, everCharted = ctx.everCharted, chartedNow = ctx.chartedNow, top40Now = ctx.top40Now,
					constitution = ctx.constitution, personA = x.personId, personB = y.personId, creditRaw = creditRaw, spotlightRaw = spotlightRaw,
					directionRaw = directionRaw, projectFriction = projectFriction, reliabilityRaw = reliabilityRaw, substanceRaw = substanceRaw,
					outsiderRaw = outsiderRaw, rivalry = rivalry, scale = scale, workFactor = ctx.workFactor, solvent = pairSolvent,
					strainBefore = strainBefore, strainAfter = existing == null && excess <= 0f ? 0f : Mathf.Clamp(strainBefore * StrainRetention + excess, 0f, 1f), creditShareA = shareX, creditShareB = shareY,
					temperamentA = x.temperament, temperamentB = y.temperament, loyaltyA = x.loyalty, loyaltyB = y.loyalty,
					egoA = x.ego, egoB = y.ego, ambitionA = x.ambition, ambitionB = y.ambition, reliabilityA = x.reliability,
					reliabilityB = y.reliability, substanceA = x.substanceLoad, substanceB = y.substanceLoad, spotA = spotX, spotB = spotY,
					recognitionA = x.personalRecognition, recognitionB = y.personalRecognition, wealthA = x.wealth, wealthB = y.wealth,
					soloViableA = IsSoloViable(x, a, ctx.year), soloViableB = IsSoloViable(y, a, ctx.year),
					writerA = x.isPrimaryWriter, writerB = y.isPrimaryWriter, leadA = x.isLeadVocalist, leadB = y.isLeadVocalist
				});
			if (existing == null && excess <= 0f) continue;
			MemberRelation e = existing ?? Edge(a, x, y);
			e.strain *= retention;
			for (int c = 0; c < e.causeWeight.Length; c++) e.causeWeight[c] *= retention;
			if (excess > 0f) {
				float added = excess * gain;
				e.strain = Mathf.Clamp(e.strain + added, 0f, 1f);
				for (int c = 0; c < incoming.Length; c++) e.causeWeight[c] += added * incoming[c] / total;
				e.lastEventYear = ctx.year;
			}
		}

		// Burnout is shared, not a grudge: it lands on the weakest relationship in the room.
		float burnoutRaw = ctx.roadLoad * (1f - minTemp) * (ctx.honeymoon ? 0.5f : 1f);
		float burnout = BurnoutWeight * burnoutRaw;
		if (emitNow && count >= 2) {
			var byTemper = people.OrderBy(m => m.temperament).ThenBy(m => m.personId, StringComparer.Ordinal).ToList();
			OnPairTerms(new PairTermRow { year = ctx.year, artistId = a.artistId, everCharted = ctx.everCharted, chartedNow = ctx.chartedNow,
				top40Now = ctx.top40Now, constitution = ctx.constitution, burnoutRow = true, burnoutRaw = burnoutRaw, morale = a.morale,
				burnoutDefaultA = byTemper[0].personId, burnoutDefaultB = byTemper[1].personId, solvent = solvent });
		}
		if (burnout > 0.005f && count >= 2) {
			MemberRelation weakest = null;
			if (a.relations != null) {
				for (int i = 0; i < a.relations.Count; i++) {
					MemberRelation r = a.relations[i];
					if (r.secret || FindPresent(people, r.personA) == null || FindPresent(people, r.personB) == null) continue;
					if (weakest == null || r.strain > weakest.strain ||
						(r.strain == weakest.strain && StringComparer.Ordinal.Compare(r.personA, weakest.personA) < 0))
						weakest = r;
				}
			}
			if (weakest == null) {
				Musician first = null, second = null;
				for (int i = 0; i < count; i++) {
					Musician m = people[i];
					if (first == null || m.temperament < first.temperament ||
						(m.temperament == first.temperament && StringComparer.Ordinal.Compare(m.personId, first.personId) < 0)) {
						second = first; first = m;
					} else if (second == null || m.temperament < second.temperament ||
						(m.temperament == second.temperament && StringComparer.Ordinal.Compare(m.personId, second.personId) < 0)) {
						second = m;
					}
				}
				weakest = Edge(a, first, second);
			}
			AddStrain(weakest, StrainCause.Burnout, burnout * gain, ctx.year);
		}
	}

	/// <summary>A pair whose largest cause is Spotlight, with a lead singer on one side who could go solo (Ben E. King,
	/// Tony Williams, Dion). Read before the solvent, so only the edge that becomes a solo spin-out is exempt.</summary>
	private static bool IsSpotlightEdgeWithSoloLead(ActYear ctx, Musician x, Musician y, float[] incoming) {
		float spot = incoming[(int)StrainCause.Spotlight];
		if (spot <= 0f) return false;
		for (int c = 0; c < incoming.Length; c++) if (c != (int)StrainCause.Spotlight && incoming[c] > spot) return false;
		return x.isLeadVocalist && IsSoloViable(x, ctx.artist, ctx.year) || y.isLeadVocalist && IsSoloViable(y, ctx.artist, ctx.year);
	}

	private static void AccrueRivalry(ActYear ctx) {
		SimulatedArtist a = ctx.artist;
		if (a.writingPartnerships == null) return;
		foreach (WritingPartnership p in a.writingPartnerships) {
			Musician x = ctx.present.FirstOrDefault(m => m.personId == p.personA);
			Musician y = ctx.present.FirstOrDefault(m => m.personId == p.personB);
			if (x == null || y == null) continue;
			int written = Mathf.Max(0, p.coCredits - p.coCreditsAtYearStart);
			MemberRelation e = FindEdge(a, x, y);
			if (e != null) e.rivalry *= StrainRetention;
			if (written == 0) continue;
			e ??= Edge(a, x, y);
			e.rivalry = Mathf.Clamp(e.rivalry + RivalryWeight * Mathf.Sqrt(written) * Mathf.Min(x.creativity, y.creativity) *
				Mathf.Min(x.ambition, y.ambition) * 4f, 0f, 1f);
		}
	}

	// ---- stages (§4.6) ---------------------------------------------------------------------------------------

	/// <summary>The stage ladder. <paramref name="week"/> &lt; 0 is the annual pass: a stage held since the last pass escalates.
	/// The weekly pass escalates a stage once it has been held <see cref="StageHoldWeeks"/> weeks, one annual pass.</summary>
	private static void EvaluateStages(ActYear ctx, BandLifeAnnualSummary summary, List<DepartureCandidate> candidates, int week) {
		SimulatedArtist a = ctx.artist;
		if (a.relations == null) {
			for (int i = 0; i < ctx.present.Count; i++) ResetStage(ctx.present[i]);
			return;
		}
		// Each edge has one aggrieved side: the person who would complain about it. Their stage reads the
		// worst edge they are aggrieved on.
		var worst = stageWorstBuffer;
		worst.Clear();
		for (int i = 0; i < a.relations.Count; i++) {
			MemberRelation e = a.relations[i];
			if (e.secret) continue;
			Musician x = FindPresent(ctx.present, e.personA);
			Musician y = FindPresent(ctx.present, e.personB);
			if (x == null || y == null) continue;
			(Musician complainer, Musician other) = Complainer(e, x, y, a);
			if (!worst.TryGetValue(complainer, out var w) || e.strain > w.Edge.strain) worst[complainer] = (e, other);
		}
		for (int i = 0; i < ctx.present.Count; i++) {
			Musician m = ctx.present[i];
			if (!worst.TryGetValue(m, out var w)) { ResetStage(m); continue; }
			float s = w.Edge.strain - a.morale * MoraleStageShift;
			DepartureStage prior = m.departureStage;
			StrainCause cause = w.Edge.DominantCause;
			bool held = week < 0 || week - m.stageEnteredWeek >= StageHoldWeeks;
			bool depart = s >= DepartureStrain || (prior == DepartureStage.Ultimatum && held && s >= BrewingStrain);
			if (depart) {
				candidates.Add(new DepartureCandidate { ctx = ctx, complainer = m, leaver = Leaver(w.Edge, m, w.Other, a, ctx.year),
					kind = DepartureKind.Acrimony, cause = cause, strain = w.Edge.strain, strainDriven = true });
				continue;
			}
			if (s >= UltimatumStrain || (prior == DepartureStage.Brewing && held && s >= BrewingStrain)) {
				if (prior != DepartureStage.Ultimatum) {
					SetStage(m, DepartureStage.Ultimatum, cause, w.Other, ctx.year);
					summary.ultimatums++;
					EmitStage(ctx, m, w.Other, "stage-ultimatum", cause, w.Edge.strain);
					if (!a.isPlayerOwned && ApplyAiPolicy(ctx, m, w.Other, w.Edge, cause)) summary.aiConcessions++;
				}
				continue;
			}
			if (s >= BrewingStrain) {
				if (prior == DepartureStage.Content) {
					summary.brewing++;
					EmitStage(ctx, m, w.Other, "stage-brewing", cause, w.Edge.strain);
				}
				SetStage(m, DepartureStage.Brewing, cause, w.Other, ctx.year);
				if (week < 0) m.brewingYears++; else m.brewingYears = (week - m.stageEnteredWeek) / StageHoldWeeks;
				continue;
			}
			ResetStage(m);
		}
	}

	private static void SetStage(Musician m, DepartureStage stage, StrainCause cause, Musician other, int year) {
		if (m.departureStage != stage) { m.stageEnteredYear = year; m.stageEnteredWeek = CurrentWeek; }
		m.departureStage = stage;
		m.stageCause = cause;
		m.stageAgainstPersonId = other?.personId;
	}

	private static void ResetStage(Musician m) {
		m.departureStage = DepartureStage.Content;
		m.brewingYears = 0;
		m.stageAgainstPersonId = null;
	}

	/// <summary>Who is aggrieved on an edge, by its dominant cause.</summary>
	private static (Musician Complainer, Musician Other) Complainer(MemberRelation e, Musician x, Musician y, SimulatedArtist a) {
		StrainCause cause = e.DominantCause;
		Musician c = cause switch {
			StrainCause.CreditAndMoney => CompositionCatalogService.GetStintCreditShare(x.personId, a) <=
				CompositionCatalogService.GetStintCreditShare(y.personId, a) ? x : y,
			StrainCause.Spotlight => x.ego * (1f - x.loyalty) >= y.ego * (1f - y.loyalty) ? x : y,
			StrainCause.Direction => x.ambition * x.ego >= y.ambition * y.ego ? x : y,
			// The reliable one complains about the unreliable one.
			StrainCause.Reliability => x.reliability - x.substanceLoad >= y.reliability - y.substanceLoad ? x : y,
			StrainCause.Burnout => x.temperament <= y.temperament ? x : y,
			StrainCause.Romance => x.loyalty >= y.loyalty ? x : y,
			StrainCause.Outsider => x.partner?.sitsInOnSessions == true ? y : x,
			_ => x
		};
		return (c, c == x ? y : x);
	}

	/// <summary>Who actually goes. Usually the aggrieved member; for Reliability and Outsider, the other one is
	/// let go; for Spotlight, the famous one walks if a solo career will carry them.</summary>
	private static Musician Leaver(MemberRelation e, Musician complainer, Musician other, SimulatedArtist a, int year) {
		switch (e.DominantCause) {
			case StrainCause.Reliability:
			case StrainCause.Outsider:
				return other;
			case StrainCause.Spotlight:
				return IsSoloViable(other, a, year) ? other : complainer;
			default:
				return complainer;
		}
	}

	/// <summary>
	/// The solo gate (§2.4, §4.6): the member wants it (WouldConsiderSoloCareer, now with real inputs), the public
	/// learned their name rather than the band's (spotlight share), and that name can carry a record (an absolute
	/// bar on their own recognition). The old gate compared member to act recognition and opened with time.
	/// </summary>
	public static bool IsSoloViable(Musician m, SimulatedArtist a, int year) => IsSoloViable(m, a, year, x => x.personalRecognition);

	/// <summary>The same gate read on another recognition (media telemetry's with and without television; read-only).</summary>
	public static bool IsSoloViable(Musician m, SimulatedArtist a, int year, Func<Musician, float> recognition) {
		if (m == null || a == null) return false;
		var active = a.members.Where(x => x.isActive && x.observedGoneYear == 0).ToList();
		float total = active.Sum(recognition);
		float own = recognition(m);
		float spot = total > 0.005f ? own / total : 0f;
		int yearsInGroup = Mathf.Max(0, year - m.joinedYear);
		int hits = a.top40Hits;
		return m.WouldConsiderSoloCareer(yearsInGroup, hits, MemberWealthService.SoloIndependence(m)) && PassesSoloFame(own, spot);
	}

	/// <summary>The solo gate's fame test. A name that can carry a record (the launch bar), and either the public learned it
	/// rather than the band's (the spotlight share: Dion, Ben E. King) or it is as known as solo acts who headline
	/// (--solo-gate-headliner: any Beatle, Jagger), however well known the rest of the band is.</summary>
	public static bool PassesSoloFame(float own, float spotShare) {
		if (own < SoloLaunchBar) return false;
		if (spotShare >= BandLife.SoloGateShare) return true;
		float headliner = BandLife.SoloGateHeadliner;
		return headliner > 0f && own >= headliner;
	}

	/// <summary>
	/// The AI's default answer to an ultimatum (§4.6): a charting act concedes credit to a writer or pays a
	/// non-writer some of the time, and a burned-out writer is kept for the records. Otherwise nothing changes
	/// and the stage runs. Writes only band-life state (edges, partnerships, life state), so it is the same in
	/// observe and in world scope.
	/// </summary>
	private static bool ApplyAiPolicy(ActYear ctx, Musician m, Musician other, MemberRelation e, StrainCause cause) {
		SimulatedArtist a = ctx.artist;
		string k = $"{a.artistId}|{m.personId}|{ctx.year}|ai-policy";
		switch (cause) {
			case StrainCause.CreditAndMoney when ctx.everCharted && m.isPrimaryWriter && other != null && other.isPrimaryWriter:
				if (!BandLife.Chance(k, 0.35f)) return false;
				CowritingService.ConcedePact(a, m, other, ctx.year);
				Relieve(e, 0.5f);
				ResetStage(m);
				EmitPerson(ctx, m, "ai-concede-pact", cause: cause, other: other);
				return true;
			case StrainCause.CreditAndMoney when ctx.everCharted:
				if (!BandLife.Chance(k, 0.25f)) return false;
				Relieve(e, 0.6f);
				ResetStage(m);
				EmitPerson(ctx, m, "ai-pay", cause: cause, other: other);
				return true;
			case StrainCause.Burnout when m.isPrimaryWriter || m.studioEfficiency > 0.6f:
				m.lifeState = MemberLifeState.StudioOnly;
				Relieve(e, 0.4f);
				ResetStage(m);
				EmitPerson(ctx, m, "studio-only", kind: DepartureKind.StudioOnly, cause: cause);
				return true;
		}
		return false;
	}

	// ======================================================================================================
	// DEPARTURES
	// ======================================================================================================

	private static void ResolveDepartures(List<DepartureCandidate> candidates, BandLifeAnnualSummary summary) =>
		ResolveDepartures(candidates, summary, lastAnnualYear, -1);

	/// <summary><paramref name="week"/> &lt; 0 is the annual pass. The weekly pass (--continuous-band-life) gives each act one strain
	/// departure per <see cref="StageHoldWeeks"/> weeks and counts the breaker year to date.</summary>
	private static void ResolveDepartures(List<DepartureCandidate> candidates, BandLifeAnnualSummary summary, int year, int week) {
		// Life-event departures are not the strain mechanism and are never deferred.
		var strain = candidates.Where(c => c.strainDriven).ToList();
		var life = candidates.Where(c => !c.strainDriven).ToList();
		// One leaver per act per year from the strain mechanism (the cooldown), the highest strain first.
		var byAct = strain.GroupBy(c => c.ctx.artist.artistId)
			.Select(g => g.OrderByDescending(c => c.strain).ThenBy(c => c.leaver.personId, StringComparer.Ordinal).First())
			.ToList();
		summary.cooldownDeferred += strain.Count - byAct.Count;
		// The breaker: a cap on APPLIED AI departures. When it trips, the lowest-strain departures wait a year.
		var ordered = byAct.OrderByDescending(c => c.strain)
			.ThenBy(c => BandLife.Unit($"breaker|{c.ctx.artist.artistId}|{c.leaver.personId}|{year}")).ToList();
		summary.breakerCap = BreakerAnnualCap;
		changedThisYear.Clear();
		foreach (DepartureCandidate c in life) Depart(c, summary);
		int priorThisYear = week >= 0 ? appliedStrainDeparturesByYear.GetValueOrDefault(year) : 0;
		int aiStrainDepartures = priorThisYear;
		foreach (DepartureCandidate c in ordered) {
			SimulatedArtist a = c.ctx.artist;
			if (!c.ctx.present.Contains(c.leaver) || (c.leaver != c.complainer && !c.ctx.present.Contains(c.complainer))) continue;
			// The cooldown: one lineup change per act per year. A death or a draft this year already used it.
			if (changedThisYear.Contains(a.artistId) || week >= 0 && week - a.lastMemberChangeWeek < StageHoldWeeks) { summary.cooldownDeferred++; continue; }
			if (!a.isPlayerOwned) {
				aiStrainDepartures++;
				// Observe scope counts what the breaker WOULD defer but lets the would-be departure stand, so the
				// raw rate it measures is the one the breaker gets sized against.
				if (aiStrainDepartures > BreakerAnnualCap) {
					summary.breakerDeferred++;
					if (c.ctx.apply) continue;
				}
			}
			Depart(c, summary);
		}
		if (week < 0 && BandLife.ContinuousStrain) return;   // the weekly pass keeps this year's count
		appliedStrainDeparturesByYear[year] = Math.Min(aiStrainDepartures, BreakerAnnualCap);
	}

	private static readonly HashSet<string> changedThisYear = new(StringComparer.Ordinal);

	/// <summary>What kind of exit a strain-driven departure is, from who leaves and why.</summary>
	private static DepartureKind StrainKind(DepartureCandidate c) {
		SimulatedArtist a = c.ctx.artist;
		if (c.ctx.constitution == LineupConstitution.Duo) return DepartureKind.Dissolution;
		if ((c.cause is StrainCause.Reliability or StrainCause.Outsider) && c.leaver != c.complainer) {
			// §16: a member who is using often goes before the vote -- a short fuse walks out, a placid one is let go.
			// The cause stays Reliability, so the cause mix (§7.2) reads exactly as before.
			if (BandLife.LifeExits && c.cause == StrainCause.Reliability && c.leaver.substanceLoad >= 0.05f &&
				BandLife.Chance($"{c.leaver.personId}|{c.ctx.year}|walkout", 1f - c.leaver.temperament))
				return DepartureKind.WalkedOut;
			return DepartureKind.Fired;
		}
		if (IsSoloViable(c.leaver, a, c.ctx.year)) return DepartureKind.SoloCareer;
		return DepartureKind.Acrimony;
	}

	private static void Depart(DepartureCandidate c, BandLifeAnnualSummary summary) {
		ActYear ctx = c.ctx;
		SimulatedArtist a = ctx.artist;
		int year = ctx.year;
		// An earlier departure this pass may already have ended the act.
		if (a.lifecycleStatus != ArtistLifecycleStatus.Active || a.observedEndYear != 0) return;
		changedThisYear.Add(a.artistId);
		if (c.strainDriven) {
			c.kind = StrainKind(c);
			summary.strainDepartures++;
			summary.departuresByCause[(int)c.cause]++;
			if (ctx.everCharted) summary.strainDeparturesCharted++; else summary.strainDeparturesNeverCharted++;
		}
		summary.departuresByKind[(int)c.kind]++;
		Musician m = c.leaver;
		ctx.present.Remove(m);

		bool dissolve = c.kind == DepartureKind.Dissolution || WouldDissolve(ctx, m, c);
		var evt = new BandLifeEvent {
			year = year, artistId = a.artistId, stageName = a.stageName, personId = m.personId, personName = m.FullName,
			otherPersonId = c.complainer != null && c.complainer != m ? c.complainer.personId : null,
			eventType = dissolve && c.kind != DepartureKind.Dissolution ? "departure-dissolves" : "departure",
			kind = c.kind, cause = c.cause, strain = c.strain, everCharted = ctx.everCharted, chartedThisYear = ctx.chartedNow > 0,
			constitution = ctx.constitution, channel = c.channel, applied = ctx.apply, playerOwned = a.isPlayerOwned,
			age = m.GetAge(year)
		};
		Emit(evt);

		if (!ctx.apply) {
			// Observe: the counterfactual. The person is measured as gone; the economy's lineup is untouched.
			if (!IsAwayState(m.lifeState)) m.observedGoneYear = year;
			if (dissolve) { a.observedEndYear = year; summary.dissolutions++; }
			ShockSurvivors(ctx, c.kind, apply: false);
			return;
		}

		if (a.isPlayerOwned) OnPlayerSignal?.Invoke(evt);
		// A drafted VOICE doesn't leave: the act goes dormant around him and the label lives off what's in the
		// can until he's home (RCA kept Elvis on the charts 1958-60). He stays on the roll as Drafted. A jailed or
		// injured voice holds the act the same way (§16).
		bool away = IsAwayState(m.lifeState);
		if (away && IsVoice(m, ctx)) {
			a.careerEvents.Add(m.lifeState switch {
				MemberLifeState.Jailed => $"{year}: {m.FullName} jailed; the act waits",
				MemberLifeState.Injured => $"{year}: {m.FullName} hurt on the road; the act waits",
				_ => $"{year}: {m.FullName} drafted; the act waits for him"
			});
			GroupWriterRealism.OnPresenceChanged(a);
			ShockSurvivors(ctx, c.kind, apply: true);
			return;
		}
		RemoveFromAct(a, m, c.kind, ReasonFor(c), year);
		if (c.kind == DepartureKind.SoloCareer) {
			SimulatedArtist solo = ArtistManager.Instance.CreateSoloSpinOut(m, a, year);
			if (solo != null) {
				summary.spinOuts++;
				formationDebt++;
				Emit(new BandLifeEvent { year = year, artistId = solo.artistId, stageName = solo.stageName, personId = m.personId,
					personName = m.FullName, otherPersonId = a.artistId, eventType = "solo-spinout", kind = DepartureKind.SoloCareer,
					cause = c.cause, applied = true, playerOwned = a.isPlayerOwned, everCharted = ctx.everCharted });
				if (!a.isPlayerOwned) {
					string outcome = TryAiLeavingMemberOption(a, solo, year);
					if (outcome == "exercised") summary.leavingMemberOptions++;
					Emit(new BandLifeEvent { year = year, artistId = solo.artistId, stageName = solo.stageName, personId = m.personId,
						personName = m.FullName, otherPersonId = a.artistId, eventType = "leaving-member-option", kind = DepartureKind.SoloCareer,
						cause = c.cause, applied = true, everCharted = ctx.everCharted, detail = outcome });
				}
			}
		} else if (away) {
			// Drafted, jailed or injured: held in the pool until they come home (ReturnDraftees).
			PersonPool.Add(new PooledPerson { person = m, lastArtistId = a.artistId, lastStageName = a.stageName,
				lastGenre = a.primaryGenre, homeRegion = a.homeRegion, sinceYear = year, leftAs = c.kind });
		} else if (c.kind == DepartureKind.SessionWork) {
			// A session player is exactly who the pool's session hire looks for, career or no.
			PersonPool.Add(new PooledPerson { person = m, lastArtistId = a.artistId, lastStageName = a.stageName,
				lastGenre = a.primaryGenre, homeRegion = a.homeRegion, sinceYear = year, leftAs = c.kind });
			summary.poolEntries++;
		} else if (c.kind != DepartureKind.Death && PersonPool.HasCareerToContinue(m, year, CompositionCatalogService.HasAnyWriterCredit(m.personId))) {
			PersonPool.Add(new PooledPerson { person = m, lastArtistId = a.artistId, lastStageName = a.stageName,
				lastGenre = a.primaryGenre, homeRegion = a.homeRegion, sinceYear = year, leftAs = c.kind });
			summary.poolEntries++;
		}

		ShockSurvivors(ctx, c.kind, apply: true);
		if (dissolve) {
			EndAct(a, year, c.kind == DepartureKind.Death ? $"{m.FullName} died" : $"{m.FullName} left", summary);
			return;
		}
		// --voice-change: the act carries on without its only lead singer, and the public notices.
		// --fame-claims supersedes it: the departure has already been settled cell by cell (§3.4).
		float retained = FameClaims.Transfer ? 1f : VoiceChange.OnVoiceLost(a, m, ctx.present, ctx.constitution);
		if (retained < 1f)
			Emit(new BandLifeEvent { year = year, artistId = a.artistId, stageName = a.stageName, personId = m.personId,
				personName = m.FullName, eventType = "voice-change", kind = c.kind, cause = c.cause, constitution = ctx.constitution,
				applied = true, everCharted = ctx.everCharted, playerOwned = a.isPlayerOwned,
				detail = retained.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) });
		AfterLineupChange(a, year, 0f);
		if (a.isPlayerOwned) return;   // the player chooses whether and whom to replace (Band Room)
		bool replace = ctx.everCharted || ctx.constitution is LineupConstitution.NameOwned or LineupConstitution.LeaderAndSidemen ||
			!BandLife.Chance($"{a.artistId}|{year}|{m.personId}|fold", 0.25f + 0.6f * c.strain);
		if (!replace) { EndAct(a, year, $"folded after {m.FullName} left", summary, "folded"); return; }
		Musician hire = HireReplacement(a, m, year, out bool fromPool);
		summary.replacements++;
		if (fromPool) summary.replacementsFromPool++;
		Emit(new BandLifeEvent { year = year, artistId = a.artistId, stageName = a.stageName, personId = hire.personId,
			personName = hire.FullName, otherPersonId = m.personId, eventType = fromPool ? "replacement-pool" : "replacement-new",
			applied = true, everCharted = ctx.everCharted });
	}

	private static string ReasonFor(DepartureCandidate c) => c.kind switch {
		DepartureKind.Death => c.channel switch {
			DeathChannel.Travel => "Died on the road", DeathChannel.Illness => "Died after an illness",
			DeathChannel.Substance => "Found at home", DeathChannel.Service => "Killed in service", _ => "Died"
		},
		DepartureKind.Service => "Drafted",
		DepartureKind.SoloCareer => "Went solo",
		DepartureKind.Fired => c.cause == StrainCause.Reliability ? "Fired (unreliable)" : "Fired",
		DepartureKind.LifeEvent => "Left the road",
		DepartureKind.Dissolution => "The act split",
		DepartureKind.Busted => "Jailed after a drug bust",
		DepartureKind.WalkedOut => "Walked out",
		DepartureKind.Breakdown => "Breakdown",
		DepartureKind.Injured => c.leaver.lifeState == MemberLifeState.Retired ? "Badly hurt in a road accident" : "Hurt on the road",
		DepartureKind.DayJob => "Took a steady job",
		DepartureKind.Family => "Went home to family",
		DepartureKind.School => c.leaver.GetAge(c.ctx.year) < 18 ? "Parents pulled them out" : "Went to college",
		DepartureKind.Church => "Left music for the church",
		DepartureKind.SessionWork => "Went to session work",
		_ => c.cause switch {
			StrainCause.CreditAndMoney => "Quit over credit and money",
			StrainCause.Spotlight => "Quit over the spotlight",
			StrainCause.Direction => "Musical differences",
			StrainCause.Romance => "Quit after a falling-out",
			StrainCause.Burnout => "Burned out",
			_ => "Quit"
		}
	};

	/// <summary>A departure ends the act when it takes the act's voice with it (§4.7): a duo has no one left, the
	/// last voiced member is gone, or a Band loses the member who held the majority of its voice weight. A
	/// name-owned act's owner always keeps the name.</summary>
	private static bool WouldDissolve(ActYear ctx, Musician leaver, DepartureCandidate c) {
		if (ctx.constitution == LineupConstitution.NameOwned) return false;
		// Someone away (drafted, jailed, injured) is coming back: their absence never ends the act.
		bool away = IsAwayState(leaver.lifeState);
		if (ctx.constitution is LineupConstitution.Duo or LineupConstitution.Solo) return !away;
		var remaining = ctx.present.Where(m => m != leaver).ToList();
		if (remaining.Count == 0) return !away;
		if (ctx.constitution == LineupConstitution.LeaderAndSidemen) return leaver.isBandLeader && !away;
		float total = VoiceWeight(leaver, ctx.artist) + remaining.Sum(m => VoiceWeight(m, ctx.artist));
		return !away && VoiceWeight(leaver, ctx.artist) / total > 0.5f;
	}

	private static bool IsVoice(Musician m, ActYear ctx) =>
		ctx.constitution == LineupConstitution.Solo ||
		(ctx.constitution == LineupConstitution.LeaderAndSidemen ? m.isBandLeader :
			m.isLeadVocalist && !ctx.present.Any(x => x != m && x.isLeadVocalist));

	public static float VoiceWeight(Musician m, SimulatedArtist a) =>
		1f + (m.isLeadVocalist ? 1.5f : 0f) + (m.isPrimaryWriter ? 1f : 0f) + CompositionCatalogService.GetStintCreditShare(m.personId, a);

	/// <summary>The survivors feel it (§4.8.2 for deaths): morale drops, and after a death the strain between
	/// those left is partly forgiven.</summary>
	private static void ShockSurvivors(ActYear ctx, DepartureKind kind, bool apply) {
		SimulatedArtist a = ctx.artist;
		float shock = kind switch {
			DepartureKind.Death => MoraleDeath, DepartureKind.Service => MoraleService,
			DepartureKind.Acrimony or DepartureKind.SoloCareer => MoraleAcrimony, DepartureKind.Fired => MoraleAcrimony * 0.5f,
			DepartureKind.WalkedOut => MoraleAcrimony * 0.75f,
			DepartureKind.Busted or DepartureKind.Injured => MoraleService,
			DepartureKind.Breakdown => MoraleDeath * 0.4f,
			_ => 0f
		};
		a.morale = Mathf.Clamp(a.morale + shock, MoraleMin, MoraleMax);
		if (kind == DepartureKind.Death && a.relations != null)
			foreach (MemberRelation e in a.relations) Relieve(e, 0.6f);
	}

	private static void Relieve(MemberRelation e, float keep) {
		e.strain *= keep;
		for (int i = 0; i < e.causeWeight.Length; i++) e.causeWeight[i] *= keep;
	}

	// ======================================================================================================
	// LINEUP MECHANICS (apply mode only)
	// ======================================================================================================

	/// <summary>Takes a person out of an act: a frozen alumni record stays behind, the Musician moves on.</summary>
	public static void RemoveFromAct(SimulatedArtist a, Musician m, DepartureKind kind, string reason, int year) {
		FameClaims.OnMemberLeft(a, m, kind.ToString(), year); // BandFameRedesignDirective.md §3.4; moves fans under --fame-claims
		a.alumni ??= new List<AlumniRecord>();
		a.alumni.Add(new AlumniRecord {
			personId = m.personId, name = m.FullName, role = m.primaryRole, joinedYear = m.joinedYear, leftYear = year,
			reason = reason, departureKind = kind, wasLeadVocalist = m.isLeadVocalist, wasWriter = m.isPrimaryWriter
		});
		ContactNetworkService.OnMemberLeft(a, m, kind, year);
		a.members.Remove(m);
		m.isActive = false;
		m.reasonLeft = reason;
		ResetStage(m);
		a.relations?.RemoveAll(e => e.Involves(m.personId));
		if (a.relations?.Count == 0) a.relations = null;
		a.careerEvents.Add($"{year}: {m.FullName} left ({reason})");
		a.lastMemberChangeYear = year;
		a.lastMemberChangeWeek = CurrentWeek;
	}

	/// <summary>A person joins an act. Membership facts reset; person facts (traits, skills, recognition, life
	/// state, road years) carry over (§4.1).</summary>
	public static void JoinAct(Musician m, SimulatedArtist a, MusicianRole role, bool lead, bool writer, int year) {
		MusicianRole oldRole = m.primaryRole;
		m.primaryRole = role;
		m.isLeadVocalist = lead;
		m.isPrimaryWriter = writer || (m.isPrimaryWriter && m.creativity > 0.6f);
		m.isBandLeader = false;
		m.joinedYear = year;
		m.isFoundingMember = false;
		m.isActive = true;
		m.reasonLeft = null;
		m.observedGoneYear = 0;
		ResetStage(m);
		a.members.Add(m);
		ArtistManager.Instance?.RegisterMusician(m);
		LocalSceneIdentityService.PersonJoined(m, a, year);
		MemberAxesService.EnsureAxes(m, a, year);
		MemberIdentityService.EnsureIdentity(m, a, year);
		MemberRoleService.OnPrimaryChanged(m, oldRole, a.primaryGenre, year);
		a.careerEvents.Add($"{year}: {m.FullName} joined ({role})");
		a.lastMemberChangeYear = year;
		a.lastMemberChangeWeek = CurrentWeek;
		FameClaims.OnJoined(m, a, year); // --fame-claims: escrowed fans land (§3.5-3.6)
	}

	/// <summary>Stats, identity and disposition re-derive for the new lineup; the new lineup gets a honeymoon.</summary>
	public static void AfterLineupChange(SimulatedArtist a, int year, float moraleBump) {
		if (a.members.Count == 0) return;
		if (a.members.All(m => !m.isLeadVocalist) && !a.instrumentalPerformance) {
			Musician singer = a.members.Where(m => m.isActive).OrderByDescending(m => m.technicalSkill + m.stagePresence)
				.ThenBy(m => m.personId, StringComparer.Ordinal).FirstOrDefault();
			if (singer != null) singer.isLeadVocalist = true;
		}
		if (a.members.All(m => !m.isBandLeader)) {
			Musician leader = a.members.Where(m => m.isActive).OrderByDescending(m => m.isLeadVocalist).ThenByDescending(m => m.ego)
				.ThenBy(m => m.personId, StringComparer.Ordinal).FirstOrDefault();
			if (leader != null) leader.isBandLeader = true;
		}
		a.RecalculateStats();
		ArtistEvolutionService.RefreshDispositionIfLineupChanged(a);
		a.honeymoonUntilYear = year + 1;
		a.honeymoonUntilWeek = CurrentWeek + StageHoldWeeks;
		a.morale = Mathf.Clamp(a.morale + moraleBump, MoraleMin, MoraleMax);
	}

	/// <summary>
	/// Finds the departed member's replacement: a pooled person matched on role, region, scene and skill, or, if
	/// the pool has no fit, a new person generated from keyed draws (never population RNG).
	/// </summary>
	public static Musician HireReplacement(SimulatedArtist a, Musician departed, int year, out bool fromPool) {
		PooledPerson best = FindPoolReplacement(a, departed.primaryRole, departed.isLeadVocalist, year, departed.isMale);
		Musician hire;
		if (best != null) {
			if (ContactNetworkService.KnowsAny(best.person, a)) ContactNetworkService.ContactHires++;
			PersonPool.Take(best.person.personId);
			hire = best.person;
			fromPool = true;
		} else {
			hire = GenerateKeyedPerson(a, departed.primaryRole, departed.isMale, year, $"replace|{a.artistId}|{departed.personId}|{year}");
			fromPool = false;
		}
		JoinAct(hire, a, departed.primaryRole, departed.isLeadVocalist, departed.isPrimaryWriter && hire.creativity > 0.55f, year);
		AfterLineupChange(a, year, MoraleHoneymoon);
		return hire;
	}

	/// <summary>How often a band takes on a pooled player from the other side of the colour line. Judgement: integrated groups
	/// were few (the Del-Vikings, the Crests, Booker T. &amp; the M.G.'s) and less rare from the middle sixties.</summary>
	private static float ColourLineCrossing(int year) => year < 1965 ? .08f : .2f;

	/// <summary>Whether a band whose people share a background would take this person. One keyed answer per person and act; an act
	/// with no shared background, or a person whose background isn't known, takes anyone.</summary>
	internal static bool FitsBackground(Musician m, string actBackground, string artistId, int year) {
		string own = People.BackgroundOf(m);
		if (own == null || actBackground == null) return true;
		static bool Black(string b) => b is "black" or "jamaican";
		return Black(own) == Black(actBackground) || BandLife.Unit($"colour-line|{m.personId}|{artistId}") < ColourLineCrossing(year);
	}

	/// <param name="isMale">The sex of the person being replaced, so a Brothers act stays one; null for anyone.</param>
	public static PooledPerson FindPoolReplacement(SimulatedArtist a, MusicianRole role, bool lead, int year, bool? isMale = null) {
		string background = People.BackgroundOf(a);
		int? bandAge = PeriodLineUps.Enabled ? PeriodLineUps.BandAge(a, year) : null;
		// Highest score, ties to the lowest person id. Ordered() is already in person-id order, so the first
		// maximum is the element the former OrderByDescending(score).ThenBy(id).First() returned, without sorting.
		PooledPerson best = null;
		float bestScore = 0f;
		foreach (var x in PersonPool.Ordered()
			.Where(p => p.person.lifeState == MemberLifeState.Active && p.person.GetAge(year) < 45 && p.lastArtistId != a.artistId && SceneSourceService.CanJoinFromPool(p.person, a) &&
				(isMale == null || p.person.isMale == isMale) && FitsBackground(p.person, background, a.artistId, year))
			.Select(p => (p, score: RoleMatch(role, lead, p.person) + (p.homeRegion == a.homeRegion ? 1f : 0f) +
				ContactNetworkService.HiringScore(p.person, a) +
				SceneMatch(p.lastGenre, a.primaryGenre) + (p.person.GetAge(year) <= 35 ? 0.5f : 0f) + p.person.technicalSkill - PeriodLineUps.AgeGap(p.person.GetAge(year), bandAge)))
			.Where(x => RoleMatch(role, lead, x.p.person) >= 2f))
			if (best == null || Comparer<float>.Default.Compare(x.score, bestScore) > 0) { best = x.p; bestScore = x.score; }
		return best;
	}

	private static float RoleMatch(MusicianRole role, bool lead, Musician m) {
		if (lead) return MemberAxesService.IsSinger(m) ? 3f : 0f;
		if (m.primaryRole == role) return 3f;
		bool guitar(MusicianRole r) => r is MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar;
		bool keys(MusicianRole r) => r is MusicianRole.Piano or MusicianRole.Organ;
		bool horn(MusicianRole r) => r is MusicianRole.Saxophone or MusicianRole.Trumpet;
		bool vox(MusicianRole r) => r is MusicianRole.LeadVocals or MusicianRole.BackingVocals;
		if (guitar(role) && guitar(m.primaryRole) || keys(role) && keys(m.primaryRole) || horn(role) && horn(m.primaryRole) ||
			vox(role) && vox(m.primaryRole)) return 2f;
		return m.primaryRole == MusicianRole.MultiInstrumentalist ? 2f : 0f;
	}

	private static float SceneMatch(Genre from, Genre to) {
		if (from == to) return 1.5f;
		if (FamilyOf(from) == FamilyOf(to)) return 1f;
		return GenreMarketMomentumService.GetAdjacency(from, to) > 0.12f ? 0.75f : 0f;
	}

	/// <summary>A new person, every value a keyed draw on the world seed. Means and spreads match generation.</summary>
	public static Musician GenerateKeyedPerson(SimulatedArtist a, MusicianRole role, bool isMale, int year, string key) {
		string id = ArtistManager.Instance.NextMusicianId();
		var name = People.Musician($"{BandLife.WorldSeed}|{key}", a.primaryGenre, a.geography?.basePlaceId ?? a.homeRegion, People.BackgroundOf(a), !isMale);
		int age = 19 + (int)(BandLife.Unit(key + "|age") * 10f);
		// Somebody new to a band is about its age.
		if (PeriodLineUps.Enabled && PeriodLineUps.BandAge(a, year) is { } around) age = Mathf.Clamp(around + (int)(BandLife.Unit(key + "|age") * 9f) - 4, 16, 50);
		var m = new Musician(id, name.First, name.Last, isMale, Musician.BirthYearFor(id, age, year)) { background = name.Background };
		float Stat(string k, float mean, float sd) => Mathf.Clamp(mean + sd * BandLife.Normal(key + "|" + k), 0f, 1f);
		m.technicalSkill = Stat("tech", 0.48f, 0.18f);
		m.creativity = Stat("cre", 0.40f, 0.22f);
		m.musicalVersatility = Stat("ver", 0.45f, 0.20f);
		m.stagePresence = Stat("stage", 0.42f, 0.22f);
		m.studioEfficiency = Stat("studio", 0.50f, 0.20f);
		m.ego = Stat("ego", 0.38f, 0.20f);
		m.ambition = Stat("amb", 0.50f, 0.20f);
		m.reliability = Stat("rel", 0.66f, 0.18f);
		m.loyalty = Stat("loy", 0.58f, 0.20f);
		m.temperament = Stat("temp", 0.56f, 0.20f);
		m.primaryRole = role;
		MemberRoleService.Ensure(m, a.primaryGenre, year);
		LocalSceneIdentityService.EnsurePerson(m, a.geography?.basePlaceId, PlaceEvidence.Simulated);
		return m;
	}

	/// <summary>Ends an act through the band-life door: dissolution after a departure. The lifecycle sweep removes
	/// it from rosters; the surviving members go to the pool if they have careers to continue.</summary>
	private static void EndAct(SimulatedArtist a, int year, string why, BandLifeAnnualSummary summary, string endCause = "voice-lost") {
		summary.dissolutions++;
		LineupConstitution constitution = ConstitutionOf(a);
		// The other half of the servo seam: an act band life ends is a vacancy the formation servo refills, so the
		// population is conserved (§7.4). World scope only -- a roster-scope split must leave the AI world untouched.
		if (BandLife.WorldChurn) formationCredit++;
		FameClaims.OnActEnd(a, year); // --fame-claims: the end is one event (§3.7)
		bool group = ArtistManager.IsGroupAct(a);
		foreach (Musician m in a.members.Where(x => x.isActive).ToList()) {
			bool career = PersonPool.HasCareerToContinue(m, year, CompositionCatalogService.HasAnyWriterCredit(m.personId));
			RemoveFromAct(a, m, DepartureKind.Dissolution, "The act split", year);
			if (career) {
				PersonPool.Add(new PooledPerson { person = m, lastArtistId = a.artistId, lastStageName = a.stageName,
					lastGenre = a.primaryGenre, homeRegion = a.homeRegion, sinceYear = year, leftAs = DepartureKind.Dissolution });
				summary.poolEntries++;
			}
		}
		ArtistManager.Instance.EndActForBandLife(a, year, why, group);
		var evt = new BandLifeEvent { year = year, artistId = a.artistId, stageName = a.stageName, eventType = "dissolution",
			kind = DepartureKind.Dissolution, applied = true, playerOwned = a.isPlayerOwned, everCharted = a.charted > 0, detail = why, endCause = endCause,
			constitution = constitution };
		Emit(evt);
		if (a.isPlayerOwned) OnPlayerSignal?.Invoke(evt);
	}

	/// <summary>
	/// A quiet dissolution through the population lifecycle (ApplyTerminalExit). Measured in every scope -- it is
	/// the "failure looks like quiet dissolution" half of §7 measure 1 -- and, where lineups apply, the people
	/// are released to the pool instead of deleted.
	/// </summary>
	public static void OnLifecycleTerminalExit(SimulatedArtist a, int year) {
		if (!BandLife.AnnualPassActive || a == null) return;
		Emit(new BandLifeEvent { year = year, artistId = a.artistId, stageName = a.stageName, eventType = "quiet-dissolution",
			everCharted = a.charted > 0, applied = Applies(a), constitution = ConstitutionOf(a), playerOwned = a.isPlayerOwned,
			endCause = ActDecidesGroupEnd(a) ? "backstop" : "lifecycle" });
		quietThisYear[a.charted > 0 ? 1 : 0]++;
		if (!Applies(a)) return;
		FameClaims.OnActEnd(a, year); // --fame-claims: the end is one event (§3.7)
		foreach (Musician m in a.members.ToList()) {
			if (m.lifeState is MemberLifeState.Deceased) continue;
			if (!PersonPool.HasCareerToContinue(m, year, CompositionCatalogService.HasAnyWriterCredit(m.personId))) continue;
			RemoveFromAct(a, m, DepartureKind.Dissolution, "The act split", year);
			PersonPool.Add(new PooledPerson { person = m, lastArtistId = a.artistId, lastStageName = a.stageName,
				lastGenre = a.primaryGenre, homeRegion = a.homeRegion, sinceYear = year, leftAs = DepartureKind.Dissolution });
		}
	}

	private static readonly int[] quietThisYear = new int[2];

	/// <summary>
	/// The leaving-member clause, AI side (§4.7): the departing member's old label exercises its option when
	/// the member's own name clears the solo bar and the label can afford the advance. Uses the ordinary AI
	/// signing sequence, so the economy books it like any other signing. Returns the outcome for telemetry:
	/// "exercised", or why not.
	/// </summary>
	private static string TryAiLeavingMemberOption(SimulatedArtist from, SimulatedArtist solo, int year) {
		if (string.IsNullOrEmpty(from.labelId)) return "unsigned";
		AILabel label = ChartManager.Instance?.GetAllLabels()?.FirstOrDefault(l => l.labelId == from.labelId);
		if (label == null || !label.IsActive || label.isPlayerOwned) return "label-gone";
		Musician person = solo.members.FirstOrDefault();
		if (!HasLeavingMemberClause(from)) return "no-clause";
		if (person == null || person.personalRecognition < SoloLaunchBar) return "below-bar";
		if (!label.CanAffordToSign(label.CalculateManagerAdjustedAdvance(solo))) return "cannot-afford";
		float advance = label.SignArtist(solo, year);
		CompetitorManager.Instance?.RecordExpense(label, advance, LabelCashKind.ArtistAdvances);
		ArtistManager.Instance.SignArtist(solo, label.labelId, year);
		solo.careerEvents.Add($"{year}: {label.labelName} exercised its leaving-member option");
		return "exercised";
	}

	/// <summary>The act's contract carries the leaving-member clause. Every AI signing sets it; the opening roster does only
	/// under --opening-leaving-clause (RosterManager.InitialSignArtist never wrote it).</summary>
	public static bool HasLeavingMemberClause(SimulatedArtist a) =>
		a != null && !string.IsNullOrEmpty(a.labelId) && (a.contractLeavingMemberOption || BandLife.OpeningLeavingClause && !a.isPlayerOwned);


	// ======================================================================================================
	// PLAYER DECISIONS (the Band Room) -- the same departure and hiring code the annual pass uses
	// ======================================================================================================

	/// <summary>The player lets a member go, or fires one. Applied at once; the usual aftermath follows (pool,
	/// solo spin-out, dissolution if the act's voice walks out, survivors' morale) and a Departure visit asks
	/// who, if anyone, replaces them.</summary>
	public static void PlayerDepart(SimulatedArtist a, Musician m, DepartureKind kind, StrainCause cause, int year) {
		if (a == null || m == null || !a.members.Contains(m)) return;
		ActYear ctx = BuildContext(a, year);
		ctx.apply = true;
		if (!ctx.present.Contains(m)) ctx.present.Add(m);
		if (kind == DepartureKind.Acrimony && IsSoloViable(m, a, year)) kind = DepartureKind.SoloCareer;
		var c = new DepartureCandidate { ctx = ctx, leaver = m, complainer = m, kind = kind, cause = cause,
			strain = WorstEdgeOf(a, m)?.strain ?? 0f };
		Depart(c, new BandLifeAnnualSummary { year = year });
	}

	/// <summary>
	/// --force-solo-week=N (probe): the best-known member (personalRecognition) of any active AI group whose lineup band
	/// life changes goes solo this week, through the ordinary departure path (spin-out, leaving-member option,
	/// replacement or dissolution, and --fame-claims settlement). Prints FORCE_SOLO lines for the trace.
	/// </summary>
	private static void ForceSolo(int year, int week) {
		var best = ArtistManager.Instance.GetAllArtists()
			.Where(a => InScope(a) && Applies(a) && !a.isPlayerOwned && ConstitutionOf(a) != LineupConstitution.Solo)
			.SelectMany(a => a.members.Where(m => m != null && m.isActive && m.observedGoneYear == 0 &&
				m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly).Select(m => (a, m)))
			.Where(x => x.a.members.Count(m => m != null && m.isActive) >= 2)
			.OrderByDescending(x => x.m.personalRecognition).ThenBy(x => x.m.personId, StringComparer.Ordinal)
			.FirstOrDefault();
		if (best.m == null) { Godot.GD.Print($"FORCE_SOLO week={week} none"); return; }
		var (act, person) = best;
		var inv = CultureInfo.InvariantCulture;
		Godot.GD.Print(string.Format(inv,
			"FORCE_SOLO week={0} person={1} personId={2} recognition={3:0.###} lead={4} writer={5} act={6} stage=\"{7}\" " +
			"constitution={8} actRecognition={9:0.###} label={10} top40Hits={11} members={12}",
			week, person.FullName, person.personId, person.personalRecognition, person.isLeadVocalist, person.isPrimaryWriter,
			act.artistId, act.stageName, ConstitutionOf(act), act.publicRecognition, act.labelId ?? "-", act.top40Hits,
			act.members.Count(m => m != null && m.isActive)));
		ActYear ctx = BuildContext(act, year);
		ctx.apply = true;
		if (!ctx.present.Contains(person)) ctx.present.Add(person);
		var c = new DepartureCandidate { ctx = ctx, leaver = person, complainer = person, kind = DepartureKind.SoloCareer,
			cause = StrainCause.Spotlight, strain = WorstEdgeOf(act, person)?.strain ?? 0f };
		Depart(c, weeklySummary ?? new BandLifeAnnualSummary { year = year });
		SimulatedArtist solo = ArtistManager.Instance.GetAllArtists().LastOrDefault(x => x.members?.Contains(person) == true && x != act);
		Godot.GD.Print(string.Format(inv, "FORCE_SOLO_RESULT solo={0} soloLabel={1} soloRecognition={2:0.###} parentStatus={3} parentRecognition={4:0.###}",
			solo?.artistId ?? "-", solo?.labelId ?? "-", solo?.publicRecognition ?? 0f, act.lifecycleStatus, act.publicRecognition));
	}

	/// <summary>The player hires a replacement: a pooled person they chose, or a newcomer drawn from keyed values.</summary>
	public static Musician PlayerHire(SimulatedArtist a, MusicianRole role, bool lead, bool writer, string poolPersonId,
		Musician departed, int year) {
		if (a == null || a.lifecycleStatus != ArtistLifecycleStatus.Active) return null;
		Musician hire;
		bool fromPool = poolPersonId != null;
		if (fromPool) {
			if (!SceneSourceService.CanJoinFromPool(PersonPool.Get(poolPersonId)?.person, a)) return null;
			PooledPerson p = PersonPool.Take(poolPersonId);
			if (p == null) return null;
			hire = p.person;
		} else {
			bool male = departed?.isMale ??
				(!ArtistManager.IsAllWomanGroup(a) && BandLife.Unit($"player-hire|{a.artistId}|{year}|sex") < 0.72f);
			hire = GenerateKeyedPerson(a, role, male, year, $"player-hire|{a.artistId}|{departed?.personId}|{year}|{a.members.Count}");
		}
		JoinAct(hire, a, role, lead, writer && hire.creativity > 0.55f, year);
		AfterLineupChange(a, year, MoraleHoneymoon);
		Emit(new BandLifeEvent { year = year, artistId = a.artistId, stageName = a.stageName, personId = hire.personId,
			personName = hire.FullName, otherPersonId = departed?.personId, eventType = fromPool ? "replacement-pool" : "replacement-new",
			applied = true, playerOwned = a.isPlayerOwned, everCharted = a.charted > 0 });
		return hire;
	}

	// ======================================================================================================
	// FORMATION SERVO (§2.19)
	// ======================================================================================================

	/// <summary>
	/// THE SERVO SEAM. People-built acts -- solo spin-outs created at the year boundary -- fill formation
	/// vacancies; they never add acts on top. <see cref="ArtistManager"/>.MaterializeRuntimeFormation calls this
	/// with the week's fresh-formation count and forms that many fewer fresh acts. Zero whenever lineup churn is
	/// off, so the formation loop is untouched.
	/// </summary>
	public static int ConsumeFormationDebt(int freshFormations) {
		if (formationDebt <= 0 || freshFormations <= 0) return 0;
		int paid = Math.Min(formationDebt, freshFormations);
		formationDebt -= paid;
		return paid;
	}

	/// <summary>
	/// The servo's refill for acts band life ended (§7.4). Without it the lifecycle's own exits are refilled by the
	/// calibrated formation rate but band-life dissolutions are not, and the active population ran 2.5-3.3% short by
	/// 1968. The year's dissolutions land at the boundary; the refill is spread evenly over the weeks left in the
	/// year, so the replacements form on the calendar like any other act instead of as one January cohort. These
	/// are extra fresh formations on top of the servo's quota (they don't count toward its annual ceiling): they
	/// replace acts, they don't stand in for the servo's own demand-driven ones.
	/// </summary>
	public static int ReleaseFormationCredit(int weeksLeftInYear) {
		if (formationCredit <= 0) return 0;
		int release = (formationCredit + Math.Max(1, weeksLeftInYear) - 1) / Math.Max(1, weeksLeftInYear);
		formationCredit -= release;
		return release;
	}

	/// <summary>
	/// Recombination (§4.7): when the servo fills a vacancy with a group and the pool holds people who fit it --
	/// region, a scene adjacent to the vacancy's genre, age -- some of the generated lineup is swapped for them.
	/// The fresh act was generated first, so the population stream drew exactly what it always draws; the
	/// discarded generated members simply never enter the world. World scope only.
	/// </summary>
	public static bool TryRecombine(SimulatedArtist fresh, int year) {
		if (!BandLife.WorldChurn || fresh == null || !ArtistManager.IsGroupAct(fresh) || fresh.members.Count < 2) return false;
		if (!BandLife.Chance($"recombine|{fresh.artistId}", RecombinationShare)) return false;
		string background = People.BackgroundOf(fresh);
		int? bandAge = PeriodLineUps.Enabled ? PeriodLineUps.BandAge(fresh, year) : null;
		var fits = PersonPool.Ordered().Where(p => p.person.lifeState == MemberLifeState.Active && p.person.GetAge(year) < 40 && SceneSourceService.CanJoinFromPool(p.person, fresh) &&
			FitsBackground(p.person, background, fresh.artistId, year) && PeriodLineUps.AgeGap(p.person.GetAge(year), bandAge) < .5f &&
			SceneMatch(p.lastGenre, fresh.primaryGenre) >= 0.75f &&
			(p.homeRegion == fresh.homeRegion || ContactNetworkService.KnowsAny(p.person, fresh) ||
			 BandLife.Unit($"recombine-region|{p.person.personId}|{fresh.artistId}") < 0.25f)).ToList();
		if (fits.Count < 2) return false;
		int swapped = 0;
		foreach (Musician slot in fresh.members.ToList()) {
			PooledPerson fit = fits.FirstOrDefault(p => p.person.isMale == slot.isMale && RoleMatch(slot.primaryRole, slot.isLeadVocalist, p.person) >= 2f);
			if (fit == null) continue;
			fits.Remove(fit);
			if (ContactNetworkService.KnowsAny(fit.person, fresh)) ContactNetworkService.ContactHires++;
			PersonPool.Take(fit.person.personId);
			int index = fresh.members.IndexOf(slot);
			Musician person = fit.person;
			MusicianRole formerRole = person.primaryRole;
			ArtistManager.Instance.UnregisterMusician(slot.personId);
			person.primaryRole = slot.primaryRole; person.isLeadVocalist = slot.isLeadVocalist; person.isBandLeader = slot.isBandLeader;
			MemberRoleService.OnPrimaryChanged(person, formerRole, fresh.primaryGenre, year);
			person.isPrimaryWriter = slot.isPrimaryWriter || person.isPrimaryWriter; person.joinedYear = year;
			person.isFoundingMember = true; person.isActive = true; person.reasonLeft = null; person.observedGoneYear = 0;
			ResetStage(person);
			fresh.members[index] = person;
			fresh.relations?.RemoveAll(e => e.Involves(slot.personId));
			ArtistManager.Instance.RegisterMusician(person);
			LocalSceneIdentityService.PersonJoined(person, fresh, year);
			if (++swapped >= Mathf.Max(2, fresh.members.Count / 2)) break;
		}
		if (swapped == 0) return false;
		if (fresh.relations?.Count == 0) fresh.relations = null;
		fresh.RecalculateStats();
		ArtistEvolutionService.RefreshDispositionIfLineupChanged(fresh);
		// The act was named for the people it was generated with.
		ArtistManager.RenameForLineup(fresh, year);
		if (swapped < 2) return true;
		fresh.careerEvents.Add($"{year}: Formed by former members of other acts");
		recombinationsThisYear++;
		return true;
	}

	private static int recombinationsThisYear;

	// ======================================================================================================
	// PLAYER SEAM (Band Room)
	// ======================================================================================================

	/// <summary>Raised for things that happen to the PLAYER's acts: stage changes, life events, departures.
	/// PlayerDesk turns them into Band Room visits. Never raised for AI acts.</summary>
	public static event Action<BandLifeEvent> OnPlayerSignal;

	private static void NotifyPlayer(ActYear ctx, Musician m, string type, DepartureKind kind, StrainCause cause, Musician other = null) {
		if (!ctx.artist.isPlayerOwned) return;
		OnPlayerSignal?.Invoke(new BandLifeEvent { year = ctx.year, artistId = ctx.artist.artistId, stageName = ctx.artist.stageName,
			personId = m.personId, personName = m.FullName, otherPersonId = other?.personId, eventType = type, kind = kind,
			cause = cause, applied = ctx.apply, playerOwned = true, everCharted = ctx.everCharted, constitution = ctx.constitution });
	}

	// ======================================================================================================
	// EDGES
	// ======================================================================================================

	private static string PairKey(Musician x, Musician y) =>
		string.CompareOrdinal(x.personId, y.personId) <= 0 ? $"{x.personId}|{y.personId}" : $"{y.personId}|{x.personId}";

	public static MemberRelation FindEdge(SimulatedArtist a, Musician x, Musician y) {
		if (a.relations == null) return null;
		(string p, string q) = string.CompareOrdinal(x.personId, y.personId) <= 0 ? (x.personId, y.personId) : (y.personId, x.personId);
		return a.relations.FirstOrDefault(e => e.personA == p && e.personB == q);
	}

	public static MemberRelation Edge(SimulatedArtist a, Musician x, Musician y) {
		MemberRelation e = FindEdge(a, x, y);
		if (e != null) return e;
		(string p, string q) = string.CompareOrdinal(x.personId, y.personId) <= 0 ? (x.personId, y.personId) : (y.personId, x.personId);
		e = new MemberRelation { personA = p, personB = q };
		a.relations ??= new List<MemberRelation>();
		a.relations.Add(e);
		return e;
	}

	public static void AddStrain(MemberRelation e, StrainCause cause, float amount, int year) {
		if (amount <= 0f) return;
		e.strain = Mathf.Clamp(e.strain + amount, 0f, 1f);
		e.causeWeight[(int)cause] += amount;
		e.lastEventYear = year;
	}

	/// <summary>The strain a member carries on the worst edge they are on (any side). For cards and prose.</summary>
	public static MemberRelation WorstEdgeOf(SimulatedArtist a, Musician m) =>
		a?.relations?.Where(e => !e.secret && e.Involves(m.personId)).OrderByDescending(e => e.strain).FirstOrDefault();

	// ======================================================================================================
	// TELEMETRY
	// ======================================================================================================

	private static void Emit(BandLifeEvent evt) {
		if (evt.week == 0) evt.week = CurrentWeek;
		OnEvent?.Invoke(evt);
	}

	private static int CurrentWeek => ChartManager.Instance?.GetCurrentChartWeek() ?? 0;

	private static void EmitPerson(ActYear ctx, Musician m, string type, DepartureKind kind = DepartureKind.None,
		StrainCause cause = StrainCause.Direction, Musician other = null, string detail = null) =>
		Emit(new BandLifeEvent { year = ctx.year, artistId = ctx.artist.artistId, stageName = ctx.artist.stageName,
			personId = m.personId, personName = m.FullName, otherPersonId = other?.personId, eventType = type, kind = kind,
			cause = cause, everCharted = ctx.everCharted, chartedThisYear = ctx.chartedNow > 0, constitution = ctx.constitution,
			applied = ctx.apply, playerOwned = ctx.artist.isPlayerOwned, age = m.GetAge(ctx.year), detail = detail });

	private static void EmitPair(ActYear ctx, Musician x, Musician y, string type, StrainCause cause, float strain) =>
		Emit(new BandLifeEvent { year = ctx.year, artistId = ctx.artist.artistId, stageName = ctx.artist.stageName,
			personId = x.personId, personName = x.FullName, otherPersonId = y.personId, eventType = type, cause = cause,
			strain = strain, everCharted = ctx.everCharted, constitution = ctx.constitution, applied = ctx.apply,
			playerOwned = ctx.artist.isPlayerOwned, age = x.GetAge(ctx.year) });

	private static void EmitStage(ActYear ctx, Musician m, Musician other, string type, StrainCause cause, float strain) {
		var evt = new BandLifeEvent { year = ctx.year, artistId = ctx.artist.artistId, stageName = ctx.artist.stageName,
			personId = m.personId, personName = m.FullName, otherPersonId = other?.personId, eventType = type, cause = cause,
			strain = strain, everCharted = ctx.everCharted, chartedThisYear = ctx.chartedNow > 0, constitution = ctx.constitution,
			applied = ctx.apply, playerOwned = ctx.artist.isPlayerOwned, age = m.GetAge(ctx.year) };
		Emit(evt);
		if (ctx.artist.isPlayerOwned) OnPlayerSignal?.Invoke(evt);
	}

	private static void Summarize(List<ActYear> contexts, BandLifeAnnualSummary s) {
		var groups = contexts.Where(c => c.constitution != LineupConstitution.Solo).ToList();
		s.actsInScope = contexts.Count;
		s.groupActs = groups.Count;
		s.chartedGroupActs = groups.Count(c => c.everCharted);
		var edges = contexts.SelectMany(c => c.artist.relations ?? Enumerable.Empty<MemberRelation>()).ToList();
		s.edges = edges.Count(e => !e.secret);
		s.secretEdges = edges.Count(e => e.secret);
		s.meanStrain = edges.Count == 0 ? 0f : edges.Average(e => e.strain);
		s.maxStrain = edges.Count == 0 ? 0f : edges.Max(e => e.strain);
		s.meanMorale = contexts.Count == 0 ? 0f : contexts.Average(c => c.artist.morale);
		s.poolSize = PersonPool.Count;
		s.quietDissolutionsNeverCharted = quietThisYear[0];
		s.quietDissolutionsCharted = quietThisYear[1];
		quietThisYear[0] = quietThisYear[1] = 0;
		s.recombinations = recombinationsThisYear;
		recombinationsThisYear = 0;
	}

	private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

	// ======================================================================================================
	// SAVE / LOAD
	// ======================================================================================================

	public static void CaptureWorld(WorldSaveData w) {
		w.BandLife = new BandLifeSaveData {
			Pool = PersonPool.Capture(),
			WorldSeed = SimulationSeedBootstrap.RequestedSeed.HasValue ? null : BandLife.WorldSeed,
			LastAnnualYear = lastAnnualYear,
			FormationDebt = formationDebt,
			FormationCredit = formationCredit,
			DeparturesByYear = new Dictionary<int, int>(appliedStrainDeparturesByYear),
			GrowthTechnicalCentre = MemberGrowthService.TechnicalCentre,
			GrowthCreativityCentre = MemberGrowthService.CreativityCentre,
			GrowthStageCentre = MemberGrowthService.StageCentre,
			GrowthStudioCentre = MemberGrowthService.StudioCentre,
			GrowthWriterCentre = MemberGrowthService.WriterCentre,
		};
	}

	public static void RehydrateWorld(WorldSaveData w, int year) {
		BandLifeSaveData s = w.BandLife;
		if (s == null) {
			// A v3 save: an empty pool, no edges, and this year's evidence counted from now, not from 1960.
			PersonPool.Reset();
			lastAnnualYear = year - 1;
			formationDebt = 0;
			formationCredit = 0;
			appliedStrainDeparturesByYear.Clear();
			if (ArtistManager.Instance != null) BaselineSnapshots(ArtistManager.Instance.GetAllArtists());
			return;
		}
		BandLife.RestoreWorldSeed(s.WorldSeed);
		devoutCache.Clear();
		devoutCacheValid = false;
		PersonPool.Rehydrate(s.Pool);
		foreach (PooledPerson p in PersonPool.All) ArtistManager.Instance?.RegisterMusician(p.person);
		lastAnnualYear = s.LastAnnualYear;
		formationDebt = s.FormationDebt;
		formationCredit = s.FormationCredit;
		appliedStrainDeparturesByYear.Clear();
		foreach (var kv in s.DeparturesByYear ?? new Dictionary<int, int>()) appliedStrainDeparturesByYear[kv.Key] = kv.Value;
		MemberGrowthService.RestoreCentres(s.GrowthTechnicalCentre, s.GrowthCreativityCentre);
		MemberGrowthService.RestoreCraftCentres(s.GrowthStageCentre, s.GrowthStudioCentre);
		MemberGrowthService.RestoreWriterCentre(s.GrowthWriterCentre);
	}

	internal static void ResetForProbe() {
		weeklySummary = null; lastWeeklyWeek = -1; lastPlayerDay = -1;
		devoutCache.Clear(); devoutCacheValid = false;
		lastAnnualYear = -1; formationDebt = 0; formationCredit = 0; appliedStrainDeparturesByYear.Clear(); recombinationsThisYear = 0;
		quietThisYear[0] = quietThisYear[1] = 0;
		PersonPool.Reset();
		ContactNetworkService.Reset();
		MemberGrowthService.ResetForProbe();
	}
}

/// <summary>The historical induction curve (Data/DraftInductions.csv): inductions over the eligible pool, per year.</summary>
public static class DraftCurve {
	private static Dictionary<int, float> hazard;

	public static float Hazard(int year) {
		hazard ??= Load();
		if (hazard.TryGetValue(year, out float h)) return h;
		return year < 1958 ? hazard[1958] : hazard[1970];
	}

	private static Dictionary<int, float> Load() {
		var table = new Dictionary<int, float>();
		try {
			using var file = Godot.FileAccess.Open("res://Data/DraftInductions.csv", Godot.FileAccess.ModeFlags.Read);
			if (file != null) {
				file.GetLine();
				while (!file.EofReached()) {
					string line = file.GetLine();
					if (string.IsNullOrWhiteSpace(line)) continue;
					string[] cells = line.Split(',');
					if (cells.Length < 3) continue;
					int year = int.Parse(cells[0], CultureInfo.InvariantCulture);
					float inductions = float.Parse(cells[1], CultureInfo.InvariantCulture);
					float pool = float.Parse(cells[2], CultureInfo.InvariantCulture);
					if (pool > 0f) table[year] = inductions / pool;
				}
			}
		} catch (Exception ex) {
			GD.PrintErr($"DraftCurve: could not read Data/DraftInductions.csv ({ex.Message}); using the embedded copy.");
			table.Clear();
		}
		if (table.Count == 0) {
			// The same series, embedded so a stripped export still has the curve.
			int[] years = { 1958, 1959, 1960, 1961, 1962, 1963, 1964, 1965, 1966, 1967, 1968, 1969, 1970 };
			float[] inductions = { 142246, 96143, 86602, 118586, 82060, 119265, 112386, 230991, 382010, 228263, 296406, 283586, 162746 };
			float[] pools = { 8.7e6f, 8.85e6f, 9.0e6f, 9.2e6f, 9.5e6f, 9.9e6f, 10.3e6f, 10.8e6f, 11.3e6f, 11.8e6f, 12.3e6f, 12.7e6f, 13.0e6f };
			for (int i = 0; i < years.Length; i++) table[years[i]] = inductions[i] / pools[i];
		}
		return table;
	}
}
