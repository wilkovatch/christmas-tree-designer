shader_type spatial;
render_mode world_vertex_coords;
// Snow lying on the tree: smooth shapes in the mesh, made irregular here. COLOR (openness, how far it is moved in or out),
// INSTANCE_CUSTOM.y also openness.

#include "res://Shaders/foliage_common.gdshaderinc"

// lumps per metre
uniform float detail = 75.0;

varying vec3 v_world;
varying float v_open;
varying float v_hollow;

float lump(vec3 p) { return noise(p * detail) + 0.45 * noise(p * detail * 2.3 + 5.0) - 0.72; }

void vertex() {
	float size = length(MODEL_MATRIX[0].xyz);
	vec3 n = normalize(NORMAL), p = VERTEX;
	vec3 a = normalize(cross(n, abs(n.y) < 0.9 ? vec3(0, 1, 0) : vec3(1, 0, 0))), b = cross(n, a);
	float e = 0.004, amount = COLOR.g * size, here = lump(p);
	NORMAL = normalize(n - amount * (a * (lump(p + a * e) - here) + b * (lump(p + b * e) - here)) / e * 0.8);
	// neighbouring clumps melt into one blanket when their normals lean the same way
	NORMAL = normalize(NORMAL + 0.5 * normalize(vec3(VERTEX.x, 0.9 * length(VERTEX.xz) + 0.05, VERTEX.z)));
	v_hollow = smoothstep(-0.55, 0.25, here) * smoothstep(-1.0, 0.1, n.y);
	VERTEX = p + n * here * amount;
	v_world = VERTEX; v_open = COLOR.r + INSTANCE_CUSTOM.y;
}

void fragment() {
	// loose and grainy close up
	vec3 grain = hash3(v_world * 900.0) - 0.5;
	NORMAL = normalize(NORMAL + 0.35 * grain);
	ALBEDO = snow_color * mix(0.72, 1.0, v_open) * mix(0.78, 1.0, v_hollow) * (0.95 + 0.1 * grain.x);
	AO = mix(0.35, 1.0, v_open);
	ROUGHNESS = 0.75; SPECULAR = 0.3;
	v_wrap = 0.5; v_shine = 0.7; v_through = snow_color * 0.35;
	v_glitter = strewn(v_world * 400.0, 0.004 + 0.12 * sparkle) * vec4(1, 1, 1, 0.3 + 0.7 * smoothstep(0.0, 0.3, sparkle));
	EMISSION = glitter(v_glitter, normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz)) * v_open;
}
