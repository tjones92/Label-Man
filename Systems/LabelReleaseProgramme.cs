using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>Experimental programme parameters, not historical quotas. Off consumes no random draws or save fields.</summary>
public static class LabelReleaseProgramme {
	public const string AllocationSwitch = "--label-release-slate";
	public const string CapacitySwitch = "--label-release-capacity";
	public static bool AllocationEnabled { get; private set; }
	public static bool DebutClockEnabled { get; private set; }
	public const string NewcomerSwitch = "--midtier-newcomer-priority";
	public static bool NewcomerPriority { get; private set; }
	public const string ProtectionSwitch = "--midtier-repeat-protection";
	public static bool RepeatProtection { get; private set; }
	public const string DevelopmentSwitch = "--funded-first-session";
	public static bool DevelopmentEnabled { get; private set; }
	public const string ParallelLpSwitch = "--development-parallel-lp";
	public const string MemorySwitch = "--development-label-memory";
	public const string LiveBuzzSwitch = "--development-live-buzz";
	public const string LinkAdvanceSwitch = "--development-link-advance";
	public const string HearAdvanceSwitch = "--development-hear-advance";
	public const string RightsSwitch = "--development-rights";
	public const string RightsIdleSwitch = "--development-rights-idle";
	public const string RightsMastersSwitch = "--development-rights-masters";
	public const string RightsPenaltySwitch = "--development-rights-penalty";
	public const string RightsRetentionSwitch = "--development-rights-retention";
	public const string SecondPassSwitch = "--development-second-pass";
	public const string CoolHitsSwitch = "--development-cool-hits";
	public static bool LinkAdvance { get; private set; }
	public static bool HearAdvance { get; private set; }
	public static bool RightsIdle { get; private set; }
	public static bool RightsMastersOnly { get; private set; }
	public static bool RightsPenalty { get; private set; }
	public static bool RightsRetention { get; private set; }
	public static bool SecondPass { get; private set; }
	public static bool CoolHits { get; private set; }
	public static bool LiveBuzz { get; private set; }
	public static bool ParallelLp { get; private set; }
	public static bool LabelMemory { get; private set; }
	public static bool CapacityEnabled { get; private set; }
	public static bool MaterialSearchEnabled { get; private set; }
	public const string ProjectJudgementSwitch = "--label-project-judgement";
	public static bool ProjectJudgementEnabled { get; private set; }
	public static bool LpAssemblyEnabled { get; private set; }
	public static bool Enabled => AllocationEnabled || CapacityEnabled;
	public static int SingleFloor { get; private set; } = 6;
	public const int Horizon = 8, PreparationWeeks = 2, AlbumFloor = 18, CampaignWeeks = 4;
	public static float MajorSinglesPerMonth { get; private set; } = 10f;
	public static float MajorAlbumsPerMonth { get; private set; } = 5f;
	public static bool HasState => Enabled || CompetitorManager.Instance?.ProgrammeState != null;
	public static void Configure(IEnumerable<string> arguments) {
		var args = arguments.ToArray();
		AllocationEnabled = args.Contains(AllocationSwitch);
		NewcomerPriority = args.Contains(NewcomerSwitch);
		DevelopmentEnabled = args.Contains(DevelopmentSwitch);
		ParallelLp = args.Contains(ParallelLpSwitch);
		LabelMemory = args.Contains(MemorySwitch);
		LiveBuzz = args.Contains(LiveBuzzSwitch);
		LinkAdvance = args.Contains(LinkAdvanceSwitch);
		HearAdvance = args.Contains(HearAdvanceSwitch);
		bool allRights = args.Contains(RightsSwitch);
		RightsMastersOnly = args.Contains(RightsMastersSwitch);
		RightsIdle = allRights || args.Contains(RightsIdleSwitch) || RightsMastersOnly;
		RightsPenalty = allRights || args.Contains(RightsPenaltySwitch);
		RightsRetention = allRights || args.Contains(RightsRetentionSwitch);
		SecondPass = args.Contains(SecondPassSwitch);
		CoolHits = args.Contains(CoolHitsSwitch);
		if (HearAdvance && !LinkAdvance) throw new ArgumentException(HearAdvanceSwitch + " requires " + LinkAdvanceSwitch);
		if (LinkAdvance && !ParallelLp) throw new ArgumentException(LinkAdvanceSwitch + " requires " + ParallelLpSwitch);
		if ((RightsIdle || RightsPenalty || RightsRetention || SecondPass || CoolHits) && !LabelMemory)
			throw new ArgumentException("Development ranking options require " + MemorySwitch);
		if (LiveBuzz && !LabelMemory)
			throw new ArgumentException(LiveBuzzSwitch + " requires " + MemorySwitch);
		if ((ParallelLp || LabelMemory) && !DevelopmentEnabled)
			throw new ArgumentException("Development scheduling requires " + DevelopmentSwitch);
		if (DevelopmentEnabled && (NewcomerPriority || !AllocationEnabled || !args.Contains(ProjectJudgementSwitch)))
			throw new ArgumentException(DevelopmentSwitch + " requires the judged slate without newcomer priority.");
		RepeatProtection = args.Contains(ProtectionSwitch);
		if (RepeatProtection && !NewcomerPriority)
			throw new ArgumentException(ProtectionSwitch + " requires " + NewcomerSwitch);
		if (NewcomerPriority && !AllocationEnabled)
			throw new ArgumentException(NewcomerSwitch + " requires " + AllocationSwitch);
		DebutClockEnabled = args.Contains("--programme-debut-clock");
		if (DebutClockEnabled && !AllocationEnabled)
			throw new ArgumentException("--programme-debut-clock requires " + AllocationSwitch);
		CapacityEnabled = args.Contains(CapacitySwitch);
		ProgrammeFollowUpScheduling.Configure(args);
		ProjectJudgementEnabled = args.Contains(ProjectJudgementSwitch);
		if (ProjectJudgementEnabled && !AllocationEnabled)
			throw new ArgumentException(ProjectJudgementSwitch + " requires " + AllocationSwitch);
		MaterialSearchEnabled = args.Contains("--anticipatory-material-search") || ProjectJudgementEnabled;
		if (MaterialSearchEnabled && !AllocationEnabled)
			throw new ArgumentException("--anticipatory-material-search requires " + AllocationSwitch);
		LpAssemblyEnabled = args.Contains(LpAssembly.Switch);
		if (LpAssemblyEnabled && !AllocationEnabled) throw new ArgumentException(LpAssembly.Switch + " requires " + AllocationSwitch);
		LpAssembly.GreatestHitsHits = (int)Read(args, LpAssembly.GreatestHitsSwitch, 3, 1, 8);
		if (args.Any(a => a.StartsWith(LpAssembly.GreatestHitsSwitch, StringComparison.Ordinal)) && !LpAssemblyEnabled)
			throw new ArgumentException(LpAssembly.GreatestHitsSwitch + " requires " + LpAssembly.Switch);
		LpAssembly.PackageGapWeeks = (int)Read(args, LpAssembly.PackageGapSwitch, 104, 0, 520);
		if (args.Any(a => a.StartsWith(LpAssembly.PackageGapSwitch, StringComparison.Ordinal)) && !LpAssemblyEnabled)
			throw new ArgumentException(LpAssembly.PackageGapSwitch + " requires " + LpAssembly.Switch);
		SingleFloor = (int)Read(args, "--slate-single-floor=", 6, 1, 13);
		ColdActGapWeeks = (int)Read(args, ColdActGapSwitch, 0, 7, 52);
		MajorHitActGapWeeks = (int)Read(args, MajorHitActGapSwitch, 0, 7, 52);
		if (args.Any(a => a.StartsWith(MajorHitActGapSwitch, StringComparison.Ordinal)) && !AllocationEnabled)
			throw new ArgumentException(MajorHitActGapSwitch + " requires " + AllocationSwitch);
		if (args.Any(a => a.StartsWith(ColdActGapSwitch, StringComparison.Ordinal)) && !AllocationEnabled)
			throw new ArgumentException(ColdActGapSwitch + " requires " + AllocationSwitch);
		MajorSinglesPerMonth = Read(args, "--programme-major-singles=", 10, 0, 30);
		MajorAlbumsPerMonth = Read(args, "--programme-major-albums=", 5, 0, 12);
		if (args.Any(a => a.StartsWith("--programme-major-", StringComparison.Ordinal)) && !CapacityEnabled)
			throw new ArgumentException("Programme capacity parameters require " + CapacitySwitch);
		if (args.Any(a => a.StartsWith("--slate-single-floor=", StringComparison.Ordinal)) && !AllocationEnabled)
			throw new ArgumentException("The single floor requires " + AllocationSwitch);
		HitFollowUpFinanceEnabled = args.Contains(HitFollowUpFinanceSwitch);
		HitFollowUpFactoringEnabled = args.Contains(HitFollowUpFactoringSwitch);
		if (HitFollowUpFactoringEnabled && !CapacityEnabled)
			throw new ArgumentException(HitFollowUpFactoringSwitch + " requires " + CapacitySwitch);
		if (HitFollowUpFinanceEnabled && !(AllocationEnabled && CapacityEnabled))
			throw new ArgumentException(HitFollowUpFinanceSwitch + " requires " + AllocationSwitch + " and " + CapacitySwitch);
		HitFollowUpSinglesPerYear = Read(args, HitFollowUpSinglesSwitch, 2, 0, 6);
		if (args.Any(a => a.StartsWith(HitFollowUpSinglesSwitch, StringComparison.Ordinal)) && !HitFollowUpFinanceEnabled)
			throw new ArgumentException(HitFollowUpSinglesSwitch + " requires " + HitFollowUpFinanceSwitch);
		PreparationHeadroom = Read(args, PreparationHeadroomSwitch, 1, 1, 4);
		if (args.Any(a => a.StartsWith(PreparationHeadroomSwitch, StringComparison.Ordinal)) && !AllocationEnabled)
			throw new ArgumentException(PreparationHeadroomSwitch + " requires " + AllocationSwitch);
		WorkBudgetSingles = Read(args, WorkBudgetSwitch, 0, .25f, 3);
		if (args.Any(a => a.StartsWith(WorkBudgetSwitch, StringComparison.Ordinal)) && !(AllocationEnabled && CapacityEnabled))
			throw new ArgumentException(WorkBudgetSwitch + " requires " + AllocationSwitch + " and " + CapacitySwitch);
		if (WorkBudgetSingles > 0 && PreparationHeadroom != 1f)
			throw new ArgumentException(WorkBudgetSwitch + " replaces the preparation draw; drop " + PreparationHeadroomSwitch);
		WorkBudgetMidTierSingles = Read(args, WorkBudgetMidTierSwitch, 0, .25f, 3);
		if (args.Any(a => a.StartsWith(WorkBudgetMidTierSwitch, StringComparison.Ordinal)) && WorkBudgetSingles <= 0)
			throw new ArgumentException(WorkBudgetMidTierSwitch + " requires " + WorkBudgetSwitch);
		WorkBudgetNamedIndependentSingles = Read(args, WorkBudgetNamedIndependentSwitch, 0, .25f, 3);
		if (args.Any(a => a.StartsWith(WorkBudgetNamedIndependentSwitch, StringComparison.Ordinal)) && WorkBudgetSingles <= 0)
			throw new ArgumentException(WorkBudgetNamedIndependentSwitch + " requires " + WorkBudgetSwitch);
		GoingConcernReserveEnabled = args.Contains(GoingConcernReserveSwitch);
		if (GoingConcernReserveEnabled && WorkBudgetSingles <= 0)
			throw new ArgumentException(GoingConcernReserveSwitch + " requires " + WorkBudgetSwitch);
		ActCadenceWeeks = Read(args, ActCadenceSwitch, 0, 4, 52);
		if (args.Any(a => a.StartsWith(ActCadenceSwitch, StringComparison.Ordinal)) && !(AllocationEnabled && CapacityEnabled))
			throw new ArgumentException(ActCadenceSwitch + " requires " + AllocationSwitch + " and " + CapacitySwitch);
		BreakoutPlanningEnabled = args.Contains(BreakoutPlanningSwitch);
		if (BreakoutPlanningEnabled && WorkBudgetSingles <= 0)
			throw new ArgumentException(BreakoutPlanningSwitch + " requires " + WorkBudgetSwitch);
		if (BreakoutPlanningEnabled && HitFollowUpFinanceEnabled)
			throw new ArgumentException(BreakoutPlanningSwitch + " uses existing work only; drop " + HitFollowUpFinanceSwitch);
	}
	internal static bool FirstSingleCandidate(SimulatedArtist artist, ProgrammeClock clock, int week) =>
		!artist.isPlayerOwned && artist.contractSequence == 1 && artist.contractStartWeek > 0 &&
		week - artist.contractStartWeek is >= 0 and < 52 && !clock.SingleOpportunityUsed &&
		artist.releaseHistory.Count == 0 && artist.releasedSingleIds.Count == 0 && artist.publicHistory.Count == 0;

