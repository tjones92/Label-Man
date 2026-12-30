using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private static readonly Color AccountsInk = new("25523e"), PressInk = new("805415");

	private static Label FileText(string text, Font font, int size, Color ink) {
		var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", ink);
		return label;
	}

	private void FileHeading(string title, string imprint, Color ink, Control links = null) {
		var head = new VBoxContainer();
		head.AddThemeConstantOverride("separation", 3);
		content.AddChild(head);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 20);
		head.AddChild(row);
		var name = FileText(title, ink == AccountsInk ? PaperTheme.Elite : PaperTheme.SansBold, 31, ink);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(name);
		row.AddChild(FileText(imprint.ToUpperInvariant(), PaperTheme.Print, 14, ink));
		if (links != null) row.AddChild(links);
		foreach (int width in new[] { 2, 1 })
			head.AddChild(new ColorRect { Color = ink, CustomMinimumSize = new Vector2(0, width), MouseFilter = MouseFilterEnum.Ignore });
	}

	// Keep the index cheap even when the player owns hundreds of sides.
	private sealed record CatalogLine(Record Disc, string Status, string Pressing, Action DrawSlip, long? Sold = null);
	private string catalogRecord;

	private void OpenDisc(string id) {
		catalogRecord = id;
		Refresh();
		RestoreScroll(0);
	}

	private void DiscSleeve(PlayerDesk desk, CatalogLine line, bool preview = false) {
		var disc = line.Disc;
		var brand = LabelBrand.For(desk.Label);
		string matrix = MatrixNumber(disc.recordId);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 26);
		content.AddChild(row);
		var sleeve = new Control { CustomMinimumSize = new Vector2(208, 208), MouseFilter = MouseFilterEnum.Ignore };
		row.AddChild(sleeve);
		sleeve.Draw += () => {
			var c = new Vector2(104, 104);
			sleeve.DrawRect(new Rect2(4, 5, 202, 202), new Color("462c1b38"));
			sleeve.DrawRect(new Rect2(1, 1, 202, 202), new Color("e5cf9e"));
			sleeve.DrawRect(new Rect2(6, 6, 192, 192), brand.Pair.Ground, false, 2);
			sleeve.DrawCircle(c, 92, new Color("191719"), true, -1, true);
			for (int i = 0; i < 11; i++)
				sleeve.DrawArc(c, 65 + 2.4f * i, 0, Mathf.Tau, 112, new Color("ffffff20"), 1, true);
			LabelCrest.DrawDisc45(sleeve, new Rect2(41, 41, 126, 126), brand, desk.Label.labelName, matrix);
		};
		var copy = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		copy.AddThemeConstantOverride("separation", 6);
		row.AddChild(copy);
		string pressing = line.Pressing == "—" ? "" : $"    ·    {line.Pressing}";
		copy.AddChild(FileText($"{matrix}    /    {line.Status.ToUpperInvariant()}{pressing}", PaperTheme.Print, 15, PressInk));
		var title = FileText(disc.title, PaperTheme.SansBold, 30, Ink);
		title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		copy.AddChild(title);
		AccountNote(copy, disc.artistName);
		if (desk.StockFor(disc.recordId) is { } stock) {
			var (shelves, sold, owed) = desk.RecordSellThrough(disc.recordId);
			AccountNote(copy, $"{stock.Remaining:N0} sellable   ·   {stock.PromoRemaining:N0} promo   ·   {shelves:N0} reported on shelves   ·   {sold:N0} sold");
			if (owed > 0) AccountNote(copy, $"Estimated share of reported balances   ·   ${owed:N2}", AccountsInk);
			int reserved = desk.ReservedOfficeCopies(disc.recordId);
			if (reserved > 0) AccountNote(copy, $"{reserved:N0} reserved for orders");
			if (stock.TotalPressed > 0 && stock.Remaining <= LowStockWarningThreshold && desk.PressingOrderFor(disc.recordId) == null)
				AccountNote(copy, "Low stock   ·   Allow 2–4 weeks for another run.", Rust);
		}
		if (!preview && !desk.HasBeenPressed(disc.recordId)) return;
		var open = Btn(preview ? "OPEN RECORD  ›" : "VIEW ROUTES  ›");
		open.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		open.Pressed += () => {
			if (preview) OpenDisc(disc.recordId);
			else { distributionPage = DistributionPage.Routes; OpenAtTab("DISTRIBUTION"); }
		};
		copy.AddChild(open);
	}

	private const int CatalogPageSize = 6;
	private int catalogLeaf;

	private static string MatrixNumber(string id) {
		if (id == null) return "—";
		return id.StartsWith("player_", StringComparison.Ordinal) && int.TryParse(id[7..], out int n)
			? $"M-{n:0000}" : "M-" + WorkOrder.Serial(id, 5);
	}

	private static HBoxContainer LogCells(bool heading, params string[] values) {
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 44) };
		row.AddThemeConstantOverride("separation", 0);
		int[] weights = { 12, 24, 20, 16, 17, 11 };
		for (int i = 0; i < values.Length; i++) {
			var cell = FileText(values[i], heading ? PaperTheme.Print : i == 0 && values.Length > 1 ? PaperTheme.TypedBold : PaperTheme.Typed,
				heading ? 15 : 17, heading || (i == 0 && values.Length > 1) ? PressInk : Ink);
			cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			cell.SizeFlagsVertical = SizeFlags.Fill;
			cell.SizeFlagsStretchRatio = weights[i];
			cell.ClipText = true;
			cell.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
			cell.AddThemeStyleboxOverride("normal", new StyleBoxFlat {
				BgColor = heading ? new Color("98693524") : Colors.Transparent,
				BorderColor = new Color("82633e88"), BorderWidthLeft = i == 0 ? 1 : 0,
				BorderWidthRight = 1, BorderWidthTop = heading ? 1 : 0, BorderWidthBottom = 1,
				ContentMarginLeft = 12, ContentMarginRight = 7
			});
			row.AddChild(cell);
		}
		return row;
	}

	private void FillCatalogLog(VBoxContainer log, List<CatalogLine> lines, int onSale) {
		const int perLeaf = CatalogPageSize;
		catalogLeaf = Math.Clamp(catalogLeaf, 0, Math.Max(0, lines.Count - 1) / perLeaf);
		log.AddThemeConstantOverride("separation", 0);
		log.AddChild(LogCells(true, "MATRIX", "TITLE", "ACT", "STATUS", "PRESSING", "SOLD"));
		if (lines.Count == 0) {
			log.AddChild(LogCells(false, "No masters cut."));
			for (int i = 0; i < 3; i++) log.AddChild(LogCells(false, "", "", "", "", "", ""));
		}
		foreach (var line in lines.Skip(catalogLeaf * perLeaf).Take(perLeaf)) {
			var disc = line.Disc;
			string matrix = MatrixNumber(disc.recordId);
			var button = new Button {
				Flat = true, CustomMinimumSize = new Vector2(0, 44), MouseDefaultCursorShape = CursorShape.PointingHand,
				TooltipText = $"{matrix}   {disc.title}  ·  {disc.artistName}\n{line.Status}  ·  {line.Pressing}"
			};
			button.SetMeta("matrix", matrix);
			button.SetMeta("record_id", disc.recordId);
			var cells = LogCells(false, matrix, disc.title, disc.artistName, line.Status, line.Pressing, line.Sold?.ToString("N0") ?? "—");
			button.AddChild(cells);
			cells.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
			button.Pressed += () => OpenDisc(disc.recordId);
			log.AddChild(button);
		}

		var foot = new HBoxContainer();
		foot.AddThemeConstantOverride("separation", 18);
		log.AddChild(new Control { CustomMinimumSize = new Vector2(0, 18) });
		log.AddChild(foot);
		var roster = Primary("CHOOSE AN ACT  →");
		roster.Pressed += () => GoToTab(1, PageRoster);
		foot.AddChild(roster);
		var count = FileText(onSale == 0 ? "No singles on sale." : $"{Plural.Of(onSale, "single")} on sale.", PaperTheme.Typed, 18, Ink);
		count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		foot.AddChild(count);
		if (lines.Count <= perLeaf) return;
		var prev = Btn("‹ PREV");
		var next = Btn("NEXT ›");
		prev.Disabled = catalogLeaf == 0;
		next.Disabled = (catalogLeaf + 1) * perLeaf >= lines.Count;
		prev.Pressed += () => { catalogLeaf--; Refresh(); RestoreScroll(0); };
		next.Pressed += () => { catalogLeaf++; Refresh(); RestoreScroll(0); };
		foot.AddChild(prev);
		foot.AddChild(FileText($"{catalogLeaf + 1} / {(lines.Count + perLeaf - 1) / perLeaf}", PaperTheme.TypedBold, 16, Ink));
		foot.AddChild(next);
	}

	private static void AccountLine(VBoxContainer into, string name, string value, bool total = false, Color? ink = null) {
		var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 38) };
		var caption = FileText(name, total ? PaperTheme.TypedBold : PaperTheme.Typed, 19, Ink);
		caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		caption.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		row.AddChild(caption);
		row.AddChild(FileText(value, PaperTheme.TypedBold, 19, ink ?? (value.StartsWith('(') || value.StartsWith('−') ? CashRed : Ink)));
		if (total) into.AddChild(new ColorRect { Color = Ink, CustomMinimumSize = new Vector2(0, 1) });
		into.AddChild(row);
		into.AddChild(new ColorRect { Color = total ? Ink : new Color("65808259"), CustomMinimumSize = new Vector2(0, 2) });
		if (total) {
			into.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
			into.AddChild(new ColorRect { Color = Ink, CustomMinimumSize = new Vector2(0, 2) });
		}
	}

	private static void AccountNote(VBoxContainer into, string text, Color? ink = null) {
		var note = FileText(text, PaperTheme.Sans, 16, ink ?? Ink);
		note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		note.AddThemeConstantOverride("line_spacing", 3);
		into.AddChild(note);
	}

	private void DrawStatement(PlayerDesk desk) {
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		FileHeading("STATEMENT OF ACCOUNTS", $"{today.MonthName} {today.year}", AccountsInk);
		var label = desk.Label;
		var check = desk.NextSolvencyCheck(label.cashReserves);
		var columns = new HBoxContainer();
		columns.AddThemeConstantOverride("separation", 36);
		content.AddChild(columns);
		var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
		left.AddThemeConstantOverride("separation", 10);
		columns.AddChild(left);
		left.AddChild(FileText("GENERAL LEDGER", PaperTheme.Print, 15, Ink));
		var ledger = new VBoxContainer();
		ledger.AddThemeConstantOverride("separation", 0);
		left.AddChild(ledger);
		string cashOnHand = label.cashReserves < 0 ? $"−${-label.cashReserves:N2}" : $"${label.cashReserves:N2}";
		AccountLine(ledger, "Cash on hand", cashOnHand, ink: label.cashReserves < 0 ? CashRed : AccountsInk);
		AccountLine(ledger, "Due from wholesalers", LedgerTable.Money(label.outstandingWholesaleReceivables));
		float reserved = label.outstandingWholesaleReturnsReserve;
		if (reserved > .5f) AccountLine(ledger, "Held against returns", LedgerTable.Deduct(reserved));
		if (label.lifetimeWholesaleWriteOffs > 0) AccountLine(ledger, "Written off", LedgerTable.Deduct(label.lifetimeWholesaleWriteOffs));
		AccountLine(ledger, "Monthly overhead", LedgerTable.Deduct(label.GetMonthlyOverhead()));
		if (desk.NextOfficeCheck > 0) AccountLine(ledger, $"Payroll · {desk.SecretaryPayday}", LedgerTable.Deduct(desk.NextOfficeCheck));
		if (desk.UnbilledOfficeTolls > 0) AccountLine(ledger, "Unbilled tolls", LedgerTable.Deduct(desk.UnbilledOfficeTolls));
		var royalties = desk.RoyaltyBills();
		foreach (var bill in royalties)
			AccountLine(ledger, bill.Closed ? $"Royalties {bill.Name} · due {LocalSceneRoomService.Date(bill.DueDay).ToShortString()}" : $"Royalties {bill.Name} · so far", LedgerTable.Deduct(bill.Amount));
		if (desk.ContractPromoDue is { } promo) AccountLine(ledger, $"Promotion man · {Plural.Of(promo.WeeksLeft, "week")} left", LedgerTable.Deduct(promo.Week));
		if (desk.CounterWeekWages > 0) AccountLine(ledger, "Counter clerk · a week", LedgerTable.Deduct(desk.CounterWeekWages));
		float reserve = 2 * label.GetMonthlyOverhead();
		AccountLine(ledger, "Signing reserve", LedgerTable.Money(reserve));
		AccountLine(ledger, "Last month's profit", LedgerTable.Money(label.lastMonthlyProfit), total: true);
		AccountNote(left, $"Leave more than {Money(reserve)} in cash after a signing advance.");
		if (reserved > .5f) AccountNote(left, "Returns settle when the claim period ends.");
		if (royalties.Count > 0) AccountNote(left, "Royalties are in your cash until you sign for them under STAFF → FILES. The bank forecast doesn't take them out.");

		var inset = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin };
		inset.AddThemeStyleboxOverride("panel", new StyleBoxFlat {
			BgColor = new Color("fff6d954"), BorderColor = new Color("83784c"),
			BorderWidthTop = 1, BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
			ContentMarginLeft = 20, ContentMarginRight = 20, ContentMarginTop = 16, ContentMarginBottom = 18
		});
		columns.AddChild(inset);
		var bank = new VBoxContainer();
		bank.AddThemeConstantOverride("separation", 10);
		inset.AddChild(bank);
		bank.AddChild(FileText($"{check.Date.ShortMonthName.ToUpperInvariant()} {check.Date.day}   /   AFTER THE BANK'S CHECK", PaperTheme.Print, 14, Ink));
		string forecast = check.CashAfter.ToString(check.CashAfter == MathF.Round(check.CashAfter) ? "$#,##0;−$#,##0;$0" : "$#,##0.00;−$#,##0.00;$0");
		bank.AddChild(FileText(forecast, PaperTheme.TypedBold, 38, check.CashAfter < 0 ? CashRed : AccountsInk));
		var limits = new VBoxContainer();
		limits.AddThemeConstantOverride("separation", 0);
		bank.AddChild(limits);
		AccountLine(limits, "Overdraft limit", Money(desk.CreditFloor));
		AccountLine(limits, "Checks in the red", $"{desk.MonthsInTheRed} of 3");
		if (check.WouldClose) AccountNote(bank, "At this balance the bank will close the label.", CashRed);
		else if (check.CashAfter < 0) AccountNote(bank, $"Next check in the red · {desk.MonthsInTheRed + 1} of 3", CashRed);
		else if (desk.MonthsInTheRed > 0) AccountNote(bank, "This balance clears the count.", AccountsInk);
		var rules = Btn("BANK RULES");
		rules.Pressed += () => {
			var slip = PaperModal.Open(this, "BANK RULES");
			slip.AddText(PlayerDesk.SolvencyRuleText);
			slip.AddText($"Signing reserve · two months of overhead ({Money(reserve)}).");
			slip.AddText($"{check.Date.ToHeadlineString()}   /   Committed before the check   ${check.Overhead:N2}");
			float royalties = desk.PerformanceDueBy(LocalSceneRoomService.Day(check.Date));
			if (royalties > 0) slip.AddText($"Performance royalties due   +${royalties:N2}");
			if (check.BackerPayment > 0) slip.AddText($"Backer’s payment   −${check.BackerPayment:N2}");
			if (check.LienPayment > 0) slip.AddText($"The lien   −${check.LienPayment:N2}");
			slip.AddText($"Forecast balance   {forecast}");
			slip.AddButton("BACK TO BOOKS", null);
		};
		bank.AddChild(rules);
		var sheetLink = Btn("CASH SHEET  ›");
		sheetLink.Pressed += () => ShowBooks(BookPage.Sheet);
		bank.AddChild(sheetLink);
		if (desk.Books.FirstOrDefault() is { } week) {
			var last = Btn($"LAST WEEK   ·   {week.Units:N0} sold   ·   ${week.Earned:N2} earned   ·   ${week.Banked:N2} banked   ›");
			last.Pressed += () => ShowBooks(BookPage.Statements);
			content.AddChild(last);
		}
		if (desk.PreviewReleaseCompletion() is { Remaining.Count: > 0 } plan) {
			var first = Btn($"FIRST SINGLE   ·   {Money(plan.RemainingCost)} still to pay   ›");
			first.Pressed += () => ShowBooks(BookPage.Cash);
			content.AddChild(first);
		}
		if (desk.MasterOffers.Count > 0 || desk.PlacementOffers.Count > 0) {
			var offers = Btn("REVIEW OPEN OFFERS  ›");
			offers.Pressed += () => ShowBooks(BookPage.Publishing);
			content.AddChild(offers);
		}
	}
}
