using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --period-artist-type-mix (2026-12-01, SimTools/WriterSongStockDirective.md §10, "Follow-up"), off unless named.
/// The artist population's type mix follows the decade's chart instead of one fixed split (25/12/40/18/5). Off: unchanged.
///
/// Source: Billboard year-end Hot 100s, 1960–69. 1960–64 are ranked from the weekly charts by points; 1965–69 come from
/// the published year-end lists. Every act is classified by type. Shares are smoothed over three years. For 1960–61,
/// year-end shares sit close to the shares of all Hot 100 entries (solos 71% vs 67%).
/// The sim's types release and chart at about equal rates (wss104 funnel), so its population mix sets its chart mix.
///
/// An act charts about a year after it forms, so formation in year Y reads chart year Y+1. The opening pool (acts formed
/// in the 1950s that chart in 1960–61) reads 1960. Before 1960 the 1960 mix holds; after 1969 the 1969 mix holds. Draw
/// counts are unchanged: runtime formation still makes one roll, and the opening pool still makes one act per slot.
/// Only the per-type counts differ.
///
/// --period-orchestras (companion, needs the mix switch). Orchestras are their own type, split out of the band column,
/// where they otherwise sit folded in. The Hot 100 point share of orchestra-billed acts (Mancini, Faith, Kaempfert, Welk,
/// Vaughn, Costa, Rose, Caiola) is about 3% in 1960–61 and 1% by 1964. 1965–69 are extrapolated to under 1%.
/// Orchestras form only in <see cref="IsOrchestralGenre"/> genres, at an in-genre share q = O / F, where F is the
/// orchestral genres' share of formation. So the population total is O and the genre mix is unchanged:
///   - runtime: the genre is drawn first; one type roll picks Orchestra below q, else the five types over the rest;
///   - opening pool: exact type counts; an orchestra slot draws its genre over the orchestral genres only, and every other
///     slot draws with orchestral genres weighted by (1 − q).
/// Off: the band column keeps its orchestras, and both paths are byte-identical to the mix switch alone.
/// </summary>
public static class PeriodArtistTypeMix {
	public const string Switch = "--period-artist-type-mix";
	public const string OrchestraSwitch = "--period-orchestras";
	public const string FamilySwitch = "--period-family-type-mix";
	public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);
	/// <summary>--period-family-type-mix (needs the mix switch; turns orchestras on, which are one column of it).</summary>
	public static readonly bool FamilyEnabled = Enabled && SimulationArguments.Get().Contains(FamilySwitch);
	public static readonly bool OrchestrasEnabled = Enabled && (FamilyEnabled || SimulationArguments.Get().Contains(OrchestraSwitch));
	/// <summary>--period-type-mix-act-basis (needs the mix switch; 2026-12-01, WriterSongStockDirective.md §10 "entry
	/// trace"). The keyframes count each charting act once, not year-end entries, which weight repeat hitmakers: groups
	/// were mostly one-off chart acts (1960 groups .26 of charting acts against .19 of year-end entries). The sim's per-act
	/// charting rate is flat by type, so its population should match charting acts. Source and derivation:
	/// SimLogs/historical-yearend-1960-69/act_basis.py. Off: the year-end keyframes, unchanged.</summary>
	public const string ActBasisSwitch = "--period-type-mix-act-basis";
	public static readonly bool ActBasisEnabled = Enabled && SimulationArguments.Get().Contains(ActBasisSwitch);

	/// <summary>--period-type-mix-later-acts (needs the mix switch): the charting-act basis only for acts that sign after the
	/// opening. On every act it put vocal groups at 24-26% of 1960-62 Hot 100 records against 13-20% in history, because the
	/// opening rosters were already right; on none it left them at 13% in 1963 against 21%. Orchestras keep the year-end share.</summary>
	public const string LaterActsSwitch = "--period-type-mix-later-acts";
	public static readonly bool LaterActsEnabled = Enabled && !ActBasisEnabled && SimulationArguments.Get().Contains(LaterActsSwitch);
	/// <summary>True only while the opening rosters' own pool is being made.</summary>
	internal static bool MakingOpeningRosters { get; set; }

	public const int FirstYear = 1960;
	/// <summary>No orchestral genre is ever more than this share orchestras, however thin the genres run.</summary>
	public const float MaxInGenreOrchestraShare = .5f;
	// Per chart year: SoloMale, SoloFemale, Duo, VocalGroup, Band (orchestras included), Orchestra (part of Band).
	private static readonly float[][] Keyframes = {
		new[] { .575f, .135f, .055f, .160f, .075f, .030f }, // 1960
		new[] { .570f, .147f, .050f, .160f, .073f, .027f }, // 1961
		new[] { .510f, .147f, .047f, .217f, .080f, .020f }, // 1962
		new[] { .413f, .137f, .053f, .230f, .167f, .014f }, // 1963
		new[] { .307f, .117f, .063f, .217f, .297f, .010f }, // 1964
		new[] { .263f, .100f, .060f, .163f, .413f, .008f }, // 1965
		new[] { .247f, .100f, .060f, .133f, .460f, .006f }, // 1966
		new[] { .240f, .090f, .063f, .133f, .473f, .005f }, // 1967
		new[] { .252f, .077f, .050f, .136f, .485f, .004f }, // 1968
		new[] { .268f, .055f, .045f, .134f, .498f, .004f }, // 1969
	};
	// Charting-act basis, same columns. 1960–64: distinct acts by year of first new Hot 100 entry (weekly charts), split
	// within class (M:F, VG:B) by the year-end typing. 1965–69: year-end class shares × the mean 1960–64 ratio of act to
	// year-end share (solo 1.03, duo .93, group 1.31, orchestra 2.25), renormalised. Same three-year centred smoothing.
	private static readonly float[][] ActKeyframes = {
		new[] { .487f, .114f, .040f, .273f, .085f, .060f }, // 1960
		new[] { .479f, .123f, .045f, .269f, .085f, .052f }, // 1961
		new[] { .452f, .130f, .046f, .290f, .081f, .040f }, // 1962
		new[] { .441f, .152f, .053f, .224f, .129f, .030f }, // 1963
		new[] { .362f, .138f, .054f, .183f, .262f, .023f }, // 1964
		new[] { .297f, .116f, .051f, .142f, .394f, .017f }, // 1965
		new[] { .219f, .088f, .047f, .148f, .498f, .013f }, // 1966
		new[] { .209f, .078f, .050f, .147f, .516f, .011f }, // 1967
		new[] { .219f, .066f, .039f, .150f, .526f, .009f }, // 1968
		new[] { .233f, .048f, .036f, .148f, .536f, .009f }, // 1969
	};
	private static readonly ArtistType[] Order =
		{ ArtistType.SoloMale, ArtistType.SoloFemale, ArtistType.Duo, ArtistType.VocalGroup, ArtistType.Band };

	/// <summary>Easy Listening, Traditional Pop, Jazz, Latin and Classical: where a bandleader-arranger's orchestra formed.
	/// Soundtracks are a format here, not a genre.</summary>
	public static bool IsOrchestralGenre(Genre genre) => genre is Genre.EasyListening or Genre.TraditionalPop or
		Genre.Jazz or Genre.LatinPop or Genre.BossaNova or Genre.Classical;

	private static float[] Row(int chartYear) {
		float[][] table = ActBasisEnabled ? ActKeyframes : Keyframes;
		int i = Math.Clamp(chartYear - FirstYear, 0, table.Length - 1);
		if (!LaterActsEnabled || MakingOpeningRosters) return table[i];
		float[] act = (float[])ActKeyframes[i].Clone();
		act[4] += Keyframes[i][5] - act[5];   // the band column holds the orchestras
		act[5] = Keyframes[i][5];
		return act;
	}

	/// <summary>The normalised five-type shares for a chart year, in <see cref="Order"/>. With orchestras on, the band
	/// column is net of them.</summary>
	internal static float[] Shares(int chartYear) {
		float[] r = Row(chartYear);
		float[] k = r.Take(5).ToArray();
		if (OrchestrasEnabled) k[4] -= r[5];
		float total = k.Sum();
		return k.Select(x => x / total).ToArray();
	}

	/// <summary>The orchestra share of the whole population for a chart year (0 with orchestras off).</summary>
	internal static float OrchestraShare(int chartYear) {
		if (!OrchestrasEnabled) return 0f;
		float[] r = Row(chartYear);
		return r[5] / r.Take(5).Sum();
	}

	/// <summary>The in-genre orchestra share q = O / F, capped.</summary>
	internal static float InGenreOrchestraShare(float populationShare, float orchestralGenreShare) =>
		orchestralGenreShare <= 0f ? 0f : Math.Min(MaxInGenreOrchestraShare, populationShare / orchestralGenreShare);

	/// <summary>The type for one runtime formation in <paramref name="formationYear"/>, from a uniform roll in [0, 1).
	/// <paramref name="orchestralGenreShare"/> is F, read only with orchestras on and the genre orchestral.</summary>
	internal static ArtistType Pick(float roll, int formationYear, Genre genre = Genre.TraditionalPop, float orchestralGenreShare = 0f) {
		if (OrchestrasEnabled && IsOrchestralGenre(genre)) {
			float q = InGenreOrchestraShare(OrchestraShare(formationYear + 1), orchestralGenreShare);
			if (roll < q) return ArtistType.Orchestra;
			roll = (roll - q) / (1f - q);
		}
		float[] s = Shares(formationYear + 1);
		for (int i = 0; i < s.Length; i++) { roll -= s[i]; if (roll < 0f) return Order[i]; }
		return Order[^1];
	}

	/// <summary>Opening-pool counts by type that sum exactly to <paramref name="count"/> (largest remainder).
	/// Orchestra is 0 with orchestras off.</summary>
	internal static (int soloMale, int soloFemale, int duo, int vocalGroup, int band, int orchestra) OpeningCounts(int count, int year) {
		float o = OrchestraShare(year);
		float[] s = Shares(year).Select(x => x * (1f - o)).Append(o).ToArray();
		int[] n = s.Select(x => (int)Math.Floor(x * count)).ToArray();
		int left = count - n.Sum();
		foreach (int i in Enumerable.Range(0, s.Length).OrderByDescending(i => s[i] * count - n[i]).ThenBy(i => i).Take(left)) n[i]++;
		return (n[0], n[1], n[2], n[3], n[4], n[5]);
	}

	/// <summary>
	/// One opening-pool genre roll over a cumulative band table, reweighted so the pool's genre mix is unchanged by
	/// orchestras: an orchestra reads the orchestral genres only, and anyone else reads them at (1 − q).
	/// </summary>
	internal static Genre OpeningGenre(float roll, IReadOnlyList<(float Upper, Genre Genre)> bands, bool orchestra, float q) {
		var weights = new List<(float W, Genre G)>(bands.Count);
		float lower = 0f;
		foreach ((float upper, Genre g) in bands) {
			float w = upper - lower; lower = upper;
			bool orch = IsOrchestralGenre(g);
			weights.Add((orchestra ? (orch ? w : 0f) : (orch ? w * (1f - q) : w), g));
		}
		float total = weights.Sum(x => x.W);
		if (total <= 0f) return bands[^1].Genre;
		float target = roll * total;
		foreach ((float w, Genre g) in weights) { if (w <= 0f) continue; target -= w; if (target < 0f) return g; }
		return weights.Last(x => x.W > 0f).G;
	}

	// ================================================================ --period-family-type-mix
	// Type depends on the genre's family. Source: the same year-end lists, every act tagged by family at the record
	// that charted (SimLogs/historical-yearend-1960-69/ye_families.py; WriterSongStockDirective.md §10). The tables are
	// P(type | family) in chart entries for 1960–62, 1963–65 and 1966–69, centred on chart years 1961, 1964 and 1967.5
	// and linearly interpolated between them. Pop is split, because its genres split on type: ADULT is Traditional Pop
	// and Easy Listening, YOUTH is the rest of the Pop family.
	// These shares are affinities, not final draws. Each year a per-type multiplier is solved by iterative proportional
	// fitting, so the population total of each type still matches the year's chart mix above, while the split across
	// genres follows the table. The draw counts are the same as under the mix switch alone:
	//   - runtime: the genre first, then one roll over that genre's row;
	//   - opening pool: exact type counts, and each slot's one genre roll weighted by w_g × P(type | g), which keeps
	//     the pool's genre mix exact.
	// The orchestra column is zero outside IsOrchestralGenre. Each non-orchestra entry gets +.005.
	// Genre rows from off-chart censuses override family rows where the year-end sample is thin.
	public enum TypeFamily { Adult, Youth, Rock, RhythmSoul, Country, Folk, Neutral }
	private const float AffinityFloor = .005f;
	private static readonly float[] JazzAffinity = { .70f, .01f, .12f, 0f, .11f, .05f };
	/// <summary>--women-by-genre: how the soloists of these genres split between men and women. The country row counts pop hits by
	/// country acts, 13 of 21 of them Brenda Lee's; women had 14% of the year-end country chart in 1962 and 10% in 1963. The jazz and
	/// Latin rows left almost no women at all (Ella Fitzgerald, Sarah Vaughan, Nancy Wilson; Celia Cruz, La Lupe). The jazz and Latin
	/// shares are judgement. Fitting the year's whole mix roughly doubles what is written here, and moves the women to other genres.</summary>
	public const string WomenSwitch = "--women-by-genre";
	public static readonly bool WomenEnabled = SimulationArguments.Get().Contains(WomenSwitch);
	private static (float Men, float Women)? Soloists(Genre genre) => genre switch {
		Genre.Country => (.91f, .05f),
		Genre.Jazz or Genre.BossaNova => (.65f, .06f),
		Genre.LatinPop or Genre.TexMex or Genre.Boogaloo => (.72f, .03f),
		_ => null
	};
	private static readonly float[] LatinAffinity = { .74f, .01f, .01f, 0f, .08f, .15f };
	// Revue and children's casts fall outside the model's artist types.
	private static readonly Dictionary<Genre, float[]> GenreAffinity = new() {
		[Genre.Jazz] = JazzAffinity,
		[Genre.BossaNova] = JazzAffinity,
		[Genre.Classical] = new[] { .14f, .05f, .02f, 0f, 0f, .79f },
		[Genre.Comedy] = new[] { .73f, .02f, .23f, 0f, 0f, 0f },
		[Genre.Childrens] = new[] { .63f, .15f, .05f, .08f, 0f, 0f },
		[Genre.Blues] = new[] { .90f, .08f, .005f, 0f, .02f, 0f },
		[Genre.LatinPop] = LatinAffinity,
		[Genre.TexMex] = LatinAffinity,
		[Genre.Boogaloo] = LatinAffinity,
	};
	// [family][period] -> M, F, D, VG, B, O
	private static readonly float[][][] FamilyAffinity = {
		new[] { new[] { .48f, .25f, .08f, .02f, .02f, .15f }, new[] { .65f, .18f, .00f, .00f, .02f, .15f }, new[] { .43f, .20f, .03f, .20f, .00f, .13f } }, // Adult
		new[] { new[] { .64f, .11f, .11f, .12f, .02f, 0f }, new[] { .24f, .20f, .14f, .24f, .17f, 0f }, new[] { .18f, .10f, .04f, .08f, .60f, 0f } },   // Youth
		new[] { new[] { .75f, .00f, .00f, .03f, .22f, 0f }, new[] { .20f, .00f, .00f, .00f, .80f, 0f }, new[] { .10f, .00f, .00f, .00f, .90f, 0f } },   // Rock
		new[] { new[] { .54f, .08f, .00f, .36f, .02f, 0f }, new[] { .28f, .10f, .07f, .53f, .03f, 0f }, new[] { .42f, .07f, .09f, .31f, .11f, 0f } },   // R&B/soul
		new[] { new[] { .54f, .42f, .00f, .02f, .02f, 0f }, new[] { .54f, .42f, .00f, .02f, .02f, 0f }, new[] { .54f, .42f, .00f, .02f, .02f, 0f } },   // Country (decade)
		new[] { new[] { .29f, .03f, .11f, .57f, .00f, 0f }, new[] { .31f, .00f, .00f, .46f, .23f, 0f }, new[] { .32f, .05f, .21f, .26f, .16f, 0f } },   // Folk
		new[] { new[] { .2f, .2f, .2f, .2f, .2f, 0f }, new[] { .2f, .2f, .2f, .2f, .2f, 0f }, new[] { .2f, .2f, .2f, .2f, .2f, 0f } },                   // Neutral
	};
	private static readonly float[] PeriodCentres = { 1961f, 1964f, 1967.5f };
	/// <summary>The six types in the order of every six-wide row here.</summary>
	internal static readonly ArtistType[] Order6 =
		{ ArtistType.SoloMale, ArtistType.SoloFemale, ArtistType.Duo, ArtistType.VocalGroup, ArtistType.Band, ArtistType.Orchestra };

	internal static TypeFamily FamilyOf(Genre genre, int year) {
		if (genre is Genre.TraditionalPop or Genre.EasyListening) return TypeFamily.Adult;
		GenreFamily family;
		try { family = GenreCatalog.Get(GenreCatalog.MapLegacy(genre, year)).Family; }
		catch (KeyNotFoundException) { return TypeFamily.Neutral; }
		return family switch {
			GenreFamily.Pop => TypeFamily.Youth,
			GenreFamily.Rock => TypeFamily.Rock,
			GenreFamily.RhythmAndSoul or GenreFamily.Gospel or GenreFamily.Blues => TypeFamily.RhythmSoul,
			GenreFamily.Country => TypeFamily.Country,
			GenreFamily.Folk => TypeFamily.Folk,
			_ => TypeFamily.Neutral
		};
	}

	/// <summary>A genre's six-wide affinity row for a chart year: interpolated, floored, orchestras only where orchestral.</summary>
	internal static float[] Affinity(Genre genre, int chartYear) {
		float[] row = GenreAffinity.TryGetValue(genre, out float[] affinity)
			? (float[])affinity.Clone()
			: InterpolateFamilyAffinity(FamilyAffinity[(int)FamilyOf(genre, chartYear)], chartYear);
		if (WomenEnabled && Soloists(genre) is var (men, women)) (row[0], row[1]) = (men, women);
		for (int k = 0; k < 5; k++) row[k] += AffinityFloor;
		if (!IsOrchestralGenre(genre)) row[5] = 0f;
		return row;
	}

	private static float[] InterpolateFamilyAffinity(float[][] periods, float year) {
		if (year <= PeriodCentres[0]) return (float[])periods[0].Clone();
		if (year >= PeriodCentres[2]) return (float[])periods[2].Clone();
		int i = year < PeriodCentres[1] ? 0 : 1;
		float t = (year - PeriodCentres[i]) / (PeriodCentres[i + 1] - PeriodCentres[i]);
		var row = new float[6];
		for (int k = 0; k < row.Length; k++) row[k] = periods[i][k] + (periods[i + 1][k] - periods[i][k]) * t;
		return row;
	}

	/// <summary>The six-wide population target for a chart year: the five-type mix net of orchestras, then orchestras.</summary>
	internal static float[] Targets(int chartYear) {
		float o = OrchestraShare(chartYear);
		return Shares(chartYear).Select(x => x * (1f - o)).Append(o).ToArray();
	}

	/// <summary>
	/// Per-type multipliers m so that Σ_g w_g · P(k | g) = target_k, with P(k | g) ∝ a_gk · m_k. Iterative proportional
	/// fitting from m = 1; the rows' own normalisation is the other margin. Pure: no RNG.
	/// </summary>
	internal static float[] Rake(IReadOnlyList<(float W, float[] A)> cells, float[] target, int iterations = 60) {
		float[] m = Enumerable.Repeat(1f, 6).ToArray();
		float totalW = cells.Sum(c => c.W);
		if (totalW <= 0f) return m;
		for (int it = 0; it < iterations; it++) {
			var got = new float[6];
			foreach ((float w, float[] a) in cells) {
				float z = 0f; for (int k = 0; k < 6; k++) z += a[k] * m[k];
				if (z <= 0f) continue;
				for (int k = 0; k < 6; k++) got[k] += w / totalW * a[k] * m[k] / z;
			}
			for (int k = 0; k < 6; k++) if (got[k] > 0f && target[k] > 0f) m[k] *= target[k] / got[k];
		}
		return m;
	}

	/// <summary>P(type | genre) as a six-wide row.</summary>
	internal static float[] Conditional(float[] a, float[] m) {
		var p = new float[6]; float z = 0f;
		for (int k = 0; k < 6; k++) { p[k] = a[k] * m[k]; z += p[k]; }
		for (int k = 0; k < 6; k++) p[k] = z > 0f ? p[k] / z : 0f;
		return p;
	}

	/// <summary>The runtime type for one formation of <paramref name="primary"/>, given this draw's supply weights.</summary>
	internal static ArtistType PickByFamily(float roll, int formationYear, Genre primary, IReadOnlyList<(Genre G, float W)> supply) {
		int chartYear = formationYear + 1;
		var cells = supply.Select(s => (s.W, Affinity(s.G, chartYear))).ToList();
		float[] p = Conditional(Affinity(primary, chartYear), Rake(cells, Targets(chartYear)));
		for (int k = 0; k < 6; k++) { roll -= p[k]; if (roll < 0f) return Order6[k]; }
		return Order6[Array.FindLastIndex(p, x => x > 0f)];
	}

	/// <summary>The opening pool's solved conditionals over a cumulative band table: one row per band entry.</summary>
	internal static float[][] OpeningConditionals(IReadOnlyList<(float Upper, Genre Genre)> bands, int year) {
		var cells = new List<(float, float[])>(bands.Count);
		float lower = 0f;
		foreach ((float upper, Genre g) in bands) { cells.Add((upper - lower, Affinity(g, year))); lower = upper; }
		float[] m = Rake(cells, Targets(year));
		return cells.Select(c => Conditional(c.Item2, m)).ToArray();
	}

	/// <summary>One opening-pool genre roll for a slot of type index <paramref name="k"/>: weight w_g × P(k | g).</summary>
	internal static Genre OpeningGenreByFamily(float roll, IReadOnlyList<(float Upper, Genre Genre)> bands, float[][] conditionals, int k) {
		float lower = 0f, total = 0f;
		var w = new float[bands.Count];
		for (int i = 0; i < bands.Count; i++) { w[i] = (bands[i].Upper - lower) * conditionals[i][k]; lower = bands[i].Upper; total += w[i]; }
		if (total <= 0f) return bands[^1].Genre;
		float target = roll * total;
		int last = 0;
		for (int i = 0; i < bands.Count; i++) { if (w[i] <= 0f) continue; last = i; target -= w[i]; if (target < 0f) return bands[i].Genre; }
		return bands[last].Genre;
	}

	/// <summary>F for a cumulative band table: the orchestral genres' share of it.</summary>
	internal static float OrchestralShareOf(IReadOnlyList<(float Upper, Genre Genre)> bands) {
		float lower = 0f, f = 0f;
		foreach ((float upper, Genre g) in bands) { if (IsOrchestralGenre(g)) f += upper - lower; lower = upper; }
		return f / Math.Max(1e-6f, bands[^1].Upper);
	}
}
