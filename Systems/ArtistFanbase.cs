using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// Experimental returning audience, earned from settled purchases and saved with the artist.
/// National reach is the sum of regional/segment cohorts. Replaces their share of anonymous demand;
/// all intent still passes through inventory, store capacity and the existing consumer purse.
/// --artist-fanbase=0 observes acquisitions with an exact identity demand path. No global RNG.
/// Singles only. --player-fanbase adds the player's records and acts, fed by store and trunk sales alike.
/// </summary>
public static class ArtistFanbase {
	public const string TrialPrefix = "--artist-fanbase=";
	public const string RecruitPrefix = "--artist-fanbase-recruit=";
	public const string HalfLifePrefix = "--artist-fanbase-half-life=";
	public const string PlayerSwitch = "--player-fanbase";
	public const double CohortCapacityShare = .20;
	/// <summary>--player-fanbase: the player's acts earn, keep and use returning buyers. Off, they are skipped.</summary>
	public static bool PlayerActs { get; private set; }
	public static bool Enabled { get; private set; }
	public static double TrialRate { get; private set; }
	public static double Recruitment { get; private set; } = .35;
	public static double HalfLife { get; private set; } = 104;
	private static bool configured;
	private static readonly Dictionary<string, double> attention = new(StringComparer.Ordinal);
	private const int LikeOverlapWeeks = 3;
	private static readonly Dictionary<string, int> overlappingSingles = new(StringComparer.Ordinal);
	private static readonly Dictionary<(string, int, Genre), Dictionary<string, double>> routes = new();
	private static readonly Dictionary<(string, int), Dictionary<string, double>> capacities = new();
	private static readonly List<string> keyBuffer = new();
	private static readonly List<string> regionKeyBuffer = new();
	private static readonly double[] settleRoom = new double[FanCohorts.Count];
	private static readonly double[] settleGains = new double[FanCohorts.Count];
	private static readonly Dictionary<string, MarketRegion> settleMarkets = new(StringComparer.Ordinal);
	private static readonly Dictionary<(SimulatedArtist Artist, string Region, string Segment), (double Gain, double Loss, double[] Female)> settleGainsMap = new();
	private static readonly HashSet<SimulatedArtist> settleTouched = new();
	private static readonly Dictionary<SimulatedArtist, Dictionary<string, double>> settleClaimWeights = new();
	private static readonly double[] decayBy4 = BuildDecayBy4();
	private static double[] BuildDecayBy4() {
		var table = new double[27];
		for (int i = 0; i < table.Length; i++) table[i] = Math.Pow(.5, i / 4d);
		return table;
	}
	private static double WeightDecay(int age) => age < decayBy4.Length ? decayBy4[age] : Math.Pow(.5, age / 4d);

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		Enabled = args.Any(a => a.StartsWith(TrialPrefix, StringComparison.Ordinal));
		TrialRate = Read(args, TrialPrefix, 0, 0, 1);
		Recruitment = Read(args, RecruitPrefix, .35, 0, 1);
		HalfLife = Read(args, HalfLifePrefix, 104, 13, 520);
		NamedAppeal.Configure(args);
		PlayerActs = args.Contains(PlayerSwitch);
		if (PlayerActs && !Enabled) throw new ArgumentException(PlayerSwitch + " requires " + TrialPrefix);
		if (!Enabled && args.Any(a => a.StartsWith(RecruitPrefix) || a.StartsWith(HalfLifePrefix)))
			throw new ArgumentException("Fanbase recruitment/retention requires " + TrialPrefix);
		configured = true;
	}
	private static double Read(string[] args, string prefix, double fallback, double min, double max) {
		var values = args.Where(a => a.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
		if (values.Length > 1) throw new ArgumentException("Name " + prefix + " once.");
		if (values.Length == 0) return fallback;
		if (!double.TryParse(values[0][prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
			|| !double.IsFinite(v) || v < min || v > max) throw new ArgumentException(prefix + $" requires [{min}, {max}].");
		return v;
	}
	internal static void SetForChecks(bool enabled, double trial = .25, double recruitment = .35, double halfLife = 104, bool playerActs = false) {
		configured = true; PlayerActs = playerActs; Enabled = enabled; TrialRate = trial; Recruitment = recruitment; HalfLife = halfLife;
		attention.Clear(); overlappingSingles.Clear(); routes.Clear(); capacities.Clear();
	}
	private static bool Single(RecordRuntimeData record) => record?.baseRecord != null &&
		record.baseRecord.format == ReleaseFormat.Single && !Skips(record.baseRecord.isPlayerOwned);
	private static bool Skips(bool playerOwned) => playerOwned && !PlayerActs;
	private static int Year => TimeManager.Instance?.CurrentDate.year ?? 1960;
	private static int Week => ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
	private static double Weight(RecordRuntimeData record) => WeightDecay(Math.Max(0, record.weeksSinceRelease - 1));

	internal static Dictionary<string, double> Capacity(MarketRegion region, int year) => Capacity(region, year, store: true);
	/// <summary>store false: a read that leaves the cache as it was (the audience ledger reads before the sim might).</summary>
	internal static Dictionary<string, double> Capacity(MarketRegion region, int year, bool store) {
		var key = (region.regionId, year);
		if (capacities.TryGetValue(key, out var result)) return result;
		var model = region.segmentCapacities ?? SegmentCapacityModel.Create(region, year);
		double population = Math.Max(0, region.GetRecordBuyingPopulation());
		result = new();
		foreach (var pair in model.Shares) result[pair.Key.ToString()] = population * pair.Value * CohortCapacityShare;
		if (store) capacities[key] = result;
		return result;
	}
	private static Dictionary<string, double> Route(Genre genre, MarketRegion region, int year, bool store = true) {
		genre = GenreCatalog.MapLegacy(genre, year);
		var key = (region.regionId, year, genre);
		if (routes.TryGetValue(key, out var result)) return result;
		result = new();
		if (GenreCatalog.TryGet(genre, out GenreProfile profile)) {
			var caps = Capacity(region, year, store);
			foreach (var pair in profile.SegmentWeights)
				if (pair.Value > 0 && caps.GetValueOrDefault(pair.Key) > 0) result[pair.Key] = pair.Value * caps[pair.Key];
			double total = 0;
			foreach (double v in result.Values) total += v;
			if (total > 0) {
				keyBuffer.Clear();
				foreach (string segment in result.Keys) keyBuffer.Add(segment);
				for (int i = 0; i < keyBuffer.Count; i++) result[keyBuffer[i]] /= total;
			}
		}
		if (store) routes[key] = result;
		return result;
	}
	/// <summary>Read-only: a genre's segment route in a region (weights sum to 1), for the audience ledger.</summary>
	internal static IReadOnlyDictionary<string, double> RouteFor(Genre genre, MarketRegion region, int year) => Route(genre, region, year, store: false);
	internal static ArtistFanbaseData Ensure(SimulatedArtist artist, IEnumerable<MarketRegion> regions, int week, int year) {
		if (artist.fanbase != null) return artist.fanbase;
		var data = new ArtistFanbaseData { lastDecayWeek = week };
		// Explicit opening estimate, using only pre-simulation public history, never current/future chart success.
		// --opening-group-fandom: a youth group's returning buyers thin out on a shorter half-life.
		double halfLifeYears = OpeningCareers.IsYouthGroup(artist) ? OpeningCareers.GroupFanbaseHalfLifeYears : 3d;
		double strength = artist.publicHistory?.Where(e => e.year < 1960 && e.peakPosition is > 0 and <= 100)
			.Sum(e => (e.peakPosition == 1 ? .14 : e.peakPosition <= 10 ? .07 : e.peakPosition <= 40 ? .025 : .005)
				* Math.Pow(.5, (year - e.year) / halfLifeYears)) ?? 0;
		strength = 1 - Math.Exp(-strength);
		if (strength > 0) foreach (var region in regions) {
			var heads = new Dictionary<string, double>();
			var cap = Capacity(region, year);
			foreach (var pair in Route(artist.primaryGenre, region, year)) {
				double n = Math.Min(cap[pair.Key], region.GetRecordBuyingPopulation() * .02 * strength * pair.Value);
				if (n >= 1) heads[pair.Key] = n;
			}
			if (heads.Count > 0) {
				data.regions[region.regionId] = heads;
				foreach (var pair in heads) SetCell(data, region.regionId, pair.Key, pair.Value, year);
				if (FameClaims.Tracks(artist, data)) {
					Dictionary<string, double> weights = null;
					foreach (var pair in heads)
						FameClaims.Reconcile(FameClaims.Holders(data, region.regionId, pair.Key), data.cells[region.regionId][pair.Key],
							() => weights ??= FameClaims.Weights(artist));
				}
			}
		}
		data.openingHeads = Heads(data);
		artist.fanbase = data; return data;
	}
	// ---- fan cells (BandFameRedesignDirective.md §3.1, Phase 1, observe-only) ----------------------------------------

	private static void SetCell(ArtistFanbaseData data, string region, string segment, double heads, int year) {
		data.cells ??= new();
		if (!data.cells.TryGetValue(region, out var bySegment)) data.cells[region] = bySegment = new(StringComparer.Ordinal);
		var mix = FanCohorts.Mix(region, segment, year);
		var v = new double[FanCohorts.Count];
		for (int c = 0; c < v.Length; c++) v[c] = heads * mix[c];
		bySegment[segment] = v;
	}

	/// <summary>The head's cohort split, rescaled to the head (decay and losses are proportional). A head with no split
	/// yet (opening estimate, an old save) splits by the cohort capacity mix: that is the save migration.</summary>
	internal static double[] Cell(ArtistFanbaseData data, string region, string segment, int year) {
		double heads = data.regions.TryGetValue(region, out var r) ? r.GetValueOrDefault(segment) : 0;
		data.cells ??= new();
		if (data.cells.TryGetValue(region, out var bySegment) && bySegment.TryGetValue(segment, out var v) && v?.Length == FanCohorts.Count) {
			double sum = 0; foreach (double x in v) sum += x;
			if (sum > 0) {
				// Idempotent within rounding: a split already summing to its head is left alone, so a save reloaded and
				// saved again is byte-identical.
				if (Math.Abs(sum - heads) > 1e-12 * Math.Max(1, heads)) for (int c = 0; c < v.Length; c++) v[c] *= heads / sum;
				return v;
			}
		}
		SetCell(data, region, segment, heads, year);
		return data.cells[region][segment];
	}

	/// <summary>Read-only: an act's returning buyers in a region, split at the age the audience ledger calls an adult
	/// follower. A head with no stored birth cohorts reads its segment's.</summary>
	internal static (float Young, float Adult) HeadsByAge(ArtistFanbaseData data, string region, int year) {
		if (data?.regions == null || !data.regions.TryGetValue(region, out var heads)) return (0f, 0f);
		double young = 0, adult = 0;
		foreach (var pair in heads) {
			if (pair.Value <= 0) continue;
			double[] stored = null;
			if (data.cells?.TryGetValue(region, out var bySegment) == true) bySegment.TryGetValue(pair.Key, out stored);
			var mix = stored?.Length == FanCohorts.Count && stored.Sum() > 0 ? stored : FanCohorts.Mix(region, pair.Key, year);
			double sum = mix.Sum(), under = 0;
			for (int c = 0; c < mix.Length; c++) if (AudienceLedger.MidAge(c, year) < AudienceLedger.AdultFollowerAge) under += mix[c];
			young += pair.Value * under / sum; adult += pair.Value * (1 - under / sum);
		}
		return ((float)young, (float)adult);
	}
	/// <summary>Rescales every cell to its head and drops cells whose head is gone. Telemetry calls it before reading.</summary>
	public static void SyncCells(ArtistFanbaseData data, int year) {
		if (data == null) return;
		data.cells ??= new();
		regionKeyBuffer.Clear();
		foreach (string region in data.cells.Keys) regionKeyBuffer.Add(region);
		for (int r = 0; r < regionKeyBuffer.Count; r++) {
			string region = regionKeyBuffer[r];
			var bySegment = data.cells[region];
			keyBuffer.Clear();
			foreach (string segment in bySegment.Keys) keyBuffer.Add(segment);
			for (int s = 0; s < keyBuffer.Count; s++) {
				string segment = keyBuffer[s];
				if (!data.regions.TryGetValue(region, out var reg) || !reg.ContainsKey(segment)) bySegment.Remove(segment);
			}
			if (bySegment.Count == 0) data.cells.Remove(region);
		}
		foreach (var region in data.regions) foreach (var segment in region.Value.Keys) Cell(data, region.Key, segment, year);
	}

	internal static double[] FemaleShares(ArtistFanbaseData data, string region, string segment, bool create = false) {
		if (data?.femaleShares?.GetValueOrDefault(region)?.GetValueOrDefault(segment) is { Length: FanCohorts.Count } split)
			return split;
		if (!create || data == null) return null;
		data.femaleShares ??= new();
		if (!data.femaleShares.TryGetValue(region, out var map)) data.femaleShares[region] = map = new();
		return map[segment] = Enumerable.Repeat(.5, FanCohorts.Count).ToArray();
	}

	internal static void MergeSex(ArtistFanbaseData data, string region, string segment, double[] retained,
			double[] added, double[] incoming) {
		if (incoming == null && FemaleShares(data, region, segment) == null) return;
		var split = FemaleShares(data, region, segment, true);
		for (int c = 0; c < split.Length; c++)
			if (added[c] > 0) split[c] += ((incoming?[c] ?? .5) - split[c]) * added[c] / (retained[c] + added[c]);
	}

	/// <summary>Keep retained cohort proportions and distribute recruitment by remaining cohort capacity.</summary>
	internal static void SettleCell(ArtistFanbaseData data, string region, string segment, double before, double kept,
		double gained, double after, double capacity, int year, SimulatedArtist artist = null, Dictionary<string, double> claimWeights = null,
		double[] recruitedFemale = null) {
		var v = Cell(data, region, segment, year); // sums to the head before this change (the caller sets it after)
		if (claimWeights != null) // claims at the head before this change; heads that had none migrate by recognition
			FameClaims.Reconcile(FameClaims.Holders(data, region, segment), v, () => FameClaims.Weights(artist, byRecognition: true));
		double keptShare = before > 0 ? kept / before : 0;
		var mix = FanCohorts.Mix(region, segment, year);
		var room = settleRoom;
		double total = 0;
		for (int c = 0; c < v.Length; c++) {
			v[c] = before > 0 ? v[c] * keptShare : 0;
			room[c] = Math.Max(0, capacity * mix[c] - v[c]); total += room[c];
		}
		double sum = 0;
		var gains = settleGains;
		for (int c = 0; c < v.Length; c++) gains[c] = gained * (total > 0 ? room[c] / total : mix[c]);
		MergeSex(data, region, segment, v, gains, recruitedFemale);
		for (int c = 0; c < v.Length; c++) { v[c] += gains[c]; sum += v[c]; }
		if (sum > 0) for (int c = 0; c < v.Length; c++) v[c] *= after / sum;
		else for (int c = 0; c < v.Length; c++) v[c] = after * mix[c];
		if (claimWeights != null) FameClaims.Accrue(data, region, segment, keptShare, gains, v, artist, claimWeights);
	}

	public static double Heads(ArtistFanbaseData data) {
		if (data?.regions == null) return 0;
		double total = 0;
		foreach (var x in data.regions.Values)
			foreach (double v in x.Values) total += v;
		return total;
	}
	/// <param name="halfLife">Weeks; 0 = <see cref="HalfLife"/>. A youth group passes its own (--group-fandom-decay).</param>
	internal static void Decay(ArtistFanbaseData data, int week, double halfLife = 0) {
		if (week <= data.lastDecayWeek) return;
		double retention = Math.Pow(.5, (week - data.lastDecayWeek) / (halfLife > 0 ? halfLife : HalfLife));
		foreach (var region in data.regions.Values) {
			keyBuffer.Clear();
			foreach (string segment in region.Keys) keyBuffer.Add(segment);
			for (int i = 0; i < keyBuffer.Count; i++) {
				string segment = keyBuffer[i];
				double before = region[segment]; region[segment] *= retention;
				data.departedHeads += before - region[segment];
			}
		}
		data.lastDecayWeek = week;
		data.newHeadsThisWeek = data.returningPurchasesThisWeek = 0;
	}
	public static void PrepareWeek(IEnumerable<SimulatedArtist> artists, IEnumerable<RecordRuntimeData> records,
		IEnumerable<MarketRegion> regions, int week, int year) {
		if (!Enabled) return;
		attention.Clear();
		overlappingSingles.Clear();
		foreach (var artist in artists) {
			if (artist == null || Skips(artist.isPlayerOwned)) continue;
			bool hasPre1960 = false;
			if (artist.fanbase == null && artist.publicHistory != null) {
				var hist = artist.publicHistory;
				for (int i = 0; i < hist.Count; i++) if (hist[i].year < 1960) { hasPre1960 = true; break; }
			}
			if (artist.fanbase != null || hasPre1960)
				Decay(Ensure(artist, regions, week - 1, year), week, GroupFandomDecay.FanbaseHalfLife(HalfLife, artist));
		}
		foreach (var record in records) if (Single(record) && record.fanAudience != null && record.weeksSinceRelease < (FanAttachment.PeakWeek ? 26 : 27)) {
			string artistId = record.baseRecord.artistId;
			double weight = FanAttachment.PeakWeek ? WeightDecay(Math.Max(0, record.weeksSinceRelease)) : Weight(record);
			attention[artistId] = attention.GetValueOrDefault(artistId) + weight;
			// The simulator increments release age after this pass, before demand.
			if (FanAttachment.RungResponse && record.weeksSinceRelease < LikeOverlapWeeks)
				overlappingSingles[artistId] = overlappingSingles.GetValueOrDefault(artistId) + 1;
		}
	}
	public static void CaptureLaunch(RecordRuntimeData record, SimulatedArtist artist, IEnumerable<MarketRegion> regions, int week, int year) {
		if (!Enabled || !Single(record) || artist == null || Skips(artist.isPlayerOwned) || week <= 0 ||
			record.baseRecord.releaseDate <= GameDate.StartDate || record.fanAudience != null) return;
		var audience = Ensure(artist, regions, week, year);
		Decay(audience, week, GroupFandomDecay.FanbaseHalfLife(HalfLife, artist));
		var snapshot = new FanReleaseAudience { launchWeek = week };
		if (FanAttachment.Enabled && record.baseRecord.isPlayerOwned && !FanAttachment.Applies(record.baseRecord)) {
			// The fan rung alone: the knows and likes rungs sit on the commercial fit, which player records have only under
			// --player-record-reception; --player-act-recognition then takes the full capture below.
			// Followers keep their own launch demand (ChartManager nets the two).
			snapshot.soundContinuity = FanAttachment.Continuity(artist, record.baseRecord, year);
			foreach (var region in regions) if (audience.regions.TryGetValue(region.regionId, out var fans)) {
				var own = new FanReleaseRegion();
				foreach (var pair in fans) if (pair.Value >= 1) own.initial[pair.Key] = pair.Value;
				if (own.initial.Count > 0) snapshot.regions[region.regionId] = own;
			}
			record.fanAudience = snapshot;
			return;
		}
		if (FanAttachment.Applies(record.baseRecord)) {
			FanAttachment.Capture(snapshot, artist, record.baseRecord, regions.ToArray(), year);
			record.fanAudience = snapshot;
			return;
		}
		foreach (var region in regions) if (audience.regions.TryGetValue(region.regionId, out var heads)) {
			var cohort = new FanReleaseRegion();
			if (NamedAppeal.Fans) {
				// --named-appeal (F2): every fan hears the record through their segment's taste for its two genres, with a
				// floor; segment size does not discount them.
				foreach (var pair in heads) {
					double n = pair.Value * NamedAppeal.FanFit(record.baseRecord.primaryGenre, record.baseRecord.secondaryGenre, pair.Key, year);
					if (n >= 1) cohort.initial[pair.Key] = n;
				}
			} else {
				var route = Route(record.baseRecord.primaryGenre, region, year);
				if (route.Count == 0) continue;
				double max = route.Values.Max();
				foreach (var pair in heads) if (route.TryGetValue(pair.Key, out double compatibility)) {
					double n = pair.Value * Math.Min(1, Math.Sqrt(compatibility / max));
					if (n >= 1) cohort.initial[pair.Key] = n;
				}
			}
			if (cohort.initial.Count > 0) snapshot.regions[region.regionId] = cohort;
		}
		record.fanAudience = snapshot; // Even a cold empty snapshot cannot refresh from its own later success.
	}
	public static float Demand(RecordRuntimeData record, MarketRegion region, float quality, float awareness,
		float originalRaw, AILabel label, float fanResponse, float likeCommitment = 0f, float contactAwareShare = 0f,
		float fanCommitment = 0f, float releaseRamp = 1f, double? connectedLikeShare = null,
		(double? CapHeads, bool ApplyRamp) connectedFans = default) =>
		Demand(record, region, quality, awareness, originalRaw, label, fanResponse, likeCommitment, contactAwareShare,
			fanCommitment, releaseRamp, connectedLikeShare, connectedFans, default, 0);

	internal static float Demand(RecordRuntimeData record, MarketRegion region, float quality, float awareness,
		float originalRaw, AILabel label, float fanResponse, float likeCommitment, float contactAwareShare,
		float fanCommitment, float releaseRamp, double? connectedLikeShare,
		(double? CapHeads, bool ApplyRamp) connectedFans, FanAttachment.CohortRates rates, double fitNeutralRaw) {
		if (!Enabled || !Single(record) || record.fanAudience == null ||
			!record.fanAudience.regions.TryGetValue(region.regionId, out var cohort)) return originalRaw;
		if (TrialRate == 0) {
			cohort.pending.Clear(); cohort.anonymousRaw = originalRaw; cohort.fanRaw = cohort.clearedFans = 0;
			return originalRaw;
		}
		if (FanRung(record.baseRecord) && record.fanAudience.soundContinuity > 0) {
			double share = AttentionShare(record);
			int age = record.weeksSinceRelease;
			bool rungResponse = FanAttachment.RungResponse && cohort.likeHeads.HasValue && age is >= 1 and <= 26;
			double likeAttention = rungResponse && age <= LikeOverlapWeeks
				? 1d / Math.Max(1, overlappingSingles.GetValueOrDefault(record.baseRecord.artistId)) : 1;
			return FanAttachment.Demand(cohort, originalRaw, region.GetRecordBuyingPopulation(), quality,
				rungResponse ? fanResponse : SingleCommercialFit.WithoutHitSupport(record, region.regionId, label),
				cohort.expectedContinuity ?? record.fanAudience.soundContinuity, TrialRate, share, age, rungResponse, likeCommitment, contactAwareShare,
				likeAttention, rungResponse && record.fanAudience.staggeredPriority, fanCommitment, releaseRamp,
				connectedLikeShare, connectedFans, rates, fitNeutralRaw);
		}
		if (record.weeksSinceRelease > 26)
			return Blend(cohort, originalRaw, region.GetRecordBuyingPopulation(), quality, awareness, 1, 0, 0);
		double cold = SingleCommercialFit.WithoutHitSupport(record, region.regionId, label);
		double attentionShare = Math.Min(1, Weight(record) / Math.Max(Weight(record), attention.GetValueOrDefault(record.baseRecord.artistId)));
		return Blend(cohort, originalRaw, region.GetRecordBuyingPopulation(), quality, awareness, cold,
			attentionShare, Math.Max(0, Week - record.fanAudience.launchWeek));
	}
	private static bool FanRung(Record record) => FanAttachment.Applies(record) ||
		FanAttachment.Enabled && PlayerActs && record.isPlayerOwned;
	private static double AttentionShare(RecordRuntimeData record) =>
		Math.Min(1, Weight(record) / Math.Max(Weight(record), attention.GetValueOrDefault(record.baseRecord.artistId)));

	/// <summary>A week's copies a player record's remaining fans in one region would buy, for the trunk. The same
	/// response the store engine gives them, die-hards included, on a neutral commercial fit.</summary>
	internal static double TrunkWeeklyIntent(RecordRuntimeData record, FanReleaseRegion cohort, double population, int age) {
		double remaining = cohort.initial.Sum(pair => Math.Max(0, pair.Value - cohort.purchased.GetValueOrDefault(pair.Key)));
		if (remaining <= 0 || TrialRate <= 0 || record.fanAudience.soundContinuity <= 0) return 0;
		var scratch = new FanReleaseRegion { initial = new() { [""] = remaining } };
		return FanAttachment.Demand(scratch, 0f, population, record.GetQuality(), 1, record.fanAudience.soundContinuity,
			TrialRate, AttentionShare(record), age);
	}
	/// <summary>Fans served out of the trunk: taken from the cohort now, counted as returning at the week's settlement.</summary>
	internal static void TrunkBought(FanReleaseRegion cohort, double copies) {
		var left = cohort.initial.ToDictionary(pair => pair.Key, pair => Math.Max(0, pair.Value - cohort.purchased.GetValueOrDefault(pair.Key)));
		double total = left.Values.Sum();
		if (total <= 0 || copies <= 0) return;
		double taken = Math.Min(total, copies);
		foreach (var pair in left)
			if (pair.Value > 0) cohort.purchased[pair.Key] = cohort.purchased.GetValueOrDefault(pair.Key) + taken * pair.Value / total;
		cohort.trunkFans += taken;
	}

	/// <summary>A player single's followers and returning buyers overlap, so the title gets the larger of the two, not
	/// their sum: this is the follower intent left after this week's fan demand. AI records pass through.</summary>
	internal static float FollowerIntentBeyondFans(RecordRuntimeData record, string regionId, float intent) =>
		intent > 0f && PlayerActs && record.baseRecord.isPlayerOwned
			&& MediaAtmosphereService.FollowerLaunchOf(record.baseRecord.recordId)?.FansApart != true
			&& record.fanAudience?.regions.TryGetValue(regionId, out var own) == true
			? (float)Math.Max(0, intent - (own.fanRaw + own.priorityRaw)) : intent;

	internal static float Blend(FanReleaseRegion cohort, float originalRaw, double population, double quality,
		double awareness, double coldFit, double attentionShare, int age) {
		cohort.pending.Clear(); cohort.fanRaw = cohort.clearedFans = 0;
		double initial = 0;
		foreach (double v in cohort.initial.Values) initial += v;
		double excluded = Math.Clamp(initial / Math.Max(1, population), 0, 1);
		cohort.anonymousRaw = originalRaw * (1 - excluded);
		// Fans are more willing to audition a disappointing record, not guaranteed to buy it.
		double response = .5 + .5 * Math.Clamp(coldFit, 0, 1);
		double probability = TrialRate * Math.Pow(Math.Clamp(quality, 0, 1), 1.5) * response
			* Math.Clamp(awareness + .35, 0, 1) * attentionShare * Math.Pow(.5, age / 8d);
		foreach (var pair in cohort.initial) {
			double remaining = Math.Max(0, pair.Value - cohort.purchased.GetValueOrDefault(pair.Key));
			double demand = remaining * Math.Clamp(probability, 0, 1);
			cohort.pending[pair.Key] = demand; cohort.fanRaw += demand;
		}
		return (float)(cohort.anonymousRaw + cohort.fanRaw);
	}
	internal static double SettleCohort(FanReleaseRegion cohort, double cleared) {
		double total = cohort.anonymousRaw + cohort.fanRaw;
		double fans = total > 0 ? Math.Min(cleared, cleared * cohort.fanRaw / total) : 0;
		cohort.clearedFans = 0;
		if (cohort.fanRaw > 0) foreach (var pair in cohort.pending) {
			double remaining = Math.Max(0, cohort.initial[pair.Key] - cohort.purchased.GetValueOrDefault(pair.Key));
			double n = Math.Min(remaining, fans * pair.Value / cohort.fanRaw);
			cohort.purchased[pair.Key] = cohort.purchased.GetValueOrDefault(pair.Key) + n;
			cohort.clearedFans += n;
		}
		return cohort.clearedFans;
	}
	public static void SettleWeek(IEnumerable<RecordRuntimeData> records, IEnumerable<MarketRegion> regions, int week, int year) {
		if (!Enabled) return;
		var markets = settleMarkets; markets.Clear();
		foreach (var r in regions) markets[r.regionId] = r;
		var gains = settleGainsMap; gains.Clear();
		var touched = settleTouched; touched.Clear();
		foreach (var record in records) {
			if (!Single(record)) continue;
			var artist = ArtistManager.Instance?.GetArtist(record.baseRecord.artistId);
			if (artist == null || Skips(artist.isPlayerOwned) || artist.fanbase?.lastSettlementWeek == week) continue;
			var audience = Ensure(artist, regions, week, year);
			touched.Add(artist);
			double q = Math.Clamp(record.GetQuality(), 0, 1);
			foreach (var pair in record.regionalData) {
				if (!markets.TryGetValue(pair.Key, out var region)) continue;
				double stores = Math.Max(0, LocalPromotion.Units(pair.Value, LocalPromotion.FeedbackGroup.Audience));
				// A trunk sale is a sale: the player's counter copies earn buyers like the store engine's.
				double trunk = record.baseRecord.isPlayerOwned
					? PlayerDesk.Instance?.FanTrunkUnits(record.baseRecord.recordId, pair.Key, week) ?? 0 : 0;
				double cleared = stores + trunk;
				if (cleared <= 0 && !(FandomExperiment.Learn && record.weeksSinceRelease == 4)) continue;
				FanReleaseRegion cohort = null;
				record.fanAudience?.regions.TryGetValue(pair.Key, out cohort);
				double returning = 0;
				if (stores > 0 && cohort != null && record.weeksSinceRelease <= 26)
					returning = FanRung(record.baseRecord) && record.fanAudience.soundContinuity > 0
						? FanAttachment.Settle(cohort, Math.Max(0, pair.Value.attachmentActualUnits), pair.Value.attachmentPriorityUnits)
						: SettleCohort(cohort, stores);
				if (cohort != null && cohort.trunkFans > 0) {
					returning += Math.Min(trunk, cohort.trunkFans);
					cohort.trunkFans = 0;
				}
				if (FandomExperiment.Learn && record.weeksSinceRelease == 4 && cohort?.relationshipMix != null)
					FandomExperiment.Update(audience, pair.Key, week, record.fanAudience, cohort);
				if (cleared <= 0) continue;
				if (ActExpectations.Enabled && !record.baseRecord.isPlayerOwned) ActExpectations.Observe(artist, record.baseRecord.performance, pair.Key, week, returning);
				audience.returningPurchasesThisWeek += returning;
				double acquire = Math.Max(0, cleared - returning) * Recruitment * Math.Clamp((q - .4) / .4, 0, 1);
				double loss = returning * .25 * Math.Clamp((.6 - q) / .3, 0, 1);
				foreach (var route in Route(record.baseRecord.primaryGenre, region, year)) {
					var key = (artist, pair.Key, route.Key); var old = gains.GetValueOrDefault(key);
					double gain = acquire * route.Value;
					if (CellExposure.Relationships && gain > 0) {
						old.Female ??= new double[FanCohorts.Count];
						var w = record.weeksSinceRelease <= 26 ? cohort?.recruitmentWeights : null;
						for (int c = 0; c < old.Female.Length; c++) {
							double sum = w == null ? 0 : w[2*c] + w[2*c+1];
							old.Female[c] += gain * (sum > 0 ? w[2*c] / sum : .5);
						}
					}
					gains[key] = (old.Gain + gain, old.Loss + loss * route.Value, old.Female);
				}
			}
		}
		var claimWeights = settleClaimWeights; claimWeights.Clear();
		foreach (var pair in gains) {
			var key = pair.Key; var data = key.Artist.fanbase;
			if (!claimWeights.TryGetValue(key.Artist, out var weights))
				claimWeights[key.Artist] = weights = FameClaims.Tracks(key.Artist, data) ? FameClaims.Weights(key.Artist) : null;
			if (!data.regions.TryGetValue(key.Region, out var heads)) data.regions[key.Region] = heads = new();
			double before = heads.GetValueOrDefault(key.Segment);
			double cap = Capacity(markets[key.Region], year)[key.Segment];
			double kept = Math.Max(0, before - pair.Value.Loss);
			double gained = cap > 0 ? Math.Max(0, cap - kept) * (1 - Math.Exp(-pair.Value.Gain / cap)) : 0;
			double after = Math.Min(cap, kept + gained);
			var female = pair.Value.Female;
			if (female != null) for (int c = 0; c < female.Length; c++) female[c] /= pair.Value.Gain;
			SettleCell(data, key.Region, key.Segment, before, kept, gained, after, cap, year, key.Artist, weights, female);
			heads[key.Segment] = after;
			data.recruitedHeads += gained; data.newHeadsThisWeek += gained;
			data.departedHeads += before - kept + Math.Max(0, kept - cap);
		}
		foreach (var artist in touched) artist.fanbase.lastSettlementWeek = week;
	}
}
