shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;

// The painting carries the light, so the mesh only supplies form and parallax.
#include "portrait_space.gdshaderinc"
#include "portrait_paint.gdshaderinc"

uniform sampler2D head_paint : filter_linear_mipmap, repeat_disable;
uniform sampler2D eyes_paint : filter_linear_mipmap, repeat_disable;
uniform sampler2D nose_paint : filter_linear_mipmap, repeat_disable;
uniform sampler2D mouth_paint : filter_linear_mipmap, repeat_disable;
uniform sampler2D creases : filter_linear_mipmap, repeat_disable;
uniform sampler2D mustache_paint : filter_linear_mipmap, repeat_disable;
uniform sampler2D hair_shape : filter_linear_mipmap, repeat_disable, hint_default_transparent;
uniform vec3 iris_color = vec3(0.46, 0.28, 0.18);
uniform float iris_tint = 0.0;
uniform float crease_seed;
uniform float covered = 0.0;
// Beard shadow, then a moustache from none through thin to full.
uniform float stubble = 0.0;
uniform float mustache = 0.0;

// The backing shell traces the painted ears and crown behind the mesh.
uniform bool backing = false;

varying float depth;

void vertex() {
	depth = VERTEX.z;
	VERTEX.xy += 0.001 * (sitter(UV2) - UV2);
}

vec4 borrow(vec4 ground, sampler2D paint, vec2 uv, float amount) {
	vec4 patch_paint = texture(paint, uv);
	// Match the broad light of the surrounding head. A dark brow or bright teeth
	// under the blend must not stain the borrowed feature, so limit the change.
	vec3 light = textureLod(head_paint, uv, 5.5).rgb - textureLod(paint, uv, 5.5).rgb;
	patch_paint.r += 0.75 * clamp(light.r, -0.12, 0.12);
	patch_paint.gb += 0.35 * light.gb;
	return mix(ground, patch_paint, amount);
}

vec2 hair_uv(vec2 p) {
	return vec2(p.x + 145.0, 165.0 - p.y) / vec2(290.0, 280.0);
}

// A dark stroke with a lighter edge under it, in millimeters.
float crease(float d, float width) {
	d /= width;
	return exp(-d * d) - 0.42 * exp(-1.4 * (d + 1.7) * (d + 1.7));
}

// The older sitters' folds as log brightness. Faces lean toward one or the other,
// and some wear them the other way round.
float folds(vec2 uv) {
	uv.x = crease_seed < 0.5 ? uv.x : 1.0 - uv.x;
	vec2 both = (texture(creases, uv).rg - 0.5) * 1.6;
	float own = sex == 0 ? both.r : both.g;
	float other = sex == 0 ? both.g : both.r;
	float fold = mix(own, other, 0.45 * fract(crease_seed * 7.0));
	// The light catching a fold must not turn into a scar.
	return fold > 0.0 ? 0.45 * fold : fold;
}

// A few drawn lines keep two faces from sharing every wrinkle.
float age_strokes(vec2 p) {
	float side = sign(p.x);
	vec2 a = vec2(abs(p.x), p.y);
	float wander = paint_noise(p * 0.11 + crease_seed * 31.0) - 0.5;
	float dry = 0.55 + 0.75 * paint_noise(p * vec2(0.34, 0.5) + 7.0);
	a.y += 1.8 * wander;

	float strokes = 0.0;
	// Forehead, frown, crow's feet, pouches, cheek folds, mouth corners.
	for (int i = 0; i < 3; i++) {
		float row = float(i);
		float y = a.y - 40.0 - 10.5 * row - 2.0 * sin(a.x * 0.09 + crease_seed * 9.0 + row);
		float length_mm = 40.0 - 7.0 * row + 9.0 * sin(crease_seed * 20.0 + row * 2.0);
		strokes += 0.62 * crease(y, 1.25) * (1.0 - smoothstep(length_mm - 16.0, length_mm, a.x));
	}
	strokes += 0.55 * crease(a.x - 4.6 - 0.02 * (a.y - 12.0) * (a.y - 12.0), 1.2) * band(a.y, 4.0, 22.0, 4.0);
	vec2 corner = a - vec2(47.0, -3.0);
	float fan = smoothstep(0.0, 4.0, corner.x) * (1.0 - smoothstep(9.0, 17.0, corner.x));
	strokes += 0.6 * fan * (crease(corner.y - 0.42 * corner.x, 0.9) + crease(corner.y + 0.05 * corner.x + 1.0, 0.9)
		+ crease(corner.y + 0.50 * corner.x + 2.0, 0.9));
	float u = (a.x - 31.0) / 15.0;
	strokes += 0.75 * crease(a.y + 15.5 - 3.6 * u * u + 1.2 * u, 1.6) * (1.0 - smoothstep(0.7, 1.25, abs(u)));
	float t = (-38.0 - a.y) / 40.0;
	strokes += 0.85 * crease(a.x - 20.0 - 22.0 * t + 6.0 * t * t, 1.9) * band(t, 0.04, 0.95, 0.12);
	strokes += 0.45 * crease(a.x - 35.0 - 5.0 * t, 1.6) * band(a.y, -96.0, -80.0, 5.0);
	return strokes * dry * (side > 0.0 ? 1.0 : 0.85);
}

