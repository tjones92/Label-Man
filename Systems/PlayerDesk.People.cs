using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One piece of work done toward another desk. The list is the reference a promotion rests on.</summary>
public sealed record OfficeAssignment(OfficeRole Toward, int Day, string Text);

/// <summary>A producer's negotiated share of one side.</summary>
public sealed record OfficeSidePoints(string RecordId, string MasterId, string Producer, float Percent);

/// <summary>
/// Careers, commissions and traits (staffing directive §7). Somebody who has put in four paid weeks and three pieces of
/// another desk's work can be offered that desk: the same person, with their trait, strain, contacts and pay history, and
/// the old post left vacant. A producer's points and a distribution man's commission are terms of hire.
/// </summary>
public partial class PlayerDesk {
	public const string MusicFanTrait = "Music fan: comes back to a side that got overlooked";
	public const string NoLiftingTrait = "Won't lift boxes: no packing";
	public const string NightDispatcherTrait = "Knows the night dispatcher: can have a late carton held for the bus";
	public const string ChatterboxTrait = "Chatterbox: every outgoing call runs a minute long";
	public const string SharpReturnsTrait = "Sharp on returns: catches a deduction taken twice";
	public const int PromotionWeeks = 4, PromotionAssignments = 3, LateBusCutoffMinute = 17 * 60;
	private const float DuplicateDeductionChance = .25f, DuplicateRecoveryChance = .95f;
	private const int AssignmentsKept = 6;

	public static bool HasTrait(string traits, string trait) => traits?.Contains(trait) == true;

	/// <summary>One trait, now and then two, from the ones that change something in the job applied for.</summary>
	private static string RollTraits(string key, params string[] pool) {
		if (pool.Length == 0) return null;
		int first = (int)(OfficeUnit(key + "|trait") * pool.Length);
		string traits = pool[first];
		if (pool.Length > 1 && OfficeUnit(key + "|second") < .25f)
			traits += "\n" + pool[(first + 1 + (int)(OfficeUnit(key + "|which") * (pool.Length - 1))) % pool.Length];
		return traits;
	}

	private static string[] CrewTraitPool(OfficeRole role) => role switch {
		OfficeRole.ShippingClerk => new[] { NightDispatcherTrait, SharpReturnsTrait },
		OfficeRole.Distribution => new[] { SharpReturnsTrait },
		OfficeRole.Arranger or OfficeRole.Producer => new[] { PerfectionistTrait, MusicFanTrait },
		OfficeRole.NationalPromo => new[] { ChatterboxTrait, MusicFanTrait },
		OfficeRole.Publishing => new[] { SharpReturnsTrait, MusicFanTrait },
		_ => new[] { MusicFanTrait }
	};

	/// <summary>The traits of whoever on the payroll goes by this name.</summary>
	private string TraitsOf(string name) => name == null ? null
		: OfficeEmployee?.Person.Name == name ? OfficeEmployee.Person.Trait
		: Office.Crew.FirstOrDefault(m => m.Name == name)?.Trait;

	private bool SecretaryLifts => !HasTrait(OfficeEmployee?.Person.Trait, NoLiftingTrait);

	/// <summary>Somebody on duty's roster with the trait, or null.</summary>
	private string StaffWith(string trait) =>
		OfficeEmployee is { Paused: false } e && SceneDay >= e.StartDay && HasTrait(e.Person.Trait, trait) ? e.Person.Name
		: Office.Crew.FirstOrDefault(m => !m.Paused && SceneDay >= m.StartDay && HasTrait(m.Trait, trait))?.Name;

	/// <summary>A music fan's Monday: one side, named once, with a reason that's true on the day.</summary>
	private void MusicFanAtDawn() {
		if (LocalSceneRoomService.Date(SceneDay).DayOfWeek != DayOfWeek.Monday || StaffWith(MusicFanTrait) is not { } fan) return;
		var seen = Field.NotedSides;
		var flip = ReleasedRecords.Select(r => r.baseRecord)
			.Where(r => !string.IsNullOrEmpty(r.bSideTitle) && r.bSideHookStrength > r.hookStrength && !seen.Contains("flip:" + r.recordId))
			.OrderByDescending(r => r.bSideHookStrength - r.hookStrength).ThenBy(r => r.recordId, StringComparer.Ordinal).FirstOrDefault();
		if (flip != null) {
			seen.Add("flip:" + flip.recordId);
			Remind(fan, $"“{flip.bSideTitle}” has a better hook than “{flip.title}”, the side you pushed. Worth turning over.");
			return;
		}
		var shelved = masters.Where(m => !m.Released && !m.Scheduled && m.Record != null && !seen.Contains("shelf:" + m.Record.recordId))
			.OrderByDescending(m => m.Record.hookStrength).ThenBy(m => m.Record.recordId, StringComparer.Ordinal).FirstOrDefault();
		if (shelved == null) return;
		seen.Add("shelf:" + shelved.Record.recordId);
		Remind(fan, $"“{shelved.SongTitle}” is still on the shelf, and nothing unheard there has a better hook.");

		void Remind(string name, string text) {
			AddOfficePaper($"A note from {name}", text);
			Note($"{name} left a note: {text}");
		}
	}

