# PROTOTYPE - NOT FOR PRODUCTION
# 뼈대 모델 한 마리와 그 걸음. 브라우저판의 makeRig / rigLegs / animRigC / FUN 을 그대로 옮겼다.
# - 걸음: 달린 거리로 박자를 정하고, 딛은 발은 몸 속도만큼 뒤로 밀려 땅에 붙어 있고, 두 마디 다리를 그 자리에 닿게 꺾는다.
# - 웃긴 동작(FUN): 몸 비율은 실제대로 두고 그 동물의 진짜 버릇 하나를 크게 부풀린다. 뼈는 돌리기만 하고 늘리지 않는다.
# 뼈 번호는 브라우저판과 같다 (GLB 의 뼈 이름이 "b번호_이름").
class_name Rig
extends Node3D

const RIG_FUN := true
## 뼈 번호는 2026-12-24 에 승인된 실사 기반 모델 것이다 (코뿔소 꼬리 = 뼈 24, 25, 거위 날개 = 뼈 14, 15).
## 꺾이는 쪽은 모델의 선 자세에서 읽고, 다리가 거의 곧을 때만 표의 값을 쓴다.
## chains: 다리마다 [뿌리 뼈, 가운데 관절 뼈, 발 뼈(없으면 -1), 꺾이는 쪽, (있으면) 발끝 앞뒤 자리를 잴 뼈]. gait: stride = 한 걸음 주기에 가는 거리(m), duty = 발이 땅에 붙은 비율, off = 다리별 박자
const RIGC := {
	rhino = {key = "rhinoR", chains = [[9, 10, -1, 1, 11], [13, 14, -1, 1, 15], [17, 18, -1, -1, 19], [21, 22, -1, -1, 23]], gait = {stride = 4.6, duty = 0.42, half = 0.5, drop = 0.03, lift = [0.2, 0.2], curl = [0.0, 0.0], off = [0.5, 0.0, 0.0, 0.5]}, bob = 0.04, bob_n = 2.0, head = [4], nod = 0.05, hit = -0.35},
	capybara = {key = "capybaraR", chains = [[6, 7, -1, 1, 8], [10, 11, -1, 1, 12], [17, 18, -1, -1, 19], [14, 15, -1, -1, 16]], gait = {stride = 3.6, duty = 0.34, half = 0.2, drop = 0.01, lift = [0.1, 0.1], curl = [0.0, 0.0], off = [0.62, 0.52, 0.0, 0.1]}, bob = 0.035, bob_n = 1.0, pitch = 0.07, head = [4], nod = 0.05, hit = -0.3},
	human = {key = "humanR", chains = [[3, 4, 5, 1], [12, 13, 15, 1]], gait = {stride = 4.0, duty = 0.34, half = 0.5, drop = 0.05, lift = [0.34, 0.34], curl = [0.5, 0.5], off = [0.0, 0.5]}, bob = 0.05, bob_n = 2.0, spine = [21], lean = 0.2, arms = [[31, 32, 1.0, 0.5], [55, 56, -1.0, 0.0]], arm_down = 0.72, arm_swing = 0.9, elbow = 1.1, head = [26], nod = 0.04, hit = 0.2},
	trex = {key = "trexR", chains = [[3, 4, 5, 1, 3], [12, 13, 15, 1, 12]], gait = {stride = 9.0, duty = 0.45, half = 1.3, drop = 0.15, lift = [0.9, 0.9], curl = [0.5, 0.5], off = [0.0, 0.5]}, bob = 0.14, bob_n = 2.0, sway = 0.05, spine = [21], lean = 0.05, arms = [[31, 32, -1.0, 0.5], [55, 56, 1.0, 0.0]], arm_down = 0.0, arm_swing = 0.25, elbow = 0.2, head = [26], nod = 0.06, hit = -0.5, tail_b = [78, 79, 80, 81, 82]},
	kangaroo = {key = "kangarooR", chains = [[3, 4, 5, 1], [12, 13, 15, 1]], gait = {stride = 7.5, duty = 0.3, half = 0.55, drop = 0.1, lift = [0.25, 0.25], curl = [0.9, 0.9], off = [0.0, 0.03]}, hop = 0.55, hop_fun = 0.95, spine = [21], lean = 0.3, arms = [[31, 32, -1.0, 0.0], [55, 56, 1.0, 0.0]], arm_down = 0.0, arm_swing = 0.12, elbow = 0.0, head = [26], nod = 0.05, hit = 0.3, tail_b = [78, 79, 80, 81]},
	goose = {key = "gooseR", chains = [[2, 3, 4, 1], [6, 7, 8, 1]], gait = {stride = 3.4, duty = 0.4, half = 0.14, drop = 0.01, lift = [0.1, 0.1], curl = [0.8, 0.8], off = [0.0, 0.5]}, bob = 0.02, bob_n = 2.0, sway = 0.16, neck = [10, 11], head = [12], nod = 0.12, hit = -0.9},
}
## 웃긴 동작일 때만 바뀌는 걸음 값
const FUN_GAIT := {human = {lift = [0.62, 0.62], curl = [0.9, 0.9], half = 0.42}, goose = {stride = 1.7}, kangaroo = {duty = 0.22}}

