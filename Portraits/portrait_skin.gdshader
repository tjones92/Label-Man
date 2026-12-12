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
uniform float smile;
uniform float fullness;
uniform float crease_seed;
uniform int outfit = 0;
uniform vec3 key_direction = vec3(0.0, 0.0, 1.0);

varying vec3 face_position;
varying float paint_gloss;
varying float brush_load;

void vertex() {
	// Thin the vermilion toward the original seam, leaving smile and jaw
	// displacements intact. Taper off before the nose, chin and mouth corners.
	float height = UV2.y + 72.1;
	float lip = (1.0 - smoothstep(12.0, 27.0, abs(UV2.x))) *
		(1.0 - smoothstep(9.0, 19.0, abs(height))) * smoothstep(0.137, 0.151, VERTEX.z);
	float compression = mix(0.51, 0.24, fullness) + 0.12 * age;
	VERTEX.y -= height * 0.001 * compression * lip;
	VERTEX.z -= 0.0035 * compression * lip * smoothstep(0.0, 4.0, abs(height));
	float neck = smoothstep(1.385, 1.438, VERTEX.y) * (1.0 - smoothstep(1.49, 1.535, VERTEX.y));
	VERTEX.x *= 1.0 + 0.14 * neck * (1.0 - smoothstep(0.055, 0.085, abs(VERTEX.x)));
	// Pull the trapezius in under the back of the high stage collar.
	if (outfit == 2) {
		float tuck = (1.0 - smoothstep(1.477, 1.519, VERTEX.y))
			* (1.0 - smoothstep(0.014, 0.070, VERTEX.z));
		VERTEX.x *= 1.0 - 0.34 * tuck;
	}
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

// A dark stroke and a narrower reflected edge describe a fold in the skin.
// The distances and widths are in millimeters on the neutral head.
float fold_stroke(float distance_mm, float width) {
	float d = distance_mm / width;
	return exp(-d * d) - 0.40 * exp(-1.6 * (d + 1.55) * (d + 1.55));
}

float eye_detail(vec2 p, float side, float lines_age) {
	float u = (p.x - 30.8) / 14.0;
	float span = 1.0 - smoothstep(0.69, 1.08, abs(u));
	float upper = 1.7 - 4.7 * u * u + 0.7 * u;
	float lower = -5.7 + 2.9 * u * u;
	float lash = fold_stroke(p.y - upper, 1.04) * span;
	float lid = fold_stroke(p.y - upper - 3.4 + u, 0.78) * span;
	float rim = fold_stroke(p.y - lower + 0.55, 0.72) * span;
	float bag = fold_stroke(p.y - lower + 5.5 - 1.9 * u, 0.79) *
		(1.0 - smoothstep(0.45, 1.07, abs(u + 0.12)));
	// Smile lines radiate out from the outer canthus.
	float x = p.x - 43.0;
	float y = p.y + 2.6;
	float jitter = crease_seed - 0.5 + 0.15 * side;
	y += 0.07 * jitter * x + 0.013 * x * x;
	float fan = smoothstep(-1.0, 3.0, x) * (1.0 - smoothstep(7.0, 15.0, x));
	float lines = 0.70 * fold_stroke(y - 0.37 * x, 0.65)
		+ fold_stroke(y + 0.08 * x + 1.1, 0.68)
		+ fold_stroke(y + (0.43 + 0.18 * jitter) * x + 3.7, 0.72) * smoothstep(0.0, 5.0, x);
	return 0.65 * lash + (0.42 + 0.10 * lines_age) * lid + 0.24 * rim
		+ (0.10 + 0.24 * lines_age + 0.07 * smile) * bag
		+ (0.02 + 0.10 * smile + 0.30 * lines_age) * fan * lines;
}

// Local relief in millimeters. Shape paired ridges using the original mesh
// coordinates so the planes stay attached to expressions and age morphs.
float ridge(float d) {
	return exp(-d * d);
}

float relief(vec2 p, float z) {
	float brow = ridge((p.y - 10.0 + 0.012 * (p.x - 29.0) * (p.x - 29.0)) / 5.6);
	float cheek = ridge((p.y + 25.0 - 0.32 * (p.x - 32.0)) / 10.0);
	float bridge = ridge(p.x / 6.2) * ridge((p.y + 18.0) / 21.0);
	float philtrum = ridge((p.x - 3.6) / 2.1) * ridge((p.y + 57.0) / 5.4);
	float jaw = ridge((p.y + 109.0 - 0.44 * p.x) / 7.5);
	float face_height = 1.7 * brow * ridge((p.x - 28.0) / 22.0)
		+ (2.1 + smile * 1.1) * cheek * ridge((p.x - 40.0) / 20.0)
		+ 1.1 * bridge + 0.15 * philtrum + 1.7 * jaw;
	// Paired neck tendons converge at the sternum.
	float tendon = ridge((p.x - 32.0 - 0.55 * (p.y + 155.0)) / 8.5);
	float throat = ridge(p.x / 10.5) * ridge((p.y + 158.0) / 11.0);
	float neck_height = 3.4 * tendon * ridge((p.y + 153.0) / 42.0) + 2.8 * throat;
	return face_height * smoothstep(0.074, 0.123, z) + neck_height * smoothstep(0.025, 0.072, z);
}

void fragment() {
	if (outfit > 0) {
		// The jacket meshes cover the torso. Keep the neck inside their collars.
		float neckline = outfit == 1 ? 1.425 : 1.438;
		neckline += 0.065 * smoothstep(0.035, 0.095, abs(UV2.x) * 0.001);
		// The back of the stage collar rises above its front opening.
		if (outfit == 2) {
			neckline = max(neckline, 1.475 - 0.037 * smoothstep(0.010, 0.072, face_position.z));
		}
		if (face_position.y < neckline) {
			discard;
		}
	}

	vec3 light = texture(light_skin, UV).rgb;
	vec3 middle = texture(middle_skin, UV).rgb;
	vec3 deep = texture(deep_skin, UV).rgb;
	if (age > 0.0) {
		light = mix(light, texture(old_light_skin, UV).rgb, 0.67 * age);
		middle = mix(middle, texture(old_middle_skin, UV).rgb, 0.67 * age);
		deep = mix(deep, texture(old_deep_skin, UV).rgb, 0.67 * age);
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
	skin *= tint * glaze * mix(0.75, 0.98, depth) * mix(1.0, masks.r, 0.86);

	float fair_skin = 1.0 - smoothstep(0.0, 0.46, melanin);
	skin *= mix(vec3(1.0), vec3(1.04, 0.90, 0.81), fair_skin);
	vec2 face = vec2(abs(face_position.x), face_position.y);
	float front = smoothstep(0.097, 0.132, face_position.z);
	float lip = oval(face, vec2(0.0, 1.550), vec2(0.032, 0.013)) * front;
	vec3 pigment = OUTPUT_IS_SRGB ? skin : pow(skin, vec3(1.0 / 2.2));
	float pink = smoothstep(0.055, 0.19, pigment.r - pigment.g) *
		smoothstep(0.025, 0.15, pigment.b / max(pigment.r, 0.001) - 0.29);
	vec3 terracotta = pigment * vec3(0.98, 0.92, 0.88);
	pigment = mix(pigment, terracotta, lip * pink * 0.84);

	vec2 landmark = vec2(abs(UV2.x), UV2.y);
	float tooth = brush_noise(UV2 * vec2(0.45, 0.80));
	landmark.y += (tooth - 0.5) * 0.78;
	landmark.y += 0.65 * (brush_noise(UV2 * 0.16 + crease_seed * 15.0) - 0.5);
	// Fine expression lines develop ahead of volume loss.
	float lines_age = sqrt(age);
	float detail = eye_detail(landmark, sign(UV2.x), lines_age);
	float furrow = landmark.y - 21.0 - 1.5 * sin(landmark.x * 0.15 + crease_seed);
	furrow += 0.6 * sin(0.24 * UV2.x);
	detail += lines_age * (0.30 * fold_stroke(furrow, 0.90) + 0.24 * fold_stroke(furrow - 6.0 + 0.05 * landmark.x, 0.90))
		* (1.0 - smoothstep(15.0, 40.0, landmark.x));
	// Broken lines between the brows and curved planes under the cheekbones.
	float frown = landmark.x - 3.0 - 0.022 * (landmark.y - 6.0) * (landmark.y - 6.0);
	detail += lines_age * 0.24 * fold_stroke(frown, 1.07) *
		(1.0 - smoothstep(2.0, 9.0, abs(landmark.y - 10.0)));
	float hollow = oval(landmark, vec2(44.0, -51.0), vec2(20.0, 29.0));
	detail += age * 0.15 * hollow;
	float nasolabial = (landmark.y + 40.0) * -0.028;
	float arc = landmark.x - 15.0 - 26.0 * nasolabial + 11.0 * nasolabial * nasolabial;
	detail += lines_age * 0.22 * fold_stroke(arc, 1.55) * smoothstep(-0.04, 0.27, nasolabial)
		* (1.0 - smoothstep(0.68, 1.16, nasolabial));
	detail *= smoothstep(0.090, 0.119, face_position.z) * (0.74 + 0.5 * tooth);
	pigment *= 1.0 - vec3(0.83, 0.98, 1.0) * clamp(detail, -0.3, 0.84);

	// Warm folds fan out from the nose when the cheeks rise.
	float fold_y = (1.580 - face.y) / 0.041;
	float fold_x = 0.015 + 0.022 * fold_y - 0.009 * fold_y * fold_y + 0.004 * smile;
	float crease = (face.x - fold_x) / 0.003;
	float fold = smoothstep(-0.10, 0.23, fold_y) * (1.0 - smoothstep(0.70, 1.05, fold_y));
	pigment *= 1.0 - vec3(0.14, 0.20, 0.24) * fold * exp(-crease * crease)
		* front * (0.70 * smile + 0.52 * age);

	float beard = max(oval(face, vec2(0.020, 1.515), vec2(0.063, 0.039)),
		oval(face, vec2(0.0, 1.565), vec2(0.035, 0.014)));
	beard *= smoothstep(0.04, 0.119, face_position.z) * (1.0 - lip * 0.85);
	pigment *= mix(vec3(1.0), vec3(0.912, 0.952, 0.982), beard * mix(0.45, 0.72, age));
	pigment *= vec3(1.08, 1.02, 0.87);
	skin = OUTPUT_IS_SRGB ? pigment : pow(pigment, vec3(2.2));

	// Lay strokes across the forehead, up the cheekbones, and down the neck.
	vec2 p = vec2(abs(UV2.x), UV2.y);
	float lift = smoothstep(3.0, 30.0, p.x) * ridge((p.y + 31.0) / 39.0);
	vec2 stroke = vec2(p.x + 0.24 * p.y, p.y - 0.38 * lift * p.x);
	stroke = mix(stroke, vec2(p.y, p.x - 0.50 * p.y), 1.0 - smoothstep(-141.0, -110.0, p.y));
	stroke += vec2(0.35, 1.2) * brush_noise(UV2 * 0.13);
	float load = paint_height(stroke * vec2(0.15, 0.42) + 17.0 * smoothstep(-10.0, 10.0, UV2.x)) - 0.5;
	float focus = max(oval(p, vec2(31.0, -1.0), vec2(24.0, 14.0)), oval(p, vec2(0.0, -72.0), vec2(30.0, 13.0)));
	brush_load = load * (1.0 - 0.75 * focus);
	skin *= 1.0 + brush_load * vec3(0.14, 0.12, 0.09);

	float height = 0.001 * (relief(p, face_position.z) + 0.074 * brush_load);
	vec3 dx = dFdx(VERTEX);
	vec3 dy = dFdy(VERTEX);
	vec3 rx = cross(dy, NORMAL);
	vec3 ry = cross(NORMAL, dx);
	float det = dot(dx, rx);
	vec3 slope = (rx * dFdx(height) + ry * dFdy(height)) * sign(det) / max(abs(det), 1e-10);
	NORMAL = normalize(NORMAL - slope / max(1.0, length(slope) * 2.0));

	// Keep the narrow trough above the lip from catching a hard light band.
	float groove = oval(p, vec2(0.0, -59.0), vec2(9.0, 6.0)) * front;
	vec3 face_normal = normalize(mat3(VIEW_MATRIX * MODEL_MATRIX) * vec3(0.0, 0.10, 1.0));
	NORMAL = normalize(mix(NORMAL, face_normal, 0.56 * groove));

	float t_zone = max(oval(p, vec2(0.0, 29.0), vec2(47.0, 24.0)),
		oval(p, vec2(0.0, -24.0), vec2(14.0, 30.0)));
	float cheek = oval(p, vec2(36.0, -22.0), vec2(23.0, 15.0));
	float bottom_lip = oval(p, vec2(0.0, -77.0), vec2(17.0, 5.5));
	paint_gloss = max(max(t_zone, cheek), bottom_lip) * front;
	// Occlusion below the mandible separates the lit chin from the throat.
	float below_jaw = smoothstep(0.0, 12.0, -p.y - 118.0 + 0.33 * p.x);
	float neck = below_jaw * (1.0 - smoothstep(131.0, 181.0, -p.y));
	skin *= 1.0 - vec3(0.36, 0.39, 0.40) * neck;
	float muscle = p.x - 32.0 - 0.55 * (p.y + 155.0);
	float throat_plane = ridge((p.y + 157.0) / 28.0);
	float tendon = ridge(muscle / 5.0) - 0.75 * ridge((muscle + 9.0) / 7.0);
	skin *= 1.0 + 0.21 * tendon * throat_plane;
	float luma = dot(skin, vec3(0.2126, 0.7152, 0.0722));
	ALBEDO = mix(skin, vec3(luma), 0.045 * fair_skin + 0.09 * age);
	ROUGHNESS = 0.95 - 0.52 * paint_gloss;
	SPECULAR = 0.0;
}

void light() {
	float incidence = clamp((dot(NORMAL, LIGHT) + 0.12) / 1.12, 0.0, 1.0);
	vec3 color = LIGHT_COLOR / PI;
	vec3 key_in_view = mat3(VIEW_MATRIX) * key_direction;
	if (dot(key_in_view, LIGHT) > 0.99) {
		// The key and bounce share a sienna ground, including in cast shadow.
		float value = incidence * ATTENUATION + 0.042 * brush_load;
		float light = 0.18 * smoothstep(0.12, 0.32, value)
			+ 0.37 * smoothstep(0.31, 0.54, value)
			+ 0.35 * smoothstep(0.55, 0.90, value);
		vec3 ground = vec3(0.145, 0.118, 0.108) + melanin * vec3(0.12, 0.090, 0.064);
		vec3 planes = mix(ground, vec3(1.04, 1.03, 1.0), light);
		DIFFUSE_LIGHT += color * planes;

		// Step the highlights into a translucent scumble and opaque cream accents.
		float facet = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0);
		float gloss = paint_gloss * smoothstep(1.51, 1.54, face_position.y);
		float dab = facet + brush_load * 0.085;
		float sheen = 0.059 * smoothstep(0.86, 0.96, dab);
		sheen += gloss * (0.082 * smoothstep(0.949, 0.975, dab)
			+ 0.19 * smoothstep(0.986, 0.999, dab));
		sheen *= smoothstep(1.44, 1.52, face_position.y);
		SPECULAR_LIGHT += vec3(1.0, 0.83, 0.59) * sheen * (0.82 + 0.75 * melanin) * ATTENUATION;
	} else {
		DIFFUSE_LIGHT += color * incidence * ATTENUATION;
	}
}
