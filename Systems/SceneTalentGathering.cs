using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>Better acts gather where their music is (SimTools/RegionalSceneDirective.md §7, 4b). Placement drew an act's town before anyone knew
/// how good it was, so Nashville's country singers were no better than Billings's. With <c>--talent-gathers=L</c> an act already placed by
/// <see cref="SceneCommunityPlacement"/> may think again once its skills are rolled. Each town has a lean per music, from -1 to 1: strong acts leave
/// the towns that lean down for the towns that lean up, and weak ones go the other way. The leans cancel out over the country and the two flows are
/// equal in expectation, so no town grows, no genre moves and the nation keeps exactly the same acts. Only their addresses change. L is how far the
/// biggest draw's average quality should end above everyone else's (.04 in the game). Keyed draws, no stream. Changes the AI world.</summary>
public static class SceneTalentGathering {
    public const string Switch = "--talent-gathers=";
    public static readonly double Lead = Read();
    public static bool Enabled => Lead > 0 && SceneCommunityPlacement.Enabled;

    private static double Read() {
        string raw = SimulationArguments.Get().LastOrDefault(a => a.StartsWith(Switch, StringComparison.Ordinal));
        if (raw == null) return 0;
        double lead = double.Parse(raw[Switch.Length..], CultureInfo.InvariantCulture);
        return lead is >= 0 and <= .1 ? lead : throw new ArgumentException(Switch + " takes the lead in average quality, from 0 to 0.1.");
    }

    /// <summary>Where the act stands among acts of its kind, 0 to 1. Means and spreads measured on eight opening worlds: a group's quality
    /// averages its people, so it varies less than one singer's.</summary>
    internal static double Rank(float quality, ArtistType type) {
        (double mean, double spread) = type switch {
            ArtistType.Orchestra => (.609, .135),
            ArtistType.SoloMale or ArtistType.SoloFemale => (.525, .131),
            ArtistType.Duo => (.520, .112),
            _ => (.528, .101)
        };
        return 1 / (1 + Math.Exp(-1.702 * (quality - mean) / spread));   // the logistic stand-in for the normal curve
    }

    // A quality spread of .12 and 2 x rank - 1 make a town's average rise by .564 x .12 per unit of lean.
    private const double RisePerLean = .564 * .12;
    private static readonly Dictionary<(Genre, int, double), Dictionary<string, double>> leans = new();

    /// <summary>How each town leans in the music, -1 to 1, or null for a music no town draws. A town's draw counts by its size against the biggest
    /// draw, and by how much of the town's scene it makes up. Counting only the second put Nashville's R&amp;B above New Orleans's.</summary>
    internal static Dictionary<string, double> Leans(Genre genre, int year, double lead) {
        genre = GenreCatalog.MapLegacy(genre, year);
        if (leans.TryGetValue((genre, year, lead), out var cached)) return cached;
        string[] towns = SceneCommunityPlacement.Towns;
        double Share(string t) => SceneCommunityPlacement.Share(t, genre, year);
        double Pull(string t) => SceneCommunityPlacement.Pull(t, genre, year);
        string biggest = towns.MaxBy(Pull);
        double top = Pull(biggest);
        if (lead <= 0 || top <= 0) return leans[(genre, year, lead)] = null;
        var draw = towns.ToDictionary(t => t, t => Share(t) > 0 ? Math.Sqrt(Math.Min(1, Pull(t) / Share(t)) * Pull(t) / top) : 0, StringComparer.Ordinal);
        double mean = towns.Sum(t => Share(t) * draw[t]);
        double scale = lead * (1 - Share(biggest)) / (RisePerLean * (draw[biggest] - mean));
        scale = Math.Min(scale, 1 / draw.Values.Max(d => Math.Abs(d - mean)));
        return leans[(genre, year, lead)] = draw.ToDictionary(e => e.Key, e => scale * (e.Value - mean), StringComparer.Ordinal);
    }

    /// <summary>The act's town once its quality counts, or the town it already had.</summary>
    internal static string Settle(string home, ulong seed, string artistId, Genre genre, int year, double rank, double lead) {
        if (home == null || Leans(genre, year, lead) is not { } lean || !lean.TryGetValue(home, out double here)) return home;
        double Draw(string use) => LocalSceneIdentityService.AssignmentUnit(seed, $"talent-gathers-v2|{artistId}|{use}");
        double standing = 2 * rank - 1;
        if (Draw("go") >= -here * standing) return home;
        // Everyone who leaves goes to the towns that lean the other way, by their size and how far they lean.
        double Weight(string town) => SceneCommunityPlacement.Share(town, genre, year) * Math.Max(0, lean[town] * Math.Sign(standing));
        string[] towns = SceneCommunityPlacement.Towns;
        double draw = Draw("where") * towns.Sum(Weight);
        foreach (string town in towns) { draw -= Weight(town); if (draw < 0) return town; }
        return home;
    }
}
