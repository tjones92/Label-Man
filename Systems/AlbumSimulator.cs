using Godot;

public static class AlbumSimulator {
	// LP-RATIO RECALIBRATION (2026-08): 0.022 -> 0.045. Albums converted at ~0.17x the single rate
	// early, compounding the pool suppression to ~1.4% album units. Raised toward the single's
	// BASE_PURCHASE_RATE (0.07) but deliberately kept below it -- an LP is a considered, ~4.5x-priced
	// purchase, so a lower per-exposure rate than a single is correct.
	// EARLY-ERA UNITS LEVER (2026-08): 0.045 -> 0.080 -> 0.095. Early years are album-demand-bound below
	// the channel. BasePurchaseRate lives ONLY in realized sales, not the creation prior, so it lifts
	// early units without re-inflating album creation; late years stay channel-capped (inert there).
	// Key finding: BPR SATURATES on its own (~27% at 1960) because the top sellers exhaust their
	// per-record penetration against the buyer pool. It only regains traction once the pool is relieved
	// by GetAlbumPurchaseWillingness (MarketRegion.cs) -- the two levers bind in sequence. Final config:
	// willingness base 0.70 + BPR 0.095 lands 1960 at 29.8% (decade-validated); 1963/1969 unchanged at
	// 40.8/54.7 (channel-bound, match the author target curve). See D7SimRuntimeOptimizationHandoff §4.
	private const float BasePurchaseRate = 0.095f;
	// NORMAL-ALBUM CATALOG DECAY (2026-08, D7 soundtrack subsystem, phase 2): decade31 gave EVERY
	// album a uniform ~41wk median chart life; the author's shape is 12-18wk for normal albums with
	// the long 40-60wk tail reserved for soundtracks/evergreens. Tighten normal decay: start it early
	// (week 8, not 26) and decay steeply (0.92/wk) so the median lands ~15wk and a thin 40+wk tail
	// remains. Soundtracks branch away from this (SoundtrackCatalog* below) and, once the box-office
	// demand curve lands (phase 4), replace catalog decay entirely for AlbumFormat.Soundtrack.
	// 0.92 -> 0.93: the two-seed decade run landed the normal-album median at 11wk, just below the
	// 12-18wk band. Easing the weekly decay ~1pt lifts the median ~1-2wk back into band without
	// re-growing the long tail (see D7SoundtrackCastAlbumHandoff.md §1, §3.3, §4).
	internal const float CatalogDecayStartWeeks = 8f;
	// Soundtrack/evergreen long tail: the old uniform-album constants, now reserved for the format
	// that historically earned the 40-60wk (multi-year) run. Placeholder until the phase-4 box-office
	// trajectory replaces flat decay for soundtracks; StageCast wants an even slower decay than this.
	private const float SoundtrackCatalogDecayStartWeeks = 26f;
	private const float SoundtrackCatalogWeeklyDecay = 0.985f;

