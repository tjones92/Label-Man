using System;
using System.Collections.Generic;
using System.Linq;

public enum OfficeRole { ShippingClerk, Distribution, Scout, Arranger, Producer, RoadRep, NationalPromo, Publishing, Engineer, Legal }
public enum CollectionStage { Open, Reminded, Demanded, WithCollector }
/// <summary>The four margin-erosion valves documented in Tiffany Records v. M. B. Krupp (1959–1965).</summary>
public enum ShortPaymentKind { Unspecified, PhantomReturn, UnearnedDiscount, NoChargeOrder, PromoOverAllowance }

/// <summary>Approved cartons waiting for someone to pack them. The copies stay reserved on the order until they leave,
/// so a ticket never holds stock of its own.</summary>
public sealed record OfficePickTicket {
	public int Number { get; set; }
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public bool CarrierPickup { get; set; }
	public string Worker { get; set; }
	/// <summary>Frozen when someone first picks it up.</summary>
	public int Minutes { get; set; }
	public int MinutesDone { get; set; }
}

public sealed record OfficeStandingOrder(int SignedDay, int DailyCopies, float FreightLimit);
public sealed record OfficeRelease(string StopId, int Day, int Copies);

public sealed record OfficeCrewMember {
	public OfficeRole Role { get; set; }
	public string Name { get; set; }
	public string LastJob { get; set; }
	[System.Text.Json.Serialization.JsonIgnore]
	public bool Female => new OfficeApplicant { Name = Name }.Female;
	/// <summary>Five skills for the role, 0 to 100, in <see cref="PlayerDesk.CrewSkillNames"/> order.</summary>
	public List<int> Skills { get; set; } = new();
	public float Guarantee { get; set; }
	public int StartDay { get; set; }
	public int PaidThrough { get; set; }
	public bool Paused { get; set; }
	public float Arrears { get; set; }
	public int BusyUntil { get; set; }
	/// <summary>A trait with a consequence the papers can show, or null.</summary>
	public string Trait { get; set; }
	public int WeeksPaid { get; set; }
	public List<OfficeAssignment> Practice { get; set; } = new();
	public bool PromotionNoted { get; set; }
	/// <summary>Strain carried over from the front desk.</summary>
	public int Strain { get; set; }
	public OfficePayStub LastCheck { get; set; }
	/// <summary>Producer's points on the sides of dates they run, as a percentage.</summary>
	public float Points { get; set; }
	/// <summary>Percentage of the arrears they collect.</summary>
	public float Commission { get; set; }
	public bool OfferedIntroduction { get; set; }
	public int PausedDay { get; set; }
}

public sealed record OfficeCrewSearch {
	public OfficeRole Role { get; set; }
	public int ReadyDay { get; set; }
	public List<OfficeCrewMember> Applicants { get; set; } = new();
}

public sealed record OfficePackerShift(string Name, int Day, float Pay);
public sealed record OfficeTransitClaim(int Number, string StopId, string RecordId, int Copies, float Charge, int Day);

/// <summary>A house paid less than its invoice. The difference is already written off; this is the paper that says so,
/// and the only route to getting any of it back.</summary>
public sealed record OfficeShortPayment {
	public string Id { get; set; }
	public string House { get; set; }
	public string DistributorId { get; set; }
	public float Face { get; set; }
	public float Owed { get; set; }
	public int Day { get; set; }
	public CollectionStage Stage { get; set; }
	public int AnswerDay { get; set; }
	public int Skill { get; set; }
	/// <summary>Who on the payroll has the file, or null when the owner does.</summary>
	public string Handler { get; set; }
	/// <summary>Who caught that the house had taken this deduction once already.</summary>
	public string FlaggedBy { get; set; }
	/// <summary>Which Tiffany Records margin-erosion valve produced this deduction.</summary>
	public ShortPaymentKind Kind { get; set; }
}

public sealed record OfficePaper(int Day, string Title, string Text);

public partial class PlayerDesk {
	public const int StandingDailyCopies = 100;
	public const float StandingFreightLimit = 4f;
	public const float CrewSearchFee = 15f;
	public const float OverflowPerThousand = 2f;
	private const int ShortPaymentDays = 56, ClaimDays = 14, MaxOfficePapers = 60;
	private const int PackerSkill = 40;

	public static string CrewTitle(OfficeRole role) => role switch {
		OfficeRole.ShippingClerk => "Shipping clerk", OfficeRole.Distribution => "Distribution man", OfficeRole.Scout => "A&R scout",
		OfficeRole.Arranger => "Arranger", OfficeRole.Producer => "Producer", OfficeRole.RoadRep => "Road representative",
		OfficeRole.NationalPromo => "National promotion man", OfficeRole.Publishing => "Royalty clerk", OfficeRole.Legal => "House counsel", _ => "Engineer"
	};
	public static string[] CrewSkillNames(OfficeRole role) => role switch {
		OfficeRole.ShippingClerk => new[] { "Count", "Packing", "Routing", "Claims", "Stamina" },
		OfficeRole.Distribution => new[] { "Collections", "Return audit", "Plant credit", "Account terms", "Judgment" },
		OfficeRole.Scout or OfficeRole.Arranger or OfficeRole.Producer => new[] { "Ear", "Local contacts", "Arrangement", "Session direction", "Artist rapport" },
		OfficeRole.RoadRep => new[] { "Station contacts", "Retail routes", "Endurance", "Reporting", "Judgment" },
		OfficeRole.NationalPromo => new[] { "Contacts", "Telephone pitching", "Timing", "Trade press", "Supervision" },
		OfficeRole.Publishing => new[] { "Rights research", "Pitching", "Accounting", "Claims", "Diplomacy" },
		OfficeRole.Legal => new[] { "Contracts", "Letters", "Bargaining", "Courtroom", "Judgment" },
		_ => new[] { "Tracking", "Mono balance", "Consistency", "Maintenance", "Temperament" }
	};

