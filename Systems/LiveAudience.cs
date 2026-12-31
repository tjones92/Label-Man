using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Where a night is played, for who turns up. Not saved.</summary>
public enum LiveSetting { Hop, Club, SupperRoom, Coffeehouse, CommunityHall, Roadhouse, Theatre, TeenPackage, FamilyPackage, College }

/// <summary>Who is in a room: the share under 25, and how well each half's tastes fit the act (0-1).</summary>
public readonly record struct CrowdMix(float YoungShare, float YoungFit, float AdultFit);

/// <summary>
/// --live-fans (LiveTouringDirective.md §14): the player's acts win followers from the people actually in the room. The
/// crowd is drawn from the census cells by the kind of night, the hour and the season; only those who don't already know
/// the act are fresh; followers in a town turn out and bring friends. Pure rules, expected values, no RNG. Every rate
/// here is a proposed starting point.
/// </summary>
public static class LiveAudience {
	/// <summary>Approximate 1960 metropolitan populations, millions. For how big a town's going-out crowd is.</summary>
	private static readonly Dictionary<string, double> Metro = new(StringComparer.Ordinal) {
		["new_york"] = 10.7, ["boston"] = 2.6, ["philadelphia"] = 4.3, ["baltimore"] = 1.7, ["washington"] = 2.0,
		["pittsburgh"] = 2.4, ["chicago"] = 6.2, ["detroit"] = 3.8, ["cleveland"] = 1.9, ["cincinnati"] = 1.3,
		["minneapolis"] = 1.5, ["st_louis"] = 2.1, ["kansas_city"] = 1.1, ["omaha"] = .46, ["nashville"] = .46,
		["memphis"] = .67, ["atlanta"] = 1.0, ["new_orleans"] = .9, ["miami"] = .94, ["dallas"] = 1.1, ["houston"] = 1.4,
		["san_antonio"] = .72, ["phoenix"] = .66, ["albuquerque"] = .26, ["denver"] = .93, ["salt_lake_city"] = .38,
		["billings"] = .08, ["los_angeles"] = 6.7, ["san_francisco"] = 2.8, ["seattle"] = 1.1, ["portland"] = .82,
		["milwaukee"] = 1.2, ["indianapolis"] = .94, ["jackson_ms"] = .19, ["bakersfield"] = .29, ["macon"] = .18,
		["augusta"] = .22, ["muscle_shoals"] = .07, ["clovis_nm"] = .03,
	};

	/// <summary>Share of a town's people who go out to hear this sort of thing: the pool an act can use up.</summary>
	public const double CircuitShare = .02, SmallestCircuit = 1500;
	/// <summary>Followers in town who turn out on a given night, and the friends each brings.</summary>
	public const double FollowerTurnout = .10, FriendsPerFollower = .6;
	/// <summary>How many of those who have already seen the act can still be won, against a first sight.</summary>
	public const double SecondLook = .15;
	public const int SeenHalfLifeDays = 546;

	public static double TownPeople(string placeId) {
		if (placeId != null && Metro.TryGetValue(placeId, out double m)) return m * 1e6;
		var place = ScenePlaceRegistry.Get(placeId);
		// A satellite town is a slice of its city.
		return place?.PlayableCityId is { } city && Metro.TryGetValue(city, out double big) ? big * 1e6 * .2 : 100_000;
	}

	public static double CircuitPool(string placeId) => Math.Max(SmallestCircuit, TownPeople(placeId) * CircuitShare);

	/// <summary>Of an act's followers across a region, the share within reach of this town.</summary>
	public static double TownShare(string placeId) {
		var place = ScenePlaceRegistry.Get(placeId);
		if (place?.MarketRegionId == null) return 0;
		double cities = DistanceModel.GetCities().Where(c => c.parentRegionId == place.MarketRegionId)
			.Sum(c => Metro.GetValueOrDefault(c.cityId));
		return cities <= 0 ? 0 : Math.Min(1, .75 * TownPeople(placeId) / (cities * 1e6));
	}

