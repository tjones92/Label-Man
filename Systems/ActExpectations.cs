using System;
using System.Collections.Generic;
using System.Linq;

// The public side of the master. Never read a brief, intention or private trait
// when deciding what listeners remember or what a critic heard.
[Serializable]
public sealed class PublicPerformance {
    public string master, lead;
    public Genre genre;
    public ReleaseFormat format;
    public int week;
    public float dance;
    public SongProduction production;
    public SongArchetype arrangement;
    public SongVocalApproach voice;
    public float? previousSimilarity;
    public bool formula, reissue;
    internal PublicPerformance Copy() => (PublicPerformance)MemberwiseClone();
}

[Serializable]
public sealed class FanExpectation {
    public PublicPerformance cut;
    public double buyers;
    public int lastWeek;
}

[Serializable]
public sealed class ActReception {
    public List<PublicPerformance> catalogue = new();
    public HashSet<string> issued = new();
    public Dictionary<string,List<FanExpectation>> markets = new(StringComparer.Ordinal);
}

public static class ActExpectations {
    internal static bool Enabled;
    internal static string Master(Record r) => r.format == ReleaseFormat.Album ? "lp:"+r.recordId :
        string.IsNullOrEmpty(r.PlugMasterId) ? r.recordId : r.PlugMasterId;

    internal static void Stamp(SimulatedArtist a, Record r) {
        if (!Enabled || a == null || r == null) return;
        var t = ActPersona.Taxonomy(r);
        var lead = a.instrumentalPerformance || t?.vocalPresence == SongVocalPresence.Instrumental ? null : a.GetLeadSinger();
        r.performance = new PublicPerformance { master = Master(r), genre = r.primaryGenre, format = r.format,
            lead = lead?.personId, dance = r.danceability, arrangement = t?.archetype ?? default,
            production = t?.production ?? default, voice = t?.vocalApproaches?.FirstOrDefault() ?? default };
    }

    internal static float Sound(PublicPerformance x, PublicPerformance y) {
        float sum = 1-Math.Min(1,Math.Abs(x.dance-y.dance)*3);
        int n = 1;
        void Compare(bool known, bool same) { if (known) { n++; if (same) sum++; } }
        Compare(x.lead != null && y.lead != null, x.lead == y.lead);
        Compare(x.voice != 0 && y.voice != 0, x.voice == y.voice);
        Compare(x.arrangement != 0 && y.arrangement != 0, x.arrangement == y.arrangement);
        Compare(x.production != 0 && y.production != 0, x.production == y.production);
        return sum/n;
    }

    static bool Close(PublicPerformance x, PublicPerformance y) =>
        x.genre == y.genre && x.arrangement != 0 && x.arrangement == y.arrangement &&
        (x.lead == null || y.lead == null || x.lead == y.lead) &&
        (x.production == 0 || y.production == 0 || x.production == y.production) && Sound(x,y) >= .9f;

    internal static void Publish(SimulatedArtist a, Record r, int week) {
        if (a == null || string.IsNullOrEmpty(r.recordId) || r.isPlayerOwned) return;
        var h = a.reception ??= new();
        if (r.performance == null) Stamp(a,r);
        var x = r.performance = r.performance.Copy();
        x.master = Master(r);
        x.week = week;
        if (!h.issued.Add(x.master) || r.projectRole is ProjectRecordRole.ExternalOrLegacy or ProjectRecordRole.AlbumExtraction ||
            r.album?.albumFormat == AlbumFormat.Compilation) {
            x.previousSimilarity = null;
            x.formula = false;
            x.reissue = true;
            return;
        }
        var prior = h.catalogue.Where(p => p.format == x.format && p.week < week).Take(3).ToArray();
        if (prior.Length > 0) x.previousSimilarity = Sound(x,prior[0]);
        x.formula = prior.Length == 3 && prior.All(p => Close(x,p));
        h.catalogue.Insert(0,x);
        int seen = 0;
        h.catalogue.RemoveAll(p => p.format == x.format && ++seen > 6);
    }

    // Only purchases attributable to returning listeners are evidence. A master
    // earns at most one vote, even with months of sales or a second issue.
    internal static void Observe(SimulatedArtist a, PublicPerformance x, string region, int week, double returning) {
        if (x == null || x.reissue || returning <= 0 || a.reception == null) return;
        var markets = a.reception.markets;
        if (!markets.TryGetValue(region,out var rows)) markets[region] = rows = new();
        var row = rows.Find(p => p.cut.master == x.master);
        if (row == null) {
            row = new FanExpectation { cut = x };
            rows.Add(row);
            rows.Sort((l,r) => l.cut.week != r.cut.week ? r.cut.week.CompareTo(l.cut.week) :
                string.CompareOrdinal(l.cut.master,r.cut.master));
            if (rows.Count > 6) rows.RemoveAt(6);
        }
        if (row.buyers >= 100) return;
        row.buyers = Math.Min(100,row.buyers+returning);
        row.lastWeek = week;
    }

