using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

public partial class ChartAuditRunner {
    // Stateless playlist comparisons. Never commit shadow decisions, move cash or reset audience age.
    private StreamWriter localAgeLog;
    private StreamWriter repLog;
    private readonly Dictionary<string, string> repTargets = new();
    private readonly Dictionary<(string id, string region), int> firstHearing = new();
    private readonly Dictionary<string, float> fourthDose = new();
    private readonly Dictionary<string, Pitch> pitches = new();
    private string[] pitchRegions;
    private int pitchWeek = -1;
    private float observedIntensity, observedFactor;
    private record Pitch(int Age, string Region, float Dose, float Global, float Local, int LocalAge,
                         float GlobalHeat, float LocalHeat, RecordRuntimeData Record);

    private float ObservePitch(RecordRuntimeData r, float intensity, float factor) {
        observedIntensity = intensity;
        observedFactor = factor;
        return intensity;
    }

    internal static int HearingAge(int week, int first, int globalAge) =>
        first <= 0 ? globalAge : Math.Clamp(week - first + 1, 1, globalAge);

    private void ObserveRadioTarget(RecordRuntimeData r, float target, float acceptance) {
        var b = r.baseRecord;
        int age = r.weeksSinceRelease;
        if (b.isPlayerOwned || b.format != ReleaseFormat.Single || age < 1 || age > 6 ||
            r.knownActRadioPush >= 0) return; // A substituted radio input has no paid label term to retime.
        var manager = CompetitorManager.Instance;
        int week = manager.PromotionAuditWeek;
        if (week < age) return; // Unknown opening service history.
        if (week != pitchWeek) { pitches.Clear(); pitchWeek = week; }
        var booking = manager.ProgrammeState?.CampaignForRecord(b.recordId);
        if (booking == null || booking.Week != week - age + 1 || booking.Share <= 0) return;
        float dose = observedIntensity;
        if (age == 4 && dose > 0) fourthDose[b.recordId] = dose;
        if (age == 6) {
            // Separate single-meeting sensitivity: price the fourth contact at age six in BOTH replays.
            // Do not renew an expired campaign or carry a hypothetical result into another week.
            if (dose != 0 || !fourthDose.Remove(b.recordId, out dose)) return;
        } else if (age > 4 || dose <= 0) return;
        pitchRegions ??= ChartManager.Instance.GetAllRegions().Select(m => m.regionId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        uint offset = 0;
        foreach (char ch in b.recordId) offset = unchecked(offset * 31 + ch);
        // Half the final contacts revisit the launch market. All earlier targets are distinct.
        int step = age >= 4 && offset % 2 == 0 ? 0 : Math.Min(age,4) - 1;
        string region = pitchRegions[((int)(offset % (uint)pitchRegions.Length) + step) % pitchRegions.Length];
        if (!r.regionalData.TryGetValue(region, out var data) || data.awaitingArrival) return;
        // Commit one reporter before seeing this week's scores. A refusal spends the visit.
        if (repLog != null && age == 4) {
            var reporters = ChartManager.Instance.ReporterStationsInRegion(region)
                .OrderBy(s => s.stationId, StringComparer.Ordinal).ToArray();
            if (reporters.Length > 0)
                repTargets[b.recordId] = reporters[(offset / (uint)pitchRegions.Length) % (uint)reporters.Length].stationId;
        }
        var key = (b.recordId, region);
        if (age < 4) firstHearing.TryAdd(key, week);
        int first = firstHearing.GetValueOrDefault(key, week);
        int localAge = HearingAge(week, first, age);
        float local = Math.Max(observedFactor, ChartSimulator.GetReleaseAgePushFactor(localAge));
        float Heat(float factor) {
            float delta = (dose * factor - r.currentLabelPush) * ChartSimulator.RADIO_LABEL_WEIGHT * acceptance
                          * ChartSimulator.GetRadioFatigue(r.weeksSincePeakUnits);
            float next = target + delta;
            return Mathf.Clamp(Mathf.Lerp(r.radioHeat, next, next > r.radioHeat ? .28f : .10f), 0f, 1f);
        }
        pitches[b.recordId] = new(age, region, dose, observedFactor, local, localAge, Heat(observedFactor), Heat(local), r);
    }

    private void ReplayLocalAge(PlaylistMeeting.Capture capture) {
        var m = capture.Input;
        if (m.Week <= 0 || m.Week != pitchWeek) return;
        if (StationPicks.Score != StationPicks.PickScore.Fit)
            throw new InvalidOperationException("Local age replay requires the #30 fit playlist.");
        foreach (var seat in capture.Result.Seats)
            firstHearing.TryAdd((seat.Id, m.RegionId), m.Week);
        var edits = new List<(PlaylistMeeting.Candidate C, Pitch P, float Original, float Global, float Local)>();
        foreach (var c in m.Candidates) {
            if (!pitches.TryGetValue(c.Id, out var p) || p.Region != m.RegionId || c.ReleaseAge != p.Age) continue;
            float trade = p.Record.currentPosition is > 0 and <= 40 ? StationNetwork.TRADE_WEIGHT : 0;
            float Pull(float heat) => 1f + heat * StationNetwork.HEAT_FOLLOW + trade;
            float Score(float heat) => c.Score * (Pull(heat) / Pull(p.Record.radioHeat));
            edits.Add((c, p, c.Score, Score(p.GlobalHeat), Score(p.LocalHeat)));
        }
        if (edits.Count == 0) return;
        if (repLog != null) {
            var visits = edits.Where(e => e.P.Age == 4 && repTargets.GetValueOrDefault(e.C.Id) == m.StationId).ToList();
            if (visits.Count > 0) {
                var reasons = visits.ToDictionary(e => e.C.Id, e => RepReason(e.C));
                var bids = visits.Where(e => reasons[e.C.Id] == "audition").Select(e => e.C).ToList();
                // Only reopen the age window. Keep every existing bid and resolve competing offers together.
                try {
                    foreach (var c in bids) c.Admit = true;
                    var before = capture.Result.Seats.ToDictionary(s => s.Id, s => s.Tier);
                    var after = PlaylistMeeting.Resolve(m).Seats.ToDictionary(s => s.Id, s => s.Tier);
                    var displaced = string.Join("|", before.Keys.Except(after.Keys));
                    foreach (var e in visits) {
                        string id = e.C.Id;
                        repLog.WriteLine(FormattableString.Invariant($"{m.Week},{m.StationId},{m.RegionId},{id},{e.P.Dose},{reasons[id]},{e.C.PickScore},{before.GetValueOrDefault(id)},{after.GetValueOrDefault(id)},{displaced}"));
                    }
                } finally {
                    foreach (var c in bids) c.Admit = false;
                }
            }
        }
        // Keep paid weeks and the deferred-contact sensitivity in separate meetings.
        foreach (bool deferred in new[] { false, true }) {
            var group = edits.Where(e => (e.P.Age == 6) == deferred).ToList();
            if (group.Count == 0) continue;
            try {
                foreach (var e in group) e.C.Score = e.Global;
                var before = PlaylistMeeting.Resolve(m).Seats.ToDictionary(s => s.Id, s => s.Tier);
                foreach (var e in group) e.C.Score = e.Local;
                var after = PlaylistMeeting.Resolve(m).Seats.ToDictionary(s => s.Id, s => s.Tier);
                foreach (var (c,p,_,global,local) in group)
                    localAgeLog.WriteLine(FormattableString.Invariant($"{m.Week},{m.StationId},{m.RegionId},{c.Id},{p.Age},{(deferred ? "deferred" : "booked")},{p.LocalAge},{p.Dose},{p.Global},{p.Local},{global},{local},{c.Rejection},{before.GetValueOrDefault(c.Id)},{after.GetValueOrDefault(c.Id)}"));
            } finally {
                foreach (var e in group) e.C.Score = e.Original;
            }
        }
    }

    internal static string RepReason(PlaylistMeeting.Candidate c) =>
        c.Rejection ?? (c.Prior != SpinTier.None ? "incumbent" :
            c.Readd || c.TrialStart >= 0 || c.ResearchHistory ? "previous-play" :
            c.Admit ? "already-eligible" : c.PickScore <= 0 ? "no-bid" : "audition");
}
