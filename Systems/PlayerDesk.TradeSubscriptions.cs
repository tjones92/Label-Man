using System;

/// <summary>Annual trade-paper subscription state persisted inside <see cref="LegalBook"/>.</summary>
public sealed record TradeSubscriptionsBook {
	public bool BillboardActive { get; set; }
	public int BillboardPaidUntilDay { get; set; }
	public bool CashBoxActive { get; set; }
	public int CashBoxPaidUntilDay { get; set; }
}

// ============================================================================================
// TRADE-PAPER SUBSCRIPTIONS (1960s Indie Label Operations audit):
//  - Billboard ($15/yr): earlier sleeper/climber column threshold (5 spots vs 8) + mailing edge.
//  - Cash Box ($16/yr): extra regional breakout tip + mailing edge.
//
// Strictly player-only, AI-inert, zero global RNG draws.
// ============================================================================================
public partial class PlayerDesk {
	public const float BillboardAnnualFee = 15f;
	public const float CashBoxAnnualFee = 16f;
	public const int TradeSubDays = 365;
	public const float TradeSubMailingBonus = 0.04f;

	public TradeSubscriptionsBook TradeSubs => Legal.TradeSubs;
	public bool HasBillboardSub => secretary?.Account?.Legal?.TradeSubs is { BillboardActive: true } s && s.BillboardPaidUntilDay > SceneDay;
	public bool HasCashBoxSub => secretary?.Account?.Legal?.TradeSubs is { CashBoxActive: true } s && s.CashBoxPaidUntilDay > SceneDay;

	/// <summary>Combined mailing-landing bonus from active trade-paper subscriptions (+0.04 each, up to +0.08).</summary>
	public float TradeSubscriptionMailingBonus => (HasBillboardSub ? TradeSubMailingBonus : 0f) + (HasCashBoxSub ? TradeSubMailingBonus : 0f);

	public bool SubscribeBillboard(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (HasBillboardSub) { message = "Billboard is already on the desk."; return false; }
		if (Label.cashReserves < BillboardAnnualFee) { message = $"A year of Billboard is ${BillboardAnnualFee:F0}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time today."; return false; }

		OfficeExpense(BillboardAnnualFee);
		TradeSubs.BillboardActive = true;
		TradeSubs.BillboardPaidUntilDay = SceneDay + TradeSubDays;
		message = $"Subscribed to Billboard (${BillboardAnnualFee:F0}/yr). Earlier sleeper movers and trade pull on mailings.";
		AddOfficePaper("Billboard subscription", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool SubscribeCashBox(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (HasCashBoxSub) { message = "Cash Box is already on the desk."; return false; }
		if (Label.cashReserves < CashBoxAnnualFee) { message = $"A year of Cash Box is ${CashBoxAnnualFee:F0}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time today."; return false; }

		OfficeExpense(CashBoxAnnualFee);
		TradeSubs.CashBoxActive = true;
		TradeSubs.CashBoxPaidUntilDay = SceneDay + TradeSubDays;
		message = $"Subscribed to Cash Box (${CashBoxAnnualFee:F0}/yr). Extra regional breakout tips and trade pull on mailings.";
		AddOfficePaper("Cash Box subscription", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void TradeSubscriptionsAtDawn() {
		if (Label == null || IsGameOver) return;
		var s = TradeSubs;
		if (s.BillboardActive && SceneDay >= s.BillboardPaidUntilDay) {
			if (Label.cashReserves >= BillboardAnnualFee) {
				OfficeExpense(BillboardAnnualFee);
				s.BillboardPaidUntilDay = SceneDay + TradeSubDays;
				Note($"Renewed Billboard for another year (−${BillboardAnnualFee:F0}).");
			} else {
				s.BillboardActive = false;
				Note("Billboard subscription lapsed — short the $15 renewal.");
			}
		}
		if (s.CashBoxActive && SceneDay >= s.CashBoxPaidUntilDay) {
			if (Label.cashReserves >= CashBoxAnnualFee) {
				OfficeExpense(CashBoxAnnualFee);
				s.CashBoxPaidUntilDay = SceneDay + TradeSubDays;
				Note($"Renewed Cash Box for another year (−${CashBoxAnnualFee:F0}).");
			} else {
				s.CashBoxActive = false;
				Note("Cash Box subscription lapsed — short the $16 renewal.");
			}
		}
	}
}
