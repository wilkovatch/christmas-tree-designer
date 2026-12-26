shader_type spatial;
render_mode cull_disabled, world_vertex_coords;
// Strips of metal foil, and the wire they are twisted into.

#include "res://Shaders/foliage_common.gdshaderinc"
#include "res://Shaders/foliage_ribbon.gdshaderinc"

uniform vec3 color : source_color;
uniform vec3 tip_color : source_color;
uniform vec3 wood_color : source_color;

void fragment() {
	float open = v_twig.y, wild = v_needle.r;
	vec3 tone = mix(color, tip_color, clamp(v_twig.x * 0.75 + (wild - 0.5) * 0.7 + 0.25 * v_uv.y, 0.0, 1.0));
	tone = mix(tone, wood_color, v_needle.a) * mix(0.45, 1.0, open);
	float white = frost();
	ALBEDO = mix(tone, snow_color, white);
	// foil: mostly a mirror, with a diffuse part that keeps its colour in a dark room
#ifdef LITE
	METALLIC = mix(0.3, 0.0, white) * (1.0 - v_needle.a);
#else
	METALLIC = mix(0.88, 0.0, white) * (1.0 - v_needle.a);
#endif
	ROUGHNESS = mix(mix(0.16, 0.38, wild), 0.8, white);
	AO = mix(0.2, 1.0, open);
	// the foil is crinkled
	vec3 crinkle = hash3(vec3(floor(v_uv.y * 6.0), wild * 255.0, v_twig.z * 4096.0)) - 0.5;
	NORMAL = normalize(NORMAL + crinkle * 0.7 * (1.0 - white));

	v_wrap = 0.3; v_shine = 1.5; v_through = vec3(0.25);
	float share = 0.10 + 0.25 * sparkle;
	v_glitter = flake(vec3(floor(v_uv.y * 7.0) + 11.0 * step(0.0, v_uv.x), wild * 255.0, v_twig.z * 4096.0), share);
	v_glitter.w *= 0.25 + 0.75 * smoothstep(0.0, 0.3, sparkle);
	EMISSION = glitter(v_glitter, normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz)) * mix(0.15, 1.0, open);
}
