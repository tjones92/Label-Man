shader_type canvas_item;
render_mode unshaded;

uniform float glint = 0.0;

void fragment() {
	vec2 position = UV * 2.0 - 1.0;
	float radius = length(position);
	float angle = atan(position.y, position.x);
	float sheen = pow(abs(cos(angle + 0.52)), 11.0);
	float gloss = pow(abs(cos(angle - 0.92 + glint)), 23.0);
	float groove_position = radius * 63.0;
	float antialias = clamp(fwidth(groove_position) * 0.4, 0.04, 0.27);
	float cut = 1.0 - smoothstep(0.06, 0.06 + antialias, abs(fract(groove_position) - 0.29));
	float shoulder = 1.0 - smoothstep(0.07, 0.07 + antialias, abs(fract(groove_position) - 0.63));
	float track_gap = 1.0 - smoothstep(0.10, 0.23, abs(fract(groove_position / 5.35) - 0.5));
	vec3 vinyl = vec3(0.085, 0.080, 0.075);
	vinyl += sheen * vec3(0.09, 0.10, 0.11) + gloss * 0.037;
	vinyl += shoulder * (0.037 + sheen * 0.145 + gloss * 0.05);
	vinyl -= cut * (0.036 + sheen * 0.023);
	vinyl = mix(vinyl, vinyl * 0.58 + sheen * 0.025, track_gap * 0.72);
	vinyl = mix(vinyl, vec3(0.19, 0.16, 0.12) + sheen * 0.05, smoothstep(0.978, 0.993, radius));

	vec2 portrait_uv = position / 1.40 + 0.5;
	float aspect = TEXTURE_PIXEL_SIZE.y / TEXTURE_PIXEL_SIZE.x;
	portrait_uv.y = portrait_uv.y * aspect + (1.0 - aspect) * 0.36;
	vec3 portrait = texture(TEXTURE, portrait_uv).rgb;
	portrait *= 1.0 - 0.18 * smoothstep(0.44, 0.70, radius);
	vinyl = mix(vinyl, portrait, 1.0 - smoothstep(0.694, 0.704, radius));
	float rim = smoothstep(0.704, 0.714, radius) * (1.0 - smoothstep(0.737, 0.747, radius));
	vinyl = mix(vinyl, vec3(0.91, 0.83, 0.66) - cut * 0.05, rim);

	COLOR = vec4(vinyl, 1.0 - smoothstep(0.987, 1.0, radius));
}
