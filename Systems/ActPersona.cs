using System;
using System.Collections.Generic;
using System.Linq;
using Intent = ReleaseCreativeIntent;

// Named fields keep old snapshots readable when the signature grows.
[Serializable]
public sealed class SonicSignature {
    public float groove, tempo, edge, polish;
    public SongLyricMode lyric, alternate;
    public SongVocalApproach voice;
    public SonicSignature Copy() => (SonicSignature)MemberwiseClone();
}

[Serializable]
public sealed class ArtistSonicPersona {
    public SonicSignature formation, current, lineup;
    public Genre? roots;
    public ulong lineupHash;
    public float consistency, sequelTendency, auteurDrive, studioAffinity;
    public List<SessionSound> recent = new();
}

[Serializable]
public sealed class SessionSound {
    public string master;
    public float dance;
    public SongProduction production;
    public SongArchetype archetype;
}

[Serializable]
public sealed class ActCreativePlan {
    public Intent intent;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? sessionWeek;
    public Genre? target;
    public SonicSignature sound;
    public float consistency, auteur, studio, concept, ambition;
    public SessionSound reference;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SessionCredits credits;
    internal ActCreativePlan SessionCopy() {
        var copy = (ActCreativePlan)MemberwiseClone();
        copy.sound = sound.Copy();
        return copy;
    }
}

public static class ActPersona {
    public static bool Enabled { get; internal set; }
    static float Unit(string id) => (float)BandLife.Unit(id);
    static float Bound(float x) => Math.Clamp(x, 0, 1);
    static float Mix(float a, float b, float w) => a + (b-a)*w;

    // Work on a part, after actual roles have been assigned. Preserve broad overlap.
    internal static void Practice(SimulatedArtist act) {
        foreach (var m in act.members) {
            if (m.primaryRole == MusicianRole.BackingVocals || m.primaryRole is MusicianRole.Drums or MusicianRole.Bass)
                m.musicalVersatility = Mix(m.musicalVersatility, .75f, .08f);
            if (act.primaryGenre is Genre.Jazz or Genre.Classical && !m.isLeadVocalist)
                m.technicalSkill = Mix(m.technicalSkill, .8f, .09f);
            if (act.primaryGenre is Genre.RockAndRoll or Genre.RnB && m.isLeadVocalist)
                m.stagePresence = Mix(m.stagePresence, .8f, .09f);
        }
    }

    internal static float WriterCreativity(SimulatedArtist act) {
        var writers = act.GetWriters();
        return writers.Count == 0 ? act.songwritingAbility :
            writers.Sum(w => w.Member.creativity*w.Weight)/writers.Sum(w => w.Weight);
    }

    static SonicSignature Players(SimulatedArtist act) {
        var members = act.members.Where(m => m.isActive).OrderBy(m => m.personId, StringComparer.Ordinal).ToArray();
        var lead = members.FirstOrDefault(m => m.isLeadVocalist) ?? members.FirstOrDefault(m => m.primaryRole == MusicianRole.LeadVocals);
        var rhythm = members.Where(m => m.primaryRole is MusicianRole.Bass or MusicianRole.Drums or MusicianRole.Percussion).ToArray();
        var writer = members.FirstOrDefault(m => m.isPrimaryWriter) ?? lead;
        float Mean(Func<Musician,float> value) => members.Length == 0 ? .5f : members.Average(value);
        var s = new SonicSignature {
            groove = rhythm.Length > 0 ? rhythm.Average(m => .6f*m.stagePresence + .4f*Unit(m.personId+"|beat")) : Mean(m => m.stagePresence),
            tempo = Mean(m => .5f*m.stagePresence + .5f*Unit(m.personId+"|pace")),
            edge = .5f*(writer?.creativity ?? .5f) + .5f*(lead?.stagePresence ?? .5f),
            polish = Mean(m => m.studioEfficiency)
        };
        if (act.instrumentalPerformance || lead == null) return s;
        s.voice = members.Any(m => m.primaryRole == MusicianRole.BackingVocals) ? SongVocalApproach.HarmonyBlend :
            lead.stagePresence > .65f ? SongVocalApproach.Belted :
            lead.studioEfficiency > .55f ? SongVocalApproach.Crooned : SongVocalApproach.Conversational;
        s.lyric = act.primaryGenre is Genre.Folk or Genre.Country ? SongLyricMode.Narrative :
            s.voice == SongVocalApproach.HarmonyBlend ? SongLyricMode.CallAndResponse : SongLyricMode.RomanticAddress;
        s.alternate = writer?.creativity > .65f ? SongLyricMode.Confessional :
            s.lyric == SongLyricMode.RomanticAddress ? SongLyricMode.Narrative : SongLyricMode.RomanticAddress;
        return s;
    }

