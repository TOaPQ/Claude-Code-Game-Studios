# PROTOTYPE - NOT FOR PRODUCTION
# 코스 모양. 브라우저판 main.js 의 "코스 모양" 부분을 숫자 그대로 옮겼다.
#
# 게임 계산은 브라우저판과 똑같이 곧게 뻗은 좌표에서 한다:
#   s = 코스를 따라 달린 거리(m), u = 길 가운데에서 좌우로 벗어난 거리(m)
#   곧은 좌표의 점 = (cx(s) + u, 높이, -s)
# 브라우저판은 그리는 순간에만 셰이더로 화면을 고리 모양으로 말았다. Godot 판은 같은 식으로
# 지형과 물체를 처음부터 진짜 고리 위에 놓는다 (warp). 한 바퀴(LAP)가 원 한 바퀴다.
extends Node

const LAP := 1000.0
const LAPS := 3
const LENGTH := LAP * LAPS
const RING_R := LAP / TAU
const HALF_W := 7.0 # 2026-12-27 에 9 에서 좁혔다: 길가가 가까워야 빠르게 느껴지고, 넓으면 드리프트 없이도 굽이를 크게 돌 수 있다
const RIDGE_HALF_W := 5.6
const CXN := 4 # 0.25 m 간격 표

# 맵 값 (숲길). 눈썰매장은 다음 단계에서 MAP 으로 갈아 끼운다.
# 길 (2026-12-27 "길이 드리프트를 쓰기 좋은 길들이 아니야"): 자잘한 혹 대신, 곧은 길 사이에 반지름 22 m 의 큰 굽이를 놓았다.
#   to m = 그 자리까지 지금 방향으로 곧게, c [각도, 반지름] = 그 방향이 될 때까지 둥글게 돈다,
#   x [옆 자리, 각도, 반지름] = 다음 굽이가 끝날 때 옆 자리가 x 가 되도록 곧게 간 다음 돈다 (각도는 앞이 0, 오른쪽이 +)
const PATH_W := 36.0
const PATH_X0 := -18.0
var path: Array = [
	["to", 62], ["c", 50, 22], ["x", PATH_W - _arc_x(22, 50), -50, 22], ["x", _arc_x(22, 50), 50, 22], ["x", PATH_W, 0, 22], # 첫 굽이 무리: 큰 굽이 둘
	["to", 290], ["c", -22, 55], ["c", 22, 55], ["c", 0, 55], # 협곡: 완만하게 흔들리는 길
	["to", 404], ["c", -54, 22], ["x", _arc_x(28, 54), 54, 28], ["x", PATH_W, 0, 22], # 가장 길게 도는 머리핀
	["to", 560], ["c", -16, 70], ["c", 16, 70], ["c", 0, 70], # 능선: 떨어질 수 있으니 완만하게
	["to", 795], ["c", -50, 22], ["x", _arc_x(22, 50), 50, 22], ["x", PATH_W - _arc_x(22, 50), -50, 22], ["x", 0, 0, 22], ["to", 1000], # 마지막 굽이 무리: 큰 굽이 둘을 지나 결승 직선
]
var ridges: Array = [[555.0, 645.0]]
var canyons: Array = [[270.0, 392.0]]
## 굽이마다 {a, b = 시작과 끝 m, sg = 도는 쪽(+ 오른쪽), R = 반지름, deg = 도는 각}
var corners: Array[Dictionary] = []

var _cxt := PackedFloat32Array()


func _ready() -> void:
	_build_table()


## 반지름 R 로 a 도를 돌 때 옆으로 옮겨 가는 거리
static func _arc_x(R: float, a: float) -> float:
	return R * (1.0 - cos(deg_to_rad(a)))


## 굽이 목록에서 길 가운데의 옆 자리를 0.25 m 간격으로 적어 둔다
func _build_table() -> void:
	var n := int(LAP) * CXN
	var slope := PackedFloat32Array() # 옆으로 기우는 정도 (tan)
	slope.resize(n)
	var at := [0.0, 0.0, 0.0] # 지금까지 온 자리 m, 옆 자리, 방향(도)
	var put := func(a: float, b: float, f: Callable) -> void:
		var i := maxi(0, ceili(a * CXN))
		while i < minf(n, b * CXN):
			slope[i] = f.call(float(i) / CXN)
			i += 1
	var line := func(ds: float) -> void:
		var k := tan(deg_to_rad(at[2]))
		put.call(at[0], at[0] + ds, func(_m: float) -> float: return k)
		at[0] += ds
		at[1] += ds * k
	var arc := func(to: float, R: float) -> void:
		var a := deg_to_rad(at[2])
		var b := deg_to_rad(to)
		var sg := signf(to - at[2])
		var ds := absf(R * (sin(b) - sin(a)))
		var s0: float = at[0]
		put.call(s0, s0 + ds, func(m: float) -> float: return tan(asin(clampf(sin(a) + (m - s0) * sg / R, -0.99, 0.99))))
		corners.append({a = s0, b = s0 + ds, sg = sg, R = R, deg = absf(to - at[2])})
		at[0] += ds
		at[1] += sg * R * (cos(a) - cos(b))
		at[2] = to
	for q in path:
		match q[0]:
			"to": line.call(q[1] - at[0])
			"c": arc.call(q[1], q[2])
			"x":
				var dx: float = signf(q[2] - at[2]) * q[3] * (cos(deg_to_rad(at[2])) - cos(deg_to_rad(q[2])))
				line.call((q[1] - dx - at[1]) / tan(deg_to_rad(at[2])))
				arc.call(q[2], q[3])
	# 굽이가 시작하고 끝나는 자리를 앞뒤 2 m 로 부드럽게 잇는다
	var smooth := PackedFloat32Array()
	smooth.resize(n)
	for i in n:
		var v := 0.0
		for j in range(-8, 9):
			v += slope[posmod(i + j, n)]
		smooth[i] = v / 17.0
	_cxt.resize(n + 1)
	_cxt[0] = 0.0
	for i in n:
		_cxt[i + 1] = _cxt[i] + smooth[i] / CXN
	var gap := _cxt[n]
	for i in n + 1:
		_cxt[i] += PATH_X0 - gap * i / n


