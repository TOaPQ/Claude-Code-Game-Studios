# PROTOTYPE - NOT FOR PRODUCTION
# 코스 위에 놓이는 것들: 변신 관문, 발판(가속, 점프대, 진흙), 통나무와 바위, 지름길, 갈림길, 소 떼, 결승선.
# 브라우저판 buildCourse() 와 stepHerds() 를 난수 순서까지 그대로 옮겨서, 같은 씨앗이면 두 판의 코스가 똑같다.
# 온라인에서는 방장이 정한 씨앗 하나로 모두가 같은 코스를 만든다. 소 떼도 씨앗과 경주 시계만으로 움직여서 따로 주고받지 않는다.
class_name Track
extends Node3D

const COL := World.COL
const BREAKABLE_VIEW := Course.LAP / 2.0 # 반 바퀴보다 먼 바퀴의 물체는 그리지 않는다 (바퀴마다 같은 자리에 겹친다)
const COW_VIEW := 170.0

var gates: Array[float] = []
var pads: Array[Dictionary] = [] # {type, s, u, hw, len}
var obst: Array[Dictionary] = [] # {type, sc, s, u, hw, alive, node}
var herds: Array[Dictionary] = []
var fork := {a = -1e9, b = -1e9, fast = 1.0}
var clock := 0.0 # 소 떼 시계 (세기 시작부터 잰 시간)

var world: World
var visual := true
var _pad_from: PackedInt32Array
var _obst_from: PackedInt32Array
var _lap_nodes: Array = [] # [s, node]: 바퀴마다 따로 보이고 숨는 것
var _mats := {}
var _meshes := {}
var _view_t := 0.0


func _init(w: World, with_visual: bool = true) -> void:
	world = w
	visual = with_visual


func in_fork(s: float, pad: float = 0.0) -> bool:
	var m := Course.lap_s(s)
	return m > fork.a - pad and m < fork.b + pad


## 이 자리(에서 8 m 뒤)부터의 첫 발판, 첫 장애물 번호
func pad_from(s: float) -> int:
	return _pad_from[clampi(int((s + 40.0) / 10.0), 0, _pad_from.size() - 1)]


func obst_from(s: float) -> int:
	return _obst_from[clampi(int((s + 40.0) / 10.0), 0, _obst_from.size() - 1)]


func clear() -> void:
	for c in get_children():
		remove_child(c)
		c.queue_free()
	gates.clear(); pads.clear(); obst.clear(); herds.clear(); _lap_nodes.clear()
	clock = 0.0
	_view_t = 0.0


## plain = 물체도 관문도 없는 빈 코스 (브라우저판 timetrial 과 기록을 맞춰 보는 용도)
func build(seed_value: int, plain: bool = false) -> void:
	clear()
	if plain:
		fork = {a = -1e9, b = -1e9, fast = 1.0}
		_pad_from = _index(pads)
		_obst_from = _index(obst)
		return
	var rng := Geo.Rng.new(seed_value)
	var sp: Array = Cfg.FORK.spots[int(rng.next() * Cfg.FORK.spots.size())]
	rng.next() # 예전에 빠른 쪽을 뽑던 자리 (뒤의 난수 순서를 지킨다)
	fork = {a = sp[0], b = sp[1], fast = Cfg.FORK.fast}
	for l in Course.LAPS:
		for m in Cfg.GATE_AT:
			if l * Course.LAP + m < Course.LENGTH:
				gates.append(l * Course.LAP + m)
	var lap_seed := int(rng.next() * 1e9)
	for lap in Course.LAPS: # 바퀴마다 같은 씨앗으로 깔아서 매 바퀴 같은 배치가 된다
		_build_lap(lap * Course.LAP, Geo.Rng.new(lap_seed))
	for arr in [obst, pads]: # 같은 자리에 둘이 있으면 놓은 순서대로 (정렬이 순서를 바꾸지 않게)
		for i in arr.size():
			arr[i].id = i
		arr.sort_custom(func(a, b): return a.s < b.s or (a.s == b.s and a.id < b.id))
		for i in arr.size():
			arr[i].id = i
	for i in herds.size():
		herds[i].id = i
		herds[i].rng = Geo.Rng.new(seed_value * 31 + i * 7919 + 5)
	_pad_from = _index(pads)
	_obst_from = _index(obst)
	if visual:
		_build_view()
	advance(0.0)


