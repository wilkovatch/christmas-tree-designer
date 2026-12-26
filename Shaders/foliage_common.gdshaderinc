// Noise, snow, glitter and the lighting shared by everything the tree is made of. All positions are in world space.

uniform vec3 snow_color : source_color = vec3(0.95, 0.97, 1.0);
uniform float snow : hint_range(0, 1) = 0.0;
uniform float sparkle : hint_range(0, 1) = 0.0;
// brightness of the flashes that no lamp in particular causes
uniform float sparkle_light = 1.0;

// for light(): how far light wraps around, how much shines through from behind, and the glitter of this pixel (w: strength)
varying vec3 v_through;
varying float v_wrap;
varying float v_shine;
varying vec4 v_glitter;

vec3 hash3(vec3 p) {
	uvec3 q = uvec3(ivec3(floor(p))) * uvec3(1597334673u, 3812015801u, 2798796415u);
	uint n = (q.x ^ q.y ^ q.z);
	uvec3 h = n * uvec3(1597334673u, 3812015801u, 2798796415u);
	h ^= h >> 16u;
	h *= 2654435769u;
	h ^= h >> 15u;
	return vec3(h) / 4294967295.0;
}

float hash1(vec3 p) { return hash3(p).x; }

float noise(vec3 p) {
	vec3 i = floor(p), f = p - i;
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash1(i), hash1(i + vec3(1, 0, 0)), f.x), mix(hash1(i + vec3(0, 1, 0)), hash1(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash1(i + vec3(0, 0, 1)), hash1(i + vec3(1, 0, 1)), f.x), mix(hash1(i + vec3(0, 1, 1)), hash1(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

float fbm(vec3 p) { return 0.55 * noise(p) + 0.3 * noise(p * 2.03 + 7.1) + 0.15 * noise(p * 4.1 + 3.7); }

// A flake of glitter for a cell (any coordinates that stay with the surface): xyz its own direction, w its strength, 0 for most cells.
vec4 flake(vec3 cell, float share) {
	vec3 h = hash3(cell);
	float on = step(h.x, share);
	vec3 k = hash3(cell + 91.0);
	return vec4(normalize(k - 0.5 + 1e-4), on * (0.4 + 0.6 * h.y));
}

// Round flakes strewn over a surface: at most one in each unit of p.
vec4 strewn(vec3 p, float share) {
	return flake(p, share) * vec4(1.0, 1.0, 1.0, step(distance(fract(p), vec3(0.5)), 0.48));
}

// How brightly a flake flashes towards a direction: a thin beam that comes back every few degrees.
float flash(vec4 which, vec3 way) {
	float c = max(cos(dot(which.xyz, way) * 45.0 + which.w * 40.0), 0.0);
	c *= c; c *= c; c *= c;
	return c * c * which.w;
}

// The flashes seen from an eye direction, slightly coloured, for EMISSION.
vec3 glitter(vec4 which, vec3 to_eye) {
	vec3 tint = mix(vec3(1.0, 0.92, 0.8), vec3(0.85, 0.93, 1.0), fract(which.w * 17.0));
	return tint * flash(which, to_eye) * sparkle_light * 7.0;
}

void light() {
	// most lamps nearby do not reach this spot: hundreds of bulbs are around, so nothing is worked out that would come to nothing
	if (ATTENUATION > 0.0) {
		float facing = dot(NORMAL, LIGHT);
		vec3 lit = LIGHT_COLOR * ATTENUATION;
		DIFFUSE_LIGHT += lit / PI * (clamp((facing + v_wrap) / ((1.0 + v_wrap) * (1.0 + v_wrap)), 0.0, 1.0) + v_through * clamp(-facing, 0.0, 1.0));
#ifndef LITE
		if (facing > 0.0 || v_glitter.w > 0.0) {
			vec3 way = normalize(LIGHT + VIEW);
			float a = max(ROUGHNESS * ROUGHNESS, 0.02), a2 = a * a, n = clamp(dot(NORMAL, way), 0.0, 1.0), h = clamp(dot(LIGHT, way), 0.0, 1.0);
			float d = n * n * (a2 - 1.0) + 1.0;
			vec3 f0 = mix(vec3(0.04 * v_shine), ALBEDO, METALLIC);
			SPECULAR_LIGHT += lit * clamp(facing, 0.0, 1.0) * f0 * a2 / (PI * d * d) / (4.0 * max(h * h, 0.1) * (ROUGHNESS + 0.5));
			if (v_glitter.w > 0.0) SPECULAR_LIGHT += lit * flash(v_glitter, (INV_VIEW_MATRIX * vec4(way, 0.0)).xyz) * 5.0;
		}
#endif
	}
}
