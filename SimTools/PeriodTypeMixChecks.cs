using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// --period-type-mix-check (SimTools/WriterSongStockDirective.md §10): the family type mix's pure parts.
/// Raking hits the year's type totals, the table's structure survives it, orchestras stay in orchestral genres, and
/// the opening pool's genre-weighted draw keeps the genre mix. Pure functions only: no world, no RNG stream.
/// </summary>
public static class PeriodTypeMixChecks {
	public static void Run() {
		int checks = 0;
		void Check(bool value, string message) { if (!value) throw new InvalidOperationException("PERIOD_TYPE_MIX_CHECK failed: " + message); checks++; }
		int K(ArtistType t) => Array.IndexOf(PeriodArtistTypeMix.Order6, t);
		bool on = PeriodArtistTypeMix.FamilyEnabled;

		// Families.
		Check(PeriodArtistTypeMix.FamilyOf(Genre.TraditionalPop, 1960) == PeriodArtistTypeMix.TypeFamily.Adult, "Traditional Pop is Adult");
		Check(PeriodArtistTypeMix.FamilyOf(Genre.TeenPop, 1960) == PeriodArtistTypeMix.TypeFamily.Youth, "Teen Pop is Youth");
		Check(PeriodArtistTypeMix.FamilyOf(Genre.RockAndRoll, 1960) == PeriodArtistTypeMix.TypeFamily.Rock, "Rock and Roll is Rock");
		Check(PeriodArtistTypeMix.FamilyOf(Genre.DooWop, 1960) == PeriodArtistTypeMix.TypeFamily.RhythmSoul, "Doo-wop is R&B/soul");

		// Genre overrides and period folk rows are checked before raking can mask them.
		foreach (var (genre, type, expected) in new[] {
			(Genre.Jazz, ArtistType.Orchestra, .05f), (Genre.BossaNova, ArtistType.Duo, .125f),
			(Genre.Classical, ArtistType.Orchestra, .79f), (Genre.Comedy, ArtistType.Duo, .235f),
			(Genre.Childrens, ArtistType.VocalGroup, .085f), (Genre.Blues, ArtistType.VocalGroup, .005f),
			(Genre.LatinPop, ArtistType.Orchestra, .15f), (Genre.TexMex, ArtistType.SoloMale, PeriodArtistTypeMix.WomenEnabled ? .725f : .745f),
			(Genre.Boogaloo, ArtistType.Band, .085f),
		}) {
			Check(Math.Abs(PeriodArtistTypeMix.Affinity(genre, 1960)[K(type)] - expected) < 1e-6f,
				$"{genre}: genre-specific {type} affinity");
		}
		foreach (var (year, expected) in new[] { (1961, .005f), (1964, .235f), (1968, .165f) }) {
			Check(Math.Abs(PeriodArtistTypeMix.Affinity(Genre.Folk, year)[K(ArtistType.Band)] - expected) < 1e-6f,
				$"{year}: period folk band affinity");
		}

		// Orchestras only where orchestral.
		foreach (Genre g in Enum.GetValues<Genre>())
			Check((PeriodArtistTypeMix.Affinity(g, 1962)[5] > 0f) == PeriodArtistTypeMix.IsOrchestralGenre(g), $"{g}: orchestra affinity iff orchestral");

		// A synthetic pool: a 1960-like genre mix.
		var genres = new (Genre G, float W)[] {
			(Genre.TraditionalPop, .10f), (Genre.EasyListening, .05f), (Genre.TeenPop, .11f), (Genre.RockAndRoll, .17f),
			(Genre.RnB, .15f), (Genre.DooWop, .04f), (Genre.Soul, .09f), (Genre.Country, .07f), (Genre.Folk, .06f),
			(Genre.Jazz, .05f), (Genre.Classical, .03f), (Genre.LatinPop, .01f), (Genre.Comedy, .01f) };
		foreach (int year in new[] { 1960, 1963, 1966, 1969 }) {
			var cells = genres.Select(x => (x.W, PeriodArtistTypeMix.Affinity(x.G, year))).ToList();
			float[] target = PeriodArtistTypeMix.Targets(year);
			float[] m = PeriodArtistTypeMix.Rake(cells, target);
			float totalW = genres.Sum(x => x.W);
			var got = new float[6];
			foreach (var c in cells) { float[] p = PeriodArtistTypeMix.Conditional(c.Item2, m); for (int k = 0; k < 6; k++) got[k] += c.W / totalW * p[k]; }
			for (int k = 0; k < 6; k++) Check(Math.Abs(got[k] - target[k]) < .002f, $"{year}: raked {PeriodArtistTypeMix.Order6[k]} {got[k]:0.000} vs target {target[k]:0.000}");
			Check(Math.Abs(target.Sum() - 1f) < 1e-4f, $"{year}: targets sum to 1");
			float[] rock = PeriodArtistTypeMix.Conditional(PeriodArtistTypeMix.Affinity(Genre.RockAndRoll, year), m);
			float[] adult = PeriodArtistTypeMix.Conditional(PeriodArtistTypeMix.Affinity(Genre.TraditionalPop, year), m);
			float[] doo = PeriodArtistTypeMix.Conditional(PeriodArtistTypeMix.Affinity(Genre.DooWop, year), m);
			Check(rock[K(ArtistType.Band)] > target[K(ArtistType.Band)], $"{year}: rock forms bands above the total share");
			Check(adult[K(ArtistType.Band)] < target[K(ArtistType.Band)], $"{year}: adult pop forms bands below it");
			Check(doo[K(ArtistType.VocalGroup)] > target[K(ArtistType.VocalGroup)], $"{year}: doo-wop forms vocal groups above it");
			Check(rock[K(ArtistType.Orchestra)] == 0f, $"{year}: rock forms no orchestras");
			GD.Print($"PERIOD_TYPE_MIX year={year} rockB={rock[K(ArtistType.Band)]:0.00} adultB={adult[K(ArtistType.Band)]:0.00} " +
				$"dooVG={doo[K(ArtistType.VocalGroup)]:0.00} adultO={adult[K(ArtistType.Orchestra)]:0.00} target=[{string.Join(",", target.Select(x => x.ToString("0.000")))}]");
		}

		// Opening pool: type counts × P(g | type) reproduce the genre table.
		float lower = 0f;
		var bands = new List<(float Upper, Genre Genre)>();
		foreach (var x in genres) { lower += x.W; bands.Add((lower, x.G)); }
		float[][] cond = PeriodArtistTypeMix.OpeningConditionals(bands, 1960);
		float[] t60 = PeriodArtistTypeMix.Targets(1960);
		var genreMass = new float[bands.Count];
		for (int k = 0; k < 6; k++) {
			float prev = 0f, z = 0f; var w = new float[bands.Count];
			for (int i = 0; i < bands.Count; i++) { w[i] = (bands[i].Upper - prev) * cond[i][k]; prev = bands[i].Upper; z += w[i]; }
			if (z > 0f) for (int i = 0; i < bands.Count; i++) genreMass[i] += t60[k] * w[i] / z;
		}
		for (int i = 0; i < bands.Count; i++)
			Check(Math.Abs(genreMass[i] - genres[i].W / bands[^1].Upper) < .003f, $"opening: {genres[i].G} keeps its share ({genreMass[i]:0.000})");
		Check(PeriodArtistTypeMix.OpeningGenreByFamily(.5f, bands, cond, K(ArtistType.Orchestra)) is var og && PeriodArtistTypeMix.IsOrchestralGenre(og),
			"opening: an orchestra slot draws an orchestral genre");

		// --period-type-mix-act-basis: the targets are the charting-act keyframes (1960: groups .298, solos .601, orchestras
		// .060 of the population); off, the year-end ones (groups .205, solos .710).
		if (PeriodArtistTypeMix.OrchestrasEnabled) {
			// --period-type-mix-later-acts: the opening rosters keep the year-end basis; everybody after them has more groups.
			PeriodArtistTypeMix.MakingOpeningRosters = true;
			float[] y60 = PeriodArtistTypeMix.Targets(1960);
			PeriodArtistTypeMix.MakingOpeningRosters = false;
			float[] later = PeriodArtistTypeMix.Targets(1960);
			Check(PeriodArtistTypeMix.LaterActsEnabled ? later[3] > y60[3] + .08f && Math.Abs(later[5] - y60[5]) < .002f && later[4] < y60[4] + .03f
				: later.SequenceEqual(y60), $"1960 vocal groups: {y60[3]:0.000} of the opening rosters, {later[3]:0.000} of later acts");
			float solos = y60[0] + y60[1], groups = y60[3] + y60[4];
			bool act = PeriodArtistTypeMix.ActBasisEnabled;
			Check(Math.Abs(solos - (act ? .601f : .710f)) < .002f, $"1960 solo target {solos:0.000} ({(act ? "act" : "year-end")} basis)");
			Check(Math.Abs(groups - (act ? .298f : .205f)) < .002f, $"1960 group target {groups:0.000} ({(act ? "act" : "year-end")} basis)");
			Check(Math.Abs(y60[5] - (act ? .060f : .030f)) < .001f, $"1960 orchestra target {y60[5]:0.000}");
			Check(Math.Abs(y60.Sum() - 1f) < 1e-4f, "1960 targets sum to 1");
		}

		GD.Print($"PERIOD_TYPE_MIX_CHECK passed {checks} checks (family switch {(on ? "on" : "off")}, act basis {(PeriodArtistTypeMix.ActBasisEnabled ? "on" : "off")})");
	}
}
