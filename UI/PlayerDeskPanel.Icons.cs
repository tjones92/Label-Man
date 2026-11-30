using System.Linq;
using Godot;

/// <summary>Instincts and stats drawn as prints and vinyl, in place of the star glyphs.</summary>
public partial class PlayerDeskPanel {
	private static InstinctKind StrongestInstinct(ExecutiveInstinctProfile spread) {
		int ear = spread.TheEar, street = spread.TheStreet, suit = spread.TheSuit, fixer = spread.TheFixer;
		int top = System.Math.Max(System.Math.Max(ear, street), System.Math.Max(suit, fixer));
		return suit == top ? InstinctKind.Suit : ear == top ? InstinctKind.Ear : street == top ? InstinctKind.Street : InstinctKind.Fixer;
	}

	/// <summary>The four instincts side by side, each with its linocut and records.</summary>
	private Control InstinctRow(ExecutiveInstinctProfile spread, bool showNumbers) {
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 22);
		void Cell(InstinctKind kind, string name, int value, string tip) {
			var cell = new HBoxContainer { TooltipText = tip, MouseFilter = Control.MouseFilterEnum.Pass };
			cell.AddThemeConstantOverride("separation", 8);
			cell.AddChild(new LinocutIcon().Set(kind, 46f));
			var stack = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
			stack.AddThemeConstantOverride("separation", 1);
			var label = new Label { Text = showNumbers ? $"{name}  ({value})" : name };
			label.AddThemeFontOverride("font", PaperTheme.SansBold);
			label.AddThemeFontSizeOverride("font_size", 13);
			label.AddThemeColorOverride("font_color", Ink);
			stack.AddChild(label);
			var records = new RecordTierRow(16) { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
			records.SetTier(value);
			stack.AddChild(records);
			cell.AddChild(stack);
			row.AddChild(cell);
		}
		Cell(InstinctKind.Ear, "THE EAR", spread.TheEar, "How well you read a record and an act.");
		Cell(InstinctKind.Street, "THE STREET", spread.TheStreet, "How well you read a shop, a station and a town.");
		Cell(InstinctKind.Suit, "THE SUIT", spread.TheSuit, "How you carry yourself in an office and across a table.");
		Cell(InstinctKind.Fixer, "THE FIXER", spread.TheFixer, "What you can get done off the record.");
		return row;
	}

	/// <summary>Inner-life §4.3: an unspent December point, and one button per instinct to put it into. Nothing when there's none.</summary>
	private void InstinctPointButtons(PlayerDesk desk, Container into) {
		if (desk.InstinctPoints <= 0) return;
		var note = new Label {
			Text = $"You have {Plural.Of(desk.InstinctPoints, "December point")} to spend on your instincts.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		note.AddThemeColorOverride("font_color", Ink);
		into.AddChild(note);
		var row = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("h_separation", 8);
		foreach (var v in PlayerDesk.InstinctVoices) {
			int score = desk.BaseScore(v);
			var b = new Button { Text = $"+1 THE {v.ToString().ToUpperInvariant()}  ({score} → {score + 1})", CustomMinimumSize = new Vector2(0, 36) };
			int cost = PlayerDesk.InstinctUpgradeCost(score);
			string why = desk.InstinctPointBlock(v);
			b.Disabled = why != null;
			if (why != null) { b.Text = $"THE {v.ToString().ToUpperInvariant()}  ({score})"; b.TooltipText = why; }
			else b.TooltipText = v switch {
				ExecutiveVoice.Ear when score == 1 => "Get an Ear verdict after a set and read the music more clearly.",
				ExecutiveVoice.Ear => "Read the songs, singing and playing more clearly.",
				ExecutiveVoice.Street => "Read how the crowd takes the act more clearly.",
				ExecutiveVoice.Suit when score == 1 => "Know what you can safely offer up front and win more ground when you hold firm.",
				ExecutiveVoice.Suit => "Win more ground when you hold firm and get a clearer read on contract objections.",
				ExecutiveVoice.Fixer when score == 1 => "Read known rival interest and improve your odds on courtship bluffs once they open.",
				ExecutiveVoice.Fixer => "Read more into known rival interest and improve your odds on courtship bluffs.",
				_ => ""
			};
			if (why == null) b.TooltipText = $"Costs {Plural.Of(cost, "December point")}. {b.TooltipText}";
			b.Pressed += () => { bool ok = desk.SpendInstinctPoint(v, out string m); Say(m, ok); Refresh(); };
			row.AddChild(b);
		}
		into.AddChild(row);
	}

	/// <summary>A line of named 0..1 stats, each as discs.</summary>
	private Control StatRow(params (string Name, float Value)[] stats) {
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 24);
		foreach ((string name, float value) in stats) {
			var cell = new HBoxContainer();
			cell.AddThemeConstantOverride("separation", 8);
			var label = new Label { Text = name };
			label.AddThemeColorOverride("font_color", Ink);
			cell.AddChild(label);
			var records = new RecordTierRow(16);
			records.SetTier(Mathf.RoundToInt(Mathf.Clamp(value, 0f, 1f) * 5f));
			cell.AddChild(records);
			row.AddChild(cell);
		}
		return row;
	}

	private Control StartTitleCard() {
		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var paper = PaperStyleBox.Sheet(new Color("f3ead0"), 24, 14, 10, new Color("2b2115"));
		paper.BorderWidth = 3; paper.Burn = 0.7f; paper.Falloff = 0.6f;
		card.AddThemeStyleboxOverride("panel", paper);
		var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		column.AddThemeConstantOverride("separation", 2);
		card.AddChild(column);
		var kicker = new Label { Text = "A  RECORD  COMPANY  IN  THE  YEAR  1960", HorizontalAlignment = HorizontalAlignment.Center };
		kicker.AddThemeFontOverride("font", PaperTheme.SansBold);
		kicker.AddThemeFontSizeOverride("font_size", 13);
		kicker.AddThemeColorOverride("font_color", Rust);
		column.AddChild(kicker);
		var title = new Label { Text = "Label Man", HorizontalAlignment = HorizontalAlignment.Center };
		title.AddThemeFontOverride("font", PaperTheme.Lettering(LetteringStyle.Didone));
		title.AddThemeFontSizeOverride("font_size", 54);
		title.AddThemeColorOverride("font_color", Ink);
		column.AddChild(title);
		var discs = new CenterContainer();
		discs.AddChild(new VinylRating().SetOutOfFive(5, 15f));
		column.AddChild(discs);
		var line = new Label { Text = "Find the acts. Cut the records. Keep the doors open.", HorizontalAlignment = HorizontalAlignment.Center };
		line.AddThemeFontOverride("font", PaperTheme.SerifItalic);
		line.AddThemeFontSizeOverride("font_size", 16);
		line.AddThemeColorOverride("font_color", Ink);
		column.AddChild(line);
		return card;
	}
}
