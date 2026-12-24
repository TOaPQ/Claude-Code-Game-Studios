# PROTOTYPE - NOT FOR PRODUCTION
# 뼈대 모델 한 마리와 그 걸음. 브라우저판의 makeRig / gaitStep / rigLegs / animRigC / SKAIR 를 그대로 옮겼다.
# - 걸음: 발이 땅에 붙은 동안 몸이 나아간 거리가 발이 몸 밑에서 뒤로 간 거리와 같도록 박자를 속도에 맞춰서, 발이 미끄러지지 않는다.
# - 다리: 발 자리를 먼저 정하고 두 마디(티라노는 세 마디) 다리를 그 자리에 닿게 꺾는다. 뼈는 돌리기만 하고 늘리지 않는다.
# - 발: 땅에 붙은 동안 발바닥이 수평이다. 다리가 안 닿을 만큼 멀면 발끝이나 뒤꿈치로 짚어 발을 세운다.
# 뼈 번호는 브라우저판과 같다 (GLB 의 뼈 이름이 "b번호_이름").
class_name Rig
extends Node3D

## 걸음 박자의 한계: 초당 GAIT_FMAX 걸음을 넘으면 박자는 거기서 멈추고 발이 땅에 붙은 비율을 줄인다. 몸통 끄덕임은 위아래 가속이 GAIT_ACC (m/s2) 를 넘지 않게 줄인다.
const GAIT_FMAX := 8.0
const GAIT_ACC := 50.0
## 뼈 번호는 2026-12-24 에 승인된 실사 기반 모델 것이다. 꺾이는 쪽이 2 나 -2 면 그 부호로 고정하고, 1 이나 -1 이면 모델의 선 자세에서 읽되 다리가 거의 곧을 때만 표의 값을 쓴다.
## chains: 다리마다 [뿌리 뼈, 가운데 관절 뼈, 발 뼈(없으면 -1), 꺾이는 쪽, (있으면) 발끝 앞뒤 자리를 잴 뼈, (있으면) 발가락 뼈 = 세 마디로 푼다]
## gait: duty = 발이 땅에 붙은 비율, half = 발이 몸 밑에서 앞뒤로 가는 거리의 반(m), off = 다리별 박자, tz = 앞뒤 발이 딛는 가운데 자리, meta = 발등뼈 각도(기본, 앞뒤에 따라, 들 때), heel = 뒤꿈치로 짚을 때 발이 서는 각의 한계
## hz 가 있으면 박자가 고정이고 빨라질수록 보폭만 는다
const RIGC := {
	rhino = {key = "rhinoR", chains = [[9, 10, 11, 2], [13, 14, 15, 2], [17, 18, 19, -2], [21, 22, 23, -2]], gait = {duty = 0.36, half = 0.4, drop = 0.08, lift = [0.09, 0.1], curl = [0.35, 0.25], off = [0.5, 0.62, 0.0, 0.12], tz = [-0.2, 1.6]}, bob = 0.05, bob_n = 1.0, pitch = 0.035, head = [4], nod = 0.05, hit = -0.35},
	capybara = {key = "capybaraR", chains = [[6, 7, 8, 1], [10, 11, 12, 1], [17, 18, 19, -1], [14, 15, 16, -1]], gait = {duty = 0.34, half = 0.2, drop = 0.04, lift = [0.055, 0.06], curl = [0.35, 0.3], off = [0.62, 0.52, 0.0, 0.1]}, bob = 0.035, bob_n = 1.0, pitch = 0.07, head = [4], nod = 0.05, hit = -0.3},
	human = {key = "humanR", chains = [[3, 4, 5, 1], [12, 13, 15, 1]], gait = {duty = 0.22, half = 0.5, drop = 0.05, lift = [0.34, 0.34], curl = [0.5, 0.5], off = [0.0, 0.5]}, bob = 0.05, bob_n = 2.0, spine = [21], lean = 0.2, arms = [[31, 32, 1.0, 0.5], [55, 56, -1.0, 0.0]], arm_down = 0.72, arm_swing = 0.85, arm_fwd = -0.1, elbow = 1.5, elbow_k = [0.8, 0.2], head = [26], nod = 0.04, hit = 0.2},
	trex = {key = "trexR", chains = [[3, 4, 5, 1, 3, 6], [12, 13, 15, 1, 12, 16]], gait = {duty = 0.56, half = 1.5, drop = 0.15, lift = [0.7, 0.7], curl = [0.5, 0.5], off = [0.0, 0.5], meta = [0.6, 0.35, 0.9]}, bob = 0.14, bob_n = 2.0, sway = 0.05, spine = [21], lean = 0.05, arms = [[31, 32, -1.0, 0.5], [55, 56, 1.0, 0.0]], arm_down = 0.0, arm_swing = 0.25, elbow = -0.2, head = [26], nod = 0.06, hit = -0.5},
	kangaroo = {key = "kangarooR", chains = [[3, 4, 5, 1], [12, 13, 15, 1]], gait = {duty = 0.3, half = 0.5, drop = 0.1, lift = [0.4, 0.4], curl = [0.7, 0.7], heel = 0.12, off = [0.0, 0.03]}, hop = 0.55, hz = 1.93, spine = [21], lean = 0.3, arms = [[31, 32, -1.0, 0.0], [55, 56, 1.0, 0.0]], arm_down = 0.0, arm_swing = 0.0, elbow = 0.0, head = [26], nod = 0.05, hit = 0.3, tail_b = [78, 79, 80, 81], tail_up = [0.4, 0.4, 0.06]},
	goose = {key = "gooseR", chains = [[2, 3, 4, 1], [6, 7, 8, 1]], gait = {duty = 0.4, half = 0.14, drop = 0.01, lift = [0.13, 0.13], curl = [0.8, 0.8], off = [0.0, 0.5]}, bob = 0.02, bob_n = 2.0, sway = 0.16, neck = [10, 11], head = [12], nod = 0.12, hit = -0.9},
}

