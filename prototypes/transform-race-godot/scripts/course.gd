# PROTOTYPE - NOT FOR PRODUCTION
# 코스 모양. 브라우저판 main.js 의 "코스 모양"과 maps.js 의 숲길을 숫자 그대로 옮겼다.
#
# 자리는 두 가지로 말한다:
#   s = 코스를 따라 달린 거리(m), u = 길 가운데에서 좌우로 벗어난 거리(m, + 오른쪽)   게임 규칙은 대부분 이것으로 계산한다
#   P(s, u, 높이) = 지도 위의 실제 자리. 머리 방향 h 가 보는 쪽은 (sin h, 0, -cos h)
# 숲길은 2026-12-27 에 진짜로 닫힌 지도가 되었다 (전에는 곧은 길을 원으로 말았다). 그래서 U자로 되돌아오는 굽이도 그릴 수 있다.
extends Node

const LAP := 1180.0
const LAPS := 3
const LENGTH := LAP * LAPS
const RIDGE_HALF_W := 5.6
## 길 목록: L [길이 m], C [도는 각(+ 오른쪽), 반지름 m]. 각을 모두 더하면 360. 굽이마다 종류가 다르다:
## 1 직각  2 S자  3 U자 (160도)  4 깊게 파고드는 큰 굽이  5 직각  6 점점 조이는 굽이  7 얕은 굽이  8 끝까지 밟고 도는 굽이 (갈림길)
const SEGS := [["L", 70.086], ["C", 90.0, 22.0], ["L", 116.102], ["C", -55.0, 28.0], ["L", 8.0], ["C", 55.0, 32.0], ["L", 30.102], ["C", 160.0, 25.0], ["L", 100.456], ["C", -130.0, 45.0], ["L", 100.207],
	["C", 80.0, 21.0], ["L", 92.465], ["C", 60.0, 45.0], ["C", 80.0, 24.0], ["L", 70.148], ["C", -70.0, 30.0], ["L", 14.0], ["C", 90.0, 66.0], ["L", 64.086]]
## 길 반폭: [자리 m, 반폭 m]. 사이는 부드럽게 잇는다
const WIDTH := [[0.0, 9.0], [49.1, 8.5], [70.1, 8.0], [104.6, 9.5], [139.5, 9.0], [203.3, 9.0], [220.7, 7.0], [286.3, 8.0], [316.4, 8.0], [386.3, 9.5], [446.5, 7.5], [507.1, 7.5], [588.8, 9.0], [659.0, 9.0],
	[689.0, 7.0], [718.3, 8.5], [746.1, 7.0], [810.8, 7.0], [832.0, 8.5], [857.9, 8.0], [891.4, 9.5], [947.6, 9.0], [961.6, 7.5], [998.2, 9.5], [1012.2, 10.0], [1138.3, 10.0], [1180.0, 9.0]]
const RIDGES := [[718.3, 816.5]] # 절벽길: 여기서는 떨어질 수 있다
const CANYONS := [[386.3, 499.0]] # 소 떼가 마주 오는 협곡
const DRIFT_R := 50.0 # 이보다 좁은 굽이가 드리프트해야 도는 굽이
const BLOCK := [961.6, 1145.9] # 갈림길과 그 앞뒤에는 발판과 장애물을 따로 놓지 않는다
const LANDMARK := {s = 1160.0, u = 55.0, size = 4.0} # 어디서나 보이는 큰 나무

