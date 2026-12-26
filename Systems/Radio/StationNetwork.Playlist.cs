using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Phase 3: the weekly playlist decision (design doc a 3.2-3.4). Once per reporter station per week
/// it scores every eligible record's candidacy, fills its High/Mid/Light slots, and drops the rest --
/// with tier inertia (stickiness) and the re-add hysteresis that protects the returns-to-#1 metric.
///
/// Runs in SimulateWeek AFTER sales (candidacy reads this week's settled salesSupport) and BEFORE the
/// radioPlay aggregation. All randomness uses the network's own RNG, never the global GD stream, so
/// with REPORTER_PANEL_WEIGHT at 0 this phase still produces byte-identical simulation output; it only
/// starts moving radioPlay once the weight is dialled in (Phase 2b).
/// </summary>
public sealed partial class StationNetwork {

	// ---- candidacy weights (doc a 3.2). Provisional; Phase 2b tunes against the V3.1 economy. ----
	private const float REL_WEIGHT = 0.5f;
	private const float LOYALTY_WEIGHT = 0.3f;
	private const int BURN_ONSET = 8;          // weeks in rotation before burn starts biting
	private const float BURN_DECAY = 0.96f;    // per-week candidacy decay past onset
	internal const float HEAT_FOLLOW = 0.5f;    // how hard PDs chase national radioHeat
	internal const float TRADE_WEIGHT = 0.3f;   // the trade "pick" bandwagon
	private const float INTEGRATION_CROSSOVER = 0.6f;  // RnB/Soul onto Top40 as integration rises

	// ---- album-rock crossover onto Top 40 (radio branch, 2026-08) ----
	// Top40's admittance set is MainstreamAM + Youth ONLY, so a genre routed to UndergroundFM/CollegeFolk
	// scores ~0.32 on the format that carries ~70% of 1969 panel voice, while Bubblegum/BritishPop/TeenPop
	// score 1.000. That is a 3.2x candidacy gap on the whole panel, and it is why PsychRock, FolkRock,
	// HardRock and CountryRock take 7 decade slots against an 81-slot benchmark on healthy market share.
	// The gap is not historical. Boss Top 40 played the album-rock singles: "Light My Fire", "Crimson and
	// Clover", "Born to Be Wild" were AM hits, and the benchmark's own PsychRock row (9/10 slots at
	// 1967-68) is counting exactly those. Raising the FM reporting weight cannot express this -- FM is 6
	// of 77 stations, ~2.4% of panel voice, so it moved PsychRock's reach-weighted voice 28 -> 30 against
	// Bubblegum's 80 and the family stayed at zero. The access has to come from Top 40 because that is
	// where the audience was.
	//
	// Ramped, not flat: 0 through 1965 (Top 40 was not playing album cuts and the segments barely exist),
	// then linear to 0.45 by 1969. Deliberately partial -- a Boss station played the rock HITS, it did not
	// programme the underground the way an FM station did. Mirrors INTEGRATION_CROSSOVER in shape and
	// intent. Note this also lifts the CollegeFolk-routed genres (ContemporaryFolk, SingerSongwriter);
	// those now carry explicit zero rows in ChartSlotBenchmark so the guard can hold them down.
	private const float ROCK_CROSSOVER_MAX = 0.45f;
	private const int ROCK_CROSSOVER_START_YEAR = 1965;
	private const int ROCK_CROSSOVER_FULL_YEAR = 1969;

	private static float RockCrossover(int year) => year <= ROCK_CROSSOVER_START_YEAR ? 0f
		: ROCK_CROSSOVER_MAX * Mathf.Min(1f, (year - ROCK_CROSSOVER_START_YEAR)
			/ (float)(ROCK_CROSSOVER_FULL_YEAR - ROCK_CROSSOVER_START_YEAR));

	// ---- genre lifecycle vitality (radio branch fix). FormatMatch is a STATIC per-genre segment
	// routing: it never decays, so the panel keeps a format-appropriate but historically fading genre
	// (BritishPop, Bubblegum) in heavy rotation late-decade, and that airplay pumps units (conversion
	// reads radioHeat) -- doubling BritishPop's late marketUnits vs V3.1 at an identical baseline. This
	// pull re-introduces the lifecycle decay the old tail-only radio carried: candidacy is scaled by the
	// genre's CURRENT national acceptance (which decays with zeitgeist/lifecycle), so a fading genre
	// loses panel presence relative to its fixed formatMatch. PULL=0 is byte-identical to the un-scaled
	// panel; PULL=1 makes candidacy fully proportional to acceptance. Applied only when the genre-market
	// v2 acceptance surface is live (neutral 1.0 otherwise, preserving prewarm/non-v2 output).
	private const float PANEL_LIFECYCLE_PULL = 0.6f;

	// ---- chart-referenced vacuum guard (radio branch fix, phase 2). The vitality PULL fades a
	// decliner, but the panel over-plays format-perfect Top40 pop that is still rising -- Bubblegum
	// (57 of 100 year-end slots at 1969 vs a 9-slot benchmark), TeenPop-66 (39 vs 6) -- and that airplay
	// STEALS year-end chart slots from Soul (6 vs 28) and SunshinePop (~0 vs 12). This is a CHART-side
	// distortion (chart slots, not market units), so the guard is referenced to the hand-counted year-end
	// slot benchmark (GenreCatalog.TryGetChartSlotShare), NOT the market-share target. An earlier
	// market-referenced version fired on early RnR's huge MARKET over and shed a vacuum onto TradPop
	// (+12.8pp) -- damage that traced entirely to the market reference. The chart reference fires on the
	// genres actually over-CHARTING (late Pop), and reroutes to the genres under-charting (Soul/Sunshine),
	// which are under on BOTH channels, so the recipients improve rather than inflate. A DEADBAND plus an
	// absolute MIN_OVER gate keep small/noise overs untouched and let a 0-slot benchmark still trip only
	// on a real over. RnR is EXEMPT: its market is pinned by its baseline keyframe (not the guard) and its
	// late-decade chart counts are flagged misclassification in the catalog, so damping its airplay would
	// only re-crash its market and re-inflate TradPop. PULL=0 is neutral.
	//
	// The guard is GATED to 1965+. The slot-theft distortion is entirely a late-decade phenomenon
	// (Bubblegum 1967+, Soul under 1965+, TeenPop-66); the early decade is a different regime dominated by
	// RnR/TradPop and is tuned by baseline keyframes + per-genre RadioAcceptance, not the panel. Firing the
	// guard early only thrashed it -- rerouting damped-Folk airplay into a TradPop over-chart, and (with
	// RnR exempt) feeding RnR as a sink so it over-charted MORE. Gating past 1965 makes the recipients
	// (Soul/SunshinePop/late-TradPop, all under late) beneficial and makes RnR's exemption moot (RnR ~0).
	private const float CHART_GUARD_PULL = 0.7f;
	private const float CHART_GUARD_FLOOR = 0.35f;      // never damp a single genre below this
	private const float CHART_GUARD_DEADBAND = 1.3f;    // only fire when realized slot share > target * this
	// MIN_OVER 0.03 -> 0.05 with the top-20 realized metric below: the denominator shrank from ~100
	// charting records to ~20, so 0.03 was 0.6 of a record and fired on noise. 0.05 is one full top-20
	// record, the same "a real over, not a rounding" intent the 0.03 carried against the old denominator.
	private const float CHART_GUARD_MIN_OVER = 0.05f;   // ...AND at least this many slots (share) over target

	// ---- REALIZED METRIC: the top 20, not the whole chart (radio branch, station-mix rebuild) ----
	// The guard compared two DIFFERENT OBJECTS. Its target is GenreCatalog.ChartSlotBenchmark -- a
	// hand-count of the year-end recap, which is the top 100 records RANKED BY CUMULATIVE POINTS. Its
	// realized was a genre's share of weekly charting-record COUNT, which is presence, not rank. A genre
	// that charts a few records very high reads low on count and high on the recap; one that charts many
	// records at #60-90 reads the reverse. Measured on mix4-decade at 1969, Bubblegum held 14.8% of
	// charting-record-weeks and 37 of the 100 year-end slots -- so the guard computed a 0.725 damp where
	// the object it is referenced to called for 0.47, and Bubblegum ran 74 decade slots against a 16-slot
	// benchmark. The same error runs the other way: Country and RnB chart broad and low (mean position
	// 60-64, ZERO top-10 weeks in 1969) so the count metric OVER-read them and the guard damped genres
	// that were already under their benchmark.
	//
	// Tallying only the top 20 fixes it. Against the year-end slot count, per genre-year on the
	// radio-chartguard-1001 decade: count share r=0.902 (MAE 1.93 slots), top-20 share r=0.992 (MAE 0.51).
	// Smooth alternatives were tested and are worse -- inverse-position^4 r=0.985, raw chart points r=0.977
	// (points loses because the recap TAKES the top 100 and counts slots, which weights the head harder
	// than points alone). The top 20 is also the honest statement of what the recap measures: a year-end
	// slot is bought at the top of the chart, not by being present on it.
	private const int CHART_GUARD_RANK_DEPTH = 20;
	// START YEAR 1965 -> 1960. The earlier note said firing the guard early "only thrashed it --
	// rerouting damped-Folk airplay into a TradPop over-chart, and (with RnR exempt) feeding RnR as a
	// SINK so it over-charted MORE". That failure is now understood to be a consequence of the
	// exemption, not of the early gate: with the single biggest early over-charter held immune, every
	// slot the guard freed had exactly one place to go. Removing RockAndRoll from ChartGuardExempt (see
	// below) changes the experiment. The TradPop half of that warning has also expired -- TradPop now
	// runs UNDER its early benchmark (39 vs 53 on mix3-156), so it is a valid recipient rather than an
	// over-chart risk.
	private const int CHART_GUARD_START_YEAR = 1960;

