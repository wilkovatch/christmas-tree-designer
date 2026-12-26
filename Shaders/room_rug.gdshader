shader_type spatial;
#ifdef LITE
render_mode diffuse_lambert, specular_disabled;
#endif
// A round wool rug: bands of knotted ornaments around a plain middle. UV: around, 0 at the centre to 1 at the rim.
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 ground : source_color = vec3(0.40, 0.085, 0.09);
uniform vec3 cream : source_color = vec3(0.85, 0.78, 0.65);
uniform vec3 dark : source_color = vec3(0.10, 0.13, 0.17);
uniform float radius = 1.7;
varying vec3 local;

void vertex() { local = VERTEX; }

float soft(float d, float w) { return smoothstep(w, -w, d); }

void fragment()
{
	float r = length(local.xz), a = atan(local.z, local.x), d = radius - r; // d: metres from the rim
	float w = fwidth(r) * 0.8 + 0.0015;
	vec3 c = ground;
	// star flowers scattered on the ground
	vec2 p = local.xz / 0.30;
	p.x += 0.5 * mod(floor(p.y), 2.0);
	vec2 q = (fract(p) - 0.5) * 0.30;
	float s = length(q), b = atan(q.y, q.x);
	c = mix(c, mix(ground, cream, 0.55), soft(s - 0.030 - 0.014 * cos(b * 8.0), w) * 0.8);
	c = mix(c, dark, soft(s - 0.010, w));
	// border
	float count = round(TAU * radius / 0.26), cell = a / TAU * count, k = (fract(cell) - 0.5) * 0.26;
	c = mix(c, dark, soft(d - 0.40, w));
	c = mix(c, cream, soft(abs(d - 0.385) - 0.008, w));
	vec2 m = vec2(k, d - 0.235);
	float diamond = abs(m.x) + abs(m.y);
	c = mix(c, ground * 1.15, soft(diamond - 0.105, w));
	c = mix(c, cream, soft(abs(diamond - 0.088) - 0.006, w));
	c = mix(c, cream, soft(length(m) - 0.030 - 0.016 * cos(atan(m.y, m.x) * 8.0), w));
	c = mix(c, cream, soft(length(vec2(0.13 - abs(k), abs(m.y) - 0.055)) - 0.014, w));
	c = mix(c, cream, soft(abs(d - 0.085) - 0.010, w));
	c = mix(c, ground, soft(d - 0.070, w));
	c = mix(c, dark, soft(d - 0.018, w));

	float close = clamp(1.0 - fwidth(local.x) * 260.0, 0.0, 1.0);
	float tuft = noise2(local.xz * 380.0);
	c *= 0.82 + 0.25 * noise2(local.xz * 7.0) + (tuft - 0.5) * 0.5 * close;
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	ALBEDO = c * (1.0 + rim * 0.8);
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
}