func _index(arr: Array[Dictionary]) -> PackedInt32Array:
	var out := PackedInt32Array()
	var j := 0
	for k in int((Course.LENGTH + 100.0) / 10.0):
		while j < arr.size() and arr[j].s < k * 10.0 - 48.0:
			j += 1
		out.append(j)
	return out


func _near_gate(s: float, d: float) -> bool:
	for g in gates:
		if absf(g - s) < d:
			return true
	return false


func _near_pad(s: float, d: float) -> bool:
	for p in pads:
		if absf(p.s - s) < d:
			return true
	return false


func _near_herd(s: float, d: float) -> bool:
	for h in herds:
		if not h.along and absf(h.s - s) < d:
			return true
	return false


func _build_lap(B: float, r: Geo.Rng) -> void:
	var end := B + Course.LAP
	# 발판: 가속 발판(노랑), 점프대(날아오름), 진흙탕(느려짐)
	var kind := int(r.next() * 3.0)
	var s := B + 70.0
	while s < end - 25.0:
		if not (_near_gate(s, 16.0) or in_fork(s, 12.0) or Course.bendy(s, 9.0) or Course.blocked(s)):
			var W := Course.half_w(s)
			var type: String = ["boost", "ramp", "mud"][kind % 3]
			kind += 1
			var p := {type = type, s = s, u = 0.0, hw = 1.8, len = 2.6}
			if type == "mud":
				p.hw = r.range(2.6, 3.6)
				p.len = r.range(3.0, 4.5)
				p.blobs = []
				for i in 4:
					var b := [r.range(0.4, 0.9), r.range(0.4, 0.9)]
					b.append(r.range(-1.0, 1.0) * p.hw * 0.6)
					b.append(r.range(-1.0, 1.0) * p.len * 0.6)
					p.blobs.append(b)
			elif type == "ramp":
				p.hw = 2.6
				p.len = 2.4
			p.u = r.range(-1.0, 1.0) * (W - p.hw - 0.8)
			pads.append(p)
		s += r.range(50.0, 75.0)
	# 소 떼: 길을 가로질러 건넜다가 쉬고 다시 돌아온다
	var H := Cfg.HERD
	var s0 := B + r.range(230.0, 300.0)
	while s0 < end - 80.0:
		s = s0
		var ok := false
		for k in 30:
			ok = not in_fork(s, 20.0) and not Course.bendy(s, 14.0) and Course.ridge(s) < 0.03 and Course.canyon(s) < 0.03 and Course.ridge(s + 8.0) < 0.03 and Course.canyon(s - 8.0) < 0.03 and not _near_gate(s, 22.0) and not _near_pad(s, 12.0)
			if ok:
				break
			s += 12.0
		if ok and s <= end - 60.0:
			var h := {s = s, along = false, dir = -1.0 if r.next() < 0.5 else 1.0, x = 0.0, rest = r.range(0.0, 3.0), cows = [], warned = false, max_lag = 0.0}
			for i in int(H.cows):
				var brown := r.next() < 0.25
				var scl := r.range(0.92, 1.08)
				var c := {brown = brown, scl = scl, ds = r.range(-4.5, 4.5), lag = i * 1.9 + r.range(0.0, 1.2), ph = r.range(0.0, 6.0), lane = 0.0, u = 0.0, s = 0.0, fly = 0.0, vu = 0.0, vy = 0.0, y = 0.0}
				h.max_lag = maxf(h.max_lag, c.lag)
				h.cows.append(c)
			h.x = r.next() * (Course.half_w(s) * 2.0 + H.margin * 2.0)
			herds.append(h)
			s0 = maxf(s0, s)
		s0 += r.range(H.every[0], H.every[1])
	for cn in Course.CANYONS: # 협곡에서는 소 떼가 길을 따라 마주 달려온다
		s = B + (cn[0] + cn[1]) / 2.0
		var W := Course.half_w(s)
		var h := {s = s, along = true, dir = 1.0, x = r.range(0.0, 60.0), rest = 0.0, cows = [], warned = false, max_lag = 0.0}
		for i in 6:
			var brown := r.next() < 0.25
			var lane := ((i * 2 + 1) % 6 - 2.5) / 2.5 * (W - 2.2) + r.range(-0.8, 0.8)
			var c := {brown = brown, scl = 1.0, ds = 0.0, lane = lane, lag = i * 6.0 + r.range(0.0, 3.0), ph = r.range(0.0, 6.0), u = 0.0, s = 0.0, fly = 0.0, vu = 0.0, vy = 0.0, y = 0.0}
			h.max_lag = maxf(h.max_lag, c.lag)
			h.cows.append(c)
		herds.append(h)
	# 갈림길: 가운데 울타리로 길이 둘로 나뉜다. 빠른 쪽은 가속 발판이 이어지지만 바위 사이를 빠져나가야 한다
	var fork_w := Course.half_w((fork.a + fork.b) / 2.0)
	var mid: float = (fork_w + Cfg.FORK.wall) / 2.0
	var k2 := 0
	s = B + fork.a + 14.0
	while s < B + fork.b - 8.0:
		var u: float = fork.fast * mid + (1.0 if k2 % 2 else -1.0) * minf(2.4, fork_w * 0.25)
		pads.append({type = "boost", s = s, u = u, hw = 1.8, len = 2.6})
		obst.append({type = "rock", sc = false, s = s + 9.5, u = u, hw = 1.3, alive = true, rot = r.range(0.0, 6.0)})
		s += 19.0
		k2 += 1
	# 지름길: 종류를 섞어서 길가에 놓는다
	var S := Cfg.SHORTCUT
	var types := _shuffle6(["wall", "beam", "fence", "wall", "beam", "fence"], r)
	var n := 0
	s = B + r.range(120.0, 190.0)
	while n < ceili(S.count / 2.0) and s < end - 90.0:
		if Course.blocked(s) or Course.bendy(s, 16.0) or in_fork(s, 16.0) or Course.ridge(s) > 0.03 or Course.ridge(s + 20.0) > 0.03 or _near_gate(s, 20.0) or _near_pad(s, 14.0) or _near_herd(s, 16.0):
			s += 14.0
			continue
		var u: float = (-1.0 if r.next() < 0.5 else 1.0) * (Course.half_w(s) - S.hw - 0.9)
		obst.append({type = types[n % 6], sc = true, s = s, u = u, hw = S.hw, alive = true, rot = 0.0})
		n += 1
		s += r.range(230.0, 330.0)
	# 장애물: 통나무(가로로 누움)와 바위. 어떤 모습이든 같은 장애물을 다르게 푼다
	s = B + 40.0
	while s < end - 25.0:
		var bad := Course.bendy(s, 14.0) or s - B < 60.0 or in_fork(s, 6.0) or Course.blocked(s) or _near_gate(s, 16.0) or _near_pad(s, 10.0) or _near_herd(s, 11.0)
		if not bad:
			for o in obst:
				if o.sc and absf(o.s - s) < 13.0:
					bad = true
					break
		if not bad:
			var W := Course.half_w(s)
			if r.next() < 0.55:
				var hw := r.range(2.2, minf(4.2, W * 0.46))
				obst.append({type = "log", sc = false, s = s, u = r.range(-1.0, 1.0) * (W - hw - 0.6), hw = hw, alive = true, rot = 0.0})
			else:
				var u := r.range(-1.0, 1.0) * (W - 2.0)
				obst.append({type = "rock", sc = false, s = s, u = u, hw = 1.35, alive = true, rot = r.range(0.0, 6.0)})
				if r.next() < 0.4 and W > 6.5:
					var u2 := u - r.range(5.0, 7.0) if u > 0.0 else u + r.range(5.0, 7.0)
					obst.append({type = "rock", sc = false, s = s, u = u2, hw = 1.2, alive = true, rot = r.range(0.0, 6.0)})
		s += r.range(24.0, 36.0)


