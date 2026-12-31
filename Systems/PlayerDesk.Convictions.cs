using System;
using System.Collections.Generic;
using System.Linq;

public sealed record ConvictionOffer(
	string Id, string Title, ExecutiveVoice Sponsor, GameDate OfferedOn, string SourceRecordId, string SourceRecordTitle, string Evidence = null);

public sealed record ConvictionSingleEvidence(
	string RecordId, string Title, GameDate StreetDate, int ResolveWeek, bool ReachedMarket);

public sealed record ConvictionScar(
	string Id, string Title, GameDate RenouncedOn, GameDate CooldownUntil, string Note);

public enum ConvictionVerdict { Unproven, Vindicated, Contradicted }
public sealed record ConvictionVerdictStamp(int Year, int Quarter, ConvictionVerdict Verdict, string Evidence);
public sealed record ConvictionTrial(string RecordId, string Title, GameDate StreetDate, int ResolveWeek,
	bool Lean, bool ReachedMarket = false, bool Resolved = false, bool Top40Reported = false);
public sealed record ConvictionEvidenceEntry(string Source, GameDate Date, int Count = 1, string Detail = null);

public class ConvictionCardSaveData {
	public ConvictionOffer Offer { get; set; }
	public GameDate? MullingStartedOn { get; set; }
	public GameDate? HeldOn { get; set; }
	public GameDate? ClearingStartedOn { get; set; }
	public List<string> LeanPreparedRecordIds { get; set; } = new();
	public List<ConvictionTrial> Trials { get; set; } = new();
	public List<ConvictionVerdictStamp> Verdicts { get; set; } = new();
	public int TrialFlops { get; set; }
	public string QuarterHit { get; set; }
	public string QuarterFlops { get; set; }
	public int NoveltyDroughtQuarters { get; set; }
	public int LastEvidenceWeek { get; set; } = -1;
	public GameDate? WaitDate { get; set; }
	public int WaitMinutes { get; set; }
	public int ClosedDayWaitBonus { get; set; }
	public GameDate? LastLegworkOn { get; set; }
	public int LegworkPoints { get; set; }
	public int Slot { get; set; } = -1;
	public GameDate? AdoptedOn { get; set; }
	public GameDate? LastDaydreamOn { get; set; }
	public bool NeedsAttention { get; set; }
	// The player has turned this card over at the desk. Until then it waits there face down.
	public bool Revealed { get; set; }
	public bool IsClearing => ClearingStartedOn.HasValue;
	public bool IsHeld => HeldOn.HasValue && !IsClearing;
	public bool IsMulling => MullingStartedOn.HasValue && !HeldOn.HasValue && !IsClearing;
	public GameDate? EarliestHeldOn => MullingStartedOn?.AddDays(PlayerDesk.EarliestMullingDays);
	public ConvictionVerdict Verdict => Verdicts.LastOrDefault()?.Verdict ?? ConvictionVerdict.Unproven;

	public int PointsOn(GameDate date) {
		GameDate? started = ClearingStartedOn ?? MullingStartedOn;
		if (started is not GameDate start) return 0;
		if (IsHeld) return PlayerDesk.ConvictionMullingTarget;
		int elapsed = (new DateTime(date.year, date.month, date.day) - new DateTime(start.year, start.month, start.day)).Days;
		int wait = WaitMinutes / 60;
		int unsettled = WaitDate == date ? wait : Math.Max(0, wait - 1);
		return Math.Clamp(elapsed + ClosedDayWaitBonus + unsettled + LegworkPoints,
			0, IsClearing ? PlayerDesk.ConvictionClearingTarget : PlayerDesk.ConvictionMullingTarget);
	}

	internal void ResetProgress() {
		WaitDate = LastLegworkOn = LastDaydreamOn = null;
		WaitMinutes = ClosedDayWaitBonus = LegworkPoints = 0;
	}

	internal ConvictionCardSaveData Copy() {
		var copy = (ConvictionCardSaveData)MemberwiseClone();
		copy.LeanPreparedRecordIds = new(LeanPreparedRecordIds ?? new());
		copy.Trials = new(Trials ?? new());
		copy.Verdicts = new(Verdicts ?? new());
		return copy;
	}
}

