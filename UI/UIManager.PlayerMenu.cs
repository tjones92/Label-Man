using Godot;

public partial class UIManager {
	private Button playerMenuButton;
	private PlayerCharacterPanel playerMenu;
	private bool returnToCharacterFromLabel;

	private void BuildPlayerMenuNavigation() {
		playerMenuButton = new Button {
			Name = "PlayerMenuButton", Text = "LABEL MAN", TooltipText = "Character sheet and label dossier",
			Position = new Vector2(272, 40), Size = new Vector2(200, 56), ZIndex = 10,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand
		};
		playerMenuButton.AddThemeFontOverride("font", PaperTheme.TypedBold);
		playerMenuButton.AddThemeFontSizeOverride("font_size", 23);
		playerMenuButton.Pressed += () => {
			if (CanUseOfficeNavigation() && !DeskCovered() && !PaperModal.IsOpen) ShowPlayerMenu();
		};
		AddChild(playerMenuButton);

		if (labelDetailPanel == null) return;
		labelDetailPanel.CharacterRequested += () => { labelDetailPanel.Hide(); ShowPlayerMenu(); };
		labelDetailPanel.OfficeRequested += tab => { OnClick_CloseAll(); OpenOfficeAt(tab); };
		labelDetailPanel.Closed += () => {
			if (returnToCharacterFromLabel) ShowPlayerMenu();
			else {
				isUIOpen = chartPanel?.Visible == true || artistDetailPanel?.Visible == true || deskPanel?.Visible == true;
				UpdateMainHud();
			}
		};
	}

	private void ShowPlayerMenu() {
		if (!CanUseOfficeNavigation() || PlayerDesk.Instance is not { } desk) return;
		returnToCharacterFromLabel = false;
		if (playerMenu == null) {
			playerMenu = new PlayerCharacterPanel { Name = "PlayerCharacterPanel", ZIndex = 24, Visible = false };
			playerMenu.CloseRequested += ClosePlayerMenu;
			playerMenu.LabelRequested += () => {
				if (labelDetailPanel == null || PlayerDesk.Instance?.Label is not { } label) return;
				playerMenu.Hide();
				returnToCharacterFromLabel = true;
				OpenLabel(label.labelId);
			};
			playerMenu.ConvictionsRequested += () => {
				if (PlayerDesk.Instance?.AtHome != true || convictionPull == null) return;
				OnClick_CloseAll();
				OpenConvictionDrawer();
			};
			AddChild(playerMenu);
		}
		isUIOpen = true;
		playerMenu.Open(desk);
		UpdateMainHud();
	}

	private void ClosePlayerMenu() {
		playerMenu.Hide();
		isUIOpen = chartPanel?.Visible == true || artistDetailPanel?.Visible == true || deskPanel?.Visible == true;
		UpdateMainHud();
		if (playerMenuButton.Visible) playerMenuButton.GrabFocus();
	}
}
