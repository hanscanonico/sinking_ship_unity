extends SceneTree
## What the Godot game's MatchSim does in the water, on a second ship, for
## WetMatchGoldenTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## No bots: every seat is handed a frame a tick drawn from a seeded stream, as
## match_sim.gd draws them — every draw taken whatever the match does, so the sim here
## draws the same. The game's extension is off: its GDScript answers.
##
## First, wet brawls: EPISODES matches of TICKS ticks on the trawler, on an authored
## sinking that takes her main deck a metre under and heels her, each begun STEP ticks
## further into it from FIRST: her decks dry and listing in the first, awash in the last.
## Eight seats in two rows about a seeded point of her decks, each with little of its cold
## meter left, so the sea takes whoever swims within the brawl.
##
## Then three scenes on her, level and calm, their seats stood by hand and the first
## tick's buttons given: "buoy", a seat by the lifebuoy hung on her forecastle rail
## pressing Grab, two more swimming off her side; "bonus", a seat pressing Grab by a
## bonus brought aboard at a spot of hers; and "swim", four seats in the sea round her
## with one to four seconds of cold left.
##
## Every event is printed as it comes, and every seat and prop after the ticks told, a
## point's and a speed's components as the 64 bits of the 32-bit floats a Vector3 holds.

const SEED := 2912
const SHIP := "trawler"
const SEATS := 8
const EPISODES := 12
const TICKS := 120
## The tick of her sinking the first brawl starts at, and how many ticks apart the others.
const FIRST := 2400
const STEP := 400
## The ticks of a brawl its seats and props are printed after.
const TOLD: Array[int] = [0, 9, 29, 59, 119]
## The looks the two rows start with: across at each other, along z.
const LOOKS: Array[int] = [16384, 49152]
## The trawler's lifebuoy the buoy scene takes: its index among her props.
const RING := 2


func _init() -> void:
	NativeVersion.expected = "off"
	ContactsNative.off = true
	var rng := RandomNumberGenerator.new()
	rng.seed = SEED
	var spawns := RandomNumberGenerator.new()
	spawns.seed = SEED + 1
	for episode in EPISODES:
		_episode(episode, rng, spawns)
	_buoy(rng)
	_bonus(rng)
	_swim(rng)
	quit()


func _layout() -> ShipLayout:
	return load("res://data/ships/%s.tres" % SHIP)


func _scenario() -> SinkScenario:
	return SimFixtures.scenario([[0.0, 0.0, 0.0, 0.0], [240.0, 2.2, 2.0, 8.0]])


func _episode(episode: int, rng: RandomNumberGenerator, spawns: RandomNumberGenerator) -> void:
	var rules := SimFixtures.rules()
	var layout := _layout()
	var config := MatchConfig.new(episode + 1, SEATS, rules, layout, _scenario())
	var sim := MatchSim.create(config)
	var start := FIRST + episode * STEP
	sim.state.tick = start
	var points := _rows(layout, sim.surfaces, rules, spawns)
	var named := "%d" % episode
	for player: PlayerState in sim.state.seats:
		player.pos = points[player.seat]
		player.surface = sim.surfaces.under(player.pos, rules.step_height)
		player.last_look = LOOKS[player.seat / 4]
		player.facing = InputFrame.yaw_angle(player.last_look)
		player.cold = 1.0 + 0.5 * player.seat
	_spawned(sim, named)
	_play(sim, named, start, TICKS, TOLD, rng, {})


## A seat by the ring hung on her forecastle's port rail pressing Grab, one beside it, and
## two in the sea off that side.
func _buoy(rng: RandomNumberGenerator) -> void:
	var layout := _layout()
	var sim := SimFixtures.sim(4, SimFixtures.calm_until(600.0), layout)
	var ring := layout.props[RING]
	SimFixtures.place(sim, 0, ring.pos + Vector3(0.0, 0.0, 0.6), -90.0)
	SimFixtures.place(sim, 1, ring.pos + Vector3(-1.0, 0.0, 1.9), 180.0)
	SimFixtures.swim(sim, 2, Vector3(9.5, 0.0, -6.0), 90.0)
	SimFixtures.swim(sim, 3, Vector3(6.0, 0.0, -6.0), 90.0)
	sim.state.seats[3].cold = 2.0
	_spawned(sim, "buoy")
	_play(sim, "buoy", 0, 90, [0, 9, 29, 59, 89], rng, {0: InputFrame.GRAB})


