using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Name-recognition floor (SimTools/StationTrackRecordDesign.md, "Name-recognition floor"). People who know an act they
/// have been hearing lately will try its new single on the name, so their response to a weak song does not fall to a
/// stranger's. Each region remembers how much of the act it has heard on the radio (the act's singles' regional
/// rotation, decaying with <see cref="HalfLifeWeeks"/>). At launch a single captures, per region, a floor:
/// <c>max x currency x (.5 + .5 x continuity)</c>, as a share of the connected response, where currency is
/// <c>1 - 0.5^(heard / HeardHalf)</c>. The floor applies to the act's knows-only and likes rungs, only for draws below the
/// connection threshold, so a connected record sells exactly as before and strangers and fans are unchanged.
/// Opt-in through <see cref="Switch"/>; held by people (what a region heard), not by chart dates.
/// </summary>
internal static class NameRecognitionFloor {
	internal const string Switch = "--name-recognition-floor";
	internal const double DefaultMax = .5;
	internal const double HalfLifeWeeks = 13;
	internal const double DefaultHeardHalf = 1.5;
	internal static bool Enabled { get; private set; }
	/// <summary>--heard-knows[=L]: a region learns an act's name from its radio rotation. Each week a share
	/// <c>1 - exp(-L x rotation)</c> of the people who do not know the name learn it; the share fades with
	/// <see cref="KnowsHalfLifeWeeks"/>, the recognition stock's rate. The ledger's Knows rung reads the larger of this and
	/// the milestone recognition.</summary>
	internal const string HeardKnowsSwitch = "--heard-knows";
	internal const double DefaultLearnRate = .4;
	internal const double KnowsHalfLifeWeeks = 277;
	internal static bool HeardKnows { get; private set; }
	internal static double LearnRate { get; private set; }
	/// <summary>Whether regions keep a heard memory at all.</summary>
	internal static bool Tracking => Enabled || HeardKnows;
	internal static double Max { get; private set; }
	internal static double HeardHalf { get; private set; }
	private static int launches;
	private static readonly List<double> currencies = new();

	/// <summary>Audit hook per launch and region: week, record, act, region, heard, currency, continuity, knows share, floor.</summary>
	internal static Action<int, string, string, string, double, double, double, double, double> LaunchSink;

	internal static void Configure(string[] args) {
		var named = args.Where(a => a == Switch || a.StartsWith(Switch + "=", StringComparison.Ordinal)).ToArray();
		if (named.Length > 1) throw new ArgumentException("Name " + Switch + " once.");
		Enabled = named.Length == 1;
		Max = DefaultMax;
		HeardHalf = DefaultHeardHalf;
		launches = 0;
		currencies.Clear();
		var knowsNamed = args.Where(a => a == HeardKnowsSwitch || a.StartsWith(HeardKnowsSwitch + "=", StringComparison.Ordinal)).ToArray();
		if (knowsNamed.Length > 1) throw new ArgumentException("Name " + HeardKnowsSwitch + " once.");
		HeardKnows = knowsNamed.Length == 1;
		LearnRate = DefaultLearnRate;
		if (HeardKnows && knowsNamed[0] != HeardKnowsSwitch) {
			if (!Positive(knowsNamed[0][(HeardKnowsSwitch.Length + 1)..], out double rate) || rate > 10)
				throw new ArgumentException(HeardKnowsSwitch + "=L takes a learning rate in (0, 10].");
			LearnRate = rate;
		}
		if (!Enabled) return;
		if (named[0] != Switch) {
			string[] parts = named[0][(Switch.Length + 1)..].Split(',');
			if (parts.Length > 2 || !Positive(parts[0], out double max) || max > 1
				|| parts.Length == 2 && !Positive(parts[1], out _))
				throw new ArgumentException(Switch + "=MAX[,HEARD_HALF] takes a floor in (0, 1] and a positive heard half-credit.");
			Max = max;
			if (parts.Length == 2 && Positive(parts[1], out double half)) HeardHalf = half;
		}
		if (!FanAttachment.RungResponse)
			throw new ArgumentException(Switch + " requires " + FanAttachment.RungResponseSwitch + ".");
	}

