using System.Collections.Generic;
using Godot;

/// <summary>Discovery ladder for a DJ contact. Unknown DJs have no entry; the first entry starts at
/// HeardOf. Known/Trusted are reached by <see cref="RolodexEntry.MaybePromoteState"/> as rapport climbs;
/// the ladder only ever ratchets forward -- a later dip in rapport does not erase earned trust.</summary>
public enum DiscoveryState { HeardOf, Introduced, Known, Trusted }

/// <summary>Derived relationship tier for card display. Computed from rt.labelRapport at render time.
/// Burned overrides the rapport read entirely -- shown only when BOTH burn channels are gone; a
/// single-channel burn (see <see cref="RolodexEntry.payolaBurned"/>/<see cref="RolodexEntry.professionallyBurned"/>)
/// still shows the underlying tier plus a channel-specific warning, since it isn't the whole relationship.</summary>
public enum RapportTier { Stranger, Cold, Acquaintance, Friendly, Warm, Loyal, Burned }

/// <summary>
/// The player's read on one reporter DJ. A thin wrapper: all causal truth lives on <see cref="Deejay"/>
/// and <see cref="StationRuntime.labelRapport"/> — nothing here is duplicated from those. The card reads
/// them at render time through <see cref="RolodexEntry.ClassifyRapport"/>.
/// </summary>
public sealed class RolodexEntry {
    public string djId;          // → ChartManager.GetDeejay(djId)
    public string stationId;     // → ChartManager.GetRadioStation(stationId)
    public DiscoveryState state;
    public string displayName;   // synthesized at discovery (e.g. "Wolfman Larry Bell")
    public string portraitKey;   // archetype-based key for the portrait set (Phase 2: archetype monogram)
    public bool youOweThem;      // you owe them (Rolodex Phase 5: set when a personal pitch flops on them)
    public bool theyOweThem;     // they owe you (set when a pitched record actually delivers); spent by Ask a Favor

    // Channel-specific burn (Rolodex Phase 5): burned-for-payola is not burned-professionally.
    // Set by a payola bust (ProcessPayolaScandals) -- the cash channel specifically is too hot. Blocks
    // Payola only; Personal Pitch and the pure-business Ad-Buy still work if the DJ is still in the chair.
    public bool payolaBurned;
    // Set the first time you learn when this jock is actually at the station -- by reaching him, or by
    // being told he is not in. Until then the card cannot tell you what hours to try, which is the
    // whole reason the first cold call is worth something.
    public bool shiftKnown;
    // Set when a Personal Pitch's record-memory settles badly (ProcessRecordMemories) -- he trusted your
    // ear and got burned. Blocks Personal Pitch only; a straight cash Ad-Buy needs no trust, and Payola
    // is untouched by it.
    public bool professionallyBurned;

    // Directive §3.3: OfferToBringIt sets a soft appointment -- "he'll expect you" -- consumed by a
    // Wait for Him visit at this DJ's station stop for a bonus, and lost (a small rapport cost, applied
    // when it expires unfulfilled) if you never show. Empty recordId = no appointment standing.
    public string appointmentRecordId = "";
    public int appointmentExpiresWeek;

    // Record-memory (Rolodex Phase 5): a Personal Pitch stakes your word on a record. Settled some weeks
    // later against the record's ACTUAL sales since the pitch -- never invented, always the real settlement.
    public sealed class PendingRecordMemory {
        public string recordId;
        public string recordTitle;
        public int evalWeek;        // chart week the claim settles
        public long unitsAtPitch;   // RecordRuntimeData.totalUnitsSold baseline at the moment of the pitch
        public string motifId;      // optional exchange motif planted only when its lines actually landed (e.g. "town")
    }
    public List<PendingRecordMemory> pendingMemories = new();

    /// <summary>Persistent memory of records this DJ has passed on, so cold repitches require time or real new evidence
    /// (more sales, another station spinning it, or an in-person lobby visit) instead of re-rolling the same odds.</summary>
    public sealed class RecordPassMemory {
        public string recordId;
        public int week;
        public long unitsAtPass;
        public int stationsSpinningAtPass;
        public int passCount;
        public bool inPersonPass;
    }
    public List<RecordPassMemory> passedRecords = new();

    /// <summary>Stable speaking habit assigned at first contact (preserved across Boss Radio archetype conversions).</summary>
    public string deliveryId;
    /// <summary>Bounded exposure ring of recent dialogue line IDs spoken by this person.</summary>
    public List<string> recentLineIds = new();
    /// <summary>Bounded semantic history of recent resolved exchanges with this person.</summary>
    public List<CallEpisode> episodes = new();

