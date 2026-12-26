using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public enum ProgrammeMaterialState { Pending, Ready, Consumed, Failed, Cancelled, Declined }
public sealed class ProgrammeMaterialSearch {
    public string SongId, SupplierId, ReferenceMasterId, Reason;
    public bool Professional;
    public int StartedWeek, DeliveryWeek, HoldUntilWeek;
    public float PaidFee, ProposalRead, BaselineRead, ExpectedBenefit;
    public ProgrammeMaterialState State;
}

// Ephemeral, opt-in audit data. It never participates in a decision or save.
public sealed class MaterialFunnelAudit {
    public ReleaseSlateItem Item;
    public SimulatedArtist Artist;
    public string Genre;
    public int Week, Pool, Draws, Unique, Accessible, Owned, FitRefused, PositiveProfessional, PositiveCover;
    public int Future, Held, Placement, License;
    public float Baseline, BestProfessionalNet = float.NegativeInfinity, BestCoverNet = float.NegativeInfinity;
    public string Selected, StartBlock, SelectedSongId, BlockingSlots;
    public bool Started;
}

public partial class CompetitorManager {
    // Experimental, opt-in: keep the same bounded draw but sample from the entries
    // that pass the existing label-level access check. No rights rule is relaxed.
    private static readonly bool AccessibleProfessionalSampling = SimulationArguments.Get().Contains("--material-accessible-sampling");
    private static readonly bool[] BothBool = { true, false };
    public event Action<ReleaseSlateItem, int> OnProgrammeMaterialSearch;
    public event Action<MaterialFunnelAudit> OnMaterialFunnelAudit;
    internal bool HasMaterialSearchState => LabelReleaseProgramme.MaterialSearchEnabled ||
        ProgrammeState?.Items.Any(i => i.MaterialSearch != null) == true;

    private void MaterialReview(ReleaseSlateItem item, int week, ProgrammeMaterialState state, string reason) {
        item.MaterialSearch.State = state; item.MaterialSearch.Reason = reason;
        OnProgrammeMaterialSearch?.Invoke(item, week);
    }

    private static bool ProgrammeRightsAllow(SongComposition song, AILabel label, int year, int week) =>
        song != null && song.originYear <= year &&
        (!song.rights.exclusiveHold || song.rights.exclusiveHoldUntilWeek < week || song.rights.controllerLabelId == label.labelId);

    internal static bool CanObtainProgrammeSong(SongComposition song, AILabel label, bool professional, int year, int week) =>
        ProgrammeRightsAllow(song, label, year, week) && (professional
            ? RockHitOfficePlacement.CanPlace(song, label) && ProfessionalWritingMarket.CanLicense(song, label)
            : song.isPublicDomain || song.rights.compulsoryMechanicalAvailable);