// The inherited fields read the original single-card save. New saves write the Cards collection.
public sealed class ConvictionDrawerSaveData : ConvictionCardSaveData {
	public List<ConvictionCardSaveData> Cards { get; set; } = new();
	public List<ConvictionScar> Scars { get; set; } = new();
	public List<string> UnreadQuarterNews { get; set; } = new();
	public int ConsecutiveFlops { get; set; }
	public List<ConvictionSingleEvidence> PendingSingles { get; set; } = new();
	public ConvictionMarketEvidence Market { get; set; } = new();
	/// <summary>Non-single evidence logs keyed by conviction ID (e.g., clean payola history, British-share tells).</summary>
	public Dictionary<string, List<ConvictionEvidenceEntry>> ExternalEvidence { get; set; } = new(StringComparer.Ordinal);
}

public partial class PlayerDesk {
	public const string ThisTimeForSureId = "this_time_for_sure";
	public const string NeverPayAJockId = "never_pay_a_jock";
	private const int SingleTrialWeeks = 8;
	public const int ConvictionMullingTarget = 24;
	public const int ConvictionClearingTarget = 6;
	internal const int EarliestMullingDays = 14;
	private const int DailyMullingWaitMinutes = 180;
	private ConvictionDrawerSaveData convictionDrawer = new();
	private static GameDate ConvictionDate => TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;

	public int ConvictionSlotCount => Label == null ? 0 : ConvictionSlotsOn(ConvictionDate);
	internal static int ConvictionSlotsOn(GameDate date) => date.year switch {
		>= 1966 => 5,
		>= 1964 => 4,
		>= 1962 => 3,
		_ => 2
	};

	public IEnumerable<ConvictionOffer> ConvictionOffers => convictionDrawer.Cards.Where(c => c.Slot < 0).Select(c => c.Offer);
	/// <summary>Offers already turned over: loose cards that can go in a slot.</summary>
	public IEnumerable<ConvictionOffer> LooseConvictions => convictionDrawer.Cards.Where(c => c.Slot < 0 && c.Revealed).Select(c => c.Offer);
	public ConvictionOffer ConvictionToReveal => convictionDrawer.Cards.Find(c => c.Slot < 0 && !c.Revealed)?.Offer;
	public void RevealConviction(string id) { if (FindConviction(id) is { } card) card.Revealed = true; }
	private string settledConviction;
	/// <summary>The conviction that has just settled, handed over once for the office banner.</summary>
	public string TakeSettledConviction() { string news = settledConviction; settledConviction = null; return news; }
	public IEnumerable<ConvictionCardSaveData> OccupiedConvictions => convictionDrawer.Cards.Where(c => c.Slot >= 0).OrderBy(c => c.Slot);
	public IReadOnlyList<ConvictionScar> ConvictionScars => convictionDrawer.Scars;
	public bool IsMullingConviction => OccupiedConvictions.Any(c => c.IsMulling);
	public bool HasConvictionNews => convictionDrawer.Cards.Any(c => c.NeedsAttention);
	public void ReadConvictionDrawer() {
		foreach (var card in convictionDrawer.Cards) card.NeedsAttention = false;
	}
	public bool IsVoiceSilenced(ExecutiveVoice voice) => voice != ExecutiveVoice.None &&
		OccupiedConvictions.Any(c => c.IsMulling && c.Offer.Sponsor == voice);
	internal bool IsVoicePreoccupied(ExecutiveVoice voice) => IsVoiceSilenced(voice);
	private int HeldConvictionInstinctDelta(ExecutiveVoice voice) =>
		convictionDrawer.Cards.Count(card => card.Slot >= 0 && card.IsHeld && card.Offer.Sponsor == voice);

