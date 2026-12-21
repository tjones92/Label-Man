using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private void DrawOfficeShipments(PlayerDesk desk) {
		if (desk.OfficeShipments.Count == 0) return;
		if (!ExpandFile("parcels", $"IN TRANSIT   ·   {Plural.Of(desk.OfficeShipments.Count, "delivery")}", Plural.Of(desk.OfficeShipments.Sum(p => p.Copies), "copy"))) return;
		foreach (var parcel in desk.OfficeShipments.OrderBy(p => p.ArrivalDay).ThenBy(p => p.Number)) {
			string shop = desk.StopsInCity(desk.Label.homeCityId).FirstOrDefault(s => s.StopId == parcel.StopId)?.DisplayName ?? "shop";
			Body($"Courier receipt {parcel.Number} · {parcel.Copies:N0} of “{desk.TitleForRecord(parcel.RecordId)}” to {shop} · " +
				$"due {LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString()}");
		}
	}

	private void DrawShippingOrder(PlayerDesk desk, PlayerDesk.InboundCall order, string shopName) {
		OfficeButton(desk, "RESERVATION & DELIVERY", () => {
			var sheet = PaperModal.Open(this, "LOCAL DELIVERY ORDER", 700);
			int available = desk.StockFor(order.RecordId)?.Remaining ?? 0;
			sheet.AddText($"{shopName} · “{desk.TitleForRecord(order.RecordId)}”");
			sheet.AddText($"{order.RequestedQty:N0} still to send · {order.ReservedCopies:N0} reserved · {available:N0} available");
			sheet.AddText($"Order expires {LocalSceneRoomService.Date(desk.OrderLastDay(order)).ToHeadlineString()}. " +
				$"Courier delivery {LocalSceneRoomService.Date(desk.NextLocalDeliveryDay).ToHeadlineString()} · ${PlayerDesk.LocalShipmentCharge:F2} at dispatch.");
			if (order.ReservedCopies > 0) {
				int minutes = PlayerDesk.OfficePackingMinutes(order.ReservedCopies);
				if (order.ReservedCopies < order.RequestedQty) {
					minutes += PlayerDesk.PickUpMinutes;
					sheet.AddText($"Call to confirm the partial delivery. {order.RequestedQty - order.ReservedCopies:N0} copies stay on back order.");
				}
				sheet.AddButton($"PACK & DISPATCH ({minutes}m)", () => Act(() => {
					bool ok = desk.DispatchOfficeOrder(order, out string message);
					Say(message, ok);
					return ok;
				}), PaperModal.ButtonKind.Primary);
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
		});
	}
}
