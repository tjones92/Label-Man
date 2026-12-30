using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A composition-book page: cream stock, a red margin and the wire bound down the left edge.</summary>
public partial class NotebookPage : PanelContainer {
	private static readonly Color Stock = new("f7f0d8"), Margin = new("b4584a"), Wire = new("6d6a63"), Hole = new("3a2c1c");
	public const float Gutter = 68f;

	public NotebookPage() {
		var box = new StyleBoxFlat { BgColor = Stock, BorderColor = PaperTheme.Edge, ShadowColor = new Color(0, 0, 0, .28f), ShadowSize = 8, ShadowOffset = new Vector2(2, 3) };
		box.SetBorderWidthAll(1);
		box.SetCornerRadiusAll(4);
		box.CornerRadiusTopRight = box.CornerRadiusBottomRight = 12;
		box.ContentMarginLeft = Gutter;
		box.ContentMarginRight = 24;
		box.ContentMarginTop = 18;
		box.ContentMarginBottom = 20;
		AddThemeStyleboxOverride("panel", box);
		SizeFlagsHorizontal = SizeFlags.ExpandFill;
		MouseFilter = MouseFilterEnum.Pass;
	}

	public override void _Draw() {
		DrawLine(new Vector2(Gutter - 14, 1), new Vector2(Gutter - 14, Size.Y - 1), new Color(Margin, .75f), 1.5f);
		for (float y = 26; y < Size.Y - 14; y += 34) {
			DrawCircle(new Vector2(20, y), 4.5f, Hole);
			DrawArc(new Vector2(9, y - 2), 12f, -2.9f, .25f, 16, Wire, 2.5f, true);
		}
	}
}

public partial class PlayerDeskPanel {
	private static readonly Color RuleBlue = new("9fb3c8");
	private Control coverCatalogHead;

