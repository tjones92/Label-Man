using System;
using System.Linq;
using Godot;

/// <summary>Checks World Events E0 (table, priority arbiter, trigger bus, save/load, non-single conviction hook)
/// and E1 (1960 payola hearings -> jock visit -> federal misdemeanour law, election bet &amp; portrait).</summary>
public partial class WorldEventsChecks : Node {
	private int passed;

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

			var desk = PlayerDesk.Instance;
			var clock = TimeManager.Instance;
			Check(desk != null && clock != null, "desk and clock exist");

			// 0. Static table integrity
			Check(WorldEvents.All.Count >= 18, "world events table populated");
			Check(WorldEvents.All.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count() == WorldEvents.All.Count, "event IDs are unique");
			Check(WorldEvents.Find(WorldEvents.PayolaLaw1960Id)?.Date == WorldEvents.PayolaLawDate, "payola law date matches table");
			Check(WorldEvents.Find(WorldEvents.JfkAssassination1963Id)?.Size == WorldEventSize.SetPiece, "JFK assassination is a SetPiece");
			Check(WorldEvents.Find(WorldEvents.RnbChartVanishes1963Id)?.EndDate == new GameDate(1965, 1, 30), "R&B chart gap end date matches");

			// 1. Trigger bus is inert without a player label (AI-inert invariant)
			desk.TriggerDistributionAbsorbForChecks(new DistributionDealTelemetry {
				resolution = DealResolution.Absorb,
				clientId = "ai_indie_0",
				clientName = "Silent Indie",
				distributorId = "ai_major_0",
				distributorName = "Big Major"
			});
			Check(desk.WorldEventTriggers.Count == 0, "triggers no-op when no player label exists");

			// Found a player label with Floria as holder so we can check the Nixon -> Kennedy portrait flip.
			Check(desk.FoundLabel("World Event Checks", "detroit", FoundingArchetype.PromoMan, out string message), message);
			desk.FoundLienForChecks(new PlayerDesk.PartyMemory { Where = PlayerDesk.PartyWhere.HotelBallroom, Who = PlayerDesk.PartyWho.MajorMan, Brag = PlayerDesk.PartyBrag.TheLabel, End = PlayerDesk.PartyEnd.CardTable }, PlayerDesk.LienHolder.Floria);

			// 2. Skip-stop priority arbiter checks
			desk.ClearSkipStopsForChecks();
			desk.FlagWorldEventStop("Headline only", EventType.NewsBreak, WorldEventSize.Headline, "hl_1");
			Check(desk.ProbeSkipStopForChecks() == null, "headline never stops a skip");

			// Visit defers when an Operational stop is present on the same morning
			desk.FlagSkipStopWithPriority("Vinyl landed", EventType.PressingPlantDelivery, SkipStopPriority.Operational, sourceId: "op_1");
			desk.FlagWorldEventStop("A jock visits", EventType.NewsBreak, WorldEventSize.Visit, "visit_1");
			desk.FlagDawnPrompt("Hit boom", EventType.Reminder, "dawn_1");
			var stop1 = desk.ProbeSkipStopForChecks();
			Check(stop1.HasValue && stop1.Value.Title == "Vinyl landed" && stop1.Value.Type == EventType.PressingPlantDelivery,
				"operational stop wins over Visit and DawnPrompt");
			Check(desk.DeferredSkipStops.Any(d => d.SourceId == "visit_1" && d.TargetDay == desk.SceneDay + 1),
				"Visit defers by 1 day behind operational stop");
			Check(desk.DeferredSkipStops.Any(d => d.SourceId == "dawn_1" && d.TargetDay == desk.SceneDay + 1),
				"DawnPrompt defers by 1 day behind operational stop");

			// SetPiece wins immediately and defers Visit + DawnPrompt
			desk.ClearSkipStopsForChecks();
			desk.FlagWorldEventStop("Set piece day", EventType.NewsBreak, WorldEventSize.SetPiece, "sp_1");
			desk.FlagWorldEventStop("Second visit", EventType.NewsBreak, WorldEventSize.Visit, "visit_2");
			desk.FlagDawnPrompt("Doctor's orders", EventType.Reminder, "dawn_2");
			var stop2 = desk.ProbeSkipStopForChecks();
			Check(stop2.HasValue && stop2.Value.Title == "Set piece day", "SetPiece dominates morning stop");
			Check(desk.DeferredSkipStops.Any(d => d.SourceId == "visit_2"), "SetPiece defers Visit");
			Check(desk.DeferredSkipStops.Any(d => d.SourceId == "dawn_2"), "SetPiece defers DawnPrompt");

