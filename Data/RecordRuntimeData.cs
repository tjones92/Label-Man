// Scripts/Data/RecordRuntimeData.cs

using System.Collections.Generic;

[System.Serializable]
public class RecordRuntimeData {
	public Record baseRecord;
	public AlbumRuntimeData albumRuntime;
	// The operating owner may change after an acquisition, but the label/imprint
	// printed on a released record does not change retroactively. Keep that
	// release identity so chart-breadth audits do not erase an acquired label's
	// first chart appearance when AbsorbLabel transfers the active catalogue.
	public string releaseLabelId;
	
	// === CHART POSITION TRACKING ===
	public int currentPosition;
	public int lastWeekPosition;
	public int peakPosition;
	// Restored from the raw peak. The act's master ledger also covers separate reissues.
	internal int anchorTierCredited;
	public int weeksOnChart;
	public int weeksSinceRelease;
	public int lastChartedAge = -1;
	public int lastSalesAboveRetirementFloorAge = -1;
	public int weeksInTopTen;
	// Recognition tracks completed Top 10 weeks independently of the momentum counter.
	public int? recognitionTopTenWeeks;
	public HashSet<string> recognitionBreakoutRegions;
	public float? chartRecognitionRawCredited;
	public int chartRecognitionLastSettledWeek = -1;
	public float? chartRecognitionRetainedCredit;
	// Regional sync §9u (--regional-fit-exposure-relive): the chart position demand read at each age (index = weeks since
	// release), so a region exposed late can relive the record's rise. Null when off.
	public List<int> fitRelivePositions;
	// §9u awareness relive (--regional-fit-exposure-relive-awareness): national awareness at each age. Null when off.
	public List<float> fitReliveAwareness;
	// --album-scale-career-milestones: the album run's best singles-equivalent position (0 = unset). Written only on.
	public int albumCareerPeak;
	// --act-lp-audience-net-credit: this week's net album position, the run's best net singles equivalent and the net
	// chart blend. Written only on; runtime only (a fresh-world switch).
	public int albumActNetPosition;
	public int albumActNetCareerPeak;
	public float albumActNetBlend;
	// --lp-hit-life-top / -share / -tail: decay weeks removed from the LP's clock, and the count of weeks that did so.
	// Written only on; saved, so a reload does not drop an old hit.
	public float albumHitLifePausedWeeks;
	public int albumHitLifeHeldWeeks;
	// --album-chart-blend: the LP's trailing-blend chart points. Written only on; runtime only (not saved).
	public float albumChartBlend;
	public bool albumChartBlendSeen;
	// --album-chart-blend-floors-raw: last week's unblended album sales rank (0 = off the chart). Runtime only.
	public int albumRawRank;
	public bool artistChartEntryCredited;
	public bool artistTop40Credited;
	public bool artistTop10Credited;
	public bool artistNumberOneCredited;
	public bool artistChartRunCompleted;
	// Separate from artistChartRunCompleted on purpose. A record that CHARTED has the flag
	// above set by ArtistManager.OnRecordLeftChart before RosterManager ever sees it, and is
	// then handed to RosterManager a second time when the record retires -- so the flag above
	// answers "has the commercial outcome been credited", which is a different question from
	// "has the critical and cultural read been taken". Sharing one flag between the two meant
	// the narrative reads only ever ran on records that never charted.
	public bool culturalRunCompleted;
	// A record becomes a landmark ONCE, at the moment it is recognised -- which is while it is
	// climbing, not when it finally falls off the chart a year and a half later.
	public bool landmarkPublished;
	// Captures the artist's owning contract when this record was released. A
	// later contract must not inherit probation evidence from this chart run.
	public int artistContractSequenceAtRelease = -1;
	
	// === MOMENTUM INDICATORS ===
	public bool isBullet;
	public bool isAnchor;
	// Set by the weekly chart pass: the single biggest climber / faller this week. Not saved; recomputed each week.
	public bool isFastestRiser;
	public bool isSteepestFaller;
	public float overallMomentum;
	
