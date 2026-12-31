using System;
using System.Collections.Generic;
using System.Linq;

public enum OfficeRecruitingSource { Neighborhood, Classified, Agency, Trade }
public enum OfficeShift { Morning, Afternoon, FullWeek, TuesdaySaturday, ShortFullWeek, Legacy }

public sealed record OfficeApplicant {
	[System.Text.Json.Serialization.JsonIgnore]
	public bool Female => People.IsWoman(Name);
	public string Id { get; set; }
	public string Name { get; set; }
	public string LastJob { get; set; }
	public string Reference { get; set; }
	public string Trait { get; set; }
	public OfficeShift Shift { get; set; }
	public float Wage { get; set; }
	public float SigningBonus { get; set; }
	public int Switchboard { get; set; }
	public int Bookkeeping { get; set; }
	public int AdminSpeed { get; set; }
	public int BackroomGrit { get; set; }
	public int Loyalty { get; set; }
	public bool ReferenceChecked { get; set; }
}

public sealed record OfficeSearch {
	public int ReadyDay { get; set; }
	public List<OfficeApplicant> Applicants { get; set; } = new();
}

public sealed record OfficeEmployment {
	public OfficeApplicant Person { get; set; }
	public int StartDay { get; set; }
	public float Guarantee { get; set; }
	public bool MailingFirst { get; set; }
	public bool AllowExtra { get; set; }
	public bool KeySetTrained { get; set; }
	/// <summary>When lunch starts, if it has been moved off noon.</summary>
	public int LunchMinute { get; set; }
	public List<OfficeDuty> Duties { get; set; }
	/// <summary>Null until the owner countersigns a card.</summary>
	public List<OfficeAuthority> Authority { get; set; }
	public float ExpenseLimit { get; set; }
	public float PettySpent { get; set; }
	public bool Manager { get; set; }
	/// <summary>The day notice runs out, and the day an unpaid check took them off the schedule.</summary>
	public int NoticeDay { get; set; }
	public int PausedDay { get; set; }
	public int ExtraMinutes { get; set; }
	public int ProductiveMinutes { get; set; }
	public int Strain { get; set; }
	public float Arrears { get; set; }
	public bool Paused { get; set; }
	public OfficePayStub LastCheck { get; set; }
	public int WeeksPaid { get; set; }
	public List<OfficeAssignment> Practice { get; set; } = new();
	public bool PromotionNoted { get; set; }
}

public sealed record OfficePayStub(int Day, int CoversFrom, float Guarantee, float Extras);

public partial class PlayerDesk {
	private const int MinutesPerDay = 1440;
	private const int MaxOfficeExtraMinutes = 15 * 60;
	/// <summary>Somebody from around town who answers the ad. Nobody shares a first name with another applicant or
	/// with someone already in the office, since staff sign their notes by it.</summary>
	private string ApplicantName(string key, float women, IEnumerable<string> applicants) {
		var taken = applicants.Concat(Office.Crew.Select(c => c.Name)).Append(OfficeEmployee?.Person?.Name).Where(n => n != null).ToList();
		for (int again = 0; ; again++) {
			string id = $"{key}|{again}|person";
			var name = People.Named(id, "clerical", Label.homeCityId, female: MixedUnit(id + "|woman") < women, young: MixedUnit(id + "|young") < .6);
			if (!taken.Any(t => t.StartsWith(name.First + " ", StringComparison.Ordinal))) return name.Full;
		}
	}

	public OfficeEmployment OfficeEmployee => secretary.Employee;
	public OfficeSearch OfficeRecruitment => secretary.Search is { } s && SceneDay < s.ReadyDay + 7 ? s : null;
	public bool TypistSearchUnlocked => Label != null && FirstDeliveredSingleId() != null;
	public int OfficeScheduledHours => OfficeEmployee is { } employee ? OfficeWeeklyMinutes(employee.Person.Shift) / 60 : 0;
	public bool OfficeStaffOnDuty => SecretaryShiftAt(SceneDay, NowMinute, out _);
	public bool OfficeStaffKnowsHold => OfficeEmployee is { } employee && (employee.KeySetTrained || employee.Person.Switchboard >= 7);
	public string OfficeCoverageToday {
		get {
			if (OfficeEmployee is not { Paused: false } employee || secretary.PaidThrough is not int paid ||
				SceneDay < employee.StartDay || SceneDay >= paid || !OfficeWorkingDay(SceneDay, employee.Person.Shift))
				return "Owner covers the desk today.";
			var (start, lunch, resume, end) = ShiftHoursFor(employee);
			string breakText = resume > lunch ? $" · Lunch {ClockText(lunch)}–{ClockText(resume)}" : "";
			return $"Today {ClockText(start)}–{ClockText(end)}{breakText}";
		}
	}
	public float NextOfficeCheck => secretary.PaidThrough is int due && OfficeEmployee is { } employee && employee.Person.Shift != OfficeShift.Legacy
		? OfficeBaseDue(employee, due, employee.Guarantee) + OfficeExtraPay(employee) : 0f;
	public static float OfficeRecruitingFee(OfficeRecruitingSource source) => source switch {
		OfficeRecruitingSource.Classified => 15f,
		OfficeRecruitingSource.Agency => 60f,
		_ => 0f
	};

