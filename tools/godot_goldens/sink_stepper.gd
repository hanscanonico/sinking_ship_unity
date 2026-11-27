extends SceneTree
## What the Godot game's SinkStepper answers of a stepped flood, for SinkStepperGoldenTests:
## the stepper with its air (SinkAir), what gives way (SinkFailures, FunnelStays, ShipPower)
## and the openings it compiles (SinkOpenings), each ship stepped as the bake steps her
## (advance) from a hit built here by hand — no HitMapper:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Asked of a box barge whose every corner a 32-bit float holds exactly — walls, doors the
## ship shuts, a hatch that gives way, a tank that traps its air, an open well, a
## generator, a pump and a funnel, over a shallow bottom — with her attitude stage on and
## off, and of the steamer, the Titanic and the trawler. The GDScript paths answer, not
## the extension's.
## Every state of a run goes into a running SHA-256 (the bits of every number of the
## FloodState, in the order of _numbers_of), printed every MARK steps; a keyframe prints
## the state itself, all of it but what passed each opening in the step (moved, which the
## digest holds), with what the bake will ask of it there: her bending, her failures'
## gaps, her lamps' gaps, her pockets' pressures. The state alone is printed at a few
## early steps too (EARLY). Every number is printed as its 64 bits in
## hexadecimal: var_to_str writes a 64-bit float a 32-bit one holds exactly as that one's
## short text, and drops the sign of -0.

## How often a run's digest is printed, in steps.
const MARK := 25
## The early steps every run prints its state at, between its keyframes: where a ship as
## the C# sim loads her is still the flood Godot steps, before anything gives way.
const EARLY: Array[int] = [5, 10, 20, 40, 60, 80, 100, 150, 200, 250]
## Each run: its name, the ship, whether the attitude stage is on, the steps taken at the
## most, how many steps apart its keyframes are, and the hit — the cells gashed with each
## gash's area in m², the walls weakened and the share they keep, how many of the doors
## the ship shuts jam and how many openings that start shut were left open (the first of
## each in her openings' order), the waves' height and the sea's depth (0 for none).
const RUNS: Array[Dictionary] = [
	{
		"name": "barge", "ship": "barge", "attitude": true, "steps": 1600, "every": 100,
		"gashes": {"fore_peak": 0.25, "hold": 0.5}, "weakened": ["collision"], "kept": 0.5,
		"jammed": 1, "left_open": 1, "waves": 0.5, "depth": 12.0,
	},
	{
		"name": "barge_level", "ship": "barge", "attitude": false, "steps": 600, "every": 100,
		"gashes": {"fore_peak": 0.25, "hold": 0.5}, "weakened": ["collision"], "kept": 0.5,
		"jammed": 1, "left_open": 1, "waves": 0.5, "depth": 0.0,
	},
	{
		"name": "steamer", "ship": "steamer", "attitude": true, "steps": 2400, "every": 300,
		"gashes": {"hold_wing_s": 0.125, "forepeak": 0.125, "engine_bilge_s": 0.0625},
		"weakened": ["bulkhead_hold"], "kept": 0.5,
		"jammed": 1, "left_open": 2, "waves": 0.0, "depth": 0.0,
	},
	{
		"name": "titanic", "ship": "titanic", "attitude": true, "steps": 4000, "every": 1500,
		"gashes": {
			"forepeak_tank": 0.25, "hold_1": 0.25, "hold_2_starboard": 0.25,
			"hold_3_starboard": 0.25, "boiler_room_6": 0.25,
		},
		"weakened": ["bulkhead_e"], "kept": 0.5,
		"jammed": 1, "left_open": 3, "waves": 0.0, "depth": 0.0,
	},
	{
		"name": "trawler", "ship": "trawler", "attitude": true, "steps": 2400, "every": 300,
		"gashes": {"hold_wing_s": 0.0625, "engine_wing_s": 0.0625},
		"weakened": ["bulkhead_fwd"], "kept": 0.5,
		"jammed": 1, "left_open": 2, "waves": 1.5, "depth": 9.0,
	},
]

var _sea: SeaPhysics


func _init() -> void:
	# No extension: every loader asks NativeVersion, which finds the library stale.
	NativeVersion.expected = "off"
	HullSection.native_off = true
	ShipMotion.native_off = true
	HullGirder.native_off = true
	LevelHull.native_off = true
	_sea = SeaPhysics.load_default()
	var only := ""
	for argument: String in OS.get_cmdline_user_args():
		only = argument
	for run: Dictionary in RUNS:
		if only.is_empty() or only == run["name"]:
			_run(run)
	quit()


