using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// <c>--opening-rock-pool[=share]</c> (OpeningGenrePoolNotes.md): Rock and Roll's share of the 1960 opening acts, .1764 in
/// the authored table, .135 when the switch is named bare. The freed share goes to the genres whose 1960-61 market share
/// ran short, in proportion to the shortfall. Off, the authored table is used as it stands.
/// The receivers sit inside Rock and Roll's old band, so an act that keeps its genre keeps its roll, and the draw count is
/// unchanged.
/// </summary>
public static class OpeningGenrePool {
	public const string Switch = "--opening-rock-pool";
	public const float DefaultShare = .135f, MinShare = .05f;

	// Market share short of AdjustedHistoricalGenreShareTargets.csv, mean of 1960 and 1961, six 104-week seeds (points).
	private static readonly (Genre Genre, float Short)[] Receivers = {
		(Genre.Jazz, 3.25f), (Genre.Soul, 2.15f), (Genre.Folk, .85f), (Genre.Blues, .60f),
		(Genre.LatinPop, .60f), (Genre.Gospel, .35f), (Genre.Childrens, .35f)
	};

	/// <summary>The requested share, or null when the switch is absent.</summary>
	internal static float? Read(IEnumerable<string> arguments) {
		string[] found = arguments.Where(a => a == Switch || a.StartsWith(Switch + "=", StringComparison.Ordinal)).ToArray();
		if (found.Length == 0) return null;
		if (found.Length > 1) throw new ArgumentException($"Name {Switch} once.");
		if (found[0] == Switch) return DefaultShare;
		return float.TryParse(found[0][(Switch.Length + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out float share) && share >= MinShare
			? share : throw new ArgumentException($"{Switch} takes a share of at least {MinShare}.");
	}

	internal static (float Upper, Genre Genre)[] Apply((float Upper, Genre Genre)[] bands, float? share) {
		if (share == null) return bands;
		int rock = Array.FindIndex(bands, b => b.Genre == Genre.RockAndRoll);
		float lower = rock == 0 ? 0f : bands[rock - 1].Upper, upper = bands[rock].Upper, freed = upper - lower - share.Value;
		if (freed < 0f) throw new ArgumentException($"{Switch} can only lower Rock and Roll's {upper - lower:0.0000}.");
		var result = bands.Take(rock).ToList();
		float edge = lower + share.Value, total = Receivers.Sum(r => r.Short);
		result.Add((edge, Genre.RockAndRoll));
		for (int i = 0; i < Receivers.Length; i++) {
			edge = i == Receivers.Length - 1 ? upper : edge + freed * Receivers[i].Short / total;
			result.Add((edge, Receivers[i].Genre));
		}
		result.AddRange(bands.Skip(rock + 1));
		return result.ToArray();
	}
}