	// Only relax spacing. Keep the real age for ranking, material reviews and follow-up urgency.
	internal static bool IsFormatDebut(SimulatedArtist artist, ReleaseFormat format, int lastWeek) {
		if (artist.isPlayerOwned || artist.contractSequence != 1 || artist.contractStartWeek <= 0 ||
			lastWeek != artist.contractStartWeek || artist.publicHistory.Any(r => r?.format == format)) return false;
		// Check history too: a genuine release can share the signing week.
		return format == ReleaseFormat.Single ? artist.releasedSingleIds.Count == 0 :
			format == ReleaseFormat.Album && artist.releaseHistory.All(artist.releasedSingleIds.Contains);
	}

	// --slate-cold-act-gap=W: an AI act with no Top 40 entry in the last ColdActRecentWeeks waits W weeks between singles;
	// an act with a recent Top 40 keeps SingleFloor. Tier-blind. Under the work budget a non-Major label has ~5 eligible
	// acts per single slot, so any act past the 6-week floor is issued and Established acts there release 3.4-5.7
	// singles a year against the Majors' 2.4 (history: Big-5 hit acts 3.28 Hot 100 debuts a year, others 2.18).
	// A probe, not a sourced interval. Off (0): SingleFloor for every act and no hit-clock read.
	// cadence-inv-v1 (seed 2002, 265 weeks, full-bundle flags, W=17): not adopted. Independent Established cadence barely
	// moved (most such acts had a Top 40 in 26 weeks); the cut fell on never-charted newcomers (indie launches -15%) and
	// Major Top 10 share rose (1962-64 ~62% against 42-59%).
	public const string ColdActGapSwitch = "--slate-cold-act-gap=";
	public const int ColdActRecentWeeks = 26;
	public static int ColdActGapWeeks { get; private set; }
	internal static void SetColdActGapForChecks(int weeks) => ColdActGapWeeks = weeks;
	internal static int SingleGapWeeks(SimulatedArtist artist, int week, AILabel label = null) {
		if (MajorHitActGapWeeks > 0 && artist != null && label != null && label.tier == LabelTier.Major && !label.isPlayerOwned &&
			HitActCadence.WeeksSinceTop40(artist, week) <= ColdActRecentWeeks)
			return Math.Max(SingleFloor + LabelCalendar.ExtraSingleWeeks(artist, week), MajorHitActGapWeeks);
		int floor = SingleFloor + LabelCalendar.ExtraSingleWeeks(artist, week);
		return ColdActGapWeeks <= 0 || artist == null || HitActCadence.WeeksSinceTop40(artist, week) <= ColdActRecentWeeks
			? floor : Math.Max(floor, ColdActGapWeeks);
	}
	// --slate-major-hit-act-gap=W (Big5ChartOpportunityInvestigation.md, "Field hit-act follow-ups"): at an AI Major, an act
	// with a Top 40 in the last ColdActRecentWeeks waits W weeks between programme singles instead of SingleFloor. Big-5 hit
	// acts chart about 4.2 follow-ups a year against history's ~3.0 (chart events); the roster programme picks them every
	// SingleFloor weeks. Other labels, the player and cold acts keep their gaps. Off (0): SingleGapWeeks exactly.
	public const string MajorHitActGapSwitch = "--slate-major-hit-act-gap=";
	public static int MajorHitActGapWeeks { get; private set; }
	internal static void SetMajorHitActGapForChecks(int weeks) => MajorHitActGapWeeks = weeks;
	public const string BreakoutPlanningSwitch = "--slate-breakout-planning";
	public static bool BreakoutPlanningEnabled { get; private set; }
	// --slate-going-concern-reserve: a work-budget MidTier tests its slate reservations against a going-concern reserve.
	// Overhead, the negative-flow hold, plant payables and programme holds stay; the tax-and-service hold is replaced by
	// the tax that falls due within the reservation lead (two month-ends). wbg-v2: surviving MidTiers were refused $2.5k
	// singles holding a median $87k, behind accrued tax due the next March/June and two months of variable selling costs.
	public const string GoingConcernReserveSwitch = "--slate-going-concern-reserve";
	public const int GoingConcernTaxMonths = 2;
	public static bool GoingConcernReserveEnabled { get; private set; }
	internal static void SetGoingConcernReserveForChecks(bool value) => GoingConcernReserveEnabled = value;
	// --slate-going-concern-reserve-all-tiers (ProgrammeFundingRelief): every work-budget label, not only MidTiers.
	internal static bool UsesGoingConcernReserve(AILabel label) => GoingConcernReserveEnabled && UsesWorkBudget(label) &&
		(label.tier == LabelTier.MidTier || ProgrammeFundingRelief.AllTiers);
	// --slate-work-budget=S: a non-Major label's planned intentions are its whole work budget, S singles a month per unit of
	// releasesPerMonth (LPs keep .33). Preparation and issue take no further dated draws, so planned work is lost only to
	// cash, material, economics or the window. A Struggling label keeps its slots and halves its campaign spend instead
	// (LabelReleaseProgrammeImplementation.md, "Preparation headroom"). A probe sized to pre-slate output, not a sourced rate.
	public const string WorkBudgetSwitch = "--slate-work-budget=";
	public static float WorkBudgetSingles { get; private set; }
	// --slate-work-budget-midtier=SM: MidTiers take SM in place of S; the smaller tiers keep S (wbg-v1: at one S the small
	// tiers added nine singles in ten and cut r by .11 while MidTiers stayed below their pre-slate output).
	public const string WorkBudgetMidTierSwitch = "--slate-work-budget-midtier=";
	public static float WorkBudgetMidTierSingles { get; private set; }
	// --slate-work-budget-named-independents=SN: the 1960-61 Top 10 Independents (Imperial, Liberty, Monument) take SN in
	// place of their tier's S, whatever tier they later hold. Their programme slots, not their rosters, bound their singles
	// (two-seed mt25 trace: ~6 a year each, acts passed over for slots). A probe, not a sourced catalogue rate.
	public const string WorkBudgetNamedIndependentSwitch = "--slate-work-budget-named-independents=";
	public static float WorkBudgetNamedIndependentSingles { get; private set; }
	private static readonly string[] NamedIndependents = { "Imperial", "Liberty", "Monument" };
	internal static bool IsNamedIndependent(AILabel label) => label.isHistorical && label.labelName != null &&
		NamedIndependents.Any(n => label.labelName == n || label.labelName.StartsWith(n + " ", StringComparison.Ordinal));
	internal static void SetWorkBudgetForChecks(float value, float midTier = 0f, float namedIndependents = 0f) {
		WorkBudgetSingles = value; WorkBudgetMidTierSingles = midTier; WorkBudgetNamedIndependentSingles = namedIndependents;
	}
	internal static float WorkBudgetFor(AILabel label) =>
		WorkBudgetNamedIndependentSingles > 0 && IsNamedIndependent(label) ? WorkBudgetNamedIndependentSingles :
		label.tier == LabelTier.MidTier && WorkBudgetMidTierSingles > 0 ? WorkBudgetMidTierSingles : WorkBudgetSingles;
	internal static bool UsesWorkBudget(AILabel label) => WorkBudgetSingles > 0 && label.tier != LabelTier.Major && !label.isPlayerOwned;
	internal static float SlotStatusFactor(AILabel label) =>
		UsesWorkBudget(label) && (label.status == LabelStatus.Struggling || MidTierDistressCuts.InDistress(label)) ? 1f : StatusFactor(label.status);
	internal static float CampaignStatusFactor(AILabel label) =>
		UsesWorkBudget(label) && (label.status == LabelStatus.Struggling || MidTierDistressCuts.InDistress(label)) ? StatusFactor(LabelStatus.Struggling) : 1f;
	// --slate-preparation-headroom=H: a non-Major label's weekly preparation draw runs at H x its planning rate. Planning,
	// preparation and issue otherwise share one rate, so work that misses a preparation draw queues at utilization one
	// and expires at the horizon (LabelReleaseProgrammeImplementation.md, "Why the control's field repeat acts collapse").
	// A probe, not a sourced rate. At 1 the rate passes through unchanged.
	public const string PreparationHeadroomSwitch = "--slate-preparation-headroom=";
	public static float PreparationHeadroom { get; private set; } = 1f;
	internal static void SetPreparationHeadroomForChecks(float value) => PreparationHeadroom = value;
	internal static float PreparationRate(AILabel label, float planningRate) =>
		PreparationHeadroom == 1f || label.tier == LabelTier.Major ? planningRate : planningRate * PreparationHeadroom;
	// --hit-follow-up-finance: a non-Major label's act with a recent Top 40 gets dedicated single work, and a cash-short
	// follow-up may factor the label's wholesale receivables at the player's terms. A scenario, not a sourced rate.
	public const string HitFollowUpFinanceSwitch = "--hit-follow-up-finance";
	public const string HitFollowUpSinglesSwitch = "--hit-follow-up-finance-singles=";
	public static bool HitFollowUpFinanceEnabled { get; private set; }
	public static float HitFollowUpSinglesPerYear { get; private set; } = 2f;
	// --hit-follow-up-factoring: the funding half of --hit-follow-up-finance alone -- a cash-short release by a non-Major
	// label's act with a recent Top 40 may factor the label's receivables -- with no extra single work, so it runs beside
	// --slate-breakout-planning. A label with a hit borrowed against what it was owed to press the next one.
	public const string HitFollowUpFactoringSwitch = "--hit-follow-up-factoring";
	public static bool HitFollowUpFactoringEnabled { get; private set; }
	internal static void SetHitFollowUpFactoringForChecks(bool value) => HitFollowUpFactoringEnabled = value;
	internal static void SetHitFollowUpFinanceForChecks(bool value, float singlesPerYear = 2f) {
		HitFollowUpFinanceEnabled = value; HitFollowUpSinglesPerYear = singlesPerYear;
	}
	// The player's factoring terms (PlayerDesk.FactorRate): 70-85 cents on the dollar by the house's reliability.
	internal static float FactorRate(float? houseReliability) => Math.Clamp(0.70f + 0.15f * (houseReliability ?? 0.5f), 0.70f, 0.85f);
	private static float Read(string[] args, string prefix, float fallback, float min, float max) {
		string value = args.SingleOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal));
		if (value == null) return fallback;
		if (!float.TryParse(value[prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
			!float.IsFinite(x) || x < min || x > max || (prefix == "--slate-single-floor=" || prefix == ColdActGapSwitch || prefix == LpAssembly.GreatestHitsSwitch || prefix == LpAssembly.PackageGapSwitch) && x != MathF.Truncate(x))
			throw new ArgumentException($"{prefix} requires a value between {min} and {max}.");
		return x;
	}
	internal static double Roll(string label, string act, string slot, int week, uint domain) =>
		PhiloxCounterRandom.Unit(SimulationSeedBootstrap.RequestedSeed ?? 0UL,
			$"release-programme-v1|{label}|{act}|{slot}", "programme", week, domain);
	// Stochastic rounding of dated work slots, never a saved bank of unused opportunities.
	internal static int Slots(float weeklyRate, double roll) => (int)MathF.Floor(Math.Max(0, weeklyRate)) +
		(roll < weeklyRate - MathF.Floor(weeklyRate) ? 1 : 0);
	internal static float StatusFactor(LabelStatus status) => status switch {
		LabelStatus.Bankrupt or LabelStatus.Defunct or LabelStatus.Acquired => 0,
		LabelStatus.Dying => .3f, LabelStatus.Struggling => .5f, LabelStatus.Rising => 1.2f, _ => 1
	};
	internal static (float Singles, float Albums) MonthlyCapacity(AILabel label) {
		// RCA's 2-3 weekly singles is a head scenario only. Other tiers retain their own envelope pending evidence.
		var tier = label.tier == LabelTier.Major ? (MajorSinglesPerMonth, MajorAlbumsPerMonth) :
			(label.releasesPerMonth * (UsesWorkBudget(label) ? WorkBudgetFor(label) : .67f), label.releasesPerMonth * .33f);
		float singles = UsesActCadence(label) ? ReleaseEligibleActs(label) * (52f / 12f) / ActCadenceWeeks : tier.Item1;
		// --earned-head-capacity: a non-Major's singles capacity rises with its own recent Hot 100 records. Off: identity.
		singles = EarnedHeadCapacity.Singles(label, singles, MajorSinglesPerMonth);
		return (singles, LpCapacityScreen.AlbumRate(label, tier.Item2));
	}
	// --programme-act-cadence=W: an AI label plans one single per release-eligible signed act every W weeks, whatever its
	// tier. Volume then follows roster depth; cash, promotion, material and spacing decide what is issued. LPs keep their
	// envelope. Firm catalog counts (LabelReleaseProgrammeImplementation.md) are a benchmark, never an input. A probe.
	public const string ActCadenceSwitch = "--programme-act-cadence=";
	public static float ActCadenceWeeks { get; private set; }
	internal static void SetActCadenceForChecks(float weeks) => ActCadenceWeeks = weeks;
	internal static bool UsesActCadence(AILabel label) => ActCadenceWeeks > 0 && !label.isPlayerOwned;
	internal static int ReleaseEligibleActs(AILabel label) =>
		label.roster?.Count(GenreSupplyService.IsEligibleExistingArtistForEnabledRelease) ?? 0;
	internal static bool IsOpen(ReleaseSlateItem item) => item.State is not (ReleaseSlateState.Issued or ReleaseSlateState.Cancelled);
	// An idle session still needs a later issue week. Rights end before the expiry week's release pass.
	internal static bool CanRescueSingle(ReleaseSlateItem item, int week, int expires, bool mastersOnly = false) =>
		item.Format == ReleaseFormat.Single && item.DueWeek >= expires &&
		(!mastersOnly || (item.PreparedRecord != null && EarliestIssueWeek(item) <= week)) &&
		week + (item.PreparedRecord == null ? 1 : 0) < expires;
	internal static bool CanUseIdleSlot(ReleaseSlateItem item, int week) =>
		IsOpen(item) && item.State != ReleaseSlateState.AwaitingDelivery && item.IntendedWeek > week && item.DueWeek > week &&
		!(item.State == ReleaseSlateState.Postponed && item.LastReviewWeek == week);
	internal static int EarliestIssueWeek(ReleaseSlateItem item) => item.PreparedWeek is int prepared
		? prepared == item.ProposedWeek && prepared == item.IntendedWeek ? prepared : prepared + 1
		: item.ReadyWeek; // Older saves did not record the actual session week.
	internal static string LabelIdentity(AILabel label) => FormattableString.Invariant(
		$"{label.labelName}|{label.founderName}|{label.foundedYear}|{label.homeCityId}|{label.isHistorical}|{label.archetype}|{label.budgetLevel:R}|{label.productionQuality:R}|{label.marketingPower:R}");
	internal static void SetForChecks(bool allocation, bool capacity) { AllocationEnabled = allocation; CapacityEnabled = capacity; }
	internal static void SetMaterialSearchForChecks(bool value) => MaterialSearchEnabled = value;
	internal static void SetProjectJudgementForChecks(bool value) => ProjectJudgementEnabled = value;
	internal static void SetLpAssemblyForChecks(bool value) => LpAssemblyEnabled = value;
}