var form: String
var C: Dictionary
var gait: Dictionary
var skel: Skeleton3D
var mesh_inst: MeshInstance3D
var _bone: PackedInt32Array # 브라우저판 뼈 번호 -> Godot 뼈 번호
var _o: Array[Vector3] = [] # 뼈의 쉬는 자리 (모델 좌표)
var _rest_local: Array[Vector3] = []
var _e: Array[Vector3] = [] # 이번 프레임의 뼈 회전 (x, y, z)
var _q := {} # 회전을 사원수로 직접 준 뼈 (팔, 거위 날개)
var _legs: Array = []
var _is_root: PackedByteArray # 다리 뿌리 뼈인가: 좌우 벌림(z)을 먼저, 앞뒤 흔들기(x)를 나중에 돌린다
var _root_y := 0.0
var _hip_w := 0.0 # 몸 가운데에서 다리 뿌리까지의 옆 거리 (가장 넓은 다리)
var _cyc := 0.0 # 지금까지의 걸음 수 (소수점 아래 = 걸음 안의 박자)
var _hz := 0.0 # 지금 초당 걸음 수


static func create(form_key: String, world: World, accent: int) -> Rig:
	var rig := Rig.new()
	rig._setup(form_key, world, accent)
	return rig


func _setup(form_key: String, world: World, accent: int) -> void:
	form = form_key
	C = RIGC[form_key]
	gait = (C.gait as Dictionary).duplicate()
	var scene: PackedScene = load("res://assets/models/%s.glb" % C.key)
	var inst := scene.instantiate()
	add_child(inst)
	skel = _find(inst, "Skeleton3D")
	mesh_inst = _find(inst, "MeshInstance3D")
	var n := skel.get_bone_count()
	_bone.resize(n)
	_o.resize(n)
	_rest_local.resize(n)
	_e.resize(n)
	_is_root.resize(n)
	for b in n:
		var nm := skel.get_bone_name(b)
		var idx := int(nm.substr(1, nm.find("_") - 1))
		_bone[idx] = b
		_o[idx] = skel.get_bone_global_rest(b).origin
		_rest_local[idx] = skel.get_bone_rest(b).origin
	_root_y = _o[0].y
	# 재질: 원본 그림을 그대로 입히고 조금 스스로 빛나게 (브라우저판 emissiveIntensity 0.28)
	var tex: Texture2D = null
	var src := mesh_inst.mesh.surface_get_material(0)
	if src is BaseMaterial3D:
		tex = (src as BaseMaterial3D).albedo_texture
	var opts := {rough = 0.95, accent = Geo.lin(accent)}
	if tex:
		opts.use_tex = true
		opts.tex = tex
		opts.emit_tex = 0.28
	mesh_inst.material_override = world.lit(opts)
	mesh_inst.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	mesh_inst.extra_cull_margin = 4.0
	# 다리 사슬
	for ch in C.chains:
		var R := _o[ch[0]]
		var Mi := _o[ch[1]]
		var toed: bool = ch.size() > 5 # 발목과 발가락 사이(발등뼈)까지 따로 푸는 다리
		var Eg := Vector3(0, 0, _o[ch[4] if ch.size() > 4 else (ch[2] if ch[2] >= 0 else ch[1])].z) # 발 뼈 바로 밑의 땅
		var padded: bool = ch[2] >= 0 and not toed
		var E := _o[ch[2]] if padded else Eg # 발 뼈가 있으면 땅이 아니라 발목까지 푼다
		var da := _ang(R, Mi) - _ang(R, Eg)
		var bend: float = signf(ch[3]) if absi(ch[3]) == 2 or absf(da) <= 0.03 else signf(da)
		var leg := {root = ch[0], mid = ch[1], foot = ch[2], toe = -1, bend = bend, R = R, E = E, L1 = _len(R, Mi), L2 = _len(Mi, E), r1 = _ang(R, Mi), r2 = _ang(Mi, E)}
		if padded:
			leg.pad = _pad_of(ch[2], E.z)
		if toed:
			var An := _o[ch[2]]
			var To := _o[ch[5]]
			leg.merge({toe = ch[5], Lc = _len(Mi, An), Lm = _len(An, To), rc = _ang(Mi, An), rm = _ang(An, To), ty = To.y}, true)
		_hip_w = maxf(_hip_w, absf(R.x))
		_is_root[ch[0]] = 1
		_legs.append(leg)


