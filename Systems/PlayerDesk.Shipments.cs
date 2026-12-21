using System;
using System.Collections.Generic;
using System.Linq;

public sealed record OfficeShipment(int Number, string StopId, string RecordId, int Copies, int ArrivalDay);

public partial class PlayerDesk {
	public const float LocalShipmentCharge = 3f;
	public IReadOnlyList<OfficeShipment> OfficeShipments => Office.Shipments;

	public int ReservedOfficeCopies(string recordId) =>
		inboundCalls.Where(order => order.RecordId == recordId).Sum(order => order.ReservedCopies);

	public int OfficeSellableCopiesOnSite(string recordId) =>
		(StockFor(recordId)?.Remaining ?? 0) + ReservedOfficeCopies(recordId);

	internal bool IsLocalShippingOrder(InboundCall order) =>
		order != null && order.RepeatOrder && !order.ConsignmentTerms && order.Reason == InboundCallReason.SoldOut &&
		GetStop(order.StopId) is { Kind: StopKind.Shop } shop && shop.CityId == Label?.homeCityId;

	private bool HasShipmentCommitment(string stopId, string recordId) =>
		inboundCalls.Any(order => order.StopId == stopId && order.RecordId == recordId &&
			(order.ReservedCopies > 0 || order.DispatchedCopies > 0)) ||
		Office.Shipments.Any(parcel => parcel.StopId == stopId && parcel.RecordId == recordId);

	private bool TryShippingOrder(InboundCall order, out PlayerStop shop, out string message) {
		shop = null;
		if (!RequirePhysicalOffice(out message)) return false;
		if (!inboundCalls.Contains(order) || !IsLocalShippingOrder(order) || order.ExpiresWeek <= ChartManager.Instance.GetCurrentChartWeek() ||
			IsMasterOut(order.RecordId) || FindReleasedRecord(order.RecordId) == null) {
			message = "There's no open local cash reorder to ship.";
			return false;
		}
		if (!OfficeOpenAt(OfficeNow)) { message = "The office is closed during the move."; return false; }
		shop = GetStop(order.StopId);
		if (shop.OnHand.TryGetValue(order.RecordId, out var lot) &&
			(lot.ReturnRequested || (lot.Remaining > 0 && (lot.ConsignmentTerms || lot.RunnerSourced)))) {
			message = "Clear the existing lot at the shop before sending a cash reorder.";
			return false;
		}
		return true;
	}

