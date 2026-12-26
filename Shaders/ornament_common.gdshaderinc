// Shared by the opaque, the glass and the ghost shader of the ornaments and toppers: the colours packed into the
// instance data, the vertex stage, the patterns, and a make-believe room for the reflections.

uniform int finish = 0;             // Finish: glossy, satin, matte, glitter, glass
uniform int mapping = 0;            // OrnamentModel.Mappings: ball, flat, box, turned
uniform vec3 body_center = vec3(0.0);
uniform float body_extent = 0.5;    // half the height of the body
uniform float glow = 0.0;           // light from inside (toppers)
uniform float room_light = 0.3;     // how bright the surroundings are without the tree's own lights
uniform int place = 0;              // SettingType: room, forest, studio

varying flat vec3 v_main;
varying flat vec3 v_second;
varying flat int v_pattern;
varying flat float v_seed;
varying flat float v_scale;
varying vec3 v_p;
varying vec3 v_n;
varying vec3 v_world;

vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }

vec3 unpack(uint rgb) { return to_linear(vec3(uvec3(rgb >> 16u, rgb >> 8u, rgb) & uvec3(255u)) / 255.0); }

// the 15 bits in a number, see OrnamentInstances
uint bits(float number)
{
	uint half_bits = packHalf2x16(vec2(number, 0.0)) & 65535u;
	return ((half_bits & 32767u) - 1024u) | ((half_bits >> 15u) << 14u);
}

float hash1(float n) { return fract(sin(n * 91.3458) * 47453.5453); }
vec3 hash3(vec3 p)
{
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.xxy + p.yxx) * p.zyx);
}
float noise3(vec3 p)
{
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = mix(mix(hash3(i).x, hash3(i + vec3(1, 0, 0)).x, f.x), mix(hash3(i + vec3(0, 1, 0)).x, hash3(i + vec3(1, 1, 0)).x, f.x), f.y);
	float b = mix(mix(hash3(i + vec3(0, 0, 1)).x, hash3(i + vec3(1, 0, 1)).x, f.x), mix(hash3(i + vec3(0, 1, 1)).x, hash3(i + vec3(1, 1, 1)).x, f.x), f.y);
	return mix(a, b, f.z);
}

// 1 where value < limit, with an edge one pixel wide; fades to the average when the pattern gets smaller than the pixels
float inside(float value, float limit, float average)
{
	float w = max(fwidth(value), 1e-5);
	return mix(clamp((limit - value) / w + 0.5, 0.0, 1.0), average, smoothstep(0.35, 1.0, w));
}
// the distance from the middle of a repeated band, 0 to 0.5
float wave(float x) { return abs(fract(x) - 0.5); }

