using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LabelMan.Naming;

/// <summary>
/// Coherent January 1960 careers (SimTools/OpeningCareersDesign.md; CelebrityEconomyAudit-2026-10-15 §1-2).
/// Picks ~75 launch acts by genre fit and quality, gives each a compact pre-1960 history, and derives
/// everything else from it: ages, formation year, the chart counters (summed from the history, so an act
/// can no longer have more chart entries than releases), and public recognition plus members' fame
/// (replayed through <see cref="ArtistRecognitionService"/> with its own weekly decay). No new launch
/// multiplier: the replayed recognition feeds launches through the existing bounded profile.
/// <para>
/// Every draw comes from a per-act generator keyed on the world seed and the act id; selection is a
/// deterministic sort. Nothing touches the shared or population streams.
/// </para>
/// </summary>
public static class OpeningCareerService {
	internal static void RestoreCountedSingles(SimulatedArtist artist, string labelName, int openingYear, int listedReleases) {
		if (artist.openingArchetype != OpeningCareerArchetype.None || artist.publicHistory?.Count > 0 || artist.signedYear <= 0) return;
		int firstYear = Math.Max(artist.signedYear, artist.formedYear);
		if (artist.GetLeadSinger() is { birthYear: > 0 } lead) firstYear = Math.Max(firstYear, lead.birthYear + 16);
		int lastYear = openingYear - 2; // The opening catalog covers the immediately preceding year.
		int missing = artist.totalReleases - listedReleases;
		if (missing <= 0 || firstYear > lastYear) return;
		var history = artist.publicHistory ??= new List<PublicReleaseEntry>();
		for (int i = 0; i < missing; i++) {
			int year = firstYear + (lastYear - firstYear + 1) * i / missing;
			string title = NameGenerator.Instance?.ClaimSongTitle(artist.primaryGenre, year, $"{artist.artistId}|opening-single|{i}", artist.artistId);
			history.Add(new PublicReleaseEntry { year = year, title = string.IsNullOrWhiteSpace(title) ? $"Single {i + 1}" : title,
				format = ReleaseFormat.Single, labelName = labelName, inferredOpeningRelease = true });
		}
	}

	private sealed class Spec {
		public OpeningCareerArchetype Archetype;
		public int Count, Superstars;
		public CareerState Rung;
		public Genre[] Genres;
		public LabelTier[] Tiers;
		public int LeadAgeMin, LeadAgeMax, StartMin, StartMax;
		public int SinglesMin, SinglesMax, AlbumsMin, AlbumsMax;
		/// <summary>Chance a side charts nationally at the height of the career, and the strength of its placings.</summary>
		public float ChartChance, Strength;
		public int NumberOnesMin, NumberOnesMax, SuperstarNumberOnesMin, SuperstarNumberOnesMax;
	}

	private static readonly LabelTier[] Big = { LabelTier.Major, LabelTier.MidTier };

	// Superstar and Star totals match the canopy this replaces (6 and 24).
	private static readonly Spec[] Specs = {
		new() { Archetype = OpeningCareerArchetype.AdultStandardBearer, Count = 8, Superstars = 3, Rung = CareerState.Star,
			Genres = new[] { Genre.TraditionalPop, Genre.EasyListening, Genre.Jazz, Genre.Country, Genre.Classical }, Tiers = Big,
			LeadAgeMin = 35, LeadAgeMax = 50, StartMin = 1936, StartMax = 1950, SinglesMin = 3, SinglesMax = 6, AlbumsMin = 1, AlbumsMax = 2,
			ChartChance = 0.70f, Strength = 0.85f, NumberOnesMin = 2, NumberOnesMax = 3, SuperstarNumberOnesMin = 5, SuperstarNumberOnesMax = 9 },
		new() { Archetype = OpeningCareerArchetype.CurrentHitmaker, Count = 10, Superstars = 3, Rung = CareerState.Star,
			Genres = new[] { Genre.RockAndRoll, Genre.TeenPop, Genre.DooWop }, Tiers = Big,
			LeadAgeMin = 17, LeadAgeMax = 26, StartMin = 1955, StartMax = 1958, SinglesMin = 3, SinglesMax = 5, AlbumsMin = 0, AlbumsMax = 1,
			ChartChance = 0.80f, Strength = 0.85f, NumberOnesMin = 1, NumberOnesMax = 3, SuperstarNumberOnesMin = 4, SuperstarNumberOnesMax = 6 },
		new() { Archetype = OpeningCareerArchetype.EstablishedHitmaker, Count = 12, Rung = CareerState.Star,
			Genres = new[] { Genre.RnB, Genre.Country, Genre.TraditionalPop, Genre.RockAndRoll, Genre.DooWop, Genre.EasyListening, Genre.Blues, Genre.Comedy, Genre.LatinPop, Genre.Folk },
			Tiers = Big, LeadAgeMin = 25, LeadAgeMax = 40, StartMin = 1948, StartMax = 1956, SinglesMin = 2, SinglesMax = 5, AlbumsMin = 0, AlbumsMax = 1,
			ChartChance = 0.55f, Strength = 0.65f, NumberOnesMin = 1, NumberOnesMax = 2 },
		new() { Archetype = OpeningCareerArchetype.FormerStar, Count = 10, Rung = CareerState.Declining,
			Genres = new[] { Genre.TraditionalPop, Genre.EasyListening, Genre.Country, Genre.RnB, Genre.Jazz, Genre.Blues },
			Tiers = new[] { LabelTier.Major, LabelTier.MidTier, LabelTier.Independent },
			LeadAgeMin = 38, LeadAgeMax = 55, StartMin = 1935, StartMax = 1946, SinglesMin = 2, SinglesMax = 5, AlbumsMin = 0, AlbumsMax = 1,
			ChartChance = 0.60f, Strength = 0.75f, NumberOnesMin = 1, NumberOnesMax = 4 },
		new() { Archetype = OpeningCareerArchetype.CriticsFavourite, Count = 15, Rung = CareerState.Established,
			Genres = new[] { Genre.Jazz, Genre.Folk, Genre.Blues, Genre.Classical, Genre.Gospel },
			Tiers = new[] { LabelTier.Major, LabelTier.MidTier, LabelTier.Independent, LabelTier.Boutique, LabelTier.Small },
			LeadAgeMin = 25, LeadAgeMax = 50, StartMin = 1945, StartMax = 1957, SinglesMin = 0, SinglesMax = 2, AlbumsMin = 1, AlbumsMax = 2,
			ChartChance = 0.25f, Strength = 0.40f },
		new() { Archetype = OpeningCareerArchetype.RegionalName, Count = 20, Rung = CareerState.Established,
			Genres = new[] { Genre.Country, Genre.Blues, Genre.RnB, Genre.Gospel, Genre.LatinPop },
			Tiers = new[] { LabelTier.Independent, LabelTier.Small, LabelTier.Boutique, LabelTier.MidTier },
			LeadAgeMin = 25, LeadAgeMax = 45, StartMin = 1945, StartMax = 1956, SinglesMin = 2, SinglesMax = 4, AlbumsMin = 0, AlbumsMax = 1,
			ChartChance = 0.12f, Strength = 0.35f },
	};

