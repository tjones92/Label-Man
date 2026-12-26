shader_type canvas_item;
render_mode blend_disabled;

// Scales a finished portrait down to a print and multiplies color by coverage, with the
// cubic filter Image.resize uses.
vec4 weights(float t) {
	float t2 = t * t;
	float t3 = t2 * t;
	return 0.5 * vec4(2.0 * t2 - t3 - t, 3.0 * t3 - 5.0 * t2 + 2.0, 4.0 * t2 - 3.0 * t3 + t, t3 - t2);
}

void fragment() {
	vec2 at = UV / TEXTURE_PIXEL_SIZE - 0.5;
	vec2 corner = floor(at);
	vec4 across = weights(at.x - corner.x);
	vec4 down = weights(at.y - corner.y);
	vec4 sum = vec4(0.0);
	for (int y = 0; y < 4; y++) {
		for (int x = 0; x < 4; x++) {
			vec4 paint = textureLod(TEXTURE, (corner + vec2(float(x), float(y)) - 0.5) * TEXTURE_PIXEL_SIZE, 0.0);
			sum += vec4(paint.rgb * paint.a, paint.a) * across[x] * down[y];
		}
	}
	COLOR = clamp(sum, 0.0, 1.0);
}
