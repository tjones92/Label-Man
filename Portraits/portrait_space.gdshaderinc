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
// 0 for a man, 1 for a woman.
uniform int sex = 0;

// Sliders run from -1 to 1. Age and youth run from 0 to 1. A face with a high
// age_build grows heavy with the years, a low one gaunt.
uniform float age = 0.0;
uniform float youth = 0.0;
uniform float age_build = 0.0;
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
// The strip holds every face, then the change of age for men and for women.
const int FACES = 13;
const float PLATES = 15.0;
// The older sitters are about 65, this far along the age slider.
const float ELDER = 0.72;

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

// Every plate shares one neutral jawline. A borrowed mouth must not bend it.
float jaw_distance(vec2 p) {
	return (plate_shape(p, 0).b - 0.5) * 24.0;
}

// The outline belongs to the rim of the head, clear of the features.
float rim(vec2 a) {
	return max(smoothstep(34.0, 58.0, a.x), max(smoothstep(30.0, 62.0, a.y), 1.0 - smoothstep(-105.0, -78.0, a.y)));
}

vec2 eyes_middle(int plate) {
	return 0.5 * (plate_offset(vec2(31.5, -2.0), plate) + plate_offset(vec2(-31.5, -2.0), plate));
}

// Half the width of a painted head, measured at one landmark.
float head_width(vec2 at, int plate) {
	return at.x + 0.5 * (plate_offset(at, plate).x - plate_offset(vec2(-at.x, at.y), plate).x);
}

// A feature keeps its own shape but sits where this head carries it. Features from
// a broad face shrink to suit a narrow one, judged by the width beside them.
vec2 seated(vec2 p, int plate, vec2 there, vec2 here, vec2 beside) {
	vec2 offset = plate_offset(p, plate) - 0.75 * (there - here);
	float room = mix(head_width(beside, head_plate), head_width(beside, outline_plate), outline_mix);
	offset.x += 0.8 * (room / head_width(beside, plate) - 1.0) * (p.x + offset.x);
	return offset;
}

// Where a neutral point sits on this person, in millimeters.
vec2 sitter(vec2 p) {
	float side = sign(p.x);
	vec2 a = vec2(abs(p.x), p.y);
	const vec2 NOSE = vec2(0.0, -40.0);
	const vec2 MOUTH = vec2(0.0, -72.0);

	vec2 offset = mix(plate_offset(p, head_plate), plate_offset(p, outline_plate), outline_mix * rim(a));
	offset = mix(offset, seated(p, eyes_plate, eyes_middle(eyes_plate), eyes_middle(head_plate), vec2(66.0, 3.0)), eyes_region(p, 11.0));
	offset = mix(offset, seated(p, nose_plate, plate_offset(NOSE, nose_plate), plate_offset(NOSE, head_plate), vec2(62.0, -40.0)), nose_region(p, 8.0));
	offset = mix(offset, seated(p, mouth_plate, plate_offset(MOUTH, mouth_plate), plate_offset(MOUTH, head_plate), vec2(55.5, -81.0)), mouth_region(p, 9.0) * smoothstep(1.0, 11.0, jaw_distance(p)));

	float below = 1.0 - smoothstep(-116.0, -22.0, a.y);
	offset.y += (3.0 * youth - 6.5 * face_length) * below;
	offset.y += 7.0 * forehead * smoothstep(28.0, 108.0, a.y);
	// Square or narrow the jaw and chin without stretching the mouth.
	float jaw_zone = (1.0 - smoothstep(-96.0, -36.0, a.y)) * smoothstep(6.0, 56.0, a.x);
	float chin_zone = 1.0 - smoothstep(-115.0, -86.0, a.y);
	offset.x += p.x * 0.12 * jaw * max(jaw_zone, 0.55 * chin_zone);
	offset.x += side * 4.4 * cheeks * hump(a.y, -26.0, 27.0) * smoothstep(28.0, 62.0, a.x);
	offset.x += side * 2.0 * youth * hump(a.y, -48.0, 22.0) * smoothstep(26.0, 56.0, a.x);

	// Eyes tilt and scale about their own centers and leave the bridge alone.
	vec2 eye = a - vec2(31.5, -2.0);
	float eye_area = exp(-dot(eye / vec2(21.0, 10.5), eye / vec2(21.0, 10.5))) * smoothstep(4.0, 16.0, a.x);
	vec2 eye_move = eye * (0.14 * eye_size - 0.05) + vec2(-eye.y, eye.x) * 0.11 * eye_tilt;
	eye_move.x += 2.2 * eye_spacing;
	eye_move.y -= 0.8 * age * smoothstep(-4.0, 14.0, eye.x);
	offset += vec2(side * eye_move.x, eye_move.y) * eye_area;

	// Brows thicken and thin about their own arch.
	float arch = 11.5 + 9.5 * hump(a.x, 36.0, 16.0);
	float brow = hump(a.y, arch, 7.5) * smoothstep(4.0, 12.0, a.x) * (1.0 - smoothstep(52.0, 68.0, a.x));
	offset.y += (2.8 * brow_height + (p.y - arch) * 0.22 * brow_weight) * brow;

	float nostrils = hump(a.y, -40.0, 14.0) * (1.0 - smoothstep(20.0, 36.0, a.x));
	offset.x += p.x * (0.20 * nose_width + 0.07 * age) * nostrils;
	offset.y -= (3.4 * nose_length + 1.6 * age) * hump(a.y, -44.0, 12.0) * (1.0 - smoothstep(16.0, 32.0, a.x));

	float mouth = hump(a.y, -72.0, 11.5) * (1.0 - smoothstep(24.0, 44.0, a.x));
	offset.y += (p.y + 72.0) * (0.22 * lips + 0.10 * youth) * mouth;
	offset.x += p.x * 0.12 * mouth_width * mouth;

	// The painted change of age: brows and lids settle, lips thin, corners turn down.
	offset += plate_offset(p, FACES + sex) * min(age / ELDER, 1.25);
	// Around it, ears lengthen and soft tissue slides down the jaw or falls away.
	offset.x += side * (3.6 * ears + 1.0 * age) * smoothstep(71.0, 84.0, a.x) * (1.0 - smoothstep(6.0, 22.0, a.y));
	offset.y -= 2.6 * age * smoothstep(70.0, 78.0, a.x) * (1.0 - smoothstep(-48.0, -12.0, a.y)) * smoothstep(-68.0, -52.0, a.y);
	float cheek = hump(a.y, -42.0, 20.0) * smoothstep(22.0, 52.0, a.x);
	offset += vec2(side * (2.6 * age_build - 1.2), -1.8) * age * cheek;
	offset.x -= side * 2.2 * age * max(0.0, -age_build) * hump(a.y, 26.0, 18.0) * smoothstep(48.0, 64.0, a.x);
	float jowl = hump(a.y, -84.0, 20.0) * smoothstep(12.0, 54.0, a.x);
	offset += vec2(side * 3.0, -2.4) * (1.0 + 0.45 * age_build) * (sex == 0 ? 1.0 : 0.6) * age * jowl;
	return p + offset;
}
