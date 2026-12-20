shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;

// The second camera sees only this layer. R protects detail, G identifies
// hair, B identifies skin that can receive a soft contact shadow from hair.
uniform bool skin;
uniform bool hair;
uniform bool garment;

void fragment() {
	if (skin) {
		vec2 p = vec2(abs(UV2.x), UV2.y);
		float eyes = length((p - vec2(31.0, 0.0)) / vec2(25.0, 17.0));
		float nose = length((p - vec2(0.0, -40.0)) / vec2(24.0, 12.0));
		float lips = length((p - vec2(0.0, -72.0)) / vec2(34.0, 16.0));
		float focus = 1.0 - smoothstep(0.48, 1.05, min(eyes, min(nose, lips)));
		ALBEDO = vec3(focus, 0.0, 1.0);
	} else if (hair) {
		ALBEDO = vec3(0.0, 1.0, 0.0);
	} else {
		ALBEDO = vec3(garment ? 0.32 : 1.0, 0.0, 0.0);
	}
}
