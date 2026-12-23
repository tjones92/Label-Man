extends Node3D
## A painted sitter. Gouache plates are registered to a neutral head, then mixed
## and reshaped in the vertex shader. Paint/ is baked by Tools/bake_paint.py.

const DNA = preload("res://Portraits/portrait_dna.gd")
const MODEL = preload("res://Art/Characters/defaultmale.glb")
const SKIN_SHADER = preload("res://Portraits/portrait_skin.gdshader")
const HAIR_SHADER = preload("res://Portraits/portrait_hair.gdshader")
const BUST_SHADER = preload("res://Portraits/portrait_bust.gdshader")
const SHAPES = preload("res://Portraits/Paint/shapes.png")
const SKIN_RAMPS = preload("res://Portraits/Paint/skin_ramps.png")
const HAIR_RAMPS = preload("res://Portraits/Paint/hair_ramps.png")
const FACES := [
	preload("res://Portraits/Paint/face_0.png"), preload("res://Portraits/Paint/face_1.png"),
	preload("res://Portraits/Paint/face_2.png"), preload("res://Portraits/Paint/face_3.png"),
	preload("res://Portraits/Paint/face_4.png"), preload("res://Portraits/Paint/face_5.png"),
]
const HAIR_NAMES := ["Pompadour", "Quiff", "Curly Pompadour", "Swept Part", "Brushed Fringe", "Curls",
	"Side Part", "Waves", "Brushback", "Close Curls", "Marcel Wave", "Flat-top", "Windswept", "Slick Back"]
const HAIRS := [
	preload("res://Portraits/Paint/hair_00.png"), preload("res://Portraits/Paint/hair_01.png"),
	preload("res://Portraits/Paint/hair_02.png"), preload("res://Portraits/Paint/hair_03.png"),
	preload("res://Portraits/Paint/hair_04.png"), preload("res://Portraits/Paint/hair_05.png"),
	preload("res://Portraits/Paint/hair_06.png"), preload("res://Portraits/Paint/hair_07.png"),
	preload("res://Portraits/Paint/hair_08.png"), preload("res://Portraits/Paint/hair_09.png"),
	preload("res://Portraits/Paint/hair_10.png"), preload("res://Portraits/Paint/hair_11.png"),
	preload("res://Portraits/Paint/hair_12.png"), preload("res://Portraits/Paint/hair_13.png"),
]
const OUTFIT_NAMES := ["Stage Collar", "Contrast Collar", "Open Collar", "Crew Neck", "Sport Jacket", "Knit Polo"]
const BUSTS := [
	[preload("res://Portraits/Paint/bust_0.png"), preload("res://Portraits/Paint/bust_0_mask.png")],
	[preload("res://Portraits/Paint/bust_1.png"), preload("res://Portraits/Paint/bust_1_mask.png")],
	[preload("res://Portraits/Paint/bust_2.png"), preload("res://Portraits/Paint/bust_2_mask.png")],
	[preload("res://Portraits/Paint/bust_3.png"), preload("res://Portraits/Paint/bust_3_mask.png")],
	[preload("res://Portraits/Paint/bust_4.png"), preload("res://Portraits/Paint/bust_4_mask.png")],
	[preload("res://Portraits/Paint/bust_5.png"), preload("res://Portraits/Paint/bust_5_mask.png")],
]
# Oxblood, tobacco, petrol, mustard, dusty blue, coral, olive, plum.
const DYES := [Color("#7c3b36"), Color("#7c4a2c"), Color("#40555a"), Color("#c07c24"),
	Color("#6f858a"), Color("#b9583d"), Color("#696740"), Color("#5f3f4c")]

# Godot reports zero for the mesh-level defaults of this GLB.
const AUTHORED_WEIGHTS := {
	"$md-$as-$ma-$yn": 0.3267660140991211,
	"$md-$ca-$ma-$yn": 0.3267660140991211,
	"$md-$af-$ma-$yn": 0.3267660140991211,
	"$md-universal-$ma-$yn-$av$mu-$av$wg": 0.9901999831199646,
}
const EYE_LINE := 1.6205
# Windows match the baker: left, top, width and height in millimeters.
const HAIR_WINDOW := Rect2(-120, 160, 240, 220)
const BUST_WINDOW := Rect2(-190, -30, 380, 232)
# The plates are frontal, so there is no paint for the side of the head.
const MAX_TURN := 9.0
const NECK_PIVOT := Vector3(0.0, 1.50, 0.02)

