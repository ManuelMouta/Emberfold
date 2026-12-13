// Trees, bushes and rocks (drawn with MultiMesh), textured from the generated
// array: UV2.x picks the layer, the vertex colour tints it.
//
// The vertex colour alpha tells the shader what each part of a model is:
//   1.0  deciduous foliage: changes colour in autumn, thins out and falls
//   0.5  evergreen foliage: stays green
//   0.0  bark, rock, berries: never changes
// The per-instance colour (brightness variation) is multiplied into COLOR by
// the engine before vertex() runs.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

#include "res://shaders/common.gdshaderinc"

uniform sampler2DArray albedo_array : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2DArray normal_array : filter_linear_mipmap, repeat_enable;
uniform float autumn_amount = 0.0;
uniform float leaf_amount = 1.0;
uniform float snow_amount = 0.0;

// Feet of the object under the cursor and of the selected one: the instance standing there lights up.
uniform vec3 hovered_origin = vec3(-1000.0);
uniform vec3 selected_origin = vec3(-1000.0);

varying flat float layer;
varying vec3 world_normal;
varying float part;
varying float variation;
varying float mark;
varying float leaves;
varying flat float lit;

void vertex() {
	part = COLOR.a;
	layer = UV2.x;
	mark = INSTANCE_CUSTOM.x;
	vec3 origin = MODEL_MATRIX[3].xyz;
	variation = hash12(origin.xz * 1.37);
	leaves = 1.0;
	lit = distance(origin.xz, selected_origin.xz) < 0.02 ? 1.0 : (distance(origin.xz, hovered_origin.xz) < 0.02 ? 0.45 : 0.0);

	if (part > 0.75) {
		// Each tree loses its leaves at a slightly different time: the crown
		// thins out (see the cut-out below) and then shrinks onto its branches.
		leaves = clamp(leaf_amount * 1.35 - variation * 0.35, 0.0, 1.0);
		vec3 canopy_centre = vec3(0.0, 3.0, 0.0);
		VERTEX = mix(canopy_centre, VERTEX, smoothstep(0.0, 0.35, leaves));
	} else if (part > 0.25) {
		// Boughs sway a little in the wind.
		float sway = sin(TIME * 1.3 + origin.x * 0.7 + origin.z * 0.9 + VERTEX.y) * 0.02 * length(VERTEX.xz);
		VERTEX.y += sway;
	}

	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 uvw = vec3(UV, floor(layer + 0.5));
	vec4 texel = texture(albedo_array, uvw);
	vec3 color = texel.rgb * srgb_to_linear(COLOR.rgb);

	if (part > 0.25) {
		// Foliage is cut out of its texture; a thinning crown lets more through.
		float threshold = part > 0.75 ? mix(0.97, 0.45, smoothstep(0.1, 0.9, leaves)) : 0.42;
		if (texel.a < threshold) {
			discard;
		}
	}

	if (part > 0.75) {
		// Each tree its own green (doc 12): from a warm yellow-green to a cool emerald.
		color *= mix(vec3(1.10, 1.05, 0.62), vec3(0.78, 1.0, 0.92), variation);

		// Autumn: from green to yellow, orange or red, depending on the tree.
		vec3 autumn = mix(vec3(0.80, 0.50, 0.07), vec3(0.62, 0.15, 0.04), variation);
		float turn = clamp(autumn_amount * 1.4 - variation * 0.4, 0.0, 1.0);
		color = mix(color, autumn * (0.35 + 1.6 * dot(color, vec3(0.33))), turn);
	} else if (part > 0.25) {
		// Evergreens get darker and bluer in winter.
		color *= mix(vec3(1.0), vec3(0.8, 0.85, 0.9), snow_amount);
	}

	// Snow settles on upward faces.
	vec3 n = FRONT_FACING ? world_normal : -world_normal;
	float up = smoothstep(0.35, 0.8, part > 0.25 ? abs(world_normal.y) : n.y);
	float cover = up * smoothstep(0.1, 0.6, snow_amount);
	color = mix(color, vec3(0.30, 0.325, 0.37), cover);

	// Marked for gathering (task 25.3): the object keeps its own colours under a
	// light violet tint, and its outline glows and breathes, like a plan drawn
	// over it. Violet is in no season: not the leaves' green or autumn orange,
	// nor the grey-blue of snow and winter needles. Grey when out of reach.
	if (mark > 1.5) {
		color = mix(color, vec3(0.25), 0.6);
	} else if (mark > 0.5) {
		// A warm violet, leaning to magenta: clear of the blue-green needles and blue shadows of D68.
		const vec3 planned = vec3(0.92, 0.34, 1.0);
		float pulse = 0.5 + 0.5 * sin(TIME * 2.4);
		// Thin trunks are almost all outline and leaf cards face every way: keep the outline faint.
		float rim = pow(1.0 - clamp(abs(dot(normalize(NORMAL), VIEW)), 0.0, 1.0), 4.0) * (part > 0.25 ? 0.4 : 0.7);
		color = mix(color, planned * 0.5, 0.38);
		EMISSION = planned * (0.02 + 0.05 * pulse + rim * (0.06 + 0.08 * pulse));
	}

	color = mix(color, highlight_color, lit * 0.15);
	EMISSION += highlight_color * lit * 0.05;

	ALBEDO = color;
	NORMAL_MAP = texture(normal_array, uvw).rgb;
	NORMAL_MAP_DEPTH = 0.8;
	// Leaves and needles let some light through.
	BACKLIGHT = part > 0.25 ? vec3(0.10, 0.16, 0.04) : vec3(0.0);
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
}
