# PROTOTYPE - NOT FOR PRODUCTION
# 숲길 맵을 만든다: 지형, 나무와 바위, 풀, 말뚝, 코너 표지판, 하늘, 해.
# 브라우저판 main.js 의 "지형"과 "소나무, 바위, 풀" 부분을 숫자와 색, 난수 순서까지 그대로 옮겨서 나무 하나하나가 같은 자리에 선다.
class_name World
extends Node3D

const COL := {
	grassA = 0x78bd42, grassB = 0x5fa644, grassC = 0x3f8e4c, dirt = 0xcfa472, wear = 0xddbb8a, rut = 0xad7f50, soil = 0x9a8b4c, pebble = 0x8f8a80,
	rock = 0xa4a8c8, rockD = 0x6a6c9c, pineA = 0x14705a, pineB = 0x1d8a5c, pineC = 0x35a35a, trunk = 0x6b4634, trunk2 = 0x9a6a45, leafA = 0x7fd03f, leafB = 0x3ba54e,
	skyTop = 0x2e8fe6, horizon = 0xbfeede, yellow = 0xf2b90f, dark = 0x2a2c30,
}
const DUST := 0xcfa472
const SKID := 0x24170e
const FOG_DENSITY := 0.0034
const SUN_DIR := Vector3(-0.6, 0.6, 0.5)

var sun: DirectionalLight3D
var env: Environment
var _lit: Shader = preload("res://shaders/lit.gdshader")
var _lit_soft: Shader = preload("res://shaders/lit_soft.gdshader")
var _rock_tris: PackedVector3Array


func _ready() -> void:
	Course.prepare_land()
	_build_sky_and_light()
	_build_terrain()
	_build_scenery()
	_build_signs()


## 기본 재질. 안개와 반구 조명 값이 들어 있다.
func lit(opts: Dictionary = {}, soft: bool = false) -> ShaderMaterial:
	var m := ShaderMaterial.new()
	m.shader = _lit_soft if soft else _lit
	var fc := Geo.lin(COL.horizon)
	m.set_shader_parameter("fog_color", Vector3(fc.r, fc.g, fc.b))
	m.set_shader_parameter("fog_density", FOG_DENSITY)
	for k in opts:
		var v = opts[k]
		if v is Color:
			v = Vector3(v.r, v.g, v.b)
		m.set_shader_parameter(k, v)
	return m


func _build_sky_and_light() -> void:
	var sky_mat := ShaderMaterial.new()
	sky_mat.shader = preload("res://shaders/sky.gdshader")
	var t := Geo.lin(COL.skyTop)
	var h := Geo.lin(COL.horizon)
	sky_mat.set_shader_parameter("top", Vector3(t.r, t.g, t.b))
	sky_mat.set_shader_parameter("horizon", Vector3(h.r, h.g, h.b))
	var sky := Sky.new()
	sky.sky_material = sky_mat
	env = Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_DISABLED
	env.reflected_light_source = Environment.REFLECTION_SOURCE_DISABLED
	env.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)

	sun = DirectionalLight3D.new()
	sun.light_color = Geo.srgb(0xffe9b0)
	sun.light_energy = 2.5 / PI
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
	sun.directional_shadow_max_distance = 120.0
	sun.shadow_bias = 0.05
	sun.shadow_normal_bias = 1.0
	sun.shadow_blur = 0.6
	add_child(sun)
	sun.look_at_from_position(SUN_DIR.normalized() * 100.0, Vector3.ZERO, Vector3.UP)


## 구름 열여섯 점. 브라우저판과 같은 자리에 놓이도록 풍경에 쓴 난수를 이어서 쓴다
func _build_clouds(wr: Geo.Rng) -> void:
	var cm := StandardMaterial3D.new()
	cm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	cm.albedo_color = Color(1, 1, 1, 1)
	cm.disable_fog = true
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = Geo.mesh(_rock())
	mm.instance_count = 16
	for i in 16:
		var a := wr.range(0.0, 6.28)
		var r := wr.range(150.0, 620.0)
		var p := Vector3(Course.middle.x + cos(a) * r, wr.range(150.0, 230.0), Course.middle.z + sin(a) * r)
		mm.set_instance_transform(i, Transform3D(Basis.from_scale(Vector3(wr.range(40, 90), wr.range(10, 18), wr.range(25, 50))), p))
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = mm
	mi.material_override = cm
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.custom_aabb = AABB(Vector3(-2000, -100, -2000), Vector3(4000, 600, 4000))
	add_child(mi)


