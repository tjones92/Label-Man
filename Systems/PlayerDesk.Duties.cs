using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The front desk's four general duties, in the order the owner leaves them (directive §6).</summary>
public enum OfficeDuty { Phones, Accounts, Mail, Packing }
/// <summary>What a countersigned authority card lets the front desk do without asking (directive §3).</summary>
public enum OfficeAuthority { Claims, Reminders, Statements, Messenger, Relief }

public sealed record OfficeIntroduction(string Id, int Day, string Staff, string StationId, string Callsign);

/// <summary>Duties, the hiring letter and authority card, and introductions that wait for consent. Player-side only; no
/// RNG draws.</summary>
public partial class PlayerDesk {
	public static readonly OfficeDuty[] DefaultDuties = { OfficeDuty.Phones, OfficeDuty.Accounts, OfficeDuty.Mail, OfficeDuty.Packing };
	public static readonly float[] ExpenseCeilings = { 0f, 3f, 6f, 10f };
	private const int StatementEveryDays = 28, IntroductionWeeks = 2, IntroductionOpenDays = 14;

	public static string DutyTitle(OfficeDuty duty) => duty switch {
		OfficeDuty.Phones => "Phones and visitors", OfficeDuty.Accounts => "Accounts",
		OfficeDuty.Mail => "Papers and mail", _ => "Packing and errands"
	};
	public static string AuthorityTitle(OfficeAuthority power) => power switch {
		OfficeAuthority.Claims => "File carrier claims", OfficeAuthority.Reminders => "Send a friendly reminder on a short payment",
		OfficeAuthority.Statements => "Draw royalty statements once a month", OfficeAuthority.Messenger => "Send a signed proof by messenger when time runs short",
		_ => "Book the Saturday packer when three tickets are waiting"
	};

	// ---- The four duties --------------------------------------------------------------------------------------------

	private static List<OfficeDuty> DutiesOf(OfficeEmployment employee) =>
		employee?.Duties is { Count: 4 } order ? order
		: employee?.MailingFirst == true ? new() { OfficeDuty.Mail, OfficeDuty.Phones, OfficeDuty.Accounts, OfficeDuty.Packing }
		: DefaultDuties.ToList();
	public IReadOnlyList<OfficeDuty> OfficeDuties => DutiesOf(OfficeEmployee);

	private void SetDuties(OfficeEmployment employee, List<OfficeDuty> order) {
		employee.Duties = order;
		employee.MailingFirst = order.IndexOf(OfficeDuty.Mail) < order.IndexOf(OfficeDuty.Phones);
	}

	/// <summary>The older two-way instruction: the mail ahead of the telephone, or behind it.</summary>
	private void OrderMailAndPhones(OfficeEmployment employee, bool mailingFirst) {
		if (mailingFirst == employee.MailingFirst) return;
		var order = DutiesOf(employee).ToList();
		order.Remove(OfficeDuty.Mail);
		order.Insert(order.IndexOf(OfficeDuty.Phones) + (mailingFirst ? 0 : 1), OfficeDuty.Mail);
		SetDuties(employee, order);
	}

