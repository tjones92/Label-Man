using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>Exercises the conviction drawer through the desk, calendar, chart and office.</summary>
public partial class ConvictionDrawerChecks : Node {
	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			var desk = PlayerDesk.Instance;
			var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Drawer Checks", "detroit", FoundingArchetype.PromoMan, out var message), message);
			GameDate start = clock.CurrentDate;
			if (OS.GetEnvironment("CAPTURE_CONVICTION_DRAWER") == "1") {
				await CheckOfficeDrawer(desk);
				GD.Print("CONVICTION_OFFICE_VISUAL_PASS");
				GetTree().Quit();
				return;
			}
			CheckEarConvictions(desk, start);
			CheckSceneConvictions(desk, start);
			var state = desk.CaptureState();
			state.ConvictionDrawer = new ConvictionDrawerSaveData {
				Offer = new(PlayerDesk.ThisTimeForSureId, "This Time For Sure", ExecutiveVoice.Fixer, start, "fixture", "The Long Shot")
			};
			Check(desk.RestoreState(state, out message), message);
			int baseFixer = desk.BaseScore(ExecutiveVoice.Fixer);
			var act = ArtistManager.Instance.GetAllArtists().First(artist => artist.isActive && string.IsNullOrEmpty(artist.labelId));
			var master = desk.StageShelfMasterForChecks(act, "lean_fixture", "Fast Side", .7f, .7f);
			Check(desk.ConvictionPlaybackNoiseScale(master.Record.masterId) == 1f, "offered card leaves playback unchanged");
			Check(desk.TryMullConviction(PlayerDesk.ThisTimeForSureId), "adopt an offered card");
			Check(desk.IsVoicePreoccupied(ExecutiveVoice.Fixer) && !desk.IsVoicePreoccupied(ExecutiveVoice.Ear),
				"only the sponsor is preoccupied while mulling");
			Check(desk.PassTime(3, out message), message);
			Check(desk.ConvictionPoints(desk.ThisTimeCard) == 3, "three desk hours earn three points");
			Check(desk.PassTime(1, out message) && desk.ConvictionPoints(desk.ThisTimeCard) == 3, "daily idle cap");
			Check(desk.TryPullMullingConviction(PlayerDesk.ThisTimeForSureId), "pull a mulling card");
			Check(!desk.IsVoicePreoccupied(ExecutiveVoice.Fixer), "pulling frees the sponsor");
			Check(desk.TryMullConviction(PlayerDesk.ThisTimeForSureId) && desk.ConvictionPoints(desk.ThisTimeCard) == 0, "pull resets progress");
			AdvanceTo(clock, clock.CurrentDate.AddDays(24));
			Check((desk.ThisTimeCard?.IsHeld == true) && desk.ThisTimeCard?.HeldOn == start.AddDays(24), "calendar days hold the card");
			Check(!desk.IsVoicePreoccupied(ExecutiveVoice.Fixer), "holding frees the sponsor");
			Check(desk.BaseScore(ExecutiveVoice.Fixer) == baseFixer && desk.EffectiveInstinct(ExecutiveVoice.Fixer) == baseFixer + 1 &&
				desk.InstinctLedger.Last().Temporary, "holding improves the effective score without changing the saved base");
			Check(PlayerDesk.LeanPressQueueDays(10) == 8, "lean queue is twenty percent shorter");
			float[] axes = Enumerable.Repeat(.5f, SongProfile.AxisCount).ToArray();
			PolarObservation PlaybackRead() => PolarPlayerPerception.Observe(axes, .5f, .5f, .5f, .5f, desk.Label,
				"master:" + master.Record.masterId, "printed-performance" + PolarPlayerPerception.EarKind,
				"drawer-check", PolarEvidenceGate.Playback);
			var ordinaryRead = PlaybackRead();
			desk.Label.cashReserves = 10000;
			Check(desk.OrderPressing(master.Record.recordId, PlayerDesk.PressMinimumOrder, 0, out message), message);
			Check(desk.ConvictionPlaybackNoiseScale(master.Record.masterId) > 1f, "lean pressing makes its playback less precise");
			var leanRead = PlaybackRead();
			Check(leanRead.demandError > ordinaryRead.demandError && leanRead.identityError > ordinaryRead.identityError,
				"playback observations reflect the reduced precision even after a cached read");
			Check(desk.ConvictionPlaybackNoiseScale("another_master") == 1f, "other records retain their ordinary reads");
			Check(desk.CurrentConvictionVerdict == ConvictionVerdict.Unproven && desk.CanUseConvictionCounter("counter_fixture", PlayerDesk.PressMinimumOrder),
				"unproven conviction permits the labelled plant bluff");
			var beforeVerdicts = desk.CaptureState();
			var evidence = desk.CaptureState();
			evidence.ConvictionDrawer.Cards.Single(c => c.Offer.Id == PlayerDesk.ThisTimeForSureId).Trials.Add(new ConvictionTrial("hit", "Lean Hit", start, 100, true));
			evidence.ConvictionDrawer.Cards.Single(c => c.Offer.Id == PlayerDesk.ThisTimeForSureId).Trials.Add(new ConvictionTrial("flop1", "First Flop", start.AddDays(1), 100, false));
			evidence.ConvictionDrawer.Cards.Single(c => c.Offer.Id == PlayerDesk.ThisTimeForSureId).Trials.Add(new ConvictionTrial("flop2", "Second Flop", start.AddDays(2), 100, false));
			Check(desk.RestoreState(evidence, out message), message);
			var hit = new RecordRuntimeData { peakPosition = 30 };
			var flop = new RecordRuntimeData();
			desk.ReadConvictionTrials(100, id => id == "hit" ? hit : flop);
			desk.CloseConvictionQuarter(new GameDate(1960, 4, 1));
			Check(desk.CurrentConvictionVerdict == ConvictionVerdict.Contradicted && !desk.CanUseConvictionCounter("counter_fixture", 500),
				"fresh two-flop streak overrides a lean Top 40 and withdraws the counter");
			Check(desk.ConvictionPlaybackNoiseScale(master.Record.masterId) == 1.375f, "contradiction deepens the cost");
			desk.CloseConvictionQuarter(new GameDate(1960, 4, 1));
			Check(desk.ConvictionVerdicts.Count == 1, "quarter is scored only once");
			evidence = desk.CaptureState();
			evidence.ConvictionDrawer.Cards.Single(c => c.Offer.Id == PlayerDesk.ThisTimeForSureId).Trials.Add(new ConvictionTrial("hit2", "Another Lean Hit", start.AddDays(3), 102, true));
			Check(desk.RestoreState(evidence, out message), message);
			desk.ReadConvictionTrials(101, id => id == "hit2" ? hit : flop);
			desk.CloseConvictionQuarter(new GameDate(1960, 7, 1));
			Check(desk.CurrentConvictionVerdict == ConvictionVerdict.Vindicated && desk.CanUseConvictionCounter("counter_fixture", 500),
				"a fresh lean hit vindicates and grounds the plant counter");
			Check(PlayerDesk.LeanPressQueueDays(10, desk.CurrentConvictionVerdict) == 7, "vindication strengthens the gain");
			var verdictSave = desk.CaptureState();
			string verdictJson = JsonSerializer.Serialize(verdictSave.ConvictionDrawer, SaveGameService.TestJsonOptions);
			verdictSave.ConvictionDrawer = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(verdictJson, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(verdictSave, out message) && desk.ConvictionVerdicts.Count == 2 &&
				desk.CurrentConvictionVerdict == ConvictionVerdict.Vindicated, "verdict history survives serialization");
			Check(desk.TakeTradeNews().Count(line => line.StartsWith("QUARTERLY CONVICTION")) == 2 &&
				!desk.TakeTradeNews().Any(line => line.StartsWith("QUARTERLY CONVICTION")), "saved verdicts reach the paper exactly once");
			Check(desk.RestoreState(beforeVerdicts, out message), message);
			var counterMaster = desk.StageShelfMasterForChecks(act, "counter_fixture", "Another Side", .6f, .6f);
			int beforeCounter = desk.NowMinute;
			Check(desk.OrderPressing(counterMaster.Record.recordId, 500, 0, out message, convictionCounter: true) &&
				desk.NowMinute == beforeCounter + PlayerDesk.CounterMinutes, "plant bluff orders the run and spends five minutes");
			Check(desk.TryRenounceConviction(PlayerDesk.ThisTimeForSureId) && (desk.ThisTimeCard?.IsClearing == true) && !(desk.ThisTimeCard?.IsHeld == true),
				"renouncing immediately ends held state");
			Check(desk.EffectiveInstinct(ExecutiveVoice.Fixer) == baseFixer && desk.InstinctLedger.Last().Temporary &&
				desk.InstinctLedger.Last().Why.Contains("renounced"), "renouncing restores the base read and records the shift");
			Check(desk.ConvictionPlaybackNoiseScale(master.Record.masterId) == 1f, "renouncing immediately restores ordinary reads");
			Check(PlaybackRead().demandError == ordinaryRead.demandError, "ordinary cached playback returns on renunciation");
			Check(!desk.TryPullMullingConviction(PlayerDesk.ThisTimeForSureId), "clearing cannot be pulled as mulling");
			Check(desk.PassTime(3, out message), message);
			var saved = desk.CaptureState();
			string json = JsonSerializer.Serialize(saved.ConvictionDrawer, SaveGameService.TestJsonOptions);
			saved.ConvictionDrawer = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(json, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message), message);
			Check((desk.ThisTimeCard?.IsClearing == true) && desk.ConvictionPoints(desk.ThisTimeCard) == 3, "clearing progress survives serialization");
			clock.SkipDays(2);
			Check((desk.ThisTimeCard?.IsClearing == true), "clearing takes at least three days");
			clock.SkipDays(2);
			Check(!(desk.ThisTimeCard?.IsClearing == true) && desk.ConvictionScars.Count == 1 && desk.ThisTimeCard == null,
				"clearing frees the slot and records a scar");
			var scar = desk.ConvictionScars[0];
			Check(scar.CooldownUntil.year == scar.RenouncedOn.year + 1 && scar.Note.Contains("The Long Shot"),
				"scar identifies its source and one-year cooldown");
			saved = desk.CaptureState();
			json = JsonSerializer.Serialize(saved.ConvictionDrawer, SaveGameService.TestJsonOptions);
			saved.ConvictionDrawer = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(json, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(saved, out message) && desk.ConvictionScars[0] == scar, "scar survives serialization");
			await CheckOfficeDrawer(desk);
			CheckParallelDrawer(desk, clock);
			CheckLiveWurlitzer(desk, clock, act);
			CheckLiveGuitarPass(desk, clock);
			CheckBusinessConvictions(desk, clock, act);
			CheckRepertoireConvictions(desk, clock);
			GD.Print("CONVICTION_DRAWER_CHECKS_PASS");
			GetTree().Quit();
		} catch (Exception e) {
			GD.PrintErr("CONVICTION_DRAWER_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}

	private static void CheckEarConvictions(PlayerDesk desk, GameDate start) {
		var before = desk.CaptureState();
		var charts = ChartManager.Instance;
		var side = new Record {
			recordId = "ear-first", title = "First Cut", labelId = desk.Label.labelId, releaseDate = start,
			durationSeconds = 180, bSideDurationSeconds = 220, hookStrength = .70f,
			monoTakeEnsemble = .72f, hadPayola = true
		};
		var roundTrip = JsonSerializer.Deserialize<RecordSaveData>(
			JsonSerializer.Serialize(RecordSaveData.From(side), SaveGameService.TestJsonOptions),
			SaveGameService.TestJsonOptions).ToRecord();
		Check(roundTrip.durationSeconds == 180 && roundTrip.bSideDurationSeconds == 220 && roundTrip.monoTakeEnsemble == .72f &&
			roundTrip.hadPayola && PlayerDesk.CompactConvictionSingle(roundTrip), "duration, mono take and payola evidence survive a record save");
		roundTrip.genreTagIds = new[] { "novelty" };
		Check(!PlayerDesk.CompactConvictionSingle(roundTrip), "novelty is excluded from compact-single evidence");
		roundTrip.genreTagIds = Array.Empty<string>();
		roundTrip.durationSeconds = 0;
		Check(!PlayerDesk.CompactConvictionSingle(roundTrip), "unknown runtime is excluded from compact-single evidence");

		var first = new RecordRuntimeData(side) { currentPosition = 20 };
		desk.ReadEarTop40(charts, first, start);
		desk.ReadEarTop40(charts, first, start.AddDays(7));
		Check(!desk.ConvictionOffers.Any(), "payola disqualifies the tight mono hit and repeat weeks count only once toward two compact hits");
		var midpoint = desk.CaptureState();
		midpoint.ConvictionDrawer = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(
			JsonSerializer.Serialize(midpoint.ConvictionDrawer, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(desk.RestoreState(midpoint, out var message), message);
		desk.ReadEarTop40(charts, first, start.AddDays(7));
		Check(!desk.ConvictionOffers.Any(), "reload preserves the first compact hit without counting the same release again");
		var second = new RecordRuntimeData(new Record {
			recordId = "ear-second", title = "Second Cut", labelId = desk.Label.labelId, releaseDate = start,
			durationSeconds = 160, hookStrength = .75f, monoTakeEnsemble = .8f
		}) { currentPosition = 15 };
		desk.ReadEarTop40(charts, second, start.AddDays(14));
		Check(desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.CutItMonoId) &&
			desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.ThreeMinutesId && offer.SourceRecordTitle.Contains("First Cut")),
			"clean tight mono hit and second distinct compact hit earn separate cards");
		Check(desk.CompactRotationMultiplier(second.baseRecord, StationFormat.Top40) == 1, "offer alone does not affect radio");
		var singer = new Musician { isLeadVocalist = true, technicalSkill = .40f };
		var vocalGroup = new SimulatedArtist { type = ArtistType.VocalGroup, stageName = "The Test Voices", members = new() { singer } };
		desk.ConsiderMartiniOffer(second, vocalGroup, start, "No. 15 on the Hot 100");
		Check(!desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.MartiniId), "an unskilled vocal act cannot earn Martini");
		singer.technicalSkill = .80f;
		desk.ConsiderMartiniOffer(second, vocalGroup, start, "No. 5 in Regional Action");
		Check(desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.MartiniId && offer.Evidence.Contains("Regional Action")),
			"a skilled vocal act earns Martini from a regional placing");

		var weeks = Enumerable.Range(0, 8).Select(i => new ConvictionMarketWeek(start.AddDays(i * 7), 0, 100, new(),
			new(10, 6, 10, 3, 4, 12, 4, 4, 10, 4))).ToArray();
		foreach (var id in new[] { PlayerDesk.CutItMonoId, PlayerDesk.ThreeMinutesId, PlayerDesk.MartiniId }) {
			Check(PlayerDesk.ReadEarVerdict(id, weeks).Verdict == ConvictionVerdict.Vindicated, id + " scores its own evidence");
			Check(PlayerDesk.ReadEarVerdict(id, weeks.Take(1)).Verdict == ConvictionVerdict.Unproven, id + " rejects thin samples");
		}
		Check(desk.RestoreState(before, out message), message);
	}

	private static void CheckSceneConvictions(PlayerDesk desk, GameDate start) {
		var before = desk.CaptureState();
		var teen = new RecordRuntimeData(new Record { recordId = "youth-hit", title = "Pocket Change", labelId = desk.Label.labelId,
			primaryGenre = Genre.TeenPop }) { currentPosition = 101 };
		desk.ConsiderAllowanceOffer(teen, start);
		Check(!desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.AllowanceId), "bubbling-under does not earn Allowance");
		teen.currentPosition = 87;
		desk.ConsiderAllowanceOffer(teen, start);
		Check(desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.AllowanceId && offer.Evidence.Contains("87")),
			"teen-pop entry in the Hot 100 earns Allowance");

		var folk = new RecordRuntimeData(new Record { recordId = "folk-hit", title = "Little Lamp", labelId = desk.Label.labelId,
			primaryGenre = Genre.Folk });
		var row = new TradeChartRow { Record = folk, Rank = 12 };
		var release = new SceneConvictionRelease(folk.baseRecord.recordId, 8, "Coffeehouse", "Coffeehouse", "greatlakes",
			SceneReleaseSource.LiveBreakout, start);
		release = desk.ReadScenePlacing(release, row, "greatlakes", "Great Lakes", start);
		Check(release.FolkPlaced && desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.RealFolkId), "the acoustic room and regional placing earn Folk");
		Check(!release.LivePlaced && !release.Converted, "a chart placing outside the Top 10 does not earn Room");
		row.Rank = 5;
		folk.regionalData["greatlakes"] = new RegionalRecordData { breakoutStage = RegionalBreakoutStage.LocalTraction };
		release = desk.ReadScenePlacing(release, row, "greatlakes", "Great Lakes", start);
		Check(release.LivePlaced && release.Converted && desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.RoomNeverLiesId),
			"a Top 10 placing with traction in the scouted market earns Room");

		var outcomes = Enumerable.Repeat(new SceneConvictionOutcome(start, SceneReleaseSource.LiveBreakout, true), 3)
			.Concat(Enumerable.Repeat(new SceneConvictionOutcome(start, SceneReleaseSource.StudioLed, false), 3)).ToArray();
		var weeks = Enumerable.Range(0, 8).Select(i => new ConvictionMarketWeek(start.AddDays(i * 7), 0, 100, new(), Scene:
			new(8, 4, 1, 10, 24, i == 0 ? outcomes : Array.Empty<SceneConvictionOutcome>()))).ToArray();
		Check(PlayerDesk.ReadSceneConvictionVerdict(PlayerDesk.RealFolkId, weeks).Verdict == ConvictionVerdict.Vindicated,
			"Folk compares acoustic and electric regional slots");
		Check(PlayerDesk.ReadSceneConvictionVerdict(PlayerDesk.AllowanceId, weeks).Verdict == ConvictionVerdict.Contradicted,
			"Allowance compares youth and album-oriented Hot 100 slots");
		Check(PlayerDesk.ReadSceneConvictionVerdict(PlayerDesk.RoomNeverLiesId, weeks).Verdict == ConvictionVerdict.Vindicated &&
			PlayerDesk.ReadSceneConvictionVerdict(PlayerDesk.RoomNeverLiesId, weeks, start.AddDays(1)).Verdict == ConvictionVerdict.Unproven,
			"Room compares resolved releases and excludes singles from before adoption");

		var save = desk.CaptureState();
		save.ConvictionDrawer.Market.Scene.Releases.Add(release);
		save.ConvictionDrawer.Market.QuarterWeeks.AddRange(weeks);
		var loaded = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(
			JsonSerializer.Serialize(save.ConvictionDrawer, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(loaded.Market.Scene.Releases.Single() == release && loaded.Market.QuarterWeeks.Last(w => w.Scene?.Outcomes.Count > 0)
			.Scene.Outcomes.SequenceEqual(outcomes), "regional release and verdict evidence survive save and reload");
		Check(desk.RestoreState(before, out var message), message);
	}

	private static void CheckParallelDrawer(PlayerDesk desk, TimeManager clock) {
		var save = desk.CaptureState();
		GameDate today = clock.CurrentDate;
		void Add(string id, string title, ExecutiveVoice voice) => save.ConvictionDrawer.Cards.Add(new() {
			Offer = new(id, title, voice, today, id, title), NeedsAttention = true
		});
		Add(PlayerDesk.WurlitzerId, "Wurlitzer Democracy", ExecutiveVoice.Street);
		Add(PlayerDesk.GuitarBandsId, "Guitar Bands Are on the Way Out", ExecutiveVoice.Suit);
		Add(PlayerDesk.ThisTimeForSureId, "This Time For Sure", ExecutiveVoice.Fixer);
		Check(desk.RestoreState(save, out var message), message);
		Check(desk.ConvictionOffers.Count() == 3 && desk.HasConvictionNews, "three earned offers can wait");
		Check(desk.TryMullConviction(PlayerDesk.WurlitzerId, 1) && desk.TryMullConviction(PlayerDesk.GuitarBandsId, 0),
			"both starting slots accept an independent card");
		Check(!desk.TryMullConviction(PlayerDesk.ThisTimeForSureId) && desk.ConvictionOffers.Single().Id == PlayerDesk.ThisTimeForSureId,
			"a full drawer keeps the third offer waiting");
		Check(desk.PassTime(1, out message), message);
		Check(desk.OccupiedConvictions.All(c => desk.ConvictionPoints(c) == 1), "the same desk wait advances both cards");
		save = desk.CaptureState();
		save.ConvictionDrawer = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(
			JsonSerializer.Serialize(save.ConvictionDrawer, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(desk.RestoreState(save, out message) && desk.OccupiedConvictions.Select(c => c.Slot).SequenceEqual(new[] { 0, 1 }) &&
			desk.IsVoicePreoccupied(ExecutiveVoice.Street) && desk.IsVoicePreoccupied(ExecutiveVoice.Suit), "mulling cards and slots survive reload");
		AdvanceTo(clock, clock.CurrentDate.AddDays(24));
		Check(desk.OccupiedConvictions.All(c => c.IsHeld), "both cards become held through the calendar");
		Check(desk.GuitarDealNoise(Genre.TeenPop) < 1 && desk.GuitarDealNoise(Genre.GarageRock) > 1 &&
			desk.GuitarDealNoise(Genre.Country) == 1, "guitar card changes precision by genre");
		Check(desk.TryRenounceConviction(PlayerDesk.GuitarBandsId) && !desk.TryMullConviction(PlayerDesk.ThisTimeForSureId),
			"clearing keeps a slot occupied and the offer queued");
		Check(desk.GuitarDealNoise(Genre.TeenPop) == 1, "clearing immediately ends the deal effect");
		AdvanceTo(clock, clock.CurrentDate.AddDays(6));
		Check(desk.TryMullConviction(PlayerDesk.ThisTimeForSureId, 0) && desk.OccupiedConvictions.Single(c => c.Slot == 1).IsHeld,
			"clearing frees exactly its own slot");
		Check(PlayerDesk.ConvictionSlotsOn(new(1961, 12, 31)) == 2 && PlayerDesk.ConvictionSlotsOn(new(1962, 1, 1)) == 3 &&
			PlayerDesk.ConvictionSlotsOn(new(1964, 1, 1)) == 4 && PlayerDesk.ConvictionSlotsOn(new(1966, 1, 1)) == 5,
			"slot unlocks follow the founding calendar");

		var route = new ConvictionRegionalWeek(1, "single", "region", 20, 12, 23, .12f, .08f);
		Check(PlayerDesk.FormatJukeboxShare(.50001f) == "just over 50%" &&
			PlayerDesk.FormatJukeboxShare(.6f) == "60%", "jukebox receipt makes a narrow majority clear");
		Check(PlayerDesk.QualifiesForWurlitzer(new[] { route }) &&
			!PlayerDesk.QualifiesForWurlitzer(new[] { route with { Radio = .14f } }) &&
			!PlayerDesk.QualifiesForWurlitzer(new[] { route with { ChartUnits = 24 } }) &&
			!PlayerDesk.QualifiesForWurlitzer(new[] { route with { OperatorUnits = 11 } }), "Wurlitzer needs both majorities and the minimum operator sales");
		var weeks = Enumerable.Range(0, 8).Select(i => new ConvictionMarketWeek(today.AddDays(i * 7), 7, 100, new())).ToArray();
		Check(PlayerDesk.GuitarVerdict(weeks).Verdict == ConvictionVerdict.Vindicated &&
			PlayerDesk.GuitarVerdict(weeks.Select(w => w with { GuitarSlots = 13 })).Verdict == ConvictionVerdict.Contradicted &&
			PlayerDesk.GuitarVerdict(weeks.Select(w => w with { GuitarSlots = 8 })).Verdict == ConvictionVerdict.Unproven &&
			PlayerDesk.GuitarVerdict(weeks.Take(7)).Verdict == ConvictionVerdict.Unproven, "guitar reading uses occupied slots and a minimum of eight issues");
	}

	private async System.Threading.Tasks.Task CheckOfficeDrawer(PlayerDesk desk) {
		var original = desk.CaptureState();
		var staged = desk.CaptureState();
		staged.ConvictionDrawer.Cards.Clear();
		if (staged.Lien != null) staged.Lien.OpeningSeen = true;
		var today = TimeManager.Instance.CurrentDate;
		staged.ConvictionDrawer.Cards.Add(new() {
			Offer = new(PlayerDesk.ThisTimeForSureId, "This Time For Sure", ExecutiveVoice.Fixer, today, "fixture", "The Long Shot"),
			Slot = 0, MullingStartedOn = today, AdoptedOn = today, NeedsAttention = true
		});
		staged.ConvictionDrawer.Cards.Add(new() {
			Offer = new(PlayerDesk.WurlitzerId, "Wurlitzer Democracy", ExecutiveVoice.Street, today, "fixture", "Detroit Route"),
			Slot = 1, MullingStartedOn = today.AddDays(-24), AdoptedOn = today.AddDays(-24), HeldOn = today
		});
		staged.ConvictionDrawer.Cards.Add(new() {
			Offer = new(PlayerDesk.GuitarBandsId, "Guitar Bands Are on the Way Out", ExecutiveVoice.Suit, today, "fixture", "Guitar Act"), Revealed = true
		});
		Check(desk.RestoreState(staged, out var message), message);
		var office = GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate<UIManager>();
		AddChild(office);
		office.OnClick_CloseAll();
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		var pull = (Button)office.FindChild("ConvictionPull", true, false);
		Check(pull != null && pull.Visible && office.GetViewportRect().HasPoint(pull.Position + pull.Size / 2),
			$"the desk drawer control is reachable from the office view ({pull?.Position}, visible={pull?.Visible}, viewport={office.GetViewportRect()})");
		if (OS.GetEnvironment("CAPTURE_CONVICTION_DRAWER") == "1") {
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			GetViewport().GetTexture().GetImage().SavePng("res://tmp/conviction-office.png");
		}
		var model = (Node3D)office.FindChild("ConvictionDrawer", true, false);
		Vector3 closed = model.GlobalPosition;
		var open = (Node3D)office.FindChild("DrawerOpenPosition", true, false);
		var eye = (Node3D)office.FindChild("DrawerCameraEye", true, false);
		var camera = office.GetNode<SubViewport>("OfficeBackdrop/RoomViewport").GetCamera3D();
		Transform3D wideShot = camera.GlobalTransform;
		Check(closed.Z > -.5f && open.GlobalPosition.Z > closed.Z, "the drawer sits on the player’s side of the desk");
		if (DisplayServer.GetName() == "headless") GetViewport().NotifyMouseEntered();
		void Click(Control control) {
			Vector2 click = control.GetGlobalTransform() * (control.Size / 2);
			GetViewport().PushInput(new InputEventMouseMotion { Position = click, GlobalPosition = click }, true);
			foreach (bool pressed in new[] { true, false })
				GetViewport().PushInput(new InputEventMouseButton {
					ButtonIndex = MouseButton.Left, Position = click, GlobalPosition = click, Pressed = pressed
				}, true);
		}
		Click(pull);
		var overlay = (Control)office.FindChild("ConvictionDrawerOverlay", true, false);
		Check(!overlay.Visible && !pull.Visible, "clicking the drawer starts the pull before opening its cards");
		await ToSignal(GetTree().CreateTimer(.53), SceneTreeTimer.SignalName.Timeout);
		Check(!overlay.Visible && model.GlobalPosition.Z > closed.Z && model.GlobalPosition.Z < open.GlobalPosition.Z,
			"the 3D drawer is visibly in transit while the office is unobscured");
		if (OS.GetEnvironment("CAPTURE_CONVICTION_DRAWER") == "1") {
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			GetViewport().GetTexture().GetImage().SavePng("res://tmp/conviction-drawer-in-motion.png");
		}
		await ToSignal(GetTree().CreateTimer(.53), SceneTreeTimer.SignalName.Timeout);
		Check(overlay.Visible && model.GlobalPosition.IsEqualApprox(open.GlobalPosition) && camera.GlobalPosition.IsEqualApprox(eye.GlobalPosition) && !desk.HasConvictionNews,
			"the fully opened drawer reveals its cards and clears the attention corner");
		var cards = overlay.FindChildren("ConvictionIndexCard*", "Button", true, false).OfType<Button>().ToArray();
		Check(cards.Length == 2, "the drawer renders both occupied founding slots");
		if (OS.GetEnvironment("CAPTURE_CONVICTION_DRAWER") == "1") {
			await ToSignal(GetTree().CreateTimer(.35), SceneTreeTimer.SignalName.Timeout);
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			GetViewport().GetTexture().GetImage().SavePng("res://tmp/conviction-overlay.png");
		}
		Button Action(string caption) => overlay.FindChildren("*", "Button", true, false).OfType<Button>()
			.First(button => button.Text == caption);
		void Hand(Vector2 at, bool? press = null, Vector2 moved = default) => GetViewport().PushInput(press is { } down
			? new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = at, GlobalPosition = at, Pressed = down }
			: new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = moved, ButtonMask = MouseButtonMask.Left }, true);
		Control Loose(string id) => overlay.FindChildren("LooseConviction*", "Control", true, false).OfType<Control>()
			.LastOrDefault(c => !c.IsQueuedForDeletion() && c.HasMeta("conviction") && (string)c.GetMeta("conviction") == id);
		Vector2 Middle(Control control) => control.GetGlobalTransform() * (control.Size / 2);
		async System.Threading.Tasks.Task Drag(Control card, Vector2 to, string shot = null) {
			Vector2 from = Middle(card);
			Hand(from);
			Hand(from, true);
			for (int i = 1; i <= 8; i++) {
				Hand(from.Lerp(to, i / 8f), null, (to - from) / 8);
				await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			}
			if (shot != null) await Shot(shot);
			Hand(to, false);
			await ToSignal(GetTree().CreateTimer(.45), SceneTreeTimer.SignalName.Timeout);
		}
		async System.Threading.Tasks.Task Shot(string name) {
			if (OS.GetEnvironment("CAPTURE_CONVICTION_DRAWER") != "1") return;
			for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			GetViewport().GetTexture().GetImage().SavePng($"res://tmp/conviction-{name}.png");
		}
		ConvictionIndexCard Slot(int i) => overlay.FindChildren("ConvictionIndexCard*", "Button", true, false).OfType<ConvictionIndexCard>()
			.First(c => !c.IsQueuedForDeletion() && c.GetIndex() == i);
		Check(Loose(PlayerDesk.GuitarBandsId) != null, "a card already turned over waits beside the drawer");
		Click(cards[0]);
		await Shot("detail");
		Action("PULL FROM DRAWER").EmitSignal(BaseButton.SignalName.Pressed);
		Check(desk.LooseConvictions.Any(o => o.Id == PlayerDesk.ThisTimeForSureId) && desk.ConvictionToReveal == null,
			"pulling the Fixer card leaves it loose, not face down on the desk again");
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		var guitar = Loose(PlayerDesk.GuitarBandsId);
		if (guitar.Name != "LooseConviction0") {
			Hand(guitar.GetGlobalTransform() * new Vector2(guitar.Size.X / 2, 20));
			Hand(guitar.GetGlobalTransform() * new Vector2(guitar.Size.X / 2, 20), true);
			Hand(guitar.GetGlobalTransform() * new Vector2(guitar.Size.X / 2, 20), false);
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			guitar = Loose(PlayerDesk.GuitarBandsId);
		}
		Check(guitar.Name == "LooseConviction0", "clicking a card at the back of the pile brings it to the front");
		await Shot("loose");
		Vector2 home = guitar.Position;
		await Drag(guitar, new Vector2(20, 20));
		Check(guitar.Position.IsEqualApprox(home) && desk.OccupiedConvictions.All(c => c.Slot != 0), "a card dropped away from the slots goes back to the pile");
		await Drag(guitar, Middle(Slot(1)));
		Check(desk.OccupiedConvictions.Single(c => c.Slot == 1).Offer.Id == PlayerDesk.WurlitzerId && desk.OccupiedConvictions.All(c => c.Slot != 0),
			"a taken slot refuses the card");
		await Drag(guitar, Middle(Slot(0)), "drag");
		Check(desk.OccupiedConvictions.Single(c => c.Slot == 0).Offer.Id == PlayerDesk.GuitarBandsId,
			"dragging the guitar card into the empty slot starts mulling it");
		await Shot("placed");
		office._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
		Check(!overlay.Visible && !pull.Visible && model.GlobalPosition.Z > closed.Z, "Escape reveals the drawer before it slides back");
		await ToSignal(GetTree().CreateTimer(.65), SceneTreeTimer.SignalName.Timeout);
		Check(pull.Visible && model.GlobalPosition.IsEqualApprox(closed) && camera.GlobalTransform.IsEqualApprox(wideShot),
			"closing puts the drawer away and restores the seated office view");
		pull.EmitSignal(BaseButton.SignalName.Pressed);
		await ToSignal(GetTree().CreateTimer(.12), SceneTreeTimer.SignalName.Timeout);
		office._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
		await ToSignal(GetTree().CreateTimer(.7), SceneTreeTimer.SignalName.Timeout);
		Check(pull.Visible && !overlay.Visible && model.GlobalPosition.IsEqualApprox(closed), "Escape during the pull cancels the pending card overlay");

		// A newly earned card: face down on the desk, turned over, left once, then carried to the drawer.
		Check(office.FindChild("ConvictionDeskCard", true, false) == null, "nothing lies on the desk until a conviction is earned");
		staged = desk.CaptureState();
		staged.ConvictionDrawer.Cards.Clear();
		staged.ConvictionDrawer.Cards.Add(new() {
			Offer = new(PlayerDesk.InkOutlastsId, "Ink Outlasts Flesh", ExecutiveVoice.Suit, today,
				"fixture", "Someone Else’s Record",
				"The Suit offers Ink Outlasts Flesh. Other people’s records of your songs have paid you $50."), NeedsAttention = true
		});
		staged.ConvictionDrawer.Cards.Add(new() {
			Offer = new(PlayerDesk.WurlitzerId, "Wurlitzer Democracy", ExecutiveVoice.Street, today, "fixture", "Detroit Route"),
			Slot = 0, MullingStartedOn = today.AddDays(-7), AdoptedOn = today.AddDays(-7)
		});
		Check(desk.RestoreState(staged, out message), message);
		office.OnClick_CloseAll();
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		var lying = (Button)office.FindChild("ConvictionDeskCard", true, false);
		Check(lying?.Visible == true, "an earned conviction lands on the desk");
		await ToSignal(GetTree().CreateTimer(1.1), SceneTreeTimer.SignalName.Timeout);
		await Shot("desk");
		Click(lying);
		await ToSignal(GetTree().CreateTimer(3.2), SceneTreeTimer.SignalName.Timeout);
		var reveal = (Control)office.FindChild("ConvictionReveal", true, false);
		Check(reveal != null && desk.ConvictionToReveal == null && desk.LooseConvictions.Single().Id == PlayerDesk.InkOutlastsId,
			"clicking the desk card turns it over once");
		Check(reveal.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "Other people’s records of your songs have paid you $50."),
			"the reveal says plainly how the card was earned");
		await Shot("reveal");
		Button Choice(string caption) => office.FindChild("ConvictionReveal", true, false).FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == caption);
		Choice("LEAVE IT FOR NOW").EmitSignal(BaseButton.SignalName.Pressed);
		await ToSignal(GetTree().CreateTimer(.6), SceneTreeTimer.SignalName.Timeout);
		Check(office.FindChild("ConvictionReveal", true, false) == null && !overlay.Visible && pull.Visible && desk.ConvictionOffers.Count() == 1 &&
			office.FindChild("ConvictionDeskCard", true, false) == null, "leaving it returns to the desk with the card still earned");
		var kept = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(
			JsonSerializer.Serialize(desk.CaptureState().ConvictionDrawer, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(kept.Cards.Single(c => c.Offer.Id == PlayerDesk.InkOutlastsId).Revealed, "a card is only ever unveiled once, even across a save");
		await Shot("left");
		pull.EmitSignal(BaseButton.SignalName.Pressed);
		await ToSignal(GetTree().CreateTimer(1.3), SceneTreeTimer.SignalName.Timeout);
		await Shot("waiting");
		Slot(1).EmitSignal(BaseButton.SignalName.Pressed);
		await ToSignal(GetTree().CreateTimer(.45), SceneTreeTimer.SignalName.Timeout);
		Check(desk.OccupiedConvictions.Any(c => c.Slot == 1 && c.Offer.Id == PlayerDesk.InkOutlastsId), "pressing the empty slot places the card without a drag");
		await Shot("mulling");
		office.OnClick_CloseAll();
		office.QueueFree();
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		Check(desk.RestoreState(original, out message), message);
	}

	private static void CheckLiveWurlitzer(PlayerDesk desk, TimeManager clock, SimulatedArtist act) {
		var save = desk.CaptureState();
		save.ConvictionDrawer.Cards.Clear();
		// The parallel lifecycle fixture renounced the guitar card. Use fresh eligibility for the offer check.
		save.ConvictionDrawer.Scars.RemoveAll(scar => scar.Id == PlayerDesk.GuitarBandsId);
		if (save.Lien != null) save.Lien.KubiakRefusedYear = 0;
		Check(desk.RestoreState(save, out var message), message);
		var chart = ChartManager.Instance;
		var op = desk.StopsInCity(desk.CurrentCityId).First(stop => stop.Kind == PlayerDesk.StopKind.Op);
		var master = desk.StageShelfMasterForChecks(act, "route_check", "Route Check", .99f, .98f);
		master.Record.primaryGenre = Genre.Soul;
		desk.DebugSetPressStock(master.Record.recordId, 500, 0, 500, 0);
		desk.ReleaseMasterForChecks(master);
		var region = desk.CurrentCity.parentRegionId;
		var regional = TradeCharts.Build(TradeChartKind.Regional, region, clock.CurrentDate);
		GD.Print($"DRAWER_REGIONAL_FLOOR seed={SimulationSeedBootstrap.RequestedSeed}: " +
			LocalPromotion.Units(regional.Rows.Last().Record.regionalData[region], LocalPromotion.FeedbackGroup.Audience));
		bool Open() => PlayerDesk.ShopDay(LocalSceneRoomService.Day(clock.CurrentDate));
		while (!Open()) clock.EndDay();   // operators are shut on Sundays and holidays
		Check(desk.ConsignAtStop(op.StopId, master.Record.recordId, out message), message);
		Check(!desk.ConvictionOffers.Any(c => c.Id == PlayerDesk.WurlitzerId), "an operator placement alone earns no offer");
		var id = master.Record.recordId;
		int serviceDue = 0;
		for (int day = 0; day < 35 && !desk.ConvictionOffers.Any(c => c.Id == PlayerDesk.WurlitzerId); day++) {
			clock.EndDay();
			if (day >= serviceDue && Open()) { desk.ServiceStop(op.StopId, id, out _); serviceDue = day + 3; }
		}
		var evidence = desk.CaptureState().ConvictionDrawer.Market;
		GD.Print("DRAWER_ROUTE=" + JsonSerializer.Serialize(evidence.RecentRegional.Where(w => w.RecordId == id && w.Region == region)));
		Check(desk.ConvictionOffers.Any(c => c.Id == PlayerDesk.WurlitzerId), "played operator sales and breakout media earn Wurlitzer");
		var printed = TradeCharts.Build(TradeChartKind.RegionalCounter, region, clock.CurrentDate);
		Check(printed.Rows.Any(r => r.Record.baseRecord.recordId == id) && chart.GetRecordRuntimeData(id).totalUnitsSold >= PlayerDesk.WurlitzerMinimumOperatorSales,
			"the counter list and booked chart units include the sold copies");
	}

	private static void CheckLiveGuitarPass(PlayerDesk desk, TimeManager clock) {
		var market = ChartManager.Instance;
		var artists = ArtistManager.Instance;
		var guitarist = artists.GetAllArtists().First(a => a.members.Count > 1 &&
			artists.IsEligibleForPopulationSigning(a, market.GetCurrentChartWeek()));
		guitarist.primaryGenre = Genre.GarageRock;
		var prospect = new PlayerDesk.Prospect { Artist = guitarist, FollowedUp = true, CityId = desk.CurrentCityId };
		Check(desk.ApproachToSign(prospect, out var message), message);
		if (prospect.Talk != null) Check(desk.WalkFromTalk(prospect.Talk, out message), message);
		else Check(desk.PassOnProspect(prospect), "the first offer was passed on");
		Check(!desk.ConvictionOffers.Any(o => o.Id == PlayerDesk.GuitarBandsId), "a quiet guitar act earns no card");

		var save = desk.CaptureState();
		var dossier = save.ScoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == guitarist.artistId);
		if (dossier == null) {
			dossier = new ScoutingDossier { ArtistId = guitarist.artistId, ArtistName = guitarist.stageName };
			save.ScoutingKnowledge.Dossiers.Add(dossier);
		}
		dossier.Observations.Add(new() {
			Id = "drawer-heard-set", Kind = ScoutingEvidenceKind.Performance,
			ArtistId = guitarist.artistId, LabelId = desk.Label.labelId, RoomName = "Fixture Ballroom",
			AcquiredDay = LocalSceneRoomService.Day(clock.CurrentDate), SetArrivals = 23, SetRequests = 2, SetStayedShare = .87f
		});
		Check(desk.RestoreState(save, out message), message);
		guitarist = artists.GetArtist(guitarist.artistId);
		guitarist.primaryGenre = Genre.GarageRock;
		Check(desk.ScoutingDossiers.Single(d => d.ArtistId == guitarist.artistId).Observations.Any(o => o.SetArrivals == 23),
			"the documented draw survives restoration");
		prospect = new PlayerDesk.Prospect { Artist = guitarist, FollowedUp = true, CityId = desk.CurrentCityId };
		Check(desk.ApproachToSign(prospect, out message), message);
		if (prospect.Talk != null) Check(desk.WalkFromTalk(prospect.Talk, out message), message);
		else Check(desk.PassOnProspect(prospect), "the hyped act was passed on");
		Check(desk.ConvictionOffers.Any(o => o.Id == PlayerDesk.GuitarBandsId && o.SourceRecordId == guitarist.artistId),
			"passing at the table after a documented crowd earns the guitar card");
		var weekRows = desk.CaptureState().ConvictionDrawer.Market.QuarterWeeks;
		var reading = PlayerDesk.GuitarVerdict(weekRows);
		GD.Print($"DRAWER_GUITAR_CHART seed={SimulationSeedBootstrap.RequestedSeed} {reading.Verdict}: {reading.Evidence}");
	}

	private static void CheckBusinessConvictions(PlayerDesk desk, TimeManager clock, SimulatedArtist act) {
		var charts = ChartManager.Instance;
		GameDate date = clock.CurrentDate;
		int week = charts.GetCurrentChartWeek();
		var releases = Enumerable.Range(1, 3).Select(index => {
			var master = desk.StageShelfMasterForChecks(act, $"business{index}", $"Business Side {index}", .8f, .8f);
			desk.ReleaseMasterForChecks(master);
			var runtime = charts.GetRecordRuntimeData(master.Record.recordId);
			runtime.lifetimeLabelNet = 225f;
			return runtime;
		}).ToArray();
		var single = releases[0].baseRecord;
		var station = charts.ReporterStationsInRegion(desk.Label.homeRegion).First();
		Check(charts.PlacePayolaCash(single.recordId, desk.Label.labelId, station.stationId, 200f) != null &&
			!desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.PayOohLaId), "cash payola before a warning earns no offer");

		var state = desk.CaptureState();
		var market = state.ConvictionDrawer.Market;
		market.LastWeek = week - 1;
		market.PendingRegional.Add(new(week, single.recordId, desk.Label.homeRegion, 100_000, 0, 100_000));
		market.Business.PayolaWarning = "Earlier cash payola was exposed (Warning).";
		market.Business.Singles.RemoveAll(trial => releases.Any(runtime => runtime.baseRecord.recordId == trial.RecordId));
		for (int index = 0; index < releases.Length; index++) {
			var record = releases[index].baseRecord;
			market.Business.Singles.Add(new(record.recordId, record.title, date.AddDays(index - 14), week, 100f));
			market.Business.PlantBills[record.recordId] = 100f;
		}
		state.ConvictionDrawer = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(
			JsonSerializer.Serialize(state.ConvictionDrawer, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(desk.RestoreState(state, out string message), message);
		desk.ReadConvictionChartWeek(charts, date);
		Check(desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.TrunkToTurntableId && offer.SourceRecordId == single.recordId),
			"a pre-national home Top 10 earns Trunk-to-Turntable");
		Check(desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.SinglesPayRentId && offer.SourceRecordId == releases[2].baseRecord.recordId),
			"three settled profitable singles earn Singles Pay the Rent");
		Check(charts.PlacePayolaCash(single.recordId, desk.Label.labelId, station.stationId, 200f) != null &&
			desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.PayOohLaId && offer.SourceRecordId == single.recordId),
			"another accepted cash deal after a saved warning earns Pay-Ooh-La");

		state = desk.CaptureState();
		string[] ids = { PlayerDesk.TrunkToTurntableId, PlayerDesk.PayOohLaId, PlayerDesk.SinglesPayRentId };
		foreach (var card in state.ConvictionDrawer.Cards) card.Slot = -1;
		for (int index = 0; index < ids.Length; index++) {
			var card = state.ConvictionDrawer.Cards.Single(card => card.Offer.Id == ids[index]);
			card.Slot = index;
			card.AdoptedOn = card.MullingStartedOn = card.HeldOn = date;
		}
		Check(desk.RestoreState(state, out message), message);
		Check(desk.LaunchCampaignQuote(249f) == 249f && desk.LaunchCampaignQuote(250f) > 250f &&
			desk.RegionalReportingHonesty(desk.Label.homeRegion, .8f) > .8f, "Trunk trade-off affects broad campaigns and local reporting");
		Check(desk.PayolaConvictionLeverage > 1f && desk.PayolaConvictionExposure > 1f,
			"Pay-Ooh-La raises both leverage and exposure");
		Check(desk.PlayerPressingQuote(500) < PlayerDesk.PressingCost(500), "holding Singles Pay the Rent lowers pressing quotes");
		Check(desk.TryRenounceConviction(PlayerDesk.SinglesPayRentId) && desk.PlayerPressingQuote(500) == PlayerDesk.PressingCost(500),
			"renouncing Singles Pay the Rent removes the discount");

		var samples = Enumerable.Range(0, 8).Select(index => new ConvictionMarketWeek(date.AddDays(index * 7), 0, 100, new(),
			Business: new(index == 0 ? new[] {
				new ConvictionRegionalClimber("a", "A", date, week, true),
				new ConvictionRegionalClimber("b", "B", date, week, true),
				new ConvictionRegionalClimber("c", "C", date, week, false)
			} : Array.Empty<ConvictionRegionalClimber>(), Array.Empty<ConvictionCashPush>(), index == 1 ? 1 : 0, 40d, 60d))).ToArray();
		Check(PlayerDesk.ReadBusinessVerdict(PlayerDesk.TrunkToTurntableId, samples, date).Verdict == ConvictionVerdict.Vindicated &&
			PlayerDesk.ReadBusinessVerdict(PlayerDesk.TrunkToTurntableId, samples, date.AddDays(1)).Verdict == ConvictionVerdict.Unproven,
			"Trunk scores qualifying conversion after adoption");
		Check(PlayerDesk.ReadBusinessVerdict(PlayerDesk.PayOohLaId, samples, date).Verdict == ConvictionVerdict.Contradicted &&
			PlayerDesk.ReadBusinessVerdict(PlayerDesk.SinglesPayRentId, samples, date).Verdict == ConvictionVerdict.Contradicted,
			"quarterly verdict reads actual scandal and format sales separately");
	}

	private static void CheckRepertoireConvictions(PlayerDesk desk, TimeManager clock) {
		GameDate date = clock.CurrentDate;
		RecordRuntimeData Hit(string id, int pos, Genre genre, SongArchetype shape, SongMaterialSource source, float dance = .40f) {
			var record = new Record {
				recordId = "drawer-repertoire-" + id, title = id, format = ReleaseFormat.Single, labelId = desk.Label.labelId,
				isPlayerOwned = true, primaryGenre = genre, danceability = dance, songSource = source
			};
			var composition = new SongComposition {
				songId = record.recordId, title = id, primaryGenre = genre,
				demoTaxonomy = new() { archetype = shape, primaryGenre = genre }
			};
			PolarSongMetadataService.RegisterRecord(record, composition, date);
			return new RecordRuntimeData { baseRecord = record, currentPosition = pos };
		}
		var blood = Hit("Last Goodbye", 15, Genre.TeenPop, SongArchetype.DramaticBalladBigBuild, SongMaterialSource.LabelStaffWriter);
		var dance = Hit("The Hop", 20, Genre.TeenPop, SongArchetype.DanceNumber, SongMaterialSource.LabelStaffWriter, .75f);
		var flip = Hit("Other Side", 28, Genre.TeenPop, SongArchetype.DanceNumber, SongMaterialSource.ArtistWritten);
		flip.baseRecord.bSideIsPlugSide = true;
		flip.baseRecord.bSideSongSource = SongMaterialSource.LabelStaffWriter;
		Check(PlayerDesk.StaffWrittenSingle(flip.baseRecord) && !PlayerDesk.IsNoveltyDanceSingle(flip.baseRecord),
			"staff classification follows the plug side and a low-dance single does not qualify");
		var market = ChartManager.Instance;
		desk.ReadRepertoireWeek(market, new() { blood, dance }, date);
		desk.ReadRepertoireWeek(market, new() { blood, dance }, date.AddDays(7));
		Check(!desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.PaintedMicrophonesId), "staff hits count distinct singles");
		desk.ReadRepertoireWeek(market, new() { flip }, date.AddDays(14));
		desk.RecordOutsideCoverRoyalty("drawer-placed-song", "Still Singing", "Another Label", 2.67f);
		Check(!desk.ConvictionOffers.Any(offer => offer.Id == PlayerDesk.InkOutlastsId), "a few dollars of outside royalties do not earn a conviction");
		desk.RecordOutsideCoverRoyalty("drawer-placed-song", "Still Singing", "Another Label", PlayerDesk.InkRoyaltyBar);
		desk.RecordOutsideCoverRoyalty("drawer-placed-song", "Still Singing", "Another Label", PlayerDesk.InkRoyaltyBar);
		string[] ids = { PlayerDesk.BloodGroovesId, PlayerDesk.PaintedMicrophonesId, PlayerDesk.TwoStepsId, PlayerDesk.InkOutlastsId };
		Check(ids.All(id => desk.ConvictionOffers.Count(offer => offer.Id == id) == 1),
			"the chart, distinct staff hits and outside royalty each unlock their respective card once");

		int drought = 0;
		var samples = Enumerable.Range(0, 8).Select(index => new ConvictionMarketWeek(date.AddDays(index * 7), 0, 100, new(),
			Repertoire: new(0, 1, index < 2 ? 1 : 0, 9, 4, 0, true))).ToArray();
		Check(PlayerDesk.ScoreRepertoireQuarter(PlayerDesk.TwoStepsId, samples, ref drought).Verdict == ConvictionVerdict.Unproven && drought == 1,
			"one measured dance drought remains unproven");
		var save = desk.CaptureState();
		save.ConvictionDrawer.Cards.Single(card => card.Offer.Id == PlayerDesk.TwoStepsId).NoveltyDroughtQuarters = drought;
		var loaded = JsonSerializer.Deserialize<ConvictionDrawerSaveData>(
			JsonSerializer.Serialize(save.ConvictionDrawer, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		drought = loaded.Cards.Single(card => card.Offer.Id == PlayerDesk.TwoStepsId).NoveltyDroughtQuarters;
		Check(drought == 1 && loaded.Market.Repertoire.StaffHits == 3 &&
			PlayerDesk.ScoreRepertoireQuarter(PlayerDesk.TwoStepsId, samples, ref drought).Verdict == ConvictionVerdict.Contradicted,
			"the saved first dance drought contributes to the next verdict");
		Check(PlayerDesk.ScoreRepertoireQuarter(PlayerDesk.BloodGroovesId, samples, ref drought).Verdict == ConvictionVerdict.Contradicted &&
			PlayerDesk.ScoreRepertoireQuarter(PlayerDesk.PaintedMicrophonesId, samples, ref drought).Verdict == ConvictionVerdict.Vindicated,
			"quarterly evidence distinguishes rotation losses from staff writers' Top 40 share");
	}

	private static void AdvanceTo(TimeManager clock, GameDate date) {
		while (clock.CurrentDate < date && !clock.IsGameOver) clock.SkipToDate(date);
	}

	private static void Check(bool condition, string message) {
		if (!condition) throw new InvalidOperationException(message);
		GD.Print("ok: " + message);
	}
}
