using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Demographic exposure cells (SimTools/StationTrackRecordDesign.md, "Design for review: fame from per-cell exposure").
/// A cell is region x birth cohort x sex x race x urban, with its 1960 persons from Data/BuyerPopulationCells1960.csv
/// summed over heritage (<see cref="Rows1960"/>, generated). Exposure is computed on these cells; the taste segment is an
/// output of who the people are, not the cell.
///
/// Taste (answer 4): a prior affinity A[d, s] from demographics to segments, raked per region by iterative proportional
/// fitting to the region's persons (rows) and its existing segment capacities (columns). The result M[d, s] is persons
/// in cell d with taste s; it keeps the region's population and its genre balance exactly. It is used to listen
/// (segment -> format) and to roll a cell's knowledge up to the ledger's region x segment x cohort view.
///
/// Listening (answer 1): hours of radio a day by age in the current year, sex and race; under-12s hear through the
/// household, which is not built yet, so they hear nothing here. Time of day and the night pass are later slices.
/// </summary>
internal static partial class DemographicCells {
	internal const int Sexes = 2, Races = 3, Urbans = 2, Religions = 9;
	internal const int PerRegion = FanCohorts.Count * Sexes * Races * Urbans;
	internal static readonly string[] SexKeys = { "female", "male" };
	internal static readonly string[] RaceKeys = { "black", "other", "white" };
	internal static readonly string[] UrbanKeys = { "rural", "urban" };
	internal static readonly string[] ReligionKeys = {
		"baptist", "methodist", "lutheran", "presbyterian", "other_protestant",
		"catholic", "jewish", "other_religion", "no_religion"
	};
	/// <summary>Segments in the ledger's order (enum names, ordinal-sorted).</summary>
	internal static readonly AudienceSegment[] Segments = Enum.GetNames(typeof(AudienceSegment))
		.OrderBy(s => s, StringComparer.Ordinal).Select(Enum.Parse<AudienceSegment>).ToArray();

	/// <summary>Three engagement tiers (answer 5): Heavy 20%, Moderate 50%, Light 30%.</summary>
	internal const int Tiers = 3;
	internal static readonly double[] TierShare = { .2, .5, .3 };
	/// <summary>Music-radio channel weight per tier (answer 5); .2 x 2.3 + .5 x .92 + .3 x .27 = 1.</summary>
	internal static readonly double[] RadioTierWeight = { 2.3, .92, .27 };

	internal readonly struct Cell {
		public readonly int Cohort, Sex, Race, Urban;
		public readonly double Persons, Latin;
		// Imputed 1960 religion shares (sum to ~1), carried over from BuyerPopulationCells1960.csv for Outcry and historical reactions.
		public readonly double Baptist, Methodist, Lutheran, Presbyterian, OtherProtestant, Catholic, Jewish, OtherReligion, NoReligion;
		public Cell(int cohort, int sex, int race, int urban, double persons, double latin,
			double baptist = 0, double methodist = 0, double lutheran = 0, double presbyterian = 0, double otherProtestant = 0,
			double catholic = 0, double jewish = 0, double otherReligion = 0, double noReligion = 0) {
			Cohort = cohort; Sex = sex; Race = race; Urban = urban; Persons = persons; Latin = latin;
			Baptist = baptist; Methodist = methodist; Lutheran = lutheran; Presbyterian = presbyterian;
			OtherProtestant = otherProtestant; Catholic = catholic; Jewish = jewish;
			OtherReligion = otherReligion; NoReligion = noReligion;
		}
		public double ReligionShare(int index) => index switch {
			0 => Baptist, 1 => Methodist, 2 => Lutheran, 3 => Presbyterian, 4 => OtherProtestant,
			5 => Catholic, 6 => Jewish, 7 => OtherReligion, 8 => NoReligion,
			_ => throw new ArgumentOutOfRangeException(nameof(index))
		};
	}

	internal static int ReligionIndex(string key) => Array.IndexOf(ReligionKeys, key);

	private static Dictionary<string, Cell[]> cells;

	internal static int Index(int cohort, int sex, int race, int urban) => ((cohort * Sexes + sex) * Races + race) * Urbans + urban;

	/// <summary>A region's cells, indexed by <see cref="Index"/>; null for a region outside the table.</summary>
	internal static Cell[] For(string regionId) {
		if (cells == null) Build();
		return regionId != null && cells.TryGetValue(regionId, out var c) ? c : null;
	}

