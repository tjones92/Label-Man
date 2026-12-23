using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private void DrawOfficeShipments(PlayerDesk desk) {
		int parcels = desk.OfficeShipments.Count + desk.OfficeReturns.Count;
		if (parcels == 0) return;
		if (!ExpandFile("parcels", $"IN TRANSIT   ·   {Plural.Of(parcels, "delivery")}", Plural.Of(desk.OfficeShipments.Sum(p => p.Copies) + desk.OfficeReturns.Sum(p => p.Copies), "copy"))) return;
		foreach (var parcel in desk.OfficeShipments.OrderBy(p => p.ArrivalDay).ThenBy(p => p.Number)) {
			string paper = parcel.Method == FreightMethod.BusExpress ? "Express waybill" : parcel.Method == FreightMethod.MotorFreight ? "Freight bill" : "Courier receipt";
			Body($"{paper} {parcel.Number} · {parcel.Copies:N0} of “{desk.TitleForRecord(parcel.RecordId)}” to {desk.ShipmentShopName(parcel.StopId)} · " +
				$"due {LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString()}");
		}
		foreach (var parcel in desk.OfficeReturns.OrderBy(p => p.ArrivalDay).ThenBy(p => p.Number))
			Body($"Coming back · {parcel.Copies:N0} of “{desk.TitleForRecord(parcel.RecordId)}” from {desk.ShipmentShopName(parcel.StopId)} · due {LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString()}");
	}

	private void DrawShippingOrder(PlayerDesk desk, PlayerDesk.InboundCall order, string shopName) =>
		OfficeButton(desk, "RESERVATION & DELIVERY", () => OpenShippingOrder(desk, order, shopName));

	private void OpenShippingOrder(PlayerDesk desk, PlayerDesk.InboundCall order, string shopName) {
		var sheet = PaperModal.Open(this, "DELIVERY ORDER", 700);
		int available = desk.StockFor(order.RecordId)?.Remaining ?? 0;
		sheet.AddText($"{shopName} · “{desk.TitleForRecord(order.RecordId)}”");
		sheet.AddText($"{order.RequestedQty:N0} still to send · {order.ReservedCopies:N0} reserved · {available:N0} available");
		var quote = desk.OfficeFreightQuote(order.StopId, order.ReservedCopies > 0 ? order.ReservedCopies : order.RequestedQty);
		bool bus = quote.Method == FreightMethod.BusExpress;
		sheet.AddText($"Order expires {LocalSceneRoomService.Date(desk.OrderLastDay(order)).ToHeadlineString()}. " +
			$"{quote.Carrier} · ${quote.Charge:F2} · due {LocalSceneRoomService.Date(desk.OfficeArrivalDay(quote, desk.SceneDay * 1440 + desk.NowMinute)).ToHeadlineString()} if handed over now.");
		if (bus) sheet.AddText($"The bus leaves at {PlayerDesk.ClockText(PlayerDesk.BusCutoffMinute)}. The depot is {PlayerDesk.DepotTravelMinutes} minutes each way " +
			$"and {PlayerDesk.DepotCounterMinutes} at the counter; a prepaid pickup is ${PlayerDesk.CarrierPickupCharge:F2}.");
		if (desk.OfficePickTicketFor(order) is { } ticket) {
			sheet.AddText($"On pick ticket {ticket.Number}. Pull it under STAFF · BACK ROOM to change the carton.");
		} else if (order.ReservedCopies > 0) {
			if (order.ReservedCopies < order.RequestedQty)
				sheet.AddText($"Call to confirm the partial delivery. {order.RequestedQty - order.ReservedCopies:N0} copies stay on back order.");
			foreach (bool pickup in bus ? new[] { false, true } : new[] { false }) {
				sheet.AddButton($"{(pickup ? "PACK FOR PICKUP" : bus ? "PACK & WALK IT TO THE DEPOT" : "PACK & DISPATCH")} ({desk.OwnerDispatchMinutes(order, pickup)}m)", () => Act(() => {
					bool ok = desk.DispatchOfficeOrder(order, out string message, pickup);
					Say(message, ok);
					return ok;
				}), pickup ? PaperModal.ButtonKind.Secondary : PaperModal.ButtonKind.Primary);
			}
			if (desk.OfficeHasPackingHelp) sheet.AddButton(bus ? "PICK TICKET · HELP PACKS AND WALKS IT" : "PICK TICKET · LEAVE IT TO THE HELP", () => Act(() => {
				bool ok = desk.HandOrderToBackRoom(order, false, out string message);
				Say(message, ok);
				return ok;
			}));
			if (desk.OfficeHasPackingHelp && bus) sheet.AddButton("PICK TICKET · HELP PACKS FOR PICKUP", () => Act(() => {
				bool ok = desk.HandOrderToBackRoom(order, true, out string message);
				Say(message, ok);
				return ok;
			}));
			sheet.AddButton("RELEASE RESERVATION", () => Act(() => {
				bool ok = desk.CancelOfficeReservation(order, out string message);
				Say(message, ok);
				return ok;
			}));
		} else if (available > 0) {
			int max = Math.Min(available, order.RequestedQty);
			sheet.AddText("Copies to reserve");
			var quantity = Spin(1, max, 1, max);
			sheet.Body.AddChild(quantity);
			sheet.AddButton("RESERVE COPIES", () => Act(() => {
				quantity.Apply();
				bool ok = desk.ReserveOfficeOrder(order, (int)quantity.Value, out string message);
				Say(message, ok);
				return ok;
			}), PaperModal.ButtonKind.Primary);
		}
		if (order.DispatchedCopies > 0) {
			sheet.AddButton("CANCEL BALANCE", () => Act(() => {
				bool ok = desk.CancelOfficeBackOrder(order, out string message);
				Say(message, ok);
				return ok;
			}));
		}
		sheet.AddButton("CLOSE", null);
	}
}
