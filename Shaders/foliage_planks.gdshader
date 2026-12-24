shader_type spatial;
// Wooden slats, all from one mesh of a rounded block from -1 to 1 whose edges keep their size here.
// INSTANCE_CUSTOM (length, height, depth, random).

#include "res://Shaders/foliage_common.gdshaderinc"

uniform vec3 color : source_color;
uniform vec3 tip_color : source_color;

varying vec3 v_local;
varying vec3 v_world;
varying float v_up;
varying float v_end;
varying float v_away;
varying flat float v_random;

void vertex() {
	vec3 size = INSTANCE_CUSTOM.xyz * 0.5;
	float bevel = 0.22 * min(size.y, size.z);
	VERTEX = sign(VERTEX) * (size - bevel) + NORMAL * bevel;
	v_local = VERTEX; v_random = INSTANCE_CUSTOM.w;
	v_end = abs(NORMAL.x);
	v_away = abs(VERTEX.x) / 0.1;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_up = (MODEL_MATRIX * vec4(NORMAL, 0.0)).y;
}

void fragment() {
	// the slat is cut from a log: rings around a wandering heart, pushed aside by a few knots
	vec3 p = v_local;
	float seed = v_random * 731.0;
	vec2 heart = vec2(0.05 + 0.10 * fract(seed * 0.37), 0.08 * (fract(seed * 0.71) - 0.5));
	vec2 q = p.yz + heart + 0.012 * vec2(noise(vec3(p.x * 3.0, seed, 0.0)) - 0.5, noise(vec3(p.x * 3.0, seed, 5.0)) - 0.5);
	float knot = 0.0;
	for (float k = 0.0; k < 2.0; k++) {
		vec2 at = vec2((hash1(vec3(seed, k, 1.0)) - 0.5) * 1.3, (hash1(vec3(seed, k, 2.0)) - 0.5) * 0.03);
		vec2 off = (p.xz + vec2(0.0, p.y * 0.4) - at) * vec2(38.0, 85.0);
		knot = max(knot, exp(-dot(off, off)));
	}
	float r = length(q) + 0.020 * knot + 0.0025 * noise(vec3(p.x * 14.0, p.y * 60.0, p.z * 60.0 + seed));
	float ring = fract(r * 170.0);
	float grain = smoothstep(0.0, 0.75, ring) * (1.0 - smoothstep(0.86, 1.0, ring));
	float detail = clamp(1.5 - fwidth(r * 170.0) * 1.5, 0.0, 1.0);
	grain = mix(0.45, grain, detail);
	float fibre = noise(vec3(p.x * 26.0, p.y * 900.0, p.z * 900.0 + seed));
	vec3 tone = mix(color, tip_color, v_random) * mix(vec3(0.97, 1.0, 1.03), vec3(1.05, 1.0, 0.93), fract(seed * 0.13));
	tone *= mix(1.08, 0.70, grain) * mix(0.90, 1.08, fibre);
	tone *= mix(1.0, 0.35, smoothstep(0.35, 0.95, knot));
	tone *= mix(1.0, 0.72, smoothstep(0.75, 1.0, v_end));
	// shade around the pole
	float open = mix(0.45, 1.0, smoothstep(0.1, 1.3, v_away));

	float dust = snow * 1.25 * smoothstep(0.1, 0.9, v_up + 0.25 * v_end) + 0.45 * (noise(v_world * 70.0) - 0.5) + 0.3 * (hash1(v_world * 900.0) - 0.5);
	float white = smoothstep(0.25, 0.45, dust) * step(0.001, snow);
	ALBEDO = mix(tone, snow_color, white) * mix(0.75, 1.0, open);
	AO = open;
	ROUGHNESS = mix(0.42 + 0.2 * grain, 0.8, white);
	NORMAL = normalize(NORMAL + (fibre - 0.5) * 0.12 * (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz * detail);
	v_wrap = 0.1; v_shine = 1.1 * (1.0 - white); v_through = vec3(0.0);
	v_glitter = sparkle > 0.0 ? strewn(v_world * 380.0, 0.012 + 0.11 * sparkle) * vec4(1, 1, 1, smoothstep(0.0, 0.3, sparkle)) : vec4(0.0);
	EMISSION = sparkle > 0.0 ? glitter(v_glitter, normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz)) : vec3(0.0);
}