	/// <summary>The act's songbook: what they can cut, what they are still working up, and what is already on tape.</summary>
	private Control BuildSongbook(PlayerDesk desk, SimulatedArtist artist) {
		var page = new NotebookPage { Name = "Songbook" };
		var lines = new VBoxContainer();
		lines.AddThemeConstantOverride("separation", 0);
		page.AddChild(lines);

		var cover = new Label { Text = $"{artist.stageName}: songbook", AutowrapMode = TextServer.AutowrapMode.WordSmart };
		cover.AddThemeFontOverride("font", PaperTheme.Lettering(LetteringStyle.Script));
		cover.AddThemeFontSizeOverride("font_size", 30);
		cover.AddThemeColorOverride("font_color", Ink);
		lines.AddChild(cover);

		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		var have = desk.RepertoireFor(artist.artistId).ToList();
		var written = desk.SongsFor(artist.artistId).ToList();
		var listed = have.Select(i => i.SongId).Where(id => id != null).ToHashSet(StringComparer.Ordinal);
		written.RemoveAll(s => s.SongId != null && listed.Contains(s.SongId));
		var fresh = desk.NewBookSongsFor(artist).ToList();
		var rehearsing = desk.RehearsalsFor(artist.artistId).ToList();

		// The stored tag is what it was called the day it went in the book; a cover that has since become a standard reads as one.
		string TagFor(PlayerDesk.RepertoireItem item) => item.IsOriginal ? "their own"
			: item.SourceTag is "standard" or "cover" && item.SongId != null && CompositionCatalogService.GetSong(item.SongId) is { } song
				? song.EstablishedAsOf(year) ? "standard" : "cover" : item.SourceTag;
		string Character(string songId) => songId != null && PolarSongBehavior.UsePolarFitSelection
			? PolarPlayerPerception.DescribeCharacter(new PlayerDesk.MaterialChoice { SongId = songId }) : "";

		var own = new List<Control>();
		var others = new List<Control>();
		var cut = new List<Control>();
		foreach (var item in have) {
			if (item.Recorded) cut.Add(SongbookCutLine(desk, item.Title, TagFor(item), item.RecordedId, artist.artistId));
			else (item.IsOriginal ? own : others).Add(SongbookLine(item.Title, TagFor(item), Character(item.SongId), item.ReadHook, null));
		}
		foreach (var song in written) {
			if (song.Recorded) cut.Add(SongbookCutLine(desk, song.Title, "their own", song.RecordedId, artist.artistId));
			else own.Add(SongbookLine(song.Title, "their own", Character(song.SongId), PolarSongBehavior.UsePolarFitSelection ? null : song.Hook,
				PolarSongBehavior.UsePolarFitSelection ? "not tried out yet" : null));
		}
		foreach (var song in fresh) own.Add(SongbookLine(song.Title, "their own · new", Character(song.SongId), null, "just written, not tried out"));

		void Section(string title, List<Control> rows) {
			if (rows.Count == 0) return;
			var head = new Label { Text = title };
			head.AddThemeFontOverride("font", PaperTheme.TypedBold);
			head.AddThemeFontSizeOverride("font_size", 16);
			head.AddThemeColorOverride("font_color", Rust);
			head.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginTop = 16, ContentMarginBottom = 2 });
			lines.AddChild(head);
			foreach (var row in rows) lines.AddChild(row);
		}
		Section("THEIR OWN SONGS", own);
		Section("COVERS AND STANDARDS", others);
		Section("NOT READY YET", rehearsing.Select(r => SongbookLine(r.Title, r.IsCommission ? "commissioned" : r.SourceTag, "", null,
			(r.IsCommission ? "writer delivers " : "rehearsing, ready ") + r.ReadyDate.ToHeadlineString())).ToList());
		Section("ALREADY ON TAPE", cut);

		if (own.Count == 0 && others.Count == 0 && rehearsing.Count == 0 && cut.Count == 0) {
			var blank = new Label { Text = "Blank pages so far." };
			blank.AddThemeFontOverride("font", PaperTheme.SerifItalic);
			blank.AddThemeColorOverride("font_color", Heard);
			lines.AddChild(blank);
		}

		var uncut = have.Where(item => !item.Recorded).Select(item => item.ReadHook)
			.Concat(PolarSongBehavior.UsePolarFitSelection ? Enumerable.Empty<float>() : written.Where(song => !song.Recorded).Select(song => song.Hook)).ToList();
		string setLine = SetSummary(uncut, 0.8f);
		if (setLine.Length > 0) {
			var summary = new Label { Text = setLine + (PolarSongBehavior.UsePolarFitSelection ? " Compare the songs in the studio." : ""),
				AutowrapMode = TextServer.AutowrapMode.WordSmart };
			summary.AddThemeFontOverride("font", PaperTheme.SerifItalic);
			summary.AddThemeFontSizeOverride("font_size", 16);
			summary.AddThemeColorOverride("font_color", Heard);
			summary.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginTop = 16 });
			lines.AddChild(summary);
		}
		return page;
	}

	/// <summary>One ruled line of the book: the title, what kind of number it is, and either a read of its hook or a note.</summary>
	private Control SongbookLine(string title, string tag, string character, float? hook, string note) {
		var ruled = new PanelContainer();
		var rule = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = RuleBlue, BorderWidthBottom = 1, ContentMarginTop = 6, ContentMarginBottom = 5 };
		ruled.AddThemeStyleboxOverride("panel", rule);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 14);
		ruled.AddChild(row);

		var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		names.AddThemeConstantOverride("separation", 0);
		var name = new Label { Text = title, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		name.AddThemeFontOverride("font", PaperTheme.Elite);
		name.AddThemeFontSizeOverride("font_size", 20);
		name.AddThemeColorOverride("font_color", Ink);
		names.AddChild(name);
		if (!string.IsNullOrEmpty(character)) {
			var traits = new Label { Text = character, AutowrapMode = TextServer.AutowrapMode.WordSmart };
			traits.AddThemeFontOverride("font", PaperTheme.SerifItalic);
			traits.AddThemeFontSizeOverride("font_size", 13);
			traits.AddThemeColorOverride("font_color", Heard);
			names.AddChild(traits);
		}
		row.AddChild(names);

		var kind = new Label { Text = (tag ?? "").ToUpperInvariant(), CustomMinimumSize = new Vector2(150, 0), VerticalAlignment = VerticalAlignment.Center };
		kind.AddThemeFontOverride("font", PaperTheme.TypedBold);
		kind.AddThemeFontSizeOverride("font_size", 13);
		kind.AddThemeColorOverride("font_color", tag != null && tag.StartsWith("their own", StringComparison.Ordinal) ? PaperTheme.Oxblood : PaperTheme.Fade);
		row.AddChild(kind);

		var read = new HBoxContainer { CustomMinimumSize = new Vector2(350, 0) };
		read.AddThemeConstantOverride("separation", 10);
		row.AddChild(read);
		if (hook is float value) {
			read.AddChild(new ReadBar().Set(value, 0.8f));
			var words = new Label { Text = PolarPlayerPerception.DescribeHook(value, 0.8f), SizeFlagsHorizontal = SizeFlags.ExpandFill,
				AutowrapMode = TextServer.AutowrapMode.WordSmart };
			words.AddThemeFontSizeOverride("font_size", 14);
			words.AddThemeColorOverride("font_color", ReadBar.ColorFor(value).Darkened(0.2f));
			read.AddChild(words);
		} else if (note != null) {
			var words = new Label { Text = note, SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart,
				VerticalAlignment = VerticalAlignment.Center };
			words.AddThemeFontOverride("font", PaperTheme.SerifItalic);
			words.AddThemeFontSizeOverride("font_size", 14);
			words.AddThemeColorOverride("font_color", Heard);
			read.AddChild(words);
		}
		return ruled;
	}

	private Control SongbookCutLine(PlayerDesk desk, string title, string tag, string recordId, string artistId) {
		bool released = desk.IsRecordReleased(recordId);
		var ruled = (PanelContainer)SongbookLine(title, tag, "", null,
			desk.IsRecordReleasedAsBSide(recordId) ? "out, on a B-side" : released ? "released" : "cut, not out yet");
		if (released) {
			var view = Btn("VIEW ▸");
			view.CustomMinimumSize = new Vector2(100, 30);
			view.Pressed += () => UIManager.Instance?.OpenDiscography(artistId, true);
			ruled.GetChild(0).GetChild(2).AddChild(view);
		}
		return ruled;
	}

	/// <summary>Opening the catalog has to put it in front of the player, wherever the page was scrolled.</summary>
	private void ShowCoverCatalog() {
		int keep = contentScroll.ScrollVertical;
		Refresh();
		GetTree().CreateTimer(0.05).Timeout += () => {
			if (!IsInstanceValid(contentScroll)) return;
			contentScroll.ScrollVertical = keep;
			if (browsingCovers && IsInstanceValid(coverCatalogHead) && coverCatalogHead.IsInsideTree())
				contentScroll.ScrollVertical = keep + (int)(coverCatalogHead.GlobalPosition.Y - contentScroll.GlobalPosition.Y) - 8;
		};
	}
}
