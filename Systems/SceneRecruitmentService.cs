using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Recruitment access, not distribution access. Numerical ranges are provisional gameplay
/// parameters. Queries never invent referrals, tours, moves, births or random-stream draws.</summary>
public static class SceneRecruitmentService {
    public readonly record struct Access(bool Eligible, string Route, string HqPlaceId, string BasePlaceId,
        float? RoadMiles, float Weight, string Evidence) {
        public float Locality => Route == "Catchment" ? 1f : Route == "LocalVisitor" ? .8f :
            Route == "RoadCircuit" ? .5f : 0f;
    }

    public static Access Explain(AILabel label, SimulatedArtist artist, int week) =>
        Explain(label, artist, week, null, ScenePlaceRegistry.Get(label?.geography?.basePlaceId));

    /// <param name="placeAccess">One slate's memo of the label-and-town part of the answer (everything after the guest test),
    /// keyed by the act's base place. That part reads only the label, the two places and the week.</param>
    /// <param name="hq">The label's base place, looked up once by the caller.</param>
    private static Access Explain(AILabel label, SimulatedArtist artist, int week, Dictionary<ScenePlace, Access> placeAccess, ScenePlace hq) {
        ScenePlace home = artist?.geography?.ResolveBasePlace();
        if (hq == null || home == null) return new(false, "UnknownPlace", hq?.Id, home?.Id, null, 0f, null);
        string hqScene = hq.PlayableCityId ?? hq.Id;
        string homeScene = home.PlayableCityId ?? home.Id;
        if (hq.CountryCode == home.CountryCode && hqScene == homeScene)
            return new(true, "Catchment", hq.Id, home.Id, 0f, 1f, null);
        // A dated guest encounter is a real nonlocal route. Expired/future/alumnus rows do not qualify.
        // The earliest start wins, then the ordinal-first provenance; the first such row on a full tie.
        SceneParticipation guest = null;
        // Only dated non-resident rows with provenance can qualify; the act keeps that subset, in order.
        var guestRows = artist.RecruitmentGuestRows();
        if (guestRows != null)
            foreach (var p in guestRows) {
                if (p.sceneId != hqScene || p.startWeek > week || p.endWeek.Value < week) continue;
                if (guest == null || p.startWeek < guest.startWeek ||
                    p.startWeek == guest.startWeek && StringComparer.Ordinal.Compare(p.provenance, guest.provenance) < 0) guest = p;
            }
        if (guest != null)
            return new(true, "LocalVisitor", hq.Id, home.Id, null, .85f, guest.provenance);
        // An act on tour can be heard, and signed, by a label in a town it is playing this week.
        if (LocalSceneRoomService.PlayingThisWeek(artist, hqScene))
            return new(true, "LocalVisitor", hq.Id, home.Id, null, .85f, "on tour in " + hqScene);
        if (placeAccess == null) return ExplainBeyondGuest(label, hq, home, week);
        if (!placeAccess.TryGetValue(home, out var access)) placeAccess.Add(home, access = ExplainBeyondGuest(label, hq, home, week));
        return access;
    }

