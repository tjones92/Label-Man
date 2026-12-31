using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Small shared live snapshot. Only the performance owner creates it at resolution.
/// Keyed variation describes this event; it does not change work, fees, growth or recruitment.</summary>
public static class ScenePerformanceService {
    /// <summary>The act's own share of the playing when the room's players back it (RegionalSceneDirective.md §5): a quarter behind
    /// a singer, half when nobody in the act sings lead, because then the act's playing is the front line. Judgement.</summary>
    public const float OwnShareSinging = .25f, OwnSharePlaying = .5f;
    /// <summary>What a booker expects of a room's players before knowing who is free. Below the measured .79 skill of the
    /// players hired, for one rehearsal together.</summary>
    public const float TypicalHouseBand = .70f;
    private static float Played(Musician m) => m.axesVersion > 0 ? m.instrumentalSkill : m.technicalSkill;
    private static float Sung(Musician m) => m.axesVersion > 0 ? (m.vocalPower + m.vocalControl) / 2 : m.technicalSkill;
    private static float WithHouseBand(float own, float backers, bool sings) {
        float share = sings ? OwnShareSinging : OwnSharePlaying;
        return share * own + (1 - share) * backers;
    }
    /// <summary>The voice, playing and songs a booker expects from this act in this room, before the night's luck: the mean the
    /// player's Ear grades (PlayerDesk.GradeSetMusic). The set isn't chosen yet, so songs are the act's own writing or ordinary
    /// covers, whichever is better.</summary>
    public static float ExpectedSound(SimulatedArtist act, bool houseBand) {
        float voice = 0, playing = 0; int voices = 0, people = 0;
        foreach (var m in act.members) {
            if (!m.isActive || m.lifeState != MemberLifeState.Active) continue;
            people++; playing += Played(m);
            if (m.isLeadVocalist) { voices++; voice += Sung(m); }
        }
        playing = people == 0 ? act.musicianship : playing / people;
        if (houseBand) playing = WithHouseBand(playing, TypicalHouseBand, voices > 0);
        float songs = Math.Max(act.songwritingAbility, .5f);
        return voices > 0 ? (voice / voices + playing + songs) / 3 : (playing + songs) / 2;
    }
    public static string EventId(SceneBill bill, SceneAppearance slot) => $"performance-v1|{bill.Id}|{slot.ArtistId}|{slot.StartHour}";
    public static ScenePerformanceSnapshot Resolve(SceneBill bill, SceneAppearance slot, SimulatedArtist artist) {
        string id = EventId(bill, slot);
        ulong seed = LocalSceneIdentityService.KeyedSeed;
        ulong idPrefix = LocalSceneIdentityService.AppendAssignment(
            LocalSceneIdentityService.AppendAssignment(LocalSceneIdentityService.BeginAssignment(seed), id.AsSpan()),
            "|".AsSpan());
        float Sample(string axis, float basis) => Math.Clamp(basis + (float)(LocalSceneIdentityService.FinishAssignment(
            LocalSceneIdentityService.AppendAssignment(idPrefix, axis.AsSpan())) * 2 - 1) * .12f, 0, 1);

        var members = artist.members;
        var personIds = slot.PersonIds;
        int peopleCount = 0, voiceCount = 0;
        double execSum = 0d, handSum = 0d, voiceHandSum = 0d, stagePenSum = 0d;
        double tiredSum = 0d, hoarseSum = 0d, voiceSkillSum = 0d, stagePresSum = 0d;
        bool checkWork = BandLife.MusicianWork && artist.isPlayerOwned;
        bool checkRehearsal = checkWork && BandLife.RehearsalRoom;
        for (int i = 0; i < members.Count; i++) {
            var m = members[i];
            if (!personIds.Contains(m.personId)) continue;
            peopleCount++;
            execSum += Played(m);
            stagePresSum += m.stagePresence;
            if (checkWork) {
                float hand = MusicianWorkService.HandPenalty(m);
                handSum += hand;
                stagePenSum += MusicianWorkService.StagePenalty(m);
                if (checkRehearsal) {
                    tiredSum += RehearsalRoomRules.TiredPenalty(m);
                    if (m.isLeadVocalist) hoarseSum += RehearsalRoomRules.HoarsePenalty(m);
                }
                if (m.isLeadVocalist) voiceHandSum += hand;
            }
            if (m.isLeadVocalist) {
                voiceCount++;
                voiceSkillSum += Sung(m);
            }
        }
        float execution = peopleCount == 0 ? artist.musicianship : (float)(execSum / peopleCount);
        // LiveTouringDirective §3.3/§3.4 (the player's acts): tonight's shape, not what they know. All zero otherwise.
        float vocalRust = 0, stageRust = 0;
        if (checkWork && peopleCount > 0) {
            execution -= (float)(handSum / peopleCount);
            if (peopleCount > 1 && artist.playedTogether != null) execution += (MusicianWorkService.Tightness(artist) - .5f) * .10f;
            if (voiceCount > 0) vocalRust = (float)(voiceHandSum / voiceCount);
            stageRust = (float)(stagePenSum / peopleCount);
            if (checkRehearsal) {
                float tired = (float)(tiredSum / peopleCount);
                execution -= tired;
                stageRust += tired;
                if (voiceCount > 0) vocalRust += (float)(hoarseSum / voiceCount);
            }
        }
        // The people behind a singer are most of what the room hears played. Rust and tiredness stay in the act's own share.
        int backers = 0;
        double backing = 0d;
        if (LocalScenes.HouseBandHeard && slot.BackingPersonIds != null)
            foreach (string personId in slot.BackingPersonIds)
                if (ArtistManager.Instance?.GetMusician(personId) is { } player) { backers++; backing += Played(player); }
        if (backers > 0) execution = WithHouseBand(execution, (float)(backing / backers), voiceCount > 0);
        bool originals = false;
        int knownSongCount = 0;
        double knownSongCraftSum = 0d;
        var set = slot.Set;
        for (int i = 0; i < set.Count; i++) {
            var s = set[i];
            if (s.Original) originals = true;
            if (!string.IsNullOrEmpty(s.SongId)) {
                var song = CompositionCatalogService.GetSong(s.SongId);
                if (song != null) {
                    knownSongCount++;
                    knownSongCraftSum += song.GetCraftScore();
                }
            }
        }
        float material = originals ? artist.songwritingAbility : knownSongCount > 0 ? (float)(knownSongCraftSum / knownSongCount) : .5f;
        return new() {
            Id = id,
            Vocals = voiceCount == 0 ? null : Sample("vocals", (float)(voiceSkillSum / voiceCount) - vocalRust),
            Execution = Sample("execution", execution),
            Material = Sample("material", material),
            Communication = Sample("communication", peopleCount > 0 ? (float)(stagePresSum / peopleCount) - stageRust : artist.livePerformance),
            OriginalMaterial = originals,
            HouseBand = backers > 0 && voiceCount > 0
        };
    }
    /// <param name="room">The kind of room it was heard in. A room hides some things from every listener alike
    /// (SceneRoomCharacter.HearingIn); null for a rehearsal or demo sample.</param>
    public static ScenePerformanceSnapshot Interpret(ScenePerformanceSnapshot live, string labelId, float ability, float coverage, SceneRoomKind? room = null) {
        float listener = .08f + .20f * (1 - Math.Clamp(ability, 0, 1));
        return InterpretAt(live, labelId, listener, listener, coverage, room);
    }
    /// <summary>The same read with the listener's own error given directly: <paramref name="musicNoise"/> for voice,
    /// playing and material, <paramref name="stageNoise"/> for stage presence. The player's comes from the Ear and the
    /// Street (PlayerDesk.InstinctNoise). Partial coverage and the room's blind spots add to it as for anyone.</summary>
    public static ScenePerformanceSnapshot InterpretAt(ScenePerformanceSnapshot live, string labelId, float musicNoise, float stageNoise, float coverage, SceneRoomKind? room = null, string readKey = null, float vocalNoiseScale = 1) {
        float partial = .08f * (1 - coverage);
        float baseNoise = musicNoise + partial; stageNoise += partial;
        var hearing = room.HasValue ? SceneRoomCharacter.HearingIn(room.Value) : default;
        ulong seed = LocalSceneIdentityService.BeginAssignment(LocalSceneIdentityService.KeyedSeed);
        ulong biasPrefix = LocalSceneIdentityService.AppendAssignment(
            LocalSceneIdentityService.AppendAssignment(
                LocalSceneIdentityService.AppendAssignment(seed, "scout-bias-v1|".AsSpan()),
                labelId.AsSpan()), "|".AsSpan());
        ulong eventPrefix = LocalSceneIdentityService.AppendAssignment(
            LocalSceneIdentityService.AppendAssignment(
                LocalSceneIdentityService.AppendAssignment(
                    LocalSceneIdentityService.AppendAssignment(
                        LocalSceneIdentityService.AppendAssignment(seed, "scout-event-v1|".AsSpan()),
                        labelId.AsSpan()), "|".AsSpan()),
                (readKey ?? live.Id).AsSpan()), "|".AsSpan());
        float Read(string axis, float value) {
            float noise = (axis == "communication" ? stageNoise : axis == "vocals" ? musicNoise * vocalNoiseScale + partial : baseNoise) + axis switch { "vocals" => hearing.Vocals, "execution" => hearing.Execution,
                "material" => hearing.Material, _ => hearing.Communication };
            // Stable observer blind spot plus event-specific error. Reopening evidence never improves it.
            float bias = (float)(LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(biasPrefix, axis.AsSpan())) * 2 - 1);
            float error = (float)(LocalSceneIdentityService.FinishAssignment(LocalSceneIdentityService.AppendAssignment(eventPrefix, axis.AsSpan())) * 2 - 1);
            return Math.Clamp(value + noise * (.45f * bias + .55f * error), 0, 1);
        }
        return new() { Id = live.Id, Vocals = live.Vocals.HasValue ? Read("vocals", live.Vocals.Value) : null,
            Execution = Read("execution", live.Execution), Material = Read("material", live.Material), Communication = Read("communication", live.Communication), OriginalMaterial = live.OriginalMaterial, HouseBand = live.HouseBand };
    }
}
