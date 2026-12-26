using System;
using System.Collections.Generic;
using System.Linq;

public enum FreightMethod { Courier, BusExpress, MotorFreight }

public sealed record FreightQuote(FreightMethod Method, string Carrier, float Charge, int TransitDays);

/// <summary>A parcel that has left the office. Damaged copies are a documented loss, found at the other end.</summary>
public sealed record OfficeShipment(int Number, string StopId, string RecordId, int Copies, int ArrivalDay,
	FreightMethod Method = FreightMethod.Courier, float Charge = 0f, int Damaged = 0);

public partial class PlayerDesk {
	public const float LocalShipmentCharge = 3f;
	public const float CarrierPickupCharge = 1.50f;
	public const float BusExpressMiles = 600f;
	/// <summary>The terminal sells space on the 4 o'clock bus. It is fifteen minutes each way and fifteen at the counter.</summary>
	public const int BusCutoffMinute = 16 * 60, DepotTravelMinutes = 15, DepotCounterMinutes = 15;
	public const int DepotRunMinutes = DepotTravelMinutes * 2 + DepotCounterMinutes;
	public IReadOnlyList<OfficeShipment> OfficeShipments => Office.Shipments;

	public int ReservedOfficeCopies(string recordId) =>
		inboundCalls.Where(order => order.RecordId == recordId).Sum(order => order.ReservedCopies);

	public int OfficeSellableCopiesOnSite(string recordId) =>
		(StockFor(recordId)?.Remaining ?? 0) + ReservedOfficeCopies(recordId);

	public string ShipmentShopName(string stopId) => GetStop(stopId)?.DisplayName ?? "the shop";

	/// <summary>A cash reorder can go in a carton. First pitches, consignment and service calls still need a visit.</summary>
	internal bool IsShippingOrder(InboundCall order) =>
		order != null && order.RepeatOrder && !order.ConsignmentTerms && order.Reason == InboundCallReason.SoldOut &&
		GetStop(order.StopId) is { Kind: StopKind.Shop };

	private bool HasShipmentCommitment(string stopId, string recordId) =>
		inboundCalls.Any(order => order.StopId == stopId && order.RecordId == recordId &&
			(order.ReservedCopies > 0 || order.DispatchedCopies > 0)) ||
		Office.Shipments.Any(parcel => parcel.StopId == stopId && parcel.RecordId == recordId);

	private bool LotBlocksCarton(PlayerStop shop, string recordId) =>
		shop.OnHand.TryGetValue(recordId, out var lot) &&
		(lot.ReturnRequested || (lot.Remaining > 0 && (lot.ConsignmentTerms || lot.RunnerSourced)));

	public FreightQuote OfficeFreightQuote(string stopId, int copies, string recordId = null) {
		string city = GetStop(stopId)?.CityId;
		if (city == null || city == Label.homeCityId) return new(FreightMethod.Courier, "Local courier", LocalShipmentCharge, 1);
		string region = DistanceModel.GetCityById(city)?.parentRegionId;
		float stamperMult = recordId != null ? RegionalStamperFreightMultiplier(recordId, region) : 1f;
		float miles = RoadMiles(Label.homeCityId, city);
		int hundreds = Math.Max(1, (copies + 99) / 100);
		int holidayDelay = TimeManager.Instance is { } time
			? MarketSeasonality.GetShippingDelayDays(time.CurrentDate.year, time.CurrentDate.month, liveTick: true) : 0;
		if (miles <= BusExpressMiles)
			return new(FreightMethod.BusExpress, "Bus package express", Money((1.10f + hundreds * (.25f + miles * .0015f)) * stamperMult), (miles <= 300f ? 1 : 2) + holidayDelay);
		return new(FreightMethod.MotorFreight, "Motor freight", Money((4.50f + hundreds * (.60f + miles * .001f)) * stamperMult), 2 + (int)MathF.Ceiling(miles / 500f) + holidayDelay);
	}

	/// <summary>When a carton handed over at this instant reaches the shop. The bus runs daily; the trucks and the courier
	/// keep business days. A consignee can't call at the terminal on a Sunday or a holiday.</summary>
	public int OfficeArrivalDay(FreightQuote quote, int handover) {
		int day = handover / MinutesPerDay;
		if (quote.Method != FreightMethod.BusExpress) return OfficeBusinessDay(day, quote.TransitDays);
		if (handover % MinutesPerDay > BusCutoffMinute) day++;
		day += quote.TransitDays;
		while (!ShopDay(day)) day++;
		return day;
	}