    internal static ArtistSonicPersona Ensure(SimulatedArtist act) {
        var hash = ArtistEvolutionService.ActiveLineupHash(act);
        if (act.persona?.lineupHash == hash) return act.persona;
        var players = Players(act);
        if (act.persona is { } old) {
            var c = old.current;
            if (ActCareerArcs.Enabled && act.arc != null) {
                act.arc.lineupWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
                act.arc.lineupChange = .32f*(Math.Abs(players.groove-old.lineup.groove) +
                    Math.Abs(players.polish-old.lineup.polish) + Math.Abs(players.tempo-old.lineup.tempo) +
                    Math.Abs(players.edge-old.lineup.edge))/4 + (players.voice == old.lineup.voice ? 0 : .15f);
            }
            c.groove = Bound(c.groove + .32f*(players.groove-old.lineup.groove));
            c.tempo = Bound(c.tempo + .32f*(players.tempo-old.lineup.tempo));
            c.edge = Bound(c.edge + .32f*(players.edge-old.lineup.edge));
            c.polish = Bound(c.polish + .32f*(players.polish-old.lineup.polish));
            c.voice = players.voice; c.lyric = players.lyric; c.alternate = players.alternate;
            old.lineup = players; old.lineupHash = hash;
            return old;
        }
        var scene = act.sceneParticipations?.OrderBy(p => p.startYear).ThenBy(p => p.startWeek).FirstOrDefault()?.sceneId
            ?? act.geography?.basePlaceId;
        float Draw(string key) => Unit($"{SimulationSeedBootstrap.RequestedSeed}|{act.artistId}|sound|{key}");
        float Bias(string key, float part, float prior) => .48f*Draw(key) + .32f*part + .12f*prior +
            .08f*(scene == null ? .5f : Unit(scene+"|"+key));
        var s = players.Copy();
        var genre = act.primaryGenre;
        bool dance = genre is Genre.RnB or Genre.Soul or Genre.Funk or Genre.RockAndRoll;
        s.groove = Bias("beat", players.groove, dance ? .95f : .4f);
        s.tempo = Bias("pace", players.tempo, dance ? .85f : .45f);
        s.edge = Bias("edge", players.edge, genre == Genre.GarageRock ? .9f : .45f);
        s.polish = Bias("room", players.polish, genre is Genre.EasyListening or Genre.TraditionalPop ? .9f : .4f);
        return act.persona = new ArtistSonicPersona {
            formation = s.Copy(), current = s, lineup = players, lineupHash = hash,
            roots = act.formedYear > 0 ? act.formationPrimaryGenre : null,
            consistency = .25f+.7f*Draw("range"), sequelTendency = Draw("sequel"),
            auteurDrive = .5f*Draw("control")+.5f*(act.evolution?.artisticAmbition ?? .5f),
            studioAffinity = .5f*Draw("studio")+.5f*players.polish
        };
    }

