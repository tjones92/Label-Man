shader_type canvas_item;
render_mode blend_disabled;

uniform sampler2D features : filter_linear, repeat_disable;
uniform float painterly_strength : hint_range(0.0, 1.0) = 0.75;
uniform float brush_scale : hint_range(0.5, 2.0) = 1.95;
uniform float warmth : hint_range(0.0, 1.0) = 0.80;
uniform float paper_grain : hint_range(0.0, 0.1) = 0.046;

const int RADIUS = 2;
const float QUADRANT_SIZE = float((RADIUS + 1) * (RADIUS + 1));
const vec3 LUMA = vec3(0.2126, 0.7152, 0.0722);

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float pigment_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 blend = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	float row_a = mix(hash12(cell), hash12(cell + vec2(1.0, 0.0)), blend.x);
	float row_b = mix(hash12(cell + vec2(0.0, 1.0)), hash12(cell + vec2(1.0)), blend.x);
	return mix(row_a, row_b, blend.y);
}

vec3 paint_planes(sampler2D photo, vec2 uv, vec2 texel, vec3 original, mat2 axes) {
	vec3 painted = vec3(0.0);
	float total_weight = 0.0;
	for (int qy = -1; qy <= 0; qy++) {
		for (int qx = -1; qx <= 0; qx++) {
			vec3 sum = vec3(0.0);
			vec3 sum_squared = vec3(0.0);
			float coverage = 0.0;
			for (int y = 0; y <= RADIUS; y++) {
				for (int x = 0; x <= RADIUS; x++) {
					vec2 tap = vec2(float(x + qx * RADIUS), float(y + qy * RADIUS));
					vec2 offset = axes * tap;
					vec4 sample_color = texture(photo, clamp(uv + offset * texel, vec2(0.0), vec2(1.0)));
					float alpha_weight = sample_color.a * sample_color.a;
					sum += sample_color.rgb * alpha_weight;
					sum_squared += sample_color.rgb * sample_color.rgb * alpha_weight;
					coverage += alpha_weight;
				}
			}
			if (coverage > 0.001) {
				vec3 mean = sum / coverage;
				vec3 variance = max(sum_squared / coverage - mean * mean, vec3(0.0));
				float uniformity = exp(-dot(variance, vec3(78.0)));
				float weight = uniformity * smoothstep(0.15, 0.78, coverage / QUADRANT_SIZE);
				painted += mean * weight;
				total_weight += weight;
			}
		}
	}
	return total_weight > 0.0001 ? painted / total_weight : original;
}

float neighbor_luma(sampler2D photo, vec2 uv, float center) {
	vec4 sample_color = texture(photo, uv);
	return mix(center, dot(sample_color.rgb, LUMA), sample_color.a);
}

vec2 crevice_gradient(sampler2D photo, vec2 uv, vec2 texel, float center) {
	float tl = neighbor_luma(photo, uv + texel * vec2(-1.0, -1.0), center);
	float t = neighbor_luma(photo, uv + texel * vec2(0.0, -1.0), center);
	float tr = neighbor_luma(photo, uv + texel * vec2(1.0, -1.0), center);
	float l = neighbor_luma(photo, uv + texel * vec2(-1.0, 0.0), center);
	float r = neighbor_luma(photo, uv + texel * vec2(1.0, 0.0), center);
	float bl = neighbor_luma(photo, uv + texel * vec2(-1.0, 1.0), center);
	float b = neighbor_luma(photo, uv + texel * vec2(0.0, 1.0), center);
	float br = neighbor_luma(photo, uv + texel * vec2(1.0, 1.0), center);
	vec2 gradient = vec2(tr + 2.0 * r + br - tl - 2.0 * l - bl,
		bl + 2.0 * b + br - tl - 2.0 * t - tr);
	float mean = (tl + tr + bl + br + 2.0 * (l + r + t + b)) / 12.0;
	return vec2(length(gradient) * 0.25, mean - center);
}

