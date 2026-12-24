shader_type spatial;
// A bright panel that only the reflection probe sees (its camera stands on the tree's axis, where the user's never is).
render_mode unshaded, cull_disabled, shadows_disabled;

uniform float strength = 4.0;

void vertex() { if (length(CAMERA_POSITION_WORLD.xz) > 0.1) VERTEX = vec3(0); }

void fragment()
{
	vec2 edge = smoothstep(vec2(0.0), vec2(0.12), UV) * smoothstep(vec2(0.0), vec2(0.12), 1.0 - UV);
	ALBEDO = vec3(1.0, 0.97, 0.93) * strength * edge.x * edge.y;
}