	// ---- Promotions ------------------------------------------------------------------------------------------------

	/// <summary>Where a desk leads. Null stands for the front desk.</summary>
	public static IReadOnlyList<OfficeRole> PromotionsFrom(OfficeRole? from) => from switch {
		null => new[] { OfficeRole.Publishing },
		OfficeRole.ShippingClerk => new[] { OfficeRole.Distribution },
		OfficeRole.RoadRep => new[] { OfficeRole.Distribution, OfficeRole.NationalPromo },
		OfficeRole.Arranger => new[] { OfficeRole.Producer },
		_ => Array.Empty<OfficeRole>()
	};

	public int AssignmentsToward(OfficeRole? from, OfficeRole to) =>
		(from is { } role ? OfficeCrew(role)?.Practice : OfficeEmployee?.Practice)?.Count(a => a.Toward == to) ?? 0;

	/// <summary>Why the offer can't be made yet, or null.</summary>
	public string PromotionBlock(OfficeRole? from, OfficeRole to) {
		if (!PromotionsFrom(from).Contains(to)) return "That isn't a step from this desk.";
		var member = from is { } role ? OfficeCrew(role) : null;
		var employee = from == null ? OfficeEmployee : null;
		if (member == null && employee == null) return "That desk is empty.";
		if (member?.Paused ?? employee.Paused) return "Settle the payroll first.";
		string name = member?.Name ?? employee.Person.Name;
		if ((member?.WeeksPaid ?? employee.WeeksPaid) < PromotionWeeks) return $"{name} needs {PromotionWeeks} paid weeks here.";
		if (AssignmentsToward(from, to) < PromotionAssignments)
			return $"{name} has done {AssignmentsToward(from, to)} of {PromotionAssignments} pieces of that work.";
		bool qualified = (from, to) switch {
			(null, _) => employee.Person.Bookkeeping >= 6,
			(OfficeRole.ShippingClerk, _) => member.Skills[3] >= 55,
			(OfficeRole.RoadRep, OfficeRole.Distribution) => member.Skills[4] >= 55,
			(OfficeRole.RoadRep, _) => member.Skills[0] >= 55,
			_ => member.Skills[3] >= 55
		};
		if (!qualified) return $"{name} isn't up to the {CrewTitle(to).ToLowerInvariant()}'s work.";
		if (OfficeCrew(to) != null) return $"The {CrewTitle(to).ToLowerInvariant()}'s desk is taken.";
		if (to == OfficeRole.Distribution && !Office.Storefront) return "There's no room for that desk upstairs. Take the storefront first.";
		if (from == OfficeRole.RoadRep && Field.Route?.OutTown != null) return "Wait until the trip is back in.";
		if (from == OfficeRole.Arranger && Field.Date?.Producer == name) return $"{name} has a date to run first.";
		return null;
	}

	/// <summary>The weekly wage that goes with the offer: the new desk's junior rate, and never a cut.</summary>
	public float PromotionWage(OfficeRole? from, OfficeRole to) {
		float current = (from is { } role ? OfficeCrew(role)?.Guarantee : OfficeEmployee?.Guarantee) ?? 0f;
		float rate = MathF.Round(CrewTerms(to).Low * OfficeWageIndex(Label.homeCityId), MidpointRounding.AwayFromZero);
		return Money(Math.Max(Math.Max(rate, current + 5f), OfficeMinimumWageAt(NextOfficeStart(OfficeShift.FullWeek)) * 40f));
	}

