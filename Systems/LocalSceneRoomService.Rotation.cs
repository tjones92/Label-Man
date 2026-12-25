using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Bills that rotate. A working room booked a fresh bill every night, not the same two acts for a quarter.
/// Liverpool, 1961: a Cavern evening carried four groups (Blue Genes, Beatles, Gerry and the Pacemakers, Remo Four,
/// 25 July); a Liverpool Jazz Society afternoon had three acts alternating over five hours (15 March); a lunchtime week
/// ran the Beatles Monday, Wednesday and Friday, the Big Three Tuesday and Derry and the Seniors Thursday. A favoured act
/// worked constantly (the Beatles: 31 Aintree Institute dates in a year, at least 280 Cavern shows in 2.5 years) but
/// beside a changing cast. Rooms also kept residents (the King Kasuals at Club Del Morocco, Nashville, 1962).
/// So: bills sized by the kind of room; the booker's strongest working acts hold standing engagements and close most
/// nights; the rest of the bill is drawn fresh each night, weighted toward acts the room knows and acts that play well.
/// Standing compounds (an act the room keeps booking gets booked more), so a core of familiar acts forms around the
/// regulars, with new faces still getting nights.
/// Draws are the room owner's keyed draws; no global RNG. <c>--disable-scene-room-rotation</c> restores the old rule.</summary>
public static partial class LocalSceneRoomService {
    /// <summary>Standing engagements a room offers at once: its resident acts.</summary>
    public const int RegularsPerRoom = 2;
    /// <summary>Booking weight = (1 + how well the act plays + how well known it is) x (1 + the room's history with it).
    /// Live performance and reputation add up to +2 each; the room's own history multiplies by up to 1 + 6 (saturating
    /// at 4 shows), so a room builds a core of acts it knows. Design inputs, not calibrated.</summary>
    public const double StandingWeight = 6, LiveWeight = 2, ReputationWeight = 2;
    public const int StandingSaturation = 4;

    /// <summary>Acts on a night's bill before any funded program set. A supper/listening room books a featured act and
    /// one other; clubs, roadhouses, coffeehouses and community programs fill the night with three.</summary>
    public static int BaseSlots(SceneRoomProfile room) => !LocalScenes.RoomRotation || room == null ? 2
        : room.Kind == SceneRoomKind.ListeningRoom ? 2 : 3;

    /// <summary>Shows the booker counts. The live calendar counts live shows only, so a pre-rolled history never moves a
    /// live bill (Prewarm); while the past itself is being pre-rolled, that history is the room's memory.</summary>
    private static int BookerShows(string roomId, string artistId, bool preRoll) =>
        standing.TryGetValue(StandingKey(roomId, artistId), out var s) ? s.Shows + (preRoll ? s.PriorShows : 0) : 0;

    private static double BookingWeight(SceneRoomProfile room, SimulatedArtist act, bool preRoll) =>
        (1 + LiveWeight * Math.Clamp(act.livePerformance, 0f, 1f) + ReputationWeight * Math.Clamp(act.reputation, 0f, 1f))
        * (1 + StandingWeight * Math.Min(1.0, BookerShows(room.Id, act.artistId, preRoll) / (double)StandingSaturation));

