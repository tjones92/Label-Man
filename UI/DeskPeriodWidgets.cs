using Godot;

// Period pass 2026-11-05 ("Restrained"): small drawn objects that replace modern UI furniture in the office header,
// tabs and forms -- a wall clock and a time card instead of a payroll sentence, pencil tallies and a spindle instead of
// counter badges, dot leaders instead of a drop-down, a typed box instead of a checkbox widget.

/// <summary>A schoolroom wall clock showing the office time, with the rest of the regular day shaded on the dial.</summary>
public partial class WallClock : Control {
	private int hour = 9, minute;
	private int endHour = 18;

	public WallClock() {
		CustomMinimumSize = new Vector2(54, 54);
		MouseFilter = MouseFilterEnum.Stop;
		SizeFlagsVertical = SizeFlags.ShrinkCenter;
	}

	public void Set(int currentHour, int currentMinute, int workdayEndHour) {
		hour = currentHour; minute = currentMinute; endHour = workdayEndHour;
		QueueRedraw();
	}

	public override void _Draw() {
		Vector2 c = Size / 2f;
		float r = Mathf.Min(Size.X, Size.Y) / 2f - 2f;
		Color ink = PaperTheme.Ink;
		DrawCircle(c, r, PaperTheme.Field);
		// The rest of the regular day, a faint oxblood wedge from now to quitting time (only when inside 12 hours).
		float now = (hour % 12) + minute / 60f;
		int left = endHour * 60 - (hour * 60 + minute);
		if (left > 0 && left < 12 * 60) {
			float a0 = now / 12f * Mathf.Tau - Mathf.Pi / 2f, sweep = left / 720f * Mathf.Tau;
			var points = new System.Collections.Generic.List<Vector2> { c };
			for (int i = 0; i <= 24; i++) points.Add(c + Vector2.FromAngle(a0 + sweep * i / 24f) * (r - 2f));
			DrawColoredPolygon(points.ToArray(), new Color(PaperTheme.Oxblood, 0.13f));
		}
		DrawArc(c, r, 0, Mathf.Tau, 48, new Color("aa7941"), 4f, true);
		DrawArc(c, r + 1, Mathf.Pi, Mathf.Tau * .92f, 28, new Color("f8d396"), 1.5f, true);
		DrawArc(c, r - 2, 0, Mathf.Tau, 48, ink, 1.5f, true);
		for (int i = 0; i < 12; i++) {
			Vector2 dir = Vector2.FromAngle(i / 12f * Mathf.Tau - Mathf.Pi / 2f);
			float inner = i % 3 == 0 ? r - 7f : r - 4f;
			DrawLine(c + dir * inner, c + dir * (r - 1.5f), ink, i % 3 == 0 ? 2f : 1f, true);
		}
		Vector2 hourHand = Vector2.FromAngle(now / 12f * Mathf.Tau - Mathf.Pi / 2f) * (r * 0.5f);
		Vector2 minuteHand = Vector2.FromAngle(minute / 60f * Mathf.Tau - Mathf.Pi / 2f) * (r * 0.78f);
		DrawLine(c, c + hourHand, ink, 3f, true);
		DrawLine(c, c + minuteHand, ink, 2f, true);
		DrawCircle(c, 2.5f, PaperTheme.Oxblood);
	}
}

/// <summary>A clocking-in card with an hour for each block and a divider at quitting time.</summary>
public partial class TimeCard : PanelContainer {
	private readonly Label text;
	private readonly DeskHourStrip strip = new();

	public TimeCard() {
		SizeFlagsVertical = SizeFlags.ShrinkCenter;
		MouseFilter = MouseFilterEnum.Stop;
		AddThemeStyleboxOverride("panel", new StyleBoxFlat {
			BgColor = new Color("efe0b8"), BorderColor = PaperTheme.Edge,
			BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
			ContentMarginLeft = 18, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4
		});
		text = new Label { MouseFilter = MouseFilterEnum.Ignore };
		text.AddThemeFontOverride("font", PaperTheme.Typed);
		text.AddThemeFontSizeOverride("font_size", 13);
		text.AddThemeColorOverride("font_color", PaperTheme.Ink);
		text.AddThemeConstantOverride("line_spacing", -2);
		var stack = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		stack.AddThemeConstantOverride("separation", 2);
		stack.AddChild(text);
		stack.AddChild(strip);
		AddChild(stack);
	}

