using System;
using System.Collections.Generic;
using System.Linq;

public partial class CompetitorManager {
	internal ReleaseProgrammeState ProgrammeState { get; private set; }
	private static readonly ReleaseFormat[] BothFormats = { ReleaseFormat.Single, ReleaseFormat.Album };
	private ReleaseSlateItem issuingSlateItem;
	private ReleaseSlateItem preparingSlateItem;
	internal bool IsPreparingProgrammeItem(ReleaseSlateItem item) => preparingSlateItem == item;
	private float? programmeCampaignBudget;
	private bool programmeAdvanceSlot;
	private string programmeAdvanceSingleId;
	private ReleaseProgrammeState followingSnapshotProgramme;
	private int followingSnapshotWeek = int.MinValue;
	private float followingSnapshotOrders;
	public event Action<ReleaseSlateItem, int> OnReleaseSlateReview;
	public event Action<ProgrammeResourceTelemetry> OnProgrammeResources;
	public event Action<ProgrammeCashShortfall> OnProgrammeCashShortfall;
	public event Action<ProgrammeChoiceAudit> OnProgrammeChoiceReview;
	public IReadOnlyList<ReleaseSlateItem> GetReleaseSlate() => ProgrammeState?.Items ?? (IReadOnlyList<ReleaseSlateItem>)Array.Empty<ReleaseSlateItem>();
	/// <summary>One act's slate items, in slate order: the same items a filter on ArtistId over the whole slate yields.</summary>
	internal IReadOnlyList<ReleaseSlateItem> GetReleaseSlateForArtist(string artistId) =>
		ProgrammeState?.ItemsForArtist(artistId) ?? (IReadOnlyList<ReleaseSlateItem>)Array.Empty<ReleaseSlateItem>();
	internal void SetProgrammeForChecks(ReleaseProgrammeState state) { ProgrammeState = state; }

	internal float ProgrammeCashReserved(string labelId) {
		if (ProgrammeState == null) return 0f;
		var items = ProgrammeState.ItemsForLabel(labelId);
		// Match Enumerable.Sum(float): float per item, double accumulator, original slate order.
		double total = 0;
		for (int i = 0; i < items.Count; i++) {
			var item = items[i];
			if (item != issuingSlateItem && LabelReleaseProgramme.IsOpen(item))
				total += item.ReservedProduction + item.ReservedMarketing + item.ReservedPressing;
		}
		return (float)total;
	}

	private ProgrammeClock ProgrammeClockFor(SimulatedArtist artist) {
		if (!ProgrammeState.Clocks.TryGetValue(artist.artistId, out var clock)) {
			int SingleAge(ReleaseFormat format) {
				int? age = null;
				foreach (var release in ChartManager.Instance.GetRecordsForArtist(artist.artistId))
					if (release.baseRecord.format == format && (!age.HasValue || release.weeksSinceRelease < age.Value))
						age = release.weeksSinceRelease;
				if (age.HasValue) return age.Value;
				// --opening-programme-clocks: an opening act is dated from its pre-1960 history, not its week-0 contract stamp.
				if (OpeningProgrammeClocks.Applies(artist)) return OpeningProgrammeClocks.Age(artist, format);
				// Old saves have no independent clock: an LP must not invent a recent single. Start from the contract,
				// or the opening career's already elapsed interval, when that format has no surviving catalogue row.
				return Math.Max(0, artist.contractStartWeek >= 0 ? pipelineWeek - artist.contractStartWeek : artist.weeksSinceLastRelease);
			}
			clock = new ProgrammeClock { Identity = $"{artist.stageName}|{artist.homeRegion}|" +
				string.Join(";", (artist.members ?? new List<Musician>()).Select(m => $"{m.FullName}:{m.birthYear}").OrderBy(s => s, StringComparer.Ordinal)),
				SingleWeek = pipelineWeek - SingleAge(ReleaseFormat.Single), AlbumWeek = pipelineWeek - SingleAge(ReleaseFormat.Album) };
			ProgrammeState.Clocks.Add(artist.artistId, clock);
		}
		return clock;
	}
	private string ProgrammeLabelKey(AILabel label) {
		if (!ProgrammeState.LabelIdentities.TryGetValue(label.labelId, out string key))
			ProgrammeState.LabelIdentities[label.labelId] = key = LabelReleaseProgramme.LabelIdentity(label);
		return key;
	}

	private double ProgrammeRoll(AILabel label, SimulatedArtist artist, string slot, int week, uint domain) =>
		LabelReleaseProgramme.Roll(ProgrammeLabelKey(label), artist == null ? "" : ProgrammeClockFor(artist).Identity, slot, week, domain);

	private void EmitProgrammeResources(AILabel label, GameDate date, int attempts, int successes) {
		// Preserve lazy ProgrammeClockFor initialization for every roster act even when no telemetry listener is attached.
		if (OnProgrammeResources == null) {
			foreach (SimulatedArtist a in label.roster) ProgrammeClockFor(a);
			return;
		}
		int dueWeeks = HitActCadence.DueWeeksFor(label);
		var due = label.roster.Where(a => pipelineWeek - ProgrammeClockFor(a).SingleWeek >= dueWeeks &&
			HitActCadence.WeeksSinceTop40(a, pipelineWeek) <= HitActCadence.HotWindowWeeks).ToList();
		OnProgrammeResources.Invoke(new ProgrammeResourceTelemetry { Week = pipelineWeek, Year = date.year, LabelId = label.labelId, Tier = label.tier.ToString(),
			Attempts = WeeklyReleaseRollsFired - attempts, Successes = WeeklySuccessfulReleases - successes,
			OpenItems = ProgrammeState.ItemsForLabel(label.labelId).Count(i => LabelReleaseProgramme.IsOpen(i)),
			DueFollowUps = due.Count, UnplannedFollowUps = due.Count(a => !ProgrammeState.ItemsForArtist(a.artistId).Any(i => i.Format == ReleaseFormat.Single && LabelReleaseProgramme.IsOpen(i))),
			CashReserved = ProgrammeCashReserved(label.labelId), PromotionPool = ProgrammePromotionPool(label),
			PromotionCommittedPeak = ProgrammePromotionCommittedPeak(label.labelId),
			PromotionBooked = ProgrammeState.CampaignsForLabel(label.labelId).Where(c => c.Week <= pipelineWeek && pipelineWeek < c.Week + LabelReleaseProgramme.CampaignWeeks).Sum(c => c.Spend),
			SingleWeeklyRate = ProgrammeWeeklyRate(label, date, ReleaseFormat.Single), AlbumWeeklyRate = ProgrammeWeeklyRate(label, date, ReleaseFormat.Album),
			RosterActs = label.CurrentRosterSize, ReleaseEligibleActs = LabelReleaseProgramme.ReleaseEligibleActs(label),
			ProgrammeCapacityActive = LabelReleaseProgramme.CapacityEnabled,
			NominalSingleMonthlyCapacity = LabelReleaseProgramme.CapacityEnabled ? LabelReleaseProgramme.MonthlyCapacity(label).Singles : 0,
			NominalAlbumMonthlyCapacity = LabelReleaseProgramme.CapacityEnabled ? LabelReleaseProgramme.MonthlyCapacity(label).Albums : 0,
			StaffCoverage = LabelCorporateModel.CapacityFactor(label), SlotStatusFactor = LabelReleaseProgramme.SlotStatusFactor(label),
			SeasonalAvailability = MarketSeasonality.Enabled ? MarketSeasonality.GetArtistAvailabilityMultiplier(date.year, date.month, liveTick: true) : 1 });
	}

	internal void ObserveProgrammeRelease(SimulatedArtist artist, string recordId, ReleaseFormat format) {
		if (!LabelReleaseProgramme.Enabled || artist == null || artist.isPlayerOwned) return;
		ProgrammeState ??= new();
		ProgrammeClock clock = ProgrammeClockFor(artist);
		if (format == ReleaseFormat.Single) clock.SingleWeek = pipelineWeek; else clock.AlbumWeek = pipelineWeek;
		// An LP's advance single is released under the LP's item; the item keeps the LP master's identity.
		if (issuingSlateItem != null && issuingSlateItem.Format == format) issuingSlateItem.RecordId = recordId;
	}

	private void ReviewSlate(ReleaseSlateItem item, ReleaseSlateState state, string reason) {
		item.State = state; item.Reason = reason; item.LastReviewWeek = pipelineWeek;
		if (state == ReleaseSlateState.Cancelled && item.MaterialSearch?.State is ProgrammeMaterialState.Pending or ProgrammeMaterialState.Ready)
			MaterialReview(item, pipelineWeek, ProgrammeMaterialState.Cancelled, "slate-cancelled-no-refund");
		if (state == ReleaseSlateState.Cancelled) item.ReservedProduction = item.ReservedMarketing = item.ReservedPressing = 0f;
		if (state == ReleaseSlateState.Cancelled) ShelveExpiredMaster(item);
		if (state == ReleaseSlateState.Cancelled) AiRepertoireService.CancelPreparedPick(item.RecordId, pipelineWeek);
		if (state is ReleaseSlateState.Cancelled or ReleaseSlateState.Issued && DevelopmentFor(item) is { } plan) {
			OnDevelopment?.Invoke(plan, pipelineWeek, reason, item, 0, 0);
			ProgrammeState.Development.Remove(plan.Artist);
		}
		OnReleaseSlateReview?.Invoke(item, pipelineWeek);
		if (state is ReleaseSlateState.Issued or ReleaseSlateState.Cancelled) item.PreparedRecord = null;
	}

