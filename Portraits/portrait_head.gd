extends Node3D
## Builds the booth's static rig from the morph targets exported by MPFB2.

const DNA = preload("res://Portraits/portrait_dna.gd")
const MODEL = preload("res://Art/Characters/defaultmale.glb")
const SKIN_SHADER = preload("res://Portraits/portrait_skin.gdshader")
const EYE_SHADER = preload("res://Portraits/portrait_eyes.gdshader")
const BROW_SHADER = preload("res://Portraits/portrait_brows.gdshader")
const LIGHT_SKIN = preload("res://Art/Characters/young_caucasian_male/young_lightskinned_male_diffuse.png")
const MIDDLE_SKIN = preload("res://Art/Characters/young_asian_male/young_lightskinned_male_diffuse3.png")
const DEEP_SKIN = preload("res://Art/Characters/young_african_male/young_darkskinned_male_diffuse.png")
const HAIR_NAMES := ["Pompadour", "Side Part", "Waves", "Slick Back"]
const OUTFIT_NAMES := ["Leather Jacket", "Gold Stage Jacket"]
const HAIR_SCENES := [
	preload("res://Art/Characters/rnr hair1.glb"),
	preload("res://Art/Characters/rnr hair2.glb"),
	preload("res://Art/Characters/rnr hair3.glb"),
	preload("res://Art/Characters/rnr hair4.glb"),
]
const OUTFIT_SCENES := [
	preload("res://Art/Characters/rnr outfit1.glb"),
	preload("res://Art/Characters/rnr outfit2.glb"),
]

# Each slider blends a set of authored targets. Paired targets keep the seeded face symmetric.
const FACE_MORPHS := {
	DNA.Gene.AGE: {"l-eye-bag-incr": 0.8, "r-eye-bag-incr": 0.8,
		"mouth-laugh-lines-out": 0.32, "neck-double-incr": 0.18},
	DNA.Gene.FACE_LENGTH: {"chin-height-incr": 0.32},
	DNA.Gene.JAW: {"chin-width-incr": 0.45, "head-fat-incr": 0.10},
	DNA.Gene.CHEEKS: {"l-cheek-bones-incr": 0.52, "r-cheek-bones-incr": 0.52,
		"l-cheek-trans-up": 0.26, "r-cheek-trans-up": 0.26},
	DNA.Gene.NOSE_WIDTH: {"nose-scale-horiz-incr": 0.76, "nose-width3-incr": 0.40},
	DNA.Gene.NOSE_DEPTH: {"nose-scale-depth-incr": 0.85, "nose-hump-incr": 0.45},
	DNA.Gene.EYE_TILT: {"l-eye-corner1-up": 0.85, "r-eye-corner1-up": 0.85},
	DNA.Gene.LIPS: {"mouth-upperlip-width-incr": 0.18, "mouth-lowerlip-height-incr": 0.12,
		"mouth-lowerlip-volume-incr": 0.20},
	DNA.Gene.EARS: {"l-ear-wing-incr": 0.50, "r-ear-wing-incr": 0.50},
}

# Godot imports the target arrays but reports zero for these mesh-level GLB defaults.
const AUTHORED_WEIGHTS := {
	"$md-$as-$ma-$yn": 0.3267660140991211,
	"$md-$ca-$ma-$yn": 0.3267660140991211,
	"$md-$af-$ma-$yn": 0.3267660140991211,
	"$md-universal-$ma-$yn-$av$mu-$av$wg": 0.9901999831199646,
}

const SKIN_MATERIAL := "Human.body"
const SKIN_DETAILS := ["Human.eyebrow001", "Human.eyelashes01"]
const ATTACHMENT_RADIUS_SQUARED := 0.0065 * 0.0065
const EYE_CENTERS := [Vector3(-0.02942, 1.62050, 0.13033), Vector3(0.02942, 1.62050, 0.13033)]
const NEUTRAL_DETAILS := {"l-eye-height1-incr": -0.14, "r-eye-height1-incr": -0.14,
	"mouth-scale-horiz-incr": 0.10, "mouth-lowerlip-middle-up": 0.32, "mouth-lowerlip-ext-up": 0.22}

