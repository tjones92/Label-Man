using Godot;

/// <summary>One save on the shelf: a file box in the label's own colours, seen from the back. Date at the head, the name down the
/// spine, the crest at the foot. The one you've picked is pulled out a little.</summary>
public partial class FileSpine : Button {
	public const float Wide = 60, Tall = 270;
	private const float Pulled = 16;
	private static readonly string[] Months = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };
	private SaveGameService.SaveInfo save;
	private bool auto, picked;

	public FileSpine Set(SaveGameService.SaveInfo info) {
		save = info;
		auto = SaveGameService.IsAutosaveSlot(info.Slot);
		CustomMinimumSize = new Vector2(Wide, Tall);
		MouseDefaultCursorShape = CursorShape.PointingHand;
		TooltipText = AccessibilityName = $"{info.Slot}. {info.LabelName}, {info.InGameDate.ToHeadlineString()}";
		foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
		MouseEntered += QueueRedraw; MouseExited += QueueRedraw; FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
		return this;
	}

	public bool Picked { get => picked; set { picked = value; QueueRedraw(); } }

	public override void _Draw() {
		var pair = save.Brand.Pair;
		Color cloth = auto ? new Color("a39a83") : pair.Ground, print = auto ? new Color("2a2118") : pair.Mark;
		if (IsHovered() && !picked) cloth = cloth.Lightened(.1f);
		var box = new Rect2(1, picked ? 0 : Pulled, Size.X - 2, Size.Y - Pulled);
		if (picked) DrawRect(new Rect2(box.Position + new Vector2(4, 4), box.Size + new Vector2(0, Pulled - 4)), new Color(0, 0, 0, .4f));
		DrawRect(box, cloth);
		// The spine is rounded: dark at both edges, a worn light a third of the way over.
		for (int i = 0; i < 7; i++) {
			var shade = new Color(0, 0, 0, .34f - i * .046f);
			DrawRect(new Rect2(box.Position.X + i, box.Position.Y, 1, box.Size.Y), shade);
			DrawRect(new Rect2(box.End.X - 1 - i, box.Position.Y, 1, box.Size.Y), shade);
		}
		DrawRect(new Rect2(box.Position.X + 16, box.Position.Y, 6, box.Size.Y), new Color(1, 1, 1, .06f));
		foreach (float y in new[] { 38f, box.Size.Y - 48f }) DrawRect(new Rect2(box.Position.X, box.Position.Y + y, box.Size.X, 2), new Color(print, .6f));
		Across(Months[Mathf.Clamp(save.InGameDate.month - 1, 0, 11)], PaperTheme.SansBold, 13, box.Position.Y + 17, print);
		Across(save.InGameDate.year.ToString(), PaperTheme.SansBold, 13, box.Position.Y + 32, print);
		float top = box.Position.Y + 45, run = box.Size.Y - 98;
		// The save's own name is typed on a strip pasted down the spine, the label's name printed beside it.
		var strip = new Rect2(box.Position.X + 7, top, 20, run);
		DrawRect(strip, new Color("efe5c9"));
		Down(save.Slot, PaperTheme.Typed, 14, strip.GetCenter().X, top + 5, run - 10, new Color("2a2118"));
		Down(save.Brand.DisplayName(save.LabelName), PaperTheme.Lettering(save.Brand.Lettering), 17, box.Position.X + 41, top + 2, run - 4, print);
		LabelCrest.DrawCrest(this, new Rect2(box.GetCenter().X - 18, box.End.Y - 41, 36, 36), save.Brand, save.LabelName);
		if (HasFocus()) DrawRect(box.Grow(-2), new Color("f6ecd0"), false, 2);
	}

	private void Across(string text, Font font, int size, float baseline, Color ink) =>
		DrawString(font, new Vector2(1, baseline), text, HorizontalAlignment.Center, Size.X - 2, size, ink);

	/// <summary>Text set to read down the spine, made smaller if it won't go in, then cut in the middle: saves of one label mostly differ at the end.</summary>
	private void Down(string text, Font font, int size, float middle, float top, float room, Color ink) {
		float Long(string t) => font.GetStringSize(t, fontSize: size).X;
		while (size > 12 && Long(text) > room) size--;
		if (Long(text) > room) {
			string whole = text;
			for (int keep = whole.Length - 1; keep > 1 && Long(text) > room; keep--)
				text = whole[..((keep + 1) / 2)].TrimEnd() + "…" + whole[^(keep / 2)..].TrimStart();
		}
		DrawSetTransform(new Vector2(middle - (font.GetAscent(size) - font.GetDescent(size)) / 2f, top), Mathf.Pi / 2f, Vector2.One);
		// The thin faces have hairlines that vanish at this size.
		if (font == PaperTheme.Lettering(LetteringStyle.Didone)) DrawStringOutline(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, size, 1, ink);
		DrawString(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, size, ink);
		DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
	}
}

/// <summary>The front of a file box: the label's cloth, a darker spine, and the paper label pasted on it.</summary>
public partial class FileCoverStyle : StyleBox {
	private Color cloth;
	private readonly StyleBoxFlat box = new() { BorderColor = new Color("120d09"), ShadowColor = new Color(0, 0, 0, .45f), ShadowSize = 7, ShadowOffset = new Vector2(2, 4) };
	private PaperStyleBox label;

	public static FileCoverStyle Make(Color cloth) {
		var label = PaperStyleBox.Sheet(new Color("f3ebd3"), 0, 0, 0, new Color("a08a5c"));
		label.Burn = .4f; label.Falloff = .4f; label.ShadowAlpha = 0f;
		return new() { cloth = cloth, label = label, ContentMarginLeft = 66, ContentMarginRight = 40, ContentMarginTop = 32, ContentMarginBottom = 32 };
	}

	public override void _Draw(Rid canvas, Rect2 rect) {
		box.BgColor = cloth;
		box.SetBorderWidthAll(1); box.SetCornerRadiusAll(3);
		box.Draw(canvas, rect);
		RenderingServer.CanvasItemAddRect(canvas, new Rect2(rect.Position + Vector2.One, new Vector2(24, rect.Size.Y - 2)), new Color(0, 0, 0, .28f));
		RenderingServer.CanvasItemAddRect(canvas, new Rect2(rect.Position.X + 26, rect.Position.Y + 1, 2, rect.Size.Y - 2), new Color(1, 1, 1, .15f));
		label.Draw(canvas, new Rect2(rect.Position + new Vector2(44, 16), rect.Size - new Vector2(62, 32)));
	}
}