// Overlap short, flat brush impressions. Each picks up paint at its center.
// Vary the bristle length across the ferrule to break up the ends.
vec3 daubs(sampler2D photo, vec2 px, vec2 texel, float width, float seed, vec3 base, vec2 tangent, float coherence) {
	vec2 grid = px / width + seed;
	vec3 sum = vec3(0.0);
	float weight = 0.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 id = floor(grid) + vec2(float(x), float(y));
			float roll = hash12(id);
			vec2 delta = grid - id - 0.2 - 0.6 * vec2(hash12(id + 3.5), hash12(id - 5.7));
			float angle = (hash12(id + 8.4) - 0.5) * 2.7;
			vec2 axis = vec2(cos(angle), sin(angle));
			vec2 aligned = dot(axis, tangent) < 0.0 ? -tangent : tangent;
			axis = normalize(mix(axis, aligned, 0.74 * coherence));
			vec2 p = vec2(dot(delta, axis), dot(delta, vec2(-axis.y, axis.x)));
			float bristle = hash12(id + floor(p.y * width) * 13.6);
			float d = length(p * vec2(1.15 + 0.32 * bristle, 2.4));
			float mask = (1.0 - smoothstep(0.66, 1.0, d)) * (0.4 + roll);
			vec4 pick = textureLod(photo, (px - delta * width) * texel, 0.0);
			float diff = dot(pick.rgb - base, LUMA);
			mask *= pick.a * (1.0 - smoothstep(0.055, 0.20, abs(diff)));
			float ridge = smoothstep(0.18, 0.34, -p.y) * (0.3 + bristle);
			float shift = (roll - 0.60) * 0.13 + ridge * 0.14 + (bristle - 0.5) * 0.044;
			sum += mask * (pick.rgb + vec3(1.0, 0.88, 0.69) * shift);
			weight += mask;
		}
	}
	return (sum + base * 0.15) / (weight + 0.15);
}

// Principal direction of the local structure tensor. Coherent edges get
// longer strokes along the contour and narrower sampling across it.
vec3 contour(sampler2D photo, vec2 uv, vec2 step_uv, float center) {
	vec3 tensor = vec3(0.0);
	for (int i = 0; i < 4; i++) {
		vec2 pos = uv + (vec2(float(i % 2), float(i / 2)) - 0.5) * step_uv;
		vec2 g = vec2(neighbor_luma(photo, pos + vec2(step_uv.x, 0.0), center)
			- neighbor_luma(photo, pos - vec2(step_uv.x, 0.0), center),
			neighbor_luma(photo, pos + vec2(0.0, step_uv.y), center)
			- neighbor_luma(photo, pos - vec2(0.0, step_uv.y), center));
		tensor += vec3(g.x * g.x, g.y * g.y, g.x * g.y);
	}
	vec2 eig = vec2(tensor.x - tensor.y, 2.0 * tensor.z);
	float angle = 0.5 * atan(eig.y, eig.x + 1e-7);
	return vec3(-sin(angle), cos(angle), length(eig) / (tensor.x + tensor.y + 0.006));
}

