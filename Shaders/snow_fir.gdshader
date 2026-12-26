shader_type spatial;
// The firs of the wood. Vertex colour: r the snow lying there, g how far out on a branch. Those between the camera and the tree in the middle vanish.
render_mode cull_disabled;
#ifdef LITE
render_mode diffuse_lambert, specular_disabled;
#endif
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 needles : source_color = vec3(0.13, 0.24, 0.22);
uniform vec3 snow : source_color = vec3(0.90, 0.93, 1.0);
varying vec3 local;
varying flat float shown;
varying flat float seed;

void vertex()
{
	vec3 origin = MODEL_MATRIX[3].xyz;
	seed = fract(origin.x * 3.17 + origin.z * 1.31);
	vec2 eye = CAMERA_POSITION_WORLD.xz;
	float away = max(length(eye), 0.01), along = dot(origin.xz, eye / away);
	// hidden from a little in front of the camera on, at that side of the clearing
	float close = smoothstep(away - 4.3, away - 4.0, along);
	// and those that would cover the tree
	float beside = abs(origin.x * eye.y - origin.z * eye.x) / away, reach = 2.0 + 2.2 * (1.0 - along / away);
	float covering = 1.0 - smoothstep(reach, reach + 0.3, beside);
	shown = 1.0 - max(close, covering) * step(0.0, along);
	local = VERTEX * length(MODEL_MATRIX[1].xyz);
	if (shown <= 0.0) VERTEX = vec3(0);
}

void fragment()
{
	if (shown < 1.0 && dither(FRAGCOORD.xy) >= shown) discard;
	float n = noise3(local * 5.0 + seed * 20.0) * 0.6 + noise3(local * 17.0) * 0.4;
	float fine = noise3(local * vec3(40.0, 14.0, 40.0));
	// far away the edges of the snow are soft instead of flickering
	float blur = clamp(length(fwidth(local)) * 5.0, 0.0, 1.0);
	fine = mix(fine, 0.5, blur);
	float cover = smoothstep(0.50 - 0.25 * blur, 0.64 + 0.25 * blur, COLOR.r + (n - 0.5) * 0.9 + (fine - 0.5) * 0.35);
	vec3 green = needles * (0.45 + 0.8 * COLOR.g) * (0.75 + 0.5 * seed) * (0.6 + 0.8 * fine);
	ALBEDO = mix(green, snow, cover);
	ROUGHNESS = 0.9;
	SPECULAR = 0.25;
	AO = mix(0.45 + 0.55 * COLOR.g, 1.0, cover * 0.6);
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(n - 0.5, 0.35 * cover, noise3(local * 11.0) - 0.5, 0.0)).xyz * 0.6);
	if (!FRONT_FACING) ALBEDO *= 0.35;
}
