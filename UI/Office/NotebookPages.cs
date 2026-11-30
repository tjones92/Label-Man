using Godot;

/// <summary>Projects the live notebook page during the swing and restores its native hit areas when it lands.</summary>
public partial class NotebookPages : Control {
	private const float Raised = 1.43f;
	private readonly Control paper;
	private readonly CanvasGroup projection;
	private readonly ShaderMaterial material;
	private Tween swing;
	private float angle;

	public NotebookPages(Control paper) {
		this.paper = paper;
		MouseFilter = MouseFilterEnum.Ignore;
		material = new ShaderMaterial { Shader = GD.Load<Shader>("res://UI/Office/notebook_page.gdshader") };
		projection = new CanvasGroup { FitMargin = 18, ClearMargin = 24 };
		AddChild(projection);
		projection.AddChild(paper);
		var edges = new NotebookPaperEdges { MouseFilter = MouseFilterEnum.Ignore };
		projection.AddChild(edges);
		paper.MinimumSizeChanged += () => CustomMinimumSize = paper.GetCombinedMinimumSize();
		Resized += () => {
			paper.Size = edges.Size = Size;
			material.SetShaderParameter("paper_size", Size);
		};
		CustomMinimumSize = paper.GetCombinedMinimumSize();
	}

	public void Swing(bool open) {
		swing?.Kill();
		if (open && !Visible) {
			SetAngle(Raised);
			Show();
		}
		paper.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;
		paper.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Disabled;
		projection.Material = material;
		swing = CreateTween().SetTrans(Tween.TransitionType.Sine);
		if (open) {
			// Gravity carries the sheets through vertical. The weight at the bottom makes the rebound small and quick.
			float dropTime = Mathf.Lerp(.10f, .32f, Mathf.Clamp(angle / Raised, 0, 1));
			TweenAngle(-.13f, dropTime, Tween.EaseType.In);
			swing.TweenCallback(Callable.From(() => {
				if (IsVisibleInTree()) OfficeFoley.Play(this, "paper", -20f);
			}));
			TweenAngle(.056f, .095f, Tween.EaseType.Out);
			TweenAngle(0, .13f, Tween.EaseType.Out);
		} else {
			float liftTime = Mathf.Lerp(.27f, .10f, Mathf.Clamp(angle / Raised, 0, 1));
			TweenAngle(Raised, liftTime, Tween.EaseType.InOut);
		}
		swing.TweenCallback(Callable.From(() => {
			if (!open) Hide();
			projection.Material = null;
			paper.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Inherited;
			paper.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Inherited;
		}));
	}

	private void TweenAngle(float target, float seconds, Tween.EaseType ease) {
		// The first leg starts at the current angle, even when a click reverses the running motion.
		float from = angle;
		swing.TweenCallback(Callable.From(() => from = angle));
		swing.TweenMethod(Callable.From((float blend) => SetAngle(Mathf.Lerp(from, target, blend))), 0f, 1f, seconds)
			.SetEase(ease);
	}

	private void SetAngle(float radians) {
		angle = radians;
		material.SetShaderParameter("hinge_angle", angle);
	}
}

public partial class NotebookPaperEdges : Control {
	public override void _Ready() => Resized += QueueRedraw;

	public override void _Draw() {
		DrawRect(new Rect2(1, Size.Y + 1, Size.X - 2, 4), new Color("c5b592"));
		DrawLine(new Vector2(2, Size.Y + 2), new Vector2(Size.X - 2, Size.Y + 2), new Color("aa9874"));
		DrawLine(new Vector2(23, 1), new Vector2(23, Size.Y - 1), new Color(0.65f, 0.29f, 0.19f, .24f));
		for (int i = 0; i < 5; i++)
			DrawCircle(new Vector2(Mathf.Lerp(30, Size.X - 30, i / 4f), 11), 6, new Color("453b2c"), antialiased: true);
	}
}
