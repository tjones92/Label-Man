using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// The phone rings once (SimTools/OnboardingTutorialDirective.md §4c, T5 step 3), through the real desk.
///
/// A: a known shop's sold-out call goes on the line for tomorrow or later, never a Sunday, with a morning and an afternoon
///    try; queued twice it's still one call. Nothing is open yet.
/// B: on its day, waiting at the desk through the morning try answers it: it's open demand (THE PHONE, the stop row), it's
///    in the ledger, and no pink slip is made for it.
/// C: a second call, on its day, with him out at the station across both tries (a real 30-minute errand each time): the
///    morning try passes to the afternoon, the afternoon one is gone. No open call. At the shop's counter next, they say so
///    once, and only once.
/// D: a stranger shop that rings while he's out leaves nothing to mention; a station-added call rings once.
/// E: a day he ended at nine, at home, is a day by the phone: the call is answered at dawn.
/// F: a jock's call-back about a mailing: answered, he goes in the Rolodex; missed, he doesn't, and nothing says so.
/// G: the book's WAITING ON names the pre-order calls he set in motion, without a time.
///   --path . SimTools/PhoneChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints PHONE_CHECKS_PASS / _FAIL.
/// </summary>
public partial class PhoneChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit";
			Check(desk.FoundLabel("Phone Checks", city, out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			PendingRing Ring(string recordId) => desk.PendingRingsForChecks.FirstOrDefault(r => r.RecordId == recordId);
			void ToRingDay(PendingRing r) { while (Today() < r.Day) NextDay(); }
			// Put the clock just before a minute of the ring day without moving it through anything.
			void Before(int minute) => clock.RestoreClock(clock.CurrentDate, (minute - 10) / 60, (minute - 10) % 60);

			var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
			Check(shops.Count >= 3, $"Detroit has shops ({shops.Count})");
			var station = desk.StopsInCity(city).FirstOrDefault(s => s.Kind == PlayerDesk.StopKind.Station);
			Check(station != null, "Detroit has a station to walk to");
			var known = shops[0]; known.LastVisitWeek = 1;
			var known2 = shops[1]; known2.LastVisitWeek = 1;
			var stranger = shops[2]; stranger.LastVisitWeek = 0;

			// A
			int today = Today();
			var shelf = new PlayerDesk.ConsignmentLot { Remaining = 8, Placed = 8 };
			known.OnHand["chk_ring_a"] = shelf;
			desk.QueueRingForChecks(known, "chk_ring_a");
			desk.QueueRingForChecks(known, "chk_ring_a");
			var a = Ring("chk_ring_a");
			Check(desk.PendingRingsForChecks.Count(r => r.RecordId == "chk_ring_a") == 1, "queued twice, one call on the line");
			Check(a.Day > today && a.Day <= today + 7, $"it rings in the coming days, from tomorrow (day {a.Day}, today {today})");
			Check(LocalSceneRoomService.Date(a.Day).DayOfWeek != DayOfWeek.Sunday, "never on a Sunday");
			Check(a.Tries.Count == 2 && a.Tries[0] >= 9 * 60 && a.Tries[0] < 12 * 60 && a.Tries[1] >= 13 * 60 && a.Tries[1] < 17 * 60,
				$"a shop tries in the morning and again in the afternoon ({string.Join(", ", a.Tries.Select(PlayerDesk.ClockText))})");
			Check(!desk.HasOpenCall(known.StopId, "chk_ring_a"), "nothing is open before it rings");
			Check(!PlayerDesk.ReportedCounterStock(known).Any(), "a queued call and an existing relationship reveal no stock");

			// B
			ToRingDay(a);
			int answered0 = desk.RingsAnswered, first = a.Tries[0];
			Before(first);
			Check(desk.PassTime(1, out message), "wait an hour at the desk: " + message);
			Check(Ring("chk_ring_a") == null && desk.HasOpenCall(known.StopId, "chk_ring_a") && desk.RingsAnswered == answered0 + 1,
				"waiting at the desk through the ring answers it: the call is open");
			Check(desk.Log.Take(5).Any(l => l.Contains(known.DisplayName) && l.Contains("called")), "the call is in the ledger");
			Check(desk.DeskMessages().All(m => m.Tab != "DISTRIBUTION"), "no pink slip for a shop's call: nobody takes messages");
			Check(PlayerDesk.ReportedCounterStock(known).Single().Value.Remaining == 8, "the answered ring reveals the shop's shelf count");
			shelf.Remaining = 3;
			Check(PlayerDesk.ReportedCounterStock(known).Single().Value.Remaining == 8, "shelf changes stay hidden between contacts");
			int beforeStockCall = desk.NowMinute;
			Check(desk.CallShopForStock(known.StopId, out message) && desk.NowMinute == beforeStockCall + PlayerDesk.ShopStockCallMinutes,
				"calling a shop from the office spends the call time");
			Check(PlayerDesk.ReportedCounterStock(known).Single().Value.Remaining == 3, "the outgoing call refreshes the report");
			var savedStock = JsonSerializer.Deserialize<PlayerSaveData>(
				JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(savedStock.StopState.Single(stop => stop.StopId == known.StopId).StockReport.Records["chk_ring_a"].Remaining == 3,
				"the last reported count survives save serialization");
			known.OnHand.Remove("chk_ring_a");

			// C
			desk.QueueRingForChecks(known2, "chk_ring_c");
			var c = Ring("chk_ring_c");
			ToRingDay(c);
			int missed0 = desk.RingsMissed;
			Before(c.Tries[0]);
			Check(desk.AskWhatsOnSurvey(station.StopId, out message), "walk over to the station (30 minutes, out): " + message);
			Check(Ring("chk_ring_c") is { Tries.Count: 1 } && !desk.HasOpenCall(known2.StopId, "chk_ring_c"), "out at the morning try: it'll try again after lunch");
			Before(c.Tries.Count > 0 ? Ring("chk_ring_c").Tries[0] : 13 * 60);
			Check(desk.AskWhatsOnSurvey(station.StopId, out message), "out again at the afternoon try: " + message);
			Check(Ring("chk_ring_c") == null && !desk.HasOpenCall(known2.StopId, "chk_ring_c") && desk.RingsMissed == missed0 + 1,
				"out at both tries: the call is gone, nothing open");
			Check(desk.MissedRingsForChecks.Any(m => m.StopId == known2.StopId), "the shop remembers it rang");
			Check(known2.StockReport == null, "an unanswered call reveals no shelf count");
			NextDay();
			int logBefore = desk.Log.Count;
			desk.TouchStopForChecks(known2);
			Check(desk.Log.Count > 0 && desk.Log[0].Contains("I tried you") && desk.Log[0].Contains(known2.DisplayName),
				"at their counter they say so: " + (desk.Log.Count > 0 ? desk.Log[0] : ""));
			int afterMention = desk.Log.Count;
			desk.TouchStopForChecks(known2);
			Check(desk.Log.Count == afterMention && !desk.MissedRingsForChecks.Any(m => m.StopId == known2.StopId), "and only once");

			// D
			desk.QueueRingForChecks(stranger, "chk_ring_d");
			desk.QueueRingForChecks(known, "chk_ring_d2", PlayerDesk.InboundCallReason.StationAdded);
			Check(Ring("chk_ring_d2").Tries.Count == 1, "a station-added call rings once");
			var d = Ring("chk_ring_d");
			ToRingDay(d);
			Before(d.Tries[0]); desk.AskWhatsOnSurvey(station.StopId, out _);
			if (Ring("chk_ring_d") is { } still) { Before(still.Tries[0]); desk.AskWhatsOnSurvey(station.StopId, out _); }
			Check(Ring("chk_ring_d") == null && !desk.HasOpenCall(stranger.StopId, "chk_ring_d") && !desk.MissedRingsForChecks.Any(m => m.StopId == stranger.StopId),
				"a stranger that rang while he was out just rings the next label: nothing to mention");

			// E
			desk.QueueRingForChecks(shops[0], "chk_ring_e");
			var e = Ring("chk_ring_e");
			while (Today() < e.Day) NextDay();
			Check(clock.CurrentHour * 60 + clock.CurrentMinute < e.Tries[0], "the ring day starts before the first try");
			NextDay();
			Check(Ring("chk_ring_e") == null && desk.HasOpenCall(shops[0].StopId, "chk_ring_e"), "a day he ended at nine, at home, was a day by the phone: answered");

			// F
			var region = ChartManager.Instance.GetRegionById(desk.Label.homeRegion);
			var jocks = ChartManager.Instance.ReporterStationsInRegion(region.regionId).Where(s => s != null && !desk.Rolodex.Any(r => r.stationId == s.stationId)).ToList();
			Check(jocks.Count >= 2, $"two reporter stations in {region.regionName} not in the Rolodex ({jocks.Count})");
			desk.QueueDjRingForChecks(jocks[0].stationId, region.regionId, "chk_ring_f");
			var f = Ring("chk_ring_f");
			Check(f.Tries.Count == 1, "a jock rings once");
			ToRingDay(f); Before(f.Tries[0]);
			Check(desk.PassTime(1, out _) && desk.Rolodex.Any(r => r.stationId == jocks[0].stationId), "answered: the jock is in the Rolodex");
			desk.QueueDjRingForChecks(jocks[1].stationId, region.regionId, "chk_ring_f2");
			var f2 = Ring("chk_ring_f2");
			ToRingDay(f2); Before(f2.Tries[0]);
			int logF = desk.Log.Count;
			desk.AskWhatsOnSurvey(station.StopId, out _);
			Check(Ring("chk_ring_f2") == null && !desk.Rolodex.Any(r => r.stationId == jocks[1].stationId), "missed: the spin is gone, and he's not in the Rolodex");

			// G
			desk.QueueRingForChecks(shops[1], "chk_ring_g", PlayerDesk.InboundCallReason.PreOrder);
			Check(desk.WaitingOn().Any(w => w.Contains("chk_ring_g") && w.Contains("ring")), "WAITING ON names the pre-order calls he set in motion");
			Check(desk.WaitingOn().All(w => !w.Contains(" AM") && !w.Contains(" PM")), "with no times");

			// H: a plant decision survives a save and has a material outcome even if never heard.
			NextDay();
			var orderDay = clock.CurrentDate;
			var due = orderDay.AddDays(2);
			var withRuns = desk.CaptureState();
			foreach (string id in new[] { "chk_plant_paid", "chk_plant_missed" }) {
				withRuns.PressOrders.Add(new PressOrderSaveData { RecordId = id, Quantity = 200, Cost = 100f,
					OrderedYear = orderDay.year, OrderedMonth = orderDay.month, OrderedDay = orderDay.day,
					ArrivesYear = due.year, ArrivesMonth = due.month, ArrivesDay = due.day });
			}
			Check(desk.RestoreState(withRuns, out message), "restored two runs at the plant: " + message);
			desk.QueuePressingCallForChecks(desk.PressingOrderFor("chk_plant_paid"));
			var plantRing = desk.PendingRingsForChecks.Single(r => r.Kind == PlayerDesk.RingKind.Decision);
			Check(plantRing.Tries.Single() >= 600 && plantRing.Tries[0] < 660, "plant rings within the promised morning window");
			Before(plantRing.Tries[0]);
			Check(desk.PassTime(1, out _, stopForCallers: true) && desk.Calling == PlayerDesk.CallerAt.Phone, "plant rings through the desk wait");
			var plantCard = desk.PickUp(out _);
			Check(plantCard?.DecisionCallId != null && desk.AnsweredDecisionCalls.Count() == 1, "pickup opens a same-day plant decision");
			string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
			var savedDecision = JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(savedDecision, out message), "restored an answered call: " + message);
			float cash = desk.Label.cashReserves;
			Check(desk.ResolveDecisionCall(plantCard.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: true, out message) &&
				desk.Label.cashReserves == cash - 25f && desk.PressingOrderFor("chk_plant_paid").Arrives == due, "paid once and kept delivery: " + message);
			Check(!desk.ResolveDecisionCall(plantCard.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: true, out _), "the plant decision cannot be charged twice");

			NextDay();
			desk.QueuePressingCallForChecks(desk.PressingOrderFor("chk_plant_missed"));
			int misses = desk.RingsMissed, notes = desk.DoorNotes.Count;
			NextDay();
			Check(desk.PressingOrderFor("chk_plant_missed")?.Arrives == due.AddDays(7), "skipping the call window delays the run before it can arrive");
			Check(desk.RingsMissed == misses + 1 && !desk.AnsweredDecisionCalls.Any() && desk.DoorNotes.Count == notes &&
				!desk.Log.Any(line => line.Contains("chk_plant_missed")), "a missed plant call creates no callback, door note, or log entry");

			CallerCard PickUpIndustryCall(DecisionCallSaveData offer, int from, int cutoff) {
				desk.QueueIndustryCallForChecks(offer, from, cutoff);
				var ring = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == offer.Id);
				int minute = ring.Tries.Single() - 1;
				clock.RestoreClock(clock.CurrentDate, minute / 60, minute % 60);
				Check(desk.PassTime(1, out _, stopForCallers: true) && desk.Calling == PlayerDesk.CallerAt.Phone, $"{offer.Kind} rings through the desk wait");
				return desk.PickUp(out _);
			}

			NextDay();
			var custom = PickUpIndustryCall(new() { Id = "chk_custom", Kind = PlayerDesk.DecisionCallKind.CustomPressing,
				ContactId = "A church choir", Day = Today(), Cost = 100f, Quantity = 300 }, 10 * 60, 14 * 60);
			cash = desk.Label.cashReserves;
			int customStart = clock.CurrentHour * 60 + clock.CurrentMinute;
			Check(desk.ResolveDecisionCall(custom.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				desk.Label.cashReserves == cash + 85f && clock.CurrentHour * 60 + clock.CurrentMinute == customStart + 360 &&
				desk.CaptureState().IndustryJobs.Single(j => j.Kind == PlayerDesk.DecisionCallKind.CustomPressing).Quantity == 300,
				"custom pressing books the client payment, plant job, and director's time: " + message);

			NextDay();
			var studio = PickUpIndustryCall(new() { Id = "chk_dead_hours", Kind = PlayerDesk.DecisionCallKind.StudioDeadHours,
				ContactId = "chk_room", Day = Today(), Cost = 50f }, 13 * 60, 18 * 60);
			Check(desk.ResolveDecisionCall(studio.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				clock.DayStopMinute > clock.HardStopHour * 60 && desk.UsesDeadHours("chk_room", 23 * 60, 4, true) &&
				!desk.UsesDeadHours("other_room", 23 * 60, 4, true), "the reserved slot extends the day for the quoted room: " + message);
			NextDay();
			Check(!desk.UsesDeadHours("chk_room", 23 * 60, 4, true), "unused dead hours expire overnight");

			const string stripRecord = "chk_title_strips";
			var op = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Op);
			var batch = new PlayerDesk.ConsignmentLot { Placed = 10, Remaining = 8 };
			op.OnHand[stripRecord] = batch;
			desk.DebugSetPressStock(stripRecord, 0, 0, 25, 0f);
			var strips = PickUpIndustryCall(new() { Id = "chk_strips_fixed", Kind = PlayerDesk.DecisionCallKind.TitleStrips,
				ContactId = op.StopId, RecordId = stripRecord, Day = Today(), Cost = 12f }, 11 * 60, 11 * 60 + 15);
			cash = desk.Label.cashReserves;
			Check(desk.ResolveDecisionCall(strips.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				batch.Remaining == 8 && desk.Label.cashReserves == cash - 12f, "agreeing before cutoff keeps the stock while the errand runs past it: " + message);
			NextDay();
			desk.QueueIndustryCallForChecks(new() { Id = "chk_strips_missed", Kind = PlayerDesk.DecisionCallKind.TitleStrips,
				ContactId = op.StopId, RecordId = stripRecord, Day = Today(), Cost = 12f }, 11 * 60, 12 * 60);
			int stripLog = desk.Log.Count(line => line.Contains(stripRecord));
			NextDay();
			Check(batch.Remaining == 0 && !desk.AnsweredDecisionCalls.Any() &&
				desk.Log.Count(line => line.Contains(stripRecord)) == stripLog, "the operator pulls the batch after a silent miss");

			const string rackRecord = "chk_rack_carton";
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = rackRecord, title = "Rack Test Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single for rack and promo checks");
			desk.DebugSetPressStock(rackRecord, 600, 100, 700, 0f);
			var rack = PickUpIndustryCall(new() { Id = "chk_rack", Kind = PlayerDesk.DecisionCallKind.RackJobber,
				ContactId = desk.Label.homeRegion, RecordId = rackRecord, Day = Today(), Quantity = 500 }, 11 * 60, 15 * 60);
			cash = desk.Label.cashReserves;
			Check(desk.ResolveDecisionCall(rack.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				desk.StockFor(rackRecord).Remaining == 100 && desk.Label.cashReserves == cash, "rack placement takes inventory and waits for sell-through: " + message);
			var dj = PickUpIndustryCall(new() { Id = "chk_coded", Kind = PlayerDesk.DecisionCallKind.CodedDjPitch,
				ContactId = jocks[0].stationId, RecordId = rackRecord, Day = Today(), Quantity = 100 }, 15 * 60, 20 * 60);
			Check(desk.ResolveDecisionCall(dj.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				desk.StockFor(rackRecord).PromoRemaining == 0 && ChartManager.Instance.HasRecordedPayola(rackRecord),
				"the coded pitch uses the promo pool and creates a payola action: " + message);
			var rackJob = desk.CaptureState().IndustryJobs.Single(j => j.Kind == PlayerDesk.DecisionCallKind.RackJobber);
			while (Today() < rackJob.Until) NextDay();
			Check(!desk.CaptureState().IndustryJobs.Any(j => j.Kind == PlayerDesk.DecisionCallKind.RackJobber) &&
				desk.StockFor(rackRecord).Remaining > 100, "the jobber returns unsold copies after the two-week run");

			var repeatRecord = ChartManager.Instance.GetRecordRuntimeData(rackRecord);
			var repeatShops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToArray();
			PendingRing RequestRepeat(PlayerDesk.PlayerStop shop) {
				repeatRecord.regionalData[desk.Label.homeRegion].awareness = .40f;
				shop.LastVisitWeek = Math.Max(1, ChartManager.Instance.GetCurrentChartWeek());
				shop.OnHand[rackRecord] = new() { Placed = 10, Remaining = 1 };
				desk.QueueKnownReorderForChecks(shop, repeatRecord, shop.OnHand[rackRecord]);
				return desk.PendingRingsForChecks.Single(r => r.RepeatOrder && r.StopId == shop.StopId && r.RecordId == rackRecord);
			}
			Check(!desk.HireSecretary(out _), "a quiet office can't hire a secretary before repeat business justifies it");
			var lostA = RequestRepeat(repeatShops[0]);
			var lostB = RequestRepeat(repeatShops[1]);
			desk.QueueKnownReorderForChecks(repeatShops[0], repeatRecord, repeatShops[0].OnHand[rackRecord]);
			Check(desk.PendingRingsForChecks.Count(r => r.RepeatOrder && r.RecordId == rackRecord) == 2,
				"each low-stock batch queues one repeat order before the weekly roll");
			while (Today() <= Math.Max(lostA.Day, lostB.Day)) NextDay();
			Check(!desk.HasOpenCall(repeatShops[0].StopId, rackRecord) && !desk.SecretaryUnlocked && desk.SecretarySlips.Count == 0,
				"skipping the ring day loses the reorders at an empty desk without revealing them");
			desk.TouchStopForChecks(repeatShops[0]);
			desk.TouchStopForChecks(repeatShops[1]);
			Check(desk.SecretaryUnlocked && desk.RecentLostRepeatCopies == lostA.Qty + lostB.Qty,
				"two accounts disclose lost volume at their counters and make the hire available");
			desk.Label.cashReserves = 500f;
			Check(desk.HireSecretary(out message) && desk.HasSecretary && desk.Label.cashReserves == 500f - PlayerDesk.SecretaryWeeklyWage,
				"hiring pays one week's wages up front: " + message);
			var covered = RequestRepeat(repeatShops[2]);
			ToRingDay(covered);
			Before(covered.Tries[0]);
			var localStation = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Station);
			Check(desk.AskWhatsOnSurvey(localStation.StopId, out _) && desk.HasOpenCall(repeatShops[2].StopId, rackRecord) &&
				desk.SecretarySlips.Any(s => s.From.Contains(repeatShops[2].DisplayName)), "the secretary saves an order during a real errand and writes a pink slip");
			var staffSave = desk.CaptureState();
			var payroll = staffSave.Secretary.PaidThrough;
			staffSave.Secretary = JsonSerializer.Deserialize<SecretarySaveData>(
				JsonSerializer.Serialize(staffSave.Secretary, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(staffSave, out message) && desk.HasSecretary && desk.SecretarySlips.Count > 0 &&
				desk.CaptureState().Secretary.PaidThrough == payroll, "staff, pay date, and slips survive reload: " + message);
			var slip = desk.SecretarySlips[0];
			desk.FileSecretarySlip(slip.Id);
			Check(!desk.SecretarySlips.Any(s => s.Id == slip.Id) && desk.HasOpenCall(repeatShops[2].StopId, rackRecord),
				"filing a slip leaves the order on the books");
			desk.QueueIndustryCallForChecks(new() { Id = "chk_after_hours", Kind = PlayerDesk.DecisionCallKind.CustomPressing,
				ContactId = "An after-hours client", Day = Today(), Cost = 100f, Quantity = 300 }, 18 * 60, 20 * 60);
			var late = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == "chk_after_hours");
			Before(late.Tries[0]);
			Check(clock.SpendMinutes(15) && !desk.SecretarySlips.Any(s => s.From == "An after-hours client") &&
				!desk.AnsweredDecisionCalls.Any(c => c.Id == "chk_after_hours"), "calls after the clerk's shift still need the player");
			desk.Label.cashReserves = 500f;
			while (Today() < payroll.Value) NextDay();
			Check(desk.CaptureState().Secretary.PaidThrough == payroll + 7, "the secretary renews at the next weekly payday");

			GD.Print($"PHONE_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"PHONE_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
