# PROTOTYPE - NOT FOR PRODUCTION
# 화면 글자판. 브라우저판 template.html 의 CSS 와 main.js 의 hud(), drawMini() 를 그대로 옮겼다.
# 자리와 크기는 브라우저판 화면에서 잰 값(CSS px)이고, 창 크기에 따라 z = min(높이/760, 너비/1280) 배로 함께 커지고 줄어든다.
# 글씨는 흰 겉테 + 먹선 + 색 면의 세 겹이다 (-webkit-text-stroke 의 절반이 글자 밖으로 나간다).
class_name Hud
extends CanvasLayer

const HP_ON := false
const INK := Color("2b2433")
const INK2 := Color("17122b")
const YEL := Color("ffc928")
const WHITE := Color.WHITE
const RANK_COLORS := [Color("ffc928"), Color("8fe0ff"), Color("ff9a4d"), Color("ff6b7d")]
const OUTLINE_K := 4.0 # Godot 의 글자 테두리 값 1 은 화면에서 약 0.25px (2026-12-25 브라우저판 화면과 겹쳐 재서 고침)
const MINI := {size = 200.0, range = 52.0, back = 0.68}

var font: Font = preload("res://assets/fonts/Bagel.woff2")
var tex_heart: Texture2D = preload("res://assets/ui/heart.png")
var tex_bolt: Texture2D = preload("res://assets/ui/bolt.png")
var tex_flag: Texture2D = preload("res://assets/ui/flag.png")
var tex_gate: Texture2D = preload("res://assets/ui/gate.png")

var msg_text := ""
var msg_color := Color.WHITE
var pl: Racer
var race: Race
var cam_ang := 0.0
var _seen := {} # 선수 번호 -> [등수, 모습, 줄이 움직인 때, 어느 쪽, 모습이 바뀐 때]
var _pos_was := 0
var _pos_t := -9.0
var _pos_up := false
var z := 1.0
var clock := 0.0

var _canvas: Control
var _mini_mask: Control
var _mini_road: Control


func _ready() -> void:
	_mini_mask = Control.new()
	_mini_mask.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_mini_mask.clip_children = CanvasItem.CLIP_CHILDREN_ONLY
	_mini_mask.draw.connect(_draw_mini_mask)
	add_child(_mini_mask)
	_mini_road = Control.new()
	_mini_road.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_mini_road.draw.connect(_draw_mini_road)
	_mini_mask.add_child(_mini_road)
	_canvas = Control.new()
	_canvas.set_anchors_preset(Control.PRESET_FULL_RECT)
	_canvas.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_canvas.draw.connect(_draw_hud)
	add_child(_canvas)


func show_msg(text: String, color: Color) -> void:
	msg_text = text
	msg_color = color


func hide_msg() -> void:
	msg_text = ""


## 새 판: 순위가 바뀌는 움직임을 처음부터 다시 센다
func reset() -> void:
	_seen.clear()
	_pos_was = 0


static func fmt(sec: float) -> String:
	return "%d:%04.1f" % [int(sec / 60.0), fmod(sec, 60.0)]


func update_hud(rc: Race, p: Racer, ang: float) -> void:
	race = rc
	pl = p
	cam_ang = ang
	if not visible:
		return
	clock += get_process_delta_time()
	var vs := _canvas.get_viewport_rect().size
	z = clampf(minf(vs.y / 760.0, vs.x / 1280.0), 0.42, 1.5)
	var d := 210.0 * z
	_mini_mask.position = Vector2(vs.x - 24.0 * z - d, vs.y - 24.0 * z - d)
	_mini_mask.size = Vector2(d, d)
	_mini_road.size = Vector2(d, d)
	_mini_mask.queue_redraw()
	_mini_road.queue_redraw()
	_canvas.queue_redraw()


# ───────── 글씨 ─────────

