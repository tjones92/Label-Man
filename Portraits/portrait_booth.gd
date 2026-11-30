extends SubViewport
## Returns a cropped 2D texture. Multiple edits in one frame produce one capture.

signal portrait_ready(texture: ImageTexture)

const Head = preload("res://Portraits/portrait_head.gd")
const CACHE_LIMIT := 24
const FOCUS := Vector3(0, 1.587, -0.025)
const CAMERA_DISTANCE := 1.10
const DEFAULT_ANGLE := 12

var _head := Head.new()
var _camera := Camera3D.new()
var _requested_genes := PackedInt32Array()
var _requested_seed := ""
var _requested_angle := DEFAULT_ANGLE
var _requested_hair := 0
var _requested_outfit := 0
var _requested_key := ""
var _displayed_key := ""
var _cache: Dictionary[String, ImageTexture] = {}
var _recent: Array[String] = []


func _ready() -> void:
	size = Vector2i(560, 640)
	transparent_bg = true
	own_world_3d = true
	msaa_3d = Viewport.MSAA_4X
	render_target_update_mode = SubViewport.UPDATE_DISABLED
	set_process(false)
	add_child(_head)

	var world := WorldEnvironment.new()
	world.environment = Environment.new()
	world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	world.environment.ambient_light_color = Color("#e4e4eb")
	world.environment.ambient_light_energy = 0.14
	world.environment.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	world.environment.tonemap_exposure = 1.0
	add_child(world)
	var key := _add_light(Vector3(-0.65, 0.40, 0.64), Color("#fffaf8"), 1.12)
	key.shadow_enabled = true
	key.shadow_blur = 3.0
	key.directional_shadow_max_distance = 2.5
	key.shadow_bias = 0.002
	key.shadow_normal_bias = 0.005
	key.shadow_opacity = 0.40
	if RenderingServer.get_current_rendering_method() == "gl_compatibility":
		# OpenGL draws the shadowed light in a separate sRGB pass and scales
		# normal bias by shadow-map texel size.
		key.light_energy = 0.67
		key.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
		key.shadow_bias = 0.09
		key.shadow_normal_bias = 1.50
	_add_light(Vector3(0.65, 0.12, 0.8), Color("#dce6ff"), key.light_energy / 2.8).light_specular = 0.2
	_add_light(Vector3(0.55, 0.34, -0.82), Color("#ffe1c4"), 0.38).light_specular = 0.25
	_head.set_key_light(key.global_basis.z)

	_camera.projection = Camera3D.PROJECTION_PERSPECTIVE
	_camera.fov = 20.0
	_camera.near = 0.05
	_camera.far = 3.0
	add_child(_camera)
	_camera.make_current()


func request_portrait(genes: PackedInt32Array, angle: int, seed_text := "", hair := 0, outfit := 0) -> void:
	_requested_genes = genes.duplicate()
	_requested_seed = seed_text
	_requested_angle = angle
	_requested_hair = hair
	_requested_outfit = outfit
	_requested_key = "%d:%d:%d:%s:%s" % [angle, hair, outfit, seed_text.sha256_text(), str(genes)]
	set_process(true)


func _process(_delta: float) -> void:
	set_process(false)
	var key := _requested_key
	if key == _displayed_key or DisplayServer.get_name() == "headless":
		return
	var texture: ImageTexture = _cache.get(key)
	if texture == null:
		_head.apply_dna(_requested_genes, _requested_seed)
		_head.set_wardrobe(_requested_hair, _requested_outfit)
		var focus := FOCUS
		if _requested_outfit > 0:
			focus.y -= 0.033
			_camera.fov = 25.0
		elif _requested_hair > 0:
			focus.y += 0.006
			_camera.fov = 22.0
		else:
			_camera.fov = 20.0
		var radians := deg_to_rad(_requested_angle)
		_camera.position = focus + Vector3(sin(radians), 0.017, cos(radians)) * CAMERA_DISTANCE
		_camera.look_at(focus)
		_head.set_gaze_target(_head.to_local(_camera.global_position))
		render_target_update_mode = SubViewport.UPDATE_ONCE
		await RenderingServer.frame_post_draw
		var image := get_texture().get_image()
		if image == null or image.is_empty():
			push_error("The portrait viewport returned an empty frame.")
			return
		texture = ImageTexture.create_from_image(image)
		_cache[key] = texture

	_recent.erase(key)
	_recent.append(key)
	if _recent.size() > CACHE_LIMIT:
		_cache.erase(_recent.pop_front())
	if key == _requested_key:
		_displayed_key = key
		portrait_ready.emit(texture)


func _add_light(direction: Vector3, color: Color, energy: float) -> DirectionalLight3D:
	var light := DirectionalLight3D.new()
	light.light_color = color
	light.light_energy = energy
	add_child(light)
	light.position = direction
	light.look_at(Vector3.ZERO)
	return light
