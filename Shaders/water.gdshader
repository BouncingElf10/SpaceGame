shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_disabled;

uniform sampler2D depth_texture : hint_depth_texture, filter_linear;
uniform sampler2D waves : hint_normal, filter_linear_mipmap, repeat_enable;
uniform float wave_period = 64.0;
uniform float wave_strength = 0.25;
// waves fade out by this distance, the uv is too coarse on far tiles
uniform float wave_fade = 400.0;
uniform vec3 shallow_color : source_color = vec3(0.08, 0.45, 0.5);
uniform vec3 deep_color : source_color = vec3(0.01, 0.06, 0.16);
// how much light is absorbed per meter of water
uniform float absorption = 0.12;
uniform float foam_depth = 0.25;
// foam only shows up close, from far away it turns into a white outline
uniform float foam_fade = 150.0;

varying vec3 coord;
varying vec3 up;

void vertex() {
	// UV and UV2.x hold the tile's position inside the wave period, so the waves line up across tiles
	coord = VERTEX + vec3(UV, UV2.x);
	up = NORMAL;
}

vec2 slope(vec2 uv, float time) {
	vec2 a = texture(waves, uv / wave_period + time * vec2(0.011, 0.007)).xy * 2.0 - 1.0;
	vec2 b = texture(waves, uv / (wave_period * 0.37) - time * vec2(0.009, 0.015)).xy * 2.0 - 1.0;
	return a + b * 0.6;
}

void fragment() {
	// triplanar in planet space, weighted by which axis the surface faces
	vec3 w = pow(abs(up), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec2 sx = slope(coord.yz, TIME);
	vec2 sy = slope(coord.xz, TIME);
	vec2 sz = slope(coord.xy, TIME);
	vec3 bend = w.x * vec3(0.0, sx.x, sx.y) + w.y * vec3(sy.x, 0.0, sy.y) + w.z * vec3(sz.x, sz.y, 0.0);

	float dist = length(VERTEX);
	float strength = wave_strength * (1.0 - smoothstep(wave_fade * 0.5, wave_fade, dist));
	vec3 n = normalize(up + bend * strength);
	NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(n, 0.0)).xyz);

	float depth = texture(depth_texture, SCREEN_UV).r;
	vec4 view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	view.xyz /= view.w;
	float thickness = max(length(view.xyz) - dist, 0.0);

	float clear = exp(-thickness * absorption);
	vec3 color = mix(deep_color, shallow_color, clear);
	float foam = (1.0 - smoothstep(0.0, foam_depth, thickness)) * (1.0 - smoothstep(foam_fade * 0.5, foam_fade, dist));

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 5.0);
	ALBEDO = mix(color, vec3(0.9), foam * 0.7);
	ALPHA = FRONT_FACING ? mix(mix(1.0, 0.2, clear), 1.0, max(fresnel, foam * 0.7)) : 0.6;
	ROUGHNESS = 0.06;
	METALLIC = 0.0;
	SPECULAR = 0.6;
}