func _rock() -> PackedVector3Array:
	if _rock_tris.is_empty():
		_rock_tris = Geo.icosa(1.0, 0)
		for i in _rock_tris.size():
			var v := _rock_tris[i]
			var k := 0.72 + 0.5 * Course.hash2(roundf(v.x * 50.0) + roundf(v.z * 31.0), roundf(v.y * 50.0))
			_rock_tris[i] = Vector3(v.x * k, v.y * k * 0.8, v.z * k)
	return _rock_tris


func _build_terrain() -> void:
	# 좌우 칸: 길 안은 바퀴 자국과 가운데 닳은 띠가 들어갈 칸, 길가는 톱니처럼 보이지 않게 0.6 m 칸, 멀수록 넓게
	var us: Array[float] = [-262, -210, -160, -125, -103, -87, -74, -63, -54, -46, -39.5, -34, -29.5, -21, -17, -14, -12, -10.8, -10.2, -9.6, -9, -8.4, -7.8, -7.2, -6.5, -4.8, -3.2, -1.85, -1.35, -0.6, 0]
	for i in range(us.size() - 2, -1, -1):
		us.append(-us[i])
	var ds := 4.0
	var rows := int(Course.LAP / ds)
	var wide := us.size()
	# 꼭짓점 격자: 이웃한 길이 더 가까워지는 데서 멈춘다 (side_lim)
	var su := PackedVector2Array()
	for r in rows + 1:
		for u in us:
			var lim := Course.side_lim(r * ds, u)
			su.append(Vector2(r * ds, clampf(u, -lim, lim)))
	var hs := Course.heights(su)
	var at := PackedVector3Array()
	for i in su.size():
		at.append(Course.P(su[i].x, su[i].y, hs[i]))
	var tris := PackedVector3Array()
	var cols := PackedColorArray()
	var nrm := PackedVector3Array()
	var c_rut := Geo.lin(COL.rut)
	var c_wear := Geo.lin(COL.wear)
	var c_dirt := Geo.lin(COL.dirt)
	var c_soil := Geo.lin(COL.soil)
	var c_ga := Geo.lin(COL.grassA)
	var c_gb := Geo.lin(COL.grassB)
	var c_gc := Geo.lin(COL.grassC)
	var add_tri := func(ia: int, ib: int, id: int) -> void:
		var a := at[ia]
		var b := at[ib]
		var d := at[id]
		var nn := (b - a).cross(d - a).normalized()
		var s := (su[ia].x + su[ib].x + su[id].x) / 3.0
		var u := (su[ia].y + su[ib].y + su[id].y) / 3.0
		var au := absf(u)
		var w := Course.half_w(s)
		var ls := Course.lap_s(s)
		var cn := Course.canyon(s)
		var z := Course.zone(s)
		var road := au < w + 1.4 # 길과 길섶은 법선을 위로 고정해서 조각마다 빛이 달라지지 않게 한다
		var c: Color
		if au < w - 0.2:
			var q := floorf(ls / ds)
			if au > w - 0.8:
				c = c_rut # 가장자리 짙은 줄
			elif au < 0.6:
				c = c_wear # 가운데 닳은 밝은 띠
			elif au > 1.35 and au < 1.85 and int(q + (1.0 if u > 0.0 else 0.0)) % 3 != 0:
				c = c_rut # 바퀴 자국: 8 m 긋고 4 m 쉰다
			else:
				c = c_dirt
			c = c.lerp(z.road, z.road_k) * (0.98 + 0.04 * Course.hash2(q, roundf(u * 3.0)))
		elif road:
			c = c_soil.lerp(z.ground * 0.82, z.k * 0.8) * (0.97 + 0.06 * Course.hash2(floorf(ls / ds), 7.0))
		elif (nn.y < 0.8 and (Course.ridge(s) > 0.25 or cn > 0.25)) or (cn > 0.12 and au < w + 9.0):
			c = (z.rock_a as Color).lerp(z.rock_b, Course.n2w(ls * 0.3, u * 0.5, Course.LAP * 0.3) * 0.6)
		else: # 풀밭: 가까이는 밝게, 멀수록 짙게, 넓은 얼룩만 약하게. 구간의 땅 색은 길에서 멀어지며 사라진다
			var p := Course.n2((a.x + b.x + d.x) / 60.0 + 50.0, (a.z + b.z + d.z) / 60.0 + 50.0)
			var far := clampf((au - w) / 32.0, 0.0, 1.0)
			c = c_ga.lerp(c_gc, far).lerp(c_gb, 0.35 * (1.0 - far) * p) * (0.94 + 0.12 * p)
			var f: float = (1.0 - Course.sm((au - w - 12.0 - 22.0 * p) / 34.0)) * z.k
			if f > 0.0:
				c = c.lerp(z.ground, f) * (0.96 + 0.08 * p)
		c.a = 1.0
		var n := Vector3.UP if road else nn
		tris.append_array([a, b, d])
		cols.append_array([c, c, c])
		nrm.append_array([n, n, n])
	for r in rows:
		for i in wide - 1:
			var q := us[i + 1] if us[i] < 0.0 else us[i] # 길에 가까운 쪽
			var side := q if q != 0.0 else 1.0
			if absf(q) >= Course.side_lim(r * ds, side) and absf(q) >= Course.side_lim((r + 1) * ds, side):
				continue
			var a := r * wide + i
			var b := a + 1
			var d := a + wide
			var e := d + 1
			if (i + r) % 2 != 0:
				add_tri.call(a, b, d)
				add_tri.call(b, e, d)
			else:
				add_tri.call(a, b, e)
				add_tri.call(a, e, d)
	var mi := MeshInstance3D.new()
	mi.mesh = Geo.mesh(tris, cols, PackedVector2Array(), nrm)
	mi.material_override = lit({flat_shade = false, rough = 0.95})
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	# 코스 바깥의 들판
	var field := MeshInstance3D.new()
	var disc := PackedVector3Array()
	for i in 40:
		for a in [-1.0, (i + 1) / 40.0 * TAU, i / 40.0 * TAU]:
			disc.append(Vector3.ZERO if a < 0.0 else Vector3(cos(a), 0.0, sin(a)) * 1400.0)
	field.mesh = Geo.mesh(disc)
	field.material_override = lit({flat_shade = false, rough = 0.95, tint = c_gc, use_vcol = false})
	field.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	field.position = Course.middle
	add_child(field)


