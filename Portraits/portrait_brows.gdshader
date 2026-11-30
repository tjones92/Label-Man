shader_type spatial;
render_mode cull_disabled, specular_disabled;

uniform sampler2D brow_atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float age : hint_range(0.0, 1.0) = 0.0;

uniform int style = 0;
uniform float melanin = 0.5;

void vertex() {
	float along = clamp((abs(VERTEX.x) - 0.01) / 0.049, 0.0, 1.0);
	float arch = sin(PI * along);
	float thickness = style == 0 ? 1.40 : (style == 1 ? 1.80 : (style == 2 ? 1.55 : 1.65));
	float center = 1.628 + 0.003 * arch;
	float shift = (VERTEX.y - center) * (thickness - 1.0);
	shift += style == 1 ? -0.0014 * arch : (style == 2 ? 0.0022 * along : 0.0);
	if (style == 3) { shift += 0.0016 * (1.0 - along); }
	VERTEX.y += shift;
	VERTEX.z += 0.00055 - 0.24 * shift;
}
void fragment() {
	vec4 ink = texture(brow_atlas, UV);
	ALPHA = ink.a;
	vec3 brown = ink.rgb * mix(vec3(0.96, 0.83, 0.72), vec3(0.60, 0.54, 0.51), melanin);
	vec3 gray = OUTPUT_IS_SRGB ? vec3(0.28, 0.245, 0.21) : vec3(0.061, 0.045, 0.032);
	ALBEDO = mix(brown, gray, age * (0.1 + 0.22 * ink.a));
	ROUGHNESS = 0.87;
}
