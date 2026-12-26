shader_type spatial;
// The preview of an ornament that is not hung yet: it lets the tree through and has a bright, breathing rim.
render_mode unshaded, cull_back, depth_draw_always;

#include "res://Shaders/ornament_common.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;

void fragment()
{
	int part = int(COLOR.a * 255.0 / 20.0 + 0.5) - 1;
	float relief = 0.0, mask = part == 1 || part == 5 ? 1.0 : 0.0;
	if (part == 0) mask = pattern_mask(relief);
	else if (part == 4) mask = 1.0 - inside(wave(UV.y * 5.2 + UV.x), 0.2, 0.4);
	vec3 color = part == 2 || part == 3 ? to_linear(COLOR.rgb) : mix(v_main, v_second, mask) * COLOR.r;
	float facing = clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0), rim = pow(1.0 - facing, 2.0);
	vec3 lit = color * (0.45 + 0.75 * facing) + vec3(0.04);
	vec3 behind = textureLod(screen, SCREEN_UV, 0.0).rgb;
	ALBEDO = mix(behind, lit, 0.78) + mix(color, vec3(1.0), 0.6) * rim * (1.2 + 0.4 * sin(TIME * 4.0));
}
