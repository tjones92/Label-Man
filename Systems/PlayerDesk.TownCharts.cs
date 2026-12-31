using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>TownHitsDesign.md phase 2 (--town-charts): which towns' lists the player can read, and what a disc jockey has seen.</summary>
public partial class PlayerDesk {
	/// <summary>The home town, the town the player is in, then every town where the player knows a disc jockey.</summary>
	public List<string> ReadableTowns() {
		var towns = new List<string>();
		void Add(string cityId) { if (cityId != null && !towns.Contains(cityId)) towns.Add(cityId); }
		Add(Label?.homeCityId);
		Add(CurrentCityId);
		ChartManager chart = ChartManager.Instance;
		foreach (string city in rolodex.Select(e => chart?.GetRadioStation(e.stationId)?.cityName)
			.Where(name => name != null).Select(name => DistanceModel.GetCityByName(name)?.cityId).Where(id => id != null)
			.OrderBy(id => id, StringComparer.Ordinal))
			Add(city);
		return towns;
	}

	/// <summary>A line for a station call when the record is on his own town's printed list; empty otherwise.</summary>
	private static string TownPlacementLine(string recordId, RadioStation station) {
		if (!TownSales.Enabled || DistanceModel.GetCityByName(station?.cityName) is not { } city) return "";
		int place = TownSales.Place(recordId, city.cityId);
		return place > 0 ? $" He's seen it: No. {place} on the {city.name} survey." : "";
	}
}
