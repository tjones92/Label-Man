using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>A call on its way to the office (or a visitor on his way to the door): who, about what, and the hour (or two)
/// it rings.</summary>
public sealed class PendingRing {
	/// <summary>An account phoning about stock, a jock calling back about a mailed record, a booker with a set to fill, a
	/// booker's tip about a rival, or a manager coming by the office.</summary>
	public PlayerDesk.RingKind Kind;
	public string StopId, RecordId, StationId, RegionId;
	public string ReferringStopId;
	public string DecisionCallId;
	public int Qty;
	public PlayerDesk.InboundCallReason Reason;
	public int Week, ExpiresWeek;
	public bool Consignment;
	public bool RepeatOrder;
	/// <summary>Booker calls: the room. A booker's open set: the bill, the night, the hour and the act that dropped out
	/// (null when the night was a set short). A tip: the act and the rival label. A visit: the act.</summary>
	public string RoomId, ArtistId, LabelId, BillId, DroppedArtistId;
	public int Night, SlotHour;
	/// <summary>The scene day it rings, and the minutes past midnight of each try, soonest first.</summary>
	public int Day;
	public List<int> Tries = new();
	public int WaitingLine;
}

public sealed class PendingRingSaveData {
	public string ReferringStopId { get; set; }
	public string DecisionCallId { get; set; }
	public int Kind { get; set; }
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public string StationId { get; set; }
	public string RegionId { get; set; }
	public int Qty { get; set; }
	public int Reason { get; set; }
	public int Week { get; set; }
	public int ExpiresWeek { get; set; }
	public bool Consignment { get; set; }
	public bool RepeatOrder { get; set; }
	public int Day { get; set; }
	public List<int> Tries { get; set; } = new();
	public string RoomId { get; set; }
	public string ArtistId { get; set; }
	public string LabelId { get; set; }
	public string BillId { get; set; }
	public string DroppedArtistId { get; set; }
	public int Night { get; set; }
	public int SlotHour { get; set; }
	/// <summary>It was ringing (or knocking) when the game was saved, with nobody picking up yet.</summary>
	public bool Ringing { get; set; }
	public int WaitingLine { get; set; }
}

/// <summary>A known account that rang while he was out. It comes up the next time he's across their counter.</summary>
public sealed class MissedRingSaveData {
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public int Day { get; set; }
	public int RepeatQuantity { get; set; }
}

/// <summary>The phone rings once (OnboardingTutorialDirective.md §4c, T5 step 3). A call arrives at an hour of the day,
/// keyed on the caller, the record and the week, so the same week replays the same. If he's in the office at that hour,
/// he answers it, and it becomes the open demand the stop rows and THE PHONE show. If he isn't, it's gone: a shop tries
/// twice (morning and afternoon) and then buys from whoever answered; a stranger, a station's counter or a jock rings once.
/// Most misses never surface. A known account mentions it the next time he's at their counter.
///
/// "In the office" means at home, in time he spent at the desk: waiting there, on the phone, packing a mailing, typing.
/// Any other clock move is time out (a set, an errand, a counter, a meeting, the road). Time nobody spent (the rest of a
/// day he ended, a day skipped) passes wherever he is, so a day skipped at home is a day by the phone.
///
/// A hired secretary covers the office during her shift and writes down what needs an answer.
/// Player-side only: the ring times are keyed hashes, no RNG draw, and nothing the AI reads moves.</summary>
public partial class PlayerDesk {
	public enum RingKind { Account, DjCallback, BookerSlot, RivalTip, Visit, Decision }

	/// <summary>Shops ring between nine and noon, and try again between one and five.</summary>
	private const int RingMorningFrom = 9 * 60, RingMorningSpan = 3 * 60, RingAfternoonFrom = 13 * 60, RingAfternoonSpan = 4 * 60;
	/// <summary>A miss is mentioned at the counter only while it's this fresh.</summary>
	private const int MissedRingMemoryDays = 42;