## s 가 들어 있는 굽이 (앞뒤 pad m 까지). 없으면 빈 것
func corner_at(s: float, pad: float = 0.0) -> Dictionary:
	var m := lap_s(s)
	for c in corners:
		if m > c.a - pad and m < c.b + pad:
			return c
	return {}


## 큰 굽이와 그 앞뒤 pad m 인가: 여기에는 장애물도 발판도 놓지 않는다
func bendy(s: float, pad: float = 0.0) -> bool:
	var c := corner_at(s, pad)
	return not c.is_empty() and c.R < 40.0


static func sm(t: float) -> float:
	t = clampf(t, 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)


static func hash2(i: float, j: float) -> float:
	var v := sin(i * 127.1 + j * 311.7) * 43758.5453
	return v - floor(v)


static func n2w(x: float, y: float, px: float, ox: float = 0.0) -> float:
	var i := floorf(x)
	var j := floorf(y)
	var fx := sm(x - i)
	var fy := sm(y - j)
	var i0 := fposmod(i, px) + ox
	var i1 := fposmod(i + 1.0, px) + ox
	return lerpf(lerpf(hash2(i0, j), hash2(i1, j), fx), lerpf(hash2(i0, j + 1.0), hash2(i1, j + 1.0), fx), fy)


func lap_s(s: float) -> float:
	return fposmod(s, LAP)


func cx(s: float) -> float:
	var f := fposmod(s, LAP) * CXN
	var i := int(f)
	var last := int(LAP) * CXN
	return _cxt[i] + (_cxt[mini(i + 1, last)] - _cxt[i]) * (f - i)


func dcx(s: float) -> float:
	return cx(s + 0.5) - cx(s - 0.5)


## 굽은 정도 (+는 오른쪽으로 굽음)
func kappa(s: float) -> float:
	var d := dcx(s)
	return (dcx(s + 1.0) - dcx(s - 1.0)) / 2.0 / (1.0 + d * d)


func hy(s: float) -> float:
	return 10.0 * sin(TAU * s / LAP) + 4.0 * sin(TAU * 2.0 * s / LAP + 2.0)


func _span(s: float, spans: Array) -> float:
	s = lap_s(s)
	var r := 0.0
	for sp in spans:
		r = maxf(r, sm((s - sp[0]) / 25.0) * sm((sp[1] - s) / 25.0))
	return r


func ridge(s: float) -> float:
	return _span(s, ridges)


func canyon(s: float) -> float:
	return _span(s, canyons)


## 비스듬한 구간은 좌우 폭을 늘려 실제 길 너비를 지킨다
func half_w(s: float) -> float:
	var d := dcx(s)
	return lerpf(HALF_W, RIDGE_HALF_W, ridge(s)) * minf(1.8, sqrt(1.0 + d * d))


func ground_h(s: float, u: float) -> float:
	var base := hy(s)
	var a := absf(u)
	var w := half_w(s)
	var r := ridge(s)
	if a <= w:
		return base + (1.0 - r) * 0.35 * sm((a - (w - 1.5)) / 1.5)
	var d := a - w
	var far := minf(1.0, d / 25.0)
	var nz := n2w(lap_s(s) * 0.02, u * 0.03, LAP * 0.02, 50.0 if u > 0.0 else 0.0)
	var hill := 0.35 + nz * 9.0 * far + d * 0.03
	var cliff := -14.0 * sm(d / 4.5) + nz * 3.0 * far
	var cn := canyon(s)
	var wall := 0.35 + 13.0 * sm(d / 5.0) + nz * 5.0 * far
	return base + lerpf(lerpf(hill, wall, cn), cliff, r)


## 곧은 좌표의 점
func P(s: float, u: float, y: float) -> Vector3:
	return Vector3(cx(s) + u, y, -s)


## 곧은 좌표의 점 (x, y, -s) 을 고리 위의 실제 자리로 옮긴다
func warp(p: Vector3) -> Vector3:
	var a := -p.z * TAU / LAP
	var r := RING_R + p.x
	return Vector3(r * cos(a) - RING_R, p.y, -r * sin(a))


## 그 자리에서 고리가 돌아간 각도 (곧은 좌표의 방향을 y축으로 이만큼 돌리면 실제 방향)
func theta(p: Vector3) -> float:
	return -p.z * TAU / LAP


func warp_dir(p: Vector3, d: Vector3) -> Vector3:
	return d.rotated(Vector3.UP, theta(p))


## 곧은 좌표의 자리와 y 회전을 실제 변환으로
func warp_xform(p: Vector3, yaw: float, tilt_x: float = 0.0, tilt_z: float = 0.0, scl: Vector3 = Vector3.ONE) -> Transform3D:
	var b := Basis.from_euler(Vector3(tilt_x, yaw + theta(p), tilt_z), EULER_ORDER_XYZ).scaled_local(scl)
	return Transform3D(b, warp(p))
