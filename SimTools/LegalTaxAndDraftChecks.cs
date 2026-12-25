using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>Dedicated check runner for the historical fixes, player federal taxes (10% excise, Form 941, IRC § 6672,
/// NFTL lien, Steele divisible-tax contest), out-of-state short-pay personal jurisdiction, and draft stockpiling vs. tolling.
/// Prints LEGAL_TAX_DRAFT_CHECKS_PASS / _FAIL.</summary>
public partial class LegalTaxAndDraftChecks : LegalCheckBase {
	protected override string Tag => "LEGAL_TAX_DRAFT_CHECKS";
	protected override string City => "los_angeles";

	protected override void Run() {
		// 1. Post-excise-repeal 45 rpm list price ($0.98 -> $0.94 on June 22, 1965) while const ListPrice stays 0.98f.
		Check(Near(PlayerDesk.ListPrice, 0.98f), "const ListPrice stays 0.98f for AI baseline invariance");
		Check(Near(PlayerDesk.SingleListPrice(new GameDate(1965, 6, 21)), 0.98f), "June 21, 1965 single list is $0.98");
		Check(Near(PlayerDesk.SingleListPrice(new GameDate(1965, 6, 22)), 0.94f), "June 22, 1965 post-repeal single list is $0.94");

		// 2. California Coogan Law minor-contract court approval works in LA even in 1960 (no 1961 NY wait).
		desk.Legal.Since = Today - 400;
		var young = Sign(0, a => a.members.Count(x => x.isActive) == 1 && a.members[0].birthYear > 0);
		var singer = young.members[0];
		singer.birthYear = clock.CurrentDate.year - 18;
		desk.Legal.ActPapers.Add(new() { ArtistId = young.artistId, SignedDay = Today, Minors = new() { singer.personId } });
		Morning();
		Check(desk.CourtBlock(young.artistId) == null, "CA Coogan court approval is available in LA in 1960");
		Check(desk.AskCourt(young.artistId, out message), "LA Coogan petition filed: " + message);
		Check(desk.PaperFor(young.artistId).CourtDay > Today, "LA Coogan hearing date scheduled");

		// 3. Federal taxes: excise accrues pre-June 22, 1965 and stops after; Form 941 -> § 6672 -> NFTL -> Steele contest.
		desk.Taxes.ExciseOwed = 0f;
		desk.Taxes.PayrollOwed = 0f;
		desk.Taxes.LastExciseWeek = 0;
		desk.Taxes.DueDay = 0;
		desk.Taxes.MissedQuarters = 0;
		desk.Taxes.OfficerPenalty = 0f;
		desk.Taxes.LienFiled = false;
		desk.Taxes.Diverted = false;
		desk.Taxes.PenaltyContested = false;

		Jump(new GameDate(1960, 3, 28));
		desk.AccrueExciseForChecks(10, 1000f, new GameDate(1960, 3, 28));
		Check(Near(desk.Taxes.ExciseOwed, 75f), "pre-repeal excise tax accrues at 10% of 75% factory proxy ($75 on $1,000)");
		desk.AccrueExciseForChecks(11, 1000f, new GameDate(1965, 6, 22));
		Check(Near(desk.Taxes.ExciseOwed, 75f), "excise tax stops accruing on/after June 22, 1965");
		desk.AccruePayrollForChecks(1000f);
		Check(Near(desk.Taxes.PayrollOwed, 120f), "Form 941 withholding accrues at 12% ($120 on $1,000 payroll)");

		// Quarter closes April 1 -> bill due May 1.
		Jump(new GameDate(1960, 4, 1));
		desk.Taxes.LastBilledQuarter = 0;
		desk.TaxesAtDawnForChecks();
		Check(desk.Taxes.DueDay > Today && desk.TaxesCurrentOwed >= 195f, "quarterly federal tax bill set at quarter close");

		// Divert/float taxes -> triggers IRC § 6672 personal officer penalty.
		Morning();
		Check(desk.FloatTaxes(out message) && desk.Taxes.Diverted && Near(desk.Taxes.OfficerPenalty, 120f), "FloatTaxes triggers § 6672 penalty: " + message);

		// Two missed quarters -> NFTL tax lien filed and blocks label buyouts.
		desk.Taxes.DueDay = Today - 1;
		desk.Taxes.MissedQuarters = 1;
		desk.TaxesAtDawnForChecks();
		Check(desk.IrsTaxLienActive, "second missed quarter files NFTL federal tax lien");
		Check(desk.Legal.Matters.Any(m => m.Kind == MatterKind.IrsTax), "IRS matter opened on delinquency");
		Check(!desk.SellLabelToDistributor(out message) && message.Contains("tax lien"), "NFTL lien blocks SellLabelToDistributor: " + message);

		// Steele divisible-tax refund contest.
		desk.Label.cashReserves = 5000f;
		float penBefore = desk.Taxes.OfficerPenalty;
		Check(desk.ContestTaxPenalty(out message) && desk.Taxes.PenaltyContested && desk.Taxes.OfficerPenalty < penBefore, "Steele contest reduces § 6672 penalty: " + message);

		// JSON round-trip preserves TaxBook.
		string json = JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions);
		var roundTrip = JsonSerializer.Deserialize<LegalBook>(json, SaveGameService.TestJsonOptions);
		Check(roundTrip.Taxes.LienFiled && roundTrip.Taxes.PenaltyContested, "TaxBook round-trips through JSON save/load");

		// Paying IRS in full clears lien and closes matter.
		Check(desk.PayTaxes(out message) && !desk.IrsTaxLienActive && desk.TaxesTotalOwed == 0f, "PayTaxes clears lien and balance: " + message);

		// 4. Out-of-state short-pay personal jurisdiction (Tiffany Records v. Krupp).
		var foreign = CompetitorManager.Instance.GetIndependentDistributors()
			.FirstOrDefault(d => !string.Equals(d.regionId, desk.Label.homeRegion, StringComparison.Ordinal));
		Check(foreign != null, "found an out-of-state distributor");
		Check(desk.IsOutOfStateHouse(foreign.distributorId), $"{foreign.distributorName} ({foreign.regionId}) is out-of-state vs {desk.Label.homeRegion}");
		var smallShort = new OfficeShortPayment { Id = "s_small", House = foreign.distributorName, DistributorId = foreign.distributorId, Face = 400f, Owed = 150f, Day = Today };
		Check(desk.ShortSuitBlock(smallShort) != null && desk.ShortSuitBlock(smallShort).Contains("local counsel"), "out-of-state short under $250 blocked by local counsel cost");
		var bigShort = new OfficeShortPayment { Id = "s_big", House = foreign.distributorName, DistributorId = foreign.distributorId, Face = 900f, Owed = 400f, Day = Today };
		desk.Office.ShortPayments.Add(bigShort);
		float beforeCash = desk.Label.cashReserves;
		Check(desk.SueShortHouse("s_big", out message) && message.Contains("Local counsel"), "out-of-state suit charges local counsel: " + message);
		Check(Near(beforeCash - desk.Label.cashReserves, PlayerDesk.SuitFilingFee + PlayerDesk.LocalCounselRetainer), "exact $250 ($75 + $175) deducted");

		// 5. Draft stockpiling vs. tolling decision card.
		Check(Near(PlayerDesk.DraftStockpileCost(1969), 2500f), "DraftStockpileCost(1969) is $2,500");
		var draftAct = Sign(1, a => a.members.Count >= 1 && a != young);
		var draftee = draftAct.members[0];
		var visit = new BandVisit {
			visitId = "draft_check", artistId = draftAct.artistId, personId = draftee.personId,
			kind = BandVisitKind.LifeEvent, lifeEvent = "drafted", createdWeek = 1, expiresWeek = 10, year = clock.CurrentDate.year
		};
		desk.AddVisitForChecks(visit);
		Check(desk.OpenVisit(visit.visitId, out message) && desk.ActiveVisit != null, "draft visit opened");
		var options = desk.VisitOptions(desk.ActiveVisit);
		var stockpile = options.FirstOrDefault(o => o.verb == BandVerb.Stockpile);
		var ice = options.FirstOrDefault(o => o.verb == BandVerb.PutOnIce);
		Check(stockpile != null && stockpile.enabled && ice != null, "draft visit offers Stockpile and Tolling/PutOnIce");
		int mastersBefore = desk.Masters.Count;
		float cashBeforeStockpile = desk.Label.cashReserves;
		desk.ChooseBandVerb(desk.ActiveVisit, stockpile, out message);
		Check(desk.Masters.Count == mastersBefore + 1, "Stockpile cuts a new unreleased vault master");
		Check(Near(cashBeforeStockpile - desk.Label.cashReserves, PlayerDesk.DraftStockpileCost(clock.CurrentDate.year)), "Stockpile deducts exact CPI-scaled session cost");

		// 6. Criminal payola § 508 & no-payola affidavits (post-Sept 13, 1960).
		Check(!desk.CriminalPayolaLaw, "early 1960 is before 47 U.S.C. § 508");
		Jump(new GameDate(1960, 9, 13));
		Check(desk.CriminalPayolaLaw, "Sept 13, 1960 activates criminal § 508");
		var stn = ChartManager.Instance.AllReporterStations.First();
		desk.Legal.OrderSigned = 0;
		desk.Legal.Busts.Clear();
		foreach (var x in desk.Legal.Matters.Where(m => m.Kind == MatterKind.Payola)) { x.Stage = MatterStage.Closed; x.Outcome = MatterOutcome.Dropped; }
		Morning();
		Check(desk.SignNoPayolaAffidavit(stn.stationId, out message) && desk.HasNoPayolaAffidavit(stn.stationId), "signed no-payola affidavit: " + message);
		desk.BustForChecks(stn.callsign);
		var crim = Arrive(MatterKind.Payola, 40);
		Check(crim.Other == "U.S. Department of Justice" && crim.Exposure == 10000f && crim.Demand == 5000f, "post-1960 affidavit breach opens DOJ § 508 case at $5k demand / $10k exposure");

		// 7. Pressing plant vault collateral, bulk 45 floor ($0.09), styrene savings, stamper wear, regional stamper.
		Check(Near(PlayerDesk.TieredPressingCost(8000, repress: true, PressMedium.Vinyl) - PlayerDesk.PressShipping, 720f), "bulk 8,000+ repress hits $0.09/45 Rite floor");
		Check(PlayerDesk.TieredPressingCost(1000, repress: true, PressMedium.Styrene) < PlayerDesk.TieredPressingCost(1000, repress: true, PressMedium.Vinyl), "styrene saves per-unit cost vs PVC vinyl");
		Release(draftAct, "stamper_rec", "Stamper Test", 500);
		var stock = desk.StockFor("stamper_rec");
		if (stock != null) { stock.TotalPressed = 1400; Check(Near(desk.StamperWearFee("stamper_rec", 200), PlayerDesk.FreshStamperFee), "crossing 1,500 copies incurs fresh stamper fee"); }
		desk.Legal.PlantVaultFrozen.Add("stamper_rec");
		Check(desk.PlantVaultFrozen("stamper_rec") && !desk.OrderPressing("stamper_rec", 200, 0, out message) && message.Contains("vault"), "frozen plant vault blocks reorders");
		desk.Legal.PlantVaultFrozen.Clear();
		if (stock != null && desk.ShipRegionalStamper("stamper_rec", "westcoast", out message))
			Check(desk.HasRegionalStamper("stamper_rec", "westcoast") && desk.RegionalStamperDaysSaved("stamper_rec") == PlayerDesk.RegionalStamperLeadDaysCut, "regional stamper cuts repress days");

		// 8. Tiffany Records distributor erosion valves.
		Check(PlayerDesk.ShortPaymentKindText(ShortPaymentKind.PhantomReturn).Contains("never physically arrived"), "PhantomReturn text authentic");
		Check(PlayerDesk.ShortPaymentKindText(ShortPaymentKind.NoChargeOrder).Contains("free goods"), "NoChargeOrder text authentic");
		desk.RecordHouseShortPayment(foreign.distributorId, 1000f, 700f);
		Check(desk.Office.ShortPayments.Any(s => s.Kind != ShortPaymentKind.Unspecified), "short payment carries a Tiffany erosion kind");

		// 9. AFM trust funds, AFTRA dual-union, contractor threshold, joint policing, and Unfair List blocking Major buyout.
		Check(PlayerDesk.AftraVocalScale(1960) > PlayerDesk.UnionScale(1960), "AFTRA vocal scale exceeds AFM instrumental scale");
		Check(!PlayerDesk.RequiresContractor(11) && PlayerDesk.RequiresContractor(12), "contractor double-scale kicks in at 12+ musicians");
		Check(!PlayerDesk.AftraJointPolicingActive(new GameDate(1967, 10, 27)) && PlayerDesk.AftraJointPolicingActive(new GameDate(1967, 10, 28)), "Oct 28, 1967 activates AFTRA/AFM joint policing");
		var sampleContract = new SessionContract { Day = LocalSceneRoomService.Day(new GameDate(1964, 5, 1)), Lines = new() { new("Player", MusicianRole.Bass, false, 61f, 0f, 61f) } };
		Check(PlayerDesk.UnionTrustFundsFor(sampleContract, new GameDate(1964, 5, 1)) > PlayerDesk.UnionTrustFundsFor(sampleContract, new GameDate(1960, 5, 1)), "1964 SPF raises union trust fund obligation over 1960");
		desk.Legal.UnionFundArrears = 25f;
		desk.Label.cashReserves = 500f;
		Check(desk.RemitUnionFunds(out message) && desk.Legal.UnionFundArrears == 0f, "RemitUnionFunds clears AFM trust fund balance");

		// 10. Gap 1: No-payola affidavit real upside (rapport + mailing landing chance post-Sept. 13, 1960).
		var stn2 = ChartManager.Instance.AllReporterStations.Skip(1).First();
		float rapBefore = stn2.rt.labelRapport.GetValueOrDefault(desk.Label.labelId, 0f);
		float landUnsigned = desk.MailingLandingChanceForChecks("stamper_rec", stn2.stationId);
		Morning();
		Check(desk.SignNoPayolaAffidavit(stn2.stationId, out message), "signed second affidavit: " + message);
		float rapAfter = stn2.rt.labelRapport.GetValueOrDefault(desk.Label.labelId, 0f);
		float landSigned = desk.MailingLandingChanceForChecks("stamper_rec", stn2.stationId);
		Check(rapAfter > rapBefore, $"affidavit raised station rapport ({rapBefore:F2} -> {rapAfter:F2})");
		Check(landSigned > landUnsigned + 0.15f, $"affidavit boosted mailing landing chance post-1960 ({landUnsigned:F2} -> {landSigned:F2})");

		// 11. Gap 2: Styrene defect rate (2%) & return scuff multiplier (1.6x).
		Release(draftAct, "styrene_rec", "Styrene Fragile", 1000);
		var sStock = desk.StockFor("styrene_rec");
		if (sStock != null) {
			sStock.HasStyrene = false;
			sStock.BadCopies = 0;
			int vinylScuffTotal = 0, styreneScuffTotal = 0;
			for (int d = 0; d < 20; d++) vinylScuffTotal += desk.ScuffedCopies(100, $"st_{d}", "styrene_rec");
			var sOrder = new PlayerDesk.PressOrder { RecordId = "styrene_rec", Quantity = 1000, PromoQuantity = 0, Medium = PressMedium.Styrene, SampleDay = 99999 };
			desk.MarkBadCopiesForChecks(sOrder, sStock);
			Check(sStock.HasStyrene && sStock.BadCopies >= 20, $"styrene press adds 2% defect rate (got {sStock.BadCopies} bad copies)");
			for (int d = 0; d < 20; d++) styreneScuffTotal += desk.ScuffedCopies(100, $"st_{d}", "styrene_rec");
			Check(styreneScuffTotal > vinylScuffTotal, $"styrene scuffs faster on returns ({styreneScuffTotal} vs {vinylScuffTotal})");
		}

		// 12. Gap 3: Stacking regional stampers (days 3 -> 5 -> 6, press shipping cut, 0.65x regional freight).
		if (stock != null) {
			Check(desk.RegionalStamperDaysSaved("stamper_rec") == 3, "1 regional stamper saves 3 days");
			float ship1 = desk.PressShippingMultiplier("stamper_rec");
			Check(Near(ship1, 0.80f), $"1 regional stamper gives 0.80x press shipping (got {ship1:F2})");
			var remoteCity = DistanceModel.GetCities().FirstOrDefault(c => c.parentRegionId == "westcoast");
			var remoteStop = remoteCity != null ? desk.StopsInCity(remoteCity.cityId).FirstOrDefault() : null;
			if (remoteStop != null) {
				var qNoStamper = desk.OfficeFreightQuote(remoteStop.StopId, 200, "styrene_rec");
				var qWithStamper = desk.OfficeFreightQuote(remoteStop.StopId, 200, "stamper_rec");
				Check(qWithStamper.Charge < qNoStamper.Charge, $"regional stamper cuts freight to westcoast (${qNoStamper.Charge:F2} -> ${qWithStamper.Charge:F2})");
			}
			desk.Label.cashReserves = 5000f;
			Morning();
			Check(desk.ShipRegionalStamper("stamper_rec", "eastcoast", out message) && desk.RegionalStamperDaysSaved("stamper_rec") == 5, "2 regional stampers save 5 days");
			Check(Near(desk.PressShippingMultiplier("stamper_rec"), 0.60f), "2 regional stampers give 0.60x press shipping");
			Check(desk.ShipRegionalStamper("stamper_rec", "deepsouth", out message) && desk.RegionalStamperDaysSaved("stamper_rec") == 6, "3 regional stampers save 6 days");
			Check(Near(desk.PressShippingMultiplier("stamper_rec"), 0.40f), "3 regional stampers cap press shipping at 0.40x");
			float quoteWithStampers = desk.PlayerPressingQuoteWithMedium(1000, repress: true, PressMedium.Vinyl, "stamper_rec");
			float quoteWithout = desk.PlayerPressingQuoteWithMedium(1000, repress: true, PressMedium.Vinyl, "styrene_rec");
			Check(quoteWithStampers < quoteWithout, $"Order quote applies regional stamper shipping cut (${quoteWithout:F2} -> ${quoteWithStampers:F2})");
		}

		// 13. Gap 4: Doubling surcharge, 12+ contractor double-scale, Form B-4 / joint policing risk, UnionFundArrears Unfair List.
		var dblLines = PlayerDesk.SessionContractLines(new[] { ("Multi", MusicianRole.MultiInstrumentalist, .7f, 51.50f, new System.Collections.Generic.List<int> { 180 }) }, 1960);
		Check(dblLines[0].Doubling && dblLines[0].Scale > 64f, $"MultiInstrumentalist gets +25% doubling surcharge (scale ${dblLines[0].Scale:F2})");
		var twelve = Enumerable.Range(0, 12).Select(i => ($"P{i:00}", MusicianRole.Bass, .6f, 51.50f, new System.Collections.Generic.List<int> { 180 })).ToList();
		var twelveLines = PlayerDesk.SessionContractLines(twelve, 1960);
		Check(twelveLines.Count(l => l.Leader) == 1 && twelveLines.Count(l => l.Contractor) == 1 && Near(twelveLines.Single(l => l.Contractor).Total, 103f),
			"12-piece session assigns one double-scale Form B-4 contractor");
		Check(PlayerDesk.LocalHearsChance(1000, jointPolicingVocal: true, lateFiling: false) > PlayerDesk.LocalHearsChance(1000),
			"AFTRA/AFM joint policing raises unsigned vocal-date discovery chance");
		Check(PlayerDesk.LocalHearsChance(1000, jointPolicingVocal: false, lateFiling: true) > PlayerDesk.LocalHearsChance(1000),
			"late 72h Form B-4 filing raises discovery chance");
		desk.Legal.UnionFundArrears = PlayerDesk.AfmEpfThreshold;
		Check(desk.UnionFundDelinquent && desk.UnionRefuses, "UnionFundArrears >= $300 triggers Unfair List refusal");
		desk.Legal.UnionFundArrears = 0f;
		Check(!desk.UnionRefuses, "clearing UnionFundArrears lifts Unfair List refusal");

		// 14. Organized Crime Visits: real-state trigger, JSON round-trip, Accept / Resist / Report.
		desk.Legal.MobVisits.Clear();
		desk.Legal.SyndicateReported = false;
		desk.Legal.Schemes.Add(new LegalScheme { Kind = SchemeKind.HadAWord, Day = Today, What = "scheme 1" });
		desk.Legal.Schemes.Add(new LegalScheme { Kind = SchemeKind.TwoSetsOfBooks, Day = Today, What = "scheme 2" });
		Check(desk.CheckOrganizedCrimeForChecks() && desk.OpenMobVisits.Count == 1, "2 Fixer schemes trigger an organized crime visit");
		var mob = desk.OpenMobVisits[0];
		string mobJson = JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions);
		var mobRoundTrip = JsonSerializer.Deserialize<LegalBook>(mobJson, SaveGameService.TestJsonOptions);
		Check(mobRoundTrip.MobVisits.Count == 1 && mobRoundTrip.MobVisits[0].Who == mob.Who, "MobVisits round-trip through JSON save/load");

		// Accept (pay tribute or writer cut-in).
		desk.Label.cashReserves = 5000f;
		Morning();
		Check(desk.AcceptMobVisit(mob.Id, out message) && mob.Resolved && desk.Legal.SyndicateCut > 0f, "AcceptMobVisit resolves visit and records cut: " + message);

		// Resist (deterministic Street/Fixer check).
		desk.Legal.MobVisits.Clear();
		Check(desk.CheckOrganizedCrimeForChecks(), "second mob visit triggered after clearing list");
		var mob2 = desk.OpenMobVisits[0];
		Morning();
		Check(desk.ResistMobVisit(mob2.Id, out message) && mob2.Resolved && mob2.Outcome is MobVisitOutcome.Defused or MobVisitOutcome.Burned, "ResistMobVisit resolves cleanly: " + message);

		// Report to DA / McClellan Committee permanently ends syndicate arc.
		desk.Legal.MobVisits.Clear();
		Check(desk.CheckOrganizedCrimeForChecks(), "third mob visit triggered");
		var mob3 = desk.OpenMobVisits[0];
		Morning();
		Check(desk.ReportMobVisit(mob3.Id, out message) && desk.Legal.SyndicateReported && mob3.Outcome == MobVisitOutcome.Cooperated, "ReportMobVisit cooperates with DA: " + message);
		desk.Legal.MobVisits.Clear();
		Check(!desk.CheckOrganizedCrimeForChecks(), "no further syndicate visits trigger after cooperating with DA");

		// 15. Hit-boom overexpansion (Vee-Jay 15 -> 200), trim back, and mailing bonus.
		desk.Lifecycle.BoomExpansionOpen = true;
		desk.Label.cashReserves = 5000f;
		float landLean = desk.MailingLandingChanceForChecks("stamper_rec", stn2.stationId);
		Morning();
		Check(desk.ExpandForHitBoom(out message) && desk.BoomExpanded && desk.Lifecycle.BoomHeadcount == 120, "ExpandForHitBoom expands diskery: " + message);
		float landBoom = desk.MailingLandingChanceForChecks("stamper_rec", stn2.stationId);
		Check(landBoom > landLean + 0.05f, $"expanded boom staff boosts mailing landing ({landLean:F2} -> {landBoom:F2})");
		Check(desk.TrimBoomStaff(out message) && !desk.BoomExpanded && desk.Lifecycle.BoomHeadcount == 15, "TrimBoomStaff cuts payroll back to 15: " + message);

		// 16. Partner deadlock blocks buyout & imprint abandonment until resolved.
		desk.Lifecycle.PartnerDeadlockOpen = true;
		desk.Lifecycle.PartnerDeadlockReason = "Board deadlock check.";
		Check(desk.PartnerDeadlockActive, "PartnerDeadlockActive reflects open deadlock");
		Check(!desk.SellLabelToDistributor(out message) && message.Contains("deadlock"), "Partner deadlock blocks SellLabelToDistributor: " + message);
		desk.Taxes.LienFiled = true;
		Check(desk.AbandonImprintBlock() != null && desk.AbandonImprintBlock().Contains("deadlock"), "Partner deadlock blocks AbandonImprint");
		Morning();
		Check(desk.BuyOutPartner(out message) && !desk.PartnerDeadlockActive && desk.Lifecycle.PartnerBoughtOut, "BuyOutPartner resolves deadlock: " + message);

		// 17. Imprint abandonment / clean corporate vehicle (Fire/Fury -> Enjoy).
		desk.Legal.PlantVaultFrozen.Add("stamper_rec");
		desk.Legal.UnionFundArrears = 350f;
		desk.Label.reputation = 0.50f;
		float repBeforePhoenix = desk.Label.reputation;
		string oldImprint = desk.Label.labelName;
		Morning();
		Check(desk.AbandonImprint("Enjoy Test Records", out message), "AbandonImprint succeeded: " + message);
		Check(desk.Label.labelName == "Enjoy Test Records" && desk.Lifecycle.AbandonedImprints.Contains(oldImprint), "imprint renamed & old shell logged");
		Check(!desk.IrsTaxLienActive && desk.Legal.UnionFundArrears == 0f && desk.Legal.PlantVaultFrozen.Count == 0, "shell burdens cleared");
		Check(Near(desk.Label.reputation, 0.30f) && desk.Lifecycle.PhoenixSuccessionRisk, "imprint abandonment hits reputation (-0.20) & flags succession risk");

		// 18. Owner illness / recovery crisis.
		desk.Lifecycle.OwnerIllnessOpen = true;
		Morning();
		Check(desk.HireManagingKeyMan(out message) && desk.OwnerHasKeyMan && !desk.Lifecycle.OwnerIllnessOpen, "HireManagingKeyMan covers health crisis: " + message);

		// 19. Song-shark ($96.20) schemes.
		desk.TriggerSongSharkForChecks();
		Check(desk.Lifecycle.SongSharkOpen, "song-shark offer opened");
		int mBeforeShark = desk.Masters.Count;
		float cashBeforeShark = desk.Label.cashReserves;
		Morning();
		Check(desk.PaySongShark(out message) && Near(cashBeforeShark - desk.Label.cashReserves, PlayerDesk.SongSharkFee) && desk.Masters.Count == mBeforeShark + 1,
			"PaySongShark deducts exact $96.20 and adds low-grade vanity master: " + message);
		desk.TriggerSongSharkForChecks();
		float repBeforeExpose = desk.Label.reputation;
		Check(desk.ExposeSongShark(out message) && desk.Lifecycle.SongSharkExposed && desk.Label.reputation > repBeforeExpose, "ExposeSongShark boosts standing: " + message);

		// 20. LP packaging deduction ($0.50/LP), 10% free-goods cap, and return reserves.
		float lpNoDed = PlayerDesk.EffectiveLpRoyaltyPerUnit(draftAct, 3.98f, 0f, desk.Label.labelId);
		float lpWithDed = PlayerDesk.EffectiveLpRoyaltyPerUnit(draftAct, 3.98f, 0.50f, desk.Label.labelId);
		Check(lpWithDed < lpNoDed, $"$0.50/LP packaging deduction lowers per-LP royalty ({lpNoDed:F4} -> {lpWithDed:F4})");
		Check(PlayerDesk.ExcessFreeGoodsCopies(1000, 100) == 0 && PlayerDesk.ExcessFreeGoodsCopies(1000, 150) == 50, "10% free-goods cap allows 100/1000 and flags 50 excess");
		Check(PlayerDesk.FreeGoodsRoyaltyOverage(1000, 150, 0.04f) > 1.9f, "excess free goods calculate exact royalty audit overage");
		Check(desk.SetLpPackagingDeduction(0.50f, out message) && Near(desk.RoyaltyTerms.LpPackagingDeduction, 0.50f), "SetLpPackagingDeduction persists $0.50/LP");
		Check(desk.SetReturnReserveRate(0.25f, out message) && Near(desk.RoyaltyTerms.ReturnReserveRate, 0.25f), "SetReturnReserveRate persists 25%");
		desk.RoyaltyTerms.HeldReturnReserve = 120f;
		desk.RoyaltyTerms.ReserveReleaseDay = Today + 180;
		Morning();
		Check(desk.ReleaseReturnReserve(out message) && desk.RoyaltyTerms.HeldReturnReserve == 0f, "ReleaseReturnReserve pays out held reserve: " + message);

		// 21. Trade-paper subscriptions (Billboard $15/yr, Cash Box $16/yr) + mailing pull + JSON round-trip.
		float landNoSub = desk.MailingLandingChanceForChecks("stamper_rec", stn2.stationId);
		float cashBeforeSub = desk.Label.cashReserves;
		Check(desk.SubscribeBillboard(out message) && desk.HasBillboardSub && Near(cashBeforeSub - desk.Label.cashReserves, 15f), "SubscribeBillboard deducts $15/yr: " + message);
		Check(desk.SubscribeCashBox(out message) && desk.HasCashBoxSub && Near(cashBeforeSub - desk.Label.cashReserves, 31f), "SubscribeCashBox deducts $16/yr: " + message);
		float landBothSub = desk.MailingLandingChanceForChecks("stamper_rec", stn2.stationId);
		Check(Near(landBothSub - landNoSub, 0.08f) || landBothSub >= 0.99f, $"trade subs stack +0.08 mailing pull ({landNoSub:F2} -> {landBothSub:F2})");
		string fullJson = JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions);
		var fullRoundTrip = JsonSerializer.Deserialize<LegalBook>(fullJson, SaveGameService.TestJsonOptions);
		Check(fullRoundTrip.Lifecycle.AbandonedImprints.Contains(oldImprint) &&
			Near(fullRoundTrip.RoyaltyTerms.LpPackagingDeduction, 0.50f) &&
			fullRoundTrip.TradeSubs.BillboardActive && fullRoundTrip.TradeSubs.CashBoxActive,
			"Lifecycle, RoyaltyTerms, and TradeSubs round-trip through JSON save/load");
	}
}