	public bool MoveOfficeDuty(OfficeDuty duty, int step, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficeEmployee is not { Paused: false } employee || employee.Person.Shift == OfficeShift.Legacy) {
			message = "There is no signed schedule to change.";
			return false;
		}
		var order = DutiesOf(employee).ToList();
		int at = order.IndexOf(duty), to = at + Math.Sign(step);
		if (to < 0 || to >= order.Count || to == at) { message = "It's already at that end of the list."; return false; }
		AdvanceOfficeWork(OfficeNow);
		(order[at], order[to]) = (order[to], order[at]);
		SetDuties(employee, order);
		message = $"{DutyTitle(duty)} is now number {to + 1}.";
		Changed?.Invoke();
		return true;
	}

	private bool DutyWaiting(OfficeDuty duty, int day) => duty switch {
		OfficeDuty.Mail => secretary.Mailing != null,
		OfficeDuty.Packing => Office.PickTickets.Count > 0 && DeskPacks(day) && SecretaryLifts,
		OfficeDuty.Accounts => NextAccountsJob() != null,
		_ => false
	};

	/// <summary>A telephone rings through when something ranked above it is in the front desk's hands.</summary>
	private bool PhonesYield(int day) =>
		DutiesOf(OfficeEmployee).TakeWhile(d => d != OfficeDuty.Phones).Any(d => DutyWaiting(d, day));

	// ---- Accounts work the card allows ------------------------------------------------------------------------------

	private bool CardAllows(OfficeAuthority power) => OfficeEmployee?.Authority?.Contains(power) == true;

	private sealed record AccountsJob(int Minutes, Action Do);

	private AccountsJob NextAccountsJob() {
		if (OfficeEmployee?.Authority is not { Count: > 0 }) return null;
		bool collector = OfficeCrew(OfficeRole.Distribution) is { Paused: false };
		if (!collector && CardAllows(OfficeAuthority.Claims) && Office.Claims.Count > 0) {
			var claim = Office.Claims[0];
			return new(10, () => {
				Office.Claims.Remove(claim);
				SettleTransitClaim(claim);
				CreditSecretary($"Filed the claim on receipt {claim.Number}.");
			});
		}
		if (!collector && CardAllows(OfficeAuthority.Reminders) &&
			Office.ShortPayments.FirstOrDefault(s => CanPursue(s, CollectionStage.Reminded)) is { } item)
			return new(10, () => {
				item.Handler = OfficeEmployee.Person.Name;
				SendCollection(item, CollectionStage.Reminded, OfficeEmployee.Person.Bookkeeping * 10);
			});
		if (CardAllows(OfficeAuthority.Statements) && OfficeCrew(OfficeRole.Publishing) is not { Paused: false }) {
			var due = ReleasedRecords.Select(r => r.baseRecord?.recordId).FirstOrDefault(id => id != null &&
				Catalog.Statements.All(s => s.RecordId != id || SceneDay - s.Day >= StatementEveryDays) && StatementOutOfDate(id));
			if (due != null) return new(StatementMinutes, () => {
				FileStatement(RoyaltyFigures(due));
				CreditSecretary($"Drew the royalty statement on “{TitleForRecord(due)}”.");
			});
		}
		return null;
	}

	/// <summary>A signed proof still on the desk with the cutoff coming: the card sends it, inside the week's ceiling.</summary>
	private void SendProofsOnCard(int until) {
		if (!CardAllows(OfficeAuthority.Messenger)) return;
		var employee = OfficeEmployee;
		for (int i = 0; i < Office.Proofs.Count; i++) {
			var proof = Office.Proofs[i];
			if (proof.Returned || proof.ReceivedMinute.HasValue || proof.CourierArrives.HasValue || !proof.SignedMinute.HasValue) continue;
			int leave = proof.Cutoff - MessengerMinutes - 15;
			if (proof.Day * MinutesPerDay + leave > until || proof.SignedMinute.Value > leave || !SecretaryShiftAt(proof.Day, leave, out _)) continue;
			if (employee.PettySpent + MessengerFee > employee.ExpenseLimit || Label.cashReserves < MessengerFee) continue;
			employee.PettySpent += MessengerFee;
			OfficeExpense(MessengerFee);
			Office.Proofs[i] = proof with { CourierArrives = leave + MessengerMinutes };
			Note($"{employee.Person.Name} sent the signed proof for “{proof.ATitle}” by messenger, ${MessengerFee:F2} on the card.");
		}
	}

	// ---- The hiring letter and the card -----------------------------------------------------------------------------

	private string EmploymentLetter(OfficeEmployment employee) =>
		$"{employee.Person.Name}, {OfficeJobTitle(employee).ToLowerInvariant()}. {OfficeShiftText(employee.Person.Shift)}.\n" +
		$"Guarantee ${employee.Guarantee:F2} a week, paid after the week is worked; first payday {SecretaryPayday}.\n" +
		"Up to 15 extra hours at time and a half, only when you say so. No commission.\n" +
		"No money from the drawer and no checkbook until you countersign an authority card.";

	public bool SignAuthorityCard(IReadOnlyCollection<OfficeAuthority> powers, float ceiling, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (OfficeEmployee is not { Paused: false } employee) { message = "There's nobody to hold a card."; return false; }
		if (!ExpenseCeilings.Contains(ceiling)) { message = "Choose one of the printed ceilings."; return false; }
		if (powers.Contains(OfficeAuthority.Messenger) && ceiling < MessengerFee) { message = "A messenger needs money on the card. Choose a ceiling."; return false; }
		if (powers.Contains(OfficeAuthority.Relief) && !OfficeManagerOnStaff) { message = "Booking relief is an office manager's job."; return false; }
		if (!DeskSpendMinutes(ExceptionSignMinutes)) { message = "There isn't time to sign it today."; return false; }
		employee.Authority = powers.Distinct().OrderBy(p => p).ToList();
		employee.ExpenseLimit = ceiling;
		message = employee.Authority.Count == 0 ? $"Signed: {employee.Person.Name} brings everything to you."
			: $"Countersigned {employee.Person.Name}'s card: {Plural.Of(employee.Authority.Count, "thing")} without asking" +
				(ceiling > 0 ? $", ${ceiling:F0} a week for expenses." : ".");
		AddOfficePaper("Authority card", $"{message}\n{string.Join("\n", employee.Authority.Select(AuthorityTitle))}");
		ApplyRelief();
		Changed?.Invoke();
		return true;
	}

	// ---- Introductions ----------------------------------------------------------------------------------------------

	public IReadOnlyList<OfficeIntroduction> OfficeIntroductions => Office.Introductions;

	/// <summary>After a couple of weeks a field or national man offers to introduce the owner to somebody they know. It
	/// becomes the label's contact only if the owner says yes.</summary>
	private void OfferIntroduction(OfficeCrewMember member) {
		if (member.Role is not (OfficeRole.RoadRep or OfficeRole.NationalPromo) || member.OfferedIntroduction || member.WeeksPaid < IntroductionWeeks) return;
		member.OfferedIntroduction = true;
		var station = (ChartManager.Instance?.ReporterStationsInRegion(Label.homeRegion) ?? Array.Empty<RadioStation>())
			.Where(s => s != null && rolodex.All(e => e.stationId != s.stationId))
			.OrderBy(s => FieldUnit($"introduce|{member.Name}|{s.stationId}")).FirstOrDefault();
		if (station == null) return;
		// The name is only made up when it goes in the book (it draws from the world's stream, which payday must not).
		Office.Introductions.Add(new($"intro|{SceneDay}|{station.stationId}", SceneDay, member.Name, station.stationId, station.callsign));
		Note($"{member.Name} knows the man on the air at {station.callsign} and offers to introduce you. It's in the signature basket.");
	}

	public bool AnswerIntroduction(string id, bool accept, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var offer = Office.Introductions.FirstOrDefault(o => o.Id == id);
		if (offer == null) { message = "That offer has lapsed."; return false; }
		var station = (ChartManager.Instance?.ReporterStationsInRegion(Label.homeRegion) ?? Array.Empty<RadioStation>())
			.FirstOrDefault(s => s?.stationId == offer.StationId);
		if (accept && station == null) { message = "That station has changed hands."; return false; }
		Office.Introductions.Remove(offer);
		if (accept) EnsureStationEntry(station, true, $"{offer.Staff} introduced you, by letter.");
		string jock = accept ? rolodex.First(e => e.stationId == offer.StationId).displayName : null;
		message = accept ? $"{jock} at {offer.Callsign} is in your book." : $"You told {offer.Staff} to keep that one to themselves.";
		AddOfficePaper(accept ? "Introduction" : "Introduction declined", $"{offer.Staff}, {offer.Callsign}. {message}");
		Changed?.Invoke();
		return true;
	}
}
