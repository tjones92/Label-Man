using System;
using System.Linq;

/// <summary>Running the office from somewhere else (PlayerStaffingAndOfficeOperationsDirective.md §5): a call in with routine
/// instructions, and a messenger for a paper that needs ink. Nothing that needs a signature is done over the telephone.
/// Player-side only, no RNG draws.</summary>
public partial class PlayerDesk {
	public const float PayPhoneFare = .10f, MessengerFee = 1.50f;
	public const int CallInMinutes = 5, MessengerMinutes = 30;

	/// <summary>The minute the call in ended. Instructions can be given until the clock moves again. Not saved.</summary>
	private int callInAt = -1;
	/// <summary>Set only while an instruction given on that call is carried out: the desk acts as though he were there.</summary>
	private bool onTheOfficeLine;
	public bool OnTheLineToTheOffice => callInAt >= 0 && callInAt == OfficeNow && !AtOfficeDesk;

	public float CallInCost => Label == null ? 0f : CurrentCityId == Label.homeCityId ? PayPhoneFare : OfficeTollTo(CurrentCityId, CallInMinutes);

	public string CallInBlocked() {
		if (Label == null || IsGameOver || InStudio) return "Not from here.";
		if (AtOfficeDesk) return "You're at the desk.";
		if (!OfficeStaffOnDuty) return "Nobody is at the office to take instructions.";
		if (FreeOfficeLine(1, OfficeNow) == 0) return "The office lines are busy.";
		if (CurrentCityId == Label.homeCityId && Label.cashReserves < PayPhoneFare) return "You haven't a dime for the telephone.";
		return TimeManager.Instance?.CanAffordMinutes(CallInMinutes) == true ? null : "Not enough time left today.";
	}

	public bool RingTheOffice(out string message) {
		message = CallInBlocked();
		if (message != null) return false;
		float cost = CallInCost;
		int line = FreeOfficeLine(1, OfficeNow), day = SceneDay;
		bool inTown = CurrentCityId == Label.homeCityId;
		string name = OfficeEmployee.Person.Name;
		OccupyOfficeLine(line, OfficeNow + CallInMinutes);
		secretary.BusyUntil = Math.Max(secretary.BusyUntil, OfficeNow + CallInMinutes);
		if (inTown) OfficeExpense(cost);
		else Office.Tolls.Add(new("The office", null, "Owner", day, CallInMinutes, cost));
		SpendMinutes(CallInMinutes);
		callInAt = OfficeNow;
		message = $"{name} picks up. " + (inTown ? "A dime in the pay phone." : $"${cost:F2} long distance, reversed to the office.");
		Changed?.Invoke();
		return true;
	}

	private bool OverTheLine(Func<(bool Ok, string Message)> instruction, out string message) {
		if (!OnTheLineToTheOffice) { message = "You've hung up. Ring the office again."; return false; }
		onTheOfficeLine = true;
		try {
			var (ok, said) = instruction();
			message = said;
			return ok;
		} finally { onTheOfficeLine = false; }
	}

	/// <summary>"Send Parkway's box." Only a routine reorder goes on a telephoned word.</summary>
	public bool CallInRelease(string orderKey, out string message) => OverTheLine(() => {
		if (OrderByKey(orderKey) is not { } order || !IsRoutineOrder(order)) return (false, "That one needs your signature at the desk.");
		ReserveCopies(order, StockFor(order.RecordId), order.RequestedQty);
		WritePickTicket(order, false);
		string said = $"Pick ticket {Office.TicketNumber} is written for {ShipmentShopName(order.StopId)}.";
		Note(said);
		Changed?.Invoke();
		return (true, said);
	}, out message);

	public bool CallInInstructions(bool mailingFirst, bool allowExtra, out string message) =>
		OverTheLine(() => (SetOfficeInstructions(mailingFirst, allowExtra, out string said), said), out message);

