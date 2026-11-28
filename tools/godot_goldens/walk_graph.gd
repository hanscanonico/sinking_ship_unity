extends SceneTree
## What the Godot game's WalkGraph is and answers, for WalkGraphGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file> [-- ship ...]
## Every ship of data/ships, or those named: how many zones and portals her decks' graph
## has, a digest of what is counted or chosen in it — each zone's room, each platform's
## deck, each portal's zones and ramp — her portals themselves (every one, or one in so
## many of a big ship's), and ROUTES seeded walks: from a point on one of her platforms to
## the zone of another, with her level and dry and with her main deck a metre under — the
## zones of both points, whether a way was found, how many portals long, what it costs and
## a digest of the portals it goes through, the point the first is walked to, and the
## highest zone reached. A point is printed as the 32 bits of each component — a Vector3
## holds no more — and every other number as its 64 bits. The game's extension is off: its
## GDScript answers.

const SEED := 12
const ROUTES := 300
## The most portals of a ship printed whole: of more, one in so many that about this many are.
const PORTALS := 500
const SHIPS: Array[String] = [
	"barque", "ferry", "flat_deck", "freighter", "small_titanic", "steamer", "titanic",
	"trawler", "tug"]


func _init() -> void:
	NativeVersion.expected = "off"
	ContactsNative.off = true
	var rules: BrawlRules = load("res://data/rules/brawl.tres")
	var asked := OS.get_cmdline_user_args()
	for ship: String in SHIPS:
		if asked.is_empty() or ship in asked:
			_ship(ship, rules)
	quit()


func _ship(ship: String, rules: BrawlRules) -> void:
	var layout: ShipLayout = load("res://data/ships/%s.tres" % ship)
	var surfaces := Surfaces.new(layout)
	var graph := WalkGraph.new(layout, surfaces, rules)
	var portals := graph.portals()
	var rooms := 0
	var counted := PackedStringArray()
	for zone in graph.zone_count():
		counted.append("z %d" % graph.room_of(zone))
		rooms += 1 if graph.room_of(zone) != WalkGraph.NONE else 0
	for platform in layout.platforms.size():
		counted.append("d %d" % graph.deck_of(platform))
	for portal: WalkGraph.Portal in portals:
		counted.append("p %d %d %d" % [portal.from_zone, portal.to_zone, portal.ramp])
	print("ship %s %d %d %d %s" % [
		ship, graph.zone_count(), rooms, portals.size(), "\n".join(counted).sha256_text()])
	var every := maxi(1, ceili(float(portals.size()) / PORTALS))
	for index in range(0, portals.size(), every):
		var portal := portals[index]
		print("portal %s %d %d %d %d %s %s %s %s %s" % [
			ship, index, portal.from_zone, portal.to_zone, portal.ramp, _point(portal.entry),
			_point(portal.exit), _float(portal.along.x), _float(portal.along.y),
			_bits(portal.half_width)])
	var level := ShipPose.new(
		0.0, 0.0, 0.0, Transform3D(Basis.IDENTITY, Vector3(0.0, layout.freeboard, 0.0)))
	var awash := ShipPose.new(
		layout.freeboard + 1.0, 0.0, 0.0, Transform3D(Basis.IDENTITY, Vector3(0.0, -1.0, 0.0)))
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	for at in ROUTES:
		var from := _spot(layout, rng)
		var to := _spot(layout, rng)
		var from_surface := surfaces.under(from, rules.step_height)
		var to_surface := surfaces.under(to, rules.step_height)
		var start := graph.zone_at(from, from_surface)
		var goal := graph.zone_at(to, to_surface)
		var words := PackedStringArray([
			"route", ship, str(at), _point(from), _point(to), str(from_surface), str(to_surface),
			str(start), str(goal)])
		for pose: ShipPose in [level, awash]:
			var found := graph.search(from, from_surface, pose)
			var legs := graph.route_in(found, goal)
			var through := PackedStringArray()
			for leg: WalkGraph.Portal in legs:
				through.append(str(portals.find(leg)))
			var toward := Vector3.ZERO if legs.is_empty() else graph.toward(legs[0], from, from_surface)
			words.append_array([
				"1" if goal != WalkGraph.NONE and found.reaches(goal) else "0",
				str(legs.size()),
				_bits(found.cost_to(goal) if goal != WalkGraph.NONE else INF),
				",".join(through).sha256_text().left(12),
				_point(toward),
				str(graph.highest_in(found, pose))])
		print(" ".join(words))


## A point on one of the layout's platforms, at its height, on a grid of 1/32 m.
func _spot(layout: ShipLayout, rng: RandomNumberGenerator) -> Vector3:
	var platform := layout.platforms[rng.randi_range(0, layout.platforms.size() - 1)]
	return Vector3(
		platform.area.position.x + rng.randi_range(0, int(platform.area.size.x * 32.0)) / 32.0,
		platform.height,
		platform.area.position.y + rng.randi_range(0, int(platform.area.size.y * 32.0)) / 32.0)


func _point(point: Vector3) -> String:
	return "%s %s %s" % [_float(point.x), _float(point.y), _float(point.z)]


## The 32 bits of a number a vector holds.
func _float(value: float) -> String:
	var bytes := PackedFloat32Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()


func _bits(value: float) -> String:
	var bytes := PackedFloat64Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()
