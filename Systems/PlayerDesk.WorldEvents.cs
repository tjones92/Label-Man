using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A live or resolved world-event card (newspaper slip or notecard) delivered to the player's desk.</summary>
public sealed class WorldEventRecord {
	public string Id { get; set; }
	public string Title { get; set; }
	public string Sender { get; set; }
	public string Body { get; set; }
	public string SlipVerbs { get; set; }
	public WorldEventSize Size { get; set; }
	public WorldEventChannel Channel { get; set; }
	public int ArrivedDay { get; set; }
	public bool IsNewspaperSlip { get; set; }
	public bool IsNotecard { get; set; }
	public bool Resolved { get; set; }
	public string ChosenId { get; set; }
	public string ResolutionNote { get; set; }
	public List<WorldEventChoice> Choices { get; set; } = new();
	public Dictionary<string, string> Tokens { get; set; } = new(StringComparer.Ordinal);

	public WorldEventRecord Copy() => new() {
		Id = Id,
		Title = Title,
		Sender = Sender,
		Body = Body,
		SlipVerbs = SlipVerbs,
		Size = Size,
		Channel = Channel,
		ArrivedDay = ArrivedDay,
		IsNewspaperSlip = IsNewspaperSlip,
		IsNotecard = IsNotecard,
		Resolved = Resolved,
		ChosenId = ChosenId,
		ResolutionNote = ResolutionNote,
		Choices = new List<WorldEventChoice>(Choices ?? new()),
		Tokens = new Dictionary<string, string>(Tokens ?? new(), StringComparer.Ordinal)
	};
}

/// <summary>A fired trigger record storing the exact entity IDs that tripped it.</summary>
public sealed record WorldEventTriggerRecord(
	string EventId,
	WorldEventTriggerKind Trigger,
	GameDate Date,
	string EntityId,
	string EntityTitle,
	string LabelId,
	string LabelName,
	string SecondaryId = null,
	string SecondaryName = null);

/// <summary>A skip-stop deferred to a later morning by the priority arbiter.</summary>
public sealed record DeferredSkipStop(
	string Title,
	EventType EventType,
	SkipStopPriority Priority,
	int TargetDay,
	string SourceId = null);

/// <summary>Persisted world-events state inside <see cref="PlayerSaveData"/>. Strictly player-only; AI runs stay untouched.</summary>
public sealed class WorldEventsSaveData {
	public HashSet<string> SeenIds { get; set; } = new(StringComparer.Ordinal);
	public Dictionary<string, string> Answers { get; set; } = new(StringComparer.Ordinal);
	public Dictionary<string, GameDate> ActiveSituations { get; set; } = new(StringComparer.Ordinal);
	public List<WorldEventRecord> Records { get; set; } = new();
	public List<WorldEventTriggerRecord> FiredTriggers { get; set; } = new();
	public List<DeferredSkipStop> DeferredStops { get; set; } = new();

	// E1: 1960 payola situation and election bet / portrait state (plants E2's 22 Nov 1963 scene)
	public bool PayolaEverPaid { get; set; }
	public GameDate? LastPayolaDate { get; set; }
	public bool PayolaStoppedPaying { get; set; }
	public bool PayolaLedgerTidied { get; set; }
	public bool PayolaLawNoticed { get; set; }
	public string PayolaVisitStationId { get; set; }
	public string PayolaVisitJockName { get; set; }

	public string PortraitOnWall { get; set; }
	public int ElectionBetSide { get; set; } // 0 = none, 1 = Kennedy, 2 = Nixon
	public float ElectionBetAmount { get; set; }
	public bool ElectionBetSettled { get; set; }

	// E2: November 1963 + shared Outcry reports
	public bool JfkRadioSolemn { get; set; }
	public bool HeldMourningRelease { get; set; }
	public List<OutcryReport> Outcries { get; set; } = new();

	// E3: Personal-event deck pacing and memories
	public int LastDeckCardDay { get; set; } = -999;
	public int DeckCardsShown { get; set; }
	public List<string> DeckMemories { get; set; } = new();

	// E4: December 1969 draft lottery draws keyed by personId
	public Dictionary<string, int> LotteryNumbers { get; set; } = new(StringComparer.Ordinal);

	// E6: 1964-1969 choices remembered for the December sitting / epilogue
	public string ExcisePriceChoice { get; set; }
	public string Apollo11WatchSpot { get; set; }

	// E3: Active 14-day pop-culture topical window for rush acetate cutting
	public TopicalWindow TopicalWindow { get; set; }

	// Buyouts: active or most recent Major suitor contest
	public SuitorState Suitor { get; set; }