	public static void UpdateAlbum(RecordRuntimeData record, AILabel label, float artistHeat, float substitutionPropensity) {
		RecordRuntimeData linkedPromo = string.IsNullOrEmpty(record.linkedPromoSingleId)
			? null
			: ChartManager.Instance?.GetRecordRuntimeData(record.linkedPromoSingleId);
		float singleHeat = linkedPromo != null ? Mathf.Clamp(linkedPromo.radioHeat, 0f, 1f) : 0f;
		record.linkedPromoRuntimeActive = linkedPromo != null;
		// A later commercial cut can also substitute for this LP. It earns no
		// advance launch bonus; use the strongest active linked exposure, bounded
		// by the same demand fraction as the original advance mechanism.
		if (AlbumReleasePractice.IsLive && record.baseRecord.album?.postAlbumSingleIds != null)
			foreach (string id in record.baseRecord.album.postAlbumSingleIds) {
				RecordRuntimeData cut = ChartManager.Instance?.GetRecordRuntimeData(id);
				if (cut == null) continue;
				record.linkedPromoRuntimeActive = true;
				singleHeat = Mathf.Max(singleHeat, Mathf.Clamp(cut.radioHeat, 0f, 1f));
			}
		record.linkedPromoSingleHeat = singleHeat;
		// --lp-hit-life-top / -share: a held LP's decay clock stops this week (last week's chart and units). Off: not read.
		if (LpHitLife.Enabled) LpHitLife.Advance(record, CatalogDecayStartWeeks);
		record.albumSubstitutionPropensity = substitutionPropensity;
		record.cannibalizationSuppression = Mathf.Clamp(CompetitorManager.Instance?.CannibalizationStrength ?? 0f, 0f, 1f)
			* singleHeat * substitutionPropensity;
		float appeal = record.GetQuality();
		record.artistHeat = artistHeat;
		float campaign = ChartSimulator.GetCampaignImpact(label);
		if (LabelReleaseProgramme.CapacityEnabled) campaign *= CompetitorManager.Instance?.ProgrammePushFactor(record) ?? 1f;
		float campaignAge = record.weeksSinceRelease <= 4 ? 1f : record.weeksSinceRelease <= 12 ? 0.45f : 0.12f;
		// --lp-floor-probe=tail: the campaign ends after week 12. Off: not read.
		if (LpFloorProbe.Enabled && record.weeksSinceRelease > 12 && LpFloorProbe.Tail(record.baseRecord.artistId)) campaignAge = 0f;
		record.currentLabelPush = campaign * campaignAge;
		record.totalLabelInvestment += record.currentLabelPush;
		int chartPosition = AlbumChartBlend.DemandPosition(record);
		float chartDiscovery = chartPosition > 0 ? Mathf.Clamp((201f - chartPosition) / 200f, 0f, 1f) * 0.025f : 0f;
		float unconditional = 0.004f + appeal * 0.012f;
		// --lp-earned-discovery: an act nobody knows keeps only a share of the unconditional term. Off: never read.
		if (LpEarnedDiscovery.Enabled && !string.IsNullOrEmpty(record.baseRecord.artistId))
			unconditional *= LpEarnedDiscovery.Factor(artistHeat,
				ArtistManager.Instance?.GetArtist(record.baseRecord.artistId)?.GetNewReleaseAwarenessBonus() ?? 0f);
		// --lp-demand-scale-known: this week's Known for the store scale. Off: never computed.
		if (LpDemandCalibration.KnownWeighted) record.lpScaleKnown = CalculateLpScaleKnown(record, artistHeat);
		float pushRate = record.currentLabelPush * 0.03f;
		// --lp-floor-probe=push: label push grows no awareness on an act's LP. Off: not read.
		if (LpFloorProbe.Enabled && LpFloorProbe.Push(record.baseRecord.artistId)) pushRate = 0f;
		// --lp-label-standing=push: push grows awareness in proportion to the act's standing. Off: not read.
		if (LpLabelStanding.Enabled) pushRate *= LpLabelStanding.Push(record);
		float organicRate = unconditional + artistHeat * 0.008f + pushRate + chartDiscovery;
		float organic = organicRate * (1f - record.awareness);
		record.awareness = Mathf.Clamp(record.awareness + organic, 0f, 1f);
		// A5 counterfactual: the same headroom-proportional growth from the bonus-free start.
		if (record.promoShadowAwareness is float shadow)
			record.promoShadowAwareness = Mathf.Clamp(shadow + organicRate * (1f - shadow), 0f, 1f);
		float appealTalk = Mathf.Pow(appeal, 2f) * 0.62f;
		// --lp-buyer-word-of-mouth: talk comes from people who bought it. Off: not read.
		if (LpBuyerWordOfMouth.Enabled) appealTalk *= LpBuyerWordOfMouth.Reach(record.totalUnitsSold);
		float targetWom = appealTalk + record.momentum * 0.25f;
		record.wordOfMouth = Mathf.Lerp(record.wordOfMouth, Mathf.Max(0f, targetWom), 0.12f);
		// Album demand is not radio-led; retain only a small promotional proxy.
		record.radioHeat = Mathf.Lerp(record.radioHeat, 0.05f * campaign, 0.18f);
	}

