extends SceneTree
## The ways round over the floor the Godot game's BotFloorWay finds, for
## BotFloorWayGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file> [-- ship ...]
## On each ship named below, or those asked for, WAYS seeded walks: from a point on one of
## her platforms to a point within REACH of it at the same height, with a floor under it
## where one of TRIES draws has, her level and dry — the
## floor under the first, and for each of the three ways the search is asked (over its
## squares to the end, over the finer ones, and as far as it gets when the end is not
## reached) how many points the way has and a digest of them, each the middle of a square;
## and the point a bot with no leg is walked to from there (toward). A point is printed as
## the 32 bits of each component — a Vector3 holds no more. The game's extension is off:
## its GDScript answers.

const SEED := 21
const WAYS := 250
const REACH := 5.0
## How many points are drawn for a walk's end till one has a floor under it.
const TRIES := 8
const SHIPS: Array[String] = ["ferry", "steamer", "trawler"]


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
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	for at in WAYS:
		var from := _spot(layout, rng)
		var to := from
		for _try in TRIES:
			to = Vector3(
				from.x + rng.randi_range(-int(REACH * 32.0), int(REACH * 32.0)) / 32.0,
				from.y,
				from.z + rng.randi_range(-int(REACH * 32.0), int(REACH * 32.0)) / 32.0)
			if surfaces.under(to, rules.step_height) != Surfaces.NONE:
				break
		var surface := surfaces.under(from, rules.step_height)
		var words := PackedStringArray(["way", ship, str(at), _point(from), _point(to), str(surface)])
		if surface != Surfaces.NONE:
			var way := BotFloorWay.new(graph, rules, 1)
			var keep := PackedInt32Array([surface])
			for asked_as: Array in [[false, 0.0], [true, 0.0], [false, BotFloorWay.LOOK]]:
				var found: PackedVector3Array = way._find(from, to, keep, asked_as[0], asked_as[1])
				var told := PackedStringArray()
				for point: Vector3 in found:
					told.append("%s %s" % [_float(point.x), _float(point.z)])
				words.append_array([str(found.size()), "\n".join(told).sha256_text().left(12)])
			words.append(_point(BotFloorWay.new(graph, rules, 1).toward(from, surface, null, to)))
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
