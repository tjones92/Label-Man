using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Fame from per-cell exposure, slice 1: radio -> Knows (SimTools/StationTrackRecordDesign.md, "Design for review: fame
/// from per-cell exposure"). Opt-in through <see cref="Switch"/>; off, nothing here runs and no state is written.
///
/// Each week, for every act with a single on the air in a region, each demographic cell (<see cref="DemographicCells"/>)
/// hears it in proportion to how much of its listening is on formats playing it:
///   rotation on format f = panel weight x the reach-weighted spin of the region's panel stations of f
///                        + (1 - panel weight) x the tail rotation x the genre's fit to f
///   plays heard a week   = 7 x hours a day x tier weight x <see cref="PlaysPerHour"/> x sum over f of P(f | cell) x rotation
/// and in each engagement tier a share <c>1 - exp(-L x plays)</c> of those who don't know the name learn it. Knowledge
/// fades by cohort (<see cref="DemographicCells.ForgetHalfLife"/>).
///
/// The ledger's Knows rung then reads, per region x segment x cohort, the raked persons-weighted knowledge of the cells
/// in that cohort. The milestone deposits are retired for the Knows rung: only the stock an act carried when exposure
/// first saw it (opening careers' replayed pre-1960 recognition) still counts, decaying at the recognition rate.
/// publicRecognition itself, which feeds TV bookers, band life and fame claims, is untouched.
///
/// Not in this slice: time of day and the night pass, peers, stores and jukeboxes, live, TV, identifiability, currency
/// and the mid-chart response term, sex in the response.
/// </summary>
internal static class CellExposure {
	internal const string Switch = "--cell-exposure";
	internal const double DefaultLearnRate = .05;
	/// <summary>Plays heard per listening hour on a format at rotation 1 (High at every station of that format).</summary>
	internal const double PlaysPerHour = .6;
	/// <summary>Half-life of the opening stock carried into the Knows rung: the recognition stock's rate.</summary>
	internal const double OpeningHalfLifeWeeks = 277;
	internal static bool Enabled { get; private set; }
	internal static double LearnRate { get; private set; } = DefaultLearnRate;

	/// <summary>--cell-currency[=ALPHA[,MID[,HEARD_HALF]]] (answer 3): each cell keeps the plays it heard of the act lately
	/// (half-life <see cref="CurrencyHalfLifeWeeks"/>); currency is <c>1 - 0.5^(heard / HEARD_HALF)</c>. At launch the
	/// region's currency among people who know the name pulls the knows-only and likes response of a below-kink draw
	/// toward MID, a share of the connected response: r + ALPHA x currency x continuity x max(0, MID - r).
	/// Strangers and draws at or above MID are unchanged.</summary>
	internal const string CurrencySwitch = "--cell-currency";
	internal const double CurrencyHalfLifeWeeks = 13;
	internal const double DefaultAlpha = 1, DefaultMid = .3, DefaultHeardHalf = 3;
	internal static bool Currency { get; private set; }
	/// <summary>--cell-age-split: listening by daypart with block programming on Full Service and MOR, and the
	/// mainstream audience's pick between Top 40 and Full Service by age (DemographicCells).</summary>
	internal const string AgeSplitSwitch = "--cell-age-split";
	internal static bool AgeSplit { get; private set; }
	/// <summary>--cell-music-hours: a cell hears records only in the music share of its hours on each format and
	/// daypart (<see cref="DemographicCells.MusicShare"/>). Requires --cell-age-split.</summary>
	internal const string MusicHoursSwitch = "--cell-music-hours";
	internal static bool MusicHours { get; private set; }
	internal static double Alpha { get; private set; } = DefaultAlpha;
	internal static double Mid { get; private set; } = DefaultMid;
	internal static double HeardHalf { get; private set; } = DefaultHeardHalf;
	private static readonly List<double> launchCurrencies = new();

	private readonly struct Note {
		public readonly string RecordId;
		public readonly Genre Genre;
		public readonly float Tail, PanelWeight;
		public Note(string recordId, Genre genre, float tail, float panelWeight) { RecordId = recordId; Genre = genre; Tail = tail; PanelWeight = panelWeight; }
		/// <summary>The record's youth share: the genre's Youth weight over its Youth + MainstreamAM + AdultMOR weights.</summary>
		public double Youth() {
			if (!GenreCatalog.TryGet(Genre, out var p) || p?.SegmentWeights == null) return 0;
			double y = p.SegmentWeights.GetValueOrDefault("Youth"), all = y + p.SegmentWeights.GetValueOrDefault("MainstreamAM")
				+ p.SegmentWeights.GetValueOrDefault("AdultMOR");
			return all > 0 ? y / all : 0;
		}
	}

	private static readonly Dictionary<(string Artist, string Region), List<Note>> notes = new();
	private static readonly Dictionary<(string, int), double[,]> listening = new();
	private static long settles, cellUpdates;
	private static double playsSum;
	private static int playsCount;

	/// <summary>Audit hook per launch: week, record, act, age group, sex, race, persons, share who know the name.</summary>
	internal static Action<int, string, string, int, int, int, double, double> LaunchSink;

	internal static void Configure(string[] args) {
		var named = args.Where(a => a == Switch || a.StartsWith(Switch + "=", StringComparison.Ordinal)).ToArray();
		if (named.Length > 1) throw new ArgumentException("Name " + Switch + " once.");
		Enabled = named.Length == 1;
		LearnRate = DefaultLearnRate;
		notes.Clear(); listening.Clear(); dayparts.Clear();
		settles = cellUpdates = 0; playsSum = 0; playsCount = 0;
		launchCurrencies.Clear();
		var currencyNamed = args.Where(a => a == CurrencySwitch || a.StartsWith(CurrencySwitch + "=", StringComparison.Ordinal)).ToArray();
		if (currencyNamed.Length > 1) throw new ArgumentException("Name " + CurrencySwitch + " once.");
		Currency = currencyNamed.Length == 1;
		Alpha = DefaultAlpha; Mid = DefaultMid; HeardHalf = DefaultHeardHalf;
		AgeSplit = args.Contains(AgeSplitSwitch);
		if (AgeSplit && named.Length == 0) throw new ArgumentException(AgeSplitSwitch + " requires " + Switch + ".");
		MusicHours = args.Contains(MusicHoursSwitch);
		if (MusicHours && !AgeSplit) throw new ArgumentException(MusicHoursSwitch + " requires " + AgeSplitSwitch + ".");
		if (Currency) {
			if (named.Length == 0) throw new ArgumentException(CurrencySwitch + " requires " + Switch + ".");
			if (!FanAttachment.RungResponse) throw new ArgumentException(CurrencySwitch + " requires " + FanAttachment.RungResponseSwitch + ".");
			if (currencyNamed[0] != CurrencySwitch) {
				var parts = currencyNamed[0][(CurrencySwitch.Length + 1)..].Split(',');
				double[] v = { Alpha, Mid, HeardHalf };
				if (parts.Length > 3) throw new ArgumentException(CurrencySwitch + "=ALPHA[,MID[,HEARD_HALF]] takes at most three values.");
				for (int i = 0; i < parts.Length; i++)
					if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || !double.IsFinite(v[i]) || v[i] <= 0)
						throw new ArgumentException(CurrencySwitch + "=ALPHA[,MID[,HEARD_HALF]] takes positive values.");
				if (v[0] > 1 || v[1] > 1) throw new ArgumentException(CurrencySwitch + ": ALPHA and MID are at most 1.");
				(Alpha, Mid, HeardHalf) = (v[0], v[1], v[2]);
			}
		}
		if (!Enabled) return;
		if (named[0] != Switch) {
			if (!double.TryParse(named[0][(Switch.Length + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out double rate)
				|| !double.IsFinite(rate) || rate <= 0 || rate > 10)
				throw new ArgumentException(Switch + "=L takes a learning rate per play heard in (0, 10].");
			LearnRate = rate;
		}
		if (args.Any(a => a == NameRecognitionFloor.HeardKnowsSwitch || a.StartsWith(NameRecognitionFloor.HeardKnowsSwitch + "=", StringComparison.Ordinal)))
			throw new ArgumentException(Switch + " replaces " + NameRecognitionFloor.HeardKnowsSwitch + "; name one.");
	}

	/// <summary>One single's week in one region, after its rotation is set.</summary>
	internal static void Hear(SimulatedArtist artist, Record record, string regionId, float tail, float panelWeight) {
		if (!Enabled || artist?.artistId == null || record == null || regionId == null) return;
		if (!(tail > 0f) && !(panelWeight > 0f)) return;
		var key = (artist.artistId, regionId);
		if (!notes.TryGetValue(key, out var list)) notes[key] = list = new List<Note>(2);
		list.Add(new Note(record.recordId, record.primaryGenre, Math.Max(0f, tail), panelWeight));
	}

	/// <summary>Writes the week's hearing into each act's cells. Call once a week after every region's rotation is set.</summary>
	internal static void Settle(int week, int year, MarketRegion[] regions, StationNetwork network, ArtistManager artists) {
		if (!Enabled || week <= 0) return;
		if (artists != null) foreach (var a in artists.GetAllArtists()) {
			if (a.cellOpeningSet) continue;
			a.cellOpeningSet = true;
			a.cellOpeningRecognition = a.publicRecognition;
			a.cellOpeningWeek = week;
		}
		if (notes.Count == 0 || regions == null) { notes.Clear(); return; }
		var byId = regions.ToDictionary(r => r.regionId, StringComparer.Ordinal);
		int nf = DemographicCells.Formats.Length;
		foreach (var pair in notes.OrderBy(p => p.Key.Artist, StringComparer.Ordinal).ThenBy(p => p.Key.Region, StringComparer.Ordinal)) {
			if (!byId.TryGetValue(pair.Key.Region, out var region)) continue;
			var cs = DemographicCells.For(region.regionId);
			var artist = artists?.GetArtist(pair.Key.Artist);
			if (cs == null || artist == null) continue;
			var roster = network?.ReportersInRegion(region.regionId);
			var rotation = new double[nf];
			// --cell-age-split: rotation per format and daypart, with block programming by the record's youth share.
			var byDaypart = AgeSplit ? new double[nf, DemographicCells.Dayparts] : null;
			foreach (var note in pair.Value) {
				double youth = AgeSplit ? note.Youth() : 0;
				for (int f = 0; f < nf; f++) {
					double rot = Rotation(note, DemographicCells.Formats[f], roster);
					rotation[f] += rot;
					if (byDaypart != null)
						for (int t = 0; t < DemographicCells.Dayparts; t++)
							byDaypart[f, t] += rot * DemographicCells.BlockFactor(DemographicCells.Formats[f], t, youth)
								* (MusicHours ? DemographicCells.MusicShare(DemographicCells.Formats[f], t) : 1);
				}
			}
			if (rotation.All(x => x <= 0)) continue;
			var listen = Listening(region, year, network);
			var state = KnowsIn(artist, region.regionId, week, year, create: true);
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				double heardRate = 0;
				if (byDaypart != null) {
					var shares = DaypartShares(cs, d, region.regionId, year);
					for (int f = 0; f < nf; f++) {
						if (listen[d, f] <= 0) continue;
						double r = 0;
						for (int t = 0; t < DemographicCells.Dayparts; t++) r += shares[t] * byDaypart[f, t];
						heardRate += listen[d, f] * r;
					}
				} else
					for (int f = 0; f < nf; f++) heardRate += listen[d, f] * rotation[f];
				double hours = DemographicCells.Hours(cs[d], year);
				if (heardRate <= 0 || hours <= 0 || cs[d].Persons <= 0) continue;
				double plays = 7 * hours * PlaysPerHour * heardRate;
				playsSum += plays; playsCount++;
				if (state.h != null) state.h[d] += (float)plays;
				for (int t = 0; t < DemographicCells.Tiers; t++) {
					double learned = 1 - Math.Exp(-LearnRate * plays * DemographicCells.RadioTierWeight[t]);
					int i = d * DemographicCells.Tiers + t;
					state.k[i] = (float)(state.k[i] + (1 - state.k[i]) * learned);
				}
				cellUpdates++;
			}
			settles++;
		}
		notes.Clear();
	}

	private static double Rotation(Note note, StationFormat format, IReadOnlyList<RadioStation> roster) {
		double tail = note.Tail * StationNetwork.FormatFitForGenre(note.Genre, format);
		if (!(note.PanelWeight > 0f) || roster == null) return tail;
		double reach = 0, spun = 0;
		foreach (var s in roster) {
			if (s.format != format) continue;
			float r = s.EffectiveReach();
			if (r <= 0f) continue;
			reach += r;
			spun += StationActMemory.SpinWeight(s.rt?.TierOf(note.RecordId) ?? SpinTier.None) * r;
		}
		// No panel station of the format in the region: the tail stands for it alone.
		return reach > 0 ? note.PanelWeight * spun / reach + (1 - note.PanelWeight) * tail : tail;
	}

	private static double[,] Listening(MarketRegion region, int year, StationNetwork network) {
		var key = (region.regionId, year);
		if (listening.TryGetValue(key, out var l)) return l;
		return listening[key] = DemographicCells.Listening(region, year, network?.TailFormatReach(region.regionId), AgeSplit);
	}

	private static readonly Dictionary<(string, int, int), double[][]> dayparts = new();

	private static double[] DaypartShares(DemographicCells.Cell[] cs, int d, string regionId, int year) {
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		var key = (regionId, year, month);
		if (!dayparts.TryGetValue(key, out var all)) {
			all = new double[DemographicCells.PerRegion][];
			for (int i = 0; i < DemographicCells.PerRegion; i++) all[i] = DemographicCells.DaypartShares(cs[i], year, month);
			dayparts[key] = all;
		}
		return all[d];
	}

	/// <summary>The act's cells in a region, decayed to <paramref name="week"/>.</summary>
	private static CellKnows KnowsIn(SimulatedArtist artist, string regionId, int week, int year, bool create) {
		var map = artist.cellKnows;
		if (map == null) { if (!create) return null; map = artist.cellKnows = new Dictionary<string, CellKnows>(StringComparer.Ordinal); }
		if (!map.TryGetValue(regionId, out var state)) {
			if (!create) return null;
			map[regionId] = state = new CellKnows { k = new float[DemographicCells.PerRegion * DemographicCells.Tiers], week = week };
			if (Currency) state.h = new float[DemographicCells.PerRegion];
			return state;
		}
		if (Currency && state.h == null) state.h = new float[DemographicCells.PerRegion];
		if (week > state.week) {
			var cs = DemographicCells.For(regionId);
			float heardKeep = (float)Math.Pow(.5, (week - state.week) / CurrencyHalfLifeWeeks);
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				double keep = Math.Pow(.5, (week - state.week) / DemographicCells.ForgetHalfLife(cs[d], year));
				for (int t = 0; t < DemographicCells.Tiers; t++) state.k[d * DemographicCells.Tiers + t] *= (float)keep;
				if (state.h != null) state.h[d] *= heardKeep;
			}
			state.week = week;
		}
		return state;
	}

	/// <summary>A cell's share who know the name, over its tiers, at <paramref name="week"/> (no write).</summary>
	private static double[] CellShares(SimulatedArtist artist, string regionId, int week, int year) {
		if (artist?.cellKnows == null || !artist.cellKnows.TryGetValue(regionId, out var state)) return null;
		var cs = DemographicCells.For(regionId);
		var share = new double[DemographicCells.PerRegion];
		for (int d = 0; d < DemographicCells.PerRegion; d++) {
			double keep = week > state.week ? Math.Pow(.5, (week - state.week) / DemographicCells.ForgetHalfLife(cs[d], year)) : 1;
			double k = 0;
			for (int t = 0; t < DemographicCells.Tiers; t++) k += DemographicCells.TierShare[t] * state.k[d * DemographicCells.Tiers + t];
			share[d] = k * keep;
		}
		return share;
	}

	/// <summary>Share who know the name per ledger cell, [segment (ledger order), cohort], for one region; null when the
	/// act has never been heard there.</summary>
	internal static double[,] LedgerShares(SimulatedArtist artist, MarketRegion region, int year) {
		if (!Enabled) return null;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		var share = CellShares(artist, region.regionId, week, year);
		if (share == null) return null;
		var m = DemographicCells.Raked(region, year);
		var cs = DemographicCells.For(region.regionId);
		int ns = DemographicCells.Segments.Length;
		var known = new double[ns, FanCohorts.Count];
		var people = new double[ns, FanCohorts.Count];
		for (int d = 0; d < DemographicCells.PerRegion; d++)
			for (int s = 0; s < ns; s++) {
				people[s, cs[d].Cohort] += m[d, s];
				known[s, cs[d].Cohort] += m[d, s] * share[d];
			}
		for (int s = 0; s < ns; s++) for (int c = 0; c < FanCohorts.Count; c++)
			known[s, c] = people[s, c] > 0 ? known[s, c] / people[s, c] : 0;
		return known;
	}

	/// <summary>--cell-currency: at launch, the region's currency among the people who know the act's name (persons x
	/// knows-weighted mean of each cell's <c>1 - 0.5^(heard / HEARD_HALF)</c>); 0 when off or never heard.</summary>
	internal static double LaunchCurrency(SimulatedArtist artist, MarketRegion region, int year) {
		if (!Currency || artist?.cellKnows == null || !artist.cellKnows.TryGetValue(region.regionId, out var state) || state.h == null) return 0;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? state.week;
		var share = CellShares(artist, region.regionId, week, year);
		var cs = DemographicCells.For(region.regionId);
		double keep = week > state.week ? Math.Pow(.5, (week - state.week) / CurrencyHalfLifeWeeks) : 1;
		double known = 0, current = 0;
		for (int d = 0; d < DemographicCells.PerRegion; d++) {
			double w = cs[d].Persons * share[d];
			if (w <= 0) continue;
			known += w;
			current += w * (1 - Math.Pow(.5, state.h[d] * keep / HeardHalf));
		}
		double c = known > 0 ? current / known : 0;
		launchCurrencies.Add(c);
		return c;
	}

	/// <summary>--cell-currency: the knows or likes rung's log response pulled toward the mid level (log of MID x the
	/// connected plateau) by <paramref name="pull"/> = ALPHA x currency x continuity. Unchanged at or above MID.</summary>
	internal static double PullTowardMid(double log, double plateauLog, double pull) {
		if (pull <= 0 || double.IsNegativeInfinity(log)) return log;
		double mid = Math.Exp(plateauLog) * Mid, r = Math.Exp(log);
		return r >= mid ? log : Math.Log(r + pull * (mid - r));
	}

	/// <summary>The opening stock the Knows rung still carries in place of the retired milestone deposits.</summary>
	internal static double OpeningRecognition(SimulatedArtist artist) {
		if (artist == null || !artist.cellOpeningSet) return artist?.publicRecognition ?? 0;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? artist.cellOpeningWeek;
		return artist.cellOpeningRecognition * Math.Pow(.5, Math.Max(0, week - artist.cellOpeningWeek) / OpeningHalfLifeWeeks);
	}

	/// <summary>At a single's launch: national share who know the act's name by age group, sex and race (telemetry).</summary>
	internal static void NoteLaunch(SimulatedArtist artist, Record record, MarketRegion[] regions, int year) {
		if (!Enabled || LaunchSink == null || artist == null || regions == null) return;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		var persons = new double[4, DemographicCells.Sexes, DemographicCells.Races];
		var known = new double[4, DemographicCells.Sexes, DemographicCells.Races];
		foreach (var region in regions) {
			var cs = DemographicCells.For(region.regionId);
			if (cs == null) continue;
			var share = CellShares(artist, region.regionId, week, year);
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				int g = DemographicCells.AgeGroup(cs[d].Cohort, year);
				persons[g, cs[d].Sex, cs[d].Race] += cs[d].Persons;
				if (share != null) known[g, cs[d].Sex, cs[d].Race] += cs[d].Persons * share[d];
			}
		}
		for (int g = 1; g < 4; g++) for (int x = 0; x < DemographicCells.Sexes; x++) for (int r = 0; r < DemographicCells.Races; r++)
			if (persons[g, x, r] > 0) LaunchSink(week, record.recordId, artist.artistId, g, x, r, persons[g, x, r], known[g, x, r] / persons[g, x, r]);
	}

	internal static void Report() {
		if (!Enabled) return;
		GD.Print(FormattableString.Invariant(
			$"CELL_EXPOSURE learnRate={LearnRate:0.###} playsPerHour={PlaysPerHour} ageSplit={AgeSplit} musicHours={MusicHours} actRegionWeeks={settles} cellUpdates={cellUpdates} meanPlaysHeard={(playsCount > 0 ? playsSum / playsCount : 0):0.###}"));
		if (!Currency) return;
		var sorted = launchCurrencies.OrderBy(c => c).ToList();
		double median = sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
		GD.Print(FormattableString.Invariant(
			$"CELL_CURRENCY alpha={Alpha:0.###} mid={Mid:0.###} heardHalf={HeardHalf:0.###} regionLaunches={sorted.Count} medianCurrency={median:0.###} above25={(sorted.Count == 0 ? 0 : sorted.Count(c => c > .25) / (double)sorted.Count):0.###}"));
	}
}

/// <summary>An act's per-cell knowledge of its name in one region (<see cref="CellExposure"/>): share who know it, by
/// demographic cell x engagement tier, as of <see cref="week"/>.</summary>
public sealed class CellKnows {
	public float[] k;
	/// <summary>--cell-currency: plays heard per person per cell, decaying with a 13-week half-life.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float[] h;
	public int week;
}