## A seat pressing Grab by a Double life brought aboard at the first of her bonus spots a
## body stands clear beside, and one in the sea with a second of cold left.
func _bonus(rng: RandomNumberGenerator) -> void:
	var layout := _layout()
	var kinds: Array[BonusKind] = [SimFixtures.double_life(), SimFixtures.high_jump()]
	var bonus_rules := SimFixtures.bonus_rules(600.0, 45.0, 0.0, 2, kinds)
	var sim := SimFixtures.bonus_sim(bonus_rules, 2, layout)
	var rules := SimFixtures.rules()
	var chosen := -1
	var beside := Vector3.ZERO
	for spot in layout.bonus_spots.size():
		beside = layout.bonus_spots[spot].point - Vector3(0.9, 0.0, 0.0)
		if sim.surfaces.under(beside, rules.step_height) == Surfaces.NONE:
			continue
		var held := sim.surfaces.obstacle_contacts(
			beside, rules.body_radius, rules.body_height, rules.step_height
		)
		if held.is_empty():
			chosen = spot
			break
	print("spot bonus %d" % chosen)
	SimFixtures.bring_aboard(sim, chosen, 0)
	SimFixtures.place(sim, 0, beside, 0.0)
	SimFixtures.swim(sim, 1, Vector3(0.0, 0.0, 8.0), -90.0)
	sim.state.seats[1].cold = 1.0
	_spawned(sim, "bonus")
	_play(sim, "bonus", 0, 60, [0, 9, 29, 59], rng, {0: InputFrame.GRAB})


## Four seats in the sea round her, one to four seconds of cold left.
func _swim(rng: RandomNumberGenerator) -> void:
	var sim := SimFixtures.sim(4, SimFixtures.calm_until(600.0), _layout())
	var places: Array[Vector3] = [
		Vector3(0.0, 0.0, 7.0), Vector3(0.0, 0.0, -7.0), Vector3(16.0, 0.0, 0.0), Vector3(-17.5, 0.0, 0.0)
	]
	for seat in places.size():
		SimFixtures.swim(sim, seat, places[seat], 90.0 * seat)
		sim.state.seats[seat].cold = 1.0 + seat
	_spawned(sim, "swim")
	_play(sim, "swim", 0, 150, [0, 9, 29, 59, 149], rng, {})


## Where each seat of [param sim] starts, the deck under it and where it looks.
func _spawned(sim: MatchSim, named: String) -> void:
	for player: PlayerState in sim.state.seats:
		print(
			"spawn %s %d %s %d %d %d" % [
				named, player.seat, _point(player.pos), player.surface, player.last_look, player.body
			]
		)


## Steps [param sim] [param ticks] ticks from [param start], its seats handed the frames
## [param rng] draws — on the first tick, for the seats of [param first], those buttons
## and no stick instead, the draws taken all the same — telling its events as they come
## and its seats and props after the ticks of [param told].
func _play(
	sim: MatchSim,
	named: String,
	start: int,
	ticks: int,
	told: Array[int],
	rng: RandomNumberGenerator,
	first: Dictionary
) -> void:
	var seats := sim.config.seats
	var moves: Array[Vector2i] = []
	moves.resize(seats)
	var looks := PackedInt32Array()
	for player: PlayerState in sim.state.seats:
		looks.append(player.last_look)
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
			if at == 0 and first.has(seat):
				frames.append(InputFrame.new(seat, tick, Vector2i.ZERO, first[seat], looks[seat]))
			else:
				frames.append(InputFrame.new(seat, tick, moves[seat], buttons, look[seat]))
		for event: SimEvent in sim.step(frames):
			count += 1
			print(
				"event %s %d %d %d %d %d %d %d %d %d %d %d %s" % [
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
					event.bonus,
					event.spot,
					_name(event),
				]
			)
		if at in told:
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
	print(
		"tick %s %d %d %d %d" % [
			named, at, events, state.broken_railings().size(), state.bonuses.size()
		]
	)
	for player: PlayerState in state.seats:
		print(
			"seat %s %d %d %s %s %d %d %d %d %d %d %s %s %s %d %s %d %d" % [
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
				_bits(player.breath),
				player.bonuses.size(),
				player.out_cause,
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
