using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>The printing on the map: land and blocks, ruled water, cased streets with their names, the border with its grid
/// letters, a title block, and the creases from being folded in a coat pocket.</summary>
public partial class CityShopMap {
	private static readonly Color Land = new("eee1bd"), Block = new("b99f6c"), WaterInk = new("b5cdc6"), WaterLine = new("5d8a8b"),
		RoadCase = new("8a6d40"), Road = new("f8ecc8"), MapInk = new("4f3d24"), DistrictInk = new("8a3b27");
	private const float Margin = 20f;
	private const int GridColumns = 8, GridRows = 5;
	/// <summary>Places the sheet labels that are really streets. The street carries the name now, so they aren't printed twice.</summary>
	private static readonly HashSet<string> LabelledStreets = new(StringComparer.Ordinal) {
		"WOODWARD", "MICHIGAN AVE.", "PEACHTREE ST.", "VAN BUREN ST.", "CENTRAL AVE.", "WILSHIRE BLVD."
	};
	private static readonly string[] WaterWords = { "RIVER", "LAKE", "BAY", "HARBOR", "BAYOU", "POTOMAC", "SCHUYLKILL", "ALLEGHENY",
		"MONONGAHELA", "RIO", "PLATTE" };
	private static FontVariation spaced;
	private static Font Spaced => spaced ??= new FontVariation { BaseFont = PaperTheme.SerifBold, SpacingGlyph = 2 };

	/// <summary>By whole words, so Riverside and Westlake stay on dry land.</summary>
	private static bool IsWater(string name) => name is not ("RIVER MARKET" or "BACK BAY") && name.Split(' ').Any(WaterWords.Contains);

	public override void _Draw() {
		if (layout == null) return;
		var sheet = layout.Plan;
		var bounds = new Rect2(Vector2.Zero, Size);
		DrawRect(bounds, Land);
		DrawBlocks(sheet);
		foreach (var water in sheet.Water) DrawWater(FitToMap(water));
		foreach (var river in sheet.Rivers ?? Array.Empty<Vector2[]>()) {
			var course = FitToMap(river);
			DrawPolyline(course, WaterLine, 13, true);
			DrawPolyline(course, WaterInk, 10.5f, true);
			DrawPolyline(course, new Color(WaterLine, .45f), 1.2f, true);
		}
		// Every casing before any fill, so streets open into each other where they cross.
		var streets = Array.ConvertAll(sheet.Streets, FitToMap);
		foreach (var street in streets) DrawPolyline(street, RoadCase, 7.5f, true);
		foreach (var street in streets) DrawPolyline(street, Road, 4.8f, true);

		var taken = pins.Where(pin => !pin.Button.IsQueuedForDeletion()).Select(pin => new Rect2(pin.Button.Position, pin.Button.Size)).ToList();
		var title = TitleBlock(sheet, taken);
		if (title is { } block) taken.Add(block.Grow(4));
		foreach (var label in sheet.Labels.Where(label => !LabelledStreets.Contains(label.Name)).OrderByDescending(label => label.IsDistrict))
			PrintPlace(label, taken, streets);
		for (int i = 0; i < streets.Length && i < layout.StreetNames.Count; i++)
			if (layout.StreetNames[i] is { } name) PrintStreetName(name, streets[i], taken, streets);
		if (title is { } corner) DrawTitleBlock(corner);

		DrawFolds(this, Size, 4, 2);
		if (layout.Positions.TryGetValue(origin, out var from)) {
			if (selected != null && selected.Id != origin && layout.Positions.TryGetValue(selected.Id, out var destination))
				GreasePencil.Dashed(this, from * Size, destination * Size, GreasePencil.RedGrease, 2.6f, 9, 6);
			var ring = new Vector2[30];
			for (int i = 0; i < ring.Length; i++) {
				float turn = i / (ring.Length - 1f) * Mathf.Tau * 1.1f;
				ring[i] = from * Size + Vector2.FromAngle(turn - 1.9f) * (21f + Mathf.Sin(turn * 2f) * 1.3f);
			}
			DrawPolyline(ring, GreasePencil.RedGrease, 2.6f, true);
		}
		DrawBorder(bounds);
	}

