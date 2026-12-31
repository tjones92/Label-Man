using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Staffing directive step C, the back room, through the real desk. Exit demonstration: send a partial shipment, then
/// reconcile the remainder, a return and a factored invoice without creating stock or money.
/// Also: the signed standing order and its exception, the clerk's pick tickets across a save, a bus express walk, a
/// damaged carton, a short remittance, overflow storage and the older-save grace.
///   --path . SimTools/BackRoomChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints BACK_ROOM_CHECKS_PASS / _FAIL.
/// </summary>
public partial class BackRoomChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit", single = "chk_back_room";
			Check(desk.FoundLabel("Back Room Checks", city, out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			void Weekday() { while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay(); }
			T RoundTrip<T>(T state) => JsonSerializer.Deserialize<T>(
				JsonSerializer.Serialize(state, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			bool Near(float a, float b) => Math.Abs(a - b) < .02f;

			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = single, title = "Back Room Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single to ship");
			desk.DebugSetPressStock(single, 500, 20, 520, 0f);
			desk.Label.cashReserves = 5000f;

			string shopId = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId;
			PlayerDesk.PlayerStop Shop(string id) => new[] { city, "chicago" }.SelectMany(desk.StopsInCity).Single(s => s.StopId == id);
			PlayerDesk.InboundCall Order(string id) => desk.OrdersAt(id, single).SingleOrDefault();
			// Put a shop's cash reorder on the line and pick it up at the desk.
			void Reorder(string id, int quantity) {
				Shop(id).LastVisitWeek = 1;
				desk.QueueRingForChecks(Shop(id), single);
				var ring = desk.PendingRingsForChecks.Single(r => r.StopId == id && r.RecordId == single);
				ring.Day = Today(); ring.Tries = new() { desk.NowMinute + 1 }; ring.Qty = quantity; ring.RepeatOrder = true;
				int answered = desk.RingsAnswered;
				Check(desk.PassTime(1, out message) && desk.RingsAnswered == answered + 1, $"a reorder for {quantity} is answered: {message}");
			}
			int Shelf(string id) => Shop(id).OnHand.TryGetValue(single, out var lot) ? lot.Remaining : 0;
			int InOffice() => desk.StockFor(single).Remaining + desk.ReservedOfficeCopies(single);
			int InTransit() => desk.OfficeShipments.Where(p => p.RecordId == single).Sum(p => p.Copies);

			// The back room and a clerk
			Check(!desk.StartCrewSearch(OfficeRole.ShippingClerk, out _), "a walk-up has no room for a shipping clerk");
			desk.Office.Storefront = true;
			Weekday();
			clock.RestoreClock(clock.CurrentDate, 9);
			float beforeAd = desk.Label.cashReserves;
			Check(desk.StartCrewSearch(OfficeRole.ShippingClerk, out message) && desk.Label.cashReserves == beforeAd - PlayerDesk.CrewSearchFee, message);
			int ready = desk.OfficeCrewRecruitment.ReadyDay;
			while (Today() < ready) NextDay();
			Weekday();
			var applicant = desk.OfficeCrewRecruitment.Applicants[0];
			Check(desk.SignCrewMember(applicant.Name, out message), message);
			while (Today() < desk.OfficeCrew(OfficeRole.ShippingClerk).StartDay) NextDay();
			desk.DebugSetPressStock(single, 500, 20, 520, 0f);
			Check(desk.SignStandingOrder(out message), message);

			// Standing order: inside the rule the clerk releases it alone.
			clock.RestoreClock(clock.CurrentDate, 9);
			float cash = desk.Label.cashReserves;
			Reorder(shopId, 75);
			Check(InOffice() + InTransit() == 500, "no copy is made or lost when the order lands on a ticket");
			for (int hour = 0; hour < 3 && InTransit() == 0; hour++) Check(desk.PassTime(1, out message), message);
			Check(InTransit() == 75 && desk.StockFor(single).Remaining == 425 && Order(shopId) == null &&
				Near(desk.Label.cashReserves, cash - PlayerDesk.LocalShipmentCharge) && desk.StockFor(single).PromoRemaining == 20,
				"the clerk packs and ships 75 under the standing order, paying the courier once");

			// Outside the rule: the day's total goes over.
			Reorder(shopId, 50);
			Check(desk.OfficeSignatureBasket().Single().Difference == "125 requested today, 25 over authority." &&
				desk.OfficePickTicketFor(Order(shopId)) == null && Order(shopId).ReservedCopies == 0,
				"a second order over the daily limit waits for a signature with the difference shown: " +
				desk.OfficeSignatureBasket().Single().Difference);

			// Partial shipment, saved halfway through the packing.
			clock.RestoreClock(clock.CurrentDate, 13);
			Check(desk.ReserveOfficeOrder(Order(shopId), 30, out message), message);
			Check(desk.HandOrderToBackRoom(Order(shopId), false, out message), message);
			clock.SpendMinutes(8);
			var midPack = desk.CaptureState();
			midPack.Secretary = RoundTrip(midPack.Secretary);
			midPack.InboundCalls = RoundTrip(midPack.InboundCalls);
			midPack.Inventory = RoundTrip(midPack.Inventory);
			int done = desk.Office.PickTickets.Single().MinutesDone, minuteThen = desk.NowMinute;
			var dateThen = clock.CurrentDate;
			Check(done > 0 && InTransit() == 75, $"the clerk is partway through the carton ({done}m)");
			Check(desk.RestoreState(midPack, out message) && desk.RestoreState(midPack, out message) &&
				desk.Office.PickTickets.Single().MinutesDone == done && Order(shopId).ReservedCopies == 30 &&
				InOffice() + InTransit() == 500, "restoring twice keeps one ticket, its minutes and one reservation");
			clock.RestoreClock(dateThen, minuteThen / 60, minuteThen % 60);
			clock.SpendMinutes(90);
			Check(desk.Office.PickTickets.Count == 0 && InTransit() == 105 && Order(shopId).RequestedQty == 20 &&
				Order(shopId).DispatchedCopies == 30 && InOffice() + InTransit() == 500,
				"thirty leave, twenty stay on back order, and every copy is still accounted for");

			int arrives = desk.OfficeShipments.Max(p => p.ArrivalDay);
			while (Today() < arrives) NextDay();
			Check(InTransit() == 0 && Shelf(shopId) > 0 && desk.StockFor(single).Remaining == 395,
				"both cartons are received and the free stock hasn't moved since they left");
			Check(Order(shopId).RequestedQty == 20 && desk.OfficeSignatureBasket().Single().Difference.StartsWith("Back order of 20"),
				"the split balance waits for a signature instead of following on its own");
			Check(desk.CancelOfficeBackOrder(Order(shopId), out message) && Order(shopId) == null &&
				desk.StockFor(single).Remaining == 395, "cancelling the remainder moves no stock and no money");

			// Bus express, walked to the depot by the owner.
			Weekday();
			clock.RestoreClock(clock.CurrentDate, 10);
			desk.RevokeStandingOrder();
			string farId = desk.StopsInCity("chicago").First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId;
			Reorder(farId, 40);
			Check(desk.ReserveOfficeOrder(Order(farId), 40, out message), message);
			var quote = desk.OfficeFreightQuote(farId, 40);
			int walking = desk.OwnerDispatchMinutes(Order(farId), false);
			Check(quote.Method == FreightMethod.BusExpress && walking == PlayerDesk.OfficePackingMinutes(40) + PlayerDesk.DepotRunMinutes,
				$"Chicago goes by bus: ${quote.Charge:F2}, {walking} minutes to pack and walk it");
			cash = desk.Label.cashReserves;
			int left = desk.NowMinute, sentOn = Today();
			Check(desk.DispatchOfficeOrder(Order(farId), out message) && desk.NowMinute == left + walking &&
				Near(desk.Label.cashReserves, cash - quote.Charge) && desk.OfficeShipments.Single().ArrivalDay > sentOn &&
				desk.StockFor(single).Remaining == 355, message);
			Check(desk.OfficeArrivalDay(quote, Today() * 1440 + 15 * 60) < desk.OfficeArrivalDay(quote, Today() * 1440 + 17 * 60) ||
				LocalSceneRoomService.Date(Today() + 1 + quote.TransitDays).DayOfWeek == DayOfWeek.Sunday, "a carton after four waits for tomorrow's bus");

			// A damaged carton is a written-off loss with one claim for the carriage.
			var parcel = desk.Office.Shipments.Single();
			desk.Office.Shipments[0] = parcel with { Damaged = 4 };
			while (Today() < parcel.ArrivalDay) NextDay();
			Check(Shelf(farId) == 36 && desk.Office.Claims.Single().Copies == 4 && desk.StockFor(single).Remaining == 355,
				"the shop signs for 36 of 40 and the four broken copies are documented, not restocked");
			int claim = desk.Office.Claims.Single().Number;
			cash = desk.Label.cashReserves;
			Check(desk.FileTransitClaim(claim, out message) && !desk.FileTransitClaim(claim, out _) &&
				Near(desk.Label.cashReserves, cash + quote.Charge), "the carriage comes back once: " + quote.Charge.ToString("F2"));

			// A dead lot comes back: copies by freight, no money for the records.
			Weekday();
			var lotBack = Shop(shopId).OnHand[single];
			lotBack.ReturnRequested = true;
			int onShelf = lotBack.Remaining, free = desk.StockFor(single).Remaining;
			cash = desk.Label.cashReserves;
			int scuffed = desk.ScuffedCopies(onShelf, shopId, single);
			Check(desk.AcceptReturn(shopId, single, out message) && !desk.AcceptReturn(shopId, single, out _) &&
				desk.StockFor(single).Remaining == free && desk.OfficeReturns.Single().Copies == onShelf - scuffed &&
				Near(desk.Label.cashReserves, cash - PlayerDesk.LocalShipmentCharge) && desk.Office.Papers.Any(p => p.Title == "Return receipt"), "the return is taken once: " + message);

			// A factored invoice, then a return against the carton it covered.
			clock.RestoreClock(clock.CurrentDate, 10);
			var oneStop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.OneStop);
			oneStop.OneStopUnlocked = true; oneStop.OneStopTrusted = true;
			desk.Label.wholesaleReceivables.Clear();
			desk.Label.outstandingWholesaleReceivables = 0f;
			Weekday();
			clock.RestoreClock(clock.CurrentDate, 10);
			// A record people are asking for, so the warehouse has room for the whole hundred.
			var known = desk.ReleasedRecords.Single(r => r.baseRecord.recordId == single);
			known.awareness = known.regionalData[desk.Label.homeRegion].awareness = .8f;
			Check(desk.SellCartonToOneStop(oneStop.StopId, single, 100, out message), message);
			float face = desk.Label.wholesaleReceivables.Single().Amount;
			cash = desk.Label.cashReserves;
			Check(desk.FactorReceivable(0, out message) && !desk.FactorReceivable(0, out _) &&
				desk.Label.wholesaleReceivables.Count == 0 && desk.Label.outstandingWholesaleReceivables < .01f &&
				desk.Label.cashReserves > cash && desk.Label.cashReserves <= cash + face * .85f + .02f,
				$"the ${face:F2} invoice is sold once, for less than its face");
			var carton = desk.PendingOneStopReturns().Single();
			free = desk.StockFor(single).Remaining; cash = desk.Label.cashReserves;
			scuffed = desk.ScuffedCopies(10, oneStop.StopId, single);
			Check(desk.ExerciseOneStopReturn(carton.SaleId, 10, out message), message);
			Check(desk.StockFor(single).Remaining == free && desk.OfficeReturns.Last().Copies == 10 - scuffed && desk.Label.cashReserves < cash &&
				desk.Label.cashReserves >= cash - PlayerDesk.LocalShipmentCharge - face * .1f - .02f && desk.Label.wholesaleReceivables.Count == 0 &&
				desk.Office.Papers.Any(p => p.Title == "Returned goods memo") && desk.Office.Papers.Any(p => p.Title == "Factoring slip"),
				$"ten come back, the credit is paid once from cash (${cash - desk.Label.cashReserves:F2}) and no invoice is revived");

			// A short remittance can be recovered once or closed, never more than was deducted.
			float written = desk.Label.lifetimeWholesaleWriteOffs;
			desk.RecordHouseShortPayment("chk_house", 100f, 80f);
			var shortfall = desk.Office.ShortPayments.Single();
			Check(Near(shortfall.Owed, 20f) && desk.PursueShortPayment(shortfall.Id, CollectionStage.Demanded, out message) &&
				!desk.PursueShortPayment(shortfall.Id, CollectionStage.WithCollector, out _), "one letter out at a time: " + message);
			int answer = desk.Office.ShortPayments.Single().AnswerDay;
			while (Today() < answer) NextDay();
			float recovered = written - desk.Label.lifetimeWholesaleWriteOffs;
			Check(desk.Office.ShortPayments.Count == 0 && (Near(recovered, 0f) || Near(recovered, 20f)),
				$"the demand is answered and the file closes (recovered ${recovered:F2})");

			// Storage: fees over the room's size, none on what an older save already held.
			desk.DebugSetPressStock(single, 6500, 0, 6500, 0f);
			Check(desk.OfficeOverflowWeekly == PlayerDesk.OverflowPerThousand && desk.StorageWarning() != null,
				"copies over 6,000 quote $2 a week per started thousand");
			var older = desk.CaptureState();
			older.Secretary = RoundTrip(older.Secretary);
			older.Secretary.OfficeVersion = 1;
			Check(desk.RestoreState(older, out message), message);
			do NextDay(); while (LocalSceneRoomService.Date(Today()).DayOfWeek != DayOfWeek.Monday);
			Check(desk.OfficeOverflowWeekly == 0f && desk.Office.Papers.All(p => p.Title != "Overflow storage"),
				"an older save's stock is stored without fees until it sells down");
			desk.DebugSetPressStock(single, 7600, 0, 7600, 0f);
			do NextDay(); while (LocalSceneRoomService.Date(Today()).DayOfWeek != DayOfWeek.Monday);
			Check(desk.Office.Papers.Any(p => p.Title == "Overflow storage"), "new overflow is charged on Monday");

			// The Saturday man.
			cash = desk.Label.cashReserves;
			float pay = desk.OfficePackerQuote().Pay;
			Check(pay >= 10f && desk.BookSaturdayPacker(out message) && !desk.BookSaturdayPacker(out _) &&
				Near(desk.Label.cashReserves, cash - pay), message);

			GD.Print($"BACK_ROOM_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"BACK_ROOM_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