    /// <summary>Tonight's booking order: one of the room's regulars to close, then everyone else (other regulars included)
    /// by a weighted draw keyed to this room and night (Efraimidis-Spirakis: largest log(u)/w first).</summary>
    private static IEnumerable<SimulatedArtist> NightOrder(SceneRoomProfile room, int day, IReadOnlyCollection<SimulatedArtist> members,
            HashSet<string> regularIds, bool preRoll) {
        ulong prefix = LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.BeginAssignment(LocalSceneIdentityService.KeyedSeed), $"room-v1|night|{room.Id}|{day}|".AsSpan());
        double Key(SimulatedArtist a) => Math.Log(Math.Max(1e-12,
            LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(prefix, a.artistId.AsSpan())))) / BookingWeight(room, a, preRoll);
        return OrderBookings(members, Key, regularIds);
    }

    // Rooms usually consume only two or three acts. Heapify once and read that
    // prefix instead of sorting every local act. Ordinal position preserves the
    // stable LINQ ordering even for equal keys and repeated IDs.
    private readonly record struct BookingPriority(double Key, string Id, int Ordinal);
    private static readonly IComparer<BookingPriority> bookingComparer = Comparer<BookingPriority>.Create((a, b) => {
        int order = b.Key.CompareTo(a.Key);
        if (order == 0) order = StringComparer.Ordinal.Compare(a.Id, b.Id);
        return order != 0 ? order : a.Ordinal.CompareTo(b.Ordinal);
    });
    internal static IEnumerable<SimulatedArtist> OrderBookings(IReadOnlyCollection<SimulatedArtist> members,
            Func<SimulatedArtist, double> key, HashSet<string> regularIds) {
        int count = members.Count;
        var entries = new (SimulatedArtist Element, BookingPriority Priority)[count];
        int index = 0, topIndex = -1;
        foreach (var artist in members) {
            var priority = new BookingPriority(key(artist), artist.artistId, index);
            entries[index] = (artist, priority);
            if (regularIds.Contains(artist.artistId) && (topIndex < 0 || bookingComparer.Compare(priority, entries[topIndex].Priority) < 0)) topIndex = index;
            index++;
        }
        return Ordered();
        IEnumerable<SimulatedArtist> Ordered() {
            if (topIndex >= 0) yield return entries[topIndex].Element;
            const int FastPrefix = 4;
            int totalToYield = count - (topIndex >= 0 ? 1 : 0);
            int u0 = -1, u1 = -1, u2 = -1, u3 = -1;
            int emitted = 0;
            while (emitted < FastPrefix && emitted < totalToYield) {
                int best = -1;
                for (int i = 0; i < count; i++) {
                    if (i == topIndex || i == u0 || i == u1 || i == u2 || i == u3) continue;
                    if (best < 0 || bookingComparer.Compare(entries[i].Priority, entries[best].Priority) < 0) best = i;
                }
                if (best < 0) yield break;
                if (emitted == 0) u0 = best;
                else if (emitted == 1) u1 = best;
                else if (emitted == 2) u2 = best;
                else u3 = best;
                emitted++;
                yield return entries[best].Element;
            }
            if (totalToYield <= emitted) yield break;
            var remaining = new List<(SimulatedArtist Element, BookingPriority Priority)>(totalToYield - emitted);
            for (int i = 0; i < count; i++)
                if (i != topIndex && i != u0 && i != u1 && i != u2 && i != u3) remaining.Add(entries[i]);
            remaining.Sort((a, b) => bookingComparer.Compare(a.Priority, b.Priority));
            for (int i = 0; i < remaining.Count; i++) yield return remaining[i].Element;
        }
    }

    /// <summary>A signed act on a national push (§3.5 a′, step 8): a career past its first signing that's going somewhere
    /// (Rising, Established, Star, Superstar) or a Top 40 under its current deal. Old hits from an earlier deal don't count,
    /// and neither does a declining act: the push is now. Such an act works its label's dates and bigger rooms, not a
    /// Tuesday-to-Saturday at the roadhouse. Touring itself isn't modelled.</summary>
    public static bool NationalPush(SimulatedArtist act) => act != null && !string.IsNullOrEmpty(act.labelId) &&
        (act.careerState is CareerState.Rising or CareerState.Established or CareerState.Star or CareerState.Superstar || act.contractTop40Hits > 0);

    /// <summary>§3.5 a′: a national act's standing engagements end the day before <paramref name="day"/>, so the room offers
    /// the place to its next resident. Returns how many it gave up.</summary>
    private static int SurrenderNationalEngagements(List<SceneEngagement> roomEngagements, int day) {
        if (!LocalScenes.NationalResidencySurrender) return 0;
        int ended = 0;
        foreach (var e in roomEngagements.Where(e => e.StartDay <= day && e.ThroughDay >= day)) {
            if (!NationalPush(ArtistManager.Instance?.GetArtist(e.ArtistId))) continue;
            e.ThroughDay = Math.Max(e.StartDay, day) - 1;
            ended++;
        }
        return ended;
    }

    /// <summary>Offer standing engagements, up to the room's regulars, through the term's end: the booker's strongest
    /// working acts by the same weight (so history in the room counts). Re-offered each term, so a rising act can take a
    /// lapsed regular's place.</summary>
    private static void OfferEngagements(SceneRoomProfile room, int day, IReadOnlyCollection<SimulatedArtist> members,
            HashSet<string> regularIds, bool preRoll) {
        int open = RegularsPerRoom - regularIds.Count;
        // A trade listening session is an appointment, not a residency.
        if (open <= 0 || !room.IsPerformance) return;
        foreach (var act in members.Where(a => !regularIds.Contains(a.artistId) && Regular(a, room))
                .OrderByDescending(a => BookingWeight(room, a, preRoll)).ThenBy(a => a.artistId, StringComparer.Ordinal).Take(open).ToArray()) {
            State.Engagements.Add(new() { RoomId = room.Id, ArtistId = act.artistId, StartDay = day, ThroughDay = (Term(day) + 1) * 91 - 1 });
            regularIds.Add(act.artistId);
        }
    }

    /// <summary>A working resident of the room's own scene with no planned move: the acts a room can hold as regulars.
    /// With <see cref="LocalScenes.NationalResidencySurrender"/>, not an act on a national push.</summary>
    private static bool Regular(SimulatedArtist act, SceneRoomProfile room) => !SceneEcosystemService.HasPlannedMove(act.artistId) &&
        !(LocalScenes.NationalResidencySurrender && NationalPush(act)) &&
        act.sceneParticipations.Any(p => p.relationship == SceneRelationship.Resident && p.sceneId == room.PlaceId &&
            !p.endWeek.HasValue && p.performanceLevel >= ScenePerformanceLevel.Working);
}