## One run: the hit, the openings the stepper compiled and her panels, then the flood.
func _run(run: Dictionary) -> void:
	var called: String = run["name"]
	var structure: ShipStructure = (
		_barge() if run["ship"] == "barge" else load("res://data/ships/%s.tres" % run["ship"]).structure
	)
	var sea: SeaPhysics = _sea.duplicate()
	sea.attitude = run["attitude"]
	var damage := _damage(called, structure, run)
	var began := Time.get_ticks_msec()
	var stepper := SinkStepper.new(structure, damage, sea)
	if stepper.native() != null:
		push_error("the extension answers: these are not the GDScript's goldens")
	var names := stepper.opening_names()
	var compiled := PackedStringArray()
	for index in names.size():
		var sides := stepper.opening_sides(index)
		compiled.append("%s:%d:%d:%d" % [names[index], stepper.opening_kind(index), sides.x, sides.y])
	print("compiled %s %d %d %s %s" % [called, structure.cells.size(), names.size(),
		",".join(compiled).sha256_text(), _bits(stepper.last_door())])
	for panel: ShipOpening in SinkFailures.panels(structure):
		print("panel %s %s %s %s %s" % [called, panel.name, ",".join(panel.joins),
			_numbers([panel.centre.x, panel.centre.y, panel.centre.z, panel.size.x, panel.size.y, panel.size.z]),
			_numbers([panel.leak_head, panel.collapse_head, panel.leak_area,
				SinkFailures.kept_share(structure, damage, panel)])])
	var state := stepper.start()
	var digest := PackedByteArray()
	var steps: int = run["steps"]
	var seen := {"gave_way": 0, "leaking": 0, "trapped": 0, "fallen": 0, "power": {}, "grounded": 0, "shorted": 0}
	_keyframe(called, stepper, state)
	for step in steps:
		state = stepper.advance(state)
		digest = _chained(digest, state)
		if state.steps % MARK == 0:
			print("mark %s %d %s" % [called, state.steps, digest.hex_encode()])
		if state.steps % int(run["every"]) == 0 or step == steps - 1:
			_keyframe(called, stepper, state)
		elif state.steps in EARLY:
			_state(called, stepper, state)
		_see(seen, stepper, state)
		if state.above < -sea.gone_depth:
			# Gone: the bake stops here (SinkBake).
			print("mark %s %d %s" % [called, state.steps, digest.hex_encode()])
			_keyframe(called, stepper, state)
			break
	var gave_way := 0
	var leaking := 0
	for opened: float in state.opened:
		gave_way += 1 if opened >= SinkFailures.GAVE_WAY else 0
		leaking += 1 if opened > 0.0 and opened < SinkFailures.GAVE_WAY else 0
	var fallen := 0
	for funnel: int in state.fallen:
		fallen += funnel
	var shorted := 0
	for lamp: int in state.shorted:
		shorted += lamp
	print("summary %s steps %d gave_way %d leaking %d trapped_most %d fallen %d shorted %d powers %s grounded %d %s" % [
		called, state.steps, gave_way, leaking, seen["trapped"], fallen, shorted,
		"".join(seen["power"].keys()), seen["grounded"], _numbers([state.seconds, state.above])])
	printerr("%s: %d steps to %.0f s in %d ms" % [called, state.steps, state.seconds, Time.get_ticks_msec() - began])


## What a run has crossed, for its summary line.
func _see(seen: Dictionary, stepper: SinkStepper, state: FloodState) -> void:
	var trapped := 0
	for air: float in state.air:
		trapped += 1 if air >= 0.0 else 0
	seen["trapped"] = maxi(seen["trapped"], trapped)
	seen["power"][str(state.power)] = true
	if stepper.grounded(state):
		seen["grounded"] = 1


## The running digest [param digest] with [param state] taken in.
func _chained(digest: PackedByteArray, state: FloodState) -> PackedByteArray:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	if not digest.is_empty():
		context.update(digest)
	context.update(_numbers_of(state).to_byte_array())
	return context.finish()