var form: String
var C: Dictionary
var gait: Dictionary
var skel: Skeleton3D
var mesh_inst: MeshInstance3D
var _bone: PackedInt32Array # 브라우저판 뼈 번호 -> Godot 뼈 번호
var _o: Array[Vector3] = [] # 뼈의 쉬는 자리 (모델 좌표)
var _rest_local: Array[Vector3] = []
var _e: Array[Vector3] = [] # 이번 프레임의 뼈 회전 (x, y, z)
var _q := {} # 회전을 사원수로 직접 준 뼈 (거위 날개)
var _legs: Array = []
var _root_y := 0.0


static func create(form_key: String, world: World, accent: int) -> Rig:
	var rig := Rig.new()
	rig._setup(form_key, world, accent)
	return rig


func _setup(form_key: String, world: World, accent: int) -> void:
	form = form_key
	C = RIGC[form_key]
	gait = (C.gait as Dictionary).duplicate()
	if RIG_FUN and FUN_GAIT.has(form_key):
		gait.merge(FUN_GAIT[form_key], true)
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
		var e_idx: int = ch[4] if ch.size() > 4 else (ch[2] if ch[2] >= 0 else ch[1])
		var E := Vector3(0, 0, _o[e_idx].z)
		var da := _ang(R, Mi) - _ang(R, E)
		var bend: float = signf(da) if absf(da) > 0.03 else float(ch[3])
		_legs.append({root = ch[0], mid = ch[1], foot = ch[2], bend = bend, R = R, E = E, L1 = _len(R, Mi), L2 = _len(Mi, E), r1 = _ang(R, Mi), r2 = _ang(Mi, E)})


func _find(n: Node, cls: String) -> Node:
	if n.is_class(cls):
		return n
	for c in n.get_children():
		var r := _find(c, cls)
		if r:
			return r
	return null


static func _ang(a: Vector3, b: Vector3) -> float:
	return atan2(-(b.z - a.z), -(b.y - a.y))


static func _len(a: Vector3, b: Vector3) -> float:
	return Vector2(b.y - a.y, b.z - a.z).length()


