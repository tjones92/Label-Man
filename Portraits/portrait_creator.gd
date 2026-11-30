extends Control

const DNA = preload("res://Portraits/portrait_dna.gd")
const Booth = preload("res://Portraits/portrait_booth.gd")
const FINISH_SHADER = preload("res://Portraits/portrait_finish.gdshader")
const SAMPLE_SEEDS := ["studio-0329", "studio-2459", "studio-2919", "studio-0439",
	"studio-0386", "studio-3384", "studio-2868", "studio-1487"]
const PAPER := Color("#f0e4cd")
const INK := Color("#202c2b")
const MUTED := Color("#596561")
const ACCENT := Color("#9d4a35")

var _booth := Booth.new()
var _genes := PackedInt32Array()
var _seed_genes := PackedInt32Array()
var _active_seed := ""
var _angle := Booth.DEFAULT_ANGLE
var _hair := 0
var _outfit := 0
var _finish := ShaderMaterial.new()
var _canvas := SubViewport.new()
var _paint := TextureRect.new()
var _preview: TextureRect
var _seed: LineEdit
var _caption: Label
var _status: Label
var _save: Button
var _save_dialog: FileDialog
var _sliders: Array[HSlider] = []
var _readouts: Array[Label] = []
var _samples: Array[Button] = []


func _ready() -> void:
	get_window().title = "Label Man | Portrait Studio"
	theme = _studio_theme()
	_sliders.resize(DNA.LABELS.size())
	_readouts.resize(DNA.LABELS.size())
	_build_interface()
	add_child(_booth)
	_canvas.size = _booth.size
	_canvas.transparent_bg = true
	_canvas.render_target_update_mode = SubViewport.UPDATE_DISABLED
	add_child(_canvas)
	_canvas.add_child(_paint)
	_paint.size = Vector2(_canvas.size)
	_paint.material = _finish
	_booth.portrait_ready.connect(_show_portrait)
	_apply_seed(SAMPLE_SEEDS[0])


func _build_interface() -> void:
	var paper := ColorRect.new()
	paper.color = PAPER
	paper.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(paper)
	paper.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var page := MarginContainer.new()
	for edge in ["left", "right"]:
		page.add_theme_constant_override("margin_" + edge, 68)
	for edge in ["top", "bottom"]:
		page.add_theme_constant_override("margin_" + edge, 38)
	add_child(page)
	page.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var layout := VBoxContainer.new()
	layout.add_theme_constant_override("separation", 20)
	page.add_child(layout)
	var header := HBoxContainer.new()
	layout.add_child(header)
	var title := _label("Portrait Studio", 62, INK)
	var display_face := SystemFont.new()
	display_face.font_names = PackedStringArray(["Georgia", "Liberation Serif", "DejaVu Serif"])
	title.add_theme_font_override("font", display_face)
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)
	var studio := _label("LABEL MAN  /  1960s", 20, ACCENT)
	studio.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	header.add_child(studio)
	layout.add_child(HSeparator.new())

	var columns := HBoxContainer.new()
	columns.size_flags_vertical = Control.SIZE_EXPAND_FILL
	columns.add_theme_constant_override("separation", 38)
	layout.add_child(columns)
	var preview_column := VBoxContainer.new()
	preview_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	preview_column.size_flags_stretch_ratio = 0.9
	preview_column.add_theme_constant_override("separation", 14)
	columns.add_child(preview_column)
	_build_preview(preview_column)

	var controls := VBoxContainer.new()
	controls.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	controls.size_flags_stretch_ratio = 1.1
	controls.add_theme_constant_override("separation", 17)
	columns.add_child(controls)
	_build_controls(controls)


