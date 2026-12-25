using System;
using System.Collections.Generic;
using System.Linq;

public sealed record SceneAttentionEvidence(string EventId, string ArtistId, string LabelId,
    int SigningWeek, string PlaceId, Genre? SigningGenre, double Attribution,
    double DecayedImpulse, string Provenance);
public sealed record SceneAttentionObservation(string PlaceId, int Week, int ContributingEvents,
    double SigningHeat, double RawDecayedImpulse);
public sealed record SceneAttentionSnapshot(IReadOnlyList<SceneAttentionObservation> Cities,
    IReadOnlyList<SceneAttentionEvidence> Evidence);

/// <summary>Observation-only projection from committed contracts, not a news claim or
/// an economic reader. Initial allocation is not an event. Attribution has a single
/// bounded budget across working base, origin and HQ; missing places retain no credit.
/// Repeated reads/reloads cannot double-award an impulse because there are no writes.</summary>
public static class SceneDynamicsAttention {
    public const double HalfLifeWeeks = 8;
    public const double SigningImpulse = .05;
    public const int HorizonWeeks = 104;
    public static double Decay(double impulse, int elapsedWeeks) => elapsedWeeks < 0 ? 0 :
        Math.Max(0, impulse) * Math.Pow(.5, elapsedWeeks / HalfLifeWeeks);
    public static double BoundedHeat(double impulse) => 1 - Math.Exp(-Math.Max(0, impulse));

