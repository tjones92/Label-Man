using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// What the plant tells you (SimTools/PeriodPaperworkDirective.md steps 1a and 1b, Systems/PlayerDesk.PlantDates.cs).
///
/// A: a missed call costs its days, every reader keeps the quoted date, the boxes don't come, and the owner's call (or the
///    delivery itself) is how the real date comes out. Survives a save made in between.
/// B: the test pressing: scheduled on a first run only, listened to at the desk, passed, sent back by phone and by mail,
///    left unanswered, and saved mid-window; what each fault costs either way.
/// C: bad copies leave the shelf unpaid as a lot sells, and never more than were pressed.
///
///   --path . SimTools/PlantDatesChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class PlantDatesChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Plant Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			desk.Label.cashReserves = 5000f;
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void HidePaper() { if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false; }
			void NextDay() { clock.EndDay(); HidePaper(); }
			void DayAt(int day) { while (Today() < day) NextDay(); clock.RestoreClock(clock.CurrentDate, 10, 0); }
			PlayerDesk.PressOrder Order(string id) => desk.PressingOrderFor(id);
			void Reload(string what) {
				string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
				Check(desk.RestoreState(JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions), out string why), $"reloaded {what}: {why}");
			}
			void Put(string id, GameDate plated, GameDate queued, GameDate arrives, bool sample) {
				var state = desk.CaptureState();
				var o = clock.CurrentDate;
				state.PressOrders.Add(new PressOrderSaveData { RecordId = id, Quantity = 500, PromoQuantity = 100, Cost = 128f,
					OrderedYear = o.year, OrderedMonth = o.month, OrderedDay = o.day,
					PlatingYear = plated.year, PlatingMonth = plated.month, PlatingDay = plated.day,
					QueueYear = queued.year, QueueMonth = queued.month, QueueDay = queued.day,
					ArrivesYear = arrives.year, ArrivesMonth = arrives.month, ArrivesDay = arrives.day });
				Check0(desk.RestoreState(state, out _));
				if (sample) desk.ScheduleTestPressingForChecks(Order(id));
			}

			while (clock.CurrentDate.DayOfWeek != DayOfWeek.Monday) NextDay();
			clock.RestoreClock(clock.CurrentDate, 10, 0);

			// ---- A: the missed call -----------------------------------------------------------------------------
			var quoted = clock.CurrentDate.AddDays(2);
			Put("chk_late", clock.CurrentDate, clock.CurrentDate, quoted, sample: false);
			desk.QueuePressingCallForChecks(Order("chk_late"));
			NextDay();
			var late = Order("chk_late");
			Check(late.Arrives == quoted.AddDays(7) && late.SlipDays == 7, "the missed call still costs its week");
			Check(late.ShownArrives == quoted && desk.PendingPressings().Single().Arrives == quoted &&
				desk.NextPlayerEvent(clock.CurrentDate)?.Date == quoted && !late.LateOn(clock.CurrentDate), "the desk goes on showing the quoted date");
			Check(!PlayerDeskPanel.PipelinePressStage(late, clock.CurrentDate).Contains(late.Arrives.ToHeadlineString()), "the plant strip doesn't give the real date away");
			Check(!desk.Log.Any(l => l.Contains("chk_late")), "nobody left a note about it");
			Reload("a run with an untold slip");
			Check(Order("chk_late").SlipDays == 7 && Order("chk_late").ShownArrives == quoted, "the untold slip survives a save");
			NextDay();
			late = Order("chk_late");
			Check(clock.CurrentDate == quoted && late.LateOn(quoted) && desk.StockFor("chk_late") == null, "the boxes don't come on the quoted day");
			Check(desk.Log.Count(l => l.Contains("Nothing came")) == 1 && !desk.Log.Any(l => l.Contains(late.Arrives.ToHeadlineString())), "the ledger says only that nothing came");
			Check(PlayerDeskPanel.PipelinePressStage(late, clock.CurrentDate).StartsWith("LATE"), "the strip reads late");
			NextDay();
			Check(desk.Log.Count(l => l.Contains("Nothing came")) == 1, "it is said once");
			clock.RestoreClock(clock.CurrentDate, 8, 30);
			Check(!desk.RingThePlant("chk_late", out message), "the plant doesn't pick up before nine: " + message);
			clock.RestoreClock(clock.CurrentDate, 10, 0);
			float tolls = desk.UnbilledOfficeTolls;
			Check(desk.RingThePlant("chk_late", out message) && message.Contains("big job") && message.Contains(late.Arrives.ToHeadlineString()), "ringing the plant gets the real date: " + message);
			Check(desk.NowMinute == 10 * 60 + PlayerDesk.PlantCallMinutes && desk.UnbilledOfficeTolls > tolls && desk.Office.Tolls.Last().Caller == "Owner", "the call costs five minutes and a toll");
			Check(late.SlipDays == 0 && late.ShownArrives == late.Arrives && !late.LateOn(clock.CurrentDate), "the desk works to the real date from then on");
			clock.RestoreClock(clock.CurrentDate, 10, 0);
			clock.RestoreClock(clock.CurrentDate, 11, 0);
			Check(desk.RingThePlant("chk_late", out message) && message.Contains("on schedule"), "a second call has no news: " + message);
			DayAt(LocalSceneRoomService.Day(quoted.AddDays(7)));
			Check(desk.StockFor("chk_late")?.TotalPressed == 500 && Order("chk_late") == null, "the run lands on the real date");

			// ---- B: the test pressing ---------------------------------------------------------------------------
			while (clock.CurrentDate.DayOfWeek != DayOfWeek.Monday) NextDay();
			clock.RestoreClock(clock.CurrentDate, 10, 0);
			var monday = clock.CurrentDate;
			Put("chk_short", monday, monday.AddDays(2), monday.AddDays(5), sample: true);
			Check(Order("chk_short").SampleDay == 0 && desk.TestPressingFaultForChecks(Order("chk_short")) == TestPressingFault.Clean, "a queue too short for the mail gets no sample and hides no fault");

			// Faults are keyed on the title, so look for one of each.
			var found = new Dictionary<TestPressingFault, string>();
			int faulty = 0; const int Tried = 400;
			for (int i = 0; i < Tried; i++) {
				var probe = new PlayerDesk.PressOrder { RecordId = "chk_tp_" + i, Ordered = monday, SampleDay = 1 };
				var fault = desk.TestPressingFaultForChecks(probe);
				if (fault != TestPressingFault.Clean) faulty++;
				found.TryAdd(fault, probe.RecordId);
			}
			Check(found.Count == 4 && faulty is > Tried / 10 and < Tried * 3 / 10, $"about one sample in five has something wrong ({faulty} of {Tried})");

			PlayerSaveData bare = desk.CaptureState();
			void Fresh(string id) {
				clock.RestoreClock(monday, 10, 0);
				Check0(desk.RestoreState(bare, out _));
				Put(id, monday, monday.AddDays(9), monday.AddDays(14), sample: true);
			}
			string clean = found[TestPressingFault.Clean], wavers = found[TestPressingFault.OffCentre], crackles = found[TestPressingFault.BadStamper], spits = found[TestPressingFault.BadLacquer];

			Fresh(clean);
			Check(Order(clean).SampleDay == LocalSceneRoomService.Day(monday) + 2 && !desk.TestPressings().Any() && !desk.PlayTestPressing(clean, out _), "nothing to play until the mail brings it");
			DayAt(Order(clean).SampleDay);
			Check(desk.TestPressings().Single().RecordId == clean && desk.Log.Any(l => l.Contains("test pressing")), "it comes in the mail two working days after plating");
			Check(!desk.PassTestPressing(clean, out message), "it can't be passed unheard: " + message);
			int before = desk.NowMinute;
			Check(desk.PlayTestPressing(clean, out string heard) && desk.NowMinute == before + PlayerDesk.TestPressingListenMinutes, "playing it takes ten minutes: " + heard);
			Check(desk.PlayTestPressing(clean, out string again) && again == heard && desk.NowMinute == before + PlayerDesk.TestPressingListenMinutes, "hearing it again is free and the same");
			Reload("a sample already played");
			Check(desk.TestPressings().Single().SampleHeard && desk.TestPressingSound(Order(clean)) == heard, "the played sample survives a save");
			var due = Order(clean).Arrives;
			Check(desk.PassTestPressing(clean, out message) && Order(clean).Arrives == due && !desk.TestPressings().Any(), "passing it keeps the date: " + message);
			DayAt(LocalSceneRoomService.Day(due));
			Check(desk.StockFor(clean) is { BadCopies: 0, TotalPressed: 500 }, "a clean run has no bad copies");

			Fresh(clean); DayAt(Order(clean).SampleDay);
			Check0(desk.PlayTestPressing(clean, out _));
			Check(desk.ReturnTestPressing(clean, byMail: false, out message) && Order(clean).Arrives == due.AddDays(3), "sending back a good one wastes three days: " + message);

			foreach (var (id, days, bad) in new[] { (wavers, 3, 20), (crackles, 5, 40) }) {
				Fresh(id); DayAt(Order(id).SampleDay);
				Check0(desk.PlayTestPressing(id, out heard));
				float cash = desk.Label.cashReserves;
				Check(desk.ReturnTestPressing(id, byMail: false, out message) && Order(id).Arrives == due.AddDays(days) && Order(id).ShownArrives == Order(id).Arrives &&
					desk.Label.cashReserves == cash, $"\"{heard}\" sent back by phone costs {days} days and no money: {message}");
				DayAt(LocalSceneRoomService.Day(due.AddDays(days)));
				Check(desk.StockFor(id) is { BadCopies: 0 }, "the corrected run is sound");
				Fresh(id);
				DayAt(LocalSceneRoomService.Day(due));
				Check(desk.StockFor(id).BadCopies == bad && desk.StockFor(id).Remaining == 400, $"unanswered, it is pressed as it was: {bad} of 400 are bad and nobody has counted them");
				Check(!desk.Log.Any(l => l.Contains("bad cop", StringComparison.OrdinalIgnoreCase)), "the ledger doesn't say so");
			}

			Fresh(wavers); DayAt(Order(wavers).SampleDay);
			Check0(desk.PlayTestPressing(wavers, out _));
			tolls = desk.UnbilledOfficeTolls;
			Check(desk.CanMailTestPressingBack(Order(wavers)) && desk.ReturnTestPressing(wavers, byMail: true, out message) &&
				Order(wavers).Arrives == due.AddDays(3 + 2) && desk.UnbilledOfficeTolls == tolls, "by mail it costs no toll and the slip's days: " + message);

			Fresh(spits); DayAt(Order(spits).SampleDay);
			Check0(desk.PlayTestPressing(spits, out _));
			desk.Label.cashReserves = 10f;
			Check(!desk.ReturnTestPressing(spits, byMail: false, out message) && Order(spits).Arrives == due, "a recut you can't pay for is refused: " + message);
			desk.Label.cashReserves = 5000f;
			Check(desk.ReturnTestPressing(spits, byMail: false, out message) && desk.Label.cashReserves == 5000f - PlayerDesk.PressLacquerSetup &&
				DaysApart(due, Order(spits).Arrives) is >= 8 and <= 12, "a new lacquer costs its price and more than a week: " + message);

			Fresh(wavers);
			DayAt(desk.TestPressingAnswerBy(Order(wavers)));
			Check(desk.TestPressingOpen(Order(wavers)) && !desk.CanMailTestPressingBack(Order(wavers)), "on the last day there is only the telephone");
			DayAt(desk.TestPressingAnswerBy(Order(wavers)) + 1);
			Check(!desk.TestPressings().Any() && !desk.PlayTestPressing(wavers, out message), "after that they have run it: " + message);
			var closed = Order(wavers);
			closed.QueueComplete = closed.QueueComplete.AddDays(14);
			Check(!desk.TestPressingOpen(closed), "a later slip doesn't reopen it");

			// ---- C: bad copies at the counter -------------------------------------------------------------------
			Fresh(crackles);
			DayAt(LocalSceneRoomService.Day(due));
			var stock = desk.StockFor(crackles);
			var shop = desk.StopsInCity("detroit").First(s => s.Kind == PlayerDesk.StopKind.Shop);
			var lot = new PlayerDesk.ConsignmentLot { Remaining = 400, Placed = 400 };
			int sold = 0;
			for (int day = 0; lot.Remaining >= 5; day++) {
				lot.Remaining -= 5; sold += 5;
				desk.SwapBadCopiesForChecks(shop, crackles, lot, 5, clock.CurrentDate.AddDays(day));
			}
			int swapped = 400 - lot.Remaining - sold;
			Check(swapped is > 15 and <= 40 && stock.BadCopies == 40 - swapped, $"selling the lot out loses about a tenth of it ({swapped} swapped, {sold} paid for)");
			Check(desk.Log.Count(l => l.Contains("A card from")) == 1, "the shop writes once: " + desk.Log.First(l => l.Contains("A card from")));
			stock.BadCopies = 1; lot.Remaining = 100;
			for (int day = 100; day < 200; day++) desk.SwapBadCopiesForChecks(shop, crackles, lot, 5, clock.CurrentDate.AddDays(day));
			Check(stock.BadCopies == 0 && lot.Remaining == 99, "it stops when the bad ones are gone");

			GD.Print($"PLANT_DATES_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"PLANT_DATES_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}

	private static int DaysApart(GameDate from, GameDate to) => LocalSceneRoomService.Day(to) - LocalSceneRoomService.Day(from);
	private static void Check0(bool ok) { if (!ok) throw new InvalidOperationException("a setup step failed"); }
}
