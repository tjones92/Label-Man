using System;
using System.Linq;

// ============================================================================================
// Dead stock on its way back to the office (SimTools/PeriodPaperworkDirective.md section 5). A shop or one-stop sends the
// carton freight collect; it is stock again on the day it arrives. Picking it up in person still brings it straight back.
// Player only; every draw is keyed. Who pays the freight, and that the shop ships on its next working day, are authored.
// ============================================================================================

/// <summary>Good copies coming back. The scuffed ones were written off when the shop packed the carton.</summary>
public sealed record OfficeReturn(int Number, string StopId, string RecordId, int Copies, int ArrivalDay, FreightMethod Method, float Charge);

public partial class PlayerDesk {
	public System.Collections.Generic.IReadOnlyList<OfficeReturn> OfficeReturns => Office.Returns;

	/// <summary>Copies past selling out of a returned lot: one in twenty (1.6× higher for fragile styrene 45s), with the odd
	/// fraction decided by a keyed draw so a handful of copies doesn't always lose one.</summary>
	internal int ScuffedCopies(int units, string stopId, string recordId) {
		float rate = ReturnScuffLossFraction * (StockFor(recordId)?.HasStyrene == true ? StyreneScuffMultiplier : 1f);
		return Math.Clamp((int)MathF.Floor(units * rate + MixedUnit($"{BandLife.WorldSeed}|scuff|{stopId}|{recordId}|{SceneDay}|{units}")), 0, units);
	}

	public FreightQuote ReturnFreightQuote(string stopId, int copies) => OfficeFreightQuote(stopId, copies);

	private int ReturnArrivalDay(FreightQuote quote) => OfficeArrivalDay(quote, OfficeBusinessDay(SceneDay, 1) * MinutesPerDay + 10 * 60);

	/// <summary>Why a carton can't be sent for today, or null.</summary>
	private string ReturnFreightBlocked(string stopId, int copies) {
		if (!RequirePhysicalOffice(out string away)) return away;
		float charge = ReturnFreightQuote(stopId, copies).Charge;
		return Label.cashReserves < charge ? $"The freight on that is ${charge:F2}, and you don't have it." : null;
	}

	/// <summary>Pays the freight on a returned carton and puts it on the road.</summary>
	private OfficeReturn SendForReturn(string stopId, string recordId, int packed, int good) {
		var quote = ReturnFreightQuote(stopId, packed);
		OfficeExpense(quote.Charge);
		var parcel = new OfficeReturn(++Office.ShipmentNumber, stopId, recordId, good, ReturnArrivalDay(quote), quote.Method, quote.Charge);
		if (good > 0) Office.Returns.Add(parcel);
		return parcel;
	}

	private void ReceiveOfficeReturns() {
		foreach (var parcel in Office.Returns.Where(p => p.ArrivalDay <= SceneDay).ToArray()) {
			Office.Returns.Remove(parcel);
			ReturnToOfficeStock(parcel.RecordId, parcel.Copies);
			string text = $"{CarrierPaper(parcel.Method)} {parcel.Number}: {parcel.Copies:N0} of “{TitleForRecord(parcel.RecordId)}” back from {ShipmentShopName(parcel.StopId)}.";
			AddOfficePaper("Return received", text);
			Note(text);
		}
	}
}