	// --major-catalog-veterans (MajorVolumeSwitches): a working contract act since the late 1940s or early 1950s. A national
	// placing on about one side in eight at the height of the career, mostly in the lower half of the chart, no #1s.
	private static readonly Spec CatalogVeteranSpec = new() { Archetype = OpeningCareerArchetype.CatalogVeteran, Rung = CareerState.Established,
		Genres = Array.Empty<Genre>(), Tiers = new[] { LabelTier.Major },
		LeadAgeMin = 26, LeadAgeMax = 45, StartMin = 1946, StartMax = 1955, SinglesMin = 2, SinglesMax = 4, AlbumsMin = 0, AlbumsMax = 1,
		ChartChance = 0.15f, Strength = 0.40f };

	private const int MaxSuperstarsPerLabel = 2, MaxStarsPerLabel = 4, MaxOpeningActsPerLabel = 6;
	public const int FirstLpYear = 1949;

	// --studio-parent-labels: the studio labels' 1960 stars (FilmBroadcastLabelResearch.md). MGM had Connie Francis and
	// Conway Twitty, ABC-Paramount Paul Anka and Lloyd Price/Ray Charles, Warner the Everly Brothers, Dot Pat Boone and
	// Billy Vaughn, UA Marv Johnson. Each row picks the label's best act in those genres. The acts come out of the same
	// budget as everyone else's (archetype counts and Superstars), so the world has no more stars, only a different owner.
	private static readonly (string Parent, OpeningCareerArchetype Archetype, CareerState Rung, Genre[] Genres)[] StudioStars = {
		(StudioParentLabels.Mgm, OpeningCareerArchetype.CurrentHitmaker, CareerState.Superstar, new[] { Genre.TeenPop, Genre.TraditionalPop }),
		(StudioParentLabels.Mgm, OpeningCareerArchetype.CurrentHitmaker, CareerState.Star, new[] { Genre.RockAndRoll, Genre.Country }),
		(StudioParentLabels.Abpt, OpeningCareerArchetype.CurrentHitmaker, CareerState.Star, new[] { Genre.TeenPop, Genre.RockAndRoll }),
		(StudioParentLabels.Abpt, OpeningCareerArchetype.EstablishedHitmaker, CareerState.Star, new[] { Genre.RnB, Genre.Blues }),
		(StudioParentLabels.Warner, OpeningCareerArchetype.CurrentHitmaker, CareerState.Superstar, new[] { Genre.RockAndRoll, Genre.TeenPop }),
		(StudioParentLabels.Paramount, OpeningCareerArchetype.CurrentHitmaker, CareerState.Star, new[] { Genre.TeenPop, Genre.TraditionalPop, Genre.RockAndRoll }),
		(StudioParentLabels.Paramount, OpeningCareerArchetype.AdultStandardBearer, CareerState.Star, new[] { Genre.EasyListening, Genre.TraditionalPop }),
		(StudioParentLabels.UnitedArtists, OpeningCareerArchetype.EstablishedHitmaker, CareerState.Established, new[] { Genre.RnB, Genre.DooWop, Genre.TeenPop }),
	};

	// --historical-independent-stars: named Independents' January 1960 stars. Imperial had Ricky Nelson (a run of Top 10s
	// since 1957) and Fats Domino (on Imperial since 1949); both made the 1960-61 Top 10 there. Liberty's 1960-61 Top 10s
	// were all acts without a prior national hit (Bobby Vee, Johnny Burnette, Gene McDaniels, Timi Yuro) and Monument's were
	// Roy Orbison's first, so neither label gets a row. Like the studio rows, these come out of the same archetype budget.
	private static readonly (string Label, OpeningCareerArchetype Archetype, CareerState Rung, Genre[] Genres)[] IndependentStars = {
		("Imperial", OpeningCareerArchetype.CurrentHitmaker, CareerState.Star, new[] { Genre.TeenPop, Genre.RockAndRoll }),
		("Imperial", OpeningCareerArchetype.EstablishedHitmaker, CareerState.Star, new[] { Genre.RnB, Genre.RockAndRoll }),
	};

	private static bool IsStarSpec(Spec s) => s.Rung == CareerState.Star;

