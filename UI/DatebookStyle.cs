using Godot;

/// <summary>The boards of the diary: worn oxblood leather, stitched round the edge, showing past the pages on every side.</summary>
public partial class DatebookCover : StyleBox {
	private static readonly Color Leather = new("4a2018");
	private StyleBoxFlat board;

	public override void _Draw(Rid canvas, Rect2 rect) {
		board ??= new StyleBoxFlat { BgColor = Leather, BorderColor = new Color("220d09"), ShadowColor = new Color(0, 0, 0, .55f), ShadowSize = 20, ShadowOffset = new Vector2(0, 10) };
		board.SetBorderWidthAll(2);
		board.SetCornerRadiusAll(10);
		board.Draw(canvas, rect);
		RenderingServer.CanvasItemAddTextureRect(canvas, rect.Grow(-3), PaperTextures.Falloff.GetRid(), false, Colors.White);
		var seam = rect.Grow(-8);
		var thread = new Color("b98a5a", .75f);
		for (float x = seam.Position.X + 6; x < seam.End.X - 9; x += 11) foreach (float y in new[] { seam.Position.Y, seam.End.Y })
			RenderingServer.CanvasItemAddLine(canvas, new Vector2(x, y), new Vector2(x + 6, y), thread, 2f);
		for (float y = seam.Position.Y + 6; y < seam.End.Y - 9; y += 11) foreach (float x in new[] { seam.Position.X, seam.End.X })
			RenderingServer.CanvasItemAddLine(canvas, new Vector2(x, y), new Vector2(x, y + 6), thread, 2f);
	}
}

/// <summary>One page of the open diary: the rest of the year stacked under its outer edge, and the paper falling into shadow
/// where it runs into the spine.</summary>
public partial class DatebookPage : StyleBox {
	/// <summary>The left-hand page has its spine on the right.</summary>
	public bool Left;

	public static DatebookPage Make(bool left) => new() { Left = left,
		ContentMarginLeft = left ? 26 : 46, ContentMarginRight = left ? 46 : 26, ContentMarginTop = 20, ContentMarginBottom = 16 };

	public override void _Draw(Rid canvas, Rect2 rect) {
		for (int i = 3; i > 0; i--) {
			var leaf = new Rect2(rect.Position + new Vector2(Left ? -i * 2 : 0, i), rect.Size + new Vector2(i * 2, i));
			RenderingServer.CanvasItemAddRect(canvas, leaf, new Color(i % 2 == 0 ? "b39d71" : "dccca4"));
		}
		RenderingServer.CanvasItemAddRect(canvas, rect, new Color("f3e9cf"));
		RenderingServer.CanvasItemAddTextureRect(canvas, rect, PaperTextures.Falloff.GetRid(), false, new Color(1, 1, 1, .5f));
		const int folds = 14;
		for (int i = 0; i < folds; i++) {
			float width = 46f * (1f - i / (float)folds);
			RenderingServer.CanvasItemAddRect(canvas, new Rect2(Left ? rect.End.X - width : rect.Position.X, rect.Position.Y, width, rect.Size.Y), new Color(.24f, .15f, .06f, .028f));
		}
	}
}

/// <summary>The stroke down the hours something will take, in the same pen it was written with.</summary>
public partial class DatebookHours : Control {
	public Color Ink;
	public bool Starts, Ends;

	public override void _Draw() {
		float x = Size.X / 2f, top = Starts ? 7f : 0f, end = Size.Y - (Ends ? 5f : 0f);
		DrawLine(new Vector2(x, top), new Vector2(x, end), Ink, 2.6f, true);
		if (Starts) DrawLine(new Vector2(x, top), new Vector2(x + 6, top), Ink, 2.6f, true);
		if (Ends) DrawLine(new Vector2(x, end), new Vector2(x + 6, end), Ink, 2.6f, true);
	}
}