## Every number of [param state], in the order the C# test takes them.
func _numbers_of(state: FloodState) -> PackedFloat64Array:
	var numbers := PackedFloat64Array([state.seconds, state.steps])
	numbers.append_array(state.water)
	numbers.append_array(state.heads)
	numbers.append_array(state.air)
	numbers.append(state.sea)
	numbers.append_array(state.rotation)
	numbers.append_array([state.heave_rate, state.pitch_rate, state.roll_rate, state.roll_stiffness,
		state.next_step, state.above, state.sea_given])
	numbers.append_array(state.moved)
	numbers.append_array(state.opened)
	for fallen: int in state.fallen:
		numbers.append(fallen)
	numbers.append_array([state.power, 1.0 if state.drowned else 0.0, state.battery])
	for shorted: int in state.shorted:
		numbers.append(shorted)
	for lit: int in state.lit:
		numbers.append(lit)
	numbers.append_array([state.bending, state.bending_x])
	return numbers


## [param state] printed, and what the bake will ask of it.
func _keyframe(called: String, stepper: SinkStepper, state: FloodState) -> void:
	_state(called, stepper, state)
	_asked(called, stepper, state)


## [param state] printed: all of it but what passed each opening in the step.
func _state(called: String, stepper: SinkStepper, state: FloodState) -> void:
	var opened := PackedStringArray()
	for index in state.opened.size():
		if state.opened[index] != 0.0:
			opened.append("%d=%s" % [index, _bits(state.opened[index])])
	print("state %s %d %s %s %s %s %s %s %d %d %s %s %s %s %s" % [
		called, state.steps,
		_numbers([state.seconds, state.sea, state.heave_rate, state.pitch_rate, state.roll_rate,
			state.roll_stiffness, state.next_step, state.above, state.sea_given, state.battery]),
		_numbers(state.rotation), _numbers(state.water), _numbers(state.heads), _numbers(state.air),
		_digits(state.fallen), state.power, 1 if state.drowned else 0, _digits(state.shorted),
		_digits(state.lit), ",".join(opened) if not opened.is_empty() else "-",
		_numbers([state.total()]), _numbers([stepper.highest_top(0), stepper.sill_of(0)])])


## What the bake will ask of [param state]: her bending, the way a funnel falls, whether
## she is aground and her funnels strained, her power's gaps; every gap of her failures;
## her lamps' gaps; her pockets' pressures.
func _asked(called: String, stepper: SinkStepper, state: FloodState) -> void:
	var failures := stepper.failures()
	var measured := state.copy()
	failures.measure(measured)
	var strained := PackedByteArray()
	for funnel in failures.funnels().fittings().size():
		strained.append(1 if failures.funnels().strained(state, funnel) else 0)
	var toward := FunnelStays.toward(state)
	print("asked %s %d %s %d %s %s | %s | %s | %s" % [
		called, state.steps, _numbers([measured.bending, measured.bending_x, toward.x, toward.y]),
		1 if stepper.grounded(state) else 0, _digits(strained),
		_numbers(failures.power().gaps(state)), _numbers(failures.gaps(state, stepper)),
		_numbers(failures.power().lamp_gaps(state)), _numbers(stepper.pressures(state))])


## The hit of [param run] on [param structure], printed as the C# test reads it.
func _damage(called: String, structure: ShipStructure, run: Dictionary) -> HitDamage:
	var damage := HitDamage.new()
	var gashes: Dictionary = run["gashes"]
	for cell_name: String in gashes:
		var cell := structure.cells[structure.cell_named(cell_name)]
		var opening := ShipOpening.new()
		opening.name = StringName("gash_%s" % cell_name)
		opening.kind = ShipOpening.Kind.GASH
		opening.joins = [StringName(cell_name), ShipOpening.SEA] as Array[StringName]
		opening.centre = Vector3((cell.low.x + cell.high.x) * 0.5, cell.low.y + 0.75, cell.high.z)
		opening.size = Vector3(2.0, 0.5, 0.0)
		opening.area = gashes[cell_name]
		damage.openings.append(opening)
		print("gash %s %s %s" % [called, cell_name, _numbers([opening.centre.x, opening.centre.y,
			opening.centre.z, opening.size.x, opening.size.y, opening.size.z, opening.area])])
	for wall: String in run["weakened"]:
		damage.weakened.append(StringName(wall))
	damage.weakened_to = run["kept"]
	var jams: int = run["jammed"]
	var left: int = run["left_open"]
	for opening: ShipOpening in structure.openings:
		if opening.shuts_at_hit and damage.jammed.size() < jams:
			damage.jammed.append(opening.name)
		if opening.starts == ShipOpening.Start.SHUT and damage.left_open.size() < left:
			damage.left_open.append(opening.name)
	damage.wave_height = run["waves"]
	if run["depth"] > 0.0:
		damage.sea_depth = run["depth"]
	print("damage %s %s %s %s %s" % [called, _numbers([damage.weakened_to, damage.wave_height, damage.sea_depth]),
		_names(damage.weakened), _names(damage.jammed), _names(damage.left_open)])
	return damage