	private void LogConvictionInstinctShift(ConvictionCardSaveData card, int from, GameDate date, string action) {
		var voice = card.Offer.Sponsor;
		int to = EffectiveInstinct(voice);
		if (from != to) instinctLedger.Add(new InstinctChange {
			Date = date, Voice = voice, From = from, To = to, Why = $"Conviction {action} · {card.Offer.Title}", Temporary = true
		});
	}
	private ConvictionCardSaveData FindConviction(string id) => convictionDrawer.Cards.Find(c => c.Offer.Id == id);
	internal ConvictionCardSaveData ThisTimeCard => FindConviction(ThisTimeForSureId);
	private bool ThisTimeHeld => ThisTimeCard?.IsHeld == true;
	public IReadOnlyList<ConvictionVerdictStamp> ConvictionVerdicts => ThisTimeCard?.Verdicts;
	public ConvictionVerdict CurrentConvictionVerdict => ThisTimeCard?.Verdict ?? ConvictionVerdict.Unproven;
	public int ConvictionPoints(ConvictionCardSaveData card) => card.PointsOn(ConvictionDate);
	public bool CanUseConvictionCounter(string recordId, int quantity) => ThisTimeHeld &&
		CurrentConvictionVerdict != ConvictionVerdict.Contradicted && quantity == PressMinimumOrder &&
		!HasBeenPressed(recordId) && PressingOrderFor(recordId) == null;
	internal static int LeanPressQueueDays(int days, ConvictionVerdict verdict = ConvictionVerdict.Unproven) =>
		Math.Max(1, (int)Math.Ceiling(days * (verdict == ConvictionVerdict.Vindicated ? .7 : .8)));
	internal float ConvictionPlaybackNoiseScale(string masterId) {
		if (string.IsNullOrEmpty(masterId) || !ThisTimeHeld && FindConviction(RoomNeverLiesId)?.IsHeld != true) return 1f;
		Master master = masters.FirstOrDefault(item => item.Record?.masterId == masterId);
		if (master == null) return 1f;
		float lean = ThisTimeHeld && ThisTimeCard.LeanPreparedRecordIds.Contains(master.Record.recordId)
			? CurrentConvictionVerdict == ConvictionVerdict.Contradicted ? 1.375f : 1.25f : 1f;
		return Math.Min(1.60f, lean * StudioDependentNoise(master.ArtistId));
	}

	private void AdvanceConvictionMulling(GameDate date) {
		foreach (var card in OccupiedConvictions.ToArray()) AdvanceConviction(card, date);
	}

	private void AdvanceConviction(ConvictionCardSaveData card, GameDate date) {
		if (!card.IsMulling && !card.IsClearing) return;
		if (card.WaitDate is GameDate waitDate && waitDate < date) {
			card.ClosedDayWaitBonus += Math.Max(0, card.WaitMinutes / 60 - 1);
			card.WaitDate = null;
			card.WaitMinutes = 0;
		}
		if (card.IsClearing) {
			if (date < card.ClearingStartedOn.Value.AddDays(3) || card.PointsOn(date) < ConvictionClearingTarget) return;
			var offer = card.Offer;
			DateTime until = new DateTime(date.year, date.month, date.day).AddYears(1);
			convictionDrawer.Scars.Add(new(offer.Id, offer.Title, date, new GameDate(until.Year, until.Month, until.Day),
				ScarNote(offer)));
			convictionDrawer.Cards.Remove(card);
			if (offer.Id == ThisTimeForSureId) convictionDrawer.ConsecutiveFlops = 0;
			if (offer.Id == PaintedMicrophonesId) ConvictionRepertoire.StaffHits = 0;
			Note($"Cleared {offer.Title} from the drawer. The lesson leaves a scar.");
		} else if (date >= card.EarliestHeldOn.Value && card.PointsOn(date) >= ConvictionMullingTarget) {
			int from = EffectiveInstinct(card.Offer.Sponsor);
			card.HeldOn = date;
			card.NeedsAttention = true;
			LogConvictionInstinctShift(card, from, date, "held");
			Note($"Conviction held: {card.Offer.Title}.");
			settledConviction = $"You’ve settled on “{card.Offer.Title}.” The {card.Offer.Sponsor} is listening again.";
		}
	}

