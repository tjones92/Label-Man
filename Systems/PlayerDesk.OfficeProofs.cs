using System;
using System.Collections.Generic;
using System.Linq;

public sealed record OfficeLabelProof(
	string Id, int Day, int Cutoff, string RecordId, int Quantity, float PressCost,
	string ATitle, string BTitle, string WriterCredit, string Preparer,
	int Revision = 1, int? SignedMinute = null, int? ReceivedMinute = null, bool Returned = false, bool SkipWarned = false);

public partial class PlayerDesk {
	private const int OfficeProofSignMinutes = 5;
	private const int OfficeProofDeliveryMinutes = 15;
	public IReadOnlyList<OfficeLabelProof> OfficeProofs => Office.Proofs;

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
		Office.Proofs.Add(new(call.Id, call.Day, call.DeadlineMinute, call.RecordId, call.Quantity, call.Cost,
			TitleForRecord(call.RecordId), call.Lead, call.SubjectId, preparer));
	}

	private string StopSkipForOfficeProof() {
		if (Label == null || IsGameOver || InStudio || Office.Proofs.Count == 0) return null;
		var clock = TimeManager.Instance;
		int today = SceneDay;
		int now = NowMinute;
		var pending = Office.Proofs.Where(p => p.Day == today && !p.Returned && !p.ReceivedMinute.HasValue &&
			!p.SkipWarned && p.Cutoff > now && !string.IsNullOrWhiteSpace(p.WriterCredit) &&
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
		if (proof == null || proof.Returned || proof.ReceivedMinute.HasValue ||
			proof.Day != SceneDay || NowMinute + minutes >= proof.Cutoff || !TimeManager.Instance.CanAffordMinutes(minutes) ||
			!OfficeOpenAt(OfficeNow) || !decisionCalls.Any(c => c.Id == id && PressOrderForCall(c) != null)) {
			message = "There isn't time to get this proof back to the printer on the current run.";
			return false;
		}
		return true;
	}

	public bool SignOfficeProof(string id, out string message) {
		if (!TryReviewOfficeProof(id, OfficeProofSignMinutes + OfficeProofDeliveryMinutes, out var proof, out message)) return false;
		if (proof.SignedMinute.HasValue || string.IsNullOrEmpty(proof.WriterCredit)) {
			message = "This sheet needs a confirmed writer credit and an unsigned revision.";
			return false;
		}
		Office.Proofs[Office.Proofs.IndexOf(proof)] = proof with { SignedMinute = NowMinute + OfficeProofSignMinutes };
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
