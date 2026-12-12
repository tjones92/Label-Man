shader_type spatial;
render_mode unshaded, cull_disabled;

// Only the upper row catches light. Group the teeth as one ivory shape
// with soft divisions and a curved shadow along the lower edge.
void fragment() {
	float x = abs(UV.x - 0.5) * 2.0;
	float phase = fract(x * (3.0 + x * 0.7));
	float seam = pow(abs(phase * 2.0 - 1.0), 5.0);
	float edge = 0.51 - 0.16 * x * x - 0.045 * seam;
	float lit = (1.0 - smoothstep(edge - 0.025, edge + 0.025, UV.y))
		* (1.0 - smoothstep(0.32, 0.97, x));
	vec3 tooth = mix(vec3(0.68, 0.40, 0.23), vec3(0.98, 0.85, 0.63), smoothstep(0.21, 0.46, UV.y));
	tooth *= 1.0 - 0.16 * seam - 0.19 * x;
	vec3 paint = mix(vec3(0.26, 0.11, 0.068), tooth, lit);
	ALBEDO = OUTPUT_IS_SRGB ? paint : pow(paint, vec3(2.2));
}
