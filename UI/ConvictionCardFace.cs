using System;
using Godot;

/// <summary>The printed conviction card, front and back, at any size: in the drawer tray, on the desk and in the hand.</summary>
internal static partial class ConvictionCardFace {
	internal const float Ratio = 1.35f;
	private const float DesignWidth = 240;

	// The paintings carry the brown table they were photographed on; cut the card's own rounded corners.
	private static readonly Shader Corners = new() {
		Code = """
			shader_type canvas_item;
			void fragment() {
				vec2 corner = max(abs(UV - vec2(0.5)) - vec2(0.468), vec2(0.0));
				COLOR.a *= 1.0 - smoothstep(0.021, 0.025, length(corner));
			}
			"""
	};

	internal static Control Front(float width, string artPath, string gain, string cost, Control footer = null, bool faded = false) {
		float k = width / DesignWidth;
		var face = Blank(width);
		var art = new TextureRect {
			Texture = GD.Load<Texture2D>(artPath), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
			TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
			Modulate = faded ? new Color("c9beb0") : Colors.White, Material = new ShaderMaterial { Shader = Corners }
		};
		face.AddChild(art);
		art.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		var text = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		text.AddThemeConstantOverride("separation", Mathf.RoundToInt(4 * k));
		face.AddChild(text);
		float left = 17 * k, wide = width - 2 * left;
		text.Position = new Vector2(left, width * Ratio * .63f + 6 * k);
		text.Size = new Vector2(wide, 0);
		string gains = "Gain: " + gain, costs = "Cost: " + cost;
		// Long effects step the type down until the card's blank half holds them.
		int size = Mathf.RoundToInt(14 * k), least = Mathf.RoundToInt(10.5f * k);
		float room = width * Ratio * (footer == null ? .31f : .235f);
		// The cost stops short of the record painted in the corner.
		float beside = wide * .8f;
		float Height(string line, float across) => PaperTheme.SansSemiBold.GetMultilineStringSize(line, HorizontalAlignment.Left, across, size).Y;
		while (size > least && Height(gains, wide) + Height(costs, beside) + 4 * k > room) size--;
		void Line(string line, Color ink, float across) {
			var label = UIManager.DrawerLabel(line, size, ink);
			label.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
			label.CustomMinimumSize = new Vector2(across, 0);
			label.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
			text.AddChild(label);
		}
		Line(gains, new Color("2b2115"), wide);
		Line(costs, new Color("7a2d1c"), beside);
		if (footer != null) text.AddChild(footer);
		return face;
	}

	internal static Control Back(float width) {
		var face = Blank(width);
		var back = new CardBack { MouseFilter = Control.MouseFilterEnum.Ignore };
		face.AddChild(back);
		back.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		return face;
	}

	private static Control Blank(float width) => new() {
		CustomMinimumSize = new Vector2(width, width * Ratio), Size = new Vector2(width, width * Ratio),
		MouseFilter = Control.MouseFilterEnum.Ignore
	};

	private partial class CardBack : Control {
		public override void _Draw() {
			float k = Size.X / DesignWidth;
			Color cream = new("ead2a0"), red = new("8c1f1a"), deep = new("6d1512");
			var stock = new StyleBoxFlat { BgColor = cream, AntiAliasing = true };
			stock.SetCornerRadiusAll(Mathf.RoundToInt(11 * k));
			DrawStyleBox(stock, new Rect2(Vector2.Zero, Size));
			var field = new Rect2(new Vector2(11, 11) * k, Size - new Vector2(22, 22) * k);
			DrawRect(field, red);
			// A lattice like the office rug, clipped to the field by drawing each diamond only where it fits.
			float step = field.Size.X / 8f, stepY = field.Size.Y / 11f;
			for (int row = 0; row < 11; row++)
				for (int column = 0; column < 8; column++) {
					Vector2 at = field.Position + new Vector2((column + .5f) * step, (row + .5f) * stepY);
					DrawColoredPolygon(new[] { at + new Vector2(0, -stepY * .42f), at + new Vector2(step * .42f, 0), at + new Vector2(0, stepY * .42f), at + new Vector2(-step * .42f, 0) }, deep);
				}
			DrawRect(new Rect2(field.Position + new Vector2(5, 5) * k, field.Size - new Vector2(10, 10) * k), cream, false, 1.6f * k, true);
			Vector2 middle = Size / 2;
			DrawCircle(middle, 62 * k, cream, true, -1, true);
			DrawCircle(middle, 57 * k, red, true, -1, true);
			// The drawer's own star, over its own lettering.
			for (int i = 0; i < 16; i++) {
				float angle = i * Mathf.Tau / 16, reach = (i % 4 == 0 ? 34 : i % 2 == 0 ? 22 : 14) * k;
				Vector2 star = middle + new Vector2(0, -13) * k, out_ = Vector2.FromAngle(angle), side = out_.Orthogonal() * 2.4f * k;
				DrawColoredPolygon(new[] { star + side, star + out_ * reach, star - side }, cream);
			}
			Font script = PaperTheme.Lettering(LetteringStyle.Script);
			int type = Mathf.RoundToInt(22 * k);
			float lettering = script.GetStringSize("Convictions", HorizontalAlignment.Left, -1, type).X;
			DrawString(script, middle + new Vector2(-lettering / 2, 38 * k), "Convictions", HorizontalAlignment.Left, -1, type, cream);
		}
	}
}

/// <summary>Progress kept the way a man at a desk keeps it: pencil strokes in fives, the ones still to come barely ruled.</summary>
internal partial class PencilTally : Control {
	private int done, target;
	private float scale;

	internal static PencilTally Of(int done, int target, float scale) => new() {
		done = done, target = target, scale = scale, MouseFilter = MouseFilterEnum.Ignore,
		CustomMinimumSize = new Vector2(0, 15 * scale)
	};

	public override void _Draw() {
		for (int i = 0; i < target; i++) {
			int group = i / 5, stroke = i % 5;
			// Uneven by hand, but the same every time it is drawn.
			float wobble = MathF.Sin(i * 12.9898f) * .9f;
			Vector2 at = new(group * 25 + stroke * 4.4f + 2, 1.5f);
			Vector2 from = stroke == 4 ? new Vector2(group * 25 - .5f, 11 + wobble) : at + new Vector2(wobble * .6f, 0);
			Vector2 to = stroke == 4 ? new Vector2(group * 25 + 17.5f, 3 - wobble) : at + new Vector2(-wobble * .5f, 12.5f);
			DrawLine(from * scale, to * scale, new Color("37322d", i < done ? .88f : .13f), (i < done ? 1.7f : 1.1f) * scale, true);
		}
	}
}
