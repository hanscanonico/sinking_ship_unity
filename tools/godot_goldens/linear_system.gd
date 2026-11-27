extends SceneTree
## What the Godot game's LinearSystem answers, for LinearSystemGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Sparse systems shaped like the stepper's solve together — a strong diagonal, or one
## often 0 so pivots run out and rows swap — and the two where a factor is not finite and
## a pivot is not a number. Every number is printed as its 64 bits in hexadecimal.

const SEED := 31
const SYSTEMS := 10
const LARGEST := 9
const FILLED := 0.25


func _init() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	for system in SYSTEMS:
		var count := rng.randi_range(1, LARGEST)
		var weak := system % 2 == 1
		var matrix := PackedFloat64Array()
		matrix.resize(count * count)
		for row in count:
			for column in count:
				if row != column and rng.randf() < FILLED:
					matrix[row * count + column] = rng.randf_range(-50.0, 50.0)
			if not weak or rng.randf() < 0.5:
				matrix[row * count + row] = -rng.randf_range(100.0, 2000.0)
		var values := PackedFloat64Array()
		for row in count:
			values.append(rng.randf_range(-1.0, 1.0) if rng.randf() < 0.8 else 0.0)
		_solve(matrix, values, count)
	_solve(PackedFloat64Array([INF, 1.0, 0.0, INF, 0.0, 2.0, 0.0, 1.0, 1.0]), PackedFloat64Array([1.0, 2.0, 3.0]), 3)
	_solve(PackedFloat64Array([NAN, 1.0, 1.0, 0.0, 2.0, 0.0, 0.0, 0.0, 3.0]), PackedFloat64Array([1.0, 2.0, 3.0]), 3)
	_solve(PackedFloat64Array([2.0, 1.0, 0.0, 1.0, 3.0, 1.0, 0.0, 1.0, 4.0]), PackedFloat64Array([3.0, 5.0, 5.0]), 3)
	quit()


func _solve(matrix: PackedFloat64Array, values: PackedFloat64Array, count: int) -> void:
	var found := LinearSystem.solved(matrix, values, count)
	print("solved %d %s %s %s %s" % [count, _numbers(matrix), _numbers(values), _numbers(found),
		_bits(LinearSystem.largest(found))])


func _numbers(values: Variant) -> String:
	var texts := PackedStringArray()
	for value: float in values:
		texts.append(_bits(value))
	return " ".join(texts)


## [param value]'s 64 bits, sixteen hexadecimal digits, the sign's first.
func _bits(value: float) -> String:
	var bytes := PackedFloat64Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()
