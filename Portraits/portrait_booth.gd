extends SubViewport
## Returns a cropped 2D texture. Multiple edits in one frame produce one capture.

signal portrait_ready(texture: ImageTexture)

const Head = preload("res://Portraits/portrait_head.gd")
const CACHE_LIMIT := 24
const FOCUS := Vector3(0, 1.587, -0.025)
const CAMERA_DISTANCE := 1.32
const DEFAULT_ANGLE := -360 # Seeded candid pose. Other values are camera angles in degrees.

var _head := Head.new()
var _key: DirectionalLight3D
var _camera := Camera3D.new()
var _requested_genes := PackedInt32Array()
var _requested_seed := ""
var _requested_angle := DEFAULT_ANGLE
var _requested_hair := 0
var _requested_outfit := 0
var _requested_key := ""
var _features := SubViewport.new()
var _feature_camera := Camera3D.new()
var feature_map: ImageTexture

class Capture:
	var color: ImageTexture
	var features: ImageTexture

var _cache: Dictionary[String, Capture] = {}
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
	world.environment.ambient_light_color = Color("#ffcfaa")
	world.environment.ambient_light_energy = 0.065
	world.environment.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	world.environment.tonemap_exposure = 1.0
	add_child(world)
	_key = _add_light(Vector3(-0.52, 0.63, 0.66), Color("#fffbf7"), 1.48)
	_key.shadow_enabled = true
	_key.shadow_blur = 1.65
	_key.directional_shadow_max_distance = 2.5
	_key.shadow_bias = 0.002
	_key.shadow_normal_bias = 0.005
	_key.shadow_opacity = 0.76
	if RenderingServer.get_current_rendering_method() == "gl_compatibility":
		# OpenGL draws the shadowed light in a separate sRGB pass and scales
		# normal bias by shadow-map texel size.
		_key.light_energy = 0.83
		_key.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
		_key.shadow_bias = 0.09
		_key.shadow_normal_bias = 1.50
	_add_light(Vector3(0.74, -0.16, 0.66), Color("#ffdfc5"), _key.light_energy * 0.16).light_specular = 0.0

	_camera.projection = Camera3D.PROJECTION_PERSPECTIVE
	_camera.fov = 20.0
	_camera.near = 0.05
	_camera.far = 3.0
	add_child(_camera)
	_camera.cull_mask = 1
	_camera.make_current()

	_features.size = size
	_features.transparent_bg = true
	_features.render_target_update_mode = SubViewport.UPDATE_DISABLED
	add_child(_features)
	_feature_camera.cull_mask = Head.FEATURE_LAYER
	_feature_camera.near = _camera.near
	_feature_camera.far = _camera.far
	_features.add_child(_feature_camera)
	_feature_camera.make_current()


func request_portrait(genes: PackedInt32Array, angle: int, seed_text := "", hair := -1, outfit := -1) -> void:
	# Negative slots follow the character, zero deliberately leaves a slot empty.
	if hair < 0:
		hair = 1 + (seed_text + "/hair").sha256_buffer()[0] % Head.HAIR_SCENES.size()
	if outfit < 0:
		outfit = 1 + (seed_text + "/outfit").sha256_buffer()[0] % Head.OUTFIT_SCENES.size()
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
	if DisplayServer.get_name() == "headless":
		return
	var capture: Capture = _cache.get(key)
	if capture == null:
		_head.apply_dna(_requested_genes, _requested_seed)
		_head.set_wardrobe(_requested_hair, _requested_outfit)
		var focus := FOCUS
		if _requested_outfit > 0:
			focus.y -= 0.016
			_camera.fov = 20.3
		elif _requested_hair > 0:
			focus.y += 0.006
			_camera.fov = 18.0
		else:
			_camera.fov = 16.4
		# Roll around the base of the neck. Keep the inspection views straight.
		var pose := (_requested_seed + "/sitting").sha256_buffer()
		var candid := _requested_angle == DEFAULT_ANGLE
		var roll := (pose[0] / 255.0 - 0.5) * 12.0 if candid else 0.0
		var tilt := (pose[1] / 255.0 - 0.5) * 9.0 if candid else 0.0
		var pivot := Vector3(0.0, 1.50, 0.0)
		_head.rotation_degrees = Vector3(tilt, 0, roll)
		_head.scale = Vector3(lerpf(0.97, 1.18, pose[2] / 255.0), 1, 1)
		_head.position = pivot - _head.basis * pivot
		var radians := deg_to_rad(_requested_angle)
		if candid:
			radians = deg_to_rad(lerpf(-15.0, 15.0, pose[3] / 255.0))
		_camera.position = focus + Vector3(sin(radians), -0.038, cos(radians)) * CAMERA_DISTANCE
		_camera.look_at(focus)
		# Keep the key upper left for each sitting, including the turned view.
		_key.position = Vector3(-0.52, 0.63, 0.66).rotated(Vector3.UP, radians)
		_key.look_at(Vector3.ZERO)
		_head.set_key_light(_key.global_basis.z)
		_head.set_gaze_target(_head.to_local(_camera.global_position))
		_feature_camera.transform = _camera.transform
		_feature_camera.fov = _camera.fov
		_features.render_target_update_mode = SubViewport.UPDATE_ONCE
		render_target_update_mode = SubViewport.UPDATE_ONCE
		await RenderingServer.frame_post_draw
		var image := get_texture().get_image()
		if image == null or image.is_empty():
			push_error("The portrait viewport returned an empty frame.")
			return
		capture = Capture.new()
		capture.color = ImageTexture.create_from_image(image)
		capture.features = ImageTexture.create_from_image(_features.get_texture().get_image())
		_cache[key] = capture

	_recent.erase(key)
	_recent.append(key)
	if _recent.size() > CACHE_LIMIT:
		_cache.erase(_recent.pop_front())
	if key == _requested_key:
		feature_map = capture.features
		portrait_ready.emit(capture.color)


func _add_light(direction: Vector3, color: Color, energy: float) -> DirectionalLight3D:
	var light := DirectionalLight3D.new()
	light.light_color = color
	light.light_energy = energy
	add_child(light)
	light.position = direction
	light.look_at(Vector3.ZERO)
	return light
