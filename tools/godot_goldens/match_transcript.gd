extends SceneTree
## The Godot game's `make match` with its extension off, for comparing transcripts with
## this repository's `make match` — the game's own target has no switch for that:
##   "$GODOT" --headless --path ../sinking_ship -s <this file> -- --seed=1701 [--ship=…]
## The arguments are run_match.gd's, and so is everything printed: this only turns the
## native paths off first, so that the GDScript the port translates is what plays.
## --trace=FILE also writes one line per tick there: the tick, the running digest after
## it and every seat's frame of the tick before (walk x,y, buttons, look), as this repository's `make match TRACE=FILE` writes it — the first
## line the two files differ on is the first tick the two matches do.

const RunMatch := preload("res://tools/run_match.gd")


func _init() -> void:
	NativeVersion.expected = "off"
	ContactsNative.off = true
	var trace := ""
	var passed := PackedStringArray()
	for argument: String in OS.get_cmdline_user_args():
		if argument.begins_with("--trace="):
			trace = argument.trim_prefix("--trace=")
		else:
			passed.append(argument)
	var args := MatchArgs.parse(passed)
	var config: MatchConfig = RunMatch.chosen_config(args)
	if config == null:
		quit(1)
		return
	var host: MatchHost = RunMatch.served(config)
	if trace.is_empty():
		printraw(RunMatch.transcript(host, Ticks.from_seconds(args.seconds)))
		quit()
		return
	var told := MatchTranscript.new()
	told.hit(host.runner.sim.schedule)
	told.goal(host.runner.sim.config)
	told.bonuses(host.runner.sim.config)
	var file := FileAccess.open(trace, FileAccess.WRITE)
	var max_ticks := Ticks.from_seconds(args.seconds)
	while not host.is_over() and host.tick() < max_ticks:
		told.add(host.step())
		var line := "%d %s" % [host.tick(), host.runner.digest.hex().substr(0, 16)]
		for seat in config.seats:
			var frame := host.runner.input_log.frame(host.tick() - 1, seat)
			line += " %d,%d,%d,%d" % [frame.move.x, frame.move.y, frame.buttons, frame.look_yaw]
		file.store_string(line + "\n")
	file.close()
	told.finish(host.runner)
	printraw(told.text())
	quit()
