shader_type canvas_item;
// The picture as it will be, on the screen.
#include "photo.gdshaderinc"

void fragment() { COLOR = developed(texture(TEXTURE, UV), UV); }
