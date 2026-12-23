// PROTOTYPE - NOT FOR PRODUCTION
// 화면 보정: 가장자리 색 번짐, 채도와 대비, 그늘은 남보라 / 밝은 곳은 크림색, 그늘 망점, 집중선, 비네트.
// 브라우저판 화면 보정 셰이더와 같은 식이다 (먹선만 ink.gdshader 로 따로 뺐다).
shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
uniform float speed = 0.0;
uniform float time = 0.0;
uniform float sat = 1.18;
uniform float con = 1.1;
uniform vec3 shadow_col : source_color = vec3(0.227, 0.180, 0.478);
uniform vec3 high_col : source_color = vec3(1.0, 0.945, 0.761);
uniform vec3 ink_col : source_color = vec3(0.090, 0.071, 0.169);
uniform float vig = 0.22;
uniform float ca_amount = 1.0;
uniform float dots = 0.1;

float hash(float n) { return fract(sin(n * 91.345) * 47453.5453); }

void fragment() {
	vec2 res = 1.0 / SCREEN_PIXEL_SIZE;
	vec2 c = SCREEN_UV - 0.5;
	float asp = res.x / res.y;
	vec2 cc = vec2(c.x * asp, -c.y);
	float r = length(cc) / length(vec2(0.5 * asp, 0.5));
	float ca = smoothstep(0.6, 1.0, r) * (1.5 + 1.5 * speed) * ca_amount;
	vec2 dir = normalize(c + 1e-5) * ca / res;
	vec3 col = vec3(texture(screen, SCREEN_UV + dir).r, texture(screen, SCREEN_UV).g, texture(screen, SCREEN_UV - dir).b);
	float l = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(vec3(l), col, sat);
	col = (col - 0.5) * con + 0.5;
	float sw = 1.0 - smoothstep(0.08, 0.55, l);
	col = mix(col, col * (shadow_col * 2.2 + 0.2), sw * 0.6) + shadow_col * 0.14 * sw;
	col = mix(col, col * high_col, smoothstep(0.6, 1.0, l) * 0.6);
	vec2 hp = mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071)) * FRAGCOORD.xy / 6.0;
	float dot_ = smoothstep(0.32, 0.22, length(fract(hp) - 0.5));
	col = mix(col, col * 0.72, dot_ * dots * (1.0 - smoothstep(0.12, 0.36, l)));
	float sv = smoothstep(0.35, 0.8, speed);
	if (sv > 0.0) {
		float a = atan(cc.y, cc.x);
		float k = floor(time * 12.0);
		float seg = floor(a * 28.6479);
		float f = fract(a * 28.6479);
		float bo = clamp(speed - 1.0, 0.0, 1.0);
		float on = step(0.62 - 0.3 * bo, hash(seg + k * 13.7));
		float len = 0.72 + 0.2 * hash(seg * 3.1 + k) - 0.42 * bo;
		float wedge = (1.0 - abs(f - 0.5) * 2.0) * smoothstep(len, 1.05, r);
		float m = on * smoothstep(0.25, 0.5, wedge) * sv;
		col = mix(col, hash(seg + k) > 0.3 + 0.5 * bo ? ink_col : mix(vec3(1.0), vec3(0.75, 0.93, 1.0), bo), m * 0.85);
	}
	col = mix(col, col * mix(vec3(1.0), shadow_col * 0.9, 0.75), smoothstep(0.55, 1.1, r) * vig * 2.0);
	COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
