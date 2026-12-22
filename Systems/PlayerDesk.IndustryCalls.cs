using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record IndustryCallJob {
	public PlayerDesk.DecisionCallKind Kind { get; set; }
	public string RecordId { get; set; }
	public string RegionId { get; set; }
	public int Day { get; set; }
	public int Until { get; set; }
	public int Quantity { get; set; }
}

public partial class PlayerDesk {
	private const int DeadHoursStart = 23 * 60, DeadHoursEnd = 27 * 60;
	private const int CustomPressQuantity = 300, CustomPressMinutes = 6 * 60;
	private const int CodedPromoQuantity = 100;
	private const float RackUnitPrice = .38f;
	private readonly List<IndustryCallJob> industryJobs = new();
	private DecisionCallSaveData HeldDeadHours => decisionCalls.FirstOrDefault(c => c.Kind == DecisionCallKind.StudioDeadHours && c.Reserved && DecisionCallIsOpen(c));

	public bool UsesDeadHours(string roomId, int startMinute, int hours, bool late) => late && HeldDeadHours?.ContactId == roomId &&
		startMinute >= DeadHoursStart && startMinute + hours * 60 <= DeadHoursEnd;

	private string DeadHoursReminder() => HeldDeadHours is { } call ?
		$"{studioVisits.LastOrDefault(v => v.RoomId == call.ContactId)?.RoomName ?? "The studio"} is holding 11 PM to 3 AM tonight at half the evening rate." : null;

	private void QueueIndustryCallsAtDawn() {
		var date = LocalSceneRoomService.Date(SceneDay);
		var chart = ChartManager.Instance;
		if (chart == null) return;
		var singles = ReleasedRecords.Where(r => r?.baseRecord is { format: ReleaseFormat.Single } rec && !IsMasterOut(rec.recordId)).ToArray();
		bool listed = singles.Length > 0 || chart.GetCurrentChartWeek() >= 3;
		bool weekday = date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
		if (weekday && listed) {
			QueueLocalIndustryCalls(singles, date);
			if (date.year is >= 1960 and <= 1963) QueueRegionalIndustryCalls(singles, chart);
		}
		if (date.year is >= 1960 and <= 1963) {
			QueueParentIntervention(date.year);
			if (weekday) QueueTitleStripCalls(singles);
		}
	}

	private bool IndustryCallRoll(string kind, float chance) =>
		StableUnit($"{LocalSceneIdentityService.KeyedSeed}|{Label.labelId}|{kind}|{SceneDay}|call-roll") < chance;

