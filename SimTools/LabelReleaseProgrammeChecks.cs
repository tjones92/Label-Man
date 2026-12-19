using System;
using System.Linq;
using System.Text.Json;
using Godot;

public static class LabelReleaseProgrammeChecks {
	public static void CheckLiveState() {
		var manager = CompetitorManager.Instance;
		var state = manager.ProgrammeState;
		if (state == null) throw new InvalidOperationException("Enabled programme has no saved state.");
		if (state.Items.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != state.Items.Count)
			throw new InvalidOperationException("Duplicate dated slate slot.");
		foreach (var item in state.Items) {
			if ((item.State == ReleaseSlateState.Issued && item.ActualWeek < LabelReleaseProgramme.EarliestIssueWeek(item)) ||
				(item.State == ReleaseSlateState.AwaitingDelivery && item.LastReviewWeek < LabelReleaseProgramme.EarliestIssueWeek(item)))
				throw new InvalidOperationException("A recorded master must retain its issue lead, including an advance-single launch.");
			if (item.State == ReleaseSlateState.AwaitingDelivery && (item.Format != ReleaseFormat.Album || item.PreparedRecord != null ||
				item.ActualWeek != 0 || item.ReservedProduction != 0 || item.ReservedMarketing != 0 || item.ReservedPressing != 0))
				throw new InvalidOperationException("An awaiting LP must leave delivery and commitments with its existing project.");
			if (item.State is ReleaseSlateState.Ready or ReleaseSlateState.Scheduled && item.PreparedRecord == null)
				throw new InvalidOperationException("A ready slate item must carry its recorded master.");
			if (item.PreparedRecord != null && (item.PreparedRecord.recordId != item.RecordId || item.ReservedProduction != 0))
				throw new InvalidOperationException("Prepared master identity or prepaid production hold changed.");
			if (item.PaidProduction < 0 || item.ReservedProduction < 0 || item.ReservedMarketing < 0 || item.ReservedPressing < 0)
				throw new InvalidOperationException("Negative programme resource.");
			if (item.State == ReleaseSlateState.Issued && manager.GetLabel(item.LabelId) is { } label) {
				var issued = ChartManager.Instance.GetRecordRuntimeData(item.RecordId);
				// Later initial-pressing invoices also enter sunkProductionCost through the existing plant ledger.
				if (issued != null && issued.baseRecord.labelId == label.labelId && issued.sunkProductionCost + .01f < item.PaidProduction)
					throw new InvalidOperationException($"Issued master lost its prepaid production cost: slot={item.Id} record={item.RecordId} format={item.Format} sunk={issued.sunkProductionCost} paid={item.PaidProduction} role={issued.baseRecord.projectRole}");
			}
		}
		GD.Print($"LABEL_RELEASE_PROGRAMME_LIVE passed items={state.Items.Count} prepared={state.Items.Count(i => i.PreparedRecord != null)}");
	}

