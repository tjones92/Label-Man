using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// A newly earned conviction lands face down on the desk. The player turns it over by matchlight, then carries it to the
// drawer and drags it into a slot. Loose cards wait at the drawer's side until there is room for them.
public partial class UIManager {
	private Node3D deskCardSpot;
	private ConvictionIndexCard deskCard;
	private string deskCardId;
	private Tween deskCardTween;
	private Control convictionReveal;
	private Tween revealTween;
	private Control looseTray;
	private readonly List<Control> looseCards = new();
	private int looseFront;
	private Control carried;
	private Vector2 carryGrip, carryHome;
	private bool placingCard;

	private static readonly Color RevealCream = new("f3e3bd");

	private static Color VoiceInk(ExecutiveVoice voice) => voice switch {
		ExecutiveVoice.Ear => new Color("e8a0b8"), ExecutiveVoice.Street => new Color("9bcea6"),
		ExecutiveVoice.Suit => new Color("e5bea0"), _ => new Color("a8bcd9")
	};

	/// <summary>What happened, without the "The Fixer offers …" the ledger line opens with.</summary>
	private static string ConvictionReason(ConvictionOffer offer) {
		string evidence = offer.Evidence;
		if (string.IsNullOrEmpty(evidence)) return $"Earned through {offer.SourceRecordTitle}.";
		string lead = offer.Title + ". ";
		int at = evidence.IndexOf(lead, StringComparison.Ordinal);
		return at is >= 0 and < 48 ? evidence[(at + lead.Length)..] : evidence;
	}

	private Vector2 OnScreen(Vector3 room) => officeBackdrop.Position +
		officePhoneCamera.UnprojectPosition(room) * officeBackdrop.Size / (Vector2)officeViewport.Size;

	// ---- on the desk ------------------------------------------------------------------------------

	private static readonly Vector2 DeskCardSize = new(.108f, .108f * 4 / 3);

	private void UpdateDeskCard(PlayerDesk desk, bool covered) {
		if (convictionPull == null) return;
		var offer = desk?.HasLabel == true ? desk.ConvictionToReveal : null;
		if (deskCard != null && offer?.Id != deskCardId) ClearDeskCard();
		if (offer == null || covered || !desk.AtHome || !CanUseOfficeNavigation()) {
			if (deskCard != null) deskCard.Visible = false;
			return;
		}
		if (deskCard != null) {
			deskCard.Visible = true;
			// The label may have moved into the storefront since it landed.
			if (deskCardTween?.IsRunning() != true && !deskCardSpot.Position.IsEqualApprox(DeskCardRest())) {
				deskCardSpot.Position = DeskCardRest();
				LayoutDeskCard();
				RefreshConvictionTray();
			}
			return;
		}

		deskCardId = offer.Id;
		deskCardSpot = new Node3D { Name = "ConvictionDeskCardSpot" };
		officeViewport.AddChild(deskCardSpot);
		deskCard = ConvictionCardScene.Instantiate<ConvictionIndexCard>();
		deskCard.Name = "ConvictionDeskCard";
		deskCard.ZIndex = 12;
		AddChild(deskCard);
		if (deskPanel != null) MoveChild(deskCard, deskPanel.GetIndex());
		deskCard.SetBack();
		deskCard.PlaceInTray(deskCardSpot, new Vector3(0, .0015f, 0), DeskCardSize, RefreshConvictionTray);
		deskCard.Pressed += RevealConviction;
		ShowAnnouncement("SOMETHING HAS BEEN ON YOUR MIND  —  There’s a card on your desk.");

		// It slides in from the player's side and spins to a stop on the blotter.
		Vector3 rest = DeskCardRest(), from = rest + new Vector3(.10f, .10f, .34f);
		void Pose(float w) {
			deskCardSpot.Position = from.Lerp(rest, w);
			deskCardSpot.Rotation = new Vector3(0, Mathf.Lerp(1.5f, .19f, w), 0);
			RefreshConvictionTray();
		}
		Pose(0);
		deskCardTween = CreateTween();
		deskCardTween.TweenInterval(.25);
		deskCardTween.TweenCallback(Callable.From(() => { OfficeFoley.Play(this, "card", -5f); }));
		deskCardTween.TweenMethod(Callable.From<float>(Pose), 0f, 1f, .55).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
		deskCardTween.Finished += LayoutDeskCard;
		LayoutDeskCard(rest, .19f);
	}

