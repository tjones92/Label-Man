using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// Demand probe: a persistent, record-specific commercial response on AI singles' purchase conversion.
/// Off, conversion depends on quality, push and exposure alone, so every competent release finds roughly the
/// same audience: launched singles sell a median ~14k with almost none under 2k, while period small-label
/// singles commonly sold hundreds to a few thousand. Historically most records simply failed to connect,
/// which no label could foresee (DemandAttentionResearch §8 Stage B: fit varies by record and market, is
/// persistent, and has correlated components across markets).
///
/// When on, each live-launched single draws a national and a regional factor, each with mean one, from a
/// counter RNG keyed by record and region. The national factor is lognormal, or kinked: only a hit share of
/// launches connects, and launch strength raises that share. No global random draws, no saved state, and no foreknowledge:
/// labels' priors and pressing forecasts never read it. An optional scale renormalizes aggregate units,
/// because chart feedback makes the spread convex. All three values are tuning assumptions.
/// </summary>
public static class SingleCommercialFit {
	public const string SigmaPrefix = "--single-commercial-fit=";
	public const string RegionalPrefix = "--single-commercial-fit-regional=";
	public const string ScalePrefix = "--single-commercial-fit-scale=";
	/// <summary>Kinked shape: only this share of singles connects. Below the kink the national response falls
	/// with the full sigma; above it, it rises only with the upside sigma, so luck cannot outsell a campaign.</summary>
	public const string HitSharePrefix = "--single-commercial-fit-hit-share=";
	public const string UpsidePrefix = "--single-commercial-fit-upside=";
	/// <summary>How far one unit of launch awareness moves the kink, in standard deviations.</summary>
	public const string LaunchWeightPrefix = "--single-commercial-fit-launch-weight=";
	/// <summary>Launch awareness of a typical new signing, where the hit share applies as given.</summary>
	public const float LaunchReference = .2f;
	/// <summary>Lowest national factor. A record that never connected still sold to jukebox operators, the act's
	/// own following and its home town: a few hundred copies, not a few dozen.</summary>
	public const string FloorPrefix = "--single-commercial-fit-floor=";
	/// <summary>Share of a launch's own mean that is normalized away: 0 normalizes only at the reference launch (launch
	/// strength moves expected sales), 1 gives every launch mean one (launch strength moves only the spread).</summary>
	public const string OwnNormalizationPrefix = "--single-commercial-fit-own-normalization=";
	/// <summary>How far one unit of the record's campaign push moves the kink, in standard deviations.</summary>
	public const string PushWeightPrefix = "--single-commercial-fit-push-weight=";
	/// <summary>Campaign push of a typical Independent, where the hit share applies as given.</summary>
	public const float PushReference = .35f;
	/// <summary>How far the act's own recent chart record moves the kink, in standard deviations (MajorShareRootCauseHandoff.md).
	/// The record is the recency of the act's last Top 40, 0.5^(weeks / <see cref="ActRecordHalfLifeWeeks"/>), zero past
	/// <see cref="ActRecordWindowWeeks"/>; captured at launch and saved, so a proven hitmaker's follow-up is a safer bet
	/// without counting label and campaign awareness a second time. Off (0) captures and reads nothing.</summary>
	public const string ActRecordWeightPrefix = "--single-commercial-fit-act-record-weight=";
	public const string NoChartClockSwitch = "--single-fit-no-chart-clock";
	public const int ActRecordHalfLifeWeeks = 26;
	public const int ActRecordWindowWeeks = 104;
	/// <summary>With the act-record weight: the act record raises only the odds of connecting. A connected draw's size is
	/// measured from the kink without the act term, so a draw between the two kinks sells at the just-connected level.
	/// Without it, the whole kink moves, which under a wide upside also multiplies every connected draw (fit208-v2).</summary>
	public const string ActRecordOddsOnlySwitch = "--single-commercial-fit-act-record-odds-only";
	/// <summary>Most a draw above the kink can lift the national log, so luck decides which records connect but not how far
	/// past a just-connected record they sell. Off (0) leaves the upside unbounded as before.</summary>
	public const string UpsideCapPrefix = "--single-commercial-fit-upside-cap=";
	/// <summary>With the act-record weight in odds-only mode: a connected draw's log rises by S x the act record, so a
	/// proven act's record that connects sells more (climbs), not only connects more often. Field hit-act follow-ups
	/// section of Big5ChartOpportunityInvestigation.md. Off (0) is the odds-only shape exactly.</summary>
	public const string ActRecordSizePrefix = "--single-commercial-fit-act-record-size=";
	/// <summary>With the act-record size: the lift is full up to the size kink (draws between the act's kink and the size
	/// kink sell at the just-connected level) and falls linearly to zero T standard deviations above the size kink, so a proven act's marginal record is carried into the Top 40 but its strong draw is not enlarged.
	/// Needs S &lt;= T x upside so a better draw never sells less. Off (0): a flat lift.</summary>
	public const string ActRecordSizeTaperPrefix = "--single-commercial-fit-act-record-size-taper=";
	/// <summary>Share R of the national draw's variance that belongs to the act: z = sqrt(R) x (act draw) + sqrt(1 - R) x (record
	/// draw), both keyed, so every record keeps a standard normal draw and aggregate units do not move. History's acts carry
	/// their appeal from record to record: 1961 records by acts whose 1960 best was #41-100 reached the Top 10 at 7% an entry,
	/// #11-40 acts at 8%, against 21% for a first entry; the sim's reached 13-25% whatever the act's past
	/// (LpGenreAllocationFollowup.md §93). Off (0): the record draw alone, byte-identical.</summary>
	public const string ActSharePrefix = "--single-commercial-fit-act-share=";
	private const uint NationalDecision = 0x43460000U;
	private const uint RegionalDecision = 0x43460100U;
	private const uint ActDecision = 0x43460200U;
	private const uint SongDecision = 0x43460300U;
	private const uint PerformanceDecision = 0x43460400U;
	private const uint EarDecision = 0x43460500U;
	private const string SongKey = "song";
	private const string PerformanceKey = "performance";
	private const string ActKey = "act-national";
	private const string NationalKey = "national";
	/// <summary>The player's live singles draw a public reception too, by the rules rivals' do (SimTools/OpeningHitAudit.md). Off, every
	/// player single gets an average reception for good: it can't miss and it can't take off, and no programmer's ear can pick it.</summary>
	public const string PlayerRecordsSwitch = "--player-record-reception";
	public static bool PlayerRecords { get; private set; }
	private static bool configured;
	public static float Sigma { get; private set; }
	public static float RegionalSigma { get; private set; }
	public static float Scale { get; private set; } = 1f;
	public static float HitShare { get; private set; } = 1f;
	public static float UpsideSigma { get; private set; }
	public static float LaunchWeight { get; private set; }
	public static float PushWeight { get; private set; }
	public static float Floor { get; private set; }
	public static float OwnNormalization { get; private set; }
	public static float ActRecordWeight { get; private set; }
	public static float UpsideCap { get; private set; }
	public static float ActRecordSize { get; private set; }
	public static float ActRecordSizeTaper { get; private set; }
	public static bool ActRecordOddsOnly { get; private set; }
	public static float ActShare { get; private set; }
	private static bool fitForAwareBuyers;
	private static double kink, logNormalizer;
	/// <summary>Regional sync §9s: the most an unexposed region reads of the national log, the reference launch's median
	/// draw, so a connected record sells there at the flop level and a flop is unchanged.</summary>
	public static double UnexposedCapLog { get; private set; }
	public static bool Enabled => Sigma > 0f || RegionalSigma > 0f;
	private static ulong? seed;
	private static ulong Seed => seed ??= BandLife.WorldSeed;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		// Purchase conversion is already applied to the reached audience. This experiment removes
		// just its servicing cap; station servicing, reach, physical delivery and the local clocks still run.
		fitForAwareBuyers = args.Contains("--fit-for-aware-buyers");
		if (fitForAwareBuyers && !args.Contains(RegionalFitExposure.Flag))
			throw new ArgumentException("--fit-for-aware-buyers requires " + RegionalFitExposure.Flag);
		PlayerRecords = args.Contains(PlayerRecordsSwitch);
		Sigma = Read(args, SigmaPrefix, 0f, 0f, 3f);
		RegionalSigma = Read(args, RegionalPrefix, Sigma * .5f, 0f, 3f);
		Scale = Read(args, ScalePrefix, 1f, .25f, 4f);
		HitShare = Read(args, HitSharePrefix, 1f, .01f, 1f);
		UpsideSigma = Read(args, UpsidePrefix, HitShare < 1f ? .15f : 0f, 0f, 3f);
		LaunchWeight = Read(args, LaunchWeightPrefix, 0f, 0f, 20f);
		PushWeight = Read(args, PushWeightPrefix, 0f, 0f, 20f);
		Floor = Read(args, FloorPrefix, 0f, 0f, 1f);
		OwnNormalization = Read(args, OwnNormalizationPrefix, 0f, 0f, 1f);
		ActRecordWeight = Read(args, ActRecordWeightPrefix, 0f, 0f, 5f);
		bool noChartClock = args.Contains(NoChartClockSwitch) || args.Contains(FanAttachment.Switch);
		if (noChartClock) ActRecordWeight = 0f;
		UpsideCap = Read(args, UpsideCapPrefix, 0f, 0f, 10f);
		if ((ActRecordWeight > 0f || UpsideCap > 0f) && HitShare >= 1f)
			throw new ArgumentException(ActRecordWeightPrefix + " and " + UpsideCapPrefix + " need the kinked fit (" + HitSharePrefix + ").");
		ActRecordOddsOnly = !noChartClock && args.Contains(ActRecordOddsOnlySwitch);
		ActRecordSize = noChartClock ? 0f : Read(args, ActRecordSizePrefix, 0f, 0f, 3f);
		if (ActRecordSize > 0f && !ActRecordOddsOnly)
			throw new ArgumentException(ActRecordSizePrefix + " needs " + ActRecordOddsOnlySwitch + " (without it the whole kink already enlarges a connected draw).");
		ActRecordSizeTaper = noChartClock ? 0f : Read(args, ActRecordSizeTaperPrefix, 0f, 0f, 10f);
		ActShare = Read(args, ActSharePrefix, 0f, 0f, 1f);
		if (ActShare > 0f && Sigma <= 0f) throw new ArgumentException(ActSharePrefix + " needs " + SigmaPrefix + ".");
		NamedAppeal.Configure(args);
		if (NamedAppeal.Enabled && Sigma <= 0f) throw new ArgumentException(NamedAppeal.Switch + " needs " + SigmaPrefix + ".");
		if (NamedAppeal.Enabled && ActShare > 0f) throw new ArgumentException(NamedAppeal.Switch + " replaces " + ActSharePrefix + "; name one.");
		if (ActRecordSizeTaper > 0f && (ActRecordSize <= 0f || ActRecordSize > ActRecordSizeTaper * UpsideSigma + 1e-6f))
			throw new ArgumentException(ActRecordSizeTaperPrefix + " needs " + ActRecordSizePrefix + " with size <= taper x upside (a better draw must not sell less).");
		if (ActRecordOddsOnly && (ActRecordWeight <= 0f || OwnNormalization > 0f))
			throw new ArgumentException(ActRecordOddsOnlySwitch + " needs " + ActRecordWeightPrefix + " and no own-normalization.");
		if (ActRecordWeight > 0f && !HitActCadence.ClockEnabled)
			throw new ArgumentException(ActRecordWeightPrefix + " reads the hit-act Top 40 clock (--known-act-airplay or a hit-act cadence switch).");
		if (!Enabled && (Scale != 1f || HitShare != 1f))
			throw new ArgumentException(ScalePrefix + " and " + HitSharePrefix + " require " + SigmaPrefix + ".");
		Prepare();
		configured = true;
	}

	internal static void SetForChecks(float sigma, float regionalSigma, float scale, ulong checkSeed, float hitShare = 1f, float upside = 0f,
		float launchWeight = 0f, float pushWeight = 0f, float floor = 0f, float ownNormalization = 0f, float actRecordWeight = 0f, float upsideCap = 0f,
		bool actRecordOddsOnly = false, bool awareBuyers = false, float actRecordSize = 0f, float actRecordSizeTaper = 0f, float actShare = 0f) {
		fitForAwareBuyers = awareBuyers;
		configured = true; Sigma = sigma; RegionalSigma = regionalSigma; Scale = scale; seed = checkSeed;
		HitShare = hitShare; UpsideSigma = upside; LaunchWeight = launchWeight; PushWeight = pushWeight; Floor = floor; OwnNormalization = ownNormalization;
		ActRecordWeight = actRecordWeight; UpsideCap = upsideCap; ActRecordOddsOnly = actRecordOddsOnly; ActRecordSize = actRecordSize; ActRecordSizeTaper = actRecordSizeTaper; ActShare = actShare; Prepare();
	}

	/// <summary>Kink at the (1 - hit share) normal quantile for a launch at the reference awareness.</summary>
	private static void Prepare() {
		kink = logNormalizer = 0d;
		UnexposedCapLog = 0d;
		if (HitShare >= 1f) return;
		double low = -8d, high = 8d;
		for (int i = 0; i < 100; i++) { double mid = (low + high) / 2d; if (NormalCdf(mid) < 1d - HitShare) low = mid; else high = mid; }
		kink = (low + high) / 2d;
		logNormalizer = LogMean(kink);
		UnexposedCapLog = -Sigma * kink - logNormalizer;
		if (Floor > 0f) UnexposedCapLog = Math.Max(UnexposedCapLog, Math.Log(Floor));
	}

	private static double LogMean(double k) {
		if (UpsideCap <= 0f || UpsideSigma <= 0f) return Math.Log(Math.Exp(-Sigma * k + .5d * Sigma * Sigma) * NormalCdf(k - Sigma)
			+ Math.Exp(-UpsideSigma * k + .5d * UpsideSigma * UpsideSigma) * (1d - NormalCdf(k - UpsideSigma)));
		// Capped upside: exp(U (z - k)) up to z = k + cap / U, exp(cap) beyond.
		double top = k + UpsideCap / UpsideSigma;
		return Math.Log(Math.Exp(-Sigma * k + .5d * Sigma * Sigma) * NormalCdf(k - Sigma)
			+ Math.Exp(-UpsideSigma * k + .5d * UpsideSigma * UpsideSigma) * (NormalCdf(top - UpsideSigma) - NormalCdf(k - UpsideSigma))
			+ Math.Exp(UpsideCap) * (1d - NormalCdf(top)));
	}

	/// <summary>
	/// Log of the national factor. A stronger launch (artist recognition, campaign, label standing, all in launch
	/// awareness, and the label's campaign push, which got a record auditioned by programmers and dealers) moves
	/// the kink down, so more of its draws connect. One normalizer, at the reference launch, gives that launch
	/// mean one: a stronger launch expects more and a weaker one less. Normalizing each record fully to its own mean
	/// was tried and rejected: a weak launch that rarely connects then sells 1/p times more when it does, and
	/// on a hundred-slot chart those lottery hits from the many small releases displaced Major-family share. The
	/// reference normalizer alone moved a fifth to a third of small labels' units to Majors; own-normalization
	/// blends the two in log space.
	/// </summary>
	internal static double National(double z, float launchAwareness, float push, float actRecord = 0f,
		double? attachmentThreshold = null, double attachmentSlope = 0) {
		if (HitShare >= 1f) return Lognormal(Sigma, z);
		double k = ConnectionThreshold(launchAwareness, push);
		double sizeKink = k;
		if (ActRecordWeight > 0f) { k -= ActRecordWeight * actRecord; if (!ActRecordOddsOnly) sizeKink = k; }
		double normalizer = OwnNormalization > 0f ? logNormalizer + OwnNormalization * (LogMean(k) - logNormalizer) : logNormalizer;
		double above = UpsideSigma * Math.Max(0d, z - sizeKink);
		// --single-commercial-fit-act-record-size: a connected draw by a proven act sells larger. Off: nothing added.
		// --single-commercial-fit-act-record-size-taper: the lift fades to zero T above the size kink.
		if (ActRecordSize > 0f && z >= k)
			above += ActRecordSize * actRecord * (ActRecordSizeTaper > 0f ? Math.Max(0d, 1d - Math.Max(0d, z - sizeKink) / ActRecordSizeTaper) : 1d);
		if (UpsideCap > 0f) above = Math.Min(above, UpsideCap);
		double below = Sigma * (z - k);
		if (attachmentThreshold is double threshold && z < k) {
			double start = Math.Min(k, threshold);
			below = attachmentSlope * (Math.Max(z, start) - k) + Sigma * Math.Min(0d, z - start);
		}
		double log = (z < k ? below : above) - normalizer;
		return Floor > 0f ? Math.Max(log, Math.Log(Floor)) : log;
	}

	private static double ConnectionThreshold(float awareness, float push) =>
		kink - LaunchWeight * (awareness - LaunchReference) - PushWeight * (push - PushReference);

	// Abramowitz and Stegun 7.1.26; absolute error below 1.5e-7.
	private static double NormalCdf(double z) {
		double x = Math.Abs(z) / Math.Sqrt(2d), t = 1d / (1d + .3275911d * x);
		double erf = 1d - ((((1.061405429d * t - 1.453152027d) * t + 1.421413741d) * t - .284496736d) * t + .254829592d) * t * Math.Exp(-x * x);
		return z >= 0d ? .5d * (1d + erf) : .5d * (1d - erf);
	}

	/// <summary>Opening catalog is already selling at its known level; only live launches meet the market cold.</summary>
	/// Push is read from the label's current campaign capacity, which changes rarely; a transferred master
	/// is re-read against its new owner.
	public static float Multiplier(RecordRuntimeData record, string regionId, AILabel label) {
		return Evaluate(record, regionId, label, applyHitSupport: true);
	}

	// A gentler, continuous national slope for word of mouth only. Keep the same regional taste draw.
	internal static float SmoothBuzz(RecordRuntimeData record, string regionId) =>
		(float)Math.Exp(Lognormal(.5f, CachedNationalZ(record))
			+ Lognormal(RegionalSigma, CachedRegionalZ(record, regionId)));

	// Reallocate residual taste variance, preserving the shared song and performance.
	internal static void AddGroupTaste(Record record, float[] shifts, bool uniform = false) {
		string id = record.recordId;
		double residual = Math.Max(0, 1 - NamedAppeal.AudibleShare);
		double variance = CellExposure.GroupVariance;
		if (CellExposure.GenreVariance && !uniform) variance = CellExposure.VarianceFor(record, variance, residual);
		double shared = (Math.Sqrt(residual - variance) - Math.Sqrt(residual)) * Normal(id, NationalKey, NationalDecision);
		for (int i = 0; i < shifts.Length; i++)
			shifts[i] += (float)(shared + Math.Sqrt(variance) * Normal(id, "group-taste", 0x43460600U + 2U * (uint)i));
	}

	// Request propensity per contact. No inventory, retail ramp, purchase rate or purchased-to-date.
	internal static float EnthusiasmRate(RecordRuntimeData record, string region, float quality, FanReleaseRegion cohort) {
		if (!Applies(record) || cohort?.buyerMix is not { } mix || record.fanAudience.drawShifts is not { } shifts) return 0;
		double z = CachedNationalZ(record);
		double regional = Lognormal(RegionalSigma, CachedRegionalZ(record, region));
		double fans = SumValues(cohort.initial), likes = cohort.likeHeads ?? 0, knows = cohort.knowsOnlyHeads ?? 0;
		double scale = cohort.knowsShare / Math.Max(1, fans + likes + knows);
		double rate = 0;
		for (int i = 0; i < mix.Length; i++) {
			var m = cohort.relationshipMix;
			double weight = (1 - cohort.knowsShare) * (m?[0][i] ?? mix[i]) + scale *
				(knows * (m?[1][i] ?? mix[i]) + 1.5 * likes * (m?[2][i] ?? mix[i]) + 2 * fans * (m?[3][i] ?? mix[i]));
			if (FandomExperiment.Requests && cohort.commitment != null)
				weight += scale * fans * m[3][i] * 8 * cohort.commitment[i];
			rate += weight * Math.Exp(Lognormal(.5f, z + shifts[i] + (cohort.affinity?[i] ?? 0)) + regional);
		}
		return (float)Math.Clamp(.0072 * quality / .7 * rate, 0, 1);
	}

	internal static float[] GroupBuzz(RecordRuntimeData record, string regionId, AILabel label) {
		if (!CellExposure.DemographicResponse || !CellExposure.BuzzLiking || !Applies(record)
			|| record.fanAudience?.drawShifts is not { } shifts) return null;
		var (z, push) = NationalInputs(record, label);
		double regional = Lognormal(RegionalSigma, CachedRegionalZ(record, regionId));
		bool capped = !fitForAwareBuyers && RegionalFitExposure.Enabled && !RegionalFitExposure.Exposed(record, regionId);
		var weights = new float[shifts.Length];
		var affinity = record.fanAudience.regions.GetValueOrDefault(regionId)?.affinity;
		for (int i = 0; i < shifts.Length; i++) {
			double draw = z + shifts[i] + (affinity?[i] ?? 0);
			double log = CellExposure.BuzzSmooth ? Lognormal(.5f, draw)
				: National(draw, record.initialLaunchAwareness, push, record.actChartRecordAtLaunch ?? 0f);
			if (capped && !CellExposure.BuzzSmooth) log = Math.Min(log, UnexposedCapLog);
			weights[i] = (float)Math.Exp(log + regional);
		}
		return weights;
	}

	/// <summary>Read-only attribution under the current owner/push; not a counterfactual simulation.</summary>
	public static float WithoutHitSupport(RecordRuntimeData record, string regionId, AILabel label) =>
		Evaluate(record, regionId, label, applyHitSupport: false);

	internal static (float Stranger, float Knows, float LikeCommitment, float Fans, float FanCommitment, float FloorExtra,
		bool PublicConnected, float PublicCap, float ListenerStranger, float ListenerKnows, float ListenerPublicCap, float RequestFanCommitment) AudienceResponse(
		RecordRuntimeData record, string regionId, AILabel label, double continuity, double fanTaste, bool hasKnows, bool hasLikes, bool hasFans,
		double recognition = 0, double maxStrangerShift = 0, double strangerSlope = 0, double halfSaturation = .10,
		double nameFloor = 0, double cellCurrency = 0,
		(double Stranger, double Knows, double ListenerKnows)? replayShares = null, double regionPopulation = 0) {
		if (!Applies(record)) return (1f, 1f, 1f, 1f, 1f, 0f, false, 1f, 1f, 1f, 1f, 0f);
		var (baseZ, push) = NationalInputs(record, label);
		float awareness = record.initialLaunchAwareness;
		double regional = Lognormal(RegionalSigma, CachedRegionalZ(record, regionId));
		double threshold = ConnectionThreshold(awareness, push);
		double plateau = National(threshold, awareness, push);
		if (!CellExposure.DemographicResponse || record.fanAudience?.drawShifts is not { } shifts
			|| !record.fanAudience.regions.TryGetValue(regionId, out var audience) || audience.buyerMix is not { } mix)
			return At(baseZ);

		// Average conversion rates, never the draws. The national flag still governs the title-wide purchase caps.
		var weights = audience.relationshipMix;
		var strangers = weights?[0] ?? mix;
		var acquaintances = weights?[1] ?? mix;
		var admirers = weights?[2] ?? mix;
		var followers = weights?[3] ?? mix;
		// Shadow prices only. Keep contact, exposure, likes, fans and the actual hearing fixed.
		if (FandomExperiment.Audit && record.weeksSinceRelease <= 6 && recognition > 0
				&& replayShares is { } sharesAtSale && CellExposure.LaunchSink != null) {
			double p = recognition, raised = p + .5 * p * (1 - p);
			double s = sharesAtSale.Stranger, k = sharesAtSale.Knows;
			double heads = audience.initial.Values.Sum() + (audience.likeHeads ?? 0) + (audience.knowsOnlyHeads ?? 0);
			double addedShare = Math.Min(s, .5 * (1 - p) * heads / Math.Max(1, regionPopulation));
			double cold = 0, actual = 0, wider = 0, mild = 0, strong = 0, all = 0;
			for (int i = 0; i < mix.Length; i++) {
				if (mix[i] <= 0) continue;
				double z = baseZ + shifts[i] + (audience.affinity?[i] ?? 0);
				var v = At(z);
				double a = s * strangers[i], b = k * acquaintances[i], move = addedShare * strangers[i];
				cold += (a + b) * At(z, 0).Stranger;
				actual += a * v.Stranger + b * v.Knows;
				var familiar = At(z, raised);
				wider += (a - move) * familiar.Stranger + (b + move) * familiar.Knows;
				mild += a * v.Stranger + b * At(z, p, .25).Knows;
				strong += a * v.Stranger + b * At(z, p, .50).Knows;
				all += (a + b) * familiar.Knows;
			}
			Godot.GD.Print(FormattableString.Invariant(
				$"FANDOM_PRICE {record.baseRecord.recordId},{regionId},{record.weeksSinceRelease},{audience.committedShare:R},{cold:R},{actual:R},{wider:R},{mild:R},{strong:R},{all:R}"));
		}
		// Paired week-one diagnostic. Hold the launch, exposure, population and keyed draws fixed.
		if (CellExposure.LaunchSink != null && record.weeksSinceRelease == 1 && replayShares is { } launch
				&& (CellExposure.GenreVariance || CellExposure.ActAffinity) && !audience.profileReported) {
			audience.profileReported = true;
			var uniform = record.fanAudience.uniformShifts ?? shifts;
			double plain = 0, styled = 0, live = 0, absolute = 0, fanShift = 0;
			for (int i = 0; i < mix.Length; i++) {
				if (mix[i] <= 0) continue;
				double Broad(double shift) {
					var response = At(baseZ + shift);
					return launch.Stranger * strangers[i] * response.Stranger + launch.Knows * acquaintances[i] * response.Knows;
				}
				double memory = audience.affinity?[i] ?? 0;
				double current = Broad(shifts[i]);
				plain += uniform[i] == shifts[i] ? current : Broad(uniform[i]);
				styled += current;
				live += memory == 0 ? current : Broad(shifts[i] + memory);
				absolute += mix[i] * Math.Abs(memory);
				fanShift += followers[i] * memory;
			}
			Godot.GD.Print(FormattableString.Invariant(
				$"FAME_PAIR {record.baseRecord.recordId},{regionId},{record.baseRecord.primaryGenre},{baseZ:R},{plain:R},{styled:R},{live:R},{absolute:R},{fanShift:R}"));
		}
		if (CellExposure.Replay && record.weeksSinceRelease == 1 && replayShares is { } shares
			&& record.fanAudience.replay is { } replay && replay.Begin(regionId)) {
			for (int arm = 0; arm < 4; arm++) {
				double conversion = 0, listener = 0, connected = 0;
				for (int i = 0; i < mix.Length; i++) {
					if (mix[i] <= 0) continue;
					var v = At(baseZ + (arm == 3 ? shifts : arm == 1 ? replay.Genre : arm == 2 ? replay.Performer : replay.Control)[i] + (audience.affinity?[i] ?? 0));
					conversion += strangers[i] * shares.Stranger * v.Stranger + acquaintances[i] * shares.Knows * v.Knows;
					listener += strangers[i] * shares.Stranger * v.ListenerStranger + acquaintances[i] * shares.ListenerKnows * v.ListenerKnows;
					if (v.PublicConnected) connected += mix[i];
				}
				replay.Add(arm, conversion, listener, connected);
			}
			replay.Write(record.baseRecord, regionId, baseZ, threshold);
			if (CellExposure.GroupDraws) {
				var values = new List<string>();
				for (int i = 0; i < mix.Length; i++)
					values.Add(FormattableString.Invariant($"{mix[i]:R},{replay.Deterministic[i] + (audience.affinity?[i] ?? 0):R},{followers[i]:R}"));
				Godot.GD.Print($"GROUP_REPLAY {record.baseRecord.recordId},{regionId},{string.Join(",", values)}");
			}
		}
		double coldSum = 0, knownSum = 0, likeSum = 0, fanSum = 0, commitment = 0, extra = 0, cap = 0;
		double listenerCold = 0, listenerKnown = 0, listenerCap = 0, request = 0;
		bool recruit = CellExposure.Relationships && replayShares.HasValue;
		if (recruit) audience.recruitmentWeights ??= new double[mix.Length];
		for (int i = 0; i < mix.Length; i++) {
			double w = mix[i];
			if (w <= 0) continue;
			var v = At(baseZ + shifts[i] + (audience.affinity?[i] ?? 0));
			if (recruit) {
				var buyers = replayShares.Value;
				audience.recruitmentWeights[i] = buyers.Stranger * strangers[i] * v.Stranger
					+ buyers.Knows * acquaintances[i] * v.Knows;
			}
			coldSum += strangers[i] * v.Stranger;
			knownSum += acquaintances[i] * v.Knows;
			likeSum += admirers[i] * v.LikeCommitment;
			fanSum += followers[i] * v.Fans;
			commitment += followers[i] * v.FanCommitment;
			extra += strangers[i] * v.FloorExtra;
			cap += w * v.PublicCap;
			listenerCold += strangers[i] * v.ListenerStranger;
			listenerKnown += acquaintances[i] * v.ListenerKnows;
			listenerCap += w * v.ListenerPublicCap;
			request += followers[i] * v.RequestFanCommitment;
			if (record.weeksSinceRelease == 1)
				CellExposure.NoteResponse(record.baseRecord, i, w, v.Stranger, v.PublicConnected, baseZ >= threshold);
		}
		return ((float)coldSum, (float)knownSum, (float)likeSum, (float)fanSum, (float)commitment, (float)extra,
			baseZ >= threshold, (float)cap, (float)listenerCold, (float)listenerKnown, (float)listenerCap, (float)request);

		(float Stranger, float Knows, float LikeCommitment, float Fans, float FanCommitment, float FloorExtra,
			bool PublicConnected, float PublicCap, float ListenerStranger, float ListenerKnows, float ListenerPublicCap, float RequestFanCommitment) At(double z, double? known = null, double discount = 0) {
			double stranger = National(z, awareness, push);
			double publicCap = Math.Max(stranger, plateau);
			double familiarity = (known ?? recognition) * continuity;
			double knowsThreshold = .25 + .55 * (1 - continuity);
			if (FanAttachment.FollowupBalance)
				knowsThreshold -= .25 * familiarity / (halfSaturation + familiarity) * continuity;
			double currencyShift = CellExposure.CurrencyShift > 0 && cellCurrency > 0
				? CellExposure.CurrencyShift * cellCurrency * continuity : 0;
			double ApplyShift(double baseVal) => currencyShift <= 0 ? baseVal
				: CellExposure.CurrencyShiftCap ? (baseVal < threshold ? Math.Min(baseVal + currencyShift, threshold) : baseVal)
				: baseVal + currencyShift;
			double knowsZ = hasKnows ? ApplyShift(z) : z;
			double knows = (hasKnows || known.HasValue || FanAttachment.PeakWeek || FameGatekeepers.CleanRequests)
				&& (z < threshold || (hasKnows && currencyShift > 0 && !CellExposure.CurrencyShiftCap))
				? National(knowsZ, awareness, push, attachmentThreshold: knowsThreshold - discount * continuity,
					attachmentSlope: FanAttachment.FollowupBalance ? .5 * strangerSlope : 0) : stranger;
			if (maxStrangerShift > 0 && (known ?? recognition) > 0 && z > 0 && z < threshold) {
				// The weakest material eases into the shift between draws of 0 and .35.
				double shift = maxStrangerShift * familiarity / (halfSaturation + familiarity) * Math.Min(1d, z / .35);
				stranger = National(z, awareness, push, attachmentThreshold: Math.Max(knowsThreshold, threshold - shift),
					attachmentSlope: strangerSlope);
			}
			// --name-recognition-floor: people who know an act they have been hearing try its weak single on the name.
			double nameLog = nameFloor > 0 && z < threshold ? plateau + Math.Log(nameFloor) : double.NegativeInfinity;
			if (hasKnows) knows = Math.Max(knows, nameLog);
			// --cell-currency: people who know a current act pull a below-kink draw toward a mid-chart response.
			double currencyPull = CellExposure.Currency && cellCurrency > 0 && z < threshold ? CellExposure.Alpha * cellCurrency * continuity : 0;
			if (hasKnows) knows = CellExposure.PullTowardMid(knows, plateau, currencyPull);
			double listenerStranger = stranger, listenerKnows = knows, listenerPublicCap = publicCap;
			if (FandomExperiment.FamiliarTrial && hasKnows)
				knows = FandomExperiment.FamiliarLog(knows, plateau, continuity);
			if (FameGatekeepers.ContactFullKnows && !hasKnows && z < threshold)
				listenerKnows = Math.Max(nameLog, National(z, awareness, push, attachmentThreshold: knowsThreshold,
					attachmentSlope: FanAttachment.FollowupBalance ? .5 * strangerSlope : 0));
			if (!fitForAwareBuyers && RegionalFitExposure.Enabled && !RegionalFitExposure.Exposed(record, regionId)) {
				stranger = Math.Min(stranger, UnexposedCapLog);
				knows = Math.Min(knows, UnexposedCapLog);
				if (!FanAttachment.FollowupBalance && !FanAttachment.PeakWeek) publicCap = Math.Min(publicCap, UnexposedCapLog);
			}
			// Normalize within the region so its fit draw cancels out of the commitment ratio.
			double likesZ = hasLikes ? ApplyShift(z) : z;
			double likes = hasLikes ? CellExposure.PullTowardMid(Math.Max(nameLog, National(likesZ, awareness, push, attachmentThreshold: .1)), plateau, currencyPull)
				: double.NegativeInfinity;
			if (FandomExperiment.FamiliarTrial && hasLikes)
				likes = FandomExperiment.FamiliarLog(likes, plateau, continuity);
			double fans = hasFans ? National(z, awareness, push, attachmentThreshold: .1 - .35 * fanTaste) : double.NegativeInfinity;
			float requestFanCommitment = FameGatekeepers.CleanRequests && hasFans
				? (float)Math.Exp(Math.Min(0, National(z, awareness, push, attachmentThreshold: .25) - plateau)) : 0f;
			float cold = (float)(Scale * Math.Exp(stranger + regional));
			float floorExtra = FanAttachment.MatchedAudit
				? Math.Max(0, (float)(Scale * Math.Exp(HitActFitSupport.Apply(record, stranger) + regional)) - cold) : 0;
			return (cold, (float)(Scale * Math.Exp(knows + regional)), (float)Math.Exp(Math.Min(0, likes - plateau)),
				(float)(Scale * Math.Exp(fans + regional)), (float)Math.Exp(Math.Min(0, fans - plateau)), floorExtra,
				z >= threshold, (float)(Scale * Math.Exp(publicCap + regional)),
				(float)(Scale * Math.Exp(listenerStranger + regional)), (float)(Scale * Math.Exp(listenerKnows + regional)),
				(float)(Scale * Math.Exp(listenerPublicCap + regional)), requestFanCommitment);
		}
	}

	/// <summary>Whether the record meets the market cold and so carries a commercial fit: a live AI release, or the player's
	/// with <see cref="PlayerRecordsSwitch"/>.</summary>
	public static bool Applies(RecordRuntimeData record) => Enabled && record?.baseRecord != null &&
		(!record.baseRecord.isPlayerOwned || PlayerRecords) && record.baseRecord.releaseDate > GameDate.StartDate;

	/// <summary>§9s: whether the record's own national draw connected, i.e. is above <see cref="UnexposedCapLog"/>.</summary>
	public static bool Connected(RecordRuntimeData record, AILabel label) =>
		Applies(record) && RawNationalLog(record, label) > UnexposedCapLog;

	/// <summary>§9x: the record's own national log draw, for a programmer's read of it (<see cref="StationPicks"/>
	/// <c>fit</c>); 0 (the reference median) when the fit does not apply.</summary>
	public static double NationalLog(RecordRuntimeData record, AILabel label) => Applies(record) ? RawNationalLog(record, label) : 0d;

	/// <summary>Audit read: the latent national draw and launch push that <see cref="NationalLog"/> combines with launch
	/// awareness. Keyed, so reading it draws nothing.</summary>
	public static (double Z, float Push) NationalInputs(RecordRuntimeData record, AILabel label) =>
		(CachedNationalZ(record),
			ActEarnedCampaignImpact.Apply(ChartSimulator.GetCampaignImpact(label), record.baseRecord.recordId) * RecordCampaignSpend.PushFactor(record));

	private static double RawNationalLog(RecordRuntimeData record, AILabel label) {
		float push = ActEarnedCampaignImpact.Apply(ChartSimulator.GetCampaignImpact(label), record.baseRecord.recordId) * RecordCampaignSpend.PushFactor(record);
		return National(CachedNationalZ(record), record.initialLaunchAwareness, push,
			record.actChartRecordAtLaunch ?? 0f);
	}

	/// <summary>Recency of the act's last Top 40 at <paramref name="week"/>: 1 that week, halving every
	/// <see cref="ActRecordHalfLifeWeeks"/>, 0 past <see cref="ActRecordWindowWeeks"/> or never. An opening career's last
	/// pre-1960 Top 40 counts from mid-year (<see cref="HitActCadence.WeeksSinceTop40"/>).</summary>
	internal static float ActRecord(SimulatedArtist artist, int week) {
		if (artist == null) return 0f;
		int age = HitActCadence.WeeksSinceTop40(artist, week);
		return age > ActRecordWindowWeeks ? 0f : (float)Math.Pow(.5d, age / (double)ActRecordHalfLifeWeeks);
	}

	/// <summary>Freezes the act's chart record on a live AI single at launch; off, or already captured, does nothing.</summary>
	public static void CaptureActRecord(RecordRuntimeData record, SimulatedArtist artist, int week) {
		if (ActRecordWeight <= 0f || record?.baseRecord == null || record.actChartRecordAtLaunch.HasValue) return;
		if (record.baseRecord.format != ReleaseFormat.Single || !Applies(record) || week <= 0) return;
		record.actChartRecordAtLaunch = ActRecord(artist, week);
	}

	internal static float ListenerFit(RecordRuntimeData record, string regionId, AILabel label) =>
		Evaluate(record, regionId, label, applyHitSupport: true, ignoreExposure: true);

	private static float Evaluate(RecordRuntimeData record, string regionId, AILabel label, bool applyHitSupport, bool ignoreExposure = false) {
		if (!Applies(record)) return 1f;
		string id = record.baseRecord.recordId;
		if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(regionId))
			throw new InvalidOperationException("Commercial fit requires persistent record and region IDs.");
		double nationalLog = RawNationalLog(record, label);
		// §9s: the connection is realized only where the record is exposed; a hit act's floor still applies on top.
		if (!ignoreExposure && !fitForAwareBuyers && RegionalFitExposure.Enabled && !RegionalFitExposure.Exposed(record, regionId))
			nationalLog = Math.Min(nationalLog, UnexposedCapLog);
		if (applyHitSupport && HitActFitSupport.Enabled && !FameGatekeepers.Applies(record.baseRecord)
			&& !FanAttachment.RungResponseApplies(record.baseRecord))
			nationalLog = HitActFitSupport.Apply(record, nationalLog);
		double log = nationalLog + Lognormal(RegionalSigma, CachedRegionalZ(record, regionId));
		return (float)(Scale * Math.Exp(log));
	}

	/// <summary>Log of a mean-one lognormal factor.</summary>
	private static double Lognormal(float sigma, double z) => sigma * z - .5 * sigma * sigma;

	private static double SumValues(Dictionary<string, double> values) {
		double sum = 0d;
		foreach (double v in values.Values) sum += v;
		return sum;
	}

	private static double CachedRegionalZ(RecordRuntimeData record, string regionId) {
		ulong currentSeed = Seed;
		string recordId = record.baseRecord.recordId;
		if (record.cachedFitRegionalSeed != currentSeed || record.cachedFitRegionalRecordId != recordId) {
			record.cachedFitRegionalSeed = currentSeed;
			record.cachedFitRegionalRecordId = recordId;
			record.cachedRegionalZ = null;
		}
		var map = record.cachedRegionalZ ??= new Dictionary<string, double>(StringComparer.Ordinal);
		if (map.TryGetValue(regionId, out double cached)) return cached;
		double z = Normal(recordId, regionId, RegionalDecision);
		map[regionId] = z;
		return z;
	}

	private static void EnsureCachedFitDraws(RecordRuntimeData record) {
		ulong currentSeed = Seed;
		Record r = record.baseRecord;
		bool namedDraw = NamedAppeal.Draw;
		bool novelty = SongPurchaseSaturation.RecentCoverNovelty;
		if (!double.IsNaN(record.cachedNationalZ) &&
			record.cachedFitSeed == currentSeed &&
			record.cachedFitRecordId == r.recordId &&
			record.cachedFitArtistId == r.artistId &&
			record.cachedFitSongId == r.songId &&
			record.cachedFitRecentCover == record.recentCoverAtLaunch &&
			record.cachedFitRecentCoverNovelty == novelty &&
			record.cachedFitActShare == ActShare &&
			record.cachedFitNamedDraw == namedDraw &&
			record.cachedFitSongShare == NamedAppeal.SongShare &&
			record.cachedFitPerformanceShare == NamedAppeal.PerformanceShare &&
			record.cachedFitNamedActShare == NamedAppeal.ActShare)
			return;

		record.cachedFitSeed = currentSeed;
		record.cachedFitRecordId = r.recordId;
		record.cachedFitArtistId = r.artistId;
		record.cachedFitSongId = r.songId;
		record.cachedFitRecentCover = record.recentCoverAtLaunch;
		record.cachedFitRecentCoverNovelty = novelty;
		record.cachedFitActShare = ActShare;
		record.cachedFitNamedDraw = namedDraw;
		record.cachedFitSongShare = NamedAppeal.SongShare;
		record.cachedFitPerformanceShare = NamedAppeal.PerformanceShare;
		record.cachedFitNamedActShare = NamedAppeal.ActShare;
		record.cachedSongZ = double.NaN;
		record.cachedPerformanceZ = double.NaN;
		record.cachedNationalZ = NationalZ(r, record.recentCoverAtLaunch);
	}

	private static double CachedNationalZ(RecordRuntimeData record) {
		EnsureCachedFitDraws(record);
		return record.cachedNationalZ;
	}

	private static double CachedSongZ(RecordRuntimeData record) {
		EnsureCachedFitDraws(record);
		if (double.IsNaN(record.cachedSongZ)) record.cachedSongZ = SongZ(record.baseRecord, record.recentCoverAtLaunch);
		return record.cachedSongZ;
	}

	private static double CachedPerformanceZ(RecordRuntimeData record) {
		EnsureCachedFitDraws(record);
		if (double.IsNaN(record.cachedPerformanceZ)) record.cachedPerformanceZ = PerformanceZ(record.baseRecord);
		return record.cachedPerformanceZ;
	}

	/// <summary>Box-Muller over two counter draws; week 0 because the response never changes.</summary>
	/// <summary>The record's standard normal national draw; with the act share, part of it is the act's own keyed draw.</summary>
	internal static double NationalZ(Record record, bool recentCoverAtLaunch = false) {
		double z = Normal(record.recordId, NationalKey, NationalDecision);
		// --named-appeal (F2): the song's and the performance's parts join the taste draw, still standard normal.
		if (NamedAppeal.Draw) {
			double act = NamedAppeal.ActShare > 0d && !string.IsNullOrEmpty(record.artistId)
				? Normal(record.artistId, ActKey, ActDecision) : 0d;
			return NamedAppeal.Combine(SongZ(record, recentCoverAtLaunch), PerformanceZ(record), z, act);
		}
		if (ActShare <= 0f || string.IsNullOrEmpty(record.artistId)) return z;
		return Math.Sqrt(ActShare) * Normal(record.artistId, ActKey, ActDecision) + Math.Sqrt(1d - ActShare) * z;
	}

	/// <summary>F2: the song's keyed appeal, shared by every record of the song; a record without a song id keeps its own.</summary>
	internal static double SongZ(Record record, bool recentCoverAtLaunch = false) {
		double z = Normal(string.IsNullOrEmpty(record.songId) ? record.recordId : record.songId, SongKey, SongDecision);
		return recentCoverAtLaunch && SongPurchaseSaturation.RecentCoverNovelty && z > 0d ? .25 * z : z;
	}

	internal static double PerformanceZ(Record record) => Normal(record.recordId, PerformanceKey, PerformanceDecision);

	/// <summary>F2: a listener's hearing of the record as a national log, through the same curve as <see cref="NationalLog"/>
	/// but from the audible parts (song, performance) and the listener's own keyed noise, and without the act's chart
	/// clock. 0 (the reference median) when the fit does not apply.</summary>
	public static double EarLog(RecordRuntimeData record, AILabel label, string listenerId) {
		if (!Applies(record)) return 0d;
		Record r = record.baseRecord;
		float push = ActEarnedCampaignImpact.Apply(ChartSimulator.GetCampaignImpact(label), r.recordId) * RecordCampaignSpend.PushFactor(record);
		double act = NamedAppeal.EarAct && NamedAppeal.ActShare > 0d && !string.IsNullOrEmpty(r.artistId)
			? Normal(r.artistId, ActKey, ActDecision) : 0d;
		double ear = NamedAppeal.Ear(CachedSongZ(record), CachedPerformanceZ(record), Normal(r.recordId, "ear|" + listenerId, EarDecision), act);
		return National(ear, record.initialLaunchAwareness, push, 0f);
	}

	private static double Normal(string recordId, string key, uint decision) {
		double u1 = PhiloxCounterRandom.Unit(Seed, recordId, key, 0, decision);
		double u2 = PhiloxCounterRandom.Unit(Seed, recordId, key, 0, decision | 1U);
		return Math.Sqrt(-2.0 * Math.Log(Math.Max(u1, 1e-300))) * Math.Cos(2.0 * Math.PI * u2);
	}

	private static float Read(string[] args, string prefix, float fallback, float min, float max) {
		string raw = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?.Substring(prefix.Length);
		if (raw == null) return fallback;
		if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || value < min || value > max)
			throw new ArgumentException($"{prefix} takes a number from {min} to {max}.");
		return value;
	}
}