## 색 입힌 나무 한 그루: [삼각형, 색, 흔들 정도, 씨앗] 묶음. 꼭짓점을 조금씩 흩트리고 면마다 밝기를 달리한다.
func _tree_mesh(parts: Array) -> ArrayMesh:
	var tris := PackedVector3Array()
	var cols := PackedColorArray()
	for part in parts:
		var g: PackedVector3Array = part[0]
		var base := Geo.lin(part[1])
		var jit: float = part[2]
		var sd: float = part[3]
		for i in range(0, g.size(), 3):
			for k in 3:
				var v := g[i + k]
				var h1 := Course.hash2(roundf(v.x * 37.0) + sd, roundf(v.y * 41.0) + roundf(v.z * 43.0))
				var h2 := Course.hash2(roundf(v.z * 29.0) + sd * 3.0, roundf(v.x * 31.0) + roundf(v.y * 23.0))
				tris.append(Vector3(v.x * (1.0 + (h1 - 0.5) * jit), v.y + (h2 - 0.5) * jit * 0.6, v.z * (1.0 + (h2 - 0.5) * jit)))
			var c := base * (0.9 + 0.2 * Course.hash2(i + sd, sd * 7.0))
			c.a = 1.0
			cols.append_array([c, c, c])
	return Geo.mesh(tris, cols)


func _T(x: float, y: float, z: float, rot: Vector3 = Vector3.ZERO, scl: Vector3 = Vector3.ONE) -> Transform3D:
	return Transform3D(Basis.from_euler(rot, EULER_ORDER_XYZ) * Basis.from_scale(scl), Vector3(x, y, z))


