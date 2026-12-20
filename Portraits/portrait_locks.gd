extends RefCounted
## Small tapered curls anchored to the crown and leading edge of each GLB.
## All dimensions are in the same meter-scale bind space as the head.

static func build(mesh: Mesh, style: int) -> ArrayMesh:
	var points: PackedVector3Array = mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var strands := SurfaceTool.new()
	strands.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rng := RandomNumberGenerator.new()
	rng.seed = 1960 + style
	var start := 0
	var sweep := -1.0 if style == 2 else 1.0
	for i in 10:
		var x := -0.049 + i * 0.010
		var crown := Vector3.ZERO
		var line := Vector3.UP * 2.0
		for p in points:
			if absf(p.x - x) > 0.006:
				continue
			if p.y > crown.y:
				crown = p
			if p.z > 0.128 and p.y < line.y:
				line = p
		if crown.y > 1.71 and absf(x) < 0.038:
			var length := rng.randf_range(0.013, 0.024) * sweep
			var rise := rng.randf_range(0.001, 0.005)
			start += _curl(strands, start, crown + Vector3(-length * 0.5, -0.008, 0.0),
				crown + Vector3(0, rise * 2.0, 0.004),
				crown + Vector3(length * 0.6, -0.007, 0.005), 0.0037)
		if line.y < 1.69 and absf(x) < 0.028 and rng.randf() < 0.77:
			var flick := rng.randf_range(0.004, 0.011) * sweep
			start += _curl(strands, start, line + Vector3(-flick, 0.011, 0.004),
				line + Vector3(0, -0.002, 0.003),
				line + Vector3(flick, rng.randf_range(-0.001, 0.003), 0.001), rng.randf_range(0.0007, 0.0014))
	return strands.commit()


static func _curl(surface: SurfaceTool, start: int, root: Vector3, bend: Vector3, tip: Vector3, width: float) -> int:
	const STEPS := 10
	const SIDES := 6
	for i in STEPS + 1:
		var t := float(i) / STEPS
		var a := root.lerp(bend, t)
		var b := bend.lerp(tip, t)
		var center := a.lerp(b, t)
		var tangent := (b - a).normalized()
		var side := tangent.cross(Vector3.BACK).normalized()
		var front := side.cross(tangent)
		var radius := width * (1.0 - t * t)
		for j in SIDES:
			var angle := TAU * j / SIDES
			var normal := front * cos(angle) + side * sin(angle)
			surface.set_normal(normal)
			surface.set_uv(Vector2(t, 0.5 + 0.5 * sin(angle)))
			surface.add_vertex(center + radius * normal)
			if i < STEPS:
				var v := start + i * SIDES + j
				var next := start + i * SIDES + (j + 1) % SIDES
				for index in [v, next, v + SIDES, next, next + SIDES, v + SIDES]:
					surface.add_index(index)
	return (STEPS + 1) * SIDES
