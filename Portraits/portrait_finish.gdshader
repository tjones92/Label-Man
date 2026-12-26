shader_type canvas_item;
render_mode blend_disabled;

// The brushwork is already in the paint. This lays it on illustration board:
// a dry edge, crisp ridges, and the tooth of the paper.
uniform float strength : hint_range(0.0, 1.0) = 1.0;
uniform float tooth : hint_range(0.0, 0.1) = 0.034;
const vec3 LUMA = vec3(0.299, 0.587, 0.114);

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	return mix(mix(hash12(cell), hash12(cell + vec2(1.0, 0.0)), f.x),
		mix(hash12(cell + vec2(0.0, 1.0)), hash12(cell + vec2(1.0)), f.x), f.y);
}

// The transparent viewport returns color already multiplied by its coverage.
vec4 lift(sampler2D image, vec2 uv) {
	vec4 c = textureLod(image, uv, 0.0);
	return vec4(c.rgb / max(c.a, 0.004), c.a);
}

void fragment() {
	// The capture has two samples per side for every finished pixel.
	vec2 texel = TEXTURE_PIXEL_SIZE * 2.0;
	vec2 px = UV / texel;
	vec2 wobble = vec2(noise(px * 0.23), noise(px * 0.23 + 40.0)) - 0.5;
	vec4 center = lift(TEXTURE, UV);
	float dry = lift(TEXTURE, UV + wobble * texel * 2.6).a;
	float alpha = mix(center.a, min(center.a, smoothstep(0.30, 0.85, dry + 0.14 * (noise(px * 0.9) - 0.5))), strength);
	vec3 blur = vec3(0.0);
	float weight = 0.0;
	for (int i = 0; i < 8; i++) {
		float angle = float(i) * 0.785398;
		vec4 tap = lift(TEXTURE, UV + vec2(cos(angle), sin(angle)) * texel * 1.6);
		blur += tap.rgb * tap.a;
		weight += tap.a;
	}
	vec3 color = center.rgb;
	color += strength * 0.42 * clamp(center.rgb - blur / max(weight, 0.01), vec3(-0.12), vec3(0.12)) * step(4.0, weight);
	float luma = dot(color, LUMA);
	float grain = 0.55 * (hash12(floor(px)) - 0.5) + 0.8 * (noise(px * 0.42) - 0.5);
	color += strength * grain * tooth * (0.5 + 2.0 * luma * (1.0 - luma));
	COLOR = vec4(clamp(color, 0.0, 1.0), alpha);
}