var _skin := ShaderMaterial.new()
var _eyes := ShaderMaterial.new()
var _brows := ShaderMaterial.new()
var _shape_names := PackedStringArray()
var _increase_indices: Dictionary[DNA.Gene, int] = {}
var _decrease_indices: Dictionary[DNA.Gene, int] = {}
var _detail_indices: Dictionary[String, int] = {}
var _detail_caps: Dictionary[String, float] = {}
var _morph_parts: Dictionary[MeshInstance3D, PackedInt32Array] = {}
var _eye_offsets: Dictionary[int, PackedVector3Array] = {}
var _eye_centers := PackedVector3Array(EYE_CENTERS)
var _hair: Array[Node3D] = []
var _outfits: Array[Node3D] = []


func _ready() -> void:
	_skin.shader = SKIN_SHADER
	_skin.set_shader_parameter("skin_masks", preload("res://Portraits/portrait_skin_masks.png"))
	_set_skin_atlas("light_skin", LIGHT_SKIN,
		"res://Art/Characters/old_caucasian_male/old_lightskinned_male_diffuse.png")
	_set_skin_atlas("middle_skin", MIDDLE_SKIN,
		"res://Art/Characters/old_asian_male/old_lightskinned_male_diffuse2.png")
	_set_skin_atlas("deep_skin", DEEP_SKIN,
		"res://Art/Characters/old_african_male/old_darkskinned_male_diffuse.png")
	_eyes.shader = EYE_SHADER
	_brows.shader = BROW_SHADER

	var model := MODEL.instantiate()
	var parts := model.find_children("*", "MeshInstance3D", true, false)
	var body: MeshInstance3D
	for source: MeshInstance3D in parts:
		if source.get_active_material(0).resource_name == SKIN_MATERIAL:
			body = source
			break
	if body == null:
		push_error("Could not find the skin mesh in defaultmale.glb.")
		model.free()
		return

	# All five meshes in this GLB share a bind space. The head itself is static in the booth.
	var body_mesh := body.mesh as ArrayMesh
	var base := body_mesh.surface_get_arrays(0)
	var exported := body_mesh.surface_get_blend_shape_arrays(0)
	var defaults := {}
	var key_indices := {}
	for i in exported.size():
		var key := body_mesh.get_blend_shape_name(i)
		key_indices[key] = i
		if key.begins_with("$md-$fe-"):
			continue
		var weight: float = AUTHORED_WEIGHTS.get(key, body.get_blend_shape_value(i))
		if not is_zero_approx(weight):
			defaults[i] = weight

	var rest := _blend_surface(base, base, exported, defaults)
	# Close the narrow gap in the exported neutral pose before layering expressions.
	var rest_vertices: PackedVector3Array = rest[Mesh.ARRAY_VERTEX]
	for i in rest_vertices.size():
		var point := rest_vertices[i]
		var width := 1.0 - smoothstep(0.018, 0.029, absf(point.x))
		var height := point.y - 1.5484
		var lip := width * smoothstep(0.138, 0.151, point.z) * (1.0 - smoothstep(0.003, 0.009, absf(height)))
		point.y -= clampf(height, -0.0012, 0.0012) * lip
		rest_vertices[i] = point
	rest[Mesh.ARRAY_VERTEX] = rest_vertices
	var face_targets: Array[Array] = []
	var slider_keys := {}
	for gene: DNA.Gene in FACE_MORPHS:
		var increases := {}
		var decreases := {}
		for key: String in FACE_MORPHS[gene]:
			if not key_indices.has(key):
				push_error("Portrait slider '%s' requires missing shape key '%s'." % [DNA.LABELS[gene], key])
				continue
			var weight: float = FACE_MORPHS[gene][key]
			slider_keys[key] = true
			increases[key_indices[key]] = weight
			if key.ends_with("-incr"):
				var decrease := key.trim_suffix("-incr") + "-decr"
				if key_indices.has(decrease):
					slider_keys[decrease] = true
					decreases[key_indices[decrease]] = weight
		_increase_indices[gene] = face_targets.size()
		_shape_names.append(DNA.LABELS[gene])
		face_targets.append(_blend_surface(base, rest, exported, increases))
		if gene != DNA.Gene.AGE and not decreases.is_empty():
			_decrease_indices[gene] = face_targets.size()
			_shape_names.append(DNA.LABELS[gene] + " decrease")
			face_targets.append(_blend_surface(base, rest, exported, decreases))

	for key: String in key_indices:
		var feature := key.trim_prefix("l-").trim_prefix("r-")
		if slider_keys.has(key) or not (key in NEUTRAL_DETAILS or key == "mouth-angles-up" or
				key in DNA.HEAD_SHAPES or key in DNA.NOSE_SHAPES or feature in DNA.SAFE_DETAILS):
			continue
		var index: int = key_indices[key]
		_detail_indices[key] = face_targets.size()
		_detail_caps[key] = _detail_cap(key, base[Mesh.ARRAY_VERTEX], exported[index][Mesh.ARRAY_VERTEX])
		_shape_names.append(key)
		face_targets.append(_blend_surface(base, rest, exported, {index: 1.0}))

	# Blend only one side of the authored closed smile for the smirk.
	var smile := face_targets[_detail_indices["mouth-angles-up"]]
	var smile_vertices: PackedVector3Array = smile[Mesh.ARRAY_VERTEX]
	for i in rest_vertices.size():
		var point := rest_vertices[i]
		var corner := Vector2((absf(point.x) - 0.023) / 0.017, (point.y - 1.549) / 0.019)
		var lift := exp(-corner.length_squared()) * smoothstep(0.128, 0.147, point.z)
		smile_vertices[i] += Vector3(signf(point.x) * 0.0026, 0.0052, 0.0008) * lift
	smile[Mesh.ARRAY_VERTEX] = smile_vertices
	var smirk := smile.duplicate(true)
	for i in rest[Mesh.ARRAY_VERTEX].size():
		var point: Vector3 = rest[Mesh.ARRAY_VERTEX][i]
		var side := smoothstep(-0.009, 0.018, point.x)
		smirk[Mesh.ARRAY_VERTEX][i] = point.lerp(smile[Mesh.ARRAY_VERTEX][i], side)
		var normal: Vector3 = rest[Mesh.ARRAY_NORMAL][i]
		smirk[Mesh.ARRAY_NORMAL][i] = normal.lerp(smile[Mesh.ARRAY_NORMAL][i], side).normalized()
	_detail_indices["smirk"] = face_targets.size()
	_shape_names.append("Smirk")
	face_targets.append(smirk)

	_add_part(body, rest, face_targets, _skin)
	for source: MeshInstance3D in parts:
		if source == body:
			continue
		var material := source.get_active_material(0) as StandardMaterial3D
		var arrays := source.mesh.surface_get_arrays(0)
		var targets: Array[Array] = []
		if material.resource_name in SKIN_DETAILS:
			targets = _fit_skin_details(arrays, rest[Mesh.ARRAY_VERTEX], face_targets)
		elif material.resource_name in ["Human.low-poly", "Human.teeth_base"]:
			targets = _fit_rigid_details(arrays, rest[Mesh.ARRAY_VERTEX], face_targets,
				material.resource_name == "Human.low-poly")
		_add_part(source, arrays, targets, _detail_material(material))
	model.free()
	_add_wardrobe(HAIR_SCENES, _hair)
	_add_wardrobe(OUTFIT_SCENES, _outfits)


