using System;
using System.Text.Json;
using Godot;
using Intent = ReleaseCreativeIntent;
using Trigger = ArtistEvolutionTrigger;

public static class ActPersonaChecks {
    public static void Run() {
        int checks = 0;
        void Check(bool ok, string name) {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        }
        T Reload<T>(T value) => JsonSerializer.Deserialize<T>(
            JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
        SimulatedArtist Artist(string id) => new() {
            artistId = id, formedYear = 1958, formationPrimaryGenre = Genre.Country, primaryGenre = Genre.Country,
            members = new() {
                new() { personId = "bass", primaryRole = MusicianRole.Bass, creativity = .1f, stagePresence = .25f },
                new() { personId = "lead", isLeadVocalist = true, isPrimaryWriter = true, creativity = .9f, stagePresence = .85f }
            }
        };
        ActGenreAnchor.Configure(new[] { "--act-persona" });
        Check(ActGenreAnchor.OrderProjects && ActGenreAnchor.Enabled, "proposal dependencies");
        var a = Artist("test");
        var p = ActPersona.Ensure(a);
        Check(p.current.groove == ActPersona.Ensure(Artist("test")).current.groove &&
            p.current.groove != ActPersona.Ensure(Artist("other")).current.groove, "repeatable individual signature");
        Check(Math.Abs(ActPersona.WriterCreativity(a)-.9f)<.001f,"writer not member zero");
        var band = Artist("instrumental");
        band.instrumentalPerformance = true;
        var inst = ActPersona.Ensure(band);
        Check(inst.current.voice == SongVocalApproach.Unknown && inst.current.lyric == SongLyricMode.Unknown, "no imaginary singer");
        float roots = p.formation.groove;
        var brief = new ActProjectBrief { id = "session", year = 1967, genre = Genre.Country };
        var first = brief.creative = ActPersona.Propose(a, brief, false);
        Check(first.intent == Intent.Consolidate && a.evolution.lastReleaseIntent == Intent.Unknown, "proposal is not issue");
        Check(a.ProjectView(brief).projectSound == first && a.projectSound == null, "isolated view even for native genre");
        var r = new Record { recordId = "master", creativePlan = first, danceability = .9f, controversy = .1f, originality = .5f,
            releaseDate = new GameDate(1967,1,1) };
        ActPersona.Realize(r, 1967);
        Check(r.danceability is >= 0 and <= 1 && r.controversy is >= 0 and <= 1 && p.recent.Count == 0, "unpaid take");
        ActPersona.Complete(a,r);
        ActPersona.Complete(a,r);
        Check(p.recent.Count == 1 && p.current.groove != roots && p.formation.groove == roots, "one imprint and stable roots");
        a.members.Reverse();
        float learned = p.current.groove;
        Check(ActPersona.Ensure(a).current.groove == learned, "lineup order");
        a.members[1].personId = "new bassist";
        a.members[1].stagePresence = 1;
        Check(ActPersona.Ensure(a).current.groove != learned && p.formation.groove == roots && p.recent.Count == 1, "person replacement");
        a.pendingDirectProject = brief;
        a = Reload(a);
        Check(a.persona.current.groove == p.current.groove && a.pendingDirectProject.creative.sound.groove == roots &&
            Reload(new ReleaseSlateItem { GenreBrief = brief }).GenreBrief.creative.intent == Intent.Consolidate, "persistence");
        ActCreativePlan Plan(Trigger trigger) {
            a.evolution.dominantTrigger = trigger;
            return ActPersona.Propose(a,brief,false);
        }
        var chase = Plan(Trigger.LabelPressure);
        Check(chase.intent == Intent.ChaseHit && ActPersona.Preference(chase,null,SongMaterialSource.ExternalProfessional,.95f) >
            ActPersona.Preference(chase,null,SongMaterialSource.ArtistWritten,.4f), "hook and professional pitch");
        var exp = Plan(Trigger.InternalTension);
        a.hitHistory = new() { evidence = { [Genre.Country] = 2 } };
        float pull = ActPersona.Signal(a,0,1967,first).Pull;
        Check(exp.intent == Intent.Experiment && pull > 0 && ActPersona.Signal(a,0,1967,exp).Pull == .5f*pull &&
            exp.sound.polish != first.sound.polish, "experiment changes backing and retention");
        exp.reference = new SessionSound { production = SongProduction.Overdubbed };
        Check(ActPersona.Production(exp,1960,1) == SongProduction.LiveInRoom, "experiment can strip back");
        exp.reference.production = SongProduction.LiveInRoom;
        Check(ActPersona.Production(exp,1960,1) == SongProduction.Overdubbed, "period limit");
        ActPersona.Complete(a,new Record { recordId = "lp", creativePlan = first, album = new Album {
            nonSingleTracks = new[] { new AlbumTrack { masterId = "shelved" } } } });
        Check(a.persona.recent.Count == 1, "reused album tracks do not teach twice");
        var statement = Plan(Trigger.CriticalBreakthrough);
        Check(statement.intent == Intent.Statement && ActPersona.Cohesion(statement,.8f,.5f) > ActPersona.Cohesion(first,.8f,.5f) &&
            ActPersona.Cohesion(statement,.8f,1) <= .8f, "statement and ceiling");
        Check(ActPersona.ConceptChance(statement,a,.9f) > ActPersona.ConceptChance(first,a,.3f), "concept resources");
        Check(ActPersona.LiveChance(first,a,1) == 0, "live needs catalogue");
        a.charted = 3;
        float live = ActPersona.LiveChance(first,a,0);
        a.livePerformance = .95f;
        Check(ActPersona.LiveChance(first,a,1) > live,"live performance and recent draw");
        Check(ActPersona.Tracks(statement,Genre.RockAndRoll,1967,10) < ActPersona.Tracks(statement,Genre.TeenPop,1960,10), "LP capacity");
        Check(Plan(Trigger.PeerInfluence).intent == Intent.Unknown, "missing peer");
        a.evolution.influences.Add(new() { sourceArtistId = "idol", year = 1967, sourceGenre = Genre.Soul, strength = .8f });
        a.evolution.influences.Add(new() { sourceArtistId = "future", year = 1968, sourceGenre = Genre.Folk, strength = 1 });
        var peer = Plan(Trigger.PeerInfluence);
        Check(peer.intent == Intent.FollowPeer && peer.target == Genre.Soul, "peer memory");
        a.evolution.rootsMode = true;
        var home = Plan(Trigger.None);
        Check(home.intent == Intent.ReturnToRoots && home.sound.groove == roots && home.target == Genre.Country, "return to original sound");
        ActPersona.Issue(a,Reload(RecordSaveData.From(r)).ToRecord());
        Check(a.evolution.lastReleaseIntent == Intent.Consolidate, "issue saved master despite later proposals");
        for (int i=0;i<6;i++) ActPersona.Complete(a,new Record { recordId = "side"+i, creativePlan = chase });
        Check(a.persona.recent.Count == 4 && a.persona.recent[0].master == "side2", "bounded history");
        ActGenreAnchor.Configure(Array.Empty<string>());
        Check(!ActPersona.Enabled && !ActGenreAnchor.Enabled, "off reset");
        GD.Print($"Act persona checks passed ({checks})");
    }
}
