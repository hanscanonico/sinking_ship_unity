extends SceneTree
## What the Godot game's MatchSim does with scripted seats, for MatchSimGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## No bots: every seat is handed a frame a tick drawn from a seeded stream — a walk, a
## look, a shove tapped or held, a brace, now and then a jump or a grab — every draw taken
## whatever the match does, so the sim here draws the same.
##
## First, short brawls: EPISODES matches of TICKS ticks on the steamer, on an authored
## sinking that settles, trims and heels her, each begun APART ticks further into it. Its
## eight seats are stood in two rows of four facing each other, a shove's reach apart, about
## a seeded point of her decks where all eight stand clear — drawn from a stream of its own
## and printed. Every event is printed as it comes, and every seat and prop after the ticks
## of TOLD, a point's and a speed's components as the 64 bits of the 32-bit floats a
## Vector3 holds.
##
## Then one match as MatchSim.create makes it — the default match's data on seed SEED, its
## sinking the physics', its spawns the match stream's — played MATCH_TICKS ticks the same
## way: its hit as the transcript tells it, its spawns and the look each starts with, its
## events, and its seats and props every MATCH_EVERY ticks. The game's extension is off: its
## GDScript answers.

const SEED := 1701
const EPISODES := 24
const TICKS := 90
const SEATS := 8
## How many ticks apart episodes start in her sinking.
const APART := 300
const SHIP := "steamer"
## The ticks of an episode its seats and props are printed after.
const TOLD: Array[int] = [0, 9, 29, 59, 89]
const MATCH_TICKS := 750
const MATCH_EVERY := 150
## The looks the two rows start with: across at each other, along z.
const LOOKS: Array[int] = [16384, 49152]


func _init() -> void:
	NativeVersion.expected = "off"
	ContactsNative.off = true
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	var spawns := RandomNumberGenerator.new()
	spawns.seed = SEED + 1
	for episode in EPISODES:
		_episode(episode, rng, spawns)
	_match(rng)
	quit()


func _scenario() -> SinkScenario:
	var made := SinkScenario.new()
	var keyframes: Array[SinkKeyframe] = []
	for row: Array in [[0.0, 0.0, 0.0, 0.0], [240.0, 3.25, 3.0, 12.0]]:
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
	var config := MatchConfig.new(episode + 1, SEATS, rules, layout, _scenario())
	var sim := MatchSim.create(config)
	var start := episode * APART
	sim.state.tick = start
	var points := _rows(layout, sim.surfaces, rules, spawns)
	var looks := PackedInt32Array()
	for player: PlayerState in sim.state.seats:
		player.pos = points[player.seat]
		player.surface = sim.surfaces.under(player.pos, rules.step_height)
		player.last_look = LOOKS[player.seat / 4]
		player.facing = InputFrame.yaw_angle(player.last_look)
		looks.append(player.last_look)
		print("spawn %d %d %s %d" % [episode, player.seat, _point(player.pos), player.surface])
	_play(sim, "%d" % episode, start, TICKS, TOLD, 0, rng, looks)


## The default match on SEED as MatchSim.create makes it, played MATCH_TICKS ticks.
func _match(rng: RandomNumberGenerator) -> void:
	var config := MatchConfig.from_rules(load("res://data/match/default.tres"), SEED, SEATS)
	var sim := MatchSim.create(config)
	var told := MatchTranscript.new()
	told.hit(sim.schedule)
	for line: String in told.text().strip_edges().split("\n"):
		print("told %s" % line)
	var looks := PackedInt32Array()
	for player: PlayerState in sim.state.seats:
		looks.append(player.last_look)
		print(
			"spawn match %d %s %d %d" % [
				player.seat, _point(player.pos), player.surface, player.last_look
			]
		)
	_play(sim, "match", 0, MATCH_TICKS, [], MATCH_EVERY, rng, looks)


