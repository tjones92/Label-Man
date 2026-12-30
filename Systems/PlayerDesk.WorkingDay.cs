using System;
using System.Collections.Generic;
using System.Linq;

public sealed record PencilledErrand(string StopId, int Day);

public partial class PlayerDesk {
	internal const int ErrandPlanningDays = 7;
	private readonly Dictionary<string, PencilledErrand> pencilledErrands = new(StringComparer.Ordinal);

	internal PencilledErrand ErrandAt(string stopId) => pencilledErrands.GetValueOrDefault(stopId);

	internal bool PencilErrand(string stopId, int day, out string message) {
		var stop = GetStop(stopId);
		int today = SceneDay;
		if (Label == null || IsGameOver || !CanPencilStop(stop)) { message = "That stop is unavailable."; return false; }
		if (day < today || day >= today + ErrandPlanningDays || day > LocalSceneRoomService.Day(GameDate.EndDate)) {
			message = "Pick a day in the coming week.";
			return false;
		}
		pencilledErrands[stopId] = new(stopId, day);
		message = $"Pencilled in {stop.DisplayName} for {LocalSceneRoomService.Date(day).DayName}.";
		Changed?.Invoke();
		return true;
	}

	internal void CrossOffErrand(string stopId) {
		if (pencilledErrands.Remove(stopId)) Changed?.Invoke();
	}

	private static bool CanPencilStop(PlayerStop stop) =>
		stop?.Kind is StopKind.Shop or StopKind.Op or StopKind.OneStop or StopKind.Station;

	private List<PencilledErrand> CapturePencilledErrands() => pencilledErrands.Count == 0 ? null
		: pencilledErrands.Values.OrderBy(errand => errand.Day).ThenBy(errand => errand.StopId, StringComparer.Ordinal).ToList();

	private void RestorePencilledErrands(IEnumerable<PencilledErrand> errands) {
		pencilledErrands.Clear();
		foreach (var errand in errands ?? Enumerable.Empty<PencilledErrand>())
			if (!string.IsNullOrEmpty(errand?.StopId) && errand.Day >= 0 && errand.Day <= LocalSceneRoomService.Day(GameDate.EndDate))
				pencilledErrands[errand.StopId] = errand;
	}

	internal int OrderLastDay(InboundCall order) {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int friday = SceneDay + (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).DaysUntilFriday;
		return friday + Math.Max(0, order.ExpiresWeek - week - 1) * 7;
	}

	private IEnumerable<BookEntry> WorkingDayEntries() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int friday = SceneDay + (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).DaysUntilFriday;
		int LastDay(int expiresWeek) => friday + Math.Max(0, expiresWeek - week - 1) * 7;

		foreach (var call in inboundCalls) {
			var stop = GetStop(call.StopId);
			if (stop?.Kind is not (StopKind.Shop or StopKind.Op or StopKind.OneStop)) continue;
			string title = TitleForRecord(call.RecordId);
			bool warehouse = call.Reason == InboundCallReason.OneStopTest;
			string buyer = RolodexDirectory.DealerName(stop);
			string referral = OneStopReferral(call.ReferringStopId);
			int stock = IsMasterOut(call.RecordId) ? 0 : StockFor(call.RecordId)?.Remaining ?? 0;
			var run = PressingOrderFor(call.RecordId);
			string availability = stock < call.RequestedQty
				? $" · {stock:N0} in stock{(run != null ? (run.LateOn(PlantToday) ? ", pressing late" : $", pressing due {run.ShownArrives.ToShortString()}") : "")}"
				: "";
			yield return new BookEntry {
				Kind = warehouse ? BookEntryKind.WarehouseVisit : BookEntryKind.DealerOrder,
				Day = OrderLastDay(call), Window = "DUE BY",
				CityId = stop.CityId, DestinationId = stop.StopId, RecordId = call.RecordId, Who = buyer,
				Place = stop.DisplayName,
				What = warehouse ? $"Visit {buyer} at the warehouse about “{title}”" +
					(referral == null ? "" : $" · referred by {referral}") + " · introduction can lapse"
					: call.ReservedCopies > 0 || call.DispatchedCopies > 0
						? $"Send {call.RequestedQty:N0} of “{title}” to {buyer} · {call.ReservedCopies:N0} reserved"
						: $"Bring {buyer} {call.RequestedQty:N0} of “{title}” on {(call.ConsignmentTerms ? "consignment" : "COD")} terms{availability} · the order lapses after this day"
			};
		}

