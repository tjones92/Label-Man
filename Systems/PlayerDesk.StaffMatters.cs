using System;
using System.Collections.Generic;
using System.Linq;

public enum OfficeReviewKind { Books, Agreement }
public sealed record OfficeReview(OfficeReviewKind Kind, int Day, int ReadyDay, float Fee);

/// <summary>The office manager, a local accountant or attorney for one defined review, and leaving: notice, resignation
/// and the dated paper each leaves behind (directive §3, §7). Player-side only; keyed hashes, no RNG draws.</summary>
public partial class PlayerDesk {
	private const int ManagerWage = 86, ManagerWeeks = 8, UnpaidQuitDays = 14, NoticeDays = 7, ReviewDays = 3;

	// ---- The office manager -----------------------------------------------------------------------------------------

	private bool IsManagerWage(OfficeApplicant person) =>
		OfficeWeeklyMinutes(person.Shift) >= 2100 && person.Shift != OfficeShift.Legacy &&
		person.Wage >= MathF.Round(ManagerWage * OfficeWageIndex(Label.homeCityId), MidpointRounding.AwayFromZero);

	public string OfficeJobTitle(OfficeEmployment employee) => employee == null ? "Secretary"
		: employee.Manager ? "Office manager" : OfficeWeeklyMinutes(employee.Person.Shift) < 2100 ? "Typist" : "Secretary";
	public string ApplicantTitle(OfficeApplicant person) => IsManagerWage(person) ? "Office manager"
		: OfficeWeeklyMinutes(person.Shift) < 2100 ? "Typist" : "Secretary";

	public bool OfficeManagerOnStaff => OfficeEmployee is { Manager: true, Paused: false } e && SceneDay >= e.StartDay;
	private string ManagerName => OfficeManagerOnStaff ? OfficeEmployee.Person.Name : null;

	public float ManagerPromotionWage => OfficeEmployee is { } e
		? Math.Max(MathF.Round(ManagerWage * OfficeWageIndex(Label.homeCityId), MidpointRounding.AwayFromZero), e.Guarantee + 5f) : 0f;

	public string ManagerBlock() =>
		OfficeEmployee is not { Paused: false } e || e.Manager ? "There's nobody to appoint."
		: OfficeWeeklyMinutes(e.Person.Shift) < 2100 ? "The job is a full week."
		: e.WeeksPaid < ManagerWeeks ? $"{e.Person.Name} needs {ManagerWeeks} paid weeks here."
		: e.Person.Bookkeeping < 6 ? $"{e.Person.Name} isn't up to keeping the register."
		: null;

