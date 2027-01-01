using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

public partial class ChartAuditRunner {
    /// <summary>TouringOnStageDirective.md: road pay so far this year for every AI act, and with the switch on its diary and the work no local could do.</summary>
    private void WriteRoadDiary(string dir, string phase, SceneRoomSaveData state) {
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-road-pay-{phase}.csv"))) {
            writer.WriteLine("artistId,genre,homeId,signed,group,roadPay");
            foreach (var act in ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && !a.isPlayerOwned).OrderBy(a => a.artistId, StringComparer.Ordinal))
                writer.WriteLine(FormattableString.Invariant($"{act.artistId},{act.primaryGenre},{act.geography?.basePlaceId},{!string.IsNullOrEmpty(act.labelId)},{HardRoadRules.GroupOf(act)},{act.members.Where(m => m.isActive).Sum(m => m.roadPayThisYear):0.##}"));
        }
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-road-rooms-{phase}.csv"))) {
            writer.WriteLine("roomId,placeId,kind,year,slots,sets,visitors,names,namesWithLocal,music");
            foreach (var row in LocalSceneRoomService.RoomYears.OrderBy(r => r.RoomId, StringComparer.Ordinal).ThenBy(r => r.Year))
                writer.WriteLine($"{row.RoomId},{SceneRoomCatalog.Get(row.RoomId).PlaceId},{SceneRoomCatalog.Get(row.RoomId).Kind},{row.Year},{LocalSceneRoomService.OfferedSets.GetValueOrDefault((row.RoomId, row.Year))},{row.Sets},{row.Visitors},{row.Names},{row.NamesWithLocal}," +
                    string.Join("|", row.ByMusic.OrderBy(m => m.Key).Select(m => $"{m.Key}:{m.Value}")));
        }
        if (state.Tours == null) return;
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-road-lift-{phase}.csv"))) {
            // Every region of every lifted record still in the shops, with what it has sold there.
            writer.WriteLine("recordId,format,weeks,homeRegion,region,lift,units,awareness");
            var homes = LocalSceneRoomService.LiftTally.Keys.GroupBy(k => k.Record).ToDictionary(g => g.Key, g => g.First().Home, StringComparer.Ordinal);
            foreach (var rec in ChartManager.Instance.GetAllRecords().Where(r => homes.ContainsKey(r.baseRecord.recordId) && r.regionalData != null).OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal))
                foreach (var (region, market) in rec.regionalData.OrderBy(r => r.Key, StringComparer.Ordinal)) {
                    string id = rec.baseRecord.recordId, home = homes[id];
                    writer.WriteLine(FormattableString.Invariant($"{id},{rec.baseRecord.format},{rec.weeksSinceRelease},{home},{region},{LocalSceneRoomService.LiftTally.GetValueOrDefault((id, home, region)):0.0000},{market.unitsSoldTotal},{market.awareness:0.000}"));
                }
        }
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-road-towns-{phase}.csv"))) {
            writer.WriteLine("placeId,month,kind,shows");
            foreach (var row in LocalSceneRoomService.RoadTally.OrderBy(r => r.Key.Town, StringComparer.Ordinal).ThenBy(r => r.Key.Month).ThenBy(r => r.Key.Kind, StringComparer.Ordinal))
                writer.WriteLine($"{row.Key.Town},{row.Key.Month},{row.Key.Kind},{row.Value}");
        }
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-road-stops-{phase}.csv"))) {
            writer.WriteLine("artistId,genre,homeId,firstWeek,package,placeId,roomId,firstDay,nights,miles,driveDays,elsewhere,homeMiles,headline,draw");
            int drawWeek = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate) / 7;
            foreach (var tour in state.Tours) {
                var genre = ArtistManager.Instance.GetArtist(tour.ArtistId)?.primaryGenre;
                string head = $"{tour.ArtistId},{genre},{tour.HomeId},{tour.FirstWeek},{tour.Package}";
                foreach (var stop in tour.Stops) writer.WriteLine($"{head},{stop.PlaceId},{stop.RoomId},{stop.Days[0]},{stop.Days.Count},{stop.Miles},{stop.DriveDays},0,0,{stop.Headline == true},");
                writer.WriteLine($"{head},,,,0,0,0,{tour.Elsewhere.Sum()},{tour.HomeMiles},,{(ArtistManager.Instance.GetArtist(tour.ArtistId) is { } who ? AiTouringService.DrawNow(who, drawWeek) : 0):0.00}");
            }
        }
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-open-work-{phase}.csv"))) {
            writer.WriteLine("week,roomId,placeId,music,sets");
            foreach (var row in state.OpenWork ?? new()) writer.WriteLine($"{row.Week},{row.RoomId},{SceneRoomCatalog.Get(row.RoomId)?.PlaceId},{(SceneRoomProgrammes.Music)row.Music},{row.Sets}");
        }
    }

    private void WriteSceneRoomCensus(string phase) {
        if (!CmdlineUserArgs.Contains("--scene-room-audit")) return;
        var world = new WorldSaveData(); LocalSceneRoomService.CaptureWorld(world);
        var state = world.SceneRooms;
        if (state == null) { GD.Print($"SCENE_ROOM_CENSUS phase={phase} disabled=true"); return; }
        var slots = state.Bills.SelectMany(b => b.Appearances.SelectMany(a => a.PersonIds.Concat(a.BackingPersonIds ?? new()).Select(p => new { Key = $"{b.Day}|{a.StartHour}|{p}", DayPerson = $"{b.Day}|{p}", b.RoomId }))).ToArray();
        int conflicts = slots.Length - slots.Select(s => s.Key).Distinct().Count();
        // A person may work two rooms in a day (LocalSceneRoomService.WorkingWeek): a full-time act, as members, crossing
        // its own town with time to travel. Count the days that break that rule, not every two-room day.
        var sets = state.Bills.SelectMany(b => b.Appearances.SelectMany(a => a.PersonIds.Select(p => (Person: p, Backing: false))
            .Concat((a.BackingPersonIds ?? new()).Select(p => (Person: p, Backing: true)))
            .Select(x => (Day: b.Day, x.Person, x.Backing, b.RoomId, a.ArtistId, a.StartHour, a.EndHour)))).ToArray();
        var multiRoomDays = sets.GroupBy(s => (s.Day, s.Person)).Where(g => g.Select(s => s.RoomId).Distinct().Count() > 1).ToArray();
        int doubleDays = multiRoomDays.Length;
        int remoteDays = multiRoomDays.Count(g => !LocalScenes.DoubleRooms ||
            g.Select(s => s.RoomId).Distinct().Count() > LocalSceneRoomService.MaxRoomsPerDay ||
            g.Any(s => s.Backing) || g.Select(s => s.ArtistId).Distinct().Count() > 1 ||
            g.Select(s => SceneRoomCatalog.Get(s.RoomId)?.PlaceId).Distinct().Count() > 1 ||
            g.Any(x => g.Any(y => x.RoomId != y.RoomId && x.StartHour < y.EndHour + LocalSceneRoomService.TravelHours && y.StartHour < x.EndHour + LocalSceneRoomService.TravelHours)));
        int duplicateBills = state.Bills.Count - state.Bills.Select(b => b.Id).Distinct().Count();
        int badCounts = state.Bills.Count(b => b.Attendance < 0 || b.Attendance > LocalSceneRoomService.CapacityOf(b));
        string dir = ProjectSettings.GlobalizePath("res://SimLogs");
        WriteRoadDiary(dir, phase, state);
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-scene-room-{phase}.csv"))) {
            writer.WriteLine("billId,roomId,day,year,status,artistId,role,residency,personIds,attendance,fee");
            foreach (var bill in state.Bills) foreach (var slot in bill.Appearances) writer.WriteLine(string.Join(",", new[] {
                Csv(bill.Id), Csv(bill.RoomId), bill.Day.ToString(), bill.Year.ToString(), slot.Status.ToString(),
                Csv(slot.ArtistId), Csv(slot.Role), slot.Residency.ToString(), Csv(string.Join("|", slot.PersonIds)), bill.Attendance.ToString(), slot.Fee.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
        }
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-scene-work-{phase}.csv"))) {
            writer.WriteLine("artistId,personId,year,stageHours,feeShare,attributedHours,backgroundHours,unbudgetedHours,attributedRoadHours,backgroundRoadHours");
            foreach (var row in state.Work) writer.WriteLine(FormattableString.Invariant($"{row.ArtistId},{row.PersonId},{row.Year},{row.StageHours},{row.FeeShare},{row.AttributedHours},{row.BackgroundHours},{row.UnbudgetedHours},{row.AttributedRoadHours},{row.BackgroundRoadHours}"));
        }
        using (var writer = CreateWriter(Path.Combine(dir, $"{runName}-scene-room-years-{phase}.csv"))) {
            writer.WriteLine("roomId,placeId,kind,terms,calibrated,year,capacity,admission,bills,sets,attendance,receipts,actPay,playerNights");
            foreach (var row in LocalSceneRoomService.RoomYears.OrderBy(r => r.RoomId, StringComparer.Ordinal).ThenBy(r => r.Year)) {
                var room = SceneRoomCatalog.Get(row.RoomId);
                writer.WriteLine(FormattableString.Invariant($"{row.RoomId},{room.PlaceId},{room.Kind},{SceneLiveEconomics.Terms(room.Kind)},{SceneLiveEconomics.Calibrated},{row.Year},{row.Capacity},{row.Admission},{row.Bills},{row.Sets},{row.Attendance},{row.Receipts},{row.ActPay},{row.PlayerNights}"));
            }
        }
        // Every town's next fortnight and resident acts with their music, for SimTools/RegionalSceneDirective.md's supply audit.
        if (phase == "end") DetroitBillsProbe.Write(dir, runName, TimeManager.Instance.CurrentDate);
        GD.Print($"SCENE_ROOM_CENSUS phase={phase} bills={state.Bills.Count} completed={state.CompletedPerformances} workRows={state.Work.Count} duplicateBills={duplicateBills} personConflicts={conflicts} doubleRoomDays={doubleDays} remoteDays={remoteDays} capacityErrors={badCounts}");
        if (conflicts + remoteDays + duplicateBills + badCounts != 0) throw new InvalidOperationException("Scene room census integrity failed.");
    }
}
