using System;
using System.Collections.Generic;
using System.Linq;

public sealed record SecretarySlip {
	public string Id { get; set; }
	public string From { get; set; }
	public string Text { get; set; }
	public string Deadline { get; set; }
	public int Day { get; set; }
}

public sealed record RepeatOrderEvidence {
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public int Day { get; set; }
	public int Quantity { get; set; }
	public bool Lost { get; set; }
}

public sealed class SecretarySaveData {
	public int? PaidThrough { get; set; }
	public int HiredDay { get; set; }
	public bool Unlocked { get; set; }
	public List<SecretarySlip> Slips { get; set; } = new();
	public List<RepeatOrderEvidence> RepeatOrders { get; set; } = new();
}

public partial class PlayerDesk {
	public const float SecretaryWeeklyWage = 45f;
	private const int SecretaryStart = 9 * 60, SecretaryEnd = 17 * 60;
	private const int RepeatOrderEvidenceDays = 14;
	private SecretarySaveData secretary = new();

	public bool HasSecretary => secretary.PaidThrough.HasValue;
	public bool SecretaryUnlocked => secretary.Unlocked;
	public string SecretaryPayday => secretary.PaidThrough is int day ? LocalSceneRoomService.Date(day).ToHeadlineString() : null;
	public IReadOnlyList<SecretarySlip> SecretarySlips => secretary.Slips;
	public int RecentRepeatCalls => secretary.RepeatOrders.Count(e => SceneDay - e.Day < RepeatOrderEvidenceDays);
	public int RecentLostRepeatCopies => secretary.RepeatOrders.Where(e => e.Lost && SceneDay - e.Day < RepeatOrderEvidenceDays).Sum(e => e.Quantity);

	public bool HireSecretary(out string message) {
		if (!RequireHome(out message)) return false;
		if (HasSecretary || !SecretaryUnlocked || IsGameOver) { message = "There isn't an office hire to make right now."; return false; }
		if (Label.cashReserves < SecretaryWeeklyWage) { message = $"The first week's wages are ${SecretaryWeeklyWage:N0}."; return false; }
		secretary.HiredDay = SceneDay;
		PaySecretary(SceneDay);
		message = $"The secretary starts today. She covers the phone Monday through Saturday, 9 AM to 5 PM, for ${SecretaryWeeklyWage:N0} a week.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public void DismissSecretary() {
		if (!HasSecretary || !AtHome) return;
		secretary.PaidThrough = null;
		Note("You let the secretary go. The desk will be empty while you're on the road.");
		Changed?.Invoke();
	}

	public void FileSecretarySlip(string id) {
		if (!AtHome || secretary.Slips.RemoveAll(s => s.Id == id) == 0) return;
		Changed?.Invoke();
	}

	private void PaySecretary(int day) {
		Label.cashReserves -= SecretaryWeeklyWage;
		Label.monthlyExpenses += SecretaryWeeklyWage;
		secretary.PaidThrough = day + 7;
	}

	private void SecretaryAtDawn() {
		secretary.RepeatOrders.RemoveAll(e => SceneDay - e.Day >= RepeatOrderEvidenceDays);
		if (secretary.PaidThrough is not int day || day > SceneDay) return;
		if (Label.cashReserves < SecretaryWeeklyWage) {
			secretary.PaidThrough = null;
			Note($"The secretary left when her ${SecretaryWeeklyWage:N0} wages couldn't be paid. The desk is empty again.");
			FlagSkipStop("Secretary wages weren't paid", EventType.Reminder);
			return;
		}
		PaySecretary(SceneDay);
		Note($"Paid the secretary ${SecretaryWeeklyWage:N0} for the week.");
	}

	private void ObserveRepeatOrder(string stopId, string recordId, int day, int quantity, bool lost) {
		if (quantity <= 0 || SceneDay - day >= RepeatOrderEvidenceDays ||
			secretary.RepeatOrders.Any(e => e.StopId == stopId && e.RecordId == recordId && e.Day == day)) return;
		secretary.RepeatOrders.Add(new() { StopId = stopId, RecordId = recordId, Day = day, Quantity = quantity, Lost = lost });
		if (SecretaryUnlocked) return;
		var recent = secretary.RepeatOrders.Where(e => SceneDay - e.Day < RepeatOrderEvidenceDays).ToList();
		if (recent.Select(e => e.StopId).Distinct().Count() < 2 || (recent.Count < 4 && recent.Count(e => e.Lost) < 2)) return;
		secretary.Unlocked = true;
		Note("You're getting repeat orders from different counters. There's enough work to put a secretary on the phone. Look under THE STAFF.");
	}

	private bool TrySecretaryAnswer(PendingRing ring, int minute) {
		if (secretary.PaidThrough is not int paidThrough || ring.Day >= paidThrough || ring.Day < secretary.HiredDay ||
			minute < SecretaryStart || minute >= SecretaryEnd || LocalSceneRoomService.Date(ring.Day).DayOfWeek == DayOfWeek.Sunday) return false;
		var card = new CallerCard { AtTheDoor = ring.Kind == RingKind.Visit };
		// An offer taken yesterday can be reported, but yesterday's deadline still applies.
		if (ring.Kind == RingKind.Decision && !DecisionCallCanRing(ring)) {
			var decision = decisionCalls.FirstOrDefault(c => c.Id == ring.DecisionCallId);
			if (decision == null || minute >= decision.DeadlineMinute) return false;
			card = DecisionCallCard(decision);
			card.After = "The reply deadline passed.";
			RingsAnswered++;
		} else if (ring.Kind == RingKind.BookerSlot && ring.Day != SceneDay) {
			var room = SceneRoomCatalog.Get(ring.RoomId);
			card.From = room?.ContactName ?? "A booker";
			card.Said = $"A set opened at {room?.Name ?? "the room"}.";
			card.After = "The set went to the next name.";
			RingsAnswered++;
		} else {
			var previousCard = lastCallerCard;
			try { lastCallerCard = card; AnswerRing(ring); }
			finally { lastCallerCard = previousCard; }
		}
		if (card.Said != null) {
			string deadline = ring.Kind == RingKind.Account && GetStop(ring.StopId) is { } stop && HasOpenCall(stop.StopId, ring.RecordId)
				? $"They asked for {ring.Qty:N0} on {IncomingOrderTerms(ring.StopId, ring.Consignment)}. See the order below."
				: card.After;
			secretary.Slips.Insert(0, new() { Id = Guid.NewGuid().ToString("N"), From = card.From, Text = card.Said, Deadline = deadline, Day = ring.Day });
		}
		return true;
	}

	private SecretarySaveData CaptureSecretary() => new() { PaidThrough = secretary.PaidThrough, HiredDay = secretary.HiredDay, Unlocked = secretary.Unlocked,
		Slips = secretary.Slips.Select(s => s with { }).ToList(), RepeatOrders = secretary.RepeatOrders.Select(e => e with { }).ToList() };

	private void RestoreSecretary(SecretarySaveData saved) => secretary = saved ?? new();

	private float ForecastSecretaryWagesBy(int day, float cash) {
		if (secretary.PaidThrough is not int due || day < due || cash < SecretaryWeeklyWage) return 0f;
		return Math.Min(1 + (day - due) / 7, (int)Math.Floor(cash / SecretaryWeeklyWage)) * SecretaryWeeklyWage;
	}
}
