shader_type spatial;
// the wax of a candle: lit from within near the flame

uniform vec3 color : source_color = vec3(0.93, 0.87, 0.74);

varying flat vec4 light;
varying float height;

void vertex() {
	light = INSTANCE_CUSTOM;
	height = VERTEX.y;
}

void fragment() {
	ALBEDO = mix(color, color * light.rgb, 0.25);
	ROUGHNESS = 0.45;
	SPECULAR = 0.4;
	EMISSION = light.rgb * color * light.a * 0.55 * exp((height - 1.12) * 5.0);
}
