using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What a room books, by town (SimTools/RegionalSceneDirective.md §6). Every town used to have the same six rooms, each
/// admitting whole genre families and drawing from everyone admitted, so the biggest pool won whatever the room was for: Detroit's
/// roadhouse was 44% blues and Billings had Boston's coffeehouse. With <c>--town-room-programmes</c> a room has a programme, a share
/// for each kind of music, and each slot picks its music first and then the act (LocalSceneRoomService.Rotation).
///
/// Shares are for 1960 and are judgement, set from the venue research in the directive (§6, "What the towns had"); no source gives a
/// count of nights by music for any town. Later years scale each share by how far the music's national audience has moved since 1960
/// (<see cref="GenreCatalog"/>'s own keyframes), so a club that is half R&amp;B in 1960 follows soul up and doo-wop out.
///
/// Without <c>--teen-hops</c> the community hall holds the record hop and the club a little rock and roll. With it every town has a
/// <see cref="SceneRoomKind.TeenHop"/> on Friday and Saturday nights (directive §6, 3b), and the dance music moves there: see
/// <see cref="GiveToTheHop"/>. Changes the AI world: it decides which acts work.</summary>
public static class SceneRoomProgrammes {
    public const string Switch = "--town-room-programmes";
    public static bool Enabled { get; private set; }
    public const string HopSwitch = "--teen-hops";
    /// <summary>Teen dances are rooms of their own. Needs the programmes, which say what every other room gives up.</summary>
    public static bool TeenHops { get; private set; }
    public const string CentresSwitch = "--town-centres-play-their-own";
    /// <summary>Uses <see cref="Centres"/>' lines for New Orleans and Nashville. On by default. The author's blind test (2026-12-31) could not
    /// tell either town: New Orleans clubs played 3% jazz and Nashville's sets were 16% country, with half its acts country.</summary>
    public static bool CentresPlayTheirOwn { get; private set; }
    public const string HallSwitch = "--hall-keeps-dances";
    /// <summary>The nights the community hall's teen dances leave go to grown-up dances. On by default. Without it they are shared out over
    /// whatever is left, which made a 10% gospel share half of Minneapolis's hall. Needs the teen hops.</summary>
    public static bool HallKeepsDances { get; private set; }
    public const string CoffeehouseSwitch = "--early-coffeehouses";
    /// <summary>A coffeehouse opens one night a week until its town had a coffeehouse crowd (<see cref="CoffeehouseYear"/>). On by default.
    /// Without it Omaha and Billings have Greenwich Village's two nights in January 1960 and not enough folk and jazz acts to fill them.</summary>
    public static bool EarlyCoffeehouses { get; private set; }
    public static void Configure(IEnumerable<string> arguments) {
        var args = arguments.ToArray();
        Enabled = LocalScenes.RoomRotation && args.Contains(Switch, StringComparer.Ordinal);
        TeenHops = Enabled && args.Contains(HopSwitch, StringComparer.Ordinal);
        CentresPlayTheirOwn = Enabled && args.Contains(CentresSwitch, StringComparer.Ordinal);
        HallKeepsDances = TeenHops && args.Contains(HallSwitch, StringComparer.Ordinal);
        EarlyCoffeehouses = Enabled && args.Contains(CoffeehouseSwitch, StringComparer.Ordinal);
        current = null;
    }

    /// <summary>The first year a town's coffeehouse runs its full two nights (RegionalSceneDirective.md §6, "When the coffeehouses came"). A town not
    /// listed had one by 1960. Houston, Cleveland, Detroit, Kansas City and New Orleans are the opening years of named rooms, Portland is "the early
    /// 1960s", and the rest found no early room and take 1963, the year folk went on network television: judgement.</summary>
    private static readonly Dictionary<string, int> CoffeehouseYear = new(StringComparer.Ordinal) {
        ["houston"] = 1961, ["cleveland"] = 1962, ["portland"] = 1962, ["detroit"] = 1963, ["kansas_city"] = 1963, ["new_orleans"] = 1963,
        ["baltimore"] = 1963, ["cincinnati"] = 1963, ["omaha"] = 1963, ["nashville"] = 1963, ["memphis"] = 1963, ["atlanta"] = 1963,
        ["miami"] = 1963, ["san_antonio"] = 1963, ["albuquerque"] = 1963, ["billings"] = 1963 };
    private static readonly DayOfWeek[] SaturdayOnly = { DayOfWeek.Saturday };
    /// <summary>The catalogue nights a room really opens that year: a young coffeehouse keeps only its Saturday.</summary>
    public static IReadOnlyList<DayOfWeek> NightsIn(SceneRoomProfile room, int year) =>
        EarlyCoffeehouses && room.Kind == SceneRoomKind.Coffeehouse && CoffeehouseYear.TryGetValue(room.PlaceId, out int from) && year < from ? SaturdayOnly : room.Nights;