	/// <summary>The side streets: a faint grid laid along the town's longest street, enough to read as blocks.</summary>
	private void DrawBlocks(TownMapLayout.Sheet sheet) {
		var (a, b) = sheet.Streets.SelectMany(street => street.Zip(street.Skip(1))).Select(leg => (leg.First * Size, leg.Second * Size))
			.OrderByDescending(leg => leg.Item1.DistanceSquaredTo(leg.Item2)).First();
		var along = (b - a).Normalized();
		var across = new Vector2(-along.Y, along.X);
		float reach = Size.Length();
		void Rule(Vector2 step, Vector2 run, float gap) {
			for (float at = -reach; at <= reach; at += gap)
				DrawLine(a + step * at - run * reach, a + step * at + run * reach, new Color(Block, .26f), 1.1f, true);
		}
		Rule(across, along, 23);
		Rule(along, across, 37);
	}

	/// <summary>Water with the engraver's lines following the shore, each fainter than the last.</summary>
	private void DrawWater(Vector2[] shore) {
		DrawColoredPolygon(shore, WaterInk);
		DrawPolyline(shore.Append(shore[0]).ToArray(), WaterLine, 1.8f, true);
		for (int line = 1; line <= 3; line++)
			foreach (var inner in Geometry2D.OffsetPolygon(shore, -line * 5.5f))
				if (inner.Length > 2) DrawPolyline(inner.Append(inner[0]).ToArray(), new Color(WaterLine, .5f - line * .11f), 1.1f, true);
	}

	/// <summary>A district or a body of water, moved off any pin that would cover it and, where it can be, clear of the streets.</summary>
	private void PrintPlace(TownMapLayout.Place place, List<Rect2> taken, Vector2[][] streets) {
		bool water = IsWater(place.Name);
		var font = water ? PaperTheme.SerifItalic : Spaced;
		int size = water ? 16 : 14;
		string name = water ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(place.Name.ToLowerInvariant()) : place.Name;
		var box = font.GetStringSize(name, fontSize: size);
		var frame = new Rect2(Margin + 6, Margin + 4, Size.X - 2 * Margin - 12, Size.Y - 2 * Margin - 8);
		Rect2 At(Vector2 nudge) {
			var corner = new Vector2(place.X * Size.X, place.Y * Size.Y - font.GetAscent(size)) + nudge;
			return new Rect2(corner.Clamp(frame.Position, frame.End - box), box);
		}
		var spots = from down in new[] { 0, -16, 16, -30, 30, -44, 44 } from side in new[] { 0, -30, 30, -64, 64 }
			let rect = At(new Vector2(side, down)) orderby Math.Abs(down) + Math.Abs(side) * .6f + 45 * Crossings(rect.Grow(1), streets) select rect;
		var spot = spots.Cast<Rect2?>().FirstOrDefault(rect => !taken.Any(other => rect.Value.Grow(1).Intersects(other))) ?? At(Vector2.Zero);
		var baseline = spot.Position + new Vector2(0, font.GetAscent(size));
		bool afloat = water && layout.Plan.Water.Any(shore => Geometry2D.IsPointInPolygon(spot.GetCenter() / Size, shore));
		DrawStringOutline(font, baseline, name, fontSize: size, size: 7, modulate: new Color(afloat ? WaterInk : Land, .95f));
		DrawString(font, baseline, name, fontSize: size, modulate: water ? new Color("2f5f63") : DistrictInk);
		taken.Add(spot);
	}

	/// <summary>How many streets run through a box.</summary>
	private static int Crossings(Rect2 box, IEnumerable<Vector2[]> streets) => streets.Count(street => street.Zip(street.Skip(1)).Any(leg => {
		int steps = (int)(leg.First.DistanceTo(leg.Second) / 6) + 1;
		return Enumerable.Range(0, steps + 1).Any(step => box.HasPoint(leg.First.Lerp(leg.Second, step / (float)steps)));
	}));