func _add_wardrobe(scenes: Array, wardrobe: Array[Node3D]) -> void:
	for scene: PackedScene in scenes:
		var item := scene.instantiate() as Node3D
		item.hide()
		add_child(item)
		wardrobe.append(item)


func set_wardrobe(hair: int, outfit: int) -> void:
	for i in _hair.size():
		_hair[i].visible = hair == i + 1
	for i in _outfits.size():
		_outfits[i].visible = outfit == i + 1
	_skin.set_shader_parameter("outfit", outfit)


func apply_dna(genes: PackedInt32Array, seed_text := "") -> void:
	_skin.set_shader_parameter("melanin", genes[DNA.Gene.MELANIN] / 100.0)
	_skin.set_shader_parameter("undertone", genes[DNA.Gene.UNDERTONE] / 100.0)
	var age := DNA.age_amount(genes)
	_skin.set_shader_parameter("age", age)
	_brows.set_shader_parameter("age", age)
	_brows.set_shader_parameter("melanin", genes[DNA.Gene.MELANIN] / 100.0)
	_brows.set_shader_parameter("style", (seed_text + "/brows").sha256_buffer()[0] % 4)
	var eye_color := 0
	if genes.size() > DNA.Gene.EYE_COLOR:
		eye_color = clampi(genes[DNA.Gene.EYE_COLOR], 0, DNA.EYE_COLORS.size() - 1)
	_eyes.set_shader_parameter("iris_color", DNA.EYE_COLORS[eye_color])
	var weights := PackedFloat32Array()
	weights.resize(_shape_names.size())
	for gene: DNA.Gene in _increase_indices:
		weights[_increase_indices[gene]] = DNA.morph_amount(genes, gene)
	for gene: DNA.Gene in _decrease_indices:
		weights[_decrease_indices[gene]] = DNA.morph_amount(genes, gene, true)
	var details := DNA.detail_weights(seed_text, _detail_caps)
	for key in details:
		weights[_detail_indices[key]] = details[key]
	for key in NEUTRAL_DETAILS:
		if _detail_indices.has(key):
			weights[_detail_indices[key]] += NEUTRAL_DETAILS[key]
	# Calm, relaxed smile, or a one-sided smirk. Slider edits retain the expression.
	match (seed_text + "/expression").sha256_buffer()[0] % 3:
		1: weights[_detail_indices["mouth-angles-up"]] = 0.46
		2: weights[_detail_indices["smirk"]] = 0.60
	_eye_centers = PackedVector3Array(EYE_CENTERS)
	for i in _eye_offsets:
		_eye_centers[0] += _eye_offsets[i][0] * weights[i]
		_eye_centers[1] += _eye_offsets[i][1] * weights[i]
	for part in _morph_parts:
		var indices := _morph_parts[part]
		for i in indices.size():
			part.set_blend_shape_value(i, weights[indices[i]])


