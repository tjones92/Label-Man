shader_type spatial;
render_mode cull_back;

// One finish of a car: lacquer, chrome, glass or rubber. The street it stands in is worked out from the reflected ray, so
// shopfronts and sky slide along the bodywork as it drives. Dust, rust and chips follow the car's own coordinates.
uniform vec3 tone : source_color = vec3(0.3);
uniform float mirror = 0.05;     // reflection seen straight on
uniform float rim = 0.75;        // and at a glancing angle
uniform float flake = 0.0;
uniform float wear = 0.4;        // dust and fading; rust and chips come in past a third
uniform float body = 1.0;        // 0 for parts that carry dust but no rust
uniform float seed = 0.0;
uniform float glow = 0.0;        // lamps after dark
uniform vec3 sky = vec3(0.75, 0.85, 1.0);
uniform vec3 daylight = vec3(1.0);
uniform float shop_lights = 0.1;
uniform vec3 sun_from = vec3(-0.4, 0.7, 0.6);
uniform vec3 sun = vec3(1.0);

varying vec3 place;
varying vec3 facing;

void vertex() {
	place = VERTEX;
	facing = NORMAL;
}

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

float cloud(vec3 p) {
	return noise(p) * 0.55 + noise(p * 2.3 + 7.1) * 0.29 + noise(p * 5.1 + 3.7) * 0.16;
}

// What a ray leaving the car meets: the road, a row of buildings either side, or the sky over them.
vec3 street(vec3 from, vec3 ray) {
	vec3 above = sky * mix(2.3, 1.15, smoothstep(0.05, 0.85, ray.y));
	float side = ray.z > 0.0 ? 4.7 : -25.6;
	float far = min((side - from.z) / (abs(ray.z) < 0.02 ? 0.02 * sign(ray.z + 0.0001) : ray.z), 60.0);
	vec3 hit = from + ray * far;
	float lot = floor(hit.x / 5.8);
	float pick = hash(vec3(lot, side, 3.0));
	float roof = 10.5 + pick * 3.5;
	vec3 brick = mix(vec3(0.20, 0.10, 0.07), vec3(0.34, 0.27, 0.18), pick) * daylight;
	float blur = clamp(fwidth(hit.x) + fwidth(hit.y), 0.0, 3.0);
	float fine = 1.0 - smoothstep(0.5, 1.6, blur);
	vec2 bay = abs(fract(vec2(hit.x / 1.9, (hit.y - 4.6) / 3.2)) - 0.5);
	float pane = smoothstep(0.30, 0.24, bay.x) * smoothstep(0.32, 0.27, bay.y) * step(4.4, hit.y);
	vec3 wall = mix(brick, sky * 0.42, pane * fine);
	float glass = smoothstep(3.1, 2.8, hit.y) * smoothstep(0.5, 0.8, hit.y);
	vec3 shop = mix(vec3(0.16, 0.15, 0.14) * daylight, vec3(1.0, 0.78, 0.50) * shop_lights, 0.65) + sky * 0.10;
	wall = mix(wall, shop, glass);
	wall = mix(wall, mix(vec3(0.42, 0.10, 0.07), vec3(0.55, 0.50, 0.38), hash(vec3(lot, 9.0, side))) * daylight,
		smoothstep(3.0, 3.2, hit.y) * smoothstep(3.95, 3.8, hit.y) * fine);
	float open = smoothstep(roof - 0.4 - blur, roof + 0.4 + blur, hit.y);
	vec3 seen = mix(wall, above, max(open, smoothstep(30.0, 55.0, far)));
	vec3 road = vec3(0.17, 0.165, 0.155) * (daylight + sky * 0.4);
	return mix(road, seen, smoothstep(-0.03, 0.03, ray.y + from.y / max(far, 1.0)));
}

