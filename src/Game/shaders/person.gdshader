// People and what they hold (one MultiMesh per body shape and per tool). Per
// instance, INSTANCE_CUSTOM holds
//   r: the clothing, an index into cloth_palette (8 and up: an elder, who stoops);
//   g: the movement now, clip + phase (PoseClip, 0..0.999);
//   b: the movement before it, the same way;
//   a: how far the change from b to g has got (1: all g).
// The movements are keyframed in PoseLibrary.cs and sampled into the texture
// "poses", a row per clip; the joints are those of PersonRig.cs, which does the
// same work on the CPU. Keep the three alike.
// The vertex colour alpha names the part: 1 main clothing, 0.85 a hood in a
// dye of its own, 0.75 second garment, 0.5 hair, 0 its own colour; on the
// first four the colour rgb is the baked shading. UV2.y names the limb (1, 2 legs; 3, 4 arms; .5 below the knee or
// elbow; .6 a shoe under a skirt; .75 the hand and what it holds), .25 a long
// skirt, 8 what rides on the trunk, 9 what stands on the ground, 0 the rest.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

uniform sampler2D poses : filter_linear, repeat_disable;
uniform vec3 cloth_palette[16];

// PoseLibrary.Samples and the four channels of each of its texels.
const float samples = 48.0;
const float texels = 5.0;

// Joints at rest (PersonRig.cs), as (height, forward).
const vec2 hip = vec2(0.52, 0.0);
const vec2 knee = vec2(0.29, 0.0);
const vec2 ankle = vec2(0.075, 0.0);
const vec2 shoulder = vec2(0.83, 0.0);
const float shoulder_half = 0.15;
const vec2 elbow = vec2(0.67, 0.004);
const vec2 wrist = vec2(0.54, 0.03);
const vec2 neck = vec2(0.895, 0.0);
const float ankle_level = 0.65;
const float stoop_lean = 0.16;

varying vec3 tint;
varying vec3 hood;
varying float part;

// Turns about the sideways axis: a positive angle tips what is above the pivot forwards.
vec3 pitch(vec3 v, vec2 pivot, float a) {
	float c = cos(a);
	float s = sin(a);
	vec2 p = v.yz - pivot;
	return vec3(v.x, pivot.x + p.x * c - p.y * s, pivot.y + p.x * s + p.y * c);
}

// Turns about the forward axis, round the point (x, y).
vec3 roll(vec3 v, vec2 pivot, float a) {
	float c = cos(a);
	float s = sin(a);
	vec2 p = v.xy - pivot;
	return vec3(pivot.x + p.x * c - p.y * s, pivot.y + p.x * s + p.y * c, v.z);
}

// Turns about the vertical axis.
vec3 turn(vec3 v, float a) {
	float c = cos(a);
	float s = sin(a);
	return vec3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
}

// One texel of the movement packed as clip + phase.
vec4 channels(float movement, float group) {
	float x = group * (samples + 1.0) + 0.5 + fract(movement) * samples;
	float rows = float(textureSize(poses, 0).y);
	return textureLod(poses, vec2(x / (texels * (samples + 1.0)), (floor(movement) + 0.5) / rows), 0.0);
}

vec4 blended(vec4 custom, float group) {
	vec4 now = channels(custom.g, group);
	return custom.a < 0.999 ? mix(channels(custom.b, group), now, custom.a) : now;
}

