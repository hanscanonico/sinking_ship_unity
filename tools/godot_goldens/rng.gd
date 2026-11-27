extends SceneTree
func _init() -> void:
	for s in [0, 1, 1701, -5, 9223372036854775807]:
		var r := RandomNumberGenerator.new()
		r.seed = s
		var line := "seed %d state %d randi" % [s, r.state]
		for i in 4:
			line += " %d" % r.randi()
		line += " state %d randf" % r.state
		for i in 4:
			line += " %s" % var_to_str(r.randf())
		line += " ri"
		for b in [[0, 0], [1, 6], [-3, 3], [10, 2], [0, 2147483647], [-2147483648, 2147483647]]:
			line += " %d" % r.randi_range(b[0], b[1])
		line += " rf %s %s" % [var_to_str(r.randf_range(-2.5, 7.25)), var_to_str(r.randf_range(0.0, 1e-3))]
		line += " state %d" % r.state
		print(line)
	for k in ["match", "sink", "bonus", 0, 3, 7]:
		var text := str(1701, ":", k)
		var r2 := RandomNumberGenerator.new()
		r2.seed = text.hash()
		print("hash %s %d seed %d first %d" % [text, text.hash(), r2.seed, r2.randi()])
	print("hash-utf %d" % "é€😀x".hash())
	var r3 := RandomNumberGenerator.new()
	r3.state = 123456789
	print("setstate %d %d %s" % [r3.randi(), r3.state, var_to_str(r3.randf())])
	quit()
