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
			var state = desk.CaptureState();
			state.ConvictionDrawer = new ConvictionDrawerSaveData {
				Offer = new(PlayerDesk.ThisTimeForSureId, "This Time For Sure", ExecutiveVoice.Fixer, start, "fixture", "The Long Shot")
			};
			Check(desk.RestoreState(state, out message), message);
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
			GD.Print("CONVICTION_DRAWER_CHECKS_PASS");
			GetTree().Quit();
		} catch (Exception e) {
			GD.PrintErr("CONVICTION_DRAWER_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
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
			Offer = new(PlayerDesk.GuitarBandsId, "Guitar Bands Are on the Way Out", ExecutiveVoice.Suit, today, "fixture", "Guitar Act")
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
		Click(cards[0]);
		Action("PULL FROM DRAWER").EmitSignal(BaseButton.SignalName.Pressed);
		Check(desk.ConvictionOffers.Any(o => o.Id == PlayerDesk.ThisTimeForSureId), "pulling the Fixer card returns it to the picker");
		Action("MULL OVER Guitar Bands Are on the Way Out").EmitSignal(BaseButton.SignalName.Pressed);
		Check(desk.OccupiedConvictions.Single(c => c.Slot == 0).Offer.Id == PlayerDesk.GuitarBandsId,
			"the offer picker puts the guitar card into the selected slot");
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
		Check(desk.ConsignAtStop(op.StopId, master.Record.recordId, out message), message);
		Check(!desk.ConvictionOffers.Any(c => c.Id == PlayerDesk.WurlitzerId), "an operator placement alone earns no offer");
		var id = master.Record.recordId;
		for (int day = 0; day < 35 && !desk.ConvictionOffers.Any(c => c.Id == PlayerDesk.WurlitzerId); day++) {
			clock.EndDay();
			if (day % 3 == 0) desk.ServiceStop(op.StopId, id, out _);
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

	private static void AdvanceTo(TimeManager clock, GameDate date) {
		while (clock.CurrentDate < date && !clock.IsGameOver) clock.SkipToDate(date);
	}

	private static void Check(bool condition, string message) {
		if (!condition) throw new InvalidOperationException(message);
		GD.Print("ok: " + message);
	}
}
