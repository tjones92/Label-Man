using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Headless verification for the full-world save (player-loop-cleanup). Runs the generated AI world forward
/// a few weeks, then round-trips the world snapshot: Capture -> serialize (A) -> deserialize -> Apply
/// (rehydrate in place) -> Capture -> serialize (B). A byte-identical A == B proves the capture/rehydrate
/// pair is lossless for every world section implemented so far -- any field that is captured but not restored
/// (or vice versa) shows up as a diff. This is the plan's "round-trip byte-identity" check.
///
/// Launch (mirrors ChartAuditRunner), e.g.:
///   Godot_console.exe --headless --path . SimTools/SaveLoadRoundTripRunner.tscn -- \
///     --weeks=26 --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
///
/// Exit code 0 = PASS, 1 = FAIL (diff printed), 3 = error.
/// </summary>
public partial class SaveLoadRoundTripRunner : Node {
	public override void _Ready() {
		try {
			if (OS.GetCmdlineUserArgs().Contains("--opening-chart-check")) { OpeningChartChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--act-history-check")) { ActHistoryChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--act-collaborators-check")) { ActCollaboratorChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--act-expectations-check")) { ActExpectationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--act-arcs-check")) { ActArcChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--act-persona-check")) { ActPersonaChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--act-genre-anchor-check")) { ActGenreAnchorChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--opening-following-check")) { OpeningFollowingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--group-fandom-decay-check")) { GroupFandomDecayChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--local-type-mix-check")) { LocalTypeMixChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--period-singles-mix-check")) { PeriodSinglesMixChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--period-type-mix-check")) { PeriodTypeMixChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--writer-song-stock-check")) { WriterSongStockChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--writer-song-stock-desk-check")) { WriterSongStockChecks.RunDesk(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--stature-marketing-check")) { StatureMarketingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--stature-career-display-check")) { StatureCareerDisplayChecks.Run(this); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--stature-game-reader-check")) { StatureGameReaderChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--stature-continuation-check")) { StatureContinuationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--simulation-arguments-check")) { SimulationArgumentsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--regional-sales-rng-check")) { RegionalSalesRandomChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--simulation-optimization-check")) { SimulationOptimizationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--professional-writing-check")) { ProfessionalWritingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--professional-writing-market-check")) { ProfessionalWritingMarketChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--writing-workflow-check")) { WritingWorkflowChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--writing-reminder-check")) { WritingReminderChecks.Run(); GetTree().Quit(0); return; }
			int weeks = 26;
			bool integration = false;
			bool mechanicalCheck = false;
			bool polarDataCheck = false;
			bool polarFitCheck = false;
			string inspectSlot = null;
			foreach (string arg in OS.GetCmdlineUserArgs()) {
				if (arg.StartsWith("--weeks=", StringComparison.Ordinal)) weeks = int.Parse(arg["--weeks=".Length..]);
				else if (arg == "--integration") integration = true;
				else if (arg == "--mechanical-royalty-check") mechanicalCheck = true;
				else if (arg == "--polar-song-data-check") polarDataCheck = true;
				else if (arg == "--polar-song-fit-check") polarFitCheck = true;
				else if (arg.StartsWith("--inspect-slot=", StringComparison.Ordinal)) inspectSlot = arg["--inspect-slot=".Length..];
			}
			string statureRoundtrip = OS.GetCmdlineUserArgs().SingleOrDefault(a => a.StartsWith("--stature-live-roundtrip=", StringComparison.Ordinal));
			if (statureRoundtrip != null) StatureObservation.ConfigureShadow(statureRoundtrip.Substring("--stature-live-roundtrip=".Length), true);
			string replayArg = OS.GetCmdlineUserArgs().SingleOrDefault(a => a.StartsWith("--stature-replay-weeks=", StringComparison.Ordinal));
			int replayWeeks = replayArg == null ? 0 : int.Parse(replayArg.Substring("--stature-replay-weeks=".Length));
			bool replayGlobalRng = OS.GetCmdlineUserArgs().Contains("--stature-replay-restore-global-rng");
			bool evidenceOnlyReplay = OS.GetCmdlineUserArgs().Contains("--stature-evidence-only-replay");
			bool traceWorldReplay = OS.GetCmdlineUserArgs().Contains("--stature-replay-world-trace");
			string traceRecord = OS.GetCmdlineUserArgs().SingleOrDefault(a => a.StartsWith("--stature-replay-record=", StringComparison.Ordinal))?["--stature-replay-record=".Length..];
			string traceRegion = OS.GetCmdlineUserArgs().SingleOrDefault(a => a.StartsWith("--stature-replay-region=", StringComparison.Ordinal))?["--stature-replay-region=".Length..];
			if (replayArg != null && (statureRoundtrip == null || replayWeeks < 1))
				throw new ArgumentException("Stature replay requires --stature-live-roundtrip and a positive replay length.");
			if (replayGlobalRng && replayWeeks == 0) throw new ArgumentException("RNG replay requires --stature-replay-weeks.");
			if (traceWorldReplay && (replayWeeks == 0 || evidenceOnlyReplay)) throw new ArgumentException("World tracing requires a world continuation replay.");
			if (evidenceOnlyReplay && (replayWeeks == 0 || replayGlobalRng || traceRecord != null || traceRegion != null))
				throw new ArgumentException("Evidence-only replay requires replay weeks and cannot use world replay diagnostics.");
			if ((traceRecord != null || traceRegion != null) && (replayWeeks == 0 || string.IsNullOrWhiteSpace(traceRecord) || string.IsNullOrWhiteSpace(traceRegion)))
				throw new ArgumentException("Demand tracing requires a replay, record ID and region ID.");

			if (TimeManager.Instance == null || ChartManager.Instance == null)
				throw new InvalidOperationException("TimeManager and ChartManager autoloads must be available.");
			if (OS.GetCmdlineUserArgs().Contains("--regional-economy-check")) { RegionalEconomyChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--economic-label-check")) { EconomicLabelLifecycleChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--founder-label-check")) { FounderLabelChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--founder-compensation-check")) { FounderCompensationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--distress-master-sale-check")) { DistressMasterSaleChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--tax-timing-check")) { TaxTimingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--studio-parent-labels-check")) { StudioParentLabelsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-company-check")) { LabelCompanyChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--pressing-commitment-check")) { PressingCommitmentChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--album-volume-check")) { AlbumVolumeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-operator-pay-check")) { LabelOperatorPayChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-pressing-check")) { LabelPressingEconomicsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--physical-inventory-check")) { PhysicalInventoryChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--demand-stocking-check")) { DemandStockingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--regional-hit-deal-check")) { RegionalHitDealGateChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--radio-push-spread-check")) { RadioPushSpreadChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--airplay-rotation-ceiling-check")) { AirplayRotationCeilingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--chart-inertia-base-check")) { ChartInertiaProbeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--chart-entry-feedback-check")) { ChartEntryFeedbackChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--chart-tail-check")) { ChartTailChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--survey-panel-persistence-check")) { SurveyPanelPersistenceChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--regional-radio-rise-check")) { RegionalRadioRiseChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--singles-ration-knee-check")) { SinglesRationKneeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--hit-act-hype-check")) { HitActHypeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--hit-act-fit-support-check")) { HitActFitSupportChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--single-commercial-fit-shape-check")) { SingleCommercialFitShapeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--artist-fanbase-check")) { ArtistFanbaseChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-hold-capacity-check")) { LabelHoldCapacityChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--artist-heat-attribution-check")) { ArtistHeatAttributionChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--seed-head-templates-check")) { HeadScaleTemplatesChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--historical-majors-check")) { HistoricalMajorsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--midtier-opening-realism-check")) { MidTierOpeningRealismChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--launch-push-saturation-check")) { LaunchPushSaturationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--launch-stock-spread-check")) { LaunchStockSpreadChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--major-newcomer-package-check")) { MajorNewcomerPackageChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--earned-head-capacity-check")) { EarnedHeadCapacityChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--midtier-hit-act-package-check")) { MidTierHitActPackageChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--zero-fee-material-gate-check")) { ZeroFeeMaterialGateChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--major-newcomer-action-push-check")) { MajorNewcomerActionPushChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--major-volume-check")) { MajorVolumeSwitchesChecks.Run(); PromotionCapacityChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--major-scale-gate-check")) { MajorScaleGateChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-footprint-parity-check")) { LabelFootprintParityChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-blind-launch-check")) { LabelBlindLaunchChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--footprint-craft-softening-check")) { FootprintCraftSofteningChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--chart-proven-wholesale-check")) { ChartProvenWholesaleChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--uncovered-sales-terms-check")) { UncoveredSalesTermsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--programme-funding-relief-check")) { ProgrammeFundingReliefChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--gamey-audit-switches-check")) { GameyAuditSwitchChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--earned-campaign-impact-check")) { EarnedCampaignImpactChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--artist-momentum-half-life-check")) { ArtistMomentumHalfLifeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--senior-cooling-check")) { SeniorCoolingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--hit-act-cadence-check")) { HitActCadenceChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains(ProvenActChartAdd.CheckSwitch)) { ProvenActChartAdd.RunChecks(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains(MajorHitActGapChecks.Switch)) { MajorHitActGapChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains(RegionalChartAction.CheckSwitch)) { RegionalChartAction.RunChecks(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains(RegionalChartRank.CheckSwitch)) { RegionalChartRank.RunChecks(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains(ChartFallerReportDepth.CheckSwitch)) { ChartFallerReportDepth.RunChecks(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-release-programme-check")) { LabelReleaseProgrammeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--hit-follow-up-finance-check")) { HitFollowUpFinanceChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--slate-preparation-headroom-check")) { PreparationHeadroomChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--slate-work-budget-check")) { WorkBudgetChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--earned-roster-capacity-check")) { EarnedRosterCapacityChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--single-forecast-realization-check")) { SingleForecastRealizationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--single-capital-risk-check")) { SingleCapitalRiskChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--lp-capacity-check")) { LpCapacityChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--retail-purchase-envelope-check")) { RetailPurchaseEnvelopeChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--lp-demand-check")) { LpDemandChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--lp-demand-calibration-check")) { LpDemandCalibrationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--record-club-check")) { RecordClubChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--rack-jobber-check")) { RackJobberChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--budget-lp-catalogue-check")) { BudgetLpCatalogueChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--budget-lp-check")) { BudgetLpChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--lp-channel-check")) { LpChannelChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--slate-breakout-planning-check")) { BreakoutPlanningChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-release-ownership-check")) { LabelReleaseOwnershipChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--distribution-funding-check")) { DistributionFundingChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--distribution-ownership-check")) { DistributionOwnershipChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--programme-material-check")) { ProgrammeMaterialChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--programme-material-roundtrip")) { RunProgrammeMaterialRoundTrip(weeks); return; }
			if (OS.GetCmdlineUserArgs().Contains("--programme-project-roundtrip")) { RunProgrammeProjectRoundTrip(weeks); return; }
			if (OS.GetCmdlineUserArgs().Contains("--lp-assembly-check")) { LpAssemblyChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--lp-assembly-roundtrip")) { RunLpAssemblyRoundTrip(weeks); return; }
			if (OS.GetCmdlineUserArgs().Contains("--distribution-funding-roundtrip")) { RunDistributionFundingRoundTrip(weeks); return; }
			if (OS.GetCmdlineUserArgs().Contains("--label-release-ownership-roundtrip")) { RunProgrammeOwnershipRoundTrip(weeks); return; }
			if (OS.GetCmdlineUserArgs().Contains("--album-scale-career-milestones-check")) { AlbumScaleCareerMilestonesChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--mid-tier-promotion-audit-check")) { MidTierPromotionAuditChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--single-prior-recalibration-check")) { SinglePriorRecalibrationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--career-banded-format-memory-check")) { CareerBandedFormatMemoryChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--album-prior-recalibration-check")) { AlbumPriorRecalibrationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--stature-shadow-policy-check")) { StatureShadowPolicyChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--release-economics-check")) { ReleaseEconomicsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--promo-synergy-feedback-check")) { PromoSynergyFeedbackChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--economy-audit-b-check")) { EconomyAuditBChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--known-act-airplay-check")) { KnownActAirplayChecks.Run(); GetTree().Quit(0); return; }

			if (OS.GetCmdlineUserArgs().Contains("--scouting-business-check")) { ScoutingBusinessChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-opening-check")) { ScoutingOpeningChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-runway-check")) { ScoutingRunwayChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-commitment-planning-check")) { ScoutingCommitmentPlanningChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-founding-history-check")) { ScoutingFoundingHistoryChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-audience-check")) { ScoutingAudienceChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-offer-planning-check")) { ScoutingOfferPlanningChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-contract-continuity-check")) { ScoutingContractContinuityChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--signing-moment-check")) { SigningMomentChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-session-promise-check")) { ScoutingSessionPromiseChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-contract-outlook-check")) { ScoutingContractOutlookChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-credible-offers-check")) { ScoutingCredibleOffersChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-rival-courtship-check")) { ScoutingRivalCourtshipChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--scouting-contract-outlook-survey=", StringComparison.Ordinal)) is string survey) {
                ScoutingContractOutlookChecks.Survey(survey["--scouting-contract-outlook-survey=".Length..]); GetTree().Quit(0); return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-appointment-check")) { ScoutingAppointmentChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-meeting-check")) { ScoutingMeetingChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-comparison-check")) { ScoutingComparisonChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-terms-check")) { ScoutingTermsChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-market-history-check")) { ScoutingMarketHistoryChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-hired-listener-check")) { ScoutingHiredListenerChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-listener-check")) { ScoutingListenerChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scouting-experience-check")) { ScoutingExperienceChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scene-information-check")) { SceneInformationChecks.Run(); GetTree().Quit(0); return; }
            if (OS.GetCmdlineUserArgs().Contains("--scene-source-check")) { SceneSourceChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-ecosystem-check")) { SceneEcosystemChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-feedback-check")) { SceneFeedbackChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-dynamics-check")) { SceneDynamicsChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-city-placement-check")) { SceneCityPlacementChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-recruitment-check")) { SceneRecruitmentChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--teen-hop-check")) { TeenHopChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--touring-opening-weeks")) { TouringOnStageChecks.Weeks(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--touring-player-check")) { TouringOnStageChecks.Player(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--touring-founding-check")) { TouringOnStageChecks.Founding(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--touring-on-stage-check")) { TouringOnStageChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-room-check")) { LocalSceneRoomChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-room-prewarm-check")) { SceneRoomPrewarmChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--scene-room-rotation-check")) { SceneRoomRotationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--local-scene-persistence-check")) { LocalScenePersistenceChecks.Run(); GetTree().Quit(0); return; }

			if (OS.GetCmdlineUserArgs().Contains("--local-scene-identity-check")) { LocalSceneIdentityChecks.Run(); GetTree().Quit(0); return; }

			// Inspecting a real save loads it over the freshly generated world; it must NOT be run forward first.
			if (inspectSlot != null) { RunInspect(inspectSlot, weeks); return; }
			if (mechanicalCheck) { RunMechanicalRoyaltyCheck(); return; }
			if (OS.GetCmdlineUserArgs().Contains("--genre-repertoire-repair-check")) { GenreRepertoireRepairChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--folk-easy-check")) { FolkEasyListeningChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--gospel-preference-check")) { GospelPreferenceChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--gospel-preference-probe")) { GospelPreferenceChecks.Probe(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-repertoire-fit-probe")) { PolarRepertoireChecks.FitProbe(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-gospel-repair-check")) { PolarGospelRepairChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-directive3-check")) { PolarGospelDirective3Checks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-gospel-followup-check")) { PolarGospelFollowupChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-repertoire-check")) { PolarRepertoireChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-refusal-avoidance-check")) { PolarRefusalAvoidanceChecks.Run(); GetTree().Quit(0); return; }
			if (polarDataCheck) { PolarSongDataChecks.Run(); GetTree().Quit(0); return; }
			if (polarFitCheck) { PolarSongFitChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-song-behavior-check")) { PolarSongBehaviorChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--contact-network-check")) {
				for (int w = 0; w < weeks && !TimeManager.Instance.IsGameOver; w++) AdvanceOneChartWeek();
				ContactNetworkChecks.Run(); GetTree().Quit(0); return;
			}
			if (OS.GetCmdlineUserArgs().Contains("--matter-kinds-check")) { MatterChecks.RunKinds(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--matter-knowers-check")) { MatterChecks.RunKnowers(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--matter-check")) { MatterChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--band-life-check")) {
				for (int w = 0; w < weeks && !TimeManager.Instance.IsGameOver; w++) AdvanceOneChartWeek();
				BandLifeChecks.Run(); GetTree().Quit(0); return;
			}
			if (OS.GetCmdlineUserArgs().Contains("--polar-recording-realization-check")) { PolarRecordingRealizationChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-rock-songbook-check")) { PolarRockSongbookChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-player-perception-check")) { PolarPlayerPerceptionChecks.Run(); GetTree().Quit(0); return; }
			if (OS.GetCmdlineUserArgs().Contains("--polar-song-shadow")) {
				PolarSongMetadataService.ShadowProfilesEnabled = true;
				PolarSongMetadataService.WarmCommittedProfiles(PolarSongTable.Current);
			}

			if (OS.GetCmdlineUserArgs().Contains("--professional-writing-market-roundtrip")) ProfessionalWritingMarketChecks.StageRoundTrip();
			if (RunStatureFreshContinuation(weeks, replayWeeks, statureRoundtrip, traceWorldReplay)) return;
			StatureMarketingChecks.BeginLiveObservation();
			for (int w = 0; w < weeks && !TimeManager.Instance.IsGameOver; w++) AdvanceOneChartWeek();
			ProfessionalWritingMarketChecks.CheckLiveState();
			StatureMarketingChecks.CheckLiveState();
			StatureCareerDisplayChecks.CheckLiveState();

			if (integration) { RunIntegration(weeks); return; }
			if (OS.GetCmdlineUserArgs().Contains("--city-reach-save-check")) { CityReachSaveChecks.Run(); GetTree().Quit(0); return; }

			JsonSerializerOptions opts = SaveGameService.TestJsonOptions;
			if (LabelReleaseProgramme.Enabled) LabelReleaseProgrammeChecks.CheckLiveState();

			WorldSaveData cap1 = WorldStateService.Capture();
			GameDate capturedDate = TimeManager.Instance.CurrentDate;
			ulong capturedGlobalRng = GameRandom.State;
			if (statureRoundtrip != null && (cap1.Media?.ExperimentalStature == null ||
				cap1.Media.ExperimentalStature.Normalizer.LastProcessedDate == default || cap1.Media.ExperimentalStature.Snapshots.Count == 0))
				throw new InvalidOperationException("Live stature state or dated snapshots missing from world save.");
			HitActFitSupportChecks.CheckLiveState();
			ArtistFanbaseChecks.CheckLiveState();
			string a = JsonSerializer.Serialize(cap1, opts);
			DateTime replayStartDate = replayWeeks == 0 ? default : cap1.Media.ExperimentalStature.Normalizer.LastProcessedDate;
			string uninterruptedShadow = null;
			string uninterruptedWorldAfterWeek1 = null;
			var uninterruptedInputs = new System.Collections.Generic.List<string>();
			var uninterruptedShadows = new System.Collections.Generic.List<string>();
			var resumedInputs = new System.Collections.Generic.List<string>();
			var uninterruptedSources = new System.Collections.Generic.List<string>();
			var resumedSources = new System.Collections.Generic.List<string>();
			var uninterruptedDemand = new System.Collections.Generic.List<string>();
			var resumedDemand = new System.Collections.Generic.List<string>();
			var uninterruptedMarkets = new System.Collections.Generic.List<string>();
			var resumedMarkets = new System.Collections.Generic.List<string>();
			var uninterruptedPopulation = new System.Collections.Generic.Dictionary<string, (float Raw, int Serviceable)>(StringComparer.Ordinal);
			var resumedPopulation = new System.Collections.Generic.Dictionary<string, (float Raw, int Serviceable)>(StringComparer.Ordinal);
			void CapturePopulation(System.Collections.Generic.Dictionary<string, (float Raw, int Serviceable)> target, string stage, RecordRuntimeData record, MarketRegion region, RegionalRecordData data, int units) {
				if (stage == "after-demand" && region.regionId == traceRegion && record.baseRecord.format == ReleaseFormat.Single && record.baseRecord.recordId != null)
					target[record.baseRecord.recordId] = (data.rawDemandThisWeek, units);
			}
			void CaptureMarket(System.Collections.Generic.List<string> target, ChartManager.MarketClearingRegionalSummary summary) {
				if (summary.RegionId == traceRegion) target.Add(JsonSerializer.Serialize(summary, new JsonSerializerOptions { IncludeFields = true }));
			}
			void CaptureDemand(System.Collections.Generic.List<string> target, string stage, RecordRuntimeData record, MarketRegion region, RegionalRecordData data, int units) {
				if (record.baseRecord.recordId != traceRecord || region.regionId != traceRegion) return;
				target.Add(JsonSerializer.Serialize(new { stage, units, globalRng = GameRandom.State, recordAwareness = record.awareness,
					record.momentum, record.radioHeat, record.weeksSinceRelease, data.awareness, data.radioPlay, data.sentiment,
					data.unitsInStores, data.unitsSoldTotal, data.rawDemandThisWeek, data.salesEffectiveAwarenessThisWeek,
					data.serviceableIntentThisWeek, data.storeCapacityThisWeek, data.marketDisplacedDemandThisWeek,
					data.localClearedThisWeek, data.spilloverClearedThisWeek, data.genreDemandAcceptanceThisWeek }));
				if (stage == "after-demand") target.Add(JsonSerializer.Serialize(new { stage = "demand-factors", region = region.regionId,
					retailScale = LocalRetailExposure.Scale(region.regionId),
					reporter = ChartManager.Instance.ReporterAirplay(record.baseRecord.recordId, region.regionId),
					listener = ChartManager.Instance.ListenerAirplay(record.baseRecord.recordId, region.regionId), data }, new JsonSerializerOptions(opts) { WriteIndented = false }));
			}
			if (replayWeeks > 0) {
				if (traceRecord != null) {
					ChartManager.ReplayDemandObserver = (stage, record, region, data, units) => { CaptureDemand(uninterruptedDemand, stage, record, region, data, units); CapturePopulation(uninterruptedPopulation, stage, record, region, data, units); };
					ChartManager.ReplayMarketObserver = summary => CaptureMarket(uninterruptedMarkets, summary);
				}
				StatureObservation.ReplayEvidenceObserver = (date, evidence, source) => { uninterruptedInputs.Add(JsonSerializer.Serialize(evidence, opts)); uninterruptedSources.Add(source); };
				for (int w = 0; w < replayWeeks; w++) {
					if (TimeManager.Instance.IsGameOver) throw new InvalidOperationException("Game ended during stature replay.");
					AdvanceOneChartWeek();
					if (w == 0 && traceWorldReplay) uninterruptedWorldAfterWeek1 = JsonSerializer.Serialize(WorldStateService.Capture(), opts);
					if (evidenceOnlyReplay) uninterruptedShadows.Add(JsonSerializer.Serialize(MediaAtmosphereService.ExperimentalStatureShadow(), opts));
				}
				uninterruptedShadow = JsonSerializer.Serialize(WorldStateService.Capture().Media.ExperimentalStature, opts);
			}

			WorldSaveData restored = JsonSerializer.Deserialize<WorldSaveData>(a, opts);
			if (evidenceOnlyReplay) {
				StatureObservation.ReplayEvidenceObserver = null;
				var replayShadow = restored?.Media?.ExperimentalStature ?? throw new InvalidOperationException("Saved shadow is missing.");
				if (uninterruptedInputs.Count != replayWeeks || uninterruptedShadows.Count != replayWeeks)
					throw new InvalidOperationException("Evidence replay requires exactly one observation per week.");
				for (int w = 0; w < replayWeeks; w++) {
					var input = JsonSerializer.Deserialize<Dictionary<string, StatureWeeklyShadow.ArtistEvidence>>(uninterruptedInputs[w], opts)
						?? throw new InvalidOperationException("Recorded shadow evidence is missing.");
					DateTime observationDate = replayStartDate.AddDays(7 * (w + 1));
					if (!replayShadow.Advance(observationDate, input, StatureObservation.ShadowConfig))
						throw new InvalidOperationException($"Evidence replay did not advance in week {w + 1}.");
					string replayed = JsonSerializer.Serialize(replayShadow, opts);
					if (replayed != uninterruptedShadows[w]) {
						using var left = JsonDocument.Parse(uninterruptedShadows[w]);
						using var right = JsonDocument.Parse(replayed);
						string difference = FirstJsonDifference(left.RootElement, right.RootElement, "shadow");
						if (difference != null) throw new InvalidOperationException($"Evidence replay differs in week {w + 1}: {difference}");
						throw new InvalidOperationException($"Evidence replay serialization order differs in week {w + 1}.");
					}
					if (replayShadow.Advance(observationDate, input, StatureObservation.ShadowConfig))
						throw new InvalidOperationException($"Evidence replay was not idempotent in week {w + 1}.");
				}
				GD.Print($"STATURE_EVIDENCE_REPLAY_PASS weeks={replayWeeks} start={replayStartDate:yyyy-MM-dd}");
				GetTree().Quit(0); return;
			}
			WorldStateService.Apply(restored, capturedDate, SimulationSeedBootstrap.RequestedSeed);
			if (replayWeeks > 0) {
				GD.Print($"STATURE_REPLAY_GLOBAL_RNG captured={capturedGlobalRng} afterRestore={GameRandom.State} override={replayGlobalRng}");
				if (replayGlobalRng) GameRandom.State = capturedGlobalRng;
			}

			WorldSaveData cap2 = WorldStateService.Capture();
			ProfessionalWritingMarketChecks.CheckLiveState();
			HitActFitSupportChecks.CheckLiveState();
			ArtistFanbaseChecks.CheckLiveState();
			string b = JsonSerializer.Serialize(cap2, opts);

			if (a == b) {
				if (replayWeeks > 0) {
					if (traceRecord != null) {
						ChartManager.ReplayDemandObserver = (stage, record, region, data, units) => { CaptureDemand(resumedDemand, stage, record, region, data, units); CapturePopulation(resumedPopulation, stage, record, region, data, units); };
						ChartManager.ReplayMarketObserver = summary => CaptureMarket(resumedMarkets, summary);
					}
					StatureObservation.ReplayEvidenceObserver = (date, evidence, source) => { resumedInputs.Add(JsonSerializer.Serialize(evidence, opts)); resumedSources.Add(source); };
					for (int w = 0; w < replayWeeks; w++) {
						if (TimeManager.Instance.IsGameOver) throw new InvalidOperationException("Game ended during restored stature replay.");
						AdvanceOneChartWeek();
						if (w == 0 && traceWorldReplay) {
							using var leftWorld = JsonDocument.Parse(uninterruptedWorldAfterWeek1);
							using var rightWorld = JsonDocument.Parse(JsonSerializer.Serialize(WorldStateService.Capture(), opts));
							foreach (var section in leftWorld.RootElement.EnumerateObject()) {
								if (!rightWorld.RootElement.TryGetProperty(section.Name, out var rightSection)) { GD.Print($"STATURE_WORLD_DIFF missing={section.Name}"); continue; }
								if (section.Name == "ShadowContinuation") {
									foreach (var part in section.Value.EnumerateObject()) {
										string delta = FirstJsonDifference(part.Value, rightSection.GetProperty(part.Name), "world.ShadowContinuation." + part.Name);
										if (delta != null) GD.Print("STATURE_WORLD_DIFF " + delta);
									}
								} else {
									string delta = FirstJsonDifference(section.Value, rightSection, "world." + section.Name);
									if (delta != null) GD.Print("STATURE_WORLD_DIFF " + delta);
								}
							}
						}
					}
					if (MediaAtmosphereService.ExperimentalStatureShadow().Normalizer.LastProcessedDate != replayStartDate.AddDays(7 * replayWeeks))
						throw new InvalidOperationException("Restored stature clock did not advance through the replay.");
					StatureObservation.ReplayEvidenceObserver = null;
					ChartManager.ReplayDemandObserver = null;
					ChartManager.ReplayMarketObserver = null;
					if (traceRecord != null) {
						if (uninterruptedDemand.Count != replayWeeks * 4 || resumedDemand.Count != replayWeeks * 4 || uninterruptedMarkets.Count != replayWeeks || resumedMarkets.Count != replayWeeks)
							throw new InvalidOperationException("Expected four demand trace entries per week in each continuation.");
						for (int i = 0; i < uninterruptedDemand.Count; i++) {
							GD.Print($"STATURE_DEMAND_TRACE arm=uninterrupted {uninterruptedDemand[i]}");
							GD.Print($"STATURE_DEMAND_TRACE arm=resumed {resumedDemand[i]}");
						}
						for (int i = 0; i < replayWeeks; i++) {
							GD.Print($"STATURE_MARKET_TRACE arm=uninterrupted {uninterruptedMarkets[i]}");
							GD.Print($"STATURE_MARKET_TRACE arm=resumed {resumedMarkets[i]}");
						}
						foreach (string id in uninterruptedPopulation.Keys.Union(resumedPopulation.Keys, StringComparer.Ordinal)
							.OrderByDescending(id => Math.Abs(uninterruptedPopulation.GetValueOrDefault(id).Raw - resumedPopulation.GetValueOrDefault(id).Raw)).ThenBy(id => id, StringComparer.Ordinal).Take(10)) {
							var left = uninterruptedPopulation.GetValueOrDefault(id); var right = resumedPopulation.GetValueOrDefault(id);
							GD.Print($"STATURE_POPULATION_TRACE record={id} present={uninterruptedPopulation.ContainsKey(id)}/{resumedPopulation.ContainsKey(id)} raw={left.Raw:R}/{right.Raw:R} serviceable={left.Serviceable}/{right.Serviceable}");
						}
					}
					if (uninterruptedInputs.Count != replayWeeks || resumedInputs.Count != replayWeeks)
						throw new InvalidOperationException("Stature replay did not observe exactly one evidence input per week.");
					for (int w = 0; w < replayWeeks; w++) {
						using var left = JsonDocument.Parse(uninterruptedInputs[w]);
						using var right = JsonDocument.Parse(resumedInputs[w]);
						string difference = FirstJsonDifference(left.RootElement, right.RootElement, "evidence");
						if (difference != null) {
							using var sourceLeft = JsonDocument.Parse(uninterruptedSources[w]);
							using var sourceRight = JsonDocument.Parse(resumedSources[w]);
							string market = FirstJsonDifference(sourceLeft.RootElement.GetProperty("Markets"), sourceRight.RootElement.GetProperty("Markets"), "markets");
							string[] parts = difference.Split('.');
							string id = parts.Length > 1 ? parts[1].Split(':')[0] : "";
							var artistsLeft = sourceLeft.RootElement.GetProperty("Artists"); var artistsRight = sourceRight.RootElement.GetProperty("Artists");
							string artist = artistsLeft.TryGetProperty(id, out var salesLeft) && artistsRight.TryGetProperty(id, out var salesRight)
								? FirstJsonDifference(salesLeft, salesRight, "artistSales") : "artist sales absent in at least one continuation";
							var recordsLeft = sourceLeft.RootElement.GetProperty("Records"); var recordsRight = sourceRight.RootElement.GetProperty("Records");
							bool hasLeftRecords = recordsLeft.TryGetProperty(id, out var recordLeft);
							bool hasRightRecords = recordsRight.TryGetProperty(id, out var recordRight);
							string records = hasLeftRecords && hasRightRecords
								? FirstJsonDifference(recordLeft, recordRight, "records") : "artist records absent in at least one continuation";
							string recordIds = recordLeft.ValueKind == JsonValueKind.Array ? string.Join(", ", recordLeft.EnumerateArray().Select(r => r.GetProperty("Id").GetString())) : "unavailable";
							string recordChanges = DescribeRecordSales(recordLeft, recordRight);
							throw new InvalidOperationException($"Stature replay input differs in week {w + 1}: {difference}\nSales for {id}: {artist ?? "identical"}\nRecord inputs: {records ?? "identical"} (uninterrupted IDs in order: {recordIds})\nRecord sales changes: {recordChanges}\nMarket totals: {market ?? "identical"}");
						}
					}
					string resumedShadow = JsonSerializer.Serialize(WorldStateService.Capture().Media.ExperimentalStature, opts);
					if (uninterruptedShadow != resumedShadow) {
						int diff = 0;
						while (diff < uninterruptedShadow.Length && diff < resumedShadow.Length && uninterruptedShadow[diff] == resumedShadow[diff]) diff++;
						int start = Math.Max(0, diff - 100);
						string excerpt(string value) => value.Substring(Math.Min(start, value.Length), Math.Min(200, value.Length - Math.Min(start, value.Length)));
						throw new InvalidOperationException($"Stature replay differs after {replayWeeks} weeks at character {diff} (uninterrupted={uninterruptedShadow.Length}, resumed={resumedShadow.Length}).\nUninterrupted: {excerpt(uninterruptedShadow)}\nResumed: {excerpt(resumedShadow)}");
					}
					GD.Print($"STATURE_REPLAY_PASS weeks={replayWeeks}");
				}
				// Also exercise the real gzip + Godot FileAccess buffer IO path end-to-end, and report the
				// compressed size (the actual on-disk save size for this world).
				string gzipStatus = VerifyGzipFileIo(cap1, opts, out long compressedBytes);
				if (ProfessionalWritingMarket.Enabled && !LabelReleaseProgramme.Enabled) {
					AdvanceOneChartWeek();
					ProfessionalWritingMarketChecks.CheckLiveState();
					GD.Print("PROFESSIONAL_WRITING_MARKET_RESUME passed");
				}
				if (LabelReleaseProgramme.Enabled) {
					bool liveStature = StatureObservation.ShadowConfig != null;
					var lastStatureDate = !liveStature ? default : MediaAtmosphereService.ExperimentalStatureShadow().Normalizer.LastProcessedDate;
					AdvanceOneChartWeek();
					if (liveStature && MediaAtmosphereService.ExperimentalStatureShadow().Normalizer.LastProcessedDate != lastStatureDate.AddDays(7))
						throw new InvalidOperationException("Live stature clock did not continue after world restore.");
					StatureCareerDisplayChecks.CheckLiveState();
					StatureMarketingChecks.CheckLiveState();
					LabelReleaseProgrammeChecks.CheckLiveState();
					GD.Print("LABEL_RELEASE_PROGRAMME_RESUME passed");
					HitActFitSupportChecks.CheckLiveState();
					ArtistFanbaseChecks.CheckLiveState();
				}
				GD.Print($"SAVELOAD_ROUNDTRIP_PASS weeks={weeks} bytes={a.Length} gzipBytes={compressedBytes} " +
					$"ratio={(a.Length / (double)Math.Max(1, compressedBytes)):F1}x gzipIo={gzipStatus} " +
					$"labels={cap1.Labels.Count} artists={cap1.Artists.Count} unsigned={cap1.UnsignedArtistIds.Count} " +
					$"defunct={cap1.DefunctLabelIds.Count} chartWeek={cap1.ChartWeek}");
				GetTree().Quit(gzipStatus == "ok" ? 0 : 2);
			} else {
				int i = 0;
				while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
				string dir = OS.GetUserDataDir();
				System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "roundtrip_a.json"), a);
				System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "roundtrip_b.json"), b);
				GD.Print($"SAVELOAD_ROUNDTRIP_FAIL weeks={weeks} lenA={a.Length} lenB={b.Length} firstDiff={i} dumped={dir}");
				GetTree().Quit(1);
			}
		} catch (Exception exception) {
			GD.PushError("SAVELOAD_ROUNDTRIP_ERROR: " + exception);
			GetTree().Quit(3);
		}
	}

	private static string FirstJsonDifference(JsonElement left, JsonElement right, string path) {
		if (left.ValueKind != right.ValueKind) return $"{path}: {left.GetRawText()} vs {right.GetRawText()}";
		if (left.ValueKind == JsonValueKind.Object) {
			var rightProperties = right.EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
			foreach (var item in left.EnumerateObject()) {
				if (!rightProperties.Remove(item.Name, out var other)) return $"{path}.{item.Name}: missing after restore";
				string difference = FirstJsonDifference(item.Value, other, path + "." + item.Name);
				if (difference != null) return difference;
			}
			return rightProperties.Count == 0 ? null : $"{path}.{rightProperties.Keys.OrderBy(k => k, StringComparer.Ordinal).First()}: added after restore";
		}
		if (left.ValueKind == JsonValueKind.Array) {
			if (left.GetArrayLength() != right.GetArrayLength()) return $"{path}: array lengths {left.GetArrayLength()} vs {right.GetArrayLength()}";
			var leftItems = left.EnumerateArray(); var rightItems = right.EnumerateArray();
			for (int i = 0; i < left.GetArrayLength(); i++) {
				leftItems.MoveNext(); rightItems.MoveNext();
				string difference = FirstJsonDifference(leftItems.Current, rightItems.Current, $"{path}[{i}]");
				if (difference != null) return difference;
			}
			return null;
		}
		return left.GetRawText() == right.GetRawText() ? null : $"{path}: {left.GetRawText()} vs {right.GetRawText()}";
	}

	private static string DescribeRecordSales(JsonElement left, JsonElement right) {
		if (left.ValueKind != JsonValueKind.Array || right.ValueKind != JsonValueKind.Array) return "unavailable";
		var other = right.EnumerateArray().ToDictionary(r => r.GetProperty("Id").GetString(), r => r, StringComparer.Ordinal);
		var changes = new System.Collections.Generic.List<string>();
		foreach (var record in left.EnumerateArray()) {
			string id = record.GetProperty("Id").GetString();
			if (!other.TryGetValue(id, out var resumed)) { changes.Add(id + " missing after restore"); continue; }
			var regions = resumed.GetProperty("Regions");
			foreach (var region in record.GetProperty("Regions").EnumerateObject()) {
				if (!regions.TryGetProperty(region.Name, out var value)) changes.Add($"{id}/{region.Name} missing after restore");
				else if (region.Value.GetRawText() != value.GetRawText()) changes.Add($"{id}/{region.Name}: {region.Value.GetRawText()} vs {value.GetRawText()}");
			}
		}
		return changes.Count == 0 ? "none among matched regions" : string.Join("; ", changes);
	}

	/// <summary>Mirrors SaveGameService's gzip file IO: stream a world through GZipStream into a buffer, store it
	/// with Godot FileAccess, read it back, decompress, and confirm it deserializes+reserializes to the same
	/// JSON. Returns "ok" or a failure detail, and the compressed byte count.</summary>
	private static string VerifyGzipFileIo(WorldSaveData world, JsonSerializerOptions opts, out long compressedBytes) {
		compressedBytes = 0;
		try {
			string expected = JsonSerializer.Serialize(world, opts);
			byte[] payload;
			using (var buffer = new System.IO.MemoryStream()) {
				using (var gz = new System.IO.Compression.GZipStream(buffer, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
					JsonSerializer.Serialize(gz, world, opts);
				payload = buffer.ToArray();
			}
			compressedBytes = payload.LongLength;

			const string path = "user://saves/_roundtrip_probe.json";
			DirAccess.MakeDirRecursiveAbsolute("user://saves");
			using (Godot.FileAccess file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write)) {
				if (file == null) return "open-write-failed";
				file.StoreBuffer(payload);
			}
			byte[] readBack;
			using (Godot.FileAccess file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read)) {
				if (file == null) return "open-read-failed";
				readBack = file.GetBuffer((long)file.GetLength());
			}
			string actual;
			using (var input = new System.IO.MemoryStream(readBack))
			using (var gz = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress)) {
				WorldSaveData restored = JsonSerializer.Deserialize<WorldSaveData>(gz, opts);
				actual = JsonSerializer.Serialize(restored, opts);
			}
			Godot.DirAccess.RemoveAbsolute(path);
			return actual == expected ? "ok" : "content-mismatch";
		} catch (Exception e) {
			return "error:" + e.GetType().Name;
		}
	}

	/// <summary>End-to-end shipping-flow test: found a player label, save to disk (gzip), perturb the live world
	/// (advance a week, spend the player's cash), load from disk, and confirm both the AI world and the player
	/// came back to the save-time state -- proving WorldStateService.Apply + PlayerDesk.RestoreState + the gzip
	/// file path all cooperate.</summary>
	private void RunIntegration(int weeks) {
		const string slot = "_integration_probe";
		try {
			// Found a player label in the first available city.
			var cities = DistanceModel.GetCities();
			string cityId = cities.Count > 0 ? cities[0].cityId : null;
			if (cityId == null || PlayerDesk.Instance == null) { GD.Print("SAVELOAD_INTEGRATION_FAIL reason=no-city-or-desk"); GetTree().Quit(3); return; }
			if (!PlayerDesk.Instance.FoundLabel("Probe Records", cityId, out string founded)) { GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=found:{founded}"); GetTree().Quit(3); return; }

			// Distribution-expansion Stage 1 sanity check: the named-stop roster generates without
			// crashing, with a legible (not hundreds-of-shops) count, and is stable across repeat calls
			// in the same session (EnsureStops caches rather than regenerating).
			var homeStops = PlayerDesk.Instance.StopsInCity(cityId).ToList();
			int shopCount = homeStops.Count(s => s.Kind == PlayerDesk.StopKind.Shop);
			int opCount = homeStops.Count(s => s.Kind == PlayerDesk.StopKind.Op);
			var homeStops2 = PlayerDesk.Instance.StopsInCity(cityId).ToList();
			bool stableIds = homeStops.Select(s => s.StopId).SequenceEqual(homeStops2.Select(s => s.StopId));
			bool uniqueNames = homeStops.Select(s => s.DisplayName).Distinct(StringComparer.Ordinal).Count() == homeStops.Count;
			GD.Print($"STOPS_CHECK city={cityId} shops={shopCount} ops={opCount} stableIds={stableIds} uniqueNames={uniqueNames} " +
				$"sample=\"{string.Join("\", \"", homeStops.Take(3).Select(s => s.DisplayName))}\"");
			if (shopCount < 6 || opCount < 1 || opCount > 3 || !stableIds || !uniqueNames) {
				GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=stops-check shops={shopCount} ops={opCount} stableIds={stableIds} uniqueNames={uniqueNames}");
				GetTree().Quit(1);
				return;
			}

			// Hand-mutate one stop's state directly (bypassing the write/cut/press chain a real Pitch/
			// Consign call would need) to stress-test PlayerDesk's StopState capture/restore -- otherwise
			// this probe's stops are never touched and the new save path round-trips an empty list.
			PlayerDesk.PlayerStop probeStop = homeStops[0];
			probeStop.Relationship = 0.62f;
			probeStop.LastVisitWeek = ChartManager.Instance.GetCurrentChartWeek();
			probeStop.OpenBalance = 17.5f;
			probeStop.OnHand["probe_record_1"] = new PlayerDesk.ConsignmentLot {
				Remaining = 12, Placed = 20, DaysSinceRestock = 3, ConsignmentTerms = true
			};
			// Sticky-refusal / once-a-day-approach addendum: LastApproachDate and PassedRecordIds are
			// PlayerStop-only mutable state just like the fields above -- exercise their round-trip too.
			probeStop.LastApproachDate = TimeManager.Instance.CurrentDate;
			probeStop.PassedRecordIds.Add("probe_record_2");

			// §6 one-stop: not guaranteed to exist in the home city, so search the whole map for one and
			// exercise its Unlocked/Trusted round-trip the same way as the fields above.
			PlayerDesk.PlayerStop probeOneStop = cities
				.SelectMany(c => PlayerDesk.Instance.StopsInCity(c.cityId))
				.FirstOrDefault(s => s.Kind == PlayerDesk.StopKind.OneStop);
			if (probeOneStop != null) { probeOneStop.OneStopUnlocked = true; probeOneStop.OneStopTrusted = true; }

			// Distribution-expansion §7 (people): unlock + hire a commission runner, assign him a route
			// stop, and hand-mutate his carton/familiarity directly (same pattern as the stop mutation
			// above) to stress-test CaptureState/RestoreState for the whole PlayerRunner + the
			// ConsignmentLot.RunnerSourced flag it sets on a lot.
			PlayerDesk.Instance.DebugUnlockRunner(cityId);
			if (!PlayerDesk.Instance.HireRunner(out string runnerHireMsg)) {
				GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=runner-hire:{runnerHireMsg}");
				GetTree().Quit(1);
				return;
			}
			PlayerDesk.PlayerStop routeStop = homeStops.FirstOrDefault(s => s.Kind != PlayerDesk.StopKind.OneStop && s.StopId != probeStop.StopId) ?? homeStops[0];
			if (!PlayerDesk.Instance.AssignRunnerStop(routeStop.StopId, true, out string assignMsg)) {
				GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=runner-assign:{assignMsg}");
				GetTree().Quit(1);
				return;
			}
			PlayerDesk.Instance.Runner.CartonRecordId = "probe_record_3";
			PlayerDesk.Instance.Runner.CartonRemaining = 42;
			PlayerDesk.Instance.Runner.Familiarity[routeStop.StopId] = 0.37f;
			routeStop.OnHand["probe_record_3"] = new PlayerDesk.ConsignmentLot { Remaining = 5, Placed = 5, RunnerSourced = true };

			// Distribution-expansion §8 (factor the paper): a real WholesaleReceivable, hand-added the
			// same way a house line would book one, to prove it (a) survives save/load at all -- Label
			// isn't captured through PlayerSaveData's own DTOs, so this also stress-tests whatever path
			// DOES carry AILabel state -- and (b) factors correctly when asked.
			int receivableDueWeek = ChartManager.Instance.GetCurrentChartWeek() + 12;
			PlayerDesk.Instance.Label.wholesaleReceivables.Add(new WholesaleReceivable(receivableDueWeek, "probe_house_1", 200f));
			PlayerDesk.Instance.Label.outstandingWholesaleReceivables += 200f;

			// Distribution-expansion §11 (plant credit): hand-construct an outstanding credit (bypassing
			// the real backlog-eligibility gate, same spirit as DebugUnlockRunner) to prove PlantCredit
			// round-trips through CaptureState/RestoreState.
			int creditDueWeek = ChartManager.Instance.GetCurrentChartWeek() + PlayerDesk.PlantCreditTermWeeks;
			PlayerDesk.Instance.DebugSetPlantCredit(new PlayerDesk.PlantCredit { RecordId = "probe_record_5", Amount = 313f, DueWeek = creditDueWeek });

			// §7 project promo is a PayolaLedger arrangement, saved with the ledger (PlayerSaveData.Payola).
			// Place one through the ChartManager wiring directly instead of building a full release, and
			// check below that the arrangement, its promoter and the label's paper trail come back.
			var promoStations = ChartManager.Instance.ReporterStationsInRegion(DistanceModel.GetCityById(cityId)?.parentRegionId ?? "");
			bool promoOk = true;
			if (promoStations.Count > 0) {
				var placed = ChartManager.Instance.PlaceProjectPromo("probe_record_4", PlayerDesk.Instance.Label.labelId,
					new[] { promoStations[0].stationId }, 0.5f, 0.5f, 0.1f, ChartManager.Instance.GetCurrentChartWeek(),
					TimeManager.Instance.CurrentDate.year, TimeManager.Instance.CurrentDate.month, 2, 50f);
				promoOk = placed != null && placed.Count == 1;
				GD.Print($"PROJECT_PROMO_SMOKE stations={promoStations.Count} placed={placed?.Count ?? 0} ok={promoOk}");
			}

			// The phone rings once (PlayerDesk.Phone): a call on its way to the office has to survive the round-trip with its
			// ring day and tries, or a reload would drop it or ring it at a different hour.
			PlayerDesk.Instance.QueueRingForChecks(probeStop, "probe_record_ring");
			var ringBefore = PlayerDesk.Instance.PendingRingsForChecks.First(r => r.RecordId == "probe_record_ring");
			string ringKey0 = $"{ringBefore.StopId}|{ringBefore.Day}|{string.Join(",", ringBefore.Tries)}";

			// Distribution-expansion §9 (late exits): mark one-stop exposure and stage a master
			// sale/lease directly (same bypass spirit as DebugSetPlantCredit -- driving the real gate
			// would mean releasing an actual record with real regional radioPlay) to prove
			// soldMasterRecordIds/leasedMasterExpiryWeek/oneStopKnownRecordIds round-trip. Also stage an
			// unsigned P&D offer on the desk (PendingDistributionOffer) and a genuinely SIGNED deal via
			// CompetitorManager.SignDistributionDeal -- the signed deal travels on Label.ActiveDeal,
			// excluded from the full-world save's generic AILabel capture, so it's the one most likely
			// to silently vanish on load if LabelSaveData ever drifts.
			PlayerDesk.Instance.DebugMarkOneStopKnown("probe_record_6");
			int leaseExpiryWeek = ChartManager.Instance.GetCurrentChartWeek() + PlayerDesk.MasterLeaseTermWeeks;
			PlayerDesk.Instance.DebugSetMasterSold("probe_record_7");
			PlayerDesk.Instance.DebugSetMasterLeased("probe_record_8", leaseExpiryWeek);

			var pendingOfferStage = new DistributionDeal {
				distributorId = "probe_distributor_1", reachGranted = 0.4f, grantedRegions = new[] { "probe_region_1" },
				marginSkim = 0.3f, ownsMasters = false, advance = 500f, unrecoupedAdvance = 500f,
				signedWeek = ChartManager.Instance.GetCurrentChartWeek(), termWeeks = 78, origin = DealOrigin.LabelSought
			};
			PlayerDesk.Instance.DebugSetPendingDistributionOffer(pendingOfferStage);

			var signedDealStage = new DistributionDeal {
				distributorId = LabelReleaseProgramme.Enabled ? CompetitorManager.Instance.GetAllLabels().First(l => l.IsActive && l.tier == LabelTier.Major && !l.isPlayerOwned).labelId
					: "probe_distributor_2", reachGranted = 0.6f, grantedRegions = new[] { "probe_region_2" },
				marginSkim = 0.35f, ownsMasters = true, advance = 800f, unrecoupedAdvance = 800f,
				signedWeek = ChartManager.Instance.GetCurrentChartWeek(), termWeeks = 104, origin = DealOrigin.DistributorCourted
			};
			if (!CompetitorManager.Instance.SignDistributionDeal(PlayerDesk.Instance.Label, signedDealStage))
				throw new InvalidOperationException("The staged integration distribution offer could not be funded.");

			// Promo mechanic directive §14 verification 2: stage every piece of persisted promo state --
			// a split press run (§3.1), servicing rows at real reporter stations (§3.2), a resolved trade
			// pick and a live ad (§6.1/§6.2), and the who-reports knowledge (§7.1) -- then prove none of it
			// is lost in the From/To pattern or wiped by RebuildRadioForLoad, which zeroes runtime panel
			// state on load. Servicing is keyed by stationId, so it is the row most exposed to that wipe.
			int promoWeek = ChartManager.Instance.GetCurrentChartWeek();
			PlayerDesk.Instance.DebugSetPressStock("probe_record_9", 380, 120, 500, 183f);
			string servicedStationA = promoStations.Count > 0 ? promoStations[0].stationId : null;
			string servicedStationB = promoStations.Count > 1 ? promoStations[1].stationId : null;
			if (servicedStationA != null)
				PlayerDesk.Instance.DebugServiceStation("probe_record_9", servicedStationA, 0.75f, ServicingSource.HandDelivered);
			if (servicedStationB != null)
				PlayerDesk.Instance.DebugServiceStation("probe_record_9", servicedStationB, 0.20f, ServicingSource.Mailed);
			PlayerDesk.Instance.DebugAddTradeSubmission(new TradeSubmission {
				RecordId = "probe_record_9", SubmittedWeek = promoWeek - 1, ResolveWeek = promoWeek,
				Outcome = TradeOutcome.Spotlight, PickExpiresWeek = promoWeek + 4
			});
			PlayerDesk.Instance.DebugAddTradeAd(new TradeAd {
				RecordId = "probe_record_9", Tier = TradeAdTier.HalfPage,
				PurchasedWeek = promoWeek, ExpiresWeek = promoWeek + 3
			});
			// §7.1: a reporting dealer somewhere on the map, and the knowledge that he reports.
			PlayerDesk.PlayerStop reportingStop = cities
				.SelectMany(c => PlayerDesk.Instance.StopsInCity(c.cityId))
				.FirstOrDefault(s => s.Kind == PlayerDesk.StopKind.Shop && s.ReportsToTrades);
			if (reportingStop != null) PlayerDesk.Instance.DebugLearnWhoReports(reportingStop.StopId);
			// The fan-out fix: a dealer phones his OWN TOWN's stations, not the whole region's panel.
			int worstFanOut = cities
				.SelectMany(c => PlayerDesk.Instance.StopsInCity(c.cityId))
				.Where(s => s.Kind == PlayerDesk.StopKind.Shop && s.ReportsToTrades)
				.Select(s => s.ReportsToStationIds.Count)
				.DefaultIfEmpty(0).Max();

			// Early-game directive V2 §6.1 / §6.3: a Rolodex card's courtesy-call state and a booker's night and answer.
			PlayerDesk.Instance.WorkThePhones(out _);
			RolodexEntry courtesyEntry = PlayerDesk.Instance.Rolodex.FirstOrDefault();
			if (courtesyEntry != null) { courtesyEntry.labelIntroduced = true; courtesyEntry.movingReadWeek = 7; }
			// Hop-table crowd saturation: what a room's regulars already bought survives the save.
			PlayerDesk.PlayerStop crowdStop = homeStops.FirstOrDefault(st => st.Kind == PlayerDesk.StopKind.Venue);
			if (crowdStop != null) crowdStop.TableCrowds["probe_record_1"] = new PlayerDesk.TableCrowd { Bought = 17.5f, LastSale = TimeManager.Instance.CurrentDate };
			// Early-game F1: a room's table rights and its regulars' record memory survive the save.
			string tableRoom = SceneRoomCatalog.All.FirstOrDefault(PlayerDesk.RoomSellsRecords)?.Id;
			if (tableRoom != null) PlayerDesk.Instance.StageRoomTableForChecks(tableRoom, true, 5, .2f, "probe_record_1", 12.25f, TimeManager.Instance.CurrentDate);
			string bookingRoom = SceneRoomCatalog.All.FirstOrDefault(r => r.IsPerformance)?.Id;
			if (bookingRoom != null) {
				LocalSceneRoomService.AddBooking(new SceneBooking { RoomId = bookingRoom, ArtistId = "probe-act", LabelId = PlayerDesk.Instance.Label.labelId, Day = 400, Status = SceneBillStatus.Scheduled, Note = "probe booking", Residency = true, Commission = 1.25f });
				LocalSceneRoomService.RecordPitch(new SceneBookerPitch { RoomId = bookingRoom, ArtistId = "probe-act", LabelId = PlayerDesk.Instance.Label.labelId, Day = 3, Accepted = false, ShowsAtPitch = 2 });
			}

			// Early-game §4.3: a backer agreement four payments in (one missed), its ledger, standing and an open offer.
			var probeLoan = PlayerDesk.NewAgreementForChecks(PlayerDesk.BackerSource.MerchantLender, "Probe Lender", null, 500f, PlayerDesk.BackerRate, TimeManager.Instance.CurrentDate);
			{
				var due = probeLoan.FirstDue;
				foreach (float cashThen in new[] { 400f, 0f, 400f, 400f }) { float c = cashThen; probeLoan.Settle(due, ref c); due = PlayerDesk.NextFirstForChecks(due); }
			}
			PlayerDesk.Instance.StageBackerForChecks(probeLoan, new PlayerDesk.BackerOffer { Made = TimeManager.Instance.CurrentDate, Expires = PlayerDesk.NextFirstForChecks(TimeManager.Instance.CurrentDate),
				Objection = "probe objection", Terms = { new PlayerDesk.BackerTerms("Take a smaller sum", 300f, PlayerDesk.BackerRate, "probe") } });

			// Early-game §7.1: a booked demo with its held deposit, a delivered one, and a standing refusal.
			var demoAct = ArtistManager.Instance.GetAllArtists().FirstOrDefault(a => string.IsNullOrEmpty(a.labelId));
			PlayerDesk.DemoJob demoBooked = null;
			if (demoAct != null) {
				var dq = new PlayerDesk.DemoQuote("probe_room", "Probe Room", 500, PlayerDesk.DemoStartHour, PlayerDesk.DemoHours, 48f, PlayerDesk.DemoDubCost, PlayerDesk.DemoProducerFee);
				demoBooked = PlayerDesk.Instance.StageDemoForChecks(demoAct, dq);
				PlayerDesk.Instance.StageDemoForChecks(demoAct, dq with { Day = 501 }).Status = PlayerDesk.DemoStatus.Delivered;
			}

			// Early-game §5: a lease out with its ledger, an unreleased master held for a buyer, an open offer, a pass, a tape
			// in the post and a call with an appointment.
			var probeBuyer = CompetitorManager.Instance.GetOperatingLabels().First(l => !l.isPlayerOwned && l.IsActive);
			int pd = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
			var probeLease = new MasterDeal { Id = "probe_md_1", BuyerLabelId = probeBuyer.labelId, BuyerName = probeBuyer.labelName, RecordId = "probe_record_9",
				Title = "Probe Lease", ArtistId = "probe-act", ArtistName = "Probe Act", Status = MasterDealStatus.Out, SignedDay = 10, ReleasedDay = 30, ExpiresDay = pd + 364,
				NextStatementDay = pd + 91, Units = 400, Earned = 27.44f, Recouped = 27.44f, ActUnitsUnsettled = 400, StockCopies = 12, StockValue = 1.68f,
				Terms = new MasterDealTerms { Kind = MasterDealKind.Lease, Advance = 300f, RoyaltyRate = .07f, TermWeeks = 52, ReleaseWithinDays = 42, Why = "probe lease" } };
			probeLease.Ledger.AddRange(new[] {
				new MasterLedgerEntry { Day = 10, Kind = MasterLedgerKind.Advance, Amount = 300f },
				new MasterLedgerEntry { Day = 10, Kind = MasterLedgerKind.Stock, Amount = 1.68f, Units = 12 },
				new MasterLedgerEntry { Day = 30, Kind = MasterLedgerKind.Released },
				new MasterLedgerEntry { Day = 37, Kind = MasterLedgerKind.Earned, Amount = 27.44f, Units = 400 },
				new MasterLedgerEntry { Day = 37, Kind = MasterLedgerKind.Recouped, Amount = 27.44f } });
			PlayerDesk.Instance.StageMasterDealForChecks(probeLease);
			var heldRecord = new Record { recordId = "probe_held", title = "Probe Held", artistId = "probe-act", artistName = "Probe Act", hookStrength = .6f, productionQuality = .4f };
			PlayerDesk.Instance.StageMasterDealForChecks(new MasterDeal { Id = "probe_md_2", BuyerLabelId = probeBuyer.labelId, BuyerName = probeBuyer.labelName,
				RecordId = "probe_held", Title = "Probe Held", ArtistId = "probe-act", Status = MasterDealStatus.AwaitingRelease, SignedDay = 50, ReleaseDay = pd + 20, ReleaseByDay = pd + 42,
				Terms = new MasterDealTerms { Kind = MasterDealKind.Sale, Advance = 500f } },
				new PlayerDesk.Master { Record = heldRecord, ArtistId = "probe-act", SongTitle = "Probe Held", ProductionCost = 55f, Cut = TimeManager.Instance.CurrentDate });
			PlayerDesk.Instance.StageMasterOfferForChecks(new MasterDealOffer { Id = "probe_mo_1", BuyerLabelId = probeBuyer.labelId, BuyerName = probeBuyer.labelName,
				RecordId = "probe_record_1", Title = "Probe Offer", Route = MasterRoute.Inbound, MadeDay = 1, ExpiresDay = 9999, Read = .7f, Answer = "probe answer",
				Terms = { new MasterDealTerms { Kind = MasterDealKind.SaleWithAct, Advance = 450f, RoyaltyRate = .03f,
					ActTerms = new ContractTermSheet(40f, .05f, 3, 4, true, false, .2f, ManagerArchetype.None, null, "probe act terms") } } });
			PlayerDesk.Instance.StageMasterPassForChecks(new MasterPass { BuyerLabelId = probeBuyer.labelId, RecordId = "probe_record_2", Day = 4, Evidence = "unreleased", Reason = "probe pass" });
			PlayerDesk.Instance.StageMasterPostingForChecks(new MasterPosting { BuyerLabelId = probeBuyer.labelId, RecordId = "probe_record_3", SentDay = pd, AnswerDay = pd + 21, Solicited = true });

			// Early-game publishing books: a settled quarter with its statement, an unsettled quarter far ahead, a writer's-half line.
			{
				var books = new PublishingRoyaltyBooks { Performances = 3000, PerformanceEarned = 60f, PerformancePaid = 20f, WriterPerformancePaid = 20f, WriterMechanicalPaid = 4.5f };
				books.Lines.AddRange(new[] {
					new PublishingRoyaltyLine { Day = 7, Kind = PublishingLineKind.PerformanceLogged, SongId = "probe_song_1", Title = "Probe Aired", RecordId = "probe_record_1",
						ArtistId = "probe-writer", Performances = 1000, Amount = 20f, WriterAmount = 20f, PayOnDay = 182, Settled = true },
					new PublishingRoyaltyLine { Day = 182, Kind = PublishingLineKind.PerformanceStatement, Performances = 1000, Amount = 20f, WriterAmount = 20f },
					new PublishingRoyaltyLine { Day = pd, Kind = PublishingLineKind.PerformanceLogged, SongId = "probe_song_1", Title = "Probe Aired", RecordId = "probe_record_1",
						ArtistId = "probe-writer", Performances = 2000, Amount = 40f, WriterAmount = 40f, PayOnDay = pd + 1000 },
					new PublishingRoyaltyLine { Day = pd, Kind = PublishingLineKind.WriterMechanical, ArtistId = "probe-writer", Title = "Probe Writer", Units = 450, Amount = 4.5f } });
				PlayerDesk.Instance.StagePublishingForChecks(books);
			}

			// Early-game §7.2: a placement out with its ledger, one held with a cut pending, an open offer, a pass and a tape.
			// The placement out points at a live chart record: a dawn runs before the check, and a record off the chart ends it.
			string probeCutRecord = ChartManager.Instance.GetAllRecords().First(r => r.baseRecord != null && !r.baseRecord.isPlayerOwned).baseRecord.recordId;
			var probeCut = new SongPlacement { Id = "probe_sp_1", BuyerLabelId = probeBuyer.labelId, BuyerName = probeBuyer.labelName, SongId = "probe_song_1",
				Title = "Probe Placed", Advance = 60f, Status = SongPlacementStatus.Out, SignedDay = 12, HoldUntilDay = 194, RecordId = probeCutRecord,
				ArtistId = "probe-cutter", ArtistName = "Probe Cutter", ReleasedDay = 40, NextStatementDay = pd + 91, Units = 900, Earned = 85.5f, Recouped = 60f, Paid = 0f };
			probeCut.Ledger.AddRange(new[] {
				new SongPlacementLedgerEntry { Day = 12, Kind = SongPlacementLedgerKind.Advance, Amount = 60f },
				new SongPlacementLedgerEntry { Day = 40, Kind = SongPlacementLedgerKind.Cut },
				new SongPlacementLedgerEntry { Day = 47, Kind = SongPlacementLedgerKind.Earned, Amount = 85.5f, Units = 900 },
				new SongPlacementLedgerEntry { Day = 47, Kind = SongPlacementLedgerKind.Recouped, Amount = 60f } });
			PlayerDesk.Instance.StagePlacementForChecks(probeCut);
			PlayerDesk.Instance.StagePlacementForChecks(new SongPlacement { Id = "probe_sp_2", BuyerLabelId = probeBuyer.labelId, BuyerName = probeBuyer.labelName,
				SongId = "probe_song_2", Title = "Probe Held Song", Advance = 25f, Status = SongPlacementStatus.Held, SignedDay = pd, HoldUntilDay = pd + 182,
				PendingRecordId = "probe_pending_cut", PendingDay = pd + 365,   // a dawn passes before the check; keep the pending cut unresolved
				Ledger = { new SongPlacementLedgerEntry { Day = pd, Kind = SongPlacementLedgerKind.Advance, Amount = 25f } } });
			PlayerDesk.Instance.StagePlacementOfferForChecks(new SongPlacementOffer { Id = "probe_po_1", BuyerLabelId = probeBuyer.labelId, BuyerName = probeBuyer.labelName,
				SongId = "probe_song_3", Title = "Probe Song Offer", Route = MasterRoute.Post, MadeDay = 1, ExpiresDay = 9999, Read = .61f, Answer = "probe song answer",
				Advance = 45f, HoldDays = 182, Cover = true, Why = "probe why" });
			PlayerDesk.Instance.StagePlacementPassForChecks(new SongPlacementPass { BuyerLabelId = probeBuyer.labelId, SongId = "probe_song_4", Day = 6, Evidence = "unreleased", Reason = "probe song pass" });
			PlayerDesk.Instance.StagePlacementPostingForChecks(new SongPlacementPosting { BuyerLabelId = probeBuyer.labelId, SongId = "probe_song_5", SentDay = pd, AnswerDay = pd + 19, Solicited = false });

            var infoSave = PlayerDesk.Instance.CaptureState();
            infoSave.SceneInformation = new SceneInformationKnowledge {
                Contacts = new() { new() { ContactId = "probe-contact", HeardBillIds = new() { "probe-bill-1", "probe-bill-2" } } },
                Leads = new() { new() { Id = "probe-lead", ArtistId = "probe-artist", ContactId = "probe-contact", BillId = "probe-bill", RoomId = cityId + ":road", ReceivedDay = 1, PerformanceDay = 10, ExpiresDay = 10, Evidence = "Gzip information fixture" } },
                ReadEvents = new() { ["probe-news"] = 3 } };
            if (!PlayerDesk.Instance.RestoreState(infoSave, out _)) throw new InvalidOperationException("Information fixture restore failed.");
            string sceneInformation0 = JsonSerializer.Serialize(PlayerDesk.Instance.CaptureState().SceneInformation, SaveGameService.TestJsonOptions);
			string payola0 = JsonSerializer.Serialize(ChartManager.Instance.CapturePayola(), SaveGameService.TestJsonOptions);
			// Save-time snapshot of world + player.
			int week0 = ChartManager.Instance.GetCurrentChartWeek();
			int labels0 = ChartManager.Instance.GetAllLabels().Count;
			int artists0 = ArtistManager.Instance.GetAllArtists().Count;
			AILabel sample0 = ChartManager.Instance.GetAllLabels().FirstOrDefault(l => !l.isPlayerOwned);
			string sampleId = sample0?.labelId; float sampleCash0 = sample0?.cashReserves ?? 0f;
			string playerName0 = PlayerDesk.Instance.Label.labelName; float playerCash0 = PlayerDesk.Instance.Label.cashReserves;

			if (!SaveGameService.Save(slot, out string saveMsg)) { GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=save:{saveMsg}"); GetTree().Quit(1); return; }

			// Perturb: advance a week (moves the whole world) and drain the player's cash.
			AdvanceOneChartWeek();
			PlayerDesk.Instance.Label.cashReserves = -99999f;
			int weekPerturbed = ChartManager.Instance.GetCurrentChartWeek();

			if (!SaveGameService.Load(slot, out string loadMsg)) { GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=load:{loadMsg}"); GetTree().Quit(1); return; }

            if (sceneInformation0 != JsonSerializer.Serialize(PlayerDesk.Instance.CaptureState().SceneInformation, SaveGameService.TestJsonOptions))
                throw new InvalidOperationException("Scene information gzip roundtrip differs.");
            GD.Print("SCENE_INFORMATION_GZIP_PASS");
			string payola1 = JsonSerializer.Serialize(ChartManager.Instance.CapturePayola(), SaveGameService.TestJsonOptions);
			bool payolaOk = payola0 == payola1 && payola0 != "null";
			GD.Print($"PAYOLA_ROUNDTRIP actions={ChartManager.Instance.PayolaActions.Count} " +
				$"trail={ChartManager.Instance.PayolaExposure(PlayerDesk.Instance.Label.labelId):F3} ok={payolaOk}");
			// Verify everything is back to the save-time state.
			int week1 = ChartManager.Instance.GetCurrentChartWeek();
			int labels1 = ChartManager.Instance.GetAllLabels().Count;
			int artists1 = ArtistManager.Instance.GetAllArtists().Count;
			float sampleCash1 = ChartManager.Instance.GetLabelById(sampleId)?.cashReserves ?? float.NaN;
			string playerName1 = PlayerDesk.Instance.Label?.labelName;
			float playerCash1 = PlayerDesk.Instance.Label?.cashReserves ?? float.NaN;

			// The hand-mutated stop above: identity regenerates fresh (same StopId, since it's a pure
			// function of the unchanged world seed), so the mutable state should have round-tripped
			// through StopState onto that same stop.
			PlayerDesk.PlayerStop probeStop1 = PlayerDesk.Instance.StopsInCity(cityId).FirstOrDefault(s => s.StopId == probeStop.StopId);
			bool stopOk = probeStop1 != null
				&& Math.Abs(probeStop1.Relationship - 0.62f) < 0.001f
				&& Math.Abs(probeStop1.OpenBalance - 17.5f) < 0.01f
				&& probeStop1.OnHand.TryGetValue("probe_record_1", out PlayerDesk.ConsignmentLot probeLot)
				&& probeLot.Remaining == 12 && probeLot.Placed == 20 && probeLot.DaysSinceRestock == 3 && probeLot.ConsignmentTerms
				&& probeStop1.LastApproachDate == TimeManager.Instance.CurrentDate
				&& probeStop1.PassedRecordIds.Contains("probe_record_2");
			GD.Print($"STOPS_ROUNDTRIP stopId={probeStop.StopId} found={probeStop1 != null} " +
				$"relationship={probeStop1?.Relationship} openBalance={probeStop1?.OpenBalance} " +
				$"lastApproach={probeStop1?.LastApproachDate} passed={probeStop1?.PassedRecordIds.Count} ok={stopOk}");

			bool oneStopOk = true;
			if (probeOneStop != null) {
				PlayerDesk.PlayerStop probeOneStop1 = PlayerDesk.Instance.StopsInCity(probeOneStop.CityId)
					.FirstOrDefault(s => s.StopId == probeOneStop.StopId);
				oneStopOk = probeOneStop1 != null && probeOneStop1.OneStopUnlocked && probeOneStop1.OneStopTrusted;
				GD.Print($"ONESTOP_ROUNDTRIP stopId={probeOneStop.StopId} found={probeOneStop1 != null} " +
					$"unlocked={probeOneStop1?.OneStopUnlocked} trusted={probeOneStop1?.OneStopTrusted} ok={oneStopOk}");
			}

			var ringAfter = PlayerDesk.Instance.PendingRingsForChecks.FirstOrDefault(r => r.RecordId == "probe_record_ring");
			bool ringOk = ringAfter != null && $"{ringAfter.StopId}|{ringAfter.Day}|{string.Join(",", ringAfter.Tries)}" == ringKey0;
			GD.Print($"PENDING_RING_ROUNDTRIP ok={ringOk}");

			PlayerDesk.PlayerRunner runner1 = PlayerDesk.Instance.Runner;
			PlayerDesk.PlayerStop routeStop1 = PlayerDesk.Instance.StopsInCity(cityId).FirstOrDefault(s => s.StopId == routeStop.StopId);
			PlayerDesk.ConsignmentLot runnerLot = null;
			bool runnerLotOk = routeStop1 != null && routeStop1.OnHand.TryGetValue("probe_record_3", out runnerLot)
				&& runnerLot.RunnerSourced && runnerLot.Remaining == 5;
			bool runnerOk = PlayerDesk.Instance.RunnerUnlocked && runner1 != null
				&& runner1.CartonRecordId == "probe_record_3" && runner1.CartonRemaining == 42
				&& runner1.RouteStopIds.Contains(routeStop.StopId)
				&& runner1.Familiarity.TryGetValue(routeStop.StopId, out float fam) && Math.Abs(fam - 0.37f) < 0.001f
				&& runnerLotOk;
			GD.Print($"RUNNER_ROUNDTRIP unlocked={PlayerDesk.Instance.RunnerUnlocked} hasRunner={runner1 != null} " +
				$"cartonRecord={runner1?.CartonRecordId} cartonQty={runner1?.CartonRemaining} " +
				$"onRoute={runner1?.RouteStopIds.Contains(routeStop.StopId)} lotRunnerSourced={runnerLot?.RunnerSourced} ok={runnerOk}");

			var creditOwed1 = PlayerDesk.Instance.PlantCreditOwed;
			bool plantCreditOk = creditOwed1.HasValue && creditOwed1.Value.RecordId == "probe_record_5"
				&& Math.Abs(creditOwed1.Value.Amount - 313f) < 0.01f && creditOwed1.Value.WeeksAway == PlayerDesk.PlantCreditTermWeeks;
			GD.Print($"PLANT_CREDIT_ROUNDTRIP found={creditOwed1.HasValue} recordId={creditOwed1?.RecordId} " +
				$"amount={creditOwed1?.Amount} weeksAway={creditOwed1?.WeeksAway} ok={plantCreditOk}");

			var invoices1 = PlayerDesk.Instance.OutstandingInvoices().ToList();
			bool receivableOk = invoices1.Any(inv => Math.Abs(inv.Amount - 200f) < 0.01f);
			GD.Print($"RECEIVABLE_ROUNDTRIP count={invoices1.Count} found200={receivableOk}");
			bool factorOk = false;
			if (receivableOk) {
				int idx = invoices1.FindIndex(inv => Math.Abs(inv.Amount - 200f) < 0.01f);
				float rate = PlayerDesk.Instance.FactorRatePreview(idx);
				float cashBefore = PlayerDesk.Instance.Label.cashReserves;
				float owedBefore = PlayerDesk.Instance.Label.outstandingWholesaleReceivables;
				if (!PlayerDesk.Instance.FactorReceivable(idx, out string factorMsg)) {
					GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=factor:{factorMsg}");
					GetTree().Quit(1);
					return;
				}
				float cashAfter = PlayerDesk.Instance.Label.cashReserves;
				float owedAfter = PlayerDesk.Instance.Label.outstandingWholesaleReceivables;
				float expectedCash = 200f * rate;
				factorOk = Math.Abs((cashAfter - cashBefore) - expectedCash) < 0.01f && Math.Abs((owedBefore - owedAfter) - 200f) < 0.01f
					&& !PlayerDesk.Instance.OutstandingInvoices().Any(inv => Math.Abs(inv.Amount - 200f) < 0.01f);
				GD.Print($"FACTOR_CHECK rate={rate:F2} cashDelta={cashAfter - cashBefore:F2} expectedCash={expectedCash:F2} owedDelta={owedBefore - owedAfter:F2} ok={factorOk}");
			}

			// Distribution-expansion §9: one-stop exposure, master sold/leased state, the unsigned offer
			// on the desk, and the SIGNED deal on Label.ActiveDeal should all have round-tripped.
			bool oneStopKnownOk = PlayerDesk.Instance.IsOneStopKnown("probe_record_6");
			bool masterSoldOk = PlayerDesk.Instance.IsMasterOut("probe_record_7");
			bool masterLeasedOk = PlayerDesk.Instance.IsMasterOut("probe_record_8");
			GD.Print($"MASTER_DEAL_ROUNDTRIP oneStopKnown={oneStopKnownOk} sold={masterSoldOk} leased={masterLeasedOk}");

			DistributionDeal pendingOffer1 = PlayerDesk.Instance.PendingDistributionOffer;
			bool pendingOfferOk = pendingOffer1 != null && pendingOffer1.distributorId == "probe_distributor_1"
				&& Math.Abs(pendingOffer1.advance - 500f) < 0.01f && pendingOffer1.termWeeks == 78
				&& pendingOffer1.origin == DealOrigin.LabelSought && !pendingOffer1.ownsMasters;
			GD.Print($"PENDING_OFFER_ROUNDTRIP found={pendingOffer1 != null} distributor={pendingOffer1?.distributorId} ok={pendingOfferOk}");

			DistributionDeal activeDeal1 = PlayerDesk.Instance.Label?.activeDeal;
			bool activeDealOk = activeDeal1 != null && activeDeal1.distributorId == (LabelReleaseProgramme.Enabled
					? CompetitorManager.Instance.GetAllLabels().First(l => l.IsActive && l.tier == LabelTier.Major && !l.isPlayerOwned).labelId : "probe_distributor_2")
				&& Math.Abs(activeDeal1.advance - 800f) < 0.01f && activeDeal1.termWeeks == 104
				&& activeDeal1.origin == DealOrigin.DistributorCourted && activeDeal1.ownsMasters;
			GD.Print($"ACTIVE_DEAL_ROUNDTRIP found={activeDeal1 != null} distributor={activeDeal1?.distributorId} ownsMasters={activeDeal1?.ownsMasters} ok={activeDealOk}");

			// Promo mechanic directive §14 verification 2: everything staged above should have come back.
			PlayerDesk.PressStock promoStock1 = PlayerDesk.Instance.StockFor("probe_record_9");
			bool promoStockOk = promoStock1 != null && promoStock1.Remaining == 380 && promoStock1.PromoRemaining == 120
				&& promoStock1.TotalPressed == 500 && Math.Abs(promoStock1.TotalSpent - 183f) < 0.01f;
			bool servicingOk = servicedStationA == null
				|| (PlayerDesk.Instance.IsServiced("probe_record_9", servicedStationA)
					&& Math.Abs(PlayerDesk.Instance.ServicingConviction("probe_record_9", servicedStationA) - 0.75f) < 0.001f
					&& (servicedStationB == null
						|| (PlayerDesk.Instance.IsServiced("probe_record_9", servicedStationB)
							&& Math.Abs(PlayerDesk.Instance.ServicingConviction("probe_record_9", servicedStationB) - 0.20f) < 0.001f)));
			bool tradePickOk = PlayerDesk.Instance.ActiveTradeOutcome("probe_record_9") == TradeOutcome.Spotlight;
			bool tradeAdOk = PlayerDesk.Instance.ActiveTradeAdTier("probe_record_9") == TradeAdTier.HalfPage;
			bool knowsReportsOk = reportingStop == null || PlayerDesk.Instance.KnowsWhoReports(reportingStop.StopId);
			// A dealer reports to at most his own town's one or two stations (directive §7.1), never the
			// region's whole reporter panel -- the bug that made one favour a region-wide advocacy grant.
			bool fanOutOk = worstFanOut <= 2;
			GD.Print($"PROMO_ROUNDTRIP stock={promoStockOk} (rem={promoStock1?.Remaining} promo={promoStock1?.PromoRemaining}) " +
				$"servicing={servicingOk} tradePick={tradePickOk} tradeAd={tradeAdOk} knowsReports={knowsReportsOk} " +
				$"maxStationsPerDealer={worstFanOut} fanOut={fanOutOk}");

			// Advance one week past the load. This is the exact path that regressed: the post-load settlement
			// rejects as out-of-order if CompetitorManager's lastBookedSettlementId wasn't restored in step with
			// the chart week. A throw here surfaces via the outer catch as SAVELOAD_INTEGRATION_ERROR.
			AdvanceOneChartWeek();
			int week2 = ChartManager.Instance.GetCurrentChartWeek();

			// Re-save after the post-load week. New AI records minted this week collide with restored ids and the
			// record-capture ToDictionary throws unless generatedRecordCounter was restored -- the exact overwrite
			// path that regressed. A throw surfaces via the outer catch as SAVELOAD_INTEGRATION_ERROR.
			if (!SaveGameService.Save(slot, out string resaveMsg)) { GD.Print($"SAVELOAD_INTEGRATION_FAIL reason=resave:{resaveMsg}"); GetTree().Quit(1); return; }

			var fails = new System.Collections.Generic.List<string>();
			if (week1 != week0) fails.Add($"week {week0}->{week1} (perturbed {weekPerturbed})");
			if (week2 != week1 + 1) fails.Add($"postLoadWeek {week1}->{week2} (expected +1)");
			if (labels1 != labels0) fails.Add($"labels {labels0}->{labels1}");
			if (artists1 != artists0) fails.Add($"artists {artists0}->{artists1}");
			if (Math.Abs(sampleCash1 - sampleCash0) > 0.01f) fails.Add($"aiLabelCash {sampleCash0}->{sampleCash1}");
			if (playerName1 != playerName0) fails.Add($"playerName {playerName0}->{playerName1}");
			if (Math.Abs(playerCash1 - playerCash0) > 0.01f) fails.Add($"playerCash {playerCash0}->{playerCash1}");
			if (!stopOk) fails.Add($"stopState stopId={probeStop.StopId} found={probeStop1 != null}");
			if (!oneStopOk) fails.Add($"oneStopState stopId={probeOneStop?.StopId}");
			if (!ringOk) fails.Add("pending ring lost or moved on round-trip");
			if (!runnerOk) fails.Add($"runnerState stopId={routeStop.StopId}");
			if (!promoOk) fails.Add("projectPromoSmoke");
			if (!payolaOk) fails.Add("payola ledger lost or changed on round-trip");
			if (!plantCreditOk) fails.Add("plantCreditState");
			if (!receivableOk) fails.Add("wholesaleReceivable lost on round-trip");
			else if (!factorOk) fails.Add("factorReceivable math");
			if (!oneStopKnownOk) fails.Add("oneStopKnownRecordIds lost on round-trip");
			if (!masterSoldOk) fails.Add("soldMasterRecordIds lost on round-trip");
			if (!masterLeasedOk) fails.Add("leasedMasterExpiryWeek lost on round-trip");
			if (!pendingOfferOk) fails.Add("pendingDistributionOffer lost on round-trip");
			if (!activeDealOk) fails.Add("player Label.activeDeal lost on round-trip");
			if (!promoStockOk) fails.Add("PressStock.PromoRemaining lost on round-trip");
			if (!servicingOk) fails.Add("RecordServicing lost on round-trip (RebuildRadioForLoad wipe?)");
			if (!tradePickOk) fails.Add("TradeSubmission lost on round-trip");
			if (!tradeAdOk) fails.Add("TradeAd lost on round-trip");
			if (!knowsReportsOk) fails.Add("knownReportingStopIds lost on round-trip");
			if (!fanOutOk) fails.Add($"reporting fan-out {worstFanOut} stations per dealer (expected <= 2)");
			var courtesy1 = courtesyEntry == null ? null : PlayerDesk.Instance.Rolodex.FirstOrDefault(e => e.djId == courtesyEntry.djId);
			if (courtesyEntry != null && (courtesy1 == null || !courtesy1.labelIntroduced || courtesy1.movingReadWeek != 7)) fails.Add("Rolodex courtesy-call state lost on round-trip");
			if (crowdStop != null) {
				var crowd1 = PlayerDesk.Instance.StopsInCity(cityId).FirstOrDefault(st => st.StopId == crowdStop.StopId)?.TableCrowds is { } tc && tc.TryGetValue("probe_record_1", out var c1) ? c1 : null;
				bool crowdOk = crowd1 != null && Math.Abs(crowd1.Bought - 17.5f) < 0.001f && crowd1.LastSale.Equals(crowdStop.TableCrowds["probe_record_1"].LastSale);
				GD.Print($"TABLE_CROWD_ROUNDTRIP stop={crowdStop.StopId} bought={crowd1?.Bought} ok={crowdOk}");
				if (!crowdOk) fails.Add("hop-table crowd lost on round-trip");
			}
			{
				var loan1 = PlayerDesk.Instance.Backer;
				bool backerOk = loan1 != null && loan1.Source == PlayerDesk.BackerSource.MerchantLender && loan1.BackerName == "Probe Lender"
					&& Math.Abs(loan1.Principal - 500f) < 0.001f && Math.Abs(loan1.PrincipalPaid - probeLoan.PrincipalPaid) < 0.001f
					&& Math.Abs(loan1.InterestAccrued - probeLoan.InterestAccrued) < 0.001f && Math.Abs(loan1.InterestPaid - probeLoan.InterestPaid) < 0.001f
					&& loan1.Missed == probeLoan.Missed && probeLoan.Missed == 1 && loan1.ConsecutiveMissed == probeLoan.ConsecutiveMissed
					&& Math.Abs(loan1.Standing - probeLoan.Standing) < 0.001f && loan1.FirstDue.Equals(probeLoan.FirstDue) && loan1.LastAccrual.Equals(probeLoan.LastAccrual)
					&& loan1.Ledger.Count == probeLoan.Ledger.Count && loan1.LedgerAgrees()
					&& PlayerDesk.Instance.PendingBackerOffer?.Terms.Count == 1 && PlayerDesk.Instance.PendingBackerOffer.Objection == "probe objection";
				GD.Print($"BACKER_ROUNDTRIP paid={loan1?.PrincipalPaid} interest={loan1?.InterestPaid} missed={loan1?.Missed} ledger={loan1?.Ledger.Count} ok={backerOk}");
				if (!backerOk) fails.Add("backer agreement/ledger/offer lost on round-trip");
			}
			if (demoBooked != null) {
				var jobs1 = PlayerDesk.Instance.DemoJobs;
				var b1 = jobs1.FirstOrDefault(j => j.Id == demoBooked.Id);
				bool demoOk = jobs1.Count == 2 && b1 != null && b1.Status == PlayerDesk.DemoStatus.Booked && Math.Abs(b1.DepositHeld - (48f + PlayerDesk.DemoDubCost)) < 0.001f
					&& b1.Day == 500 && b1.RoomName == "Probe Room" && b1.ArtistId == demoAct.artistId && jobs1.Count(j => j.Status == PlayerDesk.DemoStatus.Delivered) == 1;
				GD.Print($"DEMO_ROUNDTRIP jobs={jobs1.Count} held={b1?.DepositHeld} ok={demoOk}");
				if (!demoOk) fails.Add("demo bookings lost on round-trip");
			}
			{
				var desk1 = PlayerDesk.Instance;
				var lease1 = desk1.MasterDeals.FirstOrDefault(d => d.Id == "probe_md_1");
				var held1 = desk1.MasterDeals.FirstOrDefault(d => d.Id == "probe_md_2");
				var offer1 = desk1.MasterOffers.FirstOrDefault(o => o.Id == "probe_mo_1");
				bool masterOk = lease1 != null && lease1.Status == MasterDealStatus.Out && lease1.Terms.Kind == MasterDealKind.Lease && Math.Abs(lease1.Terms.Advance - 300f) < .001f
					&& lease1.Units == 400 && lease1.ActUnitsUnsettled == 400 && lease1.ExpiresDay == pd + 364 && lease1.Ledger.Count == 5 && lease1.LedgerAgrees()
					&& held1 != null && held1.Status == MasterDealStatus.AwaitingRelease && desk1.HoldsMasterForChecks("probe_md_2") && desk1.IsMasterOut("probe_held")
					&& desk1.IsMasterOut("probe_record_9")
					&& offer1 != null && offer1.Terms.Count == 1 && offer1.Terms[0].ActTerms?.DemandSummary == "probe act terms" && offer1.Route == MasterRoute.Inbound
					&& desk1.MasterPasses.Any(p => p.Reason == "probe pass") && desk1.MasterPostings.Any(p => p.RecordId == "probe_record_3" && p.Solicited && p.AnswerDay == pd + 21);
				GD.Print($"MASTER_SHOP_ROUNDTRIP deals={desk1.MasterDeals.Count} offers={desk1.MasterOffers.Count} ledger={lease1?.Ledger.Count} " +
					$"lease={lease1?.Status}/{lease1?.Units}/{lease1?.ActUnitsUnsettled}/{lease1?.ExpiresDay}=={pd + 364}/{lease1?.LedgerAgrees()} " +
					$"held={held1?.Status}/{desk1.HoldsMasterForChecks("probe_md_2")}/{desk1.IsMasterOut("probe_held")} offer={offer1?.Terms.Count}/{offer1?.Terms.FirstOrDefault()?.ActTerms?.DemandSummary} " +
					$"pass={desk1.MasterPasses.Count} post={desk1.MasterPostings.Count} ok={masterOk}");
				if (!masterOk) fails.Add("master deals/offers/passes/postings lost on round-trip");
			}
			{
				var desk1 = PlayerDesk.Instance;
				var cut1 = desk1.Placements.FirstOrDefault(d => d.Id == "probe_sp_1");
				var held1 = desk1.Placements.FirstOrDefault(d => d.Id == "probe_sp_2");
				var offer1 = desk1.PlacementOffers.FirstOrDefault(o => o.Id == "probe_po_1");
				bool placementOk = cut1 != null && cut1.Status == SongPlacementStatus.Out && cut1.Units == 900 && Math.Abs(cut1.Earned - 85.5f) < .001f
					&& Math.Abs(cut1.OwedNow - 25.5f) < .001f && cut1.ReleasedDay == 40 && cut1.RecordId == probeCutRecord && cut1.Ledger.Count == 4 && cut1.LedgerAgrees()
					&& held1 != null && held1.Status == SongPlacementStatus.Held && held1.PendingRecordId == "probe_pending_cut" && held1.HoldUntilDay == pd + 182
					&& offer1 != null && offer1.Cover && Math.Abs(offer1.Advance - 45f) < .001f && offer1.Route == MasterRoute.Post
					&& desk1.PlacementPasses.Any(p => p.Reason == "probe song pass") && desk1.PlacementPostings.Any(p => p.SongId == "probe_song_5" && p.AnswerDay == pd + 19);
				GD.Print($"SONG_PLACEMENT_ROUNDTRIP placements={desk1.Placements.Count} offers={desk1.PlacementOffers.Count} cut={cut1?.Status}/{cut1?.Units}/{cut1?.OwedNow}/{cut1?.LedgerAgrees()} " +
					$"held={held1?.Status}/{held1?.PendingRecordId} offer={offer1?.Advance}/{offer1?.Cover} pass={desk1.PlacementPasses.Count} post={desk1.PlacementPostings.Count} ok={placementOk}");
				if (!placementOk) fails.Add("song placements/offers/passes/postings lost on round-trip");
			}
			{
				var pub1 = PlayerDesk.Instance.Publishing;
				var open1 = pub1.Lines.FirstOrDefault(l => l.Kind == PublishingLineKind.PerformanceLogged && !l.Settled);
				bool publishingOk = pub1.Lines.Count == 4 && pub1.Performances == 3000 && Math.Abs(pub1.PerformanceOwed - 40f) < .001f && pub1.LedgerAgrees()
					&& open1 != null && open1.PayOnDay == pd + 1000 && open1.ArtistId == "probe-writer" && Math.Abs(open1.WriterAmount - 40f) < .001f
					&& Math.Abs(pub1.WriterMechanicalPaid - 4.5f) < .001f;
				GD.Print($"PUBLISHING_ROUNDTRIP lines={pub1.Lines.Count} plays={pub1.Performances} owed={pub1.PerformanceOwed} open={open1?.PayOnDay}=={pd + 1000} ledger={pub1.LedgerAgrees()} ok={publishingOk}");
				if (!publishingOk) fails.Add("publishing books lost on round-trip");
			}
			if (tableRoom != null) {
				var rights1 = PlayerDesk.Instance.LastTableRightsAsk(tableRoom);
				bool tableOk = rights1 != null && rights1.Granted && rights1.AskedDay == 5 && rights1.ExpiresDay == 5 + PlayerDesk.TableRightsTermDays
					&& Math.Abs(rights1.Cut - .2f) < 0.001f && Math.Abs(PlayerDesk.Instance.RoomTableCrowdForChecks(tableRoom, "probe_record_1") - 12.25f) < 0.001f;
				GD.Print($"ROOM_TABLE_ROUNDTRIP room={tableRoom} ok={tableOk}");
				if (!tableOk) fails.Add("room table rights/crowd lost on round-trip");
			}
			if (bookingRoom != null) {
				var booking1 =LocalSceneRoomService.Bookings.FirstOrDefault(b => b.ArtistId == "probe-act");
				var pitch1 = LocalSceneRoomService.LastPitch(bookingRoom, "probe-act");
				bool bookingOk = booking1 != null && booking1.Day == 400 && booking1.Status == SceneBillStatus.Scheduled && booking1.Note == "probe booking" && booking1.Residency && Math.Abs(booking1.Commission - 1.25f) < 0.001f && !booking1.CommissionCollected
					&& pitch1 != null && !pitch1.Accepted && pitch1.ShowsAtPitch == 2 && pitch1.Day == 3;
				GD.Print($"EARLY_GAME_ROUNDTRIP courtesy={courtesy1?.labelIntroduced}/{courtesy1?.movingReadWeek} booking={booking1 != null} pitch={pitch1 != null} ok={bookingOk}");
				if (!bookingOk) fails.Add("scene booking / booker pitch lost on round-trip");
			}

			SaveGameService.Delete(slot);
			if (fails.Count == 0) {
				GD.Print($"SAVELOAD_INTEGRATION_PASS weeks={weeks} week={week0} labels={labels0} artists={artists0} " +
					$"aiLabelCash={sampleCash0:F1} player={playerName0} playerCash={playerCash0:F1}");
				GetTree().Quit(0);
			} else {
				GD.Print("SAVELOAD_INTEGRATION_FAIL " + string.Join(" | ", fails));
				GetTree().Quit(1);
			}
		} catch (Exception e) {
			GD.PushError("SAVELOAD_INTEGRATION_ERROR: " + e);
			try { SaveGameService.Delete(slot); } catch { }
			GetTree().Quit(3);
		}
	}

	/// <summary>
	/// Publishing & Cover-Song Directive Part II, §II.0: proves MechanicalRoyaltyService's cent-for-cent
	/// math against a real player release and real sales, through the public SellCartonToOneStop verb
	/// (deterministic quantity, immediate COD cash -- the cleanest deterministic entry point into the
	/// same ChargeSide call BookSale also uses). Five scenarios, one synthetic single each, each sold
	/// once for a known quantity: public-domain (free), self-controlled (free -- paying yourself is a
	/// wash), writer-controlled (a real cash royalty to the controlling artist, not the performer),
	/// another in-game label's affiliate (the goldmine transfer), and an external publisher (a pure
	/// leak). A sixth reuses the public-domain A-side with an externally-controlled B-side snapshot to
	/// prove the two-composition, 4c-total-on-a-45 arithmetic. Every assertion is a real cash/royalty
	/// delta, not a mocked number.
	/// </summary>
	private void RunMechanicalRoyaltyCheck() {
		const int qty = 25;   // a trial carton: what a one-stop takes of an unknown single
		const float rate = MechanicalRoyaltyService.RatePerCopy;
		try {
			var cities = DistanceModel.GetCities();
			string cityId = cities.Count > 0 ? cities[0].cityId : null;
			if (cityId == null || PlayerDesk.Instance == null) { GD.Print("MECHANICAL_ROYALTY_CHECK_FAIL reason=no-city-or-desk"); GetTree().Quit(3); return; }
			if (!PlayerDesk.Instance.FoundLabel("Mechanical Test Records", cityId, out string founded)) {
				GD.Print($"MECHANICAL_ROYALTY_CHECK_FAIL reason=found:{founded}"); GetTree().Quit(3); return;
			}
			PlayerDesk desk = PlayerDesk.Instance;
			AILabel playerLabel = desk.Label;

			PlayerDesk.PlayerStop oneStop = cities.SelectMany(c => desk.StopsInCity(c.cityId))
				.FirstOrDefault(s => s.Kind == PlayerDesk.StopKind.OneStop);
			if (oneStop == null) { GD.Print("MECHANICAL_ROYALTY_CHECK_FAIL reason=no-onestop-anywhere"); GetTree().Quit(3); return; }
			if (oneStop.CityId != cityId && !desk.DriveTo(oneStop.CityId, out string driveMsg)) {
				GD.Print($"MECHANICAL_ROYALTY_CHECK_FAIL reason=drive:{driveMsg}"); GetTree().Quit(3); return;
			}
			oneStop.OneStopUnlocked = true;

			var allArtists = ArtistManager.Instance.GetAllArtists().ToList();
			SimulatedArtist performer = allArtists.FirstOrDefault();
			SimulatedArtist writer = allArtists.FirstOrDefault(a => a.artistId != performer?.artistId);
			AILabel otherLabel = ChartManager.Instance.GetAllLabels().FirstOrDefault(l => !l.isPlayerOwned && l.labelId != playerLabel.labelId);
			if (performer == null || writer == null || otherLabel == null) {
				GD.Print("MECHANICAL_ROYALTY_CHECK_FAIL reason=no-fixtures"); GetTree().Quit(3); return;
			}

			var fails = new System.Collections.Generic.List<string>();

			// One real sale, one control combo. Forces COD every time (a trusted one-stop pays net terms
			// on later calls, which would defer the cash and break the direct cashReserves assertion).
			(float labelDelta, float qtyGross, float qtyRoyalty) Sell(string recordId, PublishingControlType control,
				string ctrlLabelId, string ctrlArtistId, string bSideSongId = null,
				PublishingControlType bSideControl = PublishingControlType.Unknown, string bSideCtrlLabelId = null) {
				var record = new Record {
					recordId = recordId, title = recordId, artistId = performer.artistId, artistName = performer.stageName,
					format = ReleaseFormat.Single, primaryGenre = performer.primaryGenre,
					hookStrength = 0.5f, productionQuality = 0.5f, originality = 0.5f, danceability = 0.5f
				};
				CompetitorManager.Instance.ReleasePlayerRecord(playerLabel, performer, record, 0f, 0f, TimeManager.Instance.CurrentDate);
				record.publishingControl = control;
				record.publishingControllerLabelId = ctrlLabelId;
				record.publishingControllerArtistId = ctrlArtistId;
				record.bSideSongId = bSideSongId;
				record.bSidePublishingControl = bSideControl;
				record.bSidePublishingControllerLabelId = bSideCtrlLabelId;
				desk.DebugSetPressStock(recordId, qty, 0, qty, 0f);
				oneStop.OneStopTrusted = false; // force COD so the credit lands in cashReserves immediately

				while (!PlayerDesk.ShopDay(LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate))) TimeManager.Instance.DebugAdvanceDay();
				float fare = desk.ErrandTransitTo(oneStop.StopId).Fare;
				float PerformerOwed() => desk.Catalog.Owed.Where(o => o.ArtistId == performer.artistId).Sum(o => o.Amount);
				float performerBefore = PerformerOwed();
				float owedBefore = desk.Catalog.Owed.Sum(o => o.Amount);
				float cashBefore = playerLabel.cashReserves;
				if (!desk.SellCartonToOneStop(oneStop.StopId, recordId, qty, out string sellMsg))
					throw new InvalidOperationException($"SellCartonToOneStop failed for {recordId}: {sellMsg}");
				float cashAfter = playerLabel.cashReserves;
				float owed = desk.Catalog.Owed.Sum(o => o.Amount) - owedBefore;

				float gross = qty * PlayerDesk.OneStopUnitPriceForTest;
				float royalty = PerformerOwed() - performerBefore;   // the act's own royalty, after recoupment
				TimeManager.Instance.DebugAdvanceDay(); // fresh hour budget for the next scenario
				// Royalties and mechanicals stay in the drawer, owed, until the quarter's statements; the bus fare isn't the sale's.
				return (cashAfter - cashBefore + fare - owed, gross, royalty);
			}

			// 1. Public domain -- free.
			var (delta1, gross1, royalty1) = Sell("mech_test_pd", PublishingControlType.PublicDomain, null, null);
			float expected1 = gross1 - royalty1;
			if (Mathf.Abs(delta1 - expected1) > 0.01f) fails.Add($"publicDomain expected={expected1:F2} actual={delta1:F2}");

			// 2. Self-controlled (the label's own affiliate) -- free, paying yourself is a wash.
			var (delta2, gross2, royalty2) = Sell("mech_test_self", PublishingControlType.LabelAffiliate, playerLabel.labelId, null);
			float expected2 = gross2 - royalty2;
			if (Mathf.Abs(delta2 - expected2) > 0.01f) fails.Add($"selfControlled expected={expected2:F2} actual={delta2:F2}");

			// 3. Writer-controlled -- a real 2c/copy royalty to the WRITER, not the performer.
			float writerBefore3 = writer.totalRoyaltyEarnings;
			var (delta3, gross3, royalty3) = Sell("mech_test_writer", PublishingControlType.ArtistControlled, null, writer.artistId);
			float expectedMechanical3 = qty * rate;
			float expected3 = gross3 - royalty3 - expectedMechanical3;
			float writerDelta3 = writer.totalRoyaltyEarnings - writerBefore3;
			if (Mathf.Abs(delta3 - expected3) > 0.01f) fails.Add($"writerControlled label expected={expected3:F2} actual={delta3:F2}");
			if (Mathf.Abs(writerDelta3 - expectedMechanical3) > 0.001f) fails.Add($"writerControlled writer expected={expectedMechanical3:F2} actual={writerDelta3:F2}");

			// 4. Another in-game label's affiliate -- the goldmine transfer.
			float otherLabelBefore4 = otherLabel.cashReserves;
			var (delta4, gross4, royalty4) = Sell("mech_test_otherlabel", PublishingControlType.LabelAffiliate, otherLabel.labelId, null);
			float expectedMechanical4 = qty * rate;
			float expected4 = gross4 - royalty4 - expectedMechanical4;
			float otherLabelDelta4 = otherLabel.cashReserves - otherLabelBefore4;
			if (Mathf.Abs(delta4 - expected4) > 0.01f) fails.Add($"otherLabelAffiliate label expected={expected4:F2} actual={delta4:F2}");
			if (Mathf.Abs(otherLabelDelta4 - expectedMechanical4) > 0.001f) fails.Add($"otherLabelAffiliate transfer expected={expectedMechanical4:F2} actual={otherLabelDelta4:F2}");

			// 5. External publisher -- a pure leak. Nobody in-game is credited.
			var (delta5, gross5, royalty5) = Sell("mech_test_external", PublishingControlType.ExternalPublisher, null, null);
			float expectedMechanical5 = qty * rate;
			float expected5 = gross5 - royalty5 - expectedMechanical5;
			if (Mathf.Abs(delta5 - expected5) > 0.01f) fails.Add($"externalPublisher expected={expected5:F2} actual={delta5:F2}");

			// 6. A 45 with a free A-side and an externally-controlled B-side: two compositions, one of
			// them costs. Proves the B-side snapshot (bSideSongId etc.) actually gets charged.
			var (delta6, gross6, royalty6) = Sell("mech_test_bside", PublishingControlType.PublicDomain, null, null,
				bSideSongId: "mech_test_bside_song", bSideControl: PublishingControlType.ExternalPublisher);
			float expectedMechanical6 = qty * rate; // A-side free, B-side leaks
			float expected6 = gross6 - royalty6 - expectedMechanical6;
			if (Mathf.Abs(delta6 - expected6) > 0.01f) fails.Add($"bSideCharged expected={expected6:F2} actual={delta6:F2}");

			GD.Print($"MECHANICAL_ROYALTY_CHECK qty={qty} rate={rate} " +
				$"pd={delta1:F2}/{expected1:F2} self={delta2:F2}/{expected2:F2} writer={delta3:F2}/{expected3:F2}(writer+{writerDelta3:F2}) " +
				$"otherLabel={delta4:F2}/{expected4:F2}(xfer+{otherLabelDelta4:F2}) external={delta5:F2}/{expected5:F2} bSide={delta6:F2}/{expected6:F2}");

			if (fails.Count == 0) {
				GD.Print("MECHANICAL_ROYALTY_CHECK_PASS");
				GetTree().Quit(0);
			} else {
				GD.Print("MECHANICAL_ROYALTY_CHECK_FAIL " + string.Join(" | ", fails));
				GetTree().Quit(1);
			}
		} catch (Exception e) {
			GD.PushError("MECHANICAL_ROYALTY_CHECK_ERROR: " + e);
			GetTree().Quit(3);
		}
	}

	/// <summary>
	/// Loads a real save from disk and prints what the desk actually holds afterwards: the discography, and
	/// the town-stock readout the DISTRIBUTION screen draws from. A stock line whose title is still a bare
	/// record id ("player_2") is the symptom this exists to catch -- a record the dead-stock cull deleted out
	/// from under the references that point at it. Fails on any such line; otherwise diagnostic only.
	/// </summary>
	/// <summary><paramref name="runWeeks"/> &gt; 0 runs the loaded save forward before the readout, so the
	/// trunk's day loop can be measured on real placed stock: does a lot actually sell through, or does
	/// the decay curve strand it on the shelf forever?</summary>
	private void RunInspect(string slot, int runWeeks) {
		if (PlayerDesk.Instance == null) { GD.Print("SAVELOAD_INSPECT_ERROR reason=no-desk"); GetTree().Quit(3); return; }
		if (!SaveGameService.Load(slot, out string loadMsg)) {
			GD.Print($"SAVELOAD_INSPECT_FAIL slot={slot} reason=load:{loadMsg}");
			GetTree().Quit(1);
			return;
		}
		PlayerDesk desk = PlayerDesk.Instance;
		GD.Print($"SAVELOAD_INSPECT slot={slot} message=\"{loadMsg}\"");
		if (runWeeks > 0) {
			foreach (RecordRuntimeData record in desk.ReleasedRecords)
				GD.Print($"  BEFORE \"{record.baseRecord.title}\" units={record.totalUnitsSold}");
			foreach ((string cityName, string stopName, string title, int remaining) in desk.StopStock())
				GD.Print($"  BEFORE_STOCK {cityName} — {stopName} \"{title}\" remaining={remaining}");
			for (int w = 0; w < runWeeks && !TimeManager.Instance.IsGameOver; w++) AdvanceOneChartWeek();
			GD.Print($"  RAN weeks={runWeeks}");
		}
		int titles = 0;
		foreach (RecordRuntimeData record in desk.ReleasedRecords) {
			titles++;
			GD.Print($"  DISCOGRAPHY {record.baseRecord.recordId} \"{record.baseRecord.title}\" by {record.baseRecord.artistName}" +
				$" released={record.baseRecord.releaseDate} weeks={record.weeksSinceRelease} units={record.totalUnitsSold}");
		}

		// Early-game §4.3: the backer's agreement and whether its balances still agree with its ledger.
		if (desk.Backer is { } loan)
			GD.Print($"  BACKER {loan.Source} \"{loan.BackerName}\" principal={loan.Principal:F2} rate={loan.Rate:P1} signed={loan.Signed} firstDue={loan.FirstDue}" +
				$" owed={loan.Outstanding:F2} interestDue={loan.InterestDue:F2} arrears={loan.PrincipalArrears(TimeManager.Instance.CurrentDate):F2}" +
				$" missed={loan.Missed} standing={loan.Standing:F2} repaid={loan.Repaid} ledger={loan.Ledger.Count} ledgerAgrees={loan.LedgerAgrees()}");
		else if (desk.PendingBackerOffer is { } offer)
			GD.Print($"  BACKER_OFFER expires={offer.Expires} terms={string.Join(";", offer.Terms.Select(t => $"{t.Principal:F0}@{t.Rate:P0}"))}");

		// Early-game §5: master deals, their balances, and whether each ledger still agrees.
		foreach (var d in desk.MasterDeals)
			GD.Print($"  MASTER_DEAL {d.Id} {d.Terms.Kind} \"{d.Title}\" to {d.BuyerName} status={d.Status} advance={d.Terms.Advance:F2} rate={d.Terms.RoyaltyRate:P1}" +
				$" units={d.Units} earned={d.Earned:F2} recouped={d.Recouped:F2} paid={d.Paid:F2} actPaid={d.ActPaid:F2} owedNow={d.OwedNow:F2}" +
				$" nextStatement={d.NextStatementDay} expires={d.ExpiresDay} ledger={d.Ledger.Count} ledgerAgrees={d.LedgerAgrees()}");
		foreach (var o in desk.MasterOffers)
			GD.Print($"  MASTER_OFFER {o.BuyerName} on \"{o.Title}\" via {o.Route} expires={o.ExpiresDay} terms={string.Join(";", o.Terms.Select(t => $"{t.Kind}:{t.Advance:F0}"))}");

		// Early-game §7.2: song placements, their balances, and whether each ledger still agrees.
		foreach (var p in desk.Placements)
			GD.Print($"  SONG_PLACEMENT {p.Id} \"{p.Title}\" with {p.BuyerName} status={p.Status} advance={p.Advance:F2} act={p.ArtistName} record={p.RecordId}" +
				$" units={p.Units} earned={p.Earned:F2} recouped={p.Recouped:F2} paid={p.Paid:F2} owedNow={p.OwedNow:F2} hold={p.HoldUntilDay}" +
				$" nextStatement={p.NextStatementDay} ledger={p.Ledger.Count} ledgerAgrees={p.LedgerAgrees()}");
		foreach (var o in desk.PlacementOffers)
			GD.Print($"  SONG_OFFER {o.BuyerName} on \"{o.Title}\" via {o.Route} expires={o.ExpiresDay} advance={o.Advance:F0} cover={o.Cover}");
		// Early-game: the publishing books (radio performances, statements, the writer's half of the mechanical).
		{
			var pub = desk.Publishing;
			var due = pub.Lines.Where(l => l.Kind == PublishingLineKind.PerformanceLogged && !l.Settled).GroupBy(l => l.PayOnDay).OrderBy(g => g.Key)
				.Select(g => $"{g.Key}:{g.Sum(l => l.Amount):F2}+{g.Sum(l => l.WriterAmount):F2}w");
			GD.Print($"  PUBLISHING plays={pub.Performances} earned={pub.PerformanceEarned:F2} paid={pub.PerformancePaid:F2} writersPerf={pub.WriterPerformancePaid:F2}" +
				$" writersMech={pub.WriterMechanicalPaid:F2} owed={pub.PerformanceOwed:F2} due=[{string.Join(" ", due)}] lines={pub.Lines.Count} ledgerAgrees={pub.LedgerAgrees()}");
		}

		int unresolved = 0;
		foreach ((string cityName, string stopName, string title, int remaining) in desk.StopStock()) {
			bool dangling = System.Text.RegularExpressions.Regex.IsMatch(title, @"^player_\d+$");
			if (dangling) unresolved++;
			GD.Print($"  STOCK {cityName} — {stopName} \"{title}\" remaining={remaining} dangling={dangling}");
		}
		// Retail placement readout: for each released title, what every named account in the player's
		// current city would actually take, and how likely it is to take it at all. This is the check
		// for the "every shop takes exactly 2" report -- if the spread here is a single number, the
		// order model is reading nothing but the relationship.
		foreach (RecordRuntimeData record in desk.ReleasedRecords) {
			string recordId = record.baseRecord.recordId;
			foreach (PlayerDesk.PlayerStop stop in desk.StopsInCity(desk.CurrentCityId)) {
				if (stop.Kind == PlayerDesk.StopKind.Station || stop.Kind == PlayerDesk.StopKind.OneStop) continue;
				// Sample the order a few times: it carries a per-visit jitter on top of the fixed terms.
				int lo = int.MaxValue, hi = 0;
				for (int i = 0; i < 24; i++) {
					int take = desk.SuggestedPlacement(stop, recordId);
					lo = Math.Min(lo, take); hi = Math.Max(hi, take);
				}
				GD.Print($"  PLACEMENT \"{record.baseRecord.title}\" {stop.Kind} {stop.DisplayName}" +
					$" rel={stop.Relationship:F2} nerve={stop.BuyerNerve:F2} lean={stop.AudienceLean:F2}" +
					$" access={desk.DebugRetailAccess(stop, recordId):F2} accept={desk.DebugAcceptChance(stop, recordId):P0}" +
					$" take={lo}-{hi}");
			}
		}

		GD.Print(unresolved == 0
			? $"SAVELOAD_INSPECT_PASS slot={slot} discography={titles} danglingStockRefs=0"
			: $"SAVELOAD_INSPECT_FAIL slot={slot} discography={titles} danglingStockRefs={unresolved}");
		GetTree().Quit(unresolved == 0 ? 0 : 1);
	}

	private static void AdvanceOneChartWeek() {
		int start = ChartManager.Instance.GetCurrentChartWeek();
		while (ChartManager.Instance.GetCurrentChartWeek() == start && !TimeManager.Instance.IsGameOver)
			TimeManager.Instance.DebugAdvanceWeek();
	}
}