## 브라우저의 sort(() => rand() - 0.5) 가 여섯 개를 섞는 순서 그대로: 이진 삽입 정렬 (난수를 쓰는 횟수까지 같아야 뒤의 배치가 같다)
static func _shuffle6(a: Array, r: Geo.Rng) -> Array:
	for start in range(1, a.size()):
		var left := 0
		var right := start
		var pivot = a[start]
		while left < right:
			var mid := left + ((right - left) >> 1)
			if r.next() < 0.5:
				right = mid
			else:
				left = mid + 1
		a.remove_at(start)
		a.insert(left, pivot)
	return a


# ───────── 소 떼 ─────────

func _span(h: Dictionary) -> float:
	return (150.0 + h.max_lag) / 1.3 if h.along else Course.half_w(h.s) * 2.0 + Cfg.HERD.margin * 2.0 + h.max_lag


## 소 떼 시계를 dt 만큼 나아간다. 화면 갱신 간격이 달라도 같은 시각이면 같은 자리에 있도록 남는 시간을 정확히 나눠 쓴다
func advance(dt: float) -> void:
	clock += dt
	for h in herds:
		var left := dt
		var span := _span(h)
		while left > 1e-9:
			if h.rest > 0.0:
				var use := minf(h.rest, left)
				h.rest -= use
				left -= use
				if h.rest <= 1e-9:
					h.rest = 0.0
					h.x = 0.0
					h.warned = false
					for c in h.cows:
						c.lag = h.max_lag - c.lag
						c.fly = 0.0
						c.y = 0.0
			else:
				var use := minf((span - h.x) / Cfg.HERD.speed, left)
				h.x += Cfg.HERD.speed * use
				left -= use
				if h.x >= span - 1e-6:
					h.rest = h.rng.range(Cfg.HERD.rest[0], Cfg.HERD.rest[1])
					h.dir = -h.dir
		var moving: bool = h.rest <= 0.0
		var sg := 1.0 if moving else -1.0
		var x: float = h.x if moving else span
		var W := Course.half_w(h.s)
		for c in h.cows:
			c.s = h.s - h.dir * (-75.0 + x * 1.3 - c.lag) * sg if h.along else h.s + c.ds
			if c.fly > 0.0:
				c.fly -= dt
				c.u += c.vu * dt
				c.vy -= Cfg.GRAVITY * dt
				c.y = maxf(0.0, c.y + c.vy * dt)
				if c.fly <= 0.0:
					c.fly = -1.0
			elif c.fly == 0.0:
				c.u = c.lane if h.along else h.dir * (-W - Cfg.HERD.margin + x - c.lag) * sg


