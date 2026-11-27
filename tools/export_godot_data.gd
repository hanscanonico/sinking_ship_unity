extends SceneTree
## Writes every .tres under a folder of the Godot game as JSON, mirroring its folders:
##
##   "$GODOT" --headless --path ../sinking_ship -s <this file> -- <source> <out> [options]
##
## <source> is the folder to read (res://data, res://tests/fixtures) and <out> the folder
## to write (`make export-data` writes Data from res://data, `make export-fixtures`
## sim/Core.Tests/Fixtures from res://tests/fixtures). The Godot repo is read, never
## written. Options, each any number of times:
##
##   skip=ships/steamer_weak.tres   a file, or with a trailing / a folder, under <source>
##                                  that is not written
##   part=ships:structure           of each file under <source>/ships only the resource
##                                  its property "structure" holds is written, as
##                                  ships/NAME.structure.json
##
## Generic over resources:
## an object per resource, "class" (its script's class_name) first and then every stored
## script property in the order the script declares it, defaults included, so a loader
## can refuse a file with a field missing. A sub-resource is written inline where it is
## used; a resource with a file of its own as {"external": path} — the path of its JSON
## under the folder written for one under <source>, else its res:// path.
##
## Numbers: a 64-bit float (a GDScript float) at full precision; a 32-bit one (a vector's
## component, a PackedFloat32Array's) as the shortest text that reads back to the same
## 32-bit float, 0.1 and not 0.10000000149011612, which the sim's reader rounds back to
## that float (DataReader). Each is read back here and checked. A
## float that is no number is the string "nan", "inf" or "-inf". An enum is its number.
## Vector2 [x, y], Vector3 [x, y, z], Rect2 [x, y, width, height], Color [r, g, b, a];
## a Dictionary an array of [key, value] pairs, in its order.
##
## After each file it prints the sizes of the arrays of its root and of the resources
## straight under it, which the sim's tests hold the loaded data to.

const INDENT := "  "

## The folder read, with no trailing slash.
var _source := ""
var _problems := PackedStringArray()
## The resources being written, outermost first: one inside itself would never end.
var _stack: Array[Resource] = []


func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 2:
		printerr("export: give the folder to read and the folder to write, after --")
		quit(1)
		return
	_source = args[0].trim_suffix("/")
	var out := args[1].replace("\\", "/").trim_suffix("/")
	var skipped := PackedStringArray()
	## A folder under the source, with its trailing slash, to the property written of its files.
	var parts: Dictionary[String, String] = {}
	for option: String in args.slice(2):
		if option.begins_with("skip="):
			skipped.append(option.trim_prefix("skip="))
		elif option.begins_with("part=") and option.count(":") == 1:
			var named := option.trim_prefix("part=").split(":")
			parts[named[0].trim_suffix("/") + "/"] = named[1]
		else:
			_problems.append("%s is no option" % option)
	if _float32("0.1", Vector2(0.1, 0.0).x) != "0.1":
		_problems.append("a 32-bit 0.1 is not written as 0.1")
	var files := _files(_source)
	files.sort()
	for path: String in files:
		var under := path.trim_prefix(_source + "/")
		if _skipped(under, skipped):
			continue
		var resource: Resource = load(path)
		if resource == null:
			_problems.append("%s: cannot be loaded" % path)
			continue
		var relative := under.trim_suffix(".tres") + ".json"
		for folder: String in parts:
			if not under.begins_with(folder):
				continue
			var part: Variant = resource.get(parts[folder])
			if not part is Resource:
				_problems.append("%s: no resource in its %s" % [path, parts[folder]])
				part = null
			resource = part
			relative = "%s.%s.json" % [under.trim_suffix(".tres"), parts[folder]]
		if resource == null:
			continue
		var text := _resource(resource, 0, relative) + "
"
		var target := "%s/%s" % [out, relative]
		DirAccess.make_dir_recursive_absolute(target.get_base_dir())
		var file := FileAccess.open(target, FileAccess.WRITE)
		if file == null:
			_problems.append("%s: cannot be written" % target)
			continue
		file.store_string(text)
		file.close()
		print("%s %d bytes%s" % [relative, text.to_utf8_buffer().size(), _sizes(resource)])
	for problem: String in _problems:
		printerr("export: %s" % problem)
	print("export: %s" % ("PASS" if _problems.is_empty() else "FAIL"))
	quit(0 if _problems.is_empty() else 1)


## Whether the file at [param under] the source is one of [param skipped], or in a folder of them.
func _skipped(under: String, skipped: PackedStringArray) -> bool:
	for skip: String in skipped:
		if under == skip or (skip.ends_with("/") and under.begins_with(skip)):
			return true
	return false


## Every .tres under [param folder], by path.
func _files(folder: String) -> PackedStringArray:
	var found := PackedStringArray()
	for name: String in DirAccess.get_files_at(folder):
		if name.ends_with(".tres"):
			found.append("%s/%s" % [folder, name])
	for name: String in DirAccess.get_directories_at(folder):
		found.append_array(_files("%s/%s" % [folder, name]))
	return found


## The stored script properties of [param resource], in the order they are declared.
func _stored(resource: Resource) -> PackedStringArray:
	var names := PackedStringArray()
	var wanted := PROPERTY_USAGE_STORAGE | PROPERTY_USAGE_SCRIPT_VARIABLE
	for property: Dictionary in resource.get_property_list():
		if (property.usage & wanted) == wanted:
			names.append(property.name)
	return names


## " root.array=size …" for the arrays of [param resource] and of the resources
## straight under it.
func _sizes(resource: Resource) -> String:
	var told := ""
	for name: String in _stored(resource):
		var value: Variant = resource.get(name)
		if _is_array(value):
			told += " %s=%d" % [name, value.size()]
		elif value is Resource and _inline(value):
			for inner: String in _stored(value):
				var inner_value: Variant = value.get(inner)
				if _is_array(inner_value):
					told += " %s.%s=%d" % [name, inner, inner_value.size()]
	return told