    internal static ActCreativePlan Propose(SimulatedArtist act, ActProjectBrief brief, bool album) {
        ArtistEvolutionService.Initialize(act, brief.year);
        if (act.evolution == null) {
            act.evolution = new ArtistEvolutionProfile { confidence = .5f, artisticCenter = act.primaryGenre };
            ArtistEvolutionService.DeriveDisposition(act, act.evolution);
        }
        ArtistEvolutionService.RefreshDispositionIfLineupChanged(act);
        var e = act.evolution;
        if (ActCareerArcs.Enabled) ActCareerArcs.Ensure(act,brief.week,brief.year);
        var p = Ensure(act);
        var intent = ArtistEvolutionPressureService.Intent(e);
        if (intent == Intent.Consolidate && act.consecutiveFlops >= 2) intent = Intent.ChaseHit;
        if (intent == Intent.Consolidate && album && e.conceptualThinking+p.auteurDrive > 1.16f) intent = Intent.Statement;
        if (intent == Intent.Consolidate && p.recent.Count > 0 &&
            Unit(brief.id+"|risk") < e.experimentalAppetite*e.confidence*(1-p.sequelTendency)) intent = Intent.Experiment;
        if (ActCareerArcs.Enabled && !act.isPlayerOwned && act.artistCreativeControl &&
            intent == Intent.ChaseHit && e.dominantTrigger == ArtistEvolutionTrigger.LabelPressure &&
            p.auteurDrive > e.commercialPragmatism)
            intent = album && e.conceptualThinking >= .55f ? Intent.Statement : Intent.Consolidate;
        var plan = new ActCreativePlan { intent = intent, sound = p.current.Copy(), reference = p.recent.LastOrDefault(),
            consistency = p.consistency, auteur = p.auteurDrive, studio = p.studioAffinity,
            concept = e.conceptualThinking, ambition = e.artisticAmbition };
        if (ActCareerArcs.Enabled && act.arc.lineupWeek >= 0 && brief.week-act.arc.lineupWeek is >= 0 and < 13)
            plan.consistency *= 1-act.arc.lineupChange;
        var s = plan.sound;
        switch (intent) {
            case Intent.Consolidate when plan.reference != null:
                s.groove = Mix(s.groove, plan.reference.dance, .25f+.35f*p.sequelTendency);
                break;
            case Intent.ChaseHit:
                s.tempo = Mix(s.tempo, .85f, .45f);
                break;
            case Intent.Experiment:
                // Change the backing within contemporary means. A dry take is a real departure too.
                bool strip = plan.reference?.production is SongProduction.Overdubbed or SongProduction.Layered or SongProduction.Constructed;
                s.polish = Mix(s.polish, strip ? .05f : .95f, .28f);
                plan.consistency *= .5f;
                break;
            case Intent.ReturnToRoots:
                plan.target = p.roots;
                s.groove = p.formation.groove; s.tempo = p.formation.tempo;
                s.polish = p.formation.polish; s.edge = p.formation.edge;
                break;
            case Intent.FollowPeer:
                var peer = (e.influences ?? new()).Where(i => i.strength > 0 && i.year <= brief.year && brief.year-i.year < CulturalMemoryService.InfluenceMemoryYears &&
                    !string.IsNullOrEmpty(i.sourceArtistId) && i.sourceArtistId != act.artistId).OrderByDescending(i =>
                        i.strength*(CulturalMemoryService.InfluenceMemoryYears-(brief.year-i.year))).FirstOrDefault();
                if (peer.strength > 0) {
                    plan.target = peer.sourceGenre;
                    var heard = ArtistManager.Instance?.GetArtist(peer.sourceArtistId)?.persona?.recent.LastOrDefault();
                    if (heard != null) s.groove = Mix(s.groove, heard.dance, .4f);
                } else plan.intent = Intent.Unknown;
                break;
        }
        return plan;
    }

    internal static ActGenreAnchor.Signal Signal(SimulatedArtist artist, int week, int year, ActCreativePlan plan) {
        var s = ActGenreAnchor.Enabled ? ActGenreAnchor.Read(artist, week, year) : default;
        return plan?.intent == Intent.Experiment ? s with { Pull = s.Pull*.5f } : s;
    }