	public WorldEventsSaveData Copy() => new() {
		SeenIds = new HashSet<string>(SeenIds ?? new(), StringComparer.Ordinal),
		Answers = new Dictionary<string, string>(Answers ?? new(), StringComparer.Ordinal),
		ActiveSituations = new Dictionary<string, GameDate>(ActiveSituations ?? new(), StringComparer.Ordinal),
		Records = (Records ?? new()).Where(r => r != null).Select(r => r.Copy()).ToList(),
		FiredTriggers = new List<WorldEventTriggerRecord>(FiredTriggers ?? new()),
		DeferredStops = new List<DeferredSkipStop>(DeferredStops ?? new()),
		PayolaEverPaid = PayolaEverPaid,
		LastPayolaDate = LastPayolaDate,
		PayolaStoppedPaying = PayolaStoppedPaying,
		PayolaLedgerTidied = PayolaLedgerTidied,
		PayolaLawNoticed = PayolaLawNoticed,
		PayolaVisitStationId = PayolaVisitStationId,
		PayolaVisitJockName = PayolaVisitJockName,
		PortraitOnWall = PortraitOnWall,
		ElectionBetSide = ElectionBetSide,
		ElectionBetAmount = ElectionBetAmount,
		ElectionBetSettled = ElectionBetSettled,
		JfkRadioSolemn = JfkRadioSolemn,
		HeldMourningRelease = HeldMourningRelease,
		Outcries = (Outcries ?? new()).Where(o => o != null).Select(o => o.Copy()).ToList(),
		LastDeckCardDay = LastDeckCardDay,
		DeckCardsShown = DeckCardsShown,
		DeckMemories = new List<string>(DeckMemories ?? new()),
		LotteryNumbers = new Dictionary<string, int>(LotteryNumbers ?? new(), StringComparer.Ordinal),
		ExcisePriceChoice = ExcisePriceChoice,
		Apollo11WatchSpot = Apollo11WatchSpot,
		TopicalWindow = TopicalWindow?.Copy(),
		Suitor = Suitor?.Copy()
	};
}

// ============================================================================================
// WORLD EVENTS (SimTools/WorldEventsDirective.md, E0 + E1).
//
// Player-only layer:
//  - Dated table lookup (Data/WorldEvents.cs), morning paper headlines, newspaper slips, notecards.
//  - Priority arbiter for calendar skip stops: SetPiece > Visit > DawnPrompt > Operational;
//    Headline never stops a skip; deferred stops replay on the following morning.
//  - Trigger bus listening to ChartManager (OnRecordEnteredChart, OnRecordHitNumberOne) and
//    CompetitorManager (OnDistributionDealEvent for Absorb).
//  - E1 (1960): Payola hearings (Feb) -> jock visit (Mar) -> federal misdemeanour law (13 Sep),
//    plus Election Night (8 Nov) bet and the holder's portrait (planted for E2's 22 Nov 1963).
//
// Strictly player-only: every handler no-ops when Label == null || IsGameOver. Zero global RNG.
// ============================================================================================
public partial class PlayerDesk {
	private WorldEventsSaveData worldEvents = new();
	private bool worldEventTriggersAttached;
	private bool worldEventChartTriggersAttached;
	private bool worldEventDealTriggersAttached;

	// Live morning stop queue read by ProbeSkipStop(). Priority arbiter decides what stops today vs defers.
	private readonly List<(string Title, EventType Type, SkipStopPriority Priority, string SourceId)> skipStopEntries = new();

	// ── Read-only public surface ─────────────────────────────────────────────────────────────────────

	public IReadOnlyList<WorldEventRecord> PendingWorldEvents =>
		worldEvents.Records.Where(r => !r.Resolved).OrderByDescending(r => r.ArrivedDay).ToList();

	public IReadOnlyList<WorldEventRecord> WorldEventHistory => worldEvents.Records;
	public IReadOnlyList<WorldEventTriggerRecord> WorldEventTriggers => worldEvents.FiredTriggers;
	public IReadOnlyList<DeferredSkipStop> DeferredSkipStops => worldEvents.DeferredStops;
	public IReadOnlyCollection<string> ActiveWorldSituations => worldEvents.ActiveSituations.Keys;
	public string HolderPortraitOnWall => worldEvents.PortraitOnWall;
	public bool IsPayolaHearingsSituationActive => worldEvents.ActiveSituations.ContainsKey(WorldEvents.PayolaHearings1960Id);
	public bool IsRnBChartGapActive => worldEvents.ActiveSituations.ContainsKey(WorldEvents.RnbChartVanishes1963Id);
	public bool IsRnBChartAvailableOn(GameDate date) => !TradeCharts.RnBListSuspended(date);
	public IReadOnlyDictionary<string, int> DraftLotteryNumbers => worldEvents.LotteryNumbers;
	public string ExcisePriceChoice => worldEvents.ExcisePriceChoice;
	public string Apollo11WatchSpot => worldEvents.Apollo11WatchSpot;
	public bool PayolaLawActiveOn(GameDate date) => PayolaLedger.IsFederalPayolaLawActive(date.year, date.month, date.day);
	public bool JfkRadioSolemn => worldEvents.JfkRadioSolemn;
	public bool HeldMourningRelease => worldEvents.HeldMourningRelease;
	public IReadOnlyList<OutcryReport> OutcryReports => worldEvents.Outcries;
	public int DeckCardsShown => worldEvents.DeckCardsShown;
	public IReadOnlyList<string> DeckMemories => worldEvents.DeckMemories;
	public bool HasSeenWorldEvent(string eventId) => eventId != null && worldEvents.SeenIds.Contains(eventId);
	public string WorldEventAnswer(string eventId) =>
		eventId != null && worldEvents.Answers.TryGetValue(eventId, out string choice) ? choice : null;

	public bool HasPlayerEverPaidPayola() =>
		worldEvents.PayolaEverPaid ||
		(Label != null && ChartManager.Instance?.PayolaActions.Any(a => a.labelId == Label.labelId) == true) ||
		(Label != null && (ChartManager.Instance?.PayolaExposure(Label.labelId) ?? 0f) > 0.005f);

