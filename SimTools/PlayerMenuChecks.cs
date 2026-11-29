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
			Check(desk.FoundLabel("Rivermere Records", "detroit", FoundingArchetype.TradeInsider, null,
				new PlayerDesk.PartyMemory(), out string message), message);
			desk.DismissLienMorning();
			desk.SetInstinctPointsForChecks(1);
			var office = GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate<UIManager>();
			AddChild(office);
			await Frame();

			Press(office, "LABEL MAN");
			await Frame();
			var sheet = Descendants(office).OfType<PlayerCharacterPanel>().Single();
			Check(sheet.Visible && Shows(sheet, "The Trade Insider") && Shows(sheet, "DECEMBER POINTS  1"), "Office opens the live character sheet");
			Check(Shows(sheet, "0 RENOWN") && Shows(sheet, "Unknown"), "A fresh career starts without renown");
			var rankArt = Descendants(sheet).OfType<TextureRect>().Where(icon => icon.Material is ShaderMaterial).ToArray();
			for (int rank = 1; rank <= 6; rank++)
				Check(rankArt.Any(icon => icon.Texture?.ResourcePath == $"res://Art/Player Menu/{rank}.png"), $"Rank {rank} uses the supplied record art");
			var street = Descendants(sheet).OfType<Button>().Single(button => button.Name == "Street");
			GetViewport().PushInput(new InputEventMouseButton { Position = street.GetGlobalRect().GetCenter(), ButtonIndex = MouseButton.Left, Pressed = true }, true);
			GetViewport().PushInput(new InputEventMouseButton { Position = street.GetGlobalRect().GetCenter(), ButtonIndex = MouseButton.Left }, true);
			Check(Shows(sheet, "Read how the crowd takes an act"), "The Street card receives mouse input and updates the notebook");
			await Capture("character");
			Press(sheet, "IMPROVE THE STREET  2 → 3");
			Check(desk.InstinctPoints == 0 && desk.InstinctProfile.TheStreet == 3 && Shows(sheet, "December point"),
				"The existing spend action updates the run and the displayed ledger");
			Check(Shows(sheet, "RANK 3 OF 6"), "The rank display updates with the ledger");

			Press(sheet, "LABEL DOSSIER  →");
			await Frame();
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

	private static bool Shows(Node root, string text) => Descendants(root).OfType<Label>()
		.Any(label => label.IsVisibleInTree() && label.Text.Contains(text, StringComparison.Ordinal));

	private static void Press(Node root, string text) => Descendants(root).OfType<Button>()
		.Single(button => button.IsVisibleInTree() && !button.Disabled && button.Text == text).EmitSignal(BaseButton.SignalName.Pressed);

	private static void Check(bool condition, string explanation) {
		if (!condition) throw new InvalidOperationException(explanation);
	}
}
