using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A room the label could book today: the staffed snapshot, the drive to reach it, and whether the door is
/// open. Built fresh for each booking card; nothing here is saved or draws gameplay randomness.</summary>
public sealed class StudioRoomOffer {
    public StudioRoomSnapshot Room;
    public PlayerDesk.StudioTier Tier;
    /// <summary>Hours to get there the way the player travels now: the car, the bus with its wait, or a cab.</summary>
    public int DriveHours;
    /// <summary>All the travel money paid on setting out: the gas, or the player's fare and the band's.</summary>
    public float Gas;
    /// <summary>The band's part of <see cref="Gas"/>: return tickets on the bus, or a second cab there and back. Nothing in a car.</summary>
    public float BandFares;
    public PlayerDesk.TransportMode Mode;
    /// <summary>What the player's own way home will cost when the date is done.</summary>
    public float HomeCost => Gas - BandFares;
    /// <summary>Why nobody will take the player there (a cab's range). Null when the trip can be made.</summary>
    public string NoRide;
    public string Ride => Mode switch { PlayerDesk.TransportMode.Bus => "bus ride", PlayerDesk.TransportMode.Taxi => "cab ride", _ => "drive" };
    public string FareWord => Mode == PlayerDesk.TransportMode.Car ? "gas" : "fares";
    public bool Local => DriveHours == 0;
    /// <summary>Too far to drive and record the same day: the band drives up and stays the night.</summary>
    public bool Overnight => DriveHours > PlayerDesk.MaxStudioDriveHours;
    /// <summary>The band's motel for a night, should the label drive up the day before.</summary>
    public float BandLodging;
    /// <summary>The date this card's staffing is for: tomorrow for an overnight room, otherwise today.</summary>
    public GameDate StaffedFor;
    /// <summary>A specialist owner's terms for this act. Null at an ordinary room.</summary>
    public StudioHousePlan House;
    /// <summary>Who opened a specialist room's door, in a sentence. Null for an ordinary room.</summary>
    public string Introduction;
    /// <summary>Why this room cannot be booked. Null when it can.</summary>
    public string Locked;
    public List<StudioPeople.Engineer> Engineers = new();
}

/// <summary>Studio slice 2: rooms in other towns, specialist rooms reached through contacts, and asking for an
/// engineer by name. Player-only, inside the incremental studio flow.</summary>
public partial class PlayerDesk {
    /// <summary>The longest drive a studio date will be planned around: it must leave a full date before the hard stop.</summary>
    public const int MaxStudioDriveHours = 6;
    public const int MaxOutOfTownRooms = 3;

    private GameDate StudioToday => TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;