public enum ReleaseSlateState { Proposed, InPreparation, Ready, Scheduled, Postponed, Issued, Cancelled, AwaitingDelivery }
public sealed class ReleaseSlateItem {
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ActProjectBrief GenreBrief;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool WritingReminderAttempted;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool WritingReminderMaterialReviewed;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ProgrammeProjectReview ProjectReview;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ProgrammeMaterialSearch MaterialSearch;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public LpAssemblyPlan LpAssembly;
	public string Id, LabelId, ArtistId, Source, Evidence, Reason, RecordId;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public string AdvanceIssueId;
	public ReleaseFormat Format;
	public ReleaseSlateState State;
	public GameDate IntendedDate, ActualDate;
	public int ProposedWeek, IntendedWeek, DueWeek, ReadyWeek, LastReviewWeek, ActualWeek, ContractSequence;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? PreparedWeek;
	public float ReservedProduction, ReservedMarketing, ReservedPressing, Score;
	public Record PreparedRecord;
	public bool PreparedRetainedIdentity;
	public float PaidProduction;
	public bool MissedFollowUp;
}
public sealed class ProgrammeClock {
	public string Identity; public int SingleWeek, AlbumWeek;
	// A normal win also consumes the opportunity, even if the project later fails.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool SingleOpportunityUsed;
	// Scope protection to this label and signing, even if a transfer occurs between weekly cleanups.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public string ProtectedLabel;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int ProtectedSequence;

