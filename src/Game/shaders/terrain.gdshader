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
uniform vec2 map_size = vec2(512.0);

// 0 none, 1 fertility, 2 walkability.
uniform int overlay_mode = 0;
uniform bool show_grid = false;
uniform vec2 hover_cell = vec2(-1.0);
uniform vec2 selected_cell = vec2(-1.0);

// Rectangle being dragged by a tool, in cells (min x, min y, max x + 1, max y + 1);
// tool_color.a = 0 hides it.
uniform vec4 tool_rect = vec4(0.0);
uniform vec4 tool_color = vec4(0.0);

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

void fragment() {
	vec3 base = srgb_to_linear(COLOR.rgb);

	// Grass is green-dominant; rock, sand and river bed are not.
	float grassiness = clamp((base.g - max(base.r, base.b)) * 8.0, 0.0, 1.0);
	vec3 autumn_tint = base * vec3(1.35, 1.0, 0.55);
	vec3 winter_tint = mix(base, vec3(dot(base, vec3(0.3, 0.55, 0.15))), 0.55) * vec3(0.95, 0.92, 0.85);
	vec3 color = mix(base, autumn_tint, autumn_amount * grassiness);
	color = mix(color, winter_tint, winter_amount * grassiness);

	// Snow: patchy at first, then full cover; less on steep slopes and none on water.
	float above_water = smoothstep(-0.05, 0.15, world_pos.y);
	float flatness = smoothstep(0.55, 0.85, world_normal.y);
	float patches = fbm2(world_pos.xz * 0.12);
	float cover = smoothstep(patches * 0.8, patches * 0.8 + 0.25, snow_amount * 1.15) * flatness * above_water;
	// Linear albedo: brighter values blow out under the sun with filmic tonemapping.
	vec3 snow = vec3(0.60, 0.63, 0.68);
	color = mix(color, snow, cover);

	vec2 uv = (floor(world_pos.xz) + 0.5) / map_size;
	vec4 data = texture(map_data, uv);

	// Dirt roads: packed earth with soft, irregular edges; snow stays thinner on them.
	if (data.b > 0.25 && data.b < 0.6) {
		vec2 f = fract(world_pos.xz) - 0.5;
		float ragged = fbm2(world_pos.xz * 3.1) * 0.25;
		float inner = 1.0 - smoothstep(0.42 - ragged, 0.55, max(abs(f.x), abs(f.y)) * 0.6);
		vec3 dirt = vec3(0.30, 0.22, 0.14) * (0.85 + 0.3 * fbm2(world_pos.xz * 1.7));
		color = mix(color, dirt, clamp(0.85 * inner + 0.4, 0.0, 0.95) * (1.0 - cover * 0.6));
	}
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
	}

	if (show_grid) {
		vec2 f = fract(world_pos.xz);
		float line = 1.0 - smoothstep(0.0, 0.04, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
		color = mix(color, vec3(0.0), line * 0.25);
	}

	if (tool_color.a > 0.0) {
		vec2 p = world_pos.xz;
		if (p.x >= tool_rect.x && p.y >= tool_rect.y && p.x < tool_rect.z && p.y < tool_rect.w) {
			vec2 edge = min(p - tool_rect.xy, tool_rect.zw - p);
			float border = 1.0 - smoothstep(0.05, 0.15, min(edge.x, edge.y));
			color = mix(color, tool_color.rgb, tool_color.a * (0.45 + 0.55 * border));
		}
	}

	color = mix(color, vec3(1.0, 1.0, 0.85), cell_outline(hover_cell, 0.08) * 0.8);
	color = mix(color, vec3(1.0, 0.85, 0.2), cell_outline(selected_cell, 0.12));

	ALBEDO = color;
	ROUGHNESS = mix(1.0, 0.75, cover);
	SPECULAR = 0.15;
}
