using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The office notebook previews the next record and the player's current desk reminders.</summary>
public partial class RecordJacketWidget : VBoxContainer {
	private static readonly string[] JacketStages = { "SONGS", "TAKES", "MASTER", "PRESS", "SHIP" };
	private static readonly string[] JacketStageNames = { "Songs", "Takes", "Master", "Pressing", "Ship date" };
	public const float JacketWidth = 398f;

	private static readonly Color Cream = new("f3e6c8");
	private static readonly Color Brass = new("c1a470");
	private static readonly Color Ink = PaperTheme.Ink;
	private static readonly Color Faded = PaperTheme.Fade;
	private static readonly Color Red = PaperTheme.Oxblood;

	private readonly LabelCrest crest;
	private readonly Label count, arrow, deadline, title, stageName, artist, ticker;
	private readonly Label yearGoal, firstSingle, nextAction, fatigueMorning;
	private readonly PanelContainer countPlate, page;
	private readonly Button header, record;
	private readonly Control recordProgress;
	private readonly ColorRect[] stageBars = new ColorRect[JacketStages.Length];

	public event Action CatalogRequested;
	public event Action FilesRequested;

	private sealed class JacketEntry {
		public string Title, Artist, Detail, NowTip, Tooltip;
		public int Stage;
		public int SortDays = int.MaxValue;
	}