	private bool TryShippingOrder(InboundCall order, out PlayerStop shop, out string message) {
		shop = null;
		if (!RequirePhysicalOffice(out message)) return false;
		if (!inboundCalls.Contains(order) || !IsShippingOrder(order) || order.ExpiresWeek <= ChartManager.Instance.GetCurrentChartWeek() ||
			IsMasterOut(order.RecordId) || FindReleasedRecord(order.RecordId) == null) {
			message = "There's no open cash reorder to ship.";
			return false;
		}
		if (!OfficeOpenAt(OfficeNow)) { message = "The office is closed during the move."; return false; }
		shop = GetStop(order.StopId);
		if (LotBlocksCarton(shop, order.RecordId)) {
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
		ReserveCopies(order, stock, copies);
		message = $"Held {copies:N0} of “{TitleForRecord(order.RecordId)}” for {shop.DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// Reserved copies are still at the office. Only the free pool feeds any sale, visit or runner handoff.
	private static void ReserveCopies(InboundCall order, PressStock stock, int copies) {
		stock.Remaining -= copies;
		order.ReservedCopies = copies;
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
		Office.PickTickets.RemoveAll(ticket => ticket.StopId == order.StopId && ticket.RecordId == order.RecordId);
		if (order.ReservedCopies <= 0) return;
		ReturnToOfficeStock(order.RecordId, order.ReservedCopies);
		order.ReservedCopies = 0;
	}

	private void ReturnToOfficeStock(string recordId, int copies) {
		if (!inventory.TryGetValue(recordId, out var stock)) inventory[recordId] = stock = new PressStock();
		stock.Remaining += copies;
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
		AddOfficePaper("Back order cancelled", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public static int OfficePackingMinutes(int copies) => 10 + 15 * ((copies + 99) / 100);
	public int NextLocalDeliveryDay => OfficeBusinessDay(SceneDay, 1);

	/// <summary>The minutes the owner's own dispatch takes: packing, the call that agrees a partial, and the walk to the depot.</summary>
	public int OwnerDispatchMinutes(InboundCall order, bool carrierPickup) {
		var quote = OfficeFreightQuote(order.StopId, order.ReservedCopies);
		return OfficePackingMinutes(order.ReservedCopies) + (order.ReservedCopies < order.RequestedQty ? PickUpMinutes : 0) +
			(quote.Method == FreightMethod.BusExpress && !carrierPickup ? DepotRunMinutes : 0);
	}

	public bool DispatchOfficeOrder(InboundCall order, out string message, bool carrierPickup = false) {
		if (!TryShippingOrder(order, out _, out message)) return false;
		int copies = order.ReservedCopies;
		if (copies <= 0) { message = "Reserve the carton before dispatch."; return false; }
		if (Office.PickTickets.Any(t => t.StopId == order.StopId && t.RecordId == order.RecordId)) {
			message = "That carton is on a pick ticket. Pull the ticket before packing it yourself.";
			return false;
		}
		var quote = OfficeFreightQuote(order.StopId, copies, order.RecordId);
		carrierPickup &= quote.Method == FreightMethod.BusExpress;
		float charge = quote.Charge + (carrierPickup ? CarrierPickupCharge : 0f);
		if (OfficeArrivalDay(quote, OfficeNow) > LocalSceneRoomService.Day(GameDate.EndDate)) {
			message = "The next delivery is after the label's last working day.";
			return false;
		}
		bool partial = copies < order.RequestedQty;
		int totalMinutes = OwnerDispatchMinutes(order, carrierPickup);
		if (Label.cashReserves < charge || !TimeManager.Instance.CanAffordMinutes(totalMinutes)) {
			message = $"Dispatch needs ${charge:F2} and {totalMinutes} minutes.";
			return false;
		}
		if (partial && !TakeOfficePhoneTime(PickUpMinutes)) {
			message = "A partial delivery needs a free line to confirm the split with the shop.";
			return false;
		}
		// Packing is done in the office: a call that rings meanwhile gets answered.
		DeskSpendMinutes(OfficePackingMinutes(copies));
		if (!TryShippingOrder(order, out _, out message)) return false;
		if (Label.cashReserves < charge) {
			message = $"The carrier needs ${charge:F2}. The copies are still reserved.";
			return false;
		}
		int handover = OfficeNow;
		if (quote.Method == FreightMethod.BusExpress && !carrierPickup) handover += DepotTravelMinutes + DepotCounterMinutes;
		var parcel = ShipReserved(order, quote, charge, handover, null, carrierPickup);
		// The walk back is time spent away: the telephone rings without him.
		if (quote.Method == FreightMethod.BusExpress && !carrierPickup) SpendMinutes(DepotRunMinutes);
		message = ShipmentReceiptText(parcel);
		if (order.RequestedQty > 0) message += $" {order.RequestedQty:N0} remain on back order.";
		Changed?.Invoke();
		return true;
	}

	private static string CarrierPaper(FreightMethod method) => method switch {
		FreightMethod.BusExpress => "Express waybill", FreightMethod.MotorFreight => "Freight bill", _ => "Courier receipt"
	};

	private string ShipmentReceiptText(OfficeShipment parcel) =>
		$"{CarrierPaper(parcel.Method)} {parcel.Number}: {parcel.Copies:N0} copies to {ShipmentShopName(parcel.StopId)}, " +
		$"due {LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString()} · ${parcel.Charge:F2}.";

	/// <summary>The one way reserved copies leave the office: whoever packed them, they come off the reservation once,
	/// the carrier is paid once, and the order shrinks by the same number.</summary>
	private OfficeShipment ShipReserved(InboundCall order, FreightQuote quote, float charge, int handover, string worker, bool carrierPickup) {
		int copies = order.ReservedCopies;
		int number = ++Office.ShipmentNumber;
		OfficeExpense(charge);
		// Somebody who knows the night man can telephone and have a late carton held.
		bool held = !carrierPickup && quote.Method == FreightMethod.BusExpress && handover % MinutesPerDay > BusCutoffMinute &&
			handover % MinutesPerDay <= LateBusCutoffMinute && HasTrait(TraitsOf(worker), NightDispatcherTrait);
		if (held) handover = handover / MinutesPerDay * MinutesPerDay + BusCutoffMinute;
		var parcel = new OfficeShipment(number, order.StopId, order.RecordId, copies,
			OfficeArrivalDay(quote, handover + (carrierPickup && handover % MinutesPerDay > 15 * 60 ? MinutesPerDay : 0)),
			quote.Method, charge, TransitDamage(number, quote.Method, copies, worker));
		Office.Shipments.Add(parcel);
		order.ReservedCopies = 0;
		order.DispatchedCopies += copies;
		order.RequestedQty -= copies;
		if (order.RequestedQty == 0) inboundCalls.Remove(order);
		string text = ShipmentReceiptText(parcel) + $" “{TitleForRecord(parcel.RecordId)}”. Packed by {worker ?? "you"}." +
			(order.RequestedQty > 0 ? $" {order.RequestedQty:N0} on back order." : "") +
			(held ? $" {worker} rang the night dispatcher, who held it for the late bus." : "");
		AddOfficePaper($"{CarrierPaper(parcel.Method)} {parcel.Number}", text);
		Note(text);
		if (OfficeCrew(OfficeRole.ShippingClerk) is { } clerk && clerk.Name == worker)
			Credit(clerk, OfficeRole.Distribution, $"Shipped {copies:N0} to {ShipmentShopName(parcel.StopId)}.");
		return parcel;
	}

	private void ReceiveOfficeShipments() {
		foreach (var parcel in Office.Shipments.Where(p => p.ArrivalDay <= SceneDay).ToArray()) {
			Office.Shipments.Remove(parcel);
			var shop = GetStop(parcel.StopId);
			var lot = shop == null ? null : LotFor(shop, parcel.RecordId);
			if (lot == null || lot.ReturnRequested || (lot.Remaining > 0 && (lot.ConsignmentTerms || lot.RunnerSourced))) {
				ReturnToOfficeStock(parcel.RecordId, parcel.Copies);
				string refused = $"{CarrierPaper(parcel.Method)} {parcel.Number}: {parcel.Copies:N0} copies returned to the office undelivered.";
				AddOfficePaper("Returned undelivered", refused);
				Note(refused);
				continue;
			}
			int good = parcel.Copies - parcel.Damaged;
			lot.Remaining += good;
			lot.Placed = lot.Remaining;
			lot.DaysSinceRestock = 0;
			lot.ConsignmentTerms = false;
			lot.RunnerSourced = false;
			RestockedBeforeRepeatRing(shop, parcel.RecordId, lot);
			shop.MissedCallStreak = 0;
			string text = $"{CarrierPaper(parcel.Method)} {parcel.Number}: {shop.DisplayName} received {good:N0} of “{TitleForRecord(parcel.RecordId)}”.";
			if (parcel.Damaged > 0) {
				text += $" Signed short: {parcel.Damaged:N0} broken in transit and written off.";
				Office.Claims.Add(new(parcel.Number, parcel.StopId, parcel.RecordId, parcel.Damaged, parcel.Charge, SceneDay));
				FlagSkipStop("A carton arrived damaged", EventType.Reminder);
			}
			AddOfficePaper($"Delivery receipt {parcel.Number}", text);
			Note(text);
		}
	}
}