			// Multiple Visits don't stack: first claims morning, second defers
			desk.ClearSkipStopsForChecks();
			desk.FlagWorldEventStop("Visit A", EventType.NewsBreak, WorldEventSize.Visit, "va");
			desk.FlagWorldEventStop("Visit B", EventType.NewsBreak, WorldEventSize.Visit, "vb");
			desk.FlagDawnPrompt("Prompt C", EventType.Reminder, "pc");
			var stop3 = desk.ProbeSkipStopForChecks();
			Check(stop3.HasValue && stop3.Value.Title == "Visit A", "first Visit wins when no SetPiece or Operational stop");
			Check(desk.DeferredSkipStops.Any(d => d.SourceId == "vb") && desk.DeferredSkipStops.Any(d => d.SourceId == "pc"),
				"second Visit and DawnPrompt defer instead of stacking");

			// Clear deferred queue before E1 dated checks
			var cleanState = desk.CaptureState();
			cleanState.WorldEvents.DeferredStops.Clear();
			Check(desk.RestoreState(cleanState, out message), message);

			// 3. E1: Payola hearings -> jock visit (clean path -> Never Pay a Jock conviction!) -> federal law
			desk.RunWorldEventsAtDawnForChecks(new GameDate(1960, 2, 8));
			Check(desk.IsPayolaHearingsSituationActive, "Feb 1960 opens payola hearings situation");
			Check(desk.HasSeenWorldEvent(WorldEvents.PayolaHearings1960Id), "payola hearings marked seen");
			Check(desk.PendingWorldEvents.Count == 0, "hearings start needs no written choice");

			desk.RunWorldEventsAtDawnForChecks(new GameDate(1960, 3, 14));
			Check(desk.HasSeenWorldEvent(WorldEvents.PayolaJockVisit1960Id), "Mar 1960 jock visit fires");
			Check(desk.ConvictionOffers.Any(o => o.Id == PlayerDesk.NeverPayAJockId),
				"clean books during payola visit offers Never Pay a Jock conviction");
			Check(desk.ConvictionEvidenceFor(PlayerDesk.NeverPayAJockId).Count >= 1,
				"non-single conviction evidence recorded for Never Pay a Jock");
			Check(desk.AnswerWorldEvent(WorldEvents.PayolaJockVisit1960Id, "hold_line", out message), message);
			Check(desk.WorldEventAnswer(WorldEvents.PayolaJockVisit1960Id) == "hold_line", "jock visit answer persisted");

			// Adopt and hold Never Pay a Jock, then verify external verdict hook
			Check(desk.TryMullConviction(PlayerDesk.NeverPayAJockId), "adopt Never Pay a Jock conviction");
			clock.SkipDays(24);
			Check(desk.OccupiedConvictions.Any(c => c.Offer.Id == PlayerDesk.NeverPayAJockId && c.IsHeld),
				"Never Pay a Jock reaches Held state");
			Check(desk.ResolveExternalConvictionVerdict(PlayerDesk.NeverPayAJockId, ConvictionVerdict.Vindicated,
				"Held clean books through the hearings.", new GameDate(1960, 6, 30)),
				"external conviction verdict stamps directly without ConvictionTrial");
			Check(desk.OccupiedConvictions.First(c => c.Offer.Id == PlayerDesk.NeverPayAJockId).Verdict == ConvictionVerdict.Vindicated,
				"Never Pay a Jock verdict is Vindicated");

			// Payola law penalty floor check (Public Law 86-752)
			Check(!PayolaLedger.IsFederalPayolaLawActive(1960, 9, 12), "law inactive on 12 Sep 1960");
			Check(PayolaLedger.IsFederalPayolaLawActive(1960, 9, 13), "law active on 13 Sep 1960");
			Check(PayolaLedger.SeverityOf(0.2f, federalLawActive: false) == ScandalSeverity.Warning, "pre-law low roll is Warning");
			Check(PayolaLedger.SeverityOf(0.2f, federalLawActive: true) == ScandalSeverity.Fine, "post-law low roll floored at Fine");
			Check(PayolaLedger.Penalty(ScandalSeverity.Fine, 100f, federalLawActive: true) >
				PayolaLedger.Penalty(ScandalSeverity.Fine, 100f, federalLawActive: false),
				"post-law fine includes misdemeanour penalty floor");

			desk.RunWorldEventsAtDawnForChecks(WorldEvents.PayolaLawDate);
			Check(!desk.IsPayolaHearingsSituationActive, "13 Sep 1960 closes payola hearings situation");
			Check(desk.HasSeenWorldEvent(WorldEvents.PayolaLaw1960Id), "payola law event seen");