func _pine() -> ArrayMesh:
	var parts := [[Geo.xf(Geo.cylinder(0.32, 0.48, 5.2, 6), _T(0, 2.6, 0)), COL.trunk, 0.12, 1.0]]
	var tiers := [[3.3, 2.6, 4.6], [2.8, 2.5, 6.3], [2.2, 2.4, 7.9], [1.5, 2.6, 9.6]]
	for k in tiers.size():
		var t: Array = tiers[k]
		parts.append([Geo.xf(Geo.cone(t[0], t[1], 7), _T(0, t[2], 0, Vector3(0, k * 0.5, 0))), COL.pineB if k % 2 else COL.pineA, 0.22, 11.0 + k])
	return _tree_mesh(parts)


func _round_tree() -> ArrayMesh:
	return _tree_mesh([
		[Geo.xf(Geo.cylinder(0.3, 0.46, 5.4, 6), _T(0, 2.7, 0)), COL.trunk2, 0.12, 3.0],
		[Geo.xf(Geo.cylinder(0.13, 0.18, 1.9, 5), _T(0.9, 3.9, 0, Vector3(0, 0, -0.95))), COL.trunk2, 0.1, 4.0],
		[Geo.xf(Geo.icosa(2.7, 1), _T(0, 6.9, 0, Vector3.ZERO, Vector3(1, 0.82, 1))), COL.leafA, 0.3, 21.0],
		[Geo.xf(Geo.icosa(1.7, 0), _T(1.9, 5.2, 0.5)), COL.leafB, 0.3, 22.0],
		[Geo.xf(Geo.icosa(1.5, 0), _T(-1.7, 5.7, -0.9)), COL.leafB, 0.3, 23.0]])


func _bush() -> ArrayMesh:
	return _tree_mesh([
		[Geo.xf(Geo.icosa(1.0, 0), _T(0, 0.55, 0, Vector3.ZERO, Vector3(1, 0.75, 1))), COL.leafA, 0.3, 31.0],
		[Geo.xf(Geo.icosa(0.65, 0), _T(0.8, 0.4, 0.3)), COL.leafB, 0.3, 32.0]])


## 풍경을 뿌린다. place 는 [s, u, 땅에서 띄우는 높이, 회전(x, y, z), 크기] 를 돌려주거나, 자리가 마땅치 않으면 null.
func _scatter(mesh: Mesh, material: Material, count: int, place: Callable, shadow: bool = true) -> void:
	var want := roundi(count * 0.45 * Course.LAP / 1000.0)
	var got: Array = []
	var su := PackedVector2Array()
	for i in want * 3:
		var r = place.call()
		if r == null:
			continue
		got.append(r)
		su.append(Vector2(r[0], r[1]))
		if got.size() >= want:
			break
	var hs := Course.heights(su)
	var xs: Array[Transform3D] = []
	for i in got.size():
		var r: Array = got[i]
		xs.append(Course.place(Course.P(r[0], r[1], hs[i] + r[2]), r[3].y, r[3].x, r[3].z, r[4]))
	_multi(mesh, material, xs, shadow)


func _multi(mesh: Mesh, material: Material, xs: Array[Transform3D], shadow: bool) -> MultiMeshInstance3D:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = xs.size()
	for i in xs.size():
		mm.set_instance_transform(i, xs[i])
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = mm
	mi.material_override = material
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	return mi


