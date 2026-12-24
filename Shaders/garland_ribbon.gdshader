shader_type spatial;
render_mode cull_disabled;
// a satin ribbon: the first colour in the middle, the others in stripes along it, the second one at the edges

uniform vec3 colors[12]; // linear
uniform int color_count = 1;
uniform float shine : hint_range(0.0, 1.0) = 0.8;

void fragment() {
	float side = abs(UV.x * 2.0 - 1.0); // 0 in the middle, 1 at the edge
	float soft = fwidth(side) + 0.004;
	vec3 color = colors[0];
	if (color_count > 1) {
		color = mix(color, colors[1], smoothstep(0.76, 0.76 + soft, side));
		// further colours: thin pairs of stripes between the middle and the edge
		float room = 0.62 / float(max(color_count - 2, 1));
		for (int i = 2; i < color_count; i++) {
			float at = 0.62 - (float(i - 2) + 0.5) * room, wide = min(room * 0.28, 0.10);
			color = mix(color, colors[i], 1.0 - smoothstep(wide, wide + soft, abs(side - at)));
		}
	}
	// the hem around the wire
	float hem = smoothstep(0.90, 0.90 + soft, side);
	// the weave shows from close by only
	float near = clamp(1.0 - fwidth(UV.y) * 30.0, 0.0, 1.0);
	float weave = sin(UV.y * 260.0) * near;
	NORMAL = normalize(NORMAL + weave * 0.05 * normalize(dFdx(VERTEX) + dFdy(VERTEX)));
	ALBEDO = color * mix(1.0, 0.8, hem) * (1.0 + 0.05 * weave);
	// satin: broad bright bands where it turns to the light
	float rim = pow(1.0 - abs(dot(NORMAL, VIEW)), 3.0);
	ALBEDO = mix(ALBEDO, sqrt(ALBEDO), 0.35 * shine * rim);
	METALLIC = 0.45 * shine;
	ROUGHNESS = mix(0.95, 0.36, shine);
	SPECULAR = 0.5;
	BACKLIGHT = color * 0.15;
}
