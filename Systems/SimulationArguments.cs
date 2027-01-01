using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The adopted ordinary-game simulation profile. Headless audits keep their explicit flags.</summary>
public static class SimulationArguments {
    public const string DefaultSwitch = "--default-simulation-profile";
    public const string LegacySwitch = "--legacy-simulation-profile";
    public const string ProfileName = "act-development-v1";
    public const string StatureFanbaseSwitch = "--stature-fanbase-v1-profile";
    /// <summary>Applies lp-retail-v2 alone, so controls recorded under it (the stature-fanbase candidate requests among them) still reproduce.</summary>
    public const string PreviousSwitch = "--lp-retail-v2-profile";
    public const string PreviousProfileName = "lp-retail-v2";
    /// <summary>Applies the media-atmosphere-v3 default (2026-11-04 to 2026-11-24), so controls recorded under it still reproduce.</summary>
    public const string MediaAtmosphereSwitch = "--media-atmosphere-v3-profile";
    public const string MediaAtmosphereProfileName = "media-atmosphere-v3";
    private static string[] effective;
    // The complete validated base matters: LP calibration depends on its release and audience systems.
    // Telemetry-only --calibration, --small-label-finance and profiling flags are deliberately excluded.
    private static readonly string[] PreviousProfile = {
        "--single-commercial-fit=2.5",
        "--single-commercial-fit-hit-share=0.15",
        "--single-commercial-fit-regional=0.5",
        "--single-commercial-fit-scale=0.88",
        "--single-commercial-fit-launch-weight=1.25",
        "--single-commercial-fit-floor=0.12",
        "--launch-stock-share=0.1",
        "--sell-through-reorders",
        "--ai-master-deals",
        "--ai-backers",
        "--ai-master-national-pickups",
        "--ai-master-capacity-decisions",
        "--major-offchart-singles=0.12",
        "--major-offchart-singles-hold-units",
        "--home-operated-micro-labels",
        "--home-label-running-cost=25",
        "--founder-label-dormancy",
        "--founder-surplus-compensation",
        "--distress-master-sales",
        "--prior-year-corporate-tax",
        "--hit-act-cadence",
        "--hit-act-retention",
        "--workload-scaled-staffing",
        "--defer-british-labels",
        "--midtier-national-ar",
        "--midtier-going-concern-cash",
        "--label-release-slate",
        "--label-release-capacity",
        "--studio-parent-labels",
        "--chart-exposure-plateau-rank=20",
        "--radio-position-bonus-scale=0",
        "--post-peak-demand-decay=0.8",
        "--post-peak-demand-grace=1",
        "--hit-act-hype=0.3",
        "--post-peak-demand-decay-top=0.9",
        "--slate-work-budget=0.67",
        "--slate-work-budget-midtier=1",
        "--slate-going-concern-reserve",
        "--slate-breakout-planning",
        "--artist-fanbase-recruit=0.35",
        "--artist-fanbase-half-life=104",
        "--artist-fanbase=0.25",
        "--hit-act-fit-floor=0.6",
        "--label-project-judgement",
        "--lp-programme-scale=2",
        "--lp-purchase-share=0.48",
        "--record-clubs",
        "--rack-jobbers",
        "--budget-lps",
        "--budget-price=1.75",
        "--rack-shopper-scale=0.02652",
        "--budget-shopper-scale=0.0816",
        "--rack-mixed-assortment",
        "--rack-buyer-access",
        "--rack-store-choice=1",
        "--rack-turnover=45",
        "--lp-demand-scale=0.98",
        "--retail-purchase-envelope=1",
    };

