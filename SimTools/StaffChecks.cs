using System;
using System.Linq;
using Godot;

/// <summary>
/// Staffing directive §3 and §7, the staff items, through the real desk: the four desk priorities, the hiring letter and
/// authority card, introductions by consent, the office manager, one bought review, release, notice and resignation,
/// changed credit terms, the engineer's repairs, bookings and mixes, a rehearsal, the trade issue and stock date, and the
/// 1960 broadcast law.
///   --path . SimTools/StaffChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints STAFF_CHECKS_PASS / _FAIL.
/// </summary>
public partial class StaffChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit", single = "chk_staff";
			Check(desk.FoundLabel("Staff Checks", city, out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void Morning() => clock.RestoreClock(clock.CurrentDate, 9);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			void Weekday() { while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay(); Morning(); }
			void Until(DayOfWeek day) { do NextDay(); while (LocalSceneRoomService.Date(Today()).DayOfWeek != day); }
			bool Paper(string title) => desk.Office.Papers.Any(p => p.Title == title);

			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = single, title = "Staff Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single to promote");
			desk.Office.Storefront = true;
			for (int i = 0; i < 4; i++) NextDay();
			Weekday();
			desk.Label.cashReserves = 20000f;

			var staffed = desk.CaptureState();
			staffed.Secretary.Employee = new OfficeEmployment { Person = new OfficeApplicant {
				Id = "chk_desk", Name = "Ruth Carver", Shift = OfficeShift.FullWeek, Wage = 70f, Switchboard = 7, Bookkeeping = 7,
				AdminSpeed = 5, Loyalty = 8
			}, StartDay = Today(), Guarantee = 70f };
			staffed.Secretary.PaidThrough = Today() + 30;
			Check(desk.RestoreState(staffed, out message) && desk.OfficeStaffOnDuty, "a secretary on the front desk: " + message);
			OfficeEmployment Hand() => desk.OfficeEmployee;

			float cash;

			// Four priorities
			Check(desk.OfficeDuties.SequenceEqual(PlayerDesk.DefaultDuties), "the telephone comes first, then accounts, mail and packing");
			Check(desk.MoveOfficeDuty(OfficeDuty.Mail, -1, out message) && desk.MoveOfficeDuty(OfficeDuty.Mail, -1, out message) &&
				desk.OfficeDuties[0] == OfficeDuty.Mail && Hand().MailingFirst, "the mail can be moved to the top: " + message);
			Check(!desk.MoveOfficeDuty(OfficeDuty.Mail, -1, out _), "and no higher");
			Check(desk.MoveOfficeDuty(OfficeDuty.Packing, -1, out message) && desk.OfficeDuties[2] == OfficeDuty.Packing, "packing can outrank the accounts: " + message);
			var ordered = desk.CaptureState();
			Check(desk.SetOfficeInstructions(false, false, out message) && !Hand().MailingFirst &&
				desk.OfficeDuties.ToList().IndexOf(OfficeDuty.Mail) == desk.OfficeDuties.ToList().IndexOf(OfficeDuty.Phones) + 1, "the old two-way order still works: " + message);
			Check(desk.RestoreState(ordered, out message) && desk.OfficeDuties[0] == OfficeDuty.Mail, "the order is saved: " + message);

			// The authority card
			Check(desk.DeskBaskets().Any(p => p.Kind == DeskPaperKind.AuthorityCard), "an uncountersigned card waits for signature");
			desk.Office.Claims.Add(new OfficeTransitClaim(901, desk.StopsInCity(city).First().StopId, single, 5, 3f, Today()));
			Check(clock.SpendMinutes(30) && desk.Office.Claims.Count == 1, "without a card the claim waits for the owner");
			Check(!desk.SignAuthorityCard(new[] { OfficeAuthority.Messenger }, 0f, out _), "a messenger needs money on the card");
			Check(!desk.SignAuthorityCard(new[] { OfficeAuthority.Relief }, 0f, out _), "only a manager books relief");
			Check(desk.SignAuthorityCard(new[] { OfficeAuthority.Claims }, 3f, out message) && Paper("Authority card") &&
				desk.DeskBaskets().All(p => p.Kind != DeskPaperKind.AuthorityCard), "countersigned: " + message);
			Check(clock.SpendMinutes(30) && desk.Office.Claims.Count == 0, "and then the claim is filed without asking");

			// The rest of the card: a reminder, a statement and a messenger
			desk.Office.ShortPayments.Add(new OfficeShortPayment { Id = "chk_remind", House = "Acme Distributing", DistributorId = "chk", Face = 100f, Owed = 9f, Day = Today() });
			Morning();
			Check(desk.SignAuthorityCard(new[] { OfficeAuthority.Reminders, OfficeAuthority.Statements, OfficeAuthority.Messenger }, 3f, out message) &&
				clock.SpendMinutes(90), message);
			Check(desk.Office.ShortPayments.Single(s => s.Id == "chk_remind") is { Stage: CollectionStage.Reminded, AnswerDay: > 0 }, "a friendly reminder goes out on the card");
			Check(!desk.StatementOutOfDate(single), "and the royalty statement is drawn");
			desk.Office.ShortPayments.Clear();
			Morning();
			clock.RestoreClock(clock.CurrentDate, 9, 30);
			var fixture = desk.CaptureState();
			fixture.PressOrders.Add(new() { RecordId = single, Quantity = 500, Cost = 100f,
				OrderedYear = clock.CurrentDate.year, OrderedMonth = clock.CurrentDate.month, OrderedDay = clock.CurrentDate.day,
				ArrivesYear = clock.CurrentDate.AddDays(10).year, ArrivesMonth = clock.CurrentDate.AddDays(10).month, ArrivesDay = clock.CurrentDate.AddDays(10).day });
			Check(desk.RestoreState(fixture, out message), message);
			var run = desk.PressingOrderFor(single);
			const string proofId = "chk_proof";
			desk.QueueIndustryCallForChecks(new() {
				Id = proofId, Day = Today(), Kind = PlayerDesk.DecisionCallKind.LabelProof, RecordId = single,
				Lead = "The Other Side", SubjectId = "June Bell, E. Ford", Quantity = 500, Cost = 100, DelayDays = 7,
				PressOrderedDay = LocalSceneRoomService.Day(run.Ordered), PressArrivalDay = LocalSceneRoomService.Day(run.Arrives)
			}, 11 * 60, 15 * 60);
			var ringing = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == proofId);
			Check(clock.SpendMinutes(ringing.Tries[0] - desk.NowMinute + 15) && desk.SignOfficeProof(proofId, out message), "a proof is initialed and left on the desk: " + message);
			cash = desk.Label.cashReserves;
			Check(clock.SpendMinutes(15 * 60 - desk.NowMinute) && desk.OfficeProofs.Single(p => p.Id == proofId).ReceivedMinute.HasValue &&
				Math.Abs(cash - desk.Label.cashReserves - PlayerDesk.MessengerFee) < .005f && Hand().PettySpent == PlayerDesk.MessengerFee,
				"the card sends it by messenger in time, out of the week's ceiling");

			// Crew letters
			Check(desk.StartCrewSearch(OfficeRole.ShippingClerk, out message), message);
			while (Today() < desk.OfficeCrewRecruitment.ReadyDay) NextDay();
			Weekday();
			Check(desk.SignCrewMember(desk.OfficeCrewRecruitment.Applicants[0].Name, out message), message);
			Check(desk.Office.Papers.Any(p => p.Title == "Letter of employment" && p.Text.Contains("Guarantee") && p.Text.Contains("No commission")),
				"the letter states the guarantee, the commission and the expenses");

			// The office manager
			Weekday();
			Check(desk.ManagerBlock() != null, "no appointment for somebody new: " + desk.ManagerBlock());
			Hand().WeeksPaid = 8;
			Check(desk.ManagerBlock() == null && desk.AppointOfficeManager(out message) && desk.OfficeManagerOnStaff &&
				desk.OfficeJobTitle(Hand()) == "Office manager" && Hand().Guarantee >= 75f, "eight paid weeks make an office manager: " + message);
			Check(desk.SignAuthorityCard(new[] { OfficeAuthority.Claims, OfficeAuthority.Relief }, 6f, out message) && desk.Office.Packer == null,
				"whose card can carry relief: " + message);
			desk.DebugSetPressStock(single, 1000, 20, 1020, 0f);
			var unstaffed = desk.OfficeCrew(OfficeRole.ShippingClerk);
			desk.Office.Crew.Remove(unstaffed);
			clock.RestoreClock(clock.CurrentDate, 12, 10);
			var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).Select(s => s.StopId).ToList();
			foreach (var id in shops) {
				var shop = desk.StopsInCity(city).Single(s => s.StopId == id);
				shop.LastVisitWeek = 1;
				desk.QueueRingForChecks(shop, single);
				var ring = desk.PendingRingsForChecks.Single(r => r.StopId == id && r.RecordId == single);
				ring.Day = Today(); ring.Tries = new() { desk.NowMinute + 1 }; ring.Qty = 20; ring.RepeatOrder = true;
				Check(desk.PassTime(1, out message), message);
			}
			Check(desk.SignRoutineBatch(out message) && desk.Office.PickTickets.Count == 3 && desk.Office.Packer != null && Paper("Saturday shift"),
				"with no shipping clerk, the third pick ticket has the manager book the Saturday packer: " + message);
			desk.Office.Crew.Add(unstaffed);
			Morning();

			// One review
			desk.Office.ShortPayments.Add(new OfficeShortPayment { Id = "chk_short", House = "Acme Distributing", DistributorId = "chk", Face = 100f, Owed = 12f, Day = Today() });
			cash = desk.Label.cashReserves;
			Check(desk.OrderReview(OfficeReviewKind.Books, out message) && cash - desk.Label.cashReserves is >= 35f and <= 60f &&
				!desk.OrderReview(OfficeReviewKind.Books, out _), "an accountant for one defined review: " + message);
			while (desk.ReviewOut != null) NextDay();
			Check(Paper("Accountant's report"), "the report comes back");
			desk.Office.ShortPayments.Clear();

			// Introductions
			Weekday();
			var station = ChartManager.Instance.ReporterStationsInRegion(desk.Label.homeRegion).First(s => desk.Rolodex.All(e => e.stationId != s.stationId));
			desk.Office.Introductions.Add(new OfficeIntroduction("chk_intro", Today(), "Sam Ortiz", station.stationId, station.callsign));
			Check(desk.DeskBaskets().Any(p => p.Kind == DeskPaperKind.Introduction) && desk.Rolodex.All(e => e.stationId != station.stationId),
				"an introduction is offered, not made");
			var offered = desk.CaptureState();
			Check(desk.AnswerIntroduction("chk_intro", false, out message) && desk.Rolodex.All(e => e.stationId != station.stationId), "declined: " + message);
			Check(desk.RestoreState(offered, out message) && desk.AnswerIntroduction("chk_intro", true, out message) &&
				desk.Rolodex.Any(e => e.stationId == station.stationId) && desk.OfficeIntroductions.Count == 0, "accepted, the name is in the book: " + message);

			// Credit terms
			desk.Office.Crew.Add(new OfficeCrewMember { Name = "Lou Marsh", Role = OfficeRole.Distribution, Skills = new() { 80, 80, 80, 80, 80 },
				Guarantee = 120f, StartDay = Today(), PaidThrough = Today() + 90 });
			var oneStop = desk.StopsInCity(city).FirstOrDefault(s => s.Kind == PlayerDesk.StopKind.OneStop);
			if (oneStop != null) {
				oneStop.OneStopTrusted = true;
				string id = "onestop_" + oneStop.StopId;
				Check(desk.TermsAccounts().Any(a => a.Id == id) && desk.DraftTerms(id, oneStop.DisplayName, out message) &&
					!desk.IsCashOnly(oneStop.StopId), "the distribution man writes the one-stop onto cash, unsigned: " + message);
				Check(desk.DeskBaskets().Any(p => p.Kind == DeskPaperKind.Terms) && desk.SignTerms(id, true, out message) &&
					desk.IsCashOnly(oneStop.StopId) && !desk.OneStopOnTerms(oneStop), "signed, they pay cash: " + message);
				var cashed = desk.CaptureState();
				Check(desk.RestoreState(cashed, out message) && desk.IsCashOnly(oneStop.StopId), "and it's saved: " + message);
			} else GD.Print("no one-stop in town; cash terms not exercised");
			Weekday();
			var house = CompetitorManager.Instance.GetIndependentDistributors().First(h => h.paymentTermWeeks > 2);
			Check(desk.DraftTerms(house.distributorId, house.distributorName, out message) && desk.SignTerms(house.distributorId, true, out message), message);
			int weeks = desk.PlayerHouseTermWeeks(house);
			Check(weeks == house.paymentTermWeeks || weeks == Math.Max(2, house.paymentTermWeeks / 2), $"a house pays in {weeks} weeks of {house.paymentTermWeeks}");
			Check(desk.TermsBlock(house.distributorId) != null, "and can't be asked again at once: " + desk.TermsBlock(house.distributorId));

			// The engineer
			Weekday();
			desk.Catalog.Room = new OfficeRoomBuild { Equipped = true, ReadyDay = Today() };
			desk.Office.Crew.Add(new OfficeCrewMember { Name = "Dale Hurt", Role = OfficeRole.Engineer, Skills = new() { 80, 80, 80, 80, 80 },
				Guarantee = 140f, StartDay = Today(), PaidThrough = Today() + 90 });
			desk.Catalog.Room.Broken = true;
			Check(desk.OwnedRoomDown && desk.RepairRoom(out message) && desk.OwnedRoomDown && !desk.RepairRoom(out _), "a repair is ordered once: " + message);
			while (desk.OwnedRoomDown) NextDay();
			Weekday();
			Check(desk.SetOutsideBookings(true, out message), message);
			for (int week = 0; week < 6 && !Paper("Outside bookings"); week++) {
				Until(DayOfWeek.Friday);
				desk.Catalog.Room.Broken = false;
			}
			Check(Paper("Outside bookings"), "the room is let and the money comes in on a Friday");
			Weekday();

			var shelved = desk.CaptureState();
			var take = new Record { recordId = "chk_master", title = "Shelf Take", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f };
			shelved.Masters.Add(MasterSaveData.From(new PlayerDesk.Master { Record = take, ArtistId = act.artistId, SongTitle = "Shelf Take", Cut = clock.CurrentDate,
				StudioHistory = new StudioMasterHistory { RoomName = desk.Label.labelName + " studio" } }));
			shelved.Masters[^1].StudioHistory = new StudioMasterHistory { RoomName = desk.Label.labelName + " studio" };
			Check(desk.RestoreState(shelved, out message), message);
			Morning();
			float quality = desk.Masters.Single(m => m.Record.recordId == "chk_master").Record.productionQuality;
			Check(desk.MixableMasters().Any(m => m.RecordId == "chk_master") && desk.MixMaster("chk_master", OfficeMix.Clean, out message) &&
				desk.Masters.Single(m => m.Record.recordId == "chk_master").Record.productionQuality > quality &&
				!desk.MixMaster("chk_master", OfficeMix.Punchy, out _), "one clean balance, and only one more pass: " + message);

			// A rehearsal
			var working = desk.CaptureState();
			var ready = clock.CurrentDate.AddDays(21);
			working.Rehearsals.Add(new CoverRehearsalSaveData { ArtistId = act.artistId, SongId = "chk_song", Title = "Borrowed Song", Genre = (int)Genre.RnB,
				StartedYear = clock.CurrentDate.year, StartedMonth = clock.CurrentDate.month, StartedDay = clock.CurrentDate.day,
				ReadyYear = ready.year, ReadyMonth = ready.month, ReadyDay = ready.day });
			Check(desk.RestoreState(working, out message), message);
			Morning();
			desk.Office.Crew.Add(new OfficeCrewMember { Name = "Nat Bell", Role = OfficeRole.Arranger, Skills = new() { 60, 60, 60, 80, 60 },
				Guarantee = 140f, StartDay = Today(), PaidThrough = Today() + 90 });
			Check(desk.IsRehearsing(act.artistId) && desk.BookRehearsal(act.artistId, out message) && !desk.BookRehearsal(act.artistId, out _),
				"an arranger takes them through it once a week: " + message);
			Check(desk.CaptureState().Rehearsals.Single(r => r.SongId == "chk_song") is var song &&
				new GameDate(song.ReadyYear, song.ReadyMonth, song.ReadyDay) < ready, "and it's ready sooner");

			// The trade issue and the stock date
			desk.Office.Crew.Add(new OfficeCrewMember { Name = "Vic Lane", Role = OfficeRole.NationalPromo, Skills = new() { 70, 70, 70, 70, 70 },
				Guarantee = 200f, StartDay = Today(), PaidThrough = Today() + 90 });
			cash = desk.Label.cashReserves;
			int issue = desk.NextIssueDay;
			Check(desk.BookIssueAd(single, TradeAdTier.QuarterPage, out message) && desk.ActiveTradeAdTier(single) == null &&
				cash - desk.Label.cashReserves == PlayerDesk.TradeAdCost(TradeAdTier.QuarterPage) && !desk.BookIssueAd(single, TradeAdTier.HalfPage, out _),
				"space is taken and paid ahead: " + message);
			desk.Field.Campaign = new() { RecordId = single, TollCap = 50f };
			while (Today() <= issue) NextDay();
			Check(desk.ActiveTradeAdTier(single) == TradeAdTier.QuarterPage && desk.Field.IssueAd == null, "the ad runs with its issue");
			Until(DayOfWeek.Friday);
			NextDay();
			Check(Paper("Stock date"), "Friday's stock date flags thin shelves");
			desk.Field.Campaign = null;

			// Leaving
			Weekday();
			Hand().NoticeDay = Today() + 1;
			NextDay();
			Check(desk.OfficeEmployee == null && Paper("Resignation"), "notice runs out with a dated paper");
			var clerk = desk.OfficeCrew(OfficeRole.ShippingClerk);
			clerk.Paused = true;
			clerk.Arrears = clerk.Guarantee;
			clerk.PausedDay = Today() - 14;
			desk.Office.Papers.RemoveAll(p => p.Title == "Resignation");
			NextDay();
			Check(desk.OfficeCrew(OfficeRole.ShippingClerk) == null && Paper("Resignation"), "two weeks unpaid and the clerk quits");
			Weekday();
			desk.DismissCrewMember(OfficeRole.Distribution);
			Check(desk.OfficeCrew(OfficeRole.Distribution) == null && Paper("Release"), "a release is on paper too");

			// The attorney reads a new paper
			Weekday();
			var distributor = CompetitorManager.Instance.GetAllLabels().First(l => l.IsActive && l.tier == LabelTier.Major && !l.isPlayerOwned);
			desk.Label.activeDeal = new DistributionDeal { distributorId = distributor.labelId, reachGranted = .5f, marginSkim = .2f, termWeeks = 52,
				signedWeek = ChartManager.Instance.GetCurrentChartWeek(), grantedRegions = Array.Empty<string>() };
			desk.Office.RenewalPaper = new DistributionPaper { DistributorId = distributor.labelId, MarginSkim = .25f, ReachGranted = .46f, TermWeeks = 52, LastDay = Today() + 28 };
			Check(desk.ReviewBlock(OfficeReviewKind.Agreement) == null && desk.OrderReview(OfficeReviewKind.Agreement, out message), "an attorney takes the new paper: " + message);
			while (desk.ReviewOut != null) NextDay();
			Check(desk.Office.Papers.Any(p => p.Title == "Attorney's letter" && p.Text.Contains("25") && p.Text.Contains("20")), "and sets it beside the one in force");

			// A front desk hired by letter, worn down, gives notice
			Weekday();
			desk.Label.cashReserves = 20000f;
			desk.Office.Crew.Clear();   // the upstairs-and-storefront cap, after all those specialists
			var hiring = desk.CaptureState();
			hiring.Secretary.Unlocked = true;
			Check(desk.RestoreState(hiring, out message), message);
			Morning();
			Check(desk.StartOfficeSearch(OfficeRecruitingSource.Classified, false, out message), message);
			while (Today() < desk.OfficeRecruitment.ReadyDay) NextDay();
			Weekday();
			Check(desk.SignOfficeEmployment(desk.OfficeRecruitment.Applicants[0].Id, out message), message);
			Check(desk.Office.Papers.Any(p => p.Title == "Letter of employment" && p.Text.Contains("checkbook") && p.Text.Contains("time and a half")),
				"the front desk's letter states pay, extra hours and no checkbook");
			while (Today() < desk.OfficeEmployee.StartDay) NextDay();
			var worn = desk.OfficeEmployee;
			worn.Person.Loyalty = 3;
			worn.Strain = 12;
			worn.ExtraMinutes = 0;
			for (int i = 0; i < 10 && worn.NoticeDay == 0; i++) NextDay();
			Check(worn.NoticeDay > 0 && !worn.Paused && desk.Office.Papers.Any(p => p.Title == "Notice"), "worn down and with no great tie, they give a week's notice at payday");

			// 1960
			Check(!Paper("Public Law 86-752"), "nothing about the law before September");
			clock.RestoreClock(new GameDate(1960, 9, 12), 9);
			NextDay();
			Check(Paper("Public Law 86-752"), "the broadcast-payment law arrives September 13, 1960");

			GD.Print($"STAFF_CHECKS_PASS ({checks})");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("STAFF_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}
}
