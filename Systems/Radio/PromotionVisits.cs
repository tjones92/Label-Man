using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Uninterrupted Promotion 30 experiments only. Reports are frozen at the previous
// close. The planner receives no station bids, future charts or buyer variables.
internal sealed class PromotionVisits {
    internal static PromotionVisits Current;
    internal enum TargetingMode { Alpha, Tie, Recent, FitReach }
    internal static TargetingMode ParseTargeting(string raw) => raw switch {
        "alpha" => TargetingMode.Alpha,
        "tie" => TargetingMode.Tie,
        "recent" => TargetingMode.Recent,
        "fit-reach" => TargetingMode.FitReach,
        _ => throw new ArgumentException($"Unknown visit targeting mode '{raw}'. Expected alpha, tie, recent or fit-reach.")
    };

    private readonly string scope;
    private readonly bool reference;
    private readonly TargetingMode targeting;
    private readonly bool wholeSlate;
    private readonly bool useActPrior;
    private readonly bool bestWeekOnce;
    private readonly HashSet<string> visitedRecords = new(StringComparer.Ordinal);
    internal static bool WholeSlateEnabled => Current?.wholeSlate == true;
    internal static bool BestWeekEnabled => Current?.bestWeekOnce == true;
    internal static bool AllowsServiceAge(int age) => (WholeSlateEnabled || BestWeekEnabled) ? age is >= 4 and <= 12 : age == 4;
    /// <summary>Opt-in (--promotion30-visits-whole-slate): decayed prior on likely response from recent Top 40
    /// history (Promotion30.md L278-281). Max 1.5x at wk 0, 1.25x at wk 26, 1.0x past wk 52. No tier script.</summary>
    internal static double ActPriorMultiplier(int weeksSinceTop40) {
        if (weeksSinceTop40 < 0 || weeksSinceTop40 > 52) return 1.0;
        return 1.0 + 0.5 * Math.Pow(0.5, weeksSinceTop40 / 26.0);
    }
    private readonly StreamWriter log;
    private readonly Dictionary<(string,string), Queue<Report>> reports = new();
    private readonly HashSet<(string,string)> heard = new();
    private readonly Dictionary<(string,Genre),int> lastGenre = new();
    private readonly Dictionary<string,Visit> visits = new();
    private readonly Dictionary<string,Genre> genres = new();
    private string[] regions;
    internal record Report(int Week, string Label, int Sold, int Stock, int Inbound, bool Ready);
    private record Offer(string Label,string Id,string Artist,string From,string Original,string To,string Target,
        float Share,int Sales,int Stock,int Inbound,double Value,string Reason);
    private record Visit(Offer Offer,string Station,string Arm);

    private readonly StreamWriter reviews;
    internal StreamWriter Margins;
    internal VisitMechanismAudit Audit;
    private readonly Dictionary<(string station,string id),int> followWeek = new();
    private readonly Dictionary<(string station,string id),int> reviewWeek = new();
    internal bool Review(string station,string id,int week) =>
        reviews != null && reviewWeek.TryGetValue((station,id),out int due) && due == week;

    internal PromotionVisits(string scope, bool reference, StreamWriter log, StreamWriter reviews = null,
        TargetingMode targeting = TargetingMode.Alpha, bool wholeSlate = false,
        bool useActPrior = false, bool bestWeekOnce = false) {
        this.reviews = reviews;
        this.scope = scope;
        this.reference = reference;
        this.targeting = targeting;
        this.wholeSlate = wholeSlate;
        this.useActPrior = useActPrior;
        this.bestWeekOnce = bestWeekOnce;
        this.log = log;
        log.WriteLine("week,label,record,artist,origin,original,destination,target,share,sales,stock,inbound,value,reason,arm,station,outcome,won,displaced");
    }

