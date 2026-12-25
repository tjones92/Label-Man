using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>The appointment book (OnboardingTutorialDirective.md §4c, T5 step 1): the Label Man's diary, opened from the
/// desk header or the book on the desk. It lies open at a page a day, with what's booked written in at its hour. What has no
/// hour of its own is on a loose sheet beside it: times still to pick, things owed by a date, and calls he's waiting on.
/// It never speaks: no badge, no count, no "Banks at 3". He has to open it and look.</summary>
public partial class PlayerDeskPanel {
	private const int DiaryPageWidth = 552, DiaryPageHeight = 770, DiaryFirstHour = 8, DiaryLastHour = 23;
	private static readonly Color DiaryPrint = new("7d5a3c"), DiaryRule = new("8a7a5c", .34f);

	/// <summary>The book's modal while it's open, so a pick or a GO can close it and open it again on the new page.</summary>
	private PaperModal appointmentBook;

	public void OpenAppointmentBook(PlayerDesk desk, Node host = null) => OpenDiaryAt(desk, host, LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate));

	private void CloseDiary() { appointmentBook?.Close(); appointmentBook = null; }

	private void OpenDiaryAt(PlayerDesk desk, Node host, int left) {
		if (desk?.Label == null) return;
		OfficeFoley.Play(host ?? this, "paper", -11f);
		if (appointmentBook != null && IsInstanceValid(appointmentBook)) appointmentBook.Close();
		var modal = appointmentBook = PaperModal.OpenBare(host ?? this, 0);
		int today = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
		var entries = desk.AppointmentBook();
		var waiting = desk.WaitingOn();
		// The lien holder's lawyer sits down any day from the first one on, so he's always on today's page.
		int PageOf(BookEntry e) => e.Kind == BookEntryKind.Sitting ? System.Math.Max(e.Day, today) : e.Day;
		bool Loose(BookEntry e) => e.Kind == BookEntryKind.PickATime || e.Window == "DUE BY" || PageOf(e) < today;
		var dated = entries.Where(e => e.Kind != BookEntryKind.PickATime && PageOf(e) >= today).ToList();
		var loose = entries.Where(Loose).ToList();

		var table = new HBoxContainer();
		table.AddThemeConstantOverride("separation", 22);
		modal.Body.AddChild(table);
		var book = new PanelContainer { Name = "Datebook", SizeFlagsVertical = SizeFlags.ShrinkCenter };
		var cover = new DatebookCover { ContentMarginLeft = 26, ContentMarginRight = 26, ContentMarginTop = 22, ContentMarginBottom = 18 };
		book.AddThemeStyleboxOverride("panel", cover);
		table.AddChild(book);
		var inside = new VBoxContainer();
		inside.AddThemeConstantOverride("separation", 16);
		book.AddChild(inside);
		var spread = new HBoxContainer();
		spread.AddThemeConstantOverride("separation", 0);
		inside.AddChild(spread);
		var ringed = dated.GroupBy(PageOf).ToDictionary(g => g.Key, g => string.Join("\n", g.Select(e => DiaryNote(e).Written)));
		void Turn(int day) => OpenDiaryAt(desk, host, day);
		for (int i = 0; i < 2; i++)
			spread.AddChild(DiaryPage(desk, host, left, i == 0, today, dated.Where(e => PageOf(e) == left + i).ToList(), entries, ringed, Turn));

		// The turn of the page, on the board below it.
		var strip = new HBoxContainer();
		strip.AddThemeConstantOverride("separation", 10);
		inside.AddChild(strip);
		Button Leaf(string caption, int day, bool there) {
			var leaf = DiaryStrap(caption);
			leaf.Disabled = !there;
			leaf.Pressed += () => Turn(day);
			strip.AddChild(leaf);
			return leaf;
		}
		Leaf("◀ TURN BACK", System.Math.Max(today, left - 2), left > today);
		if (left > today) Leaf("TODAY", today, true);
		strip.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		if (ringed.Keys.Where(day => day > left + 1).OrderBy(day => day).Cast<int?>().FirstOrDefault() is int next) {
			var d = LocalSceneRoomService.Date(next);
			Leaf($"NEXT ENTRY: {d.DayName[..3]}, {d.ShortMonthName} {d.day}".ToUpperInvariant(), next, true);
		}
		Leaf("TURN THE PAGE ▶", left + 2, true);
		var close = DiaryStrap("CLOSE THE DIARY");
		close.Pressed += CloseDiary;
		strip.AddChild(close);

		if (loose.Count > 0 || waiting.Count > 0) table.AddChild(DiarySlip(desk, host, left, loose, waiting, entries));
	}

	private static Button DiaryStrap(string caption) {
		var button = new Button { Text = caption, CustomMinimumSize = new Vector2(0, 38) };
		StyleBoxFlat Strap(Color fill, float edge) => GigPanel(fill, new Color("c79a62", edge), 2, 9);
		button.AddThemeStyleboxOverride("normal", Strap(new Color("33130e"), .55f));
		button.AddThemeStyleboxOverride("disabled", Strap(new Color("33130e", .4f), .18f));
		foreach (string state in new[] { "hover", "pressed", "focus" }) button.AddThemeStyleboxOverride(state, Strap(new Color("5e2a1e"), 1f));
		button.AddThemeFontOverride("font", PaperTheme.SansBold);
		button.AddThemeFontSizeOverride("font_size", 14);
		button.AddThemeColorOverride("font_color", new Color("ecd6ad"));
		button.AddThemeColorOverride("font_disabled_color", new Color("ecd6ad", .35f));
		foreach (string state in new[] { "hover", "pressed", "focus" }) button.AddThemeColorOverride($"font_{state}_color", Colors.White);
		return button;
	}

	// ---- a page ------------------------------------------------------------------------------------------------------

	private Control DiaryPage(PlayerDesk desk, Node host, int leftDay, bool left, int today, List<BookEntry> lines, List<BookEntry> entries,
		Dictionary<int, string> ringed, System.Action<int> turn) {
		int day = left ? leftDay : leftDay + 1;
		var date = LocalSceneRoomService.Date(day);
		var page = new PanelContainer { Name = left ? "DiaryLeft" : "DiaryRight", CustomMinimumSize = new Vector2(DiaryPageWidth, DiaryPageHeight) };
		page.AddThemeStyleboxOverride("panel", DatebookPage.Make(left));
		var sheet = new VBoxContainer();
		sheet.AddThemeConstantOverride("separation", 8);
		page.AddChild(sheet);

		var head = new HBoxContainer { CustomMinimumSize = new Vector2(0, 156) };
		head.AddThemeConstantOverride("separation", 14);
		sheet.AddChild(head);
		var numeral = PosterLine(date.day.ToString(), PaperTheme.Lettering(LetteringStyle.Didone), 76, day == today ? RubberStamp.Red : Ink);
		numeral.AutowrapMode = TextServer.AutowrapMode.Off;
		numeral.CustomMinimumSize = new Vector2(96, 0);
		numeral.SizeFlagsVertical = SizeFlags.ShrinkBegin;
		head.AddChild(numeral);
		var printed = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		printed.AddThemeConstantOverride("separation", 1);
		head.AddChild(printed);
		printed.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
		printed.AddChild(PosterLine(date.DayName, PaperTheme.Lettering(LetteringStyle.Didone), 27, Ink, false));
		printed.AddChild(PosterLine($"{date.MonthName} {date.year}", PaperTheme.Serif, 17, DiaryPrint, false));
		if (day == today || day == today + 1) printed.AddChild(PosterLine(day == today ? "Today" : "Tomorrow", PaperTheme.SerifItalic, 17, RubberStamp.Red, false));
		if (PeriodHolidays.On(date) is { } holiday) printed.AddChild(PosterLine(holiday, PaperTheme.SerifBold, 16, RubberStamp.Red, false));
		// The left page prints this month and the right one the next, as a pocket diary does.
		var month = new GameDate(LocalSceneRoomService.Date(leftDay).year, LocalSceneRoomService.Date(leftDay).month, 1);
		head.AddChild(DiaryMonth(left ? month : month.AddDays(32) is var later ? new GameDate(later.year, later.month, 1) : month, leftDay, today, ringed, turn));
		sheet.AddChild(PosterRule(Ink, 3));

		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		sheet.AddChild(scroll);
		var hours = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		hours.AddThemeConstantOverride("separation", 0);
		var clear = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		clear.AddThemeConstantOverride("margin_right", 14);
		clear.AddChild(hours);
		scroll.AddChild(clear);

		static int? Start(BookEntry e) => e.Minute ?? (e.Kind == BookEntryKind.RecordTable ? e.SetupMinute : null);
		static int End(BookEntry e) => e.Kind == BookEntryKind.RecordTable ? e.EndMinute : (e.Minute ?? 0) + System.Math.Max(1, e.Hours) * 60;
		var untimed = lines.Where(e => Start(e) == null).ToList();
		var timed = lines.Where(e => Start(e) != null).ToList();
		Control first = null, visit = null;
		foreach (var e in untimed) {
			var note = DiaryWriting(desk, host, leftDay, e, entries, e.Window != "DUE BY");
			hours.AddChild(note);
			hours.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
			hours.AddChild(PosterRule(DiaryRule, 2));
			visit ??= note;
		}
		int from = System.Math.Min(DiaryFirstHour, timed.Select(e => Start(e).Value / 60).DefaultIfEmpty(DiaryFirstHour).Min());
		int to = System.Math.Max(DiaryLastHour, timed.Select(e => (End(e) - 1) / 60).DefaultIfEmpty(DiaryLastHour).Max());
		int nowHour = day == today ? desk.NowMinute / 60 : -1;
		for (int h = from; h <= to; h++) {
			var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 31) };
			row.AddThemeConstantOverride("separation", 0);
			hours.AddChild(row);
			var hour = PosterLine(h % 24 == 12 ? "Noon" : (h % 12 == 0 ? 12 : h % 12).ToString(), PaperTheme.SerifBold, h % 24 == 12 ? 14 : 16,
				h < nowHour ? new Color(DiaryPrint, .45f) : DiaryPrint, false);
			hour.AutowrapMode = TextServer.AutowrapMode.Off;
			hour.CustomMinimumSize = new Vector2(44, 0);
			row.AddChild(hour);
			var busy = timed.Where(e => Start(e).Value / 60 <= h && End(e) > h * 60).ToList();
			var gutter = new Control { CustomMinimumSize = new Vector2(16, 0) };
			if (busy.Count > 0) gutter = new DatebookHours { CustomMinimumSize = new Vector2(16, 0), MouseFilter = MouseFilterEnum.Ignore, Ink = new Color(CardPen, .8f),
				Starts = busy.All(e => Start(e).Value / 60 == h), Ends = busy.All(e => End(e) <= (h + 1) * 60) };
			row.AddChild(gutter);
			var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			column.AddThemeConstantOverride("separation", 4);
			row.AddChild(column);
			foreach (var e in timed.Where(e => Start(e).Value / 60 == h)) {
				var note = DiaryWriting(desk, host, leftDay, e, entries, true);
				column.AddChild(note);
				if (End(e) > (day == today ? desk.NowMinute : 0)) first ??= note;
			}
			if (h == nowHour) {
				var now = PosterLine($"{PlayerDesk.ClockText(desk.NowMinute)} now", PaperTheme.SerifItalic, 15, RubberStamp.Red, false);
				now.HorizontalAlignment = HorizontalAlignment.Right;
				now.AutowrapMode = TextServer.AutowrapMode.Off;
				if (column.GetChildCount() == 0) column.AddChild(now); else { row.AddChild(now); }
			}
			hours.AddChild(PosterRule(DiaryRule, 2));
		}
		// Open at the next appointment, however many visits are pencilled in above it.
		first ??= visit;
		if (first != null) GetTree().CreateTimer(.05).Timeout += () => { if (IsInstanceValid(first) && IsInstanceValid(scroll) && !first.IsQueuedForDeletion()) scroll.EnsureControlVisible(first); };
		var motto = PosterLine(left ? "Nobody reminds you. If it's written here, it's on you to be there." : "", PaperTheme.SerifItalic, 15, DiaryPrint);
		motto.AutowrapMode = TextServer.AutowrapMode.Off;
		sheet.AddChild(motto);
		return page;
	}

	/// <summary>The little printed month at the head of a page. Days with something written on them are ringed in pencil, and
	/// any day from today on opens at its page.</summary>
	private Control DiaryMonth(GameDate month, int leftDay, int today, Dictionary<int, string> ringed, System.Action<int> turn) {
		var plate = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
		plate.AddThemeConstantOverride("separation", 0);
		plate.AddChild(PosterLine(month.MonthName.ToUpperInvariant(), PaperTheme.SansBold, 13, DiaryPrint));
		var grid = new GridContainer { Columns = 7 };
		grid.AddThemeConstantOverride("h_separation", 0);
		grid.AddThemeConstantOverride("v_separation", 0);
		plate.AddChild(grid);
		foreach (char c in "SMTWTFS") grid.AddChild(PosterLine(c.ToString(), PaperTheme.SansBold, 12, new Color(DiaryPrint, .7f)));
		for (int i = 0; i < (int)month.DayOfWeek; i++) grid.AddChild(new Control());
		int start = LocalSceneRoomService.Day(month), days = System.DateTime.DaysInMonth(month.year, month.month);
		for (int i = 0; i < days; i++) {
			int day = start + i;
			bool open = day == leftDay || day == leftDay + 1, held = ringed.ContainsKey(day);
			var b = new Button { Text = (i + 1).ToString(), CustomMinimumSize = new Vector2(25, 19), Disabled = day < today,
				TooltipText = held ? ringed[day] : "", AccessibilityName = $"Open {LocalSceneRoomService.Date(day).ToHeadlineString()}" };
			b.SetMeta("diary_day", day);
			b.AddThemeFontOverride("font", open || held ? PaperTheme.SerifBold : PaperTheme.Serif);
			b.AddThemeFontSizeOverride("font_size", 14);
			foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) b.AddThemeColorOverride(key, day == today ? RubberStamp.Red : Ink);
			b.AddThemeColorOverride("font_disabled_color", new Color(DiaryPrint, .5f));
			StyleBoxFlat Wash(float alpha) => GigPanel(new Color(DiaryPrint, alpha), Colors.Transparent, 0);
			foreach (string state in new[] { "normal", "disabled" }) b.AddThemeStyleboxOverride(state, Wash(open ? .2f : 0f));
			foreach (string state in new[] { "hover", "pressed", "focus" }) b.AddThemeStyleboxOverride(state, Wash(.3f));
			if (held) b.Draw += () => b.DrawStyleBox(PenLineStyle.Make(GreasePencil.BluePencil, ring: true), new Rect2(Vector2.Zero, b.Size).Grow(1));
			b.Pressed += () => turn(day);
			grid.AddChild(b);
		}
		return plate;
	}

	// ---- the writing -------------------------------------------------------------------------------------------------

	/// <summary>An entry as he'd write it: the thing itself in his own hand, and the particulars under it.</summary>
	private static (string Written, List<string> Under) DiaryNote(BookEntry e) {
		var parts = e.What.Split(" · ", System.StringSplitOptions.TrimEntries);
		return (parts[0].Replace(". Pick a time.", "").TrimEnd('.'), parts.Skip(1).Select(Phrase.Capitalize).ToList());
	}

	private Control DiaryWriting(PlayerDesk desk, Node host, int leftDay, BookEntry e, List<BookEntry> entries, bool withActions) {
		var note = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		note.AddThemeConstantOverride("separation", 1);
		var (written, under) = DiaryNote(e);
		// A deadline's own page only says it's the last day. The rest is on the loose sheet, with what to do about it.
		string tag = !withActions ? "LAST DAY" : e.Window == "DUE BY" ? DueText(e, desk.SceneDay) : e.Kind == BookEntryKind.RecordTable ? null
			: e.Window ?? (e.Kind == BookEntryKind.HoldoutSet ? "THEIR SET" : null);
		if (tag != null) note.AddChild(PosterLine(tag, PaperTheme.TypedBold, 13, e.Window == "PENCILLED" ? GreasePencil.Graphite : RubberStamp.Red, false));
		var ink = PosterLine(written, PaperTheme.Lettering(LetteringStyle.Script), 24, e.Window == "PENCILLED" ? GreasePencil.Graphite : CardPen, false);
		note.AddChild(ink);
		if (e.Kind == BookEntryKind.CancelledScouting) ink.Draw += () => ink.DrawLine(new Vector2(0, 17), new Vector2(Mathf.Min(ink.Size.X,
			PaperTheme.Lettering(LetteringStyle.Script).GetStringSize(ink.Text, fontSize: 24).X), 15), RubberStamp.Red, 2.4f, true);
		if (withActions) {
			var facts = new List<string>();
			if (e.Minute is { } m) facts.Add($"{PlayerDesk.ClockText(m)}{(e.Hours > 0 ? $", {Plural.Of(e.Hours, "hour")}" : "")}");
			else if (e.Kind == BookEntryKind.RecordTable) facts.Add(e.Window.Replace("–", " to "));
			if (!string.IsNullOrEmpty(e.Place) && e.Kind != BookEntryKind.PickATime)
				facts.Add(Phrase.Capitalize(e.Place.StartsWith("at ") ? e.Place[3..] : e.Place));
			facts.AddRange(under);
			facts.AddRange(BookTravelText(desk, e, entries));
			if (facts.Count > 0) note.AddChild(PosterLine(string.Join(". ", facts.Select(f => f.TrimEnd('.'))) + ".", PaperTheme.Serif, 15, Ink, false));
			// A visit's words go beside it, so a day's worth of them fits on the page.
			if (e.Window == "PENCILLED") {
				var line = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				line.AddThemeConstantOverride("separation", 10);
				line.AddChild(note);
				DiaryActions(desk, host, leftDay, e, line);
				return line;
			}
			DiaryActions(desk, host, leftDay, e, note);
		}
		return note;
	}

	private static string DueText(BookEntry e, int today) {
		var d = LocalSceneRoomService.Date(e.Day);
		return "DUE BY " + (e.Day == today ? "TONIGHT" : e.Day == today + 1 ? "TOMORROW" : $"{d.DayName[..3]}, {d.ShortMonthName} {d.day}".ToUpperInvariant());
	}

	/// <summary>Something to do about it, as words with a pen line under them. A pointer or the keyboard rings them.</summary>
	private static Button DiaryWord(string caption) {
		var button = Btn(caption);
		button.MouseDefaultCursorShape = CursorShape.PointingHand;
		button.CustomMinimumSize = new Vector2(0, 28);
		button.AddThemeFontOverride("font", PaperTheme.SansBold);
		button.AddThemeFontSizeOverride("font_size", 14);
		foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) button.AddThemeColorOverride(key, CardPen);
		button.AddThemeStyleboxOverride("normal", PenLineStyle.Make(new Color(CardPen, .6f), left: 6));
		foreach (string state in new[] { "hover", "pressed", "focus" }) button.AddThemeStyleboxOverride(state, PenLineStyle.Make(CardPen, ring: true, left: 6));
		return button;
	}

	private void DiaryActions(PlayerDesk desk, Node host, int leftDay, BookEntry e, Container note) {
		Container row = note is HBoxContainer ? new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter } : new HFlowContainer();
		row.AddThemeConstantOverride("separation", 10);
		row.AddThemeConstantOverride("h_separation", 14);
		row.AddThemeConstantOverride("v_separation", 6);
		if (e.DestinationId != null) {
			bool local = e.CityId == desk.CurrentCityId;
			var open = DiaryWord(local ? "OPEN STOP" : "TRAVEL OPTIONS");
			open.SetMeta("book_destination", e.DestinationId);
			open.Pressed += () => {
				CloseDiary();
				void Navigate() {
					if (local) OpenSellingStop(e.DestinationId, e.RecordId);
					else {
						selectedDriveCityId = e.CityId;
						OpenStreet(StreetPage.Road);
					}
				}
				if (host is UIManager room) room.OpenDoorDestination(Navigate);
				else Navigate();
			};
			row.AddChild(open);
			if (e.Kind == BookEntryKind.PencilledErrand) {
				var crossOff = DiaryWord("CROSS OFF");
				crossOff.Pressed += () => {
					desk.CrossOffErrand(e.DestinationId);
					OpenDiaryAt(desk, host, leftDay);
				};
				row.AddChild(crossOff);
			}
		} else if (e.Kind == BookEntryKind.PickATime) {
			for (int i = 0; i < e.Offered.Count; i++) {
				int choice = i;
				var o = e.Offered[i];
				var d = LocalSceneRoomService.Date(o.Day);
				var pick = DiaryWord($"{d.DayName[..3]}, {d.ShortMonthName} {d.day}, {PlayerDesk.ClockText(o.Minute)}".ToUpperInvariant());
				pick.TooltipText = $"Write it in: {PlayerDesk.WhenText(o.Day, o.Minute)}. Free.";
				pick.SetMeta("book_time", true);
				pick.Pressed += () => {
					bool ok = desk.BookApproachStep(e.ArtistId, e.Step, choice, out string message);
					SayBookResult(host, message, ok);
					// Turn to the day it went down on.
					OpenDiaryAt(desk, host, ok ? o.Day : leftDay);
				};
				row.AddChild(pick);
			}
		} else if (e.CanGo) {
			// What going now costs, on the button: the hours spent waiting there before the start.
			int waitHours = (int)System.Math.Ceiling(System.Math.Max(0, (e.Minute ?? 0) - desk.NowMinute) / 60.0);
			var go = Primary(waitHours >= 1 ? $"GO THERE · WAIT {waitHours}h" : "GO THERE");
			go.TooltipText = waitHours >= 1
				? $"Go now and wait there for {PlayerDesk.ClockText(e.Minute ?? 0)}: about {waitHours}h of waiting, then {e.Hours}h. The hours before it are yours if you go later."
				: $"Go now. It starts at {PlayerDesk.ClockText(e.Minute ?? 0)} and takes {e.Hours}h.";
			go.Pressed += () => {
				CloseDiary();
				bool ok = desk.TakeApproachStep(e.ArtistId, e.Step, out string message, out var terms);
				if (terms != null) OpenVisitTerms(desk, terms);
				else SayBookResult(host, message, ok);
			};
			row.AddChild(go);
		}
		if (row.GetChildCount() > 0) note.AddChild(row); else row.Free();
	}

	/// <summary>The loose sheet by the book: whatever has no hour of its own.</summary>
	private Control DiarySlip(PlayerDesk desk, Node host, int leftDay, List<BookEntry> loose, List<string> waiting, List<BookEntry> entries) {
		var slip = new PanelContainer { Name = "DiarySlip", CustomMinimumSize = new Vector2(390, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		var paper = PaperStyleBox.Sheet(new Color("f2e3a6"), 22, 18, 12, new Color("a98d45"));
		paper.Burn = .4f;
		slip.AddThemeStyleboxOverride("panel", paper);
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		slip.AddChild(scroll);
		var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		margin.AddThemeConstantOverride("margin_right", 10);
		scroll.AddChild(margin);
		var list = new VBoxContainer();
		list.AddThemeConstantOverride("separation", 8);
		margin.AddChild(list);
		margin.MinimumSizeChanged += () => scroll.CustomMinimumSize = new Vector2(0, Mathf.Min(margin.GetCombinedMinimumSize().Y, 780));
		void Section(string title, IEnumerable<BookEntry> of) {
			var those = of.ToList();
			if (those.Count == 0) return;
			Head(title);
			foreach (var e in those) list.AddChild(DiaryWriting(desk, host, leftDay, e, entries, true));
		}
		void Head(string title) {
			if (list.GetChildCount() > 0) list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
			list.AddChild(PosterLine(title, PaperTheme.SansBold, 15, RubberStamp.Red, false));
			list.AddChild(PosterRule(new Color(RubberStamp.Red, .45f), 2));
		}
		Section("PICK A TIME", loose.Where(e => e.Kind == BookEntryKind.PickATime));
		Section("OWED", loose.Where(e => e.Window == "DUE BY"));
		Section("LEFT OVER", loose.Where(e => e.Kind != BookEntryKind.PickATime && e.Window != "DUE BY"));
		// What he's set in motion and is waiting to hear about. No times: he doesn't know when the phone will ring, only that
		// it might, and that it won't ring for him while he's out (PlayerDesk.Phone).
		if (waiting.Count > 0) {
			Head("WAITING ON");
			foreach (string w in waiting.Take(8)) list.AddChild(PosterLine(w, PaperTheme.Serif, 16, Ink, false));
			if (waiting.Count > 8) list.AddChild(PosterLine($"And {waiting.Count - 8} more.", PaperTheme.SerifItalic, 15, DiaryPrint, false));
			list.AddChild(PosterLine("Nobody picks up while you're out.", PaperTheme.SerifItalic, 15, DiaryPrint, false));
		}
		return slip;
	}

	/// <summary>What getting there takes, and what's in the way, a sentence each.</summary>
	private static List<string> BookTravelText(PlayerDesk desk, BookEntry entry, List<BookEntry> entries) {
		var said = new List<string>();
		if (entry.DestinationId == null) return said;
		var (min, max, cost, reachable) = desk.BookTrip(entry);
		var clock = TimeManager.Instance;
		string timing = min == max ? ClockDuration(max) : $"{ClockDuration(min)}–{ClockDuration(max)}";
		if (entry.Kind == BookEntryKind.RecordTable) {
			int trip = desk.LocalTravelMinutesTo(entry.DestinationId);
			int starts = System.Math.Max(entry.SetupMinute, desk.NowMinute + trip);
			int finishes = starts + max - trip;
			var clash = entries.FirstOrDefault(e => e.Day == entry.Day && e.Minute is int minute
				&& minute >= desk.NowMinute && minute < finishes && minute + e.Hours * 60 > starts);
			said.Add($"Allow {timing}");
			if (finishes > desk.NowMinute + clock.MinutesRemainingWithOvertime) said.Add("It runs past the hard stop");
			if (clash != null) said.Add($"It overlaps {DiaryNote(clash).Written}");
			return said;
		}
		string travel = entry.CityId == desk.CurrentCityId ? ""
			: $", {DistanceModel.GetCityById(entry.CityId)?.name} from {desk.CurrentCity?.name}";
		if (!reachable) { said.Add($"Outside your current travel range{travel}"); return said; }
		said.Add($"Allow {timing}{(cost > 0f ? $" and ${cost:N2} in travel costs" : "")}{travel}");
		if (entry.Kind == BookEntryKind.PencilledErrand && entry.Day > desk.SceneDay) return said;
		if (cost > desk.Label.cashReserves) { said.Add("You're short of the travel cash"); return said; }
		var next = entries.FirstOrDefault(e => e.Day == desk.SceneDay && e.Minute >= desk.NowMinute);
		int available = clock.MinutesRemainingWithOvertime;
		string before = "today’s hard stop";
		if (next?.Minute is int time && time - desk.NowMinute <= available) {
			available = time - desk.NowMinute;
			before = $"{PlayerDesk.ClockText(time)}: {DiaryNote(next).Written}";
		}
		if (available < min) said.Add($"It won’t fit before {before}");
		else if (available < max) said.Add($"It may run past {before}");
		return said;
	}

	private void SayBookResult(Node host, string message, bool ok) {
		if (host is UIManager room) room.ShowOfficeTimeMessage(message);
		else { Say(message, ok); Refresh(); }
	}
}
