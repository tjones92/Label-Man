using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --historical-label-gen: bundles the procedural &amp; opening record-label historical realism fixes
/// (real founding metadata, US-only opening templates, era-gated genres, BluesRoots/missing-genre archetypes,
/// runtime birth ordering with archetype-aware naming &amp; founder demographics, updated city weights,
/// archetype stat modifiers, post-1960 payola scaling, home-only procedural opening territory, and naming polish).
///
/// Off by default: zero behavior change and byte-inert RNG stream when omitted.
/// Starting cash (<see cref="LabelStartingFinances"/>) is intentionally untouched.
/// </summary>
public static class HistoricalLabelGeneration {
	public const string Switch = "--historical-label-gen";
	private static bool? enabledOverride;
	public static bool Enabled => enabledOverride ?? GameyAuditArguments.Has(Switch);
	internal static void SetForChecks(bool? value) => enabledOverride = value;

	// ---- Historical template metadata (US-only 1960 opening) ----------------------------------------------------

	private static readonly HashSet<string> DeferredTemplates = new(StringComparer.Ordinal) {
		// British labels (US market sim)
		"Parlophone", "Decca UK", "Pye", "EMI",
		// Founded after January 1960
		"Dimension", // 1962
		"Red Bird",  // 1964
		// Folded into Duke-Peacock (already seeded as Houston independent)
		"Peacock",
	};

	public static bool IsDeferredTemplate(string baseName) =>
		!string.IsNullOrEmpty(baseName) && DeferredTemplates.Contains(baseName);

	public static int? HistoricalFoundedYear(string baseName) => baseName switch {
		"Columbia" => 1888,
		"RCA Victor" => 1901,
		"Capitol" => 1942,
		"Decca" => 1934,
		"Mercury" => 1945,
		"Motown" => 1959,
		"Satellite" => 1957,
		"Atlantic" => 1947,
		"Chess" => 1950,
		"King" => 1943,
		"Sun" => 1952,
		"Imperial" => 1947,
		"Specialty" => 1946,
		"Liberty" => 1955,
		"Cameo-Parkway" => 1956,
		"Chancellor" => 1957,
		"Colpix" => 1958,
		"Dimension" => 1962,
		"Red Bird" => 1964,
		"Vee-Jay" => 1953,
		"Duke-Peacock" => 1949,
		"Excello" => 1952,
		"Ace" => 1955,
		"Fire-Fury" => 1957,
		"Starday" => 1953,
		"Hickory" => 1954,
		"Monument" => 1958,
		"Vanguard" => 1950,
		"Elektra" => 1950,
		"Folkways" => 1948,
		"Blue Note" => 1939,
		"Prestige" => 1949,
		"Riverside" => 1953,
		"Verve" => 1956,
		"Peacock" => 1949,
		"Savoy" => 1942,
		"Del-Fi" => 1958,
		"Downey" => 1960,
		"MGM" => 1946,
		"ABC-Paramount" => 1955,
		"Warner Bros." => 1958,
		"United Artists" => 1957,
		"Dot" => 1950,
		_ => null
	};

	public static string HistoricalFounderName(string baseName) => baseName switch {
		"Columbia" => "Edward D. Easton",
		"RCA Victor" => "Eldridge R. Johnson",
		"Capitol" => "Johnny Mercer",
		"Decca" => "Jack Kapp",
		"Mercury" => "Irving Green",
		"Motown" => "Berry Gordy Jr.",
		"Satellite" => "Jim Stewart",
		"Atlantic" => "Ahmet Ertegun",
		"Chess" => "Leonard Chess",
		"King" => "Syd Nathan",
		"Sun" => "Sam Phillips",
		"Imperial" => "Lew Chudd",
		"Specialty" => "Art Rupe",
		"Liberty" => "Simon Waronker",
		"Cameo-Parkway" => "Kal Mann",
		"Chancellor" => "Bob Marcucci",
		"Colpix" => "Paul Wexler",
		"Dimension" => "Don Kirshner",
		"Red Bird" => "George Goldner",
		"Vee-Jay" => "Vivian Carter",
		"Duke-Peacock" => "Don Robey",
		"Excello" => "Ernie Young",
		"Ace" => "Johnny Vincent",
		"Fire-Fury" => "Bobby Robinson",
		"Starday" => "Jack Starnes",
		"Hickory" => "Fred Rose",
		"Monument" => "Fred Foster",
		"Vanguard" => "Maynard Solomon",
		"Elektra" => "Jac Holzman",
		"Folkways" => "Moses Asch",
		"Blue Note" => "Alfred Lion",
		"Prestige" => "Bob Weinstock",
		"Riverside" => "Orrin Keepnews",
		"Verve" => "Norman Granz",
		"Peacock" => "Don Robey",
		"Savoy" => "Herman Lubinsky",
		"Del-Fi" => "Bob Keane",
		"Downey" => "Jack W. Wenzel",
		"MGM" => "Frank Walker",
		"ABC-Paramount" => "Sam Clark",
		"Warner Bros." => "James Conkling",
		"United Artists" => "Max E. Youngstein",
		"Dot" => "Randy Wood",
		_ => null
	};