	// ---- tier inertia (doc a 3.3). Bonus resists demotion; scaled by autonomy (Boss churns fast). ----
	private static float TierInertiaBase(SpinTier tier) => tier switch {
		SpinTier.High => 0.18f,
		SpinTier.Mid => 0.10f,
		SpinTier.Light => 0.04f,
		_ => 0f
	};

	// ---- break-claim staking (doc c) ----
	private const int CLAIM_MAX_CHART_POS = 60;    // must be uncharted or below #60 to earn a claim

	// ---- anti-oscillation (doc a 3.4, NON-NEGOTIABLE) ----
	private const int MIN_READD_WEEKS = 4;         // a dropped record is locked out this long

	// ---- circulation filter: a record is a fresh candidate only if it is actually in play. ----
	private static bool InCirculation(RecordRuntimeData r, float support) =>
		r.radioHeat > 0.02f || r.currentPosition > 0 || support > 0.05f;

	// Format -> the audience segments its playlist admits, each with an admittance WEIGHT (basis of
	// formatMatch). Weight 1.0 means the format programmes that segment as fully as a specialist
	// would; below 1.0 means it carries the music but not on equal terms. Segment names are stored
	// pre-stringified because GenreProfile.SegmentWeights is keyed by string and this runs per
	// station per record per week -- Enum.ToString() in that loop was a per-call allocation.
	private static readonly Dictionary<StationFormat, (string Seg, float W)[]> FormatSegments = new() {
		// RegionalLatin is NOT admitted by Top40 in general -- only latin-leaning stations carry it
		// (handled in FormatMatch). Admitting it here on every Top40 reporter over-charted LatinPop.
		[StationFormat.Top40] = new[] { ("MainstreamAM", 1f), ("Youth", 1f) },
		[StationFormat.RnB] = new[] { ("UrbanRnB", 1f) },
		[StationFormat.Country] = new[] { ("CountryWestern", 1f) },
		[StationFormat.MOR] = new[] { ("AdultMOR", 1f), ("FamilyChildrens", 1f) },
		[StationFormat.Jazz] = new[] { ("JazzHiFiClassical", 1f) },
		[StationFormat.Gospel] = new[] { ("GospelChurch", 1f) },
		[StationFormat.UndergroundFM] = new[] { ("UndergroundFM", 1f), ("CollegeFolk", 1f) },
		// The personality-era generalist: broad admittance across the mainstream segments. CountryWestern
		// at 0.35, not 1.0 (radio branch, 2026-08): admitting it at full weight made a country record a
		// PERFECT 1.000 match on FullService -- the same score as Bubblegum or British Pop -- on a format
		// carrying 44.7% of 1960 panel reach, which is the mechanical source of Country's early-decade
		// chart over-count. A block-programmed full-service station did carry a country hour; it did not
		// programme country the way a country station did. The other five segments stay at 1.0 so this
		// moves Country and nothing else -- deliberately surgical, since Soul's 1.000 on FullService is
		// the branch's hardest-won calibration (88 -> 175 decade slots) and must not be disturbed here.
		// CollegeFolk 0.40: no CollegeFolk specialist exists on the dial before UndergroundFM arrives in
		// 1967, so a FullService admittance of 1.0 made the generalist Folk's ONLY outlet -- and a
		// perfect one, so Folk ran 35 slots against a 5-slot benchmark once the mix rebuild restored
		// FullService to ~47% of reach. A weekend folk block is not the core rotation. On its own this
		// fixed Folk (35 -> 6) and RnB (err 25 -> 14) but sent RockAndRoll 54 -> 102 against a 38
		// benchmark, because FullService matches RnR, TradPop, TeenPop, Folk and Soul ALL at 1.000, so
		// damping one hands its slots to the next. It is kept here PAIRED with the early chart guard
		// below, which is what absorbs the RnR vacuum. Do not re-enable one without the other.
		// CountryWestern 0.35 -> 0.55 (radio branch, station-mix rebuild): the early-Country boost. The
		// 0.35 was set when the panel over-charted Country 16/14/11 against a 9/7/7 benchmark; paired with
		// the routing am .40->.20 and the 0.10 reporting weight it OVERSHOT, and Country now runs 5/0/3/3
		// early -- a 25-slot deficit over 1960-63 on a healthy 4.6-6.4% market share. This is the right
		// lever for an EARLY-ONLY correction without a year gate: its effect is proportional to
		// FullService's reach, which the station-mix rebuild takes from 49% in 1961 to 7% in 1969, so the
		// same constant is ~7x louder in the years that need it. Country's FullService match goes
		// 0.604 -> 0.712; Top40 (0.308) and the Country-format specialist are untouched. Watch 1966-67,
		// which already run 5/3 against a 2/2 benchmark -- if they inflate, gate this rather than trim it.
		[StationFormat.FullService] = new[] {
			("MainstreamAM", 1f), ("Youth", 1f), ("AdultMOR", 1f),
			("CollegeFolk", 0.40f), ("UrbanRnB", 1f), ("CountryWestern", 0.55f) },
	};

	// Per-record factors that don't vary by station, cached once per week to keep the 63-station
	// sweep cheap.
	private struct RecordFactors {
		public RecordRuntimeData rec;
		public string id, labelId, artistId;
		public Genre canonical;
		public GenreFamily family;
		public GenreProfile profile;   // market-side routing (SegmentWeights); may be null
		public float support;          // GetSalesSupportRatio (base; exponent applied per station)
		public float quality;          // 0..1
		public float heatPull;         // 1 + radioHeat*HEAT_FOLLOW + tradePick*TRADE_WEIGHT
		public float vitality;         // genre lifecycle acceptance scaling (PANEL_LIFECYCLE_PULL); 1 = off
		public bool inCirculation;     // false = fading catalog; a candidate only if already on a playlist
		public bool nameTrialEligible;
	}

	// RockAndRoll's exemption is REMOVED (radio branch, station-mix rebuild). The original reason was
	// that damping RnR's airplay would re-crash the market its baseline keyframe pins -- but that
	// reasoning came from the RadioAcceptance experiment, and RA is a DIFFERENT CHANNEL: it multiplies
	// genreAcceptance inside UpdateRadioHeat, so it feeds radioHeat -> conversionRate -> units. The
	// panel guard damps station CANDIDACY only. Nothing downstream of the playlist meeting writes
	// radioHeat, so the guard reaches the chart (via radioPlay) without the market leak that made RA
	// the wrong lever. And RnR is by far the largest early over-charter -- 102 slots against a 38
	// benchmark on mix3-156 -- so exempting it made it the sink for every slot the guard freed.
	// Empty set retained rather than deleted: it is the right place for a genre that genuinely must
	// not be touched, and the Latin/novelty genres may yet need it.
	private static readonly HashSet<Genre> ChartGuardExempt = new();

	/// <summary>Ceiling on the Rolodex advocacy term. Sized below the payola cap on purpose: a favour
	/// talked out of a DJ opens the door wider than nothing and less wide than cash.</summary>
	private const float ADVOCACY_CAP = 0.9f;

	/// <summary>
	/// How many Light slots a DJ may hand out on his own judgement, to records he has personally
	/// committed to on a call. This is the structural half of the Rolodex, and it is the half that
	/// actually matters: a 26% candidacy bump cannot lift an unknown record into a 36-slot sheet that
	/// is ranking the whole national field, so a pitch that only bought a multiplier read as inert.
	///
	/// A real personality jock has a couple of picks that are his and nobody else's. That is what this
	/// is. It is scaled by autonomy (a Boss Radio station at 0.10 has NONE -- the sheet is the sheet),
	/// capped hard, and it never displaces an incumbent: the picks come out of the Light tier and the
	/// record must still clear format. It buys a hearing for the advocacy's duration, not a permanent
	/// slot -- once the argument expires, the record competes on merit like everything else.
	/// </summary>
	private static int DiscretionaryPicks(float autonomy) =>
		autonomy >= 0.75f ? 2 : autonomy >= 0.45f ? 1 : 0;

