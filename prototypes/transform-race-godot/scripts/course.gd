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
const HALF_W := 9.0
const RIDGE_HALF_W := 6.5
const CXN := 4 # 0.25 m 간격 표

# 맵 값 (숲길). 눈썰매장은 다음 단계에서 MAP 으로 갈아 끼운다.
var bumps: Array = [[20, 90, 26], [110, 90, -26], [215, 80, 22], [295, 90, -24], [430, 140, 14], [610, 90, -24], [700, 90, 24], [805, 180, -42]]
var ridges: Array = [[430.0, 570.0]]
var canyons: Array = [[225.0, 375.0]]

var _cxt := PackedFloat32Array()


func _ready() -> void:
	_build_table()


func _build_table() -> void:
	var n := int(LAP) * CXN + 1
	_cxt.resize(n)
	for i in n:
		_cxt[i] = _cx_raw(float(i) / CXN)


func _cx_raw(m: float) -> float:
	var v := 0.0
	for b in bumps:
		var a: float = b[0]
		var l: float = b[1]
		if m > a and m < a + l:
			v += float(b[2]) * (1.0 - cos(TAU * (m - a) / l)) / 2.0
	return v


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
	return lerpf(HALF_W, RIDGE_HALF_W, ridge(s)) * minf(1.4, sqrt(1.0 + d * d))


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