	private static void Build() {
		cells = new Dictionary<string, Cell[]>(StringComparer.Ordinal);
		foreach (var row in Rows1960) {
			int cohort = Array.IndexOf(FanCohorts.Labels, row.Cohort), sex = Array.IndexOf(SexKeys, row.Sex),
				race = Array.IndexOf(RaceKeys, row.Race), urban = Array.IndexOf(UrbanKeys, row.Urban);
			if (cohort < 0 || sex < 0 || race < 0 || urban < 0) throw new InvalidOperationException("Unknown demographic cell key in Rows1960.");
			if (!cells.TryGetValue(row.Region, out var list)) cells[row.Region] = list = new Cell[PerRegion];
			list[Index(cohort, sex, race, urban)] = new Cell(cohort, sex, race, urban, row.Persons, row.Latin,
				row.Baptist, row.Methodist, row.Lutheran, row.Presbyterian, row.OtherProtestant,
				row.Catholic, row.Jewish, row.OtherReligion, row.NoReligion);
		}
	}

	/// <summary>Mean of f(age) over a cohort's single birth years in a year.</summary>
	private static double OverBand(int cohort, int year, Func<double, double> f) {
		double sum = 0;
		int n = FanCohorts.BirthLast[cohort] - FanCohorts.BirthFirst[cohort] + 1;
		for (int b = FanCohorts.BirthFirst[cohort]; b <= FanCohorts.BirthLast[cohort]; b++) sum += f(year - b);
		return sum / n;
	}

	/// <summary>Radio hours a day per person (answer 1, provisional): teen girls 2.3 rising to 3.0 by 1964, teen boys
	/// 1.9 to 2.6, women 20-49 2.4, men 1.8, 50 and over 1.5; Black cells x 1.4. Under 12: 0 (household, not built).</summary>
	internal static double Hours(in Cell cell, int year) => HoursTable(year)[(cell.Cohort * Sexes + cell.Sex) * Races + cell.Race];

	private static readonly Dictionary<int, double[]> hoursByYear = new();

	/// <summary>Cached Hours(cell, year) indexed by cellIndex / Urbans = (cohort * Sexes + sex) * Races + race.</summary>
	internal static double[] HoursTable(int year) {
		if (hoursByYear.TryGetValue(year, out var table)) return table;
		table = new double[FanCohorts.Count * Sexes * Races];
		double ramp = Math.Clamp((year - 1960) / 4d, 0, 1);
		for (int c = 0; c < FanCohorts.Count; c++) {
			for (int sex = 0; sex < Sexes; sex++) {
				bool female = sex == 0;
				double h = OverBand(c, year, age =>
					age < 12 ? 0
					: age < 20 ? (female ? 2.3 + .7 * ramp : 1.9 + .7 * ramp)
					: age < 50 ? (female ? 2.4 : 1.8)
					: 1.5);
				for (int race = 0; race < Races; race++)
					table[(c * Sexes + sex) * Races + race] = race == 0 ? h * 1.4 : h;
			}
		}
		hoursByYear[year] = table;
		return table;
	}

	private static readonly Dictionary<int, bool[]> youthCohortByYear = new();

	/// <summary>Whether each cohort's mid-age is under 20 in <paramref name="year"/> (156-week forget half-life vs 277).</summary>
	internal static bool[] YouthCohorts(int year) {
		if (youthCohortByYear.TryGetValue(year, out var table)) return table;
		table = new bool[FanCohorts.Count];
		for (int c = 0; c < FanCohorts.Count; c++) table[c] = AudienceLedger.MidAge(c, year) < 20;
		youthCohortByYear[year] = table;
		return table;
	}

	/// <summary>Weeks for half of a cell's knowledge of a name to fade: youth forget faster (provisional).</summary>
	internal static double ForgetHalfLife(in Cell cell, int year) => AudienceLedger.MidAge(cell.Cohort, year) < 20 ? 156 : 277;

	/// <summary>Age group for telemetry: 0 under 12, 1 12-19, 2 20-29, 3 30 and over (cohort mid-age).</summary>
	internal static int AgeGroup(int cohort, int year) {
		double age = AudienceLedger.MidAge(cohort, year);
		return age < 12 ? 0 : age < 20 ? 1 : age < 30 ? 2 : 3;
	}

