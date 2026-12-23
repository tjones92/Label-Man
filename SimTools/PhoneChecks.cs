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

	/// <summary>Lines past the second, the attendant's board, a caller on hold, and long distance. Runs on captures of its
	/// own, at 10:05 on the same day, and moves no days.</summary>
	private void CheckSwitchboard(PlayerDesk desk, TimeManager clock, PlayerSaveData replay, System.Collections.Generic.List<PlayerDesk.PlayerStop> shops, string city) {
		string message;
		int today = LocalSceneRoomService.Day(clock.CurrentDate);
		var shop = shops[0];
		PlayerSaveData Office(Action<OfficeAccount> set, bool frontDesk = true) {
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			Check(desk.RestoreState(replay, out message), "restore the office: " + message);
			var state = desk.CaptureState();
			state.PendingRings.Clear();
			state.InboundCalls.Clear();
			state.PressOrders.Clear();
			if (!frontDesk) { state.Secretary.Employee = null; state.Secretary.PaidThrough = null; }
			var account = state.Secretary.Account;
			account.Services = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			account.PlantCall = null;
			account.Relief = null;
			account.PlantOnSecondLine = account.KeepOrderLineClear = false;
			account.LineOneUntil = account.LineTwoUntil = account.OwnerBusyUntil = 0;
			set(account);
			return state;
		}
		void Load(PlayerSaveData state) {
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			Check(desk.RestoreState(state, out message), "restore the switchboard fixture: " + message);
		}
		int now = today * 1440 + 605;
		PendingRing Ring(int minute) {
			desk.QueueRingForChecks(shop, "chk_board");
			var ring = desk.PendingRingsForChecks.Single(r => r.RecordId == "chk_board");
			ring.Day = today;
			ring.Tries = new() { minute };
			return ring;
		}

		Check(PlayerDesk.PremisesLines(0) == 1 && PlayerDesk.PremisesLines(1) == 2 && PlayerDesk.PremisesLines(2) == 4 &&
			PlayerDesk.PremisesLines(3) == 6, "the room takes one line, the storefront two, the house four and the suite six");
		Load(Office(a => { }));
		desk.Label.cashReserves = 2000f;
		Check(!desk.SignPhoneServiceOrder(OfficePhoneService.ExtraLine, out _) && !desk.SignPhoneServiceOrder(OfficePhoneService.Board, out _),
			"the storefront takes no third line and no attendant's board");

		const OfficePhoneService suiteOrder = OfficePhoneService.ExtraLine | OfficePhoneService.Board;
		Load(Office(a => { a.Building = 3; a.ServiceOrder = new(suiteOrder, today); }));
		desk.Label.cashReserves = 2000f;
		float overhead = desk.OfficeMonthlyOverhead;
		Check(desk.PassTime(1, out message) && desk.OfficeLines == 3 && desk.OfficeBoard && desk.Label.cashReserves == 2000f - 140f &&
			desk.OfficeMonthlyOverhead == overhead + 39f, "a third line and a board cost $140 to connect and $39 a month");
		Check(desk.SignPhoneServiceOrder(OfficePhoneService.ExtraLine, out message), "a fourth line can be ordered after the third: " + message);
		Check(desk.RestoreState(desk.CaptureState(), out message) && desk.OfficeLines == 3 &&
			desk.Office.ServiceOrder.Services == OfficePhoneService.ExtraLine, "the extra line and the open order survive a reload");

		var threeLines = Office(a => { a.Building = 3; a.ExtraLines = 1; a.LineOneUntil = a.LineTwoUntil = now + 60; });
		Load(threeLines);
		Ring(606);
		int busy = desk.Office.BusyAttempts;
		Check(clock.SpendMinutes(3) && desk.Office.BusyAttempts == busy + 1 && !desk.HasOpenCall(shop.StopId, "chk_board"),
			"without hunting a busy listed number gives the shop a busy signal");
		threeLines.Secretary.Account.Services |= OfficePhoneService.Hunting;
		Load(threeLines);
		Ring(606);
		Check(clock.SpendMinutes(3) && desk.HasOpenCall(shop.StopId, "chk_board") && desk.OfficeLineBusy(3),
			"with hunting the call finds No. 3 and the front desk takes it");

		var clerkBusy = Office(a => {
			a.Building = 3;
			a.Crew.Clear();
			a.Crew.Add(new() { Role = OfficeRole.Distribution, Name = "Carl Dunn", Skills = new() { 50, 50, 50, 50, 50 },
				StartDay = today, PaidThrough = today + 7, Guarantee = 60f });
		});
		clerkBusy.Secretary.BusyUntil = now + 60;
		Load(clerkBusy);
		Ring(606);
		Check(clock.SpendMinutes(3) && !desk.HasOpenCall(shop.StopId, "chk_board"),
			"without a board a colleague can't reach the call while the front desk is talking");
		clerkBusy.Secretary.Account.Services |= OfficePhoneService.Board;
		Load(clerkBusy);
		Ring(606);
		Check(clock.SpendMinutes(3) && desk.HasOpenCall(shop.StopId, "chk_board") &&
			desk.SecretarySlips.Any(s => s.TakenBy == "Carl Dunn" && s.StopId == shop.StopId),
			"the board puts it through to the distribution man, who leaves the slip");

		var alone = Office(a => a.KeepOrderLineClear = true, frontDesk: false);
		Load(alone);
		Ring(605);
		int answered = desk.RingsAnswered;
		Check(desk.CallShopForStock(shop.StopId, out message) && desk.RingsAnswered == answered &&
			!desk.HasOpenCall(shop.StopId, "chk_board") && desk.Log.Take(6).Any(l => l.Contains("they hung up")),
			"a caller left holding through most of a fifteen-minute call hangs up: " + message);
		Load(alone);
		Ring(617);
		answered = desk.RingsAnswered;
		Check(desk.CallShopForStock(shop.StopId, out message) && desk.RingsAnswered == answered + 1 &&
			desk.HasOpenCall(shop.StopId, "chk_board") && desk.Office.OwnerBusyUntil == now + 20,
			"a caller who rings near the end holds, and is picked up when the owner hangs up");
		alone.Secretary.Account.Services = OfficePhoneService.SecondLine;
		Load(alone);
		Ring(617);
		Check(desk.CallShopForStock(shop.StopId, out message) && !desk.HasOpenCall(shop.StopId, "chk_board"),
			"with no key set there is no hold button, and the second call rings out");

		var other = DistanceModel.GetCityById("chicago");
		Check(other != null && desk.OfficeTollTo(city, 5) == 0f && desk.OfficeTollTo("cleveland", 5) == .75f &&
			desk.OfficeTollTo("chicago", 5) == 3f && desk.OfficeTollTo("nowhere-known", 3) == 1.8f,
			"across town is free, Cleveland bills the near rate from Detroit and Chicago the far one");
		clock.RestoreClock(clock.CurrentDate, 10, 5);
	}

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
				!desk.Log.Any(line => line.Contains("chk_plant_missed") && !line.Contains("Nothing came")), "a missed plant call creates no callback, door note, or log entry");
			Check(desk.PressingOrderFor("chk_plant_missed").ShownArrives == due && desk.Log.Any(line => line.Contains("Nothing came")),
				"the desk keeps the quoted date, and all it learns that morning is that nothing came");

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
			Check(!desk.StartOfficeSearch(OfficeRecruitingSource.Neighborhood, partTime: false, out _),
				"a quiet office can't recruit a full-time secretary before repeat business justifies it");
			var lostA = RequestRepeat(repeatShops[0]);
			var lostB = RequestRepeat(repeatShops[1]);
			desk.QueueKnownReorderForChecks(repeatShops[0], repeatRecord, repeatShops[0].OnHand[rackRecord]);
			Check(desk.PendingRingsForChecks.Count(r => r.RepeatOrder && r.RecordId == rackRecord) == 2,
				"each low-stock batch queues one repeat order before the weekly roll");
			while (Today() <= Math.Max(lostA.Day, lostB.Day)) NextDay();
			Check(!desk.HasOpenCall(repeatShops[0].StopId, rackRecord) && desk.SecretarySlips.Count == 0 && desk.SecretaryUnlocked,
				"an empty desk loses the reorders without creating named slips, but repeat demand unlocks a search");
			desk.TouchStopForChecks(repeatShops[0]);
			desk.TouchStopForChecks(repeatShops[1]);
			Check(desk.SecretaryUnlocked && desk.RecentLostRepeatCopies == lostA.Qty + lostB.Qty,
				"two accounts disclose lost volume at their counters and make the hire available");
			desk.Label.cashReserves = 500f;
			Check(desk.StartOfficeSearch(OfficeRecruitingSource.Classified, partTime: true, out message) &&
				desk.Label.cashReserves == 485f, "a delivered single qualifies for a part-time classified search: " + message);
			var search = desk.OfficeRecruitment;
			var applicant = search.Applicants.First(a => a.Shift == OfficeShift.Morning);
			Check(!desk.SignOfficeEmployment(applicant.Id, out _) &&
				!desk.StartOfficeSearch(OfficeRecruitingSource.Agency, partTime: true, out _) && desk.Label.cashReserves == 485f,
				"signing before replies arrive and posting a duplicate search both leave cash unchanged");
			while (Today() < search.ReadyDay) NextDay();
			var searchSave = JsonSerializer.Deserialize<PlayerSaveData>(
				JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(searchSave, out message) && desk.OfficeRecruitment.Applicants.Any(a => a == applicant),
				"applications survive save and restore with the quoted terms");
			repeatShops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToArray();
			float signingCost = desk.OfficeApplicantSigningCost(applicant);
			float cashBeforeHiring = desk.Label.cashReserves;
			Check(desk.SignOfficeEmployment(applicant.Id, out message) && desk.HasSecretary &&
				Math.Abs(desk.Label.cashReserves - (cashBeforeHiring - signingCost)) < .01f &&
				signingCost == applicant.SigningBonus && desk.OfficeEmployee.LastCheck == null &&
				desk.NextOfficeCheck == desk.OfficeEmployee.Guarantee,
				"signing charges only the bonus and schedules wages: " + message);
			var covered = RequestRepeat(repeatShops[2]);
			var startDay = desk.OfficeEmployee.StartDay;
			covered.Day = startDay;
			covered.Tries = new() { 550, 800 };
			desk.QueueRingForChecks(repeatShops[1], "chk_busy_line");
			var busy = Ring("chk_busy_line");
			busy.Day = startDay;
			busy.Tries = new() { 551 };
			ToRingDay(covered);
			desk.DebugSetPressStock(rackRecord, 100, 20, 120, 0f);
			int promo = desk.StockFor(rackRecord).PromoRemaining;
			Check(desk.AssignOfficeMailing(rackRecord, desk.Label.homeRegion, 3, out message) &&
				desk.StockFor(rackRecord).PromoRemaining == promo - 3 && desk.StockFor(rackRecord).Remaining == 100,
				"a signed mailing reserves three promo copies and leaves sellable stock alone: " + message);
			int beforeMail = desk.OfficeMailingInTray.MinutesLeft;
			Before(covered.Tries[0]);
			var localStation = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Station);
			Check(desk.AskWhatsOnSurvey(localStation.StopId, out _) && desk.HasOpenCall(repeatShops[2].StopId, rackRecord) &&
				desk.SecretarySlips.Any(s => s.From.Contains(repeatShops[2].DisplayName)), "the secretary saves an order during a real errand and writes a pink slip");
			Check(!desk.HasOpenCall(repeatShops[1].StopId, "chk_busy_line") && Ring("chk_busy_line") == null,
				"a second caller trying the occupied line gets no order or slip");
			Check(desk.OfficeMailingInTray is { MinutesLeft: > 0 } officeBatch && officeBatch.MinutesLeft < beforeMail &&
				desk.OfficeEmployee.ProductiveMinutes == beforeMail - officeBatch.MinutesLeft + PlayerDesk.PickUpMinutes,
				"the typist resumes the mailing after the call without spending the owner's time");
			var staffSave = desk.CaptureState();
			var payroll = staffSave.Secretary.PaidThrough;
			staffSave.Secretary = JsonSerializer.Deserialize<SecretarySaveData>(
				JsonSerializer.Serialize(staffSave.Secretary, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(staffSave, out message) && desk.HasSecretary && desk.SecretarySlips.Count > 0 &&
				desk.CaptureState().Secretary.PaidThrough == payroll, "staff, pay date, and slips survive reload: " + message);
			var slip = desk.SecretarySlips[0];
			Check(slip.Minute == 550 && slip.TakenBy == applicant.Name && slip.RecordId == rackRecord, "the restored slip names the employee, time and record");
			desk.FileSecretarySlip(slip.Id);
			Check(!desk.SecretarySlips.Any(s => s.Id == slip.Id) && desk.HasOpenCall(repeatShops[2].StopId, rackRecord),
				"filing a slip leaves the order on the books");
			Check(clock.SpendMinutes(desk.OfficeMailingInTray.MinutesLeft + PlayerDesk.PickUpMinutes) && desk.OfficeMailingInTray == null &&
				desk.CaptureState().PendingMailings.Count(m => m.RecordId == rackRecord) == 1,
				"the restored mailing dispatches exactly once after finishing the shift work");
			var mailed = desk.CaptureState().PendingMailings.Single(m => m.RecordId == rackRecord);
			var mailStatus = desk.MailingStatus(rackRecord, desk.Label.homeRegion);
			Check(mailStatus.Queued == 0 && mailStatus.Transit == mailed.StationIds.Count &&
				desk.MailableStationCount(rackRecord, desk.Label.homeRegion) == mailStatus.Unsent,
				"dispatched copies retain their station reservations after reload and are counted as in transit");
			desk.QueueIndustryCallForChecks(new() { Id = "chk_after_hours", Kind = PlayerDesk.DecisionCallKind.CustomPressing,
				ContactId = "An after-hours client", Day = Today(), Cost = 100f, Quantity = 300 }, 18 * 60, 20 * 60);
			var late = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == "chk_after_hours");
			Before(late.Tries[0]);
			Check(clock.SpendMinutes(15) && !desk.SecretarySlips.Any(s => s.From == "An after-hours client") &&
				!desk.AnsweredDecisionCalls.Any(c => c.Id == "chk_after_hours"), "calls after the clerk's shift still need the player");
			desk.Label.cashReserves = 500f;
			while (Today() < payroll.Value) NextDay();
			Check(desk.CaptureState().Secretary.PaidThrough == payroll + 7 && desk.OfficeEmployee.LastCheck?.CoversFrom == startDay &&
				desk.OfficeEmployee.LastCheck.Guarantee == desk.OfficeEmployee.Guarantee, "first check covers the completed week");
			desk.Label.cashReserves = 0f;
			while (Today() < payroll.Value + 6) NextDay();
			var payrollStop = clock.SkipDays(2);
			Check(Today() == payroll.Value + 7 && payrollStop?.title.Contains("Office payroll needs your signature") == true &&
				desk.OfficeEmployee.Paused && !desk.HasSecretary && !desk.OfficeStaffOnDuty, "calendar skip stops at a short check before the next shift");
			var legacy = desk.CaptureState();
			legacy.Secretary.Employee = null;
			legacy.Secretary.HiredDay = Today() - 6;
			legacy.Secretary.PaidThrough = Today() + 1;
			float legacyCash = desk.Label.cashReserves;
			Check(desk.RestoreState(legacy, out _) && desk.HasSecretary && desk.OfficeEmployee.Person.Shift == OfficeShift.Legacy &&
				desk.Label.cashReserves == legacyCash, "an old paid-through hire converts without a new debit");
			NextDay();
			Check(desk.OfficeEmployee.Paused && desk.Label.cashReserves == legacyCash, "the old schedule pauses when the prepaid week ends");

			desk.DismissSecretary();
			desk.Label.cashReserves = 2000f;
			Check(desk.SignStorefrontLease(out message), message);
			int handover = desk.Office.MoveDay.Value;
			Check(desk.RestoreState(desk.CaptureState(), out message) && desk.Office.MoveDay == handover &&
				!desk.Office.Storefront && desk.OfficeRent == 45 && desk.StorefrontMoveQuote == 145 &&
				!desk.SignStorefrontLease(out _), "pending Detroit lease keeps the room until handover and cannot be signed twice");
			while (Today() < handover) NextDay();
			float beforeMove = desk.Label.cashReserves;
			float moveQuote = desk.StorefrontMoveQuote;
			Check(desk.PassTime(1, out _) && desk.Office.Storefront && desk.Label.cashReserves == beforeMove - moveQuote,
				"the signed storefront lease takes effect at handover with one deposit and moving charge");
			Check(desk.RestoreState(desk.CaptureState(), out message) && desk.Office.MoveDay == null &&
				desk.Office.RentDeposit == 120 && desk.OfficeRent == 120 && desk.OfficeMonthlyOverhead == 155 &&
				!desk.SignStorefrontLease(out _), "only the storefront rent and base overhead remain after reload");
			const OfficePhoneService newService = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			Check(desk.SignPhoneServiceOrder(newService, out message) && !desk.OfficeSecondLine, "the second number stays out of service until installation");
			int install = desk.Office.ServiceOrder.Day;
			var beforeInstall = desk.CaptureState();
			Check(desk.RestoreState(beforeInstall, out message) && desk.Office.ServiceOrder.Day == install, "service order survives reload");
			while (Today() < install) NextDay();
			float beforeConnect = desk.Label.cashReserves;
			Check(desk.PassTime(1, out _) && desk.OfficeSecondLine && desk.OfficeKeySet &&
				desk.Label.cashReserves == beforeConnect - 55 && desk.Office.ServiceOrder == null,
				"the installer connects both services and takes one check for $55");

			// Repeat the same five-minute plant conversation and the same shop call on each telephone setup.
			while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay();
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			var replay = desk.CaptureState();
			replay.PendingRings.Clear();
			replay.Secretary.Employee = new OfficeEmployment {
				Person = new() { Id = "ruth-check", Name = "Ruth Bell", Shift = OfficeShift.FullWeek, Wage = 65f, Switchboard = 8 },
				StartDay = Today(), Guarantee = 65f
			};
			replay.Secretary.PaidThrough = Today() + 7;
			var ordered = clock.CurrentDate.AddDays(-1);
			var plated = clock.CurrentDate.AddDays(1);
			var queued = clock.CurrentDate.AddDays(2);
			var arrives = clock.CurrentDate.AddDays(4);
			replay.PressOrders.Add(new() { RecordId = rackRecord, Quantity = 500, Cost = 100,
				OrderedYear = ordered.year, OrderedMonth = ordered.month, OrderedDay = ordered.day,
				MailedYear = clock.CurrentDate.year, MailedMonth = clock.CurrentDate.month, MailedDay = clock.CurrentDate.day,
				PlatingYear = plated.year, PlatingMonth = plated.month, PlatingDay = plated.day,
				QueueYear = queued.year, QueueMonth = queued.month, QueueDay = queued.day,
				ArrivesYear = arrives.year, ArrivesMonth = arrives.month, ArrivesDay = arrives.day });
			foreach (var (service, bookRelief) in new[] {
				(OfficePhoneService.None, false), (OfficePhoneService.SecondLine, false), (newService, false), (OfficePhoneService.SecondLine, true)
			}) {
				clock.RestoreClock(clock.CurrentDate, 10, 5);
				replay.Secretary.Account.Services = service;
				replay.Secretary.Account.PlantOnSecondLine = service != OfficePhoneService.None;
				Check(desk.RestoreState(replay, out message), "restore Wednesday's schedule for " + service);
				if (bookRelief) {
					clock.RestoreClock(clock.CurrentDate, 8, 55);
					float beforeRelief = desk.Label.cashReserves;
					float reliefPay = desk.OfficeReliefQuote(afternoon: false).Pay;
					Check(desk.SignOfficeRelief(afternoon: false, out message) && desk.Label.cashReserves == beforeRelief - reliefPay,
						"relief coverage on No. 1 is booked and paid before the shift: " + message);
					Check(clock.SpendMinutes(70), "advance to the scheduled plant call");
				}
				var shop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
				desk.QueueRingForChecks(shop, "chk_same_schedule");
				var shopRing = Ring("chk_same_schedule");
				shopRing.Day = Today();
				shopRing.Tries = new() { 606 };
				Check(desk.AssignOfficePlantCall(out message), message);
				var beforeAttempt = desk.CaptureState();
				Check(clock.SpendMinutes(3), "the proprietor spends three minutes away from the desk");
				int messages = desk.OfficeCallbacks.Count();
				Check(messages == (service == newService ? 1 : 0) && desk.HasOpenCall(shop.StopId, shopRing.RecordId) == bookRelief,
					"one busy clerk needs the key set to take a message, while a second person takes the full order");
				var midCall = desk.CaptureState();
				Check(desk.RestoreState(midCall, out message) && desk.RestoreState(midCall, out message), "the connected call restores twice");
				Check(clock.SpendMinutes(5) && Math.Abs(desk.UnbilledOfficeTolls - 3f) < .01f, "the resumed plant conversation posts one $3 toll");
				if (service == newService) {
					var callback = desk.OfficeCallbacks.Single();
					Check(desk.ReturnOfficeOrderCall(callback.Id, out message) && desk.HasOpenCall(shop.StopId, shopRing.RecordId),
						"calling back turns the message into the ordinary order: " + message);
					clock.RestoreClock(clock.CurrentDate, 10, 5);
					Check(desk.RestoreState(beforeAttempt, out message), message);
					for (int i = 0; i < 8; i++) clock.SpendMinutes(1);
					Check(desk.OfficeCallbacks.Single().Id == callback.Id && desk.UnbilledOfficeTolls == 3f &&
						desk.NowMinute == 613, "minute steps and a long errand produce the same slip, minutes and toll");
				}
			}
			CheckSwitchboard(desk, clock, replay, shops, city);

			clock.RestoreClock(clock.CurrentDate, 10, 5);
			Check(desk.RestoreState(replay, out message), message);
			desk.QueueIndustryCallForChecks(new() {
				Id = "chk_proof", Day = Today(), Kind = PlayerDesk.DecisionCallKind.LabelProof, RecordId = rackRecord,
				Lead = "The Other Side", SubjectId = "June Bell", Quantity = 500, Cost = 100, DelayDays = 7,
				PressOrderedDay = LocalSceneRoomService.Day(ordered), PressArrivalDay = LocalSceneRoomService.Day(arrives)
			}, 11 * 60, 15 * 60);
			var proofRing = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == "chk_proof");
			Before(proofRing.Tries[0]);
			Check(clock.SpendMinutes(15) && desk.OfficeProofs.Single().SignedMinute == null,
				"the clerk puts the corrected credit in the signature basket");
			var withProof = desk.CaptureState();
			var proofDate = clock.CurrentDate;
			int proofReceived = desk.NowMinute;
			var run = desk.PressingOrderFor(rackRecord);
			Check(desk.SignOfficeProof("chk_proof", out message) && !desk.SignOfficeProof("chk_proof", out _),
				"the owner initials the revision once");
			var signedProof = desk.CaptureState();
			Check(desk.RestoreState(signedProof, out message) && desk.DeliverOfficeProof("chk_proof", out message) &&
				!desk.DeliverOfficeProof("chk_proof", out _) && desk.PressingOrderFor(rackRecord).Arrives == run.Arrives,
				"the restored signature keeps the slot only after the printer receives it");

			clock.RestoreClock(proofDate, proofReceived / 60, proofReceived % 60);
			Check(desk.RestoreState(withProof, out message), message);
			var nearbyShop = shops.OrderBy(s => desk.LocalTravelMinutesTo(s.StopId)).First();
			Check(desk.TravelInTown(nearbyShop.StopId, desk.DefaultTownMode(nearbyShop.StopId), out message), message);
			int returnMinutes = desk.LocalTravelMinutesTo(PlayerDesk.TownOffice);
			var returnBus = desk.TownTravelQuote(PlayerDesk.TownOffice, PlayerDesk.TownMode.Bus);
			bool takeBus = returnBus.Minutes < returnMinutes && desk.Label.cashReserves >= returnBus.Fare;
			if (takeBus) returnMinutes = returnBus.Minutes;
			var stop = clock.SkipDays(1);
			Check(stop?.title.Contains("Leave for the office now") == true && clock.CurrentDate == proofDate &&
				desk.NowMinute == desk.OfficeProofs.Single().Cutoff - 1 - 20 - returnMinutes,
				"calendar skip stops across town at the last minute to leave, initial and deliver");
			Check(desk.TravelInTown(PlayerDesk.TownOffice, takeBus ? PlayerDesk.TownMode.Bus : desk.DefaultTownMode(PlayerDesk.TownOffice), out message) &&
				desk.SignOfficeProof("chk_proof", out message) && desk.DeliverOfficeProof("chk_proof", out message) &&
				desk.OfficeProofs.Single().ReceivedMinute == desk.OfficeProofs.Single().Cutoff - 1,
				"leaving at the warning reaches the printer one minute before cutoff");

			clock.RestoreClock(proofDate, proofReceived / 60, proofReceived % 60);
			Check(desk.RestoreState(signedProof, out message), message);
			stop = clock.SkipDays(1);
			Check(stop?.title.Contains("Act now") == true && clock.CurrentDate == proofDate &&
				desk.NowMinute == desk.OfficeProofs.Single().Cutoff - 1 - 15,
				"a signed proof needs delivery time alone");
			var warnedProof = desk.CaptureState();
			Check(desk.RestoreState(warnedProof, out message), message);
			clock.SkipDays(1);
			Check(clock.CurrentDate == proofDate.AddDays(1) && desk.OfficeProofs.Single().Returned,
				"the same warning does not block a second skip after restoring");

			clock.RestoreClock(proofDate, proofReceived / 60, proofReceived % 60);
			Check(desk.RestoreState(withProof, out message), message);
			Check(clock.SpendMinutes(desk.OfficeProofs.Single().Cutoff - 20 - desk.NowMinute),
				"wait until there is no longer time to initial and deliver");
			clock.SkipDays(1);
			Check(clock.CurrentDate == proofDate.AddDays(1) && desk.OfficeProofs.Single().Returned &&
				desk.PressingOrderFor(rackRecord).Arrives == arrives.AddDays(7),
				"skip passes an impossible deadline and moves the actual pressing order once");

			clock.RestoreClock(clock.CurrentDate, 9);
			var shippingFixture = desk.CaptureState();
			shippingFixture.InboundCalls.Clear();
			shippingFixture.PendingRings.Clear();
			shippingFixture.PressOrders.RemoveAll(press => press.RecordId == rackRecord);
			shippingFixture.Inventory.RemoveAll(stock => stock.RecordId == rackRecord);
			shippingFixture.Inventory.Add(new() { RecordId = rackRecord, Remaining = 100, PromoRemaining = 12, TotalPressed = 112 });
			shippingFixture.Runner = new PlayerRunnerSaveData();
			Check(desk.RestoreState(shippingFixture, out message), message);
			desk.Label.cashReserves = 1000f;
			string deliveryStopId = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId;
			PlayerDesk.PlayerStop DeliveryShop() => desk.StopsInCity(city).Single(s => s.StopId == deliveryStopId);
			DeliveryShop().OnHand.Remove(rackRecord);
			desk.QueueRingForChecks(DeliveryShop(), rackRecord);
			PendingRing DeliveryRing() => desk.PendingRingsForChecks.Single(r => r.StopId == deliveryStopId && r.RecordId == rackRecord);
			var reorder = DeliveryRing();
			reorder.Day = Today();
			reorder.Tries = new() { 9 * 60 + 1 };
			reorder.Qty = 75;
			reorder.RepeatOrder = true;
			Check(desk.PassTime(1, out message), message);
			PlayerDesk.InboundCall ShippingOrder() => desk.OrdersAt(deliveryStopId, rackRecord).Single();
			Check(desk.ReserveOfficeOrder(ShippingOrder(), 60, out message) &&
				desk.OfficeSellableCopiesOnSite(rackRecord) == 100 && desk.StockFor(rackRecord).Remaining == 40 &&
				desk.StockFor(rackRecord).PromoRemaining == 12 && !desk.OfficeShipments.Any(),
				"reserving sixty leaves forty free, one hundred on site, and the promo pool intact");
			T RoundTrip<T>(T state) => JsonSerializer.Deserialize<T>(
				JsonSerializer.Serialize(state, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			var reservation = desk.CaptureState();
			reservation.InboundCalls = RoundTrip(reservation.InboundCalls);
			reservation.Inventory = RoundTrip(reservation.Inventory);
			var reservationDate = clock.CurrentDate;
			int reservedAt = desk.NowMinute;
			Check(desk.HandCartonToRunner(rackRecord, 100, out message) && desk.RunnerCartonRemaining == 40 &&
				!desk.HandCartonToRunner(rackRecord, 1, out _) && ShippingOrder().ReservedCopies == 60,
				"the runner can take only the forty unreserved copies");

			clock.RestoreClock(reservationDate, reservedAt / 60, reservedAt % 60);
			Check(desk.RestoreState(reservation, out message) && ShippingOrder().ReservedCopies == 60 &&
				desk.CancelOfficeReservation(ShippingOrder(), out message) && !desk.CancelOfficeReservation(ShippingOrder(), out _) &&
				desk.StockFor(rackRecord).Remaining == 100 && ShippingOrder().RequestedQty == 75,
				"cancelling the restored reservation releases all sixty exactly once and leaves the order open");
			Check(desk.ReserveOfficeOrder(ShippingOrder(), 60, out message), message);
			float beforeDispatch = desk.Label.cashReserves;
			Check(desk.DispatchOfficeOrder(ShippingOrder(), out message) && !desk.DispatchOfficeOrder(ShippingOrder(), out _) &&
				desk.OfficeSellableCopiesOnSite(rackRecord) == 40 && desk.OfficeShipments.Single().Copies == 60 &&
				ShippingOrder().RequestedQty == 15 && desk.Label.cashReserves == beforeDispatch - PlayerDesk.LocalShipmentCharge &&
				!DeliveryShop().OnHand.ContainsKey(rackRecord),
				"partial dispatch charges once and leaves forty in the office, sixty in transit, and fifteen on back order");
			var onTheRoad = desk.CaptureState();
			onTheRoad.Secretary = RoundTrip(onTheRoad.Secretary);
			onTheRoad.InboundCalls = RoundTrip(onTheRoad.InboundCalls);
			onTheRoad.Inventory = RoundTrip(onTheRoad.Inventory);
			Check(desk.RestoreState(onTheRoad, out message) && desk.RestoreState(onTheRoad, out message) &&
				desk.OfficeShipments.Single().Copies == 60, "a courier receipt restores twice without doubling the shipment");
			int deliveryDay = desk.OfficeShipments.Single().ArrivalDay;
			while (Today() < deliveryDay) NextDay();
			Check(!desk.OfficeShipments.Any() && DeliveryShop().OnHand[rackRecord].Remaining == 60 &&
				desk.StockFor(rackRecord).Remaining == 40 && ShippingOrder().RequestedQty == 15,
				"receipt puts the sixty copies on the shop shelf and leaves the balance open");
			Check(desk.ReserveOfficeOrder(ShippingOrder(), 15, out message) &&
				desk.CancelOfficeBackOrder(ShippingOrder(), out message) && !desk.HasOpenCall(deliveryStopId, rackRecord) &&
				desk.StockFor(rackRecord).Remaining == 40 && DeliveryShop().OnHand[rackRecord].Remaining == 60,
				"cancelling the balance releases its new reservation without undoing the received carton");

			desk.QueueRingForChecks(DeliveryShop(), rackRecord);
			reorder = DeliveryRing();
			reorder.Day = Today();
			reorder.Tries = new() { desk.NowMinute + 1 };
			reorder.RepeatOrder = true;
			Check(desk.PassTime(1, out message) && desk.ReserveOfficeOrder(ShippingOrder(), 1, out message), message);
			int expires = ChartManager.Instance.GetCurrentChartWeek() + 1;
			ShippingOrder().ExpiresWeek = expires;
			while (ChartManager.Instance.GetCurrentChartWeek() < expires) NextDay();
			Check(!desk.HasOpenCall(deliveryStopId, rackRecord) && desk.StockFor(rackRecord).Remaining == 40,
				"an expired order automatically returns its unshipped reservation to available stock");

			desk.QueueDjRingForChecks(jocks[1].stationId, region.regionId, rackRecord);
			var djRing = desk.PendingRingsForChecks.Single(r => r.Kind == PlayerDesk.RingKind.DjCallback && r.StationId == jocks[1].stationId);
			djRing.Day = Today();
			djRing.Tries = new() { desk.NowMinute + 37 };
			int ringMinute = djRing.Tries[0], ringDay = Today();
			Check(desk.AtOfficeDesk && clock.SkipDays(2)?.eventType == EventType.IncomingCall &&
				Today() == ringDay && desk.NowMinute == ringMinute && desk.Calling == PlayerDesk.CallerAt.Phone,
				"calendar stops at the DJ’s scheduled minute with the phone still ringing");
			Check(desk.RestoreState(desk.CaptureState(), out message) && desk.Calling == PlayerDesk.CallerAt.Phone,
				"the ringing DJ survives reload");
			var conversation = desk.PickUp(out message)?.DjConversation;
			Check(conversation != null && conversation == desk.ActiveCall && conversation.stage == CallStage.Open &&
				conversation.recordId == rackRecord && conversation.entry.shiftKnown && conversation.transcript[0].text.Contains("Rack Test Single"),
				"pickup opens the named DJ’s conversation on the mailed single");
			desk.EndCall(conversation);
			var djStation = jocks[0];
			var mailedRecord = ChartManager.Instance.GetRecordRuntimeData(rackRecord).baseRecord;
			var contact = desk.Rolodex.Single(e => e.stationId == djStation.stationId);
			desk.DebugServiceStation(rackRecord, djStation.stationId, .5f, ServicingSource.Mailed);
			mailedRecord.hookStrength = mailedRecord.productionQuality = 0;
			Check(!desk.InterestedInMailing(djStation, rackRecord), "a weak listening score cannot generate a callback");
			mailedRecord.hookStrength = mailedRecord.productionQuality = 1;
			var admitted = Enum.GetValues<Genre>().Where(g => ChartManager.Instance.FormatAdmittanceFor(g, djStation, clock.CurrentDate.year) >= .30f);
			mailedRecord.primaryGenre = admitted.OrderByDescending(g => ChartManager.Instance.GetDeejay(djStation.leadDjId).GenreAffinity(g)).First();
			Check(desk.InterestedInMailing(djStation, rackRecord), "a strong record in the DJ’s format can earn a call");
			contact.mailingRecordId = rackRecord;
			Check(desk.RestoreState(desk.CaptureState(), out message), message);
			contact = desk.Rolodex.Single(e => e.stationId == djStation.stationId);
			var shift = RolodexShifts.ShiftOf(ChartManager.Instance.GetDeejay(contact.djId));
			clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(shift).From, 30);
			var reply = desk.PlaceCall(contact, contact.mailingRecordId, out message);
			Check(reply?.stage == CallStage.Open && contact.mailingRecordId == null && reply.transcript[0].text.Contains("Thanks for calling back"),
				"an on-shift return call survives reload, skips screening and acknowledges the record");
			desk.EndCall(reply);

			GD.Print($"PHONE_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"PHONE_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
