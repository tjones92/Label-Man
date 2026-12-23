extends SceneTree
## Run with a graphical display. Exercise the studio and standalone API.

const Studio = preload("res://Portraits/portrait_creator.gd")
const DNA = Studio.DNA
const Head = Studio.Booth.Head
const PAPER := Color("#f7f6f4")

var _failures := 0


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	_check_casting()
	var studio := Studio.new()
	root.add_child(studio)
	var renderer := studio._renderer
	var directory := ProjectSettings.globalize_path("res://").path_join("..").simplify_path()

	var sheet := _paper(1400, 800)
	var first: Image
	for i in Studio.SAMPLE_SEEDS.size():
		studio._apply_seed(Studio.SAMPLE_SEEDS[i])
		var image: Image = await _capture(renderer)
		_check_framing(image, Studio.SAMPLE_SEEDS[i])
		if i == 0:
			first = image.duplicate()
		_place(sheet, image, Vector2i(i % 4, i / 4))
	_save(sheet, directory, "portrait-cast.png")

	await _crowd_sheet(renderer, directory)

	# The crowd has pushed this sitter out of the booth cache.
	for i in 2:
		renderer.request_character(Studio.SAMPLE_SEEDS[0])
		var again: Image = await _capture(renderer)
		_check(first.get_data() == again.get_data(), "A seed must repaint identically.")
	studio._set_finish(false)
	var raw: Image = await _capture(renderer)
	_check(raw.get_data() != first.get_data(), "The finish toggle must change the portrait.")
	studio._set_finish(true)
	await _capture(renderer)

	await _style_sheet(renderer, directory)
	await _outfit_sheet(renderer, directory)
	await _age_sheet(renderer, directory)
	await _reference_sheet(renderer, directory)
	if _failures == 0:
		print("Verified casting, wardrobe, framing, repeatability, age progression and finish toggle.")
	quit(1 if _failures else 0)


## The seed tables must agree with the baked paint and keep the casts apart.
func _check_casting() -> void:
	var paint := "res://Portraits/Paint/%s.png"
	for table: Array in [[DNA.HAIR, "hair_%02d"], [DNA.OUTFITS, "bust_%02d"], [DNA.PLATE_TONES, "face_%02d"]]:
		var count: int = table[0].size()
		_check(ResourceLoader.exists(paint % (table[1] % (count - 1))), "%s has more names than paintings." % table[1])
		_check(not ResourceLoader.exists(paint % (table[1] % count)), "%s has unused paintings." % table[1])
	for channel: String in DNA.PLATE_WEIGHTS:
		_check(DNA.PLATE_WEIGHTS[channel].size() == DNA.PLATE_TONES.size(), channel + " weights do not match the faces.")
	var women := 0
	var extreme := 0
	for i in 400:
		var key := "casting-%d" % i
		var genes := DNA.from_seed(key)
		var sex := genes[DNA.Gene.SEX]
		women += sex
		var picks := DNA.plates(genes, key)
		for part: String in picks:
			_check(DNA.PLATE_SEX[picks[part]] == sex, "%s borrows its %s from the other cast." % [key, part])
		if picks["mouth"] in DNA.GRINS:
			_check(DNA.FROWN not in [picks["eyes"], picks["head"]], key + " grins under a frown.")
		_check(DNA.HAIR[DNA.hair_style(genes, key) - 1][1] == sex, key + " has the other cast's hair.")
		_check(DNA.OUTFITS[DNA.outfit(genes, key) - 1][1] == sex, key + " has the other cast's clothes.")
		var traits := DNA.proportions(genes, key)
		extreme += traits.values().count(1.0) + traits.values().count(-1.0)
		# Bone structure must not depend on age, or a career would change the face.
		genes[DNA.Gene.AGE] = 75
		_check(DNA.plates(genes, key) == picks and DNA.proportions(genes, key) == traits, key + " changes bones with age.")
	_check(women > 100 and women < 180, "%d of 400 seeds are women." % women)
	_check(extreme < 40, "%d traits of 400 seeds sit at a limit." % extreme)


## A row of men over a row of women, as the seeds make them.
func _crowd_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var sheet := _paper(2800, 1600)
	var seen := [0, 0]
	var i := 0
	while seen.min() < 16:
		var key := "crowd-%d" % i
		i += 1
		var genes := DNA.from_seed(key)
		var sex := genes[DNA.Gene.SEX]
		if seen[sex] == 16:
			continue
		renderer.request_character(key)
		var image: Image = await _capture(renderer)
		_check_framing(image, key)
		_place(sheet, image, Vector2i(seen[sex] % 8, sex * 2 + seen[sex] / 8))
		seen[sex] += 1
	_save(sheet, directory, "portrait-crowd.png")


