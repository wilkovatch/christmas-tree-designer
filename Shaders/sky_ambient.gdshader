shader_type sky;
// The light that comes from everywhere: not seen, only used as ambient light (the backgrounds are meshes or a plain colour).
uniform vec3 above = vec3(0.1);
uniform vec3 around = vec3(0.1);
uniform vec3 below = vec3(0.1);

void sky() { COLOR = EYEDIR.y > 0.0 ? mix(around, above, EYEDIR.y) : mix(around, below, -EYEDIR.y); }
