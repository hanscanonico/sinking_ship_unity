extends SceneTree
## What the Godot game's must-sink rule chooses and its bake makes, for SinkBakeGoldenTests:
## HitMapper, MustSink, SinkBake with BakePiece and HullBreak, and SinkTimeline, on every
## ship and scenario under data/sinking at seed 1701, and the steamer's at two more:
##   "$GODOT" --headless --path ../sinking_ship -s <this file> [-- <run>…]
## A run is its scenario's file name and its seed, "steamer_coast:1701"; with none given,
## every run. The GDScript paths answer, not the extension's.
## Per run it prints how the hit was chosen (choice), the hit, what it did (damage, one
## gash a line, its trace's digest), then the hit's bake made again here (SinkBake.of, as
## the rule bakes it): a running SHA-256 over every state's second and water (mark, every
## MARK steps and at the last), where she first broke, how it ends (outcome, sunk, pieces),
## its events — their count by kind and a digest of them all, the second each cell's lamps
## short (short), and the ones that tell a sinking apart, one a line (told) — the
## timeline's digest over every number it keeps
## (timeline), and the timeline read at SAMPLES seconds along it (sample): the sea, the
## blended quaternion and every cell's head.
## Every number is printed as its 64 bits in hexadecimal: var_to_str writes a 64-bit float
## a 32-bit one holds exactly as that one's short text, and drops the sign of -0.