## 구간마다 다른 땅. ground = 땅 색, k = 그 색의 세기, road / road_k = 길 색과 세기, tree bush rock grass = 나무 덤불 바위 풀이 살아남는 비율, red = 붉은 바위의 비율, flower = 꽃밭
const FOREST := {ground = 0x5fa644, k = 0.0, tree = 1.0, bush = 1.0, rock = 0.25, grass = 1.0, red = 0.0, road = 0xcfa472, road_k = 0.0, rock_a = 0xa4a8c8, rock_b = 0x6a6c9c, flower = 0.0}
const CANYON := {ground = 0xd09a5e, k = 0.95, tree = 0.1, bush = 0.1, rock = 1.0, grass = 0.03, red = 0.9, road = 0xdc9a68, road_k = 0.55, rock_a = 0xcf7a4e, rock_b = 0x8c4636, flower = 0.0}
const CLIFF := {ground = 0xc2b06e, k = 0.75, tree = 0.05, bush = 0.2, rock = 0.7, grass = 0.35, red = 0.4, road = 0xe0c48e, road_k = 0.6, rock_a = 0xb99a7c, rock_b = 0x7d6a64, flower = 0.0}
const MEADOW := {ground = 0xa6d84e, k = 0.8, tree = 0.16, bush = 0.3, rock = 0.12, grass = 1.0, red = 0.0, road = 0xe2bd7c, road_k = 0.5, rock_a = 0xa4a8c8, rock_b = 0x6a6c9c, flower = 1.0}
const ZONES := [[354.8, CANYON], [706.6, CLIFF], [824.9, MEADOW], [1128.7, FOREST]] # 이 자리의 앞뒤 14 m 에서 다음 땅으로 바뀐다
const ZONE_BLEND := 14.0

## 굽이마다 {a, b = 시작과 끝 m, sg = 도는 쪽(+ 오른쪽), R = 반지름, deg = 도는 각}
var corners: Array[Dictionary] = []

const Q := 4 # 표 간격 0.25 m
const N := int(LAP) * Q
var _k := PackedFloat64Array() # 굽은 정도
var _t := PackedFloat64Array() # 길이 향하는 방향 (0 에서 시작해 한 바퀴에 TAU)
var _x := PackedFloat64Array()
var _z := PackedFloat64Array()
var _zones: Array[Dictionary] = [] # 1 m 마다


func _ready() -> void:
	_build_guide()
	_build_zones()


func _build_guide() -> void:
	var k0 := PackedFloat64Array()
	k0.resize(N)
	var s := 0.0
	for g in SEGS:
		if g[0] == "L":
			s += g[1]
			continue
		var sg := signf(g[1])
		var ln: float = absf(g[1]) * PI / 180.0 * g[2]
		corners.append({a = s, b = s + ln, sg = sg, R = g[2], deg = absf(g[1])})
		for i in range(roundi(s * Q), roundi((s + ln) * Q)):
			k0[i % N] = sg / g[2]
		s += ln
	# 굽이가 시작하고 끝나는 자리를 앞뒤 3.5 m 로 부드럽게 잇는다
	const W := 14
	var sum := 0.0
	_k.resize(N)
	for i in N:
		var v := 0.0
		for j in range(-W, W + 1):
			v += k0[posmod(i + j, N)]
		_k[i] = v / (2 * W + 1)
		sum += _k[i] / Q
	for i in N: # 한 바퀴를 돌면 정확히 제 방향으로 돌아오게
		_k[i] *= signf(sum) * TAU / sum
	_t.resize(N + 1)
	_x.resize(N + 1)
	_z.resize(N + 1)
	for i in N:
		var a := _t[i] + _k[i] / Q / 2.0
		_t[i + 1] = _t[i] + _k[i] / Q
		_x[i + 1] = _x[i] + sin(a) / Q
		_z[i + 1] = _z[i] - cos(a) / Q
	var gx := _x[N]
	var gz := _z[N]
	for i in N + 1: # 끝이 처음과 딱 만나게 남은 틈을 고르게 나눈다
		_x[i] -= gx * i / N
		_z[i] -= gz * i / N


func _build_zones() -> void:
	var stops := [[-99.0, FOREST]]
	var now: Dictionary = FOREST
	for q in ZONES:
		stops.append([q[0] - ZONE_BLEND, now])
		stops.append([q[0] + ZONE_BLEND, q[1]])
		now = q[1]
	stops.append([9999.0, now])
	for m in int(LAP) + 1:
		var i := 0
		while stops[i + 1][0] <= m:
			i += 1
		var t := clampf((m - stops[i][0]) / (stops[i + 1][0] - stops[i][0]), 0.0, 1.0)
		var z := {}
		for key in FOREST:
			var a = stops[i][1][key]
			var b = stops[i + 1][1][key]
			z[key] = _mix_hex(a, b, t) if a is int else lerpf(a, b, t)
		_zones.append(z)


