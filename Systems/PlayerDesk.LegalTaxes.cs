using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Player-side federal tax obligations: pre-June 22, 1965 manufacturer's excise tax (26 U.S.C. § 4141)
/// and withheld employee payroll taxes (Form 941). Diverting trust funds to press records triggers the 100% personal
/// officer penalty under IRC § 6672 (Gefen v. United States, 1968) and can place a federal tax lien (NFTL) that blocks
/// selling the label.</summary>
public sealed record TaxBook {
	public float ExciseOwed { get; set; }
	public float PayrollOwed { get; set; }
	public int DueDay { get; set; }
	public int LastBilledQuarter { get; set; }
	public int LastExciseWeek { get; set; }
	public int MissedQuarters { get; set; }
	public bool Diverted { get; set; }
	public float OfficerPenalty { get; set; }
	public bool PenaltyContested { get; set; }
	public bool LienFiled { get; set; }
}

public partial class PlayerDesk {
	/// <summary>Period 10% federal manufacturer's excise tax applied to the factory-price proxy (75% of dealer/wholesale
	/// receipts), matching <see cref="LabelCorporateModel.RecordExciseCost"/>.</summary>
	public const float ExciseFactoryProxy = 0.75f;
	public const float ExciseTaxRate = 0.10f;
	/// <summary>Approximate employee income + FICA share withheld on Form 941 payroll checks.</summary>
	public const float Form941WithholdingRate = 0.12f;
	public const int TaxGraceDays = 30;
	public const int TaxReminderDays = 7;
	public const float SteeleMinPrepay = 50f;

	public TaxBook Taxes => Legal.Taxes ??= new();
	public float TaxesCurrentOwed => Money(Taxes.ExciseOwed + Taxes.PayrollOwed);
	public float TaxesTotalOwed => Money(Taxes.ExciseOwed + Taxes.PayrollOwed + Taxes.OfficerPenalty);
	public bool IrsTaxLienActive => secretary?.Account?.Legal?.Taxes?.LienFiled == true;
	public bool TaxesOverdue => Taxes.DueDay > 0 && SceneDay > Taxes.DueDay && TaxesCurrentOwed >= 1f;

	/// <summary>Accrues the pre-repeal 10% federal excise tax on a week's player sales receipts (once per chart week).</summary>
	private void AccruePlayerExciseWeek(int week, float grossReceipts, GameDate date) {
		if (Label == null || week <= 0 || grossReceipts <= 0f || date >= ExciseRepealDate) return;
		if (Taxes.LastExciseWeek == week) return;
		Taxes.LastExciseWeek = week;
		float tax = Money(grossReceipts * ExciseFactoryProxy * ExciseTaxRate);
		if (tax < 0.01f) return;
		Taxes.ExciseOwed = Money(Taxes.ExciseOwed + tax);
	}

	/// <summary>Accrues Form 941 employee withholding whenever an office staff or crew payroll check is issued.</summary>
	private void AccruePayrollWithholding(float grossWages) {
		if (Label == null || grossWages <= 0f || secretary?.Account?.Legal == null) return;
		float withheld = Money(grossWages * Form941WithholdingRate);
		if (withheld < 0.01f) return;
		Taxes.PayrollOwed = Money(Taxes.PayrollOwed + withheld);
	}