	public RecordJacketWidget() {
		MouseFilter = MouseFilterEnum.Ignore;
		CustomMinimumSize = new Vector2(JacketWidth, 0);
		AddThemeConstantOverride("separation", 0);

		header = NotebookButton(new Color("30251b"), new Color("513c2a"), new Color("755b3b"));
		header.Name = "RecordsToggle";
		header.Text = "Records";
		foreach (string state in new[] { "color", "hover_color", "pressed_color", "focus_color", "hover_pressed_color" })
			header.AddThemeColorOverride("font_" + state, Colors.Transparent);
		header.CustomMinimumSize = new Vector2(0, 55);
		AddChild(header);
		var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		heading.AddThemeConstantOverride("separation", 10);
		Inset(header, heading, 16, 0, 16, 0);
		crest = new LabelCrest();
		heading.AddChild(crest);
		var caption = Line("R E C O R D S", PaperTheme.SansBold, 18, Cream);
		caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		caption.VerticalAlignment = VerticalAlignment.Center;
		heading.AddChild(caption);
		countPlate = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		countPlate.AddThemeStyleboxOverride("panel", Surface(new Color("532b22"), new Color("a45946"), 6, 2));
		count = Line("", PaperTheme.TypedBold, 13, Cream);
		countPlate.AddChild(count);
		heading.AddChild(countPlate);
		arrow = Line("", PaperTheme.Sans, 15, Brass);
		arrow.VerticalAlignment = VerticalAlignment.Center;
		heading.AddChild(arrow);

		var paperMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		paperMargin.AddThemeConstantOverride("margin_left", 7);
		paperMargin.AddThemeConstantOverride("margin_right", 7);
		AddChild(paperMargin);
		page = new PanelContainer { Name = "RecordsPage", MouseFilter = MouseFilterEnum.Ignore };
		var paper = PaperStyleBox.Sheet(new Color("eee4cc"), 22, 22);
		paper.ContentMarginTop = 23;
		paper.ContentMarginBottom = 14;
		paper.ContentMarginLeft = 31;
		paper.ContentMarginRight = 16;
		paper.RuleSpacing = 24;
		paper.HeaderRule = 5;
		paper.Border = new Color("aa9874");
		page.AddThemeStyleboxOverride("panel", paper);
		var sheets = new NotebookPages(page) { Name = "NotebookPages" };
		paperMargin.AddChild(sheets);
		var binding = new NotebookBinding { ZIndex = 1, MouseFilter = MouseFilterEnum.Ignore };
		paperMargin.AddChild(binding);

		var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		content.AddThemeConstantOverride("separation", 7);
		page.AddChild(content);
		var section = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		var inWorks = Line("IN THE WORKS", PaperTheme.SansBold, 12, Faded);
		inWorks.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		section.AddChild(inWorks);
		deadline = Line("", PaperTheme.TypedBold, 13, Faded);
		section.AddChild(deadline);
		content.AddChild(section);

		record = NotebookButton(new Color("f7efdc"), new Color("fff6e2"), new Color("c3b394"));
		record.Name = "OpenCatalog";
		record.AccessibilityName = "Open Catalog";
		record.Pressed += () => CatalogRequested?.Invoke();
		content.AddChild(record);
		var card = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		card.AddThemeConstantOverride("separation", 3);
		Inset(record, card, 12, 8, 11, 8);
		var recordHeading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		title = Line("", PaperTheme.SerifBold, 17, Ink);
		title.ClipText = true;
		title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		recordHeading.AddChild(title);
		stageName = Line("", PaperTheme.TypedBold, 13, Red);
		stageName.VerticalAlignment = VerticalAlignment.Center;
		recordHeading.AddChild(stageName);
		card.AddChild(recordHeading);
		artist = Line("", PaperTheme.Typed, 14, Faded);
		artist.ClipText = true;
		artist.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		card.AddChild(artist);
		var steps = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		steps.AddThemeConstantOverride("separation", 3);
		for (int i = 0; i < JacketStages.Length; i++) {
			var step = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
			step.AddThemeConstantOverride("separation", 2);
			stageBars[i] = new ColorRect { CustomMinimumSize = new Vector2(0, 7), MouseFilter = MouseFilterEnum.Ignore };
			step.AddChild(stageBars[i]);
			step.AddChild(Line(JacketStages[i], PaperTheme.Typed, 11, Faded));
			steps.AddChild(step);
		}
		card.AddChild(steps);
		recordProgress = steps;
		card.MinimumSizeChanged += () => record.CustomMinimumSize = new Vector2(0, card.GetCombinedMinimumSize().Y + 16);

		content.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
		var remindersHeader = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		var reminders = Line("DESK REMINDERS", PaperTheme.SansBold, 12, Faded);
		reminders.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		reminders.VerticalAlignment = VerticalAlignment.Center;
		remindersHeader.AddChild(reminders);
		content.AddChild(remindersHeader);

		var files = NotebookButton(new Color("423123"), new Color("634530"), new Color("9f8059"));
		files.Name = "DeskBtn";
		files.Text = "OPEN THE FILES";
		files.TooltipText = "Roster, catalog, distribution and books.";
		files.AddThemeFontOverride("font", PaperTheme.TypedBold);
		files.AddThemeFontSizeOverride("font_size", 14);
		files.AddThemeColorOverride("font_color", Cream);
		files.AddThemeColorOverride("font_hover_color", Cream);
		files.AddThemeColorOverride("font_focus_color", Cream);
		files.AddThemeColorOverride("font_pressed_color", Cream);
		files.CustomMinimumSize = new Vector2(146, 29);
		files.Pressed += () => FilesRequested?.Invoke();
		remindersHeader.AddChild(files);

		yearGoal = Reminder(content, Ink);
		firstSingle = Reminder(content, Ink);
		nextAction = Reminder(content, Red);
		fatigueMorning = PlayerDeskPanel.TimeMorningLabel();
		content.AddChild(fatigueMorning);
		content.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
		ticker = Line("", PaperTheme.Typed, 13, Faded);
		ticker.ClipText = true;
		ticker.MouseFilter = MouseFilterEnum.Stop;
		ticker.MouseDefaultCursorShape = CursorShape.PointingHand;
		ticker.GuiInput += input => {
			if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || PaperModal.IsOpen) return;
			ticker.AcceptEvent();
			var note = PaperModal.Open(this, "OFFICE LOG");
			note.AddText(ticker.Text);
			note.AddButton("CLOSE", null);
		};
		ticker.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		content.AddChild(ticker);