	public static int CalculateRegionalSales(RecordRuntimeData record, MarketRegion region, RegionalRecordData data, int year, int month, bool liveTick, AILabel label) {
		float appeal = record.GetQuality();
		float appealPow = Mathf.Pow(appeal, 2.5f);
		Album album = record.baseRecord.album;
		float catalogDecayMultiplier = LpHitLife.Enabled
			? GetAlbumTimeDecayMultiplier(album, record.weeksSinceRelease, month, LpHitLife.DecayAge(record, record.weeksSinceRelease))
			: GetAlbumTimeDecayMultiplier(album, record.weeksSinceRelease, month);
		float seasonality = MarketSeasonality.GetAlbumSalesMultiplier(year, month, liveTick);
		float momentum = ChartManager.Instance?.GetGenreMomentum(record.baseRecord.primaryGenre) ?? 0f;
		return CalculateRegionalSalesHoisted(record, region, data, year, month, liveTick, label,
			appealPow, catalogDecayMultiplier, seasonality, AlbumModel.GetAlbumEraWeight(year), momentum);
	}

	internal static int CalculateRegionalSalesHoisted(RecordRuntimeData record, MarketRegion region, RegionalRecordData data,
		int year, int month, bool liveTick, AILabel label,
		float appealPow, float catalogDecayMultiplier, float seasonality, float albumEraWeight, float momentum) {
		Album album = record.baseRecord.album;
		bool genreMarketLive = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true;
		// Soundtracks bypass genre-bound album demand for a demographic (adult/family) buyer pool, so a
		// small-genre soundtrack (SurfRock beach film, TradPop/Comedy cast album) can still chart.
		float buyerPool = album?.albumFormat == AlbumFormat.Soundtrack && album.externalMedia != null
			? region.GetSoundtrackAlbumMarketSize(album.externalMedia, year)
			: genreMarketLive
				? region.GetAlbumMarketSizeLive(record.baseRecord.primaryGenre, year, momentum, region.GetAlbumPurchaseWillingness(year))
				: region.GetAlbumMarketSize(record.baseRecord.primaryGenre, year);
		// --hit-package-demand: a hits package also sells to the buyers of the singles it carries. Off: not read.
		// --act-lp-audience: the act's recent singles buyers; the larger of that and the hit-package term, so they count once. Off: not read.
		if (ActLpAudience.Enabled) {
			float hitPackage = HitPackageDemand.Enabled ? HitPackageDemand.RegionalBuyers(album, region, record.baseRecord.primaryGenre, year) : 0f;
			float actBuyers = ActLpAudience.RegionalBuyers(record, region, year);
			buyerPool += Mathf.Max(hitPackage, actBuyers);
			// --act-lp-audience-net-credit: the increment's share of the pool, for the act's net career read. Off: not written.
			if (ActLpAudience.NetCredit)
				data.albumActAudienceShareThisWeek = buyerPool > 0f ? ActLpAudience.Increment(hitPackage, actBuyers) / buyerPool : 0f;
		}
		else if (HitPackageDemand.Enabled) buyerPool += HitPackageDemand.RegionalBuyers(album, region, record.baseRecord.primaryGenre, year);
		// --soundtrack-pool-breadth: a wider, slower soundtrack audience (conversion divided below). Off: not read.
		bool broadSoundtrack = SoundtrackPoolBreadth.Enabled && album?.albumFormat == AlbumFormat.Soundtrack && album.externalMedia != null;
		if (broadSoundtrack) buyerPool *= SoundtrackPoolBreadth.Breadth;
		float awareness = record.awareness * 0.45f + data.awareness * 0.55f;
		int floorPosition = AlbumChartBlend.DemandPosition(record);
		if (floorPosition > 0 && floorPosition <= 10) awareness = Mathf.Max(awareness, 0.48f);
		else if (floorPosition > 0 && floorPosition <= 40) awareness = Mathf.Max(awareness, 0.30f);

		int regionalCumulativeUnitsBeforeSale = data.unitsSoldTotal;
		float observedPenetration = regionalCumulativeUnitsBeforeSale / Mathf.Max(1f, buyerPool);
		float penetration = CalculateEffectiveRegionalPenetration(data, regionalCumulativeUnitsBeforeSale, buyerPool, genreMarketLive);
		if (BudgetLpChannel.Enabled) {
			double purchases = regionalCumulativeUnitsBeforeSale + (double)BudgetLpChannel.SourcePurchases(record.baseRecord.recordId, region.regionId)
				+ (RackJobberChannel.SharedExhaustion ? data.rackUnitsTotal : data.rackStoreBuyerUnitsTotal) + data.fanDisplacedBuyerUnitsTotal;
			penetration = Mathf.Max(penetration, (float)(purchases / Mathf.Max(1f, buyerPool)));
			if (genreMarketLive) data.albumPeakEffectivePenetration = Mathf.Max(data.albumPeakEffectivePenetration, penetration);
		}
		// --soundtrack-hit-tail: a top-10 soundtrack's audience renews (after the ratchet, so it stays in pool terms). Off: 1.
		if (SoundtrackHitTail.Enabled) penetration /= SoundtrackHitTail.Renewal(record);
		// --lp-hit-life-renewal: the same renewal for an artist LP that peaked at the bar. Off: not read.
		if (LpHitLife.StoreRenewalEnabled) penetration /= LpHitLife.Renewal(record);
		float exhaustion = CalculateAlbumExhaustion(penetration);
		float conversion = BasePurchaseRate * appealPow * exhaustion;
		conversion *= (LpFloorProbe.Enabled && LpFloorProbe.Wom(record.baseRecord.artistId) ? 0f : 0.72f) + record.wordOfMouth * 0.45f;
		conversion *= 0.85f + Mathf.Max(0f, data.sentiment) * 0.25f;
		conversion *= 1f + albumEraWeight * (album?.packaging ?? 0f) * 0.12f;
		conversion *= record.weeksSinceRelease switch { <= 2 => 0.72f, <= 6 => 1.05f, <= 12 => 1f, _ => 0.92f };
		conversion *= catalogDecayMultiplier;
		conversion *= seasonality;
		float formatTilt = GenreAcceptanceService.GetLiveFormatMultiplier(record.baseRecord.primaryGenre,
			record.baseRecord.secondaryGenre, ReleaseFormat.Album, year,
			region.GetAlbumOpportunityWeight(record.baseRecord.primaryGenre, year, genreMarketLive), genreMarketLive);
		// --soundtrack-format-tilt: a soundtrack's pool bypasses its mapped genre, so it takes F, not that genre's tilt. Off: not read.
		if (SoundtrackFormatTilt.Enabled && album?.albumFormat == AlbumFormat.Soundtrack && album.externalMedia != null)
			formatTilt = SoundtrackFormatTilt.Tilt;
		conversion *= formatTilt;
		conversion *= 1f - region.distribution.difficulty * 0.25f;
		if (genreMarketLive) {
			float tierScale = LpFloorProbe.Enabled && LpFloorProbe.Tier(record.baseRecord.artistId) ? 1f
				: LpLabelDemandParity.Apply(GetLiveLabelDemandScale(label?.tier));
			// --lp-label-standing=tier: the tier premium above 1 by the act's standing. Off: not read.
			conversion *= LpLabelStanding.Enabled ? LpLabelStanding.Tier(record, tierScale) : tierScale;
		}
		else if (label?.tier == LabelTier.Major) conversion *= 0.72f;
		else if (label?.tier == LabelTier.MidTier) conversion *= 0.88f;
		// --lp-reception-sigma: how dealers and buyers took to this title (mean-preserving, keyed). Off: not read.
		if (LpReception.Enabled) conversion *= LpReception.Factor(record);
		if (broadSoundtrack) conversion /= SoundtrackPoolBreadth.Breadth;

		float known = LpScaleKnown(record);
		float rawDemandBeforeCannibalization = CalculateRawDemandBeforeCannibalization(buyerPool, awareness, conversion, known);
		float rawSales = rawDemandBeforeCannibalization * (1f - record.cannibalizationSuppression);
		data.albumBuyerPoolThisWeek = buyerPool;
		data.albumAwarenessThisWeek = awareness;
		data.albumObservedPenetrationThisWeek = observedPenetration;
		data.albumEffectivePenetrationThisWeek = penetration;
		data.albumExhaustionThisWeek = exhaustion;
		data.albumCatalogDecayMultiplierThisWeek = catalogDecayMultiplier;
		data.albumFormatTiltThisWeek = formatTilt;
		data.albumConversionThisWeek = LpDemandCalibration.ApplyStore(conversion, known);
		data.albumRawDemandBeforeCannibalizationThisWeek = rawDemandBeforeCannibalization;
		data.albumRawDemandAfterCannibalizationThisWeek = rawSales;
		data.albumUnitsInStoresBeforeSaleThisWeek = data.unitsInStores;
		record.rawAlbumDemandBeforeCannibalization += rawDemandBeforeCannibalization;
		record.suppressedAlbumDemand += rawDemandBeforeCannibalization - rawSales;
		if (record.linkedPromoRuntimeActive) record.albumDemandWithActiveLinkedPromo += rawDemandBeforeCannibalization;
		else record.albumDemandWithInactiveLinkedPromo += rawDemandBeforeCannibalization;
		record.albumDemandWeightedSingleHeat += rawDemandBeforeCannibalization * record.linkedPromoSingleHeat;
		record.albumDemandWeightedSubstitutionPropensity += rawDemandBeforeCannibalization * record.albumSubstitutionPropensity;
		record.albumDemandWeightedSuppression += rawDemandBeforeCannibalization * record.cannibalizationSuppression;
		if (record.promoShadowDemand.HasValue)
			record.promoShadowDemand += CalculateRawDemandBeforeCannibalization(buyerPool,
				CalculatePromoShadowAwareness(record, data), conversion, known);
		data.rawDemandThisWeek = rawSales;
		data.unitsBackordered = Mathf.RoundToInt(data.unitsBackordered * 0.55f);
		if (data.unitsInStores < rawSales) {
			data.unitsBackordered += Mathf.RoundToInt(rawSales - data.unitsInStores);
			rawSales = data.unitsInStores;
		}
		float capacity = (region.distribution.recordStoreCount * 130f + region.distribution.departmentStoreCount * 300f) * region.distribution.inventoryDepth
			* CensusPopulation.EconomicScale;
		rawSales = Mathf.Min(rawSales, capacity) * RegionalSalesRandom.Multiplier(record, region, 0.97, 1.03);
		if (!(GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true)) {
			return Mathf.Max(0, Mathf.RoundToInt(rawSales));
		}
		data.storeCapacityThisWeek = Mathf.Max(0, Mathf.FloorToInt(capacity));
		data.serviceableIntentThisWeek = Mathf.Clamp(Mathf.RoundToInt(rawSales), 0,
			Mathf.Min(data.unitsInStores, data.storeCapacityThisWeek));
		return data.serviceableIntentThisWeek;
	}

