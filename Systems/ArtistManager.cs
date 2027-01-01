using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class ArtistManager : Node {
	private static readonly (float Upper, Genre Genre)[] InitialGeneralGenreBands = {
		(.18f, Genre.RockAndRoll), (.32f, Genre.RnB), (.42f, Genre.TraditionalPop), (.50f, Genre.DooWop),
		(.58f, Genre.Soul), (.64f, Genre.Country), (.69f, Genre.Jazz), (.74f, Genre.Gospel),
		(.79f, Genre.TeenPop), (.84f, Genre.Folk), (.88f, Genre.GirlGroup), (.92f, Genre.Motown),
		(.95f, Genre.SurfRock), (1f, Genre.BluesRock)
	};
	private static readonly (float Upper, Genre Genre)[] InitialVocalGenreBands = {
		(.35f, Genre.DooWop), (.55f, Genre.GirlGroup), (.75f, Genre.Motown),
		(.85f, Genre.Soul), (.92f, Genre.RnB), (1f, Genre.Gospel)
	};
	// Enabled-only 1960 commercial prior. A literal historical unit-share prior
	// over-seeds identities carried by the most efficient Adult/Album channels,
	// so these fixed conversion-aware weights calibrate initial artist identity
	// to the downstream commercial system. Runtime never reads analysis outputs,
	// and the bands exclude Surf Rock and Blues Rock before emergence.
	private static readonly (float Upper, Genre Genre)[] AuthoredInitial1960GenreBands = {
		// Soul cut 14.9% -> 9.3% (2026-10-14): the 1960 Soul overshoot came from this table,
		// not the keyframes. The freed weight is spread proportionally over every other genre.
		(.0959f, Genre.TraditionalPop), (.2723f, Genre.RockAndRoll), (.3826f, Genre.TeenPop),
		(.5353f, Genre.RnB), (.6033f, Genre.Country), (.6963f, Genre.Soul),
		(.7443f, Genre.EasyListening), (.7892f, Genre.Jazz), (.8275f, Genre.DooWop),
		(.8865f, Genre.Folk), (.9248f, Genre.Blues), (.9573f, Genre.Classical),
		(.9746f, Genre.Gospel), (.9843f, Genre.LatinPop), (.9928f, Genre.Comedy),
		(.9975f, Genre.Childrens), (1f, Genre.TexMex)
	};
	// --opening-rock-pool and --period-singles-mix change Rock and Roll's band; without them this is the authored table itself.
	private static readonly (float Upper, Genre Genre)[] EnabledInitial1960GenreBands =
		PeriodSinglesMix.ApplyPool(OpeningGenrePool.Apply(AuthoredInitial1960GenreBands,
			OpeningGenrePool.Read(SimulationArguments.Get())), PeriodSinglesMix.Pool);
	public static ArtistManager Instance { get; private set; }
	
	[ExportGroup("Configuration")]
	internal const int LegacyInitialPoolSize = 3000;
	internal const int EnabledLifecycleInitialPoolSize = 7000;
	[Export] private int initialPoolSize = LegacyInitialPoolSize;
	[Export] private int enabledLifecycleInitialPoolSize = EnabledLifecycleInitialPoolSize;
	[Export] private float maleArtistRatio = 0.72f;
	
	[ExportGroup("Debug")]
	[Export] private bool debugMode = false;
	
	private Dictionary<string, SimulatedArtist> artistRegistry = new Dictionary<string, SimulatedArtist>();
	private Dictionary<string, Musician> musicianRegistry = new Dictionary<string, Musician>();
	
	private int artistIdCounter = 0;
	private int fallbackNameCounter = 0;
	private int musicianIdCounter = 0;
	
	private List<SimulatedArtist> unsignedArtists = new List<SimulatedArtist>();
	private readonly HashSet<SimulatedArtist> unsignedArtistSet = new();
	private readonly List<SimulatedArtist> prospectCandidatesBuffer = new();
	private readonly List<SimulatedArtist> seekingBuffer = new();
	private readonly List<SimulatedArtist> latentBuffer = new();
	private readonly List<float> activationQualityBuffer = new();
	private static readonly string[] HomeRegions = { "East Coast", "Great Lakes", "Great Plains", "Deep South", "Southwest", "Rockies", "West Coast" };
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupRock = {
		(MusicianRole.LeadVocals, true, null), (MusicianRole.LeadGuitar, false, true), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupSurf = {
		(MusicianRole.LeadVocals, true, true), (MusicianRole.LeadGuitar, false, true), (MusicianRole.RhythmGuitar, false, true), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupSoul = {
		(MusicianRole.LeadVocals, true, null), (MusicianRole.Piano, false, null), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true), (MusicianRole.Saxophone, false, true)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupJazz = {
		(MusicianRole.LeadVocals, true, null), (MusicianRole.Piano, false, null), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true), (MusicianRole.Saxophone, false, true), (MusicianRole.Trumpet, false, true)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupFolk = {
		(MusicianRole.LeadVocals, true, null), (MusicianRole.RhythmGuitar, false, null), (MusicianRole.Bass, false, true)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupCountry = {
		(MusicianRole.LeadVocals, true, null), (MusicianRole.LeadGuitar, false, true), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true), (MusicianRole.Violin, false, null)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupPsych = {
		(MusicianRole.LeadVocals, true, true), (MusicianRole.LeadGuitar, false, true), (MusicianRole.Organ, false, true), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true)
	};
	private static readonly (MusicianRole role, bool isLead, bool? isMale)[] BandLineupBluesRock = {
		(MusicianRole.LeadVocals, true, true), (MusicianRole.LeadGuitar, false, true), (MusicianRole.Bass, false, true), (MusicianRole.Drums, false, true)
	};
	private void AddUnsignedArtist(SimulatedArtist artist) {
		unsignedArtists.Add(artist);
		unsignedArtistSet.Add(artist);
	}
	// Formation was a hard 300/yr regardless of how much talent the industry was
	// absorbing, which is inconsistent with the population the simulation is seeded
	// with. A standing population equilibrates at (formation rate x mean career
	// length); the seeded 1960 registry is 7300 and measured mean career to terminal
	// exit is about 5.6 years, so holding that scale needs roughly 1300 formations a
	// year, not 300. At 300 the one-time endowment of 3628 latent prospects is the
	// only real supply, it is consumed by 1964, and from then on the entire industry
	// competes for the ~300 acts formed each year: discovery pools fall from 8.8
	// candidates per label-week to 1.9, and 200k nominations resolve to ~500 signings.
	// Formation now answers unmet hiring demand and is inert while supply is ample, so
	// the early decade — where latent supply dwarfs openings — is unchanged.
	// Sized against measured demand, not guessed. From 1965 the seeded first-contract
	// reserve is gone (freshSeeking+freshLatent 4,052 -> ~15) and firstTimeSignings
	// equals formations exactly, week for week: the industry signs every act that
	// forms, rejects nobody (scoreRejections is 0 for the whole decade), and still
	// leaves ~100 roster seats permanently unfilled. Total slot-fills run ~2,020/yr
	// (~1,030 first-time + ~990 re-signings), so 2,200 is one full absorption cycle
	// and is the first value that leaves an actual unsigned surplus behind. That
	// surplus is the point: with no reservoir there is no selection, so the mean
	// quality of a signed emergent act is just the mean quality of a formed one.
	//
	// The base is the knob because the servo below is a negative-feedback loop whose
	// setpoint is label vacancies -- raising the gain only reaches that same setpoint
	// faster. Note the old ceiling was exactly base*(1+gain) = 300*4 = 1200 and so was
	// unreachable by construction; it clipped 0 of 522 weeks. Keep the new ceiling
	// clear of base*(1+gain) so it stays a real safety valve rather than a no-op.
	private const int BaseAnnualRuntimeFormationCount = 2200;
	private const int MaximumAnnualRuntimeFormationCount = 3000;
	private const float FormationDemandGain = 3f;
	private const int NominalRuntimeFormationWeeks = 52;
	internal const int ExperiencedComebackStartYear = 1961;
	// Directive 6 authorized one-variable candidate after the C=26 Gate C
	// capacity failure. All probation, formation, scouting, and exit constants
	// remain frozen while this cooldown candidate is evaluated.
	public const int PerformanceDropCooldownWeeks = 13;
	public const int RepeatPerformanceDropCooldownWeeks = 52;
	private const int InactivityHorizonWeeks = ActPatience.TypicalSearchWeeks;
	// A career ends when the market has finished with it, not when a clock runs out.
	// A search spell only completes while an artist is Seeking, and an artist is only
	// Seeking because activation found industry demand for them, so three completed
	// spells is four and a half years of standing available while labels looked and
	// chose somebody else. The age test is the one reason a career ends regardless of
	// what the market is doing, and it applies to groups and solo acts alike.
	private const int TerminalProspectSpellCount = 3;
	private const int MinimumTerminalExitAge = 35;
	// A held career keeps trying; it does not wait for the industry to send for it.
	// Demand-gated activation alone left the reservoir inert in both directions: once
	// seeking saturated the vacancy budget, activations were zero from 1963 on, 8331
	// artists sat invisible to scouting, and because a spell only completes while
	// Seeking, none of them could reach a terminal exit either. A year off the market
	// and then another spell is both how a real career behaves and what turns the
	// reservoir back into supply the market can actually see.
	private const int LatentRotationWeeks = ActPatience.TypicalRestWeeks;
	private readonly Dictionary<Genre, int> recentRuntimeFormationCounts = new();
	private PcgRandom populationRng;
	private double formationAccumulator;
	private int formationYearPeakTarget;
	// Reused across weeks so the sweeps below do not allocate a set per tick.
	private readonly HashSet<SimulatedArtist> departedThisSweep = new();
	private readonly HashSet<SimulatedArtist> pendingUnsignedRemovals = new();
	private static readonly List<AILabel> EmptyLabelList = new();
	private int lastHiringOpportunities;
	private int lastSeekingProspects;
	private int lastLatentProspects;
	private int formationYear = -1;
	private int formedThisWeek;
	private int formedYtd;
	private bool generatingRuntimePopulation;
	private bool generatingInitialReserve;
	private LaborMarketWeeklySnapshot laborMarketWeekly = new();
	private bool UsesPopulationRng => generatingRuntimePopulation || generatingInitialReserve;

	public int FormedThisWeek => formedThisWeek;
	public int FormedYtd => formedYtd;
	// Exposed so probe fixtures anchor to the constants rather than restating their
	// values. A fixture that hard-codes the quota silently inverts when it is retuned.
	internal static int BaseAnnualRuntimeFormationCountForProbe => BaseAnnualRuntimeFormationCount;
	internal static int MaximumAnnualRuntimeFormationCountForProbe => MaximumAnnualRuntimeFormationCount;
	internal static float FormationDemandGainForProbe => FormationDemandGain;
	internal static int NominalRuntimeFormationWeeksForProbe => NominalRuntimeFormationWeeks;
	public LaborMarketWeeklySnapshot GetLaborMarketWeeklySnapshot() => laborMarketWeekly;

	/// <summary>Pre-contract facts and the resulting classification from the sole signing reconciliation seam.</summary>
	public readonly struct SigningTransition {
		public readonly int PriorContractSequence;
		public readonly CareerState PriorCareerState;
		public readonly ArtistDropReason PriorDropReason;
		public readonly ProspectMarketStatus PriorProspectMarketStatus;
		public readonly bool WasDroppedFreeAgent;
		public readonly bool WasFirstContractProspect;
		public readonly bool IsFreeAgentSigning;
		public readonly bool IsReSigning;
		public SigningTransition(int priorContractSequence, CareerState priorCareerState, ArtistDropReason priorDropReason,
			ProspectMarketStatus priorProspectMarketStatus, bool wasDroppedFreeAgent, bool wasFirstContractProspect,
			bool isFreeAgentSigning, bool isReSigning) {
			PriorContractSequence = priorContractSequence; PriorCareerState = priorCareerState; PriorDropReason = priorDropReason;
			PriorProspectMarketStatus = priorProspectMarketStatus; WasDroppedFreeAgent = wasDroppedFreeAgent;
			WasFirstContractProspect = wasFirstContractProspect; IsFreeAgentSigning = isFreeAgentSigning; IsReSigning = isReSigning;
		}
	}

	public IReadOnlyCollection<SimulatedArtist> GetAllArtists() => artistRegistry.Values;
	public event System.Action<string, SimulatedArtist> OnPopulationEvent;
	private void EmitPopulationEvent(string eventType, SimulatedArtist artist) {
		if (ArtistPopulationLifecycle.Enabled && artist != null) OnPopulationEvent?.Invoke(eventType, artist);
		LocalScenePersistenceService.ObserveArtist(artist);
	}
	
	public override void _EnterTree() {
		if (Instance != null && Instance != this) {
			QueueFree();
			return;
		}
		Instance = this;
	}

	public override void _Ready() {
		if (ChartManager.Instance != null) {
			ChartManager.Instance.OnRecordChartUpdated += OnRecordChartUpdated;
			ChartManager.Instance.OnRecordLeftChart += OnRecordLeftChart;
		}
	}

	public override void _ExitTree() {
		if (ChartManager.Instance != null) {
			ChartManager.Instance.OnRecordChartUpdated -= OnRecordChartUpdated;
			ChartManager.Instance.OnRecordLeftChart -= OnRecordLeftChart;
		}
	}

private void OnRecordChartUpdated(RecordRuntimeData record) {
	if (record?.baseRecord == null) return;
	var artist = GetArtist(record.baseRecord.artistId);
	if (artist == null) return;
	// --album-scale-career-milestones: an album's peak on the album chart's own scale; the raw peak otherwise.
	// --album-career-importance: the act reads an album's equivalent through the year's album weight. Off: identical.
	int peak = AlbumScaleCareerMilestones.ObserveActCareerPeak(record);
	// --album-career-credit-off (probe): an LP's chart run credits nothing to the act. Off: not read.
	if (AlbumCareerCreditProbe.Withholds(record)) return;
	if (ActGenreAnchor.Enabled)
		ActGenreAnchor.Observe(artist, record, ChartManager.Instance.GetCurrentChartWeek(), TimeManager.Instance?.CurrentDate.year ?? 1960);

	if (ActCareerArcs.Enabled && ArtistPopulationLifecycle.IsLive && record.baseRecord.format == ReleaseFormat.Single &&
		record.currentPosition is >= 1 and <= 40)
		ActCareerArcs.NationalWeek(artist, ChartManager.Instance.GetCurrentChartWeek(), TimeManager.Instance.CurrentDate.year);
	if (peak > 0 && !record.artistChartEntryCredited) {
		artist.RegisterChartEntry();
		ArtistRecognitionService.OnChartEntry(artist);
		record.artistChartEntryCredited = true;
	}
	if (peak > 0 && peak <= 40 && !record.artistTop40Credited) {
		if (ActCareerArcs.Enabled && ArtistPopulationLifecycle.IsLive)
			ActCareerArcs.Hit(artist, record.baseRecord, ChartManager.Instance.GetCurrentChartWeek(), TimeManager.Instance.CurrentDate.year);
		ActCollaborators.Hit(artist, record.baseRecord);
		artist.RegisterTop40Hit(CreditsCurrentContract(record, artist));
		ArtistRecognitionService.OnTop40(artist);
		record.artistTop40Credited = true;
	}
	if (peak > 0 && peak <= 10 && !record.artistTop10Credited) {
		artist.RegisterTop10Hit();
		ArtistRecognitionService.OnTop10(artist);
		record.artistTop10Credited = true;
	}
	if (peak == 1 && !record.artistNumberOneCredited) {
		artist.RegisterNumberOne();
		ArtistRecognitionService.OnNumberOne(artist);
		record.artistNumberOneCredited = true;
	}
	if (ArtistRecognitionService.TracksWeeklyChartCredit && record.currentPosition > 0)
		ArtistRecognitionService.SettleWeeklyChartCredit(artist, record, ChartManager.Instance.GetCurrentChartWeek(), ArtistRecognition.WeeklyChartCredit);
}

/// <summary>Enabled-only aggregate stock/flow accounting captured at the weekly population boundary.</summary>
public sealed class LaborMarketWeeklySnapshot {
	public int registryPopulation;
	public int initialLegacyPopulation;
	public int enabledInitialReservePopulation;
	public int runtimeFormationPopulation;
	public int activeRostered;
	public int experiencedFreeAgents;
	public int seekingProspects;
	public int latentProspects;
	public int freshSeeking;
	public int freshLatent;
	public int affordableHiringVacancies;
	public int requestedProspectActivations;
	public int actualProspectActivations;
	public int prospectSearchSpellExpirations;
	public int latentRotations;
	public float meanSeekingQuality;
	public float meanLatentQuality;
	public float activationMeanQuality;
	public float activationQ1;
	public float activationQ2;
	public float activationQ3;
	public float activationQ4;
	public int maxProspectMarketSpellCount;
	public int duplicateSeekingEntries;
	public int latentUnsignedPoolEntries;
	public int seekingMissingFromUnsignedPool;
	public int prospectStatusContractConflicts;
}



	private void OnRecordLeftChart(RecordRuntimeData record) {
		if (record?.baseRecord == null) return;

		var artist = GetArtist(record.baseRecord.artistId);
		if (artist == null) return;

		bool weeklyRecognition = ArtistRecognition.WeeklyChartCredit;
		if (ArtistRecognitionService.TracksWeeklyChartCredit && !AlbumCareerCreditProbe.Withholds(record))
			ArtistRecognitionService.SettleWeeklyChartCredit(artist, record, ChartManager.Instance.GetCurrentChartWeek(), weeklyRecognition);
		if (record.artistChartRunCompleted) return;
		// --album-career-credit-off (probe): no career or recognition credit for an LP's run. Off: not read.
		if (!AlbumCareerCreditProbe.Withholds(record)) {
			if (ActGenreAnchor.Enabled) ActGenreAnchor.Complete(artist, record);
			if (ActCareerArcs.Enabled && ArtistPopulationLifecycle.IsLive)
				ActCareerArcs.Exit(artist, record, ChartManager.Instance.GetCurrentChartWeek(), TimeManager.Instance.CurrentDate.year);
			artist.CompleteChartRun(AlbumScaleCareerMilestones.ActCareerPeak(record), record.weeksOnChart, record.totalUnitsSold,
				CreditsCurrentContract(record, artist), record.regionalBreakoutCount,
				AlbumScaleCareerMilestones.PenalizesNeverCharted(record), record.baseRecord.recordId);
			if (!weeklyRecognition)
				ArtistRecognitionService.OnChartRunComplete(artist, record);
			else
				ArtistRecognitionService.ReconcileWeeklyChartCreditAtExit(artist, record);
		}
		record.artistChartRunCompleted = true;
		if (GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true)
			RosterManager.Instance?.RecordChartRunComplete(artist, record);
	}

	internal static bool CreditsCurrentContract(RecordRuntimeData record, SimulatedArtist artist) =>
		!ArtistPopulationLifecycle.Enabled || (record != null && artist != null &&
			record.artistContractSequenceAtRelease == artist.contractSequence);
	
	public void GenerateInitialPool(int year) {
		GD.Print($"ArtistManager: Generating launch roster pool of {initialPoolSize} artists...");
		generatingInitialPool = PeriodArtistTypeMix.MakingOpeningRosters = true;
		try { GenerateInitialArtists(initialPoolSize, year); }
		finally { generatingInitialPool = PeriodArtistTypeMix.MakingOpeningRosters = false; }
		
		if (debugMode) PrintPoolStats();
		GD.Print($"ArtistManager: Generated {artistRegistry.Count} artists with {musicianRegistry.Count} musicians");
	}
	private bool generatingInitialPool;

	private void GenerateInitialArtists(int count, int year) {
		if (PeriodSinglesMix.Any)
			GD.Print($"PERIOD_SINGLES_MIX pool={PeriodSinglesMix.Pool} tradPopOrientation={GenreCatalog.Get(Genre.TraditionalPop).SingleOrientation} " +
				$"rockKeyframes={string.Join("/", GenreCatalog.Get(Genre.RockAndRoll).BaselineKeyframes)} " +
				$"popKeyframes={string.Join("/", GenreCatalog.Get(Genre.TraditionalPop).BaselineKeyframes)}");
		if (!ReferenceEquals(EnabledInitial1960GenreBands, AuthoredInitial1960GenreBands))
			GD.Print("OPENING_GENRE_POOL " + string.Join(" ", GetEnabledInitialPrimaryGenrePrior().Select(p => $"{p.Key}={p.Value:0.0000}")));
		int soloMales = Mathf.RoundToInt(count * 0.25f);
		int soloFemales = Mathf.RoundToInt(count * 0.12f);
		int bands = Mathf.RoundToInt(count * 0.40f);
		int vocalGroups = Mathf.RoundToInt(count * 0.18f);
		int duos = count - soloMales - soloFemales - bands - vocalGroups;
		int orchestras = 0;
		// --period-artist-type-mix: the opening pool follows the 1960 chart's type mix. Off: the fixed split above.
		if (PeriodArtistTypeMix.Enabled)
			(soloMales, soloFemales, duos, vocalGroups, bands, orchestras) = PeriodArtistTypeMix.OpeningCounts(count, year);
		// --period-orchestras: same slots and one genre roll each, reweighted so the pool's genre mix is unchanged.
		// --period-family-type-mix: same slots, one genre roll each, weighted by w_g × P(type | g) so the genre mix holds.
		// Vocal groups read the general table too (the enabled path's own choice; the legacy vocal table is set aside).
		if (PeriodArtistTypeMix.FamilyEnabled) {
			var bandsTable = GenreMarketV2.Enabled ? EnabledInitial1960GenreBands : InitialGeneralGenreBands;
			float[][] cond = PeriodArtistTypeMix.OpeningConditionals(bandsTable, year);
			int[] counts = { soloMales, soloFemales, duos, vocalGroups, bands, orchestras };
			for (int k = 0; k < counts.Length; k++)
				for (int i = 0; i < counts[k]; i++)
					AddUnsignedArtist(GenerateArtist(PeriodArtistTypeMix.Order6[k],
						PeriodArtistTypeMix.OpeningGenreByFamily(Randf(), bandsTable, cond, k), year, null));
			return;
		}
		if (PeriodArtistTypeMix.OrchestrasEnabled) {
			var general = GenreMarketV2.Enabled ? EnabledInitial1960GenreBands : InitialGeneralGenreBands;
			var vocal = GenreMarketV2.Enabled ? EnabledInitial1960GenreBands : InitialVocalGenreBands;
			float q = PeriodArtistTypeMix.InGenreOrchestraShare(PeriodArtistTypeMix.OrchestraShare(year),
				PeriodArtistTypeMix.OrchestralShareOf(general));
			Genre Draw(IReadOnlyList<(float, Genre)> t, bool orch) => PeriodArtistTypeMix.OpeningGenre(Randf(), t, orch, q);
			for (int i = 0; i < soloMales; i++) AddUnsignedArtist(GenerateArtist(ArtistType.SoloMale, Draw(general, false), year, null));
			for (int i = 0; i < soloFemales; i++) AddUnsignedArtist(GenerateArtist(ArtistType.SoloFemale, Draw(general, false), year, null));
			for (int i = 0; i < bands; i++) AddUnsignedArtist(GenerateArtist(ArtistType.Band, Draw(general, false), year, null));
			for (int i = 0; i < vocalGroups; i++) AddUnsignedArtist(GenerateArtist(ArtistType.VocalGroup, Draw(vocal, false), year, null));
			for (int i = 0; i < duos; i++) AddUnsignedArtist(GenerateArtist(ArtistType.Duo, Draw(general, false), year, null));
			for (int i = 0; i < orchestras; i++) AddUnsignedArtist(GenerateArtist(ArtistType.Orchestra, Draw(general, true), year, null));
			return;
		}

		for (int i = 0; i < soloMales; i++) AddUnsignedArtist(GenerateArtist(ArtistType.SoloMale, GetRandomGenre(), year, null));
		for (int i = 0; i < soloFemales; i++) AddUnsignedArtist(GenerateArtist(ArtistType.SoloFemale, GetRandomGenre(), year, null));
		for (int i = 0; i < bands; i++) AddUnsignedArtist(GenerateArtist(ArtistType.Band, GetRandomGenre(), year, null));
		for (int i = 0; i < vocalGroups; i++) AddUnsignedArtist(GenerateArtist(ArtistType.VocalGroup, GetVocalGroupGenre(), year, null));
		for (int i = 0; i < duos; i++) AddUnsignedArtist(GenerateArtist(ArtistType.Duo, GetRandomGenre(), year, null));
	}

	private int launchReserveCount;
	/// <summary>--launch-signing-ear: the reserve is made before the opening draft, so a label filling a place can hear somebody the launch pool
	/// does not hold. The same acts either way: the reserve has its own stream.</summary>
	internal List<SimulatedArtist> GenerateReserveForLaunchDraft(int year) {
		launchReserveCount = GenerateInitialReserve(year);
		return unsignedArtists.Where(a => a.cohort == ArtistCohort.EnabledInitialReserve && IsEligibleUnsignedCandidate(a)).ToList();
	}

	private int GenerateInitialReserve(int year) {
		if (!ArtistPopulationLifecycle.ShouldMaterializeInitialReserveFor(ArtistPopulationLifecycle.Enabled,
			ArtistPopulationLifecycle.SuppressInitialReserve)) return 0;
		// --opening-pool=N: every act in the world on opening day, signed or not (7,000 without it). For measuring; not in the game profile.
		int pool = SimulationArguments.Get().LastOrDefault(a => a.StartsWith("--opening-pool=", StringComparison.Ordinal)) is { } size
			? int.Parse(size["--opening-pool=".Length..], System.Globalization.CultureInfo.InvariantCulture) : enabledLifecycleInitialPoolSize;
		int reserveCount = Mathf.Max(0, pool - artistRegistry.Count);
		if (reserveCount == 0) return 0;
		EnsurePopulationRng();
		generatingInitialReserve = true;
		try { GenerateInitialArtists(reserveCount, year); }
		finally { generatingInitialReserve = false; }
		return reserveCount;
	}

	public void MaterializeEnabledInitialUnsignedReserve(int year) {
		bool drafted = launchReserveCount > 0;
		int reserveCount = drafted ? launchReserveCount : GenerateInitialReserve(year);
		launchReserveCount = 0;
		if (reserveCount == 0) return;
		// The legacy launch allocation stays searchable if it survived initial
		// roster allocation. The new reserve remains population, not a shelf.
		foreach (SimulatedArtist artist in unsignedArtists.Where(artist => artist.contractSequence == 0 &&
			artist.cohort == ArtistCohort.InitialLegacy).ToArray()) {
			artist.prospectMarketStatus = ProspectMarketStatus.Seeking;
			if (ActPatience.Personal) artist.prospectSeekingWeeks = (int)(ActPatience.SearchWeeks(artist, year) * ActPatience.OpeningProgress(artist));
		}
		// After a draft from both pools, whoever was passed over is in the same position whichever pool it came from.
		foreach (SimulatedArtist artist in artistRegistry.Values.Where(artist => drafted
			? artist.contractSequence == 0 && string.IsNullOrEmpty(artist.labelId)
			: artist.cohort == ArtistCohort.EnabledInitialReserve)) {
			artist.prospectMarketStatus = ProspectMarketStatus.Latent;
			artist.prospectSeekingWeeks = 0;
			if (OpeningMarketMidCycle) { if (PlaceInSearchCycle(artist, year)) continue; }
			// Everyone at 0 rests, looks and gives up in step: about 4,000 acts arrive in week 52 and leave in week 130.
			else if (ActPatience.Personal) artist.prospectLatentWeeks = (int)(ActPatience.RestWeeks(artist, year) * ActPatience.OpeningProgress(artist));
			MarkUnsignedPoolRemoval(artist);
		}
		ReconcileEnabledUnsignedPool();
		GD.Print($"ArtistManager: Added {reserveCount} isolated-RNG unsigned reserve artists; " +
			$"market total={artistRegistry.Count}, unsigned={unsignedArtists.Count}");
	}

	/// <summary>--opening-market-mid-cycle: the opening's unsigned acts start partway through the search cycle every later
	/// act lives by (78 weeks looking for a deal, 52 resting), so 60% of them are looking in January 1960. Off, all 4,000
	/// start resting on a clock at zero: 6 acts in the country want a deal on opening day, and the whole reserve starts
	/// looking in one week at the end of December 1960.</summary>
	private static bool OpeningMarketMidCycle => SimulationArguments.Get().Contains("--opening-market-mid-cycle");

	/// <summary>Sets an opening act's place in the cycle from a keyed draw (no stream). True when it starts out looking.</summary>
	private static bool PlaceInSearchCycle(SimulatedArtist artist, int year) {
		ulong hash = 14695981039346656037UL;
		foreach (char value in $"{SimulationSeedBootstrap.RequestedSeed ?? 0UL}|opening-market|{artist.artistId}") { hash ^= value; hash *= 1099511628211UL; }
		hash ^= hash >> 33; hash *= 0xff51afd7ed558ccdUL; hash ^= hash >> 33; hash *= 0xc4ceb9fe1a85ec53UL; hash ^= hash >> 33;
		// Each act's own search and rest lengths with --personal-search-clocks; 78 and 52 weeks without.
		int search = ActPatience.SearchWeeks(artist, year), rest = ActPatience.RestWeeks(artist, year);
		int week = (int)(hash % (ulong)(search + rest));
		if (week >= search) { artist.prospectLatentWeeks = week - search; return false; }
		artist.prospectMarketStatus = ProspectMarketStatus.Seeking;
		artist.prospectSeekingWeeks = week;
		return true;
	}

	internal static int GetDefaultInitialPoolSizeForPath(bool enabledLifecyclePath) =>
		enabledLifecyclePath ? EnabledLifecycleInitialPoolSize : LegacyInitialPoolSize;
	
	public SimulatedArtist GenerateArtist(ArtistType type, Genre genre, int year, string region, ScenePlace formationPlace = null) {
		// A place is a typed fifth argument; the fourth argument remains the calibrated region string.
		if (formationPlace != null && ScenePlaceRegistry.Get(formationPlace.Id) == null)
			throw new ArgumentException("Formation place is not in the identity registry.", nameof(formationPlace));
		artistIdCounter++;
		string id = $"artist_{artistIdCounter:D5}";
		Genre primaryGenre;
		Genre secondaryGenre;
		if (GenreMarketV2.Enabled) {
			(primaryGenre, secondaryGenre) = CanonicalizeEnabledInitialGenres(genre, year, GetRelatedGenre);
		} else {
			primaryGenre = genre;
			secondaryGenre = GetRelatedGenre(genre);
		}
		
		string homeRegion = region ?? GetRandomRegion();
		int yearsActive = generatingRuntimePopulation ? 0 : RandInt(0, 5);
		if ((generatingInitialPool || generatingInitialReserve) && OpeningCareers.IsTeenIdolGenre(primaryGenre))
			yearsActive = 1 + yearsActive % OpeningCareers.RecentFormationYears;
		// --local-type-mix: an act outside the opening rosters is the kind of act its town has, not the kind the chart has. Keyed, no
		// stream; the act's own members then draw as that type. An act authored for the player's story keeps the type it was written as.
		ulong keyedSeed = LocalSceneIdentityService.KeyedSeed;
		string Home() => formationPlace?.Id ?? SceneSourceService.FormationPlace(keyedSeed, id, primaryGenre) ?? LocalSceneIdentityService.InferBase(
			keyedSeed, id, homeRegion, primaryGenre, generatingRuntimePopulation ? ArtistCohort.RuntimeFormation :
				generatingInitialReserve ? ArtistCohort.EnabledInitialReserve : ArtistCohort.InitialLegacy, year - yearsActive);
		if (LocalTypeMix.Enabled && !generatingKeyedArtist && (generatingInitialReserve || generatingRuntimePopulation) && LocalScenes.Observing) {
			string home = Home();
			type = LocalTypeMix.Choose(type, keyedSeed, id, primaryGenre, home, generatingRuntimePopulation ? year + 1 : year);
		}
		var artist = new SimulatedArtist {
			artistId = id,
			type = type,
			primaryGenre = primaryGenre,
			secondaryGenre = secondaryGenre,
			homeRegion = homeRegion,
			formedYear = year - yearsActive,
			careerState = CareerState.Unsigned,
			cohort = generatingRuntimePopulation ? ArtistCohort.RuntimeFormation :
				(generatingInitialReserve ? ArtistCohort.EnabledInitialReserve : ArtistCohort.InitialLegacy),
			prospectMarketStatus = generatingRuntimePopulation ? ProspectMarketStatus.Seeking : ProspectMarketStatus.NotProspect,
			formationPrimaryGenre = primaryGenre,
			formationSecondaryGenre = secondaryGenre,
			lifecycleStatus = ArtistLifecycleStatus.Active
		};
		
		// --act-backgrounds: keyed, no stream.
		actBackground = ActBackgrounds.Enabled && !generatingKeyedArtist && LocalScenes.Observing && ActBackgrounds.Share(primaryGenre) > 0
			? rolled => ActBackgrounds.Of(rolled, keyedSeed, id, primaryGenre, Home(), NameGenerator.Instance?.BlackActShare(primaryGenre, homeRegion) ?? 0) : null;
		GenerateMembers(artist, type, primaryGenre, year);
		actBackground = null;
		if (PeriodLineUps.Enabled) PeriodLineUps.SetAges(artist, year, LineUpUnit(artist));
		if (OpeningCareers.IsTeenIdolGenre(primaryGenre)) {
			foreach (var member in artist.members) member.birthYear = Math.Min(member.birthYear, artist.formedYear - 13);
		}
		AlignFoundersWithFormation(artist);
		ConfigureEasyListeningBandleader(artist,year);
		ConfigureJazzInstrumentalist(artist);
		if (PeriodLineUps.Enabled) PeriodLineUps.ConfigureClassical(artist, LineUpUnit(artist));
		if (ActPersona.Enabled) ActPersona.Practice(artist);
		// Band-member Phase 1b: split axes, keyed on the world seed and person id and anchored on the roles
		// just configured. Consumes nothing from the population or global stream; nothing reads them yet.
		MemberAxesService.EnsureAxes(artist, year);
		// Second roles (MemberRoleService): keyed, read only by player-side studio code.
		MemberRoleService.Ensure(artist, year);
		// Named from the lineup just generated: whoever the name mentions is in the act, and whatever it
		// claims (Trio, Brothers, "and His Orchestra") is true of it. Solo acts go through the same path,
		// so a bluesman can be billed "Little Willie Pugh" while his musician record says William Pugh.
		artist.stageName = GenerateStageName(type, primaryGenre, year, artist);
		artist.RecalculateStats();
		
		artist.momentum = 0f;
		artist.reputation = RandRange(0f, 0.1f);

		// The gatekeeper (Scouting Mechanic Phase 3). Gated: with managers off no draw is made and
		// every artist stays a neutral None, so the population RNG schedule is byte-identical. With
		// managers on this Randf() (stream-aware) shifts the schedule - the accepted reseed.
		if (ManagerSystem.Enabled) {
			artist.manager = RollManagerArchetype(artist);
			artist.managerName = artist.manager == ManagerArchetype.None ? null : GenerateManagerName(artist);
		}

		// Both creation paths (initial population and runtime formation) route through
		// here. Disposition is a pure read of the lineup generated just above, so this
		// takes nothing from the stream the reputation draw left it on.
		ArtistEvolutionService.Initialize(artist, year);
		artistRegistry[id] = artist;
		LocalSceneIdentityService.EnsureArtist(artist, generated: true, formationPlaceId: formationPlace?.Id);
		if (ActPersona.Enabled) ActPersona.Ensure(artist);
		return artist;
	}
	internal static void ConfigureEasyListeningBandleader(SimulatedArtist artist,int year) {
		if(artist.primaryGenre!=Genre.EasyListening||artist.type is ArtistType.Orchestra or ArtistType.VocalGroup)return;
		var mix=PolarRepertoireTable.Current.LiveSetMixes.GetValueOrDefault(nameof(Genre.EasyListening))?.FirstOrDefault(m=>year>=m.FromYear&&year<=m.ToYear);
		if(mix==null||RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|easy-instrumental-role|{artist.artistId}")>=mix.InstrumentalActShare)return;
		// Reuse generated performers and traits. This keyed role choice consumes no population RNG.
		artist.instrumentalPerformance=true;
		var roles=new[]{MusicianRole.Piano,MusicianRole.Bass,MusicianRole.Drums,MusicianRole.Saxophone,MusicianRole.Trumpet,MusicianRole.Violin};
		for(int i=0;i<artist.members.Count;i++) {
			var member=artist.members[i];member.primaryRole=roles[i%roles.Length];member.isLeadVocalist=false;member.isBandLeader=i==0;
			if(i==0)member.isPrimaryWriter=true;
		}
	}
	// Every Jazz lineup was generated around a lead vocalist, so a working instrumental combo
	// could not exist. Keyed like the Easy bandleader: consumes no population RNG. Vocal groups
	// stay vocal; a leader-named solo or duo act is often an instrumentalist.
	internal static bool AuditJazzInstrumentalists=true; // Fixed-world comparator only; never persisted.
	internal static void ConfigureJazzInstrumentalist(SimulatedArtist artist) {
		if(!AuditJazzInstrumentalists||artist.primaryGenre!=Genre.Jazz||artist.type is ArtistType.VocalGroup or ArtistType.Orchestra||artist.members.Count==0)return;
		var t=PolarRepertoireTable.Current;
		float share=artist.type==ArtistType.Band?t.N("jazzInstrumentalBandShare"):t.N("jazzInstrumentalLeaderShare");
		// Most women out front in jazz sang; those who played were pianists (Marian McPartland, Mary Lou Williams).
		bool woman=PeriodArtistTypeMix.WomenEnabled&&artist.type==ArtistType.SoloFemale;
		if(woman)share=.15f;
		if(RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|jazz-instrumental-role|{artist.artistId}")>=share)return;
		artist.instrumentalPerformance=true;
		var leads=woman?new[]{MusicianRole.Piano}:new[]{MusicianRole.Saxophone,MusicianRole.Trumpet,MusicianRole.Piano};
		float draw=RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|jazz-lead-instrument|{artist.artistId}");
		foreach(var member in artist.members) {
			if(member.primaryRole is MusicianRole.LeadVocals or MusicianRole.BackingVocals) {
				member.primaryRole=JazzLead(artist.members.Where(m=>m!=member).Select(m=>m.primaryRole).ToList(),leads,draw);
				// The pianist of a trio no longer doubles on piano; MemberRoleService draws a second part again.
				if(member.secondaryRole==member.primaryRole)member.secondaryRoleVersion=0;
			}
			member.isLeadVocalist=false;
		}
	}
	// What the front person plays, given who else is there: never a second pianist or trumpeter. With bass and drums alone it is
	// a piano trio, now and then a saxophone one (Rollins). A band with all three already gets a second saxophone, alto beside tenor.
	// The shares are judgement.
	internal static MusicianRole JazzLead(IReadOnlyCollection<MusicianRole> others,MusicianRole[] leads,float draw) {
		if(others.Contains(MusicianRole.Bass)&&!others.Any(r=>r is MusicianRole.Piano or MusicianRole.Organ or MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar))
			return draw<.88f?MusicianRole.Piano:MusicianRole.Saxophone;
		var open=leads.Where(r=>!others.Contains(r)).ToArray();
		return open.Length==0?MusicianRole.Saxophone:open[(int)(draw*open.Length)%open.Length];
	}
	
	/// <summary>
	/// GATED ON THE NAMER BEING READY, not on which RNG the population is using.
	/// <para>
	/// This read <c>if (UsesPopulationRng) return $"The {genre} Group {artistIdCounter}"</c>, and
	/// <see cref="UsesPopulationRng"/> is true whenever the population lifecycle is live — which
	/// is every canonical run AND the actual game. So every act in a real playthrough was called
	/// "The DooWop Voices 4821". The guard was protecting the deterministic population stream
	/// from a namer that, since naming v2, has had its own stream and takes nothing from either
	/// the global or the population sequence. It was obsolete rather than load-bearing.
	/// </para>
	/// <para>
	/// <see cref="NameGenerator.IsReady"/> is the correct gate because it is exactly the
	/// condition under which <c>GenerateArtistName</c> falls back to <c>GameRandom.Randi()</c> — the one
	/// path in the naming API that WOULD touch the global stream.
	/// </para>
	/// </summary>
	private string GenerateStageName(ArtistType type, Genre genre, int year, SimulatedArtist artist) {
		if (NameGenerator.Instance?.IsReady() == true) {
			var lineup = BuildNamingLineup(artist);
			// A family act shares the front person's surname; copy it onto the musicians so the
			// "Brothers" on the label is true of the people in the van. Act naming stream only.
			if (NameGenerator.Instance.RollFamilyAct(genre, lineup))
				for (int i = 0; i < lineup.People.Count; i++) lineup.Source[i].lastName = lineup.People[i].Last;
			return NameGenerator.Instance.GenerateArtistName(genre, year, type, null, LabelArchetype.RegionalHustler, lineup);
		}
		if (type is ArtistType.SoloMale or ArtistType.SoloFemale && artist.members.Count > 0) return artist.members[0].FullName;
		// A SEPARATE counter. artistIdCounter is the artist ID source (see GenerateArtist), so
		// borrowing it to number a placeholder name advanced the ID sequence by an extra step per
		// act -- and artistId keys the song-title near-duplicate bucket, so the fallback path was
		// quietly renaming every record in the run as well as the band.
		fallbackNameCounter++;
		return type switch {
			ArtistType.SoloMale or ArtistType.SoloFemale => $"Artist {fallbackNameCounter}",
			ArtistType.Duo => $"The Duo {fallbackNameCounter}",
			ArtistType.VocalGroup => $"The Vocals {fallbackNameCounter}",
			ArtistType.Orchestra when artist.members.Count > 0 => $"{artist.members[0].FullName} and His Orchestra",
			_ => $"The Band {fallbackNameCounter}"
		};
	}
	
	/// <summary>Names a new act again once other people have taken places in it (BandLifeService.TryRecombine), so a duo is not billed
	/// as two people who never joined. Keyed: the act-name stream does not move.</summary>
	internal static void RenameForLineup(SimulatedArtist artist, int year) {
		if (NameGenerator.Instance?.IsReady() != true) return;
		ulong hash = 14695981039346656037UL;
		foreach (char c in $"{SimulationSeedBootstrap.RequestedSeed}|recombined-name|{artist.artistId}") { hash ^= c; hash *= 1099511628211UL; }
		artist.stageName = NameGenerator.Instance.GenerateArtistName(artist.primaryGenre, year, artist.type, null, LabelArchetype.RegionalHustler,
			BuildNamingLineup(artist), new LabelMan.Naming.DeterministicRandom(hash));
	}

	/// <summary>The act's members in billing order -- bandleader, then lead singer, then the rest as
	/// generated -- for the namer. Null for an act with no members (it is then named blind).</summary>
	private static NamingLineup BuildNamingLineup(SimulatedArtist artist) {
		if (artist?.members == null || artist.members.Count == 0) return null;
		var ordered = artist.members.Where(m => m != null)
			.OrderByDescending(m => m.isBandLeader).ThenByDescending(m => m.isLeadVocalist).ToList();
		var l = new NamingLineup { Instrumental = artist.instrumentalPerformance };
		foreach (var m in ordered) { l.People.Add(new LabelMan.Naming.LineupPerson(m.firstName, m.lastName, !m.isMale) { Background = m.background }); l.Source.Add(m); }
		return l;
	}

	/// <summary>A naming lineup that remembers which musician each person came from.</summary>
	private sealed class NamingLineup : LabelMan.Naming.Lineup { public readonly List<Musician> Source = new(); }

	private void GenerateMembers(SimulatedArtist artist, ArtistType type, Genre genre, int year) {
		switch (type) {
			case ArtistType.SoloMale: GenerateSoloArtist(artist, true, genre, year); break;
			case ArtistType.SoloFemale: GenerateSoloArtist(artist, false, genre, year); break;
			case ArtistType.Duo: GenerateDuo(artist, genre, year); break;
			case ArtistType.Trio: GenerateBand(artist, genre, year, trio: true); break;
			case ArtistType.Band: GenerateBand(artist, genre, year); break;
			case ArtistType.VocalGroup: GenerateVocalGroup(artist, genre, year); break;
			case ArtistType.Orchestra: GenerateOrchestra(artist, genre, year); break;
		}
	}

	/// <summary>
	/// A bandleader-arranger and nobody else: the orchestra is hired for each session, like a solo act's
	/// players, so it is not in the lineup and cannot break up. The leader writes and arranges, plays,
	/// and does not sing. Leaders were men, which is what the "and His Orchestra" billing says.
	/// </summary>
	private void GenerateOrchestra(SimulatedArtist artist, Genre genre, int year) {
		var leader = GenerateMusician(true, genre, year, RollBackground(genre, artist.homeRegion), artist.homeRegion);
		MusicianRole[] roles = genre switch {
			Genre.Jazz => new[] { MusicianRole.Trumpet, MusicianRole.Saxophone, MusicianRole.Piano },
			Genre.LatinPop or Genre.BossaNova => new[] { MusicianRole.Trumpet, MusicianRole.Piano, MusicianRole.Saxophone },
			Genre.Classical => new[] { MusicianRole.Violin, MusicianRole.Piano },
			_ => new[] { MusicianRole.Piano, MusicianRole.Violin, MusicianRole.Trumpet, MusicianRole.Saxophone }
		};
		leader.primaryRole = roles[RandInt(0, roles.Length - 1)];
		leader.isLeadVocalist = false;
		leader.isPrimaryWriter = true;
		leader.isBandLeader = true;
		leader.technicalSkill = Mathf.Clamp(leader.technicalSkill + 0.15f, 0f, 1f);
		leader.creativity = Mathf.Clamp(leader.creativity + 0.1f, 0f, 1f);
		leader.studioEfficiency = Mathf.Clamp(leader.studioEfficiency + 0.1f, 0f, 1f);
		// Old hands: an arranger with his own orchestra had served years in someone else's.
		leader.birthYear = Mathf.Min(leader.birthYear, year - RandInt(28, 45));
		artist.instrumentalPerformance = true;
		artist.AddMember(leader, year, true);
	}
	
	private void GenerateSoloArtist(SimulatedArtist artist, bool isMale, Genre genre, int year) {
		var musician = GenerateMusician(isMale, genre, year, RollBackground(genre, artist.homeRegion), artist.homeRegion);
		musician.primaryRole = MusicianRole.LeadVocals;
		musician.isLeadVocalist = true;
		musician.isPrimaryWriter = Randf() > 0.4f;
		musician.isBandLeader = true;
		musician.stagePresence = Mathf.Clamp(musician.stagePresence + 0.15f, 0f, 1f);
		musician.ego = Mathf.Clamp(musician.ego + 0.1f, 0f, 1f);
		musician.ambition = Mathf.Clamp(musician.ambition + 0.1f, 0f, 1f);
		artist.AddMember(musician, year, true);
	}
	
	// Set only while GenerateArtist makes an act's founders: what --act-backgrounds makes of the namer's roll.
	private Func<string, string> actBackground;
	private string RollBackground(Genre genre, string region) {
		string rolled = NameGenerator.Instance?.RollActBackground(genre, region);
		return actBackground == null ? rolled : actBackground(rolled);
	}

	private void GenerateDuo(SimulatedArtist artist, Genre genre, int year) {
		bool sameSex = Randf() > 0.3f;
		bool member1Male = Randf() > 0.35f;
		bool member2Male = sameSex ? member1Male : !member1Male;
		if (!AuditFixedLineUps) {
			var (first, second) = GroupComposition.DuoWomen(genre, LineUpUnit(artist));
			member1Male = !first; member2Male = !second;
		}
		
		// One roll for the act, shared by both halves of the duo.
		string background = RollBackground(genre, artist.homeRegion);
		var member1 = GenerateMusician(member1Male, genre, year, background, artist.homeRegion);
		member1.primaryRole = MusicianRole.LeadVocals;
		member1.isLeadVocalist = true;
		member1.isPrimaryWriter = Randf() > 0.5f;
		
		var member2 = GenerateMusician(member2Male, genre, year, background, artist.homeRegion);
		member2.primaryRole = genre switch {
			Genre.Folk or Genre.Country => MusicianRole.RhythmGuitar,
			Genre.Jazz => MusicianRole.Piano,
			_ => MusicianRole.BackingVocals
		};
		member2.isPrimaryWriter = Randf() > 0.5f;
		
		if (Randf() > 0.5f) member1.isBandLeader = true;
		else member2.isBandLeader = true;
		
		artist.AddMember(member1, year, true);
		artist.AddMember(member2, year, true);
	}
	
	/// <summary>--fixed-group-line-ups: the same-seed comparator, with the constant line-up per genre. Never persisted.</summary>
	internal static bool AuditFixedLineUps = OS.GetCmdlineUserArgs().Contains("--fixed-group-line-ups");

	/// <summary>Draws for <see cref="GroupComposition"/>, keyed on the world seed and the act.</summary>
	private static Func<string, float> LineUpUnit(SimulatedArtist artist) => salt => RepertoireTaxonomy.Unit(
		$"{SimulationSeedBootstrap.RequestedSeed}|line-up|{artist.artistId}|{salt}|");

	/// <summary>
	/// A member past the number the population stream pays for. The person is drawn like any other but from a private stream,
	/// and has an id of its own (<c>mus_x2_000123</c>), so a bigger group moves nothing for the acts formed after it.
	/// </summary>
	private Musician GenerateExtraMusician(SimulatedArtist artist, int index, bool isMale, Genre genre, int year, string background) {
		string id = $"mus_x{index}_{artist.members[0].personId.Replace("mus_", "")}";
		var savedPopulation = populationRng;
		int savedCounter = musicianIdCounter;
		ulong savedGlobal = GameRandom.State;
		try {
			ulong hash = 14695981039346656037UL;
			foreach (char ch in id) { hash ^= ch; hash *= 1099511628211UL; }
			populationRng = new PcgRandom { Seed = (SimulationSeedBootstrap.RequestedSeed ?? 0UL) ^ hash };
			return GenerateMusician(isMale, genre, year, background, artist.homeRegion, id);
		} finally {
			populationRng = savedPopulation;
			musicianIdCounter = savedCounter;
			GameRandom.State = savedGlobal;
		}
	}

	private void GenerateBand(SimulatedArtist artist, Genre genre, int year, bool trio = false) {
		var paid = GetBandLineup(genre);
		var seats = AuditFixedLineUps ? null : trio ? GroupComposition.Trio(genre, LineUpUnit(artist)) : GroupComposition.Band(genre, LineUpUnit(artist), PeriodLineUps.Enabled ? artist.formedYear : null);
		if (trio && seats == null) paid = paid.Take(3).ToList();
		// Rolled once for the whole lineup so a band reads as a band.
		string background = RollBackground(genre, artist.homeRegion);
		
		// The population stream still draws the old fixed line-up, person by person. The seats decide who those people are and
		// how many stay; a band bigger than that draws the rest privately.
		for (int i = 0; i < Math.Max(paid.Count, seats?.Count ?? 0); i++) {
			bool kept = seats == null || i < seats.Count;
			Musician musician;
			if (i < paid.Count) {
				bool rolledMale = paid[i].isMale ?? (Randf() < maleArtistRatio);
				musician = GenerateMusician(seats == null ? rolledMale : !kept || !seats[i].Female, genre, year, background, artist.homeRegion);
				if (i == 0 || (paid[i].role == MusicianRole.LeadGuitar && Randf() > 0.5f)) musician.isPrimaryWriter = Randf() > 0.3f;
			} else musician = GenerateExtraMusician(artist, i, !seats[i].Female, genre, year, background);
			if (!kept) { musicianRegistry.Remove(musician.personId); continue; }
			musician.primaryRole = seats == null ? paid[i].role : seats[i].Role;
			musician.isLeadVocalist = seats == null ? paid[i].isLead : seats[i].Lead;
			musician.isBandLeader = i == 0;
			artist.AddMember(musician, year, true);
		}
		if (seats == null) return;
		if (GroupComposition.FrontDoubles(seats, genre) is MusicianRole doubled) {
			artist.members[0].secondaryRole = doubled;
			artist.members[0].secondaryRoleVersion = MemberRoleService.CurrentVersion;
		}
		// A string quartet, a piano trio, an organ combo: nobody sings.
		if (!seats[0].Lead) artist.instrumentalPerformance = true;
	}
	
	// --no-girl-groups: the same-seed comparator, leaving vocal groups as they were formed before. Never persisted.
	internal static bool AuditGirlGroups = !OS.GetCmdlineUserArgs().Contains("--no-girl-groups");

	/// <summary>
	/// The chance a vocal group is all women. Genre-market-v2 canonicalizes GirlGroup and Motown away before an act is
	/// generated, so the genre can no longer say so. Of the vocal groups first reaching the Hot 100 in 1960-64, women
	/// were 9, 21, 17, 35 and 38% in teen pop and 12, 9, 21, 29 and 17% in R&B, soul and doo-wop together
	/// (SimTools/vocal_group_sex_census.py). The peaks sit about a third above that, and a year earlier, because an act
	/// waits a year or more for a deal and groups signed before the wave still make half the vocal-group hits in 1963
	/// (SimTools/girl_group_projection.py). Acts that open with a label fill the 1960 chart; the opening's unsigned acts
	/// sign in 1961-63, so they belong to the wave. The genre split and the fall after 1964 are judgement.
	/// </summary>
	internal static float AllWomanGroupShare(Genre genre, int year, ArtistCohort cohort = ArtistCohort.RuntimeFormation) {
		float peak = genre switch {
			Genre.TeenPop => .50f, Genre.Soul => .42f, Genre.RnB => .38f, Genre.DooWop => .12f, _ => 0f
		};
		return peak * (cohort == ArtistCohort.InitialLegacy ? .25f : cohort == ArtistCohort.EnabledInitialReserve ? .8f : year switch {
			<= 1960 => .75f, <= 1963 => 1f, 1964 => .8f, 1965 => .6f, _ => .4f
		});
	}


	/// <summary>Keyed on the world seed and the act, so it takes nothing from the population or global stream.</summary>
	private static bool RollAllWomanGroup(SimulatedArtist artist, Genre genre, int year) =>
		GenreMarketV2.Enabled && AuditGirlGroups &&
		RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|girl-group|{artist.artistId}") <
			AllWomanGroupShare(genre, year, artist.cohort);

	/// <summary>Read from the lineup, so nothing extra is saved.</summary>
	internal static bool IsAllWomanGroup(SimulatedArtist artist) =>
		artist?.type == ArtistType.VocalGroup && artist.members.Count > 0 && artist.members.All(m => !m.isMale);

	private void GenerateVocalGroup(SimulatedArtist artist, Genre genre, int year) {
		bool isGirlGroup = genre == Genre.GirlGroup || (genre == Genre.Motown && Randf() > 0.6f);
		// The sexes the stream draws are overridden below, so an all-woman group moves no other act.
		bool allWoman = !isGirlGroup && RollAllWomanGroup(artist, genre, year);
		int paidCount = RandInt(3, 6);
		List<bool> women = AuditFixedLineUps ? null : GroupComposition.VocalGroupWomen(genre, isGirlGroup || allWoman, LineUpUnit(artist));
		int memberCount = women?.Count ?? paidCount;
		bool hasLeadDesignated = false, leadRolled = false;
		string background = RollBackground(genre, artist.homeRegion);
		
		// As in GenerateBand: the stream pays for paidCount people, whatever the size of the group.
		for (int i = 0; i < Math.Max(paidCount, memberCount); i++) {
			Musician musician;
			bool lead = false;
			if (i < paidCount) {
				bool isMale = !isGirlGroup && (Randf() < 0.85f) && !allWoman;
				if (women != null) isMale = i >= memberCount || !women[i];
				musician = GenerateMusician(isMale, genre, year, background, artist.homeRegion);
				lead = !leadRolled && Randf() > 0.3f;
				leadRolled |= lead;
			} else musician = GenerateExtraMusician(artist, i, !women[i], genre, year, background);
			if (i >= memberCount) { musicianRegistry.Remove(musician.personId); continue; }
			
			if (lead) {
				musician.primaryRole = MusicianRole.LeadVocals;
				musician.isLeadVocalist = true;
				musician.isBandLeader = true;
				musician.stagePresence = Mathf.Clamp(musician.stagePresence + 0.2f, 0f, 1f);
				hasLeadDesignated = true;
			} else {
				musician.primaryRole = MusicianRole.BackingVocals;
			}
			artist.AddMember(musician, year, true);
		}
		
		if (!hasLeadDesignated && artist.members.Count > 0) {
			var bestSinger = artist.members.OrderByDescending(m => m.technicalSkill + m.stagePresence).First();
			bestSinger.primaryRole = MusicianRole.LeadVocals;
			bestSinger.isLeadVocalist = true;
			bestSinger.isBandLeader = true;
		}
		
		if (PeriodLineUps.Enabled) PeriodLineUps.SetMixedLead(artist, LineUpUnit(artist));
		if (Randf() > 0.7f) {
			// --group-writer-realism: usually, not always, the most creative member; a passed-over one resents it.
			if (GroupWriterRealism.Enabled) GroupWriterRealism.FlagVocalGroupWriter(artist, year);
			else {
				var smartest = artist.members.OrderByDescending(m => m.creativity).First();
				smartest.isPrimaryWriter = true;
			}
		}
	}
	
	/// <param name="genre">
	/// What the act plays. Passed so a lineup does not come out as five people called Smith:
	/// the namer shades first and last names by the music, and without it every musician in the
	/// game queried the lexicon with the identical <c>{gender, "white"} / {"generic"}</c> tags.
	/// </param>
	/// <param name="background">
	/// Rolled once per act by the caller and shared across the lineup, so a group reads as a
	/// group rather than as N independent draws. Null for an act whose members come from all over.
	/// </param>
	private Musician GenerateMusician(bool isMale, Genre genre, int currentYear, string background, string region, string extraId = null) {
		musicianIdCounter++;
		string id = extraId ?? $"mus_{musicianIdCounter:D6}";
		string firstName, lastName;

		// See GenerateStageName: the gate is whether the namer can serve a name without falling
		// back to GameRandom.Randi(), not which RNG the population happens to be on.
		if (NameGenerator.Instance?.IsReady() == true) {
			var name = NameGenerator.Instance.GeneratePersonName(isMale, genre, background, region);
			(firstName, lastName) = name; background = name.Background;
		} else {
			firstName = isMale ? $"John{musicianIdCounter}" : $"Jane{musicianIdCounter}";
			lastName = $"Doe{musicianIdCounter}";
		}
		
		bool young = Randf() < 0.85f;
		int age = OpeningCareers.IsTeenIdolGenre(genre) ? (young ? RandInt(17, 21) : RandInt(22, 26))
			: (young ? RandInt(18, 29) : RandInt(29, 42));
		int birthYear = Musician.BirthYearFor(id, age, currentYear);
		
		// ethnicity is what the road rules read (HardRoadRules.GroupOf); it is the background the name was drawn for.
		var musician = new Musician(id, firstName, lastName, isMale, birthYear) { background = background, ethnicity = background };
		
		musician.technicalSkill = GenerateStat(0.45f, 0.22f);
		musician.creativity = GenerateStat(0.40f, 0.25f);
		musician.musicalVersatility = GenerateStat(0.45f, 0.20f);
		musician.stagePresence = GenerateStat(0.42f, 0.24f);
		musician.studioEfficiency = GenerateStat(0.50f, 0.20f);
		
		musician.ego = GenerateStat(0.40f, 0.22f);
		musician.ambition = GenerateStat(0.50f, 0.22f);
		musician.reliability = GenerateStat(0.65f, 0.20f);
		musician.loyalty = GenerateStat(0.60f, 0.22f);
		musician.temperament = GenerateStat(0.55f, 0.22f);
		
		musicianRegistry[id] = musician;
		return musician;
	}
	
	private float GenerateStat(float mean, float stdDev) {
		float u1 = Mathf.Max(.000001f, Randf());
		float u2 = Randf();
		float normal = Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.Pi * u2);
		return Mathf.Clamp(mean + normal * stdDev, 0f, 1f);
	}
	
	private IReadOnlyList<(MusicianRole role, bool isLead, bool? isMale)> GetBandLineup(Genre genre) => genre switch {
		Genre.RockAndRoll or Genre.BritishInvasion or Genre.GarageRock => BandLineupRock,
		Genre.SurfRock => BandLineupSurf,
		Genre.Soul or Genre.RnB or Genre.Motown => BandLineupSoul,
		Genre.Jazz => BandLineupJazz,
		Genre.Folk or Genre.FolkRock => BandLineupFolk,
		Genre.Country or Genre.CountryRock => BandLineupCountry,
		Genre.Psychedelic or Genre.AcidRock or Genre.ProgressiveRock => BandLineupPsych,
		Genre.BluesRock or Genre.HardRock => BandLineupBluesRock,
		_ => BandLineupRock
	};
	
	private Genre GetRandomGenre() {
		float roll = Randf();
		return GenreMarketV2.Enabled ? GetEnabledInitialGenreForProbe(roll) : GetLegacyInitialGenreForProbe(roll, vocalGroup: false);
	}

	internal static Genre GetLegacyInitialGenreForProbe(float roll, bool vocalGroup) {
		foreach ((float upper, Genre genre) in vocalGroup ? InitialVocalGenreBands : InitialGeneralGenreBands)
			if (roll < upper) return genre;
		return (vocalGroup ? InitialVocalGenreBands : InitialGeneralGenreBands)[^1].Genre;
	}

	internal static Genre GetEnabledInitialGenreForProbe(float roll) {
		foreach ((float upper, Genre genre) in EnabledInitial1960GenreBands)
			if (roll < upper) return genre;
		return EnabledInitial1960GenreBands[^1].Genre;
	}

	/// <summary>
	/// Exact expected primary-identity prior of the enabled 1960 pool. Every
	/// artist type reads the same commercial prior from one existing genre roll.
	/// This is a fixed prospective cohort, not a realized release-count input.
	/// </summary>
	internal static IReadOnlyDictionary<Genre, float> GetEnabledInitialPrimaryGenrePrior() {
		var result = new Dictionary<Genre, float>();
		AddInitialBandWeights(result, EnabledInitial1960GenreBands, 1f);
		return result;
	}

	private static void AddInitialBandWeights(Dictionary<Genre, float> result,
		IReadOnlyList<(float Upper, Genre Genre)> bands, float cohortWeight) {
		float lower = 0f;
		foreach ((float upper, Genre legacy) in bands) {
			float weight = cohortWeight * (upper - lower);
			lower = upper;
			if (legacy == Genre.GirlGroup) {
				result[Genre.Soul] = result.GetValueOrDefault(Genre.Soul) + weight / 3f;
				result[Genre.TeenPop] = result.GetValueOrDefault(Genre.TeenPop) + weight * 2f / 3f;
				continue;
			}
			Genre canonical = GenreCatalog.MapLegacy(legacy, 1960);
			result[canonical] = result.GetValueOrDefault(canonical) + weight;
		}
	}

	private Genre GetVocalGroupGenre() {
		float roll = Randf();
		return GenreMarketV2.Enabled ? GetEnabledInitialGenreForProbe(roll) : GetLegacyInitialGenreForProbe(roll, vocalGroup: true);
	}

	/// <summary>Draws the legacy secondary once, then applies deterministic enabled-path migration.</summary>
	internal static (Genre Primary, Genre Secondary) CanonicalizeEnabledInitialGenres(
		Genre legacyPrimary, int year, Func<Genre, Genre> drawSecondary) {
		if (drawSecondary == null) throw new ArgumentNullException(nameof(drawSecondary));
		Genre primary = legacyPrimary;
		Genre secondary = drawSecondary(legacyPrimary);
		GenreMigration.Canonicalize(ref primary, ref secondary, year);
		return (primary, secondary);
	}
	
	private Genre GetRelatedGenre(Genre primary) {
		if (GenreMarketV2.Enabled && primary == Genre.Soul) return RandomPick(Genre.RnB, Genre.Gospel, Genre.TeenPop);
		return primary switch {
			Genre.TraditionalPop => RandomPick(Genre.EasyListening, Genre.Jazz, Genre.TeenPop),
			Genre.BaroquePop => RandomPick(Genre.SunshinePop, Genre.FolkRock, Genre.TraditionalPop),
			Genre.SunshinePop => RandomPick(Genre.BaroquePop, Genre.TraditionalPop, Genre.TeenPop),
			Genre.Bubblegum => RandomPick(Genre.TeenPop, Genre.SunshinePop, Genre.RockAndRoll),
			Genre.BritishPop => RandomPick(Genre.BritishBeat, Genre.TeenPop, Genre.RockAndRoll),
			Genre.RockAndRoll => RandomPick(Genre.RnB, Genre.TeenPop, Genre.BluesRock),
			Genre.SurfRock => RandomPick(Genre.RockAndRoll, Genre.GarageRock, Genre.TeenPop),
			Genre.GarageRock => RandomPick(Genre.SurfRock, Genre.BritishBeat, Genre.ProtoPunk),
			Genre.PsychedelicRock => RandomPick(Genre.AcidRock, Genre.GarageRock, Genre.FolkRock),
			Genre.AcidRock => RandomPick(Genre.PsychedelicRock, Genre.ProgressiveRock, Genre.BluesRock),
			Genre.HardRock => RandomPick(Genre.BluesRock, Genre.ProtoMetal, Genre.AcidRock),
			Genre.ProtoMetal => RandomPick(Genre.HardRock, Genre.BluesRock, Genre.AcidRock),
			Genre.ProgressiveRock => RandomPick(Genre.AcidRock, Genre.PsychedelicRock, Genre.BaroquePop),
			Genre.BluesRock => RandomPick(Genre.Blues, Genre.BritishBlues, Genre.RockAndRoll),
			Genre.ProtoPunk => RandomPick(Genre.GarageRock, Genre.RockAndRoll, Genre.HardRock),
			Genre.BritishBeat => RandomPick(Genre.GarageRock, Genre.RockAndRoll, Genre.BritishPop),
			Genre.BritishBlues => RandomPick(Genre.BluesRock, Genre.Blues, Genre.BritishBeat),
			Genre.RnB => RandomPick(Genre.Soul, Genre.DooWop, Genre.Gospel),
			Genre.Soul => RandomPick(Genre.RnB, Genre.Motown, Genre.Gospel),
			Genre.Funk => RandomPick(Genre.Soul, Genre.Boogaloo, Genre.RnB),
			Genre.DooWop => RandomPick(Genre.RnB, Genre.TeenPop, Genre.Soul),
			Genre.TeenPop => RandomPick(Genre.RockAndRoll, Genre.DooWop, Genre.TraditionalPop),
			Genre.Country => RandomPick(Genre.Folk, Genre.RockAndRoll, Genre.Gospel),
			Genre.CountryRock => RandomPick(Genre.Country, Genre.FolkRock, Genre.RockAndRoll),
			Genre.Folk => RandomPick(Genre.Country, Genre.FolkRock, Genre.TraditionalPop),
			Genre.FolkRock => RandomPick(Genre.Folk, Genre.SingerSongwriter, Genre.BaroquePop),
			Genre.ContemporaryFolk => RandomPick(Genre.Folk, Genre.SingerSongwriter, Genre.Country),
			Genre.SingerSongwriter => RandomPick(Genre.FolkRock, Genre.Folk, Genre.ContemporaryFolk),
			Genre.Jazz => RandomPick(Genre.TraditionalPop, Genre.Soul, Genre.RnB),
			Genre.BossaNova => RandomPick(Genre.Jazz, Genre.LatinPop, Genre.EasyListening),
			Genre.Gospel => RandomPick(Genre.Soul, Genre.RnB, Genre.Country),
			Genre.EasyListening => RandomPick(Genre.TraditionalPop, Genre.Jazz, Genre.LatinPop),
			Genre.Blues => RandomPick(Genre.RnB, Genre.Jazz, Genre.RockAndRoll),
			Genre.Classical => RandomPick(Genre.Jazz, Genre.TraditionalPop, Genre.EasyListening),
			Genre.Boogaloo => RandomPick(Genre.LatinPop, Genre.Soul, Genre.Funk),
			Genre.LatinPop => RandomPick(Genre.TexMex, Genre.BossaNova, Genre.Boogaloo),
			Genre.Ska => RandomPick(Genre.LatinPop, Genre.Soul, Genre.RnB),
			Genre.Rocksteady => RandomPick(Genre.Ska, Genre.Soul, Genre.LatinPop),
			Genre.Reggae => RandomPick(Genre.Rocksteady, Genre.Ska, Genre.Soul),
			Genre.Comedy => RandomPick(Genre.TraditionalPop, Genre.Childrens, Genre.TeenPop),
			Genre.Childrens => RandomPick(Genre.TraditionalPop, Genre.Comedy, Genre.TeenPop),
			Genre.TexMex => RandomPick(Genre.Country, Genre.LatinPop, Genre.Blues),
			Genre.GirlGroup => RandomPick(Genre.Motown, Genre.TeenPop, Genre.Soul),
			Genre.Motown => RandomPick(Genre.Soul, Genre.RnB, Genre.GirlGroup),
			_ => GetTraditionalPopFallback(primary)
		};
	}

	private static Genre GetTraditionalPopFallback(Genre primary) {
		GenreSupplyService.ReportTraditionalPopFallback("ArtistManager.GetRelatedGenre", primary);
		return Genre.TraditionalPop;
	}
	
	private Genre RandomPick(Genre a, Genre b, Genre c) => RandInt(0, 2) switch { 0 => a, 1 => b, _ => c };
	private Genre RandomPick(params Genre[] options) => options[RandInt(0, options.Length - 1)];
	
	private string GetRandomRegion() => HomeRegions[RandInt(0, HomeRegions.Length - 1)];

	/// <summary>
	/// Manager rarity is correlated to the ACT, not uniform: a higher-quality act attracts a better
	/// (and more demanding) manager - Sharks/Svengalis/Visionaries don't manage nobodies. This is
	/// what gives the scouting Level-3 reveal its teeth: "managed by a Shark" is partial confirmation
	/// the raw talent is real, even through the perception fog. One stream-aware draw.
	/// </summary>
	/// <summary>Public door onto the same quality-correlated roll used at generation, for a signed
	/// act picking up a manager mid-contract (player-only; see PlayerDesk.ContractNegotiation.cs).
	/// Uses <c>Randf()</c>, which is <c>GameRandom.Randf()</c> outside population generation -- never the
	/// stream-aware population RNG in that context, so this cannot perturb the AI's schedule.</summary>
	public ManagerArchetype RollManagerArchetypeFor(SimulatedArtist artist) => RollManagerArchetype(artist);

	private ManagerArchetype RollManagerArchetype(SimulatedArtist artist) {
		float quality = artist.CalculateBaseQuality();
		float roll = Randf();
		if (quality < 0.45f)   // low: mostly unmanaged or a local hustler scraping by
			return roll < 0.55f ? ManagerArchetype.None
				 : roll < 0.90f ? ManagerArchetype.LocalHustler
				 : ManagerArchetype.Svengali;   // a rare svengali "project" on raw clay
		if (quality < 0.65f)   // mid: hustler-heavy, the occasional shark sniffing potential
			return roll < 0.35f ? ManagerArchetype.None
				 : roll < 0.70f ? ManagerArchetype.LocalHustler
				 : roll < 0.85f ? ManagerArchetype.Shark
				 : roll < 0.93f ? ManagerArchetype.Svengali
				 : ManagerArchetype.Visionary;
		return roll < 0.20f ? ManagerArchetype.None   // high: the pros circle
			 : roll < 0.40f ? ManagerArchetype.LocalHustler
			 : roll < 0.68f ? ManagerArchetype.Shark
			 : roll < 0.85f ? ManagerArchetype.Svengali
			 : ManagerArchetype.Visionary;
	}

	// Keyed: an act gets a manager partly on its quality, so a stream draw here let one line-up move every later act.
	private string GenerateManagerName(SimulatedArtist act) => ManagerNameFor(act, male: RepertoireTaxonomy.Unit(
		$"{SimulationSeedBootstrap.RequestedSeed}|manager-sex|{act.artistId}|") < 0.9f);

	/// <summary>A manager for this act: often somebody from the same neighborhood. Act naming stream only.</summary>
	internal static string ManagerNameFor(SimulatedArtist act, bool male) =>
		NameGenerator.Instance?.GenerateWorkerName("manager", act.geography?.basePlaceId ?? act.homeRegion, !male, lean: People.BackgroundOf(act)).Full;

	private float Randf() => UsesPopulationRng ? populationRng.Randf() : GameRandom.Randf();
	private float RandRange(float min, float max) => UsesPopulationRng ? populationRng.RandfRange(min, max) : (float)GameRandom.RandRange(min, max);
	private int RandInt(int min, int max) => UsesPopulationRng ? populationRng.RandiRange(min, max) : (int)GameRandom.RandRange(min, max);

	/// <summary>Called only by ChartManager's explicit post-chart live sequence.</summary>
	public void AdvancePopulationLifecycle(GameDate date) {
		if (!ArtistPopulationLifecycle.IsLive) return;
		// The lifecycle exit paths test "does this artist still have a live record?" per candidate.
		// That was a GetAllRecords().Any() scan (O(records)) inside a per-artist loop -- O(candidates *
		// records), the accidental ~N^2.9 growth of this phase. allRecords does not change during the
		// lifecycle advance (records are culled in a separate earlier phase), so snapshot the set of
		// artist ids holding an uncompleted record once here and reduce each test to an O(1) lookup.
		RebuildLiveRecordArtistIndex();
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		formedThisWeek = 0;
		if (formationYear != date.year) {
			bool rollover = formationYear >= 0;
			formationYear = date.year;
			formationAccumulator = 0d;
			formationYearPeakTarget = 0;
			formedYtd = 0;
			recentRuntimeFormationCounts.Clear();
			// Band-member simulation: the annual pass over the year that just ended. A no-op unless band life
			// is observing or lineup churn is on; draws nothing from any stream (every chance is keyed).
			if (rollover) BandLifeService.OnYearBoundary(date.year);
		}
		// --continuous-band-life: strain and departure stages every week (a no-op otherwise).
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.BandLifeWeek))
			BandLifeService.OnWeek(date.year, week);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.PopulationOwnership))
			ReconcileLifecycleAndOwnership(date.year, week, advanceUnownedWeeks: true);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.PopulationExits))
			ApplyLifecycleExits(date.year);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.PopulationFormation))
			MaterializeRuntimeFormation(date);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.PopulationProspects)) {
			prospectCandidatesBuffer.Clear();
			foreach (SimulatedArtist artist in artistRegistry.Values) {
				if (artist != null && artist.prospectMarketStatus != ProspectMarketStatus.NotProspect &&
					artist.lifecycleStatus == ArtistLifecycleStatus.Active && string.IsNullOrEmpty(artist.labelId)) {
					prospectCandidatesBuffer.Add(artist);
				}
			}
			ExpireCompletedProspectSearchSpells(date.year);
			RotateRestedLatentProspects(date.year);
			ActivateProspectsForHiringOpportunities();
		}
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.PopulationOwnership))
			ReconcileLifecycleAndOwnership(date.year, week, advanceUnownedWeeks: false);
	}

	private void MaterializeRuntimeFormation(GameDate date) {
		EnsurePopulationRng();
		int annualTarget = CalculateResponsiveAnnualFormationTarget(lastHiringOpportunities, lastSeekingProspects,
			lastLatentProspects);
		formationYearPeakTarget = Mathf.Max(formationYearPeakTarget, annualTarget);
		int count = CalculateCalendarFormationCount(ref formationAccumulator, formedYtd, annualTarget,
			formationYearPeakTarget, FormationSeason.Enabled ? FormationSeason.WeekRate(RuntimeFormationSupply(date.year), date) : 1f);
		// THE SERVO SEAM (SimTools/BandMemberSimulationDirective.md §2.19). Solo spin-outs built at the year
		// boundary already filled a vacancy, so the servo forms that many fewer fresh acts. They count toward
		// the year's quota exactly as a fresh formation does: lineup churn changes who forms, never how many.
		// Zero unless lineup churn has built an act, so this loop is untouched with the feature off.
		int peopleBuilt = BandLifeService.ConsumeFormationDebt(count);
		if (peopleBuilt > 0) {
			count -= peopleBuilt;
			formedThisWeek += peopleBuilt;
			formedYtd += peopleBuilt;
		}
		// Acts band life dissolved are refilled here (world-scope churn only; zero otherwise). They form like any
		// fresh act but sit outside the calendar quota, so they replace acts rather than displace the servo's own.
		int dayOfYear = (date.month - 1) * 30 + Mathf.Min(date.day, 30);
		int refills = BandLifeService.ReleaseFormationCredit(Mathf.Max(1, (int)Math.Ceiling((365 - dayOfYear) / 7.0)));
		for (int i = 0; i < count + refills; i++) {
			bool quota = i < count;
			generatingRuntimePopulation = true;
			try {
				// This scope includes every runtime-formation decision.  In
				// particular, genre and artist-type selection must not consume the
				// global simulation stream before attribute generation begins.
				Genre primary = ChooseRuntimeFormationGenre(date.year, date);
				float secondaryDraw = ActPersona.Enabled ? Randf() : 0;
				Genre secondary = ActPersona.Enabled ? primary : ChooseRuntimeSecondaryGenre(primary, date.year);
				ArtistType type = ChooseRuntimeArtistType(date.year, primary);
				SimulatedArtist artist = GenerateArtist(type, primary, date.year, null);
				if (ActPersona.Enabled) secondary = ChooseRuntimeSecondaryGenre(primary, date.year, artist, secondaryDraw);
				artist.secondaryGenre = secondary;
				artist.formationSecondaryGenre = secondary;
				artist.formedYear = date.year;
				artist.cohort = ArtistCohort.RuntimeFormation;
				artist.prospectMarketStatus = ProspectMarketStatus.Seeking;
				// Recombination (world-scope lineup churn only): staff part of the new act from pooled people
				// whose scenes adjoin this genre. Generated first, so the population stream is unchanged.
				BandLifeService.TryRecombine(artist, date.year);
				AddUnsignedArtist(artist);
				recentRuntimeFormationCounts[primary] = recentRuntimeFormationCounts.GetValueOrDefault(primary) + 1;
				formedThisWeek++;
				if (quota) formedYtd++;
				EmitPopulationEvent("formation", artist);
			} finally {
				generatingRuntimePopulation = false;
			}
		}
	}

	private void ExpireCompletedProspectSearchSpells(int year) {
		int expirations = 0;
		for (int i = 0; i < prospectCandidatesBuffer.Count; i++) {
			SimulatedArtist artist = prospectCandidatesBuffer[i];
			if (!IsSeekingProspect(artist)) continue;
			if (!AdvanceProspectSearchWeekForProbe(artist, year)) continue;
			MarkUnsignedPoolRemoval(artist);
			expirations++;
			// The completed spell is the only place a career can end. Everyone else
			// stays held in the reservoir at the cost of one spell's seniority.
			if (ShouldApplyTerminalExit(artist, year)) ApplyTerminalExit(artist, year);
			else if (ActPatience.GivesUpForGood(artist, year) && RosterManager.Instance?.IsHeldForPlayer(artist.artistId) != true)
				ApplyTerminalExit(artist, year, "Gave up looking for a deal", "gave up looking for a deal");
			else EmitPopulationEvent("prospect-search-expired", artist);
		}
		FlushUnsignedPoolRemovals();
		laborMarketWeekly.prospectSearchSpellExpirations = expirations;
	}

	/// <summary>
	/// Returns rested talent to the searchable market on its own clock. Demand-driven
	/// activation below still runs and still serves the least-exposed acts first; this
	/// only guarantees that being passed over is a spell out of the market rather than
	/// a permanent disappearance from it.
	/// </summary>
	private void RotateRestedLatentProspects(int year) {
		int rotations = 0;
		for (int i = 0; i < prospectCandidatesBuffer.Count; i++) {
			SimulatedArtist artist = prospectCandidatesBuffer[i];
			if (!IsLatentProspect(artist)) continue;
			if (++artist.prospectLatentWeeks < ActPatience.RestWeeks(artist, year)) continue;
			ReturnProspectToSearchableMarket(artist);
			rotations++;
			EmitPopulationEvent("prospect-rotated", artist);
		}
		laborMarketWeekly.latentRotations = rotations;
	}

	internal static int GetLatentRotationWeeksForProbe() => LatentRotationWeeks;
	internal static bool ShouldRotateLatentProspectForProbe(int latentWeeks) => latentWeeks >= LatentRotationWeeks;

	private void ReturnProspectToSearchableMarket(SimulatedArtist artist) {
		artist.prospectMarketStatus = ProspectMarketStatus.Seeking;
		artist.prospectSeekingWeeks = 0;
		artist.prospectLatentWeeks = 0;
		AddUnsignedArtist(artist);
	}

	/// <summary>
	/// Hiring demand is a count of unfilled roster slots, not of labels that have
	/// one. A major with eight vacancies and a one-artist label with one used to
	/// contribute exactly 1 each, so the activation budget in
	/// <see cref="CalculateProspectActivationCount"/> was capped far below the slots
	/// actually on offer and the formation servo read the same under-count. Counting
	/// slots is tier-neutral: it does not edge out small labels, it counts their
	/// demand at its true size of one rather than inflating it to a major's. The
	/// affordability gate is unchanged, so a label that cannot pay an advance still
	/// contributes nothing.
	/// </summary>
	internal static int GetAffordableHiringVacancies(AILabel label) =>
		label?.IsActive == true && label.CanAffordToSign(label.PreviewScoutingGate(useOperatingRosterTarget: true).EstimatedAdvance)
			? Mathf.Max(0, label.OperatingRosterTarget - label.CurrentRosterSize) : 0;

	/// <summary>Acts off the market that a label made a concrete approach to and that agreed to consider it
	/// (PlayerDesk.DirectApproach). Read once a week by the activation pass; null without a player label.</summary>
	public Func<IReadOnlyCollection<string>> DirectApproachProvider { get; set; }

	/// <summary>The player signs an act that said yes while still off the market (PlayerDesk.DirectApproach, signing
	/// realism step 3). It joins the free-agent pool only inside the signing call, so the AI market never sees it on
	/// offer and the ownership seam still reads it as a free-agent contract. A no-op for anyone not latent.</summary>
	public void ReleaseLatentForPlayerSigning(SimulatedArtist artist) {
		if (IsLatentProspect(artist)) ReturnProspectToSearchableMarket(artist);
	}

	private void ActivateProspectsForHiringOpportunities() {
		seekingBuffer.Clear();
		latentBuffer.Clear();
		int freshSeekingCount = 0;
		int freshLatentCount = 0;
		for (int i = 0; i < prospectCandidatesBuffer.Count; i++) {
			SimulatedArtist artist = prospectCandidatesBuffer[i];
			if (IsSeekingProspect(artist)) {
				seekingBuffer.Add(artist);
				if (IsFirstContractProspect(artist)) freshSeekingCount++;
			} else if (IsLatentProspect(artist)) {
				latentBuffer.Add(artist);
				if (IsFirstContractProspect(artist)) freshLatentCount++;
			}
		}
		int opportunities = 0;
		List<AILabel> labels = ChartManager.Instance?.GetAllLabels();
		if (labels != null)
			for (int i = 0; i < labels.Count; i++) opportunities += GetAffordableHiringVacancies(labels[i]);
		lastHiringOpportunities = opportunities;
		lastSeekingProspects = freshSeekingCount;
		lastLatentProspects = freshLatentCount;
		int requested = CalculateProspectActivationCount(latentBuffer.Count, seekingBuffer.Count, opportunities);
		// A concrete approach from a label that has heard the act is demand for THAT act. The player's desk supplies the
		// acts it approached, already capped by its own open roster slots; they come back first and on top of the AI's
		// budget, so they take nobody else's activation. Null in a world without a player: the pass is unchanged.
		var approached = DirectApproachProvider?.Invoke();
		List<SimulatedArtist> activated = null;
		if (approached != null && approached.Count > 0) {
			List<SimulatedArtist> considered = null;
			for (int i = 0; i < latentBuffer.Count; i++) {
				SimulatedArtist a = latentBuffer[i];
				if (approached.Contains(a.artistId)) (considered ??= new()).Add(a);
			}
			if (considered != null) {
				considered.Sort((a, b) => string.CompareOrdinal(a.artistId, b.artistId));
				activated = considered;
				if (requested > 0) {
					var consideredSet = new HashSet<SimulatedArtist>(considered);
					var remainingLatent = new List<SimulatedArtist>(latentBuffer.Count - considered.Count);
					for (int i = 0; i < latentBuffer.Count; i++)
						if (!consideredSet.Contains(latentBuffer[i])) remainingLatent.Add(latentBuffer[i]);
					IReadOnlyList<SimulatedArtist> ordered = OrderLatentProspects(remainingLatent);
					int take = Math.Min(requested, ordered.Count);
					for (int i = 0; i < take; i++) activated.Add(ordered[i]);
				}
			}
		}
		if (activated == null && requested > 0 && latentBuffer.Count > 0) {
			IReadOnlyList<SimulatedArtist> ordered = OrderLatentProspects(latentBuffer);
			int take = Math.Min(requested, ordered.Count);
			activated = new List<SimulatedArtist>(take);
			for (int i = 0; i < take; i++) activated.Add(ordered[i]);
		}
		if (activated != null) {
			for (int i = 0; i < activated.Count; i++) {
				SimulatedArtist artist = activated[i];
				ReturnProspectToSearchableMarket(artist);
				EmitPopulationEvent("prospect-activated", artist);
			}
		}
		int rotations = laborMarketWeekly.latentRotations;
		laborMarketWeekly = BuildLaborMarketSnapshot(opportunities, requested, (IReadOnlyList<SimulatedArtist>)activated ?? Array.Empty<SimulatedArtist>());
		laborMarketWeekly.latentRotations = rotations;
	}

	private LaborMarketWeeklySnapshot BuildLaborMarketSnapshot(int opportunities, int requested, IReadOnlyList<SimulatedArtist> activated) {
		int registryPopulation = 0;
		int initialLegacyPopulation = 0;
		int enabledInitialReservePopulation = 0;
		int runtimeFormationPopulation = 0;
		int activeRostered = 0;
		int experiencedFreeAgents = 0;
		int seekingProspects = 0;
		int latentProspects = 0;
		int freshSeeking = 0;
		int freshLatent = 0;
		double seekingQualitySum = 0d;
		double latentQualitySum = 0d;
		int maxProspectMarketSpellCount = 0;
		bool hasAnyArtist = false;
		int seekingMissingFromUnsignedPool = 0;
		int prospectStatusContractConflicts = 0;

		foreach (SimulatedArtist artist in artistRegistry.Values) {
			registryPopulation++;
			hasAnyArtist = true;
			switch (artist.cohort) {
				case ArtistCohort.InitialLegacy: initialLegacyPopulation++; break;
				case ArtistCohort.EnabledInitialReserve: enabledInitialReservePopulation++; break;
				case ArtistCohort.RuntimeFormation: runtimeFormationPopulation++; break;
			}
			bool active = artist.lifecycleStatus == ArtistLifecycleStatus.Active;
			bool unowned = string.IsNullOrEmpty(artist.labelId);
			if (active && !unowned) activeRostered++;
			if (artist.contractSequence > 0 && unowned && active) experiencedFreeAgents++;
			if (artist.prospectMarketStatus == ProspectMarketStatus.Seeking && active && unowned) {
				seekingProspects++;
				if (artist.contractSequence == 0) freshSeeking++;
				seekingQualitySum += artist.CalculateBaseQuality();
				if (!unsignedArtistSet.Contains(artist)) seekingMissingFromUnsignedPool++;
			} else if (artist.prospectMarketStatus == ProspectMarketStatus.Latent && active && unowned) {
				latentProspects++;
				if (artist.contractSequence == 0) freshLatent++;
				latentQualitySum += artist.CalculateBaseQuality();
			}
			if (artist.prospectMarketSpellCount > maxProspectMarketSpellCount) maxProspectMarketSpellCount = artist.prospectMarketSpellCount;
			if (artist.prospectMarketStatus != ProspectMarketStatus.NotProspect && (!unowned || !active))
				prospectStatusContractConflicts++;
		}

		activationQualityBuffer.Clear();
		double activationQualitySum = 0d;
		for (int i = 0; i < activated.Count; i++) {
			float q = activated[i].CalculateBaseQuality();
			activationQualityBuffer.Add(q);
			activationQualitySum += q;
		}
		if (activationQualityBuffer.Count > 1) activationQualityBuffer.Sort();
		int latentUnsignedPoolEntries = 0;
		for (int i = 0; i < unsignedArtists.Count; i++)
			if (IsLatentProspect(unsignedArtists[i])) latentUnsignedPoolEntries++;

		return new LaborMarketWeeklySnapshot {
			registryPopulation = registryPopulation,
			initialLegacyPopulation = initialLegacyPopulation,
			enabledInitialReservePopulation = enabledInitialReservePopulation,
			runtimeFormationPopulation = runtimeFormationPopulation,
			activeRostered = activeRostered,
			experiencedFreeAgents = experiencedFreeAgents,
			seekingProspects = seekingProspects, latentProspects = latentProspects,
			freshSeeking = freshSeeking, freshLatent = freshLatent,
			affordableHiringVacancies = opportunities,
			requestedProspectActivations = requested, actualProspectActivations = activated.Count,
			prospectSearchSpellExpirations = laborMarketWeekly.prospectSearchSpellExpirations,
			meanSeekingQuality = seekingProspects == 0 ? 0f : (float)(seekingQualitySum / seekingProspects),
			meanLatentQuality = latentProspects == 0 ? 0f : (float)(latentQualitySum / latentProspects),
			activationMeanQuality = activated.Count == 0 ? 0f : (float)(activationQualitySum / activated.Count),
			activationQ1 = Quartile(activationQualityBuffer, .25f), activationQ2 = Quartile(activationQualityBuffer, .50f),
			activationQ3 = Quartile(activationQualityBuffer, .75f), activationQ4 = Quartile(activationQualityBuffer, 1f),
			maxProspectMarketSpellCount = hasAnyArtist ? maxProspectMarketSpellCount : 0,
			duplicateSeekingEntries = GetDuplicateSeekingEntries(), latentUnsignedPoolEntries = latentUnsignedPoolEntries,
			seekingMissingFromUnsignedPool = seekingMissingFromUnsignedPool,
			prospectStatusContractConflicts = prospectStatusContractConflicts
		};
	}

	// Participation is no longer restricted to artists who have never had a contract.
	// A proven act with a chart history is more likely to get another deal than an
	// unknown, so locking the reservoir behind contractSequence == 0 put exactly the
	// wrong half of the market on a death clock.
	private static bool IsSeekingProspect(SimulatedArtist artist) => artist != null && artist.prospectMarketStatus == ProspectMarketStatus.Seeking &&
		artist.lifecycleStatus == ArtistLifecycleStatus.Active && string.IsNullOrEmpty(artist.labelId);
	private static bool IsLatentProspect(SimulatedArtist artist) => artist != null && artist.prospectMarketStatus == ProspectMarketStatus.Latent &&
		artist.lifecycleStatus == ArtistLifecycleStatus.Active && string.IsNullOrEmpty(artist.labelId);
	// Participation is open to everyone; the *formation* signal is not. See
	// CalculateResponsiveAnnualFormationTarget for why the two counts differ.
	private static bool IsFirstContractProspect(SimulatedArtist artist) => artist?.contractSequence == 0;
	private static float MeanQuality(IEnumerable<SimulatedArtist> artists) {
		float[] values = artists.Select(artist => artist.CalculateBaseQuality()).ToArray();
		return values.Length == 0 ? 0f : values.Average();
	}
	private static float Quartile(IReadOnlyList<float> ordered, float fraction) => ordered.Count == 0 ? 0f : ordered[Mathf.Clamp(Mathf.CeilToInt(ordered.Count * fraction) - 1, 0, ordered.Count - 1)];
	internal static ulong GetProspectActivationKey(string artistId) {
		const ulong offset = 14695981039346656037UL, prime = 1099511628211UL;
		ulong hash = offset;
		foreach (char value in $"prospect-participation-v1|{artistId}") { hash ^= value; hash *= prime; }
		return hash;
	}
	internal static int CalculateProspectActivationCount(int latentCount, int seekingCount, int hiringOpportunities) =>
		Mathf.Min(Mathf.Max(0, latentCount), Mathf.Max(0, hiringOpportunities - Mathf.Max(0, seekingCount)));
	internal static IReadOnlyList<SimulatedArtist> OrderLatentProspects(IEnumerable<SimulatedArtist> latent) => latent
		.OrderBy(artist => artist.prospectMarketSpellCount).ThenBy(artist => artist.GetProspectActivationKeyCached())
		.ThenBy(artist => artist.artistId, StringComparer.Ordinal).ToArray();
	internal static bool AdvanceProspectSearchWeekForProbe(SimulatedArtist artist, int year = 1960) {
		if (!IsSeekingProspect(artist)) return false;
		artist.prospectSeekingWeeks++;
		if (artist.prospectSeekingWeeks < ActPatience.SearchWeeks(artist, year)) return false;
		artist.prospectMarketStatus = ProspectMarketStatus.Latent;
		artist.prospectSeekingWeeks = 0;
		artist.prospectMarketSpellCount++;
		return true;
	}
	private int GetDuplicateSeekingEntries() {
		var seen = new HashSet<SimulatedArtist>();
		return unsignedArtists.Count(artist => IsSeekingProspect(artist) && !seen.Add(artist));
	}

	/// <summary>
	/// The annual ceiling is measured against the highest target the year has asked for,
	/// not against this week's. Both counts are needed: the accumulator paces formation
	/// and the ceiling stops a 53-Friday year from over-filling its quota. Reading the
	/// ceiling off the current week made a dip in hiring vacancies retroactively declare
	/// the year already over-supplied -- formation halted outright and the fractional
	/// carry was discarded, so the weeks were never repaid. Measured cost of that at the
	/// contract-term head: 1968 asked for a mean 569 and delivered 473 across 35 live
	/// weeks of 52. A dip should slow formation, which the accumulator already does on
	/// its own, and must not cancel weeks the year had already earned.
	/// </summary>
	// The accumulator is double, not float. Its weekly increment is target/52 and the
	// year is meant to land on the quota exactly; in float32 the rounding error over 52
	// additions scales with the increment and at the raised quota it overran the 1e-5
	// epsilon, losing the final act of the year. The old 300/1200 quotas were small
	// enough to stay inside it by luck, so this read as a probe failure rather than as
	// the precision limit it is.
	internal static int CalculateCalendarFormationCount(ref double accumulator, int formedYtd,
		int annualTarget = BaseAnnualRuntimeFormationCount, int yearPeakTarget = 0, float season = 1f) {
		int target = Mathf.Clamp(annualTarget, BaseAnnualRuntimeFormationCount, MaximumAnnualRuntimeFormationCount);
		int ceiling = Mathf.Max(target, Mathf.Clamp(yearPeakTarget, BaseAnnualRuntimeFormationCount,
			MaximumAnnualRuntimeFormationCount));
		int remaining = Mathf.Max(0, ceiling - formedYtd);
		accumulator += target / (double)NominalRuntimeFormationWeeks * season;
		if (remaining == 0) return 0;
		int count = Math.Min(remaining, (int)Math.Floor(accumulator + 1e-9d));
		accumulator -= count;
		return count;
	}

	/// <summary>
	/// Annual formation answers the share of hiring demand the existing prospect market
	/// cannot cover, and both counts are deliberately first-contract only. The
	/// reservoir now holds experienced free agents alongside first-timers, but an
	/// artist is in it precisely because labels kept passing over them, and reading
	/// that pool as supply is what let the market look well-stocked while discovery
	/// pools ran dry. Measured with the reservoir included, the servo fell back to the
	/// base rate for the whole back half of the decade and fresh supply visible to
	/// scouts collapsed by a factor of ten. Holding surplus talent rather than
	/// destroying it does not make it fungible with new talent.
	///
	/// The signal is last week's, because formation is materialized before prospect
	/// activation recomputes it. That one-week lag is deterministic and keeps the two
	/// steps free of a circular dependency.
	/// </summary>
	internal static int CalculateResponsiveAnnualFormationTarget(int hiringOpportunities, int seekingProspects,
		int latentProspects) {
		if (hiringOpportunities <= 0) return BaseAnnualRuntimeFormationCount;
		int supply = Mathf.Max(0, seekingProspects) + Mathf.Max(0, latentProspects);
		float unmetShare = Mathf.Clamp((hiringOpportunities - supply) / (float)hiringOpportunities, 0f, 1f);
		return Mathf.Clamp(Mathf.RoundToInt(BaseAnnualRuntimeFormationCount * (1f + FormationDemandGain * unmetShare)),
			BaseAnnualRuntimeFormationCount, MaximumAnnualRuntimeFormationCount);
	}

	private void EnsurePopulationRng() {
		if (populationRng != null) return;
		populationRng = new PcgRandom();
		ulong seed = SimulationSeedBootstrap.RequestedSeed ?? 0UL;
		populationRng.Seed = seed ^ 0x617274697374706fUL; // "artistpo", stable namespace
	}

	private ArtistType ChooseRuntimeArtistType(int year, Genre primary) {
		float roll = Randf();
		// --period-artist-type-mix: the same one roll, read against next year's chart mix. Off: the fixed split.
		// --period-orchestras: in an orchestral genre the roll first reads q = O / F, where F is the orchestral
		// genres' share of this same formation draw's supply weights (no RNG).
		// --period-family-type-mix: the same one roll over P(type | primary), solved against this draw's supply weights.
		if (PeriodArtistTypeMix.FamilyEnabled) return PeriodArtistTypeMix.PickByFamily(roll, year, primary, RuntimeFormationSupply(year));
		if (PeriodArtistTypeMix.Enabled) return PeriodArtistTypeMix.Pick(roll, year, primary,
			PeriodArtistTypeMix.OrchestrasEnabled && PeriodArtistTypeMix.IsOrchestralGenre(primary) ? RuntimeOrchestralGenreShare(year) : 0f);
		return roll < .25f ? ArtistType.SoloMale : roll < .37f ? ArtistType.SoloFemale :
			roll < .77f ? ArtistType.Band : roll < .95f ? ArtistType.VocalGroup : ArtistType.Duo;
	}

	private Genre ChooseRuntimeFormationGenre(int year, GameDate? date = null) {
		IReadOnlyList<Genre> genres = GenreSupplyService.GetAvailableGenres(year);
		if (genres.Count == 0) return Genre.TraditionalPop;
		float Season(Genre genre) => date is { } day ? FormationSeason.GenreRate(genre, day) : 1f;
		float total = genres.Sum(genre => GenreSupplyService.GetSupplyWeight(genre, null, null, null, year,
			recentRuntimeFormationCounts, recentRuntimeFormationCounts) * Season(genre));
		float target = Randf() * total;
		foreach (Genre genre in genres) {
			target -= GenreSupplyService.GetSupplyWeight(genre, null, null, null, year, recentRuntimeFormationCounts, recentRuntimeFormationCounts) * Season(genre);
			if (target <= 0f) return genre;
		}
		return genres[^1];
	}

	/// <summary>The formation genre draw's own weights, as (genre, weight). No RNG.</summary>
	private List<(Genre G, float W)> RuntimeFormationSupply(int year) =>
		GenreSupplyService.GetAvailableGenres(year).Select(genre => (genre, GenreSupplyService.GetSupplyWeight(genre, null, null, null, year,
			recentRuntimeFormationCounts, recentRuntimeFormationCounts))).ToList();

	/// <summary>F at runtime: the orchestral genres' share of the formation supply weights (the genre draw's own table).</summary>
	private float RuntimeOrchestralGenreShare(int year) {
		float total = 0f, orchestral = 0f;
		foreach (Genre genre in GenreSupplyService.GetAvailableGenres(year)) {
			float w = GenreSupplyService.GetSupplyWeight(genre, null, null, null, year, recentRuntimeFormationCounts, recentRuntimeFormationCounts);
			total += w;
			if (PeriodArtistTypeMix.IsOrchestralGenre(genre)) orchestral += w;
		}
		return total <= 0f ? 0f : orchestral / total;
	}

	private Genre ChooseRuntimeSecondaryGenre(Genre primary, int year, SimulatedArtist act = null, float? savedRoll = null) {
		IReadOnlyList<Genre> available = GenreSupplyService.GetAvailableGenres(year);
		Genre[] related = available.Where(candidate => candidate != primary &&
			GenreMarketMomentumService.GetAdjacency(primary, candidate) > 0f).ToArray();
		if (related.Length == 0) related = available.Where(candidate => candidate != primary).ToArray();
		if (ActPersona.Enabled && related.Length > 0) {
			var contacts = SceneSourceService.Institutions.Where(i => i.PlaceId == act?.geography?.basePlaceId ||
				act?.sceneParticipations?.Any(s => s.placeId == i.PlaceId && s.endWeek == null) == true)
				.SelectMany(i => i.Families).ToHashSet();
			float Weight(Genre g) => .15f + GenreMarketMomentumService.GetAdjacency(primary, g) +
				(contacts.Contains(GenreCatalog.Get(g).Family) ? .3f : 0);
			float draw = (savedRoll ?? Randf()) * related.Sum(Weight);
			foreach (var g in related) if ((draw -= Weight(g)) <= 0) return g;
			return related[^1];
		}
		return related.Length == 0 ? primary : related[RandInt(0, related.Length - 1)];
	}

	/// <summary>
	/// The two sweeps here used to run per inactive artist: one
	/// <see cref="List{T}.RemoveAll"/> over the unsigned pool and one over every label's
	/// roster, inside the loop over the whole registry. That is quadratic in the pool and
	/// in (labels x roster), and the pool is exactly what a raised formation rate grows --
	/// it stayed cheap only while formation was 300/yr and the registry never passed
	/// ~10,000. Collecting the departures first and sweeping once is the same removal in
	/// the same survivor order, because RemoveAll is stable and the batch is a set of
	/// identities rather than a predicate over state.
	/// </summary>
	private void ReconcileLifecycleAndOwnership(int year, int week, bool advanceUnownedWeeks) {
		departedThisSweep.Clear();
		foreach (SimulatedArtist artist in artistRegistry.Values) {
			if (artist.lifecycleStatus != ArtistLifecycleStatus.Active) {
				artist.isActive = false;
				artist.labelId = null;
				departedThisSweep.Add(artist);
				continue;
			}
			artist.isActive = true;
			if (string.IsNullOrEmpty(artist.labelId)) {
				if (advanceUnownedWeeks) artist.weeksContinuouslyUnowned++;
			} else {
				artist.weeksContinuouslyUnowned = 0;
			}
		}
		if (departedThisSweep.Count > 0) {
			MarkUnsignedPoolRemovals(departedThisSweep);
			foreach (AILabel label in ChartManager.Instance?.GetAllLabels() ?? EmptyLabelList)
				label.roster?.RemoveAll(departedThisSweep.Contains);
		}
		ReconcileEnabledUnsignedPool();
	}

	/// <summary>
	/// A career that nobody has signed for the inactivity horizon leaves the active
	/// market through the prospect reservoir, not through a death clock. The clock this
	/// replaces sent any prior-contract artist unsigned for
	/// <see cref="InactivityHorizonWeeks"/> to Inactive, from which there was no return
	/// path at all, and then destroyed them. It ran whether or not the industry had a
	/// slot for them: roster slots are a small and shrinking fraction of the registry,
	/// so most artists are unsigned at any moment through no fault of their own, and
	/// the clock removed them for it. They now enter Latent — the hold
	/// <see cref="ProspectMarketStatus"/> already provided for never-signed talent — and
	/// come back when <see cref="ActivateProspectsForHiringOpportunities"/> sees demand.
	/// Terminal exit is earned on a completed spell instead; see
	/// <see cref="IsTerminalExitEarned"/>.
	/// </summary>
	private void ApplyLifecycleExits(int year) {
		foreach (SimulatedArtist artist in artistRegistry.Values.Where(candidate => candidate.lifecycleStatus == ArtistLifecycleStatus.Active &&
			string.IsNullOrEmpty(candidate.labelId) && HasPriorContractForInactivityExit(candidate) &&
			candidate.prospectMarketStatus == ProspectMarketStatus.NotProspect &&
			candidate.weeksContinuouslyUnowned >= ActPatience.SearchWeeks(candidate, year)).ToArray()) {
			if (HasLiveRecordOrPendingProject(artist)) continue;
			artist.careerEvents.Add($"{year}: Entered the talent reservoir after {artist.weeksContinuouslyUnowned} unowned weeks");
			EnterProspectReservoir(artist, year, "reservoir-entry");
		}
		FlushUnsignedPoolRemovals();
	}
	internal static bool HasPriorContractForInactivityExit(SimulatedArtist artist) => artist?.contractSequence > 0;

	/// <summary>
	/// Holds an unsigned career instead of destroying it. The spell is charged on entry,
	/// which costs the artist activation seniority in <see cref="OrderLatentProspects"/>
	/// and brings a terminal exit one spell closer, so surplus talent is held at a price
	/// rather than for free.
	/// </summary>
	private void EnterProspectReservoir(SimulatedArtist artist, int year, string eventType) {
		artist.prospectMarketStatus = ProspectMarketStatus.Latent;
		artist.prospectSeekingWeeks = 0;
		artist.prospectLatentWeeks = 0;
		artist.prospectMarketSpellCount++;
		MarkUnsignedPoolRemoval(artist);
		if (ShouldApplyTerminalExit(artist, year)) ApplyTerminalExit(artist, year);
		else EmitPopulationEvent(eventType, artist);
	}

	private bool ShouldApplyTerminalExit(SimulatedArtist artist, int year) =>
		HasPriorContractForInactivityExit(artist) && IsTerminalExitEarned(artist, year) && !HasLiveRecordOrPendingProject(artist) &&
		(!BandLifeService.ActDecidesGroupEnd(artist) || IsTerminalBackstopReached(artist, year));

	/// <summary>--act-decides (Band Breakup Expansion §1.5): a group whose lineup band life runs ends when its members call
	/// it a day, not on this clock. The clock stays only as the backstop, so nothing lingers forever: the lead past the
	/// terminal age, or twice the reservoir spells that used to end it.</summary>
	private static bool IsTerminalBackstopReached(SimulatedArtist artist, int year) {
		if (artist.prospectMarketSpellCount >= 2 * TerminalProspectSpellCount) return true;
		Musician lead = artist.GetLeadSinger() ?? artist.members.FirstOrDefault(member => member.isActive);
		return lead != null && lead.GetAge(year) >= MinimumTerminalExitAge;
	}

	private void ApplyTerminalExit(SimulatedArtist artist, int year, string reason = "Lifecycle inactivity", string how = "after prolonged inactivity") {
		bool group = IsGroupAct(artist);
		// Band-member simulation: measured as a quiet dissolution in every scope; where lineups apply, the
		// people with careers to continue go to the pool instead of evaporating with the act (§2.12).
		BandLifeService.OnLifecycleTerminalExit(artist, year);
		artist.lifecycleStatus = group ? ArtistLifecycleStatus.Disbanded : ArtistLifecycleStatus.Retired;
		artist.careerState = group ? CareerState.Disbanded : CareerState.Retired;
		artist.prospectMarketStatus = ProspectMarketStatus.NotProspect;
		artist.prospectSeekingWeeks = 0;
		artist.prospectLatentWeeks = 0;
		artist.isActive = false;
		artist.disbandReason = reason;
		foreach (Musician member in artist.members.Where(member => member.isActive)) { member.isActive = false; member.reasonLeft = artist.lifecycleStatus.ToString(); }
		artist.careerEvents.Add($"{year}: {artist.lifecycleStatus}: {how}");
		MarkUnsignedPoolRemoval(artist);
		EmitPopulationEvent(group ? "disbandment" : "retirement", artist);
	}

	/// <summary>
	/// Two things end a career: age, and a market that keeps looking and passing.
	/// Repeated rejection is measured in completed search spells rather than elapsed
	/// weeks, because a spell only runs while the artist is Seeking and an artist is
	/// only Seeking because activation found demand for them — so it separates a market
	/// that considered them from a market that had no room. Groups and solo acts are
	/// tested identically. The old rule disbanded a group of any age unconditionally
	/// while sparing a young solo, which is why disbandments ran four times retirements;
	/// a 22-year-old band two and a half years without a deal is not more permanently
	/// finished than a 22-year-old solo act.
	/// </summary>
	internal static bool IsTerminalExitEarned(SimulatedArtist artist, int year) {
		if (artist == null) return false;
		if (artist.prospectMarketSpellCount >= TerminalProspectSpellCount) return true;
		Musician lead = artist.GetLeadSinger() ?? artist.members.FirstOrDefault(member => member.isActive);
		return lead != null && lead.GetAge(year) >= MinimumTerminalExitAge;
	}

	internal static bool IsGroupAct(SimulatedArtist artist) =>
		artist?.type is ArtistType.Band or ArtistType.Duo or ArtistType.Trio or ArtistType.VocalGroup;

	// Snapshot of artist ids holding at least one record whose chart run is not yet complete. Rebuilt
	// once per lifecycle tick in AdvancePopulationLifecycle; consulted O(1) instead of scanning records.
	private readonly HashSet<string> liveRecordArtistIds = new();
	private void RebuildLiveRecordArtistIndex() {
		liveRecordArtistIds.Clear();
		var records = ChartManager.Instance?.GetAllRecords();
		if (records == null) return;
		foreach (RecordRuntimeData record in records)
			if (record?.baseRecord != null && !record.artistChartRunCompleted)
				liveRecordArtistIds.Add(record.baseRecord.artistId);
	}
	private bool HasLiveRecordOrPendingProject(SimulatedArtist artist) =>
		IsExitDeferred(
			liveRecordArtistIds.Contains(artist.artistId),
			CompetitorManager.Instance?.HasPendingProjectForArtist(artist.artistId) == true);
	internal static bool IsExitDeferredForProbe(bool hasLiveChartCallback, bool hasPendingAlbumProject) => IsExitDeferred(hasLiveChartCallback, hasPendingAlbumProject);
	private static bool IsExitDeferred(bool hasLiveChartCallback, bool hasPendingAlbumProject) => hasLiveChartCallback || hasPendingAlbumProject;
	
	public SimulatedArtist GetArtist(string artistId) => artistRegistry.TryGetValue(artistId, out var artist) ? artist : null;

	/// <summary>
	/// Save/load: puts a persisted artist back into the registry so <see cref="GetArtist"/> and the record
	/// links resolve. Used for the player's roster on a relaunch (or for a runtime-signed act that this
	/// freshly generated world never produced). The act is signed to the player, so it's dropped from the
	/// unsigned pool and never re-enters the AI talent market.
	/// </summary>
	/// <summary>A founding member joined when the act formed. Opening-world acts are dated up to five years before the
	/// start, but their founders were stamped with the start year, so a "formed 1956" act listed founders who joined in
	/// 1960. Also repairs saves made before the fix. Draws nothing.</summary>
	internal static void AlignFoundersWithFormation(SimulatedArtist artist) {
		if (artist?.members == null || artist.formedYear <= 0) return;
		foreach (Musician m in artist.members)
			if (m != null && m.isFoundingMember && m.joinedYear > artist.formedYear) m.joinedYear = artist.formedYear;
	}

	public void RestoreArtist(SimulatedArtist artist) {
		if (artist == null || string.IsNullOrEmpty(artist.artistId)) return;
		AlignFoundersWithFormation(artist);
		artistRegistry[artist.artistId] = artist;
		foreach (Musician member in artist.members ?? new List<Musician>())
			if (member != null && !string.IsNullOrEmpty(member.personId)) musicianRegistry[member.personId] = member;
		MemberAxesService.EnsureAxes(artist, TimeManager.Instance?.CurrentDate.year ?? artist.formedYear);
		MemberRoleService.Ensure(artist, TimeManager.Instance?.CurrentDate.year ?? artist.formedYear);
		unsignedArtists.RemoveAll(candidate => candidate.artistId == artist.artistId);
		LocalSceneIdentityService.EnsureArtist(artist);
	}

	/// <summary>Indexes a person who entered the world outside generation -- a keyed replacement hire.</summary>
	public void RegisterMusician(Musician musician) {
		if (musician != null && !string.IsNullOrEmpty(musician.personId)) musicianRegistry[musician.personId] = musician;
	}

	/// <summary>Drops a generated person who never entered the world (a recombination swapped them out).</summary>
	public void UnregisterMusician(string personId) {
		if (!string.IsNullOrEmpty(personId)) musicianRegistry.Remove(personId);
	}

	/// <summary>
	/// A member's solo career (SimTools/BandMemberSimulationDirective.md §4.7): a new act built around the
	/// person, inheriting their recognition, credits and partner. It enters the labor market as a seeking
	/// prospect. The formation servo is charged for it (<see cref="BandLifeService.ConsumeFormationDebt"/>), so
	/// it changes who forms, not how many. Draws nothing: ids are counters, everything else is inherited.
	/// </summary>
	public SimulatedArtist CreateSoloSpinOut(Musician person, SimulatedArtist from, int year) {
		if (person == null || from == null) return null;
		artistIdCounter++;
		var solo = new SimulatedArtist {
			artistId = $"artist_{artistIdCounter:D5}",
			stageName = person.FullName,
			type = person.isMale ? ArtistType.SoloMale : ArtistType.SoloFemale,
			primaryGenre = from.primaryGenre,
			secondaryGenre = from.secondaryGenre,
			formationPrimaryGenre = from.primaryGenre,
			formationSecondaryGenre = from.secondaryGenre,
			homeRegion = from.homeRegion,
			formedYear = year,
			careerState = CareerState.Unsigned,
			cohort = ArtistCohort.RuntimeFormation,
			prospectMarketStatus = ProspectMarketStatus.Seeking,
			lifecycleStatus = ArtistLifecycleStatus.Active,
			publicRecognition = person.personalRecognition,
			// --fame-claims: the solo act starts at zero and its escrow lands the parent's quality, weighted (§3.3 C).
			reputation = FameClaims.Transfer ? 0f : from.reputation * 0.5f,
			momentum = FameClaims.Transfer ? 0f : from.momentum * 0.5f,
		};
		LocalSceneIdentityService.EnsureArtist(solo, generated: true, formationPlaceId: person.geography?.basePlaceId ?? from.geography?.basePlaceId);
		BandLifeService.JoinAct(person, solo, MusicianRole.LeadVocals, lead: true, writer: person.isPrimaryWriter, year);
		person.isFoundingMember = true;
		person.isBandLeader = true;
		solo.RecalculateStats();
		solo.careerEvents.Add($"{year}: {person.FullName} went solo from {from.stageName}");
		ArtistEvolutionService.Initialize(solo, year);
		artistRegistry[solo.artistId] = solo;
		AddUnsignedArtist(solo);
		EmitPopulationEvent("solo-spinout", solo);
		return solo;
	}

	/// <summary>
	/// Ends an act through the band-member simulation (a split, the voice dying, the last member leaving).
	/// Same terminal state as a lifecycle exit; the next lifecycle sweep takes it off its label's roster. Any
	/// pending album still releases -- that is the posthumous-release path.
	/// </summary>
	public void EndActForBandLife(SimulatedArtist artist, int year, string why, bool group) {
		artist.lifecycleStatus = group ? ArtistLifecycleStatus.Disbanded : ArtistLifecycleStatus.Retired;
		artist.careerState = group ? CareerState.Disbanded : CareerState.Retired;
		artist.prospectMarketStatus = ProspectMarketStatus.NotProspect;
		artist.prospectSeekingWeeks = 0;
		artist.prospectLatentWeeks = 0;
		artist.isActive = false;
		artist.disbandReason = why;
		foreach (Musician member in artist.members.Where(member => member.isActive)) { member.isActive = false; member.reasonLeft = why; }
		artist.careerEvents.Add($"{year}: {(group ? "Split" : "Ended")} -- {why}");
		MarkUnsignedPoolRemoval(artist);
		EmitPopulationEvent(group ? "disbandment" : "retirement", artist);
	}

	/// <summary>Mints a fresh person id from the same counter generation uses, so ids stay unique world-wide.
	/// A counter, not a draw: it advances no random stream.</summary>
	public string NextMusicianId() {
		musicianIdCounter++;
		return $"mus_{musicianIdCounter:D6}";
	}

	// ========================================================================
	// FULL-WORLD SAVE -- the AI artist/musician population (player acts excluded; the player layer owns them).
	// ========================================================================

	/// <summary>Snapshots the AI population into the world save. Whole SimulatedArtist objects (each carrying
	/// its Musician members inline), plus the id counters, formation trackers, and the population RNG state.</summary>
	public void CaptureWorld(WorldSaveData w) {
		w.Artists = artistRegistry.Values.Where(a => a != null && !a.isPlayerOwned).ToList();
		w.UnsignedArtistIds = unsignedArtists.Where(a => a != null && !a.isPlayerOwned && !string.IsNullOrEmpty(a.artistId))
			.Select(a => a.artistId).ToList();
		w.ArtistIdCounter = artistIdCounter;
		w.MusicianIdCounter = musicianIdCounter;
		w.FallbackNameCounter = fallbackNameCounter;
		w.FormationYear = formationYear;
		w.FormedThisWeek = formedThisWeek;
		w.FormedYtd = formedYtd;
		w.FormationYearPeakTarget = formationYearPeakTarget;
		w.RecentRuntimeFormationCounts = recentRuntimeFormationCounts.ToDictionary(kv => (int)kv.Key, kv => kv.Value);
		if (populationRng != null) {
			w.HasPopulationRng = true;
			w.PopulationRngSeed = populationRng.Seed;
			w.PopulationRngState = populationRng.State;
		}
	}

	/// <summary>Rebuilds the AI population in place from the world save: the artist registry (and the musician
	/// index rebuilt from each artist's members), the unsigned pool by id, the counters/formation trackers,
	/// and the population RNG. Player acts are re-added afterward by the player layer's own restore.</summary>
	public void RehydrateWorld(WorldSaveData w) {
		artistRegistry.Clear();
		musicianRegistry.Clear();
		unsignedArtists.Clear();
		unsignedArtistSet.Clear();

		foreach (SimulatedArtist artist in w.Artists ?? new List<SimulatedArtist>()) {
			if (artist == null || string.IsNullOrEmpty(artist.artistId)) continue;
			AlignFoundersWithFormation(artist);
			artistRegistry[artist.artistId] = artist;
			foreach (Musician member in artist.members ?? new List<Musician>())
				if (member != null && !string.IsNullOrEmpty(member.personId)) musicianRegistry[member.personId] = member;
			// A v3 save predates member axes: generate them now from the stored technicalSkill (keyed, so the
			// same person gets the same axes they would have been born with).
			MemberAxesService.EnsureAxes(artist, TimeManager.Instance?.CurrentDate.year ?? artist.formedYear);
			MemberRoleService.Ensure(artist, TimeManager.Instance?.CurrentDate.year ?? artist.formedYear);
		}
		foreach (string id in w.UnsignedArtistIds ?? new List<string>())
			if (id != null && artistRegistry.TryGetValue(id, out SimulatedArtist artist)) AddUnsignedArtist(artist);
		// The namer's uniqueness memory is not saved; acts formed after a load must not repeat a name
		// already in the world.
		NameGenerator.Instance?.ReserveActNames(artistRegistry.Values.Select(a => a.stageName));

		artistIdCounter = w.ArtistIdCounter;
		musicianIdCounter = w.MusicianIdCounter;
		fallbackNameCounter = w.FallbackNameCounter;
		formationYear = w.FormationYear;
		formedThisWeek = w.FormedThisWeek;
		formedYtd = w.FormedYtd;
		formationYearPeakTarget = w.FormationYearPeakTarget;
		recentRuntimeFormationCounts.Clear();
		foreach (var kv in w.RecentRuntimeFormationCounts ?? new Dictionary<int, int>())
			recentRuntimeFormationCounts[(Genre)kv.Key] = kv.Value;

		if (w.HasPopulationRng) {
			populationRng = new PcgRandom { Seed = w.PopulationRngSeed };
			populationRng.State = w.PopulationRngState;
		}
	}

	/// <summary>
	/// Drops a still-unsigned artist from the registry. Used by player A&R to clean up the prospects it
	/// generated for a scouting slate that the player did not sign, so surfacing fresh local talent each
	/// trip does not silently grow the population. Refuses if the act was signed (has a label) so a
	/// signed prospect can never be pulled out from under the roster.
	/// </summary>
	/// <summary>Adopts an existing discovery into the authoritative pool without a birth, reroll, or activation.</summary>
	public bool AdoptScoutingDiscovery(string artistId) {
		if (!LocalScenes.Persisting || string.IsNullOrEmpty(artistId) || !artistRegistry.TryGetValue(artistId, out var artist)) return false;
		LocalSceneIdentityService.EnsureArtist(artist);
		if (IsEligibleUnsignedCandidate(artist) && IsProspectSearchEligible(artist) && artist.lifecycleStatus == ArtistLifecycleStatus.Active &&
			!unsignedArtistSet.Contains(artist)) AddUnsignedArtist(artist);
		return true;
	}
	public bool RemoveUnsignedArtist(string artistId) {
		if (string.IsNullOrEmpty(artistId) || !artistRegistry.TryGetValue(artistId, out var artist)) return false;
		if (!string.IsNullOrEmpty(artist.labelId) || artist.sceneParticipations?.Count > 0) return false;
		artistRegistry.Remove(artistId);
		LocalSceneIdentityService.ForgetArtist(artistId);
		LocalScenePersistenceService.ForgetArtist(artistId);
		return true;
	}

	public ArtistPublicProfile GetPublicProfile(string artistId) {
		var artist = GetArtist(artistId);
		if (artist == null) return null;
		var records = ChartManager.Instance?.GetAllRecords()
			.Where(r => r?.baseRecord?.artistId == artistId).ToList() ?? new List<RecordRuntimeData>();
		var profile = new ArtistPublicProfile {
			artistId = artist.artistId, name = artist.stageName, artistType = artist.type,
			isBand = artist.type is ArtistType.Band or ArtistType.Duo or ArtistType.Trio or ArtistType.VocalGroup,
			homeRegion = artist.homeRegion, primaryGenre = artist.primaryGenre, secondaryGenre = artist.secondaryGenre,
		homeCity = ScenePlaceRegistry.Get(artist.geography?.originPlaceId)?.Name,
		baseCity = ScenePlaceRegistry.Get(artist.geography?.basePlaceId)?.Name,
		formationPlaceId = artist.geography?.originPlaceId, basePlaceId = artist.geography?.basePlaceId,
		originEvidence = artist.geography?.originEvidence ?? PlaceEvidence.Unknown,
		baseEvidence = artist.geography?.baseEvidence ?? PlaceEvidence.Unknown,
			formedYear = artist.formedYear, careerState = ArtistStature.DisplayCareer(artist, TimeManager.Instance?.CurrentDate ?? GameDate.StartDate),
			contractContext = ArtistStature.ContractContext(artist), labelId = artist.labelId,
			labelName = ChartManager.Instance?.GetLabelName(artist.labelId) ?? "Independent",
			totalCharted = artist.charted, top40Hits = artist.top40Hits, top10Hits = artist.top10Hits,
			numberOneHits = artist.numberOnes, totalRecordsReleased = artist.totalReleases,
			highestPosition = records.Where(r => r.peakPosition > 0).Select(r => r.peakPosition).DefaultIfEmpty(0).Min(),
			totalWeeksOnChart = records.Sum(r => r.weeksOnChart)
		};
		profile.personnel = artist.members.Select(m => new ArtistPersonnelProfile {
			name = m.FullName, role = m.primaryRole, joinedYear = m.joinedYear,
			isFoundingMember = m.isFoundingMember, isActive = m.isActive, reasonLeft = m.reasonLeft
		}).ToList();
		// Past stints (band-member simulation): the people moved on, the act remembers them.
		if (artist.alumni != null)
			profile.personnel.AddRange(artist.alumni.Select(r => new ArtistPersonnelProfile {
				name = r.name, role = r.role, joinedYear = r.joinedYear, isFoundingMember = false, isActive = false,
				reasonLeft = $"{r.reason} ({r.leftYear})"
			}));
		if (artist.numberOnes > 0) profile.reputationTags.Add(ReputationTag.HitMachine);
		if (artist.careerState >= CareerState.Established) profile.reputationTags.Add(ReputationTag.Established);
		if (artist.momentum > 0.5f) profile.reputationTags.Add(ReputationTag.RisingStar);
		return profile;
	}
	public Musician GetMusician(string musicianId) => musicianRegistry.TryGetValue(musicianId, out var musician) ? musician : null;
	// Launch allocation precedes prospect-search bootstrap. Preserve its existing unsigned/lifecycle
	// eligibility without exposing latent reserves to live recruitment.
	internal List<SimulatedArtist> GetLaunchRosterCandidates() => unsignedArtists
		.Where(a => a.cohort == ArtistCohort.InitialLegacy && IsEligibleUnsignedCandidate(a)).ToList();
	public List<SimulatedArtist> GetUnsignedArtists() => unsignedArtists.Where(artist => IsEligibleUnsignedCandidate(artist) && IsProspectSearchEligible(artist)).ToList();

	/// <summary>
	/// The genre and quality shape of what a scout in <paramref name="regionName"/> is actually
	/// offered, so the player desk's slate composition can be diagnosed from data rather than
	/// reasoned about. Read-only.
	/// <para>
	/// Exists because three plausible explanations for a slate that comes back as easy listening
	/// and classical every week were each measured and each turned out to be false: a drained
	/// prospect pool (the seeking pool is 7,734 in 1967 and led by Country and Soul), a
	/// vocal-group quality advantage (vocal groups roll the same genre table as everyone else
	/// under Genre Market V2), and a band-size effect on the max-based talent terms (the genres
	/// reported are all on the default four-piece lineup). What is left is regional, and this is
	/// how to look.
	/// </para>
	/// </summary>
	public IEnumerable<(Genre Genre, int Local, float MeanQuality, float TopQuality)> DescribeScoutingPool(
		string regionName) => GetUnsignedArtists()
			.Where(artist => ScoutingRegionKey(artist.homeRegion) == ScoutingRegionKey(regionName))
			.GroupBy(artist => artist.primaryGenre)
			.Select(group => (group.Key, group.Count(),
				group.Average(artist => artist.CalculateBaseQuality()),
				group.Max(artist => artist.CalculateBaseQuality())))
			.OrderByDescending(row => row.Item2);

	internal static string ScoutingRegionKey(string value) =>
		new((value ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

	public bool IsEligibleForPopulationSigning(SimulatedArtist artist, int currentWeek) =>
		IsEligibleUnsignedCandidate(artist) && IsProspectSearchEligible(artist) && artist.lifecycleStatus == ArtistLifecycleStatus.Active &&
		!IsPopulationCooldownBlocked(artist, currentWeek);
	public int GetWeeksSincePerformanceDrop(SimulatedArtist artist, int currentWeek) => artist?.lastPerformanceDropWeek >= 0 ? currentWeek - artist.lastPerformanceDropWeek : -1;
	internal static bool IsPopulationCooldownBlockedForProbe(SimulatedArtist artist, int currentWeek) => IsPopulationCooldownBlocked(artist, currentWeek);
	internal static bool IsEligibleForPopulationSigningForProbe(SimulatedArtist artist, int currentWeek) =>
		IsEligibleUnsignedCandidate(artist) && IsProspectSearchEligible(artist) && artist.lifecycleStatus == ArtistLifecycleStatus.Active && !IsPopulationCooldownBlocked(artist, currentWeek);
	internal static ArtistLifecycleStatus ClassifyTerminalLifecycleForProbe(SimulatedArtist artist, int year) =>
		!IsTerminalExitEarned(artist, year) ? ArtistLifecycleStatus.Inactive :
		IsGroupAct(artist) ? ArtistLifecycleStatus.Disbanded : ArtistLifecycleStatus.Retired;
	internal static int GetPerformanceDropCooldownWeeks(SimulatedArtist artist) =>
		artist?.usesRepeatPerformanceRecovery == true ? RepeatPerformanceDropCooldownWeeks : PerformanceDropCooldownWeeks;
	private static bool IsPopulationCooldownBlocked(SimulatedArtist artist, int currentWeek) => artist?.careerState == CareerState.Dropped &&
		artist.lastDropReason == ArtistDropReason.Performance && artist.lastPerformanceDropWeek >= 0 &&
		currentWeek - artist.lastPerformanceDropWeek < GetPerformanceDropCooldownWeeks(artist);

	internal static SimulatedArtist GenerateRuntimeArtistForProbe(int year, ulong seed) {
		var manager = new ArtistManager {
			populationRng = new PcgRandom { Seed = seed ^ 0x617274697374706fUL },
			generatingRuntimePopulation = true
		};
		try {
			return manager.GenerateRuntimeArtistForProbeCore(year);
		} finally { manager.generatingRuntimePopulation = false; }
	}
	internal static IReadOnlyList<SimulatedArtist> GenerateRuntimeArtistsForProbe(int year, ulong seed, int count) {
		var manager = new ArtistManager {
			populationRng = new PcgRandom { Seed = seed ^ 0x617274697374706fUL },
			generatingRuntimePopulation = true
		};
		try {
			var artists = new List<SimulatedArtist>();
			for (int i = 0; i < count; i++) artists.Add(manager.GenerateRuntimeArtistForProbeCore(year));
			return artists;
		} finally { manager.generatingRuntimePopulation = false; }
	}
	internal static Genre ChooseRuntimeSecondaryGenreForProbe(Genre primary, int year, ulong seed) {
		var manager = new ArtistManager { populationRng = new PcgRandom { Seed = seed }, generatingRuntimePopulation = true };
		try { return manager.ChooseRuntimeSecondaryGenre(primary, year); }
		finally { manager.generatingRuntimePopulation = false; }
	}
	internal static Genre GetEnabledRelatedGenreForProbe(Genre primary, ulong seed) {
		var manager = new ArtistManager { populationRng = new PcgRandom { Seed = seed }, generatingRuntimePopulation = true };
		try { return manager.GetRelatedGenre(primary); }
		finally { manager.generatingRuntimePopulation = false; }
	}
	private SimulatedArtist GenerateRuntimeArtistForProbeCore(int year) {
		Genre primary = ChooseRuntimeFormationGenre(year);
		Genre secondary = ChooseRuntimeSecondaryGenre(primary, year);
		SimulatedArtist artist = GenerateArtist(ChooseRuntimeArtistType(year, primary), primary, year, null);
		artist.secondaryGenre = secondary;
		artist.formationSecondaryGenre = secondary;
		recentRuntimeFormationCounts[primary] = recentRuntimeFormationCounts.GetValueOrDefault(primary) + 1;
		return artist;
	}
	
	public List<SimulatedArtist> GetUnsignedByGenre(Genre genre) {
		return unsignedArtists.Where(a => IsEligibleUnsignedCandidate(a) &&
			(a.primaryGenre == genre || a.secondaryGenre == genre)).ToList();
	}
	
	public List<SimulatedArtist> GetTopUnsignedTalent(int count, Genre? preferredGenre = null) {
		var pool = preferredGenre.HasValue ? GetUnsignedByGenre(preferredGenre.Value) : GetUnsignedArtists();
		return pool.OrderByDescending(a => a.CalculateBaseQuality()).Take(count).ToList();
	}

	public int GetEnabledFreeAgentPoolSize() => unsignedArtists.Count(IsEligibleUnsignedCandidate);
	public int GetEnabledPoolOwnershipConflicts() => unsignedArtists.Count(artist => artist != null && !string.IsNullOrEmpty(artist.labelId));
	public int GetEnabledDuplicatePoolEntries() {
		var seen = new HashSet<SimulatedArtist>();
		return unsignedArtists.Count(artist => artist != null && !seen.Add(artist));
	}

	/// <summary>
	/// Defers a pool removal to the next flush. Every caller marks an artist that has just
	/// become ineligible -- inactive, retired, disbanded, or moved to Latent -- so the
	/// integrity sweep in <see cref="ReconcileEnabledUnsignedPool"/> would drop it anyway.
	/// The flush is therefore an optimization on top of an existing guarantee, not a new
	/// correctness obligation: a missed flush costs a pool entry that the next sweep
	/// removes, never a stale entry that survives.
	/// </summary>
	private int CountSeekingMissingFromUnsignedPool(IReadOnlyCollection<SimulatedArtist> seeking) {
		if (seeking.Count == 0) return 0;
		return seeking.Count(artist => !unsignedArtistSet.Contains(artist));
	}

	private void MarkUnsignedPoolRemoval(SimulatedArtist artist) {
		if (artist != null) pendingUnsignedRemovals.Add(artist);
	}
	private void MarkUnsignedPoolRemovals(IEnumerable<SimulatedArtist> artists) {
		foreach (SimulatedArtist artist in artists) MarkUnsignedPoolRemoval(artist);
	}
	private void FlushUnsignedPoolRemovals() {
		if (pendingUnsignedRemovals.Count == 0) return;
		bool anyPresent = false;
		foreach (SimulatedArtist artist in pendingUnsignedRemovals) {
			if (unsignedArtistSet.Contains(artist)) { anyPresent = true; break; }
		}
		if (anyPresent) {
			unsignedArtists.RemoveAll(pendingUnsignedRemovals.Contains);
			foreach (SimulatedArtist artist in pendingUnsignedRemovals) unsignedArtistSet.Remove(artist);
		}
		pendingUnsignedRemovals.Clear();
	}

	/// <summary>Live-path integrity sweep: a pool entry is unique and unowned.</summary>
	public void ReconcileEnabledUnsignedPool() {
		FlushUnsignedPoolRemovals();
		unsignedArtistSet.Clear();
		unsignedArtists.RemoveAll(artist => !IsEligibleUnsignedCandidate(artist) || !IsProspectSearchEligible(artist) || !unsignedArtistSet.Add(artist));
	}
	
	public SigningTransition SignArtist(SimulatedArtist artist, string labelId, int year) {
		int chartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		SigningTransition transition = ReconcileSignedArtist(artist, unsignedArtists, labelId, year, chartWeek, unsignedArtistSet);
		if (LabelReleaseProgramme.DevelopmentEnabled && !transition.IsReSigning && chartWeek > 0)
			CompetitorManager.Instance?.AssignDevelopment(artist, chartWeek);
		EmitPopulationEvent(transition.IsReSigning ? "re-signing" : "signing", artist);
		return transition;
	}

	internal static SigningTransition ReconcileSignedArtistForProbe(SimulatedArtist artist, List<SimulatedArtist> unsignedPool,
		string labelId, int year) => ReconcileSignedArtist(artist, unsignedPool, labelId, year, 0);

	internal static bool IsEligibleUnsignedCandidateForProbe(SimulatedArtist artist) => IsEligibleUnsignedCandidate(artist);

	private static bool IsEligibleUnsignedCandidate(SimulatedArtist artist) => artist != null &&
		(artist.careerState == CareerState.Unsigned || artist.careerState == CareerState.Dropped) &&
		artist.isActive && string.IsNullOrEmpty(artist.labelId);
	// Latent is a hold, not a shelf entry: a reserved artist is not on offer until
	// activation returns them to Seeking. The check is explicit because experienced
	// free agents now reach Latent, and they would otherwise qualify on contract
	// history alone and leave the reservoir searchable.
	internal static bool IsProspectSearchEligibleForProbe(SimulatedArtist artist) => IsProspectSearchEligible(artist);
	private static bool IsProspectSearchEligible(SimulatedArtist artist) => !ArtistPopulationLifecycle.Enabled ||
		(artist?.prospectMarketStatus != ProspectMarketStatus.Latent &&
			(artist?.careerState == CareerState.Dropped || artist?.contractSequence > 0 || artist?.prospectMarketStatus == ProspectMarketStatus.Seeking));

	private static SigningTransition ReconcileSignedArtist(SimulatedArtist artist, List<SimulatedArtist> unsignedPool,
		string labelId, int year, int currentWeek, HashSet<SimulatedArtist> unsignedSet = null) {
		if (artist == null || unsignedPool == null) return default;
		// AILabel applies commercial terms before this atomic ownership seam and
		// may already have changed Unsigned to NewSigning. Pool membership is the
		// authoritative indication that this is a new free-agent contract cycle.
		int priorContractSequence = artist.contractSequence;
		CareerState priorCareerState = artist.careerState;
		ArtistDropReason priorDropReason = artist.lastDropReason;
		ProspectMarketStatus priorProspectMarketStatus = artist.prospectMarketStatus;
		bool droppedFreeAgent = priorCareerState == CareerState.Dropped;
		bool inPool = unsignedSet != null ? unsignedSet.Contains(artist) : unsignedPool.Contains(artist);
		bool freeAgentSigning = inPool || droppedFreeAgent;
		bool isReSigning = priorContractSequence > 0 || droppedFreeAgent;
		bool firstContractProspect = priorContractSequence == 0 && priorProspectMarketStatus == ProspectMarketStatus.Seeking;
		artist.prospectMarketStatusBeforeContract = artist.prospectMarketStatus;
		artist.labelId = labelId;
		artist.signedYear = year;
		artist.weeksContinuouslyUnowned = 0;
		if (ArtistPopulationLifecycle.Enabled && freeAgentSigning) {
			artist.contractSequence++;
			artist.contractStartWeek = currentWeek;
			artist.contractTop40Hits = 0;
			artist.contractConsecutiveFlops = 0;
			artist.contractCompletedChartRuns = 0;
			artist.contractChartedRecords = 0;
			artist.contractRegionalBreakouts = 0;
			artist.contractReleases = 0;
			RenewalEarnedOption.StartDeal(artist, currentWeek);
		}
		// A dropped artist with no completed prior contract is a legacy/repair
		// boundary case: it remains a repeat signing for telemetry, but only an
		// actual prior contract enters the experienced-comeback evidence policy.
		artist.contractUsesExperiencedComebackPolicy = ArtistPopulationLifecycle.Enabled && freeAgentSigning && priorContractSequence > 0;
		artist.careerState = artist.contractUsesExperiencedComebackPolicy
			? GetExperiencedComebackCareerState(artist.careerStateBeforeDrop)
			: CareerState.NewSigning;
		artist.contractEntryCareerState = artist.careerState;
		if (artist.contractSequence > 0) {
			artist.prospectMarketStatus = ProspectMarketStatus.NotProspect;
			artist.prospectSeekingWeeks = 0;
		}
		if (inPool) unsignedPool.RemoveAll(candidate => candidate == artist);
		unsignedSet?.Remove(artist);
		artist.careerEvents.Add($"{year}: Signed to {labelId}");
		return new SigningTransition(priorContractSequence, priorCareerState, priorDropReason, priorProspectMarketStatus,
			droppedFreeAgent, firstContractProspect, freeAgentSigning, isReSigning);
	}

	internal static CareerState GetExperiencedComebackCareerState(CareerState stateBeforeDrop) => stateBeforeDrop switch {
		CareerState.NewSigning or CareerState.Rising or CareerState.Established or CareerState.Star or CareerState.Superstar or CareerState.Declining => stateBeforeDrop,
		_ => CareerState.Declining
	};
	
	/// <summary>Legacy drop behavior retained for the disabled replay boundary.</summary>
	public void DropArtist(SimulatedArtist artist, int year) {
		if (artist == null) return;
		artist.labelId = null;
		artist.careerState = CareerState.Dropped;
		AddUnsignedArtist(artist);
		artist.careerEvents.Add($"{year}: Dropped from label");
	}

	/// <summary>
	/// Performs the free-agent half of a roster departure.  When an owning label
	/// is supplied, its roster membership is removed in the same operation.
	/// Repeated reconciliation normalizes the pool without creating a second
	/// event or a duplicate free-agent entry.
	/// </summary>
	public bool DropArtist(SimulatedArtist artist, int year, AILabel owner, ArtistDropReason reason) {
		bool changed = ReconcileDroppedArtist(artist, owner, unsignedArtists, year, reason, unsignedArtistSet);
		if (changed) EmitPopulationEvent(artist.lastDropReason == ArtistDropReason.PerformanceExhaustion
			? "performance-exhaustion" : reason == ArtistDropReason.Performance ? "performance-departure" : "drop", artist);
		return changed;
	}

	internal static bool ReconcileDroppedArtistForProbe(SimulatedArtist artist, AILabel owner,
		List<SimulatedArtist> unsignedPool, int year, string reason = "dropped") =>
		ReconcileDroppedArtist(artist, owner, unsignedPool, year, ArtistDropReason.Voluntary);
	internal static bool ReconcileDroppedArtistForProbe(SimulatedArtist artist, AILabel owner,
		List<SimulatedArtist> unsignedPool, int year, ArtistDropReason reason) =>
		ReconcileDroppedArtist(artist, owner, unsignedPool, year, reason);

	private static bool ReconcileDroppedArtist(SimulatedArtist artist, AILabel owner,
		List<SimulatedArtist> unsignedPool, int year, ArtistDropReason reason, HashSet<SimulatedArtist> unsignedSet = null) {
		if (artist == null || unsignedPool == null) return false;
		int rosterEntries = owner?.roster?.Count(candidate => candidate == artist) ?? 0;
		bool ownershipTransition = artist.careerState != CareerState.Dropped || !string.IsNullOrEmpty(artist.labelId) || rosterEntries > 0;
		owner?.roster?.RemoveAll(candidate => candidate == artist);
		if (ArtistPopulationLifecycle.Enabled && reason == ArtistDropReason.Performance && artist.careerState != CareerState.Dropped) {
			artist.lastPerformanceEvaluationMode = artist.GetPerformanceEvaluationMode();
			artist.lastRequiredPerformanceCompletedRuns = artist.RequiredPerformanceCompletedRuns;
			artist.lastRequiredPerformanceConsecutiveFlops = artist.RequiredPerformanceConsecutiveFlops;
			artist.lastContractProbationPending = artist.IsContractPerformanceProbationPending();
		}
		if (artist.careerState != CareerState.Dropped) artist.careerStateBeforeDrop = artist.careerState;
		artist.labelId = null;
		artist.careerState = CareerState.Dropped;
		artist.isActive = true;
		artist.lifecycleStatus = ArtistLifecycleStatus.Active;
		artist.lastDropReason = reason;
		if (ArtistPopulationLifecycle.Enabled && reason == ArtistDropReason.Performance) {
			artist.lastPerformanceDropWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
			if (ownershipTransition) {
				artist.performanceDropCount++;
				artist.usesRepeatPerformanceRecovery = artist.performanceDropCount > 1;
			}
		}
		bool inPool = unsignedSet != null ? unsignedSet.Contains(artist) : true;
		if (inPool) unsignedPool.RemoveAll(candidate => candidate == artist);
		unsignedSet?.Remove(artist);
		// Exhaustion used to be immediate permanent removal: CareerState.Retired and an
		// Inactive lifecycle on the spot, with no clock and no appeal. It now costs the
		// artist their place in the active market and one search spell, which puts them
		// behind every other latent act in the activation order and one spell nearer a
		// terminal exit, but the market can still come back for them.
		if (ArtistPopulationLifecycle.Enabled && reason == ArtistDropReason.Performance && artist.performanceDropCount >= 2) {
			artist.lastDropReason = ArtistDropReason.PerformanceExhaustion;
			artist.prospectMarketStatus = ProspectMarketStatus.Latent;
			artist.prospectSeekingWeeks = 0;
			artist.prospectLatentWeeks = 0;
			artist.prospectMarketSpellCount++;
			if (ownershipTransition) artist.careerEvents.Add($"{year}: PerformanceExhaustion");
			return ownershipTransition;
		}
		unsignedPool.Add(artist);
		unsignedSet?.Add(artist);
		if (ownershipTransition) {
			string labelName = owner?.labelName ?? "label";
			artist.careerEvents.Add($"{year}: Released from {labelName} ({reason})");
		}
		return ownershipTransition;
	}
	
	private void PrintPoolStats() {
		GD.Print("=== ARTIST POOL STATS ===");
		var byType = unsignedArtists.GroupBy(a => a.type);
		foreach (var group in byType) GD.Print($"{group.Key}: {group.Count()}");
		
		var byGenre = unsignedArtists.GroupBy(a => a.primaryGenre).OrderByDescending(g => g.Count());
		GD.Print("Top Genres:");
		foreach (var group in byGenre.Take(8)) GD.Print($"  {group.Key}: {group.Count()}");
		
		var avgQuality = unsignedArtists.Average(a => a.CalculateBaseQuality());
		var topTier = unsignedArtists.Count(a => a.CalculateBaseQuality() > 0.7f);
		var lowTier = unsignedArtists.Count(a => a.CalculateBaseQuality() < 0.4f);
		
		GD.Print($"Average Quality: {avgQuality:F2}");
		GD.Print($"High Talent (>0.7): {topTier} ({100f * topTier / unsignedArtists.Count:F1}%)");
		GD.Print($"Low Talent (<0.4): {lowTier} ({100f * lowTier / unsignedArtists.Count:F1}%)");
	}
	
	public void DebugPrintPoolStats() => PrintPoolStats();

	public void DebugPrintSampleArtists() {
		var samples = unsignedArtists.Take(10);
		foreach (var artist in samples) {
			GD.Print($"{artist.stageName} ({artist.type}, {artist.primaryGenre})");
			GD.Print($"  Quality: {artist.CalculateBaseQuality():F2} | Vocal: {artist.vocalPower:F2} | Writing: {artist.songwritingAbility:F2}");
			GD.Print($"  Members: {string.Join(", ", artist.members.Select(m => $"{m.FullName} ({m.primaryRole})"))}");
		}
	}
}
