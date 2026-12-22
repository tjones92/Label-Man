using Godot;

public partial class UIManager {
	private Button playerMenuButton;
	private PlayerCharacterPanel playerMenu;
	private bool returnToCharacterFromLabel;

	private void BuildPlayerMenuNavigation() {
		mainHud.ClockButton.Pressed += () => {
			if (CanUseOfficeNavigation() && !DeskCovered() && !PaperModal.IsOpen) ShowCalendarPopup(mainHud.ClockButton);
		};
		playerMenuButton = mainHud.PortraitButton;
		playerMenuButton.Pressed += () => {
			if (CanUseOfficeNavigation() && !DeskCovered() && !PaperModal.IsOpen) ShowPlayerMenu();
		};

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
