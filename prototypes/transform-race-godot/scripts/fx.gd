# PROTOTYPE - NOT FOR PRODUCTION
# 조각 효과. 브라우저판 "조각 효과" 부분을 그대로 옮겼다 (2026-12-23 세 번의 손질과 연기 자리 고친 것 포함).
#   chip  부서진 조각 (네모)            puff  연기와 먼지 (카메라를 보는 구름 그림, 커지면서 옅어진다)
#   spark 불똥 (짧고 빛나는 바늘)        flame 분사 불꽃 (빛을 더하는 원뿔)
#   glow  빛 번짐 (둥근 빛)              mark  바퀴 자국 (바닥에 누운 얇은 띠, 서서히 옅어진다)
# 자리와 속도는 곧은 좌표로 계산하고, 그릴 때 고리 위로 옮긴다.
class_name Fx
extends Node3D

const PMAX := 900
const KINDS := ["chip", "mark", "puff0", "puff1", "glow", "spark", "flame"]
## 연기: 명암도 그림도 없는 단색 원 덩이 두 톤 (브라우저판과 같은 #DRIVE Rally 방식). 둘째가 그늘 톤이고 밝은 톤 뒤에 그려진다
const PUFF_TONE := [0xffffff, 0xb6bacb]
## 연기 한 덩이의 최대 크기 (m)
const PUFF_MAX := 1.25
## 부스터와 연기가 캐릭터를 가리지 않게 효과 크기를 몸 크기(half = 몸통 반폭)에 맞춘다. 작은 몸은 작게
const BODY_SCALE := {base = 0.45, per_half = 0.65, min = 0.55, max = 1.2}

var parts: Array = []
var muted := false # 화면 없이 규칙만 돌 때
var view_s := INF # 카메라가 따라가는 자리. 여기서 먼 곳의 조각은 만들지 않는다
const VIEW_FAR := 95.0
var rng := Geo.Rng.new(20261217)
var dust_color: int = World.DUST
var _mm := {}
var _force_kind := ""
var _last: Dictionary = {}


func _ready() -> void:
	var world: World = get_parent().get_node("World")
	var quad_xy := PackedVector3Array([Vector3(-0.5, -0.5, 0), Vector3(0.5, -0.5, 0), Vector3(0.5, 0.5, 0), Vector3(-0.5, -0.5, 0), Vector3(0.5, 0.5, 0), Vector3(-0.5, 0.5, 0)])
	var quad_uv := PackedVector2Array([Vector2(0, 1), Vector2(1, 1), Vector2(1, 0), Vector2(0, 1), Vector2(1, 0), Vector2(0, 0)])
	var flat := PackedVector3Array([Vector3(-0.5, 0, 0.5), Vector3(0.5, 0, 0.5), Vector3(0.5, 0, -0.5), Vector3(-0.5, 0, 0.5), Vector3(0.5, 0, -0.5), Vector3(-0.5, 0, -0.5)])
	# 불똥 바늘
	var needle := Geo.xf(Geo.octa(0.5), Transform3D(Basis.from_scale(Vector3(0.22, 1, 0.22)), Vector3.ZERO))
	# 불꽃 원뿔: 각진 다섯 모, 단색. 굵은 쪽이 원점(분사구), 뾰족한 끝이 +y(뒤)
	var cone := PackedVector3Array()
	for i in 5:
		var a0 := TAU * i / 5.0
		var a1 := TAU * (i + 1) / 5.0
		var c0 := Vector3(sin(a0), 0, cos(a0)) * 0.5
		var c1 := Vector3(sin(a1), 0, cos(a1)) * 0.5
		cone.append_array([c0, c1, Vector3(0, 1, 0), Vector3.ZERO, c1, c0])
	# 번쩍임: 뾰족한 여덟 갈래 별 (카메라를 본다)
	var star := PackedVector3Array()
	for i in 16:
		var a0 := TAU * i / 16.0
		var a1 := TAU * (i + 1) / 16.0
		star.append_array([Vector3.ZERO, Vector3(cos(a0), sin(a0), 0) * (0.2 if i % 2 else 0.5), Vector3(cos(a1), sin(a1), 0) * (0.2 if (i + 1) % 2 else 0.5)])
	_add_kind("chip", Geo.mesh(Geo.box(1, 1, 1)), world.lit({rough = 1.0}), true)
	_add_kind("mark", Geo.mesh(flat, PackedColorArray(), quad_uv), _fx_mat(false, _streak_tex(), 1.0), false, -2)
	var disc := PackedVector3Array()
	for i in 22:
		var a0 := TAU * i / 22.0
		var a1 := TAU * (i + 1) / 22.0
		disc.append_array([Vector3.ZERO, Vector3(cos(a0), sin(a0), 0) * 0.5, Vector3(cos(a1), sin(a1), 0) * 0.5])
	for i in PUFF_TONE.size():
		var tone := PackedColorArray()
		tone.resize(disc.size())
		tone.fill(Geo.lin(PUFF_TONE[i]))
		_add_kind("puff%d" % i, Geo.mesh(disc, tone), _fx_mat(false, null, 1.0), false, 1 - i)
	# 불꽃, 불똥, 번쩍임도 연기처럼 단색 면이다 (빛을 더하는 방식은 쓰지 않는다)
	_add_kind("flame", Geo.mesh(cone), _fx_mat(false, null, 1.0), false, 2)
	_add_kind("glow", Geo.mesh(star), _fx_mat(false, null, 1.0), false, 3)
	_add_kind("spark", Geo.mesh(needle), _fx_mat(false, null, 1.0), false, 3)


