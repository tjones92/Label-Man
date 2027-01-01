using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The road diary (TouringOnStageDirective.md, slices 0 and 1; <c>--touring-on-stage</c>). An act's manager books a block of weeks away,
/// as before; this writes down where it is each night. Towns are picked as an agent would: who has work for this music, how far, and how
/// many unpaid days the drive costs. No town has a quota. Most nights stay "elsewhere", in places the game doesn't show.
///
/// An act on the road is not at home, and on a named night in one of our rooms it is on the bill: in a slot no local can fill, or closing
/// the night if its name is worth the fee, with a local act opening. Keyed draws only.</summary>
public static partial class LocalSceneRoomService {
    public static bool RoadDiary => LocalScenes.TouringOnStage && BandLife.AiTouring && SceneRoomProgrammes.Enabled;

    /// <summary>Miles an act covers between two nights without losing one. The period's nightly runs stayed under about 430; its longer
    /// jumps took a day or more (directive §2.1).</summary>
    public const double MilesADay = 500;
    /// <summary>The draw from which an act is a name: a club will put it at the top of the bill.</summary>
    public const float KnownDraw = .75f;
    /// <summary>The draw from which it can carry an auditorium or a theatre on its own: about a record on the Hot 100 today. Below it a name
    /// plays clubs and small towns (directive §2.6). Judgement.</summary>
    public const float HallDraw = 1.5f;
    /// <summary>Of a name's one-night city dates, how often it takes a hall without asking a club first. Proposed.</summary>
    public const double HallShare = .5;
    /// <summary>Acts on one package: Biggest Show of Stars had 10 to 12 in 1960 (§2.6).</summary>
    public const int PackageActs = 10;
    /// <summary>How long before the start acts are already touring: three blocks, long enough for the routes and the gaps they answer to settle.
    /// Booked from a standing start, the earliest tours take a month's work and the first weeks of the game go short.</summary>
    public const int PriorTouringWeeks = 12;
    private const int OpenWorkWeeks = 4, LongestWait = 6, LongestGap = 3;

    // By act. A tour is planned a week ahead, so an act on its last week out can hold the next one too.
    private static readonly Dictionary<string, List<RoadTour>> tourOf = new(StringComparer.Ordinal);
    private static void IndexTours() {
        tourOf.Clear();
        if (state?.Tours != null) foreach (var tour in state.Tours) {
            if (!tourOf.TryGetValue(tour.ArtistId, out var list)) tourOf[tour.ArtistId] = list = new(1);
            list.Add(tour);
        }
    }

    /// <summary>The act's tour that week, or null when it's at home. Null for every act with the switch off.</summary>
    public static RoadTour TourInWeek(string artistId, int week) => RoadDiary && artistId != null && tourOf.TryGetValue(artistId, out var tours)
        ? tours.Find(t => week >= t.FirstWeek && week < t.FirstWeek + AiTouringService.BlockWeeks && !(t.LastDay < week * 7)) : null;
    public static IReadOnlyCollection<RoadTour> ToursNow => RoadDiary && state?.Tours != null ? state.Tours : Array.Empty<RoadTour>();
    public static IReadOnlyCollection<SceneOpenWork> OpenWorkNow => RoadDiary && state?.OpenWork != null ? state.OpenWork : Array.Empty<SceneOpenWork>();

    // ---- Where is the act? ------------------------------------------------------------------------------------------------

    /// <summary>On a tour that week. A player's own act answers to the player's desk (RoadBlock) once it has finished the stand it signed on.</summary>
    public static bool AwayInWeek(SimulatedArtist act, int week) => act?.isPlayerOwned == false && TourInWeek(act.artistId, week) != null;
    /// <summary>Can the act be met, or play, in this town that day? On tour it is where its diary says, and nowhere we can name on the
    /// nights between; otherwise it is at home.</summary>
    public static bool InTown(SimulatedArtist act, string placeId, int day) {
        if (act == null) return false;
        if (TourInWeek(act.artistId, FloorWeek(day)) is not { } tour || act.isPlayerOwned && !(tour.LastDay >= day))
            return LocalScenePersistenceService.Present(act, placeId, day / 7) && SceneEcosystemService.AvailableAt(act.artistId, placeId, day);
        if (act.lifecycleStatus != ArtistLifecycleStatus.Active || !act.isActive || act.careerState is CareerState.Disbanded or CareerState.Retired) return false;
        foreach (var stop in tour.Stops) if (stop.PlaceId == placeId && day >= stop.Days[0] && day <= stop.Days[^1]) return true;
        return false;
    }
    internal static bool PlayingThisWeek(SimulatedArtist act, string placeId) {
        if (!RoadDiary || act == null || act.isPlayerOwned || TimeManager.Instance == null) return false;
        int week = Day(TimeManager.Instance.CurrentDate) / 7;
        return TourInWeek(act.artistId, week)?.Stops.Any(s => s.PlaceId == placeId && s.Days.Any(d => FloorWeek(d) == week)) == true;
    }
    private static bool OnRoadAfter(string artistId, int day) => RoadDiary && artistId != null && tourOf.TryGetValue(artistId, out var tours) &&
        tours.Any(t => t.LastDay == null && (t.FirstWeek + AiTouringService.BlockWeeks) * 7 > day);

    private static IReadOnlyCollection<SimulatedArtist> AtHomeThen(SimulatedArtist[] cast, int week) =>
        RoadDiary && cast.Any(a => AwayInWeek(a, week)) ? cast.Where(a => !AwayInWeek(a, week)).ToArray() : cast;

    // ---- Slice 4: what the player can be told ------------------------------------------------------------------------------

