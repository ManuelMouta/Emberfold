// Status icons drawn as camera-facing quads over villagers and buildings
// (StatusIconAtlas: map markers drawn from SVG). One MultiMesh;
// INSTANCE_CUSTOM.r picks the icon in a horizontal atlas. Icons grow with
// distance so they stay readable.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, shadows_disabled;

uniform sampler2D atlas : source_color, filter_linear_mipmap;
uniform float icon_count = 2.0;
uniform float icon_scale = 1.0; // the player's choice in the options
uniform float base_size = 0.8;
uniform float size_per_metre = 0.0137;

varying float icon;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float size = (base_size + distance(origin, CAMERA_POSITION_WORLD) * size_per_metre) * icon_scale;
	vec3 right = INV_VIEW_MATRIX[0].xyz;
	vec3 up = INV_VIEW_MATRIX[1].xyz;
	vec3 world = origin + (right * VERTEX.x + up * VERTEX.y) * size;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
	icon = INSTANCE_CUSTOM.r;
}

void fragment() {
	vec2 uv = vec2((UV.x + icon) / icon_count, UV.y);
	vec4 colour = texture(atlas, uv);
	if (colour.a < 0.05) {
		discard;
	}
	ALBEDO = colour.rgb;
	ALPHA = colour.a;
}
