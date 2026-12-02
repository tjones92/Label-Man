using System;
using Godot;

public partial class ConvictionIndexCard : Button {
	private const int FaceWidth = 240, FaceHeight = 324;
	private SubViewport faceViewport;
	private MeshInstance3D trayCard;
	private Vector2[] hitArea;
	private Action refreshTray;
	private static readonly Shader PaperMaterial = new() {
		Code = """
			shader_type spatial;
			uniform sampler2D face : source_color, filter_linear;
			void fragment() {
				vec4 paper = texture(face, UV);
				vec2 corner = max(abs(UV - vec2(0.5)) - vec2(0.477), vec2(0.0));
				float value = dot(paper.rgb, vec3(0.2126, 0.7152, 0.0722));
				vec3 ink = mix(vec3(value), paper.rgb, 0.82);
				ALBEDO = ink * 0.83;
				EMISSION = ink * 0.035;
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
		pos.Y = IsHovered() || HasFocus() ? .007f : .0015f;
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

	internal void SetCard(ConvictionCardSaveData card, string status, string artPath, string gain, string cost, bool add) {
		var clear = new StyleBoxEmpty();
		foreach (string state in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(state, clear);
		var outline = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color("e9c790") };
		outline.SetBorderWidthAll(2);
		outline.SetCornerRadiusAll(9);
		TooltipText = card?.Offer.Title ?? (add ? "Adopt an earned conviction" : "Earn convictions by running your label.");
		faceViewport = new SubViewport {
			Size = new Vector2I(FaceWidth * 2, FaceHeight * 2),
			TransparentBg = true,
			GuiDisableInput = true,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Once
		};
		AddChild(faceViewport);
		var surface = new Control {
			Size = new Vector2(FaceWidth, FaceHeight),
			Scale = new Vector2(2, 2),
			MouseFilter = MouseFilterEnum.Ignore,
			Theme = Theme ?? PaperTheme.Build()
		};
		faceViewport.AddChild(surface);

		if (card == null) {
			var slot = new Panel { MouseFilter = MouseFilterEnum.Ignore };
			slot.AddThemeStyleboxOverride("panel", outline);
			surface.AddChild(slot);
			slot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
			var caption = UIManager.DrawerLabel(add ? "+ ADD CONVICTION" : "EMPTY SLOT\nEarned through play", 17, new Color("eed4aa"));
			caption.HorizontalAlignment = HorizontalAlignment.Center;
			caption.VerticalAlignment = VerticalAlignment.Center;
			caption.AddThemeFontOverride("font", PaperTheme.TypedBold);
			slot.AddChild(caption);
			caption.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
			return;
		}

		var art = new TextureRect {
			Texture = GD.Load<Texture2D>(artPath), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
			Modulate = card.IsHeld ? new Color("e9e2d9") : new Color("c9beb0")
		};
		surface.AddChild(art);
		art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		var text = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		text.AddThemeConstantOverride("separation", 3);
		surface.AddChild(text);
		text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		text.AnchorTop = .63f;
		text.OffsetLeft = 17;
		text.OffsetRight = -17;
		text.OffsetTop = 6;
		text.AddChild(UIManager.DrawerLabel("GAIN  " + gain, 14));
		text.AddChild(UIManager.DrawerLabel("COST  " + cost, 14));
		text.AddChild(UIManager.DrawerLabel(status, 13, new Color("803a25")));
	}
}