    /// <summary>Typed record of one committed ask and outcome with this speaker.</summary>
    public sealed class CallEpisode {
        public string eventId;
        public int week;
        public string stationId;
        public string recordId;
        public bool isFlip;
        public int approachOrdinal;
        public int outcomeOrdinal;
        public int counterOrdinal;
        public bool bluffCaught;
        public long unitsDisclosed;
        public bool fallbackObjection;
        public string motifId;
        public bool settled;
        public long movedUnits;
        public long unitsAtPitch;
        public bool acknowledged;
    }

    public List<string> log = new();

    /// <summary>A call-back the player set after finding him off shift: "call back at 5 PM". Null = none standing.
    /// Costs nothing and holds nothing -- it is a note on the card that wakes a calendar skip and tells the player
    /// when the window opens.</summary>
    public string mailingRecordId;
    public GameDate? callbackDate;
    public int callbackHour;

    /// <summary>Records whose acetate has already been played to this man down the phone -- once each.</summary>
    public List<string> acetatesPlayed = new();

    /// <summary>Early-game §6.1: the label has introduced itself on a courtesy call. The introduction's small rapport gain
    /// happens once; a second introduction is just a repeated question.</summary>
    public bool labelIntroduced;
    /// <summary>Chart week of his last "what's moving" read, or 0. A newer read inside the refresh window has nothing new.</summary>
    public int movingReadWeek;

    /// <summary>Derive the relationship tier from the live rapport score. One source of truth.</summary>
    public static RapportTier ClassifyRapport(float rapport, DiscoveryState state) {
        if (rapport >= 0.6f) return RapportTier.Loyal;
        if (rapport >= 0.35f) return RapportTier.Warm;
        if (rapport >= 0.15f) return RapportTier.Friendly;
        if (rapport > 0f)     return RapportTier.Acquaintance;
        return state == DiscoveryState.HeardOf ? RapportTier.Stranger : RapportTier.Cold;
    }

    /// <summary>The tier the card actually shows. Fully "Burned Bridge" only when both channels are gone;
    /// a single-channel burn keeps showing the real rapport tier (the UI layers a channel warning on top).</summary>
    public static RapportTier EffectiveTier(RolodexEntry entry, float rapport) =>
        entry != null && entry.payolaBurned && entry.professionallyBurned
            ? RapportTier.Burned
            : ClassifyRapport(rapport, entry?.state ?? DiscoveryState.HeardOf);

    /// <summary>Ratchet the discovery state up as rapport earns it. Never downgrades -- trust already
    /// earned survives a later cold spell. Call after any action that raises rapport.</summary>
    public void MaybePromoteState(float rapport) {
        if (state == DiscoveryState.Trusted) return;
        DiscoveryState target =
            rapport >= 0.6f ? DiscoveryState.Trusted :
            rapport >= 0.35f ? DiscoveryState.Known :
            state;
        if (target > state) state = target;
    }

    public static string TierLabel(RapportTier tier) => tier switch {
        RapportTier.Stranger     => "Stranger",
        RapportTier.Cold         => "Cold",
        RapportTier.Acquaintance => "Acquaintance",
        RapportTier.Friendly     => "Friendly",
        RapportTier.Warm         => "Warm",
        RapportTier.Loyal        => "Loyal",
        RapportTier.Burned       => "Burned Bridge",
        _                        => "Unknown"
    };

    public static Color TierColor(RapportTier tier) => tier switch {
        RapportTier.Stranger     => new Color("8a8a8a"),
        RapportTier.Cold         => new Color("6b5a3a"),
        RapportTier.Acquaintance => new Color("8a7040"),
        RapportTier.Friendly     => new Color("4a7a4a"),
        RapportTier.Warm         => new Color("4a8a5a"),
        RapportTier.Loyal        => new Color("c8a000"),
        RapportTier.Burned       => new Color("8a2a2a"),
        _                        => new Color("8a8a8a")
    };

    /// <summary>One-line archetype character read — what the card shows at a glance.</summary>
    public static string ArchetypeBlurb(DJArchetype arch) => arch switch {
        DJArchetype.Personality => "Personality jock. Plays whatever stands out.",
        DJArchetype.Tastemaker  => "Serious tastemaker. Breaks acts before the sales do.",
        DJArchetype.Hustler     => "Hustle first. Cash opens doors.",
        DJArchetype.CompanyMan  => "Follows the sheet. Give the station a record that fits the format.",
        DJArchetype.Regional    => "Local loyalist. Knows the market better than you do.",
        _                        => "DJ."
    };
}

