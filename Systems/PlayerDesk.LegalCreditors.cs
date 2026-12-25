using System;
using System.Collections.Generic;
using System.Linq;

public enum CreditorStage { None, Called, Running }
public sealed record CreditorClaim(string Payee, string What, float Amount);

/// <summary>The creditors' arrangement: everybody owed, what they've agreed to, and how it's going.</summary>
public sealed record CreditorsBook {
	public CreditorStage Stage { get; set; }
	public string Why { get; set; }
	public int CalledDay { get; set; }
	public int AnswerBy { get; set; }
	public List<CreditorClaim> Claims { get; set; } = new();
	public bool Asked { get; set; }
	public float Agreed { get; set; }
	public float Remaining { get; set; }
	public float Instalment { get; set; }
	public int DueDay { get; set; }
	public int Missed { get; set; }
	public float PaidSoFar { get; set; }
	public int EndedDay { get; set; }
	public int Times { get; set; }
}

// ============================================================================================
// THE CREDITORS (LegalDepartmentDesign.md §5.1 steps 3 and 4).
//
// A ruling or a lawyer's bill the label can't pay brings everybody it owes into one room instead of shutting the doors. They
// wait, or take less; suppliers want their money first; you still choose the records. While it runs the bank's month-end
// checks are paused. The end only comes when the money is gone and there isn't a master left to sell.
//
// Spending your way under with no lawyer after you is a separate thing, and keeps the rules it had.
// ============================================================================================
public partial class PlayerDesk {
	public const int CreditorAnswerDays = 10, FullTermMonths = 24, ShortTermMonths = 12;
	public const float LessOnTheDollar = .6f;
	private const int BadMonthsToClose = 3;

	private CreditorsBook Creditors => Legal.Creditors;
	public bool CreditorsActive => secretary?.Account?.Legal?.Creditors is { Stage: not CreditorStage.None };
	public float CreditorsOwed => Money(Creditors.Claims.Sum(c => c.Amount));

	/// <summary>Gathers what's owed: rulings, the plant, bills with a lawyer on them, and the overdraft. The acts' royalties
	/// stay theirs and are paid as before.</summary>
	private bool CallCreditors(string why) {
		if (Label == null || IsGameOver || CreditorsActive) return false;
		var claims = Legal.Debts.Select(d => new CreditorClaim(d.Payee, d.What, d.Remaining)).ToList();
		Legal.Debts.Clear();
		foreach (var bill in Legal.Matters.Where(m => Live(m) && !m.Yours && m.Kind == MatterKind.UnpaidBill).ToList()) {
			claims.Add(new(bill.Other, "An unpaid bill", bill.Demand));
			CloseMatter(bill, MatterOutcome.Settled, $"{bill.Other} will take their share with everybody else.");
		}
		if (plantCredit != null) { claims.Add(new("The pressing plant", "A run on credit", plantCredit.Amount)); plantCredit = null; }
		if (Label.cashReserves < 0f) {
			claims.Add(new("The bank", "The overdraft", Money(-Label.cashReserves)));
			LabelCompanyAccounts.ChangeCash(Label, -Label.cashReserves, LabelCashKind.Financing);
		}
		if (claims.Count == 0) return false;
		Legal.Creditors = new() { Stage = CreditorStage.Called, Why = why, CalledDay = SceneDay, AnswerBy = SceneDay + CreditorAnswerDays, Claims = claims, Times = Creditors.Times + 1, EndedDay = Creditors.EndedDay };
		monthsInTheRed = 0;
		string text = $"{why}, and now everybody you owe wants to sit in one room. It comes to ${CreditorsOwed:N2} between {Plural.Of(claims.Count, "creditor")}. " +
			$"They'd sooner wait than close you. Tell them by {DayText(Creditors.AnswerBy)} how you mean to pay: STAFF → LEGAL.";
		AddOfficePaper("Meeting of creditors", text);
		Note(text);
		FlagSkipStop("Your creditors want a meeting", EventType.Reminder);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Whether they'll take sixty cents on the dollar. They have to believe there's nothing better coming.</summary>
	public CheckRead CompositionRead() {
		var read = new CheckRead { Voice = ExecutiveVoice.Suit, Instinct = EffectiveInstinct(ExecutiveVoice.Suit), Difficulty = CheckDifficulty.Medium, Key = $"{BandLife.WorldSeed}|creditors|{Creditors.CalledDay}" };
		if (SomebodyReadsFirst) read.Modifiers.Add(("a lawyer is doing the talking", 2));
		if (ReleasedRecords.Any(r => r.currentPosition is > 0 and <= 40)) read.Modifiers.Add(("they can see a record of yours on the chart", -2));
		if (MastersAtStake(null).Count == 0) read.Modifiers.Add(("there's nothing to sell", 2));
		if (Creditors.Times > 1) read.Modifiers.Add(("they've sat in this room before", -3));
		return read;
	}

	/// <summary>Everything over two years, which they'll always take, or part of it over one, which they may not.</summary>
	public bool AnswerCreditors(bool inFull, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (Creditors.Stage != CreditorStage.Called) { message = "There's no meeting called."; return false; }
		if (!inFull && Creditors.Asked) { message = "They've said no to that."; return false; }
		if (!DeskSpendMinutes(60)) { message = "There isn't time today."; return false; }
		if (!inFull) {
			var read = CompositionRead();
			var (a, b) = CheckDice(read.Key);
			Creditors.Asked = true;
			if (!CheckPasses(a, b, read.Bonus, (int)read.Difficulty)) {
				message = $"They won't take less. They'll wait for all of it. They want to hear by {DayText(Creditors.AnswerBy)}.";
				Note(message);
				Changed?.Invoke();
				return true;
			}
		}
		message = StartArrangement(inFull);
		Changed?.Invoke();
		return true;
	}

	private string StartArrangement(bool inFull) {
		var c = Creditors;
		c.Stage = CreditorStage.Running;
		c.Agreed = c.Remaining = Money(CreditorsOwed * (inFull ? 1f : LessOnTheDollar));
		c.Instalment = Money((float)Math.Ceiling(c.Agreed / (inFull ? FullTermMonths : ShortTermMonths)));
		c.DueDay = SceneDay + InstalmentDays;
		string text = $"Your creditors have signed. ${c.Agreed:N2} over {(inFull ? FullTermMonths : ShortTermMonths)} months, ${c.Instalment:N2} a month from {DayText(c.DueDay)}. " +
			"Nobody gives you credit till it's done, and you still pick the records. Miss two payments running and they start taking masters.";
		AddOfficePaper("Creditors' arrangement", text);
		Note(text);
		return text;
	}

	public bool PayCreditors(bool all, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Creditors.Stage != CreditorStage.Running) { message = "There's no arrangement to pay."; return false; }
		float amount = Money(all ? Creditors.Remaining : Math.Min(Creditors.Remaining, Creditors.Instalment));
		if (Label.cashReserves < amount) { message = $"That's ${amount:N2} and you have ${Label.cashReserves:N2}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time today."; return false; }
		if (!all) Creditors.DueDay += InstalmentDays;
		PayArrangement(amount);
		message = CreditorsActive ? $"Paid the creditors ${amount:N2}. ${Creditors.Remaining:N2} to go." : "You're out from under. Nobody has a claim on you.";
		Changed?.Invoke();
		return true;
	}

