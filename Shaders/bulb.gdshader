shader_type spatial;
// the luminous part of a bulb: a hot core in saturated glass; dark tinted glass when it is off
// INSTANCE_CUSTOM: the light's colour (linear) and its level

uniform float center = 1.0; // height of its middle, and half its width, in the model
uniform float extent = 0.2;
uniform float frost : hint_range(0.0, 1.0) = 0.0;
uniform bool is_flame = false;
uniform float min_pixels = 1.5; // half the width it has at least on the screen, for a height of 900 pixels

varying flat vec4 light;
varying flat float near; // 0: a point far away, 1: seen from close by
varying float along;

void vertex() {
	light = INSTANCE_CUSTOM;
	vec3 middle = (MODEL_MATRIX * vec4(0.0, center, 0.0, 1.0)).xyz;
	float size = length(MODEL_MATRIX[1].xyz);
	float pixels = extent * size * abs(PROJECTION_MATRIX[1][1]) * 450.0 / distance(middle, CAMERA_POSITION_WORLD);
	near = smoothstep(1.0, 3.6, log2(pixels));
	along = VERTEX.y;
	if (is_flame) {
		// it leans and stretches with its light, its base stays on the wick
		float up = (VERTEX.y - 1.17) / 0.45;
		float own = dot(middle, vec3(37.0, 51.0, 43.0));
		vec2 lean = vec2(sin(TIME * 5.3 + own) + 0.5 * sin(TIME * 11.9 + own * 1.7), sin(TIME * 4.7 + own * 2.3) + 0.5 * sin(TIME * 13.1 + own));
		VERTEX.xz += lean * 0.02 * up * up;
		VERTEX.y += up * 0.45 * (0.1 * sin(TIME * 9.1 + own * 3.1) + 0.05 * sin(TIME * 17.0 + own) + 0.35 * (clamp(light.a, 0.0, 1.3) - 1.0));
		VERTEX *= step(0.02, light.a);
		along = up;
	}
	vec3 c = vec3(0.0, center, 0.0);
	VERTEX = c + (VERTEX - c) * clamp(min_pixels / pixels, 1.0, 6.0);
}

void fragment() {
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	bool is_flat = COLOR.g > 0.5 && COLOR.b < 0.5; // see BulbShape
	float core = is_flat ? COLOR.r : pow(facing, mix(5.0, 3.5, frost));
	vec3 tint = pow(light.rgb, vec3(1.3)); // the camera's tone mapping washes bright colours out
	// white light is not to outshine coloured light
	float level = light.a / (0.65 + 0.6 * dot(tint, vec3(0.2126, 0.7152, 0.0722)));
	vec3 edge = tint * mix(2.0, is_flat ? 0.55 : mix(1.0, 0.6, frost), near), middle = mix(tint, vec3(1.0), 0.12 * near + 0.05) * mix(3.2, mix(4.6, 1.4, frost), near);
	if (is_flame) {
		// blue and dim at the wick, brightest above the middle
		float body = smoothstep(0.02, 0.35, along);
		edge = mix(mix(tint, vec3(0.1, 0.2, 1.0), 0.35) * 0.4, tint * 1.5, body);
		middle = mix(tint, vec3(1.0), 0.12) * mix(0.6, 4.0, body);
	}
	EMISSION = mix(edge, middle, core) * level;
	ALBEDO = tint * mix(0.10, 0.28, frost) + 0.01;
	ROUGHNESS = mix(0.12, 0.45, frost);
	SPECULAR = 0.6;
}
