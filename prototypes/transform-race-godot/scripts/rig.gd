# PROTOTYPE - NOT FOR PRODUCTION
# 뼈대 모델 한 마리와 그 걸음. 브라우저판의 makeRig / gaitStep / rigLegs / animRigC / SKAIR 를 그대로 옮겼다.
# - 걸음: 발이 땅에 붙은 동안 몸이 나아간 거리가 발이 몸 밑에서 뒤로 간 거리와 같도록 박자를 속도에 맞춰서, 발이 미끄러지지 않는다.
# - 다리: 발 자리를 먼저 정하고 두 마디(티라노는 세 마디) 다리를 그 자리에 닿게 꺾는다. 뼈는 돌리기만 하고 늘리지 않는다.
# - 발: 땅에 붙은 동안 발바닥이 수평이다. 다리가 안 닿을 만큼 멀면 발끝이나 뒤꿈치로 짚어 발을 세운다.
# 뼈 번호는 브라우저판과 같다 (GLB 의 뼈 이름이 "b번호_이름").
class_name Rig
extends Node3D

## 걸음 박자의 한계: 초당 fmax (없으면 GAIT_FMAX) 걸음을 넘으면 박자는 거기서 멈추고 발이 땅에 붙은 비율을 줄인다. 몸통 끄덕임은 위아래 가속이 acc (없으면 GAIT_ACC, m/s2) 를 넘지 않게 줄인다.
## 2026-12-27 "큰 동물들은 사실상 걸어가는 느낌": 종마다 fmax 를 두어 보폭을 키우고 공중에 뜨는 시간을 늘렸다
const GAIT_FMAX := 8.0
const GAIT_ACC := 50.0
## 뼈 번호는 2026-12-24 에 승인된 실사 기반 모델 것이다. 꺾이는 쪽이 2 나 -2 면 그 부호로 고정하고, 1 이나 -1 이면 모델의 선 자세에서 읽되 다리가 거의 곧을 때만 표의 값을 쓴다.
## chains: 다리마다 [뿌리 뼈, 가운데 관절 뼈, 발 뼈(없으면 -1), 꺾이는 쪽, (있으면) 발끝 앞뒤 자리를 잴 뼈, (있으면) 발가락 뼈 = 세 마디로 푼다]
## gait: duty = 발이 땅에 붙은 비율, half = 발이 몸 밑에서 앞뒤로 가는 거리의 반(m), off = 다리별 박자, tz = 앞뒤 발이 딛는 가운데 자리, meta = 발등뼈 각도(기본, 앞뒤에 따라, 들 때), heel = 뒤꿈치로 짚을 때 발이 서는 각의 한계
## hz 가 있으면 박자가 고정이고 빨라질수록 보폭만 는다
const RIGC := {
	rhino = {key = "rhinoR", chains = [[9, 10, 11, 2], [13, 14, 15, 2], [17, 18, 19, -2], [21, 22, 23, -2]], gait = {duty = 0.36, half = 0.62, fmax = 3.7, drop = 0.1, lift = [0.26, 0.26], curl = [0.7, 0.6], off = [0.5, 0.62, 0.0, 0.12], tz = [-0.2, 1.6]}, bob = 0.13, acc = 90.0, bob_n = 1.0, pitch = 0.085, head = [4], nod = 0.05, hit = -0.35},
	capybara = {key = "capybaraR", chains = [[6, 7, 8, 1], [10, 11, 12, 1], [17, 18, 19, -1], [14, 15, 16, -1]], gait = {duty = 0.34, half = 0.26, fmax = 4.8, drop = 0.04, lift = [0.1, 0.1], curl = [0.6, 0.5], off = [0.62, 0.52, 0.0, 0.1]}, bob = 0.09, acc = 90.0, bob_n = 1.0, pitch = 0.12, head = [4], nod = 0.05, hit = -0.3},
	human = {key = "humanR", chains = [[3, 4, 5, 1], [12, 13, 15, 1]], gait = {duty = 0.22, half = 0.55, fmax = 3.6, drop = 0.05, lift = [0.34, 0.34], curl = [0.5, 0.5], off = [0.0, 0.5]}, bob = 0.05, bob_n = 2.0, spine = [21], lean = 0.2, arms = [[31, 32, 1.0, 0.5], [55, 56, -1.0, 0.0]], arm_down = 0.72, arm_swing = 0.85, arm_fwd = -0.1, elbow = 1.5, elbow_k = [0.8, 0.2], head = [26], nod = 0.04, hit = 0.2},
	trex = {key = "trexR", chains = [[3, 4, 5, 1, 3, 6], [12, 13, 15, 1, 12, 16]], gait = {duty = 0.56, half = 1.75, fmax = 2.5, drop = 0.2, lift = [1.0, 1.0], curl = [0.5, 0.5], off = [0.0, 0.5], meta = [0.6, 0.35, 0.9]}, bob = 0.2, acc = 170.0, bob_n = 2.0, sway = 0.09, spine = [21], lean = 0.05, arms = [[31, 32, -1.0, 0.5], [55, 56, 1.0, 0.0]], arm_down = 0.0, arm_swing = 0.25, elbow = -0.2, head = [26], nod = 0.06, hit = -0.5, tail_b = [78, 79, 80, 81, 82]},
	kangaroo = {key = "kangarooR", chains = [[3, 4, 5, 1], [12, 13, 15, 1]], gait = {duty = 0.3, half = 0.5, drop = 0.1, lift = [0.4, 0.4], curl = [0.7, 0.7], heel = 0.12, off = [0.0, 0.03]}, hop = 0.75, hz = 2.2, spine = [21], lean = 0.3, arms = [[31, 32, -1.0, 0.0], [55, 56, 1.0, 0.0]], arm_down = 0.0, arm_swing = 0.0, elbow = 0.0, head = [26], nod = 0.05, hit = 0.3, tail_b = [78, 79, 80, 81], tail_up = [0.4, 0.4, 0.06]},
	elephant = {key = "elephantR", chains = [[5, 6, -1, 2, 7], [9, 10, -1, 2, 11], [34, 35, -1, 2], [37, 38, -1, 2]], gait = {duty = 0.42, half = 1.05, fmax = 3.1, drop = 0.12, lift = [0.5, 0.45], curl = [1.0, 0.6], off = [0.5, 0.64, 0.0, 0.14]}}, # 뒷발 둘, 이어서 앞발 둘. 실제 코끼리(Hutchinson 2006)는 네 발이 1/4 박자씩이고 뜨지 않지만, 이 빠르기에서는 걷는 것처럼 보여 바꿨다
	giraffe = {key = "giraffeR", chains = [[17, 18, 19, 2], [23, 24, 25, 2], [35, 36, 37, -2], [41, 42, 43, -2]], gait = {duty = 0.38, half = 1.05, fmax = 2.9, drop = 0.09, lift = [0.45, 0.4], curl = [0.5, 0.0], off = [0.66, 0.35, 0.0, 0.19]}}, # 실제 기린 달리기 (Basu 2019): 회전 갤럽
	goose = {key = "gooseR", chains = [[2, 3, 4, 1], [6, 7, 8, 1]], gait = {duty = 0.4, half = 0.17, fmax = 5.6, drop = 0.01, lift = [0.15, 0.15], curl = [0.8, 0.8], off = [0.0, 0.5]}, bob = 0.02, bob_n = 2.0, sway = 0.16, neck = [10, 11], head = [12], nod = 0.12, hit = -0.9},
}

