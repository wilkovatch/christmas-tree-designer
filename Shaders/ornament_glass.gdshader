shader_type spatial;
// Drawn after everything solid, over a copy of the picture, bending and tinting it. It writes depth, so that glass in front
// of glass needs no sorting.
render_mode cull_back, depth_draw_always;

#include "res://Shaders/ornament_common.gdshaderinc"

#ifndef LITE
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
#endif

varying vec3 v_reflection;
varying float v_solid;

void fragment()
{
	int part = int(COLOR.a * 255.0 / 20.0 + 0.5) - 1;
	float relief = 0.0, mask = 0.0;
	if (part == 0) mask = pattern_mask(relief);
	else if (part == 1 || part == 5) mask = 1.0;
	else if (part == 4)
	{
		float x = UV.y * 5.2 + UV.x;
		mask = 1.0 - max(inside(wave(x), 0.17, 0.34), inside(abs(wave(x) - 0.33), 0.03, 0.06));
	}
	bool solid = part == 2 || part == 3;
	vec3 color = solid ? to_linear(COLOR.rgb) : mix(v_main, v_second, mask) * mix(1.0, COLOR.r, 0.5);
	vec3 normal = normalize(NORMAL);
	float facing = clamp(dot(normal, VIEW), 0.0, 1.0), rim = 1.0 - facing;

	vec3 toward_tree = -normalize(vec3(v_world.x, 0.0, v_world.z) + vec3(1e-5, 0.0, 0.0));
	vec3 n = (INV_VIEW_MATRIX * vec4(normal, 0.0)).xyz, view = (INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz, mirrored = reflect(-view, n);
	float hidden = smoothstep(-0.1, 0.9, dot(mirrored, toward_tree)) * 0.5;
	float metallic = part == 2 ? 0.85 : 0.0, roughness = part == 2 ? 0.24 : (part == 3 ? 0.75 : mix(0.05, 0.7, relief));
	vec3 mirror = fresnel(mix(vec3(0.06), color, metallic), facing);
	vec3 small_lights, far_lights;
	v_reflection = surroundings(mirrored, roughness * 0.9, small_lights) * mirror * (1.0 - hidden);
	small_lights *= mirror * (1.0 - hidden);
	// the inside of the far wall mirrors too, upside down
	if (!solid)
	{
		v_reflection += surroundings(reflect(-view, normalize(-n + view * 0.3)), 0.12, far_lights) * color * 0.16;
		small_lights += far_lights * color * 0.16;
	}
	// the share of the light that the glass itself scatters
	v_solid = solid ? 1.0 : mix(0.16, 0.8, max(mask * (part == 0 ? 1.0 : 0.0), relief)) * (0.55 + 0.45 * rim);

#ifdef LITE
	// without a copy of the picture: simply see-through
	if (!solid)
	{
		ALPHA = clamp(0.3 + 0.5 * rim + 0.6 * max(relief, mask * (part == 0 ? 0.7 : 0.0)), 0.0, 1.0);
		EMISSION = color * (0.25 + rim) * room_light * 0.5;
	}
	else { ALPHA = 1.0; EMISSION = vec3(0.0); }
#else
	if (!solid)
	{
		// a thin shell bends the picture only near its rim; there it is also seen through more glass
		float half_height = v_scale * body_extent * abs(PROJECTION_MATRIX[1][1]) / max(-VERTEX.z, 0.01) * 0.5;
		vec2 bend = normal.xy * vec2(1.0, -1.0) * vec2(VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.0) * half_height * (0.18 + 0.75 * rim * rim);
		vec3 behind = textureLod(screen, SCREEN_UV - bend, 1.0).rgb;
		vec3 tint = mix(vec3(1.0), color / max(max(color.r, max(color.g, color.b)), 0.02) * 0.97, 0.90);
		float thickness = mix(0.8, 2.6, rim * rim);
		EMISSION = min(behind, vec3(4.0)) * pow(max(tint, vec3(0.02)), vec3(thickness)) * mix(vec3(1.0), 1.0 - mirror, 0.8) * (1.0 - 0.75 * max(relief, mask * (part == 0 ? 0.7 : 0.0)));
		EMISSION += color * pow(rim, 2.5) * room_light * 0.5;
	}
	else EMISSION = vec3(0.0);
#endif
	EMISSION += (v_reflection + small_lights) * room_light;
	if (glow > 0.0 && !solid) EMISSION += color * COLOR.g * glow * (0.25 + 0.55 * facing * facing + 0.8 * pow(rim, 3.0));

	ALBEDO = color * v_solid;
	NORMAL = normal;
	ROUGHNESS = roughness;
	METALLIC = metallic;
	SPECULAR = 0.6;
}

void light()
{
	// a bulb that touches an ornament would burn it out
	float near = ATTENUATION / (1.0 + ATTENUATION * 0.05);
	// limited near the light: a glowing topper has one inside
	vec3 received = LIGHT_COLOR * min(ATTENUATION, 4.0) / PI;
	float lambert = dot(NORMAL, LIGHT);
	// light also comes through from behind and collects at the rim
	float rim = pow(1.0 - max(dot(NORMAL, VIEW), 0.0), 2.0);
	DIFFUSE_LIGHT += received * mix(0.35 + 0.35 * abs(lambert) + 0.9 * rim, max(lambert, 0.0), step(0.99, v_solid));
	vec3 h = normalize(VIEW + LIGHT);
	vec3 shine = fresnel(mix(vec3(0.07), ALBEDO, METALLIC), max(dot(VIEW, h), 0.0)) * highlight(NORMAL, VIEW, LIGHT, ROUGHNESS);
	// the glint on the far wall
	if (v_solid < 0.99) shine += ALBEDO * highlight(normalize(-NORMAL + VIEW * 0.9), VIEW, LIGHT, 0.16);
	SPECULAR_LIGHT += shine * LIGHT_COLOR * near * SPECULAR_AMOUNT * 2.0;
	SPECULAR_LIGHT += v_reflection * received * (0.35 + 0.35 * lambert);
}
