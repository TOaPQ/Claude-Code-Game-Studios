# PROTOTYPE - NOT FOR PRODUCTION
# 길 위에 떠 있는 표시. 브라우저판 layZone / drawZones / drawBolt 를 옮겼다.
#   공격 범위   내 앞 바닥에 늘 보인다. 상대가 들어오면 주황으로 또렷해지고, 쓰고 나면 회색으로 몸 쪽에서부터 다시 차오른다 (2026-12-27 "어디까지 공격이 닿는지도 모르겠고").
#               모양은 판정(Race.in_zone)과 같다. 상대의 범위는 나를 노릴 때만 빨갛게 보인다
#   조준 표시   범위에 든 상대의 발밑 고리와 네 귀퉁이 표시. 내 몸에 가려도 보인다
#   번개        1등이 아닐 때 다음 관문의 고리 안에 떠 있다. 뒤처질수록 크다
class_name Marks
extends Node3D

const ROWS := 9
const COLS := 5
const FOES := 3
const FOE_NEAR := 16.0
const IDLE := 0xfff3cf
const TARGET := 0xff7a1a
const COOL := 0x8d93a8
const FOE := 0xff2a2a

var _mine: MeshInstance3D
var _foes: Array[MeshInstance3D] = []
var _ring: MeshInstance3D
var _lock: MeshInstance3D
var _bolt: MeshInstance3D
var _tex: ImageTexture
var _lock_on: Racer = null
var _lock_k := 0.0
var _bolt_k := 0.0
var _t := 0.0


func _ready() -> void:
	_tex = _zone_tex()
	_mine = _zone()
	for i in FOES:
		_foes.append(_zone())
	var ring := PackedVector3Array()
	for i in 28:
		var a := Vector3(cos(TAU * i / 28.0), 0, sin(TAU * i / 28.0))
		var b := Vector3(cos(TAU * (i + 1) / 28.0), 0, sin(TAU * (i + 1) / 28.0))
		ring.append_array([a * 0.86, a * 1.06, b * 1.06, a * 0.86, b * 1.06, b * 0.86])
	_ring = _mesh(Geo.mesh(ring), _mat(null, 4))
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE
	var lock_mat := _mat(_lock_tex(), 20)
	lock_mat.no_depth_test = true
	_lock = _mesh(quad, lock_mat)
	var world: World = get_parent().get_node("World")
	_bolt = _mesh(_bolt_mesh(), world.lit({tint = Geo.lin(0xffd21f), use_vcol = false, rough = 0.6, emit = Geo.lin(0xffa800) * 0.55}))
	_bolt.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON


func update(dt: float, race: Race, pl: Racer, cam: Basis, racing: bool) -> void:
	_t += dt
	for m in [_mine, _ring, _lock] + _foes:
		m.visible = false
	var on := racing and not pl.finished
	if on and pl.fly.is_empty() and pl.fall <= 0.0 and pl.ride == null:
		_draw_mine(dt, race, pl, cam)
	if on:
		_draw_foes(race, pl)
	_draw_bolt(dt, race, pl, on)


func _draw_mine(dt: float, race: Race, pl: Racer, cam: Basis) -> void:
	var cool := pl.cd > 0.0
	var tg := race.zone_target(pl)
	_lay(_mine, pl, clampf(1.0 - pl.cd / pl.cd_max, 0.03, 1.0) if cool else 1.0, COOL if cool else (TARGET if tg else IDLE), 0.45 if cool else (1.0 if tg else 0.62))
	if tg != _lock_on:
		_lock_on = tg
		_lock_k = 0.0
	if tg == null:
		return
	var col := Color(Geo.srgb(0xb9bed0 if cool else 0xffa51f), 0.6 if cool else 1.0)
	var q := maxf(tg.F.half * 1.5, tg.F.len) + 0.45 + 0.08 * sin(_t * 14.0)
	_ring.transform = Transform3D(Basis.from_scale(Vector3(q, 1.0, q)), Course.warp(Course.P(tg.s, tg.u, Course.ground_h(tg.s, tg.u) + 0.14)))
	(_ring.material_override as StandardMaterial3D).albedo_color = Color(col, 0.95)
	_ring.visible = true
	_lock_k = minf(1.0, _lock_k + 7.2 * dt) # 크게 나타나 상대에게 조여든다
	var z: float = maxf(tg.F.mk, tg.F.half * 2.0) * 1.2 * (1.7 - 0.7 * _lock_k)
	_lock.transform = Transform3D(cam.scaled_local(Vector3(z, z, 1.0)), Course.warp(tg.world_pos() + Vector3(0, tg.F.mk * 0.5, 0)))
	(_lock.material_override as StandardMaterial3D).albedo_color = col
	_lock.visible = true


