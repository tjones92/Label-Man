using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Small shared live snapshot. Only the performance owner creates it at resolution.
/// Keyed variation describes this event; it does not change work, fees, growth or recruitment.</summary>
public static class ScenePerformanceService {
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
            execSum += m.axesVersion > 0 ? m.instrumentalSkill : m.technicalSkill;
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
                voiceSkillSum += m.axesVersion > 0 ? (m.vocalPower + m.vocalControl) / 2 : m.technicalSkill;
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
            OriginalMaterial = originals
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
            Execution = Read("execution", live.Execution), Material = Read("material", live.Material), Communication = Read("communication", live.Communication), OriginalMaterial = live.OriginalMaterial };
    }
}
