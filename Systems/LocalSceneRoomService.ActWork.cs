using System;
using System.Collections.Generic;
using System.Linq;

public static partial class LocalSceneRoomService {
    // Existing room averages only. Never look ahead to a bill or use the full house as the act's draw.
    internal static float RecentDraw(string artistId, int today) {
        if (artistId == null || !standingByArtist.TryGetValue(artistId, out var rows)) return 0;
        float best = 0;
        for (int i = 0; i < rows.Count; i++) {
            var s = rows[i];
            if (s.DrawSets <= 0 || s.LastDay > today || today - s.LastDay >= 91) continue;
            int capacity = SceneLiveEconomics.Capacity(SceneRoomCatalog.Get(s.RoomId));
            best = Math.Max(best, DrawStrength(s, capacity, today));
        }
        return best;
    }

    internal static float DrawStrength(SceneRoomStanding s, int capacity, int today) {
        int age = today - s.LastDay;
        if (age < 0 || age >= 91 || s.DrawSets <= 0 || capacity <= 0) return 0;
        float share = s.DrawTotal / (float)s.DrawSets / capacity;
        return Math.Clamp(share / PlayerDesk.LeadDrawShare, 0, 1) * (1f - age / 91f);
    }

    /// <summary>What an act's own working life looks like from the room ledger: the rooms it is booked into from
    /// <paramref name="day"/> on, whether it holds a standing engagement, and how many shows it has played in all
    /// (pre-rolled history included).
    /// A pure read for the contract outlook -- it never ensures, schedules or advances the calendar.</summary>
    internal static (IReadOnlyList<string> BookedRoomIds, string EngagementRoomId, int LifetimeShows) ObserveActWork(string artistId, int day) {
        if (state == null || string.IsNullOrEmpty(artistId)) return (Array.Empty<string>(), null, 0);
        var booked = state.Bills.Where(b => b.Day >= day && b.Status == SceneBillStatus.Scheduled &&
                b.Appearances.Any(a => a.ArtistId == artistId && a.Status == SceneBillStatus.Scheduled))
            .OrderBy(b => b.Day).ThenBy(b => b.StartHour).ThenBy(b => b.Id, StringComparer.Ordinal)
            .Select(b => b.RoomId).ToList();
        string engaged = state.Engagements.Where(e => e.ArtistId == artistId && e.StartDay <= day && e.ThroughDay >= day)
            .OrderBy(e => e.RoomId, StringComparer.Ordinal).Select(e => e.RoomId).FirstOrDefault();
        int shows = 0;
        if (standingByArtist.TryGetValue(artistId, out var rows))
            for (int i = 0; i < rows.Count; i++) shows += rows[i].Shows + rows[i].PriorShows;
        return (booked.AsReadOnly(), engaged, shows);
    }
}
