// Villagers and deer (one MultiMesh per body shape). Per instance, INSTANCE_CUSTOM
// holds the clothing colour (rgb) and in a: a walk phase (0..1), -1 standing,
// or -2 - work motion - stroke phase when working (see work_pose).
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

// How much of a vertex belongs to the upper body (bends and turns with it):
// legs never do; arms, down to the hands and the tools in them, always do.
float upper_weight(float y, float limb) {
	if (limb > 0.5 && limb < 2.5) {
		return 0.0;
	}
	if (limb > 2.5) {
		return 1.0;
	}
	return smoothstep(hip_y - 0.02, hip_y + 0.12, y);
}

// Turns a vector about the vertical axis.
vec3 turn_y(vec3 v, float angle) {
	float c = cos(angle);
	float s = sin(angle);
	return vec3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
}

// Work poses (see WorkMotion in WorkMotion.cs). phase runs 0..1 per stroke and
// the stroke lands as it wraps to 0, when the sound plays. The tools in the
// hands (ToolModels.cs) are modelled for the angles at the end of the stroke:
// change those there too when changing them here.
void work_pose(inout vec3 v, inout vec3 n, float limb, float motion, float phase) {
	bool left = limb > 2.5 && limb < 3.5;
	bool right = limb > 3.5;
	bool arm = left || right;
	float arm_angle = -0.5;
	float body = 0.0;
	float turn = 0.0;
	if (motion < 2.5) {
		// Chop (1) and pick (2): both arms raised slowly overhead, then brought down hard.
		float up = smoothstep(0.1, 0.78, phase);
		float down = clamp((phase - 0.8) / 0.2, 0.0, 1.0);
		arm_angle = mix(-0.5, -2.7, up);
		arm_angle = mix(arm_angle, -0.45, down * down);
		body = mix(-0.08, 0.32, down * down) * (phase > 0.8 ? 1.0 : up * 0.3);
	} else if (motion < 4.5) {
		// Hammer (3) and anvil (4): the right arm strikes, the left holds the work.
		float reach = motion < 3.5 ? 0.9 : 1.3;
		float up = smoothstep(0.05, 0.7, phase);
		float down = clamp((phase - 0.75) / 0.25, 0.0, 1.0);
		float a = mix(-0.9, -0.9 - reach, up);
		a = mix(a, -0.85, down * down);
		arm_angle = right ? a : -0.95;
		body = 0.18;
	} else if (motion < 5.5) {
		// Gather (5): bent over, hands low and working in turns.
		float wave = sin(phase * 6.2831);
		arm_angle = -0.85 + (left ? wave : -wave) * 0.25;
		body = 0.55;
	} else if (motion < 6.5) {
		// Reap (6): leaning in, arms forward, the body sweeping from side to side.
		arm_angle = -1.0;
		body = 0.3;
		turn = sin(phase * 6.2831 + 1.5708) * 0.55;
	} else if (motion < 7.5) {
		// Cast (7): both arms drawn back over the shoulder, then the rod cast forward.
		float back = smoothstep(0.1, 0.7, phase);
		float throw_ = clamp((phase - 0.75) / 0.25, 0.0, 1.0);
		arm_angle = mix(-0.6, -2.4, back);
		arm_angle = mix(arm_angle, -1.3, throw_);
		body = mix(-0.1, 0.25, throw_);
		turn = mix(0.0, 0.35, back) * (1.0 - throw_);
	} else if (motion < 8.5) {
		// Aim (8): the bow held out in the left hand, the string drawn back slowly, loosed as the stroke wraps.
		float draw = smoothstep(0.05, 0.85, phase);
		arm_angle = left ? -1.55 : mix(-1.2, -1.5, draw);
		body = -0.04;
	} else {
		// Handwork (9): standing at the bench, hands busy in front, by turns.
		float wave = sin(phase * 6.2831);
		arm_angle = -1.0 + (left ? wave : -wave) * 0.14;
		body = 0.12;
	}
	float w = upper_weight(v.y, limb);
	if (arm) {
		v = swing(v, shoulder_y, arm_angle);
		n = swing(n, 0.0, arm_angle);
	}
	v = swing(v, hip_y, body * w);
	n = swing(n, 0.0, body * w);
	v = turn_y(v, turn * w);
	n = turn_y(n, turn * w);
}

void vertex() {
	part = COLOR.a;
	tint = INSTANCE_CUSTOM.rgb;

	float phase = INSTANCE_CUSTOM.a;
	float limb = UV2.y;
	if (phase <= -2.0) {
		// Working: a = -2 - motion - phase (VillagerView).
		float w = -phase - 2.0;
		float motion = floor(w);
		work_pose(VERTEX, NORMAL, limb, motion, fract(w));
	} else if (phase >= 0.0) {
		float t = TIME * 8.0 + phase * 6.2831;
		float stride = sin(t);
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
