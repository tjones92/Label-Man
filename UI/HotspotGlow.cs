using Godot;

/// <summary>
/// A soft pool of lamplight over something in the room that can be used: no border and no edge, so it reads as light on the
/// door rather than a box drawn around it. Sized by anchors to its parent, so it follows a hotspot that moves.
/// </summary>
public partial class HotspotGlow : ColorRect {
	private const float Spill = 0.3f;   // how far the light runs past the hotspot, as a share of its size
	private static Shader shader;

	public HotspotGlow(float strength) {
		MouseFilter = MouseFilterEnum.Ignore;
		AnchorLeft = AnchorTop = -Spill;
		AnchorRight = AnchorBottom = 1f + Spill;
		shader ??= new Shader {
			Code = """
				shader_type canvas_item;
				uniform vec3 tint : source_color = vec3(1.0, 0.72, 0.30);
				uniform float strength = 0.2;
				void fragment() {
					vec2 p = (UV - vec2(0.5)) * 2.0;
					float d = pow(pow(abs(p.x), 2.4) + pow(abs(p.y), 2.4), 1.0 / 2.4);
					float light = 1.0 - smoothstep(0.1, 1.0, d);
					COLOR = vec4(tint, light * strength * COLOR.a);
				}
				"""
		};
		var material = new ShaderMaterial { Shader = shader };
		material.SetShaderParameter("strength", strength);
		Material = material;
	}
}
