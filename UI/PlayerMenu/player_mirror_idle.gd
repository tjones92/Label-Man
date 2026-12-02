@tool
extends Node3D

@onready var rig := find_children("*", "Skeleton3D", true, false)[0] as Skeleton3D
@onready var torso := rig.find_bone("Torso")
@onready var upper_left := rig.find_bone("UpperArmL")
@onready var lower_left := rig.find_bone("ForearmL")
@onready var upper_right := rig.find_bone("UpperArmR")
@onready var lower_right := rig.find_bone("ForearmR")

var time := 0.0


func _ready() -> void:
	_pose()
	set_process(not Engine.is_editor_hint())


func _process(delta: float) -> void:
	time += delta
	_pose()


func _pose() -> void:
	var breath := sin(time * TAU / 4.5)
	var sway := sin(time * TAU / 8.0)
	# The feet stay planted while the torso and sleeves follow the idle.
	_turn(torso, Vector3(0.65 * breath, 1.8 + 1.2 * sway, -1.7 + 0.9 * sway))
	_turn(upper_left, Vector3(0, -6, -74 + 0.85 * breath))
	_turn(lower_left, Vector3(0, -8, -5))
	_turn(upper_right, Vector3(0, 4, 76 + 0.7 * breath))
	_turn(lower_right, Vector3(0, 9, 6))


func _turn(bone: int, angles: Vector3) -> void:
	rig.set_bone_pose_rotation(bone, Quaternion.from_euler(angles * (PI / 180.0)))
