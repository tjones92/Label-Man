using System;
using System.Collections.Generic;
using System.Linq;
using Phase = ArtistArcPhase;
using Intent = ReleaseCreativeIntent;

[Serializable]
public sealed class ActChapter {
    public int week, year, era;
    public Phase phase;
    public string reason, record;
}

[Serializable]
public sealed class ActIssue {
    public string project, record;
    public Phase? direction;
    public bool substantial;
}

[Serializable]
public sealed class ActCareerHistory {
    public List<ActChapter> chapters = new();
    public HashSet<string> projects = new(), hits = new(), completed = new();
    public List<ActIssue> pending = new();
    public int openingHits, openingProjects, lastHit = -1, lastIssue = -1, reviewed = -1;
    public int weakRuns, pendingMisses, directionCount, lastEra = -1;
    public int lastNational = -1, firstMiss = -1;
    public bool onNational;
    public Phase? direction;
    public string pendingHit, pendingReturn, pendingMiss;
    public int pauseStart = -1, reviewWeek = -1, resumed = -1;
    public string pauseReason;
    public float openingRoyalties, lastRoyalties;
    public int paidPeriods, sampledWeek, openingWeek;
    public bool workedRooms;
    public int lineupWeek = -1;
    public float lineupChange;
    public int DistinctHits => openingHits + hits.Count;
}

// Chart callbacks collect evidence. A single settlement pass resolves simultaneous
// events in a stable order and never changes commercial standing or the genre window.
public static class ActCareerArcs {
    internal static bool Enabled;
    internal const int ComebackWeeks = 104, ComebackMisses = 5;
    const int LegacyWeeks = 60;

    internal static ActCareerHistory Ensure(SimulatedArtist a, int week, int year) {
        if (a.arc != null) return a.arc;
        ArtistEvolutionService.Initialize(a, year);
        if (a.evolution == null) {
            a.evolution = new ArtistEvolutionProfile { artisticCenter = a.primaryGenre, confidence = .5f };
            ArtistEvolutionService.DeriveDisposition(a, a.evolution);
        }
        // Historical counts are the only evidence available in old saves. Never
        // manufacture dates for prior hits or count the first live callback twice.
        return a.arc = new ActCareerHistory { openingHits = a.top40Hits, openingProjects = a.totalReleases,
            openingWeek = week, sampledWeek = week, openingRoyalties = a.totalRoyaltyEarnings,
            lastRoyalties = a.totalRoyaltyEarnings };
    }

    static string Key(Record r) => r.format == ReleaseFormat.Album ? "lp:"+r.recordId :
        string.IsNullOrEmpty(r.PlugMasterId) ? r.recordId : r.PlugMasterId;

    internal static void Issue(SimulatedArtist a, Record r, int week, int year) {
        if (a == null || r.projectRole is ProjectRecordRole.ExternalOrLegacy or ProjectRecordRole.AlbumExtraction) return;
        var h = Ensure(a,week,year);
        var plan = r.creativePlan;
        var t = ActPersona.Taxonomy(r);
        bool changed = plan?.reference is { } prev && t != null &&
            (prev.production != SongProduction.Unknown && t.production != SongProduction.Unknown && prev.production != t.production ||
             prev.archetype != SongArchetype.Unknown && t.archetype != SongArchetype.Unknown && prev.archetype != t.archetype);
        bool concept = r.album?.albumFormat == AlbumFormat.Concept;
        Phase? direction = plan?.intent switch {
            Intent.Experiment when changed => Phase.Experimental,
            Intent.Statement when concept || r.album?.thematicCohesion >= .62f => Phase.Conceptual,
            Intent.ReturnToRoots when a.persona?.roots == r.primaryGenre &&
                Math.Abs(r.danceability-a.persona.formation.groove) < .15f => Phase.RootsReturn,
            Intent.ChaseHit when r.songSource is SongMaterialSource.ExternalProfessional or SongMaterialSource.LabelStaffWriter
                or SongMaterialSource.CoverRecentHit => Phase.CommercialPivot,
            _ => null
        };
        h.pending.Add(new ActIssue { project = string.IsNullOrEmpty(r.albumProjectId) ? Key(r) : "project:"+r.albumProjectId,
            record = r.recordId, direction = direction, substantial = concept && direction == Phase.Conceptual });
    }

    static string First(string a, string b) => a == null || string.CompareOrdinal(a,b)>0 ? b : a;