	/// <summary>Clean period display name for historical templates (no random suffix mangling).</summary>
	public static string HistoricalDisplayName(string baseName) => baseName switch {
		"Columbia" => "Columbia Records",
		"RCA Victor" => "RCA Victor",
		"Capitol" => "Capitol Records",
		"Decca" => "Decca Records",
		"Mercury" => "Mercury Records",
		"Motown" => "Motown Records",
		"Satellite" => "Satellite Records",
		"Atlantic" => "Atlantic Records",
		"Chess" => "Chess Records",
		"King" => "King Records",
		"Sun" => "Sun Records",
		"Imperial" => "Imperial Records",
		"Specialty" => "Specialty Records",
		"Liberty" => "Liberty Records",
		"Cameo-Parkway" => "Cameo-Parkway Records",
		"Chancellor" => "Chancellor Records",
		"Colpix" => "Colpix Records",
		"Vee-Jay" => "Vee-Jay Records",
		"Duke-Peacock" => "Duke-Peacock Records",
		"Excello" => "Excello Records",
		"Ace" => "Ace Records",
		"Fire-Fury" => "Fire-Fury Records",
		"Starday" => "Starday Records",
		"Hickory" => "Hickory Records",
		"Monument" => "Monument Records",
		"Vanguard" => "Vanguard Records",
		"Elektra" => "Elektra Records",
		"Folkways" => "Folkways Records",
		"Blue Note" => "Blue Note Records",
		"Prestige" => "Prestige Records",
		"Riverside" => "Riverside Records",
		"Verve" => "Verve Records",
		"Savoy" => "Savoy Records",
		"Del-Fi" => "Del-Fi Records",
		"Downey" => "Downey Records",
		"MGM" => "MGM Records",
		"ABC-Paramount" => "ABC-Paramount Records",
		"Warner Bros." => "Warner Bros. Records",
		"United Artists" => "United Artists Records",
		"Dot" => "Dot Records",
		_ => baseName + " Records"
	};

	// ---- Era-gated genres ---------------------------------------------------------------------------------------

	public static bool IsGenreActiveInYear(Genre genre, int year) {
		if (!GenreCatalog.TryGet(genre, out GenreProfile profile)) return true;
		if (profile.EmergenceYear > year) return false;
		if (profile.DeathYear.HasValue && profile.DeathYear.Value < year) return false;
		return true;
	}

	private static Genre EraFallback(Genre genre, int year) => genre switch {
		Genre.Funk => Genre.RnB,
		Genre.FolkRock => Genre.Folk,
		Genre.CountryRock => Genre.Country,
		Genre.GarageRock => Genre.RockAndRoll,
		Genre.BluesRock => year >= 1960 ? Genre.Blues : Genre.RnB,
		Genre.PsychedelicRock or Genre.AcidRock or Genre.HardRock or Genre.ProtoMetal or Genre.ProgressiveRock => Genre.RockAndRoll,
		Genre.SurfRock => Genre.RockAndRoll,
		Genre.Boogaloo => Genre.LatinPop,
		Genre.BossaNova => Genre.Jazz,
		Genre.Ska or Genre.Rocksteady or Genre.Reggae => Genre.RnB,
		Genre.GirlGroup => Genre.TeenPop,
		Genre.ContemporaryFolk or Genre.SingerSongwriter => Genre.Folk,
		Genre.DooWop => Genre.RnB,
		_ => Genre.TraditionalPop
	};