	private Vector3 DeskCardRest() => showingStorefront ? new(.13f, .848f, -.83f) : new(-.012f, .848f, -.80f);

	private void LayoutDeskCard() { if (deskCard != null) LayoutDeskCard(deskCardSpot.Position, deskCardSpot.Rotation.Y); }

	private void LayoutDeskCard(Vector3 at, float turn) {
		var pose = new Transform3D(new Basis(Vector3.Up, turn), at);
		float x = DeskCardSize.X / 2, z = DeskCardSize.Y / 2;
		deskCard.SetHitArea(new[] { new Vector3(-x, 0, -z), new(x, 0, -z), new(x, 0, z), new(-x, 0, z) }
			.Select(corner => OnScreen(pose * corner)).ToArray());
	}

	private void ClearDeskCard() {
		deskCardTween?.Kill();
		deskCardTween = null;
		if (deskCard != null) { RemoveChild(deskCard); deskCard.QueueFree(); }
		deskCardSpot?.QueueFree();
		deskCard = null;
		deskCardSpot = null;
		deskCardId = null;
		RefreshConvictionTray();
	}

	// ---- turning it over --------------------------------------------------------------------------

	private void RevealConviction() {
		var desk = PlayerDesk.Instance;
		if (convictionReveal != null || ConvictionDrawerActive || PaperModal.IsOpen || desk?.ConvictionToReveal is not { } offer) return;
		var writing = CardWriting(offer.Id);
		Rect2 lying = deskCard != null ? new Rect2(deskCard.Position, deskCard.Size) : new Rect2(new Vector2(Size.X / 2 - 70, Size.Y - 60), new Vector2(140, 160));

		var layer = new Control { Name = "ConvictionReveal", ZIndex = 45, Theme = PaperTheme.Build(), MouseFilter = MouseFilterEnum.Stop };
		convictionReveal = layer;
		AddChild(layer);
		layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		var dim = new ColorRect { Color = new Color("0d0805"), MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
		layer.AddChild(dim);
		dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		float width = Mathf.Min(560, Size.Y * .52f), height = width * ConvictionCardFace.Ratio;
		Vector2 centre = new(Size.X * .345f, Size.Y * .5f);
		var glow = new TextureRect {
			Texture = new GradientTexture2D {
				Gradient = new Gradient { Offsets = new[] { 0f, .45f, 1f }, Colors = new[] { new Color(1f, .74f, .36f, .85f), new Color(.93f, .47f, .16f, .32f), new Color(.6f, .2f, .05f, 0f) } },
				Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1f, .5f), Width = 256, Height = 256
			},
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0),
			Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
			Size = Vector2.One * height * 2.1f, Position = centre - Vector2.One * height * 1.05f, PivotOffset = Vector2.One * height * 1.05f
		};
		layer.AddChild(glow);

		var card = new Control { Name = "RevealCard", Size = new Vector2(width, height), PivotOffset = new Vector2(width, height) / 2, MouseFilter = MouseFilterEnum.Ignore };
		layer.AddChild(card);
		Control back = ConvictionCardFace.Back(width), front = ConvictionCardFace.Front(width, writing.Art, writing.Gain, writing.Cost);
		card.AddChild(front);
		card.AddChild(back);
		front.Hide();
		card.Position = lying.GetCenter() - card.Size / 2;
		card.Scale = Vector2.One * lying.Size.X / width;
		card.Rotation = -.12f;

