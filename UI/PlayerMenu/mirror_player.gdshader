shader_type spatial;
render_mode unshaded, cull_disabled;

// Soft portrait light in camera space keeps the face readable against the glass.
void fragment() {
	vec3 n = normalize(NORMAL);
	float key = dot(n, normalize(vec3(-0.55, 0.8, 0.65)));
	float rim = pow(1.0 - abs(n.z), 3.0);
	vec3 light = vec3(0.72, 0.74, 0.78) + vec3(0.91, 0.80, 0.68) * max(key, 0.0);
	vec3 paint = COLOR.rgb * light + vec3(0.048, 0.033, 0.02) * rim;
	// glTF vertex colors are linear. Compatibility outputs sRGB directly.
	ALBEDO = OUTPUT_IS_SRGB ? pow(paint, vec3(1.0 / 2.2)) : paint;
}