func _detail_cap(key: String, basis: PackedVector3Array, target: PackedVector3Array) -> float:
	var peak_squared := 0.0
	for i in basis.size():
		peak_squared = maxf(peak_squared, basis[i].distance_squared_to(target[i]))
	if peak_squared == 0.0:
		return 0.0
	var offset_limit := 0.009
	var weight_limit := 0.78
	if key in DNA.HEAD_SHAPES:
		offset_limit = 0.014
		weight_limit = 1.0
	elif key == "forehead-scale-vert-incr":
		weight_limit = 0.10
	elif key == "eyebrows-trans-up":
		weight_limit = 0.16
	elif key.contains("-eye-height"):
		weight_limit = 0.15
	elif key == "mouth-scale-vert-incr" or key.contains("lip-height") or key.contains("lip-volume"):
		weight_limit = 0.22
	elif key.begins_with("mouth-") or key.begins_with("neck-") or key.begins_with("head-trans-"):
		offset_limit = 0.0045
	return minf(weight_limit, offset_limit / sqrt(peak_squared))


func set_key_light(direction: Vector3) -> void:
	_skin.set_shader_parameter("key_direction", direction.normalized())


func set_gaze_target(target: Vector3) -> void:
	var rotations: Array[Basis] = []
	for center in _eye_centers:
		var ray := target - center
		var yaw := clampf(atan2(ray.x, ray.z) * 0.85, deg_to_rad(-20.0), deg_to_rad(20.0))
		var pitch := clampf(atan2(ray.y, Vector2(ray.x, ray.z).length()),
			deg_to_rad(-4.0), deg_to_rad(4.0))
		rotations.append(Basis.from_euler(Vector3(-pitch, yaw, 0.0)))
	_eyes.set_shader_parameter("left_center", _eye_centers[0])
	_eyes.set_shader_parameter("right_center", _eye_centers[1])
	_eyes.set_shader_parameter("left_gaze", rotations[0])
	_eyes.set_shader_parameter("right_gaze", rotations[1])


func _set_skin_atlas(parameter: String, young: Texture2D, aged_path: String) -> void:
	var aged := load(aged_path) as Texture2D if ResourceLoader.exists(aged_path, "Texture2D") else young
	_skin.set_shader_parameter(parameter, young)
	_skin.set_shader_parameter("old_" + parameter, _with_mipmaps(aged))