	/// <summary>A street's name along the street, on the clearest stretch nearest the middle of town. No room, no name.</summary>
	private void PrintStreetName(string name, Vector2[] street, List<Rect2> taken, Vector2[][] streets) {
		var others = streets.Where(other => other != street).ToArray();
		var font = PaperTheme.SansSemiBold;
		const int size = 12;
		float width = font.GetStringSize(name, fontSize: size).X;
		var inside = new Rect2(Vector2.Zero, Size).Grow(-Margin - 6);
		(Vector2 Start, Vector2 Along, float Score)? best = null;
		for (int leg = 0; leg + 1 < street.Length; leg++) {
			Vector2 a = street[leg], b = street[leg + 1];
			if (b.X < a.X || Mathf.Abs(b.X - a.X) < 4 && b.Y > a.Y) (a, b) = (b, a);
			float length = a.DistanceTo(b);
			if (length < width + 4) continue;
			var along = (b - a) / length;
			for (float at = 2; at + width <= length - 2; at += 12) {
				var start = a + along * at;
				var letters = Enumerable.Range(0, (int)(width / 8) + 2).Select(step => Letter(start, along, Math.Min(width, step * 8))).ToArray();
				if (letters.Any(spot => !inside.Encloses(spot) || taken.Any(other => spot.Intersects(other)))) continue;
				// Better out of the middle than with a cross street through it.
				float score = (start + along * width / 2).DistanceTo(Size / 2) + 150 * letters.Sum(spot => Crossings(spot, others));
				if (best == null || score < best.Value.Score) best = (start, along, score);
			}
		}
		if (best is not { } place) return;
		DrawSetTransform(place.Start, place.Along.Angle(), Vector2.One);
		DrawStringOutline(font, new Vector2(0, -6), name, fontSize: size, size: 5, modulate: new Color(Land, .95f));
		DrawString(font, new Vector2(0, -6), name, fontSize: size, modulate: MapInk);
		DrawSetTransform(Vector2.Zero, 0, Vector2.One);
		for (float step = 0; step <= width; step += 8) taken.Add(Letter(place.Start, place.Along, step));
	}

	/// <summary>The ground one letter covers, above the street line.</summary>
	private static Rect2 Letter(Vector2 start, Vector2 along, float at) =>
		new(start + along * at + new Vector2(along.Y, -along.X) * 10f - new Vector2(6, 6), new Vector2(12, 12));

	/// <summary>The corner for the town's name: one with no pin in it and as little printing as possible, or none at all.</summary>
	private Rect2? TitleBlock(TownMapLayout.Sheet sheet, List<Rect2> taken) {
		if (townName == null) return null;
		var size = new Vector2(Mathf.Clamp(PaperTheme.Lettering(LetteringStyle.Didone).GetStringSize(townName, fontSize: 24).X + 78, 170, 270), 62);
		const float inset = Margin + 10;
		return new[] { new Vector2(inset, Size.Y - inset - size.Y), Size - size - new Vector2(inset, inset), new Vector2(Size.X - inset - size.X, inset), new Vector2(inset, inset) }
			.Select(corner => new Rect2(corner, size)).Where(rect => !taken.Any(other => rect.Grow(6).Intersects(other)))
			.OrderBy(rect => sheet.Labels.Count(label => rect.Grow(14).HasPoint(new Vector2(label.X, label.Y) * Size))).Cast<Rect2?>().FirstOrDefault();
	}

	private void DrawTitleBlock(Rect2 block) {
		DrawRect(block, new Color("f6ecd0"));
		DrawRect(block, MapInk, false, 2);
		DrawRect(block.Grow(-4), new Color(MapInk, .7f), false, 1);
		// The compass: a ring, a two-tone needle, and north at the top, as every sheet is drawn.
		var hub = new Vector2(block.Position.X + 33, block.GetCenter().Y + 5);
		DrawArc(hub, 15, 0, Mathf.Tau, 32, MapInk, 1.3f, true);
		DrawColoredPolygon(new[] { hub + new Vector2(0, -19), hub + new Vector2(5, 0), hub + new Vector2(-5, 0) }, DistrictInk);
		DrawColoredPolygon(new[] { hub + new Vector2(0, 19), hub + new Vector2(5, 0), hub + new Vector2(-5, 0) }, MapInk);
		DrawString(PaperTheme.SerifBold, hub + new Vector2(-5, -20), "N", fontSize: 12, modulate: MapInk);
		var face = PaperTheme.Lettering(LetteringStyle.Didone);
		DrawString(face, block.Position + new Vector2(60, 32), townName, HorizontalAlignment.Left, block.Size.X - 70, 24, MapInk);
		DrawString(PaperTheme.SerifItalic, block.Position + new Vector2(60, 49), "Street Map", fontSize: 14, modulate: DistrictInk);
	}

