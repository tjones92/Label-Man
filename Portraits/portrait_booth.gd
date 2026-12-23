extends SubViewport
## Returns a cropped 2D texture. Multiple edits in one frame produce one capture.

signal portrait_ready(texture: ImageTexture)

const Head = preload("res://Portraits/portrait_head.gd")
const DNA = preload("res://Portraits/portrait_dna.gd")
const CACHE_LIMIT := 24
const PORTRAIT_SIZE := Vector2i(560, 640)
# A long lens keeps the painted proportions.
const FOCUS := Vector3(0, 1.584, 0.08)
const CAMERA_DISTANCE := 4.0
const VIEW_HEIGHT := 0.440
const DEFAULT_ANGLE := -360 # Seeded candid pose. Other values are angles in degrees.

var _head := Head.new()
var _camera := Camera3D.new()
var _requested_genes := PackedInt32Array()
var _requested_seed := ""
var _requested_angle := DEFAULT_ANGLE
var _requested_hair := 0
var _requested_outfit := 0
var _requested_key := ""
var _cache: Dictionary[String, ImageTexture] = {}
var _recent: Array[String] = []


func _ready() -> void:
	# Two samples per side keep the cut edges smooth. The finish averages them.
	size = PORTRAIT_SIZE * 2
	transparent_bg = true
	own_world_3d = true
	msaa_3d = Viewport.MSAA_2X
	render_target_update_mode = SubViewport.UPDATE_DISABLED
	set_process(false)
	add_child(_head)
	_camera.fov = rad_to_deg(2.0 * atan(VIEW_HEIGHT * 0.5 / CAMERA_DISTANCE))
	_camera.near = 1.0
	_camera.far = 6.0
	add_child(_camera)
	_camera.position = FOCUS + Vector3(0, 0, CAMERA_DISTANCE)
	_camera.make_current()


func request_portrait(genes: PackedInt32Array, angle: int, seed_text := "", hair := -1, outfit := -1) -> void:
	# Negative slots follow the character, zero deliberately leaves a slot empty.
	if hair < 0:
		hair = 1 + int(DNA.roll(seed_text, "hair") * Head.HAIRS.size()) % Head.HAIRS.size()
	if outfit < 0:
		outfit = 1 + int(DNA.roll(seed_text, "outfit") * Head.BUSTS.size()) % Head.BUSTS.size()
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
	var capture: ImageTexture = _cache.get(key)
	if capture == null:
		_head.apply_dna(_requested_genes, _requested_seed)
		_head.set_wardrobe(_requested_hair, _requested_outfit)
		if _requested_angle == DEFAULT_ANGLE:
			_head.pose(lerpf(-7.0, 7.0, DNA.roll(_requested_seed, "turn")),
				lerpf(-3.0, 3.0, DNA.roll(_requested_seed, "tilt")),
				lerpf(-5.0, 5.0, DNA.roll(_requested_seed, "roll")))
		else:
			_head.pose(-_requested_angle, 0.0, 0.0)
		render_target_update_mode = SubViewport.UPDATE_ONCE
		await RenderingServer.frame_post_draw
		var image := get_texture().get_image()
		if image == null or image.is_empty():
			push_error("The portrait viewport returned an empty frame.")
			return
		capture = ImageTexture.create_from_image(image)
		_cache[key] = capture

	_recent.erase(key)
	_recent.append(key)
	if _recent.size() > CACHE_LIMIT:
		_cache.erase(_recent.pop_front())
	if key == _requested_key:
		portrait_ready.emit(capture)
