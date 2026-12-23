// PROTOTYPE - NOT FOR PRODUCTION
// 조각 효과 한 가지를 빛을 더하는 방식으로 그린다 (연기, 빛 번짐, 불똥, 불꽃, 바퀴 자국)를 그린다. 조각마다 색(COLOR)과 옅어지는 정도(INSTANCE_CUSTOM.x)가 따로 온다.
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, fog_disabled, blend_add;

uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable;
uniform bool use_tex = false;
uniform float opacity = 1.0;
varying float v_a;


// Compatibility 렌더러는 셰이더가 내놓는 색을 sRGB 로 보고 다시 선형으로 바꾼다. 여기서는 선형으로 계산하므로 그 렌더러에서만 마지막에 sRGB 로 바꿔 내보낸다.
vec3 to_srgb(vec3 c) { c = max(c, vec3(0.0)); return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c)); }
vec3 to_lin(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

void vertex() {
	v_a = INSTANCE_CUSTOM.x;
}

void fragment() {
	vec4 t = use_tex ? texture(tex, UV) : vec4(1.0);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	ALBEDO = t.rgb * to_srgb(COLOR.rgb);
#else
	ALBEDO = t.rgb * COLOR.rgb; // 그림 x 꼭짓점 색 x 조각 색
#endif
	ALPHA = t.a * v_a * opacity;
}
