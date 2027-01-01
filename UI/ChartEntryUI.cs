using Godot;

public partial class ChartEntryUI : Control
{
	public System.Action<RecordRuntimeData> OnEntryClicked;
	private RecordRuntimeData record;
	private Label rank, last, movement, title, artist, imprint, peak, weeks;
	private LabelBrand brand;
	private string labelName;
	private bool hover;
	private static readonly Color Navy = new("193448"), Red = new("9c3024"), Green = new("316045");

	// Shared column geometry for both halves of the spread and their running heads.
	internal static Label Field(Control parent, float x, float y, float width, float height, Font font, int size,
		Color ink, string text = "", HorizontalAlignment align = HorizontalAlignment.Center) {
		var field = new Label {
			Position = new(x, y), Size = new(width, height), Text = text, ClipText = true,
			HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore
		};
		field.AddThemeFontOverride("font", font);
		field.AddThemeFontSizeOverride("font_size", size);
		field.AddThemeColorOverride("font_color", ink);
		parent.AddChild(field);
		return field;
	}

	internal static void Head(Control parent, bool alternate, bool regional) {
		void Caption(int x, int width, string text, bool left = false) =>
			Field(parent, x, 0, width, 32, PaperTheme.SansBold, 13, PaperTheme.PaperLight, text,
				left ? HorizontalAlignment.Left : HorizontalAlignment.Center);
		Caption(0, 54, "THIS");
		if (!regional) {
			Caption(54, 52, "LAST");
			Caption(106, 64, "MOVE");
		}
		Caption(regional ? 66 : 182, 330, "TITLE  /  ARTIST", true);
		Caption(528, 160, "RECORD LABEL", true);
		Caption(698, 56, alternate ? "U.S." : "PEAK");
		Caption(754, 58, alternate ? "U.S. PK" : "WKS");
	}

	public override void _Ready() {
		MouseFilter = MouseFilterEnum.Stop;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		MouseEntered += () => { hover = true; QueueRedraw(); };
		MouseExited += () => { hover = false; QueueRedraw(); };
		rank = Field(this, 0, 0, 54, 47, PaperTheme.SerifBold, 26, Navy);
		last = Field(this, 54, 0, 52, 47, PaperTheme.SansSemiBold, 18, PaperTheme.Fade);
		movement = Field(this, 106, 0, 64, 47, PaperTheme.SansBold, 15, Navy);
		title = Field(this, 182, 0, 333, 25, PaperTheme.SansBold, 18, PaperTheme.Ink, "", HorizontalAlignment.Left);
		artist = Field(this, 182, 22, 333, 23, PaperTheme.SerifItalic, 17, Navy, "", HorizontalAlignment.Left);
		imprint = Field(this, 559, 0, 132, 47, PaperTheme.SansSemiBold, 15, PaperTheme.Ink, "", HorizontalAlignment.Left);
		peak = Field(this, 698, 0, 56, 47, PaperTheme.SansBold, 17, Navy);
		weeks = Field(this, 754, 0, 58, 47, PaperTheme.SansSemiBold, 17, PaperTheme.Fade);
	}

	public override void _Draw() {
		if (record?.baseRecord == null) return;
		if (record.baseRecord.isPlayerOwned || hover)
			DrawRect(new Rect2(Vector2.Zero, Size), new Color(PaperTheme.Highlighter, hover ? .65f : .42f));
		if (top) DrawRect(new Rect2(0, 0, 54, 47), Red);
		else if (bullet) DrawCircle(new Vector2(27, 23.5f), 20, Navy, true, -1, true);
		else DrawRect(new Rect2(0, 0, 54, 47), new Color(Navy, .07f));
		foreach (int x in new[] { 54, 170, 698, 754 }) {
			if (x == 170 && !last.Visible) continue;
			DrawLine(new(x, 0), new(x, 47), new Color(Navy, .19f));
		}
		DrawLine(new(0, 46.5f), new(Size.X, 46.5f), new Color(Navy, majorRule ? .75f : .32f), majorRule ? 2 : 1);
		if (brand != null) LabelCrest.DrawCrest(this, new Rect2(526, 10, 27, 27), brand, labelName);
	}

	public override void _GuiInput(InputEvent input) {
		if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && record != null) {
			AcceptEvent();
			OnEntryClicked?.Invoke(record);
		}
	}

	private bool top, bullet, majorRule;
	public void Populate(RecordRuntimeData item) => Populate(item, item.currentPosition, item.lastWeekPosition, false);

	public void Populate(RecordRuntimeData item, int place, int previous, bool alternate, bool regional = false, string mark = null) {
		if (item?.baseRecord == null) { Clear(); return; }
		Visible = true;
		record = item;
		var release = item.baseRecord;
		top = place == 1;
		majorRule = place % 5 == 0;
		bullet = item.isBullet && !alternate;
		rank.Text = place.ToString();
		rank.AddThemeColorOverride("font_color", top || bullet ? PaperTheme.PaperLight : Navy);
		last.Visible = movement.Visible = !regional;
		foreach (var line in new[] { title, artist }) {
			line.OffsetLeft = regional ? 66 : 182;
			line.OffsetRight = 515;
		}
		last.Text = previous > 0 ? previous.ToString() : "—";
		int delta = previous - place;
		movement.Text = previous < 0 ? "" : previous == 0 ? "NEW" : delta > 0 ? $"▲ {delta}" : delta < 0 ? $"▼ {-delta}" : "—";
		movement.AddThemeColorOverride("font_color", previous <= 0 || delta == 0 ? Navy : delta > 0 ? Green : Red);
		title.Text = release.title;
		// A breakout's town leads the artist line; a town list marks its local acts on the label.
		artist.Text = mark is null or "YOURS" or "LOCAL" ? release.artistName : $"{mark} · {release.artistName}";
		static string Figure(int n) => n > 0 ? n.ToString() : "—";
		peak.Text = Figure(alternate ? item.currentPosition : item.peakPosition);
		weeks.Text = Figure(alternate ? item.peakPosition : item.weeksOnChart);
		var owner = TradePrint.LabelFor(release.labelId);
		labelName = owner?.labelName ?? "Independent";
		brand = owner == null ? null : LabelBrand.For(owner);
		imprint.Text = labelName.EndsWith(" Records", System.StringComparison.OrdinalIgnoreCase) &&
			PaperTheme.SansSemiBold.GetStringSize(labelName, HorizontalAlignment.Left, -1, 15).X > imprint.Size.X ? labelName[..^8] : labelName;
		if (mark == "LOCAL") imprint.Text = "LOCAL · " + imprint.Text;
		TooltipText = $"{title.Text}\n{artist.Text}  ·  {labelName}" + (mark == "LOCAL" ? "\nA local record" : "") + (release.isPlayerOwned ? "\nYour release" : "");
		QueueRedraw();
	}

	public void Clear() {
		record = null;
		brand = null;
		hover = false;
		TooltipText = "";
		Visible = false;
	}
}
