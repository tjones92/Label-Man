using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>Where acts come from, in two parts (SimTools/RegionalSceneDirective.md §7, 4a). <see cref="SceneCityPlacement"/> used one size per
/// city for every genre times a few hand-written fits, so Nashville drew nine times its share of teen idols along with its country
/// singers, and Baltimore, Washington and Atlanta got the national average. With <c>--community-placement</c> a city's share of the
/// nation's acts in a genre is
///   community: its people (population^.85) x how large that music's audience is there, from <see cref="RegionalGenreTaste"/>'s
///   census shares, so the musicians and the buyers of a town agree; plus
///   pull: the share drawn in by its studios, labels, clubs and publishers, written per genre below.
/// How many acts each genre has nationally does not change, only their addresses. The pulls are judgement, tuned so that no genre is
/// above about 35% of a town (country in Nashville excepted). Changes the AI world: labels recruit by distance. On by default;
/// control --no-community-placement.</summary>
public static class SceneCommunityPlacement {
    public const string Switch = "--community-placement";
    public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);
    private const double CommunityScale = .85;

    // Per cent of the nation's acts in the genre drawn to each city, from the year given until the next row.
    private const string PullTable = @"
RnB 1960: new_york 6, detroit 4, los_angeles 5, memphis 3.5, new_orleans 4.5, chicago 3, houston 3, cincinnati 1.5, philadelphia 1.5, cleveland 1, pittsburgh .7, nashville 2, boston .5, washington 1.5
Soul 1960: detroit 6, new_york 4, memphis 4, chicago 4, philadelphia 3.5, new_orleans 2, los_angeles 2, atlanta 1.5, cleveland 1, nashville 1.3
Soul 1964: detroit 9, new_york 4, memphis 6, chicago 5, philadelphia 4, new_orleans 2, los_angeles 3, atlanta 1.5, cleveland 1, nashville 1.3
Funk 1960: cincinnati 5, new_orleans 5, los_angeles 5, new_york 4, detroit 4, san_francisco 3, memphis 3, philadelphia 2
Blues 1960: chicago 18, memphis 7, houston 5, st_louis 4, los_angeles 4, detroit 3, dallas 2, cleveland .7, nashville 1.5
Gospel 1960: chicago 10, detroit 4, philadelphia 3, memphis 3, los_angeles 3, houston 2, nashville 4, atlanta 2, new_orleans 2, cleveland 1.5
Jazz 1960: new_york 24, los_angeles 7, new_orleans 7, chicago 5, philadelphia 5, detroit 4, san_francisco 4, boston 2, pittsburgh 2, kansas_city 2, cleveland 1, nashville 1, washington 1.5
DooWop 1960: new_york 16, los_angeles 7, philadelphia 6, pittsburgh 3, chicago 3, baltimore 2, detroit 2, cleveland 1
TeenPop 1960: new_york 10, philadelphia 8, los_angeles 8
TraditionalPop 1960: new_york 11, los_angeles 9, chicago 2, cleveland .7
EasyListening 1960: new_york 9, los_angeles 10, chicago 2, cleveland 1
RockAndRoll 1960: los_angeles 5, memphis 3, dallas 1.5, houston 1.5, new_orleans 1, cleveland 1, seattle .5, phoenix .5, minneapolis .5, albuquerque .2
Country 1960: nashville 24, los_angeles 7, dallas 3, houston 3, cincinnati 2, washington 1.5, memphis 1, atlanta 1
Folk 1960: new_york 16, boston 6, san_francisco 6, chicago 4, los_angeles 4, denver 2, philadelphia 1, minneapolis .7
ContemporaryFolk 1960: new_york 18, boston 6, los_angeles 6, san_francisco 6, chicago 3, denver 1.5, philadelphia 1.5
LatinPop 1960: new_york 14, miami 10, los_angeles 4
Boogaloo 1960: new_york 45
TexMex 1960: san_antonio 35, houston 5, dallas 2
SurfRock 1960: los_angeles 60
SunshinePop 1960: los_angeles 40, new_york 6
FolkRock 1960: los_angeles 20, new_york 14, san_francisco 8, boston 2
CountryRock 1960: los_angeles 30, nashville 6
GarageRock 1960: seattle 4, los_angeles 5, detroit 4, dallas 2.5, san_antonio 2, minneapolis 2, portland 2, houston 1.5
PsychedelicRock 1960: los_angeles 8, new_york 5
PsychedelicRock 1965: san_francisco 28, los_angeles 15, new_york 5, houston 2, boston 2
AcidRock 1960: los_angeles 8, new_york 5
AcidRock 1965: san_francisco 28, los_angeles 15, new_york 5, houston 2, detroit 2
ProtoPunk 1960: new_york 15, detroit 5
ProtoPunk 1966: detroit 18, new_york 18
BaroquePop 1960: new_york 22, los_angeles 16
Bubblegum 1960: new_york 30, los_angeles 10, philadelphia 4
BossaNova 1960: new_york 22, los_angeles 14, miami 4
";
    // Audience away from the specialist shares: the same everywhere, or partly the Black share (vocal groups and jazz crossed over).
    private static double Audience(Genre genre, string city, int year) {
        var c = RegionalGenreTaste.CityProfile(city) ?? default;
        return genre switch {
            Genre.RnB or Genre.Soul or Genre.Funk => c.Black + .012,
            Genre.Blues or Genre.Gospel => c.Black + .004,
            Genre.DooWop => .7 * c.Black + .035,
            Genre.Jazz => .6 * c.Black + .06,
            Genre.Country or Genre.CountryRock => c.Country,
            Genre.LatinPop or Genre.Boogaloo or Genre.TexMex => RegionalGenreTaste.CityLatin(city, year),
            _ => .1
        };
    }

    private static Dictionary<Genre, List<(int From, Dictionary<string, double> Pull)>> pulls;
    private static string[] cities;
    private static readonly Dictionary<(Genre, int), Dictionary<string, double>> shares = new();
    private static readonly Dictionary<int, Dictionary<string, double>> sizes = new();

    private static void Load() {
        if (pulls != null) return;
        cities = ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && p.Id == p.PlayableCityId).Select(p => p.Id).ToArray();
        var read = new Dictionary<Genre, List<(int, Dictionary<string, double>)>>();
        foreach (string line in PullTable.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            string[] halves = line.Split(':'), head = halves[0].Split(' ');
            var row = halves[1].Split(',', StringSplitOptions.TrimEntries).Select(e => e.Split(' '))
                .ToDictionary(e => e[0], e => double.Parse(e[1], CultureInfo.InvariantCulture) / 100, StringComparer.Ordinal);
            if (row.Keys.FirstOrDefault(c => !cities.Contains(c)) is { } unknown) throw new InvalidOperationException("Community placement names an unknown town: " + unknown);
            if (row.Values.Sum() >= 1) throw new InvalidOperationException("Community placement pulls more than every act: " + line);
            Genre genre = Enum.Parse<Genre>(head[0]);
            if (!read.TryGetValue(genre, out var rows)) read[genre] = rows = new();
            rows.Add((int.Parse(head[1], CultureInfo.InvariantCulture), row));
        }
        pulls = read;
    }

    private static Dictionary<string, double> Shares(Genre genre, int year) {
        Load();
        genre = GenreCatalog.MapLegacy(genre, year);
        if (shares.TryGetValue((genre, year), out var cached)) return cached;
        var pull = pulls.TryGetValue(genre, out var rows) ? rows.LastOrDefault(r => r.From <= year).Pull ?? rows[0].Pull : null;
        var community = cities.ToDictionary(c => c, c => Math.Pow(RegionalGenreTaste.CityProfile(c)?.Population ?? 0, CommunityScale) * Audience(genre, c, year), StringComparer.Ordinal);
        double total = community.Values.Sum(), left = 1 - (pull?.Values.Sum() ?? 0);
        return shares[(genre, year)] = cities.ToDictionary(c => c, c => left * community[c] / total + (pull?.GetValueOrDefault(c) ?? 0), StringComparer.Ordinal);
    }

    /// <summary>The city's share of the nation's acts in the genre, 0-1; 0 for a town outside the table.</summary>
    public static double Share(string cityId, Genre genre, int year) => cityId != null && Shares(genre, year).TryGetValue(cityId, out double s) ? s : 0;

    private static Dictionary<string, double> PullsIn(Genre genre, int year) {
        Load();
        return pulls.TryGetValue(GenreCatalog.MapLegacy(genre, year), out var rows) ? rows.LastOrDefault(r => r.From <= year).Pull ?? rows[0].Pull : null;
    }
    /// <summary>The part of <see cref="Share"/> drawn in by the town's business, 0 for a town that draws nobody.</summary>
    internal static double Pull(string cityId, Genre genre, int year) => PullsIn(genre, year)?.GetValueOrDefault(cityId) ?? 0;
    /// <summary>Every town in the table.</summary>
    internal static string[] Towns { get { Load(); return cities; } }

    /// <summary>How much of the town's music is this genre, against how much of the nation's: 1 where it is as common as anywhere.</summary>
    public static double Fit(string cityId, Genre genre, int year) {
        double share = Share(cityId, genre, year);
        if (!(share > 0)) return 1;
        if (!sizes.TryGetValue(year, out var size)) {
            var national = GenreCatalog.All.Where(p => p.EmergenceYear <= year && GenreCatalog.MapLegacy(p.Genre, year) == p.Genre)
                .Select(p => (p.Genre, Audience: (double)p.GetBaseline(year))).Where(g => g.Audience > 0).ToArray();
            double all = national.Sum(g => g.Audience);
            sizes[year] = size = cities.ToDictionary(c => c, c => national.Sum(g => g.Audience * Share(c, g.Genre, year)) / all, StringComparer.Ordinal);
        }
        return share / size[cityId];
    }
}
