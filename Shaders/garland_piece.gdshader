shader_type spatial;
// beads, popcorn, paper rings and stars. INSTANCE_CUSTOM: colour (linear) and a random number

uniform float metallic = 0.0;
uniform float roughness = 0.5;
uniform float pearl : hint_range(0.0, 1.0) = 0.0; // a pale milky shine towards the edge

varying flat vec3 tint;

void vertex() {
	tint = INSTANCE_CUSTOM.rgb;
}

void fragment() {
	float rim = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	ALBEDO = tint * COLOR.rgb;
	ALBEDO = mix(ALBEDO, mix(ALBEDO, vec3(1.0, 0.92, 0.95), 0.55), pearl * smoothstep(0.1, 0.9, rim));
	METALLIC = metallic;
	ROUGHNESS = roughness;
	SPECULAR = 0.5;
}