void fragment() {
	vec2 p = UV2;
	float grain = paint_noise(p * 0.55) - 0.5;
	vec2 edges = (mix(plate_shape(p, head_plate).ba, plate_shape(p, outline_plate).ba, outline_mix * rim(vec2(abs(p.x), p.y))) - 0.5) * 24.0;
	bool ear = abs(p.x) > 73.0 && p.y < 12.0;
	// Behind a hairstyle the backing fills in dark roots, out to the hair's own edge.
	bool rooted = backing && p.y > 8.0 && covered * max(textureLod(hair_shape, hair_uv(p), 0.0).a,
		textureLod(hair_shape, hair_uv(p + 4.0 * normalize(p - vec2(0.0, 20.0))), 0.0).a) > 0.6;
	bool outside = edges.x < 0.6 + 0.9 * grain || (backing && (edges.y < 0.3 || p.y < -50.0 + 2.0 * grain));
	if ((outside && !rooted) || (!backing && (ear || (p.y < -24.0 && depth < 0.070 + 0.022 * (1.0 - smoothstep(-62.0, -46.0, p.y)))))) {
		discard;
	}

	vec2 uv = chart_uv(p);
	vec4 chart = texture(head_paint, uv);
	chart = borrow(chart, eyes_paint, uv, eyes_region(p, 5.0));
	chart = borrow(chart, nose_paint, uv, nose_region(p, 4.5));
	chart = borrow(chart, mouth_paint, uv, mouth_region(p, 5.0));

	// Lines arrive first. Hollows, blotches and a duller surface follow.
	float lined = pow(age / ELDER, 0.85);
	vec2 a = abs(p) * vec2(1.0, sign(p.y));
	chart.r *= exp(min(lined, 1.45) * (0.85 + 0.3 * fract(crease_seed * 13.0)) * folds(uv));
	chart.r *= 1.0 - 0.22 * min(lined, 1.0) * clamp(age_strokes(p), -0.30, 1.1);
	float hollow = hump(a.x, 46.0, 13.0) * hump(a.y, -58.0, 22.0) + 0.6 * hump(a.x, 60.0, 9.0) * hump(a.y, 24.0, 18.0);
	chart.r *= 1.0 - 0.13 * age * (1.0 - age_build) * hollow;
	float blotch = 0.7 * paint_noise(p * 0.14 + crease_seed * 17.0) + 0.3 * paint_noise(p * 0.37 + crease_seed * 41.0) - 0.5;
	chart.r *= 1.0 + 0.10 * age * blotch;
	chart.gb = mix(chart.gb, vec2(0.5), 0.25 * age) + vec2(0.03, -0.02) * age * blotch;

	// Hair throws a soft shadow down and to the right.
	float shade = textureLod(hair_shape, hair_uv(p + vec2(-2.5, 6.5) + 1.6 * grain), 2.2).a;
	chart.r *= 1.0 - 0.27 * shade * (1.0 - 0.75 * smoothstep(50.0, 62.0, a.x));

	vec3 skin = skin_paint(chart.rgb);
	float hair_value = (0.05 + 0.20 * gray + 0.66 * smoothstep(0.04, 0.55, chart.r)) * mix(1.0, 0.38, melanin * (1.0 - 0.6 * gray));
	vec3 whisker = hair_paint(vec3(hair_value, 0.5, 0.5), gray * 0.75);
	skin = mix(skin, whisker, chart.a * 0.82);
	// Beard shadow cools the jaw and lip. It keeps clear of the lips themselves.
	float lip_edge = -63.0 - 0.0155 * pow(min(a.x, 24.0), 2.0) - 0.45 * max(a.x - 24.0, 0.0);
	float shaved = max((1.0 - smoothstep(-74.0, -52.0, p.y + 0.35 * max(a.x - 34.0, 0.0))) * (1.0 - smoothstep(62.0, 70.0, a.x)),
		band(p.y, -64.0, -54.0, 3.0) * (1.0 - smoothstep(24.0, 40.0, a.x)));
	shaved *= 1.0 - (1.0 - smoothstep(22.0, 30.0, a.x)) * smoothstep(-92.0, -88.0, p.y) * (1.0 - smoothstep(lip_edge - 1.0, lip_edge + 2.0, p.y));
	vec3 shadow = hair_paint(vec3(0.16 + 0.55 * chart.r, 0.5, 0.52), gray * 0.7);
	skin = mix(skin, shadow, 0.34 * stubble * shaved * (0.7 + 0.6 * paint_noise(p * 1.4)) * (1.0 - 0.5 * melanin));
	if (mustache > 0.0) {
		// Sampling nearer the lip line fattens the same brushwork.
		vec2 worn = vec2(p.x, -63.0 + (p.y + 63.0) / mix(0.85, 1.5, mustache));
		vec2 strokes = texture(mustache_paint, chart_uv(worn)).rg;
		vec3 bristle = hair_paint(vec3(0.04 + 0.42 * smoothstep(0.08, 0.62, strokes.r), 0.5, 0.5), gray * 0.8);
		skin = mix(skin, bristle, 0.88 * strokes.g * smoothstep(lip_edge - 2.5, lip_edge + 0.5, p.y));
	}
	// Block in dark roots so no scalp shows past a parting or a turned temple.
	float roots = max(smoothstep(63.0, 67.0, a.x + 2.0 * grain) * smoothstep(-4.0, 6.0, p.y), smoothstep(78.0, 88.0, p.y - 0.12 * a.x));
	roots = rooted ? 1.0 : covered * roots;
	skin = mix(skin, hair_paint(vec3(0.10 + 0.25 * chart.r, 0.5, 0.5), gray), roots);

	// Glaze the iris. The painted pupil and catchlight keep their value.
	vec2 iris = a - vec2(31.5, -1.8);
	float ring = (1.0 - smoothstep(3.7, 5.4, length(iris))) * iris_tint;
	float dark = 1.0 - smoothstep(0.24, 0.38, chart.r);
	vec3 glaze = iris_color * (0.16 + 1.55 * chart.r) * mix(1.0, 0.66, melanin);
	skin = mix(skin, glaze, ring * dark * smoothstep(0.06, 0.15, chart.r));
	ALBEDO = to_output(skin, OUTPUT_IS_SRGB);
}