/// <summary>Probe only (SigningRealismBreakdown step 8): who holds each standing engagement on a day, by the room's own
/// booking weight, and the act the room would offer it to next if the resident gave it up. Reads only.</summary>
public static partial class LocalSceneRoomService {
    public sealed class ResidencyCensusRow {
        public string RoomId, PlaceId, ArtistId, NextId;
        public double Weight, NextWeight;
    }
    internal static IReadOnlyList<ResidencyCensusRow> ResidencyCensusForProbe(int day) {
        var rows = new List<ResidencyCensusRow>();
        if (state == null || !LocalScenes.RoomRotation) return rows;
        foreach (var room in SceneRoomCatalog.All.Where(r => r.IsPerformance).OrderBy(r => r.Id, StringComparer.Ordinal)) {
            var held = State.Engagements.Where(e => e.RoomId == room.Id && e.StartDay <= day && e.ThroughDay >= day).Select(e => e.ArtistId)
                .Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
            if (held.Count == 0) continue;
            var members = LocalScenePersistenceService.MembersOf(room.PlaceId).Select(ArtistManager.Instance.GetArtist).Where(a => Eligible(a, room, day)).ToArray();
            var regulars = held.ToHashSet(StringComparer.Ordinal);
            var next = members.Where(a => !regulars.Contains(a.artistId) && Regular(a, room))
                .OrderByDescending(a => BookingWeight(room, a, false)).ThenBy(a => a.artistId, StringComparer.Ordinal).FirstOrDefault();
            foreach (string id in held) {
                var act = ArtistManager.Instance?.GetArtist(id);
                if (act == null) continue;
                rows.Add(new ResidencyCensusRow { RoomId = room.Id, PlaceId = room.PlaceId, ArtistId = id, Weight = BookingWeight(room, act, false),
                    NextId = next?.artistId, NextWeight = next == null ? 0 : BookingWeight(room, next, false) });
            }
        }
        return rows;
    }
}
