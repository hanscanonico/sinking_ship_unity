extends SceneTree
## What the Godot game's Movement and Hazards do to bodies and props, for MovementGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## Short episodes on the steamer, each a world made anew as MatchSim makes its own — her
## Surfaces, Faces, Pieces, Currents, Hazards, Falls and Movement — on an authored sinking
## that heels her to 30° and trims her 6° as it sinks her 2 m over ten minutes, so the later
## an episode starts the steeper she lies. Eight seats start on seeded points of her decks
## clear of everything — drawn from a stream of their own and printed, so that a point just
## touching a wall, which the sim's 64 bits may tell another way, takes no draw from the
## inputs' — and every tick each is handed seeded input as a match's seats are —
## a walk, a brace, now and then a jump, now and then a knock as a shove's — and the tick
## runs as MatchSim runs it without its shoves and its water rules: honour, face, forces,
## move, ground, the hazards' step, unface. Every seat and every prop is printed after the
## first tick, the tenth, the thirtieth and the last, a point's and a speed's components as
## the 64 bits of the 32-bit floats a Vector3 holds. The game's extension is off: its
## GDScript answers.

const SEED := 20
const EPISODES := 40
const TICKS := 60
const SEATS := 8
## How many ticks apart episodes start in her sinking.
const APART := 450
const SHIP := "steamer"
## The ticks of an episode its seats and props are printed after.
const TOLD: Array[int] = [0, 9, 29, 59]


func _init() -> void:
	NativeVersion.expected = "off"
	ContactsNative.off = true
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	var spawns := RandomNumberGenerator.new()
	spawns.seed = SEED + 1
	for episode in EPISODES:
		_episode(episode, rng, spawns)
	quit()


func _scenario() -> SinkScenario:
	var made := SinkScenario.new()
	var keyframes: Array[SinkKeyframe] = []
	for row: Array in [[0.0, 0.0, 0.0, 0.0], [600.0, 2.0, 6.0, 30.0]]:
		var keyframe := SinkKeyframe.new()
		keyframe.at = row[0]
		keyframe.sink = row[1]
		keyframe.trim_deg = row[2]
		keyframe.heel_deg = row[3]
		keyframes.append(keyframe)
	made.keyframes = keyframes
	return made


