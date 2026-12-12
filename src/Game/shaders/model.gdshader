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

varying flat float layer;
varying vec3 world_normal;
varying vec3 world_position;
varying float model_y;

void vertex() {
	layer = UV2.x;
	model_y = VERTEX.y;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	if (model_y > reveal_height) {
		discard;
	}
	vec3 uvw = vec3(UV, floor(layer + 0.5));
	vec3 color = texture(albedo_array, uvw).rgb * srgb_to_linear(COLOR.rgb);

	// Snow on upward faces, patchy at first.
	float patch = fbm2(world_position.xz * 1.3 + world_position.y);
	float up = smoothstep(0.25, 0.75, world_normal.y);
	float cover = up * smoothstep(0.05 + patch * 0.3, 0.5 + patch * 0.3, snow_amount);
	color = mix(color, vec3(0.30, 0.325, 0.37), cover);

	color = mix(color, highlight_color, highlight * 0.12);
	EMISSION = highlight_color * highlight * 0.045;

	ALBEDO = color;
	NORMAL_MAP = texture(normal_array, uvw).rgb;
	NORMAL_MAP_DEPTH = normal_strength * (1.0 - cover * 0.8);
	ROUGHNESS = 0.92;
	SPECULAR = 0.12;
}