void fragment() {
	vec3 at = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 normal = normalize(mat3(INV_VIEW_MATRIX) * NORMAL);
	vec3 look = normalize(mat3(INV_VIEW_MATRIX) * VIEW);
	float square = clamp(dot(normal, look), 0.0, 1.0);
	vec3 p = place + seed * vec3(3.1, 0.0, 1.7);
	float patchy = cloud(p * 5.0);
	float grain = cloud(p * 21.0);

	// Road film: thickest along the sills, thrown up behind each wheel, and settled on the flat tops.
	float behind = 0.0;
	for (int i = 0; i < 2; i++) {
		vec2 off = place.xy - vec2(i == 0 ? 1.06 : -1.98, 0.40);
		behind = max(behind, exp(-dot(off * off, vec2(9.0, 13.0))));
	}
	float dust = smoothstep(0.80, 0.24, place.y + (patchy - 0.5) * 0.22) + behind * 0.55;
	dust += smoothstep(0.55, 0.98, facing.y) * smoothstep(0.35, 0.75, patchy) * 0.35;
	dust += smoothstep(0.55, 0.80, cloud(vec3(p.x * 26.0, p.y * 1.6, p.z * 26.0))) * smoothstep(0.5, 0.0, facing.y) * 0.22;   // rain streaks
	dust = clamp(dust * wear * 1.15, 0.0, 0.88);

	// Rust starts low on the sills and round the wheel openings, and blisters through elsewhere on an old car.
	float worn = smoothstep(0.30, 0.95, wear) * body;
	float arch = min(abs(length(place.xy - vec2(1.60, 0.345)) - 0.42), abs(length(place.xy - vec2(-1.42, 0.345)) - 0.42));
	float likely = max(smoothstep(0.50, 0.27, place.y), smoothstep(0.055, 0.0, arch)) * 0.30 + 0.02;
	float rust = smoothstep(0.03, -0.04, 0.74 - worn * likely - grain * 0.55 - patchy * 0.45 + 0.14) * worn;
	float chip = smoothstep(0.86, 0.89, noise(p * 41.0)) * smoothstep(0.60, 0.74, patchy) * worn * 0.8;

	vec3 paint = tone * mix(1.0 + flake * 0.55, 1.0 - flake * 0.45, pow(1.0 - square, 1.4));
	paint *= 1.0 + flake * (noise(p * 170.0) - 0.5) * 0.22;
	float faded = smoothstep(0.45, 0.95, facing.y) * smoothstep(0.25, 0.75, patchy) * wear * body;
	paint = mix(paint, mix(vec3(dot(paint, vec3(0.3, 0.6, 0.1))), vec3(0.6), 0.3), faded * 0.40);
	paint = mix(paint, vec3(0.42, 0.40, 0.37), chip);
	paint = mix(paint, mix(vec3(0.21, 0.085, 0.035), vec3(0.085, 0.035, 0.02), grain), rust);
	paint = mix(paint, vec3(0.235, 0.205, 0.165), dust * 0.72);

	float dull = (1.0 - dust * 0.80) * (1.0 - rust) * (1.0 - faded * 0.45) * (1.0 - chip * 0.7);
	float shine = (mirror + (rim - mirror) * pow(1.0 - square, 4.0)) * dull;
	shine *= 1.0 - smoothstep(0.60, 0.75, noise(p * 60.0)) * wear * 0.35 * step(0.4, mirror);     // pitted chrome
	shine *= 1.0 - 0.55 * body * smoothstep(0.08, 0.55, dot(paint, vec3(0.3, 0.6, 0.1)));     // pale paint shows its shine less
	vec3 ripple = (vec3(noise(p * 6.0), noise(p * 6.0 + 31.0), noise(p * 6.0 + 57.0)) - 0.5) * 0.045;
	// The pressed sides swell a little more than the model does: sky along the shoulder, the far roofs in a dark line below it,
	// and the road under that.
	float swell = (place.y - 0.665) * 2.1 * body * smoothstep(0.75, 0.35, abs(facing.y)) * step(place.y, 0.98);
	vec3 seen = street(at, reflect(-look, normalize(normal + ripple + vec3(0.0, swell, 0.0))));
	ALBEDO = paint * (1.0 - 0.55 * smoothstep(0.3, 0.9, mirror)) * (1.0 - 0.7 * shine);
	ROUGHNESS = mix(0.24, 0.90, 1.0 - dull * smoothstep(0.0, 0.05, rim));
	SPECULAR = 0.5 * dull;
	EMISSION = seen * shine * mix(vec3(1.0), tone * 1.15, step(0.4, mirror)) + tone * glow;
	// Metal flake lights up in a broad bloom round the sun's reflection, in the colour of the paint, under a small sharp glint.
	float toward = max(dot(normalize(normal + ripple), normalize(sun_from + look)), 0.0) * step(0.0, dot(normal, sun_from));
	EMISSION += sun * dull * (paint * flake * 1.5 * pow(toward, 14.0) + (0.10 + mirror) * 2.2 * pow(toward, 260.0) * step(0.04, mirror));
}