## 소를 날려 보낸다
func fling_cow(hi: int, ci: int, vu: float) -> void:
	var c: Dictionary = herds[hi].cows[ci]
	c.fly = 1.1
	c.vu = vu
	c.vy = 9.0
	c.y = 0.1


# ───────── 그림 ─────────

static func _paint(parts: Array) -> ArrayMesh:
	var tris := PackedVector3Array()
	var cols := PackedColorArray()
	for q in parts:
		var c := Geo.lin(q[1])
		tris.append_array(q[0])
		for i in (q[0] as PackedVector3Array).size():
			cols.append(c)
	return Geo.mesh(tris, cols)


static func _bx(w: float, h: float, d: float, x: float, y: float, z: float, rot: Vector3 = Vector3.ZERO) -> PackedVector3Array:
	return Geo.xf(Geo.box(w, h, d), Transform3D(Basis.from_euler(rot, EULER_ORDER_XYZ), Vector3(x, y, z)))


static func _cyl(rt: float, rb: float, h: float, seg: int, x: float, y: float, z: float, rot: Vector3 = Vector3.ZERO, scl: Vector3 = Vector3.ONE) -> PackedVector3Array:
	return Geo.xf(Geo.cylinder(rt, rb, h, seg), Transform3D(Basis.from_euler(rot, EULER_ORDER_XYZ) * Basis.from_scale(scl), Vector3(x, y, z)))