    /// <summary>A kind of music a booker thinks in. Later styles join the one whose rooms they took over.</summary>
    public enum Music { RhythmAndBlues, Soul, Blues, DooWop, Gospel, Jazz, Standards, EasyListening, TeenPop, Rock, Country, Folk, Latin, TexMex }
    public static readonly Music[] AllMusic = Enum.GetValues<Music>();

    /// <summary>Null for what no working room books (classical, comedy, children's, and the Jamaican styles, as before).</summary>
    public static Music? Of(Genre genre, int year) {
        Genre g = GenreCatalog.MapLegacy(genre, year);
        return g switch {
            Genre.RnB => Music.RhythmAndBlues, Genre.Soul or Genre.Funk => Music.Soul, Genre.DooWop => Music.DooWop,
            Genre.TraditionalPop => Music.Standards, Genre.EasyListening => Music.EasyListening, Genre.TexMex => Music.TexMex,
            _ => GenreCatalog.Get(g).Family switch {
                GenreFamily.Pop => Music.TeenPop, GenreFamily.Rock => Music.Rock, GenreFamily.Gospel => Music.Gospel, GenreFamily.Country => Music.Country,
                GenreFamily.Folk => Music.Folk, GenreFamily.Jazz => Music.Jazz, GenreFamily.Blues => Music.Blues, GenreFamily.Latin => Music.Latin, _ => null
            }
        };
    }

    private static string Name(Music m) => m switch {
        Music.RhythmAndBlues => "rhythm and blues", Music.DooWop => "vocal groups", Music.Standards => "standards", Music.EasyListening => "easy listening",
        Music.TeenPop => "teen singers", Music.Rock => "rock and roll", Music.Latin => "Latin dance bands", Music.TexMex => "conjunto", _ => m.ToString().ToLowerInvariant()
    };

