using System;
using System.Collections.Generic;
using System.Linq;

public enum SceneRoomPayTerms { DoorSplit, HouseWage, Basket, Offering, FlatFee, None }

/// <summary>Dated money and size for the fictional supporting rooms (SimTools/LocalSceneLiveCalibrationDirective.md).
/// Observation-only: fees and receipts are performance facts in the room ledger, and nothing in the world economy
/// reads them yet. Historical anchors are cited beside each constant; every other number is a design input.
/// <c>--disable-scene-live-calibration</c> restores the flat 1960 catalog values for controls.</summary>
public static class SceneLiveEconomics {
    public const int Version = 1;

    /// <summary>BLS CPI-U annual averages, 1982-84 = 100, for 1960-1969. Prices and wages move with it, smoothly,
    /// instead of stepping on authoring-window boundaries.</summary>
    private static readonly float[] Cpi = { 29.6f, 29.9f, 30.2f, 30.6f, 31.0f, 31.5f, 32.4f, 33.4f, 34.8f, 36.7f };
    public static float PriceLevel(int year) => Cpi[Math.Clamp(year - 1960, 0, Cpi.Length - 1)] / Cpi[0];

    /// <summary>1960 city-proper population: Census working paper POP-twps0027, Table 19. City proper understates
    /// the catchment where the metro dwarfs the city (Miami, pre-consolidation Nashville); the quarter-power scale
    /// keeps that error small. Billings is below the table's cutoff: its figure is provisional.</summary>
    private static readonly Dictionary<string, int> Population1960 = new(StringComparer.Ordinal) {
        ["new_york"] = 7_781_984, ["chicago"] = 3_550_404, ["los_angeles"] = 2_479_015, ["philadelphia"] = 2_002_512,
        ["detroit"] = 1_670_144, ["baltimore"] = 939_024, ["houston"] = 938_219, ["cleveland"] = 876_050,
        ["washington"] = 763_956, ["st_louis"] = 750_026, ["san_francisco"] = 740_316, ["boston"] = 697_197,
        ["dallas"] = 679_684, ["new_orleans"] = 627_525, ["pittsburgh"] = 604_332, ["san_antonio"] = 587_718,
        ["seattle"] = 557_087, ["cincinnati"] = 502_550, ["memphis"] = 497_524, ["denver"] = 493_887,
        ["atlanta"] = 487_455, ["minneapolis"] = 482_872, ["kansas_city"] = 475_539, ["phoenix"] = 439_170,
        ["portland"] = 372_676, ["omaha"] = 301_598, ["miami"] = 291_688, ["albuquerque"] = 201_189,
        ["salt_lake_city"] = 189_454, ["nashville"] = 170_874, ["billings"] = 53_000,
    };
    /// <summary>The catalog capacities describe a room in a city of this size.</summary>
    public const float ReferencePopulation = 500_000f;
    public const float CapacityExponent = 0.25f, MinCapacityScale = 0.6f, MaxCapacityScale = 1.6f;

    /// <summary>Union scale for a booked club week: $90 for six nights (Tom Paxton's recollection of Gerde's Folk
    /// City, New York, 1961). Other towns pay in proportion to their authored going rate, New York being the anchor.</summary>
    public const float NewYorkScalePerNight = 15f;
    /// <summary>A local player's flat night at a roadhouse. Anchor: a Florida circuit sideman's $2 night "usually
    /// better than that, but not by much" (Florida Humanities, Traveling Down the Chitlin' Circuit). Provisional.</summary>
    public const float FlatFeePerNight = 3f;
    /// <summary>Basket houses paid only what the hat collected (Gaslight, Cafe Wha?). Per listener, provisional.</summary>
    public const float BasketPerHead = 0.15f;
    /// <summary>A free-will offering at a community or church program. Per listener, provisional.</summary>
    public const float OfferingPerHead = 0.05f;
    /// <summary>The acts' half of a club door (the catalog's existing split).</summary>
    public const float DoorShare = 0.5f;

    public static bool Calibrated => LocalScenes.LiveCalibration;

    public static SceneRoomPayTerms Terms(SceneRoomKind kind) => kind switch {
        SceneRoomKind.Club or SceneRoomKind.TeenHop => SceneRoomPayTerms.DoorSplit,
        SceneRoomKind.ListeningRoom => SceneRoomPayTerms.HouseWage,
        SceneRoomKind.Coffeehouse => SceneRoomPayTerms.Basket,
        SceneRoomKind.CommunityHall => SceneRoomPayTerms.Offering,
        SceneRoomKind.Roadhouse => SceneRoomPayTerms.FlatFee,
        _ => SceneRoomPayTerms.None
    };

