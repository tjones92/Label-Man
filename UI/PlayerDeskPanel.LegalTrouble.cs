using System;
using System.Linq;
using Godot;

/// <summary>STAFF · LEGAL, the rest of it: the creditors, banned records, suits over your own trade, and whoever does your legal
/// work (Systems/PlayerDesk.LegalScandal.cs, LegalNames.cs, LegalCreditors.cs).</summary>
public partial class PlayerDeskPanel {
	private void DrawCreditors(PlayerDesk desk) {
		var c = desk.Legal.Creditors;
		if (c.Stage == CreditorStage.None) return;
		Section("YOUR CREDITORS");
		OnPaper(FoldedPaperStyle.Make(new Color("f3ebd3"), new Color("a8322a"), 24, 18), () => CreditorsNotice(desk, c), 6);
	}

	private void CreditorsNotice(PlayerDesk desk, CreditorsBook c) {
		Body(c.Stage == CreditorStage.Called ? $"{c.Why}. They want to hear from you by {LocalSceneRoomService.Date(c.AnswerBy).ToHeadlineString()}." : "While this runs, nobody gives you credit and the bank waits its turn.");
		if (c.Stage == CreditorStage.Called) {
			Body(string.Join("\n", c.Claims.Select(x => $"{x.Payee} · {x.What} · ${x.Amount:N2}")) + $"\nIt comes to ${desk.CreditorsOwed:N2}.");
			Body("If you say nothing by then, it's all of it over two years.");
			Do(desk, $"PAY ALL OF IT OVER {PlayerDesk.FullTermMonths} MONTHS (1h)", () => (desk.AnswerCreditors(true, out string m), m));
			if (!c.Asked) {
				Body($"They might take {PlayerDesk.LessOnTheDollar:P0} of it over a year. {PlayerDesk.CheckSummary(desk.CompositionRead())}");
				Do(desk, $"ASK THEM TO TAKE ${desk.CreditorsOwed * PlayerDesk.LessOnTheDollar:N0} (1h)", () => (desk.AnswerCreditors(false, out string m), m));
			}
			return;
		}
		Body($"${c.Remaining:N2} to go of ${c.Agreed:N2}. ${Math.Min(c.Remaining, c.Instalment):N2} goes out {LocalSceneRoomService.Date(c.DueDay).ToHeadlineString()}." +
			(c.Missed > 0 ? "\nYou missed the last one. Miss the next and they take a master, or close you if there isn't one." : ""));
		Do(desk, $"PAY ${Math.Min(c.Remaining, c.Instalment):N2} NOW", () => (desk.PayCreditors(false, out string m), m));
		if (c.Remaining > c.Instalment) Do(desk, $"PAY IT OFF · ${c.Remaining:N2}", () => (desk.PayCreditors(true, out string m), m));
	}

	private void DrawTaxes(PlayerDesk desk) {
		var t = desk.Taxes;
		if (desk.TaxesTotalOwed < 0.01f && !t.LienFiled) return;
		Heading("FEDERAL TAXES (IRS)");
		string due = t.DueDay > 0 ? $" Due {LocalSceneRoomService.Date(t.DueDay).ToHeadlineString()}." : " Next return closes at quarter-end.";
		string lienNote = t.LienFiled ? "\nA Notice of Federal Tax Lien (NFTL) is on file and blocks selling the label." : "";
		Body($"Owed: {desk.TaxesBreakdownText()} (${desk.TaxesTotalOwed:N2}).{due}{lienNote}");
		if (desk.PayTaxesBlock() == null)
			Do(desk, $"PAY IRS · ${desk.TaxesTotalOwed:N2} (10m)", () => (desk.PayTaxes(out string m), m));
		else Body(desk.PayTaxesBlock());
		if (desk.TaxesCurrentOwed >= 1f && t.DueDay > 0)
			Do(desk, "HOLD BACK TO KEEP PRESSING (5m)", () => (desk.FloatTaxes(out string m), m));
		if (t.OfficerPenalty >= 1f && !t.PenaltyContested) {
			float prepay = Math.Min(PlayerDesk.SteeleMinPrepay, t.OfficerPenalty);
			Do(desk, $"CONTEST § 6672 (STEELE SUIT) · ${prepay:N2} (45m)", () => (desk.ContestTaxPenalty(out string m), m));
		}
	}