    internal static int Tracks(ActCreativePlan p, Genre genre, int year, int roll, bool concept = false) {
        bool longCuts = genre == Genre.Jazz || year >= 1967 &&
            (concept || p.intent == Intent.Statement || GenreCatalog.Get(genre).Family == GenreFamily.Rock);
        return Math.Clamp(roll + (p.auteur > .65f ? -1 : 0) + (longCuts ? -1 : 1), longCuts ? 8 : 10, longCuts ? 11 : 12);
    }

    internal static float Cohesion(ActCreativePlan p, float ceiling, float draw) =>
        ceiling*Bound(.25f+.45f*p.concept+.2f*p.ambition+.15f*p.auteur+
            (p.intent == Intent.Statement ? .10f : 0)+.34f*(draw-.5f));

    internal static float ConceptChance(ActCreativePlan p, SimulatedArtist act, float craft) {
        float score = 2*p.concept + p.ambition + p.auteur + craft + Bound(act.criticalAcclaim)
            + Math.Min(.5f, act.totalReleases*.05f) + (p.intent == Intent.Statement ? .5f : 0);
        return 1/(1+MathF.Exp(2*(3.8f-score)));
    }

    internal static float LiveChance(ActCreativePlan p, SimulatedArtist act, float draw) =>
        act.charted + act.top40Hits < 2 ? 0 : Bound(.02f+.25f*act.livePerformance*act.livePerformance+
            .12f*Bound(draw)+.09f*(.5f-p.studio));

    internal static float Stereo(ActCreativePlan p, SimulatedArtist act, AILabel label, float prior) =>
        Bound(prior+.2f*(p.sound.polish-.5f)+.18f*(act.studioPerformance-.5f)+
            (label.tier == LabelTier.Major ? .06f : -.04f)+
            (act.primaryGenre is Genre.Jazz or Genre.TraditionalPop or Genre.EasyListening ? .12f : -.04f));

    internal static SongProduction Production(ActCreativePlan p, int year, float craft) {
        int ceiling = year < 1963 || craft < .35f ? 1 : year < 1966 || craft < .65f ? 2 : 3;
        float polish = .75f*p.sound.polish+.25f*p.studio;
        int level = polish < (year < 1963 ? .48f : .36f) ? 0 : polish < .60f ? 1 : polish < .78f ? 2 : 3;
        if (p.intent == Intent.Experiment && p.reference is { production: not SongProduction.Unknown } prior &&
            level == (int)prior.production-1) level = level > 0 ? level-1 : 1;
        return SongProduction.LiveInRoom + Math.Min(level, ceiling);
    }

    static float Pace(string pace) => pace switch {
        "fast" or "bright" or "jaunty" or "two-beat" => .9f,
        "slow" or "measured" or "sustained" => .1f,
        "swing" or "syncopated" or "shuffle" => .7f, _ => .5f
    };

    internal static float Distance(ActCreativePlan p, string pace, SongArchetype shape) {
        float cost = Math.Abs(Pace(pace)-p.sound.tempo)*.022f;
        if (p.reference?.archetype == shape && shape != SongArchetype.Unknown)
            cost += p.intent == Intent.Experiment ? .02f : p.intent == Intent.Consolidate ? -.008f : 0;
        return cost;
    }

    internal static float Preference(ActCreativePlan p, SongTaxonomy t, SongMaterialSource source, float hook) {
        if (p == null) return 1;
        var s = p.sound;
        float weight = p.intent == Intent.ChaseHit ? .75f+.5f*hook+
            (source is SongMaterialSource.ExternalProfessional or SongMaterialSource.LabelStaffWriter ? .25f : 0) : 1;
        if (t == null) return weight;
        if (p.target == t.primaryGenre) weight += .25f;
        if (s.voice != SongVocalApproach.Unknown && t.vocalPresence != SongVocalPresence.Instrumental) {
            if (t.vocalApproaches?.Contains(s.voice) == true) weight += .16f;
            if (t.lyricModes?.Contains(s.lyric) == true) weight += p.intent == Intent.Statement ? .45f : .25f;
            else if (t.lyricModes?.Contains(s.alternate) == true) weight += .12f;
        }
        return weight * (1.1f-.35f*Math.Abs(Pace(t.pace)-s.tempo));
    }