	internal bool ProtectOrRecordLoss(string label, int sequence) {
		if (ProtectedLabel == label && ProtectedSequence == sequence) return true;
		ProtectedLabel = label;
		ProtectedSequence = sequence;
		return false;
	}

	internal void RecordSingleChoice() {
		SingleOpportunityUsed = true;
		ProtectedLabel = null;
		ProtectedSequence = 0;
	}
	// LP assembly: the act's last greatest-hits package (seeded for opening acts); absent otherwise.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? PackageWeek;
}
public sealed class ProgrammeCampaign {
	public string LabelId, RecordId;
	public int Week;
	public float Spend, Share;
}
/// <summary>
/// The slate, saved exactly as a plain list. Every mutation through this type bumps <see cref="Version"/>; anything but
/// an append also bumps <see cref="StructuralVersion"/>. <see cref="ReleaseProgrammeState"/>'s per-label and per-artist
/// index uses them to append new items, or to rebuild after any other change.
/// </summary>
public sealed class SlateItemList : List<ReleaseSlateItem> {
	internal int Version, StructuralVersion;
	private void Structural() { Version++; StructuralVersion++; }
	/// <summary>Call after changing an item's ArtistId or LabelId in place, so the index is rebuilt.</summary>
	internal void Touch() => Structural();
	public new ReleaseSlateItem this[int index] { get => base[index]; set { Structural(); base[index] = value; } }
	public new void Add(ReleaseSlateItem item) { Version++; base.Add(item); }
	public new void AddRange(IEnumerable<ReleaseSlateItem> items) { Structural(); base.AddRange(items); }
	public new void Insert(int index, ReleaseSlateItem item) { Structural(); base.Insert(index, item); }
	public new bool Remove(ReleaseSlateItem item) { Structural(); return base.Remove(item); }
	public new void RemoveAt(int index) { Structural(); base.RemoveAt(index); }
	public new void RemoveRange(int index, int count) { Structural(); base.RemoveRange(index, count); }
	public new int RemoveAll(Predicate<ReleaseSlateItem> match) { Structural(); return base.RemoveAll(match); }
	public new void Clear() { Structural(); base.Clear(); }
}

