shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;

// The painted throat and collar. Dyed cloth is stored as a ratio to its dye.
#include "portrait_paint.gdshaderinc"

uniform sampler2D bust_paint : filter_linear_mipmap, repeat_disable;
uniform sampler2D bust_areas : filter_linear, repeat_disable;
uniform vec3 dye = vec3(0.5);
uniform float age = 0.0;
uniform float age_build = 0.0;
uniform float face_length = 0.0;
uniform float jaw = 0.0;
uniform bool undressed = false;

void vertex() {
	// The throat follows the jaw above it and lets go at the collar.
	float reach = smoothstep(-172.0, -112.0, UV2.y);
	VERTEX.x *= 1.0 + reach * (-0.04 + 0.05 * jaw + 0.05 * age * age_build);
	VERTEX.y -= 0.001 * 3.0 * face_length;
}

void fragment() {
	vec4 paint = texture(bust_paint, UV);
	vec2 areas = texture(bust_areas, UV).rg;
	float flesh = smoothstep(0.4, 0.6, areas.r);
	vec2 a = vec2(abs(UV2.x), UV2.y);
	float cord = exp(-pow((a.x - 13.0 - 0.16 * (a.y + 190.0)) / 2.6, 2.0)) * smoothstep(-200.0, -170.0, a.y);
	vec3 throat = paint.rgb;
	throat.r *= 1.0 - 0.20 * age * (1.0 - 0.5 * age_build) * cord;
	vec3 cloth = mix(paint.rgb * 2.5 * dye, paint.rgb, areas.g);
	ALBEDO = to_output(mix(cloth, skin_paint(throat), flesh), OUTPUT_IS_SRGB);
	ALPHA = paint.a;
	if (undressed) {
		float ragged = 7.0 * paint_noise(UV2 * vec2(0.5, 0.2));
		ALPHA *= flesh * smoothstep(-158.0, -154.0, UV2.y - ragged);
	}
}