func _detail_material(material: StandardMaterial3D) -> Material:
	var albedo := _with_mipmaps(material.albedo_texture)
	if material.resource_name == "Human.low-poly":
		_eyes.set_shader_parameter("eye_atlas", albedo)
		return _eyes
	if material.resource_name == "Human.eyebrow001":
		_brows.set_shader_parameter("brow_atlas", albedo)
		return _brows

	var detail := material.duplicate() as StandardMaterial3D
	detail.albedo_texture = albedo
	detail.clearcoat_enabled = false
	match material.resource_name:
		"Human.teeth_base":
			# The closed lips leave the teeth entirely in cavity shadow.
			detail.albedo_color = Color(0.24, 0.16, 0.15)
			detail.roughness = 1.0
			detail.metallic_specular = 0.0
		"Human.eyelashes01":
			detail.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			detail.albedo_color = Color(1.0, 1.0, 1.0, 0.30)
		_:
			detail.transparency = BaseMaterial3D.TRANSPARENCY_DISABLED
	return detail


func _with_mipmaps(texture: Texture2D) -> Texture2D:
	if texture == null:
		return null
	var image := texture.get_image()
	if not image.has_mipmaps() and image.generate_mipmaps() == OK:
		return ImageTexture.create_from_image(image)
	return texture


func _blend_surface(base: Array, rest: Array, exported: Array[Array], weights: Dictionary) -> Array:
	# Imported normalized shapes store absolute positions and normals. Add their
	# offsets from the GLB basis to the booth's posed neutral surface.
	var base_vertices: PackedVector3Array = base[Mesh.ARRAY_VERTEX]
	var base_normals: PackedVector3Array = base[Mesh.ARRAY_NORMAL]
	var vertices: PackedVector3Array = rest[Mesh.ARRAY_VERTEX].duplicate()
	var normals: PackedVector3Array = rest[Mesh.ARRAY_NORMAL].duplicate()
	for i: int in weights:
		var weight: float = weights[i]
		var positions: PackedVector3Array = exported[i][Mesh.ARRAY_VERTEX]
		var directions: PackedVector3Array = exported[i][Mesh.ARRAY_NORMAL]
		for v in vertices.size():
			vertices[v] += weight * (positions[v] - base_vertices[v])
			normals[v] += weight * (directions[v] - base_normals[v])
	for v in normals.size():
		normals[v] = normals[v].normalized()
	var blended := rest.duplicate()
	blended[Mesh.ARRAY_VERTEX] = vertices
	blended[Mesh.ARRAY_NORMAL] = normals
	if rest[Mesh.ARRAY_TANGENT] != null and not rest[Mesh.ARRAY_TANGENT].is_empty():
		var tangents: PackedFloat32Array = rest[Mesh.ARRAY_TANGENT].duplicate()
		for i in normals.size():
			var offset := i * 4
			var tangent := Vector3(tangents[offset], tangents[offset + 1], tangents[offset + 2])
			var normal := normals[i]
			tangent = (tangent - normal * normal.dot(tangent)).normalized()
			tangents[offset] = tangent.x
			tangents[offset + 1] = tangent.y
			tangents[offset + 2] = tangent.z
		blended[Mesh.ARRAY_TANGENT] = tangents
	return blended


func _fit_skin_details(arrays: Array, skin: PackedVector3Array, targets: Array[Array]) -> Array[Array]:
	var details: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	# The GLB exports the brows and lashes separately. Fit them to the closest
	# part of the moving lid or brow.
	var influences := _skin_influences(details, skin)
	var fitted: Array[Array] = []
	for target in targets:
		var skin_target: PackedVector3Array = target[Mesh.ARRAY_VERTEX]
		var vertices := details.duplicate()
		for v in vertices.size():
			vertices[v] += _skin_offset(influences[v], skin, skin_target)
		fitted.append([] if vertices == details else _with_vertices(arrays, vertices))
	return fitted


