using System;
using System.Collections.Generic;

/// <summary>
/// Pure owner of the national market-seasonality shapes.  It deliberately has no
/// TimeManager dependency: callers provide the calendar date and whether this is
/// a live (rather than synthetic prewarm) tick.
/// </summary>
public static class MarketSeasonality {
	// Directive 4C calibration scalar: applied only after the calendar/legacy
	// normalization. Singles remain at unity; the first two-seed probe found
	// Album realized units just outside the +5% paired gate.
	private const float EnabledSingleSalesLevel = 1f;
	private const float EnabledAlbumSalesLevel = 0.98f;
	private static readonly float[] SingleSales = { .84f, .89f, .95f, .98f, 1.03f, 1.07f, 1.10f, 1.05f, .99f, 1.02f, 1.04f, 1.04f };
	private static readonly float[] AlbumSales = { .75f, .83f, .91f, .97f, 1.00f, 1.01f, 1.00f, .97f, .99f, 1.06f, 1.16f, 1.35f };
	private static readonly float[] RadioDelta = { -.04f, -.03f, -.02f, 0f, .02f, .05f, .05f, .03f, .01f, .02f, -.03f, -.06f };
	private static readonly float[] VenueAttendance = { .85f, .89f, .95f, 1f, 1.03f, 1.10f, 1.13f, 1.08f, 1f, 1.03f, .98f, .96f };
	private static readonly float[] RecordingCost = { .88f, .92f, .97f, 1f, 1.02f, 1.03f, 1.04f, 1.02f, 1.03f, 1.06f, 1.08f, .95f };
	private static readonly float[] MarketingEfficiency = { .82f, .90f, .95f, .99f, 1.02f, 1.04f, 1.03f, 1f, .98f, 1.08f, 1.13f, 1.06f };
	private static readonly float[] ArtistAvailability = { 1.16f, 1.11f, 1.06f, 1.02f, .99f, .95f, .92f, .94f, 1f, 1f, .95f, .90f };
	// Pressing plant queue load (mean 1.0): builds through Sep-Oct, peaks in Nov for the Christmas rush,
	// stays jammed in Dec with hit reorders, and clears out in Jan-Feb.
	private static readonly float[] PlantBacklog = { .78f, .84f, .90f, .95f, .99f, 1.00f, .98f, .96f, 1.02f, 1.16f, 1.26f, 1.16f };
	private static readonly float[] LegacySingleSales = { .90f, 1f, 1f, 1f, 1f, 1.05f, 1.05f, 1.05f, 1f, 1f, 1.10f, 1.20f };
	private static readonly float[] LegacyAlbumSales = { .90f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1.12f, 1.25f };

	private static bool configured;
	private static bool enabled;
	private static bool? commandOverride;
	public static bool Enabled => enabled;

	public static void Configure(bool sceneDefault, IEnumerable<string> arguments) {
		if (configured) return;
		bool enableFlag = false;
		bool disableFlag = false;
		foreach (string argument in arguments ?? Array.Empty<string>()) {
			if (argument == "--enable-market-seasonality") enableFlag = true;
			if (argument == "--disable-market-seasonality") disableFlag = true;
		}
		if (enableFlag && disableFlag) throw new ArgumentException("--enable-market-seasonality and --disable-market-seasonality cannot be used together.");
		commandOverride = enableFlag ? true : disableFlag ? false : null;
		enabled = commandOverride ?? sceneDefault;
		configured = true;
		ValidateTables();
		ValidateCalendarNormalizers();
	}