	/// <summary>Daily check at dawn: bills quarterly federal taxes 30 days after close, warns a week ahead, and opens
	/// an IRS enforcement matter (IRC § 6672 personal penalty &amp; NFTL lien) if trust funds go unpaid.</summary>
	private void TaxesAtDawn() {
		if (Label == null) return;
		int prevQuarter = QuarterOf(SceneDay) - 1;
		if (SceneDay == QuarterEnd(prevQuarter) && TaxesCurrentOwed >= 1f && Taxes.LastBilledQuarter < prevQuarter) {
			Taxes.LastBilledQuarter = prevQuarter;
			Taxes.DueDay = SceneDay + TaxGraceDays;
			string parts = TaxesBreakdownText();
			string due = LocalSceneRoomService.Date(Taxes.DueDay).ToHeadlineString();
			AddOfficePaper($"Quarterly federal tax return · Q{prevQuarter % 4 + 1} {prevQuarter / 4}",
				$"{parts} comes to ${TaxesCurrentOwed:N2}, due {due}. Pay in full under STAFF → LEGAL. Diverting Form 941 payroll withholdings to pay pressing bills triggers personal officer liability (IRC § 6672).");
			Note($"Federal tax bill due {due}: ${TaxesCurrentOwed:N2} ({parts}).");
			FlagSkipStop($"Federal taxes due {due}", EventType.Reminder);
		}
		if (Taxes.DueDay <= 0 || TaxesTotalOwed < 1f) return;
		if (SceneDay == Taxes.DueDay - TaxReminderDays && TaxesCurrentOwed >= 1f) {
			string due = LocalSceneRoomService.Date(Taxes.DueDay).ToHeadlineString();
			Note($"${TaxesCurrentOwed:N2} in federal taxes falls due {due}.");
			FlagSkipStop($"Federal taxes due {due}", EventType.Reminder);
			return;
		}
		if (SceneDay <= Taxes.DueDay) return;
		Taxes.MissedQuarters++;
		Taxes.DueDay = SceneDay + TaxGraceDays;
		if (Taxes.PayrollOwed >= 1f && Taxes.OfficerPenalty < 1f) {
			Taxes.OfficerPenalty = Money(Taxes.PayrollOwed);
			Taxes.Diverted = true;
			Note($"IRC § 6672: The IRS proposed a 100% personal officer assessment of ${Taxes.OfficerPenalty:N2} for unpaid Form 941 payroll withholdings.");
		}
		if (Taxes.MissedQuarters >= 2 && !Taxes.LienFiled) {
			Taxes.LienFiled = true;
			string lienText = "The IRS filed a Notice of Federal Tax Lien (NFTL). Until satisfied, it blocks any buyout or sale of the label.";
			AddOfficePaper("Notice of Federal Tax Lien", lienText);
			Note(lienText);
			FlagSkipStop("Federal tax lien filed", EventType.Reminder);
		}
		if (!Legal.Matters.Any(m => Live(m) && m.Kind == MatterKind.IrsTax)) {
			float owed = TaxesTotalOwed;
			OpenMatter(new LegalMatter {
				Kind = MatterKind.IrsTax,
				Other = "Internal Revenue Service",
				Cause = $"{TaxesBreakdownText()} is past due ({Plural.Of(Taxes.MissedQuarters, "quarter")} delinquent)." +
					(Taxes.OfficerPenalty > 0f ? $" A 100% Trust Fund Recovery Penalty of ${Taxes.OfficerPenalty:N2} has been proposed under IRC § 6672." : "") +
					(Taxes.LienFiled ? " A federal tax lien (NFTL) is on file." : ""),
				Claim = Taxes.OfficerPenalty > 0f
					? $"Records indicate federal excise and Form 941 withheld employment taxes remain unpaid while other creditors were paid. Pursuant to 26 U.S.C. § 6672, you are personally liable for a penalty equal to 100% of the trust fund tax (${Taxes.OfficerPenalty:N2}) in addition to the unpaid balance."
					: $"Our records show unpaid federal manufacturer's excise tax (26 U.S.C. § 4141) of ${Taxes.ExciseOwed:N2}. Remittance is required immediately to avoid a Notice of Federal Tax Lien.",
				Principal = TaxesCurrentOwed,
				Demand = owed,
				Exposure = Money(owed * 1.25f + (Taxes.LienFiled ? 150f : 0f)),
				Strength = 0.96f
			}, "Collection Division");
		}
	}

	public string TaxesBreakdownText() {
		var parts = new List<string>();
		if (Taxes.ExciseOwed >= 0.01f) parts.Add($"excise ${Taxes.ExciseOwed:N2}");
		if (Taxes.PayrollOwed >= 0.01f) parts.Add($"Form 941 ${Taxes.PayrollOwed:N2}");
		if (Taxes.OfficerPenalty >= 0.01f) parts.Add($"§ 6672 penalty ${Taxes.OfficerPenalty:N2}");
		return parts.Count == 0 ? "nothing owing" : string.Join(" + ", parts);
	}

	public string PayTaxesBlock() => TaxesTotalOwed < 0.01f ? "Nothing is owed to the IRS."
		: Label.cashReserves < TaxesTotalOwed ? $"You owe ${TaxesTotalOwed:N2} and have ${Label.cashReserves:N2}." : null;

