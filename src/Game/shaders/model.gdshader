// Textured models (buildings, props, the cart): each face samples one layer
// of the generated texture array (UV2.x), tinted by the vertex colour, with
// the layer's normal map. Snow settles on faces that look up.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

uniform sampler2DArray albedo_array : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray normal_array : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float snow_amount = 0.0;
uniform float normal_strength = 1.0;

// A building under construction shows only below this height (model space).
instance uniform float reveal_height = 1000.0;

// 0 none, up to 1 for the selected building: the whole model lights up.
instance uniform float highlight = 0.0;

// A building on fire (task 27.1), 0 intact to 1 burnt through. It chars in
// patches, from its upper parts and its openings inwards; embers glow in the
// cracks of the charred wood; the fire inside lights the windows and the door;
// and late on the roof falls in (BuildingView lowers reveal_height, and the
// cut is ragged and glowing while burn is above 0).
instance uniform float burn = 0.0;

varying flat float layer;
varying vec3 world_normal;
varying vec3 world_position;
varying float model_y;
// UV2.y: 1 on window panes and doors (BuildingModels), 0 elsewhere.
varying float opening;

const vec3 ember_color = vec3(1.0, 0.36, 0.06);

void vertex() {
	layer = UV2.x;
	opening = UV2.y;
	model_y = VERTEX.y;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// A burning building's broken top edge is ragged; a site's is level.
	float ragged = burn > 0.0 ? (fbm2(world_position.xz * 2.7 + model_y * 1.3) - 0.5) * 0.8 : 0.0;
	if (model_y > reveal_height + ragged) {
		discard;
	}
	vec3 uvw = vec3(UV, floor(layer + 0.5));
	vec3 color = texture(albedo_array, uvw).rgb * srgb_to_linear(COLOR.rgb);

	// Old roofs (task 29.4): broad patches of grime and moss over the thatch,
	// tiles, stone slates and shingles, so a big roof never shows its texture repeating.
	if ((uvw.z == 3.0 || uvw.z == 4.0 || uvw.z == 17.0 || uvw.z == 18.0) && model_y > 1.2) {
		float age = fbm2(world_position.xz * 0.75 + world_position.y * 0.4 + 23.0);
		float moss = smoothstep(0.42, 0.8, age) * smoothstep(0.2, 0.6, world_normal.y);
		color = mix(color, color * vec3(0.74, 0.8, 0.56), moss * 0.6);
	}

	// Snow on upward faces, patchy at first; a fire melts it.
	float patch = fbm2(world_position.xz * 1.3 + world_position.y);
	float up = smoothstep(0.25, 0.75, world_normal.y);
	float cover = up * smoothstep(0.05 + patch * 0.3, 0.5 + patch * 0.3, snow_amount) * (1.0 - smoothstep(0.0, 0.2, burn));
	color = mix(color, vec3(0.30, 0.325, 0.37), cover);

	vec3 glow = vec3(0.0);
	if (burn > 0.0) {
		float n = fbm2(world_position.xz * 0.9 + world_position.y * 0.6);
		float flicker = 0.65 + 0.35 * sin(TIME * 7.3 + n * 23.0) * sin(TIME * 3.1 + n * 9.0);

		// Char: the fire climbs, so the upper parts and the openings go first.
		float reach = burn * 1.6 + clamp(model_y * 0.1, 0.0, 0.3) + opening * 0.4 - 0.3;
		float charred = smoothstep(n - 0.08, n + 0.08, reach);
		color = mix(color, vec3(0.035, 0.03, 0.028) * (0.6 + 0.8 * n), charred);

		// Embers: short, broken cracks in what has charred, a few at a time,
		// fading once it is burnt through.
		vec3 p = world_position * vec3(3.1, 2.3, 3.1);
		float crack = 1.0 - smoothstep(0.0, 0.035, abs(fbm2(p.xz + p.y * 1.7) - 0.5));
		crack *= smoothstep(0.58, 0.72, fbm2(world_position.xz * 1.9 - world_position.y * 1.3 + 17.0));
		glow += ember_color * crack * charred * flicker * 1.4 * (1.0 - 0.6 * smoothstep(0.85, 1.0, burn));
		// A dull red heat over the charred wood, stronger as the fire peaks.
		glow += vec3(0.5, 0.09, 0.02) * charred * smoothstep(0.55, 0.85, n) * 0.25 * smoothstep(0.2, 0.6, burn) * flicker;

		// The fire inside shows through the windows and the door.
		float lit = opening * smoothstep(0.02, 0.15, burn);
		color = mix(color, vec3(0.08, 0.03, 0.01), lit);
		glow += vec3(1.0, 0.52, 0.14) * lit * flicker * 3.0;

		// The broken edge of a fallen roof glows.
		glow += ember_color * (1.0 - smoothstep(0.0, 0.35, reveal_height + ragged - model_y)) * flicker * 2.5;
	}

	color = mix(color, highlight_color, highlight * 0.12);
	EMISSION = highlight_color * highlight * 0.045 + glow;

	ALBEDO = color;
	NORMAL_MAP = texture(normal_array, uvw).rgb;
	NORMAL_MAP_DEPTH = normal_strength * (1.0 - cover * 0.8);
	ROUGHNESS = 0.92;
	SPECULAR = 0.12;
}
