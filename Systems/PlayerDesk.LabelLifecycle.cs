using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Persisted label-lifecycle and shock-event state inside <see cref="LegalBook"/>:
/// - Imprint abandonment / clean corporate vehicle (Fire/Fury → Enjoy)
/// - Hit-boom overexpansion (Vee-Jay 15 → 200 staff)
/// - Partner deadlock
/// - Owner illness / recovery
/// - Song-shark ($96.20) mail-order schemes</summary>
public sealed record LabelLifecycleBook {
	// Imprint abandonment (Fire/Fury -> Enjoy)
	public List<string> AbandonedImprints { get; set; } = new();
	public bool PhoenixSuccessionRisk { get; set; }
	public int LastAbandonDay { get; set; }

	// Hit-boom overexpansion (Vee-Jay 15 -> 200)
	public bool BoomPrompted { get; set; }
	public bool BoomExpansionOpen { get; set; }
	public float BoomMonthlyOverhead { get; set; }
	public int BoomHeadcount { get; set; } = 15;
	public int LastBoomChargeMonth { get; set; }

	// Partner deadlock
	public bool PartnerDeadlockOpen { get; set; }
	public string PartnerDeadlockReason { get; set; }
	public int DeadlockCoolDay { get; set; }
	public bool PartnerBoughtOut { get; set; }

	// Owner illness / recovery
	public bool OwnerIllnessHad { get; set; }
	public bool OwnerIllnessOpen { get; set; }
	public int OwnerRecoveringUntil { get; set; }
	public int OwnerKeyManUntil { get; set; }

	// Song-shark ($96.20) schemes
	public bool SongSharkOpen { get; set; }
	public string SongSharkPitchTitle { get; set; }
	public string SongSharkFirm { get; set; }
	public int SongSharkCount { get; set; }
	public int LastSongSharkDay { get; set; }
	public bool SongSharkExposed { get; set; }
}

// ============================================================================================
// LABEL LIFECYCLE & LATE-STAGE SHOCKS (1960s Indie Label Operations audit):
//  - Imprint abandonment / clean corporate vehicle (Bobby Robinson's Fire/Fury -> Enjoy)
//  - Hit-boom overexpansion (Vee-Jay Records' 15 -> 200 staff swing)
//  - Partner deadlock (freezes buyout/sale/imprint switch until resolved)
//  - Owner illness / recovery (late-era stress crisis with recovery/GM/push-through choices)
//  - Song-shark ($96.20) "poem-to-song" mail-order demo schemes
//
// Strictly player-only, AI-inert, zero global RNG draws (keyed hashes via MixedUnit).
// ============================================================================================
public partial class PlayerDesk {
	public const float AbandonImprintCost = 350f;
	public const float BoomExpandOverhead = 325f;
	public const float BoomSeveranceCost = 200f;
	public const long BoomCatalogUnits = 100_000;
	public const long BoomSingleUnits = 50_000;
	public const float PartnerBuyoutCost = 600f;
	public const float OwnerKeyManCost = 400f;
	public const float SongSharkFee = 96.20f;
	public const int SongSharkMaxCount = 2;
	public const int SongSharkCooldownDays = 180;

	private static readonly string[] SongSharkFirms = {
		"Crown Melody Service (Hollywood)", "Five Star Song Bureau (Tin Pan Alley)",
		"National Lyric Guild (Nashville)", "Golden Hit Press (Chicago)"
	};
	private static readonly string[] SongSharkTitles = {
		"Lonely Highway Tears", "Moonlight On The Diner", "Heartbreak Postal Zone",
		"Shattered Promise Waltz", "Saturday Night Blues No. 9", "Neon Chapel Bells"
	};

	public LabelLifecycleBook Lifecycle => Legal.Lifecycle;
	public bool PartnerDeadlockActive => secretary?.Account?.Legal?.Lifecycle?.PartnerDeadlockOpen == true;
	public bool BoomExpanded => (secretary?.Account?.Legal?.Lifecycle?.BoomMonthlyOverhead ?? 0f) > 0f;
	public bool OwnerRecovering => (secretary?.Account?.Legal?.Lifecycle?.OwnerRecoveringUntil ?? 0) > SceneDay;
	public bool OwnerHasKeyMan => (secretary?.Account?.Legal?.Lifecycle?.OwnerKeyManUntil ?? 0) > SceneDay;

