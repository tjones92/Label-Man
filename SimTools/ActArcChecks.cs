using System;
using System.Text.Json;
using Godot;
using Phase = ArtistArcPhase;

public static class ActArcChecks {
    public static void Run() {
        int checks = 0;
        void Check(bool ok, string name) {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        }
        SimulatedArtist Act() => new() { artistId = "arc-test", primaryGenre = Genre.Soul,
            members = new() { new Musician { personId = "voice", isLeadVocalist = true, isPrimaryWriter = true } },
            careerState = CareerState.NewSigning, evolution = new ArtistEvolutionProfile {
                eras = { new ArtistEraRecord { primaryGenre = Genre.Soul, startYear = 1960 } }
            } };
        Record Cut(string id, int week) => new() { artistId = "arc-test", recordId = id, masterId = id,
            primaryGenre = Genre.Soul, format = ReleaseFormat.Single, releaseDate = new GameDate(1960,1,1),
            creativePlan = new ActCreativePlan { sessionWeek = week } };
        Phase At(SimulatedArtist a, int week) {
            ActCareerArcs.Review(a,week,1960+week/52);
            return a.evolution.phase;
        }
        void Hit(SimulatedArtist a, Record r, int week) => ActCareerArcs.Hit(a,r,week,1960+week/52);
        void Issue(SimulatedArtist a, Record r, int week) => ActCareerArcs.Issue(a,r,week,1960+week/52);
        void Miss(SimulatedArtist a, string id, int week, float exposure = .5f) =>
            ActCareerArcs.Exit(a,new RecordRuntimeData(Cut(id,week-5)) {
                peakPosition = 77, awareness = exposure, unitsPressed = 5000, totalUnitsSold = 300, weeksSinceRelease = 5
            },week,1960);
        ActGenreAnchor.Configure(new[] { "--act-arcs-v2" });
        Check(ActPersona.Enabled && ActGenreAnchor.OrderProjects && (int)Phase.Legacy == 9,"compatibility");
        var a = Act();
        Check(At(a,1) == Phase.Formative,"novice");
        var first = Cut("first",2);
        Issue(a,first,2);
        Hit(a,first,2);
        Check(At(a,2) == Phase.Breakthrough,"live breakthrough");
        var reissue = Cut("reissue",3);
        reissue.masterId = "first";
        Hit(a,reissue,3);
        Check(At(a,3) == Phase.Breakthrough && a.arc.DistinctHits == 1,"same performance");
        Hit(a,Cut("second",4),4);
        Check(At(a,4) == Phase.Consolidation && a.evolution.eras.Count == 1 &&
            a.careerState == CareerState.NewSigning,"two hits without genre or contract change");
        Miss(a,"low",10,.01f);
        Miss(a,"first miss",10);
        Miss(a,"first miss",10);
        Check(At(a,10) == Phase.Consolidation && a.arc.weakRuns == 1,"limited distribution and duplicate exit");
        Miss(a,"second miss",11);
        Check(At(a,11) == Phase.Declining,"repeated decline");
        Hit(a,Cut("shelved",4),12);
        Check(At(a,12) != Phase.Comeback,"old session");
        Hit(a,Cut("new",74),75);
        Check(At(a,75) != Phase.Comeback,"one year away is not enough");
        ActCareerArcs.NationalWeek(a,84,1961);
        At(a,84);
        Hit(a,Cut("almost",181),187);
        Check(At(a,187) != Phase.Comeback,"holdover moves the clock");
        Hit(a,Cut("return",287),291);
        a = JsonSerializer.Deserialize<SimulatedArtist>(JsonSerializer.Serialize(a,SaveGameService.TestJsonOptions),SaveGameService.TestJsonOptions);
        Check(At(a,291) == Phase.Comeback,"fresh return survives save");
        int count = a.arc.chapters.Count;
        Check(At(a,291) == Phase.Comeback && At(a,292) == Phase.Comeback && count == a.arc.chapters.Count,"refresh idempotent");
        Issue(a,Cut("next",293),294);
        Check(At(a,294) == Phase.Consolidation,"review after comeback");
        var b = Act();
        b.top40Hits = 4;
        Check(At(b,1) == Phase.Consolidation,"opening veteran");
        for (int week=14;week<=66;week+=13) { b.totalRoyaltyEarnings += 50; At(b,week); }
        Check(b.evolution.phase == Phase.Legacy,"sustained catalogue");
        Hit(b,Cut("return",67),68);
        Check(At(b,68) != Phase.Comeback,"legacy alone never earns comeback");
        var failed = Act();
        Hit(failed,Cut("prior",1),2);
        At(failed,2);
        for (int i=1;i<=5;i++) {
            Miss(failed,"miss"+i,2+i*7);
            At(failed,2+i*7);
        }
        Check(failed.arc.weakRuns == 5,"five exposed misses");
        Hit(failed,Cut("recovery",38),40);
        Check(At(failed,40) == Phase.Comeback && failed.arc.weakRuns == 0,"national recovery after five misses");
        Hit(failed,Cut("another",42),44);
        Check(At(failed,44) == Phase.Consolidation,"spent streak");
        var c = Act();
        for (int i=1;i<=3;i++) Issue(c,Cut("single"+i,i),i);
        Check(At(c,4) == Phase.HitSeeking,"three projects");
        var lp = Cut("album",6);
        lp.format = ReleaseFormat.Album;
        lp.album = new Album { albumFormat = AlbumFormat.Concept };
        lp.creativePlan.intent = ReleaseCreativeIntent.Statement;
        Issue(c,lp,6);
        Check(At(c,6) == Phase.Conceptual,"released concept");
        c.members[0].fatigue = 3;
        c.members[0].wealth = 500;
        c.contractSinglesObligation = 1;
        At(c,13);
        Check(!ActCareerArcs.Resting(c),"honor commitments");
        c.contractReleases = 1;
        At(c,26);
        Check(ActCareerArcs.Resting(c) && c.arc.reviewWeek == 34,"voluntary break");
        c.members[0].fatigue = 0;
        At(c,34);
        Check(!ActCareerArcs.Resting(c) && c.arc.resumed == 34,"review and resume");
        var m = c.members[0];
        m.birthYear = 1920; m.growthOriginYear = 1960; m.roadYears = 3;
        m.formationVocalPower = m.formationVocalControl = .6f;
        m.ceilingVocal = .8f; m.effectiveHours = 1600;
        var aged = MemberGrowthService.Grown(m,1970);
        Check(aged.vocalPowerGrown < aged.vocalControlGrown && aged.vocalControlGrown > .6f,"practice and range");
        ActPersona.Ensure(c);
        c.members[0].personId = "replacement";
        c.members[0].stagePresence = .99f;
        ActPersona.Ensure(c);
        Check(c.arc.lineupChange > 0 && c.arc.lineupWeek >= 0,"audible lineup change");
        var d = Act();
        var e = Act();
        Hit(d,Cut("a",1),2); Hit(d,Cut("b",1),2);
        Hit(e,Cut("b",1),2); Hit(e,Cut("a",1),2);
        Check(At(d,2) == At(e,2) && d.arc.chapters[0].record == e.arc.chapters[0].record,"stable simultaneous hits");
        ActGenreAnchor.Configure(new[] { "--act-persona" });
        Check(!ActCareerArcs.Enabled && ActPersona.Enabled,"independent phase two");
        GD.Print($"Act arc checks passed ({checks})");
    }
}
