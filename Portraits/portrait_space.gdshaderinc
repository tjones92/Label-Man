// Neutral head space, in millimeters from the midpoint between the eyes. The
// painted charts, the hair and every slider share these coordinates.

uniform sampler2D shapes : filter_linear, repeat_disable;
// Which painting supplies the head, eyes, nose and mouth.
uniform int head_plate = 0;
uniform int eyes_plate = 0;
uniform int nose_plate = 0;
uniform int mouth_plate = 0;
uniform int outline_plate = 0;
uniform float outline_mix = 0.0;

// Sliders run from -1 to 1. Age runs from 0 to 1.
uniform float age = 0.0;
uniform float face_length;
uniform float jaw;
uniform float cheeks;
uniform float nose_width;
uniform float nose_length;
uniform float eye_tilt;
uniform float lips;
uniform float ears;
uniform float eye_spacing;
uniform float eye_size;
uniform float mouth_width;
uniform float forehead;
uniform float brow_height;
uniform float brow_weight;

const vec4 FACE_WINDOW = vec4(-100.0, 125.0, 200.0, 255.0); // left, top, width, height
const float PLATES = 6.0;

vec2 chart_uv(vec2 p) {
	return vec2(p.x - FACE_WINDOW.x, FACE_WINDOW.y - p.y) / FACE_WINDOW.zw;
}

// Offset in RG, distance inside the jaw in B and inside the outline in A.
vec4 plate_shape(vec2 p, int plate) {
	vec2 uv = clamp(chart_uv(p), vec2(0.007), vec2(0.993));
	return textureLod(shapes, vec2((float(plate) + uv.x) / PLATES, uv.y), 0.0);
}

vec2 plate_offset(vec2 p, int plate) {
	return (plate_shape(p, plate).rg - 0.5) * 64.0;
}

float hump(float x, float center, float width) {
	float d = (x - center) / width;
	return exp(-d * d);
}

float band(float x, float low, float high, float soft) {
	return smoothstep(low - soft, low + soft, x) * (1.0 - smoothstep(high - soft, high + soft, x));
}

float eyes_region(vec2 p, float soft) {
	return band(p.y, -15.0, 38.0, soft) * (1.0 - smoothstep(60.0 - soft, 60.0 + soft * 0.6, abs(p.x)));
}

float nose_region(vec2 p, float soft) {
	return band(p.y, -55.0, -11.0, soft) * (1.0 - smoothstep(25.0 - soft * 0.7, 25.0 + soft * 0.7, abs(p.x)));
}

float mouth_region(vec2 p, float soft) {
	// The folds beside the nose belong to the expression of the mouth.
	float top = -54.0 + 14.0 * smoothstep(19.0, 32.0, abs(p.x));
	return band(p.y, -101.0, top, soft) * (1.0 - smoothstep(47.0 - soft, 47.0 + soft * 0.5, abs(p.x)));
}

// Where a neutral point sits on this person, in millimeters.
vec2 sitter(vec2 p) {
	vec2 offset = mix(plate_offset(p, head_plate), plate_offset(p, outline_plate), outline_mix);
	offset = mix(offset, plate_offset(p, eyes_plate), eyes_region(p, 13.0));
	offset = mix(offset, plate_offset(p, nose_plate), nose_region(p, 9.0));
	offset = mix(offset, plate_offset(p, mouth_plate), mouth_region(p, 12.0));

	float side = sign(p.x);
	vec2 a = vec2(abs(p.x), p.y);
	float below = 1.0 - smoothstep(-116.0, -22.0, a.y);
	offset.y -= 9.5 * face_length * below;
	offset.y += 8.0 * forehead * smoothstep(28.0, 108.0, a.y);
	offset.x += p.x * 0.12 * jaw * (1.0 - smoothstep(-100.0, -35.0, a.y));
	offset.x += side * 4.4 * cheeks * hump(a.y, -26.0, 27.0) * smoothstep(28.0, 62.0, a.x);

	// Eyes tilt and scale about their own centers.
	vec2 eye = a - vec2(31.5, -2.0);
	float eye_area = exp(-dot(eye / vec2(23.0, 13.0), eye / vec2(23.0, 13.0)));
	vec2 eye_move = eye * (0.15 * eye_size - 0.07) + vec2(-eye.y, eye.x) * 0.13 * eye_tilt;
	eye_move.x += 2.4 * eye_spacing;
	eye_move.y -= 0.8 * age * smoothstep(-4.0, 14.0, eye.x);
	offset += vec2(side * eye_move.x, eye_move.y) * eye_area;
	offset.y += 3.2 * brow_height * hump(a.y, 19.0, 10.0) * (1.0 - smoothstep(52.0, 70.0, a.x));

	offset.y -= (p.y - 19.0) * (0.20 - 0.17 * brow_weight) * hump(a.y, 19.0, 11.0) * (1.0 - smoothstep(52.0, 70.0, a.x));

	float nostrils = hump(a.y, -40.0, 15.0) * (1.0 - smoothstep(20.0, 36.0, a.x));
	offset.x += p.x * (0.22 * nose_width + 0.07 * age) * nostrils;
	offset.y -= (3.8 * nose_length + 1.8 * age) * hump(a.y, -44.0, 13.0) * (1.0 - smoothstep(16.0, 32.0, a.x));

	float mouth = hump(a.y, -72.0, 17.0) * (1.0 - smoothstep(24.0, 44.0, a.x));
	offset.y += (p.y + 72.0) * (0.30 * lips - 0.24 * age) * mouth;
	offset.x += p.x * 0.13 * mouth_width * mouth;

	offset.x += side * (3.6 * ears + 1.0 * age) * smoothstep(71.0, 84.0, a.x) * (1.0 - smoothstep(6.0, 22.0, a.y));
	offset.y -= 2.6 * age * smoothstep(70.0, 78.0, a.x) * (1.0 - smoothstep(-48.0, -12.0, a.y)) * step(-60.0, a.y);
	// Soft tissue settles along the jaw.
	offset += vec2(side * 3.6, -3.0) * age * hump(a.y, -88.0, 17.0) * smoothstep(24.0, 50.0, a.x);
	return p + offset;
}