static func _mix_hex(a: int, b: int, t: float) -> Color:
	var v := 0
	for q in [16, 8, 0]:
		v |= roundi(lerpf((a >> q) & 255, (b >> q) & 255, t)) << q
	return Geo.lin(v)


## 그 자리의 땅 (색은 선형 값)
func zone(s: float) -> Dictionary:
	return _zones[int(lap_s(s))]


# ───────── 도구 ─────────

static func sm(t: float) -> float:
	t = clampf(t, 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)


static func hash2(i: float, j: float) -> float:
	var v := sin(i * 127.1 + j * 311.7) * 43758.5453
	return v - floor(v)


static func n2(x: float, y: float) -> float:
	var i := floorf(x)
	var j := floorf(y)
	var fx := sm(x - i)
	return lerpf(lerpf(hash2(i, j), hash2(i + 1.0, j), fx), lerpf(hash2(i, j + 1.0), hash2(i + 1.0, j + 1.0), fx), sm(y - j))


## 한 바퀴마다 되풀이되는 무늬
static func n2w(x: float, y: float, px: float, ox: float = 0.0) -> float:
	var i := floorf(x)
	var j := floorf(y)
	var fx := sm(x - i)
	var fy := sm(y - j)
	var i0 := fposmod(i, px) + ox
	var i1 := fposmod(i + 1.0, px) + ox
	return lerpf(lerpf(hash2(i0, j), hash2(i1, j), fx), lerpf(hash2(i0, j + 1.0), hash2(i1, j + 1.0), fx), fy)


# ───────── 길 ─────────

func lap_s(s: float) -> float:
	return fposmod(s, LAP)


func _at(table: PackedFloat64Array, m: float) -> float:
	var f := m * Q
	var i := mini(N - 1, int(f))
	return table[i] + (table[i + 1] - table[i]) * (f - i)


## 길이 향하는 방향 (라디안, 앞이 0, + 오른쪽). 선수의 머리 방향 head 와 같은 기준이다
func road_a(s: float) -> float:
	return wrapf(_at(_t, lap_s(s)), -PI, PI)


## 굽은 정도 (+는 오른쪽으로 굽음)
func kappa(s: float) -> float:
	return _k[int(lap_s(s) * Q) % N]


## s 가 들어 있는 굽이 (앞뒤 pad m 까지). 없으면 빈 것
func corner_at(s: float, pad: float = 0.0) -> Dictionary:
	var m := lap_s(s)
	for c in corners:
		if m > c.a - pad and m < c.b + pad:
			return c
	return {}


## 드리프트해야 도는 굽이와 그 앞뒤 pad m 인가: 여기에는 장애물도 발판도 놓지 않는다
func bendy(s: float, pad: float = 0.0) -> bool:
	var c := corner_at(s, pad)
	return not c.is_empty() and c.R < DRIFT_R


## 발판과 장애물을 따로 놓지 않는 구간인가
func blocked(s: float) -> bool:
	var m := lap_s(s)
	return m > BLOCK[0] and m < BLOCK[1]


## 길 가운데의 높이
func hy(s: float) -> float:
	return 10.0 * sin(TAU * s / LAP) + 4.0 * sin(TAU * 2.0 * s / LAP + 2.0)


func _span(s: float, spans: Array) -> float:
	s = lap_s(s)
	var r := 0.0
	for sp in spans:
		r = maxf(r, sm((s - sp[0]) / 25.0) * sm((sp[1] - s) / 25.0))
	return r


func ridge(s: float) -> float:
	return _span(s, RIDGES)


func canyon(s: float) -> float:
	return _span(s, CANYONS)