func _is_array(value: Variant) -> bool:
	var type := typeof(value)
	return type == TYPE_ARRAY or (type >= TYPE_PACKED_BYTE_ARRAY and type < TYPE_MAX)


## Whether [param resource] has no file of its own.
func _inline(resource: Resource) -> bool:
	return resource.resource_path.is_empty() or resource.resource_path.contains("::")


func _resource(resource: Resource, depth: int, where: String) -> String:
	if resource in _stack:
		_problems.append("%s: a resource inside itself" % where)
		return "null"
	var script: Script = resource.get_script()
	if script == null:
		_problems.append("%s: a %s with no script" % [where, resource.get_class()])
		return "null"
	var class_text: String = script.get_global_name()
	if class_text.is_empty():
		class_text = script.resource_path
	_stack.append(resource)
	var pad := INDENT.repeat(depth + 1)
	var lines := PackedStringArray(["%s\"class\": %s" % [pad, JSON.stringify(class_text)]])
	for name: String in _stored(resource):
		var at := "%s.%s" % [where, name]
		var text := _value(resource.get(name), depth + 1, at)
		lines.append("%s%s: %s" % [pad, JSON.stringify(name), text])
	_stack.pop_back()
	return "{\n%s\n%s}" % [",\n".join(lines), INDENT.repeat(depth)]


func _value(value: Variant, depth: int, where: String) -> String:
	match typeof(value):
		TYPE_NIL:
			return "null"
		TYPE_BOOL:
			return "true" if value else "false"
		TYPE_INT:
			return str(value)
		TYPE_FLOAT:
			return _float64(where, value)
		TYPE_STRING, TYPE_STRING_NAME:
			return JSON.stringify(String(value))
		TYPE_VECTOR2:
			return _floats32(where, [value.x, value.y])
		TYPE_VECTOR2I:
			return "[%d, %d]" % [value.x, value.y]
		TYPE_RECT2:
			var rect: Rect2 = value
			return _floats32(where, [rect.position.x, rect.position.y, rect.size.x, rect.size.y])
		TYPE_VECTOR3:
			return _floats32(where, [value.x, value.y, value.z])
		TYPE_VECTOR3I:
			return "[%d, %d, %d]" % [value.x, value.y, value.z]
		TYPE_COLOR:
			return _floats32(where, [value.r, value.g, value.b, value.a])
		TYPE_OBJECT:
			if not value is Resource:
				_problems.append("%s: an object that is no resource" % where)
				return "null"
			var resource: Resource = value
			if _inline(resource):
				return _resource(resource, depth, where)
			var path := resource.resource_path
			if path.begins_with(_source + "/") and path.ends_with(".tres"):
				path = path.trim_prefix(_source + "/").trim_suffix(".tres") + ".json"
			return "{\"external\": %s}" % JSON.stringify(path)
		TYPE_DICTIONARY:
			var pairs := []
			for key: Variant in value:
				pairs.append([key, value[key]])
			return _list(pairs, depth, where)
		TYPE_ARRAY:
			return _list(value, depth, where)
		TYPE_PACKED_BYTE_ARRAY, TYPE_PACKED_INT32_ARRAY, TYPE_PACKED_INT64_ARRAY:
			return _list(Array(value), depth, where)
		TYPE_PACKED_FLOAT64_ARRAY, TYPE_PACKED_STRING_ARRAY:
			return _list(Array(value), depth, where)
		TYPE_PACKED_VECTOR2_ARRAY, TYPE_PACKED_VECTOR3_ARRAY, TYPE_PACKED_COLOR_ARRAY:
			return _list(Array(value), depth, where)
		TYPE_PACKED_FLOAT32_ARRAY:
			return _floats32(where, Array(value))
	_problems.append("%s: a %s is not written" % [where, type_string(typeof(value))])
	return "null"


## An array: on one line where nothing in it takes more than one, else an item a line.
func _list(items: Array, depth: int, where: String) -> String:
	if items.is_empty():
		return "[]"
	var texts := PackedStringArray()
	var long := false
	for index in items.size():
		var text := _value(items[index], depth + 1, "%s[%d]" % [where, index])
		long = long or text.contains("\n")
		texts.append(text)
	if not long:
		return "[%s]" % ", ".join(texts)
	var pad := INDENT.repeat(depth + 1)
	return "[\n%s%s\n%s]" % [pad, (",\n" + pad).join(texts), INDENT.repeat(depth)]


func _floats32(where: String, values: Array) -> String:
	var texts := PackedStringArray()
	for value: float in values:
		texts.append(_float32(where, value))
	return "[%s]" % ", ".join(texts)


## A 64-bit float at full precision.
func _float64(where: String, value: float) -> String:
	if not is_finite(value):
		return _no_number(value)
	var text := var_to_str(value)
	if not is_same(text.to_float(), value) and not (value == 0.0 and text.to_float() == 0.0):
		_problems.append("%s: %s does not read back" % [where, text])
	return text


## A 32-bit float, held in [param value], as its shortest text.
func _float32(where: String, value: float) -> String:
	if not is_finite(value):
		return _no_number(value)
	var text := var_to_str(Vector2(value, 0.0))
	text = text.substr(8, text.find(",") - 8)
	if PackedFloat32Array([text.to_float()])[0] != value:
		_problems.append("%s: %s does not read back" % [where, text])
	return text


func _no_number(value: float) -> String:
	if is_nan(value):
		return "\"nan\""
	return "\"inf\"" if value > 0.0 else "\"-inf\""
