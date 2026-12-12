shader_type spatial;
render_mode unshaded, cull_disabled;

// The source atlases already contain studio lighting. Treat them as value
// studies, reserving the lightest paint for shirt fronts and metal details.
uniform sampler2D atlas : filter_linear_mipmap_anisotropic;
uniform bool hair;
uniform bool curl;
varying vec3 position;
uniform int swatch;
uniform vec3 hair_color;
uniform float age;

void vertex() {
	// Bring the raised collar in toward the neck without narrowing the shoulders.
	if (!hair) {
		float collar = smoothstep(1.394, 1.485, VERTEX.y)
			* (1.0 - smoothstep(0.065, 0.136, abs(VERTEX.x)));
		VERTEX.x *= 1.0 - 0.095 * collar;
	}
	position = VERTEX;
}

void fragment() {
	vec3 dye = texture(atlas, UV).rgb;
	float value = dot(dye, vec3(0.32, 0.52, 0.16));
	float light = max(dot(NORMAL, normalize(vec3(-0.5, 0.7, 0.65))), 0.0);
	vec3 ink = vec3(0.105, 0.072, 0.079);
	vec3 paint;
	if (hair) {
		if (curl) {
			value = 0.10 + 0.08 * sin(PI * UV.x) + 0.04 * sin(11.0 * UV.y);
		}
		float strand = pow(value, 0.65) * 0.88 + light * 0.18;
		paint = mix(ink, hair_color, strand + age * 0.19);
		// A broken band of warm reflected light across the pompadour.
		float rake = position.x * 0.6 + position.y * 0.12 + position.z;
		float bristle = sin(1450.0 * rake + 1.6 * sin(position.x * 330.0));
		float band = smoothstep(0.33, 0.72, value + 0.18 * light + 0.046 * bristle);
		float shine = max(dot(NORMAL, normalize(vec3(-0.32, 0.58, 0.76))), 0.0);
		band += 0.56 * smoothstep(0.935, 0.994, shine + 0.018 * bristle);
		paint += vec3(0.15, 0.11, 0.08) * band * (1.0 - 0.45 * age);
	} else {
		vec3 cloth = swatch == 0 ? vec3(0.28, 0.44, 0.45) :
			swatch == 1 ? vec3(0.76, 0.30, 0.20) :
			swatch == 2 ? vec3(0.78, 0.51, 0.24) : vec3(0.32, 0.34, 0.42);
		float red = smoothstep(0.18, 0.50, dye.r - dye.g);
		cloth = mix(cloth, vec3(0.72, 0.26, 0.16), red);
		float white = smoothstep(0.54, 0.90, min(dye.b, dye.g));
		paint = mix(ink, cloth, clamp(value * 1.2 + light * 0.28, 0.0, 1.0));
		paint = mix(paint, vec3(0.98, 0.86, 0.68), white);
		float fold = smoothstep(0.16, 0.30, value) - smoothstep(0.30, 0.45, value);
		paint *= 1.0 - 0.18 * fold + 0.08 * light;
		float lining = smoothstep(1.417, 1.461, position.y) *
			(1.0 - smoothstep(0.057, 0.079, abs(position.x)));
		paint = mix(paint, ink, 0.75 * lining);
	}
	ALBEDO = OUTPUT_IS_SRGB ? paint : pow(paint, vec3(2.2));
}