	internal static float CalculateEffectiveRegionalPenetration(RegionalRecordData data, int regionalCumulativeUnitsBeforeSale,
		float buyerPool, bool genreMarketLive) {
		float observedPenetration = regionalCumulativeUnitsBeforeSale / Mathf.Max(1f, buyerPool);
		if (data.rackStoreBuyerUnitsTotal > 0)
			observedPenetration = (float)(((double)regionalCumulativeUnitsBeforeSale + data.rackStoreBuyerUnitsTotal) / Mathf.Max(1f, buyerPool));
		if (RackJobberChannel.Enabled && RackJobberChannel.SharedExhaustion)
			observedPenetration = (float)(((double)regionalCumulativeUnitsBeforeSale + data.rackUnitsTotal) / Mathf.Max(1f, buyerPool));
		if (data.fanDisplacedBuyerUnitsTotal > 0)
			observedPenetration += data.fanDisplacedBuyerUnitsTotal / Mathf.Max(1f, buyerPool);
		if (!genreMarketLive) return observedPenetration;
		float effectivePenetration = Mathf.Max(data.albumPeakEffectivePenetration, observedPenetration);
		data.albumPeakEffectivePenetration = effectivePenetration;
		return effectivePenetration;
	}

	// Weekly time-decay multiplier for an album's realized demand. A soundtrack carrying an
	// ExternalMediaProfile follows a BOX-OFFICE trajectory (phase 4) instead of flat catalog decay;
	// everything else (and a soundtrack with no profile) uses the tightened normal-album decay.
	internal static float GetAlbumTimeDecayMultiplier(Album album, int weeksSinceRelease, int month) {
		if (album?.albumFormat == AlbumFormat.Soundtrack && album.externalMedia != null)
			return GetSoundtrackBoxOfficeMultiplier(album.externalMedia, weeksSinceRelease, month);
		// --hit-package-decay: a hits package keeps its own catalogue tail. Off: not read.
		if (HitPackageDemand.DecayEnabled && album?.albumFormat == AlbumFormat.Compilation)
			return weeksSinceRelease > CatalogDecayStartWeeks ? Mathf.Pow(HitPackageDemand.Decay, weeksSinceRelease - CatalogDecayStartWeeks) : 1f;
		return GetCatalogDecayMultiplier(album?.albumFormat ?? AlbumFormat.Standard, weeksSinceRelease);
	}