	// === SALES TRACKING ===
	public int unitsThisWeek;
	// Rack-jobber LP units this week (RackJobberChannel): booked as sales, never chart points. Week-local.
	public int rackUnitsThisWeek;
	public int unitsPreviousWeek;
	public int totalUnitsSold;
	// Running maximum, not the eventual peak: it equals unitsThisWeek all the way up the climb and
	// only starts to exceed it once the record turns over, so unitsThisWeek/peakWeeklyUnits is a
	// clean "how far past its peak is this record" signal that stays neutral during the rise.
	//
	// Consumed by the station drop (ChartSimulator.GetStationDropChance): a programme director read
	// the local sales reports and cut a record once it was visibly slipping, so the record's own peak
	// is the reference the decision was actually made against.
	public int peakWeeklyUnits;
	// Weeks since peakWeeklyUnits was last raised: zero while the record is still setting new highs,
	// counting up once it turns over. This is the record's own clock, which is why the radio fatigue
	// term is keyed to it rather than to weeksSinceRelease -- a fixed week-8 clock started fatiguing
	// a hit before it peaked (the sales peak is now week 9) and let a marginal record that peaked at
	// week 4 keep full rotation for five weeks after it was finished.
	public int weeksSincePeakUnits;
	// --organic-sales-clock: the units the act's followers did not buy, this week and last, and their best week.
	// With the switch on, momentum, the weeksSincePeakUnits clock and the sales-support ratio read these.
	public int organicUnitsThisWeek, organicUnitsPreviousWeek, peakOrganicUnits;
	// Share of the national radio panel -- regions weighted by radio reach x population, the same
	// weighting CalculateChartPoints pays airplay on -- whose stations still carry the record.
	// Starts at 1 and only ever falls, because a station drop is latched. Derived state, recomputed
	// each week by the regional radio pass; kept here so telemetry can read the drop without
	// re-walking seven regions, and NOT read back by any mechanic.
	public float radioPanelShare = 1f;
	public float lifetimeLabelNet;
	public float sunkProductionCost;
	// Only attributed for new A4 releases. Cash is charged by the existing launch path;
	// this field makes the SAME charge visible to outcome memory without charging again.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? sunkMarketingCost;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? capitalRiskExpectedContribution;
	[System.Text.Json.Serialization.JsonIgnore]
	public float SunkReleaseCost => sunkProductionCost + (sunkMarketingCost ?? 0f);
	// LabelPressingEconomics pressing book: copies pressed and copies booked sold. Pressed minus sold at
	// retirement is the non-sold quantity the label paid for. In the physical arm this includes
	// promo withdrawals and destroyed copies; use physicalInventory for remaining saleable stock.
	public bool pressingBookOpened;
	public int unitsPressed;
	public int pressingBookSold;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public PhysicalInventoryState physicalInventory;
	public bool revenueMemoryEligible;
	// Immutable-at-launch context for normalized, opportunity-relative memory.
	public float releaseTimeExpectedNet;
	// --earned-lp-forecast: the gate's raw LP unit forecast at release, and whether the label has learned from it.
	public float releaseTimeExpectedLpUnits;
	public bool lpForecastObserved;
	public float releaseTimeOpportunityScale;
	public int releaseMemoryWeek;
	public ProjectRecordRole projectRole;
	public string albumProjectId;
	// Frozen, ex-ante Single cohort opportunity captured at release. These are
	// never recomputed from later chart, revenue, or retirement outcomes.
	public float enabledOpportunityMass;
	public float acceptedOpportunityMass;
	public float cohortOpportunityNormalizer = 1f;
	public bool cohortOpportunityColdStartFallback;
	public string cohortOpportunityNormalizerSource = "Legacy";
	public string linkedPromoSingleId;
	public float cannibalizationSuppression;
	public double rawAlbumDemandBeforeCannibalization;
	public double suppressedAlbumDemand;
	public bool linkedPromoRuntimeActive;
	public float linkedPromoSingleHeat;
	public float albumSubstitutionPropensity;
	public double albumDemandWithActiveLinkedPromo;
	public double albumDemandWithInactiveLinkedPromo;
	public double albumDemandWeightedSingleHeat;
	public double albumDemandWeightedSubstitutionPropensity;
	public double albumDemandWeightedSuppression;
	// --lp-demand-scale-known: how known this LP's act is this week (AlbumSimulator.UpdateAlbum). Not saved; NaN until the
	// first weekly update, read through AlbumSimulator.LpScaleKnown.
	[System.Text.Json.Serialization.JsonIgnore]
	public float lpScaleKnown = float.NaN;
	// --lp-label-standing: the act's standing (LpLaunchStanding) read at this LP's launch, which then scales the label's push
	// and Major tier premium for the LP's life. Saved so a resumed world keeps the launch value; null on every record
	// launched without the switch (and on every single).
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? lpLabelStanding;
	// --lp-reception-sigma: this LP's reception multiplier, a pure function of record id and world seed (LpReception.Factor).
	// Not saved; NaN until first read.
	[System.Text.Json.Serialization.JsonIgnore]
	public float lpReception = float.NaN;
	// Runtime-only caches for SingleCommercialFit's immutable keyed normal draws.
	[System.Text.Json.Serialization.JsonIgnore]
	internal ulong cachedFitSeed, cachedFitRegionalSeed;
	[System.Text.Json.Serialization.JsonIgnore]
	internal string cachedFitRecordId, cachedFitArtistId, cachedFitSongId, cachedFitRegionalRecordId;
	[System.Text.Json.Serialization.JsonIgnore]
	internal bool cachedFitRecentCover, cachedFitRecentCoverNovelty, cachedFitNamedDraw;
	[System.Text.Json.Serialization.JsonIgnore]
	internal float cachedFitActShare = float.NaN;
	[System.Text.Json.Serialization.JsonIgnore]
	internal double cachedFitSongShare = double.NaN, cachedFitPerformanceShare = double.NaN, cachedFitNamedActShare = double.NaN;
	[System.Text.Json.Serialization.JsonIgnore]
	internal double cachedNationalZ = double.NaN, cachedSongZ = double.NaN, cachedPerformanceZ = double.NaN;
	[System.Text.Json.Serialization.JsonIgnore]
	internal Dictionary<string, double> cachedRegionalZ;
	// B5 (--record-campaign-spend): this single's own campaign multiplier on label push, and its
	// follow-up tranches (-1 once cut). Null on every record launched without the switch.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? campaignPushFactor;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? campaignTranches;
	// A5 counterfactual for a linked LP: awareness without the promo's launch bonus, and
	// the raw demand that path would have drawn with no cannibalization. Null otherwise.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? promoShadowAwareness;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public double? promoShadowDemand;

