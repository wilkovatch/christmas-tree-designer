shader_type spatial;
render_mode cull_disabled;
// strips of foil: each one catches the light at its own angle and flashes as the view turns; matte wool without shine
// INSTANCE_CUSTOM: colour (linear) and a random number

uniform float shine : hint_range(0.0, 1.0) = 0.8;

varying flat vec4 piece;

void vertex() {
	piece = INSTANCE_CUSTOM;
}

void fragment() {
	// the foil is crumpled along its length
	vec2 crease = vec2(sin(UV.y * 19.0 + piece.a * 40.0 + NORMAL.x * 9.0), sin(UV.y * 27.0 + piece.a * 70.0 + NORMAL.y * 9.0));
	NORMAL = normalize(NORMAL + vec3(crease * 0.6 * shine, 0.0));
	ALBEDO = piece.rgb * COLOR.rgb;
	METALLIC = 0.75 * shine;
	ROUGHNESS = mix(0.95, 0.3, shine);
	AO = COLOR.r;
}

void light() {
	// light comes through between the strips from all sides
	float soft = (0.35 + 0.65 * abs(dot(NORMAL, LIGHT))) * mix(1.0, 0.5, shine);
	DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * soft / PI;
	// foil mirrors with both sides
	float mirror = abs(dot(NORMAL, normalize(LIGHT + VIEW)));
	float flash = 0.8 * pow(mirror, 12.0) + 9.0 * pow(mirror, 260.0);
	SPECULAR_LIGHT += LIGHT_COLOR * ATTENUATION * flash * shine * ALBEDO;
}