## A box barge 48 m by 12 m by 8 m at 3 m of draught, cut in 2 m sections: a fore peak
## under an open well, a hold and an engine room under a tween deck, a tank aft that traps
## its air under a store; three watertight walls, two doors the ship shuts, a hatch and a
## hinged door that give way, a manhole left open; a generator, a pump, a funnel and a
## boat. Every corner a number a 32-bit float holds exactly.
func _barge() -> ShipStructure:
	var barge := BoxBarge.new(48.0, 12.0, 8.0, 3.0, 3.0)
	barge.section_length = 2.0
	barge.cell(&"fore_peak", Vector3(16.0, -3.0, -6.0), Vector3(24.0, 2.0, 6.0)).leak_area = 0.0005
	barge.cell(&"hold", Vector3(4.0, -3.0, -6.0), Vector3(16.0, 1.0, 6.0), 0.75)
	var engine_room := barge.cell(&"engine_room", Vector3(-8.0, -3.0, -6.0), Vector3(4.0, 1.0, 6.0))
	engine_room.rooms = [&"engine room"] as Array[StringName]
	barge.cell(&"aft_tank", Vector3(-16.0, -3.0, -6.0), Vector3(-8.0, -1.0, 6.0)).leak_area = 0.001
	barge.cell(&"aft_store", Vector3(-16.0, -1.0, -6.0), Vector3(-8.0, 1.0, 6.0))
	var tween := barge.cell(&"tween", Vector3(-8.0, 1.0, -6.0), Vector3(16.0, 3.0, 6.0))
	tween.rooms = [&"tween deck"] as Array[StringName]
	tween.sideways = 0.5
	var well := barge.cell(&"well", Vector3(16.0, 2.0, -6.0), Vector3(24.0, 3.0, 6.0))
	well.kind = FloodCell.Kind.OPEN_WELL
	well.shipping_edges = PackedVector3Array(
		[Vector3(16.0, 3.0, -6.0), Vector3(24.0, 3.0, -6.0), Vector3(16.0, 3.0, 6.0), Vector3(24.0, 2.75, 6.0)]
	)
	var openings: Array[ShipOpening] = [
		_opening(&"wtd_a", ShipOpening.Kind.WATERTIGHT_DOOR, [&"hold", &"engine_room"],
			Vector3(4.0, -2.0, -2.0), Vector3(0.0, 2.0, 1.0)),
		_opening(&"wtd_b", ShipOpening.Kind.WATERTIGHT_DOOR, [&"hold", &"engine_room"],
			Vector3(4.0, -2.0, 2.0), Vector3(0.0, 2.0, 1.0)),
		_opening(&"manhole", ShipOpening.Kind.HATCH, [&"aft_store", &"aft_tank"],
			Vector3(-12.0, -1.0, 0.0), Vector3(0.5, 0.0, 0.5)),
		_opening(&"engine_stair", ShipOpening.Kind.STAIRWELL, [&"engine_room", &"tween"],
			Vector3(-2.0, 1.0, 3.0), Vector3(1.0, 0.0, 2.0)),
		_opening(&"tween_hatch", ShipOpening.Kind.HATCH, [&"tween", ShipOpening.SKY],
			Vector3(0.0, 3.0, 0.0), Vector3(1.0, 0.0, 1.0)),
		_opening(&"hold_hatch", ShipOpening.Kind.HATCH, [&"tween", &"hold"],
			Vector3(10.0, 1.0, 0.0), Vector3(2.0, 0.0, 2.0)),
		_opening(&"store_door", ShipOpening.Kind.DOOR, [&"aft_store", &"engine_room"],
			Vector3(-8.0, 0.0, 1.0), Vector3(0.0, 2.0, 1.0)),
		_opening(&"peak_hatch", ShipOpening.Kind.HATCH, [&"fore_peak", &"well"],
			Vector3(20.0, 2.0, 0.0), Vector3(0.5, 0.0, 0.5)),
		_opening(&"freeing_port", ShipOpening.Kind.FREEING_PORT, [&"well", ShipOpening.SEA],
			Vector3(20.0, 2.125, 6.0), Vector3(2.0, 0.25, 0.0)),
		_opening(&"store_port", ShipOpening.Kind.PORTHOLE, [&"aft_store", ShipOpening.SEA],
			Vector3(-12.0, 0.25, 6.0), Vector3(0.5, 0.5, 0.0)),
	]
	for door: ShipOpening in openings.slice(0, 2):
		door.shuts_at_hit = true
		door.shut_time = 30.0
		door.leak_head = 2.0
		door.collapse_head = 5.0
		door.leak_area = 0.01
	var hold_hatch := openings[5]
	hold_hatch.starts = ShipOpening.Start.SHUT
	hold_hatch.leak_head = 0.5
	hold_hatch.collapse_head = 1.5
	hold_hatch.leak_area = 0.02
	openings[2].starts = ShipOpening.Start.SHUT
	var store_door := openings[6]
	store_door.starts = ShipOpening.Start.SHUT
	store_door.leak_head = 0.5
	store_door.collapse_head = 2.5
	store_door.leak_area = 0.005
	store_door.opens_toward = &"aft_store"
	var store_port := openings[9]
	store_port.starts = ShipOpening.Start.SHUT
	store_port.collapse_head = 1.0
	barge.openings = openings
	var generator := ShipFitting.new()
	generator.kind = ShipFitting.Kind.GENERATOR
	generator.name = &"generator"
	generator.cell = &"engine_room"
	generator.base = Vector3(-2.0, -3.0, 2.0)
	generator.drowns_at = 0.5
	generator.list_limit_deg = 25.0
	generator.trim_limit_deg = 12.0
	generator.recovers_deg = 3.0
	generator.emergency_minutes = 2.0
	generator.emergency_cells = [&"engine_room"] as Array[StringName]
	var pump := ShipFitting.new()
	pump.kind = ShipFitting.Kind.PUMP
	pump.name = &"pump"
	pump.cell = &"engine_room"
	pump.rate = 0.05
	var funnel := ShipFitting.new()
	funnel.kind = ShipFitting.Kind.FUNNEL
	funnel.name = &"funnel"
	funnel.base = Vector3(-2.0, 3.0, 0.0)
	funnel.list_limit_deg = 20.0
	funnel.trim_limit_deg = 4.0
	barge.lifeboat(1, 15.0)
	barge.fittings.append_array([generator, pump, funnel])
	var structure := barge.structure()
	structure.walls = [
		_wall(&"collision", 16.0, [&"fore_peak", &"hold"], 1.0, 3.0),
		_wall(&"bulkhead_mid", 4.0, [&"hold", &"engine_room"], 2.0, 5.0),
		_wall(&"bulkhead_aft", -8.0, [&"engine_room", &"aft_tank", &"aft_store"], 1.5, 4.0),
	] as Array[ShipWall]
	structure.strength = GirderStrength.new()
	structure.strength.hog = 50e6
	structure.strength.sag = 40e6
	return structure


