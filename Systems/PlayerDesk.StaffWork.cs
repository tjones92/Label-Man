using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record OfficeTermsDraft(string DistributorId, string House, int Day);
/// <summary>A house's answer on terms. Weeks 0 is a refusal.</summary>
public sealed record OfficeHouseTerms(string DistributorId, int Weeks, int Day);
public sealed record OfficeRehearsal(string ArtistId, int Day);
public enum OfficeMix { Punchy, Clean, Experimental }

/// <summary>Named work the specialists were missing (directive §7): changed credit terms, the engineer's repairs, outside
/// bookings and mixes, an A&amp;R man's rehearsals, and the 1960 broadcast law. Player-side only; keyed hashes, no RNG
/// draws.</summary>
public partial class PlayerDesk {
	private const int TermsRetryDays = 84, OutsideEveningLow = 20, OutsideEveningSpan = 16;
	private const float RepairManFee = 60f, RehearsalRoomFee = 8f, HiredRehearsalHours = 3f;
	private const string OneStopPrefix = "onestop_";

	// ---- Credit terms -----------------------------------------------------------------------------------------------

	public IReadOnlyList<OfficeTermsDraft> TermsDrafts => Office.TermsDrafts;
	public bool IsCashOnly(string stopId) => secretary?.Account?.CashOnly?.Contains(stopId) == true;
	public bool OneStopOnTerms(PlayerStop stop) => stop is { OneStopTrusted: true } && !IsCashOnly(stop.StopId);

	/// <summary>The weeks a wholesale house takes to pay this label, after anything agreed.</summary>
	public int PlayerHouseTermWeeks(IndependentDistributor house) =>
		secretary?.Account?.HouseTerms?.LastOrDefault(t => t.DistributorId == house.distributorId && t.Weeks > 0)?.Weeks ?? house.paymentTermWeeks;

	private OfficeCrewMember CreditMan => OfficeCrew(OfficeRole.Distribution) is { Paused: false } man && SceneDay >= man.StartDay ? man : null;

	/// <summary>The accounts whose terms can be talked about: one-stops on net, and wholesale houses that owe or short us.</summary>
	public IEnumerable<(string Id, string Name)> TermsAccounts() {
		if (Label == null) yield break;
		foreach (var stop in EnsureStops().Values.Where(s => s.Kind == StopKind.OneStop && s.OneStopTrusted && !IsCashOnly(s.StopId)))
			yield return (OneStopPrefix + stop.StopId, stop.DisplayName);
		foreach (var id in Label.wholesaleReceivables.Select(r => r.DistributorId).Concat(Office.ShortPayments.Select(s => s.DistributorId))
				.Where(id => id != null && !id.StartsWith(OneStopPrefix, StringComparison.Ordinal)).Distinct())
			if (HouseFor(id) != null) yield return (id, DistributorName(id));
	}

	public string TermsBlock(string distributorId) {
		if (CreditMan == null) return "Changing a house's terms is a distribution man's job.";
		if (distributorId == null) return "There's no account behind that one.";
		if (Office.TermsDrafts.Any(d => d.DistributorId == distributorId)) return "Changed terms are waiting for your signature.";
		if (distributorId.StartsWith(OneStopPrefix, StringComparison.Ordinal))
			return IsCashOnly(distributorId[OneStopPrefix.Length..]) ? "They pay cash now." : null;
		var house = HouseFor(distributorId);
		if (house == null) return "There's no account behind that one.";
		var answer = Office.HouseTerms.LastOrDefault(t => t.DistributorId == distributorId);
		if (answer?.Weeks > 0) return $"They pay in {answer.Weeks} weeks now.";
		if (answer != null && SceneDay - answer.Day < TermsRetryDays) return "They said no. Ask again after the quarter.";
		return house.paymentTermWeeks <= 2 ? "Their terms are as short as anybody's." : null;
	}