    // media-atmosphere-v3 (adopted 2026-11-04): the branch-end decade set from SimTools/branch_playtest_flags.txt -
    // combined writing profile, causal fanbase and media bundle, song-balance switches, LP gate fix, press requests and
    // AI performer fees. --observe-following and --release-judgement-shadow stay: follower demand and perceived
    // selection require them. Evidence: SimTools/BranchEndDecadeReview.md, MediaAtmospherePhase4Notes.md.
    private static readonly string[] BranchAdditions = {
        "--release-judgement-shadow",
        "--release-judgement-select=perceived",
        "--anticipatory-material-search",
        "--causal-media-atmosphere",
        "--media-recognition",
        "--fame-registration",
        "--observe-following",
        "--media-residencies",
        "--follower-demand",
        "--professional-writing-market",
        "--writing-market-planned-assignments",
        "--writing-market-delivery-offers",
        "--rock-hit-writers",
        "--rock-hit-office-placement=2",
        "--rock-hit-office-opening",
        "--publisher-pitch-order",
        "--artist-written-hook-scale",
        "--self-writing-craft-gate=0.5",
        "--material-accessible-sampling",
        "--writing-market-plan-reminders",
        "--enable-team-writing",
        "--enable-cowriting",
        "--enable-member-axes",
        "--enable-genre-market-v2",
        "--enable-artist-population-lifecycle",
        "--enable-artist-evolution",
        "--enable-artist-recognition",
        "--enable-managers",
        "--enable-lineup-churn=world",
        "--enable-member-wealth",
        "--enable-road-fatigue",
        "--enable-musician-growth",
        "--polar-member-axes",
        "--enable-member-identity",
        "--enable-life-exits",
        "--enable-cultural-memory",
        "--enable-evolution-pressure",
        "--enable-adjacency-identity-fit",
        "--enable-album-legitimacy",
        "--enable-contact-network",
        "--enable-session-employment",
        "--enable-repertoire-influence",
        "--enable-work-migration",
        "--enable-historical-advances",
        "--enable-persistent-scenes",
        "--enable-scene-rooms",
        "--enable-scene-recruitment",
        "--enable-scene-attention-feedback",
        "--enable-scene-price-feedback",
        "--enable-scene-institutions",
        "--enable-scene-relocation",
        "--enable-scene-extended-world",
        "--enable-scouting-experience",
        "--enable-rival-offers",
        "--enable-live-draw-recognition",
        "--enable-scene-live-calibration",
        "--enable-scene-house-bands",
        "--enable-scene-room-prewarm",
        "--enable-scene-room-rotation",
        "--enable-ai-scene-investment",
        "--enable-specialist-scene-placement",
        "--enable-philadelphia-recording-center",
        "--studio-experience=enabled",
        "--studio-breakdowns=on",
        "--lp-assembly",
        "--album-release-practice",
        "--album-practice-late-advance=1",
        "--album-session-production",
        "--format-memory-maturity-curve",
        "--single-prior-recalibration",
        "--career-banded-format-memory",
        "--album-prior-recalibration",
        "--album-master-costs",
        "--release-all-in-economics",
        "--promo-synergy-feedback",
        "--album-scale-career-milestones",
        "--distribution-advance-recoupment",
        "--period-royalty-tiers",
        "--record-campaign-spend",
        "--period-ai-publishing",
        "--cross-collateralized-renewal",
        "--album-launch-reserve",
        "--period-list-prices",
        "--single-studio-modifier",
        "--self-excluded-artist-heat",
        "--single-forecast-realization=12",
        "--single-capital-risk=1",
        "--single-capital-risk-policy=log",
        "--earned-roster-capacity=0.5",
        "--hit-act-going-concern-renewal",
        "--hit-history-signing",
        "--hit-history-signing-recovery",
        "--programme-follow-up-scheduling",
        "--programme-follow-up-delivery",
        "--programme-follow-up-material",
        "--midtier-national-ar-runtime",
        "--historical-independent-stars",
        "--head-hit-attribution",
        "--artist-momentum-half-life=52",
        "--senior-cooling",
        "--label-hold-capacity=2",
        "--launch-push-saturation=0.5",
        "--radio-push-spread=0.1",
        "--known-act-airplay=0.1",
        "--uncharted-single-exposure=0.5",
        "--airplay-rotation-ceiling=0.85",
        "--chart-inertia-base=0.4",
        "--record-club-hold",
        "--rack-shared-exhaustion",
        "--rack-returns=0.1",
        "--media-demand",
        "--media-member-fame",
        "--critic-acclaim",
        "--event-hype",
        "--local-signals-read-demand",
        "--regional-arrival",
        "--regional-retail-access",
        "--regional-campaign-focus",
        "--regional-radio-build-clock",
        "--regional-genre-taste=1",
        "--city-reach",
        "--station-playlists",
        "--station-regional-support=standing",
        "--station-regional-support-rank-noise=0.5",
        "--station-regional-support-unsold-floor",
        "--station-regional-support-panel-weight=0.085",
        "--regional-fit-exposure",
        "--regional-fit-exposure-stations",
        "--regional-fit-exposure-relive",
        "--regional-fit-exposure-relive-awareness",
        "--station-picks=2",
        "--station-picks-score=fit",
        "--station-picks-age=2",
        "--station-picks-fit-noise=0.5",
        "--station-picks-fit-bar=2.4",
        "--station-picks-fit-unserviced",
        "--station-picks-tastemaker-indie",
        "--local-retail-exposure=0.3",
        "--local-consumption-contact=3",
        "--local-consumption-listeners",
        "--local-consumption-familiarity=2",
        "--local-consumption-peer=2",
        "--local-consumption-radio-signal",
        "--response-auditions=response",
        "--regional-sales-rng=keyed-v1",
        "--lp-assembly-gate-uncredited",
        "--lp-filler-spares-fresh-demos",
        "--professional-family-pool",
        "--writing-market-regional-offices",
        "--writing-market-royalty-licences",
        "--writing-market-canonical-office-genres",
        "--writing-market-specialist-offices",
        "--source-mix-standards-to-recent-hits",
        "--source-mix-1960-pro-trims",
        "--tradpop-singles-new-songs",
        "--programme-search-follows-mix",
        "--media-demand-press",
        "--media-ai-performer-fees",
    };

