using Godot;

public partial class UIManager {
	private PopupPanel calendarPopup;
	private int calendarDays = 7;
	private GameDate nextCalendarDate;
	private Button waitOne, waitThree, evening, endDay, friday, nextEventButton, skipDays;
	private Label calendarTitle, calendarHeading, skipHeading, stockWarning;
	private HBoxContainer customDays, ashtrayChoices;
	private HSeparator calendarRule;
	private Button closeCalendar;

	internal void ShowCalendarPopup(Control anchor) {
		if (calendarPopup?.Visible == true) { calendarPopup.Hide(); return; }
		if (turnPending || StudioBlocksCalendar() || TimeManager.Instance is not { } time) return;
		if (calendarPopup == null) BuildCalendarPopup();
		bool waits = anchor != calendarButton;
		bool days = anchor != officeWait;
		calendarTitle.Visible = calendarHeading.Visible = calendarRule.Visible = closeCalendar.Visible = days;
		ashtrayChoices.Visible = !days;
		skipHeading.Visible = waits && days;
		friday.Visible = nextEventButton.Visible = customDays.Visible = days;
		var desk = PlayerDesk.Instance;
		var date = time.CurrentDate;
		calendarHeading.Text = $"{date.DayName.ToUpperInvariant()}   {date.ToHeadlineString()}   ·   {time.GetTimeString()}";
		string wait = desk is { AtHome: true, IsMullingConviction: true } ? "MULL OVER" : "WAIT";
		void SetWait(Button row, int index, string text, int hours) {
			row.Visible = days && waits && desk?.HasLabel == true;
			if (days && !row.Visible) return;
			var button = days ? row : ashtrayChoices.GetChild<Button>(index);
			PlayerDeskPanel.SetWaitPreview(button, desk, hours);
			var destination = button.Disabled ? "" : PlayerDesk.ClockText(desk.NowMinute + desk.WaitMinutes(hours));
			if (index == 2 && hours <= 0) button.TooltipText = "Evening scouting hours have begun.";
			if (days) {
				button.Text = text;
				button.GetChild<Label>(0).Text = destination;
			} else {
				button.Text = text + "\n" + (button.Disabled ? "—" : destination);
			}
		}
		SetWait(waitOne, 0, $"{wait} 1h", 1);
		SetWait(waitThree, 1, $"{wait} 3h", 3);
		int untilEvening = desk?.HoursUntil(17) ?? 0;
		SetWait(evening, 2, wait == "WAIT" ? "WAIT FOR EVENING" : "MULL OVER UNTIL EVENING", untilEvening);
		endDay.Visible = days && desk?.HasLabel == true;
		endDay.GetChild<Label>(0).Text = date.AddDays(1).ToHeadlineString();
		friday.GetChild<Label>(0).Text = date.AddDays(date.IsFriday ? 7 : date.DaysUntilFriday).ToHeadlineString();

		var next = time.GetNextEvent();
		var own = desk?.NextPlayerEvent(date);
		bool earlier = own != null && (next == null || own.Value.Date < next.date);
		nextEventButton.Disabled = next == null && own == null;
		string title = earlier ? own.Value.Title : next?.title;
		nextEventButton.Text = title ?? "No upcoming event";
		nextCalendarDate = earlier ? own.Value.Date : next?.date ?? date;
		nextEventButton.GetChild<Label>(0).Text = nextEventButton.Disabled ? "" : nextCalendarDate.ToHeadlineString();
		nextEventButton.TooltipText = $"{title}\nStops early for deadlines, deliveries, releases and office calls.";
		int copies = desk?.UnworkedOfficeCopies(out _) ?? 0;
		stockWarning.Visible = days && copies > 0;
		stockWarning.Text = $"{copies:N0} copies remain in the office. Visit shops or hire a runner to sell them. Skips stop every {PlayerDesk.UnworkedStockStopDays} days while they sit.";
		// Give the wrapped label its target width before ResetSize(), or Godot measures its height at ~1 character wide.
		if (stockWarning.Visible) stockWarning.Size = new Vector2(400, 0);

		// Drop below a header, or open upward from a prop near the bottom of the desk.
		calendarPopup.ResetSize();
		var bounds = GetViewportRect().Size;
		var size = calendarPopup.Size;
		size = new Vector2I(Mathf.Min(size.X, Mathf.Max(1, (int)bounds.X - 16)),
			Mathf.Min(size.Y, Mathf.Max(1, (int)bounds.Y - 16)));
		var rect = anchor.GetGlobalRect();
		float x = rect.End.X - size.X;
		float y = rect.End.Y + 6;
		if (y + size.Y > bounds.Y - 8) y = rect.Position.Y - size.Y - 6;
		float maxX = Mathf.Max(8f, bounds.X - size.X - 8f);
		float maxY = Mathf.Max(8f, bounds.Y - size.Y - 8f);
		var position = new Vector2I((int)Mathf.Clamp(x, 8f, maxX), (int)Mathf.Clamp(y, 8f, maxY));
		calendarPopup.Popup(new Rect2I(position, size));
		OfficeFoley.Play(this, !days ? "ashtray" : waits ? "clock" : "calendar", -11f);
		if (!days) ashtrayChoices.GetChild<Button>(0).GrabFocus();
		else if (waitOne.Visible && !waitOne.Disabled) waitOne.GrabFocus();
		else if (endDay.Visible) endDay.GrabFocus();
		else if (friday.Visible) friday.GrabFocus();
		else closeCalendar.GrabFocus();
	}