	public static Genre[] FilterGenresByYear(IEnumerable<Genre> genres, int year, Genre? fallback = null) {
		var result = new List<Genre>();
		foreach (Genre raw in genres ?? Array.Empty<Genre>()) {
			Genre g = GenreMarketV2.Enabled ? GenreCatalog.MapLegacy(raw, year) : raw;
			if (IsGenreActiveInYear(g, year)) {
				if (!result.Contains(g)) result.Add(g);
			}
		}
		if (result.Count > 0) return result.ToArray();
		if (fallback.HasValue) {
			Genre fb0 = GenreMarketV2.Enabled ? GenreCatalog.MapLegacy(fallback.Value, year) : fallback.Value;
			if (IsGenreActiveInYear(fb0, year)) return new[] { fb0 };
		}
		foreach (Genre raw in genres ?? Array.Empty<Genre>()) {
			Genre fb = EraFallback(raw, year);
			if (GenreMarketV2.Enabled) fb = GenreCatalog.MapLegacy(fb, year);
			if (IsGenreActiveInYear(fb, year) && !result.Contains(fb)) { result.Add(fb); break; }
		}
		return result.Count > 0 ? result.ToArray() : new[] { Genre.TraditionalPop };
	}

	// ---- Archetype selection weights (era-shaped, no procedural CorporateGiant) ---------------------------------

	public static float ArchetypeWeight(LabelArchetype archetype, LabelTier tier, int year) => archetype switch {
		LabelArchetype.CorporateGiant => 0f,
		LabelArchetype.RegionalHustler => tier == LabelTier.Small ? 24f : tier == LabelTier.Independent ? 12f : 0f,
		LabelArchetype.SoulFactory => year < 1962 ? 8f : year < 1965 ? 16f : 22f,
		LabelArchetype.RockRebel => year < 1963 ? 12f : year < 1966 ? 20f : 14f,
		LabelArchetype.BluesRoots => year < 1964 ? 14f : year < 1967 ? 10f : 7f,
		LabelArchetype.CountrySpecialist => 14f,
		LabelArchetype.TeenHitMachine => year <= 1963 ? 15f : year <= 1965 ? 9f : 4f,
		LabelArchetype.GospelPowerhouse => 7f,
		LabelArchetype.FolkBoutique => year < 1962 ? 8f : year <= 1965 ? 14f : 9f,
		LabelArchetype.JazzPrestige => year <= 1964 ? 8f : 5f,
		LabelArchetype.EasyListeningHouse => year <= 1963 ? 6f : 7f,
		LabelArchetype.ComedyNovelty => year <= 1963 ? 3f : 2f,
		LabelArchetype.LatinSpecialist => year < 1962 ? 4f : year < 1966 ? 7f : 9f,
		LabelArchetype.PsychedelicRock => year < 1965 ? 0f : year == 1965 ? 4f : year == 1966 ? 12f : 22f,
		LabelArchetype.CaribbeanImporter => year < 1964 ? 0f : year < 1967 ? 2f : 4f,
		LabelArchetype.MainstreamPopHouse => year <= 1964 ? 12f : 10f,
		_ => 0f
	};