    /// <summary>The stand an act is on in this town that day, its dark nights included. Null for an act that lives there.</summary>
    public static (RoadTour Tour, RoadStop Stop)? StopAt(string artistId, string placeId, int day) {
        if (TourInWeek(artistId, FloorWeek(day)) is not { } tour || !InTown(ArtistManager.Instance?.GetArtist(artistId), placeId, day)) return null;
        return tour.Stops.Find(s => s.PlaceId == placeId && day >= s.Days[0] && day <= s.Days[^1]) is { } stop ? (tour, stop) : null;
    }
    public static RoadStop NextStop(RoadTour tour, int afterDay) => tour.Stops.Find(s => s.Days[0] > afterDay);
    /// <summary>More nights in places the game doesn't name, after that day.</summary>
    public static bool NightsLeft(RoadTour tour, int afterDay) => tour.LastDay == null && Enumerable.Range(0, AiTouringService.BlockWeeks).Any(w => tour.Elsewhere[w] > 0 && tour.FirstWeek + w > FloorWeek(afterDay));
    /// <summary>The first day an act away on <paramref name="day"/> is home again, past any tour already booked behind this one.</summary>
    public static int HomeDay(string artistId, int day) {
        int week = FloorWeek(day);
        while (TourInWeek(artistId, week) is { } tour) week = tour.FirstWeek + AiTouringService.BlockWeeks;
        return week * 7;
    }
    /// <summary>Every name whose stand in this town takes in any of those days: a hall, or the top of a room's bill.</summary>
    public static List<(SimulatedArtist Act, RoadStop Stop)> NamesComing(string placeId, int from, int through) {
        var names = new List<(SimulatedArtist, RoadStop)>();
        foreach (var tour in ToursNow) foreach (var stop in tour.Stops) {
            if (stop.PlaceId != placeId || stop.RoomId != null && stop.Headline != true || stop.Days[^1] < from || stop.Days[0] > through) continue;
            var act = ArtistManager.Instance?.GetArtist(tour.ArtistId);
            if (act?.isPlayerOwned == false && InTown(act, placeId, stop.Days[0])) names.Add((act, stop));
        }
        return names;
    }
    /// <summary>Who is on the bus with this act, or none: a package's acts set out the same week and play the same hall the same night.</summary>
    public static List<SimulatedArtist> SameBill(string artistId, RoadStop stop) {
        var with = new List<SimulatedArtist>();
        if (ToursNow.FirstOrDefault(t => t.ArtistId == artistId && t.Stops.Contains(stop)) is not { Package: true } tour) return with;
        foreach (var t in ToursNow)
            if (t.Package && t.ArtistId != artistId && t.FirstWeek == tour.FirstWeek && t.Stops.Any(s => s.PlaceId == stop.PlaceId && s.RoomId == null && s.Days[0] == stop.Days[0]) &&
                ArtistManager.Instance?.GetArtist(t.ArtistId) is { isPlayerOwned: false, isActive: true } act) with.Add(act);
        return with;
    }
    /// <summary>The name with that night in that room, drawn up yet or not.</summary>
    public static string NameBooked(string roomId, int day) => ToursNow.FirstOrDefault(t => t.Stops.Any(s => s.RoomId == roomId && s.Headline == true && s.Days.Contains(day)) &&
        ArtistManager.Instance?.GetArtist(t.ArtistId) is { isPlayerOwned: false, isActive: true })?.ArtistId;

    /// <summary>An act signs with the player while it's away. It finishes the stand it is on, to the end of the week it has been paid for, and the rest of the
    /// tour is called off: later stops come out of the diary and off any bill already posted.</summary>
    internal static void SignedOnTheRoad(SimulatedArtist act) {
        if (!RoadDiary || state?.Tours == null || act == null || TimeManager.Instance == null) return;
        int today = Day(TimeManager.Instance.CurrentDate), last = today - 1;
        var tours = state.Tours.Where(t => t.ArtistId == act.artistId).ToList();
        if (tours.Count == 0) return;
        foreach (var tour in tours) {
            var stop = tour.Stops.Find(s => s.Days[0] <= today && s.Days[^1] >= today);
            if (stop == null) { state.Tours.Remove(tour); continue; }
            stop.Days.RemoveAll(d => FloorWeek(d) > FloorWeek(today));
            last = stop.Days[^1];
            if (last < today) { state.Tours.Remove(tour); continue; }
            tour.LastDay = last;
            tour.Stops.RemoveAll(s => s.Days[0] > last);
        }
        IndexTours();
        foreach (var bill in state.Bills) {
            if (bill.Day <= last || bill.Status != SceneBillStatus.Scheduled) continue;
            foreach (var slot in bill.Appearances) if (slot.ArtistId == act.artistId && slot.Visitor == true && slot.Status == SceneBillStatus.Scheduled) {
                slot.Status = SceneBillStatus.Cancelled; slot.CancellationReason = "The rest of the tour was called off.";
            }
        }
    }

    // ---- Slice 2: visitors on the bill ------------------------------------------------------------------------------------

    private sealed record Visit(SimulatedArtist Act, SceneRoomProgrammes.Music Music, bool Headline);
    /// <summary>A name's share of the crowd that came for somebody, against .15 for a local act and .30 for the room itself. Proposed.</summary>
    private const double NameShare = 1.0;
    /// <summary>What a room clears on drinks per listener in 1960: about two at fifty cents, half of it kept. Proposed.</summary>
    public const float BarPerHead = .5f;

    private static Dictionary<(string Room, int Day), List<Visit>> VisitsIn(int week) {
        if (!RoadDiary || state?.Tours == null) return null;
        var visits = new Dictionary<(string, int), List<Visit>>();
        foreach (var tour in state.Tours) {
            if (week < tour.FirstWeek || week >= tour.FirstWeek + AiTouringService.BlockWeeks) continue;
            var act = ArtistManager.Instance?.GetArtist(tour.ArtistId);
            if (act == null || act.isPlayerOwned) continue;
            foreach (var stop in tour.Stops) {
                if (stop.RoomId == null || SceneRoomCatalog.Get(stop.RoomId) is not { } room) continue;
                foreach (int day in stop.Days) {
                    if (FloorWeek(day) != week || !(day < 0 ? InTown(act, room.PlaceId, day) && StagePeople(act).Length > 0 : CanAppear(act, room, day)) ||
                        SceneRoomProgrammes.Of(act.primaryGenre, Date(day).year) is not { } music || SceneRoomProgrammes.Weight(room, music, Date(day).year) <= 0) continue;
                    if (!visits.TryGetValue((room.Id, day), out var list)) visits[(room.Id, day)] = list = new();
                    list.Add(new(act, music, stop.Headline == true));
                }
            }
        }
        foreach (var list in visits.Values) list.Sort((a, b) => a.Headline != b.Headline ? (a.Headline ? -1 : 1) : StringComparer.Ordinal.Compare(a.Act.artistId, b.Act.artistId));
        return visits;
    }

