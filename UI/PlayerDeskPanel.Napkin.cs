using System;
using Godot;

/// <summary>What you do after a set is written on the bar's cocktail napkin, in your own pen.</summary>
public partial class PlayerDeskPanel {
	private static readonly Color NapkinPen = new("23405e");

	/// <summary>A napkin on the table with the room's name printed in the corner. Returns the column to write in.</summary>
	private static VBoxContainer Napkin(Control table, string room) {
		var napkin = new PanelContainer { Name = "BarNapkin" };
		napkin.AddThemeStyleboxOverride("panel", new NapkinStyle { ContentMarginLeft = 24, ContentMarginRight = 22, ContentMarginTop = 17, ContentMarginBottom = 12 });
		table.AddChild(napkin);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 2);
		napkin.AddChild(column);
		var writing = new VBoxContainer();
		writing.AddThemeConstantOverride("separation", 5);
		column.AddChild(writing);
		var printed = GigLabel(room, PaperTheme.Lettering(LetteringStyle.Script), 18, new Color("9c3a2c", .8f));
		printed.HorizontalAlignment = HorizontalAlignment.Right;
		printed.AutowrapMode = TextServer.AutowrapMode.Off;
		column.AddChild(printed);
		return writing;
	}

	/// <summary>One line on the napkin. The button keeps its caption as its Text, which the first week's pointer, the number keys
	/// and a screen reader go by; what shows is <paramref name="written"/>, in ink.</summary>
	private static Button NapkinButton(string caption, string written = null, bool primary = false) {
		var button = new Button { Text = caption, ClipText = true, CustomMinimumSize = new Vector2(110, 36), SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseDefaultCursorShape = CursorShape.PointingHand };
		foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color", "font_disabled_color" })
			button.AddThemeColorOverride(key, Colors.Transparent);
		var ink = GigLabel(written ?? caption[..1] + caption[1..].ToLowerInvariant(), PaperTheme.Lettering(LetteringStyle.Script), 27, NapkinPen);
		ink.MouseFilter = MouseFilterEnum.Ignore;
		ink.AutowrapMode = TextServer.AutowrapMode.Off;
		ink.ClipText = true;
		ink.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		ink.VerticalAlignment = VerticalAlignment.Center;
		button.AddChild(ink);
		ink.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		ink.OffsetLeft = 4;
		// The stroke runs under the words, not the width of the napkin.
		float words = PaperTheme.Lettering(LetteringStyle.Script).GetStringSize(ink.Text, fontSize: 27).X + 12f;
		StyleBox Under(float alpha) => new NapkinStroke { Ink = new Color(NapkinPen, alpha), Reach = words };
		button.AddThemeStyleboxOverride("normal", primary ? Under(.55f) : new StyleBoxEmpty());
		foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) button.AddThemeStyleboxOverride(state, Under(1f));
		button.AddThemeStyleboxOverride("focus", new NapkinStroke { Ink = NapkinPen, Reach = words, Ring = true });
		button.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
		return button;
	}

	/// <summary>A line you could say out loud: plain words down the page, with no box round each one.</summary>
	private static Button SpokenLine(string words) {
		var button = GigButton(words);
		button.AddThemeFontOverride("font", PaperTheme.Serif);
		button.AddThemeFontSizeOverride("font_size", 20);
		StyleBoxFlat Wash(float alpha) => GigPanel(new Color(GigAmber, alpha), Colors.Transparent, 0, 5);
		button.AddThemeStyleboxOverride("normal", Wash(0f));
		button.AddThemeStyleboxOverride("disabled", Wash(0f));
		button.AddThemeStyleboxOverride("hover", Wash(.14f));
		button.AddThemeStyleboxOverride("pressed", Wash(.22f));
		return button;
	}
}

