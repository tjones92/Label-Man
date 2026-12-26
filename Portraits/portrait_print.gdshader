shader_type canvas_item;

// One finished picture: a studio backdrop, up to four sitters and the finish.
// Sitters arrive with color already multiplied by coverage.
const int GLOSSY = 0;    // black and white publicity still
const int COLOR_ = 1;    // the painting itself, for people in the room
const int NEWSPRINT = 2; // the still run through a 45-degree dot screen

uniform sampler2D sitter_0 : filter_linear_mipmap, repeat_disable, hint_default_transparent;
uniform sampler2D sitter_1 : filter_linear_mipmap, repeat_disable, hint_default_transparent;
uniform sampler2D sitter_2 : filter_linear_mipmap, repeat_disable, hint_default_transparent;
uniform sampler2D sitter_3 : filter_linear_mipmap, repeat_disable, hint_default_transparent;
// Back to front: center, top and height in frame heights, then the row the bust ends on.
uniform vec4 place[4];
uniform float shown[4];
uniform int finish = 0;
uniform float aspect = 0.8;
uniform vec3 backdrop : source_color = vec3(0.6, 0.62, 0.55);
uniform float grain_seed = 0.0;

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

vec3 pose(vec3 under, sampler2D sitter, vec2 uv, vec4 spot, float amount) {
	vec2 at = vec2((uv.x - spot.x) * aspect / (spot.z * 0.875) + 0.5, (uv.y - spot.y) / spot.z);
	// The paint stops in a torn edge. Carry the clothes on in soft shadow to the foot of the picture.
	float below = max(at.y - spot.w, 0.0);
	vec4 paint = texture(sitter, vec2(at.x, min(at.y, spot.w)));
	vec4 soft = textureLod(sitter, vec2(at.x, spot.w - 0.05), 5.0);
	paint = mix(paint, soft, smoothstep(0.0, 0.05, below));
	paint.rgb *= 1.0 - 0.45 * smoothstep(0.0, 0.30, below);
	return mix(under, paint.rgb + under * (1.0 - paint.a), amount);
}

vec3 picture(vec2 uv) {
	// The lamp sits high on the left, behind the sitter.
	float pool = 1.0 - smoothstep(0.05, 0.95, distance(uv * vec2(aspect, 1.0), vec2(0.42 * aspect, 0.34)));
	vec3 shade = backdrop * (finish == COLOR_ ? mix(0.80, 1.10, pool) : mix(0.45, 1.12, pool));
	shade = pose(shade, sitter_0, uv, place[0], shown[0]);
	shade = pose(shade, sitter_1, uv, place[1], shown[1]);
	shade = pose(shade, sitter_2, uv, place[2], shown[2]);
	return pose(shade, sitter_3, uv, place[3], shown[3]);
}

// Panchromatic film with a cool lamp: skin holds its light, reds and browns go deep.
float film(vec3 color) {
	float light = dot(color, vec3(0.30, 0.56, 0.14));
	light = pow(clamp(light, 0.0, 1.0), 0.76);
	return clamp(mix(light, smoothstep(0.02, 0.90, light), 0.62), 0.0, 1.0);
}

void fragment() {
	vec3 color = picture(UV);
	vec2 cell = floor(UV / max(fwidth(UV), vec2(0.0001)));
	float noise = hash12(cell + grain_seed) - 0.5;
	if (finish == GLOSSY) {
		float tone = film(color);
		tone += noise * 0.055 * (0.35 + 2.6 * tone * (1.0 - tone));
		float edge = distance(UV, vec2(0.5, 0.46));
		tone *= 1.0 - 0.34 * smoothstep(0.42, 0.82, edge);
		// Warm silver paper, with a faint sheen across the top corner.
		color = mix(vec3(0.085, 0.075, 0.066), vec3(0.955, 0.935, 0.885), clamp(tone, 0.0, 1.0));
		color += 0.045 * smoothstep(0.16, 0.0, abs(UV.x + UV.y * 0.55 - 0.40)) * (1.0 - UV.y);
	} else if (finish == NEWSPRINT) {
		const float DOTS = 62.0;
		vec2 grid = mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071)) * (UV * vec2(aspect, 1.0)) * DOTS;
		vec2 middle = floor(grid) + 0.5;
		vec2 source = (transpose(mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071))) * middle) / DOTS / vec2(aspect, 1.0);
		float ink = 1.0 - film(picture(clamp(source, 0.0, 1.0)));
		float radius = sqrt(ink) * 0.66;
		float soft = max(fwidth(grid.x) + fwidth(grid.y), 0.001) * 0.5;
		float dotted = 1.0 - smoothstep(radius - soft, radius + soft, distance(grid, middle));
		// Keep a little of the drawing under the screen so small faces still read.
		dotted = mix(dotted, (1.0 - film(color)) * 0.85, 0.42);
		color = mix(vec3(0.965, 0.925, 0.816), vec3(0.169, 0.129, 0.082), dotted);
	}
	COLOR = vec4(color, COLOR.a);
}
