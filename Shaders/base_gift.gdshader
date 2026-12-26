shader_type spatial;
// Wrapping paper on boxes and round boxes of any size (a scaled unit mesh). Instance colour: the paper; custom data: pattern, chance, round.
#include "res://Shaders/room_common.gdshaderinc"

varying vec3 at;
varying flat vec3 size;
varying vec3 side;
varying flat vec4 info;

void vertex()
{
	size = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
	at = VERTEX * size;
	side = NORMAL;
	info = INSTANCE_CUSTOM;
}

float soft(float d, float w) { return smoothstep(w, -w, d); }

float star(vec2 p, float points, float outer, float inner)
{
	float a = atan(p.x, p.y), k = PI / points;
	a = abs(mod(a, 2.0 * k) - k) / k;
	return length(p) - mix(inner, outer, a);
}

void fragment()
{
	vec3 n = abs(side), paper = to_linear(COLOR.rgb);
	vec2 p = n.y > 0.7 ? at.xz : info.z > 0.5 ? vec2(atan(at.z, at.x) * size.x * 0.5, at.y) : n.x > n.z ? at.zy : at.xy;
	int pattern = int(round(info.x * 8.0));
	float bright = luma(paper), w = max(length(fwidth(p)) * 0.6, 0.0004), ink = 0.0;
	// the print is a paler or a deeper tone of the paper, sometimes gold or white
	vec3 print = bright > 0.35 ? paper * vec3(0.52, 0.46, 0.44) : mix(paper * 2.2, vec3(0.75), 0.18);
	bool gold = info.y > 0.62;
	if (gold) print = bright > 0.35 ? vec3(0.62, 0.38, 0.12) : vec3(0.95, 0.66, 0.26);
	vec2 q;
	switch (pattern)
	{
		case 1: // slanted stripes
			q = vec2((p.x + p.y) * 0.7071 / 0.034, 0.0);
			ink = soft(abs(fract(q.x) - 0.5) - 0.2, w / 0.034);
			break;
		case 2: // dots
			q = p / 0.036; q.x += 0.5 * mod(floor(q.y), 2.0);
			ink = soft(length(fract(q) - 0.5) * 0.036 - 0.0072, w);
			break;
		case 3: // snowflakes
		{
			q = p / 0.062; q.x += 0.5 * mod(floor(q.y), 2.0);
			q = (fract(q) - 0.5) * 0.062;
			float a = atan(q.y, q.x), r = length(q), k = TAU / 6.0;
			a = abs(mod(a, k) - k * 0.5);
			vec2 b = vec2(cos(a), sin(a)) * r;
			ink = max(soft(max(abs(b.y) - 0.0012, r - 0.021), w), soft(max(abs(b.x * 0.5 + abs(b.y) * 0.866 - 0.010) - 0.001, r - 0.017), w));
			break;
		}
		case 4: // stars
			q = p / 0.052; q.x += 0.5 * mod(floor(q.y), 2.0);
			ink = soft(star((fract(q) - 0.5) * 0.052, 5.0, 0.0135, 0.0058), w);
			break;
		case 5: // tartan
		{
			vec2 g = abs(fract(p / 0.07) - 0.5) * 0.07;
			ink = 0.45 * soft(g.x - 0.010, w) + 0.45 * soft(g.y - 0.010, w);
			vec2 l = abs(g - 0.023);
			ink += 0.5 * max(soft(l.x - 0.0011, w), soft(l.y - 0.0011, w));
			break;
		}
		case 6: // little firs
		{
			q = p / vec2(0.044, 0.058); q.x += 0.5 * mod(floor(q.y), 2.0);
			q = (fract(q) - 0.5) * vec2(0.044, 0.058);
			float y = (q.y + 0.014) / 0.032, t = fract(y * 3.0);
			float half_width = (0.0125 - 0.0085 * clamp(y, 0.0, 1.0)) * (1.15 - 0.55 * t);
			ink = soft(abs(q.x) - half_width, w) * step(0.0, y) * step(y, 1.0);
			ink = max(ink, soft(max(abs(q.x) - 0.0016, abs(q.y + 0.017) - 0.0035), w));
			break;
		}
		case 7: // zigzags
		{
			float z = abs(fract(p.x / 0.036) - 0.5) * 0.036;
			ink = soft(abs(fract((p.y + z) / 0.030) - 0.5) * 0.030 - 0.0042, w);
			break;
		}
	}
	vec3 c = mix(paper, print, clamp(ink, 0.0, 1.0) * (pattern == 5 ? 0.7 : 0.88));
	ALBEDO = c;
	METALLIC = gold ? ink * 0.7 : 0.0;
	ROUGHNESS = mix(0.42, 0.30, info.y) + 0.12 * noise3(at * 40.0);
	SPECULAR = 0.45;
#ifndef LITE
	// the paper is not quite flat, and creased at the edges
	NORMAL = bump(NORMAL, VERTEX, (noise3(at * 26.0 + info.y * 50.0) * 0.0016 + noise3(at * 70.0) * 0.0005) * clamp(1.0 - w * 150.0, 0.0, 1.0));
#endif
}