var _skin := ShaderMaterial.new()
var _backing: ShaderMaterial
var _hair := ShaderMaterial.new()
var _bust := ShaderMaterial.new()
var _head := Node3D.new()
var _hair_shell: MeshInstance3D
var _bust_shell: MeshInstance3D


func _ready() -> void:
	_skin.shader = SKIN_SHADER
	_hair.shader = HAIR_SHADER
	_bust.shader = BUST_SHADER
	for paint in [_skin, _hair, _bust]:
		paint.set_shader_parameter("skin_ramps", SKIN_RAMPS)
		paint.set_shader_parameter("hair_ramps", HAIR_RAMPS)
	for paint in [_skin, _hair]:
		paint.set_shader_parameter("shapes", SHAPES)
	add_child(_head)

	var model := MODEL.instantiate()
	for source: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		match source.get_active_material(0).resource_name:
			"Human.body":
				_add_mesh(_head, _head_mesh(source), _skin)
			"Human.low-poly":
				# The eyes continue the same painting behind the lids.
				_add_mesh(_head, _paintable(source.mesh.surface_get_arrays(0)), _skin)
	model.free()
	var contour := _skin.duplicate() as ShaderMaterial
	contour.set_shader_parameter("backing", true)
	_backing = contour
	_add_mesh(_head, _shell(Rect2(-100, 125, 200, 200), Vector2i(40, 40), _backing_depth), _backing)
	# A backing behind the lips keeps an open grin in one piece.
	_add_mesh(_head, _shell(Rect2(-36, -56, 72, 34), Vector2i(10, 6), _lip_depth), _skin)
	_hair_shell = _add_mesh(_head, _shell(HAIR_WINDOW, Vector2i(40, 38), _hair_depth), _hair)
	_bust_shell = _add_mesh(self, _shell(BUST_WINDOW, Vector2i(24, 14), _bust_depth), _bust)


func apply_dna(genes: PackedInt32Array, seed_text := "") -> void:
	var age := DNA.age_amount(genes)
	var melanin := genes[DNA.Gene.MELANIN] / 100.0
	var plates := DNA.plates(genes, seed_text)
	var gray := DNA.gray_amount(genes, seed_text)
	var pigment := DNA.hair_pigment(genes, seed_text)
	for paint in [_skin, _backing, _hair, _bust]:
		paint.set_shader_parameter("melanin", melanin)
		paint.set_shader_parameter("undertone", genes[DNA.Gene.UNDERTONE] / 100.0)
		paint.set_shader_parameter("age", age)
		paint.set_shader_parameter("gray", gray)
		paint.set_shader_parameter("pigment", pigment)
	var proportions := DNA.proportions(genes, seed_text)
	for paint in [_skin, _backing, _hair]:
		for part: String in plates:
			paint.set_shader_parameter(part + "_plate", plates[part])
		for key: String in proportions:
			paint.set_shader_parameter(key, proportions[key])
	var color := clampi(genes[DNA.Gene.EYE_COLOR], 0, DNA.EYE_COLORS.size() - 1)
	var iris: Color = DNA.EYE_COLORS[color]
	for paint in [_skin, _backing]:
		for part in ["head", "eyes", "nose", "mouth"]:
			paint.set_shader_parameter(part + "_paint", FACES[plates[part]])
		paint.set_shader_parameter("crease_seed", DNA.roll(seed_text, "creases"))
		paint.set_shader_parameter("iris_color", Vector3(iris.r, iris.g, iris.b))
		paint.set_shader_parameter("iris_tint", 0.0 if color == 0 else 0.75)
	var dye: Color = DYES[int(DNA.roll(seed_text, "dye") * DYES.size()) % DYES.size()]
	_bust.set_shader_parameter("dye", Vector3(dye.r, dye.g, dye.b))


## Zero leaves a slot empty. Positive numbers pick from the name lists.
func set_wardrobe(hair: int, outfit: int) -> void:
	_hair_shell.visible = hair > 0
	var style: Texture2D = HAIRS[hair - 1] if hair > 0 else null
	_hair.set_shader_parameter("hair_paint_chart", style)
	for paint in [_skin, _backing]:
		paint.set_shader_parameter("hair_shape", style)
		paint.set_shader_parameter("covered", 1.0 if hair > 0 else 0.0)
	var bust: Array = BUSTS[maxi(outfit, 1) - 1]
	_bust.set_shader_parameter("bust_paint", bust[0])
	_bust.set_shader_parameter("bust_areas", bust[1])
	_bust.set_shader_parameter("undressed", outfit <= 0)