	/// <summary>Whether a release slate still holds this recorded master, so it may yet reach the shops.</summary>
	internal bool IsHoldingPreparedMaster(string recordId) =>
		ProgrammeState?.Items.Any(i => i.PreparedRecord?.recordId == recordId) == true;

	private bool PrepareSlateMaster(AILabel label, SimulatedArtist artist, GameDate date, ReleaseSlateItem item) {
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammePreparation);
		if (ProfessionalWritingMarket.AwaitingCommission(item)) return false;
		preparingSlateItem = item;
		try { return PrepareSlateMasterCore(label, artist, date, item); }
		finally { preparingSlateItem = null; }
	}
	private bool PrepareSlateMasterCore(AILabel label, SimulatedArtist artist, GameDate date, ReleaseSlateItem item) {
		var brief = PlanGenre(label, artist, date.year, item);
		var planningArtist = brief == null ? artist : artist.ProjectView(brief);
		bool trace = StatureReplayDiagnostics.Observer != null && label.labelId == "label_0001";
		if (trace) StatureReplayDiagnostics.Mark("prepare:begin:" + item.Id + ":" + artist.artistId);
		if (LabelReleaseProgramme.MaterialSearchEnabled) {
			AdvanceProgrammeMaterial(item, label, planningArtist, date, pipelineWeek);
			if (trace) StatureReplayDiagnostics.Mark("prepare:material:" + item.Id + ":" + item.MaterialSearch?.State);
			if (item.MaterialSearch?.State == ProgrammeMaterialState.Pending && !LabelReleaseProgramme.ProjectJudgementEnabled) return false;
		}
		bool projectApproved;
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammeProjectReview))
			projectApproved = ReviewProgrammeProject(label, planningArtist, date, item);
		if (trace) StatureReplayDiagnostics.Mark("prepare:review:" + item.Id + ":" + projectApproved + ":" + item.ProjectReview?.Action);
		if (!projectApproved) return false;
		issuingSlateItem = item;
		try {
			float reserve = ProgrammeCommitmentReserve(label, item.Format);
			if (label.cashReserves - reserve < item.ReservedProduction + item.ReservedMarketing) return false;
			var selection = brief?.Selection ?? ChooseEnabledGenreSupply(label, artist, date.year);
			if (trace) StatureReplayDiagnostics.Mark("prepare:genre:" + item.Id + ":" + selection.Genre);
			var decisionArtist = ActExpectations.Enabled ? planningArtist : CreateProjectDecisionArtist(artist, selection.Genre, artist.primaryGenre);
			var decision = BuildDecisionContext(label, decisionArtist, date.year, date.month);
			PrepareAnnualFormatCapacity(date.year);
			var plan = DecideRelease(label, decisionArtist, date.year, decision, singleProgrammeOnly: item.Format == ReleaseFormat.Single);
			if (trace) StatureReplayDiagnostics.Mark($"prepare:plan:{item.Id}:{plan.strategy}:album={plan.projectedAlbumNet:R}:single={plan.projectedSingleNet:R}");
			plan.format = item.Format;
			plan.strategy = item.Format == ReleaseFormat.Single ? ReleaseStrategy.OrphanSingle : ReleaseStrategy.AlbumStandalone;
			if (item.Format == ReleaseFormat.Album && LabelReleaseProgramme.LpAssemblyEnabled) {
				using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammeLpAssembly))
					item.LpAssembly = BuildLpAssembly(label, artist, decisionArtist, date.year, decision, item);
				if (trace) StatureReplayDiagnostics.Mark($"prepare:assembly:{item.Id}:net={item.LpAssembly.ProjectedNet:R}");
				plan.projectedAlbumStandaloneNet = item.LpAssembly.ProjectedNet;
				// The assembly prior carries no portfolio credit, so there is none for the gate to remove; nor does it
				// carry the expected campaign that DecideRelease takes off the album prior, so take that off here.
				if (ReleaseAllInEconomics.AssemblyGateUncredited) {
					plan.albumPortfolioCredit = 0f;
					plan.projectedAlbumStandaloneNet -= plan.expectedMarketingBudget;
				}
			}
			if (item.Format == ReleaseFormat.Album) plan.projectedAlbumNet = plan.projectedAlbumStandaloneNet;
			if (!PassesReleaseProfitGate(label, artist, date.year, selection.Genre, plan, undoSupplyOnFailure: brief == null)) return false;
			Record master;
			using (SimulationPerformanceProfiler.Measure(item.Format == ReleaseFormat.Single
				? SimulationPerformanceProfiler.Phase.ProgrammeSingleRecording : SimulationPerformanceProfiler.Phase.ProgrammeAlbumRecording))
				master = GenerateRecordFromArtist(label, planningArtist, date.year, item.Format, judgedOrphan: item.Format == ReleaseFormat.Single);
			if (trace) StatureReplayDiagnostics.Mark("prepare:record:" + item.Id + ":" + master?.recordId);
			if (master == null) return false;
			if (brief == null) ApplyProjectGenre(master, selection.Genre, artist.primaryGenre);
			else {
				master.anchorProposalWeek = brief.week;
				BookGenre(label, artist, date.year, brief);
			}
			float production = CalculateProductionCost(label, master, date);
			// The existing session/master path has now incurred this cost, even if later issue is cancelled.
			ChargeProjectCost(label, artist, production, production);
			ActPersona.Complete(artist, master);
			WeeklyProductionSpend += production; WeeklyProductionEvents++;
			item.PreparedRecord = master; item.RecordId = master.recordId; item.PaidProduction = production;
			AiRepertoireService.CommitPreparedPick(artist, master, pipelineWeek, IsOwnSession(item) ? "own-session" : "material-search");
			// --writer-song-stock: the paid master spends its book songs (an LP's tracks included) now, not at issue.
			WriterSongStock.CommitRecord(master);
			if (item.LpAssembly != null && item.Format == ReleaseFormat.Album) CompleteLpAssembly(item, label);
			if (item.MaterialSearch?.State == ProgrammeMaterialState.Ready)
				MaterialReview(item, pipelineWeek, master.songId == item.MaterialSearch.SongId ? ProgrammeMaterialState.Consumed : ProgrammeMaterialState.Failed,
					master.songId == item.MaterialSearch.SongId ? "material-session-completed" : "player-placement-selected-instead");
			item.PreparedWeek = pipelineWeek;
			item.PreparedRetainedIdentity = selection.RetainedIdentity;
			// Work done ahead of the plan records when the master was actually ready.
			item.ReadyWeek = Math.Min(item.ReadyWeek, pipelineWeek);
			item.ReservedProduction = 0;
			item.ReservedPressing = InitialRunReserve(label, master);
			ReviewSlate(item, ReleaseSlateState.Ready, "master-recorded-and-production-paid");
			ReviewDevelopmentMaster(label, artist, item);
			return true;
		} finally { issuingSlateItem = null; }
	}

	private float ProgrammeWeeklyRate(AILabel label, GameDate date, ReleaseFormat format) {
		float availability = MarketSeasonality.Enabled ? MarketSeasonality.GetArtistAvailabilityMultiplier(date.year, date.month, liveTick: true) : 1f;
		// Blend artist availability with the upcoming selling window so LPs build toward Q4 gift demand
		// and singles lean toward spring/summer rather than dumping blindly in January.
		float window = MarketSeasonality.Enabled ? MarketSeasonality.GetSeasonalWindowMultiplier(format, date.AddDays(14), liveTick: true) : 1f;
		float seasonal = format == ReleaseFormat.Album
			? availability * 0.25f + window * 0.75f
			: availability * 0.55f + window * 0.45f;
		if (!LabelReleaseProgramme.CapacityEnabled) {
			// Keep the nominal control work envelope, but not its second eligibility lottery or hidden any-format
			// cooldown. Explicit slate feasibility already accounts for available acts and independent clocks.
			return CalculateLabelReleaseCapacityChance(label.releasesPerMonth * LabelCorporateModel.CapacityFactor(label),
				label.status, availableArtists: 3, seasonal) * (format == ReleaseFormat.Single ? .67f : .33f);
		}
		var capacity = LabelReleaseProgramme.MonthlyCapacity(label);
		// Staff is a work constraint; seasonal factor blends act availability with the format's selling window.
		return (format == ReleaseFormat.Single ? capacity.Singles : capacity.Albums) / (52f / 12f) *
			LabelCorporateModel.CapacityFactor(label) * LabelReleaseProgramme.SlotStatusFactor(label) * Math.Max(0, seasonal);
	}

	private float ProgrammePromotionPool(AILabel label) => label.GetStandardMarketingBudget() * Math.Max(1f, Math.Min(4f, label.releasesPerMonth));

	internal int PromotionAuditWeek => pipelineWeek;
	internal float PromotionAuditRoom(AILabel label) => AvailableProgrammeCampaign(label, pipelineWeek + 1);
	private float AvailableProgrammeCampaign(AILabel label, int week, ReleaseSlateItem exclude = null) {
		if (!LabelReleaseProgramme.CapacityEnabled) return float.PositiveInfinity;
		float pool = ProgrammePromotionPool(label);
		float remaining = pool;
		int span = LabelReleaseProgramme.CampaignWeeks;
		Span<double> campaignTotals = span <= 16 ? stackalloc double[span] : new double[span];
		Span<double> holdTotals = span <= 16 ? stackalloc double[span] : new double[span];
		foreach (var c in ProgrammeState.CampaignsForLabel(label.labelId)) {
			if (c.Week <= week - span || c.Week >= week + span) continue;
			for (int k = 0; k < span; k++) {
				int w = week + k;
				if (c.Week <= w && w < c.Week + span) campaignTotals[k] += c.Spend;
			}
		}
		foreach (var i in ProgrammeState.ItemsForLabel(label.labelId)) {
			if (!LabelReleaseProgramme.IsOpen(i) || i == issuingSlateItem || i == exclude) continue;
			for (int k = 0; k < span; k++) {
				int w = week + k;
				if (i.DueWeek <= w && w < i.DueWeek + span) holdTotals[k] += i.ReservedMarketing;
			}
		}
		for (int k = 0; k < span; k++) {
			float booked = (float)campaignTotals[k] + (float)holdTotals[k];
			remaining = Math.Min(remaining, pool - booked);
		}
		return Math.Max(0, remaining);
	}

	internal float ProgrammePromotionCommittedPeak(string labelId) {
		if (ProgrammeState == null) return 0;
		var changes = new SortedDictionary<int, double>();
		void Add(int start, float amount) {
			int end = start + LabelReleaseProgramme.CampaignWeeks;
			if (amount <= 0 || end <= pipelineWeek) return;
			start = Math.Max(start, pipelineWeek);
			changes[start] = changes.GetValueOrDefault(start) + amount;
			changes[end] = changes.GetValueOrDefault(end) - amount;
		}
		foreach (var campaign in ProgrammeState.CampaignsForLabel(labelId)) Add(campaign.Week, campaign.Spend);
		foreach (var item in ProgrammeState.ItemsForLabel(labelId).Where(i => LabelReleaseProgramme.IsOpen(i))) Add(item.DueWeek, item.ReservedMarketing);
		double running = 0, peak = 0;
		foreach (double change in changes.Values) { running += change; peak = Math.Max(peak, running); }
		return (float)peak;
	}

	internal void RescheduleProgrammeItem(ReleaseSlateItem item, int week, ReleaseSlateState state, string reason) {
		item.DueWeek = week;
		// Only unspent holds move. Keep the recorded master and its already paid production cost.
		if (DevelopmentFor(item) == null) item.ReservedProduction = 0;
		item.ReservedMarketing = item.ReservedPressing = 0;
		item.MissedFollowUp |= item.Source == "hit-follow-up" && pipelineWeek >= item.IntendedWeek && week > item.IntendedWeek;
		ReviewSlate(item, state, reason);
	}

	internal float ProgrammePushFactor(RecordRuntimeData record) {
		if (!LabelReleaseProgramme.CapacityEnabled || record?.baseRecord == null || record.baseRecord.isPlayerOwned || ProgrammeState == null) return 1f;
		var campaign = ProgrammeState.CampaignForRecord(record.baseRecord.recordId);
		return campaign == null ? 1f : pipelineWeek < campaign.Week + LabelReleaseProgramme.CampaignWeeks ? campaign.Share : 0f;
	}

	private float ClampProgrammeMarketing(float proposed) => programmeCampaignBudget.HasValue ? Math.Min(proposed, programmeCampaignBudget.Value) : proposed;
	private float CapExternalProgrammeMarketing(AILabel label, float proposed) {
		if (!LabelReleaseProgramme.CapacityEnabled || label.isPlayerOwned) return proposed;
		ProgrammeState ??= new();
		return Math.Min(proposed, AvailableProgrammeCampaign(label, pipelineWeek));
	}

	private void TransferProgrammeCampaign(RecordRuntimeData record, AILabel to) {
		if (!LabelReleaseProgramme.CapacityEnabled || ProgrammeState == null) return;
		var booking = ProgrammeState.CampaignForRecord(record.baseRecord.recordId);
		if (booking != null) ProgrammeState.Campaigns.Remove(booking);
		// Buying an existing master does not buy the selling label's promotion department. A new paid campaign
		// must draw from the buyer's pool; no new marketing payment is made by the ownership transfer itself.
		if (!to.isPlayerOwned) ProgrammeState.Campaigns.Add(new ProgrammeCampaign { LabelId = to.labelId,
			RecordId = record.baseRecord.recordId, Week = pipelineWeek, Spend = 0, Share = 0 });
	}

	internal void BookProgrammeCampaign(Record record, SimulatedArtist artist, AILabel label, float spend) {
		if (!LabelReleaseProgramme.CapacityEnabled || label.isPlayerOwned || ProgrammeState == null) return;
		if (ProgrammeState.CampaignForRecord(record.recordId) != null) return;
		float booked = ProgrammeState.CampaignsForLabel(label.labelId).Where(c => c.Week <= pipelineWeek && pipelineWeek < c.Week + LabelReleaseProgramme.CampaignWeeks).Sum(c => c.Spend);
		// A demotion shrinks the pool under bookings made at the old tier; a zero spend cannot add to that.
		if (spend > 0f && booked + spend > ProgrammePromotionPool(label) + .1f)
			throw new InvalidOperationException($"Programme promotion overbooked for {label.labelId}: {booked} + {spend}.");
		ProgrammeState.Campaigns.Add(new ProgrammeCampaign { LabelId = label.labelId, RecordId = record.recordId, Week = pipelineWeek,
			Spend = spend, Share = Math.Clamp(spend / Math.Max(1f, artist == null ? label.GetStandardMarketingBudget() : label.GetReleaseMarketingBudget(artist, ArtistStature.CampaignShareContext)), 0, 1) });
	}

	private bool CanProgrammeArtist(AILabel label, SimulatedArtist artist, ReleaseFormat format, int week) {
		if (!GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist) || artist.labelId != label.labelId || artist.members?.Count is not > 0) return false;
		if (ActCareerArcs.Resting(artist)) return false;
		ProgrammeClock clock = ProgrammeClockFor(artist);
		int last = format == ReleaseFormat.Single ? clock.SingleWeek : clock.AlbumWeek;
		int gap = format == ReleaseFormat.Single ? LabelReleaseProgramme.SingleGapWeeks(artist, pipelineWeek, label) : LabelReleaseProgramme.AlbumFloor;
		if (week - last < gap && !(LabelReleaseProgramme.DebutClockEnabled &&
			LabelReleaseProgramme.IsFormatDebut(artist, format, last))) return false;
		return format != ReleaseFormat.Album || !HasPendingProjectForArtist(artist.artistId);
	}

	// An act may hold several open single intentions when they are spaced by the single floor; one open LP at most.
	private bool HasConflictingIntention(SimulatedArtist artist, ReleaseFormat format, int week, AILabel label = null) =>
		ProgrammeState.ItemsForArtist(artist.artistId).Any(i => i.Format == format && LabelReleaseProgramme.IsOpen(i) &&
			(format == ReleaseFormat.Album || Math.Abs(i.IntendedWeek - week) < LabelReleaseProgramme.SingleGapWeeks(artist, pipelineWeek, label)));

	private void PlanProgramme(AILabel label, GameDate date, int? from = null) {
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammePlanning);
		// Snapshot today's national following once; future intentions must not read future audiences.
		float nationalSingleOrders = ProgrammeFollowUpScheduling.Enabled ? ProgrammeNationalAudienceOrders() : 0f;
		Dictionary<(string LabelId, string ArtistId, int IntendedYear, int Week), float> judgeCache =
			LabelReleaseProgramme.ProjectJudgementEnabled ? new() : null;
		int start = from ?? Math.Max(pipelineWeek + LabelReleaseProgramme.PreparationWeeks, ProgrammeState.PlannedThrough.GetValueOrDefault(label.labelId) + 1);
		for (int week = start; week <= pipelineWeek + LabelReleaseProgramme.Horizon; week++) {
			GameDate intended = date.AddDays((week - pipelineWeek) * 7);
			foreach (ReleaseFormat format in BothFormats) {
				if (format == ReleaseFormat.Album && !enableAlbums) continue;
				int slots = LabelReleaseProgramme.Slots(ProgrammeWeeklyRate(label, intended, format), ProgrammeRoll(label, null, format.ToString(), week, 0));
				// --hit-follow-up-finance: dedicated slots after the base ones, open only to acts with a recent Top 40.
				int financedSlots = format == ReleaseFormat.Single ? HitFollowUpSlots(label, week) : 0;
				for (int slot = 0; slot < slots + financedSlots; slot++) {
					bool financed = slot >= slots;
					string id = $"{ProgrammeLabelKey(label)}|{intended.year:D4}-{intended.month:D2}-{intended.day:D2}|{format}|{slot}";
					var audit = OnProgrammeChoiceReview == null ? null : new List<ProgrammeCandidateAudit>();
					var bids = LabelReleaseProgramme.DevelopmentEnabled ? new Dictionary<string,float>() : null;
					IEnumerable<SimulatedArtist> eligible = label.roster.Where(a => {
						// Preserve the original short circuit and its clock reads. Audit exclusions
						// without evaluating a rejected artist's forecast or drawing anything new.
						string reason = !CanProgrammeArtist(label, a, format, week) ? "artist-or-spacing-ineligible" :
							HasConflictingIntention(a, format, week, label) ? "conflicting-intention" :
							financed && !IsHotProgrammeAct(a, week) ? "not-eligible-for-financed-slot" :
							bids == null ? null : DevelopmentBid(label, a, format, intended, financed, bids);
						if (reason == null) return true;
						audit?.Add(new ProgrammeCandidateAudit { ArtistId = a?.artistId, CareerState = a?.careerState.ToString(), Reason = reason });
						return false;
					});
					// --major-slate-pool=N: a Major's ordinary single slot reviews hot acts plus N keyed others, not its roster.
					if (format == ReleaseFormat.Single && !financed && MajorVolumeSwitches.SlatePoolCapped(label)) {
						var all = eligible.ToList();
						string poolSlot = id + "|major-slate-pool";
						var pool = MajorVolumeSwitches.SlatePool(all,
							a => HitActCadence.WeeksSinceTop40(a, pipelineWeek) <= HitActCadence.HotWindowWeeks,
							a => ProgrammeRoll(label, a, poolSlot, week, 0), a => a.artistId);
						if (audit != null) {
							var reviewed = new HashSet<SimulatedArtist>(pool);
							foreach (var a in all.Where(a => !reviewed.Contains(a)))
								audit.Add(new ProgrammeCandidateAudit { ArtistId = a.artistId, CareerState = a.careerState.ToString(), Reason = "outside-major-slate-pool" });
						}
						eligible = pool;
					}
					// --label-project-judgement: heard material ranks the competing acts on one scale, each act's best read against
					// the slot's mean. Whether a song beats the act's own writing is the hold review's question, not the ranking's.
					Dictionary<string, float> materialReads = null;
					float materialMean = 0f;
					if (LabelReleaseProgramme.ProjectJudgementEnabled && format == ReleaseFormat.Single) {
						var acts = eligible.ToList();
						eligible = acts;
						materialReads = new(StringComparer.Ordinal);
						foreach (var a in acts) {
							var judgeKey = (label.labelId, a.artistId, intended.year, pipelineWeek);
							if (!judgeCache.TryGetValue(judgeKey, out float bestPerceived))
								judgeCache[judgeKey] = bestPerceived = AiRepertoireService.Judge(label, a, intended.year, pipelineWeek).BestPerceived;
							materialReads[a.artistId] = bestPerceived;
						}
						materialMean = SlotMaterialMean(materialReads.Values);
					}
					var candidates = eligible
						.Select(a => {
							var clock = ProgrammeClockFor(a);
							int last = format == ReleaseFormat.Single ? clock.SingleWeek : clock.AlbumWeek;
							foreach (var open in ProgrammeState.ItemsForArtist(a.artistId).Where(i => i.Format == format &&
								LabelReleaseProgramme.IsOpen(i) && i.IntendedWeek < week)) last = Math.Max(last, open.IntendedWeek);
							int age = week - last;
							bool hot = HitActCadence.WeeksSinceTop40(a, pipelineWeek) <= HitActCadence.HotWindowWeeks;
							bool due = format == ReleaseFormat.Single && hot && age >= HitActCadence.DueWeeksFor(label);
							float obligations = format == ReleaseFormat.Single ? Math.Max(0, a.contractSinglesObligation - a.contractReleases) : 0;
							var context = BuildDecisionContext(label, a, intended.year, intended.month);
							context.careerBand = GetCareerBandIndex(a.careerState, out _);
							float? appliedAlbumMultiplier = null;
							float net = format == ReleaseFormat.Single ? SinglePriorNetAtBookedPrice(context) :
								CalculateProgrammeAlbumPriorNet(label, a, date, intended.year, context, out appliedAlbumMultiplier);
							float contribution = Math.Clamp(net / Math.Max(1f, context.singleProductionCost), -1f, 1f);
							float attention = due ? 10 : 0;
							// Hit urgency remains useful, but cannot swamp material and all other business evidence.
							if (materialReads != null) attention = (due ? .75f : 0) + MaterialAttention(materialReads[a.artistId], materialMean);
							bool followUpScheduling = ProgrammeFollowUpScheduling.Enabled && format == ReleaseFormat.Single;
							float audienceOrders = followUpScheduling && MediaFollowerDemand.Causal ? ProgrammeFollowUpScheduling.AudienceOrders(MediaAtmosphereService.FollowingFor(a.artistId)) : 0f;
							float audienceStrength = ProgrammeFollowUpScheduling.AudienceStrength(audienceOrders, nationalSingleOrders);
							float waitingPriority = followUpScheduling ? ProgrammeFollowUpScheduling.WaitingPriority(format, age, hot, audienceStrength, HitActCadence.DueWeeksFor(label)) : 0f;
							float seasonAdj = MarketSeasonality.SeasonalReleaseScore(format, a.primaryGenre, a.careerState, a.momentum, hot, label.riskTolerance, intended);
							if (format == ReleaseFormat.Album && !hot &&
								ProgrammeState.ItemsForLabel(label.labelId).Any(i => i.Format == ReleaseFormat.Album && LabelReleaseProgramme.IsOpen(i) &&
									i.IntendedDate.year == intended.year && i.IntendedDate.month == intended.month))
								seasonAdj -= 0.14f;
							float score = attention + waitingPriority + a.GetCareerPriority() + a.momentum + a.contractRegionalBreakouts * .1f + contribution +
								Math.Min(1f, age / 52f) + obligations * .1f + seasonAdj + (float)ProgrammeRoll(label, a, id, week, 1) * (.5f - label.scoutingAbility * .25f);
							if (ActExpectations.Enabled) score += LabelAr.Priority(label, a, format);
							var read = audit == null ? null : new ProgrammeCandidateAudit {
								ArtistId = a.artistId, CareerState = a.careerState.ToString(), Eligible = true, Reason = "scored",
								Score = score, Hot = hot, Due = due, Gap = age, ExpectedNet = net, Contribution = contribution,
								QualityEstimate = context.qualityEstimate, Priority = a.GetCareerPriority(), Momentum = a.momentum,
								Obligations = obligations, AttachedAudienceAtAudit = ArtistFanbase.Heads(a.fanbase),
								FollowUpScheduling = followUpScheduling, WaitingPriority = waitingPriority, AudienceOrders = audienceOrders,
								NationalAudienceOrders = followUpScheduling ? nationalSingleOrders : 0f,
								AppliedAlbumPriorMultiplier = appliedAlbumMultiplier
							};
							return (Artist: a, Score: score, Due: due, Age: age, Obligations: obligations, Net: net, Audit: read,
								WaitingPriority: waitingPriority, AudienceOrders: audienceOrders, SeasonAdj: seasonAdj);
						}).OrderByDescending(c => c.Score).ThenBy(c => c.Artist.artistId, StringComparer.Ordinal).ToList();
					// Override only the assignment. Keep score order, slot identity, and all later gates.
					int winner = 0, blocked = -1;
					bool memory = LabelReleaseProgramme.LabelMemory && !financed && !label.isPlayerOwned &&
						label.tier is LabelTier.Major or LabelTier.MidTier;
					if (memory && candidates.Count > 0) {
						var slate = candidates.Select(c => {
							var a = c.Artist;
							int signed = bids.ContainsKey(a.artistId) ? ProgrammeState.Development[a.artistId].Signed : -1;
							float orders = signed >= 0 && MediaFollowerDemand.Causal ?
								ProgrammeFollowUpScheduling.AudienceOrders(MediaAtmosphereService.FollowingFor(a.artistId)) : 0;
							bool booked = ProgrammeState.ItemsForArtist(a.artistId).Any(i => i.LabelId == label.labelId &&
								i.ContractSequence == a.contractSequence && LabelReleaseProgramme.IsOpen(i));
							float liveDraw = signed >= 0 && format == ReleaseFormat.Single && LabelReleaseProgramme.LiveBuzz ?
								LocalSceneRoomService.RecentDraw(a.artistId, LocalSceneRoomService.Day(date)) : 0;
							var read = LabelMemoryRead.Read(a, pipelineWeek, week, signed, booked, orders, liveDraw,
								rightsPenalty: LabelReleaseProgramme.RightsPenalty && format == ReleaseFormat.Single,
								rightsRetention: LabelReleaseProgramme.RightsRetention && format == ReleaseFormat.Single,
								coolHits: LabelReleaseProgramme.CoolHits);
							if (c.Audit != null) {
								c.Audit.Memory = read; c.Audit.LiveDraw = liveDraw;
								c.Audit.TermWeek = a.contractExpiresWeek; c.Audit.Flops = a.consecutiveFlops;
							}
							return (c.Score, read);
						}).ToList();
						winner = LabelMemoryRead.Choose(slate, candidates[0].Due, format == ReleaseFormat.Album, LabelReleaseProgramme.SecondPass);
					} else if (bids?.Count > 0 && candidates.Count > 0 && !candidates[0].Due) {
						int first = candidates.FindIndex(c => bids.ContainsKey(c.Artist.artistId));
						if (first >= 0) winner = first;
					}
					bool funded = candidates.Count > 0 && bids?.ContainsKey(candidates[winner].Artist.artistId) == true;
					bool trackSingle = LabelReleaseProgramme.NewcomerPriority && format == ReleaseFormat.Single && candidates.Count > 0;
					if (trackSingle && label.tier == LabelTier.MidTier && !label.isPlayerOwned && !financed && !candidates[0].Due) {
						int first = candidates.FindIndex(c =>
							LabelReleaseProgramme.FirstSingleCandidate(c.Artist, ProgrammeClockFor(c.Artist), pipelineWeek) &&
							!ProgrammeState.ItemsForArtist(c.Artist.artistId).Any(LabelReleaseProgramme.IsOpen) &&
							!HasPendingProjectForArtist(c.Artist.artistId));
						if (first > 0) {
							var original = candidates[0].Artist;
							if (LabelReleaseProgramme.RepeatProtection &&
								ProgrammeClockFor(original).ProtectOrRecordLoss(label.labelId, original.contractSequence))
								blocked = first;
							else winner = first;
						}
					}
					if (audit != null) {
						for (int rank = 0; rank < candidates.Count; rank++) {
							var read = candidates[rank].Audit;
							read.Rank = rank + 1; read.Selected = rank == winner;
							read.Reason = rank == blocked ? "newcomer-blocked-by-protection" :
								funded && read.Selected ? "funded-first-session" :
								funded && rank == 0 ? "displaced-by-session" :
								memory && winner > 0 && read.Selected ? "selected-label-memory" :
								memory && winner > 0 && rank == 0 ? "passed-label-memory" :
								read.Selected && blocked >= 0 ? "protected-repeat-winner" :
								read.Selected ? (winner == 0 ? "selected-best-score" : "selected-newcomer-priority") :
								rank == 0 ? "displaced-by-newcomer" : "passed-over-lower-score";
							audit.Add(read);
						}
						OnProgrammeChoiceReview?.Invoke(new ProgrammeChoiceAudit { LabelId = label.labelId, Tier = label.tier.ToString(),
							Status = label.status.ToString(), SlotId = id, Format = format, Week = pipelineWeek, Year = date.year,
							IntendedWeek = week, IntendedYear = intended.year, Financed = financed, Candidates = audit });
					}
					if (candidates.Count == 0) continue;
					var chosen = candidates[winner];
					if (trackSingle) ProgrammeClockFor(chosen.Artist).RecordSingleChoice();
					var decision = BuildDecisionContext(label, chosen.Artist, intended.year, intended.month);
					// Cash and promotion are held from the start of the preparation lead, not for the whole horizon:
					// a label funds its next few weeks of work, not eight weeks of launches at once.
					var item = new ReleaseSlateItem { Id = id, LabelId = label.labelId, ArtistId = chosen.Artist.artistId, Format = format,
						Source = chosen.Due ? "hit-follow-up" : chosen.Obligations > 0 ? "contract-delivery" : "roster-programme",
						Evidence = $"career={chosen.Artist.careerState};momentum={chosen.Artist.momentum:R};gap={chosen.Age};owed={chosen.Obligations};estimate={decision.qualityEstimate:R};priorNet={chosen.Net:R};seasonAdj={chosen.SeasonAdj:F2}" + (financed ? ";financedSlot=1" : "") +
							(ProgrammeFollowUpScheduling.Enabled && format == ReleaseFormat.Single ? $";waitingPriority={chosen.WaitingPriority:R};audienceOrders={chosen.AudienceOrders:R}" : ""),
						Score = chosen.Score, ProposedWeek = pipelineWeek, IntendedWeek = week, DueWeek = week, ReadyWeek = week - 1,
						IntendedDate = intended, ContractSequence = chosen.Artist.contractSequence };
					ProgrammeState.Items.Add(item);
					if (funded) {
						var plan = ProgrammeState.Development[item.ArtistId];
						plan.Slot = id;
						plan.Attempts++;
						item.ReservedProduction = bids[item.ArtistId];
						OnDevelopment?.Invoke(plan, pipelineWeek, "funded", item, 0, 0);
					}
					ReviewSlate(item, ReleaseSlateState.Proposed, "programme-review");
				}
			}
		}
		ProgrammeState.PlannedThrough[label.labelId] = pipelineWeek + LabelReleaseProgramme.Horizon;
	}

	private float CalculateAlbumPriorCost(AILabel label, SimulatedArtist artist, int year, DecisionContext decision) {
		CalculateAlbumPriorNet(label, artist, year, decision, CalculateCompilationCostWeight(artist.primaryGenre, year), ResolveHitInventory(artist), out var diagnostics);
		return diagnostics.productionCost;
	}

	private List<ReleaseSlateItem> ProgrammeWorkQueue(AILabel label, IEnumerable<ReleaseSlateItem> dated, bool idle = false) {
		bool rescue = idle && LabelReleaseProgramme.RightsIdle && !label.isPlayerOwned &&
			label.tier is LabelTier.Major or LabelTier.MidTier;
		if (!ProgrammeFollowUpScheduling.DeliveryEnabled && !rescue) return dated.ToList();
		float national = ProgrammeFollowUpScheduling.DeliveryEnabled ? ProgrammeNationalAudienceOrders() : 0;
		return ProgrammeFollowUpScheduling.OrderWork(dated, pipelineWeek, item => {
			var artist = label.roster.FirstOrDefault(a => a.artistId == item.ArtistId);
			if (artist == null || artist.contractSequence != item.ContractSequence ||
				!CanProgrammeArtist(label, artist, ReleaseFormat.Single, pipelineWeek)) return 0f;
			// Use only spare work. Re-read the term after delays or renewal and keep the ordinary issue gates.
			float urgency = rescue && LabelReleaseProgramme.CanRescueSingle(item, pipelineWeek, artist.contractExpiresWeek,
				LabelReleaseProgramme.RightsMastersOnly) ? 1f : 0f;
			if (!ProgrammeFollowUpScheduling.DeliveryEnabled) return urgency;
			int gap = pipelineWeek - ProgrammeClockFor(artist).SingleWeek;
			bool hot = HitActCadence.WeeksSinceTop40(artist, pipelineWeek) <= HitActCadence.HotWindowWeeks;
			float audience = MediaFollowerDemand.Causal ? ProgrammeFollowUpScheduling.AudienceStrength(
				ProgrammeFollowUpScheduling.AudienceOrders(MediaAtmosphereService.FollowingFor(artist.artistId)), national) : 0f;
			return urgency + ProgrammeFollowUpScheduling.WorkPriority(gap, hot, audience, HitActCadence.DueWeeksFor(label));
		}, idle);
	}

	private float ProgrammeNationalAudienceOrders() {
		if (!MediaFollowerDemand.Causal) return 0f;
		// Following updates after the weekly label pass. All labels and both work queues share this snapshot.
		// A restored/new programme has a different state identity, even when it resumes in the same week.
		if (followingSnapshotWeek != pipelineWeek || followingSnapshotProgramme != ProgrammeState) {
			followingSnapshotOrders = ArtistManager.Instance.GetAllArtists()
				.Select(a => ProgrammeFollowUpScheduling.AudienceOrders(MediaAtmosphereService.FollowingFor(a.artistId))).DefaultIfEmpty(0f).Max();
			followingSnapshotWeek = pipelineWeek; followingSnapshotProgramme = ProgrammeState;
		}
		return followingSnapshotOrders;
	}

	/// <summary>
	/// World setup: every AI label's opening horizon (and, through it, each act's first-sight shortlist) is planned here,
	/// behind the loading screen, instead of in the first Friday's release pass, where it was ~5 s of the player's first
	/// END THE DAY. It is planned as of that first week -- pipeline week 1, dated to the first Friday -- so slot weeks,
	/// intended dates and keyed rolls read as before. What changes is what the plan sees: the launch world rather than
	/// the world after the first week's sales. Labels the first pass would skip are skipped.
	/// </summary>
	public void PlanOpeningProgrammes(GameDate start) {
		if (!LabelReleaseProgramme.AllocationEnabled || aiLabels == null) return;
		ProgrammeState ??= new();
		GameDate firstFriday = start.IsFriday ? start : start.AddDays(start.DaysUntilFriday);
		int setupWeek = pipelineWeek;
		pipelineWeek = setupWeek + 1;
		try {
			foreach (var label in aiLabels) {
				if (!label.IsActive || label.isPlayerOwned || label.roster.Count == 0) continue;
				if (!ProgrammeState.PlannedThrough.ContainsKey(label.labelId)) PlanProgramme(label, firstFriday, pipelineWeek);
			}
		} finally { pipelineWeek = setupWeek; }
	}

	private void ProcessReleaseProgramme(AILabel label, GameDate date) {
		ProgrammeState ??= new();
		if (!LabelReleaseProgramme.AllocationEnabled) {
			float rate = ProgrammeWeeklyRate(label, date, ReleaseFormat.Single) + ProgrammeWeeklyRate(label, date, ReleaseFormat.Album);
			int attempts = LabelReleaseProgramme.Slots(rate, ProgrammeRoll(label, null, "capacity", pipelineWeek, 2));
			for (int n = 0; n < attempts; n++) {
				var rates = LabelReleaseProgramme.MonthlyCapacity(label);
				programmeCampaignBudget = Math.Min(AvailableProgrammeCampaign(label, pipelineWeek), ProgrammePromotionPool(label) / Math.Max(1, rates.Singles + rates.Albums));
				try { CountProgrammeAttempt(label, TryReleaseRecord(label, date)); } finally { programmeCampaignBudget = null; }
			}
			return;
		}
		// A label's first horizon starts this week: the opening world, or a newly founded label, already has work in
		// hand, as under the control, rather than idling through the preparation lead.
		if (!ProgrammeState.PlannedThrough.ContainsKey(label.labelId)) PlanProgramme(label, date, pipelineWeek);
		if (StatureReplayDiagnostics.Observer != null && label.labelId == "label_0001") StatureReplayDiagnostics.Mark("programme:planned");
		SeedOpeningCatalogue();
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammeBreakouts))
			PlanBreakoutFollowUps(label);
		ProfessionalWritingMarket.ReconsiderPlanReminders(label, date, pipelineWeek);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammeMaterialSearch))
			ReviewProgrammeMaterialSearches(label, date);
		if (StatureReplayDiagnostics.Observer != null && label.labelId == "label_0001") StatureReplayDiagnostics.Mark("programme:material-reviewed");
		var remainingSlots = new Dictionary<ReleaseFormat, int>();
		var preparationSlots = new Dictionary<ReleaseFormat, int>();
		var preparedNow = new HashSet<ReleaseSlateItem>();
		// --slate-work-budget: the planned intentions are the budget, so their sessions and issues take no second draw.
		bool budget = LabelReleaseProgramme.UsesWorkBudget(label);
		foreach (var format in BothFormats) {
			if (budget) { remainingSlots[format] = preparationSlots[format] = int.MaxValue / 2; continue; }
			remainingSlots[format] = LabelReleaseProgramme.Slots(ProgrammeWeeklyRate(label, date, format),
				ProgrammeRoll(label, null, format.ToString(), pipelineWeek, 0));
			preparationSlots[format] = LabelReleaseProgramme.Slots(LabelReleaseProgramme.PreparationRate(label, ProgrammeWeeklyRate(label, date.AddDays(7), format)),
				ProgrammeRoll(label, null, format.ToString(), pipelineWeek + 1, 0));
			if (format != ReleaseFormat.Single) continue;
			// The financed work planned for these weeks also needs session and issue capacity to happen.
			remainingSlots[format] += HitFollowUpSlots(label, pipelineWeek);
			preparationSlots[format] += HitFollowUpSlots(label, pipelineWeek + 1);
		}
		Dictionary<string, SimulatedArtist> rosterById = null;
		int rosterByIdCount = label.roster.Count;
		if (rosterByIdCount > 8) {
			rosterById = new Dictionary<string, SimulatedArtist>(rosterByIdCount, StringComparer.Ordinal);
			foreach (var a in label.roster) if (a?.artistId != null) rosterById.TryAdd(a.artistId, a);
		}
		SimulatedArtist FindRosterArtist(string artistId) =>
			rosterById != null && label.roster.Count == rosterByIdCount
				? (artistId != null && rosterById.TryGetValue(artistId, out var found) ? found : null)
				: label.roster.FirstOrDefault(a => a.artistId == artistId);
		foreach (var item in ProgrammeWorkQueue(label, ProgrammeState.ItemsForLabel(label.labelId).Where(i => LabelReleaseProgramme.IsOpen(i) && i.State != ReleaseSlateState.AwaitingDelivery).OrderBy(i => i.IntendedWeek).ThenByDescending(i => i.Score))) {
			// A preceding LP advance can have closed another item in this materialized queue.
			if (!LabelReleaseProgramme.IsOpen(item)) continue;
			var artist = FindRosterArtist(item.ArtistId);
			if (artist == null || artist.contractSequence != item.ContractSequence || !GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist)) {
				ReviewSlate(item, ReleaseSlateState.Cancelled, "rights-or-artist-unavailable"); continue;
			}
			if (pipelineWeek - item.IntendedWeek > LabelReleaseProgramme.Horizon) { ReviewSlate(item, ReleaseSlateState.Cancelled, "window-expired"); continue; }
			if (item.Format == ReleaseFormat.Single && item.DueWeek > pipelineWeek + LabelReleaseProgramme.PreparationWeeks &&
				HitActCadence.WeeksSinceTop40(artist, pipelineWeek) <= 2 && pipelineWeek - ProgrammeClockFor(artist).SingleWeek >= LabelReleaseProgramme.SingleFloor) {
				int rushWeek = pipelineWeek + LabelReleaseProgramme.PreparationWeeks;
				item.ReadyWeek = Math.Min(item.ReadyWeek, rushWeek - 1);
				RescheduleProgrammeItem(item, rushWeek, item.State, "observed-breakout-rush-review");
			}
			// Opening intentions dated this week were prepared before the horizon began, in this week's dated slot.
			bool opening = item.IntendedWeek == item.ProposedWeek && pipelineWeek == item.IntendedWeek;
			if (pipelineWeek >= item.ReadyWeek && item.PreparedRecord == null && !opening && preparationSlots[item.Format] <= 0) {
				// Work queued behind the dated capacity holds no cash; it re-reserves when it reaches a slot, so a
				// backlog cannot starve the label's next intention of funds.
				RescheduleProgrammeItem(item, Math.Max(item.DueWeek, pipelineWeek + 1), ReleaseSlateState.Postponed, "preparation-capacity-unavailable"); continue;
			}
			if (item.ReservedMarketing <= 0 &&
				pipelineWeek >= Math.Min(item.IntendedWeek, item.DueWeek) - LabelReleaseProgramme.PreparationWeeks) {
				if (ReserveSlate(label, artist, item, date, out string shortfall)) ReviewSlate(item,
					item.PreparedRecord == null ? ReleaseSlateState.InPreparation : ReleaseSlateState.Scheduled, "work-and-cash-reserved");
				else if (pipelineWeek >= item.ReadyWeek) {
					// Short cash postpones the work; the window, not one week's balance, decides cancellation.
					RescheduleProgrammeItem(item, Math.Max(item.DueWeek, pipelineWeek + 1), ReleaseSlateState.Postponed, shortfall); continue;
				}
			}
			if (pipelineWeek >= item.ReadyWeek && item.PreparedRecord == null) {
				if (!PrepareSlateMaster(label, artist, date, item)) {
					if (pipelineWeek - item.IntendedWeek > LabelReleaseProgramme.Horizon) ReviewSlate(item, ReleaseSlateState.Cancelled, "preparation-window-expired");
						else RescheduleProgrammeItem(item, Math.Max(item.DueWeek, pipelineWeek + 1), ReleaseSlateState.Postponed, item.ProjectReview?.Action is "hold-for-stronger-material" or "await-material-delivery" ? item.ProjectReview.Action : "preparation-material-economics-or-funding");
					continue;
				}
				if (!opening) preparationSlots[item.Format]--;
				if (!LabelReleaseProgramme.IsOpen(item)) continue;
				preparedNow.Add(item);
			}
			if (item.State == ReleaseSlateState.Ready) ReviewSlate(item, ReleaseSlateState.Scheduled, "dated-issue-slot");
			if (item.DueWeek > pipelineWeek) continue;
			if (pipelineWeek < LabelReleaseProgramme.EarliestIssueWeek(item)) {
				RescheduleProgrammeItem(item, LabelReleaseProgramme.EarliestIssueWeek(item), ReleaseSlateState.Postponed, "recorded-master-needs-issue-lead"); continue;
			}
			if (pipelineWeek - item.IntendedWeek > LabelReleaseProgramme.Horizon) { ReviewSlate(item, ReleaseSlateState.Cancelled, "window-expired"); continue; }
			if (remainingSlots[item.Format] <= 0) {
				RescheduleProgrammeItem(item, pipelineWeek + 1, ReleaseSlateState.Postponed, "issue-capacity-unavailable"); continue;
			}
			if (!IssueSlate(label, artist, item, date, remainingSlots)) {
				// Release reservations when a slot fails. Re-admit next week against the live cash and promotion books.
				RescheduleProgrammeItem(item, pipelineWeek + 1, ReleaseSlateState.Postponed, "material-economics-funding-or-availability");
			}
		}
		// Dated work left idle this week (an empty, failed or cash-short slot) prepares the next intentions early, and
		// issues ones prepared in an earlier week, so one failure does not push every later intention back a week.
		// Unused work is still not banked. Only intentions dated after this week qualify: a failure is not retried,
		// and a master is never recorded and issued in the same week. A work-budget label has no idle dated work.
		if (!budget) foreach (var item in ProgrammeWorkQueue(label, ProgrammeState.ItemsForLabel(label.labelId).Where(i => LabelReleaseProgramme.CanUseIdleSlot(i, pipelineWeek) && !preparedNow.Contains(i))
			.OrderBy(i => i.DueWeek).ThenByDescending(i => i.Score), idle: true)) {
			if (!LabelReleaseProgramme.IsOpen(item)) continue;
			if (preparationSlots[item.Format] <= 0 && remainingSlots[item.Format] <= 0) continue;
			var artist = FindRosterArtist(item.ArtistId);
			if (artist == null || artist.contractSequence != item.ContractSequence || !GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist)) continue;
			if (item.PreparedRecord == null) {
				if (preparationSlots[item.Format] <= 0) continue;
				if (item.ReservedMarketing <= 0) {
					if (!ReserveSlate(label, artist, item, date, out _)) continue;
					ReviewSlate(item, ReleaseSlateState.InPreparation, "work-and-cash-reserved");
				}
				if (!PrepareSlateMaster(label, artist, date, item)) {
					RescheduleProgrammeItem(item, item.DueWeek, ReleaseSlateState.Postponed, item.ProjectReview?.Action is "hold-for-stronger-material" or "await-material-delivery" ? item.ProjectReview.Action : "idle-preparation-material-economics-or-funding"); continue;
				}
				preparationSlots[item.Format]--;
				if (!LabelReleaseProgramme.IsOpen(item)) continue;
				ReviewSlate(item, ReleaseSlateState.Scheduled, "worked-ahead-into-idle-preparation");
				continue;
			}
			if (remainingSlots[item.Format] <= 0 || !CanProgrammeArtist(label, artist, item.Format, pipelineWeek)) continue;
			if (!IssueSlate(label, artist, item, date, remainingSlots))
				RescheduleProgrammeItem(item, item.DueWeek, ReleaseSlateState.Postponed, "idle-issue-material-economics-funding-or-availability");
		}
		PlanProgramme(label, date);
	}

	private float ProgrammeTaxAndServiceHold(AILabel label) => LabelReleaseProgramme.UsesGoingConcernReserve(label)
		? (float)LabelCorporateModel.ProgrammeTaxDue(label, TimeManager.Instance?.CurrentDate.month ?? 1, LabelReleaseProgramme.GoingConcernTaxMonths)
		: (float)LabelCorporateModel.TaxAndServiceReserve(label);

	// The slate's commitment reserve: the ordinary one, or its going-concern form under --slate-going-concern-reserve.
	internal float ProgrammeCommitmentReserve(AILabel label, ReleaseFormat? format = null) {
		// --midtier-distress-cuts: a failing firm's few protected singles answer only to bills already owed. Off: false.
		if (format == ReleaseFormat.Single && MidTierDistressCuts.InDistress(label) &&
			MidTierDistressCuts.ProtectsSingle(label, GetRecentReleasedRecordCount(label.labelId, MidTierDistressCuts.ProtectedWindowWeeks)))
			return (LabelPressingEconomics.PlantCredit ? label.outstandingPlantPayables : 0f) + ProgrammeCashReserved(label.labelId);
		float reserve = EconomicLabelLifecycle.CommitmentReserve(label, false);
		return LabelReleaseProgramme.UsesGoingConcernReserve(label)
			? reserve - (float)LabelCorporateModel.TaxAndServiceReserve(label) + ProgrammeTaxAndServiceHold(label) : reserve;
	}

	internal bool ReserveSlate(AILabel label, SimulatedArtist artist, ReleaseSlateItem item, GameDate date, out string shortfall, int? campaignWeek = null) {
		var decision = BuildDecisionContext(label, artist, date.year, date.month);
		float production = item.PreparedRecord != null ? 0 : item.Format == ReleaseFormat.Single ? decision.singleProductionCost : CalculateAlbumPriorCost(label, artist, date.year, decision);
		float pressing = item.PreparedRecord == null ? 0 : InitialRunReserve(label, item.PreparedRecord);
		float marketing = label.GetReleaseMarketingBudget(artist, "programme-reserve", date);
		if (LabelReleaseProgramme.CapacityEnabled) {
			var rates = LabelReleaseProgramme.MonthlyCapacity(label);
			marketing = Math.Min(marketing, Math.Min(AvailableProgrammeCampaign(label, campaignWeek ?? Math.Max(item.DueWeek, pipelineWeek), item),
				ProgrammePromotionPool(label) / Math.Max(1, rates.Singles + rates.Albums)));
			marketing *= LabelReleaseProgramme.CampaignStatusFactor(label);
		}
		shortfall = marketing <= 0 ? "promotion-congestion" : "insufficient-unreserved-cash";
		float ownHold = item != issuingSlateItem && ProgrammeState.ItemsForLabel(item.LabelId).Contains(item) && LabelReleaseProgramme.IsOpen(item)
			? item.ReservedProduction + item.ReservedMarketing + item.ReservedPressing : 0;
		if (marketing <= 0) return false;
		float unreserved = label.cashReserves - (ProgrammeCommitmentReserve(label, item.Format) - ownHold);
		// --hit-follow-up-finance: a hot act's follow-up may sell receivables for the missing cash (no-op otherwise).
		float factored = 0f;
		if (unreserved < production + marketing + pressing)
			unreserved += factored = FactorForHitFollowUp(label, artist, production + marketing + pressing - unreserved);
		// --programme-overdraft-funding: a hot act's release may draw the label's unused receivable-backed overdraft. 0 when off.
		if (unreserved < production + marketing + pressing && ProgrammeFundingRelief.OverdraftFunding && IsHotProgrammeAct(artist, pipelineWeek))
			unreserved += ProgrammeFundingRelief.Draw(production + marketing + pressing - unreserved, label.cashReserves, label.outstandingWholesaleReceivables);
		if (unreserved < production + marketing + pressing) {
			var parts = OnProgrammeCashShortfall != null ? LabelCorporateModel.TaxAndServiceParts(label) : default;
			if (OnProgrammeCashShortfall != null && LabelReleaseProgramme.UsesWorkBudget(label))
				OnProgrammeCashShortfall(new ProgrammeCashShortfall { Week = pipelineWeek, LabelId = label.labelId, Tier = label.tier.ToString(),
					Status = label.status.ToString(), SlotId = item.Id, ArtistId = artist.artistId, Format = item.Format, Cash = label.cashReserves,
					Overhead = label.GetMonthlyOverhead(), NegativeFlowHold = Math.Max(0f, -label.RecentMonthlyCashFlow) * 2f,
					PlantPayables = LabelPressingEconomics.PlantCredit ? label.outstandingPlantPayables : 0f,
					TaxAndService = ProgrammeTaxAndServiceHold(label), OtherProgrammeHolds = ProgrammeCashReserved(label.labelId) - ownHold,
					Production = production, Marketing = marketing, Pressing = pressing, Receivables = label.outstandingWholesaleReceivables, Factored = factored,
					TaxPayable = (float)parts.Payable, UnprovidedTax = (float)parts.Unprovided, CommercialHold = (float)parts.Commercial });
			return false;
		}
		// Only price bets that pass ordinary current funding. Do not label an existing cash shortfall a risk refusal.
		if (!PassesSingleCapitalRisk(label, artist, item, decision, marketing, unreserved)) {
			shortfall = "single-capital-risk";
			return false;
		}
		item.ReservedProduction = production; item.ReservedMarketing = marketing; item.ReservedPressing = pressing;
		return true;
	}

	// An LP may open with an advance single through the existing AlbumWithPromo project: the project's first
	// event, the single, uses the LP's dated slot and the LP drops after the existing gap. The single still
	// competes for production cash, the promotion pool and the act's single clock. Requiring a coincident free
	// single slot instead blocked ~90% of decisions on calendar accident, not on the researched selectivity.
	// Observation only: which issue-time gate refused a prepared master. Nothing reads it back.
	public event Action<ReleaseSlateItem, int, string> OnProgrammeIssueRefused;
	private string lastProgrammeIssueRefusal;

	private bool IssueSlate(AILabel label, SimulatedArtist artist, ReleaseSlateItem item, GameDate date, Dictionary<ReleaseFormat, int> remainingSlots) {
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProgrammeIssue);
		if (item.PreparedRecord == null || pipelineWeek < LabelReleaseProgramme.EarliestIssueWeek(item)) return false;
		// An idle slot may issue before the reserved date. Requote the actual launch window and live cash,
		// excluding this item's old holds; a future booking cannot authorize an unfunded launch today.
		bool funded = ReserveSlate(label, artist, item, date, out string shortfall, campaignWeek: pipelineWeek);
		bool success = false;
		programmeAdvanceSingleId = null;
		string refusal = !funded ? "reserve:" + shortfall : item.ReservedMarketing <= 0 ? "no-reserved-marketing" : null;
		if (funded && item.ReservedMarketing > 0 && CanProgrammeArtist(label, artist, item.Format, pipelineWeek)) {
			issuingSlateItem = item;
			programmeAdvanceSlot = item.Format == ReleaseFormat.Album;
			float campaign = Math.Min(item.ReservedMarketing, AvailableProgrammeCampaign(label, pipelineWeek));
			programmeCampaignBudget = campaign;
			lastProgrammeIssueRefusal = null;
			try { if (programmeCampaignBudget > 0) success = TryReleaseRecord(label, date, item.Format == ReleaseFormat.Single, artist, item.Format == ReleaseFormat.Album); }
			finally { issuingSlateItem = null; programmeCampaignBudget = null; programmeAdvanceSlot = false; }
			refusal = campaign <= 0 ? "campaign-budget-exhausted" : lastProgrammeIssueRefusal ?? "release-failed";
		} else refusal ??= "artist-spacing-or-eligibility";
		CountProgrammeAttempt(label, success);
		if (!success) { OnProgrammeIssueRefused?.Invoke(item, pipelineWeek, refusal); return false; }
		remainingSlots[item.Format]--;
		var issued = ChartManager.Instance.GetRecordRuntimeData(item.RecordId);
		if (issued != null && issued.baseRecord.labelId == item.LabelId && Math.Abs(issued.sunkProductionCost - item.PaidProduction) > .01f)
			throw new InvalidOperationException("Programme production must enter the issued record exactly once.");
		if (programmeAdvanceSingleId != null) {
			if (LabelReleaseProgramme.LinkAdvance) FulfilViaAdvance(item, programmeAdvanceSingleId);
			AwaitProgrammeDelivery(item);
		}
		else {
			item.ActualWeek = pipelineWeek; item.ActualDate = date;
			ReviewSlate(item, ReleaseSlateState.Issued, "issued-through-existing-finance-and-catalogue");
		}
		return true;
	}

	internal void AwaitProgrammeDelivery(ReleaseSlateItem item) {
		// The existing LP project now owns the recorded master and its outstanding costs.
		item.PreparedRecord = null;
		item.ReservedProduction = item.ReservedMarketing = item.ReservedPressing = 0;
		item.ActualWeek = 0; item.ActualDate = default;
		ReviewSlate(item, ReleaseSlateState.AwaitingDelivery, "advance-single-issued-awaiting-lp");
	}

	internal void CompleteProgrammeDelivery(string recordId, GameDate date, int? actualWeek = null) {
		if (ProgrammeState == null) return;
		var item = ProgrammeState.Items.FirstOrDefault(i => i.RecordId == recordId && i.State == ReleaseSlateState.AwaitingDelivery);
		if (item == null) return;
		item.ActualWeek = actualWeek ?? pipelineWeek; item.ActualDate = date;
		ReviewSlate(item, ReleaseSlateState.Issued, "issued-delayed-lp");
	}

	internal void ReconcileProgrammeDelivery(ReleaseSlateItem item, AlbumProject project) {
		if (project == null || project.terminalState == AlbumProjectTerminalState.Cancelled) {
			ReviewSlate(item, ReleaseSlateState.Cancelled, project == null ? "lp-project-missing" : "lp-project-cancelled");
		} else if (project.terminalState == AlbumProjectTerminalState.Released) {
			CompleteProgrammeDelivery(item.RecordId, project.dropDate, project.dropWeek);
		}
	}

	private void CountProgrammeAttempt(AILabel label, bool success) {
		WeeklyReleaseRollsFired++;
		if (success) WeeklySuccessfulReleases++; else WeeklyFailedReleaseRolls++;
		RecordReleaseAttempt(label.tier, success, !success && lastReleaseAttemptFailedArtistSelection);
	}

	private void MaintainProgramme() {
		ProgrammeState ??= new();
		MaintainDevelopment();
		if (LabelReleaseProgramme.CapacityEnabled && !ProgrammeState.CampaignsInitialized) {
			foreach (var group in ChartManager.Instance.GetAllRecords().GroupBy(r => r.baseRecord.labelId)) {
				var label = GetLabel(group.Key);
				if (label == null || label.isPlayerOwned) continue;
				var recent = group.Where(r => r.weeksSinceRelease < LabelReleaseProgramme.CampaignWeeks).ToList();
				float alreadyBooked = ProgrammeState.CampaignsForLabel(label.labelId).Where(c => c.Week <= pipelineWeek &&
					pipelineWeek < c.Week + LabelReleaseProgramme.CampaignWeeks).Sum(c => c.Spend);
				int unbooked = recent.Count(r => ProgrammeState.CampaignForRecord(r.baseRecord.recordId) == null);
				float share = Math.Max(0, ProgrammePromotionPool(label) - alreadyBooked) / Math.Max(1, unbooked);
				foreach (var record in group) {
					if (ProgrammeState.CampaignForRecord(record.baseRecord.recordId) != null) continue;
					float spend = recent.Contains(record) ? share : 0;
					ProgrammeState.Campaigns.Add(new ProgrammeCampaign { LabelId = label.labelId, RecordId = record.baseRecord.recordId,
						Week = pipelineWeek - record.weeksSinceRelease, Spend = spend,
						Share = Math.Clamp(spend / Math.Max(1f, label.GetStandardMarketingBudget()), 0, 1) });
				}
			}
			ProgrammeState.CampaignsInitialized = true;
		}
		foreach (var item in ProgrammeState.Items.Where(i => i.State == ReleaseSlateState.AwaitingDelivery ||
			i.State == ReleaseSlateState.Issued && i.Reason == "issued-advance-single-lp-to-follow")) {
			// v28 saves from the earlier implementation prematurely marked these LPs issued.
			if (item.State == ReleaseSlateState.Issued) AwaitProgrammeDelivery(item);
			AlbumProject proj = item.RecordId != null && projectByRecordId.TryGetValue(item.RecordId, out var indexed) &&
				indexed.albumRecord?.recordId == item.RecordId
				? indexed
				: albumProjects.FirstOrDefault(p => p.albumRecord?.recordId == item.RecordId);
			ReconcileProgrammeDelivery(item, proj);
		}
		foreach (var item in ProgrammeState.Items.Where(LabelReleaseProgramme.IsOpen)) {
			// Contract/ownership changes are handled by the existing project transfer/delivery service.
			if (item.State == ReleaseSlateState.AwaitingDelivery) continue;
			var label = GetLabel(item.LabelId);
			if (label?.IsActive != true || label.isPlayerOwned) ReviewSlate(item, ReleaseSlateState.Cancelled, "label-inactive-or-player-owned");
			else if (!label.roster.Any(a => a.artistId == item.ArtistId && a.contractSequence == item.ContractSequence && GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(a)))
				ReviewSlate(item, ReleaseSlateState.Cancelled, "rights-or-artist-unavailable");
		}
		// Keep terminal reviews for 52 weeks; campaigns retain only scalar history needed by live records.
		ProgrammeState.Items.RemoveAll(i => !LabelReleaseProgramme.IsOpen(i) && pipelineWeek - i.LastReviewWeek > 52);
		ChartManager cm = ChartManager.Instance;
		ProgrammeState.Campaigns.RemoveAll(c => pipelineWeek >= c.Week + LabelReleaseProgramme.CampaignWeeks &&
			(cm == null || cm.GetRecordRuntimeData(c.RecordId) == null));
		var artists = aiLabels.SelectMany(l => l.roster).Select(a => a.artistId).ToHashSet(StringComparer.Ordinal);
		foreach (string id in ProgrammeState.Clocks.Keys.Where(id => !artists.Contains(id)).ToList()) ProgrammeState.Clocks.Remove(id);
	}
}
