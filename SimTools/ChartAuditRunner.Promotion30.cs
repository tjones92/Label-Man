using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

public partial class ChartAuditRunner {
    // Only contemporaneous reports cross this boundary. Ranking and forward joins
    // happen offline, so changing a proposal cannot alter simulation order or RNG.
    private StreamWriter promotionClock, promotionField, promotionRoster, promotionSupply, promotionSlate;
    private readonly Dictionary<RegionalRecordData, (bool covered, int before, int asked, int shipped)> promotionOrders = new();

    private StreamWriter expiryLog;
    private StreamWriter visitLog;
    private StreamWriter visitReviewLog;
    private StreamWriter visitMarginLog;
    private StreamWriter priorityLog;
    private StreamWriter developmentLog;
    private StreamWriter memoryLog;
    private void ObserveDevelopment(ArtistDevelopmentPlan p, int week, string action, ReleaseSlateItem item, float read, float expected) =>
        developmentLog.WriteLine(FormattableString.Invariant($"{week},{p.Label},{p.Tier},{p.Artist},{p.Sequence},{p.Signed},{p.Purpose},{p.Desk},{p.Attempts},{Csv(p.Slot ?? "")},{action},{item?.ReservedProduction},{item?.PaidProduction},{item?.RecordId},{read},{expected},{item?.ProjectReview?.Action},{item?.MaterialSearch?.State},{item?.AdvanceIssueId}"));
    private readonly Dictionary<ProgrammeCampaign, (int start, float intensity)> lastBooked = new();

    private float ApplyExpiry(RecordRuntimeData record, float intensity, float ageFactor) {
        var b = record.baseRecord;
        if (b.isPlayerOwned || b.format != ReleaseFormat.Single || !LabelReleaseProgramme.CapacityEnabled) return intensity;
        var manager = CompetitorManager.Instance;
        var booking = manager.ProgrammeState?.CampaignForRecord(b.recordId);
        if (booking == null) return intensity;
        int week = manager.PromotionAuditWeek;
        int remaining = booking.Week + LabelReleaseProgramme.CampaignWeeks - week;
        // Snapshot after the booked share and campaign lifts, before the ordinary age/hold curve.
        if (remaining == 1) lastBooked[booking] = (booking.Week, intensity);
        if (remaining != 0 || !lastBooked.Remove(booking, out var prior) || prior.start != booking.Week) return intensity;
        float residual = prior.intensity * .5f;
        expiryLog.WriteLine(FormattableString.Invariant($"{week},{b.labelId},{b.recordId},{booking.Week},{prior.intensity},{ageFactor},{residual * ageFactor}"));
        return residual;
    }

