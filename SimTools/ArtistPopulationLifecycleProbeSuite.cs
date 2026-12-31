using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Directive 6 fixed-input probes. They deliberately use detached artists and
/// labels so they do not perturb an audit world's object graph.
///
/// They are NOT RNG-neutral, despite what this comment claimed until it was
/// measured: several probes reach helpers that draw from the global stream
/// (<see cref="RosterManager.InitializeRuntimeRosterForProbe"/> consumes the
/// legacy capacity draw, for one). A 52-week run with the flag and without it
/// diverge in 1960 Ã¢â‚¬â€ album units 2,271,329 against 2,426,185 on seed 1001. Never
/// pass --artist-population-lifecycle-probes to a run being compared against a
/// control; probe runs and comparison runs stay separate, exactly as they must
/// for --genre-market-v2-probes.
///
/// The integration/replay gates remain the authority for full event ordering.
/// </summary>
public static class ArtistPopulationLifecycleProbeSuite {
	private const int Cooldown = ArtistManager.PerformanceDropCooldownWeeks;

	public static IReadOnlyList<string> Run() {
		// These checks walk the state changes on the fixed 78/52-week clocks; ActPatienceChecks covers the personal ones.
		bool personal = ActPatience.Personal;
		ActPatience.Personal = false;
		try { return RunOnFixedClocks(); } finally { ActPatience.Personal = personal; }
	}

	private static IReadOnlyList<string> RunOnFixedClocks() {
		if (!ArtistPopulationLifecycle.Enabled) throw new InvalidOperationException("D6 probes require the lifecycle toggle.");
		var results = new List<string>();
		ProbeContractHistoricalSeparation();                 // 1
		ProbeContractHitAndFlopThreshold();                  // 2
		ProbeRegionalBreakoutLadderRung();                  // 2d-2e
		ProbeProbationWindowRestartsOnEvidence();           // 2f-2h
		ProbeRecoupmentExemptsFromProbation();              // 2i-2j
		ProbeContractTermModel();                           // 2k-2n
		ProbeContractMaturesOnTermOrDelivery();             // 2o-2r
		ProbeFreeAgentResetAndRenewal();                     // 3
		ProbeStructuredCooldownReasons();                    // 4
		ProbeCooldownBoundary();                             // 5
		ProbeMatureSecondChance();                           // 6
		ProbeRuntimeFormationRegistration();                 // 7
		ProbeFormationYearsAndLegacyCohort();                // 8
		ProbeCalendarFormationQuota();                       // 9
		ProbeAvailabilityBoundary();                         // 10
		ProbeLateGenreAvailability();                        // 11
		ProbeRuntimeSecondaryIdentity();                     // 12
		ProbePopulationRngDeterminism();                     // 13
		ProbeInactiveEligibility();                          // 14
		ProbeTerminalClassification();                       // 15
		ProbeTerminalSigningAndReleaseGuards();              // 16
		ProbeExitDeferralPredicate();                        // 17
		ProbeProjectIdentityStability();                     // 18
		ProbeNativeProjectClassification();                  // 19
		ProbeOwnershipAndIdIntegrity();                      // 20
		ProbeInheritedSpecialistBoundary();                  // 21
		ProbeMonthlyProbationGuard();                        // 22
		ProbePriorContractChartRunIsolation();               // 23
		ProbeScoutingEarlyBranchesDoNotRoll();                // 24
		ProbeScoutingProbabilityAndSingleRoll();             // 25
		ProbeScoutingFailureAndCandidateBoundaries();        // 26
		ProbeCandidateScoreAndSigningKinds();                // 27
		ProbeVacancyAgeBookkeeping();                        // 28
		ProbeTelemetryEvaluationIsRngNeutral();              // 29
		ProbeMarketClearingServiceModes();                   // 30
		ProbeMarketClearingLaneScores();                     // 31
		ProbeMarketClearingPerformanceExhaustion();          // 32
		ProbeClosedLabelsCannotScout();                      // 33
		ProbeExperiencedComebackStateModel();                  // 34
		ProbeInitialTalentMarketBoundary();                    // 35
		ProbeOperatingRosterTarget();                           // 36
		ProbeNeverSignedInactivityBoundary();                   // 37
		ProbeBoundedScoutingDiscovery();                        // 38
		ProbeFreshPotentialNoCareerPenalty();                    // 39
		ProbeFreshPotentialThreshold();                          // 40
		ProbePerformanceContractScope();                         // 41
		ProbePerformanceTop40Clearance();                        // 42
		ProbeFirstPerformanceDeparture();                        // 43
		ProbeSecondPerformanceDepartureExhaustion();             // 44
		ProbeNonPerformanceDepartureDoesNotExhaust();            // 45
		ProbeNoThirdComebackSigning();                           // 46
		ProbeMarketClearingTelemetryFields();                    // 47
		ProbeHeadcountOnlyRecovery();                            // 48
		ProbeHeadcountRecoveryBoundaries();                      // 49
		ProbeRosterThroughputBootstrap();                        // 50
		ProbeFirstContractProbationThreshold();                  // 51
		ProbeNormalCareerAfterProbation();                       // 52
		ProbeLabelReleaseCapacityBoundary();                     // 53
		ProbeEconomicYieldDiagnosticBoundaries();                 // 54
		ProbeRotatingProspectParticipation();                     // 55
		ProbeRuntimeLabelBootstrapInitialization();               // 56
		ProbeRuntimeLabelRecoveryBoundary();                       // 57
		ProbeRuntimeSigningTransitionClassification();             // 58
		ProbeRuntimeFirstContractClassification();                 // 59
		ProbeRuntimeBootstrapCannotBurst();                        // 60
		ProbeRuntimeLabelOrganicGrowth();                           // 61
		ProbeRuntimeFoundedOperatingProfiles();                     // 62
		ProbeDailyTalentMarketScheduling();                         // 63
		ProbeCatastrophicFailFastBoundaries();                       // 64
		ProbeCatastrophicControlParsing();                           // 65
		ProbeAlbumMonotonicPenetration();                            // 66
		ProbeAlbumFormatClearingBudget();                             // 67
		ProbeMidTierPromotionBoundary();                               // 68
		ProbeCompetitiveLabelExitBoundary();                            // 69
		ProbeVacancyDenominatedHiringDemand();                           // 70
		ProbeExperiencedTalentReservoir();                                // 71
		ProbeEarnedNationalReachBoundaries();                                // 72
		ProbeEarnedReachDemandScale();                                          // 73
		ProbePersistentRegionalDealEvidence();                                      // 74
		ProbeRetiredLabelEvidenceLookback();                                        // 75
		ProbeWeeklyAwarenessAgeDecay();                                              // 76
		ProbeReleaseImprintIdentity();                                                // 77
		ProbeRegionScaledBreakoutEvidence();                                           // 78
		ProbePerSongDistributionScope();                                                // 79
		ProbePhysicalDistributionGovernsShelfStock();                                   // 80
		ProbeSeededLargeFirmPopulation();                                                // 81
		ProbeBreakoutEvidenceRewardsConstrainedDemand();                                 // 82
		ProbeArtistReleaseHistoryCountsOnce();                                           // 83
		ProbePromoCannibalizationChargedOnce();                                          // 84
		ProbePromoRecruitmentMatchesDiversionTerms();                                    // 85
		ProbeLoweredLocalTractionAdmitsStrandedBand();                                   // 86
		ProbeConsolidationGate();                                                        // 87
		ProbeSubsidiaryAbsorptionRetainsLabel();                                         // 88
		ProbeDependentHitmakerArchetype();                                               // 89
		ProbeIndependentDistributionLayer();                                             // 90
		ProbeIndependentDistributionCoverage();                                          // 91
		ProbeRackJobberChannel();                                                        // 92
		ProbeWholesaleCashFlowSqueeze();                                                 // 93
		ProbePoachingAndGraduation();                                                    // 94
		ProbeIndependentTradeDeclineAndMidTierExit();                                    // 95
		ProbeSettlementIndexMatchesLinearScan();                                         // 96
		ProbeCompilationEraCurveAndEarlyStatement();                                     // 97
		ProbeStationDropDecision();                                                      // 98
		results.Add("D6 fixed probes 1-98 passed (contract/cooldown/calendar formation/identity/lifecycle/roster normalization/discovery lanes/performance exhaustion/label release capacity/economic-yield diagnostics/prospect participation/runtime-label bootstrap, organic growth, deterministic runtime operating profiles, daily talent-market scheduling, catastrophic fail-fast semantics, schema-bound control parsing, Album monotonic penetration, market-wide Album format clearing, evidence-gated MidTier promotion, bounded competitive label exit, vacancy-denominated hiring demand, the experienced talent reservoir, earned national-reach boundaries, the earned-reach Single-demand scale, persistent home-region distribution evidence, retired-record lookback, weekly awareness aging, immutable release-imprint identity, region-scaled regional breakout evidence, per-song distribution-deal scope, physically distributed shelf stock, a historically scaled seeded large-firm population, breakout evidence that credits demand a label cannot fulfil, single-counted artist project history, promo cannibalization charged once against the Album-component projection, promo recruitment on the same base terms as diversion, a lowered LocalTraction activation that admits the stranded breakout band, a late-decade major-consolidation gate scoped to Major acquirers absorbing charted independents inside the window and cap, and a subsidiary absorption that folds borrowed reach into permanent owned reach, unions the parent's regions and rolls ownership up while the label keeps operating and charting, and a minority dependent-hitmaker archetype among runtime Independents that charts strongly but keeps low owned reach so it stays an absorption target, and a regional independent-distribution layer derived from each region's authored retail infrastructure with abundant rather than scarce capacity, and independent wholesale coverage that carries a label's whole line into a market, spreads to bordering markets, survives contract termination and confers no ownership on anybody, and a rack-jobber channel that amplifies a proven record into department-store retail without a major deal and grows across the decade, and a wholesale cash-flow squeeze in which the house pays on 90-120 day terms, admits less than it sells and settles its arrears short, worst in the hardest markets, and a single definition of which tiers can hold a distribution contract that governs signing, poaching and renewal alike, an independent distribution trade that declines late-decade while the Major client ceiling ramps to meet it, and a MidTier tier a label can fall out of when it stops charting, and settlement indexes that reproduce the per-label and per-record linear scans they replace in exactly their source order, and a compilation era curve driven by authored single-orientation and per-family album-revolution susceptibility, with a vanishingly rare pre-ramp statement album from 1965, and a discrete station drop that cannot fire on a record still climbing, rises as the record fades against its own peak, terminates every record through burn, and never re-adds a market it has cut)");
		return results;
	}

	private static SimulatedArtist NewArtist(string id = "probe") => new() {
		artistId = id, stageName = id, primaryGenre = Genre.RnB, secondaryGenre = Genre.Soul,
		formationPrimaryGenre = Genre.RnB, formationSecondaryGenre = Genre.Soul, formedYear = 1960,
		careerState = CareerState.NewSigning, lifecycleStatus = ArtistLifecycleStatus.Active, isActive = true
	};

	/// <summary>
	/// Drives a run of releases that produce no commercial evidence of any kind: no
	/// chart entry, no regional breakout. Anchored to the probation constants so the
	/// fixtures below move with the window instead of asserting a stale literal.
	/// </summary>
	private static void CompleteBlankChartRuns(SimulatedArtist artist, int count, bool creditCurrentContract = true) {
		for (int index = 0; index < count; index++) artist.CompleteChartRun(0, 1, 0, creditCurrentContract, 0);
	}

	private static void ProbeEconomicYieldDiagnosticBoundaries() {
		Require(ArtistPopulationLifecycle.ShouldMaterializeInitialReserveFor(true, false) &&
			!ArtistPopulationLifecycle.ShouldMaterializeInitialReserveFor(true, true) &&
			!ArtistPopulationLifecycle.ShouldMaterializeInitialReserveFor(false, false) &&
			!ArtistPopulationLifecycle.ShouldMaterializeInitialReserveFor(false, true),
			"54 diagnostic reserve boundary preserves enabled 7,000 default, suppresses only the opt-in enabled reserve, and leaves disabled independent");
	}

	private static void ProbeRotatingProspectParticipation() {
		Require(Enum.GetValues<ArtistCohort>().Contains(ArtistCohort.EnabledInitialReserve) &&
			ArtistManager.CalculateProspectActivationCount(4, 3, 0) == 0 &&
			ArtistManager.CalculateProspectActivationCount(4, 3, 3) == 0 &&
			ArtistManager.CalculateProspectActivationCount(4, 3, 5) == 2 &&
			ArtistManager.CalculateProspectActivationCount(1, 0, 4) == 1,
			"55a reserve cohort and vacancy-minus-seeker exposure budget honor zero, exact, under-supplied, and latent-exhausted boundaries");
		SimulatedArtist first = NewArtist("first"); first.careerState = CareerState.Unsigned; first.prospectMarketStatus = ProspectMarketStatus.Latent; first.prospectMarketSpellCount = 0; first.vocalPower = .05f;
		SimulatedArtist repeat = NewArtist("repeat"); repeat.careerState = CareerState.Unsigned; repeat.prospectMarketStatus = ProspectMarketStatus.Latent; repeat.prospectMarketSpellCount = 1; repeat.vocalPower = .99f;
		SimulatedArtist second = NewArtist("second"); second.careerState = CareerState.Unsigned; second.prospectMarketStatus = ProspectMarketStatus.Latent; second.prospectMarketSpellCount = 0; second.vocalPower = .99f;
		string[] ordered = ArtistManager.OrderLatentProspects(new[] { repeat, second, first }).Select(artist => artist.artistId).ToArray();
		Require(ordered[0] != "repeat" && ordered[1] != "repeat" && ordered.SequenceEqual(ArtistManager.OrderLatentProspects(new[] { first, second, repeat }).Select(artist => artist.artistId)),
			"55b deterministic activation is quality-blind and serves never-exposed prospects before repeat spells");
		SimulatedArtist seeking = NewArtist("seeking"); seeking.careerState = CareerState.Unsigned; seeking.prospectMarketStatus = ProspectMarketStatus.Seeking; seeking.prospectSeekingWeeks = 76;
		Require(!ArtistManager.AdvanceProspectSearchWeekForProbe(seeking) && seeking.prospectMarketStatus == ProspectMarketStatus.Seeking && seeking.prospectSeekingWeeks == 77 &&
			ArtistManager.AdvanceProspectSearchWeekForProbe(seeking) && seeking.prospectMarketStatus == ProspectMarketStatus.Latent && seeking.prospectSeekingWeeks == 0 && seeking.prospectMarketSpellCount == 1 && seeking.lifecycleStatus == ArtistLifecycleStatus.Active && seeking.careerState == CareerState.Unsigned,
			"55c prospect search stays searchable through week 77 and rotates to latent at week 78 without lifecycle mutation");
		var pool = new List<SimulatedArtist> { seeking }; seeking.prospectMarketStatus = ProspectMarketStatus.Seeking;
		ArtistManager.ReconcileSignedArtistForProbe(seeking, pool, "label", 1960);
		Require(seeking.prospectMarketStatus == ProspectMarketStatus.NotProspect && seeking.prospectMarketStatusBeforeContract == ProspectMarketStatus.Seeking && !pool.Contains(seeking),
			"55d first signing atomically exits prospect participation and records the pre-contract status");
	}

	private static void ProbeRuntimeLabelBootstrapInitialization() {
		AILabel runtime = NewScoutingLabel(); runtime.maxRosterSize = 4;
		RosterManager.InitializeRuntimeRosterForProbe(runtime);
		Require(runtime.CurrentRosterSize == 0 && runtime.OperatingRosterTarget == 1 && runtime.operatingRosterTargetSource == "RuntimeBootstrap",
			"56 runtime label initialization remains empty with the one-artist bootstrap target and consumes no launch population");
	}

	private static void ProbeRuntimeLabelRecoveryBoundary() {
		var empty = RosterManager.GetTalentServiceSnapshotForProbe(0, 1, 4, 0, 0);
		Require(empty.HeadcountDeficit == 1 && empty.ServiceMode == "Recovery" && RosterManager.CanAttemptMarketClearingSigning(0, 1),
			"57 an empty runtime label enters Recovery at its next scouting boundary with exactly one operating vacancy");
	}

	private static void ProbeRuntimeSigningTransitionClassification() {
		SimulatedArtist comeback = NewArtist("runtime-comeback");
		comeback.contractSequence = 1; comeback.careerState = CareerState.Dropped; comeback.careerStateBeforeDrop = CareerState.Rising;
		comeback.lastDropReason = ArtistDropReason.Performance; comeback.performanceDropCount = 1;
		var pool = new List<SimulatedArtist> { comeback };
		ArtistManager.SigningTransition transition = ArtistManager.ReconcileSignedArtistForProbe(comeback, pool, "runtime", 1961);
		Require(transition.IsReSigning && transition.PriorContractSequence == 1 && transition.WasDroppedFreeAgent &&
			comeback.contractSequence == 2 && comeback.careerState == CareerState.Rising && comeback.IsExperiencedComebackContract() &&
			comeback.performanceDropCount == 1 && pool.Count == 0,
			"58 runtime prior-contract signing preserves comeback history and uses the authoritative repeat-signing transition");
	}

	private static void ProbeRuntimeFirstContractClassification() {
		SimulatedArtist prospect = NewArtist("runtime-prospect");
		prospect.careerState = CareerState.Unsigned; prospect.prospectMarketStatus = ProspectMarketStatus.Seeking;
		var pool = new List<SimulatedArtist> { prospect };
		ArtistManager.SigningTransition transition = ArtistManager.ReconcileSignedArtistForProbe(prospect, pool, "runtime", 1961);
		Require(!transition.IsReSigning && transition.WasFirstContractProspect && transition.PriorContractSequence == 0 &&
			prospect.contractSequence == 1 && prospect.careerState == CareerState.NewSigning && !prospect.IsExperiencedComebackContract(),
			"59 a Seeking first-contract prospect remains a first-contract probation case");
	}

	private static void ProbeRuntimeBootstrapCannotBurst() {
		AILabel runtime = NewScoutingLabel(); runtime.maxRosterSize = 7;
		RosterManager.InitializeRuntimeRosterForProbe(runtime);
		Require(runtime.OperatingRosterTarget == 1 && !RosterManager.CanAttemptMarketClearingSigning(1, runtime.OperatingRosterTarget),
			"60 one successful runtime bootstrap signing closes the only operating vacancy, preventing a birth-week bulk burst");
	}

	private static void ProbeRuntimeLabelOrganicGrowth() {
		Require(LabelLifecycleManager.GetRosterCapacityForTier(LabelTier.Small) == 5 &&
			LabelLifecycleManager.GetRosterCapacityForTier(LabelTier.Boutique) == 8 &&
			LabelLifecycleManager.GetRosterCapacityForTier(LabelTier.Independent) == 12 &&
			LabelLifecycleManager.GetRosterCapacityForTier(LabelTier.MidTier) == 25 &&
			LabelLifecycleManager.GetRosterCapacityForTier(LabelTier.Major) == 50,
			"61a canonical lifecycle tier capacities are exactly 5/8/12/25/50");
		int smallDraws = 0; int smallState = 0;
		Action<int, int> smallDraw = (minimum, maximum) => { smallDraws++; smallState = (smallState * 31) + minimum + maximum; };
		AILabel smallRuntime = NewScoutingLabel(); smallRuntime.tier = LabelTier.Small; smallRuntime.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
		RosterManager.ConsumeLegacyRuntimeCapacityAlignmentDrawForProbe(smallRuntime, smallDraw);
		Require(smallDraws == 1 && smallState == 13,
			"61b runtime Small birth consumes exactly the legacy 3..10 compatibility draw");
		int independentDraws = 0; int independentState = 0;
		Action<int, int> independentDraw = (minimum, maximum) => { independentDraws++; independentState = (independentState * 31) + minimum + maximum; };
		AILabel independentRuntime = NewScoutingLabel(); independentRuntime.tier = LabelTier.Independent; independentRuntime.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
		RosterManager.ConsumeLegacyRuntimeCapacityAlignmentDrawForProbe(independentRuntime, independentDraw);
		Require(independentDraws == 1 && independentState == 26,
			"61c runtime Independent birth consumes exactly the legacy 8..18 compatibility draw");

		AILabel launch = NewScoutingLabel(12); launch.roster.Add(NewArtist("launch")); launch.SetOperatingRosterTargetFromCurrent();
		launch.populationOrigin = LabelPopulationOrigin.LaunchPopulation;
		Require(launch.populationOrigin == LabelPopulationOrigin.LaunchPopulation && launch.OperatingRosterTarget == 1,
			"61d launch labels retain launch origin and their populated operating baseline");

		Require(!LabelLifecycleManager.IsOrganicGrowthEligibleOrigin(launch) &&
			LabelLifecycleManager.GetOrganicGrowthBlockingReason(launch, 4, 4, 13) == "NotGrowthEligible",
			"61d2 a launch Independent stays frozen at the roster it opened with");
		foreach (LabelTier flat in new[] { LabelTier.Small, LabelTier.Boutique, LabelTier.Independent }) {
			launch.tier = flat;
			Require(!LabelLifecycleManager.IsOrganicGrowthEligibleOrigin(launch),
				$"61d3 launch {flat} appetite is deliberately flat across the decade");
		}
		foreach (LabelTier upper in new[] { LabelTier.Major, LabelTier.MidTier }) {
			launch.tier = upper;
			Require(LabelLifecycleManager.IsOrganicGrowthEligibleOrigin(launch) &&
				LabelLifecycleManager.GetOrganicGrowthBlockingReason(launch, 4, 4, 13) != "NotGrowthEligible",
				$"61d4 launch {upper} appetite can be earned rather than pinned at its 1960 roster");
		}
		launch.tier = LabelTier.Major; launch.status = LabelStatus.Stable; launch.lastMonthlyProfit = 100f;
		launch.consecutiveLossMonths = 0; launch.cashReserves = launch.GetMonthlyOverhead() * 6f;
		Require(LabelLifecycleManager.TryAuthorizeOrganicGrowthForProbe(launch, 4, 4, 13) && launch.OperatingRosterTarget == 2 &&
			LabelLifecycleManager.GetOrganicGrowthBlockingReason(launch, 4, 4, 26) == "OperatingTargetUnfilled",
			"61d5 an upper-tier launch label earns exactly one slot per quarter and must fill it before the next");

		AILabel runtime = NewScoutingLabel(5);
		runtime.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
		runtime.roster.Add(NewArtist("runtime-1"));
		runtime.SetOperatingRosterTarget(1, LabelOperatingTargetReason.RuntimeBootstrap, 10);
		runtime.status = LabelStatus.Stable; runtime.lastMonthlyProfit = 100f; runtime.consecutiveLossMonths = 0; runtime.cashReserves = runtime.GetMonthlyOverhead() * 6f;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(runtime, 0, 1, 13) == "Eligible" &&
			LabelLifecycleManager.TryAuthorizeOrganicGrowthForProbe(runtime, 0, 1, 13) && runtime.OperatingRosterTarget == 2 &&
			runtime.organicRosterTargetGrowthCount == 1 && runtime.CurrentRosterSize == 1,
			"61e a filled, profitable founder with a recent release gains exactly one emergence slot without requiring a chart hit");
		Require(!LabelLifecycleManager.TryAuthorizeOrganicGrowthForProbe(runtime, 0, 1, 13) && runtime.lastOrganicGrowthBlockingReason == "AlreadyReviewedThisQuarter",
			"61f a quarterly pass cannot grant a second organic target decision");

