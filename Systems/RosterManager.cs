using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class RosterManager : Node {
	public static RosterManager Instance { get; private set; }
	
	[ExportGroup("Configuration")]
	[Export] private float weeklyScoutChance = 0.08f;
	[Export] private float monthlyRosterReviewChance = 0.5f;
	
	[ExportGroup("Debug")]
	[Export] private bool debugMode = false;
	public int WeeklyScoutingRolls { get; private set; }
	public int WeeklySignings { get; private set; }
	private readonly Dictionary<LabelTier, RosterLifecycleFlow> weeklyLifecycleFlowByTier = new();
	private readonly HashSet<string> uniquelyResignedArtistIds = new();
	private readonly Dictionary<string, int> lastReSignWeekByArtistId = new();
	// Observational only. These dictionaries never participate in simulation decisions.
	private readonly Dictionary<string, LabelScoutingVacancyObservation> weeklyScoutingVacancyByLabelId = new(System.StringComparer.Ordinal);
	private readonly Dictionary<string, int> consecutiveVacancyWeeksByLabelId = new(System.StringComparer.Ordinal);
	private readonly Dictionary<string, int> consecutiveEmptyWeeksByLabelId = new(System.StringComparer.Ordinal);
	// Enabled-only service state. It is independent from observational telemetry.
	private readonly Dictionary<string, int> serviceDeficitAgeByLabelId = new(System.StringComparer.Ordinal);
	public event Action<DailyTalentMarketSummary> OnDailyTalentMarketCleared;
	public event Action<DailyTalentMarketAppointment> OnDailyTalentMarketAppointment;
	private const int ShortWindowRedropWeeks = 26;
	public const int ScoutingUrgencyThresholdWeeks = 12;
	public const float ScoutingUrgencyProbabilityFloor = 0.25f;
	internal const int MinimumDiscoverySlateSize = 4;
	internal const int MaximumDiscoverySlateSize = 12;
	private const int DiscoveryRefreshWindowWeeks = 4;

	public sealed class LabelScoutingVacancyObservation {
		public string LabelId { get; init; }
		public LabelTier LabelTier { get; init; }
		/// <summary>False once LabelLifecycleManager has closed the label. Aggregations
		/// over appetite or vacancies must filter on this; the row is retained only so
		/// the closure stays visible in audit history.</summary>
		public bool IsActiveLabel { get; set; }
		public int MaxRosterSize { get; init; }
		public int OperatingRosterTarget { get; init; }
		public int ScoutingRosterSize { get; init; }
		public int ScoutingUnusedRosterSlots { get; init; }
		public bool ScoutingIsEmptyRoster { get; init; }
		public float ScoutingAbility { get; init; }
		public float ScoutingRosterFullness { get; init; }
		public bool HasRecentHit { get; init; }
		public float RecentHitFactor { get; init; }
		public int DecliningArtistCount { get; init; }
		public float DecliningFactor { get; init; }
		public float EstimatedAdvance { get; init; }
		public bool CanAffordEstimatedAdvance { get; init; }
		public float ComputedScoutProbability { get; init; }
		public float? ScoutRandomRoll { get; init; }
		public bool ScoutingGatePassed { get; set; }
		public int? EligibleCandidateCount { get; set; }
		public int? DiscoveryPoolCount { get; set; }
		public float? BestCandidateScore { get; set; }
		public int? NeverSignedSlateCount { get; set; }
		public int? QualifyingNeverSignedCount { get; set; }
		public float? BestNeverSignedScore { get; set; }
		public int? ThirdPlusPerformanceComebackCount { get; set; }
		public int? OverallBestContractSequence { get; set; }
		public bool FreshPreferenceApplied { get; set; }
		public bool RepeatComebackDeferred { get; set; }
		public string FreshPreferenceFallbackReason { get; set; }
		public bool SigningAttempted { get; set; }
		public bool SigningSucceeded { get; set; }
		public string SigningKind { get; set; }
		public string FailureReason { get; set; }
		public int RosterSize { get; set; }
		public int UnusedRosterSlots { get; set; }
		public int UnusedOperatingRosterSlots { get; set; }
		public bool IsEmptyRoster { get; set; }
		public int ConsecutiveVacancyWeeks { get; set; }
		public int ConsecutiveEmptyWeeks { get; set; }
		public int ScoutingUnusedOperatingRosterSlots { get; init; }
		public int ReleaseEligibleArtistCount { get; set; }
		public int RequiredReleaseLanes { get; set; }
		public int HeadcountDeficit { get; set; }
		public int ReleaseLaneDeficit { get; set; }
		public int ServiceDeficit { get; set; }
		public int ServiceDeficitAge { get; set; }
		public string ServiceMode { get; set; }
		public bool ScoutingGateBypassed { get; set; }
		public int FreshLaneCount { get; set; }
		public int ExperiencedLaneCount { get; set; }
		public string FreshDiscoveryScope { get; set; }
		public float? BestFreshPotentialScore { get; set; }
		public float? BestExperiencedProductionScore { get; set; }
		public string SelectedLane { get; set; }
		public bool RecoveryThresholdFallbackUsed { get; set; }
		public string RecoveryFailureReason { get; set; }
	}

	public sealed class DailyTalentMarketSummary {
		public GameDate Date { get; init; }
		public int ChartWeek { get; init; }
		public int EligibleVacancies { get; set; }
		public int DueLabels { get; set; }
		public int SupplySnapshotCount { get; set; }
		public int FreshSupplySnapshotCount { get; set; }
		public int ExperiencedSupplySnapshotCount { get; set; }
		public int Nominations { get; set; }
		public int UniqueNominatedArtists { get; set; }
		public int CollisionArtists { get; set; }
		public int CollisionOffers { get; set; }
		public int AcceptedOffers { get; set; }
		public int CollisionLosers { get; set; }
		public int InvalidatedBeforeCommit { get; set; }
	}

	public sealed class DailyTalentMarketAppointment {
		public GameDate Date { get; init; }
		public GameDate ScheduledDate { get; init; }
		public AILabel Label { get; init; }
		public string Outcome { get; set; }
		public int FreshLaneCount { get; set; }
		public int ExperiencedLaneCount { get; set; }
		public SimulatedArtist SelectedArtist { get; set; }
		public string SelectedLane { get; set; }
		public int CollisionOfferCount { get; set; }
		public string WinnerLabelId { get; set; }
		public ArtistChoiceUtility Choice { get; set; }
	}

	public readonly struct ArtistChoiceUtility {
		public readonly float Total, Genre, Locality, Royalty, Advance, Reputation, Reach, RosterOpportunity, Affinity;
		public ArtistChoiceUtility(float genre, float locality, float royalty, float advance, float reputation, float reach, float rosterOpportunity, float affinity) {
			Genre = genre; Locality = locality; Royalty = royalty; Advance = advance; Reputation = reputation; Reach = reach; RosterOpportunity = rosterOpportunity; Affinity = affinity;
			Total = genre + locality + royalty + advance + reputation + reach + rosterOpportunity + affinity;
		}
	}

	public readonly struct RosterLifecycleFlow {
		public readonly int DropsToPool;
		public readonly int FirstTimeSignings;
		public readonly int ReSignings;
		public readonly int UniqueReSignings;
		public readonly int ShortWindowRedrops;
		public readonly int ScoutingGatePasses;
		public readonly int SigningAttempts;
		public readonly int CandidateRejections;
		public readonly int AffordabilityRejections;
		public readonly int PerformanceDrops;
		public readonly int OtherDepartures;
		public readonly int RecentPerformanceReSignings;
		public readonly int PrematureProbationDrops;
		public readonly int NoEligibleCandidatePasses;
		public readonly int ScoreRejections;
		public RosterLifecycleFlow(int dropsToPool, int firstTimeSignings, int reSignings, int uniqueReSignings,
			int shortWindowRedrops, int scoutingGatePasses, int signingAttempts, int candidateRejections, int affordabilityRejections,
			int performanceDrops = 0, int otherDepartures = 0, int recentPerformanceReSignings = 0,
			int prematureProbationDrops = 0, int noEligibleCandidatePasses = 0, int scoreRejections = 0) {
			DropsToPool = dropsToPool;
			FirstTimeSignings = firstTimeSignings;
			ReSignings = reSignings;
			UniqueReSignings = uniqueReSignings;
			ShortWindowRedrops = shortWindowRedrops;
			ScoutingGatePasses = scoutingGatePasses;
			SigningAttempts = signingAttempts;
			CandidateRejections = candidateRejections;
			AffordabilityRejections = affordabilityRejections;
			PerformanceDrops = performanceDrops;
			OtherDepartures = otherDepartures;
			RecentPerformanceReSignings = recentPerformanceReSignings;
			PrematureProbationDrops = prematureProbationDrops;
			NoEligibleCandidatePasses = noEligibleCandidatePasses;
			ScoreRejections = scoreRejections;
		}

		public static RosterLifecycleFlow Combine(RosterLifecycleFlow left, RosterLifecycleFlow right) => new(
			left.DropsToPool + right.DropsToPool, left.FirstTimeSignings + right.FirstTimeSignings,
			left.ReSignings + right.ReSignings, left.UniqueReSignings + right.UniqueReSignings,
			left.ShortWindowRedrops + right.ShortWindowRedrops, left.ScoutingGatePasses + right.ScoutingGatePasses,
			left.SigningAttempts + right.SigningAttempts, left.CandidateRejections + right.CandidateRejections,
			left.AffordabilityRejections + right.AffordabilityRejections, left.PerformanceDrops + right.PerformanceDrops,
			left.OtherDepartures + right.OtherDepartures, left.RecentPerformanceReSignings + right.RecentPerformanceReSignings,
			left.PrematureProbationDrops + right.PrematureProbationDrops,
			left.NoEligibleCandidatePasses + right.NoEligibleCandidatePasses, left.ScoreRejections + right.ScoreRejections);
	}
	
	public override void _EnterTree() {
		if (Instance != null && Instance != this) { QueueFree(); return; }
		Instance = this;
	}

	public override void _Ready() {
		if (TimeManager.Instance != null) {
			TimeManager.Instance.OnWeekEnded += OnWeekEnded;
			TimeManager.Instance.OnDayStarted += OnDayStarted;
			TimeManager.Instance.OnMonthChanged += OnMonthChanged;
		}
	}

	public override void _ExitTree() {
		if (TimeManager.Instance != null) {
			TimeManager.Instance.OnWeekEnded -= OnWeekEnded;
			TimeManager.Instance.OnDayStarted -= OnDayStarted;
			TimeManager.Instance.OnMonthChanged -= OnMonthChanged;
		}
	}
	
	public void InitializeAllRosters(List<AILabel> labels, int year) {
		GD.Print($"RosterManager: Initializing rosters for {labels.Count} labels...");
		if (LocalScenes.Recruitment) InitializeSceneRosters(labels, year);
		else foreach (var label in labels) {
			label.InitializeRoster();
			PopulateInitialRoster(label, year);
			if (ArtistPopulationLifecycle.Enabled) {
				label.populationOrigin = LabelPopulationOrigin.LaunchPopulation;
				label.operatingRosterTargetReason = LabelOperatingTargetReason.LaunchPopulation;
				label.operatingRosterTargetSource = LabelOperatingTargetReason.LaunchPopulation.ToString();
			}
		}
		// Opening careers supersede the quality-ranked canopy: the same Superstar/Star counts, chosen by genre
		// and given a history the counters, ages and recognition are derived from (OpeningCareerService).
		if (OpeningCareers.Enabled) OpeningCareerService.Seed(labels, year);
		else if (StarCanopy.Enabled) SeedInitialStarCanopy(labels, year);
		if (debugMode) PrintRosterStats(labels);
		GD.Print("RosterManager: Initialization complete");
	}

	/// <summary>
	/// Seeds a realistic 1960 star canopy the base roster never produces: the best acts on the big
	/// (Major/MidTier) labels are promoted to a handful of Superstars over a band of Stars, each with a
	/// coherent hit history so the runtime ladder holds them there and their releases launch big
	/// through the existing fame-gated stock. Deterministic (quality rank, stable id tiebreak, no RNG);
	/// runs only behind <see cref="StarCanopy"/>, so the roster is byte-identical when the flag is off.
	/// A per-label cap spreads the canopy instead of stacking every star on one label.
	/// </summary>
	private void SeedInitialStarCanopy(List<AILabel> labels, int year) {
		if (labels == null) return;
		var candidates = new List<(SimulatedArtist Artist, AILabel Label)>();
		foreach (AILabel label in labels) {
			if (label?.roster == null) continue;
			if (label.tier != LabelTier.Major && label.tier != LabelTier.MidTier) continue;
			foreach (SimulatedArtist artist in label.roster)
				if (artist != null) candidates.Add((artist, label));
		}
		candidates.Sort((a, b) => {
			int byQuality = b.Artist.CalculateBaseQuality().CompareTo(a.Artist.CalculateBaseQuality());
			return byQuality != 0 ? byQuality : string.CompareOrdinal(a.Artist.artistId, b.Artist.artistId);
		});

		var superstarPerLabel = new Dictionary<string, int>(StringComparer.Ordinal);
		var starPerLabel = new Dictionary<string, int>(StringComparer.Ordinal);
		var promoted = new HashSet<string>(StringComparer.Ordinal);

		int superstars = 0;
		for (int i = 0; i < candidates.Count && superstars < StarCanopy.SuperstarCount; i++) {
			(SimulatedArtist artist, AILabel label) = candidates[i];
			superstarPerLabel.TryGetValue(label.labelId, out int onLabel);
			if (onLabel >= 2) continue;   // spread: at most two superstars per label
			StampStar(artist, label, year, CareerState.Superstar, superstars);
			superstarPerLabel[label.labelId] = onLabel + 1;
			promoted.Add(artist.artistId);
			superstars++;
		}

		int stars = 0;
		for (int i = 0; i < candidates.Count && stars < StarCanopy.StarCount; i++) {
			(SimulatedArtist artist, AILabel label) = candidates[i];
			if (promoted.Contains(artist.artistId)) continue;
			starPerLabel.TryGetValue(label.labelId, out int onLabel);
			if (onLabel >= 3) continue;   // spread: at most three seeded stars per label
			StampStar(artist, label, year, CareerState.Star, stars);
			starPerLabel[label.labelId] = onLabel + 1;
			stars++;
		}
		GD.Print($"RosterManager: Seeded star canopy - {superstars} Superstars, {stars} Stars across the Major/MidTier rosters.");
	}

	/// <summary>Stamps one seeded incumbent with a coherent, tier-appropriate hit history and standing.</summary>
	private static void StampStar(SimulatedArtist artist, AILabel label, int year, CareerState tier, int rank) {
		bool superstar = tier == CareerState.Superstar;
		artist.careerState = tier;
		artist.numberOnes = superstar ? Mathf.Max(4, 8 - rank) : (rank < 12 ? 2 : 1);
		artist.top10Hits = superstar ? 18 - rank : Mathf.Max(4, 7 - rank / 6);
		artist.top40Hits = superstar ? 30 - rank : Mathf.Max(6, 14 - rank / 4);
		artist.charted = artist.top40Hits + (superstar ? 12 : 6);
		artist.weeksAtNumberOne = artist.numberOnes * (superstar ? 3 : 2);
		artist.consecutiveHits = superstar ? 6 : 3;
		artist.consecutiveFlops = 0;
		artist.momentum = superstar ? Mathf.Clamp(0.85f - rank * 0.02f, 0.7f, 0.9f) : Mathf.Clamp(0.65f - rank * 0.005f, 0.5f, 0.7f);
		artist.reputation = superstar ? Mathf.Clamp(0.95f - rank * 0.02f, 0.8f, 0.98f) : Mathf.Clamp(0.72f - rank * 0.005f, 0.55f, 0.75f);
		artist.totalReleases = Mathf.Max(artist.totalReleases, superstar ? 28 - rank : Mathf.Max(8, 14 - rank / 6));
		artist.careerEvents.Add($"{year}: Established {tier} at launch (seeded canopy, {label.labelName}).");
	}

	/// <summary>
	/// Initializes a label founded during live play.  Runtime labels deliberately
	/// enter the ordinary talent market empty; launch population is reserved for
	/// the frozen initial label set in <see cref="InitializeAllRosters"/>.
	/// </summary>
	public void InitializeRuntimeRosterForLabel(AILabel label) {
		InitializeRuntimeRoster(label);
	}

	internal static void InitializeRuntimeRosterForProbe(AILabel label) => InitializeRuntimeRoster(label);

	private static void InitializeRuntimeRoster(AILabel label) {
		if (label == null) return;
		if (ArtistPopulationLifecycle.Enabled) {
			// Runtime labels use the deterministic lifecycle capacity, not a generated
			// launch-population range. Preserve the one legacy capacity draw so enabled
			// and disabled births retain the same shared-RNG call schedule.
			if (label.roster == null) label.roster = new List<SimulatedArtist>();
			if (label.populationOrigin == LabelPopulationOrigin.RuntimeFounded)
				ConsumeLegacyRuntimeCapacityAlignmentDraw(label);
			label.maxRosterSize = LabelLifecycleManager.GetRosterCapacityForTier(label.tier);
			label.SetOperatingRosterTarget(1, LabelOperatingTargetReason.RuntimeBootstrap,
				ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
			return;
		}
		label.InitializeRoster();
		label.SetOperatingRosterTargetFromCurrent();
	}

	/// <summary>
	/// Preserves the legacy global-RNG draw that <see cref="AILabel.InitializeRoster"/>
	/// made for live-founded labels. The value is deliberately discarded: canonical
	/// lifecycle capacity, not this draw, remains authoritative.
	/// </summary>
	private static void ConsumeLegacyRuntimeCapacityAlignmentDraw(AILabel label) =>
		ConsumeLegacyRuntimeCapacityAlignmentDraw(label, (minimum, maximum) => { _ = GameRandom.RandRange(minimum, maximum); });

	internal static void ConsumeLegacyRuntimeCapacityAlignmentDrawForProbe(AILabel label, Action<int, int> draw) =>
		ConsumeLegacyRuntimeCapacityAlignmentDraw(label, draw);

	private static void ConsumeLegacyRuntimeCapacityAlignmentDraw(AILabel label, Action<int, int> draw) {
		if (label == null || draw == null) return;
		switch (label.tier) {
			case LabelTier.Major: draw(35, 60); break;
			case LabelTier.MidTier: draw(18, 35); break;
			case LabelTier.Independent: draw(8, 18); break;
			case LabelTier.Small: draw(3, 10); break;
			case LabelTier.Boutique: draw(5, 12); break;
		}
	}
	
	private void PopulateInitialRoster(AILabel label, int year) {
		float fillRatio = label.tier switch {
			LabelTier.Major => (float)GameRandom.RandRange(0.6, 0.85),
			LabelTier.MidTier => (float)GameRandom.RandRange(0.5, 0.75),
			LabelTier.Independent => (float)GameRandom.RandRange(0.4, 0.7),
			LabelTier.Small => (float)GameRandom.RandRange(0.3, 0.6),
			LabelTier.Boutique => (float)GameRandom.RandRange(0.5, 0.8),
			_ => 0.5f
		};
		
		int targetSize = Mathf.RoundToInt(label.maxRosterSize * fillRatio);
		for (int i = 0; i < targetSize; i++) {
			var artist = FindArtistForLabel(label, year);
			if (artist != null) InitialSignArtist(label, artist, year);
		}
		// The live roster is the operating baseline. Leaving the serialized default
		// at zero would make OperatingRosterTarget fall back to hard capacity and
		// manufacture headcount vacancies on otherwise healthy initial rosters.
		label.SetOperatingRosterTargetFromCurrent();
	}
	
	private SimulatedArtist FindArtistForLabel(AILabel label, int year) {
		if (ArtistManager.Instance == null) return null;
		if (LocalScenes.Recruitment) return FindSceneInitialArtist(label);
		var candidates = new List<SimulatedArtist>();
		
		foreach (var genre in label.preferredGenres) {
			candidates.AddRange(ArtistManager.Instance.GetUnsignedByGenre(genre));
		}
		
		if (candidates.Count == 0) candidates = ArtistManager.Instance.GetUnsignedArtists();
		if (LocalScenes.Recruitment) {
			// Genre fallback may broaden style, never geography. No national thin-pool bailout.
			candidates = candidates.DistinctBy(a => a.artistId)
				.Where(a => SceneRecruitmentService.CanAccess(label, a, 0)).ToList();
		}
		if (playerHolds.Count > 0) candidates = candidates.Where(artist => !IsHeldForPlayer(artist.artistId)).ToList();
		if (candidates.Count == 0) return null;
		
		var scored = candidates
			.Select(a => (artist: a, score: ScoreArtistForLabel(a, label)))
			.Where(x => x.score > 0)
			.OrderByDescending(x => x.score)
			.Take(10)
			.ToList();
		
		if (scored.Count == 0) return null;
		
		float totalScore = scored.Sum(s => s.score);
		float roll = (float)GameRandom.RandRange(0f, totalScore);
		float cumulative = 0f;
		
		foreach (var (artist, score) in scored) {
			cumulative += score;
			if (roll <= cumulative) return artist;
		}
		return scored[0].artist;
	}
	
	private float ScoreArtistForLabel(SimulatedArtist artist, AILabel label) {
		float score = 0f;
		float quality = LocalScenes.Recruitment ? ScoutingPerception.PerceivedQuality(artist, label, -1) : artist.CalculateBaseQuality();
		score += quality * (0.5f + label.scoutingAbility * 0.5f);
		
		if (label.preferredGenres.Contains(artist.primaryGenre)) score += 0.4f;
		else if (label.secondaryGenres != null && label.secondaryGenres.Contains(artist.primaryGenre)) score += 0.2f;
		
		if (artist.reputation < 0.1f) score *= 0.5f + (label.riskTolerance * 0.5f);
		if (!LocalScenes.Recruitment) score *= (float)GameRandom.RandRange(0.8f, 1.2f);
		if (LocalScenes.Recruitment) score *= SceneRecruitmentService.Explain(label, artist, 0).Weight;
		return score;
	}
	
	private void InitialSignArtist(AILabel label, SimulatedArtist artist, int year) {
		if (!SceneRecruitmentService.CanAccess(label, artist, 0)) return;
		float advanceRange = label.tier switch {
			LabelTier.Major => (float)GameRandom.RandRange(2000f, 8000f),
			LabelTier.MidTier => (float)GameRandom.RandRange(800f, 3000f),
			LabelTier.Independent => (float)GameRandom.RandRange(300f, 1200f),
			LabelTier.Small => (float)GameRandom.RandRange(100f, 500f),
			LabelTier.Boutique => (float)GameRandom.RandRange(200f, 800f),
			_ => (float)GameRandom.RandRange(200f, 800f)
		};
		
		artist.labelId = label.labelId;
		artist.signedYear = Math.Max(artist.formedYear, year - (int)GameRandom.RandRange(0, 5));
		artist.careerState = CareerState.NewSigning;
		artist.royaltyRate = label.CalculateRoyaltyRate(artist);
		artist.unrecoupedAdvance = advanceRange;
		artist.royaltyAccountLabelId = label.labelId;
		artist.contractLength = (int)GameRandom.RandRange(3, 6);
		// Dated from when the act was actually signed, not from the launch year, so the
		// seeded roster does not reach its expiry cliff all at once. signedYear is already
		// backdated up to five years above.
		artist.contractExpiresYear = Mathf.Max(year + 1, artist.signedYear + artist.contractLength);
		artist.contractExpiresWeek = StaggeredOpeningContracts.ExpiryWeek(artist.artistId, artist.contractExpiresYear, year);
		if (AnniversaryOpeningContracts.Enabled) {
			artist.contractExpiresWeek = AnniversaryOpeningContracts.ExpiryWeek(artist.artistId, artist.signedYear, artist.contractLength, year);
			artist.contractExpiresYear = year + (artist.contractExpiresWeek - 1) / 52;
		}
		artist.weeksSinceLastRelease = (int)GameRandom.RandRange(0, 52);
		
		if (GameRandom.Randf() < 0.3f) {
			artist.totalReleases = (int)GameRandom.RandRange(1, 5);
			artist.weeksSinceLastRelease = (int)GameRandom.RandRange(4, 30);
			
			if (GameRandom.Randf() < 0.4f) {
				artist.top40Hits = (int)GameRandom.RandRange(1, 3);
				artist.careerState = CareerState.Rising;
				artist.momentum = (float)GameRandom.RandRange(0.1f, 0.4f);
				artist.reputation = (float)GameRandom.RandRange(0.1f, 0.3f);
			}
			if (GameRandom.Randf() < 0.15f) {
				artist.top10Hits = (int)GameRandom.RandRange(1, 2);
				artist.careerState = CareerState.Established;
				artist.momentum = (float)GameRandom.RandRange(0.2f, 0.5f);
				artist.reputation = (float)GameRandom.RandRange(0.2f, 0.5f);
			}
		}
		
		label.roster.Add(artist);
		ArtistManager.Instance.SignArtist(artist, label.labelId, artist.signedYear);
		SceneRecruitmentService.RecordSigning(label, artist, 0, year, "Initialization");
	}
	
	private void OnWeekEnded(GameDate date) {
		var profileStart = SimulationPerformanceProfiler.Begin();
		OnWeekEndedCore(date);
		SimulationPerformanceProfiler.EndRosterWeek(profileStart);
	}

	private void OnWeekEndedCore(GameDate date) {
		ReconcileEnabledLifecycleForCurrentWeek();
		// Recognition fades from the mass market on the calendar, whether or not the act
		// releases again. Idempotent per artist per week; inert unless recognition is observing.
		ArtistRecognitionService.DecayRegistryForWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		// "Hot now" cools on the calendar too (§17p probe); a no-op unless --artist-momentum-half-life is named.
		if (ArtistMomentumHalfLife.Enabled)
			ArtistMomentumHalfLife.DecayRegistryForWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0, ArtistManager.Instance?.GetAllArtists());
		// A senior act a year past its last Top 40 steps down the ladder (§17u probe); a no-op unless --senior-cooling is named.
		if (SeniorCooling.LadderEnabled)
			SeniorCooling.CoolLadderForWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0, ArtistManager.Instance?.GetAllArtists());
		if (HitActCadence.AnyEnabled) HitActCadence.ReportForWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		if (KnownActAirplay.Enabled) KnownActAirplay.ReportForWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		if (ProvenActChartAdd.Enabled) ProvenActChartAdd.ReportForWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		UpdateArtistCooldowns();
		WeeklyScoutingRolls = 0;
		WeeklySignings = 0;
		weeklyLifecycleFlowByTier.Clear();
		if (ActPatience.WeeklyContractEnds) SettleContractsThisWeek(date);
		// Enabled scouting is serviced by OnDayStarted.  Keep the latest daily
		// observations available until the chart capture, but preserve the frozen
		// disabled weekly telemetry reset.
		if (!IsLiveGenreMarket()) weeklyScoutingVacancyByLabelId.Clear();
		WeeklyScoutingRolls++;
		if (!IsLiveGenreMarket() && GameRandom.Randf() < weeklyScoutChance) {
			// Frozen disabled boundary: retain the global throttle and three-label cap.
			ProcessScouting(date.year);
		}
	}

	private void OnDayStarted(GameDate date) {
		// --label-own-calendars: each label looks over its roster on its own day of the month.
		if (LabelCalendar.Enabled) {
			List<AILabel> allLabels = GetAllLabels();
			if (allLabels != null) {
				List<AILabel> dueReview = null;
				for (int i = 0; i < allLabels.Count; i++) {
					AILabel label = allLabels[i];
					if (label.IsActive && !label.isPlayerOwned && LabelCalendar.ReviewsRosterToday(label, date, monthlyRosterReviewChance))
						(dueReview ??= new List<AILabel>()).Add(label);
				}
				if (dueReview != null)
					for (int i = 0; i < dueReview.Count; i++) ProcessRosterReview(dueReview[i], date.year);
			}
		}
		if (!IsLiveGenreMarket()) return;
		var profileStart = SimulationPerformanceProfiler.Begin();
		ProcessDailyTalentMarket(date);
		SimulationPerformanceProfiler.EndDailyTalentMarket(profileStart);
	}

	private sealed class DailyNomination {
		public DailyTalentMarketAppointment Appointment;
		public TalentServiceState Service;
		public AILabel Label => Appointment.Label;
		public SimulatedArtist Artist => Appointment.SelectedArtist;
	}

	/// <summary>
	/// Clears one calendar date as a two-phase market.  Nomination receives the
	/// same unsigned snapshot for every due label; ownership changes only after
	/// every collision has been resolved.
	/// </summary>
	private void ProcessDailyTalentMarket(GameDate date) {
		List<AILabel> labels = GetAllLabels();
		if (labels == null) return;
		int chartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? CalendarChartWeek(date);
		var summary = new DailyTalentMarketSummary { Date = date, ChartWeek = chartWeek };
		var sortedLabels = new List<AILabel>(labels);
		sortedLabels.Sort((a, b) => string.CompareOrdinal(a.labelId, b.labelId));
		var due = new List<AILabel>();
		for (int i = 0; i < sortedLabels.Count; i++) {
			AILabel label = sortedLabels[i];
			if (!IsEligibleForEnabledScouting(label)) { label.ClearScoutingAppointment(); serviceDeficitAgeByLabelId.Remove(label.labelId); continue; }
			if (!HasDailyVacancy(label)) { label.ClearScoutingAppointment(); continue; }
			summary.EligibleVacancies++;
			EnsureDailyAppointment(label, date);
			if (label.HasNextScoutingDate && label.NextScoutingDate == date) due.Add(label);
		}
		summary.DueLabels = due.Count;
		if (due.Count == 0) {
			if (OnDailyTalentMarketCleared != null) {
				List<SimulatedArtist> snap = ArtistManager.Instance?.GetUnsignedArtists() ?? new List<SimulatedArtist>();
				if (playerHolds.Count > 0) snap = snap.Where(artist => !IsHeldForPlayer(artist.artistId)).ToList();
				summary.SupplySnapshotCount = snap.Count;
				int freshCount = 0;
				for (int i = 0; i < snap.Count; i++) if (IsFreshSupplyCandidate(snap[i])) freshCount++;
				summary.FreshSupplySnapshotCount = freshCount;
				summary.ExperiencedSupplySnapshotCount = summary.SupplySnapshotCount - freshCount;
			}
			OnDailyTalentMarketCleared?.Invoke(summary);
			return;
		}
		List<SimulatedArtist> supplySnapshot = ArtistManager.Instance?.GetUnsignedArtists() ?? new List<SimulatedArtist>();
		if (playerHolds.Count > 0) supplySnapshot = supplySnapshot.Where(artist => !IsHeldForPlayer(artist.artistId)).ToList();
		summary.SupplySnapshotCount = supplySnapshot.Count;
		summary.FreshSupplySnapshotCount = supplySnapshot.Count(IsFreshSupplyCandidate);
		summary.ExperiencedSupplySnapshotCount = summary.SupplySnapshotCount - summary.FreshSupplySnapshotCount;
		var supplyIndex = new DailySupplyIndex(supplySnapshot, chartWeek, date.year);
		var nominations = new List<DailyNomination>();
		var appointments = new List<DailyTalentMarketAppointment>();

		foreach (AILabel label in due) {
			label.SetLastScoutingDate(date); label.scoutingAppointmentOrdinal++;
			var appointment = new DailyTalentMarketAppointment { Date = date, ScheduledDate = label.NextScoutingDate, Label = label, Outcome = "NoCandidate" };
			appointments.Add(appointment);
			if (IsRuntimeBirthWeekBlocked(label, chartWeek)) {
				appointment.Outcome = "NotYetEligibleBirthWeek";
				label.lastScoutingOutcome = appointment.Outcome;
				label.SetNextScoutingDate(SigningSeason.NextVisit(label, date));
				continue;
			}
			TalentServiceState service = GetTalentServiceState(label, date.year);
			AILabel.ScoutingGateEvaluation preview = label.PreviewScoutingGate(useOperatingRosterTarget: true);
			LabelScoutingVacancyObservation observation = CreateScoutingVacancyObservation(label, preview);
			PopulateServiceObservation(observation, service, true);
			observation.ScoutingGatePassed = HasDailyVacancy(label) && label.CanAffordToSign(preview.EstimatedAdvance);
			weeklyScoutingVacancyByLabelId[label.labelId] = observation;
			if (!observation.ScoutingGatePassed) {
				appointment.Outcome = HasDailyVacancy(label) ? "EstimatedAdvanceUnaffordable" : "NoVacancy";
				observation.FailureReason = appointment.Outcome;
				label.lastScoutingOutcome = appointment.Outcome;
				FinalizeTalentServiceState(label, service);
				continue;
			}

			DailyNomination nomination = NominateFromDailySnapshot(label, date.year, service, supplySnapshot, appointment, observation, supplyIndex);
			if (nomination != null) { nominations.Add(nomination); summary.Nominations++; }
			label.lastScoutingOutcome = appointment.Outcome;
			FinalizeTalentServiceState(label, service);
		}

		summary.UniqueNominatedArtists = nominations.Select(nomination => nomination.Artist).Distinct().Count();
		var winners = new List<DailyNomination>();
		foreach (IGrouping<SimulatedArtist, DailyNomination> group in nominations.GroupBy(nomination => nomination.Artist)) {
			List<DailyNomination> offers = group.OrderBy(nomination => nomination.Label.labelId, StringComparer.Ordinal).ToList();
			foreach (DailyNomination offer in offers) offer.Appointment.CollisionOfferCount = offers.Count;
			DailyNomination winner;
			if (offers.Count == 1) {
				winner = offers[0]; winner.Appointment.Outcome = "AcceptedUncontested";
			} else {
				summary.CollisionArtists++; summary.CollisionOffers += offers.Count;
				// Compute ArtistChoiceUtility once per contesting offer (offers is already sorted by labelId ordinal).
				int bestIdx = 0;
				ArtistChoiceUtility bestUtility = CalculateArtistChoiceUtility(offers[0].Artist, offers[0].Label);
				offers[0].Appointment.Choice = bestUtility;
				for (int i = 1; i < offers.Count; i++) {
					ArtistChoiceUtility utility = CalculateArtistChoiceUtility(offers[i].Artist, offers[i].Label);
					offers[i].Appointment.Choice = utility;
					if (utility.Total > bestUtility.Total) {
						bestUtility = utility;
						bestIdx = i;
					}
				}
				winner = offers[bestIdx];
				for (int i = 0; i < offers.Count; i++) {
					offers[i].Appointment.WinnerLabelId = winner.Label.labelId;
					if (i != bestIdx) { offers[i].Appointment.Outcome = "LostArtistChoice"; offers[i].Label.lastScoutingOutcome = offers[i].Appointment.Outcome; summary.CollisionLosers++; }
				}
				winner.Appointment.Outcome = "AcceptedArtistChoice";
			}
			winner.Appointment.WinnerLabelId = winner.Label.labelId;
			winners.Add(winner);
		}

		foreach (DailyNomination winner in winners.OrderBy(winner => winner.Label.labelId, StringComparer.Ordinal)) {
			if (!CanCommitDailyOffer(winner, chartWeek)) {
				winner.Appointment.Outcome = "InvalidatedBeforeCommit"; winner.Label.lastScoutingOutcome = winner.Appointment.Outcome;
				summary.InvalidatedBeforeCommit++; continue;
			}
			// An act the player is pursuing is courted, not signed on the spot: the label meets it and makes an offer it
			// weighs against the player's (PlayerDesk.RivalCourtship). Null without a player, so the AI market is unchanged.
			if (PlayerPursuitInterceptor?.Invoke(winner.Artist, winner.Label, date) == true) {
				winner.Appointment.Outcome = "CourtingPlayerAct"; winner.Label.lastScoutingOutcome = winner.Appointment.Outcome;
				continue;
			}
			float advance = winner.Label.SignArtist(winner.Artist, date.year);
			CompetitorManager.Instance?.RecordExpense(winner.Label, advance, LabelCashKind.ArtistAdvances);
			ArtistManager.SigningTransition transition = ArtistManager.Instance.SignArtist(winner.Artist, winner.Label.labelId, date.year);
			SceneRecruitmentService.RecordSigning(winner.Label, winner.Artist, chartWeek, date.year, "DailyMarket");
			MajorVolumeSwitches.NoteSigning(winner.Label, date.year);
			WeeklySignings++; RecordSigning(winner.Label.tier, winner.Artist, transition.IsReSigning);
			winner.Appointment.Outcome = winner.Appointment.CollisionOfferCount > 1 ? "AcceptedArtistChoice" : "AcceptedUncontested";
			winner.Label.lastScoutingOutcome = winner.Appointment.Outcome;
			summary.AcceptedOffers++;
		}

		foreach (AILabel label in due) {
			if (HasDailyVacancy(label)) label.SetNextScoutingDate(SigningSeason.NextVisit(label, date));
			else { label.ClearScoutingAppointment(); label.lastScoutingOutcome = "ServiceSatisfied"; }
		}
		RecordScoutingMarketDecisions(appointments);
		foreach (DailyTalentMarketAppointment appointment in appointments) OnDailyTalentMarketAppointment?.Invoke(appointment);
		OnDailyTalentMarketCleared?.Invoke(summary);
	}

	private DailyNomination NominateFromDailySnapshot(AILabel label, int year, TalentServiceState service, List<SimulatedArtist> snapshot,
		DailyTalentMarketAppointment appointment, LabelScoutingVacancyObservation observation, DailySupplyIndex supplyIndex) {
		List<SimulatedArtist> fresh = GetEnabledSupplyCandidates(label, year, true, false, snapshot, out int discoveryPoolCount, supplyIndex);
		List<SimulatedArtist> experienced = GetEnabledSupplyCandidates(label, year, false, false, snapshot, out int experiencedAccessible, supplyIndex);
		// Fog the live read: same window GetEnabledSupplyCandidates uses, so a scout's perception is
		// stable within the 4-week window and re-evaluation cannot launder it.
		int discoveryWindow = Mathf.Max(0, (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) - 1) / DiscoveryRefreshWindowWeeks;
		AILabel.SigningEvaluation freshEvaluation = label.EvaluateFreshPotential(fresh, discoveryWindow);
		AILabel.SigningEvaluation experiencedEvaluation = label.EvaluateSigning(experienced, discoveryWindow);
		appointment.FreshLaneCount = fresh.Count; appointment.ExperiencedLaneCount = experienced.Count;
		observation.EligibleCandidateCount = fresh.Count + experienced.Count; observation.DiscoveryPoolCount = discoveryPoolCount;
		observation.FreshLaneCount = fresh.Count; observation.ExperiencedLaneCount = experienced.Count;
		observation.FreshDiscoveryScope = LocalScenes.Recruitment ? "GeographicAccess" : "Regional";
		observation.BestFreshPotentialScore = freshEvaluation.BestCandidateScore; observation.BestExperiencedProductionScore = experiencedEvaluation.BestCandidateScore;
		SimulatedArtist selected = null; string lane = null;
		if (service.Mode == TalentServiceMode.Recovery) {
			selected = SelectAffordableCandidate(label, freshEvaluation.CandidateScores, .3f, false, "RegionalFreshRecovery");
			lane = selected == null ? null : "FreshPotential";
			if (selected == null && !LocalScenes.Recruitment) {
				List<SimulatedArtist> national = GetEnabledSupplyCandidates(label, year, true, true, snapshot, out _, supplyIndex);
				AILabel.SigningEvaluation nationalEvaluation = label.EvaluateFreshPotential(national, discoveryWindow);
				selected = SelectAffordableCandidate(label, nationalEvaluation.CandidateScores, 0f, true, "NationalFreshRecovery");
				lane = selected == null ? null : "FreshPotential";
				if (selected == null) {
					selected = SelectAffordableCandidate(label, experiencedEvaluation.CandidateScores, .3f, false, "RegionalExperiencedRecovery");
					lane = selected == null ? null : "ExperiencedProduction";
				}
			}
			// --hit-history-signing-recovery: a free agent with a hit history competes with the fresh pick on score. Off: never read.
			if (HitHistorySigning.RecoveryCompetes && LocalScenes.Recruitment && selected != null) {
				SimulatedArtist hit = SelectAffordableCandidate(label, experiencedEvaluation.CandidateScores.Where(s => s.Artist?.top40Hits > 0).ToList(),
					.3f, false, "HitHistoryRecovery");
				if (hit != null && ScoreOf(experiencedEvaluation.CandidateScores, hit) > ScoreOf(freshEvaluation.CandidateScores, selected)) { selected = hit; lane = "ExperiencedProduction"; }
			}
			if (LocalScenes.Recruitment && selected == null) {
				selected = SelectAffordableCandidate(label, experiencedEvaluation.CandidateScores, .3f, false, "GeographicExperiencedRecovery");
				lane = selected == null ? null : "ExperiencedProduction";
			}
		} else {
			SimulatedArtist bestFresh = SelectAffordableCandidate(label, freshEvaluation.CandidateScores, .3f, false, "RegionalFreshNormal");
			SimulatedArtist bestExperienced = SelectAffordableCandidate(label, experiencedEvaluation.CandidateScores, .3f, false, "RegionalExperiencedNormal");
			if (bestFresh != null && (bestExperienced == null || ScoreOf(freshEvaluation.CandidateScores, bestFresh) >= ScoreOf(experiencedEvaluation.CandidateScores, bestExperienced))) { selected = bestFresh; lane = "FreshPotential"; }
			else { selected = bestExperienced; lane = selected == null ? null : "ExperiencedProduction"; }
		}
		if (FreeAgentDiagnosticsEnabled)
			ObserveFreeAgentNomination(label, experienced, experiencedAccessible, experiencedEvaluation, freshEvaluation, selected, lane, service.Mode.ToString());
		if (selected == null) { appointment.Outcome = snapshot.Count == 0 ? "NoCandidate" : "NoQualifyingCandidate"; observation.FailureReason = appointment.Outcome; return null; }
		appointment.SelectedArtist = selected; appointment.SelectedLane = lane; appointment.Outcome = "Nominated";
		observation.SelectedLane = lane; observation.SigningAttempted = true; observation.FailureReason = "Nominated";
		RecordSigningAttempt(label.tier);
		return new DailyNomination { Appointment = appointment, Service = service };
	}

	// --major-signing-quota: an AI Major that has used its yearly quota has no vacancy until January. Off: always false.
	private static bool HasDailyVacancy(AILabel label) => label != null && label.CurrentRosterSize < label.OperatingRosterTarget && label.CurrentRosterSize < label.maxRosterSize
		&& !MajorVolumeSwitches.SigningQuotaReached(label, TimeManager.Instance?.CurrentDate.year ?? GameDate.StartDate.year);
	private static bool IsFreshSupplyCandidate(SimulatedArtist artist) => artist?.contractSequence == 0 && artist.lastDropReason != ArtistDropReason.Performance;
	private static bool IsRuntimeBirthWeekBlocked(AILabel label, int chartWeek) => label.populationOrigin == LabelPopulationOrigin.RuntimeFounded && label.runtimeBirthWeek > 0 && chartWeek <= label.runtimeBirthWeek;
	private static int CalendarChartWeek(GameDate date) => (int)((new DateTime(date.year, date.month, date.day) - new DateTime(GameDate.StartDate.year, GameDate.StartDate.month, GameDate.StartDate.day)).TotalDays / 7) + 1;

	private void EnsureDailyAppointment(AILabel label, GameDate date) {
		if (label.HasNextScoutingDate) return;
		label.vacancyGeneration = Math.Max(1, label.vacancyGeneration + 1);
		label.SetVacancyOpenedDate(date);
		int wait = GetDailyScoutingOffsetForProbe(SimulationSeedBootstrap.RequestedSeed ?? 0UL, label.labelId, label.vacancyGeneration);
		GameDate scheduled = SigningSeason.Enabled ? SigningSeason.FirstVisit(wait, date) : date.AddDays(wait);
		while (label.populationOrigin == LabelPopulationOrigin.RuntimeFounded && CalendarChartWeek(scheduled) <= label.runtimeBirthWeek) scheduled = scheduled.AddDays(7);
		label.SetNextScoutingDate(scheduled);
	}

	private static ulong StableDailyMarketHash(string value) {
		ulong hash = 14695981039346656037UL;
		foreach (char character in value) { hash ^= character; hash *= 1099511628211UL; }
		return hash;
	}
	internal static int GetDailyScoutingOffsetForProbe(ulong seed, string labelId, int vacancyGeneration) =>
		(int)(StableDailyMarketHash($"{seed}|{labelId}|{vacancyGeneration}|DailyTalentMarket") % 7UL);
	internal static GameDate GetInitialDailyScoutingDateForProbe(ulong seed, string labelId, int vacancyGeneration, GameDate opened, int runtimeBirthWeek = 0) {
		GameDate date = opened.AddDays(GetDailyScoutingOffsetForProbe(seed, labelId, vacancyGeneration));
		while (runtimeBirthWeek > 0 && CalendarChartWeek(date) <= runtimeBirthWeek) date = date.AddDays(7);
		return date;
	}
	internal static int GetCalendarChartWeekForProbe(GameDate date) => CalendarChartWeek(date);

	private bool CanCommitDailyOffer(DailyNomination nomination, int chartWeek) => nomination?.Label != null && nomination.Artist != null && !IsHeldForPlayer(nomination.Artist.artistId) &&
		IsEligibleForEnabledScouting(nomination.Label) && HasDailyVacancy(nomination.Label) && !IsRuntimeBirthWeekBlocked(nomination.Label, chartWeek) &&
		ArtistManager.Instance != null && ArtistManager.Instance.IsEligibleForPopulationSigning(nomination.Artist, chartWeek) &&
		SceneRecruitmentService.CanAccess(nomination.Label, nomination.Artist, chartWeek) &&
		nomination.Label.CanAffordToSign(nomination.Label.CalculateManagerAdjustedAdvance(nomination.Artist));

	/// <summary>
	/// A rival record man in the act's own market signs an unsigned act the PLAYER has been looking at.
	/// Reached only from the player's crowding roll (<see cref="PlayerDesk"/>), never from the AI's own
	/// daily market, so the AI economy's talent loop and its RNG stream are untouched. It commits through
	/// the same calls a daily nomination does, so rosters, cash and the weekly signing flow stay honest.
	/// Which rival gets there first is a stable function of (label, artist, day): no random draws.
	/// Returns the label that signed the act, or null when nobody in that market could take them today.
	/// </summary>
	public AILabel TrySignAsRivalToPlayer(SimulatedArtist artist, GameDate date, string preferredLabelId = null) {
		AILabel rival = FindRivalToPlayer(artist, date, preferredLabelId);
		if (rival == null) return null;
		float advance = rival.SignArtist(artist, date.year);
		CompetitorManager.Instance?.RecordExpense(rival, advance, LabelCashKind.ArtistAdvances);
		ArtistManager.SigningTransition transition = ArtistManager.Instance.SignArtist(artist, rival.labelId, date.year);
		SceneRecruitmentService.RecordSigning(rival, artist, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, date.year, "PlayerRival");
		WeeklySignings++; RecordSigning(rival.tier, artist, transition.IsReSigning);
		return rival;
	}

	/// <summary>
	/// The act answers a rival's pending offer (PlayerDesk.RivalOffers): only the label that made it can sign, on exactly the
	/// terms it offered, and only if it still could today -- reach, roster room, the act's eligibility and the cash for that
	/// advance. No other label stands in, and nothing here draws the global RNG. Returns the label, or null if the offer has
	/// fallen through. Commits through the same calls as <see cref="TrySignAsRivalToPlayer"/>.
	/// </summary>
	public AILabel SignRivalOfferToPlayerAct(SimulatedArtist artist, GameDate date, string labelId, ContractTermSheet terms) {
		AILabel rival = FindRivalToPlayer(artist, date, labelId);
		if (rival == null || rival.labelId != labelId || !rival.CanAffordToSign(terms.Advance)) return null;
		float advance = rival.SignArtist(artist, date.year, terms);
		CompetitorManager.Instance?.RecordExpense(rival, advance, LabelCashKind.ArtistAdvances);
		ArtistManager.SigningTransition transition = ArtistManager.Instance.SignArtist(artist, rival.labelId, date.year);
		SceneRecruitmentService.RecordSigning(rival, artist, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, date.year, "PlayerRival");
		WeeklySignings++; RecordSigning(rival.tier, artist, transition.IsReSigning);
		return rival;
	}

	/// <summary>
	/// Early-game Phase 5 (§5.2, "artist retention is a deal variable"): a buyer that takes the player's master AND the act.
	/// The act leaves the player's roster and signs with that label on exactly the terms it offered, if it still has the
	/// room and the cash for that advance today. Commits through the same calls as <see cref="SignRivalOfferToPlayerAct"/>.
	/// No draws. Returns false (nothing changed) when the buyer can no longer take the act.
	/// </summary>
	public bool SignPlayerActToMasterBuyer(SimulatedArtist artist, AILabel playerLabel, AILabel buyer, ContractTermSheet terms, GameDate date) {
		if (artist == null || buyer == null || !buyer.IsActive || buyer.isPlayerOwned) return false;
		if (buyer.CurrentRosterSize >= buyer.maxRosterSize || !buyer.CanAffordToSign(terms.Advance)) return false;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? CalendarChartWeek(date);
		if (!SceneRecruitmentService.CanAccess(buyer, artist, week)) return false;   // the same reach every rival signing needs
		ArtistManager.Instance?.DropArtist(artist, date.year, playerLabel, ArtistDropReason.Voluntary);
		float advance = buyer.SignArtist(artist, date.year, terms);
		CompetitorManager.Instance?.RecordExpense(buyer, advance, LabelCashKind.ArtistAdvances);
		ArtistManager.SigningTransition transition = ArtistManager.Instance.SignArtist(artist, buyer.labelId, date.year);
		if (LabelReleaseProgramme.DevelopmentEnabled)
			CompetitorManager.Instance?.AssignDevelopment(artist, week, finishedMaster: true);
		SceneRecruitmentService.RecordSigning(buyer, artist, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, date.year, "MasterBuyer");
		WeeklySignings++; RecordSigning(buyer.tier, artist, transition.IsReSigning);
		return true;
	}

	/// <summary>The rival record man who would get to this act first today, without signing anyone -- the
	/// player desk uses it to say who is circling an act before the deal lands. Null while the player has
	/// shaken hands on the act, or when nobody in that market can take them.</summary>
	public AILabel FindRivalToPlayer(SimulatedArtist artist, GameDate date, string preferredLabelId = null) {
		if (artist == null || !string.IsNullOrEmpty(artist.labelId) || IsHeldForPlayer(artist.artistId)) return null;
		List<AILabel> labels = GetAllLabels();
		if (labels == null) return null;
		int chartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? CalendarChartWeek(date);
		if (ArtistManager.Instance == null || !ArtistManager.Instance.IsEligibleForPopulationSigning(artist, chartWeek)) return null;
		ulong seed = SimulationSeedBootstrap.RequestedSeed ?? 0UL;
		// The record man the desk warned about is the one who comes back for the act, if he still can. A label
		// with no open slot in its own daily plan still makes room for an act in its genre while it is under its
		// roster cap: the AI's operating target is a pacing throttle for ITS market, not a reason a rival would
		// pass on an act a player has been circling -- otherwise nobody ever "has a vacancy" and the player never
		// sees a rival coming. A label with a true vacancy is still preferred.
		return labels
			.Where(label => IsEligibleForEnabledScouting(label) && CanTakeActFromPlayer(label, artist) && !IsRuntimeBirthWeekBlocked(label, chartWeek)
				&& (LocalScenes.Recruitment ? SceneRecruitmentService.CanAccess(label, artist, chartWeek) :
					IsInScoutingRegion(artist, ChartManager.Instance?.GetRegionById(label.homeRegion)))
				&& label.CanAffordToSign(label.CalculateManagerAdjustedAdvance(artist)))
			.OrderBy(label => label.labelId == preferredLabelId ? 0 : 1)
			.ThenBy(label => HasDailyVacancy(label) ? 0 : 1)
			.ThenBy(label => StableDailyMarketHash($"{seed}|{label.labelId}|{artist.artistId}|{date.year}-{date.month}-{date.day}|PlayerCrowding"))
			.FirstOrDefault();
	}

	/// <summary>Set by the player desk: true when it takes over a daily nomination of an act the player is pursuing.</summary>
	public Func<SimulatedArtist, AILabel, GameDate, bool> PlayerPursuitInterceptor { get; set; }

	/// <summary>A label that could take on one of the player's acts whose contract has run out: the same reach, room,
	/// genre and cash tests as <see cref="FindRivalToPlayer"/>, for an act still on the player's roster. Stable order, no
	/// draws. Null when nobody can.</summary>
	public AILabel FindRivalForPlayerRenewal(SimulatedArtist artist, GameDate date, string preferredLabelId = null) {
		if (artist == null || string.IsNullOrEmpty(artist.labelId) || artist.lifecycleStatus != ArtistLifecycleStatus.Active || !artist.isActive) return null;
		List<AILabel> labels = GetAllLabels();
		if (labels == null) return null;
		int chartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? CalendarChartWeek(date);
		ulong seed = SimulationSeedBootstrap.RequestedSeed ?? 0UL;
		return labels
			.Where(label => !label.isPlayerOwned && label.labelId != artist.labelId && IsEligibleForEnabledScouting(label) &&
				CanTakeActFromPlayer(label, artist) && !IsRuntimeBirthWeekBlocked(label, chartWeek)
				&& (LocalScenes.Recruitment ? SceneRecruitmentService.CanAccess(label, artist, chartWeek) :
					IsInScoutingRegion(artist, ChartManager.Instance?.GetRegionById(label.homeRegion)))
				&& label.CanAffordToSign(label.CalculateManagerAdjustedAdvance(artist)))
			.OrderBy(label => label.labelId == preferredLabelId ? 0 : 1)
			.ThenBy(label => HasDailyVacancy(label) ? 0 : 1)
			.ThenBy(label => StableDailyMarketHash($"{seed}|{label.labelId}|{artist.artistId}|{date.year}-{date.month}-{date.day}|PlayerRenewal"))
			.FirstOrDefault();
	}

	private static bool CanTakeActFromPlayer(AILabel label, SimulatedArtist artist) =>
		HasDailyVacancy(label) ||
		(label.CurrentRosterSize < label.maxRosterSize && ((label.preferredGenres?.Contains(artist.primaryGenre) ?? false) || (label.secondaryGenres?.Contains(artist.primaryGenre) ?? false)));

	// Acts the player has shaken hands on: no rival record man signs them while the hold stands. Empty unless
	// a player label has placed one, so every filter in this file is inert in a run without a player.
	private readonly Dictionary<string, GameDate> playerHolds = new(StringComparer.Ordinal);
	public void SetPlayerHold(string artistId, GameDate until) { if (!string.IsNullOrEmpty(artistId)) playerHolds[artistId] = until; }
	public void ClearPlayerHold(string artistId) { if (artistId != null) playerHolds.Remove(artistId); }
	public void ClearAllPlayerHolds() => playerHolds.Clear();
	public bool IsHeldForPlayer(string artistId) => playerHolds.Count > 0 && artistId != null && playerHolds.ContainsKey(artistId);

	private static readonly Dictionary<string, float> labelBuzzCache = new(StringComparer.Ordinal);
	private static int labelBuzzCacheWeek = -1;

	/// <summary>
	/// How HOT a label is RIGHT NOW: live chart presence, recent #1s, its own momentum. NOT tier,
	/// NOT money, NOT distribution - this is what an act actually sees and wants to be near, the
	/// Motown-over-a-major pull. Cached per chart week (the underlying scan is O(allRecords));
	/// collision resolution only queries the handful of labels contesting an artist, so it stays cheap.
	/// </summary>
	internal static float LabelBuzz(AILabel label) => GetLabelBuzz(label);
	private static float GetLabelBuzz(AILabel label) {
		if (label == null || string.IsNullOrEmpty(label.labelId)) return 0f;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (labelBuzzCacheWeek != week) { labelBuzzCache.Clear(); labelBuzzCacheWeek = week; }
		if (labelBuzzCache.TryGetValue(label.labelId, out float cached)) return cached;

		float buzz = 0f;
		var chartingRecords = ChartManager.Instance?.GetLabelChartingRecords(label.labelId);
		if (chartingRecords != null) {
			foreach (var rec in chartingRecords) {
				if (rec.currentPosition <= 10) buzz += 0.20f;        // a top-10 record IS the pitch
				else if (rec.currentPosition <= 40) buzz += 0.08f;
				else buzz += 0.02f;
			}
		}
		buzz += Mathf.Min(label.numberOneHits * 0.03f, 0.30f);       // track record of #1s
		buzz += Mathf.Clamp(label.momentumScore, 0f, 1f) * 0.25f;    // the label's own momentum
		buzz = Mathf.Clamp(buzz, 0f, 1f);
		labelBuzzCache[label.labelId] = buzz;
		return buzz;
	}

	private static float AverageActiveAmbition(SimulatedArtist artist) {
		if (artist?.members == null) return 0.5f;
		float sum = 0f; int count = 0;
		foreach (Musician member in artist.members) if (member is { isActive: true }) { sum += member.ambition; count++; }
		return count == 0 ? 0.5f : sum / count;
	}

	/// <summary>The legacy price a major would put on this act, for the choice's money scale. Pure.</summary>
	private static float LegacyMajorAdvance(SimulatedArtist artist) =>
		5000f * (0.5f + artist.CalculateBaseQuality() * 1.5f) * (1f + artist.reputation * 2f + artist.momentum * 1.5f) * 1.5f
		* ScenePriceFeedback.Multiplier(artist);

	private static ArtistChoiceUtility CalculateArtistChoiceUtility(SimulatedArtist artist, AILabel label) {
		float genreFit = (label.preferredGenres?.Contains(artist.primaryGenre) ?? false) ? 1f : (label.secondaryGenres?.Contains(artist.primaryGenre) ?? false) ? .55f : 0f;
		float locality = NormalizeRegionName(artist.homeRegion) == NormalizeRegionName(label.homeRegion) ? 1f : 0f;
		if (LocalScenes.Recruitment) locality = SceneRecruitmentService.Explain(label, artist,
			ChartManager.Instance?.GetCurrentChartWeek() ?? 0).Locality;
		float royalty = Mathf.Clamp(label.CalculateRoyaltyRate(artist) / .15f, 0f, 1f);
		// Money is read against the best this act could be offered by anybody, so a label's premium still counts once
		// advances are priced to the act (ContractPricing) rather than to the buyer.
		float advance = Mathf.Clamp(label.CalculateAdvanceOffer(artist) /
			ContractPricing.ChoiceMoneyScale(artist, () => LegacyMajorAdvance(artist)), 0f, 1f);
		float opportunity = Mathf.Clamp(1f - ((float)label.CurrentRosterSize / Mathf.Max(1, label.OperatingRosterTarget)), 0f, 1f);
		float affinity = (StableDailyMarketHash($"ArtistLabelAffinity|{artist.artistId}|{label.labelId}") % 10001UL) / 10000f;
		// Live buzz replaces static tier reputation in the reputation slot (field name kept for
		// telemetry/save-compat) and outweighs money/distribution ~3-4x: heat, not trucks. Hungrier
		// (higher-ambition) acts weight buzz up to .28. Distribution reach demoted .10 -> .07.
		float buzz = GetLabelBuzz(label);
		float reach = Mathf.Clamp(label.distributionStrength + label.nationalReach * .5f, 0f, 1f);
		float buzzWeight = .20f + AverageActiveAmbition(artist) * .08f;
		return new ArtistChoiceUtility(.22f * genreFit, .18f * locality, .15f * royalty, .07f * advance,
			buzzWeight * buzz, .07f * reach, .18f * opportunity, .08f * affinity);
	}
	
	private void UpdateArtistCooldowns() {
		var labels = GetAllLabels();
		if (labels == null) return;
		foreach (var label in labels) {
			foreach (var artist in label.roster) artist.weeksSinceLastRelease++;
		}
	}
	
	private void ProcessScouting(int year) {
		var labels = GetAllLabels();
		if (labels == null) return;
		if (ArtistPopulationLifecycle.Enabled && GenreMarketV2.Enabled) {
			ProcessLegacyScoutingWithTelemetry(labels, year);
			return;
		}
		
		var scoutingLabels = labels.Where(l => !l.isPlayerOwned && l.ShouldScoutNewArtist()).OrderBy(_ => GameRandom.Randf()).Take(3);
		foreach (var label in scoutingLabels) TrySignNewArtist(label, year);
	}

	/// <summary>
	/// The first audit tick occurs before ChartManager marks Genre Market V2 live.
	/// Preserve its legacy three-label throttle while observing each existing gate
	/// evaluation, so the enabled-only stream remains one-row-per-label-per-week.
	/// </summary>
	private void ProcessLegacyScoutingWithTelemetry(List<AILabel> labels, int year) {
		var scoutingLabels = new List<(AILabel Label, LabelScoutingVacancyObservation Observation)>();
		foreach (AILabel label in labels) {
			if (label.isPlayerOwned) continue;
			AILabel.ScoutingGateEvaluation gate = label.EvaluateScoutingGate(useOperatingRosterTarget: true);
			LabelScoutingVacancyObservation observation = CreateScoutingVacancyObservation(label, gate);
			weeklyScoutingVacancyByLabelId[label.labelId] = observation;
			if (gate.ScoutingGatePassed) scoutingLabels.Add((label, observation));
		}
		foreach ((AILabel label, LabelScoutingVacancyObservation observation) in scoutingLabels.OrderBy(_ => GameRandom.Randf()).Take(3))
			TrySignNewArtist(label, year, observation);
	}

	private enum TalentServiceMode { Normal, Watch, Recovery }
	internal static string GetTalentServiceModeForProbe(int rosterSize, int operatingTarget, int maxRosterSize, int releaseEligible, int priorDeficitAge) {
		return BuildTalentServiceState(rosterSize, operatingTarget, maxRosterSize, releaseEligible, priorDeficitAge).Mode.ToString();
	}
	internal static (int HeadcountDeficit, int ReleaseLaneDeficit, int ServiceDeficit, string ServiceMode) GetTalentServiceSnapshotForProbe(
		int rosterSize, int operatingTarget, int maxRosterSize, int releaseEligible, int priorDeficitAge) {
		TalentServiceState state = BuildTalentServiceState(rosterSize, operatingTarget, maxRosterSize, releaseEligible, priorDeficitAge);
		return (state.HeadcountDeficit, state.ReleaseLaneDeficit, state.Deficit, state.Mode.ToString());
	}
	internal static bool CanAttemptMarketClearingSigning(int rosterSize, int operatingTarget) => rosterSize < operatingTarget;
	private readonly struct TalentServiceState {
		public readonly int ReleaseEligible; public readonly int RequiredLanes; public readonly int HeadcountDeficit;
		public readonly int ReleaseLaneDeficit; public readonly int Deficit; public readonly int Age; public readonly TalentServiceMode Mode;
		public TalentServiceState(int eligible, int lanes, int headcount, int laneDeficit, int deficit, int age, TalentServiceMode mode) {
			ReleaseEligible = eligible; RequiredLanes = lanes; HeadcountDeficit = headcount; ReleaseLaneDeficit = laneDeficit;
			Deficit = deficit; Age = age; Mode = mode;
		}
	}

	private static TalentServiceState BuildTalentServiceState(int rosterSize, int operatingTarget, int maxRosterSize, int releaseEligible, int priorDeficitAge) {
		int headcount = Mathf.Max(0, operatingTarget - rosterSize);
		int lanes = Mathf.Min(3, maxRosterSize);
		int laneDeficit = Mathf.Max(0, lanes - releaseEligible);
		// Release lanes explain throughput but never create a staffing vacancy.
		int serviceDeficit = headcount;
		int age = serviceDeficit == 0 ? 0 : priorDeficitAge + 1;
		TalentServiceMode mode = serviceDeficit == 0 ? TalentServiceMode.Normal :
			(rosterSize == 0 || serviceDeficit >= 2 || age >= 4 ? TalentServiceMode.Recovery : TalentServiceMode.Watch);
		return new TalentServiceState(releaseEligible, lanes, headcount, laneDeficit, serviceDeficit, age, mode);
	}

	private TalentServiceState GetTalentServiceState(AILabel label, int year) {
		int eligible = label.CountArtistsEligibleForRelease(year);
		return BuildTalentServiceState(label.CurrentRosterSize, label.OperatingRosterTarget, label.maxRosterSize, eligible,
			serviceDeficitAgeByLabelId.GetValueOrDefault(label.labelId));
	}

	private void FinalizeTalentServiceState(AILabel label, TalentServiceState state) {
		if (state.Deficit == 0) serviceDeficitAgeByLabelId.Remove(label.labelId);
		else serviceDeficitAgeByLabelId[label.labelId] = state.Age;
	}

	private static void PopulateServiceObservation(LabelScoutingVacancyObservation observation, TalentServiceState state, bool bypassed) {
		observation.ReleaseEligibleArtistCount = state.ReleaseEligible; observation.RequiredReleaseLanes = state.RequiredLanes;
		observation.HeadcountDeficit = state.HeadcountDeficit; observation.ReleaseLaneDeficit = state.ReleaseLaneDeficit;
		observation.ServiceDeficit = state.Deficit; observation.ServiceDeficitAge = state.Age; observation.ServiceMode = state.Mode.ToString();
		observation.ScoutingGateBypassed = bypassed;
	}

	private static LabelScoutingVacancyObservation CreateScoutingVacancyObservation(AILabel label, AILabel.ScoutingGateEvaluation gate) => new() {
		LabelId = label.labelId,
		LabelTier = label.tier,
		MaxRosterSize = label.maxRosterSize,
		OperatingRosterTarget = label.OperatingRosterTarget,
		ScoutingRosterSize = gate.RosterSize,
		ScoutingUnusedRosterSlots = Mathf.Max(0, label.maxRosterSize - gate.RosterSize),
		ScoutingUnusedOperatingRosterSlots = Mathf.Max(0, label.OperatingRosterTarget - gate.RosterSize),
		ScoutingIsEmptyRoster = gate.RosterSize == 0,
		ScoutingAbility = label.scoutingAbility,
		ScoutingRosterFullness = gate.RosterFullness,
		HasRecentHit = gate.HasRecentHit,
		RecentHitFactor = gate.RecentHitFactor,
		DecliningArtistCount = gate.DecliningArtistCount,
		DecliningFactor = gate.DecliningFactor,
		EstimatedAdvance = gate.EstimatedAdvance,
		CanAffordEstimatedAdvance = gate.FailureReason != "EstimatedAdvanceUnaffordable",
		ComputedScoutProbability = gate.ComputedScoutProbability,
		ScoutRandomRoll = gate.RandomRoll,
		ScoutingGatePassed = gate.ScoutingGatePassed,
		FailureReason = gate.FailureReason
	};

	private static float ScoreOf(IReadOnlyList<AILabel.SigningCandidateScore> scores, SimulatedArtist artist) =>
		artist == null ? float.NegativeInfinity : scores.First(score => score.Artist == artist).Score;
	/// <summary>
	/// Chooses a good-enough affordable act from the slate instead of making every
	/// label converge on its global maximum. Scouting ability changes how strongly
	/// the local stream favors the better scores; it never guarantees the top act.
	/// </summary>
	private static SimulatedArtist SelectAffordableCandidate(AILabel label, IReadOnlyList<AILabel.SigningCandidateScore> scores,
		float minimum, bool positiveOnly, string selectionDomain) {
		List<AILabel.SigningCandidateScore> candidates = scores
			.Where(candidate => candidate.Score >= minimum && (!positiveOnly || candidate.Score > 0f))
			.Where(candidate => candidate.Artist != null && label.CanAffordToSign(label.CalculateAdvanceOffer(candidate.Artist)))
			.OrderBy(candidate => candidate.Artist.artistId, StringComparer.Ordinal)
			.ToList();
		if (candidates.Count == 0) return null;
		if (candidates.Count == 1) return candidates[0].Artist;

		float lowest = candidates.Min(candidate => candidate.Score);
		float highest = candidates.Max(candidate => candidate.Score);
		float range = highest - lowest;
		float ability = Mathf.Clamp(label.scoutingAbility, 0f, 1f);
		float scoreInfluence = Mathf.Lerp(.25f, 5f, ability * ability);
		var weights = new float[candidates.Count];
		float totalWeight = 0f;
		for (int index = 0; index < candidates.Count; index++) {
			float relativeScore = range <= .000001f ? .5f : (candidates[index].Score - lowest) / range;
			weights[index] = 1f + relativeScore * scoreInfluence;
			totalWeight += weights[index];
		}

		ulong seed = StableDailyMarketHash($"{SimulationSeedBootstrap.RequestedSeed ?? 0UL}|{label.labelId}|{label.vacancyGeneration}|{label.scoutingAppointmentOrdinal}|{selectionDomain}|ScoutingSelectionV1");
		var random = new StableScoutingRandom(seed);
		float roll = random.Next01() * totalWeight;
		for (int index = 0; index < candidates.Count; index++) {
			roll -= weights[index];
			if (roll <= 0f) return candidates[index].Artist;
		}
		return candidates[^1].Artist;
	}

	private struct StableScoutingRandom {
		private ulong state;
		public StableScoutingRandom(ulong state) => this.state = state;
		public float Next01() {
			state += 0x9E3779B97F4A7C15UL;
			state = (state ^ (state >> 30)) * 0xBF58476D1CE4E5B9UL;
			state = (state ^ (state >> 27)) * 0x94D049BB133111EBUL;
			state ^= state >> 31;
			return (state >> 40) * (1f / 16777216f);
		}
	}
	
	private bool TrySignNewArtist(AILabel label, int year, LabelScoutingVacancyObservation observation = null) {
		// --major-signing-quota: checked before any candidate is read or drawn. Off: never true.
		if (MajorVolumeSwitches.SigningQuotaReached(label, year)) {
			if (observation != null) observation.FailureReason = "MajorSigningQuota";
			return false;
		}
		bool enabledSupply = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true;
		int discoveryPoolCount = 0;
		var candidates = enabledSupply
			? GetEnabledSupplyCandidates(label, year, out discoveryPoolCount)
			: ArtistManager.Instance.GetTopUnsignedTalent(20, label.preferredGenres.FirstOrDefault());
		if (observation != null) observation.EligibleCandidateCount = candidates.Count;
		if (observation != null && enabledSupply) observation.DiscoveryPoolCount = discoveryPoolCount;
		if (candidates.Count == 0) {
			if (observation != null) observation.FailureReason = "NoEligibleCandidate";
			if (IsLiveGenreMarket()) RecordNoEligibleCandidatePass(label.tier);
			return false;
		}
		
		int discoveryWindow = Mathf.Max(0, (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) - 1) / DiscoveryRefreshWindowWeeks;
		AILabel.SigningEvaluation signingEvaluation = label.EvaluateSigning(candidates, discoveryWindow);
		FreshProspectPreferenceDecision preference = SelectFreshProspectCandidate(label, signingEvaluation,
			ArtistPopulationLifecycle.Enabled && enabledSupply);
		var bestCandidate = preference.SelectedCandidate;
		if (observation != null) observation.BestCandidateScore = signingEvaluation.BestCandidateScore;
		if (observation != null && ArtistPopulationLifecycle.Enabled && enabledSupply) {
			observation.NeverSignedSlateCount = preference.NeverSignedSlateCount;
			observation.QualifyingNeverSignedCount = preference.QualifyingNeverSignedCount;
			observation.BestNeverSignedScore = preference.BestNeverSignedScore;
			observation.ThirdPlusPerformanceComebackCount = preference.ThirdPlusPerformanceComebackCount;
			observation.OverallBestContractSequence = preference.OverallBestContractSequence;
			observation.FreshPreferenceApplied = preference.FreshPreferenceApplied;
			observation.RepeatComebackDeferred = preference.RepeatComebackDeferred;
			observation.FreshPreferenceFallbackReason = preference.FallbackReason;
		}
		if (bestCandidate == null) {
			if (observation != null) observation.FailureReason = "CandidateScore";
			if (IsLiveGenreMarket()) RecordScoreRejection(label.tier);
			return false;
		}
		if (observation != null) observation.SigningAttempted = true;
		if (IsLiveGenreMarket()) RecordSigningAttempt(label.tier);
		if (SceneRecruitmentService.CanAccess(label, bestCandidate, ChartManager.Instance?.GetCurrentChartWeek() ?? 0) &&
			label.CanAffordToSign(label.CalculateManagerAdjustedAdvance(bestCandidate))) {
			float advance = label.SignArtist(bestCandidate, year);
			CompetitorManager.Instance?.RecordExpense(label, advance, LabelCashKind.ArtistAdvances);
			ArtistManager.SigningTransition transition = ArtistManager.Instance.SignArtist(bestCandidate, label.labelId, year);
			SceneRecruitmentService.RecordSigning(label, bestCandidate, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, year, "WeeklyMarket");
			MajorVolumeSwitches.NoteSigning(label, year);
			string signingKind = transition.IsReSigning ? "ReSigning" : "FirstSigning";
			WeeklySignings++;
			if (IsLiveGenreMarket()) RecordSigning(label.tier, bestCandidate, transition.IsReSigning);
			if (observation != null) {
				observation.SigningSucceeded = true;
				observation.SigningKind = signingKind;
				observation.FailureReason = observation.SigningKind;
			}
			if (debugMode) GD.Print($"SIGNING: {label.labelName} signs {bestCandidate.stageName} ({bestCandidate.primaryGenre})");
			return true;
		} else if (IsLiveGenreMarket()) {
			if (observation != null) observation.FailureReason = "ActualAdvanceUnaffordable";
			RecordAffordabilityRejection(label.tier);
		}
		return false;
	}

	private void FinalizeScoutingVacancyTelemetry(IEnumerable<AILabel> labels) {
		var observedLabelIds = new HashSet<string>(System.StringComparer.Ordinal);
		foreach (AILabel label in labels.Where(label => label != null)) {
			observedLabelIds.Add(label.labelId);
			if (!weeklyScoutingVacancyByLabelId.TryGetValue(label.labelId, out LabelScoutingVacancyObservation observation)) continue;
			// ChartManager retains closed labels for lookup and audit history, and their
			// operating target is retained with them. A closed label has no appetite, so
			// reporting its target as an unfilled slot invents demand that no longer
			// exists: at week 520 of the gated decade, 872 of 883 apparent vacancies were
			// held by defunct labels, and aggregating them is what made a market filling
			// 99% of its live targets read as roughly half staffed. The daily market has
			// always excluded them; only this telemetry did not.
			observation.IsActiveLabel = IsEligibleForEnabledScouting(label);
			observation.RosterSize = label.CurrentRosterSize;
			observation.UnusedRosterSlots = observation.IsActiveLabel ? Mathf.Max(0, label.maxRosterSize - observation.RosterSize) : 0;
			observation.UnusedOperatingRosterSlots = observation.IsActiveLabel ? Mathf.Max(0, label.OperatingRosterTarget - observation.RosterSize) : 0;
			observation.IsEmptyRoster = observation.RosterSize == 0;
			if (!observation.IsActiveLabel) observation.FailureReason = "InactiveLabel";
			observation.ConsecutiveVacancyWeeks = AdvanceConsecutiveAge(observation.UnusedOperatingRosterSlots > 0,
				consecutiveVacancyWeeksByLabelId.GetValueOrDefault(label.labelId));
			observation.ConsecutiveEmptyWeeks = AdvanceConsecutiveAge(observation.IsEmptyRoster,
				consecutiveEmptyWeeksByLabelId.GetValueOrDefault(label.labelId));
			consecutiveVacancyWeeksByLabelId[label.labelId] = observation.ConsecutiveVacancyWeeks;
			consecutiveEmptyWeeksByLabelId[label.labelId] = observation.ConsecutiveEmptyWeeks;
		}
		foreach (string labelId in consecutiveVacancyWeeksByLabelId.Keys.Where(id => !observedLabelIds.Contains(id)).ToArray()) {
			consecutiveVacancyWeeksByLabelId.Remove(labelId);
			consecutiveEmptyWeeksByLabelId.Remove(labelId);
		}
	}

	public IReadOnlyList<LabelScoutingVacancyObservation> GetWeeklyScoutingVacancyObservations() =>
		weeklyScoutingVacancyByLabelId.Values.OrderBy(observation => observation.LabelId, System.StringComparer.Ordinal).ToArray();

	/// <summary>Finalizes observational roster state at the chart-capture boundary.</summary>
	public void FinalizeScoutingVacancyTelemetryForCapture() {
		if (!ArtistPopulationLifecycle.Enabled || !GenreMarketV2.Enabled) return;
		EnsureScoutingVacancyTelemetrySnapshot();
		List<AILabel> labels = GetAllLabels();
		if (labels != null) FinalizeScoutingVacancyTelemetry(labels);
	}

	/// <summary>
	/// ChartAuditRunner can capture an initial chart snapshot before the first
	/// Friday scouting event. This is observational only: previewing never rolls
	/// RNG and candidate enumeration is intentionally not reached.
	/// </summary>
	public void EnsureScoutingVacancyTelemetrySnapshot() {
		if (!ArtistPopulationLifecycle.Enabled || !GenreMarketV2.Enabled || weeklyScoutingVacancyByLabelId.Count > 0) return;
		List<AILabel> labels = GetAllLabels();
		if (labels == null) return;
		foreach (AILabel label in labels) {
			AILabel.ScoutingGateEvaluation preview = label.PreviewScoutingGate(useOperatingRosterTarget: true);
			weeklyScoutingVacancyByLabelId[label.labelId] = CreateScoutingVacancyObservation(label, preview);
		}
	}

	public static int AdvanceConsecutiveAge(bool condition, int priorAge) => condition ? priorAge + 1 : 0;
	// A player-owned label never appears in the daily talent market: the player books
	// their own scouting trips and makes their own offers. No audit or calibration run
	// contains a player label, so this leaves those runs unchanged.
	public static bool IsEligibleForEnabledScouting(AILabel label) => label?.IsActive == true && !label.isPlayerOwned;
	public static int GetScoutingUrgencyAgeForWeek(bool hasRosterSpace, int priorAge) => hasRosterSpace ? priorAge + 1 : 0;
	public static float GetScoutingProbabilityFloorForPath(bool enabledLifecyclePath, int urgencyAge) {
		if (!enabledLifecyclePath || urgencyAge < ScoutingUrgencyThresholdWeeks) return 0f;
		return ScoutingUrgencyProbabilityFloor;
	}
	public static int FinalizeScoutingUrgencyAge(bool hasRosterSpace, bool signingSucceeded, int urgencyAge) =>
		hasRosterSpace ? urgencyAge : 0;

	public static string GetSigningKindForTelemetry(SimulatedArtist artist) => artist?.careerState == CareerState.Dropped
		? "SignedFreeAgent" : "SignedFirstTime";

	public readonly struct FreshProspectPreferenceDecision {
		public readonly SimulatedArtist SelectedCandidate;
		public readonly int NeverSignedSlateCount;
		public readonly int QualifyingNeverSignedCount;
		public readonly float? BestNeverSignedScore;
		public readonly int ThirdPlusPerformanceComebackCount;
		public readonly int? OverallBestContractSequence;
		public readonly bool FreshPreferenceApplied;
		public readonly bool RepeatComebackDeferred;
		public readonly string FallbackReason;
		public FreshProspectPreferenceDecision(SimulatedArtist selectedCandidate, int neverSignedSlateCount,
			int qualifyingNeverSignedCount, float? bestNeverSignedScore, int thirdPlusPerformanceComebackCount,
			int? overallBestContractSequence, bool freshPreferenceApplied, bool repeatComebackDeferred, string fallbackReason) {
			SelectedCandidate = selectedCandidate;
			NeverSignedSlateCount = neverSignedSlateCount;
			QualifyingNeverSignedCount = qualifyingNeverSignedCount;
			BestNeverSignedScore = bestNeverSignedScore;
			ThirdPlusPerformanceComebackCount = thirdPlusPerformanceComebackCount;
			OverallBestContractSequence = overallBestContractSequence;
			FreshPreferenceApplied = freshPreferenceApplied;
			RepeatComebackDeferred = repeatComebackDeferred;
			FallbackReason = fallbackReason;
		}
	}

	private static bool IsNeverSignedProspect(SimulatedArtist artist) => artist != null && artist.contractSequence == 0 && artist.careerState != CareerState.Dropped;
	private static bool IsThirdPlusPerformanceComeback(SimulatedArtist artist) => artist?.careerState == CareerState.Dropped &&
		artist.lastDropReason == ArtistDropReason.Performance && artist.contractSequence >= 2;

	/// <summary>
	/// Resolves the enabled-only finite fresh-prospect preference from one scored discovery slate.
	/// It consumes no RNG and never changes the score formula, threshold, or slate ordering.
	/// </summary>
	public static FreshProspectPreferenceDecision SelectFreshProspectCandidate(AILabel label, AILabel.SigningEvaluation evaluation,
		bool enabledFreshPreference) {
		SimulatedArtist overallBest = evaluation.HighestScoredCandidate;
		int neverSignedCount = evaluation.CandidateScores.Count(candidate => IsNeverSignedProspect(candidate.Artist));
		AILabel.SigningCandidateScore[] neverSigned = evaluation.CandidateScores.Where(candidate => IsNeverSignedProspect(candidate.Artist)).ToArray();
		float? bestNeverSignedScore = neverSigned.Length == 0 ? null : neverSigned.Max(candidate => candidate.Score);
		AILabel.SigningCandidateScore[] qualifyingNeverSigned = neverSigned.Where(candidate => candidate.Score >= .3f &&
			label.CanAffordToSign(label.CalculateAdvanceOffer(candidate.Artist))).ToArray();
		int thirdPlusCount = evaluation.CandidateScores.Count(candidate => IsThirdPlusPerformanceComeback(candidate.Artist));
		int? overallSequence = overallBest?.contractSequence;
		if (!enabledFreshPreference || evaluation.BestCandidate == null || !IsThirdPlusPerformanceComeback(evaluation.BestCandidate))
			return new FreshProspectPreferenceDecision(evaluation.BestCandidate, neverSignedCount, qualifyingNeverSigned.Length,
				bestNeverSignedScore, thirdPlusCount, overallSequence, false, false, "OverallBestNotGuarded");
		if (neverSigned.Length == 0)
			return new FreshProspectPreferenceDecision(evaluation.BestCandidate, 0, 0, null, thirdPlusCount, overallSequence,
				false, false, "NoNeverSignedInSlate");
		if (qualifyingNeverSigned.Length == 0) {
			bool passedScore = neverSigned.Any(candidate => candidate.Score >= .3f);
			return new FreshProspectPreferenceDecision(evaluation.BestCandidate, neverSignedCount, 0, bestNeverSignedScore,
				thirdPlusCount, overallSequence, false, false, passedScore ? "FreshAdvanceUnaffordable" : "NoQualifyingNeverSigned");
		}
		SimulatedArtist preferredFresh = qualifyingNeverSigned.OrderByDescending(candidate => candidate.Score).First().Artist;
		return new FreshProspectPreferenceDecision(preferredFresh, neverSignedCount, qualifyingNeverSigned.Length, bestNeverSignedScore,
			thirdPlusCount, overallSequence, true, true, "FreshPreferred");
	}

	internal static int GetDiscoverySlateSize(float scoutingAbility) => Mathf.Clamp(
		MinimumDiscoverySlateSize + Mathf.RoundToInt(Mathf.Clamp(scoutingAbility, 0f, 1f) *
		(MaximumDiscoverySlateSize - MinimumDiscoverySlateSize)), MinimumDiscoverySlateSize, MaximumDiscoverySlateSize);
	// FNV-1a over "{labelId}|{artistId}|{discoveryWindow}", hashed piecewise so the per-artist call allocates nothing.
	internal static ulong GetStableDiscoveryKey(string labelId, string artistId, int discoveryWindow) =>
		Fnv(Fnv(DiscoveryKeyPrefix(labelId), artistId), $"|{discoveryWindow}");
	private static ulong DiscoveryKeyPrefix(string labelId) => Fnv(Fnv(14695981039346656037UL, labelId), "|");
	private static ulong Fnv(ulong hash, string text) {
		foreach (char value in text ?? string.Empty) { hash ^= value; hash *= 1099511628211UL; }
		return hash;
	}
	// Region names are a handful of strings compared per unsigned artist per scouting call; normalise each once.
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> normalizedRegionNames = new(System.StringComparer.Ordinal);
	private static string NormalizeRegionName(string value) => normalizedRegionNames.GetOrAdd(value ?? string.Empty, v => new(v
		.Where(System.Char.IsLetterOrDigit).Select(System.Char.ToLowerInvariant).ToArray()));

	/// <summary>The first <paramref name="count"/> of <paramref name="pool"/> in ascending stable discovery key,
	/// ties kept in pool order: exactly <c>pool.OrderBy(key).Take(count)</c>, without sorting the whole pool.</summary>
	private static List<SimulatedArtist> TakeLowestDiscoveryKeys(List<SimulatedArtist> pool, string labelId, int discoveryWindow, int count) {
		if (count <= 0) return new List<SimulatedArtist>();
		var best = new List<(ulong Key, SimulatedArtist Artist)>(System.Math.Min(count, pool.Count) + 1);
		ulong prefix = DiscoveryKeyPrefix(labelId);
		string suffix = $"|{discoveryWindow}";
		foreach (SimulatedArtist artist in pool) {
			ulong key = Fnv(Fnv(prefix, artist.artistId), suffix);
			// Equal keys go after those already held, which arrived earlier: OrderBy's stability.
			if (best.Count == count && key >= best[^1].Key) continue;
			int lo = 0, hi = best.Count;
			while (lo < hi) { int mid = (lo + hi) >> 1; if (best[mid].Key <= key) lo = mid + 1; else hi = mid; }
			best.Insert(lo, (key, artist));
			if (best.Count > count) best.RemoveAt(best.Count - 1);
		}
		return best.ConvertAll(entry => entry.Artist);
	}
	private static bool IsInScoutingRegion(SimulatedArtist artist, MarketRegion region) => artist != null && region != null &&
		NormalizeRegionName(artist.homeRegion) == NormalizeRegionName(region.regionName);

	// Nominations share an immutable daily snapshot; ownership changes only in the
	// later commit pass. Filter eligibility and partition its lanes/regions once,
	// preserving snapshot order and every label's own discovery keys and scoring.
	private sealed class DailySupplyIndex {
		private readonly List<SimulatedArtist> all, fresh, experienced;
		private readonly Dictionary<(bool? Fresh, MarketRegion Region), List<SimulatedArtist>> regional = new();
		public DailySupplyIndex(List<SimulatedArtist> snapshot, int week, int year) {
			all = snapshot.Where(artist => !ArtistPopulationLifecycle.Enabled || ArtistManager.Instance.IsEligibleForPopulationSigning(artist, week))
				.Where(artist => GenreSupplyService.IsAvailableForNewSupply(artist.primaryGenre, year))
				.Where(artist => Instance?.IsHeldForPlayer(artist.artistId) != true).ToList();
			fresh = all.Where(IsFreshSupplyCandidate).ToList();
			experienced = all.Where(artist => !IsFreshSupplyCandidate(artist)).ToList();
		}
		public List<SimulatedArtist> Lane(bool? freshLane) => !freshLane.HasValue ? all : freshLane.Value ? fresh : experienced;
		public List<SimulatedArtist> Regional(bool? freshLane, MarketRegion region) {
			var key = (freshLane, region);
			if (!regional.TryGetValue(key, out var pool))
				regional.Add(key, pool = Lane(freshLane).Where(artist => IsInScoutingRegion(artist, region)).ToList());
			return pool;
		}
	}

	private static List<SimulatedArtist> GetEnabledSupplyCandidates(AILabel label, int year, out int discoveryPoolCount) =>
		GetEnabledSupplyCandidates(label, year, null, false, out discoveryPoolCount);

	internal static List<SimulatedArtist> SceneSupplyForProbe(AILabel label, int year, bool recovery,
		List<SimulatedArtist> snapshot, out int count) =>
		GetEnabledSupplyCandidates(label, year, (bool?)null, recovery, snapshot, out count);

	private static List<SimulatedArtist> GetEnabledSupplyCandidates(AILabel label, int year, bool freshLane, bool nationalFreshRecovery,
		out int discoveryPoolCount) => GetEnabledSupplyCandidates(label, year, (bool?)freshLane, nationalFreshRecovery, out discoveryPoolCount);
	private static List<SimulatedArtist> GetEnabledSupplyCandidates(AILabel label, int year, bool freshLane, bool nationalFreshRecovery,
		List<SimulatedArtist> supplySnapshot, out int discoveryPoolCount, DailySupplyIndex supplyIndex = null) =>
		GetEnabledSupplyCandidates(label, year, (bool?)freshLane, nationalFreshRecovery, supplySnapshot, out discoveryPoolCount, supplyIndex);

	private static List<SimulatedArtist> GetEnabledSupplyCandidates(AILabel label, int year, bool? freshLane, bool nationalFreshRecovery,
		out int discoveryPoolCount) => GetEnabledSupplyCandidates(label, year, freshLane, nationalFreshRecovery, null, out discoveryPoolCount);

	private static List<SimulatedArtist> GetEnabledSupplyCandidates(AILabel label, int year, bool? freshLane, bool nationalFreshRecovery,
		List<SimulatedArtist> supplySnapshot, out int discoveryPoolCount, DailySupplyIndex supplyIndex = null) {
		MarketRegion region = ChartManager.Instance?.GetRegionById(label.homeRegion);
		int currentWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		List<SimulatedArtist> eligible = supplyIndex?.Lane(freshLane) ?? (supplySnapshot ?? ArtistManager.Instance.GetUnsignedArtists())
			.Where(artist => !ArtistPopulationLifecycle.Enabled || ArtistManager.Instance.IsEligibleForPopulationSigning(artist, currentWeek))
			.Where(artist => GenreSupplyService.IsAvailableForNewSupply(artist.primaryGenre, year))
			.Where(artist => Instance?.IsHeldForPlayer(artist.artistId) != true)
			.ToList();
		if (supplyIndex == null && freshLane.HasValue) eligible = eligible.Where(artist => freshLane.Value
			? artist.contractSequence == 0 && artist.lastDropReason != ArtistDropReason.Performance
			: !(artist.contractSequence == 0 && artist.lastDropReason != ArtistDropReason.Performance)).ToList();
		int slateSize = GetDiscoverySlateSize(label.scoutingAbility);
		if (LocalScenes.Recruitment) {
			int window = Mathf.Max(0, currentWeek - 1) / DiscoveryRefreshWindowWeeks;
			// Recovery uses the same access and finite attention as the ordinary lane.
			return SceneRecruitmentService.Slate(label, eligible, currentWeek, window, slateSize, out discoveryPoolCount)
				.OrderByDescending(a => ScoutingPerception.PerceivedQuality(a, label, window) *
					GenreSupplyService.GetSupplyWeight(a.primaryGenre, label, a, region, year))
				.ThenBy(a => a.artistId, StringComparer.Ordinal).ToList();
		}
		List<SimulatedArtist> regional = supplyIndex?.Regional(freshLane, region) ?? eligible.Where(artist => IsInScoutingRegion(artist, region)).ToList();
		// A regional call now exhausts the available regional supply even when it
		// cannot fill the entire slate. National supply is a separate Recovery pass,
		// not an automatic replacement for a thin home market.
		List<SimulatedArtist> discoveryPool = nationalFreshRecovery ? eligible : regional;
		discoveryPoolCount = discoveryPool.Count;
		int discoveryWindow = Mathf.Max(0, currentWeek - 1) / DiscoveryRefreshWindowWeeks;
		return TakeLowestDiscoveryKeys(discoveryPool, label.labelId, discoveryWindow, nationalFreshRecovery ? slateSize * 4 : slateSize)
			// Fog the slate ranking too, else even fogged scoring only ever sees the truly-best acts.
			.OrderByDescending(artist => ScoutingPerception.PerceivedQuality(artist, label, discoveryWindow) *
				GenreSupplyService.GetSupplyWeight(artist.primaryGenre, label, artist, region, year))
			.ThenBy(artist => artist.artistId, System.StringComparer.Ordinal)
			.ToList();
	}
	
	/// <summary>--weekly-contract-ends: each deal is settled in the week it runs out.</summary>
	private void SettleContractsThisWeek(GameDate date) {
		List<AILabel> labels = GetAllLabels();
		if (labels == null) return;
		for (int i = 0; i < labels.Count; i++) {
			AILabel label = labels[i];
			if (!label.isPlayerOwned) ProcessContractExpirations(label, date);
		}
	}

	private void OnMonthChanged(GameDate date) {
		var labels = GetAllLabels();
		if (labels == null) return;
		if (date.month == 1) PrintFreeAgentYear(date.year - 1, ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		if (IsLiveGenreMarket()) ReconcileEnabledRosterLifecycle(labels, date.year);
		foreach (var label in labels) {
			// Renewals and drops on the player's roster are the player's calls.
			if (label.isPlayerOwned) continue;
			if (!ActPatience.WeeklyContractEnds) ProcessContractExpirations(label, date);
			if (!LabelCalendar.Enabled && GameRandom.Randf() < monthlyRosterReviewChance) ProcessRosterReview(label, date.year);
		}
	}
	
	/// <summary>
	/// A term matures on the clock or on delivery, whichever comes first. The week is
	/// authoritative wherever it was recorded, because a monthly review against a year
	/// boundary turned a one-year deal signed in November into a two-month one.
	/// </summary>
	internal static bool IsContractMatured(SimulatedArtist artist, int year, int currentWeek) {
		if (artist == null) return false;
		bool termMatured = artist.contractExpiresWeek > 0
			? currentWeek >= artist.contractExpiresWeek
			: artist.contractExpiresYear <= year;
		bool deliveryMatured = artist.contractSinglesObligation > 0 &&
			artist.contractReleases >= artist.contractSinglesObligation;
		return termMatured || deliveryMatured;
	}

	/// <summary>Observe-only: one row per matured AI contract (ContractExpiryDecision). Null unless the audit runner subscribes.</summary>
	public static event System.Action<ContractExpiryDecision> OnContractExpiry;
	internal static void RaiseContractExpiry(ContractExpiryDecision d) => OnContractExpiry?.Invoke(d);
	/// <summary>The player's desk hears how a matured AI contract ended ("renewed", "bidder", or "let-go"), after it ended:
	/// an act it has been watching, or one with regard for the label, may call first (SigningRealismBreakdown step 6).
	/// Reads only; nothing on the AI side waits on it. It sets a player hold only in a world with a player label.</summary>
	public static System.Action<AILabel, SimulatedArtist, string> ContractEndObserver;

	private void ProcessContractExpirations(AILabel label, GameDate date) {
		int year = date.year;
		int currentWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		List<SimulatedArtist> expiring = null;
		bool liveEvidence = RenewalLiveEvidence.Enabled;
		for (int i = 0; i < label.roster.Count; i++) {
			SimulatedArtist a = label.roster[i];
			if (!MajorVolumeSwitches.RetainsVeteran(a, currentWeek) &&
				(liveEvidence ? RenewalLiveEvidence.TermMatured(a, year, currentWeek) : IsContractMatured(a, year, currentWeek)))
				(expiring ??= new List<SimulatedArtist>()).Add(a);
		}
		if (expiring == null) return;
		foreach (var artist in expiring) {
			ContractExpiryDecision decision = OnContractExpiry == null ? null : ContractExpiryDecision.Before(label, artist, year, currentWeek);
			if (TrySignToStudioParentBidder(label, artist, date, currentWeek)) { decision?.Emit("bidder", false, false); ContractEndObserver?.Invoke(label, artist, "bidder"); continue; }
			bool wantToResign = ShouldResignArtist(label, artist);
			bool renew = HitActRenewalFinance.CanAfford(label, artist, wantToResign, date);
			decision?.Emit(renew ? "renewed" : wantToResign ? "unaffordable" : "not-wanted", wantToResign, renew);
			if (renew) {
				float newAdvance = label.CalculateAdvanceOffer(artist);
				// --cross-collateralized-renewal carries the old balance into the new deal (audit B7).
				artist.unrecoupedAdvance = CrossCollateralizedRenewal.RenewedBalance(artist.unrecoupedAdvance, newAdvance);
				artist.contractLength = label.CalculateContractLength(artist);
				artist.contractExpiresYear = year + artist.contractLength;
				artist.contractExpiresWeek = currentWeek + artist.contractLength * 52;
				artist.contractSinglesObligation = label.CalculateContractSinglesObligation(artist, year);
				artist.contractReleases = 0;
				RenewalEarnedOption.StartDeal(artist, currentWeek);
				artist.royaltyRate = label.CalculateRoyaltyRate(artist);
				CompetitorManager.Instance?.RecordExpense(label, newAdvance, LabelCashKind.ArtistAdvances);
				HitActRenewalFinance.RecordPaid(label, artist, newAdvance);
				artist.careerEvents.Add($"{year}: Re-signed with {label.labelName}");
				if (debugMode) GD.Print($"RE-SIGN: {label.labelName} re-signs {artist.stageName}");
			} else {
				TransitionDroppedArtist(label, artist, year, ArtistDropReason.ContractExpired);
				if (debugMode) GD.Print($"CONTRACT END: {artist.stageName} leaves {label.labelName}");
			}
			ContractEndObserver?.Invoke(label, artist, renew ? "renewed" : "let-go");
		}
	}
	
	/// <summary>
	/// --studio-parent-labels: a parent-backed studio label outbids the incumbent for a proven act at contract expiry
	/// (Warner and the Everly Brothers, 1960). The act leaves on an ordinary ContractExpired departure and signs the
	/// bidder's own term sheet with the parent's guarantee as its advance. False, with nothing changed, when no one bids.
	/// </summary>
	private bool TrySignToStudioParentBidder(AILabel label, SimulatedArtist artist, GameDate date, int currentWeek) {
		if (!StudioParentLabels.Enabled || ArtistManager.Instance == null) return false;
		// The same geographic access every signing needs (SceneRecruitmentService.RecordSigning asserts it).
		var (bidder, guarantee) = StudioParentLabels.SelectBidder(label, artist, date.year, GetAllLabels(),
			candidate => SceneRecruitmentService.CanAccess(candidate, artist, currentWeek));
		if (bidder == null) return false;
		TransitionDroppedArtist(label, artist, date.year, ArtistDropReason.ContractExpired);
		ContractTermSheet sheet = bidder.GenerateTermSheet(artist, date.year);
		var terms = new ContractTermSheet(Mathf.Max(sheet.Advance, guarantee), sheet.RoyaltyRate, sheet.TermYears,
			sheet.SinglesObligation, sheet.LabelOwnsPublishing, sheet.ArtistCreativeControl, sheet.NegotiationDifficulty,
			sheet.Manager, sheet.ManagerName, sheet.DemandSummary);
		StudioParentLabels.FundAcquisition(bidder, terms.Advance, "free-agent", date);
		float advance = bidder.SignArtist(artist, date.year, terms);
		CompetitorManager.Instance?.RecordExpense(bidder, advance, LabelCashKind.ArtistAdvances);
		ArtistManager.SigningTransition transition = ArtistManager.Instance.SignArtist(artist, bidder.labelId, date.year);
		SceneRecruitmentService.RecordSigning(bidder, artist, currentWeek, date.year, "StudioParentBid");
		WeeklySignings++; RecordSigning(bidder.tier, artist, transition.IsReSigning);
		bidder.parentBidYear = date.year;
		artist.careerEvents.Add($"{date.year}: Left {label.labelName} for {bidder.labelName}");
		return true;
	}

	private bool ShouldResignArtist(AILabel label, SimulatedArtist artist) {
		if (RenewalEligibilityFix.Enabled) {
			if (RenewalEligibilityFix.IsRejectedBeforeRenewal(artist)) return false;
			if (RenewalEligibilityFix.IsExplicitStar(artist.careerState)) return true;
		} else {
			if (artist.careerState >= CareerState.Star) return true;
		}
		// --hit-act-retention (§17x): any Top 40 under this contract earns the renewal. Off: never read.
		if (HitActCadence.RetentionEnabled && HitActCadence.ShouldRenew(artist)) return true;
		if (artist.careerState == CareerState.Rising && artist.momentum > 0.2f) return true;
		if (artist.careerState == CareerState.Established && artist.consecutiveFlops < 2) return true;
		if (artist.careerState == CareerState.Declining) return false;
		// Expiry review reads the same evidence as the probation window. Keyed on Top 40
		// alone it re-closed the route the window had just opened: an act promoted on
		// regional breakouts, or one still charting outside the Top 40, was refused
		// renewal at expiry regardless.
		//
		// The bar here is lower than the probation window on purpose. Declining to pick
		// up an option is not a firing: it ends as ContractExpired, carries no cooldown
		// and no exhaustion charge, and returns the act to the market intact. That is how
		// most 1960s acts actually left a label, and it is the non-punitive turnover this
		// model otherwise lacks. It is measured against sides delivered under THIS deal,
		// not lifetime releases.
		if (artist.careerState == CareerState.NewSigning && artist.contractReleases >= 2 &&
			artist.top40Hits == 0 && artist.contractChartedRecords == 0 && artist.contractRegionalBreakouts == 0 &&
			!artist.HasRecoupedCurrentContract() && !(RenewalLiveEvidence.Enabled && RenewalLiveEvidence.HasLiveEvidence(artist)) &&
			!(RenewalEarnedOption.Enabled && RenewalEarnedOption.DealNet(artist) > 0f)) return false;
		// --renewal-earned-option: renew on what the deal earned, not on a loyalty roll. Off: the roll.
		if (RenewalEarnedOption.Enabled) return RenewalEarnedOption.Renew(label, artist);
		return GameRandom.Randf() < label.artistLoyalty;
	}
	
	private void ProcessRosterReview(AILabel label, int year) {
		if (IsLiveGenreMarket()) ReconcileEnabledTerminalRosterMembers(label, year);
		var toReview = label.roster.Where(a => label.ShouldDropArtist(a)).ToList();
		foreach (var artist in toReview) {
			TransitionDroppedArtist(label, artist, year, ArtistDropReason.Performance);
			if (debugMode) GD.Print($"DROPPED: {label.labelName} drops {artist.stageName} (flops: {artist.consecutiveFlops})");
		}
	}
	
	public SimulatedArtist GetArtistForRelease(AILabel label) => label.GetArtistForRelease(TimeManager.Instance?.CurrentDate.year ?? 1960);
	
	public void RecordReleased(SimulatedArtist artist, string recordId, bool countsTowardContract = true) {
		artist.weeksSinceLastRelease = 0;
		artist.totalReleases++;
		if (countsTowardContract) artist.contractReleases++;
		artist.releaseHistory.Add(recordId);
	}
	
	public void RecordChartRunComplete(SimulatedArtist artist, RecordRuntimeData record) {
		if (artist == null || record == null) return;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		if (record.artistChartRunCompleted) {
			AILabel creditedLabel = GetLabelById(artist.labelId);
			// A record that charted arrives here with its commercial outcome already credited
			// by ArtistManager.OnRecordLeftChart. The critical and cultural reads still have to
			// happen -- they used to sit below this guard, which meant every charting record in
			// the simulation was invisible to the acclaim writer, the landmark rule and the
			// cultural ledger, and only records that NEVER CHARTED were ever read.
			RunCulturalReads(artist, record, creditedLabel, year);
			if (IsLiveGenreMarket() && artist.careerState == CareerState.Dropped)
				TransitionDroppedArtist(creditedLabel, artist, year, ArtistDropReason.Performance);
			return;
		}
		artist.UpdateAfterChartRun(AlbumScaleCareerMilestones.ActCareerPeak(record), record.weeksOnChart, record.totalUnitsSold,
			ArtistManager.CreditsCurrentContract(record, artist), record.regionalBreakoutCount,
			AlbumScaleCareerMilestones.PenalizesNeverCharted(record), record.baseRecord.recordId);
		record.artistChartRunCompleted = true;
		var label = GetLabelById(artist.labelId);
		RunCulturalReads(artist, record, label, year);
		if (IsLiveGenreMarket() && artist.careerState == CareerState.Dropped) {
			TransitionDroppedArtist(label, artist, year, ArtistDropReason.Performance);
			return;
		}
		if (label != null && label.ShouldDropArtist(artist)) {
			TransitionDroppedArtist(label, artist, year, ArtistDropReason.Performance);
		}
	}

	/// <summary>
	/// The critical and cultural read of a finished chart run, taken exactly once per record
	/// whichever completion path got here first. Touches the artist's acclaim field and the
	/// industry ledger; it moves no units, no advance and no chart point.
	/// </summary>
	private static void RunCulturalReads(SimulatedArtist artist, RecordRuntimeData record, AILabel label, int year) {
		if (record.culturalRunCompleted) return;
		record.culturalRunCompleted = true;
		ArtistCriticalAcclaimService.OnChartRunComplete(artist, record, label);
		ArtistEvolutionService.OnChartRunComplete(artist, AlbumScaleCareerMilestones.CareerPeak(record),
			record.baseRecord?.album?.albumFormat == AlbumFormat.Concept);
		// Albums route through the landmark rule; singles route through the breakthrough-hit
		// rule. Both end up in the same ledger, because an act can be moved by either.
		AlbumLegitimacyService.OnAlbumChartRunComplete(artist, record, label, year);
		CulturalMemoryService.OnChartRunComplete(artist, record, label, year);
		// Publishing & Cover-Song Phase 4/5: feed the finished run back into the song (memory,
		// familiarity, top-40 -> coverable) and accrue writer-member chart credits. No RNG, no economy.
		CompositionCatalogService.OnRecordChartRunComplete(record, year);
	}

	private static bool IsLiveGenreMarket() => GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true;

	/// <summary>
	/// Idempotent live-tick reconciliation used after chart processing as well as
	/// at the normal weekly boundary. It performs no random draws.
	/// </summary>
	public void ReconcileEnabledLifecycleForCurrentWeek() {
		if (!IsLiveGenreMarket()) return;
		var labels = GetAllLabels();
		if (labels != null) ReconcileEnabledRosterLifecycle(labels, TimeManager.Instance?.CurrentDate.year ?? 1960);
	}

	public RosterLifecycleFlow GetWeeklyLifecycleFlow(LabelTier tier) =>
		weeklyLifecycleFlowByTier.TryGetValue(tier, out RosterLifecycleFlow flow) ? flow : default;
	public RosterLifecycleFlow GetAggregateWeeklyLifecycleFlow() =>
		weeklyLifecycleFlowByTier.Values.Aggregate(default(RosterLifecycleFlow), RosterLifecycleFlow.Combine);

	private void RecordSigning(LabelTier tier, SimulatedArtist artist, bool reSigningDroppedArtist) {
		RosterLifecycleFlow current = GetWeeklyLifecycleFlow(tier);
		int uniqueReSignings = current.UniqueReSignings;
		string artistId = artist?.artistId;
		int currentWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (reSigningDroppedArtist && uniquelyResignedArtistIds.Add(artistId)) uniqueReSignings++;
		if (reSigningDroppedArtist) lastReSignWeekByArtistId[artistId] = currentWeek;
		bool recentPerformanceReSigning = reSigningDroppedArtist && artist?.lastDropReason == ArtistDropReason.Performance &&
			artist.lastPerformanceDropWeek >= 0 && currentWeek - artist.lastPerformanceDropWeek < ArtistManager.PerformanceDropCooldownWeeks;
		weeklyLifecycleFlowByTier[tier] = new RosterLifecycleFlow(current.DropsToPool,
			current.FirstTimeSignings + (reSigningDroppedArtist ? 0 : 1), current.ReSignings + (reSigningDroppedArtist ? 1 : 0),
			uniqueReSignings, current.ShortWindowRedrops, current.ScoutingGatePasses, current.SigningAttempts,
			current.CandidateRejections, current.AffordabilityRejections, current.PerformanceDrops, current.OtherDepartures,
			current.RecentPerformanceReSignings + (recentPerformanceReSigning ? 1 : 0), current.PrematureProbationDrops,
			current.NoEligibleCandidatePasses, current.ScoreRejections);
	}

	private void RecordSigningAttempt(LabelTier tier) => UpdateFlow(tier, flow => new RosterLifecycleFlow(flow.DropsToPool,
		flow.FirstTimeSignings, flow.ReSignings, flow.UniqueReSignings, flow.ShortWindowRedrops, flow.ScoutingGatePasses,
		flow.SigningAttempts + 1, flow.CandidateRejections, flow.AffordabilityRejections, flow.PerformanceDrops, flow.OtherDepartures,
		flow.RecentPerformanceReSignings, flow.PrematureProbationDrops, flow.NoEligibleCandidatePasses, flow.ScoreRejections));
	private void RecordNoEligibleCandidatePass(LabelTier tier) => UpdateFlow(tier, flow => new RosterLifecycleFlow(flow.DropsToPool,
		flow.FirstTimeSignings, flow.ReSignings, flow.UniqueReSignings, flow.ShortWindowRedrops, flow.ScoutingGatePasses,
		flow.SigningAttempts, flow.CandidateRejections + 1, flow.AffordabilityRejections, flow.PerformanceDrops, flow.OtherDepartures,
		flow.RecentPerformanceReSignings, flow.PrematureProbationDrops, flow.NoEligibleCandidatePasses + 1, flow.ScoreRejections));
	private void RecordScoreRejection(LabelTier tier) => UpdateFlow(tier, flow => new RosterLifecycleFlow(flow.DropsToPool,
		flow.FirstTimeSignings, flow.ReSignings, flow.UniqueReSignings, flow.ShortWindowRedrops, flow.ScoutingGatePasses,
		flow.SigningAttempts, flow.CandidateRejections + 1, flow.AffordabilityRejections, flow.PerformanceDrops, flow.OtherDepartures,
		flow.RecentPerformanceReSignings, flow.PrematureProbationDrops, flow.NoEligibleCandidatePasses, flow.ScoreRejections + 1));
	private void RecordAffordabilityRejection(LabelTier tier) => UpdateFlow(tier, flow => new RosterLifecycleFlow(flow.DropsToPool,
		flow.FirstTimeSignings, flow.ReSignings, flow.UniqueReSignings, flow.ShortWindowRedrops, flow.ScoutingGatePasses,
		flow.SigningAttempts, flow.CandidateRejections, flow.AffordabilityRejections + 1, flow.PerformanceDrops, flow.OtherDepartures,
		flow.RecentPerformanceReSignings, flow.PrematureProbationDrops, flow.NoEligibleCandidatePasses, flow.ScoreRejections));
	private void UpdateFlow(LabelTier tier, System.Func<RosterLifecycleFlow, RosterLifecycleFlow> update) =>
		weeklyLifecycleFlowByTier[tier] = update(GetWeeklyLifecycleFlow(tier));

	private void TransitionDroppedArtist(AILabel label, SimulatedArtist artist, int year, ArtistDropReason reason) {
		if (IsLiveGenreMarket()) {
			bool prematureProbationDrop = ArtistPopulationLifecycle.Enabled && reason == ArtistDropReason.Performance &&
				artist?.careerState == CareerState.NewSigning && artist.contractConsecutiveFlops < 2;
			if (ArtistManager.Instance?.DropArtist(artist, year, label, reason) == true && label != null) {
				RosterLifecycleFlow current = GetWeeklyLifecycleFlow(label.tier);
				int currentWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
				int shortWindowRedrops = current.ShortWindowRedrops;
				if (!string.IsNullOrEmpty(artist.artistId) && lastReSignWeekByArtistId.TryGetValue(artist.artistId, out int reSignWeek) &&
					currentWeek >= reSignWeek && currentWeek - reSignWeek <= ShortWindowRedropWeeks) shortWindowRedrops++;
				weeklyLifecycleFlowByTier[label.tier] = new RosterLifecycleFlow(current.DropsToPool + 1,
					current.FirstTimeSignings, current.ReSignings, current.UniqueReSignings, shortWindowRedrops,
					current.ScoutingGatePasses, current.SigningAttempts, current.CandidateRejections, current.AffordabilityRejections,
					current.PerformanceDrops + (reason == ArtistDropReason.Performance ? 1 : 0),
					current.OtherDepartures + (reason == ArtistDropReason.Performance ? 0 : 1), current.RecentPerformanceReSignings,
					current.PrematureProbationDrops + (prematureProbationDrop ? 1 : 0),
					current.NoEligibleCandidatePasses, current.ScoreRejections);
			}
		} else {
			label?.DropArtist(artist, year, reason.ToString());
			ArtistManager.Instance?.DropArtist(artist, year);
		}
	}

	/// <summary>
	/// Label shutdown is an enabled lifecycle departure, not a performance
	/// failure. Route it through the atomic owner/pool seam so an artist cannot
	/// inherit an earlier performance cooldown and closure flow stays auditable.
	/// </summary>
	public void HandleLabelClosure(AILabel label, SimulatedArtist artist, int year) =>
		TransitionDroppedArtist(label, artist, year, ArtistDropReason.LabelClosure);

	/// <summary>--midtier-distress-cuts: a failing firm lets an act go to save money, not as a judgement on its records.</summary>
	public void HandleDistressRelease(AILabel label, SimulatedArtist artist, int year) =>
		TransitionDroppedArtist(label, artist, year, ArtistDropReason.Financial);

	private void ReconcileEnabledRosterLifecycle(IEnumerable<AILabel> labels, int year) {
		// Fast-path read-only check: avoid sorting labels and allocating ownership dictionaries when clean.
		var seen = new HashSet<SimulatedArtist>();
		bool needsFix = false;
		foreach (AILabel label in labels) {
			if (label?.roster == null) continue;
			string lid = label.labelId;
			for (int i = 0; i < label.roster.Count; i++) {
				SimulatedArtist artist = label.roster[i];
				if (artist == null) continue;
				if (GenreSupplyService.IsTerminalCareerState(artist.careerState) ||
					!string.Equals(artist.labelId, lid, System.StringComparison.Ordinal) ||
					!seen.Add(artist)) {
					needsFix = true;
					break;
				}
			}
			if (needsFix) break;
		}
		if (!needsFix) {
			ArtistManager.Instance?.ReconcileEnabledUnsignedPool();
			return;
		}
		AILabel[] allLabels = labels.Where(label => label != null).OrderBy(label => label.labelId, System.StringComparer.Ordinal).ToArray();
		foreach (AILabel label in allLabels) ReconcileEnabledTerminalRosterMembers(label, year);
		var memberships = new Dictionary<SimulatedArtist, List<AILabel>>();
		foreach (AILabel label in allLabels) {
			foreach (SimulatedArtist artist in label.roster.Where(artist => artist != null).Distinct().ToArray()) {
				if (!memberships.TryGetValue(artist, out List<AILabel> owners)) memberships[artist] = owners = new List<AILabel>();
				owners.Add(label);
			}
		}
		// Every artist leaves every roster it is on and rejoins only its owner's, in membership order. Done artist by
		// artist that was a RemoveAll per roster per artist plus a linear owner search: quadratic in roster size. Each
		// roster ends as its null slots followed by the artists it owns in membership order, so build that directly.
		var ownerById = new Dictionary<string, AILabel>(System.StringComparer.Ordinal);
		foreach (AILabel label in allLabels) if (label.labelId != null) ownerById.TryAdd(label.labelId, label);
		var owned = new Dictionary<AILabel, List<SimulatedArtist>>();
		foreach (SimulatedArtist artist in memberships.Keys) {
			AILabel owner = !string.IsNullOrEmpty(artist.labelId) ? ownerById.GetValueOrDefault(artist.labelId) : null;
			if (owner == null) continue;
			if (!owned.TryGetValue(owner, out var list)) owned[owner] = list = new List<SimulatedArtist>();
			list.Add(artist);
		}
		foreach (AILabel label in allLabels) label.roster.RemoveAll(candidate => candidate != null && memberships.ContainsKey(candidate));
		foreach ((AILabel owner, List<SimulatedArtist> artists) in owned) owner.roster.AddRange(artists);
		ArtistManager.Instance?.ReconcileEnabledUnsignedPool();
	}

	private void ReconcileEnabledTerminalRosterMembers(AILabel label, int year) {
		if (label?.roster == null) return;
		foreach (SimulatedArtist artist in label.roster.Where(artist => artist != null &&
			GenreSupplyService.IsTerminalCareerState(artist.careerState)).ToList()) {
			if (artist.careerState == CareerState.Dropped) {
				TransitionDroppedArtist(label, artist, year, ArtistDropReason.LifecycleReconciliation);
			} else {
				label.roster.RemoveAll(candidate => candidate == artist);
				if (artist.labelId == label.labelId) artist.labelId = null;
			}
		}
	}
	
	private List<AILabel> GetAllLabels() => ChartManager.Instance?.GetAllLabels();
	private AILabel GetLabelById(string labelId) => ChartManager.Instance?.GetLabelById(labelId);

	// ========================================================================
	// FULL-WORLD SAVE -- cross-week scouting/re-sign state (keyed by artist/label id; no relink needed). Weekly
	// and daily telemetry, and the static label-buzz cache, are transient and recomputed, so they are not saved.
	// ========================================================================

	/// <summary>Snapshots the durable scouting/re-sign caches into the world save.</summary>
	public void CaptureCaches(WorldSaveData w) {
		w.Roster = new RosterSaveData {
			UniquelyResignedArtistIds = uniquelyResignedArtistIds.ToList(),
			LastReSignWeekByArtistId = new Dictionary<string, int>(lastReSignWeekByArtistId),
			ConsecutiveVacancyWeeksByLabelId = new Dictionary<string, int>(consecutiveVacancyWeeksByLabelId),
			ConsecutiveEmptyWeeksByLabelId = new Dictionary<string, int>(consecutiveEmptyWeeksByLabelId),
			ServiceDeficitAgeByLabelId = new Dictionary<string, int>(serviceDeficitAgeByLabelId)
		};
	}

	/// <summary>Rehydrates the scouting/re-sign caches in place.</summary>
	public void RehydrateCaches(WorldSaveData w) {
		RosterSaveData r = w.Roster;
		if (r == null) return;
		uniquelyResignedArtistIds.Clear();
		foreach (string id in r.UniquelyResignedArtistIds ?? new List<string>()) if (id != null) uniquelyResignedArtistIds.Add(id);
		CopyInto(lastReSignWeekByArtistId, r.LastReSignWeekByArtistId);
		CopyInto(consecutiveVacancyWeeksByLabelId, r.ConsecutiveVacancyWeeksByLabelId);
		CopyInto(consecutiveEmptyWeeksByLabelId, r.ConsecutiveEmptyWeeksByLabelId);
		CopyInto(serviceDeficitAgeByLabelId, r.ServiceDeficitAgeByLabelId);
	}

	private static void CopyInto(Dictionary<string, int> target, Dictionary<string, int> source) {
		target.Clear();
		foreach (var kv in source ?? new Dictionary<string, int>()) target[kv.Key] = kv.Value;
	}
	
	private void PrintRosterStats(List<AILabel> labels) {
		GD.Print("=== ROSTER STATS ===");
		int totalArtists = labels.Sum(l => l.roster.Count);
		int totalCapacity = labels.Sum(l => l.maxRosterSize);
		GD.Print($"Total Artists Signed: {totalArtists} / {totalCapacity} capacity ({100f * totalArtists / totalCapacity:F1}%)");
		
		var byTier = labels.GroupBy(l => l.tier);
		foreach (var group in byTier) {
			int signed = group.Sum(l => l.roster.Count);
			int capacity = group.Sum(l => l.maxRosterSize);
			GD.Print($"  {group.Key}: {signed} / {capacity}");
		}
	}
	
	public void DebugPrintRosterStats() {
		var labels = GetAllLabels();
		if (labels != null) PrintRosterStats(labels);
	}
}
