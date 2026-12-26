shader_type spatial;
// The lamps of the room are not mirrored in the glass as blotches, only the room is.
render_mode specular_disabled;
// What is seen through a window: a snowy night with depth, painted on the pane (object space: x right, y up from the floor, looking to -Z).
#include "res://Shaders/room_common.gdshaderinc"

#ifdef LITE
const float SNOW_LAYERS = 2.0;
#else
const float SNOW_LAYERS = 5.0;
#endif
uniform float snowfall = 0.4;
uniform float seed = 0.0;
uniform vec4 pane = vec4(-0.5, 1.0, 0.5, 2.0); // left, bottom, right, top
instance uniform vec3 hide_a = vec3(0, 0, 1000);

varying vec3 local;
varying vec3 eye;
varying flat float shown;

void vertex()
{
	local = VERTEX;
	eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1)).xyz;
	shown = shown_from(CAMERA_POSITION_WORLD, hide_a);
	if (shown <= 0.0) VERTEX = vec3(0);
}

const vec3 HORIZON = vec3(0.026, 0.050, 0.115), ZENITH = vec3(0.004, 0.009, 0.028), SNOW = vec3(0.058, 0.090, 0.165);

float firs(vec2 p, float spacing, float low, float high, float salt, float ground)
{
	float tree = 0.0;
	for (float i = -1.0; i <= 1.0; i++)
	{
		float cell = floor(p.x / spacing) + i, h = hash11(cell * 1.31 + salt + seed);
		float size = mix(low, high, h), x = p.x - (cell + 0.5 + (hash11(cell + salt * 2.0) - 0.5) * 0.7) * spacing, y = p.y - ground;
		float t = y / size, w = fwidth(p.x) * 1.5;
		float layer = fract(t * 6.0), half_width = size * 0.20 * (1.0 - t) * (1.15 - 0.45 * layer);
		tree = max(tree, step(0.12, h) * smoothstep(half_width + w, half_width - w, abs(x)) * step(t, 1.0) * step(-0.05, t));
	}
	return tree;
}

void fragment()
{
	if (shown < 1.0 && dither(FRAGCOORD.xy) >= shown) discard;
	vec3 d = normalize(local - eye);
	d.z = min(d.z, -0.05);
	vec2 slope = d.xy / -d.z;
	vec3 sky = mix(HORIZON, ZENITH, smoothstep(-0.02, 0.55, d.y));
	// stars and the moon
	vec2 s = slope * 60.0;
	vec2 cell = floor(s), at = hash22(cell + seed);
	float star = smoothstep(0.10, 0.0, length(fract(s) - 0.2 - at * 0.6)) * step(0.80, hash21(cell + 3.0));
	sky += star * vec3(0.7, 0.8, 1.0) * smoothstep(0.02, 0.25, d.y);
	vec2 m = slope - vec2(0.13, 0.20);
	float moon = length(m);
	sky += vec3(0.95, 0.93, 0.82) * 1.5 * smoothstep(0.046, 0.041, moon) * (0.75 + 0.35 * noise2(m * 70.0));
	sky += vec3(0.20, 0.27, 0.42) * exp(-moon * 7.0) * 0.6;
	vec3 c = sky;

	// hills and woods, from far to near
	vec2 p = local.xy + slope * 70.0;
	float ridge = 2.6 + 4.6 * noise2(vec2(p.x * 0.05 + seed, 1.0));
	c = mix(c, mix(SNOW, HORIZON, 0.55), smoothstep(0.15, -0.15, p.y - ridge));
	c = mix(c, vec3(0.013, 0.025, 0.052), firs(p, 2.6, 3.0, 6.0, 5.0, ridge - 1.6) * 0.85);
	p = local.xy + slope * 34.0;
	ridge = 0.2 + 1.3 * noise2(vec2(p.x * 0.09 + seed * 2.0, 7.0));
	c = mix(c, SNOW * 0.9, smoothstep(0.08, -0.08, p.y - ridge));
	c = mix(c, vec3(0.007, 0.014, 0.028), firs(p, 3.4, 3.0, 6.5, 1.0, ridge - 0.4));
	// a cottage with its lights on
	vec2 h = p - vec2(-3.0 + seed * 9.0, 0.1);
	float w = 0.05;
	float body = smoothstep(w, -w, abs(h.x) - 1.9) * smoothstep(w, -w, h.y - 2.2) * step(-0.8, h.y);
	float roof = smoothstep(w, -w, h.y - 2.2 - (2.5 - abs(h.x)) * 0.75) * smoothstep(-w, w, h.y - 2.15) * step(abs(h.x), 2.5);
	c = mix(c, vec3(0.05, 0.035, 0.03), body);
	c = mix(c, SNOW * 1.5, roof);
	vec2 win = vec2(abs(h.x) - 0.95, h.y - 1.1);
	c = mix(c, vec3(1.6, 0.85, 0.28), smoothstep(w, -w, max(abs(win.x) - 0.36, abs(win.y) - 0.45)) * step(0.05, abs(win.x)));
	c += vec3(0.30, 0.15, 0.04) * exp(-length(h - vec2(0, 0.9)) * 0.55) * 0.5;
	p = local.xy + slope * 13.0;
	ridge = -0.7 + 0.9 * noise2(vec2(p.x * 0.16 + seed * 3.0, 3.0));
	c = mix(c, SNOW * (1.1 + 0.25 * noise2(p * 3.0)), smoothstep(0.05, -0.05, p.y - ridge));
	c = mix(c, vec3(0.006, 0.014, 0.026), firs(p, 4.6, 2.2, 4.4, 9.0, ridge - 0.2) * step(3.4, abs(p.x + 1.0)));

	// falling snow in layers
	for (float i = 0.0; i < SNOW_LAYERS; i++)
	{
		float depth = 0.5 + i * i * 0.55 + i * 0.5, size = 0.16 + i * 0.05;
		vec2 q = (local.xy + slope * depth) / size;
		q.y += TIME * (0.45 / size) * (0.85 + 0.08 * i);
		q.x += sin(TIME * 0.35 + i * 2.0) * 0.5 + 0.35 * sin(q.y * 0.6 + i * 3.0);
		vec2 id = floor(q), o = hash22(id + i * 37.0 + seed);
		float r = mix(0.02, 0.055, hash21(id + 11.0)), blur = 0.012 + fwidth(q.x);
		c += vec3(0.26, 0.32, 0.44) * smoothstep(r + blur, r - blur, length(fract(q) - 0.2 - 0.6 * o)) * step(hash21(id + i * 5.0 + 2.0), snowfall * 0.9) * 0.9;
	}

	// frost creeps in from the corners of the glass
	vec2 mid = (pane.xy + pane.zw) * 0.5, reach = (pane.zw - pane.xy) * 0.5;
	vec2 e = reach - abs(local.xy - mid);
	float corner = min(e.x, e.y) + 0.35 * max(e.x, e.y) + 0.10 * fbm2(local.xy * 22.0) - step(local.y, mid.y) * 0.05;
	float frost = smoothstep(0.22, 0.04, corner) * (0.55 + 0.45 * noise2(local.xy * 160.0));
	c = mix(c, vec3(0.10, 0.14, 0.23), frost * 0.75);

	ALBEDO = vec3(0.35) * frost;
	EMISSION = c;
	ROUGHNESS = mix(0.06, 0.8, frost);
	SPECULAR = 0.4;
}