func _build_preview(column: VBoxContainer) -> void:
	var plate := TextureRect.new()
	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 0.58, 1.0])
	gradient.colors = PackedColorArray([Color("#58736a"), Color("#364b48"), Color("#253735")])
	var backdrop := GradientTexture2D.new()
	backdrop.gradient = gradient
	backdrop.width = 512
	backdrop.height = 512
	backdrop.fill = GradientTexture2D.FILL_RADIAL
	backdrop.fill_from = Vector2(0.43, 0.38)
	backdrop.fill_to = Vector2(0.99, 0.99)
	plate.texture = backdrop
	plate.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	plate.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(plate)

	_preview = TextureRect.new()
	_preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_preview.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_finish.shader = FINISH_SHADER
	plate.add_child(_preview)
	_preview.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var bar := HBoxContainer.new()
	bar.add_theme_constant_override("separation", 8)
	column.add_child(bar)
	_caption = _label("", 20, MUTED)
	_caption.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bar.add_child(_caption)
	var angles := ButtonGroup.new()
	for option in [["Front", 0], ["Portrait (12°)", Booth.DEFAULT_ANGLE], ["Three-quarter", 26]]:
		var button := _button(option[0], _set_angle.bind(option[1]))
		button.toggle_mode = true
		button.button_group = angles
		button.button_pressed = option[1] == _angle
		bar.add_child(button)

	var wardrobe := HBoxContainer.new()
	wardrobe.add_theme_constant_override("separation", 12)
	column.add_child(wardrobe)
	_add_style_picker(wardrobe, "Hair", ["Bald"] + Booth.Head.HAIR_NAMES, _set_hair)
	_add_style_picker(wardrobe, "Outfit", ["None"] + Booth.Head.OUTFIT_NAMES, _set_outfit)


func _add_style_picker(row: HBoxContainer, caption: String, choices: Array, action: Callable) -> void:
	row.add_child(_label(caption, 20, INK))
	var picker := OptionButton.new()
	picker.name = caption
	picker.tooltip_text = caption
	picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for choice: String in choices:
		picker.add_item(choice)
	picker.item_selected.connect(action)
	row.add_child(picker)


func _build_controls(column: VBoxContainer) -> void:
	column.add_child(_label("Character seed", 28, INK))
	var seed_row := HBoxContainer.new()
	seed_row.add_theme_constant_override("separation", 10)
	column.add_child(seed_row)
	_seed = LineEdit.new()
	_seed.placeholder_text = "Enter a seed"
	_seed.max_length = 128
	_seed.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_seed.text_submitted.connect(_apply_seed)
	seed_row.add_child(_seed)
	seed_row.add_child(_button("Apply seed", func(): _apply_seed(_seed.text)))
	seed_row.add_child(_button("Roll face", func(): _apply_seed(Crypto.new().generate_random_bytes(5).hex_encode())))

	var skin := GridContainer.new()
	skin.columns = 4
	skin.add_theme_constant_override("h_separation", 26)
	column.add_child(skin)
	for gene in range(DNA.Gene.AGE, DNA.Gene.FACE_LENGTH):
		_add_slider(skin, gene)
	_add_slider(skin, DNA.Gene.EYE_COLOR)
	column.add_child(HSeparator.new())
	column.add_child(_label("Face shape", 28, INK))
	var face := GridContainer.new()
	face.columns = 2
	face.add_theme_constant_override("h_separation", 30)
	face.add_theme_constant_override("v_separation", 10)
	column.add_child(face)
	for gene in range(DNA.Gene.FACE_LENGTH, DNA.Gene.EYE_COLOR):
		_add_slider(face, gene)

	column.add_child(HSeparator.new())
	column.add_child(_label("Sample faces", 28, INK))
	var samples := GridContainer.new()
	samples.columns = 4
	samples.add_theme_constant_override("h_separation", 8)
	samples.add_theme_constant_override("v_separation", 8)
	column.add_child(samples)
	var group := ButtonGroup.new()
	group.allow_unpress = true
	for seed_text in SAMPLE_SEEDS:
		var age := DNA.from_seed(seed_text)[DNA.Gene.AGE]
		var sample := _button("Age %d" % age, _apply_seed.bind(seed_text))
		sample.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		sample.toggle_mode = true
		sample.button_group = group
		samples.add_child(sample)
		_samples.append(sample)

	var export_row := HBoxContainer.new()
	export_row.add_theme_constant_override("separation", 12)
	column.add_child(export_row)
	_save = _button("Save PNG", _open_save_dialog)
	_save.disabled = true
	export_row.add_child(_save)
	var finish := Button.new()
	finish.text = "Vintage finish"
	finish.toggle_mode = true
	finish.button_pressed = true
	finish.tooltip_text = "Apply gouache brushwork and illustration-board grain to the portrait."
	finish.toggled.connect(_set_finish)
	export_row.add_child(finish)
	_status = _label("", 18, MUTED)
	_status.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_status.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	export_row.add_child(_status)
	_save_dialog = FileDialog.new()
	_save_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
	_save_dialog.access = FileDialog.ACCESS_FILESYSTEM
	_save_dialog.use_native_dialog = true
	_save_dialog.add_filter("*.png", "PNG portrait")
	_save_dialog.file_selected.connect(_save_png)
	add_child(_save_dialog)


