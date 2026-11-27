extends SceneTree
## What the Godot game's TiltedBox answers, for TiltedBoxGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Three boxes whose corners a 32-bit float holds exactly, turned every way — level, on
## end, upside down, at random and all but level, where a spread or two grows too narrow
## to count — and the steamer's and the Titanic's cells as TiltedBox.of makes them. Every
## number is printed as its 64 bits in hexadecimal, so the C# test works from the same
## bits: var_to_str writes a 64-bit float a 32-bit one holds exactly as that one's short
## text — 0.1 for both 0.1 and the 32-bit float nearest it — and drops the sign of -0.

const SEED := 24
## The shares of the way up a box its surface is set at.
const SHARES: Array[float] = [0.03, 0.4, 0.97]
const SHIPS: Array[String] = ["steamer", "titanic"]


func _init() -> void:
	var boxes := {
		"a": [Vector3(4.0, -2.5, -3.75), Vector3(15.0, 0.0, 3.75), 11.0 * 2.5 * 7.5, 1.0, 1.0],
		"b": [Vector3(-40.0, -3.0, -14.0), Vector3(40.0, 0.0, 14.0), 80.0 * 3.0 * 28.0 * 0.95, 21.5, 0.25],
		"c": [Vector3(15.0, -2.5, -3.75), Vector3(20.0, 1.0, 3.75), 5.0 * 3.5 * 7.5 * 0.5, 0.375, 1.0],
	}
	var made := {}
	for name: String in boxes:
		var given: Array = boxes[name]
		var low: Vector3 = given[0]
		var high: Vector3 = given[1]
		made[name] = TiltedBox.new(low, high, given[2], given[3], given[4])
		print("box %s %s %s %s" % [name, _numbers([low.x, low.y, low.z, high.x, high.y, high.z]),
			_numbers([given[2], given[3], given[4]]), _numbers([made[name].bottom(), made[name].top()])])
	var ups := _ups()
	for at in ups.size():
		var up := ups[at]
		for name: String in made:
			var box: TiltedBox = made[name]
			box.turn(up[0], up[1], up[2])
			print("turn %s %s %s" % [name, _numbers(up), _numbers([box.bottom(), box.top()])])
			for share: float in SHARES:
				_ask(name, box, lerpf(box.bottom(), box.top(), share))
			if at % 5 == 0:
				_ask(name, box, box.bottom() - 0.5)
				_ask(name, box, box.top() + 0.25)
				print("height %s %s %s" % [name, _numbers([-1.0, 0.0, box.capacity(), box.capacity() + 3.0]),
					_numbers([box.height(-1.0), box.height(0.0), box.height(box.capacity()),
						box.height(box.capacity() + 3.0)])])
		# Two boxes side by side sharing their water at one level.
		var a: TiltedBox = made["a"]
		var c: TiltedBox = made["c"]
		for share: float in [0.1, 0.999, 1.2]:
			var total := (a.capacity() + c.capacity()) * share
			var breaks := PackedFloat64Array([a.bottom(), a.top(), c.bottom(), c.top()])
			print("common a c %s %s" % [_bits(total), _bits(TiltedBox.common_level(a, c, breaks, total))])
	var sea := SeaPhysics.load_default()
	for ship: String in SHIPS:
		var structure: ShipStructure = load("res://data/ships/%s.tres" % ship).structure
		var step := maxi(structure.cells.size() / 8, 1)
		for index in range(0, structure.cells.size(), step):
			var box := TiltedBox.of(structure.cells[index], sea)
			for at: int in [0, 6, 9]:
				var up := ups[at]
				box.turn(up[0], up[1], up[2])
				var height := lerpf(box.bottom(), box.top(), 0.37)
				var water := box.volume(height)
				print("cell %s %d %s %s %s %s" % [ship, index, _numbers(up), _numbers([box.capacity(), box.full_area(),
					box.bottom(), box.top()]), _numbers([height, water, box.height(water)]), _numbers(box.centre(height))])
	quit()


## The water under [param height] in [param box], its centre, and the height that water
## stands at.
func _ask(name: String, box: TiltedBox, height: float) -> void:
	var water := box.volume(height)
	print("at %s %s %s %s" % [name, _numbers([height, water]), _numbers(box.centre(height)), _bits(box.height(water))])


## The world's up in the ship's axes, every way: unit vectors.
func _ups() -> Array[PackedFloat64Array]:
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	var found: Array[PackedFloat64Array] = [
		PackedFloat64Array([0.0, 1.0, 0.0]),
		PackedFloat64Array([0.0, -1.0, 0.0]),
		PackedFloat64Array([1.0, 0.0, 0.0]),
		PackedFloat64Array([0.0, 0.0, -1.0]),
		PackedFloat64Array([-0.0, 1.0, 0.0]),
	]
	for attitude in 16:
		var spread: float = [1.0, 0.2, 1e-4, 1e-7][attitude % 4]
		var x := rng.randf_range(-spread, spread)
		var y := 1.0
		var z := rng.randf_range(-spread, spread)
		if attitude % 4 == 0:
			x = rng.randf_range(-1.0, 1.0)
			y = rng.randf_range(-1.0, 1.0)
			z = rng.randf_range(-1.0, 1.0)
		if attitude % 7 == 6:
			x = 0.0
		var length := sqrt(x * x + y * y + z * z)
		found.append(PackedFloat64Array([x / length, y / length, z / length]))
	return found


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
