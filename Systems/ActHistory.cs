using System;
using System.Collections.Generic;
using System.Linq;

// The date and people travel with the master, including while it sits on a shelf.
// No contract, private brief, internal score or producer's notes belong here.
[Serializable]
public sealed class RecordedSession {
    public GameDate date;
    public string leadId, leadName, producerId, producerName, room, takeId, arrangement;
    public string[] playerIds, credits;

    internal static RecordedSession FromTake(PlayerDesk.PendingSession session, PlayerDesk.SessionTake take) {
        var facts = take.sessionFacts?.Copy() ?? new RecordedSession { date = session.Date };
        facts.takeId = take.TakeId;
        facts.room = session.Room?.Name;
        facts.arrangement = take.Arrangement.ToString();
        facts.credits = PlayerDesk.StudioSessionCredits(session,take).ToArray();
        bool horns = take.Arrangement == StudioArrangement.HornLine || take.Work?.Parts?.Contains(StudioOverdubPart.HornLine) == true;
        var on = session.Hires.Where(h => take.SessionPersonIds?.Contains(h.PersonId) == true &&
            (horns || h.Kind is not (StudioHireKind.Horn or StudioHireKind.Arranger))).ToArray();
        facts.playerIds = on.Select(h => h.PersonId).ToArray();
        var producer = on.FirstOrDefault(h => h.Kind == StudioHireKind.Producer);
        facts.producerId = producer?.PersonId;
        facts.producerName = producer?.Name;
        return facts;
    }

    internal RecordedSession Copy() {
        var result = (RecordedSession)MemberwiseClone();
        result.playerIds = playerIds?.ToArray();
        result.credits = credits?.ToArray();
        return result;
    }

    internal static RecordedSession Capture(GameDate date, Musician singer) => new() {
        date = date, leadId = singer?.personId, leadName = singer?.FullName.Trim()
    };
}

// Only ReleaseRecord creates a public entry. Retain it when the runtime record is retired.
[Serializable]
public sealed class ActRelease {
    public string recordId, artistId, labelId, masterId, songId, projectId, title, sourceAlbumId;
    public ReleaseFormat format;
    public GameDate issued;
    public RecordedSession session;
    public string[] writerIds, writerNames;
    public SongProduction production;
    public int peak;
    public GameDate? firstTop40;
    public Dictionary<string,GameDate> markets;
    public string[] albumMasters;
    public ActRelease flip;
    public GameDate? reversed;
    public string artistName, pairedTitle;
    internal string TitleAt(GameDate when) => flip != null && reversed.HasValue && reversed.Value <= when ? flip.title : title;
    internal string QuotedTitle => flip == null ? $"“{title}”" : $"“{title}” / “{flip.title}”";
}

public static class ActHistory {
    internal static bool Enabled;

    internal static void Stamp(SimulatedArtist a, Record r, GameDate date) {
        if (!Enabled || r.creativePlan?.credits is not { } c ||
            r.album != null && !ActPersona.FreshCuts(r).Any()) return;
        var lead = a.members.FirstOrDefault(m => m.personId != null && m.personId == r.performance?.lead);
        var s = r.sessionFacts = RecordedSession.Capture(date,lead);
        s.producerId = c.producer?.id;
        s.producerName = c.producer?.name;
        if (c.coProducer != null) s.producerName += " and "+r.artistName;
        s.playerIds = c.crew;
        s.credits = c.crewNames.Zip(c.roles,(name,role) => $"{name} ({role})").ToArray();
        s.arrangement = r.performance?.arrangement is { } style && style != SongArchetype.Unknown ? style.ToString() : null;
    }

    internal static void Issue(SimulatedArtist a, Record r) {
        if (!Enabled || a == null || a.artistId != r.artistId || string.IsNullOrEmpty(r.recordId) || r.releaseDate.year <= 0) return;
        var log = a.publicIssues ??= new(StringComparer.Ordinal);
        if (log.ContainsKey(r.recordId)) return;
        var meta = PolarSongMetadataService.Get(r.masterId);
        var session = r.sessionFacts?.Copy();
        if (session == null && meta is { isLegacyInferred:false, recordingYear:>0, recordingMonth:>0, recordingDay:>0 })
            session = new RecordedSession { date = new GameDate(meta.recordingYear,meta.recordingMonth,meta.recordingDay) };
        var tracks = r.album?.GetAllTracks();
        log.Add(r.recordId,Snapshot(r,r.releaseDate,session,tracks,meta));
    }