	public bool CallInPlantCall(out string message) =>
		OverTheLine(() => (AssignOfficePlantCall(out string said), said), out message);

	public bool CallInMessenger(string proofId, out string message) =>
		OverTheLine(() => (SendProofByMessenger(proofId, out string said), said), out message);

	// ---- the messenger ----------------------------------------------------------------------------------------------

	private OfficeLabelProof LiveProof(string id) => Office.Proofs.FirstOrDefault(p => p.Id == id && !p.Returned &&
		!p.ReceivedMinute.HasValue && !p.CourierArrives.HasValue && p.Day == SceneDay);

	/// <summary>A signed original goes to the printer without costing the owner the trip.</summary>
	public bool SendProofByMessenger(string id, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var proof = LiveProof(id);
		if (proof?.SignedMinute == null) { message = "The messenger carries a signed original. There isn't one waiting."; return false; }
		if (NowMinute + MessengerMinutes >= proof.Cutoff) { message = $"A messenger needs {MessengerMinutes} minutes. It's too late for one."; return false; }
		if (Label.cashReserves < MessengerFee) { message = $"The messenger wants ${MessengerFee:F2}."; return false; }
		OfficeExpense(MessengerFee);
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { CourierArrives = NowMinute + MessengerMinutes };
		message = $"The messenger has the proof. At the printer by {ClockText(NowMinute + MessengerMinutes)}, ${MessengerFee:F2}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Out in town with an unsigned proof waiting: the messenger brings it, the owner initials it where they are, and
	/// the messenger takes it on. Two fares, and the wait for him to arrive.</summary>
	public string BringProofBlocked(string id) {
		var proof = Label == null ? null : LiveProof(id);
		if (proof == null || proof.SignedMinute.HasValue || string.IsNullOrEmpty(proof.WriterCredit) || proof.ReadyMinute > NowMinute)
			return "There's no proof waiting for your initials.";
		if (IsGameOver || InStudio || !AtHome) return "No messenger reaches you out of town. Come back.";
		if (AtOfficeDesk) return "It's on your desk.";
		int wait = LocalTravelMinutesTo(TownOffice) + OfficeProofSignMinutes;
		if (NowMinute + wait + OfficeProofDeliveryMinutes >= proof.Cutoff) return "He couldn't reach you and the printer in time.";
		if (Label.cashReserves < 2 * MessengerFee) return $"Two fares come to ${2 * MessengerFee:F2}.";
		return TimeManager.Instance?.CanAffordMinutes(wait) == true ? null : "Not enough time left today.";
	}

	public bool BringProofToOwner(string id, bool correct, out string message) {
		message = BringProofBlocked(id);
		if (message != null) return false;
		var proof = LiveProof(id);
		OfficeExpense(2 * MessengerFee);
		SpendMinutes(LocalTravelMinutesTo(TownOffice) + OfficeProofSignMinutes);
		// The clock moved; read the sheet again before writing on it.
		proof = Office.Proofs.First(p => p.Id == id);
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { SignedMinute = NowMinute, CourierArrives = NowMinute + OfficeProofDeliveryMinutes,
			PrintedCredit = correct ? null : proof.PrintedCredit };
		message = $"Initialed where you stood. The messenger has it at the printer by {ClockText(NowMinute + OfficeProofDeliveryMinutes)}, ${2 * MessengerFee:F2}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void CompleteProofMessengers(int until) {
		for (int i = 0; i < Office.Proofs.Count; i++) {
			var proof = Office.Proofs[i];
			if (proof.CourierArrives is not int arrives || proof.ReceivedMinute.HasValue || proof.Returned ||
				proof.Day * MinutesPerDay + arrives > until) continue;
			Office.Proofs[i] = proof with { ReceivedMinute = arrives };
			decisionCalls.RemoveAll(c => c.Id == proof.Id);
			Note($"The printer signed the messenger's slip at {ClockText(arrives)}. “{proof.ATitle}” keeps its delivery date.");
		}
	}
}
