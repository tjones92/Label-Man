using System.Collections.Generic;
using System.Linq;
using Godot;

// Changed from MonoBehaviour to a plain C# class
public class LabelGenerator {
	private HashSet<string> usedNames = new HashSet<string>();
	internal List<string> CaptureUsedNames() => usedNames.OrderBy(name => name, System.StringComparer.Ordinal).ToList();
	internal void RestoreUsedNames(IEnumerable<string> names) {
		if (names == null) return; // Older experimental checkpoints have no generator state.
		usedNames = new HashSet<string>(names, System.StringComparer.Ordinal);
	}
	
	private readonly string[] prefixes = { 
		"Blue", "Red", "Gold", "Golden", "Silver", "Black", "White", "Royal", "King", "Crown", "Star", "Sun", "Moon", "Atomic", "Velvet", "Iron", 
		"Diamond", "Top", "Imperial", "Majestic", "Global", "United", "Mod", "Groove", "Soul", "Ace", "Duke", "Capitol", "Liberty", "Jubilee",
		"Fury", "Fire", "Thunder", "Swan", "Peacock", "Roulette", "Cameo", "Parkway", "Chancellor", "Laurie", "Scepter", "Wand", "Cadence",
		"Era", "Dot", "Reprise", "Colpix", "Ember", "Herald", "Hull", "Amy", "Bell", "Bang", "Shout", "Impact", "Minit", "Instant"
	};
	private readonly string[] nouns = { 
		"Tone", "Note", "Sound", "Voice", "Beat", "Rhythm", "Disc", "Record", "Audio", "Wave", "Vibe", "Soul", "Star", "City", "World", "Spot", 
		"Track", "Hit", "Tune", "Chord", "Gate", "Bridge", "Tower", "Hill", "Park", "Side", "Way", "Art", "Craft", "Master", "Time", "Phonic"
	};
	private readonly string[] suffixes = { 
		"Records", "Recording Co.", "Recordings", "Sounds", "Music", "International", "Disc", "Studios", "Productions", "Entertainment",
		"Artists", "Inc.", "Label", "Music Corp."
	};
	private readonly string[] cities = {
		"New York", "Los Angeles", "Detroit", "Chicago", "Memphis", "Philadelphia", "Nashville", "New Orleans", "Cincinnati", "Houston",
		"Atlanta", "Cleveland", "St. Louis", "Miami", "San Francisco", "Boston", "Baltimore", "Pittsburgh", "Seattle"
	};
	private readonly string[] founderFirstNames = {
		"Jerry", "Phil", "Berry", "Sam", "Leonard", "Ahmet", "Syd", "Don", "Art", "Bob", "Jim", "Ray", "Lou", "Hy", "Morris", "George", "Henry",
		"Johnny", "Eddie", "Willie", "Florence", "Estelle"
	};
	private readonly string[] founderLastNames = {
		"Wexler", "Gordy", "Phillips", "Chess", "Ertegun", "Nathan", "Kirshner", "Spector", "Rupe", "Roboy", "Greene", "King", "Brown", "Davis",
		"Clark", "Stone", "Williams", "Jackson", "Robinson", "Ross", "Wilson", "Martin"
	};

