using System;
using System.Linq;
using Godot;

public static class SimulationArgumentsChecks {
    public static void Run() {
        int checks = 0;
        void Check(bool condition, string message) {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }
        var ordinary = SimulationArguments.Resolve(Array.Empty<string>(), true);
        static string Key(string arg) => arg.Split('=')[0];
        Check(ordinary.Length == 423 && ordinary.Select(Key).Distinct().Count() == ordinary.Length,
            $"Complete ordinary-game profile, one value per key ({ordinary.Length} switches, {ordinary.Select(Key).Distinct().Count()} keys)");
        var stature = SimulationArguments.Resolve(new[] { SimulationArguments.StatureFanbaseSwitch }, false)
            .Where(arg => arg != SimulationArguments.StatureFanbaseSwitch).ToArray();
        var touring = new[] { "--musician-work", "--rehearsal-room", "--real-tours", "--live-fans", "--support-slots",
            "--work-the-tour", "--hard-road", "--shows-in-town", "--late-sixties",
            "--ai-live-growth", "--ai-line-up-tightness", "--writer-growth", "--ai-touring" };
        Check(touring.All(flag => ordinary.Contains(flag) && !stature.Contains(flag)),
            "Touring and live-growth flags belong to the current profile, not the archive");
        Check(stature.Length == 317 && stature.Contains("--post-peak-demand-decay=0.8") &&
            !stature.Contains("--fame-claims") && !stature.Contains("--weekly-chart-recognition") && !stature.Contains("--act-history"),
            "Archived stature-fanbase controls retain their original settings");
        Check(ordinary.Contains("--post-peak-demand-decay=0.72") && ordinary.Contains("--named-appeal-act-share=0.45") &&
            ordinary.Contains("--cell-currency-shift=1.5") && ordinary.Contains("--weekly-chart-recognition") &&
            ordinary.Contains("--group-writer-roll") && ordinary.Contains("--act-history") && ordinary.Contains("--lp-act-genre") &&
            !ordinary.Contains("--voice-change") && !ordinary.Any(arg => arg.StartsWith("--promotion30", StringComparison.Ordinal)),
            "Adopted act development and p55 settings");
        foreach (string own in new[] { "--personal-search-clocks", "--unsigned-acts-quit", "--weekly-contract-ends", "--seasonal-formation",
            "--seasonal-signing", "--label-own-calendars", "--varied-single-gap", "--period-type-mix-later-acts" })
            Check(ordinary.Contains(own) && !stature.Contains(own) &&
                !SimulationArguments.Resolve(new[] { "--no-" + own[2..] }, true).Contains(own), $"{own}: on by default, off on request, not in archived profiles");
        Check(ordinary.Contains("--causal-media-atmosphere") && ordinary.Contains("--professional-writing-market") &&
            ordinary.Contains("--lp-assembly-gate-uncredited") && ordinary.Contains("--media-demand-press") &&
            ordinary.Contains("--response-auditions=response") && !ordinary.Contains("--dj-word-of-mouth") &&
            !ordinary.Contains("--fit-for-aware-buyers") && !ordinary.Contains("--media-demand-controversy"),
            "media-atmosphere-v3 branch set");
        Check(ordinary.Contains("--local-promotion=3") && ordinary.Contains("--local-promotion-midtier=off") && ordinary.Contains("--opening-group-fandom") && ordinary.Contains("--organic-sales-clock") && ordinary.Contains("--advance-orders-sell-through") &&
            ordinary.Contains("--continuous-band-life") && ordinary.Contains("--weekly-life-exits") &&
            ordinary.Contains("--band-life-royalty-lag=26") && ordinary.Contains("--sustained-hit-solvent=0.5") &&
            ordinary.Contains("--writer-song-stock") && ordinary.Contains("--period-artist-type-mix") &&
            ordinary.Contains("--period-family-type-mix") && ordinary.Contains("--renewal-declining-fix") && ordinary.Contains("--drop-guard-inflight") &&
            ordinary.Contains("--singles-ration-exponent=1.0") && ordinary.Contains("--chart-faller-report-depth=60") &&
            ordinary.Contains("--act-lp-audience-net-credit") && ordinary.Contains("--census-population") &&
            ordinary.Contains("--opening-star-tier-share=0.37") && !ordinary.Any(a => a.StartsWith("--stature-calibration")) &&
            !ordinary.Contains("--calibration") && !ordinary.Contains("--small-label-finance"),
            "stature-fanbase-v1 candidate set, no telemetry");
        var previous = SimulationArguments.Resolve(new[] { SimulationArguments.PreviousSwitch }, false)
            .Except(new[] { SimulationArguments.PreviousSwitch }).ToArray();
        Check(ordinary.Contains("--chart-exposure-plateau-rank=30") &&
            !ordinary.Any(arg => arg.StartsWith("--bound-anonymous-buyers", StringComparison.Ordinal)) &&
            previous.Contains("--chart-exposure-plateau-rank=20") &&
            !SimulationArguments.Resolve(new[] { "--chart-exposure-plateau-rank=20" }, true)
                .Contains("--chart-exposure-plateau-rank=30"), "Retail plateau and explicit controls");
        Check(previous.Length == 58 && !previous.Contains("--causal-media-atmosphere") &&
            previous.Contains("--lp-demand-scale=0.98") && previous.Contains("--slate-work-budget=0.67"),
            "Previous switch reproduces lp-retail-v2");
        var media = SimulationArguments.Resolve(new[] { SimulationArguments.MediaAtmosphereSwitch }, false)
            .Except(new[] { SimulationArguments.MediaAtmosphereSwitch }).ToArray();
        Check(media.Length == 216 && media.Take(58).SequenceEqual(previous) && media.Contains("--causal-media-atmosphere") &&
            !media.Contains("--local-promotion=3"), "media-atmosphere-v3 switch reproduces the old default");
        Check(ordinary.Contains("--lp-demand-scale=2.65") && ordinary.Contains("--rack-shopper-scale=0.030") &&
            ordinary.Contains("--budget-shopper-scale=0.13") && !ordinary.Contains("--lp-demand-scale=0.98"),
            "Adopted candidate LP calibration");
        Check(SimulationArguments.Resolve(Array.Empty<string>(), false).Length == 0, "Historical headless audits stay explicit");
        var forced = SimulationArguments.Resolve(new[] { SimulationArguments.DefaultSwitch }, false);
        Check(forced.Except(new[] { SimulationArguments.DefaultSwitch }).SequenceEqual(ordinary), "Headless default reproduces ordinary game");
        var explicitArgs = new[] { "--seed=1001", "--lp-demand-scale=0.96" };
        var overridden = SimulationArguments.Resolve(explicitArgs, true);
        Check(overridden.Count(a => a.StartsWith("--lp-demand-scale=")) == 1 && overridden.Contains(explicitArgs[1]) &&
            overridden.Contains(explicitArgs[0]), "Explicit parameters override profile values");
        var negated = SimulationArguments.Resolve(new[] { "--no-regional-radio-build-clock" }, true);
        Check(ordinary.Contains("--regional-radio-build-clock") && !negated.Contains("--regional-radio-build-clock") &&
            negated.Contains("--no-regional-radio-build-clock") && negated.Length == ordinary.Length,
            "An explicit --no-X switches off the profile's --X");
        Check(SimulationArguments.Resolve(new[] { SimulationArguments.LegacySwitch }.Concat(explicitArgs), true)
            .SequenceEqual(new[] { SimulationArguments.LegacySwitch }.Concat(explicitArgs)), "Legacy comparison bypasses profile");
        bool rejected = false;
        try { SimulationArguments.Resolve(new[] { SimulationArguments.DefaultSwitch, SimulationArguments.LegacySwitch }, true); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Conflicting profiles rejected");
        rejected = false;
        try { SimulationArguments.Resolve(new[] { SimulationArguments.DefaultSwitch, SimulationArguments.PreviousSwitch }, true); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Default and previous profiles rejected together");
        rejected = false;
        try { SimulationArguments.Resolve(new[] { SimulationArguments.DefaultSwitch, SimulationArguments.MediaAtmosphereSwitch }, true); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Default and media-atmosphere-v3 profiles rejected together");
        rejected = false;
        try { SimulationArguments.Resolve(new[] { SimulationArguments.DefaultSwitch, SimulationArguments.StatureFanbaseSwitch }, true); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Default and archived stature-fanbase profiles rejected together");
        if (OS.GetCmdlineUserArgs().Contains(SimulationArguments.DefaultSwitch)) {
            Check(ActPatience.Personal && ActPatience.Quits && ActPatience.WeeklyContractEnds && FormationSeason.Enabled && SigningSeason.Enabled &&
                LabelCalendar.Enabled && LabelCalendar.VariedSingleGap && PeriodArtistTypeMix.LaterActsEnabled, "Act and label calendars are live by default");
            Check(FameClaims.Transfer && CellExposure.Enabled && ArtistRecognition.WeeklyChartCredit &&
                GroupWriterRealism.CraftEnabled && GroupWriterRealism.RollEnabled && ActHistory.Enabled &&
                ActCollaborators.Enabled && ActExpectations.Enabled && ActCareerArcs.Enabled && ActPersona.Enabled &&
                ActGenreAnchor.Enabled && ActGenreAnchor.OrderProjects && LpActGenre.Enabled,
                "Act development dependencies active before world startup");
            Check(Math.Abs(LpDemandCalibration.Scale - 2.65) < 1e-9, "Default demand configured before world startup");
            Check(RackJobberChannel.Enabled && Math.Abs(RackJobberChannel.ShopperScale - .030) < 1e-8 &&
                RackJobberChannel.Turnover == 45, "Default rack capacity and shoppers active");
            Check(BudgetLpChannel.Enabled && Math.Abs(BudgetLpChannel.ShopperScale - .13) < 1e-8 && RecordClubChannel.Enabled,
                "Default budget and club channels active");
            Check(LpChannelExperiment.MixedAssortment && LpChannelExperiment.BuyerAccess && LpChannelExperiment.ChoiceShare == 1,
                "Default channel routing active");
            Check(LabelReleaseProgramme.ProjectJudgementEnabled && LabelReleaseProgramme.Enabled &&
                Math.Abs(LpCapacityScreen.PurchaseShare - .48) < 1e-7 && LpCapacityScreen.ProgrammeScale == 2,
                "Complete release and LP capacity baseline active");
            Check(RetailPurchaseEnvelope.Enabled && SaveGameService.WritingVersion >= 36 &&
                Math.Abs((WorldStateService.Capture().LpDemandScale ?? 0) - 2.65) < 1e-9 && WorldStateService.Capture().RetailPurchasePolicy == 1,
                "Default purchase policy captured in saves");
            Check(MediaAtmosphere.Causal && ResponseAuditionProbe.Enabled && !ResponseAuditionProbe.DjTips && ResponseAuditionProbe.Writer == null,
                "Branch systems active; audition log needs a run name");
        }
        try {
            var memory = ordinary.Append(LabelReleaseProgramme.DevelopmentSwitch).Append(LabelReleaseProgramme.MemorySwitch);
            (bool idle, bool penalty, bool retention) Rights(params string[] flags) {
                LabelReleaseProgramme.Configure(memory.Concat(flags));
                return (LabelReleaseProgramme.RightsIdle, LabelReleaseProgramme.RightsPenalty, LabelReleaseProgramme.RightsRetention);
            }
            Check(Rights("--development-rights-masters") == (true, false, false) && LabelReleaseProgramme.RightsMastersOnly,
                "Finished masters get idle priority without booking adjustments");
            Check(Rights("--development-rights") == (true, true, true) && !LabelReleaseProgramme.RightsMastersOnly, "Legacy rights experiment");
            Check(Rights("--development-rights-idle") == (true, false, false) && !LabelReleaseProgramme.RightsMastersOnly &&
                !LabelReleaseProgramme.LinkAdvance && !LabelReleaseProgramme.HearAdvance &&
                !LabelReleaseProgramme.SecondPass && !LabelReleaseProgramme.CoolHits, "Isolated idle work priority");
            Check(Rights("--development-rights-penalty") == (false, true, false), "Isolated booking penalty");
            Check(Rights("--development-rights-retention") == (false, false, true), "Isolated retention reduction");
            Check(Rights() == (false, false, false), "Memory alone resets all rights options");
        } finally { LabelReleaseProgramme.Configure(SimulationArguments.Get()); }
        // --disable-X turns off the profile's --enable-X; both written out is still the owner's error to raise.
        string[] offRoom = SimulationArguments.Resolve(new[] { SimulationArguments.DefaultSwitch, "--disable-scene-room-prewarm" }, false);
        Check(!offRoom.Contains("--enable-scene-room-prewarm") && offRoom.Contains("--enable-scene-rooms"), "an explicit disable replaces the profile's enable");
        GD.Print($"SIMULATION_ARGUMENTS_CHECKS_OK {checks} profile={SimulationArguments.ProfileName} saveVersion={SaveGameService.WritingVersion}");
    }
}
