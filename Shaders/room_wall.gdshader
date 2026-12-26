shader_type spatial;
#ifdef LITE
render_mode diffuse_lambert, specular_disabled;
#endif
// Papered walls above, painted panelling below. UV2 is not used: the paper follows the wall's own metres.
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 wall_color : source_color = vec3(0.4);
uniform float rail = 0.95; // where the paper starts
instance uniform vec3 hide_a = vec3(0, 0, 1000);

varying vec3 local;
varying vec3 side;
varying flat float shown;

void vertex()
{
	local = VERTEX;
	side = NORMAL;
	shown = shown_from(CAMERA_POSITION_WORLD, hide_a);
	if (shown <= 0.0) VERTEX = vec3(0);
}

// a leafy ornament repeated in a half-drop: 1 on it, 0 beside it
float damask(vec2 p)
{
	p /= vec2(0.36, 0.52);
	p.y += 0.5 * mod(floor(p.x), 2.0);
	vec2 q = fract(p) - 0.5;
	q.x = abs(q.x);
	float r = length(q * vec2(1.0, 0.8)), a = atan(q.y, q.x);
	float leaf = 0.24 + 0.07 * cos(a * 6.0) + 0.05 * cos(a * 10.0 + 1.0);
	float w = fwidth(r) + 0.012;
	float shape = smoothstep(leaf + w, leaf - w, r) - 0.75 * smoothstep(leaf * 0.62 + w, leaf * 0.62 - w, r) + 0.75 * smoothstep(leaf * 0.36 + w, leaf * 0.36 - w, r);
	float vine = smoothstep(0.012 + w, 0.012 - w, abs(q.x - 0.36 - 0.07 * sin(q.y * 6.2832))) + smoothstep(0.045 + w, 0.045 - w, length(q - vec2(0.36, 0.25)));
	return clamp(shape + vine, 0.0, 1.0);
}

void fragment()
{
	if (shown < 1.0 && dither(FRAGCOORD.xy) >= shown) discard;
	vec3 c = wall_color * COLOR.rgb;
	ROUGHNESS = 0.5;
	SPECULAR = 0.35;
	if (local.y > rail && COLOR.a > 0.75)
	{
		float across = abs(side.x) > 0.5 ? local.z : local.x;
		float d = damask(vec2(across, local.y - rail));
		c *= mix(0.95, 1.11, d);
		ROUGHNESS = mix(0.85, 0.55, d);
	}
	else ROUGHNESS += 0.08 * noise3(local * 25.0);
	ALBEDO = c * (0.95 + 0.1 * noise3(local * 1.7));
}