	public bool ReserveOfficeOrder(InboundCall order, int copies, out string message) {
		if (!TryShippingOrder(order, out var shop, out message)) return false;
		var stock = StockFor(order.RecordId);
		if (order.ReservedCopies != 0 || copies <= 0 || copies > order.RequestedQty || stock == null || copies > stock.Remaining) {
			message = "Choose an unreserved quantity within the order and the available sellable stock.";
			return false;
		}
		// Reserved copies are still at the office. Only the free pool feeds any sale, visit or runner handoff.
		stock.Remaining -= copies;
		order.ReservedCopies = copies;
		message = $"Held {copies:N0} of “{TitleForRecord(order.RecordId)}” for {shop.DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool CancelOfficeReservation(InboundCall order, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!inboundCalls.Contains(order) || order.ReservedCopies <= 0) {
			message = "There are no unshipped copies to release.";
			return false;
		}
		int copies = order.ReservedCopies;
		ReleaseOfficeReservation(order);
		message = $"Released {copies:N0} copies. The shop's remaining order stays open.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void ReleaseOfficeReservation(InboundCall order) {
		if (order.ReservedCopies <= 0) return;
		if (!inventory.TryGetValue(order.RecordId, out var stock))
			inventory[order.RecordId] = stock = new PressStock();
		stock.Remaining += order.ReservedCopies;
		order.ReservedCopies = 0;
	}

	public bool CancelOfficeBackOrder(InboundCall order, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!inboundCalls.Contains(order) || order.DispatchedCopies <= 0) {
			message = "There is no shipment balance to cancel.";
			return false;
		}
		ReleaseOfficeReservation(order);
		inboundCalls.Remove(order);
		message = $"Cancelled the remaining {order.RequestedQty:N0} copies for {GetStop(order.StopId).DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public static int OfficePackingMinutes(int copies) => 10 + 15 * ((copies + 99) / 100);
	public int NextLocalDeliveryDay => OfficeBusinessDay(SceneDay, 1);

	public bool DispatchOfficeOrder(InboundCall order, out string message) {
		if (!TryShippingOrder(order, out var shop, out message)) return false;
		int copies = order.ReservedCopies;
		if (copies <= 0) { message = "Reserve the carton before dispatch."; return false; }
		int arrivalDay = NextLocalDeliveryDay;
		if (arrivalDay > LocalSceneRoomService.Day(GameDate.EndDate)) {
			message = "The courier's next delivery is after the label's last working day.";
			return false;
		}
		int minutes = OfficePackingMinutes(copies);
		bool partial = copies < order.RequestedQty;
		int totalMinutes = minutes + (partial ? PickUpMinutes : 0);
		if (Label.cashReserves < LocalShipmentCharge || !TimeManager.Instance.CanAffordMinutes(totalMinutes)) {
			message = $"Dispatch needs ${LocalShipmentCharge:F2} and {totalMinutes} minutes.";
			return false;
		}
		if (partial && !TakeOfficePhoneTime(PickUpMinutes)) {
			message = "A partial delivery needs a free line to confirm the split with the shop.";
			return false;
		}
		SpendMinutes(minutes);
		if (!TryShippingOrder(order, out _, out message)) return false;
		if (Label.cashReserves < LocalShipmentCharge) {
			message = $"The courier needs ${LocalShipmentCharge:F2}. The copies are still reserved.";
			return false;
		}
		OfficeExpense(LocalShipmentCharge);
		// The cartons leave the reserve pool here. Free stock was already set aside when reserved.
		var parcel = new OfficeShipment(++Office.ShipmentNumber, order.StopId, order.RecordId, copies, arrivalDay);
		Office.Shipments.Add(parcel);
		order.ReservedCopies = 0;
		order.DispatchedCopies += copies;
		order.RequestedQty -= copies;
		if (order.RequestedQty == 0) inboundCalls.Remove(order);
		message = $"Courier receipt {parcel.Number}: {copies:N0} copies to {shop.DisplayName}, due {LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString()}.";
		if (order.RequestedQty > 0) message += $" {order.RequestedQty:N0} remain on back order.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void ReceiveOfficeShipments() {
		foreach (var parcel in Office.Shipments.Where(p => p.ArrivalDay <= SceneDay).ToArray()) {
			Office.Shipments.Remove(parcel);
			var shop = GetStop(parcel.StopId);
			var lot = shop == null ? null : LotFor(shop, parcel.RecordId);
			if (lot == null || lot.ReturnRequested || (lot.Remaining > 0 && (lot.ConsignmentTerms || lot.RunnerSourced))) {
				if (!inventory.TryGetValue(parcel.RecordId, out var stock))
					inventory[parcel.RecordId] = stock = new PressStock();
				stock.Remaining += parcel.Copies;
				Note($"Courier receipt {parcel.Number}: {parcel.Copies:N0} copies returned to the office undelivered.");
				continue;
			}
			lot.Remaining += parcel.Copies;
			lot.Placed = lot.Remaining;
			lot.DaysSinceRestock = 0;
			lot.ConsignmentTerms = false;
			lot.RunnerSourced = false;
			RestockedBeforeRepeatRing(shop, parcel.RecordId, lot);
			shop.MissedCallStreak = 0;
			Note($"Courier receipt {parcel.Number}: {shop.DisplayName} received {parcel.Copies:N0} of “{TitleForRecord(parcel.RecordId)}”.");
		}
	}
}
