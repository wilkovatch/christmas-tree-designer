shader_type canvas_item;
// The picture for its file: colour and opacity are written side by side instead of being mixed with what is behind.
render_mode blend_disabled;
#include "photo.gdshaderinc"

void fragment() { COLOR = developed(texture(TEXTURE, UV), UV); }