	/// <summary>True when the diskery is tangled enough in liens, creditors, arrears, or open claims that starting a clean
	/// corporate vehicle (Fire/Fury → Enjoy style) is on the table.</summary>
	public bool CanAbandonImprint => Label != null && (
		IrsTaxLienActive || CreditorsActive || UnionFundDelinquent ||
		Legal.Matters.Count(m => Live(m) && !m.Yours) >= 2
	);

	private void LifecycleAtDawn() {
		if (Label == null || IsGameOver) return;
		var lc = Lifecycle;
		GameDate today = LocalSceneRoomService.Date(SceneDay);

		// Monthly hit-boom expanded payroll surcharge (only when expanded).
		int monthKey = today.year * 12 + today.month;
		if (lc.BoomMonthlyOverhead > 0f && lc.LastBoomChargeMonth != monthKey) {
			lc.LastBoomChargeMonth = monthKey;
			Label.cashReserves -= lc.BoomMonthlyOverhead;
			Label.monthlyExpenses += lc.BoomMonthlyOverhead;
			Note($"Expanded diskery payroll (staff {lc.BoomHeadcount}): −${lc.BoomMonthlyOverhead:N0} this month.");
		}

		// 1. Hit-boom overexpansion trigger (Vee-Jay 15 -> 200).
		if (!lc.BoomPrompted) {
			long totalUnits = ReleasedRecords.Sum(r => (long)r.totalUnitsSold);
			long topSingle = ReleasedRecords.Select(r => (long)r.totalUnitsSold).DefaultIfEmpty(0).Max();
			if (totalUnits >= BoomCatalogUnits || topSingle >= BoomSingleUnits) {
				lc.BoomPrompted = true;
				lc.BoomExpansionOpen = true;
				string text = $"Your platters are moving {totalUnits:N0} copies. You can keep the diskery lean at 15 hands or staff up to push the hot streak harder (STAFF → LEGAL).";
				AddOfficePaper("Boom-time expansion", text);
				Note(text);
				FlagDawnPrompt("Hit boom: staff up or stay lean?", EventType.Reminder, "lifecycle_boom");
			}
		}

		// 2. Partner deadlock trigger (real financial stress + low cash).
		if (!lc.PartnerDeadlockOpen && !lc.PartnerBoughtOut && SceneDay >= lc.DeadlockCoolDay && SceneDay - Legal.Since >= 180) {
			bool stressed = lc.BoomMonthlyOverhead > 0f || CreditorsActive || Legal.SyndicateCut > 0f;
			if (stressed && Label.cashReserves < 1500f &&
				MixedUnit($"{BandLife.WorldSeed}|deadlock|{Label.labelId}|{SceneDay / 30}") < 0.25f) {
				lc.PartnerDeadlockOpen = true;
				lc.PartnerDeadlockReason = CreditorsActive
					? "Your silent partner is blocking any sale or fresh imprint while creditors are waiting."
					: "Your partner balked at the cash burn and locked the minute book until you agree on a direction.";
				AddOfficePaper("Partner deadlock", lc.PartnerDeadlockReason);
				Note(lc.PartnerDeadlockReason);
				FlagDawnPrompt("Partner deadlock in the front office", EventType.Reminder, "lifecycle_deadlock");
			}
		}

		// 3. Owner illness / health crisis (late-era stress, once per save).
		if (!lc.OwnerIllnessHad && !lc.OwnerIllnessOpen && SceneDay - Legal.Since >= 1095) {
			int pressure = (CreditorsActive ? 1 : 0) + (IrsTaxLienActive ? 1 : 0) + (lc.BoomMonthlyOverhead > 0f ? 1 : 0) +
				(Legal.Matters.Count(m => Live(m) && !m.Yours) >= 2 ? 1 : 0);
			if (pressure >= 2 && MixedUnit($"{BandLife.WorldSeed}|illness|{Label.labelId}|{SceneDay / 90}") < 0.30f) {
				lc.OwnerIllnessHad = true;
				lc.OwnerIllnessOpen = true;
				string text = "Your doctor ordered you off the switchboard. Running the diskery at full tilt has caught up with you (STAFF → LEGAL).";
				AddOfficePaper("Doctor's orders", text);
				Note(text);
				FlagDawnPrompt("Doctor's orders: step back or push through", EventType.Reminder, "lifecycle_illness");
			}
		}

		// 4. Song-shark ($96.20) mail-order solicitation.
		if (!lc.SongSharkOpen && lc.SongSharkCount < SongSharkMaxCount &&
			ReleasedRecords.Any() && SceneDay - Legal.Since >= 30 &&
			SceneDay - lc.LastSongSharkDay >= SongSharkCooldownDays &&
			MixedUnit($"{BandLife.WorldSeed}|shark|{Label.labelId}|{SceneDay / 60}") < 0.22f) {
			OpenSongSharkOffer();
		}
	}