    private static IReadOnlyList<SongComposition> AccessibleSongs(IReadOnlyList<SongComposition> pool, Genre genre, AILabel label, int year, int week) {
        using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammePoolFilter);
        SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.ProgrammePoolEntries, pool.Count);
        var screen = new ProfessionalWritingMarket.LicenseScreen(label);
        List<SongComposition> result = null;
        foreach (var song in ProfessionalWritingMarket.PitchCandidates(pool, genre, label)) {
            if (ProgrammeRightsAllow(song, label, year, week) && RockHitOfficePlacement.CanPlace(song, label) && screen.Allows(song))
                (result ??= new List<SongComposition>()).Add(song);
        }
        SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.ProgrammePoolAccessible, result?.Count ?? 0);
        return result == null ? Array.Empty<SongComposition>() : result;
    }

    private static string MaterialSupplier(SongComposition song) => song.credits
        .FirstOrDefault(c => c.writerType == WriterEntityType.ProfessionalSongwriter && !string.IsNullOrEmpty(c.writerId))?.writerId
        ?? song.rights.publisherId ?? song.songId;

    // Only a professional supplier can block unrelated labels. Preserve the audit's reason priority.
    private string MaterialCapacityBlock(AILabel label, SimulatedArtist artist, bool professional, string supplier) {
        var artistItems = ProgrammeState.ItemsForArtist(artist.artistId);
        for (int i = 0; i < artistItems.Count; i++)
            if (artistItems[i].MaterialSearch?.State == ProgrammeMaterialState.Pending) return "artist-capacity";
        var labelItems = ProgrammeState.ItemsForLabel(label.labelId);
        int pending = 0;
        for (int i = 0; i < labelItems.Count; i++)
            if (labelItems[i].MaterialSearch?.State == ProgrammeMaterialState.Pending && ++pending >= 2) return "label-capacity";
        if (professional && ProgrammeState.SupplierPending(supplier)) return "supplier-capacity";
        return null;
    }

    // Called only after a failed start, for the observer. This mirrors the guards
    // without changing the decision or making a second licensing attempt.
    private string AuditMaterialStartBlock(ReleaseSlateItem item, AILabel label, SimulatedArtist artist, SongComposition song, bool professional, GameDate date, int week) {
        if (!CanObtainProgrammeSong(song, label, professional, date.year, week)) return "access";
        int delay = professional ? (MaterialPreparationService.CommissionDeliveryDays + 6) / 7 : (MaterialPreparationService.CoverLearnDays(artist) + 6) / 7;
        float fee = professional ? (ProfessionalWritingMarket.Enabled ? ProfessionalWritingMarket.LicenseFee(song, label, artist) : MaterialPreparationService.CommissionFee) : 0;
        if (week + delay > item.ReadyWeek) return "timing";
        if (label.cashReserves - EconomicLabelLifecycle.CommitmentReserve(label, false) < fee && !ZeroFeeMaterialGate.Clears(label, fee) && !MidTierHitActPackage.ClearsZeroFee(label, artist, fee)) return "cash";
        return MaterialCapacityBlock(label, artist, professional, professional ? MaterialSupplier(song) : null) ?? "other-or-artist-license";
    }

    // Expected recorded quality of this act cutting this song at this label (ExpectedRecording's scale); -1 when refused.
    internal static float ProgrammeMaterialExpectation(AILabel label, SimulatedArtist artist, SongComposition song, bool professional, int year, out float selection) {
        var candidate = new ShadowCandidate { Source = professional ? SongMaterialSource.ExternalProfessional : SongMaterialSource.CoverStandard,
            Craft = song.compositionQuality, Hook = song.commercialHook, Lyric = song.lyricQuality, Originality = song.originality };
        selection = 1;
        if (PolarSongBehavior.UsePolarFitSelection) {
            var fit = PolarSongBehavior.Fit(song, artist, GenreCatalog.MapLegacy(artist.primaryGenre, year), year, label: label);
            if (PolarSongBehavior.Refuses(fit, artist, emptySongbook: false)) return -1;
            candidate.Capability = fit.Capability; candidate.Identity = fit.Identity; candidate.Moment = fit.Moment;
            selection = PolarSongBehavior.SelectionScore(fit);
        }
        selection *= ActCollaborators.Preference(artist, song) * ActPersona.Preference(artist.projectSound, song.demoTaxonomy, candidate.Source, song.commercialHook);
        return AiRepertoireService.ExpectedRecording(candidate, artist, label, out _, out _, out _);
    }

    // What the existing session policy is expected to record without a search, on the same scale as an offer read: the
    // act's own song and the same sampled pools, weighted as ChooseMaterial weights sources (source mix x polar selection).
    // The act's raw talent (qualityEstimate) omits the label's production and studio terms, so every offer beat it.
    internal static float DefaultSessionExpectation(AILabel label, SimulatedArtist artist, Genre genre, int year,
        List<(SongComposition Song, bool Professional)> sample) {
        var own = AiRepertoireService.MeanOwnOriginal(label, artist, year, out var ownFit);
        float ownExpected = AiRepertoireService.ExpectedRecording(own, artist, label, out _, out _, out _);
        float ownWeight = SongMaterialSelectionService.SourceMix(SongMaterialSource.ArtistWritten, genre, year, artist.primaryGenre) *
            (ownFit.HasValue ? PolarSongBehavior.SelectionScore(ownFit.Value) : 1);
        double sum = ownWeight * ownExpected, total = ownWeight;
        int n = sample.Count;
        Span<float> expectedBuf = n <= 32 ? stackalloc float[n] : new float[n];
        Span<float> selectionBuf = n <= 32 ? stackalloc float[n] : new float[n];
        foreach (bool professional in BothBool) {
            int usableCount = 0;
            for (int i = 0; i < n; i++) {
                var s = sample[i];
                if (s.Professional != professional) continue;
                float expected = ProgrammeMaterialExpectation(label, artist, s.Song, professional, year, out float selection);
                if (expected < 0) continue;
                expectedBuf[usableCount] = expected;
                selectionBuf[usableCount] = selection;
                usableCount++;
            }
            if (usableCount == 0) continue;
            float mix = SongMaterialSelectionService.SourceMix(professional ? SongMaterialSource.ExternalProfessional : SongMaterialSource.CoverStandard,
                genre, year, artist.primaryGenre) / usableCount;
            for (int i = 0; i < usableCount; i++) {
                sum += mix * selectionBuf[i] * expectedBuf[i];
                total += mix * selectionBuf[i];
            }
        }
        return total > 0 ? (float)(sum / total) : ownExpected;
    }

    private float ProgrammeMaterialRead(AILabel label, SimulatedArtist artist, SongComposition song, bool professional, int year, bool heard) =>
        ProgrammeMaterialRead(label, artist, song, professional, year, heard, out _);

    private float ProgrammeMaterialRead(AILabel label, SimulatedArtist artist, SongComposition song, bool professional, int year, bool heard, out float band) {
        band = Mathf.Lerp(.20f, .08f, Math.Clamp(label.scoutingAbility, 0, 1)) * (heard ? 1 : 1.5f);
        float expectation = ProgrammeMaterialExpectation(label, artist, song, professional, year, out _);
        if (expectation < 0) return -1;
        // Stable label/act/song evidence, independent of slot and reread count. No free averaging by waiting.
        double error = ProgrammeRoll(label, artist, "material-read|" + song.songId + (heard ? "|heard" : "|offer"), 0, 20);
        return Math.Clamp(expectation + ((float)error * 2 - 1) * band, 0, 1);
    }

    internal bool TryStartProgrammeMaterial(ReleaseSlateItem item, AILabel label, SimulatedArtist artist,
        SongComposition song, bool professional, GameDate date, int week, float baseline, float benefit) {
        if (!LabelReleaseProgramme.MaterialSearchEnabled || item == null || item.MaterialSearch != null || item.PreparedRecord != null ||
            item.Format != ReleaseFormat.Single || !LabelReleaseProgramme.IsOpen(item) || label?.IsActive != true || label.isPlayerOwned ||
            artist?.labelId != label.labelId || artist.contractSequence != item.ContractSequence ||
            !GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist) ||
            !CanObtainProgrammeSong(song, label, professional, date.year, week)) return false;
        int delay = professional ? (MaterialPreparationService.CommissionDeliveryDays + 6) / 7 : (MaterialPreparationService.CoverLearnDays(artist) + 6) / 7;
        float fee = professional ? (ProfessionalWritingMarket.Enabled ? ProfessionalWritingMarket.LicenseFee(song, label, artist) : MaterialPreparationService.CommissionFee) : 0;
        if (!float.IsFinite(baseline) || baseline < 0 || baseline > 1 || !float.IsFinite(benefit) || benefit <= fee || week + delay > item.ReadyWeek ||
            label.cashReserves - EconomicLabelLifecycle.CommitmentReserve(label, false) < fee && !ZeroFeeMaterialGate.Clears(label, fee) && !MidTierHitActPackage.ClearsZeroFee(label, artist, fee)) return false;
        string supplier = professional ? MaterialSupplier(song) : null;
        if (MaterialCapacityBlock(label, artist, professional, supplier) != null) return false;
        if (professional && !ProfessionalWritingMarket.TryLicense(song, label, artist, out _)) return false;
        item.MaterialSearch = new ProgrammeMaterialSearch { SongId = song.songId, SupplierId = supplier, Professional = professional,
            StartedWeek = week, DeliveryWeek = week + delay, HoldUntilWeek = item.IntendedWeek + LabelReleaseProgramme.Horizon,
            PaidFee = fee, BaselineRead = baseline, ExpectedBenefit = benefit,
            ProposalRead = ProgrammeMaterialRead(label, artist, song, professional, date.year, false),
            ReferenceMasterId = professional ? null : PolarSongBehavior.Reference(song, date.year)?.masterId ?? "demo:" + song.songId };
        if (professional) ProgrammeState.SupplierAssigned(item);
        // Supply expense is paid once now, not capitalized, refunded, or silently added to a later session bill.
        if (fee > 0 && (!professional || !ProfessionalWritingMarket.Enabled)) RecordExpense(label, fee, LabelCashKind.OtherOperating);
        MaterialReview(item, week, ProgrammeMaterialState.Pending, professional ? "professional-supply-ordered" : "cover-rehearsal-started");
        return true;
    }

    internal void AdvanceProgrammeMaterial(ReleaseSlateItem item, AILabel label, SimulatedArtist artist, GameDate date, int week) {
        var search = item.MaterialSearch;
        if (search == null || search.State is not (ProgrammeMaterialState.Pending or ProgrammeMaterialState.Ready)) return;
        if (!LabelReleaseProgramme.IsOpen(item) || label?.IsActive != true || label.isPlayerOwned ||
            artist?.labelId != item.LabelId || artist.contractSequence != item.ContractSequence ||
            !GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist)) {
            MaterialReview(item, week, ProgrammeMaterialState.Cancelled, "slate-or-contract-ended"); return;
        }
        if (week > search.HoldUntilWeek) { MaterialReview(item, week, ProgrammeMaterialState.Failed, "material-window-expired"); return; }
        var song = CompositionCatalogService.GetSong(search.SongId);
        if (!CanObtainProgrammeSong(song, label, search.Professional, date.year, week)) {
            MaterialReview(item, week, ProgrammeMaterialState.Failed, "material-rights-unavailable"); return;
        }
        if (search.State == ProgrammeMaterialState.Pending && week >= search.DeliveryWeek) {
            bool useful = ProgrammeMaterialRead(label, artist, song, search.Professional, date.year, true) > search.BaselineRead;
            MaterialReview(item, week, useful ? ProgrammeMaterialState.Ready : ProgrammeMaterialState.Failed,
                useful ? "material-delivered-and-heard" : "delivered-material-disappoints");
        }
    }

    private void ReviewProgrammeMaterialSearches(AILabel label, GameDate date) {
        if (!LabelReleaseProgramme.MaterialSearchEnabled) return;
        foreach (var item in ProgrammeState.ItemsForLabel(label.labelId).Where(i => i.Format == ReleaseFormat.Single &&
            LabelReleaseProgramme.IsOpen(i) && i.PreparedRecord == null).OrderBy(i => i.IntendedWeek).ThenBy(i => i.Id, StringComparer.Ordinal)) {
            // A reminder has already bought work for this intention. Do not start a competing search while it is pending.
            if (ProfessionalWritingMarket.AwaitingReminderCommission(item)) continue;
            var artist = label.roster.FirstOrDefault(a => a.artistId == item.ArtistId);
            if (OrderedGenres && artist != null && artist.contractSequence == item.ContractSequence &&
                GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist))
                artist = artist.ProjectView(PlanGenre(label, artist, date.year, item));
            AdvanceProgrammeMaterial(item, label, artist, date, pipelineWeek);
            if (item.MaterialSearch != null || artist == null || artist.contractSequence != item.ContractSequence ||
                !GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist) || item.ReadyWeek <= pipelineWeek) continue;
            if (ProfessionalWritingMarket.PlanRemindersEnabled) item.WritingReminderMaterialReviewed = true;
            var decision = BuildDecisionContext(label, artist, date.year, date.month);
            float exposureValue = Math.Max(0, SinglePriorNetAtBookedPrice(decision)) + decision.singleProductionCost;
            Genre genre = GenreCatalog.MapLegacy(artist.primaryGenre, date.year);
            var audit = OnMaterialFunnelAudit == null ? null : new MaterialFunnelAudit { Item = item, Artist = artist, Genre = genre.ToString(), Week = pipelineWeek };
            var sample = new List<(SongComposition Song, bool Professional)>();
            if (ProfessionalWritingMarket.OwnedDelivery(label, artist) is SongComposition delivery) { sample.Add((delivery, true)); if (audit != null) audit.Owned = 1; }
            foreach (bool professional in BothBool) {
                // --programme-search-follows-mix: a label hunts an outside professional song for this slot only as often as
                // its genre's 1960s mix uses one (professional share / the 30% central share, capped at 1).
                if (professional && ProfessionalSongBalance.ProgrammeSearchFollowsMix &&
                    ProgrammeRoll(label, artist, item.Id + "|pro-search-gate", item.ProposedWeek, 90) >=
                    Math.Min(1f, SongMaterialSelectionService.GetSourceMixShares(genre, date.year, artist.primaryGenre).Pro / 0.30f)) continue;
                var pool = professional ? CompositionCatalogService.GetProfessionalForAct(genre) : CompositionCatalogService.GetStandardsForGenre(genre);
                if (professional && AccessibleProfessionalSampling)
                    pool = AccessibleSongs(pool, genre, label, date.year, pipelineWeek);
                if (professional) pool = ProfessionalSongBalance.OwnGenreFirst(pool, genre);
                if (professional && audit != null) audit.Pool = pool.Count;
                if (pool.Count == 0) continue;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                // A fixed bounded sample, keyed to the original intention. A declined offer is never redrawn next week.
                for (int n = 0; n < 4; n++) {
                    var song = pool[Math.Min(pool.Count - 1, (int)(ProgrammeRoll(label, artist, item.Id + "|material-offer", item.ProposedWeek, (uint)(30 + n + (professional ? 0 : 4))) * pool.Count))];
                    bool unique = seen.Add(song.songId);
                    if (professional && audit != null) {
                        audit.Draws++;
                        if (unique) {
                            audit.Unique++;
                            if (song.originYear > date.year) audit.Future++;
                            else if (song.rights.exclusiveHold && song.rights.exclusiveHoldUntilWeek >= pipelineWeek && song.rights.controllerLabelId != label.labelId) audit.Held++;
                            else if (!RockHitOfficePlacement.CanPlace(song, label)) audit.Placement++;
                            else if (!ProfessionalWritingMarket.CanLicense(song, label)) audit.License++;
                            else audit.Accessible++;
                        }
                    }
                    if (unique && CanObtainProgrammeSong(song, label, professional, date.year, pipelineWeek)) sample.Add((song, professional));
                }
            }
            // Both baselines consult the act's own book first. Only the legacy one also
            // needs a weighted session estimate over all the sampled offers.
            float baseline = LabelReleaseProgramme.ProjectJudgementEnabled
                ? Math.Max(RoutineProjectRead(label, artist, date.year, out _), AiRepertoireService.Judge(label, artist, date.year, pipelineWeek).BestPerceived)
                : DefaultSessionExpectation(label, artist, genre, date.year, sample);
            var proposals = new List<(SongComposition Song, bool Professional, float Benefit, float Net)>(sample.Count);
            // Score the fixed sample against one act and market. End the scope before buying any work.
            using (sample.Count > 1 && PolarSongBehavior.UsePolarFitSelection ? PolarSongBehavior.EvaluateMaterial() : null)
            foreach (var (song, professional) in sample) {
                float read = ProgrammeMaterialRead(label, artist, song, professional, date.year, false);
                float benefit = Math.Max(0, read - baseline) * exposureValue;
                float fee = professional ? (ProfessionalWritingMarket.Enabled ? ProfessionalWritingMarket.LicenseFee(song, label, artist) : MaterialPreparationService.CommissionFee) : 0;
                proposals.Add((song, professional, benefit, benefit - fee));
                if (audit != null) {
                    if (professional) { if (read < 0) audit.FitRefused++; audit.BestProfessionalNet = Math.Max(audit.BestProfessionalNet, benefit - fee); if (benefit > fee) audit.PositiveProfessional++; }
                    else { audit.BestCoverNet = Math.Max(audit.BestCoverNet, benefit - fee); if (benefit > fee) audit.PositiveCover++; }
                }
            }
            var best = proposals.OrderByDescending(p => p.Net * ActCollaborators.Preference(artist, p.Song) * ActPersona.Preference(artist.projectSound, p.Song.demoTaxonomy,
                p.Professional ? SongMaterialSource.ExternalProfessional : SongMaterialSource.CoverStandard, p.Song.commercialHook)).ThenBy(p => p.Song.songId, StringComparer.Ordinal).FirstOrDefault();
            if (audit != null) { audit.Baseline = baseline; audit.Selected = best.Song == null || best.Net <= 0 ? "none" : best.Professional ? "professional" : "cover"; }
            if (best.Song != null && best.Net > 0) {
                // Capacity or cash can defer this same fixed proposal, without a new sample or a payment.
                bool started = TryStartProgrammeMaterial(item, label, artist, best.Song, best.Professional, date, pipelineWeek, baseline, best.Benefit);
                if (audit != null) {
                    audit.Started = started; audit.SelectedSongId = best.Song.songId;
                    if (!started) {
                        audit.StartBlock = AuditMaterialStartBlock(item, label, artist, best.Song, best.Professional, date, pipelineWeek);
                        if (audit.StartBlock == "label-capacity")
                            audit.BlockingSlots = string.Join(";", ProgrammeState.ItemsForLabel(label.labelId).Where(i => i.MaterialSearch?.State == ProgrammeMaterialState.Pending)
                                .OrderBy(i => i.Id, StringComparer.Ordinal).Select(i => i.Id));
                    }
                }
            } else {
                item.MaterialSearch = new ProgrammeMaterialSearch { StartedWeek = pipelineWeek, BaselineRead = baseline };
                MaterialReview(item, pipelineWeek, ProgrammeMaterialState.Declined, "wait-existing-session-policy-no-worthwhile-offer");
            }
            if (audit != null) OnMaterialFunnelAudit?.Invoke(audit);
        }
    }

    internal SelectedSongMaterial BuildProgrammeMaterial(ReleaseSlateItem item, AILabel label, SimulatedArtist artist, Record record, Genre genre, int year, int week) {
        var search = item?.MaterialSearch;
        if (!LabelReleaseProgramme.MaterialSearchEnabled || search?.State != ProgrammeMaterialState.Ready || record.format != ReleaseFormat.Single ||
            week < search.DeliveryWeek || week > search.HoldUntilWeek || artist.labelId != item.LabelId || artist.contractSequence != item.ContractSequence) return null;
        var song = CompositionCatalogService.GetSong(search.SongId);
        if (!CanObtainProgrammeSong(song, label, search.Professional, year, week)) {
            MaterialReview(item, week, ProgrammeMaterialState.Failed, "material-rights-unavailable-at-session"); return null;
        }
        return search.Professional ? SongMaterialSelectionService.BuildProfessionalForSong(label.tier, artist, record, song, genre, year)
            : SongMaterialSelectionService.BuildCoverForSong(artist, record, song, genre, year, search.ReferenceMasterId);
    }
}