func _put(mesh: Mesh, s: float, u: float, parent: Node = self, shadow: bool = true, h: float = INF) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = _mats.paint
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.transform = Course.place(Course.P(s, u, Course.ground_h(s, u) if h == INF else h), -Course.road_a(s))
	parent.add_child(mi)
	return mi


## 갈림길 표지판: 빠른 길은 바위를 넘는 토끼, 느리고 안전한 길은 거북이 (트랙터의 속도 손잡이에 쓰는 그림)
func _fork_sign(fast: bool, s: float, u: float) -> void:
	var w := 4.4
	var h := 3.58
	var post := _put(_paint([[_bx(0.2, 3.4, 0.2, -1.35, 1.4, -0.12), COL.dark], [_bx(0.2, 3.4, 0.2, 1.35, 1.4, -0.12), COL.dark], [_bx(w, h, 0.16, 0, 1.5 + h / 2.0, -0.1), COL.dark]]), s, u)
	var face := MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2(w, h)
	face.mesh = quad
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_texture = preload("res://assets/ui/sign_fast.png") if fast else preload("res://assets/ui/sign_slow.png")
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	face.material_override = mat
	face.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	face.position.y = 1.5 + h / 2.0
	post.add_child(face)


## 바닥 화살표 (가속 발판과 지름길): 앞으로 뾰족한 막대 두 개씩
static func _chevrons(z0: float, step: float, half: float, w: float, y: float, col: int) -> Array:
	var out := []
	for i in 3:
		for sx in [-1.0, 1.0]:
			out.append([_bx(w, 0.03, 0.42, sx * half, y, z0 - i * step, Vector3(0, -sx * 0.6, 0)), col])
	return out


func _build_view() -> void:
	if _mats.is_empty():
		_mats.paint = world.lit({rough = 0.85})
		_load_cow()
	var boost := _paint([[_bx(3.6, 0.08, 5.2, 0, 0.05, 0), COL.yellow]] + _chevrons(1.5, 1.5, 0.6, 1.5, 0.1, 0xe5342b))
	for p in pads: # 발판은 바퀴마다 같아서 한 바퀴치만 놓는다
		if p.s >= Course.LAP:
			break
		match p.type:
			"boost":
				_put(boost, p.s, p.u, self, false)
			"mud":
				var parts := [[_cyl(1.0, 1.05, 0.08, 9, 0, 0.05, 0, Vector3.ZERO, Vector3(p.hw, 1, p.len)), 0x4a2c1a]]
				for b in p.blobs:
					parts.append([_cyl(1.0, 1.0, 0.1, 7, b[2], 0.06, b[3], Vector3.ZERO, Vector3(b[0], 1, b[1])), 0x5c3a24])
				_put(_paint(parts), p.s, p.u, self, false)
			"ramp":
				_put(_ramp_mesh(p.hw, p.len), p.s, p.u)
	# 갈림길 울타리와 표지판
	var fence := _paint([[_bx(0.6, 2.4, 0.6, 0, 1.2, 0), COL.trunk], [_bx(0.3, 0.5, 2.7, 0, 2.0, 0), COL.yellow], [_bx(0.3, 0.5, 2.7, 0, 1.25, 0), 0xe5342b], [_bx(0.3, 0.5, 2.7, 0, 0.5, 0), COL.yellow]])
	var s: float = fork.a
	while s <= fork.b:
		_put(fence, s, 0.0)
		s += 2.6
	for at in Cfg.FORK.signs:
		for sd in [-1.0, 1.0]:
			_fork_sign(sd == fork.fast, fork.a + at, sd * (Course.half_w(fork.a + at) + 2.1))
	# 소 떼 주의 표지판
	var sign_mesh := _paint([[_bx(0.14, 2.6, 0.14, 0, 1.3, 0), COL.dark], [_bx(1.3, 1.3, 0.08, 0, 2.9, 0, Vector3(0, 0, PI / 4.0)), COL.yellow], [_bx(0.7, 0.36, 0.06, 0, 2.95, 0.06), COL.dark], [_bx(0.24, 0.24, 0.06, -0.4, 3.08, 0.06), COL.dark], [_bx(0.1, 0.3, 0.06, -0.22, 2.68, 0.06), COL.dark], [_bx(0.1, 0.3, 0.06, 0.24, 2.68, 0.06), COL.dark]])
	for h in herds:
		if not h.along and h.s < Course.LAP:
			for sx in [-1.0, 1.0]:
				_put(sign_mesh, h.s - 30.0, sx * (Course.half_w(h.s - 30.0) + 1.2))
	for g in gates:
		var gate := _put(_gate_mesh(Course.half_w(g)), g, 0.0, self, true, Course.hy(g))
		_lap_nodes.append([g, gate])
	_put(_finish_mesh(Course.half_w(Course.LENGTH)), Course.LENGTH, 0.0, self, true, Course.hy(Course.LENGTH)) # 출발선이자 결승선: 바퀴마다 같은 자리라 늘 보인다
	for o in obst:
		o.node = _put(_obst_mesh(o), o.s, o.u)
	for h in herds:
		for c in h.cows:
			c.node = _make_cow(c.brown)
			c.node.scale = Vector3.ONE * c.scl
			c.node.visible = false
			add_child(c.node)


