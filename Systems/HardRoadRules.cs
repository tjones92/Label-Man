using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>How an act is treated on the 1960s road (LiveTouringDirective.md §4.7). Derived from existing act facts when
/// the save carries no explicit ethnicity field.</summary>
public enum ActRoadGroup { General, Black, Mixed }

/// <summary>Seating policy in a town's ordinary public rooms on a given date.</summary>
public enum RoomSeating { Integrated, Mixed, Segregated }

/// <summary>Where a Black or mixed act can sleep in a town.</summary>
public enum LodgingKind { OpenHotel, RoomingHouse, LateDrive }

/// <summary>Policing pressure on an out-of-town Black or mixed act after dark.</summary>
public enum PolicingLevel { Routine, Watchful, Tight }

/// <summary>Plain factual picture of one town on one date, for one act group. Never grants a bonus for danger.</summary>
public sealed record PlaceRoadFacts(
	string PlaceId,
	RoomSeating Seating,
	LodgingKind Lodging,
	PolicingLevel Policing,
	string CircuitRoom,
	string RoomingHouse,
	bool AfterCivilRightsAct
) {
	public bool HasCircuitHub => CircuitRoom != null;
	public bool HasConcern => Seating == RoomSeating.Segregated || Lodging == LodgingKind.LateDrive || Policing != PolicingLevel.Routine;
}

/// <summary>
/// LiveTouringDirective.md Phase 5 (--hard-road): town-by-town plain facts about segregation, lodging, policing and the
/// welcoming Black theatre &amp; rooming-house network; July 2, 1964 legal change with uneven later practice; promoter
/// trustworthiness; and sober, honest wording without slurs, spectacle, or bonuses for sending people into harm.
/// </summary>
public static class HardRoadRules {
	/// <summary>Civil Rights Act of 1964 signed July 2, 1964: changes the legal fact of public accommodations.</summary>
	public static readonly GameDate CivilRightsActDate = new(1964, 7, 2);

	// Fictional Black-circuit theatres, halls and rooming houses (author's ruling §10: invented people and places).
	// Anchor towns reviewed against the historical circuit map (northeast theatres, border hubs, Deep South corridors,
	// Texas/Louisiana, Midwest and West Coast hubs). Marked for the later historical realism audit (§10).
	private sealed record TownSpec(
		int IntegrateByYear,       // Year ordinary public rooms generally stop segregating (uneven post-1964 practice).
		int MixedFromYear,         // Year rooms move from segregated to mixed/uneven before full integration.
		int TightUntilYear,        // Year tight after-dark policing eases to watchful (0 = never tight).
		int WatchfulUntilYear,     // Year watchful policing eases to routine (0 = routine throughout).
		bool OpenHotelPre1964,     // Whether ordinary downtown hotels generally admit Black guests before July 1964.
		string CircuitRoom,        // Welcoming Black-circuit theatre/club name, if a known stop on the network.
		string RoomingHouse        // Friendly tourist home / rooming house name, if established in town.
	);

