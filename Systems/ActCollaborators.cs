using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public sealed class ProducerProfile {
    public string id, name, labelId, city;
    public Genre specialty;
    public float ear, arrangement, studioCraft, discipline, groove, polish, edge, fee;
}

[Serializable]
public sealed class CollaboratorBond {
    public int projects, top40, misses, lastWeek;
    public float chemistry;
}

[Serializable]
public sealed class CreativeHistory {
    public Dictionary<string, CollaboratorBond> bonds = new(StringComparer.Ordinal);
    public string lastProducer;
    public int arranged, coProduced;
}

[Serializable]
public sealed class SessionCredits {
    public ProducerProfile producer;
    public string arranger, coProducer, previousProducer, project;
    public int week, sessions;
    public bool selfProduced, committed, hit, missed;
    internal SessionCredits ForSingle(Record single) {
        var copy = (SessionCredits)MemberwiseClone();
        copy.hit = copy.missed = false;
        copy.writers = single.isCover ? Array.Empty<string>() :
            ActCollaborators.Writers(CompositionCatalogService.GetSong(single.songId)).Intersect(writers).ToArray();
        copy.repeatWriters = 0;
        return copy;
    }
    public string[] crewNames = Array.Empty<string>();
    public string[] crew = Array.Empty<string>(), roles = Array.Empty<string>(), writers = Array.Empty<string>();
    public int repeatCrew, alternativeRepeats, repeatWriters;
    public float crewGroove;

    internal IEnumerable<string> Partners() {
        if (producer != null && !selfProduced) yield return producer.id;
        foreach (var id in crew) yield return "player:"+id;
        foreach (var id in writers) yield return id;
    }
}

public static class ActCollaborators {
    internal static bool Enabled;
    static float Unit(string key) => (float)BandLife.Unit(key);
    static float Bound(float x) => Math.Clamp(x, 0, 1);
    static float Recency(int week, CollaboratorBond b) => MathF.Pow(.5f, Math.Max(0,week-b.lastWeek)/78f);
    static float Trust(SimulatedArtist a, string key, int week) {
        if (a.collaborators?.bonds.GetValueOrDefault(key) is not { } b) return 0;
        float recent = Recency(week,b);
        return recent * Bound(.65f*b.chemistry + .35f*(b.top40-.5f*b.misses)/Math.Max(1,b.projects));
    }

    private static readonly Genre[] AllGenres = Enum.GetValues<Genre>();
    private static ulong cachedProducerSeed;
    private static readonly Dictionary<(string Id, string LabelId, string City), ProducerProfile> producerCache = new();

    // Two staff desks and two independent local producers. Recreate from stable IDs,
    // never from the current act or the order in which labels make bookings.
    static ProducerProfile Profile(string id, string labelId, string city) {
        ulong seed = BandLife.WorldSeed;
        if (seed != cachedProducerSeed) { producerCache.Clear(); cachedProducerSeed = seed; }
        var key = (id, labelId, city);
        if (producerCache.TryGetValue(key, out var cached)) return cached;
        float Draw(string axis) => Unit(id+"|"+axis);
        var profile = new ProducerProfile {
            id = id, labelId = labelId, city = city,
            name = People.Named($"{seed}|{id}", "producer", string.IsNullOrEmpty(city) ? null : city, female: Draw("first") < .12f).Full,
            specialty = AllGenres[(int)(Draw("style")*AllGenres.Length)%AllGenres.Length],
            ear = Draw("ear"), arrangement = Draw("score"), discipline = Draw("time"),
            studioCraft = .3f+.65f*Draw("craft"), groove = Draw("beat"), polish = Draw("finish"), edge = Draw("edge"),
            fee = labelId == null ? 80+140*Draw("fee") : 0
        };
        if (producerCache.Count >= 4096) producerCache.Clear();
        producerCache[key] = profile;
        return profile;
    }

