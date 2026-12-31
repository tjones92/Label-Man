using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Early-game directive V2 §6.3: nights a room's booker gives an act the player pitched. A booking is only a claim on a
/// future night the calendar has not built yet; when that week is scheduled the act goes onto the bill after the room's
/// own closing regular, under every ordinary rule (presence, the room's music, people free, double rooms). It displaces
/// nobody already announced. Only a completed set is a performance; a booking that could not be billed, or whose set did
/// not go ahead, is cancelled with the reason. AI-only worlds never hold a booking, so none of this runs for them.
/// </summary>
public static partial class LocalSceneRoomService {
    /// <summary>How far ahead a booker will pencil a night: six weeks past the announced calendar.</summary>
    public const int BookingHorizonDays = 42;

    /// <summary>The first night a booker can still give: the day after the announced calendar ends.</summary>
    public static int FirstBookableDay => (State.LastScheduledWeek + 1) * 7;

    public static IReadOnlyList<SceneBooking> Bookings => Copy(State.Bookings ?? new()).AsReadOnly();
    public static SceneBookerPitch LastPitch(string roomId, string artistId) =>
        Copy((State.BookerPitches ?? new()).LastOrDefault(p => p.RoomId == roomId && p.ArtistId == artistId));

    /// <summary>Called by the player desk once a booker has said yes. Validation is the desk's; this only records.</summary>
    internal static void AddBooking(SceneBooking booking) => (State.Bookings ??= new()).Add(booking);
    internal static bool HasScheduledBooking(string labelId, string roomId, string artistId, int day) =>
        State.Bookings.Any(b => b.LabelId == labelId && b.RoomId == roomId && b.ArtistId == artistId && b.Day == day && b.Status == SceneBillStatus.Scheduled);

    internal static void CancelBooking(string labelId, string roomId, string artistId, int day, string reason) {
        var booking = State.Bookings.FirstOrDefault(b => b.LabelId == labelId && b.RoomId == roomId && b.ArtistId == artistId && b.Day == day && b.Status == SceneBillStatus.Scheduled);
        if (booking == null) return;
        booking.Status = SceneBillStatus.Cancelled;
        booking.Note = reason;
        foreach (var slot in State.Bills.Where(b => b.RoomId == roomId && b.Day == day && b.Status == SceneBillStatus.Scheduled)
            .SelectMany(b => b.Appearances).Where(a => a.ArtistId == artistId && a.Status == SceneBillStatus.Scheduled)) {
            slot.Status = SceneBillStatus.Cancelled;
            slot.CancellationReason = reason;
        }
        RecordPitch(new SceneBookerPitch { RoomId = roomId, ArtistId = artistId, Day = State.LastResolvedDay, Accepted = false,
            ShowsAtPitch = ShowsAt(roomId, artistId) });
    }

    internal static void RecordPitch(SceneBookerPitch pitch) {
        State.BookerPitches ??= new();
        State.BookerPitches.RemoveAll(p => p.RoomId == pitch.RoomId && p.ArtistId == pitch.ArtistId);
        State.BookerPitches.Add(pitch);
    }

    private static bool HasBookings => State.Bookings is { Count: > 0 };

    /// <summary>Tonight's order with booked acts placed right after the closing regular (or first, when the room has none
    /// tonight). A booked act must still be one the room could book tonight (it is among the eligible members).</summary>
    private static IEnumerable<SimulatedArtist> WithBookedActs(SceneRoomProfile room, int day, IEnumerable<SimulatedArtist> candidates, HashSet<string> regularIds) {
        var booked = State.Bookings.Where(b => b.RoomId == room.Id && b.Day == day && b.Status == SceneBillStatus.Scheduled && !b.Billed)
            .Select(b => b.ArtistId).ToHashSet(StringComparer.Ordinal);
        if (booked.Count == 0) return candidates;
        var list = candidates.ToList();
        // A booker who pencilled a night before the hop took his rock and roll still keeps his word.
        if (SceneRoomProgrammes.TeenHops) list.AddRange(booked.OrderBy(id => id, StringComparer.Ordinal).Where(id => list.All(a => a.artistId != id))
            .Select(id => ArtistManager.Instance?.GetArtist(id)).Where(a => CanAppear(a, room, day)).ToArray());
        var bookedActs = list.Where(a => booked.Contains(a.artistId)).ToList();
        var rest = list.Where(a => !booked.Contains(a.artistId)).ToList();
        int lead = rest.Count > 0 && regularIds.Contains(rest[0].artistId) ? 1 : 0;
        return rest.Take(lead).Concat(bookedActs).Concat(rest.Skip(lead)).ToList();
    }