    internal static string SelectTarget(
        IReadOnlyList<(string StationId, float Fit, bool Recent, float Reach)> options,
        TargetingMode mode, float draw) {
        if (options == null || options.Count == 0) return null;
        var ordered = options.OrderBy(o => o.StationId, StringComparer.Ordinal).ToArray();
        if (mode == TargetingMode.Alpha)
            return ordered.OrderByDescending(o => o.Recent)
                .ThenByDescending(o => o.Fit)
                .ThenBy(o => o.StationId, StringComparer.Ordinal)
                .First().StationId;
        bool hasRecent = ordered.Any(o => o.Recent);
        var pool = hasRecent ? ordered.Where(o => o.Recent).ToArray() : ordered;
        if (mode == TargetingMode.Tie) {
            float maxFit = pool.Max(o => o.Fit);
            pool = pool.Where(o => o.Fit == maxFit).ToArray();
        }
        if (pool.Length == 1) return pool[0].StationId;
        double[] weights = mode == TargetingMode.FitReach
            ? pool.Select(o => (double)Math.Max(0f, o.Fit * o.Reach)).ToArray()
            : pool.Select(_ => 1d).ToArray();
        double total = weights.Sum();
        if (total <= 0d) {
            weights = pool.Select(_ => 1d).ToArray();
            total = pool.Length;
        }
        double u = Math.Clamp(draw, 0f, 0.9999999f) * total;
        double acc = 0d;
        for (int i = 0; i < pool.Length; i++) {
            acc += weights[i];
            if (u < acc) return pool[i].StationId;
        }
        return pool[^1].StationId;
    }

    internal void Close(int week, RecordRuntimeData r, string region, RegionalRecordData d, bool covered) {
        var b = r.baseRecord;
        bool multiAge = wholeSlate || bestWeekOnce;
        int maxAge = multiAge ? 11 : 3;
        if (r.weeksSinceRelease < 1 || r.weeksSinceRelease > maxAge || (scope != "all" && scope != b.labelId)) return;
        var key = (b.recordId,region);
        if (!reports.TryGetValue(key,out var q)) reports[key] = q = new();
        q.Enqueue(new(week,b.labelId,d.unitsSoldThisWeek,d.unitsInStores,d.restockInTransit,
            covered && !d.awaitingArrival && d.breakoutWeekStartStock > 0));
        if (multiAge) while (q.Count > 3) q.Dequeue();
    }

    internal static double Increment(Report[] a, int week, string label) {
        if (a.Length != 3) return 0;
        for (int i = 0; i < 3; i++)
            if (!a[i].Ready || a[i].Week != week-3+i || a[i].Label != label) return 0;
        var latest = a[2];
        if (latest.Sold <= Math.Max(a[0].Sold,a[1].Sold) || latest.Inbound > 0) return 0;
        // Conservative screening assumptions shared with the offline meeting.
        // Only a stocked visit with four-week headroom competes. No new order.
        double baseline = 4 * a.Average(x => (double)x.Sold);
        return Math.Max(0, Math.Min(.10 * baseline,latest.Stock-baseline)) * .20;
    }

