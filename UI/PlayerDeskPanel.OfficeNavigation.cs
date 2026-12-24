using Godot;
using System.Linq;

public partial class PlayerDeskPanel {
	private string selectedShopToCall;
	private HBoxContainer fileLinks;
	private enum BookPage { Finances, Sheet, Cash, Statements, Accounts, Publishing }
	private BookPage booksPage;

	private void ShowBooks(BookPage page) {
		if (currentTab != 4) GoToTab(4, PageFinances);
		booksPage = page;
		Refresh();
		RestoreScroll(0);
	}

	private void BooksLinks() {
		fileLinks.Show();
		foreach (var page in System.Enum.GetValues<BookPage>()) {
			string title = page switch { BookPage.Cash => "RAISE CASH", BookPage.Sheet => "CASH SHEET", _ => page.ToString().ToUpperInvariant() };
			fileLinks.AddChild(FileChoice(title, currentTab == 4 && booksPage == page, () => ShowBooks(page)));
		}
		fileLinks.AddChild(FileChoice("LEDGER", currentTab == LedgerTab, () => GoToTab(LedgerTab, PageLedger)));
	}

	/// <summary>Whatever a page files as its section links (Books, Staff, Distribution) is cut as divider tabs standing on one
	/// ruled line. Done as each arrives, so a page only has to hand over its choices.</summary>
	private void BuildSectionTabs() {
		fileLinks.AddThemeConstantOverride("separation", 4);
		fileLinks.ChildEnteredTree += CutDividerTab;
		RuleUnderTabs(fileLinks);
	}

	/// <summary>The ruled line a row of divider tabs stands on; it breaks under the open one.</summary>
	private static void RuleUnderTabs(Container tabs) {
		tabs.SortChildren += tabs.QueueRedraw;
		tabs.Draw += () => {
			float y = tabs.Size.Y - 1f, from = 0f;
			void Rule(float to) { if (to > from) tabs.DrawLine(new Vector2(from, y), new Vector2(to, y), PaperTheme.Edge, 2f); }
			foreach (Node node in tabs.FindChildren("*", "Button", true, false))
				if (node is Button tab && !tab.IsQueuedForDeletion() && tab.ThemeTypeVariation == PaperTheme.IndexTabOpen) {
					float left = tab.GlobalPosition.X - tabs.GlobalPosition.X;
					Rule(left);
					from = left + tab.Size.X;
				}
			Rule(tabs.Size.X);
		};
	}

	private void CutDividerTab(Node node) {
		if (node is Button tab) {
			if (tab.ThemeTypeVariation == PaperTheme.Selected) tab.ThemeTypeVariation = PaperTheme.IndexTabOpen;
			else if (tab.ThemeTypeVariation == PaperTheme.Pencil) tab.ThemeTypeVariation = PaperTheme.IndexTab;
		} else if (node is HBoxContainer row) {
			row.AddThemeConstantOverride("separation", 4);
			row.SortChildren += fileLinks.QueueRedraw;
			foreach (Node child in row.GetChildren()) CutDividerTab(child);
		}
	}

	private void DrawRouteStock(PlayerDesk desk) {
		var stock = desk.PressedSinglesOnHand().ToList();
		if (stock.Count == 0) Body("No sellable singles on hand.");
		else if (stock.Count <= 3 || ExpandFile("route-stock", $"STOCK   ·   {stock.Count} singles", $"{stock.Sum(s => s.OnHand):N0} copies")) content.AddChild(new LedgerTable().Set("Stock for the shops", new[] { "Single", "Copies on hand" },
			stock.Select(single => LedgerTable.Entry(single.Title, single.OnHand.ToString("N0")))));
	}