	private void WaitFromCalendar(int hours) {
		calendarPopup.Hide();
		if (!PlayerDesk.Instance.PassTime(hours, out string message, stopForCallers: true))
			ShowOfficeTimeMessage(message);
		else OfficeFoley.Play(this, "clock", -13f);
	}

	private void BuildCalendarPopup() {
		calendarPopup = new PopupPanel { Name = "CalendarPopup", Theme = PaperTheme.Build() };
		calendarPopup.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("f5e9c9"), 14, 12, 3, PaperTheme.Rust));
		AddChild(calendarPopup);
		var margin = new MarginContainer { Name = "Margin", CustomMinimumSize = new Vector2(400, 0) };
		calendarPopup.AddChild(margin);
		var options = new VBoxContainer { Name = "Options" };
		options.AddThemeConstantOverride("separation", 5);
		margin.AddChild(options);

		Label Heading(string text) {
			var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
			label.AddThemeFontOverride("font", PaperTheme.TypedBold);
			label.AddThemeFontSizeOverride("font_size", 16);
			label.AddThemeColorOverride("font_color", PaperTheme.Oxblood);
			options.AddChild(label);
			return label;
		}
		Button Row(string name, string text, System.Action action) {
			var button = new Button { Name = name, Text = text, Alignment = HorizontalAlignment.Left,
				CustomMinimumSize = new Vector2(0, 39), ClipText = true };
			button.AddThemeFontOverride("font", PaperTheme.SansBold);
			button.AddThemeFontSizeOverride("font_size", 16);
			foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" }) {
				button.AddThemeStyleboxOverride(state, new StyleBoxFlat {
					BgColor = state switch {
						"hover" => new Color("e6cf99"), "pressed" => new Color("dbbc80"), _ => Colors.Transparent
					},
					BorderColor = state == "focus" ? PaperTheme.Rust : new Color("bdaa87"),
					BorderWidthBottom = state == "focus" ? 2 : 1,
					ContentMarginLeft = 10, ContentMarginRight = 124
				});
				button.AddThemeColorOverride(state == "normal" ? "font_color" : $"font_{state}_color",
					state == "disabled" ? new Color("897e69") : PaperTheme.Ink);
			}
			var destination = new Label { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Center };
			destination.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
			destination.OffsetRight = -10;
			destination.AddThemeFontOverride("font", PaperTheme.TypedBold);
			destination.AddThemeFontSizeOverride("font_size", 16);
			destination.AddThemeColorOverride("font_color", PaperTheme.Rust);
			button.AddChild(destination);
			button.Pressed += action;
			options.AddChild(button);
			return button;
		}
		calendarTitle = Heading("ADVANCE CALENDAR");
		calendarTitle.AddThemeFontOverride("font", PaperTheme.SansBold);
		calendarTitle.AddThemeFontSizeOverride("font_size", 22);
		calendarHeading = Heading("");
		calendarRule = new HSeparator();
		options.AddChild(calendarRule);
		ashtrayChoices = new HBoxContainer { Name = "AshtrayChoices" };
		ashtrayChoices.AddThemeConstantOverride("separation", 7);
		options.AddChild(ashtrayChoices);
		foreach (int hours in new[] { 1, 3, 0 }) {
			var choice = new Button { CustomMinimumSize = new Vector2(hours == 0 ? 184 : 112, 62),
				SizeFlagsHorizontal = SizeFlags.ExpandFill, ThemeTypeVariation = PaperTheme.Calendar };
			choice.AddThemeFontOverride("font", PaperTheme.TypedBold);
			choice.AddThemeFontSizeOverride("font_size", 16);
			choice.Pressed += () => WaitFromCalendar(hours == 0 ? PlayerDesk.Instance.HoursUntil(17) : hours);
			ashtrayChoices.AddChild(choice);
		}
		waitOne = Row("WaitOne", "", () => WaitFromCalendar(1));
		waitThree = Row("WaitThree", "", () => WaitFromCalendar(3));
		evening = Row("Evening", "", () => WaitFromCalendar(PlayerDesk.Instance.HoursUntil(17)));
		endDay = Row("EndDay", "END THE DAY", () => { calendarPopup.Hide(); AdvanceOneDayFromDesk(); });
		endDay.TooltipText = "Close the office and read tomorrow’s Morning Paper.";
		skipHeading = Heading("—  SKIP AHEAD  —");
		stockWarning = Heading("");
		stockWarning.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		stockWarning.CustomMinimumSize = new Vector2(400, 0);
		stockWarning.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		friday = Row("Friday", "Skip to Friday", () => RunCalendarSkip(
			TimeManager.Instance.CurrentDate.IsFriday ? 7 : TimeManager.Instance.CurrentDate.DaysUntilFriday,
			() => TimeManager.Instance.SkipToFriday()));
		nextEventButton = Row("NextEvent", "", () => {
			var time = TimeManager.Instance;
			var destination = nextCalendarDate;
			RunCalendarSkip(time.DaysBetween(time.CurrentDate, destination), () => time.SkipToDate(destination));
		});

		customDays = new HBoxContainer();
		options.AddChild(customDays);
		var minus = new Button { Name = "FewerDays", Text = "−", CustomMinimumSize = new Vector2(44, 38) };
		var plus = new Button { Name = "MoreDays", Text = "+", CustomMinimumSize = new Vector2(44, 38) };
		skipDays = new Button { Name = "SkipDays", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		skipDays.AddThemeFontOverride("font", PaperTheme.TypedBold);
		void SetDays(int days) {
			if (days != calendarDays) OfficeFoley.Play(this, "card", -16f);
			calendarDays = Mathf.Clamp(days, 1, 21);
			minus.Disabled = calendarDays == 1;
			plus.Disabled = calendarDays == 21;
			skipDays.Text = calendarDays == 1 ? "SKIP 1 DAY" : $"SKIP {calendarDays} DAYS";
		}
		minus.Pressed += () => SetDays(calendarDays - 1);
		plus.Pressed += () => SetDays(calendarDays + 1);
		skipDays.Pressed += () => RunCalendarSkip(calendarDays, () => TimeManager.Instance.SkipDays(calendarDays));
		customDays.AddChild(minus);
		customDays.AddChild(skipDays);
		customDays.AddChild(plus);
		SetDays(calendarDays);
		closeCalendar = new Button { Name = "Close", Text = "Close", Flat = true };
		closeCalendar.Pressed += calendarPopup.Hide;
		options.AddChild(closeCalendar);
	}
}
