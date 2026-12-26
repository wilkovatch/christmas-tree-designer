shader_type spatial;
#ifdef LITE
render_mode diffuse_lambert, specular_disabled;
#endif
// Furniture and other props. The vertex colour is the sRGB colour, its alpha the kind of material (Finishes.cs) in twentieths.
#include "res://Shaders/room_common.gdshaderinc"

uniform float lamp = 1.0; // brightness of lamp shades and the like
instance uniform vec3 hide_a = vec3(0, 0, 1000);
instance uniform vec3 hide_b = vec3(0, 0, 1000);

varying flat int kind;
varying vec3 local;
varying flat float shown;
varying vec3 local_normal;

void vertex()
{
	kind = int(round(COLOR.a * 20.0));
	local = VERTEX;
	local_normal = NORMAL;
	shown = shown_from(CAMERA_POSITION_WORLD, hide_a) * shown_from(CAMERA_POSITION_WORLD, hide_b);
	if (shown <= 0.0) VERTEX = vec3(0);
}

// "p": x and y across the grain, z along it
float grain(vec3 p, out float pores)
{
	float wave = noise3(p * vec3(9.0, 9.0, 1.1)) * 3.0;
	float rings = 0.5 + 0.5 * sin((p.x * 55.0 + p.y * 40.0) + wave * 5.0);
	pores = noise3(p * vec3(420.0, 420.0, 14.0));
	return rings * 0.6 + noise3(p * vec3(70.0, 70.0, 3.0)) * 0.4;
}

vec3 picture(vec2 uv, vec3 tint, float seed)
{
	// a small painted winter landscape
	uv.y = 1.0 - uv.y;
	float up = uv.y;
	vec3 c = mix(mix(tint, vec3(0.75, 0.55, 0.38), 0.55), tint * 0.55, smoothstep(0.35, 1.0, up));
	vec2 sun = uv - vec2(0.3 + 0.4 * hash11(seed), 0.72);
	c = mix(c, vec3(0.95, 0.85, 0.62), smoothstep(0.07, 0.055, length(sun)));
	for (float i = 0.0; i < 3.0; i++)
	{
		float ridge = 0.52 - i * 0.13 + 0.16 * noise2(vec2(uv.x * (2.5 + i) + seed * 9.0 + i * 5.0, i)) ;
		float cell = floor(uv.x * (12.0 - i * 3.0)), x = fract(uv.x * (12.0 - i * 3.0)) - 0.5;
		float size = hash11(cell + i * 17.0 + seed * 31.0) * 0.16 + 0.05;
		float fir = step(hash11(cell * 1.7 + i), 0.55) * smoothstep(0.02, 0.0, up - ridge - size * (1.0 - abs(x) * 3.2));
		c = mix(c, tint * (0.32 - 0.08 * i), fir);
		c = mix(c, mix(vec3(0.70, 0.75, 0.80), vec3(0.93, 0.92, 0.90), i / 2.0), smoothstep(0.012, 0.0, up - ridge));
	}
	return c * (0.88 + 0.24 * noise2(uv * vec2(90.0, 40.0)));
}

