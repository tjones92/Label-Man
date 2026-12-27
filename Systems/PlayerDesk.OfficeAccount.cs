using System;
using System.Collections.Generic;
using System.Linq;

[Flags]
public enum OfficePhoneService { None = 0, Extension = 1, SecondLine = 2, KeySet = 4, Hunting = 8, ExtraLine = 16, Board = 32 }

public sealed record OfficeServiceOrder(OfficePhoneService Services, int Day);
public sealed record OfficeTollTicket(string Destination, string RecordId, string Caller, int Day, int Minutes, float Cost, bool Billed = false);
/// <summary><paramref name="Minutes"/> is the connected time that gets billed; time spent on hold pushes the end back, not the bill.</summary>
public sealed record OfficePlantCall(string RecordId, string Caller, int Start, int Ends, int Line, int HeldUntil = 0, int Minutes = 5);
public sealed record OfficeReliefShift(string Name, int Day, int Start, int End, float Pay, int BusyUntil = 0);

public sealed record OfficeAccount {
	public Dictionary<string, StationPhoneNote> StationCalls { get; set; } = new();
	/// <summary>Bounded desk-wide ring of recent dialogue exposure keys (line IDs / family keys) to prevent repeats across calls.</summary>
	public List<string> RecentDialogueIds { get; set; } = new();
	/// <summary>Career-unique exchange families already delivered (e.g. "imaginary_town").</summary>
	public List<string> OnceOnlyDialogueIds { get; set; } = new();
	public bool Storefront { get; set; }
	/// <summary>2 the converted house, 3 the suite; 0 while the label is upstairs or in the storefront.</summary>
	public int Building { get; set; }
	public int MoveTo { get; set; }
	public OfficeFieldBook Field { get; set; } = new();
	public OfficeCatalogBook Catalog { get; set; } = new();
	public LegalBook Legal { get; set; } = new();
	public float RentDeposit { get; set; }
	public int? MoveDay { get; set; }
	public int ClosedFrom { get; set; }
	public int ClosedUntil { get; set; }
	public OfficePhoneService Services { get; set; }
	public OfficeServiceOrder ServiceOrder { get; set; }
	public bool PlantOnSecondLine { get; set; }
	public bool KeepOrderLineClear { get; set; }
	public int LineOneUntil { get; set; }
	public int LineTwoUntil { get; set; }
	/// <summary>Business lines beyond the second, and when each of them is free again.</summary>
	public int ExtraLines { get; set; }
	public List<int> MoreLinesUntil { get; set; } = new();
	public int OwnerBusyUntil { get; set; }
	/// <summary>When the owner's own telephone conversation ends, and when a caller they've put on hold gets picked up.</summary>
	public int OwnerCallUntil { get; set; }
	public int OwnerHoldUntil { get; set; }
	public OfficePlantCall PlantCall { get; set; }
	public OfficeReliefShift Relief { get; set; }
	public OfficeReliefShift LastRelief { get; set; }
	public List<OfficeTollTicket> Tolls { get; set; } = new();
	public List<OfficeOrderMessage> OrderMessages { get; set; } = new();
	public List<OfficeLabelProof> Proofs { get; set; } = new();
	public List<OfficeIntroduction> Introductions { get; set; } = new();
	public OfficeReview Review { get; set; }
	public List<OfficeTermsDraft> TermsDrafts { get; set; } = new();
	public List<OfficeHouseTerms> HouseTerms { get; set; } = new();
	/// <summary>One-stops moved to cash on delivery.</summary>
	public List<string> CashOnly { get; set; } = new();
	public List<OfficeRehearsal> Rehearsals { get; set; } = new();
	public List<OfficeShipment> Shipments { get; set; } = new();
	/// <summary>Dead stock a shop or one-stop has sent back, not yet arrived.</summary>
	public List<OfficeReturn> Returns { get; set; } = new();
	public int ShipmentNumber { get; set; }
	public List<OfficePickTicket> PickTickets { get; set; } = new();
	public int TicketNumber { get; set; }
	public OfficeStandingOrder Standing { get; set; }
	public List<OfficeRelease> Released { get; set; } = new();
	public List<OfficeCrewMember> Crew { get; set; } = new();
	public OfficeCrewSearch CrewSearch { get; set; }
	public int CrewCursor { get; set; }
	public OfficePackerShift Packer { get; set; }
	public List<OfficeTransitClaim> Claims { get; set; } = new();
	public List<OfficeShortPayment> ShortPayments { get; set; } = new();
	public List<OfficePaper> Papers { get; set; } = new();
	public List<MailedCheck> Checks { get; set; } = new();
	public List<MailLetter> Letters { get; set; } = new();
	/// <summary>Checks the bank has counted since the last weekly settlement.</summary>
	public float ChecksCleared { get; set; }
	/// <summary>The union's form from today's date, not yet answered.</summary>
	public SessionContract PianoContract { get; set; }
	/// <summary>Dates with hired players and no contract, until the local hears and is paid, or a year passes.</summary>
	public List<SessionContract> UnsignedDates { get; set; } = new();
	public DistributionPaper RenewalPaper { get; set; }
	public List<DistributorAccount> DistributorAccounts { get; set; } = new();
	/// <summary>Sales a distributor took in since the last weekly settlement, waiting for its monthly statement.</summary>
	public float DistributorHeldThisWeek { get; set; }
	/// <summary>Copies over the room's limit that an older save already held: stored free until they sell down.</summary>
	public int StorageGrace { get; set; }
	public float LastTollBill { get; set; }
	public int BusyAttempts { get; set; }
	public int UnattendedAttempts { get; set; }
	public int ExpiredCallbacks { get; set; }
}

