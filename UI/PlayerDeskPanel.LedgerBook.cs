using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

/// <summary>
/// The Ledger as a book page: the date once in the margin, then a ruled line for each thing that happened that day. The page
/// tidies as it copies out (a night out is one line, walking to a shop is none, the same line twice is one), and the
/// saved journal underneath keeps every entry as it was written.
/// </summary>
public partial class PlayerDeskPanel {
	internal sealed class LedgerDay {
		public string Date;
		public readonly List<string> Lines = new();
		public readonly List<string> Deliveries = new();
	}

	private const string NightOut = "You caught ", ListenerTail = " left a separate judgment of this same performance.";
	private static readonly Regex GettingThere = new(@"^(You reach .+ at \d{1,2}(:\d\d)? [AP]M\.|You're in the room and the set is ready to start\.|You made it to the room\. The set has already started\.|Loaded [^""$]+\.)$",
		RegexOptions.CultureInvariant);

	private void PageLedger() {
		PlayerDesk desk = PlayerDesk.Instance;
		desk.MarkLogRead();
		Heading("THE LEDGER");
		var filters = new HBoxContainer();
		filters.AddThemeConstantOverride("separation", 10);
		foreach (string filter in new[] { "ALL", "MONEY", "ACTS", "RECORDS", "CALLS" }) {
			string captured = filter;
			filters.AddChild(LedgerHeading(filter, filter == ledgerFilter, () => { ledgerFilter = captured; Refresh(); }));
		}
		content.AddChild(filters);

		var days = LedgerDays(desk.Log, ledgerFilter);
		if (days.Count == 0) { Body("Nothing in this section yet."); return; }
		var page = new PanelContainer { Name = "LedgerPage", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		page.AddThemeStyleboxOverride("panel", LedgerPageStyle.Make());
		content.AddChild(page);
		var rows = new VBoxContainer();
		rows.AddThemeConstantOverride("separation", 0);
		page.AddChild(rows);
		foreach (LedgerDay day in days) {
			if (rows.GetChildCount() > 0) rows.AddChild(LedgerRule(new Color(PaperTheme.Ink, .55f)));
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 0);
			rows.AddChild(row);
			row.AddChild(LedgerDate(day.Date));
			var lines = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			lines.AddThemeConstantOverride("separation", 0);
			row.AddChild(lines);
			foreach (string line in day.Lines) LedgerEntry(lines, line);
			if (day.Deliveries.Count == 1) LedgerEntry(lines, day.Deliveries[0]);
			else if (day.Deliveries.Count > 1) LedgerDeliveries(lines, day);
		}
	}

	/// <summary>The journal copied out by day, newest first, holding only what <paramref name="filter"/> asks for.</summary>
	internal static List<LedgerDay> LedgerDays(IEnumerable<string> journal, string filter = "ALL") {
		var days = new List<LedgerDay>();
		foreach (var written in journal.Select(SplitEntry).GroupBy(entry => entry.Date)) {
			var day = new LedgerDay { Date = written.Key };
			string[] notes = written.Select(entry => entry.Note).Where(note => !GettingThere.IsMatch(note)).ToArray();
			string[] sets = notes.Where(HeardASet).ToArray();
			bool nightWritten = false;
			var counts = notes.GroupBy(note => note).ToDictionary(same => same.Key, same => same.Count());
			foreach (string note in notes.Distinct()) {
				if (DeliveryNote(note)) {
					if (filter is "ALL" or "RECORDS") day.Deliveries.AddRange(Enumerable.Repeat(note, counts[note]));
				} else if (HeardASet(note)) {
					if (nightWritten || filter is not ("ALL" or "ACTS")) continue;
					nightWritten = true;
					day.Lines.Add(NightLine(sets));
				} else if (filter == "ALL" || LedgerCategory(note) == filter)
					day.Lines.Add(counts[note] > 1 ? $"{note} (×{counts[note]})" : note);
			}
			if (day.Lines.Count + day.Deliveries.Count > 0) days.Add(day);
		}
		return days;
	}

	private static (string Date, string Note) SplitEntry(string entry) {
		int split = entry?.IndexOf("  ", StringComparison.Ordinal) ?? -1;
		return split <= 0 ? ("", entry ?? "") : (entry[..split], entry[(split + 2)..]);
	}

	private static bool HeardASet(string note) => note.StartsWith(NightOut, StringComparison.Ordinal);

	/// <summary>Every set of one night on one line, in the order they were heard. The journal runs newest first.</summary>
	private static string NightLine(IReadOnlyList<string> sets) {
		if (sets.Count == 1) return sets[0];
		var heard = sets.Reverse().Select(note => {
			if (note.EndsWith(ListenerTail, StringComparison.Ordinal)) note = note[..(note[..^ListenerTail.Length].LastIndexOf(". ", StringComparison.Ordinal) + 1)];
			note = note[NightOut.Length..].TrimEnd('.');
			int at = note.LastIndexOf(" at ", StringComparison.Ordinal);
			return at < 0 ? (Act: note, Room: "") : (Act: note[..at], Room: note[at..]);
		}).Distinct().GroupBy(set => set.Room).Select(room => {
			string[] acts = room.Select(set => set.Act).ToArray();
			return (acts.Length == 1 ? acts[0] : string.Join(", ", acts[..^1]) + " and " + acts[^1]) + room.Key;
		}).ToArray();
		return NightOut + (heard.Length == 1 ? heard[0] : string.Join("; ", heard[..^1]) + "; and " + heard[^1]) + ".";
	}