    private void OpenPromotionAudit(string directory) {
        var args = OS.GetCmdlineUserArgs();
        bool meeting = args.Contains("--promotion30");
        if (!meeting && !args.Contains("--promotion30-control")) return;
        StreamWriter Open(string suffix, string header) {
            var writer = CreateWriter(Path.Combine(directory, $"{runName}-p30-{suffix}.csv"));
            writer.WriteLine(header);
            return writer;
        }
        promotionClock = Open("clock", "week,chartWeek,programmeWeek,rng");
        if (!meeting) return;
        const string visitPrefix = "--promotion30-visits=";
        const string targetingPrefix = "--promotion30-visit-targeting=";
        string targetingArg = args.SingleOrDefault(a => a.StartsWith(targetingPrefix, StringComparison.Ordinal));
        if (args.SingleOrDefault(a => a.StartsWith(visitPrefix,StringComparison.Ordinal)) is string visitArg) {
            if (args.Any(a => a.StartsWith("--resume-world") || a.StartsWith("--checkpoint-world") || a.StartsWith("--station-decisions"))
                || args.Contains("--promotion30-local-age") || args.Contains("--promotion30-expiry"))
                throw new ArgumentException("Visit history requires an uninterrupted live promotion run.");
            string scope = visitArg[visitPrefix.Length..];
            bool reference = args.Contains("--promotion30-reference");
            bool wholeSlate = args.Contains("--promotion30-visits-whole-slate");
            bool useActPrior = args.Contains("--promotion30-visit-act-prior");
            bool bestWeekOnce = args.Contains("--promotion30-visits-best-week");
            var targeting = targetingArg != null
                ? PromotionVisits.ParseTargeting(targetingArg[targetingPrefix.Length..])
                : PromotionVisits.TargetingMode.Alpha;
            visitLog = CreateWriter(Path.Combine(directory,$"{runName}-p30-visits.csv"));
            if (args.Contains("--promotion30-visit-requests")) {
                visitReviewLog = Open("reviews","week,station,record,support,seat,without,displaced,source");
                GD.Print("PROMOTION_VISIT_REQUESTS enabled");
            }
            PromotionVisits.Current = new(scope,reference,visitLog,visitReviewLog,targeting,wholeSlate,useActPrior,bestWeekOnce);
            if (visitReviewLog != null && args.Contains("--promotion30-visit-margins")) {
                visitMarginLog = Open("margins","week,station,record,stage,score,threshold,localRank,seat,rejection");
                PromotionVisits.Current.Margins = visitMarginLog;
                if (args.Contains("--promotion30-visit-mechanisms"))
                    PromotionVisits.Current.Audit = new VisitMechanismAudit(Open);
            }
            GD.Print($"PROMOTION_VISITS scope={scope} reference={reference} targeting={targeting} wholeSlate={wholeSlate} actPrior={useActPrior} bestWeek={bestWeekOnce}");
        } else if (targetingArg != null) {
            throw new ArgumentException("Visit targeting requires --promotion30-visits=.");
        }
        if (args.Contains("--promotion30-local-age")) {
            if (args.Contains("--promotion30-expiry") || args.Any(a => a.StartsWith("--station-decisions")))
                throw new ArgumentException("Local age requires the unchanged campaign and an independent meeting replay.");
            localAgeLog = Open("local-age", "week,station,region,record,age,scenario,localAge,dose,globalFactor,localFactor,oldScore,newScore,rejection,oldTier,newTier");
            if (args.Contains("--promotion30-rep-audition"))
                repLog = Open("rep", "week,station,region,record,dose,reason,bid,before,after,displaced");
            ChartSimulator.ExpiryProbe = ObservePitch;
            ChartSimulator.RadioTargetProbe = ObserveRadioTarget;
            StationNetwork.MeetingSink += ReplayLocalAge;
        }
        if (args.Contains(LabelReleaseProgramme.MemorySwitch))
            memoryLog = Open("memory", "week,label,tier,slot,format,artist,rank,selected,due,score,wait,commitment,hits,retention,buzz,liveDraw,intended,termWeek,flops,rightsRisk,secondPass");
        if (args.Contains(LabelReleaseProgramme.DevelopmentSwitch)) {
            developmentLog = Open("development", "week,label,tier,artist,sequence,signed,purpose,desk,attempt,slot,action,held,paid,record,read,expected,material,search,advanceIssue");
            CompetitorManager.Instance.OnDevelopment += ObserveDevelopment;
        }
        if (args.Contains(LabelReleaseProgramme.NewcomerSwitch))
            priorityLog = Open("priority", "week,label,slot,intended,newcomer,original,rank,score,originalScore,originalState,hot,due,originalGap,originalNet,newcomerNet");
        if (args.Contains("--promotion30-expiry")) {
            expiryLog = Open("expiry", "programmeWeek,label,record,booking,lastIntensity,ageFactor,addedPush");
            ChartSimulator.ExpiryProbe = ApplyExpiry;
        }
        promotionSupply = Open("resources", "week,label,tier,cash,holds,reserve,room,promoEmployees,founder,standardBudget");
        promotionRoster = Open("roster", "week,label,artist,sequence,start,netStart,expires,state,obligation,releases,hits,flops,dealNet");
        promotionSlate = Open("slate", "week,label,artist,slot,intended,event,reason,record");
        promotionField = Open("field", "week,label,artist,sequence,record,age,rank,peak,booking,share,tranches,net,region,covered,preRestock,requested,shipped,stock,inTransit,due,sold,panel,awaiting");
        ChartManager.Instance.RestockReported += ObservePromotionOrder;
        CompetitorManager.Instance.OnProgrammeChoiceReview += ObservePromotionChoice;
        CompetitorManager.Instance.OnReleaseSlateReview += ObservePromotionSlate;
    }