    static ActRelease Snapshot(Record r, GameDate issued, RecordedSession session, AlbumTrack[] tracks, SongMasterMetadata meta) =>
        new() {
            recordId = r.recordId, artistId = r.artistId, labelId = r.labelId, title = r.title, artistName = r.artistName, format = r.format,
            masterId = r.masterId, songId = r.songId, projectId = r.creativePlan?.credits?.project ?? r.albumProjectId,
            sourceAlbumId = r.sourceAlbumRecordId, session = session, issued = issued,
            writerIds = r.songwriterIds?.ToArray(), writerNames = tracks == null ? r.songwriterNames?.ToArray() :
                tracks.SelectMany(t => t.songwriterNames ?? Array.Empty<string>()).Distinct().ToArray(),
            albumMasters = tracks?.Select(t => t.masterId).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToArray(),
            production = r.performance?.production ?? meta?.taxonomy?.production ?? SongProduction.Unknown
        };

    // The flip ships after the A-side is admitted to the chart manager. The two
    // sides share one chart run, even when different artists cut them.
    internal static void AttachFlip(SimulatedArtist a, string recordId, SimulatedArtist other, Record b) {
        if (!Enabled || a?.publicIssues?.GetValueOrDefault(recordId) is not { } issue ||
            issue.flip != null || b == null || string.IsNullOrEmpty(b.recordId)) return;
        var flip = Snapshot(b,issue.issued,b.sessionFacts?.Copy(),null,PolarSongMetadataService.Get(b.masterId));
        flip.pairedTitle = issue.title;
        issue.flip = flip;
        if (other != null && other.artistId == b.artistId && other.artistId != a.artistId)
            (other.publicIssues ??= new(StringComparer.Ordinal)).TryAdd(b.recordId,flip);
    }

    internal static void Reverse(SimulatedArtist a, string recordId, GameDate date) {
        if (!Enabled || a?.publicIssues?.GetValueOrDefault(recordId) is not { flip:not null } issue || date < issue.issued) return;
        issue.reversed ??= date;
    }

    internal static void Chart(SimulatedArtist a, string record, int position, GameDate date) {
        if (!Enabled || position < 1 || a?.publicIssues?.GetValueOrDefault(record) is not { } entry || date < entry.issued) return;
        if (entry.peak == 0 || position < entry.peak) entry.peak = position;
        if (position <= 40 && (entry.firstTop40 == null || date < entry.firstTop40.Value)) entry.firstTop40 = date;
    }

    internal static void Breakout(SimulatedArtist a, string record, string market, bool covered, GameDate date) {
        if (!Enabled || !covered || string.IsNullOrEmpty(market) ||
            a?.publicIssues?.GetValueOrDefault(record) is not { } entry || date < entry.issued) return;
        entry.markets ??= new(StringComparer.Ordinal);
        if (!entry.markets.TryGetValue(market,out var prior) || date < prior) entry.markets[market] = date;
    }

    internal static IEnumerable<ActRelease> Releases(SimulatedArtist a) =>
        (a?.publicIssues?.Values.AsEnumerable() ?? Enumerable.Empty<ActRelease>())
        .OrderByDescending(x => x.issued).ThenBy(x => x.recordId,StringComparer.Ordinal);

    static string MarketName(string id) => ChartManager.Instance?.GetRegionById(id)?.regionName ?? id;
    static string ProductionName(SongProduction style) => style switch {
        SongProduction.LiveInRoom => "live recording",
        SongProduction.Overdubbed => "overdubbing",
        SongProduction.Layered => "layered production",
        _ => "constructed production"
    };

    internal static string Response(ActRelease entry) {
        var lines = new List<string>();
        if (entry.markets?.Count > 0) {
            var first = entry.markets.OrderBy(k => k.Value).ThenBy(k => k.Key,StringComparer.Ordinal).First();
            lines.Add($"Regional breakout in {MarketName(first.Key)} on {first.Value.ToHeadlineString()}");
        }
        if (entry.firstTop40 is GameDate date) lines.Add($"Entered the Top 40 on {date.ToHeadlineString()}");
        return string.Join("  •  ",lines);
    }

