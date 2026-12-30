using System;
using Godot;

/// <summary>Laying the staff pages out on their own paper: each slip, tag or letter is a sheet the page writes on in turn.</summary>
public partial class PlayerDeskPanel {
	/// <summary>A sheet of <paramref name="stock"/> on the page; whatever <paramref name="write"/> puts on the page lands on it.</summary>
	private PanelContainer OnPaper(StyleBox stock, Action write, int gap = 4) {
		var sheet = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		sheet.AddThemeStyleboxOverride("panel", stock);
		content.AddChild(sheet);
		var inside = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		inside.AddThemeConstantOverride("separation", gap);
		sheet.AddChild(inside);
		WriteOn(inside, write);
		return sheet;
	}

	private void WriteOn(VBoxContainer inside, Action write) {
		var page = content;
		content = inside;
		try { write(); } finally { content = page; }
	}

	/// <summary>Sheets laid side by side. Each <paramref name="lay"/>s one sheet at a time through <see cref="OnPaper"/>.</summary>
	private GridContainer SideBySide(int columns, Action lay, int gap = 14, Container into = null) {
		var grid = new GridContainer { Columns = columns, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		grid.AddThemeConstantOverride("h_separation", 14);
		grid.AddThemeConstantOverride("v_separation", gap);
		(into ?? content).AddChild(grid);
		var pile = new VBoxContainer();
		WriteOn(pile, lay);
		foreach (Node sheet in pile.GetChildren()) { pile.RemoveChild(sheet); grid.AddChild(sheet); }
		pile.Free();
		// One sheet keeps the width it would have had in company.
		while (grid.GetChildCount() < columns) grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
		return grid;
	}

	private Label Line(string text, int size = 15, Font font = null, Color? ink = null) {
		var line = GigLabel(CompositionCatalogService.Billed(text), font ?? PaperTheme.Typed, size, ink ?? Ink);
		line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		line.MouseFilter = MouseFilterEnum.Ignore;
		content.AddChild(line);
		return line;
	}

	private Label SmallPrint(string text) => Line(text, 16, PaperTheme.SerifItalic, Heard);

	/// <summary>A section of the page, and what used to hide behind its question mark set under it.</summary>
	private void Section(string title, string note = null) {
		Heading(title);
		if (note != null) SmallPrint(note);
	}

	/// <summary>A line of print at the head of a slip, and its rubber stamp if it has one.</summary>
	private void SlipHead(string print, Color ink, string stamp = null, Color? stampInk = null) {
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		content.AddChild(row);
		var head = PosterLine(print, PaperTheme.SansBold, 13, ink, false);
		head.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		head.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		row.AddChild(head);
		if (stamp != null) row.AddChild(new RubberStamp().Set(stamp, stampInk ?? RubberStamp.Red, -.05f, 12));
	}

	/// <summary>A button at the foot of a slip, which wraps to the slip's width.</summary>
	private void SlipButton(PlayerDesk desk, string title, Action pressed, bool atHome = true) {
		OfficeButton(desk, title, pressed, atHome);
		var button = (Button)content.GetChild(content.GetChildCount() - 1);
		button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
	}

	private void SlipDo(PlayerDesk desk, string title, Func<(bool, string)> action) => SlipButton(desk, title, () => ActSay(action));

	/// <summary>Makes a whole sheet the thing you press, laid clear over its writing.</summary>
	private static Button FaceButton(PanelContainer sheet, string name, string tip, Action open) {
		var face = new Button { Name = name, TooltipText = tip, AccessibilityName = tip, MouseDefaultCursorShape = CursorShape.PointingHand };
		foreach (string state in new[] { "normal", "hover", "pressed", "disabled" }) face.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
		face.AddThemeStyleboxOverride("focus", PenLineStyle.Make(PaperTheme.Ink, ring: true));
		face.MouseEntered += () => sheet.SelfModulate = new Color(1.07f, 1.06f, 1.03f);
		face.MouseExited += () => sheet.SelfModulate = Colors.White;
		face.Pressed += open;
		sheet.AddChild(face);
		return face;
	}

	private static StyleBox Slip(string stock, string edge = "a08a5c", int x = 16, int y = 12) {
		var slip = PaperStyleBox.Sheet(new Color(stock), x, y, 4, new Color(edge));
		slip.Burn = .35f; slip.Falloff = .4f; slip.ShadowAlpha = .28f;
		return slip;
	}
}