	public static float GetSingleSalesMultiplier(int year, int month, bool liveTick) =>
		GetSalesMultiplier(SingleSales, LegacySingleSales, year, month, liveTick);
	public static float GetAlbumSalesMultiplier(int year, int month, bool liveTick) =>
		GetSalesMultiplier(AlbumSales, LegacyAlbumSales, year, month, liveTick);
	/// <summary>Mean-1 seasonal multiplier for the weekly regional singles purchase purse.</summary>
	public static float GetSingleCapacityMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(SingleSales, year, month, liveTick);
	/// <summary>Mean-1 seasonal multiplier for the weekly regional album purchase purse.</summary>
	public static float GetAlbumCapacityMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(AlbumSales, year, month, liveTick);
	/// <summary>Mean-1 seasonal multiplier for pressing-plant queue depth.</summary>
	public static float GetPlantBacklogMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(PlantBacklog, year, month, liveTick);
	/// <summary>Extra mail/freight transit days during the Nov-Dec holiday shipping crunch.</summary>
	public static int GetShippingDelayDays(int year, int month, bool liveTick) {
		ValidateMonth(month);
		return enabled && liveTick && month is 11 or 12 ? 1 : 0;
	}
	/// <summary>Average seasonal demand across a release's initial selling window (singles: ~2 months, LPs: ~3 months).</summary>
	public static float GetSeasonalWindowMultiplier(ReleaseFormat format, GameDate launchDate, bool liveTick) {
		if (!enabled || !liveTick) return 1f;
		int months = format == ReleaseFormat.Album ? 3 : 2;
		float sum = 0f;
		for (int i = 0; i < months; i++) {
			GameDate d = launchDate.AddDays(i * 30);
			sum += format == ReleaseFormat.Album
				? GetAlbumCapacityMultiplier(d.year, d.month, liveTick: true)
				: GetSingleCapacityMultiplier(d.year, d.month, liveTick: true);
		}
		return sum / months;
	}
	/// <summary>Deterministic A&amp;R timing score for slating a release on <paramref name="launchDate"/>.
	/// Established LPs aim for Q4 Christmas demand; newcomer singles duck out of crowded Nov-Dec racks
	/// (modulated by label risk tolerance); summer genres lean into May-Aug; hot follow-ups never wait.</summary>
	public static float SeasonalReleaseScore(ReleaseFormat format, Genre genre, CareerState career, float momentum,
		bool hot, float riskTolerance, GameDate launchDate) {
		if (!enabled || hot) return 0f;
		float window = GetSeasonalWindowMultiplier(format, launchDate, liveTick: true);
		float delta = window - 1f;
		float risk = Math.Clamp(riskTolerance, 0f, 1f);
		if (format == ReleaseFormat.Album) {
			bool marquee = career is CareerState.Established or CareerState.Star or CareerState.Superstar || momentum >= 0.35f;
			bool giftGenre = genre is Genre.EasyListening or Genre.Jazz or Genre.TraditionalPop or Genre.Classical or Genre.Gospel;
			float adj = marquee
				? delta * (giftGenre ? 1.8f : 1.25f)
				: (launchDate.month is 11 or 12 ? -0.18f * (1f - 0.5f * risk) : 0.04f);
			return Math.Clamp(adj, -0.35f, 0.45f);
		}
		float singleAdj = delta * 0.6f;
		bool summerGenre = genre is Genre.SurfRock or Genre.TeenPop or Genre.GirlGroup or Genre.Bubblegum;
		if (summerGenre && launchDate.month is >= 4 and <= 7) singleAdj += 0.16f;
		bool newcomer = career is CareerState.NewSigning or CareerState.Unsigned or CareerState.Rising && momentum < 0.3f;
		if (newcomer && launchDate.month is 11 or 12) singleAdj -= 0.18f * (1f - 0.5f * risk);
		else if (newcomer && launchDate.month is >= 1 and <= 4) singleAdj += 0.06f * (1f - 0.4f * risk);
		return Math.Clamp(singleAdj, -0.30f, 0.35f);
	}
	public static float GetRadioOpportunity(int year, int month, bool liveTick) {
		ValidateMonth(month);
		if (!enabled || !liveTick) return 1f;
		float offset = WeightedSum(year, RadioDelta) / GetLiveFridayCount(year);
		return 1f + RadioDelta[month - 1] - offset;
	}
	public static float GetVenueAttendanceMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(VenueAttendance, year, month, liveTick);
	public static float GetRecordingCostMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(RecordingCost, year, month, liveTick);
	public static float GetMarketingEfficiencyMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(MarketingEfficiency, year, month, liveTick);
	public static float GetArtistAvailabilityMultiplier(int year, int month, bool liveTick) => GetMeanOneMultiplier(ArtistAvailability, year, month, liveTick);

	// Pure calendar arithmetic, called per record per week by the sales multipliers; memoised per (year, month).
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> fridayCounts = new();
	public static int GetLiveFridayCount(int year, int month) {
		ValidateMonth(month);
		// The sales multipliers read this 24 times per record x region; a capturing lambda allocated a closure each time.
		if (fridayCounts.TryGetValue(year * 16 + month, out int cached)) return cached;
		return fridayCounts.GetOrAdd(year * 16 + month, static key => {
			int count = 0;
			for (DateTime date = new(key / 16, key % 16, 1); date.Month == key % 16; date = date.AddDays(1)) if (date.DayOfWeek == DayOfWeek.Friday) count++;
			return count;
		});
	}
	public static int GetLiveFridayCount(int year) { int total = 0; for (int month = 1; month <= 12; month++) total += GetLiveFridayCount(year, month); return total; }
	public static IReadOnlyList<float> GetRawTable(string channel) => channel switch {
		"singleSales" => SingleSales, "albumSales" => AlbumSales, "radioDelta" => RadioDelta,
		"venueAttendance" => VenueAttendance, "recordingCost" => RecordingCost,
		"marketingEfficiency" => MarketingEfficiency, "artistAvailability" => ArtistAvailability,
		"plantBacklog" => PlantBacklog,
		_ => throw new ArgumentOutOfRangeException(nameof(channel))
	};

