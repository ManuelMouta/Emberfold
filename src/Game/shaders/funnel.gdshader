// Tornado (task 13.4, second pass in 14.2): a dark dust funnel that is narrow at the
// ground and wide at the cloud, twisting as it turns, and a dust skirt round its foot.
// Funnel: a cylinder one unit high and one unit wide; its height runs 0 at the
// ground to 1 at the cloud, and the node scales it to the radius and the height.
// Skirt: a flat plane (radius 1 at its edge), drawn with the same shader.
shader_type spatial;
render_mode blend_mix, cull_disabled, unshaded, depth_draw_never, shadows_disabled;

uniform sampler2D noise_tex : repeat_enable, filter_linear;
uniform vec4 dust_colour : source_color = vec4(0.25, 0.22, 0.19, 1.0);
uniform vec4 streak_colour : source_color = vec4(0.42, 0.38, 0.33, 1.0);
// Radius of the funnel at the ground and at the cloud, as a fraction of the node's radius.
uniform float ground_radius = 0.16;
uniform float top_radius = 1.0;
uniform bool skirt = false;

varying float height;
varying float radial;
varying vec2 local_xz;

void vertex() {
	if (skirt) {
		local_xz = VERTEX.xz;
		radial = length(VERTEX.xz);
	} else {
		height = clamp(VERTEX.y + 0.5, 0.0, 1.0);
		// Narrow at the foot, widening quickly towards the cloud.
		float profile = mix(ground_radius, top_radius, pow(height, 1.6));
		vec2 side = normalize(VERTEX.xz + vec2(0.00001));
		VERTEX.xz = side * profile;
		// The axis sways with height in a slow helix, so the column twists as it moves.
		float phase = (height * 7.0) - (TIME * 2.6);
		VERTEX.x += sin(phase) * 0.12 * height;
		VERTEX.z += cos(phase) * 0.12 * height;
	}
}

void fragment() {
	if (skirt) {
		// Dust rolling out from the foot: thick near the funnel, thinning and breaking up outwards.
		float n = texture(noise_tex, (local_xz * 1.6) + vec2(TIME * 0.05, -TIME * 0.03)).r;
		float fall = 1.0 - smoothstep(0.2, 1.0, radial);
		float rough = smoothstep(0.25, 0.7, n);
		ALBEDO = mix(dust_colour.rgb, streak_colour.rgb, rough * 0.5);
		ALPHA = fall * (0.1 + (0.22 * rough));
	} else {
		// Dark streaks that wind up the column: UV.x wraps round it (the noise repeats every
		// unit, so twice across UV.x joins without a seam), and the streaks climb with time.
		float n = texture(noise_tex, vec2((UV.x * 2.0) + (height * 0.9) + (TIME * 0.06), (height * 2.6) - (TIME * 1.1))).r;
		float streak = smoothstep(0.35, 0.8, n);

		// Edges turn away from the eye, so the column reads as round and thins at its rim.
		float facing = abs(dot(normalize(NORMAL), normalize(VIEW)));
		float edge = pow(1.0 - facing, 1.4);

		// Solid at the foot and in the middle, a little thinner at the cloud, cut off sharply at both ends.
		float body = smoothstep(0.0, 0.06, height) * (1.0 - smoothstep(0.9, 1.0, height));
		float density = 0.7 + (0.3 * streak);

		vec3 colour = mix(dust_colour.rgb, streak_colour.rgb, streak * 0.55);
		colour *= 0.85 + (0.25 * (1.0 - edge));
		ALBEDO = colour;
		ALPHA = clamp(body * density * mix(1.0, 0.4, edge), 0.0, 1.0);
	}
}