	/// <summary>
	/// A runtime-founded label's name, city, regions and opening finances. With the artist population lifecycle
	/// on (every current run), <see cref="RuntimeLabelProfileFactory"/> then assigns the archetype, genres,
	/// operating profile, founding year and track record from its own stable PRNG, so drawing them here was
	/// overwritten on every birth. <paramref name="legacyIdentity"/> keeps those draws, in their original order,
	/// for the lifecycle-off compatibility path only, which has no other source for them.
	/// </summary>
	public AILabel GenerateSingleLabel(MarketRegion[] regions, int year, LabelTier tier, bool legacyIdentity) {
		var label = new AILabel();
		// The legacy prefix/suffix name still draws first, from GameRandom, exactly as before: it seeds the
		// label id and its draws sit in the global stream. It is no longer the DISPLAY name -- its pools hold
		// real labels (Capitol, Liberty, Cameo, Dot...) and fall back to "Star 47" when exhausted.
		string legacyName = GenerateUniqueName();
		label.labelName = legacyName;
		label.labelId = "gen_" + legacyName.Replace(" ", "").ToLowerInvariant() + "_" + (int)GameRandom.RandRange(1000, 9999);
		label.founderName = GenerateFounderName();
		// --label-city-weights: births draw from the sourced general table (one draw, as before); the archetype is
		// assigned afterwards by RuntimeLabelProfileFactory, so a birth's city stays independent of its genre.
		label.headquartersCity = (LabelCityWeights.Enabled || HistoricalLabelGeneration.Enabled) ? LabelCityWeights.Pick(LabelCityWeights.GeneralTable)
			: cities[(int)GameRandom.RandRange(0, cities.Length - 1)];
		// Under --historical-label-gen with lifecycle on, RuntimeLabelProfileFactory assigns city, founder and
		// display name AFTER choosing the archetype and genres so all three match the label's real identity.
		if (!HistoricalLabelGeneration.Enabled || legacyIdentity) ApplyGeneratedIdentity(label, year);
		if (legacyIdentity) label.foundedYear = (int)GameRandom.RandRange(year - 5, year);
		label.isHistorical = false;
		label.tier = tier;
		label.status = GameRandom.Randf() > 0.3f ? LabelStatus.Stable : LabelStatus.Rising;
		if (legacyIdentity) {
			label.archetype = GenerateArchetype(year, tier);
			AssignGenresFromArchetype(label);
		}
		AssignRegions(label, regions, tier);
		InitializeFinancials(label, tier);

		if (legacyIdentity) {
			int yearsActive = Mathf.Max(1, year - label.foundedYear);
			label.monthsActive = yearsActive * 12;
			InitializeTrackRecord(label, tier, yearsActive);
		}

		usedNames.Add(legacyName);
		return label;
	}

	/// <summary>
	/// Display identity from the naming engine (its own act and label streams, never GameRandom): a
	/// founder with a period-plausible name, and a label name in the founder's voice -- often simply
	/// "{Founder} Records", the commonest real pattern -- that can never repeat a label already in the
	/// world or a real company's name (Data/Naming/reserved.json).
	/// </summary>
	private static void ApplyGeneratedIdentity(AILabel label, int year) {
		var namer = NameGenerator.Instance;
		if (namer == null || !namer.IsReady()) return;
		var (first, last) = namer.GenerateWorkerName("founder", DistanceModel.GetCityByName(label.headquartersCity)?.cityId, female: false);
		label.founderName = $"{first} {last}";
		var existing = CompetitorManager.Instance?.GetAllLabels();
		if (existing != null) namer.ReserveLabelNames(existing.Select(l => l.labelName));
		label.labelName = namer.GenerateLabelName(LabelArchetype.RegionalHustler, last, label.headquartersCity, year);
	}
	
	private string GenerateUniqueName() {
		for (int attempts = 0; attempts < 100; attempts++) {
			string name = GenerateName();
			if (!usedNames.Contains(name)) return name;
		}
		string stem = GenerateName();
		int suffix = GameRandom.RandRange(1, 100);
		while (usedNames.Contains($"{stem} {suffix}")) suffix++;
		return $"{stem} {suffix}";
	}
	
	private string GenerateName() {
		int pattern = (int)GameRandom.RandRange(0, 6);
		return pattern switch {
			0 => $"{GetRandom(prefixes)} {GetRandom(nouns)}",
			1 => $"{GetRandom(prefixes)} {GetRandom(suffixes)}",
			2 => $"{GetRandom(prefixes)}",
			3 => $"{GetRandom(nouns)} {GetRandom(suffixes)}",
			4 => $"{GetRandom(cities).Split(' ')[0]} {GetRandom(suffixes)}",
			5 => $"{GetRandom(prefixes)}-{GetRandom(prefixes)}",
			_ => GetRandom(prefixes)
		};
	}
	