	public bool HasPlayerPaidPayolaSince(GameDate since) =>
		(worldEvents.LastPayolaDate is GameDate last && last >= since) ||
		(Label != null && ChartManager.Instance?.PayolaActions.Any(a => a.labelId == Label.labelId && !a.exposed) == true);

	internal void MarkPlayerPayolaPlaced(GameDate? onDate = null) {
		worldEvents.PayolaEverPaid = true;
		worldEvents.LastPayolaDate = onDate ?? TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
	}

	// ── Save / Restore ───────────────────────────────────────────────────────────────────────────────

	internal WorldEventsSaveData CaptureWorldEvents() => worldEvents.Copy();

	private void RestoreWorldEvents(WorldEventsSaveData saved) {
		worldEvents = saved?.Copy() ?? new WorldEventsSaveData();
		skipStopEntries.Clear();
	}

	// ── Trigger Bus ──────────────────────────────────────────────────────────────────────────────────

	private void AttachWorldEventTriggers() {
		AttachServiceDeathTrigger();
		if (!worldEventChartTriggersAttached && ChartManager.Instance != null) {
			ChartManager.Instance.OnRecordEnteredChart += OnWorldEventRecordEnteredChart;
			ChartManager.Instance.OnRecordHitNumberOne += OnWorldEventRecordHitNumberOne;
			worldEventChartTriggersAttached = true;
		}
		if (!worldEventDealTriggersAttached && CompetitorManager.Instance != null) {
			CompetitorManager.Instance.OnDistributionDealEvent += OnWorldEventDistributionDeal;
			worldEventDealTriggersAttached = true;
		}
		worldEventTriggersAttached = worldEventChartTriggersAttached && worldEventDealTriggersAttached;
	}

	private void DetachWorldEventTriggers() {
		DetachServiceDeathTrigger();
		if (worldEventChartTriggersAttached && ChartManager.Instance != null) {
			ChartManager.Instance.OnRecordEnteredChart -= OnWorldEventRecordEnteredChart;
			ChartManager.Instance.OnRecordHitNumberOne -= OnWorldEventRecordHitNumberOne;
		}
		if (worldEventDealTriggersAttached && CompetitorManager.Instance != null) {
			CompetitorManager.Instance.OnDistributionDealEvent -= OnWorldEventDistributionDeal;
		}
		worldEventChartTriggersAttached = false;
		worldEventDealTriggersAttached = false;
		worldEventTriggersAttached = false;
	}

