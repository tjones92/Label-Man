using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>F3's opt-in single audience response. The die-hard share is a launch proxy until encounter writers exist.</summary>
public static class FanAttachment {
	public const string Switch = "--fan-attachment";
	public const string RungResponseSwitch = "--fan-attachment-rung-response";
	public const string DieHardSharePrefix = "--fan-attachment-die-hard-share=";
	public const string StrangerFamiliarityPrefix = "--fan-attachment-stranger-familiarity=";
	public const string StrangerSlopePrefix = "--fan-attachment-stranger-slope=";
	public const string StrangerHalfSaturationPrefix = "--fan-attachment-stranger-half-saturation=";
	public const string SmoothCohortCapSwitch = "--fan-attachment-smooth-cohort-cap";
	public const string CapConnectedFansSwitch = "--fan-attachment-cap-connected-fans";
	public const string RampConnectedFansSwitch = "--fan-attachment-ramp-connected-fans";
	public const string FollowupBalanceSwitch = "--followup-balance";
	internal const string PeakWeekSwitch = "--fan-attachment-peak-week";
	internal const string RegionalOrganicClockSwitch = "--fan-attachment-regional-organic-clock";
	public const string OrganicClockSwitch = "--fan-attachment-organic-clock";
	private const double DefaultDieHardShare = .20;
	private const double LikeTrialRate = .25;
	private const double LikeHalfLifeWeeks = 4;
	private static readonly double[] decayBy4 = BuildDecayBy4();
	private static readonly List<string> saturateKeyBuffer = new();
	private static double[] BuildDecayBy4() {
		var table = new double[27];
		for (int i = 0; i < table.Length; i++) table[i] = Math.Pow(.5, i / 4d);
		return table;
	}
	private static double DecayBy4(int ageMinus1) => ageMinus1 >= 0 && ageMinus1 < decayBy4.Length ? decayBy4[ageMinus1] : Math.Pow(.5, ageMinus1 / 4d);
	internal static double DieHardShare { get; private set; } = DefaultDieHardShare;
	private static double strangerFamiliarity, strangerSlope, strangerHalfSaturation;
	private static bool capConnectedFans, rampConnectedFans, smoothCohortCap;
	/// <summary>The player's acts are known, liked and remembered like rivals' (SimTools/OpeningHitAudit.md): their singles open to the people
	/// who already know or like the act, programmers who know the act will try the next one, listeners ring in for it, and airplay
	/// turns into local buyers. Needs the public reception those groups are built on. Off, an act's earlier hit
	/// brings its next player single only its committed fans.</summary>
	public const string PlayerActsSwitch = "--player-act-recognition";
	internal static bool PlayerActs { get; private set; }
	public static bool Enabled { get; private set; }
	internal static bool RungResponse { get; private set; }
	internal static bool MatchedAudit { get; private set; }
	internal static bool FollowupBalance { get; private set; }
	internal static bool OrganicClock { get; private set; }
	internal static bool PeakWeek { get; private set; }
	internal static bool RegionalOrganicClock { get; private set; }

	internal readonly record struct CohortRates(double KnowsPerHeadFactor, double ListenerLikeFactor,
		double ListenerLikeCapFactor, double RequestFanCommitment);