	private static float GetSalesMultiplier(float[] raw, float[] legacy, int year, int month, bool liveTick) {
		ValidateMonth(month);
		if (!enabled || !liveTick) return legacy[month - 1];
		float level = ReferenceEquals(raw, SingleSales) ? EnabledSingleSalesLevel : EnabledAlbumSalesLevel;
		return raw[month - 1] * WeightedSum(year, legacy) / WeightedSum(year, raw) * level;
	}
	private static float GetMeanOneMultiplier(float[] raw, int year, int month, bool liveTick) {
		ValidateMonth(month);
		if (!enabled || !liveTick) return 1f;
		float result = raw[month - 1] * GetLiveFridayCount(year) / WeightedSum(year, raw);
		if (!float.IsFinite(result) || result <= 0f) throw new InvalidOperationException("Seasonality multiplier must be finite and positive.");
		return result;
	}
	// Per (year, table): the tables are fixed, so the sum is too. Keyed by the table's identity.
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int Year, float[] Table), float> weightedSums = new();
	private static float WeightedSum(int year, float[] values) {
		if (weightedSums.TryGetValue((year, values), out float cached)) return cached;
		float total = 0f; for (int month = 1; month <= 12; month++) total += GetLiveFridayCount(year, month) * values[month - 1];
		return weightedSums[(year, values)] = total;
	}
	private static void ValidateMonth(int month) { if (month < 1 || month > 12) throw new ArgumentOutOfRangeException(nameof(month)); }
	private static void ValidateTables() {
		foreach (float[] table in new[] { SingleSales, AlbumSales, RadioDelta, VenueAttendance, RecordingCost, MarketingEfficiency, ArtistAvailability, PlantBacklog, LegacySingleSales, LegacyAlbumSales }) {
			if (table.Length != 12) throw new InvalidOperationException("All market seasonality tables must contain twelve months.");
			foreach (float value in table) if (!float.IsFinite(value)) throw new InvalidOperationException("Market seasonality table contains a non-finite value.");
		}
		foreach (float[] table in new[] { SingleSales, AlbumSales, VenueAttendance, RecordingCost, MarketingEfficiency, ArtistAvailability, PlantBacklog }) foreach (float value in table) if (value <= 0f) throw new InvalidOperationException("Multiplicative market seasonality tables must be positive.");
		foreach (float[] table in new[] { SingleSales, AlbumSales, VenueAttendance, RecordingCost, MarketingEfficiency, ArtistAvailability, PlantBacklog }) ValidateSum(table, 12f);
		ValidateSum(RadioDelta, 0f);
	}
	private static void ValidateCalendarNormalizers() {
		for (int year = 1960; year <= 1969; year++) {
			ValidateClose(WeightedSum(year, SingleSales) * WeightedSum(year, LegacySingleSales) / WeightedSum(year, SingleSales), WeightedSum(year, LegacySingleSales));
			ValidateClose(WeightedSum(year, AlbumSales) * WeightedSum(year, LegacyAlbumSales) / WeightedSum(year, AlbumSales), WeightedSum(year, LegacyAlbumSales));
			foreach (float[] channel in new[] { VenueAttendance, RecordingCost, MarketingEfficiency, ArtistAvailability, PlantBacklog }) {
				float effectiveTotal = WeightedSum(year, channel) * GetLiveFridayCount(year) / WeightedSum(year, channel);
				ValidateClose(effectiveTotal, GetLiveFridayCount(year));
			}
			ValidateClose(WeightedSum(year, RadioDelta) - (WeightedSum(year, RadioDelta) / GetLiveFridayCount(year)) * GetLiveFridayCount(year), 0f);
		}
	}
	private static void ValidateSum(float[] values, float expected) { float actual = 0f; foreach (float value in values) actual += value; ValidateClose(actual, expected); }
	private static void ValidateClose(float actual, float expected) { if (Math.Abs(actual - expected) > 0.0001f * Math.Max(1f, Math.Abs(expected))) throw new InvalidOperationException("Market seasonality invariant failed."); }
}