	private readonly List<PendingRing> pendingRings = new();
	private readonly List<MissedRingSaveData> missedRings = new();
	private int deskTimeDepth;
	/// <summary>This session's tally, for the checks and the player bots. Saved, so a reload keeps the count.</summary>
	public int RingsAnswered { get; private set; }
	public int RingsMissed { get; private set; }

	/// <summary>Calls on their way, for the checks. The desk never shows these: he doesn't know a call is coming.</summary>
	internal IReadOnlyList<PendingRing> PendingRingsForChecks => pendingRings;
	internal IReadOnlyList<MissedRingSaveData> MissedRingsForChecks => missedRings;

	/// <summary>Checks only: put a shop's sold-out call on the line, keyed as the weekly roll would.</summary>
	internal void QueueRingForChecks(PlayerStop stop, string recordId, InboundCallReason reason = InboundCallReason.SoldOut, string referringStopId = null) =>
		QueueAccountRing(stop, recordId, 12, reason, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, consignment: false, referringStopId: referringStopId);
	/// <summary>Checks only: a jock's call-back about a mailed record, on the line as a mailing would put it.</summary>
	internal void QueueDjRingForChecks(string stationId, string regionId, string recordId) =>
		QueueRing(new PendingRing { Kind = RingKind.DjCallback, StationId = stationId, RegionId = regionId, RecordId = recordId,
			Week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0 });
	/// <summary>Checks only: across his counter, as any stop verb would.</summary>
	internal void TouchStopForChecks(PlayerStop stop) => TouchStop(stop, 0f);
	/// <summary>Checks only: settle the tries due now, as the hour hand would after time at the desk or out.</summary>
	internal void ResolveRingsForChecks(bool inOffice) => ResolveRings(inOffice);

	/// <summary>Is he at the office, on the clock, right now? True only inside time spent at the desk.</summary>
	public bool AtTheDeskNow => AtHome && deskTimeDepth > 0 && (!Office.Storefront || AtOfficeDesk);

	private sealed class DeskTimeScope : IDisposable {
		private PlayerDesk desk;
		public DeskTimeScope(PlayerDesk d) { desk = d; d.deskTimeDepth++; }
		public void Dispose() { if (desk != null) { desk.deskTimeDepth--; desk = null; } }
	}
	/// <summary>Time spent inside this is time at the desk: a call that rings during it is answered.</summary>
	private IDisposable AtTheDesk() => new DeskTimeScope(this);
	private bool DeskSpendMinutes(int minutes) { using (AtTheDesk()) return SpendMinutes(minutes); }
	private void DeskSpend(int hours) { using (AtTheDesk()) Spend(hours); }

	/// <summary>Schedule first orders and mailing callbacks in the coming days. Existing accounts have their own reorder windows.</summary>
	private void QueueRing(PendingRing ring) {
		int h = RingHash(ring);
		int day = SceneDay + 1;
		for (int skip = h % 6; ; day++) {
			if (!ShopDay(day)) continue;
			if (skip-- == 0) break;
		}
		ring.Day = day;
		if (ring.Kind == RingKind.DjCallback && ChartManager.Instance?.GetRadioStation(ring.StationId) is { } station) {
			var shift = RolodexShifts.ShiftOf(ChartManager.Instance.GetDeejay(station.leadDjId));
			var (from, to) = RolodexShifts.ReachableWindow(shift);
			ring.Tries = new() { from * 60 + 1 + h / 7 % Math.Max(1, (to - from) * 60 - PickUpMinutes - 1) };
			pendingRings.Add(ring);
			return;
		}
		ring.Tries = new List<int> { RingMorningFrom + h / 7 % RingMorningSpan };
		if (RingsTwice(ring)) ring.Tries.Add(RingAfternoonFrom + h / 1301 % RingAfternoonSpan);
		pendingRings.Add(ring);
	}

	/// <summary>A call (or a visit) that comes on a given day, once, at a keyed minute inside [from, from + span).</summary>
	private void QueueRingOn(PendingRing ring, int day, int from, int span) {
		ring.Day = day;
		ring.Tries = new List<int> { from + RingHash(ring) / 7 % Math.Max(1, span) };
		pendingRings.Add(ring);
	}

