using Godot;
using System;
using System.Linq;

// Common press typography and public chart data for the two files reached from a record.
internal static class TradePrint {
	internal static readonly Color Navy = new("193448");
	internal static AILabel LabelFor(string id) => string.IsNullOrEmpty(id) ? null :
		PlayerDesk.Instance?.Label is { } own && own.labelId == id ? own :
		ChartManager.Instance?.GetLabelById(id) ?? LabelLifecycleManager.Instance?.GetLabelById(id);

	internal static void ButtonStyle(Button button, Color ink, bool active) {
		button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
		button.AddThemeFontOverride("font", PaperTheme.SansBold);
		button.AddThemeFontSizeOverride("font_size", 16);
		foreach (string state in new[] { "normal", "hover", "pressed", "disabled" }) {
			Color fill = state == "disabled" ? new Color("ded4bc") : state == "hover" ? PaperTheme.Highlighter :
				active || state == "pressed" ? ink : new Color("e3d7b9");
			button.AddThemeStyleboxOverride(state, new StyleBoxFlat { BgColor = fill, ContentMarginLeft = 10, ContentMarginRight = 10 });
			button.AddThemeColorOverride(state == "normal" ? "font_color" : $"font_{state}_color",
				state == "disabled" ? PaperTheme.Fade : fill == ink ? PaperTheme.PaperLight : Navy);
		}
		button.AddThemeColorOverride("font_focus_color", active ? PaperTheme.PaperLight : Navy);
	}

	internal static Label Text(Node host, string text, Font font, int size, Color ink, bool wrap = false) {
		var line = new Label { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
			ClipText = !wrap, TextOverrunBehavior = wrap ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis };
		line.AddThemeFontOverride("font", font);
		line.AddThemeFontSizeOverride("font_size", size);
		line.AddThemeColorOverride("font_color", ink);
		host.AddChild(line);
		return line;
	}

	internal static void Rule(Node host, int thickness = 1) =>
		host.AddChild(new ColorRect { Color = new Color(Navy, thickness == 1 ? .32f : 1f), CustomMinimumSize = new(0, thickness) });

	internal static VBoxContainer Column(Node parent, float ratio = 1f) {
		var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
		column.AddThemeConstantOverride("separation", 10);
		parent.AddChild(column);
		return column;
	}

	internal static (VBoxContainer left, VBoxContainer right) Spread(Node parent) {
		var spread = new HBoxContainer();
		spread.AddThemeConstantOverride("separation", 24);
		parent.AddChild(spread);
		var left = Column(spread);
		spread.AddChild(new ColorRect { Color = new Color(Navy, .35f), CustomMinimumSize = new(1, 0) });
		return (left, Column(spread, 1.15f));
	}

	internal static void Figures(Node host, params (string caption, int value)[] figures) {
		Rule(host, 3);
		var line = new HBoxContainer();
		line.AddThemeConstantOverride("separation", 20);
		host.AddChild(line);
		foreach (var figure in figures) {
			if (line.GetChildCount() > 0) line.AddChild(new ColorRect { Color = new Color(Navy, .35f), CustomMinimumSize = new(1, 0) });
			var cell = Column(line);
			cell.AddThemeConstantOverride("separation", 0);
			Text(cell, figure.value.ToString("N0"), PaperTheme.SerifBold, 36, Navy);
			Text(cell, figure.caption, PaperTheme.SansBold, 14, PaperTheme.Oxblood);
		}
		Rule(host, 1);
	}

	internal static void ChartLines(Node page, Func<Record,bool> belongs, Action<string> openArtist = null, int limit = 5) {
		var manager = ChartManager.Instance;
		if (manager == null) return;
		var rows = manager.GetCurrentChart().Concat(manager.GetCurrentAlbumChart())
			.Where(r => r?.baseRecord != null && belongs(r.baseRecord) && r.currentPosition > 0)
			.OrderBy(r => r.currentPosition).ToList();
		Text(page, $"ON THE CHARTS   /   {manager.ChartWeekEndingDate.ToShortString()}", PaperTheme.SansBold, 15, PaperTheme.Oxblood);
		Rule(page, 2);
		if (rows.Count == 0) Text(page, "No national chart entries this week.", PaperTheme.SerifItalic, 18, PaperTheme.Fade, true);
		foreach (var row in rows.Take(limit)) {
			var record = row.baseRecord;
			var line = new HBoxContainer();
			line.AddThemeConstantOverride("separation", 14);
			page.AddChild(line);
			var place = Text(line, $"#{row.currentPosition}", PaperTheme.SerifBold, 27, PaperTheme.Oxblood);
			place.CustomMinimumSize = new(68, 0);
			place.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
			var info = Column(line);
			info.AddThemeConstantOverride("separation", 2);
			Text(info, record.title, PaperTheme.SansBold, 18, Navy, true);
			string chart = record.format == ReleaseFormat.Album ? "Top LPs" : "Hot 100";
			string was = row.lastWeekPosition > 0 ? $"Last week #{row.lastWeekPosition}" : "New entry";
			if (openArtist != null && !string.IsNullOrEmpty(record.artistId) && ArtistManager.Instance?.GetArtist(record.artistId) != null) {
				var link = new Button { Text = record.artistName + "  ›", Flat = true, Alignment = HorizontalAlignment.Left,
					ClipText = true, MouseDefaultCursorShape = Control.CursorShape.PointingHand, TooltipText = record.artistName };
				link.AddThemeColorOverride("font_color", Navy);
				link.AddThemeFontOverride("font", PaperTheme.SerifItalic);
				link.Pressed += () => openArtist(record.artistId);
				info.AddChild(link);
			} else if (openArtist != null) Text(info, record.artistName, PaperTheme.SerifItalic, 17, Navy, true);
			Text(info, $"{chart}   ·   {was}   ·   Peak #{row.peakPosition}", PaperTheme.SansSemiBold, 15, PaperTheme.Fade, true);
			Rule(page);
		}
		if (rows.Count > limit) Text(page, $"{rows.Count - limit} more on the Track Record tab", PaperTheme.SerifItalic, 16, PaperTheme.Fade);
	}
}
