// Charts hold tone-free paint: value in red, then the red and blue left after
// removing the painter's local color. Ramps supply the local color again.

uniform sampler2D skin_ramps : filter_linear, repeat_disable;
uniform sampler2D hair_ramps : filter_linear, repeat_disable;
uniform float melanin = 0.5;
uniform float undertone = 0.5;
uniform int pigment = 1;
uniform float gray = 0.0;

const float SKIN_TONES = 7.0;
const float HAIR_TONES = 5.0;

float paint_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	vec4 h = fract(sin(vec4(dot(cell, vec2(127.1, 311.7)), dot(cell + vec2(1.0, 0.0), vec2(127.1, 311.7)),
		dot(cell + vec2(0.0, 1.0), vec2(127.1, 311.7)), dot(cell + vec2(1.0), vec2(127.1, 311.7)))) * 43758.5453);
	return mix(mix(h.x, h.y, f.x), mix(h.z, h.w, f.x), f.y);
}

vec3 leftover(vec2 chroma) {
	vec2 rb = (chroma - 0.5) / 1.5;
	return vec3(rb.x, -(0.299 * rb.x + 0.114 * rb.y) / 0.587, rb.y);
}

vec3 skin_paint(vec3 chart) {
	float row = (pow(melanin, 1.2) * (SKIN_TONES - 1.0) + 0.5) / SKIN_TONES;
	vec3 color = textureLod(skin_ramps, vec2(clamp(chart.r, 0.004, 0.996), row), 0.0).rgb;
	vec3 tint = mix(vec3(1.018, 0.985, 1.02), vec3(0.996, 1.012, 0.93), undertone);
	return color * tint + leftover(chart.gb) * mix(1.0, 0.78, melanin);
}

vec3 hair_paint(vec3 chart, float silver) {
	float v = clamp(chart.r, 0.004, 0.996);
	vec3 dyed = textureLod(hair_ramps, vec2(v, (float(pigment) + 0.5) / HAIR_TONES), 0.0).rgb;
	vec3 white = textureLod(hair_ramps, vec2(v, (HAIR_TONES - 0.5) / HAIR_TONES), 0.0).rgb;
	white *= vec3(1.03, 1.0, 0.93);
	return mix(dyed, white, silver) + leftover(chart.gb) * 0.55 * (1.0 - silver);
}

vec3 to_output(vec3 paint, bool srgb) {
	paint = clamp(paint, vec3(0.0), vec3(1.0));
	return srgb ? paint : pow(paint, vec3(2.2));
}