func _ramp_mesh(hw: float, ln: float) -> ArrayMesh:
	var H: float = Cfg.RAMP.height
	var v := [Vector3(-hw, 0, ln), Vector3(hw, 0, ln), Vector3(-hw, H, -ln), Vector3(hw, H, -ln), Vector3(-hw, 0, -ln), Vector3(hw, 0, -ln)]
	var t := PackedVector3Array()
	for i in [0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4, 0, 2, 4, 1, 5, 3]:
		t.append(v[i])
	var parts := [[t, 0xc98a4b], [_bx(hw * 2.0, 0.14, 0.25, 0, H + 0.02, -ln + 0.1), COL.yellow]]
	for sx in [-1.0, 1.0]:
		parts.append([_bx(0.25, 0.12, ln * 2.1, sx * (hw - 0.12), H / 2.0 + 0.06, 0, Vector3(atan2(H, ln * 2.0), 0, 0)), COL.yellow])
	return _paint(parts)


## 변신 관문: 길 위에 선 커다란 둥근 고리. 금색과 주황빨강 조각을 번갈아 잇고, 땅에 닿는 두 곳에 남색 받침, 바닥에 금색 줄 (사용자가 세 시안 중 고른 것, 2026-12-25).
## 체크무늬는 결승점만 쓴다 ("관문이랑 결승점 구분이 안가")
const GATE_LOOK := {gold = 0xffc93c, red = 0xff5a36, navy = 0x22223a, center = 2.5, tube = 0.75, parts = 20}

func _gate_mesh(W: float) -> ArrayMesh:
	var L := GATE_LOOK
	var R := W + 1.6
	var parts := [[_bx(W * 2.0 - 0.8, 0.05, 1.5, 0, 0.06, 0), L.gold]]
	var arc: float = TAU / L.parts
	for k: int in L.parts:
		if L.center + R * sin((k + 0.5) * arc) >= -0.6: # 땅속 조각은 만들지 않는다
			parts.append([_ring_piece(R, L.tube, k * arc, arc, L.center), L.gold if k % 2 else L.red])
	var gx := sqrt(R * R - L.center * L.center)
	for x in [-gx, gx]:
		parts.append([_bx(2.0, 1.0, 2.0, x, 0.5, 0), L.navy])
	return _paint(parts)


## 고리의 한 조각: 각 a0 부터 arc 만큼, 굵기 방향 6각, 길이 방향 2칸
func _ring_piece(R: float, tube: float, a0: float, arc: float, cy: float) -> PackedVector3Array:
	var at := func(i: int, j: int) -> Vector3:
		var a := a0 + arc * i / 2.0
		var b := TAU * j / 6.0
		return Vector3((R + tube * cos(b)) * cos(a), cy + (R + tube * cos(b)) * sin(a), tube * sin(b))
	var out := PackedVector3Array()
	for j in range(1, 7):
		for i in range(1, 3):
			var p := [at.call(i - 1, j), at.call(i - 1, j - 1), at.call(i, j - 1), at.call(i, j)]
			out.append_array([p[0], p[1], p[3], p[1], p[2], p[3]])
	return out