func _episode(episode: int, rng: RandomNumberGenerator, spawns: RandomNumberGenerator) -> void:
	var rules: BrawlRules = load("res://data/rules/brawl.tres")
	var layout: ShipLayout = load("res://data/ships/%s.tres" % SHIP)
	var config := MatchConfig.new(1, SEATS, rules, layout, _scenario())
	var schedule := config.schedule()
	var stock := config.shapes()
	var surfaces := Surfaces.new(layout, null, ShapeStock.deck_of(stock, layout))
	var turns := SeaPhysics.load_default().capsized_movement
	var faces := Faces.new(layout, surfaces, rules.brace_holds_to, turns, stock)
	var pieces := Pieces.new(layout, schedule, faces, rules.brace_holds_to, turns, stock)
	var currents := Currents.of_piece(config, schedule, 0)
	var hazards := Hazards.new(config, surfaces, 0, pieces, currents)
	var falls := Falls.of_piece(config, schedule, 0, currents)
	var movement := Movement.new(rules, faces, hazards, 0, currents, falls)
	var state := MatchState.new()
	state.match_seed = 1
	state.rng = SeedStreams.derive(1, "match")
	state.phase = MatchState.Phase.LIVE
	state.props = PropState.from_layout(layout)
	state.railing_hp.resize(layout.railings.size())
	state.railing_hp.fill(rules.railing_hp)
	state.up.resize(pieces.count())
	for piece in range(1, state.up.size()):
		state.up[piece] = -1
	var start := episode * APART
	pieces.honour(0, schedule.pose_at(start), state.broken_railings(), state.props)
	var rules_by_seat: Array[SeatRules] = []
	for seat in SEATS:
		var player := PlayerState.new(seat)
		player.pos = _clear_point(layout, surfaces, rules, spawns)
		player.surface = surfaces.under(player.pos, rules.step_height)
		print("spawn %d %d %s %d" % [episode, seat, _point(player.pos), player.surface])
		player.stamina = rules.stamina_max
		player.cold = rules.cold_meter
		player.breath = rules.breath_meter
		state.seats.append(player)
		rules_by_seat.append(SeatRules.of(rules, null))
	var stagger := Ticks.from_seconds(rules.stagger)
	var count := 0
	for at in TICKS:
		var tick := start + at
		var events: Array[SimEvent] = []
		var pose := schedule.pose_at(tick)
		pieces.honour(0, pose, state.broken_railings(), state.props)
		var framed := movement.face(state, pose.of_piece(0), tick, events)
		for player: PlayerState in state.seats:
			if at % 8 == 0:
				if rng.randi_range(0, 7) == 0:
					player.last_move = Vector2i.ZERO
				else:
					player.last_move = InputFrame.clamp_axes(
						Vector2i(rng.randi_range(-127, 127), rng.randi_range(-127, 127)))
				player.bracing = rng.randi_range(0, 9) == 0
			if rng.randi_range(0, 39) == 0 and not player.is_frozen() and not player.is_staggered():
				if movement.can_leap(player, framed):
					movement.leap(player, framed, rules.jump_height)
			if rng.randi_range(0, 59) == 0:
				var angle := rng.randi_range(0, 255) / 256.0 * TAU
				player.vel = Vector3(
					cos(angle) * rules.knockback, player.vel.y, sin(angle) * rules.knockback)
				player.stagger_ticks = stagger
		movement.forces(state.seats, framed, rules_by_seat)
		var feet_before := movement.move(state, state.seats, framed, tick, events)
		movement.ground(state.seats, tick, events, feet_before)
		hazards.step(state, pose, tick, events)
		movement.unface(state)
		count += events.size()
		if at in TOLD:
			_tell(episode, at, state, count)


## A seeded point on one of her decks where a body stands clear of everything, each
## component a number a 32-bit float holds; the twentieth try as it is.
func _clear_point(
	layout: ShipLayout, surfaces: Surfaces, rules: BrawlRules, rng: RandomNumberGenerator
) -> Vector3:
	var point := Vector3.ZERO
	for attempt in 20:
		var platform := layout.platforms[rng.randi_range(0, layout.platforms.size() - 1)]
		point = Vector3(
			platform.area.position.x + rng.randi_range(0, int(platform.area.size.x * 32.0)) / 32.0,
			platform.height,
			platform.area.position.y + rng.randi_range(0, int(platform.area.size.y * 32.0)) / 32.0)
		if surfaces.under(point, rules.step_height) == Surfaces.NONE:
			continue
		var held := surfaces.obstacle_contacts(
			point, rules.body_radius, rules.body_height, rules.step_height)
		if held.is_empty():
			break
	return point


func _tell(episode: int, at: int, state: MatchState, events: int) -> void:
	print("tick %d %d %d %d" % [episode, at, events, state.broken_railings().size()])
	for player: PlayerState in state.seats:
		print("seat %d %d %d %s %s %d %d %d %s" % [
			episode, at, player.seat, _point(player.pos), _point(player.vel), player.body,
			player.surface, player.stagger_ticks, _bits(player.fall_from)])
	for prop: PropState in state.props:
		print("prop %d %d %d %s %s %d %d" % [
			episode, at, prop.prop, _point(prop.pos), _point(prop.vel), prop.body, prop.surface])


## A vector's three components, each the 64 bits of the 32-bit float it is held as.
func _point(point: Vector3) -> String:
	return "%s %s %s" % [_bits(point.x), _bits(point.y), _bits(point.z)]


## [param value]'s 64 bits, sixteen hexadecimal digits, the sign's first.
func _bits(value: float) -> String:
	var bytes := PackedFloat64Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()
