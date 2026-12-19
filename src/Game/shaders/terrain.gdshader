// Ground of the map. Base colour comes from the vertex colours computed in
// TerrainView; everything that changes over time (season, snow, overlays,
// cursor) is applied here through uniforms, so nothing has to be rebuilt.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://shaders/common.gdshaderinc"

// Season state, set every frame by SeasonController (all 0..1).
uniform float autumn_amount = 0.0;
uniform float winter_amount = 0.0;
uniform float snow_amount = 0.0;

// Map data texture: one texel per cell (see MapDataTexture.cs for channels).
uniform sampler2D map_data : filter_nearest, repeat_disable;
// Repeating noise (see TextureLibrary.Noise): R broad, G medium, B fine, A blotches.
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
// Surface tiles (see TextureLibrary): layer 15 meadow, layer 10 earth.
uniform sampler2DArray albedo_array : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D map_data_smooth : filter_linear, repeat_disable;
uniform vec2 map_size = vec2(512.0);

// 0 none, 1 fertility, 2 walkability.
uniform int overlay_mode = 0;
uniform bool show_grid = false;
uniform vec2 hover_cell = vec2(-1.0);
uniform vec2 selected_cell = vec2(-1.0);

// Footprints (min x, min y, max x, max y, in cells) of the building under the cursor and of
// the selected one, outlined as a whole; an empty rectangle hides it.
uniform vec4 hover_rect = vec4(0.0);
uniform vec4 selected_rect = vec4(0.0);

// Rectangle being dragged by a tool, in cells (min x, min y, max x + 1, max y + 1);
// tool_color.a = 0 hides it.
uniform vec4 tool_rect = vec4(0.0);
uniform vec4 tool_color = vec4(0.0);

// Work area of the building being placed or selected: centre cell (x, y) and
// radius in cells (as the simulation counts them); radius 0 hides it.
uniform vec3 work_circle = vec3(0.0);

varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float cell_outline(vec2 cell, float width) {
	vec2 local = world_pos.xz - cell;
	if (any(lessThan(local, vec2(0.0))) || any(greaterThan(local, vec2(1.0)))) {
		return 0.0;
	}
	vec2 edge = min(local, 1.0 - local);
	return 1.0 - smoothstep(width * 0.5, width, min(edge.x, edge.y));
}

float rect_outline(vec4 rect, float width) {
	if (rect.z <= rect.x) {
		return 0.0;
	}
	// Just outside the footprint, where the model does not cover the line.
	vec2 outside = max(max(rect.xy - world_pos.xz, world_pos.xz - rect.zw), vec2(0.0));
	float d = length(outside);
	vec2 inside = min(world_pos.xz - rect.xy, rect.zw - world_pos.xz);
	d = d > 0.0 ? d : min(inside.x, inside.y);
	return 1.0 - smoothstep(width * 0.6, width, d);
}

