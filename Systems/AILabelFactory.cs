using System.Collections.Generic;
using System.Linq;
using Godot;

public static class AILabelFactory {
	private static readonly LabelTemplate[] majorTemplates = {
		new LabelTemplate("Columbia", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.Jazz, Genre.Folk }),
		new LabelTemplate("RCA Victor", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.Country, Genre.RockAndRoll }),
		new LabelTemplate("Capitol", "Los Angeles", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.Jazz, Genre.Country }),
		new LabelTemplate("Decca", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.Country, Genre.Jazz }),
		new LabelTemplate("Mercury", "Chicago", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.RnB, Genre.Country }),
	};
	
	// 1960 tiers, not mid-decade ones. Atlantic, Chess and King were already
	// national independents in 1960. Motown was months old with no national hit,
	// and Stax was still Satellite, a Memphis storefront operation (renamed Stax in 1961), so it trades
	// under Satellite here -- both must earn
	// MidTier through the promotion ladder rather than start there.
	private static readonly LabelTemplate[] soulFactoryTemplates = {
		new LabelTemplate("Motown", "Detroit", LabelArchetype.SoulFactory, new[] { Genre.Soul, Genre.RnB, Genre.GirlGroup }, LabelTier.Independent),
		new LabelTemplate("Satellite", "Memphis", LabelArchetype.BluesRoots, new[] { Genre.Soul, Genre.RnB, Genre.Gospel }, LabelTier.Independent),
		new LabelTemplate("Atlantic", "New York", LabelArchetype.BluesRoots, new[] { Genre.RnB, Genre.Soul, Genre.Jazz }),
		new LabelTemplate("Chess", "Chicago", LabelArchetype.BluesRoots, new[] { Genre.RnB, Genre.Soul }),
		new LabelTemplate("King", "Cincinnati", LabelArchetype.BluesRoots, new[] { Genre.RnB, Genre.Soul, Genre.Funk }),
	};
	
	private static readonly LabelTemplate[] rockRebelTemplates = {
		new LabelTemplate("Sun", "Memphis", LabelArchetype.RockRebel, new[] { Genre.RockAndRoll, Genre.Country }),
		new LabelTemplate("Imperial", "Los Angeles", LabelArchetype.RockRebel, new[] { Genre.RnB, Genre.RockAndRoll }),
		new LabelTemplate("Specialty", "Los Angeles", LabelArchetype.RockRebel, new[] { Genre.RnB, Genre.Gospel, Genre.RockAndRoll }),
		new LabelTemplate("Liberty", "Los Angeles", LabelArchetype.RockRebel, new[] { Genre.RockAndRoll, Genre.TeenPop }),
	};
	
	// Cameo-Parkway was a substantial Philadelphia independent by 1960. The rest were
	// small New York/Philadelphia operations, and Dimension (1962) and Red Bird (1964)
	// did not exist yet at all -- see the activation-chronology item in the handoff.
	private static readonly LabelTemplate[] teenHitMachineTemplates = {
		new LabelTemplate("Cameo-Parkway", "Philadelphia", LabelArchetype.TeenHitMachine, new[] { Genre.TeenPop, Genre.DooWop, Genre.RockAndRoll }),
		new LabelTemplate("Chancellor", "Philadelphia", LabelArchetype.TeenHitMachine, new[] { Genre.TeenPop, Genre.DooWop }, LabelTier.Independent),
		new LabelTemplate("Colpix", "New York", LabelArchetype.TeenHitMachine, new[] { Genre.TeenPop, Genre.GirlGroup }, LabelTier.Independent),
		new LabelTemplate("Dimension", "New York", LabelArchetype.TeenHitMachine, new[] { Genre.GirlGroup, Genre.TeenPop, Genre.Soul }, LabelTier.Independent),
		new LabelTemplate("Red Bird", "New York", LabelArchetype.TeenHitMachine, new[] { Genre.GirlGroup, Genre.TeenPop }, LabelTier.Independent),
	};
	
	private static readonly LabelTemplate[] indieTemplates = {
		new LabelTemplate("Vee-Jay", "Chicago", LabelArchetype.RegionalHustler, new[] { Genre.RnB, Genre.Soul, Genre.DooWop }),
		new LabelTemplate("Duke-Peacock", "Houston", LabelArchetype.RegionalHustler, new[] { Genre.RnB, Genre.Gospel }),
		new LabelTemplate("Excello", "Nashville", LabelArchetype.RegionalHustler, new[] { Genre.RnB }),
		new LabelTemplate("Ace", "Jackson", LabelArchetype.RegionalHustler, new[] { Genre.RnB }),
		new LabelTemplate("Fire-Fury", "New York", LabelArchetype.RegionalHustler, new[] { Genre.RnB, Genre.DooWop }),
	};
	
	// EMI and Decca UK were corporate majors with full value-chain control; Parlophone
	// was an EMI imprint and Pye an independently distributed operation. The
	// parent/imprint ontology problem is tracked separately in the handoff.
	// --historical-majors also drops them: the London templates are legacy and never part of the 1960 US game.
	private static bool DefersBritish => BritishLabelDeferral.Enabled || HistoricalMajors.Enabled || HistoricalLabelGeneration.Enabled;
	internal static int DeferredBritishCount => DefersBritish ? britishTemplates.Length : 0;
	internal static int DeferredHistoricalCount => DeferredBritishCount + (HistoricalLabelGeneration.Enabled ? 3 : 0); // Dimension, Red Bird, duplicate Peacock
	private static readonly LabelTemplate[] britishTemplates = {
		new LabelTemplate("Parlophone", "London", LabelArchetype.CorporateGiant, new[] { Genre.BritishInvasion, Genre.RockAndRoll }),
		new LabelTemplate("Decca UK", "London", LabelArchetype.CorporateGiant, new[] { Genre.BritishInvasion, Genre.RockAndRoll }, LabelTier.Major),
		new LabelTemplate("Pye", "London", LabelArchetype.CorporateGiant, new[] { Genre.BritishInvasion, Genre.TraditionalPop }),
		new LabelTemplate("EMI", "London", LabelArchetype.CorporateGiant, new[] { Genre.BritishInvasion, Genre.TraditionalPop }, LabelTier.Major),
	};
	
	private static readonly LabelTemplate[] countryTemplates = {
		new LabelTemplate("Starday", "Nashville", LabelArchetype.CountrySpecialist, new[] { Genre.Country }),
		new LabelTemplate("Hickory", "Nashville", LabelArchetype.CountrySpecialist, new[] { Genre.Country }),
		new LabelTemplate("Monument", "Nashville", LabelArchetype.CountrySpecialist, new[] { Genre.Country, Genre.RockAndRoll }),
	};
	
	private static readonly LabelTemplate[] folkTemplates = {
		new LabelTemplate("Vanguard", "New York", LabelArchetype.FolkBoutique, new[] { Genre.Folk, Genre.FolkRock }),
		new LabelTemplate("Elektra", "New York", LabelArchetype.FolkBoutique, new[] { Genre.Folk, Genre.FolkRock }),
		new LabelTemplate("Folkways", "New York", LabelArchetype.FolkBoutique, new[] { Genre.Folk }),
	};
	
	private static readonly LabelTemplate[] jazzTemplates = {
		new LabelTemplate("Blue Note", "New York", LabelArchetype.JazzPrestige, new[] { Genre.Jazz }),
		new LabelTemplate("Prestige", "New York", LabelArchetype.JazzPrestige, new[] { Genre.Jazz }),
		new LabelTemplate("Riverside", "New York", LabelArchetype.JazzPrestige, new[] { Genre.Jazz }),
		new LabelTemplate("Verve", "Los Angeles", LabelArchetype.JazzPrestige, new[] { Genre.Jazz, Genre.TraditionalPop }),
	};
	
	private static readonly LabelTemplate[] gospelTemplates = {
		new LabelTemplate("Peacock", "Houston", LabelArchetype.GospelPowerhouse, new[] { Genre.Gospel }),
		new LabelTemplate("Savoy", "Newark", LabelArchetype.GospelPowerhouse, new[] { Genre.Gospel, Genre.Jazz }),
	};
	
	private static readonly LabelTemplate[] surfGarageTemplates = {
		new LabelTemplate("Del-Fi", "Los Angeles", LabelArchetype.RockRebel, new[] { Genre.SurfRock, Genre.RockAndRoll }),
		new LabelTemplate("Downey", "Los Angeles", LabelArchetype.RockRebel, new[] { Genre.SurfRock, Genre.GarageRock }),
	};
	
	// §17l probe, read only with --seed-head-templates (HeadScaleTemplates). The 1960 second rank by operating label
	// was MGM (rank 3, 40 Top 10 slots), Warner Bros. (23), ABC-Paramount (23) and Cameo-Parkway (28 with Parkway);
	// Liberty followed with 42 in 1961. MGM and Warner Bros. were film-studio labels, ABC-Paramount the broadcaster's,
	// all self-distributed. They are appended after every other template so label_0001-0042 keep their ids.
	private static readonly LabelTemplate[] headScaleTemplates = {
		new LabelTemplate("MGM", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.TeenPop, Genre.RockAndRoll }, LabelTier.MidTier) { headScale = true },
		new LabelTemplate("ABC-Paramount", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TeenPop, Genre.RnB, Genre.TraditionalPop }, LabelTier.MidTier) { headScale = true },
		// Lost at least $3 million in 1958-60 before the Everly Brothers and Bob Newhart, so it opens at the bottom of the band.
		new LabelTemplate("Warner Bros.", "Los Angeles", LabelArchetype.CorporateGiant, new[] { Genre.RockAndRoll, Genre.TeenPop, Genre.Comedy, Genre.TraditionalPop }, LabelTier.MidTier) { headScale = true, lowCash = true },
	};

	// Replace the default template of the same name with the switch on. Liberty was a teen-pop house (Bobby Vee,
	// the Chipmunks, Snuff Garrett) rather than a rockabilly rebel, but its 1960 was 7 Top 10 slots and its head
	// year (42) was 1961; seeded at head scale it ran to 53-63 slots and promoted to Major in every §17r seed, so,
	// like Vee-Jay, it opens as a standard MidTier (§17s). Vee-Jay was a national R&B label in 1960 with 3 Top 10
	// slots; its head years came from a 1962 signing. Both must earn the rest.
	private static readonly Dictionary<string, LabelTemplate> headScaleUpgrades = new() {
		["Cameo-Parkway"] = new LabelTemplate("Cameo-Parkway", "Philadelphia", LabelArchetype.TeenHitMachine, new[] { Genre.TeenPop, Genre.DooWop, Genre.RockAndRoll }, LabelTier.MidTier) { headScale = true },
		["Liberty"] = new LabelTemplate("Liberty", "Los Angeles", LabelArchetype.TeenHitMachine, new[] { Genre.TeenPop, Genre.RockAndRoll, Genre.EasyListening }, LabelTier.MidTier),
		["Vee-Jay"] = new LabelTemplate("Vee-Jay", "Chicago", LabelArchetype.RegionalHustler, new[] { Genre.RnB, Genre.Soul, Genre.DooWop }, LabelTier.MidTier),
	};

	// --studio-parent-labels (StudioParentLabels, FilmBroadcastLabelResearch.md): the film and broadcast parents' labels,
	// seeded at the STANDARD MidTier envelope -- history's studio labels sold through independent distributors and had no
	// Big-5 launch machinery (the head envelope's failure, §17m). Their parents supply money, not access.
	// MGM: Connie Francis, Conway Twitty, the Hank Williams catalogue. ABC-Paramount: Paul Anka, Lloyd Price, Ray Charles.
	// Warner: the Everly Brothers, contract players and Newhart. UA: soundtracks, easy listening, early Motown placements.
	// Dot (Paramount Pictures from 1957): Pat Boone, Billy Vaughn, Lawrence Welk. Appended after every other template.
	private static readonly LabelTemplate[] studioParentTemplates = {
		new LabelTemplate("MGM", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.TeenPop, Genre.Country }, LabelTier.MidTier),
		new LabelTemplate("ABC-Paramount", "New York", LabelArchetype.CorporateGiant, new[] { Genre.TeenPop, Genre.RnB, Genre.TraditionalPop }, LabelTier.MidTier),
		new LabelTemplate("Warner Bros.", "Los Angeles", LabelArchetype.CorporateGiant, new[] { Genre.TeenPop, Genre.RockAndRoll, Genre.Comedy, Genre.TraditionalPop }, LabelTier.MidTier),
		new LabelTemplate("United Artists", "New York", LabelArchetype.CorporateGiant, new[] { Genre.EasyListening, Genre.RnB, Genre.TeenPop }, LabelTier.MidTier),
		new LabelTemplate("Dot", "Los Angeles", LabelArchetype.CorporateGiant, new[] { Genre.TraditionalPop, Genre.EasyListening, Genre.TeenPop }, LabelTier.MidTier),
	};

	private static readonly string[] northeastCities = { "New York", "Philadelphia", "Newark", "Boston", "Pittsburgh", "Baltimore", "Washington D.C." };
	private static readonly string[] greatLakesCities = { "Chicago", "Detroit", "Cleveland", "Cincinnati", "Indianapolis", "Milwaukee" };
	private static readonly string[] greatPlainsCities = { "Minneapolis", "St. Louis", "Kansas City", "Omaha" };
	private static readonly string[] southernCities = { "Memphis", "Nashville", "New Orleans", "Atlanta", "Houston", "Dallas", "Miami", "San Antonio", "Phoenix", "Albuquerque" };
	private static readonly string[] deepSouthCities = { "Memphis", "Nashville", "New Orleans", "Atlanta", "Jackson", "Miami" };
	private static readonly string[] southwestCities = { "Houston", "Dallas", "San Antonio", "Phoenix", "Albuquerque" };
	private static readonly string[] rockiesCities = { "Denver", "Salt Lake City", "Billings" };
	private static readonly string[] westCoastCities = { "Los Angeles", "San Francisco", "Oakland", "Seattle", "Hollywood", "Pasadena" };
	
	public static List<AILabel> GenerateAllLabels(int targetCount = 50) {
		var labels = new List<AILabel>();
		int idCounter = 0;
		
		foreach (var template in majorTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Major, ref idCounter));
		foreach (var template in soulFactoryTemplates) labels.Add(CreateFromTemplate(template, LabelTier.MidTier, ref idCounter));
		foreach (var template in rockRebelTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Independent, ref idCounter));
		foreach (var template in teenHitMachineTemplates) labels.Add(CreateFromTemplate(template, LabelTier.MidTier, ref idCounter));
		foreach (var template in indieTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Independent, ref idCounter));
		foreach (var template in britishTemplates) labels.Add(CreateFromTemplate(template, LabelTier.MidTier, ref idCounter));
		// Deferred London labels are still drawn, then dropped, so every other label keeps its id and traits.
		List<AILabel> deferredBritish = DefersBritish ? labels.Skip(labels.Count - britishTemplates.Length).ToList() : null;
		foreach (var template in countryTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Independent, ref idCounter));
		foreach (var template in folkTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Boutique, ref idCounter));
		foreach (var template in jazzTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Boutique, ref idCounter));
		foreach (var template in gospelTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Independent, ref idCounter));
		foreach (var template in surfGarageTemplates) labels.Add(CreateFromTemplate(template, LabelTier.Small, ref idCounter));
		if (HeadScaleTemplates.Enabled) {
			foreach (var template in headScaleTemplates) labels.Add(CreateFromTemplate(template, LabelTier.MidTier, ref idCounter));
			foreach (var label in labels.Where(l => l.isHistorical && IsHeadScaleProbeTemplate(l.labelName)))
				GD.Print($"HEAD_SCALE_TEMPLATE id={label.labelId} name={label.labelName} tier={label.tier} archetype={label.archetype} " +
					$"impact={ChartSimulator.GetCampaignImpact(label):F3} reach={label.nationalReach:F3} distribution={label.distributionStrength:F3} " +
					$"releasesPerMonth={label.releasesPerMonth:F2} maxRoster={label.maxRosterSize} regions={label.distributionRegions.Length} cash={label.cashReserves:F0}");
		} else if (HeadScaleTemplates.UpgradesEnabled) {
			foreach (var label in labels.Where(l => l.isHistorical && IsHeadScaleUpgradeTemplate(l.labelName)))
				GD.Print($"HEAD_SCALE_UPGRADE id={label.labelId} name={label.labelName} tier={label.tier} archetype={label.archetype} " +
					$"impact={ChartSimulator.GetCampaignImpact(label):F3} reach={label.nationalReach:F3} distribution={label.distributionStrength:F3} " +
					$"releasesPerMonth={label.releasesPerMonth:F2} maxRoster={label.maxRosterSize} regions={label.distributionRegions.Length} cash={label.cashReserves:F0}");
		}

		if (StudioParentLabels.SeedsTemplates) {
			foreach (var template in studioParentTemplates) labels.Add(CreateFromTemplate(template, LabelTier.MidTier, ref idCounter));
			foreach (var label in labels.Where(l => l.isHistorical && l.studioParent != null))
				GD.Print($"STUDIO_PARENT_LABEL id={label.labelId} name={label.labelName} parent=\"{label.studioParent}\" tier={label.tier} " +
					$"impact={ChartSimulator.GetCampaignImpact(label):F3} reach={label.nationalReach:F3} distribution={label.distributionStrength:F3} " +
					$"releasesPerMonth={label.releasesPerMonth:F2} maxRoster={label.maxRosterSize} regions={label.distributionRegions.Length} cash={label.cashReserves:F0}");
		}

		int remaining = targetCount - labels.Count;
		// The historical labels just created keep their names to themselves: no procedural label may
		// be a second Capitol or a "Chess Sound". Naming-stream only; no sim draw.
		NameGenerator.Instance?.ReserveLabelNames(labels.Select(l => l.labelName));
		for (int i = 0; i < remaining; i++) labels.Add(GenerateProceduralLabel(ref idCounter));
		if (deferredBritish != null) labels.RemoveAll(deferredBritish.Contains);
		if (HistoricalLabelGeneration.Enabled) {
			labels.RemoveAll(l => l.isHistorical && HistoricalLabelGeneration.IsDeferredTemplate(BaseTemplateName(l.labelName)));
		}

		GD.Print($"AILabelFactory: Generated {labels.Count} labels");
		return labels;
	}

	private static string BaseTemplateName(string labelName) {
		if (string.IsNullOrEmpty(labelName)) return labelName;
		if (labelName.EndsWith(" Recording Co.", System.StringComparison.Ordinal)) return labelName[..^" Recording Co.".Length];
		if (labelName.EndsWith(" Records", System.StringComparison.Ordinal)) return labelName[..^" Records".Length];
		if (labelName.EndsWith(" Music", System.StringComparison.Ordinal)) return labelName[..^" Music".Length];
		return labelName;
	}
	
	/// <summary>True for the six templates the §17l switch seeds or changes, read by name for telemetry and checks.</summary>
	internal static bool IsHeadScaleProbeTemplate(string labelName) =>
		!string.IsNullOrEmpty(labelName) && headScaleTemplates.Select(t => t.baseName).Concat(headScaleUpgrades.Keys)
			.Any(name => labelName == name || labelName.StartsWith(name + " ", System.StringComparison.Ordinal));

	/// <summary>True for the three templates --head-scale-upgrades changes in place (Cameo-Parkway, Liberty, Vee-Jay).</summary>
	internal static bool IsHeadScaleUpgradeTemplate(string labelName) =>
		!string.IsNullOrEmpty(labelName) && headScaleUpgrades.Keys
			.Any(name => labelName == name || labelName.StartsWith(name + " ", System.StringComparison.Ordinal));

	private static AILabel CreateFromTemplate(LabelTemplate template, LabelTier defaultTier, ref int idCounter) {
		if (HeadScaleTemplates.UpgradesEnabled && headScaleUpgrades.TryGetValue(template.baseName, out var upgrade)) template = upgrade;
		var label = new AILabel();
		LabelTier tier = template.tier ?? defaultTier;
		idCounter++;
		label.labelId = $"label_{idCounter:D4}";
		string rawSuffix = GetLabelSuffix();
		label.labelName = HistoricalLabelGeneration.Enabled ? HistoricalLabelGeneration.HistoricalDisplayName(template.baseName) : template.baseName + rawSuffix;
		label.headquartersCity = template.city;
		label.homeRegion = CityToRegion(template.city);
		label.archetype = template.archetype;
		label.tier = tier;
		int rolledFoundedYear = (int)GameRandom.RandRange(1945, 1960);
		label.foundedYear = HistoricalLabelGeneration.Enabled
			? (HistoricalLabelGeneration.HistoricalFoundedYear(template.baseName) ?? rolledFoundedYear)
			: rolledFoundedYear;
		if (HistoricalLabelGeneration.Enabled) label.founderName = HistoricalLabelGeneration.HistoricalFounderName(template.baseName);
		label.isHistorical = true;
		label.status = LabelStatus.Stable;
		if (StudioParentLabels.Enabled) label.studioParent = StudioParentLabels.ParentFor(template.baseName);
		
		// --historical-majors: the five Major templates carry their 1960 repertoire (HistoricalMajors.GenresFor).
		Genre[] genres = (HistoricalMajors.Enabled && tier == LabelTier.Major ? HistoricalMajors.GenresFor(template.baseName) : null) ?? template.genres;
		if (HistoricalLabelGeneration.Enabled) {
			genres = HistoricalLabelGeneration.FilterGenresByYear(HistoricalTemplateGenres(template.baseName, genres), 1960);
			label.preferredGenres = genres;
			label.secondaryGenres = HistoricalLabelGeneration.FilterGenresByYear(GetRelatedGenres(genres[0]), 1960)
				.Where(g => !genres.Contains(g)).ToArray();
		} else {
			label.preferredGenres = genres;
			label.secondaryGenres = GetRelatedGenres(genres[0]);
		}
		
		ApplyTierStats(label, tier, template.archetype, template.headScale);
		if (template.lowCash) label.cashReserves = LabelStartingFinances.Cash(LabelTier.Major, 0.0);
		label.strongRegions = GetRegionalStrength(template.city);
		// A head firm sold nationally through its own branches, so it takes the Major region count.
		label.distributionRegions = GetDistributionRegions(template.headScale ? LabelTier.Major : tier, template.city);
		SmallLabelHomeTerritory.Apply(label, tier);
		DistanceModel.AssignHomeCity(label);
		return label;
	}
	
	private static AILabel GenerateProceduralLabel(ref int idCounter) {
		var label = new AILabel();
		idCounter++;
		
		LabelArchetype archetype = GetRandomArchetype();
		LabelTier tier = GetRandomTier();
		string city = GetRandomCity(archetype);
		
		label.labelId = $"label_{idCounter:D4}";
		label.labelName = GenerateLabelName(archetype, city);
		label.headquartersCity = city;
		label.homeRegion = CityToRegion(city);
		label.archetype = archetype;
		label.tier = tier;
		// Display only, but a 1960 label must not show a 1961-62 founding. Same single draw as before.
		label.foundedYear = (int)GameRandom.RandRange(1948, 1960);
		label.isHistorical = false;
		label.status = LabelStatus.Stable;
		
		label.preferredGenres = GetGenresForArchetype(archetype);
		label.secondaryGenres = HistoricalLabelGeneration.Enabled
			? HistoricalLabelGeneration.GenresForArchetype(archetype, 1960, GameRandom.Randf()).secondary
			: GetRelatedGenres(label.preferredGenres[0]);
		
		ApplyTierStats(label, tier, archetype);
		label.strongRegions = GetRegionalStrength(city);
		label.distributionRegions = GetDistributionRegions(tier, city);
		SmallLabelHomeTerritory.Apply(label, tier);
		DistanceModel.AssignHomeCity(label);
		return label;
	}
	
	// headScale (§17l, HeadScaleTemplates) gives a MidTier template the Major launch-channel envelope -- budget,
	// marketing, distribution and reach, which feed every launch read of GetCampaignImpact -- with about 70% of
	// Major release volume, the historical ratio of a 1960 second-rank firm's Top 10 slots to a Big-5 label's.
	// Scouting, production and the behavioural draws stay MidTier.
	private static void ApplyTierStats(AILabel label, LabelTier tier, LabelArchetype archetype, bool headScale = false) {
		// Capacity remains strongly tiered, while scouting and production retain
		// enough overlap for a focused small label to identify or polish a great record.
		(float budgetMin, float budgetMax, float marketingMin, float marketingMax,
			float distributionMin, float distributionMax, float reachMin, float reachMax,
			float scoutingMin, float scoutingMax, float productionMin, float productionMax) = tier switch {
			LabelTier.Major => (0.78f, 1.00f, 0.70f, 0.98f, 0.75f, 1.00f, 0.75f, 1.00f, 0.68f, 0.96f, 0.72f, 0.98f),
			LabelTier.MidTier => (0.52f, 0.82f, 0.48f, 0.82f, 0.50f, 0.82f, 0.45f, 0.78f, 0.54f, 0.90f, 0.55f, 0.90f),
			LabelTier.Independent => (0.28f, 0.62f, 0.30f, 0.72f, 0.28f, 0.62f, 0.18f, 0.50f, 0.44f, 0.91f, 0.40f, 0.91f),
			LabelTier.Boutique => (0.20f, 0.52f, 0.30f, 0.70f, 0.22f, 0.54f, 0.12f, 0.42f, 0.48f, 0.93f, 0.45f, 0.93f),
			LabelTier.Small => (0.10f, 0.40f, 0.18f, 0.56f, 0.12f, 0.42f, 0.07f, 0.30f, 0.34f, 0.84f, 0.28f, 0.80f),
			_ => (0.25f, 0.60f, 0.30f, 0.70f, 0.25f, 0.60f, 0.15f, 0.50f, 0.40f, 0.85f, 0.40f, 0.85f)
		};
		if (headScale) (budgetMin, budgetMax, marketingMin, marketingMax, distributionMin, distributionMax, reachMin, reachMax) =
			(0.78f, 1.00f, 0.70f, 0.98f, 0.75f, 1.00f, 0.75f, 1.00f);
		// --major-craft-parity: a Major draws scouting and production from the MidTier envelope. Same draws, off: unchanged.
		if (LabelFootprintParity.CraftParity && tier == LabelTier.Major)
			(scoutingMin, scoutingMax, productionMin, productionMax) = (0.54f, 0.90f, 0.55f, 0.90f);

		label.budgetLevel = (float)GameRandom.RandRange(budgetMin, budgetMax);
		label.marketingPower = (float)GameRandom.RandRange(marketingMin, marketingMax);
		label.distributionStrength = (float)GameRandom.RandRange(distributionMin, distributionMax);
		label.nationalReach = (float)GameRandom.RandRange(reachMin, reachMax);
		label.scoutingAbility = (float)GameRandom.RandRange(scoutingMin, scoutingMax);
		label.productionQuality = (float)GameRandom.RandRange(productionMin, productionMax);
		float tierMod = (budgetMin + budgetMax) * 0.5f;
		
		label.releasesPerMonth = headScale ? (float)GameRandom.RandRange(1.6f, 2.4f) : tier switch {
			LabelTier.Major => (float)GameRandom.RandRange(2f, 4f), LabelTier.MidTier => (float)GameRandom.RandRange(1f, 2.5f),
			LabelTier.Independent => (float)GameRandom.RandRange(0.5f, 1.5f), LabelTier.Small => (float)GameRandom.RandRange(0.2f, 0.8f),
			LabelTier.Boutique => (float)GameRandom.RandRange(0.3f, 0.8f), _ => (float)GameRandom.RandRange(0.5f, 1.5f)
		};
		
		// These two were never initialized, so every launch label operated at
		// riskTolerance 0 -- which halves the evaluation score of any artist under
		// 0.1 reputation -- and at an artistLoyalty of at most 0.1 derived from the
		// zero default. The archetype modifiers below were left as a placeholder and
		// never ported, so the advertised archetype identity did nothing. Envelopes
		// and directional modifiers mirror RuntimeLabelProfileFactory so launch and
		// runtime labels describe the same operating model.
		label.riskTolerance = (float)GameRandom.RandRange(0.18, 0.72);
		label.artistLoyalty = (float)GameRandom.RandRange(0.28, 0.78);

		if (HistoricalLabelGeneration.Enabled) {
			HistoricalLabelGeneration.ApplyArchetypeModifiers(label, usesOwnedReach: false);
		} else {
			switch (archetype) {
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
					label.artistLoyalty += .10f; label.distributionStrength += .08f; label.riskTolerance -= .09f;
					label.nationalReach -= .06f; break;
				case LabelArchetype.GospelPowerhouse:
					label.artistLoyalty += .12f; label.productionQuality += .07f; label.marketingPower -= .06f;
					label.riskTolerance -= .10f; break;
				case LabelArchetype.RegionalHustler:
					label.budgetLevel -= .08f; label.distributionStrength -= .07f; label.nationalReach -= .06f;
					label.scoutingAbility += .08f; label.riskTolerance += .08f; break;
			}
		}

		// Directional modifiers must never escape the authored tier envelope.
		label.budgetLevel = Mathf.Clamp(label.budgetLevel, budgetMin, budgetMax);
		label.marketingPower = Mathf.Clamp(label.marketingPower, marketingMin, marketingMax);
		label.distributionStrength = Mathf.Clamp(label.distributionStrength, distributionMin, distributionMax);
		label.nationalReach = Mathf.Clamp(label.nationalReach, reachMin, reachMax);
		label.scoutingAbility = Mathf.Clamp(label.scoutingAbility, scoutingMin, scoutingMax);
		label.productionQuality = Mathf.Clamp(label.productionQuality, productionMin, productionMax);
		label.riskTolerance = Mathf.Clamp(label.riskTolerance, .05f, .95f);

		// monthsActive is deliberately NOT seeded from foundedYear. Despite its name it
		// is an in-simulation observation counter, not a historical attribute:
		// LabelLifecycleManager.UpdateLabelHealth increments it monthly, and
		// RuntimeLabelProfileFactory resets it to zero alongside totalReleases,
		// top40Hits, and momentumScore. The gates that read it -- MidTier promotion
		// and competitive exit -- pair it with in-simulation evidence such as
		// sustained quarters and charting last year, so they mean "observed operating
		// for N months". Seeding it with pre-1960 history bypassed those gates and
		// promoted seeded incumbents past tiers they had not earned in-run.
		// Major cash: Major-scale volume on MidTier cash would run a year of losses and demote the template.
		label.cashReserves = LabelStartingFinances.DrawCash(headScale ? LabelTier.Major : tier);
		label.maxRosterSize = headScale ? (int)GameRandom.RandRange(25, 40) : tier switch {
			LabelTier.Major => (int)GameRandom.RandRange(30, 60), LabelTier.MidTier => (int)GameRandom.RandRange(15, 35),
			LabelTier.Independent => (int)GameRandom.RandRange(8, 20), LabelTier.Small => (int)GameRandom.RandRange(3, 10),
			LabelTier.Boutique => (int)GameRandom.RandRange(5, 12), _ => 10
		};
		label.reputation = tierMod * (float)GameRandom.RandRange(0.6, 1.0);
		float rawPayola = (float)GameRandom.RandRange(0.1, 0.7);
		label.payolaWillingness = HistoricalLabelGeneration.Enabled
			? HistoricalLabelGeneration.ComputePayolaWillingness(archetype, tier, 1960, rawPayola)
			: rawPayola;
		label.artistLoyalty = Mathf.Clamp(label.artistLoyalty + (float)GameRandom.RandRange(-0.1, 0.1), 0f, 1f);
	}
	
	private static string GenerateLabelName(LabelArchetype archetype, string city) {
		// Require a loaded engine, not just a live singleton: an unready engine returns the literal
		// "Records" fallback, so drop to the local prefix/suffix pool instead when it isn't ready yet.
		if (NameGenerator.Instance != null && NameGenerator.Instance.IsReady()) return NameGenerator.Instance.GenerateLabelName(archetype, null, city, 1960);
		string[] prefixes = { "Royal", "Golden", "Silver", "Crown", "Diamond", "Star", "Sun", "Moon", "Atlantic", "Pacific", "National", "American", "Imperial", "Liberty", "Freedom", "Victory", "Triumph", "Glory", "Ace", "Duke", "King", "Queen" };
		string[] suffixes = { "Records", "Recording Co.", "Music", "Sound", "Productions", "Disc" };
		return $"{prefixes[(int)GameRandom.RandRange(0, prefixes.Length - 1)]} {suffixes[(int)GameRandom.RandRange(0, suffixes.Length - 1)]}";
	}
	
	private static string GetLabelSuffix() {
		float roll = GameRandom.Randf();
		if (roll < 0.6f) return " Records";
		if (roll < 0.8f) return "";
		if (roll < 0.9f) return " Recording Co.";
		return " Music";
	}
	
	private static Genre[] HistoricalTemplateGenres(string baseName, Genre[] fallback) => baseName switch {
		"King" => new[] { Genre.RnB, Genre.Blues, Genre.Country },
		"Chess" => new[] { Genre.Blues, Genre.RnB, Genre.Soul },
		"Atlantic" => new[] { Genre.RnB, Genre.Soul, Genre.Jazz },
		"Vee-Jay" => new[] { Genre.RnB, Genre.Blues, Genre.Soul, Genre.DooWop },
		"Duke-Peacock" => new[] { Genre.Blues, Genre.RnB, Genre.Gospel },
		"Excello" => new[] { Genre.Blues, Genre.RnB },
		"Ace" => new[] { Genre.Blues, Genre.RnB, Genre.RockAndRoll },
		"Fire-Fury" => new[] { Genre.Blues, Genre.RnB, Genre.DooWop },
		"Vanguard" => new[] { Genre.Folk, Genre.Blues },
		"Elektra" => new[] { Genre.Folk, Genre.Blues },
		"Downey" => new[] { Genre.RockAndRoll, Genre.SurfRock },
		_ => HistoricalLabelGeneration.FilterGenresByYear(fallback, 1960)
	};

	private static LabelArchetype GetRandomArchetype() {
		float roll = GameRandom.Randf();
		if (HistoricalLabelGeneration.Enabled) {
			// No procedural CorporateGiant in 1960; MainstreamPopHouse covers non-major broad-pop indies (Cadence, Kapp, Roulette).
			if (roll < 0.08f) return LabelArchetype.MainstreamPopHouse;
			if (roll < 0.16f) return LabelArchetype.SoulFactory;
			if (roll < 0.27f) return LabelArchetype.BluesRoots;
			if (roll < 0.37f) return LabelArchetype.TeenHitMachine;
			if (roll < 0.47f) return LabelArchetype.RockRebel;
			if (roll < 0.58f) return LabelArchetype.CountrySpecialist;
			if (roll < 0.65f) return LabelArchetype.FolkBoutique;
			if (roll < 0.72f) return LabelArchetype.JazzPrestige;
			if (roll < 0.78f) return LabelArchetype.GospelPowerhouse;
			if (roll < 0.83f) return LabelArchetype.EasyListeningHouse;
			if (roll < 0.86f) return LabelArchetype.ComedyNovelty;
			if (roll < 0.90f) return LabelArchetype.LatinSpecialist;
			return LabelArchetype.RegionalHustler;
		}
		if (roll < 0.08f) return LabelArchetype.CorporateGiant;
		if (roll < 0.18f) return LabelArchetype.SoulFactory;
		if (roll < 0.28f) return LabelArchetype.BluesRoots;
		if (roll < 0.38f) return LabelArchetype.TeenHitMachine;
		if (roll < 0.48f) return LabelArchetype.RockRebel;
		if (roll < 0.58f) return LabelArchetype.CountrySpecialist;
		if (roll < 0.65f) return LabelArchetype.FolkBoutique;
		if (roll < 0.72f) return LabelArchetype.JazzPrestige;
		if (roll < 0.78f) return LabelArchetype.GospelPowerhouse;
		return LabelArchetype.RegionalHustler;
	}
	
	// The seeded 1960 market had roughly eight corporate majors and on the order of
	// twenty to twenty-five national independents; everything else was a regional or
	// specialist operation. The former 1%/14% draw produced about 98 MidTier and 13
	// Major firms out of 600 -- four to five times too many large operators -- and
	// those firms took 85% of chart entries, crowding out the long tail the decade
	// is actually known for. Named templates already supply most of the intended
	// large firms, so the procedural draw only tops them up.
	private static LabelTier GetRandomTier() {
		float roll = GameRandom.Randf();
		// --historical-majors / --historical-label-gen: no procedural firm opens as a Major; the band becomes MidTier (same draw consumed).
		if (roll < 0.002f) return (HistoricalMajors.Enabled || HistoricalLabelGeneration.Enabled) ? LabelTier.MidTier : LabelTier.Major;
		if (roll < 0.035f) return LabelTier.MidTier;
		if (roll < 0.365f) return LabelTier.Independent;
		if (roll < 0.795f) return LabelTier.Small;
		return LabelTier.Boutique;
	}
	
	private static string GetRandomCity(LabelArchetype archetype) {
		var table = (LabelCityWeights.Enabled || HistoricalLabelGeneration.Enabled) ? LabelCityWeights.TableFor(archetype) : null;
		return table != null ? LabelCityWeights.Pick(table) : GetLegacyRandomCity(archetype);
	}

	internal static string RegionOfCity(string city) => CityToRegion(city);

	private static string GetLegacyRandomCity(LabelArchetype archetype) => archetype switch {
		LabelArchetype.CountrySpecialist => "Nashville",
		LabelArchetype.SoulFactory => GameRandom.Randf() < 0.6f ? "Detroit" : greatLakesCities[(int)GameRandom.RandRange(0, greatLakesCities.Length - 1)],
		LabelArchetype.RockRebel => GameRandom.Randf() < 0.5f ? (HistoricalLabelGeneration.Enabled ? deepSouthCities[(int)GameRandom.RandRange(0, deepSouthCities.Length - 1)] : southernCities[(int)GameRandom.RandRange(0, southernCities.Length - 1)]) : westCoastCities[(int)GameRandom.RandRange(0, westCoastCities.Length - 1)],
		LabelArchetype.TeenHitMachine => GameRandom.Randf() < 0.6f ? "New York" : "Philadelphia",
		LabelArchetype.BluesRoots => GameRandom.Randf() < 0.4f ? "Chicago" : (HistoricalLabelGeneration.Enabled ? deepSouthCities[(int)GameRandom.RandRange(0, deepSouthCities.Length - 1)] : southernCities[(int)GameRandom.RandRange(0, southernCities.Length - 1)]),
		LabelArchetype.FolkBoutique or LabelArchetype.JazzPrestige => "New York",
		LabelArchetype.GospelPowerhouse => HistoricalLabelGeneration.Enabled ? deepSouthCities[(int)GameRandom.RandRange(0, deepSouthCities.Length - 1)] : southernCities[(int)GameRandom.RandRange(0, southernCities.Length - 1)],
		_ => GetRandomCityAny()
	};
	
	private static string GetRandomCityAny() {
		float roll = GameRandom.Randf();
		if (HistoricalLabelGeneration.Enabled) {
			if (roll < 0.30f) return northeastCities[(int)GameRandom.RandRange(0, northeastCities.Length - 1)];
			if (roll < 0.40f) return greatLakesCities[(int)GameRandom.RandRange(0, greatLakesCities.Length - 1)];
			if (roll < 0.50f) return greatPlainsCities[(int)GameRandom.RandRange(0, greatPlainsCities.Length - 1)];
			if (roll < 0.62f) return deepSouthCities[(int)GameRandom.RandRange(0, deepSouthCities.Length - 1)];
			if (roll < 0.72f) return southwestCities[(int)GameRandom.RandRange(0, southwestCities.Length - 1)];
			if (roll < 0.80f) return rockiesCities[(int)GameRandom.RandRange(0, rockiesCities.Length - 1)];
			return westCoastCities[(int)GameRandom.RandRange(0, westCoastCities.Length - 1)];
		}
		if (roll < 0.30f) return northeastCities[(int)GameRandom.RandRange(0, northeastCities.Length - 1)];
		if (roll < 0.40f) return greatLakesCities[(int)GameRandom.RandRange(0, greatLakesCities.Length - 1)];
		if (roll < 0.50f) return greatPlainsCities[(int)GameRandom.RandRange(0, greatPlainsCities.Length - 1)];
		if (roll < 0.70f) return southernCities[(int)GameRandom.RandRange(0, southernCities.Length - 1)];
		if (roll < 0.80f) return rockiesCities[(int)GameRandom.RandRange(0, rockiesCities.Length - 1)];
		return westCoastCities[(int)GameRandom.RandRange(0, westCoastCities.Length - 1)];
	}
	
	private static Genre[] GetGenresForArchetype(LabelArchetype archetype) {
		if (HistoricalLabelGeneration.Enabled)
			return HistoricalLabelGeneration.GenresForArchetype(archetype, 1960, GameRandom.Randf()).preferred;
		return archetype switch {
			LabelArchetype.CorporateGiant => new Genre[] { Genre.TraditionalPop, Genre.Jazz, PickRandom(Genre.Country, Genre.Folk, Genre.RockAndRoll) },
			LabelArchetype.SoulFactory => new Genre[] { Genre.Soul, Genre.RnB, PickRandom(Genre.GirlGroup, Genre.Funk) },
			LabelArchetype.BluesRoots => new Genre[] { Genre.RnB, Genre.Soul, PickRandom(Genre.Jazz, Genre.Gospel) },
			LabelArchetype.TeenHitMachine => new Genre[] { Genre.TeenPop, Genre.GirlGroup, PickRandom(Genre.DooWop, Genre.RockAndRoll) },
			LabelArchetype.RockRebel => new Genre[] { Genre.RockAndRoll, PickRandom(Genre.SurfRock, Genre.GarageRock) },
			LabelArchetype.CountrySpecialist => new Genre[] { Genre.Country, PickRandom(Genre.Folk, Genre.CountryRock) },
			LabelArchetype.FolkBoutique => new Genre[] { Genre.Folk, PickRandom(Genre.FolkRock, Genre.Country) },
			LabelArchetype.JazzPrestige => new Genre[] { Genre.Jazz },
			LabelArchetype.GospelPowerhouse => new Genre[] { Genre.Gospel, PickRandom(Genre.Soul, Genre.RnB) },
			LabelArchetype.RegionalHustler => new Genre[] { PickRandom(Genre.RnB, Genre.Soul, Genre.Country), PickRandom(Genre.DooWop, Genre.Gospel, Genre.RockAndRoll) },
			_ => new Genre[] { Genre.RockAndRoll, Genre.TraditionalPop }
		};
	}
	
	private static Genre PickRandom(params Genre[] options) => options[(int)GameRandom.RandRange(0, options.Length - 1)];
	
	private static Genre[] GetRelatedGenres(Genre primary) => primary switch {
		Genre.Soul => new Genre[] { Genre.RnB, Genre.Gospel, Genre.Funk },
		Genre.RnB => new Genre[] { Genre.Soul, Genre.DooWop },
		Genre.RockAndRoll => new Genre[] { Genre.TeenPop, Genre.GarageRock },
		Genre.Country => new Genre[] { Genre.Folk, Genre.CountryRock },
		Genre.GirlGroup => new Genre[] { Genre.TeenPop, Genre.Soul, Genre.DooWop },
		Genre.BritishInvasion => new Genre[] { Genre.RockAndRoll, Genre.BluesRock, Genre.GarageRock },
		Genre.SurfRock => new Genre[] { Genre.GarageRock, Genre.RockAndRoll },
		Genre.Folk => new Genre[] { Genre.FolkRock, Genre.Country },
		Genre.Jazz => new Genre[] { Genre.TraditionalPop },
		Genre.Gospel => new Genre[] { Genre.Soul, Genre.RnB },
		_ => new Genre[] { Genre.TraditionalPop }
	};
	
	private static string[] GetRegionalStrength(string hqCity) {
		var regions = new List<string>();
		string homeRegion = CityToRegion(hqCity);
		if (!string.IsNullOrEmpty(homeRegion)) regions.Add(homeRegion);
		if (GameRandom.Randf() < 0.4f) {
			string adjacent = GetAdjacentRegion(homeRegion);
			if (!string.IsNullOrEmpty(adjacent) && !regions.Contains(adjacent)) regions.Add(adjacent);
		}
		return regions.ToArray();
	}
	
	private static string[] GetDistributionRegions(LabelTier tier, string hqCity) {
		var regions = new List<string> { CityToRegion(hqCity) };
		// Counts restated for without-replacement sampling. The originals were authored
		// against the duplicate-discarding sampler below, where "three to six" yielded
		// about three distinct regions, so reading them literally would have inflated
		// every tier's coverage by 22-59% -- and regressively, since the largest tiers
		// gained most. These preserve each non-Major tier's former expected coverage.
		int additionalRegions = tier switch {
			LabelTier.Major => (int)GameRandom.RandRange(5, 8), LabelTier.MidTier => (int)GameRandom.RandRange(2, 4),
			LabelTier.Independent => (int)GameRandom.RandRange(1, 3), LabelTier.Small => (int)GameRandom.RandRange(0, 2),
			LabelTier.Boutique => (int)GameRandom.RandRange(1, 2), _ => 1
		};
		string[] allRegions = { "eastcoast", "greatlakes", "greatplains", "southwest", "deepsouth", "rockies", "westcoast" };
		// The former sampler drew with replacement and silently discarded duplicate
		// draws, so an authored "five to eight additional regions" Major actually
		// covered about four or five of the seven. Because a deal grants the
		// distributor's stored regions, that made nominally national distributors
		// regional and left signed clients without the national bridge the contract
		// represents. Draw without replacement so the authored counts are honest,
		// consuming one draw per authored region to keep the RNG stream's shape.
		var available = new List<string>(allRegions);
		available.RemoveAll(region => regions.Contains(region));
		for (int i = 0; i < additionalRegions; i++) {
			int draw = (int)GameRandom.RandRange(0, allRegions.Length - 1);
			if (available.Count == 0) continue;
			string region = available[draw % available.Count];
			available.Remove(region);
			regions.Add(region);
		}
		// A Major is a national distributor by definition.
		if (tier == LabelTier.Major) {
			foreach (string region in allRegions)
				if (!regions.Contains(region)) regions.Add(region);
		}
		return regions.ToArray();
	}
	
	private static string CityToRegion(string city) => city switch {
		"New York" or "Philadelphia" or "Newark" or "Boston" or "Baltimore" or "Washington D.C." or "Pittsburgh" => "eastcoast",
		"Chicago" or "Detroit" or "Cleveland" or "Cincinnati" or "Indianapolis" or "Milwaukee" => "greatlakes",
		"Minneapolis" or "St. Louis" or "Kansas City" or "Omaha" => "greatplains",
		"Memphis" or "Nashville" or "Atlanta" or "New Orleans" or "Jackson" or "Miami" => "deepsouth",
		"Houston" or "Dallas" or "San Antonio" or "Phoenix" or "Albuquerque" => "southwest",
		"Denver" or "Salt Lake City" or "Billings" => "rockies",
		"Los Angeles" or "San Francisco" or "Oakland" or "Seattle" or "Hollywood" or "Pasadena" => "westcoast",
		// The current market model has seven canonical US sales regions. British
		// imports enter through the East Coast until an international region exists.
		"London" or "Liverpool" or "Manchester" or "Birmingham" or "Glasgow" or "Bristol" => "eastcoast",
		_ => "eastcoast"
	};
	
	private static string GetAdjacentRegion(string region) => region switch {
		"eastcoast" => GameRandom.Randf() < 0.5f ? "greatlakes" : "deepsouth",
		"greatlakes" => GameRandom.Randf() < 0.5f ? "eastcoast" : "greatplains",
		"greatplains" => GameRandom.Randf() < 0.5f ? "rockies" : "southwest",
		"deepsouth" => GameRandom.Randf() < 0.5f ? "eastcoast" : "southwest",
		"southwest" => GameRandom.Randf() < 0.5f ? "deepsouth" : "rockies",
		"rockies" => GameRandom.Randf() < 0.5f ? "greatplains" : "westcoast",
		"westcoast" => GameRandom.Randf() < 0.5f ? "rockies" : "southwest",
		"UK" => string.Empty,
		_ => "eastcoast"
	};
	
	private class LabelTemplate {
		public string baseName; public string city; public LabelArchetype archetype; public Genre[] genres;
		/// <summary>
		/// Per-template 1960 tier. Named firms were previously tiered by which array
		/// they sat in, which put brand-new operations at the same tier as established
		/// national independents. Null keeps the array's default.
		/// </summary>
		public LabelTier? tier;
		/// <summary>§17l head envelope (HeadScaleTemplates); lowCash opens at the bottom of the Major cash band.</summary>
		public bool headScale, lowCash;
		public LabelTemplate(string name, string city, LabelArchetype arch, Genre[] genres, LabelTier? tier = null) {
			this.baseName = name; this.city = city; this.archetype = arch; this.genres = genres; this.tier = tier;
		}
	}
}