const GIR_NECK := [3, 4, 5, 6, 7]
const ELE_TRUNK := [15, 16, 17, 18, 19, 20]

## 드리프트 자세. 몸은 달리던 쪽보다 안쪽으로 틀어져 옆으로 미끄러지므로, 다리는 미끄러지는 쪽(바깥 앞)으로 쭉 뻗어 버틴다 (2026-12-27 "그냥 다리를 쭉 뻗는 모션으로").
## out, inn = 바깥쪽과 안쪽 다리를 뻗는 거리 (다리 길이에 대한 비율), fwd = 앞다리는 앞으로 뒷다리는 뒤로 벌리는 비율, roll = 몸을 안쪽으로 더 눕히는 각, pitch = 가슴을 드는 각
const SKID := {
	human = {out = 0.86, inn = 0.62, fwd = 0.0, roll = 0.34, pitch = 0.05}, trex = {out = 0.74, inn = 0.4, fwd = 0.0, roll = 0.06, pitch = 0.0},
	kangaroo = {out = 0.92, inn = 0.84, fwd = 0.0, roll = 0.3, pitch = 0.12}, goose = {out = 0.8, inn = 0.7, fwd = 0.0, roll = 0.2, pitch = 0.35},
	capybara = {out = 0.5, inn = 0.2, fwd = 0.72, roll = -0.12, pitch = 0.0}, rhino = {out = 0.66, inn = 0.44, fwd = 0.4, roll = 0.0, pitch = 0.0},
	elephant = {out = 0.6, inn = 0.4, fwd = 0.34, roll = 0.0, pitch = 0.0}, giraffe = {out = 0.6, inn = 0.42, fwd = 0.3, roll = 0.0, pitch = 0.0},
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
var _run := 0.0
var _dy := 0.0 # 다리를 마지막으로 풀 때의 몸통 높이
var _st := 0.0 # 앞발을 들고 일어선 정도 (코끼리)
var _root_h := 0.0 # 몸통 뼈의 높이
var _t := 0.0
var _skid := {} # 드리프트로 다리를 뻗은 정도 {k, dir, at = 다리마다 발을 짚는 자리 (옆, 앞뒤), drop = 몸이 내려오는 거리}
var _loose: Array = [] # 다리가 아닌 뼈 [번호, 뿌리에서의 깊이, 줄기, 흔들리는 폭]: 날아갈 때 뼈가 없는 것처럼 뒤틀린다
## 공격 동작이 모델 전체를 옮기는 만큼 (자리, 좌우 회전)
var off_pos := Vector3.ZERO
var off_yaw := 0.0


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
		if ch[2] < 0: # 발 뼈가 없는 다리: 정강이가 기울면 발바닥 끝이 땅을 파므로 그만큼 들어 준다
			leg.sole = _pad_of(ch[1], Eg.z, ch[4] if ch.size() > 4 else ch[1])
		_is_root[ch[0]] = 1
		_legs.append(leg)
	_find_loose()
	if form_key == "capybara": # 머리 위 유자
		var at := BoneAttachment3D.new()
		at.bone_name = skel.get_bone_name(_bone[4])
		skel.add_child(at)
		for q in [[Geo.icosa(0.085), 0xf5a623, 0.175], [Geo.box(0.025, 0.04, 0.025), 0x3d7a2a, 0.27]]:
			var mi := MeshInstance3D.new()
			mi.mesh = Geo.mesh(q[0])
			mi.material_override = world.lit({color = Geo.lin(q[1])})
			mi.position.y = q[2]
			at.add_child(mi)


## 다리가 아닌 뼈마다 깊이와 줄기 번호를 적는다: 목이나 꼬리처럼 갈라지지 않고 이어진 뼈는 한 줄기다. 줄기가 길면 마디마다 조금씩만 휜다
func _find_loose() -> void:
	var used := {0: true}
	for L in _legs:
		for k in ["root", "mid", "foot", "toe"]:
			if L[k] >= 0:
				used[L[k]] = true
	var back := {}
	for i in _bone.size():
		back[_bone[i]] = i
	var chain := {}
	var count := {}
	var made := 0
	for i in _bone.size():
		if used.has(i):
			continue
		var up := skel.get_bone_parent(_bone[i])
		var kids := 9
		if up >= 0:
			kids = 0
			for c in skel.get_bone_children(up):
				if not used.has(back[c]):
					kids += 1
		var c := made
		if up >= 0 and kids == 1 and chain.has(back[up]):
			c = chain[back[up]]
		else:
			made += 1
		chain[i] = c
		count[c] = count.get(c, 0) + 1
		var d := 0
		while up >= 0:
			d += 1
			up = skel.get_bone_parent(up)
		_loose.append([i, d, c])
	for q in _loose:
		q.append(clampf(3.0 / count[q[2]], 0.5, 1.0))


func set_accent(color: int) -> void:
	var c := Geo.lin(color)
	(mesh_inst.material_override as ShaderMaterial).set_shader_parameter("accent", Vector3(c.r, c.g, c.b))


func _find(n: Node, cls: String) -> Node:
	if n.is_class(cls):
		return n
	for c in n.get_children():
		var r := _find(c, cls)
		if r:
			return r
	return null


## 발바닥(땅에서 6 cm 안쪽 살)의 앞끝과 뒤끝: 발목 뼈에서 잰 앞뒤 거리. 앞이 -z 라서 앞끝이 음수다
## only 를 주면 그 두 뼈의 살만 본다 (발 뼈가 없는 다리)
static var _pads := {} # 한 번 잰 발바닥은 적어 둔다 (꼭짓점을 다 훑어서 느리다)
func _pad_of(ankle: int, ez: float, only: int = -1) -> Vector2:
	var key := "%s %d" % [form, ankle]
	if not _pads.has(key):
		_pads[key] = _measure_pad(ankle, ez, only)
	return _pads[key]


func _measure_pad(ankle: int, ez: float, only: int) -> Vector2:
	var in_foot := PackedByteArray()
	in_foot.resize(_bone.size())
	for i in _bone.size():
		if only >= 0:
			in_foot[i] = 1 if i == ankle or i == only else 0
			continue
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


## sp = 모델이 바라보는 쪽으로 실제로 나아간 속도(m/s), run = 0..1 달리는 정도, t = 시간
## lean = 조향과 드리프트로 몸이 기우는 각 (x 앞뒤, y 좌우). 모델째 기울이면 안쪽 발이 땅에 묻히므로 몸통 뼈만 기울이고 다리를 다시 푼다
## frozen = 걸음을 멈춘 채 둔다 (드리프트)
## 이어서 skill() 이나 flail() 로 자세를 얹고, 마지막에 apply() 를 부른다
func animate(sp: float, dt: float, run: float, t: float, lean := Vector2.ZERO, frozen := false) -> void:
	if frozen: # 드리프트 중에는 걷지 않는다: 다리를 뻗은 채 미끄러진다
		_hz = 0.0
	else:
		_gait_step(sp, dt, run)
	for i in _e.size():
		_e[i] = Vector3.ZERO
	_q.clear()
	_run = run
	_st = 0.0
	_t = t
	off_pos = Vector3.ZERO
	off_yaw = 0.0
	match form:
		"elephant": _walk_elephant(run, t)
		"giraffe": _walk_giraffe(run, t)
		_: _walk(run)
	if absf(lean.x) + absf(lean.y) > 0.004:
		var lim: float = (0.13 + 0.12 * _skid.get("k", 0.0)) * _legs[0].R.y / _hip_w
		var rz := clampf(lean.y, -lim, lim)
		_e[0] += Vector3(lean.x, 0.0, rz)
		_sink(-_hip_w * absf(sin(rz)) * 0.25 - _skid.get("drop", 0.0), _st)


## 드리프트 자세를 정한다. animate() 보다 먼저 부른다. 돌려주는 값은 몸을 더 기울이는 각 (x 앞뒤, y 안쪽으로)
func skid(k: float, dir: float) -> Vector2:
	if k < 0.02:
		_skid = {}
		return Vector2.ZERO
	var S: Dictionary = SKID[form]
	var n := _legs.size()
	var at: Array[Vector2] = []
	var drop := 0.0
	for i in n:
		var L: Dictionary = _legs[i]
		var toed: bool = L.toe >= 0
		var ln: float = L.L1 + L.Lc + L.Lm * 0.9 if toed else L.L1 + L.L2
		var outer: bool = signf(L.R.x) == -dir
		var m: float = S.out if outer else S.inn
		var hind := n == 4 and i >= 2
		var x := -0.81 * dir * m * ln
		var z: float = (0.0 if hind else -0.58 * m * ln) + ((1.0 if hind else -1.0) * S.fwd * ln if n == 4 else 0.0)
		at.append(Vector2(x, z))
		if outer: # 뻗은 다리가 곧게 펴지는 높이까지 몸이 내려온다
			var q := minf(0.97, Vector2(x, z).length() / (ln * 0.985))
			drop = maxf(drop, L.R.y - (0.0 if toed else L.E.y) - ln * 0.985 * sqrt(1.0 - q * q))
	_skid = {k = k, dir = dir, at = at, drop = drop * k}
	return Vector2(S.pitch, S.roll) * k


## 뼈에 적용
func apply() -> void:
	for i in _e.size():
		skel.set_bone_pose_rotation(_bone[i], _rot(i))
	var rp := _rest_local[0]
	skel.set_bone_pose_position(_bone[0], Vector3(rp.x, _root_h, rp.z))


func _walk(run: float) -> void:
	var w := TAU * _cyc
	var u := fposmod(_cyc, 1.0)
	var bob: float = C.get("bob", 0.0)
	var bob_n: float = C.get("bob_n", 1.0)
	var amp := minf(1.0, C.get("acc", GAIT_ACC) / (bob * pow(TAU * bob_n * _hz, 2.0))) if bob > 0.0 and _hz > 0.0 else 1.0
	var dy: float = -gait.drop * run
	if C.has("hop"): # 딛을 때 웅크리고, 뜰 때 포물선
		dy += C.hop * run * (sin(PI * (u - gait.duty) / (1.0 - gait.duty)) if u > gait.duty else -0.25 * sin(PI * u / gait.duty))
	else:
		dy += bob * run * amp * sin(bob_n * w + 0.6)
	_e[0] = Vector3(C.get("pitch", 0.0) * run * amp * sin(w - 0.8), 0.0, C.get("sway", 0.0) * run * amp * sin(w))
	_root_h = _root_y + dy
	_legs_ik(dy, 0.0)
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
			_e[C.neck[k]].x = -0.12 * run + C.nod * run * amp * sin(2.0 * w - k * 0.6)
	for i in C.head:
		_e[i].x = C.nod * run * amp * sin(bob_n * w - 1.2) + (C.lean * run * 0.8 if C.has("spine") else 0.0)
	if C.has("tail_up"): # 꼬리를 든 채 몸이 낮아질 때 더 든다
		var tk := 0.5 + 0.5 * cos(w - PI * gait.duty)
		for j in C.tail_b.size():
			_e[C.tail_b[j]].x = run * (C.tail_up[2] * (0.6 + 0.4 * tk) if j else -(C.tail_up[0] + C.tail_up[1] * tk))


func _walk_giraffe(run: float, t: float) -> void:
	var w := TAU * _cyc
	var dy: float = -gait.drop * run + 0.17 * run * sin(w + 0.6)
	_root_h = _root_y + dy
	_e[0].x = 0.1 * run * sin(w - 0.9)
	_legs_ik(dy, 0.0)
	for k in GIR_NECK.size():
		_e[GIR_NECK[k]].x = 0.075 * run * sin(w - 2.2 - k * 0.35) + (0.12 * run if k == 0 else 0.0)
	for i in range(28, 33): # 꼬리
		_e[i].x = 0.2 * run * sin(w - (i - 28) * 0.7) + 0.12 * sin(t * 2.7 - (i - 28))
	_e[11].z = 0.15 * sin(t * 3.3)
	_e[9].z = -0.15 * sin(t * 3.3 + 1.0)


func _walk_elephant(run: float, t: float) -> void:
	var w := TAU * _cyc
	var dy: float = -gait.drop * run + 0.035 * run * cos(2.0 * w)
	_root_h = _root_y + dy
	_e[0].z = 0.02 * run * sin(w)
	_legs_ik(dy, 0.0)
	_e[13].x = 0.045 * run * sin(2.0 * w + 1.2) # 머리는 앞몸과 엇박자로 끄덕인다
	for k in ELE_TRUNK.size():
		_e[ELE_TRUNK[k]] = Vector3(0.035 * run * sin(2.0 * w - k * 0.45), 0.0, 0.07 * run * sin(w - k * 0.5))
	var flap := 0.22 * sin(t * 2.3) + 0.1 * run * sin(w)
	_e[22].y = -flap
	_e[26].y = flap
	for i in range(29, 33):
		_e[i].z = 0.25 * sin(t * 3.1 - (i - 29) * 0.8)


## 몸통을 낮추거나 기울인 뒤 발이 땅에 붙도록 다리를 다시 푼다
func _sink(ddy: float, st: float = 0.0) -> void:
	_root_h += ddy
	_legs_ik(_dy + ddy, st)


func _rot(i: int) -> Quaternion:
	return _q[i] if _q.has(i) else Basis.from_euler(_e[i], EULER_ORDER_ZXY if _is_root[i] else EULER_ORDER_XYZ).get_rotation_quaternion()


## 지금까지의 걸음 수. 다리 i 는 이 값 + off[i] 가 정수가 되는 순간 땅에 닿는다
func steps() -> float:
	return _cyc


## 다리마다 지금까지 디딘 횟수
func landed() -> PackedInt32Array:
	var out := PackedInt32Array()
	for o in C.gait.off:
		out.append(floori(_cyc + o))
	return out


## 걷고 있는가 (멈춰 있거나 드리프트로 미끄러지는 중이 아닌가)
func stepping() -> bool:
	return _hz > 0.0


## 다리 i 가 딛는 가운데 자리 (모델 좌표, 땅 높이)
func foot_rest(i: int) -> Vector3:
	return Vector3(_legs[i].R.x, 0.0, _legs[i].E.z)


## 속도 sp 로 달릴 때 초당 걸음 수 (c = RIGC 의 한 줄)
static func pace(c: Dictionary, sp: float, run: float) -> float:
	if c.has("hz"):
		return c.hz * minf(1.0, sp / 4.0)
	return sp / maxf(maxf(2.0 * c.gait.half * run / c.gait.duty, sp / c.gait.get("fmax", GAIT_FMAX)), 0.05) * minf(1.0, sp / 1.5)


## 걸음 박자를 속도에 맞춘다: 초당 걸음 수와 발이 땅에 붙은 비율
func _gait_step(sp: float, dt: float, run: float) -> void:
	var duty: float = C.gait.duty
	var a2: float = 2.0 * gait.half * run
	_hz = pace(C, sp, run)
	_cyc += dt * _hz
	gait.duty = clampf(a2 * _hz / sp, 0.08, duty) if sp > 0.3 and _hz > 0.0 else duty


static func _s(x: float) -> float:
	x = clampf(x, 0.0, 1.0)
	return x * x * (3.0 - 2.0 * x)


## 0 에서 올랐다가 내려오는 박자: a 에서 꼭대기, b 에서 끝
static func _p(q: float, a: float, b: float) -> float:
	return 0.0 if q < 0.0 else (_s(q / a) if q < a else 1.0 - _s((q - a) / (b - a)))


## a 까지 오르고, b 까지 머물고, c 에서 끝
static func _h(q: float, a: float, b: float, c: float) -> float:
	return 0.0 if q < 0.0 else _s(q / a) * (1.0 - _s((q - b) / (c - b)))


func _to(i: int, axis: int, v: float, k: float) -> void:
	_e[i][axis] = lerpf(_e[i][axis], v, k)


## 공격과 점프 동작. air = 떠 있는 높이에 따른 0..1 (안 떠 있으면 0), wind = 예고 동작이 차오른 정도 0..1, q = 치는 동작의 진행 0..1 (안 치면 -1), aim = 겨누는 쪽
## 동작은 그 동물의 실제 행동에서 왔다: 사람 = 던지기, 코뿔소 = 돌진 뒤 뿔로 치켜올리기, 기린 = 목 후려치기, 캥거루 = 꼬리로 버티고 두 발 차기,
## 코끼리 = 앞발 들고 내리찍기, 카피바라 = 퍼지기, 거위 = 목 빼고 날개 펴기, 티라노 = 물고 휘두르기
func skill(air: float, wind: float, q: float, aim: float) -> void:
	if not _skid.is_empty():
		_skid_pose(_skid.k, _skid.dir)
	elif air > 0.0:
		_jump_pose(air, _t)
	var A := _s(wind) if wind > 0.0 else (1.0 - _s(q / 0.18) if q >= 0.0 else 0.0)
	if A <= 0.0 and q < 0.0:
		return
	var side := 1.0 if sin(aim) >= 0.0 else -1.0
	match form:
		"human":
			var H := _p(q, 0.22, 1.0)
			_arm_pose(31, 32, Vector3(-0.75, 0.35, 0.55), Vector3(-0.25, 0.9, 0.35), A)
			_arm_pose(31, 32, Vector3(-0.2, -0.15, -0.97), Vector3(-0.05, -0.55, -0.83), H)
			_arm_pose(55, 56, Vector3(0.35, -0.1, -0.93), Vector3(0.2, 0.1, -0.97), A)
			_arm_pose(55, 56, Vector3(0.45, -0.75, 0.5), Vector3(0.5, -0.5, 0.3), H)
			_e[21].x += 0.2 * A - 0.45 * H
			_e[21].y += 0.5 * A - 0.5 * H
			_e[26].x += -0.15 * A + 0.25 * H
		"rhino":
			var D := _h(q, 0.1, 0.3, 0.42)
			var T := _p((q - 0.36) / 0.64, 0.3, 1.0) if q > 0.36 else 0.0
			var K := maxf(A, maxf(D, T))
			_to(0, 0, 0.05 * A - 0.03 * D + 0.05 * T, K)
			_to(4, 0, 0.4 * A - 0.36 * D + 0.6 * T, K)
			_to(5, 0, 0.15 * D, K)
			_e[24] = Vector3(lerpf(_e[24].x, -2.3, maxf(A, _h(q, 0.02, 0.7, 1.0))), 0.0, 0.0)
			_to(7, 0, -0.6, D)
			off_pos.z = 0.25 * A - 0.6 * maxf(D, T * 0.6)
			_sink(0.04 * A - 0.02 * D)
		"giraffe":
			var down := [0.3, 0.42, 0.5, 0.5, 0.2]
			for k in GIR_NECK.size():
				var H := _h(q - k * 0.035, 0.16, 0.42, 0.8)
				var K := maxf(A, H)
				var i: int = GIR_NECK[k]
				_e[i].z = _e[i].z * (1.0 - K) + 0.12 * H
				_to(i, 0, 0.1 * A - down[k] * H, K)
			_sink(0.0)
		"kangaroo":
			var K := _h(q, 0.14, 0.5, 0.8)
			var lean := A if q < 0.0 else 1.0 - _s((q - 0.6) / 0.4)
			var tuck := A * (1.0 - K)
			_e[0].x += 0.8 * lean
			_root_h = lerpf(_root_h, _root_y + 0.15, lean)
			_to(21, 0, 0.1, lean)
			_to(26, 0, -0.4, lean)
			for j in C.tail_b.size():
				_to(C.tail_b[j], 0, 0.1 if j else -0.75, lean)
			for i in 2:
				_leg_pose(i, 1.5, 2.0, tuck)
				_leg_pose(i, 1.75, 0.15, K)
				_e[_legs[i].root].x -= 0.8 * lean * maxf(tuck, K)
				_to(_legs[i].foot, 0, -0.5, K)
			_to(31, 0, 0.3, lean)
			_to(55, 0, 0.3, lean)
			off_yaw = -clampf(aim, -1.2, 1.2) * lean
		"elephant":
			var st := A if q < 0.0 else 1.0 - _s(q / 0.12)
			var sq := _p(q, 0.16, 0.6)
			_e[0].x += 0.3 * st - 0.05 * sq
			_e[13].x += 0.5 * st - 0.25 * sq
			_q[15] = Quaternion(Vector3.RIGHT, st) * _rot(15)
			_e[22].y -= 0.7 * st
			_e[26].y += 0.7 * st
			_sink(0.25 * st - 0.14 * sq, st)
		"capybara":
			var hop := _p(q, 0.12, 0.34)
			var Z := A * 0.3 if q < 0.0 else (0.3 + 0.7 * _s(q / 0.3)) * (1.0 - _s((q - 0.75) / 0.25))
			_e[0].z *= 1.0 - Z
			_to(0, 0, 0.02 - 0.2 * hop, maxf(Z, hop))
			_e[4] = Vector3(lerpf(_e[4].x, 0.55, Z), 0.0, _e[4].z * (1.0 - Z) + 0.22 * Z * sin(_t * 5.0))
			off_pos.z = 0.15 * A - 0.55 * (0.0 if q < 0.0 else _s(q / 0.2) * (1.0 - _s((q - 0.75) / 0.25)))
			off_pos.y += 0.3 * hop
			var fl := Z * (1.0 - hop)
			var K := maxf(hop, fl)
			_root_h -= 0.2 * fl * fl * fl
			if K > 0.02:
				var hb := (-1.0 * hop - 1.25 * fl) / maxf(hop + fl, 0.001)
				for i in 4:
					_leg_pose(i, 1.2 if i < 2 else hb, 0.1, K)
					_to(_legs[i].foot, 0, -1.15 if i < 2 else -1.65, K)
		"goose":
			var H := _h(q, 0.12, 0.7, 1.0)
			var K := maxf(A, H)
			_to(10, 0, 0.6 * A - 1.0 * H, K)
			_to(11, 0, 0.4 * A - 0.2 * H, K)
			_to(12, 0, 0.2 * A + 1.0 * H, K)
			_to(13, 0, 0.7 + 0.25 * sin(_t * 50.0), H)
			_to(0, 0, 0.12, H)
			_e[0].z *= 1.0 - H
			if K > 0.0:
				_wings(K, 0.3 * A + H * (1.0 + 0.12 * sin(_t * 45.0)))
			_sink(0.05 * H)
		"trex":
			var Bi := _p(q, 0.14, 0.42)
			var T := _p((q - 0.34) / 0.66, 0.3, 1.0) if q > 0.34 else 0.0
			var K := maxf(A, maxf(Bi, T))
			_e[21].x += 0.25 * A - 0.5 * Bi + 0.2 * T
			_e[21].y += side * 0.45 * T
			_to(26, 0, 0.7 * A - 0.7 * Bi + 0.75 * T, K)
			_to(26, 1, side * T, K)
			for i in C.tail_b:
				_e[i].y += -side * 0.3 * T
				_e[i].x += 0.12 * Bi
			_sink(-0.4 * Bi)


## 맞고 날아가거나 구르는 동안: 뼈가 없는 것처럼 온몸이 뿌리에서 끝으로 물결치며 뒤틀린다. e = 뜬 뒤로 지난 시간, k = 힘이 풀린 정도 0..1, ph0 = 선수마다 다른 박자
func flail(e: float, k: float, ph0: float) -> void:
	var F := Cfg.FLAIL
	for q in _loose:
		var b: int = q[0]
		var d: float = q[1]
		var c: float = q[2]
		var a: float = k * F.limb * q[3]
		_q.erase(b)
		_e[b] = Vector3(a * _whip(e, d, c * 1.9 + ph0), k * F.twist * q[3] * _whip(e, d, c * 3.1 + 2.0), a * _whip(e, d, c * 2.3 + 4.0 + ph0))
	for i in _legs.size():
		var L: Dictionary = _legs[i]
		var ph := i * 2.2 + ph0
		var toed: bool = L.toe >= 0
		_to(L.root, 0, 0.25 + F.leg * _whip(e, 0.0, ph), k)
		_to(L.root, 2, 0.6 * F.leg * _whip(e, 0.0, ph + 1.7) + 0.35 * (signf(L.R.x) if L.R.x != 0.0 else 1.0), k)
		_to(L.mid, 0, L.r1 - (L.rc if toed else L.r2) - (1.0 if toed else L.bend) * F.knee * (0.75 + _whip(e, 1.4, ph)), k)
		if toed:
			_to(L.foot, 0, 0.4 + 0.6 * _whip(e, 2.6, ph), k)
			_to(L.toe, 0, -0.5 + 0.7 * _whip(e, 3.6, ph), k)
		elif L.foot >= 0:
			_to(L.foot, 0, -0.35 + 0.8 * _whip(e, 2.6, ph), k)


## 뿌리에서 d 마디 떨어진 뼈의 흔들림: 두 물결이 끝으로 갈수록 늦게 따라온다
static func _whip(e: float, d: float, ph: float) -> float:
	var F := Cfg.FLAIL
	return 0.62 * sin(F.w[0] * e - F.lag * d + ph) + 0.5 * sin(F.w[1] * e - F.lag * 1.35 * d + ph * 2.7)


## 땅에 가장 깊이 들어간 깊이 (m). 살갗 점 300개를 지금 자세로 움직여 잰다. apply() 뒤에 부른다.
## to_road = 모델 좌표 -> 선수 발밑이 원점인 길 좌표, g0 = 발밑 땅 높이, gs / gu = 땅의 기울기 (앞으로, 옆으로 1 m 마다)
func sink_depth(to_road: Transform3D, g0: float, gs: float, gu: float) -> float:
	if not _skins.has(form):
		_skins[form] = _pick_skin()
	var S: Dictionary = _skins[form]
	var m: Array[Transform3D] = []
	for b in _bone:
		m.append(to_road * skel.get_bone_global_pose(b))
	var at: PackedInt32Array = S.at
	var bone: PackedInt32Array = S.bone
	var off: PackedVector3Array = S.off
	var w: PackedFloat32Array = S.w
	var out := -INF
	for i in at.size() - 1:
		var p := Vector3.ZERO
		for j in range(at[i], at[i + 1]):
			p += m[bone[j]] * off[j] * w[j]
		out = maxf(out, g0 - p.z * gs + p.x * gu - p.y)
	return out


## 땅속으로 들어갔는지 볼 살갗 점: 고르게 뽑은 260개와 사방으로 가장 튀어나온 40개. 점마다 [뼈, 그 뼈에서 잰 자리, 무게]
static var _skins := {}
func _pick_skin() -> Dictionary:
	var arr := mesh_inst.mesh.surface_get_arrays(0)
	var vs: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
	var bs: PackedInt32Array = arr[Mesh.ARRAY_BONES]
	var ws: PackedFloat32Array = arr[Mesh.ARRAY_WEIGHTS]
	var per := bs.size() / vs.size()
	var pick := {}
	for v in range(0, vs.size(), maxi(1, vs.size() / 260)):
		pick[v] = true
	for j in 40:
		var y := 1.0 - 2.0 * (j + 0.5) / 40.0
		var dir := Vector3(sqrt(1.0 - y * y) * cos(j * 2.4), y, sqrt(1.0 - y * y) * sin(j * 2.4))
		var best := 0
		for v in vs.size():
			if vs[v].dot(dir) > vs[best].dot(dir):
				best = v
		pick[best] = true
	var S := {at = PackedInt32Array([0]), bone = PackedInt32Array(), off = PackedVector3Array(), w = PackedFloat32Array()}
	for v in pick:
		for k in per:
			var w := ws[v * per + k]
			if w > 0.01:
				S.bone.append(bs[v * per + k])
				S.off.append(vs[v] - _o[bs[v * per + k]])
				S.w.append(w)
		S.at.append(S.bone.size())
	return S


## 거위 날개: 접었던 날개를 비틀어 눕히고 옆으로 펴서 fl 만큼 든다
func _wings(k: float, fl: float) -> void:
	for wg in [[14, -1.0], [15, 1.0]]:
		var sd: float = wg[1]
		_q[wg[0]] = Quaternion(Vector3.BACK, sd * fl) * Quaternion(Vector3.UP, sd * 1.4 * k) * Quaternion(Vector3.BACK, -sd * 1.5708 * k)


## 드리프트 때 다리 말고 몸 위쪽 (k = 0..1, dir = 도는 쪽)
func _skid_pose(k: float, dir: float) -> void:
	match form:
		"human": # 안쪽 손은 땅을 스치고 바깥쪽 팔은 뒤로 치켜든다
			var r := dir > 0.0
			_arm_pose(31, 32, Vector3(-0.75, 0.5 if r else -0.75, 0.25), Vector3(-0.9, 0.55 if r else -0.8, 0.1), k)
			_arm_pose(55, 56, Vector3(0.75, -0.75 if r else 0.5, 0.25), Vector3(0.9, -0.8 if r else 0.55, 0.1), k)
			_to(21, 0, -0.1, k)
		"goose": # 물 위에 내려앉는 거위: 두 발을 앞으로 뻗고 날개를 펴서 버틴다
			_wings(k, k * (0.55 + 0.12 * sin(_t * 30.0)))
			_to(10, 0, 0.35, k)
			_to(12, 0, -0.3, k)
		"kangaroo":
			_to(21, 0, 0.25, k)
			for j in C.tail_b.size():
				_to(C.tail_b[j], 0, 0.12 if j else 0.1, k)
		"trex":
			for i in C.tail_b:
				_e[i].y += 0.2 * dir * k
			_e[26].y -= 0.35 * dir * k
		"giraffe":
			for i in GIR_NECK:
				_e[i].z -= 0.11 * dir * k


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
				_to(_legs[i].foot, 0, -1.15 if i < 2 else -1.65, k)
		"goose":
			_wings(k, k * (0.25 + 0.85 * sin(t * 26.0)))
			_leg_pose(0, -1.0, 0.3, k)
			_leg_pose(1, -1.0, 0.3, k)
			_to(10, 0, -0.5, k)


## 다리 하나를 직접 자세 잡기: 허벅지 각(앞이 +), 무릎 굽힘
func _leg_pose(i: int, thigh: float, flex: float, k: float) -> void:
	var L: Dictionary = _legs[i]
	_e[L.root].x = lerpf(_e[L.root].x, thigh - L.r1, k)
	_e[L.mid].x = lerpf(_e[L.mid].x, L.r1 - L.r2 - L.bend * flex, k)
	if L.foot >= 0:
		_e[L.foot].x = lerpf(_e[L.foot].x, 0.0, k)


## 팔 두 마디(윗팔 a, 아래팔 f)를 가리킬 방향으로 맞춘다 (몸통 기준: x 오른쪽, y 위, z 뒤). 쉬는 자세의 팔 방향에서 가장 짧게 도는 회전이라 어깨 살이 덜 꼬인다
func _arm_pose(a: int, f: int, up_dir: Vector3, fore_dir: Vector3, k: float) -> void:
	if k <= 0.0:
		return
	var d := _rest_local[f].normalized()
	var qt := Quaternion(d, up_dir.normalized())
	_q[a] = _rot(a).slerp(qt, k)
	_q[f] = _rot(f).slerp(Quaternion(d, qt.inverse() * fore_dir.normalized()), k)


## 다리 풀이: 걸음 박자에 따라 발 자리를 정하고, 두 마디 다리를 그 자리에 닿게 꺾는다
## st = 앞발을 들고 일어선 정도 (코끼리)
func _legs_ik(dy: float, st: float) -> void:
	var cyc := _cyc
	var run := _run
	_dy = dy
	_st = st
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
		if st > 0.0 and i < 2:
			fy += 0.9 * st
			fz -= 0.5 * st
			sw = maxf(sw, st)
		var fx := 0.0
		if not _skid.is_empty(): # 드리프트: 발을 미끄러지는 쪽으로 멀리 짚는다
			var k: float = _skid.k
			fx = _skid.at[i].x * k
			fz = lerpf(fz, _skid.at[i].y, k)
			fy *= 1.0 - k
			sw *= 1.0 - k
		var rv: Vector3 = b0 * (L.R - o0)
		var rd: Vector3 = b0i * Vector3(L.R.x + fx - o0.x - rv.x, L.E.y + fy - o0.y - dy - rv.y, (gait.tz[fi] if gait.has("tz") else L.E.z) + fz - o0.z - rv.z)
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
		var a1 := 0.0
		var a2 := 0.0
		var solves := 3 if L.has("sole") else 1
		for it in solves:
			var d := minf(Vector2(ty, tz).length(), L.L1 + L.L2 - 0.004)
			var phi := atan2(-tz, -ty)
			var al := acos(clampf((L.L1 * L.L1 + d * d - L.L2 * L.L2) / (2.0 * L.L1 * d), -1.0, 1.0))
			var ga := acos(clampf((L.L1 * L.L1 + L.L2 * L.L2 - d * d) / (2.0 * L.L1 * L.L2), -1.0, 1.0))
			a1 = phi + L.bend * al - L.r1
			a2 = phi + L.bend * (al - (PI - ga)) - L.r2
			if solves > 1:
				var sn := sin(a2 + bp)
				ty = rd.y + maxf(maxf(L.sole.x * sn, L.sole.y * sn), 0.0) * (1.0 - sw)
		_e[L.root] = Vector3(a1, 0.0, lz)
		_e[L.mid].x = a2 - a1
		if L.foot >= 0:
			_e[L.foot] = Vector3((tip - a2 - bp) * (1.0 - sw) - gait.curl[fi] * sw, 0.0, -(bz + lz) * (1.0 - sw))