func _finish_mesh(W: float) -> ArrayMesh:
	var parts := []
	for x in [-W - 0.6, W + 0.6]:
		parts.append([_bx(0.5, 8.0, 0.5, x, 4.0, 0), COL.dark])
	var cw := (W * 2.0 + 1.2) / 12.0
	for i in 12:
		for j in 2:
			parts.append([_bx(cw, 0.8, 0.2, -W - 0.6 + (i + 0.5) * cw, 6.6 + j * 0.8, 0), 0xffffff if (i + j) % 2 else 0x1c1c1c])
			parts.append([_bx(W * 2.0 / 12.0, 0.05, 1.1, -W + (i + 0.5) * W * 2.0 / 12.0, 0.07, (j - 0.5) * 1.1), 0xffffff if (i + j) % 2 else 0x1c1c1c]) # 바닥 체크무늬
	return _paint(parts)


func _obst_mesh(o: Dictionary) -> ArrayMesh:
	var hw: float = o.hw
	match o.type:
		"log":
			var rz := Vector3(0, 0, PI / 2.0)
			return _paint([[_cyl(0.45, 0.5, hw * 2.0, 7, 0, 0.45, 0, rz), COL.trunk], [_cyl(0.4, 0.4, 0.04, 7, hw + 0.01, 0.45, 0, rz), 0xe0b070], [_cyl(0.4, 0.4, 0.04, 7, -hw - 0.01, 0.45, 0, rz), 0xe0b070]])
		"rock":
			return _paint([[Geo.xf(world._rock(), Transform3D(Basis(Vector3.UP, o.rot) * Basis.from_scale(Vector3(hw * 1.15, hw * 1.2, hw * 1.1)), Vector3(0, hw * 0.45, 0))), COL.rock]])
	if not _meshes.has(o.type):
		var parts := []
		match o.type:
			"wall": # 부수는 길
				for i in 6:
					parts.append([_bx(hw * 2.0 / 6.0 - 0.06, 2.6, 0.22, -hw + (i + 0.5) * hw * 2.0 / 6.0, 1.3, 0), 0xc98a4b if i % 2 else 0xb0763c])
				for sg in [-1.0, 1.0]:
					parts.append([_bx(hw * 2.3, 0.3, 0.1, 0, 1.3, 0.14, Vector3(0, 0, sg * 0.47)), 0xe5342b])
			"beam": # 작은 몸만
				for sx in [-1.0, 1.0]:
					parts.append([_bx(0.6, 1.5, 0.6, sx * (hw - 0.3), 0.75, 0), COL.trunk])
				parts.append([_cyl(0.5, 0.55, hw * 2.0 + 0.6, 7, 0, 2.0, 0, Vector3(0, 0, PI / 2.0)), COL.trunk])
				for i in 5:
					parts.append([_bx(0.5, 0.12, 0.12, -hw + 0.6 + i * (hw * 2.0 - 1.2) / 4.0, 1.46, 0.5), COL.yellow if i % 2 else COL.dark])
			"fence": # 뛰어넘는 길
				for sx in [-1.0, 0.0, 1.0]:
					parts.append([_bx(0.28, 0.95, 0.28, sx * (hw - 0.15), 0.47, 0), COL.dark])
				for i in 6:
					parts.append([_bx(hw * 2.0 / 6.0, 0.3, 0.16, -hw + (i + 0.5) * hw * 2.0 / 6.0, 0.7, 0), 0xffffff if i % 2 else 0xe5342b])
		parts.append_array(_chevrons(-4.7, 2.2, 0.62, 1.6, 0.07, COL.yellow)) # 지나가면 가속된다는 표시
		_meshes[o.type] = _paint(parts)
	return _meshes[o.type]