	public static void Run() {
		int checks = 0;
		void Check(bool value, string message) { if (!value) throw new InvalidOperationException("Release programme: " + message); checks++; }
		var manager = CompetitorManager.Instance;
		bool allocation = LabelReleaseProgramme.AllocationEnabled, capacity = LabelReleaseProgramme.CapacityEnabled;
		var previous = manager.ProgrammeState;
		try {
			var prospect = new SimulatedArtist { contractSequence = 1, contractStartWeek = 4 };
			var singlePlan = new ArtistDevelopmentPlan { Purpose = SigningPurpose.ImmediateSingle, Slot = "held" };
			Check(singlePlan.OrdinaryLp(ReleaseFormat.Album, true) && !singlePlan.OrdinaryLp(ReleaseFormat.Single, true)
				&& !singlePlan.OrdinaryLp(ReleaseFormat.Album, false), "ordinary LP alongside a booked single");
			Check(!new ArtistDevelopmentPlan { Purpose = SigningPurpose.LpArtist }.OrdinaryLp(ReleaseFormat.Album, true),
				"LP purposes still have to fund their project");
			var veteran = new SimulatedArtist { top40Hits = 3, top10Hits = 1, weeksSinceLastRelease = 26, contractExpiresWeek = 30 };
			var senior = LabelMemoryRead.Read(veteran, 20, 28, -1, false, 0);
			var fresh = LabelMemoryRead.Read(prospect, 20, 28, 20, false, MediaFollowerDemand.BookFloor);
			var older = LabelMemoryRead.Read(prospect, 20, 28, 4, false, MediaFollowerDemand.BookFloor);
			Check(fresh.Buzz == 1 && older.Buzz == 0 && older.Commitment > fresh.Commitment, "buzz fades as a promise ages");
			Check(senior.Retention > 0 && senior.Hits == 1 && LabelMemoryRead.Read(veteran, 20, 31, -1, false, 0).Retention == 0 &&
				LabelMemoryRead.Read(veteran, 20, 28, -1, true, 0).Retention == 0, "retention urgency requires a useful unbooked date");
			Check(LabelMemoryRead.Choose(new[] { (5f, fresh), (1f, older) }, false, false) == 1, "oldest eligible plan first");
			Check(LabelMemoryRead.Choose(new[] { (3f, senior), (1f, fresh) }, false, false) == 0, "veteran can keep the slot");
			Check(LabelMemoryRead.Choose(new[] { (2f, senior), (2f, older) }, false, false) == 1, "long wait can beat veteran");
			Check(LabelMemoryRead.Choose(new[] { (2f, senior), (2f, older) }, true, false) == 0, "due leader keeps date");
			Check(LabelMemoryRead.Choose(new[] { (3f, senior), (1f, older) }, false, true) == 1, "existing LP development priority");
			var incumbent = new LabelMemoryRead(-1, 0, 0, 0, 0);
			var bids = new[] { (4f, incumbent), (3f, fresh), (0f, older) };
			Check(LabelMemoryRead.Choose(bids, false, false) == 0 && LabelMemoryRead.Choose(bids, false, false, true) == 1,
				"younger bid gets a hearing only after an ordinary win");
			Check(LabelMemoryRead.Choose(bids, true, false, true) == 0 && LabelMemoryRead.Choose(bids, false, true, true) == 2,
				"second hearing protects due leader and LP precedence");
			Check(LabelMemoryRead.Choose(new[] { (4f, incumbent), (3f, fresh), (1f, older) }, false, false, true) == 2,
				"older winning plan keeps the slot");
			Check(LabelMemoryRead.Choose(new[] { (4f, incumbent), (4f - fresh.Bonus, fresh), (0f, older) }, false, false, true) == 0,
				"second pass needs strict improvement");
			LabelMemoryRead RiskAt(int date) => LabelMemoryRead.Read(veteran, 20, date, -1, false, 0, rightsPenalty: true, rightsRetention: true, coolHits: true);
			Check(RiskAt(26).RightsRisk == 0 && RiskAt(29).RightsRisk == .75f && RiskAt(30).RightsRisk == 1 &&
				RiskAt(30).Retention == 0 && RiskAt(31).RightsRisk == 1, "expiry boundary and preparation margin");
			var penalty = LabelMemoryRead.Read(veteran, 20, 28, -1, false, 0, rightsPenalty: true);
			var reduced = LabelMemoryRead.Read(veteran, 20, 28, -1, false, 0, rightsRetention: true);
			Check(penalty == (senior with { RightsRisk = .5f }) && reduced == (senior with { Retention = senior.Retention / 2 }),
				"booking penalty and retention reduction apply independently");
			Check(RiskAt(28) == (reduced with { RightsRisk = .5f }), "legacy rights score combines both adjustments once");
			veteran.consecutiveFlops = 3;
			Check(RiskAt(26).Hits == .5f && LabelMemoryRead.Read(veteran,20,26,-1,false,0).Hits == 1, "cool only the history premium");
			veteran.consecutiveFlops = 2;
			Check(RiskAt(26).Hits == 1, "keep premium through second miss");
			var room = new SceneRoomStanding { LastDay = 10, DrawSets = 2, DrawTotal = 28 };
			Check(LocalSceneRoomService.DrawStrength(room, 100, 10) == 1 && LocalSceneRoomService.DrawStrength(room, 200, 10) == .5f,
				"venue evidence uses average attributed arrivals and capacity");
			Check(LocalSceneRoomService.DrawStrength(room, 100, 9) == 0 && LocalSceneRoomService.DrawStrength(room, 100, 101) == 0,
				"no future or stale bills");
			Check(LabelMemoryRead.Read(prospect, 20, 28, 20, false, MediaFollowerDemand.BookFloor, .7f).Buzz == 1 &&
				LabelMemoryRead.Read(prospect, 20, 28, 20, false, 0, .7f).Buzz == .7f, "use strongest audience signal once");
			var sessionAct = new SimulatedArtist { artistId = "ar-test", studioPerformance = .8f, musicianship = .8f, songwritingAbility = .8f };
			Check(ArtistDevelopmentPlan.Classify(sessionAct, true, true) == SigningPurpose.FinishedMaster, "master deal takes precedence");
			Check(ArtistDevelopmentPlan.Classify(sessionAct, false, true) == SigningPurpose.LpArtist, "LP purpose");
			Check(ArtistDevelopmentPlan.Classify(sessionAct, false, false) == SigningPurpose.ImmediateSingle, "singles-only label");
			sessionAct.studioPerformance = .3f;
			sessionAct.momentum = 0;
			Check(ArtistDevelopmentPlan.Classify(sessionAct, false, false) == SigningPurpose.DevelopingPerformer, "development lead");
			Check(ArtistDevelopmentPlan.Verdict(.6f,.65f,1,ReleaseFormat.Single) == "approve", "approval band");
			Check(ArtistDevelopmentPlan.Verdict(.5f,.65f,1,ReleaseFormat.Single) == "recut", "one recut allowed");
			Check(ArtistDevelopmentPlan.Verdict(.5f,.65f,2,ReleaseFormat.Single) == "shelve", "no third session");
			Check(ArtistDevelopmentPlan.Verdict(.5f,.65f,1,ReleaseFormat.Album) == "shelve", "no whole LP recut");
			var arState = new ReleaseProgrammeState { Development = new() {
				["ar-test"] = new ArtistDevelopmentPlan { Slot = "booked", Label = "house", Artist = "ar-test", Desk = 2, Sequence = 1 }
			} };
			arState.Items.Add(new ReleaseSlateItem { ArtistId = "ar-test", Id = "booked", LabelId = "house", ContractSequence = 1,
				ReservedProduction = 2000, ReservedMarketing = 500 });
			arState = JsonSerializer.Deserialize<ReleaseProgrammeState>(JsonSerializer.Serialize(arState, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			manager.SetProgrammeForChecks(arState);
			manager.RescheduleProgrammeItem(arState.Items[0], 8, ReleaseSlateState.Postponed, "waiting");
			Check(arState.Development["ar-test"].Desk == 2 && manager.ProgrammeCashReserved("house") == 2000, "saved production commitment survives delay");
			arState.Items[0].ContractSequence++;
			manager.RescheduleProgrammeItem(arState.Items[0], 9, ReleaseSlateState.Postponed, "changed");
			Check(manager.ProgrammeCashReserved("house") == 0, "new contract cannot inherit old cash");
			var advanceLp = new ReleaseSlateItem { Format = ReleaseFormat.Album, LabelId = "house", ArtistId = "ar-test", ContractSequence = 1 };
			var linked = arState.Items[0];
			linked.Format = ReleaseFormat.Single;
			Check(manager.LinkedSingle(advanceLp) == null, "a changed deal cannot satisfy the original plan");
			linked.ContractSequence = 1;
			linked.ReservedProduction = 2000;
			manager.FulfilViaAdvance(advanceLp, null);
			Check(manager.LinkedSingle(advanceLp) == linked, "an LP without an issued advance leaves the booking intact");
			manager.FulfilViaAdvance(advanceLp, "advance-id");
			manager.FulfilViaAdvance(advanceLp, "duplicate");
			Check(linked.State == ReleaseSlateState.Cancelled && linked.AdvanceIssueId == "advance-id" &&
				linked.ReservedProduction == 0 && arState.Development.Count == 0 && LabelReleaseProgramme.IsOpen(advanceLp),
				"one advance frees the desk and cash without closing the LP");
			manager.SetProgrammeForChecks(previous);
			var opportunity = new ProgrammeClock();
			var protection = new ProgrammeClock();
			Check(!protection.ProtectOrRecordLoss("a",1), "the first loss is allowed");
			protection = JsonSerializer.Deserialize<ProgrammeClock>(
				JsonSerializer.Serialize(protection, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(protection.ProtectOrRecordLoss("a",1), "protection survives a save after displacement");
			protection.RecordSingleChoice();
			Check(protection.SingleOpportunityUsed && protection.ProtectedLabel == null && protection.ProtectedSequence == 0,
				"any single selection clears protection");
			Check(!protection.ProtectOrRecordLoss("a",1), "displacement is possible again after selection");
			Check(!protection.ProtectOrRecordLoss("b",1), "a transfer does not carry protection");
			Check(!protection.ProtectOrRecordLoss("b",2), "a new signing does not inherit protection");
			Check(protection.ProtectOrRecordLoss("b",2), "the new loss protects this signing");
			Check(!JsonSerializer.Serialize(new ProgrammeClock(), SaveGameService.TestJsonOptions).Contains("Protected"),
				"no extra fields in saved control clocks");
			bool Eligible(int week = 5) => LabelReleaseProgramme.FirstSingleCandidate(prospect, opportunity, week);
			Check(Eligible(4) && Eligible(55) && !Eligible(56) && !Eligible(3), "priority uses the first 52 signing weeks");
			opportunity.SingleOpportunityUsed = true;
			Check(!Eligible(), "a previous single choice consumes priority even after cancellation");
			string opportunitySave = JsonSerializer.Serialize(opportunity, SaveGameService.TestJsonOptions);
			Check(JsonSerializer.Deserialize<ProgrammeClock>(opportunitySave, SaveGameService.TestJsonOptions).SingleOpportunityUsed,
				"the opportunity stays consumed on resume");
			opportunity.SingleOpportunityUsed = false;
			Check(!JsonSerializer.Serialize(opportunity, SaveGameService.TestJsonOptions).Contains("SingleOpportunityUsed"),
				"control clocks have no priority save field");
			prospect.contractSequence = 2;
			Check(!Eligible(), "no priority after a re-signing");
			prospect.contractSequence = 1; prospect.contractStartWeek = 0;
			Check(!Eligible(), "opening roster cannot consume newcomer work");
			prospect.contractStartWeek = 4; prospect.isPlayerOwned = true;
			Check(!Eligible(), "player artists cannot claim AI priority");
			prospect.isPlayerOwned = false; prospect.releaseHistory.Add("lp");
			Check(!Eligible(), "an LP counts as a first release");
			prospect.releaseHistory.Clear(); prospect.releasedSingleIds.Add("single");
			Check(!Eligible(), "a known single precludes priority");
			prospect.releasedSingleIds.Clear(); prospect.publicHistory.Add(new PublicReleaseEntry());
			Check(!Eligible(), "archived releases preclude priority");
			var debut = new SimulatedArtist { contractSequence = 1, contractStartWeek = 10 };
			bool First(ReleaseFormat format, int last = 10) => LabelReleaseProgramme.IsFormatDebut(debut, format, last);
			Check(First(ReleaseFormat.Single) && First(ReleaseFormat.Album), "both formats start clear on a first live deal");
			Check(!First(ReleaseFormat.Single, 11), "a later live clock prevents a debut bypass");
			debut.releaseHistory.Add("single"); debut.releasedSingleIds.Add("single");
			Check(!First(ReleaseFormat.Single) && First(ReleaseFormat.Album), "same-week single starts only single spacing");
			debut.releaseHistory.Clear(); debut.releasedSingleIds.Clear(); debut.releaseHistory.Add("lp");
			Check(First(ReleaseFormat.Single) && !First(ReleaseFormat.Album), "same-week LP starts only LP spacing");
			debut.releaseHistory.Clear(); debut.publicHistory.Add(new PublicReleaseEntry { format = ReleaseFormat.Album });
			Check(!First(ReleaseFormat.Album), "public discography survives a retired master");
			debut.contractSequence = 2;
			Check(!First(ReleaseFormat.Single), "re-signings keep normal clocks");
			debut.contractSequence = 1; debut.contractStartWeek = 0;
			Check(!First(ReleaseFormat.Single, 0), "opening roster keeps its clocks");
			debut.contractStartWeek = 10; debut.isPlayerOwned = true;
			Check(!First(ReleaseFormat.Single), "player clocks are unchanged");
			LabelReleaseProgramme.SetForChecks(false, false); manager.SetProgrammeForChecks(null);
			Check(!LabelReleaseProgramme.HasState, "off path has no state");
			var clean = new CompetitorSaveData();
			Check(!JsonSerializer.Serialize(clean, SaveGameService.TestJsonOptions).Contains("ReleaseProgramme"), "off schema omits the new field");
			GameRandom.Seed(7712); float expected = GameRandom.Randf(); GameRandom.Seed(7712);
			double roll = LabelReleaseProgramme.Roll("label", "act", "1960-02-01:single:0", 5, 1);
			Check(expected == GameRandom.Randf(), "keyed decisions do not advance global RNG");
			Check(roll == LabelReleaseProgramme.Roll("label", "act", "1960-02-01:single:0", 5, 1), "same semantic identity replays");
			Check(roll != LabelReleaseProgramme.Roll("label", "other-act", "1960-02-01:single:0", 5, 1), "act identity separates decisions");
			Check(ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 13, true, 0) == 0 &&
				ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 26, true, 0) == 1,
				"a recent hit earns waiting priority only after its quarterly follow-up is due");
			Check(ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 104, true, 0) >
				ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 52, true, 0),
				"overdue priority keeps growing after the old age score caps");
			Check(ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Album, 104, true, 1) == 0 &&
				ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 26, false, 0) == 0,
				"LPs and acts without current draw receive no follow-up priority");
			Check(ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 26, false, .5f) == .5f,
				"following supplies continuous evidence without a new hit gate");
			var ordinary = new ReleaseSlateItem { Id = "ordinary", Format = ReleaseFormat.Single, ReadyWeek = 9 };
			var workLp = new ReleaseSlateItem { Id = "workLp", Format = ReleaseFormat.Album, ReadyWeek = 9 };
			var followUp = new ReleaseSlateItem { Id = "follow-up", Format = ReleaseFormat.Single, ReadyWeek = 9 };
			var futureWork = new ReleaseSlateItem { Id = "futureWork", Format = ReleaseFormat.Single, ReadyWeek = 20 };
			var atRisk = new ReleaseSlateItem { Format = ReleaseFormat.Single, IntendedWeek = 14, DueWeek = 14 };
			Check(LabelReleaseProgramme.CanRescueSingle(atRisk, 12, 14) &&
				!LabelReleaseProgramme.CanRescueSingle(atRisk, 13, 14) &&
				!LabelReleaseProgramme.CanRescueSingle(atRisk, 12, 15), "idle preparation needs time to issue before expiry and stops after renewal");
			var idleWork = ProgrammeFollowUpScheduling.OrderWork(new[] { futureWork, workLp, atRisk }, 12,
				i => LabelReleaseProgramme.CanRescueSingle(i, 12, 14) ? 1 : 0, idle: true);
			Check(idleWork.SequenceEqual(new[] { atRisk, workLp, futureWork }), "idle rescue leaves LP positions intact");
			Check(!LabelReleaseProgramme.CanRescueSingle(atRisk, 12, 14, mastersOnly: true),
				"two weeks left on the deal cannot accelerate studio work in masters-only mode");
			atRisk.PreparedRecord = new Record();
			atRisk.PreparedWeek = 12;
			Check(!LabelReleaseProgramme.CanRescueSingle(atRisk, 12, 14, mastersOnly: true) &&
				LabelReleaseProgramme.CanRescueSingle(atRisk, 13, 14, mastersOnly: true) &&
				!LabelReleaseProgramme.CanRescueSingle(atRisk, 14, 14, mastersOnly: true) &&
				!LabelReleaseProgramme.CanRescueSingle(atRisk, 13, 15, mastersOnly: true),
				"finished master respects lead time, expiry and renewal");
			Check(LabelReleaseProgramme.CanRescueSingle(atRisk, 13, 14) && !LabelReleaseProgramme.CanRescueSingle(atRisk, 14, 14),
				"prepared single can use the last week before expiry");
			var work = ProgrammeFollowUpScheduling.OrderWork(new[] { ordinary, workLp, followUp, futureWork }, 10,
				i => i == futureWork ? 100 : i == followUp ? 2 : 0);
			Check(work.SequenceEqual(new[] { followUp, workLp, ordinary, futureWork }),
				"due single work gains precedence while LP positions and future work remain protected");
			Check(ProgrammeFollowUpScheduling.OrderWork(new[] { ordinary, workLp, followUp }, 10, _ => 0)
				.SequenceEqual(new[] { ordinary, workLp, followUp }), "zero urgency preserves dated work order");
			Check(ProgrammeFollowUpScheduling.WorkPriority(12, true, 0) == 0 &&
				ProgrammeFollowUpScheduling.WorkPriority(13, true, 0) == 1,
				"work precedence begins at the quarterly due date, never before it");
			var materialDue = new ReleaseSlateItem { Format = ReleaseFormat.Single, IntendedWeek = 13, ReadyWeek = 12 };
			Check(ProgrammeFollowUpScheduling.RoutineFollowUpDue(materialDue, 12, 12, true, false, 0) &&
				!ProgrammeFollowUpScheduling.RoutineFollowUpDue(materialDue, 11, 11, true, false, 0),
				"a due hit can choose its own session with ordinary master lead, but cannot record before preparation");
			Check(!ProgrammeFollowUpScheduling.RoutineFollowUpDue(materialDue, 12, 12, false, false, 1000) &&
				ProgrammeFollowUpScheduling.RoutineFollowUpDue(materialDue, 12, 12, false, true, MediaFollowerDemand.BookFloor),
				"audience-backed own sessions require established standing and an observable order book scale");
			materialDue.MaterialSearch = new ProgrammeMaterialSearch { State = ProgrammeMaterialState.Pending };
			Check(!ProgrammeFollowUpScheduling.RoutineFollowUpDue(materialDue, 12, 12, true, true, 1000),
				"a due follow-up waits for an already ordered commission");
			materialDue.MaterialSearch = null; materialDue.Format = ReleaseFormat.Album;
			Check(!ProgrammeFollowUpScheduling.RoutineFollowUpDue(materialDue, 12, 12, true, true, 1000),
				"follow-up material timing leaves LP projects untouched");
			followUp.PreparedRecord = new Record(); followUp.DueWeek = 20;
			Check(ProgrammeFollowUpScheduling.OrderWork(new[] { ordinary, followUp }, 10, _ => 2)
				.SequenceEqual(new[] { ordinary, followUp }), "a prepared future launch cannot preempt due work");
			float waiting = ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 39, true, 0);
			Check(.7f + waiting > 1f + ProgrammeFollowUpScheduling.WaitingPriority(ReleaseFormat.Single, 13, true, 0),
				"an overdue established act can overtake a newly due star within the same single slot");
			var following = new MediaFollowingState();
			following.Regions["test"] = new FollowingRegion { Adult = 1000 };
			Check(ProgrammeFollowUpScheduling.AudienceOrders(following) == MediaFollowerDemand.RegionIntent(0, 1000, ReleaseFormat.Single) &&
				ProgrammeFollowUpScheduling.AudienceStrength(1, 0) == .01f,
				"the scheduling proxy uses current single audience rates and a floor for an empty national reference");
			var namedA = new AILabel { labelName = "Hickory Records", isHistorical = true, homeCityId = "nashville", foundedYear = 1955 };
			var namedB = new AILabel { labelName = "Hickory Records", isHistorical = false, homeCityId = "nashville", foundedYear = 1955 };
			Check(LabelReleaseProgramme.LabelIdentity(namedA) != LabelReleaseProgramme.LabelIdentity(namedB), "a procedural namesake must not share the historical firm's dated slot");
			Check(LabelReleaseProgramme.Slots(2.5f, .2) == 3 && LabelReleaseProgramme.Slots(2.5f, .8) == 2 && LabelReleaseProgramme.Slots(0, 0) == 0,
				"capacity supports zero and several slots without a carry bank");
			LabelReleaseProgramme.SetForChecks(true, true);
			var state = new ReleaseProgrammeState(); manager.SetProgrammeForChecks(state);
			var artist = new SimulatedArtist { artistId = "programme-check-act", weeksSinceLastRelease = 20 };
			manager.ObserveProgrammeRelease(artist, "single-check", ReleaseFormat.Single);
			int singleWeek = state.Clocks[artist.artistId].SingleWeek;
			state.Clocks[artist.artistId].SingleWeek -= 7;
			manager.ObserveProgrammeRelease(artist, "lp-check", ReleaseFormat.Album);
			Check(state.Clocks[artist.artistId].SingleWeek == singleWeek - 7 && state.Clocks[artist.artistId].AlbumWeek == singleWeek, "LP delivery leaves the single clock untouched");
			var label = ChartManager.Instance.GetAllLabels().First(l => !l.isPlayerOwned && l.IsActive);
			float cash = label.cashReserves;
			float baseReserve = EconomicLabelLifecycle.CommitmentReserve(label, false, includeProgramme: false);
			var item = new ReleaseSlateItem { Id = "programme-check-slot", LabelId = label.labelId, ArtistId = artist.artistId, Format = ReleaseFormat.Single,
				State = ReleaseSlateState.InPreparation, ReservedProduction = 123, ReservedMarketing = 45, IntendedWeek = 19, DueWeek = 20,
				IntendedDate = new GameDate(1960, 5, 13), Source = "hit-follow-up", Evidence = "observed-hit", Reason = "reserved" };
			state.Items.Add(item);
			Check(manager.ProgrammeCashReserved(label.labelId) == 168, "preparation holds production and promotion cash");
			Check(Math.Abs(EconomicLabelLifecycle.CommitmentReserve(label, false) - baseReserve - 168) < .1,
				"existing finance reserve sees programme holds");
			Check(EconomicLabelLifecycle.CommitmentReserve(label, false, includeProgramme: false) == baseReserve && label.cashReserves == cash,
				"the parent reserve excludes holds; planning creates no payment or funding");
			bool studioEnabled = StudioParentLabels.Enabled;
			try {
				StudioParentLabels.SetEnabledForChecks(true);
				var studio = new AILabel { labelId = "programme-studio-check", studioParent = StudioParentLabels.Mgm,
					tier = LabelTier.MidTier, status = LabelStatus.Stable, homeCityId = "new_york" };
				LabelCompanyAccounts.Open(studio);
				studio.cashReserves = EconomicLabelLifecycle.CommitmentReserve(studio, false, includeProgramme: false);
				var market = new AILabel { labelId = "programme-market-check", tier = LabelTier.Major };
				LabelCompanyAccounts.Open(market); market.company.lastStatement = new LabelCompanyStatement { recordGross = 1e6 };
				state.Items.Add(new ReleaseSlateItem { LabelId = studio.labelId, State = ReleaseSlateState.InPreparation, ReservedProduction = 5000, ReservedMarketing = 1000 });
				Check(StudioParentLabels.SupportMonth(studio, new[] { market, studio }, new GameDate(1960, 2, 1)) == 0,
					"an actual parent support review cannot fund a planned launch indirectly");
				state.Items.RemoveAt(state.Items.Count - 1);
			} finally { StudioParentLabels.SetEnabledForChecks(studioEnabled); }
			item.State = ReleaseSlateState.Cancelled;
			Check(manager.ProgrammeCashReserved(label.labelId) == 0, "cancellation frees the hold");
			item.State = ReleaseSlateState.Postponed; item.MissedFollowUp = true;
			state.PlannedThrough[label.labelId] = 22;
			state.Campaigns.Add(new ProgrammeCampaign { LabelId = label.labelId, RecordId = "check-record", Week = singleWeek, Spend = 50, Share = .25f });
			var runtime = new RecordRuntimeData { baseRecord = new Record { recordId = "check-record" } };
			Check(manager.ProgrammePushFactor(runtime) == .25f, "booked campaign divides ongoing label push");
			string json = JsonSerializer.Serialize(state, SaveGameService.TestJsonOptions);
			var restored = JsonSerializer.Deserialize<ReleaseProgrammeState>(json, SaveGameService.TestJsonOptions);
			Check(JsonSerializer.Serialize(restored, SaveGameService.TestJsonOptions) == json, "dates, reservations, clocks and bounded ledger round-trip");
			Check(restored.Items.Single().MissedFollowUp && restored.PlannedThrough[label.labelId] == 22, "misses and planning cursor persist");
			Check(SaveGameService.WritingVersion >= (LabelReleaseProgramme.LpAssemblyEnabled ? 30 : 28),
				"programme state requires at least save v28 (v30 with LP assembly); later active systems may require a newer version");
			if (OS.GetCmdlineUserArgs().Contains(SimulationArguments.DefaultSwitch))
				Check(LabelReleaseProgramme.WorkBudgetSingles > 0 && LabelReleaseProgramme.ProjectJudgementEnabled && RetailPurchaseEnvelope.Enabled,
					"ordinary LP programme profile includes work budgets, material judgement and the shared retail envelope");
			var timing = new ReleaseSlateItem { ProposedWeek = 5, IntendedWeek = 8, ReadyWeek = 7, PreparedWeek = 10 };
			Check(LabelReleaseProgramme.EarliestIssueWeek(timing) == 11, "overdue recording cannot issue in the session week");
			timing.PreparedWeek = 6;
			Check(LabelReleaseProgramme.EarliestIssueWeek(timing) == 7, "work prepared early may use next week's idle issue slot");
			timing.PreparedWeek = timing.IntendedWeek = timing.ProposedWeek;
			Check(LabelReleaseProgramme.EarliestIssueWeek(timing) == 5, "the first horizon keeps its opening work-in-hand exception");
			timing.PreparedWeek = 10;
			Check(LabelReleaseProgramme.EarliestIssueWeek(timing) == 11, "postponed opening work cannot reuse the opening exception");
			manager.RescheduleProgrammeItem(timing, 12, ReleaseSlateState.Postponed, "timing-check");
			var timingSave = JsonSerializer.Deserialize<ReleaseSlateItem>(JsonSerializer.Serialize(timing, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(timingSave.PreparedWeek == 10 && LabelReleaseProgramme.EarliestIssueWeek(timingSave) == 11,
				"rescheduling and save/load retain the actual session week");
			timing.PreparedWeek = null;
			var oldTiming = JsonSerializer.Deserialize<ReleaseSlateItem>(JsonSerializer.Serialize(timing, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(oldTiming.PreparedWeek == null && LabelReleaseProgramme.EarliestIssueWeek(oldTiming) == 7,
				"older saves retain their readiness boundary without inventing an actual session date");
			var delayed = new ReleaseSlateItem { Id = "delayed-lp-slot", LabelId = label.labelId, ArtistId = artist.artistId,
				Format = ReleaseFormat.Album, RecordId = "delayed-lp-master", PreparedRecord = new Record { recordId = "delayed-lp-master" },
				PaidProduction = 321, ReservedMarketing = 45, ReservedPressing = 90 };
			state.Items.Add(delayed);
			manager.AwaitProgrammeDelivery(delayed);
			Check(delayed.State == ReleaseSlateState.AwaitingDelivery && delayed.ActualWeek == 0 && delayed.PreparedRecord == null &&
				delayed.ReservedMarketing == 0 && delayed.ReservedPressing == 0 && delayed.PaidProduction == 321,
				"an advance single does not issue the LP or duplicate the project's master and holds");
			var pending = new AlbumProject { currentLabelId = "transferred-owner", terminalState = AlbumProjectTerminalState.PendingAtAuditEnd };
			manager.ReconcileProgrammeDelivery(delayed, pending);
			Check(delayed.State == ReleaseSlateState.AwaitingDelivery, "a transferred pending LP remains on its existing delivery path");
			var pendingSave = JsonSerializer.Deserialize<ReleaseSlateItem>(JsonSerializer.Serialize(delayed, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(pendingSave.State == ReleaseSlateState.AwaitingDelivery && pendingSave.ActualWeek == 0 && pendingSave.PaidProduction == 321,
				"awaiting delivery and its paid cost round-trip without inventing an issue date");
			var deliveryDate = new GameDate(1960, 6, 3);
			manager.CompleteProgrammeDelivery(delayed.RecordId, deliveryDate, singleWeek + 3);
			Check(delayed.State == ReleaseSlateState.Issued && delayed.ActualWeek == singleWeek + 3 && delayed.ActualDate == deliveryDate &&
				state.Clocks[artist.artistId].SingleWeek == singleWeek - 7, "the LP's actual delivery date leaves the single clock alone");
			manager.AwaitProgrammeDelivery(delayed);
			manager.ReconcileProgrammeDelivery(delayed, new AlbumProject { terminalState = AlbumProjectTerminalState.Cancelled });
			Check(delayed.State == ReleaseSlateState.Cancelled && delayed.PaidProduction == 321 && delayed.ActualWeek == 0,
				"cancelled LP delivery retains its paid cost without claiming a release");
			state.Campaigns.Clear();
			var lp = new Record { recordId = "campaign-lp-check", format = ReleaseFormat.Album };
			float lpSpend = label.GetStandardMarketingBudget() * .25f;
			manager.BookProgrammeCampaign(lp, null, label, lpSpend);
			manager.BookProgrammeCampaign(lp, null, label, lpSpend);
			Check(state.Campaigns.Count == 1 && state.Campaigns[0].Spend == lpSpend && label.cashReserves == cash,
				"LP campaign capacity is booked once; the existing project owns its cash payment");
			Check(Math.Abs(manager.ProgrammePushFactor(new RecordRuntimeData { baseRecord = lp }) - .25f) < .001f,
				"delayed LPs receive only their booked share of ongoing label promotion");
			var future = new ReleaseSlateItem { Id = "future-hold", LabelId = "future-promotion-check", Format = ReleaseFormat.Single,
				State = ReleaseSlateState.Scheduled, IntendedWeek = singleWeek + 4, DueWeek = singleWeek + 4,
				ReservedProduction = 15, ReservedMarketing = 70, ReservedPressing = 35, PreparedRecord = lp, PaidProduction = 321 };
			state.Items.Add(future);
			state.Campaigns.Add(new ProgrammeCampaign { LabelId = future.LabelId, RecordId = "future-campaign", Week = singleWeek + 2, Spend = 40 });
			Check(manager.ProgrammePromotionCommittedPeak(future.LabelId) == 110, "future holds and paid campaigns share one overlapping capacity audit");
			manager.RescheduleProgrammeItem(future, singleWeek + 6, ReleaseSlateState.Postponed, "issue-capacity-unavailable");
			Check(manager.ProgrammeCashReserved(future.LabelId) == 0 && future.PreparedRecord == lp && future.PaidProduction == 321 &&
				future.IntendedWeek == singleWeek + 4, "postponement frees all unspent holds while keeping the master, paid cost and original intention");
			Check(manager.ProgrammePromotionCommittedPeak(future.LabelId) == 40, "postponed reservations cannot congest their old or new campaign window");
			future.ReservedMarketing = 70;
			Check(manager.ProgrammePromotionCommittedPeak(future.LabelId) == 70, "a campaign ending on the revised date does not overlap its replacement");
			manager.RescheduleProgrammeItem(future, singleWeek + 3, ReleaseSlateState.Scheduled, "observed-breakout-rush-review");
			Check(manager.ProgrammePromotionCommittedPeak(future.LabelId) == 40 && future.DueWeek == singleWeek + 3,
				"rushing a release also frees its prior holds before readmission");
			var preparedQuote = new ReleaseSlateItem { Id = "prepared-quote", LabelId = label.labelId, Format = ReleaseFormat.Single,
				State = ReleaseSlateState.Scheduled, DueWeek = singleWeek + 2, PreparedRecord = lp };
			state.Items.Add(preparedQuote);
			try {
				label.cashReserves = 1e9f;
				Check(manager.ReserveSlate(label, label.roster.First(), preparedQuote, TimeManager.Instance.CurrentDate, out _),
					"a prepared master can reserve its remaining launch costs");
				Check(preparedQuote.ReservedProduction == 0 && (!LabelPressingEconomics.Enabled || preparedQuote.ReservedPressing > 0),
					"readmission restores pressing without reserving paid production again");
				float hold = preparedQuote.ReservedMarketing + preparedQuote.ReservedPressing;
				float otherReserve = EconomicLabelLifecycle.CommitmentReserve(label, false) - hold;
				label.cashReserves = otherReserve + hold + 1;
				Check(manager.ReserveSlate(label, label.roster.First(), preparedQuote, TimeManager.Instance.CurrentDate, out _),
					"requotes exclude their own cash and promotion holds");
				if (preparedQuote.ReservedPressing > 0) {
					label.cashReserves = otherReserve + preparedQuote.ReservedMarketing + preparedQuote.ReservedPressing * .5f;
					Check(!manager.ReserveSlate(label, label.roster.First(), preparedQuote, TimeManager.Instance.CurrentDate, out _),
						"marketing cash alone cannot fund a prepared master's pressing commitment");
				}
			} finally { label.cashReserves = cash; }
			var idle = new ReleaseSlateItem { LabelId = label.labelId, IntendedWeek = singleWeek + 8, DueWeek = singleWeek + 8,
				State = ReleaseSlateState.Scheduled, PreparedRecord = lp, PaidProduction = 321, PreparedWeek = singleWeek - 1 };
			state.Items.Add(idle);
			state.Campaigns.Clear();
			float pool = label.GetStandardMarketingBudget() * Math.Max(1f, Math.Min(4f, label.releasesPerMonth));
			state.Campaigns.Add(new ProgrammeCampaign { LabelId = label.labelId, RecordId = "saturated-current-campaign", Week = singleWeek, Spend = pool });
			try {
				label.cashReserves = 1e9f;
				Check(manager.ReserveSlate(label, label.roster.First(), idle, TimeManager.Instance.CurrentDate, out _),
					"future promotion can fit while today's pool is full");
				Check(!manager.ReserveSlate(label, label.roster.First(), idle, TimeManager.Instance.CurrentDate, out string congestion, campaignWeek: singleWeek) && congestion == "promotion-congestion",
					"an early launch cannot spend its future booking in today's full pool");
				manager.RescheduleProgrammeItem(idle, idle.DueWeek, ReleaseSlateState.Postponed, "idle-issue-material-economics-funding-or-availability");
				Check(idle.ReservedProduction == 0 && idle.ReservedMarketing == 0 && idle.ReservedPressing == 0 && idle.PreparedRecord == lp &&
					idle.PaidProduction == 321 && idle.PreparedWeek == singleWeek - 1 && idle.DueWeek == singleWeek + 8,
					"failed early issue frees its holds while retaining its original date and paid master");
				Check(!LabelReleaseProgramme.CanUseIdleSlot(idle, singleWeek), "work deferred this week cannot retry in the idle pass");
				Check(LabelReleaseProgramme.CanUseIdleSlot(idle, singleWeek + 1), "deferred work can be reconsidered next week");
				idle.State = ReleaseSlateState.Scheduled;
				Check(LabelReleaseProgramme.CanUseIdleSlot(idle, singleWeek), "another ready future intention may use idle work");
				idle.State = ReleaseSlateState.AwaitingDelivery;
				Check(!LabelReleaseProgramme.CanUseIdleSlot(idle, singleWeek), "a pending LP project cannot be attempted again by the idle pass");
			} finally { label.cashReserves = cash; }
			GD.Print($"LABEL_RELEASE_PROGRAMME_CHECK passed checks={checks} studio={StudioParentLabels.Enabled}");
		} finally { manager.SetProgrammeForChecks(previous); LabelReleaseProgramme.SetForChecks(allocation, capacity); }
	}
}
