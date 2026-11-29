using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A schematic street atlas for local travel.</summary>
public partial class CityShopMap : Control {
	internal enum Kind { Office, Venue, Shop, Radio, Studio, BandRoom, Trade }
	internal sealed record Stop(string Id, string Name, Kind Category, bool Active = false, bool Muted = false, string Note = null);
	private readonly List<(Button Button, Vector2 Point)> pins = new();
	private TownMapLayout layout;
	private Stop selected;
	private string origin;
	internal bool UsesDedicatedLayout => layout?.UsesDedicatedLayout == true;
	private static readonly Color Land = new("eee1bd"), WaterInk = new("bdd0c5"), Road = new("aa9268"), MapInk = new("624e2f");
	internal CityShopMap() {
		CustomMinimumSize = new Vector2(500, 340);
		SizeFlagsVertical = SizeFlags.ExpandFill;
		MouseFilter = MouseFilterEnum.Ignore;
		ClipContents = true;
		Resized += PositionPins;
	}

	internal void SetLocations(TownMapLayout layout, IReadOnlyList<Stop> stops, string originId, string selectedId, string initial,
			Func<Stop, bool> visible, Action<string> select) {
		this.layout = layout;
		origin = originId;
		selected = stops.FirstOrDefault(stop => stop.Id == selectedId);
		foreach (var stop in stops) {
			if (!visible(stop) || !layout.Positions.TryGetValue(stop.Id, out var point)) continue;

			bool chosen = stop == selected;
			Color accent = stop.Category switch {
				Kind.Venue => new("8b392b"), Kind.Shop or Kind.Trade => new("753e26"), Kind.Radio => new("285469"),
				Kind.Office => new("34493b"), _ => new("545075")
			};
			string glyph = stop.Category switch {
				Kind.Office => initial, Kind.Venue => "◆", Kind.Shop => "●", Kind.Radio => "▲", Kind.Trade => "◇", _ => "■"
			};
			var pin = new Button {
				Name = (stop.Category == Kind.Shop ? "ShopPin_" : "TownPin_") + stop.Id, Text = glyph,
				TooltipText = stop.Name + (stop.Id == origin ? " · You are here" : "") + (stop.Note == null ? "" : "\n" + stop.Note),
				Size = new Vector2(30, 30), MouseDefaultCursorShape = CursorShape.PointingHand
			};
			pin.AddThemeFontOverride("font", PaperTheme.SansBold);
			pin.AddThemeStyleboxOverride("normal", PinStyle(chosen ? PaperTheme.Highlighter : stop.Muted ? new Color("d8ccb0") : PaperTheme.Field, accent, stop.Active));
			pin.AddThemeStyleboxOverride("hover", PinStyle(PaperTheme.Highlighter, accent, stop.Active));
			pin.AddThemeStyleboxOverride("pressed", PinStyle(PaperTheme.Highlighter, accent, stop.Active));
			pin.AddThemeColorOverride("font_color", stop.Muted ? new Color("716850") : accent);
			pin.AddThemeColorOverride("font_hover_color", accent);
			pin.AddThemeColorOverride("font_pressed_color", accent);
			pin.AddThemeColorOverride("font_focus_color", accent);
			pin.AddThemeFontSizeOverride("font_size", 16);
			pin.Pressed += () => select(stop.Id);
			pins.Add((pin, point));
			AddChild(pin);
		}
		PositionPins();
	}

	internal string District(string stopId) {
		if (!layout.Positions.TryGetValue(stopId, out var point)) return null;
		return layout.Plan.Labels.Where(label => label.IsDistrict && !label.Name.EndsWith("RIVER") && !label.Name.StartsWith("LAKE ")
				&& label.Name is not ("MICHIGAN AVE." or "WOODWARD" or "CENTRAL PARK"))
			.MinBy(label => new Vector2(label.X, label.Y).DistanceSquaredTo(point))?.Name;
	}

	private static StyleBoxFlat PinStyle(Color fill, Color ink, bool active) => new() {
		BgColor = fill, BorderColor = ink,
		BorderWidthLeft = active ? 3 : 1, BorderWidthRight = active ? 3 : 1,
		BorderWidthTop = active ? 3 : 1, BorderWidthBottom = active ? 3 : 1,
		CornerRadiusTopLeft = 15, CornerRadiusTopRight = 15, CornerRadiusBottomLeft = 15, CornerRadiusBottomRight = 15,
		ContentMarginLeft = 0, ContentMarginRight = 0, ContentMarginTop = 0, ContentMarginBottom = 0
	};

	private Vector2[] FitToMap(Vector2[] points) => Array.ConvertAll(points, p => p * Size);

	private void PositionPins() {
		foreach (var (button, point) in pins) button.Position = point * Size - button.Size / 2;
		QueueRedraw();
	}

	public override void _Draw() {
		if (layout == null) return;
		var sheet = layout.Plan;
		var bounds = new Rect2(Vector2.Zero, Size);
		DrawRect(bounds, Land);
		foreach (var water in sheet.Water) DrawColoredPolygon(FitToMap(water), WaterInk);
		foreach (var river in sheet.Rivers ?? Array.Empty<Vector2[]>()) DrawPolyline(FitToMap(river), WaterInk, 9, true);
		foreach (var street in sheet.Streets) DrawPolyline(FitToMap(street), Road, 2, true);
		var font = PaperTheme.TypedBold;
		foreach (var label in sheet.Labels) {
			float width = font.GetStringSize(label.Name, fontSize: 12).X;
			float left = Mathf.Min(label.X * Size.X, Size.X - width - 8);
			DrawString(font, new Vector2(left, label.Y * Size.Y), label.Name, fontSize: 12, modulate: MapInk);
		}
		if (layout.Positions.TryGetValue(origin, out var from)) {
			if (selected != null && selected.Id != origin && layout.Positions.TryGetValue(selected.Id, out var destination))
				DrawDashedLine(from * Size, destination * Size, new Color(MapInk, .5f), 1.5f, 5, true, true);
			DrawArc(from * Size, 19, 0, Mathf.Tau, 32, new Color("34493b"), 2, antialiased: true);
		}
		DrawRect(bounds.Grow(-0.5f), PaperTheme.Edge, false, 1);
	}
}
