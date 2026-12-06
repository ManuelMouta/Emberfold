// Villagers and deer (one MultiMesh per body shape). Per instance, INSTANCE_CUSTOM
// holds the clothing colour (rgb) and a walk phase (a; negative when standing).
// The vertex colour alpha names the part: 1 main clothing, 0.75 second
// garment, 0.5 hair, 0 its own colour; on the first three the colour rgb is
// the baked shading (ambient occlusion). UV2.y names the limb that swings when
// walking: 1, 2 legs (about the hip); 3, 4 arms (about the shoulder).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

uniform float snow_amount = 0.0;

// Pivots and reach of the limbs (the deer use the same shader with their own).
uniform float hip_y = 0.52;
uniform float shoulder_y = 0.83;
uniform float leg_swing = 0.6;

varying vec3 tint;
varying float part;

vec3 swing(vec3 v, float pivot_y, float angle) {
	float c = cos(angle);
	float s = sin(angle);
	vec2 p = vec2(v.y - pivot_y, v.z);
	return vec3(v.x, pivot_y + p.x * c - p.y * s, p.x * s + p.y * c);
}

void vertex() {
	part = COLOR.a;
	tint = INSTANCE_CUSTOM.rgb;

	float phase = INSTANCE_CUSTOM.a;
	if (phase >= 0.0) {
		float t = TIME * 8.0 + phase * 6.2831;
		float stride = sin(t);
		float limb = UV2.y;
		if (limb > 0.5 && limb < 1.5) {
			VERTEX = swing(VERTEX, hip_y, stride * leg_swing);
			NORMAL = swing(NORMAL, 0.0, stride * leg_swing);
		} else if (limb < 2.5 && limb > 1.5) {
			VERTEX = swing(VERTEX, hip_y, -stride * leg_swing);
			NORMAL = swing(NORMAL, 0.0, -stride * leg_swing);
		} else if (limb > 2.5 && limb < 3.5) {
			VERTEX = swing(VERTEX, shoulder_y, -stride * 0.5);
			NORMAL = swing(NORMAL, 0.0, -stride * 0.5);
		} else if (limb > 3.5) {
			VERTEX = swing(VERTEX, shoulder_y, stride * 0.5);
			NORMAL = swing(NORMAL, 0.0, stride * 0.5);
		}
		VERTEX.y += abs(cos(t)) * 0.02;
	}
}

void fragment() {
	vec3 cloth = srgb_to_linear(tint);
	vec3 color = srgb_to_linear(COLOR.rgb);
	if (part > 0.9) {
		color = cloth * COLOR.rgb;
	} else if (part > 0.6) {
		// The second garment: a darker, earthier relative of the first.
		color = mix(cloth * 0.45, vec3(0.10, 0.07, 0.045), 0.45) * COLOR.rgb;
	} else if (part > 0.25) {
		// Hair: from dark brown to fair, by person.
		float h = fract(dot(tint, vec3(12.9898, 78.233, 37.719)) * 43758.5453);
		color = mix(vec3(0.035, 0.022, 0.012), vec3(0.42, 0.30, 0.13), h * h) * COLOR.rgb;
	}
	ALBEDO = color;
	ROUGHNESS = 0.9;
	SPECULAR = 0.15;
}
