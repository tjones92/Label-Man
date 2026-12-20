using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Station track record (SimTools/StationTrackRecordDesign.md): a regional station adds a new single
/// by an act it has recently rotated, on its own tier-weighted airplay credit, holds it for a few weeks,
/// then lets its own ranked sales decide. Opt-in through <see cref="Switch"/>.</summary>
internal static class StationTrackRecord {
	internal const string Switch = "--station-track-record";
	internal const double HalfLifeWeeks = 26;
	internal const double MinCredit = 2.0;
	internal const double HalfCredit = 3.0;
	internal const int Slots = 2;
	internal const int HoldWeeks = 3;
	internal const int MaxAddAge = 2;
	// Station runtime state per record: a week >= 0 is the add (hold start); these mark other outcomes.
	internal const int Declined = -1;
	internal const int BlockedBeforeArrival = -2;
	private const uint AddDecision = 0x54524143U; // "TRAC"

	internal static bool Enabled { get; private set; }
	private static int adds, held, graduated, dropped;
	private static readonly List<double> addCredits = new();

	/// <summary>Audit hook, one call per add when its hold ends (or it loses the seat first):
	/// station, week added, record, act, credit, add age, outcome, end week, score, cutoff.</summary>
	internal static Action<RadioStation, int, string, string, double, int, string, int, float, float> OutcomeSink;

	internal static void Configure(string[] args) {
		Enabled = args.Contains(Switch) || args.Contains("--act-expectations") || args.Contains("--act-collaborators") || args.Contains("--act-history");
		adds = held = graduated = dropped = 0;
		addCredits.Clear();
		openAdds.Clear();
	}

	internal static double AddProbability(double credit) =>
		credit < MinCredit ? 0d : 1d - Math.Pow(.5, credit / HalfCredit);

	internal static bool Draw(string stationId, string recordId, double credit) =>
		PhiloxCounterRandom.Unit(BandLife.WorldSeed, recordId, stationId, 0, AddDecision) < AddProbability(credit);

	// Audit bookkeeping only (not saved): credit and release age at each open add, by station and record.
	private static readonly Dictionary<(string, string), (double Credit, int Age)> openAdds = new();

	internal static void NoteAdd(string stationId, string recordId, double credit, int age) {
		adds++; addCredits.Add(credit);
		openAdds[(stationId, recordId)] = (credit, age);
	}
	internal static (double Credit, int Age) NoteOutcome(string stationId, string recordId, string outcome) {
		openAdds.Remove((stationId, recordId), out var add);
		if (outcome != "lost-in-hold") {
			held++;
			if (outcome == "graduated") graduated++;
			else dropped++;
		}
		return add;
	}

	internal static void Report() {
		if (!Enabled) return;
		var sorted = addCredits.OrderBy(c => c).ToList();
		double median = sorted.Count == 0 ? 0 : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2]
			: (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
		GD.Print(FormattableString.Invariant(
			$"STATION_TRACK_RECORD adds={adds} held={held} graduated={graduated} dropped={dropped} medianCredit={median:0.###}"));
	}
}
