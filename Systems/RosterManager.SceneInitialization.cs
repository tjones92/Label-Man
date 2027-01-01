using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class RosterManager {
    // Diagnostic only: desired launch headcount, before SetOperatingRosterTargetFromCurrent.
    internal readonly List<SceneInitializationAppointment> SceneInitializationAppointments = new();
    internal sealed record SceneInitializationAppointment(int Round, string LabelId, string ArtistId, int SlateSize, float TrueQuality, float PerceivedQuality);
    private int sceneInitializationRound;
    private Dictionary<string, SimulatedArtist[]> initialAccessible;
    private HashSet<string> initialUnsigned;
    internal readonly Dictionary<string, SceneInitializationObservation> SceneInitialization = new(StringComparer.Ordinal);
    internal sealed record SceneInitializationObservation(int Target, int Filled, int AccessiblePreferred,
        int AccessibleSecondary, int AccessibleAny, float MeanQuality, int StrongActs);

    private static int InitializationTierPriority(LabelTier tier) => tier switch {
        LabelTier.Major => 0, LabelTier.MidTier => 1, LabelTier.Independent => 2,
        LabelTier.Boutique => 3, _ => 4
    };

    internal static List<AILabel> SceneInitializationOrder(IEnumerable<AILabel> labels, int round) =>
        labels.OrderBy(l => InitializationTierPriority(l.tier))
            .ThenBy(l => LocalSceneIdentityService.AssignmentUnit(LocalSceneIdentityService.KeyedSeed,
                $"initial-order-v1|{round}|{l.labelId}"))
            .ThenBy(l => l.labelId, StringComparer.Ordinal).ToList();

    private static bool MatchesInitialStyle(Genre[] genres, SimulatedArtist artist) =>
        genres?.Any(g => g == artist.primaryGenre || g == artist.secondaryGenre) == true;

    // Evaluate access BEFORE style fallback. A remote preferred act cannot block a local secondary act.
    internal static List<SimulatedArtist> SceneInitialPool(AILabel label, IEnumerable<SimulatedArtist> supply) {
        var accessible = supply.DistinctBy(a => a.artistId)
            .Where(a => SceneRecruitmentService.CanAccess(label, a, 0))
            .OrderBy(a => a.artistId, StringComparer.Ordinal).ToList();
        return InitialStylePool(label, accessible);
    }

    private static List<SimulatedArtist> InitialStylePool(AILabel label, List<SimulatedArtist> accessible) {
        var preferred = accessible.Where(a => MatchesInitialStyle(label.preferredGenres, a)).ToList();
        if (preferred.Count > 0) return preferred;
        var secondary = accessible.Where(a => MatchesInitialStyle(label.secondaryGenres, a)).ToList();
        return secondary.Count > 0 ? secondary : accessible;
    }

    private static int DrawSceneInitialTarget(AILabel label) {
        // Same tier fill ranges as the frozen allocation; no capacity or population retuning.
        float fill = label.tier switch {
            LabelTier.Major => (float)GameRandom.RandRange(0.6, 0.85),
            LabelTier.MidTier => (float)GameRandom.RandRange(0.5, 0.75),
            LabelTier.Independent => (float)GameRandom.RandRange(0.4, 0.7),
            LabelTier.Small => (float)GameRandom.RandRange(0.3, 0.6),
            LabelTier.Boutique => (float)GameRandom.RandRange(0.5, 0.8), _ => 0.5f
        };
        // --major-opening-roster: a Major opens with at least N acts; the fill draw above is still consumed. Off: identity.
        return MajorVolumeSwitches.OpeningTarget(label, Mathf.RoundToInt(label.maxRosterSize * fill));
    }

    private void InitializeSceneRosters(List<AILabel> labels, int year) {
        if (StartupCaches.Enabled) {
            initialAccessible = new(StringComparer.Ordinal);
            initialUnsigned = ArtistManager.Instance.GetLaunchRosterCandidates().Select(a => a.artistId).ToHashSet(StringComparer.Ordinal);
        }
        try { MidTierNationalAr.RunLaunchAllocation(() => InitializeSceneRostersCore(labels, year)); }
        finally { initialAccessible = null; initialUnsigned = null; launchAlternatives = null; }
    }

    private void InitializeSceneRostersCore(List<AILabel> labels, int year) {
        SceneInitialization.Clear();
        SceneInitializationAppointments.Clear();
        var targets = new Dictionary<string, int>(StringComparer.Ordinal);
        // Canonical preparation order makes list storage order irrelevant.
        foreach (var label in labels.OrderBy(l => l.labelId, StringComparer.Ordinal)) {
            label.InitializeRoster();
            targets.Add(label.labelId, DrawSceneInitialTarget(label));
        }
        // --opening-star-tier-share: the opening stars are signed by tier quota before the draft (OpeningTierQuotas). Off: not run.
        if (OpeningTierQuotas.StarsEnabled) {
            if (!OpeningCareers.Enabled)
                throw new InvalidOperationException(OpeningTierQuotas.StarShareSwitch.TrimEnd('=') + " stamps opening careers; opening careers are off.");
            var pool = ArtistManager.Instance.GetLaunchRosterCandidates().DistinctBy(a => a.artistId)
                .Where(a => !IsHeldForPlayer(a.artistId) && (initialUnsigned == null || initialUnsigned.Contains(a.artistId)))
                .OrderBy(a => a.artistId, StringComparer.Ordinal).ToList();
            OpeningCareerService.ReserveStars(labels, year, pool,
                l => Math.Min(targets[l.labelId], l.maxRosterSize) - l.CurrentRosterSize,
                (l, a) => {
                    InitialSignArtist(l, a, year);
                    if (a.labelId == l.labelId) initialUnsigned?.Remove(a.artistId);
                });
        }
        launchPassedOver.Clear();
        launchAlternatives = LaunchSigningEar > 0
            ? ArtistManager.Instance.GenerateReserveForLaunchDraft(year).GroupBy(LaunchKind).ToDictionary(g => g.Key, g => g.ToList()) : null;
        var remaining = labels.Where(l => l.CurrentRosterSize < targets[l.labelId]).ToList();
        // MidTier national A&R (opt-in) opens once the Majors are done; capable MidTiers that ran dry wait for it.
        var waiting = new List<AILabel>();
        void OpenNationalRouteOnceMajorsAreDone() {
            if (MidTierNationalAr.LaunchRouteOpen || !MidTierNationalAr.Enabled || remaining.Any(l => l.tier == LabelTier.Major)) return;
            MidTierNationalAr.OpenLaunchRoute();
            foreach (var label in labels.Where(MidTierNationalAr.Qualifies)) initialAccessible?.Remove(label.labelId);
            remaining.AddRange(waiting);
            waiting.Clear();
        }
        OpenNationalRouteOnceMajorsAreDone();
        for (int round = 0; remaining.Count > 0; round++) {
            sceneInitializationRound = round;
            foreach (var label in SceneInitializationOrder(remaining, round)) {
                var artist = FindArtistForLabel(label, year);
                if (artist == null) {
                    remaining.Remove(label);
                    if (MidTierNationalAr.WaitsForLaunchRoute(label)) waiting.Add(label);
                    continue;
                }
                artist = SecondHearing(label, artist);
                InitialSignArtist(label, artist, year);
                if (artist.labelId == label.labelId) initialUnsigned?.Remove(artist.artistId);
                if (label.CurrentRosterSize >= targets[label.labelId]) remaining.Remove(label);
            }
            OpenNationalRouteOnceMajorsAreDone();
        }
        var unsigned = ArtistManager.Instance.GetLaunchRosterCandidates().Where(a => !launchPassedOver.Contains(a.artistId)).ToList();
        foreach (var label in labels) {
            var accessible = unsigned.Where(a => SceneRecruitmentService.CanAccess(label, a, 0)).ToList();
            SceneInitialization[label.labelId] = new(targets[label.labelId], label.CurrentRosterSize,
                accessible.Count(a => MatchesInitialStyle(label.preferredGenres, a)),
                accessible.Count(a => MatchesInitialStyle(label.secondaryGenres, a)), accessible.Count,
                label.roster.Count == 0 ? 0f : label.roster.Average(a => a.CalculateBaseQuality()),
                label.roster.Count(a => a.CalculateBaseQuality() >= .75f));
            label.SetOperatingRosterTargetFromCurrent();
            if (ArtistPopulationLifecycle.Enabled) {
                label.populationOrigin = LabelPopulationOrigin.LaunchPopulation;
                label.operatingRosterTargetReason = LabelOperatingTargetReason.LaunchPopulation;
                label.operatingRosterTargetSource = LabelOperatingTargetReason.LaunchPopulation.ToString();
            }
        }
    }

    /// <summary>With <c>--launch-signing-ear=E</c> a label filling an opening place also hears, E times its own scouting ability on average (more at a bigger label), another act
    /// of the same music, kind and part of the world, and keeps whichever sounds better to it (RegionalSceneDirective.md §7, 4c). Without it the launch pool is
    /// 3,000 acts for about 2,930 places, so nearly everybody is signed and signed acts are no better than unsigned.
    /// The draft itself is untouched: the same choices from the same stream, so every roster keeps its size, its genres and its types. 0 is off.</summary>
    private static readonly double LaunchSigningEar = SimulationArguments.Get().LastOrDefault(a => a.StartsWith("--launch-signing-ear=", StringComparison.Ordinal)) is { } ear
        ? double.Parse(ear["--launch-signing-ear=".Length..], System.Globalization.CultureInfo.InvariantCulture) : 0;
    private Dictionary<(Genre, ArtistType, string), List<SimulatedArtist>> launchAlternatives;
    // Acts from abroad, and from the small towns a label only reaches through somebody it knows, are weighed against each other and not against the
    // cities' acts, or they would lose their places to them.
    private static (Genre, ArtistType, string) LaunchKind(SimulatedArtist act) {
        ScenePlace home = ScenePlaceRegistry.Get(act.geography?.basePlaceId);
        return (act.primaryGenre, act.type, home?.CountryCode + (home?.PlayableCityId == null ? "|outside" : ""));
    }
    /// <summary>The bigger the label, the more acts ask it for a deal *(judgement)*. A Major hears no better than a MidTier; what it has is the longest queue.</summary>
    private static double LaunchQueue(LabelTier tier) => tier switch { LabelTier.Major => 2.5, LabelTier.MidTier => 1.25, LabelTier.Independent => 1, _ => .8 };
    // An act a label turned down for a better one. It leaves the draft, or later labels would fill places they cannot fill today.
    private readonly HashSet<string> launchPassedOver = new(StringComparer.Ordinal);

    private SimulatedArtist SecondHearing(AILabel label, SimulatedArtist chosen) {
        if (launchAlternatives == null || !launchAlternatives.TryGetValue(LaunchKind(chosen), out var others)) return chosen;
        double hears = LaunchSigningEar * LaunchQueue(label.tier) * Math.Clamp(label.scoutingAbility, 0f, 1f);
        int count = (int)hears;
        if (LocalSceneIdentityService.AssignmentUnit(LocalSceneIdentityService.KeyedSeed, $"launch-ear-v1|{label.labelId}|{chosen.artistId}") < hears - count) count++;
        if (count == 0) return chosen;
        SimulatedArtist best = SceneRecruitmentService.Slate(label, others.Where(a => !IsHeldForPlayer(a.artistId)), 0, -1, count, out _)
            .Append(chosen).MaxBy(a => ScoutingPerception.PerceivedQuality(a, label, -1));
        if (best == chosen) return chosen;
        others.Remove(best);
        SceneInitializationAppointments[^1] = SceneInitializationAppointments[^1] with { ArtistId = best.artistId,
            TrueQuality = best.CalculateBaseQuality(), PerceivedQuality = ScoutingPerception.PerceivedQuality(best, label, -1) };
        launchPassedOver.Add(chosen.artistId);
        initialUnsigned?.Remove(chosen.artistId);
        return best;
    }
    private SimulatedArtist FindSceneInitialArtist(AILabel label) {
        List<SimulatedArtist> pool;
        if (initialAccessible != null) {
            // Access, geography and style do not change during launch allocation. Only unsigned membership does.
            if (!initialAccessible.TryGetValue(label.labelId, out var accessible)) {
                accessible = ArtistManager.Instance.GetLaunchRosterCandidates().DistinctBy(a => a.artistId)
                    .Where(a => SceneRecruitmentService.CanAccess(label, a, 0))
                    .OrderBy(a => a.artistId, StringComparer.Ordinal).ToArray();
                initialAccessible.Add(label.labelId, accessible);
            }
            pool = InitialStylePool(label, accessible.Where(a => initialUnsigned.Contains(a.artistId) && !IsHeldForPlayer(a.artistId)).ToList());
        } else pool = SceneInitialPool(label, ArtistManager.Instance.GetLaunchRosterCandidates().Where(a => !IsHeldForPlayer(a.artistId) && !launchPassedOver.Contains(a.artistId)));
        // A stable prelaunch read, not a new read on every round. Replace signed slate members
        // from the remaining real pool; repeated queries cannot reroll perception.
        var slate = SceneRecruitmentService.Slate(label, pool, 0, -1,
            GetDiscoverySlateSize(label.scoutingAbility), out _);
        var scored = slate.Select(a => (artist: a, score: ScoreArtistForLabel(a, label)))
            .Where(x => x.score > 0f).OrderByDescending(x => x.score)
            .ThenBy(x => x.artist.artistId, StringComparer.Ordinal).Take(10).ToList();
        if (scored.Count == 0) return null;
        SimulatedArtist Pick(SimulatedArtist artist) {
            SceneInitializationAppointments.Add(new(sceneInitializationRound, label.labelId, artist.artistId, slate.Count,
                artist.CalculateBaseQuality(), ScoutingPerception.PerceivedQuality(artist, label, -1)));
            return artist;
        }
        float roll = (float)GameRandom.RandRange(0f, scored.Sum(x => x.score));
        foreach (var entry in scored) { roll -= entry.score; if (roll <= 0f) return Pick(entry.artist); }
        return Pick(scored[^1].artist);
    }
}
