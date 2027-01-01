using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class ChartUI : Control
{
	[ExportGroup("Configuration")]
	[Export] private Control chartPanel;
	[Export] private Label dateHeader;

	[ExportGroup("The 30 Slots")]
	[Export] private ChartEntryUI[] slots;

	[ExportGroup("Navigation")]
	[Export] private Button nextPageButton;
	[Export] private Button prevPageButton;
	[Export] private Button closeButton;

	[ExportGroup("Detail Panel")]
	[Export] private ChartDetailPanel detailPanel;

	private int currentPage = 0;
	private const int ITEMS_PER_PAGE = 30;

	// The trade sheet prints several lists; the tabs below the masthead choose which one is on the page.
	private TradeChartKind kind = TradeChartKind.Hot100;
	private string regionId;
	// --town-charts: the town whose survey is on the page, and its chips (rebuilt as the player learns of new towns).
	private string townId;
	private HBoxContainer townRow;
	private TradeChartView view = new();
	private readonly Dictionary<TradeChartKind, Button> tabButtons = new();
	private ChartManager subscribedManager;
	private readonly Dictionary<string, Button> regionButtons = new();
	private HBoxContainer regionRow;
	private Label titleLabel, noteLabel;

	private Label folio, legend, section;
	private ColorRect divider;
	private TradeChartKind? headingKind;
	private readonly List<ColorRect> heads = new();
	private static readonly Color PressInk = new("193448");

	public override void _Ready()
	{
		// The chart sheet is paper under the same lamp as the office: grain, scorched edges, a contact shadow.
		if (GetNodeOrNull<PanelContainer>("ChartPaper") is PanelContainer paper) {
			var sheet = PaperStyleBox.Sheet(new Color("f0e4c3"), 24, 20, 22, new Color("6a4c29"));
			sheet.BorderWidth = 2;
			paper.AddThemeStyleboxOverride("panel", sheet);
		}
		titleLabel = GetNodeOrNull<Label>("ChartTitle");
		ComposeSheet();
		BuildTabs();
		BuildRegionRow();
		BuildNoteLabel();
		if (nextPageButton != null) nextPageButton.Pressed += NextPage;
		if (prevPageButton != null) prevPageButton.Pressed += PrevPage;
		if (closeButton != null) closeButton.Pressed += CloseChart;
		if (detailPanel != null) {
			detailPanel.OnViewArtistClicked += HandleViewArtist;
			detailPanel.OnViewLabelClicked += HandleViewLabel;
		}

		ConnectChartManager();

		if (slots != null)
		{
			foreach (var slot in slots)
			{
				if (slot != null) slot.OnEntryClicked += HandleEntryClicked;
			}
		}
	}

	public override void _ExitTree()
	{
		if (detailPanel != null) {
			detailPanel.OnViewArtistClicked -= HandleViewArtist;
			detailPanel.OnViewLabelClicked -= HandleViewLabel;
		}
		DisconnectChartManager();

		if (slots != null)
		{
			foreach (var slot in slots)
			{
				if (slot != null) slot.OnEntryClicked -= HandleEntryClicked;
			}
		}
	}

	private void HandleViewArtist(RecordRuntimeData record) => UIManager.Instance?.OpenArtist(record?.baseRecord?.artistId);
	private void HandleViewLabel(RecordRuntimeData record) => UIManager.Instance?.OpenLabel(record?.baseRecord?.labelId);

	private void HandleEntryClicked(RecordRuntimeData record)
	{

		if (detailPanel != null && record != null)
		{
			// A genre or regional list is a ranking of its own: hand the card the row that was clicked so it speaks about this list's
			// place, not the record's Hot 100 position (which may be a different number, or none at all).
			TradeChartRow row = view.ListName == null ? null : view.Rows.FirstOrDefault(r => r.Record == record);
			if (kind == TradeChartKind.RegionalCounter && row != null) {
				var regional = TradeCharts.Build(TradeChartKind.Regional, regionId, TimeManager.Instance?.CurrentDate ?? GameDate.StartDate);
				var placing = regional.Rows.FirstOrDefault(candidate => candidate.Record == record);
				string main = placing == null ? "Outside the Regional Top 30" : $"#{placing.Rank} in the Regional Top 30";
				row = new TradeChartRow {
					Record = record, Rank = row.Rank, LastRank = row.LastRank, Evidence = $"{row.Evidence}\n{main}"
				};
			}
			detailPanel.Show(record, row, row == null ? null : view.ListName);
		}
		else
		{
			GD.PrintErr($"Cannot show detail! detailPanel assigned: {detailPanel != null}, record: {record != null}");
		}
	}

	public void OpenChart()
	{
		if (chartPanel == null)
		{
			// Assume this node IS the panel
			Visible = true;
			currentPage = 0;
			UpdateDisplay(null);
			return;
		}

		chartPanel.Visible = true;
		currentPage = 0;
		UpdateDisplay(null);
	}

	public void CloseChart()
	{
		if (chartPanel != null) chartPanel.Visible = false;
		else Visible = false;

		if (detailPanel != null && detailPanel.IsOpen)
			detailPanel.Close();
	}

	private void NextPage()
	{
		if ((currentPage + 1) * ITEMS_PER_PAGE < view.Rows.Count)
		{
			currentPage++;
			UpdateDisplay(null);
		}
	}

	private void PrevPage()
	{
		if (currentPage > 0)
		{
			currentPage--;
			UpdateDisplay(null);
		}
	}

	private void UpdateDisplay(List<RecordRuntimeData> chartData)
	{
		ConnectChartManager();
		bool isActive = chartPanel != null ? chartPanel.Visible : Visible;
		if (!isActive) return;

		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		if (regionId == null) regionId = ChartManager.Instance?.GetAllRegions().FirstOrDefault()?.regionId;
		if (kind == TradeChartKind.TownSurvey) RefreshTownRow();
		view = TradeCharts.Build(kind, kind == TradeChartKind.TownSurvey ? townId : regionId, today);
		int count = view.Rows.Count;
		int pages = Math.Max(1, (count + ITEMS_PER_PAGE - 1) / ITEMS_PER_PAGE);
		currentPage = Math.Clamp(currentPage, 0, pages - 1);

		// The chart is dated to the week-ending Saturday it was computed for, frozen until the next weekly
		// recompute -- not today's date, which would tick every day the panel is reopened.
		int startIndex = currentPage * ITEMS_PER_PAGE;
		int endRank = Math.Min(startIndex + ITEMS_PER_PAGE, count);
		bool regional = kind is TradeChartKind.Regional or TradeChartKind.RegionalCounter;
		bool alternate = view.ListName != null;
		titleLabel.Text = regional ? (kind == TradeChartKind.Regional ? "Regional Action" : "Counter Sales") :
			kind == TradeChartKind.Hot100 ? "Hot 100" : kind == TradeChartKind.TopLps ? "Top LPs" :
			kind == TradeChartKind.TownSurvey ? "Town Survey" : view.ListName;
		section.Text = regional ? ChartManager.Instance?.GetRegionById(regionId)?.regionName?.ToUpperInvariant() ?? "REGIONAL" :
			kind == TradeChartKind.TopLps ? "NATIONAL ALBUMS" :
			kind == TradeChartKind.TownSurvey ? DistanceModel.GetCityById(townId)?.name?.ToUpperInvariant() ?? "THE TOWNS" :
			kind == TradeChartKind.Breakouts ? "NOT YET ON THE HOT 100" : alternate ? "SINGLES BY SALES" : "NATIONAL SINGLES";
		dateHeader.Text = ChartManager.Instance?.ChartWeekEndingDate.ToLongString() ?? "";
		folio.Text = count == 0 ? "NO LISTINGS" : $"#{startIndex + 1}–{endRank}   /   {count}     •     PAGE {currentPage + 1} OF {pages}";
		legend.Text = regional ? $"Next issue at day-end, {today.AddDays(today.DaysUntilFriday).ToShortString()}    •    U.S. and U.S. PK show Hot 100 position and peak" :
			kind == TradeChartKind.TownSurvey ? "One town's own list     •     U.S. and U.S. PK show Hot 100 position and peak" :
			kind == TradeChartKind.Breakouts ? "Highest on any one town's list     •     None has reached the Hot 100" :
			alternate ? "Ranked by weekly sales     •     U.S. and U.S. PK show Hot 100 position and peak" :
			"●   Bullet     •     LAST   Previous issue     •     PEAK   Highest position     •     WKS   Weeks on chart";
		if (headingKind != kind) {
			foreach (var head in heads) {
				foreach (var child in head.GetChildren()) { head.RemoveChild(child); child.QueueFree(); }
				ChartEntryUI.Head(head, alternate, regional);
			}
			headingKind = kind;
		}
		if (noteLabel != null) {
			noteLabel.Text = view.Note ?? "NO RECORDS LISTED THIS WEEK.";
			noteLabel.Visible = count == 0;
		}
		divider.Visible = count > 0;

		for (int i = 0; i < slots.Length; i++)
		{
			int rowIndex = startIndex + i;

			if (rowIndex < count)
			{
				TradeChartRow row = view.Rows[rowIndex];
				slots[i].Visible = true;
				slots[i].Populate(row.Record, row.Rank, row.LastRank, alternate, regional, row.Mark);
			}
			else
			{
				slots[i].Clear();
			}
		}

		if (prevPageButton != null) prevPageButton.Disabled = currentPage <= 0;
		if (nextPageButton != null) nextPageButton.Disabled = (currentPage + 1) * ITEMS_PER_PAGE >= count;
		RefreshTabs();
	}

	public bool CloseRecord() {
		if (detailPanel?.IsOpen != true) return false;
		detailPanel.Close();
		return true;
	}

	private void ComposeSheet() {
		static void Place(Control control, float x, float y, float width, float height) {
			control.Scale = Vector2.One;
			control.Position = new(x, y);
			control.Size = new(width, height);
		}
		ColorRect Block(int x, int y, int w, int h, Color color) {
			var block = new ColorRect { Color = color, MouseFilter = MouseFilterEnum.Ignore };
			Place(block, x, y, w, h);
			AddChild(block);
			BehindRecordCard(block);
			return block;
		}
		Label Print(int x, int y, int w, int h, Font font, int size, Color ink, string text, HorizontalAlignment align = HorizontalAlignment.Left) {
			var print = ChartEntryUI.Field(this, x, y, w, h, font, size, ink, text, align);
			BehindRecordCard(print);
			return print;
		}
		Place(GetNode<Control>("ChartPaper"), 106, 20, 1708, 1040);
		Block(136, 37, 1648, 4, PressInk);
		Print(136, 37, 446, 98, PaperTheme.Lettering(LetteringStyle.Didone), 78, PressInk,
			System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(TradeCharts.TradeName.ToLowerInvariant()));
		Block(572, 51, 2, 72, PressInk);
		Place(titleLabel, 594, 47, 706, 82);
		titleLabel.AddThemeFontOverride("font", PaperTheme.Lettering(LetteringStyle.HeavySlab));
		titleLabel.AddThemeFontSizeOverride("font_size", 51);
		titleLabel.AddThemeColorOverride("font_color", PaperTheme.Oxblood);
		titleLabel.VerticalAlignment = VerticalAlignment.Center;
		section = Print(1302, 49, 348, 23, PaperTheme.SansBold, 15, PaperTheme.Oxblood, "", HorizontalAlignment.Right);
		Place(dateHeader, 1302, 90, 348, 34);
		dateHeader.HorizontalAlignment = HorizontalAlignment.Right;
		dateHeader.ClipText = true;
		dateHeader.AddThemeFontOverride("font", PaperTheme.SerifBold);
		dateHeader.AddThemeFontSizeOverride("font_size", 21);
		Print(1302, 73, 348, 18, PaperTheme.SansSemiBold, 12, PressInk, "WEEK ENDING", HorizontalAlignment.Right);
		for (int i = 0; i < 2; i++) {
			int x = 136 + 836 * i;
			heads.Add(Block(x, 184, 812, 32, PressInk));
			Place(GetNode<Control>(i == 0 ? "VBoxContainer" : "VBoxContainer2"), x, 216, 812, 705);
		}
		divider = Block(959, 184, 2, 737, new Color(PressInk, .55f));
		Block(136, 922, 1648, 3, PressInk);
		legend = Print(137, 928, 1050, 38, PaperTheme.SansSemiBold, 15, PressInk, "");
		folio = Print(1200, 928, 584, 38, PaperTheme.SansBold, 16, PressInk, "", HorizontalAlignment.Right);
		Print(136, 981, 950, 42, PaperTheme.SerifItalic, 19, PaperTheme.Fade, "Select a record for its chart history, artist and label.").Name = "ReadingGuide";
		void ButtonAt(Button button, string text, int x, int y, int w) {
			button.Text = text;
			TradePrint.ButtonStyle(button, PressInk, true);
			Place(button, x, y, w, 44);
		}
		ButtonAt(closeButton, "CLOSE  ×", 1681, 65, 103);
		ButtonAt(prevPageButton, "‹   PREVIOUS", 1486, 979, 142);
		ButtonAt(nextPageButton, "NEXT   ›", 1642, 979, 142);
	}

	private void BuildTabs() {
		var strip = new HBoxContainer { Name = "TradeTabs", Position = new(136, 134), Size = new(1648, 45) };
		strip.AddThemeConstantOverride("separation", 2);
		AddChild(strip);
		BehindRecordCard(strip);
		foreach (TradeChartKind each in Enum.GetValues<TradeChartKind>()) {
			var tab = new Button { Text = TradeCharts.TabName(each), SizeFlagsHorizontal = SizeFlags.ExpandFill,
				Visible = TownSales.Enabled || each is not (TradeChartKind.TownSurvey or TradeChartKind.Breakouts) };
			tab.Pressed += () => SelectKind(each);
			strip.AddChild(tab);
			tabButtons[each] = tab;
		}
	}

	private void RefreshTabs() {
		foreach (var pair in tabButtons)
			TradePrint.ButtonStyle(pair.Value, PaperTheme.Oxblood, pair.Key == kind);
		GetNode<Control>("ReadingGuide").Visible = kind is not (TradeChartKind.Regional or TradeChartKind.RegionalCounter or TradeChartKind.TownSurvey);
		if (regionRow != null) regionRow.Visible = kind is TradeChartKind.Regional or TradeChartKind.RegionalCounter;
		if (townRow != null) townRow.Visible = kind == TradeChartKind.TownSurvey;
		foreach (var pair in regionButtons)
		{
			bool open = pair.Key == regionId;
			Button chip = pair.Value;
			var box = new StyleBoxFlat {
				BgColor = open ? PressInk : new Color("e4d6b0"),
				BorderColor = new Color("6a4c29"), CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5,
				BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
				ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 5, ContentMarginBottom = 5
			};
			foreach (string state in new[] { "normal", "pressed", "disabled", "focus", "hover" }) chip.AddThemeStyleboxOverride(state, box);
			foreach (string name in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
				chip.AddThemeColorOverride(name, open ? new Color("f6ecd0") : PaperTheme.Ink);
		}
	}

	/// <summary>The towns whose survey the player can read, as chips where the market chips sit.</summary>
	private void RefreshTownRow()
	{
		List<string> towns = PlayerDesk.Instance?.ReadableTowns() ?? new List<string>();
		if (!towns.Contains(townId)) townId = towns.FirstOrDefault();
		if (townRow != null) { RemoveChild(townRow); townRow.QueueFree(); }
		townRow = new HBoxContainer { Name = "TownRow", Position = new Vector2(136f, 982f) };
		townRow.AddThemeConstantOverride("separation", 8);
		AddChild(townRow);
		BehindRecordCard(townRow);
		foreach (string town in towns)
		{
			string id = town;
			var chip = new Button { Text = DistanceModel.GetCityById(id)?.name ?? id, FocusMode = FocusModeEnum.None,
				MouseDefaultCursorShape = CursorShape.PointingHand };
			StyleChip(chip, id == townId);
			chip.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
			chip.AddThemeFontSizeOverride("font_size", 13);
			chip.Pressed += () => { townId = id; currentPage = 0; UpdateDisplay(null); };
			townRow.AddChild(chip);
		}
	}

	private static void StyleChip(Button chip, bool open)
	{
		var box = new StyleBoxFlat {
			BgColor = open ? PressInk : new Color("e4d6b0"),
			BorderColor = new Color("6a4c29"), CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5,
			BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
			ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 5, ContentMarginBottom = 5
		};
		foreach (string state in new[] { "normal", "pressed", "disabled", "focus", "hover" }) chip.AddThemeStyleboxOverride(state, box);
		foreach (string name in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
			chip.AddThemeColorOverride(name, open ? new Color("f6ecd0") : PaperTheme.Ink);
	}

	private void BuildRegionRow()
	{
		regionRow = new HBoxContainer { Name = "RegionRow", Position = new Vector2(136f, 982f), Visible = false };
		regionRow.AddThemeConstantOverride("separation", 8);
		AddChild(regionRow);
		BehindRecordCard(regionRow);
		var heading = new Label { Text = "MARKET:", VerticalAlignment = VerticalAlignment.Center };
		heading.AddThemeFontOverride("font", PaperTheme.SansBold);
		heading.AddThemeFontSizeOverride("font_size", 13);
		heading.AddThemeColorOverride("font_color", PaperTheme.Rust);
		regionRow.AddChild(heading);
	}

	private void DisconnectChartManager()
	{
		if (subscribedManager == null) return;
		subscribedManager.OnChartCalculated -= UpdateDisplay;
		subscribedManager.OnAlbumChartCalculated -= UpdateDisplay;
		subscribedManager = null;
	}

	private void ConnectChartManager()
	{
		if (subscribedManager != ChartManager.Instance) {
			DisconnectChartManager();
			subscribedManager = ChartManager.Instance;
			if (subscribedManager == null) return;
			subscribedManager.OnChartCalculated += UpdateDisplay;
			subscribedManager.OnAlbumChartCalculated += UpdateDisplay;
		}
		if (subscribedManager == null || regionButtons.Count > 0) return;
		foreach (MarketRegion region in subscribedManager.GetAllRegions())
		{
			string id = region.regionId;
			var chip = new Button { Text = region.regionName, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
			chip.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
			chip.AddThemeFontSizeOverride("font_size", 13);
			chip.Pressed += () => { regionId = id; currentPage = 0; UpdateDisplay(null); };
			regionRow.AddChild(chip);
			regionButtons[id] = chip;
		}
	}

	private void BuildNoteLabel()
	{
		noteLabel = new Label {
			Name = "TradeNote", Position = new Vector2(136f, 480f), Size = new Vector2(1648f, 90f), Visible = false,
			HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
		};
		noteLabel.AddThemeFontOverride("font", PaperTheme.SerifItalic);
		noteLabel.AddThemeFontSizeOverride("font_size", 20);
		noteLabel.AddThemeColorOverride("font_color", PaperTheme.Fade);
		AddChild(noteLabel);
		BehindRecordCard(noteLabel);
	}

	/// <summary>Anything added to the sheet after the scene was built lands above the record card in the draw order, so the market
	/// chips printed over it. Slot a control in just under the card instead.</summary>
	private void BehindRecordCard(Control control)
	{
		if (detailPanel != null && detailPanel.GetParent() == control.GetParent())
			MoveChild(control, detailPanel.GetIndex());
	}

	private void SelectKind(TradeChartKind next)
	{
		if (next == kind) return;
		kind = next;
		currentPage = 0;
		if (detailPanel != null && detailPanel.IsOpen) detailPanel.Close();
		UpdateDisplay(null);
	}
}
