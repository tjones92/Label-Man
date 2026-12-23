using System;
using System.Linq;

/// <summary>
/// --player-fanbase at the counter. A record's returning buyers live across a region; the ones in a town where it is
/// stocked can find it. Authored, not sourced: the region's fans split over its cities, a hub counting double, then over
/// the shops in that town holding the title. Jukebox operators and one-stops are not fans walking in.
/// </summary>
public partial class PlayerDesk {
	private float TrunkFanCopies(PlayerStop stop, RecordRuntimeData rec, out FanReleaseRegion cohort) {
		cohort = null;
		if (!ArtistFanbase.PlayerActs || stop.Kind != StopKind.Shop || rec.fanAudience == null) return 0f;
		MarketCity city = DistanceModel.GetCityById(stop.CityId);
		MarketRegion region = ChartManager.Instance?.GetAllRegions()?.FirstOrDefault(r => r.regionId == city?.parentRegionId);
		if (region == null || !rec.fanAudience.regions.TryGetValue(region.regionId, out cohort)) return 0f;
		string id = rec.baseRecord.recordId;
		int shops = EnsureStops().Values.Count(s => s.Kind == StopKind.Shop && s.CityId == stop.CityId
			&& s.OnHand.TryGetValue(id, out var lot) && lot.Remaining > 0);
		float cities = DistanceModel.GetCities().Where(c => c.parentRegionId == region.regionId).Sum(CityFanWeight);
		if (shops == 0 || cities <= 0f) return 0f;
		// A record is in its first week until its first chart.
		double weekly = ArtistFanbase.TrunkWeeklyIntent(rec, cohort, region.GetRecordBuyingPopulation(), rec.weeksSinceRelease + 1);
		return (float)(weekly / 7 * CityFanWeight(city) / cities / shops) * LegitimateRetailShare(id, stop.CityId);
	}

	private static float CityFanWeight(MarketCity city) => city.isRegionalHub ? 2f : 1f;
}
