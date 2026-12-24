shader_type spatial;
// a thin wire or thread, twisted out of two strands, never thinner on screen than about a pixel

uniform vec3 color : source_color = vec3(0.1, 0.2, 0.1);
uniform float radius = 0.0015;
uniform float roughness = 0.5;
uniform float metallic = 0.0;

void vertex() {
	float distance = length((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz - CAMERA_POSITION_WORLD);
	float pixels = radius * abs(PROJECTION_MATRIX[1][1]) * 0.5 * VIEWPORT_SIZE.y / distance;
	VERTEX += NORMAL * radius * (clamp(0.5 / pixels, 1.0, 3.0) - 1.0);
}

void fragment() {
	float groove = abs(sin((UV.x + UV.y / (radius * 14.0)) * TAU));
	ALBEDO = color * mix(0.45, 1.0, smoothstep(0.0, 0.5, groove));
	ROUGHNESS = roughness;
	METALLIC = metallic;
}
