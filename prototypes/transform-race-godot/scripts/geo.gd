# PROTOTYPE - NOT FOR PRODUCTION
# 각진 로우폴리 덩어리를 만드는 도우미. 브라우저판이 쓰던 three.js 기본 도형과 같은 치수다.
# 삼각형은 바깥에서 볼 때 반시계 방향(three.js 방식)으로 모으고, 메시로 만들 때 Godot 방식(시계 방향)으로 뒤집는다.
class_name Geo
extends RefCounted


## sRGB 16진수 색을 계산용(선형) 색으로
static func lin(hex: int) -> Color:
	return Color(((hex >> 16) & 255) / 255.0, ((hex >> 8) & 255) / 255.0, (hex & 255) / 255.0).srgb_to_linear()


static func srgb(hex: int) -> Color:
	return Color(((hex >> 16) & 255) / 255.0, ((hex >> 8) & 255) / 255.0, (hex & 255) / 255.0)


static func xf(tris: PackedVector3Array, t: Transform3D) -> PackedVector3Array:
	var out := PackedVector3Array()
	out.resize(tris.size())
	for i in tris.size():
		out[i] = t * tris[i]
	return out


## 원기둥 (위 반지름, 아래 반지름, 높이, 옆면 수). 가운데가 원점.
static func cylinder(rt: float, rb: float, h: float, seg: int) -> PackedVector3Array:
	var t := PackedVector3Array()
	for i in seg:
		var a0 := TAU * i / seg
		var a1 := TAU * (i + 1) / seg
		var b0 := Vector3(sin(a0) * rb, -h / 2.0, cos(a0) * rb)
		var b1 := Vector3(sin(a1) * rb, -h / 2.0, cos(a1) * rb)
		var t0 := Vector3(sin(a0) * rt, h / 2.0, cos(a0) * rt)
		var t1 := Vector3(sin(a1) * rt, h / 2.0, cos(a1) * rt)
		if rt > 0.0:
			t.append_array([b0, b1, t1, b0, t1, t0])
			t.append_array([Vector3(0, h / 2.0, 0), t0, t1])
		else:
			t.append_array([b0, b1, Vector3(0, h / 2.0, 0)])
		t.append_array([Vector3(0, -h / 2.0, 0), b1, b0])
	return t


static func cone(r: float, h: float, seg: int) -> PackedVector3Array:
	return cylinder(0.0, r, h, seg)


static func box(w: float, h: float, d: float) -> PackedVector3Array:
	var x := w / 2.0
	var y := h / 2.0
	var z := d / 2.0
	var c := [Vector3(-x, -y, z), Vector3(x, -y, z), Vector3(x, y, z), Vector3(-x, y, z), Vector3(-x, -y, -z), Vector3(x, -y, -z), Vector3(x, y, -z), Vector3(-x, y, -z)]
	var q := [[0, 1, 2, 3], [1, 5, 6, 2], [5, 4, 7, 6], [4, 0, 3, 7], [3, 2, 6, 7], [4, 5, 1, 0]]
	var t := PackedVector3Array()
	for f in q:
		t.append_array([c[f[0]], c[f[1]], c[f[2]], c[f[0]], c[f[2]], c[f[3]]])
	return t


## 정이십면체 (detail 1 이면 면마다 넷으로 쪼개 공에 붙인다)
static func icosa(r: float, detail: int = 0) -> PackedVector3Array:
	var p := (1.0 + sqrt(5.0)) / 2.0
	var v := [Vector3(-1, p, 0), Vector3(1, p, 0), Vector3(-1, -p, 0), Vector3(1, -p, 0), Vector3(0, -1, p), Vector3(0, 1, p), Vector3(0, -1, -p), Vector3(0, 1, -p), Vector3(p, 0, -1), Vector3(p, 0, 1), Vector3(-p, 0, -1), Vector3(-p, 0, 1)]
	var f := [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1]
	var t := PackedVector3Array()
	for i in f:
		t.append(v[i].normalized())
	for _d in detail:
		var n := PackedVector3Array()
		for i in range(0, t.size(), 3):
			var a := t[i]
			var b := t[i + 1]
			var c := t[i + 2]
			var ab := ((a + b) / 2.0).normalized()
			var bc := ((b + c) / 2.0).normalized()
			var ca := ((c + a) / 2.0).normalized()
			n.append_array([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca])
		t = n
	for i in t.size():
		t[i] *= r
	return t


static func octa(r: float) -> PackedVector3Array:
	var v := [Vector3(1, 0, 0), Vector3(-1, 0, 0), Vector3(0, 1, 0), Vector3(0, -1, 0), Vector3(0, 0, 1), Vector3(0, 0, -1)]
	var f := [0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2, 1, 2, 5, 1, 5, 3, 1, 3, 4, 1, 4, 2]
	var t := PackedVector3Array()
	for i in f:
		t.append(v[i] * r)
	return t


## 삼각형 묶음(반시계)과 색으로 메시를 만든다. 법선은 면마다 하나(각진 면).
static func mesh(tris: PackedVector3Array, cols: PackedColorArray = PackedColorArray(), uvs: PackedVector2Array = PackedVector2Array(), normals: PackedVector3Array = PackedVector3Array()) -> ArrayMesh:
	var n := tris.size()
	var v := PackedVector3Array()
	var nm := PackedVector3Array()
	var c := PackedColorArray()
	var uv := PackedVector2Array()
	v.resize(n)
	nm.resize(n)
	if cols.size() == n:
		c.resize(n)
	if uvs.size() == n:
		uv.resize(n)
	for i in range(0, n, 3):
		var fn := (tris[i + 1] - tris[i]).cross(tris[i + 2] - tris[i]).normalized()
		for k in 3:
			var src: int = i + k
			var dst: int = i + [0, 2, 1][k]
			v[dst] = tris[src]
			nm[dst] = normals[src] if normals.size() == n else fn
			if c.size() == n:
				c[dst] = cols[src]
			if uv.size() == n:
				uv[dst] = uvs[src]
	var arr := []
	arr.resize(Mesh.ARRAY_MAX)
	arr[Mesh.ARRAY_VERTEX] = v
	arr[Mesh.ARRAY_NORMAL] = nm
	if c.size() == n:
		arr[Mesh.ARRAY_COLOR] = c
	if uv.size() == n:
		arr[Mesh.ARRAY_TEX_UV] = uv
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
	return m


## 브라우저판과 같은 난수 (mulberry32). 풍경이 같은 자리에 놓인다.
class Rng:
	var a: int

	func _init(seed_value: int) -> void:
		a = seed_value & 0xFFFFFFFF

	func next() -> float:
		a = (a + 0x6d2b79f5) & 0xFFFFFFFF
		var t := ((a ^ (a >> 15)) * (1 | a)) & 0xFFFFFFFF
		t = ((t + (((t ^ (t >> 7)) * (61 | t)) & 0xFFFFFFFF)) & 0xFFFFFFFF) ^ t
		return float((t ^ (t >> 14)) & 0xFFFFFFFF) / 4294967296.0

	func range(lo: float, hi: float) -> float:
		return lo + next() * (hi - lo)