func _fit_rigid_details(arrays: Array, skin: PackedVector3Array, targets: Array[Array],
		eyes: bool) -> Array[Array]:
	# Move each eye socket as a unit. Teeth follow broad head and mouth translations.
	var anchors := PackedVector3Array([Vector3(0.0, 1.547, 0.157)])
	if eyes:
		anchors = PackedVector3Array([Vector3(-0.031, 1.624, 0.142), Vector3(0.031, 1.624, 0.142)])
	var influences := _skin_influences(anchors, skin)
	var details: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var fitted: Array[Array] = []
	for i in targets.size():
		fitted.append([])
		var key := _shape_names[i]
		var global_move := key.begins_with("head-") or key.begins_with("Jaw width") or key.begins_with("Face length")
		var feature_move := key.contains("-eye-trans-") if eyes else key.begins_with("mouth-trans-")
		if not global_move and not feature_move:
			continue
		var skin_target: PackedVector3Array = targets[i][Mesh.ARRAY_VERTEX]
		var left := _skin_offset(influences[0], skin, skin_target)
		var right := _skin_offset(influences[1], skin, skin_target) if eyes else left
		if left.is_zero_approx() and right.is_zero_approx():
			continue
		if eyes:
			_eye_offsets[i] = PackedVector3Array([left, right])
		var vertices := details.duplicate()
		for v in vertices.size():
			vertices[v] += left if details[v].x < 0.0 else right
		fitted[i] = _with_vertices(arrays, vertices)
	return fitted


func _skin_influences(details: PackedVector3Array, skin: PackedVector3Array) -> Array[Dictionary]:
	var bounds := AABB(details[0], Vector3.ZERO)
	for point in details:
		bounds = bounds.expand(point)
	bounds = bounds.grow(sqrt(ATTACHMENT_RADIUS_SQUARED))
	var nearby := PackedInt32Array()
	var seen := {}
	for v in skin.size():
		var point := skin[v]
		if bounds.has_point(point) and not seen.has(point):
			nearby.append(v)
			seen[point] = true

	var influences: Array[Dictionary] = []
	for point in details:
		var weights := {}
		var total := 0.0
		for index in nearby:
			var distance := point.distance_squared_to(skin[index])
			if distance < ATTACHMENT_RADIUS_SQUARED:
				var fade := 1.0 - distance / ATTACHMENT_RADIUS_SQUARED
				var weight := fade * fade / (distance + 0.0000001)
				weights[index] = weight
				total += weight
		for index in weights:
			weights[index] /= total
		influences.append(weights)
	return influences


func _skin_offset(weights: Dictionary, skin: PackedVector3Array, target: PackedVector3Array) -> Vector3:
	var offset := Vector3.ZERO
	for index: int in weights:
		offset += float(weights[index]) * (target[index] - skin[index])
	return offset


func _with_vertices(arrays: Array, vertices: PackedVector3Array) -> Array:
	var shape := arrays.duplicate()
	shape[Mesh.ARRAY_VERTEX] = vertices
	return shape


func _add_part(source: MeshInstance3D, arrays: Array, targets: Array[Array], material: Material) -> void:
	var mesh := ArrayMesh.new()
	mesh.blend_shape_mode = Mesh.BLEND_SHAPE_MODE_NORMALIZED
	var shapes: Array[Array] = []
	var indices := PackedInt32Array()
	for i in targets.size():
		var target := targets[i]
		if target.is_empty():
			continue
		mesh.add_blend_shape(_shape_names[i])
		indices.append(i)
		var shape := []
		shape.resize(Mesh.ARRAY_MAX)
		shape[Mesh.ARRAY_VERTEX] = target[Mesh.ARRAY_VERTEX]
		shape[Mesh.ARRAY_NORMAL] = target[Mesh.ARRAY_NORMAL]
		shape[Mesh.ARRAY_TANGENT] = target[Mesh.ARRAY_TANGENT]
		shapes.append(shape)
	arrays[Mesh.ARRAY_BONES] = null
	arrays[Mesh.ARRAY_WEIGHTS] = null
	mesh.add_surface_from_arrays(source.mesh.surface_get_primitive_type(0), arrays, shapes)
	mesh.surface_set_material(0, material)
	var part := MeshInstance3D.new()
	part.name = source.name
	part.mesh = mesh
	if material == _brows:
		part.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(part)
	if not shapes.is_empty():
		_morph_parts[part] = indices
