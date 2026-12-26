shader_type spatial;
#ifdef LITE
render_mode diffuse_lambert, specular_disabled;
#endif
// Oiled oak boards along Z, each with its own tone and grain. World metres.
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 wood : source_color = vec3(0.40, 0.265, 0.165);
varying vec2 at;

void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 1)).xz; }

void fragment()
{
	const float width = 0.145;
	float row = floor(at.x / width), x = fract(at.x / width);
	float long = 1.3 + 0.9 * hash11(row * 3.7), z = at.y / long + hash11(row * 1.3) * 7.0;
	float board = floor(z);
	z = (z - board) * long;
	vec2 id = vec2(row, board);
	float tone = hash21(id), other = hash21(id + 91.0);

	// growth rings: long cathedral arches in the middle of a board
	vec2 g = vec2((x - 0.5) * width, z);
	float bend = (g.y - long * other) * 0.55;
	float rings = length(vec2(g.x * (9.0 + 5.0 * tone), bend)) * 13.0 + noise2(vec2(g.x * 30.0, g.y * 1.6) + id * 7.0) * 2.4;
	float line = fract(rings);
	float blur = clamp(fwidth(rings) * 1.5, 0.0, 1.0);
	line = mix(smoothstep(0.0, 0.75, line) * smoothstep(1.0, 0.86, line), 0.55, blur);
	float fibre = noise2(vec2(g.x * 900.0, g.y * 9.0) + id * 13.0);
	float close = clamp(1.0 - fwidth(g.x) * 500.0, 0.0, 1.0);
	float mottle = noise2(vec2(g.x * 14.0, g.y * 1.1) + id * 5.0);

	vec3 c = wood * mix(0.62, 1.28, tone);
	c = mix(c, c * vec3(1.12, 0.94, 0.80), other);
	c *= mix(0.72, 1.12, line) * mix(0.86, 1.12, mottle) * mix(1.0, mix(0.82, 1.1, fibre), close);

	// gaps: the edge distance in metres, at least a pixel wide but fainter then
	float edge_x = min(x, 1.0 - x) * width, edge_z = min(z, long - z);
	float px = max(fwidth(at.x), 1e-5), pz = max(fwidth(at.y), 1e-5);
	float gap = max((1.0 - smoothstep(0.0009, 0.0009 + px * 1.3, edge_x)) * min(1.0, 0.0035 / px), (1.0 - smoothstep(0.0009, 0.0009 + pz * 1.3, edge_z)) * min(1.0, 0.0035 / pz));
	float shoulder = (1.0 - smoothstep(0.0, 0.006, min(edge_x, edge_z))) * clamp(1.0 - px * 160.0, 0.0, 1.0);
	c *= 1.0 - 0.85 * gap;
	c *= 1.0 - 0.25 * shoulder;

	ALBEDO = c;
	ROUGHNESS = clamp(0.30 + 0.16 * (1.0 - line) + 0.10 * (mottle - 0.5) + 0.5 * gap, 0.0, 1.0);
	SPECULAR = 0.5 * (1.0 - gap);
	// every board lies a little differently, which breaks up the reflections
	vec3 tilt = vec3(tone - 0.5, 0.0, (other - 0.5) * 0.6) * 0.012 + vec3((x - 0.5) * 0.018, 0.0, 0.0);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(0, 1, 0) + tilt), 0.0)).xyz);
}
