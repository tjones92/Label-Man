using System;
using System.Linq;
using Godot;

public partial class UIManager {
	private Control convictionDrawerPanel, convictionBay;
	private Button convictionPull, convictionClose;
	private PanelContainer convictionDetailPanel;
	private VBoxContainer convictionDetail;
	private Node3D convictionDrawerModel, convictionPullMarker, convictionChair, convictionCardBay;
	private OmniLight3D convictionLight;
	private Vector3 convictionClosedPosition, convictionOpenPosition, convictionChairPosition;
	private Transform3D convictionReadyShot, convictionOpenShot;
	private float convictionWideFov, convictionWideNear;
	private Tween convictionTween;
	private bool convictionDrawerOpen;
	private bool ConvictionDrawerActive => convictionDrawerOpen || convictionTween != null || convictionReveal != null;

	private void BuildConvictionDrawer() {
		var model = officeViewport?.GetNodeOrNull<Node3D>("ConvictionDrawerModel");
		Node3D Marker(string name) => model?.FindChild(name, true, false) as Node3D;
		convictionDrawerModel = Marker("ConvictionDrawer");
		convictionPullMarker = Marker("DrawerPull");
		convictionCardBay = Marker("CardBay");
		convictionChair = officeViewport?.FindChild("Desk*swivel*chair", true, false) as Node3D;
		convictionLight = officeViewport?.GetNodeOrNull<OmniLight3D>("ConvictionDrawerFill");
		var open = Marker("DrawerOpenPosition");
		var eye = Marker("DrawerCameraEye");
		var target = Marker("DrawerCameraTarget");
		if (officePhoneCamera == null || convictionDrawerModel == null || convictionPullMarker == null ||
			convictionCardBay == null || open == null || eye == null || target == null) return;

		convictionClosedPosition = convictionDrawerModel.GlobalPosition;
		convictionOpenPosition = open.GlobalPosition;
		convictionChairPosition = convictionChair?.GlobalPosition ?? Vector3.Zero;
		convictionWideFov = officePhoneCamera.Fov;
		convictionWideNear = officePhoneCamera.Near;
		// The ready shot is frame 14 of the Blender scene, just before the drawer starts to move.
		convictionReadyShot = new Transform3D(Basis.Identity, new Vector3(-.03f, 1.211f, .456f))
			.LookingAt(convictionPullMarker.GlobalPosition, Vector3.Up);
		convictionOpenShot = new Transform3D(Basis.Identity, eye.GlobalPosition)
			.LookingAt(target.GlobalPosition, Vector3.Up);

		// The seated wide shot points over the desk. This foreground control lets the player look down at its pull.
		convictionPull = AddRoomHotspot("ConvictionPull", "DESK DRAWER", new Rect2(874, 1008, 172, 45), OpenConvictionDrawer);
		convictionPull.Flat = false;
		convictionPull.ZIndex = 12;
		convictionPull.AddThemeStyleboxOverride("normal", PaperStyleBox.Sheet(new Color("593a25"), 10, 5, 4, new Color("b89152")));
		convictionPull.AddThemeStyleboxOverride("focus", HotspotRim());
		convictionPull.AddThemeFontOverride("font", PaperTheme.TypedBold);
		foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
			convictionPull.AddThemeColorOverride(state, new Color("fae6ba"));

		convictionDrawerPanel = new Control { Name = "ConvictionDrawerOverlay", Visible = false, ZIndex = 40, Theme = PaperTheme.Build() };
		AddChild(convictionDrawerPanel);
		convictionDrawerPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		convictionDrawerPanel.GuiInput += input => {
			if (!PaperModal.IsOpen && input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
				CloseConvictionDrawer();
		};
		convictionBay = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		convictionDrawerPanel.AddChild(convictionBay);
		convictionBay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		looseTray = new Control { Name = "LooseConvictions", MouseFilter = Control.MouseFilterEnum.Ignore };
		convictionDrawerPanel.AddChild(looseTray);
		looseTray.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		convictionClose = new Button { Text = "CLOSE DRAWER", MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		convictionClose.Pressed += CloseConvictionDrawer;
		convictionDrawerPanel.AddChild(convictionClose);
		convictionClose.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
		convictionClose.OffsetLeft = -185;
		convictionClose.OffsetRight = -24;
		convictionClose.OffsetTop = -59;
		convictionClose.OffsetBottom = -22;

		convictionDetailPanel = new PanelContainer { Visible = false };
		convictionDetailPanel.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("ebd9ae"), 16, 14, 5, new Color("51301c")));
		convictionDrawerPanel.AddChild(convictionDetailPanel);
		convictionDetailPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.RightWide);
		convictionDetailPanel.OffsetTop = 86;
		convictionDetailPanel.OffsetBottom = -80;
		convictionDetailPanel.OffsetLeft = -370;
		convictionDetailPanel.OffsetRight = -20;
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		convictionDetailPanel.AddChild(scroll);
		convictionDetail = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		convictionDetail.AddThemeConstantOverride("separation", 10);
		scroll.AddChild(convictionDetail);
		convictionDrawerPanel.Resized += () => { LayoutConvictionCards(); LayoutDeskCard(); };
	}

	private void UpdateConvictionPull(PlayerDesk desk) {
		if (convictionPull == null) return;
		convictionPull.Visible &= desk?.AtHome == true;
		convictionPull.Text = desk?.HasConvictionNews == true ? "DESK DRAWER  ◆" : "DESK DRAWER";
		roomLabels[convictionPull].GetParent<PanelContainer>().Hide();
	}

	private void OpenConvictionDrawer() {
		if (PlayerDesk.Instance is not { AtHome: true } || ConvictionDrawerActive) return;
		// A card still face down on the desk comes first.
		if (deskCard != null && PlayerDesk.Instance.ConvictionToReveal != null && !PlayerDesk.Instance.LooseConvictions.Any()) { RevealConviction(); return; }
		convictionDrawerOpen = true;
		convictionPull.ReleaseFocus();
		paintedLayer.Hide();
		officePhoneCamera.Near = .025f;
		DrawConvictionBay();
		convictionTween = CreateTween();
		Vector3 chairClearance = convictionChairPosition + new Vector3(0, 0, .453f);
		MoveConvictionView(convictionReadyShot, 48f, convictionClosedPosition, chairClearance, .30);
		convictionTween.TweenCallback(Callable.From(() => { OfficeFoley.Play(this, "drawer-open", -8f); }));
		MoveConvictionView(convictionOpenShot, 45f, convictionOpenPosition, chairClearance, .60);
		convictionTween.TweenCallback(Callable.From(ShowConvictionCards));
		convictionTween.Finished += () => convictionTween = null;
		UpdateMainHud();
	}

	private void ShowConvictionCards() {
		PlayerDesk.Instance.ReadConvictionDrawer();
		convictionDrawerPanel.Show();
		LayoutConvictionCards();
		DrawLooseCards();
		convictionClose.GrabFocus();
	}

	private void MoveConvictionView(Transform3D shot, float fov, Vector3 drawer, Vector3 chair, double seconds) {
		Transform3D from = default;
		float fromFov = 0;
		Vector3 fromDrawer = default, fromChair = default;
		convictionTween.TweenCallback(Callable.From(() => {
			from = officePhoneCamera.GlobalTransform;
			fromFov = officePhoneCamera.Fov;
			fromDrawer = convictionDrawerModel.GlobalPosition;
			fromChair = convictionChair?.GlobalPosition ?? Vector3.Zero;
			if (convictionLight != null) convictionLight.Show();
		}));
		convictionTween.TweenMethod(Callable.From<float>(weight =>
			SetConvictionView(from.InterpolateWith(shot, weight), Mathf.Lerp(fromFov, fov, weight),
				fromDrawer.Lerp(drawer, weight), fromChair.Lerp(chair, weight))), 0f, 1f, seconds)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
	}

	private void SetConvictionView(Transform3D shot, float fov, Vector3 drawer, Vector3 chair) {
		officePhoneCamera.GlobalTransform = shot;
		officePhoneCamera.Fov = fov;
		convictionDrawerModel.GlobalPosition = drawer;
		if (convictionChair != null) convictionChair.GlobalPosition = chair;
		RefreshConvictionTray();
	}

	private void RefreshConvictionTray() {
		if (officeViewport.RenderTargetUpdateMode != SubViewport.UpdateMode.Always)
			officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
	}

	private void CloseConvictionDrawer() {
		if (!convictionDrawerOpen) return;
		convictionDrawerOpen = false;
		OfficeFoley.Play(this, "drawer-close", -9f);
		convictionDrawerPanel.Hide();
		convictionTween?.Kill();
		convictionTween = CreateTween();
		MoveConvictionView(officeWideShot, convictionWideFov, convictionClosedPosition, convictionChairPosition, .52);
		convictionTween.Finished += () => {
			convictionTween = null;
			ResetConvictionDrawer();
			UpdateMainHud();
			if (convictionPull.Visible) convictionPull.GrabFocus();
		};
	}

	private void ResetConvictionDrawer() {
		convictionTween?.Kill();
		convictionTween = null;
		DropConvictionReveal();
		convictionDrawerOpen = false;
		convictionDrawerPanel.Hide();
		ClearDrawer(convictionBay);
		SetConvictionView(officeWideShot, convictionWideFov, convictionClosedPosition, convictionChairPosition);
		officePhoneCamera.Near = convictionWideNear;
		convictionLight?.Hide();
		paintedLayer.Show();
	}

	private static readonly PackedScene ConvictionCardScene = GD.Load<PackedScene>("res://UI/ConvictionIndexCard.tscn");

	private void DrawConvictionBay(int selected = -1) {
		var desk = PlayerDesk.Instance;
		// The new faces take a moment to render. The old ones stay in the drawer until then, so nothing blinks.
		var old = convictionBay;
		convictionBay = new Control { Name = "ConvictionBay", MouseFilter = Control.MouseFilterEnum.Ignore };
		convictionDrawerPanel.AddChild(convictionBay);
		convictionDrawerPanel.MoveChild(convictionBay, old.GetIndex());
		convictionBay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		old.Hide();
		Linger(old);
		var occupants = desk.OccupiedConvictions.ToDictionary(c => c.Slot);
		bool waiting = desk.LooseConvictions.Any();
		for (int i = 0; i < desk.ConvictionSlotCount; i++) {
			int slot = i;
			occupants.TryGetValue(slot, out var card);
			var face = ConvictionCardScene.Instantiate<ConvictionIndexCard>();
			face.Name = $"ConvictionIndexCard{slot}";
			convictionBay.AddChild(face);
			if (card == null) face.SetSlot(waiting);
			else {
				var writing = CardWriting(card.Offer.Id);
				face.SetCard(card, desk.ConvictionPoints(card), writing.Art, writing.Gain, writing.Cost);
			}
			var (center, size) = ConvictionCardPlacement(slot, desk.ConvictionSlotCount);
			face.PlaceInTray(convictionCardBay, center, size, RefreshConvictionTray);
			face.Pressed += () => { if (card == null && waiting) PlaceLooseCard(slot); else ShowDrawerSlot(slot); };
		}
		if (convictionDrawerPanel.Visible) DrawLooseCards();
		LayoutConvictionCards();
		RefreshConvictionTray();
		GetTree().CreateTimer(.05).Timeout += RefreshConvictionTray;
		ShowDrawerSlot(selected, focus: false);
		if (selected >= 0) FocusDrawerSlot(selected);
	}

	private void Linger(Control leaving) => GetTree().CreateTimer(.12).Timeout += () => {
		if (!IsInstanceValid(leaving)) return;
		leaving.GetParent()?.RemoveChild(leaving);
		leaving.QueueFree();
		RefreshConvictionTray();
	};

	private static (Vector3 Center, Vector2 Size) ConvictionCardPlacement(int slot, int count) {
		float width = count <= 2 ? .224f : .59f / count - .01f;
		float step = count <= 2 ? .246f : .59f / count;
		float x = (slot - (count - 1) / 2f) * step;
		float fan = count >= 4 ? Mathf.Abs(x) * .16f : 0f;
		return (new Vector3(x, .0015f, fan), new Vector2(width, width * 4f / 3f));
	}

	private void LayoutConvictionCards() {
		if (convictionBay == null || !convictionDrawerPanel.Visible) return;
		int count = convictionBay.GetChildCount();
		Vector2 Project(Vector3 offset) => OnScreen(convictionCardBay.ToGlobal(offset));
		for (int slot = 0; slot < count; slot++) {
			var (center, size) = ConvictionCardPlacement(slot, count);
			Vector3 horizontal = new(size.X / 2, 0, 0), vertical = new(0, 0, size.Y / 2);
			convictionBay.GetChild<ConvictionIndexCard>(slot).SetHitArea(new[] {
				Project(center - horizontal - vertical),
				Project(center + horizontal - vertical),
				Project(center + horizontal + vertical),
				Project(center - horizontal + vertical)
			});
		}
	}

	private void FocusDrawerSlot(int slot) {
		if (slot >= 0 && slot < convictionBay.GetChildCount())
			convictionBay.GetChild<Button>(slot).GrabFocus();
	}

	private void ShowDrawerSlot(int slot, bool focus = true) {
		var desk = PlayerDesk.Instance;
		ClearDrawer(convictionDetail);
		var card = desk.OccupiedConvictions.FirstOrDefault(c => c.Slot == slot);
		// Loose cards lie where the notes go, so an empty slot shows them instead.
		convictionDetailPanel.Visible = card != null || slot >= 0 && !desk.LooseConvictions.Any();
		looseTray.Visible = !convictionDetailPanel.Visible;
		if (!convictionDetailPanel.Visible) return;
		convictionDetail.GetParent<ScrollContainer>().ScrollVertical = 0;
		void Text(string text, int size = 17, Font font = null, Color? ink = null) {
			var label = DrawerLabel(text, size, ink);
			if (font != null) label.AddThemeFontOverride("font", font);
			convictionDetail.AddChild(label);
		}
		void ActionButton(string text, Action action) {
			var button = new Button { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
			button.Pressed += action;
			convictionDetail.AddChild(button);
		}
		if (card == null) Text("Convictions come from the records you work and the decisions you make.", 18, PaperTheme.Elite);
		else {
			var info = CardWriting(card.Offer.Id);
			Text(card.Offer.Title, 27, PaperTheme.SerifBold, PaperTheme.Oxblood);
			Text(info.Quote, 20, PaperTheme.SerifItalic);
			Text(ConvictionReason(card.Offer), 16, PaperTheme.Typed);
			convictionDetail.AddChild(new HSeparator());
			int points = desk.ConvictionPoints(card);
			if (card.IsMulling) {
				convictionDetail.AddChild(PencilTally.Of(points, PlayerDesk.ConvictionMullingTarget, 2));
				Text($"You’re still mulling it over, and the {card.Offer.Sponsor} is no use for anything else. It should settle by {ConvictionSettles(card, points).ToHeadlineString()}.");
				Text("Sooner if you work at it: " + char.ToLowerInvariant(info.Legwork[0]) + info.Legwork[1..]);
				ActionButton("PULL FROM DRAWER", () => { if (desk.TryPullMullingConviction(card.Offer.Id)) DrawConvictionBay(); });
			}
			if (card.IsClearing) {
				convictionDetail.AddChild(PencilTally.Of(points, PlayerDesk.ConvictionClearingTarget, 2));
				Text("You’re talking yourself out of it. The slot frees up in a few days.");
			}
			if (card.IsHeld) {
				Text($"Yours since {card.HeldOn.Value.ToHeadlineString()}.");
				string standing = card.Verdict switch {
					ConvictionVerdict.Vindicated => "The trade is proving you right. The gain is stronger.",
					ConvictionVerdict.Contradicted => "The trade is proving you wrong. The cost is stronger" + (info.Counter != null ? ", and nobody buys the argument any more." : "."),
					_ => "The jury is still out."
				};
				Text(standing);
				if (info.Counter != null && card.Verdict != ConvictionVerdict.Contradicted)
					Text((card.Verdict == ConvictionVerdict.Vindicated ? "You can say it and mean it: " : "You can try it on people: ") + char.ToLowerInvariant(info.Counter[0]) + info.Counter[1..]);
				ActionButton("RENOUNCE", () => {
					var confirm = PaperModal.Open(this, "RENOUNCE " + card.Offer.Title.ToUpperInvariant());
					confirm.Body.AddChild(DrawerLabel("Effects end now. Clearing takes at least three days and leaves a scar. The card can be earned again after a year.", 19));
					confirm.AddButton("KEEP CARD", null);
					confirm.AddButton("RENOUNCE", () => { if (desk.TryRenounceConviction(card.Offer.Id)) DrawConvictionBay(slot); }, PaperModal.ButtonKind.Danger);
				});
			}
			foreach (var verdict in card.Verdicts.AsEnumerable().Reverse())
				Text($"{verdict.Year}, quarter {verdict.Quarter}: {verdict.Verdict.ToString().ToLowerInvariant()}. {verdict.Evidence}", 15, PaperTheme.Typed);
		}
		if (desk.ConvictionScars.Count > 0) ActionButton("CARDS YOU GAVE UP", () => ShowConvictionScars(slot));
		ActionButton("BACK TO DRAWER", () => { ShowDrawerSlot(-1); FocusDrawerSlot(slot); });
		if (focus) FocusDrawerSlot(slot);
	}

	/// <summary>When it settles if the player does nothing about it: a point a day, and never inside two weeks.</summary>
	private static GameDate ConvictionSettles(ConvictionCardSaveData card, int points) {
		GameDate drifting = (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).AddDays(PlayerDesk.ConvictionMullingTarget - points);
		return drifting > card.EarliestHeldOn.Value ? drifting : card.EarliestHeldOn.Value;
	}

	private void ShowConvictionScars(int slot) {
		ClearDrawer(convictionDetail);
		var back = new Button { Text = "BACK TO DRAWER" };
		back.Pressed += () => ShowDrawerSlot(slot);
		convictionDetail.AddChild(back);
		foreach (var scar in PlayerDesk.Instance.ConvictionScars.Reverse()) {
			convictionDetail.AddChild(DrawerLabel(scar.Title, 21));
			convictionDetail.AddChild(DrawerLabel($"{scar.Note}\nCleared {scar.RenouncedOn.ToHeadlineString()}.\nCooldown ends {scar.CooldownUntil.ToHeadlineString()}.", 17));
		}
		back.GrabFocus();
	}

	private static void ClearDrawer(Control parent) {
		foreach (Node node in parent.GetChildren()) { parent.RemoveChild(node); node.QueueFree(); }
	}

	internal static Label DrawerLabel(string text, int size, Color? color = null) {
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color ?? PaperTheme.Ink);
		return label;
	}

	private static (string Art, string Quote, string Gain, string Cost, string Legwork, string Counter) CardWriting(string id) {
		const string art = "res://Art/Conviction Cards/";
		return id switch {
			PlayerDesk.WurlitzerId => (art + "wurlitzer.png", "“One good route can keep a record alive.”",
				"Faster operator rapport.", "Slower rapport from daytime Top 40 pitches.",
				"Work a placement, report or reorder with an operator.", "Ask an operator for an earlier top-up."),
			PlayerDesk.GuitarBandsId => (art + "gtrbands.png", "“Offer them the market you can actually reach.”",
				"Clearer traditional and teen pop deal reads.", "Less precise guitar-band deal reads.",
				"Open terms with a traditional or teen pop act.", "Re-table a short regional offer to a guitar act."),
			PlayerDesk.CutItMonoId => (art + "cutitmono.png", "“If they hit together, the record will come through any speaker.”",
				"Tighter ensemble playing on whole-band mono passes.", "Higher studio room bills.",
				"Book a studio date or cut a paid demo.", "Ask a band cutting in mono to tighten the ending."),
			PlayerDesk.ThreeMinutesId => (art + "3mins.png", "“Get to the part they'll be singing on the way home.”",
				"Better Top 40 rotation prospects for strong, non-novelty singles up to three minutes.",
				"More tension and less feel when cutting longer sides.", "Trim a take's intro and ending or pitch a Top 40 DJ.",
				"Make the case for a compact single in a personal pitch to a Top 40 DJ."),
			PlayerDesk.MartiniId => (art + "martini.png", "“Listen to how those voices finish the line together.”",
				"Clearer reads on polished singers.", "Less precise reads on rough voices.",
				"Scout a set with lead singing or rehearse singers in the studio.", "Pin a vocal follow-up before hearing polished singers again."),
			PlayerDesk.RealFolkId => (art + "realfolk.png", "“If the song holds up in a quiet room, you've got something.”",
				"Clearer musical reads on acoustic folk acts.", "Colder personal pitches for pop singles at Top 40 stations.",
				"Scout a set in a coffeehouse or listening room.", "Pin a material follow-up and hear the songs again in a quiet room."),
			PlayerDesk.AllowanceId => (art + "allowanceecon.png", "“Find out what they buy when it's their own money.”",
				"Youth acts are warmer when you ask them to hear a deal.", "Album-oriented acts take more convincing.",
				"Work youth records at shops, hops or Top 40 stations, or scout youth acts in clubs and halls.",
				"Bring up the crowd when approaching a youth act you've heard recently."),
			PlayerDesk.RoomNeverLiesId => (art + "roomneverlies.png", "“Watch who's still there for the last song.”",
				"Clearer reads on acts heard live.", "Less precise demo and playback reads when you lack a full live set.",
				"Scout a live set.", "Pin a stage follow-up and watch how the next room responds."),
			PlayerDesk.TrunkToTurntableId => (art + "trunkturntable.png", "“Show them the home numbers. Then open the next town.”",
				"Warmer wholesale pitches and better reporting at home and in neighboring markets.",
				"Release campaigns with at least $250 of promotion cost more.", "Work a home or neighboring shop, station or wholesale house.",
				"Cite the home sales when pitching a wholesale house that still needs convincing."),
			PlayerDesk.PayOohLaId => (art + "payoohla.png", "“A man who takes one envelope remembers where it came from.”",
				"More pull from accepted cash payola arrangements.", "Every accepted cash deal adds more scandal exposure.",
				"Resolve a cash pitch with a DJ.", "Answer pushback on a cash pitch with the Fixer’s argument."),
			PlayerDesk.SinglesPayRentId => (art + "singlespay.png", "“Count what came back on both sides of the disc.”",
				"Lower quotes on 45 pressings.", "Album-minded acts ask for bigger advances.",
				"Assemble a single or order a pressing.", "Ask the foreman for a repeat-customer rate on a repress."),
			PlayerDesk.BloodGroovesId => (art + "bingrooves.png", "“Give them a refrain they can cry to.”",
				"Successful personal pitches earn stronger support for dramatic Teen Pop ballads.",
				"Those ballads are more likely to lose regional rotation once sales fade.",
				"Commission a qualifying ballad or pitch one to a DJ.", "Make the case for the last chorus when a DJ pushes back."),
			PlayerDesk.PaintedMicrophonesId => (art + "spmics.png", "“Start with a song worth handing to a singer.”",
				"Staff writers charge less for assignments and retainers.", "Acts that write their own material ask for more up front.",
				"Commission a song or hire a professional writer.", "Ask a supplier for a lower first-refusal retainer."),
			PlayerDesk.TwoStepsId => (art + "twosteps.png", "“See whether they know the steps by the second chorus.”",
				"Stronger personal pitches and dance hops for dance numbers by less established acts.",
				"Awareness of those records fades faster.", "Pitch a novelty or dance single with strong danceability or book a hop for it.",
				"Ask a DJ to try the record once on the dance show."),
			PlayerDesk.InkOutlastsId => (art + "inkflesh.png", "“Keep a copy of the paper. Somebody will sing that song again.”",
				"Outside labels offer larger advances when you place songs.", "Established acts ask for more up front at the signing table.",
				"Negotiate publishing or pitch a catalogue song.", "Cite catalogue receipts and re-table the publishing terms."),
			_ => (art + "thistime.png", "“Get the next side out while they remember the last.”",
				"A shorter minimum first pressing queue.", "Less precise playback reads on those masters.",
				"Book a budget studio or order a minimum first pressing.", "Ask the plant for a day off the queue.")
		};
	}
}