    private static readonly string[] MediaAtmosphereProfile = PreviousProfile.Concat(BranchAdditions).ToArray();

    // stature-fanbase-v1 (adopted 2026-11-24): the behaviour flags of the stature-fanbase candidate,
    // SimLogs/writing-calibration/candidate-request.json (2026-11-19, after local promotion and the opening stB set).
    // The candidate ran on lp-retail-v2 plus these flags; seven of them replace a media-atmosphere-v3 value (noted).
    // Its telemetry, audit and stature-shadow flags are excluded. --media-demand-press and --media-ai-performer-fees
    // stay on from media-atmosphere-v3 although the candidate ran without them.
    // Evidence: SimTools/Top10TurnoverFindings.md, LpDemandCalibration.md and the genre/Big-5 sections on the branch.
    private static readonly string[] StatureFanbaseAdditions = {
        // Keep older profiles at #20. The retail-only screen is in SimTools/SingleDemandAge.md.
        "--chart-exposure-plateau-rank=30",
        "--single-artist-heat-current-albums",
        "--follower-recruit-from-new-buyers",
        "--follower-cold-adult-year=0.25",
        "--singles-ration-exponent=1.0",
        "--folk-material-mix",
        "--roster-delivery-bound=2",
        "--roster-tier-ceiling",
        "--slate-work-budget=1",  // media-atmosphere-v3: --slate-work-budget=0.67
        "--head-scale-upgrades",
        "--launch-push-saturation=0",  // media-atmosphere-v3: --launch-push-saturation=0.5
        "--launch-stock-spread=0",
        "--launch-caps-major-only",
        "--major-scale-gate=0.75",
        "--label-demand-parity=1",
        "--uncovered-sales-terms=10",
        "--receivable-backed-overdraft=0.75",
        "--slate-going-concern-reserve-all-tiers",
        "--programme-overdraft-funding",
        "--post-peak-demand-decay-top=0.92",  // media-atmosphere-v3: --post-peak-demand-decay-top=0.9
        "--post-peak-demand-top-rank=10",
        "--survey-panel-persistence=0.8",
        "--regional-radio-rise-lerp=0.3",
        "--single-commercial-fit-launch-weight=0",  // media-atmosphere-v3: --single-commercial-fit-launch-weight=1.25
        "--single-commercial-fit-upside=1",
        "--single-commercial-fit-act-record-weight=2",
        "--single-commercial-fit-act-record-odds-only",
        "--label-blind-launch-dose=1",
        "--label-blind-launch-dose-hot-acts",
        "--label-blind-launch-dose-exposure=0.95",
        "--receivable-overdraft-charge=0.0125",
        "--anniversary-opening-contracts",
        "--renewal-live-evidence",
        "--renewal-earned-option",
        "--lp-earned-discovery=0",
        "--lp-earned-launch",
        "--lp-buyer-word-of-mouth=10000",
        "--budget-noncurrent-weeks=156",
        "--lp-demand-scale=2.65",  // media-atmosphere-v3: --lp-demand-scale=0.98
        "--lp-demand-scale-stores-only",
        "--budget-appeal-saturation=25000",
        "--budget-rank-by-weight",
        "--budget-source-bound=1",
        "--lp-launch-standing=30000",
        "--programme-major-albums=8",
        "--album-prior-debut-scale=2.0613",
        "--album-affinity=Folk=0.40,BossaNova=0.30,TraditionalPop=0.36,EasyListening=0.28,Comedy=0.50,Blues=0.40",
        "--rack-soundtrack-weight=0.3",
        "--rack-shopper-scale=0.030",  // media-atmosphere-v3: --rack-shopper-scale=0.02652
        "--hit-package-demand=0.4",
        "--hit-package-demand-youth",
        "--hit-package-demand-studio=0.75",
        "--album-chart-reporting=Country=0.5",
        "--soundtrack-launch-awareness=0.25",
        "--soundtrack-hit-tail=0.15",
        "--opening-soundtrack-catalogue=8",
        "--soundtrack-format-tilt=1.0",
        "--soundtrack-origination-season=0.9",
        "--album-chart-blend=0.22",
        "--soundtrack-hit-tail-peak=20",
        "--budget-shopper-scale=0.13",  // media-atmosphere-v3: --budget-shopper-scale=0.0816
        "--census-population",
        "--census-black-share",
        "--regional-genre-taste-buyer-weight",
        "--census-specialist-priors",
        "--label-city-weights",
        "--proven-hit-deal-weeks=13",
        "--graduated-founder-overhead",
        "--lp-reception-sigma=2.0",
        "--lp-label-price-share=0.50",
        "--earned-lp-forecast",
        "--earned-lp-forecast-log",
        "--historical-majors",
        "--zero-fee-material-gate",
        "--label-blind-launch=expose",
        "--label-blind-launch-scope=major-newcomer",
        "--label-blind-launch-expose-shared=0.4",
        "--chart-faller-report-depth=60",
        "--single-commercial-fit-act-record-size=0.4",
        "--slate-major-hit-act-gap=12",
        "--major-plug-slots=4",
        "--earned-lp-forecast-warm-start=20",
        "--album-career-importance=1960:0.3,1964:0.5,1967:0.85,1969:1",
        "--lp-reception-upper=1:0.5",
        "--album-chart-racks=1",
        "--rack-genre-flatten=1",
        "--act-lp-audience=0.5",
        "--act-lp-audience-net-credit",
        "--earned-lp-forecast-warm-ratios=4.5,4.1",
        "--major-opening-roster=58",
        "--opening-catalogue-major-share=0.16",
        "--opening-programme-clocks",
        "--opening-staff-catch-up=12",
        "--opening-star-tier-share=0.37",
        "--local-promotion=3",
        "--local-promotion-home-share=0.75",
        "--local-promotion-midtier=off",
        // 2026-12-01 playtest: a group formed in 1955 walked into 1960 as a current Superstar. Youth groups' opening
        // runs are short and their fame fades faster (OpeningCareers.GroupFandom). Control: --no-opening-group-fandom.
        "--opening-group-fandom",
        // 2026-12-01: momentum, the sales-peak clock and the support ratio read non-follower units, so fans' release-week
        // buying no longer reads as a hit fading (OrganicSalesClock). Control: --no-organic-sales-clock.
        "--organic-sales-clock",
        // 2026-12-01: a single's advance orders are sized to the region's singles sell-through, not the fans' whole
        // wish list, so a big following no longer stocks its record out of a climb (AdvanceOrderSellThrough).
        // Control: --no-advance-orders-sell-through.
        "--advance-orders-sell-through",
        // 2026-12-02 (band breakup branch base, GroupSplitsAndTeamsDirective §5.2-5.4): band life runs weekly; life exits
        // roll weekly; the money term reads the statement that closed 26 weeks ago; sustained hits absorb strain. The
        // second-year tension split rate lands on the reference (24/22% vs 23%) and the January dissolution wall is gone.
        // Control: --no-continuous-band-life --no-weekly-life-exits --no-band-life-royalty-lag --no-sustained-hit-solvent
        // (weekly exits and the lag need continuous band life, so drop them together).
        "--continuous-band-life",
        "--weekly-life-exits",
        "--band-life-royalty-lag=26",
        "--sustained-hit-solvent=0.5",
        // 2026-12-02: each writer has a finite stock of finished songs (WriterSongStockDirective.md). Every band-life
        // and type-mix measurement since 2026-12-01 ran on it. Control: --no-writer-song-stock.
        "--writer-song-stock",
        // 2026-12-02: the act-type mix follows the year-end Hot 100s, by genre family, with orchestras
        // (PeriodArtistTypeMix; WriterSongStockDirective.md §10). Sets how many bands exist to break up.
        // Control: --no-period-artist-type-mix (the family table needs it).
        "--period-artist-type-mix",
        "--period-family-type-mix",
        // 2026-12-19 (Promotion30 Stage 5): reject terminal/inactive acts first and use explicit Star/Superstar
        // membership in RosterManager.ShouldResignArtist and AILabel.GetMinimumReleaseCooldown so Declining acts
        // no longer auto-renew on the ordinal shortcut. Control: --no-renewal-declining-fix.
        "--renewal-declining-fix",
        // 2026-12-19 (Promotion30 Stage 5): do not drop an act for performance while another single by the same
        // act is still unresolved (on the Hot 100 or <= 12 weeks old). Slashed mid-flight hits after drop 48 -> 2
        // and doubled in-window 6+ hit acts (5 -> 11) with +$1.11M/seed pretax. Control: --no-drop-guard-inflight.
        "--drop-guard-inflight",
    };