	// --lp-hit-life-top / -share: the same decay read at a held LP's decay age. A profiled soundtrack keeps its box-office
	// path on its real age. Called only when the switch is on.
	internal static float GetAlbumTimeDecayMultiplier(Album album, int weeksSinceRelease, int month, float decayAge) {
		if (album?.albumFormat == AlbumFormat.Soundtrack && album.externalMedia != null)
			return GetSoundtrackBoxOfficeMultiplier(album.externalMedia, weeksSinceRelease, month);
		if (HitPackageDemand.DecayEnabled && album?.albumFormat == AlbumFormat.Compilation)
			return decayAge > CatalogDecayStartWeeks ? Mathf.Pow(HitPackageDemand.Decay, decayAge - CatalogDecayStartWeeks) : 1f;
		(float startWeeks, float weeklyDecay) = album?.albumFormat == AlbumFormat.Soundtrack
			? (SoundtrackCatalogDecayStartWeeks, SoundtrackCatalogWeeklyDecay)
			: (CatalogDecayStartWeeks, LpDemandProbe.WeeklyDecay);
		return decayAge > startWeeks ? Mathf.Pow(weeklyDecay, decayAge - startWeeks) : 1f;
	}

	// Weekly catalog-decay multiplier, branched by format. Normal albums (Standard/Concept/Live/
	// Compilation/EP) decay early and steeply to land a ~15wk median chart life. The Soundtrack branch
	// is the fallback for a soundtrack that somehow lacks a profile; real soundtracks take the
	// box-office path in GetAlbumTimeDecayMultiplier above.
	internal static float GetCatalogDecayMultiplier(AlbumFormat format, int weeksSinceRelease) {
		(float startWeeks, float weeklyDecay) = format == AlbumFormat.Soundtrack
			? (SoundtrackCatalogDecayStartWeeks, SoundtrackCatalogWeeklyDecay)
			: (CatalogDecayStartWeeks, LpDemandProbe.WeeklyDecay);
		return weeksSinceRelease > startWeeks
			? Mathf.Pow(weeklyDecay, weeksSinceRelease - startWeeks) : 1f;
	}

