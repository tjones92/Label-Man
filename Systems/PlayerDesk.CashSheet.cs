using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What a line on the cash sheet is for. The order here is the order the sheet lists them.</summary>
public enum CashKind { Wages, Extras, FinalWages, Field, Tolls, Rent, Upkeep, Office, Deposit, PlantCredit, Legal, Backer, Lien, Receipt, Royalties, Disputed }

/// <summary>One dated amount. <see cref="Uncovered"/> marks a bill the drawer couldn't meet when it falls due: it is
/// listed, but not added into any total, since the game wouldn't post it (a clerk goes off the schedule instead).</summary>
public sealed record CashLine(CashKind Kind, string Name, float Amount, GameDate? Date, bool Uncovered = false);

/// <summary>Staff directive §9: the drawer, what's committed before the bank looks, what's expected by then and what
/// the bank will see, side by side. Read-only.</summary>
public sealed record CashSheet(GameDate Check, float Drawer, IReadOnlyList<CashLine> Committed, float Royalties, float CashAfter,
	string Outcome, bool WouldClose, IReadOnlyList<CashLine> Expected, IReadOnlyList<CashLine> Later,
	IReadOnlyList<CashLine> AfterCheck, IReadOnlyList<CashLine> ToSign, IReadOnlyList<CashLine> Disputed) {
	public float CommittedTotal => Committed.Where(l => !l.Uncovered).Sum(l => l.Amount);
	public float ExpectedTotal => Expected.Sum(l => l.Amount);
}

public partial class PlayerDesk {
	public CashSheet BuildCashSheet() {
		if (Label == null) return null;
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		var first = FirstOfNextMonth(today);
		int checkDay = LocalSceneRoomService.Day(first);
		float drawer = Label.cashReserves;
		var bank = NextSolvencyCheck(drawer);

		var payroll = OfficePayrollForecast();
		var committed = BillsBeforeCheck(ref payroll, first, drawer);
		if (bank.BackerPayment > .005f) committed.Add(new(CashKind.Backer, $"Payment to {backer.BackerName}", bank.BackerPayment, first));
		if (bank.LienPayment > .005f) committed.Add(new(CashKind.Lien, "The lien's deadline", bank.LienPayment, first));
		var after = new List<CashLine>();
		ForecastOfficeChecks(ref payroll, checkDay + 6, bank.CashAfter, after);

		// Money coming in: the same dated routes CASH OPTIONS shows as owed. Calling on a shop isn't money on the way.
		var expected = new List<CashLine>();
		var later = new List<CashLine>();
		foreach (var option in CashOptions().Where(o => o.Certainty == CashCertainty.Owed && o.Route != "Collect account balances" && o.Expected > .005f)) {
			bool royalty = option.Route == "Performance royalties";
			string name = option.Route switch {
				"Check in the mail" => $"Check in the mail, {option.Prerequisite}",
				"Wholesale invoice" => $"Invoice, {option.Prerequisite}",
				"Distributor's account" => $"Statement, {option.Prerequisite}",
				"Bank the checks" => "Checks in the office, if you bank them",
				_ => option.Route
			};
			var line = new CashLine(royalty ? CashKind.Royalties : CashKind.Receipt, name, option.Expected, option.CashDate);
			// The society's statement lands the morning of the 1st, ahead of the bank; anything else counting that day is late.
			bool inTime = option.CashDate is { } date && (date < first || royalty && LocalSceneRoomService.Day(date) <= checkDay);
			(inTime ? expected : later).Add(line);
		}
		if (!AtHome && ChecksHere.Any())
			later.Add(new(CashKind.Receipt, "Checks waiting at the office", ChecksHere.Sum(c => c.Amount), null));

		var toSign = RoyaltyBills().Where(b => b.DueDay < checkDay)
			.Select(b => new CashLine(CashKind.Royalties, $"Royalties {b.Name}{(b.Overdue ? ", overdue" : "")}", b.Amount, LocalSceneRoomService.Date(b.DueDay))).ToList();
		if (OfficeEmployee is { Paused: true, Arrears: > 0 } held)
			toSign.Add(new(CashKind.Wages, $"{held.Person.Name}, pay held", held.Arrears, null));
		toSign.AddRange(Office.Crew.Where(m => m.Paused && m.Arrears > 0)
			.Select(m => new CashLine(CashKind.Wages, $"{m.Name}, pay held", m.Arrears, null)));

		var disputed = Office.ShortPayments
			.Select(p => new CashLine(CashKind.Disputed, $"{p.House} held back", p.Owed, LocalSceneRoomService.Date(p.Day))).ToList();

		return new(first, drawer, committed, PerformanceDueBy(checkDay), bank.CashAfter, bank.Outcome, bank.WouldClose,
			expected.OrderBy(Due).ToList(), later.OrderBy(Due).ToList(), after, toSign, disputed);

		static int Due(CashLine l) => l.Date is { } date ? LocalSceneRoomService.Day(date) : int.MaxValue;
	}

	/// <summary>For a spend being weighed (a signing advance): the wages falling due before the next check, and what the
	/// bank would see after the spend and every committed bill. Unlike <see cref="NextSolvencyCheck"/> it counts wages the
	/// drawer couldn't meet, so a shortfall shows as one. A warning only; nothing is refused on it.</summary>
	public (GameDate Check, float Payroll, float Left) PayrollAfterSpending(float cashAfterSpend) {
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		var first = FirstOfNextMonth(today);
		var payroll = OfficePayrollForecast();
		var bills = BillsBeforeCheck(ref payroll, first, float.MaxValue);
		float wages = bills.Where(l => l.Kind is CashKind.Wages or CashKind.Extras or CashKind.FinalWages).Sum(l => l.Amount);
		float left = cashAfterSpend - bills.Sum(l => l.Amount) + PerformanceDueBy(LocalSceneRoomService.Day(first));
		left -= ForecastBackerPayment(first, left);
		left -= ForecastLienPayment(first, left);
		return (first, wages, left);
	}

