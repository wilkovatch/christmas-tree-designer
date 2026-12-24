shader_type spatial;
// A felt tree skirt: a fluffy trim and embroidered snowflakes along it. UV: around, 0 at the trunk to 1 at the rim.
render_mode cull_disabled;
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 cloth : source_color = vec3(0.6, 0.1, 0.1);
uniform vec3 trim : source_color = vec3(0.95, 0.92, 0.88);
uniform float radius = 0.7;
uniform float band = 0.07; // width of the trim
varying vec3 local;

void vertex() { local = VERTEX; }

float flake(vec2 p, float size)
{
	float r = length(p), a = atan(p.y, p.x), w = max(fwidth(r), 0.0006) + 0.0006;
	float k = TAU / 6.0;
	a = abs(mod(a + k * 0.5, k) - k * 0.5);
	vec2 q = vec2(cos(a), sin(a)) * r;
	float arm = max(q.y - 0.0016, q.x - size);
	for (float i = 1.0; i <= 2.0; i++)
	{
		vec2 b = q - vec2(size * (0.28 + 0.27 * i), 0.0);
		b = vec2(b.x * 0.5 + b.y * 0.866, abs(-b.x * 0.866 + b.y * 0.5));
		arm = min(arm, max(b.y - 0.0014, max(-b.x, b.x - size * (0.42 - 0.1 * i))));
	}
	return smoothstep(w, -w, arm);
}

void fragment()
{
	float r = UV.y * radius, d = radius - r, w = fwidth(r) + 0.001;
	float edge = band + 0.004 * sin(UV.x * 300.0) * sin(UV.x * 171.0);
	float fluffy = smoothstep(edge + w, edge - w, d);
	vec3 c = cloth * (0.86 + 0.22 * noise2(local.xz * 24.0) + 0.12 * (noise2(local.xz * 420.0) - 0.5));
	// embroidery: large and small flakes in turns, dots between, a stitched line on both sides
	float ring = radius - band - 0.085, count = max(round(TAU * ring / 0.17), 6.0), cell = UV.x * count, id = floor(cell);
	vec2 p = vec2((fract(cell) - 0.5) * TAU * r / count, r - ring);
	float thread = flake(p, mod(id, 2.0) < 0.5 ? 0.052 : 0.034);
	thread = max(thread, smoothstep(0.0055 + w, 0.0055 - w, length(vec2(abs(p.x) - TAU * ring / count * 0.5, p.y))));
	float dash = smoothstep(0.35, 0.45, abs(fract(UV.x * count * 9.0) - 0.5) * 2.0);
	thread = max(thread, smoothstep(0.0014 + w, 0.0014 - w, abs(abs(p.y) - 0.068)) * dash);
	thread *= step(0.14, ring) * step(0.02, r) * (1.0 - fluffy);
	c = mix(c, trim * 0.92, thread);
	float fur = fbm2(local.xz * 85.0);
	c = mix(c, trim * (0.62 + 0.55 * fur), fluffy);
	ALBEDO = c;
	float close = clamp(1.0 - length(fwidth(local)) * 60.0, 0.0, 1.0);
	NORMAL = bump(NORMAL, VERTEX, (fluffy * fur * 0.012 + thread * 0.0012 + noise2(local.xz * 420.0) * 0.0004) * close);
	ROUGHNESS = 0.95;
	SPECULAR = 0.15;
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO += c * rim * 0.45;
}