    /// <summary>Which of the night's music draws each seat reads, top of the bill first. A name's set is the room's set of that music: it uses
    /// up the draw that asked for it, or the last one if none did, and the locals under it read the others.</summary>
    private static Func<int, int> DrawOf(SceneRoomProfile room, int day, int slots, List<Visit> visiting, bool regularHome) {
        if (visiting.Find(v => v.Headline) is not { } name) return seat => seat;
        int year = Date(day).year, used = slots - 1;
        for (int draw = regularHome ? 1 : 0; draw < slots; draw++)
            if (MusicOrder(room, year, $"night-music|{room.Id}|{day}|{draw}").FirstOrDefault() == name.Music) { used = draw; break; }
        return seat => seat == 0 ? used : seat - 1 < used ? seat - 1 : seat;
    }

    /// <summary>The night's acts in the order the bill is filled, top first, with the visitors in their places. A name closes, and a night the
    /// player's label was promised keeps its slot ahead of the regular. Any other visitor takes the slot that drew its music, so the room's
    /// own mix holds, or the last slot if none did.</summary>
    private static IEnumerable<SimulatedArtist> WithVisitors(SceneRoomProfile room, int day, int slots, IEnumerable<SimulatedArtist> local,
            List<Visit> visiting, bool regularHome, Func<int, int> drawOf, Func<int> booked) {
        int year = Date(day).year, promised = 0;
        var name = visiting.Find(v => v.Headline);
        if (HasBookings) {
            var ids = State.Bookings.Where(b => b.RoomId == room.Id && b.Day == day && b.Status == SceneBillStatus.Scheduled && !b.Billed).Select(b => b.ArtistId).ToHashSet(StringComparer.Ordinal);
            if (ids.Count > 0) {
                var all = local.ToList(); promised = ids.Count;
                local = name == null ? all : all.Where(a => ids.Contains(a.artistId)).Concat(all.Where(a => !ids.Contains(a.artistId))).ToList();
            }
        }
        if (name != null) yield return name.Act;
        int from = booked() + (regularHome ? 1 : 0) + promised;
        var waiting = new List<(int Slot, SimulatedArtist Act)>();
        foreach (var visit in visiting.Where(v => !v.Headline)) {
            int slot = slots - 1;
            for (int s = from; s < slots; s++)
                if (waiting.All(w => w.Slot != s) && MusicOrder(room, year, $"night-music|{room.Id}|{day}|{drawOf(s)}").FirstOrDefault() == visit.Music) { slot = s; break; }
            while (slot > from && waiting.Any(w => w.Slot == slot)) slot--;
            waiting.Add((slot, visit.Act));
        }
        waiting.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        // The local order draws music for whichever slot is open when it is asked, so visitors sit down before it is asked.
        int given = 0;
        using var next = local.GetEnumerator();
        while (true) {
            while (given < waiting.Count && waiting[given].Slot <= booked()) yield return waiting[given++].Act;
            if (!next.MoveNext()) break;
            yield return next.Current;
        }
        while (given < waiting.Count) yield return waiting[given++].Act;
    }

    /// <summary>On a name's night the room's regular moves down and opens, unless either is crossing town from another room.</summary>
    private static void RegularOpens(SceneBill bill, int day, Dictionary<(int Day, string Id), List<DaySet>> actSets) {
        if (!bill.Appearances.Any(a => a.Headliner == true)) return;
        var regular = bill.Appearances.Find(a => a.Residency);
        var first = bill.Appearances.MinBy(a => a.StartHour);
        if (regular == null || first == regular || first.Headliner == true || actSets.ContainsKey((day, regular.ArtistId)) || actSets.ContainsKey((day, first.ArtistId))) return;
        (regular.StartHour, first.StartHour) = (first.StartHour, regular.StartHour);
        (regular.EndHour, first.EndHour) = (first.EndHour, regular.EndHour);
    }

    /// <summary>The crowd a name brings is the crowd its tour dates draw (AiTouringService), as many as the room will hold.</summary>
    private static double NameCrowd(float draw, double season) => TourRules.Capacity(TourKind.OneNighters) * Math.Clamp(.15 + .25 * draw, .1, .95) * season;
    private static void ExpectName(SceneBill bill, double season, int week) {
        if (bill.Appearances.Find(a => a.Headliner == true) is { } name && ArtistManager.Instance?.GetArtist(name.ArtistId) is { } act)
            bill.ExpectedAudience = Math.Min(bill.Capacity, Math.Max(bill.ExpectedAudience, (int)NameCrowd(AiTouringService.DrawNow(act, week), season)));
    }
    /// <summary>Would the night pay for the name? Door and bar with the name on, less what the local acts are paid, against the fee it is asking that week.
    /// A small club can't pay a Top Ten act, so that act plays a hall. No count of visitors is set anywhere.</summary>
    internal static bool CanPay(SceneRoomProfile room, float draw, GameDate date, float place) {
        double crowd = Math.Min(SceneLiveEconomics.Capacity(room), NameCrowd(draw, MarketSeasonality.GetVenueAttendanceMultiplier(date.year, date.month, liveTick: true)));
        double locals = (BaseSlots(room) - 1) / (double)BaseSlots(room);
        double door = SceneLiveEconomics.Admission(room, date.year) * (1 - SceneLiveEconomics.DoorShare * locals);
        double bar = room.Kind is SceneRoomKind.Club or SceneRoomKind.ListeningRoom or SceneRoomKind.Roadhouse ? BarPerHead * SceneLiveEconomics.PriceLevel(date.year) : 0;
        var fee = TourRules.NightFee(draw, date.year);
        return crowd * (door + bar) >= fee.Low + place * (fee.High - fee.Low);
    }

    // ---- Slice 0: work no local can do ---------------------------------------------------------------------------------