    internal void Plan(IReadOnlyList<RecordRuntimeData> records,int week,int year) {
        if (week <= 0) return;
        foreach (var key in reviewWeek.Where(p => p.Value < week).Select(p => p.Key).ToArray())
            reviewWeek.Remove(key);
        foreach (var key in followWeek.Where(p => p.Value < week).Select(p => p.Key).ToArray())
            followWeek.Remove(key);
        if (visits.Count != 0) throw new InvalidOperationException("Unsettled station visit");
        Audit?.BeginWeek();
        var manager = CompetitorManager.Instance;
        var chart = ChartManager.Instance;
        if (StationRegionalSupport.ChartReadsNational || StationPicks.Score != StationPicks.PickScore.Fit
            || !LabelReleaseProgramme.CapacityEnabled || week != manager.PromotionAuditWeek)
            throw new InvalidOperationException("Visit pilot requires live regional fit meetings and the programme clock");
        regions ??= chart.GetAllRegions().Select(x => x.regionId).OrderBy(x => x,StringComparer.Ordinal).ToArray();
        genres.Clear();
        var proposals = new List<Offer>();
        foreach (var r in records) {
            var b = r.baseRecord;
            if (b.format != ReleaseFormat.Single) continue;
            genres[b.recordId] = b.primaryGenre;
            bool multiAge = wholeSlate || bestWeekOnce;
            if (bestWeekOnce && visitedRecords.Contains(b.recordId)) continue;
            if (multiAge) {
                if (week < 4 || r.weeksSinceRelease is < 4 or > 12 || b.isPlayerOwned || (scope != "all" && scope != b.labelId)) continue;
            } else {
                if (week < 4 || r.weeksSinceRelease != 4 || b.isPlayerOwned || (scope != "all" && scope != b.labelId)
                    || r.knownActRadioPush >= 0 || r.currentLabelPush <= 0) continue;
            }
            var paid = manager.ProgrammeState?.CampaignForRecord(b.recordId);
            if (multiAge) {
                if (paid == null || paid.LabelId != b.labelId || paid.Share <= 0) continue;
            } else {
                if (paid == null || paid.Week != week-3 || paid.Share <= 0 || paid.LabelId != b.labelId) continue;
            }
            double actPrior = 1.0;
            if (wholeSlate || useActPrior) {
                var actOwner = chart.GetLabelById(b.labelId);
                var act = actOwner?.roster?.Find(a => a.artistId == b.artistId);
                if (act != null) actPrior = ActPriorMultiplier(HitActCadence.WeeksSinceTop40(act, week));
            }
            uint hash = 0;
            foreach (char ch in b.recordId) hash = unchecked(hash * 31 + ch);
            string from = regions[((int)(hash % (uint)regions.Length) + (hash % 2 == 0 ? 0 : 3)) % regions.Length];
            if (!r.regionalData.TryGetValue(from,out var origin) || origin.awaitingArrival) continue;
            var roster = chart.ReporterStationsInRegion(from).OrderBy(s => s.stationId,StringComparer.Ordinal).ToArray();
            if (roster.Length == 0) continue;
            var original = roster[(hash / (uint)regions.Length) % (uint)roster.Length];
            bool saturated = heard.Contains((b.recordId,from));
            bool mismatch = chart.FormatAdmittanceFor(b.primaryGenre,original,year) <= 0;
            bool stocked = reports.TryGetValue((b.recordId,from),out var home) && home.Count > 0 &&
                home.Last() is { Ready:true, Stock: > 0 } prior && prior.Week == week-1 && prior.Label == b.labelId;
            string reason = saturated ? "played" : mismatch ? "format" : !stocked ? "supply" : "protect";
            var best = new Offer(b.labelId,b.recordId,b.artistId,from,original.stationId,"","",paid.Share,
                0,0,0,0,reason);
            if (reason != "protect") foreach (var region in regions) {
                if (heard.Contains((b.recordId,region)) || !reports.TryGetValue((b.recordId,region),out var q)) continue;
                double value = Increment(q.ToArray(),week,b.labelId) * actPrior;
                if (value <= best.Value) continue;
                var options = chart.ReporterStationsInRegion(region)
                    .Select(s => (StationId: s.stationId, Fit: chart.FormatAdmittanceFor(b.primaryGenre, s, year),
                        Recent: lastGenre.GetValueOrDefault((s.stationId, b.primaryGenre)) >= Math.Max(1, week - 4),
                        Reach: s.EffectiveReach()))
                    .Where(o => o.Fit > 0 && o.StationId != original.stationId)
                    .ToArray();
                float draw = targeting == TargetingMode.Alpha ? 0f
                    : BandLife.Unit($"promotion30-target|{week}|{b.labelId}|{b.recordId}|{region}");
                string targetStation = SelectTarget(options, targeting, draw);
                if (targetStation == null) continue;
                var report = q.Last();
                best = best with { To=region,Target=targetStation,Value=value,Sales=report.Sold,
                    Stock=report.Stock,Inbound=report.Inbound };
            }
            proposals.Add(best);
        }
        foreach (var group in proposals.GroupBy(x => x.Label)) {
            var owner = chart.GetLabelById(group.Key);
            var staff = owner?.company?.departments.Find(d => d.department == LabelDepartment.PromotionPublicity);
            if (owner?.IsActive != true || staff == null || staff.employees + staff.founderEquivalent < .1) {
                foreach (var p in group) Write(week,new(p,"","pass"),"no-staff",false,"");
                continue;
            }
            var winner = group.OrderByDescending(x => x.Value).ThenBy(x => x.Id,StringComparer.Ordinal).First();
            foreach (var p in group) {
                if (p != winner || p.Value <= 0) {
                    Write(week,new(p,"","pass"),p.Value > 0 ? "capacity" : "no-move",false,"");
                    continue;
                }
                bool hold = BandLife.Unit($"promotion30|{week}|{p.Label}|{p.Id}|{p.To}") < .25f;
                if (bestWeekOnce) visitedRecords.Add(p.Id);
                visits.Add(p.Id,new(p,reference || hold ? p.Original : p.Target,
                    reference ? "reference" : hold ? "hold" : "move"));
                if (Audit != null && !reference && !hold)
                    foreach (var s in chart.ReporterStationsInRegion(p.To)) {
                        if (s.stationId == p.Original) continue;
                        float fit = chart.FormatAdmittanceFor(genres[p.Id],s,year);
                        if (fit > 0) Audit.Offer(s,p.Id,s.stationId == p.Target,fit,
                            lastGenre.GetValueOrDefault((s.stationId,genres[p.Id])) >= Math.Max(1,week-4));
                    }
            }
        }
        if (wholeSlate || bestWeekOnce) {
            foreach (var key in reports.Where(x => x.Value.Count == 0 || x.Value.Last().Week < week-1).Select(x => x.Key).ToArray())
                reports.Remove(key);
        } else {
            foreach (var key in reports.Where(x => x.Value.Count >= 3 || x.Value.Last().Week < week-1).Select(x => x.Key).ToArray())
                reports.Remove(key);
        }
    }

