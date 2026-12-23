shader_type canvas_item;
render_mode unshaded;

// The storefront picture in three layers: the shopfronts across the way, the road with everything that moves on it, and
// the room. Only the middle one is drawn again while the street moves. They are combined in linear light, as one picture.
uniform sampler2D shops : filter_linear, repeat_disable;
uniform sampler2D road : filter_linear, repeat_disable;
uniform vec4 pane = vec4(0.0, 0.0, 1.0, 1.0);   // the part of the picture the street layers cover

vec3 linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

vec3 shown(vec3 c) {
	return mix(c * 12.92, 1.055 * pow(max(c, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
}

void fragment() {
	vec4 room = texture(TEXTURE, UV);
	if (room.a < 0.999) {
		vec2 at = (UV - pane.xy) / pane.zw;
		vec4 near = texture(road, at);
		vec3 street = linear(near.rgb) + linear(texture(shops, at).rgb) * (1.0 - near.a);
		room.rgb = shown(linear(room.rgb) + street * (1.0 - room.a));
	}
	COLOR = vec4(room.rgb, 1.0);
}