	private static bool Positive(string text, out double value) =>
		double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value) && value > 0;

	private static double Decayed(HeardAirplay heard, int week) =>
		heard.value * Math.Pow(.5, Math.Max(0, week - heard.week) / HalfLifeWeeks);

	/// <summary>Adds one week of a single's regional rotation to the region's memory of the act.</summary>
	internal static void Hear(SimulatedArtist artist, string regionId, int week, float rotation) {
		if (artist == null || regionId == null || week <= 0 || !(rotation > 0f)) return;
		var memory = artist.heardAirplay ??= new Dictionary<string, HeardAirplay>(StringComparer.Ordinal);
		if (!memory.TryGetValue(regionId, out var heard)) memory[regionId] = heard = new HeardAirplay();
		heard.value = Decayed(heard, week) + rotation;
		double known = DecayedKnows(heard, week);
		heard.knows = known + (1 - known) * (1 - Math.Exp(-LearnRate * rotation));
		heard.week = week;
	}

	private static double DecayedKnows(HeardAirplay heard, int week) =>
		heard.knows * Math.Pow(.5, Math.Max(0, week - heard.week) / KnowsHalfLifeWeeks);

	/// <summary>The share of the region that knows the act's name from hearing it; 0 when --heard-knows is off.</summary>
	internal static double HeardKnowsShare(SimulatedArtist artist, string regionId) {
		if (!HeardKnows || artist?.heardAirplay == null || !artist.heardAirplay.TryGetValue(regionId, out var heard)) return 0;
		return DecayedKnows(heard, ChartManager.Instance?.GetCurrentChartWeek() ?? heard.week);
	}

	internal static double Heard(SimulatedArtist artist, string regionId, int week) =>
		artist?.heardAirplay != null && artist.heardAirplay.TryGetValue(regionId, out var heard) ? Decayed(heard, week) : 0;

	internal static double Currency(double heard) => heard > 0 ? 1 - Math.Pow(.5, heard / HeardHalf) : 0;

	/// <summary>The floor a launch captures in one region, as a share of the connected response.</summary>
	internal static double LaunchFloor(SimulatedArtist artist, string recordId, string regionId, double continuity,
		double knowsShare) {
		if (!Enabled) return 0;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		double heard = Heard(artist, regionId, week);
		double currency = Currency(heard);
		double floor = Max * currency * (.5 + .5 * continuity);
		currencies.Add(currency);
		LaunchSink?.Invoke(week, recordId, artist?.artistId, regionId, heard, currency, continuity, knowsShare, floor);
		return floor;
	}

	internal static void NoteLaunch() => launches++;

	internal static void Report() {
		if (HeardKnows) GD.Print(FormattableString.Invariant($"HEARD_KNOWS learnRate={LearnRate:0.###} halfLife={KnowsHalfLifeWeeks}"));
		var sorted = currencies.OrderBy(c => c).ToList();
		double median = sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
		double active = sorted.Count == 0 ? 0 : sorted.Count(c => c > .05) / (double)sorted.Count;
		if (!Enabled) return;
		GD.Print(FormattableString.Invariant(
			$"NAME_RECOGNITION_FLOOR max={Max:0.###} heardHalf={HeardHalf:0.###} launches={launches} regionLaunches={sorted.Count} medianCurrency={median:0.###} currencyAbove05={active:0.###}"));
	}
}

/// <summary>A region's decaying memory of an act's radio rotation (<see cref="NameRecognitionFloor"/>).</summary>
public sealed class HeardAirplay {
	public double value;
	/// <summary>--heard-knows: share of the region that has learned the act's name from its rotation.</summary>
	public double knows;
	public int week;
}
