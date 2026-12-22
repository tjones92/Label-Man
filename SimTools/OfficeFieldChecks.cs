using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Staffing directive steps D and E through the real desk. D's exit demonstration: the owner scouts while a producer
/// runs a date and a representative works a supplied town, and a shared musician or vehicle blocks the conflicting job.
/// E's: reconcile a two-sided release, audition at the counter and compare commercial and owned session bills.
///   --path . SimTools/OfficeFieldChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints OFFICE_FIELD_CHECKS_PASS / _FAIL.
/// </summary>
public partial class OfficeFieldChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit", single = "chk_field";
			Check(desk.FoundLabel("Field Checks", city, out string message), message);
			desk.DismissLienMorning();
			// A new lien starts carless; give this owner the old car so the road man has something to borrow.
			desk.SetCarForChecks(PlayerDesk.CarKind.Original);
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			void Morning() { while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay(); clock.RestoreClock(clock.CurrentDate, 9); }
			void Home() { if (!desk.AtHome) { if (!desk.DriveHome(out string m)) { NextDay(); desk.DriveHome(out m); } } }
			void RunTo(int day, int hour) {
				while (Today() < day) NextDay();
				while (clock.CurrentHour < hour) Check(desk.PassTime(1, out message), message);
			}
			T RoundTrip<T>(T state) => JsonSerializer.Deserialize<T>(
				JsonSerializer.Serialize(state, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			bool Near(float a, float b) => Math.Abs(a - b) < .02f;

			// The files are kept from the first morning; only records already out before then count as registered.
			NextDay();
			// An act with something to cut, and a record on the market.
			var acts = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && string.IsNullOrEmpty(a.labelId) && a.members.Count(m => m.isActive) >= 2).ToList();
			var act = acts.First();
			act.labelId = desk.Label.labelId;
			act.artistCreativeControl = false;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = single, title = "Field Single", bSideTitle = "Field Flip", songId = "chk_song_a", bSideSongId = "chk_song_b",
				publishingControl = PublishingControlType.LabelAffiliate, publishingControllerLabelId = desk.Label.labelId,
				bSidePublishingControl = PublishingControlType.ExternalPublisher,
				artistId = act.artistId, artistName = act.stageName, format = ReleaseFormat.Single, primaryGenre = Genre.RnB,
				hookStrength = .8f, productionQuality = .6f, bSideHookStrength = .4f
			}, 0f, 0f, clock.CurrentDate), "released a two-sided single");
			desk.DebugSetPressStock(single, 800, 40, 840, 0f);
			desk.Label.cashReserves = 60000f;

			void Hire(OfficeRole role) {
				Morning();
				Check(desk.StartCrewSearch(role, out message), message);
				int ready = desk.OfficeCrewRecruitment.ReadyDay;
				while (Today() < ready) NextDay();
				Morning();
				Check(desk.SignCrewMember(desk.OfficeCrewRecruitment.Applicants[1].Name, out message), message);
				while (Today() < desk.OfficeCrew(role).StartDay) NextDay();
			}

			// ---- D -------------------------------------------------------------------------------------------------
			Morning();
			Check(PlayerDesk.PremisesStaffCap(0) == 1 && desk.Field.Date == null, "upstairs holds one person");
			desk.Office.Storefront = true;

			// A town within a day's drive, worked by the owner and supplied.
			var home = DistanceModel.GetCityById(city);
			var near = DistanceModel.GetCities().Where(c => c.cityId != city && desk.DriveQuote(city, c.cityId).Hours is >= 1 and <= 3 &&
				desk.StopsInCity(c.cityId).Any(s => s.Kind == PlayerDesk.StopKind.Shop)).OrderBy(c => desk.DriveQuote(city, c.cityId).Hours).First();
			Morning();
			Check(desk.DriveTo(near.cityId, out message), message);
			Check(desk.VisitRecordShop(desk.StopsInCity(near.cityId).First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId, out message), message);
			NextDay();
			Home();
			Check(desk.AtHome && desk.WorkedCities.Contains(near.cityId), "the owner has worked " + near.name);

			Hire(OfficeRole.Producer);
			Hire(OfficeRole.RoadRep);
			Check(!desk.StartCrewSearch(OfficeRole.Scout, out _) == (desk.OfficeStaffCount >= 3), "the storefront holds three");

			// Teach the act two numbers and let them learn them.
			foreach (var cover in desk.CoverCatalogFor(act).Take(2)) {
				Morning(); Home();
				Check(desk.TeachCover(act, cover.SongId, out message), message);
				for (int i = 0; i < 20 && !desk.MaterialOptionsFor(act).Any(c => c.SongId == cover.SongId); i++) NextDay();
			}
			Morning();
			var songs = desk.MaterialOptionsFor(act);
			Check(songs.Count > 0, $"{act.stageName} has material");
			string roomId = desk.StudioRoomIds().First(id => desk.StudioRoom(id, act.artistId) is { Specialist: false } r && r.CityId == city);
			int dateDay = Today() + 1;
			while (LocalSceneRoomService.Date(dateDay).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) dateDay++;
			float estimate = desk.ProducerDateEstimate(roomId, act.artistId, dateDay, 4);
			Check(!desk.BookProducerDate(act.artistId, songs.Take(2).ToList(), roomId, dateDay, 10 * 60, 4, estimate - 1, out _), "a date can't be signed under its own estimate");
			Check(desk.BookProducerDate(act.artistId, songs.Take(2).ToList(), roomId, dateDay, 10 * 60, 4, estimate, out message), message);
			string musician = desk.Field.Date.People[0];
			Check(!LocalSceneRoomService.StudioParticipantsFree(desk.Label.labelId, desk.Field.Date.People, LocalSceneRoomService.Date(dateDay), 11 * 60, 12 * 60) &&
				desk.ProducerDateHolds(musician, dateDay), "the act's musicians are held for the day of the date");
			Check(desk.AssignRoute(single, new[] { near.cityId }, 100f, out message), message);
			var shop = desk.StopsInCity(near.cityId).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			shop.OnHand[single] = new PlayerDesk.ConsignmentLot { Remaining = 20, Placed = 20 };

			int masters = desk.Masters.Count, promos = desk.StockFor(single).PromoRemaining;
			while (Today() < dateDay) NextDay();
			Home();
			Check(Today() == dateDay && desk.AtHome, "the day of the date, at home");
			clock.RestoreClock(clock.CurrentDate, 9);
			Check(desk.PassTime(1, out message), message);
			Check(desk.RoadRepHasOwnersCar, "the representative is out in the owner's car");
			Check(!desk.DriveTo(near.cityId, out message) && message.Contains("has your car"), "the shared car blocks the owner's drive: " + message);
			Check(!desk.StartSession(act, songs.Take(1).ToList(), PlayerDesk.StudioTier.Budget, 3, out message) && message.Contains("has"),
				"the shared musicians block the owner's own date: " + message);

			// Saved mid-date, restored twice.
			float cashAtStart = desk.Label.cashReserves;
			while (clock.CurrentHour < 11) Check(desk.PassTime(1, out message), message);
			Check(desk.Field.Date is { Running: true }, "the producer has the act in the room");
			var mid = desk.CaptureState();
			mid.Secretary = RoundTrip(mid.Secretary);
			var then = clock.CurrentDate; int hourThen = clock.CurrentHour;
			Check(desk.RestoreState(mid, out message) && desk.RestoreState(mid, out message) && desk.Field.Date is { Running: true } &&
				desk.Field.Date.Songs.Count == Math.Min(2, songs.Count) && desk.Field.Route.RecordId == single, "the date and the route survive two restores");
			clock.RestoreClock(then, hourThen);
			act = ArtistManager.Instance.GetArtist(act.artistId);

			// The owner scouts while the others work.
			Check(desk.PassTime(2, out message), message);
			Check(desk.NowMinute >= 13 * 60, "the owner's afternoon goes on");
			RunTo(dateDay, 18);
			Check(desk.Field.Date == null && desk.Masters.Count == masters + Math.Min(2, songs.Count), $"the producer turned in {desk.Masters.Count - masters} master(s)");
			Check(desk.Office.Papers.Any(p => p.Title.EndsWith("call report") && p.Text.Contains("on the shelf")) && desk.StockFor(single).PromoRemaining < promos,
				"the representative counted the shelf, then left a copy at a station");
			Check(!desk.RoadRepHasOwnersCar, "the car is back");

			// An unsupplied town gets no airplay pitch.
			shop = desk.StopsInCity(near.cityId).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			foreach (var s in desk.StopsInCity(near.cityId)) s.OnHand.Remove(single);
			promos = desk.StockFor(single).PromoRemaining;
			NextDay(); Morning(); Home();
			RunTo(Today(), 18);
			Check(desk.StockFor(single).PromoRemaining == promos && desk.Office.Papers.First(p => p.Title.EndsWith("call report")).Text.Contains("Didn't ask"),
				"no stock in town, no solicitation");

			// A station wagon ends the conflict.
			desk.EndRoute(out _);
			Morning(); Home();
			Check(desk.BuyFixture(OfficeFixture.Wagon, out message), message);
			Check(desk.FixtureSlotsUsed == 0 && desk.AssignRoute(single, new[] { near.cityId }, 100f, out message), "the wagon takes no floor space");
			NextDay(); Morning(); Home();
			Check(desk.PassTime(1, out message), message);
			Check(desk.Field.Route.OutTown != null && !desk.RoadRepHasOwnersCar && desk.DriveTo(near.cityId, out message), "with a wagon the owner can drive while he's out: " + message);
			NextDay(); Home();
			desk.EndRoute(out _);

			// Contracted promotion: four paid weeks, no overlap, no renewal.
			Morning(); Home();
			float cash = desk.Label.cashReserves;
			Check(desk.SignContractPromo(single, new[] { near.cityId }, 75f, out message), message);
			Check(Near(desk.Label.cashReserves, cash - 75f), "the first week is paid at signing");
			Check(!desk.HireProjectPromo(single, near.cityId, PlayerDesk.ProjectPromoTier.Small, out message), "no project promo over a contract: " + message);
			for (int i = 0; i < 30; i++) NextDay();
			Check(desk.Field.Promo == null && desk.Office.Papers.Any(p => p.Title == "Promotion contract ended"), "four weeks and it ends");

			// Callers at the door.
			int firstWeek = desk.Field.WalkNumber;
			for (int i = 0; i < 35; i++) NextDay();
			Check(desk.Field.WalkNumber >= firstWeek + 2 && desk.Field.WalkIns.Max(w => w.Day) - desk.Field.WalkIns.Min(w => w.Day) > 21, $"callers keep coming, week after week ({desk.Field.WalkNumber} so far)");
			Check(desk.Field.WalkIns.Count > 0, $"{desk.Field.WalkIns.Count} caller(s) came by; {desk.WalkInsPerWeek:F1} a week expected");
			Check(desk.Field.WalkIns.Select(w => w.ArtistId).Distinct().Count() == desk.Field.WalkIns.Count, "nobody is cloned");
			var heard = desk.Field.WalkIns.FirstOrDefault(w => w.Tape);
			if (heard != null) {
				Morning(); Home();
				if (heard.State == WalkInState.Waiting) Check(desk.HearWalkIn(heard.Number, out message), message);
				Check(desk.NoteWalkIn(heard.Number, out message) && desk.Field.WalkIns.First(w => w.Number == heard.Number).State == WalkInState.Noted, message);
			}

			// ---- E -------------------------------------------------------------------------------------------------
			Morning(); Home();
			Check(!desk.SignRoomBuild(out _), "no room of your own behind a storefront");
			float oldRent = desk.OfficeRent;
			Check(desk.SignPremisesLease(2, out message), message);
			int move = desk.Office.MoveDay.Value;
			while (Today() <= move) NextDay();
			Check(desk.OfficePremisesLevel == 2 && desk.OfficeRent > oldRent && desk.Office.RentDeposit == desk.OfficeRent &&
				desk.OfficeStorageCapacity == 20000, $"moved to the house: ${desk.OfficeRent:N0} a month, 7 staff, 20,000 copies");

			// The two-sided release: files, filing and the statement.
			var fileA = desk.Catalog.Files.Single(f => f.SongId == "chk_song_a");
			var fileB = desk.Catalog.Files.Single(f => f.SongId == "chk_song_b");
			Check(fileA.Controlled && !fileB.Controlled && fileB.BSide && desk.RightsHeld("chk_song_a") && !desk.RightsHeld("chk_song_b"),
				"one file a side: ours to register, theirs to pay");
			Morning(); Home();
			Check(!desk.FileSongPacket("chk_song_a", out _), "no signature without a packet");
			Check(desk.PrepareSongPacket("chk_song_a", out message), message);
			cash = desk.Label.cashReserves;
			Check(desk.FileSongPacket("chk_song_a", out message) && !desk.RightsHeld("chk_song_a") && Near(desk.Label.cashReserves, cash - PlayerDesk.CopyrightFee - .05f), message);

			// The counter sells from stock, once.
			Check(desk.BuyFixture(OfficeFixture.Counter, out message) && desk.BuyFixture(OfficeFixture.Racks, out message), message);
			Check(desk.OfficeStorageCapacity == 30000, "racks add half again");
			Check(!desk.SetCounterHours(4, out _) && desk.SetCounterHours(8, out message), message);
			int stock = desk.StockFor(single).Remaining, sold = desk.Catalog.CounterSold;
			for (int i = 0; i < 12; i++) NextDay();
			int overCounter = desk.Catalog.CounterSold - sold;
			Check(overCounter > 0 && desk.StockFor(single).Remaining == stock - overCounter, $"{overCounter} sold over the counter and {overCounter} left the stockroom");
			Morning(); Home();
			cash = desk.Label.cashReserves;
			Check(desk.DrawRoyaltyStatement(single, out message), message);
			var statement = desk.Catalog.Statements.First(s => s.RecordId == single);
			Check(desk.Label.cashReserves == cash && statement.MechanicalA > 0f && statement.MechanicalB > statement.MechanicalA && statement.Units >= overCounter,
				$"the statement reconciles {statement.Units} copies on both sides and moves no money");
			Check(desk.AuditionAtCounter(single, single + ":B", out message) && !desk.AuditionAtCounter(single, single + ":B", out _), message);
			Check(desk.SetCounterHours(0, out message), message);
			stock = desk.StockFor(single).Remaining;
			sold = desk.Catalog.CounterSold;
			for (int i = 0; i < 3; i++) NextDay();
			Check(desk.Catalog.CounterSold == sold, "a closed counter sells nothing");

			// The owned room.
			Morning(); Home();
			Check(!desk.StartCrewSearch(OfficeRole.Engineer, out _), "no engineer before there's a room");
			cash = desk.Label.cashReserves;
			Check(desk.SignRoomBuild(out message) && desk.BuyRoomEquipment(out message), message);
			Check(Near(desk.Label.cashReserves, cash - PlayerDesk.RoomBuildQuote - PlayerDesk.RoomEquipmentQuote) && !desk.OwnedRoomWorking, "quote and equipment paid; six weeks to go");
			int ready = desk.Catalog.Room.ReadyDay;
			while (Today() < ready) NextDay();
			Check(desk.OwnedRoomWorking, "the room works");
			Hire(OfficeRole.Engineer);
			Morning(); Home();
			Check(desk.StudioRoomIds().Contains(desk.OwnedRoomId), "your room is on the booking sheet");
			var bills = desk.SessionBills(act.artistId, 4).ToList();
			Check(bills.Count == 2 && bills[0].Hire > 0 && bills[1].Hire == 0 && bills[1].Wage > 0,
				$"four hours: ${bills[0].Hire:N0} hired; nothing hired in your own, ${bills[1].Wage:F0} a week engineer and ${bills[1].Upkeep:F0} a month upkeep");
			var own = desk.StudioRoom(desk.OwnedRoomId, act.artistId);
			Check(own.HourlyRate == 0 && own.EngineerName == desk.OfficeCrew(OfficeRole.Engineer).Name && desk.ProducerDateEstimate(desk.OwnedRoomId, act.artistId, Today() + 1, 4) == 0,
				"your engineer is on the board and the date costs no room hire");

			// The owner can cut in the new room himself, and pays no hire.
			foreach (var cover in desk.CoverCatalogFor(act).Take(1)) {
				Morning(); Home();
				Check(desk.TeachCover(act, cover.SongId, out message), message);
				for (int i = 0; i < 20 && !desk.MaterialOptionsFor(act).Any(c => c.SongId == cover.SongId); i++) NextDay();
			}
			Morning(); Home();
			cash = desk.Label.cashReserves;
			Check(desk.StartSession(act, desk.MaterialOptionsFor(act).Take(1).ToList(), PlayerDesk.StudioTier.Mid, 3, out message, roomId: desk.OwnedRoomId) &&
				desk.Session.Room.Id == desk.OwnedRoomId && desk.Label.cashReserves == cash, "a date in your own room: " + message);
			desk.ScrapSession();

			// Overhead carries fixtures and upkeep, and everything survives a save.
			var last = desk.CaptureState();
			last.Secretary = RoundTrip(last.Secretary);
			float delta = desk.OfficeRecurringDelta;
			Check(desk.RestoreState(last, out message) && desk.OwnsFixture(OfficeFixture.Counter) && desk.OwnedRoomWorking &&
				desk.OfficePremisesLevel == 2 && desk.Catalog.Files.Count == 2 && Near(desk.OfficeRecurringDelta, delta),
				$"premises, fixtures, files and room restore; ${delta:F0} a month over the upstairs room");

			GD.Print($"OFFICE_FIELD_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"OFFICE_FIELD_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