func _find(n: Node, cls: String) -> Node:
	if n.is_class(cls):
		return n
	for c in n.get_children():
		var r := _find(c, cls)
		if r:
			return r
	return null


## 발바닥(땅에서 6 cm 안쪽 살)의 앞끝과 뒤끝: 발목 뼈에서 잰 앞뒤 거리. 앞이 -z 라서 앞끝이 음수다
func _pad_of(ankle: int, ez: float) -> Vector2:
	var in_foot := PackedByteArray()
	in_foot.resize(_bone.size())
	for i in _bone.size():
		var b := _bone[i]
		while b >= 0 and b != _bone[ankle]:
			b = skel.get_bone_parent(b)
		in_foot[i] = 1 if b >= 0 else 0
	var arr := mesh_inst.mesh.surface_get_arrays(0)
	var vs: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
	var bs: PackedInt32Array = arr[Mesh.ARRAY_BONES]
	var ws: PackedFloat32Array = arr[Mesh.ARRAY_WEIGHTS]
	var per := bs.size() / vs.size()
	var out := Vector2.ZERO
	for v in vs.size():
		if vs[v].y > 0.0601:
			continue
		var w := 0.0
		for k in per:
			if in_foot[bs[v * per + k]]:
				w += ws[v * per + k]
		if w > 0.5:
			out = Vector2(minf(out.x, vs[v].z - ez), maxf(out.y, vs[v].z - ez))
	return out


static func _ang(a: Vector3, b: Vector3) -> float:
	return atan2(-(b.z - a.z), -(b.y - a.y))


static func _len(a: Vector3, b: Vector3) -> float:
	return Vector2(b.y - a.y, b.z - a.z).length()