	private void QueueLocalIndustryCalls(RecordRuntimeData[] singles, GameDate date) {
		int day = SceneDay;
		string week = (day / 7).ToString();
		if (date.year - Label.foundedYear <= 6 && IndustryCallRoll("plugger", .07f)) {
			bool goodDemo = IndustryCallRoll("plugger-hook", .15f);
			var pair = Roster.Where(a => a.lifecycleStatus == ArtistLifecycleStatus.Active)
				.SelectMany(a => CompositionCatalogService.GetProfessionalForGenre(a.primaryGenre)
					.Where(s => s.originYear <= date.year && !RepertoireFor(a.artistId).Any(x => x.SongId == s.songId) &&
						(!ProfessionalWritingMarket.Enabled || ProfessionalWritingMarket.CanLicense(s, Label, a)))
					.Select(s => (Act: a, Song: s)))
				.OrderBy(x => goodDemo ? x.Song.commercialHook < .72f : x.Song.commercialHook > .58f)
				.ThenBy(x => MixedUnit($"{BandLife.WorldSeed}|plugger|{Label.labelId}|{day}|{x.Song.songId}|{x.Act.artistId}"))
				.FirstOrDefault();
			if (pair.Song != null) QueueDecisionCall(new() { Kind = DecisionCallKind.SongPlugger, Id = $"song-plugger|{pair.Song.songId}",
				Day = day, ContactId = pair.Act.artistId, SubjectId = pair.Song.songId, Cost = 5f }, 10 * 60, 16 * 60, 17 * 60);
		}
		if (StudioExperience.Enabled && date.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Wednesday or DayOfWeek.Thursday &&
			IndustryCallRoll("dead-hours", .18f) && Roster.FirstOrDefault(a => a.lifecycleStatus == ArtistLifecycleStatus.Active) is { } act) {
			var room = studioVisits.Where(v => v.CityId == Label.homeCityId).Select(v => v.RoomId).Distinct()
				.OrderBy(id => MixedUnit($"{BandLife.WorldSeed}|dead-hours|{id}|{day}")).Select(id => StudioOffer(id, act.artistId))
				.FirstOrDefault(o => o?.Room?.EveningWork == true && o.Locked == null && o.Local);
			if (room != null) QueueDecisionCall(new() { Kind = DecisionCallKind.StudioDeadHours, Id = $"dead-hours|{room.Room.Id}|{week}",
				Day = day, ContactId = room.Room.Id, Cost = StudioBookingRoomCost(room.Room, 4, 1, true) / 2f }, 13 * 60, 17 * 60, 18 * 60);
		}
		if (Roster.Count() <= 4 && Label.cashReserves < 450f && IndustryCallRoll("custom-press", .12f)) {
			float plantCost = PlayerPressingQuote(CustomPressQuantity, false);
			QueueDecisionCall(new() { Kind = DecisionCallKind.CustomPressing, Id = $"custom-press|{week}", Day = day,
				Quantity = CustomPressQuantity, Cost = plantCost, ContactId = new[] { "A church choir", "A polka band", "A father with his son's tape" }[day % 3] },
				9 * 60, 11 * 60 + 30, 14 * 60);
		}
		if ((tradeAds.Count > 0 || coverNotices.Count > 0 || singles.Any(r => AnyRetailPlacement(r.baseRecord.recordId))) && IndustryCallRoll("teen-audition", .09f)) {
			string place = LocalScenePersistenceService.SceneIdFor(Label.homeCityId);
			var caller = ArtistManager.Instance?.GetAllArtists().Where(a => LocalScenePersistenceService.SceneIdFor(a.geography?.basePlaceId) == place &&
				string.IsNullOrEmpty(a.labelId) && a.lifecycleStatus == ArtistLifecycleStatus.Active && !a.instrumentalPerformance &&
				a.prospectMarketStatus is ProspectMarketStatus.Latent or ProspectMarketStatus.Seeking && !HasScoutingEvidence(a.artistId) &&
				a.members.Any(m => m.isActive && m.lifeState == MemberLifeState.Active && m.isLeadVocalist && m.birthYear > 0 && m.GetAge(date.year) is >= 14 and <= 19))
				.OrderBy(a => MixedUnit($"{BandLife.WorldSeed}|teen-audition|{day}|{a.artistId}")).FirstOrDefault();
			if (caller != null) QueueDecisionCall(new() { Kind = DecisionCallKind.TeenAudition, Id = $"teen-audition|{caller.artistId}",
				Day = day, ContactId = caller.artistId }, 14 * 60, 17 * 60, 18 * 60);
		}
	}

	private bool AnyRetailPlacement(string recordId) => EnsureStops().Values.Any(s =>
		s.Kind is StopKind.Shop or StopKind.OneStop && s.OnHand.TryGetValue(recordId, out var lot) && lot.Placed > 0);

