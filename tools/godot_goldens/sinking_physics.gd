extends SceneTree
## What the Godot game's sinking physics answers of a hull, for SinkingPhysicsGoldenTests:
## ShipMotion (her lift, her highest point, her implicit step over deep water and aground
## on a Seabed, her turn to rest), Attitude, LevelHull, HullGirder, ShippedWater and
## OpeningFlow:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Asked of a box barge with a deckhouse whose every corner a 32-bit float holds exactly
## — the C# test builds the same barge and is held to the last bit — and of the steamer,
## the Titanic and the trawler, whose corners Godot holds as 32-bit floats and the C# sim
## as the doubles nearest their text. The GDScript paths answer, not the extension's.
## Every number is printed as its 64 bits in hexadecimal: var_to_str writes a 64-bit
## float a 32-bit one holds exactly as that one's short text, and drops the sign of -0.

const SHIPS: Array[String] = ["barge", "steamer", "titanic", "trawler"]
## How she is pitched, then rolled, in radians: level, a little, a lot, a hair, on her
## side and over.
const TURNS: Array[Array] = [
	[0.0, 0.0],
	[0.02, 0.0],
	[0.0, -0.31],
	[0.05, 0.2],
	[-0.3, 0.9],
	[1e-9, -3e-4],
	[0.1, PI * 0.5],
	[-0.4, -2.2],
	[0.0, PI],
]
## The sea over her waterline her lift is asked at, on the barge and on a real ship: never
## right at a real ship's keel (the steamer's is 2 m under her waterline), where the
## sliver under the sea is 1e-11 m³ of rounding and counts or not by a float's last digit.
const BARGE_SEAS: Array[float] = [-0.75, 0.0, 1.5, 3.25, 100.0]
const SHIP_SEAS: Array[float] = [-1.25, 1.5, 6.0]
## The turns a real ship's lift is asked at, and every ship's step, rest and bending.
const SHIP_TURNS: Array[int] = [0, 3, 4, 7]
const STEP_TURNS: Array[int] = [0, 3, 4]
## The share of its capacity each cell holds, by its place in her cells, three by three.
const FILLS: Array[Array] = [[0.3, 0.0, 1.0], [0.6, 0.2, 1.25]]
## The barge's deckhouse sections' outline: her hull's rectangle and a house on it.
const HOUSE: Array[Vector2] = [
	Vector2(-5.0, -3.0),
	Vector2(5.0, -3.0),
	Vector2(5.0, 3.0),
	Vector2(2.0, 3.0),
	Vector2(2.0, 5.5),
	Vector2(-2.0, 5.5),
	Vector2(-2.0, 3.0),
	Vector2(-5.0, 3.0),
]

var _sea: SeaPhysics
var _rotations: Array[PackedFloat64Array] = []


func _init() -> void:
	HullSection.native_off = true
	ShipMotion.native_off = true
	HullGirder.native_off = true
	LevelHull.native_off = true
	_sea = SeaPhysics.load_default()
	for at in TURNS.size():
		var turn: Array = TURNS[at]
		var pitched := Attitude.pitched(Attitude.level(), turn[0])
		var rotation := Attitude.squared(Attitude.rolled(pitched, turn[1]))
		_rotations.append(rotation)
		print("turn %d %s %s %s %s" % [at, _numbers(turn), _numbers(rotation), _numbers(Attitude.up(rotation)),
			_numbers([Attitude.squareness(Attitude.rolled(pitched, turn[1])), Attitude.ahead(rotation, 1.5, -2.0, 0.25),
				Attitude.abeam(rotation, 1.5, -2.0, 0.25)])])
	for degrees: float in [0.0, 0.5, -7.0, 20.0, 45.0, 90.0]:
		print("sine %s %s" % [_bits(degrees), _bits(Attitude.sine_of_degrees(degrees))])
	_flows()
	for ship: String in SHIPS:
		_ask(ship, _barge() if ship == "barge" else load("res://data/ships/%s.tres" % ship).structure)
	quit()


