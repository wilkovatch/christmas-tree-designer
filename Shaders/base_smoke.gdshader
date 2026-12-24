shader_type spatial;
// Puffs of steam: soft balls that face the camera. Custom data: opacity, chance.
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled, diffuse_lambert_wrap;
#include "res://Shaders/room_common.gdshaderinc"

varying flat vec2 info;

void vertex()
{
	info = INSTANCE_CUSTOM.xy;
	float size = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * size, INV_VIEW_MATRIX[1] * size, INV_VIEW_MATRIX[2] * size, MODEL_MATRIX[3]);
	NORMAL = vec3(0, 0, 1);
}

void fragment()
{
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p) + 0.55 * (fbm2(p * 1.7 + info.y * 30.0) - 0.5);
	NORMAL = normalize(vec3(p.x, -p.y, 0.9));
	ALBEDO = vec3(0.85);
	ROUGHNESS = 1.0;
	ALPHA = smoothstep(0.95, 0.15, r) * smoothstep(1.0, 0.8, length(p)) * info.x;
}
