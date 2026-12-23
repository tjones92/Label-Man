shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;

// A painted hairpiece on a shell that wraps the skull.
#include "portrait_space.gdshaderinc"
#include "portrait_paint.gdshaderinc"

uniform sampler2D hair_paint_chart : filter_linear_mipmap, repeat_disable;

void vertex() {
	VERTEX.xy += 0.001 * (sitter(UV2) - UV2);
}

void fragment() {
	vec4 chart = texture(hair_paint_chart, UV);
	// Gray comes in at the temples, a few strands at a time.
	float temples = 1.0 - smoothstep(10.0, 75.0, UV2.y);
	float strand = paint_noise(UV2 * vec2(0.9, 0.16)) - 0.5;
	float silver = clamp(gray * (1.0 + 0.45 * temples) + strand * 0.5 * gray * (1.0 - gray) * 2.0, 0.0, 1.0);
	ALBEDO = to_output(hair_paint(chart.rgb, silver), OUTPUT_IS_SRGB);
	ALPHA = chart.a;
}