## sp = 모델이 바라보는 쪽으로 실제로 나아간 속도(m/s), run = 0..1 달리는 정도, air = 0..1 떠 있는 높이에 따른 점프 자세, act = 공격 동작 0..1, t = 시간
## lean = 조향과 드리프트로 몸이 기우는 각 (x 앞뒤, y 좌우). 모델째 기울이면 안쪽 발이 땅에 묻히므로 몸통 뼈만 기울이고 다리를 다시 푼다
func animate(sp: float, dt: float, run: float, air: float, act: float, t: float, lean := Vector2.ZERO) -> void:
	_gait_step(sp, dt, run)
	for i in _e.size():
		_e[i] = Vector3.ZERO
	_q.clear()
	var cyc := _cyc
	var w := TAU * cyc
	var u := fposmod(cyc, 1.0)
	var bob: float = C.get("bob", 0.0)
	var bob_n: float = C.get("bob_n", 1.0)
	var amp := minf(1.0, GAIT_ACC / (bob * pow(TAU * bob_n * _hz, 2.0))) if bob > 0.0 and _hz > 0.0 else 1.0
	var dy: float = -gait.drop * run
	if C.has("hop"): # 딛을 때 웅크리고, 뜰 때 포물선
		dy += C.hop * run * (sin(PI * (u - gait.duty) / (1.0 - gait.duty)) if u > gait.duty else -0.25 * sin(PI * u / gait.duty))
	else:
		dy += bob * run * amp * sin(bob_n * w + 0.6)
	_e[0] = Vector3(C.get("pitch", 0.0) * run * amp * sin(w - 0.8), 0.0, C.get("sway", 0.0) * run * amp * sin(w))
	_legs_ik(cyc, run, dy)
	if C.has("spine"):
		for i in C.spine:
			_e[i].x = -C.lean * run - (0.1 * run * sin(w) if C.has("hop") else 0.0)
	if C.has("arms"):
		var ek: Array = C.get("elbow_k", [0.6, 0.4])
		for a in C.arms: # 같은 쪽 발이 땅을 차고 떨어질 때 그쪽 팔이 가장 앞에 온다. 팔꿈치는 팔을 내린 뒤의 좌우 축으로 앞으로 굽힌다
			var sw := cos(w + a[3] * TAU + PI - TAU * gait.duty)
			_e[a[0]] = Vector3((C.arm_swing * sw + C.get("arm_fwd", 0.0)) * run, 0.0, a[2] * C.arm_down)
			_q[a[1]] = Quaternion(Vector3(cos(C.arm_down), -a[2] * sin(C.arm_down), 0.0), C.elbow * (ek[0] + ek[1] * sw) * minf(1.0, run + 0.3))
	if C.has("neck"):
		for k in C.neck.size():
			_e[C.neck[k]].x = -0.12 * run + C.nod * run * amp * sin(2.0 * w - k * 0.6) + act * C.hit * 0.5
	for i in C.head:
		_e[i].x = C.nod * run * amp * sin(bob_n * w - 1.2) + (C.lean * run * 0.8 if C.has("spine") else 0.0) + act * C.hit
	if C.has("tail_up"): # 꼬리를 든 채 몸이 낮아질 때 더 든다
		var tk := 0.5 + 0.5 * cos(w - PI * gait.duty)
		for j in C.tail_b.size():
			_e[C.tail_b[j]].x = run * (C.tail_up[2] * (0.6 + 0.4 * tk) if j else -(C.tail_up[0] + C.tail_up[1] * tk))
	if air > 0.0:
		_jump_pose(air, t)
	if absf(lean.x) + absf(lean.y) > 0.004:
		var lim: float = 0.13 * _legs[0].R.y / _hip_w
		var rz := clampf(lean.y, -lim, lim)
		_e[0] += Vector3(lean.x, 0.0, rz)
		dy -= _hip_w * absf(sin(rz)) * 0.25
		_legs_ik(cyc, run, dy)
	# 뼈에 적용
	for i in _e.size():
		skel.set_bone_pose_rotation(_bone[i], _rot(i))
	var rp := _rest_local[0]
	skel.set_bone_pose_position(_bone[0], Vector3(rp.x, _root_y + dy, rp.z))


func _rot(i: int) -> Quaternion:
	return _q[i] if _q.has(i) else Basis.from_euler(_e[i], EULER_ORDER_ZXY if _is_root[i] else EULER_ORDER_XYZ).get_rotation_quaternion()


## 걸음 박자를 속도에 맞춘다: 초당 걸음 수와 발이 땅에 붙은 비율
func _gait_step(sp: float, dt: float, run: float) -> void:
	var duty: float = C.gait.duty
	var a2: float = 2.0 * gait.half * run
	if C.has("hz"):
		_hz = C.hz * minf(1.0, sp / 4.0)
	else:
		_hz = sp / maxf(maxf(a2 / duty, sp / GAIT_FMAX), 0.05) * minf(1.0, sp / 1.5)
	_cyc += dt * _hz
	gait.duty = clampf(a2 * _hz / sp, 0.08, duty) if sp > 0.3 and _hz > 0.0 else duty


