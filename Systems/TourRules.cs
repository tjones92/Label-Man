using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The kind of road work offered (LiveTouringDirective.md §4.1). Saved by number: add at the end.</summary>
public enum TourKind { Hops, OneNighters, TheatreWeek, TeenPackage, CountryPackage, CollegeDates, SupportSlot, BallroomWeekend }

/// <summary>
/// The manager as a person (§4.1, author's ruling: the job doesn't decide the person). Six separate qualities, keyed on the
/// act and the manager's name; the job only shifts the odds. Never shown as numbers.
/// </summary>
public readonly record struct RoadTemper(float Hunger, float Care, float Control, float LongView, float KnowHow, float Nerve);

/// <summary>
/// LiveTouringDirective.md Phase 3 rules (--real-tours): fees, crowds, temperament and routing. Pure functions; the desk
/// keeps the state. Fee bands follow §4.4 and are proposed starting points.
/// </summary>
public static class TourRules {
	public static readonly string[] Agencies = { "Consolidated Artists", "National Talent Bureau", "Continental Booking", "Allied Artists Agency" };
	private static readonly string[] PromoterFirst = { "Sid", "Murray", "Hal", "Dewey", "Irving", "Buck", "Lonnie", "Manny", "Clyde", "Vic", "Dot", "Bea" };
	private static readonly string[] PromoterLast = { "Calloway", "Brenner", "Stokes", "Feld", "Mabry", "Kessler", "Dunaway", "Pruitt", "Sorrell", "Vance", "Garber", "Toomey" };

	public static string KindWord(TourKind kind) => kind switch {
		TourKind.Hops => "record hops and teen dances", TourKind.OneNighters => "one-nighters", TourKind.TheatreWeek => "a theatre week",
		TourKind.TeenPackage => "a package tour", TourKind.CountryPackage => "a country package", TourKind.SupportSlot => "an opening spot",
		TourKind.BallroomWeekend => "a ballroom weekend", _ => "college dates"
	};

	public static RoadTemper Temper(SimulatedArtist act) {
		float Draw(string quality) => BandLife.Unit($"road-temper|{act.artistId}|{act.managerName}|{quality}");
		float hunger = Draw("hunger"), care = Draw("care"), control = Draw("control"), longView = Draw("long"), know = Draw("know"), nerve = Draw("nerve");
		if (act.manager == ManagerArchetype.LocalHustler) { know -= .15f; hunger += .1f; }
		else if (act.manager == ManagerArchetype.Svengali) { control += .25f; know += .1f; }
		else if (act.manager == ManagerArchetype.None) {
			// Nobody manages them: the band answers for itself, so it follows what its own people are like.
			var people = act.members.Where(m => m.isActive).ToList();
			if (people.Count > 0) { hunger = people.Average(m => m.ambition); longView = people.Average(m => m.reliability); control = .3f; know = .25f; }
		}
		static float Clamp(float v) => Mathf.Clamp(v, 0f, 1f);
		return new RoadTemper(Clamp(hunger), Clamp(care), Clamp(control), Clamp(longView), Clamp(know), Clamp(nerve));
	}

	public static (string Name, float Honesty) Promoter(string regionId, int slot) {
		string key = $"promoter|{regionId}|{slot}";
		int Pick(string salt, int count) => Math.Min(count - 1, (int)(BandLife.Unit(key + salt) * count));
		return ($"{PromoterFirst[Pick("|f", PromoterFirst.Length)]} {PromoterLast[Pick("|l", PromoterLast.Length)]}",
			0.35f + 0.65f * BandLife.Unit(key + "|honest"));
	}

	/// <summary>Fee for one night, per act, by how hot the act is: 0 unknown, 1 regional record, 2 charting, 3 top ten.
	/// Interpolated between the 1960, 1965 and 1969 bands of §4.4.</summary>
	public static (float Low, float High) NightFee(int heat, int year) {
		(float, float)[] y60 = { (40, 100), (100, 250), (175, 350), (300, 600) };
		(float, float)[] y65 = { (50, 150), (200, 600), (400, 1000), (750, 2500) };
		(float, float)[] y69 = { (75, 250), (400, 1250), (1200, 3500), (3500, 10000) };
		heat = Mathf.Clamp(heat, 0, 3);
		(float Low, float High) Blend((float, float) a, (float, float) b, float t) =>
			(Mathf.Lerp(a.Item1, b.Item1, t), Mathf.Lerp(a.Item2, b.Item2, t));
		return year <= 1965 ? Blend(y60[heat], y65[heat], Mathf.Clamp((year - 1960) / 5f, 0f, 1f))
			: Blend(y65[heat], y69[heat], Mathf.Clamp((year - 1965) / 4f, 0f, 1f));
	}

	/// <summary>The same bands for a draw between two of them (see <see cref="Draw"/>).</summary>
	public static (float Low, float High) NightFee(float draw, int year) {
		draw = Mathf.Clamp(draw, 0f, 3f);
		int under = (int)draw;
		var a = NightFee(under, year);
		var b = NightFee(Math.Min(3, under + 1), year);
		return (Mathf.Lerp(a.Low, b.Low, draw - under), Mathf.Lerp(a.High, b.High, draw - under));
	}

