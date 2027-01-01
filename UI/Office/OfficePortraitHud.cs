using Godot;

public partial class OfficePortraitHud : Control {
	private const string PortraitDirectory = "res://Art/Player Menu/Player 2D/";
	private const float DiscSize = 212f;
	private static readonly Vector2 Center = new(DiscSize / 2, DiscSize / 2);
	private static readonly Color Brass = new("c39855");
	private static readonly Color Cream = new("f3e6c8");
	private static readonly Color CashInk = new("183f30");
	private static readonly Color Amber = new("ffca66");
	private static readonly Color Red = new("d46553");
	private static readonly float FatigueStart = Mathf.DegToRad(16), FatigueEnd = Mathf.DegToRad(56);
	private const float FatigueRadius = 113f, FatigueWidth = 15f;
	private readonly TextureRect disc;
	private readonly PanelContainer cashPlate;
	private int? lastMinute;
	private Tween glint;
	private float glintAngle;
	public Button ClockButton { get; }
	private readonly FatigueMeter fatigueMeter;
	private readonly Label cash, rent, time;
	private readonly Texture2D freshPortrait = GD.Load<Texture2D>(PortraitDirectory + "Fresh Main Menu Portrait.png");
	private readonly Texture2D tiredPortrait = GD.Load<Texture2D>(PortraitDirectory + "Tired Main Menu Portrait.png");
	private readonly Texture2D wornPortrait = GD.Load<Texture2D>(PortraitDirectory + "Worn Main Menu Portrait.png");
	private float freshness;
	private Color conditionColor;

	public Button PortraitButton { get; }

	public OfficePortraitHud() {
		MouseFilter = MouseFilterEnum.Ignore;
		Size = new Vector2(364, 258);
		AddChild(new TextureRect {
			Position = new Vector2(-24, -24), Size = new Vector2(490, 362),
			MouseFilter = MouseFilterEnum.Ignore,
			Texture = new GradientTexture2D {
				Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.26f, .26f), FillTo = new Vector2(1, .26f),
				Gradient = new Gradient { Colors = new[] { new Color("160d08", .74f), new Color("160d08", 0) } }
			}
		});

		cashPlate = new PanelContainer {
			Position = new Vector2(183, 13), CustomMinimumSize = new Vector2(169, 62), MouseFilter = MouseFilterEnum.Pass
		};
		var note = PaperStyleBox.Sheet(new Color("c5c6a5"), 12, 3, 9, new Color("807d60"));
		note.Grain = 1.7f;
		note.Burn = .65f;
		note.Falloff = .5f;
		cashPlate.AddThemeStyleboxOverride("panel", note);
		AddChild(cashPlate);
		cashPlate.AddChild(new CashNoteBacking { MouseFilter = MouseFilterEnum.Ignore });
		(cash, rent) = Figures(cashPlate, 27, 13, CashInk);

		disc = new TextureRect {
			Name = "VinylPortrait", Size = new Vector2(DiscSize, DiscSize), MouseFilter = MouseFilterEnum.Ignore,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
			Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://UI/Office/office_vinyl.gdshader") }
		};
		AddChild(disc);
		PortraitButton = new OfficePortraitButton {
			Name = "PlayerMenuButton", Text = "LABEL MAN", Size = disc.Size, SelfModulate = Colors.Transparent,
			MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Open the Label Man character sheet"
		};
		foreach (StringName signal in new[] { SignalName.MouseEntered, SignalName.MouseExited, SignalName.FocusEntered, SignalName.FocusExited })
			PortraitButton.Connect(signal, Callable.From(QueueRedraw));
		AddChild(PortraitButton);