	/// <summary>
	/// --opening-star-tier-share (OpeningTierQuotas): before the opening draft, picks the opening Superstars and Stars from the
	/// launch pool with the stamp's ranking (spec genres, base quality, id) and signs each to a Major or a MidTier label by the
	/// tier share; <see cref="Seed"/> then stamps exactly these acts. <paramref name="room"/> is a label's remaining opening
	/// target; <paramref name="sign"/> signs an act through the ordinary opening signing. Draws nothing itself.
	/// </summary>
	public static void ReserveStars(List<AILabel> labels, int year, List<SimulatedArtist> pool, Func<AILabel, int> room,
			Action<AILabel, SimulatedArtist> sign) {
		OpeningTierQuotas.ClearReservations();
		var taken = new HashSet<string>(StringComparer.Ordinal);
		var perLabel = new Dictionary<string, (int Superstars, int Stars, int Total)>(StringComparer.Ordinal);
		bool Fits(AILabel l, SimulatedArtist a, CareerState rung) {
			if (l == null || l.isPlayerOwned || room(l) <= 0 || !SceneRecruitmentService.CanAccess(l, a, 0)) return false;
			perLabel.TryGetValue(l.labelId, out var used);
			if (used.Total >= MaxOpeningActsPerLabel) return false;
			return rung == CareerState.Superstar ? used.Superstars < MaxSuperstarsPerLabel : used.Stars < MaxStarsPerLabel;
		}
		void Take(AILabel l, SimulatedArtist a, OpeningCareerArchetype archetype, CareerState rung, bool independent) {
			sign(l, a);
			taken.Add(a.artistId);
			perLabel.TryGetValue(l.labelId, out var used);
			perLabel[l.labelId] = Count(used, rung, +1);
			OpeningTierQuotas.Reserve(new(a.artistId, l.labelId, archetype, rung, independent));
			GD.Print($"OPENING_STAR_RESERVED artist={a.artistId} label={l.labelId} tier={l.tier} archetype={archetype} rung={rung} " +
				$"genre={a.primaryGenre} quality={a.CalculateBaseQuality():F3}{(independent ? " independent=True" : "")}");
		}
		IEnumerable<SimulatedArtist> Ranked(Genre[] genres) => pool
			.Where(a => a != null && !taken.Contains(a.artistId) && a.members?.Count > 0 && genres.Contains(GenreCatalog.MapLegacy(a.primaryGenre, year)))
			.OrderByDescending(a => a.CalculateBaseQuality()).ThenBy(a => a.artistId, StringComparer.Ordinal);

		// Named rows first, out of the same budget as the stamp's: the studio labels' 1960 stars (--studio-parent-labels) and the
		// named Independents' (--historical-independent-stars). Both sit outside the Majors, so they count on the field side
		// of the tier split below.
		var rowActs = new Dictionary<OpeningCareerArchetype, (int Acts, int Superstars)>();
		// The split runs per rung across the three archetypes (single share), or per archetype over both rungs (pair form).
		var index = new Dictionary<string, int>(StringComparer.Ordinal); var majors = new Dictionary<string, int>(StringComparer.Ordinal);
		string Key(OpeningCareerArchetype archetype, CareerState rung) => OpeningTierQuotas.ByArchetype ? "a:" + archetype : "r:" + rung;
		bool MajorNext(OpeningCareerArchetype archetype, CareerState rung) {
			string k = Key(archetype, rung);
			return OpeningTierQuotas.NextIsMajor(OpeningTierQuotas.StarShareFor(archetype), index.GetValueOrDefault(k), majors.GetValueOrDefault(k));
		}
		void Row(string owner, AILabel label, OpeningCareerArchetype archetype, CareerState rung, Genre[] genres) {
			SimulatedArtist artist = label == null ? null : Ranked(genres).FirstOrDefault(a => Fits(label, a, rung));
			if (artist == null) { GD.Print($"OPENING_STAR_RESERVED {owner} skipped=no-act"); return; }
			Take(label, artist, archetype, rung, true);
			var n = rowActs.GetValueOrDefault(archetype);
			rowActs[archetype] = (n.Acts + 1, n.Superstars + (rung == CareerState.Superstar ? 1 : 0));
			if (rung is CareerState.Star or CareerState.Superstar) index[Key(archetype, rung)] = index.GetValueOrDefault(Key(archetype, rung)) + 1;
		}
		if (StudioParentLabels.Enabled)
			foreach (var row in StudioStars)
				Row($"studio=\"{row.Parent}\"", labels.FirstOrDefault(l => StudioParentLabels.IsStudioLabel(l) && l.studioParent == row.Parent),
					row.Archetype, row.Rung, row.Genres);
		if (OpeningCareers.IndependentStars)
			foreach (var row in IndependentStars)
				Row($"independent=\"{row.Label}\"", labels.FirstOrDefault(l => IsNamed(l, row.Label)), row.Archetype, row.Rung, row.Genres);

		int LabelOrder(AILabel l, SimulatedArtist a) =>
			l.preferredGenres?.Contains(a.primaryGenre) == true ? 0 : l.secondaryGenres?.Contains(a.primaryGenre) == true ? 1 : 2;
		AILabel Home(SimulatedArtist a, LabelTier tier, CareerState rung) => labels
			.Where(l => l?.tier == tier && !StudioParentLabels.IsStudioLabel(l) && Fits(l, a, rung))   // studio rows are their whole allocation
			.OrderBy(l => LabelOrder(l, a)).ThenBy(l => BandLife.Unit("opening-star-label|" + a.artistId + "|" + l.labelId))
			.ThenBy(l => l.labelId, StringComparer.Ordinal).FirstOrDefault();

		foreach (Spec spec in Specs.Where(IsStarSpec)) {
			var row = rowActs.GetValueOrDefault(spec.Archetype);
			int count = spec.Count - row.Acts, superstars = spec.Superstars - row.Superstars, picks = 0;
			foreach (SimulatedArtist artist in Ranked(spec.Genres).ToList()) {
				if (picks >= count) break;
				CareerState rung = picks < superstars ? CareerState.Superstar : spec.Rung;
				AILabel Place(CareerState r) {
					LabelTier first = MajorNext(spec.Archetype, r) ? LabelTier.Major : LabelTier.MidTier;
					return Home(artist, first, r) ?? Home(artist, first == LabelTier.Major ? LabelTier.MidTier : LabelTier.Major, r);
				}
				AILabel label = Place(rung);
				if (label == null && rung == CareerState.Superstar) {   // every label at its Superstar cap: a Star instead, as the stamp does
					rung = spec.Rung;
					label = Place(rung);
				}
				if (label == null) continue;
				Take(label, artist, spec.Archetype, rung, false);
				string key = Key(spec.Archetype, rung);
				index[key] = index.GetValueOrDefault(key) + 1;
				if (label.tier == LabelTier.Major) majors[key] = majors.GetValueOrDefault(key) + 1;
				picks++;
			}
		}
		var byId = labels.Where(l => l != null).ToDictionary(l => l.labelId, StringComparer.Ordinal);
		string Tally(Func<OpeningTierQuotas.Reservation, bool> where) {
			var rs = OpeningTierQuotas.Reserved.Where(where).ToList();
			return $"{rs.Count(r => byId[r.LabelId].tier == LabelTier.Major)}/{rs.Count}";
		}
		GD.Print($"OPENING_STAR_RESERVATION share={OpeningTierQuotas.StarShare:F3} byArchetype={OpeningTierQuotas.ByArchetype} acts={OpeningTierQuotas.Reserved.Count} " +
			$"majorSuperstars={Tally(r => r.Rung == CareerState.Superstar)} majorStars={Tally(r => r.Rung == CareerState.Star)} " +
			string.Join(" ", OpeningTierQuotas.StarArchetypes.Select(a => $"{a}={Tally(r => r.Archetype == a && r.Rung is CareerState.Star or CareerState.Superstar)}")) +
			$" namedRows={rowActs.Values.Sum(v => v.Acts)}");
	}

