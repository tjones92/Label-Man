using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDesk {
	internal sealed record SellingLead(PlayerStop Stop, string Detail, int MinWorkMinutes, int MaxWorkMinutes, bool CanVisit);

	internal string FirstDeliveredSingleId() {
		var first = ReleasedRecords.Where(r => r.baseRecord?.format == ReleaseFormat.Single)
			.OrderBy(r => r.baseRecord.releaseDate).FirstOrDefault();
		string id = first?.baseRecord.recordId ?? planned.Select(p => p.Master?.Record?.recordId)
			.FirstOrDefault(id => id != null && HasBeenPressed(id));
		return id != null && HasBeenPressed(id) && !IsMasterOut(id) ? id : null;
	}

	internal IEnumerable<InboundCall> OrdersAt(string stopId, string recordId = null) =>
		inboundCalls.Where(c => c.StopId == stopId && (recordId == null || c.RecordId == recordId))
			.OrderBy(c => c.ExpiresWeek);

	internal IReadOnlyList<SellingLead> SellingLeads(string recordId) {
		var leads = new List<SellingLead>();
		var stock = StockFor(recordId);
		if (Label == null || stock == null || IsMasterOut(recordId)) return leads;
		var stopsHere = StopsInCity(CurrentCityId).ToList();
		int available = Math.Min(stock.Remaining, CarryLeft);
		var counters = stopsHere.Where(s => s.Kind is StopKind.Shop or StopKind.Op).ToList();
		var orders = counters.Select(s => (Stop: s, Order: OrdersAt(s.StopId, recordId).FirstOrDefault()))
			.Where(x => x.Order != null).OrderBy(x => x.Order.ExpiresWeek).ToList();
		foreach (var (stop, order) in orders.Take(2)) {
			if (HasShipmentCommitment(stop.StopId, recordId)) {
				leads.Add(CounterLead(stop, $"Office delivery · {order.RequestedQty:N0} still to send · {order.ReservedCopies:N0} reserved", false));
				continue;
			}
			int shortfall = Math.Max(0, order.RequestedQty - available);
			string terms = order.ConsignmentTerms ? "consignment" : "COD";
			string detail = $"Asked for {order.RequestedQty:N0} on {terms}" +
				(shortfall > 0 ? $" · {shortfall:N0} short for this stop" : "");
			bool returnPending = ReportedCounterStock(stop).Any(pair => pair.Key == recordId && pair.Value.ReturnRequested);
			string refusal = KubiakRouteRefusal(stop);
			if (returnPending) detail += " · clear the return first";
			else if (refusal != null) detail += $" · {refusal}";
			leads.Add(CounterLead(stop, detail, available > 0 && !returnPending && refusal == null));
		}
		if (orders.Count == 0 && available > 0) {
			foreach (var stop in counters.Where(s => !ReportedCounterStock(s).Any(pair => pair.Key == recordId)
					&& !HasWorkedStopToday(s.StopId) && KubiakRouteRefusal(s) == null)
				.OrderBy(s => s.PassedRecordIds.Contains(recordId))
				.ThenByDescending(s => CounterAcceptChance(s, recordId, RetailAccessFactor(s, recordId))).Take(2)) {
				int pitch = Math.Min(available, SuggestedPlacement(stop, recordId));
				int consign = Math.Min(available, Mathf.Max(1, Mathf.RoundToInt(SuggestedPlacement(stop, recordId) * RetailAccessFactor(stop, recordId))));
				leads.Add(CounterLead(stop, stop.PassedRecordIds.Contains(recordId)
					? $"Consignment for up to {consign:N0} · collect after sales"
					: $"Ask for up to {pitch:N0} on COD terms, or leave {consign:N0} on consignment"));
			}
		}

		if (stock.PromoRemaining > 0) {
			var master = masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record;
			var station = stopsHere.Where(s => s.Kind == StopKind.Station && !IsServiced(recordId, s.StationId))
				.Select(s => (Stop: s, Station: ChartManager.Instance?.GetRadioStation(s.StationId)))
				.Where(x => x.Station != null)
				.OrderByDescending(x => StationInterest(x.Station, recordId, out _, master)).FirstOrDefault();
			if (station.Stop != null) leads.Add(new(station.Stop, "Try a DJ drop-off or leave one promo copy with the desk",
				LeaveWithReceptionistMinutes, DropOffMinutes, true));
		}
		return leads;

		SellingLead CounterLead(PlayerStop stop, string detail, bool canVisit = true) {
			bool worked = HasWorkedStopToday(stop.StopId);
			return new(stop, detail + (worked ? " · come back tomorrow" : ""),
				StopVisitRange(stop.Kind).Min, StopVisitRange(stop.Kind).Max, canVisit && !worked);
		}
	}

	/// <summary>Collecting what a counter owes, or picking up a return.</summary>
	public const int CounterErrandMinutes = 10;

	internal bool CollectCounterBalance(string stopId, out string message) {
		var stop = GetStop(stopId);
		if (stop == null || stop.Kind is not (StopKind.Shop or StopKind.Op) || stop.CityId != CurrentCityId) {
			message = "You have to be in town to collect at that counter.";
			return false;
		}
		if (stop.OpenBalance <= 0f) { message = "This account has nothing waiting for you."; return false; }
		if (!RequireErrand(stop.StopId, CounterErrandMinutes, out message)) return false;
		SpendErrand(stop.StopId, CounterErrandMinutes);
		float collected = stop.OpenBalance;
		stop.OpenBalance = 0f;
		LearnShopStock(stop);
		Label.cashReserves += collected;
		Label.monthlyRevenue += collected;
		message = $"Collected ${collected:N2} from {stop.DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	internal bool PickUpCounterReturn(string stopId, string recordId, out string message) {
		var stop = GetStop(stopId);
		if (stop == null || stop.Kind is not (StopKind.Shop or StopKind.Op) || stop.CityId != CurrentCityId) {
			message = "You have to be in town to pick up the return.";
			return false;
		}
		if (!stop.OnHand.TryGetValue(recordId, out var lot) || !lot.ReturnRequested || lot.Remaining <= 0) {
			message = "Nothing's waiting to come back from there.";
			return false;
		}
		if (!RequireErrand(stop.StopId, CounterErrandMinutes, out message)) return false;
		SpendErrand(stop.StopId, CounterErrandMinutes);
		return TakeReturn(stopId, recordId, true, out message);
	}
}