	/// <summary>Read-only probe: would this station's format admit this genre at all, and how strongly?
	/// Same function the meeting scores with, exposed so the Rolodex can tell the player the truth
	/// ("it is not on his sheet") instead of inventing an objection.</summary>
	public float FormatAdmittance(Genre genre, RadioStation station, int year, float integration) {
		if (station == null) return 0f;
		Genre canon = GenreCatalog.MapLegacy(genre, year);
		GenreCatalog.TryGet(canon, out GenreProfile profile);
		return FormatMatch(profile, station.format, profile?.Family ?? GenreFamily.Pop,
			integration, RockCrossover(year), station.latinLeaning);
	}

	private readonly List<RecordFactors> factorScratch = new();
	private readonly List<RegionalRecordData> regionalScratch = new();
	private readonly Dictionary<string, RecordFactors> factorById = new(StringComparer.Ordinal);
	private readonly Dictionary<Genre, float> genreVitalityCache = new();
	// Chart-referenced guard scratch: this-week charting-record count per genre vs the year-end slot
	// benchmark. Totals complete in the cache pass before scoring resolves the guard.
	private readonly Dictionary<Genre, int> genreChartCount = new();
	private readonly Dictionary<Genre, float> genreChartGuardCache = new();
	private int totalChartCount;
	private int guardYear;
	private bool chartGuardLive;

	/// <summary>The reporter playlist meeting. Populates each station's rt.playlist for the week.</summary>
	public void UpdatePlaylists(IReadOnlyList<RecordRuntimeData> records, MarketRegion[] regions, int week, int year) {
		if (records == null || regions == null) return;

		// 1. Cache per-record station-invariant factors once.
		factorScratch.Clear();
		factorById.Clear();
		genreVitalityCache.Clear();
		genreChartCount.Clear();
		genreChartGuardCache.Clear();
		totalChartCount = 0;
		guardYear = year;
		// Vitality/guard apply only when the genre-market v2 acceptance surface is live; otherwise neutral
		// so prewarm and non-v2 runs stay byte-identical.
		bool vitalityLive = PANEL_LIFECYCLE_PULL > 0f && GenreMarketV2.Enabled
			&& ChartManager.Instance?.IsGenreMarketV2Live == true;
		chartGuardLive = CHART_GUARD_PULL > 0f && year >= CHART_GUARD_START_YEAR && GenreMarketV2.Enabled
			&& ChartManager.Instance?.IsGenreMarketV2Live == true;
		foreach (RecordRuntimeData r in records) {
			if (r?.baseRecord == null || r.baseRecord.format == ReleaseFormat.Album) continue;
			float support = ChartSimulator.GetSalesSupportRatio(r);
			bool circulating = InCirculation(r, support);
			// A record already on a playlist stays a candidate even once it leaves circulation (so it
			// can burn out gracefully rather than vanish); everything else must be in play.
			Genre canon = GenreCatalog.MapLegacy(r.baseRecord.primaryGenre, year);
			GenreCatalog.TryGet(canon, out GenreProfile profile);
			bool tradePick = r.currentPosition > 0 && r.currentPosition <= 40;
			// Chart-guard tally: this genre's grip on the current TOP 20 (the weekly proxy for the
			// year-end points-ranked slot benchmark -- see CHART_GUARD_RANK_DEPTH for why depth, not
			// presence). Totals complete before scoring resolves the guard.
			if (chartGuardLive && r.currentPosition >= 1 && r.currentPosition <= CHART_GUARD_RANK_DEPTH) {
				genreChartCount[canon] = genreChartCount.GetValueOrDefault(canon) + 1;
				totalChartCount++;
			}
			factorScratch.Add(new RecordFactors {
				rec = r, id = r.baseRecord.recordId, labelId = r.baseRecord.labelId, artistId = r.baseRecord.artistId,
				canonical = canon, family = profile?.Family ?? GenreFamily.Pop, profile = profile,
				support = support, quality = r.GetQuality(),
				heatPull = 1f + r.radioHeat * HEAT_FOLLOW + (tradePick ? TRADE_WEIGHT : 0f),
				vitality = GenreVitality(canon, year, vitalityLive),
				inCirculation = circulating,
				nameTrialEligible = r.weeksSinceRelease is >= 1 and <= 2 && FameGatekeepers.TrialsApply(r.baseRecord),
			});
			factorById[r.baseRecord.recordId] = factorScratch[^1];
		}

		// 2. Per region, per reporter: score and fill.
		PromotionVisits.Current?.Plan(records, week, year);
		PrepareResponseAuditions(records, regions, week);
		bool needsRegionLeader = StationRegionalSupport.Mode == StationRegionalSupport.SupportMode.Standing
			&& StationRegionalSupport.StandingCurve == StationRegionalSupport.StandingMode.VolumeSqrt;
		foreach (MarketRegion region in regions) {
			if (!stationsByRegion.TryGetValue(region.regionId, out List<RadioStation> roster)) continue;
			// All reporters (including the shadow meetings) read the same settled regional data.
			// Keep one slot per single, even when absent, so candidate and draw order never changes.
			regionalScratch.Clear();
			int regionLeaderUnits = 0;
			foreach (RecordFactors f in factorScratch) {
				f.rec.regionalData.TryGetValue(region.regionId, out var local);
				regionalScratch.Add(local);
				if (needsRegionLeader && local != null)
					regionLeaderUnits = Math.Max(regionLeaderUnits, RegionalAudience.LocalSignalUnits(local));
			}
			float integration = region.currentIntegration;
			float rockCrossover = RockCrossover(year);
			// FormatMatch depends only on genre, format and these region terms: one table per region.
			for (int ti = 0; ti < formatMatchFlat.Length; ti++)
				if (formatMatchFlat[ti] != null) Array.Fill(formatMatchFlat[ti], float.NaN);
			double regionalReporterReachSum = 0d;
			for (int ri = 0; ri < roster.Count; ri++) regionalReporterReachSum += roster[ri].EffectiveReach();
			float regionalReporterReach = (float)regionalReporterReachSum;
			foreach (RadioStation station in roster) {
				if (StationRegionalSupport.ChartReadsNational) {
					// §9l option (a): the chart's panel is the national meeting, exactly as with 5e off; the regional
					// playlists run beside it on shadow state and their own draws, and only they are exported.
					DecideStationPlaylist(station, station.rt, rng, false, false, integration, rockCrossover, week, regionLeaderUnits, regionalReporterReach);
					DecideStationPlaylist(station, ShadowRuntime(station), shadowRng, true, true, integration, rockCrossover, week, regionLeaderUnits, regionalReporterReach);
				} else {
					DecideStationPlaylist(station, station.rt, rng, StationRegionalSupport.Enabled, true, integration, rockCrossover, week, regionLeaderUnits, regionalReporterReach);
				}
			}
		}
		// Prewarm reuses chart week zero. Start the exposure clock on the first live chart week.
		if (week > 0 && StationPicks.TracksSongExposure) SettleSameSongExposure(week);
	}

	// Per-region FormatMatch by canonical genre, flat array keyed by (format, latin-leaning); NaN = not yet computed.
	private static readonly int GenreSlots = Enum.GetValues<Genre>().Max(g => (int)g) + 1;
	private static readonly int FormatSlots = Enum.GetValues<StationFormat>().Max(f => (int)f) + 1;
	private static readonly SpinTier[] TierOrder = { SpinTier.High, SpinTier.Mid, SpinTier.Light };
	private static readonly float[] BurnTable = BuildBurnTable(256);

	private static float[] BuildBurnTable(int maxWeeks) {
		var table = new float[maxWeeks + 1];
		for (int w = 0; w <= maxWeeks; w++)
			table[w] = w > BURN_ONSET ? Mathf.Pow(BURN_DECAY, w - BURN_ONSET) : 1f;
		return table;
	}

	private readonly float[][] formatMatchFlat = new float[FormatSlots * 2][];
	private readonly double[] djLogAffinityScratch = new double[GenreSlots];
	private readonly float[] affinityByGenre = new float[GenreSlots];
	private readonly float[] tasteByGenre = new float[GenreSlots];
	private readonly float[] guardByGenre = new float[GenreSlots];
	private readonly List<string> sustainedRemoveScratch = new();
	private readonly PlaylistMeeting.Input meetingScratch = new();
	private readonly List<PlaylistMeeting.Candidate> candidatePool = new();
	private readonly Dictionary<string, PlaylistMeeting.Seat> seatOfScratch = new(StringComparer.Ordinal);