    internal static double? Continuity(SimulatedArtist a, PublicPerformance x, string region, int week, double fallback) {
        if (x == null || x.reissue || a.reception == null || !a.reception.markets.TryGetValue(region,out var rows)) return null;
        double weight = 0, match = 0;
        int heard = 0, repeats = 0;
        foreach (var row in rows) {
            var y = row.cut;
            if (y.master == x.master || row.lastWeek >= week) continue;
            double w = row.buyers/100*Math.Pow(.5,(week-row.lastWeek)/52d);
            double genre = x.genre == y.genre ? 1 : .25+.45*GenreMarketMomentumService.GetAdjacency(y.genre,x.genre);
            weight += w;
            match += w*(.65*genre+.35*Sound(x,y));
            if (w >= .1 && heard++ < 3 && Close(x,y)) repeats++;
        }
        if (weight <= 0) return null;
        double learned = match/weight * (repeats == 3 ? .9 : 1);
        return Math.Clamp(fallback + Math.Min(1,weight)*(learned-fallback),.05,1);
    }

    internal static float Review(PublicPerformance x, PressFamily outlet) {
        if (x?.previousSimilarity == null || x.reissue) return 0;
        bool specialist = outlet is PressFamily.Specialist or PressFamily.RockCriticism;
        if (x.formula) return specialist ? -.09f : .025f;
        return specialist && x.previousSimilarity < .55f ? .035f : 0;
    }
}

public enum LabelArProfile { HitFactory, Patron, Roots, Corporate }

[Serializable]
public sealed class AlbumPitch {
    public LabelArProfile profile;
    public Genre proposed, agreed;
    public bool familiar, control;
    public float exposure, available, appetite;
}

public static class LabelAr {
    internal static LabelArProfile Profile(AILabel label) => label.archetype switch {
        LabelArchetype.SoulFactory or LabelArchetype.TeenHitMachine or LabelArchetype.ComedyNovelty => LabelArProfile.HitFactory,
        LabelArchetype.JazzPrestige or LabelArchetype.FolkBoutique or LabelArchetype.RockRebel or LabelArchetype.PsychedelicRock => LabelArProfile.Patron,
        LabelArchetype.BluesRoots or LabelArchetype.CountrySpecialist or LabelArchetype.GospelPowerhouse
            or LabelArchetype.LatinSpecialist or LabelArchetype.CaribbeanImporter => LabelArProfile.Roots,
        _ => LabelArProfile.Corporate
    };

    internal static float Priority(AILabel l, SimulatedArtist a, ReleaseFormat format) {
        if (l.isPlayerOwned) return 0;
        float standing = Math.Clamp(.6f*a.criticalAcclaim+.4f*a.culturalStanding,0,1);
        return Profile(l) switch {
            LabelArProfile.Patron => format == ReleaseFormat.Album ? .18f*standing : 0,
            LabelArProfile.HitFactory => format == ReleaseFormat.Single && a.hitHistory != null ? .06f : 0,
            LabelArProfile.Roots => .08f*(.5f-(a.persona?.current.polish ?? .5f)),
            _ => a.evolution?.phase == ArtistArcPhase.Consolidation ? .04f : 0
        };
    }

    // A&R can agree to price an unfamiliar LP. The same assembly, profit,
    // capacity and cash gates still apply to the agreed project.
    internal static AlbumPitch Pitch(AILabel l, SimulatedArtist a, ActProjectBrief b, float exposure, float available) {
        var plan = b.creative;
        var home = GenreCatalog.MapLegacy(a.primaryGenre,b.year);
        if (l.isPlayerOwned || plan == null || plan.intent is not (ReleaseCreativeIntent.Statement or
            ReleaseCreativeIntent.Experiment or ReleaseCreativeIntent.FollowPeer or ReleaseCreativeIntent.ReturnToRoots)) return null;
        Genre target = GenreCatalog.MapLegacy(plan.target ?? a.secondaryGenre,b.year);
        if (target == home || !GenreSupplyService.IsAvailableForNewSupply(target,b.year) ||
            target == Genre.PsychedelicRock && !GenreSupplyService.IsPsychedelicTransitionCompatible(home,b.year)) return null;
        var profile = Profile(l);
        bool known = a.reception?.catalogue.Any(x => x.genre == target) == true;
        float prior = profile switch {
            LabelArProfile.Patron => .18f, LabelArProfile.HitFactory => -.18f,
            LabelArProfile.Roots => .15f-.35f*plan.sound.polish,
            _ => target is Genre.EasyListening or Genre.TraditionalPop ? .08f : -.12f
        };
        float appetite = Math.Clamp(prior+.25f*l.riskTolerance+.22f*a.criticalAcclaim+
            .12f*a.culturalStanding+(known ? .22f : 0)+(a.artistCreativeControl ? .18f : 0)+
            .08f*Math.Min(2,a.top40Hits)-.2f*exposure/Math.Max(1,available),0,1);
        bool accept = available >= exposure && BandLife.Unit($"ar|{l.labelId}|{a.artistId}|{b.id}") < appetite;
        return new AlbumPitch { profile = profile, proposed = target, agreed = accept ? target : home,
            familiar = known, control = a.artistCreativeControl, exposure = exposure, available = available, appetite = appetite };
    }
}