	public void Set(TimeManager clock, PlayerDesk desk) {
		int now = clock.CurrentHour * 60 + clock.CurrentMinute;
		int wake = desk?.FatigueWakeMinute ?? clock.WorkdayStartHour * 60;
		strip.Set(clock.WorkdayStartHour, clock.RegularWorkdayEndHour, clock.NightStartHour, now, wake);
		string state = desk?.ShowsFatigue == true ? $"{desk.FatigueState.ToString().ToUpperInvariant()}  ·  " : "";
		string left = clock.RegularMinutesRemaining > 0 ? clock.RegularTimeRemainingText + " left" : clock.OvertimeRemainingText + " O.T. left";
		text.Text = state + left;
		text.AddThemeColorOverride("font_color", desk?.FatigueState is LabelManFatigueState.Worn or LabelManFatigueState.Spent ? PaperTheme.Oxblood : PaperTheme.Ink);
		TooltipText = $"One block per hour. Regular time to {clock.RegularWorkdayEndTime}, overtime to {clock.NightStartTime}. You can push on to {clock.HardStopTime}; those hours cost double in the morning. " +
			"Crossed-out time is the morning you slept through.";
		if (desk?.FatigueStatusTip() is { } tip) TooltipText += "\n" + tip;
	}

	public override void _Draw() {
		// The two punched holes down the card's margin.
		Color hole = new("2a1d14");
		DrawCircle(new Vector2(8, Size.Y * 0.32f), 3f, hole);
		DrawCircle(new Vector2(8, Size.Y * 0.70f), 3f, hole);
	}
}

internal partial class DeskHourStrip : Control {
	private const float BlockWidth = 10f, Gap = 2f, Divider = 5f;
	private int start, regularEnd, hardStop, now, wake;
	internal int Blocks { get; private set; }
	internal int LostMinutes => Mathf.Max(0, wake - start * 60);
	internal int UsedMinutes => Mathf.Max(0, now - wake);

	public DeskHourStrip() { MouseFilter = MouseFilterEnum.Ignore; }

	internal void Set(int startHour, int regularEndHour, int hardStopHour, int currentMinute, int wakeMinute) {
		start = startHour; regularEnd = regularEndHour; hardStop = hardStopHour;
		now = currentMinute; wake = Mathf.Clamp(wakeMinute, start * 60, Mathf.Max(start * 60, now));
		Blocks = Mathf.Max(hardStop, Mathf.CeilToInt(now / 60f)) - start;
		CustomMinimumSize = new Vector2(Blocks * (BlockWidth + Gap) + (now > hardStop * 60 ? 2 : 1) * Divider, 11);
		QueueRedraw();
	}

	public override void _Draw() {
		for (int i = 0; i < Blocks; i++) {
			int hour = start + i, minute = hour * 60;
			float x = i * (BlockWidth + Gap) + (hour >= regularEnd ? Divider : 0) + (hour >= hardStop ? Divider : 0);
			var cell = new Rect2(x, 1, BlockWidth, 9);
			Color ink = hour < regularEnd ? PaperTheme.Ink : hour < hardStop ? PaperTheme.Oxblood : new Color("51344d");
			DrawRect(cell, new Color(ink, .16f));
			float lost = Mathf.Clamp((wake - minute) / 60f, 0, 1) * BlockWidth;
			float elapsed = Mathf.Clamp((now - minute) / 60f, 0, 1) * BlockWidth;
			if (elapsed > lost) DrawRect(new Rect2(x + lost, 1, elapsed - lost, 9), ink);
			DrawRect(cell, new Color(ink, .7f), false, 1);
			if (lost > 0) DrawLine(new Vector2(x, 10), new Vector2(x + lost, 1), ink, 1, true);
		}
	}
}

/// <summary>An expanding run of dots between a destination and its fare, as on a printed timetable.</summary>
public partial class DotLeader : Control {
	public DotLeader() {
		SizeFlagsHorizontal = SizeFlags.ExpandFill;
		CustomMinimumSize = new Vector2(24, 0);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public override void _Draw() {
		float y = Size.Y * 0.72f;
		for (float x = 4f; x < Size.X - 4f; x += 6f) DrawCircle(new Vector2(x, y), 1f, new Color(PaperTheme.Edge, 0.9f));
	}
}

/// <summary>Typewriter check boxes: a struck square, empty or with an X typed over it.</summary>
public static class TypedBox {
	public static ImageTexture Icon(bool on) {
		const int size = 18;
		var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
		Color ink = PaperTheme.Ink;
		for (int i = 2; i < size - 2; i++) {
			image.SetPixel(i, 2, ink); image.SetPixel(i, size - 3, ink);
			image.SetPixel(2, i, ink); image.SetPixel(size - 3, i, ink);
		}
		if (on) {
			for (int i = 4; i < size - 4; i++) {
				image.SetPixel(i, i, ink); image.SetPixel(i, size - 1 - i, ink);
				image.SetPixel(i + 1, i, ink); image.SetPixel(i + 1, size - 1 - i, ink);
			}
		}
		return ImageTexture.CreateFromImage(image);
	}
}
