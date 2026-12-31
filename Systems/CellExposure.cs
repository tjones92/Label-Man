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
internal static partial class CellExposure {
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
	internal const string CurrencyShiftSwitch = "--cell-currency-shift=";
	internal const string CurrencyShiftCapSwitch = "--cell-currency-shift-cap";
	internal const double CurrencyHalfLifeWeeks = 13;
	internal const double DefaultAlpha = 1, DefaultMid = .3, DefaultHeardHalf = 3;
	internal static bool Currency { get; private set; }
	/// <summary>--cell-currency-shift=ALPHA: shifts the commercial-fit draw z for knows-only and likes rungs
	/// by ALPHA x currency x continuity (using the same 13-week heard memory as --cell-currency), instead of
	/// pulling toward a fixed MID share of the plateau. Zero when off.</summary>
	internal static double CurrencyShift { get; private set; }
	/// <summary>--cell-currency-shift-cap: clamps the shifted knows/likes draw to the connection threshold
	/// so already-connected hits (z >= threshold) and crossing draws do not enter the UpsideSigma tail.</summary>
	internal static bool CurrencyShiftCap { get; private set; }
	internal static bool TrackHeard => Currency || CurrencyShift > 0;
	/// <summary>--cell-age-split: listening by daypart with block programming on Full Service and MOR, and the
	/// mainstream audience's pick between Top 40 and Full Service by age (DemographicCells).</summary>
	internal const string AgeSplitSwitch = "--cell-age-split";
	internal static bool AgeSplit { get; private set; }
	/// <summary>--cell-music-hours: a cell hears records only in the music share of its hours on each format and
	/// daypart (<see cref="DemographicCells.MusicShare"/>). Requires --cell-age-split.</summary>
	internal const string MusicHoursSwitch = "--cell-music-hours";
	internal static bool MusicHours { get; private set; }
	/// <summary>--cell-currency-buyers: the launch currency averages each cell's currency over what the cell adds to the
	/// ledger's knows heads (share who know x its raked taste x the ledger's reach per person in that segment and cohort,
	/// which carries the cohort's buying rate), not over persons who know the name. The pull is linear in currency
	/// below MID, so this is the per-cell pull summed over the region's demand. Requires --cell-currency.</summary>
	internal const string CurrencyBuyersSwitch = "--cell-currency-buyers";
	internal static bool CurrencyBuyers { get; private set; }
	/// <summary>--cell-peer-talk[=R0] (answer 2): people who just learned a name buzz for a while (half-life
	/// <see cref="BuzzHalfLifeWeeks"/>), and each week a cell learns at <c>(1 - K) x (1 - exp(-beta x P))</c>, P the buzzing
	/// share among its contacts (same cohort and urban status; the other sex at <see cref="CrossSexTalk"/>; other races
	/// at 0 in the deepsouth and <see cref="CrossRaceTalk"/> elsewhere). Learners enter buzz at p x the tier's talk weight,
	/// p = R0 / (urban-teen beta x mean buzz life), so R0 is the urban-teen reproduction number (default .5).</summary>
	internal const string PeerTalkSwitch = "--cell-peer-talk";
	internal const double DefaultTalkR0 = .5, BuzzHalfLifeWeeks = 2.5, CrossSexTalk = .55, CrossRaceTalk = .1;
	/// <summary>Weekly contacts per buzzing person (answer 2, provisional): urban teens, rural teens, 20s, 30 and over.</summary>
	internal const double TalkUrbanTeen = .65, TalkRuralTeen = .325, TalkTwenties = .2, TalkAdult = .035, TalkSummer = .45;
	/// <summary>Talk weight per engagement tier (answer 5's jukebox and talk row); mean 1 over the tiers.</summary>
	internal static readonly double[] TalkTierWeight = { 2.0, 1.0, .33 };
	internal static bool PeerTalk { get; private set; }
	/// <summary>--cell-buzz-liking[=CAP] (design, "Buzz follows liking"): learners enter buzz at p x the record's regional
	/// response, read as the commercial fit's stranger factor over its scale (mean one at the reference launch), so the act's
	/// R0 in the region is R0 x response, capped at CAP (default 1.5, the fad cap). With several records on the air the
	/// best-liked counts; talk and TV in weeks without airplay use the act's last response in the region. Requires
	/// --cell-peer-talk.</summary>
	internal const string BuzzLikingSwitch = "--cell-buzz-liking";
	internal const string BuzzMatchSwitch = "--cell-buzz-match";
	internal const string BuzzSmoothSwitch = "--cell-buzz-smooth";
	internal static bool BuzzMatch { get; private set; }
	internal static bool BuzzSmooth { get; private set; }
	internal const double DefaultLikeCapR0 = 1.5;
	internal static bool BuzzLiking { get; private set; }
	internal static double LikeCapR0 { get; private set; } = DefaultLikeCapR0;
	private static double likeWeightSum, likeCappedCount; private static long likeCount;
	/// <summary>--cell-jukebox (answer 5's jukebox row): a cell also hears the act's records on jukeboxes, at the region's
	/// jukebox presence / <see cref="JukeboxFull"/> x the cell's weekly jukebox plays of a fully stocked record
	/// (<see cref="JukeboxPlays"/>), learning with tier weights <see cref="JukeboxTierWeight"/>.</summary>
	internal const string JukeboxSwitch = "--cell-jukebox";
	/// <summary>The jukebox presence ceiling (ChartManager's headroom): a record on most of the region's boxes.</summary>
	internal const double JukeboxFull = .55;
	internal static readonly double[] JukeboxTierWeight = { 2.0, 1.0, .33 };
	internal static bool Jukebox { get; private set; }
	private static double jukeSum; private static long jukeCount;
	internal static double TalkR0 { get; private set; } = DefaultTalkR0;
	private static double BuzzEntry => TalkR0 / (TalkUrbanTeen * BuzzHalfLifeWeeks / Math.Log(2));
	private static readonly SortedSet<(string Artist, string Region)> buzzing = new();
	private static bool buzzingScanned;
	private static double radioLearnedPersons, talkLearnedPersons;
	private static long talkUpdates;
	internal static double Alpha { get; private set; } = DefaultAlpha;
	internal static double Mid { get; private set; } = DefaultMid;
	internal static double HeardHalf { get; private set; } = DefaultHeardHalf;
	private static readonly List<double> launchCurrencies = new();