void fragment()
{
	if (shown < 1.0 && dither(FRAGCOORD.xy) >= shown) discard;
	vec3 c = to_linear(COLOR.rgb);
	float height = 0.0;
	ROUGHNESS = 0.5;
	SPECULAR = 0.4;
	vec3 n = abs(local_normal);
	switch (kind)
	{
		case 1: // paint
			c *= 0.96 + 0.08 * noise3(local * 9.0);
			ROUGHNESS = 0.55 + 0.1 * noise3(local * 30.0);
			break;
		case 2: case 3: case 4: // wood along x, y, z
		{
			vec3 p = kind == 2 ? local.yzx : kind == 3 ? local.xzy : local.xyz;
			float pores, g = grain(p, pores);
			c *= mix(0.62, 1.18, g) * mix(0.8, 1.06, smoothstep(0.15, 0.5, pores));
			ROUGHNESS = 0.48 - 0.12 * g;
			break;
		}
		case 5: // fabric
		{
			float weave = sin(local.x * 1400.0) * sin(local.y * 1400.0 + local.z * 1400.0);
			float close = clamp(1.0 - length(fwidth(local)) * 500.0, 0.0, 1.0);
			c *= (0.9 + 0.2 * noise3(local * 14.0)) * (1.0 + 0.16 * weave * close);
			ROUGHNESS = 0.95;
			SPECULAR = 0.2;
			float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
			c += c * rim * 1.2;
			break;
		}
		case 6: // metal
			METALLIC = 1.0;
			ROUGHNESS = 0.3 + 0.12 * noise3(local * 25.0);
			break;
		case 7: // lamp shade, lit from inside
			ROUGHNESS = 0.9;
			EMISSION = c * lamp * (0.85 + 0.15 * sin(atan(local.x, local.z) * 40.0) * step(n.y, 0.6));
			break;
		case 8: // bricks
		{
			vec2 p = n.x > 0.5 ? local.zy : n.y > 0.5 ? local.xz : local.xy;
			p /= vec2(0.20, 0.066);
			float row = floor(p.y);
			p.x += 0.5 * mod(row, 2.0);
			vec2 cell = floor(p.xy), f = abs(fract(p) - 0.5);
			float mortar = max(smoothstep(0.455, 0.485, f.x), smoothstep(0.38, 0.46, f.y));
			c *= 0.45 + 0.7 * hash21(cell) + 0.3 * noise3(local * 60.0);
			c = mix(c, vec3(0.10, 0.09, 0.08), mortar);
			height = -mortar * 0.006 + noise3(local * 90.0) * 0.002;
			NORMAL = bump(NORMAL, VERTEX, height);
			ROUGHNESS = 0.95;
			break;
		}
		case 9: // marble
		{
			float vein = abs(noise3(local * 4.0 + noise3(local * 9.0) * 1.6) - 0.5);
			c *= mix(0.72, 1.0, smoothstep(0.0, 0.05, vein)) * (0.94 + 0.1 * noise3(local * 3.0));
			ROUGHNESS = 0.4;
			SPECULAR = 0.5;
			break;
		}
		case 10: // charred log, glowing in its cracks
		{
			float crack = abs(noise3(local * vec3(14.0, 60.0, 60.0)) - 0.5);
			float glow = smoothstep(0.07, 0.0, crack) * smoothstep(0.35, 0.8, noise3(local * 11.0 + vec3(0, TIME * 0.15, 0)));
			c *= 0.35 + 0.5 * noise3(local * vec3(20.0, 90.0, 90.0));
			EMISSION = vec3(1.0, 0.13, 0.015) * glow * 3.0;
			ROUGHNESS = 0.95;
			break;
		}
		case 11: // candle flame and small bulbs: always lit
			EMISSION = c * 3.2 * (0.9 + 0.1 * sin(TIME * 9.0 + local.x * 40.0) * sin(TIME * 5.3 + local.z * 31.0));
			c = vec3(0);
			break;
		case 12: // painted picture
			c = to_linear(picture(UV, COLOR.rgb, COLOR.r * 7.0 + COLOR.b * 3.0));
			ROUGHNESS = 0.6;
			break;
		case 13: // greenery
			c *= 0.6 + 0.8 * noise3(local * 45.0);
			ROUGHNESS = 0.7;
			break;
		case 14: // snow
			c *= 0.95 + 0.08 * noise3(local * 8.0);
			ROUGHNESS = 0.85;
			break;
		case 15: // window lit from inside, far away
			EMISSION = c * 2.2 * (0.75 + 0.5 * noise3(local * 3.0));
			c = vec3(0);
			break;
		case 17: // glazed pottery
			c *= 0.9 + 0.2 * noise3(local * vec3(6.0, 40.0, 6.0));
			ROUGHNESS = 0.16;
			SPECULAR = 0.55;
			break;
		case 18: // earth and moss
			c *= 0.4 + 1.1 * noise3(local * 160.0);
			NORMAL = bump(NORMAL, VERTEX, noise3(local * 90.0) * 0.008);
			ROUGHNESS = 1.0;
			break;
		case 19: // mirror
			METALLIC = 1.0;
			ROUGHNESS = 0.02;
			break;
		case 16: // plaster
			ROUGHNESS = 1.0;
			SPECULAR = 0.0;
			break;
	}
	ALBEDO = c;
#ifdef LITE
	METALLIC *= 0.3; // lamps are not mirrored
#endif
}
