shader_type spatial;
// The trunk and the branches. COLOR (openness, share of the bark's roughness: 1 trunk, 0 thin branch). UV.y in metres along.

#include "res://Shaders/foliage_common.gdshaderinc"

uniform vec3 color : source_color;
// 1: furrowed bark, 0: a planed and oiled pole
uniform float bark = 1.0;

varying vec3 v_world;
varying vec3 v_up;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_up = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

float relief(vec3 p, float rough) {
	// scaly plates between cracks that run up the trunk
	vec3 q = p + 0.006 * vec3(noise(p * 60.0), noise(p * 60.0 + 9.0), noise(p * 60.0 + 17.0));
	float crack = abs(2.0 * noise(q * vec3(95.0, 24.0, 95.0)) - 1.0), small = abs(2.0 * noise(q * vec3(210.0, 75.0, 210.0) + 3.0) - 1.0);
	float fine = noise(p * vec3(520.0, 160.0, 520.0));
	return mix(fine * 0.5 + 0.35, 0.55 * smoothstep(0.0, 0.4, crack) + 0.27 * smoothstep(0.0, 0.5, small) + 0.18 * fine, rough);
}

void fragment() {
	float rough = COLOR.g * bark, open = COLOR.r;
	vec3 n = normalize(v_up);
#ifdef LITE
	float grain = 0.35 + 0.65 * noise(v_world * vec3(95.0, 24.0, 95.0));
#else
	float grain = bark > 0.5 ? relief(v_world, rough) : 0.6 + 0.4 * noise(v_world * vec3(240.0, 5.0, 240.0));
	// the slope of the relief along the surface
	vec3 dx = dFdx(v_world), dy = dFdy(v_world);
	float hx = dFdx(grain), hy = dFdy(grain);
	vec3 r1 = cross(dy, n), r2 = cross(n, dx);
	float area = dot(dx, r1);
	vec3 slope = sign(area) * (hx * r1 + hy * r2) / max(abs(area), 1e-9) * mix(0.0006, 0.0035, rough);
	slope *= min(1.0, 1.5 / max(length(slope), 1e-4));
	n = normalize(n - slope * mix(0.35, 1.0, bark));
#endif
	vec3 tone = color * mix(0.25, 1.3, grain) * mix(vec3(0.92, 0.97, 1.06), vec3(1.08, 0.98, 0.9), noise(v_world * vec3(30.0, 12.0, 30.0)));
	float white = smoothstep(0.5, 0.75, v_up.y * 0.9 + 0.5 * snow - 0.2 + 0.3 * noise(v_world * 60.0)) * step(0.01, snow) * open * snow;
	ALBEDO = mix(tone * mix(0.5, 1.0, open), snow_color, white);
	AO = mix(0.25, 1.0, open);
	ROUGHNESS = mix(mix(0.45, 0.88, bark), 0.8, white);
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	v_wrap = 0.1; v_shine = 1.0; v_through = vec3(0.0);
	v_glitter = sparkle > 0.0 ? strewn(v_world * 350.0, 0.1 * sparkle) : vec4(0.0);
	EMISSION = sparkle > 0.0 ? glitter(v_glitter, normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz)) * open : vec3(0.0);
}
