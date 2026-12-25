using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The new paper a distributor sends when an agreement is running out. Unsigned by <see cref="LastDay"/>, the deal ends.</summary>
public sealed record DistributionPaper {
	public string DistributorId { get; set; }
	public float MarginSkim { get; set; }
	public float ReachGranted { get; set; }
	public int TermWeeks { get; set; }
	public int LastDay { get; set; }
	/// <summary>No new terms: the label has grown past this kind of agreement.</summary>
	public bool Outgrown { get; set; }
	public bool Asked { get; set; }
	public bool Signed { get; set; }
	/// <summary>What they would pay for the whole label, or 0.</summary>
	public float BuyOut { get; set; }
}

/// <summary>What a distributor has taken in for the label since its last monthly statement.</summary>
public sealed record DistributorAccount {
	public string DistributorId { get; set; }
	public float Units { get; set; }
	/// <summary>What the sales came to after the distributor's fee.</summary>
	public float Sales { get; set; }
	public float Fee { get; set; }
	/// <summary>Kept against the advance.</summary>
	public float Withheld { get; set; }
	/// <summary>The part of <see cref="Sales"/> the label owes on in royalties: cash when it comes, but not income.</summary>
	public float Royalties { get; set; }
	public float Due => Math.Max(0f, Sales - Withheld);
}

// ============================================================================================
// THE DISTRIBUTOR'S PAPER AND MONEY (SimTools/PeriodPaperworkDirective.md step 3).
//
// Four weeks before the term ends the distributor writes with new terms, by the rules an AI label's deal renews on. Nothing
// renews by silence. From 1966 the letter can also offer to buy the label; only the player's signature sells it.
// Money the distributor takes in is held on an account and paid by check on the 1st, with a statement.
//
// Player only; every draw is keyed. The notice, the monthly statement, the odds of getting the old terms and the price of
// the label are authored.
// ============================================================================================
public partial class PlayerDesk {
	public const int RenewalNoticeWeeks = 4, DistributorCallMinutes = 10, RenewalPaperMinutes = 15;
	private const string DistributionItem = "distribution-agreement";
	private const float OldTermsChance = .35f, BuyOutShare = .9f, SmallestBuyOut = 1000f;

	/// <summary>The new paper, once its letter has been opened.</summary>
	public DistributionPaper RenewalPaper => Office.RenewalPaper is { } paper && Label?.activeDeal?.distributorId == paper.DistributorId &&
		!Sealed(paper.DistributorId, DistributionItem) ? paper : null;
	private AILabel DistributorOf(string id) => CompetitorManager.Instance?.GetLabel(id);
	private string DistributorName(string id) => DistributorOf(id)?.labelName ?? "The distributor";

	/// <summary>The new terms are worse than the ones in force.</summary>
	public bool RenewalIsHarder => RenewalPaper is { Outgrown: false } paper && Label.activeDeal is { } deal &&
		(paper.MarginSkim > deal.marginSkim + .0001f || paper.ReachGranted < deal.reachGranted - .0001f);

	private void DistributionPapersAtDawn(GameDate date) {
		if (Label == null || IsGameOver) return;
		var deal = Label.activeDeal;
		if (Office.RenewalPaper != null && Office.RenewalPaper.DistributorId != deal?.distributorId) {
			// The distributor went under with the paper still out.
			Office.Letters.RemoveAll(l => l.Item == DistributionItem);
			Office.RenewalPaper = null;
		}
		if (deal == null) return;
		int today = LocalSceneRoomService.Day(date), week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (Office.RenewalPaper is { } paper) { if (today > paper.LastDay) EndDistributionTerm(paper); }
		else if (deal.signedWeek + deal.termWeeks - week <= RenewalNoticeWeeks) WriteRenewalPaper(deal, date, today);
	}

