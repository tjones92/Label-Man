using System;
using System.Collections.Generic;
using System.Linq;

public partial class PlayerDesk {
    private ScoutingKnowledgeSaveData scoutingKnowledge = new();
    private readonly Dictionary<string, Prospect> scoutingNegotiations = new(StringComparer.Ordinal);
    public IReadOnlyList<ScoutingDossier> ScoutingDossiers => LocalSceneRoomService.Copy(scoutingKnowledge.Dossiers).AsReadOnly();
    public FoundingActMemory FoundingAct => LocalSceneRoomService.Copy(scoutingKnowledge.FoundingAct);
    private ScoutingKnowledgeSaveData CaptureScoutingKnowledge() {
        var saved = LocalSceneRoomService.Copy(scoutingKnowledge);
        saved.Negotiations = scoutingNegotiations.Values.Select(p => new ScoutingNegotiationState {
            ArtistId = p.Artist.artistId, BusinessDiscussionId = p.BusinessDiscussionId, Baseline = p.Baseline, HasBaseline = p.HasBaseline, Draft = p.Draft, Posture = p.Posture,
            CooldownUntil = p.CooldownUntil, Countered = p.PushoverCountered, Talk = DetachedTalk(p.Talk), Log = p.Talk?.log.ToList() ?? new() }).ToList();
        return saved;
    }
    private static ContractTalk DetachedTalk(ContractTalk t) {
        if (t == null) return null;
        var copy = new ContractTalk { ask = t.ask, posture = t.posture, weights = t.weights == null ? null : new(t.weights),
            reservation = t.reservation, patienceMax = t.patienceMax, patienceLeft = t.patienceLeft, roundsPlayed = t.roundsPlayed,
            stage = t.stage, objectionAxis = t.objectionAxis, lastOfferValue = t.lastOfferValue, lastOffer = t.lastOffer, draftOffer = t.draftOffer, sessionPromised = t.sessionPromised,
            promotionPromised = t.promotionPromised, distributionPromised = t.distributionPromised, outlookCredit = t.outlookCredit, outlookLift = t.outlookLift, capabilityGap = t.capabilityGap,
            capabilityObjection = t.capabilityObjection, outlookStated = t.outlookStated?.ToList() ?? new() };
        copy.log.AddRange(t.log); return copy;
    }
    private void RememberScoutingNegotiation(Prospect prospect) {
        if (HasScoutingEvidence(prospect.Artist.artistId)) scoutingNegotiations[prospect.Artist.artistId] = prospect;
    }
    private void RestoreScoutingKnowledge(ScoutingKnowledgeSaveData saved) {
        scoutingKnowledge = LocalSceneRoomService.Copy(saved) ?? new();
        // A missing first-signature history cannot be reconstructed from today's roster.
        // Leave legacy memories intact, but never nominate a later signing as their founder.
        if (Label != null && (scoutingKnowledge.FoundingAct != null || !scoutingKnowledge.FoundingHistoryStarted.HasValue))
            scoutingKnowledge.FoundingHistoryStarted = true;
        scoutingKnowledge.Dossiers ??= new();
        scoutingKnowledge.Approaches?.RemoveAll(a => a == null || string.IsNullOrEmpty(a.ArtistId) || !Enum.IsDefined(a.Status));
        scoutingNegotiations.Clear();
        foreach (var state in scoutingKnowledge.Negotiations ?? new()) {
            var artist = ArtistManager.Instance?.GetArtist(state.ArtistId);
            if (artist == null) continue;
            var p = new Prospect { Artist = artist, BusinessDiscussionId = state.BusinessDiscussionId, Baseline = state.Baseline, HasBaseline = state.HasBaseline,
                Draft = state.Draft, Posture = state.Posture, CooldownUntil = state.CooldownUntil, PushoverCountered = state.Countered };
            p.Talk = DetachedTalk(state.Talk); if (p.Talk != null) { p.Talk.prospect = p; p.Talk.log.Clear(); p.Talk.log.AddRange(state.Log ?? new()); }
            scoutingNegotiations[state.ArtistId] = p;
        }
        scoutingKnowledge.Negotiations.Clear();
        foreach (var entry in notebook) {
            if (scoutingKnowledge.Dossiers.Any(d => d.ArtistId == entry.Artist.artistId)) continue;
            var dossier = Dossier(entry.Artist.artistId, entry.Artist.stageName);
            dossier.Priority = ScoutingPriority.Watch;
            dossier.Observations.Add(new() { Id = $"legacy|{Label.labelId}|{entry.Artist.artistId}", LabelId = Label.labelId,
                ArtistId = entry.Artist.artistId, ArtistName = entry.Artist.stageName, Kind = ScoutingEvidenceKind.LegacyImpression,
                AcquiredDay = LocalSceneRoomService.Day(entry.LastSeen), Channel = "old notebook", Credibility = "provenance unknown",
                Claim = "An earlier notebook impression survives. Its source and listening coverage were not recorded; it is not an independent performance sample." });
        }
    }
    private ScoutingDossier Dossier(string artistId, string name) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        if (dossier != null) return dossier;
        dossier = new() { ArtistId = artistId, ArtistName = name }; scoutingKnowledge.Dossiers.Add(dossier); return dossier;
    }
    public bool HasScoutingEvidence(string artistId) => scoutingKnowledge.Dossiers.Any(d => d.ArtistId == artistId &&
        d.Observations.Any(o => o.Kind == ScoutingEvidenceKind.Performance));
    /// <summary>The player kept this act's card: worth another listen.</summary>
    public bool IsKeeper(string artistId) => scoutingKnowledge.Dossiers.Any(d => d.ArtistId == artistId && d.Priority is ScoutingPriority.Watch or ScoutingPriority.Pursue);
    public bool SetScoutingPriority(string artistId, ScoutingPriority priority) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        if (dossier == null || !Enum.IsDefined(priority)) return false;
        dossier.Priority = priority;
        if (priority == ScoutingPriority.Archived) notebook.RemoveAll(n => n.Artist?.artistId == artistId);
        Changed?.Invoke(); return true;
    }
    public bool OpenScoutingDossier(string artistId, out string message) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        var artist = ArtistManager.Instance?.GetArtist(artistId);
        if (dossier == null || artist == null) { message = "The historical notes remain, but this act is no longer available on the pad."; return false; }
        var last = dossier.Observations.LastOrDefault(o => o.Kind == ScoutingEvidenceKind.Performance);
        if (last == null) { message = "Only a legacy impression is recorded. Hear an announced set for fresh evidence."; return false; }
        var room = SceneRoomCatalog.Get(last.RoomId);
        var existing = scoutingNegotiations.GetValueOrDefault(artistId) ?? slate.FirstOrDefault(p => p.Artist?.artistId == artistId);
        // Keep the actual negotiation alive when reopening, never redraw its asks or cooldown.
        var prospect = existing ?? new Prospect { Artist = artist, Venue = room?.Category ?? ScoutingVenue.ClubsAndRoadhouses,
            CityId = room?.PlaceId, SceneRoomId = last.RoomId, SceneBillId = last.BillId,
            AskingAdvance = VenueAdvanceAsk(artist, room?.Category ?? ScoutingVenue.ClubsAndRoadhouses, AskScaleFor(room?.PlaceId)),
            Note = "Notebook evidence; reopening is not another listening." };
        prospect.SceneRoomId = last.RoomId; prospect.SceneBillId = last.BillId;
        prospect.CityId = room?.PlaceId; prospect.Venue = room?.Category ?? prospect.Venue;
        prospect.AskingAdvance = prospect.HasBaseline ? prospect.Baseline.Advance : VenueAdvanceAsk(artist, prospect.Venue, AskScaleFor(prospect.CityId));
        if (prospect.LiveSet.Count == 0 && last.Coverage >= .9) {
            prospect.LiveSet.AddRange(RepertoireFromSet(last, artist));
            prospect.HeardCount = prospect.LiveSet.Count;
        }
        if (!slate.Contains(prospect)) slate.Add(prospect);
        SlateDate = LocalSceneRoomService.Date(last.OccurredDay ?? last.AcquiredDay);
        message = $"{dossier.ArtistName}'s notes are open.";
        Changed?.Invoke(); return true;
    }

    private static List<RepertoireItem> RepertoireFromSet(ScoutingObservation observation, SimulatedArtist artist) {
        int year = LocalSceneRoomService.Date(observation.OccurredDay ?? observation.AcquiredDay).year;
        var set = observation.Set.Select(s => new RepertoireItem { Title = s.Title, SongId = s.SongId, Genre = s.Genre,
            IsOriginal = s.Original, ContentContext = s.ContentContext, SourceTag = LocalSceneRoomService.SetSongTag(s, year) }).ToList();
        AttachBookSongs(set, artist, null);
        return set;
    }

    // A partial listen leaves the scout's heard list empty. The signed act can bring the songs it played on that bill.
    private List<RepertoireItem> RepertoireFromScouting(SimulatedArtist artist) {
        var performance = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artist.artistId)?.Observations
            .LastOrDefault(o => o.Kind == ScoutingEvidenceKind.Performance && o.Set is { Count: > 0 });
        return performance == null ? new() : RepertoireFromSet(performance, artist);
    }

    private void RestoreMissingSignedRepertoire() {
        foreach (var artist in Roster) {
            if (RepertoireFor(artist.artistId).Count > 0) continue;
            var set = RepertoireFromScouting(artist);
            if (set.Count > 0) repertoire[artist.artistId] = set;
        }
    }
    private static string AxisDescription(float value) => value >= .72f ? "assured in this set" : value >= .48f ? "held together, with questions" : "uneven in this set";
    /// <summary>What to do next about a weak or middling read; nothing for a strong one. The read itself is worded by
    /// ScoutingImpressionPhrases from what the set showed.</summary>
    private static string PerformanceAdvice(float value, ScoutingQuestion axis) => value >= .72f ? "" : axis switch {
        ScoutingQuestion.Vocals => value >= .48f ? "" : " Another listen would help you judge the voice.",
        ScoutingQuestion.Ensemble => value >= .48f ? "" : " Hear them again to judge how well they work together.",
        ScoutingQuestion.Material => value >= .48f ? "" : " Hear more of their material before deciding.",
        _ => value >= .48f ? "" : " Another room may give you a clearer impression."
    };
    /// <summary>The playing and singing reads for a rehearsal or demo sample, worded from the people named for it.</summary>
    private static string SampleReads(ScoutingObservation sample, ScenePerformanceSnapshot impression, string artistId) {
        var reads = ScoutingImpressionPhrases.Describe(ImpressionFactsFor(sample, ArtistManager.Instance?.GetArtist(artistId)));
        string Of(string axis) => Phrase.Capitalize(reads.First(a => a.Axis == axis).Read) + ".";
        return "Playing: " + Of("Playing") + " " + (impression.Vocals.HasValue ? "Singing: " + Of("Vocals") : "No lead singing was heard.");
    }
    public IReadOnlyList<string> ScoutingPlayerNotes(string artistId) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        var last = dossier == null ? null : ScoutingComparison.Performances(dossier).LastOrDefault();
        var read = last?.Interpretation;
        var impressions = read == null ? Array.Empty<AxisImpression>() : ScoutingImpressionPhrases.Describe(ImpressionFactsFor(last, ArtistManager.Instance?.GetArtist(artistId)));
        var sessions = new Queue<ScoutingObservation>((dossier?.Observations ?? new()).Where(o => o.Kind is ScoutingEvidenceKind.DemoSample or ScoutingEvidenceKind.RehearsalSample).TakeLast(2));
        var since = SinceLastHeard(dossier);
        return ScoutingSummary(artistId, false).Select(line => {
            string Limit(ScoutingQuestion axis) {
                // Only where the grid shows a room note too (a solo act has no band drive for a small room to hide).
                string gridAxis = axis switch { ScoutingQuestion.Vocals => "Vocals", ScoutingQuestion.Material => "Material", ScoutingQuestion.Stage => "Stage presence", _ => "Playing" };
                if (impressions.FirstOrDefault(a => a.Axis == gridAxis).RoomNote == null) return "";
                var kind = SceneRoomCatalog.Get(last?.RoomId)?.Kind;
                return kind.HasValue && SceneRoomCharacter.Masks(kind.Value, axis) is { } mask ? " Keep in mind: " + mask + "." : "";
            }
            if (line.StartsWith("Heard ") && last != null) {
                var samples = ScoutingComparison.Performances(dossier);
                int dates = samples.Select(o => o.OccurredDay).Distinct().Count();
                return $"Listening history: {samples.Length} {(samples.Length == 1 ? "set" : "sets")} across {dates} {(dates == 1 ? "date" : "dates")}. Last heard at {last.RoomName ?? SceneRoomCatalog.Get(last.RoomId)?.Name}, {LocalSceneRoomService.Date(last.OccurredDay.Value).ToHeadlineString()}. " +
                    (last.Coverage >= .9f ? "You heard the full set." : "You missed part of this set.");
            }
            if (read != null) {
                // The same observed reads the impression grid shows, as sentences, plus what to do about a weak one.
                string Axis(string name) => Phrase.Capitalize(impressions.First(a => a.Axis == name).Read) + ".";
                if (line.StartsWith("Vocals:")) return "Vocals: " + (read.Vocals.HasValue ? Axis("Vocals") + PerformanceAdvice(read.Vocals.Value, ScoutingQuestion.Vocals) + Limit(ScoutingQuestion.Vocals) : "This was an instrumental set; you haven't heard their singing.");
                if (line.StartsWith("Ensemble / execution:")) return "Ensemble: " + Axis("Playing") + (read.HouseBand ? " Those players belong to the room, so ask who would play on a record." : PerformanceAdvice(read.Execution, ScoutingQuestion.Ensemble)) + Limit(ScoutingQuestion.Ensemble);
                if (line.StartsWith("Material:")) return "Material: " + Axis("Material") + PerformanceAdvice(read.Material, ScoutingQuestion.Material) + Limit(ScoutingQuestion.Material) +
                    (read.OriginalMaterial ? last.Coverage >= .9 ? " You heard an unrecorded original; hearing more of their own songs would help." : " An original was on the bill, but you missed part of the set." : " You heard familiar songs, so their own writing is still a question.");
                if (line.StartsWith("Stage communication:")) return "Stage presence: " + Axis("Stage presence") + PerformanceAdvice(read.Communication, ScoutingQuestion.Stage) + Limit(ScoutingQuestion.Stage);
            }
            if (line.StartsWith("Consistency:")) return PlayerConsistency(dossier);
            if (line.StartsWith("Follow-up:")) return ScoutingPlayerQuestionRead(dossier);
            if ((line.StartsWith("DemoSample:") || line.StartsWith("RehearsalSample:")) && sessions.Count > 0) {
                var sample = sessions.Dequeue();
                return (sample.Kind == ScoutingEvidenceKind.DemoSample ? "Demo: " : "Rehearsal: ") +
                    LocalSceneRoomService.Date(sample.OccurredDay ?? sample.AcquiredDay).ToHeadlineString() + ". " +
                    (sample.Interpretation is { } impression ? SampleReads(sample, impression, artistId) : "You kept a note of the visit, but no musical impression.") +
                    " This was one agreed song with the players named for the visit.";
            }
            if (line.StartsWith("Audience:")) return "Audience: " + ScoutingAudience.RoomImpression(dossier).First();
            if (line.StartsWith("Recording readiness:")) return "Recording: You haven't heard them on a recording yet. A demo could help you judge how they come across in the studio.";
            if (line.StartsWith("What they want: no")) return "What they want: You haven't asked what they want from a record deal yet.";
            if (line.StartsWith("Competition: no")) return "Competition: You haven't heard of another signing. Ask the act where things stand.";
            if (line.StartsWith("Lineup changed")) return "Lineup: The people in the act have changed or moved on. These notes describe the players you heard then.";
            return line;
        }).Concat(since == null ? Array.Empty<string>() : new[] { since }).ToArray();
    }
    public static string ScoutingPlayerQuestionRead(ScoutingDossier dossier) => dossier.Question == ScoutingQuestion.None ? null : PlayerConsistency(dossier, dossier.Question, "Follow-up: ");
    private static string PlayerConsistency(ScoutingDossier dossier, ScoutingQuestion question = ScoutingQuestion.Ensemble, string prefix = "Consistency: ") {
        float? Axis(ScoutingObservation o) => question switch {
            ScoutingQuestion.Vocals => o.Interpretation?.Vocals, ScoutingQuestion.Material => o.Interpretation?.Material,
            ScoutingQuestion.Stage => o.Interpretation?.Communication, _ => o.Interpretation?.Execution
        };
        string subject = question switch { ScoutingQuestion.Vocals => "singing", ScoutingQuestion.Material => "material", ScoutingQuestion.Stage => "stage presence", _ => "playing" };
        var samples = ScoutingComparison.Performances(dossier);
        if (samples.Length == 0) return prefix + "Hear a set first, then come back on another date to compare.";
        if (samples.Select(o => o.OccurredDay).Distinct().Count() < 2)
            return prefix + "You've heard them on one date. Come back another day to see whether this was a typical performance.";
        var last = samples.Last();
        var usable = samples.Where(o => o.OccurredDay < last.OccurredDay).GroupBy(o => o.OccurredDay).Select(g => g.Last())
            .Where(o => o.Coverage >= .9f && Axis(o).HasValue).ToArray();
        var earlier = usable.LastOrDefault(o => ScoutingComparison.SameContext(o, last)) ?? usable.LastOrDefault();
        if (last.Coverage < .9f || (earlier == null && samples.Where(o => o.OccurredDay < last.OccurredDay).All(o => o.Coverage < .9f)))
            return prefix + "You missed part of a set on one of your visits. Hear a full set on another date for a fair comparison.";
        if (earlier == null || !Axis(last).HasValue) return prefix + "You don't have a clear impression of their " + subject + " on both dates yet. Listen for it next time.";
        float difference = Axis(last).Value - Axis(earlier).Value;
        string impression = Math.Abs(difference) <= .2f ? $"The {subject} left a similar impression on both visits." : difference > 0 ? $"The {subject} made a stronger impression on your later visit." : $"The {subject} made a weaker impression on your later visit.";
        return prefix + impression + " " +
            (!ScoutingComparison.SameContext(earlier, last)
                ? "The room, players or songs changed too, so hear them again before deciding how dependable they are." : "Two visits give you a starting impression; more nights will tell you how dependable they are.");
    }
    /// <summary>The four impression lines for the last set heard (Vocals, Playing, Material, Stage presence). Read is the
    /// impression plus one observed detail; RoomNote is the room's blind spot on that axis in a few words, Limitation
    /// its long form for the tooltip. Wording comes from ScoutingImpressionPhrases and only names what this set showed.</summary>
    public IReadOnlyList<(string Axis, string Read, string RoomNote, string Limitation)> ScoutingListeningAxes(string artistId) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        var last = dossier == null ? null : ScoutingComparison.Performances(dossier).LastOrDefault();
        if (last?.Interpretation == null) return Array.Empty<(string, string, string, string)>();
        var kind = SceneRoomCatalog.Get(last.RoomId)?.Kind;
        var facts = ImpressionFactsFor(last, ArtistManager.Instance?.GetArtist(artistId));
        return ScoutingImpressionPhrases.Describe(facts).Select(a => (a.Axis, a.Read, a.RoomNote,
            kind.HasValue && a.RoomNote != null ? SceneRoomCharacter.Masks(kind.Value, AxisQuestion(a.Axis)) : null)).ToArray();
    }
    /// <summary>The one line on an act's card: the best and worst of the last set heard, in a scout's shorthand. Null before a set.</summary>
    public string ScoutingCardLine(string artistId) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        var last = dossier == null ? null : ScoutingComparison.Performances(dossier).LastOrDefault();
        return last?.Interpretation == null ? null : ScoutingImpressionPhrases.CardLine(ImpressionFactsFor(last, ArtistManager.Instance?.GetArtist(artistId)));
    }
    public bool HasFoundingAct => scoutingKnowledge.FoundingAct != null;
    private static ScoutingQuestion AxisQuestion(string axis) => axis switch {
        "Vocals" => ScoutingQuestion.Vocals, "Material" => ScoutingQuestion.Material, "Stage presence" => ScoutingQuestion.Stage, _ => ScoutingQuestion.Ensemble
    };
    /// <summary>What one heard set established, for the impression wording: the reads, the people who were on stage
    /// (by their recorded roles), the scheduled set, the room and the audience. Nothing inferred.</summary>
    internal static ImpressionFacts ImpressionFactsFor(ScoutingObservation last, SimulatedArtist act) {
        var read = last.Interpretation;
        var onStage = act?.members.Where(m => last.PersonIds.Contains(m.personId)).ToList() ?? new List<Musician>();
        var leads = onStage.Where(m => m.isLeadVocalist).ToList();
        int guitars = onStage.Count(m => m.primaryRole is MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar);
        var parts = new List<string>();
        foreach (var m in onStage) {
            string part = m.primaryRole is MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar ? (guitars > 1 ? Phrase.Number(guitars) + " guitars" : "guitar")
                : InstrumentWord(m.primaryRole);
            if (part != null && !parts.Contains(part)) parts.Add(part);
        }
        var set = last.Set ?? new List<SceneSetSong>();
        bool solo = act != null && (BandLifeService.ConstitutionOf(act) == LineupConstitution.Solo || onStage.Count == 1);
        var room = SceneRoomCatalog.Get(last.RoomId)?.Kind;
        return new ImpressionFacts {
            Key = (act?.artistId ?? last.ArtistId) + "|" + (last.Id ?? last.EventId),
            Vocals = read.Vocals, Execution = read.Execution, Material = read.Material, Communication = read.Communication,
            Solo = solo, Players = onStage.Count, SittingIn = last.BackingPersonIds?.Count ?? 0, HouseBand = read.HouseBand,
            LeadSinger = leads.Count == 1 ? leads[0].firstName : null, LeadVoices = leads.Count,
            BackingVoices = onStage.Count(m => m.primaryRole == MusicianRole.BackingVocals),
            Instruments = parts, Drums = onStage.Any(m => m.primaryRole == MusicianRole.Drums),
            SoloInstrument = solo && onStage.Count == 1 ? InstrumentWord(onStage[0].primaryRole is MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar ? MusicianRole.LeadGuitar : onStage[0].primaryRole) : null,
            SetSongs = set.Count, Originals = set.Count(s => s.Original),
            OriginalTitle = set.FirstOrDefault(s => s.Original && !string.IsNullOrEmpty(s.Title))?.Title,
            CoverTitle = set.FirstOrDefault(s => !s.Original && !string.IsNullOrEmpty(s.Title))?.Title,
            SetGenres = set.Select(s => GenreNameFormatter.Format(s.Genre)).Distinct().ToList(),
            FullCoverage = last.Coverage >= .9f,
            Room = room switch {
                SceneRoomKind.Club => HeardRoom.Club, SceneRoomKind.ListeningRoom => HeardRoom.ListeningRoom, SceneRoomKind.Coffeehouse => HeardRoom.Coffeehouse,
                SceneRoomKind.CommunityHall => HeardRoom.CommunityHall, SceneRoomKind.Roadhouse => HeardRoom.Roadhouse, SceneRoomKind.TradeEvent => HeardRoom.TradeEvent,
                SceneRoomKind.TeenHop => HeardRoom.TeenHop,
                _ => HeardRoom.Unknown
            },
            Present = last.SetPresent, Arrivals = last.SetArrivals, Requests = last.SetRequests, Stayed = last.SetStayedShare
        };
    }
    private static string InstrumentWord(MusicianRole role) => role switch {
        MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar => "guitar", MusicianRole.Bass => "bass", MusicianRole.Drums => "drums",
        MusicianRole.Piano => "piano", MusicianRole.Organ => "organ", MusicianRole.Saxophone => "sax", MusicianRole.Trumpet => "trumpet",
        MusicianRole.Harmonica => "harmonica", MusicianRole.Violin => "violin", MusicianRole.Percussion => "percussion", _ => null
    };
    public IReadOnlyList<string> ScoutingSummary(string artistId, bool includeOtherLeads = true) {
        var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
        if (dossier == null) return new[] { "An earlier impression; no performance provenance recorded. Further listening can answer specific questions." };
        var samples = ScoutingComparison.Performances(dossier);
        var lines = new List<string>();
        if (samples.Length == 0) lines.Add("No dated performance evidence; source and coverage of earlier impressions remain unknown.");
        else {
            var last = samples.Last(); var read = last.Interpretation;
            string place = last.RoomName ?? SceneRoomCatalog.Get(last.RoomId)?.Name ?? last.RoomId;
            int nights = samples.Select(o => o.OccurredDay).Distinct().Count();
            lines.Add($"Heard {samples.Length} distinct {(samples.Length == 1 ? "set" : "sets")} on {nights} {(nights == 1 ? "date" : "dates")}. Last: {place}, {LocalSceneRoomService.Date(last.OccurredDay.Value).ToHeadlineString()}; {last.Coverage:P0} of the scheduled set.");
            if (read != null) {
                var kind = SceneRoomCatalog.Get(last.RoomId)?.Kind;
                string Room(ScoutingQuestion axis) => kind.HasValue && SceneRoomCharacter.Masks(kind.Value, axis) is { } masked ? " (" + masked + ")" : "";
                var reads = ScoutingImpressionPhrases.Describe(ImpressionFactsFor(last, ArtistManager.Instance?.GetArtist(artistId)));
                string Of(string axis) => reads.First(a => a.Axis == axis).Read;
                lines.Add(read.Vocals.HasValue ? "Vocals: " + Of("Vocals") + Room(ScoutingQuestion.Vocals) + "." : "Vocals: no lead-vocal evidence in this set.");
                lines.Add("Ensemble / execution: " + Of("Playing") + Room(ScoutingQuestion.Ensemble) + ".");
                lines.Add("Material: " + Of("Material") + Room(ScoutingQuestion.Material) + (read.OriginalMaterial ? (last.Coverage >= .9 ? "; heard an unrecorded original. More material could test this impression." : "; an original was scheduled, but partial coverage leaves what you heard uncertain.") : "; familiar material, no original writing demonstrated.") );
                lines.Add("Stage communication: " + Of("Stage presence") + Room(ScoutingQuestion.Stage) + ".");
            }
            if (ScoutingRoomGap(dossier, samples) is { } gap) lines.Add(gap);
            if (!dossier.Observations.Any(o => o.Kind == ScoutingEvidenceKind.DemoSample)) lines.Add("Recording readiness: no recording evidence acquired.");
            var current = ArtistManager.Instance?.GetArtist(artistId);
            var people = current?.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).Select(m => m.personId).OrderBy(id => id, StringComparer.Ordinal);
            if (people == null || !people.SequenceEqual(last.PersonIds.OrderBy(id => id, StringComparer.Ordinal)))
                lines.Add("Lineup changed or the act departed: affected assessments need new evidence. These notes describe the earlier people.");
            lines.Add(ScoutingComparison.Read(dossier, ScoutingQuestion.Ensemble, "Consistency: "));
        }
        foreach (var sample in dossier.Observations.Where(o => o.Kind is ScoutingEvidenceKind.DemoSample or ScoutingEvidenceKind.RehearsalSample).TakeLast(2))
            lines.Add($"{sample.Kind}: {sample.Conditions} {sample.Claim} This sample does not establish future potential; changed lineups need fresh evidence.");
        foreach (var claim in dossier.Observations.Where(o => o.Kind == ScoutingEvidenceKind.BookerClaim).TakeLast(2))
            lines.Add($"{claim.SourceName}, received {LocalSceneRoomService.Date(claim.AcquiredDay).ToHeadlineString()} (local source claim): {claim.Claim}");
        if (dossier.Question != ScoutingQuestion.None) {
            lines.Add("Listening question: " + ScoutingQuestionText(dossier.Question));
            if (dossier.Question != ScoutingQuestion.Ensemble || samples.Length == 0) lines.Add(ScoutingQuestionRead(dossier));
        }
        if (ScoutingListenerComparison(dossier) is { } comparison) lines.Add(comparison);
        if (ScoutingMeetingSummary(artistId) is { } meeting) lines.Add(meeting);
        lines.Add(ScoutingAudience.Summary(dossier));
        if (RegardSummary(artistId) is { } regard) lines.Add(regard);
        if (RapportSummary(artistId) is { } rapport) lines.Add(rapport);
        if (SignedWatchSummary(artistId) is { } watch) lines.Add(watch);
        if (DirectApproachSummary(artistId) is { } approach) lines.Add(approach);
        lines.AddRange(ScoutingBusinessStatements(artistId));
        lines.Add(ScoutingCompetitionSummary(artistId));
        if (includeOtherLeads) {
            if (ScoutingOtherKnownLeads(artistId) is { } alternatives) lines.Add(alternatives);
            lines.Add(NextScoutingOpportunity(artistId));
        }
        return lines;
    }
    /// <summary>A question every room so far has hidden: which kind of room would answer it. The pinned question
    /// first, then material, vocals, ensemble and stage. Null once some room has let you hear it.</summary>
    internal static string ScoutingRoomGap(ScoutingDossier dossier, ScoutingObservation[] samples) {
        var kinds = samples.Select(o => SceneRoomCatalog.Get(o.RoomId)?.Kind).Where(k => k.HasValue).Select(k => k.Value).Distinct().ToArray();
        if (kinds.Length == 0) return null;
        var order = new[] { dossier.Question, ScoutingQuestion.Material, ScoutingQuestion.Vocals, ScoutingQuestion.Ensemble, ScoutingQuestion.Stage };
        foreach (var axis in order.Where(q => q != ScoutingQuestion.None).Distinct()) {
            if (axis == ScoutingQuestion.Vocals && samples.All(o => o.Interpretation?.Vocals == null)) continue;
            if (!kinds.All(k => SceneRoomCharacter.Masks(k, axis) != null)) continue;
            string where = string.Join(" and ", kinds.Select(k => SceneRoomCharacter.KindName(k) + "s"));
            string better = SceneRoomCharacter.BetterRoomFor(axis);
            return $"Rooms so far: heard only in {where}. {char.ToUpperInvariant(better[0])}{better.Substring(1)} would answer the {ScoutingAxisName(axis)} question better.";
        }
        return null;
    }
    private static string ScoutingAxisName(ScoutingQuestion axis) => axis switch {
        ScoutingQuestion.Vocals => "vocal", ScoutingQuestion.Ensemble => "ensemble", ScoutingQuestion.Material => "material", _ => "stage"
    };
    public IReadOnlyList<string> ScoutingAudienceDetails(string artistId) =>
        ScoutingAudience.Details(scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId));
    public string NextScoutingOpportunity(string artistId) {
        if (!LocalScenes.Rooms) return "The room calendar is disabled; recorded evidence is retained.";
        if (!LocalScenes.ScoutingExperience || LocalScenes.ScoutingExperienceObserver)
            return "New scouting encounters are disabled; recorded evidence is retained.";
        var next = NextReachableScoutingSet(artistId);
        if (next == null && RoadWord(artistId) is { } road) return "Next: " + road;
        if (next == null) return "Next: no unheard local set is announced within your working hours. Check other bills or ask a booker for a listening tip. No known rival report means only that nothing has reached you.";
        return $"Next reachable set: {next.RoomName}, {LocalSceneRoomService.Date(next.Day).ToHeadlineString()}, " +
            $"{next.StartMinute / 60:00}:{next.StartMinute % 60:00}–{next.EndMinute / 60:00}:{next.EndMinute % 60:00}. " +
            $"{next.ListeningMinutes}min listening; ${next.Admission:0.00} admission at the current quote. While you wait the month's bills keep running and other labels keep making their moves; check the bill on arrival.";
    }
    public IReadOnlyList<string> ScoutingProvenance(string artistId) => scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId)?.Observations
        .Select(o => $"{o.Kind} · {o.SourceName ?? o.Channel} · {o.RoomName ?? SceneRoomCatalog.Get(o.RoomId)?.Name ?? ScenePlaceRegistry.Get(o.PlaceId)?.Name ?? "place unknown"} · occurred {(o.OccurredDay.HasValue ? LocalSceneRoomService.Date(o.OccurredDay.Value).ToHeadlineString() : o.OccurredWeek.HasValue ? "week beginning " + LocalSceneRoomService.Date(o.OccurredWeek.Value * 7).ToHeadlineString() : "unknown")}, acquired {LocalSceneRoomService.Date(o.AcquiredDay).ToHeadlineString()} at {(o.AcquiredMinute.HasValue ? $"{o.AcquiredMinute.Value / 60:00}:{o.AcquiredMinute.Value % 60:00}" : "unknown time")} · {o.Credibility} · {ProvenanceConditions(o)}" +
            (o.Kind == ScoutingEvidenceKind.BusinessStatement && o.BusinessStatementKind == ScoutingBusinessStatementKind.Counter && o.StatedTerms != null ? " · Counter terms: " + ScoutingTermsText(o.StatedTerms) : "") +
            (o.Kind == ScoutingEvidenceKind.ListenerOpinion ? $" · {o.Channel}" + (o.ConsultationFee > 0 ? $" · ${o.ConsultationFee:0.00} consultation paid" : "") : "") + (o.Kind is ScoutingEvidenceKind.Performance or ScoutingEvidenceKind.ListenerOpinion ? $" · listened {o.StartMinute / 60:00}:{o.StartMinute % 60:00}–{o.EndMinute / 60:00}:{o.EndMinute % 60:00} · {(o.Coverage >= .9 ? "the whole set (full coverage)" : $"{o.Coverage:P0} of the set (partial coverage)")} · " +
                (o.Coverage >= .9 ? "Heard material: " : "Announced material; individual titles heard are uncertain: ") + string.Join("; ", o.Set.Select(s => $"{s.Title} ({LocalSceneRoomService.SetSongTag(s, LocalSceneRoomService.Date(o.OccurredDay ?? o.AcquiredDay).year)})")) : "")).ToArray() ?? Array.Empty<string>();
    // Older saves stored a partial-coverage caveat on every set, even a whole one heard start to finish; the caveat
    // only reads true when part of the set was missed. (Playtest 2026-11-04: "partial coverage… 100% coverage".)
    private const string LegacyCoverageCaveat = " Repertoire is the scheduled set; partial coverage does not identify every song heard.";
    private static string ProvenanceConditions(ScoutingObservation o) {
        string text = o.Conditions ?? o.Claim;
        if (text != null && o.Coverage >= .9 && text.EndsWith(LegacyCoverageCaveat, StringComparison.Ordinal))
            text = text.Substring(0, text.Length - LegacyCoverageCaveat.Length) + ".";
        return text;
    }
    public bool AskScoutingBooker(string roomId, string artistId, bool bookingHistory, out string message) =>
        AskScoutingSource(roomId, artistId, bookingHistory ? ScoutingSourceQuestion.BookingHistory : ScoutingSourceQuestion.NextDate, null, out message);
    private void RememberFoundingAct(Prospect prospect, ContractTermSheet terms) {
        RememberFoundingAct(prospect.Artist, terms);
    }
    private void RememberFoundingAct(SimulatedArtist artist, ContractTermSheet terms) {
        if (scoutingKnowledge.FoundingAct != null || scoutingKnowledge.FoundingHistoryStarted != false) return;
        scoutingKnowledge.FoundingHistoryStarted = true;
        if (Label.CurrentRosterSize != 1) return;
        var last = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artist.artistId)?.Observations.LastOrDefault(o => o.Kind == ScoutingEvidenceKind.Performance);
        scoutingKnowledge.FoundingAct = new() { ArtistId = artist.artistId, ArtistName = artist.stageName,
            LabelId = Label.labelId, Day = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate), Terms = terms,
            Minute = TimeManager.Instance.CurrentHour * 60 + TimeManager.Instance.CurrentMinute,
            ObservationId = last?.Id, PersonIds = last?.PersonIds.ToList() ?? new(),
            Context = last == null ? "Listening provenance was not recorded." : $"Heard at {last.RoomName ?? SceneRoomCatalog.Get(last.RoomId)?.Name ?? "a room whose name was not recorded"}, {LocalSceneRoomService.Date(last.OccurredDay ?? last.AcquiredDay).ToHeadlineString()}; {last.Coverage:P0} of the scheduled set." };
    }
    public string FoundingActSummary() {
        var memory = scoutingKnowledge.FoundingAct;
        if (memory == null) return scoutingKnowledge.FoundingHistoryStarted == true
            ? "First name on the label: the first signature was not recorded in this history. Later deals will not replace it."
            : null;
        string time = memory.Minute.HasValue ? $" at {memory.Minute.Value / 60:00}:{memory.Minute.Value % 60:00}" : "";
        string treatment = FoundingTreatmentSummary(memory.ArtistId);
        return $"FIRST NAME ON THE LABEL: {memory.ArtistName}, {LocalSceneRoomService.Date(memory.Day).ToHeadlineString()}{time}. {memory.Context} " +
            "Original agreement: " + ScoutingTermsText(ScoutingStatedTerms.From(memory.Terms)) + (treatment.Length > 0 ? " " + treatment : "");
    }
}
