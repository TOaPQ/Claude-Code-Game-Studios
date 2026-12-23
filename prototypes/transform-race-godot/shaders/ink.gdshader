// PROTOTYPE - NOT FOR PRODUCTION
// 먹선: 화면 전체를 덮는 네모 한 장이 깊이 그림을 읽어 가까운 윤곽에만 짙은 선을 긋는다 (브라우저판 화면 보정의 먹선 부분).
// 연기, 불꽃, 풀처럼 깊이를 쓰지 않는 것들은 이 뒤에 그려져서 선이 붙지 않는다.
shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled, skip_vertex_transform;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 ink = vec3(0.0086, 0.0060, 0.0242);
uniform float strength = 0.7;


// Compatibility 렌더러는 셰이더가 내놓는 색을 sRGB 로 보고 다시 선형으로 바꾼다. 여기서는 선형으로 계산하므로 그 렌더러에서만 마지막에 sRGB 로 바꿔 내보낸다.
vec3 to_srgb(vec3 c) { c = max(c, vec3(0.0)); return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c)); }
vec3 to_lin(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float inv_z(vec2 uv, mat4 inv_proj) {
	float d = texture(depth_tex, uv).x;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec3 ndc = vec3(uv, d) * 2.0 - 1.0;
#else
	vec3 ndc = vec3(uv * 2.0 - 1.0, d);
#endif
	vec4 v = inv_proj * vec4(ndc, 1.0);
	return -v.w / v.z; // 1/z: 평면 위에서는 화면 좌표에 선형이라 바닥에는 선이 안 생긴다
}

void fragment() {
	vec2 o = 1.0 / VIEWPORT_SIZE;
	float iz = inv_z(SCREEN_UV, INV_PROJECTION_MATRIX);
	float z = 1.0 / max(iz, 1e-6);
	float e = 0.0;
	if (z < 150.0) {
		float l = max(inv_z(SCREEN_UV + vec2(o.x, 0.0), INV_PROJECTION_MATRIX) + inv_z(SCREEN_UV - vec2(o.x, 0.0), INV_PROJECTION_MATRIX) - 2.0 * iz, 0.0)
			+ max(inv_z(SCREEN_UV + vec2(0.0, o.y), INV_PROJECTION_MATRIX) + inv_z(SCREEN_UV - vec2(0.0, o.y), INV_PROJECTION_MATRIX) - 2.0 * iz, 0.0);
		float dg = max(inv_z(SCREEN_UV + o, INV_PROJECTION_MATRIX) + inv_z(SCREEN_UV - o, INV_PROJECTION_MATRIX) - 2.0 * iz, 0.0)
			+ max(inv_z(SCREEN_UV + vec2(o.x, -o.y), INV_PROJECTION_MATRIX) + inv_z(SCREEN_UV + vec2(-o.x, o.y), INV_PROJECTION_MATRIX) - 2.0 * iz, 0.0);
		e = smoothstep(0.03, 0.045, max(l, dg * 0.7) * z) * (1.0 - smoothstep(60.0, 120.0, z)) * strength;
	}
	ALBEDO = ink;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	ALBEDO = to_srgb(ALBEDO);
#endif
	ALPHA = e;
}
