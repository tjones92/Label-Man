using System;
using System.Collections.Generic;
using System.Linq;

public sealed record OfficeLabelProof(
	string Id, int Day, int Cutoff, string RecordId, int Quantity, float PressCost,
	string ATitle, string BTitle, string WriterCredit, string Preparer,
	int Revision = 1, int? SignedMinute = null, int? ReceivedMinute = null, bool Returned = false, bool SkipWarned = false,
	// What the printer set, when it isn't the signed split; the minute a messenger delivers; the labels already redone.
	string PrintedCredit = null, int? CourierArrives = null, bool Relabelled = false,
	// The minute a sheet sent back for correction comes off the typewriter.
	int? ReadyMinute = null);

public partial class PlayerDesk {
	private const int OfficeProofSignMinutes = 5;
	private const int OfficeProofDeliveryMinutes = 15;
	public const int ProofRetypeMinutes = 20;
	public IReadOnlyList<OfficeLabelProof> OfficeProofs => Office.Proofs;
	/// <summary>How often a proof with two or more writers comes back with a name left off.</summary>
	private const float ProofCreditSlipChance = .25f;
	public static float RelabelCharge(int copies) => Math.Max(10f, Money(.01f * copies));

	private void QueueLabelProof(PressOrder order) {
		var assembly = planned.FirstOrDefault(p => p.Master?.Record?.recordId == order.RecordId);
		var a = assembly?.Master.Record ?? FindReleasedRecord(order.RecordId)?.baseRecord;
		var b = assembly?.BSide?.Record;
		string bTitle = b?.title ?? a?.bSideTitle;
		if (a == null || string.IsNullOrWhiteSpace(bTitle)) return;
		var writers = b?.songwriterNames;
		if (writers is not { Length: > 0 })
			writers = CompositionCatalogService.GetSong(b?.songId ?? a.bSideSongId)?.credits.Select(c => c.writerName)
				.Where(n => !string.IsNullOrWhiteSpace(n)).ToArray();
		if (writers is not { Length: > 0 }) return;
		int ordered = LocalSceneRoomService.Day(order.Ordered);
		QueueDecisionCall(new() { Kind = DecisionCallKind.LabelProof, Id = $"label-proof|{order.RecordId}|{ordered}", Day = SceneDay,
			RecordId = order.RecordId, PressOrderedDay = ordered, PressArrivalDay = LocalSceneRoomService.Day(order.Arrives),
			Lead = bTitle, SubjectId = string.Join(", ", writers),
			Quantity = order.Quantity, Cost = order.Cost, DelayDays = 7
		}, 10 * 60, 11 * 60, 15 * 60);
		if (decisionCalls.Any(c => c.Kind == DecisionCallKind.LabelProof && c.Day == SceneDay))
			FlagSkipStop("The printer is due to call about a pressing today", EventType.Reminder);
	}

	private void ReceiveLabelProof(DecisionCallSaveData call, string preparer) {
		if (Office.Proofs.Any(p => p.Id == call.Id)) return;
		var names = (call.SubjectId ?? "").Split(", ", StringSplitOptions.RemoveEmptyEntries);
		string printed = names.Length > 1 && OfficeUnit($"{BandLife.WorldSeed}|proof-credit|{call.Id}") < ProofCreditSlipChance ? names[0] : null;
		Office.Proofs.Add(new(call.Id, call.Day, call.DeadlineMinute, call.RecordId, call.Quantity, call.Cost,
			TitleForRecord(call.RecordId), call.Lead, call.SubjectId, preparer, PrintedCredit: printed));
	}