    internal static SimulatedArtist Book(AILabel label, SimulatedArtist a, Record r, int week) {
        var plan = r.creativePlan = a.projectSound.SessionCopy();
        var h = a.collaborators;
        var c = plan.credits = new SessionCredits { week = week, project = r.recordId, previousProducer = h?.lastProducer };
        string city = LocalScenePersistenceService.SceneIdFor(label.geography?.basePlaceId);
        int dates = r.format == ReleaseFormat.Album ? 3 : 1;
        float budget = Math.Min(label.GetProductionCost(), Math.Max(0,label.cashReserves));
        var s = plan.sound;
        float best = float.NegativeInfinity;
        // Producer fees come out of the standard session envelope, like sideman scale.
        for (int i = 0; i < 4; i++) {
            bool staff = i < 2;
            if (!staff && string.IsNullOrEmpty(city)) continue;
            var p = Profile("producer:"+(staff ? "staff:"+label.labelId : "local:"+city)+":"+i, staff ? label.labelId : null, city);
            int load = dates + (p.discipline < .2f ? 1 : 0);
            if (p.fee*load > budget*.35f || SessionEmploymentService.Load(p.id,week)+load > SessionEmploymentService.MaxSessionsPerWeek) continue;
            float fit = 1-(Math.Abs(s.polish-p.polish)+Math.Abs(s.groove-p.groove)+Math.Abs(s.edge-p.edge))/3;
            float score = .45f*fit + .15f*p.arrangement + (p.specialty == a.primaryGenre ? .16f : 0)
                + .28f*Unit(r.recordId+"|"+p.id) + .32f*Trust(a,p.id,week);
            if (score <= best) continue;
            best = score;
            c.producer = p;
            c.sessions = load;
        }
        bool arrange = plan.auteur >= .55f && a.studioPerformance >= .48f;
        bool co = arrange && h?.arranged >= 2 && plan.studio >= .45f;
        if (co && h.coProduced >= 2 && budget >= 300 && (a.artistCreativeControl || plan.auteur >= .68f)
            && .45f*plan.auteur+.4f*a.studioPerformance+.3f*Unit("self|"+r.recordId) > best) {
            c.producer = new ProducerProfile { id = "act:"+a.artistId, name = a.stageName, city = city,
                studioCraft = a.studioPerformance, arrangement = plan.studio, ear = a.songwritingAbility,
                groove = s.groove, polish = s.polish, edge = s.edge, specialty = a.primaryGenre };
            c.selfProduced = true;
            c.sessions = dates;
        }
        if (c.producer is { } chosen) {
            c.arranger = arrange ? "act:"+a.artistId : chosen.id;
            if (co && !c.selfProduced) c.coProducer = "act:"+a.artistId;
            float weight = arrange ? .12f : .20f+.12f*chosen.arrangement;
            s.groove += weight*(chosen.groove-s.groove);
            s.polish += weight*(chosen.polish-s.polish);
            s.edge += weight*(chosen.edge-s.edge);
        }
        return a.ProjectView(a.primaryGenre, plan);
    }