## 나를 겨누고 있거나 지금 때리면 닿는 상대의 범위
func _draw_foes(race: Race, pl: Racer) -> void:
	var n := 0
	for o in race.racers:
		if o == pl or n >= FOES or not o.fly.is_empty() or o.finished or o.stun > 0.0 or o.fall > 0.0 or o.ride or absf(o.s - pl.s) >= FOE_NEAR:
			continue
		var aiming := o.wind > 0.0
		if aiming or (o.local and o.cd <= 0.0 and pl.hittable() and race.in_zone(o, pl)):
			_lay(_foes[n], o, 1.0, FOE, 0.95 if aiming else 0.4)
			n += 1


func _draw_bolt(dt: float, race: Race, pl: Racer, on: bool) -> void:
	var gates := race.track.gates
	var has := pl.next_gate < gates.size()
	_bolt_k = lerpf(_bolt_k, race.catch_gain(pl) if on and has and race.state == "run" and pl.fly.is_empty() else 0.0, 1.0 - exp(-5.0 * dt))
	_bolt.visible = has and _bolt_k > 0.08
	if _bolt.visible:
		var s: float = gates[pl.next_gate]
		var q := 0.9 + _bolt_k * 1.25
		_bolt.transform = Course.warp_xform(Course.P(s, 0.0, Course.ground_h(s, 0.0) + 1.7 + q + sin(_t * 3.0) * 0.15), -atan(Course.dcx(s)) + sin(_t * 2.2) * 0.5, 0.0, 0.0, Vector3.ONE * q)


## 범위 모양을 땅에 깐다. k = 몸에서부터 얼마나 뻗었나 (0..1)
func _lay(m: MeshInstance3D, r: Racer, k: float, color: int, alpha: float) -> void:
	var A := Cfg.ATTACK
	var h := r.head if r.use_head else atan(Course.dcx(r.s))
	var c := cos(h)
	var n := sin(h)
	var x0 := Course.cx(r.s) + r.u
	var L: float = r.F.len + A.reach
	var v := PackedVector3Array()
	var uv := PackedVector2Array()
	var ix := PackedInt32Array()
	for i in ROWS:
		var al := lerpf(r.F.len * 0.55, L, i / (ROWS - 1.0) * k)
		var w: float = r.F.half + lerpf(A.w0, A.w1, al / L)
		for j in COLS:
			var sd := lerpf(-w, w, j / (COLS - 1.0))
			var s := r.s + al * c - sd * n
			var x := x0 + al * n + sd * c
			v.append(Course.warp(Vector3(x, Course.ground_h(s, x - Course.cx(s)) + 0.1, -s)))
			uv.append(Vector2(j / (COLS - 1.0), 1.0 - i / (ROWS - 1.0)))
			if i < ROWS - 1 and j < COLS - 1:
				var a := i * COLS + j
				ix.append_array([a, a + COLS, a + 1, a + 1, a + COLS, a + COLS + 1])
	var arr := []
	arr.resize(Mesh.ARRAY_MAX)
	arr[Mesh.ARRAY_VERTEX] = v
	arr[Mesh.ARRAY_TEX_UV] = uv
	arr[Mesh.ARRAY_INDEX] = ix
	var am := m.mesh as ArrayMesh
	am.clear_surfaces()
	am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
	(m.material_override as StandardMaterial3D).albedo_color = Color(Geo.srgb(color), alpha)
	m.visible = true


# ───────── 만들기 ─────────

func _mesh(mesh: Mesh, mat: Material) -> MeshInstance3D:
	var m := MeshInstance3D.new()
	m.mesh = mesh
	m.material_override = mat
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	m.extra_cull_margin = 50.0
	m.visible = false
	add_child(m)
	return m


func _zone() -> MeshInstance3D:
	return _mesh(ArrayMesh.new(), _mat(_tex, 3))