    private void ObservePromotionOrder(RegionalRecordData data, bool covered, int before, int requested, int shipped) =>
        promotionOrders[data] = (covered, before, requested, shipped);

    private void ObservePromotionChoice(ProgrammeChoiceAudit slot) {
        if (memoryLog != null)
            foreach (var a in slot.Candidates)
                if (a.Memory is { } m)
                    memoryLog.WriteLine(FormattableString.Invariant($"{slot.Week},{slot.LabelId},{slot.Tier},{Csv(slot.SlotId)},{slot.Format},{a.ArtistId},{a.Rank},{a.Selected},{a.Due},{a.Score},{m.Wait},{m.Commitment},{m.Hits},{m.Retention},{m.Buzz},{a.LiveDraw},{slot.IntendedWeek},{a.TermWeek},{a.Flops},{m.RightsRisk},{LabelReleaseProgramme.SecondPass}"));
        if (slot.Format != ReleaseFormat.Single) return;
        if (priorityLog != null && slot.Candidates.FirstOrDefault(a => a.Selected && a.Rank > 1) is { } chosen) {
            var prior = slot.Candidates.Single(a => a.Rank == 1);
            if (slot.Tier != "MidTier" || prior.Due || slot.Financed)
                throw new InvalidOperationException("Invalid newcomer reassignment");
            priorityLog.WriteLine(FormattableString.Invariant($"{slot.Week},{slot.LabelId},{Csv(slot.SlotId)},{slot.IntendedWeek},{chosen.ArtistId},{prior.ArtistId},{chosen.Rank},{chosen.Score},{prior.Score},{prior.CareerState},{prior.Hot},{prior.Due},{prior.Gap},{prior.ExpectedNet},{chosen.ExpectedNet}"));
        }
        foreach (var a in slot.Candidates)
            promotionSlate.WriteLine($"{slot.Week},{slot.LabelId},{a.ArtistId},{Csv(slot.SlotId)},{slot.IntendedWeek},{(a.Selected ? "chosen" : a.Eligible ? "passed" : "excluded")},{Csv(a.Reason)},");
    }

    private void ObservePromotionSlate(ReleaseSlateItem item, int week) {
        if (item.Format == ReleaseFormat.Single)
            promotionSlate.WriteLine($"{week},{item.LabelId},{item.ArtistId},{Csv(item.Id)},{item.IntendedWeek},{item.State},{Csv(item.Reason)},{item.RecordId}");
    }