void vertex() {
	part = COLOR.a;
	int cloth = int(INSTANCE_CUSTOM.r + 0.5);
	tint = cloth_palette[cloth];
	// The hood is dyed differently from the tunic: another family's colour, faded with it.
	hood = cloth_palette[(cloth & 8) + ((cloth + 3) & 7)];
	float stoop = INSTANCE_CUSTOM.r > 7.5 ? stoop_lean : 0.0;
	float tag = UV2.y;
	if (tag < 8.5) {
		vec3 rest = VERTEX;
		vec3 v = VERTEX;
		vec3 n = NORMAL;
		vec4 legs = blended(INSTANCE_CUSTOM, 0.0); // hipL, kneeL, hipR, kneeR
		vec4 arms = blended(INSTANCE_CUSTOM, 1.0); // shoulderL, elbowL, shoulderR, elbowR
		vec4 grip = blended(INSTANCE_CUSTOM, 2.0); // inL, inR, wristL, wristR
		vec4 body = blended(INSTANCE_CUSTOM, 3.0); // lean, twist, sway, rootY
		vec4 head = blended(INSTANCE_CUSTOM, 4.0); // pitch, yaw, rootZ, rootX
		float limb = floor(tag + 0.1);
		float below = tag - limb;
		float upper = 0.0; // how much it moves with the trunk

		if (tag > 7.5) {
			upper = 1.0;
		} else if (limb > 0.5 && limb < 2.5) {
			float thigh = limb < 1.5 ? legs.x : legs.z;
			float bend = limb < 1.5 ? legs.y : legs.w;
			if (below > 0.25) {
				// The foot stays nearer level than the shin.
				float foot = -ankle_level * (bend - thigh) * smoothstep(0.1, 0.055, rest.y);
				v = pitch(v, ankle, foot);
				n = pitch(n, vec2(0.0), foot);
				v = pitch(v, knee, bend);
				n = pitch(n, vec2(0.0), bend);
			}
			v = pitch(v, hip, -thigh);
			n = pitch(n, vec2(0.0), -thigh);
		} else if (limb > 2.5) {
			bool right = limb > 3.5;
			upper = 1.0;
			if (below > 0.7) {
				float a = -(right ? grip.w : grip.z);
				v = pitch(v, wrist, a);
				n = pitch(n, vec2(0.0), a);
			}
			if (below > 0.25) {
				float a = -(right ? arms.w : arms.y);
				v = pitch(v, elbow, a);
				n = pitch(n, vec2(0.0), a);
			}
			float inward = right ? -grip.y : grip.x;
			float swing = -(right ? arms.z : arms.x);
			v = roll(v, vec2(right ? shoulder_half : -shoulder_half, shoulder.x), inward);
			n = roll(n, vec2(0.0), inward);
			v = pitch(v, shoulder, swing);
			n = pitch(n, vec2(0.0), swing);
		} else {
			upper = smoothstep(hip.x - 0.02, hip.x + 0.12, rest.y);
			float crown = smoothstep(0.885, 0.915, rest.y);
			if (crown > 0.0) {
				float nod = (head.x - stoop * 0.7) * crown;
				v = turn(pitch(v, neck, nod), head.y * crown);
				n = turn(pitch(n, vec2(0.0), nod), head.y * crown);
			}
			if (rest.y < hip.x) {
				// Hems and skirts drape over the thighs: each side follows its leg,
				// the front more when the leg goes forward, the back when it goes back.
				float thigh = mix(legs.x, legs.z, smoothstep(-0.07, 0.07, rest.x));
				float drape = smoothstep(hip.x, hip.x - 0.12, rest.y) * mix(0.22, 1.0, smoothstep(0.12, 0.38, rest.y));
				drape *= mix(0.45, 1.0, smoothstep(-0.06, 0.06, rest.z * sign(thigh)));
				if (below > 0.2) {
					drape *= 0.45; // a long skirt hides the legs and only sways with them
				}
				v = pitch(v, hip, -thigh * drape);
				n = pitch(n, vec2(0.0), -thigh * drape);
			}
		}

		if (upper > 0.0) {
			float lean = (body.x + stoop) * upper;
			float side = -body.z * upper;
			float twist = body.y * upper;
			v = turn(roll(pitch(v, hip, lean), vec2(0.0, hip.x), side), twist);
			n = turn(roll(pitch(n, vec2(0.0), lean), vec2(0.0), side), twist);
		}

		// When the hips drop, a long skirt folds and spreads instead of going
		// into the ground: its hem stays where it is.
		float give = limb < 0.5 && tag < 7.5 ? smoothstep(0.0, 0.38, rest.y) : 1.0;
		v.xz *= 1.0 - body.w * 0.5 * (1.0 - give);
		v += vec3(head.w, body.w * give, head.z);
		if (below > 0.55 && below < 0.65) {
			// A shoe under a skirt never strays from under it.
			v.y = min(v.y, 0.11);
			v.z = clamp(v.z, -0.1, 0.23);
		}
		VERTEX = v;
		NORMAL = n;
	}
}

void fragment() {
	vec3 cloth = srgb_to_linear(tint);
	vec3 color = srgb_to_linear(COLOR.rgb);
	if (part > 0.92) {
		color = cloth * COLOR.rgb;
	} else if (part > 0.8) {
		color = srgb_to_linear(hood) * COLOR.rgb;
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