	public bool PayTaxes(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (PayTaxesBlock() is { } block) { message = block; return false; }
		if (!DeskSpendMinutes(10)) { message = "There isn't time to cut the check today."; return false; }
		float paid = TaxesTotalOwed;
		OfficeExpense(paid);
		Taxes.ExciseOwed = 0f;
		Taxes.PayrollOwed = 0f;
		Taxes.OfficerPenalty = 0f;
		Taxes.MissedQuarters = 0;
		Taxes.Diverted = false;
		Taxes.PenaltyContested = false;
		Taxes.DueDay = 0;
		bool hadLien = Taxes.LienFiled;
		Taxes.LienFiled = false;
		foreach (var m in Legal.Matters.Where(m => Live(m) && m.Kind == MatterKind.IrsTax).ToList()) {
			m.Paid += paid;
			CloseMatter(m, MatterOutcome.Paid, $"Paid the IRS ${paid:N2}.{(hadLien ? " The federal tax lien is released." : "")}");
		}
		message = $"Paid the IRS ${paid:N2}.{(hadLien ? " The federal tax lien is released." : "")}";
		AddOfficePaper("Federal taxes paid", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Deliberately holds back overdue federal taxes for another 30 days to cover pressing bills. Diverting Form 941
	/// withholding triggers personal IRC § 6672 liability.</summary>
	public bool FloatTaxes(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (TaxesCurrentOwed < 1f || Taxes.DueDay <= 0) { message = "No federal tax bill is waiting."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time today."; return false; }
		Taxes.Diverted = true;
		Taxes.DueDay = SceneDay + TaxGraceDays;
		if (Taxes.PayrollOwed >= 1f && Taxes.OfficerPenalty < 1f) {
			Taxes.OfficerPenalty = Money(Taxes.PayrollOwed);
			message = $"You held back ${TaxesCurrentOwed:N2} to keep pressing. Form 941 funds were diverted — the IRS assessed a ${Taxes.OfficerPenalty:N2} personal officer penalty (IRC § 6672). Next payment due {DayText(Taxes.DueDay)}.";
		} else {
			message = $"You pushed off ${TaxesCurrentOwed:N2} in federal taxes until {DayText(Taxes.DueDay)}. The IRS does not forget.";
		}
		AddOfficePaper("Taxes deferred", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Steele v. United States (8th Cir. 1960): prepay one employee's withheld share for a single quarter to
	/// contest an IRC § 6672 assessment in federal district court.</summary>
	public bool ContestTaxPenalty(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (Taxes.OfficerPenalty < 1f) { message = "There is no § 6672 penalty to contest."; return false; }
		if (Taxes.PenaltyContested) { message = "Your divisible-tax refund claim is already filed."; return false; }
		float prepay = Money(Math.Min(SteeleMinPrepay, Taxes.OfficerPenalty));
		if (Label.cashReserves < prepay) { message = $"You need ${prepay:N2} to prepay one employee's quarter."; return false; }
		if (!DeskSpendMinutes(45)) { message = "There isn't time today."; return false; }
		OfficeExpense(prepay);
		Taxes.PenaltyContested = true;
		Taxes.OfficerPenalty = Money(Math.Max(0f, Taxes.OfficerPenalty - prepay));
		float roll = MixedUnit($"{BandLife.WorldSeed}|steele|{Label.labelId}|{SceneDay}");
		float edge = 0.28f + 0.08f * EffectiveInstinct(ExecutiveVoice.Suit) + (OnRetainer || HouseCounsel != null ? 0.20f : 0f);
		if (roll < edge) {
			float cut = Money(Taxes.OfficerPenalty * 0.6f);
			Taxes.OfficerPenalty = Money(Taxes.OfficerPenalty - cut);
			message = $"Under Steele v. United States you prepaid ${prepay:N2} and won partial relief: the § 6672 penalty dropped by ${cut:N2} to ${Taxes.OfficerPenalty:N2}.";
		} else {
			message = $"Under Steele v. United States you prepaid ${prepay:N2}, but the district court let the remaining ${Taxes.OfficerPenalty:N2} § 6672 penalty stand.";
		}
		AddOfficePaper("Divisible-tax refund suit", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void CloseTaxMatter(LegalMatter m) {
		if (m.Kind != MatterKind.IrsTax) return;
		if (m.Outcome is MatterOutcome.Paid or MatterOutcome.Settled) {
			Taxes.ExciseOwed = 0f;
			Taxes.PayrollOwed = 0f;
			Taxes.OfficerPenalty = 0f;
			Taxes.LienFiled = false;
			Taxes.MissedQuarters = 0;
			Taxes.Diverted = false;
			Taxes.DueDay = 0;
		}
	}

	private void AddTaxBills(List<CashLine> lines, int from, int to) {
		if (Taxes.DueDay <= 0 || TaxesTotalOwed < 0.01f) return;
		if (Taxes.DueDay >= from && Taxes.DueDay < to)
			lines.Add(new(CashKind.Legal, "IRS (excise / Form 941)", TaxesTotalOwed, LocalSceneRoomService.Date(Taxes.DueDay)));
	}
}