    /// <summary>The rooms to show on the booking sheet: every local room, the town's specialist room, then up to three
    /// rooms in reachable towns whose studios beat home's. A sparse town still gets its modest local service.</summary>
    public List<string> StudioRoomIds() {
        var ids = new List<string>();
        if (Label == null) return ids;
        // Up with the band on a studio trip: the rooms in the town you're in.
        // Where a roster act is stopping on the road, with you in town: that town's rooms, and only those.
        if (StudioExperience.Enabled && !AtHome && Roster.Any(a => RoadStudioTown(a.artistId) != null) && CurrentCity is { } stop) {
            ids.AddRange(StudioRoomCatalog.Available(stop.cityId, stop.parentRegionId).Select(t => StudioRoomCatalog.LocalId(stop.cityId, t)));
            if (StudioRoomCatalog.HasSpecialist(stop.cityId, stop.parentRegionId)) ids.Add(StudioRoomCatalog.SpecialistId(stop.cityId));
            return ids;
        }
        if (StudioExperience.Enabled && studioTrip != null && CurrentCityId == studioTrip.CityId) {
            var here = DistanceModel.GetCityById(studioTrip.CityId);
            ids.AddRange(StudioRoomCatalog.Available(here.cityId, here.parentRegionId).Select(t => StudioRoomCatalog.LocalId(here.cityId, t)));
            if (StudioRoomCatalog.HasSpecialist(here.cityId, here.parentRegionId)) ids.Add(StudioRoomCatalog.SpecialistId(here.cityId));
            if (!ids.Contains(studioTrip.RoomId)) ids.Add(studioTrip.RoomId);
            return ids;
        }
        ids.AddRange(StudioRoomCatalog.Available(Label.homeCityId, Label.homeRegion).Select(t => StudioRoomCatalog.LocalId(Label.homeCityId, t)));
        if (!StudioExperience.Enabled) return ids;
        if (OwnedRoomWorking && !OwnedRoomDown && OfficeCrew(OfficeRole.Engineer) is { Paused: false } own && own.StartDay <= SceneDay) ids.Add(OwnedRoomId);
        if (StudioRoomCatalog.HasSpecialist(Label.homeCityId, Label.homeRegion)) ids.Add(StudioRoomCatalog.SpecialistId(Label.homeCityId));
        var home = DistanceModel.GetCityById(Label.homeCityId);
        float homeQuality = StudioQualityIn(Label.homeCityId, Label.homeRegion);
        var reachable = DistanceModel.GetCities()
            .Where(c => c.cityId != Label.homeCityId && CanReach(home, c) && TravelQuote(Label.homeCityId, c.cityId).Hours <= MaxOvernightDriveHours)
            .Select(c => (City: c, Quality: StudioQualityIn(c.cityId, c.parentRegionId), Hours: TravelQuote(Label.homeCityId, c.cityId).Hours))
            .Where(x => x.Quality > homeQuality + .05f || StudioRoomCatalog.HasSpecialist(x.City.cityId, x.City.parentRegionId))
            .OrderBy(x => TravelRefusal(Label.homeCityId, x.City.cityId, ActiveMode) != null)   // towns a cab will go to come first
            .ThenByDescending(x => x.Quality).ThenBy(x => x.Hours).ThenBy(x => x.City.cityId, StringComparer.Ordinal).ToList();
        // A day's drive first, then up to two rooms worth driving up for the night before.
        var away = reachable.Where(x => x.Hours <= MaxStudioDriveHours).Take(MaxOutOfTownRooms)
            .Concat(reachable.Where(x => x.Hours > MaxStudioDriveHours).Take(MaxOvernightRooms));
        foreach (var x in away)
            ids.Add(StudioRoomCatalog.HasSpecialist(x.City.cityId, x.City.parentRegionId) ? StudioRoomCatalog.SpecialistId(x.City.cityId)
                : StudioRoomCatalog.LocalId(x.City.cityId, StudioRoomCatalog.Available(x.City.cityId, x.City.parentRegionId)[^1]));
        return ids;
    }

    /// <summary>The bookable room snapshot for a date (today unless given), with its renown and rate, the engineer on
    /// duty (or the one asked for) and any remembered work with this act. Null for an unknown room.</summary>
    public StudioRoomSnapshot StudioRoom(string roomId, string artistId, string engineerId = null, GameDate? on = null) {
        var room = StudioRoomCatalog.ById(roomId, out var tier);
        if (room == null || !StudioExperience.Enabled) return room;
        if (roomId == OwnedRoomId) return OwnedStudioRoom(artistId);
        var date = on ?? StudioToday;
        ApplyStudioRenown(room, artistId, date);
        StudioRoomCatalog.Staff(room, tier, date, engineerId);
        if (engineerId != null && room.EngineerId != engineerId && StudioGuestEngineer(room, artistId, engineerId, date, out var guest, out var home) == null)
            StudioPeople.SeatGuest(room, guest, home);
        var last = StudioPeople.LastWith(studioVisits, room.EngineerId, artistId);
        room.FamiliarDates = studioVisits.Count(v => v.EngineerId == room.EngineerId && v.ArtistId == artistId);
        room.SetupMinutes = StudioPeople.SetupMinutes(room, last != null);
        // A visiting engineer learns the board first, unless they've engineered a date for the label in this room before.
        if (room.EngineerHomeRoomId != null && !studioVisits.Any(v => v.EngineerId == room.EngineerId && v.RoomId == room.Id))
            room.SetupMinutes += StudioPeople.GuestSetupMinutes;
        return room;
    }