## Everything asked of [param structure], called [param ship].
func _ask(ship: String, structure: ShipStructure) -> void:
	var exact := ship == "barge"
	var hull := LevelHull.new(structure.sections)
	var own := structure.total_mass() / _sea.sea_density
	var rest := hull.height_of(own)
	var draught := structure.waterline_y - structure.keel_y
	var depth := draught + 1.0
	print("ship %s %s" % [ship, _numbers([own, rest, depth, hull.bottom(), hull.top(), hull.whole()])])
	for share: float in [-0.1, 0.1, 0.35, 0.6, 0.9, 1.1]:
		var height := lerpf(hull.bottom(), hull.top(), share)
		var volume := hull.volume(height)
		print("level %s %s" % [ship, _numbers([height, volume, hull.waterplane(height), hull.height_of(volume)])])
	for displaced: float in [own * 1.5, hull.whole() + 100.0]:
		print("settled %s %s %s" % [ship, _numbers([rest + 0.5, displaced, 2.0, 300.0]),
			_bits(hull.settled(rest + 0.5, displaced, 2.0, 300.0, _sea))])
	var motion := ShipMotion.new(structure, _sea, rest)
	var aground := ShipMotion.new(structure, _sea, rest, depth)
	print("centre %s %s" % [ship, _numbers(motion.centre())])
	var middle := structure.sections.size() / 2
	for at in TURNS.size():
		if not exact and not SHIP_TURNS.has(at):
			continue
		var rotation := _rotations[at]
		for over: float in BARGE_SEAS if exact else SHIP_SEAS:
			var sea := structure.waterline_y + over
			var shares := PackedFloat64Array()
			shares.resize(structure.sections.size())
			var lift := motion.lift_under(rotation, sea, shares)
			var sum := 0.0
			for share: float in shares:
				sum += share
			print("lift %s %d %s %s %s" % [ship, at, _bits(sea), _numbers(lift),
				_numbers([motion.highest(rotation, sea), sum, shares[middle], motion.sea_at(rotation, 0.25)])])
	var boxes: Array[TiltedBox] = []
	for cell: FloodCell in structure.cells:
		boxes.append(TiltedBox.of(cell, _sea))
	var girder := HullGirder.new(structure, _sea, motion)
	for at: int in STEP_TURNS:
		var rotation := _rotations[at]
		var level := structure.waterline_y
		print("rest %s %d %s %s" % [ship, at, _bits(level), _numbers(motion.rest_turn(rotation, motion.lift_under(rotation, level)))])
		for which in 2:
			var sea: float = level + [0.5, 3.25][which]
			var fills: Array = FILLS[which]
			var water := PackedFloat64Array()
			for cell in boxes.size():
				water.append(boxes[cell].capacity() * fills[cell % 3])
			var measured := FloodState.new()
			measured.rotation = rotation
			measured.sea = sea
			measured.water = water
			girder.measure(measured)
			var fore := structure.sections[middle].x + 1.0
			print("girder %s %d %s %s %s" % [ship, at, _bits(sea), _numbers(fills), _numbers([measured.bending,
				measured.bending_x, fore, 0.75, girder.share_at(fore, 0.75), -1000.0, girder.share_at(-1000.0, 1.0)])])
			for grounding in 2:
				var moved: ShipMotion = [motion, aground][grounding]
				var state := FloodState.new()
				state.rotation = rotation
				state.sea = sea
				state.water = water
				if which == 1:
					state.heave_rate = -0.2
					state.pitch_rate = 0.01
					state.roll_rate = -0.03
				var next := state.copy()
				var seconds: float = [0.5, 2.0][which]
				# Fresh boxes each step, turned level: a full one keeps the turn it had.
				var fresh: Array[TiltedBox] = []
				for cell: FloodCell in structure.cells:
					fresh.append(TiltedBox.of(cell, _sea))
				moved.move(state, next, fresh, seconds)
				print("move %s %d %d %s %s %s %s %d %s" % [ship, at, grounding, _numbers([sea, seconds, state.heave_rate,
					state.pitch_rate, state.roll_rate]), _numbers(fills), _numbers(next.rotation),
					_numbers([next.sea, next.heave_rate, next.pitch_rate, next.roll_rate, next.roll_stiffness]),
					1 if moved.grounded(rotation, sea) else 0, _bits(moved.steady_step(next))])
	_wells(ship, structure)