func _build_scenery() -> void:
	var wr := Geo.Rng.new(99)
	var side := func() -> float: return -1.0 if wr.next() < 0.5 else 1.0
	var tree_mat := lit({rough = 0.95})
	var big := Vector2(Course.LANDMARK.s, Course.LANDMARK.u)
	var big_at := Course.P(big.x, big.y, 0.0)
	var place_tree := func():
		var s := wr.range(0.0, Course.LAP)
		var d := 3.5 + pow(wr.next(), 1.4) * 95.0
		var u: float = side.call() * (Course.half_w(s) + d)
		if (Course.ridge(s) > 0.15 and d < 9.0) or (Course.canyon(s) > 0.2 and d < 9.0) or absf(u) > Course.side_lim(s, u) - 1.5:
			return null
		var z := Course.zone(s)
		if wr.next() > (maxf(0.55, z.tree) if d > 42.0 else z.tree):
			return null
		if d < 12.0 and Course.bendy(s, 10.0) and u * Course.kappa(s) > 0.0: # 좁은 굽이 안쪽은 비워서 굽이 너머가 보이게 한다
			return null
		if Course.P(s, u, 0.0).distance_to(big_at) < 17.0:
			return null
		if d < 14.0 and wr.next() < 0.2:
			return null
		var k := wr.range(0.8, 1.5)
		var sc := Vector3(k, k * wr.range(0.9, 1.2), k)
		return [s, u, -0.2, Vector3(wr.range(-0.04, 0.04), wr.range(0.0, 6.28), wr.range(-0.04, 0.04)), sc]
	_scatter(_pine(), tree_mat, 1150, place_tree)
	_scatter(_round_tree(), tree_mat, 950, place_tree)
	_scatter(_bush(), tree_mat, 700, func():
		var s := wr.range(0.0, Course.LAP)
		var d := 2.5 + pow(wr.next(), 1.5) * 60.0
		var u: float = side.call() * (Course.half_w(s) + d)
		if (Course.ridge(s) > 0.15 and d < 9.0) or (Course.canyon(s) > 0.2 and d < 6.0) or absf(u) > Course.side_lim(s, u) - 1.0 or wr.next() > Course.zone(s).bush:
			return null
		var k := wr.range(0.7, 1.7)
		var sc := Vector3(k, k * wr.range(0.8, 1.2), k)
		return [s, u, -0.05, Vector3(0, wr.range(0.0, 6.28), 0), sc])
	var rock_mesh := Geo.mesh(_rock())
	_scatter(rock_mesh, lit({tint = Geo.lin(COL.rock), use_vcol = false}), 900, func():
		var s := wr.range(0.0, Course.LAP)
		var r := Course.ridge(s)
		var d := wr.range(4.0, 16.0) if r > 0.3 else 1.5 + pow(wr.next(), 2.0) * 50.0
		var u: float = side.call() * (Course.half_w(s) + d)
		var z := Course.zone(s)
		if absf(u) > Course.side_lim(s, u) - 1.0 or wr.next() > z.rock or wr.next() < z.red or (Course.canyon(s) > 0.15 and d < 12.0):
			return null
		var k := wr.range(0.8, 2.6) if r > 0.3 else wr.range(0.3, 1.5)
		var sc := Vector3(k * wr.range(0.8, 1.4), k * wr.range(0.6, 1.1), k)
		return [s, u, 0.1, Vector3(wr.range(0, 6), wr.range(0, 6), wr.range(0, 6)), sc])
	_scatter(rock_mesh, lit({tint = Geo.lin(0xc2734c), use_vcol = false}), 900, func(): # 붉은 바위
		var s := wr.range(0.0, Course.LAP)
		var d := 1.5 + pow(wr.next(), 2.0) * 50.0
		var u: float = side.call() * (Course.half_w(s) + d)
		var z := Course.zone(s)
		if absf(u) > Course.side_lim(s, u) - 1.0 or wr.next() > z.rock or wr.next() > z.red or (Course.canyon(s) > 0.15 and d < 12.0):
			return null
		var k := wr.range(0.4, 2.0)
		var sc := Vector3(k * wr.range(0.8, 1.4), k * wr.range(0.6, 1.3), k)
		return [s, u, 0.1, Vector3(wr.range(0, 6), wr.range(0, 6), wr.range(0, 6)), sc])
	# 어디서나 보이는 큰 나무 하나
	big_at.y = Course.heights(PackedVector2Array([big]))[0] - 1.0
	_multi(_round_tree(), tree_mat, [Course.place(big_at, 2.0, 0.0, 0.0, Vector3.ONE * Course.LANDMARK.size)] as Array[Transform3D], true)

	# 풀 포기: 삼각형 잎 다섯 장 (양면)
	var gp := PackedVector3Array()
	for j in 5:
		var a := j * 1.26 + 0.3
		var r := 0.26 if j else 0.0
		var x := cos(a) * r
		var z := sin(a) * r
		var tx := -sin(a) * 0.1
		var tz := cos(a) * 0.1
		var h := 0.5 + 0.3 * Course.hash2(j, 5)
		var lx := x * 1.9
		var lz := z * 1.9
		gp.append_array([Vector3(x - tx, 0, z - tz), Vector3(x + tx, 0, z + tz), Vector3(lx + tx * 0.6, h, lz + tz * 0.6), Vector3(x - tx, 0, z - tz), Vector3(lx + tx * 0.6, h, lz + tz * 0.6), Vector3(lx - tx * 0.6, h, lz - tz * 0.6)])
	var grass_mesh := Geo.mesh(gp)
	var grass_at := func(s: float, u: float, k0: float, k1: float, y0: float, y1: float):
		var k := wr.range(k0, k1)
		var sc := Vector3(k, k * wr.range(y0, y1), k)
		return [s, u, 0.0, Vector3(0, wr.range(0.0, 6.28), 0), sc]
	_scatter(grass_mesh, lit({tint = Geo.lin(0x6cc440), emit = Geo.lin(0x2c6a1e), rough = 1.0, use_vcol = false}, true), 11000, func():
		var s := wr.range(0.0, Course.LAP)
		var d := 1.6 + pow(wr.next(), 1.6) * 45.0
		var u: float = side.call() * (Course.half_w(s) + d)
		if (Course.ridge(s) > 0.2 and d < 7.0) or absf(u) > Course.side_lim(s, u) - 0.5 or wr.next() > Course.zone(s).grass:
			return null
		return grass_at.call(s, u, 0.8, 1.9, 0.8, 1.5), false)
	# 길섶 풀과 꽃: 길 가장자리에 몰아서 (8 m 빽빽, 5 m 비움). 꽃은 흰색과 보라만 (빨강, 파랑, 노랑은 레이서와 아이템 색). 꽃밭 구간에서는 넓게 핀다
	var clump := func(s2: float) -> bool: return Course.n2w(s2 * 0.11, 3.0, Course.LAP * 0.11, 4.0) > 0.42
	_scatter(grass_mesh, lit({tint = Geo.lin(0x86c24a), emit = Geo.lin(0x2c6a1e), rough = 1.0, use_vcol = false}, true), 5200, func():
		var s := wr.range(0.0, Course.LAP)
		if not clump.call(s) or Course.ridge(s) > 0.2 or wr.next() > Course.zone(s).grass:
			return null
		var u: float = side.call() * (Course.half_w(s) + wr.range(0.9, 2.1))
		return grass_at.call(s, u, 0.5, 1.1, 0.7, 1.1), false)
	for fc in [0xf4f0e0, 0x8a5fd0]:
		var fm := Geo.mesh(Geo.xf(Geo.octa(0.09), _T(0, 0.26, 0)))
		_scatter(fm, lit({tint = Geo.lin(fc), emit = Geo.lin(fc) * 0.25, rough = 1.0, use_vcol = false}), 1300, func():
			var s := wr.range(0.0, Course.LAP)
			var z := Course.zone(s)
			if (not clump.call(s + 3.0) and z.flower <= 0.5) or Course.ridge(s) > 0.2 or wr.next() > z.grass:
				return null
			var u: float = side.call() * (Course.half_w(s) + wr.range(1.0, 14.0 if z.flower > 0.5 else 2.6))
			var k := wr.range(0.8, 1.5)
			return [s, u, 0.0, Vector3(0, wr.range(0.0, 6.28), 0), Vector3(k, k, k)], false)
	# 길가 자갈
	_scatter(rock_mesh, lit({tint = Geo.lin(COL.pebble), use_vcol = false}), 1400, func():
		var s := wr.range(0.0, Course.LAP)
		var u: float = side.call() * (Course.half_w(s) - wr.range(-1.2, 0.9))
		var k := wr.range(0.08, 0.22)
		return [s, u, 0.03, Vector3(wr.range(0, 6), wr.range(0, 6), 0), Vector3(k, k * 0.6, k)], false)
	_build_clouds(wr)

	# 속도감: 길 양쪽 가장자리에 말뚝을 5 m마다, 바닥에는 가로로 누운 짙은 흙 띠
	var posts: Array[Transform3D] = []
	var i := 0
	var s := 4.0
	while s < Course.LAP:
		if not (Course.ridge(s) > 0.15 or Course.canyon(s) > 0.2):
			var bend := Course.corner_at(s, 8.0)
			for sd in [-1.0, 1.0]:
				if not bend.is_empty() and bend.R < Course.DRIFT_R and sd == -bend.sg:
					continue # 굽이 바깥쪽에는 통나무 벽이 선다
				var u: float = sd * (Course.half_w(s) + 0.7)
				posts.append(Course.place(Course.P(s, u, Course.ground_h(s, u) - 0.1), -Course.road_a(s) + Course.hash2(i, 3) * 0.3, 0.0, (Course.hash2(i, 7) - 0.5) * 0.16))
				i += 1
		s += 5.0
	_multi(Geo.mesh(Geo.xf(Geo.box(0.22, 1.15, 0.22), _T(0, 0.5, 0))), lit({tint = Geo.lin(0x7a4a2a), use_vcol = false}), posts, true)
	_multi(Geo.mesh(Geo.xf(Geo.box(0.26, 0.22, 0.26), _T(0, 1.12, 0))), lit({tint = Geo.lin(0xf4ecd8), use_vcol = false}), posts, true)

	var bands: Array[Transform3D] = []
	for j in int(Course.LAP / 4.0):
		var bs := j * 4.0 + Course.hash2(j, 11) * 2.0
		var w := Course.half_w(bs)
		var wd := w * (0.9 + Course.hash2(j, 13) * 0.9)
		var u := (Course.hash2(j, 17) - 0.5) * (2.0 * w - wd) * 0.9
		bands.append(Course.place(Course.P(bs, u, Course.ground_h(bs, u) + 0.05), -Course.road_a(bs) + (Course.hash2(j, 23) - 0.5) * 0.25, 0.0, 0.0, Vector3(wd, 1.0, 0.5 + Course.hash2(j, 19) * 0.9)))
	var band_mat := StandardMaterial3D.new()
	band_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	band_mat.albedo_color = Color(Geo.srgb(COL.rut), 0.16)
	band_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	band_mat.disable_fog = true
	band_mat.render_priority = -1
	var quad := PackedVector3Array([Vector3(-0.5, 0, 0.5), Vector3(0.5, 0, 0.5), Vector3(0.5, 0, -0.5), Vector3(-0.5, 0, 0.5), Vector3(0.5, 0, -0.5), Vector3(-0.5, 0, -0.5)])
	_multi(Geo.mesh(quad), band_mat, bands, false)


