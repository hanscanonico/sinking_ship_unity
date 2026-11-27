extends SceneTree
## The built-ins the ship structure calls, from the real engine, for MathsTests:
##   "$GODOT" --headless --path <an empty project> -s tools/godot_goldens/maths.gd


func _init() -> void:
	var rect := Rect2(-11.6, -4.0, 6.6, 8.0)
	var grown := rect.grow(0.001)
	print("rect end %s grown %s %s" % [var_to_str(rect.end), var_to_str(grown.position), var_to_str(grown.size)])
	var has := ""
	for point: Vector2 in [Vector2(-11.6, -4.0), Vector2(-5.0, 4.0), Vector2(-5.0, 0.0), Vector2(-8.0, 3.999), Vector2(-11.7, 0.0)]:
		has += " %s" % rect.has_point(point)
	print("rect has%s" % has)
	var box := AABB(Vector3(1.0, 2.0, 3.0), Vector3(2.0, 2.0, 2.0)).merge(AABB(Vector3(-1.0, 3.0, 4.0), Vector3(1.0, 5.0, 0.5)))
	print("aabb merge %s %s end %s" % [var_to_str(box.position), var_to_str(box.size), var_to_str(box.end)])
	for turn: Array in [[Vector3.FORWARD, PI * 0.5], [Vector3.RIGHT, 0.3], [Vector3(0.6, 0.0, 0.8), -1.2]]:
		var basis := Basis(turn[0], turn[1])
		print("basis %s %s rows %s %s %s" % [var_to_str(turn[0]), var_to_str(turn[1]), var_to_str(Vector3(basis.x.x, basis.y.x, basis.z.x)), var_to_str(Vector3(basis.x.y, basis.y.y, basis.z.y)), var_to_str(Vector3(basis.x.z, basis.y.z, basis.z.z))])
		var point := Vector3(1.5, -2.0, 0.25)
		print("basis xform %s transposed %s equal %s" % [var_to_str(basis * point), var_to_str(basis.transposed() * point), basis == Basis.IDENTITY])
	var approx := ""
	for pair: Array in [[1.0, 1.000001], [1.0, 1.0001], [1000.0, 1000.009], [1000.0, 1000.011], [0.0, 0.000009], [0.0, 0.000011], [-4.0, -4.00003]]:
		approx += " %s" % is_equal_approx(pair[0], pair[1])
	print("approx%s" % approx)
	print("whole %d %d %d %d %d %d" % [ceili(2.0), ceili(2.1), ceili(-2.1), floori(2.9), floori(-2.1), floori(-2.0)])
	print("lerp %s clamp %s %s %s" % [var_to_str(lerpf(2.0, 5.0, 0.25)), var_to_str(clampf(1.5, 0.0, 1.0)), var_to_str(clampf(-1.5, 0.0, 1.0)), var_to_str(clampf(0.5, 0.0, 1.0))])
	var spans: Array[Vector2] = [Vector2(2.0, 1.0), Vector2(1.0, 5.0), Vector2(2.0, 0.5), Vector2(1.0, 2.0)]
	spans.sort()
	print("sorted %s" % var_to_str(spans))
	var a := Vector3(1.0, 5.0, -2.0)
	var b := Vector3(2.0, 3.0, -2.5)
	print("vec min %s max %s times %s index %s" % [var_to_str(a.min(b)), var_to_str(a.max(b)), var_to_str(a * b), var_to_str(a[1])])
	quit()