	private void DrawMobVisits(PlayerDesk desk) {
		var open = desk.OpenMobVisits;
		if (open.Count == 0) return;
		foreach (var v in open) {
			string id = v.Id;
			Heading($"UNINVITED VISITOR · {v.Who.ToUpperInvariant()}");
			Body($"{v.Trigger}\nAnswer by {LocalSceneRoomService.Date(v.AnswerBy).ToHeadlineString()}.");
			string cutLabel = v.Kind == MobVisitKind.MasterBidWarning && !string.IsNullOrEmpty(v.RecordId) && !desk.IsMasterOut(v.RecordId)
				? $"HAND OVER “{desk.TitleForRecord(v.RecordId).ToUpperInvariant()}” (30m)"
				: desk.MobCutInAvailable(v)
					? "CUT THEM IN · 25% WRITER CREDIT (30m)"
					: $"PAY TRIBUTE · ${v.Amount:N0} (30m)";
			Do(desk, cutLabel, () => (desk.AcceptMobVisit(id, out string m), m));
			Body($"Or push back. {PlayerDesk.CheckSummary(desk.MobResistRead(v))}");
			Do(desk, "REFUSE & PUSH BACK (30m)", () => (desk.ResistMobVisit(id, out string m), m));
			Do(desk, "GO TO THE D.A. / COMMITTEE (45m)", () => (desk.ReportMobVisit(id, out string m), m));
		}
	}

	private void DrawLifecycleEvents(PlayerDesk desk) {
		var lc = desk.Lifecycle;
		if (lc.BoomExpansionOpen) {
			Heading("HIT-BOOM OVEREXPANSION");
			Body($"Your platters are hot. Expand from 15 to 120 hands (+${PlayerDesk.BoomExpandOverhead:N0}/mo overhead, stronger mailing reach) or stay lean.");
			Do(desk, $"EXPAND TO 120 STAFF (+${PlayerDesk.BoomExpandOverhead:N0}/mo)", () => (desk.ExpandForHitBoom(out string m), m));
			Do(desk, "STAY LEAN AT 15 HANDS (15m)", () => (desk.StayLeanOnBoom(out string m), m));
		} else if (desk.BoomExpanded) {
			Heading("EXPANDED PAYROLL");
			Body($"Running {lc.BoomHeadcount} hands (+${lc.BoomMonthlyOverhead:N0}/mo boom surcharge).");
			Do(desk, $"TRIM BACK TO 15 HANDS · ${PlayerDesk.BoomSeveranceCost:F0} (30m)", () => (desk.TrimBoomStaff(out string m), m));
		}
		if (lc.PartnerDeadlockOpen) {
			Heading("PARTNER DEADLOCK");
			Body($"{lc.PartnerDeadlockReason}\nBuyouts and clean-imprint filings are blocked while deadlocked.");
			Do(desk, $"BUY OUT PARTNER · ${PlayerDesk.PartnerBuyoutCost:F0} (45m)", () => (desk.BuyOutPartner(out string m), m));
			Do(desk, "CONCEDE & CUT OVERHEAD (30m)", () => (desk.ConcedeToPartner(out string m), m));
			Body($"Or mediate. {PlayerDesk.CheckSummary(desk.DeadlockMediateRead())}");
			Do(desk, "MEDIATE AT THE TABLE (45m)", () => (desk.MediateDeadlock(out string m), m));
		}
		if (lc.OwnerIllnessOpen) {
			Heading("DOCTOR'S ORDERS");
			Body("Years of running the diskery at full tilt caught up with you. Decide how the front office holds together.");
			Do(desk, "STEP BACK 90 DAYS (−0.04 STANDING)", () => (desk.StepBackForRecovery(out string m), m));
			Do(desk, $"HIRE INTERIM GM · ${PlayerDesk.OwnerKeyManCost:F0} (30m)", () => (desk.HireManagingKeyMan(out string m), m));
			Do(desk, "PUSH THROUGH IT (RISK)", () => (desk.PushThroughIllness(out string m), m));
		}
		if (lc.SongSharkOpen) {
			Heading($"SONG-SHARK OFFER · ${PlayerDesk.SongSharkFee:F2}");
			Body($"{lc.SongSharkFirm} sent a glossy mailer offering to cut “{lc.SongSharkPitchTitle}” for exactly ${PlayerDesk.SongSharkFee:F2}.");
			Do(desk, $"PAY ${PlayerDesk.SongSharkFee:F2} (15m)", () => (desk.PaySongShark(out string m), m));
			Do(desk, "TOSS IT", () => (desk.RejectSongShark(out string m), m));
			Do(desk, "REPORT TO FTC / TRADES (15m)", () => (desk.ExposeSongShark(out string m), m));
		}
		if (desk.CanAbandonImprint) {
			Heading("CLEAN CORPORATE VEHICLE");
			Body($"Walk away from {desk.Label.labelName} into a fresh imprint (Fire/Fury → Enjoy). Clears creditors, tax lien, union arrears & open claims; costs ${PlayerDesk.AbandonImprintCost:F0}, −0.20 standing, leaves frozen masters behind.");
			if (desk.AbandonImprintBlock() is { } block) Body(block);
			else Do(desk, $"START CLEAN IMPRINT · ${PlayerDesk.AbandonImprintCost:F0} (1h)", () => (desk.AbandonImprint($"{desk.Label.labelName} Enjoy", out string m), m));
		}
	}

