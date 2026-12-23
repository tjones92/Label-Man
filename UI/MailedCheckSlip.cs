using System;
using Godot;

/// <summary>A shop's check as a piece of paper: safety-tint stock, the shop's name and town, a number, the date it was written,
/// the amount in figures and in words, and a signature. A returned one carries the bank's stamp.</summary>
public partial class MailedCheckSlip : PanelContainer {
	private static readonly Color[] Tints = { new("dfe8d6"), new("dbe5ea"), new("efe3c4"), new("ecd9d2") };
	private static readonly Color Pen = new("24356b");

	public MailedCheckSlip Set(MailedCheck check, string town, string payee) {
		int hash = PlayerDesk.CheckNumber(check.StopId);
		var paper = PaperStyleBox.Sheet(Tints[hash % Tints.Length], 18, 12, 6, PaperTheme.Edge).Decorated(false, false, hash % 97);
		paper.BorderWidth = 1; paper.Radius = 1; paper.ShadowAlpha = 0.35f;
		AddThemeStyleboxOverride("panel", paper);
		CustomMinimumSize = new Vector2(620, 0);
		var page = new VBoxContainer();
		page.AddThemeConstantOverride("separation", 5);
		AddChild(page);

		string shop = town != null && check.From.EndsWith(", " + town, StringComparison.Ordinal) ? check.From[..^(town.Length + 2)] : check.From;
		var written = LocalSceneRoomService.Date(check.WrittenDay > 0 ? check.WrittenDay : check.ArrivesDay);
		var head = Row(page);
		var name = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		name.AddThemeConstantOverride("separation", -2);
		name.AddChild(Text(shop, PaperTheme.SerifBold, 18, PaperTheme.Ink));
		if (town != null) name.AddChild(Text(town.ToUpperInvariant(), PaperTheme.Print, 11, PaperTheme.Fade));
		head.AddChild(name);
		var corner = new VBoxContainer();
		corner.AddThemeConstantOverride("separation", 0);
		// The serial a shop has reached: its own starting number, a few dozen checks further on each month.
		corner.AddChild(Text($"No. {hash % 900 + 100 + (written.year - 1960) * 12 * 24 + written.month * 24}", PaperTheme.TypedBold, 13, WorkOrder.SerialRed, HorizontalAlignment.Right));
		corner.AddChild(Text(written.ToHeadlineString(), PaperTheme.Lettering(LetteringStyle.Script), 21, Pen, HorizontalAlignment.Right));
		head.AddChild(corner);

		var order = Row(page);
		order.AddChild(Text("PAY TO THE\nORDER OF", PaperTheme.Print, 10, PaperTheme.Fade));
		order.AddChild(Ruled(Text(payee, PaperTheme.Lettering(LetteringStyle.Script), 26, Pen)));
		var box = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		box.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(1, 1, 1, .45f), BorderColor = PaperTheme.Fade, BorderWidthLeft = 1, BorderWidthRight = 1,
			BorderWidthTop = 1, BorderWidthBottom = 1, ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 2, ContentMarginBottom = 2 });
		box.AddChild(Text($"${check.Amount:N2}", PaperTheme.TypedBold, 17, PaperTheme.Ink));
		order.AddChild(box);

		var words = Row(page);
		words.AddChild(Ruled(Text(InWords(check.Amount), PaperTheme.Lettering(LetteringStyle.Script), 21, Pen)));
		words.AddChild(Text("DOLLARS", PaperTheme.Print, 10, PaperTheme.Fade));

		var foot = Row(page);
		foot.AddChild(Text($"FOR  {check.Memo ?? "records, on account"}", PaperTheme.Typed, 12, PaperTheme.Fade, expand: true));
		var sign = Ruled(Text(PlayerDesk.LetterInitials(check.StopId ?? shop), PaperTheme.Lettering(LetteringStyle.Script), 25, Pen));
		sign.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
		sign.CustomMinimumSize = new Vector2(190, 0);
		foot.AddChild(sign);

		if (check.State == MailedCheckState.Returned) {
			var over = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
			over.AddChild(new RubberStamp().Set("NOT SUFFICIENT FUNDS", PaperTheme.Oxblood, -0.1f, 24, 0.85f));
			AddChild(over);
		}
		return this;
	}

	private static HBoxContainer Row(VBoxContainer page) {
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 12);
		page.AddChild(row);
		return row;
	}

	private static Label Text(string text, Font font, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left, bool expand = false) {
		var label = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center };
		if (expand) label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	private static VBoxContainer Ruled(Label written) {
		var line = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkEnd };
		line.AddThemeConstantOverride("separation", -3);
		written.ClipText = true;
		written.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		written.CustomMinimumSize = new Vector2(0, 26);
		line.AddChild(written);
		line.AddChild(new ColorRect { Color = PaperTheme.Fade, CustomMinimumSize = new Vector2(0, 1) });
		return line;
	}

	/// <summary>"Forty-one and 58/100", the way a check says it.</summary>
	public static string InWords(float amount) {
		int cents = (int)MathF.Round(amount * 100f);
		string words = Whole(cents / 100);
		return $"{char.ToUpperInvariant(words[0])}{words[1..]} and {cents % 100:00}/100";
	}

	private static string Whole(int n) {
		string[] ones = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen",
			"fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
		string[] tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
		if (n < 20) return ones[n];
		if (n < 100) return tens[n / 10] + (n % 10 > 0 ? "-" + ones[n % 10] : "");
		if (n < 1000) return ones[n / 100] + " hundred" + (n % 100 > 0 ? " " + Whole(n % 100) : "");
		return Whole(n / 1000) + " thousand" + (n % 1000 > 0 ? " " + Whole(n % 1000) : "");
	}
}