	public static LiveSetting Of(SceneRoomKind kind) => kind switch {
		SceneRoomKind.Club => LiveSetting.Club, SceneRoomKind.ListeningRoom => LiveSetting.SupperRoom,
		SceneRoomKind.Coffeehouse => LiveSetting.Coffeehouse, SceneRoomKind.Roadhouse => LiveSetting.Roadhouse,
		SceneRoomKind.TeenHop => LiveSetting.Hop,
		_ => LiveSetting.CommunityHall
	};

	public static LiveSetting Of(TourKind kind) => kind switch {
		TourKind.Hops => LiveSetting.Hop, TourKind.TheatreWeek => LiveSetting.Theatre, TourKind.TeenPackage => LiveSetting.TeenPackage,
		TourKind.CountryPackage => LiveSetting.FamilyPackage, TourKind.CollegeDates => LiveSetting.College,
		TourKind.SupportSlot => LiveSetting.Theatre, _ => LiveSetting.Club
	};

	private static double Trap(double x, double a, double b, double c, double d) =>
		x <= a || x >= d ? 0 : x < b ? (x - a) / (b - a) : x <= c ? 1 : (d - x) / (d - c);

	/// <summary>How likely somebody of this age is to be there, before the hour and the season.</summary>
	public static double AgePull(LiveSetting setting, double age) => setting switch {
		LiveSetting.Hop => Trap(age, 11, 13, 18, 21),
		LiveSetting.Club => Trap(age, 17, 20, 30, 48),
		LiveSetting.SupperRoom => Trap(age, 23, 30, 50, 68),
		LiveSetting.Coffeehouse => Trap(age, 15, 18, 27, 42),
		LiveSetting.CommunityHall => Trap(age, 8, 16, 55, 75),
		LiveSetting.Roadhouse => Trap(age, 18, 22, 45, 62),
		LiveSetting.Theatre => Trap(age, 11, 15, 32, 55),
		LiveSetting.TeenPackage => Trap(age, 9, 13, 19, 26),
		LiveSetting.FamilyPackage => Trap(age, 5, 14, 55, 75),
		_ => Trap(age, 16, 18, 23, 30),
	};

	private static double When(LiveSetting setting, double age, GameDate date, int hour) {
		bool summer = date.month is >= 6 and <= 8, holiday = date.month == 12 && date.day >= 20;
		var day = date.DayOfWeek;
		bool weeknight = day is DayOfWeek.Monday or DayOfWeek.Tuesday or DayOfWeek.Wednesday or DayOfWeek.Thursday;
		double w = 1;
		if (age < 18) {
			w *= summer || holiday ? 1.2 : weeknight ? .5 : 1;
			if (hour >= 21) w *= .2;
		} else {
			if (weeknight) w *= .85;
			if (hour < 17) w *= .6;
		}
		if (setting == LiveSetting.College && summer) w *= .4;
		return w;
	}

	private static double Town(LiveSetting setting, bool urban) => setting switch {
		LiveSetting.Coffeehouse or LiveSetting.SupperRoom => urban ? 1.4 : .5,
		LiveSetting.Theatre or LiveSetting.College => urban ? 1.3 : .7,
		LiveSetting.Roadhouse => urban ? .6 : 1.8,
		_ => 1
	};

	/// <summary>How much somebody of this age weighs in a room, averaged over a span of ages.</summary>
	public static double Eligible(LiveSetting setting, int from, int to) =>
		Enumerable.Range(from, to - from + 1).Average(a => AgePull(setting, a));

	/// <summary>How much each census cell likes a genre, against the segment that likes it best.</summary>
	private static double[] Liking(Genre genre, int year) {
		var weights = GenreCatalog.TryGet(GenreCatalog.MapLegacy(genre, year), out GenreProfile profile) ? profile.SegmentWeights : null;
		var liking = new double[DemographicCells.Segments.Length];
		double most = 0;
		for (int s = 0; s < liking.Length; s++) {
			liking[s] = weights != null && weights.TryGetValue(DemographicCells.Segments[s].ToString(), out var w) ? w : 0;
			most = Math.Max(most, liking[s]);
		}
		for (int s = 0; s < liking.Length; s++) liking[s] = most > 0 ? liking[s] / most : .5;
		return liking;
	}

