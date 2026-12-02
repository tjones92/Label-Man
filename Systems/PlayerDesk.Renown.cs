using System;
using System.Collections.Generic;
using System.Linq;

internal enum RenownMilestone { ChartDebut = 1, RegionalBreakout = 2, Top40 = 4, Top10 = 7, NumberOne = 12 }

public sealed record ReleaseRenownCredit(string Title, int Points);

internal readonly record struct RenownStanding(int Points, string Title, int? NextThreshold, ReleaseRenownCredit StrongestCredit);

public partial class PlayerDesk {
	private static readonly (int Threshold, string Title)[] RenownRanks = {
		(0, "Unknown"), (1, "Getting Noticed"), (4, "One to Watch"),
		(12, "Established Name"), (25, "National Name"), (50, "Industry Fixture")
	};
	private readonly Dictionary<string, ReleaseRenownCredit> renownCredits = new(StringComparer.Ordinal);

	internal static string RenownMilestoneName(int points) => (RenownMilestone)points switch {
		RenownMilestone.ChartDebut => "Chart debut",
		RenownMilestone.RegionalBreakout => "Regional breakout",
		RenownMilestone.Top40 => "Top 40",
		RenownMilestone.Top10 => "Top 10",
		RenownMilestone.NumberOne => "No. 1",
		_ => ""
	};

	internal RenownStanding ReadRenown() {
		var credits = CaptureRenown();
		int points = credits.Values.Sum(credit => credit.Points);
		int rank = RenownRank(points);
		int? next = rank + 1 < RenownRanks.Length ? RenownRanks[rank + 1].Threshold : null;
		var strongest = credits.Values.OrderByDescending(credit => credit.Points)
			.ThenBy(credit => credit.Title, StringComparer.Ordinal).FirstOrDefault();
		return new RenownStanding(points, RenownRanks[rank].Title, next, strongest);
	}

	private static int RenownRank(int points) => Array.FindLastIndex(RenownRanks, rank => rank.Threshold <= points);

	private float RenownCredibilityBonus() => Math.Min(0.10f, 0.002f * CaptureRenown().Values.Sum(credit => credit.Points));

	private static void CreditRenown(Dictionary<string, ReleaseRenownCredit> credits, RecordRuntimeData record) {
		if (record?.baseRecord?.recordId is not { Length: > 0 } id) return;
		int points = record.peakPosition switch {
			1 => (int)RenownMilestone.NumberOne,
			>= 2 and <= 10 => (int)RenownMilestone.Top10,
			>= 11 and <= 40 => (int)RenownMilestone.Top40,
			_ when record.regionalData?.Values.Any(region => region != null &&
				region.breakoutStage >= RegionalBreakoutStage.RegionalBreakout) == true => (int)RenownMilestone.RegionalBreakout,
			> 40 => (int)RenownMilestone.ChartDebut,
			_ => 0
		};
		if (points > (credits.GetValueOrDefault(id)?.Points ?? 0))
			credits[id] = new ReleaseRenownCredit(record.baseRecord.title, points);
	}

	private void UpdateRenown() {
		int priorRank = RenownRank(renownCredits.Values.Sum(credit => credit.Points));
		CollectRenown(renownCredits);
		int rank = RenownRank(renownCredits.Values.Sum(credit => credit.Points));
		if (rank > priorRank) Note($"Word's getting around. Your trade standing is now {RenownRanks[rank].Title}.");
	}

	private void CollectRenown(Dictionary<string, ReleaseRenownCredit> credits) {
		if (Label == null || ChartManager.Instance == null) return;
		foreach (var record in ChartManager.Instance.GetRecordsForLabel(Label.labelId)) CreditRenown(credits, record);
	}

	// Read contemporary evidence as well, so a save predating this ledger can pick up its existing catalogue.
	private Dictionary<string, ReleaseRenownCredit> CaptureRenown() {
		var credits = new Dictionary<string, ReleaseRenownCredit>(renownCredits, StringComparer.Ordinal);
		CollectRenown(credits);
		return credits;
	}

	private void RestoreRenown(Dictionary<string, ReleaseRenownCredit> credits) {
		renownCredits.Clear();
		if (credits == null) return;
		foreach (var (id, credit) in credits)
			if (!string.IsNullOrWhiteSpace(id) && credit != null && Enum.IsDefined((RenownMilestone)credit.Points))
				renownCredits[id] = credit;
	}
}