func _add_slider(parent: GridContainer, gene: int) -> void:
	var control := VBoxContainer.new()
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	control.add_theme_constant_override("separation", 3)
	parent.add_child(control)
	var title := HBoxContainer.new()
	control.add_child(title)
	var caption := _label(DNA.LABELS[gene], 19, INK)
	caption.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title.add_child(caption)
	var readout := _label("", 18, ACCENT)
	title.add_child(readout)
	_readouts[gene] = readout

	var slider := HSlider.new()
	slider.custom_minimum_size.y = 27
	slider.min_value = DNA.MIN_AGE if gene == DNA.Gene.AGE else 0
	slider.max_value = DNA.MAX_AGE if gene == DNA.Gene.AGE else 100
	if gene == DNA.Gene.EYE_COLOR:
		slider.max_value = DNA.EYE_COLOR_NAMES.size() - 1
	slider.step = 1
	slider.tooltip_text = DNA.LABELS[gene]
	slider.value_changed.connect(_adjust_gene.bind(gene))
	control.add_child(slider)
	_sliders[gene] = slider


func _apply_seed(text: String) -> void:
	var seed_text := text.strip_edges()
	if seed_text.is_empty():
		_status.text = "Enter a seed or roll a face."
		return
	_active_seed = seed_text
	_seed.text = seed_text
	_seed_genes = DNA.from_seed(seed_text)
	_genes = _seed_genes.duplicate()
	for i in _sliders.size():
		_sliders[i].set_value_no_signal(_genes[i])
		_update_readout(i)
	_refresh_portrait()


func _adjust_gene(value: float, gene: int) -> void:
	_genes[gene] = int(value)
	_update_readout(gene)
	_refresh_portrait()


func _update_readout(gene: int) -> void:
	var value := _genes[gene]
	var readout := str(value)
	if gene == DNA.Gene.UNDERTONE:
		readout = "Rosy" if value < 33 else ("Olive" if value < 67 else "Golden")
		readout += "  %d" % value
	elif gene == DNA.Gene.EYE_COLOR:
		readout = DNA.EYE_COLOR_NAMES[value]
	_readouts[gene].text = readout


func _refresh_portrait() -> void:
	var custom := _genes != _seed_genes
	_caption.text = "AGE %d  /  %s" % [_genes[DNA.Gene.AGE], "CUSTOM FACE" if custom else _active_seed]
	for i in _samples.size():
		_samples[i].set_pressed_no_signal(not custom and _active_seed == SAMPLE_SEEDS[i])
	_status.text = "Apply seed to restore the original face." if custom else ""
	_booth.request_portrait(_genes, _angle, _active_seed, _hair, _outfit)