## Green water over the edges of [param structure]'s open wells, where it has any.
func _wells(ship: String, structure: ShipStructure) -> void:
	var shipped := ShippedWater.new(structure, 1.0, _sea)
	for cell in structure.cells.size():
		var well := structure.cells[cell]
		if well.kind != FloodCell.Kind.OPEN_WELL or well.shipping_edges.is_empty():
			continue
		var edge := INF
		for end: Vector3 in well.shipping_edges:
			edge = minf(edge, end.y)
		for at: int in STEP_TURNS:
			var rotation := _rotations[at]
			var up := Attitude.up(rotation)
			for over: float in [-0.3, 0.2]:
				var sea := edge + over
				shipped.begin(rotation, sea)
				for level: float in [edge - 0.5, edge + 0.1, edge + 0.45]:
					print("into %s %d %d %s %s %d %s" % [ship, cell, at, _numbers([sea, level]), _bits(shipped.into(cell, level)),
						1 if shipped.ships(cell, level) else 0, _numbers([shipped.highest(cell), shipped.highest(0)])])
				for held: int in 2:
					for seconds: float in [0.5, 30.0]:
						var boxes: Array[TiltedBox] = []
						for other: FloodCell in structure.cells:
							var box := TiltedBox.of(other, _sea)
							box.turn(up[0], up[1], up[2])
							boxes.append(box)
						var state := FloodState.new()
						state.rotation = rotation
						state.sea = sea
						state.water.resize(boxes.size())
						state.water[cell] = boxes[cell].capacity() * 0.25
						var heads := PackedFloat64Array()
						heads.resize(boxes.size())
						heads[cell] = edge + 0.05
						var given := heads[cell]
						var holds := PackedByteArray()
						holds.resize(boxes.size())
						holds[cell] = held
						shipped.ship(state, heads, holds, boxes, seconds)
						print("shipped %s %d %d %d %s %s" % [ship, cell, at, held, _numbers([sea, seconds, given]),
							_numbers([state.water[cell], state.sea_given, heads[cell]])])


## The laws water passes an opening by.
func _flows() -> void:
	var law := OpeningFlow.new(_sea)
	for difference: float in [0.0, 0.004, 0.01, 0.25, 3.5]:
		print("flow root %s %s" % [_bits(difference), _bits(OpeningFlow.root(difference))])
		for give: float in [0.0, 0.002, 0.5]:
			print("flow orifice %s %s" % [_numbers([0.35, difference, give, 1.5]), _bits(law.orifice(0.35, difference, give, 1.5))])
			if difference > 0.0:
				print("flow weir %s %s" % [_numbers([1.2, difference, give, 1.5]), _bits(law.weir(1.2, difference, give, 1.5))])
	for heights: Array in [[2.0, 1.0], [2.0, 0.5], [0.9, 0.2], [0.4, 0.1], [0.3, 0.3], [1.5, 1.495]]:
		print("flow wall %s %s" % [_numbers([0.8, 0.25, 1.25, heights[0], heights[1]]),
			_bits(law.wall_flow(0.8, 0.25, 1.25, heights[0], heights[1]))])


## A box barge 40 m by 10 m by 6 m at 3 m of draught, cut in 2 m sections, the four
## amidships with a deckhouse; three cells below and an open well on her deck; every
## corner a number a 32-bit float holds exactly.
func _barge() -> ShipStructure:
	var barge := BoxBarge.new(40.0, 10.0, 6.0, 3.0, 3.75)
	barge.section_length = 2.0
	barge.centre_x = 0.5
	barge.cell(&"aft", Vector3(-20.0, -3.0, -5.0), Vector3(-8.0, 0.0, 5.0))
	var mid := barge.cell(&"mid", Vector3(-8.0, -3.0, -5.0), Vector3(8.0, -0.5, 5.0), 0.75)
	mid.sideways = 0.25
	var fore := barge.cell(&"fore", Vector3(8.0, -3.0, -5.0), Vector3(20.0, 1.5, 5.0), 0.5)
	fore.shape = 0.5
	var well := barge.cell(&"well", Vector3(-8.0, 2.0, -5.0), Vector3(4.0, 3.0, 5.0))
	well.kind = FloodCell.Kind.OPEN_WELL
	well.shipping_edges = PackedVector3Array(
		[
			Vector3(-8.0, 2.75, -5.0),
			Vector3(4.0, 2.75, -5.0),
			Vector3(-8.0, 2.75, 5.0),
			Vector3(4.0, 2.5, 5.0),
		]
	)
	var structure := barge.structure()
	for index: int in [8, 9, 10, 11]:
		structure.sections[index].outline = PackedVector2Array(HOUSE)
	structure.strength = GirderStrength.new()
	structure.strength.hog = 50e6
	structure.strength.sag = 40e6
	return structure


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
