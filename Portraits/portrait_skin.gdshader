shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D light_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D middle_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D deep_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D old_light_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D old_middle_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D old_deep_skin : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float melanin : hint_range(0.0, 1.0) = 0.5;
uniform float undertone : hint_range(0.0, 1.0) = 0.5;
uniform float age : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec3 light = texture(light_skin, UV).rgb;
	vec3 middle = texture(middle_skin, UV).rgb;
	vec3 deep = texture(deep_skin, UV).rgb;
	if (age > 0.0) {
		light = mix(light, texture(old_light_skin, UV).rgb, age);
		middle = mix(middle, texture(old_middle_skin, UV).rgb, age);
		deep = mix(deep, texture(old_deep_skin, UV).rgb, age);
	}
	float tone = clamp(melanin + (undertone - 0.5) * 0.12 * sin(PI * melanin), 0.0, 1.0);
	vec3 skin = mix(mix(light, middle, min(tone / 0.34, 1.0)), deep,
		max((tone - 0.34) / 0.66, 0.0));

	vec3 rosy = vec3(1.016, 0.992, 1.011);
	vec3 olive = vec3(0.985, 1.025, 0.985);
	vec3 gold = vec3(1.017, 1.009, 0.951);
	vec3 tint = mix(mix(rosy, olive, min(undertone * 2.0, 1.0)),
		gold, max(undertone * 2.0 - 1.0, 0.0));
	// Lift the darkest atlas slightly so studio shadows retain color and detail.
	skin *= tint * mix(vec3(1.0), vec3(1.05, 1.12, 1.14), smoothstep(0.55, 1.0, tone));

	float fair_skin = 1.0 - smoothstep(0.0, 0.46, melanin);
	skin *= mix(vec3(1.0), vec3(0.965, 1.0, 1.027), fair_skin);
	float luma = dot(skin, vec3(0.2126, 0.7152, 0.0722));
	ALBEDO = mix(skin, vec3(luma), 0.045 * fair_skin + 0.09 * age);
	ROUGHNESS = mix(0.72, 0.8, age);
	SPECULAR = 0.22;
}