	private void OnWorldEventRecordEnteredChart(RecordRuntimeData record) {
		if (Label == null || IsGameOver || record?.baseRecord == null) return;
		if (!worldEvents.FiredTriggers.Any(t => t.Trigger == WorldEventTriggerKind.RecordEnteredChart && t.EntityId == record.baseRecord.recordId)) {
			// Record only British or player debuts so the trigger log stays tight and useful.
			bool interesting = record.baseRecord.isPlayerOwned || IsBritishGenre(record.baseRecord.primaryGenre);
			if (!interesting) return;
			worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
				"chart_entry_" + record.baseRecord.recordId,
				WorldEventTriggerKind.RecordEnteredChart,
				CurrentWorldEventDate,
				record.baseRecord.recordId,
				record.baseRecord.title,
				record.baseRecord.labelId,
				ChartManager.Instance?.GetLabelById(record.baseRecord.labelId)?.labelName));
		}
	}

	private void OnWorldEventRecordHitNumberOne(RecordRuntimeData record) {
		if (Label == null || IsGameOver || record?.baseRecord == null) return;
		GameDate today = CurrentWorldEventDate;
		string labelName = ChartManager.Instance?.GetLabelById(record.baseRecord.labelId)?.labelName;
		worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
			"no1_" + record.baseRecord.recordId,
			WorldEventTriggerKind.RecordHitNumberOne,
			today,
			record.baseRecord.recordId,
			record.baseRecord.title,
			record.baseRecord.labelId,
			labelName,
			record.baseRecord.artistId,
			record.baseRecord.artistName));

		if (IsBritishGenre(record.baseRecord.primaryGenre) && !HasSeenWorldEvent(WorldEvents.BritishFirstNo1Id)) {
			worldEvents.SeenIds.Add(WorldEvents.BritishFirstNo1Id);
			var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
				["title"] = record.baseRecord.title ?? "a British single",
				["act"] = record.baseRecord.artistName ?? "a British act",
				["label"] = labelName ?? "a rival"
			};
			worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
				WorldEvents.BritishFirstNo1Id,
				WorldEventTriggerKind.RecordHitNumberOne,
				today,
				record.baseRecord.recordId,
				record.baseRecord.title,
				record.baseRecord.labelId,
				labelName,
				record.baseRecord.artistId,
				record.baseRecord.artistName));
			RecordConvictionEvidence("british_wave_coming", $"first_no1:{record.baseRecord.recordId}",
				$"\"{tokens["title"]}\" by {tokens["act"]} hit No. 1.", 1, today);
			string line = $"\"{tokens["title"]}\" by {tokens["act"]} topped the Hot 100.";
			tradeNews.Add(line);
			Note(line);
		}
	}

	private void OnWorldEventDistributionDeal(DistributionDealTelemetry deal) {
		if (Label == null || IsGameOver || deal.resolution != DealResolution.Absorb) return;
		GameDate today = CurrentWorldEventDate;
		string clientName = string.IsNullOrWhiteSpace(deal.clientName) ? deal.clientId : deal.clientName;
		string majorName = string.IsNullOrWhiteSpace(deal.distributorName) ? deal.distributorId : deal.distributorName;

		worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
			WorldEvents.FirstMajorBuyoutId + "_" + (deal.clientId ?? "unknown"),
			WorldEventTriggerKind.DistributionAbsorb,
			today,
			deal.clientId,
			clientName,
			deal.distributorId,
			majorName));

		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["major"] = majorName ?? "A major",
			["label"] = clientName ?? "an independent"
		};

		if (!HasSeenWorldEvent(WorldEvents.FirstMajorBuyoutId)) {
			DeliverWorldEvent(WorldEvents.Find(WorldEvents.FirstMajorBuyoutId), tokens);
			return;
		}

		// Several absorptions within a year turn the trend into a Buyout Wave situation.
		int recentAbsorbs = worldEvents.FiredTriggers.Count(t =>
			t.Trigger == WorldEventTriggerKind.DistributionAbsorb && Math.Abs(DaysBetween(t.Date, today)) <= 365);
		if (recentAbsorbs >= 3 && !HasSeenWorldEvent(WorldEvents.BuyoutWaveId)) {
			worldEvents.ActiveSituations[WorldEvents.BuyoutWaveId] = today;
			DeliverWorldEvent(WorldEvents.Find(WorldEvents.BuyoutWaveId), tokens);
		}
	}

	internal void EmitCoverReleasedTrigger(Record cover, Record original) {
		if (Label == null || IsGameOver || cover == null) return;
		worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
			"cover_" + cover.recordId,
			WorldEventTriggerKind.CoverReleased,
			CurrentWorldEventDate,
			cover.recordId,
			cover.title,
			cover.labelId,
			ChartManager.Instance?.GetLabelById(cover.labelId)?.labelName,
			original?.recordId,
			original?.title));
	}

	internal void EmitMediaBookedTrigger(string artistId, string artistName, string showName, bool isBritish) {
		if (Label == null || IsGameOver || string.IsNullOrEmpty(artistId)) return;
		worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
			"media_" + artistId + "_" + SceneDay,
			WorldEventTriggerKind.MediaBooked,
			CurrentWorldEventDate,
			artistId,
			showName,
			null,
			artistName,
			isBritish ? "british" : "domestic",
			artistName));
	}

	private static bool IsBritishGenre(Genre genre) =>
		genre is Genre.BritishInvasion or Genre.BritishBeat or Genre.BritishPop or Genre.BritishBlues;

	private GameDate CurrentWorldEventDate => TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;

	// ── Skip-Stop Priority Arbiter ───────────────────────────────────────────────────────────────────

	internal void FlagSkipStopWithPriority(string title, EventType type, SkipStopPriority priority, bool officeOnly = false, string sourceId = null) {
		if (officeOnly && !AtHome) return;
		if (string.IsNullOrEmpty(title)) return;
		if (skipStopEntries.Any(stop => stop.Title == title && (sourceId == null || stop.SourceId == sourceId))) return;
		skipStopEntries.Add((title, type, priority, sourceId));
	}

	internal void FlagDawnPrompt(string title, EventType type, string sourceId = null) =>
		FlagSkipStopWithPriority(title, type, SkipStopPriority.DawnPrompt, officeOnly: false, sourceId: sourceId);

	internal void FlagWorldEventStop(string title, EventType type, WorldEventSize size, string sourceId) {
		if (size == WorldEventSize.Headline) return; // Headlines NEVER stop a skip.
		SkipStopPriority priority = size switch {
			WorldEventSize.SetPiece => SkipStopPriority.SetPiece,
			WorldEventSize.Visit or WorldEventSize.Situation => SkipStopPriority.Visit,
			_ => SkipStopPriority.Operational
		};
		FlagSkipStopWithPriority(title, type, priority, officeOnly: false, sourceId: sourceId);
	}

	private void DeferSkipStop((string Title, EventType Type, SkipStopPriority Priority, string SourceId) stop, int targetDay) {
		if (worldEvents.DeferredStops.Any(d =>
			(stop.SourceId != null && d.SourceId == stop.SourceId) || d.Title == stop.Title)) return;
		worldEvents.DeferredStops.Add(new DeferredSkipStop(stop.Title, stop.Type, stop.Priority, targetDay, stop.SourceId));
	}

	private void ReplayDeferredSkipStops() {
		if (worldEvents.DeferredStops.Count == 0) return;
		var due = worldEvents.DeferredStops.Where(d => d.TargetDay <= SceneDay).ToList();
		if (due.Count == 0) return;
		worldEvents.DeferredStops.RemoveAll(d => d.TargetDay <= SceneDay);
		foreach (var d in due)
			FlagSkipStopWithPriority(d.Title, d.EventType, d.Priority, officeOnly: false, sourceId: d.SourceId);
	}

	/// <summary>Resolves today's morning stop queue with the World Events priority arbiter:
	/// - SetPiece wins immediately and defers Visit and DawnPrompt stops to tomorrow.
	/// - Visit defers by 1 day if an Operational stop, another Visit, or a SetPiece is present.
	/// - DawnPrompt defers by 1 day if higher-priority or Operational stops already claim the morning.
	/// - Headline never enters this queue.</summary>
	private (string Title, EventType Type)? ArbitrateSkipStops() {
		if (skipStopEntries.Count == 0) return null;
		int tomorrow = SceneDay + 1;

		var setPieces = skipStopEntries.Where(s => s.Priority >= SkipStopPriority.SetPiece).ToList();
		var visits = skipStopEntries.Where(s => s.Priority == SkipStopPriority.Visit).ToList();
		var dawnPrompts = skipStopEntries.Where(s => s.Priority == SkipStopPriority.DawnPrompt).ToList();
		var operational = skipStopEntries.Where(s => s.Priority == SkipStopPriority.Operational).ToList();
		skipStopEntries.Clear();

		if (setPieces.Count > 0) {
			foreach (var v in visits) DeferSkipStop(v, tomorrow);
			foreach (var p in dawnPrompts) DeferSkipStop(p, tomorrow);
			EventType lead = setPieces[0].Type;
			string title = string.Join("  •  ", setPieces.Select(s => s.Title));
			return (title, lead);
		}

		if (operational.Count > 0) {
			foreach (var v in visits) DeferSkipStop(v, tomorrow);
			foreach (var p in dawnPrompts) DeferSkipStop(p, tomorrow);
			EventType lead = operational.OrderBy(stop =>
				stop.Type == EventType.PressingPlantDelivery ? 0 :
				stop.Type == EventType.RecordRelease ? 1 : 2).First().Type;
			string title = string.Join("  •  ", operational.Select(s => s.Title));
			return (title, lead);
		}

		if (visits.Count > 0) {
			var leadVisit = visits[0];
			foreach (var extra in visits.Skip(1)) DeferSkipStop(extra, tomorrow);
			foreach (var p in dawnPrompts) DeferSkipStop(p, tomorrow);
			return (leadVisit.Title, leadVisit.Type);
		}

		if (dawnPrompts.Count > 0) {
			var leadPrompt = dawnPrompts[0];
			foreach (var extra in dawnPrompts.Skip(1)) DeferSkipStop(extra, tomorrow);
			return (leadPrompt.Title, leadPrompt.Type);
		}

		return null;
	}

	// ── Morning Processing (E0 + E1) ─────────────────────────────────────────────────────────────────

	private void WorldEventsAtDawn(GameDate date) {
		if (Label == null || IsGameOver) return;
		if (!worldEventTriggersAttached) AttachWorldEventTriggers();

		// Replay deferred stops from previous mornings first so they contend fairly today.
		ReplayDeferredSkipStops();

		// E1: Floria swaps Nixon's portrait for Kennedy's by Inauguration Day 1961.
		if (lien?.Holder == LienHolder.Floria && date >= WorldEvents.Inauguration1961Date &&
			worldEvents.PortraitOnWall == "Richard Nixon") {
			worldEvents.PortraitOnWall = WorldEvents.HolderPortrait(LienHolder.Floria, afterInauguration: true);
			Note("At the office, the portrait of Richard Nixon has come down. A framed photograph of President Kennedy hangs in its place.");
		}

		// E1: Settle the election-night bet the morning after.
		if (worldEvents.ElectionBetSide != 0 && !worldEvents.ElectionBetSettled &&
			date > WorldEvents.Election1960Date) {
			SettleElection1960Bet();
		}

		// Deliver any dated events whose day has arrived (catch-up safe for multi-day jumps or direct test advances).
		foreach (var def in WorldEvents.All) {
			if (def.Kind != WorldEventKind.Dated || !def.Date.HasValue) continue;
			if (!def.Implemented) continue;
			if (date != def.Date.Value) continue;
			if (HasSeenWorldEvent(def.Id)) continue;
			FireDatedWorldEvent(def, date);
		}

		// E3: Personal-event deck slice (only on quiet, eligible selling mornings).
		TryDrawDeckCardAtDawn(date);

		// Buyouts: open a suitor contest when success or a renewal buyout letter draws a Major.
		UpdateSuitorAtDawn(date);
	}

	private void FireDatedWorldEvent(WorldEventDef def, GameDate date) {
		switch (def.Id) {
			case WorldEvents.PayolaHearings1960Id:
				worldEvents.ActiveSituations[def.Id] = date;
				DeliverWorldEvent(def);
				break;

			case WorldEvents.PayolaJockVisit1960Id:
				DeliverPayolaJockVisit(def, date);
				break;

			case WorldEvents.PayolaLaw1960Id:
				worldEvents.ActiveSituations.Remove(WorldEvents.PayolaHearings1960Id);
				worldEvents.PayolaLawNoticed = true;
				if (!HasPlayerEverPaidPayola()) {
					RecordConvictionEvidence(NeverPayAJockId, "payola_law_clean_books",
						"Made it to 13 September 1960 without placing payola.", 1, date);
				}
				DeliverWorldEvent(def);
				break;

			case WorldEvents.Election1960Id:
				DeliverElection1960Visit(def, date);
				break;

			case WorldEvents.JfkAssassination1963Id:
				DeliverJfkAssassinationSetPiece(def, date);
				break;

			case WorldEvents.JfkMemorialPitch1963Id:
				DeliverJfkMemorialPitchVisit(def, date);
				break;

			case WorldEvents.JfkMourningWeek1963Id:
				DeliverJfkMourningNoticeVisit(def, date);
				break;

			case WorldEvents.RnbChartVanishes1963Id:
				worldEvents.ActiveSituations[def.Id] = date;
				DeliverWorldEvent(def);
				break;

			case WorldEvents.RnbChartReturns1965Id:
				worldEvents.ActiveSituations.Remove(WorldEvents.RnbChartVanishes1963Id);
				DeliverWorldEvent(def);
				break;

			case WorldEvents.MarriageExemption1965Id:
				DeliverMarriageExemptionVisit(def, date);
				break;

			case WorldEvents.DraftLottery1969Id:
				DeliverDraftLotteryVisit(def, date);
				break;

			case WorldEvents.CubanCrisis1962Id:
				worldEvents.ActiveSituations[def.Id] = date;
				DeliverWorldEvent(def);
				break;

			case WorldEvents.CubanCrisisEnds1962Id:
				worldEvents.ActiveSituations.Remove(WorldEvents.CubanCrisis1962Id);
				DeliverWorldEvent(def);
				break;

			case WorldEvents.CivilRightsAct1964Id:
				DeliverCivilRightsActSituation(def, date);
				break;

			case WorldEvents.ExciseRepeal1965Id:
				DeliverExciseRepealVisit(def, date);
				break;

			case WorldEvents.Watts1965Id:
				DeliverCityUnrestEvent(def, "los_angeles");
				break;

			case WorldEvents.Newark1967Id:
				DeliverCityUnrestEvent(def, "newark");
				break;

			case WorldEvents.Detroit1967Id:
				DeliverCityUnrestEvent(def, "detroit");
				break;

			case WorldEvents.FmRuleActive1967Id:
				DeliverFmRuleActiveVisit(def, date);
				break;

			case WorldEvents.Monterey1967Id:
				DeliverMontereyVisit(def, date);
				break;

			case WorldEvents.Woodstock1969Id:
				DeliverWoodstockVisit(def, date);
				break;

			case WorldEvents.RollingStone1967Id:
				DeliverRollingStoneVisit(def, date);
				break;

			case WorldEvents.KingAssassination1968Id:
				DeliverKingAssassinationSetPiece(def, date);
				break;

			case WorldEvents.Apollo11_1969Id:
				DeliverApollo11SetPiece(def, date);
				break;

			default:
				if (WorldEvents.TopicalEventIds.Contains(def.Id)) OpenTopicalWindow(def, date);
				DeliverWorldEvent(def);
				break;
		}
	}

	private void DeliverWorldEvent(WorldEventDef def, Dictionary<string, string> tokens = null,
		List<WorldEventChoice> choices = null, string bodyOverride = null) {
		if (def == null || HasSeenWorldEvent(def.Id)) return;
		worldEvents.SeenIds.Add(def.Id);

		string title = WorldEvents.Fill(def.Title, tokens);
		string body = bodyOverride ?? WorldEvents.Fill(def.Summary, tokens);
		bool isSlip = def.Size is WorldEventSize.SetPiece or WorldEventSize.Situation;
		bool isCard = def.Size == WorldEventSize.Visit;

		var rec = new WorldEventRecord {
			Id = def.Id,
			Title = title,
			Sender = def.Sender,
			Body = body,
			SlipVerbs = def.SlipVerbs,
			Size = def.Size,
			Channel = def.Channel,
			ArrivedDay = SceneDay,
			IsNewspaperSlip = isSlip,
			IsNotecard = isCard,
			Resolved = !def.RequiresPlayerChoice && (choices == null || choices.Count == 0),
			Choices = choices ?? new(),
			Tokens = tokens ?? new(StringComparer.Ordinal)
		};
		worldEvents.Records.Add(rec);

		if (def.Size == WorldEventSize.Headline) {
			tradeNews.Add($"{def.Sender}: {title} — {body}");
			Note($"{title}: {body}");
			return;
		}

		tradeNews.Add(isSlip ? $"[PAPERCLIP] {title}: {body}" : $"{def.Sender}: {title}");
		AddOfficePaper(isSlip ? $"{title} (slip attached)" : title,
			string.IsNullOrEmpty(def.SlipVerbs) ? body : $"{body}\n{def.SlipVerbs}");
		Note($"{def.Sender}: {body}");
		FlagWorldEventStop(title, EventType.NewsBreak, def.Size, def.Id);
	}

	// ── E1: 1960 Payola Jock Visit & Election Night ──────────────────────────────────────────────────

	private void DeliverPayolaJockVisit(WorldEventDef def, GameDate date) {
		RadioStation station = ChartManager.Instance?.AllReporterStations
			?.FirstOrDefault(s => s.format == StationFormat.Top40) ?? ChartManager.Instance?.AllReporterStations?.FirstOrDefault();
		string stationCall = station?.callsign ?? "the local Top 40";
		Deejay dj = station != null ? ChartManager.Instance?.GetDeejay(station.leadDjId) : null;
		string jockName = dj?.djName ?? "Al";

		worldEvents.PayolaVisitStationId = station?.stationId;
		worldEvents.PayolaVisitJockName = jockName;

		bool paid = HasPlayerEverPaidPayola();
		bool isGermain = lien?.Holder == LienHolder.Germain;

		string body = isGermain
			? $"{jockName} from {stationCall} came up the stairs instead of calling. He reminds you Jack Germain used to handle this himself — and asks what your books say before Washington reads them."
			: $"{jockName} from {stationCall} came up the stairs instead of calling. He kept his hat on and asked straight out what your books say about him.";

		var choices = new List<WorldEventChoice>();
		if (paid) {
			choices.Add(new("keep_paying", "Keep paying quietly"));
			choices.Add(new("stop_paying", "Stop the envelopes"));
			choices.Add(new("tidy_ledger", $"Tidy the ledger (${WorldEvents.PayolaTidyLedgerCost:F0})"));
		} else {
			choices.Add(new("hold_line", "Keep the books clean"));
			choices.Add(new("hear_him_out", "Listen without promising"));
			RecordConvictionEvidence(NeverPayAJockId, "payola_jock_visit_clean",
				$"Refused to put {jockName} ({stationCall}) on the books during the 1960 hearings.", 1, date);
			OfferDirectConviction(
				NeverPayAJockId,
				"Never Pay a Jock",
				ExecutiveVoice.Ear,
				def.Id,
				def.Title,
				$"The Ear offers a conviction: Never Pay a Jock. {jockName} came asking about the hearings, and your ledger has nothing to hide.",
				date);
		}

		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["jock"] = jockName,
			["station"] = stationCall
		};
		DeliverWorldEvent(def, tokens, choices, body);
	}

	private void DeliverElection1960Visit(WorldEventDef def, GameDate date) {
		LienHolder holder = lien?.Holder ?? LienHolder.Sawyer;
		string holderName = LienHolders.TryGetValue(holder, out var profile) ? profile.Name : "Your holder";
		worldEvents.PortraitOnWall = WorldEvents.HolderPortrait(holder, afterInauguration: false);

		string body = holder == LienHolder.Floria
			? $"{holderName} stopped by with a folded paper and a twenty. A framed portrait of {worldEvents.PortraitOnWall} sits behind him on the credenza. He offers twenty dollars on tonight's count."
			: $"{holderName} stopped by with a folded paper and a twenty. A framed portrait of {worldEvents.PortraitOnWall} hangs on his wall. He asks who you like tonight.";

		var choices = new List<WorldEventChoice> {
			new("bet_kennedy", $"Take Kennedy (${WorldEvents.Election1960BetAmount:F0})"),
			new("bet_nixon", $"Take Nixon (${WorldEvents.Election1960BetAmount:F0})"),
			new("no_bet", "Pass on the bet")
		};
		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["holder"] = holderName
		};
		DeliverWorldEvent(def, tokens, choices, body);
	}

	private void SettleElection1960Bet() {
		worldEvents.ElectionBetSettled = true;
		if (worldEvents.ElectionBetSide == 1) {
			Label.cashReserves += worldEvents.ElectionBetAmount;
			Note($"Kennedy took it. Your holder paid over ${worldEvents.ElectionBetAmount:F0} without smiling.");
		} else if (worldEvents.ElectionBetSide == 2) {
			Label.cashReserves -= worldEvents.ElectionBetAmount;
			Note($"Kennedy took it. You owe ${worldEvents.ElectionBetAmount:F0} on Nixon.");
		}
	}

	// ── Player Answers ───────────────────────────────────────────────────────────────────────────────

	public bool DismissWorldEvent(string eventId) {
		var rec = worldEvents.Records.FirstOrDefault(r => r.Id == eventId);
		if (rec == null || rec.Resolved) return false;
		rec.Resolved = true;
		rec.ResolutionNote = "Set aside.";
		worldEvents.Answers[eventId] = "dismissed";
		Changed?.Invoke();
		return true;
	}

	public bool AnswerWorldEvent(string eventId, string choiceId, out string message) {
		message = null;
		if (Label == null || IsGameOver) { message = "No active label."; return false; }
		var rec = worldEvents.Records.FirstOrDefault(r => r.Id == eventId);
		if (rec == null) { message = "That matter isn't on the desk."; return false; }
		if (rec.Resolved) { message = "Already answered."; return false; }
		if (!rec.Choices.Any(c => c.Id == choiceId)) { message = "That isn't one of the options."; return false; }

		switch (eventId) {
			case WorldEvents.PayolaJockVisit1960Id:
				if (!ApplyPayolaJockChoice(choiceId, out message)) return false;
				break;

			case WorldEvents.Election1960Id:
				ApplyElectionChoice(choiceId, out message);
				break;

			case WorldEvents.JfkAssassination1963Id:
			case WorldEvents.JfkMemorialPitch1963Id:
			case WorldEvents.JfkMourningWeek1963Id:
				if (!ApplyNov1963Choice(eventId, choiceId, out message)) return false;
				break;

			case WorldEvents.DeckBSideMistakeId:
			case WorldEvents.DeckMotherPhonesId:
			case WorldEvents.DeckSameDressId:
			case WorldEvents.DeckHighSchoolPaperId:
			case WorldEvents.DeckMislabelled300Id:
			case WorldEvents.DeckImposterBandId:
			case WorldEvents.DeckDjDaughterWeddingId:
			case WorldEvents.DeckExActNewSingleId:
			case WorldEvents.DeckNyeLostItemId:
			case WorldEvents.DeckCoffeeOnLedgerId:
			case WorldEvents.DeckPayphoneDimesId:
			case WorldEvents.DeckDemoShoeboxId:
			case WorldEvents.DeckSleeveTypoId:
			case WorldEvents.DeckBarberRadioId:
			case WorldEvents.DeckJukeboxRepairId:
			case WorldEvents.DeckLandlordNoiseId:
			case WorldEvents.DeckWrongRoyaltyStubId:
			case WorldEvents.DeckFanLetterBusId:
			case WorldEvents.DeckBorrowedVanId:
			case WorldEvents.DeckLateNightEngineerId:
				if (!ApplyDeckCardChoice(eventId, choiceId, out message)) return false;
				break;

			case WorldEvents.MarriageExemption1965Id:
			case WorldEvents.DraftLottery1969Id:
				if (!ApplyDraftChoice(eventId, choiceId, out message)) return false;
				break;

			case WorldEvents.CivilRightsAct1964Id:
			case WorldEvents.ExciseRepeal1965Id:
			case WorldEvents.Watts1965Id:
			case WorldEvents.Newark1967Id:
			case WorldEvents.Detroit1967Id:
			case WorldEvents.FmRuleActive1967Id:
			case WorldEvents.Monterey1967Id:
			case WorldEvents.Woodstock1969Id:
			case WorldEvents.RollingStone1967Id:
			case WorldEvents.KingAssassination1968Id:
			case WorldEvents.Apollo11_1969Id:
				if (!ApplySixtiesChoice(eventId, choiceId, out message)) return false;
				break;

			default:
				if (eventId.StartsWith(WorldEvents.DraftNoticeId, StringComparison.Ordinal) ||
					eventId.StartsWith(WorldEvents.ServiceDeathVisitId, StringComparison.Ordinal)) {
					if (!ApplyDraftChoice(eventId, choiceId, out message)) return false;
					break;
				}
				message = $"Answered: {choiceId}.";
				break;
		}

		rec.Resolved = true;
		rec.ChosenId = choiceId;
		rec.ResolutionNote = message;
		worldEvents.Answers[eventId] = choiceId;
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private bool ApplyPayolaJockChoice(string choiceId, out string message) {
		string jock = worldEvents.PayolaVisitJockName ?? "The jock";
		switch (choiceId) {
			case "keep_paying":
				ChartManager.Instance?.AddPayolaExposure(Label.labelId, 0.08f);
				message = $"{jock} nodded once and took the back stairs. The paper trail grew a little thicker.";
				return true;

			case "stop_paying":
				worldEvents.PayolaStoppedPaying = true;
				BumpHomeStationRapport(-0.06f, 1);
				message = $"You told {jock} the envelopes stop here. He won't forget you said no in March.";
				return true;

			case "tidy_ledger":
				if (Label.cashReserves < WorldEvents.PayolaTidyLedgerCost) {
					message = $"Tidying the ledger runs ${WorldEvents.PayolaTidyLedgerCost:F0}.";
					return false;
				}
				OfficeExpense(WorldEvents.PayolaTidyLedgerCost);
				worldEvents.PayolaLedgerTidied = true;
				ChartManager.Instance?.ReducePayolaExposure(Label.labelId, 0.15f);
				message = $"You paid ${WorldEvents.PayolaTidyLedgerCost:F0} to have the spring stubs rewritten. The trail looks cleaner — for now.";
				return true;

			case "hold_line":
				RecordConvictionEvidence(NeverPayAJockId, "held_line_1960",
					$"Told {jock} the books stay clean.", 1, CurrentWorldEventDate);
				message = $"You showed {jock} an empty ledger. He left looking worried about somebody else.";
				return true;

			case "hear_him_out":
				message = $"You heard {jock} out and promised nothing. He slipped down the back stairs.";
				return true;

			default:
				message = "No answer given.";
				return false;
		}
	}

	private void ApplyElectionChoice(string choiceId, out string message) {
		switch (choiceId) {
			case "bet_kennedy":
				worldEvents.ElectionBetSide = 1;
				worldEvents.ElectionBetAmount = WorldEvents.Election1960BetAmount;
				message = $"You put ${WorldEvents.Election1960BetAmount:F0} on Kennedy.";
				break;
			case "bet_nixon":
				worldEvents.ElectionBetSide = 2;
				worldEvents.ElectionBetAmount = WorldEvents.Election1960BetAmount;
				message = $"You put ${WorldEvents.Election1960BetAmount:F0} on Nixon.";
				break;
			default:
				worldEvents.ElectionBetSide = 0;
				worldEvents.ElectionBetAmount = 0f;
				message = "You kept your twenty in your pocket.";
				break;
		}
	}

	// ── Check / test helpers ─────────────────────────────────────────────────────────────────────────

	internal void RunWorldEventsAtDawnForChecks(GameDate date) => WorldEventsAtDawn(date);
	internal (string Title, EventType Type)? ProbeSkipStopForChecks() => ProbeSkipStop();
	internal void ClearSkipStopsForChecks() => skipStopEntries.Clear();
	internal void TriggerDistributionAbsorbForChecks(DistributionDealTelemetry deal) => OnWorldEventDistributionDeal(deal);
	internal void TriggerRecordNo1ForChecks(RecordRuntimeData record) => OnWorldEventRecordHitNumberOne(record);
}
