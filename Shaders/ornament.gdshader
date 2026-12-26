shader_type spatial;
render_mode cull_back;

#include "res://Shaders/ornament_common.gdshaderinc"

varying vec3 v_reflection;
varying float v_grain;

// flakes of glitter, about 0.8 mm: larger ones take over from afar so that they never get smaller than the pixels
vec3 grain(out float shade)
{
	vec3 p = mat3(vec3(0.80, 0.36, -0.48), vec3(-0.60, 0.48, -0.64), vec3(0.0, 0.80, 0.60)) * v_p * v_scale / 0.0008;
	float level = max(log2(length(fwidth(p)) * 0.62), 0.0), from = floor(level);
	vec3 a = hash3(floor(p / exp2(from)) + v_seed * 100.0), b = hash3(floor(p / exp2(from + 1.0)) + v_seed * 100.0 + 9.0);
	vec3 h = smoothstep(0.35, 0.65, level - from) < 0.5 ? a : b;
	shade = h.x;
	return h * 2.0 - 1.0;
}

void fragment()
{
	int part = int(COLOR.a * 255.0 / 20.0 + 0.5) - 1;
	vec3 own = to_linear(COLOR.rgb), color = v_main;
	float roughness, metallic, relief = 0.0, mask = 0.0, tone = COLOR.r, shine = COLOR.g;
	v_grain = 0.0;
	if (part == 0) mask = pattern_mask(relief);
	else if (part == 1 || part == 5) mask = 1.0;
	else if (part == 4)
	{
		float x = UV.y * 5.2 + UV.x;
		mask = 1.0 - max(inside(wave(x), 0.17, 0.34), inside(abs(wave(x) - 0.33), 0.03, 0.06));
	}
	color = mix(v_main, v_second, mask) * tone;

	if (finish == 0) { roughness = 0.07; metallic = 0.55; }
	else if (finish == 1) { roughness = 0.34; metallic = 0.45; }
	else if (finish == 2) { roughness = 0.78; metallic = 0.0; }
	else if (finish == 3) { roughness = 0.36; metallic = 0.55; }
	else { roughness = 0.05; metallic = 0.1; }
	vec3 normal = normalize(NORMAL);
	if (part == 2) { color = own; roughness = 0.24; metallic = 0.85; }
	else if (part == 3) { color = own; roughness = 0.75; metallic = 0.0; }
	else if (part == 5) { roughness = 0.45; metallic = 0.0; }
	else
	{
		if (part == 4) metallic *= 0.25;
		// painted patterns are a little duller than the lacquer
		if (part == 0 && finish < 2) { roughness = mix(roughness, max(roughness, 0.2), mask); metallic *= 1.0 - 0.7 * mask; }
		if (relief > 0.0)
		{
			roughness = mix(roughness, 0.85, relief); metallic *= 1.0 - relief;
			normal = normalize(normal + (vec3(noise3(v_p * 34.0), noise3(v_p * 34.0 + 7.0), noise3(v_p * 34.0 + 15.0)) - 0.5) * 0.5 * relief);
		}
		if (finish == 3 && relief < 0.5)
		{
			float shade;
			normal = normalize(normal + (VIEW_MATRIX * vec4(grain(shade), 0.0)).xyz * 0.62);
			color *= 0.55 + 0.9 * shade;
			v_grain = 1.0;
		}
	}

	vec3 toward_tree = -normalize(vec3(v_world.x, 0.0, v_world.z) + vec3(1e-5, 0.0, 0.0));
	vec3 n = (INV_VIEW_MATRIX * vec4(normal, 0.0)).xyz, view = (INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz, mirrored = reflect(-view, n);
	// the tree itself is what the back of an ornament sees
	float hidden = smoothstep(-0.1, 0.9, dot(mirrored, toward_tree)) * 0.75;
	vec3 tint = mix(vec3(0.04), color, metallic);
	float facing = max(dot(normal, VIEW), 0.0);
	vec3 bounce = fresnel(tint, facing) * mix(1.0, 0.35, smoothstep(0.3, 0.8, roughness));
	if (part != 2 && finish == 0) bounce += 0.05;
	vec3 small_lights;
	v_reflection = surroundings(mirrored, roughness * 0.9, small_lights) * bounce * (1.0 - hidden);

	ALBEDO = color;
	NORMAL = normal;
	ROUGHNESS = roughness;
	METALLIC = metallic;
	AO = 1.0 - 0.6 * smoothstep(-0.1, 1.0, dot(n, toward_tree));
	EMISSION = (v_reflection + small_lights * bounce * (1.0 - hidden)) * room_light;
	if (glow > 0.0 && part != 2 && part != 3) EMISSION += color * shine * glow * mix(0.30, 1.15, facing * facing * facing);
}

void light()
{
	// a bulb that touches an ornament would burn it out
	float near = ATTENUATION / (1.0 + ATTENUATION * 0.05);
	float wrap = ROUGHNESS > 0.7 ? 0.15 : 0.0, lambert = max((dot(NORMAL, LIGHT) + wrap) / (1.0 + wrap), 0.0);
	vec3 received = LIGHT_COLOR * near / PI;
	DIFFUSE_LIGHT += received * lambert;
	vec3 f0 = mix(vec3(0.04), ALBEDO, METALLIC), h = normalize(VIEW + LIGHT);
	float cosine = max(dot(VIEW, h), 0.0);
	vec3 shine = fresnel(f0, cosine) * highlight(NORMAL, VIEW, LIGHT, ROUGHNESS);
#ifndef LITE
	// the clear coat of the lacquer, and the single flakes that happen to face the light
	if (finish == 0) shine += 0.05 * highlight(NORMAL, VIEW, LIGHT, 0.07);
	if (v_grain > 0.5) shine += (ALBEDO + 0.25) * pow(max(dot(NORMAL, h), 0.0), 180.0) * 9.0;
#endif
	SPECULAR_LIGHT += shine * LIGHT_COLOR * near * SPECULAR_AMOUNT;
	// the surroundings are lit by the same lights, so what is mirrored brightens with them
	SPECULAR_LIGHT += v_reflection * received * (0.35 + 0.35 * dot(NORMAL, LIGHT));
}