	/// <summary>Weeks for a hit's heat to halve.</summary>
	public const float BuzzHalfLifeWeeks = 39f;
	/// <summary>Recognition at which a name alone draws like a top act.</summary>
	public const float FullRenown = .5f;

	/// <summary>
	/// What an act can ask at the door, 0 (nobody knows them) to 3 (top of the bill): the larger of what it is now
	/// (hits in the last year or two, a record on the chart) and what it has been (recognition, which fades), with a
	/// little of the other. No hit counts for life: a one-hit act is back on the local rooms in a few years, while a
	/// big name can still sell a house without a current record. <paramref name="livePosition"/> is the best place any
	/// of its records holds on the chart this week, 0 for none.
	/// </summary>
	public static float Draw(SimulatedArtist a, int week, int livePosition = 0) {
		if (a == null) return 0f;
		static float Faded(int weeks) => weeks == int.MaxValue ? 0f : Mathf.Pow(.5f, weeks / BuzzHalfLifeWeeks);
		float buzz = 2.5f * Math.Max(Faded(HitActHype.WeeksSinceTop10(a, week)), .6f * Faded(HitActCadence.WeeksSinceTop40(a, week)));
		if (livePosition > 0) buzz = Math.Max(buzz, livePosition <= 10 ? 2.5f : livePosition <= 40 ? 1.7f : 1.5f);
		bool newRecord = a.weeksSinceLastRelease <= 10;
		if (newRecord && a.regionalBreakouts > 0) buzz = Math.Max(buzz, 1f);
		float renown = 2.6f * Mathf.Clamp(ArtistRecognitionService.EffectiveRecognition(a) / FullRenown, 0f, 1f);
		return Mathf.Clamp(Math.Max(buzz, renown) + .35f * Math.Min(buzz, renown) + (newRecord ? .2f : 0f), 0f, 3f);
	}

	/// <summary>A lower-billed act's week on a package.</summary>
	public static (float Low, float High) PackageWeek(int heat, int year) {
		float t = Mathf.Clamp((year - 1960) / 5f, 0f, 1f), lift = heat >= 3 ? 2f : 1f;
		return (Mathf.Lerp(400, 500, t) * lift, Mathf.Lerp(600, 900, t) * lift);
	}

	public static int Capacity(TourKind kind) => kind switch {
		TourKind.Hops => 300, TourKind.OneNighters => 700, TourKind.TheatreWeek => 1500,
		TourKind.TeenPackage => 2500, TourKind.CountryPackage => 1800, TourKind.BallroomWeekend => 1600, _ => 800
	};

	/// <summary>Opening for somebody else: the house is theirs, sized by where their record stood (§4.1: larger late).</summary>
	public static int HeadlinerRoom(int chartPosition, int year) =>
		(int)((chartPosition <= 10 ? 2500 : 1200) * Mathf.Lerp(1f, 1.8f, Mathf.Clamp((year - 1962) / 7f, 0f, 1f)));

	/// <summary>A local opener gets a fraction of what the night would pay them on their own.</summary>
	public const float OpeningFeeShare = .4f;

	/// <summary>A place with no map position of its own (a satellite town) is measured from its city. Somewhere that still
	/// can't be placed is far, never next door.</summary>
	public static double Miles(string fromPlace, string toPlace) {
		static string Placed(string id) => ScenePlaceRegistry.Get(id) is { Latitude: null, PlayableCityId: { } city } ? city : id;
		return ScenePlaceRegistry.TryDomesticRoadMiles(Placed(fromPlace), Placed(toPlace), out double miles) ? miles : FarMiles;
	}
	public const double FarMiles = 500;

	/// <summary>Order the towns. Somebody who knows the road takes the nearest next; somebody who doesn't takes them as
	/// the calls came in, and the band drives the difference.</summary>
	public static List<string> Route(string from, IReadOnlyList<string> towns, int nights, float knowHow, string key) {
		var pool = towns.OrderBy(t => BandLife.Unit($"{key}|town|{t}")).ToList();
		if (pool.Count == 0) return new List<string>();
		var picked = Enumerable.Range(0, nights).Select(i => pool[i % pool.Count]).ToList();
		if (knowHow < .5f) return picked;
		var route = new List<string>();
		string at = from;
		while (picked.Count > 0) {
			string next = picked.OrderBy(t => Miles(at, t)).ThenBy(t => t, StringComparer.Ordinal).First();
			picked.Remove(next);
			route.Add(next);
			at = next;
		}
		return route;
	}

	/// <summary>How much a song still teaches the night it is played (§3.2, author's ruling: how new it is to the set, how
	/// often it has been played, how recently). Fresh is 1; worn thin about .35; revived after a year is relearned.</summary>
	public static float SongTeaches(int plays, int daysSinceLast) {
		if (plays == 0) return 1f;
		float worn = 1f / (1f + plays / 40f);
		float forgotten = Mathf.Clamp((daysSinceLast - 30) / 700f, 0f, 1f);
		return Mathf.Clamp(Mathf.Lerp(worn, 0.85f, forgotten), 0.35f, 1f);
	}
}