const SEED := 1701
## The steamer's other seeds.
const MORE: Array[int] = [7, 4242]
const MARK := 200
## How many times along the timeline it is read, evenly, the last at its end or her going.
const SAMPLES := 5
## The events printed one a line: what gives way, falls, parts, goes dark or under.
const TOLD: Array[int] = [
	SinkTimeline.Kind.GONE,
	SinkTimeline.Kind.PLUNGING,
	SinkTimeline.Kind.LURCHED,
	SinkTimeline.Kind.BOATS_USELESS,
	SinkTimeline.Kind.GAVE_WAY,
	SinkTimeline.Kind.FUNNEL_FALLING,
	SinkTimeline.Kind.POWER_LOST,
	SinkTimeline.Kind.LIGHTS_OUT,
	SinkTimeline.Kind.HULL_STRESSED,
	SinkTimeline.Kind.GROUNDED,
	SinkTimeline.Kind.HINGING,
	SinkTimeline.Kind.PARTED,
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
	var runs := PackedStringArray()
	var names := DirAccess.get_files_at("res://data/sinking")
	names.sort()
	for file: String in names:
		if not file.ends_with(".tres"):
			continue
		var scenario := file.trim_suffix(".tres")
		runs.append("%s:%d" % [scenario, SEED])
		if scenario.begins_with("steamer_"):
			for more: int in MORE:
				runs.append("%s:%d" % [scenario, more])
	var only := OS.get_cmdline_user_args()
	for run: String in runs:
		if only.is_empty() or run in only:
			_run(run)
	quit()


func _run(run: String) -> void:
	var scenario_name := run.get_slice(":", 0)
	var match_seed := int(run.get_slice(":", 1))
	var ship := scenario_name.trim_suffix("_coast").trim_suffix("_open_sea")
	var structure: ShipStructure = load("res://data/ships/%s.tres" % ship).structure
	var scenario: SinkScenario = load("res://data/sinking/%s.tres" % scenario_name)
	var began := Time.get_ticks_msec()
	var stream := SeedStreams.derive(match_seed, "sink")
	var choice := MustSink.choose(structure, scenario, stream, _sea)
	var chose := Time.get_ticks_msec() - began
	var origin := PackedStringArray()
	for value: int in choice.timeline.origin:
		origin.append(str(value))
	print("choice %s %d %d %d %d %d %s" % [
		run, choice.draws, choice.thrown, choice.bakes, choice.rung, 1 if choice.sure else 0,
		" ".join(origin)])
	var hit := choice.hit
	print("hit %s %d %s" % [run, hit.side, _numbers([
		hit.moment, hit.start_x, hit.length, hit.depth_start, hit.depth_end, hit.width, hit.bite])])
	var damage := choice.damage
	print("damage %s %s %s %s %s" % [
		run,
		_numbers([damage.from_x, damage.to_x, damage.weakened_to, damage.wave_height, damage.sea_depth]),
		_names(damage.weakened), _names(damage.jammed), _names(damage.left_open)])
	for opening: ShipOpening in damage.openings:
		print("gash %s %s %s %s" % [run, opening.name, ",".join(opening.joins), _numbers([
			opening.centre.x, opening.centre.y, opening.centre.z,
			opening.size.x, opening.size.y, opening.size.z, opening.area])])
	var traced := PackedFloat64Array()
	for point: Vector3 in damage.trace:
		traced.append_array([point.x, point.y, point.z])
	print("trace %s %d %s" % [run, damage.trace.size(), _sha(traced)])
	# The hit's bake, made again as the rule made it: to the scenario's bound, but her sure
	# hit and a given one to the cap.
	var cap := scenario.bake_cap
	if not choice.sure and scenario.explicit_hit == null and scenario.sinks_within > 0.0:
		cap = minf(scenario.sinks_within, scenario.bake_cap)
	began = Time.get_ticks_msec()
	var bake := SinkBake.of(structure, damage, _sea, cap)
	bake.run(1 << 62)
	var baked := Time.get_ticks_msec() - began
	var times := bake.times()
	var digest := PackedByteArray()
	var born := bake.born()
	var broke := -1
	for state in times.size():
		digest = _chained(digest, PackedFloat64Array([times[state], bake.water_held[state]]))
		if broke == -1 and born.size() > 1 and times[state] >= born[1]:
			broke = state
		if state % MARK == 0 or state == times.size() - 1:
			print("mark %s %d %s" % [run, state, digest.hex_encode()])
	var timeline := bake.timeline()
	print("outcome %s %d %d %d %d %d %d %d %s" % [
		run, timeline.end, timeline.steps, timeline.states, timeline.total(), timeline.cells,
		timeline.passages.size(), broke,
		_numbers([cap, timeline.gone_at, timeline.rest, timeline.length(), timeline.bending,
			timeline.bending_x, bake.seconds()])])
	print("sunk %s %s" % [run, _numbers(timeline.sunk)])
	print("pieces %s %s | %s | %s | %s | %s" % [
		run, _numbers(timeline.spans), _whole(timeline.parents), _numbers(timeline.born),
		_whole(timeline.leaves), _whole(timeline.leaf_cells)])
	var kinds := PackedInt32Array()
	kinds.resize(SinkTimeline.Kind.size())
	var said := PackedStringArray()
	for event: SinkTimeline.Event in timeline.events:
		kinds[event.kind] += 1
		if event.kind == SinkTimeline.Kind.SHORTED:
			# Its second is read off her lamps' gaps, which hang at a cell's middle: a sum
			# of 32-bit vectors here, so it is printed apart and not in the digest.
			said.append("%d %s %d" % [event.kind, event.name, event.piece])
			print("short %s %s %s" % [run, event.name, _bits(event.seconds)])
			continue
		said.append("%d %s %s %d" % [
			event.kind, event.name,
			_numbers([event.seconds, event.heel_deg, event.lasts, event.warned]), event.piece])
		if event.kind in TOLD:
			print("told %s %d %s %d %s" % [run, event.kind, event.name if event.name != &"" else &"-",
				event.piece, _numbers([event.seconds, event.heel_deg, event.lasts, event.warned,
					event.along.x, event.along.y])])
	print("events %s %d %s %s" % [run, timeline.events.size(), _whole(kinds), "\n".join(said).sha256_text()])
	var kept := PackedFloat64Array()
	kept.append_array(timeline.times)
	kept.append_array(timeline.seas)
	kept.append_array(timeline.rotations)
	kept.append_array(timeline.heads)
	kept.append_array(timeline.pockets)
	for lit: int in timeline.lits:
		kept.append(lit)
	kept.append_array(timeline.flows)
	print("timeline %s %d %s" % [run, timeline.count(), _sha(kept)])
	var last := timeline.gone_at if timeline.gone_at >= 0.0 else timeline.length()
	for sample in range(1, SAMPLES + 1):
		_sample(run, timeline, last * sample / SAMPLES)
	printerr("%s: chosen in %d ms, baked again in %d ms (%d steps to %.0f s)" % [
		run, chose, baked, timeline.steps, bake.seconds()])


## [param timeline] read at [param seconds]: straight between the kept states either side.
func _sample(run: String, timeline: SinkTimeline, seconds: float) -> void:
	var frame := timeline.frame_at(seconds)
	var next := mini(frame + 1, timeline.count() - 1)
	var span := timeline.times[next] - timeline.times[frame]
	var weight := clampf((seconds - timeline.times[frame]) / span, 0.0, 1.0) if span > 0.0 else 0.0
	var leaves := timeline.leaves.size()
	var poses := PackedFloat64Array()
	for leaf in leaves:
		var a := timeline.sea_of(frame, leaf)
		poses.append(a + (timeline.sea_of(next, leaf) - a) * weight)
		poses.append_array(timeline.blended(frame, next, weight, leaf))
	var heads := PackedFloat64Array()
	for cell in timeline.cells:
		var a := timeline.heads[frame * timeline.cells + cell]
		heads.append(a + (timeline.heads[next * timeline.cells + cell] - a) * weight)
	print("sample %s %s %d | %s | %s" % [run, _bits(seconds), leaves, _numbers(poses), _numbers(heads)])


## The running digest [param digest] with [param numbers] taken in.
func _chained(digest: PackedByteArray, numbers: PackedFloat64Array) -> PackedByteArray:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	if not digest.is_empty():
		context.update(digest)
	context.update(numbers.to_byte_array())
	return context.finish()


## The SHA-256 of [param numbers]' bytes.
func _sha(numbers: PackedFloat64Array) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	if not numbers.is_empty():
		context.update(numbers.to_byte_array())
	return context.finish().hex_encode()


func _names(names: Array) -> String:
	var texts := PackedStringArray()
	for named: StringName in names:
		texts.append(String(named))
	return ",".join(texts) if not texts.is_empty() else "-"


func _whole(values: PackedInt32Array) -> String:
	var texts := PackedStringArray()
	for value: int in values:
		texts.append(str(value))
	return ",".join(texts) if not texts.is_empty() else "-"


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
