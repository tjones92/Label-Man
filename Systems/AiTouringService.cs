using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>One week's cheap estimate of touring outcomes for an AI act (LiveTouringDirective.md Phase 8).</summary>
public readonly record struct AiTourWeekEstimate(
	int Heat,
	float Nights,
	float FeePerNight,
	float CrewPerNight,
	float NetPerMember,
	int EstimatedCrowd,
	float AwarenessLift,
	bool Working
);

/// <summary>
/// LiveTouringDirective.md Phase 8 (--ai-touring): gives AI acts the same touring outcomes through a cheap weekly
/// estimate — no dated itineraries, no extra RNG draws. Reads the existing trailing-year roadLoad already built by
/// BandLifeService.OnWeek, shares TourRules / LateSixtiesRules / HardRoadRules constants with the player side, and
/// ships OFF until a paired decade test passes.
/// </summary>
public static class AiTouringService {
	public const float AvgMilesPerNight = 140f;
	public const float MinTouringRoadLoad = 0.15f;
	public const float IdleRoadLoad = 0.05f;
	public const float MaxWeeklyAwarenessLift = 0.012f;

	/// <summary>Heat band matching PlayerDesk.RoadHeat: 0 unknown, 1 regional/momentum, 2 charting, 3 top-ten/star.</summary>
	public static int HeatOf(SimulatedArtist a) {
		if (a == null) return 0;
		if (a.top10Hits > 0 || a.careerState is CareerState.Superstar or CareerState.Star) return 3;
		if (a.top40Hits > 0 || a.contractChartedRecords > 0) return 2;
		return a.regionalBreakouts > 0 || a.momentum >= 0.35f || a.reputation >= 0.35f ? 1 : 0;
	}

	/// <summary>Pure weekly outcome estimate so tests and players can compare AI and player math directly.</summary>
	public static AiTourWeekEstimate EstimateWeek(SimulatedArtist a, float roadLoad, int releasesNow, int year, int memberCount) {
		if (a == null || memberCount <= 0) return default;
		int heat = HeatOf(a);
		bool working = roadLoad >= IdleRoadLoad || releasesNow > 0;
		if (roadLoad < MinTouringRoadLoad)
			return new AiTourWeekEstimate(heat, 0f, 0f, 0f, 0f, 0, 0f, working);

		float nights = Math.Clamp(roadLoad * 5.0f, 0f, 6f);
		var band = TourRules.NightFee(heat, year);
		float fee = Mathf.Lerp(band.Low, band.High, 0.35f + 0.35f * Math.Clamp(a.momentum, 0f, 1f));
		var date = new GameDate(year, 7, 1);
		TourKind kind = heat >= 2 && year >= 1966 ? TourKind.BallroomWeekend : TourKind.OneNighters;
		float crew = LateSixtiesRules.CrewCostPerDate(kind, date, heat);
		float lodgingPerHead = HardRoadRules.IsCircuitAct(HardRoadRules.GroupOf(a)) && year < 1966
			? HardRoadRules.RoomingHousePerHead : PlayerDesk.RoomPerHead;
		float costs = (lodgingPerHead + PlayerDesk.FoodPerHead) * memberCount + AvgMilesPerNight * PlayerDesk.TourGasPerMile + crew;
		float agent = PlayerDesk.AgentShare;
		float manager = a.manager == ManagerArchetype.None ? 0f : PlayerDesk.ManagerShare;
		float netPerNight = fee * (1f - agent - manager) - costs;
		float netPerMember = netPerNight * nights / memberCount;

		int room = TourRules.Capacity(kind);
		int crowd = (int)Math.Round(room * Mathf.Clamp(0.15f + 0.2f * heat + 0.25f * a.momentum, 0.1f, 0.95f) * nights);
		// Touring multiplies an existing record; it doesn't replace one (§1 rule 4).
		float awareness = releasesNow > 0
			? Math.Min(MaxWeeklyAwarenessLift, crowd * Math.Clamp(a.livePerformance, 0.2f, 1f) / 40_000f)
			: 0f;

		return new AiTourWeekEstimate(heat, nights, fee, crew, netPerMember, crowd, awareness, working);
	}

	/// <summary>Weekly AI touring pass called from BandLifeService.OnWeek when --ai-touring is enabled.</summary>
	public static void OnActWeek(SimulatedArtist a, List<Musician> present, float roadLoad, int releasesNow, int year) {
		if (!BandLife.AiTouring || a == null || a.isPlayerOwned || present == null || present.Count == 0) return;

		var est = EstimateWeek(a, roadLoad, releasesNow, year, present.Count);
		if (est.Nights > 0f) {
			float share = est.NetPerMember;
			// Held for the January pass, which books it in place of the club nights it would have assumed, so nobody is paid
			// for the same week twice and road money is spent like any other live pay.
			foreach (Musician m in present) m.roadPayThisYear += share;
			// Bounded regional awareness lift on the act's home region when it has an active record out.
			if (est.AwarenessLift > 0f && ChartManager.Instance != null) {
				string region = ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.MarketRegionId;
				if (region != null) {
					foreach (var rec in ChartManager.Instance.GetRecordsForLabel(a.labelId ?? "")) {
						if (rec?.baseRecord?.artistId == a.artistId && rec.weeksSinceRelease <= 30) {
							if (rec.regionalData != null && rec.regionalData.TryGetValue(region, out var there))
								there.awareness = Mathf.Clamp(there.awareness + est.AwarenessLift, 0f, 1f);
							break;
						}
					}
				}
			}
		}

		// Gentle AI rust & recovery on the same MusicianWorkService clock (§10).
		foreach (Musician m in present) {
			if (est.Working) {
				m.dayPlayHours = Math.Max(2f, est.Nights * 1.5f);
				m.dayStageHours = est.Nights * 0.75f;
				MusicianWorkService.EndDay(m);
			} else {
				for (int i = 0; i < 7; i++) MusicianWorkService.EndDay(m);
			}
		}
	}
}