	private static bool IsNamed(AILabel l, string name) =>
		l != null && l.isHistorical && l.labelName != null && (l.labelName == name || l.labelName.StartsWith(name + " ", StringComparison.Ordinal));

	public static void Seed(List<AILabel> labels, int year) {
		if (labels == null) return;
		var chosen = new HashSet<string>(StringComparer.Ordinal);
		var perLabel = new Dictionary<string, (int Superstars, int Stars, int Total)>(StringComparer.Ordinal);
		var tally = new Dictionary<OpeningCareerArchetype, int>();
		var studioCount = new Dictionary<OpeningCareerArchetype, (int Acts, int Superstars)>();
		var independentCount = new Dictionary<OpeningCareerArchetype, (int Acts, int Superstars)>();
		void SeedRow(string tag, string owner, AILabel label, OpeningCareerArchetype archetype, CareerState rung, Genre[] genres,
				Dictionary<OpeningCareerArchetype, (int Acts, int Superstars)> count) {
			SimulatedArtist artist = label?.roster?
				.Where(a => a != null && !chosen.Contains(a.artistId) && a.members?.Count > 0 &&
					genres.Contains(GenreCatalog.MapLegacy(a.primaryGenre, year)))
				.OrderByDescending(a => a.CalculateBaseQuality()).ThenBy(a => a.artistId, StringComparer.Ordinal).FirstOrDefault();
			GD.Print($"{tag} label={label?.labelId} {owner} archetype={archetype} rung={rung} " +
				$"artist={artist?.artistId} genre={artist?.primaryGenre} quality={artist?.CalculateBaseQuality() ?? 0f:F3}");
			if (artist == null) return;
			Stamp(artist, label, Specs.First(s => s.Archetype == archetype), rung, year);
			chosen.Add(artist.artistId);
			perLabel.TryGetValue(label.labelId, out var used);
			perLabel[label.labelId] = Count(used, rung, +1);
			count.TryGetValue(archetype, out var n);
			count[archetype] = (n.Acts + 1, n.Superstars + (rung == CareerState.Superstar ? 1 : 0));
		}
		// --opening-star-tier-share: the stars were chosen and signed before the draft; stamp exactly those and skip the star
		// specs' own selection below. Off: Reserved is empty and nothing here runs.
		bool reservedStars = OpeningTierQuotas.StarsEnabled;
		if (reservedStars) {
			var byId = labels.Where(l => l != null).ToDictionary(l => l.labelId, StringComparer.Ordinal);
			foreach (var r in OpeningTierQuotas.Reserved) {
				AILabel label = byId.GetValueOrDefault(r.LabelId);
				SimulatedArtist artist = label?.roster?.FirstOrDefault(a => a?.artistId == r.ArtistId);
				if (artist == null) throw new InvalidOperationException($"Reserved opening star {r.ArtistId} is not on {r.LabelId}.");
				Stamp(artist, label, Specs.First(s => s.Archetype == r.Archetype), r.Rung, year);
				chosen.Add(artist.artistId);
				perLabel.TryGetValue(label.labelId, out var used);
				perLabel[label.labelId] = Count(used, r.Rung, +1);
				tally[r.Archetype] = tally.GetValueOrDefault(r.Archetype) + 1;
			}
		}
		if (StudioParentLabels.Enabled && !reservedStars)
			foreach (var row in StudioStars)
				SeedRow("STUDIO_OPENING_CAREER", $"parent=\"{row.Parent}\"",
					labels.FirstOrDefault(l => StudioParentLabels.IsStudioLabel(l) && l.studioParent == row.Parent),
					row.Archetype, row.Rung, row.Genres, studioCount);
		if (OpeningCareers.IndependentStars && !reservedStars)
			foreach (var row in IndependentStars)
				SeedRow("INDEPENDENT_OPENING_CAREER", $"name=\"{row.Label}\"", labels.FirstOrDefault(l => IsNamed(l, row.Label)),
					row.Archetype, row.Rung, row.Genres, independentCount);
		foreach (Spec spec in Specs) {
			if (reservedStars && IsStarSpec(spec)) continue;
			studioCount.TryGetValue(spec.Archetype, out var studio);
			independentCount.TryGetValue(spec.Archetype, out var independent);
			var candidates = new List<(SimulatedArtist Artist, AILabel Label)>();
			foreach (AILabel label in labels) {
				if (label?.roster == null || !spec.Tiers.Contains(label.tier)) continue;
				if (StudioParentLabels.IsStudioLabel(label)) continue;   // the studio rows are the studio labels' whole allocation
				foreach (SimulatedArtist artist in label.roster)
					if (artist != null && !chosen.Contains(artist.artistId) && artist.members?.Count > 0 &&
						spec.Genres.Contains(GenreCatalog.MapLegacy(artist.primaryGenre, year)))
						candidates.Add((artist, label));
			}
			candidates.Sort((a, b) => {
				int byQuality = b.Artist.CalculateBaseQuality().CompareTo(a.Artist.CalculateBaseQuality());
				return byQuality != 0 ? byQuality : string.CompareOrdinal(a.Artist.artistId, b.Artist.artistId);
			});
			var picks = new List<(SimulatedArtist Artist, AILabel Label, CareerState Rung)>();
			foreach ((SimulatedArtist artist, AILabel label) in candidates) {
				if (picks.Count >= spec.Count) break;
				perLabel.TryGetValue(label.labelId, out var used);
				if (used.Total >= MaxOpeningActsPerLabel) continue;
				CareerState rung = picks.Count < spec.Superstars ? CareerState.Superstar : spec.Rung;
				if (rung == CareerState.Superstar && used.Superstars >= MaxSuperstarsPerLabel) rung = spec.Rung;
				if (rung == CareerState.Star && used.Stars >= MaxStarsPerLabel) continue;
				picks.Add((artist, label, rung));
				perLabel[label.labelId] = Count(used, rung, +1);
			}
			if (studio.Acts > 0) GiveUpMidTierPicks(picks, perLabel, spec, studio.Acts, studio.Superstars);
			// The Independents' rows replace the weakest picks wherever they sit: the Big-5 already over-hold 1960-61 Top 10s.
			if (independent.Acts > 0) GiveUpMidTierPicks(picks, perLabel, spec, independent.Acts, independent.Superstars, midTierFirst: false);
			foreach ((SimulatedArtist artist, AILabel label, CareerState rung) in picks) {
				Stamp(artist, label, spec, rung, year);
				chosen.Add(artist.artistId);
			}
			tally[spec.Archetype] = picks.Count + studio.Acts + independent.Acts;
		}
		// --major-catalog-veterans: after every archetype has picked, each AI Major stamps N more of its own roster in a
		// keyed order. Off: CatalogVeteransFor is 0 and nothing is read.
		int veterans = 0;
		foreach (AILabel label in labels.Where(l => l?.roster != null).OrderBy(l => l.labelId, StringComparer.Ordinal)) {
			int n = MajorVolumeSwitches.CatalogVeteransFor(label);
			if (n <= 0) continue;
			foreach (SimulatedArtist artist in label.roster
					.Where(a => a != null && !chosen.Contains(a.artistId) && a.members?.Count > 0 &&
						!OpeningCareers.IsTeenIdolGenre(a.primaryGenre))
					.OrderBy(a => BandLife.Unit("catalog-veteran|" + a.artistId)).ThenBy(a => a.artistId, StringComparer.Ordinal)
					.Take(n).ToList()) {
				Stamp(artist, label, CatalogVeteranSpec, CareerState.Established, year);
				MajorVolumeSwitches.RetainOpeningTerm(artist, year);
				chosen.Add(artist.artistId);
				veterans++;
			}
		}
		if (veterans > 0) tally[OpeningCareerArchetype.CatalogVeteran] = veterans;
		int superstars = labels.Sum(l => l?.roster?.Count(a => a?.openingArchetype != OpeningCareerArchetype.None && a.careerState == CareerState.Superstar) ?? 0);
		GD.Print($"OpeningCareerService: seeded {chosen.Count} opening careers ({superstars} Superstars) - " +
			string.Join(", ", tally.Select(t => $"{t.Key} {t.Value}")));
	}