	private static string RingIdentity(PendingRing ring) =>
		$"{ring.Kind}|{ring.StopId}|{ring.RecordId}|{ring.StationId}|{ring.RoomId}|{ring.ArtistId}|{ring.BillId}|{ring.SlotHour}|{ring.DecisionCallId}|{ring.Week}|{ring.Reason}";

	private int RingHash(PendingRing ring) =>
		StableHash($"{Label?.labelId}|{ring.Kind}|{ring.StopId ?? ring.StationId ?? ring.RoomId}|{ring.RecordId ?? ring.ArtistId}|{ring.Week}|{(int)ring.Reason}|{ring.BillId}|{ring.SlotHour}|Ring");

	/// <summary>The table in §4c: a shop sold out or getting requests tries twice, morning and afternoon; a station adding
	/// the record and a jock calling back ring once.</summary>
	private static bool RingsTwice(PendingRing ring) => ring.Kind == RingKind.Account && ring.Reason != InboundCallReason.StationAdded;

	private void QueueAccountRing(PlayerStop stop, string recordId, int qty, InboundCallReason reason, int week,
			bool consignment, int expiresWeek = 0, string referringStopId = null) {
		if (pendingRings.Any(r => r.Kind == RingKind.Account && r.StopId == stop.StopId && r.RecordId == recordId)) return;
		QueueRing(new PendingRing { Kind = RingKind.Account, StopId = stop.StopId, RecordId = recordId, Qty = qty, Reason = reason,
			Week = week, ExpiresWeek = expiresWeek, Consignment = consignment, ReferringStopId = referringStopId });
	}

	/// <summary>Already ringing, or already open: either way the stop doesn't need another call about this title.</summary>
	private bool CallOnTheWay(string stopId, string recordId) =>
		HasOpenCall(stopId, recordId) || Office.Shipments.Any(p => p.StopId == stopId && p.RecordId == recordId) ||
		pendingRings.Any(r => IsAccountRing(r, stopId, recordId)) || IsAccountRing(ringingNow, stopId, recordId);

	private static bool IsAccountRing(PendingRing ring, string stopId, string recordId) =>
		ring?.Kind == RingKind.Account && ring.StopId == stopId && ring.RecordId == recordId;