	private string StopSkipForOfficeProof() {
		if (Label == null || IsGameOver || InStudio || Office.Proofs.Count == 0) return null;
		var clock = TimeManager.Instance;
		int today = SceneDay;
		int now = NowMinute;
		var pending = Office.Proofs.Where(p => p.Day == today && !p.Returned && !p.ReceivedMinute.HasValue &&
			!p.CourierArrives.HasValue && !p.SkipWarned && p.Cutoff > now && !string.IsNullOrWhiteSpace(p.WriterCredit) &&
			decisionCalls.Any(c => c.Id == p.Id && PressOrderForCall(c) != null)).ToArray();
		if (pending.Length == 0) return null;

		int trip;
		string returnInstructions;
		int travelEnd = clock.DayStopMinute;
		if (AtHome) {
			var mode = DefaultTownMode(TownOffice);
			trip = TownTravelQuote(TownOffice, mode).Minutes;
			var bus = TownTravelQuote(TownOffice, TownMode.Bus);
			if (bus.Minutes < trip && Label.cashReserves >= bus.Fare) {
				trip = bus.Minutes;
				mode = TownMode.Bus;
			}
			returnInstructions = mode switch {
				TownMode.Bus => $"by bus ({bus.Fare:C2})",
				TownMode.Car => "by car",
				_ => "on foot"
			};
		} else {
			var mode = ActiveMode;
			if (TravelRefusal(CurrentCityId, Label.homeCityId, mode) != null) return null;
			var quote = TravelQuote(CurrentCityId, Label.homeCityId, mode);
			trip = quote.Hours * 60;
			returnInstructions = $"by {mode.ToString().ToLowerInvariant()} ({quote.Cost:C2})";
			if (mode == TransportMode.Bus) travelEnd = clock.RegularWorkdayEndHour * 60;
		}

		var deadline = pending.Select(proof => {
			int sign = proof.SignedMinute.HasValue ? 0 : OfficeProofSignMinutes;
			int latest = Math.Min(proof.Cutoff - 1, clock.DayStopMinute) - OfficeProofDeliveryMinutes - sign;
			latest = Math.Min(latest, travelEnd);
			int send = today * MinutesPerDay + latest + sign;
			int arrive = send - sign;
			if (!OfficeOpenAt(arrive) || !OfficeOpenAt(send))
				latest = Office.ClosedFrom - today * MinutesPerDay - sign - 1;
			return (Proof: proof, Depart: latest - trip);
		}).Where(p => p.Depart >= now).OrderBy(p => p.Depart).ThenBy(p => p.Proof.Id, StringComparer.Ordinal).FirstOrDefault();
		if (deadline.Proof == null) return null;

		Office.Proofs[Office.Proofs.IndexOf(deadline.Proof)] = deadline.Proof with { SkipWarned = true };
		clock.SpendMinutes(deadline.Depart - now);
		string action = trip > 0 ? $"Leave for the office now {returnInstructions}" : "Act now";
		return $"{action} to get “{deadline.Proof.ATitle}” to the printer before {ClockText(deadline.Proof.Cutoff)}.";
	}

	private bool TryReviewOfficeProof(string id, int minutes, out OfficeLabelProof proof, out string message) {
		proof = null;
		if (!RequirePhysicalOffice(out message)) return false;
		proof = Office.Proofs.FirstOrDefault(p => p.Id == id);
		if (proof == null || proof.Returned || proof.ReceivedMinute.HasValue || proof.CourierArrives.HasValue ||
			proof.Day != SceneDay || NowMinute + minutes >= proof.Cutoff || !TimeManager.Instance.CanAffordMinutes(minutes) ||
			!OfficeOpenAt(OfficeNow) || !decisionCalls.Any(c => c.Id == id && PressOrderForCall(c) != null)) {
			message = "There isn't time to get this proof back to the printer on the current run.";
			return false;
		}
		if (proof.ReadyMinute > NowMinute) {
			message = $"It's still being retyped. Ready at {ClockText(proof.ReadyMinute.Value)}.";
			return false;
		}
		return true;
	}

