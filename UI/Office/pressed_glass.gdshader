shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, shadows_disabled;

uniform sampler2D room : hint_screen_texture, repeat_disable, filter_linear;

void fragment() {
	// The exported profile runs from the center of the well (V=0) over the lip to the underside.
	vec3 n = normalize(NORMAL);
	float facing = clamp(dot(n, VIEW), 0.0, 1.0);
	float edge = pow(1.0 - facing, 4.0);
	float well = 1.0 - smoothstep(0.31, 0.34, UV.y);
	float lip = 1.0 - smoothstep(0.0, 0.012, abs(UV.y - 0.46));
	float foot = 1.0 - smoothstep(0.0, 0.019, abs(UV.y - 0.324));
	float wall = smoothstep(0.46, 0.50, UV.y) * (1.0 - smoothstep(0.59, 0.64, UV.y));
	float angle = UV.x * 6.2831853;
	float facets = pow(abs(cos(angle * 12.0)), 14.0) * well * smoothstep(0.025, 0.2, UV.y);
	float flute = cos(angle * 48.0) * wall;
	vec2 bend = vec2(n.x, -n.y) * (0.003 + 0.009 * (1.0 - facing));
	bend += vec2(sin(angle), cos(angle)) * (facets * 0.005 + flute * 0.007);
	vec3 wood = texture(room, SCREEN_UV + bend).rgb;
	vec3 tint = mix(vec3(0.73, 0.84, 0.81), vec3(0.92, 0.95, 0.90), well);
	vec3 glass = wood * tint * (1.0 - 0.31 * facets - 0.37 * foot - 0.17 * flute);

	// Keep the broad window reflection and the small tungsten highlight fixed in the room.
	vec3 ray = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, n);
	float window = smoothstep(0.71, 0.77, ray.x) * smoothstep(0.03, 0.12, ray.y)
		* (1.0 - smoothstep(0.46, 0.53, ray.y));
	float lamp = pow(max(0.0, dot(ray, normalize(vec3(-1.0, 0.55, -0.26)))), 52.0);
	vec3 reflected = vec3(0.61, 0.73, 0.79) * (0.27 + 0.73 * window);
	reflected += vec3(1.0, 0.82, 0.55) * lamp;
	float fresnel = 0.04 + 0.96 * edge;
	float highlights = max(flute, 0.0) * 0.14 + facets * 0.17 + lip * (0.18 + 0.11 * sin(angle * 4.0));
	ALBEDO = mix(glass, reflected, fresnel) + vec3(0.21, 0.25, 0.27) * window
		+ vec3(0.97, 0.82, 0.61) * lamp * 0.55 + vec3(0.75, 0.91, 0.94) * highlights;
	ALPHA = 0.94;
}
