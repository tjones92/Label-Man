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

/// <summary>One act's week as its road diary has it (TouringOnStageDirective.md). <paramref name="PaidByRooms"/>: nights at home a real
/// room already paid for. <paramref name="FlownMiles"/>: each member pays a fare for these.</summary>
public readonly record struct RoadWeek(AiTouringService.Week Kind, int Nights, int Miles, int DriveDays, int PaidByRooms, int FlownMiles = 0);

/// <summary>
/// LiveTouringDirective.md Phase 8 (--ai-touring): gives AI acts the same touring outcomes through a cheap weekly
/// estimate — no dated itineraries, keyed draws only. The trailing-year roadLoad built by BandLifeService.OnWeek says
/// whether the act works at all; the manager's booking (<see cref="AiTouringService.Book"/>) says how many nights. Shares TourRules / LateSixtiesRules / HardRoadRules constants with the player side, and
/// ships OFF until a paired decade test passes.
/// </summary>
public static class AiTouringService {
	public const float AvgMilesPerNight = 140f;
	public const float LocalMilesPerNight = 40f;
	public const float MinTouringRoadLoad = 0.15f;
	// Matches MinTouringRoadLoad so unsigned, non-seeking ("held") AI acts at BandLifeService's 0.08 floor accumulate rust when they have no releases out.
	public const float IdleRoadLoad = MinTouringRoadLoad;
	public const float MaxWeeklyAwarenessLift = 0.012f;

	/// <summary>What the manager has the act doing this week.</summary>
	public enum Week { Home, LocalDates, OnTheRoad, Package }

	/// <summary>Booking runs in blocks of this many weeks: a tour, or a spell at home.</summary>
	public const int BlockWeeks = 4;

	/// <summary>
	/// How a 1960s manager and agent filled a calendar (TouringResearch.md §3-§4). A record brings tours; a charting act
	/// works the road in spells, most of them in summer and on packages until the middle of the decade; between spells it
	/// plays weekends near home; schoolchildren tour only in summer; the biggest names take fewer and better dates; an act
	/// nobody is asking for plays its local rooms. A hungry manager books more and a careful one less. Keyed draws only.
	/// </summary>
	public static (Week Kind, int Nights) Book(SimulatedArtist a, List<Musician> present, float draw, int year, int week) {
		string key = $"book|{a.artistId}|{week / BlockWeeks}";
		var away = Away(a, present, draw, year, week, key);
		return away.Nights > 0 ? away : AtHome(draw, key, week);
	}

	/// <summary>A week at home: a date or two near by, or none.</summary>
	internal static (Week Kind, int Nights) AtHome(float draw, string key, int week) {
		float localChance = draw < .75f ? .75f : draw < 1.75f ? .6f : draw < 2.5f ? .35f : 0f;
		return BandLife.Unit($"{key}|{week}") < localChance ? (Week.LocalDates, draw < 1.75f ? 2 : 1) : (Week.Home, 0);
	}

	/// <summary>Whether the block under <paramref name="key"/> is a tour, and how many nights a week; no nights when it isn't.</summary>
	internal static (Week Kind, int Nights) Away(SimulatedArtist a, List<Musician> present, float draw, int year, int week, string key) {
		int ofYear = ((week % 52) + 52) % 52;
		bool summer = ofYear is >= 22 and < 35;
		float season = summer ? 1.3f : ofYear < 9 ? .65f : ofYear >= 48 ? .7f : 1f;
		var family = GenreCatalog.Get(GenreCatalog.MapLegacy(a.primaryGenre, year)).Family;

		float chance = draw < .75f ? .12f : draw < 1.75f ? .42f : draw < 2.5f ? .65f : .45f;
		chance *= season;
		if (a.weeksSinceLastRelease <= 10 && draw >= .75f) chance += .2f;
		if (family == GenreFamily.RhythmAndSoul) chance += .1f;
		else if (family == GenreFamily.Country) chance -= .1f;
		RoadTemper temper = TourRules.Temper(a);
		chance += .25f * (temper.Hunger - .5f) - .2f * (temper.Care - .5f);

		float age = 0f;
		foreach (Musician m in present) age += m.GetAge(year);
		age /= Math.Max(1, present.Count);
		if (age > 35f && draw < 1.75f) chance -= .1f;
		bool atSchool = age < 18f && !summer;

		bool away = !atSchool && BandLife.Unit(key) < Math.Clamp(chance, 0f, .85f);
		if (away) {
			if (draw >= 1.5f && draw < 2.5f && year <= 1967 && family != GenreFamily.Country && BandLife.Unit(key + "|package") < .45f)
				return (Week.Package, 6);
			int nights = draw < .75f ? 3 : draw >= 2.5f ? 4 : family == GenreFamily.RhythmAndSoul ? 6 : 5;
			if (temper.Care > .7f && nights > 3) nights--;
			return (Week.OnTheRoad, nights);
		}
		return (Week.Home, 0);
	}