    private static readonly string[] StatureFanbaseProfile = MediaAtmosphereProfile
        .Where(flag => !StatureFanbaseAdditions.Select(Key).Contains(Key(flag))).Concat(StatureFanbaseAdditions).ToArray();

    // The p55 gameplay settings and combined artist checks. Promotion visits are still owned
    // by the audit runner. Act history enables the genre, persona, arc, expectation and collaborator layers.
    private static readonly string[] ActDevelopmentAdditions = {
        "--act-decides",
        "--solo-gate-headliner",
        "--spotlight-tenure-exempt",
        "--opening-leaving-clause",
        "--fame-claims",
        "--named-appeal",
        "--named-appeal-act-share=0.45",
        "--named-appeal-ear-act",
        "--single-fit-no-chart-clock",
        "--fan-attachment",
        "--fan-attachment-die-hard-share=0.2",
        "--fan-attachment-rung-response",
        "--fan-attachment-stranger-familiarity=.90",
        "--fan-attachment-stranger-half-saturation=.10",
        "--fame-gatekeepers=radio",
        "--fame-listener-requests",
        "--station-same-song-penalty=.8",
        "--station-regional-support-standing-mode=volume-sqrt",
        "--station-ear-taste",
        "--station-ear-carry",
        "--station-dj-genre-affinity",
        "--cell-exposure=.067",
        "--cell-age-split",
        "--cell-music-hours",
        "--cell-relationships",
        "--cell-group-draws",
        "--cell-enthusiasm",
        "--cell-request-cutoff",
        "--cell-group-variance=0.5",
        "--cell-act-affinity",
        "--cell-fandom=circle",
        "--cell-demographic-response",
        "--cell-currency-shift=1.5",
        "--cell-currency-shift-cap",
        "--funded-first-session",
        "--development-parallel-lp",
        "--development-label-memory",
        "--development-live-buzz",
        "--release-forecast-capped-campaign",
        "--single-forecast-realization-excess",
        "--wom-quality-once",
        "--post-peak-demand-decay=0.72",
        "--weekly-chart-recognition",
        "--group-writer-realism",
        "--group-writer-craft",
        "--group-writer-roll",
        "--act-history",
        "--lp-act-genre",
        // 2026-12-23: the player's acts earn and use returning buyers like AI acts (store and trunk sales). AI-only
        // runs are unaffected. Control: --no-player-fanbase.
        "--player-fanbase",
        // 2026-12-24: acts and labels keep their own calendars instead of sharing fixed dates (ActPatience, FormationSeason,
        // LabelCalendar), and more of the acts formed after the opening are vocal groups (PeriodArtistTypeMix). Three
        // 209-week worlds, nat-1001/2002/3003, to the end of 1963: SimTools/NamingFidelityNotes.md. Control: --no- before each.
        "--personal-search-clocks",
        "--unsigned-acts-quit",
        "--weekly-contract-ends",
        "--seasonal-formation",
        "--seasonal-signing",
        "--label-own-calendars",
        "--varied-single-gap",
        "--period-type-mix-later-acts",
        // 2027-01-01: who is in a new act follows its year and music (PeriodLineUps: bands that only play, ages, organs, classical
        // soloists, who leads a mixed group), and women are a true share of country, jazz and Latin soloists (PeriodArtistTypeMix).
        // Read on four 104-week seeds, plu-off/on-1001/2002/3003/6006; 1962 on not run. Control: --no-period-line-ups --no-women-by-genre.
        "--period-line-ups",
        "--women-by-genre",
        // 2026-12-25: unproven opening acts start partway through their deal, so first-contract firings do not wait most of
        // 1960 and then arrive together (OpeningContractHistory). Three 209-week worlds: SimTools/NamingFidelityNotes.md.
        // Control: --no-opening-contract-history.
        "--opening-contract-history",
        // 2026-12-24 (FollowerBuyingNotes.md): an act's LP is asked for by its earned buyers far more than by followers who
        // never bought it, and followers buy as they find the money instead of all within three weeks.
        // Control: --no-follower-lp-fan-split --no-follower-lp-wait.
        "--follower-lp-fan-split",
        "--follower-lp-wait",
        // 2026-12-24 (FollowerBuyingNotes.md): an LP that reached the top 5 fades half as fast while it stands below it, so hits
        // last as long as Billboard's. Control: --lp-hit-life-tail-top=0.
        "--lp-hit-life-tail-top=5",
        "--lp-hit-life-tail=0.965",
        // 2026-12-24 (SoundtrackBlockbusterNotes.md): racks fade soundtracks as stores do, opening ones start part-sold, and a
        // generated blockbuster can be as big as The Sound of Music; racks keep stocking LPs by acts that reached No. 1.
        // Control: --no-rack-soundtrack-fade --soundtrack-blockbuster-appeal=0 --no-soundtrack-blockbuster-renews
        // --opening-soundtrack-spent=0 --rack-proven-catalogue=0:1.
        "--rack-soundtrack-fade",
        "--soundtrack-blockbuster-appeal=0.86",
        "--soundtrack-blockbuster-renews",
        // 2026-12-31: 0.05, not 0.2, so 1960 has about Billboard's share of soundtracks (SoundtrackBlockbusterNotes.md).
        "--opening-soundtrack-spent=0.05",
        "--rack-proven-catalogue=50:1",
        // 2026-12-24: the player's singles draw a public reception and live in the local systems rivals do
        // (TownHitsDesign.md phase 1). AI-only runs are unaffected. Controls: --no-player-local-reach, and
        // --no-player-record-reception (which turns both off).
        "--player-record-reception",
        "--player-local-reach",
        // 2026-12-24: town Top 40s and the Breakouts box (TownHitsDesign.md phase 2). Read only by the trade paper, and only
        // with a player label. Control: --no-town-charts.
        "--town-charts",
        // A new single leans to its home town within its own region, fading over these weeks. Control: --town-home-pull=0.
        "--town-home-pull=3.5",
        // Old records slide down the town lists after their fourth week. Control: --town-fade=0.
        "--town-fade=3",
        // A town place eases wholesale doubt and DJ pitches, speeds a house's payment and brings master buyers. Control: --no-town-doors.
        "--town-doors",
        // Rivals act on their home-town places: pickups and a neighbouring wholesale line. Control: --no-town-rivals.
        "--town-rivals",
        // 2026-12-25 (OpeningHitAudit.md): after a hit, DJs, buyers and listeners remember the player's act as they do a
        // rival's. AI-only runs are unaffected. Control: --no-player-act-recognition.
        "--player-act-recognition",
        // 2026-12-25 (FollowerBuyingNotes.md): a player single's casual followers buy over a season. Recognition covers the
        // singles it applies to, so this only acts where that does not. Control: --no-player-single-follower-wait.
        "--player-single-follower-wait",
        // 2026-12-25 (SoundtrackBlockbusterNotes.md): a giant soundtrack is equally likely in any year, so one can arrive in
        // 1965. It sets the odds only: one 2026-12-25 decade drew all three in 1963, the other drew one, in 1960. Control: --soundtrack-blockbuster-pace=0.
        "--soundtrack-blockbuster-pace=0.3",
        // 2026-12-31 (SoundtrackBlockbusterNotes.md): a blockbuster's demand halves in three years, not four to five, so the
        // opening one leaves the top 10. One 182-week seed. Control: --soundtrack-blockbuster-fade=0 --opening-soundtrack-spent=0.2.
        "--soundtrack-blockbuster-fade=0.9955",
        // 2026-12-23 (LiveTouringDirective.md Phase 1): the player's acts learn from work as they do it. Touches only the
        // player's acts. Control: --no-musician-work.
        "--musician-work",
        // LiveTouringDirective.md Phase 2, the player's acts only. Control: --no-rehearsal-room.
        "--rehearsal-room",
        // LiveTouringDirective.md Phase 3, the player's acts only. Control: --no-real-tours.
        "--real-tours",
        // LiveTouringDirective.md §14, the player's acts only. Control: --no-live-fans.
        "--live-fans",
        // LiveTouringDirective.md §16, the player's acts only. Control: --no-support-slots.
        "--support-slots",
        // LiveTouringDirective.md Phase 4, the player's acts only. Control: --no-work-the-tour.
        "--work-the-tour",
        // LiveTouringDirective.md Phase 5, the player's acts only. Control: --no-hard-road.
        "--hard-road",
        // LiveTouringDirective.md Phase 6, the player's acts only. Control: --no-shows-in-town.
        "--shows-in-town",
        // LiveTouringDirective.md Phase 7, the player's acts only. Control: --no-late-sixties.
        "--late-sixties",
        // LiveTouringDirective.md Phase 1: weekly growth for AI musicians (average re-centring off January).
        // Control: --no-ai-live-growth.
        "--ai-live-growth",
        // LiveTouringDirective.md Phase 1: tenure-based line-up tightness for AI acts. Control: --no-ai-line-up-tightness.
        "--ai-line-up-tightness",
        // LiveTouringDirective.md Phase 2: finished and recorded songs raise writers' craft toward a hidden ceiling.
        // Control: --no-writer-growth.
        "--writer-growth",
        // LiveTouringDirective.md Phase 8: weekly touring estimates and idle rust for AI acts. Control: --no-ai-touring.
        "--ai-touring",
        // 2026-12-30 (RegionalSceneDirective.md §7, 4d): stations sit in towns by their 1960 AM counts. New worlds only; a save
        // keeps its towns. Control: --no-historical-station-towns.
        "--historical-station-towns",
        // 2026-12-30 (RegionalSceneDirective.md §7, 4f): opening unsigned acts start partway through the search cycle. New
        // worlds only. Control: --no-opening-market-mid-cycle.
        "--opening-market-mid-cycle",
        // 2026-12-30 (RegionalSceneDirective.md §4-5): bookers choose by sound, and a house band is heard and named. Read on two
        // 104-week seeds. Controls: --no-booker-hears, --no-house-band-heard.
        "--booker-hears",
        "--house-band-heard",
        // 2026-12-30 (RegionalSceneDirective.md §6, 3a): each town's rooms book their own kinds of music. Read on four 104-week
        // seeds. Control: --no-town-room-programmes.
        "--town-room-programmes",
        // 2026-12-30 (RegionalSceneDirective.md §7, 4a): a town's acts come from its own people plus what its trade draws, per genre.
        // Read on four 104-week seeds. Control: --no-community-placement.
        "--community-placement",
        // 2026-12-30 (RegionalSceneDirective.md §12, 4e): unsigned acts are the bands, singers and groups a town had, not the chart's
        // mix. Read on four 104-week seeds. Control: --no-local-type-mix.
        "--local-type-mix",
        // 2026-12-31 (RegionalSceneDirective.md §6, 3b): one teen dance a town on Friday and Saturday nights, which takes the kids' music from
        // the hall and the club. Read on four 104-week seeds. Control: --no-teen-hops.
        "--teen-hops",
        // 2026-12-31 (RegionalSceneDirective.md, blind test): New Orleans clubs book jazz and Nashville rooms book country, and a hall that gave its
        // teen nights to the hop keeps a dance. Read on seven paired openings, no longer runs. Controls: --no-town-centres-play-their-own,
        // --no-hall-keeps-dances.
        "--town-centres-play-their-own",
        "--hall-keeps-dances",
        // 2026-12-31 (RegionalSceneDirective.md §6 and §12): a room with a house band books an act that brings its own 1.8 times as often, and
        // a teen dance wants acts with a record out and doesn't judge music. Controls: --own-band-weight=1, --hop-ear=1, --hop-record-weight=1.
        "--own-band-weight=1.8",
        "--hop-ear=0",
        "--hop-record-weight=4",
        // 2026-12-31 (RegionalSceneDirective.md §7): rock and roll, pop, folk and comedy have Black acts. Control: --no-act-backgrounds.
        "--act-backgrounds",
        // 2026-12-31 (RegionalSceneDirective.md §7, 4b): strong acts lean toward the towns that draw their music, weak ones stay home. Read on four
        // 104-week seeds. Control: --talent-gathers=0.
        "--talent-gathers=0.04",
        // 2026-12-31 (RegionalSceneDirective.md §7, 4c): a label filling an opening place also hears other acts of the same kind and keeps the best.
        // Read on four 104-week seeds. Control: --launch-signing-ear=0.
        "--launch-signing-ear=1",
        // 2027-01-01 (RegionalSceneDirective.md §6, "When the coffeehouses came"): a coffeehouse opens Saturdays only until its town had a folk crowd.
        // Read on two 52-week seeds; 1961-63, when the second nights come, not run. Control: --no-early-coffeehouses.
        "--early-coffeehouses",
        // 2027-01-01 (TouringOnStageDirective.md): AI tours name their towns, and acts on the road play our rooms. Read on six 52-week seeds and one
        // decade: from about 1964 fees outgrow the clubs, and known names leave them for halls. Control: --no-touring-on-stage.
        "--touring-on-stage",
    };