    internal bool Targets(string station,string id) => visits.TryGetValue(id,out var v) && v.Station == station;

    internal VisitMechanismAudit BeginAudit(string station, int week) {
        if (Audit == null || week <= 0) return null;
        return Audit.BeginMeeting(station,reviewWeek.Any(p => p.Key.station == station && p.Value == week)
            || followWeek.Any(p => p.Key.station == station && p.Value == week));
    }

    internal PlaylistMeeting.Result Admit(PlaylistMeeting.Input m) {
        if (m.Week <= 0 || !visits.Values.Any(v => v.Station == m.StationId)) return null;
        var before = PlaylistMeeting.Resolve(m);
        foreach (var c in m.Candidates)
            if (Targets(m.StationId,c.Id) && c.Rejection == null && !c.Readd && c.Prior == SpinTier.None &&
                c.TrialStart < 0 && !c.ResearchHistory && c.PickScore > 0) c.Admit = true;
        return before;
    }

    private void Measure(PlaylistMeeting.Input m, PlaylistMeeting.Result after, string id, string stage) {
        var c = m.Candidates.Find(x => x.Id == id);
        var seat = after.Seats.Find(s => s.Id == id);
        float? threshold = c == null ? null : PlaylistMeeting.GraduationThreshold(m,c);
        if (threshold.HasValue) Audit?.Compare(m,after,c,stage);
        if (threshold.HasValue && (c.Score >= threshold.Value) != (seat?.Source == "graduated"))
            throw new InvalidOperationException("Graduation replay disagrees with observed seat");
        Margins.WriteLine(FormattableString.Invariant($"{m.Week},{m.StationId},{id},{stage},{c?.Score:R},{threshold:R},{c?.LocalRank},{seat?.Source},{(c == null ? "missing" : c.Rejection)}"));
    }