		header.ToggleMode = true;
		arrow.Text = "▾";
		header.TooltipText = "Collapse the Records notebook";
		header.Toggled += collapsed => {
			arrow.Text = collapsed ? "▸" : "▾";
			header.TooltipText = collapsed ? "Expand the Records notebook" : "Collapse the Records notebook";
			sheets.Swing(!collapsed);
		};
		sheets.VisibilityChanged += ResetSize;
	}

	public void Refresh(PlayerDesk desk, TimeManager clock, string next) {
		crest.Set(LabelBrand.For(desk.Label), desk.Label.labelName, 28, LabelCrest.Mode.Disc45);
		GameDate today = clock?.CurrentDate ?? GameDate.StartDate;
		List<JacketEntry> entries = JacketEntries(desk, today);
		count.Text = $"{entries.Count} IN WORKS";
		((StyleBoxFlat)countPlate.GetThemeStylebox("panel")).BgColor = entries.Count > 0 ? new Color("532b22") : new Color("3a3026");
		JacketEntry entry = entries.FirstOrDefault();
		deadline.Text = entry?.Detail.ToUpperInvariant() ?? "";
		title.Text = entry == null ? "No records in the works" : entry.Title;
		stageName.Text = entry == null ? "" : JacketStageNames[entry.Stage].ToUpperInvariant();
		artist.Text = entry == null ? "Book studio time to get started." : entry.Artist;
		recordProgress.Visible = entry != null;
		record.TooltipText = entry == null ? "Open the Catalog." : entry.Tooltip +
			(entry.NowTip != null ? "\n" + entry.NowTip : "") + "\nClick to open the Catalog.";
		if (entries.Count > 1)
			record.TooltipText += "\n\nAlso in the works\n" + string.Join("\n", entries.Skip(1).Select(other => other.Tooltip));
		if (entry != null)
			for (int i = 0; i < JacketStages.Length; i++)
				stageBars[i].Color = i < entry.Stage ? Ink : i == entry.Stage ? Red : new Color("d5c9af");
		yearGoal.Visible = desk.Lien != null;
		if (yearGoal.Visible) yearGoal.Text = $"THIS YEAR  ·  {(desk.Connie != null && desk.Lien.Holder == PlayerDesk.LienHolder.Sawyer ? desk.ConnieAsk().What : desk.LienShow().What)}";
		firstSingle.Visible = desk.FirstWeekCurrent != null;
		firstSingle.Text = desk.Label.CurrentRosterSize > 0 ? "FIRST SINGLE  ·  Cut two sides and get a record out."
			: "FIRST SINGLE  ·  Sign an act and get a record out.";
		nextAction.Visible = !string.IsNullOrEmpty(next);
		nextAction.Text = $"TODAY  ·  {next}";
		PlayerDeskPanel.SetTimeMorning(fatigueMorning, desk);
		ticker.Text = desk.Log.FirstOrDefault() ?? "No office news yet.";
		ticker.TooltipText = ticker.Text;
	}

	private static Button NotebookButton(Color fill, Color hover, Color edge) {
		var button = new Button { MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeStyleboxOverride("normal", Surface(fill, edge));
		button.AddThemeStyleboxOverride("hover", Surface(hover, edge));
		button.AddThemeStyleboxOverride("pressed", Surface(fill.Darkened(.12f), edge));
		button.AddThemeStyleboxOverride("hover_pressed", Surface(hover, edge));
		var focus = Surface(Colors.Transparent, Brass);
		focus.SetBorderWidthAll(2);
		button.AddThemeStyleboxOverride("focus", focus);
		return button;
	}

	private static StyleBoxFlat Surface(Color fill, Color edge, int horizontal = 0, int vertical = 0) {
		var style = new StyleBoxFlat {
			BgColor = fill, BorderColor = edge, ContentMarginLeft = horizontal, ContentMarginRight = horizontal,
			ContentMarginTop = vertical, ContentMarginBottom = vertical
		};
		style.SetBorderWidthAll(1);
		style.SetCornerRadiusAll(3);
		return style;
	}

	private static void Inset(Control parent, Control child, float left, float top, float right, float bottom) {
		parent.AddChild(child);
		child.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		child.OffsetLeft = left;
		child.OffsetTop = top;
		child.OffsetRight = -right;
		child.OffsetBottom = -bottom;
	}

	private static Label Line(string text, Font font, int size, Color color) {
		var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	private static Label Reminder(VBoxContainer parent, Color color) {
		Label label = Line("", PaperTheme.Typed, 15, color);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		parent.AddChild(label);
		return label;
	}


	/// <summary>One entry per record in the works, nearest to shipping first. A record with a plant order is
	/// in PRESSING until the vinyl lands; after that it waits in SHIP DATE until it goes out, and then it
	/// leaves the jacket (the Catalog's "In the market" takes over).</summary>
	private static List<JacketEntry> JacketEntries(PlayerDesk desk, GameDate today) {
		var entries = new List<JacketEntry>();

		foreach (SimulatedArtist artist in desk.Label.roster)
			foreach (PlayerDesk.CoverRehearsal work in desk.RehearsalsFor(artist.artistId)) {
				int days = DaysFrom(today, work.ReadyDate);
				entries.Add(new JacketEntry {
					Title = work.Title, Artist = artist.stageName, Stage = 0, SortDays = days,
					Detail = $"ready {ShortDay(work.ReadyDate)} ({days}d)",
					Tooltip = $"\"{work.Title}\" for {artist.stageName}: {(work.IsCommission ? "commissioned, due" : "being learned, ready")} {work.ReadyDate.ToHeadlineString()}."
				});
			}

		if (desk.Session != null) {
			string act = ArtistManager.Instance?.GetArtist(desk.Session.ArtistId)?.stageName ?? "The act";
			int songs = desk.Session.Cuts.Count;
			entries.Add(new JacketEntry {
				Title = "Studio session", Artist = act, Stage = 1, Detail = "pick takes",
				Tooltip = $"{act}: {songs} {(songs == 1 ? "song" : "songs")} in the can. Keep a take for each and print the masters."
			});
		}

		var bSides = new HashSet<PlayerDesk.Master>(desk.Planned.Where(item => item.BSide != null).Select(item => item.BSide));
		foreach (PlayerDesk.Master master in desk.Masters.Where(item => !item.Released && !bSides.Contains(item))) {
			string id = master.Record?.recordId;
			if (string.IsNullOrEmpty(id)) continue;
			PlayerDesk.PlannedRelease single = desk.Planned.FirstOrDefault(item => item.Master == master);
			PlayerDesk.PressOrder order = desk.PressingOrderFor(id);
			bool pressed = order == null && (desk.StockFor(id)?.TotalPressed ?? 0) > 0;
			string ships = single?.Dated == true ? $"ships {single.Date.ToHeadlineString()} ({DaysFrom(today, single.Date)}d)" : null;
			string shipsShort = single?.Dated == true ? $"ships {ShortDay(single.Date)} ({DaysFrom(today, single.Date)}d)" : null;
			string by = master.Record.artistName;
			var entry = new JacketEntry {
				Title = master.SongTitle, Artist = by + (single != null ? $" · {desk.Label.labelName} · 45 RPM" : "")
			};

			if (single == null) {
				entry.Stage = 2;
				entry.Detail = "assemble a single";
				entry.Tooltip = $"\"{master.SongTitle}\" by {by}: master cut {master.Cut.ToHeadlineString()}. Pair it into a 45 in the Catalog.";
			} else if (order != null) {
				bool late = order.LateOn(today);
				int days = Math.Max(0, DaysFrom(today, order.ShownArrives));
				entry.Stage = 3;
				entry.SortDays = days;
				entry.Detail = late ? "late from the plant" : $"lands {ShortDay(order.ShownArrives)} ({days}d)";
				(string step, GameDate ends) = PlayerDeskPanel.PipelinePressStep(order, today);
				int stepDays = DaysFrom(today, ends);
				entry.NowTip = late ? $"The run {order.DueLine(today)}." : $"{step} — {(stepDays == 0 ? "done today" : $"done in {stepDays}d")} ({ShortDay(ends)})";
				entry.Tooltip = $"\"{master.SongTitle}\" by {by}: on order, {(late ? order.DueLine(today) : $"vinyl lands {order.ShownArrives.ToHeadlineString()}")}." + (ships != null ? $" Then {ships}." : " No ship date set yet.");
			} else if (pressed) {
				entry.Stage = 4;
				entry.SortDays = single.Dated ? DaysFrom(today, single.Date) : int.MaxValue;
				entry.Detail = shipsShort ?? "set a date";
				entry.Tooltip = $"\"{master.SongTitle}\" by {by}: pressed and in the office. " + (ships != null ? $"It {ships}." : "Set its release date in the Catalog.");
			} else {
				entry.Stage = 3;
				entry.Detail = "not ordered yet";
				entry.Tooltip = $"\"{master.SongTitle}\" by {by}: assembled. Order a pressing in the Catalog" + (ships != null ? $"; it is dated to ship {single.Date.ToHeadlineString()}." : ".");
			}
			entries.Add(entry);
		}

		return entries.OrderByDescending(item => item.Stage).ThenBy(item => item.SortDays).ToList();
	}

	private static string ShortDay(GameDate date) => $"{date.ShortMonthName} {date.day}";

	private static int DaysFrom(GameDate today, GameDate date) =>
		Math.Max(0, (new DateTime(date.year, date.month, date.day) - new DateTime(today.year, today.month, today.day)).Days);
}

public partial class NotebookBinding : Control {
	public override void _Ready() => Resized += QueueRedraw;

	public override void _Draw() {
		var wire = new StyleBoxFlat { DrawCenter = false };
		wire.SetCornerRadiusAll(7);
		wire.SetBorderWidthAll(2);
		for (int i = 0; i < 5; i++) {
			float x = Mathf.Lerp(30, Size.X - 30, i / 4f);
			wire.BorderColor = new Color("262019");
			DrawStyleBox(wire, new Rect2(x - 5, -9, 12, 26));
			wire.BorderColor = new Color("d5c7ab");
			DrawStyleBox(wire, new Rect2(x - 6, -10, 11, 25));
		}
	}
}