	/// <summary>Primary + secondary genre assignment grounded in era birth years (1960–1969).</summary>
	public static (Genre[] preferred, Genre[] secondary) GenresForArchetype(LabelArchetype archetype, int year, float roll01) {
		(Genre[] pref, Genre[] sec) = archetype switch {
			LabelArchetype.CorporateGiant => (
				new[] { Genre.TraditionalPop, Genre.EasyListening, Genre.Jazz },
				new[] { Genre.Country, Genre.Folk }),
			LabelArchetype.SoulFactory => (
				year >= 1967 && roll01 > 0.65f
					? new[] { Genre.Soul, Genre.Funk, Genre.RnB }
					: year <= 1964 && roll01 < 0.30f
						? new[] { Genre.Soul, Genre.RnB, Genre.GirlGroup }
						: new[] { Genre.Soul, Genre.RnB },
				year >= 1967 ? new[] { Genre.Gospel, Genre.Funk } : new[] { Genre.Gospel }),
			LabelArchetype.BluesRoots => (
				year >= 1966 && roll01 > 0.65f
					? new[] { Genre.Blues, Genre.BluesRock, Genre.RnB }
					: new[] { Genre.Blues, Genre.RnB },
				year >= 1966 ? new[] { Genre.Soul, Genre.Gospel, Genre.BluesRock } : new[] { Genre.Soul, Genre.Gospel }),
			LabelArchetype.RockRebel => (
				year >= 1963 && year <= 1966 && roll01 < 0.45f
					? new[] { Genre.RockAndRoll, Genre.SurfRock }
					: year >= 1963 && roll01 >= 0.45f
						? new[] { Genre.RockAndRoll, Genre.GarageRock }
						: new[] { Genre.RockAndRoll },
				year >= 1963 && year <= 1966 ? new[] { Genre.GarageRock, Genre.SurfRock }
					: year >= 1967 ? new[] { Genre.BluesRock, Genre.HardRock }
					: new[] { Genre.Country, Genre.RnB }),
			LabelArchetype.TeenHitMachine => (
				year <= 1965 && roll01 < 0.45f
					? new[] { Genre.TeenPop, Genre.GirlGroup }
					: year <= 1963
						? new[] { Genre.TeenPop, Genre.DooWop }
						: year >= 1967
							? new[] { Genre.TeenPop, Genre.Bubblegum }
							: new[] { Genre.TeenPop, Genre.RockAndRoll },
				year >= 1967 ? new[] { Genre.SunshinePop, Genre.PopRock } : new[] { Genre.RockAndRoll, Genre.TraditionalPop }),
			LabelArchetype.CountrySpecialist => (
				year >= 1968 && roll01 > 0.70f
					? new[] { Genre.Country, Genre.CountryRock }
					: new[] { Genre.Country },
				year >= 1968 ? new[] { Genre.Folk, Genre.Gospel, Genre.CountryRock } : new[] { Genre.Folk, Genre.Gospel }),
			LabelArchetype.FolkBoutique => (
				year >= 1965 && roll01 > 0.55f
					? new[] { Genre.Folk, Genre.FolkRock }
					: year >= 1967 && roll01 < 0.35f
						? new[] { Genre.SingerSongwriter, Genre.ContemporaryFolk }
						: year >= 1962 && roll01 < 0.45f
							? new[] { Genre.Folk, Genre.ContemporaryFolk }
							: new[] { Genre.Folk },
				year >= 1965 ? new[] { Genre.ContemporaryFolk, Genre.Country } : new[] { Genre.Blues, Genre.Country }),
			LabelArchetype.JazzPrestige => (
				year >= 1962 && year <= 1966 && roll01 > 0.70f
					? new[] { Genre.Jazz, Genre.BossaNova }
					: new[] { Genre.Jazz },
				new[] { Genre.Blues, Genre.EasyListening }),
			LabelArchetype.GospelPowerhouse => (
				new[] { Genre.Gospel },
				new[] { Genre.Soul, Genre.RnB }),
			LabelArchetype.EasyListeningHouse => (
				new[] { Genre.EasyListening, Genre.TraditionalPop },
				year >= 1962 && year <= 1967 ? new[] { Genre.Jazz, Genre.BossaNova } : new[] { Genre.Jazz, Genre.Classical }),
			LabelArchetype.ComedyNovelty => (
				new[] { Genre.Comedy },
				new[] { Genre.Childrens, Genre.TeenPop }),
			LabelArchetype.LatinSpecialist => (
				year >= 1966 && roll01 > 0.50f
					? new[] { Genre.LatinPop, Genre.Boogaloo }
					: year >= 1962 && year <= 1966 && roll01 > 0.60f
						? new[] { Genre.BossaNova, Genre.LatinPop }
						: roll01 < 0.35f
							? new[] { Genre.TexMex, Genre.LatinPop }
							: new[] { Genre.LatinPop },
				new[] { Genre.Jazz, Genre.RnB }),
			LabelArchetype.PsychedelicRock => (
				year >= 1967 && roll01 > 0.60f
					? new[] { Genre.HardRock, Genre.PsychedelicRock }
					: year >= 1967 && roll01 < 0.25f
						? new[] { Genre.AcidRock, Genre.PsychedelicRock }
						: year >= 1966
							? new[] { Genre.PsychedelicRock, Genre.GarageRock }
							: new[] { Genre.FolkRock, Genre.GarageRock },
				year >= 1967 ? new[] { Genre.BluesRock, Genre.FolkRock } : new[] { Genre.FolkRock, Genre.RockAndRoll }),
			LabelArchetype.CaribbeanImporter => (
				year >= 1968
					? new[] { Genre.Reggae, Genre.Rocksteady }
					: year >= 1966
						? new[] { Genre.Rocksteady, Genre.Ska }
						: new[] { Genre.Ska },
				new[] { Genre.RnB, Genre.Soul }),
			LabelArchetype.MainstreamPopHouse => (
				year >= 1967 && roll01 > 0.55f
					? new[] { Genre.PopRock, Genre.TraditionalPop, Genre.SunshinePop }
					: roll01 < 0.35f
						? new[] { Genre.TraditionalPop, Genre.EasyListening, Genre.TeenPop }
						: roll01 < 0.70f
							? new[] { Genre.TraditionalPop, Genre.RockAndRoll, Genre.Country }
							: new[] { Genre.TraditionalPop, Genre.Jazz, Genre.Folk },
				year >= 1966 ? new[] { Genre.EasyListening, Genre.Folk, Genre.Country } : new[] { Genre.EasyListening, Genre.Country, Genre.Folk }),
			LabelArchetype.RegionalHustler or _ => (
				roll01 < 0.30f ? new[] { Genre.RnB, Genre.Blues }
					: roll01 < 0.55f ? new[] { Genre.Country, Genre.RockAndRoll }
					: roll01 < 0.75f ? new[] { Genre.Soul, Genre.RnB }
					: roll01 < 0.90f ? new[] { Genre.RockAndRoll, Genre.DooWop }
					: new[] { Genre.Gospel, Genre.Blues },
				new[] { Genre.Soul, Genre.Country }),
		};
		Genre[] filteredPref = FilterGenresByYear(pref, year);
		Genre[] filteredSec = FilterGenresByYear(sec, year).Where(g => !filteredPref.Contains(g)).ToArray();
		return (filteredPref, filteredSec);
	}

