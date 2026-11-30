extends RefCounted
## Stable seed format for the portrait creator. Each channel is sampled independently.

enum Gene { AGE, MELANIN, UNDERTONE, FACE_LENGTH, JAW, CHEEKS, NOSE_WIDTH, NOSE_DEPTH, EYE_TILT, LIPS, EARS, EYE_COLOR }

const LABELS := ["Age", "Melanin", "Undertone", "Face length", "Jaw width", "Cheekbones",
	"Nose width", "Nose profile", "Eye tilt", "Lip fullness", "Ear width", "Eye color"]
const EYE_COLOR_NAMES := ["Dark Brown", "Warm Hazel", "Blue-Gray", "Muted Green"]
const EYE_COLORS := [Color("#75482d"), Color("#97723d"), Color("#718692"), Color("#6f7c62")]
const MIN_AGE := 18
const MAX_AGE := 80
const HEAD_SHAPES := ["head-diamond", "head-invertedtriangular", "head-oval",
	"head-rectangular", "head-round"]
const NOSE_SHAPES := ["nose-curve-convex", "nose-greek-incr", "nose-base-up",
	"nose-scale-vert-incr", "nose-point-up", "nose-compression-uncompress"]


const SAFE_DETAILS := ["cheek-volume-incr", "chin-cleft-incr", "chin-prominent-incr",
	"ear-lobe-incr", "ear-flap-incr", "forehead-temple-incr"]

static func from_seed(seed_text: String) -> PackedInt32Array:
	var bytes := ("label-man/portrait/v1/" + seed_text).sha256_buffer()
	var genes := PackedInt32Array()
	for i in LABELS.size():
		var unit := float(bytes.decode_u16(i * 2)) / 65535.0
		if i == Gene.AGE:
			genes.append(roundi(lerpf(MIN_AGE, MAX_AGE, unit)))
		elif i == Gene.EYE_COLOR:
			genes.append(int(unit >= 0.44) + int(unit >= 0.66) + int(unit >= 0.84))
		else:
			genes.append(roundi(unit * 100.0))
	return genes


static func morph_amount(genes: PackedInt32Array, gene: Gene, decreasing := false) -> float:
	if gene == Gene.AGE:
		return age_amount(genes)
	var amount := genes[gene] * 0.02 - 1.0
	return clampf(-amount if decreasing else amount, 0.0, 1.0)


static func age_amount(genes: PackedInt32Array) -> float:
	return smoothstep(28.0, float(MAX_AGE), float(genes[Gene.AGE]))


static func detail_weights(seed_text: String, keys: Dictionary[String, float]) -> Dictionary[String, float]:
	var weights: Dictionary[String, float] = {}
	if seed_text.is_empty():
		return weights

	var seed := "label-man/portrait/details/v1/" + seed_text + "/"
	var profile := _pick_shape(seed + "head", HEAD_SHAPES)
	var nose := _pick_shape(seed + "nose", NOSE_SHAPES)
	for key in keys:
		var canonical := key.trim_prefix("l-").trim_prefix("r-")
		var roll := _detail_roll(seed + canonical)
		var amount: float
		if key in HEAD_SHAPES:
			# A distinct silhouette needs one coherent profile.
			amount = lerpf(0.38, 0.64, roll) if key == profile else 0.0
		elif key in NOSE_SHAPES:
			amount = lerpf(0.34, 0.62, roll) if key == nose else 0.0
		elif canonical in SAFE_DETAILS:
			# Sparse details keep neighboring morphs from averaging together.
			amount = smoothstep(0.46, 0.96, roll)
			if key != canonical:
				amount *= lerpf(0.88, 1.0, _detail_roll(seed + key))
		weights[key] = keys[key] * amount
	return weights


static func _detail_roll(channel: String) -> float:
	return float(channel.sha256_buffer().decode_u16(0)) / 65535.0


static func _pick_shape(channel: String, choices: Array) -> String:
	return choices[mini(int(_detail_roll(channel) * choices.size()), choices.size() - 1)]
