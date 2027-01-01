using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Which real town each reporting station sits in (SimTools/RegionalSceneDirective.md §7, 4d). A region's reporter slots
/// are shared among its towns by how many AM stations each had in 1960, every town keeping at least one, and the specialist
/// formats go to the towns that had the audience for them. Deterministic, no draws: the shared station stream
/// (wattage, payola, clear channel) is untouched.
///
/// Placement always reads the 1960 dial, and later years change formats in place, so a station never moves town. A save
/// records whether its world was built this way (<see cref="WorldSaveData.HistoricalStationTowns"/>); older saves keep
/// the towns they were played with. City now feeds AI playlists (RegionalGenreTaste.Station, CityReach.CityReached), so
/// this is a switch with a control: --no-historical-station-towns.
/// </summary>
public static class StationTowns {
	public const string Switch = "--historical-station-towns";
	public const int PlacementYear = 1960;
	public static bool Enabled { get; private set; }
	/// <summary>Whether the world now running was built with these towns. A new world takes the switch; a load, its save.</summary>
	public static bool Active { get; set; }

	public static void Configure(IEnumerable<string> arguments) =>
		Active = Enabled = (arguments ?? Array.Empty<string>()).Contains(Switch);

	/// <summary>AM stations listed for each town in Radio Annual and Television Year Book (1960), its close-in suburbs
	/// included (Newark with New York, Dearborn and Inkster with Detroit, Fort Worth with Dallas, Oakland and Berkeley
	/// with San Francisco). Read from a scan: treat each as right to within a station or two.</summary>
	internal static readonly IReadOnlyDictionary<string, int> AmStations1960 = new Dictionary<string, int>(StringComparer.Ordinal) {
		["new_york"] = 19, ["boston"] = 12, ["philadelphia"] = 13, ["baltimore"] = 9, ["washington"] = 8, ["pittsburgh"] = 7,
		["chicago"] = 17, ["detroit"] = 10, ["cleveland"] = 8, ["cincinnati"] = 7,
		["minneapolis"] = 10, ["st_louis"] = 9, ["kansas_city"] = 8, ["omaha"] = 5,
		["nashville"] = 8, ["memphis"] = 9, ["atlanta"] = 10, ["new_orleans"] = 9, ["miami"] = 12,
		["dallas"] = 14, ["houston"] = 8, ["san_antonio"] = 9, ["phoenix"] = 10, ["albuquerque"] = 7,
		["denver"] = 11, ["salt_lake_city"] = 9, ["billings"] = 5,
		["los_angeles"] = 19, ["san_francisco"] = 14, ["seattle"] = 10, ["portland"] = 10,
	};

	private static readonly StationFormat[] Specialists = { StationFormat.RnB, StationFormat.Country, StationFormat.Gospel, StationFormat.Jazz };

	/// <summary>How well a town suits a specialist format: its Black share for R&amp;B and gospel, its country listening for
	/// country (the RegionalGenreTaste city table), and its size for the rest.</summary>
	internal static float Suits(StationFormat format, string cityId) {
		if (RegionalGenreTaste.CityProfile(cityId) is not { } city) return 0f;
		return format switch {
			StationFormat.RnB or StationFormat.Gospel => city.Black,
			StationFormat.Country => city.Country,
			_ => city.Population
		};
	}

	/// <summary>A region's slots by town: largest remainder on the 1960 counts, one each first where there are enough.</summary>
	internal static Dictionary<string, int> Quotas(IReadOnlyList<string> towns, int slots) {
		var order = towns.OrderByDescending(Count).ThenBy(t => t, StringComparer.Ordinal).ToList();
		var quota = order.ToDictionary(t => t, _ => 0, StringComparer.Ordinal);
		if (order.Count == 0 || slots <= 0) return quota;
		if (slots <= order.Count) { foreach (string t in order.Take(slots)) quota[t] = 1; return quota; }
		double total = order.Sum(Count);
		var exact = order.ToDictionary(t => t, t => slots * Count(t) / total, StringComparer.Ordinal);
		foreach (string t in order) quota[t] = Math.Max(1, (int)exact[t]);
		while (quota.Values.Sum() < slots) quota[order.OrderByDescending(t => exact[t] - quota[t]).First()]++;
		while (quota.Values.Sum() > slots) quota[order.Where(t => quota[t] > 1).OrderBy(t => exact[t] - quota[t]).First()]--;
		return quota;
	}

	private static double Count(string town) => AmStations1960.TryGetValue(town, out int n) ? n : 1;

	/// <summary>The town of each slot, in roster order. Specialists choose first, among towns that would still have a
	/// general station left; then full service and Top 40 go one to a town, biggest town first (slot 0, full
	/// service, is the region's flagship); then the rest fill the towns with the most room.</summary>
	internal static string[] Assign(IReadOnlyList<string> towns, IReadOnlyList<StationFormat> formats) {
		var left = Quotas(towns, formats.Count);
		var town = new string[formats.Count];
		void Place(int slot, string where) { town[slot] = where; left[where]--; }
		int Held(string t, StationFormat f) => Enumerable.Range(0, formats.Count).Count(i => town[i] == t && formats[i] == f);

		foreach (StationFormat f in Specialists)
			for (int i = 0; i < formats.Count; i++) {
				if (formats[i] != f) continue;
				Place(i, left.Where(q => q.Value > 0).OrderByDescending(q => q.Value > 1).ThenByDescending(q => Suits(f, q.Key) / (1 + Held(q.Key, f)))
					.ThenByDescending(q => Count(q.Key)).ThenBy(q => q.Key, StringComparer.Ordinal).First().Key);
			}
		float Size(string t) => RegionalGenreTaste.CityProfile(t)?.Population ?? 0f;
		foreach (StationFormat general in new[] { StationFormat.FullService, StationFormat.Top40 })
			for (int i = 0; i < formats.Count; i++) {
				if (town[i] != null || formats[i] != general) continue;
				var open = left.Where(q => q.Value > 0 && Held(q.Key, general) == 0).OrderByDescending(q => Size(q.Key)).ThenBy(q => q.Key, StringComparer.Ordinal).ToList();
				if (open.Count > 0) Place(i, open[0].Key);
			}
		for (int i = 0; i < formats.Count; i++)
			if (town[i] == null)
				Place(i, left.Where(q => q.Value > 0).OrderBy(q => Held(q.Key, formats[i])).ThenByDescending(q => q.Value)
					.ThenByDescending(q => Size(q.Key)).ThenBy(q => q.Key, StringComparer.Ordinal).First().Key);
		return town;
	}
}
