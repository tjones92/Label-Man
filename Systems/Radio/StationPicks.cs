using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// §9m probe (SimTools/RegionalSyncDesign.md): a block of new-release picks on each station's regional (5e) playlist that
/// is not chosen by local sales standing. Under <c>standing</c> the meeting follows each market's sellers, so the panel
/// stops lifting the young, small, mostly non-Major records the national meeting rotated, and the chart loses the
/// airplay offset that held Majors below their sales ranking (§9k). This reserves <c>--station-picks=N</c> slots in a
/// tier for records at most <c>--station-picks-age</c> weeks old, ranked by one of two non-sales scores:
/// <c>trial</c>, the national meeting's own candidacy (size-blind national support, heat, the DJ's read), and <c>ear</c>,
/// the DJ's read of quality and genre with no sales or heat term. Picks are seated after the ranking, from records it did
/// not seat. Off (0) unless named, and only the regional meeting reads it; it draws nothing of its own.
/// <para>§9x adds <c>fit</c>: the programmer hears the record's commercial connection (the commercial-fit national draw)
/// through keyed noise of <c>--station-picks-fit-noise=S</c> log units per station and record, and picks only among
/// records serviced to the station's market at release (the launch footprint of <see cref="RegionalFitExposure"/>). Picks
/// then lead local sales, so a record can be on a city's list before it charts nationally.
/// <c>--station-picks-fit-bar=B</c>: a programmer adds only a record he hears at least B log units above the connection
/// line (<see cref="SingleCommercialFit.UnexposedCapLog"/>), so slots can stay empty when the week has no record he
/// believes in. <c>--station-picks-fit-unserviced</c>: picks only among records the label could not service everywhere at
/// release (held in some region), the records a DJ break was the route for.
/// <c>--station-picks-extra</c>: the block is added on top of the tier instead of taken out of it, so picks displace no
/// record the sales ranking seats (§9x: the reserved block cost the ranking 2 Light slots a station).</para>
/// <para><c>--station-picks-fit-local-rank=W</c>: the programmer also reads his market's early store reports. A pick ranks
/// by heard - W·ln(local sales rank), while the bar still reads the heard log alone; a record with no local rank has no
/// store report and is not picked. The pick selection study (SimTools/RegionalPlaylistPipelineImplementation.md) found
/// early local rank separates a future top 10 from a 41-100 record (AUC .90) where launch awareness does not.</para>
/// <para><c>--station-picks-tastemaker-indie</c>: a station whose lead jock is a <see cref="DJArchetype.Tastemaker"/> picks no
/// Major-label record; the big companies' promotion men worked those, and the tastemaker's break was an independent's.
/// The replay found this trims the Big-5 share of local-rank picks (16% to 13%) without costing the indie lead.</para>
/// </summary>
public static class StationPicks {
	public enum PickScore { Trial, Ear, Fit }
	private const string SlotsPrefix = "--station-picks=";
	private const string TierPrefix = "--station-picks-tier=";
	private const string ScorePrefix = "--station-picks-score=";
	private const string AgePrefix = "--station-picks-age=";
	private const string FitNoisePrefix = "--station-picks-fit-noise=";
	private const string FitBarPrefix = "--station-picks-fit-bar=";
	private const string FitUnservicedFlag = "--station-picks-fit-unserviced";
	private const string ExtraFlag = "--station-picks-extra";
	private const string FitLocalRankPrefix = "--station-picks-fit-local-rank=";
	private const string TastemakerIndieFlag = "--station-picks-tastemaker-indie";
	private const string TrialWeeksPrefix = "--station-picks-trial-weeks=";
	private const string SameSongPrefix = "--station-same-song-penalty=";
	private const string CoverSinglePrefix = "--cover-single-exposure-penalty=";
	private const string EarTasteFlag = "--station-ear-taste";
	private const string EarCarryFlag = "--station-ear-carry";
	private const string DjGenreAffinityFlag = "--station-dj-genre-affinity";
	public static float SameSongPenalty { get; private set; }
	public static float CoverSinglePenalty { get; private set; }
	/// <summary>Opt-in: scale audition FitNoise by 1 - dj.taste (Tastemaker sharper, Hustler noisier).</summary>
	public static bool EarTaste { get; private set; }
	/// <summary>Opt-in: carry a bounded, decaying audition ear conviction into regular rotation Candidacy.</summary>
	public static bool EarCarry { get; private set; }
	/// <summary>Opt-in: populate Deejay.genreAffinity deterministically and apply it in audition scoring.</summary>
	public static bool DjGenreAffinity { get; private set; }
	internal static bool TracksSongExposure => SameSongPenalty > 0f || CoverSinglePenalty > 0f;
	/// <summary>Opt-in probation measured from this station's admission. Zero retains the legacy release-age gate.</summary>
	public static int TrialWeeks { get; private set; }
	private static bool configured;
	public static int Slots { get; private set; }
	public static SpinTier Tier { get; private set; } = SpinTier.Light;
	public static PickScore Score { get; private set; } = PickScore.Trial;
	public static int MaxAgeWeeks { get; private set; } = 6;
	/// <summary>§9x: sd of the programmer's error on the log fit draw.</summary>
	public static float FitNoise { get; private set; } = 1f;
	/// <summary>§9x: the heard log a pick must clear above the connection line; null (no bar) unless named.</summary>
	public static float? FitBar { get; private set; }
	public static bool FitUnserviced { get; private set; }
	/// <summary>§9x: picks are seated in slots added to the tier, not reserved from it.</summary>
	public static bool Extra { get; private set; }
	/// <summary>Weight W of the local sales rank in a fit pick's ranking (heard - W·ln rank); 0 (off) unless named.</summary>
	public static float FitLocalRank { get; private set; }
	/// <summary>Tastemaker jocks pick only non-Major records.</summary>
	public static bool TastemakerIndie { get; private set; }
	public static bool Enabled => Slots > 0;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		foreach (string a in arguments ?? Array.Empty<string>()) {
			if (a.StartsWith(SameSongPrefix, StringComparison.Ordinal)) SameSongPenalty = Penalty(a, SameSongPrefix);
			else if (a.StartsWith(CoverSinglePrefix, StringComparison.Ordinal)) CoverSinglePenalty = Penalty(a, CoverSinglePrefix);
			else if (a.StartsWith(TrialWeeksPrefix, StringComparison.Ordinal)) TrialWeeks = PositiveInt(a, TrialWeeksPrefix);
			else if (a.StartsWith(SlotsPrefix, StringComparison.Ordinal)) Slots = PositiveInt(a, SlotsPrefix);
			else if (a.StartsWith(AgePrefix, StringComparison.Ordinal)) MaxAgeWeeks = PositiveInt(a, AgePrefix);
			else if (a.StartsWith(TierPrefix, StringComparison.Ordinal))
				Tier = a.Substring(TierPrefix.Length) switch {
					"light" => SpinTier.Light,
					"mid" => SpinTier.Mid,
					"high" => SpinTier.High,
					_ => throw new ArgumentException(TierPrefix + " takes light, mid or high.")
				};
			else if (a.StartsWith(ScorePrefix, StringComparison.Ordinal))
				Score = a.Substring(ScorePrefix.Length) switch {
					"trial" => PickScore.Trial,
					"ear" => PickScore.Ear,
					"fit" => PickScore.Fit,
					_ => throw new ArgumentException(ScorePrefix + " takes trial, ear or fit.")
				};
			else if (a.StartsWith(FitNoisePrefix, StringComparison.Ordinal)) {
				if (!float.TryParse(a.Substring(FitNoisePrefix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float noise) || noise < 0f)
					throw new ArgumentException(FitNoisePrefix + " takes a number of at least 0.");
				FitNoise = noise;
			}
			else if (a.StartsWith(FitBarPrefix, StringComparison.Ordinal)) {
				if (!float.TryParse(a.Substring(FitBarPrefix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float bar))
					throw new ArgumentException(FitBarPrefix + " takes a number.");
				FitBar = bar;
			}
			else if (a.StartsWith(FitLocalRankPrefix, StringComparison.Ordinal)) {
				if (!float.TryParse(a.Substring(FitLocalRankPrefix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float w) || w <= 0f)
					throw new ArgumentException(FitLocalRankPrefix + " takes a number above 0.");
				FitLocalRank = w;
			}
			else if (a == FitUnservicedFlag) FitUnserviced = true;
			else if (a == TastemakerIndieFlag) TastemakerIndie = true;
			else if (a == ExtraFlag) Extra = true;
			else if (a == EarTasteFlag) EarTaste = true;
			else if (a == EarCarryFlag) EarCarry = true;
			else if (a == DjGenreAffinityFlag) DjGenreAffinity = true;
		}
		if (TrialWeeks > 0 && (!Enabled || !StationRegionalSupport.Enabled))
			throw new ArgumentException(TrialWeeksPrefix + " requires station picks and regional station support.");
		if (TrialWeeks > 0) Godot.GD.Print($"STATION_TRIAL weeks={TrialWeeks} admissionAge={MaxAgeWeeks}");
		if (SameSongPenalty > 0f && !StationRegionalSupport.Enabled)
			throw new ArgumentException(SameSongPrefix + " requires regional station support.");
		if (SameSongPenalty > 0f) Godot.GD.Print(FormattableString.Invariant($"STATION_SAME_SONG penalty={SameSongPenalty}"));
		if (CoverSinglePenalty > 0f) Godot.GD.Print(FormattableString.Invariant($"COVER_SINGLE_EXPOSURE penalty={CoverSinglePenalty}"));
		if (FitLocalRank > 0f && !(Enabled && Score == PickScore.Fit && StationRegionalSupport.Enabled))
			throw new ArgumentException(FitLocalRankPrefix + " requires " + ScorePrefix + "fit and regional station support.");
		if (TastemakerIndie && !(Enabled && Score == PickScore.Fit))
			throw new ArgumentException(TastemakerIndieFlag + " requires " + ScorePrefix + "fit.");
		if (Enabled && Score == PickScore.Fit) {
			if (!SingleCommercialFit.Enabled) throw new ArgumentException(ScorePrefix + "fit requires " + SingleCommercialFit.SigmaPrefix + ".");
			// Read the flag itself: RegionalFitExposure is configured after this.
			if (FitUnserviced && !(arguments ?? Array.Empty<string>()).Contains(RegionalFitExposure.Flag)) throw new ArgumentException(FitUnservicedFlag + " requires " + RegionalFitExposure.Flag + ".");
			Godot.GD.Print($"STATION_PICKS fit slots={Slots} tier={Tier} age={MaxAgeWeeks} noise={FitNoise:F2} " +
				$"bar={(FitBar.HasValue ? FitBar.Value.ToString("F2", CultureInfo.InvariantCulture) : "none")} unserviced={FitUnserviced} extra={Extra} localRank={FitLocalRank:F2} tastemakerIndie={TastemakerIndie}");
		}
		ResponseAuditionProbe.Configure(arguments ?? Array.Empty<string>());
		configured = true;
	}

	internal static double EarNoiseScale(float djTaste) =>
		Math.Clamp(2.0 * (1.0 - Math.Clamp(djTaste, 0f, 1f)), 0.15, 1.8);

	private static readonly float[] DefaultEarCarryDecayTable = BuildEarCarryDecayTable(64);

	private static float[] BuildEarCarryDecayTable(int maxWeeks) {
		var table = new float[maxWeeks + 1];
		table[0] = 1f;
		for (int w = 1; w <= maxWeeks; w++)
			table[w] = MathF.Pow(0.5f, w / 4f);
		return table;
	}

	internal static float EarCarryMultiplier(double earAboveBar, int weeksInPlaylist, float autonomy, float halfLifeWeeks = 4f) {
		double bounded = Math.Clamp(earAboveBar, -1d, 1d);
		float decay = weeksInPlaylist > 0 && halfLifeWeeks > 0f
			? (halfLifeWeeks == 4f && weeksInPlaylist < DefaultEarCarryDecayTable.Length
				? DefaultEarCarryDecayTable[weeksInPlaylist]
				: MathF.Pow(0.5f, weeksInPlaylist / halfLifeWeeks))
			: 1f;
		float raw = (float)Math.Pow(2d, bounded * decay);
		return 1f + (raw - 1f) * Math.Clamp(autonomy, 0f, 1f);
	}

	private static int PositiveInt(string argument, string prefix) {
		if (!int.TryParse(argument.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value <= 0)
			throw new ArgumentException(prefix + " takes a positive whole number.");
		return value;
	}

	private static float Penalty(string argument, string prefix) {
		if (!float.TryParse(argument.Substring(prefix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float strength)
			|| !float.IsFinite(strength) || strength < 0f || strength >= 1f)
			throw new ArgumentException(prefix + " takes a number from 0 up to (excluding) 1.");
		return strength;
	}
}
