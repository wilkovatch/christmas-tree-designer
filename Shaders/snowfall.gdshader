shader_type spatial;
// Snowflakes in a box that travels with the camera: each falls, sways and comes in again at the other side.
render_mode skip_vertex_transform, unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 color = vec3(0.7, 0.75, 0.85);
uniform vec3 size = vec3(16.0, 9.0, 16.0);
varying float fade;

void vertex()
{
	float id = float(INSTANCE_ID);
	vec3 seed = vec3(hash11(id * 0.731 + 0.3), hash11(id * 1.117 + 5.1), hash11(id * 0.357 + 9.7));
	float big = hash11(id * 2.31 + 1.7), phase = seed.x * 40.0;
	vec3 fall = vec3(0.16, -(0.38 + 0.45 * big), 0.07) * TIME;
	fall.xz += vec2(sin(TIME * 0.8 + phase), cos(TIME * 0.63 + phase)) * (0.12 + 0.12 * seed.y);
	vec3 low = CAMERA_POSITION_WORLD - size * 0.5;
	vec3 at = low + mod(seed * size + fall - low, size);
	float away = distance(at, CAMERA_POSITION_WORLD);
	// no flakes in the lens, none popping at the box's sides
	vec3 side = abs(at - CAMERA_POSITION_WORLD) / (size * 0.5);
	fade = smoothstep(0.5, 1.4, away) * (1.0 - smoothstep(0.8, 1.0, max(side.x, max(side.y, side.z)))) * step(0.0, at.y);
	float radius = mix(0.006, 0.016, big * big);
	// at least about a pixel large, but fainter then
	float least = away * 0.0011;
	fade *= min(radius / least, 1.0) * 0.85;
	radius = max(radius, least) * step(0.001, fade);
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz + vec3(VERTEX.xy * radius, 0.0);
}

void fragment()
{
	float r = length(UV - 0.5) * 2.0;
	ALBEDO = color;
	ALPHA = smoothstep(1.0, 0.25, r) * fade;
}