    private static readonly string[] Profile = StatureFanbaseProfile
        .Where(flag => !ActDevelopmentAdditions.Select(Key).Contains(Key(flag))).Concat(ActDevelopmentAdditions).ToArray();

    /// <summary>True when the run writes a --save-world world (no continuation section) or loads a world without
    /// --continue-checkpoint. Systems whose session memory lives only in a checkpoint's continuation section refuse
    /// those; --checkpoint-world and --resume-world with --continue-checkpoint carry it.</summary>
    public static bool InterruptsSessionState(IEnumerable<string> arguments) {
        var args = (arguments ?? Array.Empty<string>()).ToArray();
        return args.Any(a => a.StartsWith("--save-world", StringComparison.Ordinal)) ||
            args.Any(a => a.StartsWith("--resume-world", StringComparison.Ordinal)) && !args.Contains("--continue-checkpoint");
    }

    public static string[] Get() => effective ??= Resolve(OS.GetCmdlineUserArgs(),
        !Engine.IsEditorHint() && DisplayServer.GetName() != "headless");

    // --no-X and --X share a key, so an explicit --no-X turns off a profile switch rather than clashing with it.
    private static string Key(string arg) {
        int split = arg.IndexOf('=');
        string key = split < 0 ? arg : arg[..split];
        return key.StartsWith("--no-", StringComparison.Ordinal) ? "--" + key[5..] : key;
    }