	// Reviewed town by town for every US place in ScenePlaceRegistry.
	// North & West Coast cities generally had integrated downtown halls earlier (though some clubs/hotels lingered
	// watchful or informal); border cities transitioned unevenly; Deep South & Gulf cities enforced Jim Crow through
	// July 1964 and shifted unevenly across 1965-1968. Circuit hubs were real achievements with allies and good nights.
	private static readonly Dictionary<string, TownSpec> Towns = new(StringComparer.Ordinal) {
		// East Coast — major Black theatre network hubs
		["new_york"]      = new(1960, 1960, 0,    1960, true,  "the Lenox Theatre",          "Miss Edna's on 131st"),
		["newark"]        = new(1960, 1960, 0,    1960, true,  "the Springfield Ballroom",   "Mrs. Hollis's Guest House"),
		["boston"]        = new(1960, 1960, 0,    1960, true,  "the Tremont Avenue Club",    "the Shawmut House"),
		["cambridge"]     = new(1960, 1960, 0,    1960, true,  null,                         "the Shawmut House"),
		["philadelphia"]  = new(1960, 1960, 0,    1960, true,  "the North Broad Theatre",    "Sister Ruth's Rooms"),
		["baltimore"]     = new(1964, 1961, 0,    1965, false, "the Avenue Theatre",         "Miss Mabel's on Druid Hill"),
		["washington"]    = new(1960, 1960, 0,    1963, true,  "the U Street Theatre",       "the Whitelaw Annex"),
		["pittsburgh"]    = new(1960, 1960, 0,    1960, true,  "the Centre Avenue Grill",    "Mrs. Carter's House"),

		// Great Lakes — major hubs & Midwest corridor
		["chicago"]       = new(1960, 1960, 0,    1962, true,  "the 47th Street Theatre",    "the Bronzeville Rooms"),
		["gary"]          = new(1962, 1960, 0,    1964, false, "the Broadway Palace",        "Mrs. Gaines's House"),
		["detroit"]       = new(1960, 1960, 0,    1962, true,  "the Woodward Ballroom",      "the Hastings Guest House"),
		["cleveland"]     = new(1960, 1960, 0,    1961, true,  "the Cedar Avenue Hall",      "Miss Evelyn's Rooms"),
		["cincinnati"]    = new(1963, 1960, 0,    1964, false, "the Walnut Hills Club",      "the West End House"),
		["indianapolis"]  = new(1964, 1961, 0,    1965, false, "the Indiana Avenue Lounge",  "Mrs. Brooks's Rooms"),
		["milwaukee"]     = new(1962, 1960, 0,    1963, true,  "the Bronze Tavern",          "the Walnut Street House"),

		// Great Plains — border & river hubs
		["minneapolis"]   = new(1960, 1960, 0,    1960, true,  null,                         "the Rondo Tourist Home"),
		["st_paul"]       = new(1960, 1960, 0,    1960, true,  null,                         "the Rondo Tourist Home"),
		["st_louis"]      = new(1964, 1961, 0,    1965, false, "the Mill Creek Ballroom",    "Miss Lillian's Rooms"),
		["kansas_city"]   = new(1964, 1960, 0,    1964, false, "the 18th Street Hall",       "the Vine Street Hotel"),
		["omaha"]         = new(1963, 1960, 0,    1963, false, "the North 24th Ballroom",    "Mrs. Patterson's House"),

		// Deep South — segregated public rooms pre-July 1964, uneven transition 1965-1968, strong circuit hubs
		["nashville"]     = new(1965, 1963, 1964, 1966, false, "the Jefferson Street Club",  "Miss Coretta's Guest House"),
		["memphis"]       = new(1966, 1964, 1965, 1967, false, "the Beale Street Theatre",   "the Foote Street Hotel"),
		["atlanta"]       = new(1965, 1963, 1964, 1966, false, "the Auburn Avenue Hall",     "Mrs. Yates's Tourist Home"),
		["macon"]         = new(1967, 1965, 1966, 1968, false, "the Cotton Avenue Lounge",   "Miss Bertha's Rooms"),
		["augusta"]       = new(1967, 1965, 1966, 1968, false, "the Ninth Street Club",      "the Gwinnett Guest House"),
		["new_orleans"]   = new(1966, 1964, 1965, 1967, false, "the Claiborne Ballroom",     "Miss Delores's on Dryades"),
		["jackson_ms"]    = new(1968, 1966, 1967, 1969, false, "the Farish Street Hall",     "the Summers Rooming House"),
		["muscle_shoals"] = new(1967, 1965, 1966, 1968, false, null,                         null),
		["miami"]         = new(1965, 1963, 1964, 1966, false, "the Overtown Theatre",       "the Second Avenue Hotel"),

		// Southwest — Texas & border circuit
		["dallas"]        = new(1966, 1964, 1965, 1967, false, "the Elm Street Ballroom",    "Mrs. Mayfield's House"),
		["fort_worth"]    = new(1966, 1964, 1965, 1967, false, "the Southside Lounge",       "Mrs. Mayfield's House"),
		["denton"]        = new(1967, 1965, 1966, 1968, false, null,                         null),
		["houston"]       = new(1966, 1964, 1965, 1967, false, "the Fourth Ward Club",       "the Dowling Street House"),
		["san_antonio"]   = new(1965, 1963, 1964, 1965, false, "the Eastside Hall",          "Mrs. Coleman's Rooms"),
		["phoenix"]       = new(1965, 1962, 0,    1965, false, "the South Central Lounge",   "the Jefferson Guest House"),
		["albuquerque"]   = new(1964, 1961, 0,    1964, false, null,                         "Mrs. Delgado's Rooms"),
		["clovis_nm"]     = new(1966, 1964, 1964, 1966, false, null,                         null),

		// Rockies — small Black communities, limited circuit lodging
		["denver"]        = new(1962, 1960, 0,    1962, true,  "the Five Points Hall",       "the Rossonian Annex"),
		["salt_lake_city"]= new(1965, 1962, 0,    1965, false, null,                         null),
		["billings"]      = new(1965, 1962, 0,    1965, false, null,                         null),

		// West Coast — mostly open, strong hubs in LA/Oakland/SF, watchful cops in parts of LA early
		["los_angeles"]   = new(1960, 1960, 0,    1965, true,  "the Central Avenue Ballroom", "the Dunbar Annex"),
		["hollywood"]     = new(1961, 1960, 0,    1964, true,  null,                         "the Dunbar Annex"),
		["pasadena"]      = new(1962, 1960, 0,    1963, false, null,                         "the Dunbar Annex"),
		["san_francisco"] = new(1960, 1960, 0,    1961, true,  "the Fillmore Street Club",   "the Booker Rooms"),
		["oakland"]       = new(1960, 1960, 0,    1961, true,  "the Seventh Street Club",    "the Booker Rooms"),
		["berkeley"]      = new(1960, 1960, 0,    1960, true,  null,                         "the Booker Rooms"),
		["bakersfield"]   = new(1964, 1961, 0,    1965, false, null,                         null),
		["seattle"]       = new(1960, 1960, 0,    1961, true,  "the Jackson Street Lounge",  "Mrs. Reed's Guest House"),
		["tacoma"]        = new(1961, 1960, 0,    1962, true,  null,                         "Mrs. Reed's Guest House"),
		["portland"]      = new(1961, 1960, 0,    1963, false, "the Williams Avenue Club",   "Mrs. Harper's House"),
	};

