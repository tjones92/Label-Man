using System;
using System.Linq;

/// <summary>Persisted player-only royalty contract terms inside <see cref="LegalBook"/>:
/// - LP packaging deduction (up to $0.50/LP)
/// - 10% royalty-free free-goods cap tracking
/// - Return reserves (0% / 15% / 25%, maturing after 180 days)</summary>
public sealed record RoyaltyTermsBook {
	public float LpPackagingDeduction { get; set; }
	public float ReturnReserveRate { get; set; }
	public float HeldReturnReserve { get; set; }
	public int ReserveReleaseDay { get; set; }
	public bool ReserveAlerted { get; set; }
	public bool ReservePenalized { get; set; }
}

// ============================================================================================
// ROYALTY CONTRACT DEDUCTIONS & RESERVES (1960s Indie Label Operations audit):
//  - Packaging deduction: up to $0.50 per LP jacket off the royalty base.
//  - Free-goods cap: 10% promo/free-goods allowance is royalty-free; excess creates audit exposure.
//  - Return reserves: hold back 0% / 15% / 25% of quarterly payouts for 180 days to absorb returns.
//
// Strictly player-only, AI-inert, zero global RNG draws.
// ============================================================================================
public partial class PlayerDesk {
	public const float MaxLpPackagingDeduction = 0.50f;
	public const float FreeGoodsCapFraction = 0.10f;
	public const int ReturnReserveHoldDays = 180;
	public const int ReturnReserveGraceDays = 30;

	public RoyaltyTermsBook RoyaltyTerms => Legal.RoyaltyTerms;

	public bool SetLpPackagingDeduction(float amount, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		float clamped = Math.Clamp(amount, 0f, MaxLpPackagingDeduction);
		RoyaltyTerms.LpPackagingDeduction = clamped;
		message = clamped <= 0f
			? "LP packaging deduction cleared ($0.00/LP)."
			: $"LP packaging deduction set to ${clamped:F2}/LP off the royalty base" + (clamped >= MaxLpPackagingDeduction ? " (full cap; acts resent it at quarter-end)." : ".");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool SetReturnReserveRate(float rate, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		float clamped = rate >= 0.20f ? 0.25f : rate >= 0.08f ? 0.15f : 0f;
		RoyaltyTerms.ReturnReserveRate = clamped;
		message = clamped <= 0f
			? "Return reserves turned off (full quarterly cheques go out)."
			: $"Holding back {clamped:P0} of quarterly artist cheques for {ReturnReserveHoldDays} days to cover returns.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Effective per-LP artist royalty after deducting the jacket/packaging allowance (up to $0.50/LP).</summary>
	public static float EffectiveLpRoyaltyPerUnit(SimulatedArtist artist, float lpListPrice, float packagingDeduction, string labelId = null) {
		float netBase = Math.Max(0.50f, lpListPrice - Math.Clamp(packagingDeduction, 0f, MaxLpPackagingDeduction));
		return MathF.Round(RoyaltyAccounts.Rate(artist, labelId ?? artist?.labelId) * netBase * RoyaltyBaseFraction, 4);
	}

	/// <summary>Copies of free/promo goods exceeding the standard 10% royalty-free cap.</summary>
	public static int ExcessFreeGoodsCopies(int totalUnits, int freeGoodsUnits) {
		int allowed = (int)Math.Floor(Math.Max(0, totalUnits) * FreeGoodsCapFraction);
		return Math.Max(0, freeGoodsUnits - allowed);
	}

	/// <summary>Royalty dollars exposed when free/promo goods exceed the 10% royalty-free cap.</summary>
	public static float FreeGoodsRoyaltyOverage(int totalUnits, int freeGoodsUnits, float royaltyPerUnit) =>
		Money(ExcessFreeGoodsCopies(totalUnits, freeGoodsUnits) * Math.Max(0f, royaltyPerUnit));

	/// <summary>Live overage royalty exposure across a title's pressed promo stock above the 10% free-goods cap.</summary>
	public float ExcessFreeGoodsExposure(string recordId) {
		if (string.IsNullOrEmpty(recordId) || StockFor(recordId) is not { TotalPressed: > 0 } stock) return 0f;
		int freeTotal = Math.Max(0, stock.PromoRemaining);
		var act = ActOf(FindReleasedRecord(recordId)?.baseRecord?.artistId);
		return FreeGoodsRoyaltyOverage(stock.TotalPressed, freeTotal, RoyaltyPerUnit(act, Label?.labelId));
	}

	/// <summary>Draws down matured or open return reserves first when returned copies forgive royalty.</summary>
	private float AbsorbReturnAgainstReserve(float amount) {
		if (amount <= 0f || secretary?.Account?.Legal?.RoyaltyTerms is not { HeldReturnReserve: > 0f } rt) return 0f;
		float used = Math.Min(amount, rt.HeldReturnReserve);
		rt.HeldReturnReserve = Money(rt.HeldReturnReserve - used);
		if (rt.HeldReturnReserve < 0.01f) { rt.HeldReturnReserve = 0f; rt.ReserveReleaseDay = 0; rt.ReserveAlerted = false; rt.ReservePenalized = false; }
		return used;
	}

	/// <summary>Pays out matured return reserves back to the roster.</summary>
	public bool ReleaseReturnReserve(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var rt = RoyaltyTerms;
		if (rt.HeldReturnReserve < 0.01f) { message = "No return reserve is being held."; return false; }
		if (Label.cashReserves < rt.HeldReturnReserve) { message = $"Releasing ${rt.HeldReturnReserve:N2} requires cash on hand."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to cut the cheques today."; return false; }

		float paid = Money(rt.HeldReturnReserve);
		LabelCompanyAccounts.ChangeCash(Label, -paid, LabelCashKind.Financing);
		rt.HeldReturnReserve = 0f;
		rt.ReserveReleaseDay = 0;
		rt.ReserveAlerted = false;
		rt.ReservePenalized = false;
		message = $"Liquidated and paid out ${paid:N2} in held return reserves.";
		AddOfficePaper("Return reserve liquidated", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void RoyaltyTermsAtDawn() {
		if (Label == null || IsGameOver) return;
		var rt = RoyaltyTerms;
		if (rt.HeldReturnReserve < 0.01f || rt.ReserveReleaseDay <= 0) return;

		if (SceneDay >= rt.ReserveReleaseDay && !rt.ReserveAlerted) {
			rt.ReserveAlerted = true;
			string text = $"${rt.HeldReturnReserve:N2} in held return reserves has matured and should be liquidated under STAFF → FILES.";
			AddOfficePaper("Return reserve matured", text);
			Note(text);
			FlagSkipStop("Return reserves matured", EventType.Reminder);
		}
		if (SceneDay >= rt.ReserveReleaseDay + ReturnReserveGraceDays && !rt.ReservePenalized) {
			rt.ReservePenalized = true;
			foreach (var act in Label.roster ?? Enumerable.Empty<SimulatedArtist>())
				foreach (var m in act.members.Where(x => x.isActive)) m.loyalty = Math.Max(0f, m.loyalty - 0.06f);
			Note("Return reserves sat past maturity. Acts took a −0.06 loyalty hit.");
		}
	}
}
