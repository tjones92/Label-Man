using System;
using System.Linq;
using System.Text.Json;
using Godot;
using Choice = PlayerDesk.MaterialChoice;

public static class ActHistoryChecks {
    public static void Run() {
        int count = 0;
        void Check(bool ok,string name) {
            if (!ok) throw new InvalidOperationException(name);
            count++;
        }
        T Reload<T>(T value) => JsonSerializer.Deserialize<T>(
            JsonSerializer.Serialize(value,SaveGameService.TestJsonOptions),SaveGameService.TestJsonOptions);
        ActGenreAnchor.Configure(new[] { "--act-history" });
        var a = new SimulatedArtist { artistId = "trio" };
        GameDate Day(int d) => GameDate.StartDate.AddDays(d);
        Record Cut(string id,int cut,int issue) => new() {
            artistId = a.artistId, title = id, recordId = id, masterId = id+"-take", songId = "same-song",
            releaseDate = Day(issue), sessionFacts = new RecordedSession { date = Day(cut),
                leadId = id, leadName = id+" Bell", producerId = "p"+id, producerName = "Producer "+id }
        };
        var first = Cut("January",2,10);
        var held = Cut("Later",12,48);
        ActHistory.Issue(a,first);
        Check(!a.publicIssues.ContainsKey("Later"),"no private shelf entry");
        ActHistory.Breakout(a,"January","nowhere",false,Day(11));
        Check(a.publicIssues["January"].markets == null,"no unsupplied evidence");
        ActHistory.Breakout(a,"January","westcoast",true,Day(18));
        ActHistory.Breakout(a,"January","westcoast",true,Day(17));
        ActHistory.Chart(a,"January",8,Day(30));
        ActHistory.Chart(a,"January",35,Day(23));
        ActHistory.Issue(a,first);
        var entry = a.publicIssues["January"];
        Check(entry.firstTop40 == Day(23) && entry.peak == 8 && entry.markets.Single().Value == Day(17),"out-of-order callbacks");
        held = Reload(RecordSaveData.From(held)).ToRecord();
        ActHistory.Issue(a,held);
        held.sessionFacts.leadName = "replacement";
        a = Reload(a);
        string Describe(string id) => ActHistory.Describe(a.publicIssues[id],ActHistory.Releases(a),true);
        string copy = Describe("Later");
        Check(copy.Contains("Later Bell") && copy.Contains("January Bell on lead") && copy.Contains("production from Producer January"),"frozen public names");
        Check(copy.Contains("Already recorded") && copy.Contains("January"),"held before breakthrough");
        ActHistory.Chart(a,"January",40,Day(11));
        Check(!Describe("Later").Contains("Already recorded") && a.publicIssues["Later"].session.date == Day(12),"hit chronology");
        a.artistCreativeControl = true;
        a.projectSound = new ActCreativePlan { intent = ReleaseCreativeIntent.ChaseHit };
        Check(Describe("Later") == copy.Split("Already recorded")[0].TrimEnd(),"private changes leave history alone");
        var lp = Cut("Album",50,55);
        lp.format = ReleaseFormat.Album;
        lp.album = new Album { nonSingleTracks = new[] { new AlbumTrack { masterId = "shared" } }, trackRefs = Array.Empty<AlbumTrack>() };
        ActHistory.Issue(a,lp);
        var single = Cut("Plug",50,60);
        single.masterId = "shared";
        ActHistory.Issue(a,single);
        Check(Describe("Plug").Contains("Same recording as on “Album”"),"extraction");
        ActHistory.Issue(a,Cut("Remake",64,70));
        Check(!Describe("Remake").Contains("Same recording"),"remake is distinct");
        var flip = Cut("Reverse",49,60);
        flip.songwriterNames = new[] { "Sam" };
        ActHistory.AttachFlip(a,"Plug",a,flip);
        ActHistory.Reverse(a,"Plug",Day(66));
        flip.songwriterNames[0] = "Later change";
        a = Reload(a);
        Check(a.publicIssues["Plug"].TitleAt(Day(65)) == "Plug" &&
            a.publicIssues["Plug"].TitleAt(Day(66)) == "Reverse" &&
            Describe("Plug").Contains("Written by Sam") && !a.publicIssues.ContainsKey("Reverse"),"one disc retains both sides");
        var session = new PlayerDesk.PendingSession { Date = Day(1) };
        session.Hires.Add(new StudioSessionHire { Kind = StudioHireKind.Producer, PersonId = "p", Name = "Pat" });
        session.Hires.Add(new StudioSessionHire { Kind = StudioHireKind.HousePlayer, PersonId = "late", Name = "Absent" });
        var take = new PlayerDesk.SessionTake { TakeId = "kept", SessionPersonIds = new() { "p" },
            sessionFacts = RecordedSession.Capture(Day(2),null) };
        var credits = RecordedSession.FromTake(session,Reload(take));
        Check(credits.date == Day(2) && credits.credits.Length == 1 && credits.producerName == "Pat","kept take only");
        var refused = new Choice { Title = "Pass", Kind = PlayerDesk.MaterialKind.LiveCover };
        var longCut = new Choice { Title = "Too long" };
        var good = new Choice { Title = "Ready", Detail = "their own" };
        var options = new[] { refused,longCut,good };
        var swap = ActDecisionContext.Alternative(options,new[] { refused },c => c == longCut ? 20 : 10,12,
            list => list.Contains(refused) ? new[] { "Act declines" } : Array.Empty<string>());
        Check(swap.add == good && swap.remove == refused && swap.note.Contains("Act declines"),"available alternative respects time and veto");
        Check(ActDecisionContext.Alternative(options,new[] { refused },_ => 18,12,_ => Array.Empty<string>()).add == null,"no infeasible fallback");
        var promise = new ContractCommitment { Kind = ContractCommitmentKind.FundedSession, DueDay = 10,
            Status = ContractCommitmentStatus.Missed, ResolvedDay = 11, RemedyApplied = true };
        Check(ActDecisionContext.Promise(promise).Contains("Missed"),"remedy retains breach");
        var room = ActDecisionContext.RoomHistory(a.artistId,new[] { new SceneRoomStanding {
            ArtistId = a.artistId, RoomId = "Club", Shows = 2, PriorShows = 1 } }, id => id);
        Check(room.Contains("3 appearances") && room.Contains("1 before 1960"),"room history");
        ActGenreAnchor.Configure(new[] { "--act-collaborators" });
        ActHistory.Issue(a,Cut("off",65,71));
        Check(!a.publicIssues.ContainsKey("off"),"history off");
        GD.Print($"ACT_HISTORY_PASS checks={count}");
    }
}
