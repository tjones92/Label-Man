shader_type canvas_item;
render_mode unshaded;

uniform sampler2D page_buffer : hint_screen_texture, repeat_disable, filter_linear;
uniform vec2 paper_size = vec2(1.0);
uniform float hinge_angle;

varying vec2 paper_local;
varying vec2 pixel_x;
varying vec2 pixel_y;

void vertex() {
	mat4 paper_to_canvas = CANVAS_MATRIX * MODEL_MATRIX;
	paper_local = VERTEX;
	pixel_x = paper_to_canvas[0].xy;
	pixel_y = paper_to_canvas[1].xy;
}

void fragment() {
	// The screen buffer is the flattened live page. Invert the perspective of a sheet hinged along y = 0.
	float depth_per_pixel = 0.43 * sin(hinge_angle) / max(paper_size.y, 1.0);
	float denom = cos(hinge_angle) - paper_local.y * depth_per_pixel;
	vec2 source;
	source.y = paper_local.y / max(denom, 0.01);
	source.x = (paper_local.x - paper_size.x * 0.5) * (1.0 + source.y * depth_per_pixel) + paper_size.x * 0.5;
	vec2 delta = source - paper_local;
	vec2 face_uv = SCREEN_UV + (pixel_x * delta.x + pixel_y * delta.y) * SCREEN_PIXEL_SIZE;
	vec4 face = textureLod(page_buffer, face_uv, 0.0);
	if (denom <= 0.0 || any(lessThan(source, vec2(-16.0))) || any(greaterThan(source, paper_size + vec2(18.0)))) {
		face = vec4(0.0);
	}
	if (face.a > 0.0001) {
		face.rgb /= face.a;
	}
	float slope = abs(sin(hinge_angle));
	float lower_edge = clamp(source.y / max(paper_size.y, 1.0), 0.0, 1.0);
	face.rgb *= 1.0 - slope * mix(0.24, 0.09, lower_edge);
	COLOR *= face;
}
