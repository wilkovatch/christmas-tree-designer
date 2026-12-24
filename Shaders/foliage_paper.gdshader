shader_type spatial;
render_mode cull_disabled;
// Folded paper. UV (around, 0 at the rim to 1 at the top). COLOR (openness, 1 on the inside, 1 on a ridge to 0 in a fold, random per tier).

#include "res://Shaders/foliage_common.gdshaderinc"

uniform vec3 color : source_color;
uniform vec3 tip_color : source_color;

varying vec3 v_world;
varying vec3 v_up;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_up = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

void fragment() {
	float open = COLOR.r, inside = step(0.5, COLOR.g), ridge = COLOR.b, up = UV.y;
	// a border along the rim: a broad band and a thin line, printed in the second colour
	float soft = fwidth(up), band = 1.0 - smoothstep(-soft, soft, up - 0.085);
	band = max(band, smoothstep(-soft, soft, up - 0.115) - smoothstep(-soft, soft, up - 0.135));
	vec3 tone = mix(color * mix(0.86, 1.14, COLOR.a), tip_color, inside > 0.5 ? 0.85 : band);
	float fibre = noise(v_world * vec3(420.0, 420.0, 420.0)) * 0.6 + noise(v_world * vec3(1400.0, 200.0, 1400.0)) * 0.4;
	tone *= 0.93 + 0.14 * fibre;
	// the folds are worn on the ridges and collect shade in between
	tone *= mix(0.80, 1.03, smoothstep(0.0, 0.7, ridge));
	tone = mix(tone, tone * 1.12 + 0.02, smoothstep(0.94, 1.0, ridge));
	tone *= mix(0.45, 1.0, open);

	// a dusting along the rim and the ridges, thicker with more snow
	float dust = (1.0 - inside) * sqrt(snow) * (0.75 * exp(-up * 11.0) + 0.22 * ridge + 0.12) + 0.55 * (noise(v_world * 90.0) - 0.5) + 0.35 * (hash1(v_world * 900.0) - 0.5);
	float white = smoothstep(0.42, 0.62, dust) * step(0.001, snow) * (1.0 - inside);
	ALBEDO = mix(tone, snow_color * mix(0.7, 1.0, open), white);
	AO = mix(0.2, 1.0, open) * mix(0.6, 1.0, ridge);
	ROUGHNESS = 0.82; SPECULAR = 0.3;
	vec3 grain = (hash3(v_world * 1600.0) - 0.5) * 0.10;
	NORMAL = normalize(NORMAL + grain);
	v_wrap = 0.15; v_shine = 0.7;
	// lamps behind it make it glow
	v_through = mix(vec3(0.75, 0.68, 0.55), vec3(0.4), white);
	v_glitter = sparkle > 0.0 ? strewn(v_world * 380.0, 0.015 + 0.13 * sparkle) * vec4(1, 1, 1, smoothstep(0.0, 0.3, sparkle)) : vec4(0.0);
	EMISSION = sparkle > 0.0 ? glitter(v_glitter, normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz)) * open : vec3(0.0);
}
