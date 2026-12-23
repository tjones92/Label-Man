using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

/// <summary>Checks the player menu through the real Office. Windowed runs also capture both views in tmp/.</summary>
public partial class PlayerMenuChecks : Node {
	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance;
			await CheckFoundingPreview();
			Check(desk.FoundLabel("Rivermere Records", "detroit", FoundingArchetype.TradeInsider, null,
				new PlayerDesk.PartyMemory(), out string message), message);
			desk.DismissLienMorning();
			desk.SetInstinctPointsForChecks(1);
			var office = GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate<UIManager>();
			AddChild(office);
			await Frame();

			var notebook = office.GetNode<RecordJacketWidget>("RecordsNotebook");
			var toggle = notebook.GetNode<Button>("RecordsToggle");
			var files = Descendants(notebook).OfType<Button>().Single(button => button.Name == "DeskBtn");
			var catalog = Descendants(notebook).OfType<Button>().Single(button => button.Name == "OpenCatalog");
			var fatigue = office.GetNode<Control>("MainHud/FatigueMeter");
			if (desk.ShowsFatigue) {
				Check(fatigue.GetChildCount() == 0 && fatigue.TooltipText.StartsWith(desk.FatigueState.ToString()) &&
					fatigue.TooltipText.Contains('%'), "The fatigue status and percentage appear only in the meter tooltip");
				Vector2 onArc = new Vector2(106, 106) + Vector2.FromAngle(Mathf.DegToRad(45)) * 113;
				Check(fatigue._HasPoint(onArc) && !fatigue._HasPoint(new Vector2(106, 106)),
					"The fatigue tooltip target follows the arc and leaves the portrait clickable");
			}
			await Capture("office");
			var clockButton = office.GetNode<Button>("MainHud/OfficeClock");
			var readout = Descendants(clockButton).OfType<Label>().Single();
			Check(readout.Text == TimeManager.Instance.GetTimeString(), "The office clock shows only the time");
			Check(readout.GetThemeFont("font").GetStringSize("12:30 PM", fontSize: readout.GetThemeFontSize("font_size")).X
				<= readout.Size.X - 24, "A two-digit hour fits between the clock rivets");
			Click(clockButton);
			await Frame();
			var calendar = office.GetNode<PopupPanel>("CalendarPopup");
			Check(calendar.Visible, "The portrait clock opens time-skip options");
			calendar.Hide();
			await Frame();
			Click(toggle);
			Check(files.GetMouseFilterWithOverride() == Control.MouseFilterEnum.Ignore, "Moving paper cannot open Files");
			await ToSignal(GetTree().CreateTimer(.32), SceneTreeTimer.SignalName.Timeout);
			Check(!files.IsVisibleInTree() && !catalog.IsVisibleInTree(), "The Records header collapses the notebook shortcuts");
			Click(toggle);
			await ToSignal(GetTree().CreateTimer(.22), SceneTreeTimer.SignalName.Timeout);
			await Capture("office-page-drop");
			await ToSignal(GetTree().CreateTimer(.39), SceneTreeTimer.SignalName.Timeout);
			Click(files);
			Check(Descendants(office).OfType<PlayerDeskPanel>().Any(panel => panel.FilesOpen), "Open the Files works from the notebook");
			Check(!notebook.Visible, "The notebook hides while the files are open");
			office.OnClick_CloseAll();
			await Frame();
			Click(catalog);
			Check(Descendants(office).OfType<PlayerDeskPanel>().Any(panel => panel.FilesOpen), "The record card opens the Catalog");
			office.OnClick_CloseAll();
			await Frame();
			Click(Descendants(office).OfType<Button>().Single(button => button.Name == "PlayerMenuButton"));
			await Frame();
			var sheet = Descendants(office).OfType<PlayerCharacterPanel>().Single();
			Check(sheet.Visible && Shows(sheet, "The Trade Insider") && Shows(sheet, "DECEMBER POINTS  1"), "Office opens the live character sheet");
			var mirror = sheet.GetNode<Node3D>("PlayerMenuPropViewport/PlayerMenuProps/Mirror/LabelMan");
			var idle = mirror.GetNode<AnimationPlayer>("AnimationPlayer");
			Check(idle.IsPlaying() && idle.CurrentAnimation == "Idle" &&
				idle.GetAnimation("Idle").LoopMode == Animation.LoopModeEnum.Linear &&
				Descendants(mirror).OfType<MeshInstance3D>().Any(mesh => mesh.Skin != null),
				"The mirror shows a skinned character with a looping idle");
			double start = idle.CurrentAnimationPosition;
			await Frame();
			Check(idle.CurrentAnimationPosition != start, "The mirror idle advances while visible");
			Check(Shows(sheet, "0 RENOWN") && Shows(sheet, "Unknown"), "A fresh career starts without renown");
			var ear = Descendants(sheet).OfType<Button>().Single(button => button.Name == "Ear");
			var earRecords = Descendants(ear).OfType<RecordTierRow>().Single();
			for (int rank = 1; rank <= 6; rank++) {
				desk.BaseInstinctProfile.TheEar = rank;
				sheet.Refresh();
				CheckRecords(earRecords, rank);
			}
			desk.BaseInstinctProfile.TheEar = FoundingArchetypeData.Get(desk.Archetype).Instincts.TheEar;
			sheet.Refresh();
			var street = Descendants(sheet).OfType<Button>().Single(button => button.Name == "Street");
			Click(street);
			Check(Shows(sheet, "Read how the crowd takes an act"), "The Street card receives mouse input and updates the notebook");
			await Capture("character");
			Press(sheet, "IMPROVE THE STREET  2 → 3");
			Check(desk.InstinctPoints == 0 && desk.BaseInstinctProfile.TheStreet == 3 && Shows(sheet, "December point"),
				"The existing spend action updates the run and the displayed ledger");
			CheckRecords(Descendants(street).OfType<RecordTierRow>().Single(), 3);
			CheckRecords(Descendants(sheet).OfType<RecordTierRow>().Single(row => row.GetParent() is VBoxContainer
				&& row.GetParent().GetParent() is ScrollContainer), 3);

