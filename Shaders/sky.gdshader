shader_type sky;

// stars and the sun; the blue comes from the atmosphere pass drawn over the scene
uniform float star_cells = 500.0;
uniform float star_chance = 0.004;
uniform float star_brightness = 1.5;
uniform float sun_brightness = 40.0;
// 0 in space or at night, 1 in daylight; only lights the ambient and reflection cubemap
uniform float daylight = 1.0;
uniform vec3 day_sky : source_color = vec3(0.35, 0.55, 0.9);
uniform vec3 day_ground : source_color = vec3(0.3, 0.3, 0.28);
// local up at the camera, the planet is round so world Y is not up
uniform vec3 up = vec3(0.0, 1.0, 0.0);

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

void sky() {
	if (AT_CUBEMAP_PASS) {
		vec3 sky = mix(day_ground, day_sky, smoothstep(-0.2, 0.3, dot(EYEDIR, up)));
		COLOR = sky * daylight;
	} else {
		vec3 cell = floor(EYEDIR * star_cells);
		float h = hash(cell);
		vec3 center = (cell + 0.5 + (vec3(hash(cell + 1.7), hash(cell + 3.1), hash(cell + 5.3)) - 0.5) * 0.6) / star_cells;
		float spot = 1.0 - smoothstep(0.0, 0.7 / star_cells, distance(EYEDIR, center));
		float star = step(1.0 - star_chance, h) * spot * mix(0.3, 1.0, hash(cell + 9.0));

		float sun = LIGHT0_ENABLED ? smoothstep(0.99985, 0.99995, dot(EYEDIR, LIGHT0_DIRECTION)) : 0.0;
		COLOR = vec3(star * star_brightness) + LIGHT0_COLOR * sun * sun_brightness;
	}
}
