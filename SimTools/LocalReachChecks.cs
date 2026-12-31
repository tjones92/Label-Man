using System;
using System.Linq;
using Godot;

/// <summary>
/// TownHitsDesign.md phase 1: a player single starts in the home town and market, and opens the next places only through
/// things the player has done -- a station copy, a sale, a wholesale line, a recent visit. Off, it is everywhere as before.
///   --headless --path . SimTools/LocalReachChecks.tscn -- --default-simulation-profile --player-record-reception \
///     --player-local-reach --seed=1001
/// Prints LOCAL_REACH_CHECKS_PASS / _FAIL.
/// </summary>
public partial class LocalReachChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var chart = ChartManager.Instance;
			Check(PlayerDesk.PlayerLocalReach && CityReach.Enabled && RegionalAudience.RegionalArrival, "Run with the game's profile and both switches");
			Check(desk.FoundLabel("Reach Checks", "memphis", FoundingArchetype.ExMusician, out var message), "Found: " + message);
			desk.Label.cashReserves = 5000f;
			string home = desk.Label.homeRegion, homeCity = desk.Label.homeCityId;
			while (chart.GetCurrentChartWeek() < 1) clock.DebugAdvanceWeek();

			var places = RegionalGenreTaste.Places();
			Check(chart.AllReporterStations.All(s => places.Any(p => !p.Id.EndsWith(":rest") && DistanceModel.GetCityById(p.CityId).name == s.cityName)),
				"Every station's town is a place a record can reach");

			var act = ArtistManager.Instance.GetAllArtists().First(a => string.IsNullOrEmpty(a.labelId) && a.isActive && a.members?.Count > 0
				&& RegionalAudience.HomeRegionId(a) == home);
			act.labelId = desk.Label.labelId; act.isPlayerOwned = true; desk.Label.roster.Add(act);

			RecordRuntimeData Release(string id) {
				var master = desk.StageShelfMasterForChecks(act, id, id, .8f, .8f);
				Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, master.Record, 0f, 100f, clock.CurrentDate), "Released " + id);
				return chart.GetRecordRuntimeData(id);
			}

			RecordRuntimeData record = Release("reach_on");
			var regions = chart.GetAllRegions().Select(r => r.regionId).ToList();
			Check(CityReach.CityReached(record, DistanceModel.GetCityById(homeCity).name, home), "The home town has it");
			Check(CityReach.Fraction(record, home) is > 0f and < 1f, $"The rest of the home market does not yet ({CityReach.Fraction(record, home):F2})");
			Check(regions.Where(r => r != home).All(r => CityReach.Fraction(record, r) == 0f), "No town elsewhere has it");
			Check(!record.regionalData[home].awaitingArrival && regions.Where(r => r != home).All(r => record.regionalData[r].awaitingArrival),
				"Every other market is held until something reaches it");
			Check(regions.Where(r => r != home).All(r => record.regionalData[r].awareness == 0f && record.regionalData[r].unitsInStores == 0),
				"A held market has no awareness and no stock");

			// A station copy opens that town and, at the next weekly pass, that market.
			var station = chart.AllReporterStations.First(s => s.regionId != home);
			desk.DebugServiceStation("reach_on", station.stationId, .5f, ServicingSource.Mailed);
			Check(CityReach.CityReached(record, station.cityName, station.regionId), $"A copy at {station.callsign} opens {station.cityName}");
			RegionalAudience.TryArrive(record, record.regionalData[station.regionId], desk.Label);
			Check(!record.regionalData[station.regionId].awaitingArrival, "and its market comes into play");

			// Buyers open their town.
			var shop = places.Where(p => !p.Id.EndsWith(":rest") && p.RegionId != station.regionId && p.RegionId != home)
				.SelectMany(p => desk.StopsInCity(p.CityId)).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			string shopTown = DistanceModel.GetCityById(shop.CityId).name, shopRegion = DistanceModel.GetCityById(shop.CityId).parentRegionId;
			Check(!CityReach.CityReached(record, shopTown, shopRegion), shopTown + " hasn't heard of it");
			shop.TableCrowds["reach_on"] = new PlayerDesk.TableCrowd { Bought = 10f, LastSale = clock.CurrentDate };
			Check(CityReach.CityReached(record, shopTown, shopRegion), "until people there have bought it");

			// A wholesale line opens every town of its market.
			string lined = regions.First(r => r != home && r != station.regionId && r != shopRegion);
			desk.Label.independentDistributionRegions.Add(lined);
			Check(CityReach.Fraction(record, lined) == 1f, "A line carries it to the whole market");
			desk.Label.independentDistributionRegions.Remove(lined);
			Check(CityReach.Fraction(record, lined) == 1f, "and a town once reached stays reached");

			// Local promotion: home, plus markets visited in the last four weeks.
			Check(desk.PromotionRegions().SetEquals(new[] { home }), "A label that has been nowhere promotes at home");
			shop.LastVisitWeek = chart.GetCurrentChartWeek();
			Check(desk.PromotionRegions().SetEquals(new[] { home, shopRegion }), "A visit adds that market");
			Check(LocalPromotion.Shifts(record, desk.Label), "and the player's single is promoted locally");
			shop.LastVisitWeek = chart.GetCurrentChartWeek() - 5;
			Check(desk.PromotionRegions().SetEquals(new[] { home }), "for four weeks");

			// Off, the player is as before: everywhere at once, nothing held, no local promotion.
			PlayerDesk.SetLocalReachForChecks(false);
			RecordRuntimeData off = Release("reach_off");
			Check(regions.All(r => CityReach.Fraction(off, r) == 1f && !off.regionalData[r].awaitingArrival), "Switch off: reached everywhere, held nowhere");
			Check(!LocalPromotion.Shifts(off, desk.Label), "Switch off: no local promotion");
			PlayerDesk.SetLocalReachForChecks(true);

			// The reach is kept by an ordinary save.
			var saved = WorldStateService.Capture();
			Check(saved.CityReach?.Records.ContainsKey("reach_on") == true, "The player's reach is saved");

			GD.Print($"LOCAL_REACH_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PushError("LOCAL_REACH_CHECKS_FAIL " + e); GetTree().Quit(3); }
	}
}
