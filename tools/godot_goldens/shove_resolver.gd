extends SceneTree
## What the Godot game's ShoveResolver answers, for ShoveResolverGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Seeded crowds on two ships: six bodies within a couple of metres of a seeded point of her
## decks, each a little over or under it, standing or crawling, facing a seeded yaw of an
## InputFrame's. Every body's shove is bent as the sim bends it (autoaim) and all six are
## thrown at once (resolve) under the data's reach and cones. A body's point is printed as
## the 64 bits of the 32-bit floats a Vector3 holds, its height and the facing its shove
## took as their 64 bits, and the hits as "shover>target". The game's extension is off: its
## GDScript answers.

const SEED := 31
const CROWDS := 250
const BODIES := 6
const SHIPS: Array[String] = ["steamer", "ferry"]


func _init() -> void:
	NativeVersion.expected = "off"
	ContactsNative.off = true
	var rules: BrawlRules = load("res://data/rules/brawl.tres")
	for ship: String in SHIPS:
		_ship(ship, rules)
	quit()


func _ship(ship: String, rules: BrawlRules) -> void:
	var layout: ShipLayout = load("res://data/ships/%s.tres" % ship)
	var surfaces := Surfaces.new(layout)
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	for crowd in CROWDS:
		var platform := layout.platforms[rng.randi_range(0, layout.platforms.size() - 1)]
		var middle := Vector3(
			platform.area.position.x + rng.randi_range(0, int(platform.area.size.x * 32.0)) / 32.0,
			platform.height,
			platform.area.position.y + rng.randi_range(0, int(platform.area.size.y * 32.0)) / 32.0)
		var candidates: Array[ShoveResolver.Candidate] = []
		var yaws := PackedInt32Array()
		for seat in BODIES:
			var at := middle + Vector3(
				rng.randi_range(-56, 56) / 32.0, rng.randi_range(-12, 12) / 32.0, rng.randi_range(-56, 56) / 32.0)
			var height := rules.crawl_height if rng.randi_range(0, 4) == 0 else rules.body_height
			candidates.append(ShoveResolver.Candidate.new(seat, at, rules.body_radius, height))
			yaws.append(rng.randi_range(0, InputFrame.YAW_STEPS - 1))
		var attempts: Array[ShoveResolver.Attempt] = []
		for seat in BODIES:
			var shover := candidates[seat]
			var bent := ShoveResolver.autoaim(
				shover, InputFrame.yaw_angle(yaws[seat]), candidates, rules.shove_reach,
				rules.autoaim_cone_deg, surfaces, rules.step_height)
			attempts.append(
				ShoveResolver.Attempt.new(seat, shover.pos, shover.radius, Vector2.from_angle(bent)))
			print("body %s %d %d %s %s %d %s" % [
				ship, crowd, seat, _point(shover.pos), _bits(shover.height), yaws[seat], _bits(bent)])
		var hits := ShoveResolver.resolve(
			attempts, candidates, rules.shove_reach, rules.shove_cone_deg, surfaces, rules.step_height)
		var told := PackedStringArray()
		for hit: ShoveResolver.Hit in hits:
			told.append("%d>%d" % [hit.shover, hit.target])
		print("hits %s %d %s" % [ship, crowd, ",".join(told)])


## A vector's three components, each the 64 bits of the 32-bit float it is held as.
func _point(point: Vector3) -> String:
	return "%s %s %s" % [_bits(point.x), _bits(point.y), _bits(point.z)]


## [param value]'s 64 bits, sixteen hexadecimal digits, the sign's first.
func _bits(value: float) -> String:
	var bytes := PackedFloat64Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()