	/// <summary>The white margin with its letters and figures, and a double rule inside it.</summary>
	private void DrawBorder(Rect2 bounds) {
		var paper = new Color("f3e8c9");
		// Two pixels over the edge, or the shoreline there shows as a sliver.
		DrawRect(new Rect2(-2, -2, Size.X + 4, Margin + 2), paper);
		DrawRect(new Rect2(-2, Size.Y - Margin, Size.X + 4, Margin + 2), paper);
		DrawRect(new Rect2(-2, -2, Margin + 2, Size.Y + 4), paper);
		DrawRect(new Rect2(Size.X - Margin, -2, Margin + 2, Size.Y + 4), paper);
		var inner = bounds.Grow(-Margin);
		DrawRect(inner, MapInk, false, 2);
		DrawRect(inner.Grow(-4), new Color(MapInk, .55f), false, 1);
		var font = PaperTheme.TypedBold;
		void Mark(string text, Vector2 centre) =>
			DrawString(font, centre + new Vector2(-font.GetStringSize(text, fontSize: 13).X / 2, 5), text, fontSize: 13, modulate: MapInk);
		for (int i = 0; i < GridColumns; i++) {
			float x = inner.Position.X + (i + .5f) * inner.Size.X / GridColumns, tick = inner.Position.X + (i + 1) * inner.Size.X / GridColumns;
			string letter = ((char)('A' + i)).ToString();
			Mark(letter, new Vector2(x, Margin / 2)); Mark(letter, new Vector2(x, Size.Y - Margin / 2));
			if (i == GridColumns - 1) break;
			DrawLine(new Vector2(tick, 5), new Vector2(tick, Margin), MapInk, 1.2f); DrawLine(new Vector2(tick, Size.Y - Margin), new Vector2(tick, Size.Y - 5), MapInk, 1.2f);
		}
		for (int i = 0; i < GridRows; i++) {
			float y = inner.Position.Y + (i + .5f) * inner.Size.Y / GridRows, tick = inner.Position.Y + (i + 1) * inner.Size.Y / GridRows;
			Mark((i + 1).ToString(), new Vector2(Margin / 2, y)); Mark((i + 1).ToString(), new Vector2(Size.X - Margin / 2, y));
			if (i == GridRows - 1) break;
			DrawLine(new Vector2(5, tick), new Vector2(Margin, tick), MapInk, 1.2f); DrawLine(new Vector2(Size.X - Margin, tick), new Vector2(Size.X - 5, tick), MapInk, 1.2f);
		}
		DrawFolds(this, new Vector2(Size.X, Margin), 4, 1);
		DrawTextureRect(PaperTextures.Grain, bounds, true);
	}

	/// <summary>Creases: alternate folds catch the light on opposite sides, and the ink has worn off along the ridge.</summary>
	internal static void DrawFolds(CanvasItem canvas, Vector2 size, int panels, int rows) {
		void Shade(Rect2 rect, bool upright, bool raised) {
			Color dark = new(.2f, .12f, .03f, .13f), clear = new(.2f, .12f, .03f, 0);
			var corners = new[] { rect.Position, new Vector2(rect.End.X, rect.Position.Y), rect.End, new Vector2(rect.Position.X, rect.End.Y) };
			canvas.DrawPolygon(corners, raised ? upright ? new[] { dark, clear, clear, dark } : new[] { dark, dark, clear, clear }
				: upright ? new[] { clear, dark, dark, clear } : new[] { clear, clear, dark, dark });
		}
		for (int i = 1; i < panels; i++) {
			float x = Mathf.Round(size.X * i / panels);
			bool raised = i % 2 == 1;
			Shade(new Rect2(raised ? x : x - 26, 0, 26, size.Y), true, raised);
			canvas.DrawLine(new Vector2(x, 0), new Vector2(x, size.Y), new Color(1, .98f, .9f, .55f), 1.6f);
		}
		for (int i = 1; i < rows; i++) {
			float y = Mathf.Round(size.Y * i / rows);
			Shade(new Rect2(0, y, size.X, 24), false, true);
			canvas.DrawLine(new Vector2(0, y), new Vector2(size.X, y), new Color(1, .98f, .9f, .55f), 1.6f);
		}
	}
}

/// <summary>A pushpin seen from above: its shadow on the paper, a coloured head and the light on it. A place with something
/// on today wears a pale collar; the one you're reading about stands in a stroke of highlighter.</summary>
public partial class PushPinStyle : StyleBox {
	public Color Head = new("9c2f25");
	public bool Busy, Lit;

