using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What brought organized crime to the office door (PDF p. 29: payola exposure, Fixer schemes, debt/hit single,
/// or Jack Germain's mob-connected promotion network).</summary>
public enum MobVisitKind { UninvitedPartner, MasterBidWarning, DebtCall }

/// <summary>How an organized crime visit ended.</summary>
public enum MobVisitOutcome { Open, Paid, CutIn, MasterHandedOver, Defused, Burned, Cooperated }

/// <summary>One organized crime visit waiting at the office or filed in history.</summary>
public sealed record MobVisit {
	public string Id { get; set; }
	public MobVisitKind Kind { get; set; }
	public string Who { get; set; }
	public int Day { get; set; }
	public int AnswerBy { get; set; }
	public string RecordId { get; set; }
	public float Amount { get; set; }
	public string Trigger { get; set; }
	public MobCause Cause { get; set; }
	public List<MobSaid> Said { get; set; } = new();
	public bool Resolved { get; set; }
	public MobVisitOutcome Outcome { get; set; }
	public string OutcomeText { get; set; }
}

// ============================================================================================
// ORGANIZED CRIME VISITS (1960s Indie Label Operations audit, PDF p. 29).
//
// Strictly state-triggered and player-only (zero global RNG draws; every choice uses keyed hashes).
// Triggers:
//  - Payola exposure >= 0.35 (throwing cash at stations draws notice).
//  - 2+ Fixer off-the-books schemes (HadAWord / TwoSetsOfBooks / NeverSigned).
//  - Delinquent unpaid bill/creditor while holding a hit single (15,000+ sold).
//  - Jack Germain's mob-connected network actively used on the catalog.
//
// Three authentic choices:
//  1. Cut them in / pay tribute (cash, outsider:syndicate writer credit, or master handover).
//  2. Resist (Street / Fixer check; failure burns home-region station rapport, never instant game-over).
//  3. Cooperate with the DA / McClellan Committee (permanently ends syndicate visits, burns mob-connected promo heat).
// ============================================================================================
public partial class PlayerDesk {
	public const float MobPayolaExposureThreshold = 0.35f;
	public const int MobSchemeThreshold = 2;
	public const long MobHitUnits = 15000;
	public const int MobAnswerDays = 14;
	public const int MobCooldownDays = 90;
	public const float MobCutInShare = 0.25f;
	public const string SyndicateWriterId = MechanicalRoyaltyService.OutsiderWriterPrefix + "syndicate";

	private static readonly string[] MobVisitorNames = {
		"Sal Marchetti", "Frankie D'Angelo", "Louie Verna", "Paulie Bellomo", "Vic Santoro", "Artie Giamatti"
	};

	public IReadOnlyList<MobVisit> OpenMobVisits =>
		secretary?.Account?.Legal?.MobVisits?.Where(v => !v.Resolved).OrderBy(v => v.AnswerBy).ToList() ?? new List<MobVisit>();

	public bool HasOpenMobVisit => OpenMobVisits.Count > 0;

	/// <summary>Evaluates real-state syndicate triggers each dawn. Rate-limited to 1 open visit and 90-day cooldown.</summary>
	private void OrganizedCrimeAtDawn() {
		if (Label == null || IsGameOver || Legal.SyndicateReported) return;
		var visits = Legal.MobVisits;

		// Handle unanswered deadlines gently (burn one station's rapport, never an arbitrary game-over).
		foreach (var open in visits.Where(v => !v.Resolved && SceneDay >= v.AnswerBy).ToList())
			ResolveMobUnanswered(open);

		if (visits.Any(v => !v.Resolved)) return;
		int lastDay = visits.Count == 0 ? int.MinValue / 2 : visits.Max(v => v.Day);
		if (SceneDay - lastDay < MobCooldownDays) return;

		if (EvaluateMobTrigger() is not { } trig) return;
		OpenMobVisit(trig.Kind, trig.RecordId, trig.Amount, trig.Trigger, trig.Cause);
	}

	private (MobVisitKind Kind, string RecordId, float Amount, string Trigger, MobCause Cause)? EvaluateMobTrigger() {
		var hottest = ReleasedRecords
			.Where(r => r.baseRecord is { format: ReleaseFormat.Single, playerMasterDealId: null } && !IsMasterOut(r.baseRecord.recordId))
			.OrderByDescending(r => r.totalUnitsSold)
			.ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal)
			.FirstOrDefault();
		string hotId = hottest?.baseRecord?.recordId;

		float exposure = ChartManager.Instance?.PayolaExposure(Label.labelId) ?? 0f;
		if (exposure >= MobPayolaExposureThreshold) {
			float tribute = Money(Math.Max(250f, Math.Min(1200f, 300f + exposure * 600f)));
			return (MobVisitKind.UninvitedPartner, hotId, tribute,
				"Word got around you've been spreading cash to push records on the air, and a quiet partner wants a piece of the action.", MobCause.Payola);
		}
		if (Legal.Schemes.Count >= MobSchemeThreshold) {
			float tribute = Money(Math.Max(250f, Math.Min(1000f, 200f + Legal.Schemes.Count * 120f)));
			return (MobVisitKind.UninvitedPartner, hotId, tribute,
				"Too many off-the-books favors turned heads in town. Someone knows what's in the second ledger and expects a friendly cut.", MobCause.Schemes);
		}
		if (MobDelinquent && hottest != null && hottest.totalUnitsSold >= MobHitUnits) {
			float tribute = Money(Math.Max(300f, Math.Min(1500f, hottest.totalUnitsSold * 0.025f)));
			return (MobVisitKind.DebtCall, hotId, tribute,
				$"They bought word of your overdue paper while “{TitleForRecord(hotId)}” is moving {hottest.totalUnitsSold:N0} copies and want protection money on the run.", MobCause.Debt);
		}
		if (lien?.Holder == LienHolder.Germain && lien.NetworkUses > 0 && !GermainLedgerFrozen && hotId != null) {
			float tribute = Money(Math.Max(350f, Math.Min(1200f, GermainNetworkFee * 1.5f)));
			return (MobVisitKind.MasterBidWarning, hotId, tribute,
				$"Jack Germain's old friends heard there's heat around your catalog and expect a share — or “{TitleForRecord(hotId)}” — before you shop it elsewhere.", MobCause.Germain);
		}
		return null;
	}

	private MobVisit OpenMobVisit(MobVisitKind kind, string recordId, float amount, string trigger, MobCause cause) {
		int idx = (int)(MixedUnit($"{BandLife.WorldSeed}|mob-who|{Label.labelId}|{SceneDay}|{Legal.MobVisits.Count}") * MobVisitorNames.Length) % MobVisitorNames.Length;
		var visit = new MobVisit {
			Id = $"mob|{Legal.MobVisits.Count + 1}|{SceneDay}",
			Kind = kind,
			Who = MobVisitorNames[idx],
			Day = SceneDay,
			AnswerBy = SceneDay + MobAnswerDays,
			RecordId = recordId,
			Amount = Money(amount),
			Trigger = trigger,
			Cause = cause,
			Outcome = MobVisitOutcome.Open
		};
		Legal.MobVisits.Add(visit);
		string head = kind switch {
			MobVisitKind.MasterBidWarning => $"{visit.Who} left a card about your masters",
			MobVisitKind.DebtCall => $"{visit.Who} wants a word about your overdue paper",
			_ => $"{visit.Who} dropped by uninvited"
		};
		string text = $"{visit.Who} sat in the front office for ten minutes. {trigger} Expects an answer by {DayText(visit.AnswerBy)}: STAFF → LEGAL.";
		AddOfficePaper("An uninvited visitor", text);
		Note(text);
		FlagSkipStop(head, EventType.Reminder);
		return visit;
	}

	/// <summary>Exposes trigger evaluation directly for headless verification without waiting on date ticks.</summary>
	internal bool CheckOrganizedCrimeForChecks() {
		int before = Legal.MobVisits.Count;
		OrganizedCrimeAtDawn();
		return Legal.MobVisits.Count > before;
	}

	public CheckRead MobResistRead(MobVisit visit) {
		int street = EffectiveInstinct(ExecutiveVoice.Street);
		int fixer = EffectiveInstinct(ExecutiveVoice.Fixer);
		bool useFixer = fixer > street;
		var read = new CheckRead {
			Voice = useFixer ? ExecutiveVoice.Fixer : ExecutiveVoice.Street,
			Instinct = Math.Max(street, fixer),
			Difficulty = visit.Kind == MobVisitKind.MasterBidWarning ? CheckDifficulty.Challenging : CheckDifficulty.Medium,
			Key = $"{BandLife.WorldSeed}|mob-resist|{Label.labelId}|{visit.Id}"
		};
		if (useFixer && street >= 2) read.Modifiers.Add(("street savvy backs it up", 1));
		if (!useFixer && fixer >= 2) read.Modifiers.Add(("knows how the back rooms work", 1));
		if (Legal.SyndicateCut > 0f) read.Modifiers.Add(("you paid them before", -1));
		// What has been said in the room (PlayerDesk.SyndicateScene.cs).
		if (visit.Said.Contains(MobSaid.OutOfDate)) read.Modifiers.Add(("he came on old news", 2));
		if (visit.Said.Contains(MobSaid.BluffHeld)) read.Modifiers.Add(("he thinks you've been talking", 2));
		if (visit.Said.Contains(MobSaid.BluffCaught)) read.Modifiers.Add(("he caught you lying", -2));
		if (visit.Said.Contains(MobSaid.HaggleLost)) read.Modifiers.Add(("you talked price", -1));
		return read;
	}

	private bool TryMobVisit(string id, int minutes, out MobVisit visit, out string message) {
		visit = Legal.MobVisits.FirstOrDefault(v => v.Id == id && !v.Resolved);
		if (!RequirePhysicalOffice(out message)) return false;
		if (visit == null) { message = "That visitor has already moved on."; return false; }
		if (!DeskSpendMinutes(minutes)) { message = "There isn't time to handle it today."; return false; }
		return true;
	}

	public bool MobCutInAvailable(MobVisit v) =>
		v?.Kind == MobVisitKind.UninvitedPartner && !string.IsNullOrEmpty(v.RecordId) &&
		FindReleasedRecord(v.RecordId)?.baseRecord is { songwriterIds: { Length: > 0 } ids, songwriterShares: { Length: > 0 } shares } &&
		shares.Length == ids.Length && !ids.Contains(SyndicateWriterId);

	/// <summary>Choice 1: Cut them in / pay tribute (cash, outsider:syndicate writer credit, or master handover).</summary>
	public bool AcceptMobVisit(string id, out string message) {
		var open = Legal.MobVisits.FirstOrDefault(v => v.Id == id && !v.Resolved);
		bool willPayCash = open != null && !MobCutInAvailable(open) &&
			!(open.Kind == MobVisitKind.MasterBidWarning && !string.IsNullOrEmpty(open.RecordId) && !IsMasterOut(open.RecordId));
		if (willPayCash && Label.cashReserves < open.Amount) {
			message = $"Paying {open.Who} off takes ${open.Amount:N0}; you're ${open.Amount - Label.cashReserves:N0} short.";
			return false;
		}
		if (!TryMobVisit(id, 30, out var visit, out message)) return false;

		if (visit.Kind == MobVisitKind.UninvitedPartner && !string.IsNullOrEmpty(visit.RecordId) &&
			FindReleasedRecord(visit.RecordId)?.baseRecord is { } rec &&
			ApplySyndicateWriterCutIn(rec)) {
			visit.Resolved = true;
			visit.Outcome = MobVisitOutcome.CutIn;
			visit.OutcomeText = $"Put an outsider credit (25%) for {visit.Who}'s silent partner on “{TitleForRecord(visit.RecordId)}”.";
			Legal.SyndicateCut = Money(Legal.SyndicateCut + visit.Amount);
			BumpHomeStationRapport(0.05f, 1);
			message = visit.OutcomeText;
		} else if (visit.Kind == MobVisitKind.MasterBidWarning && !string.IsNullOrEmpty(visit.RecordId) && !IsMasterOut(visit.RecordId)) {
			visit.Resolved = true;
			visit.Outcome = MobVisitOutcome.MasterHandedOver;
			GiveUpMaster(visit.RecordId);
			Legal.SyndicateCut = Money(Legal.SyndicateCut + visit.Amount);
			visit.OutcomeText = $"Handed over “{TitleForRecord(visit.RecordId)}” to keep {visit.Who}'s friends quiet.";
			message = visit.OutcomeText;
		} else {
			if (Label.cashReserves < visit.Amount) {
				message = $"Paying {visit.Who} off takes ${visit.Amount:N0}; you're ${visit.Amount - Label.cashReserves:N0} short.";
				return false;
			}
			OfficeExpense(visit.Amount);
			visit.Resolved = true;
			visit.Outcome = MobVisitOutcome.Paid;
			Legal.SyndicateCut = Money(Legal.SyndicateCut + visit.Amount);
			BumpHomeStationRapport(0.04f, 1);
			visit.OutcomeText = $"Paid ${visit.Amount:N0} in quiet tribute to {visit.Who}. They'll leave you alone for a while.";
			message = visit.OutcomeText;
		}
		AddOfficePaper("Quiet arrangement", visit.OutcomeText);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Choice 2: Refuse and push back (Street / Fixer check; failure burns home-region rapport).</summary>
	public bool ResistMobVisit(string id, out string message) {
		if (!TryMobVisit(id, 30, out var visit, out message)) return false;
		var read = MobResistRead(visit);
		var (a, b) = CheckDice(read.Key);
		bool ok = CheckPasses(a, b, read.Bonus, (int)read.Difficulty);
		visit.Resolved = true;
		if (ok) {
			visit.Outcome = MobVisitOutcome.Defused;
			visit.OutcomeText = $"You held the line with {visit.Who} and they walked out empty-handed.";
			if (!string.IsNullOrEmpty(visit.RecordId) && ActOf(FindReleasedRecord(visit.RecordId)?.baseRecord?.artistId) is { } act)
				foreach (var m in act.members.Where(m => m.isActive)) m.loyalty = Math.Clamp(m.loyalty + 0.03f, 0f, 1f);
		} else {
			visit.Outcome = MobVisitOutcome.Burned;
			visit.OutcomeText = $"You told {visit.Who} no. Word went around town and two local stations cooled on your records.";
			BumpHomeStationRapport(-0.18f, 2);
		}
		message = visit.OutcomeText;
		AddOfficePaper("Visit refused", visit.OutcomeText);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Choice 3: Cooperate with the District Attorney / McClellan Committee. Ends syndicate visits permanently,
	/// at the cost of burning mob-connected promo relationships.</summary>
	public bool ReportMobVisit(string id, out string message) {
		if (!TryMobVisit(id, 45, out var visit, out message)) return false;
		visit.Resolved = true;
		visit.Outcome = MobVisitOutcome.Cooperated;
		Legal.SyndicateReported = true;
		BumpHomeStationRapport(-0.25f, 2);
		visit.OutcomeText = $"You gave a statement to the District Attorney on {visit.Who}. The syndicate visits stop here, though word burned your mob-connected radio favors.";
		message = visit.OutcomeText;
		AddOfficePaper("Testimony to the District Attorney", visit.OutcomeText);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void ResolveMobUnanswered(MobVisit visit) {
		if (activeMobVisit?.Visit == visit) activeMobVisit = null;
		visit.Resolved = true;
		visit.Outcome = MobVisitOutcome.Burned;
		visit.OutcomeText = $"You never answered {visit.Who}. One local station quietly stopped returning your calls.";
		BumpHomeStationRapport(-0.12f, 1);
		Note(visit.OutcomeText);
	}

	/// <summary>Carves 25% of existing writer shares into an outsider:syndicate credit (reuses MechanicalRoyaltyService).</summary>
	private static bool ApplySyndicateWriterCutIn(Record rec) {
		if (rec == null || rec.songwriterIds == null || rec.songwriterIds.Length == 0) return false;
		if (rec.songwriterIds.Any(id => id == SyndicateWriterId)) return false;
		if (rec.songwriterShares == null || rec.songwriterShares.Length != rec.songwriterIds.Length) return false;

		var ids = rec.songwriterIds.ToList();
		var shares = rec.songwriterShares.Select(s => s * (1f - MobCutInShare)).ToList();
		ids.Add(SyndicateWriterId);
		shares.Add(MobCutInShare);
		rec.songwriterIds = ids.ToArray();
		rec.songwriterShares = shares.ToArray();
		return true;
	}

	private void BumpHomeStationRapport(float delta, int maxStations) {
		if (ChartManager.Instance == null || Label == null) return;
		var homeStations = (ChartManager.Instance.ReporterStationsInRegion(Label.homeRegion) ?? Array.Empty<RadioStation>())
			.Where(s => s?.rt != null)
			.OrderBy(s => MixedUnit($"{BandLife.WorldSeed}|mob-stn|{Label.labelId}|{s.stationId}"))
			.Take(maxStations);
		foreach (var s in homeStations) {
			float cur = s.rt.labelRapport.GetValueOrDefault(Label.labelId, 0f);
			s.rt.labelRapport[Label.labelId] = Math.Clamp(cur + delta, -1f, 1f);
		}
	}
}