func _fx_mat(_additive: bool, tex: Texture2D, opacity: float) -> ShaderMaterial:
	var m := ShaderMaterial.new()
	m.shader = preload("res://shaders/fx.gdshader")
	m.set_shader_parameter("use_tex", tex != null)
	if tex:
		m.set_shader_parameter("tex", tex)
	m.set_shader_parameter("opacity", opacity)
	return m


func _add_kind(kind: String, mesh: Mesh, mat: Material, shadow: bool, priority: int = 0) -> void:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.use_custom_data = true
	mm.mesh = mesh
	mm.instance_count = PMAX
	mm.visible_instance_count = 0
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = mm
	if mat is ShaderMaterial and priority != 0:
		mat.render_priority = priority
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.custom_aabb = AABB(Vector3(-600, -200, -600), Vector3(1200, 600, 1200))
	add_child(mi)
	_mm[kind] = mm


# ───────── 그림 (브라우저판은 캔버스에 그렸다) ─────────
func _tex_from(fn: Callable) -> ImageTexture:
	var img := Image.create(128, 128, true, Image.FORMAT_RGBA8)
	for y in 128:
		for x in 128:
			img.set_pixel(x, y, fn.call(x + 0.5, y + 0.5))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


func _streak_tex() -> ImageTexture:
	return _tex_from(func(x: float, _y: float) -> Color:
		var t := x / 128.0
		var a := t / 0.3 if t < 0.3 else (1.0 if t < 0.7 else (1.0 - t) / 0.3)
		return Color(1, 1, 1, clampf(a, 0.0, 1.0)))


func _over(dst: Color, src: Color) -> Color:
	var a := src.a + dst.a * (1.0 - src.a)
	if a <= 0.0001:
		return Color(0, 0, 0, 0)
	return Color((src.r * src.a + dst.r * dst.a * (1.0 - src.a)) / a, (src.g * src.a + dst.g * dst.a * (1.0 - src.a)) / a, (src.b * src.a + dst.b * dst.a * (1.0 - src.a)) / a, a)


# ───────── 만들기 ─────────
func rand(a: float = 1.0, b: float = INF) -> float:
	return rng.next() * a if b == INF else a + rng.next() * (b - a)


func clear() -> void:
	parts.clear()


## 조각 n 개를 흩뿌린다. kind 를 비우면 먼지 색일 때 연기, 아니면 네모 조각.
func burst(pos: Vector3, n: int, color: int, speed: float, size: float, life: float = 0.7, up: float = 1.0, dir = null, kind: String = "") -> void:
	if muted or (view_s != INF and absf(-pos.z - view_s) > VIEW_FAR):
		return
	var forced := kind != ""
	if not forced:
		kind = "puff" if color == dust_color else "chip"
	var soft := kind == "puff" and not forced # 발 먼지: 구름 그림은 덩어리보다 크게 그려야 같은 크기로 보인다
	var spread := 0.0 if kind in ["flame", "glow", "mark"] else (0.25 if kind == "spark" else 1.0)
	for i in n:
		if parts.size() >= PMAX:
			return
		var v := Vector3(rand(-1, 1), rand(0.2, 1) * up, rand(-1, 1)) * (speed * rand(0.4, 1))
		if dir != null:
			v = v * 0.18 + (dir as Vector3) * (speed * rand(0.7, 1.2))
		var p := pos + Vector3(rand(-0.4, 0.4), rand(0, 0.5), rand(-0.4, 0.4)) * spread
		var lf := life * rand(0.6, 1)
		_last = {kind = kind, p = p, v = v, life = lf, max = life, size = size * rand(0.6, 1.3) * (2.2 if soft else 1.0), color = color, rot = rand(6), len = 0.0, att = null, o = null}
		parts.append(_last)