public sealed record OfficeOrderMessage(string Id, PendingRingSaveData Call, int Deadline);

public partial class PlayerDesk {
	private const int OfficeVisitMinute = 600;
	public const float OfficeMoveCost = 25f;
	public const float OfficeWeeklyTollCap = 15f;
	public OfficeAccount Office => secretary.Account;
	private float RoomRent => CityProfiles.Get(Label?.homeCityId).Rent;
	public float StorefrontRent => CityProfiles.StorefrontRent(Label?.homeCityId);
	public float OfficeRent => PremisesRent(OfficePremisesLevel);
	public float StorefrontMoveQuote => StorefrontRent + OfficeMoveCost;
	public float OfficeRecurringDelta => OfficeRent - RoomRent + ServiceMonthly(Office.Services) +
		ServiceMonthly(OfficePhoneService.ExtraLine) * Office.ExtraLines + CatalogMonthly;
	public float OfficeMonthlyOverhead => Label?.GetMonthlyOverhead() ?? 0f;
	public float UnbilledOfficeTolls => Office.Tolls.Where(t => !t.Billed).Sum(t => t.Cost);
	public int EarliestOfficeMove => OfficeBusinessDay(SceneDay + 6, 1);
	public bool OfficeSecondLine => Office.Services.HasFlag(OfficePhoneService.SecondLine);
	public bool OfficeKeySet => Office.Services.HasFlag(OfficePhoneService.KeySet);
	public bool OfficeCanHunt => OfficeSecondLine && Office.Services.HasFlag(OfficePhoneService.Hunting);
	public bool AtOfficeDesk => AtHome && IsAtTownStop(TownOffice);
	private bool OfficeOpenAt(int instant) => instant < Office.ClosedFrom || instant >= Office.ClosedUntil;
	private int OfficeNow => SceneDay * MinutesPerDay + NowMinute;

	private static readonly (OfficePhoneService Service, float Connect, float Monthly, int Days)[] OfficeServiceRates = {
		(OfficePhoneService.Extension, 8, 2, 2), (OfficePhoneService.SecondLine, 20, 9, 3),
		(OfficePhoneService.KeySet, 35, 9, 3), (OfficePhoneService.Hunting, 5, 3, 2),
		(OfficePhoneService.ExtraLine, 20, 9, 3), (OfficePhoneService.Board, 120, 30, 5)
	};

	public static float ServiceConnection(OfficePhoneService services) =>
		OfficeServiceRates.Where(rate => services.HasFlag(rate.Service)).Sum(rate => rate.Connect);
	public static float ServiceMonthly(OfficePhoneService services) =>
		OfficeServiceRates.Where(rate => services.HasFlag(rate.Service)).Sum(rate => rate.Monthly);
	public int OfficeServiceDate(OfficePhoneService services) =>
		OfficeBusinessDay(SceneDay, OfficeServiceRates.Where(rate => services.HasFlag(rate.Service)).Max(rate => rate.Days));