func _load_cow() -> void:
	var raw: Array = (load("res://assets/models/cow.json") as JSON).data
	_meshes.cow = []
	for variant in raw:
		var set_ := []
		for part in variant:
			var tris := PackedVector3Array()
			var cols := PackedColorArray()
			for i in range(0, part.v.size(), 3):
				tris.append(Vector3(part.v[i], part.v[i + 1], part.v[i + 2]))
			for i in range(0, part.c.size(), 3):
				var c := Color(part.c[i], part.c[i + 1], part.c[i + 2])
				cols.append_array([c, c, c])
			set_.append([Geo.mesh(tris, cols), Vector3(part.p[0], part.p[1], part.p[2])])
		_meshes.cow.append(set_)


## 소 한 마리: 몸통 하나와 다리 넷 (윗마디, 아랫마디)
func _make_cow(brown: bool) -> Node3D:
	var g := Node3D.new()
	var set_: Array = _meshes.cow[1 if brown else 0]
	var mk := func(k: int, parent: Node3D) -> MeshInstance3D:
		var mi := MeshInstance3D.new()
		mi.mesh = set_[k][0]
		mi.position = set_[k][1]
		mi.material_override = _mats.paint
		parent.add_child(mi)
		return mi
	mk.call(0, g)
	for i in 4:
		mk.call(2 + i * 2, mk.call(1 + i * 2, g))
	return g


## 보이는 것 갱신. me = 카메라가 따라가는 선수
func update_view(dt: float, me: Racer, t: float, fx: Fx) -> void:
	var view_s := me.s
	var view_at := me.world_pos()
	_view_t -= dt
	if _view_t <= 0.0:
		_view_t = 0.2
		for q in _lap_nodes:
			q[1].visible = absf(q[0] - view_s) <= BREAKABLE_VIEW
		for o in obst:
			o.node.visible = o.alive and absf(o.s - view_s) <= BREAKABLE_VIEW
	for h in herds:
		var moving: bool = h.rest <= 0.0
		var close: bool = absf(h.s - view_s) <= BREAKABLE_VIEW and Course.P(h.s, 0.0, view_at.y).distance_to(view_at) < COW_VIEW + (90.0 if h.along else 0.0)
		for c in h.cows:
			var n: Node3D = c.node
			n.visible = close and c.fly >= 0.0
			if not n.visible:
				continue
			var p := Course.P(c.s, c.u, Course.ground_h(c.s, c.u) + c.y)
			if c.fly > 0.0:
				n.transform = Course.place(p, -Course.road_a(c.s) - h.dir * PI / 2.0, 0.0, (1.1 - c.fly) * 9.0, Vector3.ONE * c.scl)
				continue
			var yaw := -Course.road_a(c.s)
			yaw += (PI if h.dir > 0.0 else 0.0) if h.along else -h.dir * PI / 2.0
			n.transform = Course.place(p, yaw, 0.0, 0.0, Vector3.ONE * c.scl)
			var w: float = t * 11.0 + c.ph
			n.get_child(0).position.y = absf(sin(w)) * 0.06 if moving else 0.0
			for i in 4:
				var a := w + (0.0 if i == 0 or i == 3 else PI)
				var hip: Node3D = n.get_child(1 + i)
				hip.rotation.x = sin(a) * 0.6 if moving else 0.0
				(hip.get_child(0) as Node3D).rotation.x = (-1.0 if i < 2 else 1.0) * (0.06 + maxf(0.0, cos(a)) * 0.9) if moving else 0.0
			if moving and absf(c.u) < Course.half_w(c.s) and fx.rand() < dt * 5.0:
				fx.burst(Course.P(c.s, c.u - h.dir, Course.ground_h(c.s, c.u) + 0.1), 1, fx.dust_color, 2, 0.2, 0.45, 0.7)


## 장애물이 부서진다
func break_obst(o: Dictionary, fx: Fx, hard: bool = true) -> void:
	if not o.alive:
		return
	o.alive = false
	if o.has("node"):
		o.node.visible = false
	var p := Course.P(o.s, o.u, Course.ground_h(o.s, o.u) + 0.6)
	for k in [-1.0, 0.0, 1.0]:
		fx.burst(p + Vector3(k * o.hw * 0.6, 0, 0), 8, COL.trunk if o.type == "log" else COL.rock, 12.0 if hard else 8.0, 0.45, 0.9)
	fx.burst(p, 10, fx.dust_color, 6, 0.3, 0.6)