	public bool Promote(OfficeRole? from, OfficeRole to, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (PromotionBlock(from, to) is { } block) { message = block; return false; }
		AdvanceOfficeWork(OfficeNow);
		// Catching the office up may have sent the road man out, or started something that pins somebody down.
		if (PromotionBlock(from, to) is { } since) { message = since; return false; }
		float wage = PromotionWage(from, to);
		int start = NextOfficeStart(OfficeShift.FullWeek);
		OfficeCrewMember person;
		if (from is { } role) {
			var old = OfficeCrew(role);
			secretary.FinalWagesOwed += AccruedCrewPay(old);
			Office.Crew.Remove(old);
			person = old with {
				Role = to, LastJob = $"Promoted from {CrewTitle(role).ToLowerInvariant()}", Skills = PromotedSkills(role, old.Skills),
				Practice = old.Practice.ToList(), PromotionNoted = false,
				Points = to == OfficeRole.Producer ? Math.Max(1f, old.Points) : old.Points
			};
			if (role == OfficeRole.RoadRep) Field.Route = null;
		} else {
			var employee = OfficeEmployee;
			var file = employee.Person;
			secretary.FinalWagesOwed += AccruedOfficeBase(employee) + OfficeExtraPay(employee);
			// Skills in Publishing order: rights research, pitching, accounting, claims, diplomacy.
			person = new() {
				Role = to, Name = file.Name, LastJob = "Promoted from the front desk", Trait = file.Trait,
				Strain = employee.Strain, WeeksPaid = employee.WeeksPaid, LastCheck = employee.LastCheck,
				Practice = employee.Practice.ToList(),
				Skills = new() { Math.Min(100, file.AdminSpeed * 7), 40, Math.Min(100, file.Bookkeeping * 10),
					Math.Min(100, file.Bookkeeping * 8), Math.Min(100, file.Switchboard * 9) }
			};
			secretary.Employee = null;
			secretary.PaidThrough = null;
			secretary.BusyUntil = 0;
		}
		person.StartDay = start;
		person.PaidThrough = start + 7;
		person.Guarantee = wage;
		person.Arrears = 0f;
		person.BusyUntil = 0;
		Office.Crew.Add(person);
		PayFinalOfficeWages();
		string reference = string.Join("\n", person.Practice.Where(a => a.Toward == to).Take(PromotionAssignments)
			.Select(a => $"{LocalSceneRoomService.Date(a.Day).ToShortString()} · {a.Text}"));
		message = $"{person.Name} takes the {CrewTitle(to).ToLowerInvariant()}'s desk {LocalSceneRoomService.Date(start).ToHeadlineString()} at ${wage:F2} a week.";
		AddOfficePaper("Appointment", $"{message}\nOn the strength of:\n{reference}");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>What carries over to the new desk, in its own skill order.</summary>
	private static List<int> PromotedSkills(OfficeRole from, List<int> old) => from switch {
		// Count, packing, routing, claims, stamina → collections, return audit, plant credit, account terms, judgment.
		OfficeRole.ShippingClerk => new() { old[3], old[0], old[2], old[2], old[0] },
		// Station contacts, retail routes, endurance, reporting, judgment.
		OfficeRole.RoadRep => new() { old[0], old[1], old[2], old[3], old[4] },
		_ => old.ToList()
	};

	private void Credit(OfficeCrewMember member, OfficeRole toward, string text) {
		if (member == null || !PromotionsFrom(member.Role).Contains(toward)) return;
		AddAssignment(member.Practice, toward, text);
		NotePromotion(member.Role);
	}

	private void CreditSecretary(string text) {
		if (OfficeEmployee is not { } employee) return;
		AddAssignment(employee.Practice, OfficeRole.Publishing, text);
		NotePromotion(null);
	}

	private void AddAssignment(List<OfficeAssignment> practice, OfficeRole toward, string text) {
		practice.Add(new(toward, SceneDay, text));
		while (practice.Count(a => a.Toward == toward) > AssignmentsKept) practice.Remove(practice.First(a => a.Toward == toward));
	}

	/// <summary>Says once that somebody can be offered a desk.</summary>
	private void NotePromotion(OfficeRole? from) {
		var member = from is { } role ? OfficeCrew(role) : null;
		var employee = from == null ? OfficeEmployee : null;
		if (member?.PromotionNoted ?? employee?.PromotionNoted ?? true) return;
		foreach (var to in PromotionsFrom(from)) {
			if (PromotionBlock(from, to) != null) continue;
			if (member != null) member.PromotionNoted = true; else employee.PromotionNoted = true;
			string name = member?.Name ?? employee.Person.Name;
			Note($"{name} has the weeks and the work for the {CrewTitle(to).ToLowerInvariant()}'s desk. Offer it under STAFF.");
			return;
		}
	}

	// ---- Bookkeeping the front desk can be given --------------------------------------------------------------------

	/// <summary>Minutes the secretary needs for a piece of bookkeeping, or 0 when they can't take it now.</summary>
	private int SecretaryBooksMinutes(int standard) {
		if (OfficeEmployee is not { } employee || secretary.BusyUntil > OfficeNow) return 0;
		int minutes = Math.Max(1, (int)Math.Ceiling(standard * (1.25 - employee.Person.Bookkeeping * .05)));
		return SecretaryShiftAt(SceneDay, NowMinute, out _) && SecretaryShiftAt(SceneDay, NowMinute + minutes - 1, out _) ? minutes : 0;
	}

	public bool SecretaryCanDoBooks => SecretaryBooksMinutes(10) > 0;

	private bool GiveSecretaryBooks(int standard, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		int minutes = SecretaryBooksMinutes(standard);
		if (minutes == 0) { message = "The front desk has to be in, free, and have the time before their day ends."; return false; }
		AdvanceOfficeWork(OfficeNow);
		secretary.BusyUntil = OfficeNow + minutes;
		return true;
	}

	public bool SecretaryFileClaim(int number, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var claim = Office.Claims.FirstOrDefault(c => c.Number == number);
		if (claim == null) { message = "That claim is closed."; return false; }
		if (!GiveSecretaryBooks(10, out message)) return false;
		Office.Claims.Remove(claim);
		SettleTransitClaim(claim);
		message = $"{OfficeEmployee.Person.Name} filed the claim on receipt {claim.Number}.";
		CreditSecretary($"Filed the claim on receipt {claim.Number}.");
		Changed?.Invoke();
		return true;
	}

	public bool SecretaryRemind(string id, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var item = Office.ShortPayments.FirstOrDefault(s => s.Id == id);
		if (item == null || !CanPursue(item, CollectionStage.Reminded)) { message = "A reminder isn't open on this item."; return false; }
		if (!GiveSecretaryBooks(10, out message)) return false;
		SendCollection(item, CollectionStage.Reminded, OfficeEmployee.Person.Bookkeeping * 10);
		item.Handler = OfficeEmployee.Person.Name;
		message = $"{item.Handler} sent {item.House} a reminder.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>A statement is only worth drawing when copies have moved since the last one.</summary>
	public bool StatementOutOfDate(string recordId) => RoyaltyFigures(recordId) is { } figures &&
		figures.Units > (Catalog.Statements.FirstOrDefault(s => s.RecordId == figures.RecordId)?.Units ?? 0);

	public bool SecretaryStatement(string recordId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!StatementOutOfDate(recordId)) { message = "Nothing has sold since the last statement."; return false; }
		if (!GiveSecretaryBooks(StatementMinutes, out message)) return false;
		FileStatement(RoyaltyFigures(recordId));
		message = $"{OfficeEmployee.Person.Name} drew the statement on “{TitleForRecord(recordId)}”.";
		CreditSecretary($"Drew the royalty statement on “{TitleForRecord(recordId)}”.");
		Changed?.Invoke();
		return true;
	}

	// ---- Producer points ---------------------------------------------------------------------------------------------

	public float ProducerPointsOwed => Money(Catalog.Owed.Where(o => o.ArtistId.StartsWith("producer:", StringComparison.Ordinal)).Sum(o => o.Amount));

	/// <summary>Accrues points on what the label takes in for a record, or strikes them for returned copies. A single's two
	/// sides split the receipts; an album splits them by track.</summary>
	internal void OweProducerPoints(Record record, float receipts) {
		if (record == null || receipts == 0f || !float.IsFinite(receipts) || Catalog.Points.Count == 0) return;
		var tracks = record.format == ReleaseFormat.Album ? record.album?.trackRefs : null;
		bool flip = !string.IsNullOrEmpty(record.bSideMasterId) || !string.IsNullOrEmpty(record.bSideSongId);
		float share = tracks?.Length > 0 ? 1f / tracks.Length : flip ? .5f : 1f;
		foreach (var side in Catalog.Points) {
			bool named = tracks?.Length > 0
				? tracks.Any(t => t != null && (t.sourceRecordId == side.RecordId || !string.IsNullOrEmpty(side.MasterId) && t.masterId == side.MasterId))
				: side.RecordId == record.recordId || !string.IsNullOrEmpty(side.MasterId) && side.MasterId == record.bSideMasterId;
			if (!named) continue;
			float amount = receipts * share * side.Percent / 100f;
			string payee = "producer:" + side.Producer;
			if (amount > 0f) {
				OweRoyalty(payee, amount);
				// Not held back out of the sale's own net, so it isn't part of the week's banked adjustment.
				Catalog.KeptThisWeek -= amount;
			} else amount = -ForgiveRoyalty(payee, -amount);
			Label.monthlyExpenses += amount;
		}
	}

	private Record RecordOrMaster(string recordId) => ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId)?.baseRecord
		?? masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record
		?? (Catalog.Points.Any(p => p.RecordId == recordId) ? new Record { recordId = recordId, format = ReleaseFormat.Single } : null);
}
