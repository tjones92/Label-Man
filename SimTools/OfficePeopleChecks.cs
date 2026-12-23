using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;

/// <summary>
/// Staffing directive §7, "Make careers visible": promotions, producer points, the sales chief's commission, the traits
/// that change something, and the pay floor at renewal. Run through the real desk.
///   --path . SimTools/OfficePeopleChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints OFFICE_PEOPLE_CHECKS_PASS / _FAIL.
/// </summary>
public partial class OfficePeopleChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit", single = "chk_people";
			Check(desk.FoundLabel("People Checks", city, out string message), message);
			desk.DismissLienMorning();
			desk.SetCarForChecks(PlayerDesk.CarKind.Original);
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			bool Weekend() => LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
			void Morning() { while (Weekend()) NextDay(); clock.RestoreClock(clock.CurrentDate, 9); }
			void Home() { if (!desk.AtHome) { if (!desk.DriveHome(out string m)) { NextDay(); desk.DriveHome(out m); } } }
			void Edit(Action<PlayerSaveData> change) {
				var state = desk.CaptureState();
				change(state);
				Check(desk.RestoreState(state, out message), "staged: " + message);
			}
			bool Near(float a, float b) => Math.Abs(a - b) < .02f;

			NextDay();
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId) && a.members.Count(m => m.isActive) >= 2);
			act.labelId = desk.Label.labelId;
			act.artistCreativeControl = false;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = single, title = "People Single", bSideTitle = "People Flip", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .4f, productionQuality = .5f, bSideHookStrength = .9f
			}, 0f, 0f, clock.CurrentDate), "released a single whose flip is the better side");
			desk.DebugSetPressStock(single, 800, 40, 840, 0f);
			desk.Label.cashReserves = 60000f;
			Edit(s => s.Secretary.Account.Storefront = true);

			OfficeEmployment Secretary(string trait, int bookkeeping = 8) => new() {
				Person = new() { Id = "ruth-people", Name = "Ruth Bell", Shift = OfficeShift.FullWeek, Wage = 65f, Switchboard = 8, Bookkeeping = bookkeeping,
					AdminSpeed = 6, BackroomGrit = 5, Trait = trait },
				StartDay = Today() - 35, Guarantee = 65f
			};
			void Staff(string trait, int weeks = 0, int strain = 0) => Edit(s => {
				s.Secretary.Employee = Secretary(trait);
				s.Secretary.Employee.WeeksPaid = weeks;
				s.Secretary.Employee.Strain = strain;
				s.Secretary.PaidThrough = Today() + 7;
				s.Secretary.WorkCursor = Today() * 1440 + desk.NowMinute;
				s.Secretary.BusyUntil = 0;
				s.Secretary.Account.OwnerBusyUntil = 0;
			});

			// ---- Traits on the applications -----------------------------------------------------------------------
			string[] known = { PlayerDesk.MusicFanTrait, PlayerDesk.NoLiftingTrait, PlayerDesk.NightDispatcherTrait,
				PlayerDesk.ChatterboxTrait, PlayerDesk.SharpReturnsTrait, PlayerDesk.PerfectionistTrait };
			bool Carried(string traits) => traits != null && traits.Split('\n').Length is 1 or 2 && traits.Split('\n').All(known.Contains) &&
				traits.Split('\n').Distinct().Count() == traits.Split('\n').Length;

			void Hire(OfficeRole role) {
				Morning();
				Check(desk.StartCrewSearch(role, out message), message);
				int ready = desk.OfficeCrewRecruitment.ReadyDay;
				while (Today() < ready) NextDay();
				Morning();
				var applicants = desk.OfficeCrewRecruitment.Applicants;
				Check(applicants.All(a => Carried(a.Trait)), $"every {role} applicant has one or two working traits");
				if (role == OfficeRole.Producer)
					Check(applicants[0].Points == 1 && applicants[1].Points == 2, "producers ask one point junior, two seasoned");
				if (role == OfficeRole.Distribution)
					Check(applicants[0].Commission == 0 && applicants[1].Commission is >= 2 and <= 5, $"a seasoned distribution man asks {applicants[1].Commission}% of collections");
				Check(desk.SignCrewMember(applicants[1].Name, out message), message);
				while (Today() < desk.OfficeCrew(role).StartDay) NextDay();
			}

			// ---- Producer points -----------------------------------------------------------------------------------
			Hire(OfficeRole.Producer);
			foreach (var cover in desk.CoverCatalogFor(act).Take(2)) {
				Morning(); Home();
				Check(desk.TeachCover(act, cover.SongId, out message), message);
				for (int i = 0; i < 20 && !desk.MaterialOptionsFor(act).Any(c => c.SongId == cover.SongId); i++) NextDay();
			}
			Morning();
			var songs = desk.MaterialOptionsFor(act);
			string roomId = desk.StudioRoomIds().First(id => desk.StudioRoom(id, act.artistId) is { Specialist: false } r && r.CityId == city);
			int dateDay = Today() + 1;
			while (LocalSceneRoomService.Date(dateDay).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) dateDay++;
			float estimate = desk.ProducerDateEstimate(roomId, act.artistId, dateDay, 4);
			Check(desk.BookProducerDate(act.artistId, songs.Take(2).ToList(), roomId, dateDay, 10 * 60, 4, estimate, out message), message);
			int masters = desk.Masters.Count;
			while (Today() < dateDay) NextDay();
			clock.RestoreClock(clock.CurrentDate, 9);
			while (clock.CurrentHour < 15) Check(desk.PassTime(1, out message), message);
			var cut = desk.Masters.Skip(masters).ToList();
			var producer = desk.OfficeCrew(OfficeRole.Producer);
			Check(cut.Count > 0 && desk.Catalog.Points.Count == cut.Count && desk.Catalog.Points.All(p => p.Producer == producer.Name && p.Percent == 2),
				$"the producer's two points attach to the {cut.Count} sides cut");

			// Put one of those sides out and sell it for cash.
			var side = cut[0];
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, side.Record, 0f, 0f, clock.CurrentDate), "released a side the producer cut");
			string cutId = side.Record.recordId;
			desk.DebugSetPressStock(cutId, 600, 0, 600, 0f);
			Morning(); Home();
			float owed = desk.ProducerPointsOwed, cash = desk.Label.cashReserves;
			Check(desk.ArtistBuyIn(act, cutId, 100, out message), message);
			float takings = desk.Label.cashReserves - cash;
			float sides = string.IsNullOrEmpty(side.Record.bSideSongId) ? 1f : .5f;
			Check(takings > 0 && desk.ProducerPointsOwed > owed, $"a cash sale of ${takings:F2} accrues ${desk.ProducerPointsOwed - owed:F2} of points");
			float due = desk.ProducerPointsOwed - owed;
			Check(due <= takings * .02f * sides + .02f && due > 0, "the points are no more than 2% of what the label took");
			float before = desk.ProducerPointsOwed;
			desk.OweProducerPoints(side.Record, -takings);
			Check(Near(desk.ProducerPointsOwed, before - due), "a documented return takes the same points back off");
			desk.OweProducerPoints(side.Record, takings);
			float onStrange = desk.ProducerPointsOwed;
			desk.OweProducerPoints(desk.ReleasedRecords.First(r => r.baseRecord.recordId == single).baseRecord, 500f);
			Check(desk.ProducerPointsOwed == onStrange, "a record with no named side of the producer's pays no points");
			Check(desk.RoyaltyBills().Sum(b => b.Amount) >= desk.ProducerPointsOwed, "the points sit on the quarter's royalty statement");

			// ---- The pay floor at renewal ---------------------------------------------------------------------------
			Edit(s => {
				var low = s.Secretary.Account.Crew.Single(m => m.Role == OfficeRole.Producer);
				low.Guarantee = 25f;
				low.PaidThrough = Today() + 1;
			});
			cash = desk.Label.cashReserves;
			NextDay();
			Check(desk.OfficeCrew(OfficeRole.Producer).Guarantee == 40f && desk.OfficeCrew(OfficeRole.Producer).LastCheck.Guarantee == 25f,
				"the week worked is paid as agreed, and the next week is raised to the floor");
			Edit(s => s.Secretary.Account.Crew.Clear());

			// ---- Secretary to royalty clerk ------------------------------------------------------------------------
			Morning(); Home();
			Staff(PlayerDesk.MusicFanTrait, weeks: 4, strain: 3);
			Check(desk.PromotionBlock(null, OfficeRole.Publishing).Contains("0 of 3"), "no offer before the work: " + desk.PromotionBlock(null, OfficeRole.Publishing));
			Edit(s => {
				for (int i = 1; i <= 3; i++) s.Secretary.Account.Claims.Add(new(900 + i, desk.StopsInCity(city).First().StopId, single, 2, 1.25f, Today()));
			});
			for (int i = 1; i <= 3; i++) {
				clock.RestoreClock(clock.CurrentDate, 8 + i);
				cash = desk.Label.cashReserves;
				Check(desk.SecretaryFileClaim(900 + i, out message) && Near(desk.Label.cashReserves, cash + 1.25f), message);
				if (i == 1) Check(!desk.SecretaryCanDoBooks, "the desk is busy while the claim is filed");
			}
			Check(desk.PromotionBlock(null, OfficeRole.Publishing) == null && desk.OfficeEmployee.PromotionNoted, "after four weeks and three assignments the offer opens");
			string secretaryName = desk.OfficeEmployee.Person.Name;
			float promoted = desk.PromotionWage(null, OfficeRole.Publishing);
			Check(desk.Promote(null, OfficeRole.Publishing, out message), message);
			var clerk = desk.OfficeCrew(OfficeRole.Publishing);
			Check(desk.OfficeEmployee == null && !desk.HasSecretary && clerk.Name == secretaryName, "the same person moves and the front desk is left vacant");
			Check(clerk.Trait == PlayerDesk.MusicFanTrait && clerk.Strain == 3 && clerk.Guarantee == promoted && promoted >= 70f &&
				clerk.Skills[2] == 80 && clerk.Practice.Count == 3, $"trait, strain and record carry over at ${promoted:F2}");
			Check(desk.Office.Papers.Any(p => p.Title == "Appointment" && p.Text.Contains("claim on receipt 901")) && desk.OfficeFinalWagesOwed == 0,
				"the appointment cites the work, and wages earned at the desk are paid");

			// ---- Road man to distribution --------------------------------------------------------------------------
			Edit(s => s.Secretary.Account.Crew.Clear());
			var near = DistanceModel.GetCities().Where(c => c.cityId != city && desk.DriveQuote(city, c.cityId).Hours is >= 1 and <= 3 &&
				desk.StopsInCity(c.cityId).Any(s => s.Kind == PlayerDesk.StopKind.Shop)).OrderBy(c => desk.DriveQuote(city, c.cityId).Hours).First();
			Morning();
			Check(desk.DriveTo(near.cityId, out message), message);
			Check(desk.VisitRecordShop(desk.StopsInCity(near.cityId).First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId, out message), message);
			NextDay();
			Home();
			Hire(OfficeRole.RoadRep);
			Morning();
			Check(desk.AssignRoute(single, new[] { near.cityId }, 100f, out message), message);
			desk.StopsInCity(near.cityId).First(s => s.Kind == PlayerDesk.StopKind.Shop).OnHand[single] = new PlayerDesk.ConsignmentLot { Remaining = 20, Placed = 20 };
			for (int i = 0; i < 40 && (desk.PromotionBlock(OfficeRole.RoadRep, OfficeRole.Distribution) != null || desk.Field.Route.OutTown != null); i++) NextDay();
			var rep = desk.OfficeCrew(OfficeRole.RoadRep);
			Check(rep.WeeksPaid >= 4 && desk.AssignmentsToward(OfficeRole.RoadRep, OfficeRole.Distribution) >= 3 && rep.PromotionNoted,
				$"{rep.WeeksPaid} paid weeks and {desk.AssignmentsToward(OfficeRole.RoadRep, OfficeRole.Distribution)} stocked calls open distribution");
			Morning(); Home();
			// In the evening, once the day's trip is back.
			clock.RestoreClock(clock.CurrentDate, 19);
			Check(desk.PassTime(1, out message), message);
			rep = desk.OfficeCrew(OfficeRole.RoadRep);
			string repName = rep.Name, repTrait = rep.Trait;
			var repSkills = rep.Skills.ToList();
			Check(desk.Promote(OfficeRole.RoadRep, OfficeRole.Distribution, out message), message);
			var chief = desk.OfficeCrew(OfficeRole.Distribution);
			Check(chief.Name == repName && chief.Trait == repTrait && chief.Skills.SequenceEqual(repSkills) && chief.LastCheck != null &&
				desk.OfficeCrew(OfficeRole.RoadRep) == null && desk.Field.Route == null, "the road man takes the desk, and the route is closed");

			// ---- The sales chief's commission ----------------------------------------------------------------------
			Edit(s => {
				var man = s.Secretary.Account.Crew.Single(m => m.Role == OfficeRole.Distribution);
				man.Commission = 3;
				man.StartDay = Today();
				man.PaidThrough = Today() + 90;
				man.Skills[0] = 80;
				s.Secretary.Account.ShortPayments.Clear();
			});
			for (int i = 0; i < 12; i++) desk.RecordHouseShortPayment("chk_house", 200f, 150f);
			Edit(s => {
				// Half of them are already with an outside collector.
				for (int i = 0; i < 6; i++) {
					var item = s.Secretary.Account.ShortPayments[i];
					item.Stage = CollectionStage.WithCollector; item.Handler = chief.Name; item.Skill = 80; item.AnswerDay = Today() + 1;
				}
			});
			desk.Office.Papers.Clear();
			for (int i = 0; i < 14; i++) NextDay();
			var recovered = desk.Office.Papers.Where(p => p.Title == "Recovered").Select(p => p.Text).ToList();
			var own = recovered.Where(t => !t.Contains("collector")).ToList();
			var collected = recovered.Where(t => t.Contains("collector")).ToList();
			Check(own.Count > 0 && own.All(t => t.Contains("3% is $1.50")), $"{own.Count} recoveries of his own pay him 3% each");
			Check(collected.Count > 0 && collected.All(t => !t.Contains("3%")), $"{collected.Count} collector recoveries pay the collector only");

			// ---- Sharp on returns ----------------------------------------------------------------------------------
			Edit(s => { s.Secretary.Account.Crew.Clear(); s.Secretary.Account.ShortPayments.Clear(); });
			Staff(PlayerDesk.ChatterboxTrait);
			for (int i = 0; i < 24; i++) desk.RecordHouseShortPayment("chk_house", 200f, 150f);
			Check(desk.Office.ShortPayments.All(p => p.FlaggedBy == null), "nobody without the trait catches a doubled deduction");
			Edit(s => s.Secretary.Account.ShortPayments.Clear());
			Staff(PlayerDesk.SharpReturnsTrait);
			for (int i = 0; i < 24; i++) desk.RecordHouseShortPayment("chk_house", 200f, 150f);
			int flagged = desk.Office.ShortPayments.Count(p => p.FlaggedBy == "Ruth Bell");
			Check(flagged is > 0 and < 16, $"a sharp secretary catches {flagged} of 24 as taken twice");
			Check(desk.Office.Papers.Any(p => p.Text.Contains("twice")), "and the paper says which invoice");

			// ---- Won't lift boxes ----------------------------------------------------------------------------------
			Edit(s => { s.Secretary.Account.Crew.Clear(); s.Secretary.Account.Packer = null; s.Secretary.Account.Standing = null; });
			Staff(PlayerDesk.NoLiftingTrait);
			Morning(); Home();
			Check(!desk.OfficeHasPackingHelp && !desk.SignStandingOrder(out message) && message.Contains("won't lift"), message);
			Staff(PlayerDesk.MusicFanTrait);
			Check(desk.OfficeHasPackingHelp, "anybody else at the desk will pack");

			// ---- Chatterbox ----------------------------------------------------------------------------------------
			Edit(s => {
				s.Secretary.Account.Services = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
				var arrives = clock.CurrentDate.AddDays(6);
				s.PressOrders.Clear();
				s.PressOrders.Add(new() { RecordId = single, Quantity = 100, Cost = 10, OrderedYear = clock.CurrentDate.year, OrderedMonth = clock.CurrentDate.month,
					OrderedDay = clock.CurrentDate.day, ArrivesYear = arrives.year, ArrivesMonth = arrives.month, ArrivesDay = arrives.day });
				s.Secretary.Account.Tolls.Clear();
				s.Secretary.Account.PlantCall = null;
			});
			Staff(PlayerDesk.ChatterboxTrait);
			clock.RestoreClock(clock.CurrentDate, 10);
			Check(desk.AssignOfficePlantCall(out message) && message.Contains("Six"), message);
			Check(desk.PassTime(1, out message), message);
			Check(desk.Office.Tolls.Single() is { Minutes: 6 } toll && Near(toll.Cost, PlayerDesk.OfficeFarToll(6)), "the chatterbox's plant call bills six minutes");

			// ---- Knows the night dispatcher -------------------------------------------------------------------------
			var ship = typeof(PlayerDesk).GetMethod("ShipReserved", BindingFlags.Instance | BindingFlags.NonPublic);
			var shopId = desk.StopsInCity(near.cityId).First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId;
			var bus = new FreightQuote(FreightMethod.BusExpress, "Bus package express", 1.5f, 1);
			int day = Today();
			while (LocalSceneRoomService.Date(day + 1).DayOfWeek != DayOfWeek.Wednesday) day++;
			OfficeShipment Ship(int minute) => (OfficeShipment)ship.Invoke(desk, new object[] {
				new PlayerDesk.InboundCall { StopId = shopId, RecordId = single, ReservedCopies = 10, RequestedQty = 20 }, bus, 1.5f, day * 1440 + minute, "Ruth Bell", false });
			Staff(PlayerDesk.MusicFanTrait);
			int plain = Ship(16 * 60 + 20).ArrivalDay;
			Staff(PlayerDesk.NightDispatcherTrait);
			Check(Ship(16 * 60 + 20).ArrivalDay == plain - 1, "a carton twenty minutes late still makes the bus");
			Check(desk.Office.Papers.Any(p => p.Text.Contains("night dispatcher")), "the waybill says who rang");
			Check(Ship(17 * 60 + 20).ArrivalDay == plain, "after five it waits for tomorrow all the same");

			// ---- Music fan -----------------------------------------------------------------------------------------
			Edit(s => { s.Secretary.Account.Field.NotedSides.Clear(); s.Secretary.Account.Crew.Clear(); });
			Staff(PlayerDesk.MusicFanTrait);
			int Notes() => desk.Office.Papers.Count(p => p.Title == "A note from Ruth Bell");
			void Monday() { do NextDay(); while (LocalSceneRoomService.Date(Today()).DayOfWeek != DayOfWeek.Monday); }
			desk.Office.Papers.Clear();
			Edit(s => s.Secretary.PaidThrough = Today() + 60);
			Monday();
			Check(Notes() == 1 && desk.Office.Papers.Any(p => p.Text.Contains("People Flip")), "on Monday the music fan points at the better flip");
			Monday();
			Check(desk.Office.Papers.Count(p => p.Text.Contains("People Flip")) == 1, "and never brings the same side up twice");

			// ---- Saves ----------------------------------------------------------------------------------------------
			string Digest() => JsonSerializer.Serialize(desk.CaptureState().Secretary, SaveGameService.TestJsonOptions);
			string saved = Digest();
			var load = JsonSerializer.Deserialize<PlayerSaveData>(
				JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(load, out message) && Digest() == saved && desk.Catalog.Points.Count == cut.Count &&
				desk.Field.NotedSides.Count > 0, "points, records of work and notes survive a save: " + message);

			GD.Print($"OFFICE_PEOPLE_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"OFFICE_PEOPLE_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