    internal static float Dance(ActCreativePlan p, float roll, SongTaxonomy t) =>
        Bound(.65f*p.sound.groove+.25f*p.sound.tempo+.1f*Pace(t?.pace)+(roll-.5f)*(.30f-.2f*p.consistency));

    internal static void Realize(Record r, int year) {
        if (r.creativePlan is not { } p) return;
        var t = Taxonomy(r);
        r.danceability = r.album == null ? Dance(p,(r.danceability-.3f)/.65f,t) :
            r.album.GetAllTracks().Select(x => x.danceability).DefaultIfEmpty(r.danceability).Average();
        bool pointed = t?.lyricModes?.Any(l => l is SongLyricMode.TopicalTestimony or SongLyricMode.InvectiveAccusation) == true;
        r.controversy = Bound(.18f*p.sound.edge + (pointed ? year < 1965 ? .09f : .06f : 0) + (r.controversy-.1f)*.22f);
        if (r.primaryGenre == Genre.Gospel) r.controversy = Math.Min(.05f,r.controversy);
        if (r.album == null && t != null && p.reference is { } prior && prior.archetype != SongArchetype.Unknown) {
            float variation = Math.Abs(r.danceability-prior.dance) + (prior.production != t.production ? .25f : 0)
                + (prior.archetype != t.archetype ? .4f : 0);
            r.originality = Bound(r.originality + .1f*(variation-.35f));
        }
    }

    internal static SongTaxonomy Taxonomy(Record r) {
        string id = r.album == null ? r.PlugMasterId : FreshCuts(r).FirstOrDefault()?.masterId;
        return string.IsNullOrEmpty(id) ? null : PolarSongMetadataService.Get(id)?.taxonomy;
    }

    // Existing singles and shelved tracks keep their own master IDs, even after a promo moves to trackRefs.
    internal static IEnumerable<AlbumTrack> FreshCuts(Record r) {
        string prefix = r.recordId + "_t";
        return r.album.GetAllTracks().Where(t => t.masterId?.StartsWith(prefix, StringComparison.Ordinal) == true);
    }

    internal static void Complete(SimulatedArtist act, Record r) {
        if (!Enabled || r.creativePlan == null || act.persona is not { } p) return;
        var cuts = r.album == null ? null : FreshCuts(r).ToArray();
        if (cuts?.Length == 0) return;
        float dance = cuts == null ? r.danceability : cuts.Average(t => t.danceability);
        string id = cuts == null ? r.PlugMasterId : cuts[0].masterId;
        if (string.IsNullOrEmpty(id)) id = r.recordId;
        if (p.recent.Any(x => x.master == id)) return;
        if (ActCareerArcs.Enabled) r.creativePlan.sessionWeek ??= ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
        ActCollaborators.Commit(act, r);
        var t = Taxonomy(r);
        var c = p.current;
        c.groove = Mix(c.groove, dance, .06f);
        if (t?.pace != null) c.tempo = Mix(c.tempo, Pace(t.pace), .05f);
        if (t != null && t.production != SongProduction.Unknown && p.recent.Any(x => x.production == t.production))
            c.polish = Mix(c.polish, ((int)t.production-1)/3f, .05f);
        p.recent.Add(new SessionSound { master = id, dance = dance, production = t?.production ?? default,
            archetype = t?.archetype ?? default });
        if (p.recent.Count > 4) p.recent.RemoveAt(0);
    }

    internal static void Issue(SimulatedArtist act, Record r) {
        if (act?.evolution != null && r.creativePlan != null) act.evolution.lastReleaseIntent = r.creativePlan.intent;
    }
}