	private static string ScarNote(ConvictionOffer offer) => offer.Id switch {
		WurlitzerId => $"After {offer.SourceRecordTitle}, you stopped assuming the route would carry the next single.",
		GuitarBandsId => $"You set aside the lesson from {offer.SourceRecordTitle}.",
		CutItMonoId => $"After {offer.SourceRecordTitle}, you stopped paying for the same kind of session every time.",
		ThreeMinutesId => $"After {offer.SourceRecordTitle}, you learned to hear a long ending out.",
		MartiniId => $"After {offer.SourceRecordTitle}, you started giving rough voices a second listen.",
		RealFolkId => $"After {offer.SourceRecordTitle}, you quit assuming every strong song sounded best in a quiet room.",
		AllowanceId => $"After {offer.SourceRecordTitle}, you started listening to the people who bought whole albums, too.",
		RoomNeverLiesId => $"After {offer.SourceRecordTitle}, you stopped asking one room to speak for every market.",
		TrunkToTurntableId => $"After {offer.SourceRecordTitle}, you stopped counting on the next town to buy what home bought.",
		PayOohLaId => $"After {offer.SourceRecordTitle}, you started putting postage on the envelopes again.",
		SinglesPayRentId => $"After {offer.SourceRecordTitle}, you finally let the band talk about a whole album.",
		BloodGroovesId => $"After {offer.SourceRecordTitle}, you stopped asking every singer to break a heart.",
		PaintedMicrophonesId => $"After {offer.SourceRecordTitle}, you made room for the singer’s own songs.",
		TwoStepsId => $"After {offer.SourceRecordTitle}, you let the dance floor go quiet.",
		InkOutlastsId => $"After {offer.SourceRecordTitle}, you started asking what the writer wanted to keep.",
		NeverPayAJockId => "You stopped swearing off every envelope and started reading the station calls one by one.",
		_ => $"After {offer.SourceRecordTitle}, you learned to allow time for the next cut."
	};

	private void CreditConvictionWait(int minutes) {
		if (!AtHome || minutes <= 0) return;
		GameDate today = ConvictionDate;
		foreach (var card in OccupiedConvictions.ToArray()) {
			AdvanceConviction(card, today);
			if (!card.IsMulling && !card.IsClearing) continue;
			card.WaitDate = today;
			card.WaitMinutes = Math.Min(DailyMullingWaitMinutes, card.WaitMinutes + minutes);
			if (card.IsMulling && card.LastDaydreamOn != today) {
				card.LastDaydreamOn = today;
				Note(ConvictionDaydream(card.Offer.Id));
			}
			AdvanceConviction(card, today);
		}
	}

	private void CreditLeanConvictionWork(int points, string description) => CreditConvictionWork(ThisTimeForSureId, points, description);
	private void CreditConvictionWork(string id, int points, string description) {
		GameDate today = ConvictionDate;
		if (FindConviction(id) is not { IsMulling: true } card || card.LastLegworkOn == today) return;
		card.LastLegworkOn = today;
		card.LegworkPoints += points;
		Note($"{card.Offer.Title}: +{points} mulling points for {description}.");
		AdvanceConviction(card, today);
	}

	public bool TryMullConviction(string id, int slot = -1) {
		if (Label == null || IsGameOver || FindConviction(id) is not { Slot: < 0 } card) return false;
		var taken = OccupiedConvictions.Select(c => c.Slot).ToHashSet();
		if (slot < 0) slot = Enumerable.Range(0, ConvictionSlotCount).FirstOrDefault(i => !taken.Contains(i), -1);
		if (slot < 0 || slot >= ConvictionSlotCount || taken.Contains(slot)) return false;
		card.Slot = slot;
		card.AdoptedOn = card.MullingStartedOn = ConvictionDate;
		card.NeedsAttention = false;
		card.Revealed = true;
		Changed?.Invoke();
		return true;
	}

	public bool TryPullMullingConviction(string id) {
		if (Label == null || IsGameOver || FindConviction(id) is not { IsMulling: true } card) return false;
		convictionDrawer.Cards[convictionDrawer.Cards.IndexOf(card)] = new() { Offer = card.Offer, Revealed = true };
		Changed?.Invoke();
		return true;
	}

	public bool TryRenounceConviction(string id) {
		if (Label == null || IsGameOver || FindConviction(id) is not { IsHeld: true } card) return false;
		int from = EffectiveInstinct(card.Offer.Sponsor);
		card.ClearingStartedOn = ConvictionDate;
		LogConvictionInstinctShift(card, from, ConvictionDate, "renounced");
		card.ResetProgress();
		Note($"You begin clearing {card.Offer.Title} from the drawer.");
		Changed?.Invoke();
		return true;
	}

	private bool CanEarnConviction(string id, GameDate date) => FindConviction(id) == null &&
		!convictionDrawer.Scars.Any(s => s.Id == id && date < s.CooldownUntil);

