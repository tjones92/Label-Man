using System;
using System.Linq;
using Godot;

public partial class PlayerDesk {
	private bool ShipRackCarton(DecisionCallSaveData call, out string message) {
		var stock = StockFor(call.RecordId);
		message = $"The buyer needs all {call.Quantity:N0} sellable copies at once.";
		if ((stock?.Remaining ?? 0) < call.Quantity) return false;
		if (FindReleasedRecord(call.RecordId) == null || IsMasterOut(call.RecordId) || DistanceModel.GetHubCityForRegion(call.ContactId) == null) {
			message = "That rack order can't ship now."; return false;
		}
		stock.Remaining -= call.Quantity;
		industryJobs.Add(new() { Kind = call.Kind, RecordId = call.RecordId, RegionId = call.ContactId, Day = SceneDay,
			Until = SceneDay + 14, Quantity = call.Quantity });
		message = $"Sent {call.Quantity:N0} copies on full return. The jobber pays {RackUnitPrice:C2} per copy sold and sends the rest back in two weeks.";
		return true;
	}

	private void ProcessIndustryJobs() {
		foreach (var job in industryJobs.ToList()) {
			switch (job.Kind) {
				case DecisionCallKind.RackJobber: ProcessRackCarton(job); break;
				case DecisionCallKind.CustomPressing when job.Until <= SceneDay:
					Note($"The plant shipped {job.Quantity:N0} custom copies for {job.RecordId.ToLowerInvariant()}.");
					industryJobs.Remove(job);
					break;
				case DecisionCallKind.BootlegAlert when job.Until > 0 && job.Until <= SceneDay:
					industryJobs.Remove(job);
					break;
			}
		}
		int year = TimeManager.Instance.CurrentDate.year;
		if (year is >= 1960 and <= 1963) TrackIndustryStockouts();
	}

	private void ProcessRackCarton(IndustryCallJob job) {
		var rec = FindReleasedRecord(job.RecordId);
		var city = DistanceModel.GetHubCityForRegion(job.RegionId);
		if (rec != null && city != null && SceneDay <= job.Until && !IsMasterOut(job.RecordId) &&
			rec.regionalData.TryGetValue(job.RegionId, out var market)) {
			int units = Math.Min(job.Quantity, Mathf.FloorToInt(market.unitsSoldThisWeek * .20f / 7f));
			if (units > 0) {
				BookSale(rec, units, new PlayerStop { Kind = StopKind.Shop, CityId = city.cityId }, cashNow: true, labelShare: 1f, unitPrice: RackUnitPrice);
				job.Quantity -= units;
			}
		}
		if (job.Quantity > 0 && SceneDay < job.Until && rec != null && city != null && !IsMasterOut(job.RecordId)) return;
		if (job.Quantity > 0 && StockFor(job.RecordId) is { } stock) {
			stock.Remaining += job.Quantity;
			Note($"The rack jobber returned {job.Quantity:N0} unsold copies of ‘{TitleForRecord(job.RecordId)}’.");
		}
		industryJobs.Remove(job);
	}

	private void TrackIndustryStockouts() {
		var stockouts = industryJobs.Where(j => j.Kind == DecisionCallKind.BootlegAlert && j.Until == 0).ToList();
		var stops = EnsureStops().Values.Where(s => s.Kind is StopKind.Shop or StopKind.OneStop && s.OnHand.Count > 0).ToArray();
		foreach (var rec in ReleasedRecords) {
			if (rec?.baseRecord is not { format: ReleaseFormat.Single } record || IsMasterOut(record.recordId) || (StockFor(record.recordId)?.Remaining ?? 0) > 0) continue;
			foreach (var market in rec.regionalData.Values.Where(m => m != null && m.unitsInStores <= 0 && m.unitsBackordered >= 100 && m.awareness >= .20f)) {
				if (!stops.Any(s => DistanceModel.GetCityById(s.CityId)?.parentRegionId == market.regionId && s.OnHand.ContainsKey(record.recordId)) ||
					stops.Any(s => DistanceModel.GetCityById(s.CityId)?.parentRegionId == market.regionId &&
						s.OnHand.TryGetValue(record.recordId, out var lot) && lot.Remaining > 0)) continue;
				var job = industryJobs.FirstOrDefault(j => j.Kind == DecisionCallKind.BootlegAlert && j.RecordId == record.recordId && j.RegionId == market.regionId);
				if (job == null) {
					industryJobs.Add(new() { Kind = DecisionCallKind.BootlegAlert, RecordId = record.recordId, RegionId = market.regionId, Day = SceneDay });
					continue;
				}
				stockouts.Remove(job);
				if (job.Until > 0 || SceneDay - job.Day < 8) continue;
				job.Day = SceneDay;
				job.Until = SceneDay + 21;
			}
		}
		foreach (var stale in stockouts) industryJobs.Remove(stale);
	}

