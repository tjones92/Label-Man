using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --label-city-weights (ProceduralLabelCityWeightingHandoff.md): places procedural labels, opening roster and runtime
/// births, by a city-weight table instead of the uniform pickers. One <c>GameRandom.Randf()</c> per placement.
///
/// <b>General weights (sourced).</b> Firms with national chart reach in 1960-61 that are not one of the 43 historical
/// templates or their imprints: every independent with a national Top 10 record in 1960 or 1961
/// (SimLogs/historical-top10-1960, -1961, labels from the Wikipedia infobox / Billboard print), plus every label on
/// both the KDWB (Minneapolis) and KFWB (Los Angeles) 1960 surveys (SimLogs/historical-station-surveys). Imprints merge
/// into their firm (Carlton/Guaranteed, Kapp/Leader, End/Gone, Time/Shad/Brent, Vista/Buena Vista). Labels whose city
/// could not be placed with confidence are left out (University, Terrace, Milestone, Republic, Audicon). 46 firms:
/// New York 24 (Cadence, Carlton, Top Rank, Laurie, Old Town, Herald, End, Roulette, Kapp, Dunes, Scepter, Coed,
/// Beltone, Big Top, Canadian-American, Warwick, Hull, Madison, Everest, Sue, Time, Shell, Promo, Heritage); Los Angeles
/// 12 (Signet, Highland, Hi-Fi, Gregmark, Keen, Challenge, Dore, Eldo, Era, Lute, Indigo, Vista); Philadelphia 3 (Jamie,
/// Swan, V-Tone); New Orleans 2 (Minit, Instant); Memphis 1 (Hi); Chicago 1 (Chief); Seattle 1 (Dolton); Minneapolis 1
/// (Soma); Norfolk 1 (Legrand, placed at Washington D.C., the nearest catalog city in the same region). Rule: weight =
/// firms + 0.5, so every catalog city keeps some regional operators. The Deep South gets 9.0% of the general weight
/// (5.5 of 61).
///
/// <b>Archetype tilts (authored).</b> Four archetypes that the old picker sent to a "southern" list or to Nashville
/// alone get their own tables, from the cities their 1950s-60s independents worked in. The other archetypes keep their
/// existing placement (SoulFactory, TeenHitMachine, FolkBoutique, JazzPrestige).
/// </summary>
public static class LabelCityWeights {
	public const string Switch = "--label-city-weights";
	public static bool Enabled => GameyAuditArguments.Has(Switch);

	internal static readonly IReadOnlyList<(string city, float weight)> General = new (string, float)[] {
		// Newark is left out: it has no DistanceModel node, so a runtime birth there would resolve unmapped.
		("New York", 24.5f), ("Philadelphia", 3.5f), ("Boston", .5f), ("Pittsburgh", .5f), ("Baltimore", .5f),
		("Washington D.C.", 1.5f),
		("Chicago", 1.5f), ("Detroit", .5f), ("Cleveland", .5f), ("Cincinnati", .5f),
		("Minneapolis", 1.5f), ("St. Louis", .5f), ("Kansas City", .5f), ("Omaha", .5f),
		("Memphis", 1.5f), ("Nashville", .5f), ("New Orleans", 2.5f), ("Atlanta", .5f), ("Miami", .5f),
		("Houston", .5f), ("Dallas", .5f), ("San Antonio", .5f), ("Phoenix", .5f), ("Albuquerque", .5f),
		("Denver", .5f), ("Salt Lake City", .5f), ("Billings", .5f),
		("Los Angeles", 12.5f), ("San Francisco", .5f), ("Seattle", 1.5f)
	};