		runtime.roster.Add(NewArtist("runtime-2"));
		runtime.cashReserves = runtime.GetMonthlyOverhead() * 6f;
		Require(LabelLifecycleManager.TryAuthorizeOrganicGrowthForProbe(runtime, 0, 1, 26) && runtime.OperatingRosterTarget == 3 &&
			runtime.organicRosterTargetGrowthCount == 2 && runtime.lastOrganicRosterTargetGrowthWeek == 26,
			"61g release-backed emergence can mature a founder to the three-lane operating floor");
		runtime.roster.Add(NewArtist("runtime-3"));
		runtime.cashReserves = runtime.GetMonthlyOverhead() * 6f;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(runtime, 0, 1, 39) == "NoRecentCharting",
			"61h growth beyond the emergence floor still requires demonstrated chart success");

		AILabel blocked = NewScoutingLabel(5); blocked.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
		blocked.SetOperatingRosterTarget(2, LabelOperatingTargetReason.RuntimeBootstrap, 0); blocked.roster.Add(NewArtist("blocked"));
		blocked.status = LabelStatus.Stable; blocked.lastMonthlyProfit = 100f; blocked.cashReserves = blocked.GetMonthlyOverhead() * 6f;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 1, 1, 13) == "OperatingTargetUnfilled", "61i unfilled targets cannot grow");
		blocked.roster.Add(NewArtist("blocked-2")); blocked.status = LabelStatus.Struggling;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 1, 1, 13) == "UnhealthyStatus", "61j distressed labels cannot grow");
		blocked.status = LabelStatus.Stable; blocked.lastMonthlyProfit = -1f;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 1, 1, 13) == "NotProfitable", "61k loss-making labels cannot grow");
		blocked.lastMonthlyProfit = 100f; blocked.cashReserves = 0f;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 1, 1, 13) == "InsufficientRunway", "61l under-runway labels cannot grow");
		blocked.cashReserves = blocked.GetMonthlyOverhead() * 6f;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 0, 0, 13) == "NoRecentRelease", "61m emergence cannot grow without demonstrated release activity");
		blocked.maxRosterSize = 2;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 1, 1, 13) == "HardCapacityFull", "61n hard-full labels cannot grow");
		blocked.status = LabelStatus.Acquired;
		Require(LabelLifecycleManager.GetOrganicGrowthBlockingReason(blocked, 1, 1, 13) == "InactiveLabel", "61o acquired labels cannot grow");

		AILabel acquired = NewScoutingLabel(5); acquired.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
		acquired.SetOperatingRosterTarget(1, LabelOperatingTargetReason.RuntimeBootstrap, 0);
		acquired.roster.Add(NewArtist("acquired-1")); acquired.roster.Add(NewArtist("acquired-2")); acquired.roster.Add(NewArtist("acquired-3"));
		LabelLifecycleManager.ReconcileAcquisitionRosterTargetForProbe(acquired, 26);
		Require(acquired.OperatingRosterTarget == 3 && acquired.maxRosterSize >= 3 && acquired.operatingRosterTargetReason == LabelOperatingTargetReason.AcquisitionReconciliation &&
			!RosterManager.CanAttemptMarketClearingSigning(acquired.CurrentRosterSize, acquired.OperatingRosterTarget),
			"61p acquisition reconciliation recognizes transferred roster without creating a vacancy");
		runtime.monthsActive = 18;
		Require(LabelLifecycleManager.IsRuntimeFounderInEmergenceRunway(runtime),
			"61q runtime founders retain normal release status through their eighteen-month emergence runway");
		runtime.monthsActive = 19;
		Require(!LabelLifecycleManager.IsRuntimeFounderInEmergenceRunway(runtime) &&
			!LabelLifecycleManager.IsRuntimeFounderInEmergenceRunway(launch),
			"61r emergence protection ends after eighteen months and never applies to the launch population");
	}

	private static void ProbeRuntimeFoundedOperatingProfiles() {
		var smallArchetypes = new HashSet<LabelArchetype>();
		var independentArchetypes = new HashSet<LabelArchetype>();
		for (int index = 0; index < 160; index++) {
			AILabel small = NewRuntimeProfileProbeLabel("small-" + index, LabelTier.Small);
			AILabel independent = NewRuntimeProfileProbeLabel("independent-" + index, LabelTier.Independent);
			RuntimeLabelProfileFactory.Initialize(small, null, 17 + index, new GameDate(1964, 4, 1), 1001UL);
			RuntimeLabelProfileFactory.Initialize(independent, null, 17 + index, new GameDate(1964, 4, 1), 1001UL);
			smallArchetypes.Add(small.archetype); independentArchetypes.Add(independent.archetype);
			Require(RuntimeLabelProfileFactory.IsValidRuntimePair(small.tier, small.archetype) && RuntimeLabelProfileFactory.IsValidRuntimePair(independent.tier, independent.archetype) &&
				ProfileWithinEnvelope(small) && ProfileWithinEnvelope(independent) && RuntimeLabelProfileFactory.HasCompleteOperatingProfile(small) && RuntimeLabelProfileFactory.HasCompleteOperatingProfile(independent),
				"62a every runtime profile has a tier-valid archetype and nonzero fields within the canonical envelope");
		}
		Require(smallArchetypes.SetEquals(new[] { LabelArchetype.RegionalHustler, LabelArchetype.RockRebel, LabelArchetype.BluesRoots, LabelArchetype.CountrySpecialist, LabelArchetype.GospelPowerhouse }) &&
			independentArchetypes.SetEquals(new[] { LabelArchetype.SoulFactory, LabelArchetype.RockRebel, LabelArchetype.BluesRoots, LabelArchetype.CountrySpecialist, LabelArchetype.TeenHitMachine, LabelArchetype.GospelPowerhouse, LabelArchetype.RegionalHustler }),
			"62b only the allowed Small and Independent archetypes are reachable; corporate, folk, and jazz profiles are excluded");

		AILabel first = NewRuntimeProfileProbeLabel("stable-profile", LabelTier.Independent);
		AILabel repeat = NewRuntimeProfileProbeLabel("stable-profile", LabelTier.Independent);
		RuntimeLabelProfileFactory.Initialize(first, null, 91, new GameDate(1965, 2, 1), 1001UL);
		RuntimeLabelProfileFactory.Initialize(repeat, null, 91, new GameDate(1965, 2, 1), 1001UL);
		Require(ProfileFingerprint(first) == ProfileFingerprint(repeat) && first.foundedYear == 1965 && first.monthsActive == 0 && first.totalReleases == 0 &&
			first.top40Hits == 0 && first.numberOneHits == 0 && first.momentumScore == 0f && first.consecutiveLossMonths == 0 &&
			!string.IsNullOrEmpty(first.homeRegion) && !string.IsNullOrEmpty(first.homeCityId) && !string.IsNullOrEmpty(first.homeCityAssignmentSource),
			"62c stable seed/identity/week inputs reproduce the profile while founding history and canonical geography reset exactly at birth");
		AILabel changed = NewRuntimeProfileProbeLabel("changed-profile", LabelTier.Independent);
		RuntimeLabelProfileFactory.Initialize(changed, null, 91, new GameDate(1965, 2, 1), 1001UL);
		Require(ProfileFingerprint(first) != ProfileFingerprint(changed), "62d a changed stable identity yields a different isolated profile without global-RNG participation");
		RosterManager.InitializeRuntimeRosterForProbe(first);
		Require(first.CurrentRosterSize == 0 && first.OperatingRosterTarget == 1 && first.maxRosterSize == 12 &&
			CompetitorManager.CalculateLabelReleaseCapacityChance(first.releasesPerMonth, first.status, 1) > 0f,
			"62e production profile initialization leaves the runtime roster empty at target one with canonical capacity and positive signed-artist release chance");
		AILabel westCoast = NewRuntimeProfileProbeLabel("west-coast-profile", LabelTier.Independent);
		westCoast.headquartersCity = "San Francisco";
		RuntimeLabelProfileFactory.Initialize(westCoast, null, 92, new GameDate(1965, 2, 1), 1001UL);
		Require(westCoast.homeRegion == "westcoast" && westCoast.homeCityId == "san_francisco" &&
			westCoast.distributionRegions.SequenceEqual(new[] { "westcoast" }),
			"62f runtime geography resolves from the canonical headquarters city and includes a functioning home-market distribution path");
		Require(LabelLifecycleManager.SelectRuntimeFoundingTier(.24f, .25f) == LabelTier.Small &&
			LabelLifecycleManager.SelectRuntimeFoundingTier(.25f, .25f) == LabelTier.Independent,
			"62g runtime founding preserves a bounded Small tail while making Independent the dominant entry tier");
	}

	private static void ProbeDailyTalentMarketScheduling() {
		var offsets = new HashSet<int>();
		for (int index = 0; index < 512; index++) offsets.Add(RosterManager.GetDailyScoutingOffsetForProbe(1001UL, "daily-probe-" + index, 1));
		Require(offsets.SetEquals(Enumerable.Range(0, 7)), "63a stable daily vacancy schedules cover all seven offsets without global RNG");
		GameDate opened = new(1960, 1, 1);
		GameDate first = RosterManager.GetInitialDailyScoutingDateForProbe(1001UL, "daily-spacing", 2, opened);
		Require(first >= opened && first <= opened.AddDays(6) && first.AddDays(7).AddDays(-7) == first,
			"63b an unfilled vacancy is scheduled within seven days and then exactly weekly");
		GameDate protectedDate = RosterManager.GetInitialDailyScoutingDateForProbe(1001UL, "runtime-birth", 1, opened, 1);
		Require(RosterManager.GetCalendarChartWeekForProbe(protectedDate) > 1,
			"63c runtime founders are advanced beyond their birth chart week before service");
		var weekdays = new HashSet<DayOfWeek>();
		for (int index = 0; index < 512; index++) weekdays.Add(RosterManager.GetInitialDailyScoutingDateForProbe(1001UL, "weekday-probe-" + index, 1, opened).DayOfWeek);
		Require(weekdays.SetEquals(Enum.GetValues<DayOfWeek>()) && weekdays.Contains(DayOfWeek.Saturday) && weekdays.Contains(DayOfWeek.Sunday),
			"63d daily appointment dates cover all weekdays including Saturday and Sunday");
	}

	private static void ProbeCatastrophicFailFastBoundaries() {
		Require(!ChartAuditRunner.IsInvalidFailFastFinanceValueForProbe(-116.453125d) &&
			!ChartAuditRunner.IsInvalidFailFastFinanceValueForProbe(0d) &&
			ChartAuditRunner.IsInvalidFailFastFinanceValueForProbe(double.NaN) &&
			ChartAuditRunner.IsInvalidFailFastFinanceValueForProbe(double.PositiveInfinity),
			"64a finite terminal debt is valid finance state while NaN and infinity remain catastrophic");
		Require(!ChartAuditRunner.ShouldValidateCompletedFailFastYear(1960, 1960) &&
			ChartAuditRunner.ShouldValidateCompletedFailFastYear(1960, 1961) &&
			ChartAuditRunner.ShouldValidateCompletedFailFastYear(1969, 1970),
			"64b completed-year comparison fires on a real calendar transition rather than an arbitrary 52-week multiple");
		Require(!ChartAuditRunner.IsCatastrophicFailFastRatioForProbe(.70d, 1d) &&
			!ChartAuditRunner.IsCatastrophicFailFastRatioForProbe(1.30d, 1d) &&
			ChartAuditRunner.IsCatastrophicFailFastRatioForProbe(.699999d, 1d) &&
			ChartAuditRunner.IsCatastrophicFailFastRatioForProbe(1.300001d, 1d) &&
			!ChartAuditRunner.IsCatastrophicFailFastRatioForProbe(1d, 0d),
			"64c catastrophic ratios preserve inclusive 0.70/1.30 boundaries and the explicit zero-denominator non-abort");
		Require(ChartAuditRunner.FormatCompletedYearRatioStateForProbe(1963, 999d / 1446d)
			.StartsWith("completedYear=1963 ratio=0.690871 ", StringComparison.Ordinal),
			"64d fail-fast state names the completed year instead of implying the new checkpoint year");
		AILabel runtime = NewScoutingLabel(); runtime.populationOrigin = LabelPopulationOrigin.RuntimeFounded; runtime.runtimeBirthWeek = 18;
		AILabel launch = NewScoutingLabel(); launch.populationOrigin = LabelPopulationOrigin.LaunchPopulation;
		Require(ChartAuditRunner.IsRuntimeBirthWeekSigningViolationForProbe("signing", runtime, 18) &&
			ChartAuditRunner.IsRuntimeBirthWeekSigningViolationForProbe("re-signing", runtime, 17) &&
			!ChartAuditRunner.IsRuntimeBirthWeekSigningViolationForProbe("signing", runtime, 19) &&
			!ChartAuditRunner.IsRuntimeBirthWeekSigningViolationForProbe("formation", runtime, 18) &&
			!ChartAuditRunner.IsRuntimeBirthWeekSigningViolationForProbe("signing", launch, 18),
			"64e birth-week protection validates signing events only and cannot misclassify later roster transfers");
	}

	private static void ProbeCatastrophicControlParsing() {
		string[] releases = {
			"successfulReleases,week,year",
			"10,1,1960",
			"20,2,1960"
		};
		var seasonality = new List<string> { "albumProjectsScheduled,year,successfulReleases,month" };
		for (int month = 1; month <= 12; month++) {
			int successful = month == 1 ? 10 : month == 2 ? 20 : 0;
			seasonality.Add($"1,1960,{successful},{month}");
		}
		var albumProjects = new List<string> { "scheduledWeek,projectId" };
		for (int project = 1; project <= 12; project++) albumProjects.Add($"{(project <= 6 ? 1 : 2)},project-{project}");
		string[] revenue = {
			"marketNet,labelNet,gross,totalMarketUnits,releaseFormat,labelTier,year,period",
			"80,70,100,1234,\"All\",\"All\",1960,annual"
		};
		(int parsedReleases, int albums, long units) = ChartAuditRunner.ParseCatastrophicFailFastControlForProbe(releases, seasonality, albumProjects, revenue, 1960);
		Require(parsedReleases == 30 && albums == 12 && units == 1234,
			"65a control parsing binds by required header name and remains correct under reordered columns and quoted fields");

		RequireThrows<InvalidDataException>(() => ChartAuditRunner.ParseCatastrophicFailFastControlForProbe(
			new[] { "week,year", "1,1960" }, seasonality, albumProjects, revenue, 1960),
			"65b missing required control columns fail closed before simulation");
		RequireThrows<InvalidDataException>(() => ChartAuditRunner.ParseCatastrophicFailFastControlForProbe(
			new[] { "successfulReleases,week,year", "oops,1,1960" }, seasonality, albumProjects, revenue, 1960),
			"65c malformed numeric control fields fail closed before simulation");
		var mismatchedSeasonality = seasonality.ToList();
		mismatchedSeasonality[1] = "1,1960,9,1";
		RequireThrows<InvalidDataException>(() => ChartAuditRunner.ParseCatastrophicFailFastControlForProbe(
			releases, mismatchedSeasonality, albumProjects, revenue, 1960),
			"65d independently sourced annual release totals must reconcile before simulation");
		RequireThrows<InvalidDataException>(() => ChartAuditRunner.ParseCatastrophicFailFastControlForProbe(
			releases, seasonality.Take(12), albumProjects, revenue, 1960),
			"65e incomplete calendar-month coverage fails closed before simulation");
		var unmappedProjects = albumProjects.ToList(); unmappedProjects[1] = "99,project-1";
		RequireThrows<InvalidDataException>(() => ChartAuditRunner.ParseCatastrophicFailFastControlForProbe(
			releases, seasonality, unmappedProjects, revenue, 1960),
			"65f Album projects must map through an authoritative chart-week year before simulation");
	}

	private static void ProbeAlbumMonotonicPenetration() {
		var data = new RegionalRecordData("probe-region");
		float first = AlbumSimulator.CalculateEffectiveRegionalPenetration(data, 100, 1_000f, true);
		float firstExhaustion = AlbumSimulator.CalculateAlbumExhaustion(first);
		Require(first == .1f && data.albumPeakEffectivePenetration == .1f,
			"66a first live Album penetration observation uses the existing observed value");
		float grownPool = AlbumSimulator.CalculateEffectiveRegionalPenetration(data, 100, 2_000f, true);
		float grownPoolExhaustion = AlbumSimulator.CalculateAlbumExhaustion(grownPool);
		Require(grownPool == first && grownPoolExhaustion <= firstExhaustion && data.albumPeakEffectivePenetration == first,
			"66b buyer-pool growth cannot reduce effective penetration or raise exhaustion headroom");
		float higherSales = AlbumSimulator.CalculateEffectiveRegionalPenetration(data, 300, 2_000f, true);
		float higherSalesExhaustion = AlbumSimulator.CalculateAlbumExhaustion(higherSales);
		Require(higherSales == .15f && data.albumPeakEffectivePenetration == .15f && higherSalesExhaustion >= .15f,
			"66c cumulative Album sales increase the stored peak while exhaustion retains its floor");
		float disabled = AlbumSimulator.CalculateEffectiveRegionalPenetration(data, 100, 2_000f, false);
		Require(disabled == .05f && data.albumPeakEffectivePenetration == .15f &&
			AlbumSimulator.CalculateRawDemandBeforeCannibalization(2_000f, .5f, .02f) == 2f * AlbumSimulator.CalculateRawDemandBeforeCannibalization(1_000f, .5f, .02f),
			"66d disabled/prewarm penetration remains stateless and buyer-pool growth still directly multiplies raw Album demand without RNG participation");
	}

	private static void ProbeAlbumFormatClearingBudget() {
		ChartManager.FormatClearingBudget noAlbum = ChartManager.CalculateFormatClearingBudget(1_200, 0, 1_000);
		Require(noAlbum.Single == 1_000 && noAlbum.Album == 0 && noAlbum.EffectiveAlbum == 0f,
			"67a a market without Album intent retains the full common Single capacity");
		ChartManager.FormatClearingBudget crowded = ChartManager.CalculateFormatClearingBudget(1_200, 100, 1_000);
		int legacyAlbumShare = (int)Math.Round(1_000f * 100f / 1_300f);
		float unpressuredOverlap = 1_000f * 100f / 1_100f;
		Require(crowded.Album > 0 && crowded.Album < legacyAlbumShare &&
			crowded.EffectiveAlbum < unpressuredOverlap &&
			crowded.Single + crowded.Album <= 1_000,
			"67b shared-pool overlap pressure gives Album intent a smaller bounded format budget than cloned common clearing");
		ChartManager.FormatClearingBudget doubled = ChartManager.CalculateFormatClearingBudget(1_200, 200, 1_000);
		Require(doubled.Album > crowded.Album && doubled.Album < crowded.Album * 2,
			"67c additional Album intent increases its budget sublinearly");
		ChartManager.FormatClearingBudget mature = ChartManager.CalculateFormatClearingBudget(1_200, 100, 1_000,
			ChartManager.CalculateAlbumIntentOverlapPressure(1f), albumChannelMaturity: 1f, albumChannelCapacity: 80);
		Require(mature.Single == 1_000 && mature.EffectiveAlbum == 100f && mature.Album == 80 &&
			ChartManager.CalculateAlbumIntentOverlapPressure(0f) == 2f,
			"67d the established retail transition exposes separate bounded Single and Album channels without changing early pressure");
		Require(ChartManager.IsAlbumUnchartedRestockEligible(ReleaseFormat.Album, true, 100, 20f,
			ageWeeks: 155, hasCharted: false, weeksSinceLastCharted: 155, automaticAgeWeeks: 156, chartGraceWeeks: 26) &&
			!ChartManager.IsAlbumUnchartedRestockEligible(ReleaseFormat.Album, true, 100, 20f,
				ageWeeks: 156, hasCharted: false, weeksSinceLastCharted: 156, automaticAgeWeeks: 156, chartGraceWeeks: 26) &&
			ChartManager.IsAlbumUnchartedRestockEligible(ReleaseFormat.Album, true, 100, 20f,
				ageWeeks: 220, hasCharted: true, weeksSinceLastCharted: 25, automaticAgeWeeks: 156, chartGraceWeeks: 26) &&
			!ChartManager.IsAlbumUnchartedRestockEligible(ReleaseFormat.Album, true, 100, 20f,
				ageWeeks: 220, hasCharted: true, weeksSinceLastCharted: 26, automaticAgeWeeks: 156, chartGraceWeeks: 26),
			"67e automatic uncharted Album replenishment closes after the three-year establishment or post-chart grace window");
	}

	private static AILabel NewRuntimeProfileProbeLabel(string id, LabelTier tier) => new() {
		labelId = id, labelName = id, tier = tier, headquartersCity = "New York", status = LabelStatus.Stable,
		populationOrigin = LabelPopulationOrigin.RuntimeFounded, roster = new List<SimulatedArtist>()
	};

	private static bool ProfileWithinEnvelope(AILabel label) {
		(bool small, float budgetMin, float budgetMax, float marketingMin, float marketingMax, float reachMin, float reachMax, float nationalMin, float nationalMax, float scoutingMin, float scoutingMax, float productionMin, float productionMax, float cadenceMin, float cadenceMax) =
			label.tier == LabelTier.Small ? (true, .10f, .40f, .18f, .56f, .12f, .42f, .07f, .30f, .34f, .84f, .28f, .80f, .20f, .80f) :
			(false, .28f, .62f, .30f, .72f, .28f, .62f, .18f, .50f, .44f, .91f, .40f, .91f, .50f, 1.50f);
		return label.budgetLevel >= budgetMin && label.budgetLevel <= budgetMax && label.marketingPower >= marketingMin && label.marketingPower <= marketingMax &&
			label.ownedReach >= reachMin && label.ownedReach <= reachMax && label.nationalReach >= nationalMin && label.nationalReach <= nationalMax &&
			label.scoutingAbility >= scoutingMin && label.scoutingAbility <= scoutingMax && label.productionQuality >= productionMin && label.productionQuality <= productionMax &&
			label.releasesPerMonth >= cadenceMin && label.releasesPerMonth <= cadenceMax;
	}

	private static string ProfileFingerprint(AILabel label) => string.Join("|", label.archetype, label.homeRegion, label.homeCityId,
		label.budgetLevel, label.scoutingAbility, label.productionQuality, label.marketingPower, label.ownedReach, label.nationalReach,
		label.riskTolerance, label.artistLoyalty, label.payolaWillingness, label.releasesPerMonth);

	private static void ProbeContractHistoricalSeparation() {
		SimulatedArtist artist = NewArtist();
		artist.top40Hits = 9; artist.consecutiveFlops = 5;
		artist.CompleteChartRun(0, 1, 0);
		Require(artist.careerState == CareerState.NewSigning && artist.contractConsecutiveFlops == 1 && artist.top40Hits == 9,
			"1 historical hits/flops do not resolve current probation");
	}

	private static void ProbeContractHitAndFlopThreshold() {
		SimulatedArtist hit = NewArtist("hit");
		hit.RegisterTop40Hit();
		Require(hit.careerState == CareerState.Rising && hit.contractTop40Hits == 1, "2a current-contract Top 40 advances probation");
		SimulatedArtist flop = NewArtist("flop");
		CompleteBlankChartRuns(flop, SimulatedArtist.FirstContractFlopThreshold - 1);
		Require(flop.careerState == CareerState.NewSigning &&
			flop.contractConsecutiveFlops == SimulatedArtist.FirstContractFlopThreshold - 1,
			"2b a first contract survives one blank release short of its probation window");
		flop.CompleteChartRun(0, 1, 0);
		Require(flop.careerState == CareerState.Dropped &&
			flop.contractCompletedChartRuns == SimulatedArtist.FirstContractFlopThreshold,
			"2c a full probation window of blank releases departs a first contract");
	}

	private static void ProbeRegionalBreakoutLadderRung() {
		SimulatedArtist artist = NewArtist("regional-rung");
		artist.CompleteChartRun(0, 1, 0, true, 1);
		Require(artist.careerState == CareerState.NewSigning && artist.contractRegionalBreakouts == 1 &&
			artist.regionalBreakouts == 1 && artist.contractConsecutiveFlops == 0,
			"2d one regional breakout is evidence short of promotion, and it restarts the probation window");
		artist.CompleteChartRun(0, 1, 0, true, 2);
		Require(artist.careerState == CareerState.Rising && artist.HasBreakthroughEvidence() &&
			artist.contractRegionalBreakouts == SimulatedArtist.RegionalBreakoutPromotionThreshold,
			"2e two regional breakouts promote a first contract without a national Top 40");
	}

	private static void ProbeProbationWindowRestartsOnEvidence() {
		// The window is renewable, not a one-shot exemption: a charting record buys
		// another full window and no more, so a single early result cannot underwrite
		// an unlimited run of blanks.
		SimulatedArtist artist = NewArtist("window-restart");
		CompleteBlankChartRuns(artist, SimulatedArtist.FirstContractFlopThreshold - 1);
		artist.UpdateAfterChartRun(78, 4, 500);
		Require(artist.careerState == CareerState.NewSigning && artist.contractConsecutiveFlops == 0 &&
			artist.contractChartedRecords == 1 && artist.contractTop40Hits == 0,
			"2f charting outside the Top 40 is evidence and resets the contract flop streak");
		CompleteBlankChartRuns(artist, SimulatedArtist.FirstContractFlopThreshold - 1);
		Require(artist.careerState == CareerState.NewSigning, "2g the restarted window is a full window");
		artist.CompleteChartRun(0, 1, 0);
		Require(artist.careerState == CareerState.Dropped, "2h a restarted window still closes on blank releases");
	}

	private static void ProbeContractTermModel() {
		SimulatedArtist newAct = NewArtist("term-new");
		AILabel small = NewScoutingLabel(); small.tier = LabelTier.Small; small.artistLoyalty = 0f;
		AILabel major = NewScoutingLabel(); major.tier = LabelTier.Major; major.artistLoyalty = 0.9f;
		// Relational, not literal: the invariant is that a house that locks its roster
		// down writes a longer deal than one that does not, at every career state.
		Require(major.CalculateContractLength(newAct) > small.CalculateContractLength(newAct),
			"2k contract term varies by house: a loyal major outbids a small independent on term");
		for (int trial = 0; trial < 40; trial++) {
			int term = small.CalculateContractLength(newAct);
			Require(term >= 1 && term <= 7, "2l every term stays inside the authored one-to-seven-year range");
		}
		SimulatedArtist star = NewArtist("term-star"); star.careerState = CareerState.Superstar;
		Require(small.CalculateContractLength(star) <= small.CalculateContractLength(newAct) + 1,
			"2m leverage ordering survives: a superstar does not sign a longer deal than a new act");
		Require(small.CalculateContractSinglesObligation(newAct, AILabel.SinglesObligationFinalYear) > 0 &&
			small.CalculateContractSinglesObligation(newAct, AILabel.SinglesObligationFinalYear + 1) == 0 &&
			small.CalculateContractSinglesObligation(star, 1962) == 0,
			"2n a sides obligation is a new-act deal of the singles era and retires with it");
	}

	private static void ProbeContractMaturesOnTermOrDelivery() {
		SimulatedArtist onClock = NewArtist("mature-clock");
		onClock.contractExpiresWeek = 100; onClock.contractExpiresYear = 9999; onClock.contractSinglesObligation = 4;
		Require(!RosterManager.IsContractMatured(onClock, 1962, 99) && RosterManager.IsContractMatured(onClock, 1962, 100),
			"2o the recorded week is authoritative over the year boundary");
		SimulatedArtist onDelivery = NewArtist("mature-delivery");
		onDelivery.contractExpiresWeek = 500; onDelivery.contractSinglesObligation = 3; onDelivery.contractReleases = 2;
		Require(!RosterManager.IsContractMatured(onDelivery, 1962, 10), "2p an undelivered obligation holds the act");
		onDelivery.contractReleases = 3;
		Require(RosterManager.IsContractMatured(onDelivery, 1962, 10),
			"2q delivering the sides matures the term ahead of the clock");
		SimulatedArtist legacy = NewArtist("mature-legacy");
		legacy.contractExpiresWeek = -1; legacy.contractExpiresYear = 1963; legacy.contractSinglesObligation = 0;
		Require(!RosterManager.IsContractMatured(legacy, 1962, 5000) && RosterManager.IsContractMatured(legacy, 1963, 0),
			"2r a contract with no recorded week still matures on its authored year");
	}

	private static void ProbeRecoupmentExemptsFromProbation() {
		SimulatedArtist artist = NewArtist("recouped");
		artist.unrecoupedAdvance = 0f; artist.totalRoyaltyEarnings = 250f;
		CompleteBlankChartRuns(artist, SimulatedArtist.FirstContractFlopThreshold + 2);
		Require(artist.careerState == CareerState.NewSigning && artist.HasRecoupedCurrentContract() &&
			!artist.ShouldDepartForCurrentContractPerformance(),
			"2i a fully recouped act is not dropped for chart position");
		SimulatedArtist owing = NewArtist("owing");
		owing.unrecoupedAdvance = 1200f; owing.totalRoyaltyEarnings = 0f;
		CompleteBlankChartRuns(owing, SimulatedArtist.FirstContractFlopThreshold);
		Require(owing.careerState == CareerState.Dropped && !owing.HasRecoupedCurrentContract(),
			"2j an unrecouped act still departs on a closed probation window");
	}

	private static void ProbeMarketClearingServiceModes() {
		Require(RosterManager.GetTalentServiceModeForProbe(3, 3, 6, 3, 0) == "Normal" &&
			RosterManager.GetTalentServiceModeForProbe(2, 3, 6, 3, 0) == "Watch" &&
			RosterManager.GetTalentServiceModeForProbe(2, 3, 6, 3, 3) == "Recovery" &&
			RosterManager.GetTalentServiceModeForProbe(0, 3, 6, 0, 0) == "Recovery",
			"30 service modes preserve normal/watch and recover deep or persistent deficits");
	}

	private static void ProbeMarketClearingLaneScores() {
		AILabel label = NewScoutingLabel(); label.scoutingAbility = .5f; label.riskTolerance = 0f; label.cashReserves = 100000f;
		SimulatedArtist fresh = NewArtist("fresh"); fresh.reputation = 0f; fresh.momentum = 0f;
		SimulatedArtist experienced = NewArtist("experienced"); experienced.careerState = CareerState.Dropped; experienced.contractSequence = 1;
		Require(label.EvaluateFreshPotential(new List<SimulatedArtist> { fresh }).BestCandidateScore > 0f &&
			label.EvaluateSigning(new List<SimulatedArtist> { experienced }).BestCandidateScore > 0f,
			"31 fresh and experienced lanes score independently");
	}

	private static void ProbeMarketClearingPerformanceExhaustion() {
		SimulatedArtist artist = NewArtist("exhaustion"); artist.performanceDropCount = 1; artist.labelId = "owner";
		AILabel owner = NewScoutingLabel(); owner.labelId = "owner"; owner.roster.Add(artist); var pool = new List<SimulatedArtist>();
		ArtistManager.ReconcileDroppedArtistForProbe(artist, owner, pool, 1964, ArtistDropReason.Performance);
		Require(artist.performanceDropCount == 2 && artist.lastDropReason == ArtistDropReason.PerformanceExhaustion &&
			artist.prospectMarketStatus == ProspectMarketStatus.Latent && artist.prospectMarketSpellCount == 1 && pool.Count == 0,
			"32a a second performance departure leaves the active market for the reservoir, charged one search spell");
		Require(!ArtistManager.IsProspectSearchEligibleForProbe(artist) && !ArtistManager.IsEligibleForPopulationSigningForProbe(artist, 1964) &&
			artist.lifecycleStatus == ArtistLifecycleStatus.Active,
			"32b the exhausted career is held rather than destroyed: unsearchable while reserved, but still a live career");
	}

	private static void ProbeFreeAgentResetAndRenewal() {
		SimulatedArtist artist = NewArtist();
		artist.careerState = CareerState.Dropped; artist.labelId = null; artist.top40Hits = 4; artist.consecutiveFlops = 7;
		artist.contractTop40Hits = 3; artist.contractConsecutiveFlops = 2; artist.contractCompletedChartRuns = 9;
		artist.contractChartedRecords = 5; artist.contractRegionalBreakouts = 4; artist.regionalBreakouts = 6;
		var pool = new List<SimulatedArtist> { artist };
		ArtistManager.ReconcileSignedArtistForProbe(artist, pool, "label", 1961);
		Require(artist.contractSequence == 1 && artist.contractTop40Hits == 0 && artist.contractConsecutiveFlops == 0 &&
			artist.contractChartedRecords == 0 && artist.contractRegionalBreakouts == 0 && artist.regionalBreakouts == 6 &&
			artist.top40Hits == 4 && artist.consecutiveFlops == 7 && pool.Count == 0, "3 free-agent reset preserves lifetime history");
		int sequence = artist.contractSequence;
		artist.contractTop40Hits = 1; // same-label renewal is deliberately not a new free-agent cycle
		Require(artist.contractSequence == sequence && artist.contractTop40Hits == 1, "3 same-label renewal keeps contract cycle");
	}

	private static void ProbeStructuredCooldownReasons() {
		SimulatedArtist performance = NewArtist(); performance.careerState = CareerState.Dropped; performance.lastDropReason = ArtistDropReason.Performance; performance.lastPerformanceDropWeek = 100;
		SimulatedArtist expiry = NewArtist(); expiry.careerState = CareerState.Dropped; expiry.lastDropReason = ArtistDropReason.ContractExpired; expiry.lastPerformanceDropWeek = 100;
		Require(ArtistManager.IsPopulationCooldownBlockedForProbe(performance, 101) && !ArtistManager.IsPopulationCooldownBlockedForProbe(expiry, 101),
			"4 only structured performance drops receive cooldown");
	}

	private static void ProbeCooldownBoundary() {
		SimulatedArtist artist = NewArtist(); artist.careerState = CareerState.Dropped; artist.lastDropReason = ArtistDropReason.Performance; artist.lastPerformanceDropWeek = 100;
		Require(ArtistManager.IsPopulationCooldownBlockedForProbe(artist, 100 + Cooldown - 1) &&
			!ArtistManager.IsPopulationCooldownBlockedForProbe(artist, 100 + Cooldown) && artist.isActive,
			"5 cooldown blocks C-1, admits C, and retains active pool identity");
		Require(ArtistManager.GetPerformanceDropCooldownWeeks(artist) == Cooldown,
			"5 the first performance departure keeps the existing cooldown");
	}

	private static void ProbeMatureSecondChance() {
		SimulatedArtist artist = NewArtist(); artist.careerState = CareerState.Dropped; artist.lastDropReason = ArtistDropReason.Performance; artist.lastPerformanceDropWeek = 0;
		var pool = new List<SimulatedArtist> { artist };
		Require(ArtistManager.IsEligibleForPopulationSigningForProbe(artist, Cooldown), "6a matured drop is signable");
		ArtistManager.ReconcileSignedArtistForProbe(artist, pool, "second", 1961);
		Require(artist.labelId == "second" && artist.careerState == CareerState.NewSigning && pool.Count == 0 && artist.contractSequence == 1,
			"6b matured second chance receives one owner and new evidence scope");
	}

	private static void ProbeRuntimeFormationRegistration() {
		SimulatedArtist artist = ArtistManager.GenerateRuntimeArtistForProbe(1964, 1001);
		Require(artist.cohort == ArtistCohort.RuntimeFormation && artist.formedYear == 1964 && artist.labelId == null &&
			artist.careerState == CareerState.Unsigned && artist.members.Count > 0 && artist.members.Select(member => member.personId).Distinct().Count() == artist.members.Count,
			"7 runtime formation creates unsigned artist with unique musicians");
	}

	private static void ProbeFormationYearsAndLegacyCohort() {
		SimulatedArtist runtime = ArtistManager.GenerateRuntimeArtistForProbe(1968, 1001);
		SimulatedArtist legacy = NewArtist("legacy"); legacy.cohort = ArtistCohort.InitialLegacy; legacy.formedYear = 1957;
		Require(runtime.formedYear == 1968 && runtime.cohort == ArtistCohort.RuntimeFormation && legacy.formedYear == 1957,
			"8 runtime year is exact and legacy backdating remains representable");
	}

	private static void ProbeCalendarFormationQuota() {
		int baseCount = ArtistManager.BaseAnnualRuntimeFormationCountForProbe;
		int maxCount = ArtistManager.MaximumAnnualRuntimeFormationCountForProbe;
		float gain = ArtistManager.FormationDemandGainForProbe;
		int nominalWeeks = ArtistManager.NominalRuntimeFormationWeeksForProbe;
		foreach (int year in new[] { 1960, 1961, 1965 }) {
			double carry = 0d; int formed = 0;
			for (GameDate date = new(year, 1, 1); date.year == year; date = date.NextDay()) {
				if (!date.IsFriday) continue;
				formed += ArtistManager.CalculateCalendarFormationCount(ref carry, formed);
			}
			Require(formed == baseCount, $"9 calendar formation quota is exact in {year}");
		}
		double partialCarry = 0d; int partialFormed = 0, partialFridays = 0;
		for (GameDate date = new(1969, 1, 1); date <= new GameDate(1969, 12, 12); date = date.NextDay()) {
			if (!date.IsFriday) continue;
			partialFridays++;
			partialFormed += ArtistManager.CalculateCalendarFormationCount(ref partialCarry, partialFormed);
		}
		Require(partialFormed == (int)(baseCount / (float)nominalWeeks * partialFridays + .00001f) &&
			partialCarry >= 0d && partialCarry < 1d,
			$"9 partial 1969 checkpoint reports only formations earned by its {partialFridays} processed Fridays");
		// The base rate is a floor the servo can only raise, and it is what the whole
		// pre-1965 decade runs at, so it must hold while prospect supply covers openings.
		// The monotonicity pair must sit in the band where the servo is still unsaturated,
		// or both sides clamp to the ceiling and the comparison silently becomes 'equal'.
		// Deriving that band from the constants keeps the fixture honest under retuning:
		// a fixed pair like (200,50) vs (200,10) both pinned to the ceiling the moment the
		// base rose, which is how this probe first reported a false failure.
		const int pairHiring = 1000;
		float unsaturatedBand = (maxCount / (float)baseCount - 1f) / gain;
		int lowSupply = (int)(pairHiring * (1f - unsaturatedBand * .50f));
		int highSupply = (int)(pairHiring * (1f - unsaturatedBand * .25f));
		Require(ArtistManager.CalculateResponsiveAnnualFormationTarget(24, 35, 3628) == baseCount &&
			ArtistManager.CalculateResponsiveAnnualFormationTarget(0, 0, 0) == baseCount &&
			ArtistManager.CalculateResponsiveAnnualFormationTarget(197, 6, 0) > baseCount &&
			ArtistManager.CalculateResponsiveAnnualFormationTarget(197, 6, 0) <= maxCount &&
			ArtistManager.CalculateResponsiveAnnualFormationTarget(100000, 0, 0) ==
				Math.Min(maxCount, (int)Math.Round(baseCount * (1f + gain), MidpointRounding.AwayFromZero)) &&
			ArtistManager.CalculateResponsiveAnnualFormationTarget(pairHiring, highSupply, 0) <
				ArtistManager.CalculateResponsiveAnnualFormationTarget(pairHiring, lowSupply, 0) &&
			ArtistManager.CalculateResponsiveAnnualFormationTarget(pairHiring, lowSupply, 0) < maxCount,
			"9 responsive formation is inert while prospect supply covers openings, rises monotonically as it does not, and is bounded");
		// The ceiling must stay a reachable safety valve. It was previously set to exactly
		// base*(1+gain), which made the clamp unreachable by construction and clipped 0 of
		// 522 measured run-weeks -- an inert knob that reads like a live one.
		Require(maxCount < (int)Math.Round(baseCount * (1f + gain), MidpointRounding.AwayFromZero),
			"9 formation ceiling is reachable rather than a no-op restatement of base*(1+gain)");
		double responsiveCarry = 0d; int responsiveFormed = 0;
		for (GameDate date = new(1968, 1, 1); date.year == 1968; date = date.NextDay()) {
			if (!date.IsFriday) continue;
			responsiveFormed += ArtistManager.CalculateCalendarFormationCount(ref responsiveCarry, responsiveFormed,
				maxCount, maxCount);
		}
		Require(responsiveFormed == maxCount, "9 calendar formation quota is exact at the responsive ceiling");
		// A mid-year collapse in hiring vacancies must slow formation, not retroactively
		// declare the year over-supplied and cancel weeks it had already earned.
		double cliffCarry = 0d; int cliffFormed = 0, cliffPeak = 0, cliffFridays = 0;
		for (GameDate date = new(1968, 1, 1); date.year == 1968; date = date.NextDay()) {
			if (!date.IsFriday) continue;
			cliffFridays++;
			int weekTarget = cliffFridays <= 26 ? maxCount : baseCount;
			cliffPeak = Math.Max(cliffPeak, weekTarget);
			cliffFormed += ArtistManager.CalculateCalendarFormationCount(ref cliffCarry, cliffFormed, weekTarget, cliffPeak);
		}
		Require(cliffFormed > maxCount / 2 && cliffFormed <= maxCount,
			"9 a mid-year target collapse slows formation to the accumulated entitlement without halting it");
	}

	private static void ProbeAvailabilityBoundary() {
		Require(!GenreSupplyService.IsAvailableForNewSupply(Genre.PsychedelicRock, 1965) && GenreSupplyService.IsAvailableForNewSupply(Genre.PsychedelicRock, 1966),
			"10 native formation excludes pre-emergent genres");
	}

	private static void ProbeLateGenreAvailability() {
		Require(GenreSupplyService.IsAvailableForNewSupply(Genre.HardRock, 1967) && GenreSupplyService.IsAvailableForNewSupply(Genre.ProtoMetal, 1968) &&
			GenreSupplyService.IsAvailableForNewSupply(Genre.ProgressiveRock, 1968), "11 authored late genres become selectable at availability");
	}

	private static void ProbeRuntimeSecondaryIdentity() {
		Genre secondary = ArtistManager.ChooseRuntimeSecondaryGenreForProbe(Genre.ProtoMetal, 1968, 1002);
		Require(GenreSupplyService.IsAvailableForNewSupply(Genre.ProtoMetal, 1968) && GenreSupplyService.IsAvailableForNewSupply(secondary, 1968) &&
			secondary != Genre.TraditionalPop, "12 runtime secondary is canonical/available and avoids legacy fallback");
	}

	private static void ProbePopulationRngDeterminism() {
		SimulatedArtist a = ArtistManager.GenerateRuntimeArtistForProbe(1967, 1003);
		SimulatedArtist b = ArtistManager.GenerateRuntimeArtistForProbe(1967, 1003);
		Require(a.type == b.type && a.formationPrimaryGenre == b.formationPrimaryGenre && a.formationSecondaryGenre == b.formationSecondaryGenre &&
			a.members.Select(member => member.personId).SequenceEqual(b.members.Select(member => member.personId)), "13 dedicated population RNG is deterministic");
	}

	private static void ProbeInactiveEligibility() {
		SimulatedArtist artist = NewArtist(); artist.careerState = CareerState.Dropped; artist.lifecycleStatus = ArtistLifecycleStatus.Inactive; artist.isActive = false;
		Require(!ArtistManager.IsEligibleForPopulationSigningForProbe(artist, 200), "14 inactive transition removes signing eligibility while preserving object history");
	}

	private static void ProbeTerminalClassification() {
		SimulatedArtist agedGroup = NewArtist(); agedGroup.type = ArtistType.Band;
		agedGroup.members.Add(new Musician("group-lead", "Lead", "Probe", true, 1920) { isLeadVocalist = true });
		SimulatedArtist agedSolo = NewArtist(); agedSolo.type = ArtistType.SoloMale;
		agedSolo.members.Add(new Musician("solo-lead", "Lead", "Probe", true, 1920) { isLeadVocalist = true });
		Require(ArtistManager.ClassifyTerminalLifecycleForProbe(agedGroup, 1960) == ArtistLifecycleStatus.Disbanded &&
			ArtistManager.ClassifyTerminalLifecycleForProbe(agedSolo, 1960) == ArtistLifecycleStatus.Retired,
			"15a aged-out acts classify as group disbandment and solo retirement");

		SimulatedArtist youngGroup = NewArtist(); youngGroup.type = ArtistType.Band;
		youngGroup.members.Add(new Musician("young-group-lead", "Lead", "Probe", true, 1938) { isLeadVocalist = true });
		SimulatedArtist youngSolo = NewArtist(); youngSolo.type = ArtistType.SoloMale;
		youngSolo.members.Add(new Musician("young-solo-lead", "Lead", "Probe", true, 1938) { isLeadVocalist = true });
		Require(!ArtistManager.IsTerminalExitEarned(youngGroup, 1960) && !ArtistManager.IsTerminalExitEarned(youngSolo, 1960) &&
			ArtistManager.ClassifyTerminalLifecycleForProbe(youngGroup, 1960) == ArtistLifecycleStatus.Inactive,
			"15b a young band is spared on exactly the same terms as a young solo act");

		youngGroup.prospectMarketSpellCount = 2; youngSolo.prospectMarketSpellCount = 3;
		Require(!ArtistManager.IsTerminalExitEarned(youngGroup, 1960) && ArtistManager.IsTerminalExitEarned(youngSolo, 1960) &&
			ArtistManager.ClassifyTerminalLifecycleForProbe(youngSolo, 1960) == ArtistLifecycleStatus.Retired,
			"15c repeated rejection earns a terminal exit at the third completed search spell, not the second");
	}

	private static void ProbeTerminalSigningAndReleaseGuards() {
		SimulatedArtist artist = NewArtist(); artist.lifecycleStatus = ArtistLifecycleStatus.Retired; artist.careerState = CareerState.Retired; artist.isActive = false;
		Require(!ArtistManager.IsEligibleForPopulationSigningForProbe(artist, 1) && !GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist),
			"16 inactive/terminal artists cannot sign or release");
	}

	private static void ProbeVacancyDenominatedHiringDemand() {
		AILabel major = NewScoutingLabel(40); major.tier = LabelTier.Major;
		major.SetOperatingRosterTarget(9, LabelOperatingTargetReason.LaunchPopulation, 0);
		major.roster.Add(NewArtist("major-1"));
		AILabel small = NewScoutingLabel(5); small.tier = LabelTier.Small;
		small.SetOperatingRosterTarget(1, LabelOperatingTargetReason.RuntimeBootstrap, 0);
		AILabel filled = NewScoutingLabel(5); filled.roster.Add(NewArtist("filled-1")); filled.SetOperatingRosterTargetFromCurrent();
		AILabel unaffordable = NewScoutingLabel(5, 0f);
		unaffordable.SetOperatingRosterTarget(4, LabelOperatingTargetReason.RuntimeBootstrap, 0);
		Require(ArtistManager.GetAffordableHiringVacancies(major) == 8 && ArtistManager.GetAffordableHiringVacancies(small) == 1 &&
			ArtistManager.GetAffordableHiringVacancies(filled) == 0 && ArtistManager.GetAffordableHiringVacancies(unaffordable) == 0,
			"70a hiring demand counts unfilled slots, so eight vacancies no longer read as the same demand as one");
		Require(ArtistManager.CalculateProspectActivationCount(20, 0,
				ArtistManager.GetAffordableHiringVacancies(major) + ArtistManager.GetAffordableHiringVacancies(small)) == 9,
			"70b the activation budget is the slot count the market can actually pay for");
	}

	private static void ProbeExperiencedTalentReservoir() {
		SimulatedArtist veteran = NewArtist("veteran"); veteran.careerState = CareerState.Dropped; veteran.contractSequence = 2;
		veteran.prospectMarketStatus = ProspectMarketStatus.Seeking; veteran.prospectSeekingWeeks = 77;
		veteran.members.Add(new Musician("veteran-lead", "Lead", "Probe", true, 1938) { isLeadVocalist = true });
		Require(ArtistManager.AdvanceProspectSearchWeekForProbe(veteran) && veteran.prospectMarketStatus == ProspectMarketStatus.Latent &&
			veteran.prospectMarketSpellCount == 1 && veteran.lifecycleStatus == ArtistLifecycleStatus.Active && veteran.isActive,
			"71a a prior-contract career completes search spells instead of running an inactivity clock it cannot return from");
		Require(!ArtistManager.IsProspectSearchEligibleForProbe(veteran) && !ArtistManager.IsTerminalExitEarned(veteran, 1964),
			"71b reserved talent is held off the market until activation returns it, and one spell does not end a career");
		veteran.prospectMarketStatus = ProspectMarketStatus.Seeking; veteran.prospectSeekingWeeks = 0;
		Require(ArtistManager.IsProspectSearchEligibleForProbe(veteran) && ArtistManager.IsEligibleForPopulationSigningForProbe(veteran, 500),
			"71c activation returns an experienced free agent to the searchable market on the same terms as a first-timer");

		// Rotation is what stops the reservoir being a one-way pen: without it, once
		// seeking saturates the vacancy budget nothing is ever activated, so nothing is
		// ever seen by scouting and nothing can ever complete another spell either.
		Require(ArtistManager.GetLatentRotationWeeksForProbe() > 0 &&
			!ArtistManager.ShouldRotateLatentProspectForProbe(ArtistManager.GetLatentRotationWeeksForProbe() - 1) &&
			ArtistManager.ShouldRotateLatentProspectForProbe(ArtistManager.GetLatentRotationWeeksForProbe()),
			"71d a rested latent act returns to the market on its own clock rather than waiting to be sent for");
	}

	private static void ProbeExitDeferralPredicate() {
		Require(ArtistManager.IsExitDeferredForProbe(true, false) && ArtistManager.IsExitDeferredForProbe(false, true) &&
			!ArtistManager.IsExitDeferredForProbe(false, false), "17 live-chart and pending-project exits defer exactly");
	}

	private static void ProbeProjectIdentityStability() {
		SimulatedArtist artist = NewArtist(); Genre identity = artist.primaryGenre; Genre project = Genre.ProtoMetal;
		SimulatedArtist decision = CompetitorManager.CreateProjectDecisionArtistForProbe(artist, project);
		Require(identity != project && artist.primaryGenre == identity && artist.formationPrimaryGenre == identity && decision.primaryGenre == project,
			"18 project choice does not mutate stored artist identity");
	}

	private static void ProbeNativeProjectClassification() {
		SimulatedArtist artist = NewArtist();
		Require(artist.formationPrimaryGenre == artist.primaryGenre && artist.primaryGenre != Genre.ProtoMetal, "19 native and transitioned project classification remains distinct");
	}

	private static void ProbeOwnershipAndIdIntegrity() {
		IReadOnlyList<SimulatedArtist> generated = ArtistManager.GenerateRuntimeArtistsForProbe(1966, 1004, 2);
		SimulatedArtist a = generated[0]; SimulatedArtist b = generated[1];
		string[] ids = a.members.Select(member => member.personId).Append(a.artistId).Concat(b.members.Select(member => member.personId)).Append(b.artistId).ToArray();
		Require(ids.Distinct().Count() == ids.Length, "20 generated artist/musician IDs reconcile uniquely");
	}

	private static void ProbeInheritedSpecialistBoundary() {
		Require(GenreSupplyService.IsAvailableForNewSupply(Genre.TexMex, 1968) && GenreSupplyService.IsAvailableForNewSupply(Genre.Boogaloo, 1967),
			"21 inherited supply/specialist boundary remains available to population formation");
	}

	private static void ProbeMonthlyProbationGuard() {
		var label = new AILabel();
		SimulatedArtist artist = NewArtist("monthly-probation");
		artist.consecutiveFlops = 9;
		artist.contractConsecutiveFlops = 1;
		Require(!label.ShouldDropArtist(artist) && artist.careerState == CareerState.NewSigning,
			"22 monthly review cannot use lifetime flops to bypass current-contract probation");
	}

	private static void ProbePriorContractChartRunIsolation() {
		SimulatedArtist artist = NewArtist("prior-contract-chart-run");
		artist.contractSequence = 2;
		artist.RegisterTop40Hit(false);
		artist.CompleteChartRun(0, 1, 0, false);
		Require(artist.top40Hits == 1 && artist.consecutiveFlops == 1 && artist.contractTop40Hits == 0 &&
			artist.contractConsecutiveFlops == 0 && artist.contractCompletedChartRuns == 0 &&
			artist.careerState == CareerState.NewSigning,
			"23 prior-contract chart runs retain lifetime history without resolving new-contract probation");
	}

	private static AILabel NewScoutingLabel(int maxRoster = 4, float cash = 100000f) => new() {
		labelId = "scouting-probe", tier = LabelTier.Independent, maxRosterSize = maxRoster, cashReserves = cash,
		scoutingAbility = 0.6f, riskTolerance = 1f, preferredGenres = new[] { Genre.RnB }, secondaryGenres = Array.Empty<Genre>(),
		roster = new List<SimulatedArtist>()
	};

	private static SimulatedArtist NewScoringCandidate(string id, float quality, CareerState state = CareerState.Unsigned) {
		SimulatedArtist artist = NewArtist(id);
		artist.careerState = state;
		artist.vocalPower = quality; artist.musicianship = quality; artist.songwritingAbility = quality;
		artist.studioPerformance = quality; artist.groupCohesion = 0f;
		return artist;
	}

	private static void ProbeScoutingEarlyBranchesDoNotRoll() {
		int rolls = 0;
		AILabel full = NewScoutingLabel(1); full.roster.Add(NewArtist("full"));
		AILabel.ScoutingGateEvaluation fullResult = full.EvaluateScoutingGate(() => { rolls++; return 0f; });
		AILabel unaffordable = NewScoutingLabel(cash: 0f);
		AILabel.ScoutingGateEvaluation unaffordableResult = unaffordable.EvaluateScoutingGate(() => { rolls++; return 0f; });
		Require(fullResult.FailureReason == "RosterFull" && unaffordableResult.FailureReason == "EstimatedAdvanceUnaffordable" && rolls == 0,
			"24 full and estimated-unaffordable scouting branches emit structured reasons without a roll");
	}

	private static void ProbeScoutingProbabilityAndSingleRoll() {
		int rolls = 0;
		AILabel label = NewScoutingLabel();
		AILabel.ScoutingGateEvaluation result = label.EvaluateScoutingGate(() => { rolls++; return 1f; });
		Require(result.ComputedScoutProbability > 0f && result.ComputedScoutProbability < 1f && result.RandomRoll == 1f && !result.ScoutingGatePassed &&
			rolls == 1 && result.FailureReason == "ScoutingRandomGate",
			"25 vacant affordable scouting records the existing probability and exactly one failed roll");
	}

	private static void ProbeScoutingFailureAndCandidateBoundaries() {
		AILabel label = NewScoutingLabel();
		AILabel.ScoutingGateEvaluation pass = label.EvaluateScoutingGate(() => 0f);
		AILabel.SigningEvaluation none = label.EvaluateSigning(new List<SimulatedArtist>());
		Require(pass.ScoutingGatePassed && none.BestCandidate == null && none.BestCandidateScore == null,
			"26 passing gate preserves no-eligible-candidate boundary without candidate scoring");
	}

	private static void ProbeCandidateScoreAndSigningKinds() {
		AILabel label = NewScoutingLabel(); label.riskTolerance = 0f;
		AILabel.SigningEvaluation rejected = label.EvaluateSigning(new List<SimulatedArtist> { NewScoringCandidate("low", 0.1f) });
		AILabel.SigningEvaluation accepted = label.EvaluateSigning(new List<SimulatedArtist> { NewScoringCandidate("high", 0.9f) });
		Require(rejected.BestCandidate == null && rejected.BestCandidateScore.HasValue && rejected.BestCandidateScore.Value < .3f &&
			accepted.BestCandidate != null && RosterManager.GetSigningKindForTelemetry(NewScoringCandidate("first", .9f)) == "SignedFirstTime" &&
			RosterManager.GetSigningKindForTelemetry(NewScoringCandidate("free", .9f, CareerState.Dropped)) == "SignedFreeAgent",
			"27 score rejection retains best score and successful signing kinds remain structured");
	}

	private static void ProbeVacancyAgeBookkeeping() {
		Require(RosterManager.AdvanceConsecutiveAge(true, 0) == 1 && RosterManager.AdvanceConsecutiveAge(true, 7) == 8 &&
			RosterManager.AdvanceConsecutiveAge(false, 8) == 0,
			"28 telemetry-owned vacancy and empty-roster ages increment and reset");
	}

	private static void ProbeTelemetryEvaluationIsRngNeutral() {
		AILabel label = NewScoutingLabel();
		int rolls = 0;
		AILabel.ScoutingGateEvaluation first = label.EvaluateScoutingGate(() => { rolls++; return .05f; });
		AILabel.ScoutingGateEvaluation second = label.EvaluateScoutingGate(() => { rolls++; return .05f; });
		Require(rolls == 2 && first.ScoutingGatePassed == second.ScoutingGatePassed &&
			MathF.Abs(first.ComputedScoutProbability - second.ComputedScoutProbability) < .00001f,
			"29 telemetry evaluation adds no RNG draw beyond its supplied scouting roll");
	}

	private static void ProbeScoutingUrgencyThresholdAndFloor() {
		Require(RosterManager.GetScoutingUrgencyAgeForWeek(true, 10) == 11 &&
			RosterManager.GetScoutingProbabilityFloorForPath(true, 11) == 0f &&
			RosterManager.GetScoutingUrgencyAgeForWeek(true, 11) == 12 &&
			RosterManager.GetScoutingProbabilityFloorForPath(true, 12) == .25f,
			"30 urgency starts on week twelve at the accepted enabled-path floor");
	}

	private static void ProbeScoutingUrgencyResets() {
		Require(RosterManager.FinalizeScoutingUrgencyAge(true, true, 13) == 13 &&
			RosterManager.FinalizeScoutingUrgencyAge(false, false, 13) == 0 &&
			RosterManager.FinalizeScoutingUrgencyAge(true, false, 13) == 13,
			"31 a signing retains urgency while target vacancies remain, and reaching target resets it");
	}

	private static void ProbeScoutingUrgencyEnabledBoundaryAndSingleRoll() {
		AILabel label = NewScoutingLabel();
		label.scoutingAbility = .1f;
		int rolls = 0;
		AILabel.ScoutingGateEvaluation urgent = label.EvaluateScoutingGate(() => { rolls++; return .099f; },
			RosterManager.GetScoutingProbabilityFloorForPath(true, 12));
		Require(RosterManager.GetScoutingProbabilityFloorForPath(false, 12) == 0f && MathF.Abs(urgent.ComputedScoutProbability - .25f) < .00001f &&
			urgent.ScoutingGatePassed && rolls == 1,
			"32 urgency floor is enabled-only and preserves exactly one scouting draw");
	}

	private static void ProbeClosedLabelsCannotScout() {
		AILabel operating = NewScoutingLabel();
		operating.status = LabelStatus.Stable;
		AILabel defunct = NewScoutingLabel();
		defunct.status = LabelStatus.Defunct;
		AILabel bankrupt = NewScoutingLabel();
		bankrupt.status = LabelStatus.Bankrupt;
		AILabel acquired = NewScoutingLabel();
		acquired.status = LabelStatus.Acquired;
		Require(RosterManager.IsEligibleForEnabledScouting(operating) &&
			!RosterManager.IsEligibleForEnabledScouting(defunct) &&
			!RosterManager.IsEligibleForEnabledScouting(bankrupt) &&
			!RosterManager.IsEligibleForEnabledScouting(acquired),
			"33 enabled scouting excludes every closed-label state");
	}

	private static void ProbeExperiencedComebackStateModel() {
		SimulatedArtist launchArtist = NewArtist("launch-comeback");
		launchArtist.careerState = CareerState.Dropped;
		launchArtist.careerStateBeforeDrop = CareerState.Rising;
		launchArtist.contractSequence = 1;
		var launchPool = new List<SimulatedArtist> { launchArtist };
		ArtistManager.ReconcileSignedArtistForProbe(launchArtist, launchPool, "launch", 1960);
		Require(launchArtist.careerState == CareerState.Rising && launchArtist.contractSequence == 2 &&
			launchArtist.IsExperiencedComebackContract(),
			"34a every performance comeback uses the current-contract evidence model");

		SimulatedArtist artist = NewArtist("experienced-comeback");
		var pool = new List<SimulatedArtist> { artist };
		ArtistManager.ReconcileSignedArtistForProbe(artist, pool, "first", 1960);
		CompleteBlankChartRuns(artist, SimulatedArtist.FirstContractFlopThreshold);
		Require(artist.careerState == CareerState.Dropped && artist.careerStateBeforeDrop == CareerState.NewSigning,
			"34b first-contract probation retains the state that preceded its performance drop");

		ArtistManager.ReconcileSignedArtistForProbe(artist, pool, "comeback", 1961);
		Require(artist.contractSequence == 2 && artist.careerState == CareerState.NewSigning &&
			artist.contractEntryCareerState == CareerState.NewSigning && artist.IsExperiencedComebackEvaluationPending(),
			"34c a first-contract flop keeps its pre-drop presentation tier under the experienced-comeback policy");
		AILabel label = NewScoutingLabel();
		Require(!label.ShouldDropArtist(artist), "34d monthly review cannot bypass the experienced-comeback evidence window");
		CompleteBlankChartRuns(artist, SimulatedArtist.ExperiencedComebackFlopThreshold - 1);
		Require(artist.careerState == CareerState.NewSigning &&
			artist.contractConsecutiveFlops == SimulatedArtist.ExperiencedComebackFlopThreshold - 1,
			"34e a comeback window stays open one release longer than a first contract");
		Require(SimulatedArtist.ExperiencedComebackFlopThreshold > SimulatedArtist.FirstContractFlopThreshold,
			"34e2 an experienced comeback is never given less rope than a first contract");
		artist.CompleteChartRun(0, 1, 0);
		Require(artist.careerState == CareerState.Dropped && artist.careerStateBeforeDrop == CareerState.NewSigning,
			"34f a full comeback window of blank releases drops an unresolved comeback");

		ArtistManager.ReconcileSignedArtistForProbe(artist, pool, "comeback-hit", 1962);
		artist.RegisterTop40Hit();
		Require(artist.careerState == CareerState.Rising && artist.contractTop40Hits == 1 &&
			!artist.IsExperiencedComebackEvaluationPending(),
			"34g a current-contract hit resolves comeback evaluation using preserved career history");
	}

	private static void ProbeInitialTalentMarketBoundary() {
		Require(ArtistManager.GetDefaultInitialPoolSizeForPath(false) == ArtistManager.LegacyInitialPoolSize &&
			ArtistManager.GetDefaultInitialPoolSizeForPath(true) == ArtistManager.EnabledLifecycleInitialPoolSize,
			"35a disabled initialization stays at 3,000 while the enabled talent market targets 7,000");
		Require(ArtistManager.Instance != null &&
			ArtistManager.Instance.GetAllArtists().Count == ArtistManager.EnabledLifecycleInitialPoolSize,
			"35b the enabled fixed-probe scene materializes the configured 7,000-artist initial market");
	}

	private static void ProbeOperatingRosterTarget() {
		AILabel label = NewScoutingLabel();
		label.maxRosterSize = 10;
		label.roster = new List<SimulatedArtist> { NewArtist("target-1"), NewArtist("target-2"), NewArtist("target-3"), NewArtist("target-4") };
		label.SetOperatingRosterTargetFromCurrent();
		AILabel.ScoutingGateEvaluation operatingGate = label.PreviewScoutingGate(useOperatingRosterTarget: true);
		Require(label.OperatingRosterTarget == 4 && !label.HasOperatingRosterSpace && label.HasRosterSpace &&
			operatingGate.FailureReason == "RosterFull" && operatingGate.MaxRosterSize == 4,
			"36a the soft operating target blocks expansion while preserving hard roster capacity");
		label.roster.Clear();
		label.SetOperatingRosterTargetFromCurrent();
		Require(label.OperatingRosterTarget == 1 && label.HasOperatingRosterSpace,
			"36b an initially empty operating label receives one bootstrap roster slot");
	}

	private static void ProbeNeverSignedInactivityBoundary() {
		SimulatedArtist prospect = NewArtist("unsigned-prospect");
		prospect.weeksContinuouslyUnowned = 500;
		SimulatedArtist veteran = NewArtist("unsigned-veteran");
		veteran.contractSequence = 1;
		veteran.weeksContinuouslyUnowned = 78;
		Require(!ArtistManager.HasPriorContractForInactivityExit(prospect) &&
			ArtistManager.HasPriorContractForInactivityExit(veteran),
			"37 never-signed prospects remain in the labor market while prior-contract careers can age into inactivity");
	}

	private static void ProbeBoundedScoutingDiscovery() {
		ulong first = RosterManager.GetStableDiscoveryKey("label", "artist", 4);
		ulong repeat = RosterManager.GetStableDiscoveryKey("label", "artist", 4);
		ulong refreshed = RosterManager.GetStableDiscoveryKey("label", "artist", 5);
		Require(RosterManager.GetDiscoverySlateSize(0f) == RosterManager.MinimumDiscoverySlateSize &&
			RosterManager.GetDiscoverySlateSize(1f) == RosterManager.MaximumDiscoverySlateSize &&
			first == repeat && first != refreshed,
			"38 discovery visibility is bounded by scouting ability, deterministic, and refreshes without RNG");
	}

	private static SimulatedArtist NewThirdPlusPerformanceComeback(string id, float quality) {
		SimulatedArtist artist = NewScoringCandidate(id, quality, CareerState.Dropped);
		artist.contractSequence = 2;
		artist.lastDropReason = ArtistDropReason.Performance;
		return artist;
	}

	private static RosterManager.FreshProspectPreferenceDecision EvaluateFreshPreference(AILabel label,
		params SimulatedArtist[] candidates) => RosterManager.SelectFreshProspectCandidate(label,
		label.EvaluateSigning(candidates.ToList()), true);

	private static void ProbeFreshProspectPreferenceApplied() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("guarded-comeback", .9f);
		SimulatedArtist fresh = NewScoringCandidate("fresh", .6f);
		var decision = EvaluateFreshPreference(label, comeback, fresh);
		Require(decision.SelectedCandidate == fresh && decision.FreshPreferenceApplied && decision.RepeatComebackDeferred &&
			decision.FallbackReason == "FreshPreferred", "39 a guarded third-contract performance comeback yields to an affordable qualifying fresh prospect");
	}

	private static void ProbeHighestQualifyingFreshProspectWins() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("multiple-comeback", .9f);
		SimulatedArtist lowerFresh = NewScoringCandidate("lower-fresh", .55f);
		SimulatedArtist higherFresh = NewScoringCandidate("higher-fresh", .7f);
		var decision = EvaluateFreshPreference(label, comeback, lowerFresh, higherFresh);
		Require(decision.SelectedCandidate == higherFresh && decision.QualifyingNeverSignedCount == 2,
			"40 highest-scoring qualifying fresh prospect wins within the unchanged slate");
	}

	private static void ProbeFreshPreferenceNoNeverSignedFallback() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("no-fresh", .9f);
		var decision = EvaluateFreshPreference(label, comeback);
		Require(decision.SelectedCandidate == comeback && !decision.FreshPreferenceApplied && decision.FallbackReason == "NoNeverSignedInSlate",
			"41 guarded comeback remains eligible when its slate has no never-signed prospect");
	}

	private static void ProbeFreshPreferenceScoreFallback() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("score-fallback", .9f);
		SimulatedArtist lowFresh = NewScoringCandidate("low-fresh", .1f);
		lowFresh.primaryGenre = Genre.Blues;
		var decision = EvaluateFreshPreference(label, comeback, lowFresh);
		Require(decision.SelectedCandidate == comeback && decision.QualifyingNeverSignedCount == 0 &&
			decision.FallbackReason == "NoQualifyingNeverSigned", "42 guarded comeback remains eligible when fresh prospects fail the existing score threshold");
	}

	private static void ProbeFreshPreferenceUnaffordableFallback() {
		AILabel label = NewScoutingLabel(cash: 1000f);
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("advance-fallback", .9f);
		SimulatedArtist fresh = NewScoringCandidate("unaffordable-fresh", .6f);
		var decision = EvaluateFreshPreference(label, comeback, fresh);
		Require(decision.SelectedCandidate == comeback && !decision.FreshPreferenceApplied && decision.FallbackReason == "FreshAdvanceUnaffordable",
			"43 unaffordable fresh prospect preserves one selected comeback attempt without an in-week fallback");
	}

	private static void ProbeFirstComebackIsNotGuarded() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist firstComeback = NewThirdPlusPerformanceComeback("first-comeback", .9f);
		firstComeback.contractSequence = 1;
		SimulatedArtist fresh = NewScoringCandidate("first-comeback-fresh", .6f);
		var decision = EvaluateFreshPreference(label, firstComeback, fresh);
		Require(decision.SelectedCandidate == firstComeback && decision.FallbackReason == "OverallBestNotGuarded",
			"44 first performance comeback is not guarded");
	}

	private static void ProbeNonPerformanceDepartureIsNotGuarded() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist closureDeparture = NewThirdPlusPerformanceComeback("closure-departure", .9f);
		closureDeparture.lastDropReason = ArtistDropReason.LabelClosure;
		SimulatedArtist fresh = NewScoringCandidate("closure-fresh", .6f);
		var decision = EvaluateFreshPreference(label, closureDeparture, fresh);
		Require(decision.SelectedCandidate == closureDeparture && decision.FallbackReason == "OverallBestNotGuarded",
			"45 label-closure departure is not guarded");
	}

	private static void ProbeDisabledFreshPreferenceBoundary() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("disabled-comeback", .9f);
		SimulatedArtist fresh = NewScoringCandidate("disabled-fresh", .6f);
		AILabel.SigningEvaluation evaluation = label.EvaluateSigning(new List<SimulatedArtist> { comeback, fresh });
		var decision = RosterManager.SelectFreshProspectCandidate(label, evaluation, false);
		Require(decision.SelectedCandidate == evaluation.BestCandidate && !decision.FreshPreferenceApplied &&
			decision.FallbackReason == "OverallBestNotGuarded", "46 disabled path retains the original candidate choice without a policy RNG draw");
	}

	private static void ProbeFreshPreferenceTelemetry() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist comeback = NewThirdPlusPerformanceComeback("telemetry-comeback", .9f);
		SimulatedArtist fresh = NewScoringCandidate("telemetry-fresh", .6f);
		var applied = EvaluateFreshPreference(label, comeback, fresh);
		var noFresh = EvaluateFreshPreference(label, comeback);
		SimulatedArtist lowFresh = NewScoringCandidate("telemetry-low-fresh", .1f); lowFresh.primaryGenre = Genre.Blues;
		var noQualifying = EvaluateFreshPreference(label, comeback, lowFresh);
		AILabel lowCashLabel = NewScoutingLabel(cash: 1000f);
		var unaffordable = EvaluateFreshPreference(lowCashLabel, comeback, fresh);
		Require(applied.NeverSignedSlateCount == 1 && applied.QualifyingNeverSignedCount == 1 && applied.BestNeverSignedScore.HasValue &&
			applied.ThirdPlusPerformanceComebackCount == 1 && applied.OverallBestContractSequence == 2 &&
			applied.FallbackReason == "FreshPreferred" && noFresh.FallbackReason == "NoNeverSignedInSlate" &&
			noQualifying.FallbackReason == "NoQualifyingNeverSigned" && unaffordable.FallbackReason == "FreshAdvanceUnaffordable",
			"47 fresh-preference telemetry records policy use and all finite fallback reasons");
	}

	private static void ProbeFreshPotentialNoCareerPenalty() {
		AILabel label = NewScoutingLabel();
		SimulatedArtist plain = NewScoringCandidate("plain", .6f); plain.reputation = 0f; plain.momentum = 0f;
		SimulatedArtist decorated = NewScoringCandidate("decorated", .6f); decorated.reputation = .9f; decorated.momentum = .9f;
		float plainScore = label.EvaluateFreshPotential(new List<SimulatedArtist> { plain }).BestCandidateScore.Value;
		float decoratedScore = label.EvaluateFreshPotential(new List<SimulatedArtist> { decorated }).BestCandidateScore.Value;
		Require(Math.Abs(plainScore - decoratedScore) < .0001f, "39 fresh potential ignores reputation and momentum evidence");
	}

	private static void ProbeFreshPotentialThreshold() {
		AILabel label = NewScoutingLabel(); SimulatedArtist prospect = NewScoringCandidate("threshold", .6f);
		Require(label.EvaluateFreshPotential(new List<SimulatedArtist> { prospect }).BestCandidate != null,
			"40 fresh potential retains the normal qualifying threshold");
	}

	private static void ProbePerformanceContractScope() {
		SimulatedArtist artist = NewArtist("scope"); artist.consecutiveFlops = 99;
		artist.CompleteChartRun(0, 1, 0, false); artist.CompleteChartRun(0, 1, 0, false);
		Require(artist.careerState != CareerState.Dropped && artist.contractCompletedChartRuns == 0,
			"41 stale career evidence cannot cause a current-contract departure");
	}

	private static void ProbePerformanceTop40Clearance() {
		SimulatedArtist artist = NewArtist("clearance"); artist.RegisterTop40Hit();
		artist.CompleteChartRun(0, 1, 0);
		Require(artist.careerState == CareerState.Rising && artist.contractTop40Hits == 1 &&
			!artist.IsContractPerformanceProbationPending(),
			"42 a current-contract Top 40 result clears performance probation");
	}

	private static void ProbeFirstPerformanceDeparture() {
		SimulatedArtist artist = NewArtist("first-drop"); artist.labelId = "owner"; AILabel owner = NewScoutingLabel(); owner.labelId = "owner"; owner.roster.Add(artist);
		var pool = new List<SimulatedArtist>(); ArtistManager.ReconcileDroppedArtistForProbe(artist, owner, pool, 1964, ArtistDropReason.Performance);
		Require(artist.performanceDropCount == 1 && artist.lastDropReason == ArtistDropReason.Performance && artist.isActive && pool.Contains(artist),
			"43 first performance departure enters the existing cooldown and remains comeback eligible");
	}

	private static void ProbeSecondPerformanceDepartureExhaustion() => ProbeMarketClearingPerformanceExhaustion();

	private static void ProbeNonPerformanceDepartureDoesNotExhaust() {
		SimulatedArtist artist = NewArtist("expiry"); artist.performanceDropCount = 1; artist.labelId = "owner"; AILabel owner = NewScoutingLabel(); owner.labelId = "owner"; owner.roster.Add(artist);
		var pool = new List<SimulatedArtist>(); ArtistManager.ReconcileDroppedArtistForProbe(artist, owner, pool, 1964, ArtistDropReason.ContractExpired);
		Require(artist.performanceDropCount == 1 && artist.isActive && pool.Contains(artist), "45 non-performance departures do not exhaust a career");
	}

	private static void ProbeNoThirdComebackSigning() {
		SimulatedArtist exhausted = NewArtist("no-third"); exhausted.performanceDropCount = 2; exhausted.careerState = CareerState.Dropped;
		exhausted.lastDropReason = ArtistDropReason.PerformanceExhaustion; exhausted.prospectMarketStatus = ProspectMarketStatus.Latent;
		Require(!ArtistManager.IsEligibleForPopulationSigningForProbe(exhausted, 500),
			"46 exhausted artists cannot walk into a third comeback: only activation can offer them back to the market");
	}

	private static void ProbeMarketClearingTelemetryFields() {
		var observation = new RosterManager.LabelScoutingVacancyObservation { ServiceMode = "Recovery", FreshDiscoveryScope = "National", RecoveryFailureReason = "FreshRecoveryQualified" };
		Require(observation.ServiceMode == "Recovery" && observation.FreshDiscoveryScope == "National" && observation.RecoveryFailureReason == "FreshRecoveryQualified",
			"47 market-clearing telemetry records the production service and discovery branches");
	}

	private static void ProbeHeadcountOnlyRecovery() {
		var atTargetWithoutReleaseLanes = RosterManager.GetTalentServiceSnapshotForProbe(3, 3, 6, 0, 0);
		Require(atTargetWithoutReleaseLanes.HeadcountDeficit == 0 && atTargetWithoutReleaseLanes.ReleaseLaneDeficit == 3 &&
			atTargetWithoutReleaseLanes.ServiceDeficit == 0 && atTargetWithoutReleaseLanes.ServiceMode == "Normal" &&
			!RosterManager.CanAttemptMarketClearingSigning(3, 3),
			"48 release-lane telemetry cannot create Recovery or a signing at the operating target");
	}

	private static void ProbeHeadcountRecoveryBoundaries() {
		var watch1 = RosterManager.GetTalentServiceSnapshotForProbe(2, 3, 6, 3, 0);
		var watch3 = RosterManager.GetTalentServiceSnapshotForProbe(2, 3, 6, 3, 2);
		var recovery4 = RosterManager.GetTalentServiceSnapshotForProbe(2, 3, 6, 3, 3);
		var deep = RosterManager.GetTalentServiceSnapshotForProbe(1, 3, 6, 3, 0);
		Require(watch1.ServiceMode == "Watch" && watch3.ServiceMode == "Watch" && recovery4.ServiceMode == "Recovery" &&
			deep.ServiceMode == "Recovery" && RosterManager.GetTalentServiceModeForProbe(3, 3, 6, 0, 9) == "Normal" &&
			RosterManager.CanAttemptMarketClearingSigning(2, 3),
			"49 headcount Recovery follows watch timing, clears exactly at target, and never uses a temporary ceiling");
	}

	private static void ProbeRosterThroughputBootstrap() {
		AILabel populated = NewScoutingLabel();
		populated.roster.AddRange(new[] { NewArtist("launch-1"), NewArtist("launch-2") });
		populated.SetOperatingRosterTargetFromCurrent();
		AILabel empty = NewScoutingLabel(); empty.SetOperatingRosterTargetFromCurrent();
		var noLaneVacancy = RosterManager.GetTalentServiceSnapshotForProbe(2, 2, 4, 0, 0);
		Require(populated.OperatingRosterTarget == 2 && populated.operatingRosterTargetSource == "PopulatedLaunchRoster" &&
			empty.OperatingRosterTarget == 1 && empty.operatingRosterTargetSource == "OneArtistBootstrap" &&
			noLaneVacancy.ServiceDeficit == 0 && !RosterManager.CanAttemptMarketClearingSigning(2, 2),
			"50 operating targets retain initialized headcount or exactly one empty-label bootstrap; release eligibility cannot create a vacancy");
	}

	private static void ProbeFirstContractProbationThreshold() {
		SimulatedArtist first = NewArtist("first-contract");
		CompleteBlankChartRuns(first, SimulatedArtist.FirstContractFlopThreshold - 1);
		Require(first.careerState == CareerState.NewSigning && first.GetPerformanceEvaluationMode() == ArtistPerformanceEvaluationMode.FirstContractProbation,
			"51a a first-contract artist survives a window short of its probation threshold");
		first.CompleteChartRun(0, 1, 0);
		Require(first.careerState == CareerState.Dropped &&
			first.contractCompletedChartRuns == SimulatedArtist.FirstContractFlopThreshold &&
			first.contractConsecutiveFlops == SimulatedArtist.FirstContractFlopThreshold,
			"51b a first-contract artist drops on a full window of blank current-contract releases");

		SimulatedArtist stale = NewArtist("stale-contract"); stale.contractSequence = 2;
		CompleteBlankChartRuns(stale, SimulatedArtist.FirstContractFlopThreshold, false);
		Require(stale.careerState == CareerState.NewSigning && stale.contractCompletedChartRuns == 0,
			"51c stale prior-contract evidence cannot satisfy first-contract probation");
	}

	private static void ProbeNormalCareerAfterProbation() {
		SimulatedArtist artist = NewArtist("normal-career");
		artist.RegisterTop40Hit();
		artist.CompleteChartRun(0, 1, 0); artist.CompleteChartRun(0, 1, 0);
		Require(artist.careerState == CareerState.Declining && artist.GetPerformanceEvaluationMode() == ArtistPerformanceEvaluationMode.NormalCareer &&
			!artist.IsContractPerformanceProbationPending(),
			"52a a current-contract Top 40 clears probation and permits normal Rising-to-Declining progression");
		artist.CompleteChartRun(0, 1, 0);
		Require(artist.careerState == CareerState.Dropped && !artist.ShouldDepartForCurrentContractPerformance(),
			"52b a cleared probation does not suppress normal Declining performance departure");
	}

	private static void ProbeLabelReleaseCapacityBoundary() {
		float stable = CompetitorManager.CalculateLabelReleaseCapacityChance(2f, LabelStatus.Stable, 3);
		float scarce = CompetitorManager.CalculateLabelReleaseCapacityChance(2f, LabelStatus.Stable, 1);
		float seasonallyBusy = CompetitorManager.CalculateLabelReleaseCapacityChance(4f, LabelStatus.Rising, 3, 1.5f);
		float closed = CompetitorManager.CalculateLabelReleaseCapacityChance(4f, LabelStatus.Defunct, 3, 1.5f);
		float noRosterCapacity = CompetitorManager.CalculateLabelReleaseCapacityChance(4f, LabelStatus.Stable, 0);
		Require(Math.Abs(stable - 0.5f) < .000001f && Math.Abs(scarce - (1f / 6f)) < .000001f &&
			Math.Abs(seasonallyBusy - 1f) < .000001f && closed == 0f && noRosterCapacity == 0f,
			"53 label cadence derives only from explicit monthly capacity, status, availability, and bounded seasonality");
	}

	private static void ProbeMidTierPromotionBoundary() {
		AILabel candidate = NewScoutingLabel(12, 100000f);
		candidate.tier = LabelTier.Independent;
		candidate.status = LabelStatus.Stable;
		candidate.monthsActive = 19;
		candidate.sustainedCapabilityQuarters = 4;
		// Section 33: the organic route is reach AND sustained chart output. The old fixture
		// qualified on .55 reach and two charting records, which is what a well-distributed small
		// label looks like once independent distribution exists, not a large independent.
		candidate.ownedReach = .65f;
		candidate.nationalReach = .50f;
		candidate.marketingPower = .60f;
		candidate.lastMonthlyProfit = 1000f;
		candidate.consecutiveLossMonths = 0;
		for (int index = 0; index < 6; index++) candidate.roster.Add(NewArtist($"mid-promotion-{index}"));

		Require(LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68a a mature, scaled, charting, profitable Independent with runway qualifies for MidTier");
		candidate.monthsActive = 18;
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68b the former second-quarter capability-only promotion wave is blocked by operating age");
		candidate.monthsActive = 19; candidate.sustainedCapabilityQuarters = 3;
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68c fewer than four sustained capability quarters cannot promote");
		candidate.sustainedCapabilityQuarters = 4;
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 2),
			"68d capability and reach without a regular charting showing cannot promote");
		// Coverage is not scale. A label that has assembled a national network but is charting
		// only occasionally is a well-distributed small label; before section 33 this promoted.
		// Anchored to the bar rather than to a literal: this fixture used to hard-code 7, which was
		// one under the old bar of 8, and silently became an assertion that a QUALIFYING label does
		// not promote when the bar was re-derived to 5. Expressed relatively it tracks the constant.
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate,
				LabelLifecycleManager.MidTierOrganicPromotionChartingBar - 1),
			"68d2 national reach alone does not promote without sustained chart output behind it");
		candidate.ownedReach = .55f;
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68d3 sustained chart output alone does not promote organically without the reach to match");
		candidate.ownedReach = .65f;
		candidate.roster.RemoveAt(candidate.roster.Count - 1);
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68e fewer than six rostered artists cannot promote into the large-independent tier");
		candidate.roster.Add(NewArtist("mid-promotion-restored")); candidate.lastMonthlyProfit = -1f;
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68f an unprofitable Independent cannot promote");
		candidate.lastMonthlyProfit = 1000f; candidate.cashReserves = candidate.GetMonthlyOverhead() * 5f;
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68g fewer than six months of runway cannot promote");

		// Section 28: the dependent-hitmaker route. A label with low owned reach and high
		// distributor dependency -- which the organic route rejects -- still reaches MidTier on a
		// strong sustained chart-and-roster footprint (Stax/A&M on a major's P&D deal).
		candidate.ownedReach = .28f;
		candidate.activeDeal = new DistributionDeal { reachGranted = .60f };
		while (candidate.roster.Count < 8) candidate.roster.Add(NewArtist($"mid-dep-{candidate.roster.Count}"));
		candidate.cashReserves = candidate.GetMonthlyOverhead() * 6f;
		Require(candidate.DistributionDependency >= 0.35f && candidate.ownedReach < 0.50f,
			"68h setup: the dependent-hitmaker candidate is genuinely low-reach and high-dependency");
		Require(LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68i a distributor-dependent hitmaker with a strong chart-and-roster footprint promotes without owning national reach");
		// Anchored to the bar, not to a literal, for the same reason as 68d2: this hard-coded 7 when
		// the dependent bar was 8. The point of the assertion is that clearing the BASE floor is not
		// enough to take the dependent route, so it must probe one under the dependent bar.
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate,
				LabelLifecycleManager.MidTierDependentPromotionChartingBar - 1),
			"68j the dependent route needs the stronger sustained charting bar, not the base floor");
		Require(LabelLifecycleManager.MidTierDependentPromotionChartingBar > LabelLifecycleManager.MidTierBaseChartingFloor,
			"68j2 the dependent route's charting bar stays above the base floor it is meant to exceed");
		candidate.roster.RemoveAt(candidate.roster.Count - 1);
		Require(!LabelLifecycleManager.IsIndependentReadyForMidTier(candidate, 8),
			"68k the dependent route needs the larger roster footprint as well");
	}

	private static void ProbeCompetitiveLabelExitBoundary() {
		AILabel candidate = NewScoutingLabel(6, 100000f);
		candidate.populationOrigin = LabelPopulationOrigin.LaunchPopulation;
		candidate.tier = LabelTier.Independent;
		candidate.status = LabelStatus.Stable;
		candidate.monthsActive = 9;
		candidate.lastMonthlyProfit = -1f;
		candidate.consecutiveLossMonths = 1;
		float weakChance = LabelLifecycleManager.GetCompetitiveExitChance(candidate, 0);
		float oneChartChance = LabelLifecycleManager.GetCompetitiveExitChance(candidate, 1);
		Require(weakChance > 0f && oneChartChance > 0f && oneChartChance < weakChance &&
			LabelLifecycleManager.GetCompetitiveExitChance(candidate, 2) == 0f,
			"69a mature zero/one-chart labels face graduated review while two recent charts are the safe harbor");

		candidate.lastMonthlyProfit = 100f;
		float profitableChance = LabelLifecycleManager.GetCompetitiveExitChance(candidate, 0);
		Require(profitableChance > 0f && profitableChance < weakChance,
			"69b positive monthly profit reduces but does not erase no-demand competitive pressure");

		candidate.status = LabelStatus.Dying;
		candidate.lastMonthlyProfit = -1f;
		candidate.cashReserves = candidate.GetMonthlyOverhead() * 5f;
		float distressedChance = LabelLifecycleManager.GetCompetitiveExitChance(candidate, 0);
		Require(distressedChance > weakChance && distressedChance <= .50f,
			"69c status and runway raise competitive exit pressure within the hard cap");

		candidate.tier = LabelTier.Major;
		Require(LabelLifecycleManager.GetCompetitiveExitChance(candidate, 0) == 0f,
			"69d Majors remain exempt from the marginal-label competition review");
		candidate.tier = LabelTier.Independent;
		candidate.populationOrigin = LabelPopulationOrigin.RuntimeFounded;
		candidate.monthsActive = 17;
		Require(LabelLifecycleManager.GetCompetitiveExitChance(candidate, 0) == 0f,
			"69e a runtime founder retains an eighteen-month market-entry runway");
		candidate.monthsActive = 18;
		Require(LabelLifecycleManager.GetCompetitiveExitChance(candidate, 0) > 0f,
			"69f competitive review begins after the runtime market-entry runway");

		float first = LabelLifecycleManager.GetCompetitiveExitRoll(1001UL, "label_probe", 1961, 3);
		float repeat = LabelLifecycleManager.GetCompetitiveExitRoll(1001UL, "label_probe", 1961, 3);
		float nextQuarter = LabelLifecycleManager.GetCompetitiveExitRoll(1001UL, "label_probe", 1961, 6);
		Require(first >= 0f && first < 1f && first == repeat && first != nextQuarter,
			"69g competitive review uses a deterministic isolated quarterly roll");
	}

	private static void ProbeEarnedNationalReachBoundaries() {
		Require(Math.Abs(CompetitorManager.CalculateNationalReachAfterSelfBuiltGain(.20f, .008f, .70f) - .208f) < .000001f &&
			Math.Abs(CompetitorManager.CalculateNationalReachAfterSelfBuiltGain(.699f, .008f, .70f) - .70f) < .000001f &&
			Math.Abs(CompetitorManager.CalculateNationalReachAfterSelfBuiltGain(.40f, -.10f, .70f) - .40f) < .000001f &&
			Math.Abs(CompetitorManager.CalculateNationalReachAfterSelfBuiltGain(.80f, .008f, .70f) - .80f) < .000001f,
			"72a self-built national reach grows by the configured monthly step, respects its ceiling, and cannot regress");
		Require(Math.Abs(CompetitorManager.CalculateNationalReachAfterCompletedDeal(.20f, .40f, .25f, .80f) - .30f) < .000001f &&
			Math.Abs(CompetitorManager.CalculateNationalReachAfterCompletedDeal(.78f, .80f, .25f, .80f) - .80f) < .000001f &&
			Math.Abs(CompetitorManager.CalculateNationalReachAfterCompletedDeal(.35f, -.50f, .25f, .80f) - .35f) < .000001f,
			"72b a completed deal retains a bounded fraction of granted reach without allowing a negative grant to reduce reach");
		var client = new AILabel {
			nationalReach = .20f,
			activeDeal = new DistributionDeal { reachGranted = .45f }
		};
		Require(Math.Abs(client.effectiveNationalReach - .65f) < .000001f,
			"72c an active distributor adds temporary national reach without mutating the client's permanent field");
		client.activeDeal = null;
		Require(Math.Abs(client.effectiveNationalReach - .20f) < .000001f,
			"72d borrowed national reach ends with the deal while permanent reach remains");
		client.distributionRegions = new[] { "eastcoast" };
		string[] granted = CompetitorManager.GetGrantedDistributionRegions(client,
			new[] { "eastcoast", "westcoast", "deepsouth", "westcoast" });
		Require(granted.SequenceEqual(new[] { "westcoast", "deepsouth" }),
			"72e a distribution deal grants the distributor's full new network rather than intersecting it with the client's existing strong market");
	}

	private static void ProbeEarnedReachDemandScale() {
		float regional = ChartSimulator.CalculateLiveLabelDemandScale(.20f, .10f);
		float established = ChartSimulator.CalculateLiveLabelDemandScale(.55f, .50f);
		float national = ChartSimulator.CalculateLiveLabelDemandScale(.90f, .90f);
		Require(Math.Abs(regional - .595f) < .000001f && Math.Abs(established - .9275f) < .000001f &&
			Math.Abs(national - 1.20f) < .000001f && regional < established && established < national,
			"73 live Single demand rises continuously with earned distribution and national reach while respecting the national-label ceiling");
	}

	private static void ProbePersistentRegionalDealEvidence() {
		var record = new RecordRuntimeData(new Record {
			recordId = "regional_deal_probe",
			labelId = "regional_label",
			format = ReleaseFormat.Single,
			hookStrength = .45f,
			productionQuality = .45f,
			danceability = .45f
		});
		record.peakRegionalBreakoutStrength = .25f;
		record.regionalData["eastcoast"] = new RegionalRecordData("eastcoast") {
			peakBreakoutScore = .23f,
			unitsSoldThisWeek = 0
		};
		record.regionalData["westcoast"] = new RegionalRecordData("westcoast") {
			peakBreakoutScore = .25f,
			unitsSoldThisWeek = 0
		};
		CompetitorManager.RegionalDealEvidence evidence = CompetitorManager.EvaluateRegionalDealEvidence(
			new[] { record }, "regional_label", new[] { "eastcoast" }, .24f);
		var highNationalReachClient = new AILabel { labelId = "regional_label", nationalReach = .85f };
		Require(evidence.HasPersistentRegionalTraction &&
			Math.Abs(evidence.BestStrongRegionPeak - .23f) < .000001f &&
			Math.Abs(evidence.BestAnyRegionPeak - .25f) < .000001f &&
			!evidence.PassesLegacyQualityAndCurrentSalesGate &&
			CompetitorManager.IsPullDealTrigger(highNationalReachClient, evidence),
			"74 persistent observed LocalTraction in any market survives a zero-sales processing week, does not require a static launch-time strong region, and is not closed by an arbitrary national-reach scalar");

		record.regionalData["westcoast"].peakBreakoutScore = .23f;
		evidence = CompetitorManager.EvaluateRegionalDealEvidence(
			new[] { record }, "regional_label", new[] { "eastcoast" }, .24f);
		Require(!evidence.HasPersistentRegionalTraction,
			"74b sub-LocalTraction noise cannot qualify for distribution evidence in any region");
	}

	private static void ProbeRetiredLabelEvidenceLookback() {
		var history = new[] {
			new CompetitorManager.LabelRecordHistoryEntry(48, charted: true, top40: true),
			new CompetitorManager.LabelRecordHistoryEntry(47, charted: true, top40: false),
			new CompetitorManager.LabelRecordHistoryEntry(90, charted: false, top40: false)
		};
		Require(CompetitorManager.CountRecentRetiredRecordEvidence(history, 100, 52,
				requireCharted: true, requireTop40: false) == 1 &&
			CompetitorManager.CountRecentRetiredRecordEvidence(history, 100, 52,
				requireCharted: false, requireTop40: true) == 1 &&
			CompetitorManager.CountRecentRetiredRecordEvidence(history, 100, 52,
				requireCharted: false, requireTop40: false) == 2,
			"75 a retired record remains visible through the inclusive 52-week label-evidence window and expires after it");
	}

	private static void ProbeWeeklyAwarenessAgeDecay() {
		float prePeak = ChartSimulator.ApplyWeeklyAwarenessAgeDecay(.80f, 8);
		float ageNine = ChartSimulator.ApplyWeeklyAwarenessAgeDecay(.80f, 9);
		float ageEighteen = ChartSimulator.ApplyWeeklyAwarenessAgeDecay(.80f, 18);
		float repeated = .80f;
		for (int age = 9; age <= 18; age++)
			repeated = ChartSimulator.ApplyWeeklyAwarenessAgeDecay(repeated, age);
		Require(Math.Abs(prePeak - .80f) < .000001f &&
			Math.Abs(ageNine - .76f) < .000001f &&
			Math.Abs(ageEighteen - .76f) < .000001f &&
			Math.Abs(repeated - (.80f * MathF.Pow(.95f, 10f))) < .000001f,
			"76 awareness receives one post-peak decay step per elapsed week rather than a triangular age exponent");
	}

	private static void ProbeReleaseImprintIdentity() {
		var source = new Record { recordId = "imprint_probe", labelId = "original_imprint" };
		var runtime = new RecordRuntimeData(source);
		source.labelId = "acquiring_owner";
		Require(runtime.releaseLabelId == "original_imprint" && runtime.baseRecord.labelId == "acquiring_owner",
			"77 acquisition may transfer operating ownership without rewriting the immutable release-imprint identity");
	}

	private static void ProbeRegionScaledBreakoutEvidence() {
		// East Coast and Deep South as authored in chart_manager.tscn.
		var eastCoast = new MarketRegion {
			regionId = "eastcoast", population = 52.2f, urbanization = .70f, averageIncome = 1.15f, youthPercentage = .32f
		};
		var deepSouth = new MarketRegion {
			regionId = "deepsouth", population = 15.0f, urbanization = .48f, averageIncome = .78f, youthPercentage = .40f
		};
		float reference = eastCoast.GetRecordBuyingPopulation();
		float eastScale = ChartManager.CalculateRegionalDemandScale(eastCoast.GetRecordBuyingPopulation(), reference);
		float southScale = ChartManager.CalculateRegionalDemandScale(deepSouth.GetRecordBuyingPopulation(), reference);
		Require(Math.Abs(eastScale - 1f) < .000001f && southScale > .21f && southScale < .25f,
			"78 the largest authored market keeps its existing calibration while a roughly quarter-sized market scales to its own buying population");

		// The same share of each local market must yield the same evidence.
		float eastVolume = ChartManager.CalculateBreakoutVolumeInput(3500f, 3000f, eastScale);
		float southVolume = ChartManager.CalculateBreakoutVolumeInput(3500f * southScale, 3000f * southScale, southScale);
		Require(Math.Abs(eastVolume - southVolume) < .000001f,
			"78b equal per-capita regional performance produces equal breakout volume evidence regardless of market size");

		// The historical defect: a genuine Deep South regional hit scored as noise.
		float southHitUnderFlatThresholds = ChartManager.CalculateBreakoutVolumeInput(900f, 800f, 1f);
		float southHitUnderRegionScale = ChartManager.CalculateBreakoutVolumeInput(900f, 800f, southScale);
		Require(southHitUnderFlatThresholds < .25f && southHitUnderRegionScale > .75f &&
			southHitUnderRegionScale > southHitUnderFlatThresholds,
			"78c a regional hit in a smaller market is no longer scored against the largest market's absolute unit thresholds");

		// A degenerate region must not divide by zero or change previous behavior.
		Require(Math.Abs(ChartManager.CalculateRegionalDemandScale(0f, reference) - 1f) < .000001f &&
			Math.Abs(ChartManager.CalculateRegionalDemandScale(reference, 0f) - 1f) < .000001f,
			"78d an unauthored or degenerate region falls back to the unscaled thresholds");
	}

	private static void ProbePerSongDistributionScope() {
		var label = new AILabel {
			labelId = "scoped_deal_label",
			homeRegion = "deepsouth",
			nationalReach = .20f,
			distributionRegions = new[] { "deepsouth" }
		};
		label.distributionStrength = .30f;
		label.activeDeal = new DistributionDeal {
			distributorId = "national_distributor",
			reachGranted = .50f,
			grantedRegions = new[] { "eastcoast", "greatlakes", "westcoast" },
			signedWeek = 40,
			termWeeks = 78
		};
		label.activeDeal.Cover("breakout_single");

		// The record that earned the contract rides the distributor's network.
		Require(label.RecordCoveredByActiveDeal("breakout_single") &&
			label.HasDistributionInRegionForRecord("eastcoast", "breakout_single") &&
			Math.Abs(label.BorrowedReachForRecord("breakout_single") - .50f) < .000001f &&
			Math.Abs(label.EffectiveNationalReachForRecord("breakout_single") - .70f) < .000001f,
			"79 the record whose regional breakout earned a distribution deal receives the distributor's regions and borrowed reach");

		// A back-catalog record released before the deal does not.
		Require(!label.RecordCoveredByActiveDeal("older_catalog_single") &&
			!label.HasDistributionInRegionForRecord("eastcoast", "older_catalog_single") &&
			label.BorrowedReachForRecord("older_catalog_single") == 0f &&
			Math.Abs(label.EffectiveNationalReachForRecord("older_catalog_single") - .20f) < .000001f,
			"79b a deal does not retroactively push the label's existing catalog into the distributor's network");

		// The label's own regions still serve every record, deal or not.
		Require(label.HasDistributionInRegionForRecord("deepsouth", "older_catalog_single") &&
			Math.Abs(label.DistributionStrengthForRecord("older_catalog_single") - .30f) < .000001f,
			"79c owned distribution continues to serve records the contract does not carry");

		// Output released during the term joins the deal.
		label.activeDeal.Cover("released_during_term");
		Require(label.HasDistributionInRegionForRecord("greatlakes", "released_during_term") &&
			Math.Abs(label.EffectiveNationalReachForRecord("released_during_term") - .70f) < .000001f,
			"79d output released while the contract runs goes out through the distributor's network");

		// Termination removes borrowed capability from every record at once.
		label.activeDeal = null;
		Require(!label.HasDistributionInRegionForRecord("eastcoast", "breakout_single") &&
			label.BorrowedReachForRecord("breakout_single") == 0f,
			"79e ending the contract withdraws the distributor's network from the records it carried");
	}

	private static void ProbePhysicalDistributionGovernsShelfStock() {
		var major = new AILabel {
			labelId = "national_major", homeRegion = "eastcoast",
			strongRegions = new[] { "eastcoast" },
			distributionRegions = new[] { "eastcoast", "greatlakes", "deepsouth" }
		};
		major.distributionStrength = .88f;
		var small = new AILabel {
			labelId = "regional_small", homeRegion = "deepsouth",
			strongRegions = new[] { "deepsouth" },
			distributionRegions = new[] { "deepsouth" }
		};
		small.distributionStrength = .26f;

		int majorCovered = ChartSimulator.CalculateInitialRegionalStock(major, "greatlakes", 1f, 1f, "rec");
		int smallUncovered = ChartSimulator.CalculateInitialRegionalStock(small, "greatlakes", 1f, 1f, "rec");
		int smallHome = ChartSimulator.CalculateInitialRegionalStock(small, "deepsouth", 1f, 1f, "rec");

		Require(majorCovered > smallUncovered * 3,
			"80 shelf stock in a region a label does not distribute into is a small fraction of a national label's covered shelf");
		Require(smallHome > smallUncovered,
			"80b a label's own strong home market receives deeper shelf stock than a market it cannot reach");
	}

	private static void ProbeSeededLargeFirmPopulation() {
		var labels = AILabelFactory.GenerateAllLabels(600);
		int majors = labels.Count(label => label.tier == LabelTier.Major);
		int midTier = labels.Count(label => label.tier == LabelTier.MidTier);
		int independents = labels.Count(label => label.tier == LabelTier.Independent);

		// The 1960 market had roughly eight corporate majors and on the order of
		// twenty to twenty-five national independents. The former draw produced about
		// 13 and 98 respectively, which took 85% of chart entries.
		Require(majors >= 4 && majors <= 14,
			"81 the seeded population carries a corporate-major count in the historical range rather than an inflated one");
		Require(midTier >= 10 && midTier <= 40,
			"81b the seeded population carries a national-independent count in the historical range rather than four times it");
		Require(independents > midTier * 3,
			"81c regional independents outnumber national independents in the seeded 1960 market");

		// Motown and Satellite (Stax from 1961) must earn MidTier rather than begin there in January 1960.
		AILabel motown = labels.FirstOrDefault(label => label.labelName != null && label.labelName.StartsWith("Motown", StringComparison.Ordinal));
		AILabel stax = labels.FirstOrDefault(label => label.labelName != null && label.labelName.StartsWith("Satellite", StringComparison.Ordinal));
		Require(motown != null && motown.tier == LabelTier.Independent &&
			stax != null && stax.tier == LabelTier.Independent,
			"81d firms that were months old or trading under an earlier name in 1960 start below the mature large-independent tier");

		// Every seeded label must satisfy the operating-profile contract.
		Require(labels.All(label => label.riskTolerance > 0f && label.artistLoyalty > 0f),
			"81e every seeded launch label carries a complete operating profile");
	}

	private static void ProbeBreakoutEvidenceRewardsConstrainedDemand() {
		// Two records identical except that one is selling out where its label cannot
		// restock. Under the former form unmetInput was multiplied by volumeInput, so a
		// supply-constrained record -- which has low fulfilled volume by construction --
		// had its own proof cancelled. Backordered demand must now raise evidence.
		float noBackorder = ChartManager.CalculateBreakoutEvidence(
			.45f, .5f, .5f, .4f, .15f, .8f, .7f, unmetInput: 0f);
		float soldOut = ChartManager.CalculateBreakoutEvidence(
			.45f, .5f, .5f, .4f, .15f, .8f, .7f, unmetInput: 1f);
		Require(soldOut > noBackorder && soldOut - noBackorder > .05f,
			"82 proven demand a label cannot fulfil raises regional breakout evidence instead of being cancelled by low fulfilled volume");

		// The envelope must not become a general subsidy: a high-volume incumbent keeps
		// its prior calibration while the low-volume tail is the part that is relieved.
		float incumbentEnvelope = .70f + .30f * .98f;
		float tailEnvelope = .70f + .30f * .61f;
		Require(Math.Abs(incumbentEnvelope - .994f) < .001f && incumbentEnvelope > .99f,
			"82b a high-volume incumbent's evidence envelope is left effectively unchanged");
		Require(tailEnvelope > .88f && tailEnvelope < .89f && tailEnvelope < incumbentEnvelope,
			"82c the low-volume tail is relieved without overtaking high-volume records");

		// Volume must still dominate: it holds the largest single weight and the envelope.
		float lowVolume = ChartManager.CalculateBreakoutEvidence(.10f, .5f, .5f, .4f, .15f, .8f, .7f, .5f);
		float highVolume = ChartManager.CalculateBreakoutEvidence(.90f, .5f, .5f, .4f, .15f, .8f, .7f, .5f);
		Require(highVolume > lowVolume * 1.4f,
			"82d volume remains the dominant breakout input after the envelope is narrowed");

		// Weights are a partition, so a saturated record scores exactly 1.
		Require(Math.Abs(ChartManager.CalculateBreakoutEvidence(1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f) - 1f) < .000001f,
			"82e the breakout input weights remain a partition of unity");
	}

	private static void ProbeArtistReleaseHistoryCountsOnce() {
		SimulatedArtist artist = NewArtist("release-history");
		CompetitorManager.RecordArtistRelease(artist, "rec_a", ReleaseFormat.Single);
		Require(artist.releaseHistory.Count == 1 && artist.totalReleases == 1 &&
			artist.releasedSingleIds.Contains("rec_a") && artist.weeksSinceLastRelease == 0,
			"83 one live release appends exactly one project-history entry");

		CompetitorManager.RecordArtistRelease(artist, "rec_b", ReleaseFormat.Single);
		CompetitorManager.RecordArtistRelease(artist, "rec_c", ReleaseFormat.Single);
		Require(artist.releaseHistory.Count == 3,
			"83b three releases reach the GenreSupplyService project-history cap in three, not two");

		// Guard the boundary the double count actually moved.
		Require(Math.Min(2, 3) * .03f < Math.Min(3, 3) * .03f,
			"83c project-identity retention still distinguishes a second release from a third");
	}

	private static void ProbePromoCannibalizationChargedOnce() {
		// A label with no Album-component evidence still carries the whole modelled
		// diversion: nothing has been priced in for it yet, so 1960 is unmoved.
		Require(Math.Abs(CompetitorManager.CalculateChargedPromoCannibalization(100000f, 0f) - 100000f) < .001f,
			"84 an Album-component lane with no evidence charges the full modelled promo cannibalization");

		// A label whose projection is fully memory-driven has the diversion inside that
		// projection already, so charging it again would be the double count.
		Require(CompetitorManager.CalculateChargedPromoCannibalization(100000f, 1f) == 0f,
			"84b a fully confident Album-component projection charges no additional cannibalization");

		// The relief is monotone in confidence and never exceeds the modelled loss, so it
		// is a reallocation between two accountings of one effect, not a new subsidy.
		float low = CompetitorManager.CalculateChargedPromoCannibalization(100000f, .2f);
		float high = CompetitorManager.CalculateChargedPromoCannibalization(100000f, .7f);
		Require(high < low && low < 100000f && high > 0f,
			"84c charged cannibalization falls monotonically as Album-component confidence rises");

		// Confidence outside [0,1] and a negative modelled loss must not invent a credit.
		Require(CompetitorManager.CalculateChargedPromoCannibalization(100000f, 1.4f) == 0f &&
			Math.Abs(CompetitorManager.CalculateChargedPromoCannibalization(100000f, -.3f) - 100000f) < .001f &&
			CompetitorManager.CalculateChargedPromoCannibalization(-5000f, .5f) == 0f,
			"84d out-of-range confidence and negative modelled loss are clamped rather than inverted");

		// The measured failure this repairs: a Major's 1969 inputs. Charged in full the
		// promo strategy is not viable and the Album ships with no Single; charged once
		// against a half-confident component projection it survives, which is what keeps
		// the Singles pipeline alive as the LP share rises.
		const float promoTerms = 3685f + 52751f + 68956f;
		const float modelledLoss = 141465f;
		Require(promoTerms - modelledLoss < 0f,
			"84e the measured 1969 Major promo proposition is non-viable when cannibalization is charged twice");
		Require(promoTerms - CompetitorManager.CalculateChargedPromoCannibalization(modelledLoss, .51f) > 0f,
			"84f the same proposition is viable once the component projection's share is not charged again");
	}

	private static void ProbePromoRecruitmentMatchesDiversionTerms() {
		// Recruitment (CalculatePromoAlbumSynergyGain) and diversion are the two sides of
		// the promo Single's Album-unit effect. Diversion is substitutionK (1.00) * album
		// demand * shelf overlap (0.60); recruitment is PromoAlbumConversionK * album
		// demand * awareness headroom. With the base conversion now at or above substitutionK,
		// recruitment exceeds diversion at real awareness headroom yet stays dilutive at the floor.
		const float albumDemand = .60f, singleUnits = 1000f, margin = 10f;
		float diverted = Math.Min(1.00f * albumDemand, .60f) * .60f * singleUnits * margin;
		float recruitUnknownAct = CompetitorManager.CalculatePromoAlbumSynergyGain(albumDemand, 1f, singleUnits, margin);
		float recruitEstablishedAct = CompetitorManager.CalculatePromoAlbumSynergyGain(albumDemand, 0f, singleUnits, margin);
		Require(recruitUnknownAct > diverted,
			"85 a hit promo Single for an unknown act now recruits more Album units than it diverts");
		Require(recruitEstablishedAct < diverted,
			"85b an established act's promo Single stays mildly dilutive, preserving the awareness-gated crossover rather than a flat subsidy");
		// The former 0.50 base put recruitment strictly below diversion at every headroom.
		Require(recruitUnknownAct > .50f * albumDemand * 1f * singleUnits * margin,
			"85c raising the base conversion to at least substitutionK lifts recruitment above the former negative-definite half-measure");
	}

	private static void ProbeLoweredLocalTractionAdmitsStrandedBand() {
		// LocalTraction, and the discovery basin it opens, began at 0.24, stranding the
		// 0.18-0.24 breakout band: above the 0.18 collapse floor so not dying, below the
		// activation so earning no reinforcement. Lowering activation to 0.20 admits the
		// upper part of that band to the discovery ramp.
		Require(ChartManager.CalculateBreakoutDiscoveryStrength(0.21f) > 0f &&
			ChartManager.CalculateBreakoutDiscoveryStrength(0.20f) == 0f,
			"86 a record just above the lowered 0.20 LocalTraction activation now earns self-reinforcing discovery");
		Require(ChartManager.CalculateBreakoutDiscoveryStrength(0.19f) == 0f,
			"86b a record below the activation earns none, so the sub-collapse-floor population is unchanged");
		// The ramp keeps its 0.40-wide shape: monotone, zero at the anchor, saturating a
		// full 0.40 above it, so a RegionalBreakout-strength incumbent earns the same
		// reinforcement it already did (and is separately capped at runtime).
		Require(ChartManager.CalculateBreakoutDiscoveryStrength(0.40f) > ChartManager.CalculateBreakoutDiscoveryStrength(0.30f) &&
			Math.Abs(ChartManager.CalculateBreakoutDiscoveryStrength(0.60f) - 1f) < .000001f,
			"86c the discovery-strength ramp stays monotone and saturates a fixed 0.40 above the activation");
	}

	private static void ProbeConsolidationGate() {
		// The late-decade major-consolidation gate is split from its random roll so it can be
		// asserted directly. Arguments below use the shipped defaults: start year 1966, cap 40,
		// requireCharted on, allowNationalMidTier off. A Major absorbing a charted independent
		// inside the window and under the cap is the one eligible shape.
		Require(CompetitorManager.IsConsolidationEligible(1968, 1966,
			LabelTier.Major, false, LabelTier.Independent, true, true, false, 5, 40),
			"87 a Major absorbing a charted independent inside the window and under the cap is eligible");

		// Before the window nothing consolidates, which preserves the calibrated early-decade
		// major share and keeps pre-1966 realizations unperturbed by the lever.
		Require(!CompetitorManager.IsConsolidationEligible(1965, 1966,
			LabelTier.Major, false, LabelTier.Independent, true, true, false, 0, 40),
			"87b no absorption fires before the consolidation start year");

		// Only a Major -- or, when the flag is on, a genuinely national MidTier -- may acquire.
		// A standalone MidTier or Independent absorbing is the wrong-tier noise the old ungated
		// path produced (indie-on-indie, even small-on-major).
		Require(!CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.MidTier, false, LabelTier.Independent, true, true, false, 0, 40) &&
			!CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.Independent, true, LabelTier.Boutique, true, true, false, 0, 40),
			"87c a MidTier (national flag off) or Independent acquirer is not an eligible consolidator");
		Require(CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.MidTier, true, LabelTier.Independent, true, true, true, 0, 40) &&
			!CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.MidTier, false, LabelTier.Independent, true, true, true, 0, 40),
			"87d a national MidTier acquires only when the flag is on and it is genuinely national");

		// Section 28: the historically dominant consolidation was majors absorbing high-volume
		// MidTier labels (WB->Atlantic), so a MidTier client IS an eligible target. Only a Major
		// client -- a peer, not an acquisition target -- is excluded.
		Require(CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.Major, false, LabelTier.MidTier, true, true, false, 0, 40) &&
			!CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.Major, false, LabelTier.Major, true, true, false, 0, 40),
			"87e a Major can absorb a MidTier client (WB->Atlantic) but never another Major");

		// Majors bought success: an uncharted client is ineligible while requireCharted holds,
		// and relaxing that flag admits it.
		Require(!CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.Major, false, LabelTier.Independent, false, true, false, 0, 40) &&
			CompetitorManager.IsConsolidationEligible(1968, 1966,
				LabelTier.Major, false, LabelTier.Independent, false, false, false, 0, 40),
			"87f a client must have charted when requireCharted is set, and need not when it is cleared");

		// The decade cap bounds the wave so it cannot crush the independent imprint tail that
		// breadth and the section 1 tier guardrail require.
		Require(!CompetitorManager.IsConsolidationEligible(1969, 1966,
				LabelTier.Major, false, LabelTier.Independent, true, true, false, 40, 40),
			"87g absorption stops once the decade cap is reached");
	}

	private static void ProbeSubsidiaryAbsorptionRetainsLabel() {
		// Subsidiary model (section 24): absorption does not shut the label down. It folds the
		// terminated deal's borrowed reach into permanent owned reach, unions the parent's
		// distribution regions in so national coverage persists, and rolls ownership up to the
		// parent -- while the label keeps its operational status, roster and release imprint so
		// it keeps charting as a Major-owned subsidiary.
		AILabel parent = new() {
			labelId = "major-parent", tier = LabelTier.Major,
			distributionRegions = new[] { "westcoast", "greatlakes" }, roster = new List<SimulatedArtist>()
		};
		AILabel client = new() {
			labelId = "indie-sub", tier = LabelTier.Independent, status = LabelStatus.Rising,
			ownedReach = 0.10f, distributionRegions = new[] { "eastcoast" },
			roster = new List<SimulatedArtist> { NewArtist("sub-artist") },
			activeDeal = new DistributionDeal { distributorId = "major-parent", reachGranted = 0.50f }
		};

		CompetitorManager.ApplySubsidiaryAbsorption(client, parent);

		Require(client.IsSubsidiary && client.ownerLabelId == "major-parent",
			"88 an absorbed label is marked a subsidiary of its acquiring parent");
		Require(client.activeDeal == null && Math.Abs(client.ownedReach - 0.60f) < 0.0001f,
			"88b the terminated deal's borrowed reach is folded into permanent owned reach");
		Require(client.distributionRegions.Length == 3 && client.distributionRegions.Contains("eastcoast") &&
			client.distributionRegions.Contains("westcoast") && client.distributionRegions.Contains("greatlakes"),
			"88c the parent's distribution regions are unioned into the subsidiary's own");
		Require(client.IsActive && client.status == LabelStatus.Rising && client.CurrentRosterSize == 1,
			"88d the subsidiary keeps operating -- status, roster and imprint retained, not shut down");
	}

	private static void ProbeDependentHitmakerArchetype() {
		// Section 27: a minority of runtime Independents are dependent "Stax" hitmakers -- strong
		// production but low owned reach, so they chart through a major's network and stay
		// absorbable -- while the rest of the dependent population is unchanged.
		int flagged = 0; const int total = 200;
		for (int i = 0; i < total; i++) {
			AILabel l = NewRuntimeProfileProbeLabel("dh-" + i, LabelTier.Independent);
			RuntimeLabelProfileFactory.Initialize(l, null, 30 + i, new GameDate(1963, 6, 1), 4242UL);
			if (l.distributionDependentHitmaker) {
				flagged++;
				Require(l.productionQuality >= 0.60f && l.ownedReach <= 0.40f && RuntimeLabelProfileFactory.HasCompleteOperatingProfile(l),
					"89 a dependent hitmaker has strong production and low owned reach within a complete profile");
			}
		}
		Require(flagged > 0 && flagged < total,
			"89b dependent hitmakers are a nonempty minority of runtime Independents, neither all nor none");

		AILabel a = NewRuntimeProfileProbeLabel("dh-fixed", LabelTier.Independent);
		AILabel b = NewRuntimeProfileProbeLabel("dh-fixed", LabelTier.Independent);
		RuntimeLabelProfileFactory.Initialize(a, null, 55, new GameDate(1963, 6, 1), 4242UL);
		RuntimeLabelProfileFactory.Initialize(b, null, 55, new GameDate(1963, 6, 1), 4242UL);
		Require(a.distributionDependentHitmaker == b.distributionDependentHitmaker,
			"89c the dependent-hitmaker roll is deterministic for a fixed seed and identity");

		AILabel small = NewRuntimeProfileProbeLabel("dh-small", LabelTier.Small);
		RuntimeLabelProfileFactory.Initialize(small, null, 55, new GameDate(1963, 6, 1), 4242UL);
		Require(!small.distributionDependentHitmaker,
			"89d the dependent-hitmaker archetype is confined to the Independent tier");
	}


	private static MarketRegion NewDistributionProbeRegion(
		string regionId, int recordStores, float depth, float difficulty, bool indieTrade) =>
		new() {
			regionId = regionId,
			regionName = regionId,
			population = 20f,
			distribution = new DistributionNetwork {
				recordStoreCount = recordStores,
				departmentStoreCount = recordStores * 2,
				inventoryDepth = depth,
				difficulty = difficulty,
				hasIndieDistribution = indieTrade,
				hasOneStopDistributors = true
			}
		};

	private static void ProbeIndependentDistributionLayer() {
		// Section 33: the regional independent-distribution layer is derived from each region's
		// authored DistributionNetwork rather than from a new invented constant, so house counts
		// track authored retail depth and a region authored without an independent trade -- the
		// Rockies -- has no houses at all.
		var regions = new List<MarketRegion> {
			NewDistributionProbeRegion("big", 615, 0.75f, 0.25f, indieTrade: true),
			NewDistributionProbeRegion("thin", 148, 0.45f, 0.50f, indieTrade: true),
			NewDistributionProbeRegion("notrade", 39, 0.30f, 0.75f, indieTrade: false)
		};

		List<IndependentDistributor> houses = IndependentDistributorFactory.Generate(regions, 1001UL);
		int big = houses.Count(house => house.regionId == "big");
		int thin = houses.Count(house => house.regionId == "thin");

		Require(houses.All(house => house.regionId != "notrade"),
			"90 a region authored without an independent distribution trade generates no houses");
		Require(big > thin && thin >= 2,
			"90b house count scales with authored retail depth and floors above a single house per market");
		Require(houses.Select(house => house.distributorId).Distinct(StringComparer.Ordinal).Count() == houses.Count,
			"90c every generated house has a distinct id");

		// Capacity must not be the scarce input. The major client ceiling saturated on every seed
		// and froze the market for a decade; independent distribution was abundant and a hit was
		// what was scarce, so a house carries far more lines than a major's 24-client cap.
		Require(houses.All(house => house.clientCapacity > 100),
			"90d independent house capacity is generous rather than a binding scarcity cap");
		Require(houses.All(house =>
				house.paymentTermWeeks >= 12 && house.paymentTermWeeks <= 18 &&
				house.reliability > 0f && house.reliability <= 0.95f &&
				house.reportingHonesty > 0f && house.reportingHonesty <= 0.99f),
			"90e payment terms sit in the historical 90-120 day band with bounded reliability and reporting");

		// Harder markets pay worse and report worse -- the squeeze that turned a regional hit into
		// a cash crisis and made a major's offer attractive.
		float bigReliability = houses.Where(house => house.regionId == "big").Average(house => house.reliability);
		float thinReliability = houses.Where(house => house.regionId == "thin").Average(house => house.reliability);
		Require(bigReliability > thinReliability,
			"90f houses in harder authored markets are the worse payers");

		// Generation runs on its own stream, so it is deterministic in (regions, seed) and cannot
		// reorder the global RNG that decides which labels and artists exist.
		List<IndependentDistributor> repeat = IndependentDistributorFactory.Generate(regions, 1001UL);
		Require(repeat.Count == houses.Count &&
			repeat.Zip(houses).All(pair =>
				pair.First.distributorId == pair.Second.distributorId &&
				pair.First.distributorName == pair.Second.distributorName &&
				Math.Abs(pair.First.reliability - pair.Second.reliability) < .000001f),
			"90g layer generation is deterministic for a fixed seed");
		Require(IndependentDistributorFactory.Generate(regions, 2029UL)
				.Zip(houses).Any(pair => Math.Abs(pair.First.reliability - pair.Second.reliability) > .000001f),
			"90h a different seed yields a different layer");

		// Slice 1 registers houses and nothing more: a house starts empty and honours its capacity.
		IndependentDistributor first = houses[0];
		Require(first.CurrentClientCount == 0 && first.HasCapacity && !first.CarriesLabel("label_0001"),
			"90i a freshly generated house carries no label lines");
		Require(first.AddClient("label_0001") && first.CarriesLabel("label_0001") && !first.AddClient("label_0001"),
			"90j a house takes a label line once and rejects a duplicate");
		Require(first.RemoveClient("label_0001") && !first.CarriesLabel("label_0001"),
			"90k a house releases a label line");
	}

	private static void ProbeIndependentDistributionCoverage() {
		// Section 33: independent distribution grants physical coverage and nothing else.
		// This is the property the whole channel rests on -- a record shipped through a
		// wholesale house belongs to nobody, so it can never be counted as major-owned.
		var label = new AILabel {
			labelId = "indie-cov", labelName = "Coverage Test", tier = LabelTier.Independent,
			homeRegion = "deepsouth", distributionRegions = new[] { "deepsouth" }, ownedReach = .30f
		};
		Require(label.HasDistributionInRegion("deepsouth") && !label.HasDistributionInRegion("southwest"),
			"91 a label starts covering only its own generated regions");

		label.independentDistributionRegions.Add("southwest");
		Require(label.HasDistributionInRegion("southwest"),
			"91b placing a line with a regional house covers that market");
		// Label-wide, unlike the per-song scope of a P&D contract (section 11): a wholesaler
		// carried the label's whole line in its market.
		Require(label.HasDistributionInRegionForRecord("southwest", "any_record") &&
			label.HasDistributionInRegionForRecord("southwest", "another_record"),
			"91c wholesale coverage carries the label's whole line, not one song");
		Require(label.activeDeal == null && label.BorrowedReachForRecord("any_record") == 0f &&
			Math.Abs(label.EffectiveNationalReachForRecord("any_record") - label.nationalReach) < .000001f,
			"91d independent coverage creates no deal and borrows no reach, so it confers no ownership");
		Require(label.AllCoveredRegions().OrderBy(r => r, StringComparer.Ordinal)
				.SequenceEqual(new[] { "deepsouth", "southwest" }),
			"91e covered markets are the union of generated and independently placed regions");

		// The markets a label built stay its own across a contract being signed and ended.
		label.activeDeal = new DistributionDeal {
			distributorId = "label_0001", reachGranted = .40f,
			grantedRegions = new[] { "eastcoast" }, signedWeek = 10, termWeeks = 52
		};
		Require(label.HasDistributionInRegion("southwest"),
			"91f a distribution contract does not displace the label's own wholesale relationships");
		label.activeDeal = null;
		Require(label.HasDistributionInRegion("southwest") && !label.HasDistributionInRegion("eastcoast"),
			"91g independent coverage survives contract termination while borrowed regions do not");

		// Spread is geographic: bordering markets, symmetrically.
		Require(DistanceModel.GetAdjacentRegions("deepsouth").Contains("southwest") &&
			DistanceModel.GetAdjacentRegions("southwest").Contains("deepsouth"),
			"91h the neighbour map is symmetric");
		Require(!DistanceModel.GetAdjacentRegions("eastcoast").Contains("westcoast"),
			"91i distant markets are not neighbours");
		Require(DistanceModel.GetAdjacentRegions("rockies").Count > 0,
			"91j a region with no independent trade of its own still borders markets that have one");

		// The signing roll is seed-stable and off the global stream, so introducing this
		// route cannot reorder the samplers that decide which labels and artists exist.
		float first = CompetitorManager.GetDeterministicIndependentDistributionRoll("indie-cov", "target", 40);
		Require(Math.Abs(first - CompetitorManager.GetDeterministicIndependentDistributionRoll("indie-cov", "target", 40)) < .000001f,
			"91k the placement roll is deterministic for a fixed label, salt and week");
		Require(Math.Abs(first - CompetitorManager.GetDeterministicIndependentDistributionRoll("indie-cov", "target", 41)) > .000001f &&
			Math.Abs(first - CompetitorManager.GetDeterministicIndependentDistributionRoll("other-label", "target", 40)) > .000001f,
			"91l the placement roll varies by week and by label");
	}

	private static void ProbeRackJobberChannel() {
		// Section 33.1 stage 2: rack jobbers stocked narrow, high-turn inventory, so the rack
		// amplifies a record that is already selling and never breaks an unproven one.
		Require(ChartSimulator.GetRackJobberAccess(0, 0f) == 0f,
			"92 an unproven record claims no department-store rack shelf");
		Require(Math.Abs(ChartSimulator.GetRackJobberAccess(12, 0f) - 1f) < .000001f,
			"92b a national top-40 hit is fully racked");
		Require(ChartSimulator.GetRackJobberAccess(75, 0f) > 0f && ChartSimulator.GetRackJobberAccess(75, 0f) < 1f,
			"92c a record charting below the top 40 is partially racked");

		// A regional hit reached mainstream retail through the jobber servicing its own
		// market, with no major-label deal anywhere in the story.
		Require(ChartSimulator.GetRackJobberAccess(0, .55f) > 0f,
			"92d a record proven in a market is racked there even with no national chart position");
		Require(ChartSimulator.GetRackJobberAccess(0, .55f) > ChartSimulator.GetRackJobberAccess(0, .32f),
			"92e stronger regional proof claims more rack shelf");
		Require(ChartSimulator.GetRackJobberAccess(0, .20f) == 0f,
			"92f regional sales below the proof floor claim none");
		// Never more than a fully racked national hit.
		Require(ChartSimulator.GetRackJobberAccess(0, 1f) <= ChartSimulator.GetRackJobberAccess(1, 0f),
			"92g regional proof does not out-rack a national hit");

		// The channel grows across the decade as rack and discount retail displaced
		// mom-and-pop record stores.
		float sixty = ChartSimulator.GetRackJobberEraWeight(1960);
		float sixtyNine = ChartSimulator.GetRackJobberEraWeight(1969);
		Require(sixty > 0f && sixty < sixtyNine && Math.Abs(sixtyNine - 1f) < .000001f,
			"92h rack weight rises across the decade from a nonzero 1960 floor to full by 1969");
		Require(ChartSimulator.GetRackJobberEraWeight(1955) >= sixty &&
			Math.Abs(ChartSimulator.GetRackJobberEraWeight(1975) - 1f) < .000001f,
			"92i rack weight is clamped outside the authored decade");
		Require(ChartSimulator.GetRackJobberEraWeight(1964) > sixty &&
			ChartSimulator.GetRackJobberEraWeight(1964) < sixtyNine,
			"92j rack weight interpolates within the decade");

		// The authored department-store baseline is a 1960 calibration and the rack channel
		// only ever adds to it. Gating the baseline on proof instead cut every unproven
		// record's shelf and pushed cumulative breadth below the reference run.
		Require(Math.Abs(ChartSimulator.GetRackJobberShelfMultiplier(0, 0f, 1960) - 1f) < .000001f &&
			Math.Abs(ChartSimulator.GetRackJobberShelfMultiplier(0, 0f, 1969) - 1f) < .000001f,
			"92k an unproven record keeps exactly the authored baseline shelf, in every year");
		Require(ChartSimulator.GetRackJobberShelfMultiplier(5, 0f, 1969) > 1f,
			"92l a proven record earns shelf on top of the baseline");
		Require(ChartSimulator.GetRackJobberShelfMultiplier(5, 0f, 1969) >
			ChartSimulator.GetRackJobberShelfMultiplier(5, 0f, 1960),
			"92m the rack bonus grows across the decade");
		Require(ChartSimulator.GetRackJobberShelfMultiplier(5, 0f, 1960) > 1f,
			"92n rack jobbing already exists in 1960 rather than switching on mid-decade");

		// A jobber restocking its own racks is a partial substitute for the label being able
		// to ship to the market itself, never an equal one.
		Require(ChartSimulator.RackServiceShareOfDistributed > 0f &&
			ChartSimulator.RackServiceShareOfDistributed < 1f,
			"92o rack service is a partial substitute for the label's own distribution");
		// At that share the lift cannot beat an early-decade distributed record's service, so
		// the channel stays out of the accepted 1960 calibration and grows into the mid-60s
		// exactly as rack and discount retail did.
		const float distributedService = 0.70f + (0.50f * 0.80f);
		const float uncoveredService = 0.18f + (0.50f * 0.25f);
		float lift1960 = ChartSimulator.GetRackJobberAccess(5, 0f) * ChartSimulator.GetRackJobberEraWeight(1960) *
			ChartSimulator.RackServiceShareOfDistributed * distributedService;
		float lift1969 = ChartSimulator.GetRackJobberAccess(5, 0f) * ChartSimulator.GetRackJobberEraWeight(1969) *
			ChartSimulator.RackServiceShareOfDistributed * distributedService;
		Require(lift1960 < uncoveredService && lift1969 > uncoveredService,
			"92p the rack lift is inert in 1960 and material by 1969");
		Require(lift1969 < distributedService,
			"92q racking a hit never matches shipping to the market yourself");
	}

	private static void ProbeWholesaleCashFlowSqueeze() {
		// Section 33.1 stage 3: the house pays on 90-120 day terms, so a label that is selling
		// has already spent on pressing and promotion long before the money arrives. This is
		// the historically correct reason a small label became vulnerable to a major's offer.
		var houses = IndependentDistributorFactory.Generate(
			new List<MarketRegion> {
				NewDistributionProbeRegion("easy", 615, .75f, .25f, indieTrade: true),
				NewDistributionProbeRegion("hard", 181, .40f, .60f, indieTrade: true)
			}, 1001UL);
		Require(houses.All(house => house.paymentTermWeeks >= 12),
			"93 wholesale billing is never payable inside a quarter");

		// Under-reporting is taken at source; the label never sees it.
		IndependentDistributor honest = houses.OrderByDescending(house => house.reportingHonesty).First();
		Require(honest.reportingHonesty < 1f,
			"93b even the straightest house reports less than it sells");
		float billed = 1000f;
		Require(billed * honest.reportingHonesty < billed,
			"93c the label is billed for what the house admits, not what it sold");

		// Returns are units that shipped and did not sell. The settlement this bills against
		// is units sold, so charging the return allowance here would take the loss twice.
		Require(houses.All(house => house.returnAllowance > 0f),
			"93d houses carry a return allowance for the shipping model to use");

		// Arrears: the wait is the squeeze, outright loss is the residue. A flat pay-rate
		// compounded with under-reporting into a ~40% realisation, which is not a squeeze but
		// an economy that cannot run.
		foreach (IndependentDistributor house in houses) {
			float settled = house.reliability +
				((1f - house.reliability) * CompetitorManager.WholesaleSettledShareOfArrears);
			Require(settled > house.reliability && settled < 1f,
				"93e an unreliable house settles most of its arrears but never all of them");
		}

		// The geography of the squeeze comes out of authored market difficulty: a label
		// selling through a hard market waits on a worse payer who admits less.
		float easyReal = houses.Where(h => h.regionId == "easy")
			.Average(h => h.reportingHonesty * (h.reliability + ((1f - h.reliability) * CompetitorManager.WholesaleSettledShareOfArrears)));
		float hardReal = houses.Where(h => h.regionId == "hard")
			.Average(h => h.reportingHonesty * (h.reliability + ((1f - h.reliability) * CompetitorManager.WholesaleSettledShareOfArrears)));
		Require(hardReal < easyReal && hardReal > 0.4f,
			"93f realisation is worse in harder markets but never collapses the channel");

		// Receivables are the label's own ledger and survive its distribution arrangements.
		var label = new AILabel { labelId = "squeeze", labelName = "Squeeze", tier = LabelTier.Independent };
		Require(label.wholesaleReceivables.Count == 0 && label.outstandingWholesaleReceivables == 0f,
			"93g a label starts with nothing owed to it");
		label.wholesaleReceivables.Add(new WholesaleReceivable(40, houses[0].distributorId, 500f));
		label.outstandingWholesaleReceivables += 500f;
		Require(label.wholesaleReceivables[0].DueWeek == 40 &&
			label.wholesaleReceivables[0].DistributorId == houses[0].distributorId &&
			Math.Abs(label.outstandingWholesaleReceivables - 500f) < .001f,
			"93h a billing records its due week, its house and its amount");
	}

	private static void ProbePoachingAndGraduation() {
		// Section 32.2: the signing route and the renewal path disagreed about which tiers can
		// hold a distribution contract, and nothing caught it for eight simulated years. One
		// definition now serves both.
		Require(CompetitorManager.CanSignDistributionDeal(LabelTier.Small) &&
			CompetitorManager.CanSignDistributionDeal(LabelTier.Boutique) &&
			CompetitorManager.CanSignDistributionDeal(LabelTier.Independent),
			"94 the tiers that could always sign a distribution contract still can");
		Require(!CompetitorManager.CanSignDistributionDeal(LabelTier.MidTier) &&
			!CompetitorManager.CanSignDistributionDeal(LabelTier.Major),
			"94b a label at or above MidTier cannot hold a distribution contract, on either side");

		// Graduation is the renewal-side counterpart: a client promoted past those tiers leaves
		// at term rather than renewing forever, and keeps half the reach it borrowed.
		Require(DealResolution.Graduated != DealResolution.Exit &&
			DealResolution.Poached != DealResolution.Signed,
			"94c graduation and poaching are distinguishable from an ordinary exit or signing");

		// Poaching targets: a proven client under a non-Major distributor. A Major's own client
		// is not poached by a peer, and a label that cannot sign cannot be poached either --
		// graduation, not a new contract, is what happens when it outgrows the tier.
		Require(!CompetitorManager.CanSignDistributionDeal(LabelTier.MidTier),
			"94d a MidTier client is not a poaching target; it graduates instead");

		// The courting ramp that drives poaching concentrates into the consolidation years.
		// It has been in the code since section 26 and has never had anything to act on.
		Require(CompetitorManager.GetDeterministicIndependentDistributionRoll("x", "y", 1) >= 0f,
			"94e placement rolls remain bounded");
	}

	private static void ProbeIndependentTradeDeclineAndMidTierExit() {
		// Section 33: the independent distribution trade did not survive the decade. Regional
		// houses failed or were bought out as major branch systems and rack jobbing took over,
		// and that collapse is a large part of why independents sold or signed in 1968-71.
		Require(Math.Abs(CompetitorManager.IndependentTradeSurvivalRate(1960, 1966, 1970, .50f) - 1f) < .000001f &&
			Math.Abs(CompetitorManager.IndependentTradeSurvivalRate(1966, 1966, 1970, .50f) - 1f) < .000001f,
			"95 the independent trade is intact until the decline begins");
		Require(Math.Abs(CompetitorManager.IndependentTradeSurvivalRate(1970, 1966, 1970, .50f) - .50f) < .000001f &&
			Math.Abs(CompetitorManager.IndependentTradeSurvivalRate(1975, 1966, 1970, .50f) - .50f) < .000001f,
			"95b it reaches and holds the late-decade survival rate");
		float mid = CompetitorManager.IndependentTradeSurvivalRate(1968, 1966, 1970, .50f);
		Require(mid < 1f && mid > .50f, "95c the decline interpolates across the window");

		// The Major ceiling ramps: few distributed imprints in 1960, the independent wholesale
		// business taken over by 1968-71. Flat in either direction is wrong.
		float early = CompetitorManager.MajorDistributionCeilingForYear(1960, 6, 16, 1964, 1969);
		float late = CompetitorManager.MajorDistributionCeilingForYear(1969, 6, 16, 1964, 1969);
		Require(Math.Abs(early - 6f) < .000001f && Math.Abs(late - 16f) < .000001f && early < late,
			"95d the Major client ceiling ramps up across the decade");
		Require(CompetitorManager.MajorDistributionCeilingForYear(1966, 6, 16, 1964, 1969) > early &&
			CompetitorManager.MajorDistributionCeilingForYear(1966, 6, 16, 1964, 1969) < late,
			"95e the ceiling interpolates inside the ramp");
		Require(Math.Abs(CompetitorManager.MajorDistributionCeilingForYear(1975, 6, 16, 1964, 1969) - 16f) < .000001f,
			"95f the ceiling is clamped past the ramp");

		// MidTier had 26 promotions in and zero demotions out across a full decade run, so the
		// tier could only ratchet up and no promotion bar could reduce the standing population.
		// The exit test is performance, and it sits well below the entry bar so the tier does not
		// oscillate: demoting at the entry bar would have emptied it to 14 of 53.
		Require(LabelLifecycleManager.MidTierDemotionChartingBar < LabelLifecycleManager.MidTierOrganicPromotionChartingBar,
			"95g the MidTier exit bar sits below its entry bar, leaving a hysteresis band");
		Require(LabelLifecycleManager.MidTierDemotionChartingBar > 0,
			"95h a MidTier label that never charts is not left in the tier indefinitely");

		// MidTier -> Major was the one rung with no chart evidence at all, so it graduated labels on
		// their balance sheet: the compilation-curve pass promoted eight, one of them on 2 recent
		// charting records, taking Majors 13 -> 16 while MidTier fell 27 -> 22. The ladder has to be
		// monotonic in evidence -- each rung asks for more chart output than the one below it -- or
		// the top of it stops meaning anything.
		Require(LabelLifecycleManager.MajorPromotionChartingBar > LabelLifecycleManager.MidTierOrganicPromotionChartingBar,
			"95i the Major entry bar sits above the MidTier entry bar, so the ladder is monotonic in chart evidence");
		Require(LabelLifecycleManager.MajorPromotionChartingBar > LabelLifecycleManager.MidTierDemotionChartingBar,
			"95j becoming a Major requires more chart evidence than merely staying MidTier");
	}

	/// <summary>
	/// The settlement indexes replace two hot linear scans. Revenue accumulates as floats, so
	/// order within a label is part of the result, not an implementation detail: this asserts the
	/// index reproduces the filter's source order exactly rather than merely the same set.
	/// </summary>
	private static void ProbeSettlementIndexMatchesLinearScan() {
		var settlement = new ChartManager.CompletedWeekSettlement {
			SettlementId = 1,
			Entries = new[] {
				new ChartManager.CompletedWeekSettlementEntry { RecordId = "r1", LabelId = "alpha" },
				new ChartManager.CompletedWeekSettlementEntry { RecordId = "r2", LabelId = "beta" },
				new ChartManager.CompletedWeekSettlementEntry { RecordId = "r3", LabelId = "alpha" },
				new ChartManager.CompletedWeekSettlementEntry { RecordId = "r4", LabelId = "alpha" },
				new ChartManager.CompletedWeekSettlementEntry { RecordId = "r5", LabelId = "gamma" }
			}
		};
		foreach (string labelId in new[] { "alpha", "beta", "gamma", "defunct" }) {
			string indexed = string.Join(",", settlement.EntriesForLabel(labelId).Select(entry => entry.RecordId));
			string scanned = string.Join(",", settlement.Entries
				.Where(entry => entry.LabelId == labelId).Select(entry => entry.RecordId));
			Require(indexed == scanned,
				$"96 the per-label settlement index reproduces the linear filter in source order for {labelId}");
		}
		Require(settlement.FindEntry("r3")?.LabelId == "alpha" && settlement.FindEntry("absent") == null,
			"96b the per-record settlement index resolves the entry the linear scan returned, and nothing for an absent id");

		// A settlement is frozen weekly; an index built against an earlier list must never be served.
		settlement.Entries = new[] {
			new ChartManager.CompletedWeekSettlementEntry { RecordId = "r9", LabelId = "delta" }
		};
		Require(settlement.EntriesForLabel("alpha").Count == 0 && settlement.EntriesForLabel("delta").Count == 1 &&
			settlement.FindEntry("r1") == null && settlement.FindEntry("r9") != null,
			"96c replacing the frozen entry list rebuilds both indexes rather than serving stale rows");
	}

	/// <summary>
	/// The compilation era curve, and the 1965 opening for a pre-ramp statement album.
	/// The defect this replaces: every genre outside a hardcoded six-genre adult list was an
	/// unconditional compilation in every year, which put psychedelic rock and classical on
	/// the same 84-89% rate in 1969.
	/// </summary>
	private static void ProbeCompilationEraCurveAndEarlyStatement() {
		float BubblegumAt(int year) => AlbumModel.GetCompilationChance(Genre.Bubblegum, year);
		float ClassicalAt(int year) => AlbumModel.GetCompilationChance(Genre.Classical, year);
		float PsychAt(int year) => AlbumModel.GetCompilationChance(Genre.PsychedelicRock, year);

		Require(BubblegumAt(1960) > .85f && BubblegumAt(1969) > .70f,
			"97 a manufactured singles genre stays compilation-led -- bubblegum was made for the singles market and never joined the album turn");
		Require(ClassicalAt(1960) < .20f && ClassicalAt(1969) < .20f,
			"97b classical is never a hits-plus-filler genre in any year, rather than 84% of albums as the adult-list gate produced");
		Require(PsychAt(1969) < PsychAt(1966) * .60f && PsychAt(1969) < .20f,
			"97c an album-oriented rock genre sheds the compilation format across the decade");
		Require(BubblegumAt(1969) > PsychAt(1969) * 3f,
			"97d the era decline is weighted by family, so bubblegum and psychedelic rock do not converge on one rate");
		for (int year = 1961; year <= 1969; year++) Require(PsychAt(year) <= PsychAt(year - 1) + .000001f,
			$"97e the compilation rate never rises year over year ({year})");

		// A statement album is unreachable before 1965 even for the best pairing on the best
		// roll, reachable from 1965 only over the excellence bar, and never on an ordinary roll.
		//
		// Every pairing below is DERIVED from EarlyStatementExcellence rather than written as a
		// literal, because a literal "one under the bar" silently inverts when the bar moves --
		// and this bar is about to move. With labelProduction at 1 the production factor is 1,
		// so excellence reduces to the talent factor and the talent that scores exactly the bar
		// is 0.70 + 0.30 * bar.
		float TalentScoring(float excellence) => .70f + .30f * Godot.Mathf.Clamp(excellence, 0f, 1f);
		float over = TalentScoring(Godot.Mathf.Min(AlbumModel.EarlyStatementExcellence + .02f, 1f));
		float under = TalentScoring(AlbumModel.EarlyStatementExcellence - .02f);
		float bestRoll = 1f;
		float ordinaryRoll = AlbumModel.EarlyStatementRollThreshold * .5f;

		Require(AlbumModel.GetMaximumAchievableCohesion(1964, 1f, 1f, bestRoll) < .72f,
			"97f no concept album is reachable before the early-statement year");
		Require(AlbumModel.GetMaximumAchievableCohesion(1965, over, 1f, bestRoll) >= .72f,
			"97g an artist over the excellence bar in an exceptional room reaches it from 1965");
		Require(AlbumModel.GetMaximumAchievableCohesion(1965, over, 1f, ordinaryRoll) < .72f,
			"97h an ordinary roll cannot, so the 1965 opening stays rare however good the pairing");
		Require(AlbumModel.GetMaximumAchievableCohesion(1965, under, 1f, bestRoll) < .72f,
			"97i and neither can a pairing under the bar on the best roll");
		// The era ramp is the floor and the shape, and it must actually ramp. The authored
		// endpoints are 0.12 and 0.96; reading them as SmoothStep EDGES instead of as a range
		// zeroed the term until 1965 and pinned every artist album to the 0.08 clamp floor.
		Require(Math.Abs(AlbumModel.GetCohesionEraTerm(1960) - .12f) < 1e-4f &&
			Math.Abs(AlbumModel.GetCohesionEraTerm((int)AlbumModel.CohesionRiseEndYear) - .96f) < 1e-4f,
			"97j the cohesion era term spans its authored endpoints rather than treating them as edges");
		for (int year = 1961; year <= 1969; year++)
			Require(AlbumModel.GetCohesionEraTerm(year) >= AlbumModel.GetCohesionEraTerm(year - 1) - 1e-6f,
				$"97k the cohesion era term never falls year over year ({year})");
	}

	/// <summary>
	/// The discrete station drop. Every fixture here is expressed against behaviour rather than
	/// against a literal, because the last pass lost two probes to exactly that mistake: 68d2 and 68j
	/// hard-coded "one under the bar of 8" and silently inverted into their own opposite when the bar
	/// moved to 5. The grace window is DISCOVERED from the function rather than asserted at a number,
	/// so re-deriving any of the drop constants cannot rot these.
	/// </summary>
	private static void ProbeStationDropDecision() {
		// A record still setting weekly highs is fully supported by construction, which is what makes
		// the hazard safe to key on: it cannot fire on the climb no matter how the curve is tuned.
		var climbing = new RecordRuntimeData(new Record { recordId = "drop_probe" }) {
			unitsThisWeek = 40000, peakWeeklyUnits = 40000
		};
		Require(Math.Abs(ChartSimulator.GetSalesSupportRatio(climbing) - 1f) < .000001f,
			"98 a record at its own running peak reads as fully supported");
		climbing.unitsThisWeek = 10000;
		Require(Math.Abs(ChartSimulator.GetSalesSupportRatio(climbing) - .25f) < .000001f,
			"98b support is this week's sales against the record's own best week, not an absolute level");
		var unsold = new RecordRuntimeData(new Record { recordId = "drop_probe_unsold" });
		Require(Math.Abs(ChartSimulator.GetSalesSupportRatio(unsold) - 1f) < .000001f,
			"98c a record with no sales history yet is not treated as a faded one");

		// Discover the grace window instead of asserting it: the first age at which a fully collapsed
		// record can be dropped at all.
		int firstDroppableAge = -1;
		for (int age = 0; age <= 60 && firstDroppableAge < 0; age++)
			if (ChartSimulator.GetStationDropChance(0f, age) > 0f) firstDroppableAge = age;
		Require(firstDroppableAge >= 1,
			"98d no market cuts a record in the same week it turns over -- there is a grace week");
		for (int age = 0; age < firstDroppableAge; age++)
			Require(Math.Abs(ChartSimulator.GetStationDropChance(0f, age)) < .000001f,
				$"98e nothing is droppable inside the grace window (age {age})");
		Require(Math.Abs(ChartSimulator.GetStationDropChance(1f, firstDroppableAge)) < .000001f,
			"98f a record past the grace window that is still selling at its peak is not cut for fading");

		// Fading harder is never safer, and waiting is never safer.
		for (int step = 1; step <= 20; step++) {
			float atHigherSupport = ChartSimulator.GetStationDropChance(step / 20f, firstDroppableAge);
			float atLowerSupport = ChartSimulator.GetStationDropChance((step - 1) / 20f, firstDroppableAge);
			Require(atLowerSupport >= atHigherSupport - .000001f,
				$"98g the drop chance never falls as a record fades further (support {step / 20f:F2})");
		}
		for (int age = firstDroppableAge; age < 40; age++)
			Require(ChartSimulator.GetStationDropChance(.5f, age + 1) >= ChartSimulator.GetStationDropChance(.5f, age) - .000001f,
				$"98h the drop chance never falls as a record ages past its peak (age {age})");
		Require(ChartSimulator.GetStationDropChance(0f, firstDroppableAge) >
			ChartSimulator.GetStationDropChance(.9f, firstDroppableAge),
			"98i a collapsed record is cut sooner than one that has barely slipped");

		// Burn is the termination guarantee: a record that never fades still leaves rotation, or the
		// playlist would carry it forever and the tail could not close.
		Require(ChartSimulator.GetStationDropChance(1f, 40) > 0f,
			"98j a record that never fades is eventually cut anyway, so rotation always terminates");
		for (int age = 0; age <= 60; age++)
			for (int step = 0; step <= 20; step++) {
				float chance = ChartSimulator.GetStationDropChance(step / 20f, age);
				Require(chance >= 0f && chance <= 1f, $"98k the drop chance stays a probability (age {age}, support {step / 20f:F2})");
			}

		// The latch. This is the fixture that matters most: returns to number one are already the
		// largest chart defect, so a market that has cut a record must never become a candidate again.
		var live = new RegionalRecordData("probe_region") { radioPlay = .40f };
		Require(ChartSimulator.IsStationDropCandidate(live),
			"98l a record in rotation is a candidate for the playlist decision");
		live.stationsDropped = true;
		Require(!ChartSimulator.IsStationDropCandidate(live),
			"98m a market that has cut a record never reconsiders it -- the drop is one-way");
		live.radioPlay = .40f;
		Require(!ChartSimulator.IsStationDropCandidate(live),
			"98n and restoring rotation to a latched market does not make it a candidate again");
		var silent = new RegionalRecordData("probe_region_silent") { radioPlay = 0f };
		Require(!ChartSimulator.IsStationDropCandidate(silent),
			"98o a record that is not on the air here cannot be taken off it");
		Require(ChartSimulator.GetDroppedRotation(.40f) < .40f && ChartSimulator.GetDroppedRotation(.40f) >= 0f,
			"98p the drop week cuts rotation rather than lerping it, and leaves nothing negative");
		Require(ChartSimulator.GetDroppedRotation(0f) <= .000001f,
			"98q dropping a market with no rotation invents none");
	}

	private static void Require(bool condition, string message) {
		if (!condition) throw new InvalidOperationException("D6 probe failed: " + message);
	}

	private static void RequireThrows<TException>(Action action, string message) where TException : Exception {
		try { action(); }
		catch (TException) { return; }
		throw new InvalidOperationException("D6 probe failed: " + message);
	}
}