	private float LegitimateRetailShare(string recordId, string cityId) {
		if (!industryJobs.Any(j => j.Kind == DecisionCallKind.BootlegAlert && j.Until > SceneDay && j.RecordId == recordId)) return 1f;
		return LegitimateMarketShare(recordId, DistanceModel.GetCityById(cityId)?.parentRegionId);
	}

	internal float LegitimateMarketShare(string recordId, string regionId) => industryJobs.Any(j =>
		j.Kind == DecisionCallKind.BootlegAlert && j.Until > SceneDay && j.RecordId == recordId && j.RegionId == regionId) ? .65f : 1f;

	public MasterDealOffer BootlegMasterOffer(DecisionCallSaveData call) => MasterOffers.FirstOrDefault(o =>
		o.RecordId == call.RecordId && o.Terms.Any(t => t.Kind == MasterDealKind.Sale));

	private bool AnswerBootlegAlert(DecisionCallSaveData call, DecisionCallChoice choice, out string message) {
		var job = industryJobs.FirstOrDefault(j => j.Kind == DecisionCallKind.BootlegAlert && j.RecordId == call.RecordId && j.RegionId == call.SubjectId && j.Until > SceneDay);
		message = "The dealer says the bogus copies are gone.";
		if (job == null) return false;
		if (choice == DecisionCallChoice.TakeMasterOffer) {
			var offer = BootlegMasterOffer(call);
			return offer != null && AcceptMasterOffer(offer.Id, offer.Terms.FindIndex(t => t.Kind == MasterDealKind.Sale), out message);
		}
		if (choice == DecisionCallChoice.ContactDistributors) {
			if (!PayDecisionCallCost(call.Cost, out message)) return false;
			DeskSpendMinutes(30);
			industryJobs.Remove(job);
			message = "Your distributors told their dealers to pull the counterfeits. Authorized stock has the shelves again.";
			return true;
		}
		var order = PressingOrderFor(call.RecordId);
		int minimum = MinimumPressRun(call.RecordId);
		float pressing = order == null ? PlayerPressingQuote(minimum, HasBeenPressed(call.RecordId)) : 0f;
		if (Label.cashReserves < pressing + call.Cost) {
			message = $"You need ${pressing + call.Cost:N0} to rush the run."; return false;
		}
		if (order == null && !OrderPressing(call.RecordId, minimum, 0, out message)) return false;
		order ??= PressingOrderFor(call.RecordId);
		if (!PayDecisionCallCost(call.Cost, out message)) return false;
		var earliest = TimeManager.Instance.CurrentDate.AddDays(2);
		if (order.PlatingComplete > earliest) earliest = order.PlatingComplete;
		var accelerated = order.Arrives.AddDays(-3);
		if (accelerated < earliest) accelerated = earliest;
		if (accelerated < order.Arrives) {
			order.Arrives = accelerated;
			if (order.QueueComplete > accelerated) order.QueueComplete = accelerated;
		}
		HearPlantDate(order);
		job.Until = Math.Min(job.Until, LocalSceneRoomService.Day(order.Arrives));
		message = $"The plant put the repress on the rush schedule. The new copies are due {order.Arrives.ToHeadlineString()}.";
		return true;
	}
}