    /// <summary>After a bill is drawn and before it is put in running order: each slot whose first music found nobody local. Counted whether
    /// the slot then went to other music or stayed empty.</summary>
    private static void CountOpenWork(SceneBill bill, SceneRoomProfile room, int week, int slots, int? asOfDay, Func<int, int> drawOf,
            IReadOnlyCollection<SimulatedArtist> members, Func<SimulatedArtist, bool> free) {
        if (asOfDay is int start && week < FloorWeek(start) - PriorTouringWeeks - OpenWorkWeeks) return;
        for (int slot = 0; slot < slots; slot++) {
            var seat = slot < bill.Appearances.Count ? bill.Appearances[slot] : null;
            // A regular plays without drawing the night's music.
            if (seat?.Residency == true) continue;
            var act = slot < bill.Appearances.Count ? ArtistManager.Instance?.GetArtist(bill.Appearances[slot].ArtistId) : null;
            if (act?.isPlayerOwned == true) continue; // A night the player's label booked draws no music.
            var wanted = MusicOrder(room, bill.Year, $"night-music|{room.Id}|{bill.Day}|{(drawOf == null ? slot : drawOf(slot))}").Select(m => (SceneRoomProgrammes.Music?)m).FirstOrDefault();
            if (wanted is not { } music) continue;
            // Neither does a name whose music the night never asked for.
            if (seat?.Headliner == true && SceneRoomProgrammes.Of(act.primaryGenre, bill.Year) != music) continue;
            // A visitor in the slot doesn't make the town look supplied, or the next one would stay away: ask whether a local could have had it.
            if (seat?.Visitor == true ? members.Any(a => SceneRoomProgrammes.Of(a.primaryGenre, bill.Year) == music && free(a))
                : act != null && SceneRoomProgrammes.Of(act.primaryGenre, bill.Year) == music) continue;
            State.OpenWork ??= new();
            var row = State.OpenWork.FindLast(o => o.Week == week && o.RoomId == room.Id && o.Music == (int)music);
            if (row == null) State.OpenWork.Add(row = new() { Week = week, RoomId = room.Id, Music = (int)music });
            row.Sets++;
        }
    }

    // ---- Slice 1: the diary --------------------------------------------------------------------------------------------

    private static double RoadDraw(string key) => LocalSceneIdentityService.AssignmentUnit(LocalSceneIdentityService.KeyedSeed, "road-v1|" + key);
    private static int FloorBlock(int week) => week >= 0 ? week / AiTouringService.BlockWeeks : (week - AiTouringService.BlockWeeks + 1) / AiTouringService.BlockWeeks;
    /// <summary>Each act's blocks turn over in its own week, so the whole country doesn't change places on one day.</summary>
    private static int StartOffset(string artistId) => (int)(RoadDraw($"offset|{artistId}") * AiTouringService.BlockWeeks);
    /// <summary>Unpaid days between one night and the next.</summary>
    public static int DriveDays(double miles) => Math.Max(0, (int)Math.Ceiling(miles / MilesADay) - 1);

    /// <summary>Most nights an act stays in one room (directive §2.2).</summary>
    private static int Stay(SceneRoomProgrammes.Music music, double luck) => music switch {
        SceneRoomProgrammes.Music.Jazz => luck < .3 ? 12 : 6,
        SceneRoomProgrammes.Music.Folk => luck < .5 ? 12 : 6,
        SceneRoomProgrammes.Music.Standards or SceneRoomProgrammes.Music.EasyListening => luck < .4 ? 12 : 6,
        SceneRoomProgrammes.Music.Country => luck < .3 ? 3 : 1,
        SceneRoomProgrammes.Music.RhythmAndBlues or SceneRoomProgrammes.Music.Soul or SceneRoomProgrammes.Music.Blues => luck < .3 ? 2 : 1,
        SceneRoomProgrammes.Music.Latin or SceneRoomProgrammes.Music.TexMex => 2,
        _ => 1
    };

    /// <summary>Of a name's engagements, the share in a city the game has; the rest are in small towns between them (directive §2.6). Real 1960-62
    /// itineraries: Johnny Cash 22-24%, Patsy Cline 14-22%, Ike and Tina Turner 31%, the Biggest Show of Stars 34%. The others are judgement.</summary>
    private static double CityShare(SceneRoomProgrammes.Music? music, bool package) => package ? .34 : music switch {
        SceneRoomProgrammes.Music.Country => .2,
        SceneRoomProgrammes.Music.Gospel => .25,
        SceneRoomProgrammes.Music.Jazz or SceneRoomProgrammes.Music.Standards or SceneRoomProgrammes.Music.EasyListening => .5,
        SceneRoomProgrammes.Music.Folk => .4,
        _ => .32
    };
    /// <summary>Of its city engagements, how many are stands and not one night. Ike and Tina Turner had four theatre weeks a year in about 300
    /// nights; nightclub and jazz acts lived on stands. Judgement but for the first.</summary>
    private static double StandShare(SceneRoomProgrammes.Music? music) => music switch {
        SceneRoomProgrammes.Music.Country or SceneRoomProgrammes.Music.TexMex or SceneRoomProgrammes.Music.Latin => .05,
        SceneRoomProgrammes.Music.Gospel => .1,
        SceneRoomProgrammes.Music.Jazz or SceneRoomProgrammes.Music.Standards or SceneRoomProgrammes.Music.EasyListening => .8,
        SceneRoomProgrammes.Music.Folk => .6,
        SceneRoomProgrammes.Music.TeenPop or SceneRoomProgrammes.Music.Rock => .15,
        null => .5,
        _ => .07
    };
    /// <summary>Where theatres and nightclubs booked names by the week. Philadelphia to Boston are the stands counted in a 1960 news diary; New York and
    /// the towns after Boston are filled in by judgement from size and what rooms they're known to have had (directive §2.6).</summary>
    private static readonly Dictionary<string, double> StandWork = new(StringComparer.Ordinal) {
        ["new_york"] = 35, ["philadelphia"] = 28, ["chicago"] = 19, ["los_angeles"] = 13, ["pittsburgh"] = 11, ["washington"] = 10, ["miami"] = 8, ["baltimore"] = 5, ["boston"] = 5,
        ["detroit"] = 7, ["san_francisco"] = 7, ["cleveland"] = 4, ["st_louis"] = 4, ["minneapolis"] = 4, ["new_orleans"] = 3, ["houston"] = 3, ["dallas"] = 3, ["atlanta"] = 3, ["cincinnati"] = 2,
        ["kansas_city"] = 2, ["denver"] = 2, ["seattle"] = 2, ["portland"] = 1, ["memphis"] = 1, ["san_antonio"] = 1, ["phoenix"] = 1, ["nashville"] = 1, ["salt_lake_city"] = .5, ["omaha"] = .5 };

    /// <summary>Miami's hotels booked names for the winter visitors: of 16 dated engagements there in the 1960-62 diaries, 15 fell between December and
    /// April (§2.6). The year's work is the same; when it comes is not.</summary>
    private static double StandSeason(string town, int month) => town != "miami" ? 1 : month is 12 or <= 4 ? 2.2 : .15;
    /// <summary>The most of a stand's fee that can go on air fares: above it the act drives or doesn't come. So a singer flies and a band doesn't. Judgement.</summary>
    public const double FareShare = .25;
    private const int LeastFlownNights = 5;
    /// <summary>Where acts from overseas land, and how far London is from it. Work permits and the unions' one-for-one swaps aren't modelled.</summary>
    private const string OverseasGate = "new_york";
    private const int OceanMiles = 3450;