	private void WriteRenewalPaper(DistributionDeal deal, GameDate date, int today) {
		var firm = DistributorOf(deal.distributorId);
		if (firm is not { IsActive: true }) return;
		var terms = CompetitorManager.Instance.PlayerRenewalTerms(Label);
		string key = $"{BandLife.WorldSeed}|renewal|{firm.labelId}|{deal.signedWeek}|";
		var paper = new DistributionPaper { DistributorId = firm.labelId, MarginSkim = terms.Skim, ReachGranted = terms.Reach, TermWeeks = deal.termWeeks,
			LastDay = today + RenewalNoticeWeeks * 7, Outgrown = terms.Outgrown };
		if (terms.Leaning && CompetitorManager.Instance.WouldBuyPlayerLabel(Label, firm, date.year, MixedUnit(key + "buyout"))) {
			float price = MathF.Floor(Math.Min(FloriaValuation().Value * BuyOutShare, CompetitorManager.Instance.AvailableDistributionFunding(firm)) / 100f) * 100f;
			if (price >= SmallestBuyOut && price > LienPayoff(date)) paper.BuyOut = price;
		}
		Office.RenewalPaper = paper;

		string last = LocalSceneRoomService.Date(paper.LastDay).ToHeadlineString();
		var body = new List<string>();
		if (paper.Outgrown) {
			body.Add($"Our agreement with you ends {last}. You do more business now than this kind of agreement was drawn up for, and we will not be sending new paper.");
			body.Add("We have been glad to carry the line.");
		} else {
			body.Add($"Our agreement with you ends {last}. We would like to go on for another {paper.TermWeeks} weeks, and the new paper is enclosed.");
			body.Add(paper.MarginSkim > deal.marginSkim + .0001f || paper.ReachGranted < deal.reachGranted - .0001f
				? $"Most of your business now goes through our branches, and the cost of that is ours. {RenewalTermsText(deal, paper)}"
				: $"The terms stand as they are: our share is {deal.marginSkim:P0}.");
			body.Add($"We need it back, signed, by {last}. Without it the agreement ends that day.");
			if (paper.BuyOut > 0f) body.Add($"There is another way to do this. We would buy the label from you for ${paper.BuyOut:N0}: the name, the masters and the contracts. That stands until the same day.");
		}
		if (deal.ownsMasters)
			body.Add("The masters clause stands. The records we have carried under the agreement are ours when it ends" + (paper.Outgrown ? "." : ", whenever that is."));
		if (deal.unrecoupedAdvance > .5f && DistributionAdvanceRecoupment.Enabled)
			body.Add($"${deal.unrecoupedAdvance:N0} of our advance is not yet earned back. If we part, we will look to you for what you can pay of it.");
		Office.Letters.Add(new() { From = firm.labelName, LabelId = firm.labelId, Item = DistributionItem, Department = "Sales & Distribution", Body = body,
			ArrivesDay = MailDay(today, MailTransit(firm.homeCityId, key)),
			Text = paper.Outgrown ? $"says the distribution agreement ends {last} and won't be renewed."
				: $"has new paper for the distribution agreement: {paper.MarginSkim:P0} to them, {paper.TermWeeks} weeks{(paper.BuyOut > 0f ? $", or ${paper.BuyOut:N0} for the whole label" : "")}. It has to be signed by {last}." });
	}

	/// <summary>What changes on the new paper, in the distributor's words.</summary>
	private static string RenewalTermsText(DistributionDeal deal, DistributionPaper paper) {
		var parts = new List<string>();
		if (paper.MarginSkim > deal.marginSkim + .0001f) parts.Add($"our share goes from {deal.marginSkim:P0} to {paper.MarginSkim:P0}");
		if (paper.ReachGranted < deal.reachGranted - .0001f) parts.Add($"we will put your records in about {1f - paper.ReachGranted / deal.reachGranted:P0} fewer shops");
		string text = string.Join(", and ", parts);
		return text.Length == 0 ? "" : $"{char.ToUpperInvariant(text[0])}{text[1..]}.";
	}

	public bool SignRenewal(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (RenewalPaper is not { Outgrown: false } paper) { message = "There is no new paper to sign."; return false; }
		if (paper.Signed) { message = "It's already signed and in the mail."; return false; }
		if (!DeskSpendMinutes(RenewalPaperMinutes)) { message = "Not enough time left today."; return false; }
		paper.Signed = true;
		message = $"Signed {DistributorName(paper.DistributorId)}'s new paper: {paper.MarginSkim:P0} to them, {paper.TermWeeks} weeks from {LocalSceneRoomService.Date(paper.LastDay).ToHeadlineString()}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public string DistributorCallBlocked() {
		if (RenewalPaper is not { Signed: false } paper || !RenewalIsHarder) return "There is nothing to ask for.";
		if (paper.Asked) return "You asked once. That was the answer.";
		if (IsGameOver || !AtOfficeDesk) return "Call from your label's office.";
		if (!TradeDay(SceneDay) || NowMinute < 9 * 60 || NowMinute + DistributorCallMinutes > 17 * 60)
			return "They pick up Monday to Friday, 9 AM to 5 PM." + PeriodHolidays.ClosedNote(TimeManager.Instance.CurrentDate, bank: false);
		if (AvailableOutgoingLine() == 0) return "The line is in use.";
		return TimeManager.Instance.CanAffordMinutes(DistributorCallMinutes) ? null : "Not enough time left today.";
	}
	public float DistributorCallToll => RenewalPaper is { } paper && DistributorOf(paper.DistributorId) is { } distributor
		? OfficeTollTo(distributor.homeCityId, DistributorCallMinutes) : OfficeFarToll(DistributorCallMinutes);