	public bool AppointOfficeManager(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (ManagerBlock() is { } block) { message = block; return false; }
		var employee = OfficeEmployee;
		employee.Guarantee = ManagerPromotionWage;
		employee.Manager = true;
		message = $"{employee.Person.Name} is office manager at ${employee.Guarantee:F2} a week. Contracts still take your signature.";
		AddOfficePaper("Appointment", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>With the card for it, a manager books the Saturday man when the cartons pile up.</summary>
	private void ApplyRelief() {
		if (!OfficeManagerOnStaff || !CardAllows(OfficeAuthority.Relief) || Office.Packer != null || Office.PickTickets.Count < 3 ||
			OfficeCrew(OfficeRole.ShippingClerk) is { Paused: false }) return;
		var shift = OfficePackerQuote();
		if (Label.cashReserves < shift.Pay) return;
		OfficeExpense(shift.Pay);
		Office.Packer = shift;
		string text = $"{ManagerName} booked {shift.Name} for {LocalSceneRoomService.Date(shift.Day).ToHeadlineString()}, ${shift.Pay:F2}: three tickets waiting.";
		AddOfficePaper("Saturday shift", text);
		Note(text);
	}

	// ---- One defined review -----------------------------------------------------------------------------------------

	public OfficeReview ReviewOut => Office.Review;
	public float ReviewFee(OfficeReviewKind kind) =>
		35f + (int)(OfficeUnit($"{BandLife.WorldSeed}|review|{Label.labelId}|{(int)kind}|{SceneDay / 7}") * 26);

	public string ReviewBlock(OfficeReviewKind kind) =>
		Office.Review != null ? "One review is out already."
		: kind == OfficeReviewKind.Books && Office.ShortPayments.Count == 0 ? "Nothing in the books is in dispute."
		: kind == OfficeReviewKind.Agreement && RenewalPaper is not { Signed: false } ? "There's no new agreement to read."
		: null;

	public bool OrderReview(OfficeReviewKind kind, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (ReviewBlock(kind) is { } block) { message = block; return false; }
		float fee = ReviewFee(kind);
		if (Label.cashReserves < fee) { message = $"The fee is ${fee:F0}."; return false; }
		OfficeExpense(fee);
		Office.Review = new(kind, SceneDay, OfficeBusinessDay(SceneDay, ReviewDays), fee);
		string who = kind == OfficeReviewKind.Books ? "An accountant" : "An attorney";
		message = $"{who} has it, ${fee:F0}. An answer by {LocalSceneRoomService.Date(Office.Review.ReadyDay).ToHeadlineString()}.";
		AddOfficePaper("Engagement letter", message);
		Changed?.Invoke();
		return true;
	}

	private void DeliverReviewAtDawn() {
		if (Office.Review is not { } review || SceneDay < review.ReadyDay) return;
		Office.Review = null;
		string title, text;
		if (review.Kind == OfficeReviewKind.Books) {
			var twice = new List<string>();
			foreach (var item in Office.ShortPayments.Where(s => s.FlaggedBy == null && OfficeUnit($"{BandLife.WorldSeed}|twice|{s.Id}") < DuplicateDeductionChance)) {
				item.FlaggedBy = "The accountant";
				twice.Add($"{item.House}, ${item.Owed:F2}");
			}
			title = "Accountant's report";
			text = $"{Plural.Of(Office.ShortPayments.Count, "open deduction")} matched against the invoices. " +
				(twice.Count == 0 ? "None has been taken twice that wasn't already marked." : $"Taken twice: {string.Join("; ", twice)}. Contest it.");
		} else {
			title = "Attorney's letter";
			if (RenewalPaper is not { } paper || Label.activeDeal is not { } deal) text = "The agreement had closed before the letter was written.";
			else {
				bool hit = CompetitorManager.Instance?.LabelHasRecentTop40(Label) == true;
				text = $"Their paper takes {paper.MarginSkim:P0}; the one in force takes {deal.marginSkim:P0}. " +
					(!RenewalIsHarder ? "It is no harder than what you have."
						: hit ? "Ask for the old terms: you've had a record on the chart and they will give them."
						: "It is harder. Ask for the old terms; expect a refusal about two times in three.") +
					(paper.BuyOut > 0f ? $" The offer to buy the label, ${paper.BuyOut:N0}, is separate and nothing obliges you." : "");
			}
		}
		AddOfficePaper(title, text);
		Note($"{title} came in. {text}");
		FlagSkipStop($"{title} arrived", EventType.Reminder);
	}

	// ---- Notice and resignation -------------------------------------------------------------------------------------

	private void RecordDeparture(string name, string how, float owed, string unfinished) {
		KnowerLeft(name);
		string text = $"{name} {how} {LocalSceneRoomService.Date(SceneDay).ToHeadlineString()}. ${owed:F2} owed for days worked. " +
			$"Keys returned; nothing more goes out on their say-so.{(unfinished.Length > 0 ? $" Left on the desk: {unfinished}." : "")}";
		AddOfficePaper(how == "was released" ? "Release" : "Resignation", text);
		Office.Introductions.RemoveAll(o => o.Staff == name);
		Note(text);
	}

	private string UnfinishedDeskWork() {
		var left = new List<string>();
		if (secretary.Mailing != null) left.Add("a mailing in the tray");
		if (secretary.Slips.Count > 0) left.Add(Plural.Of(secretary.Slips.Count, "message slip"));
		if (Office.PickTickets.Count > 0) left.Add(Plural.Of(Office.PickTickets.Count, "pick ticket"));
		return string.Join(", ", left);
	}

	/// <summary>Takes the front desk off the books: days and extras worked are owed, authority ends at once.</summary>
	private void EndFrontDesk(string how) {
		var employee = OfficeEmployee;
		float owed = AccruedOfficeBase(employee) + OfficeExtraPay(employee);
		secretary.FinalWagesOwed += owed;
		secretary.Employee = null;
		secretary.PaidThrough = null;
		secretary.BusyUntil = 0;
		RecordDeparture(employee.Person.Name, how, owed, UnfinishedDeskWork());
		PayFinalOfficeWages();
	}

	/// <summary>Notice runs out, or two weeks go by with a check unpaid.</summary>
	private void StaffLeaveAtDawn() {
		if (OfficeEmployee is { } employee) {
			if (employee.NoticeDay > 0 && SceneDay >= employee.NoticeDay) EndFrontDesk("left at the end of the notice");
			else if (employee.Paused && employee.Arrears > 0f && employee.PausedDay > 0 && SceneDay - employee.PausedDay >= UnpaidQuitDays)
				EndFrontDesk("quit unpaid");
		}
		foreach (var member in Office.Crew.Where(m => m.Paused && m.Arrears > 0f && m.PausedDay > 0 && SceneDay - m.PausedDay >= UnpaidQuitDays).ToArray()) {
			secretary.FinalWagesOwed += member.Arrears;
			Office.Crew.Remove(member);
			RecordDeparture(member.Name, "quit unpaid", member.Arrears, "");
			PayFinalOfficeWages();
		}
	}

	/// <summary>Somebody worn right down who has no great tie to the place gives a week's notice instead of asking for a
	/// shorter one.</summary>
	private bool GivesNotice(OfficeEmployment employee, int strain) =>
		strain >= 8 && employee.NoticeDay == 0 && employee.Person.Shift != OfficeShift.Legacy && employee.Person.Loyalty is > 0 and <= 4;

	private void GiveNotice(OfficeEmployment employee) {
		employee.NoticeDay = SceneDay + NoticeDays;
		employee.AllowExtra = false;
		string text = $"{employee.Person.Name} gives a week's notice. The last day is {LocalSceneRoomService.Date(employee.NoticeDay - 1).ToHeadlineString()}.";
		AddOfficePaper("Notice", text);
		Note(text);
		FlagSkipStop("The front desk gave notice", EventType.Reminder);
	}
}