    private static Access ExplainBeyondGuest(AILabel label, ScenePlace hq, ScenePlace home, int week) {
        Access Result(bool eligible, string route, float? miles = null, float weight = 0f, string evidence = null) =>
            new(eligible, route, hq.Id, home.Id, miles, weight, evidence);
        if (hq.CountryCode == "GB" && home.CountryCode == "GB" &&
            SceneSourceService.Connection(label, home.Id, week) is { } sourceCircuit)
            return Result(true, "SourceCircuit", null, .25f, sourceCircuit.Id + ": " + sourceCircuit.Provenance);
        if (hq.CountryCode == "US" && home.CountryCode == "US" && SceneSourceService.IsSource(home.Id) &&
            SceneSourceService.Connection(label, home.Id, week) is { } specialist)
            return Result(true, "SpecialistReferral", null, .25f, specialist.Id + ": " + specialist.Provenance);
        if (hq.CountryCode == "US" && home.CountryCode != "US" &&
            SceneSourceService.Profile(home.Id) != null && SceneSourceService.Connection(label, home.Id, week) is { } connection)
            return Result(true, "ForeignAgency", null, .12f, connection.Id + ": " + connection.Provenance);
        if (hq.CountryCode != "US" || home.CountryCode != "US")
            return Result(false, "NoInternationalConnection");
        // Never use legacy distribution proxies as a literal satellite HQ or unknown road route.
        float? miles = hq.PlayableCityId != null && home.PlayableCityId != null
            ? DistanceModel.GetRoadMilesBetween(hq.PlayableCityId, home.PlayableCityId)
            : ScenePlaceRegistry.TryDomesticRoadMiles(hq.Id, home.Id, out double roadMiles) ? (float)roadMiles : null;
        float radius = label.tier switch {
            LabelTier.Major => 900f, LabelTier.MidTier => 650f,
            LabelTier.Independent => 350f, _ => 225f
        };
        if (miles.HasValue && float.IsFinite(miles.Value) && miles.Value > 0f && miles.Value <= radius)
            return Result(true, "RoadCircuit", miles, 1f / (1f + miles.Value / 150f));
        // Native A&R capacity only: borrowed trucks/wholesalers confer no talent connection.
        if ((label.tier == LabelTier.Major || label.tier == LabelTier.MidTier && MidTierNationalAr.Applies) &&
            label.scoutingAbility >= .5f && label.nationalReach >= .5f)
            return Result(true, "NationalAr", miles, .12f);
        return Result(false, miles.HasValue ? "OutsideReach" : "UnknownRoadRoute", miles);
    }

    /// <summary>Set by the player desk: how far the player's visible pursuit weights an act in an AI slate (1 = not at all).
    /// Unset, or no player label, leaves every slate exactly as before.</summary>
    public static Func<SimulatedArtist, double> ActVisibility { get; set; }