	private static (int Superstars, int Stars, int Total) Count((int Superstars, int Stars, int Total) used, CareerState rung, int sign) =>
		(used.Superstars + sign * (rung == CareerState.Superstar ? 1 : 0),
		 used.Stars + sign * (rung is CareerState.Star or CareerState.Superstar ? 1 : 0), used.Total + sign);

	/// <summary>
	/// --studio-parent-labels: the studio rows replace other MidTier labels' picks, not the Big-5's. In 1960 the field held a
	/// third of the repeat Top 10 acts and the Big-5 a bit more (FilmBroadcastLabelResearch.md (d)); taking the studio
	/// stars out of the quality ranking halved the Big-5's. Drops the lowest-quality MidTier picks and demotes the
	/// lowest-quality MidTier Superstars; if MidTier runs short, the lowest-quality picks anywhere make up the rest.
	/// With <paramref name="midTierFirst"/> off, the lowest-quality picks of any tier give way.
	/// </summary>
	private static void GiveUpMidTierPicks(List<(SimulatedArtist Artist, AILabel Label, CareerState Rung)> picks,
			Dictionary<string, (int Superstars, int Stars, int Total)> perLabel, Spec spec, int acts, int superstars, bool midTierFirst = true) {
		int Order((SimulatedArtist Artist, AILabel Label, CareerState Rung) p) => midTierFirst && p.Label.tier == LabelTier.MidTier ? 0 : 1;
		var byWeakest = picks.Select((p, i) => (Pick: p, Index: i))
			.OrderBy(x => Order(x.Pick)).ThenBy(x => x.Pick.Artist.CalculateBaseQuality()).ThenByDescending(x => x.Index).ToList();
		int demote = superstars;
		foreach (var x in byWeakest.Where(x => x.Pick.Rung == CareerState.Superstar)) {   // superstar budget first
			if (demote <= 0) break;
			perLabel[x.Pick.Label.labelId] = Count(Count(perLabel[x.Pick.Label.labelId], CareerState.Superstar, -1), spec.Rung, +1);
			picks[x.Index] = (x.Pick.Artist, x.Pick.Label, spec.Rung);
			demote--;
		}
		var drop = new HashSet<int>();
		foreach (var x in byWeakest.Where(x => picks[x.Index].Rung != CareerState.Superstar)) {
			if (drop.Count >= acts) break;
			perLabel[x.Pick.Label.labelId] = Count(perLabel[x.Pick.Label.labelId], picks[x.Index].Rung, -1);
			drop.Add(x.Index);
		}
		GD.Print($"{(midTierFirst ? "STUDIO" : "INDEPENDENT")}_OPENING_GIVE_UP archetype={spec.Archetype} acts={acts} dropped={drop.Count} superstars={superstars} demoted={superstars - demote} " +
			$"fromMidTier={drop.Count(i => picks[i].Label.tier == LabelTier.MidTier)} labels={string.Join(",", drop.Select(i => picks[i].Label.labelId))}");
		for (int i = picks.Count - 1; i >= 0; i--) if (drop.Contains(i)) picks.RemoveAt(i);
	}

	// ---- one act ---------------------------------------------------------------------------------

