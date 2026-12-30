using Godot;

/// <summary>A word somebody marked by hand: underlined, or ringed, in one pen. It stands in for a button's box where the
/// words are written or printed on the paper itself. The wander is hashed, never random, so a redraw is stable.</summary>
public partial class PenLineStyle : StyleBox {
	public Color Ink = new("294b66");
	public bool Ring;
	public float Width = 2.2f;

	public static PenLineStyle Make(Color ink, bool ring = false, float left = 4f, float right = 8f, float vertical = 3f) => new() {
		Ink = ink, Ring = ring, ContentMarginLeft = left, ContentMarginRight = right, ContentMarginTop = vertical, ContentMarginBottom = vertical
	};

	public override void _Draw(Rid canvas, Rect2 rect) {
		float seed = (int)rect.Size.X % 7;
		var points = new Vector2[Ring ? 48 : 14];
		for (int i = 0; i < points.Length; i++) {
			float turn = i / (float)(points.Length - 1);
			if (Ring) {
				float angle = -2.4f + turn * Mathf.Tau * 1.08f, drift = 1f + 0.03f * Mathf.Sin(turn * 9f + seed) + 0.03f * turn;
				points[i] = rect.GetCenter() + new Vector2(Mathf.Cos(angle) * (rect.Size.X / 2f + 2f), Mathf.Sin(angle) * (rect.Size.Y / 2f - 1f)) * drift;
			} else points[i] = new Vector2(rect.Position.X + 2f + turn * (rect.Size.X - 6f), rect.End.Y - 2f + Mathf.Sin(turn * 5f + seed) * 1.3f);
		}
		RenderingServer.CanvasItemAddPolyline(canvas, points, new[] { Ink }, Width, true);
	}
}
