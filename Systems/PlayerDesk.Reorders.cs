using System;
using System.Linq;

public partial class PlayerDesk {
	private static bool RepeatOrderDemand(RegionalRecordData market) => market != null &&
		(market.awareness >= StrangerAwarenessThreshold || market.radioPlay >= StrangerRadioThreshold ||
		market.unitsBackordered >= 25 || market.unitsSoldThisWeek >= 100);

	private void QueueKnownReorder(PlayerStop stop, RecordRuntimeData rec, ConsignmentLot lot, int week) {
		string recordId = rec.baseRecord.recordId;
		if (stop.Kind is not (StopKind.Shop or StopKind.Op) || stop.LastVisitWeek <= 0 || lot.RepeatOrderQueued || lot.ReturnRequested ||
			lot.Placed <= 0 || lot.Remaining > Math.Max(SoldOutOnHandThreshold, Math.Min(12, lot.Placed / 5)) ||
			lot.Placed - lot.Remaining < Math.Max(1, (lot.Placed + 1) / 2) ||
			IsMasterOut(recordId) || CallOnTheWay(stop.StopId, recordId)) return;
		string region = DistanceModel.GetCityById(stop.CityId)?.parentRegionId;
		if (region == null || !rec.regionalData.TryGetValue(region, out var market) || !RepeatOrderDemand(market)) return;
		lot.RepeatOrderQueued = true;
		QueueRepeatOrder(stop, recordId, SuggestedPlacement(stop, recordId), week, lot.ConsignmentTerms);
	}

	private void CheckOneStopReorders(int week) {
		var latest = oneStopCartonSales.AsEnumerable().Reverse().GroupBy(s => (s.StopId, s.RecordId)).Select(g => g.First());
		foreach (var carton in latest) {
			if (carton.RepeatOrderQueued || carton.SoldWeek >= week || carton.ExpiresWeek < week || carton.Returned > 0 || carton.Quantity < 50 ||
				CallOnTheWay(carton.StopId, carton.RecordId) || IsMasterOut(carton.RecordId)) continue;
			var stop = GetStop(carton.StopId);
			var rec = FindReleasedRecord(carton.RecordId);
			string region = DistanceModel.GetCityById(stop?.CityId)?.parentRegionId;
			if (stop?.OneStopTrusted != true || rec == null || region == null || !rec.regionalData.TryGetValue(region, out var market) ||
				!RepeatOrderDemand(market) || market.unitsSoldThisWeek < carton.Quantity) continue;
			carton.RepeatOrderQueued = true;
			QueueRepeatOrder(stop, carton.RecordId, Math.Max(OneStopCartonDefaultQty, carton.Quantity), week, consignment: false);
		}
	}

	private void QueueRepeatOrder(PlayerStop stop, string recordId, int quantity, int week, bool consignment) {
		int day = SceneDay + 1;
		while (LocalSceneRoomService.Date(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
			pendingRings.Count(r => r.RepeatOrder && r.Day == day) >= 6) day++;
		bool morning = stop.Kind != StopKind.Shop || LocalSceneRoomService.Date(day).DayOfWeek == DayOfWeek.Monday;
		string key = $"{BandLife.WorldSeed}|{Label.labelId}|{stop.StopId}|{recordId}|{day}|reorder";
		int first = (morning ? 9 * 60 + 15 : 13 * 60) + (int)(StableUnit(key + "|first") * 120);
		int second = (morning ? 13 * 60 : 15 * 60) + (int)(StableUnit(key + "|second") * 105);
		pendingRings.Add(new() { Kind = RingKind.Account, StopId = stop.StopId, RecordId = recordId, Qty = quantity,
			Reason = InboundCallReason.SoldOut, Week = week, Consignment = consignment, RepeatOrder = true,
			Day = day, Tries = new() { first, second } });
	}

	private void RestockedBeforeRepeatRing(PlayerStop stop, string recordId, ConsignmentLot lot) {
		lot.RepeatOrderQueued = false;
		pendingRings.RemoveAll(r => r.RepeatOrder && IsAccountRing(r, stop.StopId, recordId));
	}

	internal void QueueKnownReorderForChecks(PlayerStop stop, RecordRuntimeData rec, ConsignmentLot lot) =>
		QueueKnownReorder(stop, rec, lot, ChartManager.Instance.GetCurrentChartWeek());
}
