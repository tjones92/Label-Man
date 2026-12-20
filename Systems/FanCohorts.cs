using System;
using System.Collections.Generic;

/// <summary>
/// Birth cohorts of the buying public (BandFameRedesignDirective.md §3.1, Phase 1). A fan cell is region x segment x
/// cohort. This class splits a region's segment capacity across the cohorts; the split always sums to 1, so the
/// cohorts' capacities sum exactly to today's <see cref="SegmentCapacityModel"/> capacity and no reader changes.
///
/// Cohort sizes are the 1960 persons of Data/BuyerPopulationCells1960.csv (IPUMS 1960 5%, 48 states and DC), summed by
/// region and five-year birth band. No mortality and no post-1960 births: a child born 1961-65 is under 9 by 1969 and
/// buys almost nothing. The share of a segment a cohort holds in a year is its persons x <see cref="Buying"/>(age) x
/// <see cref="Membership"/>(segment, age), averaged over the band's single birth years.
///
/// The buying curve and the segment age windows are authored. The scoring target for the curve is the 1958
/// NYU-Billboard dealer study: buyers aged 18 and under bought 54% of pop singles (BuyerPopulationResearch.md §2.5).
/// </summary>
public static class FanCohorts {
	public const int Count = 10;
	/// <summary>First and last birth year of each band, youngest first. The last band is everyone born 1915 or earlier,
	/// read as birth years 1881-1915 (ages 45-79 in 1960) for the curves.</summary>
	public static readonly int[] BirthFirst = { 1956, 1951, 1946, 1941, 1936, 1931, 1926, 1921, 1916, 1881 };
	public static readonly int[] BirthLast = { 1960, 1955, 1950, 1945, 1940, 1935, 1930, 1925, 1920, 1915 };
	public static readonly string[] Labels = { "1956-60", "1951-55", "1946-50", "1941-45", "1936-40", "1931-35", "1926-30", "1921-25", "1916-20", "1915-older" };

	// Persons, 1960, by region and band (youngest first). Sum 178,453,864.
	internal static readonly IReadOnlyDictionary<string, double[]> Persons1960 = new Dictionary<string, double[]>(StringComparer.Ordinal) {
		["deepsouth"] = new double[] { 3042259, 3380959, 3190200, 2566378, 1962739, 1793995, 1880040, 1953840, 1832659, 8284661 },
		["eastcoast"] = new double[] { 4996159, 5406003, 5026640, 3924979, 3119659, 3226740, 3678740, 4007841, 3817778, 17600505 },
		["greatlakes"] = new double[] { 3951219, 4251176, 3802280, 2893860, 2316601, 2336777, 2586625, 2752686, 2550080, 11820179 },
		["greatplains"] = new double[] { 1510397, 1667675, 1481804, 1161103, 905142, 869342, 931782, 976299, 920924, 4967662 },
		["rockies"] = new double[] { 496237, 550177, 476439, 365984, 290819, 285882, 300182, 307234, 288719, 1239402 },
		["southwest"] = new double[] { 1467079, 1622019, 1452878, 1136358, 927538, 908921, 933839, 968560, 861794, 3886457 },
		["westcoast"] = new double[] { 1930039, 2128819, 1948860, 1465437, 1268717, 1254243, 1378061, 1521101, 1402780, 6042902 },
	};
	private static readonly double[] national = National();
	private static readonly Dictionary<(string, AudienceSegment, int), double[]> mixes = new();
	private static readonly Dictionary<string, AudienceSegment?> segments = new(StringComparer.Ordinal);

	private static double[] National() {
		var n = new double[Count];
		foreach (var row in Persons1960.Values) for (int c = 0; c < Count; c++) n[c] += row[c];
		return n;
	}

	/// <summary>Record purchases per person by age, relative to a teenager (authored; scored against the 54%).</summary>
	public static double Buying(double age) => Lerp(age, BuyingCurve);
	private static readonly (double Age, double Value)[] BuyingCurve =
		{ (0, 0), (8, 0), (13, 1), (19, 1), (25, .5), (35, .35), (50, .2), (65, .1), (90, .05) };

