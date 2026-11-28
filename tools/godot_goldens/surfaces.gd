extends SceneTree
## What the Godot game's Surfaces answers, for SurfacesGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Seeded points over three ships — half of them near a deck of hers, half anywhere in her
## box — each with a second point a short walk off, asked everything Surfaces answers
## without water: the floor under it, where it lands, its ceiling, what holds a body back
## there (blockers, railings on its feet and in the air), and of the walk whether it is
## blocked, railed, drops, is seen along, and its clear stretches. A point is printed as
## the 32 bits of each component — a Vector3 holds no more — and every other number as its
## 64 bits. The game's extension is off: its GDScript answers.

const SEED := 9
const POINTS := 1000
const SHIPS: Array[String] = ["steamer", "ferry", "titanic"]
## How many of her surfaces are asked their footing and joins.
const SURFACES := 150


func _init() -> void:
	NativeVersion.expected = "off"
	var rules: BrawlRules = load("res://data/rules/brawl.tres")
	print("rules %s" % _numbers([
		rules.body_radius, rules.body_height, rules.step_height, rules.railing_height,
		rules.crawl_height]))
	for ship: String in SHIPS:
		_ship(ship, rules)
	quit()


func _ship(ship: String, rules: BrawlRules) -> void:
	var layout: ShipLayout = load("res://data/ships/%s.tres" % ship)
	var surfaces := Surfaces.new(layout)
	var pose := ShipPose.new(0.0, 0.0, 0.0, Transform3D(Basis.IDENTITY, Vector3(0.0, layout.freeboard, 0.0)))
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	var box := layout.platforms[0].area
	var low := INF
	var high := -INF
	for platform: ShipPlatform in layout.platforms:
		box = box.merge(platform.area)
		low = minf(low, platform.height)
		high = maxf(high, platform.height)
	print("ship %s %d %d" % [ship, surfaces.count(), surfaces.platform_count()])
	for surface in mini(surfaces.count(), SURFACES):
		var joined := PackedStringArray()
		if surfaces.is_ramp(surface):
			for other: int in surfaces.joins(surface):
				joined.append(str(other))
		print("surface %s %d %d %d %s" % [
			ship, surface, 1 if surfaces.is_ramp(surface) else 0, surfaces.footing(surface), ",".join(joined)])
	for at in POINTS:
		var point: Vector3
		if at % 2 == 0:
			var platform := layout.platforms[rng.randi_range(0, layout.platforms.size() - 1)]
			point = Vector3(
				platform.area.position.x + rng.randi_range(-32, int(platform.area.size.x * 32.0) + 32) / 32.0,
				platform.height + rng.randi_range(-8, 24) / 32.0,
				platform.area.position.y + rng.randi_range(-32, int(platform.area.size.y * 32.0) + 32) / 32.0)
		else:
			point = Vector3(
				box.position.x + rng.randi_range(-64, int(box.size.x * 32.0) + 64) / 32.0,
				low + rng.randi_range(-32, int((high - low) * 32.0) + 96) / 32.0,
				box.position.y + rng.randi_range(-64, int(box.size.y * 32.0) + 64) / 32.0)
		var to := point + Vector3(
			rng.randi_range(-128, 128) / 32.0, rng.randi_range(-4, 4) / 32.0, rng.randi_range(-128, 128) / 32.0)
		_ask(ship, at, surfaces, pose, rules, point, to)


func _ask(
	ship: String, at: int, surfaces: Surfaces, pose: ShipPose, rules: BrawlRules, point: Vector3, to: Vector3
) -> void:
	var radius := rules.body_radius
	var tall := rules.body_height
	var step := rules.step_height
	var under := surfaces.under(point, step)
	var landing := surfaces.landing(point)
	var words := PackedStringArray([
		"point", ship, str(at), _point(point), _point(to), str(under), str(landing),
		_bits(surfaces.ceiling(point, step)),
		_bits(surfaces.height_at(under, point) if under != Surfaces.NONE else 0.0),
		_bits(surfaces.height_at(landing, point) if landing != Surfaces.NONE else 0.0),
		"1" if surfaces.blocked(point, to, tall, step) else "0",
		"1" if surfaces.drops(point, to, step) else "0",
		"1" if surfaces.railed(point, to, under, rules) else "0",
		"1" if surfaces.line_of_sight(point, to, pose) else "0",
	])
	var came := Vector2(to.x, to.z)
	var held: Array[Surfaces.Contact]
	if at % 4 == 1:
		held = surfaces.obstacle_contacts(point, radius, tall, step, Surfaces.NONE, rules.crawl_height, radius)
	else:
		held = surfaces.obstacle_contacts(point, radius, tall, step, Surfaces.NONE, INF, -1.0, at % 4 == 2)
	_contacts(words, held)
	if under == Surfaces.NONE:
		words.append("0")
	elif at % 2 == 0:
		_contacts(words, surfaces.rail_contacts(point, radius, under, step, rules.railing_height))
	else:
		_contacts(words, surfaces.rail_contacts(point, radius, under, step, rules.railing_height, came))
	_contacts(words, surfaces.airborne_rail_contacts(point, came, radius, tall, rules.railing_height))
	var stretches := surfaces.clear_stretches(point, to, tall, step)
	words.append(str(stretches.size()))
	for stretch: Vector2 in stretches:
		words.append(_numbers([stretch.x, stretch.y]))
	print(" ".join(words))


func _contacts(words: PackedStringArray, contacts: Array[Surfaces.Contact]) -> void:
	words.append(str(contacts.size()))
	for contact: Surfaces.Contact in contacts:
		words.append("%s %d %d" % [
			_numbers([contact.normal.x, contact.normal.y, contact.depth]), contact.railing, contact.prop])


## A point's three components, each the 32 bits a Vector3 holds it as.
func _point(point: Vector3) -> String:
	var bytes := PackedFloat32Array([point.x, point.y, point.z]).to_byte_array()
	var texts := PackedStringArray()
	for at in 3:
		var one := bytes.slice(at * 4, at * 4 + 4)
		one.reverse()
		texts.append(one.hex_encode())
	return " ".join(texts)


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