    /// <summary>Audit only, never saved: shows booked since the game began, by town, month and kind, a package once.</summary>
    public static readonly Dictionary<(string Town, int Month, string Kind), int> RoadTally = new();
    private static void Tally(RoadTour tour) {
        foreach (var stop in tour.Stops) {
            if (stop.Days[0] < 0 || stop.RoomId != null && stop.Headline != true) continue;
            if (tour.Package && State.Tours.Any(t => t != tour && t.Package && t.FirstWeek == tour.FirstWeek && t.Stops.Any(s => s.PlaceId == stop.PlaceId && s.Days[0] == stop.Days[0]))) continue;
            var key = (stop.PlaceId, Date(stop.Days[0]).month, stop.RoomId != null ? "room" : tour.Package ? "package" : stop.Flown == true ? "flown" : stop.Days.Count > 1 ? "stand" : "hall");
            RoadTally[key] = RoadTally.GetValueOrDefault(key) + 1;
        }
    }

    private static bool Tours(SimulatedArtist a) => a != null && a.isActive && !a.isPlayerOwned && a.lifecycleStatus == ArtistLifecycleStatus.Active && !SceneEcosystemService.HasPlannedMove(a.artistId) &&
        (!string.IsNullOrEmpty(a.labelId) || a.prospectMarketStatus == ProspectMarketStatus.Seeking);

    /// <summary>Route every tour that begins in <paramref name="week"/>, before its bills are drawn. Prewarm routes the last
    /// weeks before the start the same way, so some acts are mid-tour on the first day; nothing before it is paid. A loaded older save begins
    /// with the next blocks and gains no past.</summary>
    private static void RouteTours(int week, int today) {
        if (!RoadDiary || State.LastRoutedWeek >= week) return;
        State.Tours ??= new();
        State.OpenWork?.RemoveAll(o => o.Week < week - OpenWorkWeeks);
        State.Tours.RemoveAll(t => t.FirstWeek + AiTouringService.BlockWeeks <= today / 7 || !(t.LastDay >= today) && !Tours(ArtistManager.Instance?.GetArtist(t.ArtistId)));
        var starts = new List<(int Week, SimulatedArtist Act, double Order)>();
        foreach (var act in ArtistManager.Instance.GetAllArtists()) {
            if (!Tours(act)) continue;
            int offset = StartOffset(act.artistId);
            if (week + offset == FloorBlock(week + offset) * AiTouringService.BlockWeeks) starts.Add((week, act, RoadDraw($"order|{week}|{act.artistId}")));
        }
        if (starts.Count > 0) {
            var agent = new RoadAgent();
            foreach (var (w, act, _) in starts.OrderBy(s => s.Week).ThenBy(s => s.Order).ThenBy(s => s.Act.artistId, StringComparer.Ordinal)) {
                // A band between tours can begin one before the last has been cleared away.
                var tour = agent.Book(act, w);
                if (tour == null) continue;
                State.Tours.RemoveAll(t => t.ArtistId == act.artistId && t.FirstWeek + AiTouringService.BlockWeeks <= w && w <= today / 7);
                Tally(tour);
                State.Tours.Add(tour);
            }
        }
        State.LastRoutedWeek = week;
        IndexTours();
        SceneHouseBandService.Reset(); // Its list of who is in town was made before these acts left.
    }