	private void DrawBans(PlayerDesk desk) {
		foreach (var ban in desk.OpenBans.ToList()) {
			string id = ban.RecordId, title = desk.TitleForRecord(id);
			Section("BANNED");
			OnPaper(Slip("ead39a", "8a6a34", 22, 16), () => {
			SlipHead("NOTICE FROM THE STATIONS", new Color("6b3a1c"), "Banned");
			Line($"“{title}”", 22, PaperTheme.Elite);
			Body($"In {desk.BanPlaces(ban)}, since {LocalSceneRoomService.Date(ban.Day).ToHeadlineString()}. {ban.By[..1].ToUpperInvariant()}{ban.By[1..]} complained: {ban.Evidence}.");
			Body("Stand by it and that market stays shut, others may follow, and some kids will want to know what the fuss is about. New words bring the market back and end the talk.");
			Do(desk, "STAND BY IT (20m)", () => (desk.StandByRecord(id, out string m), m));
			Do(desk, $"CHANGE THE WORDS · ${PlayerDesk.CleanVersionCost:F0} (1h)", () => (desk.ChangeRecord(id, out string m), m));
			Do(desk, "PULL IT (10m)", () => (desk.PullBanned(id, out string m), m));
			}, 6);
		}
	}

	private void DrawTradeSuits(PlayerDesk desk) {
		foreach (var (id, region, title, place) in desk.PiratedRecords.ToList()) {
			Section("COUNTERFEITS");
			OnPaper(Slip("f4efda", "a8322a"), () => {
			Body($"Somebody is pressing “{title}” around {place}.");
			if (desk.FederalCounterfeitLaw) Do(desk, "CALL THE FEDERAL MEN (15m)", () => (desk.CallFederalMen(id, region, out string m), m));
			OfficeButton(desk, $"SUE HIM · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => ActSay(() => (desk.SuePirate(id, region, out string m), m)));
			}, 6);
		}
		foreach (var unit in desk.RivalUnits.ToList()) {
			string who = unit.PersonId;
			Section($"ANOTHER {unit.Act.ToUpperInvariant()}");
			OnPaper(Slip("f4efda", "a8322a"), () => {
			Body($"{unit.Person} has been out under the name since {LocalSceneRoomService.Date(unit.Day).ToHeadlineString()}.");
			if (unit.Sued) Body("It's before a judge.");
			else OfficeButton(desk, $"SUE · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => ActSay(() => (desk.SueUnit(who, out string m), m)));
			}, 6);
		}
	}

	private void DrawCounsel(PlayerDesk desk) {
		Section("WHO DOES YOUR LEGAL WORK");
		OnPaper(Slip("fbf6e6", "8c7a55", 26, 18), () => {
		if (desk.HouseCounsel is { } man) Body($"{man.Name} has the folders. What's over the limit comes to you.");
		else if (desk.OnRetainer) Body($"The attorney is on retainer until {LocalSceneRoomService.Date(desk.Legal.RetainerPaidThrough).ToHeadlineString()}. He reads everything first, and answers when you're out.");
		else Body("You do, or an attorney by the job.");
		if (desk.HouseCounsel != null)
			Choices("Settles without you", PlayerDesk.HouseLimits.Select(v => (v <= 0f ? "NOTHING" : $"${v:N0}", Mathf.IsEqualApprox(v, desk.Legal.HouseLimit), (Action)(() => { desk.SetHouseLimit(v, out string m); Say(m, true); }))));
		if (desk.Legal.Retained) Do(desk, "END THE RETAINER", () => (desk.EndRetainer(out string m), m));
		else if (desk.HouseCounsel == null) OfficeButton(desk, $"PUT THE ATTORNEY ON RETAINER · ${desk.RetainerFee:F0} A MONTH (45m)", () => ActSay(() => (desk.SignRetainer(out string m), m)));
		if (desk.Legal.UnionFundArrears >= 0.01f) {
			Heading("AFM TRUST FUNDS (MPTF / EPF / SPF)");
			Body($"Accrued trust-fund obligations from signed union dates: ${desk.Legal.UnionFundArrears:N2}.");
			Do(desk, $"REMIT UNION FUNDS · ${desk.Legal.UnionFundArrears:N2} (5m)", () => (desk.RemitUnionFunds(out string m), m));
		}
		if (desk.Legal.PlantVaultFrozen.Count > 0) {
			Heading("FROZEN PLANT VAULT");
			Body($"Metal fathers, mothers, and stampers held for arrears: {string.Join(", ", desk.Legal.PlantVaultFrozen.Select(id => $"“{desk.TitleForRecord(id)}”"))}. Reorders are blocked until settled.");
		}
		if (desk.Legal.NoPayolaAffidavits.Count > 0 || desk.CriminalPayolaLaw) {
			Heading("PAYOLA AFFIDAVITS (47 U.S.C. § 508)");
			Body($"Federal § 508 criminal penalties (up to $10,000 / 1 yr) are {(desk.CriminalPayolaLaw ? "in effect" : "not yet in effect")}. Written no-payola affidavits on file: {desk.Legal.NoPayolaAffidavits.Count}.");
		}
		}, 8);
		CrewSlots(desk, "For the legal work", OfficeRole.Legal);
	}
}