		var words = new VBoxContainer { Name = "RevealWords", Alignment = BoxContainer.AlignmentMode.Center, Modulate = new Color(1, 1, 1, 0) };
		words.AddThemeConstantOverride("separation", 18);
		layer.AddChild(words);
		words.Position = new Vector2(centre.X + width / 2 + 90, Size.Y * .5f - height / 2);
		words.Size = new Vector2(Mathf.Min(620, Size.X - words.Position.X - 70), height);
		void Words(string line, Font font, int size, Color ink) {
			var label = DrawerLabel(line, size, ink);
			label.AddThemeFontOverride("font", font);
			words.AddChild(label);
		}
		Words($"The {offer.Sponsor}", PaperTheme.Lettering(LetteringStyle.Script), 46, VoiceInk(offer.Sponsor));
		Words(writing.Quote, PaperTheme.SerifItalic, 38, RevealCream);
		Words(ConvictionReason(offer), PaperTheme.Typed, 22, new Color("d3c19a"));
		bool room = desk.OccupiedConvictions.Count() < desk.ConvictionSlotCount;
		if (!room) Words("Your drawer is full. The card will keep until you clear a slot.", PaperTheme.Typed, 18, new Color("d3c19a"));
		var buttons = new HBoxContainer();
		buttons.AddThemeConstantOverride("separation", 14);
		words.AddChild(buttons);
		var take = new Button { Text = "TAKE IT TO THE DRAWER", ThemeTypeVariation = PaperTheme.Primary, Disabled = true };
		var leave = new Button { Text = "LEAVE IT FOR NOW", Disabled = true };
		take.Pressed += () => CloseConvictionReveal(toDrawer: true);
		leave.Pressed += () => CloseConvictionReveal(toDrawer: false);
		foreach (var button in new[] { take, leave }) {
			button.AddThemeFontSizeOverride("font_size", 20);
			button.CustomMinimumSize = new Vector2(0, 48);
		}
		buttons.AddChild(take);
		buttons.AddChild(leave);

