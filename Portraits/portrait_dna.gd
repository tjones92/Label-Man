extends RefCounted
## Stable seed format for the portrait creator. Each channel is sampled independently.

enum Gene { AGE, MELANIN, UNDERTONE, FACE_LENGTH, JAW, CHEEKS, NOSE_WIDTH, NOSE_DEPTH, EYE_TILT, LIPS, EARS, EYE_COLOR, SEX }
enum Sex { MAN, WOMAN }
enum Pigment { BLACK, UMBER, CHESTNUT, SAND, SILVER }

const LABELS := ["Age", "Melanin", "Undertone", "Face length", "Jaw width", "Cheekbones",
	"Nose width", "Nose length", "Eye tilt", "Lip fullness", "Ear width", "Eye color", "Cast"]
const SEX_NAMES := ["Man", "Woman"]
const EYE_COLOR_NAMES := ["Dark Brown", "Warm Hazel", "Blue-Gray", "Muted Green"]
const EYE_COLORS := [Color("#75482d"), Color("#97723d"), Color("#718692"), Color("#6f7c62")]
const MIN_AGE := 18
const MAX_AGE := 80
const WOMEN := 0.35

# The painted faces, in the order of FACES in Tools/plates.py: six men, then seven
# women. Tones are the melanin of each sitter. Nearby plates are likelier picks.
const PLATE_SEX := [0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1]
const PLATE_TONES := [0.70, 0.38, 0.42, 0.88, 0.10, 0.48, 0.90, 0.06, 0.36, 0.50, 0.74, 0.22, 0.44]
# The teen pop men (3 to 5) have soft jaws and long lashes, so they mostly lend
# noses, mouths and skin. The woman turned aside (8) lends no head.
const PLATE_WEIGHTS := {
	"head": [1.0, 1.0, 1.0, 0.35, 0.25, 0.45, 1.0, 1.0, 0.0, 0.9, 1.0, 1.0, 1.0],
	"outline": [1.0, 1.0, 1.0, 0.20, 0.15, 0.35, 1.0, 1.0, 0.0, 1.0, 1.0, 1.0, 1.0],
	"eyes": [1.0, 1.0, 1.0, 0.12, 0.08, 0.20, 1.0, 1.0, 1.0, 1.0, 0.8, 0.8, 0.8],
	"nose": [1.0, 1.0, 1.0, 0.80, 0.70, 0.85, 1.0, 1.0, 0.8, 1.0, 1.0, 1.0, 1.0],
	"mouth": [1.0, 1.0, 0.8, 0.50, 0.40, 0.65, 1.0, 1.0, 0.6, 0.6, 1.0, 0.6, 1.0],
}
# A stern brow and flat cheeks would fight an open grin.
const FROWN := 1
const GRINS := [2, 4, 8, 9, 11]
# Millimeter sliders lean toward these for each cast.
const LEANINGS := [
	{"jaw": 0.16, "brow_weight": 0.22, "brow_height": -0.16, "eye_size": -0.12, "eye_tilt": -0.08},
	{"jaw": -0.10, "brow_weight": -0.10, "eye_size": 0.06},
]

