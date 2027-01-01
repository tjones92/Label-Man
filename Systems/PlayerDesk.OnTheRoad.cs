using System;
using System.Linq;

/// <summary>What you can be told about acts on the road (TouringOnStageDirective.md §6, slice 4): where a visitor is from and when it leaves,
/// and when an act that lives here is back. Everything said comes from the road diary; with <c>--touring-on-stage</c> off every line is null.</summary>
public partial class PlayerDesk {
	/// <summary>A day as you'd say it: the weekday if it's within the week, otherwise with its date.</summary>
	private string SaidDay(int day) {
		var date = LocalSceneRoomService.Date(day);
		return day - SceneDay is >= 0 and < 7 ? date.DayName : $"{date.DayName}, {date.ShortMonthName} {date.day}";
	}

	/// <summary>Under a visitor's name on a bill: "From Chicago, through Saturday, then on to Denver." Null for an act that lives in the town.</summary>
	public string VisitorLine(string artistId, string placeId, int day) {
		if (LocalSceneRoomService.StopAt(artistId, placeId, day) is not { } at) return null;
		return $"From {TourTown(at.Tour.HomeId)}, {StayWords(at.Stop)}, {NextWords(at.Tour, at.Stop)}.";
	}
	private string StayWords(RoadStop stop) => stop.Days.Count == 1 ? "here one night" : stop.Days[^1] == SceneDay ? "last night here tonight" : "through " + SaidDay(stop.Days[^1]);
	private static string NextWords(RoadTour tour, RoadStop stop) => LocalSceneRoomService.NextStop(tour, stop.Days[^1]) is { } next ? "then on to " + TourTown(next.PlaceId)
		: LocalSceneRoomService.NightsLeft(tour, stop.Days[^1]) ? "then back on the road" : "then home";

	/// <summary>Where an act is, when it isn't simply at home in this town. Null if it is, or if nobody is on the road.</summary>
	public string RoadWord(string artistId) {
		var act = ArtistManager.Instance?.GetArtist(artistId);
		if (act == null || !LocalSceneRoomService.RoadDiary || act.lifecycleStatus != ArtistLifecycleStatus.Active) return null;
		int today = SceneDay;
		string here = LocalScenePersistenceService.SceneIdFor(CurrentCityId), home = LocalScenePersistenceService.SceneIdFor(act.geography?.basePlaceId);
		if (LocalSceneRoomService.StopAt(artistId, here, today) is { } now)
			return $"In town {(now.Stop.Days[^1] == today ? "tonight only" : "through " + SaidDay(now.Stop.Days[^1]))}, {NextWords(now.Tour, now.Stop)}.";
		if (act.isPlayerOwned) return null;
		var tour = LocalSceneRoomService.TourInWeek(artistId, today / 7);
		if (tour == null) {
			if (home != here) return home == null ? null : $"Home in {TourTown(home)}.";
			return LocalSceneRoomService.TourInWeek(artistId, today / 7 + 1) is { } leaving
				? $"They leave on a tour {SaidDay(leaving.FirstWeek * 7)}, and they're back {SaidDay(LocalSceneRoomService.HomeDay(artistId, leaving.FirstWeek * 7))}." : null;
		}
		if (tour.Stops.Find(s => s.PlaceId == here && s.Days[0] > today) is { } coming) return $"On the road. They play here {SaidDay(coming.Days[0])}.";
		if (home == here) return $"Out on the road until {SaidDay(LocalSceneRoomService.HomeDay(artistId, today))}.";
		// Seen here earlier on the same trip: the room knows where they said they were going.
		if (tour.Stops.FindLast(s => s.PlaceId == here && s.Days[^1] < today) is { } been && LocalSceneRoomService.NextStop(tour, been.Days[^1]) is { } went)
			return $"They went on to {TourTown(went.PlaceId)}.";
		return "On the road, a long way from here.";
	}

	/// <summary>Why no date is posted for an act you're after.</summary>
	public string NoDateWord(string artistId) => RoadWord(artistId) ?? "Their next date isn't posted yet.";

	/// <summary>The name closing a room on a night not yet drawn up, as its booker would tell you. Null if none is coming.</summary>
	public static string HeadlinerComing(string roomId, int day) =>
		ArtistManager.Instance?.GetArtist(LocalSceneRoomService.NameBooked(roomId, day))?.stageName;

	// ---- Shows in town, from the diary ------------------------------------------------------------------------------------