	public static void Configure(string[] args) {
		bool enabled = args.Contains(Switch);
		bool rungResponse = args.Contains(RungResponseSwitch);
		FollowupBalance = args.Contains(FollowupBalanceSwitch);
		if (FollowupBalance && !rungResponse)
			throw new ArgumentException(FollowupBalanceSwitch + " requires " + RungResponseSwitch + ".");
		PeakWeek = args.Contains(PeakWeekSwitch);
		RegionalOrganicClock = args.Contains(RegionalOrganicClockSwitch);
		if ((PeakWeek || RegionalOrganicClock) && !rungResponse)
			throw new ArgumentException("Peak-week demand and regional organic clocks require " + RungResponseSwitch + ".");
		OrganicClock = FollowupBalance || args.Contains(OrganicClockSwitch) || (RegionalOrganicClock && OrganicSalesClock.Enabled);
		if (args.Contains(OrganicClockSwitch) && (!rungResponse || !OrganicSalesClock.Enabled))
			throw new ArgumentException(OrganicClockSwitch + " requires " + RungResponseSwitch + " and " + OrganicSalesClock.Switch + ".");
		MatchedAudit = args.Contains("--fan-attachment-matched-audit");
		if (MatchedAudit && !rungResponse)
			throw new ArgumentException("The matched attachment audit requires " + RungResponseSwitch + ".");
		if (rungResponse && (!enabled || !NamedAppeal.Fans || SingleCommercialFit.HitShare >= 1f))
			throw new ArgumentException(RungResponseSwitch + " requires fan attachment, named fan fit and kinked commercial fit.");
		string familiarityArg = args.SingleOrDefault(arg => arg.StartsWith(StrangerFamiliarityPrefix, StringComparison.Ordinal));
		// The rung response gives familiar material the measured Option A hearing.
		// A zero width remains the original attachment control.
		double familiarity = rungResponse ? .90 : 0;
		if (familiarityArg != null && (!rungResponse ||
			!double.TryParse(familiarityArg[StrangerFamiliarityPrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out familiarity) ||
			!(familiarity >= 0 && familiarity <= 1.25)))
			throw new ArgumentException(StrangerFamiliarityPrefix + " requires rung response and a maximum threshold shift from 0 to 1.25.");
		string slopeArg = args.SingleOrDefault(arg => arg.StartsWith(StrangerSlopePrefix, StringComparison.Ordinal));
		double slope = FollowupBalance ? .45 * SingleCommercialFit.Sigma : 0;
		if (slopeArg != null && (familiarity <= 0 ||
			!double.TryParse(slopeArg[StrangerSlopePrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out slope) ||
			!(slope >= 0 && slope <= SingleCommercialFit.Sigma)))
			throw new ArgumentException(StrangerSlopePrefix + " requires Stranger familiarity and a slope between 0 and the public downside slope.");
		string halfSaturationArg = args.SingleOrDefault(arg => arg.StartsWith(StrangerHalfSaturationPrefix, StringComparison.Ordinal));
		double halfSaturation = FollowupBalance ? .30 : .10;
		if (halfSaturationArg != null && (familiarity <= 0 ||
			!double.TryParse(halfSaturationArg[StrangerHalfSaturationPrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out halfSaturation) ||
			!(halfSaturation > 0 && halfSaturation <= 1)))
			throw new ArgumentException(StrangerHalfSaturationPrefix + " requires Stranger familiarity and a recognition share in (0, 1].");
		bool capFans = args.Contains(CapConnectedFansSwitch);
		bool rampFans = args.Contains(RampConnectedFansSwitch);
		bool smoothCap = args.Contains(SmoothCohortCapSwitch) || FollowupBalance;
		if ((capFans || rampFans || smoothCap) && !rungResponse)
			throw new ArgumentException("Cohort caps and Fan ramps require " + RungResponseSwitch + ".");
		if (smoothCap && rampFans)
			throw new ArgumentException(SmoothCohortCapSwitch + " already reads ramped public demand.");
		var shares = args.Where(arg => arg.StartsWith(DieHardSharePrefix, StringComparison.Ordinal)).ToArray();
		double share = DefaultDieHardShare;
		if (shares.Length > 1) throw new ArgumentException("Name " + DieHardSharePrefix + " once.");
		if (shares.Length == 1) {
			if (!enabled) throw new ArgumentException(DieHardSharePrefix + " requires " + Switch + ".");
			if (!double.TryParse(shares[0][DieHardSharePrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out share)
				|| !double.IsFinite(share) || share < 0 || share > 1)
				throw new ArgumentException(DieHardSharePrefix + " requires a number from 0 to 1.");
		}
		if (enabled && (!ArtistFanbase.Enabled || ArtistFanbase.TrialRate <= 0 || !NamedAppeal.Draw || !GenreMarketV2.Enabled))
			throw new ArgumentException(Switch + " requires live genre demand, named appeal's draw and positive fanbase response.");
		PlayerActs = args.Contains(PlayerActsSwitch);
		if (PlayerActs && (!rungResponse || !SingleCommercialFit.PlayerRecords || !ArtistFanbase.PlayerActs))
			throw new ArgumentException(PlayerActsSwitch + " requires " + RungResponseSwitch + ", " + SingleCommercialFit.PlayerRecordsSwitch
				+ " and " + ArtistFanbase.PlayerSwitch + ".");
		Enabled = enabled;
		RungResponse = rungResponse;
		DieHardShare = share;
		strangerFamiliarity = familiarity;
		strangerSlope = slope;
		strangerHalfSaturation = halfSaturation;
		capConnectedFans = capFans;
		rampConnectedFans = rampFans;
		smoothCohortCap = smoothCap;
	}

	internal static bool Applies(Record record) => Enabled && record is { format: ReleaseFormat.Single } && (!record.isPlayerOwned || PlayerActs);

	internal static bool RungResponseApplies(Record record) => RungResponse && Applies(record);

	internal static double Continuity(SimulatedArtist artist, Record record, int year) {
		var act = GenreCatalog.MapLegacy(artist.primaryGenre, year);
		var primary = GenreCatalog.MapLegacy(record.primaryGenre, year);
		var second = GenreCatalog.MapLegacy(record.secondaryGenre, year);
		var actSecond = GenreCatalog.MapLegacy(artist.secondaryGenre, year);
		double identity = primary == act ? 1 : primary == actSecond || second == act ? .7 : .25;
		if (!ActGenreAnchor.Enabled || artist.hitHistory == null) return identity;
		var anchor = ActGenreAnchor.Read(artist, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, year);
		if (anchor.Genre == act) return identity;
		double match = primary == anchor.Genre ? 1 : second == anchor.Genre || primary == act ? .7 : .25;
		return identity + (match - identity) * anchor.Confidence;
	}

	internal static void Capture(FanReleaseAudience snapshot, SimulatedArtist artist, Record record, MarketRegion[] regions, int year) {
		snapshot.soundContinuity = Continuity(artist, record, year);
		snapshot.staggeredPriority = RungResponse;
		bool capture = FollowupRecognitionCapture.Enabled;
		var ledger = AudienceLedger.Read(artist, regions, year, captureRecognition: capture);
		if (CellExposure.DemographicResponse) snapshot.drawShifts = CellExposure.DrawShifts(artist, record, year);
		if (CellExposure.GenreVariance && CellExposure.LaunchSink != null) {
			snapshot.uniformShifts = (float[])snapshot.drawShifts.Clone();
			SingleCommercialFit.AddGroupTaste(record, snapshot.uniformShifts, uniform: true);
		}
		if (CellExposure.GroupDraws) SingleCommercialFit.AddGroupTaste(record, snapshot.drawShifts);
		if (CellExposure.Replay) snapshot.replay = new(artist, record, year);
		var launchRegions = capture ? new List<FollowupRecognitionCapture.Region>(regions.Length) : null;
		for (int r = 0; r < regions.Length; r++) {
			var audience = new FanReleaseRegion();
			if (ActExpectations.Enabled) audience.expectedContinuity = ActExpectations.Continuity(artist, record.performance,
				regions[r].regionId, snapshot.launchWeek, snapshot.soundContinuity);
			if (CellExposure.ActAffinity)
				audience.affinity = CellExposure.LaunchAffinity(artist, regions[r].regionId, snapshot.launchWeek, snapshot.soundContinuity, CellExposure.StrongAffinity);
			var cells = capture ? new List<FollowupRecognitionCapture.Cell>() : null;
			double knows = 0, reach = 0, likes = 0, fans = 0, fanTaste = 0;
			for (int s = 0; s < ledger.Segments.Length; s++) {
				double heads = 0;
				for (int c = 0; c < FanCohorts.Count; c++) {
					heads += ledger.Rung[r, s, c, AudienceLedger.Fan];
					if (RungResponse) likes += ledger.Rung[r, s, c, AudienceLedger.Likes] - ledger.Rung[r, s, c, AudienceLedger.Fan];
					knows += ledger.Rung[r, s, c, AudienceLedger.Knows];
					reach += ledger.Reach[r, s, c];
					if (capture && ledger.Reach[r, s, c] > 0)
						cells.Add(new(ledger.Reach[r, s, c], ledger.Rung[r, s, c, AudienceLedger.Likes]));
				}
				if (heads <= 0) continue;
				string segment = ledger.Segments[s];
				audience.initial[segment] = heads;
				if (RungResponse) {
					fans += heads;
					fanTaste += heads * NamedAppeal.FanFit(record.primaryGenre, record.secondaryGenre, segment, year);
				}
			}
			if (RungResponse) {
				audience.likeHeads = likes;
				audience.knowsOnlyHeads = Math.Max(0, knows - likes - fans);
				audience.fanTaste = fans > 0 ? fanTaste / fans * snapshot.soundContinuity : 0;
			}
			audience.knowsShare = reach > 0 ? (float)Math.Clamp(knows / reach, 0, 1) : 0;
			if (NameRecognitionFloor.Enabled && RungResponse)
				audience.nameFloor = NameRecognitionFloor.LaunchFloor(artist, record.recordId, regions[r].regionId,
					snapshot.soundContinuity, audience.knowsShare);
			if (CellExposure.TrackHeard && RungResponse) audience.cellCurrency = CellExposure.LaunchCurrency(artist, regions[r], year, ledger, r);
			if (capture) launchRegions.Add(new(regions[r].regionId, ledger.RecognitionShape[r], audience.knowsShare, cells));
			if (snapshot.drawShifts != null) audience.buyerMix = CellExposure.BuyerMix(regions[r], year, ledger, r);
			if (CellExposure.Relationships && audience.buyerMix != null)
				audience.relationshipMix = CellExposure.RelationshipsAtLaunch(artist, regions[r], year, ledger, r, audience.buyerMix);
			if (FandomExperiment.Enabled)
				FandomExperiment.Capture(artist, regions[r].regionId, snapshot, audience, reach, knows);
			if (knows > 0 || audience.initial.Count > 0 || audience.buyerMix != null) snapshot.regions[regions[r].regionId] = audience;
		}
		if (capture) FollowupRecognitionCapture.WriteLaunch(artist, record, ledger, launchRegions);
		CellExposure.NoteLaunch(artist, record, regions, year);
		if (NameRecognitionFloor.Enabled && RungResponse) NameRecognitionFloor.NoteLaunch();
	}

	internal static float BroadResponse(RecordRuntimeData record, MarketRegion region, AILabel label,
		out float likeCommitment, out float fanResponse, out float fanCommitment, out double? connectedLikeShare,
		out (double? CapHeads, bool ApplyRamp) connectedFans, out float listenerFit, out CohortRates rates) {
		likeCommitment = fanResponse = fanCommitment = 0f;
		connectedLikeShare = null;
		connectedFans = default;
		listenerFit = 1f;
		rates = default;
		if (!RungResponseApplies(record.baseRecord) || record.weeksSinceRelease is < 1 or > 26
			|| record.fanAudience?.regions.TryGetValue(region.regionId, out var cohort) != true
			|| cohort.likeHeads is not double likes) {
			if (FameGatekeepers.ContactRequestResponse)
				listenerFit = SingleCommercialFit.ListenerFit(record, region.regionId, label);
			return SingleCommercialFit.Multiplier(record, region.regionId, label);
		}

		double population = Math.Max(1, region.GetRecordBuyingPopulation());
		double initialSum = 0;
		foreach (double v in cohort.initial.Values) initialSum += v;
		double fanShare = Math.Clamp(initialSum / population, 0, 1);
		double likeShare = Math.Clamp(likes / population, 0, 1 - fanShare);
		double remainingLikes = Math.Clamp((likes - cohort.likePurchased) / population, 0, likeShare);
		double broadShare = 1 - fanShare - likeShare;
		double knowsShare = Math.Clamp(cohort.knowsOnlyHeads.GetValueOrDefault() / population, 0, broadShare);
		double strangerShare = broadShare - knowsShare;
		double listenerKnowsShare = FameGatekeepers.ContactFullKnows ? 1 - strangerShare : knowsShare;
		var response = SingleCommercialFit.AudienceResponse(record, region.regionId, label, record.fanAudience.soundContinuity,
			cohort.fanTaste, knowsShare > 0, remainingLikes > 0, fanShare > 0, cohort.knowsShare, strangerFamiliarity, strangerSlope,
			strangerHalfSaturation, cohort.nameFloor, cohort.cellCurrency,
			replayShares: (strangerShare, knowsShare, listenerKnowsShare), regionPopulation: population);
		likeCommitment = response.LikeCommitment;
		fanResponse = response.Fans;
		fanCommitment = response.FanCommitment;
		float broad = (float)(strangerShare * response.Stranger + knowsShare * response.Knows);
		if (FameMonotonicityProbe.Enabled && knowsShare > 0)
			FameMonotonicityProbe.Observe(record, region.regionId, label, record.fanAudience.soundContinuity, cohort, broadShare, knowsShare, broad,
				strangerFamiliarity, strangerSlope, strangerHalfSaturation);
		listenerFit = (float)(strangerShare * response.ListenerStranger + listenerKnowsShare * response.ListenerKnows);
		if (PeakWeek) {
			rates = rates with { KnowsPerHeadFactor = response.Knows / population };
		}
		if (FameGatekeepers.CleanRequests) {
			rates = rates with {
				ListenerLikeFactor = remainingLikes * response.ListenerKnows,
				ListenerLikeCapFactor = remainingLikes * response.ListenerPublicCap,
				RequestFanCommitment = response.RequestFanCommitment
			};
		}
		if (smoothCohortCap || (PeakWeek && response.PublicConnected)) {
			// Scale the existing demand by the ratio of public-cap fit to the
			// combined Stranger/Knows fit. This carries the area's retail ramp.
			connectedLikeShare = broad > 0 ? remainingLikes * response.PublicCap / broad : 0;
			connectedFans = (response.PublicCap > 0 ? population * broad / response.PublicCap : 0, FollowupBalance || rampConnectedFans);
		} else if (response.PublicConnected) {
			connectedLikeShare = broadShare > 0 ? remainingLikes / broadShare : 0;
			connectedFans = (capConnectedFans ? broadShare * population : null, rampConnectedFans);
		}
		if (MatchedAudit) {
			double divisor = broad > 0 ? broad : 1;
			cohort.coldLikeShare = remainingLikes * response.Stranger / divisor;
			cohort.floorStrangerShare = strangerShare * response.FloorExtra / divisor;
			cohort.floorLikeShare = remainingLikes * (response.Stranger + response.FloorExtra) / divisor;
		}
		return broad;
	}

	internal static float Noticing(RecordRuntimeData record, string regionId, float awareness) {
		if (record.fanAudience?.soundContinuity > 0 && record.weeksSinceRelease is >= 1 and <= 8
			&& record.fanAudience.regions.TryGetValue(regionId, out var audience)) {
			float ageWeight = (9 - record.weeksSinceRelease) / 8f;
			return awareness + (1f - Math.Clamp(awareness, 0f, 1f)) * audience.knowsShare * .18f * ageWeight;
		}
		return awareness;
	}

	internal static float Demand(FanReleaseRegion cohort, float raw, double population, double quality, double fanResponse,
		double continuity, double trialRate, double attention, int age, bool rungResponse = false,
		double likeCommitment = 0, double contactAwareShare = 0, double likeAttention = 1,
		bool staggeredPriority = false, double fanCommitment = 0, double releaseRamp = 1, double? connectedLikeShare = null,
		(double? CapHeads, bool ApplyRamp) connectedFans = default, CohortRates rates = default, double fitNeutralRaw = 0) {
		cohort.pending.Clear();
		cohort.priorityPending.Clear();
		cohort.fanRaw = cohort.priorityRaw = cohort.clearedFans = cohort.priorityCleared = 0;
		cohort.likeRaw = 0;
		cohort.listenerLikeRaw = 0;
		double knowsPerHead = Math.Clamp(fitNeutralRaw * rates.KnowsPerHeadFactor, 0d, 1d);
		double qualityPow = Math.Pow(Math.Clamp(quality, 0, 1), 1.5);
		if (rungResponse) {
			double remainingLikes = Math.Max(0, cohort.likeHeads.GetValueOrDefault() - cohort.likePurchased);
			cohort.likeRaw = LikeDemand(remainingLikes, contactAwareShare, qualityPow, likeCommitment, continuity, trialRate,
				likeAttention, age, releaseRamp);
			if (FameGatekeepers.CleanRequests) {
				double listenerFloor = fitNeutralRaw * rates.ListenerLikeFactor;
				double listenerCap = fitNeutralRaw * rates.ListenerLikeCapFactor;
				cohort.listenerLikeRaw = Math.Min(remainingLikes, Math.Min(Math.Max(cohort.likeRaw, listenerFloor), listenerCap));
			}
			if (connectedLikeShare is double share) cohort.likeRaw = Math.Min(cohort.likeRaw, raw * share);
			if (PeakWeek) cohort.likeRaw = Math.Max(cohort.likeRaw, remainingLikes * knowsPerHead);
			if (MatchedAudit) {
				cohort.coldLikeRaw = Math.Min(raw * cohort.coldLikeShare, remainingLikes);
				cohort.floorStrangerRaw = raw * cohort.floorStrangerShare;
				cohort.floorColdLikeRaw = Math.Min(raw * cohort.floorLikeShare, remainingLikes);
			}
		}
		double initialTotal = 0;
		if (!rungResponse || (staggeredPriority && FandomExperiment.Rush && cohort.committedShare > 0 && FandomExperiment.Wave))
			foreach (double v in cohort.initial.Values) initialTotal += v;
		cohort.anonymousRaw = rungResponse ? raw
			: raw * (1 - Math.Clamp(initialTotal / Math.Max(1, population), 0, 1));
		// Seeking starts with the release. Continuity raises response odds to familiar sounds.
		double odds = Math.Max(0, fanResponse) * (.5 + 1.5 * continuity);
		double probability = age is >= 1 and <= 26
			? trialRate * qualityPow * odds / (1 + odds)
				* (.5 + .5 * continuity) * attention * DecayBy4(age - 1)
			: 0;
		if (rungResponse) {
			if (connectedFans.ApplyRamp || PeakWeek) probability *= releaseRamp;
			if (connectedFans.CapHeads is double broadHeads)
				probability = Math.Min(probability, broadHeads > 0 ? raw / broadHeads : 0);
			if (PeakWeek) probability = Math.Clamp(Math.Max(probability, knowsPerHead), 0d, 1d);
		}
		double scheduledShare = staggeredPriority ? age switch {
			1 => .45,
			2 => .35 * fanCommitment,
			3 => .20 * fanCommitment,
			_ => 0
		} : age == 1 ? 1 : 0;
		if (staggeredPriority && FandomExperiment.Purchases && cohort.committedShare > 0)
			scheduledShare += cohort.committedShare * (age switch { 1 => -.36, 4 or 5 or 6 => .12, _ => 0 });
		double rush = 0;
		if (staggeredPriority && FandomExperiment.Rush && cohort.committedShare > 0)
			rush = FandomExperiment.Wave
				? FandomExperiment.WaveShare(age, FandomExperiment.Circle ? cohort.circleShare : .80 * cohort.committedShare,
					FandomExperiment.RegularResponse(fanCommitment, FandomExperiment.ResilientCircle), continuity, likeAttention,
					contactAwareShare, cohort.rushPurchased, initialTotal, FandomExperiment.AdvanceWave)
				: FandomExperiment.RushShare(age, cohort.committedShare, fanCommitment, continuity, likeAttention);
		cohort.rushPending = 0;
		foreach (var pair in cohort.initial) {
			double remaining = Math.Max(0, pair.Value - cohort.purchased.GetValueOrDefault(pair.Key));
			if (scheduledShare > 0) {
				double dieHards = Math.Min(remaining, (staggeredPriority ? pair.Value : remaining) * DieHardShare * scheduledShare);
				double priority = dieHards * (.5 + .5 * continuity) / 3;
				cohort.priorityPending[pair.Key] = priority;
				cohort.priorityRaw += priority;
				remaining -= PeakWeek && rungResponse ? priority : dieHards;
			}
			if (rush > 0 && remaining > 0) {
				double extra = Math.Min(remaining, pair.Value * rush);
				cohort.priorityPending[pair.Key] = cohort.priorityPending.GetValueOrDefault(pair.Key) + extra;
				cohort.priorityRaw += extra;
				cohort.rushPending += extra;
				remaining -= extra;
			}
			double demand = remaining * probability;
			cohort.pending[pair.Key] = demand;
			cohort.fanRaw += demand;
		}
		return (float)(cohort.anonymousRaw + cohort.likeRaw + cohort.fanRaw + cohort.priorityRaw);
	}

	private static double LikeDemand(double remaining, double contactAwareShare, double qualityPow, double commitment,
		double continuity, double fanTrialRate, double attention, int age, double releaseRamp) {
		if (age is < 1 or > 26) return 0;
		double reached = remaining * Math.Clamp(contactAwareShare, 0, 1);
		double continuityWeight = .5 + .5 * continuity;
		double probability = Math.Min(LikeTrialRate, fanTrialRate) * qualityPow
			* commitment * continuityWeight * attention * releaseRamp * DecayBy4(age - 1);
		return Math.Min(remaining, reached * probability);
	}

	internal static double AnonymousOwnerOverlap { get; set; }

	// Fresh Circle audit only. Estimate anonymous owners from settled units so
	// lost orders never consume heads. Keep the existing soft exhaustion factor.
	internal static double BoundAnonymous(FanReleaseRegion cohort, double aware, int sold, double overlap = 1) {
		double purchasedSum = 0;
		foreach (double v in cohort.purchased.Values) purchasedSum += v;
		double owners = Math.Max(0, sold - purchasedSum - cohort.likePurchased);
		// Only owners still in the current aware audience reduce its available heads.
		double remaining = Math.Max(0, aware - owners * overlap);
		cohort.anonymousRaw = aware > 0 ? Math.Min(remaining, cohort.anonymousRaw * (remaining / aware)) : 0;
		return remaining;
	}

	internal static double Settle(FanReleaseRegion cohort, double cleared, int priority) {
		cohort.priorityCleared = priority;
		double residual = Math.Max(0, cleared - priority);
		double total = cohort.anonymousRaw + cohort.likeRaw + cohort.fanRaw;
		double ordinaryFraction = total > 0 ? Math.Min(1, residual / total) : 0;
		double priorityFraction = cohort.priorityRaw > 0 ? priority / cohort.priorityRaw : 0;
		cohort.rushPurchased += cohort.rushPending * priorityFraction;
		if (cohort.likeRaw > 0 && cohort.likeHeads is double likes)
			cohort.likePurchased = Math.Min(likes, cohort.likePurchased + cohort.likeRaw * ordinaryFraction);
		cohort.clearedFans = 0;
		foreach (var pair in cohort.pending) {
			double bought = cohort.purchased.GetValueOrDefault(pair.Key);
			double units = Math.Min(Math.Max(0, cohort.initial[pair.Key] - bought),
				pair.Value * ordinaryFraction + cohort.priorityPending.GetValueOrDefault(pair.Key) * priorityFraction);
			cohort.purchased[pair.Key] = bought + units;
			cohort.clearedFans += units;
		}
		return cohort.clearedFans;
	}

	internal static float SettledAttachmentUnits(FanReleaseRegion cohort, int cleared, int priority) {
		double total = cohort.anonymousRaw + cohort.likeRaw + cohort.fanRaw;
		double ordinaryFraction = total > 0 ? Math.Clamp((cleared - priority) / total, 0d, 1d) : 0d;
		return priority + (float)((cohort.likeRaw + cohort.fanRaw) * ordinaryFraction);
	}

	internal static float Saturate(FanReleaseRegion cohort, float multiplier) {
		cohort.anonymousRaw *= multiplier;
		cohort.likeRaw *= multiplier;
		cohort.listenerLikeRaw *= multiplier;
		cohort.fanRaw *= multiplier;
		cohort.priorityRaw *= multiplier;
		cohort.rushPending *= multiplier;
		saturateKeyBuffer.Clear();
		foreach (string segment in cohort.pending.Keys) saturateKeyBuffer.Add(segment);
		for (int i = 0; i < saturateKeyBuffer.Count; i++) cohort.pending[saturateKeyBuffer[i]] *= multiplier;
		saturateKeyBuffer.Clear();
		foreach (string segment in cohort.priorityPending.Keys) saturateKeyBuffer.Add(segment);
		for (int i = 0; i < saturateKeyBuffer.Count; i++) cohort.priorityPending[saturateKeyBuffer[i]] *= multiplier;
		cohort.coldLikeRaw *= multiplier;
		cohort.floorStrangerRaw *= multiplier;
		cohort.floorColdLikeRaw *= multiplier;
		return (float)(cohort.anonymousRaw + cohort.likeRaw + cohort.fanRaw + cohort.priorityRaw);
	}
}