# Styles in the order of HAIRS in Tools/plates.py: name, cast and how often it comes up.
const HAIR := [
	["Pompadour", 0, 1.0], ["Quiff", 0, 1.0], ["Curly Pompadour", 0, 0.8], ["Swept Part", 0, 1.0], ["Brushed Fringe", 0, 0.8],
	["Curls", 0, 0.9], ["Side Part", 0, 1.1], ["Waves", 0, 1.0], ["Brushback", 0, 1.0], ["Close Curls", 0, 1.0],
	["Marcel Wave", 0, 0.8], ["Flat-top", 0, 0.8], ["Windswept", 0, 0.7], ["Slick Back", 0, 1.1], ["Shaggy Mop", 0, 0.7],
	["Slick Peak", 0, 1.0], ["Contour Part", 0, 1.1], ["Silver Sweep", 0, 1.0], ["Swept Back", 0, 1.0], ["Pork Pie Hat", 0, 0.35],
	["Fedora", 0, 0.45], ["Straw Cowboy Hat", 0, 0.2], ["Newsboy Cap", 0, 0.3],
	["Sculpted Wave", 1, 1.0], ["Pin Curls", 1, 0.9], ["Beehive", 1, 1.0], ["Flip Bob", 1, 1.0], ["Headband Bouffant", 1, 0.8],
	["Ribbon Half-up", 1, 0.5], ["Long Flip", 1, 1.0], ["Comb Waves", 1, 0.8], ["Headband Fringe", 1, 0.7], ["Side-swept Curls", 1, 1.0],
	["French Twist", 1, 1.0], ["Pillbox Hat", 1, 0.4], ["Ranch Hat", 1, 0.2], ["Long Wave", 1, 1.0], ["Bandana Curls", 1, 0.4],
]
const OUTFITS := [
	["Stage Collar", 0, 1.0], ["Contrast Collar", 0, 1.0], ["Open Collar", 0, 1.0], ["Crew Neck", 0, 0.8], ["Sport Jacket", 0, 1.0],
	["Knit Polo", 0, 0.9], ["Biker Jacket", 0, 0.4], ["Ribbon Tie Jacket", 0, 0.4],
	["Camp Shirt", 1, 1.0], ["Shirt and Jacket", 1, 1.0], ["Work Shirt", 1, 1.0], ["Crew Sweater", 1, 0.8], ["Turtleneck", 1, 0.9], ["Boat Neck", 1, 0.9],
]


static func from_seed(seed_text: String) -> PackedInt32Array:
	var bytes := ("label-man/portrait/v1/" + seed_text).sha256_buffer()
	var genes := PackedInt32Array()
	for i in LABELS.size():
		var unit := float(bytes.decode_u16(i * 2)) / 65535.0
		if i == Gene.AGE:
			genes.append(roundi(lerpf(MIN_AGE, MAX_AGE, unit)))
		elif i == Gene.EYE_COLOR:
			genes.append(int(unit >= 0.44) + int(unit >= 0.66) + int(unit >= 0.84))
		elif i == Gene.SEX:
			genes.append(Sex.WOMAN if unit < WOMEN else Sex.MAN)
		elif i >= Gene.FACE_LENGTH:
			genes.append(roundi(50.0 + 50.0 * bell(seed_text, LABELS[i], 1.0)))
		else:
			genes.append(roundi(unit * 100.0))
	return genes


static func is_woman(genes: PackedInt32Array) -> bool:
	return genes[Gene.SEX] == Sex.WOMAN


static func age_amount(genes: PackedInt32Array) -> float:
	return clampf((genes[Gene.AGE] - 26.0) / (MAX_AGE - 26.0), 0.0, 1.0)


## Fades out by 26, where the painted faces start.
static func youth_amount(genes: PackedInt32Array) -> float:
	return clampf((26.0 - genes[Gene.AGE]) / 9.0, 0.0, 1.0)


static func gray_amount(genes: PackedInt32Array, seed_text: String) -> float:
	var onset := lerpf(36.0, 52.0, roll(seed_text, "gray"))
	return smoothstep(onset, onset + 26.0, float(genes[Gene.AGE]))


## How far a man's hairline climbs. Most men keep theirs until middle age.
static func recession(genes: PackedInt32Array, seed_text: String) -> float:
	if is_woman(genes):
		return 0.0
	return pow(roll(seed_text, "recede"), 1.4) * smoothstep(28.0, 66.0, float(genes[Gene.AGE]))


## Beard shadow. Some men shave closer than others and boys hardly need to.
static func stubble(genes: PackedInt32Array, seed_text: String) -> float:
	if is_woman(genes):
		return 0.0
	return lerpf(0.15, 1.0, roll(seed_text, "stubble")) * smoothstep(17.0, 27.0, float(genes[Gene.AGE]))


## 0 for a shaved lip, otherwise from a pencil line to a full moustache.
static func mustache(genes: PackedInt32Array, seed_text: String) -> float:
	if is_woman(genes) or genes[Gene.AGE] < 21 or roll(seed_text, "mustache") > 0.22:
		return 0.0
	return lerpf(0.05, 1.0, roll(seed_text, "mustache_size"))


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
	var mouth := _pick_plate(genes, seed_text, "mouth", 0.30)
	var avoid := FROWN if mouth in GRINS else -1
	return {
		"head": _pick_plate(genes, seed_text, "head", 0.26, avoid),
		"outline": _pick_plate(genes, seed_text, "outline", 0.45),
		"mouth": mouth,
		"nose": _pick_plate(genes, seed_text, "nose", 0.22),
		"eyes": _pick_plate(genes, seed_text, "eyes", 0.40, avoid),
	}


