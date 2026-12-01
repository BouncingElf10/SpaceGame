shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// full screen pass: Rayleigh and Mie scattering through the atmosphere shell plus one layer of clouds.
// everything is relative to the camera, the planet centre and camera height come from C# in double precision.

uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform sampler3D cloud_noise : filter_linear_mipmap, repeat_enable;
// equirect map of cloud cover from the planet's climate
uniform sampler2D cloud_coverage : filter_linear, repeat_disable;

uniform vec3 planet_center;
uniform vec3 sun_dir;
uniform float planet_radius;
uniform float camera_height;
uniform float atmosphere_height = 100000.0;
uniform bool underwater;

uniform int atmosphere_steps = 16;
uniform int light_steps = 6;
// max steps through the cloud layer, the step length aims for cloud_step meters
uniform int cloud_steps = 48;
uniform float cloud_step = 400.0;
uniform int cloud_light_steps = 4;

uniform float sun_intensity = 14.0;
uniform vec3 rayleigh = vec3(5.8e-6, 13.5e-6, 33.1e-6);
uniform float rayleigh_height = 8000.0;
uniform float mie = 21e-6;
uniform float mie_height = 1200.0;
uniform float mie_g = 0.76;

uniform float cloud_bottom = 1800.0;
uniform float cloud_top = 4200.0;
uniform float cloud_scale = 16000.0;
uniform float cloud_detail_scale = 3000.0;
// seen from further away than this the clouds switch to a coarser noise, the fine one only flickers
uniform float cloud_far_scale = 600000.0;
uniform float cloud_far_distance = 300000.0;
// past this even the coarse noise flickers, so only the coverage map is left
uniform float cloud_coverage_distance = 4000000.0;
// longest stretch of cloud layer marched, grazing rays get very long
uniform float cloud_max_length = 60000.0;
uniform float cloud_density = 0.004;
uniform vec3 cloud_wind = vec3(8.0, 0.0, 3.0);

uniform vec3 water_fog : source_color = vec3(0.02, 0.12, 0.16);
uniform float water_visibility = 0.08;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

// ray against a sphere around the planet centre, radius planet_radius + height.
// c is written as (d - r)(d + r) using the camera height so it keeps its precision near the surface
vec2 sphere(float b, float height) {
	float c = (camera_height - height) * (2.0 * planet_radius + camera_height + height);
	float disc = b * b - c;
	if (disc < 0.0) return vec2(1e30, -1e30);
	float s = sqrt(disc);
	return vec2(-b - s, -b + s);
}

float height_at(vec3 q) {
	return length(q) - planet_radius;
}

// optical depth from a point towards the sun, very large when the planet is in the way
vec2 light_depth(vec3 q, float h) {
	float b = dot(q, sun_dir);
	float planet = b * b - h * (2.0 * planet_radius + h);
	if (planet > 0.0 && b < 0.0) return vec2(1e9);

	float c = (h - atmosphere_height) * (2.0 * planet_radius + h + atmosphere_height);
	float exit = -b + sqrt(max(b * b - c, 0.0));
	float ds = exit / float(light_steps);
	vec2 depth = vec2(0.0);
	for (int i = 0; i < light_steps; i++) {
		float hh = height_at(q + sun_dir * (float(i) + 0.5) * ds);
		depth += vec2(exp(-hh / rayleigh_height), exp(-hh / mie_height)) * ds;
	}
	return depth;
}

vec3 extinction(vec2 depth) {
	return exp(-(rayleigh * depth.x + mie * 1.1 * depth.y));
}

// scattered light and transmittance along the view ray between t0 and t1
void scatter(vec3 rd, float t0, float t1, float mu, out vec3 light, out vec3 transmittance) {
	vec2 view = vec2(0.0);
	vec3 sum_r = vec3(0.0);
	vec3 sum_m = vec3(0.0);
	float ds = max(t1 - t0, 0.0) / float(atmosphere_steps);
	for (int i = 0; i < atmosphere_steps; i++) {
		vec3 q = rd * (t0 + (float(i) + 0.5) * ds) - planet_center;
		float h = height_at(q);
		vec2 d = vec2(exp(-h / rayleigh_height), exp(-h / mie_height)) * ds;
		view += d;
		vec3 att = extinction(view + light_depth(q, h));
		sum_r += d.x * att;
		sum_m += d.y * att;
	}

	float phase_r = 3.0 / (16.0 * PI) * (1.0 + mu * mu);
	float g2 = mie_g * mie_g;
	float phase_m = 3.0 / (8.0 * PI) * ((1.0 - g2) * (1.0 + mu * mu)) / ((2.0 + g2) * pow(1.0 + g2 - 2.0 * mie_g * mu, 1.5));
	light = sun_intensity * (sum_r * rayleigh * phase_r + sum_m * mie * phase_m);
	transmittance = extinction(view);
}

float cloud_at(vec3 q, float time, float far, float blank) {
	float h = height_at(q);
	float f = (h - cloud_bottom) / (cloud_top - cloud_bottom);
	if (f < 0.0 || f > 1.0) return 0.0;

	vec3 dir = q / (planet_radius + h);
	vec2 uv = vec2(atan(dir.x, dir.z) / (2.0 * PI) + 0.5, acos(clamp(dir.y, -1.0, 1.0)) / PI);
	float coverage = textureLod(cloud_coverage, uv, 0.0).r;

	vec3 p = q + cloud_wind * time;
	float shape = mix(texture(cloud_noise, p / cloud_scale).r, texture(cloud_noise, p / cloud_far_scale).r, far);
	shape = mix(shape, 0.6, blank);
	float detail = texture(cloud_noise, p / cloud_detail_scale).r * (1.0 - far);
	// rounded bottoms, thinning tops
	float profile = smoothstep(0.0, 0.15, f) * (1.0 - smoothstep(0.4, 1.0, f));
	float d = (shape * profile - (1.0 - coverage)) * 2.0 - detail * 0.25;
	return max(d, 0.0) * cloud_density;
}

