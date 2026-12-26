using Godot;

/// <summary>A flat box a reel of tape is kept in: coloured board, a darker spine down the left, and the typed label pasted on it.</summary>
public partial class TapeBoxStyle : StyleBox {
	private static readonly Color[] Boards = { new("6d2f28"), new("2f4a55"), new("7a6238"), new("4b5238"), new("55483f") };
	public Color Board;
	private readonly StyleBoxFlat box = new() { BorderColor = new Color("1a120c"), ShadowColor = new Color(0, 0, 0, .5f), ShadowSize = 5, ShadowOffset = new Vector2(2, 3) };

	public static TapeBoxStyle Make(string key) => new() { Board = Boards[Portraits.Hash(key) % (uint)Boards.Length],
		ContentMarginLeft = 32, ContentMarginRight = 18, ContentMarginTop = 16, ContentMarginBottom = 16 };

	public override void _Draw(Rid canvas, Rect2 rect) {
		box.BgColor = Board;
		box.SetBorderWidthAll(1);
		box.SetCornerRadiusAll(2);
		box.Draw(canvas, rect);
		RenderingServer.CanvasItemAddRect(canvas, new Rect2(rect.Position + Vector2.One, new Vector2(13, rect.Size.Y - 2)), Board.Darkened(.3f));
		RenderingServer.CanvasItemAddRect(canvas, new Rect2(rect.Position.X + 14, rect.Position.Y + 1, 2, rect.Size.Y - 2), new Color(1, 1, 1, .13f));
		RenderingServer.CanvasItemAddTextureRect(canvas, rect.Grow(-1), PaperTextures.Falloff.GetRid(), false, Colors.White);
		var label = new Rect2(rect.Position + new Vector2(23, 8), rect.Size - new Vector2(32, 16));
		RenderingServer.CanvasItemAddRect(canvas, label, new Color("efe5c9"));
		RenderingServer.CanvasItemAddRect(canvas, new Rect2(label.Position, new Vector2(label.Size.X, 3)), new Color("a8322a"));
	}
}

/// <summary>The steel shelving in the vault. The boxes' grid draws its own shelf edges (<see cref="Shelves"/>), since only it
/// knows where each row ends.</summary>
public static class VaultShelving {
	public static StyleBoxFlat Bay(bool wood = false) {
		var bay = new StyleBoxFlat { BgColor = new Color(wood ? "2a1a10" : "2b302d"), BorderColor = new Color(wood ? "6b4526" : "6e7871"), ContentMarginLeft = 22, ContentMarginRight = 22, ContentMarginTop = 18, ContentMarginBottom = 20,
			ShadowColor = new Color(0, 0, 0, .35f), ShadowSize = 6, ShadowOffset = new Vector2(1, 3) };
		bay.BorderWidthLeft = bay.BorderWidthRight = 8;
		bay.BorderWidthTop = 3;
		return bay;
	}

	public static void Shelves(GridContainer grid, bool wood = false) => grid.Draw += () => {
		for (int first = 0; first < grid.GetChildCount(); first += grid.Columns) {
			float end = 0f;
			for (int i = first; i < Mathf.Min(first + grid.Columns, grid.GetChildCount()); i++) if (grid.GetChild(i) is Control box) end = Mathf.Max(end, box.Position.Y + box.Size.Y);
			grid.DrawRect(new Rect2(-14, end, grid.Size.X + 28, 4), new Color(wood ? "9a6a3c" : "98a39b"));
			grid.DrawRect(new Rect2(-14, end + 4, grid.Size.X + 28, 6), new Color(wood ? "6b4526" : "5e6861"));
			grid.DrawRect(new Rect2(-14, end + 10, grid.Size.X + 28, 5), new Color(0, 0, 0, .35f));
		}
	};
}

/// <summary>A document that has been folded for an envelope or a filing drawer: any stock, with the two creases still in it.</summary>
public partial class FoldedPaperStyle : StyleBox {
	private PaperStyleBox sheet;

	public static FoldedPaperStyle Make(Color stock, Color edge, int x = 18, int y = 14) => new() { sheet = PaperStyleBox.Sheet(stock, 0, 0, 5, edge),
		ContentMarginLeft = x, ContentMarginRight = x, ContentMarginTop = y, ContentMarginBottom = y };

