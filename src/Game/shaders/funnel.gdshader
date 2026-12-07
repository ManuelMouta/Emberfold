// Tornado funnel (task 13.4): a dusty cone of streaks that wind round it and
// climb with time. The mesh is a cylinder one unit high, narrow at the top; its
// height runs 0 at the ground to 1 at the top, and the node scales it to the radius.
shader_type spatial;
render_mode blend_mix, cull_disabled, unshaded, depth_draw_never, shadows_disabled;

uniform sampler2D noise_tex : repeat_enable, filter_linear;
uniform vec4 dust_colour : source_color = vec4(0.52, 0.47, 0.40, 1.0);
uniform float spin = 4.0;

varying float height;

void vertex() {
	height = VERTEX.y + 0.5;
}

void fragment() {
	// UV.x wraps once round the cone, and the noise repeats every unit, so the streaks join seamlessly.
	float n = texture(noise_tex, vec2(UV.x * 3.0 + (height * 0.6) + (TIME * spin * 0.06), (height * 1.5) - (TIME * 0.9))).r;
	float streak = smoothstep(0.3, 0.75, n);
	// Dense near the ground, thinning up the cone with no hard rim at the top.
	float body = smoothstep(0.0, 0.15, height) * (1.0 - smoothstep(0.25, 1.0, height));
	ALBEDO = dust_colour.rgb * (0.7 + (0.5 * streak));
	ALPHA = body * (0.45 + (0.4 * streak));
}