    internal void Observe(PlaylistMeeting.Input m, PlaylistMeeting.Result before, PlaylistMeeting.Result after) {
        if (m.Week <= 0) return;
        Audit?.CompareRoutes(m,after);
        if (Margins != null)
            foreach (var p in followWeek)
                if (p.Key.station == m.StationId && p.Value == m.Week) Measure(m,after,p.Key.id,"follow");
        foreach (var seat in after.Seats) {
            if (!genres.TryGetValue(seat.Id,out var genre)) continue;
            heard.Add((seat.Id,m.RegionId));
            lastGenre[(m.StationId,genre)] = m.Week;
        }
        if (reviews != null && reviewWeek.Count > 0) {
            var due = reviewWeek.Where(p => p.Key.station == m.StationId && p.Value == m.Week)
                .Select(p => p.Key.id).ToArray();
            if (due.Length > 0) {
                // Replay only this week's extra eligibility. Preserve name requests and today's pitches.
                var bids = m.Candidates.Where(c => due.Contains(c.Id)).ToDictionary(c => c, c => c.ListenerRequestSupport);
                foreach (var c in bids.Keys) c.ListenerRequestSupport = 0;
                var baseline = PlaylistMeeting.Resolve(m);
                foreach (var p in bids) p.Key.ListenerRequestSupport = p.Value;
                var losses = new Queue<PlaylistMeeting.Seat>(baseline.Seats.Where(s => !after.Seats.Any(a => a.Id == s.Id)));
                foreach (var id in due) {
                    var seat = after.Seats.Find(s => s.Id == id);
                    if (Margins != null) {
                        Measure(m,after,id,"review");
                        if (seat?.Source == "request-continued") followWeek[(m.StationId,id)] = m.Week+1;
                    }
                    var prior = baseline.Seats.Find(s => s.Id == id);
                    var displaced = seat != null && prior == null && losses.Count > 0 ? losses.Dequeue() : null;
                    float support = m.Candidates.Find(c => c.Id == id)?.ListenerRequestSupport ?? 0;
                    reviews.WriteLine(FormattableString.Invariant($"{m.Week},{m.StationId},{id},{support},{seat?.Source},{prior?.Source},{displaced?.Id},{displaced?.Source}"));
                }
                if (losses.Count != 0) throw new InvalidOperationException("Unaccounted visit displacement");
            }
        }
        if (before == null) return;
        string lost = string.Join("|",before.Seats.Select(s => s.Id).Except(after.Seats.Select(s => s.Id)));
        foreach (var v in visits.Values.Where(x => x.Station == m.StationId).ToArray()) {
            var id = v.Offer.Id;
            var c = m.Candidates.Single(x => x.Id == id);
            bool seated = before.Seats.Any(s => s.Id == id);
            bool won = !seated && after.Seats.Any(s => s.Id == id);
            if (reviews != null && won && after.Seats.Any(s => s.Id == id && s.Source == "trial"))
                reviewWeek[(m.StationId,id)] = m.Week + 1;
            string outcome = c.Rejection ?? (seated ? "already" : c.Prior != SpinTier.None || c.Readd || c.TrialStart >= 0
                ? "prior" : !c.Admit ? "declined" : won ? "won" : "outbid");
            Write(m.Week,v,outcome,won,lost);
            visits.Remove(id);
        }
    }

    private void Write(int week,Visit v,string outcome,bool won,string lost) {
        var p = v.Offer;
        log.WriteLine(FormattableString.Invariant($"{week},{p.Label},{p.Id},{p.Artist},{p.From},{p.Original},{p.To},{p.Target},{p.Share},{p.Sales},{p.Stock},{p.Inbound},{p.Value},{p.Reason},{v.Arm},{v.Station},{outcome},{(won?1:0)},{lost}"));
    }
}
