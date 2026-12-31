using System;
using System.Linq;

/// <summary>Who plays what (SimTools/RegionalSceneDirective.md §7, "Act backgrounds"). The namer rolls one background per act from its
/// music, and gave every rock and roll, country, folk, teen pop and trad pop act a white one: no Fats Domino, Chuck Berry, Odetta, Chubby
/// Checker or Nat King Cole. With <c>--act-backgrounds</c> a share of those acts is Black, larger where more Black people lived.
/// The draw is keyed on the act, so no stream moves; only names and the act's people change, and with them the road it can travel
/// (<see cref="HardRoadRules"/>). The shares are judgement, not a count of the period's acts.</summary>
public static class ActBackgrounds {
    public const string Switch = "--act-backgrounds";
    public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);
    private const float NationalBlack = .105f, LeastTown = .15f, MostTown = 2f;

    /// <summary>Share of the nation's acts in a genre that are Black, for the genres the namer's own roll leaves out.</summary>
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

    /// <summary>The act's background: the namer's roll, unless this act is one of the share it left out.</summary>
    internal static string Of(string rolled, ulong seed, string artistId, Genre genre, string placeId) =>
        !Enabled || rolled is not ("white" or "italian") ? rolled
            : LocalSceneIdentityService.AssignmentUnit(seed, "act-background-v1|" + artistId) < Share(genre, placeId) ? "black" : rolled;
}
