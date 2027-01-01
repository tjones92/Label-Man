using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// TownHitsDesign.md phase 3: what a town place is worth to a wholesale house elsewhere, a nearby disc jockey, a house's
/// payment and a master buyer, and that it stops counting after four weeks. Places are set by hand.
///   --headless --path . SimTools/TownDoorsChecks.tscn -- --default-simulation-profile --seed=1001 --town-doors
/// Prints TOWN_DOORS_CHECKS_PASS / _FAIL.
/// </summary>
public partial class TownDoorsChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var chart = ChartManager.Instance;
			Check(PlayerDesk.TownDoors, "Town doors are on");
			Check(desk.FoundLabel("Door Checks", "memphis", FoundingArchetype.ExMusician, out var message), "Found: " + message);
			desk.Label.cashReserves = 5000f;
			string home = desk.Label.homeRegion;
			var act = ArtistManager.Instance.GetAllArtists().First(a => string.IsNullOrEmpty(a.labelId) && a.isActive && a.members?.Count > 0
				&& RegionalAudience.HomeRegionId(a) == home);
			act.labelId = desk.Label.labelId; act.isPlayerOwned = true; desk.Label.roster.Add(act);
			var master = desk.StageShelfMasterForChecks(act, "door_side", "door_side", .8f, .8f);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, master.Record, 0f, 100f, clock.CurrentDate), "Released a player single");
			clock.DebugAdvanceWeek();
			TownSales.ClearPlacesForChecks();
			var record = chart.GetRecordRuntimeData("door_side");

			var cities = DistanceModel.GetCities().ToList();
			var next = DistanceModel.GetAdjacentRegions(home);
			// A market away from home, a town in it, and a town neither in it nor beside it.
			string market = cities.Select(c => c.parentRegionId).First(r => r != home && !next.Contains(r));
			var near = DistanceModel.GetAdjacentRegions(market);
			string inMarket = cities.First(c => c.parentRegionId == market).cityId;
			string farTown = cities.First(c => c.parentRegionId != market && !near.Contains(c.parentRegionId)).cityId;

			float Doubt() => desk.LineCaseFor(market, "door_side").Distance;
			float bare = Doubt();
			Check(bare > 0f, $"A house away from home holds back ({bare:F3})");
			float With(string city, int rank) { TownSales.ClearPlacesForChecks(); TownSales.PlaceForChecks("door_side", city, rank); return Doubt(); }
			float forty = With(inMarket, 30), twenty = With(inMarket, 15), ten = With(inMarket, 5), far = With(farTown, 5);
			Check(forty < bare && twenty < forty && ten < .001f, $"Top 40 {forty:F3}, Top 20 {twenty:F3}, Top 10 {ten:F3}: each takes more of the doubt away");
			Check(far > ten && far < bare, $"A Top 10 far away takes only part of it ({far:F3})");
			Check(desk.LinePitchFacts(market, "door_side").Contains("survey"), "The pitch names the survey: " + desk.LinePitchFacts(market, "door_side"));

			// The disc jockey: a town within 250 miles.
			var stations = chart.AllReporterStations.Where(s => DistanceModel.GetCityByName(s.cityName) != null).ToList();
			RadioStation station = stations.First(s => DistanceModel.GetCityByName(s.cityName).cityId is var at && at != desk.Label.homeCityId
				&& cities.Any(c => c.cityId != at && DistanceModel.GetRoadMilesBetween(at, c.cityId) <= PlayerDesk.SurveyMiles));
			string town = DistanceModel.GetCityByName(station.cityName).cityId;
			TownSales.ClearPlacesForChecks();
			Check(desk.SurveyFor("door_side", station).Proof == 0f, "Nothing to show him yet");
			string nearby = cities.First(c => c.cityId != town && DistanceModel.GetRoadMilesBetween(town, c.cityId) <= PlayerDesk.SurveyMiles).cityId;
			TownSales.PlaceForChecks("door_side", nearby, 8);
			Check(desk.SurveyFor("door_side", station) is { Proof: 1f, Rank: 8 }, $"A Top 10 in {nearby} is shown to {station.callsign}");
			TownSales.ClearPlacesForChecks();
			TownSales.PlaceForChecks("door_side", cities.First(c => DistanceModel.GetRoadMilesBetween(town, c.cityId) > PlayerDesk.SurveyMiles).cityId, 1);
			Check(desk.SurveyFor("door_side", station).Proof == 0f, "A town further off than that is not");

			// Payment and master buyers.
			TownSales.ClearPlacesForChecks();
			Check(!desk.TownPaysSooner("door_side", market) && desk.PlayerBreakoutMarkets(record) == 0, "No places, no early pay and no breakout");
			TownSales.PlaceForChecks("door_side", inMarket, 30);
			Check(!desk.TownPaysSooner("door_side", market) && desk.PlayerBreakoutMarkets(record) == 0, "A Top 40 place is not enough for either");
			TownSales.PlaceForChecks("door_side", inMarket, 12);
			Check(desk.TownPaysSooner("door_side", market) && !desk.TownPaysSooner("door_side", home), "A Top 20 there is paid for sooner there only");
			TownSales.PlaceForChecks("door_side", farTown, 3);
			Check(desk.PlayerBreakoutMarkets(record) == 2, "Two markets with a town Top 20");


			// Save, load, and the four weeks.
			string json = JsonSerializer.Serialize(TownSales.Capture());
			TownSales.Restore(JsonSerializer.Deserialize<TownSalesSaveData>(json));
			Check(desk.PlayerBreakoutMarkets(record) == 2, "Places survive a save");
			int week = TownSales.Latest.Week;
			for (int i = 1; i <= TownSales.PlaceHoldsWeeks; i++) TownSales.Settle(chart, Array.Empty<RecordRuntimeData>(), week + i, clock.CurrentDate.year);
			Check(TownSales.RecentPlaces("door_side").Any(), "A place still counts four weeks after");
			TownSales.Settle(chart, Array.Empty<RecordRuntimeData>(), week + TownSales.PlaceHoldsWeeks + 1, clock.CurrentDate.year);
			Check(!TownSales.RecentPlaces("door_side").Any() && desk.PlayerBreakoutMarkets(record) == 0, "Not five");
			Check(TownSales.TownsEverTop20("door_side").Count() == 2, "The buyer's memory of it only grows");

			// Off: none of it counts.
			TownSales.PlaceForChecks("door_side", inMarket, 1);
			PlayerDesk.SetTownDoorsForChecks(false);
			Check(Mathf.Abs(Doubt() - bare) < .001f && !desk.TownPaysSooner("door_side", market) && desk.SurveyFor("door_side", station).Proof == 0f,
				"With the switch off a place opens nothing");
			PlayerDesk.SetTownDoorsForChecks(null);

			// Through a real weekly settlement: a house at home bills the placing single at eight weeks. The weeks settled by hand
			// above run ahead of the calendar, and a real week would discard them and the place with them, so start the lists afresh.
			TownSales.Restore(null);
			desk.DebugSetPressStock("door_side", 2000, 0, 2000, 0f);   // a house ships from the player's own pressings
			var house = CompetitorManager.Instance.GetIndependentDistributorsInRegion(home).First(h => h.HasCapacity);
			Check(CompetitorManager.Instance.PlacePlayerLine(desk.Label, home, 1f, out _, out _, (house.distributorId, true)) != null, "A house at home takes the line");
			TownSales.PlaceForChecks("door_side", desk.Label.homeCityId, 5);
			int owedBefore = desk.Label.wholesaleReceivables.Count;
			clock.DebugAdvanceWeek();
			var billed = desk.Label.wholesaleReceivables.Skip(owedBefore).Where(r => r.DistributorId == house.distributorId).ToList();
			int now = chart.GetCurrentChartWeek();
			GD.Print($"billed: {string.Join(", ", billed.Select(r => $"${r.Amount:F2} due +{r.DueWeek - now}"))} (house term {house.paymentTermWeeks})");
			Check(billed.Any(r => r.DueWeek - now <= PlayerDesk.FasterPayWeeks), "The bill for it is due in eight weeks");
			Check(TownSales.InvoiceTold, "He is told the invoice can be sold");

			GD.Print($"TOWN_DOORS_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PushError("TOWN_DOORS_CHECKS_FAIL " + e); GetTree().Quit(3); }
	}
}
