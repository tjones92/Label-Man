using System;
using System.Linq;

/// <summary>Who plays what (SimTools/RegionalSceneDirective.md §7, "Act backgrounds"). The namer rolls one background per act from its
/// music and a national share (Fats Domino, Chuck Berry, Odetta, Chubby Checker, Nat King Cole). With <c>--act-backgrounds</c> that share
/// follows the town: larger where more Black people lived.
/// The draw is keyed on the act, so no stream moves; only names and the act's people change, and with them the road it can travel
/// (<see cref="HardRoadRules"/>). The shares are judgement, not a count of the period's acts.</summary>
public static class ActBackgrounds {
    public const string Switch = "--act-backgrounds";
    public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);
    private const float NationalBlack = .105f, LeastTown = .15f, MostTown = 2f;

    /// <summary>Share of the nation's acts in a genre that are Black, for the genres whose share follows the town.</summary>
    internal static float Share(Genre genre) => genre switch {
        Genre.RockAndRoll => .25f,
        Genre.TraditionalPop => .15f,
        Genre.TeenPop or Genre.Comedy => .12f,
        Genre.Folk => .08f,
        Genre.EasyListening or Genre.ContemporaryFolk => .06f,
        Genre.GarageRock or Genre.PsychedelicRock or Genre.BluesRock => .03f,
        Genre.Country => .01f,
        Genre.Ska or Genre.Rocksteady or Genre.SkaRocksteady or Genre.Reggae => .95f,
        _ => 0
    };

    /// <summary>The share in one town. Country stays .01 anywhere, and Jamaican music doesn't depend on an American town.</summary>
    internal static float Share(Genre genre, string placeId) {
        float share = Share(genre);
        if (share is <= .01f or >= .9f || ScenePlaceRegistry.Get(placeId) is not { CountryCode: "US" } place ||
            RegionalGenreTaste.CityProfile(place.PlayableCityId) is not { } city) return share;
        return share * Math.Clamp(city.Black / NationalBlack, LeastTown, MostTown);
    }

    /// <summary>The act's background: the namer's roll, moved toward this town's share. The namer now makes a national share of these acts
    /// Black itself (Data/Naming/people.mix.json), so <paramref name="namerShare"/> is what it already gives: only the difference is
    /// converted, one way or the other, and the two shares never add up. Null is an act of mixed backgrounds.</summary>
    internal static string Of(string rolled, ulong seed, string artistId, Genre genre, string placeId, double namerShare = 0) {
        if (!Enabled || rolled is "jamaican" or "british" or "brazilian") return rolled;
        double target = Share(genre, placeId);
        if (target is <= 0 or >= .9) return rolled;   // the namer knows Jamaican music
        double unit = LocalSceneIdentityService.AssignmentUnit(seed, "act-background-v1|" + artistId);
        if (rolled == "black") return namerShare > target && unit >= target / namerShare ? null : rolled;
        return target > namerShare && unit < (target - namerShare) / (1 - namerShare) ? "black" : rolled;
    }
}
