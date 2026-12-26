shader_type canvas_item;
render_mode unshaded;

// A pane of dark frosted glass with rounded corners, a light rim and a soft shadow. It is drawn "margin" larger than the
// pane on every side, for the shadow.
#ifndef LITE
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
#endif
uniform vec2 size = vec2(100.0);
uniform float margin = 28.0;
uniform float radius = 16.0;
uniform vec4 tint = vec4(0.063, 0.075, 0.09, 0.8);
uniform float shadow = 0.38;

float box(vec2 p, vec2 half_size, float r)
{
	vec2 q = abs(p) - half_size + r;
	return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

void fragment()
{
	vec2 p = UV * (size + 2.0 * margin) - margin - 0.5 * size;
	float d = box(p, 0.5 * size, radius), pixel = max(fwidth(d), 0.001);
	float inside = clamp(0.5 - d / pixel, 0.0, 1.0);
	vec3 behind = vec3(0.0);
#ifndef LITE
	if (inside > 0.0)
	{
		for (int i = 0; i < 12; i++)
		{
			float a = float(i) * 2.39996, r = sqrt((float(i) + 0.5) / 12.0) * 26.0;
			behind += textureLod(screen, SCREEN_UV + vec2(cos(a), sin(a)) * r * SCREEN_PIXEL_SIZE, 3.5).rgb;
		}
		behind /= 12.0;
	}
#endif
	float top = 1.0 - clamp((p.y + 0.5 * size.y) / 220.0, 0.0, 1.0);
	vec3 glass = mix(behind * 0.8, tint.rgb + 0.022 * top, tint.a);
#ifdef LITE
	glass = tint.rgb + 0.022 * top;
#endif
	float rim = 1.0 - clamp(abs(d + 0.75 * pixel) / pixel, 0.0, 1.0);
	glass += vec3(1.0, 0.86, 0.62) * rim * (0.09 + 0.12 * top);
	float below = box(p - vec2(0.0, 6.0), 0.5 * size, radius);
	float dark = shadow * pow(clamp(1.0 - below / (margin - 6.0), 0.0, 1.0), 2.5);
	COLOR = vec4(mix(vec3(0.0), glass, inside), max(inside, dark * (1.0 - inside))) * vec4(1.0, 1.0, 1.0, COLOR.a);
}