## Steps [param sim] [param ticks] ticks from [param start], its seats handed the frames
## [param rng] draws, telling its events as they come and its seats and props after the
## ticks of [param told], or every [param every] ticks.
func _play(
	sim: MatchSim,
	named: String,
	start: int,
	ticks: int,
	told: Array[int],
	every: int,
	rng: RandomNumberGenerator,
	looks: PackedInt32Array
) -> void:
	var seats := sim.config.seats
	var moves: Array[Vector2i] = []
	moves.resize(seats)
	var look := looks.duplicate()
	var shove_until := PackedInt32Array()
	shove_until.resize(seats)
	var brace := PackedByteArray()
	brace.resize(seats)
	var count := 0
	for at in ticks:
		var tick := start + at
		var frames: Array[InputFrame] = []
		for seat in seats:
			if at % 8 == 0:
				if rng.randi_range(0, 7) == 0:
					moves[seat] = Vector2i.ZERO
				else:
					moves[seat] = InputFrame.clamp_axes(
						Vector2i(rng.randi_range(-127, 127), rng.randi_range(-127, 127))
					)
				if rng.randi_range(0, 1) == 0:
					look[seat] = posmod(looks[seat] + rng.randi_range(-4096, 4096), 65536)
				else:
					look[seat] = rng.randi_range(0, 65535)
				var held := rng.randi_range(1, 20)
				shove_until[seat] = at + held if rng.randi_range(0, 1) == 0 else at
				brace[seat] = 1 if rng.randi_range(0, 9) == 0 else 0
			var buttons := 0
			if at < shove_until[seat]:
				buttons |= InputFrame.SHOVE
			if brace[seat] == 1:
				buttons |= InputFrame.BRACE
			if rng.randi_range(0, 39) == 0:
				buttons |= InputFrame.JUMP
			if rng.randi_range(0, 29) == 0:
				buttons |= InputFrame.GRAB
			frames.append(InputFrame.new(seat, tick, moves[seat], buttons, look[seat]))
		for event: SimEvent in sim.step(frames):
			count += 1
			print(
				"event %s %d %d %d %d %d %d %d %d %d %s" % [
					named,
					at,
					event.kind,
					event.seat,
					event.target,
					event.prop,
					event.railing,
					event.credit,
					event.place,
					event.cause,
					_name(event),
				]
			)
		if at in told or (every > 0 and (at + 1) % every == 0):
			_tell(named, at, sim.state, count)


## The name an event carries — a cell's, a platform's — or "-" for none.
func _name(event: SimEvent) -> String:
	if not event.cell.is_empty():
		return String(event.cell)
	return String(event.platform) if not event.platform.is_empty() else "-"


## Eight points in two rows of four, the rows a shove's reach apart across z, about a
## seeded point of her decks where a body stands clear of everything at every one of them:
## each component a number a 32-bit float holds; the fortieth try as it is.
func _rows(
	layout: ShipLayout, surfaces: Surfaces, rules: BrawlRules, rng: RandomNumberGenerator
) -> Array[Vector3]:
	var points: Array[Vector3] = []
	for attempt in 40:
		var platform := layout.platforms[rng.randi_range(0, layout.platforms.size() - 1)]
		var centre := Vector3(
			platform.area.position.x + rng.randi_range(0, int(platform.area.size.x * 32.0)) / 32.0,
			platform.height,
			platform.area.position.y + rng.randi_range(0, int(platform.area.size.y * 32.0)) / 32.0
		)
		points.clear()
		var clear := true
		for seat in SEATS:
			var along := (seat % 4 - 1.5) * 1.0
			var across := -0.5625 if seat < 4 else 0.5625
			var point := centre + Vector3(along, 0.0, across)
			points.append(point)
			if surfaces.under(point, rules.step_height) == Surfaces.NONE:
				clear = false
				continue
			var held := surfaces.obstacle_contacts(
				point, rules.body_radius, rules.body_height, rules.step_height
			)
			clear = clear and held.is_empty()
		if clear:
			break
	return points


func _tell(named: String, at: int, state: MatchState, events: int) -> void:
	print("tick %s %d %d %d" % [named, at, events, state.broken_railings().size()])
	for player: PlayerState in state.seats:
		print(
			"seat %s %d %d %s %s %d %d %d %d %d %d %s %s %s %d" % [
				named,
				at,
				player.seat,
				_point(player.pos),
				_point(player.vel),
				player.body,
				player.surface,
				player.stagger_ticks,
				player.action,
				player.hitstop,
				player.charge,
				_bits(player.stamina),
				_bits(player.cold),
				_bits(player.fall_from),
				player.shoves,
			]
		)
	for prop: PropState in state.props:
		print(
			"prop %s %d %d %s %s %d %d %d" % [
				named,
				at,
				prop.prop,
				_point(prop.pos),
				_point(prop.vel),
				prop.body,
				prop.surface,
				prop.holder,
			]
		)


## A vector's three components, each the 64 bits of the 32-bit float it is held as.
func _point(point: Vector3) -> String:
	return "%s %s %s" % [_bits(point.x), _bits(point.y), _bits(point.z)]


## [param value]'s 64 bits, sixteen hexadecimal digits, the sign's first.
func _bits(value: float) -> String:
	var bytes := PackedFloat64Array([value]).to_byte_array()
	bytes.reverse()
	return bytes.hex_encode()