func last(kind: String):
	return _last if not parts.is_empty() and is_same(parts[-1], _last) and _last.kind == kind else null


func glow_at(p: Vector3, color: int, size: float, life: float) -> void:
	burst(p, 1, color, 0, size, life, 0, null, "glow")
	var q = last("glow")
	if q:
		q.life = life
		q.max = life
		q.size = size


## 달리는 몸 기준의 자리: 뒤로 d, 오른쪽으로 off 만큼 (길이 휘어 있어도 몸이 보는 쪽 그대로)
func behind(r: Racer, d: float, off: float, y: float, h: float = INF) -> Vector3:
	if h == INF:
		h = r.head
	return Vector3(Course.cx(r.s) + r.u - d * sin(h) + off * cos(h), y, -(r.s - d * cos(h) - off * sin(h)))


static func body_scale(F: Dictionary) -> float:
	return clampf(BODY_SCALE.base + F.half * BODY_SCALE.per_half, BODY_SCALE.min, BODY_SCALE.max)


## 뒤로 뿜는 분사 불꽃: 분사구에 빛 번짐 하나, 짙은 겉불꽃, 색 불꽃, 흰 속불꽃. 달리는 몸에 붙어 따라간다
func jet(r: Racer, color: int, size: float, y: float, side: float = 0.0, tilt: float = 0.0, reach: float = 1.0) -> void:
	if muted:
		return
	var F := r.F
	var h := r.head
	var off: float = side * F.half * 0.45 + rand(-1, 1) * F.half * 0.08
	var yy := Course.ground_h(r.s, r.u) + r.y + y
	var p := behind(r, F.len, off, yy)
	var dir := Vector3(-sin(h) * cos(tilt), sin(tilt), cos(h) * cos(tilt))
	glow_at(p, color, size * 0.55, 0.08)
	var g = last("glow")
	if g:
		g.att = {r = r, off = off, y = y, reach = 0.35 * reach, tilt = tilt, long = reach}
	var base := Geo.lin(color) # three.js 처럼 선형 값에서 어둡게 하고 섞는다
	# 짙은 겉불꽃, 옅은 가운데, 흰 속불꽃 세 겹. 뒤에 넣은 것이 위에 그려진다
	for layer in [[_hex(base * 0.72), 1.25, 0.28], [_hex(base.lerp(Color.WHITE, 0.4)), 0.82, 0.24], [0xffffff, 0.42, 0.17]]:
		burst(p, 1, layer[0], 1, size * layer[1], layer[2], 0.1, dir, "flame")
		var q = last("flame")
		if q:
			q.o = dir
			q.v = Vector3.ZERO
			q.att = {r = r, off = off, y = y, reach = (0.9 * layer[1] + 0.5) * reach, tilt = tilt, long = reach}


static func _hex(linear: Color) -> int:
	var c := linear.linear_to_srgb()
	return (roundi(c.r * 255.0) << 16) | (roundi(c.g * 255.0) << 8) | roundi(c.b * 255.0)


## 바퀴 자국 한 토막: 바닥에 누운 띠
func skid(p: Vector3, head: float, length: float, w: float, color: int, life: float) -> void:
	if muted or parts.size() >= PMAX or (view_s != INF and absf(-p.z - view_s) > VIEW_FAR):
		return
	_last = {kind = "mark", p = p, v = Vector3.ZERO, life = life, max = life, size = w, len = length, yaw = atan2(sin(head), -cos(head)), color = color, rot = 0.0, att = null, o = null}
	parts.append(_last)


