using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class UIManager {
	private readonly Dictionary<string, Button> propByTab = new();
	private readonly Dictionary<Control, Rect2> roomAreas = new();
	private bool showingStorefront;
	private Node3D storefront;
	private StreetLife streetLife;
	private Transform3D roomShot;
	private float roomFar;
	private Transform3D roomRolodex;
	private readonly Dictionary<Node3D, Transform3D> upstairsAshtray = new();
	private Transform3D ashtrayMove;
	private static readonly string[] UpstairsLights = { "Daylight", "WindowLight", "DeskLamp", "ShadeGlow" };

	// The signed lease is still the upstairs office until the movers actually arrive.
	// Keep the shared drawer, camera and separately animated ashtray batches in the viewport.
	private void SetStorefront(bool active) {
		if (showingStorefront == active || officePhoneCamera == null || officeDoor == null) return;
		var room = officeViewport.GetNode<Node3D>("Office");
		var rolodex = officeViewport.GetNode<Node3D>("OfficeRolodex");
		if (storefront == null) {
			var model = GD.Load<PackedScene>("res://UI/Office/storefront.glb");
			if (model == null) return;
			storefront = model.Instantiate<Node3D>();
			storefront.Name = "Storefront";
			storefront.GetNode<Camera3D>("Menu camera").Current = false;
			var bowl = room.GetNode<Node3D>("Molded glass ashtray");
			var shopBowl = storefront.GetNode<Node3D>("Molded glass ashtray");
			shopBowl.Hide();
			// Both offices share the original bowl and its save-driven contents, carried to the shop's place for it.
			ashtrayMove = shopBowl.Transform * bowl.Transform.AffineInverse();
			foreach (var piece in ashtrayWaste.Append(bowl)) if (piece != null) upstairsAshtray[piece] = piece.Transform;
			foreach (var child in storefront.GetChildren().OfType<Node3D>())
				if (child.Name.ToString().StartsWith("OfficeAshtrayWaste", StringComparison.Ordinal)) child.Hide();
			storefront.GetNode<Node3D>("Desk swivel chair").Hide();
			foreach (var part in storefront.GetChildren().OfType<Node3D>().Where(c => c.Name.ToString().StartsWith("Street", StringComparison.Ordinal)))
				StreetLife.Sort(part);
			officeViewport.AddChild(storefront);
			streetLife = new StreetLife(officeBackdrop, officeViewport, () => officeBackdrop.IsVisibleInTree() && !DeskCovered());
			storefront.AddChild(streetLife);
			roomShot = officeWideShot;
			roomFar = officePhoneCamera.Far;
			roomRolodex = rolodex.Transform;
		}
		showingStorefront = active;
		storefront.Visible = active;
		foreach (var child in room.GetChildren().OfType<Node3D>()) {
			if (child is Camera3D || child.Name.ToString() is "OfficeIntroSet" or "Right record sleeves"
				or "Desk swivel chair" or "Molded glass ashtray" || ashtrayWaste.Contains(child)) continue;
			child.Visible = !active;
		}
		foreach (var (piece, home) in upstairsAshtray) piece.Transform = active ? ashtrayMove * home : home;
		foreach (string light in UpstairsLights) officeViewport.GetNode<Light3D>(light).Visible = !active;
		officeViewport.GetNode<Node3D>("StorefrontLights").Visible = active;
		LightOffice(officeLitHour);
		var camera = storefront.GetNode<Camera3D>("Menu camera");
		officeWideShot = active ? camera.GlobalTransform : roomShot;
		streetLife.Desk = camera.GlobalTransform;
		officePhoneCamera.Far = active ? camera.Far : roomFar;
		officePhoneCamera.MakeCurrent();
		if (!ConvictionDrawerActive && !officePhoneFocused) {
			officePhoneTween?.Kill();
			officePhoneCamera.GlobalTransform = officeWideShot;
			paintedLayer.Show();
		}
		streetLife.Show(active);
		SetReceiverLift(0);
		phoneReceiver = (active ? storefront : room).GetNode<Node3D>("OfficePhoneReceiver");
		receiverRest = phoneReceiver.Position;
		rolodex.Transform = active ? new Transform3D(new Basis(Vector3.Up, -.256f), new Vector3(1.0f, .82f, -1.40f)) : roomRolodex;
		officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

		// Rectangles are measured in the same 1920 x 1080 space as the original desk.
		void Place(Control control, Rect2 area) {
			if (control == null) return;
			roomAreas.TryAdd(control, new Rect2(control.Position, control.Size));
			var rect = active ? area : roomAreas[control];
			control.Position = rect.Position;
			control.Size = rect.Size;
		}
		Place(officeDoor, new(1118, 136, 292, 480));
		Place(officeBook, new(1100, 832, 285, 190));
		Place(officeWait, new(1399, 854, 432, 222));
		Place(GetNode<Button>("OfficeDrawer"), new(205, 535, 185, 165));
		Place(GetNode<Button>("OfficeNoticeboard"), new(1436, 170, 110, 380));
		Place(GetNode<Button>("OfficePhoneRolodex"), new(1486, 612, 434, 232));
		Place(ringingPhone, new(1456, 616, 357, 226));
		Place(propByTab["CATALOG"], new(390, 628, 326, 160));
		Place(propByTab["LEDGER"], new(1560, 412, 252, 126));
		Place(propByTab["BOOKS"], new(474, 792, 612, 178));
		Place(propByTab["ROSTER"], new(596, 975, 800, 104));
		Place(billboardButton, new(0, 795, 470, 240));
		Place(calendarButton, new(995, 640, 470, 188));
		doorNotesOnFloor.Position = active ? new Vector2(1205, 500) - DoorNotesAt : Vector2.Zero;
		messageSlips.Position = active ? new Vector2(0, 290) : Vector2.Zero;   // taped to the window beside the door
		paintedGold.Storefront = active;
		paintedStack.Storefront = paintedRecords.Storefront = active;
		paintedStack.QueueRedraw();
		// The calendar lettering pivots around each card's centre.
		Vector2[] centres = { new(1095, 716), new(1232, 723), new(1373, 729) };
		int[] slots = { 0, 2, 3 };
		for (int i = 0; i < slots.Length; i++) {
			var label = calendarCards[slots[i]];
			var centre = active ? centres[i] : CalendarCardRects[i].Centre;
			label.Position = centre - label.PivotOffset;
			label.Scale = active ? Vector2.One * .88f : Vector2.One;
			label.Rotation = active ? .05f : CalendarCardRects[i].Tilt;
		}
		calendarCards[1].Position = (active ? centres[1] : CalendarCardRects[1].Centre)
			+ new Vector2(0, active ? 32 : 38) - calendarCards[1].PivotOffset;
		calendarCards[1].Rotation = active ? .05f : CalendarCardRects[1].Tilt;
		sittingCountdown.Position = active ? centres[2] + new Vector2(-61, 30) : CalendarCardRects[2].Centre + new Vector2(-71, 32);
		sittingCountdown.Scale = active ? Vector2.One * .88f : Vector2.One;
	}

	private readonly Dictionary<Button, Label> roomLabels = new();
	private Button officeDoor, officeBook, officeWait;
	private readonly Node3D[] ashtrayWaste = new Node3D[PlayerDesk.AshtrayCapacity];
	private Camera3D officePhoneCamera;
	private Transform3D officeWideShot;
	private Tween officePhoneTween;
	private bool officePhoneFocused;

	private void UpdateAshtray(int batches) {
		bool changed = false;
		for (int i = 0; i < ashtrayWaste.Length; i++) {
			bool show = i < batches;
			if (ashtrayWaste[i] == null || ashtrayWaste[i].Visible == show) continue;
			ashtrayWaste[i].Visible = show;
			changed = true;
		}
		if (changed && officeViewport.RenderTargetUpdateMode != SubViewport.UpdateMode.Always)
			officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
	}

	private bool CanUseOfficeNavigation() => PlayerDesk.Instance is { HasLabel: true, IsGameOver: false, LienMorningPending: false };

	private void BuildOfficeNavigation() {
		officeDoor = AddRoomHotspot("OfficeDoor", "GO OUT", new Rect2(530, 150, 213, 230), OpenOfficeDoor);
		GlowOnHover(officeDoor);
		officeBook = AddRoomHotspot("OfficeBook", "DIARY", new Rect2(974, 680, 286, 185),
			() => deskPanel?.OpenAppointmentBook(PlayerDesk.Instance, this));
		officeWait = AddRoomHotspot("OfficeAshtray", "WAIT", new Rect2(1443, 752, 475, 244), () => ShowCalendarPopup(officeWait));
		AddRoomHotspot("OfficeDrawer", "THE PAPER", new Rect2(797, 479, 468, 77), () => OpenOfficeAt("THE PAPER"));
		AddRoomHotspot("OfficeNoticeboard", "OFFICE SERVICES", new Rect2(75, 351, 180, 52), () => OpenOfficeAt("OFFICE SERVICES"));
		AddRoomHotspot("OfficePhoneRolodex", "PHONE & ROLODEX", new Rect2(1480, 320, 440, 164), OpenOfficePhone);
		officePhoneCamera = officeViewport?.GetCamera3D();
		if (officePhoneCamera != null) officeWideShot = officePhoneCamera.GlobalTransform;
		BuildConvictionDrawer();
		if (calendarButton != null) AddRoomLabel(calendarButton, "CALENDAR");
	}

	private Button AddRoomHotspot(string name, string caption, Rect2 area, Action open) {
		var button = new Button {
			Name = name, Flat = true, Position = area.Position, Size = area.Size,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand, TooltipText = caption
		};
		StyleHotspot(button);
		button.Pressed += () => { if (CanUseOfficeNavigation() && !DeskCovered() && !PaperModal.IsOpen) open(); };
		AddChild(button);
		if (deskPanel != null) MoveChild(button, deskPanel.GetIndex());
		deskProps.Add(button);
		AddRoomLabel(button, caption);
		return button;
	}

	/// <summary>The door answers the pointer with light instead of the amber rim: its hotspot is a patch of panelling, and a
	/// rim would draw that patch as a box.</summary>
	private static void GlowOnHover(Button button) {
		button.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
		button.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
		var glow = new HotspotGlow(0.14f) { Name = "HoverGlow", Visible = false };
		button.AddChild(glow);
		button.MouseEntered += () => glow.Visible = true;
		button.MouseExited += () => glow.Visible = false;
	}

	private void AddRoomLabel(Button button, string caption) {
		button.SetMeta("room_prop", true);   // the first-week pointer lights a prop rather than ringing it
		var tag = new PanelContainer {
			MouseFilter = Control.MouseFilterEnum.Ignore,
			GrowHorizontal = Control.GrowDirection.Both,
			GrowVertical = Control.GrowDirection.Begin
		};
		tag.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("f1e5c8"), 9, 3, 3, PaperTheme.Rust));
		var text = new Label { Text = caption, MouseFilter = Control.MouseFilterEnum.Ignore };
		text.AddThemeFontOverride("font", PaperTheme.TypedBold);
		text.AddThemeFontSizeOverride("font_size", 15);
		text.AddThemeColorOverride("font_color", PaperTheme.Ink);
		tag.AddChild(text);
		button.AddChild(tag);
		tag.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
		roomLabels[button] = text;
		foreach (var signal in new[] { Control.SignalName.MouseEntered, Control.SignalName.MouseExited })
			button.Connect(signal, Callable.From(() => UpdateOfficeNavigation(PlayerDesk.Instance, DeskCovered())));
	}

	private void UpdateOfficeNavigation(PlayerDesk desk, bool covered) {
		bool available = CanUseOfficeNavigation() && !covered;
		foreach (var (prop, label) in roomLabels) {
			prop.Visible = available;
			label.GetParent<PanelContainer>().Visible = available && prop.IsHovered() &&
				calendarPopup?.Visible != true;
		}
		if (officeDoor != null) {
			bool knocking = desk?.Calling == PlayerDesk.CallerAt.Door;
			roomLabels[officeDoor].Text = knocking ? "ANSWER THE DOOR" : "GO OUT";
			officeDoor.TooltipText = roomLabels[officeDoor].Text;
		}
		UpdateConvictionPull(desk);
		UpdateAwayCard(desk, available);
	}

	// Out of town the painted room is only where the papers are read: say so, and keep the way home on it.
	private PanelContainer awayCard;
	private Label awayText;
	private Button awayHome;

	private void UpdateAwayCard(PlayerDesk desk, bool available) {
		bool away = available && desk is { AtHome: false };
		if (!away) { awayCard?.Hide(); return; }
		if (awayCard == null) {
			awayCard = new PanelContainer { Name = "AwayCard", ZIndex = 5, Theme = PaperTheme.Build() };
			awayCard.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
			awayCard.GrowHorizontal = Control.GrowDirection.Both;
			awayCard.OffsetTop = 14;
			var sheet = PaperStyleBox.Sheet(new Color("ead9b0"), 18, 10, 6, new Color("8c6f38"));
			sheet.BorderWidth = 2; sheet.ShadowAlpha = .4f;
			awayCard.AddThemeStyleboxOverride("panel", sheet);
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 18);
			awayCard.AddChild(row);
			awayText = new Label { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
			awayText.AddThemeFontSizeOverride("font_size", 18);
			awayText.AddThemeColorOverride("font_color", new Color("2b2115"));
			row.AddChild(awayText);
			awayHome = new Button { CustomMinimumSize = new Vector2(170, 40) };
			awayHome.Pressed += () => {
				if (!DeskCovered() && !PaperModal.IsOpen) OpenDoorDestination(() => deskPanel.HeadHome());
			};
			row.AddChild(awayHome);
			AddChild(awayCard);
		}
		string town = desk.CurrentCity?.name ?? "town";
		awayText.Text = $"YOU'RE IN {town.ToUpperInvariant()}  ·  the office is back in {desk.Label.headquartersCity}";
		int hours = desk.TravelQuote(desk.CurrentCityId, desk.Label.homeCityId).Hours;
		awayHome.Text = $"{(desk.ActiveMode == PlayerDesk.TransportMode.Car ? "DRIVE" : desk.ActiveMode == PlayerDesk.TransportMode.Bus ? "BUS" : "CAB")} HOME ({hours}h)";
		awayCard.Show();
		// Centred by hand: a container that grew after it was anchored hangs off to one side.
		var card = awayCard.GetCombinedMinimumSize();
		awayCard.OffsetLeft = -card.X / 2f; awayCard.OffsetRight = card.X / 2f;
	}

	private static string OfficeNextAction(PlayerDesk desk) => desk.FirstWeekCurrent switch {
		FirstWeekStep.Hear => "Click the door and pick a set to hear.",
		FirstWeekStep.Answer when desk.FirstWeekVisitLater => "There’s time before your appointment. Check today’s sets or wait at the desk.",
		FirstWeekStep.Answer when desk.FirstWeekVisitToday => "Check the appointment book.",
		FirstWeekStep.Record or FirstWeekStep.Cut when desk.FirstWeekStudioTomorrow => "It’s too late to book today. Right-click the calendar to turn in.",
		FirstWeekStep.Record => "Choose Studio at the door to set up your first record.",
		FirstWeekStep.Cut when desk.FirstWeekStudioOvernight => "Right-click the calendar to turn in. The studio is booked again tomorrow.",
		FirstWeekStep.Cut when desk.Session != null => "Go back to the studio and print the sides.",
		FirstWeekStep.Cut when desk.FirstWeekMaterialInFlight => "Right-click the calendar to turn in while they work up the new song.",
		FirstWeekStep.Cut when desk.FirstWeekNeedsMaterial => "Open the roster and manage the act to teach a cover or commission a song.",
		FirstWeekStep.Cut => "Choose Studio at the door to cut the flip.",
		FirstWeekStep.Press or FirstWeekStep.Date when !desk.AtHome => "Drive home before doing the plant paperwork.",
		FirstWeekStep.Press when desk.FirstWeekPressShort => "Open the books and look at the cash options.",
		FirstWeekStep.Date when desk.FirstWeekDateTomorrow => "Right-click the calendar to turn in. Set the ship date tomorrow.",
		FirstWeekStep.Release => $"The single ships {desk.FirstWeekSingle?.Date.ToHeadlineString()}. Use the calendar to move ahead.",
		FirstWeekStep.Assemble or FirstWeekStep.Press or FirstWeekStep.Date => PlayerDesk.FirstWeekTitle(desk.FirstWeekCurrent.Value) + " in the catalog.",
		_ => PlayerDeskPanel.NextUpHint(desk)
	};

	private Control OfficeFirstWeekTarget(PlayerDesk desk) {
		if (DeskCovered() || PaperModal.IsOpen) return null;
		return desk.FirstWeekCurrent switch {
			FirstWeekStep.Hear or FirstWeekStep.Ask => officeDoor,
			FirstWeekStep.Answer when desk.FirstWeekVisitLater => officeWait,
			FirstWeekStep.Answer when desk.FirstWeekVisitToday || desk.FirstWeekVisit is { Minute: null } => officeBook,
			FirstWeekStep.Answer when desk.FirstWeekNeedsAnotherAct || desk.FirstWeekTheirSetId != null || desk.FirstWeekObjectionId != null || desk.FirstWeekRehearsal != null => officeDoor,
			FirstWeekStep.Answer => calendarButton,
			FirstWeekStep.Record or FirstWeekStep.Cut when desk.FirstWeekStudioTomorrow => calendarButton,
			FirstWeekStep.Cut when desk.FirstWeekStudioOvernight => calendarButton,
			FirstWeekStep.Cut when desk.FirstWeekMaterialInFlight => calendarButton,
			FirstWeekStep.Cut when desk.FirstWeekNeedsMaterial => propByTab.GetValueOrDefault("ROSTER") ?? officeDoor,
			FirstWeekStep.Press or FirstWeekStep.Date when !desk.AtHome => officeDoor,
			FirstWeekStep.Press when desk.FirstWeekPressShort => deskProps.FirstOrDefault(p => p.Name.ToString().StartsWith("PropBOOKS", StringComparison.Ordinal)),
			FirstWeekStep.Date when desk.FirstWeekDateTomorrow => calendarButton,
			FirstWeekStep.Release => calendarButton,
			FirstWeekStep.Assemble or FirstWeekStep.Press or FirstWeekStep.Date => deskProps.FirstOrDefault(p => p.Name.ToString().StartsWith("PropCATALOG", StringComparison.Ordinal)),
			_ => officeDoor
		};
	}

	internal List<Control> OfficeFirstWeekTargets(PlayerDesk desk) {
		return OfficeFirstWeekTarget(desk) is { } target ? new List<Control> { target } : null;
	}

	private void OpenOfficeDoor() {
		var desk = PlayerDesk.Instance;
		if (desk.Calling == PlayerDesk.CallerAt.Door) { PickUpFromTheDesk(); return; }
		OpenDoorDestination(() => deskPanel.OpenCityMap());
	}

	internal void OpenOfficeStudio() {
		var desk = PlayerDesk.Instance;
		if (desk.Session is { } session) { OpenStudio(session.ArtistId); return; }
		if (desk.ActiveStudioTrip is { } trip && trip.CityId == desk.CurrentCityId) { OpenStudio(trip.ArtistId); return; }
		var acts = desk.Roster.ToList();
		if (acts.Count == 1) { OpenStudio(acts[0].artistId); return; }
		var modal = PaperModal.Open(deskPanel, "WHO'S GOING INTO THE STUDIO?");
		foreach (var act in acts) {
			var choice = new Button { Text = act.stageName, Alignment = HorizontalAlignment.Left };
			choice.Pressed += () => { modal.Close(); OpenStudio(act.artistId); };
			modal.Body.AddChild(choice);
			choice.SetMeta("artist_id", act.artistId);
		}
		modal.AddButton("STAY HERE", null);
	}

	internal void OpenDoorDestination(Action open) {
		OfficeFoley.Play(this, "door", -11f);
		open();
		isUIOpen = true;
		UpdateMainHud();
	}

	internal void FromFilesToDoor() {
		OpenDoorDestination(() => deskPanel.OpenCityMap());
	}

	private void OpenOfficePhone() {
		if (PlayerDesk.Instance?.Calling == PlayerDesk.CallerAt.Phone) PickUpFromTheDesk();
		else deskPanel?.OpenRolodex();
	}

	internal bool IsOfficePanel(PlayerDeskPanel panel) => deskPanel == panel;

	internal void FocusOfficePhone(bool focused) {
		if (officePhoneCamera == null || officePhoneFocused == focused) return;
		officePhoneFocused = focused;
		OfficeFoley.Play(this, focused ? "card" : "receiver", -13f);
		officePhoneTween?.Kill();
		paintedLayer.Hide();
		var from = officePhoneCamera.GlobalTransform;
		// Keep the props on the right, beside the 2D tray and phone controls.
		var closePosition = new Vector3(.31f, 1.31f, -.79f);
		var cornerShot = new Transform3D(Basis.Identity, closePosition).LookingAt(new Vector3(-.03f, .91f, -2.3f), Vector3.Up);
		if (showingStorefront)
			cornerShot = new Transform3D(Basis.Identity, new Vector3(.35f, 1.27f, -.44f))
				.LookingAt(new Vector3(.34f, .87f, -1.47f), Vector3.Up);
		var to = focused ? cornerShot : officeWideShot;
		officePhoneTween = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		officePhoneTween.TweenMethod(Callable.From<float>(weight => {
			officePhoneCamera.GlobalTransform = from.InterpolateWith(to, weight);
			if (officeViewport.RenderTargetUpdateMode != SubViewport.UpdateMode.Always)
				officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		}), 0f, 1f, .2);
		officePhoneTween.Finished += () => {
			if (!focused) paintedLayer.Show();
			UpdateMainHud();
		};
	}

	internal Control FirstWeekCalendarTarget(PlayerDesk desk) {
		if (calendarPopup?.Visible == true) {
			Button target = desk.FirstWeekCurrent switch {
				FirstWeekStep.Release => nextEventButton,
				FirstWeekStep.Answer when desk.FirstWeekVisitLater && ashtrayChoices.Visible =>
					ashtrayChoices.GetChild<Button>((desk.FirstWeekLeaveAt ?? 0) - desk.NowMinute >= 180 ? 1 : 0),
				FirstWeekStep.Answer when desk.FirstWeekVisitLater =>
					(desk.FirstWeekLeaveAt ?? 0) - desk.NowMinute >= 180 ? waitThree : waitOne,
				FirstWeekStep.Answer when !desk.FirstWeekVisitToday && !desk.FirstWeekNeedsAnotherAct => endDay,
				_ when desk.FirstWeekStudioTomorrow || desk.FirstWeekStudioOvernight ||
					desk.FirstWeekTableTomorrow || desk.FirstWeekDateTomorrow => endDay,
				_ => null
			};
			return target is { Disabled: false, Visible: true } ? target : null;
		}
		if (desk.FirstWeekCurrent != FirstWeekStep.Release && !desk.FirstWeekDateTomorrow) return null;
		return morningPaper?.Visible == true ? morningPaper.FindChild("FoldThePaper", true, false) as Control : null;
	}

	internal void ShowOfficeTimeMessage(string message) => ShowAnnouncement(message);

	private bool HandleOfficeShortcut(InputEvent input) {
		if (input is not InputEventKey { Pressed: true, Echo: false, AltPressed: false, CtrlPressed: false, MetaPressed: false } key
			|| PaperModal.IsOpen || !CanUseOfficeNavigation() || (DeskCovered() && deskPanel?.FilesOpen != true)
			|| gameMenu?.Visible == true || morningPaper?.Visible == true
			|| GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return false;
		string tab = key.Keycode switch {
			Key.Key1 => "ROSTER", Key.Key2 => "CATALOG", Key.Key3 => "DISTRIBUTION", Key.Key4 => "BOOKS", _ => null
		};
		if (tab != null) OpenDoorDestination(() => deskPanel.OpenAtTab(tab));
		else if (key.Keycode is Key.D or Key.P) {
			if (deskPanel.FilesOpen) deskPanel.ClosePanel();
			if (key.Keycode == Key.D) OpenOfficeDoor();
			else OpenOfficePhone();
		} else return false;
		GetViewport().SetInputAsHandled();
		return true;
	}
}
