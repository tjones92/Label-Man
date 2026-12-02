using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private void DrawRegionalChoices(PlayerDesk desk, string recordId) {
		var masters = desk.MasterOffers.Where(offer => offer.RecordId == recordId).ToList();
		var distribution = desk.PendingDistributionOffer;
		bool hasDistribution = distribution?.CoversRecord(recordId) == true;
		if (masters.Count == 0 && !hasDistribution) return;
		Heading("OFFERS ON THIS RECORD");
		foreach (var offer in masters) {
			DrawMasterSalesEvidence(desk, offer);
			Body($"{offer.BuyerName} · open through {LocalSceneRoomService.Date(offer.ExpiresDay).ToShortString()}");
			DrawMasterCashChoices(desk, offer);
		}
		if (masters.Count > 0) {
			var terms = Btn("REVIEW MASTER CONTRACTS");
			terms.Pressed += () => OpenAtTab("FINANCES");
			content.AddChild(terms);
		}
		if (hasDistribution) {
			Body($"{desk.PendingDistributionOfferDistributorName ?? distribution.distributorId} · " +
				$"{distribution.marginSkim:P0} share · {distribution.termWeeks:N0} weeks · " +
				(distribution.ownsMasters ? "distributor takes the masters" : "you retain the masters"));
			DrawDistributionSalesEvidence(desk, distribution, recordId);
			Body($"If signed, {Money(distribution.advance)} advance · {CashAndBills(desk, distribution.advance)}.{AdvanceRecoupment(distribution)}");
			var terms = Btn("REVIEW P&D OFFER");
			terms.Pressed += () => OpenAtTab("DISTRIBUTION");
			content.AddChild(terms);
		}
	}

	private void DrawDistributionOfferEvidence(PlayerDesk desk, DistributionDeal offer) {
		foreach (string recordId in offer.coveredRecordIds.OrderBy(id => id, System.StringComparer.Ordinal)) {
			DrawDistributionSalesEvidence(desk, offer, recordId);
			DrawIndependentRunComparison(desk, recordId);
		}
		var territories = (offer.grantedRegions ?? System.Array.Empty<string>())
			.Select(id => ChartManager.Instance?.GetRegionById(id)?.regionName ?? id).ToList();
		if (territories.Count > 0) Body($"Distribution in {string.Join(", ", territories)}.");
		Body($"If signed, {CashAndBills(desk, offer.advance)}.{AdvanceRecoupment(offer)}");
	}

	private void DrawDistributionSalesEvidence(PlayerDesk desk, DistributionDeal offer, string recordId) {
		Body($"“{desk.TitleForRecord(recordId)}” earned the offer.");
		if (offer.offerSalesEvidence?.TryGetValue(recordId, out string evidence) == true)
			Body($"Sales when the distributor made the offer · {evidence}.");
		else if (desk.RegionalSalesEvidence(recordId) is { } current)
			Body($"Sales to date · {current}.");
	}

	private static string AdvanceRecoupment(DistributionDeal offer) =>
		offer.advance > 0f && DistributionAdvanceRecoupment.Enabled
			? " The distributor recoups the advance from sales." : "";

	private void DrawMasterSalesEvidence(PlayerDesk desk, MasterDealOffer offer) {
		if (offer.SalesEvidence is { Length: > 0 } evidence) Body($"Sales when {offer.BuyerName} made the offer · {evidence}.");
		else if (offer.Released && desk.RegionalSalesEvidence(offer.RecordId) is { } live) Body($"Sales to date · {live}.");
	}

	private void DrawMasterCashChoices(PlayerDesk desk, MasterDealOffer offer) {
		float stock = desk.MasterStockValue(offer.RecordId).Value;
		for (int i = 0; i < offer.Terms.Count; i++) {
			var term = offer.Terms[i];
			string rights = term.Kind switch {
				MasterDealKind.Lease => $"Lease · the master comes back after {term.TermWeeks:N0} weeks",
				MasterDealKind.Sale => "Sale · the buyer keeps the master",
				_ => "Sale with the act · the buyer keeps the master and signs the act"
			};
			float immediate = term.Advance + stock;
			string block = desk.MasterSignBlock(offer, i);
			Body($"{rights}. {Money(immediate)} on signing{(stock > 0f ? $" including {Money(stock)} for stock" : "")}. " +
				(block ?? $"{CashAndBills(desk, immediate)}."));
		}
	}

	private void DrawIndependentRunComparison(PlayerDesk desk, string recordId) {
		if (desk.IsMasterOut(recordId)) return;
		int quantity = desk.MinimumPressRun(recordId);
		float cost = desk.PlayerPressingQuote(quantity, desk.HasBeenPressed(recordId));
		string run = desk.HasBeenPressed(recordId) ? "repress" : "pressing";
		Body($"A minimum {run} of {quantity:N0} costs {Money(cost)}. {CashAndBills(desk, -cost)}. " +
			$"{desk.OpenCallDemand(recordId):N0} copies requested.");
	}

	private static string CashAndBills(PlayerDesk desk, float cashChange) {
		float cash = desk.Label.cashReserves + cashChange;
		var bill = desk.NextSolvencyCheck(cash);
		return $"{Money(cash)} cash immediately · {Money(bill.CashAfter)} at the {bill.Date.ToShortString()} bank check on today’s forecast";
	}
}