## 굽잇길 빨간 화살표 판을 세울지 (브라우저판의 noCurveSigns 와 반대 값). 사용자가 표지판은 괜찮다고 해서 켜 둔다
const CURVE_SIGNS := true


## 큰 굽이 바깥쪽의 통나무 벽 (빨강과 크림색을 번갈아 칠했다): 여기에 박는다는 것이 멀리서도 보인다
func _build_corner_walls() -> void:
	const STEP := 2.3
	var logs: Array = [[] as Array[Transform3D], [] as Array[Transform3D]] # 빨강, 크림
	var posts: Array[Transform3D] = []
	for c in Course.corners:
		if c.R > Course.DRIFT_R:
			continue
		var i := 0
		var s: float = c.a - 5.0
		while s < c.b + 9.0:
			var sd: float = -c.sg
			var u := sd * (Course.half_w(s) + 0.28)
			var k := Course.per_m(s, u)
			var m := s + STEP / 2.0 / k
			if Course.canyon(m) <= 0.6:
				var y := Course.ground_h(m, u * 0.97)
				var along := Course.P(m - 0.5, Course.half_w(m - 0.5) * sd, 0.0) - Course.P(m + 0.5, Course.half_w(m + 0.5) * sd, 0.0)
				var yaw := atan2(along.x, along.z)
				for j in 2:
					logs[(i + j) % 2].append(Course.place(Course.P(m, u, y + 0.34 + j * 0.54), yaw, 0.0, 0.0, Vector3(0.9, 0.9, 1.0) if j else Vector3.ONE))
				posts.append(Course.place(Course.P(m, u + sd * 0.34, y), -Course.road_a(m)))
			s += STEP / k
			i += 1
	var log_mesh := Geo.mesh(Geo.xf(Geo.cylinder(0.3, 0.3, STEP * 1.03, 8), _T(0, 0, 0, Vector3(PI / 2.0, 0, 0))))
	for j in 2:
		_multi(log_mesh, lit({tint = Geo.lin(0xfff0d6 if j else 0xe0402c), use_vcol = false}), logs[j], true)
	_multi(Geo.mesh(Geo.xf(Geo.cylinder(0.13, 0.15, 1.5, 6), _T(0, 0.6, 0))), lit({tint = Geo.lin(COL.trunk), use_vcol = false}), posts, true)