    public static List<SimulatedArtist> Slate(AILabel label, IEnumerable<SimulatedArtist> pool,
        int week, int window, int count, out int accessibleCount) {
        // Keyed by the registry's place object (one per id), which hashes faster than its id string.
        var placeAccess = new Dictionary<ScenePlace, Access>(ReferenceEqualityComparer.Instance);
        ScenePlace hq = ScenePlaceRegistry.Get(label?.geography?.basePlaceId);
        var accessible = new List<(SimulatedArtist Artist, Access Access)>();
        foreach (var a in pool) {
            var access = Explain(label, a, week, placeAccess, hq);
            if (access.Eligible) accessible.Add((a, access));
        }
        // --local-type-mix: the town is full of bands, and labels still look first at the kinds of act that sell. Off: always 1.
        int year = LocalTypeMix.Enabled ? TimeManager.Instance?.CurrentDate.year ?? 1960 : 0;
        double Wanted(SimulatedArtist artist) => LocalTypeMix.Enabled ? LocalTypeMix.Interest(artist, year) : 1;
        accessibleCount = accessible.Count;
        // Weighted sampling without replacement. Attention remains finite, including recovery.
        ulong keyPrefix = LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.BeginAssignment(LocalSceneIdentityService.KeyedSeed),
            $"recruitment-v1|{label.labelId}|".AsSpan());
        string windowSuffix = "|" + window.ToString(System.Globalization.CultureInfo.InvariantCulture);
        double Key(SimulatedArtist artist) => -Math.Log(Math.Max(1e-12, LocalSceneIdentityService.FinishAssignment(
            LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.AppendAssignment(keyPrefix, artist.artistId.AsSpan()), windowSuffix.AsSpan()))));
        double Seen(SimulatedArtist artist) => ActVisibility?.Invoke(artist) ?? 1d;
        if (!LocalScenes.AttentionFeedbackAudit) {
            if (count <= 0 || accessible.Count == 0) return new List<SimulatedArtist>();
            var feedback = LocalScenes.AttentionFeedback ? SceneAttentionFeedback.Capture(week) : null;
            int cap = Math.Min(count, accessible.Count);
            var top = new List<(double Score, string Id, SimulatedArtist Artist)>(cap);
            for (int i = 0; i < accessible.Count; i++) {
                var item = accessible[i];
                double weight = item.Access.Weight * Wanted(item.Artist) * (feedback == null
                    ? Seen(item.Artist)
                    // The scene's attention and the player's visible pursuit both say "people are looking here"; the larger counts, never both.
                    : Math.Max(feedback.Multiplier(item.Access.BasePlaceId, item.Artist.primaryGenre), Seen(item.Artist)));
                double score = Key(item.Artist) / weight;
                string id = item.Artist.artistId;
                if (top.Count < cap) {
                    top.Add((score, id, item.Artist));
                    int idx = top.Count - 1;
                    while (idx > 0 && (top[idx].Score < top[idx - 1].Score ||
                        top[idx].Score == top[idx - 1].Score && StringComparer.Ordinal.Compare(top[idx].Id, top[idx - 1].Id) < 0)) {
                        (top[idx], top[idx - 1]) = (top[idx - 1], top[idx]);
                        idx--;
                    }
                } else {
                    var last = top[cap - 1];
                    if (score < last.Score || score == last.Score && StringComparer.Ordinal.Compare(id, last.Id) < 0) {
                        int idx = cap - 1;
                        top[idx] = (score, id, item.Artist);
                        while (idx > 0 && (top[idx].Score < top[idx - 1].Score ||
                            top[idx].Score == top[idx - 1].Score && StringComparer.Ordinal.Compare(top[idx].Id, top[idx - 1].Id) < 0)) {
                            (top[idx], top[idx - 1]) = (top[idx - 1], top[idx]);
                            idx--;
                        }
                    }
                }
            }
            var result = new List<SimulatedArtist>(top.Count);
            for (int i = 0; i < top.Count; i++) result.Add(top[i].Artist);
            return result;
        }
        var auditFeedback = SceneAttentionFeedback.Capture(week);
        var weighted = accessible.Select(x => (x.Artist, x.Access,
            // The scene's attention and the player's visible pursuit both say "people are looking here"; the larger counts, never both.
            Multiplier: Math.Max(auditFeedback.Multiplier(x.Access.BasePlaceId, x.Artist.primaryGenre), Seen(x.Artist)), Key: Key(x.Artist) / Wanted(x.Artist))).ToArray();
        var selected = weighted.OrderBy(x => x.Key / (x.Access.Weight * x.Multiplier))
            .ThenBy(x => x.Artist.artistId, StringComparer.Ordinal).Take(count).ToArray();
        var baseline = weighted.OrderBy(x => x.Key / x.Access.Weight)
            .ThenBy(x => x.Artist.artistId, StringComparer.Ordinal).Take(count);
        SceneAttentionFeedback.Observe(weighted.Select(x => x.Multiplier), selected.Select(x => x.Multiplier),
            baseline.Select(x => x.Artist.artistId), selected.Select(x => x.Artist.artistId));
        return selected.Select(x => x.Artist).ToList();
    }

    public static bool CanAccess(AILabel label, SimulatedArtist artist, int week) =>
        !LocalScenes.Recruitment || Explain(label, artist, week).Eligible;

    public static void RecordSigning(AILabel label, SimulatedArtist artist, int week, int year, string phase) {
        if (!LocalScenes.Recruitment) return;
        Access access = Explain(label, artist, week);
        if (!access.Eligible) throw new InvalidOperationException("Recruitment committed without geographic access.");
        artist.sceneRecruitmentHistory ??= new List<SceneRecruitmentRecord>();
        artist.sceneRecruitmentHistory.Add(new SceneRecruitmentRecord {
            LabelId = label.labelId, ArtistId = artist.artistId, SigningGenre = artist.primaryGenre, Week = week, Year = year,
            Phase = phase, Route = access.Route, HqPlaceId = access.HqPlaceId,
            BasePlaceId = access.BasePlaceId, RoadMiles = access.RoadMiles,
            AccessEvidence = access.Evidence,
            OriginPlaceId = artist.geography?.originPlaceId,
            Explanation = access.Route is "ForeignAgency" or "SourceCircuit" or "SpecialistReferral" ? "Dated business introduction; no artist travel, move, master license or new distribution implied" :
                access.Route == "LocalVisitor" ? "Dated guest participation at HQ; base retained" :
                "Recruitment access v1; contract retains origin and working base; no relocation required"
        });
    }
}