    private void CapturePromotionClose(int week) {
        if (promotionClock == null) return;
        var manager = CompetitorManager.Instance;
        var chart = ChartManager.Instance;
        ulong rng = GameRandom.State;
        promotionClock.WriteLine($"{week},{chart.GetCurrentChartWeek()},{manager.PromotionAuditWeek},{rng}");
        if (promotionField == null) return;
        var owners = new HashSet<string>();
        foreach (var l in manager.GetAllLabels()) {
            if (!l.IsActive || l.isPlayerOwned) continue;
            owners.Add(l.labelId);
            var dept = l.company?.departments.Find(d => d.department == LabelDepartment.PromotionPublicity);
            // The ordinary overhead getter can initialize a company. Never create one for telemetry.
            double? reserve = l.company == null && LabelCorporateModel.Applies(l) ? null :
                l.GetMonthlyOverhead() * RecordCampaignSpend.ReserveMonths + LabelCorporateModel.TaxAndServiceReserve(l);
            float? room = manager.ProgrammeState != null && LabelReleaseProgramme.CapacityEnabled ? manager.PromotionAuditRoom(l) : null;
            promotionSupply.WriteLine(FormattableString.Invariant($"{week},{l.labelId},{l.tier},{l.cashReserves},{manager.ProgrammeCashReserved(l.labelId)},{reserve},{room},{dept?.employees},{dept?.founderEquivalent},{l.GetStandardMarketingBudget()}"));
            foreach (var a in l.roster)
                promotionRoster.WriteLine(FormattableString.Invariant($"{week},{l.labelId},{a.artistId},{a.contractSequence},{a.contractStartWeek},{a.contractNetStartWeek},{a.contractExpiresWeek},{a.careerState},{a.contractSinglesObligation},{a.contractReleases},{a.top40Hits},{a.consecutiveFlops},{a.contractRealizedNet}"));
        }
        foreach (var r in chart.GetAllRecords()) {
            var b = r.baseRecord;
            if (b.format != ReleaseFormat.Single || b.isPlayerOwned || !owners.Contains(b.labelId)) continue;
            var c = manager.ProgrammeState?.CampaignForRecord(b.recordId);
            var prefix = FormattableString.Invariant($"{week},{b.labelId},{b.artistId},{r.artistContractSequenceAtRelease},{b.recordId},{r.weeksSinceRelease},{r.currentPosition},{r.peakPosition},{c?.Week},{c?.Share},{r.campaignTranches},{r.lifetimeLabelNet},");
            foreach (var (region, d) in r.regionalData) {
                PromotionVisits.Current?.Close(week,r,region,d,promotionOrders.TryGetValue(d,out var report) && report.covered);
                var order = promotionOrders.TryGetValue(d, out var o) ? $"{(o.covered ? 1 : 0)},{o.before},{o.asked},{o.shipped}" : ",,,";
                promotionField.WriteLine(FormattableString.Invariant($"{prefix}{region},{order},{d.unitsInStores},{d.restockInTransit},{d.restockArrivalWeek},{d.unitsSoldThisWeek},{d.panelRadioPlay},{(d.awaitingArrival ? 1 : 0)}"));
            }
        }
        promotionOrders.Clear();
        if (rng != GameRandom.State) throw new InvalidOperationException("Promotion observation consumed RNG");
    }

    private void ClosePromotionAudit() {
        PromotionVisits.Current?.Audit?.Dispose();
        PromotionVisits.Current = null;
        visitLog?.Dispose();
        visitReviewLog?.Dispose();
        visitMarginLog?.Dispose();
        if (localAgeLog != null) {
            StationNetwork.MeetingSink -= ReplayLocalAge;
            ChartSimulator.RadioTargetProbe = null;
            localAgeLog.Dispose();
            repLog?.Dispose();
        }
        ChartSimulator.ExpiryProbe = null;
        expiryLog?.Dispose();
        priorityLog?.Dispose();
        memoryLog?.Dispose();
        if (developmentLog != null) {
            CompetitorManager.Instance.OnDevelopment -= ObserveDevelopment;
            developmentLog.Dispose();
        }
        lastBooked.Clear();
        if (promotionField != null) {
            ChartManager.Instance.RestockReported -= ObservePromotionOrder;
            CompetitorManager.Instance.OnProgrammeChoiceReview -= ObservePromotionChoice;
            CompetitorManager.Instance.OnReleaseSlateReview -= ObservePromotionSlate;
        }
        promotionClock?.Dispose();
        promotionField?.Dispose();
        promotionSupply?.Dispose();
        promotionRoster?.Dispose();
        promotionSlate?.Dispose();
    }
}
