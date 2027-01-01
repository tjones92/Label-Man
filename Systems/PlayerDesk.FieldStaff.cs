using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record OfficeDateSong(PlayerDesk.MaterialKind Kind, string Title, string SongId, string ReferenceMasterId, string Detail);

/// <summary>A date the owner signed for, run by the producer in world time. The act, the musicians and the room are
/// held from signing until the tape is in.</summary>
public sealed record OfficeProducerDate {
	public string ArtistId { get; set; }
	public string ActName { get; set; }
	public string Producer { get; set; }
	public string RoomId { get; set; }
	public string RoomName { get; set; }
	public int Day { get; set; }
	public int Start { get; set; }
	public int Hours { get; set; }
	public float Budget { get; set; }
	public float Estimate { get; set; }
	public float RoomCost { get; set; }
	public bool Running { get; set; }
	public List<string> People { get; set; } = new();
	public List<OfficeDateSong> Songs { get; set; } = new();
}

/// <summary>The road representative's standing route, and the trip he's on.</summary>
public sealed record OfficeRoute {
	public string RecordId { get; set; }
	public List<string> Towns { get; set; } = new();
	public float ExpenseLimit { get; set; }
	public int Next { get; set; }
	public float Spent { get; set; }
	public int SpentFrom { get; set; }
	public string OutTown { get; set; }
	public int BackAt { get; set; }
	public float TripCost { get; set; }
	public bool OwnersCar { get; set; }
}

public sealed record OfficeContractPromo {
	public string RecordId { get; set; }
	public List<string> Cities { get; set; } = new();
	public float WeeklyPerCity { get; set; }
	public int NextDay { get; set; }
	public int WeeksPaid { get; set; }
}

public sealed record OfficeIssueAd(string RecordId, TradeAdTier Tier, int Day);

public sealed record OfficeCampaign {
	public string RecordId { get; set; }
	public float TollCap { get; set; }
}

public sealed record OfficeProjectWeek(string RecordId, string CityId, int UntilDay);

public enum WalkInState { Waiting, Heard, Noted, Returned }

/// <summary>Somebody who came to the door, or an act the scout turned up: a name, a tape if they left one, and what
/// whoever listened made of it.</summary>
public sealed record OfficeWalkIn {
	public int Number { get; set; }
	public string ArtistId { get; set; }
	public string Name { get; set; }
	public int Day { get; set; }
	public int Minute { get; set; }
	public bool Scouted { get; set; }
	public string ReceivedBy { get; set; }
	public bool Tape { get; set; }
	public WalkInState State { get; set; }
	public string HeardBy { get; set; }
	public float ReadQuality { get; set; }
	public float ReadConfidence { get; set; }
	public string Verdict { get; set; }
}

public sealed record OfficeFieldBook {
	public OfficeProducerDate Date { get; set; }
	public OfficeRoute Route { get; set; }
	public OfficeContractPromo Promo { get; set; }
	public OfficeCampaign Campaign { get; set; }
	public OfficeIssueAd IssueAd { get; set; }
	public List<OfficeProjectWeek> ProjectWeeks { get; set; } = new();
	public List<OfficeWalkIn> WalkIns { get; set; } = new();
	public int WalkNumber { get; set; }
	/// <summary>Sides a music fan on the payroll has already brought up.</summary>
	public List<string> NotedSides { get; set; } = new();
	public bool ScoutNights { get; set; }
	/// <summary>The last minute the field desk has been carried through to.</summary>
	public int Cursor { get; set; }
	/// <summary>Diagnostic only: visits to an unattended door that left nothing. The player is never told of them.</summary>
	public int MissedVisitors { get; set; }
}

/// <summary>People out of the office (staffing directive step D): walk-ins and A&amp;R, a producer's date, the road
/// representative's route, contracted promotion and the national desk. All of it runs in world time from the same
/// clock as the rest of the office; none of it spends the owner's hours except what the owner does in person.</summary>
public partial class PlayerDesk {
	public const string PerfectionistTrait = "Perfectionist: asks for one more paid take of every song";
	public const int ProducerDateMaxSongs = 2, MaxRouteTowns = 3, ContractWeeks = 4;
	public const float RouteExpenseLow = 40f, RouteExpenseHigh = 100f, NationalTollLow = 50f, NationalTollHigh = 250f;
	private const int FieldDayStart = 9 * 60, FieldDayEnd = 18 * 60, RouteTownMinutes = 120, MaxWalkIns = 40;
	private const string NationalToll = "Radio station";

	public OfficeFieldBook Field => Office.Field;
	public static int PremisesStaffCap(int level) => level switch { 0 => 1, 1 => 3, 2 => 7, _ => 10 };
	public int OfficeStaffCount => (OfficeEmployee != null ? 1 : 0) + Office.Crew.Count;

	/// <summary>Why this post can't be filled here today, or null.</summary>
	public string CrewHireBlock(OfficeRole role) {
		if (role is OfficeRole.ShippingClerk or OfficeRole.Distribution && !Office.Storefront)
			return "There's no room for another desk upstairs. Take the storefront first.";
		if (role == OfficeRole.Engineer && !OwnedRoomWorking) return "An engineer needs a working room of your own.";
		return OfficeStaffCount >= PremisesStaffCap(OfficePremisesLevel)
			? $"This office holds {PremisesStaffCap(OfficePremisesLevel)} on the payroll. Move somewhere larger or release somebody." : null;
	}

	private bool OnDuty(OfficeCrewMember member, int day, int minute) => member != null && !member.Paused && day >= member.StartDay &&
		day < member.PaidThrough && OfficeWorkingDay(day, OfficeShift.FullWeek) && minute >= FieldDayStart && minute < FieldDayEnd;
	private double FieldUnit(string tag) => OfficeUnit($"{BandLife.WorldSeed}|field|{Label.labelId}|{tag}");

	/// <summary>A keyed draw in [0,1) for the office. StableUnit alone barely moves when only the end of its key changes (a day or
	/// a number), so the hash is finished with a full mix.</summary>
	private static float OfficeUnit(string key) {
		ulong hash = 14695981039346656037UL;
		foreach (char value in key) { hash ^= value; hash *= 1099511628211UL; }
		hash ^= hash >> 33; hash *= 0xff51afd7ed558ccdUL;
		hash ^= hash >> 33; hash *= 0xc4ceb9fe1a85ec53UL;
		hash ^= hash >> 33;
		return (hash >> 40) * (1f / 16777216f);
	}

	// ---- The clock --------------------------------------------------------------------------------------------------

