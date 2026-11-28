using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private string selectedTownPromoSingleId;

	private void DrawSellingWeek(PlayerDesk desk) {
		string recordId = desk.FirstDeliveredSingleId();
		if (recordId == null) return;
		var stock = desk.StockFor(recordId);
		string title = desk.TitleForRecord(recordId);
		var (shelves, sold, _) = desk.RecordSellThrough(recordId);
		Heading("SELLING THE FIRST 45");
		Body($"“{title}” · {stock.Remaining:N0} sellable · {stock.PromoRemaining:N0} promo · {shelves:N0} on shelves · {sold:N0} sold");
		if (desk.CarryLimited) Body($"You can still hand out {desk.CarryLeft:N0} copies on this trip.");

		var leads = desk.SellingLeads(recordId);
		foreach (var lead in leads) {
			SellingStopButton(lead.Stop, recordId);
			string duration = $"{ClockDuration(lead.MinMinutes)}–{ClockDuration(lead.MaxMinutes)}";
			Body($"{lead.Detail}. Allow {duration}{(lead.Fare > 0f ? $" and ${lead.Fare:N2} fare" : "")}.");
		}

		var accounts = desk.StopsInCity(desk.CurrentCityId).Where(stop =>
			stop.Kind is PlayerDesk.StopKind.Shop or PlayerDesk.StopKind.Op &&
			(stop.OnHand.ContainsKey(recordId) || stop.OpenBalance > 0f));
		foreach (var stop in accounts) {
			stop.OnHand.TryGetValue(recordId, out var lot);
			if (!leads.Any(lead => lead.Stop == stop)) SellingStopButton(stop, recordId);
			string shelf = lot == null ? "" : $"{lot.Remaining:N0} on shelf{(lot.ReturnRequested ? " · return requested" : "")} · ";
			Body($"{stop.DisplayName} · {shelf}${stop.OpenBalance:N2} due across the account");
		}

		var night = desk.RoomTableNights(desk.CurrentCityId).FirstOrDefault(night => night.Bill.Day == desk.SceneDay);
		if (night != null && stock.Remaining > 0) {
			var table = Btn(night.Room.Name.ToUpperInvariant());
			table.Pressed += () => OpenCityMap(night.Room.Id);
			content.AddChild(table);
			Body($"Record table · {Hour12(night.Bill.StartHour - 1)}–{Hour12(night.Bill.EndHour)} · room takes {(night.OwnAct ? 0f : night.Rights.Cut):P0}");
		}

		if (desk.AtHome && streetPage == StreetPage.Map) {
			var catalog = Btn("BACK TO THE RECORD STACK");
			catalog.Pressed += () => OpenAtTab("CATALOG");
			content.AddChild(catalog);
		}
	}

	private void SellingStopButton(PlayerDesk.PlayerStop stop, string recordId) {
		var button = Btn(stop.DisplayName.ToUpperInvariant());
		button.Pressed += () => OpenSellingStop(stop.StopId, recordId);
		content.AddChild(button);
	}

	private void OpenSellingStop(string stopId, string recordId) {
		selectedTownShopSingleId = selectedTownPromoSingleId = recordId;
		OpenCityMap(stopId);
	}

	private static string ClockDuration(int minutes) => minutes < 60 ? $"{minutes}m"
		: minutes % 60 == 0 ? $"{minutes / 60}h" : $"{minutes / 60}h {minutes % 60}m";

	private void DrawRoutePreview(PlayerDesk desk, TimeManager time) {
		string recordId = desk.FirstDeliveredSingleId();
		if (recordId == null) return;
		var leads = desk.SellingLeads(recordId).Where(lead => lead.CanVisit).ToArray();
		if (leads.Length == 0) return;
		var next = desk.AppointmentBook().FirstOrDefault(entry => entry.Day == desk.SceneDay
			&& entry.Minute.HasValue && entry.Minute.Value >= desk.NowMinute);
		int left = time.MinutesRemainingWithOvertime;
		if (next != null) left = Math.Min(left, next.Minute.Value - desk.NowMinute);
		Heading("BEFORE THE NEXT COMMITMENT");
		Body(next != null ? $"{next.What} at {PlayerDesk.WhenText(next.Day, next.Minute.Value)} · {ClockDuration(left)} free"
			: $"{ClockDuration(left)} before the {time.HardStopTime} hard stop");
		int minutes = 0;
		float fare = 0f;
		foreach (var lead in leads) {
			if (lead.MaxMinutes > left || lead.Fare > desk.Label.cashReserves) {
				Body($"{lead.Stop.DisplayName} · {(lead.MinMinutes > left ? "too late to start" : lead.Fare > desk.Label.cashReserves ? "fare short" : "may run over")}");
				continue;
			}
			if (minutes + lead.MaxMinutes > Math.Min(left, 240) || fare + lead.Fare > desk.Label.cashReserves) continue;
			minutes += lead.MaxMinutes;
			fare += lead.Fare;
			SellingStopButton(lead.Stop, recordId);
		}
		if (minutes > 0) Body($"Allow up to {ClockDuration(minutes)} for these stops{(fare > 0f ? $" and ${fare:N2} in fares" : "")}.");
	}

	private void DrawRepressCash(PlayerDesk desk, string recordId) {
		int demand = desk.OpenCallDemand(recordId);
		int onHand = desk.StockFor(recordId)?.Remaining ?? 0;
		int quantity = desk.MinimumPressRun(recordId);
		float cost = PlayerDesk.PressingCost(quantity, true);
		float cashAfter = desk.Label.cashReserves - cost;
		var bill = desk.NextSolvencyCheck(cashAfter);
		Body($"{demand:N0} copies requested · {onHand:N0} available · {Math.Max(0, demand - onHand):N0} short at the office");
		Body($"Minimum repress of {quantity:N0} costs {Money(cost)} and leaves {Money(cashAfter)} in cash. " +
			$"Overhead of {Money(bill.Overhead)} is due {bill.Date.ToShortString()}. Projected bank balance that morning is {Money(bill.CashAfter)}.");
		var knownReceipts = desk.CashOptions().Where(option => option.Certainty == PlayerDesk.CashCertainty.Owed && option.Executable && option.Expected > 0f
			&& option.CashDate is { } when && when < bill.Date).ToList();
		foreach (var receipt in knownReceipts.Take(3))
			Body($"{receipt.Action} · {Money(receipt.Expected)} {(receipt.Route == "Collect account balances" ? "if collected" : "due")} by {receipt.CashDate.Value.ToShortString()}");
		if (knownReceipts.Count > 3) Body($"See the books for {knownReceipts.Count - 3:N0} other receipts.");
		var books = Btn("CASH OPTIONS IN THE BOOKS");
		books.Pressed += () => OpenAtTab("BOOKS");
		content.AddChild(books);
	}

	private void DrawMapRoomTable(PlayerDesk desk, TimeManager time, SceneRoomProfile room) {
		var night = desk.RoomTableNights(desk.CurrentCityId).FirstOrDefault(n => n.Room.Id == room.Id && n.Bill.Day == desk.SceneDay);
		if (night == null) return;
		int setup = (night.Bill.StartHour - 1) * 60, close = night.Bill.EndHour * 60;
		Heading("RECORD TABLE TONIGHT");
		Body($"Set up at {Hour12(night.Bill.StartHour - 1)} and stay through {Hour12(night.Bill.EndHour)}. Room cut {(night.OwnAct ? 0f : night.Rights.Cut):P0}.");
		var clash = desk.AppointmentBook().FirstOrDefault(e => e.Day == desk.SceneDay && e.Minute is int minute
			&& minute >= desk.NowMinute && minute < close && minute + e.Hours * 60 > setup);
		if (clash != null) Body($"Conflicts with {clash.What} · {PlayerDesk.WhenText(clash.Day, clash.Minute.Value)}.");
		var singles = desk.PressedSinglesOnHand().Where(s => !desk.IsMasterOut(s.RecordId)
			&& desk.ReleasedRecords.Any(r => r.baseRecord.recordId == s.RecordId)).ToList();
		if (singles.Count == 0) { Body("Bring a released single with sellable copies."); return; }
		var pick = Option();
		foreach (var single in singles) pick.AddItem($"“{single.Title}” · {single.OnHand:N0} on hand");
		pick.Select(Math.Max(0, singles.FindIndex(s => s.RecordId == selectedTownShopSingleId)));
		content.AddChild(pick);
		var work = Btn("WORK THE TABLE");
		work.Disabled = desk.NowMinute < setup || !time.CanAffordMinutes(Math.Max(60, close - desk.NowMinute)) || desk.CarryLeft <= 0;
		if (work.Disabled) Body(desk.NowMinute < setup ? "Come back when the table opens."
			: desk.CarryLeft <= 0 ? "You’re out of copies you can carry on this trip." : "The bill runs past today’s hard stop.");
		work.Pressed += () => Act(() => {
			bool ok = desk.WorkRoomTable(room.Id, singles[pick.Selected].RecordId, out string message);
			Say(message, ok);
			return true;
		});
		content.AddChild(work);
	}
}