void fragment() {
	vec4 center = COLOR;
	if (center.a < 0.004) {
		COLOR = vec4(0.0);
	} else {
		vec2 px = UV / TEXTURE_PIXEL_SIZE;
		vec2 brush = px + 7.0 * vec2(pigment_noise(px * 0.034), pigment_noise(px * 0.029 + 19.0));
		vec2 strokes = vec2(brush.x * 0.09 - brush.y * 0.055, brush.x * 0.13 + brush.y * 0.24);
		// Turn the short strokes with the local value contours (cheek, brow, jaw).
		float original_luma = dot(center.rgb, LUMA);
		vec2 span = TEXTURE_PIXEL_SIZE * 5.0;
		vec2 slope = vec2(neighbor_luma(TEXTURE, UV + vec2(span.x, 0.0), original_luma)
			- neighbor_luma(TEXTURE, UV - vec2(span.x, 0.0), original_luma),
			neighbor_luma(TEXTURE, UV + vec2(0.0, span.y), original_luma)
			- neighbor_luma(TEXTURE, UV - vec2(0.0, span.y), original_luma));
		float direction = smoothstep(-0.005, 0.005, slope.x * slope.y);
		float load = mix(pigment_noise(strokes), pigment_noise(vec2(-brush.x, brush.y) *
			mat2(vec2(0.09, -0.055), vec2(0.13, 0.24))), direction);
		float pigment = load - 0.5;
		vec3 mask = texture(features, UV).rgb;
		vec3 flow = contour(TEXTURE, UV, TEXTURE_PIXEL_SIZE * 3.5, original_luma);
		mat2 axes = mat2(flow.xy * (1.0 + 0.68 * flow.z), vec2(-flow.y, flow.x) * (1.0 - 0.62 * flow.z));
		vec3 painted = paint_planes(TEXTURE, UV,
			TEXTURE_PIXEL_SIZE * brush_scale * (1.0 + pigment * 0.35), center.rgb, axes);
		vec2 edge = crevice_gradient(TEXTURE, UV, TEXTURE_PIXEL_SIZE, original_luma);
		float local_diff = length(center.rgb - painted);
		float detail_guard = max(smoothstep(0.035, 0.20, edge.x), smoothstep(0.07, 0.25, local_diff));
		detail_guard = max(detail_guard, mask.r * 0.82);
		float glint = detail_guard * smoothstep(0.74, 0.95, original_luma);
		vec3 col = mix(center.rgb, painted, painterly_strength * (1.0 - detail_guard * 0.96));

		vec3 block = daubs(TEXTURE, px, TEXTURE_PIXEL_SIZE, 6.2 * brush_scale, 0.0, col, flow.xy, flow.z);
		vec3 scumble = daubs(TEXTURE, px, TEXTURE_PIXEL_SIZE, 3.0 * brush_scale, 71.0, col, flow.xy, flow.z);
		col = mix(col, mix(block, scumble, 0.55), painterly_strength * (0.70 + 0.24 * flow.z) * (1.0 - 0.94 * detail_guard));

		// Feather pigment across the hair/skin seam, retaining the outside alpha.
		vec2 step_px = TEXTURE_PIXEL_SIZE * (3.2 + 2.6 * pigment);
		float roots = texture(features, UV - vec2(0.0, step_px.y)).g;
		roots += texture(features, UV - step_px).g + texture(features, UV + vec2(step_px.x, -step_px.y)).g;
		roots += texture(features, UV - vec2(0.0, step_px.y * 2.0)).g;
		col *= 1.0 - vec3(0.24, 0.27, 0.28) * mask.b * roots * 0.25;

		// Matte gouache highlights, with an ivory shoulder and room for pinpoints.
		vec3 rolled = col / (1.0 + max(col - vec3(0.70), vec3(0.0)) * 0.52);
		col = mix(col, rolled, 0.64 * (1.0 - glint));
		float luma = dot(col, LUMA);
		float shadows = 1.0 - smoothstep(0.06, 0.53, luma);
		float midtones = 4.0 * luma * (1.0 - luma);
		float highlights = smoothstep(0.50, 0.94, luma);

		vec3 toned = mix(col, col * col * (3.0 - 2.0 * col), 0.12);
		// Gather neighboring values into soft bands of paint, with mottled transitions.
		float band = luma * 10.0 + pigment * 0.25;
		float laid_value = (floor(band) + smoothstep(0.22, 0.79, fract(band)) - pigment * 0.25) * 0.1;
		toned += (laid_value - luma) * painterly_strength * 0.54 * (1.0 - detail_guard);
		toned += vec3(0.037, 0.019, 0.010) * shadows * warmth;
		toned *= mix(vec3(1.0), vec3(1.034, 1.008, 0.950),
			warmth * (0.46 + 0.54 * highlights));
		toned = mix(vec3(dot(toned, LUMA)), toned, 1.0 + 0.07 * midtones * warmth);
		float crevice = smoothstep(0.025, 0.23, edge.x) * smoothstep(0.0, 0.12, edge.y);
		crevice *= smoothstep(0.03, 0.18, luma) * (1.0 - smoothstep(0.39, 0.66, luma)) * center.a;
		vec3 umber = toned * vec3(0.71, 0.49, 0.37);
		toned = mix(toned, umber, crevice * 0.55);
		toned = mix(toned, center.rgb, glint * 0.60);
		float stroke_strength = mix(0.028, 0.09, smoothstep(0.015, 0.18, length(slope)));
		toned *= 1.0 + pigment * stroke_strength * (1.0 - detail_guard);

		// Illustration board: fine tooth, pigment granulation, and a faint weave.
		float fine = hash12(floor(px)) - 0.5;
		float coarse = hash12(floor(px * 0.5)) - 0.5;
		float weave = (sin(px.x * 1.45 + coarse) + sin(px.y * 1.45 + fine)) * 0.25;
		float grain = fine * 0.45 + coarse * 0.22 + weave * 0.08 + pigment * 0.44;
		toned += grain * paper_grain * (0.55 + 0.62 * midtones) * (1.0 - 0.5 * glint);
		// A dry, rounded shoulder edge on transparent paper.
		vec2 corner = max(vec2(abs(UV.x - 0.5) - 0.28, UV.y - 0.765), vec2(0.0));
		float bottom = smoothstep(0.88, 0.96, UV.y);
		float cut = length(corner * vec2(4.95, 5.0)) + bottom * (pigment * 0.038 + fine * 0.012);
		float alpha = center.a * (1.0 - smoothstep(0.995 - bottom * 0.02, 1.005 + bottom * 0.01, cut));
		COLOR = vec4(clamp(toned, 0.0, 1.0), alpha);
	}
}
