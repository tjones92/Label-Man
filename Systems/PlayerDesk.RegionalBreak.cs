using System;
using System.Collections.Generic;
using System.Linq;

public partial class PlayerDesk {
	private void PutDistributionOfferOnDesk(DistributionDeal offer) {
		if (offer != null) {
			offer.offerSalesEvidence = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (string recordId in offer.coveredRecordIds) {
				if (RegionalSalesEvidence(recordId) is { } evidence) offer.offerSalesEvidence.Add(recordId, evidence);
			}
		}
		pendingDistributionOffer = offer;
	}

	internal string OneStopReferral(string stopId) {
		var stop = GetStop(stopId);
		return stop == null ? null : $"{RolodexDirectory.DealerName(stop)} at {stop.DisplayName}";
	}

	internal static string OneStopCartonTerms(PlayerStop stop) =>
		$"${ChannelPrice(StopKind.OneStop):F2} per copy before royalties. " +
		(stop.OneStopTrusted ? $"Payment due in {OneStopPaymentTermWeeks} weeks." : "Cash on delivery.") +
		$" Up to {OneStopReturnAllowance(stop.StopId):P0} can come back within {OneStopReturnWindowWeeks} weeks.";

	internal string RegionalSalesEvidence(string recordId) {
		var record = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (record?.regionalData == null) return null;
		var markets = record.regionalData.Where(pair => pair.Value != null && (pair.Value.unitsSoldTotal > 0
				|| pair.Value.breakoutStage >= RegionalBreakoutStage.RegionalBreakout))
			.OrderByDescending(pair => pair.Value.breakoutStage)
			.ThenByDescending(pair => pair.Value.unitsSoldTotal).ThenBy(pair => pair.Key, StringComparer.Ordinal)
			.Take(2)
			.Select(pair => {
				string name = ChartManager.Instance?.GetRegionById(pair.Key)?.regionName ?? pair.Key;
				string breakout = pair.Value.breakoutStage >= RegionalBreakoutStage.RegionalBreakout ? ", regional breakout" : "";
				return $"{name} ({pair.Value.unitsSoldTotal:N0} sold, {pair.Value.unitsSoldThisWeek:N0} in the latest week{breakout})";
			}).ToList();
		return markets.Count == 0 ? null : string.Join(" · ", markets);
	}
}
