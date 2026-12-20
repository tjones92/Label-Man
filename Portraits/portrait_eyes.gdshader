shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D eye_atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 iris_color : source_color = vec4(0.40, 0.22, 0.12, 1.0);

uniform vec3 left_center;
uniform vec3 right_center;
uniform mat3 left_gaze = mat3(1.0);
uniform mat3 right_gaze = mat3(1.0);

varying float eye_height;

void vertex() {
	bool left = VERTEX.x < 0.0;
	vec3 center = left ? left_center : right_center;
	mat3 gaze = left ? left_gaze : right_gaze;
	VERTEX = center + gaze * (VERTEX - center);
	eye_height = VERTEX.y - center.y;
	NORMAL = gaze * NORMAL;
}

void fragment() {
	vec3 eye = texture(eye_atlas, UV).rgb;
	// The atlas contains two irises. The rings exclude the pupils and sclera veins.
	bool mirrored = UV.y > 0.5;
	vec2 iris_uv = UV - (mirrored ? vec2(0.291, 0.709) : vec2(0.708, 0.298));
	iris_uv.x *= mirrored ? -1.0 : 1.0;
	float radius = length(iris_uv);
	float within_iris = 1.0 - smoothstep(0.107, 0.123, radius);
	vec3 pigment = OUTPUT_IS_SRGB ? eye : pow(eye, vec3(1.0 / 2.2));
	float peak = max(pigment.r, max(pigment.g, pigment.b));
	float chroma = peak - min(pigment.r, min(pigment.g, pigment.b));
	float luminance = dot(pigment, vec3(0.2126, 0.7152, 0.0722));
	float mask = within_iris * smoothstep(0.033, 0.043, radius) *
		smoothstep(0.018, 0.12, chroma) * (1.0 - smoothstep(0.40, 0.60, luminance));
	vec3 iris = mix(iris_color.rgb, vec3(dot(iris_color.rgb, vec3(0.30, 0.55, 0.15))), 0.32) * mix(0.27, 0.87, smoothstep(0.05, 0.57, peak));
	float ring = smoothstep(0.087, 0.105, radius) * within_iris;
	float lid = smoothstep(-0.0017, 0.00025, eye_height);
	vec3 sclera = eye * vec3(0.57, 0.49, 0.40);
	ALBEDO = mix(sclera, iris, mask) * (1.0 - 0.69 * lid) * (1.0 - 0.43 * ring);
	ROUGHNESS = 0.06;
	METALLIC = 0.0;
	SPECULAR = 0.0;
	CLEARCOAT = 0.0;
	CLEARCOAT_ROUGHNESS = 0.05;

	// The studio softbox is painted into both irises in matching anatomical coordinates.
	float glint = distance(iris_uv, vec2(-0.036, -0.022));
	EMISSION = ALBEDO * 0.32 + vec3(1.75, 1.56, 1.32) * (1.0 - smoothstep(0.010, 0.019, glint));
}
