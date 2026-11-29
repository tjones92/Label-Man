shader_type spatial;

uniform vec2 cover_size = vec2(8.65, 5.61);
uniform float spine_x = -4.085;
varying vec3 cover_position;

void vertex() {
	cover_position = VERTEX;
}

float hash_cell(vec3 cell) {
	vec3 n = fract(cell * vec3(0.1031, 0.1030, 0.0973));
	n += dot(n, n.yxz + 33.33);
	return fract((n.x + n.y) * n.z);
}

float mottling(vec3 p) {
	vec3 cell = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float near_lower = mix(hash_cell(cell), hash_cell(cell + vec3(1.0, 0.0, 0.0)), f.x);
	float near_upper = mix(hash_cell(cell + vec3(0.0, 1.0, 0.0)), hash_cell(cell + vec3(1.0, 1.0, 0.0)), f.x);
	float far_lower = mix(hash_cell(cell + vec3(0.0, 0.0, 1.0)), hash_cell(cell + vec3(1.0, 0.0, 1.0)), f.x);
	float far_upper = mix(hash_cell(cell + vec3(0.0, 1.0, 1.0)), hash_cell(cell + 1.0), f.x);
	return mix(mix(near_lower, near_upper, f.y), mix(far_lower, far_upper, f.y), f.z);
}

void fragment() {
	vec3 p = cover_position;
	float grain = mottling(p * 142.0);
	float grain_depth = mottling(p * vec3(83.0, 105.0, 96.0) + 12.1);
	float dye = 0.62 * mottling(p * 1.65) + 0.38 * mottling(p * 7.0);
	float edge = smoothstep(0.40, 0.50, max(abs(p.x) / cover_size.x, abs(p.y) / cover_size.y));
	float spine_shadow = 1.0 - smoothstep(0.0, 0.21, abs(p.x - spine_x));
	float rubbed = edge * smoothstep(0.42, 0.78, mottling(p * 2.9));
	vec3 umber = mix(vec3(0.21, 0.108, 0.061), vec3(0.35, 0.184, 0.107), dye);
	ALBEDO = umber * (0.91 + 0.17 * grain + 0.12 * grain_depth - 0.15 * spine_shadow)
		+ rubbed * vec3(0.09, 0.048, 0.024);
	ROUGHNESS = 0.63 + 0.19 * grain_depth - 0.20 * rubbed;
}