    /// <summary>Whether an engineer from another room in town can come and run the board here on this date: null when
    /// they can (with them and their room), otherwise why not. Engineers were mostly staff, so only an engineer the label
    /// has worked with is asked; they come on a quiet day at their own room, and a specialist owner keeps his own board.
    /// Pure and keyed: asking draws no gameplay randomness.</summary>
    public string StudioGuestEngineer(StudioRoomSnapshot host, string artistId, string engineerId, GameDate date, out StudioPeople.Engineer guest, out StudioRoomSnapshot home) {
        guest = null; home = null;
        string homeId = StudioPeople.HomeRoomId(engineerId);
        if (host == null || homeId == null || homeId == host.Id) return "That engineer is not in the building today.";
        home = StudioRoomCatalog.ById(homeId, out var homeTier);
        var known = studioVisits.FirstOrDefault(v => v.EngineerId == engineerId);
        if (home == null || known == null) return "The label hasn't worked with that engineer, so there's nobody to ask.";
        string first = known.EngineerName?.Split(' ')[0] ?? "The engineer";
        if (home.CityId != host.CityId) return $"{first} works at {home.Name} in {DistanceModel.GetCityById(home.CityId)?.name ?? "another town"}; book that room to work with them.";
        if (host.Specialist) return $"{host.Name}'s owner keeps his own engineers on the board.";
        ApplyStudioRenown(home, artistId, date);
        guest = StudioPeople.Engineers(home, homeTier, date).FirstOrDefault(e => e.Id == engineerId);
        if (guest == null) return "The label hasn't worked with that engineer, so there's nobody to ask.";
        if (guest.Away) return $"{first} is cutting a date out of town that day.";
        // The chief comes out on a day the regulars haven't booked him; the second when the chief is minding the room.
        bool busy = guest.Chief ? !guest.OnByDefault : !StudioPeople.Engineers(home, homeTier, date).First(e => e.Chief).OnByDefault;
        if (busy || StudioBookedSolid(home, date) != null) return $"{first} is on the board at {home.Name} that day.";
        return null;
    }

    /// <summary>Engineers the label has worked with at other ordinary rooms in this room's town, each with why they can't
    /// come (null when they can). For the booking card. Empty at a specialist room.</summary>
    public List<(StudioPeople.Engineer Engineer, StudioRoomSnapshot Home, float Fee, string Refusal)> StudioGuestEngineers(StudioRoomSnapshot host, string artistId, GameDate date) {
        var list = new List<(StudioPeople.Engineer, StudioRoomSnapshot, float, string)>();
        if (host == null || host.Specialist || !StudioExperience.Enabled) return list;
        foreach (string id in studioVisits.Select(v => v.EngineerId).Distinct().OrderBy(id => id, StringComparer.Ordinal)) {
            string homeId = StudioPeople.HomeRoomId(id);
            if (homeId == host.Id || homeId == OwnedRoomId || StudioRoomCatalog.ById(homeId, out var tier) is not { } shape || shape.CityId != host.CityId) continue;
            string refusal = StudioGuestEngineer(host, artistId, id, date, out var guest, out var home);
            guest ??= home == null ? null : StudioPeople.Engineers(home, tier, date).FirstOrDefault(e => e.Id == id);
            if (guest == null) continue;
            list.Add((guest, home, StudioPeople.GuestFee(home, guest.Chief), refusal));
        }
        return list;
    }

    public StudioRoomSnapshot StudioRoomFor(StudioTier tier, string artistId) =>
        StudioRoom(StudioRoomCatalog.LocalId(Label.homeCityId, tier), artistId);