	// Country independents: Nashville (Starday, Hickory, Monument, Nashboro's country line), Los Angeles (Fabor,
	// Challenge, Crest), Cincinnati (King's hillbilly catalogue), Houston (D, Starday's Texas origin), Texas and the
	// Southwest (Sarg, Ramco), Memphis (Sun's country sides).
	internal static readonly IReadOnlyList<(string city, float weight)> Country = new (string, float)[] {
		("Nashville", .45f), ("Los Angeles", .15f), ("Cincinnati", .10f), ("Houston", .10f), ("Dallas", .05f),
		("San Antonio", .05f), ("Phoenix", .05f), ("Memphis", .05f)
	};
	// Blues and R&B independents: Chicago (Chess, Vee-Jay, Cobra, Chief), Los Angeles (Modern/Kent/RPM, Aladdin,
	// Specialty), New York (Fire/Fury, Herald/Ember), Detroit (Fortune), Houston (Duke), Memphis, New Orleans, Nashville.
	internal static readonly IReadOnlyList<(string city, float weight)> Blues = new (string, float)[] {
		("Chicago", .35f), ("Los Angeles", .20f), ("New York", .10f), ("Detroit", .10f), ("Houston", .10f),
		("Memphis", .05f), ("New Orleans", .05f), ("Nashville", .05f)
	};
	// Gospel: Chicago (Vee-Jay, Chess/Checker), New York and Newark (Savoy, Gotham), Los Angeles (Specialty),
	// Houston (Peacock), Nashville (Nashboro), Detroit (JVB, HOB), Memphis, Atlanta.
	internal static readonly IReadOnlyList<(string city, float weight)> Gospel = new (string, float)[] {
		("Chicago", .25f), ("New York", .10f), ("Newark", .10f), ("Los Angeles", .15f), ("Houston", .10f),
		("Nashville", .10f), ("Detroit", .10f), ("Memphis", .05f), ("Atlanta", .05f)
	};
	// Rockabilly and rock and roll independents: Los Angeles (Era, Dore, Challenge, Del-Fi), Memphis (Sun, Phillips
	// International, Hi, Fernwood, Judd), New York, the Southwest (Norman Petty's Clovis sessions, Dallas, Houston),
	// Philadelphia, Minneapolis (Soma), Nashville.
	internal static readonly IReadOnlyList<(string city, float weight)> Rock = new (string, float)[] {
		("Los Angeles", .35f), ("Memphis", .15f), ("New York", .10f), ("Albuquerque", .10f), ("Dallas", .10f),
		("Houston", .05f), ("Philadelphia", .05f), ("Minneapolis", .05f), ("Nashville", .05f)
	};

	/// <summary>The table an archetype draws from, or null when it keeps its legacy placement.</summary>
	internal static IReadOnlyList<(string city, float weight)> TableFor(LabelArchetype? archetype) =>
		TableFor(archetype, HistoricalLabelGeneration.Enabled);

	internal static IReadOnlyList<(string city, float weight)> TableFor(LabelArchetype? archetype, bool historical) {
		if (!historical) {
			return archetype switch {
				LabelArchetype.CountrySpecialist => Country,
				LabelArchetype.BluesRoots => Blues,
				LabelArchetype.GospelPowerhouse => Gospel,
				LabelArchetype.RockRebel => Rock,
				LabelArchetype.SoulFactory or LabelArchetype.TeenHitMachine or LabelArchetype.FolkBoutique or LabelArchetype.JazzPrestige => null,
				_ => General
			};
		}
		return archetype switch {
			LabelArchetype.CountrySpecialist => Country,
			LabelArchetype.BluesRoots => Blues,
			LabelArchetype.GospelPowerhouse => Gospel,
			LabelArchetype.RockRebel => RockHistorical,
			LabelArchetype.SoulFactory => SoulHistorical,
			LabelArchetype.TeenHitMachine => TeenHistorical,
			LabelArchetype.FolkBoutique => FolkHistorical,
			LabelArchetype.JazzPrestige => JazzHistorical,
			LabelArchetype.EasyListeningHouse => EasyListeningHistorical,
			LabelArchetype.ComedyNovelty => ComedyHistorical,
			LabelArchetype.LatinSpecialist => LatinHistorical,
			LabelArchetype.PsychedelicRock => PsychHistorical,
			LabelArchetype.CaribbeanImporter => CaribbeanHistorical,
			LabelArchetype.MainstreamPopHouse => MainstreamPopHistorical,
			_ => GeneralHistorical
		};
	}

	// ---- --historical-label-gen tables (keeps General/Rock untouched for existing checks) ------------------------

	// Same 46-firm Top-10/KDWB/KFWB core, plus a metro-pop-informed floor (0.15 * metro pop millions, min 0.05,
	// with a music-industry hub floor for Nashville/Memphis/New Orleans/Detroit) so Billings (0.1M) no longer ties
	// Detroit (3.8M), San Francisco (3.0M), Boston (2.6M), Houston (1.6M), Atlanta (1.3M), or Nashville.
	internal static readonly IReadOnlyList<(string city, float weight)> GeneralHistorical = new (string, float)[] {
		("New York", 26.4f), ("Philadelphia", 3.65f), ("Boston", 0.39f), ("Pittsburgh", 0.36f), ("Baltimore", 0.30f),
		("Washington D.C.", 1.30f), ("Newark", 0.25f),
		("Chicago", 1.93f), ("Detroit", 0.85f), ("Cleveland", 0.32f), ("Cincinnati", 0.35f),
		("Minneapolis", 1.23f), ("St. Louis", 0.32f), ("Kansas City", 0.15f), ("Omaha", 0.08f),
		("Memphis", 1.35f), ("Nashville", 0.90f), ("New Orleans", 2.35f), ("Atlanta", 0.25f), ("Miami", 0.20f),
		("Houston", 0.35f), ("Dallas", 0.25f), ("San Antonio", 0.12f), ("Phoenix", 0.10f), ("Albuquerque", 0.05f),
		("Denver", 0.15f), ("Salt Lake City", 0.09f), ("Billings", 0.05f),
		("Los Angeles", 13.17f), ("San Francisco", 0.55f), ("Seattle", 1.17f)
	};

