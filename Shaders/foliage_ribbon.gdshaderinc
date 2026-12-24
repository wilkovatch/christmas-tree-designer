// Vertex stage of needles and strips of foil. The mesh holds only their centre lines; the ribbons get their width here:
// NORMAL the upper side, TANGENT across, UV (side -1..1, share of the length), UV2 (half the width here, half the greatest width),
// COLOR (random, height above the shoot, place along the shoot, 1 for wood). INSTANCE_CUSTOM (youth, openness, random, snow).

// 1: flat blades that keep their orientation, 0: round needles, which are ribbons turned to the eye
uniform float flatness = 1.0;

varying vec2 v_uv;
varying vec4 v_needle;
varying flat vec4 v_twig;
varying vec3 v_world;
varying float v_under;

void vertex() {
	v_uv = UV; v_needle = COLOR; v_twig = INSTANCE_CUSTOM;
	bool parallel = PROJECTION_MATRIX[3][3] > 0.5;
	vec3 to_eye = parallel ? -CAMERA_DIRECTION_WORLD : CAMERA_POSITION_WORLD - VERTEX;
	float away = length(to_eye);
	to_eye = normalize(to_eye);
	vec3 up = normalize(NORMAL), across = normalize(TANGENT), along = normalize(cross(across, up));
	float side = dot(up, to_eye) < 0.0 ? -1.0 : 1.0;
	v_under = 0.5 - 0.5 * side;
	vec3 turned = normalize(cross(along, to_eye) + across * 1e-3);
	float flat_part = COLOR.a > 0.5 ? 0.0 : flatness;
	across = normalize(mix(turned * (dot(turned, across) < 0.0 ? -1.0 : 1.0), across, flat_part));
	vec3 normal = cross(across, along);
	normal *= dot(normal, to_eye) < 0.0 ? -1.0 : 1.0;
	float grow = length(MODEL_MATRIX[0].xyz), half_width = UV2.x * grow;
	// not thinner than about a pixel, or it would shimmer
	if (!IN_SHADOW_PASS && !parallel) half_width *= max(1.0, 0.85 * away / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y) / max(UV2.y * grow, 1e-5));
	VERTEX += across * UV.x * half_width;
	NORMAL = normalize(normal + across * UV.x * mix(1.0, 0.45, flat_part));
	v_world = VERTEX;
}

// How much of this spot is white: snow settles on the upper and outer needles of the shoots the sky can see first.
float frost() {
	float s = (0.12 + 1.25 * snow) * mix(0.3, 1.0, v_twig.w);
	float place = 0.30 * v_needle.g + 0.28 * v_uv.y + 0.22 * v_twig.x * v_needle.b + 0.20 * v_needle.r - 0.12 * v_under;
	return snow > 0.0 ? smoothstep(-0.10, 0.10, place - 0.93 + s) * min(1.0, snow * 12.0) : 0.0;
}
