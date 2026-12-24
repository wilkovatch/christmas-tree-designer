shader_type spatial;
render_mode cull_disabled, world_vertex_coords;
// Needles of fir, spruce and pine, and the thin shoots they grow on.

#include "res://Shaders/foliage_common.gdshaderinc"
#include "res://Shaders/foliage_ribbon.gdshaderinc"

uniform vec3 color : source_color;
uniform vec3 tip_color : source_color;
uniform vec3 wood_color : source_color;
// pale lines under the needles (fir), and a pale bloom all over them (spruce)
uniform float stripes = 0.0;
uniform float bloom = 0.0;
// how much of the tip colour the young shoots get
uniform float youth = 1.0;
uniform float shine = 1.0;
uniform float roughness = 0.42;

void fragment() {
	float open = v_twig.y, wild = v_needle.r, along = v_uv.y;
	float young = clamp(v_twig.x * youth * mix(0.55, 1.15, along) + (wild - 0.5) * 0.25 + 0.12 * along, 0.0, 1.0);
	vec3 tone = mix(color, tip_color, young);
	tone *= mix(0.72, 1.28, v_twig.z) * mix(0.8, 1.2, wild);
	// some shoots are a little yellower, some bluer
	tone *= mix(vec3(1.07, 1.02, 0.92), vec3(0.92, 0.99, 1.1), fract(v_twig.z * 7.3));
	tone *= mix(0.5, 1.1, smoothstep(0.0, 0.6, along)) * (1.0 - 0.16 * smoothstep(0.35, 0.0, abs(v_uv.x)) * flatness);
	tone = mix(tone, mix(tone, vec3(dot(tone, vec3(0.33))) + 0.06, 0.45), bloom * wild);
	float line = smoothstep(0.18, 0.4, abs(v_uv.x)) * smoothstep(0.92, 0.7, abs(v_uv.x));
	tone = mix(tone, tone * 1.6 + vec3(0.03, 0.045, 0.04), stripes * v_under * line * smoothstep(0.0, 0.2, along));
	tone = mix(tone, wood_color * mix(0.7, 1.1, wild), v_needle.a);
	tone *= mix(0.28, 1.0, open);

	float white = frost();
	ALBEDO = mix(tone, snow_color * mix(0.75, 1.0, open), white);
	AO = mix(0.12, 1.0, open);
	ROUGHNESS = mix(mix(roughness, 0.65, v_needle.a), 0.8, white);
	SPECULAR = 0.4 * shine;
	NORMAL = normalize(NORMAL + 0.45 * (VIEW_MATRIX * vec4(normalize(vec3(v_world.x, 0.45 * length(v_world.xz) + 0.02, v_world.z)), 0.0)).xyz);

	v_wrap = 0.35;
	v_shine = shine * (1.0 - white);
	v_through = mix(vec3(0.4, 0.5, 0.3), vec3(0.5), white) * (1.0 - v_needle.a);
	v_glitter = sparkle > 0.0 ? flake(vec3(floor(along * 3.0), wild * 255.0, v_twig.z * 4096.0), 0.01 + 0.08 * sparkle) * vec4(1, 1, 1, smoothstep(0.0, 0.3, sparkle)) : vec4(0.0);
	EMISSION = sparkle > 0.0 ? glitter(v_glitter, normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz)) * mix(0.3, 2.0, open) : vec3(0.0);
}