			Press(sheet, "LABEL DOSSIER  →");
			await Frame();
			Check(!idle.CanProcess(), "The hidden mirror pauses behind the dossier");
			var dossier = Descendants(office).OfType<LabelDetailPanel>().Single();
			Check(!sheet.Visible && dossier.Visible && Shows(dossier, "OFFICE COPY") && Shows(dossier, "No standing distribution"),
				"A fresh player label gets the private copy and distribution empty state");
			await Capture("label");
			Press(dossier, "←  LABEL MAN");
			Check(sheet.Visible && !dossier.Visible && Shows(sheet, "DECEMBER POINTS  0"), "The return tab restores the character sheet");
			office._UnhandledInput(new InputEventKey { Pressed = true, Keycode = Key.Escape });
			Check(!sheet.Visible && !office.isUIOpen, "Escape returns to the Office");

			var rival = ChartManager.Instance.GetAllLabels().First(label => !label.isPlayerOwned);
			office.OpenLabel(rival.labelId);
			Check(dossier.Visible && !Shows(dossier, "OFFICE COPY") && !rival.isPlayerOwned, "Rival dossiers keep a public trade profile");
			Press(dossier, "CLOSE  ×");
			Check(!office.isUIOpen, "Closing the dossier releases the Office");

			CheckRenown(desk, rival);
			Press(office, "LABEL MAN");
			await Frame();
			Check(Shows(sheet, "9 RENOWN") && Shows(sheet, "Top 10 · Last Train") && Shows(sheet, "One to Watch"),
				"The character sheet shows accumulated renown and its strongest credit");
			await Capture("renown");
			GD.Print("PLAYER_MENU_CHECKS_PASS");
			GetTree().Quit(0);
		} catch (Exception error) {
			GD.PushError($"PLAYER_MENU_CHECKS_FAIL: {error}");
			GetTree().Quit(1);
		}
	}

	private async Task CheckFoundingPreview() {
		var preview = GD.Load<PackedScene>("res://UI/PlayerDeskPanel.tscn").Instantiate<PlayerDeskPanel>();
		AddChild(preview);
		preview.OpenFounding();
		string[] answers = { PlayerDesk.PartyWhereAnswers[^1].Text, PlayerDesk.PartyWhoAnswers[^1].Text,
			PlayerDesk.PartyBragAnswers[^1].Text, PlayerDesk.PartyEndAnswers[^1].Text };
		for (int i = 0; i < answers.Length; i++) {
			Press(preview, answers[i]);
			Press(preview, i == answers.Length - 1 ? "THAT'S ALL I'VE GOT  →" : "NEXT  →");
			await ToSignal(GetTree().CreateTimer(.5), SceneTreeTimer.SignalName.Timeout);
		}
		Descendants(preview).OfType<Button>().Single(button => Shows(button, "PROMO MAN")).EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
		int[] expected = { 2, 3, 1, 4, 2, 2, 3 };
		var rows = Descendants(preview).OfType<RecordTierRow>().Where(row => row.IsVisibleInTree()).ToArray();
		Check(rows.Length == expected.Length, "The founding page previews four instincts and three label stats");
		for (int i = 0; i < rows.Length; i++) CheckRecords(rows[i], expected[i]);
		await Capture("founding");
		preview.QueueFree();
		await Frame();
	}

	private static void CheckRenown(PlayerDesk desk, AILabel rival) {
		var charts = ChartManager.Instance;
		var act = ArtistManager.Instance.GetAllArtists().First();
		RecordRuntimeData Release(string id, string title, AILabel label) {
			charts.ReleaseRecord(new Record {
				recordId = id, title = title, artistId = act.artistId, artistName = act.stageName,
				primaryGenre = act.primaryGenre, isPlayerOwned = label.isPlayerOwned, labelId = label.labelId,
				releaseDate = TimeManager.Instance.CurrentDate
			});
			return charts.GetRecordRuntimeData(id);
		}

		var record = Release("renown_test_single", "Last Train", desk.Label);
		var local = Release("renown_test_local", "Midnight Special", desk.Label);
		Release("renown_test_rival", "Somebody Else's Hit", rival).peakPosition = 1;
		Check(desk.ReadRenown().Points == 0, "Uncharted releases and rival hits do not earn this founder renown");
		record.peakPosition = 82;
		Check(desk.ReadRenown().Points == 1, "A national chart debut earns renown");
		record.peakPosition = 32;
		Check(desk.ReadRenown().Points == 4, "A better result replaces the single's earlier credit");
		record.peakPosition = 8;
		local.regionalData.Values.First().breakoutStage = RegionalBreakoutStage.RegionalBreakout;
		Check(desk.ReadRenown().Points == 9 && desk.ReadRenown().NextThreshold == 12, "Distinct release milestones add up and show the next threshold");
		Check(Mathf.IsEqualApprox(desk.ReadContractOutlook(act, false).Credibility, PlayerDesk.CredibilityOf(desk.Label, 0) + 0.018f),
			"Earned renown raises player contract credibility");

		var saved = desk.CaptureState();
		string json = JsonSerializer.Serialize(saved, SaveGameService.TestJsonOptions);
		var legacy = JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions);
		legacy.RenownCredits = null;
		Check(desk.RestoreState(legacy, out string oldMessage) && desk.ReadRenown().Points == 9,
			$"A legacy save reads its existing catalogue for renown. {oldMessage}");
		var restored = JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions);
		restored.ReleasedRecords.Clear();
		Check(desk.RestoreState(restored, out string newMessage) && desk.ReadRenown().Points == 9 && !desk.ReleasedRecords.Any(),
			$"Earned renown survives a saved round trip and loss of the underlying records. {newMessage}");
	}

	private async Task Frame() {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
	}

	private void Click(Control control) {
		Vector2 position = control.GetGlobalRect().GetCenter();
		GetViewport().PushInput(new InputEventMouseButton { Position = position, ButtonIndex = MouseButton.Left, Pressed = true }, true);
		GetViewport().PushInput(new InputEventMouseButton { Position = position, ButtonIndex = MouseButton.Left }, true);
	}

	private async Task Capture(string view) {
		if (DisplayServer.GetName() == "headless") return;
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://tmp/player-menu-{view}.png"));
	}

	private static IEnumerable<Node> Descendants(Node root) {
		foreach (Node child in root.GetChildren()) {
			yield return child;
			foreach (Node nested in Descendants(child)) yield return nested;
		}
	}

	private static void CheckRecords(RecordTierRow row, int tier) {
		var records = row.GetChildren().OfType<TextureRect>().Where(icon => icon.IsVisibleInTree()).ToArray();
		Check(records.Length == tier && records.All(icon => icon.Texture?.ResourcePath == $"res://Art/Player Menu/{tier}.png"),
			$"Tier {tier} displays {tier} records with its own skin");
	}

	private static bool Shows(Node root, string text) => Descendants(root).OfType<Label>()
		.Any(label => label.IsVisibleInTree() && label.Text.Contains(text, StringComparison.Ordinal));

	private static void Press(Node root, string text) => Descendants(root).OfType<Button>()
		.Single(button => button.IsVisibleInTree() && !button.Disabled && button.Text == text).EmitSignal(BaseButton.SignalName.Pressed);

	private static void Check(bool condition, string explanation) {
		if (!condition) throw new InvalidOperationException(explanation);
	}
}
