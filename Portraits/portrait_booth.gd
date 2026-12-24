extends SubViewport
## Poses a sitter and photographs them on a transparent ground. The texture is live.
## Multiple edits in one frame produce one picture.

## The sitter is posed and this viewport draws in the frame now being prepared.
signal posed

const Head = preload("res://Portraits/portrait_head.gd")
const DNA = preload("res://Portraits/portrait_dna.gd")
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
var _waiting := false


func _ready() -> void:
	# Two samples per side keep the cut edges smooth. The finish averages them.
	size = PORTRAIT_SIZE * 2
	transparent_bg = true
	own_world_3d = true
	msaa_3d = Viewport.MSAA_2X
	render_target_update_mode = SubViewport.UPDATE_DISABLED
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
		hair = DNA.hair_style(genes, seed_text)
	if outfit < 0:
		outfit = DNA.outfit(genes, seed_text)
	_requested_genes = genes.duplicate()
	_requested_seed = seed_text
	_requested_angle = angle
	_requested_hair = hair
	_requested_outfit = outfit
	if not _waiting:
		_waiting = true
		_pose.call_deferred()


func _pose() -> void:
	_waiting = false
	if DisplayServer.get_name() == "headless":
		return
	_head.apply_dna(_requested_genes, _requested_seed)
	_head.set_wardrobe(_requested_hair, _requested_outfit)
	if _requested_angle == DEFAULT_ANGLE:
		_head.pose(DNA.bell(_requested_seed, "turn", Head.MAX_TURN),
			lerpf(-2.0, 2.0, DNA.roll(_requested_seed, "tilt")),
			lerpf(-2.5, 2.5, DNA.roll(_requested_seed, "roll")))
	else:
		_head.pose(-_requested_angle, 0.0, 0.0)
	render_target_update_mode = SubViewport.UPDATE_ONCE
	posed.emit()