	/// <summary>One call to ask for the terms in force. A Top 40 record in the last year is reason enough for them.</summary>
	public bool AskForOldTerms(out string message) {
		message = DistributorCallBlocked();
		if (message != null) return false;
		var paper = RenewalPaper; var deal = Label.activeDeal;
		float toll = DistributorCallToll;
		int day = SceneDay;
		if (!TakeOfficePhoneTime(DistributorCallMinutes)) { message = "The call needs a free line and ten minutes."; return false; }
		if (toll > 0f) Office.Tolls.Add(new(DistributorName(paper.DistributorId), null, "Owner", day, DistributorCallMinutes, toll));
		paper.Asked = true;
		bool hit = CompetitorManager.Instance.LabelHasRecentTop40(Label);
		string said;
		if (hit || MixedUnit($"{BandLife.WorldSeed}|renewal|{paper.DistributorId}|{deal.signedWeek}|old-terms") < OldTermsChance) {
			paper.MarginSkim = deal.marginSkim;
			paper.ReachGranted = deal.reachGranted;
			said = hit ? "You've had one on the charts. All right, the old terms. Write them in and sign it." : "All right, the old terms. Write them in and sign it.";
		} else said = "That's the paper we can offer. It's yours to sign or not.";
		message = $"{DistributorName(paper.DistributorId)}: \"{said}\"";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void EndDistributionTerm(DistributionPaper paper) {
		string name = DistributorName(paper.DistributorId);
		float before = Label.cashReserves;
		var ended = Label.activeDeal;
		Office.RenewalPaper = null;
		CompetitorManager.Instance.FinishPlayerDistributionTerm(Label, paper.Signed ? paper : null);
		if (paper.Signed) { Note($"The new agreement with {name} starts: {paper.MarginSkim:P0} to them, {paper.TermWeeks} weeks."); return; }
		Office.Letters.RemoveAll(l => l.Item == DistributionItem);
		float repaid = before - Label.cashReserves;
		Note($"The distribution agreement with {name} has run out. They no longer carry your records." +
			(repaid > .5f ? $" ${repaid:N0} went back to them on the advance." : ""));
		HandOverPledgedMasters(ended);
		FlagSkipStop("Your distribution agreement ran out", EventType.Reminder);
	}

	// ---- selling the label to them ------------------------------------------------------------------------

	private float LienPayoff(GameDate date) => lien == null || lien.Ending != null ? 0f : R2(lien.Outstanding + lien.InterestDueBy(date));
	/// <summary>What you would walk away with after any lien is paid.</summary>
	public float BuyOutProceeds => RenewalPaper is { BuyOut: > 0f } paper ? R2(Math.Max(0f, paper.BuyOut - LienPayoff(TimeManager.Instance.CurrentDate))) : 0f;

	/// <summary>Sign the label over. This ends the run, as a sale through the lien does.</summary>
	public bool SellLabelToDistributor(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (IrsTaxLienActive) { message = $"A federal tax lien (NFTL) blocks selling the label until ${TaxesTotalOwed:N2} is paid to the IRS."; return false; }
		if (PartnerDeadlockActive) { message = "A partner deadlock blocks selling the label until resolved under STAFF → LEGAL."; return false; }
		if (RenewalPaper is not { BuyOut: > 0f, Signed: false } paper) { message = "Nobody has offered to buy the label."; return false; }
		var buyer = DistributorOf(paper.DistributorId);
		var date = TimeManager.Instance.CurrentDate;
		if (buyer is not { IsActive: true } || CompetitorManager.Instance.AvailableDistributionFunding(buyer) < paper.BuyOut || paper.BuyOut < LienPayoff(date)) {
			paper.BuyOut = 0f;
			message = $"{DistributorName(paper.DistributorId)} can't go through with it. The offer to buy is off.";
			Note(message);
			Changed?.Invoke();
			return false;
		}
		float price = paper.BuyOut, proceeds = BuyOutProceeds;
		bool lienPaid = LienPayoff(date) > 0f;
		CompetitorManager.Instance.RecordPlayerBuyOut(Label, buyer);
		TransferLabelTo(buyer, price, date);
		if (lienPaid) lien.Ending = "SoldToMajor";
		Office.RenewalPaper = null;
		GameOverTitle = buyer.tier == LabelTier.Major ? "SOLD TO A MAJOR" : "SOLD";
		message = $"{buyer.labelName} bought the label for ${price:N0}. {(lienPaid ? "The lien is settled out of it. " : "")}You walk away with ${proceeds:N0}, and {Label.labelName} goes on as its subsidiary.";
		GameOver(message, bankrupt: false);
		return true;
	}

	// ---- the monthly account ------------------------------------------------------------------------------

	/// <summary>Money a distributor is holding for you until its next statement.</summary>
	public float DistributorAccountDue => Office.DistributorAccounts.Sum(a => a.Due);
	public IEnumerable<(string Name, float Due)> DistributorAccountsDue => Office.DistributorAccounts.Where(a => a.Due >= .01f).Select(a => (DistributorName(a.DistributorId), a.Due));
	private static GameDate NextStatementDay(GameDate today) => today.month == 12 ? new GameDate(today.year + 1, 1, 1) : new GameDate(today.year, today.month + 1, 1);

	/// <summary>A week's sales through the distributor. The settlement leaves this money out of the bank.</summary>
	internal void HoldDistributorWeek(string distributorId, float units, float sales, float fee, float withheld, float royalties) {
		var account = Office.DistributorAccounts.FirstOrDefault(a => a.DistributorId == distributorId);
		if (account == null) Office.DistributorAccounts.Add(account = new() { DistributorId = distributorId });
		account.Units += units; account.Sales += sales; account.Fee += fee; account.Withheld += withheld; account.Royalties += royalties;
		Office.DistributorHeldThisWeek += sales;
	}

	private void MailDistributorStatements() {
		foreach (var account in Office.DistributorAccounts.ToList()) {
			Office.DistributorAccounts.Remove(account);
			if (account.Sales < .01f && account.Fee < .01f) continue;
			var firm = DistributorOf(account.DistributorId);
			string name = DistributorName(account.DistributorId);
			float due = MathF.Round(account.Due, 2);
			var check = due < .01f ? null : PayByCheck(account.DistributorId, name, firm?.homeCityId, due, "records, month's account", notIncome: Math.Min(account.Royalties, due));
			string sent = check == null ? "Nothing is due to you this month." : $"Our check for ${due:N2} comes in the same post.";
			Office.Letters.Add(new() { From = name, LabelId = account.DistributorId, Department = "Accounting",
				ArrivesDay = check?.ArrivesDay ?? MailDay(SceneDay, MailTransit(firm?.homeCityId, $"{BandLife.WorldSeed}|account|{account.DistributorId}|{SceneDay}|")),
				Body = new() { "Our statement of your account for the month follows.",
					$"Copies sold: {account.Units:N0}\nSales: ${account.Sales + account.Fee:N2}\nOur share: ${account.Fee:N2}" +
						(account.Withheld > 0f ? $"\nHeld against the advance: ${account.Withheld:N2}" : "") + $"\nDue to you: ${due:N2}", sent },
				Text = $"with the month's account: {account.Units:N0} copies, ${account.Fee:N2} to them" +
					(account.Withheld > 0f ? $", ${account.Withheld:N2} held against the advance" : "") + $", ${due:N2} due to you." });
		}
	}

	/// <summary>The advance on signing: a check across the desk in their town, otherwise in the mail. A loan, not income.</summary>
	internal void MailDistributionAdvance(AILabel distributor, float advance) {
		if (advance >= .01f) PayByCheck(distributor.labelId, distributor.labelName, distributor.homeCityId, advance, "advance, distribution agreement",
			handed: CurrentCityId == distributor.homeCityId, notIncome: advance);
	}
}
