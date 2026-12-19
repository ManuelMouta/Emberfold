// What flies off a blow (task 25.2): wood chips from an axe, grit from a
// pick, sparks from the anvil. One MultiMesh, one instance per worker with the
// same transform as the body: INSTANCE_CUSTOM.rgb is the colour of the chips,
// a the movement, clip + phase (PoseClip). The blow lands as the phase wraps to
// 0, so the chips fly during the first part of each stroke and are folded away
// the rest of the time. Each chip's vertices share its launch direction in
// COLOR.rgb (0..1 for -1..1) and a seed in COLOR.a.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled, shadows_disabled;

#include "res://shaders/common.gdshaderinc"

// Share of the stroke the chips are in the air.
const float flight = 0.28;

// Set by VillagerView: which movements these are and where their tools land.
uniform float pick_clip = 9.0;
uniform float anvil_clip = 11.0;
uniform vec3 axe_strike;
uniform vec3 pick_strike;
uniform vec3 anvil_strike;

varying vec3 tint;
varying float spark;

void vertex() {
	tint = INSTANCE_CUSTOM.rgb;
	float clip = floor(INSTANCE_CUSTOM.a);
	float t = fract(INSTANCE_CUSTOM.a) / flight;
	spark = abs(clip - anvil_clip) < 0.5 ? 1.0 : 0.0;
	if (t > 1.0) {
		VERTEX = vec3(0.0);
	} else {
		// Where the tool lands (ToolModels.StrikeOf).
		vec3 start = spark > 0.5 ? anvil_strike : (abs(clip - pick_clip) < 0.5 ? pick_strike : axe_strike);
		vec3 direction = COLOR.rgb * 2.0 - 1.0;
		float speed = mix(1.2, 2.0, COLOR.a) * (spark > 0.5 ? 1.4 : 1.0);
		float time = t * 0.4;
		vec3 p = start + direction * speed * time + vec3(0.0, -4.5 * time * time, 0.0);
		p.y = max(p.y, 0.02);
		VERTEX = p + VERTEX * (1.0 - t * 0.6);
	}
}

void fragment() {
	vec3 colour = srgb_to_linear(tint);
	ALBEDO = colour;
	ROUGHNESS = 0.9;
	SPECULAR = 0.1;
	EMISSION = colour * spark * 4.0;
}
