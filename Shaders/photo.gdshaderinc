// The last step of a picture, on the screen and in the file: takes the tree off its background and applies the filter.
// The colours are those of the screen (sRGB).

uniform bool transparent = false;
uniform float contrast = 1.0;
uniform float saturation = 1.0;
uniform float warmth = 0.0;     // -1 blue to 1 golden
uniform float fade = 0.0;       // pale shadows, as in an old print
uniform float sepia = 0.0;
uniform float vignette = 0.0;

vec3 to_linear(vec3 c) { return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045))); }
vec3 to_screen(vec3 c) { return mix(1.055 * pow(max(c, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055, c * 12.92, lessThan(c, vec3(0.0031308))); }

// The picture was drawn over black: its colours are already multiplied by how much of a pixel is covered. The glow of the
// lights covers nothing, it is only added; it becomes as opaque as it is bright, which looks the same over dark backgrounds.
vec4 cut_out(vec4 drawn)
{
	vec3 light = to_linear(drawn.rgb);
	float most = max(light.r, max(light.g, light.b)), cover = clamp(drawn.a, 0.0, 1.0);
	// the last trace of it, far from the tree, would only show as steps
	float glow = max(max(drawn.r, max(drawn.g, drawn.b)) - 0.02, 0.0) / 0.98, share = max(cover, glow);
	return vec4(to_screen(min(light / max(max(cover, most), 1e-4), vec3(1.0))), share);
}

vec3 grade(vec3 c, vec2 uv)
{
	// golden light has more red and less blue; the brightness stays
	vec3 tint = mix(vec3(1.0), warmth > 0.0 ? vec3(1.12, 1.0, 0.72) : vec3(0.80, 0.97, 1.22), min(abs(warmth), 1.5));
	c *= tint / dot(tint, vec3(0.299, 0.587, 0.114));
	float gray = dot(c, vec3(0.299, 0.587, 0.114));
	c = mix(vec3(gray), c, saturation);
	c = mix(c, gray * vec3(1.13, 0.98, 0.76), sepia);
	// around a middle gray that most of the picture is near of: it is dark in a room by night
	c = 0.4 * pow(max(c, vec3(0.0)) / 0.4, vec3(contrast));
	c = mix(c, 0.09 + 0.86 * c, fade);
	vec2 off = uv * 2.0 - 1.0;
	c *= mix(1.0, smoothstep(1.75, 0.35, length(off)), vignette);
	return clamp(c, vec3(0.0), vec3(1.0));
}

vec4 developed(vec4 drawn, vec2 uv)
{
	if (transparent) drawn = cut_out(drawn); else drawn.a = 1.0;
	return vec4(grade(drawn.rgb, uv), drawn.a);
}