	/// <summary>Send the sheet back to be retyped from the signed split. The new revision is unsigned and returns to the basket.</summary>
	public bool ReturnOfficeProof(string id, out string message) {
		if (!TryReviewOfficeProof(id, ProofRetypeMinutes + OfficeProofSignMinutes + OfficeProofDeliveryMinutes, out var proof, out message)) return false;
		if (!OfficeStaffOnDuty) { message = "There's nobody at the desk to retype it. Write the correction in yourself."; return false; }
		int ready = NowMinute + ProofRetypeMinutes;
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { Revision = proof.Revision + 1, PrintedCredit = null, SignedMinute = null, ReadyMinute = ready };
		secretary.BusyUntil = Math.Max(secretary.BusyUntil, OfficeNow + ProofRetypeMinutes);
		message = $"Returned to {OfficeEmployee.Person.Name} for correction. Revision {proof.Revision + 1} is ready at {ClockText(ready)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Initial the revision. With <paramref name="correct"/> the owner writes the signed split back in first.</summary>
	public bool SignOfficeProof(string id, out string message, bool correct = false) {
		if (!TryReviewOfficeProof(id, OfficeProofSignMinutes + OfficeProofDeliveryMinutes, out var proof, out message)) return false;
		if (proof.SignedMinute.HasValue || string.IsNullOrEmpty(proof.WriterCredit)) {
			message = "This sheet needs a confirmed writer credit and an unsigned revision.";
			return false;
		}
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { SignedMinute = NowMinute + OfficeProofSignMinutes,
			PrintedCredit = correct ? null : proof.PrintedCredit };
		DeskSpendMinutes(OfficeProofSignMinutes);
		message = "The signed original is in Out. Allow 15 minutes to get it to the plant.";
		Changed?.Invoke();
		return true;
	}

	public bool DeliverOfficeProof(string id, out string message) {
		if (!TryReviewOfficeProof(id, OfficeProofDeliveryMinutes, out var proof, out message)) return false;
		if (!proof.SignedMinute.HasValue) { message = "The printer needs the owner's initials."; return false; }
		SpendMinutes(OfficeProofDeliveryMinutes);
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { ReceivedMinute = NowMinute };
		decisionCalls.RemoveAll(c => c.Id == id);
		message = $"The printer acknowledged revision {proof.Revision}. The press run keeps its delivery date.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Stop the labels: the run loses this cutoff and takes the next slot.</summary>
	public bool HoldOfficeProof(string id, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var proof = Office.Proofs.FirstOrDefault(p => p.Id == id && !p.Returned && !p.ReceivedMinute.HasValue && !p.CourierArrives.HasValue);
		var call = decisionCalls.FirstOrDefault(c => c.Id == id);
		if (proof == null || call == null || PressOrderForCall(call) == null) { message = "There's no run to hold."; return false; }
		string result = DelayPressing(call, told: true);
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { Returned = true };
		decisionCalls.RemoveAll(c => c.Id == id);
		message = $"You held the labels for “{proof.ATitle}”. {result}";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>A run that lands with a writer left off the label is relabelled at the label's cost.</summary>
	private void RelabelBadCredits() {
		for (int i = 0; i < Office.Proofs.Count; i++) {
			var proof = Office.Proofs[i];
			if (proof.PrintedCredit == null || !proof.ReceivedMinute.HasValue || proof.Relabelled || PressingOrderFor(proof.RecordId) != null) continue;
			float charge = RelabelCharge(proof.Quantity);
			OfficeExpense(charge);
			Office.Proofs[i] = proof with { Relabelled = true };
			NoteLeftOffLabel(proof);
			string text = $"“{proof.ATitle}” came in with the B side credited to {proof.PrintedCredit} alone. The signed split says {proof.WriterCredit}. New labels, ${charge:F2}.";
			AddOfficePaper("Relabelling invoice", text);
			Note(text);
		}
	}

	private void ExpireOfficeProof(DecisionCallSaveData call) {
		int index = Office.Proofs.FindIndex(p => p.Id == call.Id);
		string result = DelayPressing(call, told: index >= 0);
		if (index < 0) return;
		Office.Proofs[index] = Office.Proofs[index] with { Returned = true };
		string reason = Office.Proofs[index].SignedMinute.HasValue ? "The signed proof never reached the printer." :
			"The proof missed the printer without the owner's initials.";
		Note($"{reason} {result}");
	}
}