	/// <summary>Writes up every name with a hall or a room here in the next week. Nobody is sent: some weeks there is nobody.</summary>
	private void RealShowsAtDawn(string city, int day) {
		string scene = LocalScenePersistenceService.SceneIdFor(city);
		if (scene == null) return;
		// A tour called off, or an act that broke up, strikes its show.
		townShows.RemoveAll(s => s.Nights != null && s.DepartureDay >= day && LocalSceneRoomService.StopAt(s.ArtistId, s.PlaceId, Math.Max(day, s.ArrivalDay)) == null);
		var fresh = LocalSceneRoomService.NamesComing(scene, day, day + 7)
			.Where(n => !townShows.Any(s => s.Nights != null && s.ArtistId == n.Act.artistId && s.PlaceId == scene && s.ArrivalDay == n.Stop.Days[0]))
			.Select(n => NewTownShow(scene, n.Act, n.Stop, day)).OrderBy(s => s.ArrivalDay).ThenBy(s => s.ChartPosition).ThenBy(s => s.ArtistId, StringComparer.Ordinal).ToList();
		// A package is one show, under its biggest name.
		var billed = townShows.Concat(fresh).Where(s => s.With != null).ToList();
		fresh.RemoveAll(s => s.With != null && billed.Any(b => b != s && b.ArrivalDay == s.ArrivalDay && b.PlaceId == s.PlaceId && b.With.Contains(s.ArtistName) && billed.IndexOf(b) < billed.IndexOf(s)));
		if (fresh.Count == 0) return;
		townShows.AddRange(fresh);
		// A hall show pulls a crowd across town; a name in one of our rooms is already in that room's own house.
		foreach (var show in fresh.Where(s => s.RoomId == null)) AddCompetition(show);
		// The best known first, and the rest counted: a big town has a dozen in a week.
		var told = fresh.OrderBy(s => s.ChartPosition).ThenBy(s => s.ArrivalDay).Take(5).OrderBy(s => s.ArrivalDay).ToList();
		string list = string.Join("; ", told.Select(s => $"{s.ArtistName}{(s.With == null ? "" : $" and {s.With.Count} more on a package")}, {SaidDay(s.ArrivalDay)}{(s.RoomId == null ? "" : " at " + SceneRoomCatalog.Get(s.RoomId).Name)}"));
		AddOfficePaper("Coming to town", $"{list}{(fresh.Count > told.Count ? $"; and {fresh.Count - told.Count} more" : "")}.");
		Note($"Coming to {TourTown(scene)}: {list}{(fresh.Count > told.Count ? $", and {fresh.Count - told.Count} more" : "")}.");
	}

	private static TownShow NewTownShow(string scene, SimulatedArtist star, RoadStop stop, int day) {
		int year = LocalSceneRoomService.Date(stop.Days[0]).year, position = ChartManager.Instance?.GetRecordsForLabel(star.labelId ?? "")
			?.Where(r => r.baseRecord?.artistId == star.artistId && r.currentPosition > 0).Select(r => r.currentPosition).DefaultIfEmpty(0).Min() ?? 0;
		var room = SceneRoomCatalog.Get(stop.RoomId);
		var with = LocalSceneRoomService.SameBill(star.artistId, stop).Select(a => a.stageName).ToList();
		return new TownShow {
			With = with.Count > 0 ? with : null,
			Id = $"show|{scene}|{star.artistId}|{stop.Days[0]}", ArtistId = star.artistId, ArtistName = star.stageName, LabelId = star.labelId, Genre = (int)star.primaryGenre,
			ChartPosition = position > 0 ? position : OffTheChart, PlaceId = scene, ArrivalDay = stop.Days[0], DepartureDay = stop.Days[^1], Nights = stop.Days.ToList(), RoomId = stop.RoomId,
			RoomSize = room != null ? SceneLiveEconomics.Capacity(room) : TourRules.HeadlinerRoom(position > 0 ? position : OffTheChart, year),
			Promoter = room != null ? room.ContactName : TourRules.Promoter(ScenePlaceRegistry.Get(scene)?.MarketRegionId ?? "eastcoast", (int)(BandLife.Unit($"visit-prom|{scene}|{stop.Days[0]}") * 4)).Name
		};
	}
	/// <summary>Where a name without a record on the chart stands for the sums that ask a chart position.</summary>
	private const int OffTheChart = 90;

	/// <summary>A show from the diary can only be met while it's here; one the game sent along before tours were real could be met early.</summary>
	private string NotHereYet(TownShow show) => show.Nights != null && show.ArrivalDay > SceneDay ? $"{show.ArtistName} {ActGrammar.Verb(show.ArtistId, "gets", "get")} here {SaidDay(show.ArrivalDay)}." : null;

	/// <summary>Why you can't ask for the opening slot, or null. A room's own bill is made up a week ahead by its booker, so that slot is asked for there.</summary>
	public string OpeningSlotBlocked(TownShow show) => show.OpenedByArtistId != null ? "The opening slot is already filled."
		: show.RoomId != null ? $"{SceneRoomCatalog.Get(show.RoomId)?.Name}'s bill is made up. Ask {show.Promoter} early for a night with a name on it."
		: show.Nights != null && show.DepartureDay < SceneDay ? "That show has already moved on." : null;
}