func half_w(s: float) -> float:
	var m := lap_s(s)
	var i := 0
	while i < WIDTH.size() - 1 and WIDTH[i + 1][0] <= m:
		i += 1
	var w: float = WIDTH[i][1]
	if i < WIDTH.size() - 1:
		w = lerpf(w, WIDTH[i + 1][1], sm((m - WIDTH[i][0]) / (WIDTH[i + 1][0] - WIDTH[i][0])))
	return lerpf(w, RIDGE_HALF_W, ridge(s))


## 길 가운데에서 u 만큼 벗어난 줄에서 코스 1 m 가 실제로 몇 m 인가: 굽이 안쪽은 짧고 바깥쪽은 길다
func per_m(s: float, u: float) -> float:
	return maxf(0.35, 1.0 - kappa(s) * u)


## 지도 위의 자리
func P(s: float, u: float, y: float) -> Vector3:
	var m := lap_s(s)
	var a := _at(_t, m)
	return Vector3(_at(_x, m) + u * cos(a), y, _at(_z, m) + u * sin(a))


## 지도 위의 자리를 (s, u) 로 바꾼다. s 근처에서 찾는다
func su_at(p: Vector3, s: float) -> Vector2:
	var u := 0.0
	for i in 4:
		var m := lap_s(s)
		var a := _at(_t, m)
		var dx := p.x - _at(_x, m)
		var dz := p.z - _at(_z, m)
		u = dx * cos(a) + dz * sin(a)
		s += clampf((dx * sin(a) - dz * cos(a)) / maxf(0.4, 1.0 - kappa(s) * u), -8.0, 8.0)
	return Vector2(s, u)


## p 에 놓고 y 축으로 yaw 만큼 돌린 변환. 길을 따라 세우려면 yaw = -road_a(s)
static func place(p: Vector3, yaw: float, tilt_x: float = 0.0, tilt_z: float = 0.0, scl: Vector3 = Vector3.ONE) -> Transform3D:
	return Transform3D(Basis.from_euler(Vector3(tilt_x, yaw, tilt_z), EULER_ORDER_XYZ).scaled_local(scl), p)


# ───────── 땅의 높이 ─────────
# 길과 길 사이의 땅은 가까운 길일수록 크게 쳐서 높이와 성격(절벽, 협곡)을 섞는다. 그래서 이웃한 두 길에서 만든 땅이 가운데에서 만난다.
# 길 밖의 높이는 계산이 무거워서, 게임 중에는 1 m 간격으로 한 번 잰 값을 다시 쓴다 (_soft).

const LAND_STEP := 4.0
const LIM_MAX := 262.0
var plain := 0.0 # 코스에서 먼 들판의 높이
var middle := Vector3.ZERO # 코스 한가운데 (높이는 들판보다 조금 아래)
var _land_at := PackedVector2Array()
var _land := PackedVector4Array() # 길 높이, 절벽, 협곡, 반폭
var _lims: Array[PackedFloat32Array] = [] # 왼쪽, 오른쪽으로 땅을 어디까지 깔 수 있나
var _soft := {}


## 길 밖의 땅에 쓰는 표. 화면이 있을 때만 필요해서 처음 쓸 때 만든다
func prepare_land() -> void:
	if not _land.is_empty():
		return
	var lo := Vector2(INF, INF)
	var hi := -lo
	plain = INF
	for i in roundi(LAP / LAND_STEP):
		var m := i * LAND_STEP
		var p := P(m, 0.0, 0.0)
		var at := Vector2(p.x, p.z)
		lo = lo.min(at)
		hi = hi.max(at)
		_land_at.append(at)
		_land.append(Vector4(hy(m), ridge(m), canyon(m), half_w(m)))
		plain = minf(plain, hy(m) - 17.0 * ridge(m))
	plain -= 1.0
	middle = Vector3((lo.x + hi.x) / 2.0, plain - 0.4, (lo.y + hi.y) / 2.0)
	for side in [-1.0, 1.0]:
		var out := PackedFloat32Array()
		for i in _land.size():
			out.append(_find_lim(i * LAND_STEP, side))
		_lims.append(out)


