using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What the acts of a town are made of (SimTools/RegionalSceneDirective.md §12, 4e). Every act's type is rolled from the year's
/// chart, and the chart is singers: 4% of the acts working in January 1960 are bands. A Friday night was not. With
/// <c>--local-type-mix</c> an act outside the opening label rosters gets its type from its music and its town instead, by a keyed draw,
/// so the population stream's own rolls for genre and type are unchanged in number. The opening rosters keep the chart's mix.
/// Labels go on wanting what sells: <see cref="Interest"/> weights a label's attention by the type's share of the chart over its share
/// of the town, so the acts a label looks at still have the chart's mix while the bands go on working the town.
/// The shares are judgement. Changes the AI world.</summary>
public static class LocalTypeMix {
    public const string Switch = "--local-type-mix";
    public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);
    private const float MaxBand = .92f;

    // Per cent of a genre's local acts that are bands or combos, solo, vocal groups, duos, in 1960. Null keeps the chart's own mix.
    private static float[] Table(Genre genre) => genre switch {
        Genre.RockAndRoll => new[] { 60f, 25, 10, 5 },
        Genre.RnB or Genre.Soul => new[] { 35f, 40, 22, 3 },
        Genre.Funk => new[] { 70f, 20, 8, 2 },
        Genre.Blues => new[] { 45f, 50, 0, 5 },
        Genre.Jazz or Genre.BossaNova => new[] { 75f, 22, 1, 2 },
        Genre.Country => new[] { 45f, 43, 2, 10 },
        Genre.Folk or Genre.ContemporaryFolk => new[] { 20f, 55, 10, 15 },
        Genre.DooWop => new[] { 0f, 5, 95, 0 },
        Genre.TeenPop => new[] { 12f, 60, 23, 5 },
        Genre.TraditionalPop or Genre.EasyListening => new[] { 35f, 57, 4, 4 },
        Genre.Gospel => new[] { 3f, 20, 75, 2 },
        Genre.LatinPop or Genre.TexMex or Genre.Boogaloo => new[] { 75f, 15, 2, 8 },
        Genre.SurfRock or Genre.GarageRock or Genre.PsychedelicRock or Genre.AcidRock or Genre.ProtoPunk or Genre.HardRock
            or Genre.BluesRock or Genre.ProtoMetal or Genre.ProgressiveRock => new[] { 88f, 6, 3, 3 },
        _ => null
    };

    // Where bands were thick or thin on the ground: rock and roll, R&B and soul, and teen pop only.
    private static float Tilt(Genre genre, string city) => genre is not (Genre.RockAndRoll or Genre.RnB or Genre.Soul or Genre.TeenPop) ? 1 : city switch {
        "seattle" or "portland" => 1.4f,
        "minneapolis" or "san_antonio" => 1.3f,
        "los_angeles" or "dallas" or "houston" or "omaha" or "denver" or "salt_lake_city" => 1.2f,
        "detroit" or "memphis" or "atlanta" or "new_orleans" => 1.1f,
        "boston" or "baltimore" or "washington" => .8f,
        "new_york" or "philadelphia" or "pittsburgh" => .6f,
        _ => 1
    };

    private static readonly Dictionary<int, float[]> multipliers = new();
    private static readonly Dictionary<(Genre, string, int), (float[] Local, float[] Interest)> rows = new();

    /// <summary>The nation's type mix for a genre in a chart year, in <see cref="PeriodArtistTypeMix.Order6"/>: solved against the genres'
    /// audiences rather than the week's supply, so it is the same in every world and after a reload.</summary>
    internal static float[] Chart(Genre genre, int chartYear) {
        if (!multipliers.TryGetValue(chartYear, out var m)) {
            var cells = GenreCatalog.All.Where(p => p.EmergenceYear <= chartYear && GenreCatalog.MapLegacy(p.Genre, chartYear) == p.Genre && p.GetBaseline(chartYear) > 0)
                .Select(p => ((float)p.GetBaseline(chartYear), PeriodArtistTypeMix.Affinity(p.Genre, chartYear))).ToList();
            multipliers[chartYear] = m = PeriodArtistTypeMix.Rake(cells, PeriodArtistTypeMix.Targets(chartYear));
        }
        return PeriodArtistTypeMix.Conditional(PeriodArtistTypeMix.Affinity(genre, chartYear), m);
    }

    private static (float[] Local, float[] Interest) Rows(Genre genre, string city, int year) {
        genre = GenreCatalog.MapLegacy(genre, year);
        year = Math.Clamp(year, PeriodArtistTypeMix.FirstYear, 1970);
        if (rows.TryGetValue((genre, city, year), out var cached)) return cached;
        float[] chart = Chart(genre, year), t = Table(genre), local = chart;
        if (t != null) {
            float band = t[0] / 100, solo = t[1] / 100, group = t[2] / 100, duo = t[3] / 100, tilt = Tilt(genre, city);
            // The garage years come by themselves: rock and roll's bands go from 60% in 1960 to 85% by 1965.
            if (genre == Genre.RockAndRoll) band += .05f * Math.Clamp(year - 1960, 0, 5);
            float tilted = Math.Min(MaxBand, band * tilt);
            if (tilted < band) group += band - tilted;   // the northeastern corner was full of vocal groups instead
            // Never fewer bands than the chart has, or labels would run a town out of them.
            band = Math.Max(tilted, chart[4] + chart[5]);
            float scale = (1 - band) / Math.Max(1e-6f, solo + group + duo), men = chart[0] / Math.Max(1e-6f, chart[0] + chart[1]);
            float orchestra = Math.Min(band, chart[5]);
            local = new[] { solo * scale * men, solo * scale * (1 - men), duo * scale, group * scale, band - orchestra, orchestra };
        }
        var interest = new float[6];
        for (int k = 0; k < 6; k++) interest[k] = local[k] > 0 ? Math.Clamp(chart[k] / local[k], .02f, 20) : 1;
        return rows[(genre, city, year)] = (local, interest);
    }

    /// <summary>Shares by type of the town's acts in the genre, in <see cref="PeriodArtistTypeMix.Order6"/>.</summary>
    internal static float[] Local(Genre genre, string city, int year) => Rows(genre, city, year).Local;

    /// <summary>The act's type from its town, or the type already rolled for an act from abroad or with no town.</summary>
    internal static ArtistType Choose(ArtistType rolled, ulong seed, string artistId, Genre genre, string placeId, int year) {
        ScenePlace place = ScenePlaceRegistry.Get(placeId);
        if (place == null || place.CountryCode != "US") return rolled;
        float[] p = Local(genre, place.PlayableCityId, year);
        double roll = LocalSceneIdentityService.AssignmentUnit(seed, "local-type-v1|" + artistId + "|type");
        for (int k = 0; k < p.Length; k++) { roll -= p[k]; if (roll < 0 && p[k] > 0) return PeriodArtistTypeMix.Order6[k]; }
        return PeriodArtistTypeMix.Order6[Array.FindLastIndex(p, x => x > 0)];
    }

    /// <summary>How much likelier than the next act a label is to look at this one, for what kind of act it is. 1 for an act that has had a
    /// contract, came from the opening rosters or came from abroad.</summary>
    public static double Interest(SimulatedArtist artist, int year) {
        if (!Enabled || artist == null || artist.contractSequence > 0 || artist.cohort is not (ArtistCohort.EnabledInitialReserve or ArtistCohort.RuntimeFormation)) return 1;
        ScenePlace place = ScenePlaceRegistry.Get(artist.geography?.basePlaceId);
        if (place == null || place.CountryCode != "US") return 1;
        int k = Array.IndexOf(PeriodArtistTypeMix.Order6, artist.type);
        return k < 0 ? 1 : Rows(artist.formationPrimaryGenre, place.PlayableCityId, year).Interest[k];
    }
}