	/// <summary>Weekly guarantees before the city factor (directive §7), junior and experienced, with the last job shown.</summary>
	private static (int Low, int High, int SeniorLow, int SeniorHigh, string LastJob, string SeniorJob) CrewTerms(OfficeRole role) => role switch {
		OfficeRole.ShippingClerk => (45, 60, 80, 95, "Stock boy at a hardware supply", "Six years on a jobber's loading floor"),
		OfficeRole.Distribution => (100, 125, 135, 165, "Collector for a furniture store", "Branch man for a record distributor"),
		OfficeRole.Scout => (75, 90, 95, 110, "Clerk at a record shop counter", "Booked bands for a ballroom"),
		OfficeRole.Arranger => (125, 145, 155, 175, "Copyist for a dance band", "Staff arranger at a radio station"),
		OfficeRole.Producer => (180, 210, 220, 250, "Led a house band in a studio", "A&R assistant at an independent"),
		OfficeRole.RoadRep => (75, 95, 100, 140, "Route salesman for a bottler", "Field man for a record distributor"),
		OfficeRole.NationalPromo => (150, 185, 200, 250, "Regional promotion man", "Promotion director at a mid-sized label"),
		OfficeRole.Publishing => (85, 110, 115, 145, "Ledger clerk at an insurance office", "Copyright clerk at a music publisher"),
		OfficeRole.Legal => (165, 200, 215, 275, "Two years out of night law school", "Counsel at a music publisher"),
		_ => (90, 125, 140, 185, "Radio station control operator", "Chief engineer at a commercial studio")
	};

	public OfficeCrewMember OfficeCrew(OfficeRole role) => Office.Crew.FirstOrDefault(m => m.Role == role);
	public OfficeCrewSearch OfficeCrewRecruitment => Office.CrewSearch is { } s && SceneDay < s.ReadyDay + 7 ? s : null;

	// ---- Papers ----------------------------------------------------------------------------------------------------

	private void AddOfficePaper(string title, string text) {
		Office.Papers.Insert(0, new(SceneDay, title, text));
		if (Office.Papers.Count > MaxOfficePapers) Office.Papers.RemoveRange(MaxOfficePapers, Office.Papers.Count - MaxOfficePapers);
	}

	/// <summary>Where each title's copies are, as far as the office can know it. Shelf counts stay the shop's until
	/// somebody calls.</summary>
	public IEnumerable<(string RecordId, string Title, int Free, int Promo, int Reserved, int InTransit, int AtPlant)> OfficeStockBook() {
		var ids = inventory.Keys.Concat(pressOrders.Select(o => o.RecordId)).Concat(Office.Shipments.Select(p => p.RecordId)).Concat(Office.Returns.Select(p => p.RecordId))
			.Distinct(StringComparer.Ordinal);
		foreach (string id in ids) {
			var stock = StockFor(id);
			var row = (id, TitleForRecord(id), stock?.Remaining ?? 0, stock?.PromoRemaining ?? 0, ReservedOfficeCopies(id),
				Office.Shipments.Where(p => p.RecordId == id).Sum(p => p.Copies) + Office.Returns.Where(p => p.RecordId == id).Sum(p => p.Copies), pressOrders.Where(o => o.RecordId == id).Sum(o => o.Quantity));
			if (row.Item3 + row.Item4 + row.Item5 + row.Item6 + row.Item7 > 0) yield return row;
		}
	}

	// ---- Storage ---------------------------------------------------------------------------------------------------

	public int OfficeStorageCapacity => PremisesStorage(OfficePremisesLevel) * (OwnsFixture(OfficeFixture.Racks) ? 3 : 2) / 2;
	public int OfficeCopiesOnSite => inventory.Values.Sum(s => s.Remaining + s.PromoRemaining) + inboundCalls.Sum(c => c.ReservedCopies);
	private int OfficeOverflow(int copies) => Math.Max(0, copies - OfficeStorageCapacity - Math.Max(0, Office.StorageGrace));
	public static float OverflowCharge(int excess) => excess <= 0 ? 0f : OverflowPerThousand * ((excess + 999) / 1000);
	public float OfficeOverflowWeekly => OverflowCharge(OfficeOverflow(OfficeCopiesOnSite));

	/// <summary>Said when a run is ordered: what the office will hold when everything at the plant has landed.</summary>
	public string StorageWarning(int extra = 0) {
		int coming = OfficeCopiesOnSite + pressOrders.Sum(o => o.Quantity) + extra;
		int excess = OfficeOverflow(coming);
		return excess <= 0 ? null
			: $"The office holds {OfficeStorageCapacity:N0}. With what's at the plant you'll have {coming:N0}: overflow storage will run ${OverflowCharge(excess):F0} a week.";
	}

