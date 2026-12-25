using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// LiveTouringDirective.md Phase 7 (--late-sixties): smooth era change from 1965 through 1969 (no New Year's Day flip),
/// regional ballroom promoters with taste/temper/memory, larger crews and set lengths, and the economics of building an
/// in-house management/booking/prep/revue machine. Pure rules; the desk holds the state.
/// </summary>
public static class LateSixtiesRules {
	private static readonly string[] RegPromoterFirst = { "Marty", "Chet", "Gerry", "Sal", "Arthur", "Lou", "Bernie", "Frank", "Sy", "Mel" };
	private static readonly string[] RegPromoterLast = { "Gellman", "Kramer", "Roth", "Nolan", "Berman", "Sands", "Lowe", "Fletcher", "Gross", "Dorfman" };
	private static readonly string[] BallroomNames = { "the Avalon Ballroom", "the Carousel Hall", "the Civic Auditorium", "the Kinetic Ballroom", "the Electric Hall", "the Grand Ballroom" };

	/// <summary>0 in 1960–64, rising smoothly to 1 by 1969. Nothing flips on New Year's Day.</summary>
	public static float EraProgress(GameDate date) {
		float y = date.year + (date.month - 1) / 12f + (date.day - 1) / 365f;
		return Mathf.Clamp((y - 1964.5f) / 4.5f, 0f, 1f);
	}

	/// <summary>Packages thin out gradually across 1965–68 as acts can draw alone and tastes split.</summary>
	public static float PackageWeight(GameDate date) => Mathf.Lerp(1f, .18f, Mathf.Clamp((EraProgress(date) - .15f) / .7f, 0f, 1f));

	/// <summary>Ballroom weekends emerge gradually from late 1965 through 1969.</summary>
	public static float BallroomChance(GameDate date) {
		float y = date.year + (date.month - 1) / 12f;
		return y < 1965.5f ? 0f : Mathf.Clamp((y - 1965.5f) / 3.0f, 0f, 1f) * .55f;
	}

	/// <summary>Set length grows smoothly from 12–30 min early to 45–60+ min late (§4.8).</summary>
	public static int SetMinutesFor(TourKind kind, GameDate date) {
		float era = EraProgress(date);
		return kind switch {
			TourKind.TeenPackage => (int)Math.Round(Mathf.Lerp(12f, 25f, era)),
			TourKind.CountryPackage => (int)Math.Round(Mathf.Lerp(20f, 35f, era)),
			TourKind.TheatreWeek => (int)Math.Round(Mathf.Lerp(20f, 40f, era)),
			TourKind.SupportSlot => (int)Math.Round(Mathf.Lerp(20f, 35f, era)),
			TourKind.BallroomWeekend => (int)Math.Round(Mathf.Lerp(45f, 65f, era)),
			TourKind.CollegeDates => (int)Math.Round(Mathf.Lerp(45f, 70f, era)),
			_ => (int)Math.Round(Mathf.Lerp(35f, 60f, era)),
		};
	}

	/// <summary>Crew, amplifiers and sound system cost per date rises smoothly from 1965 onward (zero before).</summary>
	public static float CrewCostPerDate(TourKind kind, GameDate date, int heat) {
		float era = EraProgress(date);
		if (era <= .05f) return 0f;
		float baseCost = kind switch {
			TourKind.BallroomWeekend => 40f,
			TourKind.OneNighters => 25f,
			TourKind.CollegeDates => 20f,
			_ => 10f
		};
		return MathF.Round(baseCost * era * (1f + .5f * Math.Max(0, heat - 1)));
	}

	/// <summary>Named regional ballroom promoter with a room, taste (genre family), temper, and keyed identity.</summary>
	public static (string Name, string Room, GenreFamily Taste, float Temper) RegionalPromoter(string placeId, GameDate date) {
		string key = $"reg-promoter|{placeId}";
		int Pick(string salt, int n) => Math.Min(n - 1, (int)(BandLife.Unit(key + salt) * n));
		var tastes = new[] { GenreFamily.Rock, GenreFamily.RhythmAndSoul, GenreFamily.Folk, GenreFamily.Blues, GenreFamily.Jazz };
		return (
			$"{RegPromoterFirst[Pick("|f", RegPromoterFirst.Length)]} {RegPromoterLast[Pick("|l", RegPromoterLast.Length)]}",
			BallroomNames[Pick("|r", BallroomNames.Length)],
			tastes[Pick("|t", tastes.Length)],
			BandLife.Unit(key + "|temper")
		);
	}

	/// <summary>Stronghold standing word — never exposes raw numbers.</summary>
	public static string StrongholdWord(int goodNights) => goodNights switch {
		>= 6 => "a stronghold for them",
		>= 3 => "a friendly town that remembers them",
		>= 1 => "they played well there once",
		_ => null
	};

	/// <summary>Whether a regional promoter likes a thin set on a long late-sixties stage (§4.8).</summary>
	public static bool ThinActPunished(int setMinutes, float tightness, float learnedSkill) =>
		setMinutes >= 45 && (tightness < .45f || learnedSkill < .45f);

	// ---- In-house machine setup costs and ongoing overhead (§6) ----
	// Expensive, late business — not a cheap skill unlock.
	public const float ManagementDeskSetup = 2500f;
	public const float BookingDeskSetup = 3000f;
	public const float PrepProgramSetup = 1500f;
	public const float PrepWeeklyCost = 45f;
	public const float RevueBusSetup = 4000f;
	public const float RevueWeeklyCost = 120f;
	public const int MinRosterForMachine = 3;
	public const int MinRosterForRevue = 4;
	public const float InHouseAgentShare = .04f; // licensing/union/office overhead vs outside 10%
}
