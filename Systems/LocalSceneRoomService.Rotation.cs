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

    /// <summary>With --booker-hears: exp(BookerEar x (sound - .45)) x (1 + half the stage presence) x (1 + twice the reputation) x the
    /// room's history. At 1 an act that sounds .20 better is booked 1.2 times as often, and room history compounds it. At 3 a Detroit
    /// player had about five strong unsigned acts to find in ten days; at 1, about two (RegionalSceneDirective.md §4).</summary>
    public const double SoundNeutral = .45, StageWeight = .5;
    // One scheduling pass weighs the same acts for every room and night; Schedule clears this at each end.
    private static readonly Dictionary<(SimulatedArtist Act, bool HouseBand, bool OwnBand, bool Hop), double> heardWeights = new();
    private static double HeardWeight(SceneRoomProfile room, SimulatedArtist act) {
        bool houseBand = LocalScenes.HouseBandHeard && SceneHouseBandService.Backs(room.Kind) && SceneHouseBandService.Needs(act, room);
        // A room that would otherwise hire players likes an act that brings its own: one fee, one rehearsed band, no strangers to find.
        // It is also the only way a combo is heard for what it is worth there, because its sound averages everybody in it.
        bool ownBand = LocalScenes.OwnBandWeight != 1 && SceneHouseBandService.Backs(room.Kind) && act.type is ArtistType.Band or ArtistType.Orchestra or ArtistType.Trio
            && !SceneHouseBandService.Needs(act, room);
        bool hop = room.Kind == SceneRoomKind.TeenHop;
        if (heardWeights.TryGetValue((act, houseBand, ownBand, hop), out double weight)) return weight;
        var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToArray();
        float stage = people.Length == 0 ? act.livePerformance : people.Average(m => m.stagePresence);
        return heardWeights[(act, houseBand, ownBand, hop)] = (ownBand ? LocalScenes.OwnBandWeight : 1) * (hop && !string.IsNullOrEmpty(act.labelId) ? LocalScenes.HopRecordWeight : 1) * Math.Exp((hop ? LocalScenes.HopEar : LocalScenes.BookerEar) * (ScenePerformanceService.ExpectedSound(act, houseBand) - SoundNeutral))
            * (1 + StageWeight * Math.Clamp(stage, 0f, 1f)) * (1 + ReputationWeight * Math.Clamp(act.reputation, 0f, 1f));
    }
    private static double BookingWeight(SceneRoomProfile room, SimulatedArtist act, bool preRoll) =>
        (LocalScenes.BookerHears ? HeardWeight(room, act)
            : 1 + LiveWeight * Math.Clamp(act.livePerformance, 0f, 1f) + ReputationWeight * Math.Clamp(act.reputation, 0f, 1f))
        * (1 + StandingWeight * Math.Min(1.0, BookerShows(room.Id, act.artistId, preRoll) / (double)StandingSaturation));

    /// <summary>Tonight's booking order: one of the room's regulars to close, then everyone else (other regulars included)
    /// by a weighted draw keyed to this room and night (Efraimidis-Spirakis: largest log(u)/w first).</summary>
    private static IEnumerable<SimulatedArtist> NightOrder(SceneRoomProfile room, int day, IReadOnlyCollection<SimulatedArtist> members,
            HashSet<string> regularIds, bool preRoll, Func<int> booked) {
        ulong prefix = LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.BeginAssignment(LocalSceneIdentityService.KeyedSeed), $"room-v1|night|{room.Id}|{day}|".AsSpan());
        double Key(SimulatedArtist a) => Math.Log(Math.Max(1e-12,
            LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(prefix, a.artistId.AsSpan())))) / BookingWeight(room, a, preRoll);
        return SceneRoomProgrammes.Enabled && room.IsPerformance ? ByProgramme(room, day, OrderBookings(members, Key, regularIds), regularIds, booked) : OrderBookings(members, Key, regularIds);
    }

    /// <summary>With <see cref="SceneRoomProgrammes"/>: tonight's regular still closes; every other slot picks its music by the room's
    /// shares, then takes that music's next act in the night's order. Music with nobody free gives its slot to the next pick.</summary>
    private static IEnumerable<SimulatedArtist> ByProgramme(SceneRoomProfile room, int day, IEnumerable<SimulatedArtist> order, HashSet<string> regularIds, Func<int> booked) {
        int year = Date(day).year;
        var queues = new Dictionary<SceneRoomProgrammes.Music, Queue<SimulatedArtist>>();
        SimulatedArtist closer = null; bool first = true;
        foreach (var act in order) {
            if (first && regularIds.Contains(act.artistId)) closer = act;
            else if (SceneRoomProgrammes.Of(act.primaryGenre, year) is { } music && SceneRoomProgrammes.Weight(room, music, year) > 0) {
                if (!queues.TryGetValue(music, out var queue)) queues.Add(music, queue = new());
                queue.Enqueue(act);
            }
            first = false;
        }
        if (closer != null) yield return closer;
        while (queues.Values.Any(q => q.Count > 0)) {
            int slot = booked();
            foreach (var music in MusicOrder(room, year, $"night-music|{room.Id}|{day}|{slot}")) {
                if (!queues.TryGetValue(music, out var queue)) continue;
                while (queue.Count > 0 && booked() == slot) yield return queue.Dequeue();
                if (booked() != slot) break;
            }
        }
    }
    /// <summary>The room's kinds of music in the order one keyed draw picks them: first with a chance equal to its share, and so on.</summary>
    internal static IEnumerable<SceneRoomProgrammes.Music> MusicOrder(SceneRoomProfile room, int year, string key) {
        ulong prefix = LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.BeginAssignment(LocalSceneIdentityService.KeyedSeed), $"room-v1|{key}|".AsSpan());
        return SceneRoomProgrammes.AllMusic.Select(m => (Music: m, Weight: SceneRoomProgrammes.Weight(room, m, year))).Where(p => p.Weight > 0)
            .OrderByDescending(p => Math.Log(Math.Max(1e-12, LocalSceneIdentityService.FinishAssignment(
                LocalSceneIdentityService.AppendAssignment(prefix, p.Music.ToString().AsSpan())))) / p.Weight).Select(p => p.Music);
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

    /// <summary>With teen hops: a resident whose music the room no longer puts on gives up the place, so it goes to somebody who can play
    /// it. The hall's rock and roll regulars in a save made before the hop, or an act that changed its music.</summary>
    private static void EndMisfitEngagements(SceneRoomProfile room, List<SceneEngagement> roomEngagements, int day) {
        int year = Date(day).year;
        foreach (var e in roomEngagements.Where(e => e.StartDay <= day && e.ThroughDay >= day))
            if (ArtistManager.Instance?.GetArtist(e.ArtistId) is { } act && !room.Plays(act.primaryGenre, year)) e.ThroughDay = Math.Max(e.StartDay, day) - 1;
    }

    /// <summary>Offer standing engagements, up to the room's regulars, through the term's end: the booker's strongest
    /// working acts by the same weight (so history in the room counts). Re-offered each term, so a rising act can take a
    /// lapsed regular's place.</summary>
    private static void OfferEngagements(SceneRoomProfile room, int day, IReadOnlyCollection<SimulatedArtist> members,
            HashSet<string> regularIds, bool preRoll) {
        int open = RegularsPerRoom - regularIds.Count;
        // A trade listening session is an appointment, not a residency.
        if (open <= 0 || !room.IsPerformance) return;
        if (SceneRoomProgrammes.Enabled) {
            // A place for a regular is a place for a kind of music, so the residents follow the room's programme too.
            int year = Date(day).year;
            for (; open > 0; open--) {
                SimulatedArtist pick = null;
                foreach (var music in MusicOrder(room, year, $"regular-music|{room.Id}|{day}|{open}")) {
                    pick = members.Where(a => !regularIds.Contains(a.artistId) && SceneRoomProgrammes.Of(a.primaryGenre, year) == music && Regular(a, room))
                        .OrderByDescending(a => BookingWeight(room, a, preRoll)).ThenBy(a => a.artistId, StringComparer.Ordinal).FirstOrDefault();
                    if (pick != null) break;
                }
                if (pick == null) return;
                State.Engagements.Add(new() { RoomId = room.Id, ArtistId = pick.artistId, StartDay = day, ThroughDay = (Term(day) + 1) * 91 - 1 });
                regularIds.Add(pick.artistId);
            }
            return;
        }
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
        heardWeights.Clear();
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