	private float[] FormatMatchTable(StationFormat format, bool latinLeaning) {
		int slot = (int)format * 2 + (latinLeaning ? 1 : 0);
		float[] table = formatMatchFlat[slot];
		if (table == null) {
			table = new float[GenreSlots];
			Array.Fill(table, float.NaN);
			formatMatchFlat[slot] = table;
		}
		return table;
	}

	private double CachedDjEarNormal(string stationId, string recordId) {
		ulong seed = BandLife.WorldSeed;
		if (seed != normalCacheSeed) {
			djEarByRecord.Clear();
			normalCacheSeed = seed;
		}
		if (stationCountForCache <= 0 || !stationIndexById.TryGetValue(stationId, out int idx))
			return BandLife.Normal("dj-ear|" + stationId + "|" + recordId);
		if (!djEarByRecord.TryGetValue(recordId, out double[] arr)) {
			arr = new double[stationCountForCache];
			Array.Fill(arr, double.NaN);
			djEarByRecord[recordId] = arr;
		}
		double val = arr[idx];
		if (double.IsNaN(val)) {
			val = BandLife.Normal("dj-ear|" + stationId + "|" + recordId);
			arr[idx] = val;
		}
		return val;
	}

	private double DjLogAffinity(Deejay dj, Genre canonical) {
		double val = djLogAffinityScratch[(int)canonical];
		if (double.IsNaN(val)) {
			val = Math.Log(Math.Max(0.1f, dj?.GenreAffinity(canonical) ?? 1f));
			djLogAffinityScratch[(int)canonical] = val;
		}
		return val;
	}


	// §9l option (a): per-station shadow state and draws for the regional playlists that run beside the national meeting.
	private const ulong ShadowRngSalt = 0x5EC9_1A57_0000_0001UL;
	private readonly PcgRandom shadowRng = new();
	private readonly Dictionary<string, StationRuntime> shadowRuntimes = new(StringComparer.Ordinal);

	private StationRuntime ShadowRuntime(RadioStation station) {
		if (station.rt == null) return null;
		if (!shadowRuntimes.TryGetValue(station.stationId, out StationRuntime rt))
			shadowRuntimes[station.stationId] = rt = new StationRuntime();
		return rt;
	}