	private void OfferConviction(ConvictionOffer offer, string receipt) {
		convictionDrawer.Cards.Add(new() { Offer = offer with { Evidence = receipt }, NeedsAttention = true });
		Note(receipt);
	}

	private static readonly HashSet<string> ExternalConvictionIds = new(StringComparer.Ordinal) {
		NeverPayAJockId
	};

	/// <summary>True when a conviction is evaluated from world/behavioral evidence rather than a single's 8-week trial.</summary>
	public static bool IsExternalConviction(string id) => id != null && ExternalConvictionIds.Contains(id);

	/// <summary>Records a piece of non-single evidence for a conviction (e.g. clean payola history or British-share tells).</summary>
	public void RecordConvictionEvidence(string convictionId, string source, string detail = null, int count = 1, GameDate? onDate = null) {
		if (string.IsNullOrWhiteSpace(convictionId) || string.IsNullOrWhiteSpace(source)) return;
		convictionDrawer.ExternalEvidence ??= new(StringComparer.Ordinal);
		if (!convictionDrawer.ExternalEvidence.TryGetValue(convictionId, out var list)) {
			list = new();
			convictionDrawer.ExternalEvidence[convictionId] = list;
		}
		GameDate date = onDate ?? ConvictionDate;
		if (list.Any(e => string.Equals(e.Source, source, StringComparison.Ordinal) && e.Date == date)) return;
		list.Add(new ConvictionEvidenceEntry(source, date, Math.Max(1, count), detail));
	}

	/// <summary>Returns the recorded non-single evidence entries for a conviction ID.</summary>
	public IReadOnlyList<ConvictionEvidenceEntry> ConvictionEvidenceFor(string convictionId) =>
		convictionId != null && convictionDrawer.ExternalEvidence != null &&
		convictionDrawer.ExternalEvidence.TryGetValue(convictionId, out var list)
			? list : Array.Empty<ConvictionEvidenceEntry>();

