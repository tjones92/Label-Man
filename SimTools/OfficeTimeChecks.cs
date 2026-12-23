using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Staffing directive, required check 2: however the time passes, the same scheduled calls end the same way.
///
/// A: a staffed two-line storefront, one day. Simultaneous rings, a call during an outbound plant call (held and taken as a
///    message), a visitor, a lunch-hour call with a retry, and one after hours. Driven by minute steps, one long errand,
///    uneven chunks, ending the day and a calendar skip: identical slips, orders, tallies and cash, and no call answered
///    twice. The unreturned message expires at the next dawn and can't be called back.
/// B: Saturday through Monday with nobody on over the weekend: the same three ways of crossing it agree.
/// C: the owner alone. Out of the office, minute steps and one errand agree; at the desk, hour-by-hour waits and one long
///    wait agree. (A day skipped at home is deliberately a day by the phone, so it isn't compared with a day out.)
///
/// Not covered: a held caller hanging up. The game never holds anyone longer than two minutes, so it can't happen.
///   --path . SimTools/OfficeTimeChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class OfficeTimeChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit";
			Check(desk.FoundLabel("Clock Checks", city, out string message), message);
			desk.DismissLienMorning();
			desk.Label.cashReserves = 5000f;
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void HidePaper() { if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false; }
			void NextDay() { clock.EndDay(); HidePaper(); }

			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			const string record = "chk_clock_single";
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = record, title = "Clock Test Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single for the mailing");
			desk.DebugSetPressStock(record, 100, 20, 120, 0f);
			var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToArray();
			Check(shops.Length >= 3, $"Detroit has shops ({shops.Length})");

			// A midweek day in the middle of a month: no week close, payday or overhead between the two dawns.
			while (clock.CurrentDate.DayOfWeek != DayOfWeek.Tuesday || clock.CurrentDate.day < 5 || clock.CurrentDate.day > 18) NextDay();
			var date = clock.CurrentDate;

			void Queue(int shop, string id, int day, params int[] tries) {
				desk.QueueRingForChecks(shops[shop % shops.Length], id);
				var ring = desk.PendingRingsForChecks.Single(r => r.RecordId == id);
				ring.Day = day;
				ring.Tries = tries.ToList();
			}
			PlayerSaveData Staffed() {
				var state = desk.CaptureState();
				state.PendingRings.Clear();
				state.InboundCalls.Clear();
				state.MissedRings.Clear();
				// Nothing left over from an earlier part of the test: a run at the plant stops a calendar skip when it lands.
				state.PressOrders.Clear();
				state.Secretary.Slips.Clear();
				state.Secretary.Mailing = null;
				state.Secretary.Account.OrderMessages.Clear();
				state.Secretary.Account.PlantCall = null;
				state.Secretary.Account.Storefront = true;
				state.Secretary.Account.Services = OfficePhoneService.SecondLine | OfficePhoneService.KeySet | OfficePhoneService.Hunting;
				state.Secretary.Account.PlantOnSecondLine = false;
				state.Secretary.Employee = new OfficeEmployment {
					Person = new() { Id = "ruth-clock", Name = "Ruth Bell", Shift = OfficeShift.FullWeek, Wage = 65f, Switchboard = 8 },
					StartDay = Today() - 7, Guarantee = 65f
				};
				state.Secretary.PaidThrough = Today() + 30;
				state.Secretary.WorkCursor = Today() * 1440 + desk.NowMinute;
				return state;
			}
			string Digest() {
				var s = desk.CaptureState();
				return JsonSerializer.Serialize(new {
					s.Secretary, s.InboundCalls, s.PendingRings, s.MissedRings, s.RingsAnswered, s.RingsMissed,
					Cash = desk.Label.cashReserves, Date = clock.CurrentDate.ToShortString(), desk.NowMinute
				}, SaveGameService.TestJsonOptions);
			}
			// Each way of passing the time starts from the same saved morning.
			string Run(PlayerSaveData start, GameDate startDate, int minute, Action pass) {
				clock.RestoreClock(startDate, minute / 60, minute % 60);
				Check(desk.RestoreState(start, out string why), "restored the starting morning: " + why);
				pass();
				HidePaper();
				return Digest();
			}
			void Same(string expected, string actual, string what) {
				if (expected != actual) {
					int at = 0;
					while (at < Math.Min(expected.Length, actual.Length) && expected[at] == actual[at]) at++;
					int from = Math.Max(0, at - 200);
					GD.PrintErr("first difference:\n  " + expected.Substring(from, Math.Min(400, expected.Length - from)) +
						"\n  " + actual.Substring(from, Math.Min(400, actual.Length - from)));
				}
				Check(expected == actual, what);
			}
			void Steps(int until) { while (desk.NowMinute < until) Check0(clock.SpendMinutes(1)); }
			void Errand(int until) => Check0(clock.SpendMinutes(until - desk.NowMinute));
			void Chunks(int until) {
				int[] sizes = { 7, 1, 2, 31, 4, 1, 1, 93, 3 };
				for (int i = 0; desk.NowMinute < until; i++) Check0(clock.SpendMinutes(Math.Min(sizes[i % sizes.Length], until - desk.NowMinute)));
			}
			void Check0(bool moved) { if (!moved) throw new InvalidOperationException("the clock refused to move"); }

			// A: the staffed day. The plant call is placed first; everything else arrives after it.
			clock.RestoreClock(date, 10, 20);
			var morning = Staffed();
			var arrives = date.AddDays(6);
			morning.PressOrders.Add(new() { RecordId = "chk_clock_run", Quantity = 500, Cost = 100,
				OrderedYear = date.year, OrderedMonth = date.month, OrderedDay = date.day,
				ArrivesYear = arrives.year, ArrivesMonth = arrives.month, ArrivesDay = arrives.day });
			Check(desk.RestoreState(morning, out message), message);
			Check(desk.AssignOfficeMailing(record, desk.Label.homeRegion, 3, out message), "a mailing is in the clerk's tray: " + message);
			Check(desk.AssignOfficePlantCall(out message), message);
			Queue(0, "chk_held", Today(), 622);
			Queue(1, "chk_pair_a", Today(), 660, 900);
			Queue(2, "chk_pair_b", Today(), 660, 905);
			Queue(0, "chk_lunch", Today(), 740, 870);
			Queue(1, "chk_late", Today(), 1085);
			desk.QueueVisitForChecks(act.artistId, 700);
			var start = desk.CaptureState();
			const int calls = 5, close = 18 * 60 + 30;

			string steps = Run(start, date, 620, () => { Steps(close); NextDay(); });
			var after = desk.CaptureState();
			int answered = after.RingsAnswered - start.RingsAnswered, missed = after.RingsMissed - start.RingsMissed;
			Check(answered + missed == calls && after.PendingRings.All(r => !(r.RecordId?.StartsWith("chk_") ?? false)),
				$"each of the {calls} calls ends exactly once: {answered} answered, {missed} missed");
			Check(after.InboundCalls.GroupBy(c => c.StopId + "|" + c.RecordId).All(g => g.Count() == 1) &&
				after.Secretary.Slips.Select(s => s.Id).Distinct().Count() == after.Secretary.Slips.Count,
				"no order or slip is written twice");
			Check(after.Secretary.Slips.Any(s => s.Id.StartsWith("callback|") && s.RecordId == "chk_held"),
				"the call that rang during the plant conversation was taken as a message");
			Check(after.Secretary.Slips.Any(s => s.RecordId == "chk_lunch" && s.Minute == 870), "the lunch-hour caller got through on the retry");
			Check(missed >= 1 && !after.Secretary.Slips.Any(s => s.RecordId == "chk_late"), "nobody takes the after-hours call");
			Check(after.Secretary.Account.ExpiredCallbacks == start.Secretary.Account.ExpiredCallbacks + 1 && !desk.OfficeCallbacks.Any(),
				"the unreturned message expired at the next dawn");
			string expired = after.Secretary.Slips.First(s => s.Id.StartsWith("callback|")).Id;
			Check(!desk.ReturnOfficeOrderCall(expired, out message) && !desk.HasOpenCall(shops[0].StopId, "chk_held"),
				"calling back after expiry makes no order: " + message);

			Same(steps, Run(start, date, 620, () => { Errand(close); NextDay(); }), "one long errand ends the day the same as minute steps");
			Same(steps, Run(start, date, 620, () => { Chunks(close); NextDay(); }), "uneven stretches end it the same way");
			Same(steps, Run(start, date, 620, NextDay), "ending the day from the morning comes out the same");
			Same(steps, Run(start, date, 620, () => { clock.SkipDays(1); }), "a calendar skip comes out the same");

			// B: the weekend.
			var saturday = date;
			while (saturday.DayOfWeek != DayOfWeek.Saturday) saturday = saturday.AddDays(1);
			clock.RestoreClock(saturday, 9, 0);
			var weekend = Staffed();
			Check(desk.RestoreState(weekend, out message), message);
			Queue(0, "chk_sat", Today(), 600);
			Queue(1, "chk_sun", Today() + 1, 600);
			Queue(2, "chk_mon", Today() + 2, 600);
			start = desk.CaptureState();
			string walked = Run(start, saturday, 540, () => { Errand(close); NextDay(); Errand(close); NextDay(); Errand(close); NextDay(); });
			after = desk.CaptureState();
			Check(after.RingsMissed == start.RingsMissed + 2 && after.RingsAnswered == start.RingsAnswered + 1 &&
				after.Secretary.Slips.Any(s => s.RecordId == "chk_mon") && !after.Secretary.Slips.Any(s => s.RecordId is "chk_sat" or "chk_sun"),
				"Saturday and Sunday calls go unanswered; Monday's is on a slip");
			Same(walked, Run(start, saturday, 540, () => { NextDay(); NextDay(); NextDay(); }), "ending three days running agrees");
			Same(walked, Run(start, saturday, 540, () => { clock.SkipDays(3); }), "a three-day skip agrees");

			// C: the owner alone.
			clock.RestoreClock(date, 9, 0);
			var alone = desk.CaptureState();
			alone.PendingRings.Clear();
			alone.InboundCalls.Clear();
			alone.MissedRings.Clear();
			alone.Secretary = new SecretarySaveData { OfficeVersion = 2 };
			Check(desk.RestoreState(alone, out message), message);
			Queue(0, "chk_solo_a", Today(), 600, 840);
			Queue(1, "chk_solo_b", Today(), 600, 845);
			Queue(2, "chk_solo_c", Today(), 740, 870);
			start = desk.CaptureState();
			string away = Run(start, date, 540, () => Steps(17 * 60));
			Check(desk.CaptureState().RingsMissed == start.RingsMissed + 3 && desk.CaptureState().InboundCalls.Count == 0,
				"out all day, the owner gets none of the three");
			Same(away, Run(start, date, 540, () => Errand(17 * 60)), "out all day, one errand misses the same calls");
			Same(away, Run(start, date, 540, () => Chunks(17 * 60)), "and so do uneven stretches");
			string waited = Run(start, date, 540, () => { for (int i = 0; i < 8; i++) Check0(desk.PassTime(1, out _)); });
			Check(desk.CaptureState().RingsAnswered == start.RingsAnswered + 3 && desk.CaptureState().InboundCalls.Count == 3,
				"waiting at the desk, the owner answers all three, once each");
			Same(waited, Run(start, date, 540, () => Check0(desk.PassTime(8, out _))), "one eight-hour wait answers the same way");

			GD.Print($"OFFICE_TIME_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"OFFICE_TIME_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