    /// <summary>After a night is billed: a booking whose act made the bill is billed; one that did not is cancelled now,
    /// with the reason the scheduler can name.</summary>
    private static void PlaceBookings(SceneBill bill, SceneRoomProfile room) {
        foreach (var booking in State.Bookings.Where(b => b.RoomId == bill.RoomId && b.Day == bill.Day && b.Status == SceneBillStatus.Scheduled && !b.Billed)) {
            if (bill.Appearances.Any(a => a.ArtistId == booking.ArtistId)) { booking.Billed = true; booking.Note = "On the bill."; continue; }
            var act = ArtistManager.Instance?.GetArtist(booking.ArtistId);
            booking.Status = SceneBillStatus.Cancelled;
            booking.Note = act == null ? "The act is gone."
                : !Eligible(act, room, bill.Day) ? "The act wasn't working that scene or that kind of room by then."
                : "It couldn't be fitted on the bill that night: another booking, a shared player, or a night the act couldn't work.";
        }
    }

    /// <summary>Early-game F3: the people who came in for an act's sets in a town and stayed, summed over the town's rooms
    /// from each room's own draw record (<see cref="SceneRoomStanding.DrawTotal"/> x the average share that stayed). Each
    /// room's tally fades with <paramref name="halfLifeDays"/> from the act's last night there. Repeat listeners are in the
    /// sum more than once; the caller saturates it. A pure read: nothing here is written, so AI worlds are untouched.</summary>
    public static float LocalDraw(string artistId, string placeId, int day, float halfLifeDays) {
        if (state == null || string.IsNullOrEmpty(artistId) || halfLifeDays <= 0f) return 0f;
        float heads = 0f;
        foreach (var room in SceneRoomCatalog.ForPlace(placeId)) {
            if (!room.IsPerformance || !standing.TryGetValue(StandingKey(room.Id, artistId), out var s) || s.DrawSets <= 0) continue;
            float stayed = s.StayedTotal / s.DrawSets;
            heads += s.DrawTotal * stayed * (float)Math.Pow(0.5, Math.Max(0, day - s.LastDay) / halfLifeDays);
        }
        return heads;
    }

    /// <summary>Early-game F5: the label's share of a played set it booked, as a fraction of the act's fee (authored).</summary>
    public const float BookingCommissionRate = 0.10f;

    /// <summary>When a booked set's fee is paid: the label's commission is set on the booking and returned, so the caller
    /// splits only the rest among the band. Once per booking; zero for any set nobody booked.</summary>
    private static float TakeBookingCommission(SceneBill bill, SceneAppearance slot) {
        var booking = State.Bookings.FirstOrDefault(b => b.RoomId == bill.RoomId && b.Day == bill.Day && b.ArtistId == slot.ArtistId
            && b.Status == SceneBillStatus.Performed && !string.IsNullOrEmpty(b.LabelId) && b.Commission == 0f && !b.CommissionCollected);
        if (booking == null || slot.Fee <= 0f) return 0f;
        // A night the label got an act it hasn't signed is a favour (signing step 4): no commission.
        if (ArtistManager.Instance?.GetArtist(slot.ArtistId)?.labelId != booking.LabelId) return 0f;
        booking.Commission = (float)Math.Round(slot.Fee * BookingCommissionRate, 2);
        return booking.Commission;
    }

    /// <summary>The label's commissions from played sets not yet collected; marks them collected. Called at dawn by the
    /// player desk, so the money arrives after the engagement settles.</summary>
    internal static List<SceneBooking> CollectCommissions(string labelId) {
        var due = (State.Bookings ?? new()).Where(b => b.LabelId == labelId && b.Status == SceneBillStatus.Performed && b.Commission > 0f && !b.CommissionCollected).ToList();
        foreach (var b in due) b.CommissionCollected = true;
        return due.Select(Copy).ToList();
    }

    /// <summary>The nights of a residency: the room's first <paramref name="nightsPerWeek"/> open nights in each calendar
    /// week, starting from the first night past the announced calendar (or after the act's last night already booked
    /// there). Each is an ordinary booking, billed under every rule, so a night can still fall through.</summary>
    internal static List<int> ResidencyNights(SceneRoomProfile room, string artistId, int weeks, int nightsPerWeek) {
        var nights = new List<int>();
        if (room == null || weeks <= 0) return nights;
        int last = (State.Bookings ?? new()).Where(b => b.RoomId == room.Id && b.ArtistId == artistId && b.Status == SceneBillStatus.Scheduled)
            .Select(b => b.Day).DefaultIfEmpty(-1).Max();
        int start = Math.Max(FirstBookableDay, last < 0 ? 0 : (last / 7 + 1) * 7);
        for (int w = 0; w < weeks; w++) {
            int weekStart = (start / 7 + w) * 7, taken = 0;
            for (int d = Math.Max(weekStart, start); d < weekStart + 7 && taken < nightsPerWeek; d++)
                if (SceneLiveEconomics.OpenOn(room, Date(d).DayOfWeek)) { nights.Add(d); taken++; }
        }
        return nights;
    }

    /// <summary>A set on the announced calendar the booker has to fill: an act billed who can't play it now (it would be
    /// cancelled when the night came), or a night the room couldn't fill (the bill starts after the doors open).</summary>
    public readonly record struct OpenSet(string BillId, string RoomId, int Day, int Hour, string DroppedArtistId);