		ClockButton = new Button {
			Name = "OfficeClock", Position = new Vector2(17, 207), Size = new Vector2(142, 43),
			MouseDefaultCursorShape = CursorShape.PointingHand
		};
		var inset = new StyleBoxFlat { BgColor = new Color("211813"), BorderColor = Brass,
			ShadowColor = new Color(0, 0, 0, .55f), ShadowSize = 6, ShadowOffset = new Vector2(1, 4) };
		inset.SetBorderWidthAll(2);
		inset.SetCornerRadiusAll(4);
		var lit = (StyleBoxFlat)inset.Duplicate();
		lit.BorderColor = Cream;
		lit.BgColor = new Color("503626");
		foreach (string state in new[] { "normal", "hover", "pressed", "focus" })
			ClockButton.AddThemeStyleboxOverride(state, state == "normal" ? inset : lit);
		AddChild(ClockButton);
		ClockButton.Draw += DrawClockTrim;
		time = Text(22, Cream, PaperTheme.SerifBold);
		time.HorizontalAlignment = HorizontalAlignment.Center;
		time.VerticalAlignment = VerticalAlignment.Center;
		ClockButton.AddChild(time);
		time.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		fatigueMeter = new FatigueMeter { Name = "FatigueMeter", Size = Size, Visible = false };
		AddChild(fatigueMeter);
	}

	public void Refresh(PlayerDesk desk, TimeManager clock) {
		bool showFatigue = desk.ShowsFatigue;
		freshness = desk.Freshness;
		(disc.Texture, conditionColor) = showFatigue ? desk.FatigueState switch {
			LabelManFatigueState.Spent => (wornPortrait, Red),
			LabelManFatigueState.Worn => (tiredPortrait, new Color("ffb453")),
			_ => (freshPortrait, Amber)
		} : (freshPortrait, Amber);
		fatigueMeter.Visible = showFatigue;
		fatigueMeter.TooltipText = showFatigue
			? $"{desk.FatigueState} · Freshness {freshness:P0}\n\n{desk.FatigueStatusTip()}" : "";
		float reserves = desk.Label.cashReserves;
		cash.Text = $"{(reserves < 0 ? "−" : "")}${Mathf.Abs(reserves):N0}";
		// Keep large balances within the engraved border.
		int size = 27;
		while (size > 10 && PaperTheme.SerifBold.GetStringSize(cash.Text, fontSize: size).X > 95) size--;
		cash.AddThemeFontSizeOverride("font_size", size);
		cash.AddThemeColorOverride("font_color", reserves < 0 ? PaperTheme.Oxblood : CashInk);
		rent.Text = $"{PlayerDeskPanel.RentMonthsInHand(desk.Label)} mo. rent";
		cashPlate.TooltipText = $"Available label cash · {PlayerDeskPanel.RentInHand(desk.Label)}";
		ClockButton.Visible = clock != null;
		if (clock != null) {
			time.Text = clock.GetTimeString();
			// Office time advances in discrete actions. Let the highlight settle between them.
			int minute = clock.CurrentHour * 60 + clock.CurrentMinute;
			if (lastMinute.HasValue && lastMinute != minute) {
				glint?.Kill();
				glint = CreateTween().SetTrans(Tween.TransitionType.Sine);
				var setAngle = Callable.From<float>(angle => {
					glintAngle = angle;
					((ShaderMaterial)disc.Material).SetShaderParameter("glint", angle);
				});
				glint.TweenMethod(setAngle, glintAngle, 0.48f, .8);
				glint.TweenMethod(setAngle, 0.48f, 0f, .8);
			}
			lastMinute = minute;
			string left = clock.RegularMinutesRemaining > 0 ? clock.RegularTimeRemainingText + " left"
				: clock.OvertimeRemainingText + " overtime left";
			ClockButton.TooltipText = $"Open time-skip options\n{left}\nRegular hours end at {clock.RegularWorkdayEndTime}. The night can run to {clock.HardStopTime}.";
		}
		QueueRedraw();
	}

	private void DrawClockTrim() {
		var frame = new Rect2(Vector2.Zero, ClockButton.Size).Grow(-4);
		ClockButton.DrawRect(frame, new Color("775334"), false);
		foreach (float x in new[] { 9f, ClockButton.Size.X - 9 }) {
			foreach (float y in new[] { 9f, ClockButton.Size.Y - 9 }) {
				var pin = new Vector2(x, y);
				ClockButton.DrawCircle(pin, 2, Brass, antialiased: true);
				ClockButton.DrawLine(pin - Vector2.Right, pin + Vector2.Right, new Color("573521"));
			}
		}
	}

	public override void _Draw() {
		DrawCircle(Center + new Vector2(0, 5), 108, new Color(0, 0, 0, .45f), antialiased: true);
		if (fatigueMeter.Visible) DrawEnergy();
		if (PortraitButton.IsHovered() || PortraitButton.HasFocus())
			DrawArc(Center, 107, 0, Mathf.Tau, 96, Cream, 2, true);
	}

	private void DrawEnergy() {
		Vector2 At(float angle) => Center + Vector2.FromAngle(angle) * FatigueRadius;
		void Track(float width, Color ink) {
			DrawArc(Center, FatigueRadius, FatigueStart, FatigueEnd, 48, ink, width, true);
			DrawCircle(At(FatigueStart), width / 2, ink, antialiased: true);
			DrawCircle(At(FatigueEnd), width / 2, ink, antialiased: true);
		}
		var dark = new Color("291b13");
		Track(FatigueWidth + 2, dark);
		Track(FatigueWidth, Brass);
		Track(12, dark);
		Track(8, new Color("564738"));
		float level = Mathf.Lerp(FatigueEnd, FatigueStart, freshness);
		if (freshness > 0)
			DrawArc(Center, FatigueRadius, level, FatigueEnd, 48, freshness <= .25f ? Red : conditionColor, 8, true);
		for (int i = 1; i < 8; i++) {
			float angle = Mathf.Lerp(FatigueStart, FatigueEnd, i / 8f);
			var normal = Vector2.FromAngle(angle);
			DrawLine(At(angle) + normal * 5, At(angle) + normal * (i % 2 == 0 ? -2 : 1), dark, 1, true);
		}
		var cap = At(FatigueStart);
		DrawCircle(cap, 9, Brass, antialiased: true);
		DrawCircle(cap, 8, dark, antialiased: true);
		DrawColoredPolygon(new[] {
			cap + new Vector2(3, -6), cap + new Vector2(-4, 1), cap + new Vector2(0, 1),
			cap + new Vector2(-3, 6), cap + new Vector2(4, -1), cap + new Vector2(0, -1)
		}, Amber);
	}

	private partial class FatigueMeter : Control {
		public override bool _HasPoint(Vector2 point) {
			Vector2 fromCenter = point - Center;
			float angle = fromCenter.Angle();
			if (angle < FatigueStart || angle > FatigueEnd)
				return fromCenter.DistanceTo(Vector2.FromAngle(Mathf.Clamp(angle, FatigueStart, FatigueEnd)) * FatigueRadius) <= 9;
			return Mathf.Abs(fromCenter.Length() - FatigueRadius) <= FatigueWidth / 2f;
		}
	}

	private static (Label, Label) Figures(PanelContainer plate, int large, int small, Color color) {
		var stack = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
		stack.AddThemeConstantOverride("separation", -4);
		Label main = Text(large, color, PaperTheme.SerifBold);
		Label sub = Text(small, color, PaperTheme.Typed);
		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 17);
		margin.AddChild(stack);
		stack.AddChild(main);
		stack.AddChild(sub);
		plate.AddChild(margin);
		return (main, sub);
	}

	private static Label Text(int size, Color color, Font font) {
		var label = new Label { MouseFilter = MouseFilterEnum.Ignore };
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}
}

