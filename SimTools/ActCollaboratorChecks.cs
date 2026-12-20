using System;
using System.Linq;
using System.Text.Json;
using Godot;

public static class ActCollaboratorChecks {
    public static void Run() {
        int count = 0;
        void Check(bool ok, string name) {
            if (!ok) throw new InvalidOperationException(name);
            count++;
        }
        T Reload<T>(T value) => JsonSerializer.Deserialize<T>(
            JsonSerializer.Serialize(value,SaveGameService.TestJsonOptions),SaveGameService.TestJsonOptions);
        ActGenreAnchor.Configure(new[] { "--act-collaborators" });
        Check(ActExpectations.Enabled && ActCollaborators.Enabled,"dependencies");
        var a = new SimulatedArtist { artistId = "act1", stageName = "Test", studioPerformance = .99f,
            projectSound = new ActCreativePlan { sound = new SonicSignature { groove = .5f, polish = .5f }, auteur = 1, studio = 1 } };
        using var label = new AILabel { labelId = "first", cashReserves = 5000 };
        Record Cut(string id, int week) {
            var r = new Record { recordId = id, artistId = a.artistId, format = ReleaseFormat.Single, danceability = .65f };
            ActCollaborators.Book(label,a,r,week);
            return r;
        }
        var first = Cut("one",1);
        var c = first.creativePlan.credits;
        Check(c.producer != null && a.collaborators == null && a.projectSound.sound.groove == .5f &&
            a.projectSound.credits == null && !c.selfProduced,"unpaid proposal stays clean");
        SessionEmploymentService.Reserve(c.producer.id,1,10);
        var alternate = Cut("one",1);
        Check(alternate.creativePlan.credits.producer.id != c.producer.id &&
            first.creativePlan.sound.polish != alternate.creativePlan.sound.polish,"busy desk and sonic change");
        SessionEmploymentService.Reset();
        var bass = new Musician { personId = "bass", firstName = "Jean", lastName = "Hill", primaryRole = MusicianRole.Bass, musicalVersatility = 1 };
        var drums = new Musician { personId = "drums", primaryRole = MusicianRole.Drums };
        var booked = ActCollaborators.Seat(a,new[] { bass, bass, drums },4);
        Check(booked.Count == 2,"distinct rhythm seats");
        var comparison = Cut("one",1);
        ActCollaborators.Finish(first,a,new[] { bass });
        ActCollaborators.Finish(comparison,a,new[] { drums });
        ActPersona.Realize(first,1963);
        ActPersona.Realize(comparison,1963);
        Check(ArtistDetailPanel.SessionByline(first) == "", "unpaid session stays private");
        Check(first.danceability != comparison.danceability,"crew changes feel on identical material");
        var song = new SongComposition { commercialHook = .5f };
        song.credits.Add(new SongwriterCredit { writerId = "w", writerType = WriterEntityType.ProfessionalSongwriter });
        c.writers = ActCollaborators.Writers(song).ToArray();
        Check(c.writers.SequenceEqual(new[] { "writer:w" }),"solo writing credit");
        ActCollaborators.Commit(a,first);
        ActCollaborators.Commit(a,first);
        Check(ArtistDetailPanel.SessionByline(first).Contains("Jean Hill (Bass)") &&
            ArtistDetailPanel.SessionByline(first).Contains(c.producer.name),"public session credits");
        var b = a.collaborators.bonds["player:bass"];
        Check(b.projects == 1 && b.top40 == 0 && ActCollaborators.Preference(a,song) > 1,"paid once and repeat preference");
        Check(ActCollaborators.CrewPreference(a,first,bass,1) > ActCollaborators.CrewPreference(a,first,bass,80),"lazy decay");
        float chemistry = b.chemistry;
        ActCollaborators.Miss(a,first);
        Check(b.misses == 1 && b.chemistry == chemistry,"miss independent of chemistry");
        ActCollaborators.Hit(a,first);
        ActCollaborators.Hit(a,first);
        Check(b.misses == 0 && b.top40 == 1 && b.chemistry == chemistry,"reentry credited once");
        Check(Reload(a).collaborators.bonds["writer:w"].top40 == 1 &&
            Reload(RecordSaveData.From(first)).ToRecord().creativePlan.credits.crew.Single() == "bass","saved session");
        label.labelId = "second";
        var second = Cut("two",2);
        Check(second.creativePlan.credits.producer.labelId == "second" && a.collaborators.bonds.ContainsKey(c.producer.id),
            "label switch retains history without access");
        ActCollaborators.Commit(a,second);
        ActCollaborators.Commit(a,Cut("three",3));
        ActCollaborators.Commit(a,Cut("four",4));
        Check(a.collaborators.coProduced == 2,"two arranged dates before co-production");
        Check(Enumerable.Range(5,64).Any(i => Cut("r"+i,i).creativePlan.credits.selfProduced),"earned self-production");
        label.cashReserves = 0;
        Check(!Cut("short",8).creativePlan.credits.selfProduced,"self-production requires funds");
        ActGenreAnchor.Configure(new[] { "--act-expectations" });
        Check(!ActCollaborators.Enabled && ActCollaborators.Preference(a,song) == 1,"switch reset");
        GD.Print($"ACT_COLLABORATORS_PASS checks={count}");
    }
}
