extends SceneTree
## What the Godot game answers of every ship's structure, for ShipDataTests, and what an
## iceberg hit drawn from the steamer's open-sea bands is, for IcebergHitTests:
##   "$GODOT" --headless --path ../sinking_ship -s <this file>
## The GDScript paths answer, not the extension's.

const SHIPS: Array[String] = [
	"barque", "ferry", "freighter", "small_titanic", "steamer", "titanic", "trawler", "tug"
]
## How many points are tried in the box round her cells.
const SCATTERED := 300


func _init() -> void:
	HullSection.native_off = true
	for ship: String in SHIPS:
		var structure: ShipStructure = load("res://data/ships/%s.tres" % ship).structure
		var line := "ship %s problems %d length %s mass %s" % [
			ship, structure.problems().size(), var_to_str(structure.length()), var_to_str(structure.total_mass())
		]
		var centre := structure.mass_centre()
		line += " centre %s %s %s" % [var_to_str(centre[0]), var_to_str(centre[1]), var_to_str(centre[2])]
		var volume := 0.0
		for cell: FloodCell in structure.cells:
			volume += cell.volume()
		line += " volume %s breadth" % var_to_str(volume)
		var aft := structure.sections[0].x - structure.sections[0].length * 0.5
		for step in 7:
			var x := aft + structure.length() * (step + 0.5) / 7.0
			for y: float in [structure.waterline_y, lerpf(structure.keel_y, structure.waterline_y, 0.5)]:
				line += " %s" % var_to_str(structure.half_breadth(x, y, 1 if step % 2 == 0 else -1))
		var cells := CellMap.new(structure)
		var box := AABB()
		for index in structure.cells.size():
			var cell := structure.cells[index]
			var one := AABB(cell.low, cell.high - cell.low)
			box = one if index == 0 else box.merge(one)
		var rng := RandomNumberGenerator.new()
		rng.seed = 635
		var found := PackedStringArray()
		var under := 0
		for index in SCATTERED:
			var point := box.position + box.size * Vector3(rng.randf(), rng.randf(), rng.randf())
			found.append(str(cells.cell_at_by_script(point)))
			under += cells.cells_under(point).size()
		line += " under %d cells %s" % [under, ",".join(found)]
		print(line)
	var bands: HitBands = load("res://data/sinking/steamer_open_sea.tres").hit
	for seed_value: int in [1, 2, 3, 1701]:
		var hit := IcebergHit.draw(bands, SeedStreams.derive(seed_value, "sink"))
		print("hit %d %s %d %s %s %s %s %s %s" % [
			seed_value, var_to_str(hit.moment), hit.side, var_to_str(hit.start_x), var_to_str(hit.length),
			var_to_str(hit.depth_start), var_to_str(hit.depth_end), var_to_str(hit.width), var_to_str(hit.bite)
		])
	for bits: int in [0, 1, 2147483648, 4294967295, 1234567890]:
		print("log_even %d %s" % [bits, var_to_str(IcebergHit.log_even(Vector2(0.005, 0.1), bits))])
	var sea := SeaPhysics.load_default()
	print("sea problems %d cargo %s open_well %s" % [
		sea.problems().size(), var_to_str(sea.permeability(FloodCell.Kind.CARGO)),
		var_to_str(sea.permeability(FloodCell.Kind.OPEN_WELL))
	])
	quit()