public partial class CashNoteBacking : Control {
	private static readonly Color Engraving = new("365336", .56f);

	public override void _Ready() => Resized += QueueRedraw;

	public override void _Draw() {
		var border = new Rect2(-7, 2, Size.X + 14, Size.Y - 4);
		DrawRect(border, Engraving, false, 1);
		DrawRect(border.Grow(-3), new Color(Engraving, .22f), false, 1);
		DrawRect(border.Grow(-5), new Color(Engraving, .10f), false, 1);
		var seal = new Vector2(Size.X - 14, Size.Y / 2f);
		DrawSetTransform(seal, 0, new Vector2(.70f, 1f));
		for (int ring = 0; ring < 3; ring++) {
			var points = new Vector2[97];
			for (int i = 0; i < points.Length; i++) {
				float angle = Mathf.Tau * i / (points.Length - 1);
				float radius = 15f + ring * 2.4f + Mathf.Sin(angle * 12f + ring * .8f) * 1.3f;
				points[i] = Vector2.FromAngle(angle) * radius;
			}
			DrawPolyline(points, Engraving, 1, true);
		}
		DrawSetTransform(Vector2.Zero);
		DrawString(PaperTheme.SerifBold, seal + new Vector2(-6, 7), "$", fontSize: 20, modulate: Engraving);
	}
}

public partial class OfficePortraitButton : Button {
	public override bool _HasPoint(Vector2 point) => point.DistanceSquaredTo(Size / 2f) <= Size.X * Size.X / 4f;
}