	private bool RequireOfficeStaffAction(out string message) {
		if (IsGameOver) { message = GameOverReason; return false; }
		if (onTheOfficeLine) { message = string.Empty; return true; }
		return RequireHome(out message);
	}

	private RolodexEntry OfficeTradeReference() => Rolodex.FirstOrDefault(e =>
		e.state >= DiscoveryState.Introduced);
	public bool OfficeTradeSearchUnlocked => SecretaryUnlocked && OfficeTradeReference() != null;
	private const float OfficeTradeSigningBonus = 75f;

	public bool StartOfficeSearch(OfficeRecruitingSource source, bool partTime, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (!Enum.IsDefined(source) || (partTime ? !TypistSearchUnlocked : !SecretaryUnlocked) ||
			source == OfficeRecruitingSource.Trade && !OfficeTradeSearchUnlocked) {
			message = "That search isn't open yet.";
			return false;
		}
		if (OfficeEmployee != null || OfficeRecruitment != null) {
			message = "The front desk already has an employee or an open search.";
			return false;
		}
		float fee = OfficeRecruitingFee(source);
		if (Label.cashReserves < fee) { message = $"The search costs ${fee:N0}."; return false; }

		string key = $"{BandLife.WorldSeed}|office|{Label.labelId}|{SceneDay}|{(int)source}|{partTime}";
		int Pick(string tag, int slots) => (int)(StableUnit(key + "|" + tag) * slots);
		// Per-applicant tags differ only in the closing index.
		int PickFor(string tag, int applicant, int slots) => (int)(MixedUnit($"{key}|{tag}{applicant}") * slots);
		var search = new OfficeSearch { ReadyDay = SceneDay + 7 };
		int number = 2 + Pick("pool", 2);
		string tradeContact = source == OfficeRecruitingSource.Trade ? OfficeTradeReference()?.displayName : null;
		for (int i = 0; i < number; i++) {
			OfficeShift shift = partTime ? (i % 2 == 0 ? OfficeShift.Morning : OfficeShift.Afternoon)
				: i == 1 ? OfficeShift.TuesdaySaturday
				: i == 0 && Label.homeCityId == "new_york" ? OfficeShift.ShortFullWeek : OfficeShift.FullWeek;
			int skill = source switch { OfficeRecruitingSource.Agency => 7, OfficeRecruitingSource.Trade => 6, _ => 4 };
			float baseWage = partTime ? 20 + PickFor("wage", i, 11)
				: source == OfficeRecruitingSource.Agency && i == 0 ? 86 + PickFor("wage", i, 10)
				: 50 + (skill - 4) * 6 + PickFor("wage", i, 16);
			int Score(string stat, int baseline) => Math.Clamp(baseline + PickFor(stat, i, 4), 1, 10);
			search.Applicants.Add(new OfficeApplicant {
				Id = $"office-{SceneDay}-{(int)source}-{i}",
				Name = ApplicantName($"{key}|{i}", .65f, search.Applicants.Select(a => a.Name)),
				LastJob = source switch { OfficeRecruitingSource.Agency => "Business school typing pool", OfficeRecruitingSource.Trade => "Local trade office", OfficeRecruitingSource.Classified => "Department store office", _ => "Neighborhood shop counter" },
				Reference = tradeContact ?? (source == OfficeRecruitingSource.Agency ? "Placement secretary" : "Former supervisor"),
				Trait = RollTraits($"{key}|{i}", MusicFanTrait, NoLiftingTrait, NightDispatcherTrait, ChatterboxTrait, SharpReturnsTrait),
				Shift = shift,
				SigningBonus = source == OfficeRecruitingSource.Trade ? OfficeTradeSigningBonus : 0f,
				Wage = MathF.Round(baseWage * OfficeWageIndex(Label.homeCityId), MidpointRounding.AwayFromZero),
				Switchboard = Score("phone", skill), Bookkeeping = Score("books", skill), AdminSpeed = Score("admin", skill),
				BackroomGrit = Score("grit", 10 - skill), Loyalty = Score("loyal", 10 - skill)
			});
		}
		OfficeExpense(fee);
		secretary.Search = search;
		message = $"Replies are due {LocalSceneRoomService.Date(search.ReadyDay).ToHeadlineString()}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public float OfficeApplicantGuarantee(OfficeApplicant applicant) =>
		OfficeGuaranteeAt(new OfficeEmployment { Person = applicant, Guarantee = applicant.Wage }, NextOfficeStart(applicant.Shift));

	public float OfficeApplicantSigningCost(OfficeApplicant applicant) =>
		applicant.SigningBonus;

	public int OfficeApplicantStart(OfficeApplicant applicant) => NextOfficeStart(applicant.Shift);

	public bool CheckOfficeReference(string id, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var search = OfficeRecruitment;
		var candidate = search != null && SceneDay >= search.ReadyDay ? search.Applicants.Find(a => a.Id == id) : null;
		if (candidate == null || candidate.ReferenceChecked) { message = "That reference has already been checked or the application closed."; return false; }
		if (!TakeOfficePhoneTime(15)) { message = "The reference call needs a free line and 15 minutes."; return false; }
		candidate.ReferenceChecked = true;
		message = candidate.Switchboard >= 7
			? "The reference confirmed experience putting a caller on hold at a key set."
			: "The reference confirmed ordinary rotary coverage. They had no key set.";
		Changed?.Invoke();
		return true;
	}

	public bool SignOfficeEmployment(string applicantId, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var search = OfficeRecruitment;
		var person = search != null && SceneDay >= search.ReadyDay ? search.Applicants.Find(a => a.Id == applicantId) : null;
		if (person == null || OfficeEmployee != null) { message = "That application is no longer open."; return false; }
		if (OfficeStaffCount >= PremisesStaffCap(OfficePremisesLevel)) { message = "There's no place left for another person in this office."; return false; }
		float cost = OfficeApplicantSigningCost(person);
		if (Label.cashReserves < cost) { message = $"Signing requires ${cost:F2} in cash."; return false; }
		int start = NextOfficeStart(person.Shift);
		var employee = new OfficeEmployment { Person = person, StartDay = start, Guarantee = OfficeApplicantGuarantee(person),
			Manager = IsManagerWage(person) };
		OfficeExpense(cost);
		secretary.Employee = employee;
		secretary.Search = null;
		secretary.HiredDay = start;
		secretary.WorkCursor = SceneDay * MinutesPerDay + NowMinute;
		secretary.BusyUntil = secretary.WorkCursor;
		// Wages are paid after the week is worked, never at signing (the usual 1960 practice; staff directive §3).
		// The cash sheet shows the first payday as committed, so a hire still has to be reckoned for.
		secretary.PaidThrough = start + 7;
		message = $"{person.Name} starts {LocalSceneRoomService.Date(start).ToHeadlineString()}. First payday is {SecretaryPayday}.";
		AddOfficePaper("Letter of employment", EmploymentLetter(employee));
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool SetOfficeInstructions(bool mailingFirst, bool allowExtra, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficeEmployee is not { Paused: false } employee || employee.Person.Shift == OfficeShift.Legacy) {
			message = "There is no signed schedule to change.";
			return false;
		}
		if (allowExtra && employee.Strain >= 6) { message = "The office needs a week off overtime."; return false; }
		OrderMailAndPhones(employee, mailingFirst);
		employee.AllowExtra = allowExtra;
		message = "The new office instructions are on file.";
		Changed?.Invoke();
		return true;
	}

	public static readonly int[] LunchChoices = { 11 * 60, 11 * 60 + 30, 12 * 60, 12 * 60 + 30, 13 * 60 };

	private static (int Start, int Lunch, int Resume, int End) ShiftHoursFor(OfficeEmployment employee) {
		var (start, lunch, resume, end) = OfficeShiftHours(employee.Person.Shift);
		return employee.LunchMinute > 0 && resume > lunch ? (start, employee.LunchMinute, employee.LunchMinute + resume - lunch, end)
			: (start, lunch, resume, end);
	}

	/// <summary>Null when the shift has no lunch break to move.</summary>
	public int? OfficeLunchMinute => OfficeEmployee is { Paused: false } e && ShiftHoursFor(e) is var h && h.Resume > h.Lunch ? h.Lunch : null;

	public bool SetOfficeLunch(int minute, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficeLunchMinute == null || !LunchChoices.Contains(minute)) { message = "There is no lunch break on that schedule to move."; return false; }
		OfficeEmployee.LunchMinute = minute;
		var (_, lunch, resume, _) = ShiftHoursFor(OfficeEmployee);
		message = $"{OfficeEmployee.Person.Name} now takes lunch {ClockText(lunch)}–{ClockText(resume)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool TrainOfficeKeySet(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		const int minutes = 15;
		if (!OfficeKeySet || OfficeStaffKnowsHold || !OfficeStaffOnDuty || secretary.BusyUntil > OfficeNow ||
			!SecretaryShiftAt(SceneDay, NowMinute + minutes - 1, out _) || !TimeManager.Instance.CanAffordMinutes(minutes)) {
			message = "Training needs a working key set and fifteen minutes of staffed coverage.";
			return false;
		}
		secretary.BusyUntil = OfficeNow + minutes;
		Office.OwnerBusyUntil = secretary.BusyUntil;
		DeskSpendMinutes(minutes);
		OfficeEmployee.KeySetTrained = true;
		message = $"{OfficeEmployee.Person.Name} practiced hold and line selection.";
		Changed?.Invoke();
		return true;
	}