	/// <summary>Carries the field desk from where it stopped through <paramref name="until"/>, in time order.</summary>
	private void AdvanceField(int until) {
		if (Label == null) return;
		int from = Field.Cursor;
		if (from <= 0) { Field.Cursor = until; return; }
		if (until <= from) return;
		Field.Cursor = until;
		for (int day = from / MinutesPerDay; day <= until / MinutesPerDay; day++) {
			var events = new List<(int At, int Order, Action Run)>();
			void At(int minute, int order, Action run) {
				int instant = day * MinutesPerDay + minute;
				if (instant > from && instant <= until) events.Add((instant, order, run));
			}
			int d = day;
			// The counter keeps shop hours, Saturdays included.
			At(17 * 60, 5, () => RunCounterDay(d));
			if (OfficeWorkingDay(d, OfficeShift.FullWeek)) {
				foreach (var (minute, ordinal) in WalkInTimes(d).Select((m, i) => (m, i))) At(minute, 1, () => ReceiveWalkIn(d, minute, ordinal));
				At(FieldDayStart, 2, () => SendRoadRep(d));
				if (LocalSceneRoomService.Date(d).DayOfWeek == DayOfWeek.Monday) At(FieldDayStart + 60, 3, () => RunNationalDesk(d));
				if (LocalSceneRoomService.Date(d).DayOfWeek == DayOfWeek.Friday) At(FieldDayStart + 60, 3, () => CheckStockDate(d));
				if (Field.IssueAd?.Day == d) At(FieldDayStart, 2, RunIssueAd);
				At(21 * 60, 4, () => ScoutReport(d));
			}
			if (Field.Route is { OutTown: not null } route && route.BackAt / MinutesPerDay == d) At(route.BackAt % MinutesPerDay, 0, () => RoadRepReturns());
			if (Field.Date is { } date && date.Day == d) {
				At(date.Start, 0, StartProducerDate);
				At(date.Start + date.Hours * 60, 0, FinishProducerDate);
			}
			foreach (var item in events.OrderBy(e => e.At).ThenBy(e => e.Order)) item.Run();
			// A trip that left today also comes home today.
			if (Field.Route is { OutTown: not null } out_ && out_.BackAt / MinutesPerDay == d && out_.BackAt <= until) RoadRepReturns();
		}
	}

	private void FieldAtDawn() {
		Field.ProjectWeeks.RemoveAll(p => p.UntilDay < SceneDay);
		ContractPromoAtDawn();
	}

	// ---- The producer's date ----------------------------------------------------------------------------------------

	public OfficeCrewMember DateLeader => OfficeCrew(OfficeRole.Producer) ?? OfficeCrew(OfficeRole.Arranger);

	/// <summary>Whoever signed for this date, whatever desk they or anybody hired since now have.</summary>
	private OfficeCrewMember LeaderOf(OfficeProducerDate date) =>
		Office.Crew.FirstOrDefault(m => m.Role is OfficeRole.Producer or OfficeRole.Arranger && m.Name == date.Producer);

	public float ProducerDateEstimate(string roomId, string artistId, int day, int hours) {
		var room = StudioRoom(roomId, artistId, null, LocalSceneRoomService.Date(day));
		return room == null ? 0f : StudioBookingRoomCost(room, hours, 1, false);
	}

	/// <summary>Whether the producer has this person in the studio that day.</summary>
	internal bool ProducerDateHolds(string personId, int day) => secretary?.Account?.Field?.Date is { } date &&
		date.Day == day && date.People.Contains(personId);

	/// <summary>Why the owner can't book this act or room today, or null: somebody else already has it.</summary>
	public string ProducerDateConflict(string artistId, string roomId) {
		if (Field.Date is not { } date || date.Day != SceneDay) return null;
		if (date.ArtistId == artistId) return $"{date.Producer} has {date.ActName} in the studio today.";
		return roomId != null && date.RoomId == roomId ? $"{date.Producer} has {date.RoomName} booked today." : null;
	}