	private string GenerateFounderName() => $"{GetRandom(founderFirstNames)} {GetRandom(founderLastNames)}";
	
	private LabelArchetype GenerateArchetype(int year, LabelTier tier) {
		var weights = new Dictionary<LabelArchetype, float>();
		weights[LabelArchetype.SoulFactory] = year >= 1962 ? 20f : 10f;
		weights[LabelArchetype.RockRebel] = year >= 1964 ? 25f : 15f;
		weights[LabelArchetype.CorporateGiant] = tier == LabelTier.Major ? 30f : 5f;
		weights[LabelArchetype.CountrySpecialist] = 15f;
		weights[LabelArchetype.BluesRoots] = year < 1965 ? 15f : 8f;
		weights[LabelArchetype.FolkBoutique] = (year >= 1963 && year <= 1966) ? 20f : 10f;
		weights[LabelArchetype.TeenHitMachine] = 15f;
		weights[LabelArchetype.JazzPrestige] = 10f;
		weights[LabelArchetype.GospelPowerhouse] = 8f;
		weights[LabelArchetype.RegionalHustler] = tier == LabelTier.Small ? 25f : 10f;
		
		float total = weights.Values.Sum();
		float roll = GameRandom.Randf() * total;
		float cumulative = 0f;
		foreach (var kvp in weights) {
			cumulative += kvp.Value;
			if (roll <= cumulative) return kvp.Key;
		}
		return LabelArchetype.RegionalHustler;
	}
	
	private void AssignGenresFromArchetype(AILabel label) {
		switch (label.archetype) {
			case LabelArchetype.SoulFactory:
				label.preferredGenres = new Genre[] { Genre.Soul, Genre.RnB };
				label.secondaryGenres = new Genre[] { Genre.Gospel };
				break;
			case LabelArchetype.RockRebel:
				label.preferredGenres = new Genre[] { Genre.RockAndRoll, Genre.GarageRock };
				label.secondaryGenres = GameRandom.Randf() > 0.5f ? new Genre[] { Genre.SurfRock } : new Genre[0];
				break;
			case LabelArchetype.CorporateGiant:
				label.preferredGenres = new Genre[] { Genre.TraditionalPop, Genre.EasyListening };
				label.secondaryGenres = new Genre[] { Genre.Jazz };
				break;
			case LabelArchetype.CountrySpecialist:
				label.preferredGenres = new Genre[] { Genre.Country };
				label.secondaryGenres = new Genre[] { Genre.Folk, Genre.Gospel };
				break;
			case LabelArchetype.BluesRoots:
				label.preferredGenres = new Genre[] { Genre.RnB, Genre.RockAndRoll };
				break;
			case LabelArchetype.FolkBoutique:
				label.preferredGenres = new Genre[] { Genre.Folk };
				label.secondaryGenres = new Genre[] { Genre.Country };
				break;
			case LabelArchetype.TeenHitMachine:
				label.preferredGenres = new Genre[] { Genre.TeenPop, Genre.RockAndRoll };
				break;
			case LabelArchetype.JazzPrestige:
				label.preferredGenres = new Genre[] { Genre.Jazz };
				label.secondaryGenres = new Genre[] { Genre.EasyListening };
				break;
			case LabelArchetype.GospelPowerhouse:
				label.preferredGenres = new Genre[] { Genre.Gospel };
				label.secondaryGenres = new Genre[] { Genre.Soul };
				break;
			case LabelArchetype.RegionalHustler:
				var allGenres = GenreDomains.Current;
				if (allGenres.Count < 2) {
					label.preferredGenres = allGenres.ToArray();
					break;
				}
				int first = (int)GameRandom.RandRange(0, allGenres.Count - 1);
				int second = (int)GameRandom.RandRange(0, allGenres.Count - 2);
				if (second >= first) second++;
				label.preferredGenres = new[] { allGenres[first], allGenres[second] };
				break;
		}
	}
	