## 줄 상자(top, h)의 가운데에 글자를 놓는 브라우저 방식으로 밑줄 높이를 구한다. 값은 모두 실제 px
func _baseline(top: float, h: float, fs: int) -> float:
	var asc := font.get_ascent(fs)
	return top + (h - (asc + font.get_descent(fs))) * 0.5 + asc


func _width(text: String, px: float) -> float:
	return font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, roundi(px * z)).x


## 글자 밖으로 px (CSS) 만큼 나가는 테두리의 Godot 크기 값. 화면에서 재 보니 Godot 의 값 1 이 약 0.5px 이다
func _ol(px: float) -> int:
	return maxi(1, roundi(px * z * OUTLINE_K))


## 세 겹 글씨. x 는 align 에 따라 왼쪽(0), 가운데(1), 오른쪽(2) 끝. stroke 는 CSS 의 text-stroke 두께, halo 는 흰 겉테 두께 (CSS px)
func _text(text: String, x: float, base: float, px: float, align: int, fill: Color, stroke: float, halo: float = 2.0, shadow: bool = true) -> float:
	return ink_text(_canvas, font, text, Vector2(x, base), px, align, fill, stroke, halo, shadow, z)


static func ink_text(ci: CanvasItem, f: Font, text: String, at: Vector2, px: float, align: int, fill: Color, stroke: float, halo: float = 2.0, shadow: bool = true, k: float = 1.0) -> float:
	var fs := roundi(px * k)
	var w := f.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
	var p := at - Vector2(w * 0.5 * align, 0.0)
	var ink := maxi(1, roundi(stroke * 0.5 * k * OUTLINE_K))
	var out := maxi(1, roundi((stroke * 0.5 + halo) * k * OUTLINE_K))
	if shadow:
		ci.draw_string_outline(f, p + Vector2(0, 3.0 * k), text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, out, Color(INK2, 0.3))
	if halo > 0.0:
		ci.draw_string_outline(f, p, text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, out, WHITE)
	ci.draw_string_outline(f, p, text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, ink, INK)
	ci.draw_string(f, p, text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, fill)
	return w


## 아이콘 그림은 24 단위 상자가 192px, 둘레 여백이 32px 이다. size 는 CSS px, c 는 상자 가운데 (실제 px)
func _icon(tex: Texture2D, c: Vector2, size: float) -> void:
	var s := size * z * 256.0 / 192.0
	_canvas.draw_texture_rect(tex, Rect2(c - Vector2(s, s) * 0.5, Vector2(s, s)), false)


func _pill(r: Rect2, color: Color) -> void:
	var sb := StyleBoxFlat.new()
	sb.bg_color = color
	sb.set_corner_radius_all(ceili(r.size.y * 0.5))
	sb.anti_aliasing = true
	_canvas.draw_style_box(sb, r)


# ───────── 그리기 ─────────

func _draw_hud() -> void:
	if pl == null:
		return
	var vs := _canvas.get_viewport_rect().size
	var W := vs.x
	var H := vs.y
	_draw_ranks()
	_draw_time_and_lap(W)
	_draw_pos(H)
	_draw_gauges(W, H)
	# 지도 테두리: 먹선 4 + 흰 테 3 (안쪽은 _mini_mask 가 그린다)
	var mc := _mini_mask.position + _mini_mask.size * 0.5
	var mr := _mini_mask.size.x * 0.5
	_canvas.draw_arc(mc + Vector2(0, 3.0 * z), mr + 3.5 * z, 0.0, TAU, 96, Color(INK2, 0.3), 7.0 * z, true)
	_canvas.draw_arc(mc, mr + 5.5 * z, 0.0, TAU, 96, WHITE, 3.0 * z, true)
	_canvas.draw_arc(mc, mr + 2.0 * z, 0.0, TAU, 96, INK, 4.0 * z, true)
	if msg_text != "":
		# #msg: 가운데 위 30% 지점, -2도 기울임, 68px, 먹선 12
		_canvas.draw_set_transform(Vector2(W * 0.5, H * 0.3), deg_to_rad(-2.0), Vector2.ONE)
		var fs := roundi(68.0 * z)
		_text(msg_text, 0.0, _baseline(-52.2 * z, 104.4 * z, fs), 68.0, 1, msg_color, 12.0)
		_canvas.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