	// The box-office demand shape that gives soundtracks their historical run profile (handoff §3.3).
	// FilmScore/FilmSong: premiere-anchored, decaying at a rate set by boxOfficeTrajectory -- a flop
	// (bo~0) dies in ~3wk, a blockbuster (bo~1) sustains a high multiplier for 40-60+ wk. StageCast:
	// a lower ceiling but an ABSURDLY slow decay, so a hit cast album can hover near the chart for
	// 2-3 years (tourist catalog buying). Prestige titles that survive to the next awards season get a
	// Q1 resurrection bump. Returns a demand multiplier in the same role as catalog decay (1.0 at launch).
	internal static float GetSoundtrackBoxOfficeMultiplier(ExternalMediaProfile profile, int weeksSinceRelease, int month) {
		float w = Mathf.Max(0, weeksSinceRelease);
		float bo = Mathf.Clamp(profile.boxOfficeTrajectory, 0f, 1f);
		float mult;
		if (profile.isBlockbuster) {
			// The 1-3/decade monster tier. These ran 200-350 CHART WEEKS (5-7 years): West Side Story
			// 341wk (54 at No.1), Sound of Music 233wk (109 in Top 10), Camelot 265wk. A near-flat decay
			// (~0.9955/wk ~ 154wk half-life) lets a blockbuster hover on the chart for multiple years
			// before finally fading -- far slower than the 40-60wk median class. See memory
			// [[blockbuster-soundtrack-longevity]] for the historical targets.
			// --soundtrack-blockbuster-fade: one weekly rate for every blockbuster. Off: by box office.
			float weeklyDecay = SoundtrackBlockbusters.WeeklyFade(Mathf.Lerp(0.994f, 0.9975f, bo));
			mult = Mathf.Pow(weeklyDecay, w);
		} else if (profile.sourceType == ExternalMediaSourceType.StageCast) {
			// Very slow decay: even a modest cast album persists for a year+, a hit for 2-3 years.
			float weeklyDecay = Mathf.Lerp(0.986f, 0.997f, bo);
			mult = Mathf.Pow(weeklyDecay, w) * Mathf.Lerp(0.70f, 1f, bo);
		} else {
			// Premiere-anchored, centered on the CATEGORY target: soundtracks as a class run 40-60wk
			// (handoff §1/§4). Floor raised 0.95->0.966 so a modest film (bo~0.48 median, decay ~0.979
			// -> ~32wk half-life -> ~50wk run) lands in-band; a flop (bo~0.2) still fades by ~35wk. The
			// two prior passes centered the class at ~6wk then ~18wk, both under the 40-60wk target.
			float weeklyDecay = Mathf.Lerp(0.966f, 0.992f, bo);
			float launchRamp = w < 3f ? Mathf.Lerp(0.85f, 1f, w / 3f) : 1f;
			mult = Mathf.Pow(weeklyDecay, w) * launchRamp;
		}
		// --soundtrack-build-weeks: demand builds over the first B weeks (roadshow runs, a show finding its audience). Off: 1.
		if (SoundtrackBuild.Enabled) mult *= SoundtrackBuild.Factor(w);
		// Awards-season resurrection: a prestige title still alive the next Q1 gets a visible bump.
		if ((month == 1 || month == 2 || month == 3) && profile.awardsPrestige > 0.5f && w > 20f)
			mult *= 1f + profile.awardsPrestige * 0.8f;
		return mult;
	}

