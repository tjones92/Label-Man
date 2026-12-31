// Scripts/Systems/ChartManager.cs

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class ChartManager : Node {
	public static ChartManager Instance { get; private set; }

	[ExportGroup("Configuration")]
	[Export] private MarketRegion[] allRegions;
	[Export] private int chartSize = 100;
	[Export] private int targetActiveRecords = 500;
	[Export] private int prewarmWeeks = 8;
	[Export] private bool marketSeasonalityEnabled = true;
	// NOTE (player slice): chart_manager.tscn OVERRIDES both of these to true so the
	// game is playable when launched with no command-line flags -- the player-facing
	// desk scouts the unsigned talent market, which only exists on the enabled
	// lifecycle path. These field defaults stay false; the scene is the override.
	//
	// Before the next headless run: either pass the flags explicitly (every documented
	// run command already does, and an explicit flag still wins over the scene default),
	// or set genreMarketV2Enabled/artistPopulationLifecycleEnabled back to false on the
	// ChartManager node in chart_manager.tscn. The one case the override silently
	// changes is a headless run that passes NEITHER --enable-* nor --disable-*: that
	// run used to be the disabled path and is now the enabled one.
	[Export] private bool genreMarketV2Enabled = false;
	[Export] private bool artistPopulationLifecycleEnabled = false;
	[Export] private bool artistEvolutionEnabled = false;
	[Export] private bool artistRecognitionEnabled = false;
	[Export] private bool managersEnabled = false;
	[Export] private bool seedStarCanopyEnabled = false;
	[Export] private bool openingCareersEnabled = false;
	// Regional audience 3b (SimTools/RegionalAudienceDesign.md). Off until its short check passes.
	[Export] private bool localLifecycleClockEnabled = false;
	// Regional audience 3c. Off until its short check passes.
	[Export] private bool localRadioFatigueEnabled = false;
	// Regional audience 3g (hometown audience).
	[Export] private bool hometownAudienceEnabled = false;
	// Regional sync 5d and 5a-5c (SimTools/RegionalSyncDesign.md). Off until their short checks pass.
	[Export] private bool localSignalsReadDemandEnabled = false;
	[Export] private bool regionalArrivalEnabled = false;
	// Media atmosphere (SimTools/MediaAtmosphereDirective.md): observe mode books rival acts onto TV and prints the
	// listings; it writes nothing the economy reads. --disable-media-atmosphere turns it off.
	[Export] private bool mediaAtmosphereObserve = true;
	// Band-member simulation (SimTools/BandMemberSimulationDirective.md). Cowriting credits and member axes are
	// economy-inert (proved by probe hash); roster-scoped churn touches only the player's own acts. World-scope
	// churn is on by default since Phase 4's A/B and the 4d2 window passed (author, 2026-10-08); it overrides the
	// roster switch. --enable-lineup-churn=roster or --disable-lineup-churn narrow it from the command line.
	[Export] private bool cowritingEnabled = false;
	[Export] private bool memberAxesEnabled = false;
	[Export] private bool rosterLineupChurnEnabled = false;
	[Export] private bool worldLineupChurnEnabled = false;
	// The world phases after Phase 4 (directive §14): wealth, road fatigue, team writing, growth, the Polar deriver's
	// member axes, identity on people. Each also has --enable-X / --disable-X on the command line.
	[Export] private bool memberWealthEnabled = false;
	[Export] private bool roadFatigueEnabled = false;
	[Export] private bool teamWritingEnabled = false;
	[Export] private bool musicianGrowthEnabled = false;
	[Export] private bool polarMemberAxesEnabled = false;
	[Export] private bool memberIdentityEnabled = false;
	// §16 life exits: busts, walkouts, breakdowns, injuries, day jobs, family, school, church, session work.
	[Export] private bool lifeExitsEnabled = false;

	[ExportGroup("AI Labels")]
	private List<AILabel> aiLabels;

	[ExportGroup("Genre Momentum Settings")]
	[Export] private float momentumDecayRate = 0.9f;
	[Export] private float momentumInfluence = 0.3f;
	public float GenreMomentumInfluence => momentumInfluence;
	public bool IsGenreMarketV2Live => GenreMarketV2.Enabled && currentChartWeek > 0;
	[Export] private float chartPositionWeight = 0.01f;
	[Export] private float salesWeight = 0.00001f;

	[ExportGroup("Debug")]
	[Export] private bool debugMode = false;

	public RecordRuntimeData GetRecordRuntimeData(string recordId) {
		return recordById.TryGetValue(recordId ?? string.Empty, out RecordRuntimeData record) ? record : null;
	}

	// Runtime state
	private int currentChartWeek;   // read via GetCurrentChartWeek(); the full-world load restores it below
	/// <summary>Restores the chart-week counter from a save (in place). Part of the full-world rehydrate.</summary>
	public void RestoreChartWeek(int week) => currentChartWeek = week;

	// The Saturday that closes the currently-displayed chart week. Billboard-style: the chart is computed at the
	// Friday day-end (OnWeekEnded), but it is dated to the week-ending Saturday and stays fixed until the next
	// weekly recompute -- so the "for week ending" header never ticks day-to-day.
	private GameDate chartWeekEndingDate;
	public GameDate ChartWeekEndingDate => chartWeekEndingDate;
	/// <summary>Restores the displayed week-ending date from a save (in place).</summary>
	public void RestoreChartWeekEndingDate(GameDate date) => chartWeekEndingDate = date;
	private bool canonicalLiveIdentitiesApplied;
	private Zeitgeist baseZeitgeist;
	private Dictionary<Genre, float> genreMomentum;
	private List<RecordRuntimeData> allRecords = new List<RecordRuntimeData>();
	private readonly Dictionary<string, RecordRuntimeData> recordById = new(StringComparer.Ordinal);
	private List<RecordRuntimeData> currentChart = new List<RecordRuntimeData>();
	private List<RecordRuntimeData> currentAlbumChart = new List<RecordRuntimeData>();
	// The reporter-station panel (radio design docs a/b/f). Owned here, run inline in SimulateWeek
	// like ChartSimulator. Phase 1: built and aged by era events but INERT -- its output does not
	// reach radioPlay until the Phase-2 aggregation. Uses its own RNG (never the global GD stream)
	// so standing it up cannot perturb the seeded simulation.
	private StationNetwork stationNetwork;
	// The payola ledger (radio doc d). Player-facing; AI labels don't use it, so it is inert in
	// headless audits (no arrangements -> ActivePayola returns 0 -> candidacy unchanged).
	private PayolaLedger payolaLedger;
	// Salt so the station RNG is a distinct-but-reproducible stream off the audit seed.
	private const ulong StationSeedSalt = 0x5241_4449_4F2AUL; // "RADIO*"
	private const ulong PayolaSeedSalt = 0x5041_594F_4C41UL;  // "PAYOLA"
	private const int BubblingUnderSize = 15;
	// Weekly persistence of regional airplay. Hold is what survives from last week before the pull
	// toward the current national target; together they set how fast a record leaves rotation once
	// its heat collapses. Load-bearing only since airplay reached the chart ranking.
	private const float RegionalRadioHold = 0.92f;
	private const float RegionalRadioLerp = 0.15f;
	// Reporters ARE the survey panel; the tail carries reach (radio design doc a 3.5). radioPlay is
	// Lerp(tail, reporter, REPORTER_PANEL_WEIGHT). Held at 0 through the Phase-2a plumbing swap so
	// radioPlay == tail == the former formula (byte-identical); raised in Phase 2b once the reporter
	// playlists are proven and the economic effect can be measured against the V3.1 baseline.
	private const float REPORTER_PANEL_WEIGHT = 0.13f;
	private const int NeverChartedHorizonWeeks = 5;
	private const int NeverChartedMaximumAgeWeeks = 18;
	private const int ChartedRelevanceHorizonWeeks = 8;
	private const int RetirementSalesFloor = 50;
	private readonly Dictionary<string, float> regionalDemandScaleById = new(StringComparer.Ordinal);
	// --advance-orders-sell-through: each region's singles sell-through in its last clearing (saved). Empty when off.
	private readonly Dictionary<string, float> regionalSingleSellThrough = new(StringComparer.Ordinal);
	public float RegionalSingleSellThrough(string regionId) =>
		regionId != null && regionalSingleSellThrough.TryGetValue(regionId, out float rate) ? rate : AdvanceOrderSellThrough.Fallback;
	[ExportGroup("Album Catalog")]
	[Export] private int albumCatalogSalesFloor = 10;
	[Export] private int albumNeverChartedToleranceWeeks = 26;
	[Export] private int albumChartedToleranceWeeks = 52;
	private const float RetirementRegionRadioCap = 0.05f;
	private Dictionary<RecordRuntimeData, int> bubblingUnderPositions = new Dictionary<RecordRuntimeData, int>();
	private Dictionary<RecordRuntimeData, int> albumBubblingUnderPositions = new Dictionary<RecordRuntimeData, int>();
	private readonly Dictionary<string, AlbumTrack> retiredTrackArchive = new();
	[Export(PropertyHint.Range, "0,1,0.01")] private float compStalenessFactor = 0.70f;
	private readonly Dictionary<string, int> compUseCountByRecordId = new();
	private Dictionary<RecordRuntimeData, float> previousChartPoints = new Dictionary<RecordRuntimeData, float>();
	private Dictionary<string, AILabel> labelLookup = new Dictionary<string, AILabel>();
	private const float WeeklyRegionalPurchaseCapacityMultiplier = 1.34f;
	// Album title intents substantially overlap because each title is evaluated
	// against the same format buyer pool. Convert their summed serviceable intent
	// into one market-wide format opportunity before common regional clearing.
	private const float AlbumIntentOverlapPressure = 2f;
	// LP-RATIO RECALIBRATION (2026-08). The album channel capacity (= baseCapacity x these shares x
	// era) now SETS album unit share, because album intent saturates it. Sized to the author's LP:45
	// unit targets: album/single ratio ~0.43 at 1960 (LP 30%) rising to ~1.22 at 1969 (LP 55%), read
	// against GetAlbumDemandEraProgress (rise 1957->1972, so era ~0.20 at 1960, ~0.80 at 1969).
	// Album unit share ~= share/(1+share) once demand saturates the channel.
	// CONVEX RESHAPE (2026-08): the former linear form (0.17 + 1.30 x era) nailed the 1960/1967/1969 LP
	// anchors but ran the mid-decade ~6 pts hot (1963 40.8 vs 35, 1965 46.3 vs 40) -- the LP:45 target
	// curve dips below the endpoint chord in the middle, which a straight line cannot follow. Refit as a
	// convex quadratic in era: least-squares through the author LP anchors 30/35/40/50/55 at 60/63/65/
	// 67/69, each mapped to share = LP/(1-LP). Vertex at era ~0.15 (below the 0.20 floor), so monotone
	// increasing across the in-sim range [0.20,0.80]. Realized LP now ~29.7/35.1/41.4/48.5/55.5.
	private const float AlbumChannelShareEraC0 = 0.46136f;   // era^0
	private const float AlbumChannelShareEraC1 = -0.58405f;  // era^1
	private const float AlbumChannelShareEraC2 = 1.95531f;   // era^2
	// A donor contributes only portable purchase opportunity left idle by its own
	// local market.  These bounds deliberately prevent the region graph from
	// becoming a disguised national pool.
	private const float SpilloverMaximumExportShare = 0.75f;
	private const float SpilloverMaximumImportShare = 0.15f;
	// The breakout score at which a record enters LocalTraction and, with it, the
	// self-reinforcing discovery basin (ApplyBreakoutDiscovery adds awareness and radio
	// that feed back into evidence). Below this a record neither collapses (that floor is
	// 0.18) nor climbs — it stalls. Offer-attempt telemetry showed a large Independent/
	// Boutique/Small population peaking in the resulting 0.18-0.24 limbo and signing at
	// only ~35% against ~84% just above it, which is where the decade's charting breadth
	// was being lost. Lowered 0.24 -> 0.20 to admit the upper part of that band to the
	// discovery ramp while leaving the 0.18 collapse floor intact. Incumbents sit at the
	// 0.40 RegionalBreakout stage with their discovery gains already capped, so the relief
	// is confined to the tail. regionalBreakoutDealThreshold in CompetitorManager tracks
	// this value.
	private const float LocalTractionActivationScore = 0.20f;
	private readonly List<MarketClearingRegionalSummary> lastMarketClearingSummaries = new();
	private readonly List<MarketSpilloverTransfer> lastMarketSpilloverTransfers = new();
	private CompletedWeekSettlement lastCompletedWeekSettlement;

	public sealed class MarketClearingRegionalSummary {
		public string RegionId;
		public int ActiveIntentCount, BasePurchaseCapacity, AlbumChannelCapacity, PurchaseCapacity, ClearedSingleUnits, ClearedAlbumUnits, PhysicalBackorders, MarketDisplacedDemand;
		public int SingleFormatBudget, AlbumFormatBudget;
		// LP screen: snapshots before its dedicated post-allocation addition. No serialized world state.
		public int LegacyAlbumChannelCapacity, LegacyPurchaseCapacity, SingleBeforeLpAddition, AddedAlbumCapacity, AddedAlbumCleared;
		public int LocalClearedSingleUnits, LocalClearedAlbumUnits;
		public int LocalClearedUnits, UnusedAfterLocal, ExportBudget, ExportedCapacity, ImportLimit, ImportedCapacity, SpilloverClearedUnits;
		public float RawSingleDemand, RawAlbumDemand, ServiceableSingleIntent, ServiceableAlbumIntent, EffectiveAlbumIntent, AlbumOverlapPressure;
		public int InventoryViolationCount, AllocationViolationCount, ReconciliationDelta;
		public int ClearedTotalUnits => ClearedSingleUnits + ClearedAlbumUnits;
		public int ServiceableTotalIntent => Mathf.RoundToInt(ServiceableSingleIntent + ServiceableAlbumIntent);
	}
	public sealed class MarketSpilloverTransfer {
		public string DonorRegionId;
		public string RecipientRegionId;
		public int DonorUnusedLocal, DonorExportBudget, RecipientResidualDemand, RecipientImportLimit, TransferredCapacity;
		public int ClearedSingleUnits, ClearedAlbumUnits, EdgeViolationCount, ReconciliationDelta;
	}
	public sealed class CompletedWeekSettlement {
		public int SettlementId;
		public GameDate Date;
		public IReadOnlyList<CompletedWeekSettlementEntry> Entries;
		public bool IsBooked;
		public bool IsAuditAcknowledged;
		public int TotalUnits => Entries?.Sum(entry => entry.Units) ?? 0;

		// Booking filtered the whole frozen entry list once per label and retirement scanned
		// it once per retired record: 1,496 labels x 17,030 entries a week by 1969, roughly six
		// billion string comparisons across the decade. Both indexes are built once per frozen
		// entry list on first use. Each label's list keeps source order, so per-label iteration
		// -- and therefore the order revenue floats accumulate in -- is unchanged.
		private static readonly CompletedWeekSettlementEntry[] NoEntries = Array.Empty<CompletedWeekSettlementEntry>();
		private IReadOnlyList<CompletedWeekSettlementEntry> indexedEntries;
		private Dictionary<string, List<CompletedWeekSettlementEntry>> entriesByLabelId;
		private Dictionary<string, CompletedWeekSettlementEntry> entryByRecordId;

		public IReadOnlyList<CompletedWeekSettlementEntry> EntriesForLabel(string labelId) {
			EnsureIndexes();
			return entriesByLabelId != null &&
				entriesByLabelId.TryGetValue(labelId ?? string.Empty, out List<CompletedWeekSettlementEntry> forLabel)
					? forLabel : NoEntries;
		}

		/// <summary>The first entry for a record id, matching the linear scan this replaces.</summary>
		public CompletedWeekSettlementEntry FindEntry(string recordId) {
			EnsureIndexes();
			return entryByRecordId != null &&
				entryByRecordId.TryGetValue(recordId ?? string.Empty, out CompletedWeekSettlementEntry entry)
					? entry : null;
		}

		private void EnsureIndexes() {
			if (Entries == null) {
				indexedEntries = null;
				entriesByLabelId = null;
				entryByRecordId = null;
				return;
			}
			if (ReferenceEquals(indexedEntries, Entries)) return;
			var byLabel = new Dictionary<string, List<CompletedWeekSettlementEntry>>(StringComparer.Ordinal);
			var byRecord = new Dictionary<string, CompletedWeekSettlementEntry>(StringComparer.Ordinal);
			foreach (CompletedWeekSettlementEntry entry in Entries) {
				// Both ids are non-null for every entry a settlement is built from; the coalesce
				// only keeps the dictionary key legal and does not change which entries match.
				string labelKey = entry.LabelId ?? string.Empty;
				if (!byLabel.TryGetValue(labelKey, out List<CompletedWeekSettlementEntry> forLabel)) {
					forLabel = new List<CompletedWeekSettlementEntry>();
					byLabel[labelKey] = forLabel;
				}
				forLabel.Add(entry);
				string recordKey = entry.RecordId ?? string.Empty;
				if (!byRecord.ContainsKey(recordKey)) byRecord[recordKey] = entry;
			}
			entriesByLabelId = byLabel;
			entryByRecordId = byRecord;
			indexedEntries = Entries;
		}
	}
	public sealed class CompletedWeekSettlementEntry {
		public RecordRuntimeData Record;
		public string RecordId, LabelId, LabelTier, Genre;
		public ReleaseFormat Format;
		public int Units;
		// Rack-jobber LP units: booked as sales with Units, but kept apart so Units stays the chart and market total.
		public int RackUnits;
		public IReadOnlyList<CompletedWeekSettlementRegion> Regions;
		public float Gross, ManufacturingCost, ArtistRoyalty, DistributionSkim, LabelNet, DistributionIncome, MarketNet;
		// Publishing (Scouting Mechanic Phase 4). PublishingIncome is the composition-royalty slice the
		// LABEL retained (already inside LabelNet - informational). When the artist kept publishing it
		// is 0 here and that slice has instead been moved off LabelNet into ArtistRoyalty.
		public float PublishingIncome;
		public bool ArtistOwnsPublishing;
		// Publishing & Cover-Song Phase 3. The richer counterparty the composition model resolves for
		// this record's publishing slice. Populated ALWAYS (even before routing is flipped live) so the
		// would-be leakage can be measured; ExternalPublishingLeakage is the slice actually moved off
		// LabelNet to a non-artist publisher, and is 0 until PublishingRoutingService.RoutingEnabled.
		public PublishingControlType PublishingControl;
		public PublishingCounterparty PublishingCounterparty;
		public string PublishingControllerLabelId;
		public float ExternalPublishingLeakage;
		// Phase 3b goldmine: slice transferred off this label's net to another IN-GAME label that owns the
		// composition (a cover of a song another label controls). Distinct from ExternalPublishingLeakage,
		// which leaves the game entirely.
		public float PublishingTransferOut;
		// Publishing & Cover-Song Directive Part II, §II.0. Player-only (0 for every AI record): the
		// compulsory 2c/composition/copy mechanical charged this week on wholesale-settled units, already
		// netted out of LabelNet above.
		public float MechanicalRoyalty;
		// LabelPressingEconomics plant bill run this week, paid in cash outside LabelNet (0 while the switch is off).
		public float PressingCost;
		public string DistributionRecipientLabelId;
		public int BookedCount, AuditedCount;
		public bool RetiredAfterSettlement;
	}
	public sealed class CompletedWeekSettlementRegion {
		public string RegionId;
		public int RawIntent, ServiceableIntent, LocalCleared, SpilloverCleared, FinalCleared;
		public int PhysicalBackorders, MarketDisplacedDemand, InventoryMovement;
		public int RackUnits;
	}
	// Optional replay diagnostic; never installed by normal simulation paths.
	internal static Action<string, RecordRuntimeData, MarketRegion, RegionalRecordData, int> ReplayDemandObserver;
	internal static Action<MarketClearingRegionalSummary> ReplayMarketObserver;
	// --organic-sales-clock: each record's settled follower units this clearing, cleared at the start of each pass.
	private readonly Dictionary<RecordRuntimeData, float> followerUnitsThisWeek = new();
	private sealed class MarketIntent {
		public RecordRuntimeData Record;
		public RegionalRecordData Data;
		public int Serviceable, SpilloverCleared, AttachmentRequest;
		// --local-promotion: the serviceable intent before the shift (-1 when not shifted).
		public int PreShift = -1;
		// --local-promotion-feedback=preshift: the units reported downstream (-1 = the cleared units).
		public int FeedbackUnits = -1;
		public int Cleared, FanGranted, FanDisplaced;
		public int ObservedFollowerGrant;
		public float ObservedFollowerIntent, FollowerPurchaseShare;
		public float Fraction;
	}
	// These private scratch objects never leave a clearing pass. Reuse them rather
	// than allocating one object per active record per region every week.
	private readonly List<MarketIntent> marketIntentScratch = new();
	private readonly Dictionary<string, List<MarketIntent>> intentsByRegionScratch = new(StringComparer.Ordinal);
	private readonly List<MarketIntent> singleScratch = new();
	private readonly List<MarketIntent> albumScratch = new();
	[ThreadStatic] private static List<MarketIntent> positiveScratch;
	private readonly List<MarketIntent> residualScratch = new();
	[ThreadStatic] private static List<MarketIntent> largestRemainderResult;
	private readonly List<int> localPromotionLimits = new(), localPromotionServiceable = new();
	private readonly List<string> localPromotionRegions = new();
	// Per region this week: shifted minus pre-shift single serviceable intent (0 when off).
	private readonly Dictionary<string, long> localPromotionShift = new(StringComparer.Ordinal);
	// Reusable clearing/ranking/cull scratch collections.
	private readonly Dictionary<string, MarketClearingRegionalSummary> summariesByRegionScratch = new(StringComparer.Ordinal);
	private readonly Dictionary<Genre, float> albumSubstitutionByGenreScratch = new();
	private readonly List<RecordRuntimeData> localSalesRankSinglesScratch = new();
	private readonly List<(int Units, string Id, RegionalRecordData Data)> localSalesRankScratch = new();
	private readonly List<RecordRuntimeData> cullExpiredScratch = new();
	private readonly List<RecordRuntimeData> cullToRetireScratch = new();
	private readonly HashSet<RecordRuntimeData> cullRetiredScratch = new();
	private readonly List<RecordRuntimeData> rankingSinglesScratch = new();
	private readonly List<(RecordRuntimeData Record, float Points, int Units)> rawRankingScratch = new();
	private readonly List<(RecordRuntimeData Record, int RawPosition, int EffectivePosition)> inertiaRankingScratch = new();
	private readonly List<RecordRuntimeData> albumRankingScratch = new();
	private readonly Dictionary<RecordRuntimeData, float> albumPointsCacheScratch = new();
	private readonly List<SpilloverFlowEdge>[] spilloverGraphScratch = BuildSpilloverGraph(9);
	private int[] spilloverParentNode = new int[9];
	private int[] spilloverParentEdge = new int[9];
	private readonly Queue<int> spilloverQueue = new();
	private readonly List<SpilloverFlowEdge> spilloverTransferEdges = new();
	private readonly List<MarketClearingRegionalSummary> spilloverDonors = new();
	private readonly List<MarketClearingRegionalSummary> spilloverRecipients = new();
	private readonly Dictionary<string, int> spilloverDonorIndex = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> spilloverRecipientIndex = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> spilloverImports = new(StringComparer.Ordinal);
	private readonly Dictionary<string, List<MarketSpilloverTransfer>> spilloverByRecipient = new(StringComparer.Ordinal);
	private readonly Dictionary<string, MarketRegion> regionById = new(StringComparer.Ordinal);
	private string[] sortedRegionIds = Array.Empty<string>();
	private string[] hubCityIds = Array.Empty<string>();
	private readonly Dictionary<(AILabel, int), float> restockReachCache = new();
	private static readonly string[] LabelTierNames = BuildEnumNames<LabelTier>();
	private static readonly string[] GenreNames = BuildEnumNames<Genre>();
	private static string[] BuildEnumNames<T>() where T : struct, Enum {
		var values = Enum.GetValues<T>();
		int max = 0;
		foreach (var v in values) {
			int i = Convert.ToInt32(v);
			if (i > max) max = i;
		}
		var names = new string[max + 1];
		foreach (var v in values) {
			int i = Convert.ToInt32(v);
			if (i >= 0) names[i] = v.ToString();
		}
		return names;
	}
	private static string LabelTierName(LabelTier tier) {
		int idx = (int)tier;
		return (uint)idx < (uint)LabelTierNames.Length ? LabelTierNames[idx] ?? tier.ToString() : tier.ToString();
	}
	private static string GenreName(Genre genre) {
		int idx = (int)genre;
		return (uint)idx < (uint)GenreNames.Length ? GenreNames[idx] ?? genre.ToString() : genre.ToString();
	}
	private static List<SpilloverFlowEdge>[] BuildSpilloverGraph(int size) {
		var g = new List<SpilloverFlowEdge>[size];
		for (int i = 0; i < size; i++) g[i] = new List<SpilloverFlowEdge>();
		return g;
	}

	internal readonly struct FormatClearingBudget {
		public readonly int Single, Album;
		public readonly float EffectiveAlbum;
		public FormatClearingBudget(int single, int album, float effectiveAlbum) {
			Single = single;
			Album = album;
			EffectiveAlbum = effectiveAlbum;
		}
	}
	public IReadOnlyList<MarketClearingRegionalSummary> GetLastMarketClearingSummaries() => lastMarketClearingSummaries;
	public IReadOnlyList<MarketSpilloverTransfer> GetLastMarketSpilloverTransfers() => lastMarketSpilloverTransfers;
	public CompletedWeekSettlement GetLastCompletedWeekSettlement() => lastCompletedWeekSettlement;
	public int GetAlbumCatalogSalesFloor() => albumCatalogSalesFloor;

	// Artist heat cache
	private Dictionary<string, float> artistHeatCache = new Dictionary<string, float>();
	private readonly Dictionary<string, float> artistAuraCache = new(StringComparer.Ordinal);
	private readonly Dictionary<string, List<RecordRuntimeData>> artistRecordsScratch = new(StringComparer.Ordinal);
	private readonly List<string> artistRecordOrderScratch = new();
	private Dictionary<string, ArtistHeatAttribution.HeatSplit> artistHeatAttributionCache = new Dictionary<string, ArtistHeatAttribution.HeatSplit>();
	private int artistHeatCacheWeek = -1;

	public List<AILabel> GetAllLabels() {
		return aiLabels;
	}

	// Record ID counter
	private int recordIdCounter = 0;

	// Events
	public event Action<List<RecordRuntimeData>> OnChartCalculated;
	public event Action<List<RecordRuntimeData>> OnAlbumChartCalculated;
	public event Action<RecordRuntimeData> OnRecordEnteredChart;
	public event Action<RecordRuntimeData> OnRecordHitNumberOne;
	public event Action<RecordRuntimeData> OnRecordChartUpdated;
	public event Action<RecordRuntimeData> OnRecordLeftChart;
	public event Action<RecordRuntimeData> OnRecordRetired;
	// Observation seam for actual market entry, including delayed LP drops.
	public event Action<RecordRuntimeData, AILabel> OnRecordReleased;
	/// <summary>Raised once after sales are frozen and before any record can retire.</summary>
	public event Action<CompletedWeekSettlement> OnWeekSettlement;
	public int RetiredTrackResolutionAttempts { get; private set; }
	public int RetiredTrackResolutionMisses { get; private set; }
	public int RetiredTrackArchiveHits { get; private set; }

	// ========================================================================
	// GODOT LIFECYCLE
	// ========================================================================

	public override void _EnterTree() {
		if (Instance != null && Instance != this) {
			QueueFree();
			return;
		}
		Instance = this;
		// --census-population: census-sized regions and the economic scale, before anything reads a region.
		CensusPopulation.Apply(allRegions);
		// Resolve the scene default and any audit override before population or
		// prewarming can consume simulation state.
		MarketSeasonality.Configure(marketSeasonalityEnabled, SimulationArguments.Get());
		GenreMarketV2.Configure(genreMarketV2Enabled, SimulationArguments.Get());
		ArtistPopulationLifecycle.Configure(artistPopulationLifecycleEnabled, SimulationArguments.Get());
		EconomicLabelLifecycle.Configure(SimulationArguments.Get());
		LabelPressingEconomics.Configure(SimulationArguments.Get());
		EarnedLpForecast.Configure(SimulationArguments.Get());
		PhysicalPressingInventory.Configure(SimulationArguments.Get());
		AlbumSalesVolume.Configure(SimulationArguments.Get());
		LabelOperatorPay.Configure(SimulationArguments.Get());
		RegionalHitDealGate.Configure(SimulationArguments.Get());
		WholesaleSpreadGate.Configure(SimulationArguments.Get());
		RadioPushSpread.Configure(SimulationArguments.Get());
		AirplayRotationCeiling.Configure(SimulationArguments.Get());
		ChartInertiaProbe.Configure(SimulationArguments.Get());
		TrajectoryShapeProbe.Configure(SimulationArguments.Get());
		SurveyPanelPersistence.Configure(SimulationArguments.Get());
		RegionalRadioRise.Configure(SimulationArguments.Get());
		RegionalRadioBuildObserve.Configure(SimulationArguments.Get());
		RestockObserve.Configure(SimulationArguments.Get());
		PostRationStockClip.Configure(SimulationArguments.Get());
		SingleAppealDrift.Configure(SimulationArguments.Get());
		ChartEntryFeedbackProbe.Configure(SimulationArguments.Get());
		ChartTailProbe.Configure(SimulationArguments.Get());
		OrganicSalesClock.Configure(SimulationArguments.Get());
		AdvanceOrderSellThrough.Configure(SimulationArguments.Get());
		HitActHype.Configure(SimulationArguments.Get());
		ArtistFanbase.Configure(SimulationArguments.Get());
		GroupFandomDecay.Configure(SimulationArguments.Get());
		VoiceChange.Configure(SimulationArguments.Get());
		FameClaims.Configure(SimulationArguments.Get());
		WriterSongStock.Configure(SimulationArguments.Get());
		LabelHoldCapacity.Configure(SimulationArguments.Get());
		HeadScaleTemplates.Configure(SimulationArguments.Get());
		HistoricalMajors.Configure(SimulationArguments.Get());
		LaunchStockSpread.Configure(SimulationArguments.Get());
		LaunchCapScope.Configure(SimulationArguments.Get());
		MajorNewcomerPackage.Configure(SimulationArguments.Get());
		EarnedHeadCapacity.Configure(SimulationArguments.Get());
		MidTierHitActPackage.Configure(SimulationArguments.Get());
		ZeroFeeMaterialGate.Configure(SimulationArguments.Get());
		MajorNewcomerActionPush.Configure(SimulationArguments.Get());
		MajorVolumeSwitches.Configure(SimulationArguments.Get());
		OpeningTierQuotas.Configure(SimulationArguments.Get());
		OpeningStaffCatchUp.Configure(SimulationArguments.Get());
		QualityResponseProbe.Configure(SimulationArguments.Get());
		MajorScaleGate.Configure(SimulationArguments.Get());
		IndieDistributorAccess.Configure(SimulationArguments.Get());
		EarnedIndieCoverage.Configure(SimulationArguments.Get());
		ChartProvenWholesale.Configure(SimulationArguments.Get());
		UncoveredSalesTerms.Configure(SimulationArguments.Get());
		ProgrammeFundingRelief.Configure(SimulationArguments.Get());
		ActEarnedCampaignImpact.Configure(SimulationArguments.Get());
		LabelFootprintParity.Configure(SimulationArguments.Get());
		LabelBlindLaunch.Configure(SimulationArguments.Get());
		PromotionCapacity.Configure(SimulationArguments.Get());
		LaunchStockTrace.Configure(SimulationArguments.Get());
		EarnedCampaignImpact.Configure(SimulationArguments.Get());
		WorkloadStaffing.Configure(SimulationArguments.Get());
		EarnedRosterCapacity.Configure(SimulationArguments.Get());
		SingleForecastRealization.Configure(SimulationArguments.Get());
		RenewalEligibilityFix.Configure(SimulationArguments.Get());
		InFlightDropGuard.Configure(SimulationArguments.Get());
		SingleCapitalRisk.Configure(SimulationArguments.Get());
		LpCapacityScreen.Configure(SimulationArguments.Get());
		LpDemandProbe.Configure(SimulationArguments.Get());
		LpDemandCalibration.Configure(SimulationArguments.Get());
		RetailPurchaseEnvelope.Configure(SimulationArguments.Get());
		SinglesRationExponent.Configure(SimulationArguments.Get());
		BritishLabelDeferral.Configure(SimulationArguments.Get());
		MidTierNationalAr.Configure(SimulationArguments.Get());
		MidTierGoingConcernCash.Configure(SimulationArguments.Get());
		MidTierDistressCuts.Configure(SimulationArguments.Get());
		LaunchPushSaturation.Configure(SimulationArguments.Get());
		ArtistWrittenHookScale.Configure(SimulationArguments.Get());
		ArtistMomentumHalfLife.Configure(SimulationArguments.Get());
		SeniorCooling.Configure(SimulationArguments.Get());
		HitActCadence.Configure(SimulationArguments.Get());
		HitHistorySigning.Configure(SimulationArguments.Get());
		LabelReleaseProgramme.Configure(SimulationArguments.Get());
		HitActRenewalFinance.Configure(SimulationArguments.Get());
		AlbumScaleCareerMilestones.Configure(SimulationArguments.Get());
		KnownActAirplay.Configure(SimulationArguments.Get());
		ArtistHeatAttribution.Configure(SimulationArguments.Get());
		ReleaseJudgement.Configure(SimulationArguments.Get());
		SmallLabelHomeTerritory.Configure(SimulationArguments.Get());
		LocalScenes.ValidateDependencies();
		ArtistEvolution.Configure(artistEvolutionEnabled, SimulationArguments.Get());
		ArtistRecognition.Configure(artistRecognitionEnabled, SimulationArguments.Get());
		MediaAtmosphere.Configure(mediaAtmosphereObserve, SimulationArguments.Get());
		MediaRecognition.Configure(SimulationArguments.Get());
		MediaDemand.Configure(SimulationArguments.Get());
		MediaFollowing.Configure(SimulationArguments.Get());
		ArtistStature.Configure(SimulationArguments.Get());
		MediaFollowerDemand.Configure(SimulationArguments.Get());
		MediaMemberFame.Configure(SimulationArguments.Get());
		MediaCritics.Configure(SimulationArguments.Get());
		MediaResidencies.Configure(SimulationArguments.Get());
		if (MediaMemberFame.Active) MediaAtmosphereService.HookMemberFameEvents();
		ManagerSystem.Configure(managersEnabled, SimulationArguments.Get());
		StarCanopy.Configure(seedStarCanopyEnabled, SimulationArguments.Get());
		OpeningCareers.Configure(openingCareersEnabled, SimulationArguments.Get());
		RegionalAudience.Configure(localLifecycleClockEnabled, localRadioFatigueEnabled, hometownAudienceEnabled,
			localSignalsReadDemandEnabled, regionalArrivalEnabled, SimulationArguments.Get());
		BandLife.Configure(cowritingEnabled, memberAxesEnabled,
			worldLineupChurnEnabled ? LineupChurnScope.World :
			rosterLineupChurnEnabled ? LineupChurnScope.Roster : LineupChurnScope.Off, SimulationArguments.Get(),
			new BandLife.WorldPhaseDefaults { Wealth = memberWealthEnabled, RoadFatigue = roadFatigueEnabled,
				TeamWriting = teamWritingEnabled, Growth = musicianGrowthEnabled, PolarMemberAxes = polarMemberAxesEnabled,
				Identity = memberIdentityEnabled, LifeExits = lifeExitsEnabled });
		GenreSupplyService.Configure(SimulationArguments.Get());
		MusicianRecognitionService.Configure(SimulationArguments.Get());
		FormatMemoryMaturityCurve.Configure(SimulationArguments.Get());
		SinglePriorRecalibration.Configure(SimulationArguments.Get());
		CareerBandedFormatMemory.Configure(SimulationArguments.Get());
		AlbumPriorRecalibration.Configure(SimulationArguments.Get());
		AlbumMasterCosts.Configure(SimulationArguments.Get());
		ReleaseAllInEconomics.Configure(SimulationArguments.Get());
		PromoSynergyFeedback.Configure(SimulationArguments.Get());
		DistributionAdvanceRecoupment.Configure(SimulationArguments.Get());
		PeriodRoyaltyTiers.Configure(SimulationArguments.Get());
		RecordCampaignSpend.Configure(SimulationArguments.Get());
		PeriodAiPublishing.Configure(SimulationArguments.Get());
		CrossCollateralizedRenewal.Configure(SimulationArguments.Get());
		RoyaltyAccounts.Configure(SimulationArguments.Get());
		AlbumLaunchReserve.Configure(SimulationArguments.Get());
		PeriodListPrices.Configure(SimulationArguments.Get());
		SingleStudioModifier.Configure(SimulationArguments.Get());
		SelfExcludedArtistHeat.Configure(SimulationArguments.Get());
		UnchartedSingleExposure.Configure(SimulationArguments.Get());
		SingleCommercialFit.Configure(SimulationArguments.Get());
		FanAttachment.Configure(SimulationArguments.Get());
		RegionalGenreTaste.Configure(SimulationArguments.Get());
		CityReach.Configure(SimulationArguments.Get());
		StationTowns.Configure(SimulationArguments.Get());
		StationRegionalSupport.Configure(SimulationArguments.Get());
		StationPicks.Configure(SimulationArguments.Get());
		RegionalFitExposure.Configure(SimulationArguments.Get());
		FootprintCraftSoftening.Validate();
		LocalRetailExposure.Configure(SimulationArguments.Get());
		SongLaunchService.Configure(SimulationArguments.Get());
		SongPurchaseSaturation.Configure(SimulationArguments.Get());
		LocalRadioConsumptionProbe.Configure(SimulationArguments.Get());
		FameGatekeepers.Configure(SimulationArguments.Get());
		StationTrackRecord.Configure(SimulationArguments.Get());
		NameRecognitionFloor.Configure(SimulationArguments.Get());
		CellExposure.Configure(SimulationArguments.Get());
		FameMonotonicityProbe.Configure(SimulationArguments.Get());
		retainedArtistHeat = SimulationArguments.Get().Contains("--retained-artist-heat");
		BoundedAudienceProbe.Configure(SimulationArguments.Get());
		HitActFitSupport.Configure(SimulationArguments.Get());
		ProvenActChartAdd.Configure(SimulationArguments.Get());
		RegionalChartAction.Configure(SimulationArguments.Get());
		RegionalChartRank.Configure(SimulationArguments.Get());
		ChartFallerReportDepth.Configure(SimulationArguments.Get());
		LaunchStocking.Configure(SimulationArguments.Get());
		MajorOffChartSingles.Configure(SimulationArguments.Get());
		RecordClubChannel.Configure(SimulationArguments.Get());
		RackJobberChannel.Configure(SimulationArguments.Get());
		BudgetLpChannel.Configure(SimulationArguments.Get());
		LpChannelExperiment.Configure(SimulationArguments.Get());
		AiMasterDeals.Configure(SimulationArguments.Get());
		AiBackers.Configure(SimulationArguments.Get());
		LabelCorporateModel.Configure(SimulationArguments.Get());
		FounderCompensation.Configure(SimulationArguments.Get());
		GraduatedFounderOverhead.Configure(SimulationArguments.Get());
		LabelCompanyTax.Configure(SimulationArguments.Get());
		FounderLabelLifecycle.Configure(SimulationArguments.Get());
		StudioParentLabels.Configure(SimulationArguments.Get());

		InitializeGenreMomentum();
		GenerateAILabelsIfNeeded();
		InitializeRegions();
	}

	public override void _Ready() {
		StartupProfile.Mark("autoloads-ready");
		if (TimeManager.Instance != null) {
			TimeManager.Instance.OnWeekEnded += OnWeekEnded;
			TimeManager.Instance.OnYearChanged += OnYearChanged;
		}

		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;

		// 1. Generate artist pool first
		GD.Print("=== INITIALIZATION STEP 1: Artist Pool ===");
		if (ArtistManager.Instance != null) {
			ArtistManager.Instance.GenerateInitialPool(year);
			GD.Print($"Artist pool size: {ArtistManager.Instance.GetUnsignedArtists().Count}");
		} else {
			GD.PushError("ArtistManager.Instance is NULL!");
		}

		// 2. Generate labels
		StartupProfile.Mark("artist-pool");
		GD.Print("=== INITIALIZATION STEP 2: Labels ===");
		GenerateAILabelsIfNeeded();
		GD.Print($"Labels generated: {aiLabels?.Count ?? 0}");

		// 3. Populate rosters
		StartupProfile.Mark("labels");
		GD.Print("=== INITIALIZATION STEP 3: Rosters ===");
		if (RosterManager.Instance != null && aiLabels != null) {
			RosterManager.Instance.InitializeAllRosters(aiLabels, year);
			int totalSigned = aiLabels.Sum(l => l.CurrentRosterSize);
			GD.Print($"Total artists signed to labels: {totalSigned}");
			StartupProfile.Mark("rosters");
			// The enabled lifecycle needs a real unsigned talent market, but that
			// reserve must not inflate or reorder the frozen 3,000-artist launch
			// roster allocation. Generate it afterward on the isolated population
			// stream, before pre-warm or live scouting begins.
			ArtistManager.Instance?.MaterializeEnabledInitialUnsignedReserve(year);
		} else {
			GD.PushError($"RosterManager.Instance: {RosterManager.Instance != null}, aiLabels: {aiLabels != null}");
		}

		// 4. Initialize competitor manager
		StartupProfile.Mark("rosters-and-unsigned-reserve");
		GD.Print("=== INITIALIZATION STEP 4: Competitor Manager ===");
		if (CompetitorManager.Instance != null && aiLabels != null) {
			CompetitorManager.Instance.Initialize(aiLabels);
			GD.Print($"CompetitorManager initialized");
		} else {
			GD.PushError($"CompetitorManager.Instance: {CompetitorManager.Instance != null}");
		}
		if (LabelLifecycleManager.Instance != null && aiLabels != null) {
			LabelLifecycleManager.Instance.InitializeLabels(aiLabels, year);
		}

		// 5. Initialize regions
		StartupProfile.Mark("competitors");
		InitializeRegions();

		// 6. Set zeitgeist
		UpdateBaseZeitgeist(year);

		// 6b. Build the reporter-station panel. Regions already have segmentCapacities (step 5), and
		// the audit seed is applied pre-autoload, so the roster is reproducible. Inert in Phase 1.
		BuildRadioPanel(year);
		GD.Print($"ChartManager: Station panel built -- {stationNetwork.StationCount} reporter stations across {allRegions?.Length ?? 0} regions");
		stationNetwork.LogProjectedMix(allRegions);

		// 7. Pre-warm
		StartupProfile.Mark("regions-and-radio");
		GD.Print("=== INITIALIZATION STEP 5: Pre-warm ===");
		GD.Print($"Records before prewarm: {allRecords.Count}");
		PrewarmSimulation();
		RockHitOfficePlacement.EndOpening();
		StartupProfile.Mark("chart-prewarm");
		GD.Print($"Records after prewarm: {allRecords.Count}");
		GD.Print($"Chart size: {currentChart.Count}");

		// The prewarmed launch chart is dated to the first week-ending Saturday so the header is valid before the
		// first live Friday settlement. A load overwrites this via RestoreChartWeekEndingDate.
		GameDate start = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		chartWeekEndingDate = start.AddDays(start.DaysUntil(System.DayOfWeek.Saturday));
        LocalSceneRoomService.Prewarm(start);
		StartupProfile.Mark("room-prewarm");
        LocalSceneRoomService.EnsureCalendar(start);
		StartupProfile.Mark("room-calendar");
		MediaAtmosphereService.Initialize(start, this);
		LocalSceneRoomService.CountOpeningFollowers();
		AiRepertoireService.Reset();
		// After the shortlist reset: the AI's opening release plan is made during setup, not on the first Friday.
		CompetitorManager.Instance?.PlanOpeningProgrammes(start);
		StartupProfile.Mark("opening-programmes");
	}

	public override void _ExitTree() {
		if (TimeManager.Instance != null) {
			TimeManager.Instance.OnWeekEnded -= OnWeekEnded;
			TimeManager.Instance.OnYearChanged -= OnYearChanged;
		}
	}

	// ========================================================================
	// INITIALIZATION
	// ========================================================================

	private void InitializeGenreMomentum() {
		genreMomentum = new Dictionary<Genre, float>();
		foreach (Genre g in GenreDomains.Current) {
			genreMomentum[g] = 0f;
		}
	}

	private void InitializeRegions() {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		RebuildRegionCaches();
		foreach (var region in allRegions) {
			region.InitializeRuntimeState(year);
		}
	}

	private void RebuildRegionCaches() {
		regionById.Clear();
		if (allRegions == null || allRegions.Length == 0) {
			sortedRegionIds = Array.Empty<string>();
			hubCityIds = Array.Empty<string>();
			return;
		}
		var ids = new string[allRegions.Length];
		hubCityIds = new string[allRegions.Length];
		for (int i = 0; i < allRegions.Length; i++) {
			MarketRegion r = allRegions[i];
			regionById[r.regionId] = r;
			ids[i] = r.regionId;
			hubCityIds[i] = DistanceModel.GetHubCityIdForRegion(r.regionId);
		}
		Array.Sort(ids, StringComparer.Ordinal);
		sortedRegionIds = ids;
	}

	private void GenerateAILabelsIfNeeded() {
		int targetLabels = 600;

		if (aiLabels == null || aiLabels.Count < targetLabels - AILabelFactory.DeferredHistoricalCount) {
			if (NameGenerator.Instance == null) {
				GD.PushWarning("ChartManager: NameGenerator not ready, using fallback names");
			}

			GD.Print($"ChartManager: Generating {targetLabels} AI labels...");
			aiLabels = AILabelFactory.GenerateAllLabels(targetLabels);

			labelLookup.Clear();
			foreach (var label in aiLabels) {
				if (!string.IsNullOrEmpty(label.labelId)) {
					labelLookup[label.labelId] = label;
				}
			}

			GD.Print($"ChartManager: Generated {aiLabels.Count} labels, {labelLookup.Count} in lookup");
		}
	}

	// ========================================================================
	// LABEL & REGION LOOKUP
	// ========================================================================

	public AILabel GetLabelById(string labelId) {
		if (string.IsNullOrEmpty(labelId)) return null;
		labelLookup.TryGetValue(labelId, out var label);
		return label;
	}

	public void RegisterLabel(AILabel label) {
		if (label == null || string.IsNullOrEmpty(label.labelId)) return;
		if (aiLabels != null && !aiLabels.Contains(label)) aiLabels.Add(label);
		labelLookup[label.labelId] = label;
		LocalSceneIdentityService.EnsureLabel(label);
	}

	internal int? CapturePlayerLabelIndex() {
		int index = aiLabels?.FindIndex(label => label != null && label.isPlayerOwned) ?? -1;
		return index < 0 ? null : index;
	}

	internal void RestorePlayerLabelIndex(AILabel label, int? index) {
		if (index == null) return; // Older experimental checkpoints did not retain the position.
		if (label == null || aiLabels == null || !aiLabels.Contains(label) || index < 0 || index >= aiLabels.Count)
			throw new InvalidOperationException("Invalid player label position in continuation state.");
		aiLabels.Remove(label);
		aiLabels.Insert(index.Value, label);
	}

	// ========================================================================
	// FULL-WORLD SAVE -- the AI label registry (the player's own label is excluded; the player layer owns it).
	// ========================================================================

	/// <summary>Snapshots every AI label into the world save. The player's label is excluded and rebuilt by
	/// the player layer. AILabel serializes whole via the field-only contract; the roster travels as ids.</summary>
	public void CaptureLabels(WorldSaveData w) {
		w.Labels = (aiLabels ?? new List<AILabel>())
			.Where(l => l != null && !l.isPlayerOwned && !string.IsNullOrEmpty(l.labelId))
			.Select(WorldLabelSaveData.From).ToList();
	}

	/// <summary>Rebuilds the AI label registry from the world save, <b>mutating aiLabels in place</b> so the
	/// shared list reference held by CompetitorManager and LabelLifecycleManager stays live. Each label's
	/// roster is relinked to the restored artist objects. The player's label is re-added later by RegisterLabel
	/// during the player layer's restore.</summary>
	public void RehydrateLabels(WorldSaveData w) {
		aiLabels ??= new List<AILabel>();
		aiLabels.Clear();
		labelLookup.Clear();
		foreach (WorldLabelSaveData saved in w.Labels ?? new List<WorldLabelSaveData>()) {
			AILabel label = saved?.Label;
			if (label == null || string.IsNullOrEmpty(label.labelId)) continue;
			label.roster = (saved.RosterArtistIds ?? new List<string>())
				.Select(id => ArtistManager.Instance?.GetArtist(id))
				.Where(a => a != null).ToList();
			aiLabels.Add(label);
			labelLookup[label.labelId] = label;
		}
	}

	public string GetLabelName(string labelId) {
		var label = GetLabelById(labelId);
		return label != null ? label.labelName : labelId;
	}

	public MarketRegion GetRegionById(string regionId) {
		if (regionById.Count == 0 && allRegions != null && allRegions.Length > 0) RebuildRegionCaches();
		return regionId != null && regionById.TryGetValue(regionId, out MarketRegion region) ? region : null;
	}

	// ========================================================================
	// ARTIST HEAT
	// ========================================================================

	// --self-excluded-artist-heat: each act's heat before the hit bonus, and its hit count (audit C4).
	private readonly Dictionary<string, (float Sum, int Hits)> artistHeatParts = new(System.StringComparer.Ordinal);
	private readonly List<AlbumTrack> recentRetiredHits = new();
	private readonly Dictionary<string, float> retiredHitHeat = new(StringComparer.Ordinal);
	private bool retainedArtistHeat;
	private bool TracksRetiredHitHeat => FanAttachment.FollowupBalance || retainedArtistHeat;
	private int HitHeatHalfLife => retainedArtistHeat ? 26 : 13;
	private int HitHeatHistoryWeeks => 5 * HitHeatHalfLife;

	internal static float OffChartHitHeat(int peak, int weeksSinceChart, int halfLife) =>
		weeksSinceChart >= 0 && weeksSinceChart < 5 * halfLife && peak is >= 1 and <= 40
			? (peak <= 10 ? .15f : .10f) * MathF.Pow(.5f, (float)weeksSinceChart / halfLife) : 0;

	private static bool UsesDecayingHitHeat(RecordRuntimeData record) =>
		FanAttachment.FollowupBalance && (!record.baseRecord.isPlayerOwned || FanAttachment.PlayerActs) &&
		record.baseRecord.format == ReleaseFormat.Single && record.currentPosition == 0 &&
		record.peakPosition is >= 1 and <= 40 && record.lastChartedAge >= 0;

	private float RecentHitHeat(string artistId, RecordRuntimeData self) {
		float heat = retiredHitHeat.GetValueOrDefault(artistId);
		if (self != null && SelfExcludedArtistHeat.Enabled && IsGenreMarketV2Live && UsesDecayingHitHeat(self))
			heat -= OffChartHitHeat(self.peakPosition, GetWeeksSinceLastCharted(self), HitHeatHalfLife);
		return Math.Max(0f, heat);
	}

	private float CalculateArtistHeat(string artistId, ReleaseFormat format, RecordRuntimeData self = null) {
		if (artistHeatCacheWeek != currentChartWeek) {
			artistHeatCache.Clear();
			artistAuraCache.Clear();
			artistHeatAttributionCache.Clear();
			artistHeatParts.Clear();
			artistHeatCacheWeek = currentChartWeek;
			retiredHitHeat.Clear();
			if (TracksRetiredHitHeat) {
				recentRetiredHits.RemoveAll(hit => currentChartWeek - hit.lastChartedWeek.Value >= HitHeatHistoryWeeks);
				foreach (var hit in recentRetiredHits)
					retiredHitHeat[hit.sourceArtistId] = retiredHitHeat.GetValueOrDefault(hit.sourceArtistId) +
						OffChartHitHeat(hit.peakPosition, currentChartWeek - hit.lastChartedWeek.Value, HitHeatHalfLife);
			}

			for (int i = 0; i < artistRecordOrderScratch.Count; i++)
				artistRecordsScratch[artistRecordOrderScratch[i]].Clear();
			artistRecordOrderScratch.Clear();
			for (int i = 0; i < allRecords.Count; i++) {
				RecordRuntimeData r = allRecords[i];
				if (r.currentPosition <= 0 && r.peakPosition <= 0) continue;
				string aid = r.baseRecord.artistId;
				if (!artistRecordsScratch.TryGetValue(aid, out var list)) {
					artistRecordsScratch[aid] = list = new List<RecordRuntimeData>();
				}
				if (list.Count == 0) artistRecordOrderScratch.Add(aid);
				list.Add(r);
			}

			bool needAttribution = (ArtistHeatAttribution.AdjustsSingles && IsGenreMarketV2Live) || ArtistHeatAttribution.TraceWeek(currentChartWeek);
			int year = needAttribution ? (TimeManager.Instance?.CurrentDate.year ?? 1960) : 1960;
			for (int g = 0; g < artistRecordOrderScratch.Count; g++) {
				string groupKey = artistRecordOrderScratch[g];
				List<RecordRuntimeData> group = artistRecordsScratch[groupKey];
				float heat = 0f;
				int hitCount = 0;

				for (int j = 0; j < group.Count; j++) {
					var record = group[j];
					if (UsesDecayingHitHeat(record)) {
						retiredHitHeat[groupKey] = retiredHitHeat.GetValueOrDefault(groupKey) +
							OffChartHitHeat(record.peakPosition, GetWeeksSinceLastCharted(record), HitHeatHalfLife);
						continue;
					}
					if (record.currentPosition > 0 && record.currentPosition <= 10) {
						heat += 0.3f;
					} else if (record.currentPosition > 0 && record.currentPosition <= 40) {
						heat += 0.15f;
					} else if (record.currentPosition > 0) {
						heat += 0.05f;
					}

					if (record.peakPosition > 0 && record.peakPosition <= 10) {
						hitCount++;
						heat += 0.1f;
					} else if (record.peakPosition > 0 && record.peakPosition <= 40) {
						hitCount++;
						heat += 0.05f;
					}
				}

				if (SelfExcludedArtistHeat.Enabled) artistHeatParts[groupKey] = (heat, hitCount);
				heat += Mathf.Min(hitCount * 0.05f, 0.3f);
				artistHeatCache[groupKey] = Mathf.Clamp(heat, 0f, 1f);
				if (needAttribution) {
					var split = ArtistHeatAttribution.Describe(group.Where(record => !UsesDecayingHitHeat(record)), heat);
					artistHeatAttributionCache[groupKey] = split;
					ArtistHeatAttribution.CaptureHeat(currentChartWeek, year, groupKey, split);
				}
			}
		}

		float baseHeat = artistHeatCache.TryGetValue(artistId, out float cachedHeat) ? cachedHeat : 0f;
		if (self != null && SelfExcludedArtistHeat.Enabled && IsGenreMarketV2Live && !UsesDecayingHitHeat(self) &&
			artistHeatParts.TryGetValue(artistId, out var heatParts))
			baseHeat = SelfExcludedArtistHeat.Excluding(heatParts.Sum, heatParts.Hits, self.currentPosition, self.peakPosition);
		artistHeatAttributionCache.TryGetValue(artistId, out var attribution);
		baseHeat = ArtistHeatAttribution.SelectHeat(format, baseHeat,
			attribution.SinglesOnly, attribution.CurrentAlbums, IsGenreMarketV2Live);
		if (FanAttachment.FollowupBalance)
			baseHeat = Mathf.Clamp(baseHeat + RecentHitHeat(artistId, self), 0f, 1f);
		return ApplyArtistHeatAura(artistId, baseHeat);
	}

	private float SinglesRadioArtistHeat(RecordRuntimeData record, float artistHeat) {
		string artistId = record.baseRecord.artistId;
		float radioHeat = artistHeat;
		if (ArtistHeatAttribution.SinglesRadioWithoutRetainedLpHeat && IsGenreMarketV2Live &&
			artistHeatAttributionCache.TryGetValue(artistId, out var attribution) && attribution.AlbumHits > 0) {
			radioHeat = SelfExcludedArtistHeat.Enabled && !UsesDecayingHitHeat(record)
				? attribution.CurrentAlbumsExcluding(record.currentPosition, record.peakPosition)
				: attribution.CurrentAlbums;
			if (FanAttachment.FollowupBalance)
				radioHeat = Mathf.Clamp(radioHeat + RecentHitHeat(artistId, record), 0f, 1f);
			radioHeat = ApplyArtistHeatAura(artistId, radioHeat);
		}
		// Active hits already contribute to normal artist heat. The isolated arm
		// adds archived hits only to the single's radio input.
		if (retainedArtistHeat && !FanAttachment.FollowupBalance && IsGenreMarketV2Live)
			radioHeat = Mathf.Clamp(radioHeat + RecentHitHeat(artistId, record), 0f, 1f);
		return radioHeat;
	}

	private float ApplyArtistHeatAura(string artistId, float baseHeat) {
		// The Shark's promotion machine adds a standing push (Scouting Mechanic Phase 5), reaching even
		// a not-yet-charting act the cache above omits. Inert (None -> +0) when managers are off.
		if (artistId == null) return baseHeat;
		if (!artistAuraCache.TryGetValue(artistId, out float aura)) {
			SimulatedArtist heatArtist = ArtistManager.Instance?.GetArtist(artistId);
			aura = heatArtist != null ? ManagerProfile.Of(heatArtist.manager).ChartVisibilityAura : 0f;
			artistAuraCache[artistId] = aura;
		}
		return aura != 0f ? Mathf.Clamp(baseHeat + aura, 0f, 1f) : baseHeat;
	}

	// ========================================================================
	// PRE-WARMING
	// ========================================================================

	internal GameDate FirstPrewarmDate => (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate)
		.SubtractWeeks(Math.Max(0, prewarmWeeks - 1));

	private void PrewarmSimulation() {
		if (debugMode) GD.Print("ChartManager: Pre-warming simulation...");
		foreach (var region in allRegions) region.SetGenreMarketV2Live(false);

		var openingRecords = allRecords;
		GameDate firstWeek = FirstPrewarmDate;
		foreach (var record in openingRecords) {
			GameDate issued = record.baseRecord.releaseDate;
			if (issued.year > 0 && issued < firstWeek) record.weeksSinceRelease = firstWeek.WeeksDifference(issued);
		}
		for (int week = 0; week < prewarmWeeks; week++) {
			GameDate through = firstWeek.AddDays(week * 7);
			allRecords = openingRecords.Where(r => r.baseRecord.releaseDate <= through).ToList();
			artistHeatCacheWeek = -1;
			SimulateWeek(triggerEvents: false, fillOpeningChart: week == prewarmWeeks - 1);

			if (debugMode && week == 0) {
				var topByPoints = allRecords
					.OrderByDescending(r => r.unitsThisWeek)
					.Take(5);
				GD.Print($"Prewarm Week {week}: Top sales = {string.Join(", ", topByPoints.Select(r => r.unitsThisWeek))}");
			}
		}

		allRecords = openingRecords;
		if (debugMode) GD.Print($"ChartManager: Generated {allRecords.Count} initial records");

		int preCount = allRecords.Count;
		allRecords.RemoveAll(r =>
			r.currentPosition == 0 &&
			r.peakPosition == 0 &&
			r.totalUnitsSold < 500
		);
		RebuildRecordIndex();

		currentChartWeek = 0;

	foreach (var record in allRecords) {
		if (record.peakPosition > 0) {
			OnRecordChartUpdated?.Invoke(record);
			
			if (record.currentPosition == 0) {
				OnRecordLeftChart?.Invoke(record);
			}
		}
	}


	if (debugMode) {
			GD.Print($"ChartManager: Pre-warm complete. Culled {preCount - allRecords.Count} dead records.");
			GD.Print($"ChartManager: {allRecords.Count} active records, {currentChart.Count} on chart.");
			DebugPrintTopTen();
		}
	}

	// ========================================================================
	// WEEKLY CYCLE
	// ========================================================================

	private void OnWeekEnded(GameDate date) {
		StatureReplayDiagnostics.Mark("chart:start");
		currentChartWeek++;
		// Fired on the Friday day-end; the chart it produces is dated to the week-ending Saturday.
		chartWeekEndingDate = date.AddDays(1);
		RockHitOfficePlacement.WriteWeek(currentChartWeek, date.year);
		ApplyCanonicalLiveIdentities(date.year);
		foreach (var region in allRegions) region.SetGenreMarketV2Live(true);
		if (ArtistFanbase.Enabled) ArtistFanbase.PrepareWeek(ArtistManager.Instance.GetAllArtists(), allRecords,
			allRegions, currentChartWeek, date.year);

		SimulateWeek(triggerEvents: true);
		StatureReplayDiagnostics.Mark("chart:sales-complete");
		PolarSongBehavior.ObserveCompletedWeek(currentChart, currentChartWeek);
		ProfessionalWritingMarket.ObserveChart(currentChart);
		if (GenreMarketV2.Enabled) {
			var freezeProfileStart = SimulationPerformanceProfiler.Begin();
			FreezeCompletedWeekSettlement(date);
			SimulationPerformanceProfiler.EndFreezeSettlement(freezeProfileStart);
			// Booking is an explicit state transition, not an unordered event subscriber.
			// It must complete before the immutable settlement becomes visible to audit.
			var bookProfileStart = SimulationPerformanceProfiler.Begin();
			CompetitorManager.Instance?.BookCompletedWeekSettlement(lastCompletedWeekSettlement);
			SimulationPerformanceProfiler.EndBookSettlement(bookProfileStart);
			if (lastCompletedWeekSettlement?.IsBooked != true)
				throw new InvalidOperationException($"Settlement {lastCompletedWeekSettlement?.SettlementId} was not booked.");
			SongPurchaseSaturation.Settle(lastCompletedWeekSettlement);
			if (ArtistFanbase.Enabled) ArtistFanbase.SettleWeek(allRecords, allRegions, currentChartWeek, date.year);
			BoundedAudienceProbe.SettleWeek(allRecords);
			if (ActCareerArcs.Enabled && ArtistPopulationLifecycle.IsLive)
				ActCareerArcs.Settle(ArtistManager.Instance.GetAllArtists(), currentChartWeek, date.year);
			var auditEventProfileStart = SimulationPerformanceProfiler.Begin();
			OnWeekSettlement?.Invoke(lastCompletedWeekSettlement);
			SimulationPerformanceProfiler.EndSettlementAuditEvent(auditEventProfileStart);
			if (OnWeekSettlement != null && lastCompletedWeekSettlement?.IsAuditAcknowledged != true)
				throw new InvalidOperationException($"Settlement {lastCompletedWeekSettlement.SettlementId} was not acknowledged by its audit consumer.");
		}
		// Media reads the chart this week froze and books the coming week. An explicit step, after settlement and
		// before anything else moves, so producers always see the same chart (directive §15.1). Observe-only.
		MediaAtmosphereService.AfterCompletedWeek(date, this);
		// --writer-song-stock: holds for masters that never issued go back to their books before the shortlists move.
		WriterSongStock.AfterCompletedWeek();
		// Release Judgement Phase 1: the shadow shortlists advance from the same completed week. Observe-only.
		AiRepertoireService.AfterCompletedWeek(date);

		foreach (var record in allRecords) {
			if (record.isGrammyWinner && record.weeksOfGrammyBump > 0) {
				record.weeksOfGrammyBump--;
			}
		}

		var momentumProfileStart = SimulationPerformanceProfiler.Begin();
		UpdateGenreMomentum();
		SimulationPerformanceProfiler.EndGenreMomentum(momentumProfileStart);

		// Read first-eight-week conviction evidence before dormant singles leave the chart pool.
		PlayerDesk.Instance?.ReadConvictionChartWeek(this, date);
		var cullProfileStart = SimulationPerformanceProfiler.Begin();
		CullDeadRecords(includeChartedRecords: currentChartWeek % 4 == 0);
		SimulationPerformanceProfiler.EndCullDeadRecords(cullProfileStart);
		// Directive 6 owns one explicit post-chart sequence.  Formation is never
		// reached by prewarm because this method only runs on a live weekly tick.
		var lifecycleProfileStart = SimulationPerformanceProfiler.Begin();
		ArtistManager.Instance?.AdvancePopulationLifecycle(date);
		LocalScenePersistenceService.Advance(currentChartWeek, date.year);
		SimulationPerformanceProfiler.EndPopulationLifecycle(lifecycleProfileStart);
	}

	private void FreezeCompletedWeekSettlement(GameDate date) {
		if (sortedRegionIds.Length == 0 && allRegions != null && allRegions.Length > 0) RebuildRegionCaches();
		bool includeCharted = currentChartWeek % 4 == 0;
		var entries = new CompletedWeekSettlementEntry[allRecords.Count];
		for (int i = 0; i < allRecords.Count; i++) {
			RecordRuntimeData record = allRecords[i];
			Record baseRec = record.baseRecord;
			AILabel label = GetLabelById(baseRec.labelId);
			CompletedWeekSettlementRegion[] regions;
			var rd = record.regionalData;
			if (rd.Count == sortedRegionIds.Length) {
				regions = new CompletedWeekSettlementRegion[sortedRegionIds.Length];
				int outIdx = 0;
				bool allMatched = true;
				for (int r = 0; r < sortedRegionIds.Length; r++) {
					string regId = sortedRegionIds[r];
					if (!rd.TryGetValue(regId, out RegionalRecordData rv)) { allMatched = false; break; }
					regions[outIdx++] = new CompletedWeekSettlementRegion {
						RegionId = regId,
						RawIntent = Mathf.RoundToInt(rv.rawDemandThisWeek),
						ServiceableIntent = rv.serviceableIntentThisWeek,
						FinalCleared = rv.unitsSoldThisWeek,
						LocalCleared = rv.localClearedThisWeek,
						SpilloverCleared = rv.spilloverClearedThisWeek,
						PhysicalBackorders = rv.unitsBackordered,
						MarketDisplacedDemand = rv.marketDisplacedDemandThisWeek,
						InventoryMovement = rv.unitsSoldThisWeek,
						RackUnits = rv.rackUnitsThisWeek
					};
				}
				if (!allMatched) {
					regions = BuildSortedSettlementRegions(rd);
				}
			} else {
				regions = BuildSortedSettlementRegions(rd);
			}
			entries[i] = new CompletedWeekSettlementEntry {
				Record = record,
				RecordId = baseRec.recordId,
				LabelId = baseRec.labelId,
				LabelTier = label != null ? LabelTierName(label.tier) : "Unknown",
				Genre = GenreName(baseRec.primaryGenre),
				Format = baseRec.format,
				Units = record.unitsThisWeek,
				RackUnits = record.rackUnitsThisWeek,
				RetiredAfterSettlement = IsRecordRetirable(record, includeCharted),
				Regions = regions
			};
		}
		Array.Sort(entries, (a, b) => string.CompareOrdinal(a.RecordId, b.RecordId));
		lastCompletedWeekSettlement = new CompletedWeekSettlement {
			SettlementId = currentChartWeek,
			// Audit checkpoints describe the state reached by this completed tick.
			// TimeManager advances to that next-week checkpoint after the synchronous
			// Friday callback, so key settlement years to the same calendar boundary.
			Date = date.AddDays(7),
			Entries = entries
		};
	}

	private static CompletedWeekSettlementRegion[] BuildSortedSettlementRegions(Dictionary<string, RegionalRecordData> rd) {
		var regions = new CompletedWeekSettlementRegion[rd.Count];
		int idx = 0;
		foreach (var pair in rd) {
			RegionalRecordData rv = pair.Value;
			regions[idx++] = new CompletedWeekSettlementRegion {
				RegionId = pair.Key,
				RawIntent = Mathf.RoundToInt(rv.rawDemandThisWeek),
				ServiceableIntent = rv.serviceableIntentThisWeek,
				FinalCleared = rv.unitsSoldThisWeek,
				LocalCleared = rv.localClearedThisWeek,
				SpilloverCleared = rv.spilloverClearedThisWeek,
				PhysicalBackorders = rv.unitsBackordered,
				MarketDisplacedDemand = rv.marketDisplacedDemandThisWeek,
				InventoryMovement = rv.unitsSoldThisWeek,
				RackUnits = rv.rackUnitsThisWeek
			};
		}
		Array.Sort(regions, (a, b) => string.CompareOrdinal(a.RegionId, b.RegionId));
		return regions;
	}

	public void AcknowledgeSettlementAudit(CompletedWeekSettlement settlement) {
		if (settlement == null || settlement != lastCompletedWeekSettlement || !settlement.IsBooked)
			throw new InvalidOperationException("Attempted to acknowledge a stale or unbooked settlement.");
		if (settlement.IsAuditAcknowledged)
			throw new InvalidOperationException($"Settlement {settlement.SettlementId} was acknowledged more than once.");
		foreach (CompletedWeekSettlementEntry entry in settlement.Entries) {
			if (entry.AuditedCount != 0) throw new InvalidOperationException($"Settlement {settlement.SettlementId} record {entry.RecordId} was audited more than once.");
			entry.AuditedCount = 1;
		}
		settlement.IsAuditAcknowledged = true;
	}


	private void ApplyCanonicalLiveIdentities(int year) {
		if (!GenreMarketV2.Enabled || canonicalLiveIdentitiesApplied) return;
		foreach (AILabel label in aiLabels ?? Enumerable.Empty<AILabel>()) {
			label.preferredGenres = CanonicalizeGenres(label.preferredGenres, year);
			label.secondaryGenres = CanonicalizeGenres(label.secondaryGenres, year);
			foreach (SimulatedArtist artist in label.roster ?? Enumerable.Empty<SimulatedArtist>()) CanonicalizeArtistGenres(artist, year);
		}
		foreach (SimulatedArtist artist in ArtistManager.Instance?.GetUnsignedArtists() ?? new List<SimulatedArtist>()) CanonicalizeArtistGenres(artist, year);
		foreach (RecordRuntimeData runtime in allRecords) {
			GenreMigration.Canonicalize(runtime.baseRecord);
			CanonicalizeAlbumTrackGenres(runtime.baseRecord.album, year);
		}
		canonicalLiveIdentitiesApplied = true;
	}

	private static Genre[] CanonicalizeGenres(IEnumerable<Genre> genres, int year) => (genres ?? Enumerable.Empty<Genre>())
		.Select(genre => GenreCatalog.MapLegacy(genre, year)).Distinct().ToArray();
	private static void CanonicalizeArtistGenres(SimulatedArtist artist, int year) {
		if (artist == null) return;
		artist.primaryGenre = GenreCatalog.MapLegacy(artist.primaryGenre, year);
		artist.secondaryGenre = GenreCatalog.MapLegacy(artist.secondaryGenre, year);
	}
	private static void CanonicalizeAlbumTrackGenres(Album album, int year) {
		if (album == null) return;
		foreach (AlbumTrack track in album.GetAllTracks()) if (track != null) track.genre = GenreCatalog.MapLegacy(track.genre, track.releaseDate.year > 0 ? track.releaseDate.year : year);
	}

	private void OnYearChanged(GameDate date) {
		UpdateBaseZeitgeist(date.year);

		foreach (var region in allRegions) {
			region.InitializeRuntimeState(date.year);
		}

		// Age the station panel into the new year (Boss conversion, FM emergence) without rebuilding
		// rosters, so cultivated relationships persist. Inert in Phase 1.
		stationNetwork?.OnYearChanged(allRegions, date.year);
	}

	private void UpdateBaseZeitgeist(int year) {
		baseZeitgeist = Zeitgeist.GetForYear(year);
		if (debugMode) GD.Print($"ChartManager: Base zeitgeist updated for {year}");
	}

	// ========================================================================
	// NEW RELEASES
	// ========================================================================

	public void ReleaseRecord(Record record, AILabel releasingLabel = null) {
		// --writer-song-stock: an issued master spends the book songs held for it. Off: no-op.
		WriterSongStock.CommitRecord(record);
		// Prewarm stays on its historical path. New live enabled releases acquire
		// durable canonical identities before any market calculation sees them.
		if (GenreMarketV2.Enabled && currentChartWeek > 0) GenreMigration.Canonicalize(record);
		RockHitOfficePlacement.PlacedAtOpening(record);
		var runtimeData = new RecordRuntimeData(record);
		if (SongPurchaseSaturation.RecentCoverNovelty)
			runtimeData.recentCoverAtLaunch = SongPurchaseSaturation.RecentCoverAtLaunch(record, currentChartWeek);
		if (HitActFitSupport.Enabled) HitActFitSupport.CaptureLaunch(runtimeData,
			ArtistManager.Instance?.GetArtist(record.artistId), currentChartWeek);
		if (SingleCommercialFit.ActRecordWeight > 0f) SingleCommercialFit.CaptureActRecord(runtimeData,
			ArtistManager.Instance?.GetArtist(record.artistId), currentChartWeek);
		if (ActExpectations.Enabled && ArtistPopulationLifecycle.IsLive && record.artistId != null)
			ActExpectations.Publish(ArtistManager.Instance?.GetArtist(record.artistId), record, currentChartWeek);
		if (ArtistFanbase.Enabled) ArtistFanbase.CaptureLaunch(runtimeData,
			ArtistManager.Instance?.GetArtist(record.artistId), allRegions, currentChartWeek, record.releaseDate.year);
		if (ArtistPopulationLifecycle.Enabled) {
			SimulatedArtist artist = ArtistManager.Instance?.GetArtist(record.artistId);
			runtimeData.artistContractSequenceAtRelease = artist?.contractSequence ?? -1;
		}
		float perceivedQualityMult = 1f;
		if (releasingLabel != null && !record.isPlayerOwned) {
			float realizedQuality = (record.hookStrength + record.productionQuality) / 2f;
			// The Svengali's production hand lifts the record (Scouting Mechanic Phase 5). A pure
			// modifier lookup; inert (None -> +0) when managers are off, so this stays byte-identical.
			SimulatedArtist releaseArtist = ArtistManager.Instance?.GetArtist(record.artistId);
			if (releaseArtist != null)
				realizedQuality = Mathf.Clamp(realizedQuality + ManagerProfile.Of(releaseArtist.manager).ProductionBonus, 0f, 1f);
			float noiseRange = Mathf.Lerp(0.30f, 0.10f, releasingLabel.scoutingAbility);
			float perceivedQuality = Mathf.Clamp(realizedQuality + (float)GameRandom.RandRange(-noiseRange, noiseRange), 0f, 1f);
			perceivedQualityMult = 0.6f + (perceivedQuality * 0.8f);
		}

		float quality = runtimeData.GetQuality();
		float labelPush = releasingLabel != null ? ChartSimulator.GetCampaignImpact(releasingLabel) : 0.2f;

		if (record.format == ReleaseFormat.Album) {
			runtimeData.awareness = 0.06f + quality * 0.06f + labelPush * 0.08f;
			runtimeData.radioHeat = 0f;
		} else {
			runtimeData.awareness = 0.12f + (quality * 0.08f) + (labelPush * 0.15f);
			runtimeData.radioHeat = 0.08f + (labelPush * 0.12f);
		}

		foreach (var region in allRegions) {
			var regionalData = new RegionalRecordData(region.regionId);
			runtimeData.regionalData[region.regionId] = regionalData;
		}

		allRecords.Add(runtimeData);
		recordById[runtimeData.baseRecord.recordId] = runtimeData;
		if (ActHistory.Enabled && record.artistId != null && (record.isPlayerOwned || IsGenreMarketV2Live))
			ActHistory.Issue(ArtistManager.Instance?.GetArtist(record.artistId), record);
		if (ActCareerArcs.Enabled && ArtistPopulationLifecycle.IsLive && record.artistId != null)
			ActCareerArcs.Issue(ArtistManager.Instance?.GetArtist(record.artistId), record, currentChartWeek, record.releaseDate.year);
		if (ActPersona.Enabled && record.creativePlan != null && record.artistId != null)
			ActPersona.Issue(ArtistManager.Instance?.GetArtist(record.artistId), record);
		CompositionCatalogService.OnRecordReleased(record);

		if (releasingLabel != null && !record.isPlayerOwned) {
			PromoteRecordAI(runtimeData, releasingLabel, perceivedQualityMult);
		}
		FounderLabelLifecycle.NoteRelease(releasingLabel ?? GetLabelById(record.labelId), record.releaseDate);
		OnRecordReleased?.Invoke(runtimeData, releasingLabel);

		if (debugMode) GD.Print($"Released: {record.title} by {record.artistName} (awareness: {runtimeData.awareness:F2}, radio: {runtimeData.radioHeat:F2})");
	}

	private void PromoteRecordAI(RecordRuntimeData record, AILabel label, float perceivedQualityMult) {
		bool isAlbum = record.baseRecord.format == ReleaseFormat.Album;
		bool genreMarketLive = GenreMarketV2.Enabled && currentChartWeek > 0;
		float acceptanceYear = genreMarketLive ? GetContinuousSimulationYear() : 0f;
		float legacyMomentum = genreMarketLive ? GetGenreMomentum(record.baseRecord.primaryGenre) : 0f;
		float campaignImpact = ChartSimulator.GetCampaignImpact(label);
		float launchReach = label.EffectiveNationalReachForRecord(record.baseRecord?.recordId);
		float broadLaunch = isAlbum
			? 0.035f + campaignImpact * (0.06f + launchReach * 0.06f)
			: 0.06f + (campaignImpact * (0.10f + launchReach * 0.10f));
		record.awareness = Mathf.Max(broadLaunch, record.awareness);
		bool balanceFollowup = genreMarketLive && FanAttachment.FollowupBalance && FanAttachment.Applies(record.baseRecord);
		if (balanceFollowup && record.fanAudience?.regions.Count > 0) {
			float recognition = allRegions.Length > 0
				? record.fanAudience.regions.Values.Sum(audience => audience.knowsShare) / allRegions.Length : 0;
			record.awareness += recognition * ArtistRecognitionService.MaxAwarenessLift;
		}
		record.awareness = Mathf.Clamp(record.awareness, 0f, 1f);

		record.radioHeat = isAlbum ? 0f : Mathf.Max(0.1f, record.radioHeat);
		record.radioHeat += isAlbum ? 0f : campaignImpact * 0.12f;
		record.radioHeat = Mathf.Clamp(record.radioHeat, 0f, 1f);

		// The seed is the record's first week of rotation, not its eventual rotation, so it carries
		// the same build weight the weekly regional pass applies from here on.
		float launchRadioBuild = ChartSimulator.GetRadioBuildWeight(record.weeksSinceRelease);

		var initialStock = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var region in allRegions) {
			if (!record.regionalData.ContainsKey(region.regionId)) continue;

			var data = record.regionalData[region.regionId];
			float regionStrength = ChartSimulator.GetRegionalLaunchFactor(label, region.regionId, record.baseRecord?.recordId);
			int units = ChartSimulator.CalculateInitialRegionalStock(label, region.regionId, isAlbum ? 0.45f : 1f, perceivedQualityMult, record.baseRecord?.recordId);
			initialStock[region.regionId] = units;
			data.unitsInStores = units;

			float radioDifficulty = ChartSimulator.GetRadioDifficulty(region);
			float genreRadio = genreMarketLive
				? GenreAcceptanceService.GetRegionalRadioOpportunity(record.baseRecord.primaryGenre, record.baseRecord.secondaryGenre, region, acceptanceYear, legacyMomentum)
				: 1f;
			if (MarketSeasonality.Enabled && currentChartWeek > 0) {
				float radioOpportunity = MarketSeasonality.GetRadioOpportunity(TimeManager.Instance?.CurrentDate.year ?? 1960,
					TimeManager.Instance?.CurrentDate.month ?? 1, liveTick: true);
				data.radioPlay = isAlbum ? 0f : (0.15f + (float)GameRandom.RandRange(0.1, 0.25)) * campaignImpact * regionStrength / radioDifficulty * radioOpportunity * genreRadio * launchRadioBuild;
			} else data.radioPlay = isAlbum ? 0f : (0.15f + (float)GameRandom.RandRange(0.1, 0.25)) * campaignImpact * regionStrength / radioDifficulty * genreRadio * launchRadioBuild;
			data.awareness = (0.15f + (float)GameRandom.RandRange(0.05, 0.15)) * campaignImpact * regionStrength;

			// Publishing & Cover-Song Phase 2: bounded launch lift for familiar material, added AFTER
			// the RNG draws above so the stream is unchanged (kill-switch: SongLaunchService.LaunchInputEnabled).
			if (!isAlbum) {
				int launchYear = TimeManager.Instance?.CurrentDate.year ?? 1960;
				float songLift = balanceFollowup && NamedAppeal.Draw &&
					record.baseRecord.songSource == SongMaterialSource.CoverRecentHit ? .5f : 1f;
				data.awareness += songLift * SongLaunchService.GetSongAwarenessLift(record.baseRecord, launchYear);
				if (balanceFollowup)
					data.awareness += FameGatekeepers.RegionalNameRecognition(record, region.regionId) *
						ArtistRecognitionService.MaxAwarenessLift;
				data.awareness = Mathf.Clamp(data.awareness, 0f, 1f);
				data.radioPlay += songLift * SongLaunchService.GetRadioLift(record.baseRecord)
					* campaignImpact / radioDifficulty * genreRadio * launchRadioBuild;
				data.radioPlay = Mathf.Clamp(data.radioPlay, 0f, 1f);
			}

			float quality = (record.baseRecord.hookStrength + record.baseRecord.productionQuality) / 2f;
			float genreFit = GetGenreFit(record.baseRecord.primaryGenre, region);
			data.sentiment = (quality * 0.7f + genreFit * 0.3f) + (float)GameRandom.RandRange(-0.05, 0.1);
		}
		IReadOnlyDictionary<string, int> allocatedStock = ChartSimulator.RedistributeInitialRegionalStockAllocation(
			record.baseRecord.primaryGenre, TimeManager.Instance?.CurrentDate.year ?? 1960, genreMarketLive, allRegions, initialStock);
		foreach (var region in allRegions) {
			if (record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data))
				data.unitsInStores = allocatedStock.GetValueOrDefault(region.regionId);
		}
		LaunchStockTrace.Emit(record, label, allRegions, initialStock, allocatedStock, perceivedQualityMult,
			TimeManager.Instance?.CurrentDate.year ?? 1960);

		record.initialLaunchAwareness = record.awareness;
		record.initialLaunchStock = record.regionalData.Values.Sum(data => data.unitsInStores);
		SimulatedArtist promotedArtist = ArtistManager.Instance?.GetArtist(record.baseRecord.artistId);
		record.launchCareerState = promotedArtist?.careerState ?? CareerState.Unsigned;
		record.perceivedQualityMultiplier = perceivedQualityMult;
		if (genreMarketLive && TimeManager.Instance != null)
			RegionalAudience.ApplyLaunchDeposit(record, promotedArtist, TimeManager.Instance.CurrentDate);
		if (genreMarketLive) RegionalAudience.ApplyLaunchProbe(record, label);
		if (genreMarketLive) RegionalAudience.HoldUntilArrival(record, label, promotedArtist);
		if (genreMarketLive) CityReach.Launch(record, label, promotedArtist);
		if (genreMarketLive) RegionalFitExposure.Launch(record, label, promotedArtist);
		ArtistRecognitionService.RecordLaunchAudit(promotedArtist, record);

		if (debugMode) {
			int totalStock = record.regionalData.Values.Sum(d => d.unitsInStores);
			GD.Print($"Promoted {record.baseRecord.title}: {totalStock:N0} total units stocked, awareness={record.awareness:F2}");
		}
	}

	// ========================================================================
	// CHART SIMULATION (Core Loop)
	// ========================================================================

	private void SimulateWeek(bool triggerEvents, bool fillOpeningChart = false) {
		var profileStart = SimulationPerformanceProfiler.Begin();
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		bool genreMarketLive = GenreMarketV2.Enabled && currentChartWeek > 0;
		if (genreMarketLive) foreach (var record in allRecords) {
			if (!PhysicalPressingInventory.Enabled && record.physicalInventory != null)
				throw new InvalidOperationException("This world contains physical inventory; resume with " + PhysicalPressingInventory.Switch + ".");
			PhysicalPressingInventory.BeginWeek(record, GetLabelById(record.baseRecord.labelId), currentChartWeek);
		}
		float acceptanceYear = GetContinuousSimulationYear();
		float singleOpportunityNormalization = GenreAcceptanceService.GetLiveSingleOpportunityNormalization(
			allRegions, acceptanceYear, genreMarketLive);
		var albumSubstitutionByGenre = albumSubstitutionByGenreScratch;
		albumSubstitutionByGenre.Clear();

		// === STEP 1: Update global record state ===
		var stateProfileStart = SimulationPerformanceProfiler.Begin();
		// Off unless --label-hold-capacity is named; no RNG, so the disabled week is unchanged.
		if (LabelHoldCapacity.Enabled) LabelHoldCapacity.BeginWeek(allRecords, currentChartWeek);
		foreach (var record in allRecords) {
			record.weeksSinceRelease++;

			AILabel label = GetLabelById(record.baseRecord.labelId);
			// Radio heat is record-wide, so resolve its single national input from the
			// population-weighted regional routes. Passing 1 here removed the legacy
			// acceptance damping altogether and inflated the enabled economy.
			bool isAlbum = record.baseRecord.format == ReleaseFormat.Album;
			float genreAcceptance = 1f;
			if (!isAlbum) {
				if (genreMarketLive) {
					// The radio-only acceptance, then the per-genre radio-acceptance multiplier
					// (GenreCatalog.GetRadioAcceptance) -- the chart-efficiency dimension that lets a
					// genre be small-selling yet heavily programmed. It rides ONLY into radio heat here,
					// never sales, and is amplified by AIRPLAY_CONVEXITY downstream.
					float radioAcceptance = GenreAcceptanceService.GetNationalDemandAcceptance(record.baseRecord.primaryGenre,
						record.baseRecord.secondaryGenre, allRegions, acceptanceYear, GetGenreMomentum(record.baseRecord.primaryGenre));
					Genre canonicalPrimary = GenreCatalog.MapLegacy(record.baseRecord.primaryGenre, (int)Mathf.Floor(acceptanceYear));
					genreAcceptance = Mathf.Clamp(radioAcceptance * GenreCatalog.GetRadioAcceptance(canonicalPrimary, acceptanceYear), 0f, 1f);
				} else genreAcceptance = GetEffectiveGenreAcceptance(record.baseRecord.primaryGenre);
			}
			float artistHeat = CalculateArtistHeat(record.baseRecord.artistId, record.baseRecord.format, record);

			if (isAlbum) {
				var albumProfileStart = SimulationPerformanceProfiler.Begin();
				if (!albumSubstitutionByGenre.TryGetValue(record.baseRecord.primaryGenre, out float substitutionPropensity)) {
					substitutionPropensity = CompetitorManager.Instance?.CalculateSubstitutionPropensity(
						record.baseRecord.primaryGenre, year) ?? 0f;
					albumSubstitutionByGenre[record.baseRecord.primaryGenre] = substitutionPropensity;
				}
				AlbumSimulator.UpdateAlbum(record, label, artistHeat, substitutionPropensity);
				SimulationPerformanceProfiler.EndAlbumUpdate(albumProfileStart);
			}
			else ChartSimulator.UpdateRecord(record, label, genreAcceptance, artistHeat, SinglesRadioArtistHeat(record, artistHeat));
		}

		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.RecordState, stateProfileStart);
		// === STEP 2: Calculate regional sales ===
		// The frozen route intentionally remains byte-for-byte the former immediate
		// commit path.  Common clearing is enabled only after the live boundary.
		// §9u: log the position this week's demand reads, so a region exposed late can relive the record's rise.
		if (genreMarketLive && RegionalFitExposure.Relive)
			foreach (var record in allRecords) RegionalFitExposure.NotePosition(record, GetInternalPreviousPosition(record));
		if (genreMarketLive && LocalRetailExposure.TakeSeed()) UpdateLocalSalesRanks();
		if (genreMarketLive) LocalRetailExposure.BeginWeek();
		if (genreMarketLive) {
			CalculateLiveRegionalSalesWithMarketClearing(year, month, triggerEvents, acceptanceYear,
				singleOpportunityNormalization);
		} else foreach (var record in allRecords) {
			int totalSales = 0;
			float quality = record.GetQuality();
			AILabel label = GetLabelById(record.baseRecord.labelId);
			bool isAlbum = record.baseRecord.format == ReleaseFormat.Album;
			float legacyMomentum = genreMarketLive && !isAlbum ? GetGenreMomentum(record.baseRecord.primaryGenre) : 0f;
			float legacyNationalAcceptance = !genreMarketLive && !isAlbum ? GetEffectiveGenreAcceptance(record.baseRecord.primaryGenre) : 1f;

			foreach (var region in allRegions) {
				if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData regionalData)) {
					regionalData = new RegionalRecordData(region.regionId);
					record.regionalData[region.regionId] = regionalData;
				}

				// Albums do not consume this argument. Avoid resolving seven unused
				// acceptances per album, and retain the single's routed result for radio.
				float blendedAcceptance = 1f;
				if (!isAlbum) {
					blendedAcceptance = genreMarketLive
						? GenreAcceptanceService.GetRegionalDemandAcceptance(record.baseRecord.primaryGenre, record.baseRecord.secondaryGenre, region, acceptanceYear, legacyMomentum)
						: (region.GetGenreAcceptance(record.baseRecord.primaryGenre, acceptanceYear) * 0.6f) + (legacyNationalAcceptance * 0.4f);
					if (genreMarketLive) {
						regionalData.genreMarketAcceptanceWeek = currentChartWeek;
						regionalData.genreDemandAcceptanceThisWeek = blendedAcceptance;
						regionalData.genreRadioOpportunityThisWeek = GenreAcceptanceService.GetRegionalRadioOpportunity(
							record.baseRecord.primaryGenre, region, acceptanceYear, blendedAcceptance);
					}
				}

				int regionalSales = isAlbum
					? AlbumSimulator.CalculateRegionalSales(record, region, regionalData, year, month, triggerEvents, label)
					: ChartSimulator.CalculateRegionalSales(
						record,
						region,
						regionalData,
						quality,
						blendedAcceptance,
						year,
						month,
						triggerEvents,
						GetInternalPreviousPosition(record),
						label,
						genreMarketLive && !record.cohortOpportunityColdStartFallback ? record.cohortOpportunityNormalizer : singleOpportunityNormalization
					);

				if (PlayerDesk.LegalDemand(record.baseRecord, region.regionId) is var legal and not 1f) regionalSales = Mathf.RoundToInt(regionalSales * legal);
				regionalData.unitsInStores = Mathf.Max(0, regionalData.unitsInStores - regionalSales);
				regionalData.unitsSoldThisWeek = regionalSales;
				regionalData.feedbackUnitsDelta = 0;
				regionalData.unitsSoldTotal += regionalSales;

				totalSales += regionalSales;
			}

			ChartSimulator.FinalizeWeeklySales(record, totalSales);
			if (record.baseRecord.format != ReleaseFormat.Album) ChartSimulator.UpdateSaturation(record, allRegions);
		}

		// Demand evidence is evaluated before replenishment so inventory exhaustion
		// cannot masquerade as audience growth.
		foreach (var record in allRecords) {
			if (record.baseRecord.format == ReleaseFormat.Album) continue;
			UpdateLocalLifecycle(record);
			UpdateRegionalBreakoutState(record, year);
			if (genreMarketLive) CityReach.Spread(record);
			// Regional sync 5a: arrival reads this week's breakout state and last week's chart, before restock.
			if (RegionalAudience.RegionalArrival && genreMarketLive) {
				AILabel arrivalLabel = GetLabelById(record.baseRecord.labelId);
				foreach (MarketRegion region in allRegions)
					if (record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data))
						RegionalAudience.TryArrive(record, data, arrivalLabel);
			}
		}

		// === STEP 2.5: RESTOCK HOT RECORDS ===
		var restockProfileStart = SimulationPerformanceProfiler.Begin();
		RestockHotRecords();
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.Restock, restockProfileStart);

		// Payola ledger tick (radio doc d): decay/expire arrangements and adjudicate scandal before the
		// playlist meeting reads the boost cache. Inert while there are no player arrangements.
		payolaLedger?.Tick(currentChartWeek, year, month);

		// Rolodex Phase 3: cultivated label rapport fades if it isn't renewed. Inert while no station's
		// labelRapport dictionary has an entry (i.e. every AI-only headless run).
		stationNetwork?.DecayLabelRapport();

		// === STEP 2.75: REPORTER PLAYLIST MEETING ===
		// Reporter stations re-cut their playlists against this week's settled sales, BEFORE the radio
		// aggregation reads them (design doc a 3.1). Uses the network's own RNG, so while
		// REPORTER_PANEL_WEIGHT is 0 this is computed-but-unconsumed and simulation output is unchanged.
		if ((RegionalAudience.LocalRadioFatigue || RegionalFitExposure.Enabled || StationRegionalSupport.Enabled ||
			LocalRetailExposure.Enabled) && genreMarketLive) UpdateLocalSalesRanks();
		var playlistProfileStart = SimulationPerformanceProfiler.Begin();
		stationNetwork?.UpdatePlaylists(allRecords, allRegions, currentChartWeek, year);
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.Playlists, playlistProfileStart);

		// === STEP 3: Update regional awareness/radio ===
		var regionalStateProfileStart = SimulationPerformanceProfiler.Begin();
		foreach (var record in allRecords) {
			if (record.baseRecord.format == ReleaseFormat.Album) {
				foreach (var data in record.regionalData.Values) AlbumSimulator.UpdateRegionalState(record, data);
			} else {
				UpdateRecordRegionalData(record);
				ApplyBreakoutDiscovery(record);
			}
		}
		// --cell-exposure: the week's hearing goes into each act's demographic cells. Off: nothing.
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.CellExposure))
			CellExposure.Settle(currentChartWeek, year, allRegions, stationNetwork, ArtistManager.Instance);

		// === STEP 4: Calculate chart points ===
		RegionalRadioBuildObserve.Flush();
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.RegionalState, regionalStateProfileStart);
		var rankingProfileStart = SimulationPerformanceProfiler.Begin();
		// The week's survey is drawn first and cached on each record. Billboard polled about 110
		// outlets by hand rather than counting units, so the published score is a sample. Drawing here
		// -- once per record, before anything reads a point total -- is what keeps the ranking, the
		// mid-chart exit log and the audit telemetry all looking at the same numbers.
		var chartPoints = new Dictionary<RecordRuntimeData, float>();
		var rankingSingles = rankingSinglesScratch;
		rankingSingles.Clear();
		for (int i = 0; i < allRecords.Count; i++) {
			RecordRuntimeData record = allRecords[i];
			if (record.baseRecord.format == ReleaseFormat.Album) continue;
			rankingSingles.Add(record);
			record.surveySampleThisWeek = ChartSimulator.DrawSurveySample(record.unitsThisWeek, record);
		}
		// --chart-regional-rank: each region's ranked sales list, scored once before any point total is read. Off: nothing.
		RegionalChartRank.UpdateWeek(allRecords, allRegions);
		var rawRankingPairs = rawRankingScratch;
		rawRankingPairs.Clear();
		for (int i = 0; i < rankingSingles.Count; i++) {
			RecordRuntimeData record = rankingSingles[i];
			float points = ChartSimulator.CalculateChartPoints(record, allRegions);
			if (record.unitsThisWeek == 0 && points > 0) points *= 0.1f;
			if (points > 0) {
				chartPoints[record] = points;
				rawRankingPairs.Add((record, points, record.unitsThisWeek));
			}
		}

		// === STEP 5: Sort by points ===
		rawRankingPairs.Sort((a, b) => {
			int cmp = b.Points.CompareTo(a.Points);
			return cmp != 0 ? cmp : b.Units.CompareTo(a.Units);
		});
		var rawRanking = new List<RecordRuntimeData>(rawRankingPairs.Count);
		for (int i = 0; i < rawRankingPairs.Count; i++) rawRanking.Add(rawRankingPairs[i].Record);
		// --chart-faller-report-depth: singles past their sales peak and ranked below the depth go unreported. Off: unchanged.
		var reported = ChartFallerReportDepth.Filter(rawRanking);
		if (fillOpeningChart && reported.Count < chartSize && reported.Count < rawRanking.Count) {
			// The opening issue has no live releases to fill out its survey. Use the strongest available fallers.
			var included = reported.ToHashSet();
			var backfill = rawRanking.Where(record => !included.Contains(record)).Take(chartSize - reported.Count).ToArray();
			included.UnionWith(backfill);
			reported = rawRanking.Where(included.Contains).ToList();
		}
		rawRanking = reported;

		// Rank by the best of raw position and the sales-gated inertia cap. This
		// preserves relative point order when no record qualifies for protection.
		var inertiaRanking = inertiaRankingScratch;
		inertiaRanking.Clear();
		for (int i = 0; i < rawRanking.Count; i++) {
			RecordRuntimeData record = rawRanking[i];
			int previousPosition = GetInternalPreviousPosition(record);
			int rawPosition = i + 1;
			inertiaRanking.Add((record, rawPosition, ChartSimulator.GetInertiaPositionCap(record, previousPosition, rawPosition)));
		}
		inertiaRanking.Sort((a, b) => {
			int cmp = a.EffectivePosition.CompareTo(b.EffectivePosition);
			return cmp != 0 ? cmp : a.RawPosition.CompareTo(b.RawPosition);
		});
		int sortedCount = Math.Min(chartSize + BubblingUnderSize, inertiaRanking.Count);
		var sortedByPoints = new List<RecordRuntimeData>(sortedCount);
		for (int i = 0; i < sortedCount; i++) sortedByPoints.Add(inertiaRanking[i].Record);

		LogMidChartExits(chartPoints, rawRanking, sortedByPoints);

		// === STEP 6: Apply position calculations ===
		AssignChartPositions(sortedByPoints, triggerEvents);
		// Regional sync §9s: spread fit exposure on this week's local sales ranks and chart positions.
		if (genreMarketLive) RegionalFitExposure.UpdateWeek(allRecords, GetLabelById,
			(recordId, regionId) => stationNetwork?.HasSustainedSupport(recordId, regionId) == true,
			FameGatekeepers.RequestExposureBridge
				? (recordId, regionId) => stationNetwork?.HasRequestContinuation(recordId, regionId) == true : null);
		currentChart = sortedByPoints.Take(chartSize).ToList();
		// --town-charts: the week's sales divided over the towns, for the trade paper. Nothing in the market reads it. Off: nothing.
		if (genreMarketLive) TownSales.Settle(this, allRecords, currentChartWeek, year);
		OnChartCalculated?.Invoke(new List<RecordRuntimeData>(currentChart));

		int albumChartSize = GetAlbumChartSize(TimeManager.Instance?.CurrentDate ?? new GameDate(year, 1, 1));
		Func<RecordRuntimeData, float> albumPoints = AlbumSimulator.CalculateChartPoints;
		var albumPointsCache = albumPointsCacheScratch;
		albumPointsCache.Clear();
		// --album-chart-blend: rank LPs on a trailing blend of their weekly points. Off: not read.
		if (AlbumChartBlend.Enabled) {
			for (int i = 0; i < allRecords.Count; i++) {
				RecordRuntimeData record = allRecords[i];
				if (record.baseRecord.format != ReleaseFormat.Album) continue;
				float rawPts = AlbumSimulator.CalculateChartPoints(record);
				if (AlbumChartBlend.FloorsRaw) albumPointsCache[record] = rawPts;
				bool seed = AlbumChartBlend.Seeds(record.albumChartBlendSeen, record.weeksSinceRelease);
				record.albumChartBlend = AlbumChartBlend.Next(record.albumChartBlend, rawPts, seed);
				// --act-lp-audience-net-credit: the same trailing blend over the net points. Off: not written.
				if (ActLpAudience.NetCredit) record.albumActNetBlend = AlbumChartBlend.Next(record.albumActNetBlend, ActNetAlbumPoints(record), seed);
				record.albumChartBlendSeen = true;
			}
			albumPoints = record => record.albumChartBlend;
			// --album-chart-blend-floors-raw: keep the unblended sales rank for the album demand's chart reads.
			if (AlbumChartBlend.FloorsRaw) {
				var rawAlbums = albumRankingScratch;
				rawAlbums.Clear();
				for (int i = 0; i < allRecords.Count; i++) {
					RecordRuntimeData record = allRecords[i];
					if (record.baseRecord.format == ReleaseFormat.Album) rawAlbums.Add(record);
				}
				RankRawAlbums(rawAlbums, albumPointsCache, albumChartSize);
			}
		}
		var albumRanking = albumRankingScratch;
		BuildAlbumRanking(allRecords, albumRanking, albumPointsCache);
		int albumTake = Math.Min(albumChartSize + BubblingUnderSize, albumRanking.Count);
		var albumRankingList = new List<RecordRuntimeData>(albumTake);
		for (int i = 0; i < albumTake; i++) albumRankingList.Add(albumRanking[i]);
		// --act-lp-audience-net-credit: each LP's position net of its act-audience buyers, read by the act's career. Off: not run.
		if (ActLpAudience.NetCredit) AssignActNetAlbumPositions(allRecords, albumRankingList, albumPoints, albumChartSize);
		AssignChartPositions(albumRankingList, triggerEvents, ReleaseFormat.Album, albumChartSize, albumBubblingUnderPositions);
		currentAlbumChart = albumRankingList.Take(albumChartSize).ToList();
		OnAlbumChartCalculated?.Invoke(new List<RecordRuntimeData>(currentAlbumChart));
		OfferAlbumChartToLandmarkRule(year);
		UpdateRecordRelevanceClocks();
		previousChartPoints = chartPoints;
		SimulationPerformanceProfiler.EndSimulateWeek(profileStart);
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.ChartRanking, rankingProfileStart);
	}

	private void CalculateLiveRegionalSalesWithMarketClearing(int year, int month, bool triggerEvents,
		float acceptanceYear, float singleOpportunityNormalization) {
		using var demandCache = GenreAcceptanceService.MemoizeRegionalDemand();
		BoundedAudienceProbe.PrepareWeek(allRecords, allRegions, currentChartWeek);
		ActLpAudience.AdvanceWeek(currentChartWeek);
		SinglesPhenomenon.AdvanceWeek(currentChartWeek);
		lastMarketClearingSummaries.Clear();
		lastMarketSpilloverTransfers.Clear();
		var intentsByRegion = intentsByRegionScratch;
		foreach (MarketRegion region in allRegions) {
			if (!intentsByRegion.TryGetValue(region.regionId, out var list))
				intentsByRegion[region.regionId] = list = new List<MarketIntent>(allRecords.Count);
			else list.Clear();
		}
		localPromotionShift.Clear();
		BudgetLpChannel.Prepare(allRecords, GetLabelById, currentChartWeek);
		bool applyFollowerIntent = MediaFollowerDemand.PurchaseIntentCausal;
		bool evaluateFollowerGrant = applyFollowerIntent || MediaFollowerDemand.Shadow;
		if (MediaFollowerDemand.Active)
			MediaAtmosphereService.PrepareFollowerDemand(allRecords, currentChartWeek, TimeManager.Instance?.CurrentDate ?? new GameDate(year, month, 1));
		int intentCount = 0;
		// Demand evaluation deliberately retains record-major / region-minor order so
		// the existing sales jitter consumes precisely the same RNG sequence.
		StatureObservation.BeginFollowerLaunchWeek();
		var demandProfileStart = SimulationPerformanceProfiler.Begin();
		foreach (RecordRuntimeData record in allRecords) {
			float quality = record.GetQuality();
			AILabel label = GetLabelById(record.baseRecord.labelId);
			bool isAlbum = record.baseRecord.format == ReleaseFormat.Album;
			float legacyMomentum = !isAlbum ? GetGenreMomentum(record.baseRecord.primaryGenre) : 0f;
			RegionalAudience.PrepareCampaignAudience(record, allRegions);
			int recordIntentStart = intentCount;
			localPromotionLimits.Clear();
			foreach (MarketRegion region in allRegions) {
				if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) {
					data = new RegionalRecordData(region.regionId);
					record.regionalData[region.regionId] = data;
				}
				float blendedAcceptance = 1f;
				if (!isAlbum) {
					blendedAcceptance = GenreAcceptanceService.GetRegionalDemandAcceptance(record.baseRecord.primaryGenre,
						record.baseRecord.secondaryGenre, region, acceptanceYear, legacyMomentum);
					data.genreMarketAcceptanceWeek = currentChartWeek;
					data.genreDemandAcceptanceThisWeek = blendedAcceptance;
					data.genreRadioOpportunityThisWeek = GenreAcceptanceService.GetRegionalRadioOpportunity(
						record.baseRecord.primaryGenre, region, acceptanceYear, blendedAcceptance);
				}
				ReplayDemandObserver?.Invoke("before-demand", record, region, data, 0);
				int serviceable = isAlbum
					? AlbumSimulator.CalculateRegionalSales(record, region, data, year, month, triggerEvents, label)
					: ChartSimulator.CalculateRegionalSales(record, region, data, quality, blendedAcceptance, year, month,
					triggerEvents, GetInternalPreviousPosition(record), label,
					record.cohortOpportunityColdStartFallback ? singleOpportunityNormalization : record.cohortOpportunityNormalizer);
				int physicalLimit = PostRationStockClip.SkipsShelfCap(!isAlbum) ? int.MaxValue
					: PostRationStockClip.SkipsIntentClip(!isAlbum) ? data.storeCapacityThisWeek
					: Mathf.Min(data.unitsInStores, data.storeCapacityThisWeek);
				float legal = PlayerDesk.LegalDemand(record.baseRecord, region.regionId);
				if (legal != 1f) {
					serviceable = Mathf.RoundToInt(serviceable * legal);
					// Nobody buys past a court order, however loyal.
					if (legal < 1f) physicalLimit = Mathf.Min(physicalLimit, serviceable);
				}
				serviceable = Mathf.Clamp(serviceable, 0, Mathf.Max(0, physicalLimit));
				// Followers buy on sight (CelebrityFanbaseDesign.md §2.4): their launch intent joins the title's, inside
				// its physical limit, before the format budgets clear. Shadow only books what they asked for. An LP's
				// grant waits for the region's LP intent to be known, then displaces other LP buyers (below).
				int fanGranted = 0, observedFollowerGrant = 0;
				float observedFollowerIntent = 0f;
				if (MediaFollowerDemand.Active) {
					float fans = MediaAtmosphereService.FollowerIntent(record.baseRecord.recordId, region.regionId);
					observedFollowerIntent = fans;
					fans = ArtistFanbase.FollowerIntentBeyondFans(record, region.regionId, fans);
					// Launch followers already sit in the likes and fan cohorts for this single.
					bool coveredByAudience = FanAttachment.RungResponseApplies(record.baseRecord)
						&& record.fanAudience?.regions.TryGetValue(region.regionId, out var audience) == true
						&& audience.likeHeads.HasValue;
					if (fans > 0f && !coveredByAudience) {
						int granted = evaluateFollowerGrant ? MediaFollowerDemand.Grant(serviceable, physicalLimit, fans) : 0;
						observedFollowerGrant = granted;
						MediaAtmosphereService.RecordFollowerGrant(record.baseRecord.recordId, fans, granted);
						if (applyFollowerIntent) {
							if (isAlbum) fanGranted = granted;
							else serviceable += granted;
						}
					}
				}
				if (FanAttachment.MatchedAudit && !isAlbum) {
					data.matchedFollowerIntent = observedFollowerIntent;
					data.matchedGrantLimit = physicalLimit;
				}
				serviceable = BoundedAudienceProbe.CapServiceable(data, serviceable);
				data.serviceableIntentThisWeek = serviceable;
				ReplayDemandObserver?.Invoke("after-demand", record, region, data, serviceable);
				data.marketDisplacedDemandThisWeek = 0;
				data.stockBackordersThisWeek = 0;
				MarketIntent intent;
				if (intentCount < marketIntentScratch.Count) intent = marketIntentScratch[intentCount];
				else marketIntentScratch.Add(intent = new MarketIntent());
				intentCount++;
				intent.Record = record; intent.Data = data; intent.Serviceable = serviceable;
				intent.AttachmentRequest = FanAttachment.Enabled && !isAlbum ? AttachmentRequest(intent) : 0;
				intent.SpilloverCleared = intent.Cleared = 0; intent.Fraction = 0f; intent.FanGranted = fanGranted; intent.FanDisplaced = 0;
				intent.PreShift = -1; intent.FeedbackUnits = -1;
				intent.ObservedFollowerIntent = observedFollowerIntent; intent.ObservedFollowerGrant = observedFollowerGrant;
				// Always estimated under causal intent: the following ledger logs follower self-recruitment either way, and
				// subtracts these units from recruiting only under the recruit-from-new-buyers switches.
				intent.FollowerPurchaseShare = applyFollowerIntent && !isAlbum && serviceable > 0
					? (float)observedFollowerGrant / serviceable : 0f;
				intentsByRegion[region.regionId].Add(intent);
				localPromotionLimits.Add(Mathf.Max(0, physicalLimit - intent.AttachmentRequest));
			}
			// --local-promotion (§98): the label's own push moves this single's intent toward its footprint, its national
			// intent held. Never runs when off, for LPs, player records or a whole-map footprint.
			if (!isAlbum && LocalPromotion.Enabled && LocalPromotion.Shifts(record, label)) {
				localPromotionServiceable.Clear(); localPromotionRegions.Clear();
				for (int i = recordIntentStart; i < intentCount; i++) {
					localPromotionServiceable.Add(marketIntentScratch[i].Serviceable - marketIntentScratch[i].AttachmentRequest);
					localPromotionRegions.Add(marketIntentScratch[i].Data.regionId);
				}
				int[] shifted = LocalPromotion.Shift(label, localPromotionRegions, localPromotionServiceable, localPromotionLimits);
				for (int i = recordIntentStart; i < intentCount; i++) {
					MarketIntent shiftedIntent = marketIntentScratch[i];
					int before = shiftedIntent.Serviceable;
					int value = shifted[i - recordIntentStart] + shiftedIntent.AttachmentRequest;
					if (value == shiftedIntent.Serviceable) continue;
					if (shiftedIntent.FollowerPurchaseShare > 0f && value > 0)
						shiftedIntent.FollowerPurchaseShare = Mathf.Min(1f, shiftedIntent.FollowerPurchaseShare * shiftedIntent.Serviceable / value);
					shiftedIntent.PreShift = shiftedIntent.Serviceable;
					shiftedIntent.Serviceable = value;
					shiftedIntent.Data.serviceableIntentThisWeek = value;
					string shiftRegion = shiftedIntent.Data.regionId;
					localPromotionShift[shiftRegion] = (localPromotionShift.TryGetValue(shiftRegion, out long prior) ? prior : 0L)
						+ value - before;
				}
			}
		}

		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.RegionalDemand, demandProfileStart);
		// Drop unused tails immediately so a shrinking market cannot pin retired records.
		if (marketIntentScratch.Count > intentCount) marketIntentScratch.RemoveRange(intentCount, marketIntentScratch.Count - intentCount);
		if (applyFollowerIntent) ApplyFollowerAlbumIntent(intentsByRegion);
		// Media's one demand writer (§12.3): after serviceable intent and physical limits, before format budgets.
		if (MediaDemand.Active && MediaAtmosphereService.HasDemandRequests) ApplyMediaDemand(intentsByRegion, year);
		var clearingProfileStart = SimulationPerformanceProfiler.Begin();
		var summariesByRegion = summariesByRegionScratch;
		summariesByRegion.Clear();
		var unseasonalBaseByRegion = new Dictionary<string, int>(StringComparer.Ordinal);
		float singleCapMult = MarketSeasonality.GetSingleCapacityMultiplier(year, month, triggerEvents);
		float albumCapMult = MarketSeasonality.GetAlbumCapacityMultiplier(year, month, triggerEvents);
		long nationalAlbumChannelCapacity = RecordClubChannel.HoldUnits ? NationalAlbumChannelCapacity(allRegions, year) : 0L;
		var unseasonalBaseByRegion = new Dictionary<string, int>(StringComparer.Ordinal);
		float singleCapMult = MarketSeasonality.GetSingleCapacityMultiplier(year, month, triggerEvents);
		float albumCapMult = MarketSeasonality.GetAlbumCapacityMultiplier(year, month, triggerEvents);
		// Stage A: retain the accepted common local clearing unchanged.
		foreach (MarketRegion region in allRegions) {
			List<MarketIntent> intents = intentsByRegion[region.regionId];
			int unseasonalBaseCapacity = Mathf.Max(0, Mathf.RoundToInt(region.EconomicPopulation * 1_000_000f * region.GetBuyingPopulationPercentage()
				* WeeklyRegionalPurchaseCapacityMultiplier));
			unseasonalBaseByRegion[region.regionId] = unseasonalBaseCapacity;
			int baseCapacity = Mathf.Max(0, Mathf.RoundToInt(unseasonalBaseCapacity * singleCapMult));
			float albumChannelMaturity = AlbumModel.GetRetailFulfillmentMaturity(year);
			float albumEra = region.GetAlbumDemandEraProgress(year);
			float albumChannelShare = albumChannelMaturity *
				(AlbumChannelShareEraC0 + AlbumChannelShareEraC1 * albumEra + AlbumChannelShareEraC2 * albumEra * albumEra);
			int albumChannelCapacity = Mathf.RoundToInt(unseasonalBaseCapacity * albumChannelShare * albumCapMult);
			if (RecordClubChannel.HoldUnits) albumChannelCapacity = RecordClubChannel.HeldAlbumChannelCapacity(albumChannelCapacity,
				nationalAlbumChannelCapacity, year);
			int capacity = baseCapacity + albumChannelCapacity;
			var summary = new MarketClearingRegionalSummary {
				RegionId = region.regionId,
				BasePurchaseCapacity = baseCapacity,
				AlbumChannelCapacity = albumChannelCapacity,
				PurchaseCapacity = capacity
			};
			foreach (MarketIntent intent in intents) {
				bool album = intent.Record.baseRecord.format == ReleaseFormat.Album;
				summary.ActiveIntentCount += intent.Serviceable > 0 ? 1 : 0;
				if (album) {
					summary.RawAlbumDemand += intent.Data.rawDemandThisWeek;
					summary.ServiceableAlbumIntent += intent.Serviceable;
				}
				else { summary.RawSingleDemand += intent.Data.rawDemandThisWeek; summary.ServiceableSingleIntent += intent.Serviceable; }
				if (!PostRationStockClip.Reallocate || album) summary.PhysicalBackorders += intent.Data.unitsBackordered;
			}
			// --local-promotion moves single buyers between labels, not between formats: the split reads pre-shift intent.
			long promotionShift = localPromotionShift.TryGetValue(region.regionId, out long shiftDelta) ? shiftDelta : 0L;
			FormatClearingBudget budget = CalculateFormatClearingBudget(
				Mathf.RoundToInt(summary.ServiceableSingleIntent - promotionShift),
				Mathf.RoundToInt(summary.ServiceableAlbumIntent), baseCapacity,
				CalculateAlbumIntentOverlapPressure(albumChannelMaturity), albumChannelMaturity,
				albumChannelCapacity);
			// Retrenchment of the LP purchase budget is lost purchasing, not spare
			// capacity that Singles or cross-region spillover can claim back.
			int albumBudget = AlbumSalesVolume.Budget(budget.Album);
			capacity -= budget.Album - albumBudget;
			// The Majors' off-chart base buys from the same singles purse; spillover cannot reclaim it either.
			int singleBudget = RetailPurchaseEnvelope.SingleBudget(MajorOffChartSingles.HeldSingleBudget(budget.Single));
			capacity -= budget.Single - singleBudget;
			summary.PurchaseCapacity = capacity;
			budget = new FormatClearingBudget(singleBudget, albumBudget, budget.EffectiveAlbum);
			summary.SingleFormatBudget = budget.Single;
			summary.AlbumFormatBudget = budget.Album;
			summary.EffectiveAlbumIntent = budget.EffectiveAlbum;
			summary.AlbumOverlapPressure = CalculateAlbumIntentOverlapPressure(albumChannelMaturity);
			singleScratch.Clear();
			albumScratch.Clear();
			for (int i = 0; i < intents.Count; i++) {
				MarketIntent intent = intents[i];
				ReleaseFormat fmt = intent.Record.baseRecord.format;
				if (fmt == ReleaseFormat.Single) singleScratch.Add(intent);
				else if (fmt == ReleaseFormat.Album) albumScratch.Add(intent);
			}
			AllocateLocalSingles(singleScratch, budget.Single, summary);
			AllocateProportionalLocal(albumScratch, budget.Album);
			int localClearedTotal = 0;
			checked {
				for (int i = 0; i < intents.Count; i++) {
					MarketIntent intent = intents[i];
					intent.Data.localClearedThisWeek = intent.Cleared;
					if (intent.Record.baseRecord.format == ReleaseFormat.Album) summary.LocalClearedAlbumUnits += intent.Cleared;
					else summary.LocalClearedSingleUnits += intent.Cleared;
					localClearedTotal += intent.Cleared;
				}
			}
			summary.LocalClearedUnits = localClearedTotal;
			summary.UnusedAfterLocal = Mathf.Max(0, capacity - summary.LocalClearedUnits);
			// The shared policy keeps unused LP purchasing in the LP purse. Only
			// genuinely idle Single purchasing can back an additional Single sale.
			int portable = RetailPurchaseEnvelope.Enabled
				? Math.Max(0, RetailPurchaseEnvelope.SingleBudget(MajorOffChartSingles.HeldSingleBudget(baseCapacity)) - summary.LocalClearedSingleUnits)
				: summary.UnusedAfterLocal;
			summary.ExportBudget = CalculateSpilloverExportBudget(portable);
			summary.ImportLimit = RetailPurchaseEnvelope.Enabled
				? (int)Math.Floor(RetailPurchaseEnvelope.SingleBudget(MajorOffChartSingles.HeldSingleBudget(baseCapacity)) * .03)
				: Mathf.FloorToInt(capacity * SpilloverMaximumImportShare);
			summariesByRegion[region.regionId] = summary;
		}

		// Stage B: a deterministic maximum flow over the one-hop region graph. The reallocation probe offers only
		// deliverable single orders here, after the local purse has already funded and recorded any physical shortfalls.
		// Donors and recipients are disjoint after local clearing, so no capacity can
		// be forwarded through an intermediate market in the same week.
		ApplyBoundedRegionalSpillover(intentsByRegion, summariesByRegion);
		// PostRationStockClip: a single's units, not its intent, are bounded by the copies on the shelves. Singles are
		// settled once local clearing and spillover are done, so the clip runs here, before any LP step reads them.
		if (PostRationStockClip.Enabled && !PostRationStockClip.Reallocate)
			foreach (var pair in summariesByRegion)
				foreach (MarketIntent intent in intentsByRegion[pair.Key]) {
					if (intent.Record.baseRecord.format == ReleaseFormat.Album) continue;
					int local = intent.Data.localClearedThisWeek, spillBefore = intent.SpilloverCleared;
					int removed = PostRationStockClip.ClipCleared(ref intent.Cleared, ref intent.SpilloverCleared, ref local,
						ref intent.Data.unitsBackordered,
						PostRationStockClip.UnitLimit(intent.Data.unitsInStores, intent.Data.storeCapacityThisWeek));
					if (removed == 0) continue;
					int spill = spillBefore - intent.SpilloverCleared, localRemoved = intent.Data.localClearedThisWeek - local;
					intent.Data.localClearedThisWeek = local;
					pair.Value.SpilloverClearedUnits -= spill;
					pair.Value.LocalClearedSingleUnits -= localRemoved; pair.Value.LocalClearedUnits -= localRemoved;
				}
		if (LpCapacityScreen.Audit) foreach (var pair in summariesByRegion) ApplyAdditionalLpCapacity(intentsByRegion[pair.Key], pair.Value);

		if (BudgetLpChannel.Enabled) {
			var pending = intentsByRegion.ToDictionary(p => p.Key, p => p.Value.ToDictionary(i => i.Record, i => i.Cleared));
			void AllocateStoreCohort(string regionId, int target) {
				var albums = intentsByRegion[regionId].Where(i => i.Record.baseRecord.format == ReleaseFormat.Album)
					.OrderBy(i => i.Record.baseRecord.recordId, StringComparer.Ordinal).ToList();
				int before = albums.Sum(i => i.Cleared);
				if (target < 0 || target > before) throw new InvalidOperationException("Invalid shared LP store cohort.");
				int[] allocated = RetailPurchaseEnvelope.Allocate(albums.Select(i => (double)i.Cleared).ToArray(), target);
				var summary = summariesByRegion[regionId];
				for (int i = 0; i < albums.Count; i++) {
					var intent = albums[i]; int remove = intent.Cleared - allocated[i];
					int spill = Math.Min(remove, intent.SpilloverCleared), local = remove - spill;
					intent.Cleared -= remove; intent.SpilloverCleared -= spill;
					intent.Data.localClearedThisWeek -= local;
					summary.SpilloverClearedUnits -= spill;
					summary.LocalClearedAlbumUnits -= local; summary.LocalClearedUnits -= local;
					pending[regionId][intent.Record] = intent.Cleared;
				}
			}
			// --lp-purse-adult-weight: the national LP purse, shared out by adult buyers instead of each region's singles purse.
			// Read the unseasonal base capacity so album purses carry album seasonality (0.75-1.35), not single seasonality.
			var adultPurses = RetailPurchaseEnvelope.AdultWeighted
				? RetailPurchaseEnvelope.AdultWeightedBudgets(allRegions, region => unseasonalBaseByRegion[region.regionId], year) : null;
			RackJobberChannel.ClearWeek(allRecords, allRegions, GetLabelById, currentChartWeek, year, month, triggerEvents,
				(record, region) => pending[region].GetValueOrDefault(record),
				region => Mathf.RoundToInt((adultPurses != null ? adultPurses[region]
					: RetailPurchaseEnvelope.AlbumBudget(unseasonalBaseByRegion[region], year)) * albumCapMult), AllocateStoreCohort);
			foreach (var (region, intents) in intentsByRegion) {
				var summary = summariesByRegion[region];
				void RemoveStore(MarketIntent intent, int remove) {
					if (remove < 0 || remove > intent.Cleared) throw new InvalidOperationException("LP channel switch exceeds title's store buyers.");
					intent.Cleared -= remove;
					int spill = Math.Min(remove, intent.SpilloverCleared); intent.SpilloverCleared -= spill;
					int local = remove - spill; intent.Data.localClearedThisWeek -= local;
					summary.SpilloverClearedUnits -= spill;
					summary.LocalClearedAlbumUnits -= local; summary.LocalClearedUnits -= local;
				}
				long beforeStores = intents.Where(i => i.Record.baseRecord.format == ReleaseFormat.Album && !i.Record.baseRecord.isPlayerOwned).Sum(i => (long)i.Cleared);
				long budgetSwitched = 0;
				foreach (var group in intents.Where(i => i.Record.baseRecord.format == ReleaseFormat.Album && !i.Record.baseRecord.isPlayerOwned).GroupBy(i => i.Record.baseRecord.primaryGenre)) {
					foreach (var intent in group) RemoveStore(intent, LpChannelExperiment.FrontSwitches(region, intent.Record.baseRecord.recordId));
					int switchUnits = BudgetLpChannel.SwitchUnits(region, group.Key);
					budgetSwitched += switchUnits;
					var chosen = group.Select(i => (intent: i, eligible: LpChannelExperiment.BudgetEligible(region, i.Record.baseRecord.recordId, i.Cleared)))
						.Where(p => p.eligible > 0).OrderBy(p => p.intent.Record.baseRecord.recordId, StringComparer.Ordinal).ToList();
					int total = chosen.Sum(p => p.eligible), remaining = switchUnits;
					if (switchUnits > total) throw new InvalidOperationException("Budget switch exceeds store purchases.");
					// Cumulative proportional integer allocation conserves every switched buyer.
					long cumulative = 0; int allocated = 0;
					foreach (var (intent, eligible) in chosen) {
						cumulative += eligible;
						int to = (int)(cumulative * switchUnits / Math.Max(1, total)), remove = to - allocated;
						allocated = to; remaining -= remove; RemoveStore(intent, remove);
					}
					if (remaining != 0) throw new InvalidOperationException("Budget buyer transfer failed.");
				}
				LpChannelExperiment.Record(currentChartWeek, year, region, beforeStores, budgetSwitched,
					intents.Where(i => i.Record.baseRecord.format == ReleaseFormat.Album && !i.Record.baseRecord.isPlayerOwned).Sum(i => (long)i.Cleared));
			}
		}

		// --local-promotion-feedback=preshift (§103 diagnostic): a shifted single's sales are reported at its pre-shift
		// geography from here on; the clearing above is untouched. Never runs when off.
		// The §104 group split restates the same way; only the named readers see it.
		bool feedbackAll = LocalPromotion.Enabled && LocalPromotion.FeedbackPreShift;
		bool feedbackGroups = LocalPromotion.Enabled && LocalPromotion.AnyFeedbackGroup;
		if (feedbackAll || feedbackGroups) RestateLocalPromotionFeedback();
		bool feedbackSupply = feedbackAll || LocalPromotion.FeedbackOn(LocalPromotion.FeedbackGroup.Depletion);
		bool feedbackAudience = feedbackAll || LocalPromotion.FeedbackOn(LocalPromotion.FeedbackGroup.Audience);

		foreach (MarketRegion region in allRegions) {
			List<MarketIntent> intents = intentsByRegion[region.regionId];
			MarketClearingRegionalSummary summary = summariesByRegion[region.regionId];
			foreach (MarketIntent intent in intents) {
				bool album = intent.Record.baseRecord.format == ReleaseFormat.Album;
				// The units every reader below sees: the cleared units, or under the §103 diagnostic their restatement.
				// §104 split: `reported` (unitsSoldThisWeek) stays cleared; stock and the audience readers below take the
				// restatement when their group is on, the rest read it through LocalPromotion.Units.
				int restated = intent.FeedbackUnits >= 0 ? intent.FeedbackUnits : intent.Cleared;
				int reported = feedbackAll ? restated : intent.Cleared;
				int stockUnits = feedbackSupply ? restated : intent.Cleared;
				int audienceUnits = feedbackAudience ? restated : intent.Cleared;
				if (!album && FanAttachment.Enabled) {
					if (intent.Data.attachmentPriorityUnits > intent.Cleared)
						throw new InvalidOperationException("Attachment priority exceeded the single's cleared units.");
					intent.Data.attachmentActualUnits = intent.Cleared;
				}
				if (album) summary.ClearedAlbumUnits += intent.Cleared;
				else summary.ClearedSingleUnits += intent.Cleared;
				intent.Data.marketDisplacedDemandThisWeek = feedbackAudience && intent.FeedbackUnits >= 0
					? Math.Max(0, (intent.PreShift >= 0 ? intent.PreShift : intent.Serviceable) - audienceUnits - intent.Data.stockBackordersThisWeek)
					: intent.Serviceable - intent.Cleared - intent.Data.stockBackordersThisWeek;
				intent.Data.spilloverClearedThisWeek = intent.SpilloverCleared;
				summary.MarketDisplacedDemand += intent.Data.marketDisplacedDemandThisWeek;
				if (intent.Cleared > intent.Serviceable || intent.Cleared > intent.Data.unitsInStores || intent.Cleared > intent.Data.storeCapacityThisWeek)
					summary.InventoryViolationCount++;
				if (intent.Record.weeksSinceRelease == 1 && FameGatekeepers.OrdersApply(intent.Record.baseRecord))
					FameGatekeepers.Observe(ArtistManager.Instance?.GetArtist(intent.Record.baseRecord.artistId), region.regionId,
						currentChartWeek, intent.Data.unitsInStores, stockUnits);
				intent.Data.unitsInStores = Mathf.Max(0, intent.Data.unitsInStores - stockUnits);
				intent.Data.unitsSoldThisWeek = reported;
				if (feedbackGroups) {
					intent.Data.feedbackUnitsDelta = restated - reported;
					intent.Data.feedbackUnitsTotalDelta += restated - reported;
				}
				intent.Data.settledFollowerUnits = audienceUnits * intent.FollowerPurchaseShare;
				float nonOrganicFollowerUnits = intent.Data.settledFollowerUnits
					+ (!album && FanAttachment.Enabled ? intent.Data.attachmentPriorityUnits : 0);
				if (!album && ((OrganicSalesClock.Enabled && FanAttachment.OrganicClock) || FanAttachment.RegionalOrganicClock) &&
					intent.Record.weeksSinceRelease is >= 1 and <= 26 && intent.Record.fanAudience?.soundContinuity > 0 &&
					intent.Record.fanAudience.regions.TryGetValue(region.regionId, out var cohort) && cohort.likeHeads.HasValue) {
					float attachmentUnits = FanAttachment.SettledAttachmentUnits(cohort, intent.Cleared, intent.Data.attachmentPriorityUnits);
					if (FanAttachment.OrganicClock) nonOrganicFollowerUnits = intent.Data.settledFollowerUnits + attachmentUnits;
					if (FanAttachment.RegionalOrganicClock)
						intent.Data.organicUnitsThisWeek = OrganicSalesClock.Organic(reported, attachmentUnits);
				} else if (FanAttachment.RegionalOrganicClock) {
					intent.Data.organicUnitsThisWeek = null;
				}
				if (OrganicSalesClock.Enabled && nonOrganicFollowerUnits > 0f)
					followerUnitsThisWeek[intent.Record] = followerUnitsThisWeek.GetValueOrDefault(intent.Record) + nonOrganicFollowerUnits;
				StatureObservation.RecordFollowerLaunch(intent.Record.baseRecord, region.regionId, intent.ObservedFollowerIntent,
					intent.ObservedFollowerGrant, audienceUnits, applyFollowerIntent);
				ReplayDemandObserver?.Invoke("after-clearing", intent.Record, region, intent.Data, intent.Cleared);
				intent.Data.unitsSoldTotal += reported;
				if (!album) ActLpAudience.AddSingleUnits(intent.Record.baseRecord, region.regionId, feedbackAudience && intent.FeedbackUnits >= 0
					? audienceUnits : LocalPromotion.LedgerUnits(intent.Cleared, intent.Serviceable, intent.PreShift));
				if (!album) SinglesPhenomenon.AddSingleUnits(intent.Record.baseRecord, intent.Cleared);
			}
			int intentClearedSum = 0;
			checked { for (int i = 0; i < intents.Count; i++) intentClearedSum += intents[i].Cleared; }
			summary.ReconciliationDelta = intentClearedSum - summary.ClearedTotalUnits;
			if (applyFollowerIntent) BookFanDisplacedBuyers(intents, summary);
			if (LpCapacityScreen.Audit && summary.ClearedSingleUnits != summary.SingleBeforeLpAddition)
				throw new InvalidOperationException("LP-only purchasing changed same-state single allocation.");
			if (summary.LocalClearedUnits > summary.PurchaseCapacity || summary.ExportedCapacity > summary.ExportBudget ||
				summary.ImportedCapacity > summary.ImportLimit || summary.ImportedCapacity > summary.ServiceableTotalIntent - summary.LocalClearedUnits ||
				summary.ClearedTotalUnits > summary.ServiceableTotalIntent || summary.ClearedAlbumUnits > summary.AlbumFormatBudget ||
				summary.ReconciliationDelta != 0)
				summary.AllocationViolationCount++;
			lastMarketClearingSummaries.Add(summary);
			if (AdvanceOrderSellThrough.Enabled &&
				AdvanceOrderSellThrough.Rate(summary.ClearedSingleUnits, summary.ServiceableSingleIntent) is float sellThrough)
				regionalSingleSellThrough[region.regionId] = sellThrough;
			ReplayMarketObserver?.Invoke(summary);
		}
		// Rack jobbers sell to their own shoppers after the stores have cleared; their units bypass every summary above.
		if (!BudgetLpChannel.Enabled) RackJobberChannel.ClearWeek(allRecords, allRegions, GetLabelById, currentChartWeek, year, month, triggerEvents);
		foreach (RecordRuntimeData record in allRecords) {
			int totalSales = 0;
			checked { foreach (RegionalRecordData data in record.regionalData.Values) totalSales += data.unitsSoldThisWeek; }
			ChartSimulator.FinalizeWeeklySales(record, totalSales, followerUnitsThisWeek.GetValueOrDefault(record));
			if (record.baseRecord.format != ReleaseFormat.Album) ChartSimulator.UpdateSaturation(record, allRegions);
		}
		followerUnitsThisWeek.Clear();
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.MarketClearing, clearingProfileStart);
		PostRationStockClip.Report(currentChartWeek);
	}

	private static int AttachmentRequest(MarketIntent intent) {
		var record = intent.Record;
		var audience = record.fanAudience;
		if (record.weeksSinceRelease < 1 || record.weeksSinceRelease > (FandomExperiment.Purchases || FandomExperiment.Rush ? 6 : 3)
			|| audience == null || audience.soundContinuity <= 0
			|| !audience.regions.TryGetValue(intent.Data.regionId, out var fans)) return 0;
		int stock = PostRationStockClip.AvailableUnits(intent.Data.unitsInStores, intent.Data.storeCapacityThisWeek);
		return (int)Math.Min(Math.Floor(fans.priorityRaw), Math.Min(intent.Serviceable, stock));
	}

	private static void AllocateLocalSingles(List<MarketIntent> singles, int budget, MarketClearingRegionalSummary summary) {
		int priorityTotal = 0;
		if (FanAttachment.Enabled) {
			var requests = new List<MarketIntent>();
			foreach (MarketIntent intent in singles) {
				intent.Data.attachmentPriorityUnits = 0;
				if (intent.AttachmentRequest > 0) requests.Add(intent);
			}
			requests.Sort((a, b) => StringComparer.Ordinal.Compare(a.Record.baseRecord.recordId, b.Record.baseRecord.recordId));
			int[] assigned = RetailPurchaseEnvelope.Allocate(requests.Select(request => (double)request.AttachmentRequest).ToArray(), budget);
			for (int i = 0; i < assigned.Length; i++) {
				MarketIntent intent = requests[i];
				intent.Data.attachmentPriorityUnits = assigned[i];
				intent.Serviceable -= assigned[i];
				priorityTotal += assigned[i];
			}
		}
		AllocateProportionalLocal(singles, budget - priorityTotal, SinglesRationExponent.Exponent, phenomenon: true);
		if (PostRationStockClip.Reallocate) SettleLocalSingleStock(singles, summary);
		if (priorityTotal == 0) return;
		foreach (MarketIntent intent in singles) {
			intent.Serviceable += intent.Data.attachmentPriorityUnits;
			intent.Cleared += intent.Data.attachmentPriorityUnits;
		}
	}

	private static void SettleLocalSingleStock(List<MarketIntent> singles, MarketClearingRegionalSummary summary) {
		var orders = singles.Select(intent => new PostRationStockClip.LocalOrder(intent.Record.baseRecord.recordId,
			intent.Cleared, intent.Serviceable, intent.Data.unitsInStores - intent.Data.attachmentPriorityUnits,
			intent.Data.storeCapacityThisWeek - intent.Data.attachmentPriorityUnits)).ToArray();
		var settlements = PostRationStockClip.SettleLocal(orders);
		PostRationStockClip.RecordLocalSettlement(orders, settlements);
		for (int i = 0; i < singles.Count; i++) {
			MarketIntent intent = singles[i];
			var settlement = settlements[i];
			intent.Cleared = settlement.Cleared;
			intent.Data.stockBackordersThisWeek = settlement.Backorders;
			intent.Data.unitsBackordered += settlement.Backorders;
			summary.PhysicalBackorders += settlement.Backorders;
			if (!intent.Record.baseRecord.isPlayerOwned && intent.Record.weeksSinceRelease is >= 1 and <= 14)
				intent.Data.breakoutBackordersBeforeRestock = settlement.Backorders;
		}
	}

	private sealed class SpilloverFlowEdge {
		public int To, Reverse, Capacity, InitialCapacity;
		public string DonorRegionId, RecipientRegionId;
	}

	private static SpilloverFlowEdge AddSpilloverFlowEdge(List<SpilloverFlowEdge>[] graph, int from, int to, int capacity,
		string donorRegionId = null, string recipientRegionId = null) {
		var forward = new SpilloverFlowEdge { To = to, Reverse = graph[to].Count, Capacity = capacity,
			InitialCapacity = capacity, DonorRegionId = donorRegionId, RecipientRegionId = recipientRegionId };
		var reverse = new SpilloverFlowEdge { To = from, Reverse = graph[from].Count, Capacity = 0 };
		graph[from].Add(forward); graph[to].Add(reverse);
		return forward;
	}

	private void ApplyBoundedRegionalSpillover(Dictionary<string, List<MarketIntent>> intentsByRegion,
		Dictionary<string, MarketClearingRegionalSummary> summaries) {
		var donors = spilloverDonors; donors.Clear();
		var recipients = spilloverRecipients; recipients.Clear();
		foreach (MarketClearingRegionalSummary row in summaries.Values) {
			if (row.ExportBudget > 0) donors.Add(row);
			if (row.ImportLimit > 0 && GetAllocatableResidual(intentsByRegion[row.RegionId], row) > 0) recipients.Add(row);
		}
		if (donors.Count == 0 || recipients.Count == 0) return;
		donors.Sort((a, b) => string.CompareOrdinal(a.RegionId, b.RegionId));
		recipients.Sort((a, b) => string.CompareOrdinal(a.RegionId, b.RegionId));
		var donorIndex = spilloverDonorIndex; donorIndex.Clear();
		var recipientIndex = spilloverRecipientIndex; recipientIndex.Clear();
		for (int i = 0; i < donors.Count; i++) donorIndex[donors[i].RegionId] = i + 1;
		for (int i = 0; i < recipients.Count; i++) recipientIndex[recipients[i].RegionId] = i + 1 + donors.Count;
		int source = 0, sink = donors.Count + recipients.Count + 1;
		var graph = spilloverGraphScratch;
		int nodeCount = sink + 1;
		if (nodeCount > spilloverParentNode.Length) {
			spilloverParentNode = new int[nodeCount];
			spilloverParentEdge = new int[nodeCount];
		}
		if (nodeCount > graph.Length) {
			graph = BuildSpilloverGraph(nodeCount);
		} else {
			for (int i = 0; i < nodeCount; i++) graph[i].Clear();
		}
		for (int i = 0; i < donors.Count; i++) {
			MarketClearingRegionalSummary donor = donors[i];
			AddSpilloverFlowEdge(graph, source, donorIndex[donor.RegionId], donor.ExportBudget);
		}
		for (int i = 0; i < recipients.Count; i++) {
			MarketClearingRegionalSummary recipient = recipients[i];
			int residual = GetAllocatableResidual(intentsByRegion[recipient.RegionId], recipient);
			AddSpilloverFlowEdge(graph, recipientIndex[recipient.RegionId], sink, Mathf.Min(residual, recipient.ImportLimit));
		}
		var transferEdges = spilloverTransferEdges; transferEdges.Clear();
		for (int i = 0; i < donors.Count; i++) {
			MarketClearingRegionalSummary donor = donors[i];
			int donorNode = donorIndex[donor.RegionId];
			string[] neighbors = GetNeighborRegionIds(donor.RegionId);
			for (int j = 0; j < neighbors.Length; j++) {
				string neighborId = neighbors[j];
				if (!recipientIndex.TryGetValue(neighborId, out int recipientNode)) continue;
				transferEdges.Add(AddSpilloverFlowEdge(graph, donorNode, recipientNode, donor.ExportBudget,
					donor.RegionId, neighborId));
			}
		}
		// Edmonds-Karp is compact, deterministic under the sorted graph construction,
		// and exact for this small fixed regional graph.
		int[] parentNode = spilloverParentNode;
		int[] parentEdge = spilloverParentEdge;
		Queue<int> queue = spilloverQueue;
		while (true) {
			Array.Fill(parentNode, -1, 0, nodeCount);
			Array.Fill(parentEdge, -1, 0, nodeCount);
			queue.Clear(); queue.Enqueue(source); parentNode[source] = source;
			while (queue.Count > 0 && parentNode[sink] < 0) {
				int node = queue.Dequeue();
				var edges = graph[node];
				for (int edgeIndex = 0; edgeIndex < edges.Count; edgeIndex++) {
					SpilloverFlowEdge edge = edges[edgeIndex];
					if (edge.Capacity <= 0 || parentNode[edge.To] >= 0) continue;
					parentNode[edge.To] = node; parentEdge[edge.To] = edgeIndex; queue.Enqueue(edge.To);
				}
			}
			if (parentNode[sink] < 0) break;
			int pushed = int.MaxValue;
			for (int node = sink; node != source; node = parentNode[node]) pushed = Mathf.Min(pushed, graph[parentNode[node]][parentEdge[node]].Capacity);
			for (int node = sink; node != source; node = parentNode[node]) {
				SpilloverFlowEdge edge = graph[parentNode[node]][parentEdge[node]];
				edge.Capacity -= pushed; graph[node][edge.Reverse].Capacity += pushed;
			}
		}
		var imports = spilloverImports; imports.Clear();
		for (int i = 0; i < transferEdges.Count; i++) {
			SpilloverFlowEdge edge = transferEdges[i];
			int transfer = edge.InitialCapacity - edge.Capacity;
			if (transfer <= 0) continue;
			MarketClearingRegionalSummary donor = summaries[edge.DonorRegionId], recipient = summaries[edge.RecipientRegionId];
			donor.ExportedCapacity += transfer; recipient.ImportedCapacity += transfer;
			imports[edge.RecipientRegionId] = imports.TryGetValue(edge.RecipientRegionId, out int previous) ? previous + transfer : transfer;
			lastMarketSpilloverTransfers.Add(new MarketSpilloverTransfer { DonorRegionId = edge.DonorRegionId, RecipientRegionId = edge.RecipientRegionId,
				DonorUnusedLocal = donor.UnusedAfterLocal, DonorExportBudget = donor.ExportBudget,
				RecipientResidualDemand = GetAllocatableResidual(intentsByRegion[recipient.RegionId], recipient),
				RecipientImportLimit = recipient.ImportLimit,
				TransferredCapacity = transfer });
		}
		var residualIntents = residualScratch;
		foreach (var pair in imports.OrderBy(pair => pair.Key, StringComparer.Ordinal)) {
			MarketClearingRegionalSummary summary = summaries[pair.Key];
			List<MarketIntent> regIntents = intentsByRegion[pair.Key];
			int albumClearedSum = 0;
			checked {
				for (int i = 0; i < regIntents.Count; i++)
					if (regIntents[i].Record.baseRecord.format == ReleaseFormat.Album) albumClearedSum += regIntents[i].Cleared;
			}
			int remainingAlbumBudget = Mathf.Max(0, summary.AlbumFormatBudget - albumClearedSum);
			residualIntents.Clear();
			for (int i = 0; i < regIntents.Count; i++) {
				MarketIntent intent = regIntents[i];
				if (SpilloverResidual(intent) > 0 &&
					(intent.Record.baseRecord.format != ReleaseFormat.Album || remainingAlbumBudget > 0))
					residualIntents.Add(intent);
			}
			AllocateProportionalSpillover(residualIntents, pair.Value);
			int spillSum = 0;
			checked { for (int i = 0; i < residualIntents.Count; i++) spillSum += residualIntents[i].SpilloverCleared; }
			summary.SpilloverClearedUnits = spillSum;
		}
		// Attribute recipient format results across its inbound edges deterministically.
		var byRecipient = spilloverByRecipient;
		foreach (var list in byRecipient.Values) list.Clear();
		for (int i = 0; i < lastMarketSpilloverTransfers.Count; i++) {
			MarketSpilloverTransfer row = lastMarketSpilloverTransfers[i];
			if (!byRecipient.TryGetValue(row.RecipientRegionId, out var list))
				byRecipient[row.RecipientRegionId] = list = new List<MarketSpilloverTransfer>();
			list.Add(row);
		}
		foreach (var pair in byRecipient) {
			List<MarketSpilloverTransfer> group = pair.Value;
			if (group.Count == 0) continue;
			List<MarketIntent> regIntents = intentsByRegion[pair.Key];
			int single = 0, transferred = 0;
			checked {
				for (int i = 0; i < regIntents.Count; i++)
					if (regIntents[i].Record.baseRecord.format == ReleaseFormat.Single) single += regIntents[i].SpilloverCleared;
				for (int i = 0; i < group.Count; i++) transferred += group[i].TransferredCapacity;
			}
			single = Mathf.Clamp(single, 0, transferred);
			group.Sort((a, b) => string.CompareOrdinal(a.DonorRegionId, b.DonorRegionId));
			AllocateTransferFormats(group, single);
		}
	}

	/// <summary>
	/// Follower LP demand (CelebrityFanbaseDesign.md §2.4) moves LP buyers rather than adding them: each region's LP intent
	/// keeps its pre-fan total and the fans' grants displace every title's intent in proportion
	/// (<see cref="MediaFollowerDemand.ConserveAlbumIntent"/>). Singles need no step: their purse binds. Each title's lost
	/// buyers are kept on the intent and booked against its buyer cohort after clearing (<see cref="BookFanDisplacedBuyers"/>).
	/// </summary>
	private void ApplyFollowerAlbumIntent(Dictionary<string, List<MarketIntent>> intentsByRegion) {
		foreach (List<MarketIntent> intents in intentsByRegion.Values) {
			List<MarketIntent> albums = null;
			bool anyFans = false;
			foreach (MarketIntent intent in intents) {
				if (intent.Record.baseRecord.format != ReleaseFormat.Album) continue;
				(albums ??= new List<MarketIntent>()).Add(intent);
				anyFans |= intent.FanGranted > 0;
			}
			if (!anyFans) continue;
			var (serviceable, kept, displaced) = MediaFollowerDemand.ConserveAlbumIntent(
				albums.Select(intent => intent.Serviceable).ToList(), albums.Select(intent => intent.FanGranted).ToList());
			for (int i = 0; i < albums.Count; i++) {
				albums[i].FanDisplaced = Math.Max(0, albums[i].Serviceable - kept[i]);
				albums[i].Serviceable = serviceable[i];
				albums[i].Data.serviceableIntentThisWeek = serviceable[i];
				// The title's fan units are its new intent less its own buyers kept; they clear in proportion with the rest.
				albums[i].FollowerPurchaseShare = MediaFollowerDemand.FanShare(serviceable[i], kept[i]);
			}
			MediaAtmosphereService.RecordFollowerAlbumDisplacement(displaced);
		}
	}

	/// <summary>
	/// A buyer who spent their LP purchase on a fan title is gone for the title they would have bought: the displaced
	/// intent exhausts that title's buyer cohort like a sale, at the share of the region's LP intent that actually cleared
	/// (where the LP purse binds, part of it was never going to sell).
	/// </summary>
	private static void BookFanDisplacedBuyers(List<MarketIntent> intents, MarketClearingRegionalSummary summary) {
		if (summary.ServiceableAlbumIntent <= 0) return;
		double cleared = Math.Clamp(summary.ClearedAlbumUnits / (double)summary.ServiceableAlbumIntent, 0d, 1d);
		long booked = 0;
		foreach (MarketIntent intent in intents) {
			if (intent.FanDisplaced <= 0) continue;
			int spent = (int)Math.Round(intent.FanDisplaced * cleared);
			intent.Data.fanDisplacedBuyerUnitsTotal += spent;
			booked += spent;
		}
		MediaAtmosphereService.RecordFollowerAlbumSpent(booked);
	}

	/// <summary>
	/// The media singles adapter (MediaDemand, directive §12.3): each region's singles intent is reallocated between titles
	/// under conserved, capped transfers. Shadow mode logs the allocation and clears on the control intent; causal mode
	/// writes the adjusted intent, which is then the authoritative serviceable intent. Albums are never touched.
	/// </summary>
	private void ApplyMediaDemand(Dictionary<string, List<MarketIntent>> intentsByRegion, int year) {
		foreach (MarketRegion region in allRegions) {
			List<MarketIntent> singles = intentsByRegion[region.regionId].Where(i => i.Record.baseRecord.format == ReleaseFormat.Single).ToList();
			var titles = new List<MediaDemand.Title>(singles.Count);
			bool asked = false;
			foreach (MarketIntent intent in singles) {
				float request = MediaAtmosphereService.DemandRequest(intent.Record.baseRecord.recordId, region.regionId);
				asked |= request != 0f;
				int physicalLimit = PostRationStockClip.Reallocate
					? PostRationStockClip.SkipsShelfCap(true) ? int.MaxValue : intent.Data.storeCapacityThisWeek
					: Mathf.Max(0, Mathf.Min(intent.Data.unitsInStores, intent.Data.storeCapacityThisWeek));
				titles.Add(new MediaDemand.Title {
					Key = intent.Record.baseRecord.recordId, Baseline = intent.Serviceable - intent.AttachmentRequest, Request = request,
					PhysicalLimit = physicalLimit - intent.AttachmentRequest,
					Frenzy = request != 0f && MediaAtmosphereService.DemandFrenzy(intent.Record.baseRecord.artistId),
				});
			}
			if (!asked) continue;
			if (MediaDemand.Permute) MediaDemand.PermuteRequests(titles, currentChartWeek, region.regionId);
			MediaDemand.RegionResult result = MediaDemand.Allocate(titles);
			MediaDemand.Record(currentChartWeek, year, region.regionId, titles, result);
			if (!MediaDemand.Causal) continue;
			for (int k = 0; k < singles.Count; k++) {
				singles[k].Serviceable = titles[k].Adjusted + singles[k].AttachmentRequest;
				singles[k].Data.serviceableIntentThisWeek = singles[k].Serviceable;
			}
		}
	}

	private static int SpilloverResidual(MarketIntent intent) {
		int limit = PostRationStockClip.Reallocate && intent.Record.baseRecord.format == ReleaseFormat.Single
			? PostRationStockClip.AvailableUnits(intent.Data.unitsInStores, intent.Data.storeCapacityThisWeek) : intent.Serviceable;
		return Math.Max(0, Math.Min(intent.Serviceable, limit) - intent.Cleared);
	}

	private static void AllocateProportionalSpillover(List<MarketIntent> intents, int capacity, bool spillover = true) {
		int total = 0;
		checked { for (int i = 0; i < intents.Count; i++) total += SpilloverResidual(intents[i]); }
		int allocated = Mathf.Min(Mathf.Max(0, capacity), total);
		if (allocated == 0 || total == 0) return;
		int assigned = 0;
		foreach (MarketIntent intent in intents) {
			int residual = SpilloverResidual(intent);
			double exact = PostRationStockClip.Reallocate ? (double)residual * allocated / total : residual * (float)allocated / total;
			int units = (int)Math.Floor(exact); intent.Cleared += units;
			if (spillover) intent.SpilloverCleared += units; else intent.Data.localClearedThisWeek += units;
			intent.Fraction = (float)(exact - units); assigned += units;
		}
		int remaining = allocated - assigned;
		List<MarketIntent> eligible = PostRationStockClip.Reallocate && remaining > 0
			? intents.Where(intent => SpilloverResidual(intent) > 0).ToList() : intents;
		foreach (MarketIntent intent in LargestRemainders(eligible, remaining)) {
			intent.Cleared++;
			if (spillover) intent.SpilloverCleared++; else intent.Data.localClearedThisWeek++;
		}
	}

	// The intents that take the leftover units: largest fraction first, then record id. Fractions are never negative, so
	// when enough are positive the winners are all among them and the zero-fraction catalogue need not be sorted.
	private static List<MarketIntent> LargestRemainders(List<MarketIntent> intents, int remaining) {
		var result = largestRemainderResult ??= new();
		result.Clear();
		if (remaining <= 0) return result;
		var positive = positiveScratch ??= new();
		positive.Clear();
		for (int i = 0; i < intents.Count; i++) {
			MarketIntent intent = intents[i];
			if (intent.Fraction > 0f) positive.Add(intent);
		}
		List<MarketIntent> source = positive.Count >= remaining ? positive : intents;
		if (ReferenceEquals(source, positive)) {
			source.Sort((a, b) => {
				int cmp = b.Fraction.CompareTo(a.Fraction);
				return cmp != 0 ? cmp : string.CompareOrdinal(a.Record.baseRecord.recordId, b.Record.baseRecord.recordId);
			});
		} else {
			positive.Clear();
			positive.AddRange(intents);
			positive.Sort((a, b) => {
				int cmp = b.Fraction.CompareTo(a.Fraction);
				return cmp != 0 ? cmp : string.CompareOrdinal(a.Record.baseRecord.recordId, b.Record.baseRecord.recordId);
			});
			source = positive;
		}
		int count = Math.Min(remaining, source.Count);
		for (int i = 0; i < count; i++) result.Add(source[i]);
		return result;
	}

	/// <summary>
	/// --local-promotion-feedback=preshift (§103): for each record whose single intent the promotion shifted, sets every
	/// region's <see cref="MarketIntent.FeedbackUnits"/> to the record's cleared units restated at its pre-shift
	/// geography (<see cref="LocalPromotion.RestateUnits"/>). A record's intents are contiguous in the scratch list.
	/// </summary>
	private void RestateLocalPromotionFeedback() {
		int start = 0, count = marketIntentScratch.Count;
		while (start < count) {
			RecordRuntimeData record = marketIntentScratch[start].Record;
			int end = start + 1;
			while (end < count && ReferenceEquals(marketIntentScratch[end].Record, record)) end++;
			bool shifted = false;
			for (int i = start; i < end && !shifted; i++) shifted = marketIntentScratch[i].PreShift >= 0;
			if (shifted) {
				int n = end - start;
				var cleared = new int[n]; var pre = new int[n]; var serviceable = new int[n];
				for (int i = 0; i < n; i++) {
					MarketIntent m = marketIntentScratch[start + i];
					cleared[i] = m.Cleared; serviceable[i] = m.Serviceable; pre[i] = m.PreShift >= 0 ? m.PreShift : m.Serviceable;
				}
				int[] restated = LocalPromotion.RestateUnits(cleared, pre, serviceable);
				for (int i = 0; i < n; i++) marketIntentScratch[start + i].FeedbackUnits = restated[i];
			}
			start = end;
		}
	}

	private static void AllocateProportionalLocal(List<MarketIntent> intents, int budget, float exponent = 1f, bool phenomenon = false) {
		int total = 0;
		checked { for (int i = 0; i < intents.Count; i++) total += intents[i].Serviceable; }
		int allocated = Mathf.Min(Mathf.Max(0, budget), total);
		if (allocated == 0 || total == 0) return;
		int assigned = 0;
		// SinglesPhenomenon: a phenomenon act's singles clear ahead of the ration. Only when one is in this purse this week,
		// so every other week runs the proportional code below unchanged.
		if (phenomenon && SinglesPhenomenon.Enabled) {
			List<int> serviceable = intents.Select(intent => intent.Serviceable).ToList();
			List<float> weights = intents.Select(intent => SinglesPhenomenon.RationWeight(intent.Record.baseRecord.artistId)).ToList();
			if (SinglesPhenomenon.AnyWeighted(serviceable, weights)) {
				double[] exacts = SinglesPhenomenon.Shares(serviceable, weights, allocated);
				for (int i = 0; i < intents.Count; i++) {
					intents[i].Cleared = Math.Min(intents[i].Serviceable, (int)Math.Floor(exacts[i] + 1e-9));
					intents[i].Fraction = (float)(exacts[i] - intents[i].Cleared);
					assigned += intents[i].Cleared;
				}
				int left = allocated - assigned;
				foreach (MarketIntent intent in LargestRemainders(intents.Where(x => x.Cleared < x.Serviceable).ToList(), left)) intent.Cleared++;
				return;
			}
		}
		if (exponent != 1f) {
			// SinglesRationExponent: the most-wanted titles keep more of their intent; same purse, same largest remainders.
			double[] exacts = SinglesRationExponent.Shares(intents.Select(intent => intent.Serviceable).ToList(), allocated, exponent,
				SinglesRationExponent.KneeRank);
			for (int i = 0; i < intents.Count; i++) {
				intents[i].Cleared = Math.Min(intents[i].Serviceable, (int)Math.Floor(exacts[i] + 1e-9));
				intents[i].Fraction = (float)(exacts[i] - intents[i].Cleared);
				assigned += intents[i].Cleared;
			}
			int left = allocated - assigned;
			foreach (MarketIntent intent in LargestRemainders(intents.Where(x => x.Cleared < x.Serviceable).ToList(), left)) intent.Cleared++;
			return;
		}
		foreach (MarketIntent intent in intents) {
			float exact = intent.Serviceable * (float)allocated / total;
			intent.Cleared = Mathf.FloorToInt(exact);
			intent.Fraction = exact - intent.Cleared;
			assigned += intent.Cleared;
		}
		int remaining = allocated - assigned;
		foreach (MarketIntent intent in LargestRemainders(intents, remaining)) intent.Cleared++;
	}

	private static int GetAllocatableResidual(List<MarketIntent> intents, MarketClearingRegionalSummary summary) {
		// One pass for the three sums (checked, as Enumerable.Sum is). Asked several times per region per week.
		int single = 0, albumCleared = 0, albumResidual = 0;
		checked {
			foreach (MarketIntent intent in intents) {
				ReleaseFormat format = intent.Record.baseRecord.format;
				if (format == ReleaseFormat.Single) single += SpilloverResidual(intent);
				else if (format == ReleaseFormat.Album) { albumCleared += intent.Cleared; albumResidual += intent.Serviceable - intent.Cleared; }
			}
		}
		int album = Mathf.Min(Mathf.Max(0, summary.AlbumFormatBudget - albumCleared), albumResidual);
		if (RetailPurchaseEnvelope.Enabled) return Math.Max(0, single);
		return Mathf.Max(0, single + album);
	}

	internal static float CalculateAlbumIntentOverlapPressure(float retailMaturity) =>
		Mathf.Lerp(AlbumIntentOverlapPressure, 0f, Mathf.Clamp(retailMaturity, 0f, 1f));

	internal static FormatClearingBudget CalculateFormatClearingBudget(
		int singleIntent, int albumIntent, int capacity, float overlapPressure = AlbumIntentOverlapPressure,
		float albumChannelMaturity = 0f, int albumChannelCapacity = 0) {
		int single = Mathf.Max(0, singleIntent);
		int album = Mathf.Max(0, albumIntent);
		int available = Mathf.Max(0, capacity);
		if (available == 0 || (single == 0 && album == 0))
			return new FormatClearingBudget(0, 0, 0f);
		if (albumChannelMaturity >= 1f) {
			// Once the existing retail transition is mature, Singles and Albums each
			// have a bounded regional purchase channel. Album capacity expands with the
			// existing demand-era curve instead of cloning the full Singles channel.
			return new FormatClearingBudget(Mathf.Min(single, available),
				Mathf.Min(album, Mathf.Max(0, albumChannelCapacity)), album);
		}
		// Every Album title currently presents the full regional buyer pool. Treat
		// their aggregate serviceable intent as overlapping format demand in a
		// Single-led market before allocating common regional capacity. The existing
		// retail-maturity transition removes that correction once Albums have their
		// own established fulfillment channel.
		float effectiveAlbum = album * (float)available /
			Mathf.Max(1f, available + Mathf.Max(0f, overlapPressure) * album);
		float effectiveTotal = single + effectiveAlbum;
		int albumBudget = effectiveTotal <= available
			? Mathf.Min(album, Mathf.RoundToInt(effectiveAlbum))
			: Mathf.Min(album, Mathf.RoundToInt(available * effectiveAlbum / effectiveTotal));
		int singleBudget = Mathf.Min(single, available - albumBudget);
		return new FormatClearingBudget(Mathf.Max(0, singleBudget),
			Mathf.Max(0, albumBudget), effectiveAlbum);
	}

	internal static int CalculateSpilloverExportBudget(int unusedAfterLocal) =>
		Mathf.FloorToInt(Mathf.Max(0, unusedAfterLocal) * SpilloverMaximumExportShare);

	private static void AllocateTransferFormats(List<MarketSpilloverTransfer> transfers, int singleUnits) {
		int total = 0, assigned = 0;
		checked { for (int i = 0; i < transfers.Count; i++) total += transfers[i].TransferredCapacity; }
		var fractions = new float[transfers.Count];
		int denom = Mathf.Max(1, total);
		for (int i = 0; i < transfers.Count; i++) {
			MarketSpilloverTransfer transfer = transfers[i];
			float exact = transfer.TransferredCapacity * (float)singleUnits / denom;
			transfer.ClearedSingleUnits = Mathf.FloorToInt(exact);
			transfer.ClearedAlbumUnits = transfer.TransferredCapacity - transfer.ClearedSingleUnits;
			assigned += transfer.ClearedSingleUnits;
			fractions[i] = exact - transfer.ClearedSingleUnits;
		}
		int remaining = singleUnits - assigned;
		if (remaining <= 0) return;
		var order = new int[transfers.Count];
		for (int i = 0; i < order.Length; i++) order[i] = i;
		Array.Sort(order, (a, b) => {
			int cmp = fractions[b].CompareTo(fractions[a]);
			return cmp != 0 ? cmp : string.CompareOrdinal(transfers[a].DonorRegionId, transfers[b].DonorRegionId);
		});
		int take = Math.Min(remaining, order.Length);
		for (int i = 0; i < take; i++) {
			MarketSpilloverTransfer transfer = transfers[order[i]];
			transfer.ClearedSingleUnits++;
			transfer.ClearedAlbumUnits--;
		}
	}

	private void UpdateRecordRelevanceClocks() {
		foreach (RecordRuntimeData record in allRecords) {
			if (record.currentPosition > 0) record.lastChartedAge = record.weeksSinceRelease;
			int salesFloor = record.baseRecord.format == ReleaseFormat.Album ? albumCatalogSalesFloor : RetirementSalesFloor;
			if (record.unitsThisWeek >= salesFloor) {
				record.lastSalesAboveRetirementFloorAge = record.weeksSinceRelease;
			}
		}
	}

	private int GetInternalPreviousPosition(RecordRuntimeData record) {
		if (record.currentPosition > 0) return record.currentPosition;
		var positions = record.baseRecord.format == ReleaseFormat.Album ? albumBubblingUnderPositions : bubblingUnderPositions;
		return positions.TryGetValue(record, out int position) ? position : 0;
	}

	internal static float AlbumChartUnits(RecordRuntimeData record) =>
		AlbumChartRacks.Enabled ? AlbumChartRacks.ChartUnits(record.unitsThisWeek, record.rackUnitsThisWeek) : record.unitsThisWeek;

	internal static void RankRawAlbums(List<RecordRuntimeData> rawAlbums, Dictionary<RecordRuntimeData, float> pointsCache, int albumChartSize) {
		rawAlbums.Sort((a, b) => {
			float ua = AlbumChartUnits(a);
			float ub = AlbumChartUnits(b);
			float pa = ua > 0f ? pointsCache[a] : -1f;
			float pb = ub > 0f ? pointsCache[b] : -1f;
			int cmp = pb.CompareTo(pa);
			return cmp != 0 ? cmp : ub.CompareTo(ua);
		});
		int rank = 0;
		for (int i = 0; i < rawAlbums.Count; i++) {
			RecordRuntimeData record = rawAlbums[i];
			record.albumRawRank = AlbumChartUnits(record) > 0f && ++rank <= albumChartSize ? rank : 0;
		}
	}

	internal static void BuildAlbumRanking(List<RecordRuntimeData> records, List<RecordRuntimeData> albumRanking,
		Dictionary<RecordRuntimeData, float> pointsCache) {
		albumRanking.Clear();
		if (AlbumChartBlend.Enabled) {
			for (int i = 0; i < records.Count; i++) {
				RecordRuntimeData record = records[i];
				if (record.baseRecord.format == ReleaseFormat.Album && AlbumChartUnits(record) > 0f) albumRanking.Add(record);
			}
			albumRanking.Sort((a, b) => {
				int cmp = b.albumChartBlend.CompareTo(a.albumChartBlend);
				return cmp != 0 ? cmp : AlbumChartUnits(b).CompareTo(AlbumChartUnits(a));
			});
		} else {
			for (int i = 0; i < records.Count; i++) {
				RecordRuntimeData record = records[i];
				if (record.baseRecord.format == ReleaseFormat.Album && AlbumChartUnits(record) > 0f) {
					albumRanking.Add(record);
					pointsCache[record] = AlbumSimulator.CalculateChartPoints(record);
				}
			}
			albumRanking.Sort((a, b) => {
				int cmp = pointsCache[b].CompareTo(pointsCache[a]);
				return cmp != 0 ? cmp : AlbumChartUnits(b).CompareTo(AlbumChartUnits(a));
			});
		}
	}

	/// <summary>--act-lp-audience-net-credit: this week's album chart points without the act-audience share of its units.</summary>
	private static float ActNetAlbumPoints(RecordRuntimeData record) {
		double audience = 0d;
		foreach (var data in record.regionalData.Values) audience += data.unitsSoldThisWeek * (double)data.albumActAudienceShareThisWeek;
		return ActLpAudience.NetPoints(AlbumSimulator.CalculateChartPoints(record), audience, AlbumChartUnits(record));
	}

	/// <summary>--act-lp-audience-net-credit: every LP's net album position this week (0 = off the chart for the act). Only
	/// ranked LPs can place: an unranked LP's net points sit below every ranked one.</summary>
	private static void AssignActNetAlbumPositions(List<RecordRuntimeData> allRecords, List<RecordRuntimeData> ranking,
		Func<RecordRuntimeData, float> points, int chartSize) {
		for (int i = 0; i < allRecords.Count; i++)
			if (allRecords[i].baseRecord.format == ReleaseFormat.Album) allRecords[i].albumActNetPosition = 0;
		int count = ranking.Count;
		if (count == 0) return;
		float[] rankedPoints = new float[count];
		for (int i = 0; i < count; i++) rankedPoints[i] = points(ranking[i]);
		float[] others = count > 1 ? new float[count - 1] : Array.Empty<float>();
		for (int i = 0; i < count; i++) {
			var record = ranking[i];
			if (i > 0) Array.Copy(rankedPoints, 0, others, 0, i);
			if (i + 1 < count) Array.Copy(rankedPoints, i + 1, others, i, count - i - 1);
			float net = AlbumChartBlend.Enabled ? record.albumActNetBlend : ActNetAlbumPoints(record);
			record.albumActNetPosition = ActLpAudience.NetPosition(net, others, chartSize);
		}
	}

	public int GetAlbumChartSize(GameDate date) {
		if (date < new GameDate(1961, 4, 1)) return 40;
		if (date < new GameDate(1963, 8, 1)) return 50;
		if (date < new GameDate(1967, 5, 1)) return 150;
		return 200;
	}

	private void LogMidChartExits(
		Dictionary<RecordRuntimeData, float> chartPoints,
		List<RecordRuntimeData> rawRanking,
		List<RecordRuntimeData> bufferedRanking) {
		if (!debugMode || rawRanking.Count < chartSize) return;

		float cutoff = chartPoints[rawRanking[chartSize - 1]];
		var establishedOnly = rawRanking.Where(r => r.weeksSinceRelease > 3).ToList();
		float establishedCutoff = establishedOnly.Count >= chartSize
			? chartPoints[establishedOnly[chartSize - 1]]
			: 0f;
		float entrantCutoffLift = Mathf.Max(0f, cutoff - establishedCutoff);
		var published = new HashSet<RecordRuntimeData>(bufferedRanking.Take(chartSize));

		foreach (var record in allRecords.Where(r => r.currentPosition >= 40 && r.currentPosition <= 60 && r.weeksOnChart >= 10 && !published.Contains(r))) {
			float points = chartPoints.TryGetValue(record, out float current) ? current : 0f;
			float prior = previousChartPoints.TryGetValue(record, out float previous) ? previous : points;
			float organicDecline = Mathf.Max(0f, prior - points);
			GD.Print($"CHART EXIT DIAGNOSTIC: {record.baseRecord.title} | prior #{record.currentPosition}, weeks {record.weeksOnChart} | raw points {points:F1}, #100 cutoff {cutoff:F1}, gap {Mathf.Max(0f, cutoff - points):F1} | own organic decline {organicDecline:F1} | new-release cutoff lift {entrantCutoffLift:F1}");
		}
	}

	internal event System.Action<RegionalRecordData, bool, int, int, int> RestockReported;
	private void RestockHotRecords() {
		restockReachCache.Clear();
		if (hubCityIds.Length != allRegions.Length) RebuildRegionCaches();
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		float rackEraWeight = ChartSimulator.GetRackJobberEraWeight(year);
		float albumMaturity = AlbumModel.GetRetailFulfillmentMaturity(year);
		bool live = GenreMarketV2.Enabled && IsGenreMarketV2Live;
		foreach (var record in allRecords) {
			AILabel label = GetLabelById(record.baseRecord.labelId);
			if (label == null) continue;
			string recordId = record.baseRecord?.recordId;
			bool isPlayerOwned = record.baseRecord.isPlayerOwned;
			bool isAlbum = record.baseRecord.format == ReleaseFormat.Album;
			var grantedRegions = label.activeDeal?.grantedRegions;
			bool captureBreakoutDiagnostic = !isPlayerOwned &&
				record.weeksSinceRelease >= 1 &&
				record.weeksSinceRelease <= 14;
			bool albumUnchartedEligible = isAlbum && live &&
				(record.weeksSinceRelease < Mathf.Max(0, albumChartedToleranceWeeks * 3) ||
				 (record.weeksOnChart > 0 && GetWeeksSinceLastCharted(record) < Mathf.Max(0, albumNeverChartedToleranceWeeks)));

			for (int rIdx = 0; rIdx < allRegions.Length; rIdx++) {
				MarketRegion region = allRegions[rIdx];
				if (!record.regionalData.TryGetValue(region.regionId, out var data)) continue;
				bool isCovered = label.HasDistributionInRegionForRecord(region.regionId, recordId);

				// A player record reaches a region's shops only where the label placed a wholesale line (covered);
				// everywhere else it sells out of the trunk, settled in PlayerDesk, not the store engine. The
				// rack-jobber restock below would otherwise refill an uncovered region's shelves once the record
				// proved out on the chart -- reintroducing the phantom national sales (and distributor skim) that
				// the release-time seed guard removes. Inert for AI records (never player-owned).
				if (isPlayerOwned && !isCovered) continue;
				// Regional sync 5a: nothing ships to a region the record has not reached; its held stock lands on arrival.
				if (data.awaitingArrival) continue;
				// --away-restock-lag (§105): a small label's reorder outside its footprint lands L weeks on; none while one is in transit.
				bool restockLagged = AwayRestockLag.Enabled && AwayRestockLag.Applies(record, label, region.regionId, isCovered);
				bool restockInTransit = AwayRestockLag.Enabled && AwayRestockLag.Land(data, currentChartWeek);

				// --earned-indie-coverage: a charted non-Major record's uncovered regions move toward covered service. 0 when off.
				float earnedCoverage = isCovered ? 0f : EarnedIndieCoverage.For(label, record.currentPosition);
				// LocalRetailExposure: one-stops and rack jobbers reorder a single on their own territory's sales list.
				int retailPosition = LocalRetailExposure.Enabled && IsGenreMarketV2Live && !isAlbum
					? LocalRetailExposure.TradePosition(record.currentPosition, data) : record.currentPosition;
				bool specialistUnchartedService = IsSpecialistUnchartedRestockEligible(record.baseRecord.primaryGenre,
					live, data.unitsBackordered, data.rawDemandThisWeek);
				bool albumUnchartedService = isAlbum && live && data.unitsBackordered > 0 && data.rawDemandThisWeek > 0f && albumUnchartedEligible;
				bool livePhysicalBackorder = live && data.unitsBackordered > 0 && data.rawDemandThisWeek > 0f;
				bool preChartDemandNeedsRestock = retailPosition == 0 &&
					(data.breakoutScore >= 0.20f || specialistUnchartedService || albumUnchartedService ||
					 (grantedRegions?.Contains(region.regionId) ?? false)) &&
					(data.unitsBackordered > 250 || data.rawDemandThisWeek > data.unitsInStores * 0.45f);
				bool chartedNeedsRestock = retailPosition > 0 &&
					(data.unitsBackordered > 500 ||
					(data.unitsInStores < LocalPromotion.Units(data, LocalPromotion.FeedbackGroup.Restock) * 2 && retailPosition <= 40));
				bool needsRestock = chartedNeedsRestock || preChartDemandNeedsRestock ||
					(IsGenreMarketV2Live && LaunchStocking.NeedsReorder(record, data.unitsBackordered, data.rawDemandThisWeek));
				if (restockInTransit) needsRestock = false;
				int maxCapacity = 0;
				bool hasMaxCapacity = false;
				if (captureBreakoutDiagnostic) {
					data.breakoutDiagnosticObserved = true;
					data.breakoutPreRestockStock = data.unitsInStores;
					data.breakoutTriggered = preChartDemandNeedsRestock;
					data.breakoutRequestedRestock = 0;
					data.breakoutAppliedRestock = 0;
					float physicalCapacity = RegionalPhysicalCapacity(region, record, data, isCovered, retailPosition);
					maxCapacity = Mathf.RoundToInt(physicalCapacity * (isCovered
						? 0.55f + label.distributionStrength * 0.65f
						: EarnedIndieCoverage.Blend(0.20f, 0.55f + label.distributionStrength * 0.65f, earnedCoverage)));
					hasMaxCapacity = true;
					data.breakoutMaxCapacity = maxCapacity;
					data.breakoutCapacityCapped = false;
				}

				// RestockObserve (observation only, no draws): the pieces of this region's restock.
				int obsStockBefore = data.unitsInStores, obsBackorders = data.unitsBackordered;
				int obsRequested = 0, obsMax = -1, obsAfterCeiling = 0, obsShipped = 0;
				float obsSignal = 0f, obsService = 0f;
				if (needsRestock) {
					float demandSignal = CalculateRestockDemandSignal(data.rawDemandThisWeek,
						LocalPromotion.Units(data, LocalPromotion.FeedbackGroup.Restock), data.unitsBackordered, livePhysicalBackorder);
					float serviceLevel = isCovered
						? 0.70f + (label.distributionStrength * 0.80f)
						: 0.18f + (label.distributionStrength * 0.25f);
					// The rack jobber serviced its own racks weekly and bought a proven record
					// from whoever had it, so a hit stayed on department-store shelves in markets
					// where its label had no network of its own. This is the commercial shortcut
					// to retail of section 33.1 stage 2, and it is why a regional label could
					// have a national hit without a major's branch distribution. It lifts an
					// uncovered proven record toward -- never past -- a distributed one.
					float rackService = ChartSimulator.GetRackJobberAccess(retailPosition, data.peakBreakoutScore) * rackEraWeight;
					if (!isCovered && rackService > 0f)
						serviceLevel = Mathf.Max(serviceLevel, rackService * ChartSimulator.RackServiceShareOfDistributed *
							(0.70f + (label.distributionStrength * 0.80f)));
					if (earnedCoverage > 0f)
						serviceLevel = EarnedIndieCoverage.Blend(serviceLevel, 0.70f + (label.distributionStrength * 0.80f), earnedCoverage);
					// DISTANCE-4B: neutral in 4a; 4b applies city-distance reach to restock service.
					var reachKey = (label, rIdx);
					if (!restockReachCache.TryGetValue(reachKey, out float effectiveReach)) {
						effectiveReach = DistanceModel.GetEffectiveReach(label, hubCityIds[rIdx]);
						restockReachCache[reachKey] = effectiveReach;
					}
					serviceLevel *= effectiveReach;
					int restockAmount = CalculateRestockAmount(data.rawDemandThisWeek, data.unitsBackordered,
						demandSignal, serviceLevel, albumUnchartedService, albumMaturity);
					int requestedRestock = restockAmount;

					if (!hasMaxCapacity) {
						float physicalCapacity = RegionalPhysicalCapacity(region, record, data, isCovered, retailPosition);
						maxCapacity = Mathf.RoundToInt(physicalCapacity * (isCovered
							? 0.55f + label.distributionStrength * 0.65f
							: EarnedIndieCoverage.Blend(0.20f, 0.55f + label.distributionStrength * 0.65f, earnedCoverage)));
					}
					restockAmount = Mathf.Min(restockAmount, maxCapacity - data.unitsInStores);
					obsSignal = demandSignal; obsService = serviceLevel; obsRequested = requestedRestock;
					obsMax = maxCapacity; obsAfterCeiling = restockAmount;
					if (captureBreakoutDiagnostic) {
						data.breakoutRequestedRestock = requestedRestock;
						data.breakoutAppliedRestock = Mathf.Max(0, restockAmount);
						data.breakoutCapacityCapped = requestedRestock > Mathf.Max(0, maxCapacity - data.unitsInStores);
					}

					if (restockAmount > 0) {
						if (PhysicalPressingInventory.Applies(record) && IsGenreMarketV2Live) {
							restockAmount = PhysicalPressingInventory.Ship(record, restockAmount, currentChartWeek);
							if (captureBreakoutDiagnostic) data.breakoutAppliedRestock = restockAmount;
						}
						// The player's own houses reorder out of the office stock; what isn't there stays on backorder.
						if (record.baseRecord.isPlayerOwned && PlayerDesk.Instance is { } desk &&
							PlayerDesk.HouseDrawsOnStock(label, region.regionId, record.baseRecord.recordId))
							restockAmount = desk.ShipToHouse(record.baseRecord.recordId, restockAmount);
						if (restockLagged) AwayRestockLag.Order(data, restockAmount, currentChartWeek);
						else {
							data.unitsInStores += restockAmount;
							data.unitsBackordered = Mathf.Max(0, data.unitsBackordered - restockAmount);
						}
						obsShipped = restockAmount;
					}
				}
				RestockReported?.Invoke(data, isCovered, obsStockBefore, obsRequested, obsShipped);
				if (RestockObserve.Wants(record, data))
					RestockObserve.Row(currentChartWeek, year, record, region, data,
						isCovered, label.distributionStrength, needsRestock, livePhysicalBackorder, obsStockBefore, obsBackorders,
						obsSignal, obsService, obsRequested, obsMax, obsAfterCeiling, obsShipped);
			}
		}
		RestockObserve.Flush();
		PlayerDesk.Instance?.ReportHouseDraws();
	}

	/// <summary>
	/// Specialist demand that has already produced a physical backorder may request
	/// ordinary uncharted replenishment without first satisfying a broad-market
	/// breakout score. It neither changes demand nor applies to disabled/prewarm
	/// execution or non-specialist records.
	/// </summary>
	internal static bool IsSpecialistUnchartedRestockEligible(Genre primaryGenre, bool live, int backorders, float rawDemand) =>
		live && GenreAcceptanceService.IsSpecialistFulfillmentGenre(primaryGenre) &&
		backorders > 0 && rawDemand > 0f;

	/// <summary>
	/// Album demand is not required to win a Singles-oriented breakout score
	/// before the physical distribution system may replenish it. This only opens
	/// the ordinary bounded regional restock path; its reach, service-level, and
	/// store-capacity limits remain authoritative.
	/// </summary>
	internal static bool IsAlbumUnchartedRestockEligible(ReleaseFormat format, bool live, int backorders, float rawDemand) =>
		live && format == ReleaseFormat.Album && backorders > 0 && rawDemand > 0f;

	/// <summary>
	/// Automatic Album backorder service launches a title and carries a recently
	/// charted title through a bounded catalog grace period. It is not a perpetual
	/// replenishment entitlement: once an uncharted title exhausts that relevance
	/// window, its remaining shelf stock must sell through before retirement.
	/// </summary>
	internal static bool IsAlbumUnchartedRestockEligible(ReleaseFormat format, bool live,
		int backorders, float rawDemand, int ageWeeks, bool hasCharted,
		int weeksSinceLastCharted, int automaticAgeWeeks, int chartGraceWeeks) =>
		IsAlbumUnchartedRestockEligible(format, live, backorders, rawDemand) &&
		(ageWeeks < Mathf.Max(0, automaticAgeWeeks) ||
		 (hasCharted && weeksSinceLastCharted < Mathf.Max(0, chartGraceWeeks)));

	/// <summary>
	/// Live replenishment with an observed physical backlog is driven by current
	/// demand plus that recent backlog. The legacy breakout blend discounts both
	/// inputs and can keep any stocked format below its regional purchase capacity
	/// after the restock path has opened. Coverage, distance reach, service level,
	/// and shelf capacity still bound the resulting request in RestockHotRecords.
	/// </summary>
	internal static float CalculateRestockDemandSignal(float rawDemand, int unitsSold, int backorders,
		bool livePhysicalBackorder) =>
		livePhysicalBackorder
			? Mathf.Max(0f, rawDemand) + Mathf.Max(0, backorders)
			: Mathf.Max(0f, rawDemand) * 0.65f + Mathf.Max(0, unitsSold) * 0.35f + Mathf.Max(0, backorders) * 0.25f;

	/// <summary>
	/// Current demand remains subject to the regional delivery service level until
	/// the established half of the Album-era curve, when retail fulfillment closes
	/// the remaining delivery gap.
	/// An Album backorder is already an observed local physical order, so applying
	/// delivery attrition to it again creates a persistent shortfall. Catch-up
	/// remains bounded by the same per-record regional shelf capacity.
	/// </summary>
	internal static int CalculateRestockAmount(float rawDemand, int backorders, float demandSignal,
		float serviceLevel, bool fulfillAlbumBacklog, float albumRetailMaturity) {
		float boundedService = Mathf.Max(0f, serviceLevel);
		float albumCurrentDemandService = Mathf.Lerp(boundedService, 1f,
			Mathf.Clamp(albumRetailMaturity, 0f, 1f));
		float requested = fulfillAlbumBacklog
			? Mathf.Max(0f, rawDemand) * albumCurrentDemandService + Mathf.Max(0, backorders)
			: Mathf.Max(0f, demandSignal) * boundedService;
		return Mathf.Max(0, Mathf.RoundToInt(requested));
	}

	// Legacy method for external calls
	public void CalculateChart() {
		SimulateWeek(triggerEvents: true);
		UpdateGenreMomentum();
	}

	private void UpdateRecordRegionalData(RecordRuntimeData record) {
		bool seasonalRadio = MarketSeasonality.Enabled && currentChartWeek > 0;
		bool genreMarketLive = GenreMarketV2.Enabled && currentChartWeek > 0;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		float radioOpportunity = seasonalRadio ? MarketSeasonality.GetRadioOpportunity(year, month, liveTick: true) : 1f;
		float acceptanceYear = genreMarketLive ? GetContinuousSimulationYear() : 0f;
		float legacyMomentum = genreMarketLive ? GetGenreMomentum(record.baseRecord.primaryGenre) : 0f;
		// One decision per region per week, taken against this week's settled sales -- step 2 has
		// already run FinalizeWeeklySales, so the support ratio and the weeks-since-peak clock are
		// current, and a drop landing here reaches the same week's chart points in step 4.
		bool localRadio = RegionalAudience.LocalRadioFatigue && genreMarketLive;
		SimulatedArtist hometownArtist = localRadio && RegionalAudience.HometownAudience
			? ArtistManager.Instance?.GetArtist(record.baseRecord.artistId) : null;
		float stationDropChance = ChartSimulator.GetStationDropChance(
			ChartSimulator.GetSalesSupportRatio(record), record.weeksSincePeakUnits);
		var desk = record.baseRecord.isPlayerOwned ? PlayerDesk.Instance : null;
		float bloodRisk = desk?.BloodRotationRisk(record) ?? 1f;
		float awarenessDecay = .92f * (desk?.DanceAwarenessDecay(record) ?? 1f);
		float carriedPanelWeight = 0f, totalPanelWeight = 0f;
		SimulatedArtist heardArtist = (NameRecognitionFloor.Tracking || CellExposure.Enabled) && currentChartWeek > 0
			&& record.baseRecord.format == ReleaseFormat.Single ? ArtistManager.Instance?.GetArtist(record.baseRecord.artistId) : null;
		AILabel heardLabel = heardArtist != null && CellExposure.Enabled && CellExposure.BuzzLiking && !CellExposure.BuzzSmooth
			? GetLabelById(record.baseRecord.labelId) : null;
		foreach (var region in allRegions) {
			if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) {
				data = new RegionalRecordData(region.regionId);
				record.regionalData[region.regionId] = data;
			}
			// Regional audience 3c: a region's programme directors read their own sales reports. The drop is
			// judged on this region's support against its own best week, and the rotation target blends the
			// national heat with what this region's sales list would earn.
			float regionHeat = record.radioHeat;
			if (localRadio) {
				int weeksSinceLocalPeak = data.WeeksSinceLocalPeak(record.weeksSinceRelease);
				int localUnits = RegionalAudience.LocalLifecycleUnits(data);
				float localSupport = data.localPeakUnits > 0
					? Mathf.Clamp(localUnits / (float)data.localPeakUnits, 0f, 1f) : 1f;
				stationDropChance = ChartSimulator.GetStationDropChance(localSupport, weeksSinceLocalPeak);
				float localHeat = ChartSimulator.GetLocalRadioHeatTarget(
					record.radioHeatBaseTargetThisWeek + RegionalAudience.HometownRadioBoost(hometownArtist, region.regionId),
					data.localSalesRank, localUnits / Mathf.Max(0.001f, GetRegionalBuyingFraction(region)),
					weeksSinceLocalPeak);
				regionHeat = Mathf.Lerp(record.radioHeat, localHeat, RegionalAudience.LocalHeatWeight);
			}

			// Awareness decay
			data.awareness *= awarenessDecay;

			// The playlist meeting. A record only becomes a candidate once it is actually in rotation
			// here, so the draw is not spent on the thousands of live records carrying none, and the
			// latch means this region is never asked again.
			if (stationDropChance > 0f && ChartSimulator.IsStationDropCandidate(data) &&
				(float)GameRandom.RandRange(0.0, 1.0) < stationDropChance * bloodRisk) {
				data.stationsDropped = true;
				data.stationDropAge = record.weeksSinceRelease;
				desk?.CountBloodRotationDrop(record);
			}
			// Reach x population is the weighting CalculateChartPoints pays airplay on, so this is the
			// share of the panel that still carries the record rather than a count of regions.
			float panelWeight = region.media != null ? region.media.radioReach * region.EconomicPopulation : 0f;
			totalPanelWeight += panelWeight;
			if (!data.stationsDropped) carriedPanelWeight += panelWeight;

			// TAIL contribution -- the former single-value formula, now the aggregate-station term.
			// Computed exactly as before into `tail`; data.radioPlay remains the weekly accumulator
			// (it is read above and re-derived below) and the value the rest of the pipeline reads.
			float tail;
			// RegionalRadioBuildObserve (observation only, no draws): the pieces of this week's rotation update.
			float obsStart = data.radioPlay, obsBuild = 0f, obsHeat = 0f, obsReach = 1f, obsTarget = 0f, obsReporter = 0f;
			int obsBuildAge = -1;
			if (data.stationsDropped) {
				// Off the playlist. Skipping the lerp entirely is the whole point of the mechanic --
				// what it replaces was an exponential, and an exponential is what a drop is not -- and
				// nothing anywhere re-adds rotation to a latched region.
				tail = ChartSimulator.GetDroppedRotation(data.radioPlay);
			} else {
				// Radio play: decay + pull toward national heat
				float radioDifficulty = ChartSimulator.GetRadioDifficulty(region);
				float genreRadio = 1f;
				if (genreMarketLive) {
					genreRadio = data.genreMarketAcceptanceWeek == currentChartWeek
						? data.genreRadioOpportunityThisWeek
						: GenreAcceptanceService.GetRegionalRadioOpportunity(record.baseRecord.primaryGenre, record.baseRecord.secondaryGenre, region, acceptanceYear, legacyMomentum);
				}
				// Stations add a record over several weeks. Without this the release ramp throttled sales
				// to 8.7% of peak in week one while rotation arrived at full campaign strength, leaving
				// airplay at 77.3% of a new record's chart points and debuts near #73 instead of #90.
				float radioBuild = ChartSimulator.GetRadioBuildWeight(RegionalAudience.RadioBuildAge(record.weeksSinceRelease, data));
				// tailAccess is 1 in Phase 2a (folded in when the reporter/tail format split is dialled
				// in at Phase 2b), so this expression is arithmetically identical to the former target.
				float targetRegionalRadio = (seasonalRadio ? regionHeat / radioDifficulty * radioOpportunity * genreRadio : regionHeat / radioDifficulty * genreRadio) * radioBuild;
				// Regional sync 5c: a station cannot programme a record it has not been serviced.
				if (data.awaitingArrival) targetRegionalRadio = 0f;
				// §9d: only the reached share of the region's stations can programme it.
				if (CityReach.Enabled && genreMarketLive) targetRegionalRadio *= CityReach.Fraction(record, region.regionId);
				// Stations phase a record out of rotation rather than dropping it, and this is the whole
				// plateau: sales fall to 65% of peak in a single week, so airplay only holds a record up
				// after its sales peak if it decays slower than that. The old 0.85/0.20 pair settled to
				// 0.68 a week with the target at zero -- faster than sales, so no plateau. 0.92/0.15
				// settles to 0.78. These were never load-bearing before airplay reached the ranking.
				// RegionalRadioRise: --regional-radio-rise-lerp=L speeds the climb to the same settle level; identical when off.
				tail = RegionalRadioRise.Next(data.radioPlay, targetRegionalRadio, RegionalRadioHold, RegionalRadioLerp);
				if (RegionalRadioBuildObserve.Enabled) {
					obsBuildAge = RegionalAudience.RadioBuildAge(record.weeksSinceRelease, data);
					obsBuild = radioBuild;
					obsHeat = seasonalRadio ? regionHeat / radioDifficulty * radioOpportunity * genreRadio : regionHeat / radioDifficulty * genreRadio;
					obsReach = CityReach.Enabled && genreMarketLive ? CityReach.Fraction(record, region.regionId) : 1f;
					obsTarget = targetRegionalRadio;
				}
			}
			data.tailRadioPlay = tail;

			// REPORTER contribution + combine (radio design doc a 3.5). The reporters ARE the survey
			// panel; the tail carries reach. Phase 2a holds REPORTER_PANEL_WEIGHT at 0, so radioPlay is
			// exactly `tail` -- byte-identical to the former behaviour. Phase 2b raises the weight and
			// feeds the per-station playlists computed by StationNetwork.UpdatePlaylists().
			// §9h: the 5e calibration may override the weight; the constant otherwise.
			float reporterPanelWeight = StationRegionalSupport.PanelWeight(REPORTER_PANEL_WEIGHT);
			if (reporterPanelWeight > 0f && stationNetwork != null) {
				float reporterRadioPlay = stationNetwork.ReporterRadioPlay(record.baseRecord.recordId, region.regionId);
				data.radioPlay = Mathf.Lerp(tail, reporterRadioPlay, reporterPanelWeight);
				if (StationRegionalSupport.PanelLinear) data.panelRadioPlay = reporterRadioPlay;
				obsReporter = reporterRadioPlay;
			} else {
				data.radioPlay = tail;
			}
			if (heardArtist != null && NameRecognitionFloor.Tracking) NameRecognitionFloor.Hear(heardArtist, region.regionId, currentChartWeek, data.radioPlay);
			if (heardArtist != null && CellExposure.Enabled)
				CellExposure.Hear(heardArtist, record.baseRecord, region.regionId, tail,
					reporterPanelWeight > 0f && stationNetwork != null ? reporterPanelWeight : 0f, data.jukeboxPlay,
					CellExposure.BuzzLiking && SingleCommercialFit.Applies(record)
						? CellExposure.BuzzSmooth ? SingleCommercialFit.SmoothBuzz(record, region.regionId)
							: SingleCommercialFit.Multiplier(record, region.regionId, heardLabel ?? GetLabelById(record.baseRecord.labelId)) / SingleCommercialFit.Scale
						: 1f, CellExposure.DemographicResponse && CellExposure.BuzzLiking
							? SingleCommercialFit.GroupBuzz(record, region.regionId, heardLabel ?? GetLabelById(record.baseRecord.labelId)) : null,
					CellExposure.ActAffinity ? record.fanAudience?.drawShifts : null);
			if (RegionalRadioBuildObserve.Wants(record, data))
				RegionalRadioBuildObserve.Row(currentChartWeek, year, record, region, data, obsBuildAge, obsBuild, obsHeat, obsReach,
					obsTarget, obsStart, tail, reporterPanelWeight > 0f && stationNetwork != null ? reporterPanelWeight : 0f, obsReporter);

			// Big-5 handoff probe: both tail branches are linear in last week's radioPlay, so the panel's share of
			// it carries forward the same way; what is left is the rotation with no panel blend in any week.
			float awarenessRadio = data.radioPlay;
			if (StationRegionalSupport.TracksPanelExcess) {
				float carriedExcess = data.stationsDropped
					? ChartSimulator.GetDroppedRotation(data.panelExcessRadio)
					: data.panelExcessRadio * RegionalRadioHold * (1f - RegionalRadioLerp);
				float panelFree = Mathf.Max(0f, tail - carriedExcess);
				data.panelExcessRadio = data.radioPlay - panelFree;
				if (StationRegionalSupport.PanelFreeAwareness) awarenessRadio = panelFree;
			}

			// Radio builds regional awareness
			data.awareness += awarenessRadio * 0.12f;
			data.awareness = Mathf.Clamp(data.awareness, 0f, 1f);

			// Jukebox decay
			data.jukeboxPlay *= 0.95f;

			// Word of mouth in region
			if (data.sentiment > 0.5f && data.awareness > 0.3f) {
				float wordOfMouth = data.sentiment * data.awareness * 0.015f;
				data.awareness = Mathf.Clamp(data.awareness + wordOfMouth, 0f, 1f);
			}
		}
		// Derived telemetry, not an input: nothing reads this back, so the drop reaches the chart
		// only through the regional rotation it zeroes. Keeping the national radioHeat term out of it
		// is deliberate -- AIRPLAY_CONVEXITY raises rotation to the fifth power, so a multiplicative
		// cut applied to heat AND to carriage would compound to the sixth and make the mechanic's
		// severity an artifact of an exponent that section 11.6.3 already calls provisional. Airplay
		// points are linear in this number, which is the well-conditioned lever.
		record.radioPanelShare = totalPanelWeight > 0f ? carriedPanelWeight / totalPanelWeight : 1f;
	}

	/// <summary>
	/// This region's record-buying population as a share of the largest authored
	/// region's, used to restate absolute weekly unit thresholds in region-relative
	/// terms. Anchoring on the largest market leaves that market's long-standing
	/// calibration untouched and only relieves the smaller ones, so this removes a
	/// structural handicap rather than retuning the model.
	/// </summary>
	/// <summary>The week's national album channel before any club hold, for the record-club hold arm.</summary>
	private static long NationalAlbumChannelCapacity(MarketRegion[] regions, int year) {
		long total = 0;
		foreach (MarketRegion region in regions ?? Array.Empty<MarketRegion>()) {
			int baseCapacity = Mathf.Max(0, Mathf.RoundToInt(region.EconomicPopulation * 1_000_000f * region.GetBuyingPopulationPercentage()
				* WeeklyRegionalPurchaseCapacityMultiplier));
			float era = region.GetAlbumDemandEraProgress(year);
			total += Mathf.RoundToInt(baseCapacity * AlbumModel.GetRetailFulfillmentMaturity(year) *
				(AlbumChannelShareEraC0 + AlbumChannelShareEraC1 * era + AlbumChannelShareEraC2 * era * era));
		}
		return total;
	}

	// Shelf a record can physically occupy in a market: record-store racks it can always
	// reach, plus department-store racks it has to earn. The rack share is gated on the
	// record being proven and weighted by the decade's shift toward rack and discount retail.
	private static float RegionalPhysicalCapacity(
		MarketRegion region, RecordRuntimeData record, RegionalRecordData data, bool labelShipsHere, int chartPosition) {
		if (region?.distribution == null) return 0f;
		float rackShelf = labelShipsHere ? 1f : ChartSimulator.GetRackJobberShelfMultiplier(
			chartPosition, data?.peakBreakoutScore ?? 0f,
			TimeManager.Instance?.CurrentDate.year ?? 1960);
		return ((region.distribution.recordStoreCount * 100f) +
			(region.distribution.departmentStoreCount * 200f * rackShelf)) * CensusPopulation.EconomicScale;
	}

	internal float GetRegionalDemandScale(MarketRegion region) {
		if (region == null) return 1f;
		if (regionalDemandScaleById.TryGetValue(region.regionId, out float cached)) return cached;

		float reference = 0f;
		if (allRegions != null) {
			foreach (MarketRegion candidate in allRegions) {
				if (candidate == null) continue;
				reference = Mathf.Max(reference, candidate.GetRecordBuyingPopulation());
			}
		}
		float scale = CalculateRegionalDemandScale(region.GetRecordBuyingPopulation(), reference);
		regionalDemandScaleById[region.regionId] = scale;
		return scale;
	}

	/// <summary>
	/// Share of the national record-buying population covered by the given regions.
	/// A distributor's borrowed reach is worth exactly the market its owned network
	/// actually reaches, so this is the correct basis for deal terms.
	/// </summary>
	public float GetNationalMarketShareForRegions(IEnumerable<string> regionIds) {
		if (regionIds == null || allRegions == null) return 0f;
		var covered = new HashSet<string>(regionIds, StringComparer.Ordinal);
		float total = 0f;
		float reached = 0f;
		foreach (MarketRegion region in allRegions) {
			if (region == null) continue;
			float buyingPopulation = region.GetRecordBuyingPopulation();
			total += buyingPopulation;
			if (covered.Contains(region.regionId)) reached += buyingPopulation;
		}
		return total > 0f ? Mathf.Clamp(reached / total, 0f, 1f) : 0f;
	}

	/// <summary>
	/// A degenerate or unauthored region must not silently divide by zero; falling
	/// back to the unscaled thresholds preserves the previous behavior exactly.
	/// </summary>
	internal static float CalculateRegionalDemandScale(float regionBuyingPopulation, float referenceBuyingPopulation) =>
		referenceBuyingPopulation > 0f && regionBuyingPopulation > 0f
			? regionBuyingPopulation / referenceBuyingPopulation
			: 1f;

	/// <summary>
	/// Weekly volume evidence for one region, expressed against that region's own
	/// buying population. Two records selling the same share of their local market
	/// must produce the same evidence regardless of how large that market is.
	/// </summary>
	// Volume already carries the largest single weight below. The former
	// 0.55 + 0.45 * volume envelope multiplied the whole score by volume a second time,
	// so a record at volume 0.61 kept 82.5% of its evidence while one at 0.98 kept 99%.
	// That is the double count section 10.1 of the chart-access handoff identified;
	// region scaling corrected the thresholds feeding volumeInput but left this envelope
	// intact. Narrowing it to 0.70 + 0.30 * volume leaves high-volume incumbents
	// effectively unchanged (0.990 -> 0.993) and relieves the low-volume tail
	// (0.825 -> 0.884), which is where the never-charting population sits.
	internal static float CalculateBreakoutEvidence(float volumeInput, float velocityInput,
		float sustainedInput, float audienceInput, float mediaInput, float genreFit,
		float quality, float unmetInput) {
		float evidence = volumeInput * 0.30f + velocityInput * 0.15f + sustainedInput * 0.09f +
			audienceInput * 0.12f + mediaInput * 0.10f + genreFit * 0.08f +
			quality * 0.08f + unmetInput * 0.08f;
		return evidence * (0.70f + volumeInput * 0.30f);
	}

	internal static float CalculateBreakoutVolumeInput(float rawDemandThisWeek, float unitsSoldThisWeek, float regionScale) {
		float scale = Mathf.Max(regionScale, 0.000001f);
		float rawVolume = Mathf.Clamp((rawDemandThisWeek - 150f * scale) / (3500f * scale), 0f, 1f);
		float fulfilledVolume = Mathf.Clamp(unitsSoldThisWeek / (3000f * scale), 0f, 1f);
		return rawVolume * 0.70f + fulfilledVolume * 0.30f;
	}

	// A region has a record "in play" once its audience knows it or it sells there at the volume the
	// breakout pass already treats as real demand. Regional audience design 3a: written, not yet read.
	internal const float LocalIntroAwareness = 0.08f;

	/// <summary>
	/// Each region's own arrival and best week for a single, against this week's settled sales. Pure
	/// state bookkeeping: no draws, and nothing reads it until the local clocks are switched on.
	/// </summary>
	private void UpdateLocalLifecycle(RecordRuntimeData record) {
		int age = record.weeksSinceRelease;
		foreach (MarketRegion region in allRegions) {
			if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) continue;
			// Regional sync 5a: a region still waiting for the record has not had it in play; TryArrive sets
			// the intro age the week it lands. 5d: local volume is demand, not restock-bound cleared units.
			if (data.awaitingArrival) continue;
			int localUnits = RegionalAudience.LocalLifecycleUnits(data);
			if (data.localIntroAge < 0 && (data.awareness >= LocalIntroAwareness ||
				localUnits >= 150f * GetRegionalDemandScale(region)))
				data.localIntroAge = age;
			if (localUnits > data.localPeakUnits) {
				data.localPeakUnits = localUnits;
				data.localPeakAge = age;
			}
		}
	}

	/// <summary>
	/// Each region's single sales list for this settled week (regional audience 3c): rank 1 is the region's best
	/// seller, ties broken by record id; a single with no sales there is unranked (0). Sorting only, no draws.
	/// </summary>
	private void UpdateLocalSalesRanks() {
		var singles = localSalesRankSinglesScratch;
		singles.Clear();
		for (int i = 0; i < allRecords.Count; i++) {
			RecordRuntimeData record = allRecords[i];
			if (record.baseRecord.format != ReleaseFormat.Album) singles.Add(record);
		}
		var ranked = localSalesRankScratch;
		foreach (MarketRegion region in allRegions) {
			ranked.Clear();
			string regionId = region.regionId;
			for (int i = 0; i < singles.Count; i++) {
				RecordRuntimeData record = singles[i];
				if (!record.regionalData.TryGetValue(regionId, out RegionalRecordData data)) continue;
				data.localSalesRank = 0;
				int localUnits = RegionalAudience.LocalSignalUnits(data);
				if (localUnits > 0) ranked.Add((localUnits, record.baseRecord.recordId, data));
			}
			ranked.Sort((a, b) => a.Units != b.Units ? b.Units.CompareTo(a.Units) : string.CompareOrdinal(a.Id, b.Id));
			for (int i = 0; i < ranked.Count; i++) ranked[i].Data.localSalesRank = i + 1;
		}
	}

	/// <summary>This region's share of the nation's record-buying population, to restate local units at national scale.</summary>
	private float GetRegionalBuyingFraction(MarketRegion region) {
		if (region == null) return 1f;
		if (regionalBuyingFractionById.TryGetValue(region.regionId, out float cached)) return cached;
		float total = 0f;
		foreach (MarketRegion candidate in allRegions) if (candidate != null) total += candidate.GetRecordBuyingPopulation();
		float fraction = total > 0f ? region.GetRecordBuyingPopulation() / total : 1f;
		regionalBuyingFractionById[region.regionId] = fraction;
		return fraction;
	}
	private readonly Dictionary<string, float> regionalBuyingFractionById = new(System.StringComparer.Ordinal);

	private void UpdateRegionalBreakoutState(RecordRuntimeData record, int year) {
		AILabel label = GetLabelById(record.baseRecord.labelId);
		if (label == null) return;
		bool tracksRecognition = ArtistRecognitionService.TracksWeeklyChartCredit && ArtistRecognition.Observing;
		if (tracksRecognition) ArtistRecognitionService.BeginWeeklyChartCredit(record);

		float quality = record.GetQuality();
		int breakoutMarkets = 0;
		int testMarkets = 0;
		float strongest = 0f;
		float velocityTotal = 0f;
		int velocityCount = 0;
		int unmetDemand = 0;
		int coveredCount = 0;
		SimulatedArtist breakoutArtist = ActHistory.Enabled && record.baseRecord.artistId != null
			? ArtistManager.Instance?.GetArtist(record.baseRecord.artistId) : null;

		foreach (MarketRegion region in allRegions) {
			if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) continue;
			bool covered = label.HasDistributionInRegionForRecord(region.regionId, record.baseRecord?.recordId);
			if (covered) coveredCount++;

			// Regional breakout asks whether a record is breaking out *in this
			// region*, which is a per-capita question. The thresholds below were
			// authored as absolute weekly unit counts, so they silently encoded the
			// largest market's scale and applied it everywhere. Regional record
			// buying populations span roughly 12x, so a record performing
			// identically per capita scored an order of magnitude less evidence
			// outside the two biggest regions -- 99% of Rockies record-weeks and
			// 90% of Deep South record-weeks fell under the flat 150-unit floor and
			// produced no volume or velocity evidence at all. Because that evidence
			// gates distribution offers and breakout diffusion, entire regions were
			// structurally locked out of the national chart.
			float regionScale = GetRegionalDemandScale(region);
			float demandFloor = 150f * regionScale;
			float lifecycleDemand = FanAttachment.RegionalOrganicClock
				? data.organicRawDemandThisWeek ?? data.rawDemandThisWeek : data.rawDemandThisWeek;
			float previousDemand = data.previousRawDemand;
			float velocity = previousDemand >= demandFloor
				? (lifecycleDemand - previousDemand) / previousDemand
				: 0f;
			data.salesVelocity = Mathf.Clamp(velocity, -1f, 2f);
			if (previousDemand >= demandFloor && velocity > 0.04f) data.sustainedGrowthWeeks++;
			else if (velocity < -0.08f) data.sustainedGrowthWeeks = 0;

			float volumeInput = CalculateBreakoutVolumeInput(data.rawDemandThisWeek, LocalPromotion.Units(data, LocalPromotion.FeedbackGroup.Audience), regionScale);
			float velocityInput = Mathf.Clamp((velocity + 0.10f) / 0.65f, 0f, 1f);
			float audienceInput = Mathf.Clamp(data.awareness, 0f, 1f);
			PlayerDesk.Instance?.AddSoldOperatorPlay(record, data);
			var (radioMedia, jukeboxMedia) = PlayerDesk.WeightedBreakoutMedia(data);
			PlayerDesk.Instance?.CaptureConvictionRegionalWeek(record, data, currentChartWeek, radioMedia, jukeboxMedia);
			float mediaInput = Mathf.Clamp(radioMedia + jukeboxMedia, 0f, 1f);
			float genreFit = region.GetGenreAcceptance(record.baseRecord.primaryGenre, year);
			// Unmet demand is deliberately NOT multiplied by volumeInput. Scaling it by
			// volume counted volume a third time and cancelled the signal for exactly the
			// labels it describes: a record selling out where its label cannot restock has
			// low fulfilled volume by construction. Measured over 1.27M record-region-weeks,
			// regions a label does not cover carry backorders in 31.05% of weeks against
			// 1.88% for covered ones, so the old form muted proven demand precisely where
			// distribution was the binding constraint -- which is the signal a distributor
			// historically acted on.
			// The reallocation probe gives discovery credit only for this week's blocked orders.
			// Older orders stay in the replenishment ledger until they expire or are served.
			int backorders = PostRationStockClip.Reallocate && IsGenreMarketV2Live
				? data.stockBackordersThisWeek : data.unitsBackordered;
			float unmetInput = Mathf.Clamp(backorders / Mathf.Max(750f * regionScale, data.rawDemandThisWeek), 0f, 1f);
			float sustainedInput = Mathf.Clamp(data.sustainedGrowthWeeks / 3f, 0f, 1f);

			float evidence = CalculateBreakoutEvidence(volumeInput, velocityInput, sustainedInput,
				audienceInput, mediaInput, genreFit, quality, unmetInput);
			// A player's record nobody has sold here has nothing breaking out here, however much of it is on the air.
			if (record.baseRecord.isPlayerOwned && !covered && PlayerDesk.Instance?.HasSoldInRegion(record, region.regionId) == false)
				evidence = volumeInput = data.breakoutScore = data.peakBreakoutScore = 0f;
			float response = evidence >= data.breakoutScore ? 0.48f : 0.28f;
			data.breakoutScore = Mathf.Lerp(data.breakoutScore, evidence, response);
			data.peakBreakoutScore = Mathf.Max(data.peakBreakoutScore, data.breakoutScore);
			RegionalHitDealGate.Observe(data, volumeInput, record.weeksSinceRelease);

			if (data.breakoutScore >= LocalTractionActivationScore) {
				data.tractionWeeks++;
			} else {
				data.tractionWeeks = Mathf.Max(0, data.tractionWeeks - 1);
			}
			if (evidence < 0.18f || (velocity < -0.35f && lifecycleDemand < 1500f * regionScale)) data.collapseWeeks++;
			else data.collapseWeeks = 0;

			if (data.breakoutScore >= 0.40f && data.tractionWeeks >= 2) {
				data.breakoutStage = RegionalBreakoutStage.RegionalBreakout;
			} else if (data.breakoutScore >= LocalTractionActivationScore && data.breakoutStage < RegionalBreakoutStage.RegionalBreakout) {
				data.breakoutStage = RegionalBreakoutStage.LocalTraction;
			} else if (data.collapseWeeks >= 2 && data.breakoutStage < RegionalBreakoutStage.RegionalBreakout) {
				data.breakoutStage = RegionalBreakoutStage.None;
			}
			if (data.collapseWeeks >= 2 && data.breakoutStage >= RegionalBreakoutStage.RegionalBreakout) {
				data.breakoutStage = RegionalBreakoutStage.LocalTraction;
			}

			if (data.breakoutStage >= RegionalBreakoutStage.RegionalBreakout) {
				breakoutMarkets++;
				if (ActHistory.Enabled && covered && breakoutArtist != null)
					ActHistory.Breakout(breakoutArtist,
						record.baseRecord.recordId, region.regionId, covered, chartWeekEndingDate);
				if (tracksRecognition) record.recognitionBreakoutRegions.Add(region.regionId);
			}
			if (data.neighboringMarketTestStrength >= 0.08f) testMarkets++;
			strongest = Mathf.Max(strongest, data.breakoutScore);
			if (previousDemand >= demandFloor) { velocityTotal += data.salesVelocity; velocityCount++; }
			unmetDemand += backorders;

			data.breakoutVolumeInput = volumeInput;
			data.breakoutVelocityInput = velocityInput;
			data.breakoutAudienceInput = audienceInput;
			data.breakoutMediaInput = mediaInput;
			data.breakoutGenreFitInput = genreFit;
			data.breakoutQualityInput = quality;
			data.breakoutUnmetDemandInput = unmetInput;
			data.breakoutAwarenessGain = 0f;
			data.breakoutRadioGain = 0f;
			data.breakoutWordOfMouthGain = 0f;
			data.previousRawDemand = lifecycleDemand;
		}

		record.regionalBreakoutCount = breakoutMarkets;
		record.neighboringMarketTestCount = testMarkets;
		record.peakRegionalBreakoutStrength = Mathf.Max(record.peakRegionalBreakoutStrength, strongest);
		record.sustainedSalesVelocity = velocityCount > 0 ? velocityTotal / velocityCount : 0f;
		record.unmetRegionalDemand = unmetDemand;
		record.coveredRegionCount = coveredCount;
		float marketBreadth = Mathf.Clamp((breakoutMarkets + testMarkets * 0.35f) / 2.5f, 0f, 1f);
		record.crossoverCandidateStrength = strongest * marketBreadth;
		if ((breakoutMarkets >= 2 || (breakoutMarkets >= 1 && testMarkets >= 2)) && strongest >= 0.46f) {
			foreach (RegionalRecordData data in record.regionalData.Values) {
				if (data.breakoutStage >= RegionalBreakoutStage.RegionalBreakout)
					data.breakoutStage = RegionalBreakoutStage.NationalCrossoverCandidate;
			}
		}
	}

	// Discovery reinforcement ramps from zero at LocalTractionActivationScore to full a
	// fixed 0.40 above it, so lowering the activation shifts the whole ramp down in
	// lockstep and a record newly admitted to the basin earns a correspondingly small
	// initial gain rather than a step.
	internal static float CalculateBreakoutDiscoveryStrength(float breakoutScore) =>
		Mathf.Clamp((breakoutScore - LocalTractionActivationScore) / 0.40f, 0f, 1f);

	private void ApplyBreakoutDiscovery(RecordRuntimeData record) {
		AILabel label = GetLabelById(record.baseRecord.labelId);
		if (label == null) return;
		// Chart exposure remains the larger engine, but proven regional discovery
		// does not disappear merely because the record crossed position 100.
		float discoveryScale = record.currentPosition > 0 ? 0.75f : 1f;

		float nationalGain = 0f;
		foreach (MarketRegion sourceRegion in allRegions) {
			if (!record.regionalData.TryGetValue(sourceRegion.regionId, out RegionalRecordData source)) continue;
			if (source.breakoutStage < RegionalBreakoutStage.LocalTraction) continue;

			float strength = CalculateBreakoutDiscoveryStrength(source.breakoutScore);
			float localAwarenessGain = source.breakoutStage >= RegionalBreakoutStage.RegionalBreakout
				? 0.006f + strength * 0.014f
				: 0.001f + strength * 0.003f;
			float localRadioGain = source.breakoutStage >= RegionalBreakoutStage.RegionalBreakout
				? 0.0025f + strength * 0.007f
				: strength * 0.001f;
			localAwarenessGain *= discoveryScale;
			localRadioGain *= discoveryScale;
			localAwarenessGain = AddWithinHeadroom(ref source.awareness, localAwarenessGain, 0.58f);
			// Regional discovery still builds awareness and jukebox presence in a market whose
			// stations have cut the record -- people hear about it, and the box in the diner does not
			// take orders from a programme director -- but it cannot put it back on the playlist. The
			// drop is a one-way latch and every writer of radioPlay has to honour it or it leaks.
			if (!source.stationsDropped) {
				source.breakoutRadioGain += AddWithinHeadroom(ref source.radioPlay, localRadioGain, 0.45f);
			}
			AddWithinHeadroom(ref source.jukeboxPlay, strength * 0.006f * discoveryScale, 0.55f);
			source.breakoutAwarenessGain += localAwarenessGain;

			float womGain = strength * (source.breakoutStage >= RegionalBreakoutStage.RegionalBreakout ? 0.005f : 0.001f) * discoveryScale;
			womGain = AddWithinHeadroom(ref record.wordOfMouth, womGain, 0.72f);
			source.breakoutWordOfMouthGain += womGain;
			nationalGain += womGain * 0.30f;

			if (source.breakoutStage < RegionalBreakoutStage.RegionalBreakout || source.tractionWeeks < 2) continue;
			float propagationCapacity = 0.25f + label.EffectiveNationalReachForRecord(record.baseRecord?.recordId) * 0.45f +
				label.DistributionStrengthForRecord(record.baseRecord?.recordId) * 0.30f;
			foreach (string neighborId in GetNeighborRegionIds(sourceRegion.regionId)) {
				if (!record.regionalData.TryGetValue(neighborId, out RegionalRecordData neighbor)) continue;
				float testGain = strength * propagationCapacity * 0.10f * discoveryScale;
				neighbor.neighboringMarketTestStrength = Mathf.Clamp(neighbor.neighboringMarketTestStrength * 0.78f + testGain, 0f, 1f);
				neighbor.breakoutSourceRegionId = sourceRegion.regionId;
				if (neighbor.breakoutStage < RegionalBreakoutStage.RegionalBreakout)
					neighbor.breakoutStage = RegionalBreakoutStage.NeighboringMarketTest;
				float neighborAwarenessGain = 0.002f + testGain * 0.040f;
				float neighborRadioGain = testGain * 0.012f;
				neighborAwarenessGain = AddWithinHeadroom(ref neighbor.awareness, neighborAwarenessGain, 0.34f);
				if (!neighbor.stationsDropped) {
					neighbor.breakoutRadioGain += AddWithinHeadroom(ref neighbor.radioPlay, neighborRadioGain, 0.24f);
				}
				neighbor.breakoutAwarenessGain += neighborAwarenessGain;
			}
		}
		float crossoverBreadth = Mathf.Clamp((record.crossoverCandidateStrength - 0.15f) / 0.35f, 0f, 1f);
		float crossoverGain = crossoverBreadth * 0.015f * discoveryScale;
		AddWithinHeadroom(ref record.awareness, Mathf.Min(0.005f * discoveryScale, nationalGain) + crossoverGain, NationalSingleAwarenessCeiling);
		// Not a discovery cap: this runs for every single every week and pulls national awareness grown in
		// step 1 (chart visibility, radio, word of mouth) back to the ceiling. The economy was calibrated
		// with it in place, so it stays until it is removed deliberately and measured on its own.
		record.awareness = Mathf.Min(NationalSingleAwarenessCeiling, record.awareness);
	}

	internal const float NationalSingleAwarenessCeiling = 0.60f;

	// Discovery ceilings bound what discovery itself can build, not the stock. Awareness or rotation
	// earned above a ceiling through another channel stays put: a discovery deposit adds into the
	// remaining headroom or nothing, never pulls the stock down to the ceiling. Returns the gain applied.
	internal static float AddWithinHeadroom(ref float stock, float gain, float ceiling) {
		if (gain <= 0f || stock >= ceiling) return 0f;
		float before = stock;
		stock = Mathf.Min(ceiling, stock + gain);
		return stock - before;
	}

	private static readonly string[] NeighborsEastCoast = { "deepsouth", "greatlakes" };
	private static readonly string[] NeighborsGreatLakes = { "deepsouth", "eastcoast", "greatplains" };
	private static readonly string[] NeighborsGreatPlains = { "greatlakes", "rockies", "southwest" };
	private static readonly string[] NeighborsDeepSouth = { "eastcoast", "greatlakes", "southwest" };
	private static readonly string[] NeighborsSouthwest = { "deepsouth", "greatplains", "rockies", "westcoast" };
	private static readonly string[] NeighborsRockies = { "greatplains", "southwest", "westcoast" };
	private static readonly string[] NeighborsWestCoast = { "rockies", "southwest" };

	public static string[] GetNeighborRegionIds(string regionId) => regionId switch {
		"eastcoast" => NeighborsEastCoast,
		"greatlakes" => NeighborsGreatLakes,
		"greatplains" => NeighborsGreatPlains,
		"deepsouth" => NeighborsDeepSouth,
		"southwest" => NeighborsSouthwest,
		"rockies" => NeighborsRockies,
		"westcoast" => NeighborsWestCoast,
		_ => Array.Empty<string>()
	};

	private void AssignChartPositions(List<RecordRuntimeData> sortedRecords, bool triggerEvents) {
		AssignChartPositions(sortedRecords, triggerEvents, ReleaseFormat.Single, chartSize, bubblingUnderPositions);
	}

	private void AssignChartPositions(
		List<RecordRuntimeData> sortedRecords,
		bool triggerEvents,
		ReleaseFormat format,
		int publishedChartSize,
		Dictionary<RecordRuntimeData, int> bubblingPositions) {
		var wasOnChart = new HashSet<RecordRuntimeData>(
			allRecords.Where(r => r.baseRecord.format == format && r.currentPosition > 0)
		);
		var previousBubbling = new HashSet<RecordRuntimeData>(bubblingPositions.Keys);
		bubblingPositions.Clear();

		int bestClimb = 0, worstDrop = 0;
		RecordRuntimeData fastestRiser = null, steepestFaller = null;
		for (int i = 0; i < sortedRecords.Count; i++) {
			var record = sortedRecords[i];
			record.isFastestRiser = record.isSteepestFaller = false;
			int newPosition = i + 1;
			bool isPublished = newPosition <= publishedChartSize;

			if (!isPublished) {
				bubblingPositions[record] = newPosition;
				if (record.currentPosition > 0) {
					record.lastWeekPosition = record.currentPosition;
					record.currentPosition = 0;
					record.isBullet = false;
					record.isAnchor = true;
					if (triggerEvents) OnRecordLeftChart?.Invoke(record);
				}
				wasOnChart.Remove(record);
				continue;
			}

			int internalPreviousPosition = record.currentPosition > 0
				? record.currentPosition
				: (previousBubbling.Contains(record) ? publishedChartSize + 1 : 0);
			record.lastWeekPosition = internalPreviousPosition <= publishedChartSize ? internalPreviousPosition : 0;
			if (SongPurchaseSaturation.RecentCoverNovelty && triggerEvents && format == ReleaseFormat.Single && newPosition <= 100)
				SongPurchaseSaturation.NoteHot100(record.baseRecord, currentChartWeek);

			if (ArtistRecognitionService.TracksWeeklyChartCredit && ArtistRecognition.Observing) {
				ArtistRecognitionService.BeginWeeklyChartCredit(record);
				if (newPosition <= 10 && (!triggerEvents || record.chartRecognitionLastSettledWeek < currentChartWeek))
					record.recognitionTopTenWeeks = Math.Min(12, record.recognitionTopTenWeeks.GetValueOrDefault() + 1);
			}
			if (record.currentPosition == 0) {
				if (record.weeksOnChart == 0) record.weeksOnChart = 1;
				else record.weeksOnChart++;
				if (triggerEvents) OnRecordEnteredChart?.Invoke(record);
			} else {
				record.weeksOnChart++;
			}

			int previousPeak = record.peakPosition;
			if (previousPeak == 0 || newPosition < previousPeak) record.peakPosition = newPosition;

			// A single settles each radio milestone once, even across separate chart runs.
			if (triggerEvents && format == ReleaseFormat.Single) {
				if (newPosition == 1 && previousPeak != 1) {
					OnRecordHitNumberOne?.Invoke(record);
					stationNetwork?.CreditStationsOnChartEntry(record, currentChartWeek, isNumberOne: true);
				}
				if (newPosition <= 10 && (previousPeak == 0 || previousPeak > 10))
					stationNetwork?.CreditStationsOnChartEntry(record, currentChartWeek, isNumberOne: false);
			}

			if (newPosition <= 10) record.weeksInTopTen++;

			// Movement indicators
			if (record.lastWeekPosition > 0) {
				int movement = record.lastWeekPosition - newPosition;
				record.isBullet = movement >= 3;
				record.isAnchor = movement <= -3;
				if (movement >= 3 && movement > bestClimb) { bestClimb = movement; fastestRiser = record; }
				if (movement <= -3 && movement < worstDrop) { worstDrop = movement; steepestFaller = record; }
			} else {
				record.isBullet = newPosition <= 40;
				record.isAnchor = false;
			}

			record.currentPosition = newPosition;
			if (triggerEvents && ActHistory.Enabled && record.baseRecord.artistId != null)
				ActHistory.Chart(ArtistManager.Instance?.GetArtist(record.baseRecord.artistId),
					record.baseRecord.recordId, newPosition, chartWeekEndingDate);
			if (triggerEvents) OnRecordChartUpdated?.Invoke(record);
			wasOnChart.Remove(record);
		}

		if (fastestRiser != null) fastestRiser.isFastestRiser = true;
		if (steepestFaller != null) steepestFaller.isSteepestFaller = true;

		// Records that fell off
		foreach (var record in wasOnChart) {
			record.lastWeekPosition = record.currentPosition;
			record.currentPosition = 0;
			record.isBullet = false;
			record.isAnchor = true;
			record.isFastestRiser = record.isSteepestFaller = false;
			if (triggerEvents) OnRecordLeftChart?.Invoke(record);
		}
	}

	// ========================================================================
	// GENRE MOMENTUM
	// ========================================================================

	private void UpdateGenreMomentum() {
		foreach (Genre g in GenreDomains.Current) {
			genreMomentum[g] *= momentumDecayRate;
		}

		foreach (var record in currentChart) {
			Genre genre = record.baseRecord.primaryGenre;

			float positionScore = (chartSize - record.currentPosition + 1) * chartPositionWeight;
			float salesScore = record.unitsThisWeek * salesWeight;

			if (record.isBullet) {
				positionScore *= 1.5f;
			}

			// Momentum is scoped to the active genre domain: it is seeded, decayed and
			// clamped over GenreDomains.Current, so a genre outside that domain has no
			// slot to accumulate into and would never be decayed if one were created.
			// ArtistManager.GetRelatedGenre is not domain-aware and hands back canonical
			// genres — BluesRock draws BritishBlues — which threw KeyNotFoundException on
			// the disabled route as soon as such a pairing charted. Every read path here
			// already guards the same way.
			AddGenreMomentum(genre, positionScore + salesScore);

			if (record.baseRecord.secondaryGenre != record.baseRecord.primaryGenre) {
				AddGenreMomentum(record.baseRecord.secondaryGenre, (positionScore + salesScore) * 0.3f);
			}
		}

		foreach (Genre g in GenreDomains.Current) {
			genreMomentum[g] = Mathf.Clamp(genreMomentum[g], -0.5f, 1f);
		}

		if (debugMode) {
			var topGenres = genreMomentum
				.OrderByDescending(kvp => kvp.Value)
				.Take(5);
			GD.Print($"Top genre momentum: {string.Join(", ", topGenres.Select(kvp => $"{kvp.Key}:{kvp.Value:F2}"))}");
		}
	}

	private void AddGenreMomentum(Genre genre, float contribution) {
		if (genreMomentum.ContainsKey(genre)) genreMomentum[genre] += contribution;
	}

	public float GetEffectiveGenreAcceptance(Genre genre) {
		if (GenreMarketV2.Enabled && currentChartWeek > 0) {
			int releaseYear = TimeManager.Instance?.CurrentDate.year ?? 1960;
			Genre canonical = GenreCatalog.MapLegacy(genre, releaseYear);
			float baseline = GenreCatalog.Get(canonical).GetBaseline(GetContinuousSimulationYear());
			float legacyMomentum = genreMomentum.ContainsKey(genre) ? genreMomentum[genre] : 0f;
			return Mathf.Clamp(baseline + (legacyMomentum * momentumInfluence), 0.05f, 1f);
		}
		float baseAcceptance = 0.5f;
		if (baseZeitgeist != null && baseZeitgeist.genreAcceptance.ContainsKey(genre)) {
			baseAcceptance = baseZeitgeist.genreAcceptance[genre];
		}

		float momentum = genreMomentum.ContainsKey(genre) ? genreMomentum[genre] : 0f;
		float adjusted = baseAcceptance + (momentum * momentumInfluence);

		return Mathf.Clamp(adjusted, 0.05f, 1f);
	}

	private static float GetContinuousSimulationYear() {
		GameDate date = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int daysInYear = DateTime.IsLeapYear(date.year) ? 366 : 365;
		int dayOfYear = new DateTime(date.year, date.month, date.day).DayOfYear;
		return date.year + (dayOfYear - 1f) / daysInYear;
	}

	public float GetGenreMomentum(Genre genre) {
		return genreMomentum.ContainsKey(genre) ? genreMomentum[genre] : 0f;
	}

	// ========================================================================
	// HELPERS
	// ========================================================================

	private float GetGenreFit(Genre genre, MarketRegion region) {
		if (region.genrePreferences == null) return 0.75f;

		var pref = region.genrePreferences.FirstOrDefault(p => p.genre == genre);
		if (pref != null) {
			return 0.75f + (pref.affinity * 0.5f);
		}
		return 0.75f;
	}

	private void CullDeadRecords(bool includeChartedRecords) {
		// The cull exists to stop the AI catalogue growing without bound -- tens of thousands of dead AI
		// titles is the runtime cost it protects against. The PLAYER has a handful of records, and those
		// records are their discography: PlayerDesk.ReleasedRecords is a live projection of allRecords, so
		// culling one deleted it from the catalogue, from the save, and left every id reference elsewhere
		// (consignment lots, press inventory, rolodex airplay watches) dangling on a raw "player_2". A
		// player who wants to leave 300 copies of a two-year-old single sitting in a town's shops may.
		//
		// The run still has to be SETTLED, though. A never-charted record's only route to its career and
		// cultural reads is the retirement path (a charting one gets there via OnRecordLeftChart), so a
		// blanket exemption would quietly cost the player's flops their acclaim/evolution/song feedback.
		// Settling and culling are therefore split: the player's dead stock is settled and kept.
		var expired = cullExpiredScratch;
		expired.Clear();
		for (int i = 0; i < allRecords.Count; i++) {
			RecordRuntimeData record = allRecords[i];
			if (IsRecordRetirable(record, includeChartedRecords)) expired.Add(record);
		}
		var recordsToRetire = cullToRetireScratch;
		recordsToRetire.Clear();
		for (int i = 0; i < expired.Count; i++) {
			RecordRuntimeData record = expired[i];
			if (record.baseRecord.isPlayerOwned) { SettlePlayerRecordRun(record); continue; }
			recordsToRetire.Add(record);
		}

		for (int i = 0; i < recordsToRetire.Count; i++) RetireRecord(recordsToRetire[i]);
		// RetireRecord no longer removes from allRecords one-by-one (List.Remove is O(N), so retiring R
		// records was O(R*N) -- the accidental quadratic that made this phase grow ~N^2.8 with album
		// count). Batch the removal into a single O(N) pass with the same net result and record order.
		if (recordsToRetire.Count > 0) {
			var retired = cullRetiredScratch;
			retired.Clear();
			for (int i = 0; i < recordsToRetire.Count; i++) retired.Add(recordsToRetire[i]);
			allRecords.RemoveAll(retired.Contains);
			retired.Clear();
			indexedRecords = null;
		}

		if (debugMode && recordsToRetire.Count > 0) {
			GD.Print($"ChartManager: Retired {recordsToRetire.Count} dead records. Active: {allRecords.Count}");
		}
	}

	private bool IsRecordRetirable(RecordRuntimeData record, bool includeChartedRecords) {
		if (record.physicalInventory?.OrderUnits > 0) return false;
			if (record.baseRecord.format == ReleaseFormat.Album) {
				if (record.currentPosition != 0 || record.unitsThisWeek >= albumCatalogSalesFloor) return false;
				if (record.weeksOnChart == 0) return record.weeksSinceRelease >= albumNeverChartedToleranceWeeks;
				return GetWeeksSinceLastCharted(record) >= albumChartedToleranceWeeks &&
					GetWeeksSinceSalesAboveRetirementFloor(record) >= albumChartedToleranceWeeks;
			}
			if (record.currentPosition != 0 || record.unitsThisWeek >= RetirementSalesFloor) return false;

			bool neverChartedExpired = record.weeksOnChart == 0 &&
				// Confirmed dead stock leaves after five consecutive under-floor weeks.
				// The older-catalog backstop prevents a title that repeatedly resets the
				// clock from receiving an effectively open-ended shelf life.
				(GetWeeksSinceSalesAboveRetirementFloor(record) >= NeverChartedHorizonWeeks ||
				 record.weeksSinceRelease > NeverChartedMaximumAgeWeeks);
			bool chartedExpired = includeChartedRecords &&
				record.weeksOnChart > 0 &&
				record.totalUnitsSold > 0 &&
				GetTotalRadioPlay(record) < 0.1f;
			bool chartedRelevanceExpired = record.weeksOnChart > 0 &&
				record.totalUnitsSold > 0 &&
				(GetWeeksSinceLastCharted(record) >= ChartedRelevanceHorizonWeeks ||
				 GetWeeksSinceSalesAboveRetirementFloor(record) >= ChartedRelevanceHorizonWeeks);

			return neverChartedExpired || chartedExpired || chartedRelevanceExpired;
	}

	private void RetireRecord(RecordRuntimeData record) {
		if (record?.baseRecord == null) return;
		PhysicalPressingInventory.Retire(record);
		if (lastCompletedWeekSettlement?.Entries != null) {
			CompletedWeekSettlementEntry entry = lastCompletedWeekSettlement.FindEntry(record.baseRecord.recordId);
			if (entry != null) entry.RetiredAfterSettlement = true;
		}
		if (record.baseRecord.format == ReleaseFormat.Single) {
			AlbumTrack track = CreateTrackSnapshot(record);
			if (record.peakPosition is >= 1 and <= 40 && record.lastChartedAge >= 0) {
				track.sourceArtistId = record.baseRecord.artistId;
				track.lastChartedWeek = currentChartWeek - GetWeeksSinceLastCharted(record);
				if (TracksRetiredHitHeat && !string.IsNullOrEmpty(track.sourceArtistId))
					recentRetiredHits.Add(track);
			}
			retiredTrackArchive[record.baseRecord.recordId] = track;
		}
		OnRecordRetired?.Invoke(record);
		// Prune the retired record from the reporter stations' per-record dictionaries (radio doc c).
		stationNetwork?.OnRecordRetired(record.baseRecord.recordId);

		var artist = ArtistManager.Instance?.GetArtist(record.baseRecord.artistId);
		if (artist != null) {
			if (ArtistRecognitionService.TracksWeeklyChartCredit && !AlbumCareerCreditProbe.Withholds(record))
				ArtistRecognitionService.SettleWeeklyChartCredit(artist, record, currentChartWeek, ArtistRecognition.WeeklyChartCredit);
			RosterManager.Instance?.RecordChartRunComplete(artist, record);
		}

		CompetitorManager.Instance?.RecordRetired(record);
		BoundedAudienceProbe.Forget(record);
		// allRecords removal is batched by the caller (CullDeadRecords) to avoid O(R*N) list scans.
		recordById.Remove(record.baseRecord.recordId);
	}

	/// <summary>
	/// Closes out a player record's chart run WITHOUT removing it from the catalogue. Everything
	/// <see cref="RetireRecord"/> does that is bookkeeping -- the track snapshot and the career/cultural
	/// reads -- happens here; everything it does that is a deletion -- the station prune, the label's
	/// active-record removal, the id-index drop -- does not. The record stays in allRecords, so it stays
	/// in the player's discography, keeps its title on every id reference, and goes on selling out of the
	/// trunk. Latched on the completion flags (both persist), so the weekly cull re-reaching a settled
	/// record is a no-op rather than a repeated read.
	/// </summary>
	private void SettlePlayerRecordRun(RecordRuntimeData record) {
		if (record?.baseRecord == null) return;
		var artist = ArtistManager.Instance?.GetArtist(record.baseRecord.artistId);
		if (ArtistRecognitionService.TracksWeeklyChartCredit && !AlbumCareerCreditProbe.Withholds(record))
			ArtistRecognitionService.SettleWeeklyChartCredit(artist, record, currentChartWeek, ArtistRecognition.WeeklyChartCredit);
		if (record.artistChartRunCompleted && record.culturalRunCompleted) return;
		if (record.baseRecord.format == ReleaseFormat.Single) {
			// Insurance only: recordById still resolves this record, so TryResolveTrackSnapshot never
			// reaches the archive for it. It is what lets a save damaged by the old cull be repaired.
			retiredTrackArchive[record.baseRecord.recordId] = CreateTrackSnapshot(record);
		}
		if (artist != null) RosterManager.Instance?.RecordChartRunComplete(artist, record);
	}

	/// <summary>Reads the retired-track archive directly, without the live-record lookup or the telemetry
	/// counters of <see cref="TryResolveTrackSnapshot"/>. Used by the player layer's load-time repair for
	/// records a pre-fix save lost to the cull.</summary>
	public bool TryGetRetiredTrackSnapshot(string recordId, out AlbumTrack track) {
		track = null;
		return recordId != null && retiredTrackArchive.TryGetValue(recordId, out track);
	}

	private void RebuildRecordIndex() {
		recordById.Clear();
		foreach (RecordRuntimeData record in allRecords) recordById[record.baseRecord.recordId] = record;
		indexedRecords = null;
	}

	// Additions during release processing only extend the groups. Retirement, restore, reordering,
	// transfers and the temporary opening-week catalogues require a fresh pass in allRecords order.
	private List<RecordRuntimeData> indexedRecords;
	private int indexedCount;
	private readonly Dictionary<string, List<RecordRuntimeData>> recordsByLabel = new(StringComparer.Ordinal);
	private readonly Dictionary<string, List<RecordRuntimeData>> recordsByArtist = new(StringComparer.Ordinal);
	public void NoteRecordOwnershipChanged() => indexedRecords = null;

	private void EnsureRecordGroups() {
		if (!ReferenceEquals(indexedRecords, allRecords)) {
			recordsByLabel.Clear();
			recordsByArtist.Clear();
			indexedRecords = allRecords;
			indexedCount = 0;
		}
		for (; indexedCount < allRecords.Count; indexedCount++) {
			var record = allRecords[indexedCount];
			if (record?.baseRecord?.labelId is string label) {
				if (!recordsByLabel.TryGetValue(label, out var group)) recordsByLabel.Add(label, group = new());
				group.Add(record);
			}
			if (record?.baseRecord?.artistId is string artist) {
				if (!recordsByArtist.TryGetValue(artist, out var group)) recordsByArtist.Add(artist, group = new());
				group.Add(record);
			}
		}
	}

	/// <summary>Live records in release order, across all labels. Valid until the record set changes.</summary>
	internal IReadOnlyList<RecordRuntimeData> GetRecordsForArtist(string artistId) {
		if (artistId == null) return allRecords.Where(r => r?.baseRecord != null && r.baseRecord.artistId == null).ToList();
		EnsureRecordGroups();
		return recordsByArtist.TryGetValue(artistId, out var records) ? records : System.Array.Empty<RecordRuntimeData>();
	}
	/// <summary>The live records whose base record belongs to <paramref name="labelId"/>, in GetAllRecords order. Read-only;
	/// valid until the record set changes. A null id gets GetAllRecords filtered to null owners.</summary>
	public IReadOnlyList<RecordRuntimeData> GetRecordsForLabel(string labelId) {
		if (labelId == null) return allRecords.Where(record => record?.baseRecord != null && record.baseRecord.labelId == null).ToList();
		EnsureRecordGroups();
		return recordsByLabel.TryGetValue(labelId, out var records) ? records : (IReadOnlyList<RecordRuntimeData>)System.Array.Empty<RecordRuntimeData>();
	}

	/// <summary>
	/// Save/load: swaps the player's in-world records for a restored snapshot. Every player-owned record is
	/// dropped from the active set, the restored runtime records are added with their chart/regional state
	/// intact, and the id index is rebuilt. AI records are untouched. On a same-session load this replaces
	/// the live player records; on a relaunch (fresh world with none) it simply seeds them back in so the
	/// player's catalogue keeps charting and selling from where it left off.
	/// </summary>
	public void RestorePlayerRecords(IEnumerable<RecordRuntimeData> restored) {
		allRecords.RemoveAll(record => record.baseRecord != null && record.baseRecord.isPlayerOwned);
		foreach (RecordRuntimeData record in restored ?? Enumerable.Empty<RecordRuntimeData>())
			if (record?.baseRecord != null) allRecords.Add(record);
		RebuildRecordIndex();
	}

	internal Dictionary<string, int> CapturePlayerRecordPositions() {
		var positions = new Dictionary<string, int>(StringComparer.Ordinal);
		for (int i = 0; i < allRecords.Count; i++) {
			var record = allRecords[i]?.baseRecord;
			if (record?.isPlayerOwned == true) positions.Add(record.recordId, i);
		}
		return positions.Count == 0 ? null : positions;
	}

	internal void RestorePlayerRecordPositions(Dictionary<string, int> positions) {
		if (positions == null) return;
		var players = allRecords.Where(r => r?.baseRecord?.isPlayerOwned == true)
			.ToDictionary(r => r.baseRecord.recordId, StringComparer.Ordinal);
		if (players.Count != positions.Count || positions.Any(p => !players.ContainsKey(p.Key) || p.Value < 0 || p.Value >= allRecords.Count) ||
			positions.Values.Distinct().Count() != positions.Count)
			throw new InvalidOperationException("Invalid player record positions in continuation state.");
		allRecords.RemoveAll(r => r?.baseRecord?.isPlayerOwned == true);
		foreach (var position in positions.OrderBy(p => p.Value)) allRecords.Insert(position.Value, players[position.Key]);
		RebuildRecordIndex();
	}

	// ========================================================================
	// FULL-WORLD SAVE -- the AI records and the chart runtime state. Player records are excluded (the player
	// layer owns them and re-injects via RestorePlayerRecords, which runs after this).
	// ========================================================================

	private static bool IsAiRecord(RecordRuntimeData r) => r?.baseRecord != null && !r.baseRecord.isPlayerOwned;

	/// <summary>Snapshots the AI record catalogue and the chart runtime state. Records serialize whole
	/// (baseRecord and retired AlbumTracks via the field-only contract); chart membership travels as ids.</summary>
	public void CaptureRecords(WorldSaveData w) {
		w.Records = allRecords.Where(IsAiRecord).ToList();
		// Only persist record-keyed chart state whose record is in the saved catalogue -- some maps (e.g.
		// previousChartPoints) can retain a retired record that is no longer in allRecords, which would fail to
		// relink on load. Anchoring to the saved set keeps capture and rehydrate symmetric (byte-identical).
		var live = new HashSet<string>(w.Records.Select(r => r.baseRecord.recordId), StringComparer.Ordinal);
		bool Live(RecordRuntimeData r) => IsAiRecord(r) && live.Contains(r.baseRecord.recordId);

		w.CurrentChartIds = currentChart.Where(Live).Select(r => r.baseRecord.recordId).ToList();
		w.CurrentAlbumChartIds = currentAlbumChart.Where(Live).Select(r => r.baseRecord.recordId).ToList();
		w.BubblingUnderPositions = bubblingUnderPositions.Where(kv => Live(kv.Key))
			.ToDictionary(kv => kv.Key.baseRecord.recordId, kv => kv.Value);
		w.AlbumBubblingUnderPositions = albumBubblingUnderPositions.Where(kv => Live(kv.Key))
			.ToDictionary(kv => kv.Key.baseRecord.recordId, kv => kv.Value);
		w.PreviousChartPoints = previousChartPoints.Where(kv => Live(kv.Key))
			.ToDictionary(kv => kv.Key.baseRecord.recordId, kv => kv.Value);
		w.GenreMomentum = (genreMomentum ?? new Dictionary<Genre, float>()).ToDictionary(kv => (int)kv.Key, kv => kv.Value);
		w.CompUseCountByRecordId = new Dictionary<string, int>(compUseCountByRecordId);
		w.RetiredTrackArchive = new Dictionary<string, AlbumTrack>(retiredTrackArchive);
		w.RegionalDemandScaleById = new Dictionary<string, float>(regionalDemandScaleById);
		w.RegionalSingleSellThrough = new Dictionary<string, float>(regionalSingleSellThrough);
		w.RecordIdCounter = recordIdCounter;
		w.CanonicalLiveIdentitiesApplied = canonicalLiveIdentitiesApplied;
		w.HistoricalStationTowns = StationTowns.Active;
	}

	/// <summary>Rebuilds the AI record catalogue and chart runtime state in place. allRecords is mutated (not
	/// replaced); chart lists/maps relink to the rebuilt record index. Player records re-join at the next
	/// weekly recompute; their per-record state is restored separately by the player layer.</summary>
	/// <summary>Builds the reporter-station panel + payola ledger from the reproducible station seed for the
	/// given year. Shared by _Ready and the full-world load.</summary>
	private void BuildRadioPanel(int year) {
		ulong stationSeed = (SimulationSeedBootstrap.RequestedSeed ?? 1UL) ^ StationSeedSalt;
		stationNetwork = new StationNetwork(stationSeed);
		stationNetwork.BuildRosters(allRegions, year);
		payolaLedger = new PayolaLedger(stationNetwork, stationSeed ^ PayolaSeedSalt);
		stationNetwork.ActivePayolaLookup = payolaLedger.ActivePayola;   // candidacy reads player bribes here
		stationNetwork.ActiveAdvocacyLookup = advocacyService.ActiveAdvocacy;   // ...and Rolodex advocacy here
		stationNetwork.AdvocacyReservationLookup = advocacyService.PersonalPicksAt;   // ...and the DJ's own picks
		// Advocacy is keyed to the panel that was just torn down, so it clears with it. A load restores
		// the saved set afterwards (WorldStateService.Apply runs before PlayerDesk.RestoreState).
		advocacyService.Clear();
	}

	/// <summary>Full-world load: rebuild the reporter panel for the restored year. The panel roster is a pure
	/// function of the (independent) station seed + year, so it reproduces exactly; its week-to-week runtime
	/// (playlists, rapport, payola actions) resets rather than being snapshotted -- the record-level airplay
	/// state that actually feeds the chart is restored with the records. Rebuild after the clock is restored.</summary>
	public void RebuildRadioForLoad() => BuildRadioPanel(TimeManager.Instance?.CurrentDate.year ?? 1960);

	internal StationContinuationSaveData CaptureShadowRadio() => stationNetwork?.CaptureContinuation();
	internal void RestoreShadowRegionalMode(int savedChartWeek, int year) {
		UpdateBaseZeitgeist(year);
		RebuildRegionCaches();
		foreach (var region in allRegions) {
			region.InitializeRuntimeState(year);
			region.SetGenreMarketV2Live(savedChartWeek > 0);
		}
	}
	internal void RestoreShadowRadio(StationContinuationSaveData saved) {
		if (saved != null) stationNetwork.RestoreContinuation(saved, allRegions);
	}

	public void RehydrateRecords(WorldSaveData w) {
		marketIntentScratch.Clear();
		allRecords.Clear();
		foreach (RecordRuntimeData record in w.Records ?? new List<RecordRuntimeData>())
			if (record?.baseRecord != null) allRecords.Add(record);
		RebuildRecordIndex();

		RecordRuntimeData Resolve(string id) => id != null && recordById.TryGetValue(id, out RecordRuntimeData r) ? r : null;

		currentChart.Clear();
		foreach (string id in w.CurrentChartIds ?? new List<string>()) { RecordRuntimeData r = Resolve(id); if (r != null) currentChart.Add(r); }
		currentAlbumChart.Clear();
		foreach (string id in w.CurrentAlbumChartIds ?? new List<string>()) { RecordRuntimeData r = Resolve(id); if (r != null) currentAlbumChart.Add(r); }

		bubblingUnderPositions.Clear();
		foreach (var kv in w.BubblingUnderPositions ?? new Dictionary<string, int>()) { RecordRuntimeData r = Resolve(kv.Key); if (r != null) bubblingUnderPositions[r] = kv.Value; }
		albumBubblingUnderPositions.Clear();
		foreach (var kv in w.AlbumBubblingUnderPositions ?? new Dictionary<string, int>()) { RecordRuntimeData r = Resolve(kv.Key); if (r != null) albumBubblingUnderPositions[r] = kv.Value; }
		previousChartPoints.Clear();
		foreach (var kv in w.PreviousChartPoints ?? new Dictionary<string, float>()) { RecordRuntimeData r = Resolve(kv.Key); if (r != null) previousChartPoints[r] = kv.Value; }

		genreMomentum = (w.GenreMomentum ?? new Dictionary<int, float>()).ToDictionary(kv => (Genre)kv.Key, kv => kv.Value);
		compUseCountByRecordId.Clear();
		foreach (var kv in w.CompUseCountByRecordId ?? new Dictionary<string, int>()) compUseCountByRecordId[kv.Key] = kv.Value;
		retiredTrackArchive.Clear();
		foreach (var kv in w.RetiredTrackArchive ?? new Dictionary<string, AlbumTrack>()) retiredTrackArchive[kv.Key] = kv.Value;
		recentRetiredHits.Clear();
		if (TracksRetiredHitHeat)
			recentRetiredHits.AddRange(retiredTrackArchive.Values.Where(hit => !string.IsNullOrEmpty(hit.sourceArtistId) &&
				hit.lastChartedWeek is int week && w.ChartWeek - week >= 0 && w.ChartWeek - week < HitHeatHistoryWeeks));
		regionalDemandScaleById.Clear();
		foreach (var kv in w.RegionalDemandScaleById ?? new Dictionary<string, float>()) regionalDemandScaleById[kv.Key] = kv.Value;
		regionalSingleSellThrough.Clear();
		foreach (var kv in w.RegionalSingleSellThrough ?? new Dictionary<string, float>()) regionalSingleSellThrough[kv.Key] = kv.Value;

		recordIdCounter = w.RecordIdCounter;
		canonicalLiveIdentitiesApplied = w.CanonicalLiveIdentitiesApplied;
		artistHeatCacheWeek = -1;   // force the per-week artist-heat cache to recompute against the restored records
	}

	private static AlbumTrack CreateTrackSnapshot(RecordRuntimeData record) => new() {
		sourceRecordId = record.baseRecord.recordId,
		masterId = record.baseRecord.masterId,
		title = record.baseRecord.title,
		genre = record.baseRecord.primaryGenre,
		quality = record.GetQuality(),
		hookStrength = record.baseRecord.hookStrength,
		productionQuality = record.baseRecord.productionQuality,
		danceability = record.baseRecord.danceability,
		isReleasedSingle = true,
		releaseDate = record.baseRecord.releaseDate,
		peakPosition = record.peakPosition,
		// Publishing & Cover-Song layer (Phase 0): carry the song biography onto the snapshot.
		songId = record.baseRecord.songId,
		songSource = record.baseRecord.songSource,
		isCover = record.baseRecord.isCover,
		originalRecordId = record.baseRecord.originalRecordId,
		originalArtistId = record.baseRecord.originalArtistId,
		publisherId = record.baseRecord.publisherId,
		songwriterNames = record.baseRecord.songwriterNames,
		compositionQuality = record.baseRecord.compositionQuality,
		compositionHook = record.baseRecord.compositionHook,
		lyricQuality = record.baseRecord.lyricQuality,
		songFamiliarityAtRelease = record.baseRecord.songFamiliarityAtRelease,
		standardDurability = record.baseRecord.standardDurability,
		arrangementOriginality = record.baseRecord.arrangementOriginality
	};

	public bool TryResolveTrackSnapshot(string recordId, out AlbumTrack track, out bool resolvedFromRetiredArchive) {
		RetiredTrackResolutionAttempts++;
		RecordRuntimeData live = GetRecordRuntimeData(recordId);
		if (live != null && live.baseRecord.format == ReleaseFormat.Single) {
			track = CreateTrackSnapshot(live);
			resolvedFromRetiredArchive = false;
			return true;
		}
		if (retiredTrackArchive.TryGetValue(recordId, out AlbumTrack archived)) {
			RetiredTrackArchiveHits++;
			track = archived;
			resolvedFromRetiredArchive = true;
			return true;
		}
		RetiredTrackResolutionMisses++;
		track = null;
		resolvedFromRetiredArchive = false;
		return false;
	}

	/// <summary>
	/// Resolves a reusable-single snapshot without changing audit counters. Analytic
	/// release priors use this read-only seam so evaluating a strategy has no side effects.
	/// </summary>
	public bool TryGetTrackSnapshot(string recordId, out AlbumTrack track) {
		RecordRuntimeData live = GetRecordRuntimeData(recordId);
		if (live != null && live.baseRecord.format == ReleaseFormat.Single) {
			track = CreateTrackSnapshot(live);
			return true;
		}
		if (retiredTrackArchive.TryGetValue(recordId, out AlbumTrack archived)) {
			track = archived;
			return true;
		}
		track = null;
		return false;
	}

	public int GetCompUseCount(string recordId) =>
		!string.IsNullOrEmpty(recordId) && compUseCountByRecordId.TryGetValue(recordId, out int count) ? count : 0;

	public float GetCompFreshness(string recordId) =>
		Mathf.Pow(Mathf.Clamp(compStalenessFactor, 0f, 1f), GetCompUseCount(recordId));

	public void RegisterCompUse(string recordId) {
		if (string.IsNullOrEmpty(recordId)) return;
		compUseCountByRecordId[recordId] = GetCompUseCount(recordId) + 1;
	}

	private float GetTotalRadioPlay(RecordRuntimeData record) {
		float total = 0f;
		foreach (var data in record.regionalData.Values) {
			total += Mathf.Min(data.radioPlay, RetirementRegionRadioCap);
		}
		return total;
	}

	public int GetWeeksSinceLastCharted(RecordRuntimeData record) =>
		record.lastChartedAge >= 0 ? record.weeksSinceRelease - record.lastChartedAge : record.weeksSinceRelease;

	public int GetWeeksSinceSalesAboveRetirementFloor(RecordRuntimeData record) =>
		record.lastSalesAboveRetirementFloorAge >= 0
			? record.weeksSinceRelease - record.lastSalesAboveRetirementFloorAge
			: record.weeksSinceRelease;

	public float GetRetirementRadioPlay(RecordRuntimeData record) => GetTotalRadioPlay(record);

	// ========================================================================
	// PUBLIC API
	// ========================================================================

	public List<MarketRegion> GetAllRegions() => new List<MarketRegion>(allRegions);

	public List<RecordRuntimeData> GetCurrentChart() => new List<RecordRuntimeData>(currentChart);
	/// <summary>
	/// Offers this week's published album chart to the landmark rule. A record is recognised
	/// while it is climbing, not when it retires, so the offer has to happen here.
	/// <para>
	/// Bounded by the PUBLISHED chart size (tens of entries), never by the album population,
	/// and each record self-guards after it publishes -- so this is a handful of float
	/// compares a week and cannot become one of this project's accidental quadratics.
	/// </para>
	/// </summary>
	private void OfferAlbumChartToLandmarkRule(int year) {
		if (!ArtistEvolution.AlbumLegitimacyEnabled) return;
		foreach (RecordRuntimeData record in currentAlbumChart) {
			if (record.landmarkPublished || record.baseRecord == null) continue;
			SimulatedArtist artist = ArtistManager.Instance?.GetArtist(record.baseRecord.artistId);
			if (artist == null) continue;
			AlbumLegitimacyService.OnAlbumChartWeek(artist, record, year);
		}
	}

	public List<RecordRuntimeData> GetCurrentAlbumChart() => new List<RecordRuntimeData>(currentAlbumChart);

	public RecordRuntimeData GetRecordAtPosition(int position) {
		if (position > 0 && position <= currentChart.Count) {
			return currentChart[position - 1];
		}
		return null;
	}

	public List<RecordRuntimeData> GetPlayerRecords() {
		return allRecords.Where(r => r.baseRecord.isPlayerOwned).ToList();
	}

	public List<RecordRuntimeData> GetAllRecords() => new List<RecordRuntimeData>(allRecords);

	/// <summary>--lp-launch-standing: units on this act's live records whose chart run has not yet been credited to the act
	/// (SimulatedArtist.CompleteChartRun adds a record's units only when it leaves the chart).</summary>
	internal long UncreditedLiveUnits(string artistId) {
		if (string.IsNullOrEmpty(artistId)) return 0L;
		long units = 0L;
		foreach (RecordRuntimeData r in GetRecordsForArtist(artistId))
			if (!r.artistChartRunCompleted) units += Math.Max(0, r.totalUnitsSold);
		return units;
	}

	public int GetCurrentChartWeek() => currentChartWeek;

	public Zeitgeist GetCurrentZeitgeist() => baseZeitgeist;

	// ── Rolodex accessors (player-facing; read-only views into the station network) ──────────────
	public System.Collections.Generic.IReadOnlyList<RadioStation> ReporterStationsInRegion(string regionId) =>
		stationNetwork?.ReportersInRegion(regionId) ?? (System.Collections.Generic.IReadOnlyList<RadioStation>)System.Array.Empty<RadioStation>();
	public Deejay GetDeejay(string djId) => stationNetwork?.GetDeejay(djId);
	public RadioStation GetRadioStation(string stationId) => stationNetwork?.GetStation(stationId);
	// The reporter panel's real, undiluted per-region airplay for a record (0..1) -- reach-weighted
	// spin commitment over the region's reporters, the one signal that reads what a station is
	// ACTUALLY spinning (Rolodex rapport/advocacy/payola). A pure read: it writes nothing and does
	// not touch radioPlay/tail/REPORTER_PANEL_WEIGHT, so it changes nothing the AI economy consumes.
	// Player-side sellers read it directly rather than through the 13%-diluted regionalData.awareness.
	public float ReporterAirplay(string recordId, string regionId) =>
		stationNetwork?.ReporterRadioPlay(recordId, regionId) ?? 0f;
	public float ListenerAirplay(string recordId, string regionId) =>
		stationNetwork?.ListenerRadioPlay(recordId, regionId) ?? 0f;

	// ── Rolodex station advocacy (player-only; see StationAdvocacyService) ───────────────────────
	private readonly StationAdvocacyService advocacyService = new();
	public StationAdvocacyService Advocacy => advocacyService;

	/// <summary>Live advocacy boost on one (record, station), for UI readouts. The same number the
	/// candidacy meeting multiplies in.</summary>
	public float AdvocacyOn(string recordId, string stationId) => advocacyService.ActiveAdvocacy(recordId, stationId);

	/// <summary>Every reporter station. Used by the player-state save/restore pass.</summary>
	public System.Collections.Generic.IEnumerable<RadioStation> AllReporterStations =>
		stationNetwork?.AllStations() ?? System.Linq.Enumerable.Empty<RadioStation>();

	/// <summary>A high-autonomy DJ putting a player record on the air himself (Rolodex pitch outcome).</summary>
	public bool PlayerSpinNow(string stationId, string recordId) =>
		stationNetwork?.PlayerSpinNow(stationId, recordId, currentChartWeek) ?? false;

	/// <summary>Live rotation tier for one (station, record). What the Rolodex card reports back.</summary>
	public SpinTier SpinTierOf(string stationId, string recordId) =>
		stationNetwork?.SpinTierOf(stationId, recordId) ?? SpinTier.None;

	/// <summary>Would this station's format admit this genre, and how strongly? The same FormatMatch the
	/// weekly playlist meeting scores with, exposed so a Rolodex call can state the real reason a record
	/// will never be played here instead of inventing one.</summary>
	public float FormatAdmittanceFor(Genre genre, RadioStation station, int year) {
		if (station == null) return 0f;
		MarketRegion region = GetRegionById(station.regionId);
		return stationNetwork?.FormatAdmittance(genre, station, year, region?.currentIntegration ?? 0.5f) ?? 0f;
	}

	internal float CoverSingleDiscount(Record record, AILabel label, int year) =>
		stationNetwork?.CoverSingleDiscount(record, label, allRegions, year) ?? 0f;

	/// <summary>Place a Cash payola arrangement (Rolodex Phase 4, FIXER verb). Player-facing: AI labels
	/// never call this, so payolaLedger.actions stays empty and Tick() takes the inert fast path on
	/// every headless-only run.</summary>
	public PayolaAction PlacePayolaCash(string recordId, string labelId, string stationId, float budget) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		var desk = PlayerDesk.Instance;
		bool player = labelId != null && desk?.Label?.labelId == labelId;
		var action = payolaLedger?.PlaceCash(recordId, labelId, stationId, budget, currentChartWeek, year, month,
			player ? desk.PayolaConvictionLeverage : 1f, player ? desk.PayolaConvictionExposure : 1f);
		if (action != null) {
			var runtime = GetRecordRuntimeData(recordId);
			desk?.MarkConvictionPayola(runtime);
			if (player) desk.TrackConvictionCashPush(action, runtime, stationNetwork.GetStation(stationId)?.callsign ?? stationId);
		}
		return action;
	}

	/// <summary>Distribution-expansion directive §7's project promo: a short, project-scoped IndiePromoter
	/// arrangement across a handful of stations. Registers an ephemeral promoter (nothing else ever does --
	/// PayolaLedger's IndiePromoter path was otherwise dormant) and places it through the same ledger the
	/// Rolodex payola calls use, so the existing scandal/detection risk model applies untouched.</summary>
	public System.Collections.Generic.List<PayolaAction> PlaceProjectPromo(string recordId, string labelId,
			string[] stationIds, float effectiveness, float discretion, float mobConnection,
			int week, int year, int month, int durationWeeks, float fee = 0f) {
		if (payolaLedger == null || stationIds == null || stationIds.Length == 0) return null;
		string promoterId = $"projectpromo-{labelId}-{recordId}-{week}";
		payolaLedger.RegisterPromoter(new IndiePromoter {
			promoterId = promoterId, name = "Project Promo", stationIds = stationIds,
			effectiveness = effectiveness, discretion = discretion, mobConnection = mobConnection
		});
		var actions = payolaLedger.PlaceIndiePromoter(recordId, labelId, promoterId, week, year, month, durationWeeks, fee);
		if (actions.Count > 0) PlayerDesk.Instance?.MarkConvictionPayola(GetRecordRuntimeData(recordId));
		return actions;
	}
	/// <summary>A standing promoter the player has a relationship with (Jack Germain's network, inner-life §3.5 H5): the same
	/// ledger path as <see cref="PlaceProjectPromo"/>, but the promoter keeps one id and his own name, and his traits are the
	/// caller's. Re-registering an id replaces the traits, so a promoter who has grown careless is careless from the next push on.</summary>
	public System.Collections.Generic.List<PayolaAction> PlacePromoterNetwork(string promoterId, string name, string recordId, string labelId,
			string[] stationIds, float effectiveness, float discretion, float mobConnection, int durationWeeks, float fee = 0f) {
		if (payolaLedger == null || stationIds == null || stationIds.Length == 0) return null;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		payolaLedger.RegisterPromoter(new IndiePromoter {
			promoterId = promoterId, name = name, stationIds = stationIds,
			effectiveness = effectiveness, discretion = discretion, mobConnection = mobConnection
		});
		var actions = payolaLedger.PlaceIndiePromoter(recordId, labelId, promoterId, currentChartWeek, year, month, durationWeeks, fee);
		if (actions.Count > 0) PlayerDesk.Instance?.MarkConvictionPayola(GetRecordRuntimeData(recordId));
		return actions;
	}

	/// <summary>The payola ledger's live state for the player's save (null when nothing was ever placed).</summary>
	internal PayolaLedgerSaveData CapturePayola() => payolaLedger?.Capture();
	internal bool HasRecordedPayola(string recordId) => payolaLedger?.Actions.Any(action => action.recordId == recordId) == true;
	/// <summary>Restore it onto the rebuilt panel. Runs after <see cref="RebuildRadioForLoad"/>, like advocacy.</summary>
	internal void RestorePayola(PayolaLedgerSaveData saved) => payolaLedger?.Restore(saved);
	/// <summary>The paper trail of payola pointing at a label (0 for every AI label: only the player places any).</summary>
	public float PayolaExposure(string labelId) => payolaLedger?.Exposure(labelId) ?? 0f;
	/// <summary>Add to a label's payola trail from something that is not an arrangement (a payola jock's name, his fees).</summary>
	public void AddPayolaExposure(string labelId, float amount) => payolaLedger?.AddExposure(labelId, amount);
	/// <summary>Reduces a label's payola paper trail (e.g., tidying ledger entries during the 1960 hearings).</summary>
	public void ReducePayolaExposure(string labelId, float amount) => payolaLedger?.ReduceExposure(labelId, amount);
	public float PayolaStationHeat(string stationId) => payolaLedger?.StationHeat(stationId) ?? 0f;
	/// <summary>Live payola arrangements (checks and readouts).</summary>
	public System.Collections.Generic.IReadOnlyCollection<PayolaAction> PayolaActions =>
		payolaLedger?.Actions ?? (System.Collections.Generic.IReadOnlyCollection<PayolaAction>)System.Array.Empty<PayolaAction>();

	/// <summary>Scandals adjudicated on THIS week's payolaLedger.Tick (already run earlier in SimulateWeek).
	/// Cleared and rebuilt every tick, so a consumer must read it the same week it fires -- PlayerDesk
	/// does this from OnWeekEnded, which the autoload order (ChartManager before PlayerDesk) guarantees
	/// runs after SimulateWeek for the week that just ended.</summary>
	public System.Collections.Generic.IReadOnlyList<ScandalEvent> PendingPayolaScandals =>
		payolaLedger?.pendingScandals ?? (System.Collections.Generic.IReadOnlyList<ScandalEvent>)System.Array.Empty<ScandalEvent>();

	/// <summary>
	/// External hook for events that put a record on the air in one market. It honours the station
	/// drop latch: once a market's stations have cut a record, nothing puts it back into current
	/// rotation, because a re-add is the one thing that would make the returns defect worse. The
	/// awareness half still lands -- the event happened, people heard about it.
	/// </summary>
	public void AddRadioPlay(string recordId, string regionId, float amount) {
		var record = GetRecordRuntimeData(recordId);
		if (record != null && record.regionalData.ContainsKey(regionId)) {
			if (!record.regionalData[regionId].stationsDropped) record.regionalData[regionId].radioPlay += amount;
			record.regionalData[regionId].awareness += amount * 0.1f;
			record.regionalData[regionId].awareness = Mathf.Clamp(record.regionalData[regionId].awareness, 0f, 1f);
		}
	}

	public void AddAwareness(string recordId, string regionId, float amount) {
		var record = GetRecordRuntimeData(recordId);
		if (record != null && record.regionalData.TryGetValue(regionId, out var data)) {
			data.awareness = Mathf.Clamp(data.awareness + amount, 0f, 1f);
		}
	}

	public void SetSentiment(string recordId, string regionId, float value) {
		var record = GetRecordRuntimeData(recordId);
		if (record != null && record.regionalData.TryGetValue(regionId, out var data)) {
			data.sentiment = Mathf.Clamp(value, -1f, 1f);
		}
	}

	public void ModifySentiment(string recordId, string regionId, float delta) {
		var record = GetRecordRuntimeData(recordId);
		if (record != null && record.regionalData.TryGetValue(regionId, out var data)) {
			data.sentiment = Mathf.Clamp(data.sentiment + delta, -1f, 1f);
		}
	}

	public void ShipRecords(string recordId, string regionId, int units) {
		var record = GetRecordRuntimeData(recordId);
		if (record != null && record.regionalData.TryGetValue(regionId, out var data)) {
			if (PhysicalPressingInventory.Applies(record)) {
				PhysicalPressingInventory.BeginWeek(record, GetLabelById(record.baseRecord.labelId), currentChartWeek);
				units = PhysicalPressingInventory.Ship(record, units, currentChartWeek);
			}
			data.unitsInStores += units;
		}
	}

	public RegionalRecordData GetRegionalData(string recordId, string regionId) {
		var record = GetRecordRuntimeData(recordId);
		if (record != null && record.regionalData.TryGetValue(regionId, out var data)) {
			return data;
		}
		return null;
	}

	/// <summary>
	/// Returns records currently charting by a specific artist
	/// </summary>
	public List<RecordRuntimeData> GetArtistChartingRecords(string artistId) {
		return GetRecordsForArtist(artistId)
			.Where(r => r.currentPosition > 0)
			.OrderBy(r => r.currentPosition)
			.ToList();
	}

	/// <summary>
	/// Returns total sales for an artist across all their records
	/// </summary>
	public int GetArtistTotalSales(string artistId) {
		return GetRecordsForArtist(artistId)
			.Sum(r => r.totalUnitsSold);
	}

	/// <summary>
	/// Returns records by label
	/// </summary>
	public List<RecordRuntimeData> GetLabelRecords(string labelId) {
		return allRecords
			.Where(r => r.baseRecord.labelId == labelId)
			.ToList();
	}

	/// <summary>
	/// Returns charting records by label
	/// </summary>
	public List<RecordRuntimeData> GetLabelChartingRecords(string labelId) {
		return allRecords
			.Where(r => r.baseRecord.labelId == labelId && r.currentPosition > 0)
			.OrderBy(r => r.currentPosition)
			.ToList();
	}

	/// <summary>
	/// Returns top N records by total sales
	/// </summary>
	public List<RecordRuntimeData> GetTopSellingRecords(int count) {
		return allRecords
			.OrderByDescending(r => r.totalUnitsSold)
			.Take(count)
			.ToList();
	}

	/// <summary>
	/// Returns records that have hit #1
	/// </summary>
	public List<RecordRuntimeData> GetNumberOneHits() {
		return allRecords
			.Where(r => r.peakPosition == 1)
			.OrderByDescending(r => r.totalUnitsSold)
			.ToList();
	}

	/// <summary>
	/// Returns records in a specific genre currently on the chart
	/// </summary>
	public List<RecordRuntimeData> GetChartingByGenre(Genre genre) {
		return currentChart
			.Where(r => r.baseRecord.primaryGenre == genre || r.baseRecord.secondaryGenre == genre)
			.ToList();
	}

	// ========================================================================
	// DEBUG
	// ========================================================================

	public void DebugPrintTopTen() {
		GD.Print($"=== BILLBOARD HOT 100 - Week {currentChartWeek} ===");
		for (int i = 0; i < Mathf.Min(10, currentChart.Count); i++) {
			var record = currentChart[i];

			string movement;
			if (record.lastWeekPosition == 0) {
				movement = "NEW";
			} else if (record.isBullet) {
				movement = $"▲{record.lastWeekPosition - record.currentPosition}";
			} else if (record.isAnchor) {
				movement = $"▼{record.currentPosition - record.lastWeekPosition}";
			} else if (record.lastWeekPosition > record.currentPosition) {
				movement = $"+{record.lastWeekPosition - record.currentPosition}";
			} else if (record.lastWeekPosition < record.currentPosition) {
				movement = $"-{record.currentPosition - record.lastWeekPosition}";
			} else {
				movement = "=";
			}

			GD.Print($"#{record.currentPosition} [{movement}] \"{record.baseRecord.title}\" - {record.baseRecord.artistName} ({record.baseRecord.primaryGenre}) | {record.unitsThisWeek:N0} units | Wks: {record.weeksOnChart}");
		}
	}

	public void DebugPrintTopForty() {
		GD.Print($"=== BILLBOARD HOT 100 TOP 40 - Week {currentChartWeek} ===");
		for (int i = 0; i < Mathf.Min(40, currentChart.Count); i++) {
			var record = currentChart[i];

			string movement;
			if (record.lastWeekPosition == 0) {
				movement = "NEW";
			} else if (record.lastWeekPosition > record.currentPosition) {
				movement = $"+{record.lastWeekPosition - record.currentPosition}";
			} else if (record.lastWeekPosition < record.currentPosition) {
				movement = $"-{record.currentPosition - record.lastWeekPosition}";
			} else {
				movement = "=";
			}

			string label = GetLabelName(record.baseRecord.labelId);
			GD.Print($"#{record.currentPosition} [{movement}] \"{record.baseRecord.title}\" - {record.baseRecord.artistName} | {label} | {record.unitsThisWeek:N0} units | Peak: {record.peakPosition}");
		}
	}

	public void DebugPrintGenreMomentum() {
		GD.Print("=== GENRE MOMENTUM ===");
		var sorted = genreMomentum
			.OrderByDescending(kvp => kvp.Value)
			.ToList();

		foreach (var (genre, momentum) in sorted) {
			float baseAccept = baseZeitgeist?.genreAcceptance.GetValueOrDefault(genre, 0.5f) ?? 0.5f;
			float effective = GetEffectiveGenreAcceptance(genre);
			GD.Print($"{genre}: Base={baseAccept:F2} Momentum={momentum:F3} Effective={effective:F2}");
		}
	}

	public void DebugPrintLabelStats() {
		GD.Print("=== LABEL STATISTICS ===");

		var labelStats = allRecords
			.GroupBy(r => r.baseRecord.labelId)
			.Select(g => new {
				LabelId = g.Key,
				TotalRecords = g.Count(),
				ChartingRecords = g.Count(r => r.currentPosition > 0),
				TotalSales = g.Sum(r => r.totalUnitsSold),
				NumberOnes = g.Count(r => r.peakPosition == 1),
				TopTens = g.Count(r => r.peakPosition <= 10 && r.peakPosition > 0)
			})
			.OrderByDescending(s => s.TotalSales)
			.Take(15);

		foreach (var stats in labelStats) {
			string labelName = GetLabelName(stats.LabelId);
			GD.Print($"{labelName}: {stats.ChartingRecords}/{stats.TotalRecords} charting | {stats.TotalSales:N0} total sales | #1s: {stats.NumberOnes} | Top 10s: {stats.TopTens}");
		}
	}

	public void DebugPrintRegionStats() {
		GD.Print("=== REGIONAL STATISTICS ===");

		foreach (var region in allRegions) {
			float avgAwareness = 0f;
			float avgRadioPlay = 0f;
			int totalStoreUnits = 0;
			int recordCount = 0;

			foreach (var record in allRecords) {
				if (record.regionalData.TryGetValue(region.regionId, out var data)) {
					avgAwareness += data.awareness;
					avgRadioPlay += data.radioPlay;
					totalStoreUnits += data.unitsInStores;
					recordCount++;
				}
			}

			if (recordCount > 0) {
				avgAwareness /= recordCount;
				avgRadioPlay /= recordCount;
			}

			float radioDifficulty = ChartSimulator.GetRadioDifficulty(region);
			GD.Print($"{region.regionName}: Pop={region.population:F1}M | Stores={region.distribution.recordStoreCount}+{region.distribution.departmentStoreCount} | Stations={region.media.totalRadioStations} (diff={radioDifficulty:F2}) | AvgAware={avgAwareness:F2} | AvgRadio={avgRadioPlay:F2}");
		}
	}

	public void DebugPrintSimulationHealth() {
		GD.Print("=== SIMULATION HEALTH CHECK ===");

		int activeRecords = allRecords.Count;
		int chartingRecords = currentChart.Count;
		int highMomentum = allRecords.Count(r => r.momentum > 0.1f);
		int negativeMomentum = allRecords.Count(r => r.momentum < -0.1f);
		int highAwareness = allRecords.Count(r => r.awareness > 0.5f);
		int noSales = allRecords.Count(r => r.unitsThisWeek == 0 && r.currentPosition > 0);

		float avgSales = currentChart.Count > 0 ? (float)currentChart.Average(r => r.unitsThisWeek) : 0f;
		float maxSales = currentChart.Count > 0 ? currentChart.Max(r => r.unitsThisWeek) : 0f;
		float avgMomentum = allRecords.Count > 0 ? (float)allRecords.Average(r => r.momentum) : 0f;

		GD.Print($"Total Records: {activeRecords}");
		GD.Print($"On Chart: {chartingRecords}");
		GD.Print($"High Momentum (>0.1): {highMomentum}");
		GD.Print($"Negative Momentum (<-0.1): {negativeMomentum}");
		GD.Print($"High Awareness (>0.5): {highAwareness}");
		GD.Print($"Zero Sales on Chart: {noSales}");
		GD.Print($"Avg Weekly Sales (chart): {avgSales:N0}");
		GD.Print($"Max Weekly Sales: {maxSales:N0}");
		GD.Print($"Avg Momentum: {avgMomentum:F3}");

		if (noSales > 10) GD.PushWarning("WARNING: Many charting records with zero sales!");
		if (avgSales < 1000) GD.PushWarning("WARNING: Average sales seem too low!");
		if (avgSales > 100000) GD.PushWarning("WARNING: Average sales seem too high!");
		if (highMomentum < 5) GD.PushWarning("WARNING: Very few records with positive momentum!");
	}

	public void DebugForceCalculate() {
		CalculateChart();
		UpdateGenreMomentum();
	}
}
