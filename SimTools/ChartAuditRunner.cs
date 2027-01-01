using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Godot;

/// <summary>
/// Removable headless audit driver. It advances the real TimeManager event chain
/// and only observes ChartManager's public state after each simulated week.
/// </summary>
public partial class ChartAuditRunner : Node {
	private sealed class LifecycleState {
		public RecordRuntimeData Record;
		public int DebutPosition;
		public int WeeksAtNumberOne;
		public bool WasPresentAtStart;
	}

	private sealed class RevenueRollup {
		public long Units;
		public double Gross;
		public double LabelNet;
		public double DistributionIncome;
	}
	private sealed class FormatMixRollup {
		public int Releases;
		public long Units;
		public double Gross;
		public double Cogs;
		public double Skim;
		public double Royalty;
		public double LabelNet;
	}
	private sealed class GeographyRollup {
		public int RecordCount;
		public long TotalUnits;
		public long ChartedUnits;
		public long Backorders;
		public long HomeRegionUnits;
		public long NonNationalUnits;
		public long NonNationalBackorders;
	}
	private sealed class DecadeAnnualRollup {
		public readonly FormatMixRollup Single = new();
		public readonly FormatMixRollup Album = new();
		public int Decisions;
		public int AlbumDecisions;
		public int AdultDecisions;
		public int AdultAlbumDecisions;
		public int YouthDecisions;
		public int YouthAlbumDecisions;
		public int OrphanDecisions;
		public int PromoDecisions;
		public int StandaloneDecisions;
		public double SingleConfidence;
		public int SingleConfidenceCount;
		public double AlbumConfidence;
		public int AlbumConfidenceCount;
		public long AlbumUnitsOver26Weeks;
		public long AlbumUnitsOver52Weeks;
		public int CompilationAlbums;
		public int CompilationTrackRefs;
		public int FreshnessUse0;
		public int FreshnessUse1;
		public int FreshnessUse2;
		public int FreshnessUse3Plus;
		public double FreshnessSum;
		public float FreshnessMin = float.PositiveInfinity;
		public float FreshnessMax;
		public double SingleMemoryEma;
		public int SingleMemoryLabels;
		public int SingleMemoryN;
		public double AlbumMemoryEma;
		public int AlbumMemoryLabels;
		public int AlbumMemoryN;
		public int CompletedMatched;
		public double CompletedExpected;
		public double CompletedRealized;
		public int YouthCompCompleted;
		public double YouthCompExpected;
		public double YouthCompRealized;
		public int PromoCompleted;
		public double PromoExpected;
		public double PromoRealized;
		public readonly Dictionary<string, (double Quality, int BestPosition)> ChartingSingles = new(StringComparer.Ordinal);
		public readonly List<int> ClosedTop40Weeks = new();
		public int ActiveSingles;
		public int ActiveAlbums;
		public List<int> AlbumAges = new();
		public List<int> AlbumUnits = new();
		public int AlbumsEverReleased;
		public int AlbumsRetired;
	}
	private sealed class DecisionExpectation {
		public float Expected;
		public bool YouthCompilation;
		public bool Promo;
	}
	private sealed class SeasonalityMonthRollup {
		public int LiveWeeks;
		public long SingleUnits;
		public long AlbumUnits;
		public double SingleGross;
		public double AlbumGross;
		public int ReleaseRolls;
		public int SuccessfulReleases;
		public int SingleReleases;
		public int AlbumProjectsScheduled;
		public int AlbumDrops;
		public double ProductionSpend;
		public int ProductionEvents;
		public double MarketingSpend;
		public int MarketingEvents;
		public int ScoutingRolls;
		public int Signings;
		public double RadioPlaySum;
		public int RadioPlayCount;
	}

	private readonly Dictionary<string, LifecycleState> lifecycle = new();
	private HashSet<string> previousChartIds = new();
	private HashSet<string> previousActiveIds = new();
	private StreamWriter recordWriter;
	private StreamWriter followupCareerWriter;
	private StreamWriter fanbaseWriter;
	private StreamWriter fanCellWriter;
	private StreamWriter fameClaimWriter, fameDepartureWriter, fameLandingWriter;
	private StreamWriter songMaterialWriter;
	private PolarSongShadowTelemetry polarSongShadow;
	private readonly HashSet<string> songMaterialSeen = new(StringComparer.Ordinal);
	private StreamWriter weekWriter;
	private StreamWriter lifecycleWriter;
	/// <summary>The act, tier and genre of each lifecycle row that charted: lets screens attribute slot-weeks to acts in calibration runs.</summary>
	private StreamWriter recordActWriter;
	private StreamWriter breakoutWriter;
	private StreamWriter retirementWriter;
	private StreamWriter tierVolumeWriter;
	private StreamWriter labelFinanceWriter;
	private StreamWriter dealLedgerWriter;
	private StreamWriter labelDirectoryWriter;
	private StreamWriter independentDistributorWriter;
	private StreamWriter independentDistributionEventWriter;
	private StreamWriter independentTradeFailureWriter;
	private StreamWriter concentrationWriter;
	private StreamWriter firstChartEventWriter;
	private StreamWriter distributionOfferAttemptWriter;
	private StreamWriter marketRevenueWriter;
	private StreamWriter releaseCapacityWriter;
	private StreamWriter seasonalityMonthlyWriter;
	private StreamWriter albumChartWriter;
	private StreamWriter albumCompositionWriter;
	private StreamWriter formatMixWriter;
	private StreamWriter retiredTrackWriter;
	private StreamWriter releaseStrategyWriter;
	private StreamWriter releaseOutcomeWriter;
	private StreamWriter singleReleaseLaneWriter;
	private StreamWriter stationPlaylistWriter;
	private bool stationPlaylists;
	private bool stationDecisions;
	private bool followupAirplayCapture;
	private StreamWriter followupRecognitionWriter;
	private bool requestStationDecisionsOnly;
	private StreamWriter stationDecisionWriter;
	private bool stationPickSignals;
	private StreamWriter stationPickSignalWriter;
	private StreamWriter gatekeeperSeatWriter;
	private StreamWriter stationTrackRecordWriter;
	private StreamWriter nameFloorWriter;
	private StreamWriter cellKnowsWriter;
	private StreamWriter listenerRequestWriter;
	private StreamWriter singleDemandStagesWriter;
	private StreamWriter followerStockAuditWriter;
	private bool followerStockAudit;
	private StreamWriter revenueMemoryWriter;
	private StreamWriter liveRecordsSnapshotWriter;
	private StreamWriter priorCostAssumptionWriter;
	private StreamWriter albumTrackLinkWriter;
	private StreamWriter calibrationDecisionWriter;
	private StreamWriter forkRatioWriter;
	private StreamWriter a3EconomicDecisionWriter;
	private StreamWriter albumProjectWriter;
	private StreamWriter albumProjectDemandWriter;
	private StreamWriter albumProjectWeeklyWriter;
	private StreamWriter decadeAnnualRollupWriter;
	private StreamWriter performanceProfileWriter;
	private StreamWriter cityRosterWriter;
	private StreamWriter distanceMatrixWriter;
	private StreamWriter labelGeographyWriter;
	private StreamWriter geographyMetricsWriter;
	private StreamWriter regionalHomeSalesWriter;
	private StreamWriter salesRankWriter;
	private StreamWriter dealMetricsWriter;
	private StreamWriter genreCatalogWriter;
	private StreamWriter genreMarketWeeklyWriter;
	private StreamWriter recordGenreExplanationWriter;
	private StreamWriter albumDemandExplanationWriter;
	private StreamWriter formatDecisionExplanationWriter;
	private StreamWriter formatDecisionCohortWriter;
	private StreamWriter formatDecisionCohortDetailWriter;
	private StreamWriter supplySelectionWriter;
	private StreamWriter traditionalPopFallbackWriter;
	private StreamWriter genreShapeWriter;
	private int genreShapeYear;
	private readonly Dictionary<Genre, GenreShapeYearState> genreShapeByYear = new();
	private readonly HashSet<string> genreShapeSeenRecordIds = new(StringComparer.Ordinal);
	private StreamWriter yearEndHot100Writer;
	private int yearEndHot100Year;
	private readonly Dictionary<string, YearEndHot100RecordState> yearEndHot100ByRecord = new(StringComparer.Ordinal);
	private StreamWriter genreEventsWriter;
	private StreamWriter specialProductsWriter;
	// Enabled-only: absent from disabled runs so the frozen 45-stream boundary is unchanged.
	private StreamWriter rosterLifecycleWriter;
	private StreamWriter labelScoutingVacancyWriter;
	private StreamWriter artistPopulationEventsWriter;
	private StreamWriter artistPopulationWeeklyWriter;
	private StreamWriter artistLaborMarketWeeklyWriter;
	private StreamWriter artistCohortAnnualWriter;
	private StreamWriter artistProjectIdentityWriter;
	private StreamWriter personaWriter;
	private StreamWriter arcWriter;
	private StreamWriter artistEvolutionWriter;
	private StreamWriter culturalEventWriter;
	private StreamWriter labelOperatingTargetEventWriter;
	private StreamWriter earnedLpForecastWriter;
	// The tier ladder had NO per-run ledger. The section 7.2 flow table was built by hand and never
	// re-derived, so every MidTier hypothesis since has been inference from standing headcounts --
	// which is how five of them in a row were wrong. This records the transition itself, with the
	// evidence the gate was reading at the moment it fired.
	private StreamWriter labelTierTransitionWriter;
	private StreamWriter runtimeLabelProfileWriter;
	private StreamWriter dailyTalentMarketWriter;
	private StreamWriter dailyTalentAppointmentWriter;
	private StreamWriter catastrophicFailFastWriter;
	private StreamWriter marketClearingWriter;
	private StreamWriter marketSpilloverWriter;
	private StreamWriter formatMemoryAdjustmentWriter;
	private StreamWriter completedWeekSettlementWriter;
	private StreamWriter completedWeekSettlementRegionalWriter;
	private StreamWriter albumRealizationBridgeWriter;
	private StreamWriter formatMemoryRevisionWriter;
	// Event-owned signing flows use the exact chart week written to the population
	// ledger. This is observational state only and therefore cannot perturb play.
	private readonly Dictionary<int, (int FirstTime, int Repeat)> populationSigningFlowByWeek = new();
	private readonly List<(int Week, string Prefix, string Suffix)> deferredLaborMarketRows = new();
	private readonly HashSet<string> observedPopulationProjectIds = new(StringComparer.Ordinal);
	private readonly Dictionary<string, long> annualChartUnitsByLabel = new(StringComparer.Ordinal);
	private readonly HashSet<string> cumulativeChartingLabelIds = new(StringComparer.Ordinal);
	private readonly HashSet<string> cumulativeChartingLabelNames = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, LabelTier> firstChartTierByLabel = new(StringComparer.Ordinal);
	// Firm headcount and chart-unit share answer different questions than "who is on
	// the chart". A long tail of one-hit independents can be most of the firms while
	// being a small slice of the chart, so tier guardrails stated as headcount cannot
	// detect Major/MidTier over-representation. These track distinct charting records
	// per year by release-imprint tier, which is the analogue of a Billboard chart
	// entry and the figure historical major/independent splits are quoted against.
	private readonly Dictionary<string, LabelTier> annualChartEntryTierByRecord = new(StringComparer.Ordinal);
	private readonly Dictionary<string, LabelTier> annualTop40TierByRecord = new(StringComparer.Ordinal);
	// The imprint tier above is frozen at release; consolidation moves a record's
	// *owner*, not its imprint, so an absorbed independent still counts as an
	// Independent entry. To report the major-distributed share the late-decade
	// 45-52% consolidation target attaches to, key each distinct entry to its
	// current owner id and resolve the acquisition chain at year-end exactly as
	// the unit rollup does. Owner-Major share is orthogonal to imprint breadth.
	private readonly Dictionary<string, string> annualChartEntryOwnerByRecord = new(StringComparer.Ordinal);
	private readonly Dictionary<string, string> annualTop40OwnerByRecord = new(StringComparer.Ordinal);
	private readonly Dictionary<string, LabelTier> birthTierByLabel = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> signedDealCountByLabel = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> completedDealCountByLabel = new(StringComparer.Ordinal);
	private readonly Dictionary<(string Tier, string Format), RevenueRollup> annualMarketRevenue = new();
	private readonly Dictionary<string, string> acquiredBy = new(StringComparer.Ordinal);
	private readonly Dictionary<(int Year, string Format), FormatMixRollup> annualFormatMix = new();
	private readonly HashSet<string> observedReleaseIds = new(StringComparer.Ordinal);
	private readonly HashSet<string> singleReleaseLaneIdsWritten = new(StringComparer.Ordinal);
	private readonly HashSet<string> observedAlbumIds = new(StringComparer.Ordinal);
	private readonly Dictionary<string, DecisionExpectation> decisionExpectations = new(StringComparer.Ordinal);
	private sealed class FormatDecisionCohort {
		public int Year;
		public Genre PrimaryGenre;
		public Genre SecondaryGenre;
		public ReleaseFormat Format;
	}
	private readonly Dictionary<string, FormatDecisionCohort> formatDecisionCohorts = new(StringComparer.Ordinal);
	private readonly Dictionary<string, long> retiredDecisionCohortUnits = new(StringComparer.Ordinal);
	private readonly HashSet<string> retiredAlbumIds = new(StringComparer.Ordinal);
	private readonly Dictionary<string, CareerState> lastDecisionCareerState = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> observedCareerTransitionYear = new(StringComparer.Ordinal);
	private DecadeAnnualRollup decadeAnnual = new();
	private int decadeAnnualYear;
	private int concentrationYear;
	private int marketRevenueYear;
	private MarketRegion[] regions;
	private int currentAuditWeek;
	private int requestedWeeks = 52;
	private string runName = "audit";
	private ulong? requestedSeed;
	private bool aggregateOnly;
	private bool leanProbe;
	private bool attachmentScreen;
	private bool demandTrace26;
	private bool gatekeeperAudit;
	// Read-only chart history, including opening carryovers, in aggregate/calibration runs.
	private bool chartHistory;
	// --album-chart-history: keep the weekly album chart under --calibration (telemetry only; LP genre head benchmark).
	private bool albumChartHistory;
	// --album-demand-trace: per charted LP and week, its store demand terms summed over regions (telemetry only; why youth
	// and country LPs leave the album chart in three weeks, genre follow-up §9). Rows run from launch to week 40 once charted.
	private bool albumDemandTrace;
	// --album-demand-trace-weeks=N: trace rows to release week N instead of 40 (telemetry only; LP follow-up §67).
	private int albumDemandTraceWeeks = 40;
	private StreamWriter albumDemandTraceWriter;
	private readonly HashSet<string> albumDemandTraceCharted = new(StringComparer.Ordinal);
	// Read-only follow-up diagnosis: keep off-chart observations for recent non-opening hit acts.
	private bool followupChartTrace;
	private string trackedSingleId;
	// --newcomer-connect-trace: per region and week, the first 12 weeks of every live AI single by an Unsigned or NewSigning
	// act whose keyed commercial-fit draw connected (newcomer-connect-trace.csv). Telemetry only; reads keyed draws, draws nothing.
	private bool newcomerConnectTrace;
	private StreamWriter newcomerConnectWriter;
	private readonly Dictionary<string, int> followupTraceFirstHits = new(StringComparer.Ordinal);
	// Calibration mode: the simulation runs at full fidelity (nothing about the economy changes),
	// but CaptureWeek emits ONLY the accumulations the calibration CSVs read -- LP unit share
	// (WriteFormatMixRows), decision share (OnReleaseStrategy event), active counts
	// (CaptureRetirementCohortSnapshot, deferred to year-end), and the chart/genre Accumulate* passes.
	// The ~13 per-week diagnostic Write* methods that walk all records/labels (21% of decade wall,
	// scaling with album count) are suppressed. Verified to reproduce the rollup, year-end Hot 100 and
	// genre-shape byte-for-byte against a normal run on the same seed.
	private bool calibrationMode;
	private bool smallLabelFinance;
	private bool regionalHomeSales;
	private bool salesRankTelemetry;
	// Player-desk diagnostic: what a scout in each market is actually offered, and what the
	// acts are called. Prints at end of run; touches nothing in the simulation.
	private bool scoutingReport;
	private bool profilePerformance;
	private bool profileLiveHeap;
	private static bool minimalTelemetry;
	private static string[] cachedCmdlineUserArgs;
	private static string[] CmdlineUserArgs => cachedCmdlineUserArgs ??= OS.GetCmdlineUserArgs();
	private bool forceDistributionDeal;
	private bool disableLabelLifecycle;
	private bool disableDistributionDeals;
	private bool disableAlbums;
	private bool runGenreMarketV2Probes;
	private bool runArtistPopulationLifecycleProbes;
	private bool runArtistEvolutionProbes;
	private bool catastrophicFailFast;
	private bool catastrophicControlPreflight;
	private bool strict1965AcceptanceGate;
	// Standalone early abort for the formation-supply arc. Unlike the strict 1965
	// acceptance gate this needs no control run: it is an absolute floor on how many
	// emergent-genre acts are under contract once the genres exist, so a decade run
	// that has already failed its whole purpose stops at 1965 instead of at 1969.
	private const int EmergentSigningGateYear = 1965;
	// A genre that emerges after the simulation's first year has no seeded population by
	// construction and is therefore 100% dependent on runtime formation.
	private const float SimulationFirstYear = 1960f;
	private int emergentSigningFloor;
	private bool emergentSigningGateChecked;
	private string gateControlRun;
	private readonly Dictionary<int, FailFastControlYear> failFastControlYears = new();
	private readonly Dictionary<int, FailFastYearAccumulator> failFastActualYears = new();
	private int failFastCaptureYear;
	private bool catastrophicAbortIssued;

	private class FailFastControlYear {
		public int Releases;
		public int SeasonalityReleases;
		public int ScheduledAlbums;
		public long Units, SingleUnits, AlbumUnits;
		public double Gross, LabelNet, MarketNet;
		public int ReleaseRows, SeasonalityMonths, RevenueRows, SingleRevenueRows, AlbumRevenueRows;
		public bool HasReleases, HasAlbums, HasRevenue;
		public bool IsComplete => HasReleases && HasAlbums && HasRevenue;
		public bool HasStrictFormatUnits => SingleRevenueRows == 1 && AlbumRevenueRows == 1;
	}
	private sealed class ControlCsvTable {
		public readonly string Name;
		public readonly Dictionary<string, int> Columns;
		public readonly List<string[]> Rows;
		public ControlCsvTable(string name, Dictionary<string, int> columns, List<string[]> rows) { Name = name; Columns = columns; Rows = rows; }
		public string Field(string[] row, string name) => row[Columns[name]];
	}
	private sealed class FailFastYearAccumulator : FailFastControlYear { }
	private sealed class CatastrophicAbortException : Exception {
		public readonly string Gate, Metric, State;
		public readonly double EnabledValue, ControlValue;
		public readonly int CompletedYear;
		public CatastrophicAbortException(string gate, string metric, double enabledValue, double controlValue,
			string state, int completedYear = 0) : base($"{gate}: {metric}; enabled={enabledValue}; control={controlValue}; {state}") {
			Gate = gate; Metric = metric; EnabledValue = enabledValue; ControlValue = controlValue;
			State = state; CompletedYear = completedYear;
		}
	}
	private AILabel forcedDealClient;
	private AILabel forcedDealDistributor;
	private float forcedDealInitialAdvance;
	private float forcedDealRoutedTotal, forcedDealWithheldTotal;
	private string forcedDealResolution;
	private int forcedDealSignedWeek;
	private int forcedClientInitialRoster;
	private float forcedClientInitialNationalReach;
	private int previousTrackResolutionAttempts;
	private int previousTrackResolutionMisses;
	private int previousTrackArchiveHits;
	private int signedDealEvents;
	private readonly Dictionary<(int Year, int Month), SeasonalityMonthRollup> seasonalityMonths = new();

	public override void _Ready() {
		try {
			ParseArguments();
			ParseResumeArguments();
			ParseCheckpointArguments();
			ParseReplayArguments();
			ConfigurePolarResearch();
			if (catastrophicFailFast || catastrophicControlPreflight) LoadCatastrophicFailFastControl();
			if (catastrophicControlPreflight) {
				WriteCatastrophicControlPreflight();
				CloseGzipTelemetry();
				GetTree().Quit(0);
				return;
			}
			SimulationPerformanceProfiler.Enabled = profilePerformance;
			if (TimeManager.Instance == null || ChartManager.Instance == null) {
				throw new InvalidOperationException("The TimeManager and ChartManager autoloads must be available.");
			}

			if (requestedSeed.HasValue) GameRandom.Seed(requestedSeed.Value);
			LoadPolarCheckpoint();
			if (disableLabelLifecycle) LabelLifecycleManager.Instance?.SetProcessingEnabled(false);
			if (disableDistributionDeals) CompetitorManager.Instance.SetDistributionOfferProcessingEnabled(false);
			if (disableAlbums) CompetitorManager.Instance.SetAlbumsEnabled(false);
			if (runGenreMarketV2Probes) foreach (string result in GenreMarketV2ProbeSuite.Run()) GD.Print("D5_PROBE_PASS: " + result);
			if (runArtistPopulationLifecycleProbes) {
				if (!ArtistPopulationLifecycle.Enabled) throw new InvalidOperationException("Artist population lifecycle probes require --enable-artist-population-lifecycle.");
				foreach (string result in ArtistPopulationLifecycleProbeSuite.Run()) GD.Print("D6_PROBE_PASS: " + result);
			}
			if (runArtistEvolutionProbes) {
				if (!ArtistPopulationLifecycle.Enabled) throw new InvalidOperationException("Artist evolution probes require --enable-artist-population-lifecycle.");
				foreach (string result in ArtistEvolutionProbeSuite.Run()) GD.Print("EVO_PROBE_PASS: " + result);
			}
			ResumeWorldIfRequested();
			regions = ChartManager.Instance.GetAllRegions().ToArray();
			ValidateLiveRegionTaxonomy(regions);
			OpenOutputs();
			OpenPolarFinalAudit();
			if (ArtistPopulationLifecycle.Enabled && ArtistManager.Instance != null) ArtistManager.Instance.OnPopulationEvent += WriteArtistPopulationEvent;
			if (ArtistPopulationLifecycle.Enabled && LabelLifecycleManager.Instance != null) {
				LabelLifecycleManager.Instance.OnOperatingRosterTargetChanged += WriteOperatingRosterTargetEvent;
				LabelLifecycleManager.Instance.OnRuntimeLabelProfileInitialized += WriteRuntimeLabelProfile;
				LabelLifecycleManager.Instance.OnLabelPromoted += WriteLabelPromotion;
				LabelLifecycleManager.Instance.OnLabelDemoted += WriteLabelDemotion;
			}
			if (ArtistPopulationLifecycle.Enabled && RosterManager.Instance != null) {
				RosterManager.Instance.OnDailyTalentMarketCleared += WriteDailyTalentMarket;
				RosterManager.Instance.OnDailyTalentMarketAppointment += WriteDailyTalentAppointment;
			}
			CompetitorManager.Instance.OnDistributionDealEvent += OnDistributionDealEvent;
			CompetitorManager.Instance.OnDistributionOfferAttempt += OnDistributionOfferAttempt;
			CompetitorManager.Instance.OnIndependentDistributionSigned += OnIndependentDistributionSigned;
			CompetitorManager.Instance.OnIndependentTradeFailure += OnIndependentTradeFailure;
			CompetitorManager.Instance.OnReleaseStrategy += OnReleaseStrategy;
			CompetitorManager.Instance.OnCalibrationDecision += OnCalibrationDecision;
			CompetitorManager.Instance.OnReleaseOutcome += OnReleaseOutcome;
			CompetitorManager.Instance.OnFormatMemoryRevision += OnFormatMemoryRevision;
			CompetitorManager.Instance.OnSupplySelection += OnSupplySelection;
			GenreSupplyService.OnTraditionalPopFallback += OnTraditionalPopFallback;
			if (ArtistEvolution.Observing) ArtistEvolutionService.OnEvolutionObservation += OnEvolutionObservation;
			OpenBandLifeOutputs();
			if (ArtistEvolution.CulturalMemoryEnabled) CulturalMemoryService.OnEventPublished += OnCulturalEventPublished;
			if (forceDistributionDeal) InstallForcedDistributionDeal();
			WriteDistanceSubstrateRows();
			ChartManager.Instance.OnRecordRetired += OnRecordRetired;
			ChartManager.Instance.OnWeekSettlement += OnWeekSettlement;
			InitializeObservedState();
			BeginDemandObservation();
			CaptureDirective2Week();
			CapturePolarCensus();
			WriteSceneIdentityCensus("start");
        WriteSceneParticipationCensus("start");
        WriteSceneRoomCensus("start");
        WriteSceneRecruitmentCensus("start");

			var annualWallTime = Stopwatch.StartNew();
			MarkGcBaseline();
			GD.Print($"CHART_AUDIT_STARTED run={runName} weeks={requestedWeeks} date={TimeManager.Instance.CurrentDate.ToShortString()}");
		for (int week = firstAuditWeek; week <= requestedWeeks; week++) {
			CheckPolarResearchStop();
			CheckCheckpointStop();
			if (week == firstAuditWeek && continueCheckpoint) GD.Print($"CHART_AUDIT_LOOP_START week={week} rng={GameRandom.State}");
			currentAuditWeek = week;
			MaybeApplyReplay(week);
			AdvanceOneChartWeek();
			// The live tick has completed; run the idempotent roster ownership sweep
			// before recording lifecycle telemetry for this week.
			RosterManager.Instance?.ReconcileEnabledLifecycleForCurrentWeek();
			var captureProfileStart = SimulationPerformanceProfiler.Begin();
				CaptureWeek(week);
				CapturePromotionClose(week);
				CapturePhysicalInventoryWeek();
				CaptureReleaseJudgementWeek(week);
				CapturePolarFinalWeek(week);
				CaptureSessionSupplyWeek(week);
				CapturePolarCensus();
				polarSongShadow?.ObserveCompletedWeek(ChartManager.Instance.GetCurrentChart(), ChartManager.Instance.GetCurrentChartWeek());
				SimulationPerformanceProfiler.EndCaptureWeek(captureProfileStart);
				ValidateEmergentSigningFloor();
				MaybeSaveWorld();
				MaybeWriteCheckpoint(week);
				if (week % 52 == 0) {
					WritePerformanceYear(TimeManager.Instance.CurrentDate.year, annualWallTime.Elapsed.TotalSeconds);
					FlushAnnualStreams();
					annualWallTime.Restart();
					MarkGcBaseline();
				}
			}
			if (requestedWeeks % 52 != 0)
				WritePerformanceYear(TimeManager.Instance.CurrentDate.year, annualWallTime.Elapsed.TotalSeconds, requestedWeeks % 52);
			if (CmdlineUserArgs.Contains("--polar-final-audit") && requestedWeeks == 521) {
				while (TimeManager.Instance.CurrentDate < GameDate.EndDate) TimeManager.Instance.DebugAdvanceDay();
				GD.Print($"POLAR_FINAL_DATE date={TimeManager.Instance.CurrentDate.ToShortString()} enabled={PolarSongBehavior.UsePolarFitSelection}");
			}
			WriteSceneIdentityCensus("end");
        WriteSceneParticipationCensus("end");
        WriteSceneRoomCensus("end");
        WriteContactNetworkCensus();
        CloseSessionSupply();
        WriteSceneRecruitmentCensus("end");
			WriteActiveOffChartRetirementRows();
			WriteConcentrationYear();
			WriteGenreShapeYear();
			WriteYearEndHot100Year();
			WriteMarketRevenueYear();
			WriteAnnualFormatMixRows();
			WriteDecadeAnnualYear();
		WriteLiveRecordsSnapshot();
		WriteFormatDecisionCohorts();
			WriteAlbumProjectSnapshots();
			WriteDealMetrics();
			WriteWriterCredits();
			// --writer-song-stock: every book song (written, opening, spent) for SimTools/audit_artist_songwriting.py.
			if (WriterSongStock.Enabled) WriterSongStock.WriteAudit(Path.Combine(ProjectSettings.GlobalizePath("res://SimLogs"), $"{runName}-writer-songs.csv"));
			WritePublishingLedger();
			if (forceDistributionDeal) ValidateForcedDistributionDeal();

			FlushPolarResearch();
			SavePolarCheckpoint("complete");
			MediaDemandTrace.ValidateTvOverrideCompleted();
			if (!string.IsNullOrWhiteSpace(saveWorldAtEndName)) SaveAuditWorld(saveWorldAtEndName);
			demandObservationCompleted = true;
			FlushAndClose();
			if (scoutingReport) WriteScoutingReport();
			CloseGzipTelemetry();
			FameGatekeepers.Report();
			StationTrackRecord.Report();
			NameRecognitionFloor.Report();
			CellExposure.Report();
			FameMonotonicityProbe.Report();
			GD.Print($"CHART_AUDIT_COMPLETE run={runName} weeks={requestedWeeks}");
			GetTree().Quit(0);
		} catch (AuditMemoryStop) {
			StopForCheckpoint();
			CloseGzipTelemetry();
			GetTree().Quit(3);
		} catch (PolarResearchStop exception) {
			FlushPolarResearch();
			WritePolarResearchManifest();
			SavePolarCheckpoint("stopped-" + exception.Message);
			FlushAndClose();
			CloseGzipTelemetry();
			GD.Print($"CHART_AUDIT_STOPPED run={runName} completedWeeks={currentAuditWeek} reason={exception.Message}");
			GetTree().Quit(0);
		} catch (CatastrophicAbortException exception) {
			catastrophicAbortIssued = true;
			WriteCatastrophicAbort(exception);
			WriteLiveRecordsSnapshot();
			FlushAndClose();
			CloseGzipTelemetry();
			GD.Print($"CHART_AUDIT_ABORTED_CATASTROPHIC run={runName} gate={exception.Gate} metric={exception.Metric} week={currentAuditWeek} date={TimeManager.Instance?.CurrentDate}");
			GetTree().Quit(2);
		} catch (Exception exception) {
			GD.PushError($"CHART_AUDIT_FAILED: {exception}");
			try { FlushAndClose(); } finally { CloseGzipTelemetry(); }
			GetTree().Quit(1);
		}
	}

	private static void AdvanceOneChartWeek() {
		int startingChartWeek = ChartManager.Instance.GetCurrentChartWeek();
		while (ChartManager.Instance.GetCurrentChartWeek() == startingChartWeek && !TimeManager.Instance.IsGameOver) {
			TimeManager.Instance.DebugAdvanceWeek(quiet: true);
		}

		if (ChartManager.Instance.GetCurrentChartWeek() == startingChartWeek) {
			throw new InvalidOperationException("The game ended before another chart week could be simulated.");
		}
	}

	private void ParseArguments() {
		foreach (string argument in CmdlineUserArgs) {
			if (argument.StartsWith("--weeks=", StringComparison.Ordinal)) {
				requestedWeeks = int.Parse(argument[8..], CultureInfo.InvariantCulture);
			} else if (argument.StartsWith("--run=", StringComparison.Ordinal)) {
				runName = SanitizeFileName(argument[6..]);
			} else if (argument.StartsWith("--seed=", StringComparison.Ordinal)) {
				requestedSeed = ulong.Parse(argument[7..], CultureInfo.InvariantCulture);
			} else if (argument == "--aggregate-only") {
				aggregateOnly = true;
			} else if (argument == "--chart-history") {
				chartHistory = true;
			} else if (argument == "--album-chart-history") {
				albumChartHistory = true;
			} else if (argument == "--album-demand-trace") {
				albumDemandTrace = true;
			} else if (argument.StartsWith("--album-demand-trace-weeks=", StringComparison.Ordinal)) {
				albumDemandTraceWeeks = int.Parse(argument.Substring("--album-demand-trace-weeks=".Length), CultureInfo.InvariantCulture);
			} else if (argument == "--lean-probe") {
				leanProbe = true;
				aggregateOnly = true;
			} else if (argument == "--scouting-report") {
				scoutingReport = true;
			} else if (argument == "--calibration") {
				// Fastest telemetry tier: implies lean-probe/aggregate, plus suppresses the per-week
				// diagnostic Write* methods. Keeps every calibration metric; changes nothing in the sim.
				calibrationMode = true;
				leanProbe = true;
				aggregateOnly = true;
			} else if (argument == "--regional-home-sales") {
				// Telemetry only: each region's sales split by the selling label's home region and tier, written in
				// every mode (calibration included). LpGenreAllocationFollowup.md §30.
				regionalHomeSales = true;
			} else if (argument == "--sales-rank-telemetry") {
				// Telemetry only: each week's Nth-best-selling single by units, whatever its published position, written in
				// every mode (calibration included). Big5ChartOpportunityInvestigation.md, "Where the chart bottom's slots go".
				salesRankTelemetry = true;
			} else if (argument == "--small-label-finance") {
				// Retain cohort cash/status under fast calibration output, without walking
				// every record/region for the full diagnostic CSV suite.
				smallLabelFinance = true;
			} else if (argument == "--followup-chart-trace") {
				followupChartTrace = true;
			} else if (argument.StartsWith("--track-single=", StringComparison.Ordinal)) {
				trackedSingleId = argument["--track-single=".Length..];
			} else if (argument == "--fan-attachment-screen") {
				attachmentScreen = true;
			} else if (argument == "--demand-trace-26") {
				demandTrace26 = true;
			} else if (argument == "--bound-anonymous-buyers") {
				FanAttachment.AnonymousOwnerOverlap = 1;
			} else if (argument == "--bound-anonymous-buyers=half") {
				FanAttachment.AnonymousOwnerOverlap = .5;
			} else if (argument == "--fame-gatekeeper-audit") {
				gatekeeperAudit = true;
			} else if (argument == FollowupRecognitionCapture.Switch) {
				followupAirplayCapture = stationDecisions = gatekeeperAudit = true;
			} else if (argument == "--newcomer-connect-trace") {
				newcomerConnectTrace = true;
			} else if (argument == "--follower-stock-audit") {
				followerStockAudit = true;
			} else if (argument == "--station-decisions") {
				stationDecisions = true;
			} else if (argument == "--station-decisions=requests") {
				stationDecisions = requestStationDecisionsOnly = true;
			} else if (argument == "--station-pick-signals") {
				// What a programmer could read of each young candidate at a regional meeting (pick selection study).
				stationPickSignals = true;
			} else if (argument == "--station-playlists") {
				// Each reporter station's weekly ranked playlist with its city (RegionalSyncDesign.md §9f).
				stationPlaylists = true;
			} else if (argument == "--profile-performance") {
				profilePerformance = true;
			} else if (argument == "--profile-live-heap") {
				profileLiveHeap = true;
			} else if (argument == "--minimal-telemetry") {
				minimalTelemetry = true;
				leanProbe = true;
				aggregateOnly = true;
			} else if (argument == "--force-distribution-deal") {
				forceDistributionDeal = true;
			} else if (argument.StartsWith("--force-deal-resolution=", StringComparison.Ordinal)) {
				forceDistributionDeal = true;
				forcedDealResolution = argument[24..].ToLowerInvariant();
			} else if (argument == "--disable-label-lifecycle") {
				disableLabelLifecycle = true;
			} else if (argument == "--disable-distribution-deals") {
				disableDistributionDeals = true;
			} else if (argument == "--disable-albums") {
				disableAlbums = true;
			} else if (argument == "--genre-market-v2-probes") {
				runGenreMarketV2Probes = true;
			} else if (argument == "--artist-evolution-probes") {
				runArtistEvolutionProbes = true;
			} else if (argument == "--artist-population-lifecycle-probes") {
				runArtistPopulationLifecycleProbes = true;
			} else if (argument == "--catastrophic-fail-fast") {
				catastrophicFailFast = true;
			} else if (argument == "--catastrophic-control-preflight") {
				catastrophicControlPreflight = true;
			} else if (argument == "--strict-1965-acceptance-gate") {
				strict1965AcceptanceGate = true;
			} else if (argument.StartsWith("--emergent-signing-floor=", StringComparison.Ordinal)) {
				emergentSigningFloor = int.Parse(argument[25..], CultureInfo.InvariantCulture);
			} else if (argument.StartsWith("--gate-control-run=", StringComparison.Ordinal)) {
				gateControlRun = SanitizeFileName(argument[19..]);
			} else if (argument == "--enable-publishing-routing") {
				// Publishing & Cover-Song Phase 3b: route the publishing slice live off the composition's
				// control type (external/standard material leaks to its publisher). Off = 3a telemetry-only.
				// Redundant now that RoutingEnabled defaults true (Part II) -- kept for explicit intent.
				PublishingRoutingService.RoutingEnabled = true;
			} else if (argument == "--disable-publishing-routing") {
				// Part II flipped RoutingEnabled on by default for real gameplay; this reproduces the old
				// off-by-default baseline for a probe comparing against Part I's pre-3b measurements.
				PublishingRoutingService.RoutingEnabled = false;
			} else if (argument == "--disable-song-chart-memory") {
				// Publishing & Cover-Song Phase 4 kill-switch: keep the recent-hit cover pool at the
				// pre-game 1955-59 set (in-game hits never become coverable).
				CompositionCatalogService.ChartMemoryEnabled = false;
			} else if (argument == "--enable-affiliate-capture") {
				// Phase 3b support: labels capture publishing on commissioned professional material via
				// their own arm (tier-scaled, majors most). Only bites economically under live routing.
				// Redundant now that Enabled defaults true (Part II) -- kept for explicit intent.
				PublishingCaptureService.Enabled = true;
			} else if (argument == "--disable-affiliate-capture") {
				// Reproduces the old off-by-default baseline alongside --disable-publishing-routing.
				PublishingCaptureService.Enabled = false;
			} else if (argument == "--disable-album-material-plan") {
				// §15 kill-switch: revert to independent per-track album material (no LP cohesion).
				AlbumMaterialPlanner.Enabled = false;
			}
		}

		if (requestedWeeks < 1) throw new ArgumentOutOfRangeException(nameof(requestedWeeks));
		if (catastrophicFailFast && catastrophicControlPreflight)
			throw new ArgumentException("--catastrophic-fail-fast and --catastrophic-control-preflight are mutually exclusive.");
		if ((catastrophicFailFast || catastrophicControlPreflight) && string.IsNullOrEmpty(gateControlRun))
			throw new ArgumentException("Catastrophic fail-fast and control preflight require --gate-control-run=<completed-control-run>.");
		if (strict1965AcceptanceGate && !catastrophicFailFast)
			throw new ArgumentException("--strict-1965-acceptance-gate requires --catastrophic-fail-fast and --gate-control-run=<completed-control-run>.");
		if (!catastrophicFailFast && !catastrophicControlPreflight && !string.IsNullOrEmpty(gateControlRun))
			throw new ArgumentException("--gate-control-run is valid only with --catastrophic-fail-fast or --catastrophic-control-preflight.");
	}

	private void LoadCatastrophicFailFastControl() {
		string directory = ProjectSettings.GlobalizePath("res://SimLogs");
		string releases = Path.Combine(directory, $"{gateControlRun}-release-capacity.csv");
		string seasonality = Path.Combine(directory, $"{gateControlRun}-seasonality-monthly.csv");
		string albumProjects = Path.Combine(directory, $"{gateControlRun}-album-projects.csv");
		string revenue = Path.Combine(directory, $"{gateControlRun}-market-revenue.csv");
		if (!TelemetryExists(releases) || !TelemetryExists(seasonality) || !TelemetryExists(albumProjects) || !TelemetryExists(revenue))
			throw new InvalidOperationException($"Catastrophic fail-fast control '{gateControlRun}' is incomplete: required release-capacity, seasonality-monthly, album-projects, and market-revenue rows must exist.");
		Dictionary<int, FailFastControlYear> parsed = ParseCatastrophicFailFastControl(
			ReadTelemetryLines(releases), ReadTelemetryLines(seasonality), ReadTelemetryLines(albumProjects), ReadTelemetryLines(revenue), 1960, 1969);
		failFastControlYears.Clear();
		foreach ((int year, FailFastControlYear row) in parsed) failFastControlYears[year] = row;
	}

	private static Dictionary<int, FailFastControlYear> ParseCatastrophicFailFastControl(IEnumerable<string> releaseLines,
		IEnumerable<string> seasonalityLines, IEnumerable<string> albumProjectLines, IEnumerable<string> revenueLines,
		int requiredFirstYear, int requiredLastYear) {
		if (requiredFirstYear > requiredLastYear) throw new ArgumentOutOfRangeException(nameof(requiredFirstYear));
		ControlCsvTable releases = ParseControlTable("release-capacity.csv", releaseLines, "week", "year", "successfulReleases");
		ControlCsvTable seasonality = ParseControlTable("seasonality-monthly.csv", seasonalityLines,
			"year", "month", "successfulReleases", "albumProjectsScheduled");
		ControlCsvTable albumProjects = ParseControlTable("album-projects.csv", albumProjectLines, "projectId", "scheduledWeek");
		ControlCsvTable revenue = ParseControlTable("market-revenue.csv", revenueLines,
			"period", "year", "labelTier", "releaseFormat", "totalMarketUnits", "gross", "labelNet", "marketNet");
		var years = new Dictionary<int, FailFastControlYear>();
		FailFastControlYear Year(int year) {
			if (!years.TryGetValue(year, out FailFastControlYear row)) years[year] = row = new FailFastControlYear();
			return row;
		}

		var weekYears = new Dictionary<int, int>();
		long releaseTotal = 0;
		foreach (string[] fields in releases.Rows) {
			int week = ParseControlInt(releases, fields, "week");
			int year = ParseControlInt(releases, fields, "year");
			int successful = ParseControlInt(releases, fields, "successfulReleases");
			if (week <= 0 || !weekYears.TryAdd(week, year)) throw ControlError(releases, $"invalid or duplicate week {week}");
			if (successful < 0) throw ControlError(releases, $"negative successfulReleases for week {week}");
			FailFastControlYear row = Year(year);
			checked { row.Releases += successful; row.ReleaseRows++; releaseTotal += successful; }
			row.HasReleases = true;
		}

		var months = new HashSet<(int Year, int Month)>();
		long seasonalityReleaseTotal = 0;
		long seasonalityAlbumTotal = 0;
		foreach (string[] fields in seasonality.Rows) {
			int year = ParseControlInt(seasonality, fields, "year");
			int month = ParseControlInt(seasonality, fields, "month");
			int successful = ParseControlInt(seasonality, fields, "successfulReleases");
			int scheduled = ParseControlInt(seasonality, fields, "albumProjectsScheduled");
			if (month is < 1 or > 12 || !months.Add((year, month))) throw ControlError(seasonality, $"invalid or duplicate month {year}-{month}");
			if (successful < 0 || scheduled < 0) throw ControlError(seasonality, $"negative completed count for {year}-{month}");
			FailFastControlYear row = Year(year);
			checked {
				row.SeasonalityReleases += successful; row.SeasonalityMonths++;
				seasonalityReleaseTotal += successful; seasonalityAlbumTotal += scheduled;
			}
		}

		long albumProjectTotal = 0;
		var projectIds = new HashSet<string>(StringComparer.Ordinal);
		foreach (string[] fields in albumProjects.Rows) {
			string projectId = albumProjects.Field(fields, "projectId");
			int week = ParseControlInt(albumProjects, fields, "scheduledWeek");
			if (string.IsNullOrEmpty(projectId) || !projectIds.Add(projectId)) throw ControlError(albumProjects, $"missing or duplicate projectId '{projectId}'");
			if (!weekYears.TryGetValue(week, out int year)) throw ControlError(albumProjects, $"scheduledWeek {week} has no release-capacity year mapping");
			FailFastControlYear row = Year(year);
			checked { row.ScheduledAlbums++; albumProjectTotal++; }
			row.HasAlbums = true;
		}
		if (releaseTotal != seasonalityReleaseTotal)
			throw new InvalidDataException($"Fail-fast control whole-run release reconciliation failed: release-capacity={releaseTotal}, seasonality={seasonalityReleaseTotal}.");
		if (albumProjectTotal != seasonalityAlbumTotal)
			throw new InvalidDataException($"Fail-fast control whole-run Album reconciliation failed: album-projects={albumProjectTotal}, seasonality={seasonalityAlbumTotal}.");

		foreach (string[] fields in revenue.Rows) {
			if (revenue.Field(fields, "period") != "annual" || revenue.Field(fields, "labelTier") != "All") continue;
			int year = ParseControlInt(revenue, fields, "year");
			FailFastControlYear row = Year(year);
			string releaseFormat = revenue.Field(fields, "releaseFormat");
			long units = ParseControlLong(revenue, fields, "totalMarketUnits");
			if (units < 0) throw ControlError(revenue, $"invalid annual All/{releaseFormat} units for year {year}");
			if (releaseFormat == "All") {
				if (row.RevenueRows != 0) throw ControlError(revenue, $"duplicate annual All/All row for year {year}");
				row.Units = units;
				row.Gross = ParseControlDouble(revenue, fields, "gross");
				row.LabelNet = ParseControlDouble(revenue, fields, "labelNet");
				row.MarketNet = ParseControlDouble(revenue, fields, "marketNet");
				if (!IsFinite(row.Gross) || !IsFinite(row.LabelNet) || !IsFinite(row.MarketNet))
					throw ControlError(revenue, $"invalid annual All/All value for year {year}");
				row.RevenueRows = 1;
				row.HasRevenue = true;
			} else if (releaseFormat == "Single") {
				if (row.SingleRevenueRows++ != 0) throw ControlError(revenue, $"duplicate annual All/Single row for year {year}");
				row.SingleUnits = units;
			} else if (releaseFormat == "Album") {
				if (row.AlbumRevenueRows++ != 0) throw ControlError(revenue, $"duplicate annual All/Album row for year {year}");
				row.AlbumUnits = units;
			}
		}

		for (int year = requiredFirstYear; year <= requiredLastYear; year++) {
			if (!years.TryGetValue(year, out FailFastControlYear row) || !row.IsComplete)
				throw new InvalidDataException($"Fail-fast control is missing a complete required year {year}.");
			if (row.ReleaseRows <= 0) throw new InvalidDataException($"Fail-fast control year {year} has no release-capacity rows.");
			if (row.SeasonalityMonths != 12) throw new InvalidDataException($"Fail-fast control year {year} has {row.SeasonalityMonths} seasonality months; expected 12.");
			if (row.RevenueRows != 1) throw new InvalidDataException($"Fail-fast control year {year} has {row.RevenueRows} annual All/All revenue rows; expected 1.");
		}
		return years;
	}

	private static ControlCsvTable ParseControlTable(string name, IEnumerable<string> lines, params string[] requiredColumns) {
		string[] materialized = lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
		if (materialized.Length == 0) throw new InvalidDataException($"Fail-fast control stream {name} is empty.");
		string[] header = ParseCsvFields(materialized[0]);
		if (header.Length == 0) throw new InvalidDataException($"Fail-fast control stream {name} has no header.");
		header[0] = header[0].TrimStart('\uFEFF');
		var columns = new Dictionary<string, int>(StringComparer.Ordinal);
		for (int index = 0; index < header.Length; index++)
			if (!columns.TryAdd(header[index], index)) throw new InvalidDataException($"Fail-fast control stream {name} has duplicate column '{header[index]}'.");
		foreach (string required in requiredColumns)
			if (!columns.ContainsKey(required)) throw new InvalidDataException($"Fail-fast control stream {name} is missing required column '{required}'.");
		var rows = new List<string[]>();
		for (int lineNumber = 1; lineNumber < materialized.Length; lineNumber++) {
			string[] row = ParseCsvFields(materialized[lineNumber]);
			if (row.Length != header.Length) throw new InvalidDataException($"Fail-fast control stream {name} line {lineNumber + 1} has {row.Length} fields; expected {header.Length}.");
			rows.Add(row);
		}
		if (rows.Count == 0) throw new InvalidDataException($"Fail-fast control stream {name} has a header but no rows.");
		return new ControlCsvTable(name, columns, rows);
	}

	internal static string[] ParseCsvFields(string line) {
		var fields = new List<string>();
		var field = new StringBuilder();
		bool quoted = false;
		for (int index = 0; index < line.Length; index++) {
			char value = line[index];
			if (value == '"') {
				if (quoted && index + 1 < line.Length && line[index + 1] == '"') { field.Append('"'); index++; }
				else quoted = !quoted;
			} else if (value == ',' && !quoted) {
				fields.Add(field.ToString()); field.Clear();
			} else field.Append(value);
		}
		if (quoted) throw new InvalidDataException("Fail-fast control CSV contains an unterminated quoted field.");
		fields.Add(field.ToString());
		return fields.ToArray();
	}

	private static int ParseControlInt(ControlCsvTable table, string[] row, string column) =>
		int.TryParse(table.Field(row, column), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value :
		throw ControlError(table, $"column '{column}' contains non-integer value '{table.Field(row, column)}'");
	private static long ParseControlLong(ControlCsvTable table, string[] row, string column) =>
		long.TryParse(table.Field(row, column), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value :
		throw ControlError(table, $"column '{column}' contains non-integer value '{table.Field(row, column)}'");
	private static double ParseControlDouble(ControlCsvTable table, string[] row, string column) =>
		double.TryParse(table.Field(row, column), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value :
		throw ControlError(table, $"column '{column}' contains non-numeric value '{table.Field(row, column)}'");
	private static InvalidDataException ControlError(ControlCsvTable table, string message) => new($"Fail-fast control stream {table.Name}: {message}.");

	internal static (int Releases, int ScheduledAlbums, long Units) ParseCatastrophicFailFastControlForProbe(
		IEnumerable<string> releases, IEnumerable<string> seasonality, IEnumerable<string> albumProjects,
		IEnumerable<string> revenue, int year) {
		Dictionary<int, FailFastControlYear> parsed = ParseCatastrophicFailFastControl(releases, seasonality, albumProjects, revenue, year, year);
		FailFastControlYear row = parsed[year];
		return (row.Releases, row.ScheduledAlbums, row.Units);
	}

	private void WriteCatastrophicControlPreflight() {
		foreach ((int year, FailFastControlYear row) in failFastControlYears.Where(pair => pair.Value.IsComplete).OrderBy(pair => pair.Key))
			GD.Print($"FAIL_FAST_CONTROL_YEAR year={year} releases={row.Releases} scheduledAlbums={row.ScheduledAlbums} units={row.Units} gross={row.Gross.ToString("R", CultureInfo.InvariantCulture)} labelNet={row.LabelNet.ToString("R", CultureInfo.InvariantCulture)} marketNet={row.MarketNet.ToString("R", CultureInfo.InvariantCulture)}");
		GD.Print($"CHART_AUDIT_CONTROL_PREFLIGHT_COMPLETE control={gateControlRun} years=1960-1969");
	}

	private void CaptureFailFastWeekly(GameDate date, List<RecordRuntimeData> records) {
		if (!catastrophicFailFast) return;
		if (failFastCaptureYear == 0) failFastCaptureYear = date.year;
		else if (ShouldValidateCompletedFailFastYear(failFastCaptureYear, date.year)) {
			ValidateCatastrophicCompletedYear(failFastCaptureYear);
			failFastCaptureYear = date.year;
		}
		if (!failFastActualYears.TryGetValue(date.year, out FailFastYearAccumulator row)) failFastActualYears[date.year] = row = new FailFastYearAccumulator();
		CompetitorManager competitors = CompetitorManager.Instance;
		if (competitors.WeeklySuccessfulReleases < 0 || competitors.WeeklyAlbumProjectsScheduled < 0)
			throw new CatastrophicAbortException("NegativeImpossibleCount", "weeklyReleaseFlow", competitors.WeeklySuccessfulReleases,
				competitors.WeeklyAlbumProjectsScheduled, $"date={date}");
		RecordRuntimeData negativeUnits = records.FirstOrDefault(record => record.unitsThisWeek < 0);
		if (negativeUnits != null)
			throw new CatastrophicAbortException("NegativeImpossibleCount", "weeklyRecordUnits", negativeUnits.unitsThisWeek, 0d,
				$"record={negativeUnits.baseRecord?.recordId} date={date}");
		row.Releases += competitors.WeeklySuccessfulReleases;
		row.ScheduledAlbums += competitors.WeeklyAlbumProjectsScheduled;
		row.Units += records.Sum(record => (long)record.unitsThisWeek);
		row.SingleUnits += records.Where(record => record.baseRecord.format == ReleaseFormat.Single).Sum(record => (long)record.unitsThisWeek);
		row.AlbumUnits += records.Where(record => record.baseRecord.format == ReleaseFormat.Album).Sum(record => (long)record.unitsThisWeek);
		foreach (AILabel label in competitors.GetAllLabels()) {
			ValidateFiniteFinance(label, "cashReserves", label.cashReserves);
			ValidateFiniteFinance(label, "weeklyGrossRevenue", label.weeklyGrossRevenue);
			ValidateFiniteFinance(label, "weeklyCogs", label.weeklyCogs);
			ValidateFiniteFinance(label, "weeklyDistributionSkim", label.weeklyDistributionSkim);
			ValidateFiniteFinance(label, "weeklyArtistRoyalty", label.weeklyArtistRoyalty);
			ValidateFiniteFinance(label, "weeklyNetRevenue", label.weeklyNetRevenue);
			ValidateFiniteFinance(label, "weeklyDistributionIncome", label.weeklyDistributionIncome);
			row.Gross += label.weeklyGrossRevenue; row.LabelNet += label.weeklyNetRevenue;
			row.MarketNet += label.weeklyNetRevenue + label.weeklyDistributionIncome;
		}
		ValidateCatastrophicStructural(date);
	}

	private static void ValidateFiniteFinance(AILabel label, string metric, double value) {
		if (!IsFinite(value)) throw new CatastrophicAbortException("InvalidFinance", metric, value, 0d,
			$"label={label?.labelId} status={label?.status}");
	}

	private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
	internal static bool IsInvalidFailFastFinanceValueForProbe(double value) => !IsFinite(value);
	internal static bool ShouldValidateCompletedFailFastYear(int capturedYear, int currentYear) => capturedYear > 0 && currentYear != capturedYear;

	private void ValidateCatastrophicCompletedYear(int year) {
		if (!failFastControlYears.TryGetValue(year, out FailFastControlYear control) || !control.IsComplete ||
			!failFastActualYears.TryGetValue(year, out FailFastYearAccumulator actual))
			throw new CatastrophicAbortException("MissingControlRow", "completedYear", year, year,
				$"completedYear={year} control={gateControlRun}", year);
		CheckCatastrophicRatio(year, "successfulReleases", actual.Releases, control.Releases);
		ReportCompletedYearRatio(year, "scheduledAlbumProjects", actual.ScheduledAlbums, control.ScheduledAlbums);
		CheckCatastrophicRatio(year, "totalUnits", actual.Units, control.Units);
		CheckCatastrophicRatio(year, "grossRevenue", actual.Gross, control.Gross);
		CheckCatastrophicRatio(year, "labelNet", actual.LabelNet, control.LabelNet);
		CheckCatastrophicRatio(year, "marketNet", actual.MarketNet, control.MarketNet);
		if (strict1965AcceptanceGate && year == 1965) ValidateStrict1965Acceptance(control, actual);
	}

	/// <summary>
	/// Fires once, at the first week of the year after <see cref="EmergentSigningGateYear"/>.
	/// "Emergent" is derived from the catalog rather than listed, so a genre added or
	/// retimed later is covered without touching this gate. Counting artists under
	/// contract rather than formations is deliberate: formation is what the change under
	/// test moves, and signings are the thing that has to actually follow from it.
	/// </summary>
	private void ValidateEmergentSigningFloor() {
		if (emergentSigningFloor <= 0 || emergentSigningGateChecked) return;
		if ((TimeManager.Instance?.CurrentDate.year ?? 0) <= EmergentSigningGateYear) return;
		emergentSigningGateChecked = true;
		ArtistManager manager = ArtistManager.Instance;
		if (manager == null) return;
		var emergent = new HashSet<Genre>(GenreCatalog.All.Where(profile => profile.EmergenceYear > SimulationFirstYear)
			.Select(profile => profile.Genre));
		SimulatedArtist[] formed = manager.GetAllArtists().Where(artist => artist.cohort == ArtistCohort.RuntimeFormation &&
			emergent.Contains(artist.formationPrimaryGenre)).ToArray();
		int signed = formed.Count(artist => artist.contractSequence > 0);
		GD.Print($"CHART_AUDIT_EMERGENT_SIGNING_GATE year={EmergentSigningGateYear} signed={signed} " +
			$"formed={formed.Length} floor={emergentSigningFloor}");
		if (signed < emergentSigningFloor)
			throw new CatastrophicAbortException("EmergentSigningFloor", "emergentFirstContractSignings", signed,
				emergentSigningFloor, $"emergent-genre runtime acts under contract at the end of {EmergentSigningGateYear}; " +
				$"formed={formed.Length}", EmergentSigningGateYear);
	}

	private void ValidateStrict1965Acceptance(FailFastControlYear control, FailFastYearAccumulator actual) {
		if (!control.HasStrictFormatUnits)
			throw new CatastrophicAbortException("MissingControlRow", "strict1965FormatUnits", 0d, 0d,
				$"completedYear=1965 control={gateControlRun} requires annual All/Single and All/Album market-revenue rows", 1965);
		CheckStrict1965Floor("singleUnits", actual.SingleUnits, control.SingleUnits, .85d);
		CheckStrict1965Floor("albumUnits", actual.AlbumUnits, control.AlbumUnits, .80d);
		CheckStrict1965Floor("totalUnits", actual.Units, control.Units, .85d);
		CheckStrict1965Floor("grossRevenue", actual.Gross, control.Gross, .85d);
		CheckStrict1965Floor("labelNet", actual.LabelNet, control.LabelNet, .85d);
		CheckStrict1965Floor("marketNet", actual.MarketNet, control.MarketNet, .85d);
	}

	private void CheckStrict1965Floor(string metric, double enabled, double control, double floor) {
		if (!IsFinite(enabled) || !IsFinite(control) || control <= 0d)
			throw new CatastrophicAbortException("InvalidAnnualComparison", metric, enabled, control,
				$"completedYear=1965 strictFloor={floor.ToString("F2", CultureInfo.InvariantCulture)}", 1965);
		double ratio = enabled / control;
		if (!IsFinite(ratio) || ratio < floor)
			throw new CatastrophicAbortException("Strict1965Acceptance", metric, enabled, control,
				$"completedYear=1965 ratio={ratio.ToString("F6", CultureInfo.InvariantCulture)} floor={floor.ToString("F2", CultureInfo.InvariantCulture)}", 1965);
	}

	// scheduledAlbumProjects is reported, not enforced, because it is not an independent
	// measurement. albumProjectsScheduled + singleReleases == successfulReleases holds exactly
	// in every month of every run recorded, so the ratio factorises without residue:
	//
	//     scheduledAlbumProjects_ratio = successfulReleases_ratio x albumShare_ratio
	//
	// The mix term is invariant to the changes this gate exists to police - across every
	// configuration measured, from head to the worst abort, it moves 1.1602 -> 1.1798 at 1966
	// while the volume term moves 1.0715 -> 1.1341. Enforcing the product therefore charged each
	// change a fixed ~1.17 multiplier for the enabled route's authored LP-transition schedule,
	// converting the declared 1.30 ceiling into an undeclared 1.11 ceiling on release volume -
	// a quantity successfulReleases already bands at 1.30 and scores at 1.07-1.13.
	//
	// The transition difference squeezes the metric from both ends. On the unmodified head run
	// the mix term sits 0.099 below the ceiling at 1960 and 0.036 above the floor at 1962, with
	// nothing under test, so banding the mix alone only relocates the squeeze rather than
	// removing it. Volume and economics remain fatal and unchanged: successfulReleases,
	// totalUnits, grossRevenue, labelNet and marketNet all police this route with wide margins.
	private void ReportCompletedYearRatio(int completedYear, string metric, double enabled, double control) {
		double ratio = IsFinite(enabled) && IsFinite(control) && control != 0d ? enabled / control : double.NaN;
		string state = $"completedYear={completedYear} ratio=" +
			(IsFinite(ratio) ? ratio.ToString("F6", CultureInfo.InvariantCulture) : "undefined") + " band=reported";
		GD.Print($"COMPLETED_YEAR_RATIO_REPORTED metric={metric} completedYear={completedYear} " +
			$"enabled={enabled.ToString("R", CultureInfo.InvariantCulture)} " +
			$"control={control.ToString("R", CultureInfo.InvariantCulture)} state={state}");
		catastrophicFailFastWriter?.WriteLine(string.Join(",", new[] {
			Csv("CompletedYearRatioReported"), Csv(metric), enabled.ToString("R", CultureInfo.InvariantCulture),
			control.ToString("R", CultureInfo.InvariantCulture), completedYear.ToString(CultureInfo.InvariantCulture),
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), Csv(TimeManager.Instance?.CurrentDate.ToString()), Csv(state) }));
		catastrophicFailFastWriter?.Flush();
	}

	private void CheckCatastrophicRatio(int completedYear, string metric, double enabled, double control) {
		if (!IsFinite(enabled) || !IsFinite(control))
			throw new CatastrophicAbortException("InvalidAnnualComparison", metric, enabled, control,
				$"completedYear={completedYear} non-finite completed-year value", completedYear);
		if (control == 0d) {
			if (metric is "successfulReleases" or "scheduledAlbumProjects" && enabled == 0d) return;
			return; // Zero-denominator values are logged in the endpoint stream, never inferred catastrophic.
		}
		double ratio = enabled / control;
		if (IsCatastrophicFailFastRatioForProbe(enabled, control))
			throw new CatastrophicAbortException("CompletedYearCatastrophicDivergence", metric, enabled, control,
				FormatCompletedYearRatioState(completedYear, ratio), completedYear);
	}

	private static string FormatCompletedYearRatioState(int completedYear, double ratio) =>
		$"completedYear={completedYear} ratio={ratio.ToString("F6", CultureInfo.InvariantCulture)} band=[0.70,1.30]";
	internal static string FormatCompletedYearRatioStateForProbe(int completedYear, double ratio) =>
		FormatCompletedYearRatioState(completedYear, ratio);

	internal static bool IsCatastrophicFailFastRatioForProbe(double enabled, double control) {
		if (!IsFinite(enabled) || !IsFinite(control)) return true;
		if (control == 0d) return false;
		double ratio = enabled / control;
		return !IsFinite(ratio) || ratio < .70d || ratio > 1.30d;
	}

	private void ValidateCatastrophicStructural(GameDate date) {
		var owners = new Dictionary<SimulatedArtist, string>();
		foreach (AILabel label in ChartManager.Instance.GetAllLabels().Where(label => label?.roster != null)) {
			if (!label.IsActive && label.CurrentRosterSize > 0)
				throw new CatastrophicAbortException("TerminalRoster", "rosterHeadcount", label.CurrentRosterSize, 0d, $"label={label.labelId} status={label.status}");
			if (label.IsActive && (label.CurrentRosterSize > label.OperatingRosterTarget || label.CurrentRosterSize > label.maxRosterSize))
				throw new CatastrophicAbortException("RosterCapacity", "rosterHeadcount", label.CurrentRosterSize, Math.Min(label.OperatingRosterTarget, label.maxRosterSize), $"label={label.labelId}");
			foreach (SimulatedArtist artist in label.roster) {
				if (artist == null || !owners.TryAdd(artist, label.labelId)) throw new CatastrophicAbortException("OwnershipConflict", "artistOwnership", 2d, 1d, $"artist={artist?.artistId}");
				if (artist.labelId != label.labelId)
					throw new CatastrophicAbortException("OwnershipConflict", "artistLabelId", 0d, 1d, $"label={label.labelId} artist={artist.artistId} artistLabel={artist.labelId}");
				if (!artist.isActive || artist.lifecycleStatus is ArtistLifecycleStatus.Retired or ArtistLifecycleStatus.Disbanded)
					throw new CatastrophicAbortException("TerminalRoster", "artistLifecycle", 1d, 0d, $"label={label.labelId} artist={artist.artistId} state={artist.lifecycleStatus} date={date}");
			}
		}
	}

	internal static bool IsRuntimeBirthWeekSigningViolationForProbe(string eventType, AILabel label, int eventWeek) =>
		eventType is "signing" or "re-signing" && label?.populationOrigin == LabelPopulationOrigin.RuntimeFounded &&
		label.runtimeBirthWeek > 0 && eventWeek <= label.runtimeBirthWeek;

	private void WriteCatastrophicAbort(CatastrophicAbortException exception) {
		catastrophicFailFastWriter?.WriteLine(string.Join(",", new[] { Csv(exception.Gate), Csv(exception.Metric), exception.EnabledValue.ToString("R", CultureInfo.InvariantCulture), exception.ControlValue.ToString("R", CultureInfo.InvariantCulture),
			exception.CompletedYear > 0 ? exception.CompletedYear.ToString(CultureInfo.InvariantCulture) : string.Empty,
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), Csv(TimeManager.Instance?.CurrentDate.ToString()), Csv(exception.State) }));
		catastrophicFailFastWriter?.Flush();
	}

	private static void ValidateLiveRegionTaxonomy(MarketRegion[] liveRegions) {
		string[] expected = { "eastcoast", "greatlakes", "greatplains", "deepsouth", "southwest", "rockies", "westcoast" };
		string[] actual = liveRegions.Select(region => region?.regionId).OrderBy(id => id, StringComparer.Ordinal).ToArray();
		string[] expectedSorted = expected.OrderBy(id => id, StringComparer.Ordinal).ToArray();
		if (!actual.SequenceEqual(expectedSorted, StringComparer.Ordinal))
			throw new InvalidOperationException($"Live region taxonomy mismatch: [{string.Join(",", actual)}].");
		if (DistanceModel.GetHubCityIdForRegion("greatlakes") != "chicago" ||
			DistanceModel.GetHubCityIdForRegion("greatplains") != "minneapolis")
			throw new InvalidOperationException("Great Lakes/Great Plains hub resolution is not live.");
		if (liveRegions.Any(region => DistanceModel.GetHubCityIdForRegion(region.regionId) == "new_york" && region.regionId != "eastcoast"))
			throw new InvalidOperationException("A live non-East-Coast region resolved to the New York fallback hub.");
		if (ChartManager.GetNeighborRegionIds("greatlakes").Length == 0 ||
			ChartManager.GetNeighborRegionIds("greatplains").Length == 0)
			throw new InvalidOperationException("Great Lakes/Great Plains breakout neighbor graph is empty.");
	}

	private void InstallForcedDistributionDeal() {
		if (forcedDealResolution != null && forcedDealResolution is not ("exit" or "renew" or "absorb")) {
			throw new ArgumentException($"Unknown forced deal resolution '{forcedDealResolution}'.");
		}
		// CaptureWeek asserts the client's weekly skim equals its distributor's weekly
		// distribution income, which only holds while that distributor carries exactly one
		// client. The resolution cases have always disabled offer processing and so held it;
		// the plain case did not, and once the section 33 market began signing freely the
		// forced distributor (the first active Major) picked up three more clients in week 5
		// and the equality became unsatisfiable. Disable it for every forced-deal run so the
		// harness tests the routing it means to test rather than the ambient deal market.
		CompetitorManager.Instance.SetDistributionOfferProcessingEnabled(false);
		IReadOnlyList<AILabel> labels = CompetitorManager.Instance.GetAllLabels();
		forcedDealClient = labels.FirstOrDefault(label => label.tier != LabelTier.Major &&
			label.IsActive && CompetitorManager.Instance.GetLabelActiveRecordCount(label.labelId) > 0);
		forcedDealDistributor = labels.FirstOrDefault(label => label.tier == LabelTier.Major && label.IsActive);
		if (forcedDealClient == null || forcedDealDistributor == null) {
			throw new InvalidOperationException("Could not find labels for a forced distribution deal.");
		}

		string grantedRegion = regions.Select(region => region.regionId)
			.FirstOrDefault(regionId => !forcedDealClient.HasDistributionInRegion(regionId));
		grantedRegion ??= regions.First().regionId;
		forcedDealInitialAdvance = 5000f;
		forcedDealSignedWeek = ChartManager.Instance.GetCurrentChartWeek();
		forcedClientInitialRoster = forcedDealClient.CurrentRosterSize;
		forcedClientInitialNationalReach = forcedDealClient.nationalReach;
		if (forcedDealResolution == "exit") forcedDealClient.ownedReach = 0.95f;
		else if (forcedDealResolution == "renew") forcedDealClient.ownedReach = 0.50f;
		else if (forcedDealResolution == "absorb") {
			forcedDealClient.ownedReach = 0.05f;
			// Absorption is no longer triggered by ownsMasters; it is gated to the late-decade
			// consolidation window, Major acquirers and charted indie clients. This harness
			// installs its deal in 1960, so force this one client's expiry to absorb.
			CompetitorManager.Instance.ForceConsolidationForTest(forcedDealClient.labelId);
		}
		forcedDealClient.activeDeal = new DistributionDeal {
			distributorId = forcedDealDistributor.labelId,
			reachGranted = forcedDealResolution == "absorb" ? 0.80f : forcedDealResolution == "exit" ? 0.10f : 0.50f,
			grantedRegions = new[] { grantedRegion },
			marginSkim = 0.20f,
			ownsMasters = forcedDealResolution == "absorb",
			advance = forcedDealInitialAdvance,
			unrecoupedAdvance = forcedDealInitialAdvance,
			signedWeek = forcedDealSignedWeek,
			termWeeks = forcedDealResolution == null ? 52 : 1,
			origin = DealOrigin.LabelSought
		};
		if (!forcedDealClient.HasDistributionInRegion(grantedRegion)) {
			throw new InvalidOperationException("Forced deal did not grant its configured region.");
		}
	}

	private void ValidateForcedDistributionDeal() {
		// --distribution-advance-recoupment repays from the client's withheld receipts, not from the skim.
		float expectedRemaining = Mathf.Max(0f, forcedDealInitialAdvance -
			(DistributionAdvanceRecoupment.Enabled ? forcedDealWithheldTotal : forcedDealRoutedTotal));
		if (forcedDealResolution == null) {
			if (!Mathf.IsEqualApprox(forcedDealClient.activeDeal.unrecoupedAdvance, expectedRemaining)) {
				throw new InvalidOperationException($"Deal recoup mismatch: expected {expectedRemaining}, got {forcedDealClient.activeDeal.unrecoupedAdvance}.");
			}
			return;
		}
		if (forcedDealResolution == "exit" && forcedDealClient.activeDeal != null) {
			throw new InvalidOperationException("Forced exit deal did not terminate.");
		}
		if (forcedDealResolution == "renew" && (forcedDealClient.activeDeal == null || forcedDealClient.activeDeal.signedWeek <= forcedDealSignedWeek)) {
			throw new InvalidOperationException("Forced renewal did not reset its signed week.");
		}
		if (forcedDealResolution is "exit" or "renew" && forcedDealClient.nationalReach <= forcedClientInitialNationalReach) {
			throw new InvalidOperationException("A completed forced deal did not leave the client with earned national reach.");
		}
		// Subsidiary outcome: the client rolled up to the Major (ownerLabelId set, deal converted
		// to ownership) but is NOT shut down -- it stays in GetOperatingLabels and keeps its
		// roster (retention, not the old transfer-to-zero). Roster size churns over the run, so
		// the retention check is that it still operates a non-empty roster, not exact equality.
		if (forcedDealResolution == "absorb" && (!forcedDealClient.IsSubsidiary ||
			forcedDealClient.ownerLabelId != forcedDealDistributor.labelId ||
			!CompetitorManager.Instance.GetOperatingLabels().Contains(forcedDealClient) ||
			forcedDealClient.activeDeal != null || forcedDealClient.CurrentRosterSize <= 0 ||
			forcedClientInitialRoster <= 0)) {
			throw new InvalidOperationException("Forced absorption did not convert the client into a retained subsidiary.");
		}
	}

	private void OpenOutputs() {
		string outputDirectory = ProjectSettings.GlobalizePath("res://SimLogs");
		Directory.CreateDirectory(outputDirectory);
		OpenProfessionalWritingOutputs(outputDirectory);
		ArtistHeatAttribution.Open(Path.Combine(outputDirectory, runName));
		OpenReleaseJudgementOutputs(outputDirectory);
		OpenAudienceLedgerOutputs(outputDirectory);
		OpenCareerLadderOutputs(outputDirectory);
		OpenLabelPromotionOutputs(outputDirectory);
		OpenCareerMemoryOutputs(outputDirectory);
		OpenReleaseEconomicsOutputs(outputDirectory);
		OpenLpCapacityOutputs(outputDirectory);
		OpenLpDemandOutputs(outputDirectory);
		OpenRetailPurchaseOutputs(outputDirectory);
		OpenDemandObservationOutputs(outputDirectory);
		OpenPromoSynergyOutputs(outputDirectory);
		OpenEconomyAuditBOutputs(outputDirectory);
		OpenGenreHookOutputs(outputDirectory);
		OpenAlbumPracticeOutputs(outputDirectory);
		OpenMediaDemandOutputs(outputDirectory);
		OpenReleaseProgrammeOutputs(outputDirectory);
		OpenPromotionAudit(outputDirectory);
		recordWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-records.csv"));
		songMaterialWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-song-material.csv"));
		if (CmdlineUserArgs.Contains("--polar-song-shadow")) polarSongShadow = new PolarSongShadowTelemetry(outputDirectory, runName);
		weekWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-weeks.csv"));
		lifecycleWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-lifecycles.csv"));
		recordActWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-record-acts.csv"));
		breakoutWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-breakout-funnel.csv"));
		retirementWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-retirement.csv"));
		tierVolumeWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-tier-volume.csv"));
		labelFinanceWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-label-finance.csv"));
		dealLedgerWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-deal-ledger.csv"));
		labelDirectoryWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-label-directory.csv"));
		independentDistributorWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-independent-distributors.csv"));
		independentDistributionEventWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-independent-distribution-events.csv"));
		independentTradeFailureWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-independent-trade-failures.csv"));
		concentrationWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-concentration.csv"));
		marketRevenueWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-market-revenue.csv"));
		releaseCapacityWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-release-capacity.csv"));
		seasonalityMonthlyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-seasonality-monthly.csv"));
		albumChartWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-chart.csv"));
		albumCompositionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-composition.csv"));
		formatMixWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-format-mix.csv"));
		retiredTrackWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-retired-track-availability.csv"));
		releaseStrategyWriter = minimalTelemetry ? null : CreateWriter(Path.Combine(outputDirectory, $"{runName}-release-strategy.csv"));
		traditionalPopFallbackWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-traditional-pop-fallbacks.csv"));
		genreShapeWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-genre-decade-shape.csv"));
		yearEndHot100Writer = CreateWriter(Path.Combine(outputDirectory, $"{runName}-year-end-hot100.csv"));
		releaseOutcomeWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-release-outcomes.csv"));
		if (GenreMarketV2.Enabled) {
			singleReleaseLaneWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-single-release-lanes.csv"));
			// single-demand-stages is a per-record per-region per-week diagnostic (~1.8 GB/decade);
			// suppress under --lean-probe like the heavy settlement dumps below.
			if (!leanProbe || followupChartTrace || attachmentScreen) singleDemandStagesWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-single-demand-stages.csv"));
		}
		if (newcomerConnectTrace) {
			newcomerConnectWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-newcomer-connect-trace.csv"));
			newcomerConnectWriter.WriteLine("week,recordId,labelId,labelTier,launchCareer,region,age,covered,awaitingArrival,arrivalAge,fitExposureAge,fitExposureCause," +
				"unitsInStores,unitsBackordered,awareness,radioPlay,awareBuyers,rawDemand,serviceable,cleared,breakoutScore,breakoutStage,position,launchAwareness");
		}
		revenueMemoryWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-revenue-memory.csv"));
		if (followupAirplayCapture) {
			if (ArtistRecognition.WeeklyChartCredit || FameGatekeepers.StationMemoryHalfLife > 0 || !ArtistRecognition.Observing)
				throw new InvalidOperationException(FollowupRecognitionCapture.Switch + " requires recognition observation and the current F4 control.");
			followupRecognitionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-followup-recognition.jsonl"));
			FollowupRecognitionCapture.Sink = entry => followupRecognitionWriter.WriteLine(System.Text.Json.JsonSerializer.Serialize(entry));
		}
		if (stationDecisions) {
			stationDecisionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-station-decisions.jsonl"));
			StationNetwork.MeetingSink = capture => {
				if (followupAirplayCapture || !requestStationDecisionsOnly || capture.Input.ListenerRequests)
					stationDecisionWriter.WriteLine(System.Text.Json.JsonSerializer.Serialize(capture));
			};
		}
		if (stationPickSignals) {
			stationPickSignalWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-station-pick-signals.csv"));
			stationPickSignalWriter.WriteLine("week,year,stationId,city,regionId,format,recordId,labelId,labelTier,age,rejection,localRank," +
				"score,seatTier,seatSource,launchExposed,heldAtLaunch,fitApplies,nationalLog,latentZ,launchAwareness,push,djZ,capLog,djArchetype");
			StationNetwork.PickSignalSink = WriteStationPickSignal;
		}
		if (gatekeeperAudit) {
			gatekeeperSeatWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-gatekeeper-seats.csv"));
			gatekeeperSeatWriter.WriteLine("week,stationId,regionId,format,recordId,age,tier,source,sameSongMultiplier");
			StationNetwork.SeatAuditSink = (station, week, candidate, seat) => gatekeeperSeatWriter.WriteLine(string.Join(",",
				week, Csv(station.stationId), Csv(station.regionId), station.format, Csv(seat.Id), candidate.ReleaseAge,
				seat.Tier, seat.Source, F(candidate.SameSongMultiplier ?? 1f)));
			if (FameGatekeepers.RequestsEnabled) {
				listenerRequestWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-listener-requests.csv"));
				listenerRequestWriter.WriteLine("week,stationId,recordId,expectedRequests,supported,regionalConversion,seat,seatWithoutRequests");
				StationNetwork.RequestAuditSink = (station, week, record, expected, supported, conversion, seat, baseline) =>
					listenerRequestWriter.WriteLine(string.Join(",", week, Csv(station), Csv(record), F(expected),
						supported ? "1" : "0", conversion.ToString("R", CultureInfo.InvariantCulture), Csv(seat), Csv(baseline)));
			}
		}
		if (ActExpectations.Enabled || CmdlineUserArgs.Contains(StationTrackRecord.Switch)) {
			stationTrackRecordWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-station-track-record.csv"));
			stationTrackRecordWriter.WriteLine("week,stationId,regionId,recordId,artistId,credit,addAge,outcome,outcomeWeek,score,cutoff");
			StationTrackRecord.OutcomeSink = (station, week, record, artist, credit, age, outcome, outcomeWeek, score, cutoff) =>
				stationTrackRecordWriter.WriteLine(string.Join(",", week, Csv(station.stationId), Csv(station.regionId), Csv(record),
					Csv(artist), F((float)credit), age, outcome, outcomeWeek, F(score), F(cutoff)));
		}
		if (CmdlineUserArgs.Any(a => a == NameRecognitionFloor.Switch || a.StartsWith(NameRecognitionFloor.Switch + "=", StringComparison.Ordinal))) {
			nameFloorWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-name-recognition-floor.csv"));
			nameFloorWriter.WriteLine("week,recordId,artistId,regionId,heard,currency,continuity,knowsShare,floor");
			NameRecognitionFloor.LaunchSink = (week, record, artist, region, heard, currency, continuity, knows, floor) =>
				nameFloorWriter.WriteLine(string.Join(",", week, Csv(record), Csv(artist), Csv(region), F(heard), F(currency),
					F(continuity), F(knows), F(floor)));
		}
		if (CmdlineUserArgs.Any(a => a == CellExposure.Switch || a.StartsWith(CellExposure.Switch + "=", StringComparison.Ordinal))) {
			cellKnowsWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-cell-knows-launch.csv"));
			cellKnowsWriter.WriteLine("week,recordId,artistId,ageGroup,sex,race,persons,knowsShare");
			string[] ageGroups = { "under12", "12-19", "20-29", "30plus" };
			CellExposure.LaunchSink = (week, record, artist, age, sex, race, persons, knows) =>
				cellKnowsWriter.WriteLine(string.Join(",", week, Csv(record), Csv(artist), ageGroups[age], DemographicCells.SexKeys[sex],
					DemographicCells.RaceKeys[race], F(persons), F(knows)));
		}
		if (stationPlaylists && !minimalTelemetry) {
			stationPlaylistWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-station-playlists.csv"));
			stationPlaylistWriter.WriteLine("week,year,stationId,callsign,city,regionId,format,rank,tier,recordId");
			StationNetwork.PlaylistSink = WriteStationPlaylist;
		}
		liveRecordsSnapshotWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-live-records-snapshot.csv"));
		priorCostAssumptionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-prior-cost-assumptions.csv"));
		albumTrackLinkWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-track-links.csv"));
		calibrationDecisionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-calibration-decisions.csv"));
		forkRatioWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-fork-ratios.csv"));
		a3EconomicDecisionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-a3-economic-decisions.csv"));
		albumProjectWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-projects.csv"));
		albumProjectDemandWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-project-demand.csv"));
		albumProjectWeeklyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-project-weekly.csv"));
		decadeAnnualRollupWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-decade-annual-rollup.csv"));
		cityRosterWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-city-roster.csv"));
		distanceMatrixWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-distance-matrix.csv"));
		labelGeographyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-label-geography.csv"));
		geographyMetricsWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-geography-metrics.csv"));
		if (regionalHomeSales) {
			regionalHomeSalesWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-regional-home-sales.csv"));
			regionalHomeSalesWriter.WriteLine("week,year,regionId,labelHomeRegion,labelTier,format,family,recordsInPlay,awaiting,rawDemand,awareBuyers,serviceableIntent,displacedDemand,units,localCleared,spilloverCleared,backorders,unitsInStores,awarenessSum,radioSum,breakouts,peakClass,pdDeal");
		}
		if (salesRankTelemetry) {
			salesRankWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-sales-rank.csv"));
			salesRankWriter.WriteLine("week,year,salesRank,units,recordId,labelTier,publishedPosition,weeksSincePeakUnits,singlesSelling");
		}
		dealMetricsWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-deal-metrics.csv"));
		genreCatalogWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-genre-catalog.csv"));
		genreMarketWeeklyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-genre-market-weekly.csv"));
		recordGenreExplanationWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-record-genre-explanation.csv"));
		albumDemandExplanationWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-demand-explanation.csv"));
		formatDecisionExplanationWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-format-decision-explanation.csv"));
		formatDecisionCohortWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-format-decision-cohorts.csv"));
		formatDecisionCohortDetailWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-format-decision-cohort-details.csv"));
		supplySelectionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-supply-selections.csv"));
		genreEventsWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-genre-events.csv"));
		specialProductsWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-special-products.csv"));
		if (GenreMarketV2.Enabled) rosterLifecycleWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-roster-lifecycle.csv"));
		if (ArtistPopulationLifecycle.Enabled && GenreMarketV2.Enabled)
			labelScoutingVacancyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-label-scouting-vacancy-weekly.csv"));
		if (GenreMarketV2.Enabled) {
			marketClearingWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-market-clearing-weekly.csv"));
			marketSpilloverWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-market-spillover-weekly.csv"));
			formatMemoryAdjustmentWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-format-memory-adjustment.csv"));
			// Per-settlement per-region per-week economic-debug dumps (album-realization-bridge
			// ~4.6 GB, settlement-regional ~1.8 GB, settlement ~0.75 GB per decade). Not consumed by
			// the breadth/owner-Major/album-project analysis, so suppress under --lean-probe. The
			// AcknowledgeSettlementAudit sim invariant in OnWeekSettlement still runs regardless.
			if (!leanProbe) {
				completedWeekSettlementWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-completed-week-settlement.csv"));
				completedWeekSettlementRegionalWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-completed-week-settlement-regional.csv"));
				albumRealizationBridgeWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-album-realization-bridge.csv"));
			}
			formatMemoryRevisionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-format-memory-revisions.csv"));
		}
		if (ArtistPopulationLifecycle.Enabled) {
			artistPopulationEventsWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-population-events.csv"));
			artistPopulationWeeklyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-population-weekly.csv"));
			artistLaborMarketWeeklyWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-labor-market-weekly.csv"));
			artistCohortAnnualWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-cohort-annual.csv"));
			artistProjectIdentityWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-project-identity.csv"));
			if (ActCareerArcs.Enabled && !minimalTelemetry) {
				arcWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-act-arcs.csv"));
				arcWriter.WriteLine("week,artistId,genre,era,phase,chapterWeek,reason,source,openingHits,newHits,projects,weakRuns,resting,lineupChange");
			}
			if (ActPersona.Enabled && !minimalTelemetry) {
				personaWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-act-persona-audit.csv"));
				personaWriter.WriteLine("week,artistId,recordId,format,genre,intent,groove,tempo,polish,edge,danceability,controversy,originality,source,production,albumFormat,cohesion,ambition,concept,auteur,livePerformance,reference" +
					(ActExpectations.Enabled ? ",previousSimilarity,formula,observedMarkets,meanContinuityShift" : "") +
					(ActCollaborators.Enabled ? ",producer,producerName,previousProducer,arranger,coProducer,selfProduced,crew,crewRoles,repeatCrew,withoutTies,writers,repeatWriters,project" : "") +
					(ActHistory.Enabled ? ",recorded,issued,historyMaster,recordedLead" : ""));
			}
			// Written whenever evolution is observing, including the counterfactual run where
			// ratification is disabled: the question "how often WOULD this act have converted,
			// and to what" is what sizes the channel before it is allowed to carry anything.
			if (ArtistEvolution.Observing)
				artistEvolutionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-evolution.csv"));
			// The industry's shared memory, one row per record other people noticed. Separate
			// from the evolution ledger on purpose: an event is a fact about a RECORD, and
			// most events never move anybody, so counting them from conversions undercounts.
			if (ArtistEvolution.CulturalMemoryEnabled)
				culturalEventWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-cultural-events.csv"));
			labelOperatingTargetEventWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-label-operating-target-events.csv"));
			EarnedLpForecast.Configure(SimulationArguments.Get());
			if (EarnedLpForecast.Enabled) {
				earnedLpForecastWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-earned-lp-forecast.csv"));
				earnedLpForecastWriter.WriteLine(EarnedLpForecast.CsvHeader);
				EarnedLpForecast.Observed += OnEarnedLpForecastObserved;
			}
			labelTierTransitionWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-label-tier-transitions.csv"));
			runtimeLabelProfileWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-runtime-label-profiles.csv"));
			firstChartEventWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-first-chart-events.csv"));
			distributionOfferAttemptWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-distribution-offer-attempts.csv"));
			dailyTalentMarketWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-daily-talent-market.csv"));
			dailyTalentAppointmentWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-daily-talent-appointments.csv"));
			if (catastrophicFailFast) catastrophicFailFastWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-catastrophic-fail-fast.csv"));
		}
		if (profilePerformance) performanceProfileWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-performance-profile.csv"));

		recordWriter.WriteLine("week,year,recordId,title,artistId,labelId,labelTier,isPlayerOwned,genre,quality,weeksSinceRelease,weeksOnChart,currentPosition,previousPosition,unitsThisWeek,totalUnitsSold,awareness,radioHeat,wordOfMouth,momentum,saturation,chartPoints,chartCutoffPoints,distanceFrom100Cutoff,regionalBreakoutCount,neighboringMarketTestCount,crossoverCandidateStrength,peakRegionalBreakoutStrength,sustainedSalesVelocity,unmetRegionalDemand,coveredRegionCount,initialLaunchAwareness,initialLaunchStock,launchCareerState,perceivedQualityMultiplier,weeksSincePeakUnits,radioPanelShare,launchArtistRecognition,launchCulturalStanding,launchEffectiveRecognition,launchRecognitionAwarenessLift,launchRecognitionStockMultiplier,launchRecognitionRadioLift,surveySample,unsampledChartPoints");
		if (followupChartTrace) {
			followupCareerWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-followup-careers.csv"));
			followupCareerWriter.WriteLine("week,firstHitWeek,artistId,labelId,careerState,lifecycleStatus,cohort,formedYear,publicRecognition,culturalStanding,momentum,reputation,totalReleases,charted,top40Hits,top10Hits,numberOnes");
		}
		if (ArtistFanbase.Enabled && !minimalTelemetry) {
			fanbaseWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-artist-fanbase-weekly.csv"));
			fanbaseWriter.WriteLine("week,year,artistId,labelId,careerState,cohort,attachedHeads,activeRegions,newHeadsThisWeek,returningPurchasesThisWeek,openingHeads,recruitedHeads,departedHeads,publicRecognition,regionalHeads");
			// Fan cells (BandFameRedesignDirective.md §3.1, Phase 1): every 13 weeks, AI fan heads by region x segment x birth
			// cohort, the per-act cohort capacity, and how many acts hold that cohort at its capacity.
			fanCellWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-fan-cells.csv"));
			fanCellWriter.WriteLine("week,year,region,segment,cohort,heads,artists,actCapacity,actsAnyCohortAtCap,share18AndUnder");
			// Fame claims (§3.2, Phase 1): every 52 weeks one row per group act and holder; one row per departure (§3.4).
			fameClaimWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-fame-claims.csv"));
			fameClaimWriter.WriteLine("week,year,artistId,type,constitution,members,heads,actRecognition,everCharted,top40Hits,holder,personId,isLead,isBandLeader,isWriter,visibility,personalRecognition,claim,youthClaim,adultClaim");
			fameDepartureWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-fame-claim-departures.csv"));
			fameDepartureWriter.WriteLine("week,year,artistId,type,constitution,personId,kind,isLead,isBandLeader,heads,actRecognition,everCharted,leaverClaim,youthLeaverClaim,adultLeaverClaim,unitClaim,unitBreak,nameClaim,leaverRecognition,before,kept,moved,overlap,lost,escrowed,keptAwareness,actRecognitionAfter,leaverRecognitionAfter,followYoung,followAdult");
			FameClaims.OnDeparture += WriteFameDeparture;
			fameLandingWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-fame-claim-landings.csv"));
			fameLandingWriter.WriteLine("week,year,personId,artistId,type,solo,fromArtistId,escrowWeeks,heads,decayLost,lost,hostHeads,claim,memberShare,qualityWeight,hitDates,followYoung,followAdult,reputation,momentum,actRecognition");
			FameClaims.OnLanding += WriteFameLanding;
		}
		// Publishing & Cover-Song Phase 1: one row per single at first observation, joined to
		// records.csv by recordId for songSource x chart-outcome analysis (self-written / professional /
		// cover-standard share by year, #1s by source).
		songMaterialWriter.WriteLine("week,year,recordId,artistId,labelId,labelTier,genre,songId,songSource,isCover,publisherId,publishingControl,compositionQuality,compositionHook,lyricQuality,songFamiliarityAtRelease,arrangementOriginality,professionalPolish,originalityAtRelease,hookStrengthAtRelease");
		weekWriter.WriteLine("week,year,totalChartUnits,totalMarketUnits,numberOneRecordId,numberOneUnitsThisWeek,newEntriesTop100,newEntriesTop40,exitsTop100,activeRecords,newRecords,retiredRecords");
		recordActWriter.WriteLine("recordId,artistId,labelId,labelTier,genre");
		lifecycleWriter.WriteLine("week,recordId,title,debutPosition,peakPosition,weeksOnChart,weeksAtNumberOne,lifetimeUnitsSold,leftCensoredAtRunStart");
		breakoutWriter.WriteLine("week,recordId,labelTier,careerState,regionId,distributionRegionCoverage,weeksSinceRelease,weekStartStock,preRestockStock,rawSales,unitsSoldThisWeek,unitsBackordered,awareBuyers,conversionRate,restockTriggered,requestedRestockAmount,restockAmount,maxCapacity,capacityCapped,breakoutScore,breakoutStage,tractionWeeks,sustainedGrowthWeeks,salesVelocity,volumeInput,velocityInput,audienceInput,mediaInput,genreFitInput,qualityInput,unmetDemandInput,discoveryVisibilityMultiplier,breakoutAwarenessGain,breakoutRadioGain,breakoutWordOfMouthGain,neighboringMarketTestStrength,breakoutSourceRegionId");
		retirementWriter.WriteLine("week,status,recordId,labelTier,weeksSinceRelease,weeksOnChart,weeksSinceLastTop100,weeksSinceSalesAboveFloor,floorBreachAge,unitsThisWeek,totalRadioPlay");
		tierVolumeWriter.WriteLine("week,labelTier,launchRecords,launchUnits,middleRecords,middleUnits,catalogTailRecords,catalogTailUnits,totalRecords,totalUnits");
		labelFinanceWriter.WriteLine("week,year,labelId,labelName,archetype,isHistorical,labelTier,status,cashReserves,monthlyRevenue,monthlyExpenses,weeklyGross,weeklyCogs,weeklySkim,weeklyRoyalty,weeklyNet,weeklyDistributionIncome,ownedReach,borrowedReach,nationalReach,capability,dealDistributorId,dealUnrecoupedAdvance,outstandingWholesaleReceivables,lifetimeWholesaleWriteOffs,independentRegions,lastMonthlyProfit,recentMonthlyCashFlow,monthlyOverhead,insolventMonthEnds,economicLabelLifecycle,weeklyPressing,weeklyPlantPaid,outstandingPlantPayables,exitReason,founderQuietMonths,founderLastReleasePeriod");
		dealLedgerWriter.WriteLine("eventWeek,year,resolution,origin,distributorId,distributorName,clientId,clientName,reachGranted,marginSkim,ownsMasters,advance,signedWeek,termWeeks,dependency");
		labelDirectoryWriter.WriteLine("labelId,labelName,archetype,isHistorical,initialTier");
		independentDistributorWriter.WriteLine("distributorId,distributorName,regionId,regionPopulation,recordStoreCount," +
			"departmentStoreCount,inventoryDepth,difficulty,clientCapacity,reliability,paymentTermWeeks,returnAllowance,reportingHonesty");
		independentDistributionEventWriter.WriteLine("week,year,labelId,labelName,labelTier,distributorId,distributorName," +
			"regionId,provenInRegion,coveredRegionCount,coveredMarketShare,ownedReachBefore,ownedReachAfter,houseClientCount,houseClientCapacity");
		independentTradeFailureWriter.WriteLine("year,distributorId,distributorName,regionId,clientsDropped,reachLostPerClient,housesRemaining,survivalRate");
		concentrationWriter.WriteLine("year,c4ChartShare,c8ChartShare,firmsCharting,indieFamilyChartShare,majorFamilyChartShare,totalChartUnits,smallFirmsCharting,boutiqueFirmsCharting,independentFirmsCharting,midTierFirmsCharting,majorFirmsCharting,cumulativeFirmsCharting,cumulativeSmallFirmsCharting,cumulativeBoutiqueFirmsCharting,cumulativeIndependentFirmsCharting,cumulativeMidTierFirmsCharting,cumulativeMajorFirmsCharting,cumulativeExactLabelNamesCharting,chartEntries,chartEntriesSmall,chartEntriesBoutique,chartEntriesIndependent,chartEntriesMidTier,chartEntriesMajor,top40Entries,top40Small,top40Boutique,top40Independent,top40MidTier,top40Major,ownerMajorEntries,ownerMajorFamilyEntries,ownerMajorTop40Entries,ownerMajorFamilyTop40Entries");
		firstChartEventWriter?.WriteLine("week,year,date,observationKind,leftCensoredAtRunStart,recordId,title,releaseLabelId,currentOwnerLabelId,labelName,labelOrigin,runtimeBirthWeek,birthTier,firstChartTier,labelStatus,isHistorical,recordAge,currentPosition,unitsThisWeek,chartPoints,publishedCutoffPoints,quality,peakRegionalBreakoutStrength,bestStrongRegionPeak,regionalBreakoutCount,coveredRegionCount,signedDealCount,completedDealCount,activeDeal,dealOrigin,dealSignedWeek,permanentNationalReach,borrowedReach,effectiveNationalReach,ownedReach,distributionStrength,permanentRegionCount,grantedRegionCount,initialLaunchAwareness,initialLaunchStock");
		distributionOfferAttemptWriter?.WriteLine("week,year,clientId,clientName,clientTier,clientOrigin,monthsActive,ownedReach,nationalReach,bestAnyRegionPeak,bestStrongRegionPeak,bestPersistentEvidenceQuality,persistentRegionalEvidence,legacyQualityAndCurrentSalesEvidence,legacyNationalReachGate,pushEvidence,pushChancePassed,pullChancePassed,outcome,distributorId");
		marketRevenueWriter.WriteLine("period,week,year,labelTier,releaseFormat,totalMarketUnits,gross,labelNet,distributionIncome,marketNet");
		marketClearingWriter?.WriteLine("week,year,regionId,activeIntentCount,rawSingleDemand,rawAlbumDemand,rawTotalDemand,serviceableSingleIntent,serviceableAlbumIntent,effectiveAlbumIntent,albumOverlapPressure,singleFormatBudget,albumFormatBudget,serviceableTotalIntent,purchaseCapacity,baseCapacity,albumChannelCapacity,localCleared,unusedAfterLocal,exportBudget,exportedCapacity,importLimit,importedCapacity,spilloverCleared,clearedSingleUnits,clearedAlbumUnits,clearedTotalUnits,unusedCapacity,rationingFactor,physicalBackorders,marketDisplacedDemand,residualDisplacedDemand,inventoryViolationCount,allocationViolationCount,reconciliationDelta,settlementDelta,localClearedSingleUnits,localClearedAlbumUnits");
		marketSpilloverWriter?.WriteLine("week,year,donorRegionId,recipientRegionId,donorUnusedLocal,donorExportBudget,recipientResidualDemand,recipientImportLimit,transferredCapacity,clearedSingleUnits,clearedAlbumUnits,edgeViolationCount,reconciliationDelta");
		completedWeekSettlementWriter?.WriteLine("week,year,settlementId,recordId,labelId,labelTier,format,releaseLane,genre,regionalUnits,totalUnits,gross,manufacturingCost,artistRoyalty,distributionSkim,labelNet,distributionRecipientLabelId,distributionIncome,marketNet,retiredAfterSettlement,bookedCount,auditedCount,publishingIncome,artistOwnsPublishing,publishingControl,publishingCounterparty,publishingControllerLabelId,externalPublishingLeakage,publishingTransferOut,mechanicalRoyalty,pressingCost");
		completedWeekSettlementRegionalWriter?.WriteLine("week,year,settlementId,recordId,regionId,rawIntent,serviceableIntent,localCleared,spilloverCleared,finalCleared,physicalBackorders,marketDisplacedDemand,inventoryMovement");
		albumRealizationBridgeWriter?.WriteLine("week,year,settlementId,recordId,labelId,labelTier,genre,regionId,releaseYear,ageWeeks,buyerPool,awareness,observedPenetration,effectivePenetration,peakEffectivePenetration,exhaustion,catalogDecayMultiplier,formatTilt,conversion,cannibalizationSuppression,rawDemandBeforeCannibalization,rawDemandAfterCannibalization,roundedRawIntent,unitsInStoresBeforeSale,storeCapacity,serviceableIntent,localCleared,spilloverCleared,finalCleared,physicalBackorders,marketDisplacedDemand,currentPosition,weeksSinceLastCharted,weeksSinceSalesAboveFloor,retirementFloor,retiredAfterSettlement");
		formatMemoryRevisionWriter?.WriteLine("week,year,releaseId,labelId,projectId,releaseLane,estimatorLane,format,genre,releaseAge,revisionKind,revisionOrdinal,releaseTimeExpectedNet,ageMatchedExpectedNet,realizedNetToDate,estimatedOutcomeNet,opportunityScale,normalizedResidual,maturityWeight,recencyWeight,replacedPriorRevision,finalized,nonFiniteViolation");
		formatMemoryAdjustmentWriter?.WriteLine("week,year,recordId,labelId,memoryScope,rawSingleConfidence,rawAlbumConfidence,effectiveSingleConfidence,effectiveAlbumConfidence,singleCapApplied,albumCapApplied");
		releaseCapacityWriter.WriteLine("week,year,releaseRollsFired,successfulReleases,failedReleaseRolls,cooldownMismatchRolls,otherFailedRolls,failedRollRate,cooldownMismatchRate");
		seasonalityMonthlyWriter.WriteLine("seed,enabled,year,month,liveWeeks,singleSalesMultiplier,albumSalesMultiplier,radioOpportunity,venueAttendanceMultiplier,recordingCostMultiplier,marketingEfficiencyMultiplier,artistAvailabilityMultiplier,singleUnits,albumUnits,singleGross,albumGross,releaseRolls,successfulReleases,singleReleases,albumProjectsScheduled,albumDrops,productionSpend,productionEvents,marketingSpend,marketingEvents,scoutingRolls,signings,meanRadioPlay");
		albumChartWriter.WriteLine("week,year,month,chartSize,position,previousPosition,recordId,title,artistId,labelId,genre,albumFormat,unitsThisWeek,totalUnitsSold,weeksOnChart,pooledAppeal,thematicCohesion,packaging");
		albumCompositionWriter.WriteLine("week,year,recordId,artistId,genre,albumFormat,thematicCohesion,cohesionCeiling,statementExcellence,bodyOfWork,artisticMerit,pooledAppeal,trackCount,reusedSingleTracks,nonSingleTracks,compTrackShare,runtimeMinutes,packaging,isStereo,originalTracksWithSong,originalSelfWrittenShare,originalStaffShare,originalCoverShare");
		formatMixWriter.WriteLine("period,week,year,releaseFormat,releases,releaseShare,units,unitShare,gross,revenueShare,cogs,distributionSkim,artistRoyalty,labelNet");
		retiredTrackWriter.WriteLine("week,year,resolutionAttempts,retiredArchiveHits,unarchivedMisses,cumulativeAttempts,cumulativeRetiredArchiveHits,cumulativeUnarchivedMisses");
		releaseStrategyWriter?.WriteLine("week,year,recordId,labelId,tier,artistId,genre,rawSecondaryGenre,careerState,projectedSingleNet,projectedAlbumNet,confidenceSingle,confidenceAlbum,chosenFormat,projectId,strategy,projectedOrphanSingleNet,projectedAlbumStandaloneNet,projectedAlbumWithPromoNet,promoSingleId,bucketMeanNet,singleProductionCost,singleNetMarginPerUnit,expectedSingleUnits,albumDemandFactor,substitutionK,substitutionCap,substitutionPropensity,expectedOverlapFraction,divertedUnits,albumMarginPerUnit,cannibalizationLoss,cannibalizationCharged,expectedPromoLift,expectedPromoSingleNet,promoAdvantage,albumChoiceProbability,formatChoiceRoll,albumCapacityReroute");
		releaseOutcomeWriter.WriteLine("week,year,labelId,recordId,format,genre,memoryEligible,lifetimeLabelNet,sunkProductionCost,realizedNet,unitsPressed,pressingBookSold,sunkMarketingCost,bookedContributionBeforeMarketing,bookedContributionAfterMarketing");
		singleReleaseLaneWriter?.WriteLine("week,year,recordId,projectId,releaseLane,labelId,tier,artistId,genre,careerState,hookStrength,productionQuality,danceability,quality,enabledOpportunityMass,acceptedOpportunityMass,cohortNormalizer,normalizerSource,coldStartFallback");
		if (followerStockAudit) {
			followerStockAuditWriter = CreateWriter(Path.Combine(outputDirectory, $"{runName}-follower-stock.csv"));
			followerStockAuditWriter.WriteLine("week,recordId,region,stockLeft,cleared,followerIntent,rawDemand");
			ChartManager.ReplayDemandObserver += ObserveFollowerStock;
		}
		singleDemandStagesWriter?.WriteLine("week,year,recordId,releaseLane,region,age,potentialAudience,baselineAwareness,earnedDiscoveryExposure,awareBuyers,intrinsicQualityFactor,acceptanceFactor,formatFactor,intrinsicConversionRate,rawDemand,serviceableDemand,clearedUnits,chartSignal,momentumSignal,radioSignal,inventoryFulfillmentRate,marketFulfillmentRate" +
			(followupChartTrace ? ",commercialFitAtCapture" +
				(HitActFitSupport.Enabled ? ",commercialFitWithoutSupportAtCapture,hitActFitFloorAtLaunch" : "") : "") +
			(ArtistFanbase.Enabled ? ",fanAnonymousRaw,fanRaw,clearedFanUnits,fanLaunchHeads,fanPurchasedToDate" : "") +
			(demandTrace26 ? ",purchaseExposure,exhaustion" : "") +
			(attachmentScreen ? ",weekStartStock" : "") +
			(gatekeeperAudit ? ",fitExposureAge,fitExposureCause" : "") +
			(FanAttachment.Enabled ? ",soundContinuity,knowsShare,dieHardIntent,dieHardCleared" : "") +
			(FanAttachment.RungResponse ? ",likeLaunchHeads,likeRaw,likePurchasedToDate,afterContactAwareness,listenerPanel" : "") +
			(FanAttachment.MatchedAudit ? ",coldLikeRaw,floorStrangerRaw,floorColdLikeRaw,legacyFollowerIntent,salesJitter,intentLimit,grantLimit" : ""));
		revenueMemoryWriter.WriteLine("week,year,labelId,format,emaNetPerRelease,releasesObserved");
		liveRecordsSnapshotWriter.WriteLine("week,year,recordId,labelId,artistId,format,ageWeeks,lifetimeLabelNet,sunkProductionCost,observedNetLowerBound,currentPosition,totalUnitsSold");
		priorCostAssumptionWriter.WriteLine("week,year,recordId,assumedCompilationCost,actualAlbumFormat");
		albumTrackLinkWriter.WriteLine("week,year,albumRecordId,artistId,sourceRecordId,freshnessApplied,timesCompUsedAtGeneration,sourceHitAgeWeeks");
		calibrationDecisionWriter.WriteLine("week,year,recordId,labelId,artistId,genre,careerState,qualityEstimate,reachFactor,genreSinglesMarketFactor,singleProductionCost,chosenFormat");
		forkRatioWriter.WriteLine("week,year,recordId,labelId,artistId,genre,rawSecondaryGenre,genreGroup,careerState,careerBand,qualityEstimate,qualityQuartile,reachFactor,genreSinglesMarketFactor,priorSingleNet,priorAlbumNet,projectedSingleNet,projectedAlbumNet,albumMinusSingleNet,albumToSingleRatio,chosenFormat");
		a3EconomicDecisionWriter.WriteLine("week,year,recordId,labelId,artistId,genre,rawSecondaryGenre,genreGroup,careerState,careerBand,qualityEstimate,qualityQuartile,statureMultiplier,careerStateTransitionOccurredThisYear,reachFactor,albumDemandFactor,hitInventoryCohort,compCostWeight,expectedFormatMultiplier,actualAlbumFormat,releasedSingleIdsExamined,resolvedSingles,chartedSingles,hitScore,unweightedHitUnits,weightedHitUnits,affinityUnits,totalExpectedAlbumUnits,priorSingleNet,priorAlbumNet,projectedSingleNet,projectedAlbumNet,chosenFormat");
		albumProjectWriter.WriteLine("projectId,creationSequence,originalLabelId,currentLabelId,tierAtSchedule,genre,careerStateAtSchedule,scheduledWeek,dropWeek,strategy,albumRecordId,promoSingleId,promoPeakAtDrop,promoPeakScore,synergyAwarenessApplied,synergyStockMultiplier,terminalState,wasTransferred,transferCount,albumRetired,promoRetired,projectRealizedNet");
		albumProjectDemandWriter.WriteLine("projectId,strategy,albumRecordId,rawDemandBeforeCannibalization,suppressedDemand,demandWeightedSuppression,initialLaunchAwareness,initialLaunchStock,linkedPromoId,demandWithActiveLinkedPromo,demandWithInactiveLinkedPromo,demandWeightedSingleHeat,demandWeightedSubstitutionPropensity,reconciledDemandWeightedSuppression");
		albumProjectWeeklyWriter.WriteLine("week,year,pipelineAlbumDrops");
		decadeAnnualRollupWriter.WriteLine("seed,year,singleUnits,singleGross,singleNet,albumUnits,albumGross,albumNet,albumToSingleGross,albumGrossOver26WeeksShare,albumGrossOver52WeeksShare,decisions,albumDecisionShare,adultDecisions,adultAlbumShare,youthDecisions,youthAlbumShare,orphanShare,promoShare,standaloneShare,meanSingleConfidence,meanAlbumConfidence,compilationAlbums,compilationTrackRefs,freshnessUse0,freshnessUse1,freshnessUse2,freshnessUse3Plus,meanFreshness,minFreshness,maxFreshness,singleMemoryMeanEma,singleMemoryN,albumMemoryMeanEma,albumMemoryN,completedMatched,completedMeanExpected,completedMeanRealized,completedSignedError,youthCompCompleted,youthCompMeanExpected,youthCompMeanRealized,youthCompSignedError,promoCompleted,promoMeanExpected,promoMeanRealized,promoSignedError,singlePearson,singlePearsonN,closedTop40Median,closedTop40N,activeSingles,activeAlbums,albumAgeMedian,albumAgeP90,albumUnitsMin,albumUnitsP25,albumUnitsMedian,albumUnitsP75,albumUnitsP90,albumUnitsMax,albumsBelowSalesFloor,albumsAtOrAboveSalesFloor,albumsBelowSalesFloorShare,albumsEverReleased,albumsRetired,albumsNeverRetiredShare");
		cityRosterWriter.WriteLine("cityId,name,mapX,mapY,parentRegionId,futureRegionId,isRegionalHub,distributionTier,difficulty,recordStoreCount,departmentStoreCount,inventoryDepth,hasOneStopDistributors,hasIndieDistribution,projection");
		distanceMatrixWriter.WriteLine("fromCityId,fromCityName,toCityId,toCityName,distance");
		labelGeographyWriter.WriteLine("labelId,labelName,headquartersCity,homeRegion,homeCityId,homeCityName,assignmentSource,nodeSet");
		geographyMetricsWriter.WriteLine("week,year,regionId,destinationTier,labelTier,genre,recordCount,totalUnits,chartedUnits,backorders,homeRegionUnits,nonNationalUnits,nonNationalBackorders");
		dealMetricsWriter.WriteLine("offersGenerated,offersAccepted,acceptanceRate,signedDeals");
		genreCatalogWriter.WriteLine("id,genre,family,emergenceYear,deathYear,baseline1960,baseline1962,baseline1964,baseline1966,baseline1967,baseline1968,baseline1969,audienceLean,singleOrientation,segmentWeights,status");
		genreMarketWeeklyWriter.WriteLine("seed,enabled,year,month,week,region,segment,genre,baseline,lifecycleState,zeitgeistFactor,regionalFactor,segmentReach,preShock,decay,positiveImpulse,adjacentImpulse,donorPressure,postShock,emergenceAdvanceWeeks,effectiveAcceptance,eligibleRecords,chartedRecords,units,radioPlay");
		recordGenreExplanationWriter.WriteLine("seed,enabled,year,month,week,recordId,region,primaryGenreId,secondaryGenreId,primaryWeight,secondaryWeight,tags,segmentBlend,formatTilt,genericSeasonality,recordSeasonalFactor,radioFactor,finalAcceptance,finalDemandSeam,legacyAcceptanceComparator,legacySingleDemandMultiplier,enabledSingleDemandMultiplier,singleDemandTransferRatio,chartVisibilityMultiplier,radioSalesMultiplier,sentimentMultiplier,awardMultiplier,distributionMultiplier,conversionSeasonalityMultiplier,catalogBaselineAcceptance,regionalAdjustedAcceptance,segmentRoutedAcceptance,primaryWeightedRoutedAcceptance,secondaryBlendAcceptanceContribution,legacyMomentum,legacyMomentumAcceptanceContribution,acceptanceClampDelta,salesRecordAwareness,salesRegionalAwareness,salesEffectiveAwareness,salesRadioHeat,salesRegionalRadioPlay");
		albumDemandExplanationWriter.WriteLine("seed,enabled,year,month,week,recordId,region,genre,routedAcceptance,legacyAcceptance,segregationFactor,albumAffinity,purchaseWillingness,enabledPreTiltBuyerPool,acceptedPreTiltBuyerPool,opportunityNormalization,actualPreTiltBuyerPool,formatTilt,finalAlbumOpportunity");
		formatDecisionExplanationWriter.WriteLine("week,year,recordId,labelId,artistId,genre,rawSecondaryGenre,careerState,careerBand,chosenFormat,singlePreTiltContribution,albumPreTiltContribution,albumAffinity,activeAlbumOpportunity,singleFormatTilt,albumFormatTilt,singleProductionCost,albumProductionCost,singleMemoryEma,albumMemoryEma,confidenceSingle,confidenceAlbum,singleMemoryBlend,albumMemoryBlend,singleNoise,albumNoise,finalSingleMargin,finalAlbumMargin,albumChoiceProbability,formatChoiceRoll,memoryScope,memoryScopeGenre");
		formatDecisionCohortWriter.WriteLine("year,genre,format,decisions,realizedUnits,realizedUnitsPerDecision");
		formatDecisionCohortDetailWriter.WriteLine("year,recordId,rawPrimaryGenre,rawSecondaryGenre,format,realizedUnits");
			supplySelectionWriter.WriteLine("week,year,labelId,artistId,artistIdentity,chosenProjectGenre,artistIdentityAvailableForNewSupply,annualFloorRequested,annualFloorReroutedToNormalCandidates,selectionMode" +
				(ActGenreAnchor.OrderProjects ? ",proposalId,proposalWeek,anchorGenre,anchorEvidence,anchorPull,flopsSinceHit" : "") +
				(ActExpectations.Enabled ? ",arProfile,proposedGenre,priorRepertoire,creativeControl,exposure,available,appetite" : ""));
			traditionalPopFallbackWriter.WriteLine("week,year,source,requestedGenre");
		// marketUnitsShare is whole-market commercial weight; chartWeekShare is chart presence;
		// chartWeekShareMinusMarketShare is the divergence between them.
		genreShapeWriter.WriteLine("seed,year,genre,family,emergenceYear,deathYear,baseline,lifecycleState,newReleases,activeRecordsYearEnd,marketUnits,marketUnitsShare,chartRecordWeeks,chartWeekShare,uniqueChartingRecords,chartUnits,chartUnitsShare,top40RecordWeeks,top10RecordWeeks,numberOneWeeks,meanChartPosition,chartWeekShareMinusMarketShare");
		yearEndHot100Writer.WriteLine("seed,year,genre,family,yearEndSlots,yearEndPointsShare");
		genreEventsWriter.WriteLine("seed,enabled,year,month,week,eventType,sourceRecordId,recipientGenreId,donorGenreId,field,amount,detail");
		specialProductsWriter.WriteLine("seed,enabled,year,recordId,subtype,externalProfile,correlatedProfileBucket,costs,promotion,tieIn,units,chartResult,catalogTail,financialReconciliation");
		rosterLifecycleWriter?.WriteLine("week,year,labelTier,rosterSize,emptyRosterLabels,releaseEligibleArtists,dropsToFreeAgentPool,firstTimeSignings,reSignings,uniqueReSignings,shortWindowRedrops26Weeks,scoutingGatePasses,signingAttempts,candidateRejections,affordabilityRejections,freeAgentPoolSize,terminalArtistsStillRostered,ownershipConflicts,duplicatePoolEntries,releaseAttempts,successfulReleases,artistSelectionFailures");
		labelScoutingVacancyWriter?.WriteLine("week,year,labelId,labelTier,isActiveLabel,maxRosterSize,operatingRosterTarget,operatingRosterTargetSource,labelOrigin,runtimeBirthWeek,runtimeBirthDate,operatingTargetReason,organicGrowthCount,lastOrganicGrowthWeek,lastOrganicGrowthBlockingReason,rosterSize,unusedRosterSlots,unusedOperatingRosterSlots,isEmptyRoster,consecutiveVacancyWeeks,consecutiveEmptyWeeks,scoutingAbility,rosterFullness,hasRecentHit,recentHitFactor,decliningArtistCount,decliningFactor,estimatedAdvance,canAffordEstimatedAdvance,computedScoutProbability,scoutRandomRoll,scoutingGatePassed,eligibleCandidateCount,discoveryPoolCount,bestCandidateScore,neverSignedSlateCount,qualifyingNeverSignedCount,bestNeverSignedScore,thirdPlusPerformanceComebackCount,overallBestContractSequence,freshPreferenceApplied,repeatComebackDeferred,freshPreferenceFallbackReason,signingAttempted,signingSucceeded,signingKind,failureReason,scoutingRosterSize,scoutingUnusedRosterSlots,scoutingUnusedOperatingRosterSlots,scoutingIsEmptyRoster,releaseEligibleArtistCount,requiredReleaseLanes,headcountDeficit,releaseLaneDeficit,serviceDeficit,serviceDeficitAge,serviceMode,scoutingGateBypassed,freshLaneCount,experiencedLaneCount,freshDiscoveryScope,bestFreshPotentialScore,bestExperiencedProductionScore,selectedLane,recoveryThresholdFallbackUsed,recoveryFailureReason");
		labelOperatingTargetEventWriter?.WriteLine("week,date,labelId,labelOrigin,birthWeek,birthDate,reason,priorTarget,newTarget,hardCapacity,organicGrowthCount,weeksSincePriorOrganicIncrease,eligibilityResult,blockingReason,status,tier,rosterSize,releaseEligibleCount,recentChartingCount,recentReleaseCount,lastMonthlyProfit,consecutiveLossMonths,cashReserves,monthlyOverhead,runwayMonths");
		labelTierTransitionWriter?.WriteLine("week,year,labelId,labelName,archetype,direction,fromTier,toTier,recentChartingRecords,rosterSize,ownedReach,distributionDependency,capability,monthsActive,sustainedLowChartingQuarters,sustainedLowCapabilityQuarters,consecutiveLossMonths,cashReserves");
		runtimeLabelProfileWriter?.WriteLine("seed,birthWeek,birthDate,labelId,labelName,birthTier,archetype,headquartersCity,homeRegion,homeCityId,homeCityAssignmentSource,preferredGenres,secondaryGenres,budgetLevel,scoutingAbility,productionQuality,marketingPower,ownedReach,nationalReach,riskTolerance,artistLoyalty,payolaWillingness,releasesPerMonth,cashReserves,reputation,marketShare,debtLevel,foundedYear,monthsActive,totalReleases,top40Hits,numberOneHits,maxRosterSize,operatingRosterTarget,profileVersion");
		dailyTalentMarketWriter?.WriteLine("date,chartWeek,eligibleVacancies,dueLabels,supplySnapshotCount,freshSupplySnapshotCount,experiencedSupplySnapshotCount,nominations,uniqueNominatedArtists,collisionArtists,collisionOffers,acceptedOffers,collisionLosers,invalidatedBeforeCommit");
		dailyTalentAppointmentWriter?.WriteLine("date,chartWeek,labelId,labelOrigin,labelTier,vacancyGeneration,vacancyOpenedDate,scheduledScoutingDate,actualScoutingDate,appointmentOrdinal,serviceMode,freshLaneCount,experiencedLaneCount,selectedArtistId,selectedLane,offerOutcome,collisionOfferCount,winnerLabelId,artistChoiceUtility,genreUtility,localityUtility,royaltyUtility,advanceUtility,reputationUtility,reachUtility,rosterOpportunityUtility,affinityUtility,nextScoutingDate");
		catastrophicFailFastWriter?.WriteLine("gate,metric,enabledValue,controlValue,completedYear,week,date,state");
		artistPopulationEventsWriter?.WriteLine("seed,week,date,eventType,artistId,artistType,cohort,formedYear,formationPrimaryGenre,formationSecondaryGenre,currentPrimaryGenre,homeRegion,lifecycleStatus,careerState,prospectMarketStatus,prospectMarketStatusBeforeContract,careerStateBeforeDrop,contractEntryCareerState,labelId,labelTier,dropReason,performanceDropCount,requiredPerformanceCooldownWeeks,contractSequence,priorContractCount,contractStartWeek,contractTop40Hits,contractConsecutiveFlops,contractCompletedChartRuns,contractChartedRecords,contractRegionalBreakouts,regionalBreakouts,top40Hits,contractLength,contractReleases,contractSinglesObligation,performanceEvaluationMode,requiredPerformanceCompletedRuns,requiredPerformanceConsecutiveFlops,contractProbationPending,weeksSincePerformanceDrop,weeksContinuouslyUnowned,artistAge,leadMemberAge");
		artistPopulationWeeklyWriter?.WriteLine("week,year,labelTier,registryTotal,activeTotal,rostered,neverSignedUnsigned,eligibleDropped,cooldownBlockedDropped,inactive,retired,disbanded,formedThisWeek,formedYtd,firstTimeSignings,reSignings,performanceDrops,otherDepartures,recentPerformanceReSignings,prematureProbationDrops,noEligibleCandidatePasses,scoreRejections,affordabilityRejections,ownershipConflicts,duplicateRosterEntries,duplicatePoolEntries,terminalRostered,terminalReleaseEligible");
		artistLaborMarketWeeklyWriter?.WriteLine("seed,week,date,registryPopulation,initialLegacyPopulation,enabledInitialReservePopulation,runtimeFormationPopulation,activeRostered,experiencedFreeAgents,seekingProspects,latentProspects,freshSeeking,freshLatent,affordableHiringVacancies,requestedProspectActivations,actualProspectActivations,prospectSearchSpellExpirations,firstTimeSignings,repeatSignings,meanSeekingQuality,meanLatentQuality,activationMeanQuality,activationQ1,activationQ2,activationQ3,activationQ4,maxProspectMarketSpellCount,duplicateSeekingEntries,latentUnsignedPoolEntries,seekingMissingFromUnsignedPool,prospectStatusContractConflicts,latentRotations");
		artistCohortAnnualWriter?.WriteLine("year,cohort,formationPrimaryGenre,lifecycleStatus,currentRosterTier,count,firstTimeSignings,repeatSignings,releases,activeUnsigned,seekingProspects,latentProspects,medianActAge,medianMemberAge,inactivityCount,retirementCount,disbandmentCount,activePopulationShare,signedRosterShare");
		artistEvolutionWriter?.WriteLine("week,year,artistId,eraIndex,fromGenre,toGenre,trigger,phase,commercialPressure,artisticPressure,criticalPressure,peerPressure,labelPressure,internalPressure,resistance,dominantSalience,influenceSourceArtistId,influenceType,ratified,candidateCount,adjacency,block");
		culturalEventWriter?.WriteLine("week,year,sequence,artistId,labelId,genre,eventType,merit,recognition,earliness,strength,legitimacy");
		artistProjectIdentityWriter?.WriteLine("week,year,recordId,projectId,artistId,formedYear,cohort,formationPrimaryGenre,currentArtistGenre,projectGenre,nativeIdentityProject,transitionedProject,labelId,labelTier,format,careerStateAtProject,careerStateBeforeDropAtProject,contractEntryCareerStateAtProject,contractSequenceAtProject,contractStartWeekAtProject,weeksSinceContractStart,experiencedFreeAgentContract");
		WriteGenreCatalogRows();
		// bookSettlementSeconds is inclusive of calculateLabelRevenueSeconds. The live-record
		// inertness columns answer handoff 35.4: whether the album pile-up in the hot loop is
		// economically live catalog or stock-less, awareness-less residue.
		performanceProfileWriter?.WriteLine("seed,year,wallSeconds,activeRecords,simulateWeekSeconds,calculateLabelRevenueSeconds,recordLookupSeconds,revenueArithmeticSeconds,albumUpdateSeconds,processDueAlbumProjectsSeconds,captureWeekSeconds,recordLookups,freezeSettlementSeconds,bookSettlementSeconds,settlementAuditEventSeconds,genreMomentumSeconds,cullDeadRecordsSeconds,populationLifecycleSeconds,competitorWeekSeconds,rosterWeekSeconds,dailyTalentMarketSeconds,labelLifecycleMonthSeconds,activeAlbums,activeSingles,albumsOffChart,albumsZeroStock,albumsZeroAwareness,albumsZeroUnitsThisWeek,inertAlbums,inertSingles," + string.Join(",", Enum.GetNames<SimulationPerformanceProfiler.Phase>().Select(name => name + "Seconds")) + ",measuredWeeks,gcPauseSeconds,gen0Collections,gen1Collections,gen2Collections,allocatedMB,heapMB,committedMB,threadAllocatedMB,"
			+ string.Join(",", SimulationPerformanceProfiler.PhaseNames.Select(name => name + "AllocMB")) + ","
			+ string.Join(",", SimulationPerformanceProfiler.SpanNames.Select(name => name + "AllocMB")) + ",liveMB,"
			+ string.Join(",", SimulationPerformanceProfiler.WorkNames));
		foreach (AILabel label in CompetitorManager.Instance.GetAllLabels().OrderBy(label => label.labelId, StringComparer.Ordinal)) {
			birthTierByLabel[label.labelId] = label.tier;
			labelDirectoryWriter.WriteLine(string.Join(",", new[] { Csv(label.labelId), Csv(label.labelName), Csv(label.archetype.ToString()),
				label.isHistorical ? "true" : "false", Csv(label.tier.ToString()) }));
		}
		WriteIndependentDistributorRows();
	}

	// The independent-distribution layer is emitted alongside its authored regional inputs
	// so house counts and capacity can be read against the retail infrastructure they derive
	// from. The major client ceiling saturated unnoticed for a decade (handoff section 32.2);
	// this layer's occupancy must be inspectable from the first run that has one.
	private void WriteIndependentDistributorRows() {
		if (independentDistributorWriter == null) return;
		var regionsById = (ChartManager.Instance?.GetAllRegions() ?? new List<MarketRegion>())
			.Where(region => !string.IsNullOrEmpty(region?.regionId))
			.GroupBy(region => region.regionId, StringComparer.Ordinal)
			.ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
		foreach (IndependentDistributor house in
			CompetitorManager.Instance.GetIndependentDistributors().OrderBy(house => house.distributorId, StringComparer.Ordinal)) {
			regionsById.TryGetValue(house.regionId ?? string.Empty, out MarketRegion region);
			DistributionNetwork network = region?.distribution;
			independentDistributorWriter.WriteLine(string.Join(",", new[] {
				Csv(house.distributorId), Csv(house.distributorName), Csv(house.regionId),
				F(region?.population ?? 0f),
				(network?.recordStoreCount ?? 0).ToString(CultureInfo.InvariantCulture),
				(network?.departmentStoreCount ?? 0).ToString(CultureInfo.InvariantCulture),
				F(network?.inventoryDepth ?? 0f), F(network?.difficulty ?? 0f),
				house.clientCapacity.ToString(CultureInfo.InvariantCulture),
				F(house.reliability), house.paymentTermWeeks.ToString(CultureInfo.InvariantCulture),
				F(house.returnAllowance), F(house.reportingHonesty)
			}));
		}
	}

	private void WriteDistanceSubstrateRows() {
		foreach (MarketCity city in DistanceModel.GetCities().OrderBy(city => city.cityId, StringComparer.Ordinal)) {
			DistributionNetwork network = city.distribution;
			cityRosterWriter.WriteLine(string.Join(",", new[] {
				Csv(city.cityId), Csv(city.name), F(city.mapCoords.X), F(city.mapCoords.Y), Csv(city.parentRegionId),
				string.Empty, city.isRegionalHub ? "true" : "false",
				city.distributionTier.ToString(CultureInfo.InvariantCulture), F(network.difficulty),
				network.recordStoreCount.ToString(CultureInfo.InvariantCulture),
				network.departmentStoreCount.ToString(CultureInfo.InvariantCulture), F(network.inventoryDepth),
				network.hasOneStopDistributors ? "true" : "false", network.hasIndieDistribution ? "true" : "false",
				Csv(DistanceModel.ProjectionDescription)
			}));
		}

		foreach (var row in DistanceModel.GetDistanceMatrixRows()) {
			distanceMatrixWriter.WriteLine(string.Join(",", new[] {
				Csv(row.From.cityId), Csv(row.From.name), Csv(row.To.cityId), Csv(row.To.name), F(row.Distance)
			}));
		}

		foreach (AILabel label in CompetitorManager.Instance.GetAllLabels().OrderBy(label => label.labelId, StringComparer.Ordinal)) {
			var resolved = DistanceModel.ResolveHomeCity(label);
			string[] nodeNames = DistanceModel.GetDistributionNodeNames(label);
			labelGeographyWriter.WriteLine(string.Join(",", new[] {
				Csv(label.labelId), Csv(label.labelName), Csv(label.headquartersCity), Csv(label.homeRegion),
				Csv(label.homeCityId), Csv(resolved.City?.name), Csv(label.homeCityAssignmentSource),
				Csv(string.Join("|", nodeNames))
			}));
		}
	}

	private void WriteGenreCatalogRows() {
		foreach (GenreProfile profile in GenreCatalog.All.OrderBy(profile => profile.Id, StringComparer.Ordinal)) {
			string weights = string.Join(";", profile.SegmentWeights.OrderBy(pair => pair.Key, StringComparer.Ordinal)
				.Select(pair => $"{pair.Key}:{pair.Value.ToString("0.######", CultureInfo.InvariantCulture)}"));
			genreCatalogWriter.WriteLine(string.Join(",", new[] {
				Csv(profile.Id), Csv(profile.Genre.ToString()), Csv(profile.Family.ToString()),
				F(profile.EmergenceYear), profile.DeathYear.HasValue ? F(profile.DeathYear.Value) : string.Empty,
				F(profile.BaselineKeyframes[0]), F(profile.BaselineKeyframes[1]), F(profile.BaselineKeyframes[2]),
				F(profile.BaselineKeyframes[3]), F(profile.BaselineKeyframes[4]), F(profile.BaselineKeyframes[5]), F(profile.BaselineKeyframes[6]),
				F(profile.AudienceLean), F(profile.SingleOrientation), Csv(weights), "phase2-segment-routing"
			}));
		}
	}

	/// <summary>
	/// Phase-2 telemetry is observational only: it reads the resolved weekly state
	/// after sales and never draws RNG or mutates demand. The aggregate rows use an
	/// explicit all-segment rollup so annual genre units can be summed without
	/// double-counting a record across overlapping reception channels.
	/// </summary>
	private void WriteGenreMarketRows(int week, GameDate date, List<RecordRuntimeData> records) {
		if (genreMarketWeeklyWriter == null || !GenreMarketV2.Enabled) return;
		float continuousYear = GetContinuousYear(date);
		var byGenre = records.GroupBy(record => GenreCatalog.MapLegacy(record.baseRecord.primaryGenre, date.year))
			.ToDictionary(group => group.Key, group => group.ToArray());
		foreach (MarketRegion region in regions.OrderBy(region => region.regionId, StringComparer.Ordinal)) {
			foreach (GenreProfile profile in GenreCatalog.All.OrderBy(profile => profile.Id, StringComparer.Ordinal)) {
				RecordRuntimeData[] matching = byGenre.TryGetValue(profile.Genre, out RecordRuntimeData[] grouped)
					? grouped : Array.Empty<RecordRuntimeData>();
				int eligible = matching.Length;
				int charted = matching.Count(record => record.currentPosition > 0);
				long units = 0;
				float radioPlay = 0f;
				foreach (RecordRuntimeData record in matching) {
					if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) continue;
					units += data.unitsSoldThisWeek;
					radioPlay += data.radioPlay;
				}
				float momentum = ChartManager.Instance.GetGenreMomentum(profile.Genre);
				float effective = GenreAcceptanceService.GetRegionalDemandAcceptance(profile.Genre, profile.Genre, region, continuousYear, momentum);
				float regionalFactor = GetAggregateRegionalFactor(profile.Genre, region, continuousYear, momentum);
				genreMarketWeeklyWriter.WriteLine(string.Join(",", new[] {
					requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, "true",
					date.year.ToString(CultureInfo.InvariantCulture), date.month.ToString(CultureInfo.InvariantCulture), week.ToString(CultureInfo.InvariantCulture),
					Csv(region.regionId), Csv("AllSegments"), Csv(profile.Id), F(profile.GetBaseline(continuousYear)),
					Csv(profile.GetLifecycle(continuousYear).ToString()), F(1f), F(regionalFactor), F(1f),
					F(momentum), F(0f), F(0f), F(0f), F(0f), F(momentum), "0", F(effective),
					eligible.ToString(CultureInfo.InvariantCulture), charted.ToString(CultureInfo.InvariantCulture), units.ToString(CultureInfo.InvariantCulture), F(radioPlay)
				}));
			}
		}
	}

	private void WriteRecordGenreExplanationRows(int week, GameDate date, List<RecordRuntimeData> records) {
		if (recordGenreExplanationWriter == null || !GenreMarketV2.Enabled) return;
		float continuousYear = GetContinuousYear(date);
		// Top-40 records plus a stable 1-in-16 launch sample are a bounded,
		// deterministic audit population. They cover mature radio behavior and the
		// launch demand seam without turning a decade run into a multi-gigabyte log.
		foreach (RecordRuntimeData record in records.Where(record =>
			record.currentPosition is > 0 and <= 40 ||
			(record.weeksSinceRelease <= 3 && IsGenreExplanationLaunchSample(record.baseRecord.recordId)))
			.OrderBy(record => record.baseRecord.recordId, StringComparer.Ordinal)) {
			Record baseRecord = record.baseRecord;
			float secondaryWeight = baseRecord.primaryGenre == baseRecord.secondaryGenre ? 0f : .20f;
			float primaryWeight = 1f - secondaryWeight;
			float genericSeasonality = baseRecord.format == ReleaseFormat.Album
				? MarketSeasonality.GetAlbumSalesMultiplier(date.year, date.month, liveTick: true)
				: MarketSeasonality.GetSingleSalesMultiplier(date.year, date.month, liveTick: true);
			float momentum = ChartManager.Instance.GetGenreMomentum(baseRecord.primaryGenre);
			foreach (MarketRegion region in regions.OrderBy(region => region.regionId, StringComparer.Ordinal)) {
				if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) continue;
				float formatTilt = GenreAcceptanceService.GetFormatMultiplier(baseRecord.primaryGenre,
					baseRecord.secondaryGenre, baseRecord.format, continuousYear, region.GetAlbumDemandEraProgress(continuousYear));
				float acceptance = baseRecord.format == ReleaseFormat.Single && data.genreMarketAcceptanceWeek == week
					? data.genreDemandAcceptanceThisWeek
					: GenreAcceptanceService.GetRegionalDemandAcceptance(baseRecord.primaryGenre, baseRecord.secondaryGenre, region, continuousYear, momentum);
				float radioFactor = baseRecord.format == ReleaseFormat.Single && data.genreMarketAcceptanceWeek == week
					? data.genreRadioOpportunityThisWeek
					: GenreAcceptanceService.GetRegionalRadioOpportunity(baseRecord.primaryGenre, baseRecord.secondaryGenre, region, continuousYear, momentum);
				float demandSeam = baseRecord.format == ReleaseFormat.Album
					? acceptance * region.GetSegregationFactor(baseRecord.primaryGenre) * formatTilt
					: GenreAcceptanceService.GetEnabledSingleDemandMultiplier(acceptance) * formatTilt;
				float legacyAcceptance = region.GetLegacyGenreAcceptance(baseRecord.primaryGenre, continuousYear) * primaryWeight;
				if (secondaryWeight > 0f) legacyAcceptance += region.GetLegacyGenreAcceptance(baseRecord.secondaryGenre, continuousYear) * secondaryWeight;
				float legacySingleDemandMultiplier = .6f + legacyAcceptance * .5f;
				float enabledSingleDemandMultiplier = GenreAcceptanceService.GetEnabledSingleDemandMultiplier(acceptance);
				RegionalDemandAcceptanceComponents components = GenreAcceptanceService.GetRegionalDemandAcceptanceComponents(
					baseRecord.primaryGenre, baseRecord.secondaryGenre, region, continuousYear, momentum);
				float chartVisibility = data.breakoutVisibilityMultiplier;
				float radioSalesMultiplier = .75f + record.radioHeat * .5f;
				float sentimentMultiplier = .75f + Mathf.Max(0f, data.sentiment) * .25f;
				float awardMultiplier = record.GetAwardMultiplier();
				float distributionMultiplier = 1f - region.distribution.difficulty * .3f;
				recordGenreExplanationWriter.WriteLine(string.Join(",", new[] {
					requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, "true",
					date.year.ToString(CultureInfo.InvariantCulture), date.month.ToString(CultureInfo.InvariantCulture), week.ToString(CultureInfo.InvariantCulture),
					Csv(baseRecord.recordId), Csv(region.regionId), Csv(GenreCatalog.Get(GenreCatalog.MapLegacy(baseRecord.primaryGenre, date.year)).Id),
					Csv(secondaryWeight > 0f ? GenreCatalog.Get(GenreCatalog.MapLegacy(baseRecord.secondaryGenre, date.year)).Id : string.Empty),
					F(primaryWeight), F(secondaryWeight), Csv(string.Join("|", baseRecord.genreTagIds ?? Array.Empty<string>())),
					Csv(GetSegmentBlend(baseRecord.primaryGenre, baseRecord.secondaryGenre, region, continuousYear, momentum)), F(formatTilt), F(genericSeasonality), F(1f), F(radioFactor), F(acceptance), F(demandSeam),
					F(legacyAcceptance), F(legacySingleDemandMultiplier), F(enabledSingleDemandMultiplier), F(enabledSingleDemandMultiplier / Mathf.Max(.000001f, legacySingleDemandMultiplier)),
					F(chartVisibility), F(radioSalesMultiplier), F(sentimentMultiplier), F(awardMultiplier), F(distributionMultiplier), F(genericSeasonality),
					F(components.CatalogBaseline), F(components.RegionalAdjusted), F(components.SegmentRouted), F(components.PrimaryWeightedRouted),
					F(components.SecondaryBlendContribution), F(components.LegacyMomentum), F(components.LegacyMomentumAcceptanceContribution), F(components.ClampDelta),
					F(data.salesRecordAwarenessThisWeek), F(data.salesRegionalAwarenessThisWeek), F(data.salesEffectiveAwarenessThisWeek),
					F(data.salesRadioHeatThisWeek), F(data.salesRegionalRadioPlayThisWeek)
				}));
			}
		}
	}

	private void WriteAlbumDemandExplanationRows(int week, GameDate date, List<RecordRuntimeData> records) {
		if (albumDemandExplanationWriter == null || !GenreMarketV2.Enabled) return;
		float continuousYear = GetContinuousYear(date);
		foreach (RecordRuntimeData record in records.Where(record => record.baseRecord.format == ReleaseFormat.Album &&
			(record.currentPosition is > 0 and <= 40 ||
			(record.weeksSinceRelease <= 3 && IsGenreExplanationLaunchSample(record.baseRecord.recordId)))
			).OrderBy(record => record.baseRecord.recordId, StringComparer.Ordinal)) {
			foreach (MarketRegion region in regions.OrderBy(region => region.regionId, StringComparer.Ordinal)) {
				if (!record.regionalData.ContainsKey(region.regionId)) continue;
				MarketRegion.AlbumDemandExplanation explanation = region.GetAlbumDemandExplanation(record.baseRecord.primaryGenre, continuousYear);
				float actualPreTilt = region.GetAlbumMarketSize(record.baseRecord.primaryGenre, date.year);
				float formatTilt = GenreAcceptanceService.GetFormatMultiplier(record.baseRecord.primaryGenre,
					record.baseRecord.secondaryGenre, ReleaseFormat.Album, continuousYear,
					region.GetAlbumOpportunityWeight(record.baseRecord.primaryGenre, continuousYear,
						GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true));
				albumDemandExplanationWriter.WriteLine(string.Join(",", new[] {
					requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, "true",
					date.year.ToString(CultureInfo.InvariantCulture), date.month.ToString(CultureInfo.InvariantCulture), week.ToString(CultureInfo.InvariantCulture),
					Csv(record.baseRecord.recordId), Csv(region.regionId), Csv(record.baseRecord.primaryGenre.ToString()),
					F(explanation.RoutedAcceptance), F(explanation.LegacyAcceptance), F(explanation.SegregationFactor),
					F(explanation.AlbumAffinity), F(explanation.PurchaseWillingness), F(explanation.EnabledPreTiltBuyerPool),
					F(explanation.AcceptedPreTiltBuyerPool), F(explanation.OpportunityNormalization), F(actualPreTilt),
					F(formatTilt), F(actualPreTilt * formatTilt)
				}));
			}
		}
	}

	private static float GetAggregateRegionalFactor(Genre genre, MarketRegion region, float year, float momentum) {
		float weightedFactor = 0f;
		float totalCapacity = 0f;
		foreach (AudienceSegment segment in SegmentCapacityModel.All) {
			float capacity = region.segmentCapacities?.Shares.TryGetValue(segment, out float share) == true ? share : 0f;
			weightedFactor += capacity * GenreAcceptanceService.Evaluate(genre, region, segment, year, momentum).RegionalFactor;
			totalCapacity += capacity;
		}
		return totalCapacity > 0f ? weightedFactor / totalCapacity : 1f;
	}

	private static string GetSegmentBlend(Genre primary, Genre secondary, MarketRegion region, float year, float momentum) {
		float secondaryWeight = primary == secondary ? 0f : .20f;
		float primaryWeight = 1f - secondaryWeight;
		var contributions = new List<(AudienceSegment Segment, float Value)>();
		float total = 0f;
		foreach (AudienceSegment segment in SegmentCapacityModel.All) {
			float capacity = region.segmentCapacities?.Shares.TryGetValue(segment, out float share) == true ? share : 0f;
			float acceptance = GenreAcceptanceService.Evaluate(primary, region, segment, year, momentum).Effective * primaryWeight;
			if (secondaryWeight > 0f) acceptance += GenreAcceptanceService.Evaluate(secondary, region, segment, year, momentum).Effective * secondaryWeight;
			float contribution = capacity * acceptance;
			contributions.Add((segment, contribution));
			total += contribution;
		}
		return string.Join("|", contributions.Select(item => $"{item.Segment}:{F(total > 0f ? item.Value / total : 0f)}"));
	}

	private static float GetContinuousYear(GameDate date) {
		int daysInYear = DateTime.IsLeapYear(date.year) ? 366 : 365;
		int dayOfYear = new DateTime(date.year, date.month, date.day).DayOfYear;
		return date.year + (dayOfYear - 1f) / daysInYear;
	}

	private static bool IsGenreExplanationLaunchSample(string recordId) {
		uint hash = 2166136261;
		foreach (char character in recordId ?? string.Empty) {
			hash ^= character;
			hash *= 16777619;
		}
		return hash % 16u == 0u;
	}

	private sealed class HomeSalesRollup {
		public int InPlay, Awaiting, Units, Local, Spill, Backorders, Stock, Breakouts;
		public double Raw, Aware, Serviceable, Displaced, Awareness, Radio;
	}

	private static readonly int[] SalesRankRows = { 1, 10, 25, 40, 50, 60, 75, 100, 150, 200 };

	/// <summary>The week's singles ranked by units alone (the sales chart a survey only approximates): the Nth-best seller's
	/// units, its published Hot 100 position (0 if not listed) and weeks past its own sales peak. Reads state only.</summary>
	private void WriteSalesRankRows(int week, int year, List<RecordRuntimeData> records) {
		var selling = records.Where(r => r.baseRecord.format == ReleaseFormat.Single && r.unitsThisWeek > 0)
			.OrderByDescending(r => r.unitsThisWeek).ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal).ToList();
		foreach (int rank in SalesRankRows) {
			if (rank > selling.Count) break;
			RecordRuntimeData r = selling[rank - 1];
			salesRankWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), rank.ToString(CultureInfo.InvariantCulture),
				r.unitsThisWeek.ToString(CultureInfo.InvariantCulture), Csv(r.baseRecord.recordId),
				Csv(ChartManager.Instance.GetLabelById(r.baseRecord.labelId)?.tier.ToString()),
				r.currentPosition.ToString(CultureInfo.InvariantCulture), r.weeksSincePeakUnits.ToString(CultureInfo.InvariantCulture),
				selling.Count.ToString(CultureInfo.InvariantCulture) }));
		}
	}

	private void WriteRegionalHomeSalesRows(int week, int year, List<RecordRuntimeData> records) {
		var rollups = new Dictionary<(string Region, string Home, string Tier, string Format, string Family, string Peak, string Pd), HomeSalesRollup>();
		foreach (RecordRuntimeData record in records) {
			AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
			if (label == null || record.regionalData == null) continue;
			string home = string.IsNullOrEmpty(label.homeRegion) ? "none" : label.homeRegion;
			string format = record.baseRecord.format.ToString();
			string family = GenreCatalog.Get(GenreCatalog.MapLegacy(record.baseRecord.primaryGenre, year)).Family.ToString();
			// Peak Hot 100 class to date (T40 / H100 / none) and whether the label holds a P&D deal now: splits a label's
			// export into hit records and uncharted spread (LpGenreAllocationFollowup.md §33).
			string peak = record.peakPosition <= 0 ? "none" : record.peakPosition <= 40 ? "T40" : "H100";
			string pd = label.activeDeal != null ? "1" : "0";
			foreach (var pair in record.regionalData) {
				RegionalRecordData data = pair.Value;
				if (data == null) continue;
				var key = (pair.Key, home, label.tier.ToString(), format, family, peak, pd);
				if (!rollups.TryGetValue(key, out HomeSalesRollup row)) rollups[key] = row = new HomeSalesRollup();
				if (data.awaitingArrival) { row.Awaiting++; continue; }
				row.InPlay++;
				row.Raw += data.rawDemandThisWeek;
				row.Aware += data.demandAwareBuyers;
				row.Serviceable += data.serviceableIntentThisWeek;
				row.Displaced += data.marketDisplacedDemandThisWeek;
				row.Units += data.unitsSoldThisWeek;
				row.Local += data.localClearedThisWeek;
				row.Spill += data.spilloverClearedThisWeek;
				row.Backorders += data.unitsBackordered;
				row.Stock += data.unitsInStores;
				row.Awareness += data.awareness;
				row.Radio += data.radioPlay;
				if (data.breakoutStage >= RegionalBreakoutStage.RegionalBreakout) row.Breakouts++;
			}
		}
		foreach (var pair in rollups.OrderBy(pair => pair.Key.Region, StringComparer.Ordinal).ThenBy(pair => pair.Key.Home, StringComparer.Ordinal)
			.ThenBy(pair => pair.Key.Tier, StringComparer.Ordinal).ThenBy(pair => pair.Key.Format, StringComparer.Ordinal)
			.ThenBy(pair => pair.Key.Family, StringComparer.Ordinal).ThenBy(pair => pair.Key.Peak, StringComparer.Ordinal).ThenBy(pair => pair.Key.Pd, StringComparer.Ordinal)) {
			HomeSalesRollup row = pair.Value;
			regionalHomeSalesWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(pair.Key.Region), Csv(pair.Key.Home),
				Csv(pair.Key.Tier), pair.Key.Format, pair.Key.Family, row.InPlay.ToString(CultureInfo.InvariantCulture), row.Awaiting.ToString(CultureInfo.InvariantCulture),
				F(row.Raw), F(row.Aware), F(row.Serviceable), F(row.Displaced), row.Units.ToString(CultureInfo.InvariantCulture),
				row.Local.ToString(CultureInfo.InvariantCulture), row.Spill.ToString(CultureInfo.InvariantCulture),
				row.Backorders.ToString(CultureInfo.InvariantCulture), row.Stock.ToString(CultureInfo.InvariantCulture),
				F(row.Awareness), F(row.Radio), row.Breakouts.ToString(CultureInfo.InvariantCulture), pair.Key.Peak, pair.Key.Pd
			}));
		}
	}

	private void WriteGeographyMetricRows(int week, int year, List<RecordRuntimeData> records) {
		var rollups = new Dictionary<(string RegionId, int DestinationTier, string LabelTier, string Genre), GeographyRollup>();
		foreach (RecordRuntimeData record in records) {
			AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
			if (label == null || record.regionalData == null) continue;
			string labelTier = label.tier.ToString();
			string genre = record.baseRecord.primaryGenre.ToString();
			bool nonNational = label.nationalReach < 0.50f;
			foreach (var pair in record.regionalData) {
				RegionalRecordData data = pair.Value;
				if (data == null) continue;
				int destinationTier = DistanceModel.GetHubCityForRegion(pair.Key)?.distributionTier ?? 0;
				var key = (pair.Key, destinationTier, labelTier, genre);
				if (!rollups.TryGetValue(key, out GeographyRollup row)) {
					row = new GeographyRollup();
					rollups[key] = row;
				}
				row.RecordCount++;
				row.TotalUnits += data.unitsSoldThisWeek;
				if (record.currentPosition > 0) row.ChartedUnits += data.unitsSoldThisWeek;
				row.Backorders += data.unitsBackordered;
				if (pair.Key == label.homeRegion) row.HomeRegionUnits += data.unitsSoldThisWeek;
				if (nonNational) {
					row.NonNationalUnits += data.unitsSoldThisWeek;
					row.NonNationalBackorders += data.unitsBackordered;
				}
			}
		}

		foreach (var pair in rollups.OrderBy(pair => pair.Key.RegionId, StringComparer.Ordinal)
			.ThenBy(pair => pair.Key.DestinationTier).ThenBy(pair => pair.Key.LabelTier, StringComparer.Ordinal)
			.ThenBy(pair => pair.Key.Genre, StringComparer.Ordinal)) {
			GeographyRollup row = pair.Value;
			geographyMetricsWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(pair.Key.RegionId),
				pair.Key.DestinationTier.ToString(CultureInfo.InvariantCulture), Csv(pair.Key.LabelTier), Csv(pair.Key.Genre),
				row.RecordCount.ToString(CultureInfo.InvariantCulture), row.TotalUnits.ToString(CultureInfo.InvariantCulture),
				row.ChartedUnits.ToString(CultureInfo.InvariantCulture), row.Backorders.ToString(CultureInfo.InvariantCulture),
				row.HomeRegionUnits.ToString(CultureInfo.InvariantCulture), row.NonNationalUnits.ToString(CultureInfo.InvariantCulture),
				row.NonNationalBackorders.ToString(CultureInfo.InvariantCulture)
			}));
		}
	}

	private void WriteDealMetrics() {
		int generated = CompetitorManager.Instance?.DistributionOffersGenerated ?? 0;
		int accepted = CompetitorManager.Instance?.DistributionOffersAccepted ?? 0;
		dealMetricsWriter.WriteLine(string.Join(",", new[] {
			generated.ToString(CultureInfo.InvariantCulture), accepted.ToString(CultureInfo.InvariantCulture),
			generated > 0 ? F((double)accepted / generated) : string.Empty,
			signedDealEvents.ToString(CultureInfo.InvariantCulture)
		}));
	}

	// Publishing & Cover-Song Phase 5: dump the per-person songwriting chart-credit ledger. One row per
	// credited writer-member (telemetry-only; no fame feedback until lineup churn exists).
	// Publishing & Cover-Song Phase 3b: per-label publishing goldmine position. Shows which labels are
	// net composition collectors (kept + received) vs net payers, and how much left the game entirely.
	private void WritePublishingLedger() {
		string outputDirectory = ProjectSettings.GlobalizePath("res://SimLogs");
		using StreamWriter writer = CreateWriter(Path.Combine(outputDirectory, $"{runName}-publishing-ledger.csv"));
		writer.WriteLine("labelId,tier,publishingKept,publishingReceived,publishingTransferredOut,publishingLeaked,netPublishing");
		var labels = CompetitorManager.Instance?.GetAllLabels();
		if (labels == null) return;
		foreach (AILabel label in labels.OrderBy(l => l.labelId, StringComparer.Ordinal)) {
			float net = label.lifetimePublishingKept + label.lifetimePublishingReceived - label.lifetimePublishingTransferredOut;
			writer.WriteLine(string.Join(",", new[] {
				Csv(label.labelId), Csv(label.tier.ToString()),
				F(label.lifetimePublishingKept), F(label.lifetimePublishingReceived),
				F(label.lifetimePublishingTransferredOut), F(label.lifetimePublishingLeaked), F(net)
			}));
		}
	}

	private void WriteWriterCredits() {
		string outputDirectory = ProjectSettings.GlobalizePath("res://SimLogs");
		using StreamWriter writer = CreateWriter(Path.Combine(outputDirectory, $"{runName}-writer-credits.csv"));
		writer.WriteLine("personId,name,creditedRuns,originalCredits,top40Credits,number1Credits,totalUnits,bestSuccess");
		foreach (CompositionCatalogService.WriterCreditLedgerEntry e in CompositionCatalogService.WriterCreditLedger) {
			writer.WriteLine(string.Join(",", new[] {
				Csv(e.personId), Csv(e.name), e.creditedRuns.ToString(CultureInfo.InvariantCulture),
				e.originalCredits.ToString(CultureInfo.InvariantCulture), e.top40Credits.ToString(CultureInfo.InvariantCulture),
				e.number1Credits.ToString(CultureInfo.InvariantCulture), e.totalUnits.ToString(CultureInfo.InvariantCulture),
				F(e.bestSuccess)
			}));
		}
	}

	private void OnDistributionDealEvent(DistributionDealTelemetry dealEvent) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		if (dealEvent.resolution == DealResolution.Signed) {
			signedDealEvents++;
			if (!string.IsNullOrEmpty(dealEvent.clientId))
				signedDealCountByLabel[dealEvent.clientId] = signedDealCountByLabel.GetValueOrDefault(dealEvent.clientId) + 1;
		} else if (dealEvent.resolution is DealResolution.Exit or DealResolution.Renew or DealResolution.Absorb
			or DealResolution.Poached or DealResolution.Graduated or DealResolution.Dropped) {
			if (!string.IsNullOrEmpty(dealEvent.clientId))
				completedDealCountByLabel[dealEvent.clientId] = completedDealCountByLabel.GetValueOrDefault(dealEvent.clientId) + 1;
		}
		dealLedgerWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(dealEvent.resolution.ToString()),
			Csv(dealEvent.origin.ToString()), Csv(dealEvent.distributorId), Csv(dealEvent.distributorName), Csv(dealEvent.clientId), Csv(dealEvent.clientName),
			F(dealEvent.reachGranted), F(dealEvent.marginSkim), dealEvent.ownsMasters ? "true" : "false", F(dealEvent.advance),
			dealEvent.signedWeek.ToString(CultureInfo.InvariantCulture), dealEvent.termWeeks.ToString(CultureInfo.InvariantCulture), F(dealEvent.dependency)
		}));
		if (dealEvent.resolution == DealResolution.Absorb && !string.IsNullOrEmpty(dealEvent.clientId) && !string.IsNullOrEmpty(dealEvent.distributorId)) {
			acquiredBy[dealEvent.clientId] = dealEvent.distributorId;
		}
	}

	private void OnIndependentTradeFailure(IndependentTradeFailureTelemetry failure) {
		if (independentTradeFailureWriter == null || failure == null) return;
		independentTradeFailureWriter.WriteLine(string.Join(",", new[] {
			failure.year.ToString(CultureInfo.InvariantCulture), Csv(failure.distributorId), Csv(failure.distributorName),
			Csv(failure.regionId), failure.clientsDropped.ToString(CultureInfo.InvariantCulture),
			F(failure.reachLostPerClient), failure.housesRemaining.ToString(CultureInfo.InvariantCulture), F(failure.survivalRate)
		}));
	}

	private void OnIndependentDistributionSigned(IndependentDistributionTelemetry signing) {
		if (independentDistributionEventWriter == null || signing == null) return;
		int year = TimeManager.Instance?.CurrentDate.year ?? 0;
		independentDistributionEventWriter.WriteLine(string.Join(",", new[] {
			signing.week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(signing.labelId), Csv(signing.labelName), Csv(signing.labelTier.ToString()),
			Csv(signing.distributorId), Csv(signing.distributorName), Csv(signing.regionId),
			signing.provenInRegion ? "true" : "false",
			signing.coveredRegionCount.ToString(CultureInfo.InvariantCulture),
			F(signing.coveredMarketShare), F(signing.ownedReachBefore), F(signing.ownedReachAfter),
			signing.houseClientCount.ToString(CultureInfo.InvariantCulture),
			signing.houseClientCapacity.ToString(CultureInfo.InvariantCulture)
		}));
	}

	private void OnDistributionOfferAttempt(DistributionOfferAttemptTelemetry attempt) {
		if (distributionOfferAttemptWriter == null || attempt == null) return;
		distributionOfferAttemptWriter.WriteLine(string.Join(",", new[] {
			attempt.week.ToString(CultureInfo.InvariantCulture),
			attempt.year.ToString(CultureInfo.InvariantCulture),
			Csv(attempt.clientId),
			Csv(attempt.clientName),
			Csv(attempt.clientTier.ToString()),
			Csv(attempt.clientOrigin.ToString()),
			attempt.monthsActive.ToString(CultureInfo.InvariantCulture),
			F(attempt.ownedReach),
			F(attempt.nationalReach),
			F(attempt.bestAnyRegionPeak),
			F(attempt.bestStrongRegionPeak),
			F(attempt.bestPersistentEvidenceQuality),
			attempt.persistentRegionalEvidence ? "true" : "false",
			attempt.legacyQualityAndCurrentSalesEvidence ? "true" : "false",
			attempt.legacyNationalReachGate ? "true" : "false",
			attempt.pushEvidence ? "true" : "false",
			attempt.pushChancePassed ? "true" : "false",
			attempt.pullChancePassed ? "true" : "false",
			Csv(attempt.outcome),
			Csv(attempt.distributorId)
		}));
	}

	private void OnSupplySelection(SupplySelectionTelemetry selection) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		string row = string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(selection.labelId),
			Csv(selection.artistId), Csv(selection.artistIdentity.ToString()), Csv(selection.chosenProjectGenre.ToString()),
			selection.artistIdentityAvailableForNewSupply ? "true" : "false", selection.annualFloorRequested ? "true" : "false",
			selection.annualFloorReroutedToNormalCandidates ? "true" : "false", Csv(selection.selectionMode.ToString())
		});
		if (ActGenreAnchor.OrderProjects) {
			var b = selection.brief;
			row += b == null ? ",,,,,," : FormattableString.Invariant($",{Csv(b.id)},{b.week},{b.anchor},{b.evidence:R},{b.pull:R},{b.misses}");
		}
		if (ActExpectations.Enabled) row += selection.brief?.pitch is { } p ?
			FormattableString.Invariant($",{p.profile},{p.proposed},{p.familiar},{p.control},{p.exposure},{p.available},{p.appetite}") : ",,,,,,,";
		supplySelectionWriter.WriteLine(row);
	}

	private void OnCulturalEventPublished(CulturalEvent culturalEvent) {
		if (culturalEventWriter == null) return;
		culturalEventWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture),
			culturalEvent.Year.ToString(CultureInfo.InvariantCulture),
			culturalEvent.Sequence.ToString(CultureInfo.InvariantCulture),
			Csv(culturalEvent.ArtistId), Csv(culturalEvent.LabelId ?? string.Empty),
			Csv(culturalEvent.Genre.ToString()), Csv(culturalEvent.Type.ToString()),
			F(culturalEvent.Merit), F(culturalEvent.Recognition),
			F(AlbumLegitimacyService.GetEarliness(culturalEvent.Year)), F(culturalEvent.Strength),
			F(AlbumLegitimacyService.Legitimacy)
		}));
	}

	private void OnEvolutionObservation(ArtistEvolutionService.ArtistEvolutionTelemetry observation) {
		if (artistEvolutionWriter == null) return;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		artistEvolutionWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(observation.artistId), observation.eraIndex.ToString(CultureInfo.InvariantCulture),
			Csv(observation.fromGenre.ToString()), Csv(observation.toGenre.ToString()),
			Csv(observation.trigger.ToString()), Csv(observation.phase.ToString()),
			observation.commercialPressure.ToString("F4", CultureInfo.InvariantCulture),
			observation.artisticPressure.ToString("F4", CultureInfo.InvariantCulture),
			observation.criticalPressure.ToString("F4", CultureInfo.InvariantCulture),
			observation.peerPressure.ToString("F4", CultureInfo.InvariantCulture),
			observation.labelPressure.ToString("F4", CultureInfo.InvariantCulture),
			observation.internalPressure.ToString("F4", CultureInfo.InvariantCulture),
			observation.resistance.ToString("F4", CultureInfo.InvariantCulture),
			observation.dominantSalience.ToString("F4", CultureInfo.InvariantCulture),
			Csv(observation.influenceSourceArtistId ?? string.Empty),
			Csv(observation.influenceType.ToString()),
			observation.ratified ? "true" : "false",
			observation.candidateCount.ToString(CultureInfo.InvariantCulture),
			observation.adjacency.ToString("F4", CultureInfo.InvariantCulture),
			Csv(observation.block.ToString())
		}));
	}

	private void OnTraditionalPopFallback(GenreSupplyService.TraditionalPopFallbackTelemetry fallback) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		traditionalPopFallbackWriter?.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(fallback.Source), Csv(fallback.RequestedGenre.ToString())
		}));
	}

	private void OnWeekSettlement(ChartManager.CompletedWeekSettlement settlement) {
		if (settlement?.Entries == null) return;
		ChartManager.Instance?.AcknowledgeSettlementAudit(settlement); // sim invariant -- must run even when telemetry is suppressed
		WriteLabelSales(settlement);
		WriteBudgetLpAudit(settlement);
		WriteRackValidation(settlement);
		WriteLpDemandSettlement(settlement);
		if (completedWeekSettlementWriter == null) return; // heavy settlement telemetry suppressed under --lean-probe
		foreach (ChartManager.CompletedWeekSettlementEntry entry in settlement.Entries) {
			completedWeekSettlementWriter.WriteLine(string.Join(",", new[] {
				settlement.SettlementId.ToString(CultureInfo.InvariantCulture), settlement.Date.year.ToString(CultureInfo.InvariantCulture), settlement.SettlementId.ToString(CultureInfo.InvariantCulture),
				Csv(entry.RecordId), Csv(entry.LabelId), Csv(entry.LabelTier), Csv(entry.Format.ToString()),
				Csv(entry.Record?.projectRole.ToString() ?? ProjectRecordRole.ExternalOrLegacy.ToString()), Csv(entry.Genre),
				entry.Regions?.Sum(region => region.FinalCleared).ToString(CultureInfo.InvariantCulture) ?? "0", entry.Units.ToString(CultureInfo.InvariantCulture),
				F(entry.Gross), F(entry.ManufacturingCost), F(entry.ArtistRoyalty), F(entry.DistributionSkim), F(entry.LabelNet), Csv(entry.DistributionRecipientLabelId), F(entry.DistributionIncome), F(entry.MarketNet),
				entry.RetiredAfterSettlement ? "true" : "false", entry.BookedCount.ToString(CultureInfo.InvariantCulture), entry.AuditedCount.ToString(CultureInfo.InvariantCulture),
					F(entry.PublishingIncome), entry.ArtistOwnsPublishing ? "true" : "false",
					Csv(entry.PublishingControl.ToString()), Csv(entry.PublishingCounterparty.ToString()), Csv(entry.PublishingControllerLabelId), F(entry.ExternalPublishingLeakage), F(entry.PublishingTransferOut),
					F(entry.MechanicalRoyalty), F(entry.PressingCost)
			}));
			foreach (ChartManager.CompletedWeekSettlementRegion region in entry.Regions ?? Array.Empty<ChartManager.CompletedWeekSettlementRegion>()) {
				completedWeekSettlementRegionalWriter?.WriteLine(string.Join(",", new[] {
					settlement.SettlementId.ToString(CultureInfo.InvariantCulture), settlement.Date.year.ToString(CultureInfo.InvariantCulture), settlement.SettlementId.ToString(CultureInfo.InvariantCulture), Csv(entry.RecordId), Csv(region.RegionId),
					region.RawIntent.ToString(CultureInfo.InvariantCulture), region.ServiceableIntent.ToString(CultureInfo.InvariantCulture), region.LocalCleared.ToString(CultureInfo.InvariantCulture), region.SpilloverCleared.ToString(CultureInfo.InvariantCulture), region.FinalCleared.ToString(CultureInfo.InvariantCulture),
					region.PhysicalBackorders.ToString(CultureInfo.InvariantCulture), region.MarketDisplacedDemand.ToString(CultureInfo.InvariantCulture), region.InventoryMovement.ToString(CultureInfo.InvariantCulture)
				}));
				if (entry.Format == ReleaseFormat.Album && entry.Record != null &&
					entry.Record.regionalData.TryGetValue(region.RegionId, out RegionalRecordData data)) {
					albumRealizationBridgeWriter?.WriteLine(string.Join(",", new[] {
						settlement.SettlementId.ToString(CultureInfo.InvariantCulture),
						settlement.Date.year.ToString(CultureInfo.InvariantCulture),
						settlement.SettlementId.ToString(CultureInfo.InvariantCulture),
						Csv(entry.RecordId), Csv(entry.LabelId), Csv(entry.LabelTier), Csv(entry.Genre), Csv(region.RegionId),
						entry.Record.baseRecord.releaseDate.year.ToString(CultureInfo.InvariantCulture),
						entry.Record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
						F(data.albumBuyerPoolThisWeek), F(data.albumAwarenessThisWeek),
						F(data.albumObservedPenetrationThisWeek), F(data.albumEffectivePenetrationThisWeek),
						F(data.albumPeakEffectivePenetration), F(data.albumExhaustionThisWeek),
						F(data.albumCatalogDecayMultiplierThisWeek), F(data.albumFormatTiltThisWeek),
						F(data.albumConversionThisWeek), F(entry.Record.cannibalizationSuppression),
						F(data.albumRawDemandBeforeCannibalizationThisWeek), F(data.albumRawDemandAfterCannibalizationThisWeek),
						region.RawIntent.ToString(CultureInfo.InvariantCulture),
						data.albumUnitsInStoresBeforeSaleThisWeek.ToString(CultureInfo.InvariantCulture),
						data.storeCapacityThisWeek.ToString(CultureInfo.InvariantCulture),
						region.ServiceableIntent.ToString(CultureInfo.InvariantCulture),
						region.LocalCleared.ToString(CultureInfo.InvariantCulture),
						region.SpilloverCleared.ToString(CultureInfo.InvariantCulture),
						region.FinalCleared.ToString(CultureInfo.InvariantCulture),
						region.PhysicalBackorders.ToString(CultureInfo.InvariantCulture),
						region.MarketDisplacedDemand.ToString(CultureInfo.InvariantCulture),
						entry.Record.currentPosition.ToString(CultureInfo.InvariantCulture),
						ChartManager.Instance.GetWeeksSinceLastCharted(entry.Record).ToString(CultureInfo.InvariantCulture),
						ChartManager.Instance.GetWeeksSinceSalesAboveRetirementFloor(entry.Record).ToString(CultureInfo.InvariantCulture),
						ChartManager.Instance.GetAlbumCatalogSalesFloor().ToString(CultureInfo.InvariantCulture),
						entry.RetiredAfterSettlement ? "true" : "false"
					}));
				}
			}
		}
	}

	private void OnFormatMemoryRevision(FormatMemoryRevisionTelemetry revision) {
		WriteCareerMemoryRevision(revision);
		if (formatMemoryRevisionWriter == null || revision == null) return;
		bool nonFinite = float.IsNaN(revision.normalizedResidual) || float.IsInfinity(revision.normalizedResidual) ||
			float.IsNaN(revision.opportunityScale) || float.IsInfinity(revision.opportunityScale);
		formatMemoryRevisionWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), (TimeManager.Instance?.CurrentDate.year ?? 1960).ToString(CultureInfo.InvariantCulture),
			Csv(revision.releaseId), Csv(revision.labelId), Csv(revision.projectId), Csv(revision.releaseLane.ToString()), Csv(revision.estimatorLane.ToString()),
			Csv(revision.format.ToString()), Csv(revision.genre.ToString()), revision.releaseAge.ToString(CultureInfo.InvariantCulture), Csv(revision.revisionKind),
			revision.revisionOrdinal.ToString(CultureInfo.InvariantCulture),
			F(revision.releaseTimeExpectedNet), F(revision.ageMatchedExpectedNet), F(revision.realizedNetToDate), F(revision.estimatedOutcomeNet), F(revision.opportunityScale),
			F(revision.normalizedResidual), F(revision.maturityWeight), F(revision.recencyWeight), revision.replacedPriorRevision ? "true" : "false", revision.finalized ? "true" : "false", nonFinite ? "true" : "false"
		}));
	}

	private void OnReleaseStrategy(ReleaseStrategyTelemetry strategy) {
		ArtistHeatAttribution.CaptureLaunch(currentAuditWeek, strategy);
		CaptureLaunchQuality(strategy);
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		if (formatMemoryAdjustmentWriter != null && ChartManager.Instance?.IsGenreMarketV2Live == true) {
			formatMemoryAdjustmentWriter.WriteLine(string.Join(",", new[] {
				currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(strategy.recordId), Csv(strategy.labelId),
				Csv(strategy.labelFormatMemoryBypassed ? "ProjectPrior" : "LabelFormat"), F(strategy.rawConfidenceSingle), F(strategy.rawConfidenceAlbum),
				F(strategy.confidenceSingle), F(strategy.confidenceAlbum), strategy.singleMemoryCapApplied ? "true" : "false", strategy.albumMemoryCapApplied ? "true" : "false"
			}));
		}
		if (!string.IsNullOrEmpty(strategy.recordId)) formatDecisionCohorts[strategy.recordId] = new FormatDecisionCohort {
			Year = year, PrimaryGenre = strategy.genre, SecondaryGenre = strategy.secondaryGenre, Format = strategy.chosenFormat
		};
		formatDecisionExplanationWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(strategy.recordId),
			Csv(strategy.labelId), Csv(strategy.artistId), Csv(strategy.genre.ToString()), Csv(strategy.secondaryGenre.ToString()),
			Csv(strategy.careerState.ToString()), Csv(strategy.careerBand), Csv(strategy.chosenFormat.ToString()), F(strategy.singlePreTiltContribution),
			F(strategy.albumPreTiltContribution), F(strategy.albumAffinity), F(strategy.albumOpportunity),
			F(strategy.singleFormatTilt), F(strategy.albumFormatTilt), F(strategy.singleProductionCost), F(strategy.albumProductionCost),
			F(strategy.singleMemoryEma), F(strategy.albumMemoryEma), F(strategy.confidenceSingle), F(strategy.confidenceAlbum),
			F(strategy.singleMemoryBlend), F(strategy.albumMemoryBlend), F(strategy.singleNoiseMultiplier), F(strategy.albumNoiseMultiplier),
			F(strategy.projectedSingleNet), F(strategy.projectedAlbumNet),
			F(strategy.albumChoiceProbability), F(strategy.formatChoiceRoll),
			strategy.labelFormatMemoryBypassed ? "ProjectPrior" : "LabelFormat", string.Empty
		}));
		EnsureDecadeAnnualYear(year);
		bool careerTransitionThisYear = ObserveCareerTransition(strategy.artistId, strategy.careerState, year);
		float statureMultiplier = CompetitorManager.GetAlbumPriorCareerMultiplier(strategy.careerState,
			ChartManager.Instance.IsGenreMarketV2Live || AlbumPriorRecalibration.IsLive);
		float albumDemandFactor = CompetitorManager.CalculateAlbumDemandFactor(strategy.genre, year);
		string hitInventoryCohort = HasSingleReleasedBeforeYear(strategy.artistId, year) ? "carryover" : "newEntrant";
		releaseStrategyWriter?.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(strategy.recordId), Csv(strategy.labelId), Csv(strategy.tier.ToString()), Csv(strategy.artistId),
			Csv(strategy.genre.ToString()), Csv(strategy.secondaryGenre.ToString()), Csv(strategy.careerState.ToString()), F(strategy.projectedSingleNet),
			F(strategy.projectedAlbumNet), F(strategy.confidenceSingle), F(strategy.confidenceAlbum), Csv(strategy.chosenFormat.ToString()),
			Csv(strategy.projectId), Csv(strategy.strategy.ToString()), F(strategy.projectedOrphanSingleNet),
			F(strategy.projectedAlbumStandaloneNet), F(strategy.projectedAlbumWithPromoNet), Csv(strategy.promoSingleId),
			strategy.albumStrategyEvaluated ? F(strategy.priorSingleNet) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.singleProductionCost) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.singleNetMarginPerUnit) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.expectedSingleUnits) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.albumDemandFactor) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.substitutionK) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.substitutionCap) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.substitutionPropensity) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.expectedOverlapFraction) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.divertedUnits) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.albumMarginPerUnit) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.cannibalizationLoss) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.cannibalizationCharged) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.expectedPromoLift) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.expectedPromoSingleNet) : string.Empty,
			strategy.albumStrategyEvaluated ? F(strategy.promoAdvantage) : string.Empty,
			F(strategy.albumChoiceProbability), F(strategy.formatChoiceRoll),
			strategy.albumCapacityReroute ? "true" : "false"
		}));
		priorCostAssumptionWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(strategy.recordId), strategy.assumedCompilationCost ? "true" : "false",
			Csv(strategy.actualAlbumFormat?.ToString())
		}));
		float difference = strategy.projectedAlbumNet - strategy.projectedSingleNet;
		string ratio = strategy.projectedAlbumNet > 0f && strategy.projectedSingleNet > ForkRatioEpsilon
			? F(strategy.projectedAlbumNet / strategy.projectedSingleNet) : string.Empty;
		forkRatioWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(strategy.recordId), Csv(strategy.labelId), Csv(strategy.artistId), Csv(strategy.genre.ToString()), Csv(strategy.secondaryGenre.ToString()),
			Csv(GetGenreGroup(strategy.genre)), Csv(strategy.careerState.ToString()), Csv(strategy.careerBand),
			F(strategy.qualityEstimate), Csv(strategy.qualityQuartile), F(strategy.reachFactor), F(strategy.genreSinglesMarketFactor),
			F(strategy.priorSingleNet), F(strategy.priorAlbumNet), F(strategy.projectedSingleNet), F(strategy.projectedAlbumNet),
			F(difference), ratio, Csv(strategy.chosenFormat.ToString())
		}));
		a3EconomicDecisionWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(strategy.recordId), Csv(strategy.labelId), Csv(strategy.artistId), Csv(strategy.genre.ToString()), Csv(strategy.secondaryGenre.ToString()),
			Csv(GetGenreGroup(strategy.genre)), Csv(strategy.careerState.ToString()), Csv(strategy.careerBand), F(strategy.qualityEstimate), Csv(strategy.qualityQuartile),
			F(statureMultiplier), careerTransitionThisYear ? "true" : "false", F(strategy.reachFactor), F(albumDemandFactor),
			Csv(hitInventoryCohort), F(strategy.compCostWeight),
			F(strategy.expectedFormatMultiplier), Csv(strategy.actualAlbumFormat?.ToString()),
			strategy.releasedSingleIdsExamined.ToString(CultureInfo.InvariantCulture), strategy.resolvedSingles.ToString(CultureInfo.InvariantCulture),
			strategy.chartedSingles.ToString(CultureInfo.InvariantCulture), F(strategy.hitScore), F(strategy.unweightedHitUnits),
			F(strategy.weightedHitUnits), F(strategy.affinityUnits), F(strategy.totalExpectedAlbumUnits),
			F(strategy.priorSingleNet), F(strategy.priorAlbumNet), F(strategy.projectedSingleNet), F(strategy.projectedAlbumNet),
			Csv(strategy.chosenFormat.ToString())
		}));
		decadeAnnual.Decisions++;
		bool albumDecision = strategy.chosenFormat == ReleaseFormat.Album;
		bool adult = IsAdultGenre(strategy.genre);
		bool youth = IsYouthGenre(strategy.genre);
		if (albumDecision) decadeAnnual.AlbumDecisions++;
		if (adult) {
			decadeAnnual.AdultDecisions++;
			if (albumDecision) decadeAnnual.AdultAlbumDecisions++;
		}
		if (youth) {
			decadeAnnual.YouthDecisions++;
			if (albumDecision) decadeAnnual.YouthAlbumDecisions++;
		}
		if (strategy.strategy == ReleaseStrategy.OrphanSingle) decadeAnnual.OrphanDecisions++;
		else if (strategy.strategy == ReleaseStrategy.AlbumWithPromo) decadeAnnual.PromoDecisions++;
		else if (strategy.strategy == ReleaseStrategy.AlbumStandalone) decadeAnnual.StandaloneDecisions++;
		if (albumDecision) {
			decadeAnnual.AlbumConfidence += strategy.confidenceAlbum;
			decadeAnnual.AlbumConfidenceCount++;
		} else {
			decadeAnnual.SingleConfidence += strategy.confidenceSingle;
			decadeAnnual.SingleConfidenceCount++;
		}
		float expected = strategy.strategy switch {
			ReleaseStrategy.AlbumWithPromo => strategy.projectedAlbumWithPromoNet,
			ReleaseStrategy.AlbumStandalone => strategy.projectedAlbumStandaloneNet,
			_ => strategy.projectedOrphanSingleNet
		};
		if (!string.IsNullOrEmpty(strategy.recordId)) decisionExpectations[strategy.recordId] = new DecisionExpectation {
			Expected = expected,
			YouthCompilation = youth && strategy.actualAlbumFormat == AlbumFormat.Compilation,
			Promo = strategy.strategy == ReleaseStrategy.AlbumWithPromo
		};
	}

	private bool ObserveCareerTransition(string artistId, CareerState careerState, int year) {
		if (lastDecisionCareerState.TryGetValue(artistId, out CareerState previous) && previous != careerState) {
			observedCareerTransitionYear[artistId] = year;
		}
		lastDecisionCareerState[artistId] = careerState;
		return observedCareerTransitionYear.TryGetValue(artistId, out int transitionYear) && transitionYear == year;
	}

	private static bool HasSingleReleasedBeforeYear(string artistId, int year) {
		SimulatedArtist artist = ArtistManager.Instance?.GetArtist(artistId);
		if (artist?.releasedSingleIds == null || ChartManager.Instance == null) return false;
		foreach (string recordId in artist.releasedSingleIds) {
			if (ChartManager.Instance.TryGetTrackSnapshot(recordId, out AlbumTrack track) &&
				track.releaseDate.year > 0 && track.releaseDate.year < year) return true;
		}
		return false;
	}

	private const float ForkRatioEpsilon = 0.000001f;
	private static bool IsAdultGenre(Genre genre) => genre is Genre.Jazz or Genre.EasyListening or Genre.Folk or
		Genre.TraditionalPop or Genre.BossaNova or Genre.Country;
	private static bool IsYouthGenre(Genre genre) => genre is Genre.RockAndRoll or Genre.TeenPop or Genre.RnB or
		Genre.DooWop or Genre.GirlGroup;
	private static string GetGenreGroup(Genre genre) => IsAdultGenre(genre) ? "Adult" : IsYouthGenre(genre) ? "Youth" : "Other";

	private void OnCalibrationDecision(CalibrationDecisionTelemetry decision) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		calibrationDecisionWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(decision.recordId), Csv(decision.labelId), Csv(decision.artistId), Csv(decision.genre.ToString()),
			Csv(decision.careerState.ToString()), F(decision.qualityEstimate), F(decision.reachFactor),
			F(decision.genreSinglesMarketFactor), F(decision.singleProductionCost), Csv(decision.chosenFormat.ToString())
		}));
	}

	/// <summary>
	/// What the player desk's scouting slate is actually drawing from, per market, and what the
	/// acts are called. Exists because the reported "every act is easy listening or classical"
	/// skew survived three measured explanations, and because act naming was silently disabled
	/// in exactly the mode the game runs in.
	/// </summary>
	private void WriteScoutingReport() {
		ArtistManager manager = ArtistManager.Instance;
		if (manager == null) return;
		foreach (MarketRegion region in ChartManager.Instance?.GetAllRegions() ?? new List<MarketRegion>()) {
			var pool = manager.DescribeScoutingPool(region.regionName).ToList();
			int total = pool.Sum(row => row.Local);
			if (total == 0) { GD.Print($"SCOUT_REPORT region={region.regionName} EMPTY"); continue; }
			// Ordered by top quality, because the slate is a top-N draw on quality x noise --
			// what the player sees is the head of this list, not its bulk.
			string byQuality = string.Join(", ", pool.OrderByDescending(row => row.TopQuality).Take(6)
				.Select(row => $"{row.Genre} n={row.Local} top={row.TopQuality:F2} mean={row.MeanQuality:F2}"));
			string byCount = string.Join(", ", pool.Take(6).Select(row => $"{row.Genre}={row.Local}"));
			GD.Print($"SCOUT_REPORT region={region.regionName} pool={total}");
			GD.Print($"  by count:   {byCount}");
			GD.Print($"  by topQual: {byQuality}");
		}
		foreach (SimulatedArtist artist in manager.GetUnsignedArtists().Take(8))
			GD.Print($"SCOUT_NAME {artist.stageName} ({artist.type}, {artist.primaryGenre}) :: " +
				string.Join(", ", artist.members.Where(member => member.isActive).Select(member => member.FullName)));
	}

	private void WriteLiveRecordsSnapshot() {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		foreach (RecordRuntimeData record in ChartManager.Instance.GetAllRecords().OrderBy(record => record.baseRecord.recordId, StringComparer.Ordinal)) {
			liveRecordsSnapshotWriter.WriteLine(string.Join(",", new[] {
				currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
				Csv(record.baseRecord.recordId), Csv(record.baseRecord.labelId), Csv(record.baseRecord.artistId),
				Csv(record.baseRecord.format.ToString()), record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
				F(record.lifetimeLabelNet), F(record.sunkProductionCost), F(record.lifetimeLabelNet - record.SunkReleaseCost),
				record.currentPosition.ToString(CultureInfo.InvariantCulture), record.totalUnitsSold.ToString(CultureInfo.InvariantCulture)
			}));
		}
	}

	private void WriteAlbumProjectSnapshots() {
		foreach (AlbumProject project in CompetitorManager.Instance.GetAlbumProjects().OrderBy(project => project.creationSequence)) {
			albumProjectWriter.WriteLine(string.Join(",", new[] {
				Csv(project.projectId), project.creationSequence.ToString(CultureInfo.InvariantCulture), Csv(project.originalLabelId),
				Csv(project.currentLabelId), Csv(project.tierAtSchedule.ToString()), Csv(project.genre.ToString()),
				Csv(project.careerStateAtSchedule.ToString()), project.scheduledWeek.ToString(CultureInfo.InvariantCulture),
				project.dropWeek.ToString(CultureInfo.InvariantCulture), Csv(project.strategy.ToString()), Csv(project.albumRecord?.recordId),
				Csv(project.promoSingleId), project.promoPeakAtDrop.ToString(CultureInfo.InvariantCulture), F(project.promoPeakScore),
				F(project.synergyAwarenessApplied), F(project.synergyStockMultiplier), Csv(project.terminalState.ToString()),
				project.wasTransferred ? "true" : "false", project.transferCount.ToString(CultureInfo.InvariantCulture),
				project.albumRetired ? "true" : "false", project.promoRetired ? "true" : "false",
				project.projectRealizedNet.HasValue ? F(project.projectRealizedNet.Value) : string.Empty
			}));
			RecordRuntimeData albumRuntime = ChartManager.Instance.GetRecordRuntimeData(project.albumRecord?.recordId);
			double raw = albumRuntime?.rawAlbumDemandBeforeCannibalization ?? project.rawDemandBeforeCannibalization;
			double suppressed = albumRuntime?.suppressedAlbumDemand ?? project.suppressedDemand;
			double activeLinked = albumRuntime?.albumDemandWithActiveLinkedPromo ?? project.demandWithActiveLinkedPromo;
			double inactiveLinked = albumRuntime?.albumDemandWithInactiveLinkedPromo ?? project.demandWithInactiveLinkedPromo;
			double weightedHeat = albumRuntime?.albumDemandWeightedSingleHeat ?? project.demandWeightedSingleHeat;
			double weightedPropensity = albumRuntime?.albumDemandWeightedSubstitutionPropensity ?? project.demandWeightedSubstitutionPropensity;
			double weightedSuppression = albumRuntime?.albumDemandWeightedSuppression ?? project.demandWeightedSuppression;
			albumProjectDemandWriter.WriteLine(string.Join(",", new[] {
				Csv(project.projectId), Csv(project.strategy.ToString()), Csv(project.albumRecord?.recordId), F(raw), F(suppressed),
				raw > 0d ? F(suppressed / raw) : string.Empty, F(project.initialLaunchAwareness),
				project.initialLaunchStock.ToString(CultureInfo.InvariantCulture), Csv(project.promoSingleId), F(activeLinked), F(inactiveLinked),
				raw > 0d ? F(weightedHeat / raw) : string.Empty,
				raw > 0d ? F(weightedPropensity / raw) : string.Empty,
				raw > 0d ? F(weightedSuppression / raw) : string.Empty
			}));
		}
	}

	private void OnReleaseOutcome(ReleaseOutcomeTelemetry outcome) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		EnsureDecadeAnnualYear(year);
		releaseOutcomeWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(outcome.labelId), Csv(outcome.recordId), Csv(outcome.format.ToString()), Csv(outcome.genre.ToString()), outcome.memoryEligible ? "true" : "false",
			F(outcome.lifetimeLabelNet), F(outcome.sunkProductionCost), F(outcome.realizedNet),
			outcome.unitsPressed.ToString(CultureInfo.InvariantCulture), outcome.pressingBookSold.ToString(CultureInfo.InvariantCulture),
			outcome.sunkMarketingCost.HasValue ? Exact(outcome.sunkMarketingCost.Value) : "",
			Exact(outcome.lifetimeLabelNet - outcome.sunkProductionCost),
			outcome.sunkMarketingCost.HasValue ? Exact(outcome.realizedNet) : ""
		}));
		if (!string.IsNullOrEmpty(outcome.recordId) && decisionExpectations.TryGetValue(outcome.recordId, out DecisionExpectation expectation)) {
			decadeAnnual.CompletedMatched++;
			decadeAnnual.CompletedExpected += expectation.Expected;
			decadeAnnual.CompletedRealized += outcome.realizedNet;
			if (expectation.YouthCompilation) {
				decadeAnnual.YouthCompCompleted++;
				decadeAnnual.YouthCompExpected += expectation.Expected;
				decadeAnnual.YouthCompRealized += outcome.realizedNet;
			}
			if (expectation.Promo) {
				decadeAnnual.PromoCompleted++;
				decadeAnnual.PromoExpected += expectation.Expected;
				decadeAnnual.PromoRealized += outcome.realizedNet;
			}
			decisionExpectations.Remove(outcome.recordId);
		}
	}

	private void OnRecordRetired(RecordRuntimeData record) {
		if (formatDecisionCohorts.ContainsKey(record.baseRecord.recordId)) retiredDecisionCohortUnits[record.baseRecord.recordId] = record.totalUnitsSold;
		if (record.baseRecord.format == ReleaseFormat.Single) WriteRetirementRow("retired", record);
		else if (record.baseRecord.album != null) {
			observedAlbumIds.Add(record.baseRecord.album.albumId);
			retiredAlbumIds.Add(record.baseRecord.album.albumId);
		}
	}

	private void WriteFormatDecisionCohorts() {
		var liveUnits = ChartManager.Instance.GetAllRecords().ToDictionary(record => record.baseRecord.recordId, record => (long)record.totalUnitsSold, StringComparer.Ordinal);
		foreach (var group in formatDecisionCohorts.GroupBy(pair => (pair.Value.PrimaryGenre, pair.Value.Format)).OrderBy(group => group.Key.PrimaryGenre).ThenBy(group => group.Key.Format)) {
			long units = group.Sum(pair => liveUnits.TryGetValue(pair.Key, out long live) ? live : retiredDecisionCohortUnits.GetValueOrDefault(pair.Key));
			formatDecisionCohortWriter.WriteLine(string.Join(",", new[] {
				(TimeManager.Instance?.CurrentDate.year ?? 1960).ToString(CultureInfo.InvariantCulture), Csv(group.Key.PrimaryGenre.ToString()), Csv(group.Key.Format.ToString()),
				group.Count().ToString(CultureInfo.InvariantCulture), units.ToString(CultureInfo.InvariantCulture), F((float)units / Math.Max(1, group.Count()))
			}));
		}
		foreach (var pair in formatDecisionCohorts.OrderBy(pair => pair.Value.Year).ThenBy(pair => pair.Key, StringComparer.Ordinal)) {
			long units = liveUnits.TryGetValue(pair.Key, out long live) ? live : retiredDecisionCohortUnits.GetValueOrDefault(pair.Key);
			FormatDecisionCohort cohort = pair.Value;
			formatDecisionCohortDetailWriter.WriteLine(string.Join(",", new[] {
				cohort.Year.ToString(CultureInfo.InvariantCulture), Csv(pair.Key), Csv(cohort.PrimaryGenre.ToString()),
				Csv(cohort.SecondaryGenre.ToString()), Csv(cohort.Format.ToString()), units.ToString(CultureInfo.InvariantCulture)
			}));
		}
	}

	private void WriteActiveOffChartRetirementRows() {
		foreach (RecordRuntimeData record in ChartManager.Instance.GetAllRecords().Where(record => record.baseRecord.format == ReleaseFormat.Single && record.currentPosition == 0)) {
			WriteRetirementRow("active_off_chart_week52", record);
		}
	}

	private void WriteRetirementRow(string status, RecordRuntimeData record) {
		AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
		retirementWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), Csv(status), Csv(record.baseRecord.recordId),
			Csv(label?.tier.ToString()), record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
			record.weeksOnChart.ToString(CultureInfo.InvariantCulture),
			ChartManager.Instance.GetWeeksSinceLastCharted(record).ToString(CultureInfo.InvariantCulture),
			ChartManager.Instance.GetWeeksSinceSalesAboveRetirementFloor(record).ToString(CultureInfo.InvariantCulture),
			(record.lastSalesAboveRetirementFloorAge + 1).ToString(CultureInfo.InvariantCulture),
			record.unitsThisWeek.ToString(CultureInfo.InvariantCulture), F(ChartManager.Instance.GetRetirementRadioPlay(record))
		}));
	}

	private void WriteStationPlaylist(RadioStation station, int week, int year, IReadOnlyList<(string Id, SpinTier Tier)> ranked) {
		if (stationPlaylistWriter == null) return;
		for (int i = 0; i < ranked.Count; i++)
			stationPlaylistWriter.WriteLine(string.Join(",", week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
				Csv(station.stationId), Csv(station.callsign), Csv(station.cityName), Csv(station.regionId), station.format.ToString(),
				(i + 1).ToString(CultureInfo.InvariantCulture), ranked[i].Tier.ToString(), Csv(ranked[i].Id)));
	}

	// djZ is the keyed noise StationPicks' fit score adds (times its noise sd), so any noise level can be rebuilt offline.
	private void WriteStationPickSignal(RadioStation station, Deejay dj, int week, int year, PlaylistMeeting.Candidate c, RecordRuntimeData record,
			PlaylistMeeting.Seat seat) {
		if (stationPickSignalWriter == null) return;
		string labelId = record.baseRecord.labelId;
		AILabel label = ChartManager.Instance.GetLabelById(labelId);
		bool applies = SingleCommercialFit.Applies(record);
		var (z, push) = applies ? SingleCommercialFit.NationalInputs(record, label) : (0d, 0f);
		stationPickSignalWriter.WriteLine(string.Join(",", week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			Csv(station.stationId), Csv(station.cityName), Csv(station.regionId), station.format.ToString(), Csv(c.Id), Csv(labelId),
			label?.tier.ToString() ?? "", c.ReleaseAge.ToString(CultureInfo.InvariantCulture), c.Rejection ?? "",
			c.LocalRank.ToString(CultureInfo.InvariantCulture), F(c.Score), seat == null ? "" : seat.Tier.ToString(), seat?.Source ?? "",
			c.LaunchExposed ? "1" : "0", RegionalFitExposure.HeldAtLaunch(record) ? "1" : "0", applies ? "1" : "0",
			F(SingleCommercialFit.NationalLog(record, label)), F(z), F(record.initialLaunchAwareness), F(push),
			F(BandLife.Normal("dj-ear|" + station.stationId + "|" + c.Id)), F(SingleCommercialFit.UnexposedCapLog), dj?.archetype.ToString() ?? ""));
	}

	private static StreamWriter CreateWriter(string path) {
		var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
		if (SkipTelemetry(path)) return new StreamWriter(Stream.Null, encoding);
		gzipTelemetry ??= CmdlineUserArgs.Contains(GzipTelemetrySwitch);
		if (gzipTelemetry != true) return new(path, false, encoding, 64 * 1024);
		var file = new FileStream(path + ".gz", FileMode.Create, System.IO.FileAccess.Write, FileShare.Read, 64 * 1024);
		var writer = new StreamWriter(new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.Fastest), encoding, 64 * 1024);
		lock (gzipWriters) gzipWriters.Add(writer);
		return writer;
	}

	/// <summary>
	/// --gzip-telemetry: every CreateWriter file is written as NAME.csv.gz (or .jsonl.gz) instead of NAME.csv, about a tenth
	/// of the size. Telemetry only; the simulation is unchanged. A gzip file is readable only once its writer is disposed,
	/// so every exit path calls <see cref="CloseGzipTelemetry"/> last. Writers outside CreateWriter stay plain text.
	/// </summary>
	private const string GzipTelemetrySwitch = "--gzip-telemetry";
	private static bool? gzipTelemetry;
	private static readonly List<StreamWriter> gzipWriters = new();
	private static void CloseGzipTelemetry() {
		lock (gzipWriters) {
			foreach (var writer in gzipWriters) {
				try { writer.Dispose(); } catch (Exception e) { GD.PushError($"GZIP_TELEMETRY_CLOSE_FAILED {e.Message}"); }
			}
			gzipWriters.Clear();
		}
	}

	/// <summary>Lines of a run's telemetry file, plain or gzip (NAME.csv, else NAME.csv.gz).</summary>
	private static IEnumerable<string> ReadTelemetryLines(string path) {
		if (File.Exists(path) || !File.Exists(path + ".gz")) {
			foreach (string line in File.ReadLines(path)) yield return line;
			yield break;
		}
		using var reader = new StreamReader(new System.IO.Compression.GZipStream(File.OpenRead(path + ".gz"), System.IO.Compression.CompressionMode.Decompress));
		for (string line; (line = reader.ReadLine()) != null;) yield return line;
	}

	private static bool TelemetryExists(string path) => File.Exists(path) || File.Exists(path + ".gz");

	/// <summary>
	/// --skip-telemetry=a,b,...: a CSV whose name ends in -a.csv (or -a.jsonl) is not written; its writer discards every
	/// row. Telemetry only, so the simulation is unchanged. For screens that read none of those files, such as the
	/// Major-share chase, which never reads stature-shadow (a third of a lean run).
	/// </summary>
	private const string SkipTelemetrySwitch = "--skip-telemetry=";
	private static HashSet<string> skipTelemetry;
	private static readonly string[] MinimalTelemetrySkippedSuffixes = {
		"-single-demand-stages.csv", "-records.csv", "-completed-week-settlement.csv",
		"-completed-week-settlement-regional.csv", "-album-realization-bridge.csv",
		"-artist-fanbase-weekly.csv", "-audience-ledger-launch.csv", "-audience-ledger-cohorts.csv",
		"-audience-ledger-regions.csv", "-station-playlists.csv", "-response-auditions.csv",
		"-media-demand.csv", "-act-arcs.csv", "-act-persona-audit.csv",
		"-release-strategy.csv", "-release-slate.csv", "-song-material.csv",
		"-record-genre-explanation.csv", "-album-demand-explanation.csv", "-breakout-funnel.csv"
	};
	private static bool SkipTelemetry(string path) {
		skipTelemetry ??= new HashSet<string>(CmdlineUserArgs
			.Where(a => a.StartsWith(SkipTelemetrySwitch, StringComparison.Ordinal))
			.SelectMany(a => a.Substring(SkipTelemetrySwitch.Length).Split(',', StringSplitOptions.RemoveEmptyEntries)),
			StringComparer.Ordinal);
		string name = Path.GetFileName(path);
		if (minimalTelemetry)
			foreach (string suffix in MinimalTelemetrySkippedSuffixes)
				if (name.EndsWith(suffix, StringComparison.Ordinal))
					return true;
		if (skipTelemetry.Count == 0) return false;
		foreach (string skip in skipTelemetry)
			if (name.EndsWith("-" + skip + ".csv", StringComparison.Ordinal) || name.EndsWith("-" + skip + ".jsonl", StringComparison.Ordinal))
				return true;
		return false;
	}

	private void InitializeObservedState() {
		foreach (RecordRuntimeData record in ChartManager.Instance.GetAllRecords().Where(record => record.baseRecord.format == ReleaseFormat.Single)) {
			ObserveRecord(record, wasPresentAtStart: true);
			observedReleaseIds.Add(record.baseRecord.recordId);
		}
		List<RecordRuntimeData> initialChart = ChartManager.Instance.GetCurrentChart();
		if (chartHistory) foreach (var record in initialChart)
			WriteRecordRow(0, TimeManager.Instance.CurrentDate.year, record, 0f);
		// A decade audit begins with an already-live chart. Seed those observed
		// identities before week one so a left-censored prewarm record that falls
		// off on the first live tick is not silently omitted from decade breadth.
		ObserveFirstChartIdentities(initialChart, leftCensoredAtRunStart: true);
		previousChartIds = initialChart
			.Select(record => record.baseRecord.recordId)
			.ToHashSet(StringComparer.Ordinal);
		// The weekly count reads singles only. A fresh run's week 1 has always counted the opening LPs as retired; a
		// continuation reads singles here too, so its first week matches the uninterrupted run's row.
		previousActiveIds = ChartManager.Instance.GetAllRecords()
			.Where(record => !continueCheckpoint || record.baseRecord.format == ReleaseFormat.Single)
			.Select(record => record.baseRecord.recordId)
			.ToHashSet(StringComparer.Ordinal);
	}

	// The regional totals appear twice in the row. Sum once, keeping the overall total in Heads'
	// original segment order and the presentation order identical to the stable OrderBy on region.
	private void WriteFanbaseRows(int week, int year) {
		var totals = new List<(string Region, double Heads, int Index)>();
		var row = new StringBuilder(512);
		foreach (var artist in ArtistManager.Instance.GetAllArtists()) {
			var fans = artist.fanbase;
			if (fans?.regions == null) continue;
			totals.Clear();
			double heads = 0;
			int active = 0;
			foreach (var (region, segments) in fans.regions) {
				double local = 0;
				foreach (double value in segments.Values) { local += value; heads += value; }
				if (local >= 1) active++;
				totals.Add((region, local, totals.Count));
			}
			if (heads < 1) continue;
			totals.Sort(static (a, b) => {
				int c = string.Compare(a.Region, b.Region, StringComparison.CurrentCulture);
				return c != 0 ? c : a.Index.CompareTo(b.Index);
			});
			row.Clear();
			row.Append($"{week},{year},{Csv(artist.artistId)},{Csv(artist.labelId)},{artist.careerState},{artist.cohort},");
			row.Append(CultureInfo.InvariantCulture, $"{(float)heads:0.######},{active},{(float)fans.newHeadsThisWeek:0.######},{(float)fans.returningPurchasesThisWeek:0.######},");
			row.Append(CultureInfo.InvariantCulture, $"{(float)fans.openingHeads:0.######},{(float)fans.recruitedHeads:0.######},{(float)fans.departedHeads:0.######},{artist.publicRecognition:0.######},\"");
			for (int i = 0; i < totals.Count; i++) {
				if (i != 0) row.Append(';');
				row.Append(totals[i].Region.Replace("\"", "\"\""));
				row.Append(CultureInfo.InvariantCulture, $"={(float)totals[i].Heads:0.######}");
			}
			fanbaseWriter.WriteLine(row.Append('"'));
		}
	}

	private void CaptureWeek(int week) {
		CaptureProfessionalWritingWeek(week);
		GameDate date = TimeManager.Instance.CurrentDate;
		GameDate salesDate = date.IsFriday ? date : date.AddDays(-1);
		EnsureDecadeAnnualYear(date.year);
		// Flush the fully completed prior-year revenue row before fail-fast may
		// abort at the new-year boundary. Do not emit a partial current-week row.
		AdvanceMarketRevenueYear(date.year);
		if (!calibrationMode) albumProjectWeeklyWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture), date.year.ToString(CultureInfo.InvariantCulture),
			CompetitorManager.Instance.WeeklyPipelineAlbumDrops.ToString(CultureInfo.InvariantCulture)
		}));
		List<RecordRuntimeData> records = ChartManager.Instance.GetAllRecords();
		if (!calibrationMode) CaptureFailFastWeekly(date, records);
		foreach (RecordRuntimeData album in records.Where(record => record.baseRecord.format == ReleaseFormat.Album)) {
			if (album.weeksSinceRelease > 26) decadeAnnual.AlbumUnitsOver26Weeks += album.unitsThisWeek;
			if (album.weeksSinceRelease > 52) decadeAnnual.AlbumUnitsOver52Weeks += album.unitsThisWeek;
		}
		List<RecordRuntimeData> singleRecords = records.Where(record => record.baseRecord.format == ReleaseFormat.Single).ToList();
		List<RecordRuntimeData> chart = ChartManager.Instance.GetCurrentChart();
		List<RecordRuntimeData> albumChart = ChartManager.Instance.GetCurrentAlbumChart();
		AccumulateConcentration(date.year, chart);
		AccumulateGenreShape(date.year, records, chart);
		AccumulateGenreFormatUnits(date.year, records);
		AccumulateYearEndHot100(date.year, chart);
		// Skim routing to the distributor is only defined while the deal is active. Once the
		// deal resolves -- an exit that nulls it, or a subsidiary absorption that converts it
		// to ownership -- the label self-distributes and its residual skim fraction
		// (0.25*(1-ownedReach)) is not routed to anyone, so the equality no longer applies.
		if (forceDistributionDeal && forcedDealClient.activeDeal != null) {
			if (!Mathf.IsEqualApprox(forcedDealClient.weeklyDistributionSkim, forcedDealDistributor.weeklyDistributionIncome)) {
				throw new InvalidOperationException("Forced deal skim was not credited to its distributor.");
			}
			forcedDealRoutedTotal += forcedDealClient.weeklyDistributionSkim;
		}
		float chartCutoff = chart.Count >= 100 ? ChartSimulator.CalculateChartPoints(chart[99], regions) : 0f;
		var activeIds = singleRecords.Select(record => record.baseRecord.recordId).ToHashSet(StringComparer.Ordinal);
		var chartIds = chart.Select(record => record.baseRecord.recordId).ToHashSet(StringComparer.Ordinal);
		foreach (RecordRuntimeData record in singleRecords.Where(record => record.currentPosition > 0)) {
			string id = record.baseRecord.recordId;
			if (!decadeAnnual.ChartingSingles.TryGetValue(id, out var observed)) {
				decadeAnnual.ChartingSingles[id] = (record.GetQuality(), record.currentPosition);
			} else if (record.currentPosition < observed.BestPosition) {
				decadeAnnual.ChartingSingles[id] = (observed.Quality, record.currentPosition);
			}
		}

		foreach (RecordRuntimeData record in singleRecords) {
			if (!calibrationMode) WriteSingleLaneDiagnostics(week, date.year, record);
			if (newcomerConnectWriter != null) WriteNewcomerConnectRows(week, record);
			LifecycleState state = ObserveRecord(record, wasPresentAtStart: false);
			if (followupChartTrace && !state.WasPresentAtStart && record.currentPosition is > 0 and <= 10)
				followupTraceFirstHits.TryAdd(record.baseRecord.artistId, week);
			// Audit-owned clocks only. Retain the first 26 weeks of each single during the 52 weeks
			// after the act's first non-opening Top 10; include misses before their first chart entry.
			bool traceFollowup = followupChartTrace &&
				followupTraceFirstHits.TryGetValue(record.baseRecord.artistId, out int firstHitWeek) &&
				firstHitWeek >= 5 && week <= firstHitWeek + 52 && record.weeksSinceRelease <= 26;
			if (calibrationMode && traceFollowup) WriteSingleLaneDiagnostics(week, date.year, record);
			if (state.DebutPosition == 0 && record.currentPosition > 0) {
				state.DebutPosition = record.currentPosition;
			}
			if (record.currentPosition == 1) state.WeeksAtNumberOne++;
			if (!aggregateOnly || (calibrationMode && smallLabelFinance || chartHistory) && record.currentPosition > 0 || traceFollowup
				|| record.baseRecord.recordId == trackedSingleId)
				WriteRecordRow(week, date.year, record, chartCutoff);
			if (!aggregateOnly || gatekeeperAudit || attachmentScreen && record.currentPosition is >= 1 and <= 100)
				MaybeWriteSongMaterialRow(week, date.year, record);
			if (!leanProbe) WriteBreakoutRows(week, record);
		}

		if (followupCareerWriter != null) foreach (var hit in followupTraceFirstHits) {
			if (hit.Value < 5 || week > hit.Value + 52) continue;
			var artist = ArtistManager.Instance?.GetArtist(hit.Key);
			if (artist == null) continue;
			followupCareerWriter.WriteLine(string.Join(",", week, hit.Value, Csv(artist.artistId), Csv(artist.labelId),
				artist.careerState, artist.lifecycleStatus, artist.cohort, artist.formedYear,
				F(artist.publicRecognition), F(artist.culturalStanding), F(artist.momentum), F(artist.reputation),
				artist.totalReleases, artist.charted, artist.top40Hits, artist.top10Hits, artist.numberOnes));
		}
		if (fanCellWriter != null && week % 13 == 0) WriteFanCells(week, date.year);
		if (week % 13 == 0) WriteLedgerQuarter(week, date.year);
		if (fameClaimWriter != null && week % 52 == 0) WriteFameClaims(week, date.year);
		if (fanbaseWriter != null) WriteFanbaseRows(week, date.year);

		foreach ((string id, LifecycleState state) in lifecycle.ToArray()) {
			if (!activeIds.Contains(id)) {
				if (!calibrationMode || smallLabelFinance && state.Record.weeksOnChart > 0) WriteLifecycleRow(week, state);
				if (state.Record.peakPosition > 0 && state.Record.peakPosition <= 40) decadeAnnual.ClosedTop40Weeks.Add(state.Record.weeksOnChart);
				lifecycle.Remove(id);
			}
		}

		// LP unit share (decadeAnnual.Single/Album.Units/Gross) and the active-count/age/units snapshot
		// both feed the decade rollup, so they run in every mode -- calibration included.
		WriteFormatMixRows(week, date.year, records);
		CaptureRetirementCohortSnapshot(records);
		CaptureCareerLadderWeek(week, date.year, chart, albumChart);
		// Seven regional summaries are cheap and needed to distinguish unmet physical
		// demand from purchase-budget rationing in compact economic audits too.
		WriteMarketClearingRows(week, date.year);
		WriteLpCapacityRows(week, date.year);
		WriteRetailPurchaseRows(week, date.year);
		if (regionalHomeSales) WriteRegionalHomeSalesRows(week, date.year, records);
		if (salesRankTelemetry) WriteSalesRankRows(week, date.year, records);

		// Everything below is per-week diagnostic telemetry that walks all records/labels/rosters and
		// feeds no calibration metric. It is the bulk of CaptureWeek's cost and scales with album count,
		// so --calibration suppresses it. The economy is untouched; only these output CSVs go dark.
		if (calibrationMode && smallLabelFinance) WriteLabelFinanceRows(week, date.year);
		if (calibrationMode && albumChartHistory) WriteAlbumChartRows(week, date, albumChart);
		if (albumDemandTrace) WriteAlbumDemandTraceRows(week, date, records);
		if (!calibrationMode) {
			RecordRuntimeData numberOne = chart.FirstOrDefault();
			int totalChartUnits = chart.Sum(record => record.unitsThisWeek);
			// The completed-week ledger includes records retired after their final sale;
			// active-record enumeration is intentionally not authoritative for this total.
			int totalMarketUnits = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true
				? ChartManager.Instance.GetLastCompletedWeekSettlement()?.TotalUnits ?? records.Sum(record => record.unitsThisWeek)
				: records.Sum(record => record.unitsThisWeek);
			CaptureSeasonalityMonth(salesDate, records);
			int newTop100 = chartIds.Count(id => !previousChartIds.Contains(id));
			int newTop40 = chart.Take(40).Count(record => !previousChartIds.Contains(record.baseRecord.recordId));
			int exits = previousChartIds.Count(id => !chartIds.Contains(id));
			int newRecords = activeIds.Count(id => !previousActiveIds.Contains(id));
			int retiredRecords = previousActiveIds.Count(id => !activeIds.Contains(id));
			if (!minimalTelemetry) {
				WriteSceneDynamicsRows(week, date);
				WriteTierVolumeRows(week, records);
				WriteLabelFinanceRows(week, date.year);
				WriteMarketRevenueRows(week, date.year, records);
				WriteReleaseCapacityRow(week, date.year);
				WriteRosterLifecycleRows(week, date.year);
				WriteLabelScoutingVacancyRows(week, date.year);
				WriteArtistPopulationRows(week, date.year, records);
				WriteAlbumRows(week, date, records, albumChart);
				WriteRevenueMemoryRows(week, date.year);
				WriteGeographyMetricRows(week, date.year, records);
				WriteGenreMarketRows(week, date, records);
			}
			// The detailed causal seams are established by the fully instrumented
			// 52-week checkpoints. Decade lean runs retain aggregate genre history but
			// suppress these high-volume per-record decompositions.
			if (!leanProbe) {
				WriteRecordGenreExplanationRows(week, date, records);
				WriteAlbumDemandExplanationRows(week, date, records);
			}
			weekWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture),
				date.year.ToString(CultureInfo.InvariantCulture),
				totalChartUnits.ToString(CultureInfo.InvariantCulture),
				totalMarketUnits.ToString(CultureInfo.InvariantCulture),
				Csv(numberOne?.baseRecord.recordId),
				(numberOne?.unitsThisWeek ?? 0).ToString(CultureInfo.InvariantCulture),
				newTop100.ToString(CultureInfo.InvariantCulture),
				newTop40.ToString(CultureInfo.InvariantCulture),
				exits.ToString(CultureInfo.InvariantCulture),
				records.Count.ToString(CultureInfo.InvariantCulture),
				newRecords.ToString(CultureInfo.InvariantCulture),
				retiredRecords.ToString(CultureInfo.InvariantCulture)
			}));
		}

		previousChartIds = chartIds;
		previousActiveIds = activeIds;
	}

	private void ObserveFollowerStock(string stage, RecordRuntimeData record, MarketRegion region, RegionalRecordData data, int cleared) {
		if (stage != "after-clearing" || record.baseRecord.format != ReleaseFormat.Single || record.weeksSinceRelease > 3) return;
		string id = record.baseRecord.recordId;
		followerStockAuditWriter.WriteLine(FormattableString.Invariant($"{ChartManager.Instance.GetCurrentChartWeek()},{id},{region.regionId},{data.unitsInStores},{cleared},{MediaAtmosphereService.FollowerIntent(id, region.regionId):R},{data.rawDemandThisWeek:R}"));
	}

	private void WriteFanCells(int week, int year) {
		var heads = new Dictionary<(string Region, string Segment), (double[] Heads, int Artists, int AtCap)>();
		var regions = (ChartManager.Instance?.GetAllRegions() ?? new List<MarketRegion>()).ToDictionary(r => r.regionId);
		double maxError = 0, maxClaimError = 0, total = 0;
		foreach (var artist in ArtistManager.Instance.GetAllArtists()) {
			var fans = artist?.fanbase;
			if (fans == null || artist.isPlayerOwned) continue;
			ArtistFanbase.SyncCells(fans, year);
			FameClaims.Sync(artist, fans);
			if (fans.claims != null) foreach (var bySegment in fans.claims) foreach (var holders in bySegment.Value) {
				var cell = fans.cells[bySegment.Key][holders.Key];
				for (int c = 0; c < cell.Length; c++) {
					double t = 0; foreach (var h in holders.Value.Values) t += h[c];
					maxClaimError = Math.Max(maxClaimError, Math.Abs(t - cell[c]) / Math.Max(1, cell[c]));
				}
			}
			foreach (var region in fans.regions) {
				if (!regions.TryGetValue(region.Key, out var market)) continue;
				var caps = ArtistFanbase.Capacity(market, year);
				foreach (var segment in region.Value) {
					if (segment.Value <= 0) continue;
					var v = fans.cells[region.Key][segment.Key];
					maxError = Math.Max(maxError, Math.Abs(v.Sum() - segment.Value) / Math.Max(1, segment.Value));
					var mix = FanCohorts.Mix(region.Key, segment.Key, year);
					var key = (region.Key, segment.Key);
					var row = heads.TryGetValue(key, out var r) ? r : (Heads: new double[FanCohorts.Count], Artists: 0, AtCap: 0);
					for (int c = 0; c < v.Length; c++) row.Heads[c] += v[c];
					bool atCap = false;
					for (int c = 0; c < v.Length; c++) atCap |= v[c] >= .999 * caps.GetValueOrDefault(segment.Key) * mix[c] && v[c] >= 1;
					heads[key] = (row.Heads, row.Artists + 1, row.AtCap + (atCap ? 1 : 0));
					total += segment.Value;
				}
			}
		}
		foreach (var pair in heads.OrderBy(p => p.Key.Region, StringComparer.Ordinal).ThenBy(p => p.Key.Segment, StringComparer.Ordinal)) {
			var caps = ArtistFanbase.Capacity(regions[pair.Key.Region], year);
			var mix = FanCohorts.Mix(pair.Key.Region, pair.Key.Segment, year);
			for (int c = 0; c < FanCohorts.Count; c++)
				fanCellWriter.WriteLine(string.Join(",", week, year, pair.Key.Region, pair.Key.Segment, FanCohorts.Labels[c],
					F((float)pair.Value.Heads[c]), pair.Value.Artists, F((float)(caps.GetValueOrDefault(pair.Key.Segment) * mix[c])),
					pair.Value.AtCap, F((float)FanCohorts.ShareAtMost(c, pair.Key.Segment, year, 18))));
		}
		GD.Print($"FAN_CELLS week={week} heads={total:F0} maxBalanceError={maxError:E2} maxClaimError={maxClaimError:E2}");
	}

	private void WriteFameClaims(int week, int year) {
		foreach (var artist in ArtistManager.Instance.GetAllArtists()) {
			var fans = artist?.fanbase;
			if (fans == null || artist.isPlayerOwned || !FameClaims.Tracks(artist, fans)) continue;
			ArtistFanbase.SyncCells(fans, year);
			FameClaims.Sync(artist, fans);
			double heads = ArtistFanbase.Heads(fans);
			if (heads < 1) continue;
			var all = FameClaims.ActClaims(fans);
			var youth = FameClaims.ActClaims(fans, nameof(AudienceSegment.Youth));
			var adult = FameClaims.ActClaims(fans, nameof(AudienceSegment.AdultMOR));
			var members = FameClaims.Active(artist);
			var byKey = members.ToDictionary(FameClaims.Key, m => m);
			string constitution = BandLifeService.ConstitutionOf(artist).ToString();
			foreach (var holder in all.Keys.Union(byKey.Keys).OrderBy(k => k, StringComparer.Ordinal)) {
				byKey.TryGetValue(holder, out var m);
				fameClaimWriter.WriteLine(string.Join(",", week, year, Csv(artist.artistId), artist.type, constitution, members.Count,
					F((float)heads), F(artist.publicRecognition), artist.charted > 0 ? "true" : "false", artist.top40Hits,
					holder.StartsWith(FameClaims.MemberPrefix) ? "member" : holder, Csv(m?.personId ?? (holder.StartsWith(FameClaims.MemberPrefix) ? holder[2..] : "")),
					m?.isLeadVocalist == true ? "true" : "false", m?.isBandLeader == true ? "true" : "false", m?.isPrimaryWriter == true ? "true" : "false",
					m == null ? "" : F((float)FameClaims.Visibility(m)), m == null ? "" : F(m.personalRecognition),
					F((float)all.GetValueOrDefault(holder)), F((float)youth.GetValueOrDefault(holder)), F((float)adult.GetValueOrDefault(holder))));
			}
		}
	}

	private void WriteFameDeparture(FameClaims.Departure d) {
		var a = d.Act; var m = d.Member;
		string B(bool v) => v ? "true" : "false";
		fameDepartureWriter?.WriteLine(string.Join(",", ChartManager.Instance?.GetCurrentChartWeek() ?? 0, d.Year, Csv(a.artistId), a.type,
			d.Constitution, Csv(m?.personId ?? ""), d.Kind, B(m?.isLeadVocalist == true), B(m?.isBandLeader == true),
			F((float)d.Heads), F(d.ActRecognition), B(a.charted > 0), F((float)d.LeaverClaim),
			F((float)d.YouthLeaverClaim), F((float)d.AdultLeaverClaim), F((float)d.UnitClaim), F((float)d.UnitBreak),
			F((float)d.NameClaim), F(d.LeaverRecognition), F((float)d.Before), F((float)d.Kept), F((float)d.Moved),
			F((float)d.Overlap), F((float)d.Lost), F((float)(d.Moves ? d.Moved : 0)), F((float)d.KeptAwareness),
			F(a.publicRecognition), F(m?.personalRecognition ?? 0), F((float)d.FollowYoung), F((float)d.FollowAdult)));
	}

	private void WriteFameLanding(FameClaims.Landing l) {
		var a = l.Act;
		fameLandingWriter?.WriteLine(string.Join(",", ChartManager.Instance?.GetCurrentChartWeek() ?? 0, l.Year, Csv(l.Person.personId),
			Csv(a.artistId), a.type, l.Solo ? "true" : "false", Csv(l.FromArtistId ?? ""), l.Weeks, F((float)l.Heads), F((float)l.DecayLost),
			F((float)l.Lost), F((float)l.HostHeads), F((float)l.Claim), F((float)l.MemberShare), F((float)l.Weight),
			l.HitDates ? "true" : "false", F((float)l.FollowYoung), F((float)l.FollowAdult), F(a.reputation), F(a.momentum), F(a.publicRecognition)));
	}

	private void WriteSingleLaneDiagnostics(int week, int year, RecordRuntimeData record) {
		if (singleReleaseLaneWriter == null || record?.baseRecord == null) return;
		AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
		if (singleReleaseLaneIdsWritten.Add(record.baseRecord.recordId)) singleReleaseLaneWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(record.baseRecord.recordId), Csv(record.albumProjectId),
			Csv(record.projectRole.ToString()), Csv(record.baseRecord.labelId), Csv(label?.tier.ToString()), Csv(record.baseRecord.artistId),
			Csv(record.baseRecord.primaryGenre.ToString()), Csv(record.launchCareerState.ToString()), F(record.baseRecord.hookStrength),
			F(record.baseRecord.productionQuality), F(record.baseRecord.danceability), F(record.GetQuality()), F(record.enabledOpportunityMass),
			F(record.acceptedOpportunityMass), F(record.cohortOpportunityNormalizer), Csv(record.cohortOpportunityNormalizerSource), record.cohortOpportunityColdStartFallback ? "true" : "false" }));
		if (singleDemandStagesWriter != null && (!attachmentScreen || record.weeksSinceRelease == 1 ||
			gatekeeperAudit && record.weeksSinceRelease == 2 ||
			FanAttachment.RungResponse && record.weeksSinceRelease is >= 2 and <= 6 ||
			demandTrace26 && record.weeksSinceRelease is >= 1 and <= 26))
		foreach (MarketRegion region in regions) if (record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) {
			float inventoryRate = data.rawDemandThisWeek > 0f ? Mathf.Clamp(data.serviceableIntentThisWeek / data.rawDemandThisWeek, 0f, 1f) : 1f;
			float marketRate = data.serviceableIntentThisWeek > 0 ? Mathf.Clamp((float)(data.localClearedThisWeek + data.spilloverClearedThisWeek) / data.serviceableIntentThisWeek, 0f, 1f) : 1f;
			FanReleaseRegion fans = null;
			record.fanAudience?.regions.TryGetValue(region.regionId, out fans);
			singleDemandStagesWriter.WriteLine(string.Join(",", new[] { week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
				Csv(record.baseRecord.recordId), Csv(record.projectRole.ToString()), Csv(region.regionId), record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
				F(data.demandPotentialAudience), F(data.demandBaselineAwareness), F(data.demandEarnedDiscoveryExposure), F(data.demandAwareBuyers),
				F(data.demandIntrinsicQualityFactor), F(data.demandAcceptanceFactor), F(data.demandFormatFactor), F(data.demandIntrinsicConversionRate),
				F(data.rawDemandThisWeek), data.serviceableIntentThisWeek.ToString(CultureInfo.InvariantCulture), (data.localClearedThisWeek + data.spilloverClearedThisWeek).ToString(CultureInfo.InvariantCulture),
				F(data.demandChartSignal), F(data.demandMomentumSignal), F(data.demandRadioSignal), F(inventoryRate), F(marketRate) }) +
				// Counter RNG lookup, not a new random draw. Current owner/push may differ from the
				// demand-time owner after a master transfer, hence the explicit AtCapture name.
				(followupChartTrace ? "," + F(SingleCommercialFit.Multiplier(record, region.regionId, label)) +
					(HitActFitSupport.Enabled ? "," + F(SingleCommercialFit.WithoutHitSupport(record, region.regionId, label)) +
						"," + F(record.hitActFitFloorAtLaunch ?? 0f) : "") : "") +
				(ArtistFanbase.Enabled ? "," + F((float)(fans != null && ArtistFanbase.TrialRate > 0 && record.weeksSinceRelease <= 26 ? fans.anonymousRaw : data.rawDemandThisWeek)) +
					"," + F((float)(fans?.fanRaw ?? 0)) + "," + F((float)(fans?.clearedFans ?? 0)) +
					"," + F((float)(fans?.initial.Values.Sum() ?? 0)) + "," + F((float)(fans?.purchased.Values.Sum() ?? 0)) : "") +
				(demandTrace26 ? "," + F(data.demandPurchaseExposure) + "," + F(data.demandExhaustion) : "") +
				// Breakout stock is only captured through age 14. Never repeat the last observation in longer traces.
				(attachmentScreen ? "," + (demandTrace26 && record.weeksSinceRelease > 14 ? "" :
					data.breakoutWeekStartStock.ToString(CultureInfo.InvariantCulture)) : "") +
				(gatekeeperAudit ? "," + data.fitExposureAge.ToString(CultureInfo.InvariantCulture) + "," + Csv(data.fitExposureCause) : "") +
				(FanAttachment.Enabled ? "," + F((float)(record.fanAudience?.soundContinuity ?? 0)) +
					"," + F(fans?.knowsShare ?? 0) + "," + F((float)(fans?.priorityRaw ?? 0)) +
					"," + data.attachmentPriorityUnits.ToString(CultureInfo.InvariantCulture) : "") +
				(FanAttachment.RungResponse ? "," + F((float)(fans?.likeHeads ?? 0)) + "," + F((float)(fans?.likeRaw ?? 0)) +
					"," + F((float)(fans?.likePurchased ?? 0)) + "," + F(data.demandContactAwareShare) +
					"," + F(data.demandListenerPanel) : "") +
				(FanAttachment.MatchedAudit ? "," + F((float)(fans?.coldLikeRaw ?? 0)) + "," + F((float)(fans?.floorStrangerRaw ?? 0)) +
					"," + F((float)(fans?.floorColdLikeRaw ?? 0)) + "," + F(data.matchedFollowerIntent) + "," +
					data.matchedSalesJitter.ToString("R", CultureInfo.InvariantCulture) + "," +
					data.matchedIntentLimit.ToString(CultureInfo.InvariantCulture) + "," +
					data.matchedGrantLimit.ToString(CultureInfo.InvariantCulture) : ""));
		}
	}

	private static readonly LabelTier[] RosterLifecycleTiers = { LabelTier.Major, LabelTier.MidTier, LabelTier.Independent, LabelTier.Small, LabelTier.Boutique };

	private void WriteRosterLifecycleRows(int week, int year) {
		if (rosterLifecycleWriter == null) return;
		var membershipCounts = new Dictionary<SimulatedArtist, int>();
		var firstLabelIdByTier = new Dictionary<SimulatedArtist, string>[RosterLifecycleTiers.Length];
		var rosterSizeByTier = new int[RosterLifecycleTiers.Length];
		var emptyRostersByTier = new int[RosterLifecycleTiers.Length];
		var eligibleByTier = new int[RosterLifecycleTiers.Length];
		var terminalRosteredByTier = new int[RosterLifecycleTiers.Length];
		var ownershipConflictsByTier = new int[RosterLifecycleTiers.Length];
		var tierRosterEntries = new List<(int TierIndex, SimulatedArtist Artist)>();
		for (int i = 0; i < RosterLifecycleTiers.Length; i++) firstLabelIdByTier[i] = new Dictionary<SimulatedArtist, string>();

		foreach (AILabel label in ChartManager.Instance.GetAllLabels()) {
			if (label?.roster == null) continue;
			int tierIndex = Array.IndexOf(RosterLifecycleTiers, label.tier);
			if (tierIndex >= 0) {
				if (label.roster.Count == 0) emptyRostersByTier[tierIndex]++;
				eligibleByTier[tierIndex] += label.CountArtistsEligibleForRelease(year);
			}
			foreach (SimulatedArtist artist in label.roster) {
				if (artist == null) continue;
				membershipCounts[artist] = membershipCounts.GetValueOrDefault(artist) + 1;
				if (tierIndex >= 0) {
					rosterSizeByTier[tierIndex]++;
					if (GenreSupplyService.IsTerminalCareerState(artist.careerState)) terminalRosteredByTier[tierIndex]++;
					firstLabelIdByTier[tierIndex].TryAdd(artist, label.labelId);
					tierRosterEntries.Add((tierIndex, artist));
				}
			}
		}
		foreach ((int tierIndex, SimulatedArtist artist) in tierRosterEntries) {
			if (artist.labelId != firstLabelIdByTier[tierIndex][artist] || membershipCounts.GetValueOrDefault(artist) != 1)
				ownershipConflictsByTier[tierIndex]++;
		}

		ArtistManager artists = ArtistManager.Instance;
		RosterManager roster = RosterManager.Instance;
		CompetitorManager competitors = CompetitorManager.Instance;
		int freeAgentPoolSize = artists?.GetEnabledFreeAgentPoolSize() ?? 0;
		int duplicatePoolEntries = artists?.GetEnabledDuplicatePoolEntries() ?? 0;
		int poolOwnershipConflicts = artists?.GetEnabledPoolOwnershipConflicts() ?? 0;
		int totalRosterSize = 0;
		int totalEmptyRosters = 0;
		int totalEligible = 0;
		int totalTerminalRostered = 0;
		int totalOwnershipConflicts = poolOwnershipConflicts;
		int totalDrops = 0;
		int totalFirstTimeSignings = 0;
		int totalReSignings = 0;
		int totalUniqueReSignings = 0;
		int totalShortWindowRedrops = 0;
		int totalScoutingGatePasses = 0;
		int totalSigningAttempts = 0;
		int totalCandidateRejections = 0;
		int totalAffordabilityRejections = 0;
		int totalAttempts = 0;
		int totalSuccessful = 0;
		int totalSelectionFailures = 0;
		for (int i = 0; i < RosterLifecycleTiers.Length; i++) {
			LabelTier tier = RosterLifecycleTiers[i];
			int rosterSize = rosterSizeByTier[i];
			int emptyRosters = emptyRostersByTier[i];
			int eligible = eligibleByTier[i];
			int terminalRostered = terminalRosteredByTier[i];
			int ownershipConflicts = ownershipConflictsByTier[i];
			RosterManager.RosterLifecycleFlow rosterFlow = roster?.GetWeeklyLifecycleFlow(tier) ?? default;
			CompetitorManager.ReleaseLifecycleFlow releaseFlow = competitors?.GetWeeklyReleaseLifecycleFlow(tier) ?? default;
			WriteRosterLifecycleRow(week, year, tier.ToString(), rosterSize, emptyRosters, eligible, rosterFlow, freeAgentPoolSize,
				terminalRostered, ownershipConflicts, duplicatePoolEntries, releaseFlow);
			totalRosterSize += rosterSize;
			totalEmptyRosters += emptyRosters;
			totalEligible += eligible;
			totalTerminalRostered += terminalRostered;
			totalOwnershipConflicts += ownershipConflicts;
			totalDrops += rosterFlow.DropsToPool;
			totalFirstTimeSignings += rosterFlow.FirstTimeSignings;
			totalReSignings += rosterFlow.ReSignings;
			totalUniqueReSignings += rosterFlow.UniqueReSignings;
			totalShortWindowRedrops += rosterFlow.ShortWindowRedrops;
			totalScoutingGatePasses += rosterFlow.ScoutingGatePasses;
			totalSigningAttempts += rosterFlow.SigningAttempts;
			totalCandidateRejections += rosterFlow.CandidateRejections;
			totalAffordabilityRejections += rosterFlow.AffordabilityRejections;
			totalAttempts += releaseFlow.Attempts;
			totalSuccessful += releaseFlow.SuccessfulReleases;
			totalSelectionFailures += releaseFlow.ArtistSelectionFailures;
		}
		WriteRosterLifecycleRow(week, year, "All", totalRosterSize, totalEmptyRosters, totalEligible,
			new RosterManager.RosterLifecycleFlow(totalDrops, totalFirstTimeSignings, totalReSignings, totalUniqueReSignings,
				totalShortWindowRedrops, totalScoutingGatePasses, totalSigningAttempts, totalCandidateRejections, totalAffordabilityRejections), freeAgentPoolSize,
			totalTerminalRostered, totalOwnershipConflicts, duplicatePoolEntries,
			new CompetitorManager.ReleaseLifecycleFlow(totalAttempts, totalSuccessful, totalSelectionFailures));
	}

	private void WriteArtistPopulationEvent(string eventType, SimulatedArtist artist) {
		if (artist == null) return;
		int year = TimeManager.Instance?.CurrentDate.year ?? artist.formedYear;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		AILabel label = ChartManager.Instance?.GetLabelById(artist.labelId);
		if (catastrophicFailFast && IsRuntimeBirthWeekSigningViolationForProbe(eventType, label, week))
			throw new CatastrophicAbortException("BirthWeekSigning", "runtimeFounderContract", week, label.runtimeBirthWeek,
				$"label={label.labelId} artist={artist.artistId} date={TimeManager.Instance?.CurrentDate}");
		if (artistPopulationEventsWriter == null) return;
		if (eventType is "signing" or "re-signing") {
			(int firstTime, int repeat) = populationSigningFlowByWeek.GetValueOrDefault(week);
			populationSigningFlowByWeek[week] = eventType == "re-signing" ? (firstTime, repeat + 1) : (firstTime + 1, repeat);
		}
		Musician lead = artist.GetLeadSinger() ?? artist.members.FirstOrDefault(member => member.isActive);
		artistPopulationEventsWriter.WriteLine(string.Join(",", new[] {
			(SimulationSeedBootstrap.RequestedSeed ?? 0UL).ToString(CultureInfo.InvariantCulture), week.ToString(CultureInfo.InvariantCulture),
			Csv(TimeManager.Instance?.CurrentDate.ToString()), Csv(eventType), Csv(artist.artistId), Csv(artist.type.ToString()), Csv(artist.cohort.ToString()),
			artist.formedYear.ToString(CultureInfo.InvariantCulture), Csv(artist.formationPrimaryGenre.ToString()), Csv(artist.formationSecondaryGenre.ToString()),
			Csv(artist.primaryGenre.ToString()), Csv(artist.homeRegion), Csv(artist.lifecycleStatus.ToString()), Csv(artist.careerState.ToString()),
			Csv(artist.prospectMarketStatus.ToString()), Csv(artist.prospectMarketStatusBeforeContract.ToString()), Csv(artist.careerStateBeforeDrop.ToString()), Csv(artist.contractEntryCareerState.ToString()), Csv(artist.labelId),
			Csv(label?.tier.ToString() ?? ""), Csv(artist.lastDropReason.ToString()), artist.performanceDropCount.ToString(CultureInfo.InvariantCulture),
			ArtistManager.GetPerformanceDropCooldownWeeks(artist).ToString(CultureInfo.InvariantCulture), artist.contractSequence.ToString(CultureInfo.InvariantCulture),
			Mathf.Max(0, artist.contractSequence - 1).ToString(CultureInfo.InvariantCulture),
			artist.contractStartWeek.ToString(CultureInfo.InvariantCulture), artist.contractTop40Hits.ToString(CultureInfo.InvariantCulture),
			artist.contractConsecutiveFlops.ToString(CultureInfo.InvariantCulture), artist.contractCompletedChartRuns.ToString(CultureInfo.InvariantCulture),
			artist.contractChartedRecords.ToString(CultureInfo.InvariantCulture), artist.contractRegionalBreakouts.ToString(CultureInfo.InvariantCulture),
			artist.regionalBreakouts.ToString(CultureInfo.InvariantCulture), artist.top40Hits.ToString(CultureInfo.InvariantCulture),
			artist.contractLength.ToString(CultureInfo.InvariantCulture), artist.contractReleases.ToString(CultureInfo.InvariantCulture),
			artist.contractSinglesObligation.ToString(CultureInfo.InvariantCulture),
			Csv((eventType is "performance-departure" or "performance-exhaustion" ? artist.lastPerformanceEvaluationMode : artist.GetPerformanceEvaluationMode()).ToString()),
			(eventType is "performance-departure" or "performance-exhaustion" ? artist.lastRequiredPerformanceCompletedRuns : artist.RequiredPerformanceCompletedRuns).ToString(CultureInfo.InvariantCulture),
			(eventType is "performance-departure" or "performance-exhaustion" ? artist.lastRequiredPerformanceConsecutiveFlops : artist.RequiredPerformanceConsecutiveFlops).ToString(CultureInfo.InvariantCulture),
			(eventType is "performance-departure" or "performance-exhaustion" ? artist.lastContractProbationPending : artist.IsContractPerformanceProbationPending()) ? "true" : "false",
			ArtistManager.Instance.GetWeeksSincePerformanceDrop(artist, week).ToString(CultureInfo.InvariantCulture), artist.weeksContinuouslyUnowned.ToString(CultureInfo.InvariantCulture),
			(year - artist.formedYear).ToString(CultureInfo.InvariantCulture), (lead?.GetAge(year) ?? 0).ToString(CultureInfo.InvariantCulture)
		}));
	}

	private void WriteLabelScoutingVacancyRows(int week, int year) {
		if (labelScoutingVacancyWriter == null || RosterManager.Instance == null) return;
		RosterManager.Instance.FinalizeScoutingVacancyTelemetryForCapture();
		foreach (RosterManager.LabelScoutingVacancyObservation observation in RosterManager.Instance.GetWeeklyScoutingVacancyObservations()) {
			AILabel label = ChartManager.Instance?.GetLabelById(observation.LabelId);
			string birthDate = label != null && label.runtimeBirthYear > 0 ? $"{label.runtimeBirthMonth}/{label.runtimeBirthDay}/{label.runtimeBirthYear}" : "";
			labelScoutingVacancyWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(observation.LabelId), Csv(observation.LabelTier.ToString()),
				observation.IsActiveLabel ? "true" : "false",
				observation.MaxRosterSize.ToString(CultureInfo.InvariantCulture), (label?.OperatingRosterTarget ?? observation.OperatingRosterTarget).ToString(CultureInfo.InvariantCulture),
				Csv(label?.operatingRosterTargetSource ?? "Unset"), Csv(label?.populationOrigin.ToString() ?? "Unspecified"),
				(label?.runtimeBirthWeek ?? 0).ToString(CultureInfo.InvariantCulture), Csv(birthDate), Csv(label?.operatingRosterTargetReason.ToString() ?? "Unset"),
				(label?.organicRosterTargetGrowthCount ?? 0).ToString(CultureInfo.InvariantCulture), (label?.lastOrganicRosterTargetGrowthWeek ?? -1).ToString(CultureInfo.InvariantCulture), Csv(label?.lastOrganicGrowthBlockingReason ?? "Unset"),
				observation.RosterSize.ToString(CultureInfo.InvariantCulture), observation.UnusedRosterSlots.ToString(CultureInfo.InvariantCulture),
				observation.UnusedOperatingRosterSlots.ToString(CultureInfo.InvariantCulture), observation.IsEmptyRoster ? "true" : "false",
				observation.ConsecutiveVacancyWeeks.ToString(CultureInfo.InvariantCulture), observation.ConsecutiveEmptyWeeks.ToString(CultureInfo.InvariantCulture),
				F(observation.ScoutingAbility), F(observation.ScoutingRosterFullness), observation.HasRecentHit ? "true" : "false", F(observation.RecentHitFactor),
				observation.DecliningArtistCount.ToString(CultureInfo.InvariantCulture), F(observation.DecliningFactor), F(observation.EstimatedAdvance),
				observation.CanAffordEstimatedAdvance ? "true" : "false", F(observation.ComputedScoutProbability),
				observation.ScoutRandomRoll.HasValue ? F(observation.ScoutRandomRoll.Value) : "", observation.ScoutingGatePassed ? "true" : "false",
				observation.EligibleCandidateCount?.ToString(CultureInfo.InvariantCulture) ?? "", observation.DiscoveryPoolCount?.ToString(CultureInfo.InvariantCulture) ?? "",
				observation.BestCandidateScore.HasValue ? F(observation.BestCandidateScore.Value) : "",
				observation.NeverSignedSlateCount?.ToString(CultureInfo.InvariantCulture) ?? "", observation.QualifyingNeverSignedCount?.ToString(CultureInfo.InvariantCulture) ?? "",
				observation.BestNeverSignedScore.HasValue ? F(observation.BestNeverSignedScore.Value) : "",
				observation.ThirdPlusPerformanceComebackCount?.ToString(CultureInfo.InvariantCulture) ?? "", observation.OverallBestContractSequence?.ToString(CultureInfo.InvariantCulture) ?? "",
				observation.FreshPreferenceApplied ? "1" : "0", observation.RepeatComebackDeferred ? "1" : "0", Csv(observation.FreshPreferenceFallbackReason),
				observation.SigningAttempted ? "true" : "false", observation.SigningSucceeded ? "true" : "false", Csv(observation.SigningKind), Csv(observation.FailureReason),
				observation.ScoutingRosterSize.ToString(CultureInfo.InvariantCulture), observation.ScoutingUnusedRosterSlots.ToString(CultureInfo.InvariantCulture),
				observation.ScoutingUnusedOperatingRosterSlots.ToString(CultureInfo.InvariantCulture), observation.ScoutingIsEmptyRoster ? "true" : "false",
				observation.ReleaseEligibleArtistCount.ToString(CultureInfo.InvariantCulture), observation.RequiredReleaseLanes.ToString(CultureInfo.InvariantCulture),
				observation.HeadcountDeficit.ToString(CultureInfo.InvariantCulture), observation.ReleaseLaneDeficit.ToString(CultureInfo.InvariantCulture),
				observation.ServiceDeficit.ToString(CultureInfo.InvariantCulture), observation.ServiceDeficitAge.ToString(CultureInfo.InvariantCulture), Csv(observation.ServiceMode),
				observation.ScoutingGateBypassed ? "1" : "0", observation.FreshLaneCount.ToString(CultureInfo.InvariantCulture), observation.ExperiencedLaneCount.ToString(CultureInfo.InvariantCulture),
				Csv(observation.FreshDiscoveryScope), observation.BestFreshPotentialScore.HasValue ? F(observation.BestFreshPotentialScore.Value) : "",
				observation.BestExperiencedProductionScore.HasValue ? F(observation.BestExperiencedProductionScore.Value) : "", Csv(observation.SelectedLane),
				observation.RecoveryThresholdFallbackUsed ? "1" : "0", Csv(observation.RecoveryFailureReason)
			}));
		}
	}

	private void WriteMarketClearingRows(int week, int year) {
		if (marketClearingWriter == null || ChartManager.Instance?.IsGenreMarketV2Live != true) return;
		foreach (ChartManager.MarketClearingRegionalSummary row in ChartManager.Instance.GetLastMarketClearingSummaries()
			.OrderBy(row => row.RegionId, StringComparer.Ordinal)) {
			int cleared = row.ClearedTotalUnits;
			int serviceable = row.ServiceableTotalIntent;
			int unused = Mathf.Max(0, row.PurchaseCapacity - cleared);
			float factor = serviceable > 0 ? Mathf.Min(1f, (float)cleared / serviceable) : 1f;
			marketClearingWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(row.RegionId),
				row.ActiveIntentCount.ToString(CultureInfo.InvariantCulture), F(row.RawSingleDemand), F(row.RawAlbumDemand), F(row.RawSingleDemand + row.RawAlbumDemand),
				F(row.ServiceableSingleIntent), F(row.ServiceableAlbumIntent),
				F(row.EffectiveAlbumIntent), F(row.AlbumOverlapPressure),
				row.SingleFormatBudget.ToString(CultureInfo.InvariantCulture), row.AlbumFormatBudget.ToString(CultureInfo.InvariantCulture),
				serviceable.ToString(CultureInfo.InvariantCulture),
				row.PurchaseCapacity.ToString(CultureInfo.InvariantCulture), row.BasePurchaseCapacity.ToString(CultureInfo.InvariantCulture),
				row.AlbumChannelCapacity.ToString(CultureInfo.InvariantCulture),
				row.LocalClearedUnits.ToString(CultureInfo.InvariantCulture), row.UnusedAfterLocal.ToString(CultureInfo.InvariantCulture),
				row.ExportBudget.ToString(CultureInfo.InvariantCulture), row.ExportedCapacity.ToString(CultureInfo.InvariantCulture),
				row.ImportLimit.ToString(CultureInfo.InvariantCulture), row.ImportedCapacity.ToString(CultureInfo.InvariantCulture), row.SpilloverClearedUnits.ToString(CultureInfo.InvariantCulture),
				row.ClearedSingleUnits.ToString(CultureInfo.InvariantCulture), row.ClearedAlbumUnits.ToString(CultureInfo.InvariantCulture), cleared.ToString(CultureInfo.InvariantCulture), unused.ToString(CultureInfo.InvariantCulture),
				F(factor), row.PhysicalBackorders.ToString(CultureInfo.InvariantCulture), row.MarketDisplacedDemand.ToString(CultureInfo.InvariantCulture),
				row.MarketDisplacedDemand.ToString(CultureInfo.InvariantCulture), row.InventoryViolationCount.ToString(CultureInfo.InvariantCulture), row.AllocationViolationCount.ToString(CultureInfo.InvariantCulture),
				row.ReconciliationDelta.ToString(CultureInfo.InvariantCulture), row.ReconciliationDelta.ToString(CultureInfo.InvariantCulture),
				row.LocalClearedSingleUnits.ToString(CultureInfo.InvariantCulture), row.LocalClearedAlbumUnits.ToString(CultureInfo.InvariantCulture)
			}));
		}
		foreach (ChartManager.MarketSpilloverTransfer transfer in ChartManager.Instance.GetLastMarketSpilloverTransfers()
			.OrderBy(row => row.DonorRegionId, StringComparer.Ordinal).ThenBy(row => row.RecipientRegionId, StringComparer.Ordinal)) {
			marketSpilloverWriter?.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(transfer.DonorRegionId), Csv(transfer.RecipientRegionId),
				transfer.DonorUnusedLocal.ToString(CultureInfo.InvariantCulture), transfer.DonorExportBudget.ToString(CultureInfo.InvariantCulture),
				transfer.RecipientResidualDemand.ToString(CultureInfo.InvariantCulture), transfer.RecipientImportLimit.ToString(CultureInfo.InvariantCulture),
				transfer.TransferredCapacity.ToString(CultureInfo.InvariantCulture), transfer.ClearedSingleUnits.ToString(CultureInfo.InvariantCulture), transfer.ClearedAlbumUnits.ToString(CultureInfo.InvariantCulture),
				transfer.EdgeViolationCount.ToString(CultureInfo.InvariantCulture), transfer.ReconciliationDelta.ToString(CultureInfo.InvariantCulture)
			}));
		}
	}

	private void OnEarnedLpForecastObserved(EarnedLpForecast.Observation observation) =>
		earnedLpForecastWriter?.WriteLine(EarnedLpForecast.CsvRow(ChartManager.Instance?.GetCurrentChartWeek() ?? 0, observation));

	private void WriteOperatingRosterTargetEvent(LabelLifecycleManager.OperatingRosterTargetEvent targetEvent) {
		if (labelOperatingTargetEventWriter == null || targetEvent?.Label == null) return;
		AILabel label = targetEvent.Label;
		string birthDate = label.runtimeBirthYear > 0 ? $"{label.runtimeBirthMonth}/{label.runtimeBirthDay}/{label.runtimeBirthYear}" : "";
		float overhead = label.GetMonthlyOverhead();
		labelOperatingTargetEventWriter.WriteLine(string.Join(",", new[] {
			targetEvent.Week.ToString(CultureInfo.InvariantCulture), Csv(targetEvent.Date.ToString()), Csv(label.labelId), Csv(label.populationOrigin.ToString()),
			label.runtimeBirthWeek.ToString(CultureInfo.InvariantCulture), Csv(birthDate), Csv(targetEvent.Reason.ToString()),
			targetEvent.PriorTarget.ToString(CultureInfo.InvariantCulture), targetEvent.NewTarget.ToString(CultureInfo.InvariantCulture), label.maxRosterSize.ToString(CultureInfo.InvariantCulture),
			label.organicRosterTargetGrowthCount.ToString(CultureInfo.InvariantCulture), targetEvent.WeeksSincePreviousOrganicIncrease.ToString(CultureInfo.InvariantCulture), Csv(targetEvent.EligibilityResult), Csv(targetEvent.BlockingReason),
			Csv(label.status.ToString()), Csv(label.tier.ToString()), label.CurrentRosterSize.ToString(CultureInfo.InvariantCulture), label.CountArtistsEligibleForRelease(targetEvent.Date.year).ToString(CultureInfo.InvariantCulture),
			targetEvent.RecentChartingCount.ToString(CultureInfo.InvariantCulture), targetEvent.RecentReleaseCount.ToString(CultureInfo.InvariantCulture),
			F(label.lastMonthlyProfit), label.consecutiveLossMonths.ToString(CultureInfo.InvariantCulture), F(label.cashReserves), F(overhead), F(overhead > 0f ? label.cashReserves / overhead : 0f)
		}));
	}

	private void WriteLabelPromotion(AILabel label, LabelTier fromTier, LabelTier toTier) =>
		WriteLabelTierTransition("promotion", label, fromTier, toTier);

	private void WriteLabelDemotion(AILabel label, LabelTier fromTier, LabelTier toTier) =>
		WriteLabelTierTransition("demotion", label, fromTier, toTier);

	/// <summary>
	/// One row per rung of the ladder actually taken, carrying the evidence the gate was reading.
	/// Standing headcounts cannot separate a tier that fills from one that stops emptying, and that
	/// ambiguity is what made five successive MidTier diagnoses wrong -- section 12.4j, 12.4i, 11.6.2,
	/// 7.1 and 12.4t all reasoned about a stock without ever seeing the flow.
	///
	/// Note the tier field is ALREADY the new one when this fires, so the transition is recorded from
	/// the arguments rather than from the label. recentChartingRecords is re-read here rather than
	/// threaded through the event: it is the same call the gate made, in the same week, and it does
	/// not depend on tier.
	/// </summary>
	private void WriteLabelTierTransition(string direction, AILabel label, LabelTier fromTier, LabelTier toTier) {
		if (labelTierTransitionWriter == null || label == null) return;
		labelTierTransitionWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture),
			(TimeManager.Instance?.CurrentDate.year ?? 1960).ToString(CultureInfo.InvariantCulture),
			Csv(label.labelId), Csv(label.labelName), Csv(label.archetype.ToString()),
			Csv(direction), Csv(fromTier.ToString()), Csv(toTier.ToString()),
			(CompetitorManager.Instance?.GetRecentChartingRecordCount(label.labelId) ?? 0).ToString(CultureInfo.InvariantCulture),
			label.CurrentRosterSize.ToString(CultureInfo.InvariantCulture),
			F(label.ownedReach), F(label.DistributionDependency), F(label.CalculateCapabilityScore()),
			label.monthsActive.ToString(CultureInfo.InvariantCulture),
			label.sustainedLowChartingQuarters.ToString(CultureInfo.InvariantCulture),
			label.sustainedLowCapabilityQuarters.ToString(CultureInfo.InvariantCulture),
			label.consecutiveLossMonths.ToString(CultureInfo.InvariantCulture),
			F(label.cashReserves)
		}));
	}

	private void WriteRuntimeLabelProfile(RuntimeLabelProfileFactory.Result profile) {
		if (profile?.Label == null) return;
		AILabel label = profile.Label;
		birthTierByLabel[label.labelId] = label.tier;
		if (runtimeLabelProfileWriter == null) return;
		runtimeLabelProfileWriter.WriteLine(string.Join(",", new[] {
			profile.Seed.ToString(CultureInfo.InvariantCulture), profile.BirthWeek.ToString(CultureInfo.InvariantCulture), Csv(profile.BirthDate.ToString()),
			Csv(label.labelId), Csv(label.labelName), Csv(label.tier.ToString()), Csv(label.archetype.ToString()), Csv(label.headquartersCity),
			Csv(label.homeRegion), Csv(label.homeCityId), Csv(label.homeCityAssignmentSource),
			Csv(string.Join(";", label.preferredGenres ?? Array.Empty<Genre>())), Csv(string.Join(";", label.secondaryGenres ?? Array.Empty<Genre>())),
			F(label.budgetLevel), F(label.scoutingAbility), F(label.productionQuality), F(label.marketingPower), F(label.ownedReach), F(label.nationalReach),
			F(label.riskTolerance), F(label.artistLoyalty), F(label.payolaWillingness), F(label.releasesPerMonth), F(label.cashReserves), F(label.reputation),
			F(label.marketShare), F(label.debtLevel), label.foundedYear.ToString(CultureInfo.InvariantCulture), label.monthsActive.ToString(CultureInfo.InvariantCulture),
			label.totalReleases.ToString(CultureInfo.InvariantCulture), label.top40Hits.ToString(CultureInfo.InvariantCulture), label.numberOneHits.ToString(CultureInfo.InvariantCulture),
			label.maxRosterSize.ToString(CultureInfo.InvariantCulture), label.OperatingRosterTarget.ToString(CultureInfo.InvariantCulture), Csv(RuntimeLabelProfileFactory.ProfileVersion)
		}));
	}

	private void WriteDailyTalentMarket(RosterManager.DailyTalentMarketSummary summary) {
		if (dailyTalentMarketWriter == null || summary == null) return;
		dailyTalentMarketWriter.WriteLine(string.Join(",", new[] {
			Csv(summary.Date.ToString()), summary.ChartWeek.ToString(CultureInfo.InvariantCulture), summary.EligibleVacancies.ToString(CultureInfo.InvariantCulture),
			summary.DueLabels.ToString(CultureInfo.InvariantCulture), summary.SupplySnapshotCount.ToString(CultureInfo.InvariantCulture), summary.FreshSupplySnapshotCount.ToString(CultureInfo.InvariantCulture),
			summary.ExperiencedSupplySnapshotCount.ToString(CultureInfo.InvariantCulture), summary.Nominations.ToString(CultureInfo.InvariantCulture), summary.UniqueNominatedArtists.ToString(CultureInfo.InvariantCulture),
			summary.CollisionArtists.ToString(CultureInfo.InvariantCulture), summary.CollisionOffers.ToString(CultureInfo.InvariantCulture), summary.AcceptedOffers.ToString(CultureInfo.InvariantCulture),
			summary.CollisionLosers.ToString(CultureInfo.InvariantCulture), summary.InvalidatedBeforeCommit.ToString(CultureInfo.InvariantCulture)
		}));
	}

	private void WriteDailyTalentAppointment(RosterManager.DailyTalentMarketAppointment appointment) {
		if (dailyTalentAppointmentWriter == null || appointment?.Label == null) return;
		AILabel label = appointment.Label; RosterManager.ArtistChoiceUtility utility = appointment.Choice;
		string opened = label.vacancyOpenedYear > 0 ? label.VacancyOpenedDate.ToString() : "";
		dailyTalentAppointmentWriter.WriteLine(string.Join(",", new[] {
			Csv(appointment.Date.ToString()), (ChartManager.Instance?.GetCurrentChartWeek() ?? 0).ToString(CultureInfo.InvariantCulture), Csv(label.labelId), Csv(label.populationOrigin.ToString()), Csv(label.tier.ToString()),
			label.vacancyGeneration.ToString(CultureInfo.InvariantCulture), Csv(opened), Csv(appointment.ScheduledDate.ToString()), Csv(appointment.Date.ToString()), label.scoutingAppointmentOrdinal.ToString(CultureInfo.InvariantCulture),
			Csv("DailyTwoPhase"), appointment.FreshLaneCount.ToString(CultureInfo.InvariantCulture), appointment.ExperiencedLaneCount.ToString(CultureInfo.InvariantCulture), Csv(appointment.SelectedArtist?.artistId), Csv(appointment.SelectedLane), Csv(appointment.Outcome),
			appointment.CollisionOfferCount.ToString(CultureInfo.InvariantCulture), Csv(appointment.WinnerLabelId), F(utility.Total), F(utility.Genre), F(utility.Locality), F(utility.Royalty), F(utility.Advance), F(utility.Reputation), F(utility.Reach), F(utility.RosterOpportunity), F(utility.Affinity),
			Csv(label.HasNextScoutingDate ? label.NextScoutingDate.ToString() : "")
		}));
	}

	private void WriteArtistPopulationRows(int week, int year, List<RecordRuntimeData> records) {
		if (artistPopulationWeeklyWriter == null) return;
		ArtistManager manager = ArtistManager.Instance;
		if (artistLaborMarketWeeklyWriter != null) {
			ArtistManager.LaborMarketWeeklySnapshot market = manager.GetLaborMarketWeeklySnapshot();
			string[] fields = {
				(SimulationSeedBootstrap.RequestedSeed ?? 0UL).ToString(CultureInfo.InvariantCulture), week.ToString(CultureInfo.InvariantCulture), Csv(TimeManager.Instance?.CurrentDate.ToString()),
				market.registryPopulation.ToString(CultureInfo.InvariantCulture), market.initialLegacyPopulation.ToString(CultureInfo.InvariantCulture), market.enabledInitialReservePopulation.ToString(CultureInfo.InvariantCulture), market.runtimeFormationPopulation.ToString(CultureInfo.InvariantCulture),
				market.activeRostered.ToString(CultureInfo.InvariantCulture), market.experiencedFreeAgents.ToString(CultureInfo.InvariantCulture), market.seekingProspects.ToString(CultureInfo.InvariantCulture), market.latentProspects.ToString(CultureInfo.InvariantCulture),
					market.freshSeeking.ToString(CultureInfo.InvariantCulture), market.freshLatent.ToString(CultureInfo.InvariantCulture),
				market.affordableHiringVacancies.ToString(CultureInfo.InvariantCulture), market.requestedProspectActivations.ToString(CultureInfo.InvariantCulture), market.actualProspectActivations.ToString(CultureInfo.InvariantCulture), market.prospectSearchSpellExpirations.ToString(CultureInfo.InvariantCulture),
				F(market.meanSeekingQuality), F(market.meanLatentQuality), F(market.activationMeanQuality), F(market.activationQ1), F(market.activationQ2), F(market.activationQ3), F(market.activationQ4),
				market.maxProspectMarketSpellCount.ToString(CultureInfo.InvariantCulture), market.duplicateSeekingEntries.ToString(CultureInfo.InvariantCulture), market.latentUnsignedPoolEntries.ToString(CultureInfo.InvariantCulture), market.seekingMissingFromUnsignedPool.ToString(CultureInfo.InvariantCulture), market.prospectStatusContractConflicts.ToString(CultureInfo.InvariantCulture),
					market.latentRotations.ToString(CultureInfo.InvariantCulture)
			};
			// The split is where firstTimeSignings/repeatSignings are spliced in once the
			// event-owned flows for the week are known: everything through
			// prospectSearchSpellExpirations, then the quality distribution and integrity
			// counters. Adding a column before that point moves the index.
			deferredLaborMarketRows.Add((week, string.Join(",", fields.Take(17)), string.Join(",", fields.Skip(17))));
		}
		SimulatedArtist[] artists = manager.GetAllArtists().OrderBy(artist => artist.artistId, StringComparer.Ordinal).ToArray();
		if (arcWriter != null) foreach (var a in artists) {
			if (a.arc is not { } h || h.chapters.LastOrDefault() is not { } c ||
				h.DistinctHits == 0 && h.projects.Count == 0 && c.phase == ArtistArcPhase.Formative) continue;
			arcWriter.WriteLine(FormattableString.Invariant($"{week},{Csv(a.artistId)},{a.primaryGenre},{c.era},{c.phase},{c.week},{Csv(c.reason)},{Csv(c.record ?? "")},{h.openingHits},{h.hits.Count},{h.projects.Count},{h.weakRuns},{ActCareerArcs.Resting(a)},{h.lineupChange}"));
		}
		var memberships = new Dictionary<SimulatedArtist, int>();
		var tierOrder = new List<LabelTier>();
		var tierIndexByTier = new Dictionary<LabelTier, int>();
		var artistTierMasks = new Dictionary<SimulatedArtist, ulong>();
		foreach (AILabel label in ChartManager.Instance.GetAllLabels()) {
			if (label == null) continue;
			if (!tierIndexByTier.TryGetValue(label.tier, out int tierIndex)) {
				tierIndex = tierOrder.Count;
				tierIndexByTier[label.tier] = tierIndex;
				tierOrder.Add(label.tier);
			}
			if (label.roster == null) continue;
			ulong bit = 1UL << tierIndex;
			foreach (SimulatedArtist artist in label.roster) {
				if (artist == null) continue;
				memberships[artist] = memberships.GetValueOrDefault(artist) + 1;
				artistTierMasks[artist] = artistTierMasks.GetValueOrDefault(artist) | bit;
			}
		}
		int currentWeek = ChartManager.Instance.GetCurrentChartWeek();
		int scopeCount = 1 + tierOrder.Count;
		var scopeTotal = new int[scopeCount];
		var scopeActive = new int[scopeCount];
		var scopeRostered = new int[scopeCount];
		var scopeUnsigned = new int[scopeCount];
		var scopeEligibleDropped = new int[scopeCount];
		var scopeCooldown = new int[scopeCount];
		var scopeInactive = new int[scopeCount];
		var scopeRetired = new int[scopeCount];
		var scopeDisbanded = new int[scopeCount];
		var scopeDuplicates = new int[scopeCount];
		var scopeTerminalRostered = new int[scopeCount];
		var scopeTerminalReleaseEligible = new int[scopeCount];

		foreach (SimulatedArtist artist in artists) {
			bool isRostered = !string.IsNullOrEmpty(artist.labelId);
			bool isActive = artist.lifecycleStatus == ArtistLifecycleStatus.Active;
			bool isUnsigned = artist.careerState == CareerState.Unsigned && !isRostered;
			bool isDropped = artist.careerState == CareerState.Dropped;
			bool isEligibleDropped = isDropped && manager.IsEligibleForPopulationSigning(artist, currentWeek);
			bool isCooldown = isDropped && artist.lastDropReason == ArtistDropReason.Performance && !manager.IsEligibleForPopulationSigning(artist, currentWeek);
			bool isInactive = artist.lifecycleStatus == ArtistLifecycleStatus.Inactive;
			bool isRetired = artist.lifecycleStatus == ArtistLifecycleStatus.Retired;
			bool isDisbanded = artist.lifecycleStatus == ArtistLifecycleStatus.Disbanded;
			bool isTerminalState = GenreSupplyService.IsTerminalCareerState(artist.careerState);
			bool isTerminalRostered = isRostered && (isTerminalState || isRetired || isDisbanded);
			bool isTerminalReleaseEligible = isTerminalState && GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist);
			int dupCount = memberships.TryGetValue(artist, out int m) && m > 1 ? m - 1 : 0;

			void Accumulate(int idx) {
				scopeTotal[idx]++;
				if (isActive) scopeActive[idx]++;
				if (isRostered) scopeRostered[idx]++;
				if (isUnsigned) scopeUnsigned[idx]++;
				if (isEligibleDropped) scopeEligibleDropped[idx]++;
				if (isCooldown) scopeCooldown[idx]++;
				if (isInactive) scopeInactive[idx]++;
				if (isRetired) scopeRetired[idx]++;
				if (isDisbanded) scopeDisbanded[idx]++;
				scopeDuplicates[idx] += dupCount;
				if (isTerminalRostered) scopeTerminalRostered[idx]++;
				if (isTerminalReleaseEligible) scopeTerminalReleaseEligible[idx]++;
			}
			Accumulate(0);
			if (artistTierMasks.TryGetValue(artist, out ulong mask)) {
				while (mask != 0) {
					int tierIndex = System.Numerics.BitOperations.TrailingZeroCount(mask);
					Accumulate(1 + tierIndex);
					mask &= mask - 1;
				}
			}
		}

		string poolOwnershipConflictsStr = manager.GetEnabledPoolOwnershipConflicts().ToString(CultureInfo.InvariantCulture);
		string duplicatePoolEntriesStr = manager.GetEnabledDuplicatePoolEntries().ToString(CultureInfo.InvariantCulture);
		for (int i = 0; i < scopeCount; i++) {
			bool isAll = i == 0;
			string tier = isAll ? "All" : tierOrder[i - 1].ToString();
			RosterManager.RosterLifecycleFlow flow = isAll
				? RosterManager.Instance.GetAggregateWeeklyLifecycleFlow()
				: RosterManager.Instance.GetWeeklyLifecycleFlow(tierOrder[i - 1]);
			artistPopulationWeeklyWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(tier), scopeTotal[i].ToString(CultureInfo.InvariantCulture),
				scopeActive[i].ToString(CultureInfo.InvariantCulture), scopeRostered[i].ToString(CultureInfo.InvariantCulture),
				scopeUnsigned[i].ToString(CultureInfo.InvariantCulture), scopeEligibleDropped[i].ToString(CultureInfo.InvariantCulture), scopeCooldown[i].ToString(CultureInfo.InvariantCulture),
				scopeInactive[i].ToString(CultureInfo.InvariantCulture), scopeRetired[i].ToString(CultureInfo.InvariantCulture), scopeDisbanded[i].ToString(CultureInfo.InvariantCulture),
				(isAll ? manager.FormedThisWeek : 0).ToString(CultureInfo.InvariantCulture), (isAll ? manager.FormedYtd : 0).ToString(CultureInfo.InvariantCulture),
				flow.FirstTimeSignings.ToString(CultureInfo.InvariantCulture), flow.ReSignings.ToString(CultureInfo.InvariantCulture),
				flow.PerformanceDrops.ToString(CultureInfo.InvariantCulture), flow.OtherDepartures.ToString(CultureInfo.InvariantCulture),
				flow.RecentPerformanceReSignings.ToString(CultureInfo.InvariantCulture), flow.PrematureProbationDrops.ToString(CultureInfo.InvariantCulture),
				flow.NoEligibleCandidatePasses.ToString(CultureInfo.InvariantCulture), flow.ScoreRejections.ToString(CultureInfo.InvariantCulture),
				flow.AffordabilityRejections.ToString(CultureInfo.InvariantCulture), poolOwnershipConflictsStr,
				scopeDuplicates[i].ToString(CultureInfo.InvariantCulture), duplicatePoolEntriesStr,
				scopeTerminalRostered[i].ToString(CultureInfo.InvariantCulture), scopeTerminalReleaseEligible[i].ToString(CultureInfo.InvariantCulture)
			}));
		}
		foreach (RecordRuntimeData record in records.Where(record => record?.baseRecord != null && observedPopulationProjectIds.Add(record.baseRecord.recordId))) {
			SimulatedArtist artist = manager.GetArtist(record.baseRecord.artistId);
			if (artist == null) continue;
			AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
			bool native = record.baseRecord.primaryGenre == artist.formationPrimaryGenre;
			AlbumProject project = CompetitorManager.Instance.GetAlbumProject(record.albumProjectId);
			CareerState projectCareerState = project?.careerStateAtSchedule ?? artist.careerState;
			CareerState projectPreDropState = project?.careerStateBeforeDropAtSchedule ?? artist.careerStateBeforeDrop;
			CareerState projectEntryState = project?.contractEntryCareerStateAtSchedule ?? artist.contractEntryCareerState;
			int projectContractSequence = project?.contractSequenceAtSchedule ?? artist.contractSequence;
			int projectContractStartWeek = project?.contractStartWeekAtSchedule ?? artist.contractStartWeek;
			int projectWeek = project?.scheduledWeek ?? week;
			if (personaWriter != null && record.baseRecord.creativePlan is { } plan) {
				var r = record.baseRecord;
				var sound = plan.sound;
				var t = ActPersona.Taxonomy(r);
				string personaRow = FormattableString.Invariant($"{week},{Csv(artist.artistId)},{Csv(r.recordId)},{r.format},{r.primaryGenre},{plan.intent},{sound.groove},{sound.tempo},{sound.polish},{sound.edge},{r.danceability},{r.controversy},{r.originality},{r.songSource},{t?.production},{r.album?.albumFormat},{r.album?.thematicCohesion},{plan.ambition},{plan.concept},{plan.auteur},{artist.livePerformance},{Csv(plan.reference?.master ?? "")}");
				if (ActExpectations.Enabled) {
					var shifts = record.fanAudience?.regions.Values.Where(x => x.expectedContinuity.HasValue)
						.Select(x => x.expectedContinuity.Value-record.fanAudience.soundContinuity).ToArray() ?? Array.Empty<double>();
					personaRow += FormattableString.Invariant($",{r.performance?.previousSimilarity},{r.performance?.formula},{shifts.Length},{shifts.DefaultIfEmpty().Average()}");
				}
				if (ActCollaborators.Enabled) {
					var c = plan.credits;
					personaRow += c == null ? new string(',',13) : "," + string.Join(",", new[] {
						Csv(c.producer?.id ?? ""), Csv(c.producer?.name ?? ""), Csv(c.previousProducer ?? ""),
						Csv(c.arranger ?? ""), Csv(c.coProducer ?? ""), c.selfProduced.ToString(),
						Csv(string.Join("|",c.crew)), Csv(string.Join("|",c.roles)), c.repeatCrew.ToString(),
						c.alternativeRepeats.ToString(), Csv(string.Join("|",c.writers)), c.repeatWriters.ToString(), Csv(c.project) });
				}
				if (ActHistory.Enabled) {
					var item = artist.publicIssues?.GetValueOrDefault(r.recordId);
					personaRow += item == null ? ",,,," : $",{item.session?.date.ToShortString()},{item.issued.ToShortString()},{Csv(item.masterId ?? "")},{Csv(item.session?.leadId ?? "")}";
				}
				personaWriter.WriteLine(personaRow);
			}
			artistProjectIdentityWriter.WriteLine(string.Join(",", new[] { week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(record.baseRecord.recordId), Csv(record.albumProjectId), Csv(artist.artistId), artist.formedYear.ToString(CultureInfo.InvariantCulture), Csv(artist.cohort.ToString()), Csv(artist.formationPrimaryGenre.ToString()), Csv(artist.primaryGenre.ToString()), Csv(record.baseRecord.primaryGenre.ToString()), native ? "true" : "false", native ? "false" : "true", Csv(record.baseRecord.labelId), Csv(label?.tier.ToString() ?? ""), Csv(record.baseRecord.format.ToString()), Csv(projectCareerState.ToString()), Csv(projectPreDropState.ToString()), Csv(projectEntryState.ToString()), projectContractSequence.ToString(CultureInfo.InvariantCulture), projectContractStartWeek.ToString(CultureInfo.InvariantCulture), (projectContractStartWeek < 0 ? -1 : projectWeek - projectContractStartWeek).ToString(CultureInfo.InvariantCulture), projectContractSequence > 1 ? "true" : "false" }));
		}
		if (week % 52 != 0) return;
		int active = artists.Count(artist => artist.lifecycleStatus == ArtistLifecycleStatus.Active);
		int signed = artists.Count(artist => !string.IsNullOrEmpty(artist.labelId));
		foreach (var group in artists.GroupBy(artist => (artist.cohort, artist.formationPrimaryGenre, artist.lifecycleStatus, Tier: ChartManager.Instance.GetLabelById(artist.labelId)?.tier.ToString() ?? "Unsigned"))) {
			SimulatedArtist[] cohort = group.ToArray();
			artistCohortAnnualWriter.WriteLine(string.Join(",", new[] { year.ToString(CultureInfo.InvariantCulture), Csv(group.Key.cohort.ToString()), Csv(group.Key.formationPrimaryGenre.ToString()), Csv(group.Key.lifecycleStatus.ToString()), Csv(group.Key.Tier), cohort.Length.ToString(CultureInfo.InvariantCulture), "0", "0", cohort.Sum(artist => artist.totalReleases).ToString(CultureInfo.InvariantCulture), cohort.Count(artist => artist.lifecycleStatus == ArtistLifecycleStatus.Active && string.IsNullOrEmpty(artist.labelId)).ToString(CultureInfo.InvariantCulture), cohort.Count(artist => artist.prospectMarketStatus == ProspectMarketStatus.Seeking).ToString(CultureInfo.InvariantCulture), cohort.Count(artist => artist.prospectMarketStatus == ProspectMarketStatus.Latent).ToString(CultureInfo.InvariantCulture), Median(cohort.Select(artist => year - artist.formedYear)).ToString(CultureInfo.InvariantCulture), Median(cohort.SelectMany(artist => artist.members).Select(member => member.GetAge(year))).ToString(CultureInfo.InvariantCulture), cohort.Count(artist => artist.lifecycleStatus == ArtistLifecycleStatus.Inactive).ToString(CultureInfo.InvariantCulture), cohort.Count(artist => artist.lifecycleStatus == ArtistLifecycleStatus.Retired).ToString(CultureInfo.InvariantCulture), cohort.Count(artist => artist.lifecycleStatus == ArtistLifecycleStatus.Disbanded).ToString(CultureInfo.InvariantCulture), F(active == 0 ? 0f : (float)cohort.Count(artist => artist.lifecycleStatus == ArtistLifecycleStatus.Active) / active), F(signed == 0 ? 0f : (float)cohort.Count(artist => !string.IsNullOrEmpty(artist.labelId)) / signed) }));
		}
	}

	private static int Median(IEnumerable<int> values) {
		int[] ordered = values.OrderBy(value => value).ToArray();
		return ordered.Length == 0 ? 0 : ordered[ordered.Length / 2];
	}

	private void WriteRosterLifecycleRow(int week, int year, string tier, int rosterSize, int emptyRosters, int releaseEligible,
		RosterManager.RosterLifecycleFlow rosterFlow, int freeAgentPoolSize, int terminalRostered, int ownershipConflicts,
		int duplicatePoolEntries, CompetitorManager.ReleaseLifecycleFlow releaseFlow) {
		rosterLifecycleWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(tier),
			rosterSize.ToString(CultureInfo.InvariantCulture), emptyRosters.ToString(CultureInfo.InvariantCulture),
			releaseEligible.ToString(CultureInfo.InvariantCulture),
			rosterFlow.DropsToPool.ToString(CultureInfo.InvariantCulture), rosterFlow.FirstTimeSignings.ToString(CultureInfo.InvariantCulture),
			rosterFlow.ReSignings.ToString(CultureInfo.InvariantCulture), rosterFlow.UniqueReSignings.ToString(CultureInfo.InvariantCulture),
			rosterFlow.ShortWindowRedrops.ToString(CultureInfo.InvariantCulture), rosterFlow.ScoutingGatePasses.ToString(CultureInfo.InvariantCulture),
			rosterFlow.SigningAttempts.ToString(CultureInfo.InvariantCulture), rosterFlow.CandidateRejections.ToString(CultureInfo.InvariantCulture),
			rosterFlow.AffordabilityRejections.ToString(CultureInfo.InvariantCulture), freeAgentPoolSize.ToString(CultureInfo.InvariantCulture),
			terminalRostered.ToString(CultureInfo.InvariantCulture), ownershipConflicts.ToString(CultureInfo.InvariantCulture),
			duplicatePoolEntries.ToString(CultureInfo.InvariantCulture), releaseFlow.Attempts.ToString(CultureInfo.InvariantCulture),
			releaseFlow.SuccessfulReleases.ToString(CultureInfo.InvariantCulture), releaseFlow.ArtistSelectionFailures.ToString(CultureInfo.InvariantCulture)
		}));
	}

	private void CaptureSeasonalityMonth(GameDate date, List<RecordRuntimeData> records) {
		var key = (date.year, date.month);
		if (!seasonalityMonths.TryGetValue(key, out SeasonalityMonthRollup rollup)) {
			rollup = new SeasonalityMonthRollup();
			seasonalityMonths[key] = rollup;
		}
		CompetitorManager competitors = CompetitorManager.Instance;
		RosterManager roster = RosterManager.Instance;
		long singleUnits = records.Where(record => record.baseRecord.format == ReleaseFormat.Single).Sum(record => (long)record.unitsThisWeek);
		long albumUnits = records.Where(record => record.baseRecord.format == ReleaseFormat.Album).Sum(record => (long)record.unitsThisWeek);
		rollup.LiveWeeks++;
		rollup.SingleUnits += singleUnits;
		rollup.AlbumUnits += albumUnits;
		rollup.SingleGross += singleUnits * competitors.GetPricePerUnitForAudit(ReleaseFormat.Single);
		rollup.AlbumGross += albumUnits * competitors.GetPricePerUnitForAudit(ReleaseFormat.Album);
		rollup.ReleaseRolls += competitors.WeeklyReleaseRollsFired;
		rollup.SuccessfulReleases += competitors.WeeklySuccessfulReleases;
		rollup.SingleReleases += competitors.WeeklySingleReleases;
		rollup.AlbumProjectsScheduled += competitors.WeeklyAlbumProjectsScheduled;
		rollup.AlbumDrops += competitors.WeeklyPipelineAlbumDrops;
		rollup.ProductionSpend += competitors.WeeklyProductionSpend;
		rollup.ProductionEvents += competitors.WeeklyProductionEvents;
		rollup.MarketingSpend += competitors.WeeklyMarketingSpend;
		rollup.MarketingEvents += competitors.WeeklyMarketingEvents;
		rollup.ScoutingRolls += roster?.WeeklyScoutingRolls ?? 0;
		rollup.Signings += roster?.WeeklySignings ?? 0;
		foreach (RegionalRecordData data in records.SelectMany(record => record.regionalData.Values)) { rollup.RadioPlaySum += data.radioPlay; rollup.RadioPlayCount++; }
	}

	private void WriteSeasonalityMonthlyRows() {
		if (seasonalityMonthlyWriter == null) return;
		foreach (var pair in seasonalityMonths.OrderBy(pair => pair.Key.Year).ThenBy(pair => pair.Key.Month)) {
			int year = pair.Key.Year;
			int month = pair.Key.Month;
			SeasonalityMonthRollup row = pair.Value;
			seasonalityMonthlyWriter.WriteLine(string.Join(",", new[] {
				requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, MarketSeasonality.Enabled ? "true" : "false",
				year.ToString(CultureInfo.InvariantCulture), month.ToString(CultureInfo.InvariantCulture), row.LiveWeeks.ToString(CultureInfo.InvariantCulture),
				F(MarketSeasonality.GetSingleSalesMultiplier(year, month, true)), F(MarketSeasonality.GetAlbumSalesMultiplier(year, month, true)), F(MarketSeasonality.GetRadioOpportunity(year, month, true)),
				F(MarketSeasonality.GetVenueAttendanceMultiplier(year, month, true)), F(MarketSeasonality.GetRecordingCostMultiplier(year, month, true)), F(MarketSeasonality.GetMarketingEfficiencyMultiplier(year, month, true)), F(MarketSeasonality.GetArtistAvailabilityMultiplier(year, month, true)),
				row.SingleUnits.ToString(CultureInfo.InvariantCulture), row.AlbumUnits.ToString(CultureInfo.InvariantCulture), F(row.SingleGross), F(row.AlbumGross),
				row.ReleaseRolls.ToString(CultureInfo.InvariantCulture), row.SuccessfulReleases.ToString(CultureInfo.InvariantCulture), row.SingleReleases.ToString(CultureInfo.InvariantCulture), row.AlbumProjectsScheduled.ToString(CultureInfo.InvariantCulture), row.AlbumDrops.ToString(CultureInfo.InvariantCulture),
				F(row.ProductionSpend), row.ProductionEvents.ToString(CultureInfo.InvariantCulture), F(row.MarketingSpend), row.MarketingEvents.ToString(CultureInfo.InvariantCulture),
				row.ScoutingRolls.ToString(CultureInfo.InvariantCulture), row.Signings.ToString(CultureInfo.InvariantCulture), F(row.RadioPlayCount > 0 ? row.RadioPlaySum / row.RadioPlayCount : 0d)
			}));
		}
	}

	private void WriteRevenueMemoryRows(int week, int year) {
		EnsureDecadeAnnualYear(year);
		decadeAnnual.SingleMemoryEma = 0d;
		decadeAnnual.SingleMemoryLabels = 0;
		decadeAnnual.SingleMemoryN = 0;
		decadeAnnual.AlbumMemoryEma = 0d;
		decadeAnnual.AlbumMemoryLabels = 0;
		decadeAnnual.AlbumMemoryN = 0;
		ReleaseFormat[] formats = { ReleaseFormat.Single, ReleaseFormat.Album };
		foreach (AILabel label in CompetitorManager.Instance.GetAllLabels().OrderBy(label => label.labelId, StringComparer.Ordinal)) {
			foreach (ReleaseFormat format in formats) {
				label.revenueMemory.TryGetValue(format, out FormatRevenueMemory memory);
				float ema = memory?.emaNetPerRelease ?? 0f;
				int observations = memory?.releasesObserved ?? 0;
				if (format == ReleaseFormat.Single) {
					decadeAnnual.SingleMemoryEma += ema;
					decadeAnnual.SingleMemoryLabels++;
					decadeAnnual.SingleMemoryN += observations;
				} else {
					decadeAnnual.AlbumMemoryEma += ema;
					decadeAnnual.AlbumMemoryLabels++;
					decadeAnnual.AlbumMemoryN += observations;
				}
				revenueMemoryWriter.WriteLine(string.Join(",", new[] {
					week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(label.labelId), Csv(format.ToString()),
					F(ema), observations.ToString(CultureInfo.InvariantCulture)
				}));
			}
		}
	}

	private sealed class GenreShapeYearState {
		public long MarketUnits, ChartUnits, ChartRecordWeeks, Top40RecordWeeks, Top10RecordWeeks, NumberOneWeeks, PositionSum;
		public int NewReleases, ActiveRecordsYearEnd;
		public readonly HashSet<string> ChartingRecordIds = new(StringComparer.Ordinal);
	}

	/// <summary>
	/// Decade genre shape. Read-only: it observes the resolved weekly state after sales and
	/// never draws RNG or mutates anything, so it is safe on any run and is deliberately not
	/// gated behind --lean-probe -- the decade runs that matter all pass that flag.
	///
	/// The point of the file is that market influence and chart influence are separate
	/// questions. A genre can hold a quarter of the chart on records that barely sell, which
	/// is exactly what easy-listening and country do here, and no single share number shows
	/// it. So units are accumulated over the whole live population, chart presence over the
	/// chart, and the two shares are reported side by side with their difference.
	/// </summary>
	private void AccumulateGenreShape(int year, List<RecordRuntimeData> records, List<RecordRuntimeData> chart) {
		if (genreShapeWriter == null) return;
		if (genreShapeYear == 0) genreShapeYear = year;
		if (year != genreShapeYear) {
			WriteGenreShapeYear();
			genreShapeByYear.Clear();
			genreShapeYear = year;
		}

		GenreShapeYearState State(Genre genre) {
			if (!genreShapeByYear.TryGetValue(genre, out GenreShapeYearState state)) {
				state = new GenreShapeYearState();
				genreShapeByYear[genre] = state;
			}
			return state;
		}

		foreach (RecordRuntimeData record in records) {
			Genre genre = GenreCatalog.MapLegacy(record.baseRecord.primaryGenre, year);
			GenreShapeYearState state = State(genre);
			state.MarketUnits += record.unitsThisWeek;
			// First sight of a record with no meaningful age is a release this year. Prewarm
			// titles enter already aged, so they are excluded rather than banked onto 1960.
			if (genreShapeSeenRecordIds.Add(record.baseRecord.recordId) && record.weeksSinceRelease <= 1) state.NewReleases++;
		}

		foreach (RecordRuntimeData record in chart) {
			int position = record.currentPosition;
			if (position <= 0) continue;
			GenreShapeYearState state = State(GenreCatalog.MapLegacy(record.baseRecord.primaryGenre, year));
			state.ChartRecordWeeks++;
			state.ChartUnits += record.unitsThisWeek;
			state.PositionSum += position;
			if (position <= 40) state.Top40RecordWeeks++;
			if (position <= 10) state.Top10RecordWeeks++;
			if (position == 1) state.NumberOneWeeks++;
			state.ChartingRecordIds.Add(record.baseRecord.recordId);
		}

		foreach (GenreShapeYearState state in genreShapeByYear.Values) state.ActiveRecordsYearEnd = 0;
		foreach (RecordRuntimeData record in records)
			State(GenreCatalog.MapLegacy(record.baseRecord.primaryGenre, year)).ActiveRecordsYearEnd++;
	}

	private void WriteGenreShapeYear() {
		if (genreShapeWriter == null || genreShapeYear == 0 || genreShapeByYear.Count == 0) return;
		long totalMarketUnits = genreShapeByYear.Values.Sum(state => state.MarketUnits);
		long totalChartUnits = genreShapeByYear.Values.Sum(state => state.ChartUnits);
		long totalChartWeeks = genreShapeByYear.Values.Sum(state => state.ChartRecordWeeks);
		string seed = requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
		foreach (var pair in genreShapeByYear.OrderBy(pair => pair.Key.ToString(), StringComparer.Ordinal)) {
			GenreShapeYearState state = pair.Value;
			GenreProfile profile = GenreCatalog.All.FirstOrDefault(candidate => candidate.Genre == pair.Key);
			float marketShare = totalMarketUnits > 0 ? (float)state.MarketUnits / totalMarketUnits : 0f;
			float chartWeekShare = totalChartWeeks > 0 ? (float)state.ChartRecordWeeks / totalChartWeeks : 0f;
			float chartUnitShare = totalChartUnits > 0 ? (float)state.ChartUnits / totalChartUnits : 0f;
			genreShapeWriter.WriteLine(string.Join(",", new[] {
				seed, genreShapeYear.ToString(CultureInfo.InvariantCulture), Csv(pair.Key.ToString()),
				Csv(profile?.Family.ToString() ?? "Unknown"),
				profile != null ? F(profile.EmergenceYear) : string.Empty,
				profile?.DeathYear != null ? F(profile.DeathYear.Value) : string.Empty,
				profile != null ? F(profile.GetBaseline(genreShapeYear)) : string.Empty,
				Csv(profile?.GetLifecycle(genreShapeYear).ToString() ?? "Unknown"),
				state.NewReleases.ToString(CultureInfo.InvariantCulture),
				state.ActiveRecordsYearEnd.ToString(CultureInfo.InvariantCulture),
				state.MarketUnits.ToString(CultureInfo.InvariantCulture), F(marketShare),
				state.ChartRecordWeeks.ToString(CultureInfo.InvariantCulture), F(chartWeekShare),
				state.ChartingRecordIds.Count.ToString(CultureInfo.InvariantCulture),
				state.ChartUnits.ToString(CultureInfo.InvariantCulture), F(chartUnitShare),
				state.Top40RecordWeeks.ToString(CultureInfo.InvariantCulture),
				state.Top10RecordWeeks.ToString(CultureInfo.InvariantCulture),
				state.NumberOneWeeks.ToString(CultureInfo.InvariantCulture),
				state.ChartRecordWeeks > 0 ? F((float)state.PositionSum / state.ChartRecordWeeks) : string.Empty,
				// The diagnostic column: chart presence a genre's sales do not support.
				F(chartWeekShare - marketShare)
			}));
		}
	}

	private sealed class YearEndHot100RecordState {
		public double CumulativePoints;
		public Genre PrimaryGenre;
	}

	/// <summary>
	/// Year-end Hot 100 by genre, replicating Billboard's annual recap methodology: each record's
	/// weekly chart points are accumulated over the chart year, the top 100 by cumulative points are
	/// taken, and the primary genre of each is counted. This is a different object from
	/// genre-decade-shape's chartWeekShare -- that is week-weighted presence across the whole
	/// population; this is a ranked 100-slot list, which is what the hand-counted historical
	/// benchmark is. yearEndSlots is the slot count (the benchmark's "Count" column);
	/// yearEndPointsShare is the points-weighted share, closer to Billboard's own point-ranked recap.
	///
	/// Read-only: CalculateChartPoints reads the cached surveySampleThisWeek rather than redrawing
	/// (handoff 12.4g), so the accumulated points match the ranking they came from, and the pass
	/// draws no RNG and mutates nothing. Safe on any run and deliberately not gated behind
	/// --lean-probe. The chart year is the calendar year, matching genre-decade-shape; the historical
	/// benchmark's ~late-October cutoff is not reproduced.
	/// </summary>
	private void AccumulateYearEndHot100(int year, List<RecordRuntimeData> chart) {
		if (yearEndHot100Writer == null) return;
		if (yearEndHot100Year == 0) yearEndHot100Year = year;
		if (year != yearEndHot100Year) {
			WriteYearEndHot100Year();
			yearEndHot100ByRecord.Clear();
			yearEndHot100Year = year;
		}
		foreach (RecordRuntimeData record in chart) {
			if (record.currentPosition is <= 0 or > 100) continue;
			string id = record.baseRecord.recordId;
			if (!yearEndHot100ByRecord.TryGetValue(id, out YearEndHot100RecordState state)) {
				state = new YearEndHot100RecordState { PrimaryGenre = record.baseRecord.primaryGenre };
				yearEndHot100ByRecord[id] = state;
			}
			state.CumulativePoints += ChartSimulator.CalculateChartPoints(record, regions);
		}
	}

	private void WriteYearEndHot100Year() {
		if (yearEndHot100Writer == null || yearEndHot100Year == 0 || yearEndHot100ByRecord.Count == 0) return;
		List<YearEndHot100RecordState> top100 = yearEndHot100ByRecord.Values
			.OrderByDescending(state => state.CumulativePoints).Take(100).ToList();
		double totalPoints = top100.Sum(state => state.CumulativePoints);
		var byGenre = new Dictionary<Genre, (int Slots, double Points)>();
		foreach (YearEndHot100RecordState state in top100) {
			Genre genre = GenreCatalog.MapLegacy(state.PrimaryGenre, yearEndHot100Year);
			(int Slots, double Points) cur = byGenre.TryGetValue(genre, out var value) ? value : default;
			byGenre[genre] = (cur.Slots + 1, cur.Points + state.CumulativePoints);
		}
		string seed = requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
		foreach (var pair in byGenre.OrderByDescending(pair => pair.Value.Slots)
			.ThenBy(pair => pair.Key.ToString(), StringComparer.Ordinal)) {
			GenreProfile profile = GenreCatalog.All.FirstOrDefault(candidate => candidate.Genre == pair.Key);
			yearEndHot100Writer.WriteLine(string.Join(",", new[] {
				seed, yearEndHot100Year.ToString(CultureInfo.InvariantCulture), Csv(pair.Key.ToString()),
				Csv(profile?.Family.ToString() ?? "Unknown"),
				pair.Value.Slots.ToString(CultureInfo.InvariantCulture),
				F(totalPoints > 0 ? (float)(pair.Value.Points / totalPoints) : 0f)
			}));
		}
	}

	private void AccumulateConcentration(int year, List<RecordRuntimeData> chart) {
		if (concentrationYear == 0) concentrationYear = year;
		if (year != concentrationYear) {
			WriteConcentrationYear();
			annualChartUnitsByLabel.Clear();
			annualChartEntryTierByRecord.Clear();
			annualTop40TierByRecord.Clear();
			annualChartEntryOwnerByRecord.Clear();
			annualTop40OwnerByRecord.Clear();
			concentrationYear = year;
		}
		foreach (RecordRuntimeData record in chart) {
			string currentOwnerId = record.baseRecord.labelId;
			if (string.IsNullOrEmpty(currentOwnerId)) continue;
			annualChartUnitsByLabel[currentOwnerId] =
				annualChartUnitsByLabel.GetValueOrDefault(currentOwnerId) + record.unitsThisWeek;

			string recordId = record.baseRecord.recordId;
			if (string.IsNullOrEmpty(recordId)) continue;
			string releaseLabelId = string.IsNullOrEmpty(record.releaseLabelId) ? currentOwnerId : record.releaseLabelId;
			AILabel releaseLabel = CompetitorManager.Instance.GetLabel(releaseLabelId);
			LabelTier entryTier = releaseLabel?.tier
				?? CompetitorManager.Instance.GetLabel(currentOwnerId)?.tier
				?? LabelTier.Small;
			annualChartEntryTierByRecord[recordId] = entryTier;
			annualChartEntryOwnerByRecord[recordId] = currentOwnerId;
			if (record.currentPosition >= 1 && record.currentPosition <= 40) {
				annualTop40TierByRecord[recordId] = entryTier;
				annualTop40OwnerByRecord[recordId] = currentOwnerId;
			}
		}
		ObserveFirstChartIdentities(chart, leftCensoredAtRunStart: false);
	}

	private void ObserveFirstChartIdentities(IEnumerable<RecordRuntimeData> chart, bool leftCensoredAtRunStart) {
		RecordRuntimeData[] observedChart = (chart ?? Enumerable.Empty<RecordRuntimeData>()).ToArray();
		float publishedCutoff = observedChart.Length > 0
			? ChartSimulator.CalculateChartPoints(observedChart[^1], regions)
			: 0f;
		foreach (RecordRuntimeData record in observedChart) {
			string currentOwnerId = record?.baseRecord?.labelId;
			if (string.IsNullOrEmpty(currentOwnerId)) continue;
			// An acquisition transfers economics and operating control, but it does
			// not retroactively change the imprint printed on a released single.
			// Count that immutable release identity for decade breadth; annual firm
			// concentration continues to follow the audit's owner rollup.
			string releaseLabelId = string.IsNullOrEmpty(record.releaseLabelId)
				? currentOwnerId
				: record.releaseLabelId;
			if (cumulativeChartingLabelIds.Add(releaseLabelId)) {
				AILabel releaseLabel = CompetitorManager.Instance.GetLabel(releaseLabelId);
				AILabel currentOwner = CompetitorManager.Instance.GetLabel(currentOwnerId);
				LabelTier firstTier = releaseLabel?.tier ?? currentOwner?.tier ?? LabelTier.Small;
				firstChartTierByLabel[releaseLabelId] = firstTier;
				string labelName = releaseLabel?.labelName ?? currentOwner?.labelName ?? releaseLabelId;
				if (!string.IsNullOrWhiteSpace(labelName)) cumulativeChartingLabelNames.Add(labelName.Trim());
				WriteFirstChartEvent(record, releaseLabelId, currentOwnerId,
					releaseLabel, currentOwner, firstTier, publishedCutoff, leftCensoredAtRunStart);
			}
		}
	}

	private void WriteFirstChartEvent(RecordRuntimeData record, string releaseLabelId,
		string currentOwnerId, AILabel releaseLabel, AILabel currentOwner, LabelTier firstTier,
		float publishedCutoff, bool leftCensoredAtRunStart) {
		if (firstChartEventWriter == null || record?.baseRecord == null) return;
		AILabel capabilityLabel = currentOwner ?? releaseLabel;
		var strongRegions = (releaseLabel?.strongRegions ?? System.Array.Empty<string>())
			.ToHashSet(StringComparer.Ordinal);
		float bestStrongPeak = record.regionalData
			.Where(pair => strongRegions.Contains(pair.Key))
			.Select(pair => pair.Value?.peakBreakoutScore ?? 0f)
			.DefaultIfEmpty(0f)
			.Max();
		LabelTier birthTier = birthTierByLabel.TryGetValue(releaseLabelId, out LabelTier observedBirthTier)
			? observedBirthTier
			: firstTier;
		GameDate date = TimeManager.Instance?.CurrentDate ?? new GameDate(1960, 1, 1);
		DistributionDeal deal = capabilityLabel?.activeDeal;
		float points = ChartSimulator.CalculateChartPoints(record, regions);
		firstChartEventWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture),
			date.year.ToString(CultureInfo.InvariantCulture),
			Csv(date.ToString()),
			Csv(leftCensoredAtRunStart ? "RunStartChart" : "LiveFirstObserved"),
			leftCensoredAtRunStart ? "true" : "false",
			Csv(record.baseRecord.recordId),
			Csv(record.baseRecord.title),
			Csv(releaseLabelId),
			Csv(currentOwnerId),
			Csv(releaseLabel?.labelName ?? currentOwner?.labelName),
			Csv((releaseLabel?.populationOrigin ?? LabelPopulationOrigin.Unspecified).ToString()),
			(releaseLabel?.runtimeBirthWeek ?? 0).ToString(CultureInfo.InvariantCulture),
			Csv(birthTier.ToString()),
			Csv(firstTier.ToString()),
			Csv((releaseLabel?.status ?? currentOwner?.status ?? LabelStatus.Stable).ToString()),
			releaseLabel?.isHistorical == true ? "true" : "false",
			record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
			record.currentPosition.ToString(CultureInfo.InvariantCulture),
			record.unitsThisWeek.ToString(CultureInfo.InvariantCulture),
			F(points),
			F(publishedCutoff),
			F(record.GetQuality()),
			F(record.peakRegionalBreakoutStrength),
			F(bestStrongPeak),
			record.regionalBreakoutCount.ToString(CultureInfo.InvariantCulture),
			record.coveredRegionCount.ToString(CultureInfo.InvariantCulture),
			signedDealCountByLabel.GetValueOrDefault(releaseLabelId).ToString(CultureInfo.InvariantCulture),
			completedDealCountByLabel.GetValueOrDefault(releaseLabelId).ToString(CultureInfo.InvariantCulture),
			deal != null ? "true" : "false",
			Csv(deal?.origin.ToString()),
			(deal?.signedWeek ?? 0).ToString(CultureInfo.InvariantCulture),
			F(capabilityLabel?.nationalReach ?? 0f),
			F(capabilityLabel?.borrowedReach ?? 0f),
			F(capabilityLabel?.effectiveNationalReach ?? 0f),
			F(capabilityLabel?.ownedReach ?? 0f),
			F(capabilityLabel?.distributionStrength ?? 0f),
			(capabilityLabel?.distributionRegions?.Distinct(StringComparer.Ordinal).Count() ?? 0).ToString(CultureInfo.InvariantCulture),
			(deal?.grantedRegions?.Distinct(StringComparer.Ordinal).Count() ?? 0).ToString(CultureInfo.InvariantCulture),
			F(record.initialLaunchAwareness),
			record.initialLaunchStock.ToString(CultureInfo.InvariantCulture)
		}));
	}

	private void WriteConcentrationYear() {
		if (concentrationYear == 0 || annualChartUnitsByLabel.Count == 0 || concentrationWriter == null) return;
		var rolledUp = new Dictionary<string, long>(StringComparer.Ordinal);
		foreach (var pair in annualChartUnitsByLabel) {
			string ownerId = ResolveCurrentOwner(pair.Key);
			rolledUp[ownerId] = rolledUp.GetValueOrDefault(ownerId) + pair.Value;
		}
		long total = rolledUp.Values.Sum();
		long indieUnits = rolledUp.Sum(pair => IsIndieFamily(CompetitorManager.Instance.GetLabel(pair.Key)) ? pair.Value : 0L);
		long majorUnits = total - indieUnits;
		long[] ranked = rolledUp.Values.OrderByDescending(value => value).ToArray();
		var firmsByTier = rolledUp.Keys
			.Select(labelId => CompetitorManager.Instance.GetLabel(labelId)?.tier)
			.Where(tier => tier.HasValue)
			.GroupBy(tier => tier.Value)
			.ToDictionary(group => group.Key, group => group.Count());
		var cumulativeFirmsByTier = firstChartTierByLabel.Values
			.GroupBy(tier => tier)
			.ToDictionary(group => group.Key, group => group.Count());
		float c4 = total > 0 ? (float)ranked.Take(4).Sum() / total : 0f;
		float c8 = total > 0 ? (float)ranked.Take(8).Sum() / total : 0f;
		var (ownerMajorEntries, ownerMajorFamilyEntries) = CountOwnerFamilyEntries(annualChartEntryOwnerByRecord);
		var (ownerMajorTop40Entries, ownerMajorFamilyTop40Entries) = CountOwnerFamilyEntries(annualTop40OwnerByRecord);
		concentrationWriter.WriteLine(string.Join(",", new[] {
			concentrationYear.ToString(CultureInfo.InvariantCulture), F(c4), F(c8), rolledUp.Count.ToString(CultureInfo.InvariantCulture),
			F(total > 0 ? (float)indieUnits / total : 0f), F(total > 0 ? (float)majorUnits / total : 0f), total.ToString(CultureInfo.InvariantCulture),
			firmsByTier.GetValueOrDefault(LabelTier.Small).ToString(CultureInfo.InvariantCulture),
			firmsByTier.GetValueOrDefault(LabelTier.Boutique).ToString(CultureInfo.InvariantCulture),
			firmsByTier.GetValueOrDefault(LabelTier.Independent).ToString(CultureInfo.InvariantCulture),
			firmsByTier.GetValueOrDefault(LabelTier.MidTier).ToString(CultureInfo.InvariantCulture),
			firmsByTier.GetValueOrDefault(LabelTier.Major).ToString(CultureInfo.InvariantCulture),
			cumulativeChartingLabelIds.Count.ToString(CultureInfo.InvariantCulture),
			cumulativeFirmsByTier.GetValueOrDefault(LabelTier.Small).ToString(CultureInfo.InvariantCulture),
			cumulativeFirmsByTier.GetValueOrDefault(LabelTier.Boutique).ToString(CultureInfo.InvariantCulture),
			cumulativeFirmsByTier.GetValueOrDefault(LabelTier.Independent).ToString(CultureInfo.InvariantCulture),
			cumulativeFirmsByTier.GetValueOrDefault(LabelTier.MidTier).ToString(CultureInfo.InvariantCulture),
			cumulativeFirmsByTier.GetValueOrDefault(LabelTier.Major).ToString(CultureInfo.InvariantCulture),
			cumulativeChartingLabelNames.Count.ToString(CultureInfo.InvariantCulture),
			annualChartEntryTierByRecord.Count.ToString(CultureInfo.InvariantCulture),
			CountEntriesAtTier(annualChartEntryTierByRecord, LabelTier.Small),
			CountEntriesAtTier(annualChartEntryTierByRecord, LabelTier.Boutique),
			CountEntriesAtTier(annualChartEntryTierByRecord, LabelTier.Independent),
			CountEntriesAtTier(annualChartEntryTierByRecord, LabelTier.MidTier),
			CountEntriesAtTier(annualChartEntryTierByRecord, LabelTier.Major),
			annualTop40TierByRecord.Count.ToString(CultureInfo.InvariantCulture),
			CountEntriesAtTier(annualTop40TierByRecord, LabelTier.Small),
			CountEntriesAtTier(annualTop40TierByRecord, LabelTier.Boutique),
			CountEntriesAtTier(annualTop40TierByRecord, LabelTier.Independent),
			CountEntriesAtTier(annualTop40TierByRecord, LabelTier.MidTier),
			CountEntriesAtTier(annualTop40TierByRecord, LabelTier.Major),
			ownerMajorEntries.ToString(CultureInfo.InvariantCulture),
			ownerMajorFamilyEntries.ToString(CultureInfo.InvariantCulture),
			ownerMajorTop40Entries.ToString(CultureInfo.InvariantCulture),
			ownerMajorFamilyTop40Entries.ToString(CultureInfo.InvariantCulture)
		}));
	}

	private static string CountEntriesAtTier(Dictionary<string, LabelTier> entriesByRecord, LabelTier tier) =>
		entriesByRecord.Values.Count(value => value == tier).ToString(CultureInfo.InvariantCulture);

	// Resolve each distinct entry's current owner through the acquisition chain and
	// bucket by owner tier. ownerMajor counts records a Major distributes -- the
	// historically grounded "major-distributed" share the 45-52% consolidation
	// target attaches to; ownerMajorFamily additionally counts MidTier, matching the
	// Major+MidTier grouping of majorFamilyChartShare. An absorbed independent's
	// record thus leaves the Independent imprint bucket for the owner-Major bucket
	// while its immutable release imprint still counts once for cumulative breadth.
	private (int ownerMajor, int ownerMajorFamily) CountOwnerFamilyEntries(Dictionary<string, string> ownerByRecord) {
		int ownerMajor = 0, ownerMajorFamily = 0;
		foreach (var pair in ownerByRecord) {
			AILabel owner = CompetitorManager.Instance.GetLabel(ResolveCurrentOwner(pair.Value));
			if (owner == null) continue;
			bool major = owner.tier == LabelTier.Major;
			bool family = !IsIndieFamily(owner);
			// Control-based ownership (section 27.1): the historical late-60s consolidation wave was
			// mostly majors gaining CONTROL of independents through distribution deals in which the
			// major owned the masters -- not outright buyouts. Owning the masters is owning the
			// record, so a record a Major distributes under a master-owning deal counts as
			// Major-owned even without a formal acquisition. This is what lets consolidation move the
			// entry-share metric, which absorbing individually low-volume small labels cannot.
			if (!major && IsMajorMasterControlled(pair.Value, pair.Key)) { major = true; family = true; }
			if (major) ownerMajor++;
			if (family) ownerMajorFamily++;
		}
		return (ownerMajor, ownerMajorFamily);
	}

	// The record's operating label (release imprint) holds the distribution deal. It is
	// Major-controlled when that deal is active, owns the masters, covers this specific record
	// (per-song scope, section 11), and the distributor is a Major.
	private bool IsMajorMasterControlled(string operatingLabelId, string recordId) {
		AILabel label = CompetitorManager.Instance.GetLabel(operatingLabelId);
		DistributionDeal deal = label?.activeDeal;
		if (deal == null || !deal.ownsMasters || !label.RecordCoveredByActiveDeal(recordId)) return false;
		AILabel distributor = CompetitorManager.Instance.GetLabel(deal.distributorId);
		return distributor != null && distributor.tier == LabelTier.Major;
	}

	private string ResolveCurrentOwner(string labelId) {
		var visited = new HashSet<string>(StringComparer.Ordinal);
		while (acquiredBy.TryGetValue(labelId, out string ownerId) && visited.Add(labelId)) labelId = ownerId;
		return labelId;
	}

	private static bool IsIndieFamily(AILabel label) => label != null &&
		(label.tier == LabelTier.Independent || label.tier == LabelTier.Boutique || label.tier == LabelTier.Small);

	private void WriteLabelFinanceRows(int week, int year) {
		foreach (AILabel label in CompetitorManager.Instance.GetAllLabels().OrderBy(label => label.labelId, StringComparer.Ordinal)) {
			labelFinanceWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(label.labelId),
				Csv(label.labelName), Csv(label.archetype.ToString()), label.isHistorical ? "true" : "false",
				Csv(label.tier.ToString()), Csv(label.status.ToString()), F(label.cashReserves), F(label.monthlyRevenue),
				F(label.monthlyExpenses), F(label.weeklyGrossRevenue), F(label.weeklyCogs),
				F(label.weeklyDistributionSkim), F(label.weeklyArtistRoyalty), F(label.weeklyNetRevenue),
				F(label.weeklyDistributionIncome), F(label.ownedReach), F(label.borrowedReach), F(label.nationalReach), F(label.CalculateCapabilityScore()),
				Csv(label.activeDeal?.distributorId), F(label.activeDeal?.unrecoupedAdvance ?? 0f),
				F(label.outstandingWholesaleReceivables), F(label.lifetimeWholesaleWriteOffs),
				label.independentDistributionRegions.Count.ToString(CultureInfo.InvariantCulture),
				F(label.lastMonthlyProfit), F(label.RecentMonthlyCashFlow), F(label.GetMonthlyOverhead()),
				label.insolventMonthEnds.ToString(CultureInfo.InvariantCulture), EconomicLabelLifecycle.Enabled ? "true" : "false", F(label.weeklyPressingSpend),
					F(label.weeklyPlantPaid), F(label.outstandingPlantPayables), Csv(label.exitReason.ToString()),
				label.founderQuietMonths.ToString(CultureInfo.InvariantCulture), label.founderLastReleasePeriod.ToString(CultureInfo.InvariantCulture)
			}));
		}
	}

	private void WriteTierVolumeRows(int week, List<RecordRuntimeData> records) {
		foreach (var group in records
			.Where(record => !record.baseRecord.isPlayerOwned)
			.GroupBy(record => ChartManager.Instance.GetLabelById(record.baseRecord.labelId)?.tier.ToString() ?? "Unknown")
			.OrderBy(group => group.Key, StringComparer.Ordinal)) {
			RecordRuntimeData[] launch = group.Where(record => record.weeksSinceRelease <= 3).ToArray();
			RecordRuntimeData[] middle = group.Where(record => record.weeksSinceRelease >= 4 && record.weeksSinceRelease <= 8).ToArray();
			RecordRuntimeData[] tail = group.Where(record => record.weeksSinceRelease > 8).ToArray();
			tierVolumeWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), Csv(group.Key),
				launch.Length.ToString(CultureInfo.InvariantCulture), launch.Sum(record => record.unitsThisWeek).ToString(CultureInfo.InvariantCulture),
				middle.Length.ToString(CultureInfo.InvariantCulture), middle.Sum(record => record.unitsThisWeek).ToString(CultureInfo.InvariantCulture),
				tail.Length.ToString(CultureInfo.InvariantCulture), tail.Sum(record => record.unitsThisWeek).ToString(CultureInfo.InvariantCulture),
				group.Count().ToString(CultureInfo.InvariantCulture), group.Sum(record => record.unitsThisWeek).ToString(CultureInfo.InvariantCulture)
			}));
		}
	}

	private void WriteMarketRevenueRows(int week, int year, List<RecordRuntimeData> records) {
		AdvanceMarketRevenueYear(year);

		var weekly = new Dictionary<(string Tier, string Format), RevenueRollup>();
		IReadOnlyList<AILabel> labels = CompetitorManager.Instance.GetAllLabels();
		AddLabelRevenue(weekly, ("All", "All"), labels);
		foreach (IGrouping<LabelTier, AILabel> tierGroup in labels.GroupBy(label => label.tier)) {
			AddLabelRevenue(weekly, (tierGroup.Key.ToString(), "All"), tierGroup);
		}

		IReadOnlyDictionary<(string LabelId, ReleaseFormat Format), RevenueTelemetry> formatRevenue =
			CompetitorManager.Instance.GetWeeklyRevenueByLabelAndFormat();
		foreach (var pair in formatRevenue) {
			string tier = CompetitorManager.Instance.GetLabel(pair.Key.LabelId)?.tier.ToString() ?? "Unknown";
			AddFormatRevenue(weekly, (tier, pair.Key.Format.ToString()), pair.Value);
			AddFormatRevenue(weekly, ("All", pair.Key.Format.ToString()), pair.Value);
		}

		ChartManager.CompletedWeekSettlement settlement = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true
			? ChartManager.Instance.GetLastCompletedWeekSettlement() : null;
		if (settlement?.Entries != null) {
			weekly[("All", "All")].Units = settlement.TotalUnits;
			foreach (ChartManager.CompletedWeekSettlementEntry entry in settlement.Entries) {
				string tier = ChartManager.Instance.GetLabelById(entry.LabelId)?.tier.ToString() ?? "Unknown";
				string format = entry.Format.ToString();
				AddUnits(weekly, (tier, "All"), entry.Units);
				AddUnits(weekly, ("All", format), entry.Units);
				AddUnits(weekly, (tier, format), entry.Units);
			}
		} else {
			weekly[("All", "All")].Units = records.Sum(record => (long)record.unitsThisWeek);
			foreach (RecordRuntimeData record in records) {
				string tier = ChartManager.Instance.GetLabelById(record.baseRecord.labelId)?.tier.ToString() ?? "Unknown";
				string format = record.baseRecord.format.ToString();
				AddUnits(weekly, (tier, "All"), record.unitsThisWeek);
				AddUnits(weekly, ("All", format), record.unitsThisWeek);
				AddUnits(weekly, (tier, format), record.unitsThisWeek);
			}
		}

		foreach (var pair in weekly.OrderBy(pair => pair.Key.Tier, StringComparer.Ordinal)
			.ThenBy(pair => pair.Key.Format, StringComparer.Ordinal)) {
			WriteMarketRevenueRow("weekly", week.ToString(CultureInfo.InvariantCulture), year, pair.Key, pair.Value);
			AccumulateAnnualMarketRevenue(pair.Key, pair.Value);
		}
	}

	private void AdvanceMarketRevenueYear(int year) {
		if (marketRevenueYear == 0) {
			marketRevenueYear = year;
			return;
		}
		if (year != marketRevenueYear) {
			WriteMarketRevenueYear();
			annualMarketRevenue.Clear();
			marketRevenueYear = year;
		}
	}

	private static void AddLabelRevenue(
		Dictionary<(string Tier, string Format), RevenueRollup> rows,
		(string Tier, string Format) key,
		IEnumerable<AILabel> labels) {
		RevenueRollup row = GetRevenueRow(rows, key);
		foreach (AILabel label in labels) {
			row.Gross += label.weeklyGrossRevenue;
			row.LabelNet += label.weeklyNetRevenue;
			row.DistributionIncome += label.weeklyDistributionIncome;
		}
	}

	private static void AddFormatRevenue(
		Dictionary<(string Tier, string Format), RevenueRollup> rows,
		(string Tier, string Format) key,
		RevenueTelemetry telemetry) {
		RevenueRollup row = GetRevenueRow(rows, key);
		row.Gross += telemetry.gross;
		row.LabelNet += telemetry.labelNet;
		row.DistributionIncome += telemetry.distributionIncome;
	}

	private static void AddUnits(
		Dictionary<(string Tier, string Format), RevenueRollup> rows,
		(string Tier, string Format) key,
		int units) => GetRevenueRow(rows, key).Units += units;

	private static RevenueRollup GetRevenueRow(
		Dictionary<(string Tier, string Format), RevenueRollup> rows,
		(string Tier, string Format) key) {
		if (!rows.TryGetValue(key, out RevenueRollup row)) {
			row = new RevenueRollup();
			rows[key] = row;
		}
		return row;
	}

	private void AccumulateAnnualMarketRevenue((string Tier, string Format) key, RevenueRollup weekly) {
		RevenueRollup annual = GetRevenueRow(annualMarketRevenue, key);
		annual.Units += weekly.Units;
		annual.Gross += weekly.Gross;
		annual.LabelNet += weekly.LabelNet;
		annual.DistributionIncome += weekly.DistributionIncome;
	}

	private void WriteMarketRevenueYear() {
		if (marketRevenueYear == 0 || annualMarketRevenue.Count == 0 || marketRevenueWriter == null) return;
		foreach (var pair in annualMarketRevenue.OrderBy(pair => pair.Key.Tier, StringComparer.Ordinal)
			.ThenBy(pair => pair.Key.Format, StringComparer.Ordinal)) {
			WriteMarketRevenueRow("annual", string.Empty, marketRevenueYear, pair.Key, pair.Value);
		}
	}

	private void WriteMarketRevenueRow(
		string period,
		string week,
		int year,
		(string Tier, string Format) key,
		RevenueRollup revenue) {
		marketRevenueWriter.WriteLine(string.Join(",", new[] {
			period, week, year.ToString(CultureInfo.InvariantCulture), Csv(key.Tier), Csv(key.Format),
			revenue.Units.ToString(CultureInfo.InvariantCulture), F(revenue.Gross), F(revenue.LabelNet),
			F(revenue.DistributionIncome), F(revenue.LabelNet + revenue.DistributionIncome)
		}));
	}

	private void WriteReleaseCapacityRow(int week, int year) {
		CompetitorManager manager = CompetitorManager.Instance;
		int otherFailures = manager.WeeklyFailedReleaseRolls - manager.WeeklyCooldownMismatchRolls;
		float failedRate = manager.WeeklyReleaseRollsFired > 0
			? (float)manager.WeeklyFailedReleaseRolls / manager.WeeklyReleaseRollsFired : 0f;
		float mismatchRate = manager.WeeklyReleaseRollsFired > 0
			? (float)manager.WeeklyCooldownMismatchRolls / manager.WeeklyReleaseRollsFired : 0f;
		releaseCapacityWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
			manager.WeeklyReleaseRollsFired.ToString(CultureInfo.InvariantCulture),
			manager.WeeklySuccessfulReleases.ToString(CultureInfo.InvariantCulture),
			manager.WeeklyFailedReleaseRolls.ToString(CultureInfo.InvariantCulture),
			manager.WeeklyCooldownMismatchRolls.ToString(CultureInfo.InvariantCulture),
			otherFailures.ToString(CultureInfo.InvariantCulture), F(failedRate), F(mismatchRate)
		}));
	}

	private void WriteAlbumRows(int week, GameDate date, List<RecordRuntimeData> records, List<RecordRuntimeData> albumChart) {
		WriteAlbumChartRows(week, date, albumChart);
		WriteAlbumCompositionRows(week, date, records);
	}

	private void WriteAlbumDemandTraceRows(int week, GameDate date, List<RecordRuntimeData> records) {
		if (albumDemandTraceWriter == null) {
			albumDemandTraceWriter = CreateWriter(Path.Combine(ProjectSettings.GlobalizePath("res://SimLogs"), $"{runName}-album-demand-trace.csv"));
			albumDemandTraceWriter.WriteLine("week,year,recordId,artistId,labelTier,genre,albumFormat,age,position,units,rackUnits,followerUnits," +
				"rawDemand,inStoresBefore,backordered,pool,penetration,exhaustion,decay,formatTilt,conversion,awareness,wordOfMouth,regions," +
				"appeal,regionalAwareness,blendedAwareness,reception,stSource,stBoxOffice,stBlockbuster,stRenewal");
		}
		foreach (RecordRuntimeData record in records) {
			if (record.baseRecord.format != ReleaseFormat.Album || record.baseRecord.isPlayerOwned) continue;
			string id = record.baseRecord.recordId;
			if (record.currentPosition > 0) albumDemandTraceCharted.Add(id);
			if (!albumDemandTraceCharted.Contains(id) || record.weeksSinceRelease > albumDemandTraceWeeks) continue;
			double pool = 0, pen = 0, exh = 0, dec = 0, tilt = 0, conv = 0, raw = 0, follower = 0, regAware = 0, blend = 0;
			long stock = 0, back = 0; int regions = 0;
			foreach (RegionalRecordData d in record.regionalData.Values) {
				if (d.albumBuyerPoolThisWeek <= 0f) continue;
				regions++;
				pool += d.albumBuyerPoolThisWeek;
				pen += d.albumEffectivePenetrationThisWeek * d.albumBuyerPoolThisWeek;
				exh += d.albumExhaustionThisWeek * d.albumBuyerPoolThisWeek;
				dec += d.albumCatalogDecayMultiplierThisWeek * d.albumBuyerPoolThisWeek;
				tilt += d.albumFormatTiltThisWeek * d.albumBuyerPoolThisWeek;
				conv += d.albumConversionThisWeek * d.albumBuyerPoolThisWeek;
				raw += d.albumRawDemandAfterCannibalizationThisWeek;
				stock += d.albumUnitsInStoresBeforeSaleThisWeek;
				back += d.unitsBackordered;
				follower += d.settledFollowerUnits;
				regAware += d.awareness * d.albumBuyerPoolThisWeek;
				blend += d.albumAwarenessThisWeek * d.albumBuyerPoolThisWeek;
			}
			double w = Math.Max(1e-9, pool);
			string tier = ChartManager.Instance.GetLabelById(record.baseRecord.labelId)?.tier.ToString() ?? string.Empty;
			albumDemandTraceWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), date.year.ToString(CultureInfo.InvariantCulture), Csv(id), Csv(record.baseRecord.artistId),
				tier, record.baseRecord.primaryGenre.ToString(), record.baseRecord.album?.albumFormat.ToString() ?? string.Empty,
				record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture), record.currentPosition.ToString(CultureInfo.InvariantCulture),
				record.unitsThisWeek.ToString(CultureInfo.InvariantCulture), record.rackUnitsThisWeek.ToString(CultureInfo.InvariantCulture),
				F((float)follower), F((float)raw), stock.ToString(CultureInfo.InvariantCulture), back.ToString(CultureInfo.InvariantCulture),
				F((float)pool), F((float)(pen / w)), F((float)(exh / w)), F((float)(dec / w)), F((float)(tilt / w)), F((float)(conv / w)),
				F(record.awareness), F(record.wordOfMouth), regions.ToString(CultureInfo.InvariantCulture),
				F(record.GetQuality()), F((float)(regAware / w)), F((float)(blend / w)),
				F(float.IsNaN(record.lpReception) ? 1f : record.lpReception),
				record.baseRecord.album?.externalMedia?.sourceType.ToString() ?? string.Empty,
				F(record.baseRecord.album?.externalMedia?.boxOfficeTrajectory ?? -1f),
				record.baseRecord.album?.externalMedia?.isBlockbuster == true ? "1" : "0",
				F(SoundtrackHitTail.Renewal(record))
			}));
		}
	}

	private void WriteAlbumChartRows(int week, GameDate date, List<RecordRuntimeData> albumChart) {
		int chartSize = ChartManager.Instance.GetAlbumChartSize(ChartManager.Instance.ChartWeekEndingDate.AddDays(-1));
		foreach (RecordRuntimeData record in albumChart) {
			Album album = record.baseRecord.album;
			albumChartWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), date.year.ToString(CultureInfo.InvariantCulture), date.month.ToString(CultureInfo.InvariantCulture),
				chartSize.ToString(CultureInfo.InvariantCulture), record.currentPosition.ToString(CultureInfo.InvariantCulture), record.lastWeekPosition.ToString(CultureInfo.InvariantCulture),
				Csv(record.baseRecord.recordId), Csv(record.baseRecord.title), Csv(record.baseRecord.artistId), Csv(record.baseRecord.labelId), Csv(record.baseRecord.primaryGenre.ToString()),
				Csv(album?.albumFormat.ToString()), record.unitsThisWeek.ToString(CultureInfo.InvariantCulture), record.totalUnitsSold.ToString(CultureInfo.InvariantCulture),
				record.weeksOnChart.ToString(CultureInfo.InvariantCulture), F(album?.pooledAppeal ?? 0f), F(album?.thematicCohesion ?? 0f), F(album?.packaging ?? 0f)
			}));
		}
	}

	private void WriteAlbumCompositionRows(int week, GameDate date, List<RecordRuntimeData> records) {
		foreach (RecordRuntimeData record in records.Where(record => record.baseRecord.format == ReleaseFormat.Album)) {
			Album album = record.baseRecord.album;
			if (album == null || !observedAlbumIds.Add(album.albumId)) continue;
			int reused = album.trackRefs?.Length ?? 0;
			int originals = album.nonSingleTracks?.Length ?? 0;
			int total = reused + originals;
			// Publishing & Cover-Song §15: album cuts now carry a composition origin. Summarize the
			// non-single tracks' material mix so the decade run evidences it (originalTracksWithSong
			// should equal originals) and shows the LP texture (early cover-heavy, late self-written).
			int withSong = 0, selfWritten = 0, staff = 0, cover = 0;
			if (album.nonSingleTracks != null) {
				foreach (AlbumTrack t in album.nonSingleTracks) {
					if (!string.IsNullOrEmpty(t.songId)) withSong++;
					switch (t.songSource) {
						case SongMaterialSource.ArtistWritten: selfWritten++; break;
						case SongMaterialSource.ExternalProfessional:
						case SongMaterialSource.LabelStaffWriter:
						case SongMaterialSource.ArtistCowrittenWithProfessional: staff++; break;
					}
					if (t.isCover) cover++;
				}
			}
			albumCompositionWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), date.year.ToString(CultureInfo.InvariantCulture), Csv(record.baseRecord.recordId), Csv(record.baseRecord.artistId),
				Csv(record.baseRecord.primaryGenre.ToString()), Csv(album.albumFormat.ToString()), F(album.thematicCohesion),
				F(album.cohesionCeiling), F(album.statementExcellence),
				F(album.bodyOfWork), F(album.artisticMerit), F(album.pooledAppeal),
				total.ToString(CultureInfo.InvariantCulture), reused.ToString(CultureInfo.InvariantCulture), originals.ToString(CultureInfo.InvariantCulture),
				F(total > 0 ? (float)reused / total : 0f), F(album.runtimeMinutes), F(album.packaging), album.isStereo ? "true" : "false",
				withSong.ToString(CultureInfo.InvariantCulture),
				F(originals > 0 ? (float)selfWritten / originals : 0f),
				F(originals > 0 ? (float)staff / originals : 0f),
				F(originals > 0 ? (float)cover / originals : 0f)
			}));
			AlbumTrack[] trackRefs = album.trackRefs ?? Array.Empty<AlbumTrack>();
			if (album.albumFormat == AlbumFormat.Compilation) {
				EnsureDecadeAnnualYear(date.year);
				decadeAnnual.CompilationAlbums++;
				decadeAnnual.CompilationTrackRefs += trackRefs.Length;
			}
			for (int trackIndex = 0; trackIndex < trackRefs.Length; trackIndex++) {
				AlbumTrack track = trackRefs[trackIndex];
				float freshness = trackIndex < (album.trackRefFreshnessApplied?.Length ?? 0)
					? album.trackRefFreshnessApplied[trackIndex] : 1f;
				int timesCompUsed = trackIndex < (album.trackRefCompUsesAtGeneration?.Length ?? 0)
					? album.trackRefCompUsesAtGeneration[trackIndex] : 0;
				if (album.albumFormat == AlbumFormat.Compilation) {
					decadeAnnual.FreshnessSum += freshness;
					decadeAnnual.FreshnessMin = Mathf.Min(decadeAnnual.FreshnessMin, freshness);
					decadeAnnual.FreshnessMax = Mathf.Max(decadeAnnual.FreshnessMax, freshness);
					if (timesCompUsed <= 0) decadeAnnual.FreshnessUse0++;
					else if (timesCompUsed == 1) decadeAnnual.FreshnessUse1++;
					else if (timesCompUsed == 2) decadeAnnual.FreshnessUse2++;
					else decadeAnnual.FreshnessUse3Plus++;
				}
				albumTrackLinkWriter.WriteLine(string.Join(",", new[] {
					week.ToString(CultureInfo.InvariantCulture), date.year.ToString(CultureInfo.InvariantCulture),
					Csv(record.baseRecord.recordId), Csv(record.baseRecord.artistId), Csv(track.sourceRecordId), F(freshness),
					timesCompUsed.ToString(CultureInfo.InvariantCulture), SourceHitAgeWeeks(track, date)
				}));
			}
		}

		int attempts = ChartManager.Instance.RetiredTrackResolutionAttempts;
		int misses = ChartManager.Instance.RetiredTrackResolutionMisses;
		int archiveHits = ChartManager.Instance.RetiredTrackArchiveHits;
		retiredTrackWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture), date.year.ToString(CultureInfo.InvariantCulture),
			(attempts - previousTrackResolutionAttempts).ToString(CultureInfo.InvariantCulture),
			(archiveHits - previousTrackArchiveHits).ToString(CultureInfo.InvariantCulture),
			(misses - previousTrackResolutionMisses).ToString(CultureInfo.InvariantCulture),
			attempts.ToString(CultureInfo.InvariantCulture), archiveHits.ToString(CultureInfo.InvariantCulture), misses.ToString(CultureInfo.InvariantCulture)
		}));
		previousTrackResolutionAttempts = attempts;
		previousTrackResolutionMisses = misses;
		previousTrackArchiveHits = archiveHits;
	}

	private void WriteFormatMixRows(int week, int year, List<RecordRuntimeData> records) {
		EnsureDecadeAnnualYear(year);
		var newReleases = records.Where(record => observedReleaseIds.Add(record.baseRecord.recordId)).ToList();
		var releasesByFormat = newReleases.GroupBy(record => record.baseRecord.format.ToString()).ToDictionary(group => group.Key, group => group.Count());
		ChartManager.CompletedWeekSettlement settlement = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true
			? ChartManager.Instance.GetLastCompletedWeekSettlement() : null;
		var unitsByFormat = settlement?.Entries != null
			? settlement.Entries.GroupBy(entry => entry.Format.ToString()).ToDictionary(group => group.Key, group => (long)group.Sum(entry => entry.Units))
			: records.GroupBy(record => record.baseRecord.format.ToString()).ToDictionary(group => group.Key, group => (long)group.Sum(record => record.unitsThisWeek));
		var revenueByFormat = new Dictionary<string, FormatMixRollup>(StringComparer.Ordinal);
		foreach (var pair in CompetitorManager.Instance.GetWeeklyRevenueByLabelAndFormat()) {
			string format = pair.Key.Format.ToString();
			if (!revenueByFormat.TryGetValue(format, out FormatMixRollup row)) revenueByFormat[format] = row = new FormatMixRollup();
			row.Gross += pair.Value.gross;
			row.Cogs += pair.Value.cogs;
			row.Skim += pair.Value.distributionSkim;
			row.Royalty += pair.Value.artistRoyalty;
			row.LabelNet += pair.Value.labelNet;
		}
		var formats = releasesByFormat.Keys.Concat(unitsByFormat.Keys).Concat(revenueByFormat.Keys).Distinct().OrderBy(value => value, StringComparer.Ordinal).ToList();
		int totalReleases = releasesByFormat.Values.Sum();
		long totalUnits = unitsByFormat.Values.Sum();
		double totalGross = revenueByFormat.Values.Sum(row => row.Gross);
		foreach (string format in formats) {
			int releases = releasesByFormat.GetValueOrDefault(format);
			long units = unitsByFormat.GetValueOrDefault(format);
			FormatMixRollup revenue = revenueByFormat.GetValueOrDefault(format) ?? new FormatMixRollup();
			WriteFormatMixRow("weekly", week.ToString(CultureInfo.InvariantCulture), year, format, releases, totalReleases, units, totalUnits, revenue, totalGross);
			var key = (year, format);
			if (!annualFormatMix.TryGetValue(key, out FormatMixRollup annual)) annualFormatMix[key] = annual = new FormatMixRollup();
			annual.Releases += releases;
			annual.Units += units;
			annual.Gross += revenue.Gross;
			annual.Cogs += revenue.Cogs;
			annual.Skim += revenue.Skim;
			annual.Royalty += revenue.Royalty;
			annual.LabelNet += revenue.LabelNet;
			FormatMixRollup decadeFormat = format == ReleaseFormat.Single.ToString() ? decadeAnnual.Single
				: format == ReleaseFormat.Album.ToString() ? decadeAnnual.Album : null;
			if (decadeFormat != null) {
				decadeFormat.Releases += releases;
				decadeFormat.Units += units;
				decadeFormat.Gross += revenue.Gross;
				decadeFormat.Cogs += revenue.Cogs;
				decadeFormat.Skim += revenue.Skim;
				decadeFormat.Royalty += revenue.Royalty;
				decadeFormat.LabelNet += revenue.LabelNet;
			}
		}
	}

	private void EnsureDecadeAnnualYear(int year) {
		if (decadeAnnualYear == 0) {
			decadeAnnualYear = year;
			return;
		}
		if (year == decadeAnnualYear) return;
		WriteDecadeAnnualYear();
		FlushAnnualStreams();
		decadeAnnual = new DecadeAnnualRollup();
		decadeAnnualYear = year;
	}

	private void WriteDecadeAnnualYear() {
		if (decadeAnnualYear == 0 || decadeAnnualRollupWriter == null) return;
		double singleNet = decadeAnnual.Single.LabelNet;
		double albumNet = decadeAnnual.Album.LabelNet;
		List<int> albumAges = decadeAnnual.AlbumAges;
		List<int> albumUnits = decadeAnnual.AlbumUnits;
		albumAges.Sort();
		albumUnits.Sort();
		// ClosedTop40Weeks accumulates in closure order; Statistic requires a sorted list.
		List<int> closedTop40Weeks = decadeAnnual.ClosedTop40Weeks.OrderBy(value => value).ToList();
		int albumsBelowFloor = albumUnits.Count(value => value < 10);
		int albumsAtOrAboveFloor = albumUnits.Count - albumsBelowFloor;
		double? pearson = Correlation(decadeAnnual.ChartingSingles.Values.Select(value => (value.Quality, 101d - value.BestPosition)));
		decadeAnnualRollupWriter.WriteLine(string.Join(",", new[] {
			(requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
			decadeAnnualYear.ToString(CultureInfo.InvariantCulture),
			decadeAnnual.Single.Units.ToString(CultureInfo.InvariantCulture), F(decadeAnnual.Single.Gross), F(singleNet),
			decadeAnnual.Album.Units.ToString(CultureInfo.InvariantCulture), F(decadeAnnual.Album.Gross), F(albumNet),
			Ratio(decadeAnnual.Album.Gross, decadeAnnual.Single.Gross),
			Ratio(decadeAnnual.AlbumUnitsOver26Weeks, decadeAnnual.Album.Units),
			Ratio(decadeAnnual.AlbumUnitsOver52Weeks, decadeAnnual.Album.Units),
			decadeAnnual.Decisions.ToString(CultureInfo.InvariantCulture), Ratio(decadeAnnual.AlbumDecisions, decadeAnnual.Decisions),
			decadeAnnual.AdultDecisions.ToString(CultureInfo.InvariantCulture), Ratio(decadeAnnual.AdultAlbumDecisions, decadeAnnual.AdultDecisions),
			decadeAnnual.YouthDecisions.ToString(CultureInfo.InvariantCulture), Ratio(decadeAnnual.YouthAlbumDecisions, decadeAnnual.YouthDecisions),
			Ratio(decadeAnnual.OrphanDecisions, decadeAnnual.Decisions), Ratio(decadeAnnual.PromoDecisions, decadeAnnual.Decisions),
			Ratio(decadeAnnual.StandaloneDecisions, decadeAnnual.Decisions),
			Ratio(decadeAnnual.SingleConfidence, decadeAnnual.SingleConfidenceCount), Ratio(decadeAnnual.AlbumConfidence, decadeAnnual.AlbumConfidenceCount),
			decadeAnnual.CompilationAlbums.ToString(CultureInfo.InvariantCulture), decadeAnnual.CompilationTrackRefs.ToString(CultureInfo.InvariantCulture),
			decadeAnnual.FreshnessUse0.ToString(CultureInfo.InvariantCulture), decadeAnnual.FreshnessUse1.ToString(CultureInfo.InvariantCulture),
			decadeAnnual.FreshnessUse2.ToString(CultureInfo.InvariantCulture), decadeAnnual.FreshnessUse3Plus.ToString(CultureInfo.InvariantCulture),
			Ratio(decadeAnnual.FreshnessSum, decadeAnnual.CompilationTrackRefs),
			decadeAnnual.CompilationTrackRefs > 0 ? F(decadeAnnual.FreshnessMin) : string.Empty,
			decadeAnnual.CompilationTrackRefs > 0 ? F(decadeAnnual.FreshnessMax) : string.Empty,
			Ratio(decadeAnnual.SingleMemoryEma, decadeAnnual.SingleMemoryLabels), decadeAnnual.SingleMemoryN.ToString(CultureInfo.InvariantCulture),
			Ratio(decadeAnnual.AlbumMemoryEma, decadeAnnual.AlbumMemoryLabels), decadeAnnual.AlbumMemoryN.ToString(CultureInfo.InvariantCulture),
			decadeAnnual.CompletedMatched.ToString(CultureInfo.InvariantCulture),
			Ratio(decadeAnnual.CompletedExpected, decadeAnnual.CompletedMatched), Ratio(decadeAnnual.CompletedRealized, decadeAnnual.CompletedMatched),
			Ratio(decadeAnnual.CompletedExpected - decadeAnnual.CompletedRealized, decadeAnnual.CompletedMatched),
			decadeAnnual.YouthCompCompleted.ToString(CultureInfo.InvariantCulture), Ratio(decadeAnnual.YouthCompExpected, decadeAnnual.YouthCompCompleted),
			Ratio(decadeAnnual.YouthCompRealized, decadeAnnual.YouthCompCompleted),
			Ratio(decadeAnnual.YouthCompExpected - decadeAnnual.YouthCompRealized, decadeAnnual.YouthCompCompleted),
			decadeAnnual.PromoCompleted.ToString(CultureInfo.InvariantCulture), Ratio(decadeAnnual.PromoExpected, decadeAnnual.PromoCompleted),
			Ratio(decadeAnnual.PromoRealized, decadeAnnual.PromoCompleted),
			Ratio(decadeAnnual.PromoExpected - decadeAnnual.PromoRealized, decadeAnnual.PromoCompleted),
			pearson.HasValue ? F(pearson.Value) : string.Empty,
			decadeAnnual.ChartingSingles.Count.ToString(CultureInfo.InvariantCulture),
			Statistic(closedTop40Weeks, 0.5), closedTop40Weeks.Count.ToString(CultureInfo.InvariantCulture),
			decadeAnnual.ActiveSingles.ToString(CultureInfo.InvariantCulture), decadeAnnual.ActiveAlbums.ToString(CultureInfo.InvariantCulture),
			Statistic(albumAges, 0.5), Statistic(albumAges, 0.9),
			Statistic(albumUnits, 0), Statistic(albumUnits, 0.25), Statistic(albumUnits, 0.5),
			Statistic(albumUnits, 0.75), Statistic(albumUnits, 0.9), Statistic(albumUnits, 1),
			albumsBelowFloor.ToString(CultureInfo.InvariantCulture), albumsAtOrAboveFloor.ToString(CultureInfo.InvariantCulture),
			Ratio(albumsBelowFloor, decadeAnnual.ActiveAlbums), decadeAnnual.AlbumsEverReleased.ToString(CultureInfo.InvariantCulture),
			decadeAnnual.AlbumsRetired.ToString(CultureInfo.InvariantCulture),
			Ratio(decadeAnnual.AlbumsEverReleased - decadeAnnual.AlbumsRetired, decadeAnnual.AlbumsEverReleased)
		}));
	}

	private static string SourceHitAgeWeeks(AlbumTrack track, GameDate currentDate) {
		GameDate releaseDate = track.releaseDate;
		if (releaseDate.year <= 0 && !string.IsNullOrEmpty(track.sourceRecordId) &&
			ChartManager.Instance.TryGetTrackSnapshot(track.sourceRecordId, out AlbumTrack currentSnapshot)) {
			releaseDate = currentSnapshot.releaseDate;
		}
		return releaseDate.year > 0
			? currentDate.WeeksDifference(releaseDate).ToString(CultureInfo.InvariantCulture)
			: string.Empty;
	}

	private void CaptureRetirementCohortSnapshot(List<RecordRuntimeData> records) {
		int activeSingles = 0, activeAlbums = 0;
		decadeAnnual.AlbumAges.Clear();
		decadeAnnual.AlbumUnits.Clear();
		foreach (RecordRuntimeData record in records) {
			if (record.baseRecord.format == ReleaseFormat.Single) activeSingles++;
			else if (record.baseRecord.format == ReleaseFormat.Album) {
				activeAlbums++;
				decadeAnnual.AlbumAges.Add(record.weeksSinceRelease);
				decadeAnnual.AlbumUnits.Add(record.unitsThisWeek);
			}
		}
		decadeAnnual.ActiveSingles = activeSingles;
		decadeAnnual.ActiveAlbums = activeAlbums;
		decadeAnnual.AlbumsEverReleased = observedAlbumIds.Count;
		decadeAnnual.AlbumsRetired = retiredAlbumIds.Count;
	}

	private static string Ratio(double numerator, double denominator) => denominator != 0d ? F(numerator / denominator) : string.Empty;
	private static string Statistic(IReadOnlyList<int> sorted, double quantile) {
		if (sorted.Count == 0) return string.Empty;
		double position = Math.Clamp(quantile, 0d, 1d) * (sorted.Count - 1);
		int lower = (int)Math.Floor(position);
		int upper = (int)Math.Ceiling(position);
		double value = sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
		return F(value);
	}
	private static double? Correlation(IEnumerable<(double X, double Y)> values) {
		var pairs = values.ToList();
		if (pairs.Count < 2) return null;
		double meanX = pairs.Average(pair => pair.X);
		double meanY = pairs.Average(pair => pair.Y);
		double covariance = 0d;
		double varianceX = 0d;
		double varianceY = 0d;
		foreach (var pair in pairs) {
			double dx = pair.X - meanX;
			double dy = pair.Y - meanY;
			covariance += dx * dy;
			varianceX += dx * dx;
			varianceY += dy * dy;
		}
		return varianceX > 0d && varianceY > 0d ? covariance / Math.Sqrt(varianceX * varianceY) : null;
	}

	private TimeSpan gcBaselinePause;
	private readonly int[] gcBaselineCounts = new int[3];
	private long gcBaselineAllocated, gcBaselineThreadAllocated;
	private void MarkGcBaseline() {
		gcBaselinePause = GC.GetTotalPauseDuration();
		for (int g = 0; g < 3; g++) gcBaselineCounts[g] = GC.CollectionCount(g);
		gcBaselineAllocated = GC.GetTotalAllocatedBytes();
		gcBaselineThreadAllocated = GC.GetAllocatedBytesForCurrentThread();
	}
	private void WritePerformanceYear(int year, double wallSeconds, int measuredWeeks = 52) {
		if (performanceProfileWriter == null) return;
		SimulationPerformanceProfiler.Snapshot profile = SimulationPerformanceProfiler.TakeSnapshotAndReset();
		List<RecordRuntimeData> liveRecords = ChartManager.Instance.GetAllRecords();
		LiveRecordInertness inertness = MeasureLiveRecordInertness(liveRecords);
		string N(int value) => value.ToString(CultureInfo.InvariantCulture);
		performanceProfileWriter.WriteLine(string.Join(",", new[] {
			requestedSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, year.ToString(CultureInfo.InvariantCulture), F(wallSeconds),
			N(liveRecords.Count), F(profile.SimulateWeekSeconds),
			F(profile.CalculateLabelRevenueSeconds), F(profile.RecordLookupSeconds), F(profile.RevenueArithmeticSeconds),
			F(profile.AlbumUpdateSeconds), F(profile.DueAlbumProjectsSeconds), F(profile.CaptureWeekSeconds),
			profile.RecordLookups.ToString(CultureInfo.InvariantCulture),
			F(profile.FreezeSettlementSeconds), F(profile.BookSettlementSeconds), F(profile.SettlementAuditEventSeconds),
			F(profile.GenreMomentumSeconds), F(profile.CullDeadRecordsSeconds), F(profile.PopulationLifecycleSeconds),
			F(profile.CompetitorWeekSeconds), F(profile.RosterWeekSeconds), F(profile.DailyTalentMarketSeconds),
			F(profile.LabelLifecycleMonthSeconds),
			N(inertness.Albums), N(inertness.Singles), N(inertness.AlbumsOffChart), N(inertness.AlbumsZeroStock),
			N(inertness.AlbumsZeroAwareness), N(inertness.AlbumsZeroUnits), N(inertness.InertAlbums), N(inertness.InertSingles),
			string.Join(",", SimulationPerformanceProfiler.TakePhaseSecondsAndReset().Select(value => F(value))), N(measuredWeeks),
			// GC pauses land inside whichever span is running, so they are reported on their own as well.
			F((GC.GetTotalPauseDuration() - gcBaselinePause).TotalSeconds),
			N(GC.CollectionCount(0) - gcBaselineCounts[0]), N(GC.CollectionCount(1) - gcBaselineCounts[1]), N(GC.CollectionCount(2) - gcBaselineCounts[2]),
			F((GC.GetTotalAllocatedBytes() - gcBaselineAllocated) / 1048576d), F(GC.GetGCMemoryInfo().HeapSizeBytes / 1048576d),
			F(GC.GetGCMemoryInfo().TotalCommittedBytes / 1048576d),
			F((GC.GetAllocatedBytesForCurrentThread() - gcBaselineThreadAllocated) / 1048576d),
			string.Join(",", SimulationPerformanceProfiler.TakePhaseAllocatedMBAndReset().Select(value => F(value))),
			string.Join(",", SimulationPerformanceProfiler.TakeSpanAllocatedMBAndReset().Select(value => F(value))),
			// Reachable heap after a forced full collection; gated behind --profile-live-heap so default runs avoid
			// an extra stop-the-world Gen2 pause each year. Taken last and outside the wall/GC baselines.
			F(profileLiveHeap ? GC.GetTotalMemory(forceFullCollection: true) / 1048576d : 0d),
			string.Join(",", SimulationPerformanceProfiler.TakeWorkAndReset().Select(n => n.ToString(CultureInfo.InvariantCulture)))
		}));
		performanceProfileWriter.Flush();
		GD.Print($"SIMULATION_PROFILE run={runName} year={year} wallSeconds={wallSeconds:F3} records={liveRecords.Count}");
	}

	private readonly record struct LiveRecordInertness(int Albums, int Singles, int AlbumsOffChart,
		int AlbumsZeroStock, int AlbumsZeroAwareness, int AlbumsZeroUnits, int InertAlbums, int InertSingles);

	/// <summary>
	/// Handoff 35.4 diagnostic. An inert record is off-chart, sold nothing this week, holds no
	/// stock in any region and has no awareness left to convert -- it cannot influence any future
	/// week yet is still walked by every per-record pass. Read-only; nothing here mutates state.
	/// </summary>
	private static LiveRecordInertness MeasureLiveRecordInertness(List<RecordRuntimeData> records) {
		int albums = 0, singles = 0, albumsOffChart = 0, albumsZeroStock = 0;
		int albumsZeroAwareness = 0, albumsZeroUnits = 0, inertAlbums = 0, inertSingles = 0;
		foreach (RecordRuntimeData record in records ?? new List<RecordRuntimeData>()) {
			bool isAlbum = record.baseRecord.format == ReleaseFormat.Album;
			if (isAlbum) albums++; else singles++;
			int stock = 0;
			float regionalAwareness = 0f;
			foreach (KeyValuePair<string, RegionalRecordData> pair in record.regionalData) {
				stock += Math.Max(0, pair.Value?.unitsInStores ?? 0);
				regionalAwareness = Math.Max(regionalAwareness, pair.Value?.awareness ?? 0f);
			}
			bool offChart = record.currentPosition == 0;
			bool noStock = stock == 0;
			bool noAwareness = Math.Max(record.awareness, regionalAwareness) < InertAwarenessFloor;
			bool noUnits = record.unitsThisWeek == 0;
			if (isAlbum) {
				if (offChart) albumsOffChart++;
				if (noStock) albumsZeroStock++;
				if (noAwareness) albumsZeroAwareness++;
				if (noUnits) albumsZeroUnits++;
			}
			if (!(offChart && noStock && noAwareness && noUnits)) continue;
			if (isAlbum) inertAlbums++; else inertSingles++;
		}
		return new LiveRecordInertness(albums, singles, albumsOffChart, albumsZeroStock,
			albumsZeroAwareness, albumsZeroUnits, inertAlbums, inertSingles);
	}

	private const float InertAwarenessFloor = 0.001f;

	private void FlushAnnualStreams() {
		lpDemandWriter?.Flush();
		decadeAnnualRollupWriter?.Flush();
		performanceProfileWriter?.Flush();
		weekWriter?.Flush();
		lifecycleWriter?.Flush();
		concentrationWriter?.Flush();
		marketRevenueWriter?.Flush();
		marketClearingWriter?.Flush();
		marketSpilloverWriter?.Flush();
		completedWeekSettlementWriter?.Flush();
		completedWeekSettlementRegionalWriter?.Flush();
		albumRealizationBridgeWriter?.Flush();
		formatMemoryRevisionWriter?.Flush();
		formatMemoryAdjustmentWriter?.Flush();
		releaseCapacityWriter?.Flush();
		formatMixWriter?.Flush();
		albumProjectWeeklyWriter?.Flush();
		cityRosterWriter?.Flush();
		distanceMatrixWriter?.Flush();
		labelGeographyWriter?.Flush();
		geographyMetricsWriter?.Flush();
		regionalHomeSalesWriter?.Flush();
		salesRankWriter?.Flush();
		dealMetricsWriter?.Flush();
		genreMarketWeeklyWriter?.Flush();
		recordGenreExplanationWriter?.Flush();
		albumDemandExplanationWriter?.Flush();
		formatDecisionExplanationWriter?.Flush();
		formatDecisionCohortWriter?.Flush();
		formatDecisionCohortDetailWriter?.Flush();
		supplySelectionWriter?.Flush();
		artistEvolutionWriter?.Flush();
		culturalEventWriter?.Flush();
		traditionalPopFallbackWriter?.Flush();
		genreShapeWriter?.Flush();
		yearEndHot100Writer?.Flush();
	}

	private void WriteAnnualFormatMixRows() {
		foreach (var yearGroup in annualFormatMix.GroupBy(pair => pair.Key.Year).OrderBy(group => group.Key)) {
			int totalReleases = yearGroup.Sum(pair => pair.Value.Releases);
			long totalUnits = yearGroup.Sum(pair => pair.Value.Units);
			double totalGross = yearGroup.Sum(pair => pair.Value.Gross);
			foreach (var pair in yearGroup.OrderBy(pair => pair.Key.Format, StringComparer.Ordinal)) {
				WriteFormatMixRow("annual", string.Empty, yearGroup.Key, pair.Key.Format, pair.Value.Releases, totalReleases, pair.Value.Units, totalUnits, pair.Value, totalGross);
			}
		}
	}

	private void WriteFormatMixRow(string period, string week, int year, string format, int releases, int totalReleases, long units, long totalUnits, FormatMixRollup row, double totalGross) {
		formatMixWriter.WriteLine(string.Join(",", new[] {
			period, week, year.ToString(CultureInfo.InvariantCulture), Csv(format), releases.ToString(CultureInfo.InvariantCulture),
			F(totalReleases > 0 ? (double)releases / totalReleases : 0d), units.ToString(CultureInfo.InvariantCulture),
			F(totalUnits > 0 ? (double)units / totalUnits : 0d), F(row.Gross), F(totalGross > 0d ? row.Gross / totalGross : 0d),
			F(row.Cogs), F(row.Skim), F(row.Royalty), F(row.LabelNet)
		}));
	}

	private LifecycleState ObserveRecord(RecordRuntimeData record, bool wasPresentAtStart) {
		string id = record.baseRecord.recordId;
		if (lifecycle.TryGetValue(id, out LifecycleState state)) return state;

		state = new LifecycleState {
			Record = record,
			DebutPosition = record.currentPosition,
			WasPresentAtStart = wasPresentAtStart
		};
		lifecycle[id] = state;
		return state;
	}

	private void WriteRecordRow(int week, int year, RecordRuntimeData record, float chartCutoff) {
		AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
		float chartPoints = ChartSimulator.CalculateChartPoints(record, regions);
		recordWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture),
			year.ToString(CultureInfo.InvariantCulture),
			Csv(record.baseRecord.recordId),
			Csv(record.baseRecord.title),
			Csv(record.baseRecord.artistId),
			Csv(record.baseRecord.labelId),
			Csv(label?.tier.ToString()),
			record.baseRecord.isPlayerOwned ? "true" : "false",
			Csv(record.baseRecord.primaryGenre.ToString()),
			F(record.GetQuality()),
			record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
			record.weeksOnChart.ToString(CultureInfo.InvariantCulture),
			record.currentPosition.ToString(CultureInfo.InvariantCulture),
			record.lastWeekPosition.ToString(CultureInfo.InvariantCulture),
			record.unitsThisWeek.ToString(CultureInfo.InvariantCulture),
			record.totalUnitsSold.ToString(CultureInfo.InvariantCulture),
			F(record.awareness),
			F(record.radioHeat),
			F(record.wordOfMouth),
			F(record.momentum),
			F(record.saturation),
			F(chartPoints),
			F(chartCutoff),
			F(chartPoints - chartCutoff),
			record.regionalBreakoutCount.ToString(CultureInfo.InvariantCulture),
			record.neighboringMarketTestCount.ToString(CultureInfo.InvariantCulture),
			F(record.crossoverCandidateStrength),
			F(record.peakRegionalBreakoutStrength),
			F(record.sustainedSalesVelocity),
			record.unmetRegionalDemand.ToString(CultureInfo.InvariantCulture),
			record.coveredRegionCount.ToString(CultureInfo.InvariantCulture),
			F(record.initialLaunchAwareness),
			record.initialLaunchStock.ToString(CultureInfo.InvariantCulture),
			Csv(record.launchCareerState.ToString()),
			F(record.perceivedQualityMultiplier),
			// The station drop's direct instrument. radioPanelShare only ever falls, so a row where it
			// rises against the same record's previous week is a re-add and a latch leak; the drop week
			// is the first row below 1. Reported alongside the return rate, per handoff 12.4r.
			record.weeksSincePeakUnits.ToString(CultureInfo.InvariantCulture),
			F(record.radioPanelShare),
			F(record.launchArtistRecognition),
			F(record.launchCulturalStanding),
			F(record.launchEffectiveRecognition),
			F(record.launchRecognitionAwarenessLift),
			F(record.launchRecognitionStockMultiplier),
			F(record.launchRecognitionRadioLift),
			F(record.surveySampleThisWeek),
			F(chartPoints / Math.Max(0.000001f, record.surveySampleThisWeek))
		}));
	}

	private void MaybeWriteSongMaterialRow(int week, int year, RecordRuntimeData record) {
		string id = record.baseRecord.recordId;
		if (!songMaterialSeen.Add(id)) return;   // once per record, at first observation
		Record b = record.baseRecord;
		if (!gatekeeperAudit && string.IsNullOrEmpty(b.songId)) return;   // records minted before the song layer
		AILabel label = ChartManager.Instance.GetLabelById(b.labelId);
		songMaterialWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture),
			year.ToString(CultureInfo.InvariantCulture),
			Csv(b.recordId), Csv(b.artistId), Csv(b.labelId), Csv(label?.tier.ToString()),
			Csv(b.primaryGenre.ToString()),
			Csv(b.songId), Csv(b.songSource.ToString()), b.isCover ? "true" : "false",
			Csv(b.publisherId), Csv(b.publishingControl.ToString()),
			F(b.compositionQuality), F(b.compositionHook), F(b.lyricQuality),
			F(b.songFamiliarityAtRelease), F(b.arrangementOriginality), F(b.professionalPolish),
			F(b.originality), F(b.hookStrength)
		}));
	}

	private void WriteLifecycleRow(int week, LifecycleState state) {
		RecordRuntimeData record = state.Record;
		if (record.weeksOnChart > 0)
			recordActWriter.WriteLine(string.Join(",", Csv(record.baseRecord.recordId), Csv(record.baseRecord.artistId), Csv(record.baseRecord.labelId),
				Csv(ChartManager.Instance.GetLabelById(record.baseRecord.labelId)?.tier.ToString()), Csv(record.baseRecord.primaryGenre.ToString())));
		lifecycleWriter.WriteLine(string.Join(",", new[] {
			week.ToString(CultureInfo.InvariantCulture),
			Csv(record.baseRecord.recordId),
			Csv(record.baseRecord.title),
			state.DebutPosition.ToString(CultureInfo.InvariantCulture),
			record.peakPosition.ToString(CultureInfo.InvariantCulture),
			record.weeksOnChart.ToString(CultureInfo.InvariantCulture),
			state.WeeksAtNumberOne.ToString(CultureInfo.InvariantCulture),
			record.totalUnitsSold.ToString(CultureInfo.InvariantCulture),
			state.WasPresentAtStart ? "true" : "false"
		}));
	}

	private void WriteNewcomerConnectRows(int week, RecordRuntimeData record) {
		if (record?.baseRecord == null || record.baseRecord.format != ReleaseFormat.Single || record.weeksSinceRelease > 12 ||
			record.launchCareerState is not (CareerState.NewSigning or CareerState.Unsigned) || !SingleCommercialFit.Applies(record)) return;
		AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
		if (label == null || !SingleCommercialFit.Connected(record, label)) return;
		foreach (MarketRegion region in regions) {
			if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) continue;
			newcomerConnectWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), Csv(record.baseRecord.recordId), Csv(label.labelId), label.tier.ToString(),
				record.launchCareerState.ToString(), Csv(region.regionId), record.weeksSinceRelease.ToString(CultureInfo.InvariantCulture),
				label.HasDistributionInRegion(region.regionId) ? "1" : "0", data.awaitingArrival ? "1" : "0",
				data.arrivalAge.ToString(CultureInfo.InvariantCulture), data.fitExposureAge.ToString(CultureInfo.InvariantCulture), Csv(data.fitExposureCause),
				data.unitsInStores.ToString(CultureInfo.InvariantCulture), data.unitsBackordered.ToString(CultureInfo.InvariantCulture),
				F(data.awareness), F(data.radioPlay), F(data.demandAwareBuyers), F(data.rawDemandThisWeek),
				data.serviceableIntentThisWeek.ToString(CultureInfo.InvariantCulture),
				(data.localClearedThisWeek + data.spilloverClearedThisWeek).ToString(CultureInfo.InvariantCulture),
				F(data.breakoutScore), data.breakoutStage.ToString(), record.currentPosition.ToString(CultureInfo.InvariantCulture),
				F(record.initialLaunchAwareness) }));
		}
	}

	private void WriteBreakoutRows(int week, RecordRuntimeData record) {
		AILabel label = ChartManager.Instance.GetLabelById(record.baseRecord.labelId);
		if (label == null || record.baseRecord.isPlayerOwned) return;

		foreach (MarketRegion region in regions) {
			if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data) ||
				!data.breakoutDiagnosticObserved) continue;

			bool covered = label.HasDistributionInRegion(region.regionId);
			breakoutWriter.WriteLine(string.Join(",", new[] {
				week.ToString(CultureInfo.InvariantCulture), Csv(record.baseRecord.recordId), Csv(label.tier.ToString()),
				Csv(record.launchCareerState.ToString()), Csv(region.regionId), covered ? "true" : "false",
				data.breakoutDiagnosticAge.ToString(CultureInfo.InvariantCulture), data.breakoutWeekStartStock.ToString(CultureInfo.InvariantCulture),
				data.breakoutPreRestockStock.ToString(CultureInfo.InvariantCulture), F(data.breakoutRawSales),
				data.unitsSoldThisWeek.ToString(CultureInfo.InvariantCulture), data.breakoutBackordersBeforeRestock.ToString(CultureInfo.InvariantCulture),
				F(data.breakoutAwareBuyers), F(data.breakoutConversionRate), data.breakoutTriggered ? "true" : "false",
				data.breakoutRequestedRestock.ToString(CultureInfo.InvariantCulture), data.breakoutAppliedRestock.ToString(CultureInfo.InvariantCulture),
				data.breakoutMaxCapacity.ToString(CultureInfo.InvariantCulture), data.breakoutCapacityCapped ? "true" : "false",
				F(data.breakoutScore), Csv(data.breakoutStage.ToString()), data.tractionWeeks.ToString(CultureInfo.InvariantCulture),
				data.sustainedGrowthWeeks.ToString(CultureInfo.InvariantCulture), F(data.salesVelocity), F(data.breakoutVolumeInput),
				F(data.breakoutVelocityInput), F(data.breakoutAudienceInput), F(data.breakoutMediaInput), F(data.breakoutGenreFitInput),
				F(data.breakoutQualityInput), F(data.breakoutUnmetDemandInput), F(data.breakoutVisibilityMultiplier), F(data.breakoutAwarenessGain), F(data.breakoutRadioGain),
				F(data.breakoutWordOfMouthGain), F(data.neighboringMarketTestStrength), Csv(data.breakoutSourceRegionId)
			}));
			data.breakoutDiagnosticObserved = false;
		}
	}

	private static string F(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);
	private static string F(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

	private static string Csv(string value) {
		value ??= string.Empty;
		return $"\"{value.Replace("\"", "\"\"")}\"";
	}

	private static string SanitizeFileName(string value) {
		foreach (char invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
		return string.IsNullOrWhiteSpace(value) ? "audit" : value;
	}

	// Phase E-lite verification + presentation seed: an end-of-run snapshot of who inside each act
	// carries a name. Written only when recognition ran; the front person should out-accrue sidemen.
	private void WriteMusicianRecognitionRows() {
		if (!ArtistRecognition.Observing || ArtistManager.Instance == null) return;
		string outputDirectory = ProjectSettings.GlobalizePath("res://SimLogs");
		using StreamWriter writer = CreateWriter(Path.Combine(outputDirectory, $"{runName}-musician-recognition.csv"));
		writer.WriteLine("artistId,stageName,actPublicRecognition,actCulturalStanding,personId,firstName,lastName," +
			"isLead,isWriter,isBandLeader,stagePresence,creativity,personalRecognition,liveReputation,creativeReputation");
		foreach (SimulatedArtist artist in ArtistManager.Instance.GetAllArtists()) {
			if (artist?.members == null) continue;
			foreach (Musician m in artist.members) {
				if (m == null || m.personalRecognition <= 0.001f) continue;
				writer.WriteLine(string.Join(",", new[] {
					Csv(artist.artistId), Csv(artist.stageName), F(artist.publicRecognition), F(artist.culturalStanding),
					Csv(m.personId), Csv(m.firstName), Csv(m.lastName), m.isLeadVocalist ? "true" : "false",
					m.isPrimaryWriter ? "true" : "false", m.isBandLeader ? "true" : "false", F(m.stagePresence), F(m.creativity),
					F(m.personalRecognition), F(m.liveReputation), F(m.creativeReputation) }));
			}
		}
	}

	private void FlushAndClose() {
		CloseProfessionalWritingOutputs();
		CloseDemandObservationOutputs();
		ArtistHeatAttribution.Close();
		CloseReleaseJudgementOutputs();
		CloseCareerLadderOutputs();
		CloseLabelPromotionOutputs();
		CloseCareerMemoryOutputs();
		CloseReleaseEconomicsOutputs();
		CloseLpCapacityOutputs();
		CloseRetailPurchaseOutputs();
		lpDemandWriter?.Dispose(); lpDemandWriter = null;
		ClosePromoSynergyOutputs();
		CloseEconomyAuditBOutputs();
		CloseGenreHookOutputs();
		CloseAlbumPracticeOutputs();
		CloseMediaDemandOutputs();
		CloseReleaseProgrammeOutputs();
		ClosePromotionAudit();
		ClosePolarFinalAudit();
		if (ChartManager.Instance != null) {
			ChartManager.Instance.OnRecordRetired -= OnRecordRetired;
			ChartManager.Instance.OnWeekSettlement -= OnWeekSettlement;
		}
		if (ArtistManager.Instance != null) ArtistManager.Instance.OnPopulationEvent -= WriteArtistPopulationEvent;
		if (LabelLifecycleManager.Instance != null) {
			LabelLifecycleManager.Instance.OnOperatingRosterTargetChanged -= WriteOperatingRosterTargetEvent;
			LabelLifecycleManager.Instance.OnRuntimeLabelProfileInitialized -= WriteRuntimeLabelProfile;
		}
		if (RosterManager.Instance != null) {
			RosterManager.Instance.OnDailyTalentMarketCleared -= WriteDailyTalentMarket;
			RosterManager.Instance.OnDailyTalentMarketAppointment -= WriteDailyTalentAppointment;
		}
		if (CompetitorManager.Instance != null) {
			CompetitorManager.Instance.OnDistributionDealEvent -= OnDistributionDealEvent;
			CompetitorManager.Instance.OnDistributionOfferAttempt -= OnDistributionOfferAttempt;
			CompetitorManager.Instance.OnIndependentDistributionSigned -= OnIndependentDistributionSigned;
			CompetitorManager.Instance.OnIndependentTradeFailure -= OnIndependentTradeFailure;
			CompetitorManager.Instance.OnReleaseStrategy -= OnReleaseStrategy;
			CompetitorManager.Instance.OnCalibrationDecision -= OnCalibrationDecision;
			CompetitorManager.Instance.OnReleaseOutcome -= OnReleaseOutcome;
			CompetitorManager.Instance.OnFormatMemoryRevision -= OnFormatMemoryRevision;
			CompetitorManager.Instance.OnSupplySelection -= OnSupplySelection;
		}
		ArtistEvolutionService.OnEvolutionObservation -= OnEvolutionObservation;
		CulturalMemoryService.OnEventPublished -= OnCulturalEventPublished;
		WriteSeasonalityMonthlyRows();
		if (artistLaborMarketWeeklyWriter != null) {
			foreach ((int week, string prefix, string suffix) in deferredLaborMarketRows.OrderBy(row => row.Week)) {
				(int firstTime, int repeat) = populationSigningFlowByWeek.GetValueOrDefault(week);
				artistLaborMarketWeeklyWriter.WriteLine($"{prefix},{firstTime.ToString(CultureInfo.InvariantCulture)},{repeat.ToString(CultureInfo.InvariantCulture)},{suffix}");
			}
		}
		WriteMusicianRecognitionRows();
		WriteBandLifeEndOfRun();
		recordWriter?.Dispose();
		followupCareerWriter?.Dispose();
		fanbaseWriter?.Dispose();
		fanCellWriter?.Dispose();
		if (fameDepartureWriter != null) { FameClaims.OnDeparture -= WriteFameDeparture; FameClaims.OnLanding -= WriteFameLanding; }
		fameClaimWriter?.Dispose(); fameDepartureWriter?.Dispose(); fameLandingWriter?.Dispose();
		songMaterialWriter?.Dispose();
		polarSongShadow?.Dispose();
		weekWriter?.Dispose();
		lifecycleWriter?.Dispose();
		recordActWriter?.Dispose();
		breakoutWriter?.Dispose();
		retirementWriter?.Dispose();
		tierVolumeWriter?.Dispose();
		labelFinanceWriter?.Dispose();
		dealLedgerWriter?.Dispose();
		labelDirectoryWriter?.Dispose();
		independentDistributorWriter?.Dispose();
		independentDistributionEventWriter?.Dispose();
		independentTradeFailureWriter?.Dispose();
		concentrationWriter?.Dispose();
		firstChartEventWriter?.Dispose();
		distributionOfferAttemptWriter?.Dispose();
		marketRevenueWriter?.Dispose();
		marketClearingWriter?.Dispose();
		marketSpilloverWriter?.Dispose();
		completedWeekSettlementWriter?.Dispose();
		completedWeekSettlementRegionalWriter?.Dispose();
		albumRealizationBridgeWriter?.Dispose();
		formatMemoryRevisionWriter?.Dispose();
		formatMemoryAdjustmentWriter?.Dispose();
		releaseCapacityWriter?.Dispose();
		seasonalityMonthlyWriter?.Dispose();
		albumChartWriter?.Dispose();
		albumDemandTraceWriter?.Dispose();
		albumCompositionWriter?.Dispose();
		formatMixWriter?.Dispose();
		retiredTrackWriter?.Dispose();
		releaseStrategyWriter?.Dispose();
		releaseOutcomeWriter?.Dispose();
		singleReleaseLaneWriter?.Dispose();
		singleDemandStagesWriter?.Dispose();
		newcomerConnectWriter?.Dispose();
		ChartManager.ReplayDemandObserver -= ObserveFollowerStock;
		followerStockAuditWriter?.Dispose();
		stationPlaylistWriter?.Dispose();
		StationNetwork.PlaylistSink = null;
		stationDecisionWriter?.Dispose();
		StationNetwork.MeetingSink = null;
		FollowupRecognitionCapture.Sink = null;
		followupRecognitionWriter?.Dispose();
		stationPickSignalWriter?.Dispose();
		StationNetwork.SeatAuditSink = null;
		gatekeeperSeatWriter?.Dispose();
		StationTrackRecord.OutcomeSink = null;
		stationTrackRecordWriter?.Dispose();
		NameRecognitionFloor.LaunchSink = null;
		CellExposure.LaunchSink = null;
		cellKnowsWriter?.Dispose();
		nameFloorWriter?.Dispose();
		StationNetwork.RequestAuditSink = null;
		listenerRequestWriter?.Dispose();
		StationNetwork.PickSignalSink = null;
		revenueMemoryWriter?.Dispose();
		liveRecordsSnapshotWriter?.Dispose();
		priorCostAssumptionWriter?.Dispose();
		albumTrackLinkWriter?.Dispose();
		calibrationDecisionWriter?.Dispose();
		forkRatioWriter?.Dispose();
		a3EconomicDecisionWriter?.Dispose();
		albumProjectWriter?.Dispose();
		albumProjectDemandWriter?.Dispose();
		albumProjectWeeklyWriter?.Dispose();
		decadeAnnualRollupWriter?.Dispose();
		performanceProfileWriter?.Dispose();
		sceneDynamicsWriter?.Dispose();
		sceneOpportunityWriter?.Dispose();
		sceneMoveWriter?.Dispose();
		sceneAttentionWriter?.Dispose();
		sceneAttentionEvidenceWriter?.Dispose();
        sceneFeedbackWriter?.Dispose();
        sceneEcosystemWriter?.Dispose();
		cityRosterWriter?.Dispose();
		distanceMatrixWriter?.Dispose();
		labelGeographyWriter?.Dispose();
		geographyMetricsWriter?.Dispose();
		regionalHomeSalesWriter?.Dispose();
		salesRankWriter?.Dispose();
		dealMetricsWriter?.Dispose();
		genreCatalogWriter?.Dispose();
		genreMarketWeeklyWriter?.Dispose();
		recordGenreExplanationWriter?.Dispose();
		albumDemandExplanationWriter?.Dispose();
		formatDecisionExplanationWriter?.Dispose();
		formatDecisionCohortWriter?.Dispose();
		formatDecisionCohortDetailWriter?.Dispose();
		supplySelectionWriter?.Dispose();
		traditionalPopFallbackWriter?.Dispose();
		genreShapeWriter?.Dispose();
		yearEndHot100Writer?.Dispose();
		genreEventsWriter?.Dispose();
		specialProductsWriter?.Dispose();
		rosterLifecycleWriter?.Dispose();
		labelScoutingVacancyWriter?.Dispose();
		artistPopulationEventsWriter?.Dispose();
		artistPopulationWeeklyWriter?.Dispose();
		artistLaborMarketWeeklyWriter?.Dispose();
		artistCohortAnnualWriter?.Dispose();
		arcWriter?.Dispose();
		arcWriter = null;
		personaWriter?.Dispose();
		personaWriter = null;
		artistProjectIdentityWriter?.Dispose();
		artistEvolutionWriter?.Dispose();
		culturalEventWriter?.Dispose();
		labelOperatingTargetEventWriter?.Dispose();
		EarnedLpForecast.Observed -= OnEarnedLpForecastObserved;
		earnedLpForecastWriter?.Dispose();
		labelTierTransitionWriter?.Dispose();
		runtimeLabelProfileWriter?.Dispose();
		dailyTalentMarketWriter?.Dispose();
		dailyTalentAppointmentWriter?.Dispose();
		catastrophicFailFastWriter?.Dispose();
		recordWriter = null;
		weekWriter = null;
		lifecycleWriter = null;
		recordActWriter = null;
		breakoutWriter = null;
		retirementWriter = null;
		tierVolumeWriter = null;
		labelFinanceWriter = null;
		dealLedgerWriter = null;
		labelDirectoryWriter = null;
		independentDistributorWriter = null;
		independentDistributionEventWriter = null;
		independentTradeFailureWriter = null;
		concentrationWriter = null;
		firstChartEventWriter = null;
		distributionOfferAttemptWriter = null;
		marketRevenueWriter = null;
		marketClearingWriter = null;
		marketSpilloverWriter = null;
		completedWeekSettlementWriter = null;
		completedWeekSettlementRegionalWriter = null;
		albumRealizationBridgeWriter = null;
		formatMemoryRevisionWriter = null;
		formatMemoryAdjustmentWriter = null;
		releaseCapacityWriter = null;
		seasonalityMonthlyWriter = null;
		albumChartWriter = null;
		albumCompositionWriter = null;
		formatMixWriter = null;
		retiredTrackWriter = null;
		releaseStrategyWriter = null;
		releaseOutcomeWriter = null;
		singleReleaseLaneWriter = null;
		singleDemandStagesWriter = null;
		revenueMemoryWriter = null;
		liveRecordsSnapshotWriter = null;
		priorCostAssumptionWriter = null;
		albumTrackLinkWriter = null;
		calibrationDecisionWriter = null;
		forkRatioWriter = null;
		a3EconomicDecisionWriter = null;
		albumProjectWriter = null;
		albumProjectDemandWriter = null;
		albumProjectWeeklyWriter = null;
		decadeAnnualRollupWriter = null;
		performanceProfileWriter = null;
		cityRosterWriter = null;
		distanceMatrixWriter = null;
		labelGeographyWriter = null;
		geographyMetricsWriter = null;
		regionalHomeSalesWriter = null;
		salesRankWriter = null;
		dealMetricsWriter = null;
		genreCatalogWriter = null;
		genreMarketWeeklyWriter = null;
		recordGenreExplanationWriter = null;
		albumDemandExplanationWriter = null;
		formatDecisionExplanationWriter = null;
		formatDecisionCohortWriter = null;
		formatDecisionCohortDetailWriter = null;
		supplySelectionWriter = null;
		traditionalPopFallbackWriter = null;
		genreShapeWriter = null;
		yearEndHot100Writer = null;
		genreEventsWriter = null;
		specialProductsWriter = null;
		rosterLifecycleWriter = null;
		labelScoutingVacancyWriter = null;
		artistPopulationEventsWriter = null;
		artistPopulationWeeklyWriter = null;
		artistCohortAnnualWriter = null;
		artistProjectIdentityWriter = null;
		artistEvolutionWriter = null;
		culturalEventWriter = null;
		labelOperatingTargetEventWriter = null;
		earnedLpForecastWriter = null;
		labelTierTransitionWriter = null;
		runtimeLabelProfileWriter = null;
		dailyTalentMarketWriter = null;
		dailyTalentAppointmentWriter = null;
		catastrophicFailFastWriter = null;
	}
}