	// The demand-side awareness of the A5 counterfactual: the same blend and chart floors,
	// read from the bonus-free paths. A region opened after launch has no bonus to remove.
	internal static float CalculatePromoShadowAwareness(RecordRuntimeData record, RegionalRecordData data) {
		float awareness = (record.promoShadowAwareness ?? record.awareness) * 0.45f + (data.promoShadowAwareness ?? data.awareness) * 0.55f;
		int floorPosition = AlbumChartBlend.DemandPosition(record);
		if (floorPosition > 0 && floorPosition <= 10) awareness = Mathf.Max(awareness, 0.48f);
		else if (floorPosition > 0 && floorPosition <= 40) awareness = Mathf.Max(awareness, 0.30f);
		return awareness;
	}

	internal static float CalculateRawDemandBeforeCannibalization(float buyerPool, float awareness, float conversion, float known = 1f) =>
		LpDemandCalibration.ApplyStore(buyerPool * awareness * conversion, known);

	/// <summary>--lp-demand-scale-known: Known for an act's LP (LpEarnedDiscovery.Known on chart heat and the release-awareness
	/// bonus); 1 for an LP with no roster act.</summary>
	internal static float CalculateLpScaleKnown(RecordRuntimeData record, float artistHeat) {
		string artistId = record.baseRecord.artistId;
		if (string.IsNullOrEmpty(artistId)) return 1f;
		return LpEarnedDiscovery.Known(artistHeat, ArtistManager.Instance?.GetArtist(artistId)?.GetNewReleaseAwarenessBonus() ?? 0f);
	}