	/// <summary>Every try whose hour has come: answered if he's at the desk in town, otherwise passed to the next try or
	/// lost. Runs on every clock move (with whether that time was at the desk) and at dawn for what's left of yesterday
	/// (time nobody spent, which passed wherever he was).</summary>
	private void ResolveRings(bool inOffice, int? throughMinute = null) {
		if (Label == null) return;
		int today = SceneDay, now = throughMinute ?? NowMinute;
		var attempts = pendingRings.Where(r => r.Day <= today).SelectMany(r => r.Tries
			.Where(attempt => r.Day < today || attempt <= now).SelectMany(attempt => new[] {
				(Ring: r, Attempt: attempt, Minute: attempt), (Ring: r, Attempt: attempt, Minute: attempt + 1)
			})).Where(a => a.Ring.Day < today || a.Ring.Day == today && a.Minute <= now)
			.OrderBy(a => a.Ring.Day).ThenBy(a => a.Minute).ThenBy(a => a.Attempt).ThenBy(a => RingIdentity(a.Ring), StringComparer.Ordinal).ToArray();
		foreach (var (ring, attempt, minute) in attempts) {
			bool graceEnd = minute != attempt;
			if (ring.Tries.Count == 0 || ring.Tries[0] != attempt || (ring.WaitingLine > 0) != graceEnd) continue;
			int instant = ring.Day * MinutesPerDay + minute;
			AdvanceOfficeAppointments(instant, inOffice);
			CompleteOfficePlantCall(instant);
			FinishOfficeRelief(instant);
			AdvanceOfficeWork(instant);
			int line = graceEnd ? (OfficeLineEnd(ring.WaitingLine) <= instant ? ring.WaitingLine : -1) : RouteOfficeRing(ring, instant);
			if (ring.Kind == RingKind.Decision && !DecisionCallCanRing(ring, ring.Day, minute)) line = -1;
			bool ownerAvailable = inOffice && Office.OwnerBusyUntil <= instant && (AtTheDeskNow || !HasSecretary) &&
				(!ring.RepeatOrder || ring.Day == today && AtTheDeskNow) &&
				(ring.Kind != RingKind.Decision || ring.Day == today && DecisionCallCanRing(ring, ring.Day, minute));
			if (line >= 0 && OfficeOpenAt(instant) && ownerAvailable) {
				pendingRings.Remove(ring);
				ring.Tries.Clear();
				// Keep the single-line solo route's automatic pickup behavior.
				if (HasSecretary || Office.Storefront) StartOwnerCall(line, instant + PickUpMinutes);
				AnswerRing(ring, answeredMinute: minute);
			} else if (line >= 0 && OfficeOpenAt(instant) && TryStaffAnswer(ring, instant, minute, line)) {
				pendingRings.Remove(ring);
				ring.Tries.Clear();
			} else if (!graceEnd && line > 0 && OfficeOpenAt(instant) && (Office.Storefront || HasSecretary)) {
				ring.WaitingLine = line;
				OccupyOfficeLine(line, instant + 1);
			} else if (graceEnd && line > 0 && OfficeOpenAt(instant) && inOffice && (AtTheDeskNow || !HasSecretary) &&
					(!ring.RepeatOrder || ring.Day == today && AtTheDeskNow) &&
					(ring.Kind != RingKind.Decision || ring.Day == today && DecisionCallCanRing(ring, ring.Day, minute)) &&
					TryOwnerHold(ring, instant, minute, line)) {
				pendingRings.Remove(ring);
				ring.Tries.Clear();
			} else {
				if (ring.Kind != RingKind.Visit) {
					if (line < 0) Office.BusyAttempts++;
					else Office.UnattendedAttempts++;
				}
				ring.WaitingLine = 0;
				ring.Tries.RemoveAt(0);
				if (ring.Tries.Count == 0) { pendingRings.Remove(ring); MissRing(ring); }
			}
		}
		AdvanceOfficeAppointments(today * MinutesPerDay + now, inOffice);
		CompleteOfficePlantCall(today * MinutesPerDay + now);
		SendProofsOnCard(today * MinutesPerDay + now);
		CompleteProofMessengers(today * MinutesPerDay + now);
		FinishOfficeRelief(today * MinutesPerDay + now);
		AdvanceOfficeWork(today * MinutesPerDay + now);
	}

	private void AnswerRing(PendingRing ring, bool countIncoming = true, int? answeredMinute = null) {
		if (ring.Kind == RingKind.Account && ring.Reason == InboundCallReason.OneStopTest && GetStop(ring.StopId)?.OneStopUnlocked == true)
			return;
		if (countIncoming && ring.Kind != RingKind.Visit) RingsAnswered++;
		if (AnswerCaller(ring, answeredMinute ?? NowMinute)) return;

		PlayerStop stop = GetStop(ring.StopId);
		if (stop == null) return;
		LearnShopStock(stop);
		if (HasOpenCall(stop.StopId, ring.RecordId)) return;
		int week = ring.RepeatOrder ? ChartManager.Instance.GetCurrentChartWeek() : ring.Week;
		AddCall(stop, ring.RecordId, ring.Qty, ring.Reason, week, ring.Consignment, ring.ExpiresWeek, ring.ReferringStopId, ring.RepeatOrder);
		if (ring.RepeatOrder) ObserveRepeatOrder(stop.StopId, ring.RecordId, ring.Day, ring.Qty, lost: false);
		// "Inbound calls in two cities the same week" (directive §7) counts the calls he picked up, as they come in.
		MaybeUnlockRunnerFromCalls(week);
	}

