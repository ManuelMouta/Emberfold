// River and lakes: one flat plane at water level. Waves are procedural
// normals; depth (from the depth buffer) gives the colour and a soft shore.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_back;

#include "res://shaders/common.gdshaderinc"

uniform sampler2D depth_texture : hint_depth_texture, filter_linear;
uniform vec3 shallow_color : source_color = vec3(0.24, 0.48, 0.52);
uniform vec3 deep_color : source_color = vec3(0.07, 0.20, 0.33);
uniform float ice_amount = 0.0;

varying vec3 world_pos;

float wave_height(vec2 p, float t) {
	return fbm2(p * 0.35 + vec2(t * 0.25, t * 0.12)) + fbm2(p * 0.9 - vec2(t * 0.18, -t * 0.3)) * 0.5;
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float t = TIME;
	vec2 p = world_pos.xz;
	float e = 0.15;
	float h = wave_height(p, t);
	float hx = wave_height(p + vec2(e, 0.0), t);
	float hz = wave_height(p + vec2(0.0, e), t);
	vec3 n = normalize(vec3(h - hx, e * 6.0, h - hz));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	// Water depth along the view ray, from the depth buffer.
	float depth = texture(depth_texture, SCREEN_UV).r;
	vec4 ground = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	ground.xyz /= ground.w;
	float thickness = max(VERTEX.z - ground.z, 0.0);

	float deep = smoothstep(0.0, 2.5, thickness);
	vec3 color = mix(shallow_color, deep_color, deep);
	float foam = (1.0 - smoothstep(0.0, 0.35, thickness)) * (0.6 + 0.4 * h);
	color = mix(color, vec3(0.85, 0.9, 0.92), foam * 0.5);
	color = mix(color, vec3(0.78, 0.84, 0.9), ice_amount);

	ALBEDO = color;
	ALPHA = mix(clamp(smoothstep(0.0, 0.6, thickness) * 0.9 + 0.1, 0.0, 1.0), 1.0, ice_amount);
	ROUGHNESS = mix(0.08, 0.5, ice_amount);
	METALLIC = 0.0;
	SPECULAR = 0.6;
}
