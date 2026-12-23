using System;
using System.Linq;

/// <summary>Small shared live snapshot. Only the performance owner creates it at resolution.
/// Keyed variation describes this event; it does not change work, fees, growth or recruitment.</summary>
public static class ScenePerformanceService {
    public static string EventId(SceneBill bill, SceneAppearance slot) => $"performance-v1|{bill.Id}|{slot.ArtistId}|{slot.StartHour}";
    public static ScenePerformanceSnapshot Resolve(SceneBill bill, SceneAppearance slot, SimulatedArtist artist) {
        var people = artist.members.Where(m => slot.PersonIds.Contains(m.personId)).ToArray();
        var voices = people.Where(m => m.isLeadVocalist).ToArray();
        string id = EventId(bill, slot);
        float Sample(string axis, float basis) => Math.Clamp(basis + (float)(LocalSceneIdentityService.AssignmentUnit(
            LocalSceneIdentityService.KeyedSeed, id + "|" + axis) * 2 - 1) * .12f, 0, 1);
        float execution = people.Length == 0 ? artist.musicianship : people.Average(m => m.axesVersion > 0 ? m.instrumentalSkill : m.technicalSkill);
        // LiveTouringDirective §3.3/§3.4 (the player's acts): tonight's shape, not what they know. All zero otherwise.
        float vocalRust = 0, stageRust = 0;
        if (BandLife.MusicianWork && artist.isPlayerOwned && people.Length > 0) {
            execution -= people.Average(MusicianWorkService.HandPenalty);
            if (people.Length > 1 && artist.playedTogether != null) execution += (MusicianWorkService.Tightness(artist) - .5f) * .10f;
            if (voices.Length > 0) vocalRust = voices.Average(MusicianWorkService.HandPenalty);
            stageRust = people.Average(MusicianWorkService.StagePenalty);
            if (BandLife.RehearsalRoom) {
                execution -= people.Average(RehearsalRoomRules.TiredPenalty);
                stageRust += people.Average(RehearsalRoomRules.TiredPenalty);
                if (voices.Length > 0) vocalRust += voices.Average(RehearsalRoomRules.HoarsePenalty);
            }
        }
        var knownSongs = slot.Set.Select(s => string.IsNullOrEmpty(s.SongId) ? null : CompositionCatalogService.GetSong(s.SongId)).Where(s => s != null).ToArray();
        bool originals = slot.Set.Any(s => s.Original);
        float material = originals ? artist.songwritingAbility : knownSongs.Length > 0 ? knownSongs.Average(s => s.GetCraftScore()) : .5f;
        return new() { Id = id, Vocals = voices.Length == 0 ? null : Sample("vocals", voices.Average(m => m.axesVersion > 0 ? (m.vocalPower + m.vocalControl) / 2 : m.technicalSkill) - vocalRust),
            Execution = Sample("execution", execution), Material = Sample("material", material),
            Communication = Sample("communication", people.Length > 0 ? people.Average(m => m.stagePresence) - stageRust : artist.livePerformance), OriginalMaterial = originals };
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
        float Read(string axis, float value) {
            float noise = (axis == "communication" ? stageNoise : axis == "vocals" ? musicNoise * vocalNoiseScale + partial : baseNoise) + axis switch { "vocals" => hearing.Vocals, "execution" => hearing.Execution,
                "material" => hearing.Material, _ => hearing.Communication };
            // Stable observer blind spot plus event-specific error. Reopening evidence never improves it.
            float bias = (float)(LocalSceneIdentityService.AssignmentUnit(LocalSceneIdentityService.KeyedSeed, $"scout-bias-v1|{labelId}|{axis}") * 2 - 1);
            float error = (float)(LocalSceneIdentityService.AssignmentUnit(LocalSceneIdentityService.KeyedSeed, $"scout-event-v1|{labelId}|{readKey ?? live.Id}|{axis}") * 2 - 1);
            return Math.Clamp(value + noise * (.45f * bias + .55f * error), 0, 1);
        }
        return new() { Id = live.Id, Vocals = live.Vocals.HasValue ? Read("vocals", live.Vocals.Value) : null,
            Execution = Read("execution", live.Execution), Material = Read("material", live.Material), Communication = Read("communication", live.Communication), OriginalMaterial = live.OriginalMaterial };
    }
}