    public StudioRoomOffer StudioOffer(string roomId, string artistId, string engineerId = null) {
        var shape = StudioRoomCatalog.ById(roomId, out var tier);
        if (shape == null) return null;
        // Trips are quoted from home; a room in the town you're already in for a studio trip is no trip at all.
        var offer = new StudioRoomOffer { Tier = tier, Mode = ActiveMode };
        var artist = ArtistManager.Instance?.GetArtist(artistId ?? "");
        if (shape.CityId != Label.homeCityId && shape.CityId != CurrentCityId) QuoteStudioTravel(offer, shape.CityId, artist);
        offer.StaffedFor = offer.Overnight ? StudioToday.NextDay() : StudioToday;
        var room = offer.Room = StudioRoom(roomId, artistId, engineerId, offer.StaffedFor);
        if (MarketSeasonality.Enabled && room.Id != OwnedRoomId)
            room.HourlyRate = Mathf.Round(room.HourlyRate * MarketSeasonality.GetRecordingCostMultiplier(offer.StaffedFor.year, offer.StaffedFor.month, liveTick: true));
        offer.Locked = offer.NoRide;
        if (StudioExperience.Enabled) {
            offer.Engineers = room.Id != OwnedRoomId ? StudioPeople.Engineers(room, tier, offer.StaffedFor)
                : new() { new() { Id = room.EngineerId, Name = room.EngineerName, Chief = true, OnByDefault = true, Ear = room.EngineerEar, Hands = room.EngineerHands, Habit = room.EngineerHabit } };
            if (artist != null) offer.BandLodging = BandLodgingPerNight(ActivePeople(artist).Count);
        }
        if (room.Specialist) {
            offer.Introduction = StudioIntroduction(room);
            if (offer.Introduction == null) {
                string city = DistanceModel.GetCityById(room.CityId)?.name ?? "town";
                offer.Locked ??= $"{room.Name} books its regulars and people who come recommended. A disc jockey in {city} who knows you, " +
                    $"or a session player there who knows one of your acts, could introduce you.";
            }
        }
        if (StudioExperience.Enabled) {
            offer.Locked ??= StudioBookedSolid(room, offer.StaffedFor);
            if (room.Specialist && artist != null) {
                // The house band is booked for the working day the date would fall in.
                var clock = TimeManager.Instance;
                int start = offer.Overnight ? (clock?.WorkdayStartHour ?? 9) * 60 : (clock?.CurrentHour ?? 9) * 60 + (clock?.CurrentMinute ?? 0) + offer.DriveHours * 60;
                offer.House = StudioHouseBand(room, artist, offer.StaffedFor, start, Math.Max((clock?.NightStartHour ?? 21) * 60, start + MinSessionHours * 60));
                offer.Locked ??= offer.House?.Locked;
            }
        }
        return offer;
    }

    /// <summary>Hourly room rate plus the chief's premium when asked for by name, for the booked hours.</summary>
    public static float StudioRoomCost(StudioRoomSnapshot room, int hours) =>
        (room.HourlyRate + room.EngineerPremium) * Mathf.Clamp(hours, MinSessionHours, MaxSessionHours);

    /// <summary>Who could get the label through a specialist room's door, in a sentence; null when nobody can. Read-only:
    /// it books nobody, spends nothing and draws no randomness.</summary>
    public string StudioIntroduction(StudioRoomSnapshot room) {
        if (room == null) return null;
        if (studioVisits.Any(v => v.RoomId == room.Id)) return "You have cut a date here before; the owner knows the label.";
        var city = DistanceModel.GetCityById(room.CityId);
        foreach (var entry in rolodex.Where(e => e.state >= DiscoveryState.Known).OrderBy(e => e.djId, StringComparer.Ordinal)) {
            var station = ChartManager.Instance?.GetRadioStation(entry.stationId);
            if (station != null && city != null && station.cityName == city.name)
                return $"{entry.displayName} at {station.callsign} put in a word with the owner.";
        }
        var members = Roster.Where(a => a.lifecycleStatus == ArtistLifecycleStatus.Active)
            .SelectMany(a => a.members.Where(m => m.isActive && !string.IsNullOrEmpty(m.personId)).Select(m => (Act: a, Member: m))).ToList();
        foreach (var player in SessionEmploymentService.ListeningCandidates(room.CityId, LocalSceneRoomService.Day(StudioToday))) {
            foreach (var (act, member) in members) {
                if (member.personId == player.personId) continue;
                var edge = ContactNetworkService.Edge(player.personId, member.personId);
                if (edge == null || edge.Fallout) continue;
                return $"{player.FullName} works sessions there and vouched for the label: {ContactNetworkService.HowTheyKnow(player.personId, member.personId)} " +
                    $"with {member.firstName} of {act.stageName}.";
            }
        }
        return null;
    }

    /// <summary>Studio work needs the player at the booked room: home for a local date, the room's town for one away.</summary>
    private bool RequireAtStudio(PendingSession session, out string message) {
        string city = session.Room?.CityId ?? Label?.homeCityId;
        if (CurrentCityId == city) { message = string.Empty; return true; }
        message = $"You're not at {session.Room?.Name ?? "the studio"}. Drive back to {DistanceModel.GetCityById(city)?.name ?? "town"} to keep working.";
        return false;
    }

    /// <summary>Where the player stands after a date in another town: there, with the drive home still to make.</summary>
    private string AwayFromHomeNote() => AtHome ? "" : $" You're in {CurrentCity?.name}; drive home when you're ready.";
}