// ── Save / Load ──────────────────────────────────────────────────────────────────────────

/// <summary>Flat save record for one pending <see cref="RolodexEntry.PendingRecordMemory"/>.</summary>
public sealed class PendingRecordMemorySaveData {
    public string RecordId    { get; set; }
    public string RecordTitle { get; set; }
    public int    EvalWeek    { get; set; }
    public long   UnitsAtPitch{ get; set; }
    public string MotifId     { get; set; }

    public static PendingRecordMemorySaveData From(RolodexEntry.PendingRecordMemory m) => new() {
        RecordId = m.recordId, RecordTitle = m.recordTitle, EvalWeek = m.evalWeek, UnitsAtPitch = m.unitsAtPitch,
        MotifId = m.motifId
    };
    public RolodexEntry.PendingRecordMemory ToMemory() => new() {
        recordId = RecordId, recordTitle = RecordTitle, evalWeek = EvalWeek, unitsAtPitch = UnitsAtPitch,
        motifId = MotifId
    };
}

/// <summary>Flat save record for one <see cref="RolodexEntry.RecordPassMemory"/>.</summary>
public sealed class RecordPassMemorySaveData {
    public string RecordId { get; set; }
    public int Week { get; set; }
    public long UnitsAtPass { get; set; }
    public int StationsSpinningAtPass { get; set; }
    public int PassCount { get; set; }
    public bool InPersonPass { get; set; }

    public static RecordPassMemorySaveData From(RolodexEntry.RecordPassMemory m) => new() {
        RecordId = m.recordId, Week = m.week, UnitsAtPass = m.unitsAtPass,
        StationsSpinningAtPass = m.stationsSpinningAtPass, PassCount = m.passCount, InPersonPass = m.inPersonPass
    };
    public RolodexEntry.RecordPassMemory ToMemory() => new() {
        recordId = RecordId, week = Week, unitsAtPass = UnitsAtPass,
        stationsSpinningAtPass = StationsSpinningAtPass, passCount = PassCount, inPersonPass = InPersonPass
    };
}

/// <summary>Flat save record for one <see cref="RolodexEntry.CallEpisode"/>.</summary>
public sealed class CallEpisodeSaveData {
    public string EventId { get; set; }
    public int Week { get; set; }
    public string StationId { get; set; }
    public string RecordId { get; set; }
    public bool IsFlip { get; set; }
    public int ApproachOrdinal { get; set; }
    public int OutcomeOrdinal { get; set; }
    public int CounterOrdinal { get; set; }
    public bool BluffCaught { get; set; }
    public long UnitsDisclosed { get; set; }
    public bool FallbackObjection { get; set; }
    public string MotifId { get; set; }
    public bool Settled { get; set; }
    public long MovedUnits { get; set; }
    public long UnitsAtPitch { get; set; }
    public bool Acknowledged { get; set; }

    public static CallEpisodeSaveData From(RolodexEntry.CallEpisode e) => new() {
        EventId = e.eventId, Week = e.week, StationId = e.stationId, RecordId = e.recordId,
        IsFlip = e.isFlip, ApproachOrdinal = e.approachOrdinal, OutcomeOrdinal = e.outcomeOrdinal,
        CounterOrdinal = e.counterOrdinal, BluffCaught = e.bluffCaught, UnitsDisclosed = e.unitsDisclosed,
        FallbackObjection = e.fallbackObjection, MotifId = e.motifId, Settled = e.settled,
        MovedUnits = e.movedUnits, UnitsAtPitch = e.unitsAtPitch, Acknowledged = e.acknowledged
    };
    public RolodexEntry.CallEpisode ToEpisode() => new() {
        eventId = EventId, week = Week, stationId = StationId, recordId = RecordId,
        isFlip = IsFlip, approachOrdinal = ApproachOrdinal, outcomeOrdinal = OutcomeOrdinal,
        counterOrdinal = CounterOrdinal, bluffCaught = BluffCaught, unitsDisclosed = UnitsDisclosed,
        fallbackObjection = FallbackObjection, motifId = MotifId, settled = Settled,
        movedUnits = MovedUnits, unitsAtPitch = UnitsAtPitch, acknowledged = Acknowledged
    };
}