    /// <summary>What the act's week comes to, for the weekly pay, which runs on the Friday night that opens the room week. Null with the switch off, so the pay books the week itself.</summary>
    internal static RoadWeek? RoadWeekOf(SimulatedArtist act, float draw) {
        if (!RoadDiary || state?.LastRoutedWeek == null || TimeManager.Instance == null) return null;
        int week = Day(TimeManager.Instance.CurrentDate) / 7;
        if (TourInWeek(act.artistId, week) is { } tour) return WeekOf(tour, week);
        var (kind, nights) = AiTouringService.AtHome(draw, $"book|{act.artistId}|home", week);
        int played = nights == 0 ? 0 : HomeSets(week).GetValueOrDefault(act.artistId);
        return new RoadWeek(kind, nights, 0, 0, Math.Min(nights, played));
    }
    /// <summary>Where this week's nights were played, by market region, for the lift a tour gives a record (slice 5). Nights in small towns the game
    /// doesn't name are shared evenly among the places the act was travelling between. Null when the whole week was at home.</summary>
    internal static List<(string Region, double Share)> NightsByRegion(SimulatedArtist act) {
        if (!RoadDiary || LocalScenes.TouringLiftAtHome || act == null || state?.LastRoutedWeek == null || TimeManager.Instance == null) return null;
        int week = Day(TimeManager.Instance.CurrentDate) / 7;
        return TourInWeek(act.artistId, week) is { } tour ? NightsByRegion(tour, week) : null;
    }
    internal static List<(string Region, double Share)> NightsByRegion(RoadTour tour, int week) {
        int first = week * 7, last = first + 6;
        var nights = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string place, double n) {
            if (n > 0 && ScenePlaceRegistry.Get(place)?.MarketRegionId is string region) nights[region] = nights.GetValueOrDefault(region) + n;
        }
        string from = tour.HomeId, to = null;
        var path = new List<string>();
        foreach (var stop in tour.Stops) {
            Add(stop.PlaceId, stop.Days.Count(d => d >= first && d <= last));
            if (stop.Flown == true) continue; // Nobody drove there: the small towns are where the car is.
            if (stop.Days[^1] < first) from = stop.PlaceId;
            else if (stop.Days[0] > last) to ??= stop.PlaceId;
            else path.Add(stop.PlaceId);
        }
        path.Add(from); path.Add(to ?? tour.HomeId);
        int away = tour.Elsewhere[week - tour.FirstWeek];
        foreach (string place in path) Add(place, away / (double)path.Count);
        double all = nights.Values.Sum();
        return nights.OrderBy(n => n.Key, StringComparer.Ordinal).Select(n => (n.Key, n.Value / all)).ToList();
    }
    /// <summary>Audit only, never saved: the lift touring gave each record, by the act's home region and the region it landed in.</summary>
    public static readonly Dictionary<(string Record, string Home, string Region), double> LiftTally = new();

    internal static RoadWeek WeekOf(RoadTour tour, int week) {
        int index = week - tour.FirstWeek, shown = 0, miles = 0, drive = 0, flown = 0;
        foreach (var stop in tour.Stops) {
            foreach (int day in stop.Days) if (FloorWeek(day) == week) shown++;
            if (FloorWeek(stop.Days[0]) != week) continue;
            if (stop.Flown == true) flown += 2 * stop.Miles; else { miles += stop.Miles; drive += stop.DriveDays; }
        }
        if (index == 0) flown += 2 * (tour.CrossingMiles ?? 0);
        if (index == AiTouringService.BlockWeeks - 1) { miles += tour.HomeMiles; drive += tour.HomeDriveDays; }
        int away = tour.Elsewhere[index];
        return new RoadWeek(tour.Package ? AiTouringService.Week.Package : AiTouringService.Week.OnTheRoad, shown + away,
            miles + (int)(away * AiTouringService.AvgMilesPerNight), drive, 0, flown);
    }
    // The pay pass asks for every act on one day: count the week's nights on stage once.
    private static (SceneRoomSaveData State, int Week, int Bills) homeSetsFor;
    private static Dictionary<string, int> homeSets;
    private static Dictionary<string, int> HomeSets(int week) {
        if (homeSets != null && homeSetsFor == (state, week, state.Bills.Count)) return homeSets;
        homeSetsFor = (state, week, state.Bills.Count);
        return homeSets = state.Bills.Where(b => b.Day / 7 == week && SceneRoomCatalog.Get(b.RoomId)?.IsPerformance == true)
            .SelectMany(b => b.Appearances.Where(s => s.Status != SceneBillStatus.Cancelled && s.Visitor != true).Select(s => (s.ArtistId, b.Day))).Distinct()
            .GroupBy(s => s.ArtistId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
    }

    /// <summary>What the town's hard facts cost a Black or mixed act, in days: an overnight drive for want of a bed, a divided house, police on
    /// visiting cars. A cost, never a ban; a circuit room makes up for some of it. Proposed weights.</summary>
    internal static double HardRoad(string town, GameDate date, ActRoadGroup group) {
        if (!HardRoadRules.IsCircuitAct(group)) return 0;
        var facts = HardRoadRules.FactsFor(town, date, group);
        return Math.Max(0, (facts.Lodging == LodgingKind.LateDrive ? 1 : 0) + (facts.Seating == RoomSeating.Segregated ? .5 : 0) +
            (facts.Policing == PolicingLevel.Tight ? .5 : 0) - (HardRoadRules.HasCircuitRoom(town) ? .5 : 0));
    }

    private static string[] roadTowns;
    private static Dictionary<(string, string), double> roadMiles;
    private static double RoadMiles(string from, string to) {
        if (roadMiles == null) roadMiles = new();
        if (!roadMiles.TryGetValue((from, to), out double miles)) roadMiles[(from, to)] = miles = TourRules.Miles(from, to);
        return miles;
    }

    /// <summary>One pass of booking: the country's open work less what earlier tours have taken.</summary>
    private sealed class RoadAgent {
        private readonly Dictionary<(string Room, int Music), int> roomWork = new();
        private readonly Dictionary<(string Room, int Music), Dictionary<int, int>> taken = new();
        private readonly Dictionary<(string Room, int Day), List<int>> visitors = new();
        private readonly HashSet<(string Room, int Day)> names = new();
        private readonly List<(int Week, RoadTour Tour, int Acts)> buses = new();
        private readonly Dictionary<string, SceneRoomProfile[]> rooms = SceneRoomCatalog.All.Where(r => r.IsPerformance)
            .GroupBy(r => r.PlaceId).ToDictionary(g => g.Key, g => g.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        private readonly Dictionary<DayOfWeek, HashSet<string>> open = Enum.GetValues<DayOfWeek>()
            .ToDictionary(d => d, d => SceneRoomCatalog.RoomsByDayOfWeek(d).Select(r => r.Id).ToHashSet(StringComparer.Ordinal));

        public RoadAgent() {
            roadTowns ??= rooms.Keys.OrderBy(t => t, StringComparer.Ordinal).ToArray();
            foreach (var row in State.OpenWork ?? new()) {
                if (SceneRoomCatalog.Get(row.RoomId) == null) continue;
                roomWork[(row.RoomId, row.Music)] = roomWork.GetValueOrDefault((row.RoomId, row.Music)) + row.Sets;
            }
            foreach (var tour in State.Tours)
                if (ArtistManager.Instance.GetArtist(tour.ArtistId) is { } act)
                    foreach (var stop in tour.Stops.Where(s => s.RoomId != null))
                        if (SceneRoomProgrammes.Of(act.primaryGenre, Date(Math.Max(0, stop.Days[0])).year) is { } music) Take(stop, (int)music);
        }
        private void Take(RoadStop stop, int music) {
            if (!taken.TryGetValue((stop.RoomId, music), out var weeks)) taken[(stop.RoomId, music)] = weeks = new();
            foreach (int day in stop.Days) {
                weeks[FloorWeek(day)] = weeks.GetValueOrDefault(FloorWeek(day)) + 1;
                if (!visitors.TryGetValue((stop.RoomId, day), out var there)) visitors[(stop.RoomId, day)] = there = new();
                there.Add(music);
                if (stop.Headline == true) names.Add((stop.RoomId, day));
            }
        }
        /// <summary>Sets of this music the room still has open to a visitor: four weeks' worth, less those taken in any four weeks around this one.
        /// Kept by room, so a coffeehouse's open jazz isn't played at the club down the street.</summary>
        private int Left(string room, int music, int week) {
            int all = roomWork.GetValueOrDefault((room, music));
            if (all == 0 || !taken.TryGetValue((room, music), out var weeks)) return all;
            int most = 0;
            for (int from = week - OpenWorkWeeks + 1; from <= week; from++) {
                int sum = 0;
                for (int w = from; w < from + OpenWorkWeeks; w++) sum += weeks.GetValueOrDefault(w);
                most = Math.Max(most, sum);
            }
            return all - most;
        }
        private bool OpenOn(SceneRoomProfile room, int day, int year) => year >= room.FromYear && year <= room.ThroughYear &&
            open[GameDate.StartDate.AddDays(day).DayOfWeek].Contains(room.Id) && SceneLiveEconomics.OpenOn(room, GameDate.StartDate.AddDays(day));

        /// <summary>The nights one room can give this act from a day: its open nights in a row, over at most a few dark ones.</summary>
        private List<int> Nights(SceneRoomProfile room, int music, int from, int last, int most, int year, bool name) {
            var days = new List<int>();
            for (int day = from; day <= last && days.Count < most; day++) {
                if (day - (days.Count > 0 ? days[^1] : from) > (days.Count > 0 ? LongestGap : LongestWait)) break;
                if (!OpenOn(room, day, year)) continue;
                bool full = visitors.TryGetValue((room.Id, day), out var there) && (there.Contains(music) || there.Count >= (BaseSlots(room) >= 3 ? 2 : 1));
                full |= name && names.Contains((room.Id, day));
                if (full || !name && Left(room.Id, music, FloorWeek(day)) - days.Count <= 0) { if (days.Count > 0) break; continue; }
                days.Add(day);
            }
            return days;
        }

        public RoadTour Book(SimulatedArtist act, int week) {
            int startDay = week * 7, lastDay = startDay + AiTouringService.BlockWeeks * 7 - 1;
            GameDate date = Date(Math.Max(0, startDay));
            string home = LocalScenePersistenceService.SceneIdFor(act.geography?.basePlaceId);
            if (home == null) return null;
            // None for a concert act or a comic: halls and small places still want them, if no room here does.
            var music = SceneRoomProgrammes.Of(act.primaryGenre, date.year);
            var present = act.members.Where(m => m != null && m.isActive && m.observedGoneYear == 0 &&
                m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly).ToList();
            if (present.Count == 0) return null;
            float draw = AiTouringService.DrawNow(act, week);
            string key = $"{act.artistId}|{week}";
            var (kind, aWeek) = AiTouringService.Away(act, present, draw, date.year, week, $"book|{act.artistId}|from|{week}");
            if (aWeek == 0) return null;
            bool package = kind == AiTouringService.Week.Package, known = package || draw >= KnownDraw;
            bool knowsRoad = TourRules.Temper(act).KnowHow >= .5f;
            var group = HardRoadRules.GroupOf(act);
            var tour = new RoadTour { ArtistId = act.artistId, HomeId = home, FirstWeek = week, Package = package };
            int left = aWeek * AiTouringService.BlockWeeks, day = startDay, small = 0;
            // An act that lives overseas works its own country, unless it's a name here: then it flies to New York and tours from there.
            string gate = home;
            if (ScenePlaceRegistry.Get(home)?.MarketRegionId == null) {
                if (!known || draw < HallDraw) { FillElsewhere(tour, left); return tour; }
                gate = OverseasGate; tour.CrossingMiles = OceanMiles;
            }
            string at = gate;
            double covered = 0;
            if (package && Ride() is { } bus) return bus;
            for (int step = 0; left > 0 && day <= lastDay; step++) {
                bool stand = false;
                if (known) {
                    // The small towns on the way to the next city, a night in each, with the week's nights off among them.
                    double share = CityShare(music, package);
                    int between = Math.Min(left, (int)(Math.Log(Math.Max(1e-9, 1 - RoadDraw($"between|{key}|{step}"))) / Math.Log(1 - share)));
                    small += between; left -= between; covered += between * AiTouringService.AvgMilesPerNight; day += (int)Math.Round(between * 7.0 / aWeek);
                    if (left <= 0 || day > lastDay) break;
                    stand = !package && RoadDraw($"stand|{key}|{step}") < StandShare(music);
                }
                var stop = music != null && !package && !(known && !stand && draw >= HallDraw && RoadDraw($"hall|{key}|{step}") < HallShare) ? Room(step, known) : null;
                // A small name no club can pay at the top of its bill, and no hall wants, takes the work going like anyone else.
                if (stop == null && known && draw < HallDraw && music != null && !package) stop = Room(step, false);
                if (stop != null) Take(stop, (int)music.Value);
                else if (known && (package || draw >= HallDraw)) stop = stand ? Stand(step) : Hall(step);
                if (stop == null) {
                    if (!known) break;  // Nobody wants them anywhere they can reach: the rest is small places.
                    day += 2; continue;
                }
                tour.Stops.Add(stop);
                left -= stop.Days.Count;
                day = stop.Days[^1] + 1;
                if (stop.Flown == true) continue; // Back to the car, where the tour left off.
                covered = 0;
                at = stop.PlaceId;
            }
            if (at != gate) { double back = Math.Max(0, Math.Floor(RoadMiles(at, gate) - covered)); tour.HomeMiles = (int)back; tour.HomeDriveDays = DriveDays(back); }
            FillElsewhere(tour, left + small);
            if (package) buses.Add((week, tour, 1));
            return tour;

            // A package is one bus and one bill: the acts that join in a week go where the first one's tour goes.
            RoadTour Ride() {
                int i = buses.FindIndex(b => b.Week == week && b.Acts < PackageActs);
                if (i < 0) return null;
                buses[i] = buses[i] with { Acts = buses[i].Acts + 1 };
                foreach (var s in buses[i].Tour.Stops)
                    if (s.PlaceId != home) tour.Stops.Add(new RoadStop { PlaceId = s.PlaceId, Days = s.Days.ToList(), Miles = s.Miles, DriveDays = s.DriveDays });
                // One who lives far from the end of the line gets off in time to be home.
                while (tour.Stops.Count > 0 && tour.Stops[^1].Days[^1] + DriveDays(RoadMiles(tour.Stops[^1].PlaceId, gate)) > lastDay) tour.Stops.RemoveAt(tour.Stops.Count - 1);
                if (tour.Stops.Count > 0) { double back = RoadMiles(tour.Stops[^1].PlaceId, gate); tour.HomeMiles = (int)back; tour.HomeDriveDays = DriveDays(back); }
                FillElsewhere(tour, left - tour.Stops.Sum(s => s.Days.Count));
                return tour;
            }

            // The road between two places, as this manager weighs it: one who doesn't know the road hardly looks at the map.
            // What is left of the way to a town: the nights in small places between were played along it, and their miles are paid with them.
            double Ahead(string town) => Math.Max(20, Math.Floor(RoadMiles(at, town) - covered));
            double Cost(double miles) => DriveDays(miles) + (knowsRoad ? .5 : .15) * miles / MilesADay;
            double Luck(string what) => Math.Pow(RoadDraw($"{what}|{key}"), knowsRoad ? .3 : 1);

            RoadStop Room(int step, bool name) {
                int kind = (int)music.Value;
                (double Score, RoadStop Stop) best = (0, null);
                int most = Math.Min(left, Stay(music.Value, RoadDraw($"stay|{key}|{step}")));
                foreach (string town in roadTowns) {
                    // One visit to a town on a tour; the next act along gets the other nights.
                    if (town == home || tour.Stops.Any(s => s.PlaceId == town)) continue;
                    double miles = Ahead(town), back = RoadMiles(town, gate);
                    int arrive = day + DriveDays(miles), mustLeave = lastDay - DriveDays(back);
                    if (arrive > mustLeave) continue;
                    double lost = Cost(miles) + HardRoad(town, date, group), luck = Luck($"town|{step}|{town}");
                    foreach (var room in rooms[town]) {
                        int wants = roomWork.GetValueOrDefault((room.Id, kind));
                        // A name goes wherever its music is played and the night would pay for it; anyone else only where no local can.
                        if (name ? SceneRoomProgrammes.Weight(room, music.Value, date.year) <= 0 || !CanPay(room, draw, date, AiTouringService.FeePlace(act.artistId, FloorWeek(arrive), false)) : wants == 0) continue;
                        var nights = Nights(room, kind, arrive, mustLeave, most, date.year, name);
                        // Nobody loses more days to a drive than there are nights at the end of it.
                        if (nights.Count == 0 || DriveDays(miles) > nights.Count) continue;
                        double score = luck * nights.Count / (nights.Count + lost + .15 * (nights[0] - arrive)) * (1 + .1 * Math.Min(10, wants));
                        if (score > best.Score) best = (score, new RoadStop { PlaceId = town, RoomId = room.Id, Days = nights, Headline = name ? true : null, Miles = (int)miles, DriveDays = DriveDays(miles) });
                    }
                }
                return best.Stop;
            }
            RoadStop Hall(int step) {
                (double Score, string Town, double Miles) best = (0, null, 0);
                foreach (string town in roadTowns) {
                    if (town == home || tour.Stops.Any(s => s.PlaceId == town)) continue;
                    double miles = Ahead(town);
                    if (DriveDays(miles) > 1) continue; // A single night never pays for more.
                    if (day + DriveDays(miles) > lastDay - DriveDays(RoadMiles(town, gate))) continue;
                    // Size isn't asked: one-night dates didn't follow it, Omaha and Salt Lake City had more than New York (§2.6). Big cities got stands.
                    double score = Luck($"hall-town|{step}|{town}") / (1 + Cost(miles) + HardRoad(town, date, group));
                    if (score > best.Score) best = (score, town, miles);
                }
                if (best.Town == null) return null;
                return new RoadStop { PlaceId = best.Town, Days = new() { day + DriveDays(best.Miles) }, Miles = (int)best.Miles, DriveDays = DriveDays(best.Miles) };
            }
            // A theatre week or a nightclub stand. In the diary about half ran one week, a seventh two, and the rest a few nights.
            RoadStop Stand(int step) {
                double length = RoadDraw($"stand-nights|{key}|{step}");
                int most = Math.Min(left, length < .3 ? 4 : length < .85 ? 7 : 14);
                (double Score, string Town, double Miles, int Nights, bool Flown) best = (0, null, 0, 0, false);
                var band = TourRules.NightFee(draw, date.year);
                double fee = (band.Low + band.High) / 2;
                foreach (string town in roadTowns) {
                    if (town == home || tour.Stops.Any(s => s.PlaceId == town) || !StandWork.TryGetValue(town, out double work)) continue;
                    double miles = Ahead(town);
                    // Drawn so that each town's share of the stands is its share of the work. Taking the best of (luck x work) gave nearly all to the biggest.
                    double luck = work * StandSeason(town, Date(Math.Max(0, day)).month) / -Math.Log(Math.Clamp(RoadDraw($"stand-town|{step}|{town}|{key}"), 1e-9, 1 - 1e-9));
                    // A long stand far away can be worth the fares: no days lost, and the car waits where it is.
                    double air = RoadMiles(at, town), fares = 2 * air * AiTouringService.AirFarePerMile * present.Count;
                    int flying = Math.Min(most, lastDay - DriveDays(RoadMiles(at, gate)) - day + 1);
                    if (DriveDays(miles) > 0 && flying >= LeastFlownNights && fares <= FareShare * fee * flying) {
                        double flight = luck * flying / (flying + HardRoad(town, date, group));
                        if (flight > best.Score) best = (flight, town, air, flying, true);
                    }
                    int nights = Math.Min(most, lastDay - DriveDays(RoadMiles(town, gate)) - day - DriveDays(miles) + 1);
                    if (nights < 2 || DriveDays(miles) > nights / 2) continue;
                    // Distance isn't charged again beyond the days it takes: the stands counted in StandWork were won against it already.
                    double score = luck * nights / (nights + DriveDays(miles) + HardRoad(town, date, group));
                    if (score > best.Score) best = (score, town, miles, nights, false);
                }
                if (best.Town == null) return null;
                int drive = best.Flown ? 0 : DriveDays(best.Miles);
                return new RoadStop { PlaceId = best.Town, Days = Enumerable.Range(day + drive, best.Nights).ToList(), Miles = (int)best.Miles, DriveDays = drive, Flown = best.Flown ? true : null };
            }
        }

        /// <summary>The block's other nights, in the lightest weeks first and never on a night already played or lost to the drive.</summary>
        private static void FillElsewhere(RoadTour tour, int nights) {
            var busy = new bool[AiTouringService.BlockWeeks * 7];
            int start = tour.FirstWeek * 7;
            void Mark(int day) { if (day >= start && day < start + busy.Length) busy[day - start] = true; }
            foreach (var stop in tour.Stops) {
                foreach (int day in stop.Days) Mark(day);
                for (int d = 1; d <= stop.DriveDays; d++) Mark(stop.Days[0] - d);
            }
            for (int d = 0; d < tour.HomeDriveDays; d++) Mark(start + busy.Length - 1 - d);
            var free = Enumerable.Range(0, AiTouringService.BlockWeeks).Select(w => 7 - busy.Skip(w * 7).Take(7).Count(b => b)).ToArray();
            for (; nights > 0; nights--) {
                int week = Enumerable.Range(0, free.Length).OrderByDescending(w => free[w]).ThenBy(w => w).First();
                if (free[week] == 0) break;
                free[week]--; tour.Elsewhere[week]++;
            }
        }
    }
}