    // Compare earlier issues only. Another issue on the same day is not a predecessor.
    static IEnumerable<string> Credits(ActRelease entry, bool includeCredits) {
        var lines = new List<string>();
        var s = entry.session;
        if (s?.date.year > 0 && s.date <= entry.issued)
            lines.Add("Recorded " + s.date.ToHeadlineString() + (string.IsNullOrEmpty(s.room) ? "" : " at "+s.room));
        if (!string.IsNullOrWhiteSpace(s?.leadName)) lines.Add("Lead vocal by "+s.leadName);
        if (includeCredits) {
            if (!string.IsNullOrWhiteSpace(s?.producerName) && s.takeId == null) lines.Add("Produced by "+s.producerName);
            var writers = entry.writerNames?.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToArray();
            if (writers?.Length > 0) lines.Add(CompositionCatalogService.Billed("Written by "+string.Join(", ",writers)));
            if (s?.credits?.Length > 0) lines.Add(string.Join(", ",s.credits));
        }
        return lines;
    }

    internal static string Describe(ActRelease entry, IEnumerable<ActRelease> releases, bool includeCredits) {
        var lines = Credits(entry,includeCredits).ToList();
        if (entry.pairedTitle != null) lines.Insert(0,$"Issued on the reverse of “{entry.pairedTitle}”.");
        if (entry.flip is { } flip) {
            lines.Insert(0,$"A-side • “{entry.title}”");
            string who = flip.artistId == entry.artistId ? "" : $" by {flip.artistName}";
            lines.Add($"B-side • “{flip.title}”{who}");
            lines.AddRange(Credits(flip,true));
            if (entry.reversed is GameDate switched)
                lines.Add($"The label began promoting “{flip.title}” on {switched.ToHeadlineString()}.");
        }
        var s = entry.session;
        var earlier = releases.Where(x => x.artistId == entry.artistId && x.issued < entry.issued)
            .OrderByDescending(x => x.issued).ThenBy(x => x.recordId,StringComparer.Ordinal).ToArray();
        var reuse = string.IsNullOrEmpty(entry.masterId) ? null : earlier.FirstOrDefault(x =>
            x.masterId == entry.masterId || x.flip?.masterId == entry.masterId || x.albumMasters?.Contains(entry.masterId) == true);
        if (reuse != null) lines.Add($"Same recording as on {reuse.QuotedTitle}.");
        else {
            var prior = earlier.FirstOrDefault(x => x.format == entry.format && x.pairedTitle == null);
            if (prior != null) {
                var changes = new List<string>();
                if (s?.leadId != null && prior.session?.leadId != null && s.leadId != prior.session.leadId)
                    changes.Add(string.IsNullOrWhiteSpace(prior.session.leadName) || string.IsNullOrWhiteSpace(s.leadName)
                        ? "the lead singer changed" : $"{s.leadName} took over from {prior.session.leadName} on lead");
                if (s?.producerId != null && prior.session?.producerId != null && s.producerId != prior.session.producerId)
                    changes.Add(string.IsNullOrWhiteSpace(prior.session.producerName) || string.IsNullOrWhiteSpace(s.producerName)
                        ? "the producer changed" : $"{s.producerName} took over production from {prior.session.producerName}");
                if (s?.arrangement != null && prior.session?.arrangement != null && s.arrangement != prior.session.arrangement)
                    changes.Add("the arrangement changed");
                if (entry.production != SongProduction.Unknown && prior.production != SongProduction.Unknown && entry.production != prior.production)
                    changes.Add($"the sound moved from {ProductionName(prior.production)} to {ProductionName(entry.production)}");
                if (changes.Count > 0)
                    lines.Add($"Changes since “{prior.title}” • "+string.Join(" • ",changes));
            }
            var hit = earlier.FirstOrDefault(x => x.firstTop40.HasValue && s?.date.year > 0 &&
                s.date < x.firstTop40.Value && x.firstTop40.Value < entry.issued);
            if (hit != null) lines.Add($"Already recorded when “{hit.TitleAt(hit.firstTop40.Value)}” reached the Top 40.");
        }
        if (entry.albumMasters?.Length > 0) {
            var sources = earlier.Where(x => x.masterId != null && entry.albumMasters.Contains(x.masterId))
                .DistinctBy(x => x.masterId).Take(3).Select(x => $"“{x.title}”").ToArray();
            if (sources.Length > 0) lines.Add("Includes earlier recordings of "+string.Join(", ",sources)+".");
        }
        string response = Response(entry);
        if (response.Length > 0) lines.Add(response);
        return string.Join("\n",lines);
    }
}