	public override void _Draw(Rid canvas, Rect2 rect) {
		sheet.Burn = .5f; sheet.Falloff = .4f; sheet.ShadowAlpha = .3f;
		sheet.Draw(canvas, rect);
		for (int fold = 1; fold < 3; fold++) {
			float y = Mathf.Round(rect.Position.Y + rect.Size.Y * fold / 3f), left = rect.Position.X + 1, width = rect.Size.X - 2;
			for (int i = 0; i < 5; i++) RenderingServer.CanvasItemAddRect(canvas, new Rect2(left, y - 2 * (i + 1), width, 2), new Color(.2f, .13f, .05f, .075f - i * .014f));
			RenderingServer.CanvasItemAddRect(canvas, new Rect2(left, y, width, 2), new Color(1, 1, 1, .28f));
		}
	}
}

/// <summary>A manila shipping tag: two corners cut, a reinforced hole, and the string through it.</summary>
public partial class ShippingTagStyle : StyleBox {
	public static ShippingTagStyle Make() => new() { ContentMarginLeft = 80, ContentMarginRight = 16, ContentMarginTop = 12, ContentMarginBottom = 12 };

	public override void _Draw(Rid canvas, Rect2 rect) {
		float l = rect.Position.X + 22, r = rect.End.X, t = rect.Position.Y, b = rect.End.Y;
		const float cut = 24f;
		var shape = new Vector2[] { new(l + cut, t), new(r, t), new(r, b), new(l + cut, b), new(l, b - cut), new(l, t + cut) };
		void Fill(Vector2 by, Color color) => RenderingServer.CanvasItemAddPolygon(canvas, System.Array.ConvertAll(shape, p => p + by), System.Array.ConvertAll(shape, _ => color));
		Fill(new Vector2(2, 4), new Color(0, 0, 0, .22f));
		Fill(Vector2.Zero, new Color("dfc084"));
		var edge = new Vector2[shape.Length + 1];
		shape.CopyTo(edge, 0); edge[^1] = shape[0];
		RenderingServer.CanvasItemAddPolyline(canvas, edge, new[] { new Color("8a6a34") }, 1.5f, true);
		var hole = new Vector2(l + 28, (t + b) / 2f);
		RenderingServer.CanvasItemAddCircle(canvas, hole, 13, new Color("a8432f"), true);
		RenderingServer.CanvasItemAddCircle(canvas, hole, 6, new Color("4a3418"), true);
		RenderingServer.CanvasItemAddPolyline(canvas, new Vector2[] { hole, hole + new Vector2(-14, -7), hole + new Vector2(-27, 3), hole + new Vector2(-34, 16) }, new[] { new Color("8f7a50") }, 2.5f, true);
	}
}

/// <summary>A printed box to tick, and the pencil in it. Stands in for a button's face.</summary>
public partial class TickBoxStyle : StyleBox {
	public bool Ticked;
	public Color Ink = new("5a4a36");

	public static TickBoxStyle Make(bool ticked, bool hot = false) => new() { Ticked = ticked, Ink = new Color(hot ? "912e22" : "5a4a36"),
		ContentMarginLeft = 26, ContentMarginRight = 14, ContentMarginTop = 4, ContentMarginBottom = 4 };

	public override void _Draw(Rid canvas, Rect2 rect) {
		var box = new Rect2(rect.Position.X + 3, Mathf.Round(rect.GetCenter().Y - 7), 15, 15);
		RenderingServer.CanvasItemAddRect(canvas, box, new Color("fbf4df"));
		RenderingServer.CanvasItemAddPolyline(canvas, new[] { box.Position, new Vector2(box.End.X, box.Position.Y), box.End, new Vector2(box.Position.X, box.End.Y), box.Position }, new[] { Ink }, 2f);
		if (Ticked) RenderingServer.CanvasItemAddPolyline(canvas, new[] { box.Position + new Vector2(2, 7), box.Position + new Vector2(6, 13), box.Position + new Vector2(18, -4) }, new[] { new Color("23364f") }, 3f, true);
	}
}