	/// <summary>How much somebody who doesn't care for the headliner still turns up.</summary>
	private const double ComesAnyway = .15;

	/// <summary>The room's crowd, from the region's census cells and their tastes. On somebody else's bill
	/// (<paramref name="draws"/>) the room fills with people who like the headliner, and the act is heard by them.</summary>
	public static CrowdMix Mix(MarketRegion region, LiveSetting setting, Genre genre, GameDate date, int hour, Genre? draws = null) {
		var cells = region == null ? null : DemographicCells.For(region.regionId);
		if (cells == null) return new CrowdMix(.5f, .5f, .5f);
		var taste = DemographicCells.Raked(region, date.year);
		int segments = DemographicCells.Segments.Length;
		var liking = Liking(genre, date.year);
		var theirs = draws is { } headliner ? Liking(headliner, date.year) : null;
		double young = 0, adult = 0, youngFit = 0, adultFit = 0;
		for (int d = 0; d < cells.Length; d++) {
			var cell = cells[d];
			if (cell.Persons <= 0) continue;
			double fit = 0, pull = 0;
			for (int s = 0; s < segments; s++) {
				double of = taste[d, s] / cell.Persons;
				fit += of * liking[s];
				if (theirs != null) pull += of * theirs[s];
			}
			double here = cell.Persons * Town(setting, cell.Urban == 1) / (FanCohorts.BirthLast[cell.Cohort] - FanCohorts.BirthFirst[cell.Cohort] + 1);
			for (int born = FanCohorts.BirthFirst[cell.Cohort]; born <= FanCohorts.BirthLast[cell.Cohort]; born++) {
				double age = date.year - born, n = here * AgePull(setting, age) * When(setting, age, date, hour);
				if (theirs != null) n *= ComesAnyway + (1 - ComesAnyway) * pull;
				if (age < 25) { young += n; youngFit += n * fit; } else { adult += n; adultFit += n * fit; }
			}
		}
		double all = young + adult;
		return all <= 0 ? new CrowdMix(.5f, .5f, .5f) : new CrowdMix((float)(young / all),
			(float)Math.Clamp(young > 0 ? youngFit / young : 0, 0, 1), (float)Math.Clamp(adult > 0 ? adultFit / adult : 0, 0, 1));
	}

	/// <summary>How good the night was, from what was played and how it came across.</summary>
	public static float Quality(ScenePerformanceSnapshot p) => p == null ? .5f
		: Math.Clamp(.35f * p.Execution + .35f * p.Communication + .15f * (p.Vocals ?? p.Execution) + .15f * p.Material, 0f, 1f);

	/// <summary>Of people seeing the act for the first time, the share who come away followers. A short set on a long
	/// bill is half forgotten, and anybody billed below the act people came for wins less.</summary>
	public static double WinRate(float quality, int minutes, bool lowerBilled) =>
		(.01 + .30 * Math.Pow(Math.Clamp((quality - .25) / .6, 0, 1), 1.5))
		* Math.Sqrt(Math.Clamp(minutes / 45.0, .1, 1)) * (lowerBilled ? .6 : 1);

	/// <summary>A night's new followers, young and adult. <paramref name="known"/> is how many of the town's circuit have
	/// already seen or follow them.</summary>
	public static (double Young, double Adult, double Fresh) Won(CrowdMix mix, double walkIns, double friends, double known,
		double pool, double rate) {
		double unaware = Math.Clamp(1 - known / Math.Max(1, pool), 0, 1);
		double fresh = walkIns * unaware;
		double heads = fresh + walkIns * (1 - unaware) * SecondLook + friends * 2;
		double young = heads * mix.YoungShare * rate * (.35 + .65 * mix.YoungFit);
		double adult = heads * (1 - mix.YoungShare) * rate * (.35 + .65 * mix.AdultFit);
		return (young, adult, fresh + friends);
	}
}
