using System;
using System.Linq;
using Godot;

public partial class UIManager {
	private Control convictionDrawerPanel;
	private Button convictionPull;
	private Polygon2D convictionCorner;
	private Node3D convictionDrawerModel, convictionPullMarker;
	private Vector3 convictionClosedPosition, convictionOpenPosition;
	private PanelContainer convictionTray;
	private HBoxContainer convictionBay;
	private VBoxContainer convictionDetail;
	private Tween convictionTween;

	private void BuildConvictionDrawer() {
		var model = officeViewport?.GetNodeOrNull<Node3D>("ConvictionDrawerModel");
		convictionDrawerModel = model?.FindChild("ConvictionDrawer", true, false) as Node3D;
		convictionPullMarker = model?.FindChild("DrawerPull", true, false) as Node3D;
		// The seated office camera looks over the desktop. Fit the drawer under the visible credenza lip.
		if (model?.FindChild("ConvictionDrawerDeskFitting", true, false) is Node3D fitting) fitting.Hide();
		if (convictionDrawerModel != null) {
			convictionDrawerModel.Scale *= .48f;
			convictionDrawerModel.GlobalPosition = new Vector3(-.641f, .815f, -1.97f);
			convictionClosedPosition = convictionDrawerModel.GlobalPosition;
			convictionOpenPosition = convictionClosedPosition + new Vector3(0, 0, .26f);
		}
		convictionPull = AddRoomHotspot("ConvictionPull", "CONVICTION DRAWER", new Rect2(850, 456, 84, 46), OpenConvictionDrawer);
		convictionCorner = new Polygon2D {
			Color = new Color("f0d99f"), Position = new Vector2(82, 8),
			Polygon = new[] { new Vector2(0, 7), new Vector2(17, 0), new Vector2(21, 18) }
		};
		convictionPull.AddChild(convictionCorner);
		convictionPull.AddThemeStyleboxOverride("focus", HotspotRim());
		if (officeBackdrop != null) officeBackdrop.Resized += () => UpdateConvictionPull(PlayerDesk.Instance);

		convictionDrawerPanel = new Control { Name = "ConvictionDrawerOverlay", Visible = false, ZIndex = 40, Theme = PaperTheme.Build() };
		AddChild(convictionDrawerPanel);
		convictionDrawerPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		var dim = new ColorRect { Color = new Color(.07f, .045f, .025f, .66f) };
		convictionDrawerPanel.AddChild(dim);
		dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		dim.GuiInput += input => {
			if (!PaperModal.IsOpen && input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
				CloseConvictionDrawer();
		};
		convictionTray = new PanelContainer();
		convictionDrawerPanel.AddChild(convictionTray);
		convictionTray.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		convictionTray.OffsetLeft = 180;
		convictionTray.OffsetRight = -180;
		convictionTray.OffsetTop = 230;
		convictionTray.OffsetBottom = -66;
		convictionTray.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("755037"), 22, 16, 10, new Color("ad7944")));
		var tray = new VBoxContainer();
		tray.AddThemeConstantOverride("separation", 14);
		convictionTray.AddChild(tray);
		var header = new HBoxContainer();
		tray.AddChild(header);
		var title = DrawerLabel("CONVICTIONS", 25, new Color("f4e2bb"));
		title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		header.AddChild(title);
		var close = new Button { Text = "CLOSE DRAWER", MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		close.Pressed += CloseConvictionDrawer;
		header.AddChild(close);
		var interior = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		interior.AddThemeConstantOverride("separation", 18);
		tray.AddChild(interior);
		convictionBay = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
		convictionBay.AddThemeConstantOverride("separation", 14);
		interior.AddChild(convictionBay);
		var detail = new PanelContainer { CustomMinimumSize = new Vector2(365, 0) };
		detail.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("ebd9ae"), 16, 14, 5, new Color("51301c")));
		interior.AddChild(detail);
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		detail.AddChild(scroll);
		convictionDetail = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		convictionDetail.AddThemeConstantOverride("separation", 10);
		scroll.AddChild(convictionDetail);
	}

	private void UpdateConvictionPull(PlayerDesk desk) {
		if (convictionPull == null) return;
		convictionPull.Visible &= desk?.AtHome == true;
		convictionCorner.Visible = desk?.HasConvictionNews == true;
		if (officePhoneCamera == null || convictionPullMarker == null || officeBackdrop == null || !convictionPull.Visible) return;
		var point = officePhoneCamera.UnprojectPosition(convictionPullMarker.GlobalPosition);
		var origin = officeBackdrop.Position + point * officeBackdrop.Size / (Vector2)officeViewport.Size;
		convictionPull.Position = origin - convictionPull.Size / 2;
	}

	private void OpenConvictionDrawer() {
		var desk = PlayerDesk.Instance;
		if (desk?.HasLabel != true) return;
		desk.ReadConvictionDrawer();
		convictionDrawerPanel.Show();
		float inset = desk.ConvictionSlotCount switch { 2 => 328f, 3 => 246f, _ => 180f };
		convictionTray.OffsetLeft = inset;
		convictionTray.OffsetRight = -inset;
		DrawConvictionBay();
		float rest = 230;
		convictionTray.OffsetTop = rest + 144;
		convictionTray.OffsetBottom = 78;
		convictionTween?.Kill();
		convictionTween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		convictionTween.TweenProperty(convictionTray, "offset_top", rest, .26);
		convictionTween.TweenProperty(convictionTray, "offset_bottom", -66f, .26);
		if (convictionDrawerModel != null) {
			officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
			convictionTween.TweenProperty(convictionDrawerModel, "global_position", convictionOpenPosition, .26);
		}
		FocusDrawerSlot(0);
		UpdateMainHud();
	}

	private void CloseConvictionDrawer() {
		convictionDrawerPanel.Hide();
		convictionTween?.Kill();
		if (convictionDrawerModel != null) {
			convictionDrawerModel.GlobalPosition = convictionClosedPosition;
			officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		}
		UpdateMainHud();
		convictionPull.GrabFocus();
	}

	private static readonly PackedScene ConvictionCardScene = GD.Load<PackedScene>("res://UI/ConvictionIndexCard.tscn");

	private void DrawConvictionBay(int selected = -1) {
		var desk = PlayerDesk.Instance;
		ClearDrawer(convictionBay);
		var occupants = desk.OccupiedConvictions.ToDictionary(c => c.Slot);
		bool waiting = desk.ConvictionOffers.Any();
		for (int i = 0; i < desk.ConvictionSlotCount; i++) {
			int slot = i;
			occupants.TryGetValue(slot, out var card);
			var stack = new MarginContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
			if (desk.ConvictionSlotCount >= 4) stack.AddThemeConstantOverride("margin_top", Math.Abs(slot - 2) * 16);
			convictionBay.AddChild(stack);
			var face = ConvictionCardScene.Instantiate<ConvictionIndexCard>();
			stack.AddChild(face);
			bool wide = desk.ConvictionSlotCount <= 3;
			if (wide) face.CustomMinimumSize = new Vector2(266, 438);
			if (desk.ConvictionSlotCount >= 4) {
				face.RotationDegrees = (slot - (desk.ConvictionSlotCount - 1) / 2f) * 1.2f;
				face.Resized += () => face.PivotOffset = face.Size / 2;
			}
			var writing = CardWriting(card?.Offer.Id);
			face.SetCard(card, card == null ? "" : CardStatus(desk, card), writing.Art, writing.Gain, writing.Cost, waiting, wide);
			face.Pressed += () => ShowDrawerSlot(slot);
		}
		ShowDrawerSlot(selected, focus: false);
		if (selected >= 0) FocusDrawerSlot(selected);
	}

	private void FocusDrawerSlot(int slot) {
		if (slot >= 0 && slot < convictionBay.GetChildCount())
			convictionBay.GetChild<MarginContainer>(slot).GetChild<Button>(0).GrabFocus();
	}

	private void ShowDrawerSlot(int slot, bool focus = true) {
		var desk = PlayerDesk.Instance;
		ClearDrawer(convictionDetail);
		convictionDetail.GetParent<ScrollContainer>().ScrollVertical = 0;
		convictionDetail.AddChild(DrawerLabel(desk.Label.labelName, 23));
		var card = desk.OccupiedConvictions.FirstOrDefault(c => c.Slot == slot);
		void Text(string text, int size = 17) => convictionDetail.AddChild(DrawerLabel(text, size));
		void ActionButton(string text, Action action) {
			var button = new Button { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
			button.Pressed += action;
			convictionDetail.AddChild(button);
		}
		if (card == null) {
			var offers = desk.ConvictionOffers.ToArray();
			if (slot < 0) Text("Select a slot to inspect a card or pick an earned offer.");
			else if (offers.Length == 0) Text("Offers come from the records you work and the decisions you make.");
			else foreach (var offer in offers) {
				Text(offer.Title, 20);
				Text($"The {offer.Sponsor} · {offer.OfferedOn.ToHeadlineString()}");
				Text(offer.Evidence ?? offer.SourceRecordTitle);
				ActionButton("MULL OVER " + offer.Title, () => { if (desk.TryMullConviction(offer.Id, slot)) DrawConvictionBay(slot); });
			}
			if (slot < 0 && offers.Length > 0 && desk.OccupiedConvictions.Count() == desk.ConvictionSlotCount) {
				Text("Waiting for a free slot");
				foreach (var offer in offers) Text(offer.Title);
			}
		} else {
			var info = CardWriting(card.Offer.Id);
			Text(card.Offer.Title, 23);
			Text(info.Quote);
			Text(card.Offer.Evidence ?? $"Earned through {card.Offer.SourceRecordTitle}.");
			Text(CardStatus(desk, card));
			if (card.IsHeld) Text($"Held since {card.HeldOn.Value.ToHeadlineString()}.");
			Text("Gain · " + info.Gain);
			Text("Cost · " + info.Cost);
			if (card.IsClearing) Text($"The slot frees after {PlayerDesk.ConvictionClearingTarget} points and at least three days.");
			if (card.IsMulling) {
				Text($"The {card.Offer.Sponsor} is preoccupied. {info.Legwork}");
				if (desk.ConvictionPoints(card) == PlayerDesk.ConvictionMullingTarget)
					Text($"Can become held on {card.EarliestHeldOn.Value.ToHeadlineString()}.");
				ActionButton("PULL FROM DRAWER", () => { if (desk.TryPullMullingConviction(card.Offer.Id)) DrawConvictionBay(slot); });
			}
			if (card.IsHeld) {
				Text(card.Verdict == ConvictionVerdict.Contradicted ? "Counter withdrawn. The cost is stronger." :
					(card.Verdict == ConvictionVerdict.Vindicated ? "Grounded counter · " : "Bluff · ") + info.Counter);
				if (card.Verdict == ConvictionVerdict.Vindicated) Text("The gain is stronger.");
				ActionButton("RENOUNCE", () => {
					var confirm = PaperModal.Open(this, "RENOUNCE " + card.Offer.Title.ToUpperInvariant());
					confirm.Body.AddChild(DrawerLabel("Effects end now. Clearing takes at least three days and leaves a scar. The card can be earned again after a year.", 19));
					confirm.AddButton("KEEP CARD", null);
					confirm.AddButton("RENOUNCE", () => { if (desk.TryRenounceConviction(card.Offer.Id)) DrawConvictionBay(slot); }, PaperModal.ButtonKind.Danger);
				});
			}
			foreach (var verdict in card.Verdicts.AsEnumerable().Reverse())
				Text($"{verdict.Year} Q{verdict.Quarter} · {verdict.Verdict}\n{verdict.Evidence}");
		}
		if (desk.ConvictionScars.Count > 0)
			ActionButton($"RENOUNCED CARDS · {desk.ConvictionScars.Count}", () => ShowConvictionScars(slot));
		if (focus) FocusDrawerSlot(slot);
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

	private static string CardStatus(PlayerDesk desk, ConvictionCardSaveData card) =>
		card.IsClearing ? $"CLEARING · {desk.ConvictionPoints(card)} / {PlayerDesk.ConvictionClearingTarget} points" :
		card.IsMulling ? $"MULLING · {desk.ConvictionPoints(card)} / {PlayerDesk.ConvictionMullingTarget} points" :
		card.Verdict.ToString().ToUpperInvariant();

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
			_ => (art + "thistime.png", "“Get the next side out while they remember the last.”",
				"A shorter minimum first pressing queue.", "Less precise playback reads on those masters.",
				"Book a budget studio or order a minimum first pressing.", "Ask the plant for a day off the queue.")
		};
	}
}