	internal static float FeePlace(string artistId, int week, bool local) => (local ? .1f : .25f) + .4f * BandLife.Unit($"book-fee|{artistId}|{week}");

	/// <summary>Pure weekly outcome estimate so tests and players can compare AI and player math directly.</summary>
	/// <summary>What the airlines took per passenger-mile in 1960 (Civil Aeronautics Board). New York to Los Angeles was $152 coach in 1961, the same rate.</summary>
	public const float AirFarePerMile = .061f;

	public static AiTourWeekEstimate EstimateWeek(SimulatedArtist a, List<Musician> present, float roadLoad, int releasesNow,
			int year, int week, float draw, RoadWeek? diary = null) {
		if (a == null || present == null || present.Count == 0) return default;
		int memberCount = present.Count;
		int heat = (int)(draw + .5f);
		bool working = roadLoad >= IdleRoadLoad || releasesNow > 0;
		var (kindOfWeek, nights) = roadLoad < MinTouringRoadLoad ? (Week.Home, 0) : diary is { } planned ? (planned.Kind, planned.Nights) : Book(a, present, draw, year, week);
		if (nights == 0) return new AiTourWeekEstimate(heat, 0f, 0f, 0f, 0f, 0, 0f, working);

		bool local = kindOfWeek == Week.LocalDates, package = kindOfWeek == Week.Package;
		int month = Math.Clamp((((week % 52) + 52) % 52) * 12 / 52 + 1, 1, 12);
		var date = new GameDate(year, month, 15);
		TourKind kind = package ? TourKind.TeenPackage : heat >= 2 && year >= 1966 ? TourKind.BallroomWeekend : TourKind.OneNighters;
		// Where in the band this week's dates fall; a date near home pays at the low end.
		float place = FeePlace(a.artistId, week, local);
		float fee;
		if (package) {
			var weekly = TourRules.PackageWeek(heat, year);
			fee = Mathf.Lerp(weekly.Low, weekly.High, place) / nights;
		} else {
			var band = TourRules.NightFee(draw, year);
			fee = Mathf.Lerp(band.Low, band.High, place);
		}
		float crew = local || package ? 0f : LateSixtiesRules.CrewCostPerDate(kind, date, heat);
		float lodgingPerHead = local ? 0f : HardRoadRules.IsCircuitAct(HardRoadRules.GroupOf(a)) && year < 1966
			? HardRoadRules.RoomingHousePerHead : PlayerDesk.RoomPerHead;
		float miles = local ? LocalMilesPerNight : package ? 0f : diary is { } driven ? driven.Miles / (float)nights : AvgMilesPerNight;
		float costs = (lodgingPerHead + (local ? 0f : PlayerDesk.FoodPerHead)) * memberCount + miles * PlayerDesk.TourGasPerMile + crew;
		float agent = PlayerDesk.AgentShare;
		float manager = a.manager == ManagerArchetype.None ? 0f : PlayerDesk.ManagerShare;
		float netPerNight = fee * (1f - agent - manager) - costs;
		float netPerMember = netPerNight * nights / memberCount;
		// The diary: a night the act really played at home was paid by the room, and a day lost to driving still costs food and a bed.
		if (diary is { } d) netPerMember = netPerNight * Math.Max(0, nights - d.PaidByRooms) / memberCount
			- (package ? 0f : d.DriveDays * (lodgingPerHead + PlayerDesk.FoodPerHead)) - d.FlownMiles * AirFarePerMile;

		int room = TourRules.Capacity(local ? TourKind.Hops : kind);
		float venueSeason = MarketSeasonality.GetVenueAttendanceMultiplier(year, month, liveTick: true);
		int crowd = (int)Math.Round(room * Mathf.Clamp(0.15f + 0.25f * draw, 0.1f, 0.95f) * venueSeason * nights);
		// Touring multiplies an existing record; it doesn't replace one (§1 rule 4).
		float awareness = releasesNow > 0
			? Math.Min(MaxWeeklyAwarenessLift, crowd * Math.Clamp(a.livePerformance, 0.2f, 1f) / 40_000f)
			: 0f;

		return new AiTourWeekEstimate(heat, nights, fee, crew, netPerMember, crowd, awareness, working);
	}

