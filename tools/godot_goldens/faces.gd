extends SceneTree
## What the Godot game's Faces, Pieces.cut and RoomIndex answer, for FacesGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Per ship, every frame of her faces but her decks' — how many surfaces it has, a digest
## of its layout's blockers, and at seeded points of the frame the floor under each, where
## it lands, its ceiling and what holds a body back there — the frame a match stands in
## with her on her beam ends, on end and upside down (up_after) and a pose framed there;
## her layout cut in two at her middle (Pieces.cut), each half's parts counted and
## digested; and the room at seeded points of her (RoomIndex). A point is printed as the
## 32 bits of each component, every other number as its 64 bits. The game's extension is
## off: its GDScript answers.

const SEED := 5
const POINTS := 150
const SHIPS: Array[String] = ["steamer", "freighter"]


func _init() -> void:
	NativeVersion.expected = "off"
	var rules: BrawlRules = load("res://data/rules/brawl.tres")
	var sea := SeaPhysics.load_default()
	for ship: String in SHIPS:
		_ship(ship, rules, sea)
	quit()


func _ship(ship: String, rules: BrawlRules, sea: SeaPhysics) -> void:
	var layout: ShipLayout = load("res://data/ships/%s.tres" % ship)
	var deck := Surfaces.new(layout)
	var faces := Faces.new(layout, deck, rules.brace_holds_to, true)
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	var box := layout.platforms[0].area
	var low := INF
	var high := -INF
	for platform: ShipPlatform in layout.platforms:
		box = box.merge(platform.area)
		low = minf(low, platform.height)
		high = maxf(high, platform.height)
	for up in range(1, 6):
		var framed := faces.layout(up)
		var surfaces := faces.surfaces(up)
		var numbers := PackedFloat64Array()
		for blocker: ShipBlocker in framed.blockers:
			numbers.append_array([
				blocker.area.position.x, blocker.area.position.y, blocker.area.size.x, blocker.area.size.y,
				blocker.bottom, blocker.top])
		print("frame %s %d %d %d %d %s" % [
			ship, up, surfaces.count(), framed.platforms.size(), framed.blockers.size(), _sha(numbers)])
		var turn := Faces.to_frame(up)
		for at in POINTS:
			var point := turn * Vector3(
				box.position.x + rng.randi_range(-64, int(box.size.x * 32.0) + 64) / 32.0,
				low + rng.randi_range(-96, int((high - low) * 32.0) + 96) / 32.0,
				box.position.y + rng.randi_range(-64, int(box.size.y * 32.0) + 64) / 32.0)
			var under := surfaces.under(point, rules.step_height)
			var landing := surfaces.landing(point)
			var words := PackedStringArray([
				"at", ship, str(up), _point(point), str(under), str(landing),
				_bits(surfaces.ceiling(point, rules.step_height)),
				_bits(surfaces.height_at(landing, point) if landing != Surfaces.NONE else 0.0),
			])
			var held := surfaces.obstacle_contacts(point, rules.body_radius, rules.body_height, rules.step_height)
			words.append(str(held.size()))
			for contact: Surfaces.Contact in held:
				words.append(_numbers([contact.normal.x, contact.normal.y, contact.depth]))
			print(" ".join(words))
	# Her ship turned square onto each of her axes: a rotation a 32-bit float holds exactly.
	for lying in range(0, 6):
		var pose := ShipPose.new(1.5, 0.0, 0.0, Transform3D(Faces.to_frame(lying), Vector3(0.0, 2.5, 0.0)))
		var up := Faces.up_after(pose, Faces.Up.DECK, rules.brace_holds_to)
		var seen := faces.framed(pose, up)
		var point := Vector3(3.0, 1.5, -2.25)
		print("lying %s %d %d %s %s" % [
			ship, lying, up, _numbers([seen.world_height(point), seen.slope_deg()]),
			_numbers([seen.ship_gravity(9.5).x, seen.ship_gravity(9.5).y, seen.ship_gravity(9.5).z])])
	var ends := PieceStructure.span_of(layout.structure)
	var middle := 1.25
	for half in 2:
		var span := Vector2(ends.x, middle) if half == 0 else Vector2(middle, ends.y)
		var rails := PackedInt32Array()
		var piece := Pieces.cut(
			layout, PieceStructure.cut(layout.structure, span.x, span.y), span, ends, sea.tear, rails)
		var numbers := PackedFloat64Array()
		for platform: ShipPlatform in piece.platforms:
			numbers.append_array([
				platform.area.position.x, platform.area.position.y, platform.area.size.x, platform.area.size.y,
				platform.height])
		for ramp: ShipRamp in piece.ramps:
			numbers.append_array([
				ramp.area.position.x, ramp.area.position.y, ramp.area.size.x, ramp.area.size.y,
				ramp.start_height, ramp.end_height])
		for blocker: ShipBlocker in piece.blockers:
			numbers.append_array([
				blocker.area.position.x, blocker.area.position.y, blocker.area.size.x, blocker.area.size.y])
		for railing: ShipRailing in piece.railings:
			numbers.append_array([railing.platform, railing.from.x, railing.from.y, railing.to.x, railing.to.y])
		for ladder: ShipLadder in piece.ladders:
			numbers.append_array([ladder.platform, ladder.from.x, ladder.from.y, ladder.to.x, ladder.to.y])
		for room: ShipRoom in piece.rooms:
			numbers.append_array([room.area.position.x, room.area.position.y, room.area.size.x, room.area.size.y])
		for rail: int in rails:
			numbers.append(rail)
		print("cut %s %d %s %d %d %d %d %d %d %d %s" % [
			ship, half, _numbers([span.x, span.y, ends.x, ends.y, sea.tear]), piece.platforms.size(),
			piece.ramps.size(), piece.blockers.size(), piece.railings.size(), piece.ladders.size(),
			piece.rooms.size(), rails.size(), _sha(numbers)])
	var rooms := RoomIndex.new(layout)
	for at in POINTS:
		var point := Vector3(
			box.position.x + rng.randi_range(-64, int(box.size.x * 32.0) + 64) / 32.0,
			low + rng.randi_range(-32, int((high - low) * 32.0) + 96) / 32.0,
			box.position.y + rng.randi_range(-64, int(box.size.y * 32.0) + 64) / 32.0)
		print("room %s %s %d %d %d" % [
			ship, _point(point), rooms.room_at(point, rules.step_height),
			rooms.room_around(point, rules.step_height), layout.room_at(point, rules.step_height)])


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


func _sha(numbers: PackedFloat64Array) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	if not numbers.is_empty():
		context.update(numbers.to_byte_array())
	return context.finish().hex_encode()
