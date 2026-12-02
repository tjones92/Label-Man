using Godot;
using System.Linq;

public partial class PlayerDeskPanel {
	private string selectedShopToCall;
	private void DrawBooksLinks() {
		var links = new HBoxContainer();
		links.AddChild(ChoiceButton("FINANCES", currentTab == 4, () => GoToTab(4, PageFinances)));
		links.AddChild(ChoiceButton("LEDGER", currentTab == LedgerTab, () => GoToTab(LedgerTab, PageLedger)));
		content.AddChild(links);
	}

	private void DrawRouteStock(PlayerDesk desk) {
		var stock = desk.PressedSinglesOnHand().ToList();
		if (stock.Count == 0) Body("No sellable singles on hand.");
		else content.AddChild(new LedgerTable().Set("Stock for the shops", new[] { "Single", "Copies on hand" },
			stock.Select(single => LedgerTable.Entry(single.Title, single.OnHand.ToString("N0")))));
	}

	private void DrawTownShopSummary(PlayerDesk desk) {
		var shops = desk.StopsInCity(desk.CurrentCityId).Where(stop => stop.Kind == PlayerDesk.StopKind.Shop)
			.OrderBy(stop => stop.DisplayName).ToArray();
		if (shops.Length == 0) return;
		SectionHeading("local-shop-summary", $"SHOP ACCOUNTS · {desk.CurrentCity?.name}", false);
		content.AddChild(new LedgerTable().Set("Last reported counts", new[] { "Shop", "On shelf", "Balance", "Clerk" },
			shops.Select(shop => LedgerTable.Entry(shop.DisplayName,
				shop.StockReport?.Records.Values.Sum(lot => lot.Remaining).ToString("N0") ?? "—",
				shop.StockReport != null ? LedgerTable.Money(shop.StockReport.Balance) : "—",
				PlayerDesk.KnowsRecordShop(shop) ? "Met" : "—"))));
		var row = new HBoxContainer();
		var pick = Option();
		foreach (var shop in shops) pick.AddItem(shop.DisplayName);
		pick.Select(System.Math.Max(0, System.Array.FindIndex(shops, shop => shop.StopId == selectedShopToCall)));
		var call = ShopStockCallButton(desk, () => shops[pick.Selected].StopId);
		pick.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(pick);
		row.AddChild(call);
		content.AddChild(row);
		content = contentRoot;
	}

	private Button ShopStockCallButton(PlayerDesk desk, System.Func<string> shopId) {
		var call = Btn($"CALL FOR STOCK ({PlayerDesk.ShopStockCallMinutes}m)");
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
