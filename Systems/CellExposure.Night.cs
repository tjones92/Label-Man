using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --cell-night: the night pass (SimTools/StationTrackRecordDesign.md, answer 6). In the evening daypart local
/// daytime-only stations sign off; the listening they held moves partly to the remaining local full-time stations and
/// partly to the clear-channel stations whose skywave reaches the region, each playing its home region's rotation for its
/// format. Requires --cell-age-split (dayparts). Exposure only: it writes cells' hearing, never chart airplay.
///
/// Provisional, all to verify: the station list, formats and dates are the outside review's; g per sim region is read off
/// its reach column (.45 main reach, .15 fringe, and .45 in the home region, which spans states beyond groundwave) rather
/// than computed per state from distance and bearing; the daytime-only shares are authored. Sunset before 7 PM in
/// winter (daytimers off in the afternoon daypart) is not modelled.
/// </summary>
internal static partial class CellExposure {
	internal const string NightSwitch = "--cell-night";
	internal static bool Night { get; private set; }
	/// <summary>Fading and the effort of tuning a distant station (answer 6: about .25-.35).</summary>
	internal const double SkywaveFriction = .3;
	/// <summary>Weight of the local full-time pool against skywave stations: rural listeners have fewer full-time stations.</summary>
	internal const double LocalFullUrban = 1, LocalFullRural = .5;
	/// <summary>Spillover: a listener tries a distant station outside their usual formats at this share.</summary>
	internal const double NightSpill = .05;
	private const int Evening = 3;

	internal sealed class NightStation {
		public string Call, Home;
		/// <summary>Off the map (Mexican border stations): Home is the region whose rotation it stands for, and it reaches Home too.</summary>
		public bool OffMap;
		public StationFormat Format, Before;
		/// <summary>First year and month of <see cref="Format"/>; earlier it ran <see cref="Before"/>.</summary>
		public int FromYear, FromMonth = 1;
		public Dictionary<string, double> G;
		public StationFormat FormatIn(int year, int month) => year > FromYear || year == FromYear && month >= FromMonth ? Format : Before;
		public double GTo(string region) => G.TryGetValue(region, out double g) ? g : !OffMap && region == Home ? .45 : 0;
	}

	private static Dictionary<string, double> Reach(params (string Region, double G)[] r) => r.ToDictionary(x => x.Region, x => x.G, StringComparer.Ordinal);

	/// <summary>Clear channels by night (answer 6 table; formats, dates and reach as the review gave them).</summary>
	internal static readonly NightStation[] NightStations = {
		new() { Call = "WLS", Home = "greatlakes", Format = StationFormat.Top40, Before = StationFormat.FullService, FromYear = 1960, FromMonth = 5,
			G = Reach(("greatplains", .45), ("deepsouth", .15), ("eastcoast", .15), ("rockies", .15)) },
		new() { Call = "WABC", Home = "eastcoast", Format = StationFormat.Top40, Before = StationFormat.FullService, FromYear = 1960, FromMonth = 12,
			G = Reach(("greatlakes", .45), ("deepsouth", .15)) },
		new() { Call = "WSM", Home = "deepsouth", Format = StationFormat.Country, Before = StationFormat.Country,
			G = Reach(("greatlakes", .45), ("greatplains", .45), ("eastcoast", .15), ("southwest", .15)) },
		new() { Call = "WLAC", Home = "deepsouth", Format = StationFormat.RnB, Before = StationFormat.RnB,
			G = Reach(("greatlakes", .45), ("eastcoast", .15), ("greatplains", .15)) },
		new() { Call = "WKBW", Home = "eastcoast", Format = StationFormat.Top40, Before = StationFormat.Top40, G = Reach() },
		new() { Call = "KOMA", Home = "southwest", Format = StationFormat.Top40, Before = StationFormat.Top40,
			G = Reach(("greatplains", .45), ("rockies", .45)) },
		new() { Call = "KAAY", Home = "deepsouth", Format = StationFormat.Top40, Before = StationFormat.MOR, FromYear = 1962, FromMonth = 9,
			G = Reach(("southwest", .45), ("greatplains", .45), ("greatlakes", .15), ("rockies", .15)) },
		new() { Call = "WWVA", Home = "eastcoast", Format = StationFormat.Country, Before = StationFormat.Country, G = Reach(("deepsouth", .15)) },
		new() { Call = "WBZ", Home = "eastcoast", Format = StationFormat.FullService, Before = StationFormat.FullService, G = Reach(("greatlakes", .15)) },
		new() { Call = "WWL", Home = "deepsouth", Format = StationFormat.FullService, Before = StationFormat.FullService,
			G = Reach(("southwest", .45), ("greatlakes", .15), ("greatplains", .15)) },
		new() { Call = "WCKY", Home = "greatlakes", Format = StationFormat.Country, Before = StationFormat.Country,
			G = Reach(("eastcoast", .45), ("deepsouth", .45)) },
		// The review dates CKLW's Top 40 to 1963-64; its "Big 8" format is 1967. Taken as 1963 here; verify.
		new() { Call = "CKLW", Home = "greatlakes", Format = StationFormat.Top40, Before = StationFormat.FullService, FromYear = 1963,
			G = Reach(("eastcoast", .15)) },
		new() { Call = "KFI/KNX", Home = "westcoast", Format = StationFormat.FullService, Before = StationFormat.FullService,
			G = Reach(("rockies", .45), ("southwest", .45), ("greatplains", .15)) },
		new() { Call = "KOA/KSL", Home = "rockies", Format = StationFormat.FullService, Before = StationFormat.FullService,
			G = Reach(("southwest", .45), ("westcoast", .45), ("greatplains", .15)) },
		new() { Call = "XERF", Home = "southwest", OffMap = true, Format = StationFormat.RnB, Before = StationFormat.RnB,
			G = Reach(("southwest", .45), ("deepsouth", .45), ("greatplains", .45), ("greatlakes", .15)) },
		new() { Call = "XERB", Home = "westcoast", OffMap = true, Format = StationFormat.RnB, Before = StationFormat.RnB, G = Reach(("westcoast", .45)) },
	};

