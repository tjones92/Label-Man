using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

// Fixed-input station replays. No additional random stream draws or changes to the live sheet.
internal sealed class VisitMechanismAudit : IDisposable {
    private readonly StreamWriter routes, comparisons;
    private sealed record Option(RadioStation Station, bool Selected, float Fit, bool Recent);
    private sealed record Terms(float Support, float Ratio, float Standing, float Perceived,
        float Exponent, float Taste, float Judgment, double Ear, float[] Multipliers);
    private readonly Dictionary<string,Dictionary<string,Option>> options = new();
    private readonly Dictionary<string,float> bids = new();
    private readonly Dictionary<string,Terms> terms = new();
    private Dictionary<string,Option> current;
    internal bool Comparing { get; private set; }
    private static readonly string[] Cases = {"live","exactRank","wideRank","noRank","linear","national",
        "flatTaste","ear","wideEar","noSales","halfRank","exactWide","exactWideEar"};

    internal VisitMechanismAudit(Func<string,string,StreamWriter> open) {
        routes = open("routes","week,station,record,selected,format,fit,recent,reach,autonomy,reason,bid,score,without,withPitch,won,displaced");
        comparisons = open("mechanisms","week,station,record,stage,variant,rank,perceived,ratio,standing,support,exponent,taste,judgment,ear,score,seat,regularLost,regularAdded,removed");
    }
    public void Dispose() { routes.Dispose(); comparisons.Dispose(); }
    internal void BeginWeek() => options.Clear();
    internal void Offer(RadioStation station, string id, bool selected, float fit, bool recent) {
        if (!options.TryGetValue(station.stationId,out var list)) options[station.stationId] = list = new();
        list.Add(id,new(station,selected,fit,recent));
    }
    internal VisitMechanismAudit BeginMeeting(string station,bool compare) {
        Comparing = compare;
        terms.Clear();
        bids.Clear();
        current = options.GetValueOrDefault(station);
        return compare || current != null ? this : null;
    }
    internal bool Routing(string id) => current?.ContainsKey(id) == true;
    internal void Bid(string id,float bid) => bids.Add(id,bid);

    internal void CompareRoutes(PlaylistMeeting.Input m, PlaylistMeeting.Result live) {
        if (current == null) return;
        foreach (var (id,o) in current) {
            var c = m.Candidates.Find(x => x.Id == id);
            float bid = bids.GetValueOrDefault(id) * (c?.SameSongMultiplier ?? 1f);
            string reason = c == null ? "missing" : c.Rejection ?? (c.Readd || c.Prior != SpinTier.None ||
                c.TrialStart >= 0 || c.ResearchHistory ? "history" : bid <= 0 ? "ear" : "eligible");
            var before = live;
            var after = live;
            // One contact changes at a time. Other real pitches at this destination stay in the meeting.
            if (reason == "eligible") {
                var prior = (c.Admit,c.PickScore,c.NameTrial);
                try {
                    if (o.Selected) {
                        c.Admit = false;
                        before = PlaylistMeeting.Resolve(m);
                    } else {
                        c.Admit = true;
                        c.PickScore = bid;
                        c.NameTrial = false;
                        after = PlaylistMeeting.Resolve(m);
                    }
                } finally { (c.Admit,c.PickScore,c.NameTrial) = prior; }
            }
            var old = before.Seats.Find(s => s.Id == id);
            var seat = after.Seats.Find(s => s.Id == id);
            bool win = old == null && seat != null;
            string lost = win ? string.Join("|",before.Seats.Select(s=>s.Id).Except(after.Seats.Select(s=>s.Id))) : "";
            routes.WriteLine(FormattableString.Invariant($"{m.Week},{m.StationId},{id},{o.Selected},{o.Station.format},{o.Fit:R},{o.Recent},{o.Station.EffectiveReach():R},{o.Station.djAutonomy:R},{reason},{bid:R},{c?.Score:R},{old?.Source},{seat?.Source},{win},{lost}"));
        }
    }

