// Villagers (drawn with one MultiMesh). Per instance, INSTANCE_CUSTOM holds
// the clothing colour (rgb) and a walk phase (a; negative when standing still).
// Vertex alpha 1 marks clothing; other parts keep their vertex colour.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

uniform float snow_amount = 0.0;

varying vec3 tint;
varying float clothing;

void vertex() {
	clothing = step(0.5, COLOR.a);
	tint = INSTANCE_CUSTOM.rgb;

	// Walking: a small bounce and sway, out of step between villagers.
	float phase = INSTANCE_CUSTOM.a;
	if (phase >= 0.0) {
		float t = TIME * 9.0 + phase * 6.2831;
		VERTEX.y += abs(sin(t)) * 0.05;
		VERTEX.x += sin(t) * 0.02 * VERTEX.y;
	}
}

void fragment() {
	vec3 base = srgb_to_linear(COLOR.rgb);
	ALBEDO = mix(base, srgb_to_linear(tint), clothing);
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}