// The share of the second colour. relief is the snow's thickness.
float pattern_mask(out float relief)
{
	relief = 0.0;
	if (v_pattern == 0) return 0.0;
	vec3 q = (v_p - body_center) / body_extent;
	bool turned = mapping == 0 || mapping == 3;
	vec2 flat_q = q.xy;
	if (mapping == 2) { vec3 n = abs(v_n); flat_q = n.z > max(n.x, n.y) ? q.xy : (n.x > n.y ? q.zy : q.xz); }
	float around = atan(q.z, q.x) / TAU, r = length(q.xz);
	float height = mapping == 0 ? asin(clamp(q.y / max(length(q), 1e-4), -1.0, 1.0)) / (PI / 2.0) : q.y;
	float m = 0.0;
	if (v_pattern == 1) // stripes
	{
		float x = turned ? around * 10.0 : flat_q.x * 3.0 + 0.5;
		m = max(inside(wave(x), 0.16, 0.32), inside(abs(wave(x) - 0.27), 0.022, 0.05));
	}
	else if (v_pattern == 2) // bands
	{
		float y = height * 2.0 + 0.5, d = wave(y);
		m = max(inside(d, 0.15, 0.3), inside(abs(d - 0.235), 0.022, 0.05));
	}
	else if (v_pattern == 3) // dots
	{
		if (mapping == 0)
		{
			// rings of dots, as many in each as fit
			float rows = 7.0, latitude = height * PI / 2.0, step_size = PI / rows;
			float row = floor(latitude / step_size + rows / 2.0), middle = (row + 0.5 - rows / 2.0) * step_size;
			float count = max(floor(TAU * cos(middle) / step_size + 0.3), 1.0);
			float at = around * count + 0.5 * mod(row, 2.0);
			float angle = (floor(at) + 0.5 - 0.5 * mod(row, 2.0)) / count * TAU;
			vec3 dot_way = vec3(cos(angle) * cos(middle), sin(middle), sin(angle) * cos(middle));
			m = inside(distance(normalize(q), dot_way), 0.135, 0.15);
		}
		else if (mapping == 3)
		{
			float rows = 3.2, row = floor(q.y * rows), y = (fract(q.y * rows) - 0.5) / rows, count = 7.0;
			float at = around * count + 0.5 * mod(row, 2.0), gap = TAU * r / count;
			m = inside(length(vec2((fract(at) - 0.5) * gap, y)), min(0.105, gap * 0.33), 0.15);
		}
		else
		{
			vec2 grid = vec2(flat_q.x * 2.9, flat_q.y * 3.35);
			grid.x += 0.5 * mod(floor(grid.y), 2.0);
			m = inside(length((fract(grid) - 0.5) / vec2(2.9, 3.35)), 0.092, 0.25);
		}
	}
	else if (v_pattern == 4) // swirl
	{
		float x = turned ? around * 6.0 + height * 1.6 : atan(flat_q.y, flat_q.x) / TAU * 6.0 + sqrt(length(flat_q) + 0.02) * 2.6;
		m = max(inside(wave(x), 0.17, 0.34), inside(abs(wave(x) - 0.28), 0.024, 0.05));
	}
	else if (v_pattern == 5) // diamonds
	{
		vec2 uv;
		if (turned)
		{
			// on a ball the lozenges get smaller towards the poles instead of longer
			float y = mapping == 0 ? log(tan(PI / 4.0 + clamp(height, -0.97, 0.97) * PI / 4.0)) : q.y * 1.7;
			uv = vec2(around * 10.0, y * 10.0 / TAU * 0.72);
		}
		else uv = flat_q * vec2(2.4, 1.7);
		float a = fract(uv.x + uv.y), b = fract(uv.x - uv.y);
		float da = min(a, 1.0 - a), db = min(b, 1.0 - b);
		// chequered lozenges: which half of each diagonal band
		float ca = abs(fract((uv.x + uv.y) * 0.5) - 0.5) - 0.25, cb = abs(fract((uv.x - uv.y) * 0.5) - 0.5) - 0.25;
		float wa = max(fwidth(ca), 1e-5), wb = max(fwidth(cb), 1e-5);
		float sa = clamp(ca / wa + 0.5, 0.0, 1.0), sb = clamp(cb / wb + 0.5, 0.0, 1.0);
		m = mix(sa * sb + (1.0 - sa) * (1.0 - sb), 0.5, smoothstep(0.3, 0.8, max(wa, wb) * 2.0));
	}
	else // snow: a cap on top and flakes in the air
	{
		float up = mapping == 0 ? q.y / max(length(q), 1e-4) : mix(q.y, v_n.y, 0.45);
		float n = noise3(v_p * 9.0 + v_seed * 31.0) * 0.6 + noise3(v_p * 21.0 + v_seed * 17.0) * 0.3;
		float drip = 0.34 + (n - 0.45) * 0.75;
		float cap = smoothstep(drip - 0.03 - fwidth(up), drip + 0.03 + fwidth(up), up);
		relief = cap;
		vec3 cell = v_p * 8.0 + v_seed * 7.0, id = floor(cell), h = hash3(id + 3.0);
		vec3 off = fract(cell) - (0.32 + 0.36 * hash3(id));
		float flake = inside(length(off), 0.10 + 0.13 * h.x, 0.02) * step(0.35, h.y);
		m = max(cap, flake);
	}
	return m;
}

// --- the room that shiny things reflect ---

float soft_box(vec2 p, vec2 size, float blur)
{
	vec2 d = smoothstep(size + blur, size - blur, abs(p));
	return d.x * d.y;
}