	private void DecideStationPlaylist(RadioStation station, StationRuntime rt, PcgRandom draws, bool readsRegional, bool export,
			float integration, float rockCrossover, int week, int regionLeaderUnits, float regionalReporterReach) {
		if (rt == null) return;
		var scoringStart = SimulationPerformanceProfiler.Begin();
		Deejay dj = GetDeejay(station.leadDjId);
		float autonomy = station.djAutonomy;
		// Station, DJ and chart are fixed throughout this meeting. Fill on first use
		// so a genre rejected by the format costs no city or taste lookup.
		Array.Fill(affinityByGenre, float.NaN);
		if (StationPicks.DjGenreAffinity) Array.Fill(djLogAffinityScratch, double.NaN);

		bool picks = readsRegional && StationPicks.Enabled;
		PromotionVisits visits = PromotionVisits.Current;
		var visitAudit = visits?.BeginAudit(station.stationId,week);
		bool captureMeeting = export && MeetingSink != null;
		PlaylistMeeting.Input meeting = captureMeeting ? new PlaylistMeeting.Input() : meetingScratch;
		meeting.Reset();
		meeting.Week = week;
		meeting.RankWeek = readsRegional && ChartManager.Instance?.IsGenreMarketV2Live == true ? week : 0;
		meeting.Year = currentYear;
		meeting.StationId = station.stationId;
		meeting.City = station.cityName;
		meeting.RegionId = station.regionId;
		meeting.High = station.highSlots;
		meeting.Mid = station.midSlots;
		meeting.Light = station.lightSlots;
		meeting.PickSlots = picks ? StationPicks.Slots : 0;
		meeting.PickTier = StationPicks.Tier;
		meeting.Extra = StationPicks.Extra;
		meeting.TrialWeeks = StationPicks.TrialWeeks;
		meeting.PreferFitTrials = FameGatekeepers.CleanRequests || (FanAttachment.FollowupBalance && FameGatekeepers.StationMemoryHalfLife > 0);
		meeting.MaxRequestWeeks = FameGatekeepers.CleanRequests ? Math.Max(1, StationPicks.TrialWeeks) + 2 : 0;
		meeting.AdvocacySlots = DiscretionaryPicks(autonomy);
		meeting.ResearchSlots = ResponseAuditionProbe.Enabled ? 1 : 0;
		bool trackRecord = StationTrackRecord.Enabled && readsRegional;
		if (trackRecord) {
			meeting.TrackRecordSlots = ActExpectations.Enabled ? Math.Min(1,station.lightSlots) : StationTrackRecord.Slots;
			meeting.TrackHoldWeeks = StationTrackRecord.HoldWeeks;
			meeting.LimitTrackHolds = ActExpectations.Enabled;
		}
		var reserved = AdvocacyReservationLookup?.Invoke(station.stationId);
		if (reserved != null) meeting.Advocacy.AddRange(reserved);
		bool VisitReview(string id) => visits != null && visits.Review(station.stationId, id, week);
		bool readsRequests = picks && FameGatekeepers.RequestsEnabled &&
			(rt.activeNameTrials.Count > 0 || (visits != null && rt.activeTrials.Any(VisitReview)) ||
				ActExpectations.Enabled && trackRecord && rt.preference?.holds.Count > 0);
		var requestEvidence = readsRequests && RequestAuditSink != null
			? new List<(string Id, float Expected, bool Supported, float Conversion)>() : null;
		float[] formatMatches = FormatMatchTable(station.format, station.latinLeaning);
		bool observeAllBids = visitAudit != null || MeetingSink != null || PickSignalSink != null || SeatAuditSink != null;
		bool fitPickMode = picks && StationPicks.Score == StationPicks.PickScore.Fit;
		int scored = 0;
		for (int fi = 0; fi < factorScratch.Count; fi++) {
			RecordFactors f = factorScratch[fi];
			SpinTier prior = rt.TierOf(f.id);
			bool incumbent = prior != SpinTier.None;
			var local = regionalScratch[fi];
			PlaylistMeeting.Candidate c;
			if (captureMeeting) {
				c = new PlaylistMeeting.Candidate();
			} else {
				if (fi < candidatePool.Count) {
					c = candidatePool[fi];
					c.Reset();
				} else {
					c = new PlaylistMeeting.Candidate();
					candidatePool.Add(c);
				}
			}
			c.Id = f.id;
			c.Prior = prior;
			c.LocalRank = local?.localSalesRank ?? 0;
			c.ReleaseAge = f.rec.weeksSinceRelease;
			c.LaunchExposed = RegionalFitExposure.LaunchExposed(local);
			c.ExposureAge = local?.fitExposureAge ?? 0;
			c.ExposureCause = local?.fitExposureCause;
			c.TrialStart = rt.trialStartedWeek.GetValueOrDefault(f.id, -1);
			c.ActiveTrial = incumbent && rt.activeTrials.Contains(f.id);
			meeting.Candidates.Add(c);
			float formatMatch = formatMatches[(int)f.canonical];
			if (float.IsNaN(formatMatch))
				formatMatch = formatMatches[(int)f.canonical] = FormatMatch(f.profile, station.format, f.family, integration, rockCrossover, station.latinLeaning);
			bool everDropped = rt.droppedOnWeek.TryGetValue(f.id, out int droppedWeek);
			if (formatMatch <= 0f) c.Rejection = "format";
			else if (!incumbent && !f.inCirculation) c.Rejection = "not-circulating";
			else if (!incumbent && local?.awaitingArrival == true) c.Rejection = "awaiting-arrival";
			else if (!incumbent && CityReach.Enabled && !CityReach.CityReached(f.rec, station.cityName, station.regionId)) c.Rejection = "city-not-reached";
			else if (!incumbent && everDropped && week - droppedWeek < MIN_READD_WEEKS) c.Rejection = "cooldown";
			if (trackRecord) WeighTrackRecord(station, rt, f, c, incumbent, everDropped, week, formatMatch);
			if (c.Rejection != null) {
				ApplyResponseAudition(station, dj, f.rec, c, formatMatch, week);
				c.TipMayAudition = ResponseAuditionProbe.TipsAcrossGeography && c.ResearchOffer &&
					c.Rejection is ("awaiting-arrival" or "city-not-reached") &&
					(!everDropped || week - droppedWeek >= MIN_READD_WEEKS);
				continue;
			}
			// A player's side is new to a station from the week its copy lands; a rival's reaches its markets at release.
			int newFor = SingleCommercialFit.PlayerRecords && f.rec.baseRecord.isPlayerOwned
				? PlayerDesk.Instance?.CopyAge(f.rec, station.stationId, station.regionId) ?? f.rec.weeksSinceRelease : f.rec.weeksSinceRelease;
			c.Admit = picks && newFor <= StationPicks.MaxAgeWeeks && !everDropped
				&& (StationPicks.TrialWeeks == 0 || !incumbent && c.TrialStart < 0);
			bool canKnowAct = picks && f.nameTrialEligible && !incumbent && !everDropped && c.TrialStart < 0 && f.rec.fanAudience != null;
			float regionalShare = canKnowAct ? FameGatekeepers.RegionalNameRecognition(f.rec, station.regionId) : 0f;
			bool knowsAct = canKnowAct && FameGatekeepers.NameTrial(f.rec, station.stationId, regionalShare, rt.actMemory, week);
			bool captureAudition = canKnowAct && captureMeeting && FollowupRecognitionCapture.Enabled;
			bool service = picks && !incumbent && !everDropped && c.TrialStart < 0
				&& PromotionVisits.AllowsServiceAge(f.rec.weeksSinceRelease)
				&& visits?.Targets(station.stationId, f.id) == true;
			bool needFitScore = !fitPickMode || c.Admit || c.ActiveTrial || captureAudition || observeAllBids;
			scored++;
			float candidacy = Candidacy(f, local, formatMatch, station, dj, autonomy, rt, draws, readsRegional, picks, knowsAct,
				captureAudition, service, regionLeaderUnits, needFitScore, out float pickScore, out bool nameTrial, out var alternate, visitAudit);
			c.NameTrial = nameTrial;
			float inertia = 1f + TierInertiaBase(prior) * (0.3f + autonomy * 0.7f);
			c.Readd = !incumbent && everDropped;
			c.Score = candidacy * (c.Readd ? 1f : inertia);
			c.PickScore = pickScore * inertia;
			if (week > 0 && readsRegional && !incumbent && StationPicks.SameSongPenalty > 0f) {
				float factor = sameSongExposure.AddMultiplier(station.regionId, station.format, f.rec.baseRecord.songId, f.id, StationPicks.SameSongPenalty);
				if (factor != 1f) c.SameSongMultiplier = factor;
				c.Score *= factor;
				c.PickScore *= factor;
			}
			if (captureAudition) {
				float alternateBid = alternate.Bid * inertia * (c.SameSongMultiplier ?? 1f);
				c.Audition = new(f.artistId, f.rec.baseRecord.title, f.rec.baseRecord.songId, regionalShare,
					FameGatekeepers.NameThreshold, knowsAct ? alternateBid : c.PickScore, knowsAct ? c.PickScore : alternateBid,
					knowsAct ? nameTrial : alternate.OnName);
			}
			bool localReview = c.LocalHoldWeeks is 1 or 2 && week - c.TrackHoldStart == c.LocalHoldWeeks;
			if (readsRequests && (localReview || c.ActiveTrial && week - c.TrialStart == 1 &&
				(rt.activeNameTrials.Contains(f.id) || VisitReview(f.id)))) {
				float panel = regionalReporterReach > 0f ? SpinWeight(prior) * station.EffectiveReach() / regionalReporterReach : 0f;
				var evidence = FameGatekeepers.ListenerRequests(local, c.ReleaseAge, panel, f.id, station.stationId, week);
				if (localReview) {
					c.RequestedExtension = StationPreference.ReviewLength(c.LocalHoldWeeks.Value,
						week-c.TrackHoldStart.Value,evidence.Supported) > c.LocalHoldWeeks.Value;
					if (c.RequestedExtension) meeting.ListenerRequests = true;
				} else if (evidence.Supported) {
					c.ListenerRequestSupport = evidence.Expected;
					meeting.ListenerRequests = true;
				}
				requestEvidence?.Add((f.id, evidence.Expected, evidence.Supported, evidence.Conversion));
			}
			ApplyResponseAudition(station, dj, f.rec, c, formatMatch, week);
		}
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.PlaylistScoring, scoringStart);
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.PlaylistMeetings);
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.PlaylistCandidates, factorScratch.Count);
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.PlaylistScored, scored);
		var resolutionStart = SimulationPerformanceProfiler.Begin();
		var reference = visits?.Admit(meeting);
		var decision = PlaylistMeeting.Resolve(meeting, recordRejections: MeetingSink != null || ResponseAuditionProbe.Writer != null);
		decision = FameGatekeepers.ApplyRequestMeetingReplay(meeting, decision);
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.PlaylistResolution, resolutionStart);
		using var commitTiming = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.PlaylistCommit);
		visits?.Observe(meeting, reference, decision);
		bool needRequestAudit = requestEvidence?.Count > 0 && export && RequestAuditSink != null;
		bool needPickOrSeatAudit = export && readsRegional && (PickSignalSink != null || SeatAuditSink != null);
		Dictionary<string, PlaylistMeeting.Seat> seatOf = null;
		if (needRequestAudit || needPickOrSeatAudit || trackRecord) {
			seatOfScratch.Clear();
			for (int i = 0; i < decision.Seats.Count; i++) {
				var seat = decision.Seats[i];
				seatOfScratch[seat.Id] = seat;
			}
			seatOf = seatOfScratch;
		}
		if (needRequestAudit) {
			var withoutRequests = decision;
			if (meeting.ListenerRequests) {
				meeting.ListenerRequests = false;
				withoutRequests = PlaylistMeeting.Resolve(meeting, recordRejections: false);
				meeting.ListenerRequests = true;
			}
			foreach (var evidence in requestEvidence)
				RequestAuditSink?.Invoke(station.stationId, week, evidence.Id, evidence.Expected, evidence.Supported, evidence.Conversion,
					seatOf.GetValueOrDefault(evidence.Id)?.Source,
					withoutRequests.Seats.Find(s => s.Id == evidence.Id)?.Source);
		}
		var next = decision.Seats.ToDictionary(s => s.Id, s => s.Tier, StringComparer.Ordinal);
		if (captureMeeting) MeetingSink?.Invoke(new PlaylistMeeting.Capture { Input = meeting, Result = decision });
		if (needPickOrSeatAudit) {
			// Candidates were added one per factor, in factorScratch order.
			for (int i = 0; i < meeting.Candidates.Count; i++) {
				var c = meeting.Candidates[i];
				var seat = seatOf.GetValueOrDefault(c.Id);
				if (seat != null) SeatAuditSink?.Invoke(station, week, c, seat);
				if (c.ReleaseAge <= PickSignalMaxAge && c.Rejection != "format")
					PickSignalSink?.Invoke(station, dj, week, currentYear, c, factorScratch[i].rec, seat);
			}
		}
		if (trackRecord) SettleTrackRecord(station, rt, meeting, decision, seatOf, week, export);
		CommitPlaylist(station, rt, next, week);
		if (trackRecord && week > 0 && ActExpectations.Enabled) {
			var memory = rt.preference ??= new();
			if (memory.settled < week) {
				foreach (var (id,tier) in next) {
					var run = factorById[id].rec;
					if (run.regionalData.TryGetValue(station.regionId,out var market))
						memory.Observe(run.baseRecord, station.format, tier, market.localSalesRank, week);
				}
				memory.Refresh(rt, station.format, week);
			}
		} else if (trackRecord && week > 0)
			(rt.trackMemory ??= new()).Settle(week, StationTrackRecord.HalfLifeWeeks,
				next.Select(pair => (factorById[pair.Key].artistId, pair.Key, pair.Value)));
		if (week > 0 && FameGatekeepers.StationMemoryHalfLife > 0)
			(rt.actMemory ??= new()).Settle(week, FameGatekeepers.StationMemoryHalfLife,
				next.Select(pair => (factorById[pair.Key].artistId, pair.Key, pair.Value)));
		FinishResponseAuditions(station, meeting, decision);
		sustainedRemoveScratch.Clear();
		foreach (string id in rt.sustainedWeeks.Keys)
			if (!next.ContainsKey(id)) sustainedRemoveScratch.Add(id);
		for (int i = 0; i < sustainedRemoveScratch.Count; i++)
			rt.sustainedWeeks.Remove(sustainedRemoveScratch[i]);
		foreach (var seat in decision.Seats) {
			if (seat.Source is "trial" or "name-trial" or "request-continued" or "research-trial") rt.sustainedWeeks.Remove(seat.Id);
			else rt.sustainedWeeks[seat.Id] = rt.sustainedWeeks.GetValueOrDefault(seat.Id) + 1;
		}
		rt.activeTrials.Clear();
		rt.activeNameTrials.Clear();
		rt.requestContinuations.Clear();
		foreach (var seat in decision.Seats) if (seat.Source is "trial" or "name-trial" or "request-continued") {
			rt.activeTrials.Add(seat.Id);
			rt.trialStartedWeek.TryAdd(seat.Id, seat.TrialStart);
			if (seat.Source == "request-continued") rt.requestContinuations.Add(seat.Id);
			if (seat.Source == "name-trial") {
				rt.activeNameTrials.Add(seat.Id);
				if (export && readsRegional) FameGatekeepers.NoteNameTrial();
			}
		}

		if (export && PlaylistSink != null) {
			// Rank = seating order: discretionary picks, then the candidacy ranking, then re-adds (all as seated).
			rankedScratch.Clear();
			if (picks) {
				// §9m picks are seated after the ranking; list them with their tier so ranks stay tier-ordered.
				foreach (SpinTier t in TierOrder)
					foreach (var kv in next) if (kv.Value == t) rankedScratch.Add((kv.Key, kv.Value));
			} else {
				foreach (var kv in next) rankedScratch.Add((kv.Key, kv.Value));
			}
			PlaylistSink(station, week, currentYear, rankedScratch);
		}
		StakeBreakClaims(station, rt, next, week);
	}

	/// <summary>Station track record: mark a held incumbent, or weigh a new single by an act this station has
	/// rotated. One keyed decision per station and record, at release age MaxAddAge or less, or in the first week
	/// it clears the arrival rejections after being held back by them.</summary>
	private static void WeighTrackRecord(RadioStation station, StationRuntime rt, RecordFactors f, PlaylistMeeting.Candidate c,
			bool incumbent, bool everDropped, int week, float fit) {
		bool known = rt.trackRecordWeek.TryGetValue(f.id, out int state);
		if (incumbent) {
			if (known && state >= 0) {
				c.TrackHoldStart = state;
				if (ActExpectations.Enabled && rt.preference?.holds.TryGetValue(f.id,out int length) == true)
					c.LocalHoldWeeks = fit >= .4f ? length : 0;
			}
			return;
		}
		if (everDropped || known && state != StationTrackRecord.BlockedBeforeArrival) return;
		bool young = c.ReleaseAge <= StationTrackRecord.MaxAddAge;
		double minimum = ActExpectations.Enabled ? StationPreference.Minimum : StationTrackRecord.MinCredit;
		double Prior() => ActExpectations.Enabled
			? Math.Min(16*rt.Loyalty(f.artistId), rt.preference?.Credit(f.rec.baseRecord,station.format,week,fit) ?? 0)
			: rt.trackMemory?.PriorSpins(f.artistId,f.id,week,StationTrackRecord.HalfLifeWeeks) ?? 0;
		if (c.Rejection is "awaiting-arrival" or "city-not-reached") {
			if (!young || known) return;
			double waiting = Prior();
			if (waiting >= minimum) rt.trackRecordWeek[f.id] = StationTrackRecord.BlockedBeforeArrival;
			return;
		}
		if (c.Rejection != null || !young && !known) return;
		double credit = Prior();
		c.TrackCredit = (float)credit;
		if (credit < minimum) {
			if (known) rt.trackRecordWeek[f.id] = StationTrackRecord.Declined;
			return;
		}
		c.TrackEligible = true;
		c.TrackAdded = StationTrackRecord.Draw(station.stationId, f.id, credit);
	}

	/// <summary>Record this meeting's track-record decisions and close holds that end this week.</summary>
	private void SettleTrackRecord(RadioStation station, StationRuntime rt, PlaylistMeeting.Input meeting,
			PlaylistMeeting.Result decision, Dictionary<string, PlaylistMeeting.Seat> seatOf, int week, bool export) {
		float cutoff = float.NaN;
		foreach (var c in meeting.Candidates) {
			if (!c.TrackEligible && !c.TrackHoldStart.HasValue) continue;
			var seat = seatOf.GetValueOrDefault(c.Id);
			if (c.TrackEligible) {
				bool added = seat?.Source == "track-record";
				rt.trackRecordWeek[c.Id] = added ? week : StationTrackRecord.Declined;
				if (added && ActExpectations.Enabled) rt.preference.holds[c.Id] = StationPreference.Weeks(c.TrackCredit);
				if (added && export) StationTrackRecord.NoteAdd(station.stationId, c.Id, c.TrackCredit, c.ReleaseAge);
				continue;
			}
			if (c.TrackHoldStart is not int start) continue;
			int age = week - start;
			int length = c.HoldLength(meeting);
			if (c.RequestedExtension) rt.preference.holds[c.Id] = length;
			string outcome = age == length ? (seat != null ? "graduated" : "dropped")
				: age < length && seat == null ? "lost-in-hold" : null;
			if (outcome == null) continue;
			if (ActExpectations.Enabled && rt.preference != null) {
				rt.preference.holds.Remove(c.Id);
				rt.trackRecordWeek[c.Id] = StationTrackRecord.Declined;
			}
			if (!export) continue;
			var (credit, addAge) = StationTrackRecord.NoteOutcome(station.stationId, c.Id, outcome);
			if (StationTrackRecord.OutcomeSink == null) continue;
			if (float.IsNaN(cutoff)) {
				var scores = meeting.Candidates.ToDictionary(x => x.Id, x => x.Score, StringComparer.Ordinal);
				var ranked = decision.Seats.Where(s => s.Source is "ranked" or "graduated" or "research-graduated" or "track-record-graduated").ToList();
				cutoff = ranked.Count == 0 ? 0f : ranked.Min(s => scores[s.Id]);
			}
			var f = factorById[c.Id];
			StationTrackRecord.OutcomeSink(station, start, c.Id, f.artistId, credit, addAge, outcome, week, c.Score, cutoff);
		}
	}

	/// <summary>Audit hook: each reporter station's ranked playlist after its weekly meeting. Null outside audits;
	/// reads only, so it changes nothing.</summary>
	public static Action<RadioStation, int, int, IReadOnlyList<(string Id, SpinTier Tier)>> PlaylistSink;
	public static Action<PlaylistMeeting.Capture> MeetingSink;
	/// <summary>Audit hook for the pick selection study: each young candidate at a regional meeting, with the record and
	/// the seat it got (null if unseated). Fires whether or not picks are on; reads only.</summary>
	public static Action<RadioStation, Deejay, int, int, PlaylistMeeting.Candidate, RecordRuntimeData, PlaylistMeeting.Seat> PickSignalSink;
	public static Action<RadioStation, int, PlaylistMeeting.Candidate, PlaylistMeeting.Seat> SeatAuditSink;
	public static Action<string, int, string, float, bool, float, string, string> RequestAuditSink;
	public const int PickSignalMaxAge = 4;
	private readonly List<(string Id, SpinTier Tier)> rankedScratch = new();

	/// <summary>Stake a break-claim (doc c) for any record this station just committed to High rotation
	/// while it is still nationally un-validated -- capturing when and how strongly it was breaking in
	/// this station's region, to judge prescience when the record later (maybe) becomes a hit.</summary>
	private void StakeBreakClaims(RadioStation station, StationRuntime rt, Dictionary<string, SpinTier> next, int week) {
		foreach (var kv in next) {
			if (kv.Value != SpinTier.High) continue;
			string id = kv.Key;
			if (rt.breakClaims.ContainsKey(id)) continue;             // keep the EARLIEST commit
			if (!factorById.TryGetValue(id, out RecordFactors f)) continue;
			int pos = f.rec.currentPosition;
			if (!(pos == 0 || pos > CLAIM_MAX_CHART_POS)) continue;   // only while un-validated
			float regionalStrength = f.rec.regionalData != null
				&& f.rec.regionalData.TryGetValue(station.regionId, out RegionalRecordData d) ? d.peakBreakoutScore : 0f;
			rt.breakClaims[id] = new StationRuntime.BreakClaim {
				firstHighWeek = week, chartPosAtFirstHigh = pos, regionalStrengthAtClaim = regionalStrength, settled = false
			};
		}
	}

	/// <summary>A post-peak DECLINE penalty for the genre, scaled by PANEL_LIFECYCLE_PULL. Retention =
	/// baseline(year)/peak-so-far is 1.0 while a genre is still rising to its peak (emergent genres are
	/// never penalised -- this is what a raw-acceptance signal got wrong, sinking Funk/Bubblegum) and
	/// falls only once the genre is past its peak, re-introducing the lifecycle fade the static
	/// formatMatch lacks. Cached per genre per week; neutral 1.0 when the v2 surface is not live.</summary>
	private float GenreVitality(Genre canon, int year, bool live) {
		if (!live) return 1f;
		if (genreVitalityCache.TryGetValue(canon, out float cached)) return cached;
		float v = 1f;
		if (GenreCatalog.TryGet(canon, out GenreProfile prof)) {
			float peak = prof.GetBaselinePeakThrough(year);
			float retention = peak > 0.0001f ? Mathf.Clamp(prof.GetBaseline(year) / peak, 0f, 1f) : 1f;
			v = 1f - PANEL_LIFECYCLE_PULL * (1f - retention);
		}
		genreVitalityCache[canon] = v;
		return v;
	}

	/// <summary>Chart-referenced vacuum guard, scaled by CHART_GUARD_PULL. When a genre holds more of the
	/// current TOP 20 than its historical year-end slot benchmark (by more than the deadband AND
	/// an absolute MIN_OVER), its candidacy is damped toward -- but never below -- the benchmark, so it
	/// stops over-charting and the freed airplay reroutes to genres under their slot benchmark. A genre at
	/// or below benchmark, an exempt genre (RnR), or one with no benchmark row is never touched. The damp
	/// is self-limiting (vanishes as realized approaches target). Cached per genre per week; needs the
	/// loop's chart totals complete, so it resolves lazily during scoring. Neutral 1.0 when the v2 surface
	/// is not live.</summary>
	private float GenreChartGuard(Genre canon) {
		if (!chartGuardLive || ChartGuardExempt.Contains(canon)) return 1f;
		if (genreChartGuardCache.TryGetValue(canon, out float cached)) return cached;
		float g = 1f;
		if (totalChartCount > 0 && GenreCatalog.TryGetChartSlotShare(canon, guardYear, out float target)) {
			float realized = genreChartCount.GetValueOrDefault(canon) / (float)totalChartCount;
			if (realized > target * CHART_GUARD_DEADBAND && realized - target > CHART_GUARD_MIN_OVER) {
				float toward = target > 0.0001f ? target / realized : 0f;   // 0-slot benchmark -> damp to floor
				g = Mathf.Clamp(1f - CHART_GUARD_PULL * (1f - toward), CHART_GUARD_FLOOR, 1f);
			}
		}
		genreChartGuardCache[canon] = g;
		return g;
	}

	/// <summary>candidacy = formatMatch x qualityTaste x salesSupport x relationship x advocacy x payola x freshness x heatPull x vitality x chartGuard.</summary>
	private float Candidacy(RecordFactors f, RegionalRecordData local, float formatMatch, RadioStation station, Deejay dj, float autonomy, StationRuntime rt,
			PcgRandom draws, bool readsRegional, bool picks, bool knowsAct, bool captureAudition, bool service, int regionLeaderUnits, bool needFitScore,
			out float pickScore, out bool nameTrial, out (float Bid, bool OnName) alternate, VisitMechanismAudit visitAudit) {
		// qualityTaste: the DJ's ear, weighted by autonomy. Boss station (autonomy~0) -> ~1 (neutral).
		int genre = (int)f.canonical;
		float affinity = affinityByGenre[genre];
		if (float.IsNaN(affinity)) {
			affinity = affinityByGenre[genre] = dj?.GenreAffinity(f.canonical) ?? 1f;
			tasteByGenre[genre] = RegionalGenreTaste.Enabled ? RegionalGenreTaste.Station(f.canonical, station.cityName, station.regionId, currentYear) : 1f;
			guardByGenre[genre] = GenreChartGuard(f.canonical);
		}
		float tasteRead = (0.6f + f.quality * 0.8f) * affinity;
		float noiseMag = (1f - (dj?.taste ?? 0.5f)) * 0.4f;
		float judgment = Mathf.Max(0.05f, tasteRead + (draws.Randf() - 0.5f) * 2f * noiseMag);
		float qualityTaste = Mathf.Lerp(1f, judgment, autonomy);

		// salesSupport: Boss stations follow sales sharply; personality stations tolerate a slow seller.
		// 5e: the station's own region's sales when --station-regional-support is on; the national ratio otherwise.
		float support = readsRegional ? StationRegionalSupport.LocalSupport(f.rec, f.support, local, station.stationId, regionLeaderUnits) : f.support;
		float salesSupport = Mathf.Pow(Mathf.Max(0f, support), 1f + (1f - autonomy) * 2f);

		// relationship: cultivation edge (Phase 4 cultivation writes these; 0 until then).
		float relationship = 1f + rt.Rapport(f.labelId) * REL_WEIGHT + (ActExpectations.Enabled ? 0 : rt.Loyalty(f.artistId) * LOYALTY_WEIGHT);

		// payola (doc d): the player's active bribes on this (record, station), read via the ledger
		// lookup. Player-only, so this is 0 (neutral) in headless audits -- payola never perturbs the
		// base simulation. Capped so a bribe buys candidacy, never a runaway.
		float payola = 1f + Mathf.Clamp(ActivePayolaLookup?.Invoke(f.id, station.stationId) ?? 0f, 0f, 1.5f);

		// advocacy (Rolodex): a DJ agreed, on a call, to carry THIS record into THIS meeting. Unlike
		// rapport -- which is label-wide and helps everything you release equally -- advocacy is the
		// record-specific promise a Personal Pitch actually extracts, and it expires. It is a term in the
		// product, never a bypass: format still excludes what the format excludes, and a record with no
		// sales support still loses to one that has it. Player-only, so 0 in headless audits.
		float advocacy = 1f + Mathf.Clamp(ActiveAdvocacyLookup?.Invoke(f.id, station.stationId) ?? 0f, 0f, ADVOCACY_CAP);

		// freshness: per-station burn, replacing the aggregate STATION_DROP_BURN.
		int weeks = rt.weeksInPlaylist.TryGetValue(f.id, out int w) ? w : 0;
		float freshness = weeks < BurnTable.Length ? BurnTable[weeks] : Mathf.Pow(BURN_DECAY, weeks - BURN_ONSET);

		// length: programmers' preference for short sides. Player-only: only the player's studio writes a master's
		// performed length, so every AI record reads as unknown and multiplies by exactly 1.
		float length = f.rec?.baseRecord is { isPlayerOwned: true } own
			? LengthFit((int)(PolarSongMetadataService.Get(own.masterId)?.taxonomy?.durationSeconds ?? 0), currentYear, station.format) : 1f;
		if (f.rec?.baseRecord is { isPlayerOwned: true } playerSide)
			length *= PlayerDesk.Instance?.CompactRotationMultiplier(playerSide, station.format) ?? 1f;

		// cityTaste (§9b): the station's own city's audience for the genre. 1 when the switch is off.
		float cityTaste = tasteByGenre[genre];
		float guard = guardByGenre[genre];

		// earCarry: optional belief continuity from this station's own audition hearing into regular rotation,
		// bounded [0.5x, 2.0x], scaled by autonomy, decaying toward 1.0 as real sales accumulate.
		double? cachedHeard = null;
		float earCarry = 1f;
		if (StationPicks.EarCarry && StationPicks.Score == StationPicks.PickScore.Fit && SingleCommercialFit.Applies(f.rec)
			&& (rt.trialStartedWeek.ContainsKey(f.id) || RegionalFitExposure.LaunchExposed(local))) {
			AILabel earLabel = ChartManager.Instance?.GetLabelById(f.labelId);
			double earAbove = HeardLogCached(f, earLabel, station, dj, ref cachedHeard) - (SingleCommercialFit.UnexposedCapLog + (StationPicks.FitBar ?? 0d));
			earCarry = StationPicks.EarCarryMultiplier(earAbove, weeks, autonomy);
		}

		// §9m pick score, from the same draw: `trial` is the national meeting's candidacy (size-blind support); `ear` is
		// the DJ's own read of the record, with no sales or heat term.
		pickScore = 0f;
		nameTrial = false;
		alternate = default;
		if (picks) {
			float common = formatMatch * freshness * f.vitality * guard * length * cityTaste;
			if (visitAudit != null) {
				if (visitAudit.Comparing)
					visitAudit.Factors(f.rec,station,f.support,support,qualityTaste,judgment,autonomy);
				if (visitAudit.Routing(f.id))
					visitAudit.Bid(f.id,FitPickScore(f,local,station,dj,common,knowsAct,false,true,ref cachedHeard,out _,out _));
			}
			pickScore = StationPicks.Score switch {
				StationPicks.PickScore.Ear => common * judgment,
				// §9x `fit`: the programmer hears the record's commercial connection, noisily (a keyed normal per station and
				// record), and only records the label serviced to this market at release.
				StationPicks.PickScore.Fit => needFitScore
					? FitPickScore(f, local, station, dj, common, knowsAct, captureAudition, service, ref cachedHeard, out nameTrial, out alternate)
					: 0f,
				_ => common * qualityTaste * Mathf.Pow(Mathf.Max(0f, f.support), 1f + (1f - autonomy) * 2f) * relationship * advocacy * payola * f.heatPull
			};
		}

		return formatMatch * qualityTaste * earCarry * salesSupport * relationship * advocacy * payola * freshness * f.heatPull
			* f.vitality * guard * length * cityTaste;
	}

	private double HeardLogCached(RecordFactors f, AILabel label, RadioStation station, Deejay dj, ref double? cachedHeard) {
		if (cachedHeard.HasValue) return cachedHeard.Value;
		double noiseScale = StationPicks.EarTaste ? StationPicks.EarNoiseScale(dj?.taste ?? 0.5f) : 1.0;
		double affinityBias = StationPicks.DjGenreAffinity ? DjLogAffinity(dj, f.canonical) : 0.0;
		double heard = (NamedAppeal.EarPick ? SingleCommercialFit.EarLog(f.rec, label, station.stationId) : SingleCommercialFit.NationalLog(f.rec, label))
			+ StationPicks.FitNoise * noiseScale * CachedDjEarNormal(station.stationId, f.id)
			+ affinityBias;
		cachedHeard = heard;
		return heard;
	}

	/// <summary>§9x `fit` pick: the programmer's noisy hearing of the record's commercial connection, among records the label
	/// serviced to this market at release (and, with the unserviced switch, could not service everywhere); 0 below the bar.
	/// With a local-rank weight, the order also reads the market's sales rank; an indie tastemaker skips Major records.</summary>
	private float FitPickScore(RecordFactors f, RegionalRecordData local, RadioStation station, Deejay dj, float common, bool knowsAct, bool captureAudition, bool service,
			ref double? cachedHeard, out bool nameTrial, out (float Bid, bool OnName) alternate) {
		nameTrial = false;
		alternate = default;
		if (!SingleCommercialFit.Applies(f.rec)) return 0f;
		// A player's side reaches a programmer when somebody gives him one: the player, the label's people, or the local house.
		// Without a copy he can still send out for a single by an act he knows (nameCanBridge), as he does for a rival's.
		bool own = f.rec.baseRecord.isPlayerOwned;
		if (own) service = PlayerDesk.Instance?.CopyAge(f.rec, station.stationId, station.regionId) != null;
		// The rep supplies a copy to this programmer only. No change to retail exposure.
		bool launchExposed = service || !own && RegionalFitExposure.LaunchExposed(local);
		bool nameCanBridge = FameGatekeepers.RequestExposureBridge;
		if (!launchExposed && !((knowsAct || captureAudition) && nameCanBridge)) return 0f;
		bool earEligible = service || launchExposed && (!StationPicks.FitUnserviced || RegionalFitExposure.HeldAtLaunch(f.rec));
		if (!earEligible && !knowsAct && !captureAudition) return 0f;
		AILabel label = ChartManager.Instance?.GetLabelById(f.labelId);
		if (StationPicks.TastemakerIndie && dj?.archetype == DJArchetype.Tastemaker && label?.tier == LabelTier.Major) return 0f;
		// --named-appeal (F2): the programmer hears the song and the performance through his own ear, not the public's taste
		// or the act's chart clock. Off: the record's own national draw, act clock included.
		double heard = HeardLogCached(f, label, station, dj, ref cachedHeard);
		double logBar = SingleCommercialFit.UnexposedCapLog + (StationPicks.FitBar ?? double.NegativeInfinity);
		bool nameClearsEarFloor = !FanAttachment.FollowupBalance || heard >= logBar - .5;
		double reportDiscount = 0;
		if (earEligible && StationPicks.FitLocalRank > 0f) {
			// Store reports affect ordinary fit bids. The programmer can still recognize the act.
			int rank = local?.localSalesRank ?? 0;
			earEligible = rank > 0;
			if (earEligible) reportDiscount = StationPicks.FitLocalRank * Math.Log(rank);
		}
		(float Bid, bool OnName) Price(bool known) {
			known &= nameClearsEarFloor;
			if (!launchExposed && !(known && nameCanBridge)) return default;
			double score = PlaylistMeeting.AuditionScore(heard, logBar, earEligible, known, out bool onName, reportDiscount, FameGatekeepers.CleanRequests);
			return (common * (float)score, onName);
		}
		if (captureAudition) alternate = Price(!knowsAct);
		var selected = Price(knowsAct);
		nameTrial = selected.OnName;
		return selected.Bid;
	}

	/// <summary>How a station's programmer takes a side's length. Early-sixties Top 40 wanted records under three minutes,
	/// and a long side had to earn its time; "Like a Rolling Stone" (6:00, 1965) is remembered for breaking that rule. The
	/// tolerance widens fifteen seconds a year from 1965. Non-Top 40 formats feel half the effect. 1 for an unknown length.
	/// Provisional authored curve, not a measured programming rule.</summary>
	public static float LengthFit(int seconds, int year, StationFormat format) {
		if (seconds <= 0) return 1f;
		int tolerance = 180 + 15 * Mathf.Max(0, year - 1964);
		float fit = seconds <= tolerance - 20 ? 1.04f : seconds <= tolerance ? 1f : Mathf.Max(.7f, 1f - .12f * (seconds - tolerance) / 60f);
		return format == StationFormat.Top40 ? fit : 1f + (fit - 1f) * .5f;
	}

	/// <summary>0 excludes the record entirely; else the genre's routed reach into the format's segments,
	/// plus an integration-scaled RnB/Soul crossover onto Top40.</summary>
	private static float FormatMatch(GenreProfile profile, StationFormat format, GenreFamily family, float integration, float rockCrossover, bool latinLeaning) {
		if (profile == null || !FormatSegments.TryGetValue(format, out (string Seg, float W)[] segments)) return 0f;
		float m = 0f;
		foreach ((string seg, float w) in segments)
			m += profile.SegmentWeights.TryGetValue(seg, out float v) ? v * w : 0f;
		if (format == StationFormat.Top40 && family == GenreFamily.RhythmAndSoul)
			m += (profile.SegmentWeights.TryGetValue("UrbanRnB", out float rb) ? rb : 0f) * integration * INTEGRATION_CROSSOVER;
		// Album-rock/college routing crossing to Boss Top 40 as the era turns (see ROCK_CROSSOVER_MAX).
		if (format == StationFormat.Top40 && rockCrossover > 0f) {
			float underground = (profile.SegmentWeights.TryGetValue("UndergroundFM", out float fm) ? fm : 0f)
				+ (profile.SegmentWeights.TryGetValue("CollegeFolk", out float col) ? col : 0f);
			m += underground * rockCrossover;
		}
		// Latin-leaning Top40 stations (Southwest flavor) additionally admit the RegionalLatin routing.
		if (format == StationFormat.Top40 && latinLeaning)
			m += profile.SegmentWeights.TryGetValue("RegionalLatin", out float lat) ? lat : 0f;
		return Mathf.Clamp(m, 0f, 1f);
	}

	/// <summary>Dealer-margin-and-flip directive §3.2's genreFitDelta term: the raw segment-weight fit
	/// only, reusing the real FormatSegments table so it can't drift from the actual candidacy score.
	/// Deliberately omits the live era extras above (RnB/Soul integration crossover, the album-rock
	/// crossover ramp, latin-leaning admittance) -- those need per-week station/era state that
	/// PlayerDesk's flip check doesn't carry, and this is a lightweight weekly input, not a re-run of
	/// the actual candidacy score.</summary>
	public static float FormatFitForGenre(Genre genre, StationFormat format) {
		if (!GenreCatalog.TryGet(genre, out GenreProfile profile) || !FormatSegments.TryGetValue(format, out (string Seg, float W)[] segments)) return 0f;
		float m = 0f;
		foreach ((string seg, float w) in segments)
			m += profile.SegmentWeights.TryGetValue(seg, out float v) ? v * w : 0f;
		return Mathf.Clamp(m, 0f, 1f);
	}

	private void CommitPlaylist(RadioStation station, StationRuntime rt, Dictionary<string, SpinTier> next, int week) {
		// Auditions have their own admission history. Only regular rotation starts a re-add cooldown.
		foreach (var kv in rt.playlist) {
			if (!next.ContainsKey(kv.Key)) {
				bool audition = rt.activeNameTrials.Contains(kv.Key)
					|| (StationPicks.TrialWeeks > 0 && rt.activeTrials.Contains(kv.Key))
					|| (ResponseAuditionProbe.Enabled && responseTrials.GetValueOrDefault((station.stationId, kv.Key))?.Active == true);
				if (!audition) rt.droppedOnWeek[kv.Key] = week;
				rt.weeksInPlaylist.Remove(kv.Key);
			}
		}
		// Retained/added: advance the burn clock; clear any stale drop record on (re-)add.
		foreach (var kv in next) {
			if (rt.playlist.ContainsKey(kv.Key)) rt.weeksInPlaylist[kv.Key] = rt.weeksInPlaylist.GetValueOrDefault(kv.Key) + 1;
			else { rt.weeksInPlaylist[kv.Key] = 1; rt.droppedOnWeek.Remove(kv.Key); }
		}
		rt.playlist.Clear();
		foreach (var kv in next) rt.playlist[kv.Key] = kv.Value;
	}
}
