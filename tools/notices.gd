# Writes the notices that come with the exported program: the licenses of the Godot Engine and of the components built into it
# (as in its COPYRIGHT.txt), and those of the .NET runtime, whose files are given as further arguments.
# godot --headless --path . --script res://tools/notices.gd -- <output file> <file>...
extends SceneTree


func _initialize() -> void:
	var arguments := OS.get_cmdline_user_args()
	if arguments.size() < 2:
		_fail("Usage: -- <output file> <file with a license>...")
		return
	var text := "Christmas Tree Designer is made with the software below. Its own license is in License.txt.\n"
	text += _title("Godot Engine") + Engine.get_license_text().strip_edges() + "\n\nThe Godot Engine includes these components:\n"
	for component: Dictionary in Engine.get_copyright_info():
		text += "\n" + component["name"] + "\n"
		for part: Dictionary in component["parts"]:
			for copyright: String in part["copyright"]:
				text += "  Copyright (c) " + copyright + "\n"
			text += "  License: " + part["license"] + "\n"
	var licenses := Engine.get_license_info()
	for license: String in licenses:
		text += "\n----- " + license + " -----\n\n" + licenses[license].strip_edges() + "\n"
	text += _title(".NET runtime")
	for path in arguments.slice(1):
		var part := FileAccess.get_file_as_string(path)
		if part.is_empty():
			_fail("Cannot read " + path)
			return
		text += part.replace("\r\n", "\n").strip_edges() + "\n\n"
	var file := FileAccess.open(arguments[0], FileAccess.WRITE)
	if file == null:
		_fail("Cannot write " + arguments[0])
		return
	file.store_string(text)
	file.close()
	quit()


func _title(name: String) -> String:
	return "\n\n" + "=".repeat(20) + " " + name + " " + "=".repeat(20) + "\n\n"


func _fail(message: String) -> void:
	printerr(message)
	quit(1)