    internal static string[] Resolve(IEnumerable<string> arguments, bool ordinaryGame) {
        var args = (arguments ?? Array.Empty<string>()).ToArray();
        string[] switches = { DefaultSwitch, LegacySwitch, PreviousSwitch, MediaAtmosphereSwitch, StatureFanbaseSwitch };
        string[] selected = switches.Where(args.Contains).ToArray();
        if (selected.Length > 1)
            throw new ArgumentException("Choose one simulation profile.");
        string[] profile = selected.SingleOrDefault() switch {
            LegacySwitch => Array.Empty<string>(),
            PreviousSwitch => PreviousProfile,
            MediaAtmosphereSwitch => MediaAtmosphereProfile,
            StatureFanbaseSwitch => StatureFanbaseProfile,
            DefaultSwitch => Profile,
            _ => ordinaryGame ? Profile : Array.Empty<string>(),
        };
        // An explicit parameter replaces its profile value. Preserve duplicate explicit parameters
        // so the owning parser can reject them rather than silently choosing one.
        var explicitKeys = args.Select(Key).ToHashSet(StringComparer.Ordinal);
        // --disable-X does too. Kept as a clash, it made the owner refuse every argument, and the world started on bare defaults with no seed.
        explicitKeys.UnionWith(args.Select(Key).Where(k => k.StartsWith("--disable-", StringComparison.Ordinal)).Select(k => "--enable-" + k["--disable-".Length..]).ToArray());
        return profile.Where(flag => !explicitKeys.Contains(Key(flag))).Concat(args).ToArray();
    }
}