// cloud colour (premultiplied) and coverage along the slab section of the ray
vec4 clouds(vec3 rd, float t0, float t1, float mu, vec3 sun_light, vec3 ambient, float time, float jitter) {
	t1 = min(t1, t0 + cloud_max_length);
	int steps = clamp(int(ceil((t1 - t0) / cloud_step)), 4, cloud_steps);
	float ds = (t1 - t0) / float(steps);
	float far = smoothstep(cloud_far_distance * 0.1, cloud_far_distance, t0);
	float blank = smoothstep(cloud_coverage_distance * 0.5, cloud_coverage_distance, t0);
	float transmittance = 1.0;
	vec3 color = vec3(0.0);
	float g = 0.6;
	float phase = mix(1.0, (1.0 - g * g) / pow(1.0 + g * g - 2.0 * g * mu, 1.5), 0.5);
	float light_ds = (cloud_top - cloud_bottom) / float(cloud_light_steps);

	for (int i = 0; i < steps; i++) {
		vec3 q = rd * (t0 + (float(i) + jitter) * ds) - planet_center;
		float density = cloud_at(q, time, far, blank);
		if (density <= 0.0) continue;

		float shade = 0.0;
		for (int j = 0; j < cloud_light_steps; j++) {
			shade += cloud_at(q + sun_dir * (float(j) + 0.5) * light_ds, time, far, blank);
		}
		float lit = exp(-shade * light_ds) * (1.0 - exp(-density * ds * 2.0));
		float step_t = exp(-density * ds);
		vec3 s = sun_light * lit * phase + ambient;
		color += transmittance * (1.0 - step_t) * s;
		transmittance *= step_t;
		if (transmittance < 0.01) break;
	}
	return vec4(color, 1.0 - transmittance);
}

void fragment() {
	vec2 ndc = SCREEN_UV * 2.0 - 1.0;
	vec4 far = INV_PROJECTION_MATRIX * vec4(ndc, 1.0, 1.0);
	vec3 view_dir = normalize(far.xyz / far.w);
	vec3 rd = normalize(mat3(INV_VIEW_MATRIX) * view_dir);

	// reverse z, 0 is the far plane
	float depth = texture(depth_texture, SCREEN_UV).r;
	float scene = 1e30;
	if (depth > 0.0) {
		vec4 v = INV_PROJECTION_MATRIX * vec4(ndc, depth, 1.0);
		scene = length(v.xyz / v.w);
	}

	if (underwater) {
		float t = exp(-scene * water_visibility);
		ALBEDO = water_fog * (1.0 - t);
		ALPHA = 1.0 - t;
	} else {
		float b = dot(-planet_center, rd);
		// water is see-through and not in the depth buffer, so the sea surface ends the ray
		vec2 sea = sphere(b, 0.0);
		if (sea.x > 0.0) scene = min(scene, sea.x);

		vec2 shell = sphere(b, atmosphere_height);
		float t0 = max(shell.x, 0.0);
		float t1 = min(shell.y, scene);
		float mu = dot(rd, sun_dir);

		vec3 front_light = vec3(0.0);
		vec3 front_t = vec3(1.0);
		vec3 back_light = vec3(0.0);
		vec3 back_t = vec3(1.0);
		vec4 cloud = vec4(0.0);

		if (t1 > t0) {
			// first section of the ray inside the cloud slab
			vec2 top = sphere(b, cloud_top);
			vec2 bottom = sphere(b, cloud_bottom);
			float c0 = max(top.x, 0.0);
			float c1 = top.y;
			if (bottom.x < bottom.y) {
				if (bottom.x > 0.0) c1 = min(c1, bottom.x);
				else if (bottom.y > 0.0) c0 = max(c0, bottom.y);
			}
			c1 = min(c1, scene);

			if (c1 > c0 && top.y > 0.0) {
				float split = clamp(c0, t0, t1);
				scatter(rd, t0, split, mu, front_light, front_t);
				scatter(rd, split, t1, mu, back_light, back_t);

				vec3 q = rd * c0 - planet_center;
				vec3 sun_light = sun_intensity * 0.12 * extinction(light_depth(q, height_at(q)));
				vec3 ambient = sun_intensity * 0.012 * vec3(0.55, 0.65, 0.85) * smoothstep(-0.15, 0.2, dot(normalize(q), sun_dir));
				// per-pixel start offset turns banding into fine noise
				float jitter = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
				cloud = clouds(rd, c0, c1, mu, sun_light, ambient, TIME, jitter);
			} else {
				scatter(rd, t0, t1, mu, front_light, front_t);
			}
		}

		// scene * front_t * (1 - cloud.a) * back_t is left over from the scene
		vec3 color = front_light + front_t * (cloud.rgb + (1.0 - cloud.a) * back_light);
		vec3 keep = front_t * (1.0 - cloud.a) * back_t;
		ALBEDO = color;
		ALPHA = 1.0 - (keep.r + keep.g + keep.b) / 3.0;
	}
}