	/// <summary>Sign a date for the producer or arranger to run: act, songs, room, hours, day and the most it may cost.</summary>
	public bool BookProducerDate(string artistId, IReadOnlyList<MaterialChoice> songs, string roomId, int day, int startMinute, int hours, float budget, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (RoadBlock(artistId, day) is { } onRoad) { message = onRoad; return false; }
		var leader = DateLeader;
		if (leader == null) { message = "Nobody on the payroll can run a date. Hire a producer or an arranger."; return false; }
		if (Field.Date != null) { message = $"{Field.Date.Producer} already has a signed date."; return false; }
		var artist = ArtistManager.Instance?.GetArtist(artistId);
		if (artist == null || artist.labelId != Label.labelId) { message = "That act isn't on your roster."; return false; }
		var cutting = (songs ?? Array.Empty<MaterialChoice>()).Where(c => c != null).Take(ProducerDateMaxSongs).ToList();
		if (cutting.Count == 0) { message = "Pick the songs before signing."; return false; }
		if (day <= SceneDay || !OfficeWorkingDay(day, OfficeShift.FullWeek) || day < leader.StartDay) {
			message = $"Name a working day after today that {leader.Name} is on the payroll."; return false;
		}
		hours = Math.Clamp(hours, MinSessionHours, MaxSessionHours);
		if (startMinute < FieldDayStart || startMinute + hours * 60 > FieldDayEnd) { message = "A delegated date runs between 9 and 6."; return false; }
		var date = LocalSceneRoomService.Date(day);
		var room = StudioRoom(roomId, artistId, null, date);
		if (room == null || room.CityId != Label.homeCityId || room.Specialist || !StudioRoomIds().Contains(roomId)) { message = "Your producer books the ordinary rooms in town."; return false; }
		var tier = StudioTierOfRoom(roomId);
		if (MaterialRefusals(artist, cutting, tier) is { Count: > 0 } refusals) { message = string.Join("\n", refusals) + " A producer won't overrule them for you."; return false; }
		var people = ActivePeople(artist).Select(m => m.personId).Where(id => !string.IsNullOrEmpty(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
		if (people.Count == 0) { message = "This act has no available performers."; return false; }
		if (!LocalSceneRoomService.StudioParticipantsFree(Label.labelId, people, date, startMinute, startMinute + hours * 60) ||
			LocalSceneRoomService.HasStudioAppointment(Label.labelId, day, startMinute, startMinute + hours * 60)) {
			message = "A performer or the studio is already spoken for during those hours."; return false;
		}
		float estimate = ProducerDateEstimate(roomId, artistId, day, hours);
		if (budget < estimate) { message = $"The room alone comes to ${estimate:N0}. Authorize at least that."; return false; }
		if (Label.cashReserves < estimate) { message = $"You're ${estimate - Label.cashReserves:N0} short of the ${estimate:N0} date."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to sign it today."; return false; }
		Field.Date = new() {
			ArtistId = artistId, ActName = artist.stageName, Producer = leader.Name, RoomId = roomId, RoomName = room.Name,
			Day = day, Start = startMinute, Hours = hours, Budget = budget, Estimate = estimate, People = people,
			Songs = cutting.Select(c => new OfficeDateSong(c.Kind, c.Title, c.SongId ?? c.WrittenSong?.SongId, c.ReferenceMasterId, c.Detail)).ToList()
		};
		message = $"Signed: {leader.Name} takes {artist.stageName} into {room.Name} on {date.ToHeadlineString()}, {ClockText(startMinute)}, {hours}h. Not over ${budget:N0}.";
		AddOfficePaper("Session authority", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool CancelProducerDate(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Field.Date is not { Running: false } date) { message = "There's no date that can still be called off."; return false; }
		Field.Date = null;
		message = $"Called off {date.ActName}'s date. Nothing was owed.";
		AddOfficePaper("Date cancelled", message);
		Changed?.Invoke();
		return true;
	}

	private void StartProducerDate() {
		if (Field.Date is not { Running: false } date) return;
		var artist = ArtistManager.Instance?.GetArtist(date.ArtistId);
		var leader = LeaderOf(date);
		float cost = ProducerDateEstimate(date.RoomId, date.ArtistId, date.Day, date.Hours);
		string why = artist == null || artist.labelId != Label.labelId ? "the act is no longer yours"
			: leader == null || leader.Paused ? $"{date.Producer} is not on the payroll"
			: cost > date.Budget ? $"the room now costs ${cost:N0}, over your ${date.Budget:N0}"
			: Label.cashReserves < cost ? "there wasn't the money for the room" : null;
		if (why != null) {
			Field.Date = null;
			AddOfficePaper("Date not held", $"{date.ActName}: {why}.");
			Note($"{date.ActName}'s session didn't happen: {why}.");
			FlagSkipStop("A session fell through", EventType.Reminder);
			return;
		}
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		artist.unrecoupedAdvance += cost;
		KeepSessionPromises(artist);
		date.RoomCost = cost;
		date.Running = true;
		leader.BusyUntil = date.Day * MinutesPerDay + date.Start + date.Hours * 60;
		Note($"{date.Producer} has {date.ActName} in {date.RoomName}.");
	}

	private void FinishProducerDate() {
		if (Field.Date is not { Running: true } date) return;
		Field.Date = null;
		var artist = ArtistManager.Instance?.GetArtist(date.ArtistId);
		if (artist == null) return;
		var leader = LeaderOf(date);
		int ear = leader?.Skills[0] ?? 50, craft = leader?.Skills[2] ?? 50, direction = leader?.Skills[3] ?? 50, rapport = leader?.Skills[4] ?? 50;
		var tier = StudioTierOfRoom(date.RoomId);
		float studio = StudioQualityT();
		var available = MaterialOptionsFor(artist);
		var choices = date.Songs.Select(song => available.FirstOrDefault(c => c.Kind == song.Kind &&
			(song.SongId != null ? (c.SongId ?? c.WrittenSong?.SongId) == song.SongId : c.Title == song.Title))).Where(c => c != null).ToList();
		int takes = choices.Count == 0 ? 0 : Math.Clamp(Mathf.RoundToInt((float)date.Hours / choices.Count), 1, 4) + (leader?.Trait == PerfectionistTrait ? 1 : 0);
		float tension = artist.RoomTension() * (1.5f - rapport / 100f);
		int year = LocalSceneRoomService.Date(date.Day).year, week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0, printed = 0;
		var notes = new List<string>();
		// The owner may have a date of their own on the console; these masters are not part of it.
		var console = pendingSession;
		pendingSession = null;
		try {
			for (int i = 0; i < choices.Count; i++) {
				var choice = choices[i];
				SessionTake best = null;
				float bestHeard = float.MinValue;
				for (int number = 1; number <= takes; number++) {
					string key = $"date|{date.Day}|{date.ArtistId}|{i}|{number}";
					var noise = (Hook: -.10f + (float)FieldUnit(key + "|hook") * .24f, Production: -.08f + (float)FieldUnit(key + "|prod") * .18f);
					var take = RollTake(number, artist, choice, tier, studio, (direction - 50) / 1000f, tension, noise);
					take.Production = Mathf.Clamp(take.Production + (craft - 50) / 1000f, 0f, 1f);
					// Which take gets kept is a matter of the leader's ear: a poor one mistakes its own noise for quality.
					float heard = take.Hook + take.Production + ((float)FieldUnit(key + "|ear") - .5f) * (1f - ear / 100f) * .4f;
					if (heard > bestHeard) { bestHeard = heard; best = take; }
				}
				if (best != null && PrintMaster(artist, choice, best, date.RoomCost / choices.Count, LocalSceneRoomService.Date(date.Day), year, week)) {
					printed++;
					if (leader is { Role: OfficeRole.Producer, Points: > 0 })
						Catalog.Points.Add(new(masters[^1].Record.recordId, masters[^1].Record.masterId, leader.Name, leader.Points));
					notes.Add($"“{choice.Title}”, take {best.Number} of {takes}");
				}
			}
		} finally { pendingSession = console; }
		string missed = date.Songs.Count > choices.Count ? " Some material was no longer available." : "";
		if (printed > 0 && leader is { Role: OfficeRole.Producer, Points: > 0 }) missed += $" {leader.Name} has {leader.Points:F0}% on these sides.";
		if (printed > 0) Credit(leader, OfficeRole.Producer, $"Turned in {date.ActName}'s date: {string.Join("; ", notes)}.");
		string text = printed == 0 ? $"{date.ActName}: nothing usable came off the tape.{missed}" : $"{date.ActName}: {string.Join("; ", notes)}. Room ${date.RoomCost:N0}.{missed}";
		AddOfficePaper($"{date.Producer}'s session report", text);
		if (leader != null) NoticedAtSession(artist, leader.Name, artist.members.Where(m => m.isActive).Select(m => m.personId).ToList(), $"{date.Day}|{date.ArtistId}");
		Note($"{date.Producer} turned in the date. {text}");
		FlagSkipStop("A session report is in", EventType.Reminder);
		Changed?.Invoke();
	}

	private static StudioTier StudioTierOfRoom(string roomId) =>
		StudioRoomCatalog.ById(roomId, out var tier) != null ? tier : StudioTier.Budget;

	// ---- The road representative ------------------------------------------------------------------------------------

	/// <summary>The representative has the owner's only car out.</summary>
	public bool RoadRepHasOwnersCar => Field.Route is { OutTown: not null, OwnersCar: true } route && route.BackAt > OfficeNow;
	public string RoadRepVehicle => OfficeWagon ? "the station wagon" : HasCar ? "your car" : null;
	/// <summary>The label's wagon is in the yard, so the owner can take it.</summary>
	public bool WagonAtHand => OfficeWagon && !(secretary.Account.Field?.Route is { OutTown: not null, OwnersCar: false } trip && trip.BackAt > OfficeNow);

	public string OwnersCarRefusal() => RoadRepHasOwnersCar
		? $"{OfficeCrew(OfficeRole.RoadRep)?.Name ?? "The road man"} has your car until {ClockText(Field.Route.BackAt % MinutesPerDay)}." : null;

	/// <summary>Towns the representative can make in a day: worked before, away from home and back by evening.</summary>
	public IEnumerable<MarketCity> RouteTownChoices() {
		if (Label == null) yield break;
		var home = DistanceModel.GetCityById(Label.homeCityId);
		foreach (var id in workedCities.OrderBy(id => id, StringComparer.Ordinal)) {
			var town = DistanceModel.GetCityById(id);
			if (town == null || id == Label.homeCityId || !CanReach(home, town)) continue;
			if (FieldDayStart + 120 * DriveQuote(Label.homeCityId, id).Hours + RouteTownMinutes <= 20 * 60) yield return town;
		}
	}

	public bool AssignRoute(string recordId, IReadOnlyList<string> towns, float expenseLimit, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var rep = OfficeCrew(OfficeRole.RoadRep);
		if (rep == null) { message = "There's no road representative on the payroll."; return false; }
		if (!ReleasedRecords.Any(r => r.baseRecord.recordId == recordId)) { message = "Give the route a record that's out."; return false; }
		var allowed = RouteTownChoices().Select(c => c.cityId).ToHashSet(StringComparer.Ordinal);
		var route = (towns ?? Array.Empty<string>()).Where(allowed.Contains).Distinct().Take(MaxRouteTowns).ToList();
		if (route.Count == 0) { message = "Pick a town you've worked that's within a day's drive."; return false; }
		if (RoadRepVehicle == null) { message = "The route needs a car: yours, or a station wagon."; return false; }
		if (Field.Route?.OutTown != null) { message = "Wait until the trip is back in."; return false; }
		float limit = Math.Clamp(expenseLimit, RouteExpenseLow, RouteExpenseHigh);
		if (route.FirstOrDefault(town => DriveQuote(Label.homeCityId, town).Gas * 2 + 2f > limit) is { } dear) {
			message = $"${limit:F0} a week won't cover the trip to {CityName(dear)}."; return false;
		}
		AdvanceOfficeWork(OfficeNow);
		Field.Route = new() {
			RecordId = recordId, Towns = route, ExpenseLimit = limit, SpentFrom = SceneDay
		};
		message = $"{rep.Name} will work {string.Join(", ", route.Select(CityName))} on “{TitleForRecord(recordId)}” in {RoadRepVehicle}, " +
			$"up to ${Field.Route.ExpenseLimit:F0} a week.";
		AddOfficePaper("Route sheet", message);
		Changed?.Invoke();
		return true;
	}

	public bool EndRoute(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Field.Route == null) { message = "No route is assigned."; return false; }
		if (Field.Route.OutTown != null) { message = "Wait until the trip is back in."; return false; }
		Field.Route = null;
		message = "The route sheet is filed.";
		Changed?.Invoke();
		return true;
	}

	private void SendRoadRep(int day) {
		if (Field.Route is { OutTown: null } sold && IsMasterOut(sold.RecordId)) {
			Field.Route = null;
			Note($"The route for “{TitleForRecord(sold.RecordId)}” is off: the record isn't yours to work now.");
			return;
		}
		if (Field.Route is not { OutTown: null } route || OfficeCrew(OfficeRole.RoadRep) is not { } rep || !OnDuty(rep, day, FieldDayStart)) return;
		string vehicle = RoadRepVehicle;
		bool ownersCar = !OfficeWagon && HasCar;
		if (vehicle == null) return;
		// Away from home the owner is driving whatever he has: his own car, or else the wagon.
		if (!AtHome && (ownersCar || !HasCar)) {
			AddOfficePaper("Route held", $"{rep.Name} couldn't leave: the car is out with you.");
			Note($"{rep.Name} couldn't make the route: you have the car.");
			return;
		}
		if (day - route.SpentFrom >= 7) { route.SpentFrom = day; route.Spent = 0; }
		string town = route.Towns[route.Next % route.Towns.Count];
		var (hours, gas) = DriveQuote(Label.homeCityId, town);
		float cost = Money(gas * 2 + 2f);
		if (route.Spent + cost > route.ExpenseLimit || Label.cashReserves < cost) return;
		OfficeExpense(cost);
		route.Spent += cost;
		route.TripCost = cost;
		route.Next++;
		route.OutTown = town;
		route.OwnersCar = ownersCar;
		route.BackAt = day * MinutesPerDay + FieldDayStart + hours * 120 + RouteTownMinutes;
		rep.BusyUntil = route.BackAt;
		Note($"{rep.Name} left for {CityName(town)} in {vehicle}. Back about {ClockText(route.BackAt % MinutesPerDay)}.");
		Changed?.Invoke();
	}

	/// <summary>Stock first: airplay is only solicited in a town where a shop actually has the record.</summary>
	private void RoadRepReturns() {
		if (Field.Route is not { OutTown: not null } route) return;
		string town = route.OutTown;
		route.OutTown = null;
		route.OwnersCar = false;
		var rep = OfficeCrew(OfficeRole.RoadRep);
		if (rep == null) return;
		var city = DistanceModel.GetCityById(town);
		var shops = StopsInCity(town).Where(s => s.Kind == StopKind.Shop).ToList();
		var stocked = shops.Where(s => s.OnHand.TryGetValue(route.RecordId, out var lot) && lot.Remaining > 0).ToList();
		int shelf = stocked.Sum(s => s.OnHand[route.RecordId].Remaining);
		string sawSomeone = null;
		var lines = new List<string> {
			$"{CityName(town)}: {2 * RoadMiles(Label.homeCityId, town):N0} miles, ${route.TripCost:F2} gas and meals.",
			stocked.Count == 0 ? $"No shop there has “{TitleForRecord(route.RecordId)}”. Didn't ask anybody to play it."
				: $"{shelf} on the shelf at {string.Join(", ", stocked.Take(3).Select(s => s.DisplayName))}."
		};
		if (stocked.Count > 0 && city != null) {
			var reporters = (ChartManager.Instance?.ReporterStationsInRegion(city.parentRegionId) ?? Array.Empty<RadioStation>()).Where(s => s != null).ToList();
			var local = reporters.Where(s => s.cityName == city.name).ToList();
			int calls = rep.Skills[2] >= 70 ? 2 : 1;
			foreach (var station in (local.Count > 0 ? local : reporters).Where(s => !IsServiced(route.RecordId, s.stationId))
				.OrderBy(s => FieldUnit($"route|{SceneDay}|{s.stationId}")).Take(calls)) {
				var stock = StockFor(route.RecordId);
				if (stock == null || stock.PromoRemaining <= 0) { lines.Add("Out of promo copies; left the stations alone."); break; }
				stock.PromoRemaining--;
				bool met = FieldUnit($"meet|{SceneDay}|{station.stationId}") < .35 + rep.Skills[0] / 200.0;
				ServiceStation(route.RecordId, station.stationId,
					met ? Mathf.Lerp(DropOffConvictionCool, DropOffConviction, rep.Skills[0] / 100f) : ReceptionistConviction, ServicingSource.HandDelivered);
				lines.Add(met ? $"Saw the man at {station.callsign} and left a copy." : $"{station.callsign}: left a copy at the front desk.");
				if (met) sawSomeone = station.callsign;
			}
		}
		if (stocked.Count > 0) Credit(rep, OfficeRole.Distribution, $"{CityName(town)}: checked {shelf} on the shelf.");
		if (sawSomeone != null) Credit(rep, OfficeRole.NationalPromo, $"{CityName(town)}: saw the man at {sawSomeone}.");
		string text = string.Join("\n", lines);
		AddOfficePaper($"{rep.Name}'s call report", text);
		Note($"{rep.Name} is back. {string.Join(" ", lines)}");
		Changed?.Invoke();
	}

	// ---- Contracted promotion ---------------------------------------------------------------------------------------

	public static float ContractPromoCost(int cities, float weekly) => cities * weekly * ContractWeeks;

	private bool PromoWeekTaken(string recordId, string cityId) => Field.ProjectWeeks.Any(p => p.RecordId == recordId && p.CityId == cityId && p.UntilDay >= SceneDay) ||
		Field.Promo is { } promo && promo.RecordId == recordId && promo.Cities.Contains(cityId);

	/// <summary>A four-week push by an outside man, paid a week in advance in each town. No renewal.</summary>
	public bool SignContractPromo(string recordId, IReadOnlyList<string> cityIds, float weeklyPerCity, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Field.Promo != null) { message = "A promotion contract is already running."; return false; }
		if (!ReleasedRecords.Any(r => r.baseRecord.recordId == recordId)) { message = "That single isn't out yet."; return false; }
		var cities = (cityIds ?? Array.Empty<string>()).Where(workedCities.Contains).Distinct().Take(4).ToList();
		if (cities.Count == 0) { message = "Name the towns, and make them towns you've worked."; return false; }
		if (weeklyPerCity is < 50f or > 100f) { message = "A town runs $50 to $100 a week."; return false; }
		if (cities.Any(c => PromoWeekTaken(recordId, c))) { message = "A promo man is already working that record in one of those towns."; return false; }
		float week = cities.Count * weeklyPerCity;
		if (Label.cashReserves < week) { message = $"The first week is ${week:N0}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to sign it today."; return false; }
		Field.Promo = new() { RecordId = recordId, Cities = cities, WeeklyPerCity = weeklyPerCity, NextDay = SceneDay };
		message = $"Signed: {string.Join(", ", cities.Select(CityName))}, ${week:N0} a week for {ContractWeeks} weeks, ${week * ContractWeeks:N0} in all. " +
			"Cancel and you owe nothing further.";
		AddOfficePaper("Promotion contract", message);
		PayContractWeek();
		Changed?.Invoke();
		return true;
	}

	public bool CancelContractPromo(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Field.Promo is not { } promo) { message = "No promotion contract is running."; return false; }
		Field.Promo = null;
		message = $"Cancelled after {Plural.Of(promo.WeeksPaid, "paid week")}.";
		AddOfficePaper("Promotion cancelled", message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>The running contract's next payment, for the books. Null with no contract.</summary>
	public (float Week, int Day, int WeeksLeft)? ContractPromoDue => Field.Promo is { } promo
		? (promo.Cities.Count * promo.WeeklyPerCity, promo.NextDay, ContractWeeks - promo.WeeksPaid) : null;

	/// <summary>What the counter clerk costs a full week, Monday to Saturday; nothing while it's closed.</summary>
	public float CounterWeekWages => Catalog.CounterHours > 0 ? CounterDayWage(Catalog.CounterHours) * 6 : 0f;

	/// <summary>Dated costs already signed for, after <paramref name="after"/> through <paramref name="through"/>: the
	/// promotion man's remaining weeks and the counter clerk's days. Each stops where the cash would.</summary>
	private float ForecastSignedCosts(int after, int through, float cash, List<CashLine> lines = null) {
		float total = 0f;
		if (Field.Promo is { } promo) {
			float week = promo.Cities.Count * promo.WeeklyPerCity;
			for (int k = 0, due = promo.NextDay; k < ContractWeeks - promo.WeeksPaid; k++, due += 7) {
				if (due <= after || due > through) continue;
				bool covered = cash - total >= week;
				lines?.Add(new(CashKind.Field, "Promotion man's week", week, LocalSceneRoomService.Date(due), !covered));
				if (!covered) break;
				total += week;
			}
		}
		if (Catalog.CounterHours > 0) {
			float wage = CounterDayWage(Catalog.CounterHours);
			// Today's clerk is still to be paid until five.
			for (int day = after == SceneDay && NowMinute < 17 * 60 ? after : after + 1; day <= through; day++) {
				if (!CounterOpenOn(day) || !OfficeOpenAt(day * MinutesPerDay + 17 * 60)) continue;
				bool covered = cash - total >= wage;
				lines?.Add(new(CashKind.Field, "Counter clerk's day", wage, LocalSceneRoomService.Date(day), !covered));
				if (!covered) break;
				total += wage;
			}
		}
		return total;
	}

	private void ContractPromoAtDawn() {
		if (Field.Promo is { } promo && promo.NextDay <= SceneDay) PayContractWeek();
	}

	private void PayContractWeek() {
		var promo = Field.Promo;
		float week = promo.Cities.Count * promo.WeeklyPerCity;
		if (Label.cashReserves < week) {
			Field.Promo = null;
			Note($"The promotion man stopped work: ${week:N0} wasn't there for the week.");
			AddOfficePaper("Promotion lapsed", $"Week {promo.WeeksPaid + 1} unpaid.");
			FlagSkipStop("Promotion contract lapsed", EventType.Reminder);
			return;
		}
		var date = LocalSceneRoomService.Date(SceneDay);
		int chartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (string cityId in promo.Cities) {
			var city = DistanceModel.GetCityById(cityId);
			var region = city != null ? ChartManager.Instance?.GetRegionById(city.parentRegionId) : null;
			var reporters = region == null ? new() : (ChartManager.Instance.ReporterStationsInRegion(region.regionId) ?? Array.Empty<RadioStation>()).Where(s => s != null).ToList();
			// $50 buys one station, $75 two, $100 three: the one-off project promo's ladder, a week at a time.
			var tier = promo.WeeklyPerCity < 70 ? ProjectPromoTier.Small : promo.WeeklyPerCity < 95 ? ProjectPromoTier.Medium : ProjectPromoTier.Large;
			var picks = reporters.OrderBy(s => FieldUnit($"contract|{chartWeek}|{s.stationId}")).Take(ProjectPromoStationCount(tier)).Select(s => s.stationId).ToArray();
			if (picks.Length > 0) {
				float susceptibility = Mathf.Clamp(region.media?.payolaSusceptibility ?? 0.3f, 0f, 1f);
				ChartManager.Instance.PlaceProjectPromo(promo.RecordId, Label.labelId, picks,
					Mathf.Clamp(ProjectPromoTierEffectiveness(tier) * (0.6f + susceptibility * 0.8f), 0.1f, 0.9f),
					ProjectPromoDiscretion, ProjectPromoMobConnection, chartWeek, date.year, date.month, 1, promo.WeeklyPerCity);
				MarkPlayerPayolaPlaced(date);
			}
		}
		Label.cashReserves -= week;
		Label.monthlyExpenses += week;
		BookConvictionSingleCost(promo.RecordId, week);
		promo.WeeksPaid++;
		promo.NextDay = SceneDay + 7;
		Note($"Paid the promotion man ${week:N0}, week {promo.WeeksPaid} of {ContractWeeks}.");
		if (promo.WeeksPaid >= ContractWeeks) {
			Field.ProjectWeeks.AddRange(promo.Cities.Select(c => new OfficeProjectWeek(promo.RecordId, c, SceneDay + 6)));
			Field.Promo = null;
			AddOfficePaper("Promotion contract ended", "Four weeks paid. It does not renew.");
		}
	}

	// ---- National promotion -----------------------------------------------------------------------------------------

	/// <summary>Regions where some shop or operator actually holds the record.</summary>
	public List<string> SuppliedRegions(string recordId) => Label == null ? new() :
		EnsureStops().Values.Where(s => s.OnHand.TryGetValue(recordId, out var lot) && lot.Remaining > 0)
			.Select(s => DistanceModel.GetCityById(s.CityId)?.parentRegionId).Where(r => r != null).Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();

	public string NationalCampaignBlock(string recordId) =>
		OfficeCrew(OfficeRole.NationalPromo) == null ? "A coordinated campaign needs a national promotion man."
		: !OfficeSecondLine ? "A coordinated campaign needs two working lines."
		: !ReleasedRecords.Any(r => r.baseRecord.recordId == recordId) ? "That single isn't out yet."
		: SuppliedRegions(recordId).Count < 2 ? "Stock the record in two territories first." : null;

	public bool StartNationalCampaign(string recordId, float tollCap, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (NationalCampaignBlock(recordId) is { } block) { message = block; return false; }
		Field.Campaign = new() { RecordId = recordId, TollCap = Math.Clamp(tollCap, NationalTollLow, NationalTollHigh) };
		message = $"{OfficeCrew(OfficeRole.NationalPromo).Name} starts calling stations Monday on “{TitleForRecord(recordId)}”, tolls to ${Field.Campaign.TollCap:F0} a week.";
		AddOfficePaper("Campaign instruction", message);
		Changed?.Invoke();
		return true;
	}

	public void EndNationalCampaign() {
		if (!RequireOfficeStaffAction(out _) || Field.Campaign == null) return;
		Field.Campaign = null;
		Changed?.Invoke();
	}

	// ---- The stock date and the trade issue -------------------------------------------------------------------------

	private const int StockDateCopies = 25;

	public int NextIssueDay {
		get {
			int day = SceneDay + 1;
			while (LocalSceneRoomService.Date(day).DayOfWeek != DayOfWeek.Monday) day++;
			return day;
		}
	}

	public IReadOnlyList<(string RegionId, int Copies)> CampaignStock(string recordId) => Label == null ? new List<(string, int)>() :
		EnsureStops().Values.Where(s => s.OnHand.TryGetValue(recordId, out var lot) && lot.Remaining > 0)
			.Select(s => (Region: DistanceModel.GetCityById(s.CityId)?.parentRegionId, Copies: s.OnHand[recordId].Remaining))
			.Where(x => x.Region != null).GroupBy(x => x.Region).OrderBy(g => g.Key, StringComparer.Ordinal)
			.Select(g => (g.Key, g.Sum(x => x.Copies))).ToList();

	/// <summary>Friday is the stock date for Monday's calls: what is in the shops, territory by territory.</summary>
	private void CheckStockDate(int day) {
		if (Field.Campaign is not { } campaign || OfficeCrew(OfficeRole.NationalPromo) is not { } man || !OnDuty(man, day, FieldDayStart)) return;
		var stock = CampaignStock(campaign.RecordId);
		if (stock.Count >= 2 && stock.All(s => s.Copies >= StockDateCopies)) return;
		string lines = stock.Count == 0 ? "Nothing on any shelf." : string.Join("\n", stock.Select(s =>
			$"{ChartManager.Instance?.GetRegionById(s.RegionId)?.regionName ?? s.RegionId}: {s.Copies:N0} copies{(s.Copies < StockDateCopies ? ", short" : "")}."));
		AddOfficePaper("Stock date", $"{man.Name} on “{TitleForRecord(campaign.RecordId)}”, before Monday's calls.\n{lines}");
		Note($"{man.Name}: stock is thin for Monday on “{TitleForRecord(campaign.RecordId)}”.");
	}

	public string IssueAdBlock(string recordId, TradeAdTier tier) =>
		OfficeCrew(OfficeRole.NationalPromo) == null ? "Placing it ahead takes a national promotion man."
		: Field.IssueAd != null ? "An insertion is already booked."
		: !ReleasedRecords.Any(r => r.baseRecord.recordId == recordId) ? "That single isn't out yet."
		: IsMasterOut(recordId) ? "That master is out." : null;

	/// <summary>Space in a dated issue, paid when it's ordered.</summary>
	public bool BookIssueAd(string recordId, TradeAdTier tier, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (IssueAdBlock(recordId, tier) is { } block) { message = block; return false; }
		float cost = TradeAdCost(tier);
		if (Label.cashReserves < cost) { message = $"The {TradeAdTierName(tier)} rate is ${cost:N0}."; return false; }
		OfficeExpense(cost);
		Field.IssueAd = new(recordId, tier, NextIssueDay);
		message = $"{OfficeCrew(OfficeRole.NationalPromo).Name} takes a {TradeAdTierName(tier)} in the trade sheets dated " +
			$"{LocalSceneRoomService.Date(Field.IssueAd.Day).ToHeadlineString()} for “{TitleForRecord(recordId)}”, ${cost:N0}.";
		AddOfficePaper("Insertion order", message);
		Changed?.Invoke();
		return true;
	}

	private void RunIssueAd() {
		if (Field.IssueAd is not { } ad) return;
		Field.IssueAd = null;
		PrintTradeAd(ad.RecordId, ad.Tier);
		Note($"THE TRADE SHEETS: your {TradeAdTierName(ad.Tier)} for “{TitleForRecord(ad.RecordId)}” is in today's issue.");
		Changed?.Invoke();
	}

	private void RunNationalDesk(int day) {
		if (Field.Campaign is not { } campaign || OfficeCrew(OfficeRole.NationalPromo) is not { } man || !OnDuty(man, day, FieldDayStart)) return;
		var regions = SuppliedRegions(campaign.RecordId);
		if (!OfficeSecondLine || regions.Count < 2) {
			Note($"{man.Name} held the campaign: it needs two lines and the record stocked in two territories.");
			return;
		}
		var stations = regions.SelectMany(r => (ChartManager.Instance?.ReporterStationsInRegion(r) ?? Array.Empty<RadioStation>()).Where(s => s != null))
			.OrderBy(s => FieldUnit($"national|{day}|{s.stationId}")).Take(2 + man.Skills[1] / 25).ToList();
		int minutes = 5 + (HasTrait(man.Trait, ChatterboxTrait) ? 1 : 0);
		float spent = 0f;
		var lines = new List<string>();
		foreach (var station in stations) {
			float toll = OfficeTollTo(DistanceModel.GetCityByName(station.cityName)?.cityId, minutes);
			if (spent + toll > campaign.TollCap) break;
			bool has = IsServiced(campaign.RecordId, station.stationId);
			var stock = StockFor(campaign.RecordId);
			if (!has) {
				if (stock == null || stock.PromoRemaining <= 0 || Label.cashReserves < MasterPostage) { lines.Add($"{station.callsign}: no copy to send them."); continue; }
				stock.PromoRemaining--;
				OfficeExpense(MasterPostage);
			}
			spent += toll;
			if (toll > 0f) Office.Tolls.Add(new(NationalToll, campaign.RecordId, man.Name, day, minutes, toll));
			ServiceStation(campaign.RecordId, station.stationId, has ? ReceptionistConviction : Mathf.Lerp(MailingServicedConviction, ReceptionistConviction, man.Skills[0] / 100f),
				ServicingSource.Mailed);
			lines.Add(has ? $"{station.callsign}: called about the copy they have." : $"{station.callsign}: called and posted a copy.");
		}
		if (lines.Count == 0) return;
		if (minutes > 5) lines.Add($"{man.Name} talks: {minutes} minutes a call.");
		AddOfficePaper($"{man.Name}'s station log", $"{string.Join("\n", lines)}\nTolls ${spent:F2}, on the next bill.");
		Changed?.Invoke();
	}

	// ---- Walk-ins and A&R -------------------------------------------------------------------------------------------

	/// <summary>Average callers a week: premises, local standing from 0.5× to 1.5×, and a painted front.</summary>
	public float WalkInsPerWeek => Label == null ? 0f
		: (OfficePremisesLevel switch { 0 => 1f, 1 => 3f, _ => 5f }) * Math.Clamp(.5f + Label.reputation, .5f, 1.5f) * (OwnsFixture(OfficeFixture.PaintedSign) ? 1.35f : 1f);

	private IEnumerable<int> WalkInTimes(int day) {
		float daily = WalkInsPerWeek / 5f;
		int count = (int)daily + (FieldUnit($"walkins|{day}") < daily - (int)daily ? 1 : 0);
		for (int i = 0; i < count; i++) yield return 10 * 60 + (int)(FieldUnit($"walkin-at|{day}|{i}") * 360);
	}

	/// <summary>How many callers come from the office's own town; the rest have travelled in from the region.</summary>
	private const double WalkInFromTown = .8;

	/// <summary>The unsigned acts living in these towns, looking for a deal or not: the same people the local bills are
	/// drawn from. (GetUnsignedArtists holds only acts formally on the market, a handful in the whole country in 1960.)</summary>
	private static List<SimulatedArtist> UnsignedActsIn(IEnumerable<string> towns) {
		int week = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate) / 7;
		return towns.Select(LocalScenePersistenceService.SceneIdFor).Where(s => s != null).Distinct()
			.SelectMany(s => LocalScenePersistenceService.MembersOf(s).Select(id => (Scene: s, Act: ArtistManager.Instance?.GetArtist(id))))
			.Where(x => x.Act is { isActive: true, lifecycleStatus: ArtistLifecycleStatus.Active } && string.IsNullOrEmpty(x.Act.labelId)
				&& LocalScenePersistenceService.SceneIdFor(x.Act.geography?.basePlaceId) == x.Scene && LocalScenePersistenceService.Present(x.Act, x.Scene, week) && !LocalSceneRoomService.AwayInWeek(x.Act, week))
			.Select(x => x.Act).DistinctBy(a => a.artistId).ToList();
	}

	/// <summary>A local unsigned act: mostly ordinary ones, now and then a good one. No quota. <paramref name="calling"/>:
	/// it came to the office, so it wants a deal (ActDisposition reads it hungry); otherwise a scout heard it in town.</summary>
	private SimulatedArtist PickLocalAct(string tag, bool calling) {
		var known = Field.WalkIns.Select(w => w.ArtistId).Concat(notebook.Select(n => n.Artist?.artistId)).ToHashSet();
		int day = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
		List<SimulatedArtist> From(IEnumerable<string> towns) => UnsignedActsIn(towns).Where(a => !known.Contains(a.artistId)
			&& (!calling || ActDisposition.Read(a, Label, day, null).Kind == DealDisposition.Hungry)).ToList();
		var away = ScenePlaceRegistry.PlayableInRegion(Label.homeRegion).Select(p => p.Id).Where(p => p != Label.homeCityId);
		var local = calling && FieldUnit(tag + "|town") >= WalkInFromTown ? From(away) : From(new[] { Label.homeCityId });
		if (local.Count == 0 && calling) local = From(ScenePlaceRegistry.PlayableInRegion(Label.homeRegion).Select(p => p.Id));
		var pool = local
			.Select(a => (Act: a, Read: ExecutionRead(a))).OrderByDescending(a => a.Read).ThenBy(a => a.Act.artistId, StringComparer.Ordinal).ToList();
		if (pool.Count == 0) return null;
		double roll = FieldUnit(tag + "|class"), within = FieldUnit(tag + "|pick");
		var (from, to) = roll < .01 ? (0.0, .05) : roll < .11 ? (.05, .30) : (.30, 1.0);
		return pool[Math.Clamp((int)((from + within * (to - from)) * pool.Count), 0, pool.Count - 1)].Act;
	}

	private void HearAct(OfficeWalkIn visit, SimulatedArtist artist, string listener, int ear) {
		float noise = (float)(FieldUnit($"ear|{visit.Number}|{listener}") - .5) * (.45f - ear * .0035f);
		visit.State = WalkInState.Heard;
		visit.HeardBy = listener;
		visit.ReadQuality = Math.Clamp(ExecutionRead(artist) + noise, 0f, 1f);
		visit.ReadConfidence = Math.Clamp(.35f + ear / 200f, 0f, .85f);
		visit.Verdict = visit.ReadQuality >= .72f ? "Something exceptional" : visit.ReadQuality >= .55f ? "Worth developing" : "Not for the current list";
	}

	private void AddWalkIn(OfficeWalkIn visit) {
		Field.WalkIns.Insert(0, visit);
		while (Field.WalkIns.Count > MaxWalkIns) Field.WalkIns.RemoveAt(Field.WalkIns.Count - 1);
	}

	private OfficeCrewMember ListenerOnDuty(int day, int minute) => new[] { OfficeRole.Scout, OfficeRole.Arranger, OfficeRole.Producer }
		.Select(OfficeCrew).FirstOrDefault(m => OnDuty(m, day, minute) && m.BusyUntil <= day * MinutesPerDay + minute);

	private void ReceiveWalkIn(int day, int minute, int ordinal) {
		var listener = ListenerOnDuty(day, minute);
		bool desk = SecretaryShiftAt(day, minute, out _);
		bool owner = AtHome && (!Office.Storefront || AtOfficeDesk);
		bool tape = FieldUnit($"walkin-tape|{day}|{ordinal}") < (listener != null || desk || owner ? .8 : .25);
		if (listener == null && !desk && !owner && !tape) { Field.MissedVisitors++; return; }
		var artist = PickLocalAct($"walkin|{day}|{ordinal}", true);
		if (artist == null) return;
		var visit = new OfficeWalkIn { Number = ++Field.WalkNumber, ArtistId = artist.artistId, Name = artist.stageName, Day = day, Minute = minute,
			Tape = tape, ReceivedBy = listener?.Name ?? (desk ? OfficeEmployee.Person.Name : owner ? "you" : "nobody: a tape was under the door") };
		if (listener != null) {
			HearAct(visit, artist, listener.Name, listener.Skills[0]);
			listener.BusyUntil = day * MinutesPerDay + minute + 20;
		}
		AddWalkIn(visit);
		Changed?.Invoke();
	}

	/// <summary>The scout's evening out: about every other night there's somebody to report.</summary>
	private void ScoutReport(int day) {
		if (!Field.ScoutNights || OfficeCrew(OfficeRole.Scout) is not { } scout || scout.Paused || day < scout.StartDay || day >= scout.PaidThrough) return;
		if (Label.cashReserves < 3f) return;
		OfficeExpense(3f);
		if (FieldUnit($"scout|{day}") >= .3 + scout.Skills[1] / 250.0) return;
		var artist = PickLocalAct($"scout|{day}", false);
		if (artist == null) return;
		var visit = new OfficeWalkIn { Number = ++Field.WalkNumber, ArtistId = artist.artistId, Name = artist.stageName, Day = day, Minute = 21 * 60,
			Scouted = true, ReceivedBy = scout.Name };
		HearAct(visit, artist, scout.Name, scout.Skills[0]);
		AddWalkIn(visit);
		Note($"{scout.Name} heard {artist.stageName} last night: {visit.Verdict.ToLowerInvariant()}.");
		Changed?.Invoke();
	}

	public void SetScoutNights(bool on) {
		if (!RequireOfficeStaffAction(out _) || OfficeCrew(OfficeRole.Scout) == null) return;
		AdvanceOfficeWork(OfficeNow);
		Field.ScoutNights = on;
		Changed?.Invoke();
	}

	public bool HearWalkIn(int number, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var visit = Field.WalkIns.FirstOrDefault(w => w.Number == number);
		var artist = visit == null ? null : ArtistManager.Instance?.GetArtist(visit.ArtistId);
		if (artist == null || visit.State != WalkInState.Waiting) { message = "There's nothing waiting under that name."; return false; }
		if (!visit.Tape) { message = "They didn't leave anything to play."; return false; }
		if (!DeskSpendMinutes(15)) { message = "A side takes fifteen minutes."; return false; }
		HearAct(visit, artist, "You", (int)Math.Round(InstinctAbility(ExecutiveVoice.Ear) * 100));
		message = $"{visit.Name}: {visit.Verdict.ToLowerInvariant()}.";
		Changed?.Invoke();
		return true;
	}

	public bool NoteWalkIn(int number, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var visit = Field.WalkIns.FirstOrDefault(w => w.Number == number);
		var artist = visit == null ? null : ArtistManager.Instance?.GetArtist(visit.ArtistId);
		if (artist == null || artist.labelId != null) { message = "They've made other arrangements."; return false; }
		var prospect = new Prospect { Artist = artist, Venue = ScoutingVenue.ClubsAndRoadhouses, CityId = Label.homeCityId,
			ReadQuality = visit.State == WalkInState.Heard ? visit.ReadQuality : .4f, ReadConfidence = visit.State == WalkInState.Heard ? visit.ReadConfidence : .2f,
			AskingAdvance = VenueAdvanceAsk(artist, ScoutingVenue.ClubsAndRoadhouses, AskScaleFor(Label.homeCityId)),
			Note = visit.Scouted ? $"{visit.ReceivedBy} heard them." : "Came to the office door." };
		if (!AddToNotebook(prospect, out message)) return false;
		visit.State = WalkInState.Noted;
		Changed?.Invoke();
		return true;
	}

	public bool ReturnWalkIn(int number, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var visit = Field.WalkIns.FirstOrDefault(w => w.Number == number);
		if (visit == null || visit.State is WalkInState.Returned or WalkInState.Noted) { message = "That card is already dealt with."; return false; }
		visit.State = WalkInState.Returned;
		message = visit.Tape ? $"{visit.Name}'s tape goes back in the post." : $"Filed {visit.Name}'s card.";
		Changed?.Invoke();
		return true;
	}

	// ---- Save -------------------------------------------------------------------------------------------------------

	private static OfficeFieldBook CopyField(OfficeFieldBook field) => field == null ? new() : field with {
		Date = field.Date is { } d ? d with { People = d.People.ToList(), Songs = d.Songs.ToList() } : null,
		Route = field.Route is { } r ? r with { Towns = r.Towns.ToList() } : null,
		Promo = field.Promo is { } p ? p with { Cities = p.Cities.ToList() } : null,
		Campaign = field.Campaign is { } c ? c with { } : null,
		IssueAd = field.IssueAd,
		ProjectWeeks = field.ProjectWeeks?.ToList() ?? new(),
		WalkIns = field.WalkIns?.Select(w => w with { }).ToList() ?? new(),
		NotedSides = field.NotedSides?.ToList() ?? new()
	};
}