	/// <summary>This week's Known for the store scale; computed on the spot if the weekly update has not run for this record
	/// yet. Exactly 1 when --lp-demand-scale-known is off.</summary>
	internal static float LpScaleKnown(RecordRuntimeData record) {
		if (!LpDemandCalibration.KnownWeighted) return 1f;
		if (float.IsNaN(record.lpScaleKnown)) record.lpScaleKnown = CalculateLpScaleKnown(record, record.artistHeat);
		return record.lpScaleKnown;
	}

	internal static float CalculateAlbumExhaustion(float effectivePenetration) =>
		Mathf.Max(0.15f, 1f / (1f + effectivePenetration * 4f));

	internal static float GetLiveLabelDemandScale(LabelTier? tier) => tier switch {
		LabelTier.Major => 1.36f,
		LabelTier.MidTier => 0.95f,
		LabelTier.Independent => 0.57f,
		LabelTier.Boutique => 0.63f,
		LabelTier.Small => 0.50f,
		_ => 1f
	};

	public static void UpdateRegionalState(RecordRuntimeData record, RegionalRecordData data) {
		float localPush = record.currentLabelPush * 0.018f;
		// --lp-floor-probe=push: label push grows no regional awareness on an act's LP. Off: not read.
		if (LpFloorProbe.Enabled && LpFloorProbe.Push(record.baseRecord.artistId)) localPush = 0f;
		if (LpLabelStanding.Enabled) localPush *= LpLabelStanding.Push(record);
		float localRate = localPush + record.wordOfMouth * 0.010f;
		float localGrowth = localRate * (1f - data.awareness);
		data.awareness = Mathf.Clamp(data.awareness + localGrowth, 0f, 1f);
		if (data.promoShadowAwareness is float shadow)
			data.promoShadowAwareness = Mathf.Clamp(shadow + localRate * (1f - shadow), 0f, 1f);
		data.sentiment = Mathf.Lerp(data.sentiment, record.GetQuality(), 0.06f);
	}

	public static float CalculateChartPoints(RecordRuntimeData record) {
		// --album-chart-racks: store units plus W x rack units (Billboard counted racks from Jan 1960). Off: store units.
		float units = AlbumChartRacks.Enabled ? AlbumChartRacks.ChartUnits(record.unitsThisWeek, record.rackUnitsThisWeek) : record.unitsThisWeek;
		float points = units * (1f + Mathf.Max(-0.15f, record.momentum) * 0.15f);
		// --album-chart-reporting: how fully the pop LP chart saw a genre's sales. Off: not read.
		if (AlbumChartReporting.Enabled && record.baseRecord.album != null)
			points *= AlbumChartReporting.Weight(record.baseRecord.primaryGenre, record.baseRecord.album.albumFormat);
		return points;
	}
}