	public bool ResumeOfficeEmployment(OfficeShift shift, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficeEmployee is not { Paused: true } employee ||
			(employee.Strain >= 8 && OfficeWeeklyMinutes(shift) >= OfficeWeeklyMinutes(employee.Person.Shift)) ||
			(shift != employee.Person.Shift && shift is not (OfficeShift.Morning or OfficeShift.Afternoon)) || shift == OfficeShift.Legacy) {
			message = "There isn't a new agreement to sign.";
			return false;
		}
		int start = NextOfficeStart(shift);
		var terms = employee.Person with { Shift = shift, Wage = shift != employee.Person.Shift ? 25f * OfficeWageIndex(Label.homeCityId) : employee.Guarantee };
		float wage = OfficeGuaranteeAt(new OfficeEmployment { Person = terms, Guarantee = terms.Wage }, start);
		if (Label.cashReserves < employee.Arrears) { message = $"The check requires ${employee.Arrears:F2}."; return false; }
		if (OfficeWeeklyMinutes(shift) < OfficeWeeklyMinutes(employee.Person.Shift)) employee.Strain = Math.Min(4, employee.Strain);
		employee.Person = terms;
		employee.Guarantee = wage;
		employee.StartDay = start;
		employee.Paused = false;
		employee.PausedDay = 0;
		if (employee.Arrears > 0) {
			OfficeExpense(employee.Arrears);
			employee.LastCheck = new(SceneDay, secretary.PaidThrough.Value - 7, employee.Arrears, 0);
			employee.Arrears = 0;
		}
		employee.ProductiveMinutes = 0;
		secretary.PaidThrough = start + 7;   // paid at the end of the week, as on signing
		message = $"{employee.Person.Name} returns {LocalSceneRoomService.Date(start).ToHeadlineString()}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public static string OfficeShiftText(OfficeShift shift) => shift switch {
		OfficeShift.Morning => "Monday–Friday, 9 AM–1 PM",
		OfficeShift.Afternoon => "Monday–Friday, 1 PM–5 PM",
		OfficeShift.TuesdaySaturday => "Tuesday–Saturday, 9 AM–6 PM, lunch noon–1 PM",
		OfficeShift.ShortFullWeek => "Monday–Friday, 9 AM–5 PM, lunch noon–1 PM",
		OfficeShift.Legacy => "Monday–Saturday, 9 AM–5 PM",
		_ => "Monday–Friday, 9 AM–6 PM, lunch noon–1 PM"
	};

	private static int OfficeWeeklyMinutes(OfficeShift shift) => shift switch {
		OfficeShift.Morning or OfficeShift.Afternoon => 1200,
		OfficeShift.ShortFullWeek => 2100,
		OfficeShift.Legacy => 2880,
		_ => 2400
	};

	private static (int Start, int Lunch, int Resume, int End) OfficeShiftHours(OfficeShift shift) => shift switch {
		OfficeShift.Morning => (540, 780, 780, 780),
		OfficeShift.Afternoon => (780, 1020, 1020, 1020),
		OfficeShift.Legacy => (540, 1020, 1020, 1020),
		OfficeShift.ShortFullWeek => (540, 720, 780, 1020),
		_ => (540, 720, 780, 1080)
	};

	private static bool OfficeShiftDay(int day, OfficeShift shift) {
		var weekday = LocalSceneRoomService.Date(day).DayOfWeek;
		return weekday != DayOfWeek.Sunday && (shift == OfficeShift.Legacy ||
			(shift == OfficeShift.TuesdaySaturday ? weekday != DayOfWeek.Monday : weekday != DayOfWeek.Saturday));
	}

	private int NextOfficeStart(OfficeShift shift) {
		int day = SceneDay + (NowMinute >= OfficeShiftHours(shift).Start ? 1 : 0);
		while (!OfficeWorkingDay(day, shift)) day++;
		return day;
	}

	private bool SecretaryShiftAt(int day, int minute, out int extra) {
		extra = 0;
		if (OfficeEmployee is not { Paused: false } employee || day < employee.StartDay ||
			secretary.PaidThrough is not int through || day >= through || !OfficeWorkingDay(day, employee.Person.Shift)) return false;
		var (start, lunch, resume, end) = ShiftHoursFor(employee);
		if (minute >= start && minute < lunch || minute >= resume && minute < end) return true;
		if (minute < end || minute >= end + 180 || !employee.AllowExtra || employee.Strain >= 6 ||
			employee.ExtraMinutes >= MaxOfficeExtraMinutes || secretary.Mailing == null) return false;
		extra = 1;
		return true;
	}

	private static float OfficeWageIndex(string city) => city switch {
		"new_york" or "los_angeles" => 1.12f,
		"chicago" or "san_francisco" or "seattle" or "portland" => 1.08f,
		"detroit" or "cleveland" or "milwaukee" => 1.04f,
		"minneapolis" or "st_louis" or "kansas_city" or "omaha" or "cincinnati" => .97f,
		"albuquerque" or "denver" or "salt_lake_city" or "billings" => .95f,
		"dallas" or "houston" or "san_antonio" or "phoenix" => .93f,
		"nashville" or "memphis" or "atlanta" or "new_orleans" or "miami" or "birmingham" => .85f,
		_ => 1f
	};

	private static float OfficeGuaranteeAt(OfficeEmployment employee, int day) {
		return Math.Max(employee.Guarantee, Money(OfficeMinimumWageAt(day) * OfficeWeeklyMinutes(employee.Person.Shift) / 60f));
	}

	private static float OfficeMinimumWageAt(int day) {
		var date = LocalSceneRoomService.Date(day);
		return date >= new GameDate(1963, 9, 3) ? 1.25f : date >= new GameDate(1961, 9, 3) ? 1.15f : 1f;
	}

	private static float Money(float value) => MathF.Round(value, 2, MidpointRounding.AwayFromZero);
	private static float OfficeExtraPay(OfficeEmployment employee) =>
		Money(employee.ExtraMinutes * employee.Guarantee * 1.5f / OfficeWeeklyMinutes(employee.Person.Shift)) + employee.Arrears;

	private void OfficeExpense(float amount) {
		Label.cashReserves -= amount;
		Label.monthlyExpenses += amount;
	}

	// Older saves prepaid the week beginning on CoversFrom. Honor it exactly once.
	private static float OfficeBaseDue(OfficeEmployment employee, int due, float guarantee) =>
		employee.Person.Shift == OfficeShift.Legacy || employee.LastCheck?.CoversFrom == due - 7 ? 0 : guarantee;

	private float AccruedOfficeBase(OfficeEmployment employee) {
		if (employee.Paused || secretary.PaidThrough is not int due) return 0;
		var shift = employee.Person.Shift;
		var (start, lunch, resume, end) = OfficeShiftHours(shift);
		int minutes = 0;
		for (int day = due - 7; day <= SceneDay && day < due; day++) {
			if (!OfficeShiftDay(day, shift)) continue;
			int until = day == SceneDay ? NowMinute : end;
			minutes += Math.Clamp(until - start, 0, lunch - start) + Math.Clamp(until - resume, 0, end - resume);
		}
		return Money(OfficeBaseDue(employee, due, employee.Guarantee) * minutes / OfficeWeeklyMinutes(shift));
	}

	private void IssueOfficeCheck(OfficeEmployment employee, int due, float guarantee, float extras) {
		OfficeExpense(guarantee + extras);
		AccruePayrollWithholding(guarantee + extras);
		if (guarantee + extras > 0) employee.LastCheck = new(SceneDay, due - 7, guarantee, extras);
		employee.Arrears = 0f;
		employee.ExtraMinutes = 0;
		employee.ProductiveMinutes = 0;
		employee.WeeksPaid++;
		secretary.PaidThrough = due + 7;
	}
}

