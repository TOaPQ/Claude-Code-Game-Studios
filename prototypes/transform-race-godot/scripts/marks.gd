# PROTOTYPE - NOT FOR PRODUCTION
# 길 위에 떠 있는 표시. 브라우저판 drawZones / drawStrikes / drawBolt 를 옮겼다.
#   네모 표시   지금 누르면 맞는 상대 하나에게만 뜬다 (2026-12-27 "타겟 표시 뜨면은 그 상태에서 공격하면은 그냥 자동으로 때리게"). 내 몸에 가려도 보인다.
#               빨간 네모는 나를 노리는 상대가 있을 때 내 몸에 깜빡인다. 바닥에는 아무것도 그리지 않는다
#   때린 줄기   때린 선수에게서 맞은 선수에게로 잠깐 뻗는다
#   번개        1등이 아닐 때 다음 관문의 고리 안에 떠 있다. 뒤처질수록 크다
class_name Marks
extends Node3D

const TARGET := 0xffa51f
const FOE := 0xff2a2a
const STRIKE_T := 0.2

var _lock: MeshInstance3D # 내가 때릴 상대
var _warn: MeshInstance3D # 나를 노리는 상대가 있다
var _bolt: MeshInstance3D
var _strikes: Array[Dictionary] = [] # {t, by, to: 맞은 자리, m: [노란 줄기, 흰 줄기]}
var _lock_on: Racer = null
var _lock_k := 0.0
var _bolt_k := 0.0
var _t := 0.0


func _ready() -> void:
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE
	var tex := _lock_tex()
	var frames: Array[MeshInstance3D] = []
	for color in [TARGET, FOE]:
		var mat := _mat(tex, 20)
		mat.no_depth_test = true
		mat.albedo_color = Geo.srgb(color)
		frames.append(_mesh(quad, mat))
	_lock = frames[0]
	_warn = frames[1]
	var world: World = get_parent().get_node("World")
	_bolt = _mesh(_bolt_mesh(), world.lit({tint = Geo.lin(0xffd21f), use_vcol = false, rough = 0.6, emit = Geo.lin(0xffa800) * 0.55}))
	_bolt.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON


func update(dt: float, race: Race, pl: Racer, cam: Transform3D, racing: bool) -> void:
	_t += dt
	_lock.visible = false
	_warn.visible = false
	var on := racing and not pl.finished
	var was := race.shown
	race.shown = null
	if on and race.state == "run" and pl.fly.is_empty() and pl.fall <= 0.0 and pl.ride == null:
		_draw_locks(dt, race, pl, cam, was)
	_draw_strikes(race)
	_draw_bolt(dt, race, pl, on)


func _draw_locks(dt: float, race: Race, pl: Racer, cam: Transform3D, was: Racer) -> void:
	var tg: Racer = null
	if pl.wind > 0.0 and pl.atk_to != null:
		tg = pl.atk_to
	elif pl.cd <= 0.0 and pl.stun <= 0.0:
		tg = race.zone_target(pl, was)
	race.shown = tg
	if tg != _lock_on:
		_lock_on = tg
		_lock_k = 0.0
	if tg:
		_lock_k = minf(1.0, _lock_k + 8.4 * dt) # 크게 나타나 상대에게 조여든다
		_frame(_lock, tg, 1.7 - 0.7 * _lock_k + 0.04 * sin(_t * 12.0), cam)
	if not pl.hittable():
		return
	for o in race.racers:
		if o != pl and o.wind > 0.0 and (o.atk_to == pl if o.local else race.in_zone(o, pl)):
			_frame(_warn, pl, 1.05 + 0.1 * sin(_t * 30.0), cam)
			_warn.visible = int(_t * 12.0) % 3 > 0
			return


## 선수의 몸에 네모를 씌운다. 멀리 있는 작은 상대도 알아보게 화면에서 너무 작아지지 않는다
func _frame(m: MeshInstance3D, o: Racer, k: float, cam: Transform3D) -> void:
	var p := Course.warp(o.world_pos())
	var z: float = maxf(maxf(o.F.mk * 1.2, o.F.half * 2.6), p.distance_to(cam.origin) * 0.13) * k
	m.transform = Transform3D(cam.basis.scaled_local(Vector3(z, z, 1.0)), p + Vector3(0, o.F.mk * 0.5, 0))
	m.visible = true


## 때린 줄기를 하나 띄운다 (Race.on_strike)
func strike(by: Racer, o: Racer) -> void:
	var q: Dictionary = {}
	for x in _strikes:
		if x.by == null:
			q = x
		elif x.by == by and x.o == o:
			return
	if q.is_empty():
		q = {m = []}
		for c in [Color(Geo.srgb(0xffc21f), 0.85), Color(1, 1, 1, 0.95)]:
			var cone := CylinderMesh.new()
			cone.top_radius = 1.0
			cone.bottom_radius = 0.18
			cone.height = 1.0
			cone.radial_segments = 6
			cone.rings = 0
			cone.cap_top = false
			cone.cap_bottom = false
			var mat := _mat(null, 8)
			mat.albedo_color = c
			q.m.append(_mesh(cone, mat))
		_strikes.append(q)
	q.merge({t = _t, by = by, o = o, to = o.world_pos() + Vector3(0, o.F.mk * 0.5, 0)}, true)


## 때린 쪽에서 맞은 쪽으로 굵어지며 뻗고, 뒤쪽 끝이 곧바로 따라붙어 사라진다
func _draw_strikes(race: Race) -> void:
	for q in _strikes:
		if q.by == null:
			continue
		var k: float = (_t - q.t) / STRIKE_T
		if k >= 1.0 or q.by not in race.racers:
			q.by = null
			q.o = null
			for m in q.m:
				m.visible = false
			continue
		var a := Course.warp(q.by.world_pos() + Vector3(0, q.by.F.mk * 0.55, 0))
		var d := Course.warp(q.to) - a
		var L := maxf(d.length(), 0.01)
		var from := 0.12 + 0.8 * k * k
		var turn := Basis(Quaternion(Vector3.UP, d / L)) if absf(d.y / L) < 0.999 else Basis.IDENTITY
		for i in 2:
			var w := (0.16 if i else 0.3) * (1.0 - 0.7 * k)
			q.m[i].transform = Transform3D(turn.scaled_local(Vector3(w, L * (1.0 - from), w)), a + d * (from + 1.0) * 0.5)
			q.m[i].visible = true


func _draw_bolt(dt: float, race: Race, pl: Racer, on: bool) -> void:
	var gates := race.track.gates
	var has := pl.next_gate < gates.size()
	_bolt_k = lerpf(_bolt_k, race.catch_gain(pl) if on and has and race.state == "run" and pl.fly.is_empty() else 0.0, 1.0 - exp(-5.0 * dt))
	_bolt.visible = has and _bolt_k > 0.08
	if _bolt.visible:
		var s: float = gates[pl.next_gate]
		var q := 0.9 + _bolt_k * 1.25
		_bolt.transform = Course.warp_xform(Course.P(s, 0.0, Course.ground_h(s, 0.0) + 1.7 + q + sin(_t * 3.0) * 0.15), -atan(Course.dcx(s)) + sin(_t * 2.2) * 0.5, 0.0, 0.0, Vector3.ONE * q)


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


func _mat(tex: Texture2D, priority: int) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.disable_fog = true
	m.albedo_texture = tex
	m.render_priority = priority
	return m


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