	// ---- Operating profile modifiers (covers every archetype) ---------------------------------------------------

	public static void ApplyArchetypeModifiers(AILabel label, bool usesOwnedReach) {
		void AdjustReach(float delta) {
			if (usesOwnedReach) label.ownedReach += delta;
			else label.distributionStrength += delta;
		}
		switch (label.archetype) {
			case LabelArchetype.CorporateGiant:
				label.budgetLevel += .08f; label.marketingPower += .08f; AdjustReach(.08f);
				label.riskTolerance -= .12f; label.scoutingAbility -= .04f; break;
			case LabelArchetype.SoulFactory:
				label.productionQuality += .08f; label.marketingPower += .06f; label.artistLoyalty += .08f;
				label.releasesPerMonth += .18f; label.riskTolerance -= .08f; break;
			case LabelArchetype.RockRebel:
				label.riskTolerance += .14f; label.scoutingAbility += .08f; label.productionQuality -= .08f;
				label.artistLoyalty -= .08f; break;
			case LabelArchetype.TeenHitMachine:
				label.marketingPower += .10f; label.productionQuality += .07f; label.scoutingAbility += .07f;
				label.releasesPerMonth += .20f; label.artistLoyalty -= .10f; break;
			case LabelArchetype.BluesRoots:
				label.artistLoyalty += .08f; label.productionQuality += .05f; label.marketingPower -= .08f;
				label.riskTolerance -= .08f; break;
			case LabelArchetype.CountrySpecialist:
				label.artistLoyalty += .10f; AdjustReach(.08f); label.riskTolerance -= .09f;
				label.nationalReach -= .06f; break;
			case LabelArchetype.GospelPowerhouse:
				label.artistLoyalty += .12f; label.productionQuality += .07f; label.marketingPower -= .06f;
				label.riskTolerance -= .10f; break;
			case LabelArchetype.FolkBoutique:
				label.artistLoyalty += .14f; label.scoutingAbility += .08f; label.productionQuality += .04f;
				label.marketingPower -= .10f; label.budgetLevel -= .08f; label.releasesPerMonth -= .12f;
				label.riskTolerance -= .05f; break;
			case LabelArchetype.JazzPrestige:
				label.productionQuality += .14f; label.artistLoyalty += .12f; label.scoutingAbility += .08f;
				label.marketingPower -= .10f; label.releasesPerMonth -= .10f; label.riskTolerance -= .06f; break;
			case LabelArchetype.EasyListeningHouse:
				label.productionQuality += .10f; label.marketingPower += .06f; AdjustReach(.05f);
				label.riskTolerance -= .12f; label.releasesPerMonth += .08f; break;
			case LabelArchetype.ComedyNovelty:
				label.marketingPower += .06f; label.riskTolerance += .10f; label.scoutingAbility += .05f;
				label.productionQuality -= .06f; label.artistLoyalty -= .08f; label.releasesPerMonth -= .10f; break;
			case LabelArchetype.LatinSpecialist:
				label.artistLoyalty += .10f; label.scoutingAbility += .08f; label.marketingPower -= .06f;
				label.nationalReach -= .08f; label.releasesPerMonth += .06f; break;
			case LabelArchetype.PsychedelicRock:
				label.riskTolerance += .18f; label.scoutingAbility += .10f; label.productionQuality += .06f;
				label.artistLoyalty += .04f; label.marketingPower -= .04f; label.releasesPerMonth -= .10f; break;
			case LabelArchetype.CaribbeanImporter:
				label.scoutingAbility += .10f; label.artistLoyalty += .08f; label.budgetLevel -= .08f;
				label.nationalReach -= .10f; label.marketingPower -= .08f; label.releasesPerMonth += .06f; break;
			case LabelArchetype.MainstreamPopHouse:
				label.marketingPower += .06f; label.productionQuality += .05f; label.budgetLevel += .04f;
				label.riskTolerance -= .06f; label.releasesPerMonth += .10f; break;
			case LabelArchetype.RegionalHustler:
				label.budgetLevel -= .08f; AdjustReach(-.07f); label.nationalReach -= .06f;
				label.scoutingAbility += .08f; label.riskTolerance += .08f; break;
		}
	}

