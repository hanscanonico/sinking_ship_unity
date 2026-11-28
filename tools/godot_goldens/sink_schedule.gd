extends SceneTree
## What the Godot game's SinkSchedule answers over a baked timeline, and what reads its
## poses, for SinkScheduleGoldenTests: ShipPose, WaterFronts, Currents, AirVents, and the
## water questions of Surfaces:
##   "$GODOT" --headless --path ../sinking_ship -s <this file> [-- <run>…]
## A run is its scenario's file name and its seed, "steamer_coast:1701"; with none given,
## every run. Per run: her ticks (run), her pieces, what her funnels' falls place (placed),
## a digest of everything the sinking announces on every tick (events), where each cell's
## first water runs (front), then at TICKS ticks from before the hit to past her end her
## pose — its transform, leans, phase and what has happened to her — every cell's water,
## pocket and light, her doors, a digest of her flows, where her fronts have reached, each
## piece's own pose, and at POINTS seeded points the water there, whether it is wet and the
## current; which decks are flooded, the ways out of the sea, what pours and where each
## cell's air goes out. A point is printed as the 32 bits of each component, every other
## number as its 64 bits. The GDScript paths answer, not the extension's.

const RUNS: Array[String] = [
	"steamer_open_sea:1701", "steamer_coast:1701", "freighter_coast:1701", "titanic_open_sea:1701",
]
const TICKS := 10
const POINTS := 12
const POINT_SEED := 31
## How many of her surfaces are asked whether they are flooded.
const SURFACES := 60

var _sea: SeaPhysics


func _init() -> void:
	NativeVersion.expected = "off"
	HullSection.native_off = true
	ShipMotion.native_off = true
	HullGirder.native_off = true
	LevelHull.native_off = true
	_sea = SeaPhysics.load_default()
	var only := OS.get_cmdline_user_args()
	for run: String in RUNS:
		if only.is_empty() or run in only:
			_run(run)
	quit()


func _run(run: String) -> void:
	var scenario_name := run.get_slice(":", 0)
	var match_seed := int(run.get_slice(":", 1))
	var ship := scenario_name.trim_suffix("_coast").trim_suffix("_open_sea")
	var layout: ShipLayout = load("res://data/ships/%s.tres" % ship)
	var structure := layout.structure
	var scenario: SinkScenario = load("res://data/sinking/%s.tres" % scenario_name)
	var rules: BrawlRules = load("res://data/rules/brawl.tres")
	var schedule := SinkSchedule.new(
		scenario, layout.freeboard, SeedStreams.derive(match_seed, "sink"), structure, _sea)
	schedule.place_falls(layout, rules.railing_height)
	var timeline := schedule.timeline()
	var hit := schedule.hit_tick()
	var end := schedule.end_tick()
	print("run %s %d %d %d %d %d %d %d" % [
		run, hit, end, schedule.gone_tick(), schedule.plunge_tick(), schedule.piece_count(), timeline.count(),
		1 if timeline.is_whole() else 0])
	for piece in schedule.piece_count():
		var span := schedule.span_of(piece)
		print("piece %s %d %s %d %d %d" % [
			run, piece, _numbers([span.x, span.y]), schedule.parent_of(piece), schedule.piece_gone_tick(piece),
			schedule.structure_of(piece).cells.size()])
	for scheduled: SinkSchedule.Scheduled in schedule.scheduled():
		print("placed %s %d %s %d %d %d" % [
			run, scheduled.event.kind, _word(scheduled.event.platform), scheduled.event.railing, scheduled.at,
			scheduled.warned_at])
	var told := PackedStringArray()
	for tick in end + 90:
		for event: SimEvent in schedule.events_at(tick):
			told.append("%d %d %s %s" % [tick, event.kind, event.cell, _bits(event.heel_deg)])
	print("events %s %d %s" % [run, told.size(), "|".join(told).sha256_text()])
	var fronts := schedule.water_fronts()
	if fronts != null:
		for cell: int in fronts.spreading_cells():
			var span := fronts.span_of(cell)
			var of := fronts.of_cell(cell)
			var rect := fronts.rect_of(of.x)
			print("front %s %d %d %d %s" % [
				run, cell, of.x, of.y, _numbers([span.x, span.y, rect.x, rect.y, rect.z, rect.w])])
	var surfaces := Surfaces.new(layout)
	var more: Array[ShipOpening] = []
	more.append_array(schedule.damage().openings)
	more.append_array(schedule.failing())
	var currents := Currents.new(rules, structure, more, _sea.gravity)
	var vents := AirVents.new(structure, schedule.passages(), schedule.failing())
	var box := layout.platforms[0].area
	var low := INF
	var high := -INF
	for platform: ShipPlatform in layout.platforms:
		box = box.merge(platform.area)
		low = minf(low, platform.height)
		high = maxf(high, platform.height)
	var rng := RandomNumberGenerator.new()
	rng.seed = POINT_SEED
	var ticks := PackedInt32Array([0, hit, hit + 1])
	for at in range(1, TICKS + 1):
		ticks.append(hit + (end - hit) * at / TICKS)
	ticks.append(end + 60)
	for tick: int in ticks:
		var pose := schedule.pose_at(tick)
		_pose(run, tick, schedule, pose)
		for at in POINTS:
			var point := Vector3(
				box.position.x + rng.randi_range(-64, int(box.size.x * 32.0) + 64) / 32.0,
				low + rng.randi_range(-32, int((high - low) * 32.0) + 64) / 32.0,
				box.position.y + rng.randi_range(-64, int(box.size.y * 32.0) + 64) / 32.0)
			_water(run, tick, pose, surfaces, currents, rules, point)
		surfaces.honour(pose)
		var flooded := ""
		for surface in mini(surfaces.count(), SURFACES):
			flooded += "1" if surfaces.flooded(surface, pose) else "0"
		print("decks %s %d %d %d %d %s" % [
			run, tick, surfaces.highest_platform(pose), 1 if surfaces.sunk(pose, 0.5) else 0,
			Faces.up_after(pose, Faces.Up.DECK, rules.brace_holds_to), flooded])
		var pours := PackedStringArray()
		for pour: Currents.Pour in currents.pours(pose):
			pours.append("%s %s %d" % [pour.opening.name, _numbers([pour.flow, pour.speed]), pour.lower])
		print("pours %s %d %d %s" % [run, tick, pours.size(), " ".join(pours)])
		var ways := PackedStringArray()
		for cell in structure.cells.size():
			ways.append(str(vents.way_out(cell, pose)))
		print("vents %s %d %s" % [run, tick, ",".join(ways)])