	private void DrawTownShopSummary(PlayerDesk desk) {
		var shops = desk.StopsInCity(desk.CurrentCityId).Where(stop => stop.Kind == PlayerDesk.StopKind.Shop)
			.OrderBy(stop => stop.DisplayName).ToArray();
		if (shops.Length == 0) return;
		if (!ExpandFile("local-shop-summary", $"SHOP ACCOUNTS   ·   {desk.CurrentCity?.name}", Plural.Of(shops.Length, "shop"))) return;
		var filters = new HFlowContainer();
		foreach (string filter in new[] { "ALL", "OWED", "EMPTY SHELVES", "RETURNS", "UNVISITED" })
			filters.AddChild(FileChoice(filter, shopFilter == filter, () => { shopFilter = filter; RefreshKeepingScroll(); }));
		content.AddChild(filters);
		bool Matches(PlayerDesk.PlayerStop shop) => shopFilter switch {
			"OWED" => PlayerDesk.ReportedCounterBalance(shop) > 0,
			"EMPTY SHELVES" => PlayerDesk.ReportedCounterStock(shop).Any(p => p.Value.Remaining == 0),
			"RETURNS" => PlayerDesk.ReportedCounterStock(shop).Any(p => p.Value.ReturnRequested),
			"UNVISITED" => !PlayerDesk.KnowsRecordShop(shop),
			_ => true
		};
		var visible = shops.Where(Matches).ToList();
		if (visible.Count == 0) { Body("No shops match this filter."); return; }
		Body("Last report   /   Select a shop for stock and telephone enquiries.");
		foreach (var shop in visible) {
			var report = shop.StockReport;
			string info = report == null ? "No stock report" : $"{report.Records.Values.Sum(lot => lot.Remaining)} on shelf   ·   ${report.Balance:N2} due";
			if (report?.Records.Values.Any(lot => lot.ReturnRequested) == true) info += "   ·   Return requested";
			var label = FileText($"{shop.DisplayName}   ·   {info}", PaperTheme.Typed, 16, Ink);
			label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			var row = ClickRow(label, selectedShopToCall == shop.StopId, () => {
				selectedShopToCall = selectedShopToCall == shop.StopId ? null : shop.StopId;
				RefreshKeepingScroll();
			}, info);
			content.AddChild(row);
			if (selectedShopToCall != shop.StopId) continue;
			DrawAccountLots(desk, shop);
			content.AddChild(ShopStockCallButton(desk, () => shop.StopId));
		}
	}

	private string shopFilter = "ALL";

	private void DrawAccountLots(PlayerDesk desk, PlayerDesk.PlayerStop stop) {
		foreach (var pair in PlayerDesk.ReportedCounterStock(stop)) {
			string status = pair.Value.ReturnRequested ? "   ·   Return requested" : "";
			Body($"    {desk.TitleForRecord(pair.Key)}   ·   {pair.Value.Remaining:N0} reported{status}");
		}
	}

	private void DrawTownBalances(PlayerDesk desk) {
		var towns = desk.KnownAccounts().Where(stop => PlayerDesk.ReportedCounterBalance(stop) > 0 ||
			PlayerDesk.ReportedCounterStock(stop).Any(p => p.Value.Remaining > 0 || p.Value.ReturnRequested))
			.GroupBy(stop => stop.CityId).OrderByDescending(group => group.Sum(PlayerDesk.ReportedCounterBalance)).ToList();
		if (towns.Count == 0) return;
		Heading("OUT IN THE TOWNS", "Last reported figures. Visit an account or telephone a shop to refresh its report.");
		foreach (var town in towns) {
			string name = DistanceModel.GetCityById(town.Key)?.name ?? town.Key;
			int copies = town.Sum(stop => PlayerDesk.ReportedCounterStock(stop).Sum(p => p.Value.Remaining));
			float due = town.Sum(PlayerDesk.ReportedCounterBalance);
			if (!ExpandFile("town:" + town.Key, $"{name}   ·   {Plural.Of(town.Count(), "account")}   ·   {Plural.Of(copies, "copy")}", $"${due:N2} due")) continue;
			foreach (var stop in town.OrderByDescending(PlayerDesk.ReportedCounterBalance)) {
				var stock = PlayerDesk.ReportedCounterStock(stop).ToList();
				string flag = stock.Any(p => p.Value.ReturnRequested) ? "   ·   RETURN" : "";
				if (ExpandFile("account:" + stop.StopId, $"{stop.DisplayName}   ·   {stock.Sum(p => p.Value.Remaining)} on shelf{flag}", $"${PlayerDesk.ReportedCounterBalance(stop):N2}")) {
					if (stock.Count == 0) Body("No individual stock counts reported.");
					else DrawAccountLots(desk, stop);
				}
			}
		}
	}

	private Button ShopStockCallButton(PlayerDesk desk, System.Func<string> shopId) {
		float toll = desk.ShopStockCallToll(shopId());
		var call = Btn($"CALL FOR STOCK ({PlayerDesk.ShopStockCallMinutes}m{(toll > 0f ? $" · ${toll:F2}" : "")})");
		string blocked = desk.ShopStockCallBlocked();
		call.Disabled = blocked != null;
		call.TooltipText = blocked ?? "Ask what's left of your records.";
		call.Pressed += () => {
			selectedShopToCall = shopId();
			bool ok = desk.CallShopForStock(selectedShopToCall, out string message);
			Say(message, ok);
			RefreshKeepingScroll();
		};
		return call;
	}
}
