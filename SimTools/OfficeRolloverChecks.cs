using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Staffing directive, required check 7 (second half): the office crosses New Year with a promotion contract running and
/// checks pending, and nothing is reset.
///
/// A staffed storefront with extra lines and fixtures runs from 1960 to mid-December, signs a four-week promotion contract,
/// and is left with a wholesale check due in late January and a quarter's royalty cheques to write. Then it goes into the
/// new year a day at a time: the office, the hire, the lines and the fixtures carry over, the contract runs out its four
/// paid weeks, payroll keeps its weekly cycle, the check arrives once, the royalties are signed once, and a save made on
/// January 2 restores the same office.
///
/// Carried along for the whole run: a road man promoted to distribution in the first week, a producer on two points who
/// cuts a side that week, and a shipping clerk on the 1960 floor who must be raised in September 1961 and 1963.
///
/// The default crosses into January 1965: five years of the whole world, an hour or more. --rollover-year=1961 runs the
/// same steps across the first New Year in a few minutes, before either rise.
///   --path . SimTools/OfficeRolloverChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class OfficeRolloverChecks : Node {
	private const string YearArg = "--rollover-year=";
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit", record = "chk_rollover_single";
			const float receivable = 250f, royalty = 40f;
			string wanted = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(YearArg, StringComparison.Ordinal));
			int year = wanted == null ? 1965 : int.Parse(wanted.Substring(YearArg.Length));
			Check(desk.FoundLabel("Rollover Checks", city, out string message), message);
			desk.DismissLienMorning();
			// Enough that five years of rent, wages and the founding paper never close the label: the test is about the calendar.
			desk.Label.cashReserves = 500000f;
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
				if (desk.IsGameOver) throw new InvalidOperationException($"the run ended on {clock.CurrentDate.ToShortString()}: {desk.GameOverReason}");
			}

			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId) && a.members.Count(m => m.isActive) >= 2);
			act.labelId = desk.Label.labelId;
			act.artistCreativeControl = false;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = record, title = "Rollover Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single to promote");
			desk.DebugSetPressStock(record, 500, 100, 600, 0f);

			var state = desk.CaptureState();
			state.WorkedCities.Add(city);
			state.Secretary.Account.Storefront = true;
			// The converted house, for room to carry four people.
			state.Secretary.Account.Building = 2;
			state.Secretary.Account.Services = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			OfficeCrewMember Crew(OfficeRole role, string name, float wage) => new() { Role = role, Name = name, Guarantee = wage, StartDay = Today(),
				PaidThrough = Today() + 7, Skills = new() { 70, 70, 70, 70, 70 } };
			state.Secretary.Account.Crew.Add(Crew(OfficeRole.ShippingClerk, "Walter Green", 40f));
			var rep = Crew(OfficeRole.RoadRep, "Leon Landry", 90f);
			rep.WeeksPaid = PlayerDesk.PromotionWeeks;
			for (int i = 0; i < PlayerDesk.PromotionAssignments; i++) rep.Practice.Add(new(OfficeRole.Distribution, Today(), "Worked the shelf."));
			state.Secretary.Account.Crew.Add(rep);
			var hired = Crew(OfficeRole.Producer, "June Reed", 230f);
			hired.Points = 2;
			state.Secretary.Account.Crew.Add(hired);
			state.Secretary.Employee = new OfficeEmployment {
				Person = new() { Id = "ruth-rollover", Name = "Ruth Bell", Shift = OfficeShift.FullWeek, Wage = 65f, Switchboard = 8 },
				StartDay = Today(), Guarantee = 65f
			};
			state.Secretary.PaidThrough = Today() + 7;
			state.Secretary.WorkCursor = Today() * 1440 + desk.NowMinute;
			Check(desk.RestoreState(state, out message), message);
			Check(desk.BuyFixture(OfficeFixture.Typewriter, out message) && desk.BuyFixture(OfficeFixture.SteelFiles, out message), message);

			Check(desk.Promote(OfficeRole.RoadRep, OfficeRole.Distribution, out message), message);

			foreach (var cover in desk.CoverCatalogFor(act).Take(2)) {
				Check(desk.TeachCover(act, cover.SongId, out message), message);
				for (int i = 0; i < 20 && !desk.MaterialOptionsFor(act).Any(c => c.SongId == cover.SongId); i++) NextDay();
			}
			string roomId = desk.StudioRoomIds().First(id => desk.StudioRoom(id, act.artistId) is { Specialist: false } r && r.CityId == city);
			int dateDay = Today() + 1;
			while (LocalSceneRoomService.Date(dateDay).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) dateDay++;
			Check(desk.BookProducerDate(act.artistId, desk.MaterialOptionsFor(act).Take(1).ToList(), roomId, dateDay, 10 * 60, 4,
				desk.ProducerDateEstimate(roomId, act.artistId, dateDay, 4), out message), message);
			int cut = desk.Masters.Count;
			while (Today() < dateDay) NextDay();
			clock.RestoreClock(clock.CurrentDate, 9);
			while (clock.CurrentHour < 15) Check(desk.PassTime(1, out message), message);
			Check(desk.Masters.Count > cut && desk.Catalog.Points.Count == 1, "the producer cut a side on two points");
			var side = desk.Masters[cut].Record;
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, side, 0f, 0f, clock.CurrentDate), "released the producer's side");
			desk.DebugSetPressStock(side.recordId, 400, 0, 400, 0f);
			NextDay();
			Check(desk.ArtistBuyIn(act, side.recordId, 50, out message) && desk.ProducerPointsOwed > 0, $"points accrue on its sales: {message}");

			void PayClosed() {
				foreach (var bill in desk.RoyaltyBills().Where(b => b.Closed).ToList())
					Check(desk.PayRoyalties(bill.Quarter, out message), message);
			}
			bool raised1961 = false, raised1963 = false;
			void CheckFloor() {
				var low = desk.OfficeCrew(OfficeRole.ShippingClerk);
				if (!raised1961 && clock.CurrentDate >= new GameDate(1961, 9, 17)) {
					raised1961 = true;
					Check(low.Guarantee == 46f && !low.Paused, $"September 1961: the clerk is on the $1.15 floor (${low.Guarantee:F2})");
				}
				if (!raised1963 && clock.CurrentDate >= new GameDate(1963, 9, 17)) {
					raised1963 = true;
					Check(low.Guarantee == 50f && !low.Paused, $"September 1963: the clerk is on the $1.25 floor (${low.Guarantee:F2})");
				}
			}

			var signing = new GameDate(year - 1, 12, 17);
			int month = clock.CurrentDate.month;
			while (clock.CurrentDate < signing) {
				NextDay();
				CheckFloor();
				if (clock.CurrentDate.month == month) continue;
				month = clock.CurrentDate.month;
				PayClosed();
				GD.Print($"at {clock.CurrentDate.ToShortString()}, ${desk.Label.cashReserves:N0}");
			}
			while (clock.CurrentDate.DayOfWeek == DayOfWeek.Sunday) NextDay();
			Check(desk.HasSecretary && desk.OfficeEmployee.Person.Name == "Ruth Bell" && desk.Office.Storefront,
				$"the hire and the storefront are still in place in December {year - 1}");
			if (year >= 1965) Check(raised1961 && raised1963, "both minimum-wage rises were passed and checked");
			PayClosed();
			Check(desk.SignContractPromo(record, new[] { city }, 75f, out message), message);
			int signed = Today();

			// Two things still to be paid when the year turns.
			state = desk.CaptureState();
			state.Secretary.Account.Catalog.Owed.Add(new OfficeRoyaltyDue { Quarter = (year - 1) * 4 + 3, ArtistId = act.artistId, Amount = royalty });
			Check(desk.RestoreState(state, out message), message);
			string payer = "onestop_chk_rollover";
			int dueWeek = ChartManager.Instance.GetCurrentChartWeek() + 5;
			desk.Label.wholesaleReceivables.Add(new WholesaleReceivable(dueWeek, payer, receivable));
			desk.Label.outstandingWholesaleReceivables += receivable;

			while (clock.CurrentDate < new GameDate(year - 1, 12, 31)) NextDay();
			var (services, fixtures, guarantee, deposit) = (desk.Office.Services, string.Join(",", desk.Office.Catalog.Fixtures),
				desk.OfficeEmployee.Guarantee, desk.Office.RentDeposit);
			float overhead = desk.OfficeMonthlyOverhead;
			int weeksPaid = desk.Field.Promo?.WeeksPaid ?? 0;
			Check(weeksPaid is > 0 and < PlayerDesk.ContractWeeks && desk.Label.wholesaleReceivables.Any(r => r.DistributorId == payer),
				$"New Year's Eve: the contract is {weeksPaid} of {PlayerDesk.ContractWeeks} weeks paid and the check is still out");

			while (clock.CurrentDate.year < year) NextDay();
			Check(desk.HasSecretary && desk.OfficeEmployee.Person.Name == "Ruth Bell" && !desk.OfficeEmployee.Paused &&
				desk.OfficeEmployee.Guarantee >= guarantee, "New Year's Day: the same person is on the same or better terms");
			Check(desk.Office.Storefront && desk.Office.Services == services && desk.Office.RentDeposit == deposit &&
				string.Join(",", desk.Office.Catalog.Fixtures) == fixtures && desk.OfficeMonthlyOverhead == overhead,
				"the storefront, lines, fixtures, deposit and overhead carry over");
			Check(desk.Field.Promo is { } running && running.WeeksPaid >= weeksPaid, "the contract is still running");
			var chief = desk.OfficeCrew(OfficeRole.Distribution);
			Check(chief is { Name: "Leon Landry", Paused: false } && chief.LastJob == "Promoted from road representative" &&
				chief.Practice.Count == PlayerDesk.PromotionAssignments && desk.OfficeCrew(OfficeRole.RoadRep) == null,
				"the promoted road man is still on the distribution desk, with his record");
			float points = desk.ProducerPointsOwed;
			desk.OweProducerPoints(desk.ReleasedRecords.First(r => r.baseRecord.recordId == side.recordId).baseRecord, 100f);
			Check(desk.OfficeCrew(OfficeRole.Producer) is { Points: 2 } && desk.Catalog.Points.Count == 1 && desk.ProducerPointsOwed > points,
				"the producer's points still attach to the side cut in 1960");

			while (clock.CurrentDate.day < 2) NextDay();
			string Digest() {
				var s = desk.CaptureState();
				return JsonSerializer.Serialize(new { s.Secretary, desk.Label.cashReserves }, SaveGameService.TestJsonOptions);
			}
			string before = Digest();
			var save = JsonSerializer.Deserialize<PlayerSaveData>(
				JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(save, out message) && Digest() == before, "a save made on January 2 restores the same office: " + message);

			float cash = desk.Label.cashReserves;
			float owing = desk.RoyaltyBills().First(b => b.Quarter == (year - 1) * 4 + 3).Amount;
			Check(owing >= royalty && desk.PayRoyalties((year - 1) * 4 + 3, out message) && Math.Abs(desk.Label.cashReserves - (cash - owing)) < .01f &&
				!desk.PayRoyalties((year - 1) * 4 + 3, out _), "last quarter's royalties are signed once in January: " + message);

			int paidWeeks = weeksPaid, lastPayday = desk.OfficeEmployee.LastCheck?.Day ?? 0, paydays = 0;
			var end = new GameDate(year, 2, 19);
			while (clock.CurrentDate < end) {
				NextDay();
				if (desk.Field.Promo is { } promo) paidWeeks = Math.Max(paidWeeks, promo.WeeksPaid);
				if (desk.OfficeEmployee?.LastCheck is { } check && check.Day != lastPayday) { lastPayday = check.Day; paydays++; }
			}
			Check(desk.Field.Promo == null && desk.Office.Papers.Any(p => p.Title == "Promotion contract ended") &&
				Today() - signed > 7 * PlayerDesk.ContractWeeks, "the contract ran out its four weeks and did not renew");
			Check(paydays >= 6 && desk.HasSecretary, $"payroll kept its weekly cycle into February ({paydays} paydays)");
			Check(!desk.Label.wholesaleReceivables.Any(r => r.DistributorId == payer), "the pending check was collected");

			GD.Print($"OFFICE_ROLLOVER_CHECKS_PASS checks={checks} year={year}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"OFFICE_ROLLOVER_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
