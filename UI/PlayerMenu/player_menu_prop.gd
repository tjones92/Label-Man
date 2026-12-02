@tool
extends Node3D

enum Prop { MIRROR, NOTEBOOK }

const GLASS = preload("res://UI/PlayerMenu/mirror_glass.gdshader")
const LEATHER = preload("res://UI/PlayerMenu/notebook_leather.gdshader")
const CORNER_STEPS := 12
const COVER_SIZE := Vector2(8.65, 5.61)

@export var prop: Prop = Prop.MIRROR
@export var portrait: Texture2D


func _ready() -> void:
	if prop == Prop.MIRROR:
		_build_mirror()
	else:
		_build_notebook()


func _build_mirror() -> void:
	var frame := _outline(Vector2(3.12, 5.68), 1.16, 0.23)
	var rounded_edge := _outline(Vector2(3.04, 5.60), 1.12, 0.20)
	var reveal := _outline(Vector2(2.86, 5.42), 1.03, 0.16)
	var glass_size := Vector2(2.73, 5.29)
	var glass := _outline(glass_size, 0.97, 0.12)
	_solid("Dark frame", frame, -0.18, 0.10, _finish(Color("322219"), 0.72))
	_trim("Outer bevel", frame, rounded_edge, 0.10, 0.18, _finish(Color("69482c"), 0.58))
	_trim("Patinated moulding", rounded_edge, reveal, 0.18, 0.24, _finish(Color("735337"), 0.62, 0.24))
	_trim("Brass lip", reveal, glass, 0.24, 0.16, _finish(Color("906639"), 0.53, 0.28))
	var material := _shader(GLASS)
	if portrait != null:
		var glass_aspect := (glass_size.x * scale.x) / (glass_size.y * scale.y)
		var portrait_aspect := float(portrait.get_width()) / portrait.get_height()
		material.set_shader_parameter("portrait", portrait)
		material.set_shader_parameter("portrait_x_scale", glass_aspect / portrait_aspect)
		material.set_shader_parameter("show_portrait", true)
	_solid("Cracked glass", glass, 0.11, 0.165, material)


func _build_notebook() -> void:
	var cover := _outline(COVER_SIZE, 0.25, 0.25)
	var face := _outline(COVER_SIZE - Vector2(0.10, 0.10), 0.22, 0.22)
	var spine_x := 0.24 - COVER_SIZE.x / 2.0
	var leather := _shader(LEATHER)
	leather.set_shader_parameter("cover_size", COVER_SIZE)
	leather.set_shader_parameter("spine_x", spine_x)
	_solid("Leather board", cover, -0.18, 0.15, leather)
	_trim("Rolled leather edge", cover, face, 0.15, 0.22, leather)
	_solid("Leather face", face, 0.15, 0.22, leather)
	var spine := _outline(Vector2(0.23, 5.37), 0.105, 0.105, Vector2(spine_x, 0))
	_solid("Raised spine", spine, 0.22, 0.255, _finish(Color("4a2919"), 0.69))
	var rule := _outline(COVER_SIZE - Vector2(0.75, 0.61), 0.19, 0.19, Vector2(0.16, 0))
	var inner_rule := _outline(COVER_SIZE - Vector2(0.78, 0.64), 0.175, 0.175, Vector2(0.16, 0))
	_trim("Blind tooled rule", rule, inner_rule, 0.223, 0.223, _finish(Color("4e2b18"), 0.76))
	_stitch(_outline(COVER_SIZE - Vector2(0.61, 0.45), 0.21, 0.21, Vector2(0.16, 0)))


# The contours run counterclockwise in the camera-facing XY plane.
func _outline(size: Vector2, top: float, bottom: float, offset := Vector2.ZERO) -> PackedVector2Array:
	var points := PackedVector2Array()
	var centers := [Vector2(1, 1), Vector2(-1, 1), Vector2(-1, -1), Vector2(1, -1)]
	for corner in range(4):
		var radius := top if corner < 2 else bottom
		var center: Vector2 = centers[corner] * (size / 2.0 - Vector2.ONE * radius) + offset
		for step in range(CORNER_STEPS + 1):
			var angle := PI / 2.0 * (corner + float(step) / CORNER_STEPS)
			points.append(center + Vector2.from_angle(angle) * radius)
	return points