	public bool SignStorefrontLease(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Office.Storefront || Office.MoveDay.HasValue) { message = "A storefront lease is already on file."; return false; }
		if (Label.cashReserves < StorefrontMoveQuote) { message = $"Set aside ${StorefrontMoveQuote:F2} for the move and refundable deposit."; return false; }
		Office.MoveDay = EarliestOfficeMove;
		message = $"Move booked for {OfficeAppointmentText(Office.MoveDay.Value)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public static string OfficeAppointmentText(int day) => $"{LocalSceneRoomService.Date(day).ToHeadlineString()}, {ClockText(OfficeVisitMinute)}";

	public bool OfficeCanBookRelief => Office.Storefront &&
		(OfficeSecondLine || Office.Services.HasFlag(OfficePhoneService.Extension));

	public OfficeReliefShift OfficeReliefQuote(bool afternoon) {
		int start = afternoon ? 780 : 540;
		int day = SceneDay;
		if (NowMinute >= start || !OfficeWorkingDay(day, OfficeShift.FullWeek)) day = OfficeBusinessDay(day, 1);
		float rate = MathF.Round(6f * OfficeWageIndex(Label?.homeCityId), MidpointRounding.AwayFromZero);
		return new("Irene Cobb", day, start, start + 240, Math.Max(rate, OfficeMinimumWageAt(day) * 4f));
	}