/// <summary>Campaign bookings, saved exactly as a plain list; versioned like <see cref="SlateItemList"/> for the index.</summary>
public sealed class ProgrammeCampaignList : List<ProgrammeCampaign> {
	internal int Version, StructuralVersion;
	private void Structural() { Version++; StructuralVersion++; }
	public new ProgrammeCampaign this[int index] { get => base[index]; set { Structural(); base[index] = value; } }
	public new void Add(ProgrammeCampaign item) { Version++; base.Add(item); }
	public new void AddRange(IEnumerable<ProgrammeCampaign> items) { Structural(); base.AddRange(items); }
	public new void Insert(int index, ProgrammeCampaign item) { Structural(); base.Insert(index, item); }
	public new bool Remove(ProgrammeCampaign item) { Structural(); return base.Remove(item); }
	public new void RemoveAt(int index) { Structural(); base.RemoveAt(index); }
	public new void RemoveRange(int index, int count) { Structural(); base.RemoveRange(index, count); }
	public new int RemoveAll(Predicate<ProgrammeCampaign> match) { Structural(); return base.RemoveAll(match); }
	public new void Clear() { Structural(); base.Clear(); }
}

public sealed class ReleaseProgrammeState {
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, ArtistDevelopmentPlan> Development;
	public bool CampaignsInitialized;
	public SlateItemList Items = new();