    public static float CapacityScale(string placeId) {
        if (placeId == null || !Population1960.TryGetValue(placeId, out int people)) return 1f;
        return Math.Clamp(MathF.Pow(people / ReferencePopulation, CapacityExponent), MinCapacityScale, MaxCapacityScale);
    }
    public static int Capacity(SceneRoomProfile room) => room == null ? 0 : !Calibrated ? room.Capacity
        : Math.Max(1, (int)MathF.Round(room.Capacity * CapacityScale(room.PlaceId)));

    /// <summary>Cover charge or minimum at the door. A listening room asks more than a club and a teen dance less (75 cents, provisional); basket houses,
    /// community programs and roadhouses take nothing at the door.</summary>
    public static float Admission(SceneRoomProfile room, int year) =>
        room == null ? 0f : !Calibrated ? room.Admission : AdmissionFor(room.Kind, year);
    private static float AdmissionFor(SceneRoomKind kind, int year) {
        float base1960 = kind switch { SceneRoomKind.Club => 1.00f, SceneRoomKind.ListeningRoom => 1.50f, SceneRoomKind.TeenHop => 0.75f, _ => 0f };
        return MathF.Round(base1960 * PriceLevel(year) * 20f) / 20f;
    }

    /// <summary>Working clubs ran most of the week, not two nights: Tuesday to Saturday here (directive §4). Other
    /// rooms keep their catalog rhythm.</summary>
    private static readonly DayOfWeek[] ClubWeek = { DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
    public static bool OpenOn(SceneRoomProfile room, GameDate date) => room != null &&
        (Calibrated && room.Kind == SceneRoomKind.Club ? Array.IndexOf(ClubWeek, date.DayOfWeek) >= 0 : SceneRoomProgrammes.NightsIn(room, date.year).Contains(date.DayOfWeek));
    /// <summary>A weekday this room ever opens, whatever the year or the run's switches. For checking a save: a date
    /// agreed at a hop hall must still load with the hops switched off.</summary>
    public static bool PostedOn(SceneRoomProfile room, DayOfWeek day) => room != null &&
        (Calibrated && room.Kind == SceneRoomKind.Club ? Array.IndexOf(ClubWeek, day) >= 0 : room.Nights.Contains(day));

    /// <summary>The town's going rate relative to New York (the authored unsigned-act ask in CityProfiles).</summary>
    public static float GoingRate(string placeId) => CityProfiles.Get(placeId).AskScale / CityProfiles.Get("new_york").AskScale;

    // ---- the unrealized part of a working year (live income; directive §5) ----------------------------------
    /// <summary>A working night: a room set stands for the act's engagement that night, about four hours of sets.</summary>
    public const float HoursPerWorkingNight = 4f;
    /// <summary>Measured in live-cal-v1: fill 0.69-0.75 in every kind, and two acts on nearly every bill.</summary>
    public const float TypicalFill = 0.72f, TypicalActsPerBill = 2f;
    /// <summary>Acts sharing a typical night's door in this room: the room's bill size (two before room rotation).</summary>
    public static float ActsPerBill(SceneRoomProfile room) => LocalScenes.RoomRotation ? LocalSceneRoomService.BaseSlots(room) : TypicalActsPerBill;
    /// <summary>The share of live pay a working player keeps past rent and food (into the wealth stock). Live money is
    /// wages, spent as it is earned; royalties arrive as lump sums. A design input, not a cap.</summary>
    public const float LiveSavingsShare = 0.25f;

    private static readonly SceneRoomKind[] KindPreference = {
        SceneRoomKind.Club, SceneRoomKind.ListeningRoom, SceneRoomKind.Roadhouse, SceneRoomKind.Coffeehouse, SceneRoomKind.CommunityHall, SceneRoomKind.TeenHop };
    /// <summary>The room an act of this genre usually works in its town: the first match in a fixed order, or, with room programmes,
    /// the room that gives its music the most nights.</summary>
    public static SceneRoomProfile WorkingRoom(string placeId, Genre genre, int year) {
        var rooms = SceneRoomCatalog.ForPlace(placeId);
        if (rooms.Count == 0) rooms = SceneRoomCatalog.ForPlace("new_york");
        if (SceneRoomProgrammes.Enabled && SceneRoomProgrammes.Of(genre, year) is { } music && rooms.Where(r => r.IsPerformance && r.Plays(genre, year))
                .OrderByDescending(r => SceneRoomProgrammes.Weight(r, music, year) * (r.Kind == SceneRoomKind.Club ? ClubWeek.Length : SceneRoomProgrammes.NightsIn(r, year).Count))
                .ThenBy(r => Array.IndexOf(KindPreference, r.Kind)).FirstOrDefault() is { } usual) return usual;
        foreach (var kind in KindPreference) {
            var room = rooms.FirstOrDefault(r => r.Kind == kind && r.Plays(genre, year));
            if (room != null) return room;
        }
        return rooms.FirstOrDefault(r => r.Kind == SceneRoomKind.Club);
    }

    /// <summary>What one player expects from a typical night in that room: the realized pay rules at typical fill.</summary>
    public static float ExpectedPlayerNightPay(SceneRoomProfile room, int year, int players) {
        if (room == null || !room.IsPerformance || players <= 0) return 0f;
        float level = PriceLevel(year), crowd = Capacity(room) * TypicalFill;
        return Terms(room.Kind) switch {
            SceneRoomPayTerms.DoorSplit => crowd * AdmissionFor(room.Kind, year) * DoorShare / ActsPerBill(room) / players,
            SceneRoomPayTerms.HouseWage => NewYorkScalePerNight * GoingRate(room.PlaceId) * level,
            SceneRoomPayTerms.FlatFee => FlatFeePerNight * GoingRate(room.PlaceId) * level,
            SceneRoomPayTerms.Basket => crowd * BasketPerHead * level / ActsPerBill(room) / players,
            SceneRoomPayTerms.Offering => crowd * OfferingPerHead * level / ActsPerBill(room) / players,
            _ => 0f
        };
    }

    /// <summary>A member's live pay for the year: what their room sets actually paid, plus the rest of the act's paid
    /// live hours (road for a signed act, room work for one seeking a deal) at the town's expected night. Gross.</summary>
    public static float MemberLiveIncome(SimulatedArtist a, Musician m, float liveHours, int players, int year) {
        if (!LocalScenes.LiveIncome || a == null || m == null || m.lifeState != MemberLifeState.Active) return 0f;
        (float stage, float pay) = LocalSceneRoomService.Realized(a.artistId, m.personId, year);
        pay += LocalSceneRoomService.Backing(m.personId, year).Pay;
        float unrealized = Math.Max(0f, Math.Max(liveHours, stage) - stage);
        if (unrealized <= 0f) return pay;
        string place = LocalScenePersistenceService.SceneIdFor(a.geography?.basePlaceId);
        var room = WorkingRoom(place, a.primaryGenre, year);
        // An act that is backed in its working room shares the night with the house band.
        int band = Math.Max(1, players) + (SceneHouseBandService.Needs(a, room) ? SceneHouseBandService.BandSize : 0);
        return pay + unrealized / HoursPerWorkingNight * ExpectedPlayerNightPay(room, year, band);
    }

    /// <summary>One act's pay for one set, given the finished bill. Door, basket and offering money is shared across
    /// the acts that played; wages and flat fees are per player.</summary>
    public static float SlotFee(SceneRoomProfile room, SceneBill bill, SceneAppearance slot, int performedActs) {
        if (room == null || !room.IsPerformance || performedActs <= 0) return 0f;
        if (!Calibrated) return bill.GrossReceipts * DoorShare / performedActs;
        float level = PriceLevel(bill.Year), players = slot.PersonIds.Count + (slot.BackingPersonIds?.Count ?? 0);
        return Terms(room.Kind) switch {
            SceneRoomPayTerms.DoorSplit => bill.GrossReceipts * DoorShare / performedActs,
            SceneRoomPayTerms.HouseWage => players * NewYorkScalePerNight * GoingRate(room.PlaceId) * level,
            SceneRoomPayTerms.FlatFee => players * FlatFeePerNight * GoingRate(room.PlaceId) * level,
            SceneRoomPayTerms.Basket => bill.Attendance * BasketPerHead * level / performedActs,
            SceneRoomPayTerms.Offering => bill.Attendance * OfferingPerHead * level / performedActs,
            _ => 0f
        };
    }
}