	public override void _Draw(Rid canvas, Rect2 rect) {
		var middle = rect.GetCenter();
		float radius = Mathf.Min(12f, rect.Size.Y / 2f);
		if (Lit) RenderingServer.CanvasItemAddCircle(canvas, middle, radius + 7f, new Color("f3d74e", .85f), true);
		RenderingServer.CanvasItemAddCircle(canvas, middle + new Vector2(2.5f, 4f), radius + 1f, new Color(0, 0, 0, .28f), true);
		if (Busy) {
			RenderingServer.CanvasItemAddCircle(canvas, middle, radius + 4f, Head.Darkened(.25f), true);
			RenderingServer.CanvasItemAddCircle(canvas, middle, radius + 2.4f, new Color("fbf0cf"), true);
		}
		RenderingServer.CanvasItemAddCircle(canvas, middle, radius, Head.Darkened(.35f), true);
		RenderingServer.CanvasItemAddCircle(canvas, middle + new Vector2(-.5f, -.7f), radius - 1.4f, Head, true);
		RenderingServer.CanvasItemAddCircle(canvas, middle + new Vector2(-radius * .36f, -radius * .42f), radius * .3f, new Color(1, 1, 1, .32f), true);
	}
}

/// <summary>The strip printed under the map: what each pin means. Pressing a line leaves only those pins in.</summary>
public partial class MapKeyStrip : PanelContainer {
	private readonly HFlowContainer lines = new() { MouseFilter = MouseFilterEnum.Ignore };

	public MapKeyStrip() {
		Name = "MapKey";
		var paper = new StyleBoxFlat { BgColor = new Color("f3e8c9"), ContentMarginLeft = 16, ContentMarginRight = 10, ContentMarginTop = 5, ContentMarginBottom = 7 };
		AddThemeStyleboxOverride("panel", paper);
		lines.AddThemeConstantOverride("h_separation", 12);
		lines.AddThemeConstantOverride("v_separation", 3);
		AddChild(lines);
	}

	public override void _Draw() => CityShopMap.DrawFolds(this, Size, 4, 1);

	internal void Add(string caption, CityShopMap.Kind? kind, string glyph, bool chosen, Action press) {
		Control line;
		float left = kind == null ? 6f : 37f;
		if (press == null) {
			var label = new Label { Text = caption, VerticalAlignment = VerticalAlignment.Center };
			label.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = left, ContentMarginRight = 6 });
			label.AddThemeColorOverride("font_color", PaperTheme.Ink);
			line = label;
		} else {
			var button = new Button { Text = caption, MouseDefaultCursorShape = CursorShape.PointingHand,
				TooltipText = kind == null ? "Every pin on the map." : "Leave only these pins in." };
			button.AddThemeStyleboxOverride("normal", chosen ? PenLineStyle.Make(GreasePencil.RedGrease, left: left, right: 6) : new StyleBoxEmpty { ContentMarginLeft = left, ContentMarginRight = 6 });
			foreach (string state in new[] { "hover", "pressed", "hover_pressed" })
				button.AddThemeStyleboxOverride(state, PenLineStyle.Make(new Color(GreasePencil.RedGrease, chosen ? 1f : .55f), left: left, right: 6));
			button.AddThemeStyleboxOverride("focus", PenLineStyle.Make(PaperTheme.Ink, ring: true));
			foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
				button.AddThemeColorOverride(key, PaperTheme.Ink);
			button.Pressed += press;
			line = button;
		}
		line.AddThemeFontOverride("font", PaperTheme.TypedBold);
		line.AddThemeFontSizeOverride("font_size", 14);
		line.CustomMinimumSize = new Vector2(0, 32);
		if (kind is { } shown) {
			var pin = new Label { Text = glyph, Position = new Vector2(4, 4), Size = new Vector2(24, 24), MouseFilter = MouseFilterEnum.Ignore,
				HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
			pin.AddThemeStyleboxOverride("normal", new PushPinStyle { Head = CityShopMap.PinInk(shown) });
			pin.AddThemeFontOverride("font", PaperTheme.SansBold);
			pin.AddThemeFontSizeOverride("font_size", 12);
			pin.AddThemeColorOverride("font_color", new Color("fbf4df"));
			line.AddChild(pin);
		}
		lines.AddChild(line);
	}
}
