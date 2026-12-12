shader_type spatial;
render_mode cull_disabled, unshaded;

uniform sampler2D brow_atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 hair_color;

uniform int style = 0;

void vertex() {
	float along = clamp((abs(VERTEX.x) - 0.01) / 0.049, 0.0, 1.0);
	float arch = sin(PI * along);
	float thickness = style == 0 ? 1.40 : (style == 1 ? 1.80 : (style == 2 ? 1.55 : 1.65));
	thickness += 0.25;
	float center = 1.628 + 0.003 * arch;
	float shift = (VERTEX.y - center) * (thickness - 1.0);
	shift += style == 1 ? -0.0014 * arch : (style == 2 ? 0.0022 * along : 0.0);
	if (style == 3) { shift += 0.0016 * (1.0 - along); }
	VERTEX.y += shift;
	VERTEX.z += 0.00055 - 0.24 * shift;
}
void fragment() {
	vec4 ink = texture(brow_atlas, UV);
	ALPHA = smoothstep(0.01, 0.68, ink.a) * 0.98;
	// Use the shadow-side hair color, with brighter individual strands.
	float strand = mix(0.43, 0.17, ink.a);
	vec3 pigment = mix(vec3(0.081, 0.051, 0.046), hair_color, strand);
	ALBEDO = OUTPUT_IS_SRGB ? pigment : pow(pigment, vec3(2.2));
}