func _mat(tex: Texture2D, priority: int) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.disable_fog = true
	m.albedo_texture = tex
	m.render_priority = priority
	return m


## 위쪽(먼 쪽) 두 귀가 둥근 판: 멀수록 진하고 흰 테두리가 있다
func _zone_tex() -> ImageTexture:
	var img := Image.create(128, 256, true, Image.FORMAT_RGBA8)
	for y in 256:
		for x in 128:
			var ex := minf(x + 0.5, 127.5 - x) - 9.0 # 왼쪽이나 오른쪽 테두리에서 안쪽으로
			var ey := y + 0.5 - 9.0
			var d := minf(ex, ey)
			if ex > 0.0 and ey > 0.0 and ex < 51.0 and ey < 51.0: # 귀퉁이는 두 테두리를 잇는 이차 곡선
				var qx := sqrt(ex / 51.0)
				var qy := sqrt(ey / 51.0)
				d = (qx + qy - 1.0) * 51.0 / Vector2(0.5 / qx, 0.5 / qy).length()
			var g := y / 256.0
			var a := lerpf(0.78, 0.5, g * 2.0) if g < 0.5 else lerpf(0.5, 0.2, g * 2.0 - 1.0)
			a = lerpf(0.0, a, clampf(d + 0.5, 0.0, 1.0))
			img.set_pixel(x, y, Color(1, 1, 1, lerpf(a, 1.0, clampf(8.0 - absf(d), 0.0, 1.0))))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


## 네 귀퉁이 표시: 흰 ㄱ 자에 짙은 테두리
func _lock_tex() -> ImageTexture:
	var img := Image.create(256, 256, true, Image.FORMAT_RGBA8)
	var dark := Geo.srgb(0x1d1430)
	for y in 128:
		for x in 128:
			var p := Vector2(x + 0.5, y + 0.5)
			var d := minf(p.distance_to(Vector2(clampf(p.x, 28.0, 86.0), 28.0)), p.distance_to(Vector2(28.0, clampf(p.y, 28.0, 86.0))))
			var c := Color(dark.lerp(Color.WHITE, clampf(10.5 - d, 0.0, 1.0)), clampf(17.5 - d, 0.0, 1.0))
			for q in [[x, y], [255 - x, y], [x, 255 - y], [255 - x, 255 - y]]:
				img.set_pixel(q[0], q[1], c)
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


## 두꺼운 번개 모양: 테두리를 조금 깎은 판
func _bolt_mesh() -> ArrayMesh:
	var p := PackedVector2Array([Vector2(0.1, 1), Vector2(-0.55, -0.12), Vector2(-0.1, -0.12), Vector2(-0.28, -1), Vector2(0.55, 0.22), Vector2(0.08, 0.22), Vector2(0.42, 1)])
	var n := p.size()
	var fat := PackedVector2Array() # 0.06 만큼 부풀린 테두리
	for i in n:
		var a := (p[i] - p[i - 1]).normalized()
		var b := (p[(i + 1) % n] - p[i]).normalized()
		var na := Vector2(a.y, -a.x)
		var nb := Vector2(b.y, -b.x)
		fat.append(p[i] + (na + nb) * 0.06 / (1.0 + na.dot(nb)))
	var out := PackedVector3Array()
	var tri := Geometry2D.triangulate_polygon(p)
	for z in [0.21, -0.21]:
		for i in range(0, tri.size(), 3):
			var t := [p[tri[i]], p[tri[i + 1]], p[tri[i + 2]]]
			if ((t[1] - t[0]).cross(t[2] - t[0]) > 0.0) != (z > 0.0):
				t.reverse()
			for q in t:
				out.append(Vector3(q.x, q.y, z))
	var rows := [[p, -0.21], [fat, -0.15], [fat, 0.15], [p, 0.21]]
	for k in 3:
		for i in n:
			var j := (i + 1) % n
			var a := Vector3(rows[k][0][i].x, rows[k][0][i].y, rows[k][1])
			var b := Vector3(rows[k][0][j].x, rows[k][0][j].y, rows[k][1])
			var c := Vector3(rows[k + 1][0][j].x, rows[k + 1][0][j].y, rows[k + 1][1])
			var d := Vector3(rows[k + 1][0][i].x, rows[k + 1][0][i].y, rows[k + 1][1])
			out.append_array([a, b, c, a, c, d])
	return Geo.mesh(out)
