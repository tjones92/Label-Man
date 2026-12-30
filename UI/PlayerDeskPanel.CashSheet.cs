using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private static string Dollars(float amount) {
		string digits = MathF.Abs(amount - MathF.Round(amount)) < .005f ? $"${MathF.Abs(amount):N0}" : $"${MathF.Abs(amount):N2}";
		return amount < -.005f ? "−" + digits : digits;
	}

	private static string SheetDay(GameDate date) => $"{date.ShortMonthName} {date.day}";

	/// <summary>Staff directive §9: the drawer, less what's committed before the first, down to what the bank will see; then
	/// what's committed and what's expected, line by line.</summary>
	private void DrawCashSheet(PlayerDesk desk) {
		var sheet = desk.BuildCashSheet();
		if (sheet == null) return;
		string first = SheetDay(sheet.Check);
		FileHeading("CASH SHEET", $"To the bank's check, {first}", AccountsInk);

		// The sum once, ruled like the columns under it.
		var sum = new VBoxContainer { CustomMinimumSize = new Vector2(620, 0), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
		sum.AddThemeConstantOverride("separation", 0);
		content.AddChild(sum);
		AccountLine(sum, "In the drawer", Dollars(sheet.Drawer), ink: sheet.Drawer < 0 ? CashRed : null);
		AccountLine(sum, "Less committed before the check", Dollars(sheet.CommittedTotal));
		if (sheet.Royalties > .005f) AccountLine(sum, "Plus the performing-rights society, that morning", Dollars(sheet.Royalties));
		AccountLine(sum, "Left when the bank looks", Dollars(sheet.CashAfter), total: true, ink: sheet.CashAfter < 0 ? CashRed : null);
		AccountNote(sum, $"The bank's verdict: {sheet.Outcome}.", sheet.CashAfter < 0 ? CashRed : null);
		if (sheet.ExpectedTotal - sheet.Royalties > .005f)
			AccountNote(sum, "Money still on its way isn't counted until the bank has it.");
		float deferred = sheet.Later.Sum(l => l.Amount);
		if (deferred > .005f)
			AccountNote(sum, $"{Dollars(deferred)} is out on deferred credit (often 12–18 week wholesale terms) — it won't hit the drawer until each house pays.");

		var columns = new HBoxContainer();
		columns.AddThemeConstantOverride("separation", 44);
		content.AddChild(columns);
		VBoxContainer Column(string heading) {
			var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin };
			box.AddThemeConstantOverride("separation", 0);
			box.AddChild(FileText(heading, PaperTheme.Print, 15, AccountsInk));
			columns.AddChild(box);
			return box;
		}

		var owing = Column("COMMITTED BEFORE THE CHECK");
		foreach (var section in sheet.Committed.GroupBy(l => CashSection(l.Kind)).OrderBy(g => g.Min(l => l.Kind))) {
			SheetSection(owing, section.Key);
			SheetLines(owing, section.ToList());
		}
		AccountLine(owing, "Committed", Dollars(sheet.CommittedTotal), total: true);

		var coming = Column("EXPECTED, NOT YET SPENDABLE");
		SheetSection(coming, $"By {first}");
		if (sheet.Expected.Count == 0) AccountNote(coming, "Nothing is due in before then.");
		SheetLines(coming, sheet.Expected);
		AccountLine(coming, "Expected", Dollars(sheet.ExpectedTotal), total: true);
		if (sheet.Later.Count > 0) {
			SheetSection(coming, "Later, or not dated");
			SheetLines(coming, sheet.Later);
		}

		void Below(string heading, IReadOnlyList<CashLine> lines, string note) {
			if (lines.Count == 0) return;
			var box = new VBoxContainer();
			box.AddThemeConstantOverride("separation", 0);
			content.AddChild(box);
			box.AddChild(FileText(heading, PaperTheme.Print, 15, AccountsInk));
			SheetLines(box, lines);
			AccountNote(box, note);
		}
		Below("DUE IN THE WEEK AFTER THE CHECK", sheet.AfterCheck, "These post after the bank has looked, out of what's left.");
		Below("OWED, PAID ONLY WHEN YOU SIGN", sheet.ToSign, "Not taken from the figures above. Royalties and held pay are under STAFF.");
		Below("HELD BACK AND IN DISPUTE", sheet.Disputed, "Neither spendable nor expected until the house pays.");

		var notes = new VBoxContainer();
		content.AddChild(notes);
		if (desk.Office.RentDeposit > 0f)
			AccountNote(notes, $"{Dollars(desk.Office.RentDeposit)} is on deposit with the landlord. It comes back when you move; it isn't an expense and can't be spent.");
		if (desk.Field.Route is { } route)
			AccountNote(notes, $"Road route: up to {Dollars(route.ExpenseLimit)} a week in expenses. A limit, not a bill: each trip is charged as it goes.");
		if (desk.Field.Campaign is { } campaign)
			AccountNote(notes, $"Station calls: tolls up to {Dollars(campaign.TollCap)} a week. A limit, charged as the calls are made.");
	}

	private static string CashSection(CashKind kind) => kind switch {
		CashKind.Wages => "Guaranteed payroll",
		CashKind.Extras => "Approved extras",
		CashKind.FinalWages => "Final wages",
		CashKind.Field => "Field expenses, signed for",
		CashKind.Tolls => "Unbilled tolls",
		CashKind.Rent => "Rent",
		CashKind.Upkeep => "Overhead",
		CashKind.Office => "Office changes booked",
		CashKind.Legal => "Rulings, creditors and lawyers",
		CashKind.Deposit => "Deposit (refundable, not an expense)",
		CashKind.PlantCredit => "Plant credit",
		CashKind.Backer => "Backer",
		_ => "Lien"
	};

	private static void SheetSection(VBoxContainer into, string name) {
		into.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
		into.AddChild(FileText(name, PaperTheme.SansBold, 16, Ink));
	}

	/// <summary>Repeats of one payment (six days of a counter clerk, four paydays) read as a single line.</summary>
	private static void SheetLines(VBoxContainer into, IReadOnlyList<CashLine> lines) {
		foreach (var group in lines.GroupBy(l => (l.Name, l.Uncovered))) {
			var dates = group.Where(l => l.Date.HasValue).Select(l => l.Date.Value).ToList();
			string when = dates.Count == 0 ? ""
				: dates.Count == 1 ? $"  ·  {SheetDay(dates[0])}"
				: $" ×{dates.Count}  ·  {SheetDay(dates[0])}–{(dates[^1].month == dates[0].month ? dates[^1].day.ToString() : SheetDay(dates[^1]))}";
			AccountLine(into, group.Key.Name + when + (group.Key.Uncovered ? "  ·  the drawer won't cover it" : ""),
				Dollars(group.Sum(l => l.Amount)), ink: group.Key.Uncovered ? CashRed : null);
		}
	}
}