		// A click hurries the card along; it never answers for the player.
		layer.GuiInput += input => {
			if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && revealTween?.IsRunning() == true) revealTween.CustomStep(10);
		};

		announcement.Hide();
		desk.RevealConviction(offer.Id);
		ClearDeskCard();
		OfficeFoley.Play(this, "card", -7f);
		revealTween = CreateTween();
		revealTween.TweenProperty(dim, "modulate:a", .84f, .5);
		revealTween.Parallel().TweenProperty(card, "position", centre - card.Size / 2, .6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		revealTween.Parallel().TweenProperty(card, "scale", Vector2.One, .6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		revealTween.Parallel().TweenProperty(card, "rotation", 0f, .6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		revealTween.TweenInterval(.3);
		revealTween.TweenCallback(Callable.From(() => { OfficeFoley.Play(this, "match", -6f); }));
		revealTween.TweenProperty(glow, "modulate:a", 1f, .16);
		revealTween.TweenProperty(card, "scale:x", 0f, .15).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
		revealTween.TweenCallback(Callable.From(() => { back.Hide(); front.Show(); }));
		revealTween.TweenProperty(card, "scale:x", 1f, .32).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		revealTween.TweenProperty(glow, "modulate:a", .5f, .5);
		revealTween.Parallel().TweenProperty(words, "modulate:a", 1f, .45);
		revealTween.TweenCallback(Callable.From(() => {
			take.Disabled = leave.Disabled = false;
			take.GrabFocus();
			// The flame never holds quite still.
			var flicker = layer.CreateTween().SetLoops();
			foreach (float level in new[] { .62f, .47f, .57f, .43f, .53f }) flicker.TweenProperty(glow, "modulate:a", level, .19);
		}));
		UpdateMainHud();
	}

	private void CloseConvictionReveal(bool toDrawer) {
		if (convictionReveal == null) return;
		var layer = convictionReveal;
		convictionReveal = null;
		revealTween?.Kill();
		revealTween = null;
		layer.MouseFilter = MouseFilterEnum.Ignore;
		layer.FindChild("RevealWords", true, false)?.QueueFree();
		// The card goes down to the drawer either way: into the hand if the player follows it, or put by for later.
		var card = layer.GetNode<Control>("RevealCard");
		var away = layer.CreateTween().SetParallel(true);
		away.TweenProperty(layer, "modulate:a", 0f, .34).SetEase(Tween.EaseType.In);
		away.TweenProperty(card, "scale", Vector2.One * .2f, .34).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
		away.TweenProperty(card, "position", convictionPull.Position + convictionPull.Size / 2 - card.Size / 2, .34).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
		away.Finished += layer.QueueFree;
		if (toDrawer) OpenConvictionDrawer(); else UpdateMainHud();
	}

	private void DropConvictionReveal() {
		revealTween?.Kill();
		revealTween = null;
		convictionReveal?.QueueFree();
		convictionReveal = null;
	}

	// ---- loose cards beside the slots -------------------------------------------------------------

	private const float LooseWidth = 292;

	private void DrawLooseCards(string front = null) {
		carried = null;
		placingCard = false;
		looseCards.Clear();
		ClearDrawer(looseTray);
		var offers = PlayerDesk.Instance.LooseConvictions.ToArray();
		if (offers.Length == 0) return;
		looseFront = Math.Max(0, Array.FindIndex(offers, offer => offer.Id == front));
		float height = LooseWidth * ConvictionCardFace.Ratio;
		// Every waiting card shows the top of its painting above the one in front.
		int behind = Math.Min(offers.Length - 1, 3);
		Vector2 home = new(looseTray.Size.X - LooseWidth - 44, 62 + behind * 58);
		for (int depth = behind; depth >= 0; depth--) {
			var offer = offers[(looseFront + depth) % offers.Length];
			var writing = CardWriting(offer.Id);
			var card = new Control {
				Name = "LooseConviction" + depth, Size = new Vector2(LooseWidth, height), PivotOffset = new Vector2(LooseWidth, height) / 2,
				Position = home + new Vector2(depth % 2 == 0 ? 0 : -12, -depth * 58), Rotation = depth == 0 ? .025f : depth % 2 == 0 ? .05f : -.04f,
				MouseDefaultCursorShape = depth == 0 ? CursorShape.Drag : CursorShape.PointingHand, TooltipText = depth == 0 ? "" : offer.Title
			};
			card.SetMeta("conviction", offer.Id);
			card.AddChild(new Panel { MouseFilter = MouseFilterEnum.Ignore, Size = card.Size, Modulate = new Color(1, 1, 1, .9f) }.Shadowed());
			card.AddChild(ConvictionCardFace.Front(LooseWidth, writing.Art, writing.Gain, writing.Cost));
			looseTray.AddChild(card);
			looseCards.Add(card);
			if (depth > 0) card.GuiInput += input => {
				if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) { OfficeFoley.Play(this, "card", -9f); DrawLooseCards(offer.Id); }
			};
			else card.GuiInput += input => CarryLooseCard(card, input);
		}
		var slip = new PanelContainer { Name = "LooseSlip", MouseFilter = MouseFilterEnum.Ignore };
		slip.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("ebd9ae"), 14, 10, 4, new Color("51301c")));
		looseTray.AddChild(slip);
		slip.Position = new Vector2(home.X - 14, home.Y + height + 22);
		slip.Size = new Vector2(LooseWidth + 28, 0);
		var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		lines.AddThemeConstantOverride("separation", 6);
		slip.AddChild(lines);
		var reason = DrawerLabel(ConvictionReason(offers[looseFront]), 16);
		reason.AddThemeFontOverride("font", PaperTheme.Typed);
		lines.AddChild(reason);
		bool room = PlayerDesk.Instance.OccupiedConvictions.Count() < PlayerDesk.Instance.ConvictionSlotCount;
		var ask = DrawerLabel(room ? "Drag the card into a slot." : "Every slot is taken. Clear one to make room.", 17, PaperTheme.Oxblood);
		ask.AddThemeFontOverride("font", PaperTheme.Elite);
		lines.AddChild(ask);
		looseTray.MoveChild(slip, 0);
	}

	private ConvictionIndexCard EmptySlotUnder(Vector2 point, Control card) {
		var taken = PlayerDesk.Instance.OccupiedConvictions.Select(c => c.Slot).ToHashSet();
		Vector2 middle = card.Position + card.Size / 2;
		return convictionBay.GetChildren().OfType<ConvictionIndexCard>()
			.FirstOrDefault(slot => !taken.Contains(slot.GetIndex()) && (slot.Covers(point) || slot.Covers(middle)));
	}

	private void InviteSlot(ConvictionIndexCard invited) {
		foreach (var slot in convictionBay.GetChildren().OfType<ConvictionIndexCard>()) slot.SetInvited(slot == invited);
	}

	private void CarryLooseCard(Control card, InputEvent input) {
		if (placingCard) return;
		if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button) {
			Vector2 hand = card.GetTransform() * button.Position;
			if (button.Pressed) {
				carried = card;
				carryHome = card.Position;
				carryGrip = hand - card.Position;
				card.MoveToFront();
				CreateTween().TweenProperty(card, "scale", Vector2.One * 1.05f, .1);
				OfficeFoley.Play(this, "card", -12f);
			} else if (carried == card) {
				carried = null;
				var slot = EmptySlotUnder(hand, card);
				InviteSlot(null);
				if (slot != null) { PlaceLooseCard(slot.GetIndex()); return; }
				var back = CreateTween().SetParallel(true);
				back.TweenProperty(card, "position", carryHome, .28).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
				back.TweenProperty(card, "rotation", .025f, .28);
				back.TweenProperty(card, "scale", Vector2.One, .28);
			}
			card.AcceptEvent();
		} else if (input is InputEventMouseMotion motion && carried == card) {
			Vector2 hand = card.GetTransform() * motion.Position;
			card.Position = hand - carryGrip;
			// Paper trails the hand a little.
			float lean = Mathf.Clamp((card.GetTransform().BasisXform(motion.Relative)).X * .012f, -.16f, .16f);
			card.Rotation = Mathf.Lerp(card.Rotation, lean, .3f);
			InviteSlot(EmptySlotUnder(hand, card));
			card.AcceptEvent();
		}
	}

	/// <summary>Sets the front loose card into an empty slot: a drop, or a press on the slot itself.</summary>
	private void PlaceLooseCard(int slot) {
		if (placingCard || looseCards.Count == 0) return;
		var card = looseCards[^1];
		string id = (string)card.GetMeta("conviction");
		var target = convictionBay.GetChild<ConvictionIndexCard>(slot);
		placingCard = true;
		card.MoveToFront();
		var drop = CreateTween().SetParallel(true);
		drop.TweenProperty(card, "position", target.Position + target.Size / 2 - card.Size / 2, .2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		drop.TweenProperty(card, "scale", Vector2.One * target.Size.Y / card.Size.Y, .2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		drop.TweenProperty(card, "rotation", 0f, .2);
		drop.Finished += () => {
			placingCard = false;
			if (!convictionDrawerOpen) return;
			card.Reparent(convictionDrawerPanel);
			card.MouseFilter = MouseFilterEnum.Ignore;
			Linger(card);
			OfficeFoley.Play(this, "card", -3f);
			DrawConvictionBay(PlayerDesk.Instance.TryMullConviction(id, slot) ? slot : -1);
		};
	}
}

internal static class ConvictionCardShadow {
	internal static Panel Shadowed(this Panel panel) {
		var shadow = new StyleBoxFlat { BgColor = new Color("5b3417"), ShadowColor = new Color(0, 0, 0, .45f), ShadowSize = 14, ShadowOffset = new Vector2(5, 9) };
		shadow.SetCornerRadiusAll(14);
		panel.AddThemeStyleboxOverride("panel", shadow);
		// Inset so the brown stock never shows past the card's worn edge.
		panel.Position = new Vector2(5, 5);
		panel.Size -= new Vector2(10, 10);
		return panel;
	}
}
