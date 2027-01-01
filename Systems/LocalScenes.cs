using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Persistent scenes, recruitment and validated feedback slices default on; explicit off modes preserve controls.</summary>
public static class LocalScenes {
    public static bool Observing { get; private set; }
    public static bool Persisting { get; private set; }
    public static bool Rooms { get; private set; }
    public static bool ScoutingExperience { get; private set; }
    public static bool ScoutingMarketHistory { get; private set; }
    public static bool ScoutingExperienceObserver { get; private set; }
    /// <summary>Acts weigh this label against their real alternative at the table. Player-only; no AI reads it.</summary>
    public static bool ContractOutlook { get; private set; }
    /// <summary>A rival's interest in an act the player is pursuing is a real offer with a decision day
    /// (PlayerDesk.RivalOffers). Off restores the three-day circling warning. Player-only; nothing runs without a player label.</summary>
    public static bool RivalOffers { get; private set; }
    /// <summary>Phase 5: the people who came in for a set add a bounded amount to the act's public recognition through the
    /// recognition owner. On with the scouting experience (which resolves set audiences); --disable-live-draw-recognition
    /// is the control. Changes the AI world: every act with a live draw is affected.</summary>
    public static bool LiveDrawRecognition { get; private set; }
    public static bool Recruitment { get; private set; }
    public static bool AttentionFeedback { get; private set; }
    public static bool AttentionFeedbackAudit { get; private set; }
    public static bool PriceFeedback { get; private set; }
    public static bool Institutions { get; private set; }
    public static bool Relocation { get; private set; }
    public static bool ExtendedWorld { get; private set; }
    /// <summary>Dated room size, admission and pay terms (SceneLiveEconomics). Observation-only; default on with rooms.</summary>
    public static bool LiveCalibration { get; private set; }
    /// <summary>Members of an act with no band-life hours allowance are credited their realized room hours.</summary>
    public static bool RoomGrowthCredit { get; private set; }
    /// <summary>Live pay reaches members' wealth (SceneLiveEconomics.MemberLiveIncome). Requires live calibration.</summary>
    public static bool LiveIncome { get; private set; }
    /// <summary>Local players back acts that can't back themselves (SceneHouseBandService).</summary>
    public static bool HouseBands { get; private set; }
    /// <summary>AI labels fund local programs on their own (SceneEcosystemService.InvestForAi). Requires institutions.</summary>
    public static bool AiInvestment { get; private set; }
    /// <summary>World start pre-rolls the room calendar so acts arrive with the room standing they had already earned
    /// (LocalSceneRoomService.Prewarm). History only: no pay, hours, audience, contacts or engagements carry.</summary>
    public static bool RoomPrewarm { get; private set; }
    /// <summary>Rooms book a fresh bill every night: kind-sized bills, earned regulars on top, a rotating cast beneath
    /// (LocalSceneRoomService.Rotation). Off restores the two-act bill drawn once per 91-day term.</summary>
    public static bool RoomRotation { get; private set; }
    /// <summary>A signed act on a national push gives up its standing engagements and isn't offered new ones (SigningRealismBreakdown
    /// §3.5 a′, step 8). On by default with room rotation (adopted 2026-11-25); <c>--disable-national-residency-surrender</c> is the
    /// control. Changes the AI world.</summary>
    public static bool NationalResidencySurrender { get; private set; }
    /// <summary>Bookers choose acts by the singing, playing and songs a room would hear (RegionalSceneDirective.md §4), with stage
    /// presence a smaller part. Off, they go by live performance, which knows nothing about the music. <c>--booker-hears</c>;
    /// changes the AI world. Requires room rotation.</summary>
    public static bool BookerHears { get; private set; }
    /// <summary>How steeply better-sounding acts are preferred; <c>--booker-ear=N</c> tries another value.</summary>
    public static double BookerEar { get; private set; } = DefaultBookerEar;
    public const double DefaultBookerEar = 1;
    /// <summary>The same number for whoever books a teen dance (<c>--hop-ear=</c>): a disc jockey, a coach or a parish club wants the kids
    /// dancing and nobody hurt, not the best act in town.</summary>
    public static double HopEar { get; private set; } = DefaultBookerEar;
    /// <summary>How much likelier a teen dance is to book an act with a label (<c>--hop-record-weight=</c>, 1 is off): the disc jockey's guests
    /// were singers with a record to push, who played for the airplay.</summary>
    public static double HopRecordWeight { get; private set; } = 1;
    /// <summary>How much likelier a room with a house band is to book an act that brings its own (<c>--own-band-weight=</c>, 1 is off).</summary>
    public static double OwnBandWeight { get; private set; } = 1;
    /// <summary>A set backed by the house band sounds like the house band (RegionalSceneDirective.md §5), and the player is told
    /// whose playing it was. <c>--house-band-heard</c>; changes the AI world. Requires house bands.</summary>
    public static bool HouseBandHeard { get; private set; }
    /// <summary>Day-job acts play weekends (and coffeehouse open stages); full-time acts take weeknight work
    /// (LocalSceneRoomService.WorkingWeek). Follows room rotation.</summary>
    public static bool DayJobs { get; private set; }
    /// <summary>A full-time act can work a second room in its town the same day, with time to cross town between sets
    /// (LocalSceneRoomService.WorkingWeek). Follows room rotation.</summary>
    public static bool DoubleRooms { get; private set; }
    /// <summary>Control for <see cref="TouringOnStage"/>: touring goes on lifting a record only in the act's home region, as it does with the
    /// diary off (TouringOnStageDirective.md, slice 5; <c>--touring-lift-at-home</c>).</summary>
    public static bool TouringLiftAtHome { get; private set; }
    /// <summary>AI tours name their towns (<c>--touring-on-stage</c>, TouringOnStageDirective.md). On in the default profile (control: <c>--no-touring-on-stage</c>); changes the AI world.
    /// Read <see cref="LocalSceneRoomService.RoadDiary"/>, which also needs AI touring and the room programmes.</summary>
    public static bool TouringOnStage { get; private set; }
    public const int DefaultRoomPrewarmWeeks = 52;
    public static int RoomPrewarmWeeks { get; private set; } = DefaultRoomPrewarmWeeks;
    public static void ValidateDependencies() {
        if (Persisting && !ArtistPopulationLifecycle.Enabled)
            throw new ArgumentException("Persistent scenes require the existing artist population lifecycle birth owner.");
        if (Recruitment && (!Persisting || !GenreMarketV2.Enabled))
            throw new ArgumentException("Scene recruitment requires persistent scenes and the genre market.");
    }
    public static void Configure(IEnumerable<string> arguments) {
        string[] args = (arguments ?? Array.Empty<string>()).ToArray();
        bool observe = args.Contains("--observe-local-scenes", StringComparer.Ordinal);
        bool disable = args.Contains("--disable-local-scenes", StringComparer.Ordinal);
        bool persist = args.Contains("--enable-persistent-scenes", StringComparer.Ordinal);
        bool disablePersistence = args.Contains("--disable-persistent-scenes", StringComparer.Ordinal);
        if (persist && (disable || args.Contains("--disable-persistent-scenes", StringComparer.Ordinal)))
            throw new ArgumentException("Persistent scenes conflict with the requested scene disable flag.");
        if (observe && disable) throw new ArgumentException("--observe-local-scenes conflicts with --disable-local-scenes.");
        if (args.Any(a => a is "--enable-local-scenes" or "--enable-scene-dynamics"))
            throw new ArgumentException("Use --enable-persistent-scenes for persistence and --enable-scene-recruitment for recruitment. Use --enable-scene-attention-feedback for the live discovery channel; --observe-scene-dynamics remains audit-only. Live price, institution and relocation channels have independent flags.");
        // An explicit observation/disable mode wins over the development default.
        // Dependency-off controls remain clean; explicit enable still requires validation.
        bool defaultPersistence = !observe && !disable && !disablePersistence
            && !args.Contains("--disable-artist-population-lifecycle", StringComparer.Ordinal)
            && !args.Contains("--disable-genre-market-v2", StringComparer.Ordinal);
        persist |= defaultPersistence;

        bool enableRooms = args.Contains("--enable-scene-rooms", StringComparer.Ordinal);
        bool disableRooms = args.Contains("--disable-scene-rooms", StringComparer.Ordinal);
        if (enableRooms && (disableRooms || !persist))
            throw new ArgumentException("Scene rooms require persistence and cannot be enabled and disabled together.");
        if (args.Contains("--observe-scene-dynamics", StringComparer.Ordinal) && (!persist || disableRooms))
            throw new ArgumentException("Scene dynamics observation requires persistence and rooms.");
        bool recruitment = args.Contains("--enable-scene-recruitment", StringComparer.Ordinal);
        if (recruitment && (args.Contains("--disable-scene-recruitment", StringComparer.Ordinal) || !persist || observe ||
            args.Contains("--disable-genre-market-v2", StringComparer.Ordinal)))
            throw new ArgumentException("Scene recruitment requires persistence and genre market, and conflicts with observe/disable modes.");
        bool feedback = args.Contains("--enable-scene-attention-feedback", StringComparer.Ordinal);
        bool effectiveRecruitment = recruitment || (persist && !observe
            && !args.Contains("--disable-scene-recruitment", StringComparer.Ordinal)
            && !args.Contains("--disable-genre-market-v2", StringComparer.Ordinal));
        if (feedback && (!effectiveRecruitment || disableRooms
            || args.Contains("--disable-scene-attention-feedback", StringComparer.Ordinal)))
            throw new ArgumentException("Live attention requires persistent rooms and recruitment; conflicting off modes are invalid.");
        bool price = args.Contains("--enable-scene-price-feedback", StringComparer.Ordinal);
        bool institutions = args.Contains("--enable-scene-institutions", StringComparer.Ordinal);
        bool relocation = args.Contains("--enable-scene-relocation", StringComparer.Ordinal);
        foreach (string slice in new[] { "price-feedback", "institutions", "relocation" })
            if (args.Contains("--enable-scene-" + slice, StringComparer.Ordinal) &&
                (args.Contains("--disable-scene-" + slice, StringComparer.Ordinal) || !effectiveRecruitment || disableRooms))
                throw new ArgumentException("Scene " + slice + " requires persistent rooms and recruitment and cannot be enabled and disabled together.");
        bool defaultSlices = effectiveRecruitment && !disableRooms;
        bool extended = args.Contains("--enable-scene-extended-world", StringComparer.Ordinal);
        if (extended && (!defaultSlices || args.Contains("--disable-scene-extended-world", StringComparer.Ordinal)))
            throw new ArgumentException("Extended source scenes require persistent rooms and recruitment and conflict with explicit disable.");
        institutions |= defaultSlices && !args.Contains("--disable-scene-institutions", StringComparer.Ordinal);
        price |= defaultSlices && !args.Contains("--disable-scene-price-feedback", StringComparer.Ordinal);
        relocation |= defaultSlices && institutions && !args.Contains("--disable-scene-relocation", StringComparer.Ordinal);
        if (relocation && !institutions)
            throw new ArgumentException("Scene relocation requires funded scene institutions.");
        AttentionFeedback = feedback || (effectiveRecruitment && !disableRooms &&
            !args.Contains("--disable-scene-attention-feedback", StringComparer.Ordinal));
        PriceFeedback = price;
        Institutions = institutions;
        Relocation = relocation;
        ExtendedWorld = extended || (defaultSlices && !args.Contains("--disable-scene-extended-world", StringComparer.Ordinal));
        AttentionFeedbackAudit = args.Contains("--scene-feedback-audit", StringComparer.Ordinal);
        SceneAttentionFeedback.Reset();
        Observing = observe || persist;
        Persisting = persist;
        Rooms = persist && !disableRooms;
        bool scoutingOff = args.Contains("--disable-scouting-experience", StringComparer.Ordinal);
        bool scoutingOn = args.Contains("--enable-scouting-experience", StringComparer.Ordinal);
        bool scoutingObserve = args.Contains("--observe-scouting-experience", StringComparer.Ordinal);
        if ((scoutingOn || scoutingObserve) && (scoutingOff || !Rooms))
            throw new ArgumentException("Scouting experience requires persistent rooms and cannot be enabled and disabled together.");
        ScoutingExperience = Rooms && !scoutingOff;
        ScoutingExperienceObserver = ScoutingExperience && scoutingObserve;
        ScoutingMarketHistory = ScoutingExperience && !args.Contains("--disable-scouting-market-history", StringComparer.Ordinal);
        ContractOutlook = !args.Contains("--disable-contract-outlook", StringComparer.Ordinal);
        if (args.Contains("--enable-rival-offers", StringComparer.Ordinal) && args.Contains("--disable-rival-offers", StringComparer.Ordinal))
            throw new ArgumentException("--enable-rival-offers cannot be combined with --disable-rival-offers.");
        RivalOffers = !args.Contains("--disable-rival-offers", StringComparer.Ordinal);
        if (args.Contains("--enable-live-draw-recognition", StringComparer.Ordinal) &&
            (args.Contains("--disable-live-draw-recognition", StringComparer.Ordinal) || !ScoutingExperience))
            throw new ArgumentException("--enable-live-draw-recognition requires the scouting experience and cannot be combined with its disable flag.");
        LiveDrawRecognition = ScoutingExperience && !args.Contains("--disable-live-draw-recognition", StringComparer.Ordinal);
        bool enableLive = args.Contains("--enable-scene-live-calibration", StringComparer.Ordinal);
        bool disableLive = args.Contains("--disable-scene-live-calibration", StringComparer.Ordinal);
        if (enableLive && (disableLive || !Rooms))
            throw new ArgumentException("Live calibration requires scene rooms and cannot be enabled and disabled together.");
        LiveCalibration = Rooms && !disableLive;
        foreach (string slice in new[] { "room-growth-credit", "member-live-income" })
            if (args.Contains("--enable-" + slice, StringComparer.Ordinal) &&
                (args.Contains("--disable-" + slice, StringComparer.Ordinal) || !LiveCalibration))
                throw new ArgumentException("--enable-" + slice + " requires live calibration and cannot be combined with its disable flag.");
        RoomGrowthCredit = Rooms && !args.Contains("--disable-room-growth-credit", StringComparer.Ordinal);
        LiveIncome = LiveCalibration && !args.Contains("--disable-member-live-income", StringComparer.Ordinal);
        if (args.Contains("--enable-scene-house-bands", StringComparer.Ordinal) && (!Rooms || args.Contains("--disable-scene-house-bands", StringComparer.Ordinal)))
            throw new ArgumentException("House bands require scene rooms and cannot be enabled and disabled together.");
        HouseBands = Rooms && !args.Contains("--disable-scene-house-bands", StringComparer.Ordinal);
        bool enablePrewarm = args.Contains("--enable-scene-room-prewarm", StringComparer.Ordinal);
        bool disablePrewarm = args.Contains("--disable-scene-room-prewarm", StringComparer.Ordinal);
        if (enablePrewarm && (disablePrewarm || !Rooms))
            throw new ArgumentException("Room prewarm requires scene rooms and cannot be enabled and disabled together.");
        // On by default with rooms: history only and AI-inert. --disable-scene-room-prewarm is the explicit control.
        RoomPrewarm = Rooms && !disablePrewarm;
        if (args.Contains("--enable-scene-room-rotation", StringComparer.Ordinal) && (!Rooms || args.Contains("--disable-scene-room-rotation", StringComparer.Ordinal)))
            throw new ArgumentException("Room rotation requires scene rooms and cannot be enabled and disabled together.");
        RoomRotation = Rooms && !args.Contains("--disable-scene-room-rotation", StringComparer.Ordinal);
        if (args.Contains("--enable-national-residency-surrender", StringComparer.Ordinal) &&
            (!RoomRotation || args.Contains("--disable-national-residency-surrender", StringComparer.Ordinal)))
            throw new ArgumentException("--enable-national-residency-surrender requires scene room rotation and cannot be combined with its disable flag.");
        // Adopted 2026-11-25 (SigningRealismBreakdown §15): brings 1960-61 Top 10 CR4 into the Billboard band.
        NationalResidencySurrender = RoomRotation && !args.Contains("--disable-national-residency-surrender", StringComparer.Ordinal);
        foreach (string slice in new[] { "scene-day-jobs", "scene-double-rooms" })
            if (args.Contains("--enable-" + slice, StringComparer.Ordinal) &&
                (args.Contains("--disable-" + slice, StringComparer.Ordinal) || !RoomRotation))
                throw new ArgumentException("--enable-" + slice + " requires room rotation and cannot be combined with its disable flag.");
        DayJobs = RoomRotation && !args.Contains("--disable-scene-day-jobs", StringComparer.Ordinal);
        DoubleRooms = RoomRotation && !args.Contains("--disable-scene-double-rooms", StringComparer.Ordinal);
        BookerHears = RoomRotation && args.Contains("--booker-hears", StringComparer.Ordinal);
        string ear = args.FirstOrDefault(a => a.StartsWith("--booker-ear=", StringComparison.Ordinal));
        BookerEar = ear == null ? DefaultBookerEar : double.Parse(ear["--booker-ear=".Length..], System.Globalization.CultureInfo.InvariantCulture);
        double Number(string key, double or) => args.LastOrDefault(a => a.StartsWith(key, StringComparison.Ordinal)) is { } raw
            ? double.Parse(raw[key.Length..], System.Globalization.CultureInfo.InvariantCulture) : or;
        HopEar = Number("--hop-ear=", BookerEar);
        HopRecordWeight = Number("--hop-record-weight=", 1);
        OwnBandWeight = Number("--own-band-weight=", 1);
        SceneRoomProgrammes.Configure(args);
        TouringOnStage = RoomRotation && args.Contains("--touring-on-stage", StringComparer.Ordinal);
        TouringLiftAtHome = args.Contains("--touring-lift-at-home", StringComparer.Ordinal);
        HouseBandHeard = HouseBands && args.Contains("--house-band-heard", StringComparer.Ordinal);
        string prewarmWeeks =args.FirstOrDefault(a => a.StartsWith("--scene-room-prewarm-weeks=", StringComparison.Ordinal));
        RoomPrewarmWeeks = prewarmWeeks == null ? DefaultRoomPrewarmWeeks : int.Parse(prewarmWeeks["--scene-room-prewarm-weeks=".Length..]);
        if (RoomPrewarmWeeks < 1 || RoomPrewarmWeeks > 520) throw new ArgumentException("--scene-room-prewarm-weeks must be between 1 and 520.");
        if (args.Contains("--enable-ai-scene-investment", StringComparer.Ordinal) && (!Institutions || args.Contains("--disable-ai-scene-investment", StringComparer.Ordinal)))
            throw new ArgumentException("AI scene investment requires funded scene institutions and cannot be enabled and disabled together.");
        AiInvestment = Institutions && !args.Contains("--disable-ai-scene-investment", StringComparer.Ordinal);
        SceneEcosystemService.ResetDiagnostics();
        Recruitment = recruitment || (persist && !observe
            && !args.Contains("--disable-scene-recruitment", StringComparer.Ordinal)
            && !args.Contains("--disable-genre-market-v2", StringComparer.Ordinal));
    }
}
