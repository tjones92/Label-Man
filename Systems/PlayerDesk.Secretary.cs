using System;
using System.Collections.Generic;
using System.Linq;

public sealed record SecretarySlip {
	public string Id { get; set; }
	public string From { get; set; }
	public string Text { get; set; }
	public string Deadline { get; set; }
	public int Day { get; set; }
	public int? Minute { get; set; }
	public string TakenBy { get; set; }
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public string DecisionCallId { get; set; }
}

public sealed record RepeatOrderEvidence {
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public int Day { get; set; }
	public int Quantity { get; set; }
	public bool Lost { get; set; }
}

public sealed class SecretarySaveData {
	public int OfficeVersion { get; set; }
	public int? PaidThrough { get; set; }
	public int HiredDay { get; set; }
	public bool Unlocked { get; set; }
	public List<SecretarySlip> Slips { get; set; } = new();
	public List<RepeatOrderEvidence> RepeatOrders { get; set; } = new();
	public OfficeEmployment Employee { get; set; }
	public OfficeSearch Search { get; set; }
	public OfficeMailing Mailing { get; set; }
	public int WorkCursor { get; set; }
	public int BusyUntil { get; set; }
	public float FinalWagesOwed { get; set; }
	public OfficeAccount Account { get; set; } = new();
}

public partial class PlayerDesk {
	public const float SecretaryWeeklyWage = 45f;
	private const int RepeatOrderEvidenceDays = 14;
	private SecretarySaveData secretary = new();
	private string officeMessageTaker;

	public bool HasSecretary => secretary.PaidThrough.HasValue && OfficeEmployee is { Paused: false };
	public bool SecretaryUnlocked => secretary.Unlocked;
	public string SecretaryPayday => secretary.PaidThrough is int day ? LocalSceneRoomService.Date(day).ToHeadlineString() : null;
	public IReadOnlyList<SecretarySlip> SecretarySlips => secretary.Slips;
	public int RecentRepeatCalls => secretary.RepeatOrders.Count(e => SceneDay - e.Day < RepeatOrderEvidenceDays);
	public int RecentLostRepeatCopies => secretary.RepeatOrders.Where(e => e.Lost && SceneDay - e.Day < RepeatOrderEvidenceDays).Sum(e => e.Quantity);
	public float OfficeFinalWagesOwed => secretary.FinalWagesOwed;

	public void DismissSecretary() => DismissSecretary(out _);
	public bool DismissSecretary(out string message) {
		if (OfficeEmployee == null) { message = "There's nobody at the desk to release."; return false; }
		if (!RequireOfficeStaffAction(out message)) return false;
		string name = OfficeEmployee.Person.Name;
		AdvanceOfficeWork(OfficeNow);
		EndFrontDesk("was released");
		Note("The desk will be empty while you're on the road. Any unfinished mailing stays in the office.");
		message = secretary.FinalWagesOwed > 0 ? $"{name} has been released. You owe ${secretary.FinalWagesOwed:F2} in final wages." : $"{name} has been released and paid up.";
		Changed?.Invoke();
		return true;
	}

	public void FileSecretarySlip(string id) {
		if (!AtHome || secretary.Slips.RemoveAll(s => s.Id == id) == 0) return;
		Changed?.Invoke();
	}

	private void PayFinalOfficeWages() {
		if (secretary.FinalWagesOwed <= 0 || Label.cashReserves < secretary.FinalWagesOwed) return;
		OfficeExpense(secretary.FinalWagesOwed);
		Note($"Paid ${secretary.FinalWagesOwed:F2} in final office wages.");
		secretary.FinalWagesOwed = 0;
	}

