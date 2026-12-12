extends SceneTree
## Run with a graphical display. Exercise the studio and standalone API.

const Studio = preload("res://Portraits/portrait_creator.gd")


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var studio := Studio.new()
	root.add_child(studio)
	var renderer := studio._renderer
	var sheet := Image.create(1400, 800, false, Image.FORMAT_RGBA8)
	sheet.fill(Color("#faf6ed"))
	var first: Image
	for i in Studio.SAMPLE_SEEDS.size():
		studio._apply_seed(Studio.SAMPLE_SEEDS[i])
		var texture: Texture2D = await renderer.portrait_ready
		var img := texture.get_image()
		_check_pigment(renderer._booth._head)
		assert(img.get_size() == Vector2i(560, 640))
		assert(img.get_used_rect().size.y > 500 and img.get_used_rect().position.y > 0)
		if i == 0:
			first = img.duplicate()
		img.resize(350, 400, Image.INTERPOLATE_LANCZOS)
		sheet.blend_rect(img, Rect2i(0, 0, 350, 400), Vector2i(i % 4 * 350, i / 4 * 400))
	var path := ProjectSettings.globalize_path("res://").path_join("../portrait-cast.png").simplify_path()
	var result := sheet.save_png(path)
	assert(result == OK)
	print("Portrait sheet saved to ", path)
	for angle in [0, 26]:
		for hair in 5:
			for outfit in 3:
				renderer.request_portrait(Studio.DNA.from_seed(Studio.SAMPLE_SEEDS[0]),
					angle, Studio.SAMPLE_SEEDS[0], hair, outfit)
				var sample: Texture2D = await renderer.portrait_ready
				var bounds := sample.get_image().get_used_rect()
				assert(bounds.size.y > 450 and bounds.position.y > 0, str([angle, hair, outfit, bounds]))
	for i in 2:
		renderer.request_character(Studio.SAMPLE_SEEDS[0])
		var repeated: Texture2D = await renderer.portrait_ready
		assert(first.get_data() == repeated.get_image().get_data())
	studio._set_finish(false)
	var raw: Texture2D = await renderer.portrait_ready
	assert(raw.get_image().get_data() != first.get_data())
	studio._set_finish(true)
	await _age_sheet(renderer, path.get_base_dir())
	await _reference_sheet(renderer, path.get_base_dir())
	print("Verified wardrobe, framing, repeatability, age progression and finish toggle.")
	quit()


func _age_sheet(renderer: Studio.Renderer, directory: String) -> void:
	# Hold pose and styling fixed so age-related changes can be inspected at 1:1.
	var sheet := Image.create(1125, 996, false, Image.FORMAT_RGBA8)
	sheet.fill(Color("#faf6ed"))
	var ages := [22, 50, 76]
	var samples := [0, 3, 6]
	for row in samples.size():
		var key: String = Studio.SAMPLE_SEEDS[samples[row]]
		var genes := Studio.DNA.from_seed(key)
		var previous: Image
		for column in ages.size():
			genes[Studio.DNA.Gene.AGE] = ages[column]
			renderer.request_portrait(genes, 0, key, 3, 1)
			var texture: Texture2D = await renderer.portrait_ready
			var face := texture.get_image().get_region(Rect2i(93, 103, 375, 332))
			assert(previous == null or previous.get_data() != face.get_data())
			sheet.blend_rect(face, Rect2i(Vector2i.ZERO, face.get_size()), Vector2i(column * 375, row * 332))
			previous = face
	var result := sheet.save_png(directory.path_join("portrait-ages.png"))
	assert(result == OK)


func _check_pigment(head: Studio.Booth.Head) -> void:
	var pigment: Vector3 = head._brows.get_shader_parameter("hair_color")
	for material in head._wardrobe_materials:
		if material.get_shader_parameter("hair"):
			assert(material.get_shader_parameter("hair_color") == pigment)


func _reference_sheet(renderer: Studio.Renderer, directory: String) -> void:
	# Hold the pose and wardrobe constant across the bald and styled rows.
	var sheet := Image.create(1050, 800, false, Image.FORMAT_RGBA8)
	sheet.fill(Color("#f7f6f4"))
	var samples := [3, 6, 0]
	for column in samples.size():
		var key: String = Studio.SAMPLE_SEEDS[samples[column]]
		var genes := Studio.DNA.from_seed(key)
		for row in 2:
			renderer.request_portrait(genes, 0, key, 0 if row == 0 else -1, -1)
			var texture: Texture2D = await renderer.portrait_ready
			var image := texture.get_image()
			var mask := renderer._booth.feature_map.get_image()
			assert(mask.get_size() == image.get_size())
			var hair := false
			var focal := false
			for y in range(0, 400, 10):
				for x in range(100, 460, 10):
					var pixel := mask.get_pixel(x, y)
					hair = hair or pixel.g > 0.9
					focal = focal or pixel.r > 0.9
			assert(focal and hair == (row == 1))
			image.resize(350, 400, Image.INTERPOLATE_LANCZOS)
			sheet.blend_rect(image, Rect2i(Vector2i.ZERO, image.get_size()), Vector2i(column * 350, row * 400))
	var result := sheet.save_png(directory.path_join("portrait-reference.png"))
	assert(result == OK)
