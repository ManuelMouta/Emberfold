// Scorch marks where a building burnt down or was blown away (task 13.4): a dark,
// soft-edged patch on the ground. The mark's fade comes from its instance colour alpha.
shader_type spatial;
render_mode blend_mix, unshaded, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D mark_tex : filter_linear;
uniform vec3 soot : source_color = vec3(0.08, 0.065, 0.05);

void fragment() {
	ALBEDO = soot;
	ALPHA = texture(mark_tex, UV).a * COLOR.a;
}
