shader_type spatial;
render_mode unshaded;

uniform sampler2D portrait : source_color, filter_linear, repeat_disable;
uniform float portrait_x_scale = 1.0;
uniform bool show_portrait = false;

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise_field(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(cell), hash(cell + vec2(1.0, 0.0)), f.x),
		mix(hash(cell + vec2(0.0, 1.0)), hash(cell + 1.0), f.x), f.y);
}

float distance_to_segment(vec2 p, vec2 start, vec2 end) {
	vec2 delta = end - start;
	return length(p - start - delta * clamp(dot(p - start, delta) / dot(delta, delta), 0.0, 1.0));
}

float cracks(vec2 p) {
	const vec2 impact = vec2(0.73, 0.35);
	float d = distance_to_segment(p, impact, vec2(0.59, 0.39));
	d = min(d, distance_to_segment(p, vec2(0.59, 0.39), vec2(0.51, 0.47)));
	d = min(d, distance_to_segment(p, vec2(0.51, 0.47), vec2(0.28, 0.51)));
	d = min(d, distance_to_segment(p, vec2(0.28, 0.51), vec2(0.14, 0.59)));
	d = min(d, distance_to_segment(p, vec2(0.14, 0.59), vec2(0.0, 0.61)));
	d = min(d, distance_to_segment(p, vec2(0.51, 0.47), vec2(0.57, 0.58)));
	d = min(d, distance_to_segment(p, vec2(0.57, 0.58), vec2(0.54, 0.69)));
	d = min(d, distance_to_segment(p, vec2(0.54, 0.69), vec2(0.61, 0.82)));
	d = min(d, distance_to_segment(p, impact, vec2(0.80, 0.25)));
	d = min(d, distance_to_segment(p, vec2(0.80, 0.25), vec2(0.76, 0.17)));
	d = min(d, distance_to_segment(p, vec2(0.76, 0.17), vec2(0.82, 0.06)));
	d = min(d, distance_to_segment(p, impact, vec2(0.86, 0.36)));
	d = min(d, distance_to_segment(p, vec2(0.86, 0.36), vec2(1.0, 0.31)));
	d = min(d, distance_to_segment(p, impact, vec2(0.80, 0.44)));
	d = min(d, distance_to_segment(p, vec2(0.80, 0.44), vec2(0.76, 0.51)));
	d = min(d, distance_to_segment(p, vec2(0.76, 0.51), vec2(0.87, 0.63)));
	d = min(d, distance_to_segment(p, vec2(0.87, 0.63), vec2(1.0, 0.68)));
	d = min(d, distance_to_segment(p, impact, vec2(0.66, 0.30)));
	d = min(d, distance_to_segment(p, vec2(0.66, 0.30), vec2(0.64, 0.24)));
	d = min(d, distance_to_segment(p, vec2(0.64, 0.24), vec2(0.50, 0.21)));
	d = min(d, distance_to_segment(p, vec2(0.0, 0.88), vec2(0.15, 0.92)));
	d = min(d, distance_to_segment(p, vec2(0.15, 0.92), vec2(0.21, 1.0)));
	d = min(d, distance_to_segment(p, vec2(0.15, 0.92), vec2(0.25, 0.90)));
	return d;
}

void fragment() {
	vec2 uv = UV;
	float broad = noise_field(uv * vec2(5.0, 8.0));
	float grime = 0.54 * broad + 0.30 * noise_field(uv * vec2(41.0, 68.0))
		+ 0.16 * noise_field(uv * vec2(160.0, 290.0));
	float edge = smoothstep(0.27, 0.50, max(abs(uv.x - 0.5), abs(uv.y - 0.5)));
	float shadows = smoothstep(0.33, 0.77, uv.y + uv.x * 0.16);
	vec3 glass = mix(vec3(0.43, 0.46, 0.43), vec3(0.19, 0.24, 0.23), shadows);
	float glint_axis = uv.x + 0.46 * uv.y;
	float glint = smoothstep(0.24, 0.39, glint_axis) * (1.0 - smoothstep(0.51, 0.69, glint_axis));
	glass += vec3(0.12, 0.13, 0.11) * glint * (1.0 - smoothstep(0.21, 0.84, uv.y));
	float tarnish = smoothstep(0.39, 0.77, grime + 0.19 * edge);
	const float surface_wear = 0.68;
	glass = mix(glass, vec3(0.22, 0.185, 0.137), surface_wear * tarnish);
	float silver_loss = smoothstep(0.67, 0.91, grime + edge * 0.24);
	glass = mix(glass, vec3(0.10, 0.083, 0.067), surface_wear * silver_loss);
	vec2 fracture_uv = uv + vec2(noise_field(uv * 154.0) - 0.5, noise_field(uv * 133.0 + 8.0) - 0.5) * 0.0022;
	float cut = 1.0 - smoothstep(0.00065, 0.0028, cracks(fracture_uv));
	float lip = 1.0 - smoothstep(0.0006, 0.0035, cracks(fracture_uv + vec2(0.0034, -0.0013)));
	glass += lip * vec3(0.27, 0.26, 0.21);
	glass *= 1.0 - 0.76 * cut;
	float chip = 1.0 - smoothstep(0.003, 0.022, length((uv - vec2(0.73, 0.35)) * vec2(1.0, 1.8)));
	glass = mix(glass, vec3(0.59, 0.58, 0.52), chip * 0.85);

	// Composite the cutout over the finished glass so dirt and cracks leave the figure clear.
	if (show_portrait) {
		vec2 portrait_uv = (uv - 0.5) * vec2(portrait_x_scale, 1.0) / 0.92 + 0.5;
		if (all(greaterThanEqual(portrait_uv, vec2(0.0))) && all(lessThanEqual(portrait_uv, vec2(1.0)))) {
			vec4 player = texture(portrait, portrait_uv);
			glass = mix(glass, player.rgb, player.a);
		}
	}
	ALBEDO = glass;
}