	private static double Trap(double x, double a, double b, double c, double d) =>
		x <= a || x >= d ? 0 : x < b ? (x - a) / (b - a) : x <= c ? 1 : (d - x) / (d - c);

	private static readonly HashSet<string> CountryRegions = new(StringComparer.Ordinal) { "deepsouth", "greatplains", "southwest", "rockies" };

	/// <summary>Prior affinity of a cell for a segment (answer 4, authored, relative). Race weights R&amp;B and gospel;
	/// rural, white, Southern and Western weight country; older cohorts weight MOR; Youth is a taste held by the young.
	/// Floored so every segment is reachable and the rake converges.</summary>
	internal static double Prior(in Cell cell, AudienceSegment segment, string regionId, int year) {
		bool black = cell.Race == 0, white = cell.Race == 2, urban = cell.Urban == 1;
		double v = segment switch {
			AudienceSegment.MainstreamAM => 1,
			AudienceSegment.Youth => OverBand(cell.Cohort, year, a => 2 * Trap(a, 10, 13, 19, 32)),
			AudienceSegment.AdultMOR => OverBand(cell.Cohort, year, a => Trap(a, 18, 28, 999, 999)) * (black ? .5 : 1),
			AudienceSegment.UrbanRnB => (black ? 3 : white ? .15 + .25 * OverBand(cell.Cohort, year, a => Trap(a, 11, 13, 22, 30)) : .3) * (urban ? 1.3 : 1),
			AudienceSegment.CountryWestern => (white ? (urban ? .6 : 2) : black ? .2 : .4) * (CountryRegions.Contains(regionId) ? 1.5 : 1)
				* OverBand(cell.Cohort, year, a => Trap(a, 10, 15, 999, 999)),
			AudienceSegment.GospelChurch => (black ? 2.5 : white && (regionId == "deepsouth" || !urban) ? .5 : .15)
				* OverBand(cell.Cohort, year, a => Trap(a, 10, 15, 999, 999)),
			AudienceSegment.RegionalLatin => .02 + 4 * cell.Latin,
			AudienceSegment.JazzHiFiClassical => (urban ? 1 : .3) * OverBand(cell.Cohort, year, a => Trap(a, 16, 25, 999, 999)),
			AudienceSegment.CollegeFolk => (urban ? 1 : .5) * OverBand(cell.Cohort, year, a => Trap(a, 16, 18, 24, 30)),
			AudienceSegment.UndergroundFM => OverBand(cell.Cohort, year, a => Trap(a, 14, 17, 26, 34)),
			AudienceSegment.FamilyChildrens => OverBand(cell.Cohort, year, a => Trap(a, 21, 25, 42, 55)),
			_ => 1,
		};
		return Math.Max(.01, v);
	}

	internal const int RakePasses = 20;
	private static readonly Dictionary<(string, int), double[,]> rakes = new();

	/// <summary>Persons in each cell with each taste, [cell, segment] in <see cref="Segments"/> order, raked so rows sum to
	/// the cell's persons and columns to the region's segment capacity shares x its persons. Cached per region and year.</summary>
	internal static double[,] Raked(MarketRegion region, int year) {
		var key = (region.regionId, year);
		if (rakes.TryGetValue(key, out var m)) return m;
		var cs = For(region.regionId);
		int ns = Segments.Length;
		m = new double[PerRegion, ns];
		if (cs == null) return rakes[key] = m;
		var cap = ArtistFanbase.Capacity(region, year, store: false);
		double persons = cs.Sum(c => c.Persons);
		var col = new double[ns];
		double capTotal = 0;
		for (int s = 0; s < ns; s++) capTotal += col[s] = Math.Max(0, cap.GetValueOrDefault(Segments[s].ToString()));
		for (int s = 0; s < ns; s++) col[s] = capTotal > 0 ? col[s] / capTotal * persons : persons / ns;
		for (int d = 0; d < PerRegion; d++) for (int s = 0; s < ns; s++)
			m[d, s] = cs[d].Persons * Prior(cs[d], Segments[s], region.regionId, year);
		for (int pass = 0; pass < RakePasses; pass++) {
			for (int d = 0; d < PerRegion; d++) {
				double row = 0;
				for (int s = 0; s < ns; s++) row += m[d, s];
				if (row > 0) for (int s = 0; s < ns; s++) m[d, s] *= cs[d].Persons / row;
			}
			for (int s = 0; s < ns; s++) {
				double sum = 0;
				for (int d = 0; d < PerRegion; d++) sum += m[d, s];
				if (sum > 0) for (int d = 0; d < PerRegion; d++) m[d, s] *= col[s] / sum;
			}
		}
		return rakes[key] = m;
	}

