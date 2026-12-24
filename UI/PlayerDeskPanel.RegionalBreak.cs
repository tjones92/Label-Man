using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private string mailingRecordId, mailingRegionId;

	internal void OpenFirstReleasePhones(string recordId = null) {
		rolodexRole = RolodexRole.Deejay;
		rolodexPitchRecordId = recordId;
		OpenRolodex();
	}

	internal void OpenFirstReleaseMailing(string recordId) {
		distributionPage = DistributionPage.Promotion;
		mailingRecordId = recordId;
		sectionOpen["mailing"] = true;
		OpenAtTab("DISTRIBUTION");
		var heading = mailingHeading;
		var scroll = contentScroll;
		GetTree().CreateTimer(0.03).Timeout += () => {
			if (IsInstanceValid(heading) && !heading.IsQueuedForDeletion()) scroll.EnsureControlVisible(heading);
		};
	}

	private void DrawReleaseRadioLinks(PlayerDesk desk, string recordId) {
		if (!desk.AtHome || desk.IsMasterOut(recordId)) return;
		var actions = new HFlowContainer();
		var phones = Btn("WORK THE PHONES");
		phones.Pressed += () => OpenFirstReleasePhones(recordId);
		actions.AddChild(phones);
		var mail = Btn("MAIL PROMO COPIES");
		mail.Disabled = (desk.StockFor(recordId)?.PromoRemaining ?? 0) == 0;
		if (mail.Disabled) mail.TooltipText = "No promo copies of this single on hand.";
		mail.Pressed += () => OpenFirstReleaseMailing(recordId);
		actions.AddChild(mail);
		content.AddChild(actions);
	}

	private Button mailingHeading;

	/// <summary>The single the player means to play the wholesale houses; null = the best case for each market.</summary>
	private string linePitchSingle;

	private static string RegionalTractionProgress(PlayerDesk desk, string regionId) {
		int weeks = desk.ReleasedRecords
			.Select(record => record.regionalData.GetValueOrDefault(regionId)?.tractionWeeks ?? 0)
			.DefaultIfEmpty().Max();
		return $"local traction {System.Math.Min(weeks, WholesaleSpreadGate.SustainedTractionWeeks)}/{WholesaleSpreadGate.SustainedTractionWeeks} qualifying weeks for direct wholesale proof";
	}

	private void DrawRegionalChoices(PlayerDesk desk, string recordId) {
		if (ChartManager.Instance?.GetRecordRuntimeData(recordId) is { } record) {
			int week = ChartManager.Instance.GetCurrentChartWeek();
			var regions = new List<string>();
			foreach (var (regionId, data) in record.regionalData.Where(pair => pair.Value != null).OrderByDescending(pair => pair.Value.breakoutScore)) {
				int trunk = desk.SettledRegionalTrunkUnits(recordId, regionId, week, true);
				if (trunk == 0 && data.tractionWeeks == 0) continue;

				var region = ChartManager.Instance.GetRegionById(regionId);
				string proof = WholesaleSpreadGate.Enabled
					? $" · {System.Math.Min(data.tractionWeeks, WholesaleSpreadGate.SustainedTractionWeeks)}/{WholesaleSpreadGate.SustainedTractionWeeks} qualifying weeks for direct wholesale proof" : "";
				regions.Add($"{region?.regionName ?? regionId} · {trunk:N0} counted trunk copies in the last issue{proof}");
			}
			if (regions.Count > 0) {
				Heading("REGIONAL SALES", "Shelf counts show stock available to sell. Counter Sales uses settled trunk sales. Regional breakout also draws on sustained demand, radio and jukebox play.");
				foreach (string region in regions) Body(region);
			}
		}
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
			terms.Pressed += () => ShowBooks(BookPage.Publishing);
			content.AddChild(terms);
		}
		if (hasDistribution) {
			Body($"{desk.PendingDistributionOfferDistributorName ?? distribution.distributorId} · " +
				$"{distribution.marginSkim:P0} share · {distribution.termWeeks:N0} weeks · " +
				(distribution.ownsMasters ? "distributor keeps the masters when it ends" : "you retain the masters"));
			DrawDistributionSalesEvidence(desk, distribution, recordId);
			Body($"If signed, {Money(distribution.advance)} advance · {CashAndBills(desk, distribution.advance)}.{AdvanceRecoupment(distribution)}");
			var terms = Btn("REVIEW P&D OFFER");
			terms.Pressed += () => { distributionPage = DistributionPage.Deals; sectionOpen["pnd"] = true; OpenAtTab("DISTRIBUTION"); };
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
			? " The advance comes by check, and the distributor recoups it from sales." : "";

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
			Body($"{rights}. {Money(immediate)} by check on signing{(stock > 0f ? $" including {Money(stock)} for stock" : "")}. " +
				(block ?? $"{CashAndBills(desk, immediate, desk.OfferCheckCounts(offer.BuyerLabelId))}."));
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

	/// <param name="counts">The day the bank counts it, when it is a check.</param>
	private static string CashAndBills(PlayerDesk desk, float cashChange, GameDate? counts = null) {
		float cash = desk.Label.cashReserves + cashChange;
		var bill = desk.NextSolvencyCheck(cash);
		if (counts is { } day && day > TimeManager.Instance.CurrentDate) {
			bool late = day > bill.Date;
			if (late) bill = desk.NextSolvencyCheck(desk.Label.cashReserves);
			return $"{Money(cash)} cash once the check counts, about {day.ToShortString()} · {Money(bill.CashAfter)} at the {bill.Date.ToShortString()} bank check{(late ? ", before it counts," : "")} on today’s forecast";
		}
		return $"{Money(cash)} cash immediately · {Money(bill.CashAfter)} at the {bill.Date.ToShortString()} bank check on today’s forecast";
	}
}