	private static bool DeliveryNote(string note) => note.StartsWith("Your runner left ", StringComparison.Ordinal) ||
		(note.StartsWith("Courier receipt ", StringComparison.Ordinal) && note.Contains(" received ", StringComparison.Ordinal));

	private static string LedgerCategory(string note) {
		string value = note.ToLowerInvariant();
		if (value.Contains("call") || value.Contains("phone") || value.Contains("called")) return "CALLS";
		if (value.Contains("record") || value.Contains("master") || value.Contains("press") || value.Contains("release") || value.Contains("single")) return "RECORDS";
		if (value.Contains("$") || value.Contains("cash") || value.Contains("paid") || value.Contains("cost") || value.Contains("revenue")) return "MONEY";
		return "ACTS";
	}

	private const float LedgerMargin = 112f;

	private static Control LedgerDate(string date) {
		var margin = new VBoxContainer { CustomMinimumSize = new Vector2(LedgerMargin, 0) };
		margin.AddThemeConstantOverride("separation", -2);
		margin.AddChild(new Control { CustomMinimumSize = new Vector2(0, 5) });
		string[] parts = date.Split('/');
		bool read = parts.Length == 3 && parts.All(part => int.TryParse(part, out _));
		GameDate day = read ? new GameDate(int.Parse(parts[2]), int.Parse(parts[0]), int.Parse(parts[1])) : default;
		margin.AddChild(GigLabel(read ? $"{day.ShortMonthName} {day.day}" : date, PaperTheme.TypedBold, 17, PaperTheme.Ink));
		if (read) margin.AddChild(GigLabel(day.DayName, PaperTheme.Typed, 14, PaperTheme.Fade));
		return margin;
	}

	private static void LedgerEntry(VBoxContainer lines, string text) {
		if (lines.GetChildCount() > 0) lines.AddChild(LedgerRule(LedgerPageStyle.Blue));
		Label line = GigLabel(CompositionCatalogService.Billed(text), PaperTheme.Typed, 16, PaperTheme.Ink);
		line.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginTop = 5, ContentMarginBottom = 5 });
		lines.AddChild(line);
	}

	private void LedgerDeliveries(VBoxContainer lines, LedgerDay day) {
		string key = "deliveries:" + day.Date;
		bool open = sectionOpen.GetValueOrDefault(key);
		if (lines.GetChildCount() > 0) lines.AddChild(LedgerRule(LedgerPageStyle.Blue));
		var fold = LedgerHeading($"{day.Deliveries.Count} DELIVERIES", open, () => { sectionOpen[key] = !open; RefreshKeepingScroll(); });
		fold.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		fold.TooltipText = open ? "Put the slips away." : "Read every slip.";
		lines.AddChild(fold);
		if (open) foreach (string slip in day.Deliveries) LedgerEntry(lines, slip);
	}

	private static ColorRect LedgerRule(Color ink) => new() { Color = ink, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore };

	/// <summary>A typed word on the page you can press; the one in use is underlined in green ink.</summary>
	private static Button LedgerHeading(string text, bool chosen, Action choose) {
		var button = Btn(text);
		var pen = new Color("294937");
		button.AddThemeFontOverride("font", PaperTheme.TypedBold);
		button.AddThemeFontSizeOverride("font_size", 15);
		button.CustomMinimumSize = new Vector2(0, 32);
		button.AddThemeStyleboxOverride("normal", chosen ? PenLineStyle.Make(pen) : new StyleBoxEmpty { ContentMarginLeft = 4, ContentMarginRight = 8, ContentMarginTop = 3, ContentMarginBottom = 3 });
		foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) button.AddThemeStyleboxOverride(state, PenLineStyle.Make(new Color(pen, chosen ? 1f : .55f)));
		button.AddThemeStyleboxOverride("focus", PenLineStyle.Make(PaperTheme.Ink, ring: true));
		foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
			button.AddThemeColorOverride(state, chosen ? pen : PaperTheme.Ink);
		button.Pressed += choose;
		return button;
	}

	/// <summary>Ledger paper: the sheet, and the double red rule that keeps the dates off the entries.</summary>
	private partial class LedgerPageStyle : StyleBox {
		public static readonly Color Blue = new("93b3c6", .6f);
		private const float Left = 18f;
		private PaperStyleBox sheet;

		public static LedgerPageStyle Make() => new() { ContentMarginLeft = Left, ContentMarginRight = 18, ContentMarginTop = 10, ContentMarginBottom = 14 };

		public override void _Draw(Rid canvas, Rect2 rect) {
			if (sheet == null) {
				sheet = PaperStyleBox.Sheet(new Color("f4efda"), 0, 0, 5, new Color("8c6f38"));
				sheet.Stack = true; sheet.Burn = .4f; sheet.Falloff = .4f; sheet.ShadowAlpha = .23f;
			}
			sheet.Draw(canvas, rect);
			foreach (float x in new[] { 14f, 9f }) {
				float at = rect.Position.X + Left + LedgerMargin - x;
				RenderingServer.CanvasItemAddLine(canvas, new Vector2(at, rect.Position.Y + 2), new Vector2(at, rect.End.Y - 2), new Color("c2574a", .8f), 2f);
			}
		}
	}
}
