shader_type spatial;
// A photographer's seamless backdrop. The key light (the only directional one) lights it evenly whatever its slope, so that the
// floor and the wall flow into each other; it still receives shadows. Other lights fall on it as usual.

#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 backdrop : source_color = vec3(0.4);
uniform float fill = 0.3;
varying vec3 at;
varying float shade;

void vertex()
{
	// a long lens stands far away: the camera is always inside
	VERTEX *= max(length(CAMERA_POSITION_WORLD) / 9.0, 1.0);
	at = VERTEX;
}

void fragment()
{
	// a soft pool of light under the tree and a glow behind it, falling off to the corners of the picture and above
	float up = normalize(at - vec3(0, 1.2, 0)).y, r = length(at.xz);
	vec3 ahead = (INV_VIEW_MATRIX * vec4(0, 0, -1, 0)).xyz, look = normalize((INV_VIEW_MATRIX * vec4(-VIEW, 0)).xyz);
	shade = mix(0.42, 1.0, smoothstep(0.76, 1.0, dot(look, ahead))) * mix(0.78, 1.0, exp(-r * r * 0.05)) * mix(1.0, 0.5, smoothstep(-0.1, 0.9, up));
	ALBEDO = backdrop * (1.0 + (dither(FRAGCOORD.xy) - 0.5) * 0.012);
	ROUGHNESS = mix(0.14, 1.0, smoothstep(2.5, 8.0, r));
	SPECULAR = 0.7 * exp(-r * r * 0.06);
	EMISSION = backdrop * fill * shade;
	// nothing of the surroundings, which would draw a horizon; the tree's reflection on the floor is found on the screen
	IRRADIANCE = vec4(0.0, 0.0, 0.0, 1.0);
	RADIANCE = vec4(0.0, 0.0, 0.0, 1.0);
}

void light()
{
	if (LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * shade * 0.28;
	else DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * 0.3183;
}