# ───────── 움직이고 그리기 ─────────
func update(dt: float, cam_basis: Basis) -> void:
	var i := parts.size() - 1
	while i >= 0:
		var q: Dictionary = parts[i]
		q.life -= dt
		if q.life <= 0.0:
			parts.remove_at(i)
			i -= 1
			continue
		match q.kind:
			"puff":
				q.v *= exp(-3.5 * dt)
				q.v.y += 0.9 * dt
			"flame":
				q.v *= exp(-2.0 * dt)
			"spark":
				if q.len == 0.0:
					q.v.y -= 16.0 * dt
			"chip":
				q.v.y -= 14.0 * dt
		if q.att != null: # 몸에 붙은 불꽃: 분사구에서 뒤로 밀려나며 가늘어진다
			var A: Dictionary = q.att
			var r: Racer = A.r
			var h := r.head
			var k: float = 1.0 - q.life / q.max
			q.p = behind(r, r.F.len + A.reach * k, A.off, Course.ground_h(r.s, r.u) + r.y + A.y)
			if q.o != null:
				q.o = Vector3(-sin(h) * cos(A.tilt), sin(A.tilt), cos(h) * cos(A.tilt))
			q.p.y += sin(A.tilt) * A.reach * k
		else:
			q.p += q.v * dt
		i -= 1
	var n := {}
	for kd in KINDS:
		n[kd] = 0
	for q in parts:
		var k: float = q.life / q.max
		var kd: String = q.kind
		if kd == "puff": # 조각마다 밝은 톤이나 그늘 톤
			kd = "puff1" if int(floor(q.rot * 7.0)) % 5 < 2 else "puff0"
		var mm: MultiMesh = _mm[kd]
		var th := Course.theta(q.p)
		var b: Basis
		var al := 1.0
		match q.kind:
			"chip":
				b = Basis(Vector3.UP, th) * Basis.from_euler(Vector3(q.rot + q.life * 5.0, q.rot, 0), EULER_ORDER_XYZ) * Basis.from_scale(Vector3.ONE * (q.size * minf(1.0, k * 2.0)))
			"puff": # 금방 부풀고, 옅어지는 대신 줄어들며 사라진다
				var shade: bool = kd == "puff1"
				var sc := minf(PUFF_MAX, q.size * (1.0 + 2.2 * pow(1.0 - k, 0.6))) * pow(minf(1.0, k * 2.6), 0.7) * (1.12 if shade else 1.0)
				b = cam_basis * Basis(Vector3(0, 0, 1), q.rot + (1.0 - k) * 0.6) * Basis.from_scale(Vector3.ONE * sc)
				al = 0.96
			"glow":
				b = cam_basis * Basis(Vector3(0, 0, 1), q.rot) * Basis.from_scale(Vector3.ONE * (q.size * 0.62 * pow(minf(1.0, k * 2.2), 0.6)))
				al = 0.8 # 별 모양이 줄어들며 사라진다
			"mark":
				b = Basis(Vector3.UP, th + q.yaw) * Basis.from_scale(Vector3(q.size, 1.0, q.len))
				al = 0.72 * minf(1.0, k * 2.5)
			_:
				var sp: float = q.v.length()
				var d: Vector3 = q.o if q.o != null else q.v / (sp + 1e-6)
				d = d.rotated(Vector3.UP, th)
				var w: float = q.size * ((0.45 + 0.75 * k) if q.kind == "flame" else minf(1.0, k * 2.5))
				var ln: float
				if q.kind == "flame":
					ln = q.size * (1.6 + 3.4 * k) * (q.att.long if q.att != null else 1.0)
				else:
					ln = q.len if q.len > 0.0 else minf(q.size * (1.6 + sp * 0.3), 0.85)
				b = _align_y(d) * Basis.from_scale(Vector3(w, ln, w))
		var idx: int = n[kd]
		var wp := Course.warp(q.p)
		if q.kind == "mark":
			wp.y += 0.03
		elif kd == "puff1": # 그늘 톤은 조금 아래로
			wp.y -= 0.12 * q.size
		mm.set_instance_transform(idx, Transform3D(b, wp))
		var c := Geo.lin(q.color)
		mm.set_instance_color(idx, c)
		mm.set_instance_custom_data(idx, Color(al, 0, 0, 0))
		n[kd] = idx + 1
	for kd2 in KINDS:
		(_mm[kd2] as MultiMesh).visible_instance_count = n[kd2]


## +y 축을 d 방향으로 돌리는 회전
func _align_y(d: Vector3) -> Basis:
	if d.length_squared() < 1e-10:
		return Basis.IDENTITY
	return Basis(Quaternion(Vector3.UP, d.normalized()))