    // Presence is weekly, including holdovers and catalogue returns. Only a new
    // performance can claim the comeback. Compare to the prior settled week.
    internal static void NationalWeek(SimulatedArtist a, int week, int year) =>
        Ensure(a,week,year).onNational = true;

    internal static void Hit(SimulatedArtist a, Record r, int week, int year) {
        var h = Ensure(a,week,year);
        if (r.format == ReleaseFormat.Single) h.onNational = true;
        if (!h.hits.Add(Key(r))) return;
        h.pendingHit = First(h.pendingHit,r.recordId);
        if (r.format != ReleaseFormat.Single) return;
        // A fresh single can be cut ahead of its eventual chart return.
        // Opening counts alone give no reliable date for the previous hit.
        if (r.creativePlan?.sessionWeek is not int cut || cut > week ||
            r.projectRole is ProjectRecordRole.ExternalOrLegacy or ProjectRecordRole.AlbumExtraction ||
            r.album?.albumFormat == AlbumFormat.Compilation) return;
        if (h.lastNational < 0 || cut <= h.lastNational) return;
        if (week-h.lastNational >= ComebackWeeks ||
            h.weakRuns >= ComebackMisses && cut >= h.firstMiss)
            h.pendingReturn = First(h.pendingReturn,r.recordId);
    }

    internal static void Exit(SimulatedArtist a, RecordRuntimeData run, int week, int year) {
        var r = run.baseRecord;
        if (r.format != ReleaseFormat.Single || r.creativePlan == null || run.regionalBreakoutCount > 0 ||
            run.artistTop40Credited || run.peakPosition is >= 1 and <= 40 ||
            run.weeksSinceRelease < 4 || run.unitsPressed <= 0 || run.totalUnitsSold >= run.unitsPressed ||
            Math.Max(run.awareness,run.initialLaunchAwareness) < .15f) return;
        ActCollaborators.Miss(a,r);
        var h = Ensure(a,week,year);
        if (h.lastNational < 0 || r.creativePlan.sessionWeek is not int cut || cut <= h.lastNational ||
            !h.completed.Add(Key(r)) || h.hits.Contains(Key(r))) return;
        h.pendingMisses++;
        h.pendingMiss = First(h.pendingMiss,r.recordId);
    }

    internal static void Settle(IEnumerable<SimulatedArtist> artists, int week, int year) {
        foreach (var a in artists) {
            if (a == null || a.arc == null && a.evolution == null && a.totalReleases == 0 && a.top40Hits == 0) continue;
            Review(a,week,year);
        }
    }

