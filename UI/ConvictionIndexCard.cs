using System;
using Godot;

public partial class ConvictionIndexCard : Button {
	private const int FaceWidth = 240, FaceHeight = 324;
	private SubViewport faceViewport;
	private MeshInstance3D trayCard;
	private Vector2[] hitArea;
	private Action refreshTray;
	private bool invited;
	private static readonly Shader PaperMaterial = new() {
		Code = """
			shader_type spatial;
			uniform sampler2D face : source_color, filter_linear;
			uniform float glow = 0.0;
			void fragment() {
				vec4 paper = texture(face, UV);
				vec2 corner = max(abs(UV - vec2(0.5)) - vec2(0.477), vec2(0.0));
				float value = dot(paper.rgb, vec3(0.2126, 0.7152, 0.0722));
				vec3 ink = mix(vec3(value), paper.rgb, 0.82);
				ALBEDO = ink * 0.83;
				EMISSION = ink * (0.035 + glow);
				ROUGHNESS = 0.88;
				SPECULAR = 0.12;
				ALPHA = paper.a * (1.0 - step(0.023, length(corner)));
				ALPHA_SCISSOR_THRESHOLD = 0.4;
			}
			"""
	};

	public override void _Ready() {
		MouseEntered += UpdateLift;
		MouseExited += UpdateLift;
		FocusEntered += UpdateLift;
		FocusExited += UpdateLift;
	}

	private void UpdateLift() {
		if (trayCard == null) return;
		Vector3 pos = trayCard.Position;
		pos.Y = invited || IsHovered() || HasFocus() ? .007f : .0015f;
		trayCard.Position = pos;
		refreshTray?.Invoke();
	}

	public override bool _HasPoint(Vector2 point) => hitArea != null && Geometry2D.IsPointInPolygon(point, hitArea);

	public override void _ExitTree() {
		if (!IsInstanceValid(trayCard)) return;
		trayCard.GetParent()?.RemoveChild(trayCard);
		trayCard.QueueFree();
	}

	internal void PlaceInTray(Node3D tray, Vector3 position, Vector2 size, Action refresh) {
		refreshTray = refresh;
		var material = new ShaderMaterial { Shader = PaperMaterial };
		material.SetShaderParameter("face", faceViewport.GetTexture());
		trayCard = new MeshInstance3D {
			Mesh = new QuadMesh { Size = size },
			MaterialOverride = material,
			RotationDegrees = new Vector3(-90, 0, 0),
			Position = position
		};
		tray.AddChild(trayCard);
	}

	internal void SetHitArea(Vector2[] corners) {
		var bounds = new Rect2(corners[0], Vector2.Zero);
		foreach (Vector2 corner in corners) bounds = bounds.Expand(corner);
		Position = bounds.Position;
		Size = bounds.Size;
		hitArea = Array.ConvertAll(corners, corner => corner - Position);
	}

	internal bool Covers(Vector2 point) => _HasPoint(point - Position);

	/// <summary>Lifts and warms the slot while a loose card is held over it.</summary>
	internal void SetInvited(bool invited) {
		if (trayCard?.MaterialOverride is not ShaderMaterial material || this.invited == invited) return;
		this.invited = invited;
		material.SetShaderParameter("glow", invited ? .9f : 0f);
		UpdateLift();
	}

	private Control NewSurface() {
		var clear = new StyleBoxEmpty();
		foreach (string state in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(state, clear);
		faceViewport = new SubViewport {
			Size = new Vector2I(FaceWidth * 2, FaceHeight * 2),
			TransparentBg = true,
			GuiDisableInput = true,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Once
		};
		AddChild(faceViewport);
		var surface = new Control {
			Size = new Vector2(FaceWidth, FaceHeight) * 2,
			MouseFilter = MouseFilterEnum.Ignore,
			Theme = Theme ?? PaperTheme.Build()
		};
		faceViewport.AddChild(surface);
		return surface;
	}

	internal void SetBack() {
		TooltipText = "Turn it over";
		NewSurface().AddChild(ConvictionCardFace.Back(FaceWidth * 2));
	}

	internal void SetSlot(bool add) {
		TooltipText = add ? "Put the loose card here" : "Convictions come from running your label.";
		var outline = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color("e9c790") };
		outline.SetBorderWidthAll(4);
		outline.SetCornerRadiusAll(18);
		var slot = new Panel { MouseFilter = MouseFilterEnum.Ignore };
		slot.AddThemeStyleboxOverride("panel", outline);
		NewSurface().AddChild(slot);
		slot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		var caption = UIManager.DrawerLabel(add ? "+ ADD CONVICTION" : "EMPTY SLOT\nEarned through play", 34, new Color("eed4aa"));
		caption.HorizontalAlignment = HorizontalAlignment.Center;
		caption.VerticalAlignment = VerticalAlignment.Center;
		caption.AddThemeFontOverride("font", PaperTheme.TypedBold);
		slot.AddChild(caption);
		caption.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	internal void SetCard(ConvictionCardSaveData card, int points, string artPath, string gain, string cost) {
		TooltipText = card.Offer.Title;
		NewSurface().AddChild(ConvictionCardFace.Front(FaceWidth * 2, artPath, gain, cost, Footer(card, points), faded: !card.IsHeld));
	}

	private static Control Footer(ConvictionCardSaveData card, int points) {
		if (card.IsClearing) return PencilTally.Of(points, PlayerDesk.ConvictionClearingTarget, 2);
		if (card.IsMulling) return PencilTally.Of(points, PlayerDesk.ConvictionMullingTarget, 2);
		if (card.Verdict == ConvictionVerdict.Unproven) return null;
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddChild(new RubberStamp().Set(card.Verdict.ToString(),
			card.Verdict == ConvictionVerdict.Vindicated ? new Color("23603d") : RubberStamp.Red, -.05f, 26));
		return row;
	}
}
