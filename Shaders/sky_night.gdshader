shader_type spatial;
// The winter sky, on a dome around everything: stars, a moon and northern lights.
render_mode unshaded, cull_front, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Shaders/room_common.gdshaderinc"

#ifdef LITE
const float CURTAINS = 1.0;
#else
const float CURTAINS = 2.0;
#endif
uniform vec3 horizon = vec3(0.05, 0.09, 0.17);
uniform vec3 zenith = vec3(0.005, 0.01, 0.03);
uniform vec3 moon_way = vec3(-0.7, 0.4, -0.5);
uniform float stars = 1.0;
uniform float aurora = 1.0;
varying vec3 way;

void vertex() { way = VERTEX; }

float star_layer(vec3 d, float scale, float share, float size)
{
	// cells on a cube around the camera
	vec3 a = abs(d);
	vec2 p = a.x > a.y && a.x > a.z ? d.yz / a.x : a.y > a.z ? d.xz / a.y : d.xy / a.z;
	float face = a.x > a.y && a.x > a.z ? sign(d.x) : a.y > a.z ? 2.0 + sign(d.y) : 6.0 + sign(d.z);
	p *= scale;
	vec2 cell = floor(p), h = hash22(cell + face * 17.0);
	float r = length(fract(p) - 0.2 - 0.6 * h), w = max(fwidth(p.x), 0.001);
	float bright = pow(hash21(cell + face * 31.0 + 7.0), 6.0) + 0.15;
	float twinkle = 0.8 + 0.2 * sin(TIME * (1.0 + 3.0 * h.x) + h.y * 40.0);
	return step(hash21(cell + face * 5.0), share) * bright * twinkle * smoothstep(size + w, size * 0.3, r) * min(1.0, size * 2.0 / w);
}

void fragment()
{
	vec3 d = normalize(way);
	float up = max(d.y, 0.0);
	vec3 c = mix(horizon, zenith, 1.0 - pow(1.0 - up, 3.5));
	float clear = smoothstep(0.02, 0.30, d.y);
	c += (star_layer(d, 34.0, 0.22, 0.022) * vec3(0.8, 0.88, 1.0) * 2.0 + star_layer(d, 80.0, 0.30, 0.035) * vec3(1.0, 0.92, 0.85) * 0.5) * stars * clear * 1.6;
	// the milky way
	float band = dot(d, normalize(vec3(0.55, 0.45, -0.70)));
	c += vec3(0.05, 0.06, 0.09) * exp(-band * band * 14.0) * fbm2(d.xz * 5.0 + d.y * 3.0) * stars * clear * 0.7;

	// curtains of light above the northern horizon: rays standing on a wandering line
	vec3 light = vec3(0.0);
	float north = smoothstep(0.35, -0.55, d.z);
	if (north > 0.0 && aurora > 0.0)
	{
		for (float i = 0.0; i < CURTAINS; i++)
		{
			float turn = atan(d.x, -d.z), t = TIME * 0.035;
			float line = 0.20 + 0.10 * i + 0.09 * sin(turn * 2.3 + t * 3.0 + i * 2.0) + 0.05 * sin(turn * 5.7 - t * 5.0 + i) + 0.05 * noise2(vec2(turn * 4.0 + t, i));
			float h = (d.y - line) / 0.30;
			float ray = 0.45 + 0.55 * noise2(vec2(turn * 26.0 + sin(t * 4.0 + turn * 9.0) * 1.5, i * 9.0 + t * 6.0));
			float glow = smoothstep(-0.10, 0.03, h) * exp(-max(h, 0.0) * (2.6 + 1.6 * ray)) * ray * (0.35 + 0.65 * noise2(vec2(turn * 1.8 - t * 2.0, 3.0 + i)));
			light += mix(vec3(0.10, 0.85, 0.48), vec3(0.45, 0.20, 0.80), smoothstep(0.05, 0.9, h)) * glow * (1.0 - 0.45 * i);
		}
	}
	c += light * north * aurora;

	float m = dot(d, normalize(moon_way)), angle = acos(clamp(m, -1.0, 1.0));
	vec3 side = normalize(cross(vec3(0, 1, 0), moon_way)), top = cross(normalize(moon_way), side);
	vec2 face = vec2(dot(d, side), dot(d, top)) / 0.036;
	float disc = smoothstep(1.03, 0.97, length(face)) * step(0.0, m);
	vec3 moon = vec3(1.0, 0.96, 0.86) * (1.55 - 0.75 * smoothstep(0.35, 0.75, fbm2(face * 1.7 + 4.0)));
	c = mix(c, moon, disc);
	c += vec3(0.35, 0.45, 0.65) * (exp(-angle * 9.0) * 0.30 + exp(-angle * 2.6) * 0.07) * (1.0 - disc);
	ALBEDO = c;
}
