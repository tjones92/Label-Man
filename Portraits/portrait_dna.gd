extends RefCounted
## Stable seed format for the portrait creator. Each channel is sampled independently.

enum Gene { AGE, MELANIN, UNDERTONE, FACE_LENGTH, JAW, CHEEKS, NOSE_WIDTH, NOSE_DEPTH, EYE_TILT, LIPS, EARS, EYE_COLOR }

const LABELS := ["Age", "Melanin", "Undertone", "Face length", "Jaw width", "Cheekbones",
	"Nose width", "Nose length", "Eye tilt", "Lip fullness", "Ear width", "Eye color"]
const EYE_COLOR_NAMES := ["Dark Brown", "Warm Hazel", "Blue-Gray", "Muted Green"]
const EYE_COLORS := [Color("#75482d"), Color("#97723d"), Color("#718692"), Color("#6f7c62")]
const MIN_AGE := 18
const MAX_AGE := 80

# The younger plates have long lashes, so fewer men borrow their eyes.
const LASHES := [1.0, 1.0, 1.0, 0.55, 0.45, 0.6]
# Melanin of the sitter in each painting. Nearby plates are likelier picks.
const PLATE_TONES := [0.70, 0.38, 0.42, 0.88, 0.10, 0.48]
# The frowning plate would fight an open grin.
const FROWN := 1
const GRINS := [2, 4]
enum Pigment { BLACK, UMBER, CHESTNUT, SAND, SILVER }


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


static func age_amount(genes: PackedInt32Array) -> float:
	return clampf((genes[Gene.AGE] - 26.0) / (MAX_AGE - 26.0), 0.0, 1.0)


static func gray_amount(genes: PackedInt32Array, seed_text: String) -> float:
	var onset := lerpf(36.0, 52.0, roll(seed_text, "gray"))
	return smoothstep(onset, onset + 26.0, float(genes[Gene.AGE]))


static func hair_pigment(genes: PackedInt32Array, seed_text: String) -> int:
	var pick := roll(seed_text, "pigment")
	var fair := 1.0 - smoothstep(0.12, 0.62, genes[Gene.MELANIN] / 100.0)
	if pick < 0.24 * fair:
		return Pigment.SAND
	if pick < 0.52 * fair:
		return Pigment.CHESTNUT
	return Pigment.UMBER if pick < 0.52 * fair + (1.0 - 0.52 * fair) * 0.5 else Pigment.BLACK


## Which painting lends the head, its outline, the eyes, the nose and the mouth.
static func plates(genes: PackedInt32Array, seed_text: String) -> Dictionary[String, int]:
	var melanin := genes[Gene.MELANIN] / 100.0
	var picks: Dictionary[String, int] = {
		"head": _pick_plate(seed_text, "head", melanin, 0.16),
		"outline": _pick_plate(seed_text, "outline", melanin, 0.45),
		"mouth": _pick_plate(seed_text, "mouth", melanin, 0.30),
		"nose": _pick_plate(seed_text, "nose", melanin, 0.22),
	}
	picks["eyes"] = _pick_plate(seed_text, "eyes", melanin, 0.40, FROWN if picks["mouth"] in GRINS else -1)
	return picks


## Shader sliders from -1 to 1: the visible genes, then quieter seeded traits.
static func proportions(genes: PackedInt32Array, seed_text: String) -> Dictionary[String, float]:
	var sliders := {"face_length": Gene.FACE_LENGTH, "jaw": Gene.JAW, "cheeks": Gene.CHEEKS,
		"nose_width": Gene.NOSE_WIDTH, "nose_length": Gene.NOSE_DEPTH, "eye_tilt": Gene.EYE_TILT,
		"lips": Gene.LIPS, "ears": Gene.EARS}
	var values: Dictionary[String, float] = {}
	for key: String in sliders:
		values[key] = genes[sliders[key]] * 0.02 - 1.0
	for key in ["eye_spacing", "eye_size", "mouth_width", "forehead", "brow_height", "brow_weight"]:
		values[key] = roll(seed_text, key) * 2.0 - 1.0
	values["outline_mix"] = roll(seed_text, "outline_mix")
	return values


## A stable number from 0 to 1 for one named trait.
static func roll(seed_text: String, channel: String) -> float:
	return float(("label-man/portrait/v2/" + seed_text + "/" + channel).sha256_buffer().decode_u16(0)) / 65535.0


static func _pick_plate(seed_text: String, channel: String, melanin: float, spread: float, avoid := -1) -> int:
	var weights := PackedFloat32Array()
	var total := 0.0
	for i in PLATE_TONES.size():
		var gap: float = (PLATE_TONES[i] - melanin) / spread
		var weight := 0.0 if i == avoid else exp(-gap * gap) + 0.03
		if channel == "eyes":
			weight *= LASHES[i]
		weights.append(weight)
		total += weight
	var pick := roll(seed_text, "plate/" + channel) * total
	for i in weights.size():
		pick -= weights[i]
		if pick <= 0.0 and weights[i] > 0.0:
			return i
	return 0