## 드리프트해야 도는 굽이(80도 이상)의 바깥쪽, 벽 뒤에 빨간 화살표 판을 다섯 장씩
func _build_signs() -> void:
	_build_corner_walls()
	if not CURVE_SIGNS:
		return
	var texs := [_chevron(1), _chevron(-1)]
	var w := 1.8
	var h := 0.675
	var bt := PackedVector3Array([Vector3(-w, -h, 0), Vector3(w, -h, 0), Vector3(w, h, 0), Vector3(-w, -h, 0), Vector3(w, h, 0), Vector3(-w, h, 0),
		Vector3(w, -h, 0), Vector3(-w, -h, 0), Vector3(-w, h, 0), Vector3(w, -h, 0), Vector3(-w, h, 0), Vector3(w, h, 0)])
	var buv := PackedVector2Array([Vector2(0, 1), Vector2(1, 1), Vector2(1, 0), Vector2(0, 1), Vector2(1, 0), Vector2(0, 0),
		Vector2(1, 1), Vector2(0, 1), Vector2(0, 0), Vector2(1, 1), Vector2(0, 0), Vector2(1, 0)])
	var board := Geo.mesh(bt, PackedColorArray(), buv)
	var post := Geo.mesh(Geo.box(0.14, 1.6, 0.14))
	var pm := lit({tint = Geo.lin(0x3a2f2a), use_vcol = false})
	var mats := [lit({use_tex = true, tex = texs[0], use_vcol = false, rough = 1.0}), lit({use_tex = true, tex = texs[1], use_vcol = false, rough = 1.0})]
	for c in Course.corners:
		if c.deg < 80.0 or c.R > Course.DRIFT_R:
			continue
		for k in 5:
			var ss := lerpf(c.a + 2.0, c.b + 1.0, k / 4.0)
			var u: float = -c.sg * (Course.half_w(ss) + 1.9)
			var facing := lerpf(c.a, c.b, (k + 0.5) / 5.0 - 0.25) # 조금 앞에서 달려오는 사람을 본다
			var g := Node3D.new()
			g.transform = Course.place(Course.P(ss, u, Course.ground_h(ss, u)), -Course.road_a(facing) + c.sg * 0.2)
			var b := MeshInstance3D.new()
			b.mesh = board
			b.material_override = mats[0 if c.sg > 0.0 else 1]
			b.position.y = 2.35
			g.add_child(b)
			for x in [-1.3, 1.3]:
				var pp := MeshInstance3D.new()
				pp.mesh = post
				pp.material_override = pm
				pp.position = Vector3(x, 0.95, -0.05)
				g.add_child(pp)
			add_child(g)


func _chevron(dir: int) -> ImageTexture:
	var img := Image.create(256, 96, true, Image.FORMAT_RGBA8)
	var red := Geo.srgb(0xd8352a)
	var cream := Geo.srgb(0xfff6e0)
	for y in 96:
		for x in 256:
			var c := red
			for i in 3:
				var cxp := 44.0 + i * 78.0
				var p := Vector2(x + 0.5, y + 0.5)
				var a := Vector2(cxp - dir * 20.0, 14.0)
				var b := Vector2(cxp + dir * 20.0, 48.0)
				var d := Vector2(cxp - dir * 20.0, 82.0)
				if minf(_seg_dist(p, a, b), _seg_dist(p, b, d)) < 8.0:
					c = cream
			img.set_pixel(x, y, c)
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


func _seg_dist(p: Vector2, a: Vector2, b: Vector2) -> float:
	var ab := b - a
	var t := clampf((p - a).dot(ab) / ab.length_squared(), 0.0, 1.0)
	return p.distance_to(a + ab * t)