    // One line per town: "kind: music share, ...", separated by |. A room a town leaves out keeps its kind's default.
    // rb R&B, so soul, bl blues, dw doo-wop, go gospel, ja jazz, st standards, ez easy listening, tp teen pop, ro rock and roll,
    // co country, fo folk and bluegrass, la Latin, tm Tex-Mex.
    private const string Defaults = "club: rb 45, so 15, bl 15, ro 15, dw 5, ja 5 | listening: st 45, ja 30, ez 25 | coffee: ja 55, fo 45 | " +
        "hall: go 50, dw 15, ro 15, rb 10, tp 10 | road: co 80, bl 10, ro 10 | hop: ro 45, tp 30, dw 15, rb 10";
    private static readonly Dictionary<string, string> Towns = new(StringComparer.Ordinal) {
        ["new_york"] = "club: rb 45, so 15, ja 15, dw 15, bl 5, ro 5 | listening: ja 50, st 35, ez 15 | coffee: fo 75, ja 25 | hall: la 40, go 25, dw 25, rb 10 | road: co 60, ro 30, bl 10 | hop: dw 35, ro 30, tp 25, rb 10",
        ["boston"] = "club: rb 40, ro 25, ja 20, so 10, dw 5 | coffee: fo 75, ja 25 | hall: ro 30, go 25, tp 20, dw 15, fo 10 | road: co 80, fo 15, ro 5 | hop: ro 45, tp 35, dw 15, rb 5",
        ["philadelphia"] = "club: rb 40, so 20, ja 20, dw 10, bl 5, ro 5 | hall: go 35, dw 30, tp 20, ro 15 | hop: tp 40, dw 25, ro 25, rb 10",
        ["baltimore"] = "club: rb 55, so 15, ja 15, dw 10, bl 5 | hall: go 60, dw 20, rb 10, ro 10 | road: co 65, fo 25, ro 10 | hop: ro 35, dw 25, tp 20, rb 20",
        ["washington"] = "club: rb 45, ja 25, so 15, dw 10, bl 5 | coffee: fo 60, ja 40 | hall: go 55, dw 20, la 10, ro 10, rb 5 | road: co 65, fo 25, ro 10 | hop: ro 35, dw 25, tp 20, rb 20",
        ["pittsburgh"] = "club: rb 35, ja 25, bl 15, so 10, dw 10, ro 5 | hall: dw 35, go 30, ro 20, tp 15 | hop: dw 35, ro 35, tp 25, rb 5",
        ["chicago"] = "club: bl 35, rb 35, so 15, ja 10, dw 5 | coffee: fo 65, ja 35 | hall: go 60, dw 20, rb 10, ro 5, tp 5 | road: co 75, bl 15, ro 10 | hop: ro 35, dw 25, tp 20, rb 15, so 5",
        ["detroit"] = "club: rb 40, so 20, bl 15, ja 15, dw 5, ro 5 | hall: go 50, dw 25, ro 10, tp 10, rb 5 | road: co 80, ro 15, bl 5 | hop: ro 35, rb 20, tp 20, dw 20, so 5",
        ["cleveland"] = "club: rb 45, so 15, ja 15, bl 15, ro 10 | hall: go 35, ro 25, dw 20, tp 20",
        ["cincinnati"] = "club: rb 45, bl 20, ja 15, so 10, ro 10 | road: co 70, fo 20, ro 10 | hop: ro 45, tp 25, rb 20, dw 10",
        ["minneapolis"] = "club: ro 45, ja 25, rb 20, bl 10 | coffee: fo 75, ja 25 | hall: ro 50, tp 30, go 10, fo 10 | road: co 90, ro 10 | hop: ro 65, tp 30, dw 5",
        ["st_louis"] = "club: rb 50, bl 20, so 10, ro 10, ja 10 | listening: ja 45, st 35, ez 20 | hall: go 65, dw 15, ro 10, tp 10 | hop: ro 45, tp 30, rb 15, dw 10",
        ["kansas_city"] = "club: ja 35, rb 30, bl 20, ro 10, so 5 | listening: ja 45, st 35, ez 20 | road: co 90, ro 10 | hop: ro 50, tp 35, rb 15",
        ["omaha"] = "club: rb 40, ro 35, ja 15, bl 10 | hall: ro 40, tp 30, co 15, go 15 | road: co 90, ro 10 | hop: ro 60, tp 35, dw 5",
        ["nashville"] = "club: rb 60, so 15, bl 15, ro 5, ja 5 | listening: st 35, ja 25, co 25, ez 15 | coffee: fo 60, ja 40 | hall: go 75, rb 10, dw 5, ro 5, tp 5 | road: co 95, ro 5 | hop: ro 55, tp 30, rb 10, dw 5",
        ["memphis"] = "club: rb 45, bl 35, so 10, ro 5, ja 5 | hall: go 75, rb 10, dw 5, ro 5, tp 5 | road: co 55, bl 25, ro 20 | hop: ro 60, tp 20, rb 15, so 5",
        ["atlanta"] = "club: rb 60, so 15, bl 15, ja 10 | hall: go 75, rb 10, dw 5, ro 5, tp 5 | road: co 90, ro 10 | hop: ro 45, tp 25, rb 20, dw 5, so 5",
        ["new_orleans"] = "club: rb 70, bl 10, so 10, ja 5, ro 5 | listening: ja 65, st 25, ez 10 | coffee: ja 70, fo 30 | hall: go 50, rb 25, dw 10, ro 10, tp 5 | road: co 65, bl 15, rb 15, ro 5 | hop: rb 40, ro 35, tp 25",
        ["miami"] = "club: rb 60, so 15, bl 10, ro 10, ja 5 | listening: st 45, la 20, ez 20, ja 15 | hall: la 60, go 25, rb 10, tp 5 | road: co 85, ro 15 | hop: ro 50, tp 30, rb 20",
        ["dallas"] = "club: rb 45, bl 30, so 10, ro 10, ja 5 | coffee: fo 60, ja 40 | hall: go 55, ro 20, tm 10, dw 5, tp 10 | road: co 80, ro 15, bl 5 | hop: ro 60, tp 30, rb 10",
        ["houston"] = "club: rb 45, bl 35, so 10, ja 10 | coffee: ja 65, fo 35 | hall: go 65, tm 15, rb 10, ro 10 | road: co 85, bl 10, ro 5 | hop: ro 50, tp 30, rb 20",
        ["san_antonio"] = "club: rb 45, ro 20, bl 15, tm 10, ja 10 | hall: tm 70, la 10, go 10, dw 10 | road: co 75, tm 15, ro 10 | hop: ro 45, rb 20, tp 20, tm 15",
        ["phoenix"] = "club: ro 40, rb 25, bl 20, ja 15 | hall: tm 40, ro 25, go 20, tp 15 | road: co 80, ro 20 | hop: ro 60, tp 25, tm 15",
        ["albuquerque"] = "club: ro 45, rb 20, tm 15, bl 10, ja 10 | hall: tm 45, ro 25, tp 15, co 15 | road: co 85, ro 10, tm 5 | hop: ro 60, tp 25, tm 15",
        ["denver"] = "club: rb 30, ja 30, ro 25, bl 15 | coffee: fo 80, ja 20 | hall: ro 30, tp 25, co 25, go 20 | road: co 90, ro 10 | hop: ro 55, tp 40, dw 5",
        ["salt_lake_city"] = "club: ro 40, ja 30, st 20, rb 10 | coffee: fo 60, ja 40 | hall: ro 40, tp 30, fo 20, co 10 | road: co 90, ro 10 | hop: ro 55, tp 45",
        ["billings"] = "club: ro 35, co 35, st 20, ja 10 | listening: st 50, ez 35, co 15 | coffee: fo 50, co 30, ja 20 | hall: co 35, ro 30, tp 25, fo 10 | road: co 95, ro 5 | hop: ro 60, tp 30, co 10",
        ["los_angeles"] = "club: rb 45, so 15, bl 15, ro 15, ja 10 | coffee: fo 50, ja 50 | hall: la 25, ro 20, tm 15, dw 15, rb 15, go 10 | road: co 85, ro 15 | hop: ro 45, dw 20, tp 20, rb 15",
        ["san_francisco"] = "club: rb 35, ja 30, bl 25, so 10 | listening: ja 55, st 25, fo 10, ez 10 | coffee: fo 65, ja 35 | hall: go 40, la 25, ro 20, dw 15 | road: co 90, ro 10 | hop: ro 45, tp 25, dw 15, rb 15",
        ["seattle"] = "club: rb 35, ro 30, ja 25, so 5, bl 5 | hall: ro 60, tp 20, rb 10, go 10 | road: co 85, ro 15 | hop: ro 65, rb 20, tp 15",
        ["portland"] = "club: ja 35, rb 30, ro 25, bl 10 | hall: ro 55, tp 20, go 15, co 10 | road: co 80, ro 20 | hop: ro 65, rb 20, tp 15"
    };
    /// <summary>Rooms these towns book differently with <see cref="CentresSwitch"/>; the rest of the town's line stands. Judgement.</summary>
    private static readonly Dictionary<string, string> Centres = new(StringComparer.Ordinal) {
        ["new_orleans"] = "club: rb 55, ja 20, bl 10, so 10, ro 5",
        ["nashville"] = "club: rb 45, co 20, so 12, bl 13, ro 5, ja 5 | listening: co 55, st 20, ja 15, ez 10"
    };
    /// <summary>The programmes under the switches now set; <see cref="Configure"/> clears them.</summary>
    private static Dictionary<string, (Music Music, float Share)[]> current;
    /// <summary>Plains, mountain and Northwest towns, whose grown-up dances are half country (country dance halls in the directive's §6
    /// venue table; the half is judgement). Elsewhere a dance band plays standards.</summary>
    private static readonly HashSet<string> CountryDances = new(StringComparer.Ordinal) {
        "minneapolis", "omaha", "denver", "salt_lake_city", "billings", "albuquerque", "phoenix", "seattle", "portland" };
    /// <summary>What a room keeps once the town has a hop: the community hall gives up its record hop (rock and roll and teen singers) and
    /// half its vocal groups, and the club two thirds of its rock and roll. The rest of the night is shared out as before.</summary>
    private static (Music, float)[] GiveToTheHop(SceneRoomKind kind, (Music Music, float Share)[] shares, string dancesIn) {
        float Kept(Music m) => (kind, m) switch {
            (SceneRoomKind.CommunityHall, Music.Rock or Music.TeenPop) => 0f, (SceneRoomKind.CommunityHall, Music.DooWop) => .5f,
            (SceneRoomKind.Club, Music.Rock) => 1f / 3, _ => 1f
        };
        var kept = shares.Select(p => (p.Music, Share: p.Share * Kept(p.Music))).Where(p => p.Share > 0).ToArray();
        if (kind == SceneRoomKind.CommunityHall && dancesIn != null) {
            float freed = shares.Where(p => p.Music is Music.Rock or Music.TeenPop).Sum(p => p.Share), country = CountryDances.Contains(dancesIn) ? freed / 2 : 0;
            kept = kept.Append((Music: Music.Standards, Share: freed - country)).Append((Music: Music.Country, Share: country))
                .GroupBy(p => p.Music).Select(g => (Music: g.Key, Share: g.Sum(p => p.Share))).Where(p => p.Share > 0).ToArray();
        }
        float total = kept.Sum(p => p.Share);
        return kept.Select(p => (p.Music, p.Share / total)).ToArray();
    }
    private static Dictionary<string, (Music, float)[]> Build(bool hops, bool centres, bool dances) {
        static Dictionary<string, (Music, float)[]> Parse(string text) => text.Split('|').Select(part => part.Split(':')).ToDictionary(p => p[0].Trim(),
            p => p[1].Split(',').Select(entry => entry.Trim().Split(' ')).Select(e => (Code(e[0]), float.Parse(e[1], System.Globalization.CultureInfo.InvariantCulture) / 100f)).ToArray());
        static Music Code(string code) => code switch {
            "rb" => Music.RhythmAndBlues, "so" => Music.Soul, "bl" => Music.Blues, "dw" => Music.DooWop, "go" => Music.Gospel, "ja" => Music.Jazz, "st" => Music.Standards,
            "ez" => Music.EasyListening, "tp" => Music.TeenPop, "ro" => Music.Rock, "co" => Music.Country, "fo" => Music.Folk, "la" => Music.Latin, "tm" => Music.TexMex,
            _ => throw new InvalidOperationException("Unknown music code " + code)
        };
        var defaults = Parse(Defaults);
        var all = new Dictionary<string, (Music, float)[]>(StringComparer.Ordinal);
        foreach (var room in SceneRoomCatalog.WithHops.Where(r => r.IsPerformance)) {
            string kind = room.Kind switch { SceneRoomKind.Club => "club", SceneRoomKind.ListeningRoom => "listening", SceneRoomKind.Coffeehouse => "coffee",
                SceneRoomKind.CommunityHall => "hall", SceneRoomKind.TeenHop => "hop", _ => "road" };
            var town = Towns.TryGetValue(room.PlaceId, out string text) ? Parse(text) : defaults;
            var shares = town.TryGetValue(kind, out var own) ? own : defaults[kind];
            if (centres && Centres.TryGetValue(room.PlaceId, out string changed) && Parse(changed).TryGetValue(kind, out var better)) shares = better;
            all[room.Id] = hops ? GiveToTheHop(room.Kind, shares, dances ? room.PlaceId : null) : shares;
        }
        return all;
    }
    /// <summary>The room's 1960 shares as written, summing to 1.</summary>
    internal static IReadOnlyList<(Music Music, float Share)> Written(string roomId) =>
        (current ??= Build(TeenHops, CentresPlayTheirOwn, HallKeepsDances)).TryGetValue(roomId, out var p) ? p : Array.Empty<(Music, float)>();

