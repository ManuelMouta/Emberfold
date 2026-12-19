// Deer and livestock (one MultiMesh per kind). Per instance, INSTANCE_CUSTOM.a is
// a walk phase (0..1), or -1 standing. UV2.y names the leg that swings: 1 and 2,
// in opposite steps (about the hip). People have their own shader (person.gdshader).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

uniform float snow_amount = 0.0;

// Where the legs turn and how far.
uniform float hip_y = 0.52;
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
	float limb = UV2.y;
	if (phase >= 0.0) {
		float t = TIME * 8.0 + phase * 6.2831;
		float stride = sin(t);
		if (limb > 0.5 && limb < 1.5) {
			VERTEX = swing(VERTEX, hip_y, stride * leg_swing);
			NORMAL = swing(NORMAL, 0.0, stride * leg_swing);
		} else if (limb < 2.5 && limb > 1.5) {
			VERTEX = swing(VERTEX, hip_y, -stride * leg_swing);
			NORMAL = swing(NORMAL, 0.0, -stride * leg_swing);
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
