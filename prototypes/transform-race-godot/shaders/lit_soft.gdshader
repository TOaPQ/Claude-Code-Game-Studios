// PROTOTYPE - NOT FOR PRODUCTION
// 브라우저판의 기본 재질(MeshStandardMaterial + 하늘/땅 반구 조명 + 거리 제곱 안개)을 한 셰이더로 옮겼다.
// (풀 포기용: 깊이를 쓰지 않아서 먹선이 붙지 않는다. 나머지는 lit.gdshader 와 같다)
// 색은 꼭짓점 색(선형 값) x tint x 그림. 반구 조명과 안개는 엔진 것을 끄고 여기서 직접 계산해서 브라우저판과 같은 식을 쓴다.
shader_type spatial;
render_mode ambient_light_disabled, fog_disabled, depth_draw_never, cull_disabled;

uniform vec3 tint = vec3(1.0);            // 선형 색
uniform bool use_vcol = true;
uniform bool use_tex = false;
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool flat_shade = true;           // 면마다 각지게 (뼈대로 휜 뒤에도)
uniform float rough = 0.85;
uniform float emit_tex = 0.0;             // 그림을 스스로 빛나게 하는 정도 (뼈대 모델 0.28)
uniform vec3 emit = vec3(0.0);            // 선형 색
uniform vec3 accent = vec3(1.0);          // 안장 면(꼭짓점 색 알파 0)에 칠하는 레이서 색
uniform vec3 hemi_sky = vec3(0.337, 0.468, 1.0);
uniform vec3 hemi_ground = vec3(0.145, 0.098, 0.392);
uniform float hemi_energy = 0.5093;       // 1.6 / pi
uniform vec3 fog_color = vec3(0.521, 0.855, 0.730);
uniform float fog_density = 0.0034;

// Compatibility 렌더러는 셰이더가 내놓는 색을 sRGB 로 보고 다시 선형으로 바꾼다. 여기서는 선형으로 계산하므로 그 렌더러에서만 마지막에 sRGB 로 바꿔 내보낸다.
vec3 to_srgb(vec3 c) { c = max(c, vec3(0.0)); return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c)); }
vec3 to_lin(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

varying vec3 v_alb;   // 안개까지 먹인 선형 바탕색 (light 에서 쓴다)
varying vec3 v_base;  // 해 없이 나가는 선형 색 (반구 조명 + 스스로 내는 빛 + 안개)

void fragment() {
	vec3 n = NORMAL;
	if (flat_shade) {
		n = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
		if (dot(n, VERTEX) > 0.0) { n = -n; }
		NORMAL = n;
	}
	vec3 a = tint;
	if (use_vcol) {
		a *= mix(use_tex ? vec3(min(1.0, accent.r * 1.8 + 0.1), accent.g * 1.2, accent.b * 1.2) : accent, COLOR.rgb, step(0.5, COLOR.a));
	}
	vec3 t = vec3(1.0);
	if (use_tex) {
		t = texture(tex, UV).rgb;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		t = to_lin(t);
#endif
		a *= t;
	}
	float wy = (INV_VIEW_MATRIX * vec4(n, 0.0)).y;
	vec3 em = a * mix(hemi_ground, hemi_sky, 0.5 + 0.5 * wy) * hemi_energy + emit + (use_tex ? t * emit_tex : vec3(0.0));
	float fd = fog_density * -VERTEX.z;
	float f = 1.0 - exp(-fd * fd);
	ALBEDO = a * (1.0 - f);
	SPECULAR = 0.5 * (1.0 - f);
	ROUGHNESS = rough;
	ALPHA = 1.0;
	EMISSION = em * (1.0 - f) + fog_color * f;
	v_alb = ALBEDO;
	v_base = EMISSION;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	ALBEDO = to_srgb(ALBEDO);
	EMISSION = to_srgb(EMISSION);
#endif
}

// 해 빛. 브라우저판과 같은 람베르트 확산만 쓴다 (거칠기 0.85 이상이라 반사광은 거의 없어서 뺐다).
// Compatibility 렌더러는 그림자 있는 해를 따로 한 번 더 그려 sRGB 값끼리 더한다. 그대로 두면 햇빛 든 곳이 두 배쯤 밝아지므로,
// 더해졌을 때 "선형으로 합친 뒤 sRGB 로 바꾼 값"이 되도록 거꾸로 계산한 양을 내보낸다.
void light() {
	vec3 d = LIGHT_COLOR * ATTENUATION * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) / PI;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec3 want = to_srgb(min(v_base + v_alb * d, vec3(1.0))) - to_srgb(min(v_base, vec3(1.0)));
	DIFFUSE_LIGHT += to_lin(max(want, vec3(0.0))) / max(v_alb, vec3(1e-4));
#else
	DIFFUSE_LIGHT += d;
#endif
}