	/// <summary>What the act can ask at the door today, its live chart place included.</summary>
	internal static float DrawNow(SimulatedArtist a, int week) {
		int chartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? week;
		int onChart = 0;
		if (ChartManager.Instance != null && a.weeksSinceLastRelease <= 30)
			foreach (var rec in ChartManager.Instance.GetRecordsForArtist(a.artistId))
				if (rec.baseRecord.labelId == (a.labelId ?? "") && rec.currentPosition > 0 && (onChart == 0 || rec.currentPosition < onChart))
					onChart = rec.currentPosition;
		return TourRules.Draw(a, chartWeek, onChart);
	}

	/// <summary>Weekly AI touring pass called from BandLifeService.OnWeek when --ai-touring is enabled.</summary>
	public static void OnActWeek(SimulatedArtist a, List<Musician> present, float roadLoad, int releasesNow, int year, int week) {
		if (!BandLife.AiTouring || a == null || a.isPlayerOwned || present == null || present.Count == 0) return;
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.AiTouring);
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.TouringActWeeks);

		float draw = DrawNow(a, week);
		var est = EstimateWeek(a, present, roadLoad, releasesNow, year, week, draw, LocalSceneRoomService.RoadWeekOf(a, draw));
		if (est.Nights > 0f) {
			float share = est.NetPerMember;
			// Held for the January pass, which books it in place of the club nights it would have assumed, so nobody is paid
			// for the same week twice and road money is spent like any other live pay.
			foreach (Musician m in present) m.roadPayThisYear += share;
			// Bounded regional awareness lift when it has an active record out: where the week was played, or the act's home region
			// when the diary is off or the act was home.
			if (est.AwarenessLift > 0f && ChartManager.Instance != null) {
				string region = ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.MarketRegionId;
				void Lift(RegionalRecordData market, string record, string where, float lift) {
					market.awareness = Mathf.Clamp(market.awareness + lift, 0f, 1f);
					if (LocalSceneRoomService.RoadDiary) LocalSceneRoomService.LiftTally[(record, region ?? "overseas", where)] = LocalSceneRoomService.LiftTally.GetValueOrDefault((record, region ?? "overseas", where)) + lift;
				}
				if (region != null || LocalSceneRoomService.NightsByRegion(a) != null) {
					foreach (var rec in ChartManager.Instance.GetRecordsForArtist(a.artistId)) {
						if (rec.baseRecord.labelId == (a.labelId ?? "") && rec.weeksSinceRelease <= 30) {
							if (rec.regionalData == null) break;
							if (LocalSceneRoomService.NightsByRegion(a) is { } played) {
								foreach (var (where, nightShare) in played)
									if (rec.regionalData.TryGetValue(where, out var market)) Lift(market, rec.baseRecord.recordId, where, est.AwarenessLift * (float)nightShare);
							} else if (region != null && rec.regionalData.TryGetValue(region, out var there)) Lift(there, rec.baseRecord.recordId, region, est.AwarenessLift);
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
