using System;
using System.Linq;
using Godot;

/// <summary>
/// Staffing directive §2 and §5, desk and paperwork, through the real desk: the In / For signature / Out baskets, the
/// routine batch and the order outside it, a label proof read against the signed split, the messenger, a call in from
/// town, moving lunch, and the stamp and last collection.
///   --path . SimTools/BasketChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints BASKET_CHECKS_PASS / _FAIL.
/// </summary>
public partial class BasketChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit", single = "chk_basket";
			Check(desk.FoundLabel("Basket Checks", city, out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			void Weekday() { while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay(); }
			bool Near(float a, float b) => Math.Abs(a - b) < .005f;

			Check(PlayerDesk.StampPrice(new GameDate(1963, 1, 6)) == .04f && PlayerDesk.StampPrice(new GameDate(1963, 1, 7)) == .05f,
				"a stamp is four cents until January 7, 1963 and five after");

			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = single, title = "Basket Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single to ship");
			desk.Office.Storefront = true;
			Weekday();
			clock.RestoreClock(clock.CurrentDate, 9);
			desk.Label.cashReserves = 5000f;
			Check(desk.StartCrewSearch(OfficeRole.ShippingClerk, out message), message);
			while (Today() < desk.OfficeCrewRecruitment.ReadyDay) NextDay();
			Weekday();
			Check(desk.SignCrewMember(desk.OfficeCrewRecruitment.Applicants[0].Name, out message), message);
			while (Today() < desk.OfficeCrew(OfficeRole.ShippingClerk).StartDay) NextDay();
			Weekday();
			desk.DebugSetPressStock(single, 1000, 20, 1020, 0f);
			clock.RestoreClock(clock.CurrentDate, 9);

			// The post
			Check(desk.PostingDay == Today(), "a letter written in the morning makes today's collection");
			clock.RestoreClock(clock.CurrentDate, 17, 30);
			Check(desk.PostingDay > Today() && desk.PostingNote().Contains("4¢"), "after five it waits for the next business day: " + desk.PostingNote());
			clock.RestoreClock(clock.CurrentDate, 9);

			var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToList();
			Check(shops.Count == 3, "three shops to take orders from");
			PlayerDesk.PlayerStop Shop(int i) => desk.StopsInCity(city).Single(s => s.StopId == shops[i].StopId);
			PlayerDesk.InboundCall Order(int i) => desk.OrdersAt(shops[i].StopId, single).SingleOrDefault();
			void Reorder(int i, int quantity) {
				Shop(i).LastVisitWeek = 1;
				desk.QueueRingForChecks(Shop(i), single);
				var ring = desk.PendingRingsForChecks.Single(r => r.StopId == shops[i].StopId && r.RecordId == single);
				ring.Day = Today(); ring.Tries = new() { desk.NowMinute + 1 }; ring.Qty = quantity; ring.RepeatOrder = true;
				Check(desk.PassTime(1, out message) && Order(i) != null, $"a reorder for {quantity} is on the book: {message}");
			}
			DeskPaper[] Tray(DeskTray tray) => desk.DeskBaskets().Where(p => p.Tray == tray).ToArray();

			Reorder(0, 40);
			Reorder(1, 50);
			Reorder(2, 160);
			var signing = Tray(DeskTray.ForSignature).Where(p => p.Kind == DeskPaperKind.ShipOrder).ToArray();
			Check(signing.Length == 3 && signing.Count(p => p.Routine) == 2 && desk.RoutineBatch().Count == 2,
				"two small reorders are routine; 160 copies is over the line and waits on its own");
			Check(signing.Select(p => p.Due).SequenceEqual(signing.Select(p => p.Due).OrderBy(d => d)), "oldest deadline first");
			var captured = desk.CaptureState();
			int before = desk.NowMinute;
			Check(desk.SignRoutineBatch(out message) && desk.NowMinute == before + PlayerDesk.BatchSignMinutes &&
				desk.Office.PickTickets.Count == 2, "one two-minute signature writes both pick tickets: " + message);
			Check(Tray(DeskTray.Out).Count(p => p.Kind == DeskPaperKind.PickTicket) == 2 && !desk.SignRoutineBatch(out _),
				"the tickets move to Out and can't be signed twice");
			string bigKey = PlayerDesk.OrderKey(Order(2));
			before = desk.NowMinute;
			Check(desk.SignOrderException(bigKey, out message) && desk.NowMinute == before + PlayerDesk.ExceptionSignMinutes &&
				desk.Office.PickTickets.Count == 3 && !desk.SignOrderException(bigKey, out _), "the big one takes five minutes, once: " + message);

			clock.RestoreClock(clock.CurrentDate, 9, 10);
			Check(desk.RestoreState(captured, out message), message);
			Check(desk.DeclineOrder(bigKey, out message) && Order(2) == null && desk.StockFor(single).Remaining == 1000,
				"declining takes the order off the book and keeps the copies: " + message);

			// Lunch
			var staffed = desk.CaptureState();
			staffed.Secretary.Employee = new OfficeEmployment { Person = new OfficeApplicant {
				Id = "chk_desk", Name = "Ruth Carver", Shift = OfficeShift.FullWeek, Wage = 60f, Switchboard = 7, Bookkeeping = 5, AdminSpeed = 5
			}, StartDay = Today(), Guarantee = 60f };
			staffed.Secretary.PaidThrough = Today() + 7;
			Check(desk.RestoreState(staffed, out message) && desk.OfficeStaffOnDuty, "a secretary on the front desk: " + message);
			clock.RestoreClock(clock.CurrentDate, 12, 15);
			Check(!desk.OfficeStaffOnDuty, "the desk is empty over the noon lunch");
			Check(desk.SetOfficeLunch(13 * 60, out message) && desk.OfficeStaffOnDuty && desk.OfficeCoverageToday.Contains("Lunch 1 PM"),
				"moving lunch to one covers the telephone at quarter past twelve: " + message);
			Check(!desk.SetOfficeLunch(9 * 60, out _), "lunch can't be moved to nine in the morning");

			// The label proof
			clock.RestoreClock(clock.CurrentDate, 9, 30);
			var fixture = desk.CaptureState();
			const string proofId = "chk_proof";
			fixture.PressOrders.Add(new() { RecordId = single, Quantity = 500, Cost = 100f,
				OrderedYear = clock.CurrentDate.year, OrderedMonth = clock.CurrentDate.month, OrderedDay = clock.CurrentDate.day,
				ArrivesYear = clock.CurrentDate.AddDays(10).year, ArrivesMonth = clock.CurrentDate.AddDays(10).month, ArrivesDay = clock.CurrentDate.AddDays(10).day });
			Check(desk.RestoreState(fixture, out message), message);
			var run = desk.PressingOrderFor(single);
			Check(run != null, "a run is at the plant");
			desk.QueueIndustryCallForChecks(new() {
				Id = proofId, Day = Today(), Kind = PlayerDesk.DecisionCallKind.LabelProof, RecordId = single,
				Lead = "The Other Side", SubjectId = "June Bell, E. Ford", Quantity = 500, Cost = 100, DelayDays = 7,
				PressOrderedDay = LocalSceneRoomService.Day(run.Ordered), PressArrivalDay = LocalSceneRoomService.Day(run.Arrives)
			}, 11 * 60, 15 * 60);
			var ringing = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == proofId);
			Check(clock.SpendMinutes(ringing.Tries[0] - desk.NowMinute + 15) && desk.OfficeProofs.Any(p => p.Id == proofId),
				"the printer's proof reaches the desk");
			var sheet = desk.CaptureState();
			int at = sheet.Secretary.Account.Proofs.FindIndex(p => p.Id == proofId);
			sheet.Secretary.Account.Proofs[at] = sheet.Secretary.Account.Proofs[at] with { PrintedCredit = "June Bell" };
			var sheetDate = clock.CurrentDate;
			int sheetMinute = desk.NowMinute;
			OfficeLabelProof Proof() => desk.OfficeProofs.Single(p => p.Id == proofId);
			void Sheet() {
				clock.RestoreClock(sheetDate, sheetMinute / 60, sheetMinute % 60);
				Check(desk.RestoreState(sheet, out message), "the proof is back in the basket: " + message);
			}

			Sheet();
			Check(Tray(DeskTray.ForSignature).Any(p => p.Kind == DeskPaperKind.Proof), "an unsigned proof sits in For signature");
			Check(desk.SignOfficeProof(proofId, out message, correct: true) && Proof().PrintedCredit == null, "writing in the split corrects it");

			Sheet();
			Check(desk.SignOfficeProof(proofId, out message) && Proof().PrintedCredit == "June Bell", "initialed as printed, the mistake stands");
			float cash = desk.Label.cashReserves;
			Check(desk.SendProofByMessenger(proofId, out message) && Near(desk.Label.cashReserves, cash - PlayerDesk.MessengerFee) &&
				!desk.DeliverOfficeProof(proofId, out _), "a messenger takes it for a dollar and a half: " + message);
			Check(clock.SpendMinutes(PlayerDesk.MessengerMinutes) && Proof().ReceivedMinute.HasValue &&
				desk.PressingOrderFor(single).Arrives == run.Arrives, "half an hour later the printer has it and the date holds");
			cash = desk.Label.cashReserves;
			while (desk.PressingOrderFor(single) != null) NextDay();
			NextDay();
			Check(Proof().Relabelled && desk.Office.Papers.Any(p => p.Title == "Relabelling invoice"),
				"the run arrives with a writer left off and is relabelled at the label's cost");

			Sheet();
			Check(desk.ReturnOfficeProof(proofId, out message) && Proof().Revision == 2 && Proof().PrintedCredit == null &&
				!desk.SignOfficeProof(proofId, out _), "returned for correction, revision two isn't ready yet: " + message);
			Check(clock.SpendMinutes(PlayerDesk.ProofRetypeMinutes) && desk.SignOfficeProof(proofId, out message),
				"twenty minutes later the new revision can be initialed: " + message);

			Sheet();
			Check(desk.HoldOfficeProof(proofId, out message) && Proof().Returned &&
				desk.PressingOrderFor(single).Arrives == run.Arrives.AddDays(7), "holding the job moves the run a week: " + message);

			// From town
			Sheet();
			var away = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop)
				.OrderByDescending(s => desk.LocalTravelMinutesTo(s.StopId)).First();
			Check(desk.TravelInTown(away.StopId, desk.DefaultTownMode(away.StopId), out message) && !desk.AtOfficeDesk, "out in town: " + message);
			Check(!desk.SignOfficeProof(proofId, out _), "no signature from across town");
			int ticketsBefore = desk.Office.PickTickets.Count;
			var routine = desk.RoutineBatch().FirstOrDefault(p => p.Kind == DeskPaperKind.ShipOrder);
			Check(routine != null && !desk.CallInRelease(routine.Key, out _), "nothing goes out until the office is rung");
			cash = desk.Label.cashReserves;
			Check(desk.RingTheOffice(out message) && desk.OnTheLineToTheOffice && Near(cash - desk.Label.cashReserves, PlayerDesk.PayPhoneFare),
				"a dime rings the office: " + message);
			Check(desk.CallInRelease(routine.Key, out message) && desk.Office.PickTickets.Count == ticketsBefore + 1,
				"a routine carton goes out on a telephoned word: " + message);
			Check(!desk.SignOrderException(bigKey, out _) && !desk.SignRoutineBatch(out _), "but nothing gets signed over the line");
			Check(desk.CallInInstructions(true, false, out message) && desk.OfficeEmployee.MailingFirst, "new instructions by telephone: " + message);
			Check(clock.SpendMinutes(1) && !desk.OnTheLineToTheOffice && !desk.CallInInstructions(false, false, out _), "once the clock moves, the call is over");
			cash = desk.Label.cashReserves;
			Check(desk.BringProofToOwner(proofId, true, out message) && Proof().PrintedCredit == null && Proof().SignedMinute.HasValue &&
				Near(cash - desk.Label.cashReserves, 2 * PlayerDesk.MessengerFee), "a messenger brings the proof to be initialed in town: " + message);
			Check(clock.SpendMinutes(15) && Proof().ReceivedMinute.HasValue, "and carries it to the printer");

			GD.Print($"BASKET_CHECKS_PASS ({checks})");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("BASKET_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}
}