## 떠 있을 때의 자세 (k = 0..1)
func _jump_pose(k: float, t: float) -> void:
	match form:
		"human": # 두 팔을 비스듬히 위로, 무릎을 당긴다
			_leg_pose(0, 1.5, 1.9, k)
			_leg_pose(1, 0.8, 1.6, k)
			_arm_pose(31, 32, Vector3(-0.7, 0.65, -0.25), Vector3(-0.6, 0.78, -0.2), k)
			_arm_pose(55, 56, Vector3(0.7, 0.65, -0.25), Vector3(0.6, 0.78, -0.2), k)
		"kangaroo":
			_leg_pose(0, 1.3, 1.6, k)
			_leg_pose(1, 1.3, 1.6, k)
			_e[C.tail_b[0]].x += 0.5 * k
		"capybara":
			_e[0].z *= 1.0 - k
			_e[4].z *= 1.0 - k
			for i in 4:
				_leg_pose(i, 1.3 if i < 2 else -1.2, 0.1, k)
				_e[_legs[i].foot].x = lerpf(_e[_legs[i].foot].x, -1.15 if i < 2 else -1.65, k)
		"goose": # 접었던 날개를 비틀어 눕히고 옆으로 펴서 퍼덕인다
			var fl := k * (0.25 + 0.85 * sin(t * 26.0))
			for wg in [[14, -1.0], [15, 1.0]]:
				var sd: float = wg[1]
				_q[wg[0]] = Quaternion(Vector3.BACK, sd * fl) * Quaternion(Vector3.UP, sd * 1.4 * k) * Quaternion(Vector3.BACK, -sd * 1.5708 * k)
			_leg_pose(0, -1.0, 0.3, k)
			_leg_pose(1, -1.0, 0.3, k)
			_e[10].x = lerpf(_e[10].x, -0.5, k)


## 다리 하나를 직접 자세 잡기: 허벅지 각(앞이 +), 무릎 굽힘
func _leg_pose(i: int, thigh: float, flex: float, k: float) -> void:
	var L: Dictionary = _legs[i]
	_e[L.root].x = lerpf(_e[L.root].x, thigh - L.r1, k)
	_e[L.mid].x = lerpf(_e[L.mid].x, L.r1 - L.r2 - L.bend * flex, k)
	if L.foot >= 0:
		_e[L.foot].x = lerpf(_e[L.foot].x, 0.0, k)


## 팔 두 마디(윗팔 a, 아래팔 f)를 가리킬 방향으로 맞춘다 (몸통 기준: x 오른쪽, y 위, z 뒤). 쉬는 자세의 팔 방향에서 가장 짧게 도는 회전이라 어깨 살이 덜 꼬인다
func _arm_pose(a: int, f: int, up_dir: Vector3, fore_dir: Vector3, k: float) -> void:
	var d := _rest_local[f].normalized()
	var qt := Quaternion(d, up_dir.normalized())
	_q[a] = _rot(a).slerp(qt, k)
	_q[f] = _rot(f).slerp(Quaternion(d, qt.inverse() * fore_dir.normalized()), k)