	/// <summary>Offers a conviction grounded in world/behavioral evidence without requiring a released-single trial.</summary>
	public bool OfferDirectConviction(string id, string title, ExecutiveVoice sponsor, string sourceId, string sourceTitle,
		string receipt, GameDate? onDate = null) {
		if (Label == null || IsGameOver || string.IsNullOrWhiteSpace(id)) return false;
		GameDate date = onDate ?? ConvictionDate;
		if (!CanEarnConviction(id, date)) return false;
		ExternalConvictionIds.Add(id);
		OfferConviction(new ConvictionOffer(id, title, sponsor, date, sourceId, sourceTitle), receipt);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Directly stamps a verdict on a held non-single conviction card (no ConvictionTrial required).</summary>
	public bool ResolveExternalConvictionVerdict(string id, ConvictionVerdict verdict, string evidence, GameDate? onDate = null) {
		if (Label == null || IsGameOver || FindConviction(id) is not { IsHeld: true } card) return false;
		GameDate date = onDate ?? ConvictionDate;
		int quarter = (date.month - 1) / 3 + 1;
		if (card.Verdicts.Any(v => v.Year == date.year && v.Quarter == quarter && v.Verdict == verdict)) return false;
		StampConviction(card, date.year, quarter, verdict, evidence);
		Changed?.Invoke();
		return true;
	}

	private void TrackConvictionSingle(Record record, GameDate date, int currentWeek) {
		if (record.format == ReleaseFormat.Single && ThisTimeCard is { Slot: >= 0, IsClearing: false } card &&
			!card.Trials.Any(single => single.RecordId == record.recordId))
			card.Trials.Add(new(record.recordId, record.title, date, currentWeek + SingleTrialWeeks,
				card.LeanPreparedRecordIds.Contains(record.recordId)));
		if (ThisTimeCard != null || record.format != ReleaseFormat.Single ||
			convictionDrawer.PendingSingles.Any(single => single.RecordId == record.recordId)) return;
		convictionDrawer.PendingSingles.Add(new(record.recordId, record.title, date, currentWeek + SingleTrialWeeks, false));
	}

	internal void ReadConvictionChartWeek(ChartManager charts, GameDate date) {
		if (Label == null || IsGameOver) return;
		ReadGoldInstinctChartWeek(charts, date);
		int week = charts.GetCurrentChartWeek();
		ReadConvictionMarketWeek(charts, date, week);
		ReadConvictionTrials(week, charts.GetRecordRuntimeData);
		if (convictionDrawer.PendingSingles.Count == 0) return;
		var pending = convictionDrawer.PendingSingles;
		for (int i = 0; i < pending.Count; i++) {
			ConvictionSingleEvidence single = pending[i];
			if (single.ReachedMarket || week > single.ResolveWeek) continue;
			RecordRuntimeData record = charts.GetRecordRuntimeData(single.RecordId);
			if (record != null && (record.peakPosition is > 0 and <= 100 || record.regionalData.Values.Any(
				region => region.breakoutStage >= RegionalBreakoutStage.LocalTraction)))
				pending[i] = single with { ReachedMarket = true };
		}

		foreach (ConvictionSingleEvidence single in pending.OrderBy(single => single.StreetDate).ThenBy(single => single.RecordId, StringComparer.Ordinal).ToArray()) {
			if (single.ResolveWeek > week) break;
			pending.Remove(single);
			convictionDrawer.ConsecutiveFlops = single.ReachedMarket ? 0 : convictionDrawer.ConsecutiveFlops + 1;
			if (convictionDrawer.ConsecutiveFlops < 3 || !CanEarnConviction(ThisTimeForSureId, date)) continue;
			OfferConviction(new(ThisTimeForSureId, "This Time For Sure", ExecutiveVoice.Fixer, date, single.RecordId, single.Title),
				$"The Fixer offers a conviction: This Time For Sure. \"{single.Title}\" makes three singles in a row without a Hot 100 entry or local traction in their first eight weeks.");
			pending.Clear();
			break;
		}
	}

	internal void ReadConvictionTrials(int week, Func<string, RecordRuntimeData> lookup) {
		if (ThisTimeCard is not { Slot: >= 0, IsClearing: false } card || week <= card.LastEvidenceWeek) return;
		card.LastEvidenceWeek = week;
		var trials = card.Trials;
		for (int i = 0; i < trials.Count; i++) {
			var trial = trials[i];
			var record = lookup(trial.RecordId);
			if (record == null) continue;
			bool market = record.peakPosition is > 0 and <= 100 || (record.regionalData?.Values.Any(
				region => region.breakoutStage >= RegionalBreakoutStage.LocalTraction) ?? false);
			if (!trial.Resolved && week <= trial.ResolveWeek && market) trial = trial with { ReachedMarket = true };
			if (trial.Lean && !trial.Top40Reported && record.peakPosition is > 0 and <= 40) {
				card.QuarterHit = trial.Title;
				trial = trial with { Top40Reported = true };
			}
			trials[i] = trial;
		}
		foreach (var trial in trials.Where(t => !t.Resolved && t.ResolveWeek <= week)
			.OrderBy(t => t.StreetDate).ThenBy(t => t.RecordId, StringComparer.Ordinal).ToArray()) {
			int i = trials.FindIndex(t => t.RecordId == trial.RecordId);
			trials[i] = trial with { Resolved = true };
			card.TrialFlops = trial.ReachedMarket ? 0 : card.TrialFlops + 1;
			if (card.TrialFlops >= 2) card.QuarterFlops = trial.Title;
		}
	}

	internal void CloseConvictionQuarter(GameDate newQuarter) {
		if (newQuarter.month is not (1 or 4 or 7 or 10) || newQuarter.day != 1) return;
		GameDate end = newQuarter.AddDays(-1);
		int quarter = (end.month - 1) / 3 + 1;
		foreach (var card in OccupiedConvictions.Where(c => c.IsHeld && c.HeldOn <= end &&
			!c.Verdicts.Any(v => v.Year == end.year && v.Quarter == quarter))) {
			if (card.Offer.Id == NeverPayAJockId) {
				bool paid = HasPlayerPaidPayolaSince(card.HeldOn.Value);
				StampConviction(card, end.year, quarter,
					paid ? ConvictionVerdict.Contradicted : ConvictionVerdict.Vindicated,
					paid ? "Payola money moved across your books this quarter." : "No payola arrangements touched your books this quarter.");
				continue;
			}
			if (IsExternalConviction(card.Offer.Id)) continue;
			if (card.Offer.Id != ThisTimeForSureId) {
				var reading = ReadMarketVerdict(card, end);
				StampConviction(card, end.year, quarter, reading.Verdict, reading.Evidence);
				continue;
			}
			var verdict = card.QuarterFlops != null ? ConvictionVerdict.Contradicted :
				card.QuarterHit != null ? ConvictionVerdict.Vindicated : ConvictionVerdict.Unproven;
			int pending = card.Trials.Count(t => !t.Resolved);
			string evidence = verdict switch {
				ConvictionVerdict.Contradicted => $"Two consecutive singles resolved as flops since adoption, most recently \"{card.QuarterFlops}\".",
				ConvictionVerdict.Vindicated => $"Lean-prepared \"{card.QuarterHit}\" reached the Top 40 since adoption.",
				_ => $"No qualifying lean Top 40 or fresh two-flop streak this quarter; {pending} single(s) await their eight-week result."
			};

			StampConviction(card, end.year, quarter, verdict, evidence);
		}
		if (ThisTimeCard is { } thisTime) thisTime.QuarterHit = thisTime.QuarterFlops = null;
		convictionDrawer.Market.QuarterWeeks.RemoveAll(w => w.Date <= end);
		ConvictionRepertoire.PublishingWeeks.RemoveAll(w => w.Date <= end);
		ConvictionRepertoire.PublishingDisputes.RemoveAll(dispute => dispute.Date <= end);
	}

	private void StampConviction(ConvictionCardSaveData card, int year, int quarter, ConvictionVerdict verdict, string evidence) {
		card.NeedsAttention |= card.Verdict != verdict || card.Verdicts.Count == 0;
		card.Verdicts.Add(new(year, quarter, verdict, evidence));
		string result = $"{card.Offer.Title}: {verdict}. {evidence}";
		convictionDrawer.UnreadQuarterNews.Add($"QUARTERLY CONVICTION — {result}");
		Note($"The trades mark {result}");
	}

	internal ConvictionDrawerSaveData CaptureConvictionDrawer() => new() {
		Cards = convictionDrawer.Cards.Select(c => c.Copy()).ToList(),
		Scars = new(convictionDrawer.Scars),
		UnreadQuarterNews = new(convictionDrawer.UnreadQuarterNews),
		ConsecutiveFlops = convictionDrawer.ConsecutiveFlops,
		PendingSingles = new(convictionDrawer.PendingSingles),
		Market = convictionDrawer.Market.Copy(),
		ExternalEvidence = (convictionDrawer.ExternalEvidence ?? new(StringComparer.Ordinal))
			.ToDictionary(kv => kv.Key, kv => new List<ConvictionEvidenceEntry>(kv.Value), StringComparer.Ordinal)
	};

	private void RestoreConvictionDrawer(ConvictionDrawerSaveData saved) {
		convictionDrawer = new();
		settledConviction = null;
		if (saved == null) return;
		convictionDrawer.Cards.AddRange((saved.Cards ?? new()).Where(c => c?.Offer != null).Select(c => c.Copy()));
		if (saved.Offer != null && FindConviction(saved.Offer.Id) == null) {
			ConvictionCardSaveData legacy = saved.Copy();
			legacy.Slot = legacy.MullingStartedOn.HasValue ? 0 : -1;
			legacy.AdoptedOn = legacy.HeldOn ?? legacy.MullingStartedOn;
			convictionDrawer.Cards.Add(legacy);
		}
		convictionDrawer.Scars = new(saved.Scars ?? new());
		convictionDrawer.UnreadQuarterNews = new(saved.UnreadQuarterNews ?? new());
		convictionDrawer.PendingSingles = new(saved.PendingSingles ?? new());
		convictionDrawer.ConsecutiveFlops = saved.ConsecutiveFlops;
		convictionDrawer.Market = saved.Market?.Copy() ?? new();
		convictionDrawer.ExternalEvidence = (saved.ExternalEvidence ?? new(StringComparer.Ordinal))
			.ToDictionary(kv => kv.Key, kv => new List<ConvictionEvidenceEntry>(kv.Value ?? new()), StringComparer.Ordinal);
		foreach (string id in convictionDrawer.ExternalEvidence.Keys) ExternalConvictionIds.Add(id);
	}
}