    internal static List<Musician> Seat(SimulatedArtist a, IEnumerable<Musician> ranked, int size) {
        var filled = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active)
            .Select(m => m.primaryRole).ToHashSet();
        return ranked.Where(m => filled.Add(m.primaryRole)).Take(size).ToList();
    }

    internal static float CrewPreference(SimulatedArtist a, Record r, Musician m, int week) =>
        Enabled && r.creativePlan?.credits != null ? .24f*Trust(a,"player:"+m.personId,week) : 0;

    // Team credit requires both names on this song, never a union of LP personnel.
    internal static IEnumerable<string> Writers(SongComposition song) {
        if (song?.credits == null || song.credits.Count == 0) return Array.Empty<string>();
        List<string> ids = null;
        for (int i = 0; i < song.credits.Count; i++) {
            var x = song.credits[i];
            if (x.writerType != WriterEntityType.ProfessionalSongwriter || string.IsNullOrEmpty(x.writerId)) continue;
            ids ??= new List<string>(song.credits.Count);
            bool dup = false;
            for (int j = 0; j < ids.Count; j++) {
                if (string.Equals(ids[j], x.writerId, StringComparison.Ordinal)) { dup = true; break; }
            }
            if (!dup) ids.Add(x.writerId);
        }
        if (ids == null || ids.Count == 0) return Array.Empty<string>();
        var result = new List<string>(ids.Count);
        for (int i = 0; i < ids.Count; i++) {
            string id = ids[i];
            result.Add("writer:" + id);
            string other = CompositionCatalogService.GetProfessionalWriter(id)?.teamPartnerId;
            if (other != null && string.CompareOrdinal(id, other) < 0 &&
                ids.Contains(other) &&
                CompositionCatalogService.GetProfessionalWriter(other)?.teamPartnerId == id)
                result.Add("team:" + id + "+" + other);
        }
        return result;
    }

    internal static float SupplierPreference(SimulatedArtist a, string id, int week) {
        if (!Enabled || a.collaborators == null) return 0;
        float affinity = Trust(a,"writer:"+id,week);
        string other = CompositionCatalogService.GetProfessionalWriter(id)?.teamPartnerId;
        if (other != null && CompositionCatalogService.GetProfessionalWriter(other)?.teamPartnerId == id)
            affinity += Trust(a,"writer:"+other,week) + Trust(a,"team:"+id+"+"+other,week);
        return Math.Min(.18f,.12f*affinity);
    }

    internal static float Preference(SimulatedArtist a, SongComposition song) {
        if (!Enabled || song == null) return 1;
        float ear = a.projectSound?.credits?.producer?.ear ?? .5f;
        float affinity = 0;
        if (a.collaborators != null) {
            int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
            foreach (string id in Writers(song)) affinity += Trust(a,id,week);
        }
        return 1 + .18f*(ear-.5f)*(song.commercialHook-.5f) + Math.Min(.24f,.14f*affinity);
    }

    internal static void Finish(Record r, SimulatedArtist a, IReadOnlyList<Musician> players) {
        if (!Enabled || r.creativePlan?.credits is not { } c) return;
        c.crew = players.Select(m => m.personId).ToArray();
        c.crewNames = players.Select(m => m.FullName.Trim()).ToArray();
        c.roles = players.Select(m => m.primaryRole.ToString()).ToArray();
        c.repeatCrew = c.crew.Count(id => a.collaborators?.bonds.ContainsKey("player:"+id) == true);
        if (players.Count > 0) {
            c.crewGroove = players.Average(m => .6f*m.musicalVersatility+.4f*Unit("feel|"+m.personId));
            var sound = r.creativePlan.sound;
            sound.groove += .18f*(c.crewGroove-sound.groove);
            if (r.album != null)
                foreach (var track in ActPersona.FreshCuts(r))
                    track.danceability += .10f*(c.crewGroove-track.danceability);
        }
        // Covering an existing song doesn't mean the act worked with its author.
        var songs = r.album == null ? (r.isCover ? Array.Empty<string>() : new[] { r.songId })
            : ActPersona.FreshCuts(r).Where(t => !t.isCover).Select(t => t.songId);
        c.writers = songs.SelectMany(id => Writers(CompositionCatalogService.GetSong(id))).Distinct(StringComparer.Ordinal).ToArray();
        c.repeatWriters = c.writers.Count(id => a.collaborators?.bonds.ContainsKey(id) == true);
    }

    internal static void Commit(SimulatedArtist a, Record r) {
        if (!Enabled || r.creativePlan?.credits is not { committed:false } c || c.project != r.recordId) return;
        c.committed = true;
        var h = a.collaborators ??= new CreativeHistory();
        if (c.arranger == "act:"+a.artistId) h.arranged++;
        if (c.coProducer != null) h.coProduced++;
        h.lastProducer = c.producer?.id;
        if (c.producer != null && !c.selfProduced) SessionEmploymentService.Reserve(c.producer.id,c.week,c.sessions);
        foreach (string id in c.Partners()) {
            if (!h.bonds.TryGetValue(id,out var b)) h.bonds[id] = b = new CollaboratorBond();
            float compatibility = Unit(a.artistId+"|"+id);
            b.chemistry = Bound(.6f*Recency(c.week,b)*b.chemistry+.2f+.28f*compatibility);
            b.projects++;
            b.lastWeek = c.week;
        }
    }

    internal static void Reuse(Record album, Record single) {
        if (!Enabled || album.creativePlan?.credits is not { committed:true } c ||
            single.masterId?.StartsWith(album.recordId+"_t",StringComparison.Ordinal) != true) return;
        single.sessionFacts = album.sessionFacts;
        single.creativePlan = album.creativePlan.SessionCopy();
        single.creativePlan.credits = c.ForSingle(single);
    }

    internal static void Miss(SimulatedArtist a, Record r) {
        if (!Enabled || r.creativePlan?.credits is not { committed:true, hit:false, missed:false } c || a.collaborators == null) return;
        c.missed = true;
        foreach (string id in c.Partners())
            if (a.collaborators.bonds.TryGetValue(id,out var b)) b.misses++;
    }

    internal static void Hit(SimulatedArtist a, Record r) {
        if (!Enabled || r.creativePlan?.credits is not { committed:true, hit:false } c || a.collaborators == null) return;
        c.hit = true;
        foreach (string id in c.Partners())
            if (a.collaborators.bonds.TryGetValue(id,out var b)) {
                b.top40++;
                if (c.missed) b.misses--;
            }
        c.missed = false;
    }
}