	private static readonly string[] AllyFirst = { "Bertha", "Dewey", "Otis", "Hattie", "Clarence", "Eula", "Rufus", "Minnie", "Walter", "Mae" };
	private static readonly string[] AllyLast = { "Tolliver", "Pryor", "Gaston", "Bembry", "Haskins", "Lott", "Whitfield", "Dixon", "Sutton", "Bland" };

	public static bool AfterCivilRightsAct(GameDate date) => date.CompareTo(CivilRightsActDate) >= 0;

	/// <summary>
	/// Whether an act rides the Black circuit or faces segregated-road conditions. Reads persisted per-member ethnicity
	/// first (detecting real mixed line-ups directly from members); falls back to primaryGenre + artistId when all active
	/// members are null (legacy saves or solo/unspecified rolls).
	/// </summary>
	public static ActRoadGroup GroupOf(SimulatedArtist a) {
		if (a == null) return ActRoadGroup.General;
		var active = a.members?.Where(m => m != null && m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		if (active != null && active.Count > 0 && active.Any(m => !string.IsNullOrEmpty(m.ethnicity))) {
			int black = active.Count(m => m.ethnicity?.ToLowerInvariant() is "black" or "jamaican");   // a ska band plays the same road
			if (black == active.Count) return ActRoadGroup.Black;
			if (black > 0) return ActRoadGroup.Mixed;
			if (active.All(m => !string.IsNullOrEmpty(m.ethnicity))) return ActRoadGroup.General;
		}
		if (MarketRegion.IsBlackAudienceGenre(a.primaryGenre) || a.primaryGenre is Genre.Blues or Genre.Funk or Genre.Motown)
			return ActRoadGroup.Black;
		if (a.primaryGenre == Genre.Jazz)
			return BandLife.Unit($"road-group|{a.artistId}") < .65f ? ActRoadGroup.Black : ActRoadGroup.Mixed;
		if (a.primaryGenre == Genre.GirlGroup)
			return BandLife.Unit($"road-group|{a.artistId}") < .55f ? ActRoadGroup.Black : ActRoadGroup.General;
		if (a.primaryGenre is Genre.RockAndRoll or Genre.Folk && BandLife.Unit($"road-group|{a.artistId}") < .12f)
			return ActRoadGroup.Mixed;
		return ActRoadGroup.General;
	}

	public static bool IsCircuitAct(ActRoadGroup group) => group is ActRoadGroup.Black or ActRoadGroup.Mixed;

	/// <summary>Plain factual road conditions for a town on a given date for one act group.</summary>
	public static PlaceRoadFacts FactsFor(string placeId, GameDate date, ActRoadGroup group) {
		bool afterLaw = AfterCivilRightsAct(date);
		var place = ScenePlaceRegistry.Get(placeId);
		if (place?.CountryCode != "US" || group == ActRoadGroup.General)
			return new PlaceRoadFacts(placeId, RoomSeating.Integrated, LodgingKind.OpenHotel, PolicingLevel.Routine, null, null, afterLaw);

		if (!Towns.TryGetValue(placeId, out var spec)) {
			// Unknown US town: derive conservatively from its market region.
			bool south = place.MarketRegionId == "deepsouth";
			spec = south ? new TownSpec(1967, 1965, 1966, 1968, false, null, null)
				: new TownSpec(1962, 1960, 0, 1962, !south, null, null);
		}

		RoomSeating seating;
		if (date.year >= spec.IntegrateByYear) seating = RoomSeating.Integrated;
		else if (date.year >= spec.MixedFromYear) seating = RoomSeating.Mixed;
		else seating = RoomSeating.Segregated;

		// Before July 1964, downtown hotels barred Black guests in segregated/border towns; the circuit rooming house
		// is what made sleeping possible. After July 1964, hotels opened legally, though practice lagged unevenly.
		bool hotelsOpen = afterLaw && date.year >= spec.MixedFromYear + 1 || spec.OpenHotelPre1964;
		LodgingKind lodging = spec.RoomingHouse != null && (!hotelsOpen || date.year < spec.IntegrateByYear)
			? LodgingKind.RoomingHouse
			: hotelsOpen ? LodgingKind.OpenHotel : LodgingKind.LateDrive;

		PolicingLevel policing = date.year < spec.TightUntilYear ? PolicingLevel.Tight
			: date.year < spec.WatchfulUntilYear ? PolicingLevel.Watchful : PolicingLevel.Routine;
		// Mixed groups drew extra attention under tight policing before integration.
		if (group == ActRoadGroup.Mixed && policing == PolicingLevel.Watchful && !afterLaw) policing = PolicingLevel.Tight;

		return new PlaceRoadFacts(placeId, seating, lodging, policing, spec.CircuitRoom, spec.RoomingHouse, afterLaw);
	}

	/// <summary>An ally promoter who runs a welcoming Black-circuit room in this town.</summary>
	public static (string Name, float Honesty) AllyPromoter(string placeId) {
		string key = $"ally-promoter|{placeId}";
		int Pick(string salt, int count) => Math.Min(count - 1, (int)(BandLife.Unit(key + salt) * count));
		return ($"{AllyFirst[Pick("|f", AllyFirst.Length)]} {AllyLast[Pick("|l", AllyLast.Length)]}",
			0.88f + 0.12f * BandLife.Unit(key + "|honest"));
	}

	/// <summary>Whether this town's circuit network gives a Black-circuit act a welcoming night.</summary>
	public static bool HasCircuitRoom(string placeId) => placeId != null && Towns.TryGetValue(placeId, out var spec) && spec.CircuitRoom != null;

	public static string CircuitRoomName(string placeId) => placeId != null && Towns.TryGetValue(placeId, out var spec) ? spec.CircuitRoom : null;

	/// <summary>Plain words for a town's facts before departure. Never slurs, never sensationalized.</summary>
	public static string FactsLine(PlaceRoadFacts f, string town) {
		var parts = new List<string>();
		if (f.CircuitRoom != null) parts.Add($"{f.CircuitRoom} is a welcoming room");
		else if (f.Seating == RoomSeating.Segregated)
			parts.Add(f.AfterCivilRightsAct ? "rooms there still segregate despite the law" : "rooms there are segregated");
		else if (f.Seating == RoomSeating.Mixed) parts.Add("seating varies by room");

		if (f.Lodging == LodgingKind.RoomingHouse) parts.Add($"{f.RoomingHouse} will put them up");
		else if (f.Lodging == LodgingKind.LateDrive) parts.Add("no friendly lodging in town (overnight drive out)");

		if (f.Policing == PolicingLevel.Tight) parts.Add("police lean hard on out-of-town cars after dark");
		else if (f.Policing == PolicingLevel.Watchful) parts.Add("local police keep a close eye on visiting bands");

		return parts.Count == 0 ? null : $"{town}: {string.Join("; ", parts)}.";
	}

	/// <summary>How likely a Black or mixed act is to push back on a segregated date themselves.</summary>
	public static float RefusalLikelihood(Musician m, PlaceRoadFacts f) {
		if (m == null || f.Seating != RoomSeating.Segregated) return 0f;
		float baseRate = f.AfterCivilRightsAct ? .55f : .22f;
		return Mathf.Clamp(baseRate + .35f * m.ego + .15f * (1f - m.temperament) - .10f * (1f - m.loyalty), 0f, .92f);
	}

	/// <summary>Rare, serious trouble chance on a tough road date. Zero on ordinary safe routes and integrated rooms.
	/// Never yields any reward or bonus.</summary>
	public static float TroubleChance(PlaceRoadFacts f, bool circuitTravel, bool hasRoomingHouse) {
		if (f.Policing == PolicingLevel.Routine) return 0f;
		float p = f.Policing == PolicingLevel.Tight ? .06f : .015f;
		if (hasRoomingHouse) p *= .45f;
		if (circuitTravel) p *= .40f;
		if (f.HasCircuitHub) p *= .60f;
		return p;
	}

	/// <summary>Plain, sober note when serious trouble occurs. Never slurs, never graphic, never a punchline.</summary>
	public static string TroubleWord(string town, bool pressured, string key) {
		string[] calm = {
			$"Stopped on the highway outside {town} after the show. Nobody was hurt, and they cleared out by morning.",
			$"Trouble outside the hall in {town} after the last set. They packed the van and drove straight out.",
			$"A window went in on the van in {town} after midnight. Nobody was hurt, and it rattled everyone."
		};
		int i = Math.Min(calm.Length - 1, (int)(BandLife.Unit(key + "|trouble-word") * calm.Length));
		return pressured ? calm[i] + " They remember who told them to take that date." : calm[i];
	}

	/// <summary>Sanity check helper: ensures every town in the catalog returns valid facts and sober copy.</summary>
	public static bool HardRoadFactsSafeCopy() {
		foreach (string id in Towns.Keys) {
			var f = FactsFor(id, new GameDate(1962, 6, 1), ActRoadGroup.Black);
			string line = FactsLine(f, id);
			if (line != null && line.Length == 0) return false;
		}
		return TroubleWord("Memphis", true, "check").Contains("remember") && !TroubleWord("Memphis", false, "check").Contains("remember");
	}

	/// <summary>Cost per remaining date to travel with a circuit driver and booked rooming houses.</summary>
	public const float CircuitDriverPerDate = 8f;
	/// <summary>Modest per-head lodging savings at a friendly rooming house vs a downtown hotel.</summary>
	public const float RoomingHousePerHead = 2f;
	/// <summary>Modest cancellation cost when the label backs a refusal and pays off the promoter's expenses.</summary>
	public const float BackRefusalCostPerDate = 25f;
	/// <summary>Extra tiredness from a forced overnight drive when there is no friendly lodging in town.</summary>
	public const float LateDriveTiredness = .12f;
	/// <summary>Trust gained when the label backs an act's refusal; lost when it pressures them to play anyway.</summary>
	public const float BackRefusalTrustGain = .06f;
	public const float PressureTrustLoss = .10f;
	public const float PressureTroubleExtraTrustLoss = .08f;
	/// <summary>Room capacity boost on welcoming Black-circuit hub nights (good nights, never a danger bonus).</summary>
	public const float CircuitHubCrowdBoost = .12f;
}