	// Runtime index, never saved. Items keep their global order within each label's and each artist's list, so a filter
	// or Sum over them visits the same items in the same order as the same filter over Items (byte-identical
	// arithmetic). An item's LabelId is fixed at creation. Its ArtistId changes only in breakout planning, which calls
	// Items.Touch(). Appends since the last read are added to the end; any other change (or a mutation through a
	// List<T> reference, caught by the count check) rebuilds everything.
	private Dictionary<string, List<ReleaseSlateItem>> itemsByLabel, itemsByArtist;
	// A brief or a supplier can be assigned after an item enters the slate. Index
	// those assignments once, then check the mutable booking state at read time.
	private readonly Dictionary<Genre, List<ReleaseSlateItem>> itemsByGenre = new();
	private readonly Dictionary<string, List<ReleaseSlateItem>> itemsBySupplier = new(StringComparer.Ordinal);
	private SlateItemList indexedItems;
	private int indexedVersion, indexedStructuralVersion, indexedCount;
	private const string NullKey = "\0null";
	private void EnsureIndex() {
		if (itemsByLabel != null && ReferenceEquals(indexedItems, Items) && indexedVersion == Items.Version && indexedCount == Items.Count) return;
		int start = 0;
		if (itemsByLabel != null && ReferenceEquals(indexedItems, Items) && indexedStructuralVersion == Items.StructuralVersion &&
			Items.Count - indexedCount == Items.Version - indexedVersion && Items.Count > indexedCount) start = indexedCount;
		else {
			itemsByLabel ??= new Dictionary<string, List<ReleaseSlateItem>>(StringComparer.Ordinal);
			itemsByArtist ??= new Dictionary<string, List<ReleaseSlateItem>>(StringComparer.Ordinal);
			itemsByLabel.Clear(); itemsByArtist.Clear();
			itemsByGenre.Clear(); itemsBySupplier.Clear();
		}
		for (int i = start; i < Items.Count; i++) {
			var item = Items[i];
			Bucket(itemsByLabel, item.LabelId).Add(item);
			Bucket(itemsByArtist, item.ArtistId).Add(item);
			if (item.GenreBrief != null) IndexBrief(item);
			if (item.MaterialSearch is { Professional: true, State: ProgrammeMaterialState.Pending } search)
				Bucket(itemsBySupplier, search.SupplierId).Add(item);
		}
		indexedItems = Items; indexedVersion = Items.Version; indexedStructuralVersion = Items.StructuralVersion; indexedCount = Items.Count;
	}
	private static List<ReleaseSlateItem> Bucket(Dictionary<string, List<ReleaseSlateItem>> index, string key) {
		key ??= NullKey;
		if (!index.TryGetValue(key, out var list)) index[key] = list = new List<ReleaseSlateItem>();
		return list;
	}
	internal IReadOnlyList<ReleaseSlateItem> ItemsForLabel(string labelId) {
		EnsureIndex();
		return itemsByLabel.TryGetValue(labelId ?? NullKey, out var found) ? found : Array.Empty<ReleaseSlateItem>();
	}
	internal IReadOnlyList<ReleaseSlateItem> ItemsForArtist(string artistId) {
		EnsureIndex();
		return itemsByArtist.TryGetValue(artistId ?? NullKey, out var found) ? found : Array.Empty<ReleaseSlateItem>();
	}
	private void IndexBrief(ReleaseSlateItem item) {
		Genre genre = item.GenreBrief.genre;
		if (!itemsByGenre.TryGetValue(genre, out var group)) itemsByGenre.Add(genre, group = new());
		group.Add(item);
	}
	// New and unindexed items will be picked up by EnsureIndex. Reassignment
	// clears the brief and calls Items.Touch(), invalidating all four indexes.
	private bool AlreadyIndexed(ReleaseSlateItem item) =>
		ReferenceEquals(indexedItems, Items) && indexedStructuralVersion == Items.StructuralVersion &&
		itemsByLabel.TryGetValue(item.LabelId ?? NullKey, out var group) && group.Contains(item);
	internal void BriefAssigned(ReleaseSlateItem item) {
		if (AlreadyIndexed(item)) IndexBrief(item);
	}
	internal void SupplierAssigned(ReleaseSlateItem item) {
		if (AlreadyIndexed(item)) Bucket(itemsBySupplier, item.MaterialSearch.SupplierId).Add(item);
	}
	internal bool SupplierPending(string supplier) {
		EnsureIndex();
		if (itemsBySupplier.TryGetValue(supplier ?? NullKey, out var group))
			foreach (var item in group)
				if (item.MaterialSearch is { Professional: true, State: ProgrammeMaterialState.Pending } search &&
					search.SupplierId == supplier) return true;
		return false;
	}
	internal bool BelowGenreFloor(Genre genre, int year, int booked) {
		EnsureIndex();
		if (itemsByGenre.TryGetValue(genre, out var group))
			foreach (var item in group)
				if (item.GenreBrief?.year == year && item.PreparedRecord == null && item.PreparedWeek == null &&
					LabelReleaseProgramme.IsOpen(item) && ++booked >= 3) return false;
		return booked < 3;
	}
	public Dictionary<string, ProgrammeClock> Clocks = new(StringComparer.Ordinal);
	public ProgrammeCampaignList Campaigns = new();
	// Runtime index over Campaigns, never saved; same contract as the slate index above. Each label's list keeps the
	// global order, so a filter or Sum over it matches the same filter over Campaigns. A campaign's LabelId and
	// RecordId are fixed at creation (a transfer removes and re-adds). The record map holds the first booking in list
	// order, as FirstOrDefault did.
	private Dictionary<string, List<ProgrammeCampaign>> campaignsByLabel;
	private Dictionary<string, ProgrammeCampaign> campaignByRecord;
	private ProgrammeCampaignList indexedCampaigns;
	private int campaignVersion, campaignStructuralVersion, campaignCount;
	private void EnsureCampaignIndex() {
		if (campaignsByLabel != null && ReferenceEquals(indexedCampaigns, Campaigns) && campaignVersion == Campaigns.Version && campaignCount == Campaigns.Count) return;
		int start = 0;
		if (campaignsByLabel != null && ReferenceEquals(indexedCampaigns, Campaigns) && campaignStructuralVersion == Campaigns.StructuralVersion &&
			Campaigns.Count - campaignCount == Campaigns.Version - campaignVersion && Campaigns.Count > campaignCount) start = campaignCount;
		else {
			campaignsByLabel ??= new Dictionary<string, List<ProgrammeCampaign>>(StringComparer.Ordinal);
			campaignByRecord ??= new Dictionary<string, ProgrammeCampaign>(StringComparer.Ordinal);
			campaignsByLabel.Clear(); campaignByRecord.Clear();
		}
		for (int i = start; i < Campaigns.Count; i++) {
			var campaign = Campaigns[i];
			string label = campaign.LabelId ?? NullKey;
			if (!campaignsByLabel.TryGetValue(label, out var list)) campaignsByLabel[label] = list = new List<ProgrammeCampaign>();
			list.Add(campaign);
			campaignByRecord.TryAdd(campaign.RecordId ?? NullKey, campaign);
		}
		indexedCampaigns = Campaigns; campaignVersion = Campaigns.Version; campaignStructuralVersion = Campaigns.StructuralVersion; campaignCount = Campaigns.Count;
	}
	internal IReadOnlyList<ProgrammeCampaign> CampaignsForLabel(string labelId) {
		EnsureCampaignIndex();
		return campaignsByLabel.TryGetValue(labelId ?? NullKey, out var found) ? found : Array.Empty<ProgrammeCampaign>();
	}
	internal ProgrammeCampaign CampaignForRecord(string recordId) {
		EnsureCampaignIndex();
		return campaignByRecord.TryGetValue(recordId ?? NullKey, out var found) ? found : null;
	}
	public Dictionary<string, int> PlannedThrough = new(StringComparer.Ordinal);
	public Dictionary<string, string> LabelIdentities = new(StringComparer.Ordinal);
	// LP assembly only; null otherwise so earlier programme worlds keep their exact shape.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, LpMasterControl> MasterControl;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<ShelvedMaster> Shelf;
	// Pre-1960 discography sides as masters, by act; non-null once seeded (empty when no act has a history).
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, List<AlbumTrack>> OpeningMasters;
}

/// <summary>A work-budget label's slate reservation refused for cash, with the commitment reserve split into its parts.</summary>
public sealed class ProgrammeCashShortfall {
	public int Week;
	public string LabelId, Tier, Status, SlotId, ArtistId;
	public ReleaseFormat Format;
	public float Cash, Overhead, NegativeFlowHold, PlantPayables, TaxAndService, OtherProgrammeHolds, Production, Marketing, Pressing,
		Receivables, Factored, TaxPayable, UnprovidedTax, CommercialHold;
}

public sealed class ProgrammeResourceTelemetry {
	public int Week, Year, Attempts, Successes, OpenItems, DueFollowUps, UnplannedFollowUps;
	public string LabelId, Tier;
	public float CashReserved, PromotionPool, PromotionBooked, PromotionCommittedPeak, SingleWeeklyRate, AlbumWeeklyRate;
	// Observed after the existing weekly work. Eligibility excludes terminal acts,
	// but does not call the clock/material/spacing gates or create new slate work.
	public int RosterActs, ReleaseEligibleActs;
	public bool ProgrammeCapacityActive;
	public float NominalSingleMonthlyCapacity, NominalAlbumMonthlyCapacity, StaffCoverage, SlotStatusFactor, SeasonalAvailability;
}