	/// <summary>Everything that posts before the bank looks on <paramref name="first"/>, as dated lines: payroll and signed
	/// field costs through the night before, one-off bills falling in between, then the 1st's overhead and tolls. The
	/// backer and the lien come after, out of what's left, so <see cref="NextSolvencyCheck"/> adds them.</summary>
	private List<CashLine> BillsBeforeCheck(ref OfficeForecast payroll, GameDate first, float cash) {
		int checkDay = LocalSceneRoomService.Day(first);
		var lines = new List<CashLine>();
		ForecastOfficeChecks(ref payroll, checkDay - 1, cash, lines);
		AddOneOffBills(lines, SceneDay, checkDay);
		var (level, rent, overhead) = OverheadOn(checkDay);
		lines.Add(new(CashKind.Rent, PremisesName(level), rent, first));
		if (Math.Abs(overhead - rent) > .005f) lines.Add(new(CashKind.Upkeep, "Phone, postage and upkeep", overhead - rent, first));
		if (UnbilledOfficeTolls > .005f) lines.Add(new(CashKind.Tolls, "Long distance", UnbilledOfficeTolls, first));
		return lines;
	}

	/// <summary>The overhead the 1st will charge, allowing for a move or an installation booked before then.</summary>
	private (int Level, float Rent, float Overhead) OverheadOn(int checkDay) {
		int level = OfficePremisesLevel;
		float rent = OfficeRent, overhead = OfficeMonthlyOverhead;
		if (Office.MoveDay is int move && move < checkDay) {
			level = Office.MoveTo >= 2 ? Office.MoveTo : 1;
			overhead += PremisesRent(level) - rent;
			rent = PremisesRent(level);
		}
		if (Office.ServiceOrder is { } order && order.Day < checkDay) overhead += ServiceMonthly(order.Services);
		return (level, rent, overhead);
	}

	/// <summary>Bills already booked that post once, on their own day, from <paramref name="from"/> up to but not including
	/// <paramref name="to"/>: the plant's credit run, a producer's date, launch campaigns, overflow storage, a booked move
	/// (its deposit kept apart from its expense) and a telephone installation.</summary>
	private void AddOneOffBills(List<CashLine> lines, int from, int to) {
		bool Within(int day) => day >= from && day < to;
		if (plantCredit != null && PlantCreditDueDay() is int due && Within(due))
			lines.Add(new(CashKind.PlantCredit, "The plant's run", plantCredit.Amount, LocalSceneRoomService.Date(due)));
		AddLegalBills(lines, from, to);
		if (Field.Date is { Running: false, Estimate: > 0 } date && Within(date.Day))
			lines.Add(new(CashKind.Field, $"{date.ActName}'s session, estimated", date.Estimate, LocalSceneRoomService.Date(date.Day)));
		foreach (var release in planned.Where(p => p.Dated && p.MarketingBudget > 0f && Within(LocalSceneRoomService.Day(p.Date))))
			lines.Add(new(CashKind.Field, $"Launch campaign, {release.Master.SongTitle}",
				release.MarketingBudget * LaunchCampaignMultiplier(release.MarketingBudget), release.Date));
		if (OfficeOverflowWeekly > 0f)
			for (int day = from + 1; day < to; day++)
				if (LocalSceneRoomService.Date(day).DayOfWeek == DayOfWeek.Monday)
					lines.Add(new(CashKind.Upkeep, "Overflow storage", OfficeOverflowWeekly, LocalSceneRoomService.Date(day)));
		if (Office.MoveDay is int move && Within(move)) {
			float deposit = PremisesRent(Office.MoveTo >= 2 ? Office.MoveTo : 1) - Office.RentDeposit;
			var when = LocalSceneRoomService.Date(move);
			lines.Add(new(CashKind.Office, "Movers", OfficeMoveCost, when));
			if (Math.Abs(deposit) > .005f) lines.Add(new(CashKind.Deposit, "New deposit, less the old one coming back", deposit, when));
		}
		if (Office.ServiceOrder is { } order && Within(order.Day))
			lines.Add(new(CashKind.Office, "Telephone installation", ServiceConnection(order.Services), LocalSceneRoomService.Date(order.Day)));
	}

	/// <summary>The plant collects at the close of a Friday, once the chart week reaches the week it named.</summary>
	private int PlantCreditDueDay() {
		int friday = SceneDay;
		while (LocalSceneRoomService.Date(friday).DayOfWeek != DayOfWeek.Friday) friday++;
		return friday + Math.Max(0, plantCredit.DueWeek - (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) - 1) * 7;
	}

	/// <summary>What the lien takes from the till if its deadline falls on this 1st: cash above zero only, and on the final
	/// reckoning all or nothing.</summary>
	private float ForecastLienPayment(GameDate check, float cash) {
		if (lien == null || check < lien.Deadline || lien.Extended && lien.PendingDeadline.HasValue) return 0f;
		float due = LienPayBar();
		return lien.IsReckoning && cash < due ? 0f : Math.Min(due, Math.Max(0f, cash));
	}
}