    public static SceneAttentionSnapshot Project(IEnumerable<SceneRecruitmentRecord> records, int week) {
        if (week < 0) throw new ArgumentOutOfRangeException(nameof(week));
        var evidence = new List<SceneAttentionEvidence>();
        // Ledger identity is artist + label + week + commit phase. Two distinct labels
        // remain distinct events; exact duplicate rows are suppressed. This ledger lacks
        // daily contract ordinals, so same-pair same-week repeats cannot be distinguished.
        string Key(SceneRecruitmentRecord r) => $"{r.ArtistId}|{r.LabelId}|{r.Week}|{r.Phase}";
        foreach (var r in (records ?? Array.Empty<SceneRecruitmentRecord>())
            .Where(r => r != null && r.Phase is "DailyMarket" or "WeeklyMarket" or "PlayerRival")
            .Where(r => !string.IsNullOrWhiteSpace(r.ArtistId) && !string.IsNullOrWhiteSpace(r.LabelId)
                && r.Week >= 0 && r.Week <= week && week - r.Week <= HorizonWeeks)
            .OrderBy(Key, StringComparer.Ordinal).ThenBy(r => r.BasePlaceId, StringComparer.Ordinal)
            .ThenBy(r => r.OriginPlaceId, StringComparer.Ordinal).ThenBy(r => r.HqPlaceId, StringComparer.Ordinal)
            .ThenBy(r => r.SigningGenre).GroupBy(Key, StringComparer.Ordinal).Select(g => g.First())) {
            var claims = new[] { (Place: r.BasePlaceId, Share: .6), (Place: r.OriginPlaceId, Share: .2), (Place: r.HqPlaceId, Share: .2) };
            foreach (var claim in claims.Where(c => ScenePlaceRegistry.Get(c.Place) != null)
                .GroupBy(c => LocalScenePersistenceService.SceneIdFor(c.Place), StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)) {
                double share = claim.Sum(c => c.Share);
                evidence.Add(new(Key(r), r.ArtistId, r.LabelId, r.Week, claim.Key, r.SigningGenre, share,
                    Decay(SigningImpulse * share, week - r.Week),
                    "Committed contract ledger; base 0.6, origin 0.2, HQ 0.2; unknown historical genre stays unknown"));
            }
        }
        var groups = evidence.GroupBy(e => e.PlaceId).ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
        var cities = ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && p.Id == p.PlayableCityId)
            .OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => {
                var items = groups.GetValueOrDefault(p.Id) ?? Array.Empty<SceneAttentionEvidence>();
                double raw = items.Sum(e => e.DecayedImpulse);
                return new SceneAttentionObservation(p.Id, week, items.Length, BoundedHeat(raw), raw);
            }).ToArray();
        return new(Array.AsReadOnly(cities), Array.AsReadOnly(evidence.ToArray()));
    }
    internal static Dictionary<(string Place, Genre Genre), double> ProjectHeat(IEnumerable<SceneRecruitmentRecord> records, int week) {
        if (week < 0) throw new ArgumentOutOfRangeException(nameof(week));
        var result = new Dictionary<(string Place, Genre Genre), double>();
        if (records == null) return result;
        string Key(SceneRecruitmentRecord r) => $"{r.ArtistId}|{r.LabelId}|{r.Week}|{r.Phase}";
        var deduped = records
            .Where(r => r != null && r.Phase is "DailyMarket" or "WeeklyMarket" or "PlayerRival")
            .Where(r => !string.IsNullOrWhiteSpace(r.ArtistId) && !string.IsNullOrWhiteSpace(r.LabelId)
                && r.Week >= 0 && r.Week <= week && week - r.Week <= HorizonWeeks)
            .OrderBy(Key, StringComparer.Ordinal).ThenBy(r => r.BasePlaceId, StringComparer.Ordinal)
            .ThenBy(r => r.OriginPlaceId, StringComparer.Ordinal).ThenBy(r => r.HqPlaceId, StringComparer.Ordinal)
            .ThenBy(r => r.SigningGenre).GroupBy(Key, StringComparer.Ordinal).Select(g => g.First());
        var sums = new Dictionary<(string Place, Genre Genre), double>();
        foreach (var r in deduped) {
            if (!r.SigningGenre.HasValue) continue;
            string s1 = ScenePlaceRegistry.Get(r.BasePlaceId) != null ? LocalScenePersistenceService.SceneIdFor(r.BasePlaceId) : null;
            string s2 = ScenePlaceRegistry.Get(r.OriginPlaceId) != null ? LocalScenePersistenceService.SceneIdFor(r.OriginPlaceId) : null;
            string s3 = ScenePlaceRegistry.Get(r.HqPlaceId) != null ? LocalScenePersistenceService.SceneIdFor(r.HqPlaceId) : null;
            double v1 = s1 != null ? .6 : 0;
            double v2 = s2 != null ? .2 : 0;
            double v3 = s3 != null ? .2 : 0;
            if (s1 != null && s2 == s1) { v1 += v2; s2 = null; }
            if (s1 != null && s3 == s1) { v1 += v3; s3 = null; }
            if (s2 != null && s3 == s2) { v2 += v3; s3 = null; }
            // Emit in exact ordinal order of non-null scene IDs to match OrderBy(g => g.Key, StringComparer.Ordinal).
            if (s1 != null && s2 != null && StringComparer.Ordinal.Compare(s1, s2) > 0) { (s1, s2) = (s2, s1); (v1, v2) = (v2, v1); }
            if (s2 != null && s3 != null && StringComparer.Ordinal.Compare(s2, s3) > 0) { (s2, s3) = (s3, s2); (v2, v3) = (v3, v2); }
            if (s1 != null && s2 != null && StringComparer.Ordinal.Compare(s1, s2) > 0) { (s1, s2) = (s2, s1); (v1, v2) = (v2, v1); }
            int elapsed = week - r.Week;
            Genre genre = r.SigningGenre.Value;
            if (s1 != null) { var k = (s1, genre); sums[k] = sums.GetValueOrDefault(k) + Decay(SigningImpulse * v1, elapsed); }
            if (s2 != null) { var k = (s2, genre); sums[k] = sums.GetValueOrDefault(k) + Decay(SigningImpulse * v2, elapsed); }
            if (s3 != null) { var k = (s3, genre); sums[k] = sums.GetValueOrDefault(k) + Decay(SigningImpulse * v3, elapsed); }
        }
        foreach (var kv in sums) result[kv.Key] = BoundedHeat(kv.Value);
        return result;
    }
    public static SceneAttentionSnapshot Capture(int week) {
        if (!LocalScenes.Persisting) throw new InvalidOperationException("Attention observation requires persistence.");
        var records = new List<SceneRecruitmentRecord>();
        foreach (var a in ArtistManager.Instance.GetAllArtists()) {
            var history = a.sceneRecruitmentHistory;
            if (history != null && history.Count > 0) records.AddRange(history);
        }
        return Project(records, week);
    }
}