	// ---- Payola scaling (archetype, tier, post-1960 crackdown) --------------------------------------------------

	public static float ComputePayolaWillingness(LabelArchetype archetype, LabelTier tier, int year, float rawDraw) {
		float archetypeMult = archetype switch {
			LabelArchetype.TeenHitMachine => 1.25f,
			LabelArchetype.RegionalHustler => 1.10f,
			LabelArchetype.SoulFactory or LabelArchetype.RockRebel => 1.00f,
			LabelArchetype.ComedyNovelty => 0.85f,
			LabelArchetype.LatinSpecialist or LabelArchetype.CaribbeanImporter or LabelArchetype.BluesRoots or LabelArchetype.CountrySpecialist => 0.70f,
			LabelArchetype.EasyListeningHouse or LabelArchetype.CorporateGiant => 0.55f,
			LabelArchetype.PsychedelicRock => 0.45f,
			LabelArchetype.MainstreamPopHouse => 0.85f,
			LabelArchetype.JazzPrestige or LabelArchetype.FolkBoutique or LabelArchetype.GospelPowerhouse => 0.25f,
			_ => 0.85f
		};
		float tierMult = tier switch {
			LabelTier.Major or LabelTier.MidTier => 0.85f,
			LabelTier.Independent => 1.05f,
			LabelTier.Small => 0.90f,
			LabelTier.Boutique => 0.50f,
			_ => 1.00f
		};
		float eraMult = year <= 1960 ? 1.00f : year <= 1962 ? 0.55f : 0.40f;
		return Math.Clamp(rawDraw * archetypeMult * tierMult * eraMult, 0.01f, 0.95f);
	}

	// ---- Founder gender & ethnicity weighting -------------------------------------------------------------------