/// <summary>Flat save record for one <see cref="RolodexEntry"/>.</summary>
public sealed class RolodexEntrySaveData {
    public string DjId          { get; set; }
    public string StationId     { get; set; }
    public int    StateOrdinal  { get; set; }
    public string DisplayName   { get; set; }
    public string PortraitKey   { get; set; }
    public bool   YouOweThem    { get; set; }
    public bool   TheyOweThem   { get; set; }
    public bool   PayolaBurned  { get; set; }
    public bool   ShiftKnown    { get; set; }
    public bool   ProfessionallyBurned { get; set; }
    public string AppointmentRecordId  { get; set; } = "";
    public int    AppointmentExpiresWeek { get; set; }
    public List<PendingRecordMemorySaveData> PendingMemories { get; set; } = new();
    public List<RecordPassMemorySaveData> PassedRecords { get; set; } = new();
    public List<string> Log     { get; set; } = new();
    public List<string> AcetatesPlayed { get; set; } = new();
    public string MailingRecordId { get; set; }
    public int CallbackYear { get; set; }   // 0 = no call-back standing
    public int CallbackMonth { get; set; }
    public int CallbackDay { get; set; }
    public int CallbackHour { get; set; }
    public bool LabelIntroduced { get; set; }
    public int MovingReadWeek { get; set; }
    public string DeliveryId { get; set; }
    public List<string> RecentLineIds { get; set; } = new();
    public List<CallEpisodeSaveData> Episodes { get; set; } = new();

    public static RolodexEntrySaveData From(RolodexEntry e) => new() {
        DjId = e.djId, StationId = e.stationId, StateOrdinal = (int)e.state,
        DisplayName = e.displayName, PortraitKey = e.portraitKey,
        YouOweThem = e.youOweThem, TheyOweThem = e.theyOweThem,
        PayolaBurned = e.payolaBurned, ProfessionallyBurned = e.professionallyBurned,
        ShiftKnown = e.shiftKnown,
        AppointmentRecordId = e.appointmentRecordId, AppointmentExpiresWeek = e.appointmentExpiresWeek,
        PendingMemories = e.pendingMemories.ConvertAll(PendingRecordMemorySaveData.From),
        PassedRecords = e.passedRecords.ConvertAll(RecordPassMemorySaveData.From),
        Log = new List<string>(e.log),
        AcetatesPlayed = new List<string>(e.acetatesPlayed),
        MailingRecordId = e.mailingRecordId,
        CallbackYear = e.callbackDate?.year ?? 0, CallbackMonth = e.callbackDate?.month ?? 0,
        CallbackDay = e.callbackDate?.day ?? 0, CallbackHour = e.callbackHour,
        LabelIntroduced = e.labelIntroduced, MovingReadWeek = e.movingReadWeek,
        DeliveryId = e.deliveryId,
        RecentLineIds = new List<string>(e.recentLineIds ?? new()),
        Episodes = (e.episodes ?? new()).ConvertAll(CallEpisodeSaveData.From)
    };

    public RolodexEntry ToEntry() => new() {
        djId = DjId, stationId = StationId,
        state = (DiscoveryState)System.Math.Clamp(StateOrdinal, 0, 3),
        displayName = DisplayName ?? "Unknown DJ", portraitKey = PortraitKey ?? "CompanyMan",
        youOweThem = YouOweThem, theyOweThem = TheyOweThem,
        payolaBurned = PayolaBurned, professionallyBurned = ProfessionallyBurned,
        shiftKnown = ShiftKnown,
        appointmentRecordId = AppointmentRecordId ?? "", appointmentExpiresWeek = AppointmentExpiresWeek,
        pendingMemories = (PendingMemories ?? new List<PendingRecordMemorySaveData>()).ConvertAll(m => m.ToMemory()),
        passedRecords = (PassedRecords ?? new List<RecordPassMemorySaveData>()).ConvertAll(m => m.ToMemory()),
        log = Log ?? new List<string>(),
        acetatesPlayed = AcetatesPlayed ?? new List<string>(),
        mailingRecordId = MailingRecordId,
        callbackDate = CallbackYear > 0 ? new GameDate(CallbackYear, CallbackMonth, CallbackDay) : null,
        callbackHour = CallbackHour,
        labelIntroduced = LabelIntroduced, movingReadWeek = MovingReadWeek,
        deliveryId = DeliveryId,
        recentLineIds = RecentLineIds ?? new List<string>(),
        episodes = (Episodes ?? new List<CallEpisodeSaveData>()).ConvertAll(ep => ep.ToEpisode())
    };
}