	// Rockabilly / early rock: trims Albuquerque (0.10 -> 0.02) and spreads to Detroit, Chicago, Seattle.
	internal static readonly IReadOnlyList<(string city, float weight)> RockHistorical = new (string, float)[] {
		("Los Angeles", .32f), ("Memphis", .16f), ("New York", .12f), ("Chicago", .07f), ("Detroit", .06f),
		("Dallas", .06f), ("Houston", .05f), ("Philadelphia", .05f), ("Minneapolis", .04f), ("Nashville", .03f),
		("Seattle", .02f), ("Albuquerque", .02f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> SoulHistorical = new (string, float)[] {
		("Detroit", .30f), ("Chicago", .16f), ("Memphis", .16f), ("New York", .14f), ("Philadelphia", .10f),
		("New Orleans", .06f), ("Los Angeles", .04f), ("Atlanta", .04f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> TeenHistorical = new (string, float)[] {
		("New York", .48f), ("Philadelphia", .28f), ("Los Angeles", .16f), ("Chicago", .04f), ("Detroit", .04f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> FolkHistorical = new (string, float)[] {
		("New York", .50f), ("Boston", .15f), ("San Francisco", .15f), ("Los Angeles", .12f), ("Chicago", .08f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> JazzHistorical = new (string, float)[] {
		("New York", .55f), ("Los Angeles", .18f), ("Chicago", .10f), ("Newark", .07f), ("San Francisco", .06f), ("Philadelphia", .04f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> EasyListeningHistorical = new (string, float)[] {
		("New York", .46f), ("Los Angeles", .34f), ("Chicago", .08f), ("Miami", .04f), ("Boston", .04f), ("San Francisco", .04f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> ComedyHistorical = new (string, float)[] {
		("New York", .45f), ("Los Angeles", .35f), ("Chicago", .12f), ("San Francisco", .05f), ("Miami", .03f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> LatinHistorical = new (string, float)[] {
		("New York", .42f), ("San Antonio", .18f), ("Los Angeles", .18f), ("Miami", .14f), ("Houston", .08f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> PsychHistorical = new (string, float)[] {
		("San Francisco", .28f), ("Los Angeles", .28f), ("New York", .18f), ("Detroit", .08f),
		("Chicago", .06f), ("Seattle", .05f), ("Boston", .04f), ("Houston", .03f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> CaribbeanHistorical = new (string, float)[] {
		("New York", .62f), ("Miami", .20f), ("Los Angeles", .10f), ("Boston", .04f), ("Chicago", .04f)
	};

	internal static readonly IReadOnlyList<(string city, float weight)> MainstreamPopHistorical = new (string, float)[] {
		("New York", .44f), ("Los Angeles", .28f), ("Chicago", .08f), ("Philadelphia", .06f),
		("Minneapolis", .04f), ("Nashville", .04f), ("Boston", .03f), ("San Francisco", .03f)
	};

	internal static IReadOnlyList<(string city, float weight)> GeneralTable =>
		HistoricalLabelGeneration.Enabled ? GeneralHistorical : General;

	/// <summary>One draw against the cumulative table.</summary>
	internal static string Pick(IReadOnlyList<(string city, float weight)> table) => PickAt(table, GameRandom.Randf());

	internal static string PickAt(IReadOnlyList<(string city, float weight)> table, float roll) {
		float total = table.Sum(entry => entry.weight), target = roll * total, cumulative = 0f;
		foreach (var (city, weight) in table) {
			cumulative += weight;
			if (target < cumulative) return city;
		}
		return table[table.Count - 1].city;
	}

	/// <summary>Share of a table's weight in each region, through the factory's region map.</summary>
	internal static Dictionary<string, float> RegionShares(IReadOnlyList<(string city, float weight)> table, Func<string, string> region) {
		float total = table.Sum(entry => entry.weight);
		return table.GroupBy(entry => region(entry.city)).ToDictionary(g => g.Key, g => g.Sum(entry => entry.weight) / total);
	}
}