	// === SIMULATION FORCES ===
	public float awareness;           // 0-1: Do people know this song exists?
	public float momentum;            // -1 to +1: Is it trending up or down?
	public float saturation;          // 0-1: What % of potential buyers already own it?
	public float radioHeat;           // 0-1: How much are stations playing it?
	// Week-local: radioHeat's record-wide target before chart bonus and fatigue, reused by each region's own heat.
	public float radioHeatBaseTargetThisWeek;
	// This week's survey draw. Billboard did not count units before 1973 -- it polled about 110
	// outlets by hand, so the published chart was a small, coarsely graded SAMPLE of popularity and
	// not a census of it. Drawn once per record per week in ChartManager and stored here rather than
	// computed inside CalculateChartPoints, because that method is called from five sites including
	// the audit telemetry and a redraw would let the telemetry disagree with the ranking it reports.
	public float surveySampleThisWeek = 1f;
	// --chart-regional-rank: this week's store-report score in national units (RegionalChartRank), cached for the same
	// reason as the survey draw. Zero, and absent from saves, when the switch is off.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float regionalRankUnitsThisWeek;
	public float wordOfMouth;         // 0-1: Are people talking about it?
	
	// === ARTIST FACTORS ===
	public float artistHeat;          // 0-1: Is this artist currently hot?
	public int artistPreviousHits;    // How many top 40 hits has this artist had?
	
	// === LABEL PUSH ===
	public float currentLabelPush;    // 0-1: How hard is the label pushing THIS WEEK
	public float totalLabelInvestment;// Running total of label push
	// Known-act airplay probe (Systems/KnownActAirplay.cs), written only while --known-act-airplay is named:
	// whether the act was hot at launch (-1 undecided), and this week's radio push in place of currentLabelPush (-1 none).
	public sbyte knownActHotAtLaunch = -1;
	public float knownActRadioPush = -1f;
	// Optional launch-time state for --hit-act-fit-floor. Null on old saves/off; 0 is a captured cold launch.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? hitActFitFloorAtLaunch;
	/// <summary>SingleCommercialFit act-record kink: recency of the act's last Top 40 at launch; null when off.</summary>
	public float? actChartRecordAtLaunch;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public FanReleaseAudience fanAudience;