## cyc = 걸음 주기(달린 거리 / 보폭), run = 0..1 달리는 정도, air = 떠 있는지, act = 공격 동작 0..1, t = 시간
func animate(cyc: float, run: float, air: bool, act: float, t: float) -> void:
	for i in _e.size():
		_e[i] = Vector3.ZERO
	_q.clear()
	var w := TAU * cyc
	var u := fposmod(cyc, 1.0)
	var dy: float = -gait.drop * run
	var hop: float = C.get("hop_fun", 0.0) if RIG_FUN and C.has("hop_fun") else C.get("hop", 0.0)
	if hop > 0.0: # 딛을 때 웅크리고, 뜰 때 포물선
		dy += hop * run * (sin(PI * (u - gait.duty) / (1.0 - gait.duty)) if u > gait.duty else -0.25 * sin(PI * u / gait.duty))
	else:
		dy += C.get("bob", 0.0) * run * sin(C.get("bob_n", 1.0) * w + 0.6)
	_e[0] = Vector3(C.pitch * run * sin(w - 0.8) if C.has("pitch") else 0.0, 0.0, C.sway * run * sin(w) if C.has("sway") else 0.0)
	_legs_ik(cyc, run, dy)
	if C.has("spine"):
		for i in C.spine:
			_e[i].x = -C.lean * run - (0.1 * run * sin(w) if C.has("hop") else 0.0)
	if C.has("arms"):
		for a in C.arms:
			var sw := sin(w + a[3] * TAU + PI)
			_e[a[0]] = Vector3(C.arm_swing * sw * run - act * (1.6 if a[2] > 0.0 else 0.0), 0.0, a[2] * C.arm_down)
			_e[a[1]].x = -C.elbow * (0.6 + 0.4 * sw) * minf(1.0, run + 0.3)
	if C.has("wings"):
		for a in C.wings:
			var fl: float = 0.9 + 0.7 * sin(t * 26.0) if air else 0.12 * run * (1.0 + sin(2.0 * w)) + act * 1.1
			_e[a[0]].z = a[2] * fl
			_e[a[1]].z = a[2] * fl * 0.6
	if C.has("neck"):
		for k in C.neck.size():
			_e[C.neck[k]].x = -0.12 * run + C.nod * run * sin(2.0 * w - k * 0.6) + act * C.hit * 0.5
	if C.has("head"):
		for i in C.head:
			_e[i].x = C.nod * run * sin(C.get("bob_n", 1.0) * w - 1.2) + (C.lean * run * 0.8 if C.has("spine") else 0.0) + act * C.hit
	if C.has("tail"):
		for i in C.tail:
			_e[i].y = 0.3 * sin(t * 5.0)
	if RIG_FUN:
		_fun(w, run, t, u)
		if act != 0.0:
			for i in C.head:
				_e[i].x += act * C.hit
		_legs_ik(cyc, run, dy) # 웃긴 동작이 몸통을 기울인 뒤에 다리를 다시 푼다
	# 뼈에 적용
	for i in _e.size():
		skel.set_bone_pose_rotation(_bone[i], _q[i] if _q.has(i) else Basis.from_euler(_e[i], EULER_ORDER_XYZ).get_rotation_quaternion())
	var rp := _rest_local[0]
	skel.set_bone_pose_position(_bone[0], Vector3(rp.x, _root_y + dy, rp.z))


## 다리 풀이: 걸음 박자에 따라 발 자리를 정하고, 두 마디 다리를 그 자리에 닿게 꺾는다
func _legs_ik(cyc: float, run: float, dy: float) -> void:
	# 몸통 뼈가 기운 만큼(끄덕임, 좌우 구르기) 다리 뿌리가 옮겨 가므로, 옮겨 간 자리에서 발 목표까지를 몸통 뼈의 좌표로 푼다
	var b0 := Basis.from_euler(_e[0], EULER_ORDER_XYZ)
	var b0i := b0.inverse()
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
		var rd: Vector3 = b0i * Vector3(L.R.x - o0.x - rv.x, L.E.y + fy - o0.y - dy - rv.y, L.E.z + fz - o0.z - rv.z)
		var ty := rd.y
		var tz := rd.z
		_e[L.root].z = atan2(rd.x, -rd.y)
		var d := minf(Vector2(ty, tz).length(), L.L1 + L.L2 - 0.004)
		var phi := atan2(-tz, -ty)
		var al := acos(clampf((L.L1 * L.L1 + d * d - L.L2 * L.L2) / (2.0 * L.L1 * d), -1.0, 1.0))
		var ga := acos(clampf((L.L1 * L.L1 + L.L2 * L.L2 - d * d) / (2.0 * L.L1 * L.L2), -1.0, 1.0))
		var a1: float = phi + L.bend * al - L.r1
		var a2: float = phi + L.bend * (al - (PI - ga)) - L.r2
		_e[L.root].x = a1
		_e[L.mid].x = a2 - a1
		if L.foot >= 0:
			_e[L.foot].x = -a2 * (1.0 - sw) - gait.curl[fi] * sw