    internal void Factors(RecordRuntimeData rec, RadioStation station, float national, float support,
            float taste, float judgment, float autonomy) {
        string id = rec.baseRecord.recordId;
        rec.regionalData.TryGetValue(station.regionId,out var d);
        float rank = d?.localSalesRank ?? 0;
        float perceived = rank * Mathf.Exp(StationRegionalSupport.StandingRankNoise *
            BandLife.Normal("station-rank|" + station.stationId + "|" + id));
        bool sold = d != null && d.localPeakUnits > 0;
        float ratio = sold ? Mathf.Clamp(RegionalAudience.LocalSignalUnits(d)/(float)d.localPeakUnits,0,1) : 1;
        float Weight(float r,float scale) => !sold || r <= 0 ? StationRegionalSupport.StandingFloor :
            Mathf.Max(StationRegionalSupport.StandingFloor,Mathf.Exp(-(r-1)/scale));
        float scale = StationRegionalSupport.StandingRankScale;
        float standing = Weight(perceived,scale);
        if (Math.Abs(ratio*standing-support) > .00001f)
            throw new InvalidOperationException("Unexpected station support profile");
        float power = 1 + (1-autonomy)*2;
        float sales = Mathf.Pow(support,power);
        float Reprice(float value) => sales > 0 ? Mathf.Pow(value,power)/sales : 1;
        double ear = 0;
        if (SingleCommercialFit.Applies(rec)) {
            var label = ChartManager.Instance?.GetLabelById(rec.baseRecord.labelId);
            ear = SingleCommercialFit.EarLog(rec,label,station.stationId)
                + StationPicks.FitNoise * BandLife.Normal("dj-ear|" + station.stationId + "|" + id)
                - SingleCommercialFit.UnexposedCapLog - (StationPicks.FitBar ?? 0);
        }
        // Symmetric, bounded sensitivity around the fit bar, applied to every eligible side.
        float carry = (float)Math.Pow(2,Math.Clamp(ear,-1,1));
        float wide = Reprice(ratio*Weight(perceived,2*scale));
        float exactWide = Reprice(ratio*Weight(rank,2*scale));
        terms.Add(id,new(support,ratio,standing,perceived,power,taste,judgment,ear,new[] {
            1f,Reprice(ratio*Weight(rank,scale)),wide,Reprice(ratio),sales>0?support/sales:1,
            Reprice(national),1/taste,carry,wide*carry,sales>0?1/sales:1,
            Reprice(ratio*(1+standing)*.5f),exactWide,exactWide*carry
        }));
    }

    internal void Compare(PlaylistMeeting.Input m,PlaylistMeeting.Result live,PlaylistMeeting.Candidate focus,string stage) {
        // ResponseAuditionProbe replaces the ordinary formula for research-history titles,
        // even on some geographically rejected records. Preserve that distinct scoring rule.
        var rows = m.Candidates.Where(c=>c.Rejection == null && !c.ResearchHistory && c.Score>0)
            .Select(c=>(c,original:c.Score,t:terms[c.Id])).ToArray();
        var f = terms[focus.Id];
        static HashSet<string> Regular(PlaylistMeeting.Result r) => r.Seats.Where(s=>s.Source is
            "ranked" or "graduated" or "research-graduated" or "readd" or "track-record-graduated").Select(s=>s.Id).ToHashSet();
        var original = Regular(live);
        try {
            for (int i=0;i<Cases.Length;i++) {
                foreach (var row in rows) row.c.Score = row.original * row.t.Multipliers[i];
                var replay = PlaylistMeeting.Resolve(m);
                var regular = Regular(replay);
                var seat = replay.Seats.Find(s=>s.Id==focus.Id);
                string removed = string.Join("|",live.Seats.Select(s=>s.Id).Except(replay.Seats.Select(s=>s.Id)));
                comparisons.WriteLine(FormattableString.Invariant($"{m.Week},{m.StationId},{focus.Id},{stage},{Cases[i]},{focus.LocalRank},{f.Perceived:R},{f.Ratio:R},{f.Standing:R},{f.Support:R},{f.Exponent:R},{f.Taste:R},{f.Judgment:R},{f.Ear:R},{focus.Score:R},{seat?.Source},{original.Except(regular).Count()},{regular.Except(original).Count()},{removed}"));
            }
        } finally {
            foreach (var row in rows) row.c.Score = row.original;
        }
    }
}
