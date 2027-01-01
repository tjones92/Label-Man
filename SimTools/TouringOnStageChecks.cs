using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>TouringOnStageDirective.md, slices 0 to 2: the count of work no local can do, the road diary, the pay that reads it, and visitors
/// on bills while their own stages go to others. Run through
/// SaveLoadRoundTripRunner with <c>--touring-on-stage-check</c> and the default profile, without <c>--touring-on-stage</c>.</summary>
public static class TouringOnStageChecks {
    public static void Run() {
        int checks = 0;
        void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("TOURING_ON_STAGE_CHECK_FAILED: " + why); checks++; }
        string Json(object value) => JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions);
        string[] args = SimulationArguments.Get();
        if (args.Contains("--touring-on-stage")) throw new InvalidOperationException("Run on a world made with --no-touring-on-stage.");
        string[] on = args.Append("--touring-on-stage").ToArray();
        var date = TimeManager.Instance.CurrentDate;
        var am = ArtistManager.Instance;
        SceneRoomSaveData Snapshot() { var w = new WorldSaveData(); LocalSceneRoomService.CaptureWorld(w); return w.SceneRooms; }
        void RestoreRooms(SceneRoomSaveData saved) { LocalSceneRoomService.BeginRestore(saved); LocalSceneRoomService.CompleteRestore(); }
        SceneRoomSaveData Opening() {
            RestoreRooms(new SceneRoomSaveData());
            LocalSceneRoomService.Prewarm(date);
            LocalSceneRoomService.EnsureCalendar(date);
            return Snapshot();
        }
        var before = Snapshot();
        try {
            // 1. Off: nothing counted, nothing planned, nothing new in a save.
            Check(!LocalScenes.TouringOnStage && !LocalSceneRoomService.RoadDiary, "off on request");
            var off = Opening();
            string offJson = Json(off);
            Check(off.Tours == null && off.OpenWork == null && off.LastRoutedWeek == null, "off: no diary and no count");
            Check(!offJson.Contains("\"Tours\"") && !offJson.Contains("\"OpenWork\"") && !offJson.Contains("\"LastRoutedWeek\""), "off: a save holds no new field");
            LocalScenes.Configure(on.Where(a => a != "--enable-scene-room-rotation").Append("--disable-scene-room-rotation").ToArray());
            Check(!LocalSceneRoomService.RoadDiary, "needs the rooms' own programmes");

            // 2. On: the same bills, and no shared random stream touched.
            LocalScenes.Configure(on);
            Check(LocalSceneRoomService.RoadDiary, "on with AI touring and room programmes");
            ulong population = WorldStateService.Capture().PopulationRngState;
            GameRandom.Seed(4417); float next = GameRandom.Randf(); GameRandom.Seed(4417);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var opened = Opening();
            double seconds = clock.Elapsed.TotalSeconds;
            Check(GameRandom.Randf() == next && WorldStateService.Capture().PopulationRngState == population, "planning draws from no shared random stream");
            int Prior(SceneRoomSaveData w) => w.Standing.Sum(s => s.PriorShows);
            Check(opened.Standing.All(s => s.Shows == 0 && LocalScenePersistenceService.SceneIdFor(am.GetArtist(s.ArtistId).geography?.basePlaceId) == SceneRoomCatalog.Get(s.RoomId).PlaceId),
                "a visit before the start earned no standing");
            Check(Prior(opened) < Prior(off) && Prior(opened) > Prior(off) * .95, $"touring took only the last weeks' nights from the year before: {Prior(opened)} of {Prior(off)}");
            Check(opened.Work.Count == 0 && opened.CompletedPerformances == 0 && opened.LastRoutedWeek == 1 && opened.Bills.All(b => b.Day >= 0), "nothing before the start was paid or kept");
            Check(!offJson.Contains("\"Visitor\"") && !offJson.Contains("\"Headliner\""), "off: no bill names a visitor");
            Check(opened.OpenWork.Count > 0 && opened.OpenWork.All(o => o.Sets > 0 && o.Week is >= -4 and <= 1), "open work covers the last four weeks and the fortnight booked");
            Check(Json(Opening()) == Json(opened), "the same world plans the same tours");

            // 3. The diary holds together.
            Check(opened.Tours.Count > 0 && opened.Tours.Any(t => t.FirstWeek < 0), "some tours are under way on the first day");
            Check(opened.Tours.GroupBy(t => t.ArtistId).All(g => g.Count() == 1 || g.Select(t => t.FirstWeek).Distinct().Count() == g.Count() && g.Max(t => t.FirstWeek) - g.Min(t => t.FirstWeek) >= 4),
                "no act is on two tours at once");
            var starts = opened.Tours.Where(t => t.FirstWeek <= 0).GroupBy(t => t.FirstWeek).ToDictionary(g => g.Key, g => g.Count());
            Check(starts.Count == 4 && starts.Values.Max() < starts.Values.Sum() * .4, "tours turn over in all four weeks: " + string.Join("/", starts.OrderBy(s => s.Key).Select(s => s.Value)));
            foreach (var tour in opened.Tours) {
                int start = tour.FirstWeek * 7, end = start + 27, at = start - 1;
                foreach (var stop in tour.Stops) {
                    Check(stop.PlaceId != tour.HomeId, "no stop at home");
                    Check(stop.Days.SequenceEqual(stop.Days.Distinct().OrderBy(d => d)) && stop.Days[0] > at + stop.DriveDays && stop.Days[^1] <= end, "stops run in order, inside the block, with time to drive");
                    Check(stop.DriveDays == (stop.Flown == true ? 0 : LocalSceneRoomService.DriveDays(stop.Miles)) && stop.Miles > 0, "each drive is a real distance");
                    if (stop.Flown == true) Check(!tour.Package && stop.RoomId == null && stop.Days.Count >= 5 && LocalSceneRoomService.WeekOf(tour, (int)Math.Floor(stop.Days[0] / 7.0)).FlownMiles >= 2 * stop.Miles, "a flight is for a long stand, and is paid for both ways");
                    if (stop.RoomId is { } id) {
                        var room = SceneRoomCatalog.Get(id);
                        Check(room.PlaceId == stop.PlaceId && stop.Days.All(d => SceneLiveEconomics.OpenOn(room, GameDate.StartDate.AddDays(d))), "a room is open on every night booked");
                        Check(SceneRoomProgrammes.Of(am.GetArtist(tour.ArtistId).primaryGenre, 1960) is { } m && SceneRoomProgrammes.Weight(room, m, 1960) > 0, "a room books only its own music");
                    }
                    at = stop.Days[^1];
                }
                Check(tour.Stops.Select(s => s.PlaceId).Distinct().Count() == tour.Stops.Count && tour.Stops.All(s => s.DriveDays <= s.Days.Count),
                    "a town once a tour, and never more days driving than nights at the end of it");
                Check(at + tour.HomeDriveDays <= end, "the last stop leaves time to get home");
                for (int w = 0; w < 4; w++) Check(LocalSceneRoomService.WeekOf(tour, tour.FirstWeek + w).Nights <= 7, "no week has eight nights");
                Check(Enumerable.Range(0, 4).Sum(w => LocalSceneRoomService.WeekOf(tour, tour.FirstWeek + w).Nights) == tour.Stops.Sum(s => s.Days.Count) + tour.Elsewhere.Sum(),
                    "every night is counted in exactly one week");
            }
            var nights = opened.Tours.SelectMany(t => t.Stops.Where(s => s.RoomId != null).SelectMany(s => s.Days.Select(d => (s.RoomId, Day: d, Music: SceneRoomProgrammes.Of(am.GetArtist(t.ArtistId).primaryGenre, 1960))))).ToList();
            Check(nights.Distinct().Count() == nights.Count, "no room has two visitors of one music on a night");
            Check(nights.GroupBy(n => (n.RoomId, n.Day)).All(g => g.Count() <= 2), "a room keeps a slot for its own town");

            Check(opened.Tours.Any(t => SceneRoomProgrammes.Of(am.GetArtist(t.ArtistId).primaryGenre, 1960) == null), "an act no room plays still tours");

            // 3b. The bills follow the diary.
            var sets = opened.Bills.SelectMany(b => b.Appearances.Select(a => (Bill: b, Slot: a, Room: SceneRoomCatalog.Get(b.RoomId)))).ToList();
            var planned = opened.Tours.SelectMany(t => t.Stops.Where(s => s.RoomId != null).SelectMany(s => s.Days.Where(d => d is >= 0 and < 14).Select(d => (t.ArtistId, s.RoomId, Day: d)))).ToList();
            int seated = planned.Count(p => sets.Any(x => x.Slot.ArtistId == p.ArtistId && x.Bill.RoomId == p.RoomId && x.Bill.Day == p.Day));
            SceneRoomProgrammes.Music? MusicOf(string id) => SceneRoomProgrammes.Of(am.GetArtist(id).primaryGenre, 1960);
            int Empty(SceneRoomSaveData w) => w.Bills.Where(b => SceneRoomCatalog.Get(b.RoomId).IsPerformance).Sum(b => LocalSceneRoomService.BaseSlots(SceneRoomCatalog.Get(b.RoomId)) - b.Appearances.Count);
            // How far each room's sets are from its programme, as a share of its sets, averaged over the rooms.
            double Off(SceneRoomSaveData w) => w.Bills.Where(b => SceneRoomCatalog.Get(b.RoomId).IsPerformance).GroupBy(b => b.RoomId).Average(g => {
                var room = SceneRoomCatalog.Get(g.Key); var all = g.SelectMany(b => b.Appearances).ToList(); double whole = SceneRoomProgrammes.AllMusic.Sum(m => SceneRoomProgrammes.Weight(room, m, 1960));
                return .5 * SceneRoomProgrammes.AllMusic.Sum(m => Math.Abs(all.Count(a => MusicOf(a.ArtistId) == m) / (double)Math.Max(1, all.Count) - SceneRoomProgrammes.Weight(room, m, 1960) / whole)); });
            GD.Print($"TOUR_BILLS sets off={off.Bills.Sum(b => b.Appearances.Count)} on={opened.Bills.Sum(b => b.Appearances.Count)} empty off={Empty(off)} on={Empty(opened)} visitors={sets.Count(x => x.Slot.Visitor == true)} names={sets.Count(x => x.Slot.Headliner == true)} " +
                $"planned={planned.Count} seated={seated} offProgramme off={Off(off):P1} on={Off(opened):P1}");
            var stay = am.GetAllArtists().Where(a => a.isActive && opened.Tours.All(t => t.ArtistId != a.artistId)).Select(a => a.artistId).ToHashSet();
            GD.Print($"TOUR_HOME_ACTS sets by acts never away: off={off.Bills.Sum(b => b.Appearances.Count(a => stay.Contains(a.ArtistId)))} on={opened.Bills.Sum(b => b.Appearances.Count(a => stay.Contains(a.ArtistId)))}; by acts that tour, at home: off={off.Bills.Sum(b => b.Appearances.Count(a => !stay.Contains(a.ArtistId)))} on={opened.Bills.Sum(b => b.Appearances.Count(a => !stay.Contains(a.ArtistId) && a.Visitor != true))}");
            GD.Print("TOUR_NAMES by room: " + string.Join(" ", sets.Where(x => x.Slot.Headliner == true).GroupBy(x => x.Room.Kind).Select(g => $"{g.Key}:{g.Count()}")) + " | by town: " +
                string.Join(" ", sets.Where(x => x.Slot.Headliner == true).GroupBy(x => x.Room.PlaceId).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}")));
            GD.Print("TOUR_EMPTY by town off>on: " + string.Join(" ", off.Bills.Where(b => SceneRoomCatalog.Get(b.RoomId).IsPerformance).GroupBy(b => SceneRoomCatalog.Get(b.RoomId).PlaceId).Select(g => (g.Key, Was: g.Sum(b => LocalSceneRoomService.BaseSlots(SceneRoomCatalog.Get(b.RoomId)) - b.Appearances.Count),
                Is: opened.Bills.Where(b => SceneRoomCatalog.Get(b.RoomId).PlaceId == g.Key && SceneRoomCatalog.Get(b.RoomId).IsPerformance).Sum(b => LocalSceneRoomService.BaseSlots(SceneRoomCatalog.Get(b.RoomId)) - b.Appearances.Count))).Where(x => x.Was + x.Is > 0).OrderByDescending(x => x.Was).Select(x => $"{x.Key}:{x.Was}>{x.Is}")));
            foreach (var x in sets.Where(x => x.Slot.Headliner == true).Take(4))
                GD.Print($"TOUR_BILL {x.Room.Name}, {x.Room.PlaceId}, day {x.Bill.Day}, house {x.Bill.ExpectedAudience}/{x.Bill.Capacity}: " + string.Join("; ", x.Bill.Appearances.Select(a => $"{a.StartHour}h {am.GetArtist(a.ArtistId).stageName} ({MusicOf(a.ArtistId)}{(a.Visitor == true ? ", visiting" : "")}{(a.Residency ? ", regular" : "")})")));
            GD.Print("TOUR_CANPAY most a room can afford, as draw: " + string.Join(" ", SceneRoomCatalog.All.Where(r => r.IsPerformance && r.FromYear <= 1960).GroupBy(r => r.Kind).Select(g => $"{g.Key}:" + string.Join("/", g.Select(r => Enumerable.Range(0, 31).Select(d => d / 10f).Where(d => d >= .7f && LocalSceneRoomService.CanPay(r, d, date, .45f)).DefaultIfEmpty(0f).Max()).GroupBy(d => d).OrderBy(d => d.Key).Select(d => $"{d.Key:0.0}x{d.Count()}")))));
            Check(sets.Any(x => x.Slot.Visitor == true), "visitors are on bills");
            foreach (var x in sets) {
                var tour = LocalSceneRoomService.TourInWeek(x.Slot.ArtistId, x.Bill.Day / 7);
                Check((x.Slot.Visitor == true) == (tour != null), "an act on tour plays only as a visitor, and a visitor is on tour");
                if (tour != null) Check(tour.Stops.Any(s => s.RoomId == x.Bill.RoomId && s.Days.Contains(x.Bill.Day) && (s.Headline == true) == (x.Slot.Headliner == true)), "a visitor plays the room and night in its diary");
                Check(LocalSceneRoomService.InTown(am.GetArtist(x.Slot.ArtistId), x.Room.PlaceId, x.Bill.Day), "everybody on a bill is in town");
                Check(x.Slot.Visitor != true || !x.Slot.Residency, "a visitor is never the regular");
            }
            var bodies = sets.SelectMany(x => x.Slot.PersonIds.Concat(x.Slot.BackingPersonIds ?? new()).Select(p => (Person: p, x.Bill.Day, x.Room.PlaceId)));
            Check(bodies.GroupBy(b => (b.Person, b.Day)).All(g => g.Select(b => b.PlaceId).Distinct().Count() == 1), "nobody is in two towns on one night, house players included");
            var homeOf = am.GetAllArtists().Where(a => a.isActive).SelectMany(a => a.members.Where(m => m.isActive).Select(m => (m.personId, a))).GroupBy(x => x.personId).ToDictionary(g => g.Key, g => g.Select(x => x.a).ToArray());
            Check(sets.Where(x => x.Slot.BackingPersonIds != null).All(x => x.Slot.BackingPersonIds.All(p => !homeOf.TryGetValue(p, out var acts) || acts.Any(a => LocalSceneRoomService.TourInWeek(a.artistId, x.Bill.Day / 7) == null))),
                "no house player is out on tour");
            foreach (var bill in opened.Bills.Where(b => b.Appearances.Any(a => a.Visitor == true))) {
                int locals = bill.Appearances.Count(a => a.Visitor != true), room = LocalSceneRoomService.BaseSlots(SceneRoomCatalog.Get(bill.RoomId));
                Check(bill.Appearances.Count - locals < room && bill.Appearances.Count(a => a.Headliner == true) <= 1, "visitors leave a slot for the town, and one name closes");
                if (bill.Appearances.Any(a => a.Headliner == true)) {
                    Check(bill.Appearances[^1].Headliner == true, "the name closes");
                    Check(bill.Appearances.Count == 1 || bill.Appearances[0].Visitor != true, "a local opens");
                }
                Check(bill.Appearances.Zip(bill.Appearances.Skip(1)).All(p => p.First.EndHour <= p.Second.StartHour), "the running order is in order");
            }
            Check(seated >= planned.Count * .98, $"the nights planned are the nights booked: {seated} of {planned.Count}");
            Check(LocalSceneRoomService.CanPay(SceneRoomCatalog.Get("chicago:club"), .75f, date, .45f) && !LocalSceneRoomService.CanPay(SceneRoomCatalog.Get("chicago:club"), 3f, date, .45f), "a club can pay a small name and not a top one");

            // 4. The hard road is a cost for Black and mixed acts only, and no town is closed to them.
            Check(SceneRoomCatalog.All.Select(r => r.PlaceId).Distinct().All(p => LocalSceneRoomService.HardRoad(p, date, ActRoadGroup.General) == 0) &&
                SceneRoomCatalog.All.Any(r => LocalSceneRoomService.HardRoad(r.PlaceId, date, ActRoadGroup.Black) > 0) &&
                SceneRoomCatalog.All.All(r => LocalSceneRoomService.HardRoad(r.PlaceId, date, ActRoadGroup.Black) is >= 0 and <= 2), "hard-road cost is bounded and falls on circuit acts only");

            // 5. The pay reads the diary.
            Check(opened.Tours.All(t => Enumerable.Range(t.FirstWeek, 4).All(w => LocalSceneRoomService.TourInWeek(t.ArtistId, w)?.FirstWeek == t.FirstWeek)),
                "every week of every tour can be found, an act's last week out included when its next tour is already planned");
            var away = opened.Tours.First(t => !t.Package && t.FirstWeek <= 0 && LocalSceneRoomService.WeekOf(t, 0).Nights > 0);
            var act = am.GetArtist(away.ArtistId);
            var line = act.members.Where(m => m.isActive).ToList();
            var week = LocalSceneRoomService.RoadWeekOf(act, 1f).Value;
            Check(week == LocalSceneRoomService.WeekOf(away, 0), "an act on tour is paid for its diary week");
            var paid = AiTouringService.EstimateWeek(act, line, .6f, 1, 1960, 0, 1f, week);
            Check(paid.Nights == week.Nights, "the nights paid are the diary's nights");
            var far = AiTouringService.EstimateWeek(act, line, .6f, 1, 1960, 0, 1f, week with { Miles = week.Miles + 1000, DriveDays = week.DriveDays + 1 });
            Check(far.NetPerMember < paid.NetPerMember, "a long drive comes out of the act's pocket");
            var homeBody = am.GetAllArtists().First(a => a.isActive && !a.isPlayerOwned && LocalSceneRoomService.TourInWeek(a.artistId, 0) == null);
            var local = new RoadWeek(AiTouringService.Week.LocalDates, 2, 0, 0, 0);
            var homeLine = homeBody.members.Where(m => m.isActive).ToList();
            Check(AiTouringService.EstimateWeek(homeBody, homeLine, .6f, 1, 1960, 0, .5f, local with { PaidByRooms = 2 }).NetPerMember == 0f, "a home date the room already paid isn't paid twice");

            // 5b. The lift to a record lands where the week was played, all of it, and nowhere the act wasn't.
            int moved = 0;
            foreach (var tour in opened.Tours) for (int w = tour.FirstWeek; w < tour.FirstWeek + 4; w++) {
                int played = LocalSceneRoomService.WeekOf(tour, w).Nights;
                var shares = LocalSceneRoomService.NightsByRegion(tour, w);
                if (played == 0) { Check(shares.Count == 0, "no nights, no lift"); continue; }
                if (ScenePlaceRegistry.Get(tour.HomeId)?.MarketRegionId == null) {
                    Check(tour.CrossingMiles > 0 ? LocalSceneRoomService.WeekOf(tour, tour.FirstWeek).FlownMiles >= 2 * tour.CrossingMiles : tour.Stops.Count == 0 && shares.Count == 0,
                        "an act that lives overseas tours there and lifts no American region, unless it paid to cross");
                    continue;
                }
                Check(tour.CrossingMiles == null, "nobody who lives here crosses an ocean");
                Check(Math.Abs(shares.Sum(s => s.Share) - 1) < 1e-9 && shares.All(s => s.Share > 0), $"the week's lift is shared out whole ({played} nights, home {tour.HomeId}, week {w - tour.FirstWeek}, {tour.Elsewhere[w - tour.FirstWeek]} elsewhere, {string.Join(" ", shares)}; {string.Join(" ", tour.Stops.Select(s => s.PlaceId + ":" + string.Join("/", s.Days)))})");
                var places = tour.Stops.Select(s => s.PlaceId).Append(tour.HomeId).Select(p => ScenePlaceRegistry.Get(p).MarketRegionId).ToHashSet();
                Check(shares.All(s => places.Contains(s.Region)), "only regions on the tour are lifted");
                if (tour.Stops.Count == 0) Check(shares.Count == 1 && shares[0].Region == ScenePlaceRegistry.Get(tour.HomeId).MarketRegionId, "a tour of small places near home lifts home");
                foreach (var stop in tour.Stops) { int n = stop.Days.Count(d => d >= w * 7 && d < w * 7 + 7); if (n > 0) Check(shares.Find(s => s.Region == ScenePlaceRegistry.Get(stop.PlaceId).MarketRegionId).Share >= n / (double)played - 1e-9, "a stand lifts its own region by at least its nights"); }
                if (shares.Any(s => s.Region != ScenePlaceRegistry.Get(tour.HomeId).MarketRegionId)) moved++;
            }
            Check(moved > 50, $"tours lift regions away from home ({moved} tour weeks)");
            Check(LocalSceneRoomService.NightsByRegion(homeBody) == null, "an act at home is lifted at home");

            // 6. Saves: a copy goes on exactly as the original; an older save starts with the next block and gains no past.
            LocalSceneRoomService.EnsureCalendar(date.AddDays(7));
            string onward = Json(Snapshot());
            RestoreRooms(JsonSerializer.Deserialize<SceneRoomSaveData>(Json(opened), SaveGameService.TestJsonOptions));
            LocalSceneRoomService.EnsureCalendar(date.AddDays(7));
            Check(Json(Snapshot()) == onward, "a saved diary carries on as the running one");
            LocalSceneRoomService.EnsureCalendar(date.AddDays(35));
            var later = Snapshot();
            var keeps = later.Engagements.Where(e => LocalSceneRoomService.TourInWeek(e.ArtistId, 5) != null).ToList();
            Check(keeps.Count > 0 && keeps.All(e => e.ThroughDay >= 35) && later.Bills.Where(b => b.Day is >= 35 and < 42).All(b => b.Appearances.All(a => a.Visitor == true || !keeps.Any(k => k.ArtistId == a.ArtistId))),
                $"{keeps.Count} regulars are away in week five with their places kept, and off their own stages");
            Check(later.Tours.All(t => t.FirstWeek + 4 > 5) && later.OpenWork.All(o => o.Week >= 1), "finished tours and old counts are cleared away");
            var old = JsonSerializer.Deserialize<SceneRoomSaveData>(offJson, SaveGameService.TestJsonOptions);
            old.CompletedPerformances = 40;
            RestoreRooms(old);
            Check(LocalSceneRoomService.RoadWeekOf(act, 1f) == null, "an older save is paid the old way until its first tours are planned");
            LocalSceneRoomService.EnsureCalendar(date.AddDays(7));
            Check(Snapshot().Tours.All(t => t.FirstWeek == 2), "an older save gains no tours already under way");
            // One night, one fee: the visitor's set credits it nothing, and the house players behind it are paid.
            RestoreRooms(opened);
            LocalSceneRoomService.Advance(date, 24); LocalSceneRoomService.Advance(date.AddDays(1), 24);
            var night = Snapshot();
            var visited = night.Bills.Where(b => b.Day < 2).SelectMany(b => b.Appearances.Where(a => a.Visitor == true && a.Status == SceneBillStatus.Performed)).ToList();
            Check(visited.Count > 0 && visited.All(a => a.PersonIds.All(p => LocalSceneRoomService.Realized(a.ArtistId, p, 1960) is { Pay: 0f, StageHours: > 0f })), "a visitor is paid by the road, not by the room as well");
            Check(visited.Where(a => a.BackingPersonIds?.Count > 0 && a.Fee > 0).All(a => a.BackingPersonIds.All(p => LocalSceneRoomService.Backing(p, 1960).Pay > 0f)), "the house band behind a visitor is paid");
            Check(night.Bills.Where(b => b.Day < 2).SelectMany(b => b.Appearances).Count(a => a.Status == SceneBillStatus.Cancelled) == 0, "every set of the first two nights goes ahead");

            LocalScenes.Configure(args);
            RestoreRooms(opened);
            Check(LocalSceneRoomService.TourInWeek(away.ArtistId, 0) == null && LocalSceneRoomService.RoadWeekOf(act, 1f) == null && Snapshot().Tours.Count == opened.Tours.Count,
                "switched off, a saved diary is kept and ignored");

            // What the opening looks like (a report, not a test).
            LocalScenes.Configure(on); RestoreRooms(opened);
            var pay = new Dictionary<string, (int Weeks, float Nights, float Pay)>();
            void Add(string key, AiTourWeekEstimate e, int people) { var t = pay.GetValueOrDefault(key); pay[key] = (t.Weeks + (e.Nights > 0 ? 1 : 0), t.Nights + e.Nights, t.Pay + e.NetPerMember * people); }
            foreach (var a in am.GetAllArtists().Where(a => a.isActive && !a.isPlayerOwned && (!string.IsNullOrEmpty(a.labelId) || a.prospectMarketStatus == ProspectMarketStatus.Seeking))) {
                var band = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
                if (band.Count == 0) continue;
                float draw = AiTouringService.DrawNow(a, 0);
                var (kind, _) = AiTouringService.Book(a, band, draw, 1960, 0);
                var diary = LocalSceneRoomService.RoadWeekOf(a, draw).Value;
                Add("before:" + kind, AiTouringService.EstimateWeek(a, band, .5f, 0, 1960, 0, draw), band.Count);
                Add("diary:" + diary.Kind, AiTouringService.EstimateWeek(a, band, .5f, 0, 1960, 0, draw, diary), band.Count);
                Add("diary, rooms not deducted:" + diary.Kind, AiTouringService.EstimateWeek(a, band, .5f, 0, 1960, 0, draw, diary with { PaidByRooms = 0 }), band.Count);
                if (diary.Kind == AiTouringService.Week.OnTheRoad) Add("diary, flat 140 miles:" + diary.Kind, AiTouringService.EstimateWeek(a, band, .5f, 0, 1960, 0, draw, diary with { Miles = diary.Nights * 140, DriveDays = 0 }), band.Count);
            }
            foreach (var (key, t) in pay.OrderBy(p => p.Key)) GD.Print($"TOUR_PAY {key} weeks={t.Weeks} nights={t.Nights:F0} pay={t.Pay:F0}");
            var open = opened.OpenWork.Where(o => o.Week is >= 0 and <= 1).ToList();
            string Town(string id) => SceneRoomCatalog.Get(id).PlaceId;
            var fortnight = nights.Where(n => n.Day is >= 0 and < 14).ToList();
            var all = opened.Tours.SelectMany(t => t.Stops.SelectMany(s => s.Days.Select(d => (Stop: s, Day: d)))).Where(n => n.Day is >= 0 and < 14).ToList();
            int elsewhere = opened.Tours.Sum(t => Enumerable.Range(0, 4).Where(w => t.FirstWeek + w is 0 or 1).Sum(w => t.Elsewhere[w]));
            GD.Print($"TOUR_OPENING tours={opened.Tours.Count(t => t.FirstWeek <= 0)} roomNights={fortnight.Count} hallNights={all.Count - fortnight.Count} elsewhere={elsewhere} " +
                $"openWork={open.Sum(o => o.Sets)} towns={all.Select(n => n.Stop.PlaceId).Distinct().Count()} seconds={seconds:F1}");
            GD.Print("TOUR_BY_MUSIC " + string.Join(" ", open.GroupBy(o => o.Music).OrderByDescending(g => g.Sum(o => o.Sets)).Select(g =>
                $"{(SceneRoomProgrammes.Music)g.Key}:{fortnight.Count(n => (int)n.Music == g.Key)}/{g.Sum(o => o.Sets)}")));
            GD.Print("TOUR_BY_TOWN " + string.Join(" ", open.GroupBy(o => Town(o.RoomId)).OrderByDescending(g => g.Sum(o => o.Sets)).Select(g =>
                $"{g.Key}:{fortnight.Count(n => Town(n.RoomId) == g.Key)}/{g.Sum(o => o.Sets)}")));
            var stops = opened.Tours.SelectMany(t => t.Stops).ToList();
            GD.Print($"TOUR_DRIVES median={stops.Select(s => s.Miles).OrderBy(m => m).ElementAt(stops.Count / 2)} over500={stops.Count(s => s.Miles > 500) / (float)stops.Count:P0} over1000={stops.Count(s => s.Miles > 1000) / (float)stops.Count:P0} " +
                $"stopsATour={stops.Count / (float)opened.Tours.Count:F1}");
            GD.Print("TOUR_HALLS " + string.Join(" ", all.Where(n => n.Stop.RoomId == null).GroupBy(n => n.Stop.PlaceId).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}")));
            foreach (var tour in opened.Tours.Where(t => t.FirstWeek == 0 && t.Stops.Count(s => s.RoomId != null) > 1).Take(4).Concat(opened.Tours.Where(t => t.FirstWeek == 0 && t.Stops.Count > 7).Take(3)))
                GD.Print($"TOUR_ROUTE {am.GetArtist(tour.ArtistId).stageName} ({am.GetArtist(tour.ArtistId).primaryGenre}, {tour.HomeId}{(tour.Package ? ", package" : "")}): " +
                    string.Join(" > ", tour.Stops.Select(s => $"{s.RoomId ?? s.PlaceId + " hall"} d{s.Days[0]}x{s.Days.Count} {s.Miles}mi")) + $" > home {tour.HomeMiles}mi; elsewhere {tour.Elsewhere.Sum()}");
            GD.Print($"TOURING_ON_STAGE_CHECKS passed={checks}");
        } finally {
            LocalScenes.Configure(args);
            RestoreRooms(before);
        }
    }

    /// <summary>A report: each of the first weeks' bills as the calendar would book them, the world itself standing still, with the switch off and on.
    /// An opening that differs from the weeks after it is the thing to look for. <c>--touring-opening-weeks</c>.</summary>
    public static void Weeks() {
        string[] args = SimulationArguments.Get(), on = args.Append("--touring-on-stage").ToArray();
        var date = TimeManager.Instance.CurrentDate;
        SceneRoomSaveData Snapshot() { var w = new WorldSaveData(); LocalSceneRoomService.CaptureWorld(w); return w.SceneRooms; }
        foreach (bool touring in new[] { false, true }) {
            LocalScenes.Configure(touring ? on : args);
            LocalSceneRoomService.BeginRestore(new SceneRoomSaveData()); LocalSceneRoomService.CompleteRestore();
            LocalSceneRoomService.Prewarm(date);
            for (int week = 0; week < 14; week++) {
                if (week != 1) LocalSceneRoomService.EnsureCalendar(date.AddDays(Math.Max(0, week - 1) * 7));
                var now = Snapshot();
                var bills = now.Bills.Where(b => b.Day / 7 == week && SceneRoomCatalog.Get(b.RoomId).IsPerformance).ToList();
                var empty = bills.GroupBy(b => SceneRoomCatalog.Get(b.RoomId).PlaceId).Select(g => (Town: g.Key, Sets: g.Sum(b => LocalSceneRoomService.BaseSlots(SceneRoomCatalog.Get(b.RoomId)) - b.Appearances.Count))).Where(x => x.Sets > 0).OrderByDescending(x => x.Sets).ToList();
                var sets = bills.SelectMany(b => b.Appearances).ToList();
                GD.Print($"OPENING_WEEK {(touring ? "on" : "off")} {week} sets={sets.Count} empty={empty.Sum(x => x.Sets)} visitors={sets.Count(a => a.Visitor == true)} names={sets.Count(a => a.Headliner == true)} " +
                    $"away={now.Tours?.Count(t => t.FirstWeek <= week && t.FirstWeek + 4 > week) ?? 0} openWork={now.OpenWork?.Where(o => o.Week == week).Sum(o => o.Sets) ?? 0} | " + string.Join(" ", empty.Take(6).Select(x => $"{x.Town}:{x.Sets}")));
            }
        }
    }

    /// <summary>The fortnight is drawn with the world and drawn again when the player founds a label. The tours already under way must come through both.
    /// Run with <c>--touring-founding-check --touring-on-stage</c>, so the world itself opens with them.</summary>
    public static void Founding() {
        int checks = 0;
        void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("TOURING_FOUNDING_CHECK_FAILED: " + why); checks++; }
        string Json(object value) => JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions);
        SceneRoomSaveData Snapshot() { var w = new WorldSaveData(); LocalSceneRoomService.CaptureWorld(w); return w.SceneRooms; }
        PlayerDesk.AutosaveOffForChecks = true;
        Check(LocalSceneRoomService.RoadDiary, "run with --touring-on-stage");
        var date = TimeManager.Instance.CurrentDate;
        var desk = PlayerDesk.Instance;
        var world = Snapshot();
        int Visits(SceneRoomSaveData w) => w.Bills.Sum(b => b.Appearances.Count(a => a.Visitor == true));
        int Seated(SceneRoomSaveData w) => w.Tours.Sum(t => t.Stops.Where(s => s.RoomId != null).Sum(s => s.Days.Count(d => d is >= 0 and < 14 && w.Bills.Any(b => b.Day == d && b.RoomId == s.RoomId && b.Appearances.Any(a => a.ArtistId == t.ArtistId && a.Visitor == true)))));
        int Planned(SceneRoomSaveData w) => w.Tours.Sum(t => t.Stops.Where(s => s.RoomId != null).Sum(s => s.Days.Count(d => d is >= 0 and < 14)));
        Check(world.Tours.Any(t => t.FirstWeek < 0) && Visits(world) > 0 && Visits(world) == Seated(world) && Seated(world) == Planned(world), "the world opens mid-tour, every planned night booked");
        Check(desk.FoundLabel("Touring Checks", "omaha", out string message), message);
        var founded = Snapshot();
        Check(Json(founded.Bills) != Json(world.Bills) && founded.Bills.Any(b => b.StartHour == SceneRoomCatalog.NightOpeningHour && world.Bills.Any(o => o.Id == b.Id && o.StartHour != b.StartHour)), "founding draws the fortnight again, at the later hours");
        Check(Json(founded.Tours) == Json(world.Tours) && founded.LastRoutedWeek == world.LastRoutedWeek, "the tours come through the redraw unchanged");
        Check(Visits(founded) == Seated(founded) && Seated(founded) == Planned(founded), $"every planned night is on the new bills: {Seated(founded)} of {Planned(founded)}");
        int Count(SceneRoomSaveData w) => w.OpenWork.Where(o => o.Week is 0 or 1).Sum(o => o.Sets);
        Check(founded.OpenWork.GroupBy(o => (o.Week, o.RoomId, o.Music)).All(g => g.Count() == 1) && Math.Abs(Count(founded) - Count(world)) <= Count(world) * .1, $"the gaps are counted again, not twice: {Count(world)} then {Count(founded)}");
        foreach (var bill in founded.Bills) foreach (var slot in bill.Appearances)
            Check((slot.Visitor == true) == (LocalSceneRoomService.TourInWeek(slot.ArtistId, bill.Day / 7) != null), "nobody on tour is on the home stage");
        var heard = desk.Label == null ? 0 : founded.Bills.Where(b => b.Day < 10 && SceneRoomCatalog.Get(b.RoomId).PlaceId == "omaha").SelectMany(b => b.Appearances.Where(a => a.Visitor == true)).Select(a => a.ArtistId).Distinct().Count();
        LocalSceneRoomService.Advance(date, 24); LocalSceneRoomService.Advance(date.AddDays(1), 24);
        var played = Snapshot();
        Check(played.Bills.Where(b => b.Day < 2).SelectMany(b => b.Appearances).All(a => a.Status == SceneBillStatus.Performed), "the first two nights go ahead");
        LocalSceneRoomService.RebookOpeningForPlayer(date);
        Check(Json(Snapshot().Bills) == Json(played.Bills), "once a night has been played nothing is drawn again");
        GD.Print($"TOURING_FOUNDING_CHECKS passed={checks} visits={Visits(world)}>{Visits(founded)} tours={founded.Tours.Count} visitingActsInOmahaTenDays={heard}");
    }

    /// <summary>Slice 4: what the player is told is what the diary says. Run with <c>--touring-player-check --touring-on-stage</c>; <c>--in-town=omaha</c> picks the town.</summary>
    public static void Player() {
        int checks = 0;
        void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("TOURING_PLAYER_CHECK_FAILED: " + why); checks++; }
        SceneRoomSaveData Snapshot() { var w = new WorldSaveData(); LocalSceneRoomService.CaptureWorld(w); return w.SceneRooms; }
        PlayerDesk.AutosaveOffForChecks = true;
        Check(LocalSceneRoomService.RoadDiary, "run with --touring-on-stage");
        string town = SimulationArguments.Get().FirstOrDefault(a => a.StartsWith("--in-town="))?[10..] ?? "chicago";
        var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var am = ArtistManager.Instance;
        Check(desk.FoundLabel("Touring Checks", town, out string message), message);
        int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
        SimulatedArtist Act(string id) => am.GetArtist(id);
        int sawShows = 0, sawVisitors = 0, awayLocals = 0, signedMidStand = 0, met = 0;
        var words = new List<string>();
        for (int day = 0; day < 15; day++) {
            int today = Today();
            // Shows in town: every one is in the diary, and every name due in the week is a show.
            var shows = desk.VisitingShowsNow();
            foreach (var show in shows) {
                sawShows++;
                Check(show.PlaceId == town && show.Nights.Count > 0 && LocalSceneRoomService.ToursNow.Any(t => t.ArtistId == show.ArtistId && t.Stops.Any(s => s.PlaceId == town && s.Days.SequenceEqual(show.Nights) && s.RoomId == show.RoomId)), "a show in town is a stop in the diary: " + show.ArtistName);
                if (show.ArrivalDay > today) Check(!desk.MeetRoadPerson(show, out message) && message.Contains("here"), "nobody is met before they arrive: " + message);
                else if (met == 0 && desk.MeetRoadPerson(show, out message)) { met++; Check(show.MetRoad, "the road crew is met once they're here"); }
                if (show.RoomId != null) Check(desk.OpeningSlotBlocked(show) != null, "a room's posted bill takes no late opener");
            }
            if (day > 0) Check(LocalSceneRoomService.NamesComing(town, today, today + 7).All(n => shows.Any(s => s.ArtistId == n.Act.artistId || s.With?.Contains(n.Act.stageName) == true)), "every name due this week is a show in town, or on one");
            Check(shows.Where(s => s.With != null).GroupBy(s => (s.ArrivalDay, s.With.Count, string.Join("|", s.With.Append(s.ArtistName).OrderBy(x => x)))).All(g => g.Count() == 1), "a package is one show");
            // The bills say who is visiting, and nobody else is.
            var itinerary = desk.ScoutingItinerary();
            foreach (var bill in Snapshot().Bills.Where(b => b.Day >= today && b.Status == SceneBillStatus.Scheduled && SceneRoomCatalog.Get(b.RoomId).PlaceId == town))
                foreach (var slot in bill.Appearances.Where(s => s.Status == SceneBillStatus.Scheduled)) {
                    string line = desk.VisitorLine(slot.ArtistId, town, bill.Day);
                    Check((slot.Visitor == true) == (line != null), $"a visitor is marked and a local isn't: {Act(slot.ArtistId)?.stageName}, {line}");
                    if (line == null) continue;
                    sawVisitors++;
                    Check(line.StartsWith("From ") && !line.Contains(PlayerDesk.TourTown(town)), line);
                    if (day % 5 == 0 && words.Count < 12) words.Add($"{Act(slot.ArtistId).stageName}: {line}");
                }
            Check(itinerary.Any(), "there is somebody to hear");
            // A local act that's gone: back the day we say, and not before.
            foreach (var act in am.GetAllArtists().Where(a => a.isActive && !a.isPlayerOwned && LocalScenePersistenceService.SceneIdFor(a.geography?.basePlaceId) == town && LocalSceneRoomService.AwayInWeek(a, today / 7))) {
                awayLocals++;
                string word = desk.RoadWord(act.artistId); int home = LocalSceneRoomService.HomeDay(act.artistId, today);
                Check(word != null && word.StartsWith("Out on the road until"), "an act away says so: " + word);
                Check(home > today && !LocalSceneRoomService.InTown(act, town, home - 1), "not home the day before");
                if (words.Count(w => w.Contains("Out on")) < 2) words.Add($"{act.stageName}: {word}");
            }
            // Sign one in the middle of a stand: it finishes the stand and the rest is called off.
            if (signedMidStand == 0) {
                var pick = LocalSceneRoomService.ToursNow.Select(t => (Tour: t, Stop: t.Stops.Find(s => s.PlaceId == town && s.RoomId != null && s.Days[0] <= today && s.Days[^1] > today && s.Days.Count(d => d >= today && d / 7 == today / 7) > 0)))
                    .Where(x => x.Stop != null && string.IsNullOrEmpty(Act(x.Tour.ArtistId).labelId)).FirstOrDefault();
                if (pick.Stop != null) {
                    var act = Act(pick.Tour.ArtistId);
                    var kept = pick.Stop.Days.Where(d => d >= today && d / 7 == today / 7).ToList();
                    desk.Label.SignArtist(act, 1960);
                    Check(act.isPlayerOwned, "signed");
                    Check(kept.All(d => LocalSceneRoomService.InTown(act, town, d)) && !LocalSceneRoomService.InTown(act, town, kept[^1] + 1), "it stays to the end of the stand and then goes home");
                    Check(LocalSceneRoomService.InTown(act, LocalScenePersistenceService.SceneIdFor(act.geography.basePlaceId), kept[^1] + 1), "home the day after");
                    var left = Snapshot().Bills.Where(b => b.Day >= today).SelectMany(b => b.Appearances.Where(a => a.ArtistId == act.artistId && a.Visitor == true).Select(a => (b.Day, a.Status))).ToList();
                    Check(left.Where(x => x.Day <= kept[^1]).All(x => x.Status == SceneBillStatus.Scheduled) && left.Where(x => x.Day > kept[^1]).All(x => x.Status == SceneBillStatus.Cancelled), "its later sets are struck off");
                    string json = JsonSerializer.Serialize(Snapshot(), SaveGameService.TestJsonOptions);
                    Check(JsonSerializer.Deserialize<SceneRoomSaveData>(json, SaveGameService.TestJsonOptions).Tours.Any(t => t.ArtistId == act.artistId && t.LastDay == kept[^1]), "the last night is saved");
                    words.Add($"signed {act.stageName} on day {today}, plays {string.Join(",", kept)}: {desk.RoadWord(act.artistId)}");
                    signedMidStand = kept[^1];
                }
            }
            clock.EndDay();
        }
        foreach (string word in words) GD.Print("TOUR_WORD " + word);
        GD.Print("TOUR_NAMES_NEXT_WEEK " + string.Join(" ", SceneRoomCatalog.All.Select(r => r.PlaceId).Distinct().Select(p => (p, LocalSceneRoomService.NamesComing(p, Today(), Today() + 6))).OrderByDescending(x => x.Item2.Count)
            .Select(x => $"{x.p}:{x.Item2.Count(n => n.Stop.RoomId == null)}+{x.Item2.Count(n => n.Stop.RoomId != null)}(package {x.Item2.Count(n => LocalSceneRoomService.ToursNow.Any(t => t.ArtistId == n.Act.artistId && t.Package && t.Stops.Contains(n.Stop)))})")));
        Check(sawVisitors > 0, "visitors were on the town's bills");
        GD.Print($"TOURING_PLAYER_CHECKS passed={checks} town={town} shows={sawShows} visitorSets={sawVisitors} awayLocals={awayLocals} signedThrough={signedMidStand} metRoad={met}");
    }
}
