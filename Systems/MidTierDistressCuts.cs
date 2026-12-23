using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Opt-in <c>--midtier-distress-cuts</c> (SimTools/MidTierClosureResearch.md section 10): what an independent AI MidTier does once
/// a month-end review has called it Struggling or Dying. Without it such a firm keeps its whole payroll, because staffing follows
/// workload alone, while the going-concern reserve refuses its $2k singles, so it stops recording and runs out of money.
/// <list type="bullet">
/// <item>While it also burns cash, each month it lets go up to a quarter of its acts and a quarter of each department, with the
/// existing month's severance. Record-making departments fall only to their workload; the rest to half of it.</item>
/// <item>It signs nobody.</item>
/// <item>It may put its last money into a few singles: up to <see cref="ProtectedSingles"/> in a quarter are tested against the
/// bills already owed instead of the going-concern reserve, and Dying keeps its single slots as Struggling already does.</item>
/// </list>
/// No cash is added and no insolvency rule changes. The fractions are probe values, not sourced rates.
/// </summary>
public static class MidTierDistressCuts {
	public const string Switch = "--midtier-distress-cuts";
	internal const double MonthlyCut = .25, OfficeFloor = .5;
	internal const int RosterFloor = 8, ProtectedSingles = 4, ProtectedWindowWeeks = 13, RecentHitWeeks = 52;
	private static bool configured;
	public static bool Enabled { get; private set; }

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		Enabled = (arguments ?? Array.Empty<string>()).Contains(Switch);
		configured = true;
	}
	internal static void SetEnabledForChecks(bool value) { configured = true; Enabled = value; }

	/// <summary>Judged by the last month-end review. A subsidiary's losses are its parent's to carry.</summary>
	internal static bool InDistress(AILabel label) => Enabled && label != null && !label.isPlayerOwned && !label.IsSubsidiary &&
		label.tier == LabelTier.MidTier && label.status is (LabelStatus.Struggling or LabelStatus.Dying);

	internal static bool Cuts(AILabel label) => InDistress(label) && label.RecentMonthlyCashFlow < 0f;

	/// <summary>The acts to let go this month: worst runs first, never one with a recent hit, a single still finding its level
	/// or a recorded master waiting (<paramref name="spoken"/>), and never below the floor.</summary>
	internal static List<SimulatedArtist> ActsToRelease(AILabel label, int week, Func<SimulatedArtist, bool> spoken) {
		if (!Cuts(label) || label.roster == null) return new();
		int most = Math.Min((int)Math.Ceiling(label.roster.Count * MonthlyCut), label.roster.Count - RosterFloor);
		if (most <= 0) return new();
		return label.roster.Where(a => a != null && a.careerState is not (CareerState.Star or CareerState.Superstar) &&
				HitActCadence.WeeksSinceTop40(a, week) > RecentHitWeeks && !spoken(a))
			.OrderByDescending(a => a.consecutiveFlops).ThenBy(a => a.top40Hits).ThenBy(a => a.artistId, StringComparer.Ordinal)
			.Take(most).ToList();
	}

	private static bool MakesRecords(LabelDepartment d) =>
		d is LabelDepartment.ArtistRepertoire or LabelDepartment.Production or LabelDepartment.PromotionPublicity;

	/// <summary>Employees to let go from one department this month, in the existing quarter-role steps or finer.</summary>
	internal static double StaffToRelease(LabelDepartmentState d) {
		double floor = d.requiredEmployees * (MakesRecords(d.department) ? 1 : OfficeFloor);
		return Math.Max(0, Math.Min(d.employees - floor, Math.Max(.25, d.employees * MonthlyCut)));
	}

	internal static bool ProtectsSingle(AILabel label, int recentReleases) => InDistress(label) && recentReleases < ProtectedSingles;
}