	private void AssignRegions(AILabel label, MarketRegion[] regions, LabelTier tier) {
		if (regions == null || regions.Length == 0) return;  // .Count → .Length
		
		var homeRegion = regions.FirstOrDefault(r => r.majorCities != null && r.majorCities.Contains(label.headquartersCity));
		
		if (homeRegion != null) label.strongRegions = new string[] { homeRegion.regionId };
		else label.strongRegions = new string[] { regions[(int)GameRandom.RandRange(0, regions.Length - 1)].regionId };  // .Count → .Length
		
		int extraRegions = tier switch {
			LabelTier.Major => (int)GameRandom.RandRange(4, regions.Length),
			LabelTier.MidTier => (int)GameRandom.RandRange(2, 4),
			LabelTier.Independent => HistoricalLabelGeneration.Enabled ? (int)GameRandom.RandRange(0, 1) : (int)GameRandom.RandRange(1, 3),
			_ => 0
		};
		
		var availableRegions = regions.Where(r => !label.strongRegions.Contains(r.regionId)).OrderBy(_ => GameRandom.Randf()).Take(extraRegions);
		var distList = new List<string>();
		var strongList = label.strongRegions.ToList();
		
		foreach (var region in availableRegions) {
			if (HistoricalLabelGeneration.Enabled || GameRandom.Randf() > 0.3f) distList.Add(region.regionId);
			else strongList.Add(region.regionId);
		}
		
		label.strongRegions = strongList.ToArray();
		label.distributionRegions = distList.ToArray();
	}
	
	// Births are only ever Small or Independent (plus Boutique under --historical-label-gen). Opening cash
	// comes from the table the 1960 world uses, so the two cannot drift apart again.
	private void InitializeFinancials(AILabel label, LabelTier tier) {
		bool allowed = tier is LabelTier.Small or LabelTier.Independent || (HistoricalLabelGeneration.Enabled && tier == LabelTier.Boutique);
		if (!allowed)
			throw new System.InvalidOperationException($"Runtime-founded labels begin at Small, Boutique or Independent tier, not {tier}.");
		(float minRep, float maxRep, float minShare, float maxShare) = tier switch {
			LabelTier.Small => (0.05f, 0.25f, 0.001f, 0.005f),
			LabelTier.Boutique => (0.10f, 0.30f, 0.002f, 0.008f),
			_ => (0.2f, 0.5f, 0.005f, 0.02f)
		};
		label.cashReserves = LabelStartingFinances.DrawCash(tier);
		label.reputation = (float)GameRandom.RandRange(minRep, maxRep);
		label.marketShare = (float)GameRandom.RandRange(minShare, maxShare);
		label.debtLevel = tier == LabelTier.Small ? (float)GameRandom.RandRange(0f, 50f) : 0f;
	}
	
	private void InitializeTrackRecord(AILabel label, LabelTier tier, int yearsActive) {
		int baseReleases = tier switch {
			LabelTier.Major => 40, LabelTier.MidTier => 20, LabelTier.Independent => 10, LabelTier.Small => 4, _ => 6
		};
		label.totalReleases = baseReleases * yearsActive;
		float hitRate = (label.productionQuality + label.scoutingAbility + label.marketingPower) / 3f;
		hitRate *= tier switch {
			LabelTier.Major => 0.15f, LabelTier.MidTier => 0.1f, LabelTier.Independent => 0.05f, LabelTier.Small => 0.02f, _ => 0.03f
		};
		label.top40Hits = Mathf.RoundToInt(label.totalReleases * hitRate);
		label.numberOneHits = Mathf.RoundToInt(label.top40Hits * 0.1f * label.marketingPower);
	}
	
	private string GetRandom(string[] list) => list[(int)GameRandom.RandRange(0, list.Length - 1)];
}
