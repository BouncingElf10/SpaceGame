shader_type spatial;
render_mode cull_disabled;

uniform float sway = 0.12;
uniform float wind_speed = 1.6;

varying float tip;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void vertex() {
	tip = UV.y;
	// per-instance phase so neighbouring clumps don't move in lockstep
	float phase = INSTANCE_CUSTOM.r * 6.2831;
	float bend = sin(TIME * wind_speed + phase) * 0.6 + sin(TIME * wind_speed * 2.3 + phase * 1.7) * 0.4;
	VERTEX.xz += vec2(bend, bend * 0.5) * sway * tip * tip;
}

void fragment() {
	// lit like the ground under it from both sides
	NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	ALBEDO = to_linear(COLOR.rgb) * mix(0.45, 1.1, tip);
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
	BACKLIGHT = vec3(0.15);
}
