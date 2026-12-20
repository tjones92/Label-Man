using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Dates here are chart weeks, including the opening chart at week zero.
[Serializable]
public sealed class ActHitHistory {
    public Dictionary<Genre, double> evidence = new();
    public Dictionary<Genre, int> lastAward = new();
    public Dictionary<string, int> paid = new(StringComparer.Ordinal);
    public int week;
    public int misses;
}

// A slate item owns this snapshot through material holds and cash retries.
[Serializable]
public sealed class ActProjectBrief {
    internal GenreSupplyService.GenreSelection Selection => new(genre, retainedIdentity, usedFloor, retainedAnchor);
    public string id;
    public int week, year;
    public Genre genre;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ActCreativePlan creative;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AlbumPitch pitch;
    public bool retainedIdentity, retainedAnchor, annualFloor, usedFloor;
    public Genre? anchor, albumOption;
    public float evidence, pull;
    public int misses;

    // Open plans reserve a floor place, never a completed release. Cancelled and
    // prepared slots fall out automatically, including after a save/load.
    internal static Genre[] Outstanding(Genre[] required, IEnumerable<ReleaseSlateItem> items,
        IReadOnlyDictionary<Genre, int> booked, int year) {
        if (required.Length == 0 || items == null) return required;
        var held = new Dictionary<Genre, int>();
        foreach (var item in items) {
            if (item.GenreBrief is not { } brief || brief.year != year || item.PreparedRecord != null ||
                item.PreparedWeek != null || !LabelReleaseProgramme.IsOpen(item)) continue;
            held[brief.genre] = held.GetValueOrDefault(brief.genre) + 1;
        }
        return required.Where(g => booked.GetValueOrDefault(g) + held.GetValueOrDefault(g) < 3).ToArray();
    }
}

public static class ActGenreAnchor {
    public static bool Enabled { get; private set; }
    public static bool OrderProjects { get; private set; }
    private static float scale = 1f;

    internal static void Configure(IEnumerable<string> arguments) {
        var args = arguments?.ToArray() ?? Array.Empty<string>();
        ActHistory.Enabled = args.Contains("--act-history");
        ActCollaborators.Enabled = ActHistory.Enabled || args.Contains("--act-collaborators");
        ActExpectations.Enabled = ActCollaborators.Enabled || args.Contains("--act-expectations");
        ActCareerArcs.Enabled = ActExpectations.Enabled || args.Contains("--act-arcs-v2");
        ActPersona.Enabled = ActCareerArcs.Enabled || args.Contains("--act-persona");
        Enabled = ActPersona.Enabled || args.Contains("--act-genre-anchor");
        OrderProjects = ActPersona.Enabled || args.Contains("--act-genre-anchor-material");
        const string prefix = "--act-genre-anchor-scale=";
        var values = args.Where(s => s.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        scale = 1;
        if (values.Length > 1 || values.Length == 1 && (!float.TryParse(values[0][prefix.Length..],
            NumberStyles.Float, CultureInfo.InvariantCulture, out scale) || !float.IsFinite(scale) || scale < 0))
            throw new ArgumentException("Supply one finite, nonnegative genre anchor scale.");
        if (!Enabled && (values.Length > 0 || OrderProjects))
            throw new ArgumentException("Genre anchor options require --act-genre-anchor.");
    }

    // Quarter units keep milestone increments exact, including half-weight albums.
    internal static int Tier(int peak, ReleaseFormat format) =>
        (peak switch { 1 => 4, >= 2 and <= 10 => 3, >= 11 and <= 40 => 2, _ => 0 }) *
        (format == ReleaseFormat.Album ? 1 : 2);

    private static double Decay(int elapsed) => Math.Pow(.5, Math.Max(0, elapsed) / 52d);

    internal static void Observe(SimulatedArtist artist, RecordRuntimeData runtime, int week, int year) {
        var record = runtime.baseRecord;
        int tier = Tier(runtime.peakPosition, record.format);
        if (tier <= runtime.anchorTierCredited || string.IsNullOrEmpty(record.recordId)) return;
        string key = record.format == ReleaseFormat.Album ? "lp:" + record.recordId :
            string.IsNullOrEmpty(record.PlugMasterId) ? record.recordId : record.PlugMasterId;
        var state = artist.hitHistory ??= new ActHitHistory();
        if (week < state.week) return;
        int prior = Math.Max(runtime.anchorTierCredited, state.paid.GetValueOrDefault(key));
        runtime.anchorTierCredited = tier;
        if (tier <= prior) return;
        if (week > state.week) {
            double factor = Decay(week - state.week);
            foreach (var g in state.evidence.Keys) state.evidence[g] *= factor;
        }
        var genre = GenreCatalog.MapLegacy(record.primaryGenre, year);
        state.evidence[genre] = state.evidence.GetValueOrDefault(genre) + (tier - prior) * .25;
        state.paid[key] = tier;
        state.lastAward[genre] = state.week = week;
        state.misses = 0;
    }

    internal static void Complete(SimulatedArtist artist, RecordRuntimeData runtime) {
        // Called inside the existing once-per-run latch. Require actual chart exposure.
        if (artist.hitHistory is not { } h || runtime.baseRecord.anchorProposalWeek is not int proposed ||
            proposed <= h.week || runtime.peakPosition is < 61 or > 100 || runtime.regionalBreakoutCount > 0 ||
            runtime.baseRecord.projectRole is ProjectRecordRole.AlbumExtraction or ProjectRecordRole.PromoSingle) return;
        h.misses++;
    }

    internal readonly record struct Signal(Genre Genre, float Evidence, float Confidence, float Pull, int Misses);

    internal static Signal Read(SimulatedArtist artist, int week, int year) {
        if (artist?.hitHistory is not { } h || h.evidence.Count == 0 || week < h.week) return default;
        Genre best = default;
        double max = 0;
        foreach (var (g, value) in h.evidence) {
            if (value < max) continue;
            if (value == max) {
                int cmp = h.lastAward.GetValueOrDefault(g).CompareTo(h.lastAward.GetValueOrDefault(best));
                if (cmp < 0 || cmp == 0 && (int)g >= (int)best) continue;
            }
            best = g;
            max = value;
        }
        float evidence = (float)(max * Decay(week - h.week));
        float confidence = 1 - MathF.Exp(-evidence);
        float lifecycle = Math.Clamp(GenreSupplyService.GetProjectIdentityRetentionForPortfolio(best, year) / .82f, 0, 1);
        return new(best, evidence, confidence,
            Math.Clamp(confidence * MathF.Pow(.55f, h.misses) * lifecycle * scale, 0, 1), h.misses);
    }

    private static readonly StationFormat[] Formats = { StationFormat.Top40, StationFormat.RnB,
        StationFormat.Country, StationFormat.MOR, StationFormat.Jazz, StationFormat.Gospel };

    internal static StationFormat Home(Genre anchor) => Formats.MaxBy(f => StationNetwork.FormatFitForGenre(anchor, f));

    internal static float Weight(Signal signal, StationFormat home, Genre candidate, float year) {
        if (signal.Pull <= 0) return 1;
        if (StationNetwork.FormatFitForGenre(candidate, home) >= .5f) return 1 + .8f * signal.Pull;
        var profile = GenreCatalog.Get(candidate);
        if (profile.GetLifecycle(year) is GenreLifecycleState.Emerging or GenreLifecycleState.Established &&
            profile.GetBaseline(year) > profile.GetBaseline(year - 1) &&
            GenreMarketMomentumService.GetAdjacency(signal.Genre, candidate) >= .5f) return 1;
        return 1 - .6f * signal.Pull;
    }
}