func _solid(label: String, outline: PackedVector2Array, back: float, front: float, material: Material) -> void:
	var bounds := _bounds(outline)
	var surface := SurfaceTool.new()
	surface.begin(Mesh.PRIMITIVE_TRIANGLES)
	for index in range(outline.size()):
		var first := outline[index]
		var second := outline[(index + 1) % outline.size()]
		var a := Vector3(first.x, first.y, front)
		var b := Vector3(second.x, second.y, front)
		var c := Vector3(first.x, first.y, back)
		var d := Vector3(second.x, second.y, back)
		_triangle(surface, Vector3(bounds.get_center().x, bounds.get_center().y, front), b, a, bounds)
		_triangle(surface, Vector3(bounds.get_center().x, bounds.get_center().y, back), c, d, bounds)
		_triangle(surface, a, d, c, bounds)
		_triangle(surface, a, b, d, bounds)
	_add_mesh(label, surface, material)


func _trim(label: String, outer: PackedVector2Array, inner: PackedVector2Array, low: float, high: float, material: Material) -> void:
	var bounds := _bounds(outer)
	var surface := SurfaceTool.new()
	surface.begin(Mesh.PRIMITIVE_TRIANGLES)
	for index in range(outer.size()):
		var next := (index + 1) % outer.size()
		var a := Vector3(outer[index].x, outer[index].y, low)
		var b := Vector3(outer[next].x, outer[next].y, low)
		var c := Vector3(inner[index].x, inner[index].y, high)
		var d := Vector3(inner[next].x, inner[next].y, high)
		_triangle(surface, a, d, b, bounds)
		_triangle(surface, a, c, d, bounds)
	_add_mesh(label, surface, material)


func _triangle(surface: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, bounds: Rect2) -> void:
	var normal := (c - a).cross(b - a).normalized()
	for vertex: Vector3 in [a, b, c]:
		surface.set_normal(normal)
		var uv := (Vector2(vertex.x, vertex.y) - bounds.position) / bounds.size
		surface.set_uv(Vector2(uv.x, 1.0 - uv.y))
		surface.add_vertex(vertex)


func _bounds(outline: PackedVector2Array) -> Rect2:
	var bounds := Rect2(outline[0], Vector2.ZERO)
	for point in outline:
		bounds = bounds.expand(point)
	return bounds


func _add_mesh(label: String, surface: SurfaceTool, material: Material) -> void:
	var instance := MeshInstance3D.new()
	instance.name = label
	instance.mesh = surface.commit()
	instance.material_override = material
	add_child(instance)


func _stitch(outline: PackedVector2Array) -> void:
	var path := Curve2D.new()
	for point in outline:
		path.add_point(point)
	path.add_point(outline[0])
	var length := path.get_baked_length()
	var thread := CapsuleMesh.new()
	thread.radius = 0.009
	thread.height = 0.057
	thread.radial_segments = 6
	thread.rings = 2
	thread.material = _finish(Color("a16b43"), 0.86)
	var stitches := MultiMesh.new()
	stitches.transform_format = MultiMesh.TRANSFORM_3D
	stitches.mesh = thread
	stitches.instance_count = roundi(length / 0.106)
	for index in range(stitches.instance_count):
		var distance := length * (index + 0.5) / stitches.instance_count
		var center := path.sample_baked(distance)
		var direction := path.sample_baked(distance + 0.013) - path.sample_baked(distance - 0.013)
		var rotation := Basis(Vector3.BACK, direction.angle() - PI / 2.0 + 0.17)
		stitches.set_instance_transform(index, Transform3D(rotation, Vector3(center.x, center.y, 0.225)))
	var instance := MultiMeshInstance3D.new()
	instance.name = "Saddle stitching"
	instance.multimesh = stitches
	add_child(instance)


func _finish(color: Color, roughness: float, metallic := 0.0) -> StandardMaterial3D:
	var material := StandardMaterial3D.new()
	material.albedo_color = color
	material.roughness = roughness
	material.metallic = metallic
	return material


func _shader(source: Shader) -> ShaderMaterial:
	var material := ShaderMaterial.new()
	material.shader = source
	return material
