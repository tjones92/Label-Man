using System;
using System.Collections.Generic;
using System.Linq;
using Choice = PlayerDesk.MaterialChoice;

public static class ActDecisionContext {
    internal static string RoomHistory(string artistId, IEnumerable<SceneRoomStanding> rows, Func<string,string> roomName) {
        var best = rows.Where(r => r.ArtistId == artistId && r.Shows+r.PriorShows > 0)
            .OrderByDescending(r => r.Shows+r.PriorShows).ThenBy(r => r.RoomId,StringComparer.Ordinal)
            .FirstOrDefault(r => !string.IsNullOrWhiteSpace(roomName(r.RoomId)));
        if (best == null) return null;
        int shows = best.Shows+best.PriorShows;
        return $"{shows} {(shows == 1 ? "appearance" : "appearances")} at {roomName(best.RoomId)}" +
            (best.PriorShows > 0 ? $" • {best.PriorShows} before 1960" : "");
    }

    internal static string Promise(ContractCommitment c) {
        string Day(int n) => GameDate.StartDate.AddDays(n).ToHeadlineString();
        string what = c.Kind switch {
            ContractCommitmentKind.FundedSession => "Funded studio date",
            ContractCommitmentKind.FundedPromotion => "Trade advertising",
            _ => "Distribution"
        };
        string result = c.ResolvedDay.HasValue ? $" • {c.Status} on {Day(c.ResolvedDay.Value)}" : "";
        return $"{what} agreed {Day(c.AgreedDay)} • Due {Day(c.DueDay)}{result}";
    }

    internal static bool OnRoster(PlayerDesk desk, SimulatedArtist a) =>
        a != null && desk?.Label?.labelId != null && desk.Label.labelId == a.labelId && a.isPlayerOwned;

    internal static string BeforeBooking(PlayerDesk desk, SimulatedArtist a, IReadOnlyList<Choice> choices) {
        if (!OnRoster(desk,a)) return "";
        var lines = new List<string>();
        foreach (var c in desk.OpenCommitmentsFor(a.artistId).Where(c => c.LabelId == a.labelId))
            lines.Add(Promise(c));
        var held = desk.Masters.Where(m => m.ArtistId == a.artistId && !m.Released && !m.Scheduled &&
            m.Record?.labelId == a.labelId).OrderByDescending(m => m.Cut).FirstOrDefault();
        if (held != null) lines.Add($"Already on the shelf • “{held.SongTitle}” from {held.Cut.ToHeadlineString()}. Check the release desk before paying for another date.");
        var prior = ActHistory.Releases(a).FirstOrDefault(x => x.format == ReleaseFormat.Single &&
            (x.firstTop40.HasValue || x.markets?.Count > 0));
        if (prior != null) {
            lines.Add($"{prior.QuotedTitle} • {ActHistory.Response(prior)}. That result covers this recording only.");
        } else {
            var room = LocalSceneRoomService.PublicRoomHistory(a.artistId);
            if (room != null) lines.Add(room+". A live booking gives no sales forecast.");
        }
        int originals = choices.Count(c => c.Kind == PlayerDesk.MaterialKind.Original);
        if (originals == 0) lines.Add("No original is ready. The roster desk can arrange writing or rehearsals.");
        if (a.artistCreativeControl) lines.Add($"{a.stageName} has final say on material.");
        return string.Join("\n",lines);
    }

    // The list order determines the actual preview slot. Recheck every side, including
    // those whose slot changes, against the same acceptance rule used when booking.
    internal static (Choice remove, Choice add, string note) Alternative(
        IReadOnlyList<Choice> options, IReadOnlyList<Choice> chosen, Func<Choice,int> minutes,
        int passBudget, Func<IReadOnlyList<Choice>,IReadOnlyList<string>> refusals, ActRelease prior = null) {
        if (chosen.Count == 0) return default;
        string SharedWriter(Choice song) {
            if (prior?.writerIds == null) return null;
            var credits = CompositionCatalogService.GetSong(song.SongId ?? song.WrittenSong?.SongId)?.credits;
            return credits?.FirstOrDefault(c => !string.IsNullOrEmpty(c.writerId) && prior.writerIds.Contains(c.writerId))?.writerName;
        }
        var response = refusals(chosen);
        string request = response.FirstOrDefault();
        foreach (var remove in chosen) {
            foreach (var add in options.Where(x => !chosen.Contains(x))
                .OrderByDescending(x => request != null ? x.Kind == PlayerDesk.MaterialKind.Original : x.Kind != remove.Kind)
                .ThenByDescending(x => SharedWriter(x) != null)) {
                var next = options.Where(x => x == add || x != remove && chosen.Contains(x)).ToArray();
                int used = next.Sum(minutes);
                if (used > passBudget || refusals(next).Count > 0) continue;
                int delta = minutes(add)-minutes(remove);
                string time = delta == 0 ? "the same time" : $"{Math.Abs(delta)} minutes {(delta > 0 ? "more" : "less")}";
                string link = SharedWriter(add) is { Length: > 0 } writer ? $"{writer} also wrote on “{prior.title}”. " : "";
                return (remove,add,(request == null ? "" : request+"\n") + link +
                    $"“{add.Title}” ({add.Detail}) fits in place of “{remove.Title}”. The first pass takes {time} at the same booking price.");
            }
        }
        return (null,null,request);
    }
}