		foreach (var entry in rolodex.Where(e => !string.IsNullOrEmpty(e.appointmentRecordId) && e.appointmentExpiresWeek >= week)) {
			var stop = GetStop("station_" + entry.stationId);
			if (stop == null) continue;
			string id = entry.appointmentRecordId;
			bool acetate = AcetatesFor(id) > 0;
			string copy = acetate ? "acetate ready" : StockFor(id)?.PromoRemaining > 0 && !IsMasterOut(id)
				? "promo copy ready" : "needs an acetate or a promo copy";
			yield return new BookEntry {
				Kind = BookEntryKind.DjListen, Day = LastDay(entry.appointmentExpiresWeek + 1), Window = "DUE BY",
				CityId = stop.CityId, DestinationId = stop.StopId, RecordId = id, Who = entry.displayName, Place = stop.DisplayName,
				What = $"Bring “{TitleForRecord(id)}” to {entry.displayName} · {copy}. Missing the listen costs rapport."
			};
		}

		foreach (var errand in pencilledErrands.Values) {
			var stop = GetStop(errand.StopId);
			if (!CanPencilStop(stop)) continue;
			yield return new BookEntry {
				Kind = BookEntryKind.PencilledErrand, Day = errand.Day, Window = errand.Day < SceneDay ? "PAST DAY" : "PENCILLED",
				CityId = stop.CityId, DestinationId = stop.StopId, What = "Visit " + stop.DisplayName
			};
		}

		if (PressedSinglesOnHand().Any(s => !IsMasterOut(s.RecordId) && ReleasedRecords.Any(r => r.baseRecord.recordId == s.RecordId))) {
			foreach (var night in RoomTableNights(CurrentCityId).Where(n => n.Bill.Day == SceneDay)) {
				int setup = (night.Bill.StartHour - 1) * 60, end = night.Bill.EndHour * 60;
				yield return new BookEntry {
					Kind = BookEntryKind.RecordTable, Day = night.Bill.Day, SetupMinute = setup, EndMinute = end,
					Window = $"{ClockText(setup)}–{ClockText(end)}",
					CityId = CurrentCityId, DestinationId = night.Room.Id,
					What = $"Work the table at {night.Room.Name} · optional · room takes {(night.OwnAct ? 0f : night.Rights.Cut):P0}"
				};
			}
		}
	}

	internal (int Min, int Max, float Cost, bool Reachable) BookTrip(BookEntry entry) {
		if (entry.Kind == BookEntryKind.RecordTable) {
			int trip = LocalTravelMinutesTo(entry.DestinationId);
			int work = Math.Max(60, entry.EndMinute - Math.Max(NowMinute + trip, entry.SetupMinute));
			return (trip + work, trip + work, 0f, true);
		}
		var stop = GetStop(entry.DestinationId);
		if (stop == null) return (0, 0, 0f, false);
		(int Min, int Max) workAtStop = stop.Kind switch {
			StopKind.Station when entry.Kind == BookEntryKind.DjListen => AcetatesFor(entry.RecordId) > 0
				? (DeliverAcetateMinutes, DeliverAcetateMinutes) : (WaitForHimMinutes, WaitForHimMinutes),
			StopKind.Station => (LeaveWithReceptionistMinutes, DropOffMinutes),
			StopKind.OneStop => (OneStopVisitMinutes, OneStopVisitMinutes),
			_ => StopVisitRange(stop.Kind)
		};
		bool inTown = stop.CityId == CurrentCityId;
		int minutes = QuickestFreeTrip(stop.CityId, inTown && entry.Day <= SceneDay ? TownLocation : TownOffice, stop.StopId);
		int min = workAtStop.Min + minutes, max = workAtStop.Max + minutes;
		if (inTown) return (min, max, 0f, true);
		if (!CanReachCity(stop.CityId) || TravelRefusal(CurrentCityId, stop.CityId, ActiveMode) != null)
			return (min, max, 0f, false);
		var (hours, cost) = TravelQuote(CurrentCityId, stop.CityId);
		return (min + hours * 60, max + hours * 60, cost, true);
	}
}