	private void MissRing(PendingRing ring) {
		if (ring.Kind != RingKind.Visit) RingsMissed++;
		if (MissCaller(ring)) return;
		if (ring.Kind != RingKind.Account) return; // the spin is gone, and he never knows
		PlayerStop stop = GetStop(ring.StopId);
		// A stranger who got no answer just rings the next label. Only somebody he's dealt with remembers it.
		if (stop == null || stop.LastVisitWeek <= 0) return;
		if (ring.RepeatOrder) ApplyNeglectToAccount(stop);
		if (ring.RepeatOrder) ObserveRepeatOrder(stop.StopId, ring.RecordId, ring.Day, ring.Qty, lost: true);
		missedRings.RemoveAll(m => m.StopId == ring.StopId && m.RecordId == ring.RecordId);
		missedRings.Add(new MissedRingSaveData { StopId = ring.StopId, RecordId = ring.RecordId, Day = ring.Day,
			RepeatQuantity = ring.RepeatOrder ? ring.Qty : 0 });
	}

	internal string IncomingOrderTerms(string stopId, bool consignment) => consignment ? "consignment" :
		OneStopOnTerms(GetStop(stopId)) ? "net terms" : "COD";

	/// <summary>At the counter: "I tried you Tuesday." The one way he learns that the phone rang and nobody was there.</summary>
	private void MentionMissedRing(PlayerStop stop) {
		if (stop == null || missedRings.Count == 0) return;
		var mine = missedRings.Where(m => m.StopId == stop.StopId).ToList();
		if (mine.Count == 0) return;
		missedRings.RemoveAll(m => m.StopId == stop.StopId);
		foreach (var order in mine) ObserveRepeatOrder(stop.StopId, order.RecordId, order.Day, order.RepeatQuantity, lost: true);
		MissedRingSaveData last = mine.OrderBy(m => m.Day).Last();
		if (SceneDay - last.Day > MissedRingMemoryDays) return;
		int ago = SceneDay - last.Day;
		string when = ago <= 0 ? "this morning" : ago == 1 ? "yesterday" : ago < 7 ? LocalSceneRoomService.Date(last.Day).DayName : $"back on the {LocalSceneRoomService.Date(last.Day).day}{Ordinal(LocalSceneRoomService.Date(last.Day).day)}";
		string copies = last.RepeatQuantity > 0 ? $" I needed {last.RepeatQuantity:N0} more copies." : "";
		Note($"{stop.DisplayName} in {CityName(stop.CityId)}: \"I tried you {when} about '{TitleForRecord(last.RecordId)}'.{copies} Nobody picked up, so I filled the hole with something else.\"");
	}

	private static string Ordinal(int n) => (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };

	private void PruneMissedRings() => missedRings.RemoveAll(m => SceneDay - m.Day > MissedRingMemoryDays);

	/// <summary>What he set in motion and is waiting to hear about (§4c: the book lists it, so going out is a known risk
	/// even though the call isn't). Mailings out, accounts running low on a title he left them, acts thinking it over.</summary>
	public List<string> WaitingOn() {
		var list = new List<string>();
		if (Label == null) return list;
		list.AddRange(PressingCallLeads());
		if (DeadHoursReminder() is { } reservation) list.Add(reservation);
		foreach (PendingMailing m in pendingMailings.OrderBy(m => m.MailedWeek))
			list.Add($"The \"{TitleForRecord(m.RecordId)}\" mailing to {ChartManager.Instance?.GetRegionById(m.RegionId)?.regionName ?? m.RegionId}: " +
				$"{m.StationIds.Count} jock{(m.StationIds.Count == 1 ? "" : "s")}. If one of them likes it, he'll ring. Once.");
		// A jock who liked the acetate said he'd mention it to the shops. Which counters, and when, he doesn't know.
		foreach (string recordId in pendingRings.Where(r => r.Reason == InboundCallReason.PreOrder).Select(r => r.RecordId).Distinct(StringComparer.Ordinal))
			list.Add($"Counters that heard about \"{TitleForRecord(recordId)}\" on the radio: they'll ring to have copies held.");
		var released = new HashSet<string>(ReleasedRecords.Where(r => r?.baseRecord != null).Select(r => r.baseRecord.recordId), StringComparer.Ordinal);
		foreach (PlayerStop stop in EnsureStops().Values.Where(s => s.LastVisitWeek > 0).OrderBy(s => s.DisplayName, StringComparer.Ordinal))
			foreach (var kv in stop.OnHand.Where(kv => released.Contains(kv.Key) && kv.Value.Placed > 0 && kv.Value.Remaining <= Math.Max(SoldOutOnHandThreshold * 2, kv.Value.Placed / 3)))
				if (!HasOpenCall(stop.StopId, kv.Key))
					list.Add($"{stop.DisplayName} ({CityName(stop.CityId)}) is getting low on \"{TitleForRecord(kv.Key)}\". When it's gone, they'll ring for more.");
		foreach (var a in scoutingKnowledge.Approaches?.Where(a => a.Status == ScoutingApproachStatus.Considering) ?? Enumerable.Empty<ScoutingDirectApproach>())
			list.Add($"{a.ArtistName} are thinking it over. They'll answer by {LocalSceneRoomService.Date(a.UntilDay).ToHeadlineString()}.");
		return list;
	}

