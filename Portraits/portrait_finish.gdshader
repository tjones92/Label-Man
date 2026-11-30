shader_type canvas_item;
render_mode blend_disabled;

uniform float painterly_strength : hint_range(0.0, 1.0) = 0.62;
uniform float brush_scale : hint_range(0.5, 2.0) = 1.55;
uniform float warmth : hint_range(0.0, 1.0) = 0.30;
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

vec3 paint_planes(sampler2D photo, vec2 uv, vec2 texel, vec3 original) {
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
					// A slight slant gives the brush a stroke direction.
					vec2 offset = vec2(tap.x - 0.23 * tap.y, 0.20 * tap.x + 0.90 * tap.y);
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
		vec3 painted = paint_planes(TEXTURE, UV,
			TEXTURE_PIXEL_SIZE * brush_scale * (1.0 + pigment * 0.35), center.rgb);
		vec2 edge = crevice_gradient(TEXTURE, UV, TEXTURE_PIXEL_SIZE, original_luma);
		float local_diff = length(center.rgb - painted);
		float detail_guard = max(smoothstep(0.035, 0.20, edge.x), smoothstep(0.07, 0.25, local_diff));
		float glint = detail_guard * smoothstep(0.74, 0.95, original_luma);
		vec3 col = mix(center.rgb, painted, painterly_strength * (1.0 - detail_guard * 0.96));

		// Matte gouache highlights, with an ivory shoulder and room for pinpoints.
		vec3 rolled = col / (1.0 + max(col - vec3(0.70), vec3(0.0)) * 0.52);
		col = mix(col, rolled, 0.84 * (1.0 - glint));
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
		toned = mix(toned, umber, crevice * 0.16);
		toned = mix(toned, center.rgb, glint * 0.60);
		float stroke_strength = mix(0.028, 0.09, smoothstep(0.015, 0.18, length(slope)));
		toned *= 1.0 + pigment * stroke_strength * (1.0 - detail_guard);

		// Illustration board: fine tooth, pigment granulation, and a faint weave.
		float fine = hash12(floor(px)) - 0.5;
		float coarse = hash12(floor(px * 0.5)) - 0.5;
		float weave = (sin(px.x * 1.45 + coarse) + sin(px.y * 1.45 + fine)) * 0.25;
		float grain = fine * 0.45 + coarse * 0.22 + weave * 0.08 + pigment * 0.44;
		toned += grain * paper_grain * (0.55 + 0.62 * midtones) * (1.0 - 0.5 * glint);
		COLOR = vec4(clamp(toned, 0.0, 1.0), center.a);
	}
}
