using System;
using System.Linq;
using Godot;

/// <summary>
/// Early-game directive V2, Phase 1A gate: correct quotes, prerequisites, due dates and event order for the release
/// completion preflight, the CASH OPTIONS card and the solvency wording. It predicts the monthly reckoning with
/// NextSolvencyCheck / ClosureCheckIfNothingChanges, then advances the real clock and compares against what the
/// bank actually did, so the wording cannot drift from OnMonthChanged's order (overhead first, then the check).
///   --path . SimTools/CashPlanningChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints CASH_PLANNING_CHECKS_PASS / _FAIL.
/// </summary>
public partial class CashPlanningChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; }

	public override void _Ready() {
		try {
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Cash Planning Checks", "new_york", FoundingArchetype.ExMusician, out var message), "Found: " + message);
			desk.SetCarForChecks(PlayerDesk.CarKind.Original); // this check is about gas and the books, not the bus (TransportChecks covers the bus)
			var label = desk.Label;
			float overhead = label.GetMonthlyOverhead();
			Check(Math.Abs(overhead - CityProfiles.MonthlyOverhead("new_york")) < .01f, $"NYC overhead read from the city profile ({overhead})");

			// Due dates: the next check is the 1st of next month, after that month's overhead.
			var next = desk.NextSolvencyCheck(label.cashReserves);
			Check(next.Date == Next(clock.CurrentDate), "Next check is the 1st of next month");
			Check(next.Days == (int)(new DateTime(next.Date.year, next.Date.month, 1) - new DateTime(clock.CurrentDate.year, clock.CurrentDate.month, clock.CurrentDate.day)).TotalDays, "Days to the check");
			Check(Math.Abs(next.CashAfter - (label.cashReserves - overhead)) < .01f && next.Outcome == "in the black", "Black check reads cash less overhead");
			Check(PlayerDesk.SolvencyRuleText.Contains("1st") && PlayerDesk.SolvencyRuleText.Contains("after that month's overhead"), "F7 wording names the real order");
			Check(CityProfiles.MonthlyOverhead("fallback-city") == 75f && overhead == 175f, "opening rates stay at $75 fallback and $175 New York");
			const OfficePhoneService lineAndKey = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			var originalOffice = desk.CaptureState();
			var accountFixture = desk.CaptureState();
			accountFixture.Secretary.Account.Storefront = true;
			accountFixture.Secretary.Account.Services = lineAndKey;
			accountFixture.Secretary.Account.Tolls.Add(new("Pressing plant", "record-check", "June Bell", LocalSceneRoomService.Day(clock.CurrentDate), 5, 3f));
			Check(desk.RestoreState(accountFixture, out message), message);
			Check(CityProfiles.StorefrontRent("fallback-city") + CityProfiles.OfficeBaseOverhead + PlayerDesk.ServiceMonthly(lineAndKey) == 158f &&
				CityProfiles.StorefrontRent("billings") == 60f && desk.OfficeRent == 225f &&
				PlayerDesk.ServiceConnection(lineAndKey) == 55f &&
				desk.NextSolvencyCheck(5000f).Overhead == 35f + 225f + 18f + 3f,
				"the storefront, connection fee and variable toll stay distinct in the quote");
			Check(desk.RestoreState(originalOffice, out message), message);

			// The payroll fixture represents a signed agreement paid through the end of its first cycle.
			var staffed = desk.CaptureState();
			int payday = LocalSceneRoomService.Day(clock.CurrentDate) + 3;
			staffed.Secretary.PaidThrough = payday;
			staffed.Secretary.Employee = new OfficeEmployment {
				Person = new OfficeApplicant { Id = "check-typist", Name = "June Bell", Shift = OfficeShift.Morning, Wage = 28f },
				StartDay = payday - 7, Guarantee = 28f, ExtraMinutes = 60
			};
			Check(desk.RestoreState(staffed, out message), "Restore signed office agreement: " + message);
			int renewals = 1 + (LocalSceneRoomService.Day(next.Date) - 1 - payday) / 7;
			float forecast = desk.NextSolvencyCheck(5000f).Overhead;
			Check(Math.Abs(forecast - (overhead + 28f * renewals + 2.10f)) < .01f,
				"Forecast includes each guarantee and adds previously worked overtime only once");
			Check(Math.Abs(desk.NextSolvencyCheck(28f).Overhead - overhead) < .01f,
				"An unaffordable renewal commits no weekly guarantee");
			desk.DismissSecretary();
			desk.Label.cashReserves += 2.10f;
			desk.Label.monthlyExpenses -= 2.10f;

			// Quotes and prerequisites: a fresh label owes a signing, a studio date and a first run.
			var plan = desk.PreviewReleaseCompletion();
			Check(plan.Remaining.Select(s => s.Kind).SequenceEqual(new[] { PlayerDesk.CompletionStageKind.Signing, PlayerDesk.CompletionStageKind.Studio, PlayerDesk.CompletionStageKind.Pressing }),
				"Fresh label: sign, record, press");
			Check(plan.Remaining[0].Estimate && plan.Remaining[0].Cost == 0f, "Signing is an estimate with no invented advance");
			Check(Math.Abs(plan.Remaining[1].Cost - desk.SessionCost(PlayerDesk.StudioTier.Budget, PlayerDesk.MinSessionHours)) < .01f && plan.Remaining[1].Estimate,
				"Without an act the studio stage is the budget-room estimate");
			Check(Math.Abs(plan.Remaining[2].Cost - PlayerDesk.PressingCost(PlayerDesk.PressMinimumOrder)) < .01f && Math.Abs(plan.Remaining[2].Cost - 128f) < .01f,
				"First run is the code's 500-copy price ($128)");
			Check(!plan.HasIncome && plan.SellableStock == 0 && plan.PressingsInFlight == 0, "Nothing is working for a fresh label");
			var signingOnly = desk.PreviewReleaseCompletion(100f, PlayerDesk.CompletionStageKind.Signing);
			Check(signingOnly.Remaining.All(s => s.Kind != PlayerDesk.CompletionStageKind.Signing) && Math.Abs(signingOnly.CashAfter - (label.cashReserves - 100f)) < .01f,
				"A spend that covers a stage drops it and is deducted once");

			// Warning thresholds: funded route = no warning; a spend that strands the studio names it.
			float route = plan.RemainingCost;
			Check(desk.CompletionWarning(0f) == null, "A funded opening raises no warning");
			string studioShort = desk.CompletionWarning(label.cashReserves - route + 1f, PlayerDesk.CompletionStageKind.Signing);
			Check(studioShort != null && studioShort.Contains("press a first run is unfunded"), "Leaving $1 short names the pressing stage: " + studioShort);
			string bothShort = desk.CompletionWarning(label.cashReserves - 10f, PlayerDesk.CompletionStageKind.Signing);
			Check(bothShort != null && bothShort.Contains("record an a and a b side is unfunded"), "Leaving $10 names the studio stage first: " + bothShort);
			Check(!bothShort.Contains("Already working for you"), "No qualification without stock, runs or receivables");

			// CASH OPTIONS can be empty, and says so (§4.2: the never-empty invariant is removed).
			// The only line is the backer ask (§4.3), blocked until there's an act to back.
			Check(desk.CashOptions().All(o => o.Route == "Ask a backer" && !o.Executable && o.Certainty == PlayerDesk.CashCertainty.Blocked),
				"A fresh label with nothing pressed has no executable cash route; the backer ask is blocked until an act is signed");

			// Stranded-away fix: out of town on negative cash, the drive home still goes, gas on the tab like
			// the motel; any other trip stays gated on cash.
			{
				float cashSaved = label.cashReserves, expensesSaved = label.monthlyExpenses;
				var near = desk.ReachableCities().OrderBy(c => desk.DriveQuote(desk.CurrentCityId, c.cityId).Hours).ThenBy(c => c.cityId, StringComparer.Ordinal).First();
				Check(desk.DriveTo(near.cityId, out var drove) && !desk.AtHome, "Drive out: " + drove);
				label.cashReserves = -391f;
				var onward = desk.ReachableCities().First(c => c.cityId != label.homeCityId && desk.DriveQuote(desk.CurrentCityId, c.cityId).Gas > 0f);
				Check(!desk.DriveTo(onward.cityId, out var refused) && refused.Contains("short of"), "Outbound trips stay cash-gated: " + refused);
				float gasHome = desk.DriveQuote(desk.CurrentCityId, label.homeCityId).Gas;
				Check(desk.DriveHome(out var home) && desk.AtHome, "The drive home goes on negative cash: " + home);
				Check(Math.Abs(label.cashReserves - (-391f - gasHome)) < .01f, $"Gas home books on the tab ({label.cashReserves:F2})");
				label.cashReserves = cashSaved; label.monthlyExpenses = expensesSaved;
			}

			// Event order, run on the real clock. Cash below one month's overhead: the first check goes red.
			label.cashReserves = overhead * .5f;
			var predicted = desk.NextSolvencyCheck(label.cashReserves);
			Check(predicted.CashAfter < 0 && predicted.Outcome == "red check 1 of 3" && !predicted.WouldClose, "Predicted first red check");
			var closing = desk.ClosureCheckIfNothingChanges();
			var expectedClose = predicted.Date; for (int i = 0; i < 2; i++) expectedClose = Next(expectedClose);
			Check(closing.HasValue && closing.Value == expectedClose, $"Closure predicted on the third red check ({closing?.ToShortString()} vs {expectedClose.ToShortString()})");
			float cashBefore = label.cashReserves;
			AdvanceTo(predicted.Date);
			Check(desk.MonthsInTheRed == 1 && !desk.IsGameOver, $"Actual: one red check on {predicted.Date.ToShortString()} (count {desk.MonthsInTheRed})");
			Check(Math.Abs(label.cashReserves - (cashBefore - overhead)) < .01f, $"Actual cash after the 1st is cash less overhead only ({label.cashReserves:F2} vs {cashBefore - overhead:F2})");
			var second = desk.NextSolvencyCheck(label.cashReserves);
			Check(second.Outcome == "red check 2 of 3" && desk.ClosureCheckIfNothingChanges() == expectedClose, "Second check and closure date stay consistent");

			// Climbing back above $0 before the check resets the count (the existing rule, unchanged).
			label.cashReserves = overhead + 50f;
			var black = desk.NextSolvencyCheck(label.cashReserves);
			// $50 after the reset still drains: three fresh red checks follow, so the forecast closes on the third of them.
			Check(black.Outcome == "in the black: the red count resets" && desk.ClosureCheckIfNothingChanges() == Next(Next(Next(black.Date))),
				$"Back above water resets the count, then the forecast restarts it ({desk.ClosureCheckIfNothingChanges()?.ToShortString()})");
			AdvanceTo(black.Date);
			Check(desk.MonthsInTheRed == 0 && Math.Abs(label.cashReserves - 50f) < .01f, "Actual: the count resets after overhead leaves cash at or above $0");

			var withTollBill = desk.CaptureState();
			withTollBill.Secretary.Account.Storefront = true;
			withTollBill.Secretary.Account.Services = lineAndKey;
			withTollBill.Secretary.Account.Tolls.Add(new("Pressing plant", "record-check", "June Bell", LocalSceneRoomService.Day(clock.CurrentDate), 5, 3f));
			Check(desk.RestoreState(withTollBill, out message), message);
			label = desk.Label;
			label.cashReserves = 500f;
			var withBills = desk.NextSolvencyCheck(label.cashReserves);
			AdvanceTo(withBills.Date);
			Check(Math.Abs(label.cashReserves - withBills.CashAfter) < .01f && desk.Office.LastTollBill == 3f &&
				desk.UnbilledOfficeTolls == 0f && desk.NextSolvencyCheck(label.cashReserves).Overhead == desk.OfficeMonthlyOverhead,
				"the bank reads cash after the storefront bill and the $3 toll is charged once");
			overhead = desk.OfficeMonthlyOverhead;

			// Staff directive §9: the cash sheet's lines, summed, are what the clock then does to the drawer.
			{
				label.cashReserves = 2000f;
				int today = LocalSceneRoomService.Day(clock.CurrentDate), week = ChartManager.Instance.GetCurrentChartWeek();
				var office = desk.CaptureState();
				office.Secretary.PaidThrough = today + 3;
				office.Secretary.Employee = new OfficeEmployment {
					Person = new OfficeApplicant { Id = "check-typist", Name = "June Bell", Shift = OfficeShift.Morning, Wage = 28f },
					StartDay = today - 4, Guarantee = 28f, ExtraMinutes = 60
				};
				office.Secretary.Account.Crew.Add(new OfficeCrewMember { Role = OfficeRole.ShippingClerk, Name = "Al Roe", Guarantee = 50f,
					StartDay = today - 3, PaidThrough = today + 4, Skills = new() { 60, 60, 60, 60, 60 }, Practice = new() });
				office.Secretary.Account.ServiceOrder = new(OfficePhoneService.Hunting, desk.OfficeServiceDate(OfficePhoneService.Hunting));
				office.Secretary.Account.ShortPayments.Add(new() { Id = "check-short", House = "Ace Record Supply", DistributorId = "check-house", Day = today, Face = 100f, Owed = 12f });
				office.Secretary.Account.Checks.Add(new() { Id = "check|sheet", From = "Ace Record Supply", Amount = 33f, Firm = true,
					State = MailedCheckState.Banked, WrittenDay = today, ArrivesDay = today, CreditDay = today + 6 });
				Check(desk.RestoreState(office, out message), message);
				label = desk.Label;
				desk.DebugSetPlantCredit(new PlayerDesk.PlantCredit { RecordId = "record-check", Amount = 40f, DueWeek = week + 2 });

				var sheet = desk.BuildCashSheet();
				var bank = desk.NextSolvencyCheck(label.cashReserves);
				float Sum(CashKind kind) => sheet.Committed.Where(l => l.Kind == kind).Sum(l => l.Amount);
				int paydays = 1 + (LocalSceneRoomService.Day(sheet.Check) - 1 - (today + 3)) / 7;
				int crewDays = 1 + (LocalSceneRoomService.Day(sheet.Check) - 1 - (today + 4)) / 7;
				Check(Math.Abs(sheet.CommittedTotal - bank.Overhead) < .01f && Math.Abs(sheet.CashAfter - bank.CashAfter) < .01f &&
					Math.Abs(sheet.Drawer - sheet.CommittedTotal - sheet.CashAfter) < .01f, "The sheet and the bank forecast are one sum");
				Check(Math.Abs(Sum(CashKind.Wages) - (28f * paydays + 50f * crewDays)) < .01f && Math.Abs(Sum(CashKind.Extras) - 2.10f) < .01f,
					$"Guaranteed payroll and approved extras are listed apart ({Sum(CashKind.Wages):F2}, {Sum(CashKind.Extras):F2})");
				Check(Sum(CashKind.PlantCredit) == 40f && Sum(CashKind.Office) == 5f && Math.Abs(Sum(CashKind.Rent) + Sum(CashKind.Upkeep) - (overhead + 3f)) < .01f,
					"Plant credit, the installation, and next month's rent and upkeep with the new service");
				Check(sheet.Expected.Count == 1 && sheet.ExpectedTotal == 33f && sheet.Disputed.Single().Amount == 12f && sheet.ToSign.Count == 0,
					"The deposited check is expected; the held-back money is in dispute, not expected");
				Check(sheet.AfterCheck.Count > 0 && sheet.AfterCheck.All(l => l.Date >= sheet.Check), "Paydays from the 1st follow the bank's check");

				label.cashReserves = 10f;
				var thin = desk.BuildCashSheet();
				Check(thin.Committed.Any(l => l.Uncovered) && Math.Abs(thin.Drawer - thin.CommittedTotal - thin.CashAfter) < .01f,
					"Wages the drawer can't meet are shown, and left out of the total");
				label.cashReserves = 2000f;

				// The signing sheet warns about the payroll, and still lets the signing through.
				var roomy = desk.PreviewOfferResources(0f);
				float wages = Sum(CashKind.Wages) + Sum(CashKind.Extras);
				Check(Math.Abs(roomy.Wages.Payroll - wages) < .01f && Math.Abs(roomy.Wages.Left - sheet.CashAfter) < .01f &&
					roomy.Rows.Any(r => r.Rubric.StartsWith("Payroll to")) && roomy.Rows.All(r => !r.Warn || !r.Rubric.StartsWith("Then")),
					$"The signing sheet lists the payroll and what's left ({roomy.Wages.Payroll:F2}, {roomy.Wages.Left:F2})");
				label.cashReserves = 800f;
				var tight = desk.PreviewOfferResources(200f);
				Check(tight.AdvanceAffordable && tight.Wages.Left < 0 && tight.Rows.Any(r => r.Warn && r.Value.Contains("short at the bank's check")),
					$"An advance the reserve allows but payroll doesn't is flagged, not refused ({tight.Wages.Left:F2})");
				var refused = desk.PreviewOfferResources(label.cashReserves);
				Check(!refused.AdvanceAffordable && refused.PayrollLine.Contains("short") && !refused.PayrollLine.Contains("still sign"),
					"when the reserve blocks the advance, the payroll line doesn't promise a signing");
				label.cashReserves = 2000f;

				AdvanceTo(sheet.Check);
				float dawn = sheet.AfterCheck.Where(l => l.Date == sheet.Check).Sum(l => l.Amount);
				Check(Math.Abs(label.cashReserves - (sheet.CashAfter + sheet.ExpectedTotal - dawn)) < .01f,
					$"On the 1st the drawer is the sheet's figure plus the check that cleared ({label.cashReserves:F2} vs {sheet.CashAfter + sheet.ExpectedTotal - dawn:F2})");
				float atFirst = label.cashReserves;
				for (int i = 0; i < 6; i++) clock.EndDay();
				float following = sheet.AfterCheck.Where(l => l.Date > sheet.Check).Sum(l => l.Amount);
				Check(Math.Abs(label.cashReserves - (atFirst - following)) < .01f, $"The week after pays what was listed ({label.cashReserves:F2} vs {atFirst - following:F2})");

				var cleared = desk.CaptureState();
				cleared.Secretary.Employee = null;
				cleared.Secretary.PaidThrough = null;
				cleared.Secretary.Account.Crew.Clear();
				cleared.Secretary.Account.ShortPayments.Clear();
				Check(desk.RestoreState(cleared, out message), message);
				label = desk.Label;
				overhead = desk.OfficeMonthlyOverhead;
			}

			// The ceiling: a check below the credit floor closes the label at once, and the forecast says so.
			label.cashReserves = desk.CreditFloor + overhead - 1f;
			var floor = desk.NextSolvencyCheck(label.cashReserves);
			Check(floor.WouldClose && floor.Outcome.Contains("overdraft ceiling") && desk.ClosureCheckIfNothingChanges() == floor.Date, "Ceiling closure predicted");
			AdvanceTo(floor.Date);
			Check(desk.IsGameOver && desk.GameOverReason.Contains("credit line"), "Actual: the ceiling closes the label on that check");

			GD.Print($"CASH_PLANNING_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PushError($"CASH_PLANNING_CHECKS_FAIL after {checks} checks: {e}");
			GetTree().Quit(3);
		}
	}

	private static GameDate Next(GameDate d) => d.month == 12 ? new GameDate(d.year + 1, 1, 1) : new GameDate(d.year, d.month + 1, 1);
	private static void AdvanceTo(GameDate date) {
		for (int guard = 0; guard < 40 && TimeManager.Instance.CurrentDate < date; guard++) TimeManager.Instance.EndDay();
		if (TimeManager.Instance.CurrentDate < date) throw new InvalidOperationException("Clock did not reach " + date.ToShortString());
	}
}