## 다리 풀이: 걸음 박자에 따라 발 자리를 정하고, 두 마디 다리를 그 자리에 닿게 꺾는다
func _legs_ik(cyc: float, run: float, dy: float) -> void:
	# 몸통 뼈가 기운 만큼(끄덕임, 좌우 구르기) 다리 뿌리가 옮겨 가므로, 옮겨 간 자리에서 발 목표까지를 몸통 뼈의 좌표로 푼다
	var q0 := _rot(0)
	var b0 := Basis(q0)
	var b0i := b0.inverse()
	var bp := 2.0 * atan2(q0.x, q0.w) # 몸통이 앞뒤로, 좌우로 기운 각: 발바닥을 땅과 나란히 두려면 이만큼 되돌린다
	var bz := 2.0 * atan2(q0.z, q0.w)
	var o0 := _o[0]
	for i in _legs.size():
		var L: Dictionary = _legs[i]
		var u := fposmod(cyc + gait.off[i], 1.0)
		var fi := 0 if i < 2 else 1
		var a: float = gait.half * run
		var fz := 0.0
		var fy := 0.0
		var sw := 0.0
		if u < gait.duty:
			fz = -a + 2.0 * a * (u / gait.duty)
		else:
			var q: float = (u - gait.duty) / (1.0 - gait.duty)
			var e := q * q * (3.0 - 2.0 * q)
			sw = sin(PI * q) * minf(1.0, run * 3.0)
			fz = a - 2.0 * a * e
			fy = gait.lift[fi] * sw
		var rv: Vector3 = b0 * (L.R - o0)
		var rd: Vector3 = b0i * Vector3(L.R.x - o0.x - rv.x, L.E.y + fy - o0.y - dy - rv.y, (gait.tz[fi] if gait.has("tz") else L.E.z) + fz - o0.z - rv.z)
		var lz := atan2(rd.x, -rd.y)
		rd.y = -Vector2(rd.x, rd.y).length()
		if L.toe >= 0: # 엉덩이-무릎-발목-발가락 세 마디: 발가락을 땅 목표에 놓고 발등뼈 각을 정한 뒤 나머지 두 마디를 푼다
			var am: float = gait.meta[0] - gait.meta[1] * fz / gait.half - gait.meta[2] * sw
			var ay: float = rd.y + L.ty + L.Lm * cos(am)
			var az: float = rd.z + L.Lm * sin(am)
			var d3 := minf(Vector2(ay, az).length(), L.L1 + L.Lc - 0.004)
			var top := atan2(-az, -ay) + acos(clampf((L.L1 * L.L1 + d3 * d3 - L.Lc * L.Lc) / (2.0 * L.L1 * d3), -1.0, 1.0))
			var knee := acos(clampf((L.L1 * L.L1 + L.Lc * L.Lc - d3 * d3) / (2.0 * L.L1 * L.Lc), -1.0, 1.0))
			var b1: float = top - L.r1
			var b2: float = top - (PI - knee) - L.rc
			var b3: float = am - L.rm
			_e[L.root] = Vector3(b1, 0.0, lz)
			_e[L.mid].x = b2 - b1
			_e[L.foot].x = b3 - b2
			_e[L.toe] = Vector3(-(b3 + bp) * (1.0 - sw) - gait.curl[0] * sw, 0.0, -(bz + lz) * (1.0 - sw))
			continue
		var ty := rd.y
		var tz := rd.z
		var tip := 0.0
		if L.has("pad"):
			var mx: float = L.L1 + L.L2 - 0.004
			var on_toe := tz > 0.0 # 발이 몸보다 뒤에 있으면 발끝으로, 앞에 있으면 뒤꿈치로 짚는다
			var lx: float = -L.pad.x if on_toe else -L.pad.y
			# o = 짚는 끝에서 발목까지, p = 다리 뿌리에서 짚는 끝까지 (y, z). 안 닿으면 짚는 끝을 두고 발목을 돌려 세운다
			var o := Vector2(L.E.y * cos(bp) + lx * sin(bp), -L.E.y * sin(bp) + lx * cos(bp))
			var p := Vector2(ty, tz) - o
			var dp := p.length()
			var ro := o.length()
			if ty * ty + tz * tz > mx * mx and dp > 0.001:
				var turn := maxf(0.0, acos(clampf(-p.dot(o) / (dp * ro), -1.0, 1.0)) - acos(clampf((dp * dp + ro * ro - mx * mx) / (2.0 * dp * ro), -1.0, 1.0)))
				tip = -minf(1.0, turn) if on_toe else minf(gait.get("heel", 0.45), turn)
				var at := p + o.rotated(tip)
				ty = at.x
				tz = at.y
		var d := minf(Vector2(ty, tz).length(), L.L1 + L.L2 - 0.004)
		var phi := atan2(-tz, -ty)
		var al := acos(clampf((L.L1 * L.L1 + d * d - L.L2 * L.L2) / (2.0 * L.L1 * d), -1.0, 1.0))
		var ga := acos(clampf((L.L1 * L.L1 + L.L2 * L.L2 - d * d) / (2.0 * L.L1 * L.L2), -1.0, 1.0))
		var a1: float = phi + L.bend * al - L.r1
		var a2: float = phi + L.bend * (al - (PI - ga)) - L.r2
		_e[L.root] = Vector3(a1, 0.0, lz)
		_e[L.mid].x = a2 - a1
		if L.foot >= 0:
			_e[L.foot] = Vector3((tip - a2 - bp) * (1.0 - sw) - gait.curl[fi] * sw, 0.0, -(bz + lz) * (1.0 - sw))
