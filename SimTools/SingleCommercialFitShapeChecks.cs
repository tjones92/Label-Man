using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>--single-commercial-fit-shape-check: the act-record kink and the upside cap (MajorShareRootCauseHandoff.md).
/// Off, both are exact identities and capture nothing. The act record is the recency of the act's last Top 40, captured once
/// at launch on a live AI single only and saved; a recent hit moves the kink so more draws connect. The cap bounds the lift
/// above the kink, and its normalizer keeps the reference launch at mean one. Nothing draws from the global stream.</summary>
public static class SingleCommercialFitShapeChecks {
	public static void Run() {
		int checks = 0;
		void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("Commercial fit shape: " + why); checks++; }
		double[] buzz = { 100, 1, 3, 0 };
		CellExposure.MatchBuzzWeights(buzz, 2);
		Check(buzz.SequenceEqual(new[] { 2d, .5, 1.5, 0 }), "cap before sharing residual buzz in taste order");
		CellExposure.MatchBuzzWeights(buzz, 1);
		Check(buzz.All(w => w == 1), "a cap at baseline leaves only plain talk");
		double[] silent = { 0, 0, 0 };
		CellExposure.MatchBuzzWeights(silent, 3);
		Check(silent.All(w => w == 1), "zero response has a neutral fallback");
		var songExposure = new SameSongRadioExposure();
		var rep = new PlaylistMeeting.Candidate { PickScore = 1, ReleaseAge = 4 };
		var reports = new PromotionVisits.Report[] {
			new(1,"a",10,100,0,true),new(2,"a",20,100,0,true),new(3,"a",30,100,0,true)
		};
		double Margin(PromotionVisits.Report last) => PromotionVisits.Increment(new[] { reports[0],reports[1],last },4,"a");
		Check(Near(Margin(reports[2]),1.6), "stocked growth can earn a visit");
		Check(Margin(reports[2] with { Stock=80 }) == 0 && Margin(reports[2] with { Inbound=5 }) == 0,
			"no headroom or outstanding supply defers a visit");
		Check(Margin(reports[2] with { Week=2 }) == 0 && Margin(reports[2] with { Label="b" }) == 0 &&
			Margin(reports[2] with { Ready=false }) == 0 && Margin(reports[2] with { Sold=20 }) == 0,
			"require consecutive covered reports for one owner with rising sales");
		var visitOptions = new (string StationId, float Fit, bool Recent, float Reach)[] {
			("r-stn-02", 0.5f, true, 0.1f),
			("r-stn-00", 1.0f, true, 0.2f),
			("r-stn-01", 1.0f, true, 0.1f),
			("r-stn-03", 1.0f, false, 0.4f),
		};
		var visitReversed = visitOptions.Reverse().ToArray();
		Check(PromotionVisits.ParseTargeting("alpha") == PromotionVisits.TargetingMode.Alpha &&
			PromotionVisits.ParseTargeting("tie") == PromotionVisits.TargetingMode.Tie &&
			PromotionVisits.ParseTargeting("recent") == PromotionVisits.TargetingMode.Recent &&
			PromotionVisits.ParseTargeting("fit-reach") == PromotionVisits.TargetingMode.FitReach,
			"parse all visit targeting modes");
		Check(PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.Alpha, 0.99f) == "r-stn-00" &&
			PromotionVisits.SelectTarget(visitReversed, PromotionVisits.TargetingMode.Alpha, 0.99f) == "r-stn-00",
			"alpha keeps alphabetical tie break regardless of draw or order");
		Check(PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.Tie, 0.1f) == "r-stn-00" &&
			PromotionVisits.SelectTarget(visitReversed, PromotionVisits.TargetingMode.Tie, 0.9f) == "r-stn-01",
			"tie selects across exact top fit recent ties only");
		Check(PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.Recent, 0.1f) == "r-stn-00" &&
			PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.Recent, 0.5f) == "r-stn-01" &&
			PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.Recent, 0.9f) == "r-stn-02",
			"recent selects uniformly across recent compatible stations");
		Check(PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.FitReach, 0.1f) == "r-stn-00" &&
			PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.FitReach, 0.6f) == "r-stn-01" &&
			PromotionVisits.SelectTarget(visitOptions, PromotionVisits.TargetingMode.FitReach, 0.9f) == "r-stn-02",
			"fit-reach weights recent compatible stations by fit times reach");
		Check(PromotionVisits.SelectTarget(new[] { ("a", 0.5f, false, 0f), ("b", 0.5f, false, 0f) },
			PromotionVisits.TargetingMode.FitReach, 0.9f) == "b",
			"fit-reach falls back to uniform when weights are zero");
		Check(PromotionVisits.SelectTarget(Array.Empty<(string, float, bool, float)>(), PromotionVisits.TargetingMode.Recent, 0.5f) == null,
			"empty option set returns null");
		bool badTargeting = false;
		try { PromotionVisits.ParseTargeting("bogus"); } catch (ArgumentException) { badTargeting = true; }
		Check(badTargeting, "reject unknown visit targeting mode");
		Check(StationRegionalSupport.ParseStandingMode("exp") == StationRegionalSupport.StandingMode.Exp &&
			StationRegionalSupport.ParseStandingMode("power") == StationRegionalSupport.StandingMode.Power &&
			StationRegionalSupport.ParseStandingMode("volume-sqrt") == StationRegionalSupport.StandingMode.VolumeSqrt,
			"parse all standing modes");
		Check(Near(StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.Exp, 100f, 500f, 10000, 0f, 25f, 0, 0.02f, 1f), 0.02f) &&
			Near(StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.Exp, 51f, 500f, 10000, 0f, 50f, 0, 0.02f, 1f), Math.Exp(-1d)),
			"exp standing preserves floor and scale");
		Check(Near(StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.Power, 100f, 500f, 10000, 0f, 25f, 0, 0.02f, 1f), 0.10f) &&
			StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.Power, 100f, 500f, 10000, 0f, 25f, 0, 0.02f, 1f) >
			StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.Power, 500f, 25f, 10000, 0f, 25f, 0, 0.02f, 1f),
			"power standing removes rank-99 cliff and separates 100 from 500");
		Check(Near(StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.VolumeSqrt, 999f, 2500f, 10000, 0f, 25f, 0, 0.02f, 1f), 0.50f) &&
			Near(StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.VolumeSqrt, 1f, 0f, 10000, 0f, 25f, 0, 0.02f, 1f), 0.02f) &&
			Near(StationRegionalSupport.ComputeStanding(StationRegionalSupport.StandingMode.VolumeSqrt, 1f, 500f, 0, 0f, 25f, 0, 0.02f, 1f), 0.02f),
			"volume-sqrt scales by square root of local share and respects floor");
		bool badStanding = false;
		try { StationRegionalSupport.ParseStandingMode("bogus"); } catch (ArgumentException) { badStanding = true; }
		Check(badStanding, "reject unknown standing mode");
		Check(Near(StationPicks.EarNoiseScale(0.5f), 1.0) &&
			StationPicks.EarNoiseScale(0.85f) < StationPicks.EarNoiseScale(0.5f) &&
			StationPicks.EarNoiseScale(0.30f) > StationPicks.EarNoiseScale(0.5f),
			"ear taste noise scale rewards tastemakers and penalizes hustlers around 0.5");
		Check(Near(StationPicks.EarCarryMultiplier(0d, 1, 1f), 1.0) &&
			StationPicks.EarCarryMultiplier(1d, 0, 1f) == 2f &&
			StationPicks.EarCarryMultiplier(-1d, 0, 1f) == 0.5f &&
			StationPicks.EarCarryMultiplier(1d, 4, 1f) < 2f &&
			StationPicks.EarCarryMultiplier(1d, 4, 1f) > 1.3f &&
			Near(StationPicks.EarCarryMultiplier(1d, 0, 0f), 1.0),
			"ear carry bounds, decays toward 1.0, and scales with autonomy");
		var testDj = new Deejay { djId = "eastcoast-stn-00-dj" };
		StationNetwork.PopulateDjGenreAffinity(testDj, 5101UL);
		var firstAff = new Dictionary<Genre, float>(testDj.genreAffinity);
		StationNetwork.PopulateDjGenreAffinity(testDj, 5101UL);
		Check(firstAff.Count > 10 &&
			firstAff.Values.All(v => v >= 0.70f && v <= 1.35f) &&
			firstAff.Values.Any(v => v > 1.15f) &&
			firstAff.Values.Any(v => v < 0.85f) &&
			firstAff.All(kv => testDj.genreAffinity.TryGetValue(kv.Key, out float v) && v == kv.Value),
			"dj genre affinity is deterministic, bounded, and spans soft-spot and blind-spot thresholds");
		Check(ChartAuditRunner.RepReason(rep) == "audition", "an unused bid can enter a rep audition");
		rep.Rejection = "format";
		Check(ChartAuditRunner.RepReason(rep) == "format", "a rep cannot override format");
		rep.Rejection = null;
		rep.TrialStart = 1;
		Check(ChartAuditRunner.RepReason(rep) == "previous-play", "no repeat trial");
		rep.TrialStart = -1;
		rep.PickScore = 0;
		Check(ChartAuditRunner.RepReason(rep) == "no-bid", "a rep cannot supply a bid");
		float CoverScore(SameSongRadioExposure exposure) => exposure.AddMultiplier("east", StationFormat.Top40, "song", "cover", .8f);
		Check(CoverScore(songExposure) == 1f, "same-song radio is neutral before any spins");
		var originalSpin = new SameSongRadioExposure.Version("east", StationFormat.Top40, "song", "original", 1f);
		songExposure.Settle(1, new[] { originalSpin });
		float firstPenalty = CoverScore(songExposure);
		Check(firstPenalty < 1f && firstPenalty > .2f, "recent local spins penalize a competing version");
		Check(songExposure.AddMultiplier("east", StationFormat.Top40, "song", "original", .8f) == 1f, "a version does not penalize itself");
		Check(songExposure.AddMultiplier("west", StationFormat.Top40, "song", "cover", .8f) == 1f
			&& songExposure.AddMultiplier("east", StationFormat.RnB, "song", "cover", .8f) == 1f, "other regions and formats have independent exposure");
		songExposure.Settle(1, new[] { originalSpin });
		Check(CoverScore(songExposure) == firstPenalty, "repeated settlement does not double count spins");
		var replay = new SameSongRadioExposure();
		var savedSpins = JsonSerializer.Serialize(songExposure.Capture());
		replay.Restore(1, JsonSerializer.Deserialize<List<SameSongRadioExposure.Version>>(savedSpins));
		Check(CoverScore(replay) == firstPenalty, "saved exposure retains the penalty");
		replay.Settle(2, Array.Empty<SameSongRadioExposure.Version>());
		Check(CoverScore(replay) > firstPenalty && CoverScore(replay) < 1f, "exposure fades after airplay stops");
		replay.Settle(50, Array.Empty<SameSongRadioExposure.Version>());
		Check(CoverScore(replay) == 1f && replay.Capture().Count == 0, "stale exposure expires");
		Check(CompetitorManager.CoverProfitAfterExposure(20f, 100f, 0f) == 20f, "unexposed cover retains its forecast");
		Check(CompetitorManager.CoverProfitAfterExposure(20f, 100f, .25f) == -5f, "cover exposure discounts contribution while costs stay booked");
		Check(CompetitorManager.CoverProfitAfterExposure(60f, 100f, .25f) == 35f, "a profitable cover can still commission a single");
		var purchases = new SongPurchaseSaturation();
		float DemandFactor(SongPurchaseSaturation history, Genre genre = Genre.DooWop, string region = "east", string record = "cover") =>
			history.Multiplier(region, "song", record, genre, 100000f, .45f);
		Check(DemandFactor(purchases) == 1f, "no prior sales means full demand");
		var sales = new[] { new SongPurchaseSaturation.Version("east", "song", "original", Genre.DooWop, 1, 20000d) };
		purchases.Settle(1, sales);
		Check(Math.Abs(DemandFactor(purchases) - .55f) < .0001f, "a prior version discounts local demand to the configured cap");
		Check(DemandFactor(purchases, region: "west") == 1f && DemandFactor(purchases, record: "original") == 1f, "a record and an unserved region stay independent");
		Check(DemandFactor(purchases, Genre.Country) > DemandFactor(purchases), "a different genre family discounts less");
		purchases.Settle(1, sales);
		var resumedPurchases = new SongPurchaseSaturation();
		resumedPurchases.Restore(JsonSerializer.Deserialize<SongPurchaseSaturation.Snapshot>(JsonSerializer.Serialize(purchases.Capture())));
		resumedPurchases.Settle(27, Array.Empty<SongPurchaseSaturation.Version>());
		Check(Math.Abs(DemandFactor(resumedPurchases) - .775f) < .0001f, "saved exposure halves over 26 weeks and duplicate settlements are ignored");
		resumedPurchases.Settle(105, Array.Empty<SongPurchaseSaturation.Version>());
		Check(DemandFactor(resumedPurchases) == 1f && resumedPurchases.Capture().Versions.Count == 0, "expired versions are pruned");
		bool Near(double a, double b, double tol = 1e-6) => Math.Abs(a - b) < tol;
		double Rush(int age, double regulars = .25, double response = 1, double attention = 1) =>
			FandomExperiment.RushShare(age, regulars, response, 1, attention);
		Check(Rush(1) == 0 && Rush(7) == 0 && Rush(2, 0) == 0 && Rush(2, response: 0) == 0,
			"extra purchases require an active window, a following and a receptive audience");
		Check(Near(Rush(2), .1) && Near(Rush(3), Rush(2, attention: .5))
			&& Near(Enumerable.Range(1, 7).Sum(age => Rush(age)), .19375),
			"interested fans arrive over successive weeks and share attention between releases");
		var reservation = new FanReleaseRegion { rushPending = 60, priorityRaw = 80, fanRaw = 10 };
		reservation.initial["segment"] = 100;
		reservation.priorityPending["segment"] = 80;
		reservation.pending["segment"] = 10;
		FanAttachment.Settle(reservation, 45, 40);
		Check(Near(reservation.rushPurchased, 30) && Near(reservation.purchased["segment"], 45),
			"count only filled reservations and settle each fan once");
		reservation.likePurchased = 5;
		reservation.anonymousRaw = 40;
		Check(Near(FanAttachment.BoundAnonymous(reservation, 100, 75), 75)
			&& Near(reservation.anonymousRaw, 30), "exclude settled Fans and Likes from anonymous owners");
		reservation.anonymousRaw = 500;
		Check(Near(FanAttachment.BoundAnonymous(reservation, 100, 75), 75)
			&& Near(reservation.anonymousRaw, 75), "unfilled intent can retry up to the remaining audience");
		Check(FanAttachment.BoundAnonymous(reservation, 20, 75) == 0 && reservation.anonymousRaw == 0,
			"anonymous demand stops when prior purchases exceed current awareness");
		reservation.anonymousRaw = 40;
		Check(Near(FanAttachment.BoundAnonymous(reservation, 100, 75, .5), 87.5)
			&& Near(reservation.anonymousRaw, 35), "half overlap discounts only prior anonymous owners");
		reservation.anonymousRaw = 500;
		Check(Near(FanAttachment.BoundAnonymous(reservation, 20, 75, .5), 7.5)
			&& Near(reservation.anonymousRaw, 7.5), "half overlap retains a hard limit as awareness shrinks");
		Check(FandomExperiment.RegularResponse(.2, false) == .2 &&
			Near(FandomExperiment.RegularResponse(.2, true), .6) &&
			FandomExperiment.RegularResponse(1, true) == 1, "regulars retain half the shortfall only in the resilience screen");
		Check(FandomExperiment.FamiliarLog(-3, -1, 1) == -2 && FandomExperiment.FamiliarLog(-3, -1, 0) == -3
			&& FandomExperiment.FamiliarLog(0, -1, 1) == 0, "familiar trial preserves upside and needs continuity");
		var climber = new RecordRuntimeData { currentPosition = 60, lastWeekPosition = 65, weeksSinceRelease = 5 };
		Check(RecordCampaignSpend.IsClimbing(climber), "rising at 60 qualifies");
		climber.lastWeekPosition = 60;
		Check(!RecordCampaignSpend.IsClimbing(climber), "a flat record does not qualify");
		climber.currentPosition = 40;
		Check(!RecordCampaignSpend.IsClimbing(climber), "the existing Top 40 rule is separate");
		var renewed = new ProgrammeCampaign { Week = 1, Spend = 300, Share = 1 };
		RecordCampaignSpend.Renew(renewed, 5, 75, 300);
		Check(renewed.Week == 5 && renewed.Spend == 75 && renewed.Share == .25f,
			"renewal reserves only the newly paid amount");
		Check(Near(ReleaseAllInEconomics.CapForecastCampaign(2200f, 325f, 100f, 100f, 0.5f), 325f),
			"reserved marketing caps forecast directly without double-scaling status");
		Check(Near(ReleaseAllInEconomics.CapForecastCampaign(200f, 325f, 100f, 100f, 0.5f), 200f),
			"forecast below reserved marketing stays unchanged");
		Check(Near(ReleaseAllInEconomics.CapForecastCampaign(2200f, 0f, 800f, 400f, 0.8f), 320f),
			"unreserved forecast caps at min(available, poolShare) * statusFactor");
		Check(Near(ReleaseAllInEconomics.CapForecastCampaign(2200f, 0f, 250f, 400f, 1f), 250f),
			"unreserved forecast respects available campaign room");
		Check(Near(SingleForecastRealization.ShrunkExcess(10, 5000, 10000, 5000, 12),
			SingleForecastRealization.Shrunk(10, 5000, 10000, 12)),
			"excess ratio matches Shrunk exactly when expected == scale");
		Check(SingleForecastRealization.ShrunkExcess(20, -4800, 232500, 100000, 12) > 2.0f
			&& SingleForecastRealization.ShrunkExcess(20, -4800, 232500, 100000, 12) <= 3.0f,
			"excess ratio stays continuous and recognizes profit when expected <= 0");
		Check(Near(SingleForecastRealization.ShrunkExcess(10, 5000, 5000, 10000, 12), 1.0f),
			"excess ratio returns 1.0 when realized equals expected");
		Check(Near(PromotionVisits.ActPriorMultiplier(0), 1.5)
			&& Near(PromotionVisits.ActPriorMultiplier(26), 1.25)
			&& Near(PromotionVisits.ActPriorMultiplier(53), 1.0)
			&& Near(PromotionVisits.ActPriorMultiplier(-1), 1.0),
			"act prior decays smoothly from 1.5x to 1.0x past 52 weeks");
		Check(RenewalEligibilityFix.IsExplicitStar(CareerState.Star)
			&& RenewalEligibilityFix.IsExplicitStar(CareerState.Superstar)
			&& !RenewalEligibilityFix.IsExplicitStar(CareerState.Declining)
			&& !RenewalEligibilityFix.IsExplicitStar(CareerState.Dropped)
			&& !RenewalEligibilityFix.IsExplicitStar(CareerState.Disbanded)
			&& !RenewalEligibilityFix.IsExplicitStar(CareerState.Retired)
			&& !RenewalEligibilityFix.IsExplicitStar(CareerState.Established),
			"explicit star check excludes Declining and terminal career states");
		Check(RenewalEligibilityFix.IsRejectedBeforeRenewal(new SimulatedArtist { careerState = CareerState.Dropped, lifecycleStatus = ArtistLifecycleStatus.Active })
			&& RenewalEligibilityFix.IsRejectedBeforeRenewal(new SimulatedArtist { careerState = CareerState.Star, lifecycleStatus = ArtistLifecycleStatus.Retired })
			&& !RenewalEligibilityFix.IsRejectedBeforeRenewal(new SimulatedArtist { careerState = CareerState.Declining, lifecycleStatus = ArtistLifecycleStatus.Active })
			&& !RenewalEligibilityFix.IsRejectedBeforeRenewal(new SimulatedArtist { careerState = CareerState.Star, lifecycleStatus = ArtistLifecycleStatus.Active }),
			"terminal or inactive acts are rejected before renewal");
		var inflight = new RecordRuntimeData {
			baseRecord = new Record { recordId = "s2", artistId = "art1", format = ReleaseFormat.Single },
			currentPosition = 55, weeksSinceRelease = 4, artistChartRunCompleted = false
		};
		var youngOffChart = new RecordRuntimeData {
			baseRecord = new Record { recordId = "s3", artistId = "art1", format = ReleaseFormat.Single },
			currentPosition = 0, weeksSinceRelease = 6, artistChartRunCompleted = false
		};
		var oldOffChart = new RecordRuntimeData {
			baseRecord = new Record { recordId = "s4", artistId = "art1", format = ReleaseFormat.Single },
			currentPosition = 0, weeksSinceRelease = 15, artistChartRunCompleted = false
		};
		var albumRec = new RecordRuntimeData {
			baseRecord = new Record { recordId = "a1", artistId = "art1", format = ReleaseFormat.Album },
			currentPosition = 12, weeksSinceRelease = 4, artistChartRunCompleted = false
		};
		Check(InFlightDropGuard.IsUnresolvedSingle(inflight, "art1", "s1")
			&& !InFlightDropGuard.IsUnresolvedSingle(inflight, "art1", "s2")
			&& InFlightDropGuard.IsUnresolvedSingle(youngOffChart, "art1", "s1")
			&& !InFlightDropGuard.IsUnresolvedSingle(oldOffChart, "art1", "s1")
			&& !InFlightDropGuard.IsUnresolvedSingle(albumRec, "art1", "s1")
			&& !InFlightDropGuard.IsUnresolvedSingle(inflight, "art2", "s1"),
			"in-flight drop guard protects only unresolved non-completing singles by the same act");
		var laneObs = new List<FormatMemoryObservation> {
			new() { releaseId = "a1", releaseWeek = 10, expectedNet = 1000f, estimatedOutcomeNet = 3000f, opportunityScale = 1000f, maturityWeight = 1f, allInEconomics = true, careerBand = 2 },
			new() { releaseId = "a2", releaseWeek = 10, expectedNet = 1000f, estimatedOutcomeNet = 100f, opportunityScale = 1000f, maturityWeight = 1f, allInEconomics = false, careerBand = 2 },
			new() { releaseId = "a3", releaseWeek = 10, expectedNet = 1000f, estimatedOutcomeNet = 5000f, opportunityScale = 1000f, maturityWeight = 1f, allInEconomics = true, careerBand = 3 }
		};
		float savedK = SingleForecastRealization.PseudoReleases;
		bool savedEx = SingleForecastRealization.UseExcess;
		bool savedLp = SingleForecastRealization.LpPromoExcess;
		try {
			SingleForecastRealization.SetForChecks(12f, excess: true, lpPromo: true);
			float rBand2 = SingleForecastRealization.RatioForLane(laneObs, 10, allIn: true, careerBand: 2, out float wBand2);
			Check(Near(wBand2, 1f) && rBand2 > 1f && Near(rBand2, SingleForecastRealization.ShrunkExcess(1, 1000, 3000, 1000, 12)),
				"RatioForLane filters allInEconomics and careerBand with ShrunkExcess");
			float rBand0 = SingleForecastRealization.RatioForLane(laneObs, 10, allIn: true, careerBand: 0, out float wBand0);
			Check(wBand0 == 0f && Near(rBand0, 1f),
				"RatioForLane returns 1.0 with zero weight when no observations match");
		} finally {
			SingleForecastRealization.SetForChecks(savedK, savedEx, savedLp);
		}
		double Wave(double aware, double bought) =>
			FandomExperiment.WaveShare(3, .20, 1, 1, 1, aware, bought, 100);
		Check(Wave(0, 0) == 0 && Wave(1, 20) == 0 && Wave(0, 5) > Wave(.5, 0)
			&& Wave(1, 19) < .01, "local diffusion needs a seed and cannot refill the interested group");
		double Advance(int age, double bought, bool enabled = true) =>
			FandomExperiment.WaveShare(age, .20, 1, 1, 1, .5, bought, 100, enabled);
		Check(Enumerable.Range(1, 7).Where(age => age != 4).All(age => Advance(age, 5) == Advance(age, 5, false))
			&& Advance(4, 0) == Advance(4, 0, false), "only a seeded week-four wave gets another chance");
		Check(Advance(4, 5) > Wave(.5, 5) && Advance(4, 5) <= .15 && Advance(4, 20) == 0,
			"advancing the wave cannot sell beyond its remaining pool");
		Check(FandomExperiment.CircleChance(1, 100) == 0 && FandomExperiment.CircleChance(2, 2) == 1
			&& FandomExperiment.CircleChance(20, 1000) > FandomExperiment.CircleChance(20, 2000),
			"regulars cannot meet themselves and meet more often in a denser audience");
		double first = FandomExperiment.AddEvidence(0, 2);
		double second = FandomExperiment.AddEvidence(first, 1);
		Check(first == 1 && FandomExperiment.RepeatWeight(first) == .75
			&& FandomExperiment.RepeatWeight(second) == 1 && FandomExperiment.AddEvidence(second, 0) == second
			&& FandomExperiment.RepeatWeight(0) == .5 && FandomExperiment.AddEvidence(3, 1) == 3,
			"one strong release cannot earn full circle eligibility and weak uptake earns no credit");
		int once = FandomExperiment.Confirmations(0, 2);
		int twice = FandomExperiment.Confirmations(once, .15);
		Check(once == 1 && FandomExperiment.ConfirmWeight(once) == .5
			&& FandomExperiment.Confirmations(once, .149) == once
			&& FandomExperiment.Confirmations(0, .15) == 1,
			"a single response cannot confirm a group, and subthreshold evidence does not advance it");
		Check(twice == 2 && FandomExperiment.ConfirmWeight(twice) == 1
			&& FandomExperiment.Confirmations(twice, 0) == twice && FandomExperiment.Confirmations(twice, 1) == twice,
			"confirmation restores Circle and never amplifies it");
		RecordRuntimeData Launch(string id, ReleaseFormat format = ReleaseFormat.Single, bool player = false, int year = 1961) =>
			new(new Record { recordId = id, artistId = "shape-act", format = format, isPlayerOwned = player,
				releaseDate = new GameDate(year, 3, 1) }) { initialLaunchAwareness = .2f };
		void Set(float actWeight, float cap, float upside = 1f) =>
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: upside, launchWeight: 0f, floor: 0f,
				actRecordWeight: actWeight, upsideCap: cap);
		// Mean of exp(national log) over z ~ N(0, 1) at the reference launch, by quadrature.
		double Mean(float actRecord) {
			double sum = 0d, dz = 1e-3;
			for (double z = -9d; z < 9d; z += dz)
				sum += Math.Exp(-.5d * z * z) / Math.Sqrt(2d * Math.PI) * Math.Exp(SingleCommercialFit.National(z, .2f, .35f, actRecord)) * dz;
			return sum;
		}
		ulong stateBefore = GameRandom.State;
		try {
			// Off: identities.
			Set(0f, 0f, .15f);
			foreach (double z in new[] { -2d, 0d, 1.2d, 3d })
				Check(SingleCommercialFit.National(z, .5f, .35f, 1f) == SingleCommercialFit.National(z, .5f, .35f), "off ignores the act record");
			var artist = new SimulatedArtist { artistId = "shape-act", hitCadenceLastTop40Week = 100 };
			var sexData = new ArtistFanbaseData();
			var incoming = Enumerable.Repeat(.8, FanCohorts.Count).ToArray();
			var empty = new double[FanCohorts.Count];
			var added = Enumerable.Repeat(10d, FanCohorts.Count).ToArray();
			ArtistFanbase.MergeSex(sexData, "r", "s", empty, added, incoming);
			Check(ArtistFanbase.FemaleShares(sexData, "r", "s").All(x => Near(x, .8)), "first recruitment stores sex");
			ArtistFanbase.MergeSex(sexData, "r", "s", added, added, Enumerable.Repeat(.4, FanCohorts.Count).ToArray());
			Check(ArtistFanbase.FemaleShares(sexData, "r", "s").All(x => Near(x, .6)), "transfer weights sex by heads");
			var pop = new Record { primaryGenre = Genre.TeenPop };
			Check(Near(CellExposure.VarianceFor(pop, .25, .6), .35), "youth genre variance");
			Check(Near(CellExposure.VarianceFor(new Record { primaryGenre = Genre.EasyListening }, .25, .6), .15),
				"broad genre variance");
			Check(Near(CellExposure.VarianceFor(pop, .55, .6), .6), "preserve song and performance variance");
			Check(Near(CellExposure.AffinityRetention(52), .5), "one year halves unrefreshed affinity");
			Check(Near(CellExposure.UpdateAffinity(.2, 1, 0), .2), "unheard material cannot change affinity");
			Check(Near(CellExposure.UpdateAffinity(0, 1, 8), .5), "heard response earns affinity");
			Check(Near(CellExposure.UpdateAffinity(.5, -.5, 8), 0), "new responses can reverse affinity");
			var remembered = new CellKnows { week = 10, affinity = new float[CellExposure.Groups] };
			remembered.affinity[6] = 1;
			var rememberedAct = new SimulatedArtist { cellKnows = new() { ["local"] = remembered } };
			var repeat = CellExposure.LaunchAffinity(rememberedAct, "local", 62, 1);
			remembered.affinity[7] = -1;
			var stronger = CellExposure.LaunchAffinity(rememberedAct, "local", 62, 1, true);
			Check(Near(stronger[6], .35) && Near(stronger[7], -.35) && stronger[8] == 0,
				"stronger memory carries learned likes and dislikes only");
			Check(CellExposure.LaunchAffinity(rememberedAct, "local", 10, 0, true)[6] == 0,
				"unrelated sound carries no affinity");
			remembered.affinity[7] = 0;
			remembered.affinity[6] = 0;
			Check(Near(repeat[6], .175) && repeat[7] == 0, "launch freezes each sex independently");
			Check(CellExposure.LaunchAffinity(rememberedAct, "away", 62, 1) == null, "no spill between regions");
			var taste = CellExposure.DrawShifts(artist, pop, 1960);
			Check(taste[6] > 0 && taste[7] == -taste[6] && taste[8] < taste[6] && taste[12] == 0, "teen pop taste fades with age");
			var singer = new Musician { birthYear = 1940, isLeadVocalist = true, isMale = true, stagePresence = 1 };
			artist.members.Add(singer);
			var idol = CellExposure.DrawShifts(artist, pop, 1960);
			Check(idol[6] > taste[6] && idol[7] == taste[7], "lead appeal lifts the nearby female cohort");
			singer.isMale = false;
			var identification = CellExposure.DrawShifts(artist, pop, 1960);
			Check(identification[6] > taste[6] && identification[6] < idol[6], "identification gives a smaller lift");
			singer.isActive = false;
			Check(CellExposure.DrawShifts(artist, pop, 1960).SequenceEqual(taste), "inactive members have no effect");
			artist.members.Clear();
			var surf = CellExposure.DrawShifts(artist, new Record { primaryGenre = Genre.SurfRock }, 1960);
			Check(surf[6] < 0 && surf[7] > 0, "surf taste points toward boys");
			Check(SingleCommercialFit.National(.7 + idol[6], .2f, .35f) > SingleCommercialFit.National(1.04, .2f, .35f)
				&& SingleCommercialFit.National(.7 + idol[7], .2f, .35f) < SingleCommercialFit.National(1, .2f, .35f),
				"one launch can clear the kink in just one cohort");
			var off = Launch("shape-off");
			SingleCommercialFit.CaptureActRecord(off, artist, 100);
			Check(!off.actChartRecordAtLaunch.HasValue, "off captures nothing");
			Check(Near(Mean(0f), 1d, 1e-3), "uncapped reference launch keeps mean one");
			double At(double z, double? threshold = null) =>
				SingleCommercialFit.National(z, .2f, .35f, attachmentThreshold: threshold);
			Check(At(.2d, .1d) > At(.2d), "a middling record connects with casual likes before it connects with strangers");
			Check(At(0d, -.25d) > At(0d, .1d), "fans tolerate records below the casual response threshold");
			Check(At(2d, -.25d) == At(2d) && At(2d, .1d) == At(2d), "attached audiences keep the public upside");
			const double start = .35, slope = .45;
			const double step = 1e-5;
			double SubPlateau(double z) => SingleCommercialFit.National(z, .2f, .35f,
				attachmentThreshold: start, attachmentSlope: slope);
			Check(Near((SubPlateau(start) - SubPlateau(start - step)) / step, 2.5)
				&& Near((SubPlateau(start + step) - SubPlateau(start)) / step, slope),
				"Stranger familiarity joins the full downside slope continuously at the shifted threshold");
			Check(At(.6d) < SubPlateau(.6d) && SubPlateau(.6d) < At(.6d, start) && SubPlateau(2d) == At(2d),
				"Stranger familiarity lifts borderline draws below the plateau and preserves public upside");
			RecordRuntimeData DrawIn(double low, double high) => Enumerable.Range(0, 500)
				.Select(i => Launch("shape-rung-" + i))
				.First(r => {
					double z = SingleCommercialFit.NationalZ(r.baseRecord);
					return z > low && z < high;
				});
			var middling = DrawIn(.3, .5);
			var familiar = SingleCommercialFit.AudienceResponse(middling, "east", null, 1, 1, true, true, true);
			var departure = SingleCommercialFit.AudienceResponse(middling, "east", null, .25, .25, true, true, true);
			Check(familiar.Knows > departure.Knows && departure.Knows > departure.Stranger,
				"recognition softens the cold curve, more strongly for a familiar sound");
			Check(familiar.LikeCommitment == 1f && familiar.FanCommitment == 1f, "connected attachment reaches full commitment");
			var dud = SingleCommercialFit.AudienceResponse(DrawIn(-1.1, -.9), "east", null, 1, 1, true, true, true);
			Check(dud.LikeCommitment < .1f && dud.FanCommitment < 1f, "weak draws cut casual and follow-up die-hard commitment");
			var connected = DrawIn(1.1, 2.5);
			var smash = SingleCommercialFit.AudienceResponse(connected, "east", null, 1, 1, true, true, true);
			Check(smash.PublicConnected && smash.Knows == smash.Stranger && !familiar.PublicConnected,
				"public smashes carry the same response in the two broad cohorts and activate the Likes ceiling");
			Check(familiar.PublicCap == familiar.Knows && familiar.PublicCap > familiar.Stranger &&
				dud.PublicCap > dud.Knows && smash.PublicCap == smash.Stranger,
				"the cohort ceiling uses the public plateau below the kink and the public rate above it");
			var borderline = DrawIn(.46, .59);
			var publicResponse = SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true);
			var lowRecognition = SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true, .05, .90);
			var highRecognition = SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true, .60, .90);
			var genreDeparture = SingleCommercialFit.AudienceResponse(borderline, "east", null, .25, 1, true, true, true, .60, .90);
			Check(publicResponse.Stranger < lowRecognition.Stranger && lowRecognition.Stranger < highRecognition.Stranger
				&& highRecognition.Stranger == publicResponse.Knows && highRecognition.Knows == publicResponse.Knows
				&& !highRecognition.PublicConnected, "recognition can bring Strangers to the existing plateau without moving the public kink");
			Check(genreDeparture.Stranger < highRecognition.Stranger && highRecognition.LikeCommitment == publicResponse.LikeCommitment
				&& highRecognition.Fans == publicResponse.Fans, "sound continuity controls Stranger lift and other cohorts keep their response");
			var subPlateau = SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true, .60, 1.1, .45);
			Check(subPlateau.Stranger > publicResponse.Stranger && subPlateau.Stranger < publicResponse.Knows,
				"the gentle familiarity slope reaches the live Stranger response below the plateau");
			var widerBridge = DrawIn(.52, .54);
			var revised = SingleCommercialFit.AudienceResponse(widerBridge, "east", null, 1, 1, true, true, true, .235, .95, .95, .20);
			var coldBridge = SingleCommercialFit.AudienceResponse(widerBridge, "east", null, 1, 1, true, true, true);
			Check(revised.Stranger > coldBridge.Stranger && revised.Stranger < revised.PublicCap &&
				revised.PublicCap == coldBridge.PublicCap, "the revised familiarity curve cannot lift the public cohort cap");
			Check(SingleCommercialFit.AudienceResponse(connected, "east", null, 1, 1, true, true, true, .90, .90) == smash
				&& SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true, 0, .90) == publicResponse,
				"familiarity is inert above the public kink and for unrecognized acts");
			var weak = DrawIn(-.8, -.1);
			Check(SingleCommercialFit.AudienceResponse(weak, "east", null, 1, 1, true, true, true, .90, .90) ==
				SingleCommercialFit.AudienceResponse(weak, "east", null, 1, 1, true, true, true),
				"familiarity leaves negative draws at their original Stranger response");
			if (RegionalFitExposure.Enabled) {
				Check(At(-step) < SingleCommercialFit.UnexposedCapLog && At(0) == SingleCommercialFit.UnexposedCapLog
					&& At(step) > SingleCommercialFit.UnexposedCapLog, "zero is the no-clock regional gate");
				weak.weeksSinceRelease = 1;
				var home = new RegionalRecordData("eastcoast");
				var away = new RegionalRecordData("greatlakes") { fitExposureAge = RegionalFitExposure.NotExposed };
				weak.regionalData["eastcoast"] = home;
				weak.regionalData["greatlakes"] = away;
				void Spread() => RegionalFitExposure.UpdateWeek(new[] { weak }, _ => null);
				Spread();
				Check(away.fitExposureAge == RegionalFitExposure.NotExposed, "no spread without evidence");
				home.localSalesRank = RegionalFitExposure.NeighbourRank;
				Spread();
				Check(away.fitExposureAge == (RegionalFitExposure.EvidenceSpread ? 3 : RegionalFitExposure.NotExposed)
					&& !RegionalFitExposure.Exposed(weak, "greatlakes"), "local evidence preserves the neighbour delay");
				weak.currentPosition = 1;
				Spread();
				Check(away.fitExposureAge == (RegionalFitExposure.EvidenceSpread ? 2 : RegionalFitExposure.NotExposed)
					&& (!RegionalFitExposure.EvidenceSpread || away.localIntroAge == 2),
					"national evidence can advance a scheduled arrival and restart its clock");
				if (RegionalFitExposure.StationSupport) {
					weak.currentPosition = home.localSalesRank = 0;
					away.fitExposureAge = RegionalFitExposure.NotExposed;
					RegionalFitExposure.UpdateWeek(new[] { weak }, _ => null, (_, r) => r == "greatlakes");
					Check(away.fitExposureAge == (RegionalFitExposure.EvidenceSpread ? 2 : RegionalFitExposure.NotExposed),
						"sustained support opens a weak draw only in the evidence screen");
					away.fitExposureAge = RegionalFitExposure.NotExposed;
					RegionalFitExposure.UpdateWeek(new[] { weak }, _ => null, null, (_, r) => r == "greatlakes");
					Check(away.fitExposureAge == 2 && away.fitExposureCause == "station-requests",
						"requests retain their existing independent route");
				}
				middling.regionalData["east"] = new RegionalRecordData("east") { fitExposureAge = RegionalFitExposure.NotExposed };
				connected.regionalData["east"] = new RegionalRecordData("east") { fitExposureAge = RegionalFitExposure.NotExposed };
				var held = SingleCommercialFit.AudienceResponse(middling, "east", null, 1, 1, true, true, true);
				var heldSmash = SingleCommercialFit.AudienceResponse(connected, "east", null, 1, 1, true, true, true);
				Check(held.Knows == held.Stranger && held.Knows < familiar.Knows && heldSmash.Knows == heldSmash.Stranger,
					"the same local exposure cap applies on both sides of the public kink");
				Check(held.PublicCap == held.Stranger && heldSmash.PublicCap == heldSmash.Stranger,
					"the continuous cohort ceiling respects the local exposure limit below and above the public kink");
				borderline.regionalData["east"] = new RegionalRecordData("east") { fitExposureAge = RegionalFitExposure.NotExposed };
				var heldKnown = SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true, .60, .90);
				var heldCold = SingleCommercialFit.AudienceResponse(borderline, "east", null, 1, 1, true, true, true);
				Check(heldKnown.Stranger == heldCold.Stranger && heldKnown.Knows == heldCold.Knows
					&& heldKnown.PublicCap == heldCold.PublicCap && heldKnown.Stranger < highRecognition.Stranger,
					"the Stranger lift cannot bypass the regional purchase cap");
				Check(heldKnown.ListenerStranger == highRecognition.Stranger && heldCold.ListenerStranger == publicResponse.Stranger
					&& heldKnown.ListenerStranger > heldCold.ListenerStranger, "listeners keep the uncapped familiarity response");
				middling.regionalData["east"].fitExposureAge = 0;
				Check(SingleCommercialFit.AudienceResponse(middling, "east", null, 1, 1, true, true, true).Knows == familiar.Knows,
					"local exposure restores the familiar-sound response");
			}

			// Upside cap.
			Set(0f, .5f);
			Check(Near(Mean(0f), 1d, 1e-3), "capped normalizer keeps the reference launch at mean one");
			double top = SingleCommercialFit.National(8d, .2f, .35f);
			Check(Near(top, SingleCommercialFit.National(4d, .2f, .35f)), "draws far above the kink are flat at the cap");
			Set(0f, 0f);
			double uncappedHigh = SingleCommercialFit.National(4d, .2f, .35f);
			Set(0f, .5f);
			Check(top < uncappedHigh, "the cap lowers a lucky draw");
			Check(SingleCommercialFit.National(-2d, .2f, .35f) > -1e9, "below the kink stays finite");
			Set(0f, 50f);
			double wide = SingleCommercialFit.National(1.5d, .2f, .35f);
			Set(0f, 0f);
			Check(Near(wide, SingleCommercialFit.National(1.5d, .2f, .35f), 1e-6), "a cap that never binds equals no cap");

			// Act record.
			Check(SingleCommercialFit.ActRecord(artist, 100) == 1f, "a Top 40 this week reads 1");
			Check(Near(SingleCommercialFit.ActRecord(artist, 126), .5d), "half-life 26 weeks");
			Check(SingleCommercialFit.ActRecord(artist, 100 + SingleCommercialFit.ActRecordWindowWeeks + 1) == 0f, "zero past the window");
			Check(SingleCommercialFit.ActRecord(new SimulatedArtist(), 100) == 0f && SingleCommercialFit.ActRecord(null, 100) == 0f, "never charted reads 0");
			Set(1f, 0f);
			double justBelow = -.5d; // connected = above the reference median draw (z > 0 at the reference launch)
			Check(SingleCommercialFit.National(justBelow, .2f, .35f, 1f) > SingleCommercialFit.National(justBelow, .2f, .35f, 0f), "a recent hit lifts the same draw");
			Check(SingleCommercialFit.National(justBelow, .2f, .35f, 1f) > SingleCommercialFit.UnexposedCapLog
				&& SingleCommercialFit.National(justBelow, .2f, .35f, 0f) <= SingleCommercialFit.UnexposedCapLog, "a recent hit connects a near-miss draw");
			Check(Near(Mean(0f), 1d, 1e-3), "act weight leaves the cold reference at mean one");

			// Odds only: the act record connects more draws but does not enlarge a connected one.
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, launchWeight: 0f, floor: 0f,
				actRecordWeight: 2f, actRecordOddsOnly: true);
			foreach (double z in new[] { 1.1d, 2d, 3.5d })
				Check(SingleCommercialFit.National(z, .2f, .35f, 1f) == SingleCommercialFit.National(z, .2f, .35f, 0f), "odds only: a draw above the reference kink sells the same");
			double justConnected = SingleCommercialFit.National(1.04d, .2f, .35f, 0f);
			Check(Near(SingleCommercialFit.National(.5d, .2f, .35f, 1f), SingleCommercialFit.National(-.5d, .2f, .35f, 1f))
				&& SingleCommercialFit.National(.5d, .2f, .35f, 1f) <= justConnected + 1e-9, "odds only: draws between the kinks sell at the just-connected level");
			Check(SingleCommercialFit.National(-.5d, .2f, .35f, 1f) > SingleCommercialFit.UnexposedCapLog
				&& SingleCommercialFit.National(-.5d, .2f, .35f, 0f) <= SingleCommercialFit.UnexposedCapLog, "odds only: a recent hit still connects a near-miss draw");
			Check(Near(Mean(0f), 1d, 1e-3), "odds only leaves the cold reference at mean one");

			// Act-record size: a connected draw by a proven act sells exp(S x record) more; misses and cold acts unchanged.
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, launchWeight: 0f, floor: 0f,
				actRecordWeight: 2f, actRecordOddsOnly: true, actRecordSize: .4f);
			var sizeOn = new[] { 2d, .5d, -.5d }.Select(z => SingleCommercialFit.National(z, .2f, .35f, 1f)).ToArray();
			var sizeHalf = SingleCommercialFit.National(2d, .2f, .35f, .5f);
			var sizeCold = new[] { 2d, -2.5d }.Select(z => SingleCommercialFit.National(z, .2f, .35f, 0f)).ToArray();
			double sizeMiss = SingleCommercialFit.National(-2.5d, .2f, .35f, 1f);
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, launchWeight: 0f, floor: 0f,
				actRecordWeight: 2f, actRecordOddsOnly: true);
			var sizeOff = new[] { 2d, .5d, -.5d }.Select(z => SingleCommercialFit.National(z, .2f, .35f, 1f)).ToArray();
			Check(sizeOn.Zip(sizeOff).All(p => Near(p.First - p.Second, .4d)), "size: a proven act's connected draw rises by S x record");
			Check(Near(sizeHalf - SingleCommercialFit.National(2d, .2f, .35f, .5f), .2d), "size scales with the act record");
			Check(Near(sizeCold[0], SingleCommercialFit.National(2d, .2f, .35f, 0f)) && Near(sizeCold[1], SingleCommercialFit.National(-2.5d, .2f, .35f, 0f)),
				"size: a cold act is unchanged");
			Check(Near(sizeMiss, SingleCommercialFit.National(-2.5d, .2f, .35f, 1f)), "size: a draw that misses even the act's kink is unchanged");

			// Taper: full lift from the act's kink up to the size kink (the reference kink, hit share .15), half at T/2 above it,
			// none from T up; never decreasing in the draw.
			double Lift(double z, float size, float taper) {
				SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, launchWeight: 0f, floor: 0f,
					actRecordWeight: 2f, actRecordOddsOnly: true, actRecordSize: size, actRecordSizeTaper: taper);
				return SingleCommercialFit.National(z, .2f, .35f, 1f);
			}
			const double sizeKink = 1.0364334d;
			Check(Near(Lift(0d, .6f, 1f) - Lift(0d, 0f, 0f), .6d), "taper: full lift between the kinks");
			Check(Near(Lift(sizeKink + .5d, .6f, 1f) - Lift(sizeKink + .5d, 0f, 0f), .3d, 1e-3), "taper: half the lift halfway");
			Check(Near(Lift(sizeKink + 1d, .6f, 1f), Lift(sizeKink + 1d, 0f, 0f)) && Near(Lift(sizeKink + 2d, .6f, 1f), Lift(sizeKink + 2d, 0f, 0f)),
				"taper: no lift from T above the size kink");
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, launchWeight: 0f, floor: 0f,
				actRecordWeight: 2f, actRecordOddsOnly: true, actRecordSize: .6f, actRecordSizeTaper: .6f);
			double prev = double.NegativeInfinity; bool monotone = true;
			for (double z = -1.5d; z < 4d; z += 1e-3) { double v = SingleCommercialFit.National(z, .2f, .35f, 1f); monotone &= v >= prev - 1e-9; prev = v; }
			Check(monotone, "taper: a better draw never sells less");

			// Act share: off keeps the record draw; on, an act's records share a component (correlation R) and stay standard normal.
			Record Rec(string id, string act) => new Record { recordId = id, artistId = act };
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f);
			double offZ = SingleCommercialFit.NationalZ(Rec("as-r1", "as-a1"));
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, actShare: 0f);
			Check(offZ == SingleCommercialFit.NationalZ(Rec("as-r1", "as-a1")), "act share off: the record draw alone");
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, actShare: .5f);
			Check(SingleCommercialFit.NationalZ(Rec("as-r1", "")) == offZ, "act share: a record with no act keeps its own draw");
			int n = 4000; double sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0;
			for (int i = 0; i < n; i++) {
				double x = SingleCommercialFit.NationalZ(Rec("as-x" + i, "as-act" + i)), y = SingleCommercialFit.NationalZ(Rec("as-y" + i, "as-act" + i));
				sa += x; sb += y; saa += x * x; sbb += y * y; sab += x * y;
			}
			double ma = sa / n, va = saa / n - ma * ma, corr = (sab / n - ma * sb / n) / Math.Sqrt(va * (sbb / n - (sb / n) * (sb / n)));
			Check(Math.Abs(ma) < .06 && Math.Abs(va - 1d) < .08 && Math.Abs(corr - .5d) < .06,
				$"act share .5: standard normal draws, same-act correlation .5 (mean {ma:F3}, var {va:F3}, corr {corr:F3})");
			// --named-appeal (F2): off leaves the record draw; on, records of one song correlate at the song share, records of
			// different songs do not, every draw stays standard normal, and the ear hears the song and performance only.
			Record SongRec(string id, string song) => new Record { recordId = id, artistId = "na-act", songId = song };
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f);
			NamedAppeal.SetForChecks(false);
			Check(SingleCommercialFit.NationalZ(SongRec("na-r1", "na-s1")) == SingleCommercialFit.NationalZ(SongRec("na-r1", "na-s2")),
				"named appeal off: the song does not enter the draw");
			NamedAppeal.SetForChecks(true, .2, .2);
			(double Mean, double Var, double Corr) Pair(Func<int, double> fx, Func<int, double> fy) {
				int m = 6000; double a = 0, b = 0, aa = 0, bb = 0, ab = 0;
				for (int i = 0; i < m; i++) { double x = fx(i), y = fy(i); a += x; b += y; aa += x * x; bb += y * y; ab += x * y; }
				double mx = a / m, vx = aa / m - mx * mx, vy = bb / m - (b / m) * (b / m);
				return (mx, vx, (ab / m - mx * b / m) / Math.Sqrt(vx * vy));
			}
			var same = Pair(i => SingleCommercialFit.NationalZ(SongRec("na-x" + i, "na-song" + i)), i => SingleCommercialFit.NationalZ(SongRec("na-y" + i, "na-song" + i)));
			Check(Math.Abs(same.Mean) < .05 && Math.Abs(same.Var - 1d) < .07 && Math.Abs(same.Corr - .2d) < .05,
				$"named appeal: standard normal draws, same-song correlation .2 (mean {same.Mean:F3}, var {same.Var:F3}, corr {same.Corr:F3})");
			var apart = Pair(i => SingleCommercialFit.NationalZ(SongRec("na-x" + i, "na-a" + i)), i => SingleCommercialFit.NationalZ(SongRec("na-y" + i, "na-b" + i)));
			Check(Math.Abs(apart.Corr) < .05, $"named appeal: different songs do not correlate ({apart.Corr:F3})");
			Check(SingleCommercialFit.NationalZ(SongRec("na-nosong", "")) == SingleCommercialFit.NationalZ(SongRec("na-nosong", null)),
				"named appeal: a record without a song keys its song part by record");
			var ear = Pair(i => SingleCommercialFit.NationalZ(SongRec("na-e" + i, "na-es" + i)),
				i => { var r = SongRec("na-e" + i, "na-es" + i); return NamedAppeal.Ear(SingleCommercialFit.SongZ(r), SingleCommercialFit.PerformanceZ(r), SingleCommercialFit.NationalZ(SongRec("na-n" + i, "na-ns" + i))); });
			Check(Math.Abs(ear.Corr - .4d) < .05, $"named appeal: the ear correlates .4 with the draw ({ear.Corr:F3})");
			SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, actRecordWeight: 2f, actRecordOddsOnly: true);
			var proven = Launch("na-proven"); proven.baseRecord.songId = "na-ps"; proven.actChartRecordAtLaunch = 1f;
			var unknown = Launch("na-proven"); unknown.baseRecord.songId = "na-ps"; unknown.actChartRecordAtLaunch = 0f;
			Check(SingleCommercialFit.EarLog(proven, null, "st1") == SingleCommercialFit.EarLog(unknown, null, "st1")
				&& SingleCommercialFit.NationalLog(proven, null) >= SingleCommercialFit.NationalLog(unknown, null), "named appeal: the ear does not hear the act clock");
			Check(SingleCommercialFit.EarLog(proven, null, "st1") != SingleCommercialFit.EarLog(proven, null, "st2"), "named appeal: each station hears with its own ear");
			NamedAppeal.SetForChecks(false);
			Set(2f, 0f);
			Check(SingleCommercialFit.National(2d, .2f, .35f, 1f) > SingleCommercialFit.National(2d, .2f, .35f, 0f), "full kink mode still enlarges a connected draw");
			Set(1f, 0f);

			var hot = Launch("shape-hot");
			SingleCommercialFit.CaptureActRecord(hot, artist, 126);
			Check(Near(hot.actChartRecordAtLaunch ?? -1f, .5d), "capture freezes the recency at launch");
			artist.hitCadenceLastTop40Week = 130;
			SingleCommercialFit.CaptureActRecord(hot, artist, 130);
			Check(Near(hot.actChartRecordAtLaunch ?? -1f, .5d), "later hits never resnapshot a released single");
			var album = Launch("shape-album", ReleaseFormat.Album); SingleCommercialFit.CaptureActRecord(album, artist, 130);
			var player = Launch("shape-player", player: true); SingleCommercialFit.CaptureActRecord(player, artist, 130);
			var opening = Launch("shape-opening", year: 1959); SingleCommercialFit.CaptureActRecord(opening, artist, 130);
			Check(!album.actChartRecordAtLaunch.HasValue && !player.actChartRecordAtLaunch.HasValue && !opening.actChartRecordAtLaunch.HasValue,
				"albums, player records and opening catalog capture nothing");

			string json = JsonSerializer.Serialize(hot, SaveGameService.TestJsonOptions);
			var restored = JsonSerializer.Deserialize<RecordRuntimeData>(json, SaveGameService.TestJsonOptions);
			Check(restored.actChartRecordAtLaunch == hot.actChartRecordAtLaunch
				&& SingleCommercialFit.Multiplier(restored, "south", null) == SingleCommercialFit.Multiplier(hot, "south", null), "world JSON keeps the act record and response");
			Check(RuntimeRecordSaveData.From(hot).ToRuntime().actChartRecordAtLaunch == hot.actChartRecordAtLaunch, "record DTO keeps the act record");
			if (RegionalFitExposure.Enabled) {
				// Same record, region and keyed draw. Only the servicing date changes.
				Set(0f, 0f);
				var single = Launch("shape-listener-0");
				for (int i = 1; i <= 100 && !SingleCommercialFit.Connected(single, null); i++)
					single = Launch($"shape-listener-{i}");
				var region = new RegionalRecordData { regionId = "south", awaitingArrival = true, unitsInStores = 0 };
				single.regionalData["south"] = region;
				float heard = SingleCommercialFit.Multiplier(single, "south", null);
				region.fitExposureAge = RegionalFitExposure.NotExposed;
				Check(SingleCommercialFit.Multiplier(single, "south", null) < heard, "control caps a connected unserviced market");
				SingleCommercialFit.SetForChecks(2.5f, .5f, 1f, 1001UL, hitShare: .15f, upside: 1f, awareBuyers: true);
				Check(SingleCommercialFit.Multiplier(single, "south", null) == heard, "aware buyer receives the same keyed fit");
				Check(region.awaitingArrival && region.unitsInStores == 0 && !RegionalFitExposure.Exposed(single, "south"),
					"purchase experiment cannot open, service or stock a market");
			}
			Check(GameRandom.State == stateBefore, "no global random draw");
			GD.Print($"SINGLE_COMMERCIAL_FIT_SHAPE_CHECK passed checks={checks}");
		} finally { Set(0f, 0f, .15f); NamedAppeal.SetForChecks(false); }
	}
}
