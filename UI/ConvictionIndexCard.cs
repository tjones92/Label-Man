using Godot;

public partial class ConvictionIndexCard : Button {
	public override void _Ready() {
		MouseEntered += UpdateLift;
		MouseExited += UpdateLift;
		FocusEntered += UpdateLift;
		FocusExited += UpdateLift;
	}

	private void UpdateLift() {
		if (GetChildCount() > 0) GetChild<Control>(0).SetIndexed("position:y", IsHovered() || HasFocus() ? 6f : 14f);
	}

	internal void SetCard(ConvictionCardSaveData card, string status, string artPath, string gain, string cost, bool add, bool wide) {
		var paper = new Color(card == null ? "d2af82" : card.IsHeld ? "f0dfb9" : "dfcba2");
		var style = PaperStyleBox.Sheet(paper, 10, 10, 4, new Color("6a442e"));
		AddThemeStyleboxOverride("normal", style);
		AddThemeStyleboxOverride("hover", PaperStyleBox.Sheet(paper.Lightened(.10f), 10, 10, 4, new Color("a87937")));
		AddThemeStyleboxOverride("pressed", style);
		TooltipText = card?.Offer.Title ?? (add ? "Adopt an earned conviction" : "Earn convictions by running your label.");
		var stack = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(12, 14) };
		AddChild(stack);
		stack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		stack.OffsetLeft = 12;
		stack.OffsetRight = -12;
		stack.OffsetTop = 14;
		stack.OffsetBottom = -12;
		if (card == null) {
			stack.Alignment = BoxContainer.AlignmentMode.Center;
			stack.AddChild(UIManager.DrawerLabel(add ? "+ ADD CONVICTION" : "EMPTY SLOT", 19));
			if (!add) stack.AddChild(UIManager.DrawerLabel("Earned through play", 16));
			return;
		}
		stack.AddChild(UIManager.DrawerLabel(card.Offer.Title, 18));
		stack.AddChild(UIManager.DrawerLabel($"THE {card.Offer.Sponsor.ToString().ToUpperInvariant()}", 13));
		var illustration = GD.Load<Texture2D>(artPath);
		var figure = new AtlasTexture {
			Atlas = illustration,
			Region = new Rect2(illustration.GetWidth() * .035f, illustration.GetHeight() * .275f,
				illustration.GetWidth() * .93f, illustration.GetHeight() * .34f)
		};
		var art = new TextureRect {
			Texture = figure, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(0, wide ? 178 : 132),
			MouseFilter = MouseFilterEnum.Ignore, Modulate = card.IsHeld ? Colors.White : new Color("bba383")
		};
		stack.AddChild(art);
		stack.AddChild(UIManager.DrawerLabel(status, 15, new Color("803a25")));
		stack.AddChild(UIManager.DrawerLabel("GAIN  " + gain, 14));
		stack.AddChild(UIManager.DrawerLabel("COST  " + cost, 14));
	}
}