	private static void Stamp(SimulatedArtist artist, AILabel label, Spec spec, CareerState rung, int year) {
		var rng = new DeterministicRandom((ulong)(BandLife.Unit("opening-career|" + artist.artistId) * 9007199254740992.0));
		int start = rng.Range(spec.StartMin, spec.StartMax);
		bool teenIdol = OpeningCareers.IsTeenIdolGenre(artist.primaryGenre);
		bool currentYouthGroup = OpeningCareers.IsYouthGroup(artist) && (rung is CareerState.Star or CareerState.Superstar);
		if ((teenIdol || currentYouthGroup) && start < year - OpeningCareers.RecentFormationYears)
			start = rng.Range(year - OpeningCareers.RecentFormationYears, year - 1);
		int leadAge = teenIdol ? rng.Range(17, 26) : rng.Range(spec.LeadAgeMin, spec.LeadAgeMax);
		Reage(artist, leadAge, start, year);

		List<PublicReleaseEntry> history = DrawHistory(artist, label, spec, rung, start, year, rng);
		artist.publicHistory = history;
		// --writer-song-stock: the self-written sides of this history spent the writers' best songs. Off: no-op.
		WriterSongStock.ReplayOpeningCareer(artist, history, start, year);
		artist.openingArchetype = spec.Archetype;
		artist.careerState = rung;
		DeriveCounters(artist, history, rng);
		DeriveMomentumAndReputation(artist, history, year);
		ReplayRecognition(artist, history, year);
		DeriveEsteem(artist, spec, rng);

		int firstNumberOne = history.Where(e => e.peakPosition == 1).Select(e => e.year).DefaultIfEmpty(0).Min();
		artist.careerEvents.Add($"{start}: Made their first records{(firstNumberOne > 0 ? $"; first #1 in {firstNumberOne}" : "")}.");
		artist.careerEvents.Add($"{year}: {Describe(spec.Archetype, rung)} on {label.labelName} ({artist.publicHistory.Count} releases since {start}).");
		// Who holds the opening stars: the screens compare this allocation (by owner tier and studio parent) with history.
		GD.Print($"OPENING_CAREER artist={artist.artistId} label={label.labelId} tier={label.tier} historical={label.isHistorical} " +
			$"studio={StudioParentLabels.IsStudioLabel(label)} archetype={spec.Archetype} rung={rung} genre={artist.primaryGenre} " +
			$"numberOnes={artist.numberOnes} top10={artist.top10Hits} type={artist.type} formed={artist.formedYear} " +
			$"recognition={artist.publicRecognition:F3} youthGroup={OpeningCareers.IsYouthGroup(artist)}");
	}

	/// <summary>Moves the whole lineup in time so the lead is <paramref name="leadAge"/>, keeping the band's age
	/// structure, then re-derives the person values that were keyed on the old age.</summary>
	private static void Reage(SimulatedArtist artist, int leadAge, int start, int year) {
		Musician lead = artist.GetLeadSinger() ?? artist.members.FirstOrDefault(m => m.isActive);
		int shift = lead == null ? 0 : leadAge - lead.GetAge(year);
		foreach (Musician m in artist.members) {
			if (m == null) continue;
			m.birthYear = Math.Min(m.birthYear - shift, start - 16);   // nobody made a record before sixteen
			if (m.isFoundingMember) m.joinedYear = start;
			else if (m.joinedYear >= artist.formedYear) m.joinedYear = Math.Min(year, start + (m.joinedYear - artist.formedYear));
			// Ceilings (axes) and maturity (identity) were drawn against the generated age. Both are keyed and draw
			// nothing from a stream, so regenerating them against the real age is the same person, older.
			if (BandLife.MemberAxesEnabled && m.axesVersion > 0) { m.axesVersion = 0; MemberAxesService.EnsureAxes(m, artist, year); }
			if (m.identityVersion > 0) { m.identityVersion = 0; MemberIdentityService.EnsureIdentity(m, artist, year); }
		}
		artist.formedYear = start;
		artist.signedYear = Math.Max(artist.signedYear, start);
	}

	// ---- the history -----------------------------------------------------------------------------

	private static List<PublicReleaseEntry> DrawHistory(SimulatedArtist artist, AILabel label, Spec spec, CareerState rung,
			int start, int year, IRandom rng) {
		int last = year - 1;
		int peakYear = spec.Archetype switch {
			OpeningCareerArchetype.CurrentHitmaker => rng.Range(Math.Max(start, 1957), last),
			OpeningCareerArchetype.FormerStar => rng.Range(Math.Min(start + 3, 1950), 1952),
			OpeningCareerArchetype.AdultStandardBearer => rng.Range(Math.Min(start + 4, 1955), 1957),
			_ => rng.Range(Math.Min(start + 2, last), last),
		};
		float width = spec.Archetype == OpeningCareerArchetype.CurrentHitmaker ? 2f : spec.Archetype == OpeningCareerArchetype.AdultStandardBearer ? 8f : 5f;
		bool youthGroup = OpeningCareers.IsYouthGroup(artist);
		if (youthGroup) width = Math.Min(width, OpeningCareers.GroupArcWidthYears);   // a fad: hot around the peak, cold either side
		bool regional = spec.Archetype == OpeningCareerArchetype.RegionalName;
		var history = new List<PublicReleaseEntry>();
		for (int y = start; y <= last; y++) {
			float curve = Mathf.Exp(-Mathf.Pow((y - peakYear) / width, 2f));
			if (spec.Archetype == OpeningCareerArchetype.FormerStar && y > peakYear) curve *= 0.5f;   // the fall is steeper than the climb
			int singles = rng.Range(spec.SinglesMin, spec.SinglesMax);
			int albums = y >= FirstLpYear ? rng.Range(spec.AlbumsMin, spec.AlbumsMax) : 0;
			for (int i = 0; i < singles + albums; i++) {
				bool lp = i >= singles;
				bool charts = rng.NextDouble() < spec.ChartChance * (0.25 + 0.75 * curve);
				int peak = 0;
				if (charts) {
					double q = spec.Strength * curve * Math.Sqrt(rng.NextDouble());
					peak = Mathf.Clamp((int)Math.Round(1 + 99 * Math.Pow(1 - q, 2.2)), 1, 100);
				} else if (regional) peak = 0;
				history.Add(Entry(artist, label, y, lp, peak, regional, rng));
			}
		}
		if (history.Count == 0) history.Add(Entry(artist, label, last, true, 0, regional, rng));

		bool superstar = rung == CareerState.Superstar;
		int numberOnes = superstar ? rng.Range(spec.SuperstarNumberOnesMin, spec.SuperstarNumberOnesMax) : rng.Range(spec.NumberOnesMin, spec.NumberOnesMax);
		// A group's run is two or three years: no more #1s than an ordinary hitmaker of its archetype, even at the top rung.
		if (youthGroup && spec.NumberOnesMax > 0) numberOnes = Math.Min(numberOnes, spec.NumberOnesMax);
		if (OpeningCareers.IsTeenIdolGenre(artist.primaryGenre) || youthGroup && (rung is CareerState.Star or CareerState.Superstar))
			numberOnes = Math.Min(numberOnes, 2 * (year - start));
		SetNumberOnes(history, numberOnes, spec.Archetype == OpeningCareerArchetype.FormerStar ? 1954 : last, rng);
		bool quiet = spec.Archetype == OpeningCareerArchetype.CatalogVeteran && MajorVolumeSwitches.QuietVeteranTail();
		ShapeTail(history, rung, spec.Archetype == OpeningCareerArchetype.CriticsFavourite, rng, quiet);
		foreach (PublicReleaseEntry e in history) Finish(e, regional, rng);
		return history;
	}

	private static PublicReleaseEntry Entry(SimulatedArtist artist, AILabel label, int y, bool lp, int peak, bool regional, IRandom rng) {
		string key = $"{artist.artistId}|{y}|{rng.Next(1 << 30)}";
		string title = NameGenerator.Instance?.ClaimSongTitle(artist.primaryGenre, y, key, artist.artistId);
		return new PublicReleaseEntry {
			year = y, format = lp ? ReleaseFormat.Album : ReleaseFormat.Single, peakPosition = peak,
			title = string.IsNullOrWhiteSpace(title) ? (lp ? $"{artist.stageName} Sings" : $"Side {y}") : title,
			labelName = label.labelName, regionId = regional ? SceneRegionAdapter.ToId(artist.homeRegion) : null,
		};
	}

	/// <summary>Exactly <paramref name="target"/> #1s, taken from the act's strongest sides up to <paramref name="latestYear"/>.</summary>
	private static void SetNumberOnes(List<PublicReleaseEntry> history, int target, int latestYear, IRandom rng) {
		foreach (var late in history.Where(e => e.peakPosition == 1 && e.year > latestYear))
			late.peakPosition = rng.Range(2, 6);
		var ones = history.Where(e => e.peakPosition == 1).ToList();
		foreach (PublicReleaseEntry e in ones.Skip(target)) e.peakPosition = rng.Range(2, 6);
		int missing = target - Math.Min(target, ones.Count);
		foreach (PublicReleaseEntry e in history.Where(e => e.peakPosition > 1 && e.year <= latestYear)
				.OrderBy(e => e.peakPosition).Take(missing).ToList())
			e.peakPosition = 1;
		missing = target - history.Count(e => e.peakPosition == 1);
		foreach (PublicReleaseEntry e in history.Where(e => e.peakPosition != 1 && e.year <= latestYear)
				.OrderByDescending(e => e.year).Take(missing).ToList())
			e.peakPosition = 1;   // a career this size had its #1s even if the draw was cold
	}

	/// <summary>
	/// The most recent sides decide where the act stands on the live ladder (SimulatedArtist.UpdateCareerState): a
	/// Top 40 placing is a hit, a side that missed or peaked below 60 is a flop. The tail is shaped so the rung is the
	/// one the ladder would hold the act at, not one its first live record promotes or demotes it out of.
	/// </summary>
	private static void ShapeTail(List<PublicReleaseEntry> history, CareerState rung, bool lastLpCharted, IRandom rng, bool quiet = false) {
		int n = history.Count;
		void Hit(PublicReleaseEntry e) { if (e.peakPosition is <= 0 or > 40) e.peakPosition = rng.Range(8, 35); }
		void Flop(PublicReleaseEntry e) { if (e.peakPosition is > 0 and <= 60) e.peakPosition = rng.Chance(0.5) ? 0 : rng.Range(61, 100); }
		if (quiet) {
			// --major-catalog-veterans-quiet: a working contract act whose last few sides missed or placed low. No forced
			// hit and no two-flop cap: the ladder reads the real streak, and retention (not a shaped tail) keeps the act.
			for (int i = Math.Max(0, n - 3); i < n; i++) Flop(history[i]);
			return;
		}
		switch (rung) {
			case CareerState.Superstar:   // Star -> Superstar needs four straight hits; three flops would demote
				for (int i = Math.Max(0, n - 4); i < n; i++) Hit(history[i]);
				break;
			case CareerState.Star:        // two flops demote a Star
				for (int i = Math.Max(0, n - 2); i < n; i++) Hit(history[i]);
				break;
			case CareerState.Declining:   // one hit restores Established, three flops end the deal: the act sits between
				Flop(history[n - 1]);
				if (n >= 2) Flop(history[n - 2]);
				break;
			default:                      // Established: a critics' favourite's latest LP made the Top 40; a regional name
				// crossed over once in its last few sides. Without that the two-flop cap below would have to invent a run of
				// national #41-60 placings, and each one is a recognition credit a regional act never earned nationally.
				Hit(history[lastLpCharted ? n - 1 : Math.Max(0, n - 1 - rng.Range(0, 2))]);
				break;
		}
		// No more than two flops since the last hit, for every rung, so nothing starts one side from a drop.
		int flops = 0;
		for (int i = n - 1; i >= 0 && history[i].peakPosition is <= 0 or > 40; i--) {
			if (history[i].peakPosition is > 0 and <= 60) continue;
			if (++flops > 2) history[i].peakPosition = rng.Range(41, 60);
		}
	}

	private static void Finish(PublicReleaseEntry e, bool regional, IRandom rng) {
		int p = e.peakPosition;
		if (p <= 0) { e.weeksCharted = 0; e.weeksInTopTen = 0; e.markets = regional ? rng.Range(1, 2) : 1; return; }
		int weeks = (int)Math.Round(4 + (100 - p) / 100.0 * 14 + rng.NextDouble() * 4);
		if (e.format == ReleaseFormat.Album) weeks = (int)Math.Round(weeks * 2.2);
		e.weeksCharted = weeks;
		e.weeksInTopTen = p <= 10 ? Math.Min(weeks, (int)Math.Round((11 - p) * 0.9 + rng.NextDouble() * 3)) : 0;
		e.markets = regional ? rng.Range(1, 3) : p <= 40 ? rng.Range(5, 7) : rng.Range(2, 4);
	}

	// ---- derivation ------------------------------------------------------------------------------

	/// <summary>The counters, summed in date order by the same rules the live chart handlers apply.</summary>
	private static void DeriveCounters(SimulatedArtist a, List<PublicReleaseEntry> history, IRandom rng) {
		a.totalReleases = history.Count;
		a.charted = a.top40Hits = a.top10Hits = a.numberOnes = a.weeksAtNumberOne = 0;
		a.consecutiveHits = a.consecutiveFlops = 0;
		foreach (PublicReleaseEntry e in history) {
			int p = e.peakPosition;
			if (p > 0) a.charted++;
			if (p is > 0 and <= 40) { a.top40Hits++; a.consecutiveHits++; a.consecutiveFlops = 0; }
			if (p is > 0 and <= 10) a.top10Hits++;
			if (p == 1) { a.numberOnes++; a.weeksAtNumberOne += Math.Max(1, Math.Min(e.weeksInTopTen, rng.Range(1, 5))); }
			if (p <= 0 || p > 60) { a.consecutiveFlops++; a.consecutiveHits = 0; }
			a.lastRunPeak = p is > 0 and <= 100 ? p : 0;
		}
	}

	/// <summary>Momentum is what the last two years did; reputation is the whole record. A former star keeps the name and loses the heat.</summary>
	private static void DeriveMomentumAndReputation(SimulatedArtist a, List<PublicReleaseEntry> history, int year) {
		static float Weight(int p) => p == 1 ? 1f : p is > 0 and <= 10 ? 0.6f : p is > 0 and <= 40 ? 0.3f : 0f;
		float recent = history.Where(e => e.year >= year - 2).Sum(e => Weight(e.peakPosition));
		a.momentum = Mathf.Clamp(0.10f + 0.22f * recent, 0.05f, 0.90f);
		float record = 1f - Mathf.Exp(-(a.numberOnes * 0.5f + a.top10Hits * 0.15f + a.top40Hits * 0.05f));
		a.reputation = Mathf.Clamp(0.25f + 0.70f * record, 0.20f, 0.97f);
	}

	/// <summary>
	/// Public recognition and the members' names, earned side by side through the live milestone and run-complete
	/// credits, with the live weekly decay between them, up to the first week of <paramref name="year"/>.
	/// </summary>
	private static void ReplayRecognition(SimulatedArtist a, List<PublicReleaseEntry> history, int year) {
		if (!ArtistRecognition.Observing) return;
		// --opening-group-fandom: a youth group's name is carried by its records, so between hits it fades on a
		// two-year half-life rather than a solo act's five. The members' own fame keeps the ordinary rate.
		bool youthGroup = OpeningCareers.IsYouthGroup(a);
		void Decay(int weeks) {
			ArtistRecognitionService.DecayActForWeeks(a, weeks);
			if (youthGroup && weeks > 0 && a.publicRecognition > 0f)
				a.publicRecognition *= (float)(Math.Pow(0.5, weeks / OpeningCareers.GroupRecognitionHalfLifeWeeks) /
					Math.Pow(ArtistRecognitionService.PublicRecognitionDecay, weeks));
		}
		int previousWeek = -1;
		foreach (IGrouping<int, PublicReleaseEntry> releaseYear in history.GroupBy(e => e.year)) {
			var sides = releaseYear.ToList();
			for (int i = 0; i < sides.Count; i++) {
				int week = (releaseYear.Key - 1900) * 52 + i * 52 / sides.Count;
				if (previousWeek >= 0) Decay(week - previousWeek);
				previousWeek = week;
				PublicReleaseEntry e = sides[i];
				int p = e.peakPosition;
				if (p <= 0) continue;
				ArtistRecognitionService.OnChartEntry(a);
				if (p <= 40) ArtistRecognitionService.OnTop40(a);
				if (p <= 10) ArtistRecognitionService.OnTop10(a);
				if (p == 1) ArtistRecognitionService.OnNumberOne(a);
				ArtistRecognitionService.CreditChartRun(a, p, e.weeksCharted, e.weeksInTopTen, e.markets);
			}
		}
		if (previousWeek >= 0) Decay(Math.Max(0, (year - 1900) * 52 - previousWeek));
	}

	/// <summary>Esteem the charts don't measure: the critics' favourites and the standard-bearers carry standing.</summary>
	private static void DeriveEsteem(SimulatedArtist a, Spec spec, IRandom rng) {
		(float standingMin, float standingMax, float acclaimMin, float acclaimMax) = spec.Archetype switch {
			OpeningCareerArchetype.AdultStandardBearer => (0.15f, 0.35f, 0.45f, 0.70f),
			OpeningCareerArchetype.CriticsFavourite => (0.10f, 0.30f, 0.55f, 0.85f),
			OpeningCareerArchetype.FormerStar => (0.05f, 0.15f, 0.30f, 0.55f),
			OpeningCareerArchetype.EstablishedHitmaker => (0.02f, 0.08f, 0.25f, 0.50f),
			OpeningCareerArchetype.RegionalName => (0.01f, 0.05f, 0.25f, 0.50f),
			_ => (0f, 0.04f, 0.15f, 0.40f),
		};
		ArtistRecognitionService.AddCulturalStanding(a, standingMin + (float)rng.NextDouble() * (standingMax - standingMin));
		a.criticalAcclaim = Mathf.Max(a.criticalAcclaim, acclaimMin + (float)rng.NextDouble() * (acclaimMax - acclaimMin));
	}

	public static string Describe(OpeningCareerArchetype archetype, CareerState rung) => archetype switch {
		OpeningCareerArchetype.AdultStandardBearer => rung == CareerState.Superstar ? "One of the great names of popular music" : "A long-established star",
		OpeningCareerArchetype.CurrentHitmaker => rung == CareerState.Superstar ? "The hottest act in the country" : "A current hitmaker",
		OpeningCareerArchetype.EstablishedHitmaker => "A proven hitmaker",
		OpeningCareerArchetype.FormerStar => "A former star past their peak",
		OpeningCareerArchetype.CriticsFavourite => "A musicians' musician the critics admire",
		OpeningCareerArchetype.RegionalName => "A regional favourite",
		OpeningCareerArchetype.CatalogVeteran => "A working contract act",
		_ => "An act",
	};
}
