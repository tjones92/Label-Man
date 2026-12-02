using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --organic-sales-clock: a single's "is it still climbing" signals read the units its followers did not buy.
/// <para>
/// Followers buy a release on sight, front-loaded 50/30/20 over its first three clearing weeks (MediaFollowerDemand),
/// and the dealers stock their advance orders. The record's momentum (week-on-week unit change, a 0.8-1.5x demand
/// multiplier), its sales-peak clock (post-peak decay, radio fatigue, station drops, uncharted exposure, faller depth)
/// and its sales-support ratio all read total units, so a followed act's release-week buying set week 1 as the peak
/// and the fans' falling schedule read as a dying record: momentum turned negative and the post-peak decay started
/// in week 3 while word of mouth was still building. In the 2026-12-01 group-fandom A/B (ogf104), opening star
/// groups' charted singles peaked in launch week 77% of the time with large books and 51% with smaller ones, and
/// reached the Top 10 at 13.5% against 28%. With this switch the three signals read organic units (total less
/// the regions' settled follower units). Sales, charts, stock and the follower books are unchanged. Off: every
/// read is the total, as before.
/// </para>
/// </summary>
public static class OrganicSalesClock {
	public const string Switch = "--organic-sales-clock";
	private static bool configured;
	public static bool Enabled { get; private set; }

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		Enabled = args.Contains(Switch) && !args.Contains("--no-organic-sales-clock");
		configured = true;
	}

	internal static void SetForChecks(bool enabled) { configured = true; Enabled = enabled; }

	/// <summary>This week's units the act's followers did not buy, summed over the regions that settled this week.</summary>
	internal static int Organic(int totalSales, float followerUnits) =>
		Math.Max(0, totalSales - (int)Math.Round(Math.Max(0f, followerUnits)));
}