## Turn the head on its neck. The shoulders follow part of the way.
func pose(turn: float, tilt: float, roll: float) -> void:
	turn = clampf(turn, -MAX_TURN, MAX_TURN)
	_head.rotation_degrees = Vector3(tilt, turn, roll)
	_head.position = NECK_PIVOT - _head.basis * NECK_PIVOT
	_bust_shell.rotation_degrees = Vector3(0, turn * 0.3, 0)


func _head_mesh(body: MeshInstance3D) -> ArrayMesh:
	var mesh := body.mesh as ArrayMesh
	var arrays := mesh.surface_get_arrays(0)
	var basis: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var vertices := basis.duplicate()
	var shapes := mesh.surface_get_blend_shape_arrays(0)
	for i in shapes.size():
		var key := mesh.get_blend_shape_name(i)
		var weight: float = AUTHORED_WEIGHTS.get(key, 0.0 if key.begins_with("$md-$fe-") else body.get_blend_shape_value(i))
		if is_zero_approx(weight):
			continue
		var target: PackedVector3Array = shapes[i][Mesh.ARRAY_VERTEX]
		for v in vertices.size():
			vertices[v] += weight * (target[v] - basis[v])
	arrays[Mesh.ARRAY_VERTEX] = vertices
	# The painted bust replaces everything under the jaw.
	var kept := PackedInt32Array()
	var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
	for i in range(0, indices.size(), 3):
		if vertices[indices[i]].y > 1.48 and absf(vertices[indices[i]].x) < 0.12:
			kept.append_array(indices.slice(i, i + 3))
	arrays[Mesh.ARRAY_INDEX] = kept
	return _paintable(arrays)


func _paintable(source: Array) -> ArrayMesh:
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	for channel in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_INDEX]:
		arrays[channel] = source[channel]
	var landmarks := PackedVector2Array()
	for point: Vector3 in arrays[Mesh.ARRAY_VERTEX]:
		landmarks.append(Vector2(point.x, point.y - EYE_LINE) * 1000.0)
	arrays[Mesh.ARRAY_TEX_UV2] = landmarks
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh


func _shell(window: Rect2, cells: Vector2i, depth: Callable) -> ArrayMesh:
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	var points := PackedVector3Array()
	var uvs := PackedVector2Array()
	var landmarks := PackedVector2Array()
	var indices := PackedInt32Array()
	for y in cells.y + 1:
		for x in cells.x + 1:
			var uv := Vector2(x, y) / Vector2(cells)
			var p := window.position + Vector2(uv.x, -uv.y) * window.size
			points.append(Vector3(p.x * 0.001, EYE_LINE + p.y * 0.001, depth.call(p)))
			uvs.append(uv)
			landmarks.append(p)
			if x < cells.x and y < cells.y:
				var i := y * (cells.x + 1) + x
				indices.append_array([i, i + 1, i + cells.x + 1, i + 1, i + cells.x + 2, i + cells.x + 1])
	arrays[Mesh.ARRAY_VERTEX] = points
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_TEX_UV2] = landmarks
	arrays[Mesh.ARRAY_INDEX] = indices
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh


# Wrap the hair just outside the skull, ending behind the ears.
func _hair_depth(p: Vector2) -> float:
	var up := (p.y - 20.0) / (96.0 if p.y > 20.0 else 150.0)
	var reach := pow(absf(p.x) / 74.0, 2.3) + pow(absf(up), 2.3)
	return 0.034 + 0.131 * sqrt(1.0 - reach) if reach < 1.0 else 0.034 - 0.012 * minf(reach - 1.0, 1.5)


# Ears stand level with the jaw hinge. The rest hides inside the skull.
func _backing_depth(p: Vector2) -> float:
	return lerpf(0.030, 0.046, smoothstep(12.0, 2.0, p.y) * smoothstep(66.0, 74.0, absf(p.x)))


func _lip_depth(p: Vector2) -> float:
	return 0.147 - 9.0 * pow(p.x * 0.001, 2.0)


func _bust_depth(p: Vector2) -> float:
	return 0.045 - 1.6 * pow(p.x * 0.001, 2.0)


func _add_mesh(parent: Node3D, mesh: ArrayMesh, material: ShaderMaterial) -> MeshInstance3D:
	var part := MeshInstance3D.new()
	part.mesh = mesh
	part.material_override = material
	# Vertices move in the shader, so give the culler room.
	part.extra_cull_margin = 0.1
	parent.add_child(part)
	return part