	/// <summary>Which ages a segment's buyers come from (authored, 0-1). FamilyChildrens is the parents who buy.</summary>
	public static double Membership(AudienceSegment segment, double age) => segment switch {
		AudienceSegment.Youth => Trapezoid(age, 10, 12, 20, 24),
		AudienceSegment.AdultMOR => Trapezoid(age, 18, 25, 999, 999),
		AudienceSegment.CollegeFolk => Trapezoid(age, 16, 18, 24, 30),
		AudienceSegment.UndergroundFM => Trapezoid(age, 14, 17, 26, 34),
		AudienceSegment.JazzHiFiClassical => Trapezoid(age, 16, 21, 999, 999),
		AudienceSegment.FamilyChildrens => Trapezoid(age, 21, 25, 42, 55),
		_ => 1, // MainstreamAM, UrbanRnB, CountryWestern, GospelChurch, RegionalLatin: every age that buys
	};

	private static double Trapezoid(double x, double a, double b, double c, double d) =>
		x <= a || x >= d ? 0 : x < b ? (x - a) / (b - a) : x <= c ? 1 : (d - x) / (d - c);

	private static double Lerp(double x, (double X, double Y)[] points) {
		if (x <= points[0].X) return points[0].Y;
		for (int i = 1; i < points.Length; i++)
			if (x <= points[i].X) {
				var (x0, y0) = points[i - 1]; var (x1, y1) = points[i];
				return y0 + (y1 - y0) * (x - x0) / (x1 - x0);
			}
		return points[^1].Y;
	}

	public static AudienceSegment? Segment(string key) {
		if (segments.TryGetValue(key, out var s)) return s;
		s = Enum.TryParse(key, out AudienceSegment parsed) ? parsed : null;
		segments[key] = s; return s;
	}

	/// <summary>Each cohort's share of the region's segment capacity in a year; sums to 1. Unknown regions read the
	/// national cohort sizes; an unknown segment or a year in which nobody would buy splits by persons.</summary>
	public static double[] Mix(string regionId, string segmentKey, int year) {
		var segment = Segment(segmentKey ?? "");
		var key = (regionId ?? "", segment ?? (AudienceSegment)(-1), year);
		if (mixes.TryGetValue(key, out var mix)) return mix;
		var persons = regionId != null && Persons1960.TryGetValue(regionId, out var row) ? row : national;
		mix = new double[Count];
		double total = 0;
		for (int c = 0; c < Count; c++) {
			double w = 0;
			int years = BirthLast[c] - BirthFirst[c] + 1;
			for (int b = BirthFirst[c]; b <= BirthLast[c]; b++) {
				double age = year - b;
				w += Buying(age) * (segment is AudienceSegment s ? Membership(s, age) : 1);
			}
			mix[c] = persons[c] * w / years;
			total += mix[c];
		}
		if (total <= 0) { total = 0; for (int c = 0; c < Count; c++) total += mix[c] = persons[c]; }
		for (int c = 0; c < Count; c++) mix[c] /= total;
		mixes[key] = mix; return mix;
	}

	/// <summary>Share of a cohort's buying weight in a year that is aged at most <paramref name="maxAge"/> (for the
	/// 18-and-under score): the straddling band splits by its single birth years.</summary>
	public static double ShareAtMost(int cohort, string segmentKey, int year, double maxAge) {
		var segment = Segment(segmentKey ?? "");
		double all = 0, young = 0;
		for (int b = BirthFirst[cohort]; b <= BirthLast[cohort]; b++) {
			double age = year - b, w = Buying(age) * (segment is AudienceSegment s ? Membership(s, age) : 1);
			all += w; if (age <= maxAge) young += w;
		}
		return all > 0 ? young / all : 0;
	}

	internal static void ClearForChecks() => mixes.Clear();
}