// What is seen in a direction of the world, softened by blur (radians). About 1 = the brightness of a white wall. The small
// lights in the room are kept apart.
vec3 surroundings(vec3 d, float blur, out vec3 small_lights)
{
	float up = d.y, lon = atan(d.z, d.x), soft = blur + 0.03;
	vec3 low = vec3(0.12, 0.06, 0.03), wall = vec3(0.22, 0.145, 0.095), high = vec3(0.31, 0.24, 0.17), pane = vec3(1.9, 2.1, 2.5), bulbs = vec3(4.6, 2.5, 1.0);
	if (place == 1) { low = vec3(0.34, 0.40, 0.52); wall = vec3(0.10, 0.14, 0.19); high = vec3(0.20, 0.30, 0.48); }
	else if (place == 2) { low = vec3(0.20); wall = vec3(0.30); high = vec3(0.42); pane = vec3(3.0); }
	vec3 c = mix(low, wall, smoothstep(-0.30 - soft, -0.18 + soft, up));
	c = mix(c, high, smoothstep(0.25 - soft, 0.75 + soft, up));
	// two tall windows with crosses, on opposite sides (softboxes in the studio, the moon in the forest)
	vec2 w = vec2((fract(lon / PI - 0.72) - 0.5) * PI, up - 0.50);
	if (place == 1) c += vec3(2.6, 2.9, 3.4) * smoothstep(0.13 + soft, 0.13 - soft * 0.7, length(w)) * 0.02 / (0.02 + blur * blur);
	else
	{
		float window = soft_box(w, vec2(0.36, 0.27), soft);
		if (place == 0) window *= 1.0 - 0.9 * max(smoothstep(0.028 + soft, 0.012, abs(w.x)), smoothstep(0.020 + soft, 0.010, abs(w.y))) * exp(-blur * 14.0);
		c += pane * window * 0.12 / (0.12 + blur * blur);
	}
	small_lights = vec3(0.0);
#ifndef LITE
	// small warm lights scattered around the room, some near and large, most far and small
	if (place != 2)
	{
		for (int i = 0; i < 2; i++)
		{
			vec2 grid = i == 0 ? vec2(11.0, 4.7) : vec2(7.0, 3.1), x = vec2(lon / TAU * grid.x + float(i) * 0.37, up * grid.y + float(i) * 0.4), id = floor(x);
			float h = hash1(mod(id.x, grid.x) + id.y * 17.0 + float(i) * 40.0 + 1.0), k = hash1(h * 71.0 + 3.0), m = hash1(k * 53.0 + 7.0), large = hash1(m * 37.0 + 5.0);
			vec2 p = (x - id - vec2(0.2 + 0.6 * k, 0.2 + 0.6 * m)) * vec2(TAU, 1.0) / grid;
			p.x *= sqrt(max(1.0 - up * up, 0.05));
			float size = 0.013 + 0.032 * large * large + blur * 0.45;
			small_lights += bulbs * exp(-dot(p, p) / (size * size)) * step(0.6, h) * smoothstep(0.75, 0.6, abs(up)) * 0.0009 / (0.0009 + blur * blur * 0.35) * (place == 1 ? 0.6 : 1.0);
		}
	}
#endif
	return c;
}

// --- light ---

vec3 fresnel(vec3 f0, float cosine) { return f0 + (1.0 - f0) * pow(clamp(1.0 - cosine, 0.0, 1.0), 5.0); }

// GGX with the visibility term; small lights on lacquer stay small dots without becoming endlessly bright
float highlight(vec3 n, vec3 v, vec3 l, float roughness)
{
	vec3 h = normalize(v + l);
	float a = max(roughness * roughness, 0.004), nh = max(dot(n, h), 0.0), nl = max(dot(n, l), 0.0), nv = max(dot(n, v), 0.05);
	float d = nh * nh * (a * a - 1.0) + 1.0;
	float k = a * 0.5 + 0.05;
	return min(a * a / (PI * d * d), 260.0) * 0.25 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k)) * nl;
}

void vertex()
{
	uint a = bits(INSTANCE_CUSTOM.x), b = bits(INSTANCE_CUSTOM.y), c = bits(INSTANCE_CUSTOM.z), d = bits(INSTANCE_CUSTOM.w);
	v_main = unpack((a << 9u) | (b & 511u));
	v_second = unpack(((b >> 9u) << 18u) | (c << 3u) | (d & 7u));
	v_pattern = int((d >> 3u) & 7u);
	v_seed = float(d >> 6u) / 512.0;
	v_scale = length(MODEL_MATRIX[1].xyz);
	v_p = VERTEX;
	v_n = NORMAL;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