## 왼쪽 위 순위 목록 (#ranks): 등수 순서로 한 줄에 한 명. 내 줄은 크고 노랗다. 순위가 바뀌면 줄이 뛰고, 변신하면 그림이 떨어져 내린다
func _draw_ranks() -> void:
	var top := 18.0
	for r in race.ranked():
		var was: Array = _seen.get_or_add(r.id, [r.rank, r.form, -9.0, 0.0, -9.0])
		if was[0] != r.rank:
			was[3] = 54.0 if r.rank < was[0] else -54.0
			was[0] = r.rank
			was[2] = clock
		if was[1] != r.form:
			was[1] = r.form
			was[4] = clock
		var q: float = (clock - was[2]) / 0.3
		var hop := 0.0
		if q < 1.0: # rowHop 54 -> -8 -> 0, rowSq -54 -> 0
			q = 1.0 - (1.0 - q) * (1.0 - q)
			hop = (lerpf(54.0, -8.0, q / 0.6) if q < 0.6 else lerpf(-8.0, 0.0, (q - 0.6) / 0.4)) if was[3] > 0.0 else -54.0 * (1.0 - q)
		var h := 60.0 if r.me else 50.0
		var y := (top + hop) * z
		var col := YEL if r.me else WHITE
		_text(str(r.rank), 36.0 * z, _baseline(y, h * z, roundi(30.0 * z)), 30.0, 1, col, 7.0)
		var bw := 80.0 if r.me else 66.0
		var drop := Vector3(1.0, 1.0, 0.0) # 가로, 세로 배율과 올라간 높이
		var d: float = (clock - was[4]) / 0.42
		if d < 1.0:
			drop = Vector3(1.0, 1.0, 60.0 * (1.0 - d / 0.43)) if d < 0.43 else Vector3(lerpf(1.25, 1.0, (d - 0.43) / 0.57), lerpf(0.7, 1.0, (d - 0.43) / 0.57), 0.0)
		face(_canvas, r.form, Cfg.RACER_COLORS.find(r.color), Vector2((60.0 + bw * 0.5) * z, y + h * z - drop.z * z), h / 60.0 * z, Vector2(drop.x, drop.y))
		_text(r.name, (72.0 + bw) * z, _baseline(y, h * z, roundi((34.0 if r.me else 28.0) * z)), 34.0 if r.me else 28.0, 0, col, 6.0)
		top += h + 4.0


const FACES := preload("res://assets/ui/faces.png") # 모습(세로) x 색(가로). 한 칸 = 80 x 60 그림 자리 + 둘레 5, 두 배 크기. 먹선과 흰 테까지 그려져 있다 (tools/face_sheet.py)
const FACE_ORDER := ["human", "rhino", "giraffe", "kangaroo", "elephant", "capybara", "goose", "trex"]
## 모습 그림 하나. foot = 발밑 가운데, k = 60px 높이 기준 배율
static func face(ci: CanvasItem, form: String, color: int, foot: Vector2, k: float, stretch: Vector2 = Vector2.ONE) -> void:
	var src := Rect2(maxi(color, 0) * 180.0, FACE_ORDER.find(form) * 140.0, 180.0, 140.0)
	var s := Vector2(90.0, 70.0) * k * stretch
	ci.draw_texture_rect_region(FACES, Rect2(foot - Vector2(s.x * 0.5, s.y - 5.0 * k * stretch.y), s), src)