	// === AUDIT TELEMETRY (write-only from launch paths) ===
	public float initialLaunchAwareness;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool recentCoverAtLaunch;
	public int initialLaunchStock;
	public CareerState launchCareerState;
	public float perceivedQualityMultiplier = 1f;
	// Recognition launch audit (SimTools/CelebrityRecognitionDirective.md §3.1). launchCareerState
	// above stays as the CONTROL column the A/B reads recognition against. Written by
	// ArtistRecognitionService.RecordLaunchAudit; in Phase A these are logged, not consumed.
	public float launchArtistRecognition;
	public float launchCulturalStanding;
	public float launchEffectiveRecognition;
	public float launchRecognitionAwarenessLift;
	public float launchRecognitionStockMultiplier = 1f;
	public float launchRecognitionRadioLift;

	// Aggregate breakout/distributor-facing seam. A future deal system can read
	// these outputs without participating in demand creation.
	public int regionalBreakoutCount;
	public int neighboringMarketTestCount;
	public float crossoverCandidateStrength;
	public float peakRegionalBreakoutStrength;
	public float sustainedSalesVelocity;
	public int unmetRegionalDemand;
	public int coveredRegionCount;
	
	// === DERIVED METRICS ===
	public float peakMomentum;        // Highest momentum achieved
	public int weeksPositive;         // Consecutive weeks of positive momentum
	public int weeksNegative;         // Consecutive weeks of negative momentum
	
	// === REGIONAL DATA ===
	public Dictionary<string, RegionalRecordData> regionalData = new Dictionary<string, RegionalRecordData>();
	
	// === AWARDS ===
	public bool isGrammyNominated;
	public bool isGrammyWinner;
	public int weeksOfGrammyBump;
	
	// === CONSTRUCTOR ===
	/// <summary>Parameterless ctor for the full-world save's deserializer (System.Text.Json). Field
	/// initializers still run (regionalData is created); every field is then set from the snapshot.</summary>
	public RecordRuntimeData() { }

	public RecordRuntimeData(Record record) {
		baseRecord = record;
		releaseLabelId = record?.labelId;
		projectRole = record?.projectRole == ProjectRecordRole.None ? ProjectRecordRole.ExternalOrLegacy : record.projectRole;
		albumProjectId = record?.albumProjectId;
		if (record.format == ReleaseFormat.Album && record.album != null) {
			albumRuntime = new AlbumRuntimeData(record.album, record.releaseDate.year);
		}
		
		// Chart tracking
		currentPosition = 0;
		lastWeekPosition = 0;
		peakPosition = 0;
		weeksOnChart = 0;
		weeksSinceRelease = 0;
		peakPosition = 0;  // 0 = never charted
		
		// Momentum
		isBullet = false;
		isAnchor = false;
		overallMomentum = 0f;
		
		// Sales
		unitsThisWeek = 0;
		unitsPreviousWeek = 0;
		totalUnitsSold = 0;
		peakWeeklyUnits = 0;
		weeksSincePeakUnits = 0;
		organicUnitsThisWeek = organicUnitsPreviousWeek = peakOrganicUnits = 0;
		radioPanelShare = 1f;
		lifetimeLabelNet = 0f;
		sunkProductionCost = 0f;
		pressingBookOpened = false;
		unitsPressed = 0;
		pressingBookSold = 0;
		revenueMemoryEligible = false;
		releaseTimeExpectedLpUnits = 0f;
		lpForecastObserved = false;
		
		// Simulation forces - all start at zero
		awareness = 0f;
		momentum = 0f;
		saturation = 0f;
		radioHeat = 0f;
		wordOfMouth = 0f;
		
		// Artist factors
		artistHeat = 0f;
		artistPreviousHits = 0;
		
		// Label push
		currentLabelPush = 0f;
		totalLabelInvestment = 0f;
		
		// Derived metrics
		peakMomentum = 0f;
		weeksPositive = 0;
		weeksNegative = 0;
		
		// Awards
		isGrammyNominated = false;
		isGrammyWinner = false;
		weeksOfGrammyBump = 0;
	}
	
	// === HELPER METHODS ===
	
	public float GetAwardMultiplier() {
		if (isGrammyWinner && weeksOfGrammyBump > 0) return 1.4f;
		if (isGrammyNominated) return 1.15f;
		return 1f;
	}
	
	public float GetQuality() {
		if (baseRecord.format == ReleaseFormat.Album && baseRecord.album != null) return baseRecord.album.pooledAppeal;
		return (baseRecord.hookStrength * 0.5f) + 
			   (baseRecord.productionQuality * 0.3f) + 
			   (baseRecord.danceability * 0.2f);
	}
}
