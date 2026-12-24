extends SceneTree
## Bakes the neutral head and eyes to Paint/head.res. Run it after changing the model,
## the weights or the cut. The model carries 112 blend shapes that a portrait never uses,
## and merging them at start-up would hold the game for a third of a second.
##   godot --headless --path . --script res://Portraits/Tools/bake_head.gd

const Head = preload("res://Portraits/portrait_head.gd")
const MODEL := "res://Art/Characters/defaultmale.glb"
const OUTPUT := "res://Portraits/Paint/head.res"
# Godot reports zero for the mesh-level defaults of this GLB.
const AUTHORED_WEIGHTS := {
	"$md-$as-$ma-$yn": 0.3267660140991211,
	"$md-$ca-$ma-$yn": 0.3267660140991211,
	"$md-$af-$ma-$yn": 0.3267660140991211,
	"$md-universal-$ma-$yn-$av$mu-$av$wg": 0.9901999831199646,
}


func _initialize() -> void:
	var baked := ArrayMesh.new()
	var model: Node = load(MODEL).instantiate()
	for source: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		match source.get_active_material(0).resource_name:
			"Human.body":
				_add(baked, _head_arrays(source))
			"Human.low-poly":
				# The eyes continue the same painting behind the lids.
				_add(baked, source.mesh.surface_get_arrays(0))
	model.free()
	var error := ResourceSaver.save(baked, OUTPUT, ResourceSaver.FLAG_COMPRESS)
	for i in baked.get_surface_count():
		print("Surface %d: %d vertices, %d triangles" % [i, baked.surface_get_array_len(i), baked.surface_get_array_index_len(i) / 3])
	print("Saved %s: %s" % [OUTPUT, error_string(error)])
	quit(0 if error == OK and baked.get_surface_count() == 2 else 1)


func _head_arrays(body: MeshInstance3D) -> Array:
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
	return arrays


## Keeps the vertices in use, with their place in the painted charts as UV2.
func _add(baked: ArrayMesh, source: Array) -> void:
	var places := {}
	var points := PackedVector3Array()
	var landmarks := PackedVector2Array()
	var indices := PackedInt32Array()
	for v: int in source[Mesh.ARRAY_INDEX]:
		if v not in places:
			places[v] = points.size()
			var point: Vector3 = source[Mesh.ARRAY_VERTEX][v]
			points.append(point)
			landmarks.append(Vector2(point.x, point.y - Head.EYE_LINE) * 1000.0)
		indices.append(places[v])
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = points
	arrays[Mesh.ARRAY_TEX_UV2] = landmarks
	arrays[Mesh.ARRAY_INDEX] = indices
	baked.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