	private readonly struct Note {
		public float[] Response { get; init; }
		public float[] GroupLikes { get; init; }
		public readonly string RecordId;
		public readonly Genre Genre;
		public readonly float Tail, PanelWeight, Juke, Like;
		public Note(string recordId, Genre genre, float tail, float panelWeight, float juke, float like) { RecordId = recordId; Genre = genre; Tail = tail; PanelWeight = panelWeight; Juke = juke; Like = like; }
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
	private static readonly Dictionary<(string, int), (double[,] M, double[,] People)> buyerPeopleCache = new();
	private static readonly Dictionary<string, double[]> groupPersonsCache = new(StringComparer.Ordinal);
	private static readonly int FormatCount = DemographicCells.Formats.Length;
	private static readonly int GenreCount = Enum.GetValues<Genre>().Max(g => (int)g) + 1;
	private static float[] formatFitTable;
	private static double[] settleRotation;
	private static double[,] settleByDaypart;
	private static bool[] settleFormatActive;
	private static double[] settleNoteRotations;
	private static double[] settleNoteYouth;
	private static double[] settleReachByFormat;
	private static double[] settleSpunByFormat;
	private static double[] settleTalkBuzzPersons;
	private static readonly List<(string Artist, string Region)> settleKeys = new();
	private static readonly List<(string, string)> settleTalkDone = new();
	private static readonly List<Note> emptyNotes = new();
	private static readonly Dictionary<string, MarketRegion> settleById = new(StringComparer.Ordinal);
	private static readonly double[] forgetKeepYouth = BuildPowTable(156d, 128);
	private static readonly double[] forgetKeepAdult = BuildPowTable(277d, 128);
	private static readonly float[] heardKeepTable = BuildPowTableF(CurrencyHalfLifeWeeks, 128);
	private static readonly float[] buzzKeepTable = BuildPowTableF(BuzzHalfLifeWeeks, 128);
	private static readonly float[] affinityRetainTable = BuildPowTableF(52d, 128);
	private static double[] BuildPowTable(double halfLife, int len) {
		var t = new double[len];
		for (int i = 0; i < len; i++) t[i] = Math.Pow(.5, i / halfLife);
		return t;
	}
	private static float[] BuildPowTableF(double halfLife, int len) {
		var t = new float[len];
		for (int i = 0; i < len; i++) t[i] = (float)Math.Pow(.5, i / halfLife);
		return t;
	}
	private static float FormatFit(Genre genre, int formatIdx) {
		int idx = (int)genre * FormatCount + formatIdx;
		float v = formatFitTable[idx];
		if (!float.IsNaN(v)) return v;
		v = StationNetwork.FormatFitForGenre(genre, DemographicCells.Formats[formatIdx]);
		formatFitTable[idx] = v;
		return v;
	}
	private static long settles, cellUpdates;
	private static double playsSum;
	private static int playsCount;

	/// <summary>Audit hook per launch: week, record, act, age group, sex, race, persons, share who know the name.</summary>
	internal static Action<int, string, string, int, int, int, double, double> LaunchSink;

	internal static void Configure(string[] args) {
		var named = args.Where(a => a == Switch || a.StartsWith(Switch + "=", StringComparison.Ordinal)).ToArray();
		if (named.Length > 1) throw new ArgumentException("Name " + Switch + " once.");
		Enabled = named.Length == 1;
		DemographicResponse = args.Contains(ResponseSwitch);
		Replay = args.Contains(ReplaySwitch);
		Relationships = args.Contains("--cell-relationships");
		GroupDraws = args.Contains("--cell-group-draws");
		GenreVariance = args.Contains("--cell-genre-variance");
		ActAffinity = args.Contains("--cell-act-affinity");
		StrongAffinity = args.Contains("--cell-strong-affinity");
		if (StrongAffinity && !ActAffinity)
			throw new ArgumentException("--cell-strong-affinity requires --cell-act-affinity.");
		if (StrongAffinity) GD.Print("CELL_STRONG_AFFINITY on");
		if ((GenreVariance || ActAffinity) && !GroupDraws)
			throw new ArgumentException("Genre variance and act affinity require --cell-group-draws.");
		affinityLaunches = affinityGroups = 0;
		absoluteAffinity = 0;
		Enthusiasm = args.Contains("--cell-enthusiasm");
		RequestCutoff = args.Contains("--cell-request-cutoff");
		FandomExperiment.Configure(args);
		if (RequestCutoff && !Enthusiasm) throw new ArgumentException("--cell-request-cutoff requires --cell-enthusiasm.");
		const string variancePrefix = "--cell-group-variance=";
		var variance = args.SingleOrDefault(a => a.StartsWith(variancePrefix, StringComparison.Ordinal));
		double residual = Math.Max(0, 1 - NamedAppeal.AudibleShare);
		GroupVariance = residual / 3;
		if (variance != null && (!GroupDraws || !double.TryParse(variance[variancePrefix.Length..],
			System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out GroupVariance)
			|| !double.IsFinite(GroupVariance) || GroupVariance < 0 || GroupVariance > residual))
			throw new ArgumentException("Group variance requires group draws and cannot exceed residual taste variance.");
		if ((Relationships || GroupDraws || Enthusiasm) && !DemographicResponse)
			throw new ArgumentException("Audience experiments require " + ResponseSwitch);
		if (GroupDraws && !NamedAppeal.Draw)
			throw new ArgumentException("--cell-group-draws requires named appeal draws.");
		if (Enthusiasm && (!FameGatekeepers.RequestsEnabled || FameGatekeepers.ContactRequestResponse))
			throw new ArgumentException("--cell-enthusiasm requires ordinary listener requests.");
		if (Replay && !DemographicResponse)
			throw new ArgumentException(ReplaySwitch + " requires " + ResponseSwitch + ".");
		responseStats.Clear();
		if (DemographicResponse && (!Enabled || !FanAttachment.RungResponse))
			throw new ArgumentException(ResponseSwitch + " requires " + Switch + " and " + FanAttachment.RungResponseSwitch + ".");
		LearnRate = DefaultLearnRate;
		notes.Clear(); listening.Clear(); dayparts.Clear(); buyerPeopleCache.Clear(); groupPersonsCache.Clear();
		affinityShares.Clear();
		formatFitTable = new float[GenreCount * FormatCount];
		Array.Fill(formatFitTable, float.NaN);
		settles = cellUpdates = 0; playsSum = 0; playsCount = 0;
		launchCurrencies.Clear();
		var currencyNamed = args.Where(a => a == CurrencySwitch || a.StartsWith(CurrencySwitch + "=", StringComparison.Ordinal)).ToArray();
		if (currencyNamed.Length > 1) throw new ArgumentException("Name " + CurrencySwitch + " once.");
		Currency = currencyNamed.Length == 1;
		Alpha = DefaultAlpha; Mid = DefaultMid; HeardHalf = DefaultHeardHalf;
		var shiftNamed = args.Where(a => a.StartsWith(CurrencyShiftSwitch, StringComparison.Ordinal)).ToArray();
		if (shiftNamed.Length > 1) throw new ArgumentException("Name " + CurrencyShiftSwitch + " once.");
		CurrencyShift = 0;
		if (shiftNamed.Length == 1) {
			if (named.Length == 0) throw new ArgumentException(CurrencyShiftSwitch + " requires " + Switch + ".");
			if (!FanAttachment.RungResponse) throw new ArgumentException(CurrencyShiftSwitch + " requires " + FanAttachment.RungResponseSwitch + ".");
			if (!double.TryParse(shiftNamed[0][CurrencyShiftSwitch.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out double shift)
				|| !double.IsFinite(shift) || shift <= 0 || shift > 1.5)
				throw new ArgumentException(CurrencyShiftSwitch + "ALPHA takes a draw shift in (0, 1.5].");
			CurrencyShift = shift;
		}
		CurrencyShiftCap = args.Contains(CurrencyShiftCapSwitch);
		if (CurrencyShiftCap && CurrencyShift <= 0)
			throw new ArgumentException(CurrencyShiftCapSwitch + " requires " + CurrencyShiftSwitch + ".");
		AgeSplit = args.Contains(AgeSplitSwitch);
		if (AgeSplit && named.Length == 0) throw new ArgumentException(AgeSplitSwitch + " requires " + Switch + ".");
		MusicHours = args.Contains(MusicHoursSwitch);
		CurrencyBuyers = args.Contains(CurrencyBuyersSwitch);
		Jukebox = args.Contains(JukeboxSwitch);
		Night = args.Contains(NightSwitch);
		if (Night && !AgeSplit) throw new ArgumentException(NightSwitch + " requires " + AgeSplitSwitch + ".");
		nightPlans.Clear(); nightSkySum = 0; nightSkyCount = 0;
		Tv = args.Contains(TvSwitch);
		if (Tv && named.Length == 0) throw new ArgumentException(TvSwitch + " requires " + Switch + ".");
		tvLearnedPersons = tvSeenPersons = 0; tvAirings = 0;
		if (Jukebox && named.Length == 0) throw new ArgumentException(JukeboxSwitch + " requires " + Switch + ".");
		jukeSum = 0; jukeCount = 0;
		var talkNamed = args.Where(a => a == PeerTalkSwitch || a.StartsWith(PeerTalkSwitch + "=", StringComparison.Ordinal)).ToArray();
		if (talkNamed.Length > 1) throw new ArgumentException("Name " + PeerTalkSwitch + " once.");
		PeerTalk = talkNamed.Length == 1;
		TalkR0 = DefaultTalkR0;
		buzzing.Clear(); buzzingScanned = false;
		radioLearnedPersons = talkLearnedPersons = 0; talkUpdates = 0;
		if (PeerTalk) {
			if (named.Length == 0) throw new ArgumentException(PeerTalkSwitch + " requires " + Switch + ".");
			if (talkNamed[0] != PeerTalkSwitch) {
				if (!double.TryParse(talkNamed[0][(PeerTalkSwitch.Length + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out double r0)
					|| !double.IsFinite(r0) || r0 <= 0 || r0 > 3)
					throw new ArgumentException(PeerTalkSwitch + "=R0 takes an urban-teen reproduction number in (0, 3].");
				TalkR0 = r0;
			}
		}
		var likeNamed = args.Where(a => a == BuzzLikingSwitch || a.StartsWith(BuzzLikingSwitch + "=", StringComparison.Ordinal)).ToArray();
		if (likeNamed.Length > 1) throw new ArgumentException("Name " + BuzzLikingSwitch + " once.");
		BuzzLiking = likeNamed.Length == 1;
		LikeCapR0 = DefaultLikeCapR0;
		likeWeightSum = likeCappedCount = 0; likeCount = 0;
		if (BuzzLiking) {
			if (!PeerTalk) throw new ArgumentException(BuzzLikingSwitch + " requires " + PeerTalkSwitch + ".");
			if (likeNamed[0] != BuzzLikingSwitch) {
				if (!double.TryParse(likeNamed[0][(BuzzLikingSwitch.Length + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out double cap)
					|| !double.IsFinite(cap) || cap <= 0 || cap > 5)
					throw new ArgumentException(BuzzLikingSwitch + "=CAP takes the highest R0 an act may reach, in (0, 5].");
				LikeCapR0 = cap;
			}
		}
		BuzzMatch = args.Contains(BuzzMatchSwitch);
		BuzzSmooth = args.Contains(BuzzSmoothSwitch);
		if (BuzzSmooth && !BuzzMatch) throw new ArgumentException(BuzzSmoothSwitch + " requires " + BuzzMatchSwitch + ".");
		if (BuzzMatch && (!BuzzLiking || LikeCapR0 < TalkR0))
			throw new ArgumentException(BuzzMatchSwitch + " requires " + BuzzLikingSwitch + " with CAP >= R0.");
		if (CurrencyBuyers && currencyNamed.Length == 0) throw new ArgumentException(CurrencyBuyersSwitch + " requires " + CurrencySwitch + ".");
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
	/// <paramref name="like"/>: --cell-buzz-liking's regional response (1 when off or not applicable).
	internal static void Hear(SimulatedArtist artist, Record record, string regionId, float tail, float panelWeight, float jukebox = 0f, float like = 1f, float[] groupLikes = null, float[] response = null) {
		if (!Enabled || artist?.artistId == null || record == null || regionId == null) return;
		if (!Jukebox || !(jukebox > 0f)) jukebox = 0f;
		if (!(tail > 0f) && !(panelWeight > 0f) && jukebox <= 0f) return;
		var key = (artist.artistId, regionId);
		if (!notes.TryGetValue(key, out var list)) notes[key] = list = new List<Note>(2);
		list.Add(new Note(record.recordId, record.primaryGenre, Math.Max(0f, tail), panelWeight, jukebox, float.IsFinite(like) ? Math.Max(0f, like) : 1f) { GroupLikes = groupLikes, Response = response });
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
		settleById.Clear();
		foreach (var r in regions) settleById[r.regionId] = r;
		var byId = settleById;
		int nf = FormatCount;
		int nDays = DemographicCells.Dayparts;
		settleRotation ??= new double[nf];
		settleByDaypart ??= new double[nf, nDays];
		settleFormatActive ??= new bool[nf];
		settleReachByFormat ??= new double[nf];
		settleSpunByFormat ??= new double[nf];
		// --cell-night: the night stations' rotations come from their home regions' notes, and reach regions where the act
		// may have no note of its own.
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		if (affinityMonth != (year, month)) {
			affinityShares.Clear();
			affinityMonth = (year, month);
		}
		var sky = Night ? SkyRotations(year, month, network) : null;
		settleKeys.Clear();
		settleKeys.AddRange(notes.Keys);
		if (sky != null) {
			foreach (var k in SkyKeys(sky, byId.Keys))
				if (!notes.ContainsKey(k)) settleKeys.Add(k);
		}
		settleKeys.Sort((a, b) => {
			int c = string.CompareOrdinal(a.Artist, b.Artist);
			return c != 0 ? c : string.CompareOrdinal(a.Region, b.Region);
		});
		// Defer just the buzz deposits until the week's actual set of audible act-region pairs is known.
		var pending = BuzzMatch ? new List<(CellKnows State, double[] Gains)>(settleKeys.Count) : null;
		double[] hoursTable = DemographicCells.HoursTable(year);
		bool[] youthCohorts = DemographicCells.YouthCohorts(year);
		var formats = DemographicCells.Formats;
		for (int ki = 0; ki < settleKeys.Count; ki++) {
			var key = settleKeys[ki];
			var heardNotes = notes.TryGetValue(key, out var noted) ? noted : emptyNotes;
			if (!byId.TryGetValue(key.Region, out var region)) continue;
			var cs = DemographicCells.For(key.Region);
			var artist = artists?.GetArtist(key.Artist);
			if (cs == null || artist == null) continue;
			var roster = network?.ReportersInRegion(region.regionId);
			var rotation = settleRotation;
			Array.Clear(rotation);
			var byDaypart = AgeSplit ? settleByDaypart : null;
			if (byDaypart != null) Array.Clear(byDaypart);
			var formatActive = settleFormatActive;
			Array.Clear(formatActive);
			int nc = heardNotes.Count;
			bool storeNoteRotations = ActAffinity && nc > 0;
			if (storeNoteRotations) {
				int needed = nc * nf;
				if (settleNoteRotations == null || settleNoteRotations.Length < needed)
					settleNoteRotations = new double[Math.Max(needed, nf * 8)];
				if (AgeSplit && (settleNoteYouth == null || settleNoteYouth.Length < nc))
					settleNoteYouth = new double[Math.Max(nc, 8)];
			}
			bool hasAnyRot = false;
			for (int ni = 0; ni < nc; ni++) {
				var note = heardNotes[ni];
				double youth = AgeSplit ? note.Youth() : 0;
				if (storeNoteRotations && AgeSplit) settleNoteYouth[ni] = youth;
				bool usePanel = note.PanelWeight > 0f && roster != null;
				if (usePanel) {
					Array.Clear(settleReachByFormat);
					Array.Clear(settleSpunByFormat);
					for (int si = 0; si < roster.Count; si++) {
						var s = roster[si];
						float r = s.EffectiveReach();
						if (r <= 0f) continue;
						int fi = DemographicCells.FormatIndex(s.format);
						settleReachByFormat[fi] += r;
						settleSpunByFormat[fi] += StationActMemory.SpinWeight(s.rt?.TierOf(note.RecordId) ?? SpinTier.None) * r;
					}
				}
				int baseOff = ni * nf;
				for (int f = 0; f < nf; f++) {
					double tail = note.Tail * FormatFit(note.Genre, f);
					double rot;
					if (usePanel && settleReachByFormat[f] > 0)
						rot = note.PanelWeight * settleSpunByFormat[f] / settleReachByFormat[f] + (1 - note.PanelWeight) * tail;
					else
						rot = tail;
					if (storeNoteRotations) settleNoteRotations[baseOff + f] = rot;
					rotation[f] += rot;
					if (rot > 0) { hasAnyRot = true; formatActive[f] = true; }
					if (byDaypart != null) {
						var fmt = formats[f];
						for (int t = 0; t < nDays; t++)
							byDaypart[f, t] += rot * DemographicCells.BlockFactor(fmt, t, youth)
								* (MusicHours ? DemographicCells.MusicShare(fmt, t) : 1);
					}
				}
			}
			double juke = 0;
			if (Jukebox) for (int ni = 0; ni < nc; ni++) juke += heardNotes[ni].Juke / JukeboxFull;
			if (juke > 0) { jukeSum += juke; jukeCount++; }
			List<(int Station, double Rot)> skyAct = null;
			if (sky != null && sky.TryGetValue(key.Artist, out var skyList)) {
				skyAct = skyList.Where(x => NightStations[x.Station].GTo(region.regionId) > 0).ToList();
				if (skyAct.Count == 0) skyAct = null;
			}
			if (!hasAnyRot && juke <= 0 && skyAct == null) continue;
			var listen = Listening(region, year, network);
			var night = Night ? NightFor(region, year, month, listen) : null;
			var state = KnowsIn(artist, region.regionId, week, year, youthCohorts, create: true);
			if (ActAffinity && nc > 0)
				LearnAffinity(state, heardNotes, cs, listen, region.regionId, year, hoursTable,
					AgeSplit ? DaypartSharesAll(cs, region.regionId, year, month) : null, settleNoteRotations, settleNoteYouth);
			if (BuzzLiking && nc > 0) {
				float maxLike = heardNotes[0].Like;
				for (int ni = 1; ni < nc; ni++) if (heardNotes[ni].Like > maxLike) maxLike = heardNotes[ni].Like;
				state.l = maxLike;
			}
			if (DemographicResponse && BuzzLiking && nc > 0) {
				state.groupLikes ??= new float[Groups];
				Array.Clear(state.groupLikes);
				for (int ni = 0; ni < nc; ni++) {
					var note = heardNotes[ni];
					for (int g = 0; g < Groups; g++)
						state.groupLikes[g] = Math.Max(state.groupLikes[g], note.GroupLikes?[g] ?? note.Like);
				}
			}
			var gains = pending != null && state.b != null && nc > 0 ? new double[DemographicCells.PerRegion] : null;
			if (gains != null) pending.Add((state, gains));
			double entry = gains == null ? BuzzEntry * LikeWeight(state, count: state.b != null && !BuzzMatch) : 0;
			double[][] allDayparts = byDaypart != null ? DaypartSharesAll(cs, region.regionId, year, month) : null;
			double w0 = DemographicCells.RadioTierWeight[0], w1 = DemographicCells.RadioTierWeight[1], w2 = DemographicCells.RadioTierWeight[2];
			double ts0 = DemographicCells.TierShare[0], ts1 = DemographicCells.TierShare[1], ts2 = DemographicCells.TierShare[2];
			double tw0 = TalkTierWeight[0], tw1 = TalkTierWeight[1], tw2 = TalkTierWeight[2];
			double jw0 = JukeboxTierWeight[0], jw1 = JukeboxTierWeight[1], jw2 = JukeboxTierWeight[2];
			double negLearn = -LearnRate;
			var kArr = state.k;
			var hArr = state.h;
			var bArr = state.b;
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				if (cs[d].Persons <= 0) continue;
				double hours = hoursTable[d >> 1];
				double jukePlays = juke > 0 ? juke * JukeboxPlays(cs[d], year) : 0;
				if (hours <= 0 && jukePlays <= 0) continue;
				double heardRate = 0;
				if (hours > 0) {
					if (byDaypart != null) {
						var shares = allDayparts[d];
						for (int f = 0; f < nf; f++) {
							double lf = listen[d, f];
							if (lf <= 0 || !formatActive[f]) continue;
							double r = 0;
							for (int t = 0; t < nDays; t++)
								r += shares[t] * byDaypart[f, t] * (night != null && t == Evening ? night.Local[d, f] : 1);
							heardRate += lf * r;
						}
						if (night != null && skyAct != null) heardRate += shares[Evening] * SkyRate(night, d, skyAct);
					} else {
						for (int f = 0; f < nf; f++) {
							double rot = rotation[f];
							if (rot != 0) heardRate += listen[d, f] * rot;
						}
					}
				}
				if ((heardRate <= 0 || hours <= 0) && jukePlays <= 0) continue;
				double plays = Math.Max(0, 7 * hours * PlaysPerHour * heardRate);
				playsSum += plays; playsCount++;
				if (hArr != null) hArr[d] += (float)(plays + jukePlays);
				int i0 = d * DemographicCells.Tiers;
				double newKnows = 0, buzzIn = 0;
				{
					double learned = 1 - Math.Exp(negLearn * (plays * w0 + jukePlays * jw0));
					double gain = (1 - kArr[i0]) * learned;
					kArr[i0] = (float)(kArr[i0] + gain);
					newKnows += ts0 * gain;
					buzzIn += ts0 * tw0 * gain;
				}
				{
					double learned = 1 - Math.Exp(negLearn * (plays * w1 + jukePlays * jw1));
					double gain = (1 - kArr[i0 + 1]) * learned;
					kArr[i0 + 1] = (float)(kArr[i0 + 1] + gain);
					newKnows += ts1 * gain;
					buzzIn += ts1 * tw1 * gain;
				}
				{
					double learned = 1 - Math.Exp(negLearn * (plays * w2 + jukePlays * jw2));
					double gain = (1 - kArr[i0 + 2]) * learned;
					kArr[i0 + 2] = (float)(kArr[i0 + 2] + gain);
					newKnows += ts2 * gain;
					buzzIn += ts2 * tw2 * gain;
				}
				if (bArr != null) {
					if (gains != null) gains[d] = buzzIn;
					else bArr[d] = (float)Math.Min(1, bArr[d] + GroupEntry(state, d, entry) * buzzIn);
					radioLearnedPersons += cs[d].Persons * newKnows;
				}
				cellUpdates++;
			}
			settles++;
			if (bArr != null) buzzing.Add(key);
		}
		if (pending is { Count: > 0 }) {
			int stride = DemographicResponse ? Groups : 1;
			var weights = new double[pending.Count * stride];
			for (int i = 0; i < pending.Count; i++)
				for (int g = 0; g < stride; g++)
					weights[i * stride + g] = DemographicResponse ? pending[i].State.groupLikes[g] : pending[i].State.l.Value;
			MatchBuzzWeights(weights, LikeCapR0 / TalkR0);
			for (int i = 0; i < pending.Count; i++) {
				var (state, gains) = pending[i];
				if (DemographicResponse) {
					for (int g = 0; g < stride; g++) {
						double w = weights[i * stride + g];
						state.groupLikes[g] = (float)w;
						likeWeightSum += w; likeCount++;
						if (w >= LikeCapR0 / TalkR0) likeCappedCount++;
					}
				} else state.l = (float)weights[i];
				double entry = BuzzEntry * LikeWeight(state, count: !DemographicResponse);
				for (int d = 0; d < gains.Length; d++)
					state.b[d] = (float)Math.Min(1, state.b[d] + GroupEntry(state, d, entry) * gains[d]);
			}
		}
		notes.Clear();
		if (PeerTalk) Talk(week, year, byId, artists);
	}

	// Scale to mean one after clipping. Peel off capped weights largest first, then distribute
	// the remaining budget proportionally. If only zeros remain they split the residual equally.
	internal static void MatchBuzzWeights(double[] weights, double cap) {
		var order = Enumerable.Range(0, weights.Length).OrderBy(i => weights[i]).ToArray();
		double[] sums = new double[weights.Length];
		for (int i = 0; i < order.Length; i++) sums[i] = (i == 0 ? 0 : sums[i - 1]) + weights[order[i]];
		double budget = weights.Length;
		for (int i = order.Length - 1; i >= 0; i--) {
			int index = order[i];
			double share = sums[i] > 0 ? budget * weights[index] / sums[i] : budget / (i + 1);
			weights[index] = Math.Min(cap, share);
			budget -= weights[index];
		}
	}

	/// <summary>--cell-peer-talk: one week of talk for every act with buzz in a region, after the radio pass.</summary>
	private static void Talk(int week, int year, Dictionary<string, MarketRegion> byId, ArtistManager artists) {
		if (artists == null) return;
		if (!buzzingScanned) {
			buzzingScanned = true; // after a load: the set is not saved, so rebuild it from the cells' buzz
			foreach (var a in artists.GetAllArtists()) if (a.cellKnows != null)
				foreach (var pair in a.cellKnows) if (pair.Value.b != null && pair.Value.b.Any(x => x > 0)) buzzing.Add((a.artistId, pair.Key));
		}
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		double season = month is 6 or 7 or 8 ? TalkSummer : 1;
		settleTalkDone.Clear();
		var done = settleTalkDone;
		int n = DemographicCells.PerRegion;
		settleTalkBuzzPersons ??= new double[n];
		var buzzPersons = settleTalkBuzzPersons;
		bool[] youthCohorts = DemographicCells.YouthCohorts(year);
		foreach (var key in buzzing) {
			var artist = artists.GetArtist(key.Artist);
			if (artist == null || !byId.TryGetValue(key.Region, out var region)) { done.Add(key); continue; }
			var cs = DemographicCells.For(key.Region);
			var state = KnowsIn(artist, key.Region, week, year, youthCohorts, create: false);
			if (cs == null || state?.b == null) { done.Add(key); continue; }
			bool south = key.Region == "deepsouth";
			// Buzzing persons per (cohort, urban, sex, race), read before anyone learns this week.
			double maxBuzz = 0;
			for (int d = 0; d < n; d++) { buzzPersons[d] = cs[d].Persons * state.b[d]; maxBuzz = Math.Max(maxBuzz, state.b[d]); }
			if (maxBuzz < 1e-5) { Array.Clear(state.b); done.Add(key); continue; }
			double entry = BuzzEntry * LikeWeight(state, count: false);
			for (int d = 0; d < n; d++) {
				double beta = TalkRate(cs[d], year) * season;
				if (beta <= 0 || cs[d].Persons <= 0) continue;
				double heard = 0, pool = 0;
				for (int x = 0; x < DemographicCells.Sexes; x++) for (int rc = 0; rc < DemographicCells.Races; rc++) {
					double w = (x == cs[d].Sex ? 1 : CrossSexTalk) * (rc == cs[d].Race ? 1 : south ? 0 : CrossRaceTalk);
					if (w <= 0) continue;
					int o = DemographicCells.Index(cs[d].Cohort, x, rc, cs[d].Urban);
					heard += w * buzzPersons[o]; pool += w * cs[o].Persons;
				}
				if (heard <= 0 || pool <= 0) continue;
				double learned = 1 - Math.Exp(-beta * heard / pool);
				double buzzIn = 0, newKnows = 0;
				for (int t = 0; t < DemographicCells.Tiers; t++) {
					int i = d * DemographicCells.Tiers + t;
					double gain = (1 - state.k[i]) * learned;
					state.k[i] = (float)(state.k[i] + gain);
					newKnows += DemographicCells.TierShare[t] * gain;
					buzzIn += DemographicCells.TierShare[t] * TalkTierWeight[t] * gain;
				}
				state.b[d] = (float)Math.Min(1, state.b[d] + GroupEntry(state, d, entry) * buzzIn);
				talkLearnedPersons += cs[d].Persons * newKnows;
				talkUpdates++;
			}
		}
		foreach (var key in done) buzzing.Remove(key);
	}

	internal static double GroupEntry(CellKnows state, int cell, double fallback) =>
		DemographicResponse && BuzzLiking && state.groupLikes != null
			? BuzzEntry * Math.Min(LikeCapR0 / TalkR0, state.groupLikes[cell / (DemographicCells.Races * DemographicCells.Urbans)])
			: fallback;

	/// <summary>--cell-buzz-liking: the multiplier on buzz entry, the act's last regional response capped so R0 stays at
	/// most <see cref="LikeCapR0"/>; 1 when off or never set.</summary>
	private static double LikeWeight(CellKnows state, bool count) {
		if (!BuzzLiking || state?.l is not float like) return 1;
		double cap = LikeCapR0 / TalkR0, w = Math.Min(like, cap);
		if (count) { likeWeightSum += w; likeCount++; if (like >= cap) likeCappedCount++; }
		return w;
	}

	/// <summary>Weekly contacts per buzzing person for a cell (answer 2): urban teens .65, rural teens .325, 20-29 .2,
	/// 30 and over .035, under 12 none; averaged over the band's ages.</summary>
	private static double TalkRate(in DemographicCells.Cell cell, int year) {
		bool urban = cell.Urban == 1;
		double sum = 0;
		int years = FanCohorts.BirthLast[cell.Cohort] - FanCohorts.BirthFirst[cell.Cohort] + 1;
		for (int b = FanCohorts.BirthFirst[cell.Cohort]; b <= FanCohorts.BirthLast[cell.Cohort]; b++) {
			double age = year - b;
			sum += age < 12 ? 0 : age < 20 ? (urban ? TalkUrbanTeen : TalkRuralTeen) : age < 30 ? TalkTwenties : TalkAdult;
		}
		return sum / years;
	}

	/// <summary>--cell-jukebox: plays a week a person in the cell hears of a record on most of the region's jukeboxes
	/// (authored, provisional): 12-19 2.0, 20-29 1.5, 30 and over .3, under 12 none; rural x .6 (fewer boxes, fewer
	/// visits); Black cells x 1.3 (the neighbourhood tavern and cafe box). Averaged over the band's ages.</summary>
	internal static double JukeboxPlays(in DemographicCells.Cell cell, int year) {
		double sum = 0;
		int years = FanCohorts.BirthLast[cell.Cohort] - FanCohorts.BirthFirst[cell.Cohort] + 1;
		for (int b = FanCohorts.BirthFirst[cell.Cohort]; b <= FanCohorts.BirthLast[cell.Cohort]; b++) {
			double age = year - b;
			sum += age < 12 ? 0 : age < 20 ? 2.0 : age < 30 ? 1.5 : .3;
		}
		return sum / years * (cell.Urban == 1 ? 1 : .6) * (cell.Race == 0 ? 1.3 : 1);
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
		return DaypartSharesAll(cs, regionId, year, month)[d];
	}

	private static double[][] DaypartSharesAll(DemographicCells.Cell[] cs, string regionId, int year, int month) {
		var key = (regionId, year, month);
		if (!dayparts.TryGetValue(key, out var all)) {
			all = new double[DemographicCells.PerRegion][];
			for (int i = 0; i < DemographicCells.PerRegion; i++) all[i] = DemographicCells.DaypartShares(cs[i], year, month);
			dayparts[key] = all;
		}
		return all;
	}

	private static CellKnows KnowsIn(SimulatedArtist artist, string regionId, int week, int year, bool create) =>
		KnowsIn(artist, regionId, week, year, DemographicCells.YouthCohorts(year), create);

	/// <summary>The act's cells in a region, decayed to <paramref name="week"/>.</summary>
	private static CellKnows KnowsIn(SimulatedArtist artist, string regionId, int week, int year, bool[] youthCohorts, bool create) {
		var map = artist.cellKnows;
		if (map == null) { if (!create) return null; map = artist.cellKnows = new Dictionary<string, CellKnows>(StringComparer.Ordinal); }
		if (!map.TryGetValue(regionId, out var state)) {
			if (!create) return null;
			map[regionId] = state = new CellKnows { k = new float[DemographicCells.PerRegion * DemographicCells.Tiers], week = week };
			if (TrackHeard) state.h = new float[DemographicCells.PerRegion];
			if (PeerTalk) state.b = new float[DemographicCells.PerRegion];
			return state;
		}
		if (TrackHeard && state.h == null) state.h = new float[DemographicCells.PerRegion];
		if (PeerTalk && state.b == null) state.b = new float[DemographicCells.PerRegion];
		if (week > state.week) {
			int dt = week - state.week;
			var cs = DemographicCells.For(regionId);
			var hArr = state.h;
			var bArr = state.b;
			var kArr = state.k;
			float heardKeep = hArr != null ? (dt < heardKeepTable.Length ? heardKeepTable[dt] : (float)Math.Pow(.5, dt / CurrencyHalfLifeWeeks)) : 1f;
			float buzzKeep = bArr != null ? (dt < buzzKeepTable.Length ? buzzKeepTable[dt] : (float)Math.Pow(.5, dt / BuzzHalfLifeWeeks)) : 1f;
			if (state.affinity != null) {
				float retain = AffinityRetention(dt);
				for (int i = 0; i < state.affinity.Length; i++) state.affinity[i] *= retain;
			}
			double keepY = dt < forgetKeepYouth.Length ? forgetKeepYouth[dt] : Math.Pow(.5, dt / 156d);
			double keepA = dt < forgetKeepAdult.Length ? forgetKeepAdult[dt] : Math.Pow(.5, dt / 277d);
			float fKeepY = (float)keepY, fKeepA = (float)keepA;
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				float fKeep = youthCohorts[cs[d].Cohort] ? fKeepY : fKeepA;
				int i0 = d * DemographicCells.Tiers;
				kArr[i0] *= fKeep;
				kArr[i0 + 1] *= fKeep;
				kArr[i0 + 2] *= fKeep;
				if (hArr != null) hArr[d] *= heardKeep;
				if (bArr != null) bArr[d] *= buzzKeep;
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
		int dt = week - state.week;
		double keepY = 1, keepA = 1;
		bool[] youthCohorts = null;
		if (dt > 0) {
			keepY = dt < forgetKeepYouth.Length ? forgetKeepYouth[dt] : Math.Pow(.5, dt / 156d);
			keepA = dt < forgetKeepAdult.Length ? forgetKeepAdult[dt] : Math.Pow(.5, dt / 277d);
			youthCohorts = DemographicCells.YouthCohorts(year);
		}
		double ts0 = DemographicCells.TierShare[0], ts1 = DemographicCells.TierShare[1], ts2 = DemographicCells.TierShare[2];
		var kArr = state.k;
		for (int d = 0; d < DemographicCells.PerRegion; d++) {
			double keep = dt > 0 ? (youthCohorts[cs[d].Cohort] ? keepY : keepA) : 1;
			int i0 = d * DemographicCells.Tiers;
			share[d] = (ts0 * kArr[i0] + ts1 * kArr[i0 + 1] + ts2 * kArr[i0 + 2]) * keep;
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
	internal static double LaunchCurrency(SimulatedArtist artist, MarketRegion region, int year, AudienceLedger.View ledger = null, int r = -1) {
		if (!TrackHeard || artist?.cellKnows == null || !artist.cellKnows.TryGetValue(region.regionId, out var state) || state.h == null) return 0;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? state.week;
		var share = CellShares(artist, region.regionId, week, year);
		var cs = DemographicCells.For(region.regionId);
		double keep = week > state.week ? Math.Pow(.5, (week - state.week) / CurrencyHalfLifeWeeks) : 1;
		double known = 0, current = 0;
		var buyers = CurrencyBuyers && ledger != null && r >= 0 ? BuyerWeights(region, year, ledger, r) : null;
		for (int d = 0; d < DemographicCells.PerRegion; d++) {
			double w = (buyers?[d] ?? cs[d].Persons) * share[d];
			if (w <= 0) continue;
			known += w;
			current += w * (1 - Math.Pow(.5, state.h[d] * keep / HeardHalf));
		}
		double c = known > 0 ? current / known : 0;
		launchCurrencies.Add(c);
		return c;
	}

	/// <summary>--cell-currency-buyers: each cell's knows heads in the ledger per person who knows the name:
	/// sum over segments of the raked persons x the ledger reach of (segment, cohort) / the raked persons of (segment,
	/// cohort). The reach carries FanCohorts.Mix, so a cohort's buying rate weights its cells.</summary>
	private static double[] BuyerWeights(MarketRegion region, int year, AudienceLedger.View ledger, int r) {
		var m = DemographicCells.Raked(region, year);
		var cs = DemographicCells.For(region.regionId);
		int ns = DemographicCells.Segments.Length;
		var bkey = (region.regionId, year);
		double[,] people;
		if (buyerPeopleCache.TryGetValue(bkey, out var cached) && ReferenceEquals(cached.M, m)) {
			people = cached.People;
		} else {
			people = new double[ns, FanCohorts.Count];
			for (int d = 0; d < DemographicCells.PerRegion; d++)
				for (int s = 0; s < ns; s++) people[s, cs[d].Cohort] += m[d, s];
			buyerPeopleCache[bkey] = (m, people);
		}
		var w = new double[DemographicCells.PerRegion];
		for (int d = 0; d < DemographicCells.PerRegion; d++) {
			int c = cs[d].Cohort;
			for (int s = 0; s < ns; s++)
				if (people[s, c] > 0) w[d] += m[d, s] * ledger.Reach[r, s, c] / people[s, c];
		}
		return w;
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
		if (DemographicResponse) ReportResponse();
		if (GenreVariance || ActAffinity)
			GD.Print(FormattableString.Invariant($"CELL_FAME genreVariance={GenreVariance} affinity={ActAffinity} regionLaunches={affinityLaunches} meanAbsoluteShift={absoluteAffinity / Math.Max(1, affinityGroups):R}"));
		if (Relationships || GroupDraws || Enthusiasm)
			GD.Print(FormattableString.Invariant($"CELL_EXPERIMENT relationships={Relationships} groupDraws={GroupDraws} enthusiasm={Enthusiasm} requestCutoff={RequestCutoff} variance={GroupVariance:R}"));
		GD.Print(FormattableString.Invariant(
			$"CELL_EXPOSURE learnRate={LearnRate:0.###} playsPerHour={PlaysPerHour} ageSplit={AgeSplit} musicHours={MusicHours} jukebox={Jukebox} meanJuke={(jukeCount > 0 ? jukeSum / jukeCount : 0):0.###} actRegionWeeks={settles} cellUpdates={cellUpdates} meanPlaysHeard={(playsCount > 0 ? playsSum / playsCount : 0):0.###}"));
		if (PeerTalk) GD.Print(FormattableString.Invariant(
			$"CELL_PEER_TALK r0={TalkR0:0.###} buzzEntry={BuzzEntry:0.###} talkUpdates={talkUpdates} radioLearnedPersons={radioLearnedPersons:0} talkLearnedPersons={talkLearnedPersons:0} talkShare={(radioLearnedPersons + talkLearnedPersons > 0 ? talkLearnedPersons / (radioLearnedPersons + talkLearnedPersons) : 0):0.###} buzzLiking={BuzzLiking} likeCapR0={LikeCapR0:0.###} meanLikeWeight={(likeCount > 0 ? likeWeightSum / likeCount : 1):0.###} cappedShare={(likeCount > 0 ? likeCappedCount / likeCount : 0):0.###} likeWeeks={likeCount}"));
		if (BuzzMatch) GD.Print(FormattableString.Invariant(
			$"CELL_BUZZ_MATCH smooth={BuzzSmooth} pairs={likeCount} meanWeight={(likeCount > 0 ? likeWeightSum / likeCount : 0):0.########}"));
		if (Night) GD.Print(FormattableString.Invariant(
			$"CELL_NIGHT stations={NightStations.Length} meanEveningSkyShare={(nightSkyCount > 0 ? nightSkySum / Math.Max(1, nightPersons) : 0):0.###} plans={nightPlans.Count}"));
		if (Tv) GD.Print(FormattableString.Invariant(
			$"CELL_TV learn={TvLearn} airings={tvAirings} seenPersons={tvSeenPersons:0} learnedPersons={tvLearnedPersons:0}"));
		if (!TrackHeard) return;
		var sorted = launchCurrencies.OrderBy(c => c).ToList();
		double median = sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
		GD.Print(FormattableString.Invariant(
			$"CELL_CURRENCY buyers={CurrencyBuyers} alpha={Alpha:0.###} mid={Mid:0.###} heardHalf={HeardHalf:0.###} shift={CurrencyShift:0.###} shiftCap={CurrencyShiftCap} regionLaunches={sorted.Count} medianCurrency={median:0.###} above25={(sorted.Count == 0 ? 0 : sorted.Count(c => c > .25) / (double)sorted.Count):0.###}"));
	}
}

/// <summary>An act's per-cell knowledge of its name in one region (<see cref="CellExposure"/>): share who know it, by
/// demographic cell x engagement tier, as of <see cref="week"/>.</summary>
public sealed class CellKnows {
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float[] affinity;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float[] groupLikes;
	public float[] k;
	/// <summary>--cell-currency: plays heard per person per cell, decaying with a 13-week half-life.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float[] h;
	/// <summary>--cell-peer-talk: share of the cell buzzing about the act, decaying with a 2.5-week half-life.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float[] b;
	/// <summary>--cell-buzz-liking: the act's last regional response (the best-liked record on the air).</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? l;
	public int week;
}