## 굽이 안쪽이나 이웃한 길 쪽으로 땅을 깔 수 있는 거리: 다른 길이 더 가까워지는 데까지
func _find_lim(s: float, side: float) -> float:
	var k := kappa(s) * side
	var inner := 0.97 / k if k > 0.002 else 1e9
	var t := half_w(s) + 1.0
	while t < LIM_MAX and t < inner:
		var p := P(s, side * t, 0.0)
		var at := Vector2(p.x, p.z)
		var near := INF
		for q in _land_at:
			near = minf(near, q.distance_squared_to(at))
		near = sqrt(near)
		if near < t - 0.3:
			break
		t += maxf(1.0, floorf((near - t + 0.3) / 2.0)) # 이만큼은 가도 다른 길이 더 가까워질 수 없다
	return minf(t, minf(inner, LIM_MAX))


func side_lim(s: float, u: float) -> float:
	var f := lap_s(s) / LAND_STEP
	var i := int(f)
	var t := _lims[0 if u < 0.0 else 1]
	return lerpf(t[i % t.size()], t[(i + 1) % t.size()], f - i)


## 땅의 높이
func ground_h(s: float, u: float) -> float:
	var a := absf(u)
	var w := half_w(s)
	if a <= w:
		return hy(s) + (1.0 - ridge(s)) * 0.35 * sm((a - (w - 1.5)) / 1.5)
	prepare_land()
	var m := lap_s(s)
	var i := floorf(m)
	var j := floorf(u)
	return lerpf(lerpf(_node(i, j), _node(i + 1.0, j), m - i), lerpf(_node(i, j + 1.0), _node(i + 1.0, j + 1.0), m - i), u - j)


func _node(i: float, j: float) -> float:
	var key := Vector2i(int(i) % int(LAP), int(j))
	if not _soft.has(key):
		_soft[key] = exact_h(key.x, j)
	return _soft[key]


## 여러 자리(s, u)의 정확한 높이를 한꺼번에 (지형과 풍경을 만들 때)
func heights(at: PackedVector2Array) -> PackedFloat32Array:
	prepare_land()
	const PART := 256
	var parts: Array[PackedFloat32Array] = []
	parts.resize(ceili(at.size() / float(PART)))
	var job := func(n: int) -> void:
		var out := PackedFloat32Array()
		for i in range(n * PART, mini((n + 1) * PART, at.size())):
			out.append(exact_h(at[i].x, at[i].y))
		parts[n] = out
	WorkerThreadPool.wait_for_group_task_completion(WorkerThreadPool.add_group_task(job, parts.size(), -1, true))
	var all := PackedFloat32Array()
	for q in parts:
		all.append_array(q)
	return all


func exact_h(s: float, u: float) -> float:
	var base := hy(s)
	var a := absf(u)
	var w := half_w(s)
	var r := ridge(s)
	if a <= w:
		return base + (1.0 - r) * 0.35 * sm((a - (w - 1.5)) / 1.5)
	var p := P(s, u, 0.0)
	var at := Vector2(p.x, p.z)
	var sum := 0.0
	var L := Vector4.ZERO
	for i in _land.size():
		var d2 := _land_at[i].distance_squared_to(at) + 9.0
		var q := 1.0 / (d2 * d2)
		sum += q
		L += _land[i] * q
	L /= sum
	var n := sm((a - w) / 12.0)
	base = lerpf(base, L.x, n)
	r = lerpf(r, L.y, n)
	var cn := lerpf(canyon(s), L.z, n)
	var d := maxf(0.0, a - lerpf(w, L.w, n))
	var far := minf(1.0, d / 25.0)
	var nz := n2(p.x * 0.028 + 90.0, p.z * 0.028 + 40.0)
	var hill := 0.35 + nz * 9.0 * far + d * 0.03
	var wall := 0.35 + 13.0 * sm(d / 5.0) + nz * 5.0 * far # 협곡: 길 양옆이 바위벽으로 솟는다
	var cliff := -14.0 * sm(d / 4.5) + nz * 3.0 * far
	return lerpf(base + lerpf(lerpf(hill, wall, cn), cliff, r), plain, sm((d - 120.0) / 110.0))