	/// <summary>Format membership of the segments, the matrix <c>StationNetwork.FormatWeightsFromSegments</c> sums
	/// (keep the two in step). Read forward: P(format | segment) is proportional to membership x the format's dial share.</summary>
	internal static readonly (StationFormat Format, AudienceSegment Segment, double W)[] FormatMembership = {
		(StationFormat.Top40, AudienceSegment.MainstreamAM, 1), (StationFormat.Top40, AudienceSegment.Youth, 1),
		(StationFormat.Top40, AudienceSegment.RegionalLatin, 1),
		(StationFormat.FullService, AudienceSegment.MainstreamAM, 1), (StationFormat.FullService, AudienceSegment.Youth, 1),
		(StationFormat.FullService, AudienceSegment.AdultMOR, .5), (StationFormat.FullService, AudienceSegment.CollegeFolk, .5),
		(StationFormat.RnB, AudienceSegment.UrbanRnB, 1),
		(StationFormat.Country, AudienceSegment.CountryWestern, 1),
		(StationFormat.MOR, AudienceSegment.AdultMOR, 1), (StationFormat.MOR, AudienceSegment.FamilyChildrens, 1),
		(StationFormat.Jazz, AudienceSegment.JazzHiFiClassical, 1),
		(StationFormat.Gospel, AudienceSegment.GospelChurch, 1),
		(StationFormat.UndergroundFM, AudienceSegment.UndergroundFM, 1), (StationFormat.UndergroundFM, AudienceSegment.CollegeFolk, 1),
	};

	internal static readonly StationFormat[] Formats = Enum.GetValues<StationFormat>();
	private static readonly int[] formatIndex = BuildFormatIndex();
	private static int[] BuildFormatIndex() {
		int max = 0;
		foreach (var f in Formats) if ((int)f > max) max = (int)f;
		var map = new int[max + 1];
		Array.Fill(map, -1);
		for (int i = 0; i < Formats.Length; i++) map[(int)Formats[i]] = i;
		return map;
	}
	internal static int FormatIndex(StationFormat f) => formatIndex[(int)f];

	/// <summary>Each cell's share of its listening on each format, [cell, format] in <see cref="Formats"/> order:
	/// P(f | d) = sum over s of P(s | d) x P(f | s), with P(f | s) proportional to membership x dial share. Rows sum to 1
	/// (or 0 when nothing the cell's tastes want is on the dial).</summary>
	internal static double[,] Listening(MarketRegion region, int year, IReadOnlyDictionary<StationFormat, float> dial, bool ageSplit = false) {
		var m = Raked(region, year);
		int ns = Segments.Length, nf = Formats.Length;
		var pfs = new double[ns, nf];
		for (int s = 0; s < ns; s++) {
			double total = 0;
			foreach (var (f, seg, w) in FormatMembership) {
				if (seg != Segments[s]) continue;
				double x = w * (dial?.GetValueOrDefault(f) ?? 0);
				pfs[s, Array.IndexOf(Formats, f)] += x; total += x;
			}
			if (total > 0) for (int f = 0; f < nf; f++) pfs[s, f] /= total;
		}
		var listen = new double[PerRegion, nf];
		var cs = For(region.regionId);
		int mainstream = Array.IndexOf(Segments, AudienceSegment.MainstreamAM);
		int top40 = Array.IndexOf(Formats, StationFormat.Top40), full = Array.IndexOf(Formats, StationFormat.FullService);
		for (int d = 0; d < PerRegion; d++) {
			double row = 0;
			for (int s = 0; s < ns; s++) row += m[d, s];
			if (row <= 0) continue;
			for (int s = 0; s < ns; s++) {
				double ps = m[d, s] / row;
				if (ps <= 0) continue;
				if (ageSplit && s == mainstream && cs != null) {
					// --cell-age-split: the mainstream listener's pick between Top 40 and Full Service follows age.
					double w40 = OverBand(cs[d].Cohort, year, MainstreamTop40) * (dial?.GetValueOrDefault(StationFormat.Top40) ?? 0);
					double wFs = dial?.GetValueOrDefault(StationFormat.FullService) ?? 0;
					if (w40 + wFs > 0) { listen[d, top40] += ps * w40 / (w40 + wFs); listen[d, full] += ps * wFs / (w40 + wFs); }
					continue;
				}
				for (int f = 0; f < nf; f++) listen[d, f] += ps * pfs[s, f];
			}
		}
		return listen;
	}

