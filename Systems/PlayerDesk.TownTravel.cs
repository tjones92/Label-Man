using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDesk {
	internal const string TownOffice = "office", TownStudio = "studio", TownBandRoom = "band_room";
	internal enum TownMode { Walk, Bus, Car }
	internal readonly record struct TownTrip(int Minutes, float Fare);

	private readonly Dictionary<string, TownMapLayout> townLayouts = new(StringComparer.Ordinal);
	private string townStopId;

	internal string TownLocation => InStudio ? TownStudio : PresentRoomId ?? townStopId ?? TownOffice;
	internal bool IsAtTownStop(string stopId) => TownLocation == stopId;
	internal string TownStopName(string stopId) => stopId switch {
		TownOffice => AtHome ? "the office" : "the motel",
		TownStudio => "the studio",
		TownBandRoom => "the band room",
		_ => SceneRoomCatalog.Get(stopId)?.Name ?? GetStop(stopId)?.DisplayName ??
			(Enum.TryParse<ScoutingVenue>(stopId, out var venue) ? venue.ToString() : "this stop")
	};

	internal TownMapLayout TownLayout(string cityId) {
		if (townLayouts.TryGetValue(cityId, out var layout)) return layout;
		var stops = StopsInCity(cityId).ToArray();
		var shops = stops.Where(stop => stop.Kind == StopKind.Shop).Select(stop => (stop.StopId, true));
		var fixedStops = new[] { TownOffice, TownStudio, TownBandRoom };
		var rooms = SceneRoomCatalog.ForPlace(LocalScenePersistenceService.SceneIdFor(cityId)).ToLookup(room => room.Kind == SceneRoomKind.TeenHop, room => room.Id);
		var accounts = stops.Where(stop => stop.Kind != StopKind.Shop).Select(stop => stop.StopId);
		var locations = fixedStops.Concat(rooms[false]).Concat(Enum.GetNames<ScoutingVenue>()).Concat(accounts)
			.Concat(rooms[true]);   // last, so the teen dance moves no pin that was there before it
		return townLayouts[cityId] = new TownMapLayout(cityId, shops.Concat(locations.Select(id => (id, false))));
	}

	internal TownTrip TownTravelQuote(string stopId, TownMode mode) => TownTravelQuote(CurrentCityId, TownLocation, stopId, mode);

	internal int LocalTravelMinutesTo(string stopId, string originId = null) =>
		QuickestFreeTrip(CurrentCityId, originId ?? TownLocation, stopId);

	private TownTrip TownTravelQuote(string cityId, string originId, string stopId, TownMode mode) {
		if (cityId == null || originId == stopId) return default;
		var points = TownLayout(cityId).Positions;
		if (!points.TryGetValue(originId, out var from) || !points.TryGetValue(stopId, out var to)) return default;
		// Treat a schematic sheet as a five-by-four-mile core. Allow for turns, waiting and parking.
		float miles = ((from - to) * new Vector2(5f, 4f)).Length() * 1.25f;
		float minutes = mode switch {
			TownMode.Car => 5f + miles * 60f / 20f,
			TownMode.Bus => 10f + miles * 60f / 12f,
			_ => miles * 60f / 3f
		};
		return new(Math.Max(5, 5 * (int)Math.Ceiling(minutes / 5f)), mode == TownMode.Bus ? BusErrandFare / 2 : 0f);
	}

	// The listening shortcut uses the quickest free trip. The map also offers the local bus.
	internal int SceneRoomTravelMinutes(string roomId, string cityId = null, bool fromDayStart = false) {
		cityId ??= CurrentCityId;
		string from = fromDayStart || cityId != CurrentCityId ? TownOffice : TownLocation;
		return QuickestFreeTrip(cityId, from, roomId);
	}

	private int QuickestFreeTrip(string cityId, string originId, string stopId) {
		int walking = TownTravelQuote(cityId, originId, stopId, TownMode.Walk).Minutes;
		return HasCar ? Math.Min(walking, TownTravelQuote(cityId, originId, stopId, TownMode.Car).Minutes) : walking;
	}

	private void MarkAtTownStop(string stopId) {
		LeaveSceneRoom();
		scoutingKnowledge.Visit = null;
		townStopId = stopId == TownOffice ? null : stopId;
		if (SceneRoomCatalog.Get(stopId) != null) MarkAtSceneRoom(stopId);
	}

	internal TownMode DefaultTownMode(string stopId) =>
		HasCar && TownTravelQuote(stopId, TownMode.Car).Minutes < TownTravelQuote(stopId, TownMode.Walk).Minutes
			? TownMode.Car : TownMode.Walk;

	internal string TownTravelBlocked(string stopId, TownMode mode) {
		if (!HasLabel || IsGameOver || CurrentCityId == null || !TownLayout(CurrentCityId).Positions.ContainsKey(stopId))
			return "This stop is unavailable.";
		if (IsAtTownStop(stopId)) return "You're already here.";
		if (InStudio) return "Finish or abandon the studio date before leaving.";
		if (mode == TownMode.Car && !HasCar) return "You don't have a car.";
		var trip = TownTravelQuote(stopId, mode);
		if (TimeManager.Instance == null || stopId != TownOffice && !TimeManager.Instance.CanAffordMinutes(trip.Minutes))
			return "This trip runs past the end of your working day.";
		if (trip.Fare > 0 && Label.cashReserves < trip.Fare) return $"The fare is ${trip.Fare:N2}.";
		return null;
	}

	internal bool TravelInTown(string stopId, TownMode mode, out string message) {
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.TownTravel);
		message = TownTravelBlocked(stopId, mode);
		if (message != null) return false;
		var trip = TownTravelQuote(stopId, mode);
		var clock = TimeManager.Instance;
		// A late set or date can run out the day. The trip back still counts toward the night's hours.
		bool spent = stopId == TownOffice
			? clock.SpendVenueMinutes(trip.Minutes, Math.Max(clock.DayStopMinute, NowMinute + trip.Minutes))
			: clock.SpendMinutes(trip.Minutes);
		if (!spent) { message = "There isn't enough time left for this trip."; return false; }
		if (trip.Fare > 0) { Label.cashReserves -= trip.Fare; Label.monthlyExpenses += trip.Fare; }
		MarkAtTownStop(stopId);
		LearnShopStock(GetStop(stopId));
		message = $"You reach {TownStopName(stopId)} at {ClockText(NowMinute)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}
}