	private void OpenSongSharkOffer() {
		var lc = Lifecycle;
		int fIdx = (int)(MixedUnit($"{BandLife.WorldSeed}|shark-firm|{Label.labelId}|{lc.SongSharkCount}") * SongSharkFirms.Length) % SongSharkFirms.Length;
		int tIdx = (int)(MixedUnit($"{BandLife.WorldSeed}|shark-title|{Label.labelId}|{lc.SongSharkCount}") * SongSharkTitles.Length) % SongSharkTitles.Length;
		lc.SongSharkOpen = true;
		lc.SongSharkFirm = SongSharkFirms[fIdx];
		lc.SongSharkPitchTitle = SongSharkTitles[tIdx];
		lc.SongSharkCount++;
		lc.LastSongSharkDay = SceneDay;
		string text = $"A glossy mailer from {lc.SongSharkFirm} promises to set lyrics to music and deliver a master of “{lc.SongSharkPitchTitle}” for exactly ${SongSharkFee:F2}.";
		AddOfficePaper("Mail-order song offer", text);
		Note(text);
	}

	internal void RunLifecycleChecksForTest() => LifecycleAtDawn();
	internal void TriggerSongSharkForChecks() => OpenSongSharkOffer();

	// ── 1. Imprint Abandonment / Clean Corporate Vehicle (Fire/Fury → Enjoy) ──────────────────────────

	public string AbandonImprintBlock() {
		if (!CanAbandonImprint) return "Your current imprint isn't burdened enough to walk away from it.";
		if (PartnerDeadlockActive) return "Partner deadlock blocks launching a successor imprint.";
		if (Label.cashReserves < AbandonImprintCost) return $"Filing a clean imprint costs ${AbandonImprintCost:F0}.";
		return null;
	}