	private void PayArrangement(float amount) {
		OfficeExpense(amount);
		Creditors.Missed = 0;
		CreditCreditors(amount);
	}

	private void CreditCreditors(float amount) {
		var c = Creditors;
		c.Remaining = Money(Math.Max(0f, c.Remaining - amount));
		c.PaidSoFar += amount;
		if (c.Remaining > 0f) return;
		c.Stage = CreditorStage.None;
		c.EndedDay = SceneDay;
		c.Claims = new();
		string text = $"The creditors are paid what they agreed to, ${c.Agreed:N2}. You're out from under, and the plant will talk about credit again.";
		AddOfficePaper("Arrangement completed", text);
		Note(text);
		FlagSkipStop("The creditors are paid off", EventType.Reminder);
	}

	private void CreditorsAtDawn() {
		if (!CreditorsActive) return;
		var c = Creditors;
		if (c.Stage == CreditorStage.Called) { if (SceneDay >= c.AnswerBy) StartArrangement(true); return; }
		// A ruling that comes in now joins the rest.
		foreach (var debt in Legal.Debts.ToList()) {
			c.Claims.Add(new(debt.Payee, debt.What, debt.Remaining));
			c.Agreed = Money(c.Agreed + debt.Remaining);
			c.Remaining = Money(c.Remaining + debt.Remaining);
			c.Instalment = Money(c.Instalment + (float)Math.Ceiling(debt.Remaining / FullTermMonths));
			Legal.Debts.Remove(debt);
			Note($"{debt.Payee}'s ${debt.Remaining:N2} goes in with the rest.");
		}
		if (SceneDay < c.DueDay) return;
		c.DueDay += InstalmentDays;
		float due = Money(Math.Min(c.Remaining, c.Instalment));
		if (Label.cashReserves >= due) { PayArrangement(due); if (CreditorsActive) Note($"${due:N2} went to the creditors. ${c.Remaining:N2} to go."); return; }
		c.Missed++;
		if (c.Missed == 1) {
			Note($"You missed the creditors' ${due:N2}. Miss the next one and they'll take a master.");
			FlagSkipStop("Missed the creditors' payment", EventType.Reminder);
			return;
		}
		if (MastersAtStake(null).FirstOrDefault() is { } id) {
			float worth = Math.Max(due, MasterWorth(id));
			string title = TitleForRecord(id);
			GiveUpMaster(id);
			c.Missed = 1;
			CreditCreditors(Math.Min(worth, c.Remaining));
			string text = $"The creditors have taken “{title}” against ${worth:N2} of what you owe.";
			AddOfficePaper("A master taken", text);
			Note(text);
			FlagSkipStop("The creditors took a master", EventType.Reminder);
			return;
		}
		if (c.Missed >= BadMonthsToClose) GameOver($"There's no money, no credit and nothing left to sell. The creditors have closed {Label.labelName}.");
		else Note($"You missed the creditors' ${due:N2} again, and there isn't a master left to take. One more and they'll close you.");
	}