func _opening(
	opening_name: StringName, kind: ShipOpening.Kind, joins: Array, centre: Vector3, size: Vector3
) -> ShipOpening:
	var made := ShipOpening.new()
	made.name = opening_name
	made.kind = kind
	made.joins.assign(joins)
	made.centre = centre
	made.size = size
	return made


## A watertight wall across the barge at [param at], from her keel to her tween deck.
func _wall(wall_name: StringName, at: float, cells: Array, leak_head: float, collapse_head: float) -> ShipWall:
	var wall := ShipWall.new()
	wall.name = wall_name
	wall.axis = ShipWall.Axis.ACROSS
	wall.at = at
	wall.span = Vector2(-6.0, 6.0)
	wall.bottom = -3.0
	wall.top = 1.0
	wall.leak_head = leak_head
	wall.collapse_head = collapse_head
	wall.leak_area = 0.02
	wall.cells.assign(cells)
	return wall


func _names(names: Array) -> String:
	var texts := PackedStringArray()
	for named: StringName in names:
		texts.append(String(named))
	return ",".join(texts) if not texts.is_empty() else "-"


## Small whole numbers, a digit each.
func _digits(values: PackedByteArray) -> String:
	var text := ""
	for value: int in values:
		text += str(value)
	return text if not text.is_empty() else "-"


func _numbers(values: Variant) -> String:
	var texts := PackedStringArray()
	for value: float in values:
		texts.append(_bits(value))
	return " ".join(texts) if not texts.is_empty() else "-"


## [param value]'s 64 bits, sixteen hexadecimal digits, the sign's first.
func _bits(value: float) -> String:
	var bytes := PackedFloat64Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()
