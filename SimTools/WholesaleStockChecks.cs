using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// The label's own copies (Systems/PlayerDesk.WholesaleStock.cs): no release without boxes, trade counters shut on Sundays
/// and holidays, one-stops that buy only what they can move, houses that ship from the office stock, no breakout where the
/// record was never sold, and no house signed from another part of the country.
///   --path . SimTools/WholesaleStockChecks.tscn -- --seed=1001 --default-simulation-profile
/// Prints WHOLESALE_STOCK_CHECKS_PASS / _FAIL.
/// </summary>
public partial class WholesaleStockChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var charts = ChartManager.Instance;
			const string city = "detroit";
			Check(desk.FoundLabel("Wholesale Checks", city, out string message), message);
			desk.DismissLienMorning();
			desk.Label.cashReserves = 5000f;
			void NextDay() { clock.EndDay(); if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false; }
			void Open() {
				while (!PlayerDesk.TradeDay(LocalSceneRoomService.Day(clock.CurrentDate))) NextDay();
				clock.RestoreClock(clock.CurrentDate, 10, 0);
			}
			void Reload() {
				string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
				Check(desk.RestoreState(JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions), out string why), "reloaded: " + why);
			}
			RecordRuntimeData Out(string id) => desk.ReleasedRecords.FirstOrDefault(r => r.baseRecord.recordId == id);
			var acts = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && string.IsNullOrEmpty(a.labelId)).Take(4).ToList();
			foreach (var a in acts) { a.labelId = desk.Label.labelId; desk.Label.roster.Add(a); }
			RecordRuntimeData Single(string id, SimulatedArtist act, float grade) {
				Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
					recordId = id, title = id, artistId = act.artistId, artistName = act.stageName, format = ReleaseFormat.Single,
					primaryGenre = Genre.RnB, hookStrength = grade, productionQuality = grade }, 0f, 0f, clock.CurrentDate), "released " + id);
				return Out(id);
			}

			// ---- the calendar ------------------------------------------------------------------------------------
			var shop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			Single("chk_shut", acts[0], .6f);
			desk.DebugSetPressStock("chk_shut", 200, 0, 200, 0f);
			clock.RestoreClock(clock.CurrentDate, 10, 0);
			Check(clock.CurrentDate == new GameDate(1960, 1, 1) && !desk.PitchAtStop(shop.StopId, "chk_shut", out message) && message.Contains("New Year"), "shut on New Year's Day: " + message);
			while (clock.CurrentDate.DayOfWeek != DayOfWeek.Sunday) NextDay();
			clock.RestoreClock(clock.CurrentDate, 10, 0);
			int minute = desk.NowMinute;
			Check(!desk.PitchAtStop(shop.StopId, "chk_shut", out message) && !desk.ConsignAtStop(shop.StopId, "chk_shut", out _) &&
				message.Contains("Sunday") && desk.NowMinute == minute, "shut on Sunday, and it costs no time to find out: " + message);
			Open();
			Check(desk.PitchAtStop(shop.StopId, "chk_shut", out message) && desk.NowMinute > 600, "open on Monday: " + message);

			// ---- no boxes, no release ----------------------------------------------------------------------------
			Open();
			var today = clock.CurrentDate;
			var order = desk.PressFirstSingleForChecks("chk_wait", 300, 60f, today, today.AddDays(2));
			var plan = desk.FirstWeekSingle;
			plan.Master.ArtistId = plan.Master.Record.artistId = acts[1].artistId; plan.Master.Cut = today;
			plan.Master.Record.format = ReleaseFormat.Single; plan.Master.Record.primaryGenre = Genre.RnB;
			plan.Master.Record.hookStrength = plan.Master.Record.productionQuality = .5f;
			plan.Dated = true; plan.Date = today.AddDays(3);
			desk.SlipRunForChecks(order, 7);
			Check(order.Arrives == today.AddDays(9) && plan.Date == today.AddDays(10), "a slip the plant tells you about moves the release behind the boxes");
			plan.Date = today.AddDays(1);   // the missed call: the desk still believes the first date
			NextDay(); NextDay();
			Check(Out("chk_wait") == null && plan.Dated && desk.Log.Count(l => l.Contains("The boxes haven't come")) == 1, "it doesn't come out without copies, and that is said once");
			Reload();
			while (clock.CurrentDate < order.Arrives) { Check(Out("chk_wait") == null, "still waiting"); NextDay(); }
			Check(Out("chk_wait") is { } landed && landed.baseRecord.releaseDate == order.Arrives && desk.StockFor("chk_wait").Remaining == 300, "it comes out the day the boxes do");
			desk.PressFirstSingleForChecks("chk_never", 300, 60f, clock.CurrentDate, clock.CurrentDate.AddDays(30));
			desk.ClearPressingForChecks();
			desk.DebugSetPressStock("chk_shut", 200, 0, 200, 0f);

			// ---- the one-stop ------------------------------------------------------------------------------------
			Open();
			var oneStop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.OneStop);
			oneStop.OneStopUnlocked = true;
			string home = desk.Label.homeRegion;
			var dud = Single("chk_dud", acts[2], .15f);
			dud.awareness = dud.regionalData[home].awareness = 0f;
			desk.DebugSetPressStock("chk_dud", 500, 0, 500, 0f);
			Check(desk.OneStopWants(oneStop, "chk_dud") == 0 && !desk.SellCartonToOneStop(oneStop.StopId, "chk_dud", 200, out message) &&
				desk.StockFor("chk_dud").Remaining == 500, "it passes on a record nobody asked for: " + message);
			var good = Single("chk_good", acts[3], .6f);
			good.awareness = good.regionalData[home].awareness = .2f;
			desk.DebugSetPressStock("chk_good", 1000, 0, 1000, 0f);
			int wants = desk.OneStopWants(oneStop, "chk_good");
			Check(wants is >= 25 and < 200, $"it wants {wants} of a good one that isn't known yet");
			Check(desk.SellCartonToOneStop(oneStop.StopId, "chk_good", 200, out message) && desk.StockFor("chk_good").Remaining == 1000 - wants, "and takes that many when offered 200: " + message);
			Check(!desk.SellCartonToOneStop(oneStop.StopId, "chk_good", 200, out message), "nothing more the same day: " + message);
			Reload();
			oneStop = desk.StopsInCity(city).First(s => s.StopId == oneStop.StopId);
			Check(desk.OneStopWants(oneStop, "chk_good") == 0, "it remembers across a save");
			good = Out("chk_good");
			good.awareness = good.regionalData[home].awareness = .8f;
			int hot = desk.OneStopWants(oneStop, "chk_good");
			Check(hot > wants, $"once people are asking it wants more ({hot})");

			// ---- markets it never reached ------------------------------------------------------------------------
			string far = charts.GetAllRegions().Select(r => r.regionId).First(r => r != home && r.Contains("west", StringComparison.OrdinalIgnoreCase) &&
				!DistanceModel.GetAdjacentRegions(home).Contains(r));
			good.regionalData[far].peakBreakoutScore = .6f;   // what an older save holds
			good.regionalData[far].awareness = 1f;
			Check(!desk.HasSoldInRegion(good, far) && desk.HasSoldInRegion(good, home) == wants >= PlayerDesk.RegionalProofCopies, $"no copies have sold in {far}");
			int week = charts.GetCurrentChartWeek();
			while (charts.GetCurrentChartWeek() < week + 2) NextDay();
			Check(good.regionalData[far].peakBreakoutScore == 0f && !desk.IsProvenInRegion(far) && !desk.Log.Any(l => l.Contains("getting heard") || l.Contains("has been buying")),
				"so nothing is breaking out there, and the paper doesn't say so");

			// ---- the wholesale house -----------------------------------------------------------------------------
			Open();
			Check(!desk.PlaceLine(far, out message) && message.Contains("in person"), "a house out there can't be signed from Detroit: " + message);
			string region = home;
			desk.DebugSetPressStock("chk_good", 400, 0, 1000, 0f);
			desk.DebugSetPressStock("chk_shut", 0, 0, 200, 0f);
			desk.DebugSetPressStock("chk_wait", 0, 0, 300, 0f);
			desk.DebugSetPressStock("chk_dud", 0, 0, 500, 0f);
			good.regionalData[region].peakBreakoutScore = .6f;
			int guard = 0;
			while (!desk.Label.independentDistributionRegions.Contains(region) && guard++ < 25) { Open(); desk.PlaceLine(region, out message); if (!desk.Label.independentDistributionRegions.Contains(region)) NextDay(); }
			Check(desk.Label.independentDistributionRegions.Contains(region), "the house at home takes the line: " + message);
			int shelf = good.regionalData[region].unitsInStores, office = desk.StockFor("chk_good").Remaining;
			Check(shelf == 200 && office == 200, $"its shops hold {shelf} and the office {office}: the same 400 copies");
			Check(Out("chk_dud").regionalData[region].unitsInStores == 0, "nothing ships of a title with nothing pressed");
			int sold = good.regionalData[region].unitsSoldTotal;
			week = charts.GetCurrentChartWeek();
			while (charts.GetCurrentChartWeek() < week + 4) {
				NextDay();
				int total = good.regionalData[region].unitsInStores + desk.StockFor("chk_good").Remaining + good.regionalData[region].unitsSoldTotal - sold;
				if (total > 400) throw new InvalidOperationException($"{total} copies out of 400");
			}
			Check(true, $"after four weeks: {good.regionalData[region].unitsSoldTotal - sold} sold, {good.regionalData[region].unitsInStores} on shelves, {desk.StockFor("chk_good").Remaining} in the office");
			Open();
			var late = desk.PressFirstSingleForChecks("chk_dud", 100, 20f, clock.CurrentDate, clock.CurrentDate);
			desk.DeliverArrivedPressingsForChecks(clock.CurrentDate);
			Check(late != null && Out("chk_dud").regionalData[region].unitsInStores is > 0 and <= 50 && desk.StockFor("chk_dud").Remaining >= 50, "a house that got nothing is sent its first copies when the boxes come");

			GD.Print($"WHOLESALE_STOCK_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PushError("WHOLESALE_STOCK_CHECKS_FAIL " + e);
			GD.Print("WHOLESALE_STOCK_CHECKS_FAIL " + e.Message);
			GetTree().Quit(1);
		}
	}
}
