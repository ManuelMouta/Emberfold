// The ground of a pasture whose animals are sick (task 14.2): a patch of yellowed,
// trodden grass, denser in the middle and fading out at the fence.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;

#include "res://shaders/common.gdshaderinc"

uniform vec4 sick_colour : source_color = vec4(0.60, 0.53, 0.20, 1.0);

void fragment() {
	vec2 from_centre = abs(UV - vec2(0.5)) * 2.0;
	float fence = 1.0 - smoothstep(0.75, 1.0, max(from_centre.x, from_centre.y));
	float patchy = smoothstep(0.3, 0.7, fbm2(UV * 9.0));
	ALBEDO = sick_colour.rgb;
	ROUGHNESS = 1.0;
	ALPHA = fence * (0.5 + (0.4 * patchy));
}
