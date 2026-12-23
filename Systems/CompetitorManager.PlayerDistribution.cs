using Godot;

// The player's side of a distribution deal: the same term-end rules as ResolveDistributionDeal, split into a letter with
// terms and an ending the player signs or doesn't. Consumes no shared random draws.
public partial class CompetitorManager {
	/// <summary>The terms an AI label in this position would renew on. Leaning: it depends on the distributor enough that the terms harden.</summary>
	internal (float Skim, float Reach, bool Leaning, bool Outgrown) PlayerRenewalTerms(AILabel client) {
		DistributionDeal deal = client.activeDeal;
		bool leaning = client.DistributionDependency >= dealDependencyHigh;
		return leaning ? (Mathf.Min(0.50f, deal.marginSkim + 0.05f), Mathf.Max(0.10f, deal.reachGranted * 0.93f), true, !CanSignDistributionDeal(client.tier))
			: (deal.marginSkim, deal.reachGranted, false, !CanSignDistributionDeal(client.tier));
	}

	/// <summary>Whether this distributor would have absorbed an AI label here. <paramref name="roll"/> stands in for its draw.</summary>
	internal bool WouldBuyPlayerLabel(AILabel client, AILabel distributor, int year, float roll) =>
		CanSignDistributionDeal(client.tier) && !WouldCreateCircularDeal(client, distributor) && CanConsolidate(client, distributor, year) && roll < consolidationAbsorbChance;

	/// <summary>The last day has passed. <paramref name="signed"/> is the new paper, or null when it never came back.</summary>
	internal void FinishPlayerDistributionTerm(AILabel client, DistributionPaper signed) {
		DistributionDeal deal = client.activeDeal;
		if (deal == null) return;
		AILabel distributor = GetLabel(deal.distributorId);
		float dependency = client.DistributionDependency;
		client.nationalReach = CalculateNationalReachAfterCompletedDeal(client.nationalReach,
			deal.reachGranted, completedDealNationalReachRetention, CompletedDealNationalReachCeiling);
		if (signed != null) {
			EmitDealEvent(client, distributor, deal, DealResolution.Renew, dependency);
			deal.marginSkim = signed.MarginSkim;
			deal.reachGranted = signed.ReachGranted;
			deal.termWeeks = signed.TermWeeks;
			deal.signedWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
			return;
		}
		DealResolution ending = CanSignDistributionDeal(client.tier) ? DealResolution.Exit : DealResolution.Graduated;
		client.ownedReach = Mathf.Min(1f, client.ownedReach + (deal.reachGranted * 0.50f));
		SettleEndedDistributionAdvance(client, deal, ending);
		EmitDealEvent(client, distributor, deal, ending, dependency);
		client.activeDeal = null;
	}

	/// <summary>The player signed the label over: count it with the decade's other absorptions.</summary>
	internal void RecordPlayerBuyOut(AILabel client, AILabel distributor) {
		consolidationAbsorptionsThisDecade++;
		if (client.activeDeal != null) EmitDealEvent(client, distributor, client.activeDeal, DealResolution.Absorb, client.DistributionDependency);
	}

	/// <summary>Takes the distributor's share of the player's week out of what reaches the bank. Returns the income held back.</summary>
	private float HoldPlayerDistributorWeek(AILabel label, float withheld, float weeklyRevenue) {
		var week = settlementPlayerCarried;
		// Wholesale houses' credit is spread over the whole week, so it can overlap a little: never hold more than is there.
		float sales = Mathf.Min(week.Sales, weeklyRevenue + settlementRoyaltyHeld);
		if (sales <= 0f) return 0f;
		withheld = Mathf.Min(withheld, sales);
		float royalties = Mathf.Min(week.Royalties, sales - withheld);
		PlayerDesk.Instance.HoldDistributorWeek(label.activeDeal.distributorId, week.Units, sales, week.Fee, withheld, royalties);
		// The withheld part has already left the bank and stays income, as before.
		LabelCompanyAccounts.ChangeCash(label, -royalties, LabelCashKind.Financing);
		return sales - withheld - royalties;
	}

	internal void SettleWeekForChecks(ChartManager.CompletedWeekSettlement settlement) => ProcessWeeklyRevenue(settlement);
	internal void MarkChartedForChecks(string labelId) => chartedLabelIds.Add(labelId);

	internal void BookPlayerReceipt(AILabel label, float income) {
		if (labelFinancials.TryGetValue(label.labelId, out var financials)) financials.lastMonthRevenue += income;
	}
}
