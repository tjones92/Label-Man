using Godot;

public partial class OfficePortraitHud : Control {
	private const string PortraitDirectory = "res://Art/Player Menu/Player 2D/";
	private const float DiscSize = 212f;
	private static readonly Vector2 Center = new(DiscSize / 2, DiscSize / 2);
	private static readonly Color Brass = new("bca471");
	private static readonly Color Cream = new("f3e6c8");
	private static readonly Color CashInk = new("2f4533");
	private static readonly Color Mint = new("c8e7cc");
	private static readonly Color Red = new("d46553");
	private static readonly float FatigueStart = Mathf.DegToRad(16), FatigueEnd = Mathf.DegToRad(84);
	private const float FatigueRadius = 113f, FatigueWidth = 15f;
	private readonly TextureRect disc;
	private readonly PanelContainer cashPlate, clockPlate;
	private readonly FatigueMeter fatigueMeter;
	private readonly Label cash, rent, time, date;
	private readonly Texture2D freshPortrait = GD.Load<Texture2D>(PortraitDirectory + "Fresh Main Menu Portrait.png");
	private readonly Texture2D tiredPortrait = GD.Load<Texture2D>(PortraitDirectory + "Tired Main Menu Portrait.png");
	private readonly Texture2D wornPortrait = GD.Load<Texture2D>(PortraitDirectory + "Worn Main Menu Portrait.png");
	private float freshness;
	private Color conditionColor;

	public Button PortraitButton { get; }

	public OfficePortraitHud() {
		MouseFilter = MouseFilterEnum.Ignore;
		Size = new Vector2(364, 258);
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

		cashPlate = new PanelContainer {
			Position = new Vector2(199, 13), CustomMinimumSize = new Vector2(152, 62), MouseFilter = MouseFilterEnum.Pass
		};
		var note = PaperStyleBox.Sheet(new Color("c5c6a5"), 12, 3, 6, new Color("807d60"));
		note.Grain = 1.4f;
		note.Burn = .65f;
		note.Falloff = .5f;
		cashPlate.AddThemeStyleboxOverride("panel", note);
		AddChild(cashPlate);
		cashPlate.AddChild(new CashNoteBacking { MouseFilter = MouseFilterEnum.Ignore });
		(cash, rent) = Figures(cashPlate, 27, 13, CashInk, HorizontalAlignment.Left);
		clockPlate = Plate(new Vector2(17, 207), new Vector2(126, 48), new Color("2b2118"), Brass, 9);
		(time, date) = Figures(clockPlate, 22, 12, Cream, HorizontalAlignment.Center);
		fatigueMeter = new FatigueMeter { Name = "FatigueMeter", Size = Size, Visible = false };
		AddChild(fatigueMeter);
	}

	public void Refresh(PlayerDesk desk, TimeManager clock) {
		bool showFatigue = desk.ShowsFatigue;
		freshness = desk.Freshness;
		(disc.Texture, conditionColor) = showFatigue ? desk.FatigueState switch {
			LabelManFatigueState.Spent => (wornPortrait, Red),
			LabelManFatigueState.Worn => (tiredPortrait, new Color("e7ad66")),
			_ => (freshPortrait, Mint)
		} : (freshPortrait, Mint);
		fatigueMeter.Visible = showFatigue;
		fatigueMeter.TooltipText = showFatigue
			? $"{desk.FatigueState} · Freshness {freshness:P0}\n\n{desk.FatigueStatusTip()}" : "";
		float reserves = desk.Label.cashReserves;
		cash.Text = $"{(reserves < 0 ? "−" : "")}${Mathf.Abs(reserves):N0}";
		cash.AddThemeColorOverride("font_color", reserves < 0 ? PaperTheme.Oxblood : CashInk);
		rent.Text = $"{PlayerDeskPanel.RentMonthsInHand(desk.Label)} mo. rent";
		cashPlate.TooltipText = $"Available label cash · {PlayerDeskPanel.RentInHand(desk.Label)}";
		clockPlate.Visible = clock != null;
		if (clock != null) {
			time.Text = clock.GetTimeString();
			date.Text = $"{clock.CurrentDate.ShortMonthName} {clock.CurrentDate.day}, {clock.CurrentDate.year}".ToUpperInvariant();
			string left = clock.RegularMinutesRemaining > 0 ? clock.RegularTimeRemainingText + " left"
				: clock.OvertimeRemainingText + " overtime left";
			clockPlate.TooltipText = $"{left}\nRegular hours end at {clock.RegularWorkdayEndTime}. Overtime ends at {clock.HardStopTime}.";
		}
		QueueRedraw();
	}

	public override void _Draw() {
		DrawCircle(Center + new Vector2(0, 4), 107, new Color(0, 0, 0, 0.36f), antialiased: true);
		if (fatigueMeter.Visible) {
			DrawArc(Center, FatigueRadius, FatigueStart, FatigueEnd, 32, new Color("292017"), FatigueWidth, true);
			DrawArc(Center, FatigueRadius, FatigueStart, FatigueEnd, 32, new Color("b8ac91"), 10, true);
			if (freshness > 0)
				DrawArc(Center, FatigueRadius, Mathf.Lerp(FatigueEnd, FatigueStart, freshness), FatigueEnd, 32, conditionColor, 10, true);
		}
		if (PortraitButton.IsHovered() || PortraitButton.HasFocus())
			DrawArc(Center, 107, 0, Mathf.Tau, 96, Cream, 2, true);
	}

	private partial class FatigueMeter : Control {
		public override bool _HasPoint(Vector2 point) {
			Vector2 fromCenter = point - Center;
			float angle = fromCenter.Angle();
			return angle >= FatigueStart && angle <= FatigueEnd &&
				Mathf.Abs(fromCenter.Length() - FatigueRadius) <= FatigueWidth / 2f;
		}
	}

	private PanelContainer Plate(Vector2 position, Vector2 minimum, Color fill, Color edge, int margin) {
		var plate = new PanelContainer {
			Position = position, CustomMinimumSize = minimum, MouseFilter = MouseFilterEnum.Pass
		};
		var style = new StyleBoxFlat {
			BgColor = fill, BorderColor = edge, ShadowSize = 5, ShadowColor = new Color(0, 0, 0, .45f),
			ShadowOffset = new Vector2(1, 3), ContentMarginLeft = margin, ContentMarginRight = margin,
			ContentMarginTop = 3, ContentMarginBottom = 3
		};
		style.SetBorderWidthAll(1);
		style.SetCornerRadiusAll(4);
		plate.AddThemeStyleboxOverride("panel", style);
		AddChild(plate);
		return plate;
	}

	private static (Label, Label) Figures(PanelContainer plate, int large, int small, Color color, HorizontalAlignment alignment) {
		var stack = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
		stack.AddThemeConstantOverride("separation", -4);
		Label main = Text(large, color, PaperTheme.SerifBold);
		Label sub = Text(small, color, PaperTheme.Typed);
		main.HorizontalAlignment = sub.HorizontalAlignment = alignment;
		stack.AddChild(main);
		stack.AddChild(sub);
		plate.AddChild(stack);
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
	private static readonly Color Engraving = new("516a4a", .36f);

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
