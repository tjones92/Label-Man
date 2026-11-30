shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D eye_atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 iris_color : source_color = vec4(0.40, 0.22, 0.12, 1.0);
uniform vec3 key_direction = vec3(0.0, 0.0, 1.0);
uniform float key_reflection = 0.0;

void fragment() {
	vec3 eye = texture(eye_atlas, UV).rgb;
	// The atlas contains two irises. The rings exclude the pupils and sclera veins.
	float radius = min(distance(UV, vec2(0.708, 0.298)), distance(UV, vec2(0.291, 0.709)));
	float within_iris = 1.0 - smoothstep(0.107, 0.123, radius);
	vec3 pigment = OUTPUT_IS_SRGB ? eye : pow(eye, vec3(1.0 / 2.2));
	float peak = max(pigment.r, max(pigment.g, pigment.b));
	float chroma = peak - min(pigment.r, min(pigment.g, pigment.b));
	float luminance = dot(pigment, vec3(0.2126, 0.7152, 0.0722));
	float mask = within_iris * smoothstep(0.033, 0.043, radius) *
		smoothstep(0.018, 0.12, chroma) * (1.0 - smoothstep(0.40, 0.60, luminance));
	vec3 iris = iris_color.rgb * mix(0.26, 1.15, smoothstep(0.05, 0.57, peak));
	vec3 sclera = eye * mix(1.0, 1.22, smoothstep(0.117, 0.148, radius));
	ALBEDO = mix(sclera, iris, mask);
	ROUGHNESS = 0.06;
	METALLIC = 0.0;
	SPECULAR = 0.55;
	CLEARCOAT = 1.0;
	CLEARCOAT_ROUGHNESS = 0.05;

	// Give the key a finite reflected size on the low-poly cornea so the glossy
	// point highlight doesn't disappear between pixels at portrait resolution.
	vec3 key_in_view = mat3(VIEW_MATRIX) * key_direction;
	vec3 reflected = reflect(-VIEW, normalize(NORMAL));
	float softbox = smoothstep(0.94, 0.985, dot(reflected, key_in_view));
	EMISSION = vec3(key_reflection * softbox);
}
