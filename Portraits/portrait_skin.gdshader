shader_type spatial;

uniform sampler2D skin_masks : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D light_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D middle_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D deep_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D old_light_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D old_middle_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D old_deep_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float melanin : hint_range(0.0, 1.0) = 0.5;
uniform float undertone : hint_range(0.0, 1.0) = 0.5;
uniform float age : hint_range(0.0, 1.0) = 0.0;
uniform int outfit = 0;
uniform vec3 key_direction = vec3(0.0, 0.0, 1.0);

varying vec3 face_position;

void vertex() {
	face_position = VERTEX;
}

float hash21(vec2 p) {
	vec3 cell = fract(vec3(p.xyx) * 0.1031);
	cell += dot(cell, cell.yzx + 33.33);
	return fract((cell.x + cell.y) * cell.z);
}

float brush_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	return mix(mix(hash21(cell), hash21(cell + vec2(1.0, 0.0)), f.x),
		mix(hash21(cell + vec2(0.0, 1.0)), hash21(cell + vec2(1.0)), f.x), f.y);
}

float paint_height(vec2 p) {
	return 0.74 * brush_noise(p) + 0.26 * brush_noise(p * 2.7 + vec2(17.0, 3.0));
}

float oval(vec2 p, vec2 center, vec2 radii) {
	return 1.0 - smoothstep(0.35, 1.0, length((p - center) / radii));
}

void fragment() {
	if (outfit > 0) {
		// The jacket meshes cover the torso. Keep the neck inside their collars.
		float neckline = outfit == 1 ? 1.425 : 1.438;
		neckline += 0.065 * smoothstep(0.035, 0.095, abs(face_position.x));
		if (face_position.y < neckline) {
			discard;
		}
	}

	vec3 light = texture(light_skin, UV).rgb;
	vec3 middle = texture(middle_skin, UV).rgb;
	vec3 deep = texture(deep_skin, UV).rgb;
	if (age > 0.0) {
		light = mix(light, texture(old_light_skin, UV).rgb, age);
		middle = mix(middle, texture(old_middle_skin, UV).rgb, age);
		deep = mix(deep, texture(old_deep_skin, UV).rgb, age);
	}
	float tone = clamp(melanin + (undertone - 0.5) * 0.12 * sin(PI * melanin), 0.0, 1.0);
	vec3 skin = mix(mix(light, middle, min(tone / 0.34, 1.0)), deep,
		max((tone - 0.34) / 0.66, 0.0));

	vec3 rosy = vec3(1.016, 0.992, 1.011);
	vec3 olive = vec3(0.985, 1.025, 0.985);
	vec3 gold = vec3(1.017, 1.009, 0.951);
	vec3 tint = mix(mix(rosy, olive, min(undertone * 2.0, 1.0)),
		gold, max(undertone * 2.0 - 1.0, 0.0));
	// R is short-range baked occlusion. G is blush, B runs from chin to forehead.
	vec3 masks = texture(skin_masks, UV).rgb;
	float zone = masks.b * 2.0 - 1.0;
	vec3 glaze = vec3(1.0, 0.972, 1.025) + masks.g * vec3(0.055, -0.035, -0.012);
	glaze += max(zone, 0.0) * vec3(0.024, 0.012, -0.034);
	glaze += max(-zone, 0.0) * vec3(-0.055, 0.005, 0.044);
	float depth = smoothstep(0.40, 1.0, tone);
	skin *= tint * glaze * mix(0.82, 0.73, depth) * mix(1.0, masks.r, 0.55);

	float fair_skin = 1.0 - smoothstep(0.0, 0.46, melanin);
	skin *= mix(vec3(1.0), vec3(0.965, 1.0, 1.027), fair_skin);
	vec2 face = vec2(abs(face_position.x), face_position.y);
	float front = smoothstep(0.097, 0.132, face_position.z);
	float lip = oval(face, vec2(0.0, 1.550), vec2(0.044, 0.022)) * front;
	vec3 pigment = OUTPUT_IS_SRGB ? skin : pow(skin, vec3(1.0 / 2.2));
	float pink = smoothstep(0.055, 0.19, pigment.r - pigment.g) *
		smoothstep(0.025, 0.15, pigment.b / max(pigment.r, 0.001) - 0.29);
	vec3 terracotta = pigment * vec3(0.97, 0.90, 0.88);
	pigment = mix(pigment, terracotta, lip * pink * 0.84);

	float beard = max(oval(face, vec2(0.020, 1.515), vec2(0.063, 0.039)),
		oval(face, vec2(0.0, 1.565), vec2(0.035, 0.014)));
	beard *= smoothstep(0.04, 0.119, face_position.z) * (1.0 - lip * 0.85);
	pigment *= mix(vec3(1.0), vec3(0.912, 0.952, 0.982), beard * mix(0.45, 0.72, age));
	skin = OUTPUT_IS_SRGB ? pigment : pow(pigment, vec3(2.2));

	vec2 surface = vec2(face_position.x + 0.37 * face_position.z,
		face_position.y - 1.59 + 0.31 * face_position.z);
	vec2 stroke = vec2(51.0 * surface.x - 32.0 * surface.y,
		85.0 * surface.x + 149.0 * surface.y);
	// Broken pigment follows the head through camera changes.
	float pigment_load = paint_height(stroke) - 0.5;
	skin *= 1.0 + pigment_load * vec3(0.085, 0.068, 0.058);

	float luma = dot(skin, vec3(0.2126, 0.7152, 0.0722));
	ALBEDO = mix(skin, vec3(luma), 0.045 * fair_skin + 0.09 * age);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}

void light() {
	float incidence = clamp((dot(NORMAL, LIGHT) + 0.12) / 1.12, 0.0, 1.0);
	vec3 color = LIGHT_COLOR / PI;
	vec3 key_in_view = mat3(VIEW_MATRIX) * key_direction;
	if (dot(key_in_view, LIGHT) > 0.99) {
		float value = incidence * ATTENUATION;
		float umber_to_sienna = smoothstep(0.02, 0.20, value);
		float sienna_to_light = smoothstep(0.16, 0.70, value);
		float light_to_ochre = smoothstep(0.56, 1.0, value);
		vec3 planes = vec3(0.105, 0.10, 0.10) * umber_to_sienna +
			vec3(0.40, 0.40, 0.40) * sienna_to_light +
			vec3(0.42, 0.42, 0.42) * light_to_ochre;
		float terminator = smoothstep(0.05, 0.15, incidence) *
			(1.0 - smoothstep(0.18, 0.35, incidence));
		DIFFUSE_LIGHT += color * (planes + vec3(0.089, 0.032, 0.013) * terminator * ATTENUATION);
	} else {
		DIFFUSE_LIGHT += color * incidence * ATTENUATION;
	}
}
