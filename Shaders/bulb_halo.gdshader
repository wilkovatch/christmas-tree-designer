shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;
// a faint soft halo facing the camera around the luminous part of each bulb (the camera's own glow comes on top)

uniform float center = 1.0;
uniform float extent = 0.2;
uniform float strength = 0.6;

varying flat vec3 glow;

void vertex() {
	vec3 middle = (MODEL_MATRIX * vec4(0.0, center, 0.0, 1.0)).xyz;
	float size = length(MODEL_MATRIX[1].xyz);
	float away = distance(middle, CAMERA_POSITION_WORLD);
	float pixels = extent * size * abs(PROJECTION_MATRIX[1][1]) * 450.0 / away;
	float radius = extent * size * 6.5 * clamp(1.7 / pixels, 1.0, 6.0);
	// a point far away needs it, a bulb close by has its own shape
	float near = smoothstep(1.0, 4.0, log2(pixels));
	glow = pow(INSTANCE_CUSTOM.rgb, vec3(1.3)) * INSTANCE_CUSTOM.a * mix(strength, 0.3 * strength, near) / (0.65 + 0.6 * dot(INSTANCE_CUSTOM.rgb, vec3(0.2126, 0.7152, 0.0722)));
	vec4 view = VIEW_MATRIX * vec4(middle, 1.0);
	// in front of the needles right next to the bulb
	view.xyz *= 1.0 - min(radius * 0.6 / away, 0.5);
	view.xy += (UV * 2.0 - 1.0) * radius * step(0.004, INSTANCE_CUSTOM.a);
	POSITION = PROJECTION_MATRIX * view;
}

void fragment() {
	float d = length(UV * 2.0 - 1.0);
	float f = max(1.0 - d, 0.0);
	vec3 light = glow * (f * f * f + 0.6 * exp(-d * d * 24.0) * f);
	// light covers nothing: in a picture with a transparent background it must not count as opaque
	ALPHA = 0.004;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	ALBEDO = light; // the OpenGL renderer adds it whatever ALPHA is
#else
	ALBEDO = light / 0.004;
#endif
}
