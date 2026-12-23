// PROTOTYPE - NOT FOR PRODUCTION
// 하늘: 지평선 색에서 위쪽 파랑으로 (브라우저판과 같은 식)
shader_type sky;
uniform vec3 top = vec3(0.027, 0.275, 0.791);
uniform vec3 horizon = vec3(0.521, 0.855, 0.730);

// Compatibility 렌더러는 셰이더가 내놓는 색을 sRGB 로 보고 다시 선형으로 바꾼다. 여기서는 선형으로 계산하므로 그 렌더러에서만 마지막에 sRGB 로 바꿔 내보낸다.
vec3 to_srgb(vec3 c) { c = max(c, vec3(0.0)); return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c)); }
vec3 to_lin(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

float ramp(float y) { float t = clamp(y * 1.6, 0.0, 1.0); return t * t * (3.0 - 2.0 * t); }

void sky() {
	// 브라우저판 하늘은 위도 15도마다 꼭짓점이 있는 공에 색을 칠해 그 사이를 곧게 잇는다. 같은 계단으로 계산한다.
	float k = asin(clamp(EYEDIR.y, -1.0, 1.0)) / (PI / 12.0);
	float k0 = floor(k);
	COLOR = mix(horizon, top, mix(ramp(sin(k0 * PI / 12.0)), ramp(sin((k0 + 1.0) * PI / 12.0)), k - k0));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	COLOR = to_srgb(COLOR);
#endif
}
