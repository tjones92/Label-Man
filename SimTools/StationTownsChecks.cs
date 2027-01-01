using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

/// <summary>
/// The station towns (StationTowns) and the walk-in pool (PlayerDesk.PickLocalAct). Read-only on the live world: the
/// station networks it compares are its own.
///   --path . SimTools/StationTownsChecks.tscn -- --seed=1001 --home=detroit --default-simulation-profile [--historical-station-towns]
/// </summary>
public partial class StationTownsChecks : Node {
	private int failed;
	private void Check(bool ok, string what) { if (!ok) failed++; GD.Print((ok ? "  ok    " : "  FAIL  ") + what); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			string home = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--home="))?.Substring(7) ?? "detroit";
			var desk = PlayerDesk.Instance;
			if (!desk.FoundLabel("Station Towns Checks", home, out string message)) throw new InvalidOperationException(message);
			var regions = DistanceModel.GetCities().Select(c => c.parentRegionId).Distinct().OrderBy(r => r, StringComparer.Ordinal)
				.Select(id => ChartManager.Instance.GetRegionById(id)).ToList();
			StationNetwork Build(bool active, int year) { StationTowns.Active = active; var n = new StationNetwork(77); n.BuildRosters(regions, year); return n; }
			string Shape(StationNetwork n, bool formats = true) => string.Join("|", n.AllStations().OrderBy(s => s.stationId, StringComparer.Ordinal)
				.Select(s => $"{s.stationId}:{s.cityName}" + (formats ? $":{s.format}" : "")));
			bool was = StationTowns.Active;
			var old = Build(false, 1960); var now = Build(true, 1960);
			string[] towns = DistanceModel.GetCities().Select(c => c.name).ToArray();
			string[] Missing(StationNetwork n) => towns.Except(n.AllStations().Select(s => s.cityName)).ToArray();
			Check(Missing(old).OrderBy(t => t).SequenceEqual(new[] { "New Orleans", "Pittsburgh", "Washington" }), "the old hand-out still leaves the same three towns without a station: " + string.Join(", ", Missing(old)));
			Check(Missing(now).Length == 0, "every town has a station");
			Check(old.StationCount == now.StationCount, $"the same number of stations ({now.StationCount})");
			Check(old.AllStations().Select(s => (s.stationId, s.callsign, s.wattage, s.payolaSusceptibility)).SequenceEqual(now.AllStations().Select(s => (s.stationId, s.callsign, s.wattage, s.payolaSusceptibility))),
				"the same ids, callsigns, wattage and payola: no draw moved");
			foreach (MarketRegion r in regions) {
				var here = now.ReportersInRegion(r.regionId);
				GD.Print($"  {r.regionId}: " + string.Join("; ", here.GroupBy(s => s.cityName).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
					.Select(g => $"{g.Key} {g.Count()} ({string.Join(", ", g.Select(s => s.format + (s.stationId.EndsWith("-00") ? "*" : "")))})")));
			}
			Check(now.AllStations().Where(s => s.format == StationFormat.Gospel).All(s => s.regionId is "deepsouth" or "southwest"), "gospel stations are in the South");

			// The live decade against a load at each year: same towns, same formats.
			for (int year = 1961; year <= 1969; year++) {
				now.OnYearChanged(regions, year);
				var loaded = Build(true, year);
				if (Shape(now) != Shape(loaded)) { Check(false, $"a load in {year} finds every station as it was"); break; }
				if (year == 1969) Check(true, "a load in any year finds every station in its town and format");
				if (year == 1969) GD.Print("  1969 " + string.Join("; ", now.AllStations().Where(s => s.format is StationFormat.RnB or StationFormat.Country or StationFormat.Gospel).GroupBy(s => s.format)
					.Select(g => $"{g.Key}: {string.Join(", ", g.Select(s => s.cityName))}")));
			}
			Check(Shape(now, false) == Shape(Build(true, 1960), false), "no station moved town in ten years");
			Check(Shape(Build(false, 1965), false) == Shape(old, false), "an older save keeps its towns");
			StationTowns.Active = was;

			// Walk-ins and the scout's nights.
			GD.Print($"  {ArtistManager.Instance.GetUnsignedArtists().Count} acts formally on the market in the whole country");
			var pick = typeof(PlayerDesk).GetMethod("PickLocalAct", BindingFlags.NonPublic | BindingFlags.Instance);
			var read = typeof(PlayerDesk).GetMethod("ExecutionRead", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
			foreach ((string who, bool calling, double town) in new[] { ("walk-ins", true, .8), ("scout", false, 1.0) }) {
				var acts = Enumerable.Range(0, 200).Select(i => (SimulatedArtist)pick.Invoke(desk, new object[] { $"check|{who}|{i}", calling })).Where(a => a != null).ToList();
				double region = acts.Average(a => RegionalAudience.HomeRegionId(a) == desk.Label.homeRegion ? 1.0 : 0);
				double same = acts.Average(a => ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.PlayableCityId == home ? 1.0 : 0);
				var different = acts.DistinctBy(a => a.artistId).ToList();
				Check(acts.Count == 200 && region == 1 && Math.Abs(same - town) < .1 && different.Count >= 8, $"{who}: {region:P0} from the region, {same:P0} from {home}; {different.Count} different acts");
				var q = acts.Select(a => Convert.ToDouble(read.Invoke(read.IsStatic ? null : desk, new object[] { a }))).OrderBy(x => x).ToList();
				GD.Print($"  {who} true quality: median {q[100]:F2}, best tenth {q[180]:F2}, best {q[^1]:F2}; {string.Join(", ", acts.GroupBy(a => a.type).Select(g => $"{g.Key} {g.Count()}"))}");
			}

			// Local bills: where the acts are based.
			int slots = 0, inTown = 0, inRegion = 0;
			foreach (string place in SceneRoomCatalog.All.Select(r => r.PlaceId).Distinct())
				foreach (var bill in LocalSceneRoomService.Calendar(place, TimeManager.Instance.CurrentDate))
					foreach (var slot in bill.Appearances) {
						var a = ArtistManager.Instance.GetArtist(slot.ArtistId);
						if (a == null) continue;
						slots++;
						if (ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.PlayableCityId == ScenePlaceRegistry.Get(place)?.PlayableCityId) inTown++;
						if (RegionalAudience.HomeRegionId(a) == ScenePlaceRegistry.Get(place)?.MarketRegionId) inRegion++;
					}
			Check(slots > 0 && inRegion >= .9 * slots, $"bills in every town: {slots} appearances, {inTown / (double)slots:P1} from the town, {inRegion / (double)slots:P1} from the region");
			GD.Print(failed == 0 ? "STATION_TOWNS_CHECKS_OK" : $"STATION_TOWNS_CHECKS_FAIL {failed}");
			GetTree().Quit(failed == 0 ? 0 : 1);
		} catch (Exception e) { GD.PrintErr("STATION_TOWNS_CHECKS_FAIL: " + e); GetTree().Quit(1); }
	}
}
