// Noise and small helpers shared by the shaders of the scenery. With LITE defined (see ShaderKit) every shader is a simpler one.

float hash11(float p) { p = fract(p * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }
float hash21(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
vec2 hash22(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return fract((q.xx + q.yz) * q.zy); }
float hash31(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.zyx + 31.32); return fract((p.x + p.y) * p.z); }

float noise2(vec2 p)
{
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1, 0)), f.x), mix(hash21(i + vec2(0, 1)), hash21(i + vec2(1, 1)), f.x), f.y);
}

#ifdef LITE
// only waves, for a fifth of the work
float noise3(vec3 p)
{
	vec3 s = sin(p * vec3(2.3, 2.7, 2.5) + p.yzx * vec3(1.3, -1.7, 1.1));
	return 0.5 + 0.25 * (s.x * s.y + s.z);
}
#else
float noise3(vec3 p)
{
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash31(i), hash31(i + vec3(1, 0, 0)), f.x), mix(hash31(i + vec3(0, 1, 0)), hash31(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash31(i + vec3(0, 0, 1)), hash31(i + vec3(1, 0, 1)), f.x), mix(hash31(i + vec3(0, 1, 1)), hash31(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
#endif

float fbm2(vec2 p) { return 0.53 * noise2(p) + 0.27 * noise2(p * 2.03 + 7.1) + 0.13 * noise2(p * 4.1 + 3.7) + 0.07 * noise2(p * 8.3 + 1.9); }

vec3 to_linear(vec3 c) { return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045))); }
float luma(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }

// Tilts a view-space normal by the slope of a height (metres) seen on the screen: bumps without tangents.
vec3 bump(vec3 normal, vec3 vertex, float height)
{
	vec3 dx = dFdx(vertex), dy = dFdy(vertex);
	vec3 a = cross(dy, normal), b = cross(normal, dx);
	float det = dot(dx, a);
	vec3 slope = sign(det) * (dFdx(height) * a + dFdy(height) * b);
	return normalize(abs(det) * normal - slope);
}

// How much of an object shows: it fades out once the camera is past a plane ("plane": horizontal normal, limit in metres).
float shown_from(vec3 camera, vec3 plane) { return 1.0 - smoothstep(plane.z - 0.35, plane.z, dot(camera.xz, plane.xy)); }

// A pixel pattern for fading opaque things.
float dither(vec2 pixel) { return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715)))); }
