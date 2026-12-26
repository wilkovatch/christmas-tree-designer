shader_type spatial;
#ifdef LITE
render_mode diffuse_lambert, specular_disabled;
#endif
// Snow by moonlight: soft drifts, a cold glow in the shadows and grains that flash as the camera moves.
#include "res://Shaders/room_common.gdshaderinc"

uniform vec3 snow : source_color = vec3(0.90, 0.93, 1.0);
uniform float glitter = 1.0;
varying vec3 at;

void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 1)).xyz; }

float drift(vec2 p, float close) { return 0.034 * noise2(p * 0.9) + 0.012 * noise2(p * vec2(3.1, 2.1)) + (0.0035 * noise2(p * 11.0) + 0.0009 * noise2(p * 63.0 + 0.37) * close) * close; }

void fragment()
{
#ifndef LITE
	float away = length(VERTEX), e = 0.012 + away * 0.002;
	float close = 1.0 - smoothstep(1.5, 8.0, away);
	float h = drift(at.xz, close);
	vec2 slope = vec2(drift(at.xz + vec2(e, 0), close) - h, drift(at.xz + vec2(0, e), close) - h) / e;
	vec3 normal = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0)).xyz + vec3(-slope.x, 0, -slope.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0)).xyz);
#endif
	ALBEDO = snow * (0.90 + 0.10 * noise2(at.xz * 2.3));
	ROUGHNESS = 0.8;
	SPECULAR = 0.35;
	BACKLIGHT = vec3(0.10, 0.14, 0.22);
#ifndef LITE
	// sparkles: a few grains are mirrors, each for its own direction of view
	vec3 view = (INV_VIEW_MATRIX * vec4(VIEW, 0)).xyz;
	float light = 0.0;
	for (float i = 0.0; i < 2.0; i++)
	{
		vec2 p = at.xz * (i == 0.0 ? 150.0 : 48.0), cell = floor(p);
		vec2 f = fract(p) - 0.25 - 0.5 * hash22(cell + 5.0);
		float turn = hash21(cell + i * 13.0), flash = pow(max(0.0, sin(turn * 200.0 + dot(view, vec3(31.0, 23.0, 37.0)) * (1.0 + turn))), 40.0);
		float share = i == 0.0 ? 1.0 - smoothstep(2.0, 5.0, away) : smoothstep(2.0, 5.0, away) * (1.0 - smoothstep(12.0, 22.0, away));
		light += step(0.93, turn) * flash * smoothstep(0.22, 0.05, length(f)) * share;
	}
	EMISSION = vec3(0.75, 0.85, 1.0) * light * 2.2 * glitter;
#endif
}