    /// <summary>How far a music's national audience has moved since 1960, held to a third and to three times: rooms change hands
    /// more slowly than charts.</summary>
    public const float LeastDrift = 1f / 3, MostDrift = 3f;
    private static readonly Dictionary<(Music, int), float> drifts = new();
    private static float Drift(Music music, int year) {
        if (year <= 1960) return 1f;
        if (drifts.TryGetValue((music, year), out float drift)) return drift;
        float Audience(int y) => GenreCatalog.All.Where(p => p.EmergenceYear <= y && Of(p.Genre, y) == music).Sum(p => p.GetBaseline(y));
        float before = Audience(1960);
        return drifts[(music, year)] = before <= 0 ? 1f : Math.Clamp(Audience(year) / before, LeastDrift, MostDrift);
    }
    /// <summary>The booker's weight for a kind of music that year; 0 if the room never puts it on. Not normalized.</summary>
    public static float Weight(SceneRoomProfile room, Music music, int year) {
        foreach (var (m, share) in Written(room.Id)) if (m == music) return share * Drift(music, year);
        return 0f;
    }

    /// <summary>Would this room put this music on? The one test for bookings, moves, funding and record tables.</summary>
    public static bool Plays(this SceneRoomProfile room, Genre genre, int year) {
        if (Enabled && room.IsPerformance) return Of(genre, year) is Music music && Weight(room, music, year) > 0;
        return room.Families.Contains(GenreCatalog.Get(GenreCatalog.MapLegacy(genre, year)).Family);
    }

    /// <summary>The programme in a poster's words, from the shares themselves: what leads, and what else gets nights.</summary>
    public static string Describe(SceneRoomProfile room, int year) {
        var shares = Written(room.Id).Select(p => (p.Music, Weight: Weight(room, p.Music, year))).OrderByDescending(p => p.Weight).ToArray();
        float total = shares.Sum(p => p.Weight);
        var named = shares.Where((p, i) => i == 0 || p.Weight >= .14f * total).Take(3).Select(p => Name(p.Music)).ToArray();
        if (named.Length == 1) return "mostly " + named[0];
        if (shares[0].Weight >= .55f * total) return $"mostly {named[0]}, with {string.Join(" and ", named.Skip(1))}";
        return string.Join(", ", named.SkipLast(1)) + " and " + named[^1];
    }
}
