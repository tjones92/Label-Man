using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A folding street map for local travel: the town printed in three inks, with a pushpin at every place you know.</summary>
public partial class CityShopMap : Control {
	internal enum Kind { Office, Venue, Shop, Radio, Studio, BandRoom, Trade }
	internal sealed record Stop(string Id, string Name, Kind Category, bool Active = false, bool Muted = false, string Note = null);
	private readonly List<(Button Button, Vector2 Point)> pins = new();
	private TownMapLayout layout;
	private Stop selected;
	private string origin, townName;
	internal bool UsesDedicatedLayout => layout?.UsesDedicatedLayout == true;
	internal CityShopMap() {
		CustomMinimumSize = new Vector2(500, 340);
		SizeFlagsVertical = SizeFlags.ExpandFill;
		MouseFilter = MouseFilterEnum.Ignore;
		ClipContents = true;
		Resized += PositionPins;
	}

	internal void SetLocations(TownMapLayout layout, IReadOnlyList<Stop> stops, string originId, string selectedId, string initial,
			Func<Stop, bool> visible, Action<string> select, string town = null) {
		this.layout = layout;
		townName = town;
		origin = originId;
		selected = stops.FirstOrDefault(stop => stop.Id == selectedId);
		foreach (var stop in stops) {
			if (!visible(stop) || !layout.Positions.TryGetValue(stop.Id, out var point)) continue;

			bool chosen = stop == selected;
			string glyph = Glyph(stop.Category, initial);
			var pin = new Button {
				Name = (stop.Category == Kind.Shop ? "ShopPin_" : "TownPin_") + stop.Id, Text = glyph,
				TooltipText = stop.Name + (stop.Id == origin ? " · You are here" : "") + (stop.Note == null ? "" : "\n" + stop.Note),
				Size = new Vector2(30, 30), MouseDefaultCursorShape = CursorShape.PointingHand
			};
			pin.AddThemeFontOverride("font", PaperTheme.SansBold);
			PushPinStyle Head(bool lit) => new() { Head = stop.Muted ? new Color("9b917c") : PinInk(stop.Category), Busy = stop.Active, Lit = lit };
			pin.AddThemeStyleboxOverride("normal", Head(chosen));
			foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) pin.AddThemeStyleboxOverride(state, Head(true));
			pin.AddThemeStyleboxOverride("focus", new StyleBoxFlat { DrawCenter = false, BorderColor = new Color("2b2115"),
				BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
				CornerRadiusTopLeft = 17, CornerRadiusTopRight = 17, CornerRadiusBottomLeft = 17, CornerRadiusBottomRight = 17,
				ExpandMarginLeft = 2, ExpandMarginRight = 2, ExpandMarginTop = 2, ExpandMarginBottom = 2 });
			foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
				pin.AddThemeColorOverride(key, new Color("fbf4df"));
			pin.AddThemeFontSizeOverride("font_size", 14);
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

	internal static string Glyph(Kind kind, string initial) => kind switch {
		Kind.Office => initial, Kind.Venue => "◆", Kind.Shop => "●", Kind.Radio => "▲", Kind.Trade => "◇", _ => "■"
	};

	internal static Color PinInk(Kind kind) => kind switch {
		Kind.Venue => new("9c2f25"), Kind.Shop => new("a25a1c"), Kind.Trade => new("6a6128"), Kind.Radio => new("285469"),
		Kind.Office => new("34563f"), _ => new("5a4a78")
	};

	private Vector2[] FitToMap(Vector2[] points) => Array.ConvertAll(points, p => p * Size);

	private void PositionPins() {
		foreach (var (button, point) in pins) button.Position = point * Size - button.Size / 2;
		QueueRedraw();
	}
}
