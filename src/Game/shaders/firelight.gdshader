// Firelight on the ground around a burning building (task 27.2): warm light
// added over whatever lies there, strongest at the middle and fading smoothly
// to nothing at the edge. Painted rather than lit, as real lights cost too
// much close up. The strength (and its flicker) is the instance colour's alpha.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform vec3 warmth : source_color = vec3(1.0, 0.58, 0.2);

void fragment() {
	float r = clamp(length(UV - 0.5) * 2.0, 0.0, 1.0);
	float falloff = (1.0 - r) * (1.0 - r);
	ALBEDO = warmth * falloff * COLOR.a;
}
