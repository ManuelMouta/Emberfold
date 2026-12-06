// Trees, bushes and rocks (drawn with MultiMesh).
//
// The vertex colour alpha tells the shader what each part of a model is:
//   1.0  deciduous foliage: changes colour in autumn and falls in winter
//   0.5  evergreen foliage: stays green
//   0.0  bark, rock, berries: never changes
// The per-instance colour (brightness variation) is multiplied into COLOR by
// the engine before vertex() runs.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

uniform float autumn_amount = 0.0;
uniform float leaf_amount = 1.0;
uniform float snow_amount = 0.0;

varying vec3 world_normal;
varying float part;
varying float variation;
varying float mark;

void vertex() {
	part = COLOR.a;
	mark = INSTANCE_CUSTOM.x;
	vec3 origin = MODEL_MATRIX[3].xyz;
	variation = hash12(origin.xz * 1.37);

	float deciduous = step(0.75, part);
	if (deciduous > 0.5) {
		// Each tree loses its leaves at a slightly different time. The canopy
		// shrinks towards its own centre, so a bare tree keeps its branches.
		float leaves = clamp(leaf_amount * 1.35 - variation * 0.35, 0.0, 1.0);
		vec3 canopy_centre = vec3(0.0, 3.0, 0.0);
		VERTEX = mix(canopy_centre, VERTEX, leaves);
	}

	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 color = srgb_to_linear(COLOR.rgb);

	if (part > 0.75) {
		// Autumn: from green to yellow, orange or red, depending on the tree.
		vec3 autumn = mix(vec3(0.85, 0.55, 0.08), vec3(0.75, 0.18, 0.05), variation);
		float turn = clamp(autumn_amount * 1.4 - variation * 0.4, 0.0, 1.0);
		color = mix(color, autumn * (0.6 + 0.4 * dot(color, vec3(1.0))), turn);
	} else if (part > 0.25) {
		// Evergreens get darker and bluer in winter.
		color *= mix(vec3(1.0), vec3(0.8, 0.85, 0.9), snow_amount);
	}

	// Snow settles on upward faces.
	float up = smoothstep(0.35, 0.8, world_normal.y);
	float cover = up * smoothstep(0.1, 0.6, snow_amount);
	color = mix(color, vec3(0.60, 0.63, 0.68), cover);

	// Marked for gathering: a warm highlight that pulses gently; grey when out of reach.
	if (mark > 1.5) {
		color = mix(color, vec3(0.25), 0.6);
	} else if (mark > 0.5) {
		float pulse = 0.5 + 0.5 * sin(TIME * 3.0);
		color = mix(color, vec3(0.95, 0.55, 0.12), 0.55);
		EMISSION = vec3(0.35, 0.16, 0.02) * (0.6 + 0.4 * pulse);
	}

	ALBEDO = color;
	ROUGHNESS = 0.95;
	SPECULAR = 0.15;
}