	/// <summary>The distribution man writes it up; it takes the owner's signature to go.</summary>
	public bool DraftTerms(string distributorId, string house, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (TermsBlock(distributorId) is { } block) { message = block; return false; }
		Office.TermsDrafts.Add(new(distributorId, house, SceneDay));
		message = $"{CreditMan.Name} has written up new terms for {house}. They're in the signature basket.";
		Changed?.Invoke();
		return true;
	}

	public string TermsDraftText(OfficeTermsDraft draft) => draft.DistributorId.StartsWith(OneStopPrefix, StringComparison.Ordinal)
		? "Cash on delivery from now on. They'll buy at the counter, and stop ringing with reorders."
		: $"Payment in {Math.Max(2, (HouseFor(draft.DistributorId)?.paymentTermWeeks ?? 4) / 2)} weeks instead of {HouseFor(draft.DistributorId)?.paymentTermWeeks ?? 4}. They may refuse.";

	public bool SignTerms(string distributorId, bool send, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var draft = Office.TermsDrafts.FirstOrDefault(d => d.DistributorId == distributorId);
		if (draft == null) { message = "That paper is gone."; return false; }
		if (!send) {
			Office.TermsDrafts.Remove(draft);
			message = $"Tore up the new terms for {draft.House}.";
			Changed?.Invoke();
			return true;
		}
		if (!DeskSpendMinutes(ExceptionSignMinutes)) { message = "There isn't time to sign it today."; return false; }
		Office.TermsDrafts.Remove(draft);
		if (distributorId.StartsWith(OneStopPrefix, StringComparison.Ordinal)) {
			Office.CashOnly.Add(distributorId[OneStopPrefix.Length..]);
			message = $"{draft.House} pays cash on delivery from now on.";
		} else {
			var house = HouseFor(distributorId);
			int skill = CreditMan?.Skills[3] ?? 40;
			bool agreed = house != null && OfficeUnit($"{BandLife.WorldSeed}|terms|{distributorId}|{SceneDay / TermsRetryDays}") < .35f + skill / 200f;
			int weeks = agreed ? Math.Max(2, house.paymentTermWeeks / 2) : 0;
			Office.HouseTerms.Add(new(distributorId, weeks, SceneDay));
			message = agreed ? $"{draft.House} agrees to pay in {weeks} weeks on what ships from now." : $"{draft.House} won't shorten its terms.";
		}
		AddOfficePaper("Terms of account", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- The engineer -----------------------------------------------------------------------------------------------

	public bool OwnedRoomDown => secretary?.Account?.Catalog?.Room is { Broken: true } room && (room.RepairDay == 0 || SceneDay < room.RepairDay);
	private OfficeCrewMember Engineer => OfficeCrew(OfficeRole.Engineer) is { Paused: false } e && SceneDay >= e.StartDay ? e : null;

	public float RepairQuote => Engineer == null ? RepairManFee
		: 10f + (int)(OfficeUnit($"{BandLife.WorldSeed}|parts|{Label.labelId}|{SceneDay / 7}") * 31);
	public int RepairDays => Engineer is { } e ? 1 + (100 - e.Skills[3]) / 30 : 7;

	public bool RepairRoom(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Catalog.Room is not { Broken: true, RepairDay: 0 } room) { message = "Nothing is waiting on a repair."; return false; }
		float cost = RepairQuote;
		if (Label.cashReserves < cost) { message = $"The repair is ${cost:F0}."; return false; }
		int days = RepairDays;
		OfficeExpense(cost);
		room.RepairDay = SceneDay + days;
		message = (Engineer is { } e ? $"{e.Name} has the parts, ${cost:F0}." : $"A repair man, ${cost:F0}.") +
			$" The room is back {LocalSceneRoomService.Date(room.RepairDay).ToHeadlineString()}.";
		AddOfficePaper("Repair order", message);
		Changed?.Invoke();
		return true;
	}

	public bool SetOutsideBookings(bool on, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (!OwnedRoomWorking || on && Engineer == null) { message = "Letting the room takes a working room and an engineer."; return false; }
		Catalog.Room.LetOut = on;
		message = on ? $"{Engineer.Name} will let the room out in the evenings. More use, more breakdowns." : "No more outside evenings.";
		Changed?.Invoke();
		return true;
	}

	private void RoomAtDawn() {
		if (Catalog.Room is not { Equipped: true } room || room.ReadyDay > SceneDay) return;
		if (room.Broken && room.RepairDay > 0 && SceneDay >= room.RepairDay) {
			room.Broken = false;
			room.RepairDay = 0;
			Note("The studio is working again.");
		}
		var weekday = LocalSceneRoomService.Date(SceneDay).DayOfWeek;
		if (weekday == DayOfWeek.Monday && !room.Broken) {
			float chance = .03f + .01f * room.Bookings - (Engineer?.Skills[3] ?? 0) * .0002f;
			if (OfficeUnit($"{BandLife.WorldSeed}|fault|{Label.labelId}|{SceneDay}") < chance) {
				room.Broken = true;
				room.RepairDay = 0;
				string fault = "The tape machine in your studio is down. No sessions there until it's repaired.";
				AddOfficePaper("Studio fault", fault);
				Note(fault);
				FlagSkipStop("The studio is down", EventType.Reminder);
			}
		}
		if (weekday != DayOfWeek.Friday) return;
		room.Bookings = 0;
		if (!room.LetOut || room.Broken || Engineer is not { } engineer) return;
		string key = $"{BandLife.WorldSeed}|outside|{Label.labelId}|{SceneDay}";
		int evenings = (int)(OfficeUnit(key) * (3 + engineer.Skills[2] / 50));
		float taken = 0f;
		for (int i = 0; i < evenings; i++) taken += OutsideEveningLow + (int)(OfficeUnit($"{key}|{i}") * OutsideEveningSpan);
		if (evenings == 0) return;
		room.Bookings = evenings;
		Label.cashReserves += taken;
		Label.monthlyRevenue += taken;
		string text = $"{engineer.Name} let the room {Plural.Of(evenings, "evening")} this week: ${taken:F2} in.";
		AddOfficePaper("Outside bookings", text);
		Note(text);
	}

	private bool CutInOwnRoom(Master master) => master.StudioHistory?.RoomName == Label.labelName + " studio";
	public IEnumerable<(string RecordId, string Title)> MixableMasters() => Label == null ? Enumerable.Empty<(string, string)>()
		: masters.Where(m => m.Record != null && !m.Released && !m.Scheduled && CutInOwnRoom(m) && !Catalog.Mixed.Contains(m.Record.recordId))
			.Select(m => (m.Record.recordId, m.SongTitle));

	public static string MixName(OfficeMix mix) => mix switch { OfficeMix.Punchy => "A punchy mono mix", OfficeMix.Clean => "A clean balance", _ => "The experimental take" };
	public static string MixRead(OfficeMix mix) => mix switch {
		OfficeMix.Punchy => "The hook jumps out. Some of the finish goes.",
		OfficeMix.Clean => "Every part can be heard. A better-made record, no catchier.",
		_ => "Echo and odd placing. It could help or hurt."
	};

	/// <summary>The engineer's hour and the owner's half hour on playback, once for each master.</summary>
	public bool MixMaster(string recordId, OfficeMix mix, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var master = masters.FirstOrDefault(m => m.Record?.recordId == recordId);
		if (master == null || MixableMasters().All(m => m.RecordId != recordId)) { message = "That master isn't open to another mix."; return false; }
		if (Engineer is not { } engineer || OwnedRoomDown || engineer.BusyUntil > OfficeNow) { message = "The engineer and a working room are both needed."; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time to listen to it today."; return false; }
		engineer.BusyUntil = OfficeNow + 60;
		float skill = engineer.Skills[1] / 100f;
		string key = $"{BandLife.WorldSeed}|mix|{recordId}";
		var record = master.Record;
		float hook = mix switch { OfficeMix.Punchy => .02f + .03f * skill, OfficeMix.Clean => 0f, _ => -.05f + .12f * OfficeUnit(key + "|hook") };
		float quality = mix switch { OfficeMix.Punchy => -.02f, OfficeMix.Clean => .02f + .04f * skill, _ => -.03f + .06f * OfficeUnit(key + "|finish") };
		record.hookStrength = Mathf.Clamp(record.hookStrength + hook, 0f, 1f);
		record.productionQuality = Mathf.Clamp(record.productionQuality + quality, 0f, 1f);
		Catalog.Mixed.Add(recordId);
		message = $"{engineer.Name} cut {MixName(mix).ToLowerInvariant()} of “{master.SongTitle}”.";
		AddOfficePaper("Mix", $"{message} {MixRead(mix)}");
		Changed?.Invoke();
		return true;
	}

	// ---- A&R rehearsals ---------------------------------------------------------------------------------------------

	private OfficeCrewMember RehearsalLeader => new[] { OfficeRole.Producer, OfficeRole.Arranger, OfficeRole.Scout }
		.Select(OfficeCrew).FirstOrDefault(m => m is { Paused: false } && SceneDay >= m.StartDay);
	public float RehearsalFee => MathF.Round(RehearsalRoomFee * OfficeWageIndex(Label.homeCityId), 2);

	public string RehearsalBlock(string artistId) {
		var leader = RehearsalLeader;
		if (leader == null) return "Nobody on the payroll can run a rehearsal.";
		if (!rehearsals.Any(r => r.ArtistId == artistId && !r.IsCommission)) return "They aren't working anything up.";
		if (Office.Rehearsals.Any(r => r.ArtistId == artistId && SceneDay - r.Day < 7)) return "They've had their rehearsal this week.";
		return leader.BusyUntil > OfficeNow || !OfficeWorkingDay(SceneDay, OfficeShift.FullWeek) ? $"{leader.Name} isn't free today." : null;
	}

	/// <summary>A hired room for the evening: the song the act is learning comes along sooner.</summary>
	public bool BookRehearsal(string artistId, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (RehearsalBlock(artistId) is { } block) { message = block; return false; }
		float fee = RehearsalFee;
		if (Label.cashReserves < fee) { message = $"The room is ${fee:F2}."; return false; }
		var leader = RehearsalLeader;
		var song = rehearsals.First(r => r.ArtistId == artistId && !r.IsCommission);
		int days = 1 + leader.Skills[3] / 40;
		GameDate tomorrow = LocalSceneRoomService.Date(SceneDay + 1), sooner = song.ReadyDate.AddDays(-days);
		song.ReadyDate = sooner < tomorrow ? tomorrow : sooner;
		OfficeExpense(fee);
		Office.Rehearsals.RemoveAll(r => SceneDay - r.Day >= 7);
		Office.Rehearsals.Add(new(artistId, SceneDay));
		if (BandLife.MusicianWork && ArtistManager.Instance?.GetArtist(artistId) is { } working)
			MusicianWorkService.Credit(working, working.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList(),
				WorkKind.Rehearsal, HiredRehearsalHours, MusicianWorkService.GrowthYear(YearNow));
		string act = ArtistManager.Instance?.GetArtist(artistId)?.stageName ?? "The act";
		message = $"{leader.Name} takes {act} through “{song.Title}” tonight, ${fee:F2}. Ready {song.ReadyDate.ToHeadlineString()}.";
		AddOfficePaper("Rehearsal", message);
		Changed?.Invoke();
		return true;
	}

	// ---- Public Law 86-752 ------------------------------------------------------------------------------------------

	private void AnnounceBroadcastLaw() {
		var today = LocalSceneRoomService.Date(SceneDay);
		if (today.year != 1960 || today.month != 9 || today.day != 13) return;
		const string text = "THE TRADE SHEETS: the President has signed Public Law 86-752. A station that takes anything to play a record " +
			"must now say so on the air, and hiding it is a federal matter. It was never safe; now it is written down.";
		AddOfficePaper("Public Law 86-752", text);
		Note(text);
	}
}