func _pose(run: String, tick: int, schedule: SinkSchedule, pose: ShipPose) -> void:
	var standing := PackedStringArray()
	for piece: int in pose.standing:
		standing.append(str(piece))
	print("pose %s %d %s %s %s %s %s %d %d %s %s %s" % [
		run, tick, _numbers([pose.sink, pose.trim_deg, pose.heel_deg]), _transform(pose.transform),
		_numbers([pose.lurch_warning, pose.lurch, pose.slope_deg(), pose.highest_water(), schedule.physics_at(tick)]),
		_word(schedule.phase_at(tick)), ",".join(standing), pose.falls.size(), pose.felled.size(),
		_names(pose.collapsed), _names(pose.collapsing), _ints(pose.broken_railings)])
	print("levels %s %d %s" % [run, tick, _numbers(pose.levels)])
	print("pockets %s %d %s" % [run, tick, _numbers(pose.pockets)])
	var lit := ""
	for light: int in pose.lit:
		lit += str(light)
	print("lit %s %d %s" % [run, tick, lit if not lit.is_empty() else "-"])
	var doors := PackedStringArray()
	for door: StringName in pose.doors_shut:
		doors.append("%s=%s" % [door, _bits(pose.doors_shut[door])])
	var opened := PackedStringArray()
	for named: StringName in pose.opened:
		opened.append("%s=%d" % [named, pose.opened[named]])
	print("doors %s %d %s %s" % [
		run, tick, ",".join(doors) if not doors.is_empty() else "-",
		",".join(opened) if not opened.is_empty() else "-"])
	print("flows %s %d %d %s" % [run, tick, pose.flows.size(), _sha(pose.flows)])
	var spreading := ""
	for share: int in pose.spreading:
		spreading += str(share)
	print("reached %s %d %s %s %s" % [
		run, tick, spreading if not spreading.is_empty() else "-", _ints(pose.spread_cells), _numbers(pose.reaches)])
	for piece in pose.pieces.size():
		var own := pose.pieces[piece]
		print("piecepose %s %d %d %s %s %d %s" % [
			run, tick, piece, _numbers([own.sink, own.trim_deg, own.heel_deg]), _transform(own.transform),
			own.levels.size(), _numbers([own.levels[0], own.levels[own.levels.size() - 1], own.highest_water()])])


func _water(
	run: String, tick: int, pose: ShipPose, surfaces: Surfaces, currents: Currents, rules: BrawlRules, point: Vector3
) -> void:
	var current := currents.at(pose, point)
	var words := PackedStringArray([
		"water", run, str(tick), _point(point),
		_numbers([
			pose.world_height(point), pose.water_level(point), pose.water_height(point), pose.above_water(point),
			pose.above_water_held(point), current.x, current.y]),
		"1" if pose.in_pocket(point) else "0", str(pose.cell_at(point)), str(pose.lit_at(point)),
		"1" if surfaces.wet(point, pose) else "0",
	])
	var climb := surfaces.nearest_climb(point, pose, rules, 8.0, rules.climb_reach)
	if climb == null:
		words.append("-")
	else:
		words.append("%d %s" % [climb.surface, _numbers([
			climb.stand.x, climb.stand.y, climb.stand.z, climb.aim.x, climb.aim.y, climb.aim.z])])
	print(" ".join(words))


## A transform's basis, its x, y and z columns, then its origin: twelve numbers.
func _transform(transform: Transform3D) -> String:
	var basis := transform.basis
	return _numbers([
		basis.x.x, basis.x.y, basis.x.z, basis.y.x, basis.y.y, basis.y.z, basis.z.x, basis.z.y, basis.z.z,
		transform.origin.x, transform.origin.y, transform.origin.z])


## A name as one word.
func _word(named: String) -> String:
	return named.replace(" ", "_") if not named.is_empty() else "-"


func _names(names: Array) -> String:
	var texts := PackedStringArray()
	for named: StringName in names:
		texts.append(_word(named))
	return ",".join(texts) if not texts.is_empty() else "-"


func _ints(values: PackedInt32Array) -> String:
	var texts := PackedStringArray()
	for value: int in values:
		texts.append(str(value))
	return ",".join(texts) if not texts.is_empty() else "-"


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
	return " ".join(texts) if not texts.is_empty() else "-"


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
