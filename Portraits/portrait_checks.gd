extends SceneTree
## Run with a graphical display. Exercise the studio and standalone API.

const Studio = preload("res://Portraits/portrait_creator.gd")
const Head = Studio.Booth.Head
const PAPER := Color("#f7f6f4")

var _failures := 0


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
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

	await _style_sheet(renderer, directory)

	# The style sheet has pushed this sitter out of the booth cache.
	for i in 2:
		renderer.request_character(Studio.SAMPLE_SEEDS[0])
		var again: Image = await _capture(renderer)
		_check(first.get_data() == again.get_data(), "A seed must repaint identically.")
	studio._set_finish(false)
	var raw: Image = await _capture(renderer)
	_check(raw.get_data() != first.get_data(), "The finish toggle must change the portrait.")
	studio._set_finish(true)
	await _capture(renderer)

	await _age_sheet(renderer, directory)
	await _reference_sheet(renderer, directory)
	if _failures == 0:
		print("Verified wardrobe, framing, repeatability, age progression and finish toggle.")
	quit(1 if _failures else 0)


## Every hairstyle, front and turned, cycling through the outfits.
func _style_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var styles := Head.HAIR_NAMES.size()
	var sheet := _paper(styles / 2 * 350, 1600)
	for row in 2:
		for hair in styles:
			var key: String = Studio.SAMPLE_SEEDS[hair % Studio.SAMPLE_SEEDS.size()]
			var turn: float = Head.MAX_TURN if hair % 2 else -Head.MAX_TURN
			var angle := int(turn) if row == 1 else 0
			renderer.request_portrait(Studio.DNA.from_seed(key), angle, key,
				hair + 1, hair % Head.OUTFIT_NAMES.size() + 1)
			var image: Image = await _capture(renderer)
			_check_framing(image, "%s at %d" % [Head.HAIR_NAMES[hair], angle])
			_place(sheet, image, Vector2i(hair % (styles / 2), row * 2 + hair / (styles / 2)))
	_save(sheet, directory, "portrait-styles.png")


## Hold pose and styling fixed so age-related changes can be inspected at 1:1.
func _age_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var ages := [22, 50, 76]
	var samples := [0, 3, 6]
	var sheet := _paper(1125, 1140)
	for row in samples.size():
		var key: String = Studio.SAMPLE_SEEDS[samples[row]]
		var genes := Studio.DNA.from_seed(key)
		var youngest: Image
		var before := 0.0
		for column in ages.size():
			genes[Studio.DNA.Gene.AGE] = ages[column]
			renderer.request_portrait(genes, 0, key, 7, 1)
			var portrait: Image = await _capture(renderer)
			var image := portrait.get_region(Rect2i(93, 80, 375, 380))
			if column == 0:
				youngest = image
			else:
				var drift := _difference(youngest, image)
				_check(drift > before + 0.008, "%s barely changes by %d: %.4f" % [key, ages[column], drift])
				before = drift
			sheet.blend_rect(image, Rect2i(Vector2i.ZERO, image.get_size()), Vector2i(column * 375, row * 380))
	_save(sheet, directory, "portrait-ages.png")


## The same sitters bald and styled, to lay beside the painted reference.
func _reference_sheet(renderer: Studio.Renderer, directory: String) -> void:
	var sheet := _paper(1050, 800)
	var samples := [3, 7, 2]
	for column in samples.size():
		var key: String = Studio.SAMPLE_SEEDS[samples[column]]
		var genes := Studio.DNA.from_seed(key)
		genes[Studio.DNA.Gene.AGE] = 28
		var heights := []
		for row in 2:
			renderer.request_portrait(genes, 0, key, 0 if row == 0 else -1, 1)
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