func _fun(w: float, run: float, t: float, u: float) -> void:
	match form:
		"human":
			# 사람: 체육 시간 전력 질주. 쭉 편 팔을 머리 위까지 번갈아 치켜들고 (팔은 다리와 반대로 흔든다), 무릎은 가슴까지, 상체는 뒤로 젖힌다
			for a in C.arms:
				var sw := sin(w + a[3] * TAU + PI)
				_e[a[0]] = Vector3(run * (1.0 + 1.9 * sw), 0.0, a[2] * C.arm_down * (1.0 - 0.6 * run * maxf(0.0, sw)))
				_e[a[1]].x = -0.15 * run
			_e[21].x = 0.22 * run
			_e[26].x = -0.3 * run + 0.12 * run * sin(w * 2.0)
		"rhino":
			# 코뿔소: 머리를 낮추고 들이받는 돌진. 몸이 시소처럼 까딱이고
			_e[0].x = 0.08 * run * sin(w)
			_e[4].x = run * (-0.3 - 0.55 * sin(w + 0.9))
			_e[5].x = run * 0.3 * sin(w + 0.3)
			_e[24] = Vector3(-1.9 * run + 0.25 * sin(w * 2.0), 0.5 * sin(t * 9.0) * run, 0.0)
			_e[25].x = -0.35 * run
			_e[7].x = 0.5 * run * sin(w * 2.0)
		"kangaroo":
			# 캥거루: 스카이콩콩처럼 높이 뛰고, 굵은 꼬리가 다리와 반대로 펌프질한다. 뜬 동안에는 권투 주먹을 번갈아 내지른다
			var air: float = sin(PI * (u - gait.duty) / (1.0 - gait.duty)) if u > gait.duty else 0.0
			var tp := sin(w + 0.4)
			_e[21].x = -(0.55 + 0.15 * tp) * run
			_e[26].x = 0.55 * run
			for j in C.tail_b.size():
				_e[C.tail_b[j]].x = run * (0.28 if j else 0.2) * sin(w + 0.4 - j * 0.5) - (0.0 if j else 0.25 * run)
			var pn := sin(t * 17.0)
			_e[31] = Vector3(run * (0.9 + 0.7 * pn * air), 0, 0)
			_e[55] = Vector3(run * (0.9 - 0.7 * pn * air), 0, 0)
			_e[32].x = -run * (0.9 - 0.8 * maxf(0.0, pn) * air)
			_e[56].x = -run * (0.9 - 0.8 * maxf(0.0, -pn) * air)
		"capybara":
			# 카피바라: 몸은 물 터는 것처럼 좌우로 마구 구르는데 머리와 머리 위 유자는 수평 그대로다
			var rl := 0.42 * run * sin(w * 2.0)
			var pt := 0.12 * run * sin(w - 0.8)
			_e[0] = Vector3(pt, 0, rl)
			_e[4] = Vector3(-pt, 0, -rl)
		"goose":
			# 거위: 화난 거위의 돌진. 목을 낮게 앞으로 쭉 빼고 뒤뚱거린다
			_e[0].z = 0.24 * run * sin(w)
			_e[0].x = -0.25 * run
			_e[10].x = -0.85 * run + 0.06 * sin(2.0 * w)
			_e[11].x = -0.35 * run
			_e[12].x = 0.95 * run + 0.12 * run * sin(t * 22.0)
			_e[13].x = 0.35 * run * (0.5 + 0.5 * sin(t * 22.0))
			# 날개: 몸 옆에 접혀 있다가 달리면 비틀어 눕히고 옆으로 펴서 퍼덕인다
			var k := minf(1.0, run * 2.0)
			var fl := k * (0.1 + 0.6 * sin(w * 2.0))
			for wg in [[14, -1.0], [15, 1.0]]:
				var sd: float = wg[1]
				_q[wg[0]] = Quaternion(Vector3.BACK, sd * fl) * Quaternion(Vector3.UP, sd * 1.4 * k) * Quaternion(Vector3.BACK, -sd * 1.5708 * k)
		"trex":
			# 티라노: 엉덩이가 씰룩이고 꼬리가 채찍처럼 뒤따르며, 쓸모없이 작은 앞발은 혼자 바쁘게 파닥인다
			var yw := 0.2 * run * sin(w)
			_e[0].y = yw
			for j in C.tail_b.size():
				_e[C.tail_b[j]].y = run * (0.3 if j else 0.25) * sin(w - 0.6 - j * 0.55)
				_e[C.tail_b[j]].x = 0.04 * run * sin(2.0 * w - j)
			_e[21].y = -yw * 0.6
			_e[26].y = -yw * 0.9 - 0.12 * run * sin(w)
			var f := sin(t * 24.0)
			_e[31].x = run * (0.5 + 0.6 * f)
			_e[55].x = run * (0.5 - 0.6 * f)
			_e[32].x = -run * (0.4 + 0.4 * f)
			_e[56].x = -run * (0.4 - 0.4 * f)