func _set_angle(angle: int) -> void:
	_angle = angle
	_refresh_portrait()


func _set_hair(index: int) -> void:
	_hair = index
	_refresh_portrait()


func _set_outfit(index: int) -> void:
	_outfit = index
	_refresh_portrait()


func _show_portrait(texture: ImageTexture) -> void:
	_paint.texture = texture
	_set_finish(_paint.material != null)
	_save.disabled = false


func _set_finish(enabled: bool) -> void:
	_paint.material = _finish if enabled else null
	if enabled:
		_canvas.render_target_update_mode = SubViewport.UPDATE_ONCE
		_preview.texture = _canvas.get_texture()
	else:
		_preview.texture = _paint.texture


func _open_save_dialog() -> void:
	_save_dialog.current_file = "portrait.png"
	_save_dialog.popup_centered_ratio(0.65)


func _save_png(path: String) -> void:
	var error := _preview.texture.get_image().save_png(path)
	_status.text = "Saved %s" % path.get_file() if error == OK else "Could not save the PNG."


func _label(text: String, font_size: int, color: Color) -> Label:
	var label := Label.new()
	label.text = text
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", color)
	return label


func _button(text: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = text
	button.pressed.connect(action)
	return button


func _studio_theme() -> Theme:
	var studio := Theme.new()
	studio.default_font_size = 20
	studio.set_color("font_color", "Label", INK)
	studio.set_color("font_color", "LineEdit", INK)
	studio.set_color("font_placeholder_color", "LineEdit", MUTED)
	studio.set_color("caret_color", "LineEdit", INK)
	studio.set_color("selection_color", "LineEdit", Color("#cfb98d"))
	studio.set_stylebox("normal", "LineEdit", _box(Color("#faf0dd"), Color("#b5a589"), 13, 8))
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var selected := state in ["pressed", "hover_pressed"]
		var fill := INK if selected else (Color("#dfcba7") if state == "hover" else Color("#e9dbc0"))
		var style := _box(fill, Color("#b5a589"), 13, 8)
		studio.set_stylebox(state, "Button", style)
		studio.set_stylebox(state, "OptionButton", style)
		var font_state := "font_color" if state == "normal" else "font_%s_color" % state
		var color := PAPER if selected else (MUTED if state == "disabled" else INK)
		studio.set_color(font_state, "Button", color)
		studio.set_color(font_state, "OptionButton", color)
	for control in ["Button", "OptionButton", "LineEdit", "HSlider"]:
		var focus := _box(Color.TRANSPARENT, ACCENT, 0, 0)
		focus.set_border_width_all(2)
		studio.set_stylebox("focus", control, focus)
	studio.set_stylebox("separator", "HSeparator", _box(Color("#b9aa90"), Color.TRANSPARENT, 0, 1))
	studio.set_stylebox("slider", "HSlider", _box(Color("#cebc9e"), Color.TRANSPARENT, 0, 2))
	studio.set_stylebox("grabber_area", "HSlider", _box(ACCENT, Color.TRANSPARENT, 0, 2))
	studio.set_stylebox("grabber_area_highlight", "HSlider", _box(ACCENT, Color.TRANSPARENT, 0, 2))
	var dot := GradientTexture2D.new()
	dot.width = 12
	dot.height = 19
	dot.gradient = Gradient.new()
	dot.gradient.set_color(0, INK)
	dot.gradient.set_color(1, INK)
	studio.set_icon("grabber", "HSlider", dot)
	studio.set_icon("grabber_highlight", "HSlider", dot)
	return studio


func _box(fill: Color, border: Color, h_padding: float, v_padding: float) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = fill
	box.border_color = border
	if border.a > 0:
		box.set_border_width_all(1)
	box.content_margin_left = h_padding
	box.content_margin_right = h_padding
	box.content_margin_top = v_padding
	box.content_margin_bottom = v_padding
	return box