void fragment() {
	vec3 base = srgb_to_linear(COLOR.rgb);

	// Grass is green-dominant; rock, sand and river bed are not.
	float grassiness = clamp((base.g - max(base.r, base.b)) * 8.0, 0.0, 1.0);

	// Meadow: broad patches of lusher and drier grass, mottled, with fine
	// tufts close up. Rock and sand get a grainy surface instead.
	vec2 p = world_pos.xz;
	vec4 n_far = texture(noise_tex, p * 0.0057);
	vec4 n_mid = texture(noise_tex, p * 0.047);
	vec4 n_near = texture(noise_tex, p * 0.21);
	float broad = n_far.r;
	float mottle = n_mid.g;
	float tuft = n_near.b * 0.6 + n_near.g * 0.4;
	// Meadow (doc 12): a fresh green in broad, soft washes, from a cool emerald
	// to a warm yellow-green, with only a little fine texture: it reads as a
	// painted lawn rather than a photograph of turf.
	vec3 lush = vec3(0.010, 0.062, 0.008);
	vec3 dry = vec3(0.056, 0.084, 0.006);
	vec3 cool = vec3(0.006, 0.050, 0.024);
	vec3 meadow = mix(lush, dry, clamp(broad * 1.6 - 0.35 + (mottle - 0.5) * 0.7, 0.0, 1.0));
	meadow = mix(meadow, cool, smoothstep(0.55, 0.8, n_far.a) * 0.6);
	meadow = mix(meadow, base * 0.4, 0.1);
	// Tussocks: darker clumps with lighter grass between.
	float clumps = smoothstep(0.38, 0.62, n_mid.b);
	float blades = texture(noise_tex, p * vec2(0.9, 0.35)).b;
	// Blades and tufts from the meadow tile, at two sizes so the repeat does not show.
	vec3 turf = texture(albedo_array, vec3(p * 0.37, 15.0)).rgb;
	vec3 turf_wide = texture(albedo_array, vec3(p.yx * 0.083 + 0.31, 15.0)).rgb;
	meadow *= mix(1.0, turf.g / 0.26, 0.45) * (0.8 + 0.2 * turf_wide.g / 0.21) * (0.88 + 0.16 * clumps) * (0.92 + 0.1 * tuft) * (0.95 + 0.1 * blades);
	vec3 bare = base * (0.8 + 0.35 * n_mid.r + 0.12 * (n_near.b - 0.5));
	base = mix(bare, meadow, grassiness);

	// Rock (F-023): grey, unsaturated ground above the water. Steep faces are darker
	// and warmer, with strata along the height; lichen on the gentler ledges.
	float saturation = max(base.r, max(base.g, base.b)) - min(base.r, min(base.g, base.b));
	float rock = (1.0 - grassiness) * (1.0 - smoothstep(0.03, 0.08, saturation)) * smoothstep(0.3, 1.2, world_pos.y);
	float steep = smoothstep(0.12, 0.55, 1.0 - world_normal.y);
	float strata = 0.5 + 0.5 * sin(world_pos.y * 2.4 + n_mid.r * 4.0 + n_far.g * 6.0);
	vec3 rock_color = base * (0.82 + 0.36 * n_mid.r) * mix(1.0, 0.45 + 0.25 * strata, steep);
	rock_color *= mix(vec3(1.0), vec3(1.1, 0.97, 0.82), steep * 0.7);
	float lichen = (1.0 - steep) * smoothstep(0.55, 0.75, n_mid.g) * (1.0 - smoothstep(0.25, 0.45, dot(base, vec3(0.33))));
	rock_color = mix(rock_color, vec3(0.040, 0.050, 0.026), lichen * 0.45);
	base = mix(base, rock_color, rock);
	vec3 autumn_tint = base * vec3(1.35, 1.0, 0.55);
	vec3 winter_tint = mix(base, vec3(dot(base, vec3(0.3, 0.55, 0.15))), 0.55) * vec3(0.95, 0.92, 0.85);
	vec3 color = mix(base, autumn_tint, autumn_amount * grassiness);
	color = mix(color, winter_tint, winter_amount * grassiness);

	// Snow: patchy at first, then full cover; less on steep slopes and none on water.
	float above_water = smoothstep(-0.05, 0.15, world_pos.y);
	float flatness = smoothstep(0.55, 0.85, world_normal.y);
	float patches = texture(noise_tex, world_pos.xz * 0.0155).r * 0.8 + (n_mid.g - 0.5) * 0.22 + (n_near.b - 0.5) * 0.08;
	float cover = smoothstep(patches, patches + 0.09, snow_amount * 1.15) * flatness * above_water;
	// Linear albedo: brighter values blow out under the sun with filmic tonemapping.
	// Drifts: wind-combed ripples, bluer and darker in the hollows.
	float drift = smoothstep(0.25, 0.75, n_mid.r * 0.55 + texture(noise_tex, p * vec2(0.035, 0.14)).g * 0.45);
	vec3 snow = mix(vec3(0.215, 0.25, 0.32), vec3(0.315, 0.335, 0.37), drift) * (0.95 + 0.1 * n_near.b);
	color = mix(color, snow, cover);

	vec2 uv = (floor(world_pos.xz) + 0.5) / map_size;
	vec4 data = texture(map_data, uv);

	// Packed earth: dirt roads, and the worn yards under and around buildings.
	// The smooth sample gives soft edges, broken up by noise; snow lies thinner there.
	vec4 smooth_data = texture(map_data_smooth, world_pos.xz / map_size);
	float ragged = (n_mid.g - 0.5) * 0.22 + (n_near.b - 0.5) * 0.08;
	float road = data.b > 0.6 ? 0.0 : smoothstep(0.13, 0.27, smooth_data.b + ragged * 0.6);
	float yard = smoothstep(0.22, 0.6, smooth_data.a + ragged * 1.6);
	float worn = max(road, yard * 0.85) * above_water;
	// Light sandy earth rather than brown mud (doc 12).
	vec3 dirt = vec3(0.34, 0.265, 0.17) * (0.85 + 0.25 * n_mid.r + 0.15 * (n_near.b - 0.5));
	dirt = mix(dirt, vec3(0.42, 0.39, 0.33), smoothstep(0.66, 0.74, n_near.g) * 0.5); // pebbles
	dirt *= clamp(dot(texture(albedo_array, vec3(p * 0.83, 10.0)).rgb, vec3(0.333)) / 0.095, 0.8, 1.15);
	color = mix(color, dirt, worn * (1.0 - cover * 0.6));

	// Stone roads: cobbles in staggered rows, grey-brown, with dark joints.
	float paved = data.b > 0.6 ? 0.0 : smoothstep(0.48, 0.56, smooth_data.b + ragged * 0.15) * above_water;
	vec2 cobble = p * 3.2;
	cobble.x += step(1.0, mod(floor(cobble.y), 2.0)) * 0.5;
	vec2 cell = fract(cobble) - 0.5;
	float joint = smoothstep(0.36, 0.48, max(abs(cell.x), abs(cell.y)) + (n_near.b - 0.5) * 0.1);
	vec3 stone = vec3(0.50, 0.47, 0.42) * (0.85 + 0.25 * fract(sin(dot(floor(cobble), vec2(12.9898, 78.233))) * 43758.5453));
	stone = mix(stone, vec3(0.26, 0.24, 0.21), joint * 0.7);
	color = mix(color, stone, paved * (1.0 - cover * 0.5));

	// Crop fields: tilled soil in three ridges per cell, running along X; snow fills the furrows first.
	float field = step(0.4, data.a) * step(data.a, 0.6) * above_water;
	float ridge = sin(p.y * 18.8496 - 1.5708 + (n_near.g - 0.5) * 1.4) * 0.5 + 0.5;
	vec3 soil = vec3(0.17, 0.095, 0.050) * (0.6 + 0.45 * ridge) * (0.85 + 0.3 * n_mid.r) * (0.92 + 0.2 * n_near.b);
	soil = mix(soil, snow, cover * (0.6 + 0.35 * (1.0 - ridge)));
	color = mix(color, soil, field);
	if (overlay_mode == 1) {
		// Red (poor) through yellow to green (rich); grey where nothing can grow.
		float fertility = data.r;
		vec3 ramp = fertility < 0.5
			? mix(vec3(0.55, 0.06, 0.03), vec3(0.65, 0.55, 0.05), fertility * 2.0)
			: mix(vec3(0.65, 0.55, 0.05), vec3(0.06, 0.45, 0.05), fertility * 2.0 - 1.0);
		ramp = fertility < 0.01 ? vec3(0.12) : ramp;
		color = mix(color, ramp, 0.78);
	} else if (overlay_mode == 2) {
		float walk = data.g;
		vec3 ramp = walk < 0.01 ? vec3(0.5, 0.03, 0.03) : mix(vec3(0.6, 0.4, 0.03), vec3(0.05, 0.3, 0.6), walk);
		color = mix(color, ramp, 0.7);
	} else if (overlay_mode == 3) {
		// Greyed (exposure would undo a plain darkening), so the happiness discs stand out.
		color = mix(vec3(dot(color, vec3(0.3, 0.5, 0.2))), color, 0.2) * 0.85;
	}

	if (show_grid) {
		vec2 f = fract(world_pos.xz);
		float line = 1.0 - smoothstep(0.0, 0.04, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
		color = mix(color, vec3(0.0), line * 0.25);
	}

	if (tool_color.a > 0.0) {
		if (p.x >= tool_rect.x && p.y >= tool_rect.y && p.x < tool_rect.z && p.y < tool_rect.w) {
			vec2 edge = min(p - tool_rect.xy, tool_rect.zw - p);
			float border = 1.0 - smoothstep(0.05, 0.15, min(edge.x, edge.y));
			color = mix(color, tool_color.rgb, tool_color.a * (0.45 + 0.55 * border));
		}
	}

	if (work_circle.z > 0.0) {
		// Cells whose centre is inside the radius are tinted; a brighter ring marks the edge.
		float inside = step(length(floor(p) - work_circle.xy), work_circle.z);
		float d = length(p - (work_circle.xy + 0.5));
		float ring = 1.0 - smoothstep(0.0, 0.35, abs(d - work_circle.z - 0.5));
		color = mix(color, vec3(0.95, 0.85, 0.45), inside * 0.16 + ring * 0.6);
	}

	color = mix(color, vec3(1.0, 1.0, 0.85), max(cell_outline(hover_cell, 0.08), rect_outline(hover_rect, 0.10)) * 0.8);
	color = mix(color, vec3(1.0, 0.85, 0.2), max(cell_outline(selected_cell, 0.12), rect_outline(selected_rect, 0.16)));

	ALBEDO = color;
	ROUGHNESS = mix(1.0, 0.75, cover);
	SPECULAR = 0.15;
}