	private void SecretaryAtDawn() {
		Office.ExpiredCallbacks += Office.OrderMessages.RemoveAll(m => m.Deadline <= OfficeNow);
		secretary.RepeatOrders.RemoveAll(e => SceneDay - e.Day >= RepeatOrderEvidenceDays);
		PayFinalOfficeWages();
		StaffLeaveAtDawn();
		BackRoomAtDawn();
		if (secretary.Search?.ReadyDay == SceneDay) {
			Note("The front desk applications came in. Look under STAFF.");
			FlagSkipStop("Office applications arrived", EventType.Reminder);
		}
		if (OfficeEmployee is not { Paused: false } employee || secretary.PaidThrough is not int day || day > SceneDay) return;
		var check = OfficeCheckDue(employee, day, employee.Guarantee, employee.ExtraMinutes, employee.Strain);
		employee.Strain = check.Strain;
		if (OwnsFixture(OfficeFixture.AirConditioner) && employee.Strain > 0 && employee.ExtraMinutes > 0 &&
			LocalSceneRoomService.Date(SceneDay).month is >= 6 and <= 8) employee.Strain--;
		if (employee.Strain >= 6) employee.AllowExtra = false;
		bool affordable = Label.cashReserves >= check.Total;
		if (affordable) IssueOfficeCheck(employee, day, check.Base, check.Extras);
		employee.PettySpent = 0f;
		bool notice = affordable && GivesNotice(employee, check.Strain);
		if (notice) GiveNotice(employee);
		if (check.NeedsAgreement && !notice && employee.NoticeDay == 0 || !affordable) {
			secretary.PaidThrough = day;
			employee.Paused = true;
			employee.PausedDay = SceneDay;
			employee.Arrears = affordable ? 0 : check.Total;
			employee.ExtraMinutes = 0;
			Note($"{employee.Person.Name} is off the schedule until you settle the next agreement under STAFF.");
			FlagSkipStop("Office payroll needs your signature", EventType.Reminder);
			return;
		}
		employee.Guarantee = check.Guarantee;
		if (check.Total > 0) Note($"Paid {employee.Person.Name} ${check.Total:F2} for office work.");
		NotePromotion(null);
		if (employee.Strain >= 4) Note($"{employee.Person.Name} asks for a lighter week.");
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

	private bool TrySecretaryAnswer(PendingRing ring, int minute, int line) {
		int instant = ring.Day * MinutesPerDay + minute;
		if (!SecretaryShiftAt(ring.Day, minute, out _) || secretary.BusyUntil > instant || PhonesYield(ring.Day)) return false;
		CaptureOfficeCall(ring, minute, OfficeEmployee.Person.Name);
		secretary.BusyUntil = instant + (ring.Kind == RingKind.Visit ? 2 : PickUpMinutes);
		OccupyOfficeLine(line, secretary.BusyUntil);
		return true;
	}

	private void CaptureOfficeCall(PendingRing ring, int minute, string name) {
		var card = new CallerCard { AtTheDoor = ring.Kind == RingKind.Visit };
		// An offer taken yesterday can be reported, but yesterday's deadline still applies.
		if (ring.Kind == RingKind.BookerSlot && ring.Day != SceneDay) {
			var room = SceneRoomCatalog.Get(ring.RoomId);
			card.From = room?.ContactName ?? "A booker";
			card.Said = $"A set opened at {room?.Name ?? "the room"}.";
			card.After = "The set went to the next name.";
			RingsAnswered++;
		} else {
			var previousCard = lastCallerCard;
			try {
				officeMessageTaker = name;
				lastCallerCard = card;
				AnswerRing(ring, answeredMinute: minute);
			} finally {
				officeMessageTaker = null;
				lastCallerCard = previousCard;
			}
		}
		if (ring.Kind == RingKind.Decision && !DecisionCallCanRing(ring)) card.After = "The reply deadline passed.";
		if (card.Said != null) {
			string deadline = ring.Kind == RingKind.Account && GetStop(ring.StopId) is { } stop && HasOpenCall(stop.StopId, ring.RecordId)
				? $"They asked for {ring.Qty:N0} on {IncomingOrderTerms(ring.StopId, ring.Consignment)}. See the order below."
				: card.After;
			secretary.Slips.Insert(0, new() { Id = $"slip|{ring.Day}|{minute}|{RingIdentity(ring)}", From = card.From, Text = card.Said, Deadline = deadline,
				Day = ring.Day, Minute = minute, TakenBy = name, StopId = ring.StopId, RecordId = ring.RecordId,
				DecisionCallId = card.DecisionCallId });
		}
	}

	private SecretarySaveData CaptureSecretary() => new() { OfficeVersion = 2, PaidThrough = secretary.PaidThrough, HiredDay = secretary.HiredDay, Unlocked = secretary.Unlocked,
		Slips = secretary.Slips.Select(s => s with { }).ToList(), RepeatOrders = secretary.RepeatOrders.Select(e => e with { }).ToList(),
		Employee = OfficeEmployee is { } e ? e with { Person = e.Person with { }, Practice = e.Practice?.ToList() ?? new(),
			Duties = e.Duties?.ToList(), Authority = e.Authority?.ToList() } : null,
		Search = secretary.Search is { } s ? s with { Applicants = s.Applicants.Select(a => a with { }).ToList() } : null,
		Mailing = secretary.Mailing is { } m ? m with { Stations = m.Stations.ToList() } : null,
		WorkCursor = secretary.WorkCursor, BusyUntil = secretary.BusyUntil, FinalWagesOwed = secretary.FinalWagesOwed,
		Account = Office with { StationCalls = new(Office.StationCalls), RecentDialogueIds = Office.RecentDialogueIds.ToList(), OnceOnlyDialogueIds = Office.OnceOnlyDialogueIds.ToList(), Tolls = Office.Tolls.ToList(), MoreLinesUntil = Office.MoreLinesUntil.ToList(), OrderMessages = Office.OrderMessages.ToList(),
			Proofs = Office.Proofs.ToList(), Introductions = Office.Introductions.ToList(), TermsDrafts = Office.TermsDrafts.ToList(),
			HouseTerms = Office.HouseTerms.ToList(), Rehearsals = Office.Rehearsals.ToList(), CashOnly = Office.CashOnly.ToList(), Shipments = Office.Shipments.ToList(), Returns = Office.Returns.ToList(),
			PickTickets = Office.PickTickets.Select(t => t with { }).ToList(), Released = Office.Released.ToList(),
			Crew = Office.Crew.Select(CopyCrew).ToList(),
			CrewSearch = Office.CrewSearch is { } c ? c with { Applicants = c.Applicants.Select(CopyCrew).ToList() } : null,
			Claims = Office.Claims.ToList(), ShortPayments = Office.ShortPayments.Select(p => p with { }).ToList(),
			Papers = Office.Papers.ToList(), Checks = Office.Checks.Select(c => c with { }).ToList(),
			PianoContract = Office.PianoContract?.Copy(), UnsignedDates = Office.UnsignedDates.Select(c => c.Copy()).ToList(),
			RenewalPaper = Office.RenewalPaper == null ? null : Office.RenewalPaper with { }, DistributorAccounts = Office.DistributorAccounts.Select(a => a with { }).ToList(), Letters = Office.Letters.Select(l => l with { Body = l.Body?.ToList() ?? new() }).ToList(), Field = CopyField(Office.Field), Catalog = CopyCatalog(Office.Catalog), Legal = CopyLegal(Office.Legal) } };

	private static OfficeCrewMember CopyCrew(OfficeCrewMember member) =>
		member with { Skills = member.Skills.ToList(), Practice = member.Practice?.ToList() ?? new() };

	private void RestoreSecretary(SecretarySaveData saved) {
		secretary = saved ?? new();
		secretary.Slips ??= new();
		secretary.RepeatOrders ??= new();
		secretary.Account ??= new();
		var account = Office;
		account.StationCalls = new(account.StationCalls ?? new());
		account.RecentDialogueIds = account.RecentDialogueIds ?? new();
		account.OnceOnlyDialogueIds = account.OnceOnlyDialogueIds ?? new();
		account.Tolls ??= new();
		account.OrderMessages ??= new();
		account.Proofs ??= new();
		account.Introductions ??= new();
		account.TermsDrafts ??= new();
		account.HouseTerms ??= new();
		account.CashOnly ??= new();
		account.Rehearsals ??= new();
		account.Shipments ??= new();
		account.Returns ??= new();
		account.PickTickets ??= new();
		account.Released ??= new();
		account.Crew ??= new();
		account.Claims ??= new();
		account.ShortPayments ??= new();
		account.Papers ??= new();
		account.Checks ??= new();
		account.Letters ??= new();
		account.DistributorAccounts ??= new();
		account.UnsignedDates ??= new();
		account.Field ??= new();
		account.Catalog ??= new();
		account.Legal ??= new();
		account.MoreLinesUntil ??= new();
		if (secretary.OfficeVersion < 2) account.StorageGrace = -1;
		if (secretary.OfficeVersion == 0 && secretary.BusyUntil > 0) account.LineOneUntil = secretary.BusyUntil;
		if (secretary.PaidThrough.HasValue && OfficeEmployee == null) {
			secretary.Employee = new() { Person = new() { Id = "office-incumbent", Name = "Ruth Bell", Shift = OfficeShift.Legacy, Wage = SecretaryWeeklyWage },
				StartDay = secretary.HiredDay, Guarantee = SecretaryWeeklyWage };
			secretary.WorkCursor = SceneDay * MinutesPerDay + NowMinute;
		}
		secretary = CaptureSecretary();
		if (Label != null) Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
	}

	private float ForecastSecretaryWagesBy(int day, float cash) {
		var payroll = OfficePayrollForecast();
		return ForecastOfficeChecks(ref payroll, day, cash);
	}

	private record struct OfficeForecast(int? Due, float Guarantee, int Minutes, int Strain, float FinalWages, int CrewCounted);
	private OfficeForecast OfficePayrollForecast() => new(secretary.PaidThrough, OfficeEmployee?.Guarantee ?? 0f,
		OfficeEmployee?.ExtraMinutes ?? 0, OfficeEmployee?.Strain ?? 0, secretary.FinalWagesOwed, SceneDay);

	private static (float Guarantee, float Base, float Extras, float Total, int Strain, bool NeedsAgreement) OfficeCheckDue(
		OfficeEmployment employee, int due, float guarantee, int minutes, int strain) {
		int nextStrain = minutes == 0 ? Math.Max(0, strain - 2) : strain + (minutes + 299) / 300;
		float extras = Money(minutes * guarantee * 1.5f / OfficeWeeklyMinutes(employee.Person.Shift)) + employee.Arrears;
		float renewal = OfficeGuaranteeAt(employee with { Guarantee = guarantee }, due);
		float earned = OfficeBaseDue(employee, due, guarantee);
		return (renewal, earned, extras, earned + extras, nextStrain, employee.Person.Shift == OfficeShift.Legacy || nextStrain >= 8);
	}

	/// <summary>The one dated walk through the paydays ahead. <paramref name="lines"/>, when given, receives each payment
	/// the total is made of, and each the cash wouldn't reach (marked, and left out of the total).</summary>
	private float ForecastOfficeChecks(ref OfficeForecast payroll, int through, float cash, List<CashLine> lines = null) {
		float total = 0f;
		if (through > SceneDay && payroll.FinalWages > 0) {
			bool covered = cash >= payroll.FinalWages;
			lines?.Add(new(CashKind.FinalWages, "Final wages owed", payroll.FinalWages, LocalSceneRoomService.Date(SceneDay + 1), !covered));
			if (covered) {
				total = payroll.FinalWages;
				payroll.FinalWages = 0f;
			}
		}
		if (through > payroll.CrewCounted) {
			total += ForecastCrewPay(payroll.CrewCounted, through, cash - total, lines);
			total += ForecastSignedCosts(payroll.CrewCounted, through, cash - total, lines);
			payroll.CrewCounted = through;
		}
		if (OfficeEmployee is not { Paused: false } employee) return total;
		while (payroll.Due is int payday && payday <= through) {
			var check = OfficeCheckDue(employee, payday, payroll.Guarantee, payroll.Minutes, payroll.Strain);
			bool covered = cash - total >= check.Total;
			var date = LocalSceneRoomService.Date(payday);
			if (check.Base > 0) lines?.Add(new(CashKind.Wages, $"{employee.Person.Name}, pay", check.Base, date, !covered));
			if (check.Extras > 0) lines?.Add(new(CashKind.Extras, $"{employee.Person.Name}, extra hours", check.Extras, date, !covered));
			if (!covered) { payroll.Due = null; break; }
			total += check.Total;
			if (check.NeedsAgreement) { payroll.Due = null; break; }
			payroll = payroll with { Due = payday + 7, Guarantee = check.Guarantee, Minutes = 0, Strain = check.Strain };
		}
		return total;
	}
}
