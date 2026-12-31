using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>--teen-hop-check: the teen dance (RegionalSceneDirective.md §6, 3b). Off is the world without it; on, one hop a town on
/// Friday and Saturday evenings that takes the kids' music from the hall and the club; and a save crosses the switch both ways.</summary>
public static class TeenHopChecks {
    public static void Run() {
        if (!LocalScenes.Rooms) throw new InvalidOperationException("Scene rooms must be enabled for these checks.");
        int checks = 0;
        void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("TEEN_HOP_CHECK failed: " + why); checks++; }
        string Json(object value) => JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions);
        string[] args = SimulationArguments.Get().Where(a => a != SceneRoomProgrammes.HopSwitch).ToArray();
        void Hops(bool on) => LocalScenes.Configure(on ? args.Append(SceneRoomProgrammes.HopSwitch) : args);
        var date = TimeManager.Instance.CurrentDate;
        var am = ArtistManager.Instance;
        SceneRoomSaveData Snapshot() { var w = new WorldSaveData(); LocalSceneRoomService.CaptureWorld(w); return w.SceneRooms; }
        // Through the save format, as a loaded game would come back.
        SceneRoomSaveData Saved(SceneRoomSaveData s) => JsonSerializer.Deserialize<SceneRoomSaveData>(Json(s), SaveGameService.TestJsonOptions);
        void RestoreRooms(SceneRoomSaveData saved) { LocalSceneRoomService.BeginRestore(saved); LocalSceneRoomService.CompleteRestore(); }
        SceneRoomSaveData Fresh(SceneRoomSaveData from) {
            var s = LocalSceneRoomService.Copy(from);
            s.Bills.Clear(); s.Engagements.Clear(); s.Standing.Clear(); s.Work.Clear(); s.HouseStanding.Clear();
            s.LastScheduledWeek = -1; s.LastResolvedDay = -1; s.LastResolvedHour = -1; s.CompletedPerformances = 0;
            return s;
        }
        SceneRoomProfile RoomOf(SceneBill b) => SceneRoomCatalog.Get(b.RoomId);
        bool AtHop(SceneBill b) => RoomOf(b).Kind == SceneRoomKind.TeenHop;
        bool KidsMusic(Genre g, int year) => SceneRoomProgrammes.Of(g, year) is SceneRoomProgrammes.Music.Rock or SceneRoomProgrammes.Music.TeenPop or SceneRoomProgrammes.Music.DooWop;
        _ = LocalSceneRoomService.Calendar("detroit", date);
        var start = Snapshot();
        try {
            // 1. Off: no hop anywhere, but a hop's id still resolves, so a save made with them loads.
            Hops(false);
            Check(!SceneRoomProgrammes.TeenHops && SceneRoomCatalog.All.All(r => r.Kind != SceneRoomKind.TeenHop), "off, no town has a hop");
            Check(SceneRoomCatalog.Get("detroit:hop")?.Kind == SceneRoomKind.TeenHop, "off, a saved hop's id still resolves");
            var oldShares = SceneRoomCatalog.All.ToDictionary(r => r.Id, r => SceneRoomProgrammes.Written(r.Id).ToDictionary(p => p.Music, p => p.Share));
            RestoreRooms(Fresh(start)); _ = LocalSceneRoomService.Calendar("detroit", date);
            var off = Snapshot();
            Check(off.Bills.All(b => !AtHop(b)), "off, no hop is billed");

            // 2. On: the rooms and their programmes.
            Hops(true);
            var hops = SceneRoomCatalog.All.Where(r => r.Kind == SceneRoomKind.TeenHop).ToList();
            Check(hops.Count == 31 && hops.Select(r => r.PlaceId).Distinct().Count() == 31 && hops.Select(r => r.Name).Distinct().Count() == 31, "one hop a town, each with its own name");
            Check(SceneRoomCatalog.All.Select(r => r.Id).Distinct().Count() == 217 && SceneRoomCatalog.All.Select(r => r.ContactId).Distinct().Count() == 217, "ids and bookers stay unique");
            Check(hops.All(r => r.Nights.OrderBy(n => n).SequenceEqual(new[] { DayOfWeek.Friday, DayOfWeek.Saturday }) && r.OpenHour == 19 && r.CloseHour == 22 && r.Admission > 0), "Friday and Saturday, seven to ten, paid at the door");
            foreach (var r in SceneRoomCatalog.All.Where(r => r.IsPerformance)) {
                var written = SceneRoomProgrammes.Written(r.Id);
                Check(Math.Abs(written.Sum(p => p.Share) - 1) < .001f && written.All(p => p.Share > 0) && written.Select(p => p.Music).Distinct().Count() == written.Count, $"{r.Id}'s programme adds up");
                Check(SceneRoomProgrammes.Describe(r, 1960).Length > 0 && SceneRoomProgrammes.Describe(r, 1969).Length > 0, $"{r.Id}'s programme can be printed");
                if (r.Kind == SceneRoomKind.TeenHop) continue;
                float Now(SceneRoomProgrammes.Music m) => written.Where(p => p.Music == m).Sum(p => p.Share);
                float Was(SceneRoomProgrammes.Music m) => oldShares[r.Id].GetValueOrDefault(m);
                const SceneRoomProgrammes.Music Rock = SceneRoomProgrammes.Music.Rock, TeenPop = SceneRoomProgrammes.Music.TeenPop;
                if (r.Kind == SceneRoomKind.CommunityHall && SceneRoomProgrammes.HallKeepsDances) {
                    float freed = Was(Rock) + Was(TeenPop);
                    Check(Math.Abs(Now(SceneRoomProgrammes.Music.Standards) + Now(SceneRoomProgrammes.Music.Country)
                        - (freed + Was(SceneRoomProgrammes.Music.Standards) + Was(SceneRoomProgrammes.Music.Country)) / (1 - Was(SceneRoomProgrammes.Music.DooWop) / 2)) < .001f, $"{r.Id}'s teen nights go to grown-up dances");
                    Check(Now(SceneRoomProgrammes.Music.Gospel) <= Was(SceneRoomProgrammes.Music.Gospel) * 1.25f + .001f, $"{r.Id} doesn't turn to gospel because the kids left");
                }
                if (r.Kind == SceneRoomKind.CommunityHall) Check(Now(Rock) == 0 && Now(TeenPop) == 0, $"{r.Id} leaves rock and roll and teen pop to the hop");
                else if (r.Kind == SceneRoomKind.Club) Check(Was(Rock) == 0 ? Now(Rock) == 0 : Now(Rock) < Was(Rock), $"{r.Id} plays less rock and roll than before");
                else Check(SceneRoomProgrammes.AllMusic.All(m => Math.Abs(Now(m) - Was(m)) < 1e-6f), $"{r.Id} is untouched");
            }

            // 3. A fresh fortnight: every hop works, inside its hours, with acts it books.
            RestoreRooms(Fresh(start)); _ = LocalSceneRoomService.Calendar("detroit", date);
            var on = Snapshot();
            var hopBills = on.Bills.Where(AtHop).ToList();
            Check(hopBills.Count > 0 && hopBills.All(b => LocalSceneRoomService.Date(b.Day).DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday), "hops are billed only on their nights");
            Check(hopBills.All(b => b.StartHour == 19 && b.Appearances.All(a => a.StartHour >= 19 && a.EndHour <= 22)), "the last set is over by ten");
            Check(on.Bills.All(b => b.Appearances.All(a => !RoomOf(b).IsPerformance || RoomOf(b).Plays(am.GetArtist(a.ArtistId).primaryGenre, b.Year))), "nobody plays a room that doesn't book their music");
            var onStage = on.Bills.SelectMany(b => b.Appearances.SelectMany(a => a.PersonIds.Concat(a.BackingPersonIds ?? new()).Select(p => $"{b.Day}|{a.StartHour}|{p}"))).ToList();
            Check(onStage.Distinct().Count() == onStage.Count, "nobody is on two stages at once");
            int filled = hopBills.Count(b => b.Appearances.Count > 0);
            float kids = hopBills.SelectMany(b => b.Appearances.Select(a => KidsMusic(am.GetArtist(a.ArtistId).primaryGenre, b.Year) ? 1f : 0f)).DefaultIfEmpty(0).Average();
            GD.Print($"TEEN_HOP nights={hopBills.Count} filled={filled} acts/night={hopBills.Average(b => b.Appearances.Count):0.00} kidsMusic={kids:0.00} billed off={Billed(off)} on={Billed(on)}");
            Check(filled >= .7f * hopBills.Count, $"most hop nights have an act ({filled} of {hopBills.Count})");
            Check(kids >= .7f, "the hop is mostly the kids' music");
            Check(hopBills.All(b => LocalSceneRoomService.CapacityOf(b) >= b.ExpectedAudience && (b.Appearances.Count == 0 || b.ExpectedAudience > 0)), "a crowd that fits the hall");
            RestoreRooms(Fresh(start)); _ = LocalSceneRoomService.Calendar("detroit", date);
            Check(Json(Snapshot().Bills) == Json(on.Bills), "the same world books the same nights");

            // 4. A save made without hops, carried on with them: what was booked is played, and hops appear as weeks are booked.
            Hops(false); RestoreRooms(Fresh(start)); _ = LocalSceneRoomService.Calendar("detroit", date);
            var oldSave = Saved(Snapshot());
            var booked = oldSave.Bills.ToDictionary(b => b.Id, b => b.Appearances.Select(a => a.ArtistId).ToArray());
            var control = Play(4);
            Hops(true); RestoreRooms(Saved(oldSave));
            var carried = Play(4);
            bool Same(string id) => carried[id].Appearances.Select(a => (a.ArtistId, a.Status)).SequenceEqual(control[id].Appearances.Select(a => (a.ArtistId, a.Status)));
            int same = booked.Keys.Count(id => carried.ContainsKey(id) && control.ContainsKey(id) && Same(id)), common = booked.Keys.Count(id => carried.ContainsKey(id) && control.ContainsKey(id));
            GD.Print($"TEEN_HOP old save: booked nights played the same {same}/{common}; hop nights after={carried.Values.Count(AtHop)}");
            Check(common > 0 && same == common, "nights booked before the switch are played as booked");
            Check(carried.Values.Any(b => AtHop(b) && b.Appearances.Any(a => a.Status == SceneBillStatus.Performed)), "hops open as new weeks are booked");
            int today = LocalSceneRoomService.Day(date) + 28;
            var standing = Snapshot().Engagements.Where(e => e.StartDay <= today && e.ThroughDay >= today).ToList();
            Check(standing.All(e => SceneRoomCatalog.Get(e.RoomId).Plays(am.GetArtist(e.ArtistId).primaryGenre, 1960)), "no resident is left in a room that no longer plays their music");

            // 5. A save made with hops, carried on without them.
            var hopSave = Saved(Snapshot());
            Check(hopSave.Bills.Any(b => AtHop(b)), "the save holds hop nights");
            Hops(false); RestoreRooms(Saved(hopSave));
            Check(Json(Snapshot().Bills) == Json(hopSave.Bills), "a save with hops loads whole with them off");
            LocalSceneRoomService.Advance(date.AddDays(28 + 27), 24);
            Check(!Snapshot().Bills.Any(b => AtHop(b) && b.Day > today + 14), "and no more are booked");
            Check(Snapshot().Bills.Any(b => b.Day > today + 14), "while the other rooms go on");
        } finally {
            LocalScenes.Configure(SimulationArguments.Get());
            RestoreRooms(start);
        }
        GD.Print($"TEEN_HOP_CHECK_PASS checks={checks}");

        string Billed(SceneRoomSaveData s) => $"{s.Bills.Where(b => RoomOf(b).IsPerformance).Sum(b => b.Appearances.Count)} slots/{s.Bills.SelectMany(b => b.Appearances).Select(a => a.ArtistId).Distinct().Count()} acts";
        Dictionary<string, SceneBill> Play(int weeks) {
            var seen = new Dictionary<string, SceneBill>(StringComparer.Ordinal);
            for (int d = 0; d < weeks * 7; d++) {
                LocalSceneRoomService.Advance(date.AddDays(d), 24);
                int day = LocalSceneRoomService.Day(date.AddDays(d));
                foreach (var b in Snapshot().Bills.Where(b => b.Day == day)) seen[b.Id] = b;
            }
            return seen;
        }
    }
}
