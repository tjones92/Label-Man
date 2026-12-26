using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class LabelLifecycleManager : Node {
	public sealed class OperatingRosterTargetEvent {
		public AILabel Label;
		public LabelOperatingTargetReason Reason;
		public int PriorTarget;
		public int NewTarget;
		public int Week;
		public GameDate Date;
		public string EligibilityResult;
		public string BlockingReason;
		public int RecentChartingCount;
		public int RecentReleaseCount;
		public int WeeksSincePreviousOrganicIncrease;
	}
	private const float IndependentPromotionCapability = 0.30f;
	private const float BoutiquePromotionCapability = 0.32f;
	private const float MidTierPromotionCapability = 0.55f;
	private const float MajorPromotionCapability = 0.78f;
	private const float DemotionHysteresis = 0.08f;
	private const int BoutiqueAuteurRosterThreshold = 8;
	// A Boutique pivot to Independent is a deliberate commercial breakout, not a roster-cap
	// trigger. Set above the Small->Independent bar (1) so only a genuine hitmaker crosses it.
	private const int BoutiquePivotMinimumRecentChartingRecords = 3;
	private const int MidTierPromotionMinimumOperatingMonths = 18;
	private const int MidTierPromotionMinimumSustainedQuarters = 4;
	private const int MidTierPromotionMinimumRoster = 6;
	private const int MidTierPromotionMinimumRecentChartingRecords = 4;
	private const int IndependentPromotionMinimumRecentChartingRecords = 1;
	// THE CHART BAR MUST BE RE-DERIVED WHENEVER THE CHART'S RECORD POPULATION MOVES. At 8 this was
	// not a hard gate, it was a closed one. Reconstructing GetRecentChartingRecordCount across
	// d7-survey-decade-522-1001 -- distinct records released inside 52 weeks that charted at least
	// once -- the best Independent label in the whole of 1963 and again in 1969 reached SEVEN, so no
	// label anywhere could promote in those years:
	//
	//   year  Independents charting  median  p90  max  clear 5  clear 7  clear 8
	//   1963                    108       1    4    7       10        2        0
	//   1966                    174       1    4   11        8        1        1
	//   1969                    200       2    4    7        7        1        0
	//
	// MidTier's flat 10-12 firms across the decade was therefore the launch population decaying with
	// no replenishment, not labels failing to hold the tier: incumbents ran a median of 7-9 recent
	// charting records against a demotion bar of 4, with 0-2 below it in any sampled year.
	//
	// The 8 was correct for the chart it was written against. Independent distribution had made
	// ownedReach a free pass and MidTier flooded 28 -> 103 firms, and this bar is what stopped it.
	// The release ramp, the Hesbacher rank curve and the survey layer then changed how many records a
	// single label can put on a hundred-slot chart in a year, and the bar was never re-derived.
	//
	// At 5 the route admits 7-10 candidates a year BEFORE the reach, roster, runway, operating-months
	// and sustained-capability gates cut it further. Those gates are deliberately untouched: they were
	// the original flood mechanism, so leaving them in place is what proves the charting bar alone is
	// what had closed the route.
	//
	// Section 28: a heavily distributor-dependent hitmaker (Stax, A&M) reached MidTier footprint on
	// a major's P&D deal without ever building its own national network. The dependent-footprint
	// promotion route proves that footprint by roster depth instead of by owned network.
	private const int MidTierPromotionDependentChartingRecords = 5;
	private const int MidTierPromotionDependentRoster = 8;
	// Coverage is not scale: a label that has assembled a national network still has to be
	// putting records on the chart to be a large independent rather than a well-distributed
	// small one. Same chart bar as the dependent route, which proves footprint by roster instead.
	// A large independent that stops charting falls back. Kept below the promotion bar so the tier
	// does not oscillate across the line -- probe 95g asserts that hysteresis band exists.
	//
	// 3 -> 4, because MIDTIER IS A STOCK PROBLEM AND THE PROMOTION BAR IS NOT THE MECHANISM. The tier
	// runs 18 -> 51 firms across the decade in both d7-buildonly-decade-522-1001 and
	// d7-drop-decade-522-1001, breaching the 25-40 band from 1967 in both. Reconstructing
	// GetRecentChartingRecordCount over each run, the number of Independent labels clearing the
	// promotion bar of 5 is FLAT across the decade and near-identical between them -- 8/7/13/6/11/11
	// against 10/7/10/14/13/12 at 1960/62/64/66/68/69 -- against standing counts of 40 and 51. So the
	// inflow did not move and is not what makes the line rise; the stock ratchets because the exit
	// barely fires, exactly as the note below this one describes.
	//
	// Incumbent MidTier labels' recent charting counts fall from a median of 6 in 1960 to 4 in 1969,
	// so at a bar of 3 the median label sits one clear of the exit and almost nothing demotes. A bar
	// of 4 puts the exit where the late-decade median actually is, which is what a performance test
	// has to do to bind at all. The hysteresis band survives at 5-vs-4 and probe 95g still holds.
	private const int MidTierDemotionChartingRecords = 4;
	internal static int MidTierDemotionChartingBar => MidTierDemotionChartingRecords;
	internal static int MidTierOrganicPromotionChartingBar => MidTierPromotionOrganicChartingRecords;
	internal static int MidTierDependentPromotionChartingBar => MidTierPromotionDependentChartingRecords;
	internal static int MidTierBaseChartingFloor => MidTierPromotionMinimumRecentChartingRecords;
	private const int MidTierDemotionSustainedQuarters = 2;
	// The charting exit is a 52-week lookback, so it is only meaningful once the label has been
	// observable for 52 weeks. See the cold-start note in CheckForTierChange.
	private const int MidTierDemotionMinimumOperatingMonths = 12;
	internal static int MidTierDemotionMinimumMonths => MidTierDemotionMinimumOperatingMonths;
	private const float MidTierPromotionOrganicReach = 0.60f;
	// See the note on MidTierPromotionDependentChartingRecords: both routes carried 8, which made
	// MidTierPromotionMinimumRecentChartingRecords = 4 dead code behind them and put the gate above
	// the population maximum of 7.
	private const int MidTierPromotionOrganicChartingRecords = 5;
	// Section 28: months of overhead runway a label needs before it can fund studio upgrades and
	// keep pace with the post-1963 production-quality climb; below it, production stagnates.
	private const float StudioUpgradeRunwayMonths = 6f;
	private const float MidTierPromotionMinimumRunwayMonths = 6f;
	private const int LaunchCompetitionMinimumOperatingMonths = 6;
	private const int RuntimeCompetitionMinimumOperatingMonths = 18;
	private const int RuntimeEmergenceRunwayMonths = 18;
	private const int RuntimeEmergenceReleaseLaneTarget = 3;
	private const int CompetitiveExitSafeHarborChartingRecords = 2;
	private const float CompetitiveExitOneChartMultiplier = 0.35f;
	private const float CompetitiveExitStableBaseChance = 0.08f;
	private const float CompetitiveExitProfitableMultiplier = 0.65f;
	private const float CompetitiveExitLowRunwayMultiplier = 1.75f;
	private const float CompetitiveExitMaximumChance = 0.50f;
	private const int MajorRosterThreshold = 25;
	// MidTier -> Major was the only rung of the ladder with no chart evidence behind it: capability,
	// a 25-slot roster and twelve months of runway. That made the top of the ladder a balance-sheet
	// test, so any change that raised label profitability graduated MidTier labels into Major on
	// their books alone -- the compilation-curve pass took MidTier 27 -> 22 and Majors 13 -> 16
	// purely through three extra graduations, and the graduating cohort's median charting evidence
	// FELL from 13 to 8 (one promoted on 2). Decade-end Major counts rising is also backwards:
	// the 60s consolidated into fewer, bigger majors, and the independents that got big were bought
	// (Atlantic, Stax) rather than promoted. Organic MidTier -> Major essentially did not happen.
	//
	// The bar has to stay reachable so the route exists, but bind hard enough that it almost never
	// fires. MidTier labels run a median of 8 recent charting records (p90 16, p95 20, max 37) while
	// live Majors carry 23-51 entries a year, so 16 sits at the MidTier p90 -- a label knocking on
	// the door -- and well under what an incumbent Major sustains. Cash is deliberately left as-is:
	// it never bound anything (every graduate held 0.75-3.6M against a ~96k requirement).
	private const int MajorPromotionChartingRecords = 16;
	internal static int MajorPromotionChartingBar => MajorPromotionChartingRecords;
	private const float DependencyLowThreshold = 0.35f;
	public static LabelLifecycleManager Instance { get; private set; }
	
	[ExportGroup("Active Labels")]
	private List<AILabel> activeLabels = new List<AILabel>();
	private List<AILabel> defunctLabels = new List<AILabel>();
	
	[ExportGroup("Settings")]
	[Export] private float monthlyBirthChance = 0.15f;
	[Export] private float monthlyDeathCheckFrequency = 1f;
	[Export] private int targetLabels1960 = 600;
	[Export] private int targetLabels1961To1962 = 620;
	[Export] private int targetLabels1963To1964 = 650;
	[Export] private int targetLabels1965To1966 = 675;
	[Export] private int targetLabels1967To1968 = 645;
	[Export] private int targetLabels1969Plus = 625;
	// The live population sits far enough below the authored target that both of
	// CheckForBirths' deficit terms saturate, so this cap — not the target — is what
	// actually sets founding volume, and through it the equilibrium level. See the
	// comment on CheckForBirths.
	//
	// History: this stayed at 6 because 8 breached the 1966 scheduledAlbumProjects gate
	// (D7LabelPopulationChartCapacityHandoff). That gate is now REPORTED, NOT ENFORCED
	// (ChartAuditRunner.ReportCompletedYearRatio) -- enforcing the album-project product
	// charged a fixed ~1.17 LP-transition mix multiplier that turned the declared 1.30
	// ceiling into an undeclared ~1.11 volume ceiling. The metrics actually policed now
	// (successfulReleases, totalUnits, grossRevenue, labelNet, marketNet, band [0.70,1.30])
	// scored 1.07-1.13 at the worst configuration measured, so the old wall no longer
	// binds. Combined with the healthier post-sec28 album economy (0.4% project
	// cancellation at decade end), the cap is raised to let the real mid-60s micro-label
	// explosion express in birth volume -- adding Independent breadth and diluting the
	// owner-Major chart-share overshoot with non-Major entrants. Still staged below the
	// 600-675 authored target so the population never approaches the volume ceiling.
	[Export] private int maxMonthlyBirths = 9;
	// Most firms in the independent record business are represented by Independent rather
	// than the deliberately shoestring Small tier. Keeping a Small tail while making
	// Independent the common runtime entrant matches the desired below-MidTier composition.
	[Export(PropertyHint.Range, "0,1,0.01")] private float runtimeSmallFoundingShare = 0.25f;
	
	[ExportGroup("References")]
	// FIX: Changed List to Array for Godot Export compatibility
	[Export] private MarketRegion[] regions;
	
	private LabelGenerator generator = new LabelGenerator();
	internal List<string> CaptureGeneratorNames() => generator.CaptureUsedNames();
	internal void RestoreGeneratorNames(List<string> names) => generator.RestoreUsedNames(names);
	
	public int TotalActiveLabels => activeLabels.Count(l => l.IsActive);
	public int MajorLabels => activeLabels.Count(l => l.tier == LabelTier.Major && l.IsActive);
	public int DefunctThisYear { get; private set; }
	public int FoundedThisYear { get; private set; }
	
	private int currentYear = 1960;
	private int currentMonth = 1;
	private bool processingEnabled = true;
	
	public event Action<AILabel, string> OnLabelDefunct;
	public event Action<AILabel> OnLabelFounded;
	public event Action<AILabel, LabelTier, LabelTier> OnLabelPromoted;
	public event Action<AILabel, LabelTier, LabelTier> OnLabelDemoted;
	// Observers see the exact quarterly gate inputs before promotion resets the capability streak.
	public event Action<AILabel, int, bool> OnMidTierPromotionEvaluated;
	public event Action<OperatingRosterTargetEvent> OnOperatingRosterTargetChanged;
	public event Action<RuntimeLabelProfileFactory.Result> OnRuntimeLabelProfileInitialized;
	
	public override void _EnterTree() {
		if (Instance != null && Instance != this) { QueueFree(); return; }
		Instance = this;
	}

	public override void _Ready() {
		if (TimeManager.Instance != null) { TimeManager.Instance.OnMonthChanged += OnMonthChanged; TimeManager.Instance.OnDayStarted += OnDayStarted; }
	}

	public override void _ExitTree() {
		if (TimeManager.Instance != null) { TimeManager.Instance.OnMonthChanged -= OnMonthChanged; TimeManager.Instance.OnDayStarted -= OnDayStarted; }
	}
	
	private int GetTargetLabelCount(int year) {
		if (year <= 1960) return targetLabels1960;
		if (year <= 1962) return targetLabels1961To1962;
		if (year <= 1964) return targetLabels1963To1964;
		if (year <= 1966) return targetLabels1965To1966;
		if (year <= 1968) return targetLabels1967To1968;
		return targetLabels1969Plus;
	}
	
	public void InitializeLabels(List<AILabel> labels, int startYear = 1960) {
		currentYear = startYear;
		currentMonth = 1;
		DefunctThisYear = 0;
		FoundedThisYear = 0;
		
		activeLabels = labels ?? new List<AILabel>();
		defunctLabels.Clear();
		GD.Print($"[LabelManager] Attached lifecycle to {activeLabels.Count} live labels for {startYear}");
	}

	// ========================================================================
	// FULL-WORLD SAVE -- lifecycle bookkeeping. The label objects themselves live in the ChartManager registry
	// (activeLabels is the very same list); here we persist only the defunct-archive membership and the clock.
	// ========================================================================

	/// <summary>Snapshots the lifecycle state: which labels are archived defunct (by id), the lifecycle clock,
	/// and the annual founded/defunct tallies.</summary>
	public void CaptureLifecycle(WorldSaveData w) {
		w.DefunctLabelIds = (defunctLabels ?? new List<AILabel>())
			.Where(l => l != null && !string.IsNullOrEmpty(l.labelId)).Select(l => l.labelId).ToList();
		w.LifecycleYear = currentYear;
		w.LifecycleMonth = currentMonth;
		w.LifecycleProcessingEnabled = processingEnabled;
		w.DefunctThisYear = DefunctThisYear;
		w.FoundedThisYear = FoundedThisYear;
	}

	/// <summary>Rehydrates the lifecycle in place. <paramref name="allLabels"/> is the rebuilt ChartManager
	/// registry; activeLabels is re-pointed at that same list so births/deaths keep mutating the shared object.
	/// Defunct labels (which remain in the registry, flagged by status) are relinked by id.</summary>
	public void RehydrateLifecycle(WorldSaveData w, List<AILabel> allLabels) {
		activeLabels = allLabels ?? new List<AILabel>();
		var byId = activeLabels.Where(l => l != null && !string.IsNullOrEmpty(l.labelId))
			.GroupBy(l => l.labelId).ToDictionary(g => g.Key, g => g.First());
		defunctLabels.Clear();
		foreach (string id in w.DefunctLabelIds ?? new List<string>())
			if (id != null && byId.TryGetValue(id, out AILabel label)) defunctLabels.Add(label);
		currentYear = w.LifecycleYear;
		currentMonth = w.LifecycleMonth;
		processingEnabled = w.LifecycleProcessingEnabled;
		DefunctThisYear = w.DefunctThisYear;
		FoundedThisYear = w.FoundedThisYear;
	}

	private void OnMonthChanged(GameDate date) {
		var profileStart = SimulationPerformanceProfiler.Begin();
		ProcessMonth(date.year, date.month);
		SimulationPerformanceProfiler.EndLabelLifecycleMonth(profileStart);
	}
	/// <summary>--label-own-calendars: labels open and close through the month, not all on the first.</summary>
	private void OnDayStarted(GameDate date) {
		if (!LabelCalendar.Enabled || !processingEnabled) return;
		(currentYear, currentMonth) = (date.year, date.month);
		List<AILabel> bankrupt = null, parentClose = null, dormancy = null;
		foreach (AILabel l in activeLabels) {
			if (!LabelCalendar.ShutsBy(l, date)) continue;
			if (l.status == LabelStatus.Bankrupt) (bankrupt ??= new List<AILabel>()).Add(l);
			if (l.IsActive) {
				if (l.parentClosureDue && StudioParentLabels.IsStudioLabel(l)) (parentClose ??= new List<AILabel>()).Add(l);
				(dormancy ??= new List<AILabel>()).Add(l);
			}
		}
		if (bankrupt != null) foreach (AILabel label in bankrupt) KillLabel(label, "Bankruptcy");
		if (parentClose != null) foreach (AILabel label in parentClose) if (label.IsActive) KillLabel(label, "ParentClosure");
		// A founder decides whether to wind up a quiet label on its closing day; the review itself runs once a month.
		if (dormancy != null) foreach (AILabel label in dormancy) {
			if (!label.IsActive) continue;
			if (FounderLabelLifecycle.ReviewMonth(label, date.year * 12 + date.month - 2,
				CompetitorManager.Instance?.HasOpenFounderCommitments(label.labelId) == true)) KillLabel(label, "Dormancy");
		}
		for (int nth = 0; nth < maxMonthlyBirths; nth++) if (LabelCalendar.OpensToday(nth, date)) TryBirth(nth);
	}

	/// <summary>One of the month's chances of a new label, on the terms <see cref="CheckForBirths"/> sets.</summary>
	private void TryBirth(int nth) {
		int missing = GetTargetLabelCount(currentYear) - TotalActiveLabels;
		if (missing <= 0 || nth >= Mathf.Max(1, Mathf.CeilToInt(missing / 12f))) return;
		float chance = Mathf.Clamp(monthlyBirthChance + missing / 20f, 0f, 1f);
		if (currentYear is >= 1964 and <= 1966) chance = Mathf.Min(1f, chance * 1.3f);
		if (GameRandom.Randf() < chance) SpawnNewLabel();
	}

	public void SetProcessingEnabled(bool enabled) => processingEnabled = enabled;
	
	public void ProcessMonth(int year, int month) {
		if (!processingEnabled) return;
		currentYear = year;
		currentMonth = month;
		
		if (month == 1) { DefunctThisYear = 0; FoundedThisYear = 0; }
		if (!LabelCalendar.Enabled) foreach (var label in activeLabels.Where(l => l.status == LabelStatus.Bankrupt).ToList()) {
			KillLabel(label, "Bankruptcy");
		}
		
		foreach (var label in activeLabels.Where(l => l.IsActive).ToList()) {
			UpdateLabelHealth(label);
			if (!LabelCalendar.Enabled && FounderLabelLifecycle.ReviewMonth(label, year * 12 + month - 2,
				CompetitorManager.Instance?.HasOpenFounderCommitments(label.labelId) == true)) {
				KillLabel(label, "Dormancy");
				continue;
			}
			// --studio-parent-labels: the parent's annual review decided to close it (StudioParentLabels.ReviewYear).
			if (!LabelCalendar.Enabled && StudioParentLabels.IsStudioLabel(label) && label.parentClosureDue) {
				KillLabel(label, "ParentClosure");
				continue;
			}
			CheckForDeath(label);
		}
		
		if (!LabelCalendar.Enabled) CheckForBirths();
		
		if (LabelCalendar.Enabled || month % 3 == 0) ProcessQuarterlyChanges(month);
	}
	
	private void UpdateLabelHealth(AILabel label) {
		label.monthsActive++;
		if (EarnedCampaignImpact.Enabled)
			EarnedCampaignImpact.Update(label, CompetitorManager.Instance?.GetRecentChartingRecordCount(label.labelId, 52) ?? 0);
		label.momentumScore =Mathf.Lerp(label.momentumScore, CalculateMomentum(label), 0.3f);
	}
	
	private float CalculateMomentum(AILabel label) => Mathf.Clamp(label.reputation + (label.top40Hits * 0.05f), 0f, 1f);
	
	private void CheckForDeath(AILabel label) {
		// The economic path closes unpaid firms in ProcessLabelMonth; cash-funded firms
		// retain their runway regardless of loss count, chart history, tier or age.
		if (EconomicLabelLifecycle.Enabled) return;
		if (label.status != LabelStatus.Dying) return;
		if (label.tier == LabelTier.Major) return;
		
		float deathChance = 0f;
		if (label.cashReserves < -100f) deathChance = 0.8f;
		else if (label.consecutiveLossMonths > 12) deathChance = 0.5f;
		else if (label.consecutiveLossMonths > 6 && label.cashReserves < 50f) deathChance = 0.2f;
		
		if (label.tier == LabelTier.Small) deathChance *= 1.5f;
		if (GameRandom.Randf() < deathChance) KillLabel(label, "Bankruptcy");
	}
	
	private void KillLabel(AILabel label, string reason) {
		if (label.status == LabelStatus.Defunct || label.status == LabelStatus.Acquired) return;
		// Losing the player's label is a game-over decision, not a monthly lifecycle roll.
		if (label.isPlayerOwned) return;
		foreach (SimulatedArtist artist in label.roster.ToList()) {
			if (ArtistPopulationLifecycle.Enabled && RosterManager.Instance != null)
				RosterManager.Instance.HandleLabelClosure(label, artist, currentYear);
			else
				ArtistManager.Instance?.DropArtist(artist, currentYear);
		}
		label.roster.Clear();
		label.status = LabelStatus.Defunct;
		label.exitReason = reason switch {
			"Dormancy" => LabelExitReason.Dormancy, "ParentClosure" => LabelExitReason.ParentClosure, _ => LabelExitReason.Bankruptcy
		};
		defunctLabels.Add(label);
		DefunctThisYear++;
		if (EconomicLabelLifecycle.Enabled && reason == "Bankruptcy")
			GD.Print($"LABEL_INSOLVENCY id={label.labelId} cash={label.cashReserves:F2} monthlyCashFlow={label.RecentMonthlyCashFlow:F2} missedMonthEnds={label.insolventMonthEnds}");
		GD.Print($"[LabelManager] {label.labelName} has closed. Reason: {reason}. Operated for {label.monthsActive} months.");
		// Phase 3b catalog succession: a bankrupt label's publishing catalog is bought by a surviving
		// major rather than leaking. Covers of its old hits then pay the successor.
		if (reason == "ParentClosure")
			GD.Print($"STUDIO_PARENT_CLOSURE id={label.labelId} parent=\"{label.studioParent}\" cash={label.cashReserves:F2} lossYears={label.parentLossYears} lifetimeSupport={label.parentSupportLifetime:F0}");
		if (reason == "Dormancy")
			GD.Print($"LABEL_DORMANCY id={label.labelId} cash={label.cashReserves:F2} quietMonths={label.founderQuietMonths} monthlyCashFlow={label.RecentMonthlyCashFlow:F2}");
		AILabel successor = reason == "Bankruptcy" ? FindCatalogSuccessor(label) : null;
		if (successor != null) CompositionCatalogService.TransferCatalogControl(label.labelId, successor.labelId);
		OnLabelDefunct?.Invoke(label, reason);
	}

	// A surviving major with the most cash is the likeliest buyer of a defunct label's publishing.
	private AILabel FindCatalogSuccessor(AILabel dying) {
		AILabel best = null;
		foreach (AILabel l in activeLabels) {
			if (!l.IsActive || ReferenceEquals(l, dying) || l.tier != LabelTier.Major) continue;
			if (best == null || l.cashReserves > best.cashReserves) best = l;
		}
		return best;
	}

	public void MarkLabelAcquired(AILabel label, AILabel distributor) {
		if (label == null || distributor == null || label == distributor || !label.IsActive) return;
		label.status = LabelStatus.Acquired;
		label.exitReason = LabelExitReason.Acquired;
		defunctLabels.Add(label);
		DefunctThisYear++;
		string reason = $"Absorbed by {distributor.labelName}";
		GD.Print($"[LabelManager] {label.labelName} acquired by {distributor.labelName}.");
		// Catalog succession: the acquirer takes over the absorbed label's publishing catalog (Phase 3b).
		CompositionCatalogService.TransferCatalogControl(label.labelId, distributor.labelId);
		// The masters go too: the record-club catalogue, backlist and any club pass to the acquirer.
		RecordClubChannel.OnAcquired(label.labelId, distributor.labelId);
		BudgetLpChannel.OnAcquired(label.labelId, distributor.labelId);
		OnLabelDefunct?.Invoke(label, reason);
	}

	// Subsidiary absorption (section 24): the label rolls up to the parent's corporate family
	// but keeps operating and charting. Unlike MarkLabelAcquired, status stays operational and
	// the label is NOT added to defunctLabels or counted as defunct -- it is not a shut-down.
	public void MarkLabelSubsidiary(AILabel label, AILabel distributor) {
		if (label == null || distributor == null || label == distributor || !label.IsActive) return;
		GD.Print($"[LabelManager] {label.labelName} is now a subsidiary of {distributor.labelName}.");
	}
	
	/// <summary>
	/// Founding is written as a deficit-seeking controller, but only its anti-overshoot
	/// half is ever live. Below roughly 17 labels short of target the chance term clamps
	/// to 1.0 and the attempt term clamps to maxMonthlyBirths, and the live population
	/// runs hundreds short all decade, so founding is a flat maxMonthlyBirths per month
	/// regardless of the deficit. Both terms only start modulating in the last stretch
	/// before target, which is what stops the population overshooting it.
	///
	/// That makes maxMonthlyBirths the population governor. Equilibrium is founding
	/// volume divided by the annual death rate, so the cap sets a level rather than a
	/// ceiling, and it must clear the death rate for the population to hold at all.
	/// It is deliberately staged below what the authored target would require: reaching
	/// 600-675 live labels breaches the catastrophic gate on album-project volume, which
	/// is a release-economics problem rather than a lifecycle one.
	/// </summary>
	private void CheckForBirths() {
		int currentCount = TotalActiveLabels;
		int targetCount = GetTargetLabelCount(currentYear);
		if (currentCount >= targetCount) return;
		float spawnModifier = (targetCount - currentCount) / 20f;
		float adjustedChance = Mathf.Clamp(monthlyBirthChance + spawnModifier, 0f, 1f);
		
		if (currentYear >= 1964 && currentYear <= 1966) adjustedChance = Mathf.Min(1f, adjustedChance * 1.3f);
		int attempts = Mathf.Min(maxMonthlyBirths, Mathf.Max(1, Mathf.CeilToInt((targetCount - currentCount) / 12f)));
		for (int attempt = 0; attempt < attempts && TotalActiveLabels < targetCount; attempt++) {
			if (StatureReplayDiagnostics.Observer != null) StatureReplayDiagnostics.Mark("label-birth:before:" + attempt);
			if (GameRandom.Randf() < adjustedChance) SpawnNewLabel();
			if (StatureReplayDiagnostics.Observer != null) StatureReplayDiagnostics.Mark("label-birth:after:" + attempt);
		}
	}
	
	private void SpawnNewLabel() {
		float tierRoll = GameRandom.Randf();
		LabelTier tier = HistoricalLabelGeneration.Enabled
			? HistoricalLabelGeneration.SelectRuntimeTier(tierRoll)
			: SelectRuntimeFoundingTier(tierRoll, runtimeSmallFoundingShare);
		if (StatureReplayDiagnostics.Observer != null) StatureReplayDiagnostics.Mark("label-birth:tier:" + tier);
		AILabel newLabel = generator.GenerateSingleLabel(regions, currentYear, tier, legacyIdentity: !ArtistPopulationLifecycle.Enabled);
		if (StatureReplayDiagnostics.Observer != null) StatureReplayDiagnostics.Mark("label-birth:generated:" + newLabel.labelName);
		if (ArtistPopulationLifecycle.Enabled) {
			GameDate birthDate = TimeManager.Instance?.CurrentDate ?? new GameDate(currentYear, currentMonth, 1);
			newLabel.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
			newLabel.runtimeBirthWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
			newLabel.runtimeBirthYear = birthDate.year;
			newLabel.runtimeBirthMonth = birthDate.month;
			newLabel.runtimeBirthDay = birthDate.day;
			RuntimeLabelProfileFactory.Result profile = RuntimeLabelProfileFactory.Initialize(newLabel, regions, newLabel.runtimeBirthWeek,
				birthDate, SimulationSeedBootstrap.RequestedSeed ?? 0UL);
			RosterManager.Instance?.InitializeRuntimeRosterForLabel(newLabel);
			OnRuntimeLabelProfileInitialized?.Invoke(profile);
		} else {
			RosterManager.Instance?.InitializeRuntimeRosterForLabel(newLabel);
		}
		if (ArtistPopulationLifecycle.Enabled) EmitTargetEvent(newLabel, LabelOperatingTargetReason.RuntimeBootstrap, 0,
			newLabel.OperatingRosterTarget, "Initialized", "None", 0);
		activeLabels.Add(newLabel);
		ChartManager.Instance?.RegisterLabel(newLabel);
		CompetitorManager.Instance?.RegisterLabel(newLabel);
		FoundedThisYear++;
		GD.Print($"[LabelManager] New label founded: {newLabel.labelName} ({newLabel.archetype})");
		OnLabelFounded?.Invoke(newLabel);
	}

	internal static LabelTier SelectRuntimeFoundingTier(float roll, float smallShare) =>
		roll < Mathf.Clamp(smallShare, 0f, 1f) ? LabelTier.Small : LabelTier.Independent;
	
	private void ProcessQuarterlyChanges(int month) {
		foreach (var label in activeLabels.Where(l => l.IsActive && LabelCalendar.ReviewsThisMonth(l, month)).ToList()) {
			int chartingLastYear = CompetitorManager.Instance?.GetRecentChartingRecordCount(label.labelId, 52) ?? 0;
			CheckForTierChange(label, chartingLastYear);
			if (!label.IsActive) continue;
			TryAuthorizeOrganicGrowth(label, chartingLastYear);
			DriftAttributes(label);
			TryApplyCompetitiveExit(label, chartingLastYear);
		}
	}

	/// <summary>
	/// The enabled talent market can keep a label rostered even when its releases
	/// never establish demand. A quarterly, isolated-hash competition review lets
	/// those marginal labels exit without removing daily scouting, runtime entry,
	/// or the ordinary signing/release paths from viable labels.
	/// </summary>
	private void TryApplyCompetitiveExit(AILabel label, int chartingLastYear) {
		if (EconomicLabelLifecycle.Enabled) return;
		if (!ArtistPopulationLifecycle.Enabled) return;
		float chance = GetCompetitiveExitChance(label, chartingLastYear);
		if (chance <= 0f) return;
		ulong seed = SimulationSeedBootstrap.RequestedSeed ?? 0UL;
		float roll = GetCompetitiveExitRoll(seed, label.labelId, currentYear, currentMonth);
		if (roll < chance) KillLabel(label, "Competitive exit");
	}

	internal static float GetCompetitiveExitChance(AILabel label, int chartingLastYear) {
		if (label == null || !label.IsActive || label.tier == LabelTier.Major ||
			chartingLastYear >= CompetitiveExitSafeHarborChartingRecords) return 0f;
		int minimumMonths = label.populationOrigin == LabelPopulationOrigin.RuntimeFounded
			? RuntimeCompetitionMinimumOperatingMonths
			: LaunchCompetitionMinimumOperatingMonths;
		if (label.monthsActive < minimumMonths) return 0f;

		float statusMultiplier = label.status switch {
			LabelStatus.Rising => 0.65f,
			LabelStatus.Stable => 1f,
			LabelStatus.Struggling => 2f,
			LabelStatus.Dying => 3f,
			_ => 0f
		};
		if (statusMultiplier <= 0f) return 0f;
		float chance = CompetitiveExitStableBaseChance * statusMultiplier;
		if (chartingLastYear == 1) chance *= CompetitiveExitOneChartMultiplier;
		if (label.lastMonthlyProfit > 0f) chance *= CompetitiveExitProfitableMultiplier;
		if (label.cashReserves < label.GetMonthlyOverhead() * 6f) chance *= CompetitiveExitLowRunwayMultiplier;
		chance *= label.tier switch {
			LabelTier.MidTier => 1.25f,
			LabelTier.Independent => 1.15f,
			_ => 1f
		};
		return Mathf.Clamp(chance, 0f, CompetitiveExitMaximumChance);
	}

	internal static float GetCompetitiveExitRoll(ulong seed, string labelId, int year, int month) {
		ulong hash = 14695981039346656037UL;
		foreach (char value in $"{seed}|{labelId}|{year}|{month}|LabelCompetitionV1") {
			hash ^= value;
			hash *= 1099511628211UL;
		}
		return (hash >> 40) * (1f / 16777216f);
	}

	private void TryAuthorizeOrganicGrowth(AILabel label, int chartingCount) {
		if (!ArtistPopulationLifecycle.Enabled || !IsOrganicGrowthEligibleOrigin(label)) return;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int recentReleaseCount = CompetitorManager.Instance?.GetRecentReleasedRecordCount(label.labelId, 52) ?? 0;
		// --earned-roster-capacity: the hard capacity is what the label's earnings fund, reviewed each quarter.
		int? earnedCapacity = EarnedRosterCapacity.Enabled ? EarnedRosterCapacity.Capacity(label) : null;
		if (earnedCapacity != null) label.maxRosterSize = earnedCapacity.Value;
		string blockingReason = GetOrganicGrowthBlockingReason(label, chartingCount, recentReleaseCount, week);
		label.lastOrganicGrowthEligibilityWeek = week;
		label.lastOrganicGrowthBlockingReason = blockingReason;
		if (blockingReason != "Eligible") return;
		int priorTarget = label.OperatingRosterTarget;
		int weeksSincePreviousOrganicIncrease = label.lastOrganicRosterTargetGrowthWeek >= 0 ? week - label.lastOrganicRosterTargetGrowthWeek : 0;
		label.SetOperatingRosterTarget(earnedCapacity != null ? label.maxRosterSize : priorTarget + 1,
			LabelOperatingTargetReason.OrganicGrowth, week);
		label.organicRosterTargetGrowthCount++;
		label.lastOrganicRosterTargetGrowthWeek = week;
		EmitTargetEvent(label, LabelOperatingTargetReason.OrganicGrowth, priorTarget, label.OperatingRosterTarget,
			"Eligible", "None", chartingCount, weeksSincePreviousOrganicIncrease, recentReleaseCount);
	}

	internal static bool IsRuntimeFounderInEmergenceRunway(AILabel label) =>
		ArtistPopulationLifecycle.Enabled &&
		label?.populationOrigin == LabelPopulationOrigin.RuntimeFounded &&
		label.monthsActive <= RuntimeEmergenceRunwayMonths;

	/// <summary>
	/// Which labels may earn operating-target growth. Runtime founders grow out of
	/// their one-artist bootstrap as before. Launch-population Majors and MidTiers are
	/// added because appetite could otherwise only move through promotion or
	/// acquisition reconciliation, which froze them at their 1960 rosters: mean Major
	/// appetite pinned at exactly 25.10 from 1964 and MidTier at 10.67 from 1961, which
	/// removes the demand-side counterpart of the LP takeover, when Columbia, Warner
	/// and Atlantic all scaled up. They grow into the hard capacity they already have
	/// (50 and 25) under the same earned rules below, so the slots are earned rather
	/// than conferred by a tier lookup. Launch Small, Boutique and Independent labels
	/// stay frozen deliberately: a handful of acts or death is the right shape for a
	/// sixties independent, and growing them would be fitting the aggregate rather
	/// than modelling it.
	///
	/// A promoted launch label stays frozen too, and that is a known compromise rather
	/// than a design position. ReconcileCapacityForTierChange hands it a larger
	/// maxRosterSize while preserving its old operating target, and nothing can raise
	/// that target, so promotion moves the tier without moving appetite. Admitting
	/// promoted labels here (via AILabel.hasEarnedTierPromotion, which is maintained for
	/// exactly this purpose) was measured at 522 weeks and breaches the catastrophic gate:
	/// thirteen promoted Boutiques growing from eight slots toward twelve carried
	/// scheduledAlbumProjects to 1.3219 at 1966 against a 1.30 ceiling. It is available
	/// once album-project economics have slack — see D7LabelPopulationChartCapacityHandoff.
	/// </summary>
	internal static bool IsOrganicGrowthEligibleOrigin(AILabel label) => label != null &&
		(label.populationOrigin == LabelPopulationOrigin.RuntimeFounded ||
			(label.populationOrigin == LabelPopulationOrigin.LaunchPopulation && label.tier is LabelTier.Major or LabelTier.MidTier));

	internal static string GetOrganicGrowthBlockingReason(AILabel label, int chartingCount, int recentReleaseCount, int week) {
		if (!IsOrganicGrowthEligibleOrigin(label)) return "NotGrowthEligible";
		if (!label.IsActive) return "InactiveLabel";
		if (label.lastOrganicRosterTargetGrowthWeek == week) return "AlreadyReviewedThisQuarter";
		if (label.CurrentRosterSize < label.OperatingRosterTarget) return "OperatingTargetUnfilled";
		if (label.OperatingRosterTarget >= label.maxRosterSize) return "HardCapacityFull";
		if (label.status != LabelStatus.Stable && label.status != LabelStatus.Rising) return "UnhealthyStatus";
		if (label.lastMonthlyProfit <= 0f) return "NotProfitable";
		if (label.cashReserves < 6f * label.GetMonthlyOverhead()) return "InsufficientRunway";
		if (label.OperatingRosterTarget < RuntimeEmergenceReleaseLaneTarget)
			return recentReleaseCount < 1 ? "NoRecentRelease" : "Eligible";
		if (label.consecutiveLossMonths != 0) return "ConsecutiveLosses";
		if (chartingCount < 1) return "NoRecentCharting";
		return "Eligible";
	}

	internal static bool TryAuthorizeOrganicGrowthForProbe(AILabel label, int chartingCount, int recentReleaseCount, int week) {
		string blockingReason = GetOrganicGrowthBlockingReason(label, chartingCount, recentReleaseCount, week);
		label.lastOrganicGrowthEligibilityWeek = week;
		label.lastOrganicGrowthBlockingReason = blockingReason;
		if (blockingReason != "Eligible") return false;
		int priorTarget = label.OperatingRosterTarget;
		label.SetOperatingRosterTarget(priorTarget + 1, LabelOperatingTargetReason.OrganicGrowth, week);
		label.organicRosterTargetGrowthCount++;
		label.lastOrganicRosterTargetGrowthWeek = week;
		return label.OperatingRosterTarget == priorTarget + 1;
	}
	
	private void CheckForTierChange(AILabel label, int chartingLastYear) {
		float capability = label.CalculateCapabilityScore();
		float promotionFloor = GetPromotionFloor(label.tier);
		if (promotionFloor >= 0f && capability >= promotionFloor) label.sustainedCapabilityQuarters++;
		else label.sustainedCapabilityQuarters = 0;

		float demotionFloor = GetCapabilityBandFloor(label.tier) - DemotionHysteresis;
		if (label.tier != LabelTier.Boutique && demotionFloor > 0f && capability < demotionFloor) {
			label.sustainedLowCapabilityQuarters++;
		} else {
			label.sustainedLowCapabilityQuarters = 0;
		}

		// Section 33: MidTier had no outflow at all. Across a full 522-week run there were 26
		// promotions in and ZERO demotions out, so the tier could only ratchet up and raising the
		// promotion bar could never reduce the standing population -- which is exactly what the
		// 6 -> 8 pass showed. Capability-based demotion cannot reach it either: the floor is 0.42
		// and the weakest MidTier label measured 0.680, because capability weights owned reach and
		// wholesale placement made reach cheap and abundant.
		//
		// So the exit test is performance, symmetric with the entry test. A large independent that
		// stops putting records on the chart is not a large independent any more. The bar sits well
		// below the promotion bar (8) on purpose: demoting at the promotion bar would have demoted
		// 39 of 53 and left the tier at 14, far under the target, and would make labels oscillate
		// across the line. Under 4 sustained demotes 21 of 53.
		// COLD START. GetRecentChartingRecordCount is a 52-week lookback, so a label that has existed
		// for less than 52 weeks cannot score against a full-year bar no matter how well it is doing:
		// at week 22 the window is 42% open and a label on course for 7 charting records reads 3. The
		// new tier-transition ledger caught this on the first 52-week probe of the 3 -> 4 change --
		// nineteen MidTier labels demoted in week 22, every one of them at exactly 3 recent charting
		// records and 5 months old, which is the launch population being guillotined by an artifact of
		// the measurement window rather than by performance. A performance exit must not fire before
		// there is a performance record to read.
		bool chartingWindowOpen = label.monthsActive >= MidTierDemotionMinimumOperatingMonths;
		if (label.tier == LabelTier.MidTier && chartingWindowOpen &&
			chartingLastYear < MidTierDemotionChartingRecords) {
			label.sustainedLowChartingQuarters++;
		} else {
			label.sustainedLowChartingQuarters = 0;
		}

		if (TryPromoteLabel(label, chartingLastYear)) return;
		if (label.tier == LabelTier.Boutique) return;
		if (label.sustainedLowCapabilityQuarters >= 2 || label.consecutiveLossMonths > 12 ||
			label.sustainedLowChartingQuarters >= MidTierDemotionSustainedQuarters) {
			LabelTier? lowerTier = GetLowerTier(label.tier);
			if (lowerTier.HasValue) DemoteLabel(label, lowerTier.Value);
		}
	}

	// The charting evidence a promotion asks for scales with the roster that has to
	// produce it. Small carries five slots against Independent's twelve and MidTier's
	// twenty-five, so requiring the MidTier bar of two charting records off five slots
	// made the bottom rung unreachable: across a gated decade of 300-480 live labels,
	// Small -> Independent fired zero times while twelve labels demoted the other way.
	// Two records is also exactly CompetitiveExitSafeHarborChartingRecords, so the only
	// Small labels that qualified were the ones already immune from competitive exit.
	// One record is the same signal the exit rule already credits through
	// CompetitiveExitOneChartMultiplier, and the operating-months and sustained-capability
	// gates below still carry the evidence requirement.
	private bool TryPromoteLabel(AILabel label, int chartingLastYear) {
		switch (label.tier) {
			case LabelTier.Small when label.sustainedCapabilityQuarters >= 2 && label.monthsActive > LabelCalendar.PromotionMonths(label, 18) &&
				chartingLastYear >= IndependentPromotionMinimumRecentChartingRecords:
				PromoteLabel(label, LabelTier.Independent);
				return true;
			// A Boutique is an auteur-driven business model (its roster cap of 8 is the point,
			// not a ceiling to grow out of), so promotion to Independent must be a deliberate
			// strategic pivot rather than the mere fact of filling every slot. The former
			// roster-at-capacity trigger promoted any successful Boutique -- exactly backwards.
			// Two gates now express the pivot: (1) the archetype must be a growth-oriented one
			// (a RegionalHustler is literally "trying to break out"); the auteur/niche archetypes
			// (JazzPrestige, BluesRoots, FolkBoutique, GospelPowerhouse, CountrySpecialist) never
			// promote, they stay curated boutiques by design. (2) genuine commercial breakout,
			// proven by a stronger recent charting showing than the Small->Independent bar, not a
			// full roster. The operating-months and sustained-capability gates are unchanged and
			// still guard against the launch population promoting en masse on seeded state.
			case LabelTier.Boutique when label.sustainedCapabilityQuarters >= 2 && label.monthsActive > LabelCalendar.PromotionMonths(label, 18) &&
				IsBoutiqueGrowthArchetype(label.archetype) &&
				chartingLastYear >= BoutiquePivotMinimumRecentChartingRecords:
				PromoteLabel(label, LabelTier.Independent);
				return true;
			case LabelTier.Independent:
				return TryPromoteIndependentLabel(label, chartingLastYear);
			case LabelTier.MidTier when label.sustainedCapabilityQuarters >= 4 && label.CurrentRosterSize >= MajorRosterThreshold &&
				chartingLastYear >= MajorPromotionChartingRecords && CanSupportMajorBranches(label) &&
				!HeadScaleTemplates.HoldsMajorPromotion(label) && !StudioParentLabels.HoldsMajorPromotion(label) &&
				MajorScaleGate.Passes(label, activeLabels):
				PromoteLabel(label, LabelTier.Major);
				return true;
			default:
				return false;
		}
	}

	internal bool TryPromoteIndependentLabel(AILabel label, int chartingLastYear) {
		bool readyForMidTier = IsIndependentReadyForMidTier(label, chartingLastYear);
		OnMidTierPromotionEvaluated?.Invoke(label, chartingLastYear, readyForMidTier);
		if (!readyForMidTier) return false;
		PromoteLabel(label, LabelTier.MidTier);
		return true;
	}

	// MidTier represents a large, proven independent rather than a capability-only
	// classification. Requiring observed operating scale and success prevents the
	// launch population from promoting en masse at its second quarterly review.
	internal static bool IsIndependentReadyForMidTier(AILabel label, int chartingLastYear) {
		if (label == null || label.tier != LabelTier.Independent || !label.IsActive) return false;
		if (label.monthsActive <= LabelCalendar.PromotionMonths(label, MidTierPromotionMinimumOperatingMonths) ||
			label.sustainedCapabilityQuarters < MidTierPromotionMinimumSustainedQuarters ||
			label.CurrentRosterSize < MidTierPromotionMinimumRoster ||
			chartingLastYear < MidTierPromotionMinimumRecentChartingRecords) return false;
		// MidTier footprint has two historical routes. The organic route builds its own national
		// reach and sheds distributor dependency (the pre-existing test). The dependent-hitmaker
		// route reaches MidTier scale on a major's P&D deal -- high owned reach was never required
		// of a Stax or an A&M -- and instead proves footprint through a stronger sustained chart
		// and roster showing. Requiring one of the two keeps promotion earned, not automatic.
		// Section 33: the organic route used to be reach alone, at a 0.50 bar set when reach was
		// effectively unobtainable -- mean unsigned-Independent ownedReach was 0.458 and grew
		// +0.005 across a decade (section 32.5). Independent distribution grants reach per market
		// placed and leaves borrowed reach at zero, so both halves of that test became routine:
		// at the d7-indiedist-312-1001 checkpoint 65% of live Independents cleared it and MidTier
		// firms charting went 28 -> 103 by 1965, taking 46% of chart entries. Reach is now
		// saturated against its own ceiling (p75 = 0.750) and cannot discriminate at all, so
		// raising the bar alone does nothing: 0.70 still passes 40%.
		//
		// MidTier is defined here as a large, PROVEN independent, and coverage is not scale.
		// Both routes now require sustained chart output; they differ only in how the footprint
		// behind it is evidenced -- the organic route by a national network it built itself, the
		// dependent route (a Stax, an A&M) by roster depth on somebody else's network.
		bool organicReachRoute = label.ownedReach >= MidTierPromotionOrganicReach &&
			GetDependency(label) < DependencyLowThreshold &&
			chartingLastYear >= MidTierPromotionOrganicChartingRecords;
		bool dependentFootprintRoute = chartingLastYear >= MidTierPromotionDependentChartingRecords &&
			label.CurrentRosterSize >= MidTierPromotionDependentRoster;
		if (!organicReachRoute && !dependentFootprintRoute) return false;
		if (label.status != LabelStatus.Stable && label.status != LabelStatus.Rising) return false;
		if (label.consecutiveLossMonths != 0 || label.lastMonthlyProfit <= 0f) return false;
		return label.cashReserves >= MidTierPromotionMinimumRunwayMonths * label.GetMonthlyOverhead();
	}

	// The auteur/niche archetypes are curated business models that do not seek to scale out of
	// the boutique tier; the growth-oriented ones can pivot to Independent on a commercial breakout.
	private static bool IsBoutiqueGrowthArchetype(LabelArchetype archetype) => archetype switch {
		LabelArchetype.JazzPrestige or LabelArchetype.BluesRoots or LabelArchetype.FolkBoutique
			or LabelArchetype.GospelPowerhouse or LabelArchetype.CountrySpecialist
			or LabelArchetype.EasyListeningHouse or LabelArchetype.ComedyNovelty
			or LabelArchetype.LatinSpecialist or LabelArchetype.CaribbeanImporter => false,
		_ => true
	};

	private static float GetPromotionFloor(LabelTier tier) => tier switch {
		LabelTier.Small => IndependentPromotionCapability,
		LabelTier.Boutique => BoutiquePromotionCapability,
		LabelTier.Independent => MidTierPromotionCapability,
		LabelTier.MidTier => MajorPromotionCapability,
		_ => -1f
	};

	private static float GetCapabilityBandFloor(LabelTier tier) => tier switch {
		LabelTier.Major => 0.75f,
		LabelTier.MidTier => 0.50f,
		LabelTier.Independent => 0.30f,
		LabelTier.Boutique => 0.15f,
		_ => 0f
	};

	private static LabelTier? GetLowerTier(LabelTier tier) => tier switch {
		LabelTier.Major => LabelTier.MidTier,
		LabelTier.MidTier => LabelTier.Independent,
		LabelTier.Independent => LabelTier.Small,
		_ => null
	};

	private static float GetDependency(AILabel label) =>
		label.borrowedReach / (label.borrowedReach + label.ownedReach + 0.01f);

	private static bool CanSupportMajorBranches(AILabel label) {
		float monthlyMajorOverhead = 3000f + (label.CurrentRosterSize * 200f);
		return label.cashReserves >= monthlyMajorOverhead * 12f;
	}
	
	private void PromoteLabel(AILabel label, LabelTier newTier) {
		var oldTier = label.tier;
		int priorTarget = label.OperatingRosterTarget;
		label.tier = newTier;
		label.hasEarnedTierPromotion = true;
		ReconcileCapacityForTierChange(label, newTier, LabelOperatingTargetReason.PromotionReconciliation, priorTarget);
		label.sustainedCapabilityQuarters = 0;
		label.sustainedLowCapabilityQuarters = 0;
		GD.Print($"[LabelManager] {label.labelName} promoted from {oldTier} to {newTier}!");
		OnLabelPromoted?.Invoke(label, oldTier, newTier);
	}
	
	private void DemoteLabel(AILabel label, LabelTier newTier) {
		var oldTier = label.tier;
		int priorTarget = label.OperatingRosterTarget;
		label.tier = newTier;
		label.hasEarnedTierPromotion = false;
		ReconcileCapacityForTierChange(label, newTier, LabelOperatingTargetReason.DemotionReconciliation, priorTarget);
		label.sustainedCapabilityQuarters = 0;
		label.sustainedLowCapabilityQuarters = 0;
		GD.Print($"[LabelManager] {label.labelName} demoted from {oldTier} to {newTier}");
		OnLabelDemoted?.Invoke(label, oldTier, newTier);
	}
	
	private void DriftAttributes(AILabel label) {
		float drift = 0.02f;
		// Section 28: the mid-60s multitrack studio era (3->4->8 track, orchestral arrangements)
		// was exorbitantly expensive. The old code granted every active label a free +0.01/quarter
		// production lift after 1963 -- up to +0.24 by 1969 -- which erased the capital barrier that
		// let Majors pull acoustically ahead and is a driver of the ahistorical late-decade indie
		// chart surge. Only a label with capital to fund studio upgrades keeps pace now; a
		// cash-starved small label's production stagnates, as it historically did.
		if (LabelCorporateModel.Capital && LabelCorporateModel.Applies(label))
			LabelCorporateModel.TryProductionUpgrade(label, currentYear, currentMonth);
		else if (currentYear > 1963 && label.cashReserves >= label.GetMonthlyOverhead() * StudioUpgradeRunwayMonths)
			label.productionQuality = Mathf.Min(1f, label.productionQuality + drift * 0.5f);
		label.scoutingAbility += (float)GameRandom.RandRange(-drift, drift);
		label.riskTolerance += (float)GameRandom.RandRange(-drift, drift);
		label.scoutingAbility = Mathf.Clamp(label.scoutingAbility, 0f, 1f);
		label.riskTolerance = Mathf.Clamp(label.riskTolerance, 0f, 1f);
	}
	
	public static int GetRosterCapacityForTier(LabelTier tier) => tier switch {
		LabelTier.Major => 50, LabelTier.MidTier => 25, LabelTier.Independent => 12,
		LabelTier.Boutique => 8, LabelTier.Small => 5, _ => 8
	};

	private void ReconcileCapacityForTierChange(AILabel label, LabelTier tier, LabelOperatingTargetReason reason, int priorTarget) {
		label.maxRosterSize = Mathf.Max(GetRosterCapacityForTier(tier), label.CurrentRosterSize);
		int reconciledTarget = Mathf.Max(label.CurrentRosterSize, Mathf.Min(priorTarget, label.maxRosterSize));
		label.SetOperatingRosterTarget(reconciledTarget, reason, ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		if (ArtistPopulationLifecycle.Enabled) EmitTargetEvent(label, reason, priorTarget, label.OperatingRosterTarget,
			"Reconciled", "None", CompetitorManager.Instance?.GetRecentChartingRecordCount(label.labelId, 52) ?? 0);
	}

	public void ReconcileAcquisitionRosterTarget(AILabel distributor) {
		if (distributor == null) return;
		int priorTarget = distributor.OperatingRosterTarget;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		ReconcileAcquisitionCapacity(distributor, week);
		if (ArtistPopulationLifecycle.Enabled) EmitTargetEvent(distributor, LabelOperatingTargetReason.AcquisitionReconciliation,
			priorTarget, distributor.OperatingRosterTarget, "Reconciled", "None",
			CompetitorManager.Instance?.GetRecentChartingRecordCount(distributor.labelId, 52) ?? 0);
	}

	internal static void ReconcileAcquisitionRosterTargetForProbe(AILabel distributor, int week) => ReconcileAcquisitionCapacity(distributor, week);

	private static void ReconcileAcquisitionCapacity(AILabel distributor, int week) {
		distributor.maxRosterSize = Mathf.Max(Mathf.Max(distributor.maxRosterSize, GetRosterCapacityForTier(distributor.tier)), distributor.CurrentRosterSize);
		distributor.SetOperatingRosterTarget(Mathf.Max(distributor.OperatingRosterTarget, distributor.CurrentRosterSize),
			LabelOperatingTargetReason.AcquisitionReconciliation, week);
	}

	private void EmitTargetEvent(AILabel label, LabelOperatingTargetReason reason, int priorTarget, int newTarget,
		string eligibilityResult, string blockingReason, int chartingCount, int weeksSincePreviousOrganicIncrease = 0,
		int recentReleaseCount = 0) {
		if (!ArtistPopulationLifecycle.Enabled || OnOperatingRosterTargetChanged == null) return;
		OnOperatingRosterTargetChanged.Invoke(new OperatingRosterTargetEvent {
			Label = label, Reason = reason, PriorTarget = priorTarget, NewTarget = newTarget,
			Week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			Date = TimeManager.Instance?.CurrentDate ?? new GameDate(currentYear, currentMonth, 1),
			EligibilityResult = eligibilityResult, BlockingReason = blockingReason, RecentChartingCount = chartingCount,
			RecentReleaseCount = recentReleaseCount,
			WeeksSincePreviousOrganicIncrease = weeksSincePreviousOrganicIncrease
		});
	}
	
	public List<AILabel> GetLabelsByTier(LabelTier tier) => activeLabels.Where(l => l.tier == tier && l.IsActive).ToList();
	public List<AILabel> GetLabelsByGenre(Genre genre) => activeLabels.Where(l => l.preferredGenres.Contains(genre) && l.IsActive).ToList();
	public List<AILabel> GetLabelsInRegion(string regionId) => activeLabels.Where(l => l.strongRegions.Contains(regionId) && l.IsActive).ToList();
	
	public AILabel GetRandomLabelForSigning(Genre artistGenre, float artistQuality) {
		var candidates = activeLabels.Where(l => l.IsActive && l.CurrentRosterSize < l.maxRosterSize && (l.preferredGenres.Contains(artistGenre) || l.riskTolerance > 0.6f)).ToList();
		if (candidates.Count == 0) return null;
		
		float totalWeight = candidates.Sum(l => l.scoutingAbility + l.budgetLevel);
		float roll = GameRandom.Randf() * totalWeight;
		float cumulative = 0f;
		foreach (var label in candidates) {
			cumulative += label.scoutingAbility + label.budgetLevel; // FIX: Applied typo fix from original code
			if (roll <= cumulative) return label;
		}
		return candidates[(int)GameRandom.RandRange(0, candidates.Count - 1)];
	}
	
	public AILabel GetLabelById(string id) {
		var label = activeLabels.FirstOrDefault(l => l.labelId == id);
		if (label == null) label = defunctLabels.FirstOrDefault(l => l.labelId == id);
		return label;
	}
}