	/// <summary>The month-end reckoning while the creditors are waiting. The bank doesn't close you; a master is sold to cover the
	/// hole. True when it has dealt with the month.</summary>
	private bool CreditorsCarryMonth() {
		if (!CreditorsActive) return false;
		if (Label.cashReserves >= 0f) { monthsInTheRed = 0; return true; }
		if (MastersAtStake(null).FirstOrDefault() is { } id) {
			float worth = MasterWorth(id);
			string title = TitleForRecord(id);
			GiveUpMaster(id);
			Label.cashReserves += worth;
			Label.monthlyRevenue += worth;
			Note($"The bills were ${-(Label.cashReserves - worth):N0} more than you had. “{title}” went for ${worth:N2} to meet them.");
			return true;
		}
		if (++monthsInTheRed >= BadMonthsToClose) GameOver($"{BadMonthsToClose} months of bills with no money, no credit and nothing left to sell. {Label.labelName} folds.");
		else Note($"The bills came to more than you had again (${Label.cashReserves:N0}), and there's nothing left to sell.");
		return true;
	}

	/// <summary>Where the bank would have closed you: if it's a ruling or a lawyer's bill that did it, the creditors meet instead.
	/// A label that has been through it inside three years doesn't get another.</summary>
	private bool CreditorsInstead() => (Legal.Debts.Count > 0 || Legal.Matters.Any(m => Live(m) && !m.Yours && m.Kind == MatterKind.UnpaidBill)) &&
		(Creditors.Times == 0 || SceneDay - Creditors.EndedDay > 3 * 365) && CallCreditors("You can't meet the month's bills");

	/// <summary>The plant wants its money and there isn't enough: the bill goes to a lawyer, not into the overdraft.</summary>
	private bool PlantBillUnpaid(float amount) {
		if (Label.cashReserves >= amount) return false;
		if (CreditorsActive) return false;
		string title = TitleForRecord(plantCredit.RecordId);
		FreezePlantVault(plantCredit.RecordId);
		OpenMatter(new LegalMatter { Kind = MatterKind.UnpaidBill, Other = "The pressing plant", RecordId = plantCredit.RecordId,
			Cause = $"The plant ran {PlantCreditQuantity:N0} of “{title}” on credit. ${amount:N2} came due and you had ${Math.Max(0f, Label.cashReserves):N2}. Metal fathers, mothers, and stampers are held in the plant vault.",
			Claim = $"Our invoice for ${amount:N2} for pressing “{title}” is past due. We extended these terms as a courtesy while holding metal parts in our vault. Unless we have your remittance we shall turn the account over for collection.",
			Principal = amount, Demand = amount, Exposure = amount * 1.25f + 100f, Strength = .95f }, "Credit Department");
		Note($"The plant's ${amount:N0} for “{title}” is due, and you haven't got it. They've written.");
		return true;
	}

	/// <summary>What the law has already dated, for the cash sheet: instalments on rulings, the creditors, and the retainer.</summary>
	private void AddLegalBills(List<CashLine> lines, int from, int to) {
		void Dated(string name, float left, float each, int due) {
			for (int day = Math.Max(due, from); left > .005f && each > .005f && day < to; day += InstalmentDays) {
				float pay = Math.Min(left, each);
				lines.Add(new(CashKind.Legal, name, pay, LocalSceneRoomService.Date(day)));
				left -= pay;
			}
		}
		foreach (var debt in Legal.Debts) Dated($"{debt.Payee}, by the month", debt.Remaining, debt.Instalment, debt.DueDay);
		if (Creditors.Stage == CreditorStage.Running) Dated("Your creditors", Creditors.Remaining, Creditors.Instalment, Creditors.DueDay);
		if (Legal.Retained) Dated("The attorney's retainer", float.MaxValue, RetainerFee, Legal.RetainerPaidThrough);
		AddTaxBills(lines, from, to);
	}

	private void CloseBillMatter(LegalMatter m) {
		ClosePlantVaultOnBill(m);
		if (m.Kind == MatterKind.UnpaidBill && m.Outcome is MatterOutcome.Lost or MatterOutcome.Default && Legal.Debts.FirstOrDefault(d => d.Matter == m.Number) is { } debt && debt.Remaining > Label.cashReserves)
			CallCreditors($"{m.Other} has a judgment against you");
	}
}