			// 4. E1: Election night bet & Floria portrait flip (Nixon -> Kennedy)
			desk.Label.cashReserves = 500f;
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Election1960Date);
			Check(desk.HolderPortraitOnWall == "Richard Nixon", "Floria hangs Nixon's portrait on election night");
			Check(desk.AnswerWorldEvent(WorldEvents.Election1960Id, "bet_kennedy", out message), message);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Election1960Date.AddDays(1));
			Check(Mathf.Abs(desk.Label.cashReserves - 520f) < 0.01f, "Kennedy bet pays out +$20 the morning after");
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Inauguration1961Date);
			Check(desk.HolderPortraitOnWall == "John F. Kennedy", "Floria flips portrait to Kennedy by Inauguration Day");

			// 5. Trigger bus: British #1 and Major buyouts (fires once, stores real IDs, escalates at 3 absorbs)
			var britishRec = new RecordRuntimeData {
				baseRecord = new Record {
					recordId = "uk_hit_1", title = "Mersey Beat", artistId = "uk_band_1", artistName = "The Ferrymen",
					labelId = "parlophone", primaryGenre = Genre.BritishBeat
				}
			};
			desk.TriggerRecordNo1ForChecks(britishRec);
			desk.TriggerRecordNo1ForChecks(britishRec);
			Check(desk.WorldEventTriggers.Count(t => t.EventId == WorldEvents.BritishFirstNo1Id) == 1,
				"British #1 trigger fires exactly once");
			Check(desk.ConvictionEvidenceFor("british_wave_coming").Count == 1,
				"British #1 trigger records non-single conviction evidence");

			desk.TriggerDistributionAbsorbForChecks(new DistributionDealTelemetry {
				resolution = DealResolution.Absorb, clientId = "indie_1", clientName = "Harbor Records",
				distributorId = "major_1", distributorName = "Crown Columbia"
			});
			Check(desk.HasSeenWorldEvent(WorldEvents.FirstMajorBuyoutId), "first buyout fires headline event");
			Check(!desk.HasSeenWorldEvent(WorldEvents.BuyoutWaveId), "single buyout does not trigger wave situation");
			desk.TriggerDistributionAbsorbForChecks(new DistributionDealTelemetry {
				resolution = DealResolution.Absorb, clientId = "indie_2", clientName = "Cinder Wax",
				distributorId = "major_1", distributorName = "Crown Columbia"
			});
			desk.TriggerDistributionAbsorbForChecks(new DistributionDealTelemetry {
				resolution = DealResolution.Absorb, clientId = "indie_3", clientName = "Pier Discs",
				distributorId = "major_2", distributorName = "Atlantic"
			});
			Check(desk.HasSeenWorldEvent(WorldEvents.BuyoutWaveId), "three buyouts in a year open Buyout Wave situation");

			// 6. Save/Load round-trip (including JSON serialization like real save files)
			var saved = desk.CaptureState();
			Check(saved.WorldEvents != null, "CaptureState includes WorldEvents");
			string weJson = System.Text.Json.JsonSerializer.Serialize(saved.WorldEvents, SaveGameService.TestJsonOptions);
			saved.WorldEvents = System.Text.Json.JsonSerializer.Deserialize<WorldEventsSaveData>(weJson, SaveGameService.TestJsonOptions);
			string cdJson = System.Text.Json.JsonSerializer.Serialize(saved.ConvictionDrawer, SaveGameService.TestJsonOptions);
			saved.ConvictionDrawer = System.Text.Json.JsonSerializer.Deserialize<ConvictionDrawerSaveData>(cdJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.HolderPortraitOnWall == "John F. Kennedy", "portrait survives save/load");
			Check(desk.HasSeenWorldEvent(WorldEvents.PayolaLaw1960Id), "seen IDs survive save/load");
			Check(desk.WorldEventAnswer(WorldEvents.PayolaJockVisit1960Id) == "hold_line", "answers survive save/load");
			Check(desk.WorldEventTriggers.Any(t => t.EntityId == "uk_hit_1"), "triggers survive save/load");
			Check(desk.ConvictionEvidenceFor(PlayerDesk.NeverPayAJockId).Count >= 2, "external conviction evidence survives save/load");

			// 7. Backward-compatible restore from pre-feature save (WorldEvents == null)
			saved.WorldEvents = null;
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.PendingWorldEvents.Count == 0 && desk.WorldEventTriggers.Count == 0, "null WorldEvents restores cleanly");

			// 8. Paid payola branch check (resetting world events & conviction drawer on the active label)
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			saved.ConvictionDrawer = new ConvictionDrawerSaveData();
			Check(desk.RestoreState(saved, out message), message);
			desk.Label.cashReserves = 500f;
			desk.MarkPlayerPayolaPlaced(new GameDate(1960, 2, 1));
			desk.RunWorldEventsAtDawnForChecks(new GameDate(1960, 3, 14));
			Check(!desk.ConvictionOffers.Any(o => o.Id == PlayerDesk.NeverPayAJockId),
				"paid books do NOT offer Never Pay a Jock");
			Check(desk.AnswerWorldEvent(WorldEvents.PayolaJockVisit1960Id, "tidy_ledger", out message), message);
			Check(Mathf.Abs(desk.Label.cashReserves - (500f - WorldEvents.PayolaTidyLedgerCost)) < 0.01f,
				"tidying the ledger charges $35");

			// 9. E3: 5-card personal-event deck pacing & true-fact gating
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			desk.ClearSkipStopsForChecks();
			// Ensure 2 signed acts so deck_same_dress is eligible even without a released single.
			var poolActs = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive).Take(2).ToList();
			desk.Label.roster.Clear();
			desk.Label.roster.AddRange(poolActs);
			Check(!desk.CanDrawDeckCard(new GameDate(1963, 11, 20)), "deck blocked within 3 days of Nov 22 SetPiece");
			Check(!desk.CanDrawDeckCard(new GameDate(1960, 12, 30)), "deck blocked within 3 days of December sitting");
			Check(desk.CanDrawDeckCard(new GameDate(1960, 5, 10)), "deck eligible on quiet May 1960 morning with 2 acts");
			Check(desk.TryDrawDeckCardForChecks(new GameDate(1960, 5, 10), force: true), "force-draw first deck card");
			Check(desk.DeckCardsShown == 1 && desk.PendingWorldEvents.Count == 1, "deck card delivered as pending notecard");
			var firstDeck = desk.PendingWorldEvents[0];
			Check(firstDeck.IsNotecard && !firstDeck.IsNewspaperSlip, "deck card styled as notecard");
			Check(!desk.CanDrawDeckCard(new GameDate(1960, 5, 12)), "deck cooldown blocks second stop within 7 days");
			Check(desk.AnswerWorldEvent(firstDeck.Id, firstDeck.Choices[0].Id, out message), message);
			Check(desk.DeckMemories.Count == 1, "answering deck card records memory");

			// 10. E2: November 1963 — all 5 holder scenes + portrait continuity + Memorial Outcry + Mourning
			foreach (var holder in Enum.GetValues<PlayerDesk.LienHolder>()) {
				saved = desk.CaptureState();
				saved.WorldEvents = new WorldEventsSaveData {
					PortraitOnWall = WorldEvents.HolderPortrait(holder, afterInauguration: true)
				};
				Check(desk.RestoreState(saved, out message), message);
				desk.FoundLienForChecks(new PlayerDesk.PartyMemory { Where = PlayerDesk.PartyWhere.HotelBallroom, Who = PlayerDesk.PartyWho.MajorMan, Brag = PlayerDesk.PartyBrag.TheLabel, End = PlayerDesk.PartyEnd.CardTable }, holder);
				desk.RunWorldEventsAtDawnForChecks(WorldEvents.JfkAssassinationDate);
				var jfk = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.JfkAssassination1963Id);
				Check(jfk != null && jfk.IsNewspaperSlip, $"{holder}: 22 Nov 1963 arrives as a newspaper slip");
				Check(jfk.Body.Contains("The meeting stands. He would have wanted it."), $"{holder}: ends with canonical line");
				if (holder == PlayerDesk.LienHolder.Floria)
					Check(jfk.Body.Contains("John F. Kennedy"), "Floria scene references Kennedy portrait planted in E1");
				Check(desk.JfkRadioSolemn, $"{holder}: marks desk radio solemn");
			}

			// 23 Nov memorial pitch: careful = zero outcry, rush = real CSV-backed outcry
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			desk.Label.cashReserves = 500f;
			desk.Label.reputation = 0.50f;
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.JfkMemorialPitchDate);
			Check(desk.AnswerWorldEvent(WorldEvents.JfkMemorialPitch1963Id, "careful_memorial", out message), message);
			Check(desk.OutcryReports.Count == 1 && desk.OutcryReports[0].NetPenalty == 0f, "careful memorial produces zero outcry");

			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			desk.Label.cashReserves = 500f;
			desk.Label.reputation = 0.50f;
			float repBefore = desk.Label.reputation;
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.JfkMemorialPitchDate);
			Check(desk.AnswerWorldEvent(WorldEvents.JfkMemorialPitch1963Id, "rush_memorial", out message), message);
			Check(desk.OutcryReports.Count == 1 && desk.OutcryReports[0].NetPenalty > 0f, "rush memorial triggers Outcry penalty");
			Check(desk.OutcryReports[0].RegionScores.Count >= 4, "Outcry evaluates multiple regions from BuyerPopulationCells1960.csv");
			Check(desk.Label.reputation < repBefore, "Outcry lowers label reputation");

			// 24 Nov mourning notice
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.JfkMourningNoticeDate);
			Check(desk.AnswerWorldEvent(WorldEvents.JfkMourningWeek1963Id, "hold_release", out message), message);
			Check(desk.HeldMourningRelease, "holding mourning release persists");

			// E2 + E3 JSON round-trip
			saved = desk.CaptureState();
			weJson = System.Text.Json.JsonSerializer.Serialize(saved.WorldEvents, SaveGameService.TestJsonOptions);
			saved.WorldEvents = System.Text.Json.JsonSerializer.Deserialize<WorldEventsSaveData>(weJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.OutcryReports.Count == 1 && desk.HeldMourningRelease, "Outcry reports and mourning hold survive JSON save/load");

			// 11. Diegetic UI slip & notecard construction check
			var uiMgr = new UIManager();
			var slipRec = new WorldEventRecord {
				Id = "ui_slip", Title = "22 November 1963", Sender = "The desk radio",
				Body = "The radio broke off.", SlipVerbs = "Check the phones.",
				Size = WorldEventSize.SetPiece, IsNewspaperSlip = true,
				Choices = new() { new("ok", "Fold the card") }
			};
			var slipNode = uiMgr.BuildWorldEventAttachmentForChecks(desk, slipRec);
			Check(slipNode != null && slipNode.Name == "WorldEventSlip_ui_slip", "newspaper slip UI builds cleanly");
			var cardRec = new WorldEventRecord {
				Id = "ui_card", Title = "Same suit", Sender = "The promoter",
				Body = "Two acts, one suit.", Size = WorldEventSize.Visit, IsNotecard = true,
				Choices = new() { new("a", "Buy spare suit"), new("b", "Split nights") }
			};
			var cardNode = uiMgr.BuildWorldEventAttachmentForChecks(desk, cardRec);
			Check(cardNode != null && cardNode.Name == "WorldEventCard_ui_card", "notecard UI builds cleanly");
			slipNode.QueueFree();
			cardNode.QueueFree();
			uiMgr.QueueFree();

			// 12. E3 polish: deck_same_dress uses "suit" for two male acts, "dress" for two female acts
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			var maleA = new SimulatedArtist { artistId = "m_a", stageName = "Ray & The Aces", isPlayerOwned = true, isActive = true, members = new() { new Musician { personId = "pm1", firstName = "Ray", lastName = "Gentry", isMale = true, isActive = true, birthYear = 1943, primaryRole = MusicianRole.Bass } } };
			var maleB = new SimulatedArtist { artistId = "m_b", stageName = "Melvin Allen", isPlayerOwned = true, isActive = true, members = new() { new Musician { personId = "pm2", firstName = "Melvin", lastName = "Allen", isMale = true, isActive = true, birthYear = 1942, primaryRole = MusicianRole.LeadGuitar } } };
			desk.Label.roster.Clear();
			desk.Label.roster.Add(maleA);
			desk.Label.roster.Add(maleB);
			desk.DeliverDeckCardForChecks(WorldEvents.DeckSameDressId, new GameDate(1960, 6, 15));
			var maleCard = desk.PendingWorldEvents.First(e => e.Id == WorldEvents.DeckSameDressId);
			Check(maleCard.Body.Contains("same suit") && !maleCard.Body.Contains("dress"), "two male acts wear same suit, not dress");
			Check(desk.AnswerWorldEvent(maleCard.Id, "back_headliner", out message), message);

			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			var femA = new SimulatedArtist { artistId = "f_a", stageName = "The Starlets", isPlayerOwned = true, isActive = true, members = new() { new Musician { personId = "pf1", firstName = "Ruby", lastName = "Lane", isMale = false, isActive = true, birthYear = 1942 } } };
			var femB = new SimulatedArtist { artistId = "f_b", stageName = "Betty Cole", isPlayerOwned = true, isActive = true, members = new() { new Musician { personId = "pf2", firstName = "Betty", lastName = "Cole", isMale = false, isActive = true, birthYear = 1943 } } };
			desk.Label.roster.Clear();
			desk.Label.roster.Add(femA);
			desk.Label.roster.Add(femB);
			desk.DeliverDeckCardForChecks(WorldEvents.DeckSameDressId, new GameDate(1960, 6, 15));
			var femCard = desk.PendingWorldEvents.First(e => e.Id == WorldEvents.DeckSameDressId);
			Check(femCard.Body.Contains("same dress"), "two female acts wear same dress");

			// 13. E5: R&B chart disappearance (30 Nov 1963 -> 30 Jan 1965)
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			Check(!TradeCharts.RnBListSuspended(new GameDate(1963, 11, 23)), "R&B list still printed on 23 Nov 1963");
			Check(TradeCharts.RnBListSuspended(WorldEvents.RnbChartVanishesDate), "R&B list suspended on 30 Nov 1963");
			Check(!TradeCharts.RnBListSuspended(WorldEvents.RnbChartReturnsDate), "R&B list back on 30 Jan 1965");
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.RnbChartVanishesDate);
			Check(desk.IsRnBChartGapActive && !desk.IsRnBChartAvailableOn(WorldEvents.RnbChartVanishesDate), "E5 opens R&B chart gap situation");
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.RnbChartReturnsDate);
			Check(!desk.IsRnBChartGapActive && desk.IsRnBChartAvailableOn(WorldEvents.RnbChartReturnsDate), "E5 closes R&B chart gap situation on return");

			// 14. E4: Vietnam, draft notice, service deaths (--enable-service-deaths), and Dec 1969 lottery
			Check(!BandLife.ServiceDeaths, "service deaths switch defaults OFF (AI-inert)");
			Check(BandLifeService.ServiceDeathTermChance(1967) > BandLifeService.ServiceDeathTermChance(1965), "1967 service death rate exceeds 1965");
			Check(Math.Abs(BandLifeService.ServiceDeathTermChance(1967) - (4289f / 228263f)) < 0.0001f, "1967 rate matches National Archives ratio");

			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			desk.Label.roster.Clear();
			desk.Label.roster.Add(maleA);
			desk.Label.roster.Add(maleB);
			desk.Label.cashReserves = 500f;

			// 26 Aug 1965 midnight wedding visit prefers bassist
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.MarriageExemptionDate);
			var wed = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.MarriageExemption1965Id);
			Check(wed != null && wed.Body.Contains("Ray Gentry"), "26 Aug 1965 visit picks the bassist");
			Check(desk.AnswerWorldEvent(wed.Id, "lend_ring_money", out message), message);
			Check(Mathf.Abs(desk.Label.cashReserves - (500f - WorldEvents.MarriageRingLoanCost)) < 0.01f, "ring loan deducts $25");

			// Draft notice visit
			desk.DeliverDraftNoticeForChecks(maleA, maleA.members[0], new GameDate(1966, 3, 1));
			var notice = desk.PendingWorldEvents.FirstOrDefault(e => e.Id.StartsWith(WorldEvents.DraftNoticeId, StringComparison.Ordinal));
			Check(notice != null && notice.Choices.Count == 4, "draft notice offers 4 choices including Fixer's doctor");
			Check(desk.AnswerWorldEvent(notice.Id, "hold_chair", out message), message);

			// Service death resolves strictly before ReturnAway and delivers visit card
			var draftedMember = maleB.members[0];
			draftedMember.lifeState = MemberLifeState.Drafted;
			draftedMember.lifeStateUntilYear = 1969;
			BandLifeService.RecordServiceDeath(draftedMember, maleB, inPool: false, 1968, week: -1, summary: null);
			Check(draftedMember.lifeState == MemberLifeState.Deceased && draftedMember.deathChannel == DeathChannel.Service && !draftedMember.isActive,
				"service death transitions drafted member to Deceased/Service without returning him");
			Check(desk.PendingWorldEvents.Any(e => e.Id == WorldEvents.ServiceDeathVisitId + "_" + draftedMember.personId),
				"service death triggers player visit card");

			// 1 Dec 1969 draft lottery keyed draws + JSON round-trip
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.DraftLotteryDate);
			Check(desk.DraftLotteryNumbers.ContainsKey("pm1") && desk.DraftLotteryNumbers["pm1"] is >= 1 and <= 366,
				"1969 draft lottery assigns keyed 1-366 number");
			saved = desk.CaptureState();
			weJson = System.Text.Json.JsonSerializer.Serialize(saved.WorldEvents, SaveGameService.TestJsonOptions);
			saved.WorldEvents = System.Text.Json.JsonSerializer.Deserialize<WorldEventsSaveData>(weJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.DraftLotteryNumbers.ContainsKey("pm1"), "draft lottery numbers survive JSON save/load");

			// 15. E6: 1962-1969 spine (HardRoadRules, ExciseRepeal, Detroit SetPiece, 1968, Apollo 11)
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);

			desk.RunWorldEventsAtDawnForChecks(new GameDate(1962, 10, 22));
			Check(desk.ActiveWorldSituations.Contains(WorldEvents.CubanCrisis1962Id), "Cuban Missile Crisis opens situation");
			desk.RunWorldEventsAtDawnForChecks(new GameDate(1962, 10, 28));
			Check(!desk.ActiveWorldSituations.Contains(WorldEvents.CubanCrisis1962Id), "Cuban Missile Crisis closes on 28 Oct");

			// Civil Rights Act consumes HardRoadRules.FactsFor
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.CivilRightsActDate);
			var cra = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.CivilRightsAct1964Id);
			Check(cra != null && cra.IsNewspaperSlip && cra.Body.Contains("Memphis"), "Civil Rights Act slip pulls HardRoadRules facts");
			Check(desk.AnswerWorldEvent(cra.Id, "back_act", out message), message);

			// Excise repeal reads live SingleListPrice ($0.98 -> $0.94)
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.ExciseRepealDate);
			var excise = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.ExciseRepeal1965Id);
			Check(excise != null && excise.Body.Contains("$0.98") && excise.Body.Contains("$0.94"), "excise repeal reads live SingleListPrice");
			Check(desk.AnswerWorldEvent(excise.Id, "cut_price", out message), message);
			Check(desk.ExcisePriceChoice == "cut_price", "excise price choice persisted");

			// Home-city SetPiece escalation: label is based in Detroit
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Watts1965Date);
			Check(!desk.PendingWorldEvents.Any(e => e.Id == WorldEvents.Watts1965Id), "Watts stays Headline for a Detroit label");
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Detroit1967Date);
			var detroit = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.Detroit1967Id);
			Check(detroit != null && detroit.Size == WorldEventSize.SetPiece && detroit.IsNewspaperSlip, "Detroit 1967 escalates to home-city SetPiece");
			Check(desk.AnswerWorldEvent(detroit.Id, "check_on_acts", out message), message);

			// FM, Monterey, Rolling Stone, Woodstock, Altamont
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.FmRuleActiveDate);
			Check(desk.AnswerWorldEvent(WorldEvents.FmRuleActive1967Id, "send_full_lp", out message), message);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Monterey1967Date);
			Check(desk.AnswerWorldEvent(WorldEvents.Monterey1967Id, "send_to_monterey", out message), message);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.RollingStone1967Date);
			Check(desk.AnswerWorldEvent(WorldEvents.RollingStone1967Id, "take_interview", out message), message);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Woodstock1969Date);
			Check(desk.AnswerWorldEvent(WorldEvents.Woodstock1969Id, "send_to_woodstock", out message), message);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Altamont1969Date);
			Check(desk.HasSeenWorldEvent(WorldEvents.Altamont1969Id), "Altamont headline recorded");

			// 1968: King (Kubiak jukeboxes), RFK, Chicago DNC
			desk.FoundLienForChecks(new PlayerDesk.PartyMemory { Where = PlayerDesk.PartyWhere.BarBackRoom, Who = PlayerDesk.PartyWho.RouteMan, Brag = PlayerDesk.PartyBrag.Money, End = PlayerDesk.PartyEnd.Car }, PlayerDesk.LienHolder.Kubiak);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.KingAssassinationDate);
			var king = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.KingAssassination1968Id);
			Check(king != null && king.Size == WorldEventSize.SetPiece && king.Body.Contains("jukeboxes burned"), "King SetPiece renders Kubiak jukebox line");
			Check(desk.AnswerWorldEvent(king.Id, "listen_and_change", out message), message);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.RfkAssassinationDate);
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.ChicagoDncDate);
			Check(desk.HasSeenWorldEvent(WorldEvents.RfkAssassination1968Id) && desk.HasSeenWorldEvent(WorldEvents.ChicagoDnc1968Id), "RFK and Chicago headlines recorded");

			// Apollo 11 SetPiece (4 choices, persists through JSON)
			desk.RunWorldEventsAtDawnForChecks(WorldEvents.Apollo11Date);
			var apollo = desk.PendingWorldEvents.FirstOrDefault(e => e.Id == WorldEvents.Apollo11_1969Id);
			Check(apollo != null && apollo.Size == WorldEventSize.SetPiece && apollo.Choices.Count == 4, "Apollo 11 offers 4 watch locations");
			Check(desk.AnswerWorldEvent(apollo.Id, "watch_holder", out message), message);
			saved = desk.CaptureState();
			weJson = System.Text.Json.JsonSerializer.Serialize(saved.WorldEvents, SaveGameService.TestJsonOptions);
			saved.WorldEvents = System.Text.Json.JsonSerializer.Deserialize<WorldEventsSaveData>(weJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.Apollo11WatchSpot == "watch_holder" && desk.ExcisePriceChoice == "cut_price", "E6 choices survive JSON save/load");

			// 16. E3 20-card deck expansion + topical record / rush acetate pass
			Check(PlayerDesk.DeckCardCount == 20, "E3 deck expanded to 20 cards");
			Check(PlayerDesk.AllDeckCardIdsForChecks.Distinct(StringComparer.Ordinal).Count() == 20, "all 20 deck card IDs unique");
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			desk.Label.cashReserves = 500f;
			desk.DeliverDeckCardForChecks(WorldEvents.DeckDjDaughterWeddingId, new GameDate(1961, 3, 1));
			Check(desk.AnswerWorldEvent(WorldEvents.DeckDjDaughterWeddingId, "send_band", out message), message);
			desk.DeliverDeckCardForChecks(WorldEvents.DeckImposterBandId, new GameDate(1961, 3, 15));
			Check(desk.AnswerWorldEvent(WorldEvents.DeckImposterBandId, "call_lawyer", out message), message);
			desk.DeliverDeckCardForChecks(WorldEvents.DeckWrongRoyaltyStubId, new GameDate(1961, 4, 1));
			Check(desk.AnswerWorldEvent(WorldEvents.DeckWrongRoyaltyStubId, "return_unread", out message), message);
			Check(desk.DeckMemories.Count == 3, "new E3 deck cards record memories");

			// Topical headline opens 14-day window (never stops skip), rush acetate pays & feeds Outcry
			desk.ClearSkipStopsForChecks();
			desk.RunWorldEventsAtDawnForChecks(new GameDate(1961, 10, 1)); // Maris hits 61
			Check(desk.ProbeSkipStopForChecks() == null, "topical headline never stops a skip");
			Check(desk.ActiveTopicalWindow != null && desk.ActiveTopicalWindow.EventId == WorldEvents.TopicalMaris61Id,
				"Maris headline opens 14-day topical window");
			Check(desk.CutTopicalRushAcetate(out message), message);
			Check(desk.ActiveTopicalWindow == null, "rush acetate closes used topical window");
			Check(desk.OutcryReports.Any(o => o.EventId == WorldEvents.TopicalMaris61Id && o.Causes.HasFlag(OutcryCause.RushedDays)),
				"topical rush acetate feeds Outcry");

			// Marilyn headline carries extra BraggedProfit cause
			desk.RunWorldEventsAtDawnForChecks(new GameDate(1962, 8, 5));
			Check(desk.ActiveTopicalWindow?.EventId == WorldEvents.TopicalMarilynId, "Marilyn headline opens topical window");
			Check(desk.CutTopicalRushAcetate(out message), message);
			Check(desk.OutcryReports.Any(o => o.EventId == WorldEvents.TopicalMarilynId && o.Causes.HasFlag(OutcryCause.BraggedProfit)),
				"Marilyn rush acetate flags BraggedProfit outcry cause");

			saved = desk.CaptureState();
			weJson = System.Text.Json.JsonSerializer.Serialize(saved.WorldEvents, SaveGameService.TestJsonOptions);
			saved.WorldEvents = System.Text.Json.JsonSerializer.Deserialize<WorldEventsSaveData>(weJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.OutcryReports.Count >= 2, "topical rush acetate Outcry reports survive JSON save/load");

			// 17. Buyouts suitor arc (Noticed -> Dinner -> TheTurn -> Squeeze -> CoolsOff) + retired sale + holder guards
			saved = desk.CaptureState();
			saved.WorldEvents = new WorldEventsSaveData();
			Check(desk.RestoreState(saved, out message), message);
			var suitorMajor = ChartManager.Instance.GetAllLabels().First(l => l.tier == LabelTier.Major && l.IsActive);
			desk.StartSuitorForChecks(suitorMajor);
			Check(desk.ActiveSuitor != null && desk.ActiveSuitor.Stage == SuitorStage.Noticed, "suitor starts in Noticed");
			Check(desk.AdvanceSuitorFromNoticed(checkStreet: true, out message), message);
			Check(desk.ActiveSuitor.Stage == SuitorStage.Dinner, "Noticed advances to Dinner");
			Check(desk.AnswerSuitorDinner(attend: false, out message), message);
			Check(desk.ActiveSuitor.Stage == SuitorStage.Dinner && desk.ActiveSuitor.Refusals == 1, "first dinner stall increments refusals");
			Check(desk.AnswerSuitorDinner(attend: true, out message), message);
			Check(desk.ActiveSuitor.Stage == SuitorStage.TheTurn, "attending dinner advances to TheTurn");
			Check(desk.TalkSuitorDownToSupport(ExecutiveVoice.Fixer, out message), message);
			Check(desk.ActiveSuitor.Stage is SuitorStage.CoolsOff or SuitorStage.Squeeze, "TheTurn 2d6 check resolves to support or squeeze");

			// Exercise Squeeze + IRS lien holder guard + redirect to rival
			desk.StartSuitorForChecks(suitorMajor);
			desk.AdvanceSuitorFromNoticed(false, out _);
			desk.AnswerSuitorDinner(false, out _);
			desk.AnswerSuitorDinner(false, out _);
			Check(desk.ActiveSuitor.Stage == SuitorStage.Squeeze, "stalling twice escalates to Squeeze");
			desk.Legal.Taxes.LienFiled = true;
			Check(desk.AnswerSuitorSqueeze("holder_approach", out message) && message.Contains("tax lien"), "IRS tax lien blocks paper transfer");
			desk.Legal.Taxes.LienFiled = false;
			Check(desk.AnswerSuitorSqueeze("holder_approach", out message) && desk.ActiveSuitor.ApproachedHolder, "holder temperament recorded when unblocked");
			Check(desk.AnswerSuitorSqueeze("redirect_to_rival", out message) && desk.ActiveSuitor.Stage == SuitorStage.CoolsOff && desk.ActiveSuitor.RedirectedToRival,
				"redirecting to a rival cools off the suitor");

			// JSON round-trip of Suitor state
			saved = desk.CaptureState();
			weJson = System.Text.Json.JsonSerializer.Serialize(saved.WorldEvents, SaveGameService.TestJsonOptions);
			saved.WorldEvents = System.Text.Json.JsonSerializer.Deserialize<WorldEventsSaveData>(weJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check(desk.ActiveSuitor?.RedirectedToRival == true, "suitor state survives JSON save/load");

			// Retired SellLabelToDistributor refuses sale even with valid active deal & opened RenewalPaper
			desk.Label.activeDeal = new DistributionDeal { distributorId = suitorMajor.labelId };
			desk.Office.RenewalPaper = new DistributionPaper { DistributorId = suitorMajor.labelId, BuyOut = 25000f, Signed = false, LastDay = desk.SceneDay + 30 };
			Check(!desk.SellLabelToDistributor(out message) && !desk.IsGameOver && message.Contains("don't sell"),
				$"SellLabelToDistributor is retired and never ends the run (got: {message})");

			GD.Print($"WORLD_EVENTS_CHECKS_PASS ({passed} assertions)");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr("WORLD_EVENTS_CHECKS_FAIL: " + ex);
			GetTree().Quit(1);
		}
	}

	private void Check(bool condition, string label) {
		if (!condition) throw new InvalidOperationException($"Check failed: {label}");
		passed++;
	}
}
