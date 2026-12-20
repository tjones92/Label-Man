using System;
using System.Text.Json;
using Godot;

public static class ActExpectationChecks {
    public static void Run() {
        int count = 0;
        void Check(bool ok,string name) {
            if (!ok) throw new InvalidOperationException(name);
            count++;
        }
        T Reload<T>(T value) => JsonSerializer.Deserialize<T>(
            JsonSerializer.Serialize(value,SaveGameService.TestJsonOptions),SaveGameService.TestJsonOptions);
        ActGenreAnchor.Configure(new[] { "--act-expectations" });
        Check(ActCareerArcs.Enabled && ActPersona.Enabled && ActGenreAnchor.OrderProjects,"phase dependencies");
        var a = new SimulatedArtist { artistId = "singer", primaryGenre = Genre.Country, secondaryGenre = Genre.Jazz };
        Record Cut(string id) => new() {
            recordId = id, masterId = id, artistId = a.artistId, primaryGenre = Genre.Country,
            releaseDate = new GameDate(1960,1,1), creativePlan = new(),
            performance = new PublicPerformance { master = id, genre = Genre.Country, dance = .4f,
                lead = "lead", production = SongProduction.LiveInRoom, arrangement = SongArchetype.CountryWaltz }
        };
        var first = Cut("one");
        ActExpectations.Publish(a,first,1);
        Check(first.performance.previousSimilarity == null,"unknown debut");
        var next = Cut("two");
        ActExpectations.Observe(a,first.performance,"east",2,200);
        ActExpectations.Observe(a,first.performance,"east",3,200);
        Check(a.reception.markets["east"].Count == 1 && a.reception.markets["east"][0].buyers == 100,"bounded master");
        double? Read(PublicPerformance cut,string region = "east",int week = 4) =>
            ActExpectations.Continuity(a,cut,region,week,.25);
        Check(Read(next.performance,"west") == null && Read(next.performance,week:2) == null,"unserved and simultaneous");
        double same = Read(next.performance).Value;
        next.performance.lead = "new";
        Check(Read(next.performance) < same,"lead replacement");
        next.performance.lead = "lead";
        next.performance.genre = Genre.Jazz;
        double crossover = Read(next.performance).Value;
        next.performance.lead = "new";
        Check(crossover > Read(next.performance),"familiar lead carries across");
        next = Cut("two");
        Check(Read(next.performance,week:108) < same,"preference decay");
        ActExpectations.Publish(a,next,4);
        ActExpectations.Observe(a,next.performance,"east",5,100);
        var third = Cut("three");
        ActExpectations.Publish(a,third,6);
        ActExpectations.Observe(a,third.performance,"east",7,100);
        var fourth = Cut("four");
        ActExpectations.Publish(a,fourth,8);
        Check(fourth.performance.formula && Read(fourth.performance,week:8) < same,"fourth cut fatigue");
        float critique = ActExpectations.Review(fourth.performance,PressFamily.Specialist);
        fourth.creativePlan.intent = ReleaseCreativeIntent.Experiment;
        Check(critique < 0 && ActExpectations.Review(fourth.performance,PressFamily.Trade) > 0 &&
            ActExpectations.Review(fourth.performance,PressFamily.Specialist) == critique,"reviewer tastes independent of intent");
        var fresh = Cut("fresh");
        fresh.performance.production = SongProduction.Layered;
        ActExpectations.Publish(a,fresh,9);
        Check(!fresh.performance.formula && ActExpectations.Review(fresh.performance,PressFamily.Specialist) > critique,"new backing breaks formula");
        var copy = Cut("copy"); copy.masterId = "one";
        ActExpectations.Publish(a,copy,10);
        Check(copy.performance.reissue && a.reception.catalogue.Count == 5,"reissue excluded");
        Check(Reload(RecordSaveData.From(fourth)).ToRecord().performance.formula &&
            Reload(a).reception.markets["east"].Count == 3,"saved audience and verdict inputs");

        var rt = new StationRuntime { preference = new() };
        for (int week=1;week<=9;week++) {
            rt.preference.Observe(first,StationFormat.Country,SpinTier.High,1,week);
            rt.preference.Observe(first,StationFormat.Country,SpinTier.High,1,week);
        }
        rt.preference.Refresh(rt,StationFormat.Country,9);
        double credit = rt.preference.Credit(next,StationFormat.Country,10,.9f);
        Check(credit is > 7 and < 10 && rt.Loyalty(a.artistId)>0,"one vote per rotated week");
        Check(rt.preference.Credit(copy,StationFormat.Country,10,.9f)==0,"same master");
        Check(rt.preference.Credit(next,StationFormat.Jazz,10,.9f)==0 &&
            rt.preference.Credit(next,StationFormat.Country,10,.1f)==0,"format and fit");
        Check(rt.preference.Credit(next,StationFormat.Country,62,.9f)<StationPreference.Minimum,"radio decay");
        Check(StationPreference.Weeks(4)==1 && StationPreference.Weeks(6)==2 && StationPreference.Weeks(12)==3,"graduated holds");
        Check(StationPreference.ReviewLength(1,1,false) == 1 && StationPreference.ReviewLength(1,1,true) == 2 &&
            StationPreference.ReviewLength(3,3,true) == 3,"request extension and cap");
        var meeting = new PlaylistMeeting.Input { Week = 2, Light = 1, TrackRecordSlots = 1, LimitTrackHolds = true,
            ListenerRequests = true, Candidates = {
                new PlaylistMeeting.Candidate { Id = "track", Prior = SpinTier.Light, TrackHoldStart = 1, LocalHoldWeeks = 1, RequestedExtension = true },
                new PlaylistMeeting.Candidate { Id = "ranked", Score = 1 }
            } };
        Check(PlaylistMeeting.Resolve(meeting).Seats[0].Id == "track","supported extension uses one light seat");
        meeting.ListenerRequests = false;
        Check(PlaylistMeeting.Resolve(meeting).Seats[0].Id == "ranked","request-free replay releases seat");
        Check(Reload(rt).preference.Credit(next,StationFormat.Country,10,.9f)==credit,"station persistence");
        var other = new StationPreference();
        other.Observe(first,StationFormat.Country,SpinTier.High,0,1);
        Check(other.Credit(next,StationFormat.Country,2,1)==0,"spins without response");
        var b = new ActProjectBrief { id = "pitch", year = 1960, creative = new ActCreativePlan {
            intent = ReleaseCreativeIntent.Statement, sound = new SonicSignature() } };
        var label = new AILabel { labelId = "label", archetype = LabelArchetype.JazzPrestige, riskTolerance = .5f };
        var poor = LabelAr.Pitch(label,a,b,100,50);
        Check(poor.proposed == Genre.Jazz && poor.agreed == Genre.Country,"budget constraint");
        var patron = LabelAr.Pitch(label,a,b,100,1000);
        label.archetype = LabelArchetype.TeenHitMachine;
        Check(patron.appetite > LabelAr.Pitch(label,a,b,100,1000).appetite,"different A&R preferences");
        ActGenreAnchor.Configure(new[] { "--act-arcs-v2" });
        Check(!ActExpectations.Enabled && ActCareerArcs.Enabled,"off reset");
        GD.Print($"Act expectation checks passed ({count})");
    }
}