## 오른쪽 위: 시간, 그 아래 바퀴 수와 결승까지 남은 거리 (#time, #gate)
func _draw_time_and_lap(W: float) -> void:
	var right := W - 24.0 * z
	var t: float = pl.finish_t if pl.finished else race.t
	_text(fmt(t), right, _baseline(4.3 * z, 67.6 * z, roundi(46.0 * z)), 46.0, 2, WHITE, 8.0)
	var lap := mini(Course.LAPS, int(floor(maxf(0.0, pl.s) / Course.LAP)) + 1)
	_flag_row(right, 78.0 * z, str(lap), "/%d" % Course.LAPS, tex_flag)
	if pl.next_gate < race.track.gates.size(): # 다음 변신 관문까지, 다 지났으면 결승까지
		_flag_row(right, 138.8 * z, str(maxi(0, roundi(race.track.gates[pl.next_gate] - pl.s))), "m", tex_gate)
	else:
		_flag_row(right, 138.8 * z, str(maxi(0, roundi(Course.LENGTH - pl.s))), "m", tex_flag)


## 그림 + 큰 숫자 + 작은 노란 글자가 한 밑줄에 놓인 줄
func _flag_row(right: float, top: float, big: String, small: String, icon: Texture2D) -> void:
	var h := 54.9 * z
	var base := _baseline(top, h, roundi(38.0 * z))
	var x := right - _width(small, 24.0)
	_text(small, x, base, 24.0, 0, YEL, 6.0)
	x -= 5.0 * z
	x -= _text(big, x, base, 38.0, 2, WHITE, 8.0)
	x -= 12.0 * z
	_icon(icon, Vector2(x - 17.0 * z, top + h * 0.5), 34.0)


