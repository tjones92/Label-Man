using System;
using System.Collections.Generic;

/// <summary>
/// Feature boundary for coherent January 1960 careers (SimTools/OpeningCareersDesign.md). With it ON, a
/// post-roster pass gives ~75 launch acts a compact pre-1960 history and derives their counters, ages,
/// recognition and members' fame from it; it supersedes the quality-ranked <see cref="StarCanopy"/>.
/// Every draw is keyed on the world seed and the act id, so with it OFF no artist is touched and the
/// world is byte-identical; with it ON nothing else in the stream moves.
/// </summary>
public static class OpeningCareers {
	private static bool configured;
	private static bool enabled;
	public static bool Enabled => enabled;
	// --historical-independent-stars: named Independents hold their own January 1960 stars (OpeningCareerService.IndependentStars).
	public const string IndependentStarsSwitch = "--historical-independent-stars";
	public static bool IndependentStars { get; private set; }

	// --opening-group-fandom: a youth-market group's January 1960 history is a short fad, not a solo idol's career.
	// Fans of a 1950s rock and roll, doo-wop or R&B group bought the sound more than the people: most such groups had
	// one or two years of national hits, and the name faded quickly between them. With the switch on,
	// OpeningCareerService starts a star-rung youth group's national records no more than RecentFormationYears before
	// January 1960 and narrows its arc, and the group's replayed public recognition, opening following, opening
	// fanbase and teen attachment fade faster than a solo act's. Members' own fame is untouched. Off: nothing reads it.
	public const string GroupFandomSwitch = "--opening-group-fandom";
	public static bool GroupFandom { get; private set; }
	internal const int RecentFormationYears = 2;
	public const float GroupArcWidthYears = 1.5f;           // a solo current hitmaker's arc is 2 years wide, an established one's 5
	public const double GroupRecognitionHalfLifeWeeks = 104; // a solo act's name: ~277 weeks (ArtistRecognitionService)
	public const double GroupFollowingYearRetention = 0.5;   // a solo act's opening following keeps 0.75 a year
	public const double GroupFanbaseHalfLifeYears = 1.5;     // a solo act's opening fanbase: 3 years
	public const float GroupAttachmentShare = 0.6f;          // teen attachment to a group against a solo idol

	/// <summary>A band, trio or vocal group in a youth-market genre (teen fit at least R&B's), with the switch on.</summary>
	public static bool IsYouthGroup(SimulatedArtist artist) => GroupFandom && IsYouthGroupAct(artist);

	/// <summary>The act test alone, whatever the switches: also read live by <see cref="GroupFandomDecay"/>.</summary>
	public static bool IsYouthGroupAct(SimulatedArtist artist) =>
		artist != null && artist.type is ArtistType.Band or ArtistType.Trio or ArtistType.VocalGroup &&
		MediaOutletCatalog.TeenFit(GenreCatalog.MapLegacy(artist.primaryGenre, 1959)) >= 0.65f;

	internal static bool IsTeenIdolGenre(Genre genre) => genre is Genre.TeenPop or Genre.GirlGroup;

	public static void Configure(bool sceneDefault, IEnumerable<string> arguments) {
		if (configured) return;
		bool enable = false, disable = false;
		foreach (string argument in arguments ?? Array.Empty<string>()) {
			if (argument == "--opening-careers") enable = true;
			if (argument == "--no-opening-careers") disable = true;
			if (argument == IndependentStarsSwitch) IndependentStars = true;
			if (argument == GroupFandomSwitch) GroupFandom = true;
			if (argument == "--no-opening-group-fandom") GroupFandom = false;
		}
		if (enable && disable)
			throw new ArgumentException("--opening-careers and --no-opening-careers cannot be used together.");
		enabled = enable || (!disable && sceneDefault);
		configured = true;
	}

	internal static void ConfigureForProbe(bool enable) { configured = true; enabled = enable; }
	internal static void ResetForProbe() { configured = false; enabled = false; IndependentStars = false; GroupFandom = false; }
	internal static void SetIndependentStarsForChecks(bool value) => IndependentStars = value;
	internal static void SetGroupFandomForChecks(bool value) => GroupFandom = value;
}
