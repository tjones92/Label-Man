using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>House bands (SimTools/ContactNetworkDirective.md §4): an act that can't back itself (fewer than two
/// rhythm players) on a club, listening-room, roadhouse or teen dance bill is backed by local players. They come from members of
/// local acts and pooled players based in the town. A room's regulars and the singer's contacts are preferred, so a
/// standing house band forms. Backers are reserved like performers, paid per player, and linked as contacts.
/// <c>--disable-scene-house-bands</c> turns it off.</summary>
public static class SceneHouseBandService {
	public const int BandSize = 3;
	/// <summary>A working player: below the session bar (0.68), because a house band reads charts less than a studio.</summary>
	public const float SkillBar = 0.55f;
	public const float RegularBonus = 1f, ContactBonus = 0.5f;
	public const int RegularSaturation = 20;
	private static readonly IComparer<float> descendingScore = Comparer<float>.Create((a, b) => b.CompareTo(a));

	private static readonly Dictionary<string, List<Musician>> players = new(StringComparer.Ordinal);
	private static readonly Dictionary<string, List<Musician>> pooledByTown = new(StringComparer.Ordinal);
	private static int playersWeek = int.MinValue;

	public static bool Backs(SceneRoomKind kind) => kind is SceneRoomKind.Club or SceneRoomKind.ListeningRoom or SceneRoomKind.Roadhouse or SceneRoomKind.TeenHop;
	public static bool Needs(SimulatedArtist act, SceneRoomProfile room) =>
		LocalScenes.HouseBands && room != null && Backs(room.Kind) && SessionEmploymentService.NeedsCrew(act);

	/// <summary>Backers for one set, chosen at scheduling. Nobody already working another room that day or this hour.</summary>
	public static List<string> Pick(SceneRoomProfile room, SimulatedArtist act, int day, int hour, string[] people,
		Dictionary<(int Day, string Person), string> personPlaces, HashSet<(int Day, int Hour, string Person)> reservations,
		Func<string, string, int> regularShows) {
		var pool = Players(room.PlaceId, LocalSceneRoomService.FloorWeek(day));
		var eligible = pool
			.Where(m => m.lifeState == MemberLifeState.Active && !people.Contains(m.personId) &&
				!reservations.Contains((day, hour, m.personId)) &&
				!(personPlaces.TryGetValue((day, m.personId), out var place) && place != room.Id));
		// The singer's good contacts, gathered once rather than an edge lookup per member per candidate.
		var contacts = new HashSet<string>(StringComparer.Ordinal);
		foreach (string p in people)
			foreach (string other in ContactNetworkService.ContactsOf(p))
				if (ContactNetworkService.Edge(p, other) is { Fallout: false }) contacts.Add(other);
		ulong drawPrefix = BandLife.UnitPrefix($"house|{room.Id}|{day}|");
		return StableSmallSelection.Take(eligible, BandSize,
			m => RegularBonus * Math.Min(1f, regularShows(room.Id, m.personId) / (float)RegularSaturation)
				+ (contacts.Contains(m.personId) ? ContactBonus : 0f)
				+ m.technicalSkill + 0.1f * BandLife.UnitAfter(drawPrefix, m.personId), descendingScore, m => m.personId)
			.Select(m => m.personId).ToList();
	}

	/// <summary>The town's rhythm players this week: members of acts present there and pooled players based there.</summary>
	private static List<Musician> Players(string place, int week) {
		if (week != playersWeek) {
			Reset();
			playersWeek = week;
			// The pool is fixed while the rooms schedule the week's bills. Preserve person-id order
			// within each town, and still put the local acts' players ahead of pooled players.
			foreach (PooledPerson p in PersonPool.Ordered()) {
				if (!Capable(p.person)) continue;
				string town = LocalScenePersistenceService.SceneIdFor(p.person.geography?.basePlaceId);
				if (town == null) continue;
				if (!pooledByTown.TryGetValue(town, out var local)) pooledByTown.Add(town, local = new());
				local.Add(p.person);
			}
		}
		if (players.TryGetValue(place, out var list)) return list;
		list = new List<Musician>();
		foreach (string id in LocalScenePersistenceService.MembersOf(place)) {
			var a = ArtistManager.Instance?.GetArtist(id);
			if (a?.members == null || LocalSceneRoomService.AwayInWeek(a, week)) continue;
			foreach (Musician m in a.members) if (m.isActive && Capable(m)) list.Add(m);
		}
		if (pooledByTown.TryGetValue(place, out var pooled)) list.AddRange(pooled);
		players[place] = list;
		return list;
	}
	private static bool Capable(Musician m) => m.lifeState == MemberLifeState.Active && m.technicalSkill >= SkillBar &&
		SessionEmploymentService.IsRhythmPlayer(m);

	public static void Reset() { players.Clear(); pooledByTown.Clear(); playersWeek = int.MinValue; }
}