	private void QueueRegionalIndustryCalls(RecordRuntimeData[] singles, ChartManager chart) {
		if (singles.Length == 0) return;
		var world = IndustryCallRoll("rack-jobber", .22f) ? chart.GetAllRecords() : null;
		bool codedPitch = IndustryCallRoll("coded-dj", .11f);
		foreach (var record in singles) {
			string id = record.baseRecord.recordId;
			foreach (var market in record.regionalData.Values.Where(m => m != null)) {
				string region = market.regionId;
				if (world != null && market.unitsSoldThisWeek >= 200) {
					int rank = 1 + world.Count(r => r.baseRecord.format == ReleaseFormat.Single && r.regionalData.TryGetValue(region, out var sales) &&
						(sales.unitsSoldThisWeek > market.unitsSoldThisWeek || sales.unitsSoldThisWeek == market.unitsSoldThisWeek &&
							string.CompareOrdinal(r.baseRecord.recordId, id) < 0));
					if (rank <= 30 && !industryJobs.Any(j => j.Kind == DecisionCallKind.RackJobber && j.RecordId == id && j.RegionId == region))
						QueueDecisionCall(new() { Kind = DecisionCallKind.RackJobber, Id = $"rack|{id}|{region}", Day = SceneDay,
							RecordId = id, ContactId = region, Quantity = Math.Clamp(2250 - rank * 60, 500, 2000) / 100 * 100 },
							9 * 60, 12 * 60, 15 * 60);
				}
				if (codedPitch && market.awareness >= .12f && record.weeksSinceRelease >= 2) {
					var station = chart.ReporterStationsInRegion(region).Where(s => s?.rt != null && s.wattage >= 10000 &&
						s.rt.TierOf(id) == SpinTier.None && StationNetwork.FormatFitForGenre(record.baseRecord.primaryGenre, s.format) >= .50f)
						.OrderByDescending(s => s.wattage).FirstOrDefault();
					if (station != null) QueueDecisionCall(new() { Kind = DecisionCallKind.CodedDjPitch, Id = $"coded|{id}|{station.stationId}",
						Day = SceneDay, RecordId = id, ContactId = station.stationId, Quantity = CodedPromoQuantity }, 15 * 60, 19 * 60, 20 * 60);
				}
				var bootleg = industryJobs.FirstOrDefault(j => j.Kind == DecisionCallKind.BootlegAlert && j.RecordId == id && j.RegionId == region && j.Until > 0);
			if (bootleg != null && SceneDay - bootleg.Day <= 3) {
					var counter = EnsureStops().Values.FirstOrDefault(s => s.Relationship >= .20f && s.Kind is StopKind.Shop or StopKind.OneStop &&
						DistanceModel.GetCityById(s.CityId)?.parentRegionId == region && s.OnHand.ContainsKey(id));
					if (counter != null) QueueDecisionCall(new() { Kind = DecisionCallKind.BootlegAlert, Id = $"bootleg|{id}|{region}",
						Day = SceneDay, RecordId = id, ContactId = counter.StopId, SubjectId = region, Cost = 35f }, 10 * 60, 15 * 60, 17 * 60);
				}
			}
		}
	}

	private void QueueParentIntervention(int year) {
		string home = LocalScenePersistenceService.SceneIdFor(Label.homeCityId);
		foreach (var booking in LocalSceneRoomService.Bookings.Where(b => b.LabelId == Label.labelId && b.Status == SceneBillStatus.Scheduled && b.Day == SceneDay + 1)) {
			var room = SceneRoomCatalog.Get(booking.RoomId);
			var act = Roster.FirstOrDefault(a => a.artistId == booking.ArtistId);
			if (room == null || room.PlaceId == home || act == null || !act.members.Any(m => m.isActive && m.birthYear > 0 && m.GetAge(year) < 18) ||
				!IndustryCallRoll($"parent|{act.artistId}|{booking.RoomId}", .45f)) continue;
			QueueDecisionCall(new() { Kind = DecisionCallKind.ParentIntervention, Id = $"parent|{act.artistId}|{booking.RoomId}|{booking.Day}",
				Day = SceneDay, ContactId = act.artistId, SubjectId = booking.RoomId, SubjectDay = booking.Day, Cost = 25f }, 15 * 60, 18 * 60, 20 * 60);
		}
	}

	private void QueueTitleStripCalls(RecordRuntimeData[] singles) {
		foreach (var stop in EnsureStops().Values.Where(s => s.Kind == StopKind.Op && s.LastVisitWeek > 0)) {
			foreach (var rec in singles) {
				string id = rec.baseRecord.recordId;
				if (!stop.OnHand.TryGetValue(id, out var lot) || lot.DaysSinceRestock is < 2 or > 3 || lot.Placed <= 0 ||
					!IndustryCallRoll($"strips|{stop.StopId}|{id}", .16f)) continue;
				QueueDecisionCall(new() { Kind = DecisionCallKind.TitleStrips, Id = $"strips|{stop.StopId}|{id}|{SceneDay - lot.DaysSinceRestock}",
					Day = SceneDay, RecordId = id, ContactId = stop.StopId, Cost = 12f }, 10 * 60, 14 * 60, 16 * 60);
			}
		}
	}

	internal void QueueIndustryCallForChecks(DecisionCallSaveData call, int from, int cutoff) =>
		QueueDecisionCall(call, from, from + 10, cutoff);
}