    /// <summary>The open sets in a room between two days (inclusive), from the bills already drawn. A pure read. What a
    /// booker rings round about (PlayerDesk.Phone).</summary>
    public static List<OpenSet> OpenSets(string roomId, int fromDay, int toDay) {
        var list = new List<OpenSet>();
        var room = SceneRoomCatalog.Get(roomId);
        if (state == null || room == null || !room.IsPerformance) return list;
        foreach (var bill in State.Bills.Where(b => b.RoomId == roomId && b.Status == SceneBillStatus.Scheduled && b.Day >= fromDay && b.Day <= toDay && b.Appearances.Count > 0)) {
            foreach (var slot in bill.Appearances.Where(s => s.Status == SceneBillStatus.Scheduled)) {
                var act = ArtistManager.Instance?.GetArtist(slot.ArtistId);
                if (!(Eligible(act, room, bill.Day) && StagePeople(act).SequenceEqual(slot.PersonIds)))
                    list.Add(new OpenSet(bill.Id, roomId, bill.Day, slot.StartHour, slot.ArtistId));
            }
            int first = bill.Appearances.Min(a => a.StartHour);
            if (first > bill.StartHour) list.Add(new OpenSet(bill.Id, roomId, bill.Day, first - 1, null));
        }
        return list;
    }

    /// <summary>Is any of this act's people on a bill that day? (They can't be in two rooms.)</summary>
    public static bool PlayingThatDay(SimulatedArtist act, int day) {
        if (state == null || act == null) return false;
        var people = StagePeople(act).ToHashSet(StringComparer.Ordinal);
        return State.Bills.Any(b => b.Day == day && b.Status != SceneBillStatus.Cancelled && b.Appearances.Any(a => a.Status != SceneBillStatus.Cancelled &&
            (a.ArtistId == act.artistId || a.PersonIds.Any(people.Contains) || (a.BackingPersonIds?.Any(people.Contains) ?? false))));
    }

    /// <summary>The player took a booker's open set for one of the label's acts: it goes on that night's bill at that hour,
    /// in place of the act that dropped out (or ahead of the first set), with a booking so the commission is taken as for
    /// any booked night. Validation of who may fill it is the desk's; this checks only that the set is still open and the
    /// act can work it. A player choice, like a pitched night: AI-only worlds never get here.</summary>
    internal static bool FillOpenSet(OpenSet open, SimulatedArtist act, string labelId, out string reason) {
        reason = null;
        var bill = state?.Bills.FirstOrDefault(b => b.Id == open.BillId && b.Status == SceneBillStatus.Scheduled);
        var room = SceneRoomCatalog.Get(open.RoomId);
        if (bill == null || room == null || bill.Day < State.LastResolvedDay || bill.Day == State.LastResolvedDay && open.Hour < State.LastResolvedHour) {
            reason = "That night's gone."; return false;
        }
        if (!Eligible(act, room, bill.Day)) { reason = $"{act?.stageName ?? "They"} can't work {room.Name} that night."; return false; }
        if (PlayingThatDay(act, bill.Day)) { reason = $"{act.stageName} are already playing that night."; return false; }
        SceneAppearance slot;
        if (open.DroppedArtistId != null) {
            slot = bill.Appearances.FirstOrDefault(a => a.ArtistId == open.DroppedArtistId && a.StartHour == open.Hour && a.Status == SceneBillStatus.Scheduled);
            if (slot == null) { reason = "Somebody else took the set."; return false; }
        } else {
            if (bill.Appearances.Any(a => a.StartHour <= open.Hour && a.EndHour > open.Hour) || open.Hour < bill.StartHour) { reason = "Somebody else took the set."; return false; }
            slot = new SceneAppearance { StartHour = open.Hour, EndHour = open.Hour + 1, Status = SceneBillStatus.Scheduled };
            bill.Appearances.Add(slot);
        }
        slot.ArtistId = act.artistId;
        slot.PersonIds = StagePeople(act).ToList();
        slot.BackingPersonIds = null;
        slot.Residency = false;
        slot.CancellationReason = null;
        slot.Set = SetFor(act, bill.Id, bill.Year, new(), new());
        bill.Appearances = bill.Appearances.OrderBy(a => a.StartHour).ToList();
        for (int i = 0; i < bill.Appearances.Count; i++)
            bill.Appearances[i].Role = i == 0 ? "opening set" : i == bill.Appearances.Count - 1 ? "closing set" : "middle set";
        (State.Bookings ??= new()).Add(new SceneBooking { RoomId = room.Id, ArtistId = act.artistId, LabelId = labelId, Day = bill.Day,
            Status = SceneBillStatus.Scheduled, Billed = true, Note = "On the bill: a set the booker rang you about." });
        return true;
    }

    /// <summary>When a billed set resolves, the booking takes its outcome.</summary>
    private static void SettleBooking(SceneBill bill, SceneAppearance slot) {
        foreach (var booking in State.Bookings.Where(b => b.RoomId == bill.RoomId && b.Day == bill.Day && b.ArtistId == slot.ArtistId && b.Billed && b.Status == SceneBillStatus.Scheduled)) {
            booking.Status = slot.Status;
            booking.Note = slot.Status == SceneBillStatus.Performed ? "Played." : slot.CancellationReason ?? "The set did not go ahead.";
        }
    }
}
