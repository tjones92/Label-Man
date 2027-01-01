using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private string selectedTownShopSingleId;

	private static string CounterPlacement(PlayerDesk desk, PlayerDesk.PlayerStop stop, string recordId) {
		if (stop.OnHand.TryGetValue(recordId, out var lot) && lot.Placed > 0)
			return lot.ReturnRequested ? "return requested" : lot.ConsignmentTerms ? "on consignment" : "placed COD";
		if (!stop.PassedRecordIds.Contains(recordId)) return null;
		if (desk.IsMasterOut(recordId) || (desk.StockFor(recordId)?.Remaining ?? 0) == 0 || desk.CarryLeft == 0)
			return "COD passed";
		return desk.HasWorkedStopToday(stop.StopId) ? "COD passed · try consignment tomorrow" : "COD passed · try consignment";
	}

	/// <summary>The shop whose page, portrait and all, is the one on screen.</summary>
	private string shopOnPage;

	/// <summary>The owner's last answer, beside the portrait, where it stays until the next visit.</summary>
	private void DrawOwnerReply(PlayerDesk desk, PlayerDesk.PlayerStop shop, Control column) {
		if (string.IsNullOrWhiteSpace(shop.LastStockLine)) return;
		string said = Phrase.Capitalize(shop.LastStockLine.Trim());
		if (!".!?…".Contains(said[^1])) said += ".";
		string when = shop.LastStockLineDay == desk.SceneDay ? "TODAY"
			: shop.LastStockLineDay < 0 ? null : LocalSceneRoomService.Date(shop.LastStockLineDay).ToShortString().ToUpperInvariant();
		column.AddChild(FaintLine(when == null ? "THE OWNER SAID" : $"THE OWNER SAID · {when}"));
		var line = new Label { Name = "ShopOwnerReply", Text = CompositionCatalogService.Billed($"“{said}”"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
		line.AddThemeFontSizeOverride("font_size", 19);
		line.AddThemeColorOverride("font_color", Ink);
		column.AddChild(line);
	}

	/// <summary>On the shop's own page the owner's words stand beside the portrait, so the slip says only what happened.</summary>
	private string Outcome(PlayerDesk.PlayerStop stop, string message) {
		if (message == null || stop.StopId != shopOnPage || string.IsNullOrEmpty(stop.LastStockLine)) return message;
		string line = stop.LastStockLine;
		foreach (string quoted in new[] { $" — “{line}”", $" “{line}”", $" \"{line}.\"", $" \"{line}\"", $"“{line}”" })
			message = message.Replace(quoted, "");
		// So do the clerk's standing speech and any referral already listed further down.
		if (PlayerDesk.KnowsRecordShop(stop)) message = message.Replace(" " + PlayerDesk.ShopClerk(stop), "");
		foreach (var lead in PlayerDesk.Instance.CounterTradeLeads(stop)) message = message.Replace(" " + lead.Detail, "");
		return message.Trim();
	}

	private void DrawShopAccount(PlayerDesk desk, PlayerDesk.PlayerStop shop) {
		foreach (var (record, report) in PlayerDesk.ReportedCounterStock(shop)) {
			int sold = System.Math.Max(0, report.Placed - report.Remaining);
			string asOf = shop.StockReport?.ObservedDay is int day
				? $" as of {LocalSceneRoomService.Date(day).ToShortString()}" : "";
			Body($"“{desk.TitleForRecord(record)}” · {CounterPlacement(desk, shop, record)} · "
				+ $"{report.Remaining:N0} reported on shelf · {sold:N0} sold from this lot{asOf}");
		}
		int week = ChartManager.Instance.GetCurrentChartWeek();
		foreach (var (record, lot) in shop.OnHand.Where(pair => pair.Value.WindowCardExpiresWeek > 0 && pair.Value.WindowCardExpiresWeek >= week)) {
			int weeksLeft = lot.WindowCardExpiresWeek - week + 1;
			Body($"“{desk.TitleForRecord(record)}” · Window card helps copies sell through · {Plural.Of(weeksLeft, "chart week")} left, including this week");
		}
		foreach (string record in shop.PassedRecordIds.Where(id => !shop.OnHand.ContainsKey(id)))
			Body($"“{desk.TitleForRecord(record)}” · {CounterPlacement(desk, shop, record)}");
	}

	private void DrawRecordShop(PlayerDesk desk, PlayerDesk.PlayerStop shop) {
		Body(PlayerDesk.ShopWindow(shop));
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 12);
		row.AddChild(SpeakerPortrait("ShopOwnerPortrait", Portraits.Dealer(shop), Portraits.Backdrop(shop.StopId)));
		var clerk = new VBoxContainer {
			SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseFilter = MouseFilterEnum.Ignore
		};
		row.AddChild(clerk);
		content.AddChild(row);
		shopOnPage = shop.StopId;
		DrawOwnerReply(desk, shop, clerk);
		if (PlayerDesk.KnowsRecordShop(shop)) {
			if (!string.IsNullOrWhiteSpace(shop.LastStockLine)) clerk.AddChild(FaintLine("ABOUT THE TRADE HERE"));
			Body(PlayerDesk.ShopClerk(shop), clerk);
			Body($"Clerk relationship {shop.Relationship:P0}.", clerk);
		}
		else {
			var visit = Btn($"MEET THE CLERK ({PlayerDesk.TaskTime(PlayerDesk.MeetClerkMinutes)})");
			visit.TooltipText = "Introduce the label and ask which records people come in for.";
			visit.Pressed += () => {
				bool ok = desk.VisitRecordShop(shop.StopId, out string message);
				Say(Outcome(shop, message), ok);
				RefreshKeepingScroll();
			};
			clerk.AddChild(visit);
		}

		foreach (var master in desk.Masters.Where(m => !m.Released && m.Record != null && desk.AcetatesFor(m.Record.recordId) > 0)) {
			string recordId = master.Record.recordId;
			if (desk.ShopRecordRead(shop, recordId) is { } read) Body($"“{master.SongTitle}” — {read}");
			content.AddChild(AcetateCounterButton(desk, shop, recordId, $"PLAY ‘{master.SongTitle}’"));
		}

		DrawCounterBusiness(desk, shop);
		DrawCounterTradeLeads(desk, shop);
		var (onHand, singlePick) = TownSellablePicker(desk);
		if (onHand.Count == 0 && !desk.HasRunner) {
			Body("No sellable copies on hand.");
			return;
		}
		if (singlePick != null && desk.ShopRecordRead(shop, onHand[singlePick.Selected].RecordId) is { } stockRead) Body(stockRead);
		content.AddChild(StopSlip(desk, shop, shop.Kind, onHand, singlePick, desk.HasWorkedStopToday(shop.StopId)));
	}

	private void DrawCounterBusiness(PlayerDesk desk, PlayerDesk.PlayerStop stop) {
		foreach (var order in desk.OrdersAt(stop.StopId))
			Body($"“{desk.CounterRecordTitles(order.RecordId)}” · {order.RequestedQty:N0} requested · {(order.ConsignmentTerms ? "consignment" : "COD")} · {CallReasonText(order.Reason)}");
		var (minutes, fare) = desk.ErrandTransitTo(stop.StopId);
		string visit = $"Allow {ClockDuration(PlayerDesk.CounterErrandMinutes + minutes)}{(fare > 0f ? $" and ${fare:N2} fare" : "")}.";
		if (stop.OpenBalance > 0f) {
			Body($"Account balance due to you · ${stop.OpenBalance:N2}");
			var collect = Btn("COLLECT ACCOUNT BALANCE");
			collect.TooltipText = visit;
			collect.Pressed += () => Act(() => {
				bool ok = desk.CollectCounterBalance(stop.StopId, out string message);
				Say(message, ok);
				return true;
			});
			content.AddChild(collect);
		}
		foreach (var (id, lot) in stop.OnHand) {
			string title = desk.TitleForRecord(id);
			Body($"“{title}” · {lot.Remaining:N0} on shelf{(lot.ReturnRequested ? " · return requested" : lot.Placed > 0 ? $" · {Mathf.Max(0, lot.Placed - lot.Remaining):N0} sold from this lot" : "")}");
			if (!lot.ReturnRequested || lot.Remaining <= 0) continue;
			var pickup = Btn("PICK UP RETURN");
			pickup.TooltipText = $"Pick up “{title}”. {visit}";
			pickup.Pressed += () => Act(() => {
				bool ok = desk.PickUpCounterReturn(stop.StopId, id, out string message);
				Say(message, ok);
				return true;
			});
			content.AddChild(pickup);
		}
		foreach (string stationId in stop.ReportsToStationIds.Where(_ => desk.KnowsWhoReports(stop.StopId))) {
			var station = desk.StopsInCity(desk.CurrentCityId).FirstOrDefault(s => s.StationId == stationId);
			if (station == null) continue;
			var survey = Btn($"SURVEY AT {station.DisplayName.ToUpperInvariant()}");
			survey.Pressed += () => OpenSellingStop(station.StopId, selectedTownShopSingleId);
			content.AddChild(survey);
		}
	}

	private (List<(string RecordId, string Title, int OnHand)> Stock, OptionButton Pick) TownSellablePicker(PlayerDesk desk) {
		var onHand = desk.PressedSinglesOnHand().Where(s => !desk.IsMasterOut(s.RecordId)).ToList();
		OptionButton singlePick = null;
		if (onHand.Count > 0) {
			singlePick = Option();
			foreach (var single in onHand) singlePick.AddItem($"“{single.Title}” — {single.OnHand:N0} on hand");
			int selected = onHand.FindIndex(single => single.RecordId == selectedTownShopSingleId);
			singlePick.Select(Mathf.Max(0, selected));
			singlePick.ItemSelected += index => {
				selectedTownShopSingleId = onHand[(int)index].RecordId;
				RefreshKeepingScroll();
			};
			content.AddChild(singlePick);
		}
		return (onHand, singlePick);
	}

	private Button AcetateCounterButton(PlayerDesk desk, PlayerDesk.PlayerStop stop, string recordId, string caption) {
		bool passed = stop.PassedRecordIds.Contains(recordId), holding = desk.HasOpenCall(stop.StopId, recordId);
		bool worked = desk.HasWorkedStopToday(stop.StopId), masterOut = desk.IsMasterOut(recordId);
		var play = Btn($"{caption}{(holding ? " — holding" : passed ? " — passed" : worked ? " — tomorrow" : $" ({PlayerDesk.StopVisitEstimate(stop.Kind)})")}");
		play.Disabled = holding || passed || worked || masterOut;
		play.TooltipText = holding ? "Already holding copies for the pressing."
			: passed ? "They heard it and passed. New demand can bring them back."
			: worked ? "You've worked this counter today. Come back tomorrow."
			: masterOut ? "The master is out. You can pitch it when it comes back."
			: "Play the acetate and ask them to hold copies.";
		play.Pressed += () => {
			bool ok = desk.PitchAcetateAtStop(stop.StopId, recordId, out string message);
			Say(Outcome(stop, message), ok);
			RefreshKeepingScroll();
		};
		return play;
	}
}
