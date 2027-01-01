using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

/// <summary>World-owned bookings and performance facts. No births, roster/activation writes, global draws,
/// national cash transfers or extra development rewards. Calendar reads return detached snapshots.</summary>
public static partial class LocalSceneRoomService {
    private static SceneRoomSaveData state;
    private static SceneRoomSaveData previous;
    private static bool restoring;
    private static readonly Dictionary<string, SceneWorkAccount> work = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, SceneRoomStanding> standing = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, List<SceneRoomStanding>> standingByArtist = new(StringComparer.Ordinal);
    private static readonly Dictionary<(string RoomId, string PersonId), SceneHouseBandStanding> houseStanding = new();
    private static readonly Dictionary<int, Dictionary<string, (float Hours, float Pay)>> backing = new();
    private static Dictionary<string, RoomBackingContinuationSaveData> restoringBacking, previousBacking;
    private static readonly Dictionary<string, int> actShows = new(StringComparer.Ordinal);
    private static readonly Dictionary<(string ArtistId, Genre Genre, int Year, int Index), string> originalTitleCache = new();
    private static ulong originalTitleSeed = ulong.MaxValue;
    private static SceneRoomSaveData State => state ??= new();

    private const int LookupStartYear = 1960, LookupEndYear = 1969, LookupDays = 3653;
    private static readonly DateTime Epoch = new(1960, 1, 1);
    private static readonly int[] MonthDaysCommon = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    private static readonly int[] MonthDaysLeap = { 31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    private static readonly int[] YearStartDays = BuildYearStartDays();
    private static readonly int[] MonthOffsetsCommon = BuildMonthOffsets(MonthDaysCommon);
    private static readonly int[] MonthOffsetsLeap = BuildMonthOffsets(MonthDaysLeap);
    private static readonly (GameDate[] Dates, DayOfWeek[] Weekdays) DateTables = BuildDateLookup();
    private static readonly GameDate[] DateLookup = DateTables.Dates;
    private static readonly DayOfWeek[] DayOfWeekLookup = DateTables.Weekdays;
    private static int[] BuildYearStartDays() {
        var starts = new int[LookupEndYear - LookupStartYear + 1];
        int day = 0;
        for (int y = LookupStartYear; y <= LookupEndYear; y++) {
            starts[y - LookupStartYear] = day;
            day += DateTime.IsLeapYear(y) ? 366 : 365;
        }
        return starts;
    }
    private static int[] BuildMonthOffsets(int[] days) {
        var offsets = new int[12];
        int sum = 0;
        for (int m = 0; m < 12; m++) { offsets[m] = sum; sum += days[m]; }
        return offsets;
    }
    private static (GameDate[] Dates, DayOfWeek[] Weekdays) BuildDateLookup() {
        var dates = new GameDate[LookupDays];
        var weekdays = new DayOfWeek[LookupDays];
        for (int i = 0; i < LookupDays; i++) {
            var d = GameDate.StartDate.AddDays(i);
            dates[i] = d;
            weekdays[i] = d.DayOfWeek;
        }
        return (dates, weekdays);
    }
    public static int Day(GameDate date) {
        int yi = date.year - LookupStartYear;
        int mi = date.month - 1;
        if ((uint)yi < (uint)YearStartDays.Length && (uint)mi < 12u) {
            bool leap = yi == 0 || yi == 4 || yi == 8; // 1960, 1964, 1968
            int maxDay = (leap ? MonthDaysLeap : MonthDaysCommon)[mi];
            if ((uint)(date.day - 1) < (uint)maxDay)
                return YearStartDays[yi] + (leap ? MonthOffsetsLeap : MonthOffsetsCommon)[mi] + (date.day - 1);
        }
        return (int)(new DateTime(date.year, date.month, date.day) - Epoch).TotalDays;
    }
    public static GameDate Date(int day) => (uint)day < (uint)DateLookup.Length ? DateLookup[day] : GameDate.StartDate.AddDays(day);
    private static DayOfWeek Weekday(int day) => (uint)day < (uint)DayOfWeekLookup.Length ? DayOfWeekLookup[day] : GameDate.StartDate.AddDays(day).DayOfWeek;
    internal static T Copy<T>(T value) => value == null ? default : JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
    private static double Draw(string key) => LocalSceneIdentityService.AssignmentUnit(LocalSceneIdentityService.KeyedSeed, "room-v1|" + key);
    private static string WorkKey(string artist, string person, int year) => $"{year}|{artist}|{person}";
    private static string StandingKey(string room, string artist) => room + "|" + artist;
    private static void IndexStanding(SceneRoomStanding row) {
        if (!standingByArtist.TryGetValue(row.ArtistId, out var list)) standingByArtist[row.ArtistId] = list = new();
        list.Add(row);
    }
    public static bool Eligible(SimulatedArtist act, SceneRoomProfile room, int day) =>
        CanAppear(act, room, day) && room.Plays(act.primaryGenre, Date(day).year);
    /// <summary>With teen hops a room can stop putting a music on (a save made before them), and a night already booked still stands.</summary>
    private static bool KeepsBooking(SimulatedArtist act, SceneRoomProfile room, int day) =>
        SceneRoomProgrammes.TeenHops ? CanAppear(act, room, day) : Eligible(act, room, day);
    /// <summary>Everything but the room's music: the act is in town, free, and has somebody to put on stage.</summary>
    private static bool CanAppear(SimulatedArtist act, SceneRoomProfile room, int day) {
        if (room == null || !InTown(act, room.PlaceId, day)) return false;
        // One body, one place: an act out on a tour plays no rooms at home.
        if (act.isPlayerOwned && PlayerDesk.Instance?.RoadBlock(act.artistId, day) != null) return false;
        int year = Date(day).year;
        if (year < room.FromYear || year > room.ThroughYear) return false;
        return StagePeople(act).Length > 0;
    }
    private static string[] StagePeople(SimulatedArtist a) => a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active)
        .Select(m => m.personId).Where(id => !string.IsNullOrEmpty(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();

    public static void EnsureCalendar(GameDate date) => EnsureCalendarCore(date);
    private static bool EnsureCalendarCore(GameDate date) {
        if (!LocalScenes.Rooms || restoring) return false;
        int today = Day(date);
        if (today < 0) return false;
        int current = today / 7;
        CancelFrozenPast(today);
        // This only reconciles at the world-week boundary, never scans the registry per room/day.
        LocalScenePersistenceService.Advance(ChartManager.Instance?.GetCurrentChartWeek() ?? 0, date.year);
        if (State.LastScheduledWeek >= current + 1) return false;
        // A legacy save starts now, without inventing past performances or awards.
        int first = Math.Max(current, State.LastScheduledWeek + 1);
        int beforeBills = State.Bills.Count;
        for (int week = first; week <= current + 1; week++) { RouteTours(week, today); Schedule(week, today); }
        bool added = State.Bills.Count > beforeBills;
        State.LastScheduledWeek = current + 1;
        State.Bills.RemoveAll(b => b.Day < current * 7 && b.Status != SceneBillStatus.Scheduled);
        State.Engagements.RemoveAll(e => e.ThroughDay < current * 7);
        State.Bills.RemoveAll(b => b.Day < current * 7 && b.Status == SceneBillStatus.Scheduled && State.LastResolvedDay >= b.Day);
        return added;
    }
    /// <summary>The world books its opening fortnight before the player's label exists, so its clubs keep the hours of a world nobody walks
    /// around in (five o'clock) while every later week opens them at eight (<see cref="SceneRoomCatalog.HasNightHours"/>). A label founded before
    /// anything has been played books the fortnight again. Keyed draws; the pre-rolled history stays.</summary>
    public static void RebookOpeningForPlayer(GameDate date) {
        if (!LocalScenes.Rooms || restoring || PlayerDesk.Instance?.ShowsFatigue != true || State.LastResolvedDay >= 0 ||
            State.CompletedPerformances > 0 || State.Bills.Any(b => b.Status != SceneBillStatus.Scheduled)) return;
        State.Bills.Clear(); State.Engagements.Clear();
        State.LastScheduledWeek = Day(date) / 7 - 1;
        State.OpenWork?.RemoveAll(o => o.Week > State.LastScheduledWeek); // Counted again with the new bills.
        EnsureCalendar(date);
    }
    // Floor, so a pre-rolled day before the start belongs to the term that ends at the start, not to term 0.
    private static int Term(int day) => day >= 0 ? day / 91 : (day - 90) / 91;
    /// <param name="asOfDay">Pre-roll only: book the past with the world as it stands on this day (see Prewarm).</param>
    private static void Schedule(int week, int earliestDay, int? asOfDay = null) {
        bool cacheReads = StartupCaches.Enabled;
        standardsBases.Clear();
        heardWeights.Clear();
        ulong currentSeed = LocalSceneIdentityService.KeyedSeed;
        if (originalTitleSeed != currentSeed) { originalTitleCache.Clear(); originalTitleSeed = currentSeed; }
        var billed = cacheReads ? State.Bills.Select(b => (b.RoomId, b.Day)).ToHashSet() : null;
        var lineups = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var setPools = new Dictionary<(SimulatedArtist Artist, int Year), SongComposition[]>();
        var presence = new Dictionary<(SimulatedArtist Artist, string Place, int Day), bool>();
        // What each room plays that year, by genre: asked once per room, not per act.
        var plays = new Dictionary<(string Room, Genre Genre, int Year), bool>();
        bool RoomPlays(SceneRoomProfile room, Genre genre, int year) {
            if (!plays.TryGetValue((room.Id, genre, year), out bool yes)) plays.Add((room.Id, genre, year), yes = room.Plays(genre, year));
            return yes;
        }
        var engagementsByRoom = State.Engagements.GroupBy(e => e.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        string[] PeopleFor(SimulatedArtist act) {
            if (!cacheReads) return StagePeople(act);
            if (!lineups.TryGetValue(act.artistId, out var people)) lineups.Add(act.artistId, people = StagePeople(act));
            return people;
        }
        bool EligibleForRoom(SimulatedArtist act, SceneRoomProfile room, int day) {
            if (!cacheReads) return Eligible(act, room, day);
            if (act == null || room == null) return false;
            var presenceKey = (act, room.PlaceId, day);
            if (!presence.TryGetValue(presenceKey, out bool present)) {
                present = InTown(act, room.PlaceId, day);
                presence.Add(presenceKey, present);
            }
            if (!present) return false;
            int year = Date(day).year;
            if (year < room.FromYear || year > room.ThroughYear) return false;
            return RoomPlays(room, act.primaryGenre, year) && PeopleFor(act).Length > 0;
        }
        // A town's acts that can take the stage on a day, with their genre: what EligibleForRoom tests,
        // less the room's own years and programme. Every room in the town reads the one list, in MembersOf order.
        // Presence is weekly, so the town's present acts are found once per week and each day only drops the acts
        // whose planned move has begun (the departures snapshot; scheduling moves no one).
        var townActs = new Dictionary<(string Place, int Day), SimulatedArtist[]>();
        var townWeekActs = new Dictionary<(string Place, int Week), SimulatedArtist[]>();
        var departures = cacheReads ? SceneEcosystemService.PlannedDepartures() : null;
        SimulatedArtist[] MembersForRoom(SceneRoomProfile room, int day) {
            if (!cacheReads) return LocalScenePersistenceService.MembersOf(room.PlaceId)
                .Select(ArtistManager.Instance.GetArtist).Where(a => EligibleForRoom(a, room, day)).ToArray();
            int year = Date(day).year;
            if (!townActs.TryGetValue((room.PlaceId, day), out var acts)) {
                if (!townWeekActs.TryGetValue((room.PlaceId, day / 7), out var present)) {
                    var stage = new List<SimulatedArtist>();
                    foreach (string artistId in LocalScenePersistenceService.MembersOf(room.PlaceId)) {
                        var candidate = ArtistManager.Instance.GetArtist(artistId);
                        if (candidate != null && !AwayInWeek(candidate, week) && LocalScenePersistenceService.Present(candidate, room.PlaceId, day / 7) &&
                            PeopleFor(candidate).Length > 0) stage.Add(candidate);
                    }
                    townWeekActs.Add((room.PlaceId, day / 7), present = stage.ToArray());
                }
                var list = new List<SimulatedArtist>(present.Length);
                foreach (var act in present) {
                    if (act.artistId != null && departures.TryGetValue(act.artistId, out int departure) && day >= departure) continue;
                    list.Add(act);
                }
                townActs.Add((room.PlaceId, day), acts = list.ToArray());
            }
            if (year < room.FromYear || year > room.ThroughYear) return Array.Empty<SimulatedArtist>();
            var members = new List<SimulatedArtist>(acts.Length);
            foreach (var act in acts) if (RoomPlays(room, act.primaryGenre, year)) members.Add(act);
            return members.ToArray();
        }
        var reservations = new HashSet<(int Day, int Hour, string Person)>();
        var personPlaces = new Dictionary<(int Day, string Person), string>();
        var actPlaces = new Dictionary<(int Day, string Artist), string>();
        // Each person's and act's sets by day, for a second room (WorkingWeek). Only kept when double rooms are on.
        var actSets = new Dictionary<(int Day, string Id), List<DaySet>>();
        var personSets = new Dictionary<(int Day, string Id), List<DaySet>>();
        bool doubles = LocalScenes.DoubleRooms, workingWeek = LocalScenes.DayJobs || doubles;
        var visits = VisitsIn(week);
        bool playerNight = !asOfDay.HasValue && PlayerDesk.Instance?.ShowsFatigue == true;
        void Track(SceneBill b, SceneAppearance slot) {
            AddDaySet(actSets, (b.Day, slot.ArtistId), new(b.RoomId, slot.ArtistId, slot.StartHour, slot.EndHour, false));
            foreach (string person in slot.PersonIds) AddDaySet(personSets, (b.Day, person), new(b.RoomId, slot.ArtistId, slot.StartHour, slot.EndHour, false));
            if (slot.BackingPersonIds != null)
                foreach (string person in slot.BackingPersonIds) AddDaySet(personSets, (b.Day, person), new(b.RoomId, slot.ArtistId, slot.StartHour, slot.EndHour, true));
        }
        foreach (var bill in State.Bills) foreach (var slot in bill.Appearances) {
            foreach (string person in slot.PersonIds) {
                personPlaces[(bill.Day, person)] = bill.RoomId;
                for (int h = slot.StartHour; h < slot.EndHour; h++) reservations.Add((bill.Day, h, person));
            }
            if (slot.BackingPersonIds != null)
                foreach (string person in slot.BackingPersonIds) {
                    personPlaces[(bill.Day, person)] = bill.RoomId;
                    for (int h = slot.StartHour; h < slot.EndHour; h++) reservations.Add((bill.Day, h, person));
                }
            actPlaces[(bill.Day, slot.ArtistId)] = bill.RoomId;
            if (doubles) Track(bill, slot);
        }
        var engaged = workingWeek ? new HashSet<string>(StringComparer.Ordinal) : null;
        var regularIds = new HashSet<string>(StringComparer.Ordinal);
        for (int day = Math.Max(week * 7, earliestDay); day < week * 7 + 7 && Date(day) <= GameDate.EndDate; day++) {
            GameDate date = Date(day);
            DayOfWeek dow = Weekday(day);
            // Acts holding a standing engagement today: full-time by that alone (WorkingWeek).
            if (engaged != null) {
                engaged.Clear();
                for (int i = 0; i < State.Engagements.Count; i++) {
                    var e = State.Engagements[i];
                    if (e.StartDay <= day && e.ThroughDay >= day) engaged.Add(e.ArtistId);
                }
            }
            foreach (var room in SceneRoomCatalog.RoomsByDayOfWeek(dow)) {
                if (cacheReads ? billed.Contains((room.Id, day)) : State.Bills.Any(b => b.RoomId == room.Id && b.Day == day)) continue;
                // A young coffeehouse is dark that night, unless a night was promised before its hours changed.
                if (!SceneLiveEconomics.OpenOn(room, date) && !(HasBookings && State.Bookings.Any(b => b.RoomId == room.Id && b.Day == day && b.Status == SceneBillStatus.Scheduled))) continue;
                string id = $"{room.Id}:{day}";
                int slots = SceneEcosystemService.Slots(room, day);
                int opening = playerNight && SceneRoomCatalog.HasNightHours(room, dow)
                    ? SceneRoomCatalog.NightOpeningHour : room.OpenHour;
                // A funded program's extra set runs past the room's usual close.
                var bill = new SceneBill { Id = id, RoomId = room.Id, Day = day, Year = date.year,
                    StartHour = opening, EndHour = Math.Max(room.CloseHour, opening + slots) };
                var members = asOfDay.HasValue ? AtHomeThen(EligibleBefore(room, day, asOfDay.Value), week) : MembersForRoom(room, day);
                int term = Term(day);
                if (!engagementsByRoom.TryGetValue(room.Id, out var roomEngagements))
                    engagementsByRoom.Add(room.Id, roomEngagements = new());
                SurrenderNationalEngagements(roomEngagements, day);
                if (SceneRoomProgrammes.TeenHops) EndMisfitEngagements(room, roomEngagements, day);
                regularIds.Clear();
                for (int i = 0; i < roomEngagements.Count; i++) {
                    var e = roomEngagements[i];
                    if (e.StartDay <= day && e.ThroughDay >= day) regularIds.Add(e.ArtistId);
                }
                bool rotation = LocalScenes.RoomRotation;
                if (rotation) {
                    int firstNewEngagement = State.Engagements.Count;
                    OfferEngagements(room, day, members, regularIds, asOfDay.HasValue);
                    for (int i = firstNewEngagement; i < State.Engagements.Count; i++) roomEngagements.Add(State.Engagements[i]);
                }
                engaged?.UnionWith(regularIds);
                List<Visit> visiting = null;
                visits?.TryGetValue((room.Id, day), out visiting);
                bool regularHome = visiting != null && members.Any(a => regularIds.Contains(a.artistId));
                var drawOf = visiting == null ? null : DrawOf(room, day, slots, visiting, regularHome);
                var candidates = rotation ? NightOrder(room, day, members, regularIds, asOfDay.HasValue, () => drawOf == null ? bill.Appearances.Count : drawOf(bill.Appearances.Count)) : members.OrderBy(a => regularIds.Contains(a.artistId) ? 0 : 1)
                    .ThenBy(a => Draw($"engagement|{room.Id}|{term}|{a.artistId}"))
                    .ThenBy(a => a.artistId, StringComparer.Ordinal);
                if (HasBookings) candidates = WithBookedActs(room, day, candidates, regularIds);   // early-game §6.3; never in AI-only worlds
                if (visiting != null)
                    candidates = WithVisitors(room, day, slots, candidates, visiting, regularHome, drawOf, () => bill.Appearances.Count);
                foreach (var act in candidates) {
                    if (bill.Appearances.Count == slots) break;
                    Visit visit = visiting?.Find(v => v.Act == act);
                    bool fullTime = workingWeek && FullTime(act, engaged);
                    // A day-job act plays weekends (WorkingWeek).
                    if (visit == null && !FitsWorkingWeek(act, room, day, fullTime)) continue;
                    string[] people = PeopleFor(act);
                    // Rotation books the top of the bill first, so it fills the night from the closing set back.
                    int hour = rotation ? opening + slots - 1 - bill.Appearances.Count : opening + bill.Appearances.Count;
                    // No cross-city teleporting or shared-musician overlap. Without double rooms a performer's whole
                    // day stays in one room; with them, a full-time act may cross town to one more room (WorkingWeek).
                    if (doubles ? people.Any(p => reservations.Contains((day, hour, p))) ||
                            !DayAllows(act, room, day, hour, people, fullTime, actSets, personSets)
                        : actPlaces.TryGetValue((day, act.artistId), out var ar) && ar != room.Id ||
                        people.Any(p => reservations.Contains((day, hour, p)) ||
                            personPlaces.TryGetValue((day, p), out var pr) && pr != room.Id)) continue;
                    // Rotation: only an earned engagement makes a regular (OfferEngagements); otherwise booking confers one.
                    bool regular = rotation ? regularIds.Contains(act.artistId) : Regular(act, room);
                    if (!rotation && regular && !regularIds.Contains(act.artistId)) {
                        var engagement = new SceneEngagement { RoomId = room.Id, ArtistId = act.artistId, StartDay = day, ThroughDay = (term + 1) * 91 - 1 };
                        State.Engagements.Add(engagement); roomEngagements.Add(engagement);
                    }
                    var backers = SceneHouseBandService.Needs(act, room)
                        ? SceneHouseBandService.Pick(room, act, day, hour, people, personPlaces, reservations, HouseShows) : null;
                    bill.Appearances.Add(new() { ArtistId = act.artistId, PersonIds = people.ToList(), StartHour = hour, EndHour = hour + 1,
                        Role = bill.Appearances.Count == 0 ? "opening set" : "closing set", Residency = regular,
                        Set = asOfDay.HasValue ? new() : SetFor(act, id, date.year, setPools), BackingPersonIds = backers?.Count > 0 ? backers : null,
                        Visitor = visit != null ? true : null, Headliner = visit?.Headline == true ? true : null });
                    actPlaces[(day, act.artistId)] = room.Id;
                    foreach (string person in people) { reservations.Add((day, hour, person)); personPlaces[(day, person)] = room.Id; }
                    if (backers != null)
                        foreach (string person in backers) { reservations.Add((day, hour, person)); personPlaces[(day, person)] = room.Id; }
                    // A player crossing town to a second room is nobody's house band today: backers stay in one room.
                    if (doubles && actSets.TryGetValue((day, act.artistId), out var earlier) && earlier.Any(x => x.RoomId != room.Id))
                        foreach (string person in people) personPlaces[(day, person)] = SecondRoom;
                }
                if (RoadDiary && rotation && room.IsPerformance) CountOpenWork(bill, room, week, slots, asOfDay, drawOf, members, a =>
                    !actPlaces.ContainsKey((day, a.artistId)) && FitsWorkingWeek(a, room, day, workingWeek && FullTime(a, engaged)));
                if (visiting != null) RegularOpens(bill, day, actSets);
                if (rotation) {
                    // Filled from the top of the bill back: close any gap at the start, then list in running order.
                    int shift = slots - bill.Appearances.Count;
                    // But an act coming from another room keeps its hour to cross town.
                    if (doubles && shift > 0) foreach (var slot in bill.Appearances)
                        if (actSets.TryGetValue((day, slot.ArtistId), out var played))
                            foreach (var set in played.Where(x => x.RoomId != room.Id && x.End <= slot.StartHour))
                                shift = Math.Min(shift, Math.Max(0, slot.StartHour - set.End - TravelHours));
                    foreach (var slot in bill.Appearances) { slot.StartHour -= shift; slot.EndHour -= shift; }
                    bill.Appearances = bill.Appearances.OrderBy(a => a.StartHour).ToList();
                    for (int i = 0; i < bill.Appearances.Count; i++)
                        bill.Appearances[i].Role = i == 0 ? "opening set" : i == bill.Appearances.Count - 1 ? "closing set" : "middle set";
                }
                else if (bill.Appearances.Count == 3) bill.Appearances[1].Role = "middle set";
                // Final hours, after the running order closes up: what a second room's travel gap is measured against.
                if (doubles) foreach (var slot in bill.Appearances) Track(bill, slot);
                // Live shows only: pre-rolled history (PriorShows) is not a live draw.
                int prior = 0;
                for (int i = 0; i < bill.Appearances.Count; i++)
                    if (standing.TryGetValue(StandingKey(room.Id, bill.Appearances[i].ArtistId), out var s)) prior += Math.Min(12, s.Shows);
                bill.Capacity = SceneLiveEconomics.Capacity(room);
                // The room's crowd, not a crowd per act: past two acts, more sets do not draw more people (keeps the
                // live-cal-v1 fill), and the acts' standing counts as their average, scaled to two acts.
                int drawing = rotation ? Math.Min(2, bill.Appearances.Count) : bill.Appearances.Count;
                double standingDraw = rotation && bill.Appearances.Count > 0 ? .01 * prior * drawing / bill.Appearances.Count : .01 * prior;
                // Followers in the room's region come to see their act (CelebrityFanbaseDesign.md §2.4; causal only, else 0).
                int followers = FollowersFor(bill, room);
                GameDate billDate = Date(day);
                float venueSeason = MarketSeasonality.GetVenueAttendanceMultiplier(billDate.year, billDate.month, liveTick: true);
                bill.ExpectedAudience = bill.Appearances.Count == 0 ? 0 : Math.Min(bill.Capacity,
                    Math.Max(0, (int)(bill.Capacity * (.30 + .15 * drawing + standingDraw) * venueSeason) + followers));
                if (visiting != null) ExpectName(bill, venueSeason, week);
                if (HasBookings) PlaceBookings(bill, room);
                State.Bills.Add(bill);
                billed?.Add((room.Id, day));
            }
        }
        var bills = State.Bills;
        for (int i = 1; i < bills.Count; i++) {
            var prev = bills[i - 1];
            var cur = bills[i];
            if (cur.Day < prev.Day || cur.Day == prev.Day && StringComparer.Ordinal.Compare(cur.RoomId, prev.RoomId) < 0) {
                bills.Sort((a, b) => {
                    int cmp = a.Day.CompareTo(b.Day);
                    return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(a.RoomId, b.RoomId);
                });
                break;
            }
        }
    }
    private static int FollowersFor(SceneBill bill, SceneRoomProfile room) {
        if (!MediaFollowerDemand.Causal || ScenePlaceRegistry.Get(room.PlaceId)?.MarketRegionId is not string fanRegion) return 0;
        int followers = 0;
        foreach (var slot in bill.Appearances) {
            if (BandLife.LiveFans && ArtistManager.Instance?.GetArtist(slot.ArtistId) is { isPlayerOwned: true } mine && PlayerDesk.Instance is { } desk) {
                var turnout = desk.LiveTurnout(mine, room.PlaceId, LiveAudience.Of(room.Kind), bill.Day);
                followers += turnout.Came + turnout.Friends;
            } else followers += MediaAtmosphereService.FollowerLiveHeads(slot.ArtistId, fanRegion);
        }
        return followers;
    }
    /// <summary>World creation only: the opening calendar is drawn before the acts' followings exist, so its crowds are missing
    /// them. Called once, right after the followings are made.</summary>
    public static void CountOpeningFollowers() {
        if (!LocalScenes.Rooms || restoring) return;
        foreach (var bill in State.Bills.Where(b => b.Status == SceneBillStatus.Scheduled && b.Appearances.Count > 0))
            if (SceneRoomCatalog.Get(bill.RoomId) is { } room)
                bill.ExpectedAudience = Math.Min(bill.Capacity, bill.ExpectedAudience + FollowersFor(bill, room));
    }
    // The genre-and-family standards in effect for a year, first copy of each songId in catalogue order.
    // Shared by every act of that genre in one scheduling pass (cleared by Schedule; the count check
    // also catches a catalogue that grows mid-pass). Filtering per act after deduplicating keeps the
    // same songs only when a repeated songId is the same object, so any other catalogue returns null
    // and the caller uses the original per-act filter.
    private static readonly Dictionary<(Genre, GenreFamily, int), (int Genre, int Family, int Extra, SongComposition[] Songs)> standardsBases = new();
    private static int LiveCoverFallbackCount(Genre genre) {
        int count = CompositionCatalogService.GetCoverableHitsForGenre(genre).Count;
        foreach (GenreFamily src in SongMaterialSelectionService.CoverSourceFamilies(genre))
            count += CompositionCatalogService.GetStandardsForFamily(src).Count + CompositionCatalogService.GetCoverableHitsForFamily(src).Count;
        return count;
    }
    private static IEnumerable<SongComposition> LiveCoverFallback(Genre genre) {
        foreach (var s in CompositionCatalogService.GetCoverableHitsForGenre(genre)) yield return s;
        foreach (GenreFamily src in SongMaterialSelectionService.CoverSourceFamilies(genre)) {
            foreach (var s in CompositionCatalogService.GetStandardsForFamily(src)) yield return s;
            foreach (var s in CompositionCatalogService.GetCoverableHitsForFamily(src)) yield return s;
        }
    }
    private static SongComposition[] StandardsBasis(Genre genre, GenreFamily family, int year) {
        var byGenre = CompositionCatalogService.GetStandardsForGenre(genre);
        var byFamily = CompositionCatalogService.GetStandardsForFamily(family);
        if (standardsBases.TryGetValue((genre, family, year), out var hit) && hit.Genre == byGenre.Count && hit.Family == byFamily.Count &&
            (hit.Extra < 0 || hit.Extra == LiveCoverFallbackCount(genre)))
            return hit.Songs;
        var first = new Dictionary<string, SongComposition>(byGenre.Count + byFamily.Count, StringComparer.Ordinal);
        var songs = new List<SongComposition>();
        bool sameObjects = true;
        void AddSource(IEnumerable<SongComposition> source) {
            foreach (var s in source) {
                if (s == null || s.originYear > year) continue;
                if (s.songId == null) { sameObjects = false; continue; }
                if (first.TryGetValue(s.songId, out var earlier)) { sameObjects &= ReferenceEquals(earlier, s); continue; }
                first.Add(s.songId, s); songs.Add(s);
            }
        }
        AddSource(byGenre);
        AddSource(byFamily);
        int extra = -1;
        // Genres with no primary standards (e.g. early Rock & Roll) fall back to coverable hits and source families
        // so live bills don't collapse to 0- or 1-song sets.
        if (songs.Count < 4) {
            extra = LiveCoverFallbackCount(genre);
            AddSource(LiveCoverFallback(genre));
        }
        var result = sameObjects ? songs.ToArray() : null;
        standardsBases[(genre, family, year)] = (byGenre.Count, byFamily.Count, extra, result);
        return result;
    }
    private static List<SceneSetSong> SetFor(SimulatedArtist artist, string bill, int year,
            Dictionary<(SimulatedArtist Artist, int Year), SongComposition[]> pools) {
        // Scheduling commits no compositions or lineup changes. Reuse membership
        // within this one scheduling pass; each bill still draws its own order.
        var key = (artist, year);
        ulong prefix = LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.BeginAssignment(LocalSceneIdentityService.KeyedSeed), $"room-v1|set|{bill}|{artist.artistId}|".AsSpan());
        double Keyed(string tag) => LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(prefix, tag.AsSpan()));
        // Four to seven numbers; how many are their own goes with their writing and their genre's habit.
        int size = MinSetSongs + (int)(Keyed("size") * (MaxSetSongs - MinSetSongs + 1));
        int originals = artist.songwritingAbility > .3f ? Math.Clamp(LiveRepertoire.OriginalCount(artist, year, size), 1, size - 1) : 0;
        int covers = size - originals;
        SongComposition[] picked = null;
        if (!pools.TryGetValue(key, out var pool)) {
            GenreFamily family = GenreCatalog.Get(GenreCatalog.MapLegacy(artist.primaryGenre, year)).Family;
            var basis = StandardsBasis(artist.primaryGenre, family, year);
            // Most acts can play most of the pool live, so draw straight from it and skip what they can't play; the
            // filtered pool is built (and kept for the pass) only when the draw keeps missing.
            if (basis != null) picked = KeyedEligibleSample(basis, covers, prefix, artist);
            if (picked == null) {
                if (basis != null) {
                    pool = basis.Where(s => LiveRepertoire.EligibleLive(s, artist)).ToArray();
                } else {
                    var direct = CompositionCatalogService.GetStandardsForGenre(artist.primaryGenre)
                        .Concat(CompositionCatalogService.GetStandardsForFamily(family))
                        .Where(s => s != null && s.originYear <= year && LiveRepertoire.EligibleLive(s, artist))
                        .DistinctBy(s => s.songId).ToList();
                    if (direct.Count < MaxSetSongs)
                        direct = direct.Concat(LiveCoverFallback(artist.primaryGenre)
                            .Where(s => s != null && s.originYear <= year && LiveRepertoire.EligibleLive(s, artist)))
                            .DistinctBy(s => s.songId).ToList();
                    pool = direct.ToArray();
                }
                pools.Add(key, pool);
            }
        }
        var songs = (picked ?? KeyedSample(pool, covers, prefix))
            .Select(s => new SceneSetSong { SongId = s.songId, Title = s.title, Genre = s.primaryGenre, ContentContext = s.contentContext }).ToList();
        // Their own numbers go wherever they like in the running order, not always first.
        for (int i = 0; i < originals; i++) {
            var titleKey = (artist.artistId, artist.primaryGenre, year, i);
            if (!originalTitleCache.TryGetValue(titleKey, out string title)) {
                title = OriginalTitle(artist, year, i);
                if (NameGenerator.Instance != null) originalTitleCache[titleKey] = title;
            }
            songs.Insert(Math.Min(songs.Count, (int)(Keyed("at|" + i) * (songs.Count + 1))), new() { Title = title, Genre = artist.primaryGenre, Original = true });
        }
        return songs;
    }
    private const int MinSetSongs = 4, MaxSetSongs = 7;
    /// <summary>What a number on a set is called: their own, a standard everybody plays, or a cover of somebody's record.
    /// One rule for the club, the notebook and the songbook.</summary>
    internal static string SetSongTag(SceneSetSong song, int year) => song.Original ? "their own"
        : string.IsNullOrEmpty(song.SongId) || CompositionCatalogService.GetSong(song.SongId)?.EstablishedAsOf(year) != false ? "standard" : "cover";
    /// <summary>A bill's covers: <paramref name="count"/> songs drawn uniformly without replacement, keyed on the bill and act.
    /// It used to rank the whole pool by a keyed hash and keep the lowest three, which is the same uniform draw but hashed
    /// every standard in the genre and family per bill (a 1969 pool runs to thousands). This draws only the indices.</summary>
    private static SongComposition[] KeyedSample(SongComposition[] pool, int count, ulong prefix) {
        if (pool.Length <= count)
            return StableSmallSelection.Take(pool, count,
                s => LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(prefix, s.songId.AsSpan())), Comparer<double>.Default);
        var picked = new SongComposition[count];
        Span<int> chosen = stackalloc int[count];
        Span<char> tag = stackalloc char[3];
        for (int k = 0; k < count; k++) {
            int index = 0;
            for (int attempt = 0; ; attempt++) {
                tag[0] = '#'; tag[1] = (char)k; tag[2] = (char)attempt;
                index = (int)(LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(prefix, tag)) * pool.Length);
                if (chosen[..k].IndexOf(index) < 0) break;
            }
            chosen[k] = index; picked[k] = pool[index];
        }
        return picked;
    }
    /// <summary>The same uniform draw as <see cref="KeyedSample"/> over the songs <paramref name="artist"/> can play live,
    /// taken from the unfiltered pool by rejection: an unplayable or repeated index is drawn again. Every playable song
    /// is equally likely on every draw, so giving up (null) after <see cref="SetRejectionLimit"/> misses, which happens
    /// when few songs are playable, leaves the draw uniform too; the caller then filters the pool.</summary>
    private static SongComposition[] KeyedEligibleSample(SongComposition[] pool, int count, ulong prefix, SimulatedArtist artist) {
        if (pool.Length < count * 4) return null;
        var picked = new SongComposition[count];
        Span<int> chosen = stackalloc int[count];
        Span<char> tag = stackalloc char[3];
        int misses = 0;
        for (int k = 0; k < count; k++) {
            for (int attempt = 0; ; attempt++) {
                if (misses >= SetRejectionLimit) return null;
                tag[0] = '$'; tag[1] = (char)k; tag[2] = (char)attempt;
                int index = (int)(LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(prefix, tag)) * pool.Length);
                if (chosen[..k].IndexOf(index) >= 0 || !LiveRepertoire.EligibleLive(pool[index], artist)) { misses++; continue; }
                chosen[k] = index; picked[k] = pool[index];
                break;
            }
        }
        return picked;
    }
    private const int SetRejectionLimit = 24;
    /// <summary>The title of a scene act's own unrecorded song: keyed on the act, the year and its place in the act's own
    /// material, so every bill and every read names the same song the same way, and drawing it moves no title stream.</summary>
    internal static string OriginalTitle(SimulatedArtist artist, int year, int index = 0) =>
        NameGenerator.Instance?.KeyedSongTitle(artist.primaryGenre, year, $"scene-original|{artist.artistId}|{year}|{index}") ?? "Their own song";
    /// <summary>Called by the clock, independently of visits. Resolve each shared fact exactly once.</summary>
    public static void Advance(GameDate date, int hour) {
        if (!LocalScenes.Rooms || restoring) return;
        SceneEcosystemService.Advance(date);
        int day = Day(date);
        AdvanceConversations(day, hour * 60 + (hour == TimeManager.Instance?.CurrentHour ? TimeManager.Instance.CurrentMinute : 0));
        if (day < 0 || day < State.LastResolvedDay || day == State.LastResolvedDay && hour <= State.LastResolvedHour) return;
        CancelFrozenPast(day);
        // Resolve retained bills before pruning them or opening a new week.
        Resolve(day, hour);
        if (EnsureCalendarCore(date)) Resolve(day, hour);
        State.LastResolvedDay = day; State.LastResolvedHour = hour;
    }
    private static void CancelFrozenPast(int day) {
        if (State.LastScheduledWeek < 0 || day / 7 <= State.LastScheduledWeek + 1) return;
        foreach (var bill in State.Bills.Where(b => b.Status == SceneBillStatus.Scheduled && b.Day < day)) {
            bill.Status = SceneBillStatus.Cancelled; bill.Response = "Calendar paused; no remaining past work was simulated.";
            foreach (var slot in bill.Appearances.Where(s => s.Status == SceneBillStatus.Scheduled)) {
                slot.Status = SceneBillStatus.Cancelled; slot.CancellationReason = bill.Response;
            }
        }
    }
    private static SceneWorkAccount Account(string artist, string person, int year, bool backed = false) {
        string key = WorkKey(artist, person, year);
        if (work.TryGetValue(key, out var account)) return account;
        account = new() { ArtistId = artist, PersonId = person, Year = year, Backing = backed };
        work.Add(key, account); State.Work.Add(account); return account;
    }
    private static void Resolve(int day, int hour) {
        var bills = State.Bills;
        for (int bi = 0; bi < bills.Count; bi++) {
            var bill = bills[bi];
            if (bill.Status != SceneBillStatus.Scheduled || bill.Day > day) continue;
            var room = SceneRoomCatalog.Get(bill.RoomId);
            var appearances = bill.Appearances;
            double? attendanceDraw = null;
            for (int si = 0; si < appearances.Count; si++) {
                var slot = appearances[si];
                if (slot.Status != SceneBillStatus.Scheduled || (bill.Day == day && slot.EndHour > hour)) continue;
                var act = ArtistManager.Instance.GetArtist(slot.ArtistId);
                string[] people = act != null ? StagePeople(act) : Array.Empty<string>();
                bool available = EligibleWithPeople(act, room, bill.Day, bill.Year, people) && people.SequenceEqual(slot.PersonIds);
                slot.Status = available ? SceneBillStatus.Performed : SceneBillStatus.Cancelled;
                if (!available) slot.CancellationReason = "The act's presence, career or lineup changed after booking.";
                if (HasBookings) SettleBooking(bill, slot);
                if (available && LocalScenes.ScoutingExperience) slot.Performance ??= ScenePerformanceService.Resolve(bill, slot, act);
                if (!available || !room.IsPerformance) continue;
                string standingKey = StandingKey(room.Id, slot.ArtistId);
                if (!standing.TryGetValue(standingKey, out var rank)) {
                    rank = new() { RoomId = room.Id, ArtistId = slot.ArtistId };
                    standing.Add(standingKey, rank); State.Standing.Add(rank); IndexStanding(rank);
                }
                rank.Shows++; rank.LastDay = bill.Day;
                if (slot.Performance != null && slot.Performance.Audience == null) {
                    attendanceDraw ??= Draw("attendance|" + bill.Id);
                    AttributeSetAudience(bill, slot, act, rank, attendanceDraw);
                }
                actShows[slot.ArtistId] = ActShows(slot.ArtistId) + 1;
                int slotHours = slot.EndHour - slot.StartHour;
                for (int pi = 0; pi < slot.PersonIds.Count; pi++)
                    Account(slot.ArtistId, slot.PersonIds[pi], bill.Year).StageHours += slotHours;
                MusicianWorkService.CreditSet(act, slot.PersonIds, slotHours, slot.Residency, bill.Day, bill.Year,
                    room.Kind is SceneRoomKind.Club or SceneRoomKind.Roadhouse or SceneRoomKind.TeenHop);
                if (slot.BackingPersonIds != null) {
                    slot.BackingPersonIds.RemoveAll(p => ArtistManager.Instance.GetMusician(p)?.lifeState != MemberLifeState.Active);
                    for (int bpi = 0; bpi < slot.BackingPersonIds.Count; bpi++) {
                        string person = slot.BackingPersonIds[bpi];
                        var account = Account(slot.ArtistId, person, bill.Year, backed: true);
                        account.StageHours += slotHours;
                        AddBacking(person, bill.Year, slotHours, 0f);
                        var hk = (room.Id, person);
                        if (!houseStanding.TryGetValue(hk, out var hs)) { houseStanding[hk] = hs = new() { RoomId = room.Id, PersonId = person }; State.HouseStanding.Add(hs); }
                        hs.Shows++; hs.LastDay = bill.Day;
                        for (int oi = 0; oi < slot.PersonIds.Count; oi++) {
                            string other = slot.PersonIds[oi];
                            if (other != person) ContactNetworkService.Link(person, other, ContactKind.HouseBand, bill.Year, via: slot.ArtistId);
                        }
                        for (int oi = 0; oi < slot.BackingPersonIds.Count; oi++) {
                            string other = slot.BackingPersonIds[oi];
                            if (other != person) ContactNetworkService.Link(person, other, ContactKind.HouseBand, bill.Year, via: slot.ArtistId);
                        }
                    }
                }
                RepertoireInfluenceService.OnBacked(slot.BackingPersonIds, slot.Set, slot.ArtistId, bill.Year);
                State.CompletedPerformances++;
            }
            if (bill.Day == day && bill.EndHour > hour) continue;
            var performed = new List<SceneAppearance>(appearances.Count);
            for (int si = 0; si < appearances.Count; si++)
                if (appearances[si].Status == SceneBillStatus.Performed) performed.Add(appearances[si]);
            bill.Status = performed.Count > 0 ? SceneBillStatus.Performed : SceneBillStatus.Cancelled;
            int capacity = CapacityOf(bill);
            if (performed.Count == 0) {
                bill.Attendance = 0;
            } else {
                attendanceDraw ??= Draw("attendance|" + bill.Id);
                bill.Attendance = Math.Min(capacity,
                    (int)(bill.ExpectedAudience * performed.Count / Math.Max(1f, appearances.Count) * (.8 + .35 * attendanceDraw.Value)));
            }
            bill.GrossReceipts = room.IsPerformance ? bill.Attendance * SceneLiveEconomics.Admission(room, bill.Year) : 0;
            // The room is where die-hards are made (CelebrityFanbaseDesign.md §2.2): each act's share of the crowd.
            if (MediaFollowerDemand.Active && room.IsPerformance && bill.Attendance > 0
                && ScenePlaceRegistry.Get(room.PlaceId)?.MarketRegionId is string crowdRegion)
                for (int pi = 0; pi < performed.Count; pi++) {
                    var slot = performed[pi];
                    // --live-fans: the player's acts are counted from who was in the room, after the set is read.
                    if (BandLife.LiveFans && ArtistManager.Instance?.GetArtist(slot.ArtistId) is { isPlayerOwned: true } mine)
                        PlayerDesk.Instance?.NoteRoomNight(mine, room, bill, slot, bill.Attendance / performed.Count);
                    else MediaAtmosphereService.NoteLiveCrowd(slot.ArtistId, crowdRegion, bill.Attendance / (float)performed.Count);
                }
            bill.Response = performed.Count == 0 ? "No set went ahead." : bill.Attendance >= capacity * .6
                ? "A busy room stayed for the sets." : "A small audience stayed for the sets.";
            for (int pi = 0; pi < performed.Count; pi++) {
                if (!room.IsPerformance) continue;
                var slot = performed[pi];
                slot.Fee = SceneLiveEconomics.SlotFee(room, bill, slot, performed.Count);
                int band = slot.PersonIds.Count + (slot.BackingPersonIds?.Count ?? 0);
                // A night the player's label booked: its commission comes out of the act's fee once, before the split.
                float share = (slot.Fee - (HasBookings ? TakeBookingCommission(bill, slot) : 0f)) / band;
                // A visitor's road fee is its pay (AiTouringService): the room's money for its set goes to no one twice.
                if (slot.Visitor != true) for (int i = 0; i < slot.PersonIds.Count; i++) Account(slot.ArtistId, slot.PersonIds[i], bill.Year).FeeShare += share;
                if (slot.BackingPersonIds != null)
                    for (int i = 0; i < slot.BackingPersonIds.Count; i++) {
                        string person = slot.BackingPersonIds[i];
                        Account(slot.ArtistId, person, bill.Year, backed: true).FeeShare += share;
                        AddBacking(person, bill.Year, 0f, share);
                    }
            }
            RecordRoomYear(room, bill, performed);
        }
    }
    private static bool EligibleWithPeople(SimulatedArtist act, SceneRoomProfile room, int day, int year, string[] people) {
        if (room == null || !InTown(act, room.PlaceId, day)) return false;
        if (act.isPlayerOwned && PlayerDesk.Instance?.RoadBlock(act.artistId, day) != null) return false;
        if (year < room.FromYear || year > room.ThroughYear) return false;
        // A night already booked still stands if the room has since stopped putting that music on (KeepsBooking).
        return (SceneRoomProgrammes.TeenHops || room.Plays(act.primaryGenre, year)) && people.Length > 0;
    }
    /// <summary>Attribute real work inside the existing annual allowance. The band owner alone applies
    /// fatigue/growth. Excess observed work is exposed for later calibration, never silently added twice.</summary>
    /// <summary>A bill's physical bound: the capacity recorded when it was made, or the room's on an older save.</summary>
    public static int CapacityOf(SceneBill bill) => bill == null ? 0 : bill.Capacity > 0 ? bill.Capacity
        : SceneRoomCatalog.Get(bill.RoomId)?.Capacity ?? 0;

    /// <summary>Diagnostics only (the live-calibration audit): one row per room and year. Not saved, so a resumed
    /// world reports from the resume onward.</summary>
    public sealed class RoomYear {
        public string RoomId; public int Year, Capacity, Bills, Sets, Attendance, PlayerNights;
        public float Admission, Receipts, ActPay;
        public int Visitors, Names, NamesWithLocal;
        public readonly Dictionary<SceneRoomProgrammes.Music, int> ByMusic = new();
    }
    private static readonly Dictionary<(string RoomId, int Year), RoomYear> roomYears = new();
    public static IReadOnlyCollection<RoomYear> RoomYears => roomYears.Values;
    /// <summary>Sets every open night had room for, dark nights included. Diagnostics only, like RoomYears.</summary>
    public static readonly Dictionary<(string RoomId, int Year), int> OfferedSets = new();
    private static void RecordRoomYear(SceneRoomProfile room, SceneBill bill, List<SceneAppearance> performed) {
        if (room?.IsPerformance == true) OfferedSets[(room.Id, bill.Year)] = OfferedSets.GetValueOrDefault((room.Id, bill.Year)) + SceneEcosystemService.Slots(room, bill.Day);
        if (room == null || !room.IsPerformance || performed.Count == 0) return;
        var key = (room.Id, bill.Year);
        if (!roomYears.TryGetValue(key, out var row)) roomYears[key] = row = new() { RoomId = room.Id, Year = bill.Year,
            Capacity = CapacityOf(bill), Admission = SceneLiveEconomics.Admission(room, bill.Year) };
        if (performed.Exists(a => a.Headliner == true)) { row.Names++; if (performed.Exists(a => a.Visitor != true)) row.NamesWithLocal++; }
        row.Bills++; row.Sets += performed.Count; row.Attendance += bill.Attendance; row.Receipts += bill.GrossReceipts;
        for (int i = 0; i < performed.Count; i++) {
            var slot = performed[i];
            if (slot.Visitor == true) row.Visitors++;
            if (SceneRoomProgrammes.Of(ArtistManager.Instance?.GetArtist(slot.ArtistId)?.primaryGenre ?? default, bill.Year) is { } music) row.ByMusic[music] = row.ByMusic.GetValueOrDefault(music) + 1;
            row.ActPay += slot.Fee; row.PlayerNights += slot.PersonIds.Count + (slot.BackingPersonIds?.Count ?? 0);
        }
    }

    /// <summary>Who came for one set, resolved once when it ends (Phase 5). The crowd is the bill's expected audience at the
    /// same keyed draw its attendance uses; it splits the way the expected audience was built -- the room's own .30 nobody
    /// is credited with, and each act's billing share plus its standing in this room -- so a packed room never reads as one
    /// act's following. How much of the room stays reads the set's stage communication; requests need nights here before.
    /// Keyed draws only; nothing here moves fees, work, attendance or development.</summary>
    private static void AttributeSetAudience(SceneBill bill, SceneAppearance slot, SimulatedArtist act, SceneRoomStanding rank, double? attendanceDraw = null) {
        bool rotation = LocalScenes.RoomRotation;
        int n = Math.Max(1, bill.Appearances.Count);
        int drawing = rotation ? Math.Min(2, n) : n;
        double scale = rotation ? (double)drawing / n : 1d;
        // Standing before this bill: a slot already resolved in this bill has been counted once.
        int Prior(SceneAppearance a) => standing.TryGetValue(StandingKey(bill.RoomId, a.ArtistId), out var s)
            ? Math.Min(12, Math.Max(0, s.Shows - (a.Status == SceneBillStatus.Performed ? 1 : 0))) : 0;
        // Most of a full house on a name's night came for the name.
        double Share(SceneAppearance a) => a.Headliner == true ? NameShare : scale * (.15 + .01 * Prior(a));
        double total = .30;
        for (int i = 0; i < bill.Appearances.Count; i++) total += Share(bill.Appearances[i]);
        int capacity = CapacityOf(bill);
        int present = Math.Min(capacity, (int)(bill.ExpectedAudience * (.8 + .35 * (attendanceDraw ?? Draw("attendance|" + bill.Id)))));
        string id = slot.Performance.Id;
        int arrived = Math.Min(present, (int)Math.Round(present * Share(slot) / total * (.75 + .5 * Draw("set-arrivals|" + id))));
        float stayed = Math.Clamp(.35f + .45f * slot.Performance.Communication + .2f * slot.Performance.Execution + ((float)Draw("set-stayed|" + id) - .5f) * .16f, .15f, 1f);
        int prior = Prior(slot);
        int requests = prior < 3 ? 0 : (int)(arrived * Math.Min(1d, prior / 12d) * .12 * (.5 + Draw("set-requests|" + id)));
        slot.Performance.Audience = new() { Present = present, ArrivedFor = arrived, StayedShare = stayed, Requests = requests };
        rank.DrawSets++; rank.DrawTotal += arrived; rank.StayedTotal += stayed;
        // A bounded, once-per-set contribution to the act's public recognition through its owner (diminishing returns
        // there). A strong local draw is worth about a chart entry a year; a room's regulars are worth nothing.
        if (LocalScenes.LiveDrawRecognition)
            ArtistRecognitionService.AddPublicRecognition(act, LiveDrawRecognitionPerHead * Math.Min(arrived, LiveDrawRecognitionHeadCap));
    }
    /// <summary>Recognition per person who came in for a set, and the most heads one set can count.</summary>
    public const float LiveDrawRecognitionPerHead = 2e-6f;
    public const int LiveDrawRecognitionHeadCap = 60;

    /// <summary>The room's record of an act's draw here: nights attributed, average who came in for them, average share that
    /// stayed. Null before any attributed night.</summary>
    public static (int Nights, int AverageArrivals, float AverageStayed)? DrawAt(string roomId, string artistId) =>
        standing.TryGetValue(StandingKey(roomId, artistId), out var s) && s.DrawSets > 0
            ? (s.DrawSets, (int)Math.Round((double)s.DrawTotal / s.DrawSets), s.StayedTotal / s.DrawSets) : null;

    /// <summary>The same record as running totals, for a booker comparing then with now.</summary>
    public static (int Sets, int Arrivals, float Stayed) DrawTotals(string roomId, string artistId) =>
        standing.TryGetValue(StandingKey(roomId, artistId), out var s) ? (s.DrawSets, s.DrawTotal, s.StayedTotal) : (0, 0, 0f);

    /// <summary>A person's realized stage hours and room pay for a year (zero without an account).</summary>
    public static (float StageHours, float Pay) Realized(string artist, string person, int year) =>
        work.TryGetValue(WorkKey(artist, person, year), out var account) ? (account.StageHours, account.FeeShare) : (0f, 0f);

    private static int HouseShows(string room, string person) => houseStanding.TryGetValue((room, person), out var s) ? s.Shows : 0;
    private static void AddBacking(string person, int year, float hours, float pay) {
        if (!backing.TryGetValue(year, out var byPerson)) backing[year] = byPerson = new(StringComparer.Ordinal);
        var (h, p) = byPerson.GetValueOrDefault(person);
        byPerson[person] = (h + hours, p + pay);
    }
    /// <summary>A person's house-band work for a year, across every act they backed.</summary>
    public static (float Hours, float Pay) Backing(string person, int year) =>
        person != null && backing.TryGetValue(year, out var byPerson) ? byPerson.GetValueOrDefault(person) : (0f, 0f);
    /// <summary>Everyone who played house-band sets in a year, in person-id order.</summary>
    public static IEnumerable<string> BackersIn(int year) =>
        backing.TryGetValue(year, out var byPerson)
            ? byPerson.Where(kv => kv.Value.Hours > 0f).Select(kv => kv.Key).OrderBy(p => p, StringComparer.Ordinal)
            : Array.Empty<string>();
    public static IReadOnlyCollection<SceneHouseBandStanding> HouseStanding => houseStanding.Values;

    public static void AttributeBudget(string artist, string person, int year, float baselineHours) {
        if (!LocalScenes.Rooms || !work.TryGetValue(WorkKey(artist, person, year), out var account)) return;
        account.AttributedHours = Math.Min(account.StageHours, Math.Max(0, baselineHours));
        account.BackgroundHours = Math.Max(0, baselineHours - account.AttributedHours);
        account.UnbudgetedHours = Math.Max(0, account.StageHours - account.AttributedHours);
    }
    public static void AttributeRoadBudget(string artist, string person, int year, float annualRoadHours) {
        if (!LocalScenes.Rooms || !work.TryGetValue(WorkKey(artist, person, year), out var account)) return;
        account.AttributedRoadHours = Math.Min(account.StageHours, Math.Max(0, annualRoadHours));
        account.BackgroundRoadHours = Math.Max(0, annualRoadHours - account.AttributedRoadHours);
    }
    public static IReadOnlyList<SceneBill> Calendar(string placeId, GameDate date) {
        if (!LocalScenes.Rooms) return Array.Empty<SceneBill>();
        EnsureCalendar(date);
        return AnnouncedCalendar(placeId, date);
    }
    // Planning reads only the calendar already posted by the world clock.
    public static IReadOnlyList<SceneBill> AnnouncedCalendar(string placeId, GameDate date) {
        if (!LocalScenes.Rooms || state == null) return Array.Empty<SceneBill>();
        string scene = LocalScenePersistenceService.SceneIdFor(placeId);
        return Array.AsReadOnly(Copy(state.Bills.Where(b => SceneRoomCatalog.Get(b.RoomId)?.PlaceId == scene && b.Day >= Day(date)).ToArray()));
    }
    /// <summary>The bill running at this hour: started and not yet over. Same test as listening itself (ListenSceneRoom accepts
    /// any bill whose end is after now and takes partial coverage), so the board's Open stamp can't say Shut for a room you
    /// could walk into. It used to also demand ScoutHours still on the clock, which struck a 12-3 bill Shut at 2pm.</summary>
    public static SceneBill CurrentBill(string roomId, GameDate date, int hour) {
        if (!LocalScenes.Rooms) return null;
        EnsureCalendar(date);
        return Copy(State.Bills.FirstOrDefault(b => b.RoomId == roomId && b.Day == Day(date) && b.StartHour <= hour && b.EndHour > hour && b.Status == SceneBillStatus.Scheduled));
    }
    /// <summary>Every appearance the room remembers for the act, including pre-rolled history.</summary>
    internal static string PublicRoomHistory(string artistId) =>
        ActDecisionContext.RoomHistory(artistId,
            artistId != null && standingByArtist.TryGetValue(artistId, out var rows) ? rows : Array.Empty<SceneRoomStanding>(),
            id => SceneRoomCatalog.Get(id)?.Name);
    public static int ShowsAt(string roomId, string artistId) => standing.TryGetValue(StandingKey(roomId, artistId), out var s) ? s.Shows + s.PriorShows : 0;
    // A source may consult retained past bills, unlike the forward-only itinerary.
    public static SceneBill LastCompletedBill(string roomId, string artistId, int day, int minute) => Copy(State.Bills
        .Where(b => b.RoomId == roomId && b.Status == SceneBillStatus.Performed && b.Capacity > 0 &&
            (b.Day < day || b.Day == day && b.EndHour * 60 <= minute) &&
            b.Appearances.Any(a => a.ArtistId == artistId && a.Status == SceneBillStatus.Performed))
        .OrderByDescending(b => b.Day).ThenByDescending(b => b.EndHour).ThenBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault());
    /// <summary>The hour a room shuts on this day: midnight on a club's late night, otherwise its posted close. Anyone
    /// you talk to in the room is there until then.</summary>
    internal static int CloseHourOn(SceneRoomProfile room, int day) {
        var bill = state?.Bills.FirstOrDefault(b => b.RoomId == room.Id && b.Day == day && b.Status != SceneBillStatus.Cancelled);
        return bill == null ? room.CloseHour : SceneRoomCatalog.ClosingHour(room, bill);
    }
    public static SceneBill Bill(string id) => Copy(state?.Bills.FirstOrDefault(b => b.Id == id));
    /// <summary>Checks only: change the lineup of up to <paramref name="count"/> of a bill's still-scheduled sets, as if a
    /// member had left since booking. Nothing is cancelled here; the clock's own resolution finds the mismatch and cancels
    /// those sets (and the bill, if none is left). Returns how many sets were changed.</summary>
    internal static int BreakLineupsForChecks(string billId, int count) {
        var bill = state?.Bills.FirstOrDefault(b => b.Id == billId);
        if (bill == null) return 0;
        int broken = 0;
        foreach (var slot in bill.Appearances.Where(s => s.Status == SceneBillStatus.Scheduled).Take(count)) {
            slot.PersonIds = slot.PersonIds.Append("checks-departed-member").ToList();
            broken++;
        }
        return broken;
    }
    public static IReadOnlyList<SimulatedArtist> Hear(SceneBill bill, int? fromHour = null, int? throughHour = null) {
        if (!LocalScenes.Rooms || bill == null) return Array.Empty<SimulatedArtist>();
        if ((throughHour ?? bill.EndHour) <= (fromHour ?? bill.StartHour)) return Array.Empty<SimulatedArtist>();
        var canonical = State.Bills.FirstOrDefault(b => b.Id == bill.Id);
        var room = SceneRoomCatalog.Get(canonical?.RoomId);
        return Array.AsReadOnly((canonical?.Appearances ?? new()).Where(s => s.Status != SceneBillStatus.Cancelled && s.EndHour > (fromHour ?? bill.StartHour) && s.StartHour < (throughHour ?? bill.EndHour) && StagePeople(ArtistManager.Instance.GetArtist(s.ArtistId) ?? new SimulatedArtist()).SequenceEqual(s.PersonIds))
            .Select(s => ArtistManager.Instance.GetArtist(s.ArtistId)).Where(a => KeepsBooking(a, room, bill.Day)).ToArray());
    }
    /// <summary>Read existing future facts. Unlike Calendar, this never ensures or advances a schedule.</summary>
    // Pure read: do not create state or schedule while examining a potential move.
    internal static bool HasFutureCommitment(string artistId, int day) =>
        state?.Bills.Any(b => b.Day >= day && b.Status == SceneBillStatus.Scheduled &&
            b.Appearances.Any(a => a.ArtistId == artistId && a.Status == SceneBillStatus.Scheduled)) == true ||
        state?.Engagements.Any(e => e.ArtistId == artistId && e.ThroughDay >= day) == true ||
        OnRoadAfter(artistId, day);

    internal static (int Slots, int BookedSlots, int BookedActs, int RecurringActs) ObserveWeekCapacity(string placeId, int week) {
        var rooms = SceneRoomCatalog.All.Where(r => r.PlaceId == placeId && r.IsPerformance).ToArray();
        var roomIds = rooms.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        // Schedule's existing two-appearance rule, limited to actual dated performance nights.
        int slots = rooms.Sum(r => Enumerable.Range(week * 7, 7).Sum(day => {
            var date = Date(day);
            return date <= GameDate.EndDate && date.year >= r.FromYear && date.year <= r.ThroughYear
                && SceneLiveEconomics.OpenOn(r, date) ? SceneEcosystemService.Slots(r, day) : 0;
        }));
        var booked = (state?.Bills ?? new()).Where(b => roomIds.Contains(b.RoomId) && b.Day / 7 == week)
            .SelectMany(b => b.Appearances).Where(a => a.Status != SceneBillStatus.Cancelled).ToArray();
        int recurring = (state?.Engagements ?? new()).Where(e => roomIds.Contains(e.RoomId)
            && e.StartDay <= week * 7 + 6 && e.ThroughDay >= week * 7).Select(e => e.ArtistId).Distinct().Count();
        return (slots, booked.Length, booked.Select(a => a.ArtistId).Distinct().Count(), recurring);
    }
    // Room scheduling conservatively keeps a person in one room per day until travel is modeled.
    /// <summary>On stage somewhere in that window (any room). Unlike HasPersonBooking, a booking elsewhere that day
    /// outside the window does not count.</summary>
    public static bool IsOnStage(string personId, int day, int startMinute, int endMinute) =>
        (state?.Bills ?? new()).Where(b => b.Day == day && b.Status != SceneBillStatus.Cancelled)
            .Any(b => b.Appearances.Any(a => a.Status != SceneBillStatus.Cancelled && a.StartHour * 60 < endMinute && a.EndHour * 60 > startMinute &&
                (a.PersonIds.Contains(personId) || (a.BackingPersonIds?.Contains(personId) ?? false))));
    public static bool HasPersonBooking(string personId, int day, int startMinute, int endMinute, string roomId) =>
        HasPerformanceBooking(personId, day, startMinute, endMinute, roomId) || ConversationBooking(personId, day, startMinute, endMinute, roomId);
    private static bool HasPerformanceBooking(string personId, int day, int startMinute, int endMinute, string roomId) =>
        (state?.Bills ?? new()).Where(b => b.Day == day && b.Status != SceneBillStatus.Cancelled)
            .Any(b => b.Appearances.Any(a => a.Status != SceneBillStatus.Cancelled &&
                (b.RoomId != roomId || a.StartHour * 60 < endMinute && a.EndHour * 60 > startMinute) &&
                (a.PersonIds.Contains(personId) || (a.BackingPersonIds?.Contains(personId) ?? false))));
    public static void CaptureWorld(WorldSaveData world) => world.SceneRooms = Copy(state);
    public static void ValidateRestore(SceneRoomSaveData saved) {
        if (saved == null) return;
        ValidateConversations(saved);
        if (saved.SchemaVersion != 1 || saved.ContentVersion != SceneRoomCatalog.Version)
            throw new InvalidOperationException("This room calendar requires a supported scene schema/content catalog.");
        if (saved.Bills == null || saved.Work == null || saved.Standing == null || saved.Engagements == null ||
            saved.Bills.Select(b => b.Id).Distinct().Count() != saved.Bills.Count ||
            saved.Bills.Any(b => SceneRoomCatalog.Get(b.RoomId) == null || b.Day < 0 || b.EndHour <= b.StartHour ||
                b.Appearances == null || b.Appearances.Any(s => s.PersonIds == null || s.Set == null)))
            throw new InvalidOperationException("Invalid saved room calendar.");
        if (saved.Work.Select(w => WorkKey(w.ArtistId, w.PersonId, w.Year)).Distinct().Count() != saved.Work.Count ||
            saved.Standing.Select(s => StandingKey(s.RoomId, s.ArtistId)).Distinct().Count() != saved.Standing.Count)
            throw new InvalidOperationException("Duplicate room work/standing IDs.");
        if (saved.PriorWeeks < 0 || saved.Standing.Any(s => s == null || s.Shows < 0 || s.PriorShows < 0))
            throw new InvalidOperationException("Invalid saved room standing.");
        if (saved.Tours?.Any(t => t?.ArtistId == null || t.Elsewhere?.Length != AiTouringService.BlockWeeks || t.Stops == null ||
                t.Stops.Any(s => s?.PlaceId == null || s.Days == null || s.Days.Count == 0)) == true ||
            saved.OpenWork?.Any(o => o?.RoomId == null || o.Sets < 0) == true)
            throw new InvalidOperationException("Invalid saved road diary.");
    }
    internal static Dictionary<string, RoomBackingContinuationSaveData> CaptureBackingContinuation() {
        var result = new Dictionary<string, RoomBackingContinuationSaveData>(StringComparer.Ordinal);
        foreach (var (year, byPerson) in backing)
            foreach (var (person, totals) in byPerson)
                result[year + "|" + person] = new RoomBackingContinuationSaveData { Hours = totals.Hours, Pay = totals.Pay };
        return result;
    }
    internal static void RestoreBackingContinuation(Dictionary<string, RoomBackingContinuationSaveData> saved) {
        if (saved == null) return;
        backing.Clear();
        foreach (var (key, totals) in saved) {
            int sep = key.IndexOf('|');
            if (sep <= 0 || !int.TryParse(key.AsSpan(0, sep), out int year)) continue;
            string person = key[(sep + 1)..];
            if (!backing.TryGetValue(year, out var byPerson)) backing[year] = byPerson = new(StringComparer.Ordinal);
            byPerson.Add(person, (totals.Hours, totals.Pay));
        }
    }
    public static void BeginRestore(SceneRoomSaveData saved, Dictionary<string, RoomBackingContinuationSaveData> savedBacking = null) {
        ValidateRestore(saved); previous = state; previousBacking = CaptureBackingContinuation(); restoringBacking = Copy(savedBacking);
        state = Copy(saved); if (state != null) state.Conversations ??= new(); restoring = true;
        work.Clear(); standing.Clear(); standingByArtist.Clear(); houseStanding.Clear(); backing.Clear(); actShows.Clear();
        originalTitleCache.Clear(); originalTitleSeed = ulong.MaxValue;
    }
    public static void CompleteRestore() {
        restoring = false; previous = null; Reindex();
        // Event-by-event float accumulation cannot be reconstructed exactly by summing
        // the per-act accounts. Preserve it for explicit continuation checkpoints.
        RestoreBackingContinuation(restoringBacking); restoringBacking = previousBacking = null;
    }
    public static void CancelRestore() {
        if (!restoring) return;
        state = previous; previous = null; restoring = false; Reindex();
        RestoreBackingContinuation(previousBacking); restoringBacking = previousBacking = null;
    }
    private static void Reindex() {
        work.Clear(); standing.Clear(); standingByArtist.Clear(); houseStanding.Clear(); backing.Clear(); actShows.Clear();
        originalTitleCache.Clear(); originalTitleSeed = ulong.MaxValue;
        tourOf.Clear();
        if (state == null) return;
        state.HouseStanding ??= new();
        foreach (var account in state.Work) {
            work.Add(WorkKey(account.ArtistId, account.PersonId, account.Year), account);
            if (account.Backing) AddBacking(account.PersonId, account.Year, account.StageHours, account.FeeShare);
        }
        foreach (var row in state.Standing) { standing.Add(StandingKey(row.RoomId, row.ArtistId), row); IndexStanding(row); actShows[row.ArtistId] = ActShows(row.ArtistId) + row.Shows; }
        foreach (var row in state.HouseStanding) houseStanding[(row.RoomId, row.PersonId)] = row;
        IndexTours();
    }
}