## Shader sliders from -1 to 1: the visible genes, then quieter seeded traits.
static func proportions(genes: PackedInt32Array, seed_text: String) -> Dictionary[String, float]:
	var sliders := {"face_length": Gene.FACE_LENGTH, "jaw": Gene.JAW, "cheeks": Gene.CHEEKS,
		"nose_width": Gene.NOSE_WIDTH, "nose_length": Gene.NOSE_DEPTH, "eye_tilt": Gene.EYE_TILT,
		"lips": Gene.LIPS, "ears": Gene.EARS}
	var values: Dictionary[String, float] = {}
	for key: String in sliders:
		values[key] = genes[sliders[key]] * 0.02 - 1.0
	for key in ["eye_spacing", "eye_size", "mouth_width", "forehead", "brow_height", "brow_weight", "age_build"]:
		values[key] = bell(seed_text, key, 0.9)
	# Wide-set eyes and a square jaw go with a wider mouth.
	values["mouth_width"] = 0.7 * values["mouth_width"] + 0.30 * values["eye_spacing"] + 0.20 * values["jaw"]
	var leanings: Dictionary = LEANINGS[genes[Gene.SEX]]
	for key: String in leanings:
		values[key] += leanings[key]
	for key: String in values:
		values[key] = clampf(values[key], -1.0, 1.0)
	values["outline_mix"] = roll(seed_text, "outline_mix") * 0.6
	return values


## The style a character would choose. Numbers start at 1. Zero means none.
static func hair_style(genes: PackedInt32Array, seed_text: String) -> int:
	return 1 + _pick_style(HAIR, genes, roll(seed_text, "hair"))


static func outfit(genes: PackedInt32Array, seed_text: String) -> int:
	return 1 + _pick_style(OUTFITS, genes, roll(seed_text, "outfit"))


static func names(styles: Array) -> Array:
	return styles.map(func(style: Array) -> String: return style[0])


## A stable number from 0 to 1 for one named trait.
static func roll(seed_text: String, channel: String) -> float:
	return float(("label-man/portrait/v2/" + seed_text + "/" + channel).sha256_buffer().decode_u16(0)) / 65535.0


## Three rolls make a bell curve from -reach to reach. Even odds on every trait
## would give nearly everyone some extreme feature.
static func bell(seed_text: String, channel: String, reach: float) -> float:
	var sum := roll(seed_text, channel + "/a") + roll(seed_text, channel + "/b") + roll(seed_text, channel + "/c")
	return (sum / 1.5 - 1.0) * reach


static func _pick_plate(genes: PackedInt32Array, seed_text: String, channel: String, spread: float, avoid := -1) -> int:
	var weights := PackedFloat32Array()
	for i in PLATE_TONES.size():
		var gap: float = (PLATE_TONES[i] - genes[Gene.MELANIN] / 100.0) / spread
		var fits: bool = PLATE_SEX[i] == genes[Gene.SEX] and i != avoid
		weights.append((exp(-gap * gap) + 0.06) * PLATE_WEIGHTS[channel][i] if fits else 0.0)
	return _weighted(weights, roll(seed_text, "plate/" + channel))


static func _pick_style(styles: Array, genes: PackedInt32Array, unit: float) -> int:
	var weights := PackedFloat32Array()
	for style: Array in styles:
		weights.append(style[2] if style[1] == genes[Gene.SEX] else 0.0)
	return _weighted(weights, unit)


static func _weighted(weights: PackedFloat32Array, unit: float) -> int:
	var total := 0.0
	for weight in weights:
		total += weight
	var pick := unit * total
	var last := 0
	for i in weights.size():
		if weights[i] <= 0.0:
			continue
		last = i
		pick -= weights[i]
		if pick <= 0.0:
			break
	return last
