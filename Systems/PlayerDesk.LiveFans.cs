using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What an act has left behind in one town.</summary>
public sealed class TownCircuit {
	/// <summary>How many of the town's going-out crowd have seen them.</summary>
	public double Seen { get; set; }
	public int LastDay { get; set; }
	public int LastSaid { get; set; }
}

/// <summary>What one night did. <paramref name="Came"/> is followers who turned out; <paramref name="Friends"/> who they brought.</summary>
public readonly record struct LiveNight(int Came, int Friends, float NewFans, float Unaware);

/// <summary>--live-fans (LiveTouringDirective.md §14), the player's side: who turns out, who is won, what gets said.</summary>
public partial class PlayerDesk {
	private readonly Dictionary<string, TownCircuit> townCircuit = new(StringComparer.Ordinal);

	private TownCircuit Circuit(string artistId, string placeId, int day) {
		if (!townCircuit.TryGetValue(artistId + "|" + placeId, out var c)) townCircuit[artistId + "|" + placeId] = c = new TownCircuit { LastDay = -1000, LastSaid = -1000 };
		return c;
	}

	private static double SeenNow(TownCircuit c, int day) =>
		c.Seen * Math.Pow(.5, Math.Max(0, day - c.LastDay) / (double)LiveAudience.SeenHalfLifeDays);

	/// <summary>Followers in reach of a town who would turn out for this kind of night, and the friends they'd bring.</summary>
	public (int Came, int Friends) LiveTurnout(SimulatedArtist a, string placeId, LiveSetting setting, int day) {
		if (!BandLife.LiveFans || a == null) return (0, 0);
		var fs = MediaAtmosphereService.FollowingFor(a.artistId);
		string region = ScenePlaceRegistry.Get(placeId)?.MarketRegionId;
		if (fs == null || region == null || !fs.Regions.TryGetValue(region, out var fr)) return (0, 0);
		double near = (fr.YoungTotal() * LiveAudience.Eligible(setting, 14, 24) + fr.Adult * LiveAudience.Eligible(setting, 25, 45))
			* LiveAudience.TownShare(placeId);
		double turnout = LiveAudience.FollowerTurnout * (1 + .25 * RoadHeat(a).Heat);
		// Twice in a fortnight and fewer make the effort.
		if (townCircuit.TryGetValue(a.artistId + "|" + placeId, out var c) && day - c.LastDay is > 0 and < 14) turnout *= .5;
		int came = (int)Math.Round(near * Math.Min(.5, turnout));
		return (came, (int)Math.Round(came * LiveAudience.FriendsPerFollower));
	}

	/// <summary>One set played to a room: the followers it wins, booked to the act's following.</summary>
	internal LiveNight PlayToCrowd(SimulatedArtist a, string placeId, LiveSetting setting, int day, int hour, int crowd,
		(int Came, int Friends) turnout, float quality, int minutes, Genre? headliner = null) {
		string regionId = ScenePlaceRegistry.Get(placeId)?.MarketRegionId;
		var region = regionId == null ? null : ChartManager.Instance?.GetAllRegions().FirstOrDefault(r => r.regionId == regionId);
		if (!BandLife.LiveFans || a == null || region == null || crowd <= 0) return default;
		int came = Math.Min(turnout.Came, crowd), friends = Math.Min(turnout.Friends, crowd - came);
		var date = LocalSceneRoomService.Date(day);
		var circuit = Circuit(a.artistId, placeId, day);
		double pool = LiveAudience.CircuitPool(placeId), seen = SeenNow(circuit, day);
		var fs = MediaAtmosphereService.FollowingFor(a.artistId);
		double locals = fs != null && fs.Regions.TryGetValue(regionId, out var fr) ? (fr.YoungTotal() + fr.Adult) * LiveAudience.TownShare(placeId) : 0;
		double known = Math.Max(seen, locals);
		bool package = setting is LiveSetting.TeenPackage or LiveSetting.FamilyPackage;
		var mix = LiveAudience.Mix(region, setting, a.primaryGenre, date, hour, headliner);
		var won = LiveAudience.Won(mix, crowd - came - friends, friends, known, pool, LiveAudience.WinRate(quality, minutes, package || headliner != null));
		circuit.Seen = Math.Min(pool, seen + won.Fresh);
		circuit.LastDay = day;
		// A night that lights a room up counts for more than its headcount in keeping a name alive.
		float warmth = (float)((won.Young + won.Adult) * (1 + 2 * Math.Max(0, quality - .6)));
		MediaAtmosphereService.WinLiveFans(a, regionId, (float)won.Young, (float)won.Adult, warmth, date);
		return new LiveNight(came, friends, (float)(won.Young + won.Adult), (float)Math.Clamp(1 - known / pool, 0, 1));
	}

	/// <summary>What a booker or a road manager would notice about the night. Words only: no counts.</summary>
	private static string LiveWord(LiveNight night, int crowd, string town) {
		if (crowd <= 0) return null;
		if (night.Came + night.Friends > crowd * .25f) return $"A good part of the room in {town} came for them, and brought friends.";
		if (night.Came >= 3) return $"A few in {town} already knew the songs.";
		if (night.Unaware < .3f) return $"Just about everybody who goes out in {town} has seen them by now.";
		if (night.NewFans > crowd * .1f) return $"They won people over in {town}. Some asked when they'd be back.";
		return night.NewFans < crowd * .02f ? $"{town} wasn't much moved." : null;
	}

	/// <summary>A set in a home room, from the room owner.</summary>
	public void NoteRoomNight(SimulatedArtist a, SceneRoomProfile room, SceneBill bill, SceneAppearance slot, int crowd) {
		if (!BandLife.LiveFans || room == null || crowd <= 0) return;
		var setting = LiveAudience.Of(room.Kind);
		var night = PlayToCrowd(a, room.PlaceId, setting, bill.Day, slot.StartHour, crowd,
			LiveTurnout(a, room.PlaceId, setting, bill.Day), LiveAudience.Quality(slot.Performance), 45);
		var circuit = Circuit(a.artistId, room.PlaceId, bill.Day);
		if (bill.Day - circuit.LastSaid < 28 || LiveWord(night, crowd, TourTown(room.PlaceId)) is not { } word) return;
		circuit.LastSaid = bill.Day;
		AddRemark(new ActRemark { ArtistId = a.artistId, Day = bill.Day, Source = RemarkSource.Booker, From = $"{room.ContactName}, {room.Name}", Text = word });
	}
}