## 왼쪽 아래 큰 등수 (#pos): -7도 기울임, 등수별 색, 먹선 12 + 흰 테 3 + 아래 그림자
func _draw_pos(H: float) -> void:
	if pl.rank != _pos_was:
		_pos_up = pl.rank < _pos_was
		_pos_t = clock if _pos_was > 0 else -9.0
		_pos_was = pl.rank
	var grow := 1.0
	var turn := 0.0
	var q := (clock - _pos_t) / 0.35
	if q < 1.0: # 오르면 크게 나타났다가, 내려가면 작게 나타났다가 제 크기로
		q = 1.0 - (1.0 - q) * (1.0 - q)
		grow = lerpf(1.7 if _pos_up else 0.7, 1.0, q)
		turn = deg_to_rad(8.0) * (1.0 - q) if _pos_up else 0.0
	var num := str(pl.rank)
	var fs := roundi(128.0 * z)
	var mid := Vector2(font.get_string_size(num, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x * 0.5, -57.6 * z)
	_canvas.draw_set_transform_matrix(Transform2D(deg_to_rad(-7.0), Vector2(30.0 * z, H - 26.0 * z)) * Transform2D(turn, Vector2(grow, grow), 0.0, mid) * Transform2D(0.0, -mid))
	var base := _baseline(-115.2 * z, 115.2 * z, fs)
	_canvas.draw_string_outline(font, Vector2(0, base + 7.0 * z), num, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, _ol(9.0), Color(INK2, 0.45))
	var w := _text(num, 0.0, base, 128.0, 0, RANK_COLORS[mini(pl.rank, RANK_COLORS.size()) - 1], 12.0, 3.0, false)
	var fs2 := roundi(54.0 * z)
	var p2 := Vector2(w + 18.0 * z, base - 6.0 * z)
	_canvas.draw_string_outline(font, p2 + Vector2(0, 7.0 * z), "위", HORIZONTAL_ALIGNMENT_LEFT, -1, fs2, _ol(8.0), Color(INK2, 0.45))
	_text("위", p2.x, p2.y, 54.0, 0, WHITE, 10.0, 3.0, false)
	_canvas.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


## 아래 가운데: 체력(위)과 부스터(아래) 막대 (.gauge, #hp, #nitro)
func _draw_gauges(W: float, H: float) -> void:
	# 체력: 다치는 것이 아직 없어서 늘 100 이다
	if HP_ON: # 브라우저판이 2026-12-24 에 체력을 껐다 (CFG.hp.on false): 게이지도 숨긴다
		var hp := Rect2(W * 0.5 + (14.0 - 165.0) * z, H - (64.0 + 36.0) * z, 330.0 * z, 36.0 * z)
		_gauge(hp, 1.0, Color("3fae4f"), 0)
		_icon(tex_heart, Vector2(hp.position.x + (5.0 - 40.0 + 22.0) * z, hp.get_center().y), 44.0)
		_text("100", hp.end.x - 5.0 * z + 16.0 * z, _baseline(hp.position.y, hp.size.y, roundi(34.0 * z)), 34.0, 0, WHITE, 7.0)
	# 부스터: 다섯 칸. 가득 차면 노랗게 바뀌고 들썩인다
	var on := pl.nitro_t > 0.0
	var full := pl.nitro >= 1.0
	var k: float = pl.nitro_t / Cfg.NITRO.time if on else pl.nitro
	var nt := Rect2(W * 0.5 + (-16.0 - 135.0) * z, H - (20.0 + 26.0) * z, 270.0 * z, 26.0 * z)
	var wig := 1.0 + (0.06 * (0.5 - 0.5 * cos(TAU * clock / 0.5)) if full and not on else 0.0)
	var c := nt.get_center()
	_canvas.draw_set_transform(c, 0.0, Vector2(wig, wig))
	nt.position -= c
	_gauge(nt, clampf(k, 0.0, 1.0), Color("ffc928") if on or full else Color("39a8ff"), 5)
	_canvas.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	nt.position += c
	_icon(tex_bolt, Vector2(nt.position.x + (5.0 - 30.0 + 17.0) * z, c.y), 34.0)


## 스티커 모양 막대: 흰 겉테 3, 먹선 5, 보라 바탕, 색 면. cells 가 있으면 칸막이를 넣는다
func _gauge(r: Rect2, k: float, fill: Color, cells: int) -> void:
	_pill(Rect2(r.position + Vector2(-3, 0) * z, r.size + Vector2(6, 6) * z), Color(INK2, 0.3))
	_pill(r.grow(3.0 * z), WHITE)
	_pill(r, INK)
	var inner := r.grow(-5.0 * z)
	_pill(inner, Color("3b3157"))
	if k > 0.0:
		var f := Rect2(inner.position, Vector2(maxf(inner.size.y, inner.size.x * k), inner.size.y))
		_pill(f, fill)
		# 아래쪽 그늘 (inset 0 -6px rgba(23,18,43,.22)): 색 면 안에서 아래 6px 만
		var sh := StyleBoxFlat.new()
		sh.bg_color = Color(INK2, 0.22)
		var rad := ceili(f.size.y * 0.5)
		sh.corner_radius_bottom_left = rad
		sh.corner_radius_bottom_right = rad
		var cut := f.size.y - 6.0 * z
		_canvas.draw_style_box(sh, Rect2(f.position + Vector2(0, cut), Vector2(f.size.x, 6.0 * z)))
	for i in range(1, cells):
		var x := inner.position.x + (inner.size.x + 5.0 * z) * i / cells - 5.0 * z
		_canvas.draw_rect(Rect2(x, inner.position.y, 5.0 * z, inner.size.y), INK)


# ───────── 둥근 지도 (카트라이더식): 내 주변만, 내가 가는 쪽이 항상 위 ─────────

func _draw_mini_mask() -> void:
	var r := _mini_mask.size.x * 0.5
	_mini_mask.draw_circle(Vector2(r, r), r, Color.WHITE, true, -1.0, true) # 동그랗게 오려 내는 틀


func _draw_mini_road() -> void:
	if pl == null:
		return
	var k := _mini_road.size.x / float(MINI.size)
	_mini_road.draw_rect(Rect2(Vector2.ZERO, _mini_road.size), Color(30.0 / 255.0, 24.0 / 255.0, 44.0 / 255.0, 0.5))
	var a := cam_ang
	var sa := sin(a)
	var ca := cos(a)
	var px := Course.cx(pl.s) + pl.u
	var sc: float = (MINI.size * 0.5) / MINI.range
	var o := Vector2(MINI.size * 0.5, MINI.size * MINI.back)
	var rr0 := Course.RING_R
	var m := func(s: float, u: float) -> Vector2:
		var an := TAU * (s - pl.s) / Course.LAP
		var rr := rr0 + Course.cx(s) + u
		var dx := rr * cos(an) - rr0 - px
		var dz := -rr * sin(an)
		return Vector2(o.x + (dx * ca + dz * sa) * sc, o.y - (dx * sa - dz * ca) * sc) * k
	var s0 := maxf(-515.0, pl.s - 150.0)
	var s1 := minf(Course.LENGTH + 60.0, pl.s + 190.0)
	var left := PackedVector2Array()
	var right := PackedVector2Array()
	var s := s0
	while s <= s1:
		var hw := Course.half_w(s)
		left.append(m.call(s, -hw))
		right.append(m.call(s, hw))
		s += 5.0
	var cream := Color("fff7e6")
	for i in left.size() - 1:
		_mini_road.draw_colored_polygon(PackedVector2Array([left[i], left[i + 1], right[i + 1], right[i]]), cream)
	var edge := Color(43.0 / 255.0, 36.0 / 255.0, 51.0 / 255.0, 0.75)
	var loop := left.duplicate()
	for i in range(right.size() - 1, -1, -1):
		loop.append(right[i])
	loop.append(left[0])
	_mini_road.draw_polyline(loop, edge, 2.5 * k, true)
	# 갈림길: 가운데 벽
	if not race.track.gates.is_empty():
		var fk: Dictionary = race.track.fork
		var B := floorf(pl.s / Course.LAP) * Course.LAP
		var wall := PackedVector2Array()
		s = B + fk.a
		while s <= B + fk.b:
			wall.append(m.call(s, 0.0))
			s += 5.0
		_mini_road.draw_polyline(wall, edge, 2.0 * k, true)
	# 변신 관문은 노란 띠, 결승선은 흰 띠
	for gs in race.track.gates:
		_bar(m, gs, s0, s1, YEL, 3.0, k)
	_bar(m, Course.LENGTH, s0, s1, WHITE, 4.0, k)
	for r in race.racers:
		if r != pl:
			var at: Vector2 = m.call(r.s, r.u)
			_mini_road.draw_circle(at, 10.5 * k, INK, true, -1.0, true)
			_mini_road.draw_circle(at, 7.5 * k, Geo.srgb(r.color), true, -1.0, true)
	# 나: 달리는 쪽을 가리키는 화살촉
	_mini_road.draw_set_transform(o * k, (pl.head if pl.use_head else atan(Course.dcx(pl.s))) - a, Vector2(k, k))
	var arrow := PackedVector2Array([Vector2(0, -18), Vector2(13, 13), Vector2(0, 6), Vector2(-13, 13)])
	_mini_road.draw_colored_polygon(PackedVector2Array([arrow[0], arrow[1], arrow[2]]), Geo.srgb(pl.color))
	_mini_road.draw_colored_polygon(PackedVector2Array([arrow[0], arrow[2], arrow[3]]), Geo.srgb(pl.color))
	arrow.append(arrow[0])
	_mini_road.draw_polyline(arrow, WHITE, 2.2, true)
	_mini_road.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


func _bar(m: Callable, s: float, s0: float, s1: float, col: Color, w: float, k: float) -> void:
	if s < s0 or s > s1:
		return
	var hw := Course.half_w(s)
	var p0: Vector2 = m.call(s, -hw)
	var p1: Vector2 = m.call(s, hw)
	_mini_road.draw_line(p0, p1, INK, (w + 2.0) * k, true)
	_mini_road.draw_line(p0, p1, col, w * k, true)