/// <summary>The pen stroke under a napkin line, or round it, as long as the words are.</summary>
public partial class NapkinStroke : StyleBox {
	public Color Ink;
	public float Reach;
	public bool Ring;
	public override void _Draw(Rid canvas, Rect2 rect) =>
		PenLineStyle.Make(Ink, Ring).Draw(canvas, new Rect2(rect.Position, new Vector2(Mathf.Min(Reach, rect.Size.X), rect.Size.Y)));
}

/// <summary>A paper cocktail napkin in a dim room: a scalloped edge, a stitched emboss, the fold, and the wet ring of a glass.</summary>
public partial class NapkinStyle : StyleBox {
	private static readonly Color Paper = new("e3d6bd");

	public override void _Draw(Rid canvas, Rect2 rect) {
		const float scallop = 6f;
		var body = rect.Grow(-scallop);
		void Edge(Vector2 shift, Color ink) {
			RenderingServer.CanvasItemAddRect(canvas, new Rect2(body.Position + shift, body.Size), ink);
			int across = Mathf.Max(2, Mathf.RoundToInt(body.Size.X / (scallop * 1.8f))), down = Mathf.Max(2, Mathf.RoundToInt(body.Size.Y / (scallop * 1.8f)));
			for (int i = 0; i <= across; i++) foreach (float y in new[] { body.Position.Y, body.End.Y })
				RenderingServer.CanvasItemAddCircle(canvas, new Vector2(body.Position.X + body.Size.X * i / across, y) + shift, scallop, ink, true);
			for (int i = 1; i < down; i++) foreach (float x in new[] { body.Position.X, body.End.X })
				RenderingServer.CanvasItemAddCircle(canvas, new Vector2(x, body.Position.Y + body.Size.Y * i / down) + shift, scallop, ink, true);
		}
		Edge(new Vector2(3, 6), new Color(0, 0, 0, 1));
		Edge(Vector2.Zero, Paper);
		RenderingServer.CanvasItemAddTextureRect(canvas, body, PaperTextures.Falloff.GetRid(), false, Colors.White);
		// Embossed stitches a little way in.
		var stitch = body.Grow(-5);
		for (float x = stitch.Position.X; x < stitch.End.X; x += 9) foreach (float y in new[] { stitch.Position.Y, stitch.End.Y }) {
			RenderingServer.CanvasItemAddLine(canvas, new Vector2(x, y), new Vector2(x + 5, y), new Color("b8a684", .8f), 1.5f);
			RenderingServer.CanvasItemAddLine(canvas, new Vector2(x, y + 1.5f), new Vector2(x + 5, y + 1.5f), new Color(1, 1, 1, .35f), 1.5f);
		}
		float fold = rect.GetCenter().X + 34f;
		RenderingServer.CanvasItemAddLine(canvas, new Vector2(fold, body.Position.Y), new Vector2(fold, body.End.Y), new Color("a8946e", .35f), 2f);
		RenderingServer.CanvasItemAddLine(canvas, new Vector2(fold + 2, body.Position.Y), new Vector2(fold + 2, body.End.Y), new Color(1, 1, 1, .25f), 1.5f);
		// Where somebody stood a glass. It only fits on a napkin with a bit of depth to it.
		if (body.Size.Y < 130f) return;
		float radius = Mathf.Min(52f, body.Size.Y * .4f);
		var glass = new Vector2(body.End.X - radius - 22f, body.Position.Y + radius + 12f);
		for (int layer = 0; layer < 2; layer++) {
			var ring = new Vector2[40];
			for (int i = 0; i < ring.Length; i++) {
				float turn = i / (ring.Length - 1f) * Mathf.Tau * (layer == 0 ? 1f : .62f);
				ring[i] = glass + Vector2.FromAngle(turn + 1.1f) * (radius - layer * 4f + Mathf.Sin(turn * 3f) * 1.2f);
			}
			RenderingServer.CanvasItemAddPolyline(canvas, ring, new[] { new Color("8a6a3c", layer == 0 ? .2f : .28f) }, layer == 0 ? 5f : 1.8f, true);
		}
	}
}