	// ---- --cell-age-split: time of day and the mainstream audience's station by age ----

	/// <summary>Dayparts of answer 1: morning 6-10a, midday 10a-3p, afternoon 3-7p, evening and night 7p-12a.</summary>
	internal const int Dayparts = 4;

	/// <summary>Share of a cell's radio hours in each daypart (answer 1, provisional): teen girls 15/10/40/35, teen boys
	/// 15/10/35/40, women 20-49 30/40/20/10, men 20-49 40/15/35/10, 50 and over 35/35/20/10. In July and August teen
	/// midday rises to 30% (girls) or 25% (boys) and the other dayparts shrink in proportion. Averaged over the band's
	/// ages, weighted by hours.</summary>
	internal static double[] DaypartShares(in Cell cell, int year, int month) {
		bool female = cell.Sex == 0, summer = month is 7 or 8;
		var sum = new double[Dayparts];
		double total = 0;
		for (int b = FanCohorts.BirthFirst[cell.Cohort]; b <= FanCohorts.BirthLast[cell.Cohort]; b++) {
			double age = year - b;
			if (age < 12) continue;
			double s0, s1, s2, s3;
			if (age < 20) {
				if (female) { s0 = .15; s1 = .10; s2 = .40; s3 = .35; }
				else { s0 = .15; s1 = .10; s2 = .35; s3 = .40; }
				if (summer) {
					double mid = female ? .30 : .25, rest = (1 - mid) / (1 - s1);
					s0 *= rest; s1 = mid; s2 *= rest; s3 *= rest;
				}
			} else if (age < 50) {
				if (female) { s0 = .30; s1 = .40; s2 = .20; s3 = .10; }
				else { s0 = .40; s1 = .15; s2 = .35; s3 = .10; }
			} else {
				s0 = .35; s1 = .35; s2 = .20; s3 = .10;
			}
			sum[0] += s0; sum[1] += s1; sum[2] += s2; sum[3] += s3;
			total++;
		}
		if (total > 0) for (int t = 0; t < Dayparts; t++) sum[t] /= total;
		return sum;
	}

	/// <summary>How strongly a MainstreamAM listener of a given age picks Top 40 over Full Service (relative to Full
	/// Service at 1): 1 to 19, falling to .5 by 30 and .2 by 45 (authored, provisional).</summary>
	private static double MainstreamTop40(double age) =>
		age < 20 ? 1 : age < 30 ? 1 - .5 * (age - 20) / 10 : age < 45 ? .5 - .3 * (age - 30) / 15 : .2;

	/// <summary>Block programming: on Full Service and MOR stations, a record's youth share plays mostly in the
	/// after-school and evening blocks. Multiplier on the youth share of its rotation per daypart; mean 1 over the
	/// four dayparts.</summary>
	internal static readonly double[] YouthBlock = { .4, .4, 1.6, 1.6 };

	internal static double BlockFactor(StationFormat format, int daypart, double youth) =>
		format is StationFormat.FullService or StationFormat.MOR ? 1 - youth + youth * YouthBlock[daypart] : 1;

	/// <summary>--cell-music-hours: share of a format's airtime that is music, by daypart (morning, midday, afternoon,
	/// evening; authored, provisional). Full Service ran news, farm, talk and homemaker shows in the morning and midday
	/// and network or talk at night; Top 40 kept news on the hour and DJ talk; gospel stations carried preaching.</summary>
	internal static double MusicShare(StationFormat format, int daypart) => format switch {
		StationFormat.Top40 => .75,
		StationFormat.FullService => daypart switch { 0 => .30, 1 => .45, 2 => .55, _ => .40 },
		StationFormat.MOR => daypart == 0 ? .55 : .65,
		StationFormat.Country => daypart == 0 ? .50 : .60,
		StationFormat.RnB => .70,
		StationFormat.Gospel => .50,
		StationFormat.Jazz => .70,
		StationFormat.UndergroundFM => .85,
		_ => .6,
	};

	internal static void ClearForChecks() { rakes.Clear(); hoursByYear.Clear(); youthCohortByYear.Clear(); }
}
