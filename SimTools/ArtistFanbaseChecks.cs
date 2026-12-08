using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

public static class ArtistFanbaseChecks {
	public static void Run() {
		int n = 0;
		void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("Artist fanbase: " + why); n++; }
		bool Near(double x, double y) => Math.Abs(x - y) < .001;
		FanReleaseRegion Cohort() => new() { initial = new() { ["Youth"] = 600, ["AdultMOR"] = 400 } };
		var rng = GameRandom.State;
		try {
			CheckWeeklyRecognition(Check);
			Check(Near(HitActRenewalFinance.Reserve(500, 300, 100), 300), "renewal reserve preserves non-tax operating/slate holds and near-term tax");
			Check(HitActRenewalFinance.Eligible(true, false, true, 0, 1, 52), "profitable recent-hit renewal at boundary is eligible");
			Check(!HitActRenewalFinance.Eligible(true, false, true, -1, 1, 10), "distressed cash flow gets no renewal relaxation");
			Check(!HitActRenewalFinance.Eligible(true, true, true, 1, 1, 10), "player negotiations retain their own rules");
			Check(!HitActRenewalFinance.Eligible(false, false, true, 1, 1, 10), "inactive labels cannot be rescued by this gate");
			Check(!HitActRenewalFinance.Eligible(true, false, false, 1, 1, 10), "ordinary labels retain original reserve policy");
			Check(!HitActRenewalFinance.Eligible(true, false, true, 1, 0, 10), "cold contracts get no renewal relaxation");
			Check(!HitActRenewalFinance.Eligible(true, false, true, 1, 1, 53), "stale hits get no permanent renewal protection");
			Check(!HitActRenewalFinance.Eligible(true, false, true, 1, 1, -1), "future hit evidence cannot authorize a renewal");
			ArtistFanbase.SetForChecks(true, .25);
			var empty = new FanReleaseRegion();
			Check(ArtistFanbase.Blend(empty, 123.5f, 1e6, .7, .5, .12, 1, 0) == 123.5f, "no fans preserves original demand exactly");
			var a = Cohort();
			float raw = ArtistFanbase.Blend(a, 1000, 10000, .7, .5, .12, 1, 0);
			Check(Near(a.anonymousRaw, 900), "the launch cohort replaces its population share of anonymous demand");
			Check(Near(raw, a.anonymousRaw + a.fanRaw), "raw components reconcile");
			Check(a.fanRaw > 0 && a.fanRaw < 1000, "return intent bounded by the remaining fan cohort");
			double attributed = ArtistFanbase.SettleCohort(a, 100);
			Check(attributed > 0 && attributed < 100, "actual fan purchases are a share of cleared units");
			Check(Near(attributed, a.purchased.Values.Sum()), "cohort depletion equals attributed purchases");
			Check(a.initial.Values.Sum() == 1000, "immutable launch pool is not refilled by settlement");
			for (int i = 0; i < 200; i++) {
				ArtistFanbase.Blend(a, 0, 10000, 1, 1, 1, 1, 0);
				ArtistFanbase.SettleCohort(a, 1e6);
				Check(a.purchased.All(p => p.Value >= 0 && p.Value <= a.initial[p.Key] + 1e-8), "no title can sell repeatedly to the same launch cohort");
			}
			Check(Near(a.purchased.Values.Sum(), 1000), "a fully bought title exhausts its returning cohort");
			Check(ArtistFanbase.Blend(a, 1000, 10000, .8, .8, 1, 1, 0) == 900, "exhausted fans are not put back into anonymous demand");
			var noStock = Cohort(); ArtistFanbase.Blend(noStock, 1000, 10000, .7, .5, 1, 1, 0);
			Check(ArtistFanbase.SettleCohort(noStock, 0) == 0 && noStock.purchased.Values.Sum() == 0, "unfulfilled intent neither depletes nor experiences a purchase");
			var full = Cohort(); var shared = Cohort();
			ArtistFanbase.Blend(full, 1000, 10000, .7, .5, .12, 1, 0);
			ArtistFanbase.Blend(shared, 1000, 10000, .7, .5, .12, .5, 0);
			Check(Near(shared.fanRaw * 2, full.fanRaw), "concurrent titles share returning attention");
			var poor = Cohort(); ArtistFanbase.Blend(poor, 1000, 10000, .2, .5, .12, 1, 0);
			Check(poor.fanRaw < full.fanRaw, "fans still respond to material");
			var late = Cohort(); ArtistFanbase.Blend(late, 1000, 10000, .7, .5, .12, 1, 8);
			Check(Near(late.fanRaw * 2, full.fanRaw), "attention to a title cools while artist attachment can persist");
			var familiar = Cohort();
			var departure = Cohort();
			FanAttachment.Demand(familiar, 1000, 10000, .7, .5, 1, .25, 1, 1);
			FanAttachment.Demand(departure, 1000, 10000, .7, .5, .25, .25, 1, 1);
			Check(familiar.fanRaw > departure.fanRaw && familiar.priorityRaw > departure.priorityRaw,
				"sound continuity raises both ordinary fan and die-hard intent");
			Check(FanAttachment.Settle(familiar, 0, 0) == 0, "unfulfilled priority leaves the cohort available");
			Check(Near(FanAttachment.Settle(familiar, 30, 30), 30), "a priority purchase counts as one returning purchase");
			FanAttachment.Demand(familiar, 1000, 10000, .7, .5, 1, .25, 1, 2);
			Check(familiar.priorityRaw == 0 && familiar.priorityCleared == 0 && familiar.fanRaw > 0,
				"older attachment snapshots end priority after release week");
			var staggered = Cohort();
			double Priority(int age, double commitment) {
				FanAttachment.Demand(staggered, 1000, 10000, .7, 1, 1, .25, 1, age,
					staggeredPriority: true, fanCommitment: commitment);
				return staggered.priorityRaw;
			}
			double priorityBudget = 1000 * FanAttachment.DieHardShare / 3;
			Check(Near(Priority(1, 0), .45 * priorityBudget) && Near(Priority(2, 1), .35 * priorityBudget)
				&& Near(Priority(3, 1), .20 * priorityBudget), "priority follows the three tranches of the original budget");
			Check(Near(Priority(2, .2), .07 * priorityBudget) && Priority(3, 0) == 0 && Priority(4, 1) == 0,
				"follow-up priority is gated by fan commitment and ends in week three");
			staggered.purchased["Youth"] = 600;
			Check(Near(Priority(2, 1), .35 * 400 * FanAttachment.DieHardShare / 3), "priority is limited by remaining owners");
			var attached = Cohort();
			attached.likeHeads = 800;
			attached.knowsOnlyHeads = 1500;
			float DemandWithLikes(float raw, double awareness, double response = 1, int age = 2, double overlap = 1,
				double ramp = 1, double? connectedLikeShare = null) =>
				FanAttachment.Demand(attached, raw, 10000, .7, 1, 1, .25, 1, age, rungResponse: true,
					likeCommitment: response, contactAwareShare: awareness, likeAttention: overlap, releaseRamp: ramp,
					connectedLikeShare: connectedLikeShare);
			DemandWithLikes(100, 0);
			Check(attached.likeRaw == 0, "unreached likes generate no intent");
			DemandWithLikes(100, .5);
			double halfReached = attached.likeRaw;
			float total = DemandWithLikes(0, 1);
			double allReached = attached.likeRaw;
			Check(Near(allReached, 2 * halfReached) && Near(total, allReached + attached.fanRaw),
				"like intent scales with contact awareness and survives the loss of stranger intent");
			Check(Near(allReached, 800 * .25 * Math.Pow(.7, 1.5) * Math.Pow(.5, 1d / 4)),
				"below the public kink, Likes can use the full quality-adjusted trial rate");
			DemandWithLikes(100, 1, connectedLikeShare: .1);
			Check(Near(attached.likeRaw, 10), "connected Likes buy at most at the public cohort rate");
			DemandWithLikes(100, 1, age: 6, connectedLikeShare: 1);
			Check(Near(attached.likeRaw, allReached / 2), "the connected ceiling still allows the Likes half-life to reduce intent");
			Check(Near(FameGatekeepers.ListenerTakerRate(70, 1000, .5f), .14)
				&& FameGatekeepers.ListenerTakerRate(70, 1000, 0f) == 0f,
				"listener conversion uses modeled takers per aware buyer and requires contact");
			Check(Near(FameGatekeepers.ListenerTakerRate(70, 1000, .5f, 20), .16)
				&& Near(FameGatekeepers.ListenerTakerRate(35, 1000, .25f, 20), .16)
				&& Near(FameGatekeepers.ListenerTakerRate(0, 1000, 0f, 20), .02)
				&& FameGatekeepers.ListenerTakerRate(70, 0, .5f, 20) == 0f
				&& FameGatekeepers.ListenerTakerRate(500, 1000, .5f, 20) == 1f,
				"ordinary Fans use population weight and the combined listener rate stays bounded");
			Check(Near(ChartManager.OffChartHitHeat(10, 26, 26), .075)
				&& Near(ChartManager.OffChartHitHeat(40, 52, 26), .025)
				&& ChartManager.OffChartHitHeat(41, 0, 26) == 0f
				&& ChartManager.OffChartHitHeat(10, -1, 26) == 0f
				&& ChartManager.OffChartHitHeat(10, 130, 26) == 0f,
				"retired heat decays from the last chart week and requires a recent Top 40 single");
			CheckRecentCoverLaunchLift(Check);
			Check(FameGatekeepers.RequestSupportProbability(1_000_000, .007f) == 0
				&& FameGatekeepers.RequestSupportProbability(0, .02f) == 0
				&& FameGatekeepers.RequestSupportProbability(1000, .02f) > FameGatekeepers.RequestSupportProbability(1000, .009f),
				"request extensions require a response above the reference rate, with better conversion more likely to qualify");
			var cappedFans = Cohort();
			double OrdinaryFans(float raw, (double? CapHeads, bool ApplyRamp) connected, double ramp = 1) {
				FanAttachment.Demand(cappedFans, raw, 10000, .9, 2, 1, .25, 1, 1, rungResponse: true,
					staggeredPriority: true, releaseRamp: ramp, connectedFans: connected);
				return cappedFans.fanRaw;
			}
			double ordinary = OrdinaryFans(1000, default);
			double priority = cappedFans.priorityRaw;
			double capped = OrdinaryFans(100, (9000, false));
			Check(capped < ordinary && Near(capped, (1000 - priority * 3) * (100d / 9000)) && Near(cappedFans.priorityRaw, priority),
				"connected Fans share the public rate per remaining ordinary head, with priority intent intact");
			Check(Near(OrdinaryFans(9000, (9000, true), .25), ordinary * .25) && Near(cappedFans.priorityRaw, priority)
				&& Near(OrdinaryFans(1000, default, .25), ordinary),
				"the optional release ramp applies to connected ordinary Fans without changing the other demand");
			var cover = Cohort();
			cover.likeHeads = 800;
			float coverIntent = FanAttachment.Demand(cover, 140, 10000, .9, 2, 1, .25, 1, 1,
				rungResponse: true, likeCommitment: 1, contactAwareShare: .5, staggeredPriority: true);
			double coverFans = cover.fanRaw, coverLikes = cover.likeRaw, coverPriority = cover.priorityRaw;
			Check(Near(FanAttachment.Saturate(cover, .5f), coverIntent / 2)
				&& Near(cover.likeRaw, coverLikes / 2) && Near(cover.pending.Values.Sum(), coverFans / 2)
				&& Near(cover.priorityPending.Values.Sum(), coverPriority / 2),
				"song saturation scales ordinary demand and priority intent before either is settled");
			int clearedPriority = (int)cover.priorityRaw;
			int cleared = clearedPriority + 20;
			double before = cover.likePurchased;
			float attributedClock = FanAttachment.SettledAttachmentUnits(cover, cleared, clearedPriority);
			double settled = FanAttachment.Settle(cover, cleared, clearedPriority) + cover.likePurchased - before;
			Check(Near(attributedClock, settled) && settled < cleared,
				"organic clock exclusion equals cleared Likes, ordinary Fans and priority under rationing");
			DemandWithLikes(100, 1, overlap: .5);
			Check(Near(attached.likeRaw, allReached / 2), "overlapping singles share like attention");
			DemandWithLikes(100, 1, response: .12);
			Check(Near(attached.likeRaw, allReached * .12) && attached.anonymousRaw == 100,
				"weak draws reduce like intent while stranger intent is carried through intact");
			DemandWithLikes(100, 1, age: 6);
			Check(Near(attached.likeRaw, allReached / 2), "like intent has a four-week half-life");
			float earlyRamp = ChartSimulator.GetReleaseRampWeight(2, .5f);
			DemandWithLikes(100, 1, ramp: earlyRamp);
			Check(earlyRamp < 1f && Near(attached.likeRaw, allReached * earlyRamp), "like intent follows early retail availability");
			DemandWithLikes(100, 1, age: 27);
			Check(attached.likeRaw == 0, "like intent ends after week 26");
			DemandWithLikes(100, 1);
			FanAttachment.Settle(attached, (attached.likeRaw + attached.anonymousRaw + attached.fanRaw) / 2, 0);
			Check(Near(attached.likePurchased, allReached / 2), "likes deplete only on ordinary cleared purchases");
			attached.likePurchased = 799;
			DemandWithLikes(100, 2);
			Check(Near(attached.likeRaw, allReached / 800), "like intent reads remaining heads and clamps awareness");
			var data = new ArtistFanbaseData { regions = new() { ["test"] = new() { ["Youth"] = 1000 } } };
			ArtistFanbase.Decay(data, 104); Check(Near(ArtistFanbase.Heads(data), 500), "calendar retention uses elapsed weeks");
			ArtistFanbase.Decay(data, 104); Check(Near(ArtistFanbase.Heads(data), 500), "duplicate calendar reads do not decay again");
			var record = new RecordRuntimeData(new Record { recordId = "fan-check", artistId = "fan-act", format = ReleaseFormat.Single,
				releaseDate = new GameDate(1961, 3, 1) }) {
				fanAudience = new() { launchWeek = 60, staggeredPriority = true, regions = new() { ["test"] = full } }
			};
			var opts = SaveGameService.TestJsonOptions;
			var restoredLikes = JsonSerializer.Deserialize<FanReleaseRegion>(JsonSerializer.Serialize(attached, opts), opts);
			Check(restoredLikes.likeHeads == 800 && restoredLikes.knowsOnlyHeads == 1500 && restoredLikes.likePurchased == 799
				&& restoredLikes.likeRaw == 0, "the rung snapshot and depletion survive saves while weekly intent does not");
			string json = JsonSerializer.Serialize(record, opts);
			var restored = JsonSerializer.Deserialize<RecordRuntimeData>(json, opts);
			Check(restored.fanAudience.regions["test"].initial["Youth"] == 600, "record launch cohort survives world JSON");
			Check(restored.fanAudience.regions["test"].purchased.Count == full.purchased.Count, "ownership/depletion survives JSON");
			Check(restored.fanAudience.staggeredPriority, "an in-flight release retains its priority schedule after loading");
			Check(!json.Contains("anonymousRaw") && !json.Contains("pending"), "transient demand attribution is excluded from save state");
			Check(RuntimeRecordSaveData.From(record).ToRuntime().fanAudience.launchWeek == 60, "transfer/player DTO preserves the optional launch pool");
			var act = new SimulatedArtist { artistId = "fan-act", fanbase = data };
			var act2 = JsonSerializer.Deserialize<SimulatedArtist>(JsonSerializer.Serialize(act, opts), opts);
			Check(Near(ArtistFanbase.Heads(act2.fanbase), 500), "artist stock survives world/player JSON");
			FanCellChecks(Check, Near, opts);
			FameClaimChecks(Check, Near, opts);
			FameTransferChecks(Check, Near, opts);
				AudienceLedgerChecks(Check, opts);
				NamedAppealFanChecks(Check);
			CheckFollowupCohorts(Check, Near);
			ArtistFanbase.SetForChecks(false);
			Check(ArtistFanbase.Demand(record, null, .7f, .5f, 123f, null, 0f) == 123f, "off ignores all saved fan state");
			Check(GameRandom.State == rng, "no audience arithmetic consumes global RNG");
			GD.Print($"ARTIST_FANBASE_CHECK passed checks={n}");
		} finally { ArtistFanbase.SetForChecks(false); }
	}

	private static void CheckFollowupCohorts(Action<bool, string> check, Func<double, double, bool> near) {
		GenreMarketV2.Configure(true, Array.Empty<string>());
		NamedAppeal.SetForChecks(true);
		SingleCommercialFit.SetForChecks(2, 0, 1, 1001, hitShare: .2f);
		FanAttachment.Configure(new[] { FanAttachment.Switch, FanAttachment.RungResponseSwitch, FanAttachment.PeakWeekSwitch });
		SongPurchaseSaturation.Configure(new[] { SongPurchaseSaturation.LongCoverMemorySwitch, SongPurchaseSaturation.RecentCoverNoveltySwitch });
		try {
			var place = new MarketRegion { regionId = "test" };
			var cohort = new FanReleaseRegion { initial = new() { ["Youth"] = 1000 }, likeHeads = 800 };
			var single = new RecordRuntimeData(new Record { recordId = "single", artistId = "act", format = ReleaseFormat.Single,
				releaseDate = new GameDate(1960, 1, 1) }) {
				fanAudience = new() { soundContinuity = 1, regions = new() { ["test"] = cohort } }
			};
			for (int age = 1; age <= 26; age++) {
				single.weeksSinceRelease = age - 1;
				ArtistFanbase.PrepareWeek(Array.Empty<SimulatedArtist>(), new[] { single }, new[] { place }, age, 1960);
				single.weeksSinceRelease = age;
				ArtistFanbase.Demand(single, place, 1f, 0f, 0f, null, 1f);
				double expected = (1000 - cohort.priorityRaw) * ArtistFanbase.TrialRate * (2d / 3) * Math.Pow(.5, (age - 1) / 4d);
				check(near(cohort.fanRaw, expected), $"an artist's only single has full attention in week {age}");
			}
			FanAttachment.Demand(cohort, 100, 10000, 1, 0, 1, .25, 1, 1, rungResponse: true,
				staggeredPriority: true, connectedLikeShare: 0, connectedFans: (double.PositiveInfinity, false),
				rates: new(KnowsPerHeadFactor: .0001, 0, 0, 0), fitNeutralRaw: 1000);
			check(near(cohort.likeRaw, 80) && near(cohort.fanRaw, .1 * (1000 - cohort.priorityRaw)),
				"the Knows floor reaches all remaining Likes and Fans after reserving actual priority intent");

			var radio = new SameSongRadioExposure();
			radio.Settle(1, new[] { new SameSongRadioExposure.Version("test", StationFormat.Top40, "song", "original", 1f) });
			radio.Settle(53, Array.Empty<SameSongRadioExposure.Version>());
			float sameFormat = radio.OtherVersionExposure("test", StationFormat.Top40, "song", "cover");
			check(SongPurchaseSaturation.CoverAttachment && sameFormat > 0f
				&& near(radio.OtherVersionExposure("test", StationFormat.RnB, "song", "cover"), .5 * sameFormat)
				&& radio.OtherVersionExposure("test", StationFormat.Top40, "song", "original") == 0f,
				"cover memory retains a year's cross-format exposure from other versions and enables attachment saturation");

			var cover = new Record { recordId = "cover", format = ReleaseFormat.Single, isCover = true };
			var song = CompositionCatalogService.AllSongs.First(s =>
				SingleCommercialFit.SongZ(new Record { songId = s.songId }) > 0d);
			cover.songId = song.songId;
			int? previousChartWeek = song.lastHot100Week;
			try {
				SongPurchaseSaturation.NoteHot100(cover, 10);
				check(SongPurchaseSaturation.RecentCoverAtLaunch(cover, 62) && !SongPurchaseSaturation.RecentCoverAtLaunch(cover, 63),
					"the cover novelty window ends 52 weeks after another recording charted");
				double inherited = SingleCommercialFit.SongZ(cover);
				check(near(SingleCommercialFit.SongZ(cover, recentCoverAtLaunch: true), .25 * inherited),
					"recent covers have less inherited positive song fit for listeners and programmers");
			} finally { song.lastHot100Week = previousChartWeek; }
		} finally {
			SongPurchaseSaturation.Configure(Array.Empty<string>());
			FanAttachment.Configure(Array.Empty<string>());
			NamedAppeal.SetForChecks(false);
		}
	}

	private static void CheckRecentCoverLaunchLift(Action<bool, string> check) {
		var recent = new Record { songSource = SongMaterialSource.CoverRecentHit, songFamiliarityAtRelease = .7f };
		var standard = new Record { songSource = SongMaterialSource.CoverStandard, songFamiliarityAtRelease = .7f,
			standardDurability = .5f };
		var original = new Record { songSource = SongMaterialSource.ExternalProfessional, professionalPolish = .5f };
		(float Awareness, float Radio) Lift(Record record) =>
			(SongLaunchService.GetSongAwarenessLift(record, 1960), SongLaunchService.GetRadioLift(record));
		try {
			SongLaunchService.Configure(Array.Empty<string>());
			var normal = Lift(recent);
			var standardLift = Lift(standard);
			var originalLift = Lift(original);
			SongLaunchService.Configure(new[] { SongLaunchService.RecentCoverNoLaunchLiftSwitch });
			check(normal.Awareness > 0f && normal.Radio > 0f && Lift(recent) == (0f, 0f)
				&& Lift(standard) == standardLift && Lift(original) == originalLift,
				"the recent-cover arm removes both launch lifts only for recent-hit covers");
		} finally {
			SongLaunchService.Configure(SimulationArguments.Get());
		}
	}

	private static void CheckWeeklyRecognition(Action<bool, string> check) {
		var switches = ArtistRecognition.CaptureSwitches();
		try {
			ArtistRecognition.ConfigureForProbe(false, true);
			var artist = new SimulatedArtist();
			var record = new RecordRuntimeData(new Record { recordId = "recognition-check", format = ReleaseFormat.Single }) {
				peakPosition = 5, weeksOnChart = 1, weeksInTopTen = 1
			};
			ArtistRecognitionService.SettleWeeklyChartCredit(artist, record, 1);
			float before = artist.publicRecognition;
			ArtistRecognitionService.SettleWeeklyChartCredit(artist, record, 1);
			check(before > 0 && artist.publicRecognition == before, "weekly recognition pays once per completed week");

			var options = SaveGameService.TestJsonOptions;
			record.chartRecognitionRetainedCredit = .01f;
			var restored = JsonSerializer.Deserialize<RuntimeRecordSaveData>(
				JsonSerializer.Serialize(RuntimeRecordSaveData.From(record), options), options).ToRuntime();
			check(restored.chartRecognitionRetainedCredit == .01f,
				"weekly recognition carried to chart exit survives a save and load");
			var archivedHit = new AlbumTrack { sourceArtistId = "act", lastChartedWeek = 42, peakPosition = 8 };
			var restoredHit = JsonSerializer.Deserialize<AlbumTrack>(JsonSerializer.Serialize(archivedHit, options), options);
			check(restoredHit.sourceArtistId == "act" && restoredHit.lastChartedWeek == 42 &&
				JsonSerializer.Deserialize<AlbumTrack>("{}", options).lastChartedWeek == null,
				"retired hits preserve artist and chart week while older archives can omit them");
			var restoredArtist = new SimulatedArtist { publicRecognition = before };
			foreach (var pair in new[] { (artist, record), (restoredArtist, restored) }) {
				pair.Item2.artistChartRunCompleted = true;
				pair.Item2.weeksOnChart = 2;
				pair.Item2.recognitionTopTenWeeks = 2;
				pair.Item2.recognitionBreakoutRegions.Add("westcoast");
				ArtistRecognitionService.SettleWeeklyChartCredit(pair.Item1, pair.Item2, 3);
			}
			check(artist.publicRecognition > before && artist.publicRecognition == restoredArtist.publicRecognition &&
				restored.chartRecognitionLastSettledWeek == 3, "re-entry resumes paid progress identically after player save/restore");
			var legacy = new RecordRuntimeData { peakPosition = 5, weeksOnChart = 3, weeksInTopTen = 2, artistChartRunCompleted = true };
			before = artist.publicRecognition;
			ArtistRecognitionService.SettleWeeklyChartCredit(artist, legacy, 4);
			check(artist.publicRecognition == before, "a legacy paid run does not pay again");
			legacy.artistChartRunCompleted = false;
			legacy.chartRecognitionRawCredited = null;
			ArtistRecognitionService.SettleWeeklyChartCredit(artist, legacy, 5);
			check(artist.publicRecognition > before, "a legacy unpaid run can settle its surviving evidence");
		}
		finally {
			ArtistRecognition.RestoreSwitches(switches);
		}
	}
	// Fan cells (BandFameRedesignDirective.md §3.1, Phase 1). Relational fixtures; the split is observe-only.
	private static void FanCellChecks(Action<bool, string> Check, Func<double, double, bool> Near, JsonSerializerOptions opts) {
		string[] regions = FanCohorts.Persons1960.Keys.Append("unknown").ToArray();
		foreach (string region in regions) foreach (var segment in SegmentCapacityModel.All) for (int year = 1960; year <= 1969; year++) {
			var mix = FanCohorts.Mix(region, segment.ToString(), year);
			Check(Math.Abs(mix.Sum() - 1) < 1e-12 && mix.All(m => m >= 0), $"cohort split sums to 1 ({region} {segment} {year}): capacities sum to today's");
		}
		Check(FanCohorts.Persons1960.Values.Sum(r => r.Sum()) == 178453864, "cohort persons are the cell table's 178,453,864");
		double Young(string seg, int year, int last) { var m = FanCohorts.Mix("eastcoast", seg, year); return m.Take(last + 1).Sum(); }
		Check(Young("Youth", 1960, 3) > .8, "Youth capacity sits in the cohorts born 1941-60");
		Check(Young("AdultMOR", 1960, 3) < .1, "AdultMOR capacity sits in cohorts born before 1941");
		Check(Young("Youth", 1960, 3) > Young("MainstreamAM", 1960, 3) && Young("MainstreamAM", 1960, 3) > Young("AdultMOR", 1960, 3),
			"Youth is younger than MainstreamAM, which is younger than AdultMOR");
		Check(FanCohorts.Mix("eastcoast", "Youth", 1965)[2] > FanCohorts.Mix("eastcoast", "Youth", 1960)[2],
			"the 1946-50 cohort takes a larger share of Youth as it reaches its teens");
		Check(FanCohorts.Mix("deepsouth", "Youth", 1960)[2] != FanCohorts.Mix("eastcoast", "Youth", 1960)[2], "regions keep their own age structure");
		Check(Near(FanCohorts.ShareAtMost(3, "MainstreamAM", 1960, 18), .8) && FanCohorts.ShareAtMost(2, "Youth", 1960, 18) == 1,
			"the 18-and-under share splits the 1941-45 band by birth year");

		var fans = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = 1000 } } };
		var cell = ArtistFanbase.Cell(fans, "eastcoast", "Youth", 1960);
		var youth = FanCohorts.Mix("eastcoast", "Youth", 1960);
		Check(Near(cell.Sum(), 1000) && cell.Zip(youth).All(p => Near(p.First, 1000 * p.Second)), "a head with no split (old save) takes the capacity mix");
		fans.regions["eastcoast"]["Youth"] = 500; // decay or a voice-change trim
		cell = ArtistFanbase.Cell(fans, "eastcoast", "Youth", 1960);
		Check(Near(cell.Sum(), 500) && Near(cell[3] / cell.Sum(), youth[3]), "a proportional loss keeps the split");
		// Fill the 1941-45 cohort to its capacity: gains then go only to cohorts with headroom.
		double cap = 10000;
		var full = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = cap * youth[3] } } };
		full.cells["eastcoast"] = new() { ["Youth"] = new double[FanCohorts.Count] };
		full.cells["eastcoast"]["Youth"][3] = cap * youth[3];
		double before = cap * youth[3], after = before + 2000;
		ArtistFanbase.SettleCell(full, "eastcoast", "Youth", before, before, 2000, after, cap, 1960);
		full.regions["eastcoast"]["Youth"] = after;
		var v = ArtistFanbase.Cell(full, "eastcoast", "Youth", 1960);
		Check(Near(v.Sum(), after), "a settled change conserves the head");
		Check(Near(v[3], cap * youth[3]), "a cohort at its capacity recruits no one");
		Check(v[2] > 0 && v[4] > 0, "the gain goes to cohorts with headroom");
		// Capacity trim after a gain: the cell matches the trimmed head.
		var trim = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = 900 } } };
		ArtistFanbase.SettleCell(trim, "eastcoast", "Youth", 900, 800, 300, 1000, 1000, 1960);
		trim.regions["eastcoast"]["Youth"] = 1000;
		Check(Near(trim.cells["eastcoast"]["Youth"].Sum(), 1000) && trim.cells["eastcoast"]["Youth"].All(x => x >= 0), "the capacity trim is shared, never negative");
		// A head that left: the cell goes with it.
		trim.regions["eastcoast"].Remove("Youth");
		ArtistFanbase.SyncCells(trim, 1960);
		Check(!trim.cells.ContainsKey("eastcoast"), "a cell whose head is gone is dropped");
		var act = new SimulatedArtist { artistId = "cell-act", fanbase = full };
		var back = JsonSerializer.Deserialize<SimulatedArtist>(JsonSerializer.Serialize(act, opts), opts);
		Check(back.fanbase.cells["eastcoast"]["Youth"].Zip(v).All(p => p.First == p.Second), "fan cells survive world/player JSON");
	}

	// F2 fans' style fit (--named-appeal): the floor where the genre does not reach, 1 in its strongest segment, the second
	// genre at .6, and segment size never enters (the fit reads only the genre's own weights).
	private static void NamedAppealFanChecks(Action<bool, string> Check) {
		NamedAppeal.SetForChecks(true, fanFloor: .25);
		try {
			Check(GenreCatalog.TryGet(Genre.DooWop, out GenreProfile doo) && doo.SegmentWeights.Count > 0, "DooWop has segment weights");
			string strongest = doo.SegmentWeights.OrderByDescending(p => p.Value).First().Key;
			string missing = Enum.GetNames(typeof(AudienceSegment)).FirstOrDefault(g => !doo.SegmentWeights.TryGetValue(g, out float w) || w <= 0);
			Check(Math.Abs(NamedAppeal.FanFit(Genre.DooWop, Genre.DooWop, strongest, 1961) - 1) < 1e-9, "fan fit is 1 in the genre's strongest segment");
			if (missing != null) {
				Check(Math.Abs(NamedAppeal.FanFit(Genre.DooWop, Genre.DooWop, missing, 1961) - .25) < 1e-9, "fan fit is the floor where the genre does not reach");
				double second = NamedAppeal.FanFit(Genre.Country, Genre.DooWop, strongest, 1961);
				Check(second >= .25 + .75 * .6 - 1e-9, "the second genre counts at .6");
			}
			foreach (var p in doo.SegmentWeights) {
				double f = NamedAppeal.FanFit(Genre.DooWop, Genre.DooWop, p.Key, 1961);
				Check(f >= .25 - 1e-9 && f <= 1 + 1e-9, "fan fit stays in [floor, 1]");
			}
		} finally { NamedAppeal.SetForChecks(false); }
	}

	// The audience ledger (GenreRollAndFameHandoff.md, F1). Observe-only: Read must leave every store as it was.
	private static void AudienceLedgerChecks(Action<bool, string> Check, JsonSerializerOptions opts) {
		bool Rel(double x, double y) => Math.Abs(x - y) <= 1e-6 * Math.Max(1, Math.Abs(y));
		var region = new MarketRegion { regionId = "eastcoast", population = 40f, averageIncome = 1f, youthPercentage = .2f, urbanization = .6f };
		var regions = new List<MarketRegion> { region };
		Check(region.GetRecordBuyingPopulation() > 0, "ledger fixture region has buyers");
		Check(AudienceLedger.CohortOf(1958 - (int)AudienceLedger.FollowerJoinAge) == 3 && FanCohorts.Labels[3] == "1941-45",
			"a young follower who joined in 1958 lands in the 1941-45 cohort");
		Check(AudienceLedger.CohortOf(1890) == FanCohorts.Count - 1, "anyone born before 1916 is in the oldest cohort");

		var reach = AudienceLedger.ReachCells(regions, 1960);
		double reachAll = 0; foreach (double x in reach) reachAll += x;
		Check(Rel(reachAll, region.GetRecordBuyingPopulation()), "cell reach sums to the region's record-buying population");

		// Followers only: the young cohort lands in one birth cohort; adults only in cohorts aged 22 and over.
		var fs = new MediaFollowingState { ArtistId = "ledger-a" };
		fs.Regions["eastcoast"] = new FollowingRegion { Young = new() { [1958] = 500f }, Adult = 300f };
		var a = new SimulatedArtist { artistId = "ledger-a", primaryGenre = Genre.TeenPop, publicRecognition = 0f };
		var v = AudienceLedger.Read(a, regions, 1960, reach, fs);
		double young = 0, adultYoung = 0;
		for (int s = 0; s < v.Segments.Length; s++) for (int c = 0; c < FanCohorts.Count; c++) {
			double x = v.Rung[0, s, c, AudienceLedger.Likes];
			if (c == 3) young += x; else if (AudienceLedger.MidAge(c, 1960) < AudienceLedger.AdultFollowerAge) adultYoung += x;
		}
		Check(Rel(v.Total(AudienceLedger.Likes), 800) && Rel(young, 500) && adultYoung == 0,
			"followers are placed whole: young by join year, adults only in cohorts aged 22 and over");
		Check(Rel(v.Total(AudienceLedger.Knows), 800) && v.Total(AudienceLedger.Fan) == 0, "without recognition, knows the name is who likes them");

		// Fans with no stored split, followers and recognition: the read changes nothing and the rungs nest.
		a.publicRecognition = .2f;
		a.fanbase = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = 1000 } } };
		string before = JsonSerializer.Serialize(a, opts) + JsonSerializer.Serialize(fs, opts);
		v = AudienceLedger.Read(a, regions, 1960, reach, fs);
		Check(JsonSerializer.Serialize(a, opts) + JsonSerializer.Serialize(fs, opts) == before && a.fanbase.cells.Count == 0,
			"reading the ledger writes nothing to the act, its fan cells or its following");
		Check(Rel(v.Total(AudienceLedger.Fan), 1000), "the fan rung is the fan heads");
		bool nested = true;
		for (int s = 0; s < v.Segments.Length; s++) for (int c = 0; c < FanCohorts.Count; c++) {
			double k = v.Rung[0, s, c, AudienceLedger.Knows], l = v.Rung[0, s, c, AudienceLedger.Likes], f = v.Rung[0, s, c, AudienceLedger.Fan];
			nested &= v.Rung[0, s, c, AudienceLedger.DieHard] == 0 && f <= l + 1e-9 && l <= k + 1e-9 && k <= reach[0, s, c] * (1 + 1e-9);
		}
		Check(nested, "rungs nest: die-hard 0, fan <= likes <= knows <= reach");
		Check(v.Total(AudienceLedger.Likes) >= 1000 - 1e-6 && v.Total(AudienceLedger.Likes) <= 1800 + 1e-6,
			"likes holds at least the fans and at most fans plus followers");
		Check(v.Total(AudienceLedger.Knows) >= .2 * reachAll * (1 - 1e-6), "with one region, knows the name is at least recognition x reach");
		var inReach = AudienceLedger.InReach(v, regions, Genre.TeenPop, 1960, out double reachIn);
		Check(reachIn > 0 && reachIn <= reachAll * (1 + 1e-9) && inReach[AudienceLedger.Fan] <= v.Total(AudienceLedger.Fan) + 1e-9,
			"in-reach rungs and reach are parts of the totals");
	}

	// Fame claims (BandFameRedesignDirective.md §3.2, §3.4, §4 fixtures). Observe-only: heads never move here.
	private static void FameClaimChecks(Action<bool, string> Check, Func<double, double, bool> Near, JsonSerializerOptions opts) {
		Musician M(string id, bool lead = false, bool leader = false, float presence = .5f, float recognition = 0) =>
			new() { personId = id, firstName = id, lastName = "X", isLeadVocalist = lead, isBandLeader = leader, stagePresence = presence, personalRecognition = recognition };
		SimulatedArtist Act(ArtistType type, params Musician[] members) =>
			new() { artistId = "claims-" + type, type = type, members = members.ToList() };
		// Gain 1,000 heads in one empty cell so the act's claims are its accrual weights.
		SimulatedArtist Gain(SimulatedArtist a) {
			a.fanbase = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = 0 } } };
			ArtistFanbase.SettleCell(a.fanbase, "eastcoast", "Youth", 0, 0, 1000, 1000, 1e6, 1960, a, FameClaims.Weights(a));
			a.fanbase.regions["eastcoast"]["Youth"] = 1000;
			return a;
		}
		double Claim(SimulatedArtist a, string holder) => FameClaims.ActClaims(a.fanbase).GetValueOrDefault(holder);
		double Sum(SimulatedArtist a, int c) => a.fanbase.claims["eastcoast"]["Youth"].Values.Sum(v => v[c]);

		var band = Gain(Act(ArtistType.Band, M("b1"), M("b2"), M("b3"), M("b4")));
		Check(FameClaims.Tracks(band, band.fanbase) && !FameClaims.Tracks(Act(ArtistType.SoloMale, M("s1")), null), "group acts are tracked, solo acts are not");
		Check(Near(Claim(band, FameClaims.Unit), .40) && Near(Claim(band, "m:b1"), .1125), "a self-contained band: unit high, even members");
		var cell = band.fanbase.cells["eastcoast"]["Youth"];
		Check(Enumerable.Range(0, FanCohorts.Count).All(c => Math.Abs(Sum(band, c) - cell[c]) < 1e-9), "claims sum to the cell in every cohort");
		var voice = Gain(Act(ArtistType.VocalGroup, M("v1", lead: true, presence: .9f), M("v2", presence: .2f), M("v3", presence: .2f), M("v4", presence: .2f)));
		Check(Claim(voice, "m:v1") > 2 * Claim(voice, "m:v2"), "the voice of the act claims far more than a background singer");
		var named = Act(ArtistType.VocalGroup, M("n1", lead: true), M("n2"), M("n3"), M("n4")); named.manager = ManagerArchetype.Svengali;
		Gain(named);
		Check(Claim(named, FameClaims.Name) > Claim(named, FameClaims.Unit) && Claim(named, FameClaims.Name) > Claim(named, "m:n1"), "a name-owned act's name holds the most");
		var leader = Act(ArtistType.Band, M("l1", leader: true, lead: true), M("l2", presence: .3f), M("l3", presence: .3f)); leader.instrumentalPerformance = true;
		Gain(leader);
		Check(Claim(leader, "m:l1") > 4 * Claim(leader, "m:l2"), "leader-and-sidemen: the leader high, sidemen low");

		// Departures (§3.4 steps 1 and 4).
		FameClaims.Departure seen = null;
		void Saw(FameClaims.Departure d) => seen = d;
		FameClaims.OnDeparture += Saw;
		try {
			double unit = Claim(band, FameClaims.Unit), leaver = Claim(band, "m:b4");
			FameClaims.OnMemberLeft(band, band.members[3], "Fired", 1961);
			Check(seen != null && Near(seen.LeaverClaim, leaver) && Near(seen.UnitBreak, .25), "a four-piece's evenly visible leaver breaks a quarter of the unit");
			Check(Claim(band, "m:b4") == 0 && Enumerable.Range(0, FanCohorts.Count).All(c => Math.Abs(Sum(band, c) - cell[c]) < 1e-9),
				"the leaver's claim leaves; the remaining claims renormalise to the cell");
			Check(Near(Claim(band, FameClaims.Unit), .75 * unit / (1 - leaver - .25 * unit)) && Claim(band, FameClaims.Unit) < unit,
				"the unit keeps three quarters of its mass, renormalised: its share falls");
			var duo = Gain(Act(ArtistType.Duo, M("d1", lead: true), M("d2", lead: true)));
			FameClaims.OnMemberLeft(duo, duo.members[1], "Acrimony", 1961);
			Check(seen.UnitBreak == 1 && Claim(duo, FameClaims.Unit) == 0 && seen.UnitClaim + seen.LeaverClaim > .5, "a duo's split breaks all of its unit, more than half its audience");
			FameClaims.OnMemberLeft(voice, voice.members[0], "SoloCareer", 1961);
			double voiceLeaver = seen.LeaverClaim, voiceBreak = seen.UnitBreak;
			var even = Gain(Act(ArtistType.VocalGroup, M("e1", lead: true, presence: .9f), M("e2", lead: true, presence: .9f), M("e3", presence: .2f), M("e4", presence: .2f)));
			FameClaims.OnMemberLeft(even, even.members[0], "SoloCareer", 1961);
			Check(voiceLeaver > leaver && voiceBreak > .25 && seen.UnitBreak > .25, "a lead (or one of two co-leads) takes more than an evenly visible member");
			// A cohort held by the leaver alone reseeds without the leaver.
			var alone = Gain(Act(ArtistType.Band, M("a1"), M("a2"), M("a3")));
			foreach (var v in alone.fanbase.claims["eastcoast"]["Youth"]) if (v.Key != "m:a1") Array.Clear(v.Value);
			FameClaims.OnMemberLeft(alone, alone.members[0], "Fired", 1961);
			Check(Claim(alone, "m:a1") == 0 && Near(FameClaims.ActClaims(alone.fanbase).Values.Sum(), 1), "a cohort the leaver held alone reseeds without them");
		} finally { FameClaims.OnDeparture -= Saw; }

		// Migration: heads with no claims (an old save) split members by their recognition.
		var old = Act(ArtistType.Band, M("o1", recognition: .30f), M("o2", recognition: .05f), M("o3", recognition: .05f));
		old.fanbase = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = 500 } } };
		ArtistFanbase.SyncCells(old.fanbase, 1960);
		FameClaims.Sync(old, old.fanbase);
		Check(Claim(old, "m:o1") > 4 * Claim(old, "m:o2") && Near(Claim(old, FameClaims.Unit), .40), "an old save's members split by recognition, once");
		double before = Claim(old, "m:o1");
		old.members[1].personalRecognition = .9f; FameClaims.Sync(old, old.fanbase);
		Check(Claim(old, "m:o1") == before, "claims are state: later recognition does not rewrite them");
		var back = JsonSerializer.Deserialize<SimulatedArtist>(JsonSerializer.Serialize(band, opts), opts);
		Check(back.fanbase.claims["eastcoast"]["Youth"].Keys.SequenceEqual(band.fanbase.claims["eastcoast"]["Youth"].Keys) &&
			Near(FameClaims.ActClaims(back.fanbase)[FameClaims.Unit], Claim(band, FameClaims.Unit)), "claims survive world/player JSON");
		Check(!JsonSerializer.Serialize(new ArtistFanbaseData(), opts).Contains("claims"), "solo acts write no claims");
		// Copied hit dates age without wrapping: the unset and never-hit sentinels stay put, real dates move back.
		Check(HitActHype.AgeClock(HitActHype.Unset, 30) == HitActHype.Unset && HitActHype.AgeClock(HitActHype.NeverHit, 30) == HitActHype.NeverHit &&
			HitActHype.AgeClock(HitActCadence.Unset, 30) == HitActCadence.Unset && HitActHype.AgeClock(SeniorCooling.Unset, 30) == SeniorCooling.Unset &&
			HitActHype.AgeClock(40, 30) == 10 && HitActHype.AgeClock(-200, 30) == -230, "hit clocks age without wrapping their sentinels");
	}

	// --fame-claims (BandFameRedesignDirective.md §3.3-3.7, §4 conservation and fixtures). Heads move here.
	private static void FameTransferChecks(Action<bool, string> Check, Func<double, double, bool> Near, JsonSerializerOptions opts) {
		Musician M(string id, bool lead = false, bool leader = false, float presence = .5f) =>
			new() { personId = id, firstName = id, lastName = "X", isLeadVocalist = lead, isBandLeader = leader, stagePresence = presence, isActive = true };
		SimulatedArtist Act(string id, ArtistType type, params Musician[] members) =>
			new() { artistId = id, type = type, members = members.ToList(), publicRecognition = .5f, culturalStanding = .4f, reputation = .6f, momentum = .3f };
		SimulatedArtist Gain(SimulatedArtist a, double heads = 1000) {
			a.fanbase = new ArtistFanbaseData { regions = new() { ["eastcoast"] = new() { ["Youth"] = 0 } } };
			ArtistFanbase.SettleCell(a.fanbase, "eastcoast", "Youth", 0, 0, heads, heads, 1e6, 1960, a, FameClaims.Weights(a));
			a.fanbase.regions["eastcoast"]["Youth"] = heads;
			return a;
		}
		double Heads(SimulatedArtist a) => ArtistFanbase.Heads(a.fanbase);
		var seen = new List<FameClaims.Departure>();
		void Saw(FameClaims.Departure d) => seen.Add(d);
		bool Conserved(FameClaims.Departure d) => Near(d.Before + d.Overlap, d.Kept + (d.Moves ? d.Moved : 0) + d.Lost) &&
			d.Overlap <= Math.Min(d.Kept, d.Moved) + 1e-9 && d.Overlap >= Math.Max(0, d.Kept + d.Moved - d.Before) - 1e-9 && d.Lost >= -1e-9;
		FameClaims.SetForChecks(true);
		FameClaims.OnDeparture += Saw;
		try {
			// A four-piece's evenly visible member: the act keeps 1 - u b - m (1 - σ); φ m follows into escrow.
			var band = Gain(Act("ft-band", ArtistType.Band, M("b1"), M("b2"), M("b3"), M("b4")));
			var (stay, follow) = FameClaims.Rates(LineupConstitution.Band);
			double m4 = FameClaims.ActClaims(band.fanbase)["m:b4"], u = FameClaims.ActClaims(band.fanbase)[FameClaims.Unit];
			var b4 = band.members[3];
			FameClaims.OnMemberLeft(band, b4, "SoloCareer", 1961);
			var d = seen.Last();
			Check(Near(Heads(band), 1000 * (1 - .25 * u - m4 * (1 - stay))) && Near(ArtistFanbase.Heads(b4.portableFame.fans), 1000 * follow * m4),
				"transfer: the act keeps its two chances' stay share; the leaver's followers go to escrow");
			Check(Conserved(d) && d.Lost > 0, "transfer conserves: before + overlap = kept + moved + lost, overlap inside its bounds");
			var cell = band.fanbase.cells["eastcoast"]["Youth"];
			Check(Near(cell.Sum(), Heads(band)) && Enumerable.Range(0, FanCohorts.Count).All(c =>
				Math.Abs(band.fanbase.claims["eastcoast"]["Youth"].Values.Sum(v => v[c]) - cell[c]) < 1e-9), "after a transfer cells and claims still balance");
			Check(Near(band.publicRecognition, .5 * (1 - m4 - .25 * u)) && b4.personalRecognition <= m4 * .5 + 1e-6 && b4.personalRecognition > 0 &&
				Near(band.reputation, .6), "awareness: the act keeps its kept claims, the leaver gets at most theirs; quality is not divided");
			// The escrow lands on a solo act: all heads, quality weighted by the leaver's member share, no hit dates below the floor.
			var solo = Act("ft-solo", ArtistType.SoloMale, b4); solo.reputation = 0; solo.momentum = 0;
			double share = b4.portableFame.memberShare, escrowed = ArtistFanbase.Heads(b4.portableFame.fans);
			FameClaims.OnJoined(b4, solo, 1961);
			Check(b4.portableFame == null && Near(Heads(solo), escrowed) && solo.fanbase.claims == null && Near(solo.reputation, .6 * share),
				"a solo act takes all of its escrow; reputation is the audience-weighted mean");
			// Escrow decays at the fanbase half-life while its person has no act.
			var c2 = band.members[2];
			FameClaims.OnMemberLeft(band, c2, "Acrimony", 1961);
			double held = ArtistFanbase.Heads(c2.portableFame.fans);
			c2.portableFame.sinceWeek -= 104; c2.portableFame.fans.lastDecayWeek -= 104;
			var solo2 = Act("ft-solo2", ArtistType.SoloMale, c2);
			FameClaims.OnJoined(c2, solo2, 1963);
			Check(Near(Heads(solo2), held / 2), "escrow halves over one half-life of inactivity");
			// The voice of the act takes most; a name-owned act keeps most; a duo loses all of its unit.
			var voice = Gain(Act("ft-voice", ArtistType.VocalGroup, M("v1", lead: true, presence: .9f), M("v2", presence: .2f), M("v3", presence: .2f), M("v4", presence: .2f)));
			FameClaims.OnMemberLeft(voice, voice.members[0], "SoloCareer", 1961);
			double voiceMoved = seen.Last().Moved, voiceKept = Heads(voice);
			var named = Act("ft-named", ArtistType.VocalGroup, M("n1", lead: true, presence: .9f), M("n2", presence: .2f), M("n3", presence: .2f), M("n4", presence: .2f));
			named.manager = ManagerArchetype.Svengali; Gain(named);
			FameClaims.OnMemberLeft(named, named.members[0], "SoloCareer", 1961);
			Check(voiceMoved > 67.5 * 1.5 && Heads(named) > voiceKept && Heads(named) > 800 && seen.Last().Moved < voiceMoved,
				"the voice of a self-contained group takes more than an even member; a name-owned act keeps most of it");
			var duo = Gain(Act("ft-duo", ArtistType.Duo, M("d1", lead: true), M("d2", lead: true)));
			FameClaims.OnMemberLeft(duo, duo.members[1], "Acrimony", 1961);
			Check(Heads(duo) < 500 && Conserved(seen.Last()), "a duo losing one member loses more than half its audience");
			// A death moves nothing into escrow: the leaver's followers are booked lost.
			var dead = Gain(Act("ft-dead", ArtistType.Band, M("x1"), M("x2"), M("x3")));
			var x1 = dead.members[0]; x1.lifeState = MemberLifeState.Deceased;
			FameClaims.OnMemberLeft(dead, x1, "Death", 1961);
			Check(x1.portableFame == null && !seen.Last().Moves && Conserved(seen.Last()), "a death escrows nothing; its followers are lost");
			// A joiner with escrow takes a brought claim and takes those fans back out on leaving.
			var host = Gain(Act("ft-host", ArtistType.Band, M("h1"), M("h2"), M("h3")));
			var j = M("j1");
			j.portableFame = new PortableFame { fans = new ArtistFanbaseData() };
			j.portableFame.fans.regions["eastcoast"] = new() { ["Youth"] = 500 };
			ArtistFanbase.SyncCells(j.portableFame.fans, 1960);
			host.members.Add(j);
			FameClaims.OnJoined(j, host, 1961);
			Check(Near(Heads(host), 1500) && Near(FameClaims.ActClaims(host.fanbase)["m:j1"], 500d / 1500), "a joiner's brought fans land as their claim");
			FameClaims.OnMemberLeft(host, j, "SoloCareer", 1962);
			Check(Near(ArtistFanbase.Heads(j.portableFame.fans), FameClaims.Rates(LineupConstitution.Band).Follow * 500), "a joiner who leaves takes their brought fans back out");
			// The act ends as one event: members' followers to escrow, name and unit lost, nothing orphaned.
			seen.Clear();
			var ends = Gain(Act("ft-end", ArtistType.Band, M("e1", lead: true), M("e2"), M("e3")));
			FameClaims.OnActEnd(ends, 1962);
			double escrows = ends.members.Sum(x => ArtistFanbase.Heads(x.portableFame.fans));
			Check(Heads(ends) == 0 && ends.fanbase.endSettled && Near(seen.Sum(x => x.Before), 1000) &&
				Near(seen.Sum(x => x.Lost) + escrows, 1000) && escrows > 0 && escrows < 1000, "an act's end moves members' followers to escrow and loses the rest, once");
			int count = seen.Count;
			FameClaims.OnMemberLeft(ends, ends.members[0], "Dissolution", 1962);
			Check(seen.Count == count, "after the end, the members' dissolution departures move nothing");
			Check(JsonSerializer.Deserialize<Musician>(JsonSerializer.Serialize(ends.members[0], opts), opts).portableFame?.fans.regions.Count > 0 &&
				!JsonSerializer.Serialize(M("z"), opts).Contains("portableFame"), "escrow survives JSON; a person without one writes none");
		} finally { FameClaims.OnDeparture -= Saw; FameClaims.SetForChecks(false); }
	}

	public static void CheckLiveState() {
		if (!ArtistFanbase.Enabled) return;
		var artists = ArtistManager.Instance.GetAllArtists().Where(a => a.fanbase != null).ToArray();
		var records = ChartManager.Instance.GetAllRecords().Where(r => r.fanAudience != null).ToArray();
		if (!artists.Any(a => a.fanbase.recruitedHeads > 0) || !records.Any(r => r.fanAudience.regions.Count > 0))
			throw new InvalidOperationException("Fanbase round trip has no acquired audience/launch snapshot.");
		if (artists.Any(a => a.fanbase.regions.Values.Any(r => r.Values.Any(v => !double.IsFinite(v) || v < 0))) ||
			records.Any(r => r.fanAudience.regions.Values.Any(c => c.purchased.Any(p => p.Value < 0 || p.Value > c.initial[p.Key] + .0001))))
			throw new InvalidOperationException("Invalid audience or title depletion state.");
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		foreach (var artist in artists) {
			ArtistFanbase.SyncCells(artist.fanbase, year);
			foreach (var region in artist.fanbase.regions) foreach (var segment in region.Value)
				if (Math.Abs(artist.fanbase.cells[region.Key][segment.Key].Sum() - segment.Value) > 1e-6 * Math.Max(1, segment.Value) ||
					artist.fanbase.cells[region.Key][segment.Key].Any(x => !double.IsFinite(x) || x < 0))
					throw new InvalidOperationException("Fan cell balance: " + artist.artistId + " " + region.Key + " " + segment.Key);
		}
		GD.Print($"ARTIST_FANBASE_LIVE passed artists={artists.Length} launches={records.Length} heads={artists.Sum(a => ArtistFanbase.Heads(a.fanbase)):F0}");
	}
}