	public bool SignOfficeRelief(bool afternoon, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!OfficeCanBookRelief || Office.Relief != null) {
			message = "The relief shift needs a spare telephone set and an open booking.";
			return false;
		}
		var shift = OfficeReliefQuote(afternoon);
		if (Label.cashReserves < shift.Pay) { message = $"Relief coverage costs ${shift.Pay:F2}."; return false; }
		OfficeExpense(shift.Pay);
		Office.Relief = shift;
		message = $"{shift.Name} will cover No. 1 on {LocalSceneRoomService.Date(shift.Day).ToHeadlineString()}, {ClockText(shift.Start)}–{ClockText(shift.End)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void FinishOfficeRelief(int until) {
		if (Office.Relief is not { } shift || until < shift.Day * MinutesPerDay + shift.End) return;
		Office.Relief = null;
		Office.LastRelief = shift;
	}

	private bool OfficeReliefAvailableAt(int day, int minute) => Office.Relief is { } shift && shift.Day == day &&
		minute >= shift.Start && minute < shift.End && shift.BusyUntil <= day * MinutesPerDay + minute;

	private bool TryReliefAnswer(PendingRing ring, int minute, int line) {
		// Without a board the relief has only the extension on No. 1.
		if (line < 0 || line > 1 && !OfficeBoard || !OfficeReliefAvailableAt(ring.Day, minute)) return false;
		var shift = Office.Relief;
		int end = ring.Day * MinutesPerDay + minute + (ring.Kind == RingKind.Visit ? 2 : PickUpMinutes);
		CaptureOfficeCall(ring, minute, shift.Name);
		Office.Relief = shift with { BusyUntil = end };
		OccupyOfficeLine(line, end);
		return true;
	}

	public bool SignPhoneServiceOrder(OfficePhoneService services, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var known = OfficeServiceRates.Aggregate(OfficePhoneService.None, (all, rate) => all | rate.Service);
		var combined = services | Office.Services;
		if (Office.ServiceOrder != null || services == OfficePhoneService.None || (services & ~known) != 0 ||
			(services & Office.Services) != 0 || !Office.Storefront && combined != OfficePhoneService.Extension ||
			(combined & (OfficePhoneService.KeySet | OfficePhoneService.Hunting | OfficePhoneService.ExtraLine)) != 0 && !combined.HasFlag(OfficePhoneService.SecondLine) ||
			services.HasFlag(OfficePhoneService.ExtraLine) && OfficeLines >= OfficeLineLimit ||
			services.HasFlag(OfficePhoneService.Board) && OfficePremisesLevel < 3) {
			message = "Those services cannot be ordered for this office."; return false;
		}
		var order = new OfficeServiceOrder(services, OfficeServiceDate(services));
		Office.ServiceOrder = order;
		message = $"Installer booked for {OfficeAppointmentText(order.Day)}. ${ServiceConnection(services):F2} due on connection.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public void SetOfficeLineInstructions(bool plantOnSecond, bool keepClear) {
		if (!RequireOfficeStaffAction(out _) || !OfficeSecondLine) return;
		Office.PlantOnSecondLine = plantOnSecond;
		Office.KeepOrderLineClear = keepClear;
		Changed?.Invoke();
	}

	private void AdvanceOfficeAppointments(int until, bool ownerPresent) {
		if (Office.MoveDay is int move && move * MinutesPerDay + OfficeVisitMinute <= until) {
			int handover = move * MinutesPerDay + OfficeVisitMinute;
			AdvanceOfficeWork(handover);
			int target = Office.MoveTo >= 2 ? Office.MoveTo : 1;
			if (Label.cashReserves < PremisesMoveQuote(target) || (!ownerPresent && !SecretaryShiftAt(move, OfficeVisitMinute, out _))) {
				Office.MoveDay = OfficeBusinessDay(move, 1);
				Note($"Handover rebooked for {OfficeAppointmentText(Office.MoveDay.Value)}. The move needs funds and someone to let the movers in.");
			} else {
				// The old deposit comes back as the new one goes down.
				Label.cashReserves += Office.RentDeposit;
				Office.RentDeposit = PremisesRent(target);
				Label.cashReserves -= Office.RentDeposit;
				OfficeExpense(OfficeMoveCost);
				Office.MoveDay = null;
				Office.Storefront = true;
				if (target >= 2) Office.Building = target;
				Office.MoveTo = 0;
				Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
				Office.ClosedFrom = handover;
				Office.ClosedUntil = handover + 240;
				Note($"Moved. The {PremisesName(target).ToLowerInvariant()} opens at 2 PM with the same number. Rent is now ${OfficeRent:N0} a month.");
			}
		}
		if (Office.ServiceOrder is not { } order) return;
		int visit = order.Day * MinutesPerDay + OfficeVisitMinute;
		if (visit > until) return;
		AdvanceOfficeWork(visit);
		float charge = ServiceConnection(order.Services);
		if (!OfficeOpenAt(visit) || Label.cashReserves < charge ||
			(!ownerPresent && !SecretaryShiftAt(order.Day, OfficeVisitMinute, out _) && !OfficeReliefAvailableAt(order.Day, OfficeVisitMinute))) {
			Office.ServiceOrder = order with { Day = OfficeBusinessDay(order.Day, 1) };
			Note($"Telephone installation rebooked for {OfficeAppointmentText(Office.ServiceOrder.Day)}.");
			return;
		}
		OfficeExpense(charge);
		// An extra number is counted, not flagged, so another can be ordered after it.
		if (order.Services.HasFlag(OfficePhoneService.ExtraLine)) Office.ExtraLines++;
		Office.Services |= order.Services & ~OfficePhoneService.ExtraLine;
		Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
		Office.ServiceOrder = null;
		Note($"The telephone company connected the {ServiceNames(order.Services)}. Paid ${charge:F2}.");
	}

	private void BillOfficeAccount(GameDate date) {
		float tolls = UnbilledOfficeTolls;
		OfficeExpense(tolls);
		Office.LastTollBill = tolls;
		for (int i = 0; i < Office.Tolls.Count; i++)
			Office.Tolls[i] = Office.Tolls[i] with { Billed = true };
		Office.Tolls.RemoveAll(t => t.Day < LocalSceneRoomService.Day(date) - 6);
	}

	private int OfficeLineEnd(int line) => line == 1 ? Office.LineOneUntil : line == 2 ? Office.LineTwoUntil :
		line - 3 < Office.MoreLinesUntil.Count ? Office.MoreLinesUntil[line - 3] : 0;
	private void OccupyOfficeLine(int line, int until) {
		if (line == 1) Office.LineOneUntil = until;
		if (line == 2) Office.LineTwoUntil = until;
		if (line < 3) return;
		while (Office.MoreLinesUntil.Count < line - 2) Office.MoreLinesUntil.Add(0);
		Office.MoreLinesUntil[line - 3] = until;
	}
	/// <summary>The first line from <paramref name="from"/> up that nobody is using, or 0.</summary>
	private int FreeOfficeLine(int from, int instant) =>
		Enumerable.Range(from, Math.Max(0, OfficeLines - from + 1)).FirstOrDefault(line => OfficeLineEnd(line) <= instant);
	public bool OfficeLineBusy(int line) => OfficeLineEnd(line) > OfficeNow;
	public bool OfficePlantCallerOnHold => Office.PlantCall is { } call && call.HeldUntil > OfficeNow;
	private int OfficeDialedLine(PendingRing ring) => OfficeSecondLine && Office.PlantOnSecondLine &&
		ring.Kind == RingKind.Decision && decisionCalls.Any(c => c.Id == ring.DecisionCallId &&
			c.Kind is DecisionCallKind.PressingPlant or DecisionCallKind.LabelProof) ? 2 : 1;
	private int RouteOfficeRing(PendingRing ring, int instant) {
		if (ring.Kind == RingKind.Visit) return 0;
		int dialed = OfficeDialedLine(ring);
		if (OfficeLineEnd(dialed) <= instant) return dialed;
		int next = dialed == 1 && OfficeCanHunt ? FreeOfficeLine(2, instant) : 0;
		return next > 0 ? next : -1;
	}

	public string OfficePlantCallTitle => pressOrders.OrderBy(p => p.ShownArrives).Select(p => TitleForRecord(p.RecordId)).FirstOrDefault();
	public int OfficePlantLine => OfficeSecondLine && (Office.PlantOnSecondLine || Office.KeepOrderLineClear) ? 2 : 1;
	public static float OfficeFarToll(int minutes) => Money(1.80f + .60f * Math.Max(0, minutes - 3));

	public bool AssignOfficePlantCall(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var run = pressOrders.OrderBy(p => p.ShownArrives).FirstOrDefault();
		int line = OfficePlantLine;
		int minutes = 5 + (HasTrait(OfficeEmployee?.Person.Trait, ChatterboxTrait) ? 1 : 0);
		if (run == null || !OfficeStaffOnDuty || secretary.BusyUntil > OfficeNow || OfficeLineBusy(line) || !OfficeOpenAt(OfficeNow) ||
			NowMinute < 540 || NowMinute + minutes > 1020 || !OfficeWorkingDay(SceneDay, OfficeShift.FullWeek) ||
			!SecretaryShiftAt(SceneDay, NowMinute + minutes - 1, out _)) {
			message = "The plant call needs an active run, an open plant, a free line and time in the staffed day."; return false;
		}
		float recent = Office.Tolls.Where(t => t.Day > SceneDay - 7 && t.Destination != NationalToll).Sum(t => t.Cost);
		if (recent + OfficeFarToll(minutes) > OfficeWeeklyTollCap) {
			message = "That call would exceed the signed weekly toll limit."; return false;
		}
		Office.PlantCall = new(run.RecordId, OfficeEmployee.Person.Name, OfficeNow, OfficeNow + minutes, line, Minutes: minutes);
		secretary.BusyUntil = OfficeNow + minutes;
		OccupyOfficeLine(line, secretary.BusyUntil);
		message = $"{OfficeEmployee.Person.Name} is calling the plant on No. {line}. {(minutes > 5 ? "Six connected minutes (they talk)" : "Five connected minutes")}, ${OfficeFarToll(minutes):F2} on the next bill.";
		Changed?.Invoke();
		return true;
	}

	private void CompleteOfficePlantCall(int until) {
		if (Office.PlantCall is not { } call || call.Ends > until) return;
		Office.PlantCall = null;
		int day = call.Start / MinutesPerDay;
		Office.Tolls.Add(new("Pressing plant", call.RecordId, call.Caller, day, call.Minutes, OfficeFarToll(call.Minutes)));
		var order = PressingOrderFor(call.RecordId);
		string text = order == null ? "The run is out of the plant."
			: $"{(HearPlantDate(order) ? "It lost its place in the queue. " : "")}The delivery book shows {order.Arrives.ToHeadlineString()}.";
		secretary.Slips.Insert(0, new() { Id = $"plant-status|{call.Start}", From = "The pressing plant", Text = text,
			Day = day, Minute = call.Ends % MinutesPerDay, TakenBy = call.Caller, RecordId = call.RecordId });
	}

	private bool TryOfficeHoldForOrder(PendingRing ring, int instant, int line) {
		if (!OfficeKeySet || !OfficeStaffKnowsHold || ring.Kind != RingKind.Account || Office.PlantCall is not { HeldUntil: 0 } call ||
			call.Line == line || call.Ends <= instant + 1 || !SecretaryShiftAt(ring.Day, instant % MinutesPerDay + 3, out _)) return false;
		var stop = GetStop(ring.StopId);
		if (stop == null || HasOpenCall(ring.StopId, ring.RecordId)) return false;
		int answer = instant + 1;
		int resume = answer + 2;
		Office.PlantCall = call with { Ends = call.Ends + 2, HeldUntil = resume };
		secretary.BusyUntil = Office.PlantCall.Ends;
		OccupyOfficeLine(call.Line, secretary.BusyUntil);
		OccupyOfficeLine(line, resume);
		string id = $"callback|{ring.Day}|{instant}|{RingIdentity(ring)}";
		Office.OrderMessages.Add(new(id, SaveRing(ring, false), ring.Day * MinutesPerDay + 17 * 60));
		RingsAnswered++;
		secretary.Slips.Insert(0, new() { Id = id, From = stop.DisplayName, Text = $"Asked for more of ‘{TitleForRecord(ring.RecordId)}’. Please call to confirm quantity and terms.",
			Deadline = "Call before 5 PM.", Day = ring.Day, Minute = answer % MinutesPerDay, TakenBy = call.Caller, StopId = ring.StopId, RecordId = ring.RecordId });
		return true;
	}

	public IEnumerable<OfficeOrderMessage> OfficeCallbacks => Office.OrderMessages.Where(m => OfficeNow + PickUpMinutes < m.Deadline);
	public string GetOfficeCallbackShop(OfficeOrderMessage message) => GetStop(message.Call.StopId)?.DisplayName ?? "the shop";
	public float OfficeCallbackToll(OfficeOrderMessage message) => OfficeTollTo(GetStop(message.Call.StopId)?.CityId, PickUpMinutes);
	public bool ReturnOfficeOrderCall(string id, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var callback = OfficeCallbacks.FirstOrDefault(m => m.Id == id);
		if (callback == null) { message = "The shop's callback window has closed."; return false; }
		var ring = LoadRing(callback.Call);
		var shop = GetStop(ring.StopId);
		float toll = OfficeTollTo(shop?.CityId, PickUpMinutes);
		int day = SceneDay;
		if (!TakeOfficePhoneTime(PickUpMinutes)) {
			message = "A callback needs a free line and five minutes."; return false;
		}
		Office.OrderMessages.Remove(callback);
		if (toll > 0f) Office.Tolls.Add(new(shop?.DisplayName, ring.RecordId, "Owner", day, PickUpMinutes, toll));
		AnswerRing(ring, countIncoming: false);
		message = $"Order confirmed with {shop?.DisplayName}." + (toll > 0f ? $" ${toll:F2} long distance on the next bill." : "");
		Changed?.Invoke();
		return true;
	}

	private int AvailableOutgoingLine() {
		if (!OfficeOpenAt(OfficeNow) || Office.OwnerBusyUntil > OfficeNow) return 0;
		if (OfficeSecondLine && Office.KeepOrderLineClear) return FreeOfficeLine(2, OfficeNow);
		return OfficeLineBusy(1) ? FreeOfficeLine(2, OfficeNow) : 1;
	}

	private bool TakeOfficePhoneTime(int minutes) {
		int line = AvailableOutgoingLine();
		if (line == 0 || TimeManager.Instance?.CanAffordMinutes(minutes) != true) return false;
		StartOwnerCall(line, OfficeNow + minutes);
		return DeskSpendMinutes(minutes);
	}

	private bool RequirePhysicalOffice(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (AtOfficeDesk || onTheOfficeLine) return true;
		message = $"Return to the office first ({LocalTravelMinutesTo(TownOffice)}m from here).";
		return false;
	}
}