    internal static void Review(SimulatedArtist a, int week, int year) {
        var h = Ensure(a,week,year);
        if (week <= h.reviewed) return;
        h.reviewed = week;
        var e = a.evolution;
        int era = e.CurrentEra?.eraIndex ?? 0;
        var previous = h.chapters.LastOrDefault();
        bool newEra = h.lastEra != era;
        if (newEra) {
            h.direction = null;
            h.directionCount = 0;
            h.lastEra = era;
        }
        ActIssue latest = null;
        if (h.pending.Count > 1) h.pending.Sort((x,y) => string.CompareOrdinal(x.record,y.record));
        foreach (var issue in h.pending) {
            if (!h.projects.Add(issue.project)) continue;
            latest = issue;
            h.lastIssue = week;
            h.directionCount = issue.direction == null ? 0 : h.direction == issue.direction ? h.directionCount+1 : 1;
            h.direction = issue.direction;
        }
        h.pending.Clear();
        bool longAbsence = h.lastNational >= 0 && week-h.lastNational >= ComebackWeeks;
        if (h.pendingHit != null) h.lastHit = week;
        if (h.onNational) {
            h.lastNational = week;
            h.weakRuns = 0;
            h.firstMiss = -1;
        } else if (h.pendingMisses > 0) {
            if (h.weakRuns == 0) h.firstMiss = week;
            h.weakRuns += h.pendingMisses;
        }
        h.onNational = false;

        bool local = false;
        if (week-h.sampledWeek >= 13) {
            bool paid = a.totalRoyaltyEarnings > h.lastRoyalties;
            h.paidPeriods = paid ? h.paidPeriods+1 : 0;
            h.lastRoyalties = a.totalRoyaltyEarnings;
            h.sampledWeek = week;
        }
        if (a.members != null && week%13 == 0)
            local = a.members.Any(m => m.isActive && LocalSceneRoomService.Realized(a.artistId,m.personId,year).StageHours >= 80);
        h.workedRooms |= local;
        bool established = h.DistinctHits >= 2 || a.careerState is CareerState.Established or CareerState.Star or CareerState.Superstar;
        bool idle = week-Math.Max(h.lastIssue,h.openingWeek) >= LegacyWeeks;
        Phase phase;
        string reason, source = latest?.record;
        if (h.pendingReturn != null) {
            phase = Phase.Comeback;
            reason = longAbsence ? "national return after two years" : "national return after five exposed misses";
            source = h.pendingReturn;
        } else if (h.pendingHit != null && h.DistinctHits == 1) {
            phase = Phase.Breakthrough; reason = "first Top 40"; source = h.pendingHit;
        } else if (idle && h.DistinctHits > 0 && (h.paidPeriods >= 3 || local)) {
            phase = Phase.Legacy; reason = "sustained catalogue or live work";
        } else if (!newEra && latest == null && h.pendingHit == null && h.weakRuns < 2 &&
            previous?.phase is Phase.Breakthrough or Phase.Comeback or Phase.Legacy or Phase.Conceptual) {
            phase = previous.phase; reason = previous.reason;
        } else if (h.direction.HasValue && (h.directionCount >= 2 && (latest != null || h.weakRuns < 2) || latest?.substantial == true)) {
            phase = h.direction.Value; reason = "released direction";
        } else if (h.weakRuns >= 2) {
            phase = Phase.Declining; reason = "repeated exposed misses"; source = h.pendingMiss;
        } else if (established) {
            phase = Phase.Consolidation; reason = "established career";
        } else if (previous == null && (h.DistinctHits > 0 || a.careerState == CareerState.Rising)) {
            phase = Phase.Breakthrough; reason = "prior breakthrough";
        } else if (h.openingProjects+h.projects.Count >= 3 || h.workedRooms || h.DistinctHits > 0 || previous?.phase is Phase.HitSeeking or Phase.Breakthrough) {
            phase = Phase.HitSeeking; reason = local ? "working rooms" : "seeking another hit";
        } else {
            phase = Phase.Formative; reason = "starting out";
        }
        e.phase = phase;
        if (newEra || previous?.phase != phase || h.pendingReturn != null) h.chapters.Add(new ActChapter {
            week = week, year = year, era = era, phase = phase, reason = reason, record = source ?? h.pendingHit });
        h.pendingMisses = 0;
        h.pendingMiss = h.pendingHit = h.pendingReturn = null;
        ReviewBreak(a,h,week);
    }

    internal static bool Resting(SimulatedArtist a) => Enabled && a?.arc?.reviewWeek >= 0;

    internal static void ReviewBreak(SimulatedArtist a, ActCareerHistory h, int week) {
        if (a.isPlayerOwned || !a.isActive || GenreSupplyService.IsTerminalCareerState(a.careerState)) return;
        if (h.reviewWeek >= 0 && week < h.reviewWeek) return;
        if (h.reviewWeek < 0 && (week%13 != 0 || h.resumed >= 0 && week-h.resumed < 52 || h.projects.Count < 3)) return;
        var members = a.members.Where(m => m.isActive && m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly).ToArray();
        bool obligated = a.contractSinglesObligation > a.contractReleases || a.pendingDirectProject != null ||
            CompetitorManager.Instance?.ProgrammeState?.ItemsForArtist(a.artistId).Any(LabelReleaseProgramme.IsOpen) == true;
        bool funded = a.totalRoyaltyEarnings > h.openingRoyalties || members.Any(m => m.lastYearLiveIncome > 0 || m.wealth > 0);
        bool tired = members.Any(m => m.fatigue >= 2 && (m.isLeadVocalist || m.isPrimaryWriter || m.isBandLeader));
        if (h.reviewWeek >= 0) {
            if (members.Length == 0 || tired && funded && !obligated && week-h.pauseStart < 13) {
                h.reviewWeek = week+4;
                return;
            }
            h.reviewWeek = -1;
            h.resumed = week;
        } else if (tired && funded && !obligated) {
            h.pauseStart = week;
            h.reviewWeek = week+8;
            h.pauseReason = "studio rest after road fatigue";
        }
    }
}