	private List<PendingRingSaveData> SavePendingRings() => pendingRings.Select(r => SaveRing(r, false))
		.Concat(ringingNow == null ? Enumerable.Empty<PendingRingSaveData>() : new[] { SaveRing(ringingNow, true) }).ToList();

	private static PendingRingSaveData SaveRing(PendingRing r, bool ringing) => new() {
		Kind = (int)r.Kind, StopId = r.StopId, RecordId = r.RecordId, StationId = r.StationId, RegionId = r.RegionId, Qty = r.Qty,
		ReferringStopId = r.ReferringStopId, DecisionCallId = r.DecisionCallId,
		Reason = (int)r.Reason, Week = r.Week, ExpiresWeek = r.ExpiresWeek, Consignment = r.Consignment, RepeatOrder = r.RepeatOrder, Day = r.Day, Tries = r.Tries.ToList(),
		RoomId = r.RoomId, ArtistId = r.ArtistId, LabelId = r.LabelId, BillId = r.BillId, DroppedArtistId = r.DroppedArtistId,
		Night = r.Night, SlotHour = r.SlotHour, Ringing = ringing, WaitingLine = r.WaitingLine
	};

	private static PendingRing LoadRing(PendingRingSaveData s) => new() {
		Kind = (RingKind)s.Kind, StopId = s.StopId, RecordId = s.RecordId, StationId = s.StationId,
		RegionId = s.RegionId, Qty = s.Qty, Reason = (InboundCallReason)s.Reason, Week = s.Week, ExpiresWeek = s.ExpiresWeek,
		ReferringStopId = s.ReferringStopId, DecisionCallId = s.DecisionCallId,
		Consignment = s.Consignment, RepeatOrder = s.RepeatOrder, Day = s.Day, Tries = s.Tries?.ToList() ?? new(),
		RoomId = s.RoomId, ArtistId = s.ArtistId, LabelId = s.LabelId, BillId = s.BillId, DroppedArtistId = s.DroppedArtistId,
		Night = s.Night, SlotHour = s.SlotHour, WaitingLine = s.WaitingLine
	};

	private void RestorePendingRings(PlayerSaveData data) {
		pendingRings.Clear();
		ringingNow = null;
		foreach (PendingRingSaveData s in data.PendingRings ?? new List<PendingRingSaveData>()) {
			var ring = LoadRing(s);
			if (s.Ringing && ringingNow == null) ringingNow = ring; else pendingRings.Add(ring);
		}
		RestoreCallers(data);
		RestoreSecretary(data.Secretary);
		missedRings.Clear();
		missedRings.AddRange(data.MissedRings ?? new List<MissedRingSaveData>());
		RingsAnswered = data.RingsAnswered;
		RingsMissed = data.RingsMissed;
	}
}