	public bool AbandonImprint(string newImprintName, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (AbandonImprintBlock() is { } block) { message = block; return false; }
		if (!DeskSpendMinutes(60)) { message = "There isn't time to file new papers today."; return false; }

		string oldName = Label.labelName;
		string cleanName = string.IsNullOrWhiteSpace(newImprintName) ? $"{oldName} Enjoy" : newImprintName.Trim();
		OfficeExpense(AbandonImprintCost);

		Lifecycle.AbandonedImprints.Add(oldName);
		Lifecycle.LastAbandonDay = SceneDay;
		Lifecycle.PhoenixSuccessionRisk = true;

		// Frozen plant masters stay tied to the abandoned corporate shell.
		int leftBehind = 0;
		foreach (string frozenId in Legal.PlantVaultFrozen.ToList()) {
			if (!IsMasterOut(frozenId)) { GiveUpMaster(frozenId); leftBehind++; }
		}
		Legal.PlantVaultFrozen.Clear();

		// Clear shell burdens: creditors, union arrears, NFTL lien, and open non-criminal claims.
		Legal.Creditors = new();
		Legal.UnionFundArrears = 0f;
		Taxes.LienFiled = false;
		foreach (var m in Legal.Matters.Where(x => Live(x) && !x.Yours && x.Kind != MatterKind.Payola).ToList())
			CloseMatter(m, MatterOutcome.Dropped, $"Corporate shell {oldName} was wound down before judgment.");

		// Real two-sided hit: reputation and home-station rapport drop on starting over.
		Label.labelName = cleanName;
		Label.reputation = Math.Max(0.05f, Label.reputation - 0.20f);
		BumpHomeStationRapport(-0.10f, 3);

		message = $"Shuttered {oldName} and opened clean imprint “{cleanName}” (${AbandonImprintCost:F0}). " +
			$"Reputation took a hit (−0.20){(leftBehind > 0 ? $", {Plural.Of(leftBehind, "frozen master")} stayed with the old shell" : "")}, and successor-liability risk remains open.";
		AddOfficePaper("New imprint filed", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ── 2. Hit-Boom Overexpansion (Vee-Jay 15 → 200) ──────────────────────────────────────────────────

	public bool ExpandForHitBoom(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.BoomExpansionOpen) { message = "There's no expansion decision waiting."; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time today."; return false; }

		Lifecycle.BoomExpansionOpen = false;
		Lifecycle.BoomMonthlyOverhead = BoomExpandOverhead;
		Lifecycle.BoomHeadcount = 120;
		Lifecycle.LastBoomChargeMonth = LocalSceneRoomService.Date(SceneDay).year * 12 + LocalSceneRoomService.Date(SceneDay).month;
		BumpHomeStationRapport(0.08f, 4);
		message = $"Expanded the diskery to {Lifecycle.BoomHeadcount} staff (+${BoomExpandOverhead:N0}/mo overhead) to ride the hit wave. Trade mailings land harder while staffed up.";
		AddOfficePaper("Staff expansion", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool StayLeanOnBoom(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.BoomExpansionOpen) { message = "There's no expansion decision waiting."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time today."; return false; }

		Lifecycle.BoomExpansionOpen = false;
		Lifecycle.BoomHeadcount = 15;
		message = "Kept the diskery lean at 15 hands. Overhead stays low, even if the boom leaves some reach on the table.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool TrimBoomStaff(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!BoomExpanded) { message = "You're already running lean."; return false; }
		if (Label.cashReserves < BoomSeveranceCost) { message = $"Severance runs ${BoomSeveranceCost:F0}."; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time today."; return false; }

		OfficeExpense(BoomSeveranceCost);
		Lifecycle.BoomMonthlyOverhead = 0f;
		Lifecycle.BoomHeadcount = 15;
		Label.reputation = Math.Max(0.05f, Label.reputation - 0.05f);
		message = $"Cut payroll back to 15 hands (${BoomSeveranceCost:F0} severance, −0.05 reputation). Monthly boom surcharge cleared.";
		AddOfficePaper("Payroll trimmed", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ── 3. Partner Deadlock ───────────────────────────────────────────────────────────────────────────

	public CheckRead DeadlockMediateRead() {
		int suit = EffectiveInstinct(ExecutiveVoice.Suit);
		int fixer = EffectiveInstinct(ExecutiveVoice.Fixer);
		return new CheckRead {
			Voice = fixer > suit ? ExecutiveVoice.Fixer : ExecutiveVoice.Suit,
			Instinct = Math.Max(suit, fixer),
			Difficulty = CheckDifficulty.Medium,
			Key = $"{BandLife.WorldSeed}|deadlock-med|{Label.labelId}|{SceneDay}"
		};
	}

	public bool BuyOutPartner(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!PartnerDeadlockActive) { message = "There's no partner deadlock to settle."; return false; }
		if (Label.cashReserves < PartnerBuyoutCost) { message = $"Buying your partner out takes ${PartnerBuyoutCost:F0}."; return false; }
		if (!DeskSpendMinutes(45)) { message = "There isn't time today."; return false; }

		OfficeExpense(PartnerBuyoutCost);
		Lifecycle.PartnerDeadlockOpen = false;
		Lifecycle.PartnerBoughtOut = true;
		message = $"Bought out your partner for ${PartnerBuyoutCost:F0}. You hold the minute book alone from here on.";
		AddOfficePaper("Partner bought out", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool ConcedeToPartner(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!PartnerDeadlockActive) { message = "There's no partner deadlock to settle."; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time today."; return false; }

		Lifecycle.PartnerDeadlockOpen = false;
		Lifecycle.DeadlockCoolDay = SceneDay + 365;
		Lifecycle.BoomMonthlyOverhead = 0f;
		Lifecycle.BoomHeadcount = 15;
		Label.reputation = Math.Max(0.05f, Label.reputation - 0.04f);
		message = "Conceded to your partner's austerity terms: boom payroll cut back, deadlock lifted for a year (−0.04 reputation).";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool MediateDeadlock(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!PartnerDeadlockActive) { message = "There's no partner deadlock to settle."; return false; }
		if (!DeskSpendMinutes(45)) { message = "There isn't time today."; return false; }

		var read = DeadlockMediateRead();
		var (a, b) = CheckDice(read.Key);
		if (CheckPasses(a, b, read.Bonus, (int)read.Difficulty)) {
			Lifecycle.PartnerDeadlockOpen = false;
			Lifecycle.DeadlockCoolDay = SceneDay + 365;
			message = "Talked your partner down at the board table. The deadlock is lifted for the next year.";
		} else {
			BumpHomeStationRapport(-0.05f, 1);
			message = "The meeting ended in a shout. Word leaked to one local station (−0.05 rapport) and the deadlock stands.";
		}
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ── 4. Owner Illness / Recovery ───────────────────────────────────────────────────────────────────

	public bool StepBackForRecovery(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.OwnerIllnessOpen) { message = "There's no health crisis waiting."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time today."; return false; }

		Lifecycle.OwnerIllnessOpen = false;
		Lifecycle.OwnerRecoveringUntil = SceneDay + 90;
		Label.reputation = Math.Max(0.05f, Label.reputation - 0.04f);
		message = "Stepped back on doctor's orders for 90 days. Office staff keeps the doors open (−0.04 standing while you're away).";
		AddOfficePaper("Medical leave", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool HireManagingKeyMan(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.OwnerIllnessOpen) { message = "There's no health crisis waiting."; return false; }
		if (Label.cashReserves < OwnerKeyManCost) { message = $"An interim general manager costs ${OwnerKeyManCost:F0}."; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time today."; return false; }

		OfficeExpense(OwnerKeyManCost);
		Lifecycle.OwnerIllnessOpen = false;
		Lifecycle.OwnerKeyManUntil = SceneDay + 180;
		message = $"Brought in an interim GM for 180 days (${OwnerKeyManCost:F0}). The diskery runs smoothly while you recover.";
		AddOfficePaper("Interim general manager", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool PushThroughIllness(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.OwnerIllnessOpen) { message = "There's no health crisis waiting."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time today."; return false; }

		Lifecycle.OwnerIllnessOpen = false;
		bool heldUp = MixedUnit($"{BandLife.WorldSeed}|illness-push|{Label.labelId}|{SceneDay}") >= 0.45f;
		if (heldUp) {
			Label.reputation = Math.Min(1f, Label.reputation + 0.03f);
			message = "You stayed at the desk and held the diskery together (+0.03 standing).";
		} else {
			Lifecycle.OwnerRecoveringUntil = SceneDay + 120;
			Label.reputation = Math.Max(0.05f, Label.reputation - 0.08f);
			message = "Pushed too hard and landed in bed for 120 days (−0.08 standing).";
		}
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ── 5. Song-Shark ($96.20) Schemes ────────────────────────────────────────────────────────────────

	public bool PaySongShark(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.SongSharkOpen) { message = "No song-shark offer is on the desk."; return false; }
		if (Label.cashReserves < SongSharkFee) { message = $"The mail-order fee is exactly ${SongSharkFee:F2}."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time today."; return false; }

		OfficeExpense(SongSharkFee);
		string firm = Lifecycle.SongSharkFirm ?? "the song bureau";
		string title = Lifecycle.SongSharkPitchTitle ?? "Vanity Demo";
		Lifecycle.SongSharkOpen = false;

		var act = Label.roster?.FirstOrDefault();
		if (act != null) {
			var record = new Record {
				recordId = $"player_{++counter}",
				labelId = Label.labelId,
				title = title,
				artistId = act.artistId,
				artistName = act.stageName,
				format = ReleaseFormat.Single,
				isPlayerOwned = true,
				primaryGenre = act.primaryGenre,
				secondaryGenre = act.secondaryGenre,
				hookStrength = 0.22f,
				productionQuality = 0.20f,
				originality = 0.18f,
				danceability = 0.28f
			};
			masters.Add(new Master { Record = record, ArtistId = act.artistId, SongTitle = title, ProductionCost = SongSharkFee, Cut = LocalSceneRoomService.Date(SceneDay) });
		}

		bool fluke = MixedUnit($"{BandLife.WorldSeed}|shark-fluke|{Label.labelId}|{Lifecycle.SongSharkCount}") < 0.05f;
		if (fluke) {
			Label.reputation = Math.Min(1f, Label.reputation + 0.02f);
			message = $"Paid ${SongSharkFee:F2} to {firm} for “{title}”. The cut is thin, yet a novelty sleeper buzz gave a slight bump (+0.02).";
		} else {
			message = $"Paid ${SongSharkFee:F2} to {firm} for “{title}”. Classic song-shark demo: flat hook, muddy cut, parked in the vault.";
		}
		AddOfficePaper("Song-shark receipt ($96.20)", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool RejectSongShark(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.SongSharkOpen) { message = "No song-shark offer is on the desk."; return false; }
		Lifecycle.SongSharkOpen = false;
		message = $"Tossed the ${SongSharkFee:F2} mailer from {Lifecycle.SongSharkFirm} in the wastebasket.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool ExposeSongShark(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!Lifecycle.SongSharkOpen) { message = "No song-shark offer is on the desk."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time today."; return false; }

		string firm = Lifecycle.SongSharkFirm;
		Lifecycle.SongSharkOpen = false;
		Lifecycle.SongSharkExposed = true;
		Label.reputation = Math.Min(1f, Label.reputation + 0.03f);
		message = $"Forwarded {firm}'s ${SongSharkFee:F2} mailer to the FTC and the trades. Nice credibility bump (+0.03 standing).";
		AddOfficePaper("Song-shark complaint filed", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}
}