## Every hairstyle, turned one way and then the other, on young and old.
func _style_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var styles := DNA.HAIR.size()
	var sheet := _paper(3500, ceili(styles / 10.0) * 400)
	for hair in styles:
		var sex: int = DNA.HAIR[hair][1]
		var key := "style-%d" % (hair % 7)
		var genes := DNA.from_seed(key)
		genes[DNA.Gene.SEX] = sex
		genes[DNA.Gene.AGE] = [24, 38, 58][hair % 3]
		var angle: int = [0, int(Head.MAX_TURN), -int(Head.MAX_TURN)][hair % 3]
		renderer.request_portrait(genes, angle, key, hair + 1, -1)
		var image: Image = await _capture(renderer)
		_check_framing(image, "%s at %d" % [DNA.HAIR[hair][0], angle])
		_place(sheet, image, Vector2i(hair % 10, hair / 10))
	_save(sheet, directory, "portrait-styles.png")


func _outfit_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var sheet := _paper(2450, 800)
	for outfit in DNA.OUTFITS.size():
		var key := "outfit-%d" % outfit
		var genes := DNA.from_seed(key)
		genes[DNA.Gene.SEX] = DNA.OUTFITS[outfit][1]
		renderer.request_portrait(genes, 0, key, -1, outfit + 1)
		var image: Image = await _capture(renderer)
		_check_framing(image, DNA.OUTFITS[outfit][0])
		_place(sheet, image, Vector2i(outfit % 7, outfit / 7))
	_save(sheet, directory, "portrait-outfits.png")


## Hold pose and styling fixed so age-related changes can be inspected at 1:1.
func _age_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var ages := [18, 34, 50, 65, 78]
	var samples := [["style-1", 0, 7], ["style-3", 0, 14], ["style-5", 0, 18], ["style-2", 1, 33], ["style-4", 1, 24]]
	var sheet := _paper(ages.size() * 375, samples.size() * 380)
	for row in samples.size():
		var key: String = samples[row][0]
		var genes := DNA.from_seed(key)
		genes[DNA.Gene.SEX] = samples[row][1]
		var youngest: Image
		var before := 0.0
		for column in ages.size():
			genes[DNA.Gene.AGE] = ages[column]
			renderer.request_portrait(genes, 0, key, samples[row][2], -1)
			var portrait: Image = await _capture(renderer)
			var image := portrait.get_region(Rect2i(93, 80, 375, 380))
			if column == 0:
				youngest = image
			else:
				var drift := _difference(youngest, image)
				_check(drift > before + 0.004, "%s barely changes by %d: %.4f after %.4f" % [key, ages[column], drift, before])
				before = drift
			sheet.blend_rect(image, Rect2i(Vector2i.ZERO, image.get_size()), Vector2i(column * 375, row * 380))
	_save(sheet, directory, "portrait-ages.png")


## Bald and styled young sitters, to lay beside the painted reference.
func _reference_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var samples := ["style-0", "style-1", "style-3", "style-6", "crowd-3", "crowd-5"]
	var sheet := _paper(samples.size() * 350, 800)
	for column in samples.size():
		var key: String = samples[column]
		var genes := DNA.from_seed(key)
		genes[DNA.Gene.AGE] = 28
		genes[DNA.Gene.SEX] = int(column >= 4)
		var heights := []
		for row in 2:
			renderer.request_portrait(genes, 0, key, 0 if row == 0 else -1, -1)
			var image: Image = await _capture(renderer)
			heights.append(image.get_used_rect().position.y)
			_place(sheet, image, Vector2i(column, row))
		_check(heights[1] < heights[0], "%s should gain height from the hair." % key)
	_save(sheet, directory, "portrait-reference.png")


func _capture(renderer: Studio.Renderer) -> Image:
	var texture: Texture2D = await renderer.portrait_ready
	return texture.get_image()


func _check_framing(image: Image, label: String) -> void:
	var bounds := image.get_used_rect()
	_check(image.get_size() == Studio.Booth.PORTRAIT_SIZE, label + " has the wrong size.")
	_check(bounds.size.y > 450 and bounds.position.y > 0, "%s is cropped: %s" % [label, bounds])
	_check(bounds.position.x > 0 and bounds.end.x < image.get_width(), "%s is cropped: %s" % [label, bounds])


## Mean brightness change across the painted face and hairline.
func _difference(a: Image, b: Image) -> float:
	var total := 0.0
	var count := 0
	for y in range(20, 300, 2):
		for x in range(90, 285, 2):
			total += absf(a.get_pixel(x, y).get_luminance() - b.get_pixel(x, y).get_luminance())
			count += 1
	return total / count


func _paper(width: int, height: int) -> Image:
	var sheet := Image.create(width, height, false, Image.FORMAT_RGBA8)
	sheet.fill(PAPER)
	return sheet


func _place(sheet: Image, image: Image, cell: Vector2i) -> void:
	image.resize(350, 400, Image.INTERPOLATE_LANCZOS)
	sheet.blend_rect(image, Rect2i(0, 0, 350, 400), cell * Vector2i(350, 400))


func _save(sheet: Image, directory: String, file: String) -> void:
	var path := directory.path_join(file)
	_check(sheet.save_png(path) == OK, "Could not save " + path)
	print("Saved ", path)


func _check(passed: bool, message: String) -> void:
	if not passed:
		_failures += 1
		printerr("FAILED: ", message)