	public static (bool isMale, string ethnicity) RollFounderDemographics(LabelArchetype archetype, float femaleRoll, float ethnicityRoll) {
		float femaleChance = archetype switch {
			LabelArchetype.TeenHitMachine => 0.20f,
			LabelArchetype.GospelPowerhouse => 0.18f,
			LabelArchetype.SoulFactory or LabelArchetype.BluesRoots or LabelArchetype.FolkBoutique => 0.15f,
			LabelArchetype.CountrySpecialist or LabelArchetype.EasyListeningHouse or LabelArchetype.LatinSpecialist => 0.10f,
			LabelArchetype.MainstreamPopHouse => 0.12f,
			LabelArchetype.RockRebel or LabelArchetype.CaribbeanImporter => 0.06f,
			_ => 0.08f
		};
		bool isMale = femaleRoll >= femaleChance;
		string ethnicity = archetype switch {
			LabelArchetype.SoulFactory => PickEth(ethnicityRoll, ("black", .45f), ("jewish", .25f), ("italian", .10f), ("white", .20f)),
			LabelArchetype.GospelPowerhouse => PickEth(ethnicityRoll, ("black", .65f), ("jewish", .15f), ("white", .20f)),
			LabelArchetype.BluesRoots => PickEth(ethnicityRoll, ("black", .35f), ("jewish", .30f), ("italian", .10f), ("white", .25f)),
			LabelArchetype.JazzPrestige => PickEth(ethnicityRoll, ("black", .15f), ("jewish", .45f), ("italian", .10f), ("white", .30f)),
			LabelArchetype.TeenHitMachine => PickEth(ethnicityRoll, ("black", .05f), ("jewish", .45f), ("italian", .25f), ("white", .25f)),
			LabelArchetype.FolkBoutique => PickEth(ethnicityRoll, ("black", .05f), ("jewish", .40f), ("italian", .05f), ("white", .50f)),
			LabelArchetype.CountrySpecialist => PickEth(ethnicityRoll, ("black", .02f), ("jewish", .05f), ("hispanic", .02f), ("white", .91f)),
			LabelArchetype.LatinSpecialist => PickEth(ethnicityRoll, ("hispanic", .65f), ("jewish", .15f), ("italian", .10f), ("white", .10f)),
			LabelArchetype.CaribbeanImporter => PickEth(ethnicityRoll, ("black", .55f), ("jewish", .20f), ("hispanic", .10f), ("white", .15f)),
			LabelArchetype.EasyListeningHouse => PickEth(ethnicityRoll, ("black", .02f), ("jewish", .35f), ("italian", .15f), ("white", .48f)),
			LabelArchetype.ComedyNovelty => PickEth(ethnicityRoll, ("black", .10f), ("jewish", .40f), ("italian", .10f), ("white", .40f)),
			LabelArchetype.PsychedelicRock => PickEth(ethnicityRoll, ("black", .05f), ("jewish", .25f), ("italian", .10f), ("white", .60f)),
			LabelArchetype.RockRebel => PickEth(ethnicityRoll, ("black", .05f), ("jewish", .20f), ("italian", .15f), ("white", .60f)),
			LabelArchetype.MainstreamPopHouse => PickEth(ethnicityRoll, ("black", .10f), ("jewish", .35f), ("italian", .20f), ("white", .35f)),
			_ => PickEth(ethnicityRoll, ("black", .25f), ("jewish", .20f), ("italian", .10f), ("hispanic", .10f), ("white", .35f)),
		};
		return (isMale, ethnicity);
	}

	private static string PickEth(float roll, params (string tag, float weight)[] weights) {
		float total = weights.Sum(w => w.weight);
		float target = Math.Clamp(roll, 0f, 0.999999f) * total;
		float acc = 0f;
		foreach (var (tag, weight) in weights) {
			acc += weight;
			if (target < acc) return tag;
		}
		return weights[^1].tag;
	}

	/// <summary>Runtime founding tier split under --historical-label-gen: mostly Small, plus Boutique and Independent.</summary>
	public static LabelTier SelectRuntimeTier(float roll) =>
		roll < 0.50f ? LabelTier.Small
		: roll < 0.65f ? LabelTier.Boutique
		: LabelTier.Independent;
}