	/// <summary>Share of a format's local evening reach on daytime-only licences (authored, provisional; check against
	/// Broadcasting Yearbook): higher for R&amp;B, gospel and country; rural x 1.4, urban x .8, at most .9.</summary>
	internal static double DaytimeOnly(StationFormat f, bool urban) {
		double b = f switch {
			StationFormat.Top40 => .25, StationFormat.FullService => .15, StationFormat.MOR => .3, StationFormat.Country => .5,
			StationFormat.RnB => .6, StationFormat.Gospel => .7, StationFormat.Jazz => .3, StationFormat.UndergroundFM => 0, _ => .3,
		};
		return Math.Min(.9, b * (urban ? .8 : 1.4));
	}

	/// <summary>Skywave season: stronger and earlier from November to February, weaker June to August.</summary>
	internal static double SkySeason(int month) => month is 11 or 12 or 1 or 2 ? 1.25 : month is 6 or 7 or 8 ? .75 : 1;

	/// <summary>A region's evening listening for one month: per cell, the local factor on each format's evening term
	/// and each night station's share of the cell's evening listening.</summary>
	internal sealed class NightPlan {
		public double[,] Local;   // [cell, format]
		public double[,] Sky;     // [cell, station]
	}

	private static readonly Dictionary<(string, int, int), NightPlan> nightPlans = new();
	private static double nightSkySum, nightPersons; private static long nightSkyCount;

	private static NightPlan NightFor(MarketRegion region, int year, int month, double[,] listen) {
		var key = (region.regionId, year, month);
		if (nightPlans.TryGetValue(key, out var plan)) return plan;
		var cs = DemographicCells.For(region.regionId);
		int nf = DemographicCells.Formats.Length, ns = NightStations.Length;
		plan = new NightPlan { Local = new double[DemographicCells.PerRegion, nf], Sky = new double[DemographicCells.PerRegion, ns] };
		double season = SkySeason(month);
		for (int d = 0; d < DemographicCells.PerRegion; d++) {
			bool urban = cs[d].Urban == 1;
			double lost = 0, kept = 0;
			for (int f = 0; f < nf; f++) {
				double off = DaytimeOnly(DemographicCells.Formats[f], urban);
				lost += listen[d, f] * off; kept += listen[d, f] * (1 - off);
			}
			double w = 0;
			var ws = new double[ns];
			for (int s = 0; s < ns; s++) {
				double g = NightStations[s].GTo(region.regionId);
				if (g <= 0) continue;
				int f = Array.IndexOf(DemographicCells.Formats, NightStations[s].FormatIn(year, month));
				w += ws[s] = g * SkywaveFriction * season * (listen[d, f] + NightSpill);
			}
			double localFull = urban ? LocalFullUrban : LocalFullRural;
			double sky = w > 0 ? lost * w / (localFull + w) : 0;
			// The local full-time stations keep their own listening and take the rest of what the daytimers lost.
			double scale = kept > 0 ? (1 - sky) / kept : 0;
			for (int f = 0; f < nf; f++) plan.Local[d, f] = (1 - DaytimeOnly(DemographicCells.Formats[f], urban)) * scale;
			if (w > 0) for (int s = 0; s < ns; s++) plan.Sky[d, s] = sky * ws[s] / w;
			nightSkySum += sky * cs[d].Persons; nightPersons += cs[d].Persons; nightSkyCount++;
		}
		return nightPlans[key] = plan;
	}

	/// <summary>Each night station's music rotation of each act this week, from its home region's notes.</summary>
	private static Dictionary<string, List<(int Station, double Rot)>> SkyRotations(int year, int month, StationNetwork network) {
		var sky = new Dictionary<string, List<(int, double)>>(StringComparer.Ordinal);
		for (int s = 0; s < NightStations.Length; s++) {
			var st = NightStations[s];
			var format = st.FormatIn(year, month);
			var roster = network?.ReportersInRegion(st.Home);
			double music = MusicHours ? DemographicCells.MusicShare(format, Evening) : 1;
			foreach (var pair in notes) {
				if (pair.Key.Region != st.Home) continue;
				double rot = 0;
				foreach (var note in pair.Value) rot += Rotation(note, format, roster);
				if (rot <= 0) continue;
				if (!sky.TryGetValue(pair.Key.Artist, out var list)) sky[pair.Key.Artist] = list = new List<(int, double)>(2);
				list.Add((s, rot * music));
			}
		}
		return sky;
	}

	/// <summary>(act, region) pairs the night stations add to the week's settle: every region an act's skywave reaches.</summary>
	private static IEnumerable<(string Artist, string Region)> SkyKeys(Dictionary<string, List<(int Station, double Rot)>> sky, IEnumerable<string> regionIds) {
		foreach (var (artist, list) in sky)
			foreach (string r in regionIds)
				if (list.Any(x => NightStations[x.Station].GTo(r) > 0)) yield return (artist, r);
	}

	/// <summary>A cell's evening plays-per-hour rate from skywave stations carrying the act.</summary>
	private static double SkyRate(NightPlan plan, int d, List<(int Station, double Rot)> list) {
		double r = 0;
		foreach (var (s, rot) in list) r += plan.Sky[d, s] * rot;
		return r;
	}
}
