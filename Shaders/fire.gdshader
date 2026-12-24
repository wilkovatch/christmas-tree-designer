shader_type spatial;
// Flames on a flat card. UV: x across, y from the top down.
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Shaders/room_common.gdshaderinc"

uniform float seed = 0.0;
uniform float strength = 1.0;
instance uniform vec3 hide_a = vec3(0, 0, 1000);
varying flat float shown;

void vertex() { shown = shown_from(CAMERA_POSITION_WORLD, hide_a); }

void fragment()
{
	vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y);
	float t = TIME * 1.25 + seed * 10.0;
	vec2 warp = vec2(noise2(vec2(p.x * 2.6 + seed, p.y * 2.2 - t * 1.5)) - 0.5, 0.0);
	warp += (vec2(noise2(vec2(p.x * 6.0 - seed, p.y * 5.0 - t * 2.8)), 0.0) - vec2(0.5, 0.0)) * 0.5;
	vec2 q = p + warp * vec2(0.55, 0.0) * smoothstep(0.0, 0.5, p.y);
	float body = 0.0;
	for (float i = -2.0; i <= 2.0; i++)
	{
		float beat = noise2(vec2(t * 0.9 + i * 7.3, seed * 3.0 + i));
		float tall = (0.45 + 0.55 * beat) * (1.0 - 0.13 * abs(i)), x = q.x - i * 0.27 - (beat - 0.5) * 0.1;
		float h = clamp(p.y / tall, 0.0, 1.0);
		float wide = 0.31 * pow(1.0 - h, 0.75) * (0.55 + 0.45 * smoothstep(0.0, 0.25, h));
		body += smoothstep(1.0, 0.0, abs(x) / max(wide, 0.001)) * smoothstep(1.0, 0.75, h);
	}
	float lick = noise2(vec2(p.x * 7.0 + seed, p.y * 5.5 - t * 3.2));
	float heat = body * mix(1.0, 0.35 + lick, smoothstep(0.05, 0.6, p.y)) * smoothstep(0.0, 0.08, p.y) * smoothstep(1.0, 0.8, abs(p.x));
	vec3 c = vec3(1.0, 0.16, 0.015) * smoothstep(0.05, 0.6, heat) + vec3(1.0, 0.45, 0.06) * smoothstep(0.35, 1.1, heat) * 1.8 + vec3(1.0, 0.8, 0.4) * smoothstep(0.9, 1.7, heat) * 2.0;
	ALBEDO = c * strength * shown;
}