	private void ChargeOverflowStorage() {
		int over = Math.Max(0, OfficeCopiesOnSite - OfficeStorageCapacity);
		// A save from before the cap keeps what it already had, without fees, until it sells down.
		Office.StorageGrace = Office.StorageGrace < 0 ? over : Math.Min(Office.StorageGrace, over);
		if (LocalSceneRoomService.Date(SceneDay).DayOfWeek != DayOfWeek.Monday) return;
		float charge = OfficeOverflowWeekly;
		if (charge <= 0f) return;
		OfficeExpense(charge);
		AddOfficePaper("Overflow storage", $"{OfficeOverflow(OfficeCopiesOnSite):N0} copies over the office's room. ${charge:F2} for the week.");
	}

	// ---- Standing order and pick tickets ---------------------------------------------------------------------------

	public bool OfficeHasPackingHelp => Office.Crew.Any(m => m.Role == OfficeRole.ShippingClerk && !m.Paused) ||
		OfficeEmployee is { Paused: false } && SecretaryLifts || Office.Packer != null;

	private string NoPackerText => OfficeEmployee is { Paused: false } e && !SecretaryLifts
		? $"{e.Person.Name} won't lift boxes. Hire a shipping clerk or book the Saturday man." : null;

	public bool SignStandingOrder(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Office.Standing != null) { message = "A standing order is already signed."; return false; }
		if (!OfficeHasPackingHelp) { message = NoPackerText ?? "There's nobody to release orders to. Hire office or shipping help first."; return false; }
		Office.Standing = new(SceneDay, StandingDailyCopies, StandingFreightLimit);
		message = $"Signed: up to {StandingDailyCopies} copies an account a day, cash accounts, carriage to ${StandingFreightLimit:F0}, no substitutions.";
		AddOfficePaper("Standing order", message);
		ApplyStandingOrder();
		Changed?.Invoke();
		return true;
	}

	public void RevokeStandingOrder() {
		if (!RequireOfficeStaffAction(out _) || Office.Standing == null) return;
		Office.Standing = null;
		AddOfficePaper("Standing order revoked", "Cartons go out on your signature again.");
		Changed?.Invoke();
	}

	private OfficePickTicket PickTicketFor(InboundCall order) =>
		Office.PickTickets.FirstOrDefault(t => t.StopId == order.StopId && t.RecordId == order.RecordId);
	public OfficePickTicket OfficePickTicketFor(InboundCall order) => PickTicketFor(order);

	private IEnumerable<InboundCall> OpenShippingOrders() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		return inboundCalls.Where(o => IsShippingOrder(o) && o.ExpiresWeek > week && !IsMasterOut(o.RecordId) && PickTicketFor(o) == null);
	}

	/// <summary>Why this order is outside the signed rule, or null when the help may release it.</summary>
	public string OfficeOrderException(InboundCall order) {
		if (Office.Standing is not { } rule) return "No standing order is signed.";
		var shop = GetStop(order.StopId);
		// An order already split was split on the owner's word; the balance waits for it too.
		if (order.DispatchedCopies > 0) return $"Back order of {order.RequestedQty:N0}. The balance goes on your signature.";
		if (shop.LastVisitWeek <= 0) return "Not an established cash account.";
		if (LotBlocksCarton(shop, order.RecordId)) return "Their old lot has to come off the shelf first.";
		int today = Office.Released.Where(r => r.StopId == order.StopId && r.Day == SceneDay).Sum(r => r.Copies);
		int total = today + Math.Max(order.RequestedQty, order.ReservedCopies);
		if (total > rule.DailyCopies) return $"{total:N0} requested today, {total - rule.DailyCopies:N0} over authority.";
		float freight = OfficeFreightQuote(order.StopId, order.RequestedQty).Charge;
		if (freight > rule.FreightLimit) return $"Carriage ${freight:F2}, ${freight - rule.FreightLimit:F2} over authority.";
		int available = (StockFor(order.RecordId)?.Remaining ?? 0) + order.ReservedCopies;
		int wanted = order.RequestedQty;
		return available < wanted ? $"{wanted:N0} ordered, {available:N0} on hand. A partial needs your word." : null;
	}

	/// <summary>Orders waiting on the owner: everything the signed rule doesn't cover.</summary>
	public IEnumerable<(InboundCall Order, string Difference)> OfficeSignatureBasket() {
		if (Office.Standing == null) yield break;
		foreach (var order in OpenShippingOrders())
			if (OfficeOrderException(order) is { } difference) yield return (order, difference);
	}

	private void ApplyStandingOrder() {
		if (Office.Standing == null || !OfficeHasPackingHelp) return;
		foreach (var order in OpenShippingOrders().Where(o => o.ReservedCopies == 0).ToArray()) {
			if (OfficeOrderException(order) != null) continue;
			ReserveCopies(order, StockFor(order.RecordId), order.RequestedQty);
			WritePickTicket(order, false);
		}
	}

	private void WritePickTicket(InboundCall order, bool carrierPickup) {
		Office.Released.Add(new(order.StopId, SceneDay, order.ReservedCopies));
		Office.PickTickets.Add(new() { Number = ++Office.TicketNumber, StopId = order.StopId, RecordId = order.RecordId, CarrierPickup = carrierPickup });
		AddOfficePaper($"Pick ticket {Office.TicketNumber}",
			$"{order.ReservedCopies:N0} of “{TitleForRecord(order.RecordId)}” for {ShipmentShopName(order.StopId)}.");
		ApplyRelief();
	}

	/// <summary>Hand a reserved carton to the office help. A short carton is agreed with the shop on the telephone first.</summary>
	public bool HandOrderToBackRoom(InboundCall order, bool carrierPickup, out string message) {
		if (!TryShippingOrder(order, out var shop, out message)) return false;
		if (order.ReservedCopies <= 0) { message = "Reserve the carton before writing the pick ticket."; return false; }
		if (PickTicketFor(order) != null) { message = "That order already has a pick ticket."; return false; }
		if (!OfficeHasPackingHelp) { message = NoPackerText ?? "There's nobody to pack it."; return false; }
		if (order.ReservedCopies < order.RequestedQty && !TakeOfficePhoneTime(PickUpMinutes)) {
			message = "A partial delivery needs a free line to confirm the split with the shop.";
			return false;
		}
		WritePickTicket(order, carrierPickup && OfficeFreightQuote(order.StopId, order.ReservedCopies).Method == FreightMethod.BusExpress);
		message = $"Pick ticket {Office.TicketNumber}: {order.ReservedCopies:N0} copies for {shop.DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool PullPickTicket(int number, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var ticket = Office.PickTickets.FirstOrDefault(t => t.Number == number);
		if (ticket == null) { message = "That ticket has already gone."; return false; }
		Office.PickTickets.Remove(ticket);
		message = $"Pulled pick ticket {number}. The copies stay reserved on the order.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public static int OfficeSkilledMinutes(int standard, int skill) => Math.Max(1, (int)Math.Ceiling(standard * (1.25 - skill / 200.0) - 1e-9));

	/// <summary>One minute of packing by one person. Returns the minutes he is then away at the depot.</summary>
	private int WorkPickTicket(string worker, int skill, int instant) {
		foreach (var ticket in Office.PickTickets.OrderBy(t => t.Number).ToArray()) {
			var order = inboundCalls.FirstOrDefault(o => o.StopId == ticket.StopId && o.RecordId == ticket.RecordId);
			if (order == null || order.ReservedCopies <= 0 || IsMasterOut(ticket.RecordId)) {
				Office.PickTickets.Remove(ticket);
				continue;
			}
			var quote = OfficeFreightQuote(ticket.StopId, order.ReservedCopies);
			float charge = quote.Charge + (ticket.CarrierPickup ? CarrierPickupCharge : 0f);
			// Missing money or a blocked shelf leaves the ticket in the basket; try the next one.
			if (Label.cashReserves < charge || LotBlocksCarton(GetStop(ticket.StopId), ticket.RecordId)) continue;
			ticket.Worker = worker;
			// The quote is frozen when the first of them starts it.
			if (ticket.Minutes == 0) ticket.Minutes = OfficeSkilledMinutes(OwnsFixture(OfficeFixture.Racks)
				? (int)Math.Ceiling(OfficePackingMinutes(order.ReservedCopies) * .8) : OfficePackingMinutes(order.ReservedCopies), skill);
			if (++ticket.MinutesDone < ticket.Minutes) return 0;
			bool run = quote.Method == FreightMethod.BusExpress && !ticket.CarrierPickup;
			Office.PickTickets.Remove(ticket);
			ShipReserved(order, quote, charge, instant + (run ? DepotTravelMinutes + DepotCounterMinutes : 0), worker, ticket.CarrierPickup);
			return run ? DepotRunMinutes : 0;
		}
		return -1;
	}

	private int TransitDamage(int number, FreightMethod method, int copies, string worker) {
		if (method == FreightMethod.Courier) return 0;
		var clerk = OfficeCrew(OfficeRole.ShippingClerk);
		int skill = worker != null && clerk?.Name == worker ? clerk.Skills[1] : PackerSkill;
		string key = $"{BandLife.WorldSeed}|freight|{Label.labelId}|{number}";
		if (OfficeUnit(key) >= .08 * (1.25 - skill / 200.0)) return 0;
		return Math.Min(copies, 1 + (int)(OfficeUnit(key + "|broken") * copies * .08f));
	}

	private bool CrewOnShift(OfficeCrewMember member, int day, int minute) =>
		!member.Paused && day >= member.StartDay && day < member.PaidThrough && OfficeWorkingDay(day, OfficeShift.FullWeek) &&
		(minute >= 540 && minute < 720 || minute >= 780 && minute < 1080);

	/// <summary>Packing falls to the front desk only when there's no clerk, and not on a day the Saturday man has it.</summary>
	private bool DeskPacks(int day) => OfficeCrew(OfficeRole.ShippingClerk) is not { Paused: false } && Office.Packer?.Day != day;

	/// <summary>The clerk and the Saturday man work their own hours, whatever the front desk is doing.</summary>
	private void AdvanceBackRoom(int until) {
		int from = Office.CrewCursor;
		if (until <= from) return;
		Office.CrewCursor = until;
		var clerk = OfficeCrew(OfficeRole.ShippingClerk);
		for (int instant = from; instant < until && Office.PickTickets.Count > 0; instant++) {
			if (!OfficeOpenAt(instant)) continue;
			int day = instant / MinutesPerDay, minute = instant % MinutesPerDay;
			if (clerk != null && clerk.BusyUntil <= instant && CrewOnShift(clerk, day, minute)) {
				int away = WorkPickTicket(clerk.Name, clerk.Skills[1], instant + 1);
				if (away > 0) clerk.BusyUntil = instant + 1 + away;
			}
			if (Office.Packer is { } packer && packer.Day == day && minute >= 540 && minute < 1020)
				WorkPickTicket(packer.Name, PackerSkill, instant + 1);
		}
	}

	// ---- Saturday packer -------------------------------------------------------------------------------------------

	public OfficePackerShift OfficePackerQuote() {
		int day = SceneDay;
		if (NowMinute >= 540 && LocalSceneRoomService.Date(day).DayOfWeek == DayOfWeek.Saturday) day++;
		while (LocalSceneRoomService.Date(day).DayOfWeek != DayOfWeek.Saturday || !ShopDay(day)) day++;
		float rate = 10 + (int)(OfficeUnit($"{BandLife.WorldSeed}|packer|{Label.labelId}|{day}") * 6);
		return new("Dale Kroll", day, Money(Math.Max(rate * OfficeWageIndex(Label.homeCityId), OfficeMinimumWageAt(day) * 8f)));
	}

	public bool BookSaturdayPacker(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Office.Packer != null) { message = "A Saturday packer is already booked."; return false; }
		var shift = OfficePackerQuote();
		if (Label.cashReserves < shift.Pay) { message = $"The Saturday shift costs ${shift.Pay:F2}."; return false; }
		OfficeExpense(shift.Pay);
		Office.Packer = shift;
		message = $"{shift.Name} will pack on {LocalSceneRoomService.Date(shift.Day).ToHeadlineString()}, 9 AM–5 PM. ${shift.Pay:F2} paid.";
		AddOfficePaper("Saturday shift", message);
		ApplyStandingOrder();
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- Shipping and distribution hires ---------------------------------------------------------------------------

	public bool StartCrewSearch(OfficeRole role, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (CrewHireBlock(role) is { } block) { message = block; return false; }
		if (OfficeCrew(role) != null || OfficeCrewRecruitment != null) { message = "That job is filled, or a search is already open."; return false; }
		if (Label.cashReserves < CrewSearchFee) { message = $"The classified costs ${CrewSearchFee:F0}."; return false; }
		string key = $"{BandLife.WorldSeed}|crew|{Label.labelId}|{SceneDay}|{(int)role}";
		int Pick(string tag, int slots) => (int)(OfficeUnit(key + "|" + tag) * slots);
		var search = new OfficeCrewSearch { Role = role, ReadyDay = SceneDay + 7 };
		int first = Pick("first", ApplicantFirstNames.Length), last = Pick("last", ApplicantLastNames.Length);
		for (int i = 0; i < 2; i++) {
			bool seasoned = i == 1;
			var terms = CrewTerms(role);
			int wage = seasoned ? terms.SeniorLow + Pick($"wage{i}", terms.SeniorHigh - terms.SeniorLow + 1)
				: terms.Low + Pick($"wage{i}", terms.High - terms.Low + 1);
			var person = new OfficeCrewMember {
				Role = role,
				Name = ApplicantFirstNames[(first + 3 + i * 5) % ApplicantFirstNames.Length] + " " + ApplicantLastNames[(last + 3 + i * 7) % ApplicantLastNames.Length],
				LastJob = seasoned ? terms.SeniorJob : terms.LastJob,
				Trait = RollTraits($"{key}|{i}", CrewTraitPool(role)),
				Points = role == OfficeRole.Producer ? (seasoned ? 2 : 1) : 0,
				Commission = role == OfficeRole.Distribution && seasoned ? 2 + Pick($"commission{i}", 4) : 0,
				Guarantee = MathF.Round(wage * OfficeWageIndex(Label.homeCityId), MidpointRounding.AwayFromZero)
			};
			for (int s = 0; s < 5; s++) person.Skills.Add((seasoned ? 60 : 35) + Pick($"skill{i}.{s}", 26));
			search.Applicants.Add(person);
		}
		OfficeExpense(CrewSearchFee);
		Office.CrewSearch = search;
		message = $"Replies for the {CrewTitle(role).ToLowerInvariant()} are due {LocalSceneRoomService.Date(search.ReadyDay).ToHeadlineString()}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool SignCrewMember(string name, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var search = OfficeCrewRecruitment;
		var person = search != null && SceneDay >= search.ReadyDay ? search.Applicants.Find(a => a.Name == name) : null;
		if (person == null || OfficeCrew(person.Role) != null) { message = "That application is no longer open."; return false; }
		if (CrewHireBlock(person.Role) is { } block) { message = block; return false; }
		int start = NextOfficeStart(OfficeShift.FullWeek);
		AdvanceOfficeWork(OfficeNow);
		Office.Crew.Add(person with { Skills = person.Skills.ToList(), Practice = new(), StartDay = start, PaidThrough = start + 7,
			Guarantee = Math.Max(person.Guarantee, Money(OfficeMinimumWageAt(start) * 40f)) });
		Office.CrewSearch = null;
		message = $"{person.Name} starts {LocalSceneRoomService.Date(start).ToHeadlineString()}, Monday to Friday.";
		AddOfficePaper("Letter of employment", CrewLetter(person, message));
		ApplyStandingOrder();
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private static string CrewLetter(OfficeCrewMember person, string starts) =>
		$"{starts} {CrewTitle(person.Role)}. Guarantee ${person.Guarantee:F2} for a forty-hour week, paid after it is worked.\n" +
		(person.Commission > 0 ? $"Commission {person.Commission:F0}% of arrears they recover. " : person.Points > 0 ? $"{person.Points:F0} point(s) on sides they produce. " : "No commission. ") +
		(person.Role == OfficeRole.RoadRep ? $"Route expenses up to the limit you set for each trip, ${RouteExpenseLow:F0} to ${RouteExpenseHigh:F0}."
			: person.Role == OfficeRole.NationalPromo ? $"Telephone tolls up to the weekly cap on each campaign, ${NationalTollLow:F0} to ${NationalTollHigh:F0}."
			: "No expenses without your say.");

	private float AccruedCrewPay(OfficeCrewMember member) {
		if (member.Paused) return member.Arrears;
		int worked = 0;
		for (int day = member.PaidThrough - 7; day < SceneDay && day < member.PaidThrough; day++)
			if (day >= member.StartDay && OfficeShiftDay(day, OfficeShift.FullWeek)) worked++;
		return Money(member.Guarantee * Math.Min(5, worked) / 5f);
	}

	public void DismissCrewMember(OfficeRole role) => DismissCrewMember(role, out _);
	public bool DismissCrewMember(OfficeRole role, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficeCrew(role) is not { } member) { message = "There's nobody in that job to release."; return false; }
		AdvanceOfficeWork(OfficeNow);
		float owed = AccruedCrewPay(member);
		secretary.FinalWagesOwed += owed;
		Office.Crew.Remove(member);
		RecordDeparture(member.Name, "was released", owed, "");
		PayFinalOfficeWages();
		message = secretary.FinalWagesOwed > 0 ? $"{member.Name} has been released. You owe ${secretary.FinalWagesOwed:F2} in final wages." : $"{member.Name} has been released and paid up.";
		Changed?.Invoke();
		return true;
	}

	public bool SettleCrewArrears(OfficeRole role, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficeCrew(role) is not { Paused: true } member) { message = "There's no payroll on hold."; return false; }
		if (Label.cashReserves < member.Arrears) { message = $"The check requires ${member.Arrears:F2}."; return false; }
		AdvanceOfficeWork(OfficeNow);
		OfficeExpense(member.Arrears);
		member.Arrears = 0f;
		member.Paused = false;
		member.PausedDay = 0;
		member.StartDay = NextOfficeStart(OfficeShift.FullWeek);
		member.PaidThrough = member.StartDay + 7;
		message = $"{member.Name} returns {LocalSceneRoomService.Date(member.StartDay).ToHeadlineString()}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void CrewPayrollAtDawn() {
		foreach (var member in Office.Crew.Where(m => !m.Paused && m.PaidThrough <= SceneDay).ToArray()) {
			if (Label.cashReserves < member.Guarantee) {
				member.Paused = true;
				member.PausedDay = SceneDay;
				member.Arrears = member.Guarantee;
				Note($"There wasn't enough to pay {member.Name}. They're off the schedule until you settle it under STAFF.");
				FlagSkipStop("Office payroll needs your signature", EventType.Reminder);
				continue;
			}
			OfficeExpense(member.Guarantee);
			AccruePayrollWithholding(member.Guarantee);
			Note($"Paid {member.Name} ${member.Guarantee:F2} for the week.");
			member.LastCheck = new(SceneDay, member.PaidThrough - 7, member.Guarantee, 0);
			// The week now starting is paid at no less than the floor in force when it starts.
			float renewal = CrewWageFor(member, member.PaidThrough);
			if (renewal > member.Guarantee) Note($"The minimum wage takes {member.Name} to ${renewal:F2} a week.");
			member.Guarantee = renewal;
			member.PaidThrough += 7;
			member.WeeksPaid++;
			NotePromotion(member.Role);
			OfferIntroduction(member);
		}
	}

	private static float CrewWageFor(OfficeCrewMember member, int weekStart) =>
		Math.Max(member.Guarantee, Money(OfficeMinimumWageAt(weekStart) * 40f));

	/// <summary>Crew checks falling due after <paramref name="after"/> and on or before <paramref name="through"/>.</summary>
	private float ForecastCrewPay(int after, int through, float cash, List<CashLine> lines = null) {
		float total = 0f;
		foreach (var member in Office.Crew.Where(m => !m.Paused))
			for (int due = member.PaidThrough; due <= through; due += 7) {
				if (due <= after) continue;
				float wage = due == member.PaidThrough ? member.Guarantee : CrewWageFor(member, due - 7);
				bool covered = cash - total >= wage;
				lines?.Add(new(CashKind.Wages, $"{member.Name}, pay", wage, LocalSceneRoomService.Date(due), !covered));
				if (!covered) break;
				total += wage;
			}
		return total;
	}

	// ---- Claims and collections ------------------------------------------------------------------------------------

	public bool FileTransitClaim(int number, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var claim = Office.Claims.FirstOrDefault(c => c.Number == number);
		if (claim == null) { message = "That claim is closed."; return false; }
		if (!DeskSpendMinutes(FileMinutes(10, OfficeFixture.SteelFiles))) { message = "There isn't time to match the receipt today."; return false; }
		if (Office.Claims.Remove(claim)) SettleTransitClaim(claim);
		message = $"Claim filed. The carrier refunds ${claim.Charge:F2} carriage.";
		Changed?.Invoke();
		return true;
	}

	private void SettleTransitClaim(OfficeTransitClaim claim) {
		Label.cashReserves += claim.Charge;
		Label.monthlyExpenses -= claim.Charge;
		AddOfficePaper($"Claim on receipt {claim.Number}",
			$"{claim.Copies:N0} broken for {ShipmentShopName(claim.StopId)}. Carrier refunded ${claim.Charge:F2} carriage; the copies are written off.");
	}

	public static string ShortPaymentKindText(ShortPaymentKind kind) => kind switch {
		ShortPaymentKind.PhantomReturn => "claimed credit for \"returned\" records that never physically arrived",
		ShortPaymentKind.UnearnedDiscount => "deducted an excess / unearned off-invoice discount",
		ShortPaymentKind.NoChargeOrder => "booked bonus cartons as zero-charge \"free goods\"",
		ShortPaymentKind.PromoOverAllowance => "over-deducted freight, local advertising, and radio-promo allowances",
		_ => "paid less than invoice face"
	};

	/// <summary>Called when a house settles the player's invoice for less than its face.</summary>
	internal void RecordHouseShortPayment(string distributorId, float face, float paid) {
		float owed = Money(face - paid);
		if (Label == null || owed < 1f) return;
		string house = HouseFor(distributorId)?.distributorName ?? "A wholesale house";
		int idNum = ++Office.TicketNumber;
		string itemId = $"short|{SceneDay}|{distributorId}|{idNum}";
		var kind = (ShortPaymentKind)(1 + (int)(OfficeUnit($"{BandLife.WorldSeed}|tiffany|{itemId}") * 4));
		var item = new OfficeShortPayment { Id = itemId, House = house, DistributorId = distributorId,
			Face = face, Owed = owed, Day = SceneDay, Kind = kind };
		string caught = "";
		// Some deductions have been taken once before. It takes somebody who checks the numbers to see it.
		if (OfficeUnit($"{BandLife.WorldSeed}|twice|{item.Id}") < DuplicateDeductionChance && (StaffWith(SharpReturnsTrait) ?? ManagerName) is { } sharp) {
			item.FlaggedBy = sharp;
			caught = $" {sharp} checked the number: {house} has deducted invoice {idNum} twice.";
		}
		Office.ShortPayments.Add(item);
		string reason = ShortPaymentKindText(kind);
		AddOfficePaper("Short remittance", $"{house} paid ${paid:F2} on a ${face:F2} invoice — {reason}. ${owed:F2} deducted.{caught}");
		Note($"{house} paid ${paid:N2} on a ${face:N2} invoice ({reason}). The ${owed:N2} difference is on the desk.");
		Changed?.Invoke();
	}

	public bool AcceptShortPayment(string id, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var item = Office.ShortPayments.FirstOrDefault(s => s.Id == id);
		if (item == null) { message = "That item is closed."; return false; }
		Office.ShortPayments.Remove(item);
		message = $"Accepted {item.House}'s ${item.Owed:F2} deduction.";
		AddOfficePaper("Deduction accepted", message);
		Changed?.Invoke();
		return true;
	}

	public bool CanPursue(OfficeShortPayment item, CollectionStage how) => item.AnswerDay == 0 && how switch {
		CollectionStage.Reminded => item.Stage == CollectionStage.Open,
		CollectionStage.Demanded or CollectionStage.WithCollector => item.Stage is CollectionStage.Open or CollectionStage.Reminded,
		_ => false
	};

	/// <summary>A friendly reminder, a firm demand, or an outside collector. One letter is out at a time.</summary>
	public bool PursueShortPayment(string id, CollectionStage how, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var item = Office.ShortPayments.FirstOrDefault(s => s.Id == id);
		if (item == null || !CanPursue(item, how)) { message = "That step isn't open on this item."; return false; }
		if (!DeskSpendMinutes(10)) { message = "Matching the invoice and writing the house takes ten minutes."; return false; }
		SendCollection(item, how, 50);
		message = how == CollectionStage.WithCollector
			? $"The collector has the file. He keeps {CollectorShare(item):P0} of anything he gets."
			: $"Sent. Expect an answer around {LocalSceneRoomService.Date(item.AnswerDay).ToHeadlineString()}.";
		Changed?.Invoke();
		return true;
	}

	private void SendCollection(OfficeShortPayment item, CollectionStage how, int skill) {
		item.Stage = how;
		item.Skill = skill;
		item.AnswerDay = PostingDay + (how == CollectionStage.WithCollector ? 14 : 7);
		AddOfficePaper(how switch { CollectionStage.Reminded => "Friendly reminder", CollectionStage.Demanded => "Firm demand", _ => "Collector's engagement" },
			$"{item.House}: ${item.Owed:F2} short on a ${item.Face:F2} invoice. {PostingNote()}");
	}

	public float CollectorShare(OfficeShortPayment item) => .15f + .01f * (int)(OfficeUnit($"{BandLife.WorldSeed}|collector|{item.Id}") * 6);

	private void ResolveCollections() {
		var man = OfficeCrew(OfficeRole.Distribution);
		bool working = man != null && !man.Paused && SceneDay >= man.StartDay && OfficeWorkingDay(SceneDay, OfficeShift.FullWeek);
		if (working)
			foreach (var claim in Office.Claims.ToArray()) { Office.Claims.Remove(claim); SettleTransitClaim(claim); }
		Office.Claims.RemoveAll(c => SceneDay - c.Day >= ClaimDays);
		foreach (var item in Office.ShortPayments.ToArray()) {
			if (item.AnswerDay > 0 && item.AnswerDay <= SceneDay) AnswerCollection(item);
			else if (item.AnswerDay == 0 && SceneDay - item.Day >= ShortPaymentDays) Office.ShortPayments.Remove(item);
			// He sends the reminder himself; a demand or a collector waits for your signature.
			else if (working && item.AnswerDay == 0 && item.Stage == CollectionStage.Open) {
				item.Handler = man.Name;
				SendCollection(item, CollectionStage.Reminded, man.Skills[0]);
			}
		}
	}

	private void AnswerCollection(OfficeShortPayment item) {
		float kindMod = item.Kind switch {
			ShortPaymentKind.PhantomReturn => 0.12f,       // easy to prove wrong against signed carrier receipts
			ShortPaymentKind.NoChargeOrder => -0.10f,      // hard to fight without formal written distribution contracts
			ShortPaymentKind.PromoOverAllowance => -0.05f,
			_ => 0f
		};
		float chance = item.Stage switch { CollectionStage.Reminded => .30f, CollectionStage.Demanded => .50f, _ => .55f } + (item.Skill - 50) / 200f + kindMod;
		if (item.FlaggedBy != null) chance = DuplicateRecoveryChance;
		bool paid = OfficeUnit($"{BandLife.WorldSeed}|collect|{item.Id}|{(int)item.Stage}") < chance;
		item.AnswerDay = 0;
		if (!paid && item.Stage == CollectionStage.Reminded) {
			Note($"{item.House} didn't answer the reminder about ${item.Owed:N2}.");
			return;
		}
		Office.ShortPayments.Remove(item);
		if (!paid) {
			AddOfficePaper("Claim closed", $"{item.House} won't pay the ${item.Owed:F2}. Nothing more to send.");
			Note($"{item.House} won't pay the ${item.Owed:N2}.");
			return;
		}
		float fee = item.Stage == CollectionStage.WithCollector ? Money(item.Owed * CollectorShare(item)) : 0f;
		var check = PayByCheck(item.DistributorId ?? item.House, item.House, HouseTown(item.DistributorId), item.Owed, "deduction repaid");
		Label.lifetimeWholesaleWriteOffs -= item.Owed;
		if (fee > 0f) OfficeExpense(fee);
		string text = $"{item.House} paid the ${item.Owed:F2} it deducted." + (fee > 0f ? $" The collector kept ${fee:F2}." : "");
		// One commission on a recovery: the collector's, or else the man whose file it was.
		if (fee == 0f && item.Handler != null && OfficeCrew(OfficeRole.Distribution) is { Commission: > 0 } chief && chief.Name == item.Handler) {
			float cut = Money(item.Owed * chief.Commission / 100f);
			OfficeExpense(cut);
			text += $" {chief.Name}'s {chief.Commission:F0}% is ${cut:F2}.";
		}
		if (item.Handler != null && OfficeEmployee?.Person.Name == item.Handler)
			CreditSecretary($"Got {item.House}'s ${item.Owed:F2} deduction back.");
		AddOfficePaper("Recovered", text);
		Note(text + CheckWord(check));
	}

	private void BackRoomAtDawn() {
		Office.Released.RemoveAll(r => r.Day < SceneDay);
		Office.Introductions.RemoveAll(o => SceneDay - o.Day >= IntroductionOpenDays);
		AnnounceBroadcastLaw();
		DeliverReviewAtDawn();
		RoomAtDawn();
		if (Office.Packer is { } packer && packer.Day < SceneDay) Office.Packer = null;
		if (Office.CrewSearch is { } search && search.ReadyDay == SceneDay) {
			Note($"Applications for the {CrewTitle(search.Role).ToLowerInvariant()} came in. Look under STAFF.");
			FlagSkipStop("Back room applications arrived", EventType.Reminder);
		}
		CrewPayrollAtDawn();
		ChargeOverflowStorage();
		ResolveCollections();
		FieldAtDawn();
		CatalogAtDawn();
		MusicFanAtDawn();
		RelabelBadCredits();
		ApplyStandingOrder();
	}
}
