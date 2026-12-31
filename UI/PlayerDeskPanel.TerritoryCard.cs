using System;
using System.Linq;
using Godot;

/// <summary>Wholesale as a traveller's territory card: a line for every market, who's out there to pitch, and three printed
/// boxes ticked in pencil as a record holds up there. Three ticks and a house takes the line; before that it's a cold pitch.</summary>
public partial class PlayerDeskPanel {
	private static readonly Color CardPrint = new("2f5a4a");
	private static readonly float[] TerritoryColumns = { 158, 0, 150, 206 };

	private void DrawTerritoryCard(PlayerDesk desk, AILabel label) {
		var card = new PanelContainer { Name = "TerritoryCard", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var stock = PaperStyleBox.Sheet(new Color("ecdcae"), 26, 18, 9, new Color("8a7340"));
		stock.InnerRule = new Color(CardPrint, .55f);
		stock.Burn = .6f;
		card.AddThemeStyleboxOverride("panel", stock);
		content.AddChild(card);
		var sheet = new VBoxContainer();
		sheet.AddThemeConstantOverride("separation", 0);
		card.AddChild(sheet);

		var head = new HBoxContainer();
		head.AddThemeConstantOverride("separation", 14);
		sheet.AddChild(head);
		var title = PosterLine("Territory card", PaperTheme.Lettering(LetteringStyle.Slab), 28, CardPrint, false);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		head.AddChild(title);
		foreach (var (print, typed) in new[] { ("LINE", label.labelName), ("DATE", (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).ToHeadlineString()) }) {
			var field = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
			field.AddThemeConstantOverride("separation", -2);
			head.AddChild(field);
			foreach (var line in new[] { PosterLine(print, PaperTheme.SansBold, 12, CardPrint, false), PosterLine(typed, PaperTheme.TypedBold, 16, Ink, false) }) {
				line.AutowrapMode = TextServer.AutowrapMode.Off;
				field.AddChild(line);
			}
		}
		var pitchable = desk.LinePitchSingles().ToList();
		if (!pitchable.Any(p => p.RecordId == linePitchSingle)) linePitchSingle = null;
		head.AddChild(HelpBadge("Some markets are too far to drive a line to. Go and see a wholesale house there and they'll put your " +
			"copies into shops you'll never reach. The copies come out of your own pressings, and they pay on their own terms months later, skim their cut, and " +
			"only for what they admit they sold. Without steady sales to show them it's a cold pitch: they go on your " +
			"label's name and the single you play them. A house that passes stays passed until the record has more to show. " +
			"Sell well there first and they come courting instead."));
		if (!PlayerDesk.FlatLinePitch && pitchable.Count > 1) {
			var single = Option();
			single.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
			single.SetMeta("pitch-single", true);
			single.AddItem("Take the best single for each market");
			foreach (var (_, name) in pitchable) single.AddItem($"Take \"{name}\"");
			single.Selected = linePitchSingle == null ? 0 : 1 + pitchable.FindIndex(p => p.RecordId == linePitchSingle);
			single.ItemSelected += index => { linePitchSingle = index <= 0 ? null : pitchable[(int)index - 1].RecordId; Refresh(); };
			sheet.AddChild(Spacer(8));
			sheet.AddChild(single);
		}
		sheet.AddChild(Spacer(8));
		sheet.AddChild(PosterRule(CardPrint, 3));
		sheet.AddChild(TerritoryRow(4, 4, new[] { "TERRITORY", "WHOLESALE HOUSES", WholesaleSpreadGate.Enabled ? "GOOD WEEKS THERE" : "PROOF", "CALL" }
			.Select(t => (Control)PosterLine(t, PaperTheme.SansBold, 13, CardPrint, false)).ToArray()));
		sheet.AddChild(PosterRule(CardPrint, 2));

		var open = desk.GetPlaceableMarkets().Select(r => r.regionId).ToHashSet(StringComparer.Ordinal);
		string home = label.homeRegion;
		// The markets with somebody to call on come first; the card keeps its order otherwise.
		foreach (var region in (ChartManager.Instance?.GetAllRegions() ?? Enumerable.Empty<MarketRegion>()).OrderBy(r => open.Contains(r.regionId) ? 0 : 1)) {
			sheet.AddChild(TerritoryLine(desk, label, region, open.Contains(region.regionId), region.regionId == home));
			sheet.AddChild(PosterRule(new Color(CardPrint, .4f), 2));
		}
		sheet.AddChild(Spacer(9));
		sheet.AddChild(PosterLine(WholesaleSpreadGate.Enabled
			? "Three good weeks and a house there takes your line. Until then it's a cold pitch, and they can say no. A slow week rubs a tick out."
			: "A record that breaks out in a territory is your proof. Until then it's a cold pitch, and they can say no.", PaperTheme.SerifItalic, 16, Ink, false));
	}

	private static Control Spacer(float height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

	private static Control TerritoryRow(int above, int below, params Control[] cells) {
		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_top", above);
		margin.AddThemeConstantOverride("margin_bottom", below);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 16);
		margin.AddChild(row);
		for (int i = 0; i < cells.Length; i++) {
			if (TerritoryColumns[i] > 0) cells[i].CustomMinimumSize = new Vector2(TerritoryColumns[i], cells[i].CustomMinimumSize.Y);
			else cells[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
			cells[i].SizeFlagsVertical = SizeFlags.ShrinkCenter;
			row.AddChild(cells[i]);
		}
		return margin;
	}

	private Control TerritoryLine(PlayerDesk desk, AILabel label, MarketRegion region, bool open, bool home) {
		string id = region.regionId;
		var houses = CompetitorManager.Instance?.GetIndependentDistributorsInRegion(id) ?? Array.Empty<IndependentDistributor>();
		var carrying = houses.FirstOrDefault(h => h.CarriesLabel(label.labelId));
		bool covered = label.HasDistributionInRegion(id), proven = desk.IsProvenInRegion(id);
		Color ink = open || covered ? Ink : new Color(Ink, .55f);

		var name = new VBoxContainer();
		name.AddThemeConstantOverride("separation", 0);
		name.AddChild(PosterLine(region.regionName, PaperTheme.TypedBold, 18, ink, false));
		if (home) name.AddChild(PosterLine("Home", PaperTheme.SerifItalic, 15, CardPrint, false));

		var room = houses.Where(h => h.HasCapacity && !h.CarriesLabel(label.labelId)).ToArray();
		string whom = carrying != null ? $"{carrying.distributorName} carries you" : covered ? "Your records are carried here"
			: houses.Count == 0 ? "No independent house works this market" : room.Length == 0 ? "No house has room for another line"
			: string.Join(", ", room.Select(h => h.distributorName));
		var who = new VBoxContainer();
		who.AddThemeConstantOverride("separation", 0);
		who.AddChild(PosterLine(whom, covered ? PaperTheme.SerifBold : PaperTheme.Serif, 15, covered ? CardPrint : ink, false));
		// What a house that doesn't know the label will go on.
		if (open && !proven && !PlayerDesk.FlatLinePitch)
			who.AddChild(PosterLine(desk.LinePitchFacts(id, desk.LinePitchPick(id, linePitchSingle)), PaperTheme.SerifItalic, 14, Rust, false));

		var proof = new VBoxContainer();
		proof.AddThemeConstantOverride("separation", 0);
		if (houses.Count == 0) { }
		else if (WholesaleSpreadGate.Enabled) {
			int Weeks(RecordRuntimeData r) => r.regionalData.TryGetValue(id, out var there) ? there?.tractionWeeks ?? 0 : 0;
			var best = desk.ReleasedRecords.OrderByDescending(r => Weeks(r)).FirstOrDefault();
			int weeks = Math.Min(best == null ? 0 : Weeks(best), WholesaleSpreadGate.SustainedTractionWeeks);
			proof.AddChild(new PencilTicks { Boxes = WholesaleSpreadGate.SustainedTractionWeeks, Ticked = weeks, Seed = id.Length * 7 + weeks,
				AccessibilityName = $"{weeks} of {WholesaleSpreadGate.SustainedTractionWeeks} good weeks" });
			if (weeks > 0) proof.AddChild(PosterLine($"“{desk.TitleForRecord(best.baseRecord.recordId)}”", PaperTheme.SerifItalic, 14, GreasePencil.Graphite, false));
		} else proof.AddChild(PosterLine(proven ? "Broken out" : "None yet", PaperTheme.SerifItalic, 16, GreasePencil.Graphite, false));

		var call = new VBoxContainer();
		call.AddThemeConstantOverride("separation", 4);
		if (open) {
			if (proven) call.AddChild(PosterLine("They've heard of you", PaperTheme.SerifItalic, 15, StampGreen, false));
			string time = PlayerDesk.TaskTime(PlayerDesk.DistributionMinutes);
			var place = Btn(proven ? $"TAKE THE MEETING ({time})" : $"PITCH THE LINE ({time})");
			place.CustomMinimumSize = new Vector2(TerritoryColumns[3], 36);
			string away = desk.LineVisitBlocked(id);
			place.SetMeta("territory", id);
			if ((away ?? desk.LinePitchBlock(id, linePitchSingle)) is { } closed) { place.Disabled = true; GreyWhy(place, closed); }
			place.Pressed += () => Act(() => { bool ok = PlayerDesk.Instance.PlaceLine(id, out string message, recordId: linePitchSingle); Say(message, ok); return ok; });
			call.AddChild(place);
			if (desk.TrunkLineArgument(id) is { } argument) {
				var counter = Btn("MAKE THE REGIONAL CASE");
				counter.CustomMinimumSize = new Vector2(TerritoryColumns[3], 36);
				counter.Disabled = away != null;
				counter.TooltipText = away ?? argument;
				counter.Pressed += () => Act(() => {
					bool ok = desk.PlaceLine(id, out string message, convictionCounter: true, recordId: linePitchSingle);
					Say(message, ok);
					return ok;
				});
				call.AddChild(counter);
			}
		} else if (covered) call.AddChild(new RubberStamp().Set("PLACED", StampGreen, -.06f, 15));
		return TerritoryRow(5, 5, name, who, proof, call);
	}
}

/// <summary>Printed boxes in a row, ticked off in soft pencil.</summary>
public partial class PencilTicks : Control {
	private const float Box = 22f, Gap = 14f;
	public int Boxes = 3, Ticked, Seed = 1;

	public PencilTicks() { MouseFilter = MouseFilterEnum.Ignore; }
	public override void _Ready() => CustomMinimumSize = new Vector2(Mathf.Max(CustomMinimumSize.X, Boxes * (Box + Gap)), Box + 10);

	public override void _Draw() {
		for (int i = 0; i < Boxes; i++) {
			var at = new Vector2(i * (Box + Gap) + 1, 7);
			DrawRect(new Rect2(at, new Vector2(Box, Box)), new Color("2f5a4a", .8f), false, 2f);
			if (i >= Ticked) continue;
			GreasePencil.Path(this, new[] { at + new Vector2(4, 11), at + new Vector2(9, 18), at + new Vector2(25, -5) }, GreasePencil.Graphite, 3.2f, Seed + i * 5);
		}
	}
}
