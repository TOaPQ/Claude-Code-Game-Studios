# PROTOTYPE - NOT FOR PRODUCTION
# 메뉴: 시작(title), 소리 듣기(sound), 대기실(lobby), 잠깐 멈춤(pause), 결과(end).
# 브라우저판 multi.js 의 화면을 그대로 옮긴 것: 상자 없이 먹선 두른 글자만 쓰고, 자리와 크기도 그쪽 CSS 숫자를 쓴다.
# Godot 에만 있는 것: 방 코드가 7글자(컴퓨터끼리 바로 잇느라 주소가 들어 있다), 같은 와이파이의 방 목록, 키 안내, 끝내기.
class_name Menu
extends CanvasLayer

const INK := Hud.INK
const YEL := Hud.YEL
const WHITE := Color.WHITE
const PINK := Color("ffb3a6")
const GREEN := Color("9be36b")
const DIM := Color("d8dbea")
const BOT := Color("b9bccb")
const JOIN_WAIT := 8.0

static var font: Font = preload("res://assets/fonts/Bagel.woff2")

var game: Node
var page := ""
var notice_text := ""
var code_text := ""
var code_edit: LineEdit

var _root: Control
var _body: Control # 지금 화면
var _name_edit: LineEdit
var _parts := {}
var _room: Room = null
var _upnp: Dictionary = {}
var _thread: Thread = null
var _reach := "" # 어디서 들어올 수 있는지
var _join_t := 0.0
var _joining := false # 참가하기를 눌러 코드 칸이 열려 있다
var _pending: Session = null # 들어가는 중인 방
var _z := 1.0


# ───────── 부품 ─────────

## 먹선 두른 글씨. at.y 는 CSS 의 글자 상자 위쪽, align = 왼쪽(0) 가운데(1) 오른쪽(2) 기준점
class Say extends Control:
	var text := ""
	var px := 24.0
	var fill := Color.WHITE
	var stroke := 6.0
	var align := 0
	var gap := 0.0 # 글자 사이

	func _init(text_: String, at: Vector2, px_: float = 24.0, fill_: Color = Color.WHITE, align_: int = 0, stroke_: float = 6.0) -> void:
		text = text_
		position = at
		px = px_
		fill = fill_
		align = align_
		stroke = stroke_
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func put(t: String, c: Color = fill) -> void:
		if t != text or c != fill:
			text = t
			fill = c
			queue_redraw()

	func _draw() -> void:
		Menu.write(self, text, Vector2.ZERO, px, align, fill, stroke, gap)


## 글자 단추: 올리면 노랗고 조금 커진다
class Word extends Button:
	var label := ""
	var px := 46.0
	var fill := Color.WHITE
	var hot := Hud.YEL
	var stroke := 6.0
	var _k := 1.0

	## side: 글자가 붙는 쪽이자 커지는 기준. 왼쪽(0) 가운데(1) 오른쪽(2)
	func _init(text_: String, px_: float = 46.0, fill_: Color = Color.WHITE, side: int = 0, stroke_: float = 6.0) -> void:
		px = px_
		fill = fill_
		stroke = stroke_
		if fill_ == Hud.YEL:
			hot = Color.WHITE
		flat = true
		focus_mode = Control.FOCUS_ALL
		mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		for s in ["normal", "hover", "pressed", "focus", "disabled"]:
			add_theme_stylebox_override(s, StyleBoxEmpty.new())
		set_label(text_)
		pivot_offset = Vector2(size.x * 0.5 * side, size.y * 0.5)

	func set_label(t: String) -> void:
		if label != t:
			label = t
			size = Vector2(Menu.width(t, px) + 12.0, Menu.font.get_height(roundi(px)) + 8.0)
			queue_redraw()

	func _process(dt: float) -> void:
		var want := 1.12 if (is_hovered() or has_focus()) and not disabled else 1.0
		if absf(want - _k) > 0.001:
			_k = lerpf(_k, want, 1.0 - exp(-30.0 * dt))
			scale = Vector2(_k, _k)
			queue_redraw()

	func _draw() -> void:
		Menu.write(self, label, Vector2(6, 4), px, 0, hot if is_hovered() or has_focus() else fill, stroke)


static func width(text: String, px: float, gap: float = 0.0) -> float:
	return font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, roundi(px)).x + gap * text.length()


## 글자 상자의 위쪽 at 에서부터 쓴다. 너비를 돌려준다
static func write(ci: CanvasItem, text: String, at: Vector2, px: float, align: int, fill: Color, stroke: float, gap: float = 0.0) -> float:
	var fs := roundi(px)
	var w := width(text, px, gap)
	var p := Vector2(at.x - w * 0.5 * align, at.y + font.get_ascent(fs))
	var out := maxi(1, roundi(stroke * 0.5 * Hud.OUTLINE_K))
	var x := 0.0
	var bits := [text] if gap == 0.0 else Array(text.split(""))
	for pass_ in 2:
		x = 0.0
		for c: String in bits:
			if pass_ == 0:
				ci.draw_string_outline(font, p + Vector2(x, 0), c, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, out, INK)
			else:
				ci.draw_string(font, p + Vector2(x, 0), c, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, fill)
			x += font.get_string_size(c, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x + gap
	return w


## 대기실의 한 줄: 색 점, 이름, 작은 표시
class Seat extends Control:
	var who := ""
	var color := Color.WHITE
	var fill := Color.WHITE
	var note := ""
	var note_color := Color.WHITE

	func _draw() -> void:
		draw_circle(Vector2(16, 24), 16.0, Hud.INK, true, -1.0, true)
		draw_circle(Vector2(16, 24), 11.0, color, true, -1.0, true)
		var w := Menu.write(self, who, Vector2(46, 24 - Menu.font.get_height(34) * 0.5), 34.0, 0, fill, 6.0)
		Menu.write(self, note, Vector2(60 + w, 24 - Menu.font.get_height(24) * 0.5), 24.0, 0, note_color, 6.0)


# ───────── 뼈대 ─────────

func _ready() -> void:
	_root = Control.new()
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)
	get_viewport().size_changed.connect(_fit)
	_fit()


## 경주 중 글자판과 같은 배율 (CSS 의 zoom: var(--z))
func _fit() -> void:
	var vp := get_viewport().get_visible_rect().size
	_z = minf(vp.y / 760.0, vp.x / 1280.0)
	_root.scale = Vector2(_z, _z)
	_root.size = vp / _z


## 이름표로 단추를 찾는다 (시험용)
func button(label: String) -> Button:
	return _find(_root, label)


func _find(n: Node, label: String) -> Button:
	if n is Word and n.label == label:
		return n
	for c in n.get_children():
		var r := _find(c, label)
		if r:
			return r
	return null


func open(p: String) -> void:
	if _joining:
		_joining = false
		if _room and _pending == null and p != "lobby":
			_room.close()
			_room = null
	page = p
	_parts.clear()
	code_edit = null
	if p != "title":
		notice_text = ""
	if _body:
		_root.remove_child(_body)
		_body.queue_free()
		_body = null
	if p == "":
		return
	_body = Control.new()
	_body.set_anchors_preset(Control.PRESET_FULL_RECT)
	_body.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_body)
	match p:
		"title": _title()
		"sound": _sound()
		"lobby": _lobby()
		"pause": _pause()
		"end": _end()


func notice(text: String) -> void:
	notice_text = text
	if _parts.has("notice"):
		_parts.notice.put(text)


func _add(c: Control, at: Vector2 = Vector2.INF) -> Control:
	if at != Vector2.INF:
		c.position = at
	_body.add_child(c)
	return c


## 화면의 한 점(ax, ay = 0..1)을 원점으로 하는 틀
func _corner(ax: float, ay: float) -> Control:
	var c := Control.new()
	c.anchor_left = ax; c.anchor_right = ax; c.anchor_top = ay; c.anchor_bottom = ay
	c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_add(c)
	return c


## 단추를 놓는다. at 은 CSS 단추 상자의 왼쪽 위 (side 1 이면 가운데, 2 면 오른쪽 위)
func _word(to: Control, label: String, at: Vector2, act: Callable, px: float = 46.0, fill: Color = WHITE, side: int = 0, stroke: float = 6.0) -> Word:
	var b := Word.new(label, px, fill, side, stroke)
	b.position = at - Vector2(b.size.x * 0.5 * side, 0)
	b.pressed.connect(func() -> void:
		game.sfx.press(b.label)
		act.call())
	b.mouse_entered.connect(func() -> void:
		if not b.disabled:
			game.sfx.hover())
	to.add_child(b)
	return b


func _shade(k: float) -> void:
	var c := ColorRect.new()
	c.color = Color(Hud.INK2, k)
	c.set_anchors_preset(Control.PRESET_FULL_RECT)
	c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_add(c)


## 가운데의 알림 한 줄
func _say_line() -> void:
	_parts.notice = Say.new(notice_text, Vector2(0, -20), 34.0, PINK, 1)
	_corner(0.5, 0.46).add_child(_parts.notice)


## 밑줄만 있는 글자 칸
func _edit(to: Control, text: String, at: Vector2, w: float, limit: int, px: int) -> LineEdit:
	var e := LineEdit.new()
	e.text = text
	e.max_length = limit
	e.add_theme_font_override("font", font)
	e.add_theme_font_size_override("font_size", px)
	e.add_theme_color_override("font_color", YEL)
	e.add_theme_color_override("font_outline_color", INK)
	e.add_theme_constant_override("outline_size", roundi(3.0 * Hud.OUTLINE_K))
	e.add_theme_constant_override("minimum_character_width", 0)
	e.add_theme_color_override("caret_color", WHITE)
	e.add_theme_color_override("selection_color", Color(1, 1, 1, 0.25))
	for s in ["normal", "focus"]:
		var sb := StyleBoxFlat.new()
		sb.bg_color = Color(0, 0, 0, 0)
		sb.border_width_bottom = 6
		sb.border_color = WHITE
		sb.content_margin_left = 4
		sb.content_margin_right = 4
		sb.content_margin_bottom = 8
		e.add_theme_stylebox_override(s, sb if s == "normal" else StyleBoxEmpty.new())
	e.size = Vector2(w, font.get_height(px) + 8.0)
	e.position = at
	to.add_child(e)
	return e


# ───────── 시작 ─────────

func _title() -> void:
	_shade(0.45)
	var t := Say.new("변신 달리기", Vector2(70, 46), 64.0, YEL, 0, 10.0)
	t.pivot_offset = Vector2(width("변신 달리기", 64.0), font.get_height(64)) * 0.5
	t.rotation = deg_to_rad(-2.0)
	_add(t)
	var step := font.get_height(46) + 8.0 + 6.0
	_word(_body, "혼자 달리기", Vector2(76, 190), game.start_solo)
	_word(_body, "방 만들기", Vector2(76, 190 + step), host_room)
	_word(_body, "참가하기", Vector2(76, 190 + step * 2.0), _open_join)
	_parts.join = _add(Control.new(), Vector2(76, 190 + step * 3.0))
	_parts.join.mouse_filter = Control.MOUSE_FILTER_IGNORE
	# 이름 (왼쪽 아래)
	var bl := _corner(0.0, 1.0)
	var h := font.get_height(34) + 8.0
	_name_edit = _edit(bl, game.my_name, Vector2(76, -54 - h), 250.0, 8, 34)
	_name_edit.text_changed.connect(func(s: String) -> void:
		if s.strip_edges() != "":
			game.my_name = Session.clean_name(s)
			game.save_settings())
	_name_edit.text_submitted.connect(func(_s: String) -> void: _name_edit.release_focus())
	bl.add_child(Say.new("이름", Vector2(76, -54 - h - font.get_height(26)), 26.0))
	_word(_corner(1.0, 0.0), "끝내기", Vector2(-54, 40), func() -> void: get_tree().quit(), 28.0, WHITE, 2)
	_word(_corner(1.0, 0.0), "소리 듣기", Vector2(-54, 40 + font.get_height(28) + 14.0), func() -> void: open("sound"), 28.0, WHITE, 2)
	_keys()
	_say_line()


## 게임에 쓰는 소리를 하나씩 들어 본다. 음악과 이어지는 소리는 다시 누르면 꺼진다
func _sound() -> void:
	_shade(0.45)
	_word(_body, "돌아가기", Vector2(60, 40), _close_sound, 28.0)
	var w := (_root.size.x - 76.0 - 60.0 - 18.0 * 4.0) / 5.0
	var h := font.get_height(26) + 12.0
	for i in Sfx.LIST.size():
		var b := Word.new(Sfx.LIST[i][1], 26.0)
		b.position = Vector2(76.0 + (i % 5) * (w + 18.0), 120.0 + (i / 5) * h)
		b.pressed.connect(game.sfx.listen.bind(Sfx.LIST[i][0]))
		_body.add_child(b)


func _close_sound() -> void:
	game.sfx.listen_stop()
	open("title")


## 오른쪽 아래 키 안내. 배치 이름을 누르면 바뀐다
func _keys() -> void:
	var box := _corner(1.0, 1.0)
	var rows: Array = game.KEYMAP[game.scheme].keys
	var h := font.get_height(24) + 4.0
	for i in rows.size():
		var y := -54.0 - (rows.size() - i) * h
		box.add_child(Say.new(rows[i][0], Vector2(-300, y), 24.0, YEL, 2, 5.0))
		box.add_child(Say.new(rows[i][1], Vector2(-284, y), 24.0, WHITE, 0, 5.0))
	var x := -284.0
	for k: String in game.KEYMAP:
		var b := _word(box, game.KEYMAP[k].name, Vector2(x - 6.0, -54.0 - rows.size() * h - font.get_height(28) - 20.0), func() -> void:
			game.scheme = k
			game.save_settings()
			_body.remove_child(box)
			box.queue_free()
			_keys(), 28.0, YEL if k == game.scheme else WHITE)
		if k == game.scheme:
			b.hot = YEL
		x += b.size.x + 10.0
	box.add_child(Say.new("키", Vector2(-300, -54.0 - rows.size() * h - font.get_height(28) - 16.0), 28.0, WHITE, 2, 5.0))


# ───────── 방 만들기, 참가하기 ─────────

func host_room() -> void:
	var l := Link.host()
	if l.err != OK:
		notice("방을 만들 수 없어요. 이 PC에 이미 열린 방이 있는지 봐 주세요")
		return
	var s := Session.host_room(l, {name = game.my_name, color = 0, ready = true})
	game.enter_room(s)
	s.changed.connect(_refresh)
	_room = Room.new()
	_room.open()
	code_text = ""
	_reach = ""
	open("lobby")
	if game._bot:
		_set_code("", "")
		return
	_thread = Thread.new()
	_thread.start(func() -> void: _upnp_done.call_deferred(Link.upnp_open()))


## 공유기에 부탁한 결과. 되면 인터넷 주소로, 안 되면 집 안 주소로 코드를 만든다
func _upnp_done(res: Dictionary) -> void:
	if _thread:
		_thread.wait_to_finish()
		_thread = null
	if game.ses == null or not game.ses.is_host:
		_close_port(res)
		return
	_upnp = res
	var ip: String = res.get("ip", "")
	if res.ok and _is_public(ip):
		_set_code(ip, "코드를 아는 사람은 어디서든 들어올 수 있어요")
	else:
		_set_code("", "")


static func _is_public(ip: String) -> bool:
	var p := ip.split(".")
	if p.size() != 4:
		return false
	var a := int(p[0])
	var b := int(p[1])
	return not (a in [0, 10, 127] or (a == 192 and b == 168) or (a == 172 and b >= 16 and b < 32) or (a == 100 and b >= 64 and b < 128) or (a == 169 and b == 254))


func _set_code(ip: String, reach: String) -> void:
	if ip == "":
		var mine := Link.local_addresses()
		ip = mine[0] if not mine.is_empty() else "127.0.0.1"
		reach = "같은 와이파이에서만 들어올 수 있어요"
	code_text = Room.encode(ip)
	_reach = reach
	if game.ses:
		game.ses.set_code(code_text)
	_refresh()


static func _close_port(res: Dictionary) -> void:
	if res.get("ok", false):
		var u: UPNP = res.u
		u.delete_port_mapping(Link.PORT, "UDP")


## 방에서 나왔다: 열어 둔 것을 닫는다
func room_closed() -> void:
	if _room:
		_room.close()
		_room = null
	_pending = null
	if not _upnp.is_empty():
		var res := _upnp
		_upnp = {}
		WorkerThreadPool.add_task(func() -> void: _close_port(res))


## 참가하기: 그 자리에서 코드 칸과 같은 와이파이의 방 목록이 열린다
func _open_join() -> void:
	if _joining:
		code_edit.grab_focus()
		return
	_joining = true
	notice("")
	var box: Control = _parts.join
	box.add_child(Say.new("방 코드", Vector2(0, 2), 26.0))
	code_edit = _edit(box, "", Vector2(0, 2 + font.get_height(26)), 250.0, 21, 46)
	code_edit.text_changed.connect(func(s: String) -> void:
		if s.strip_edges().length() == 7 and Room.decode(s) != "": # 다 적으면 바로 들어간다
			_go_in())
	code_edit.text_submitted.connect(func(_s: String) -> void: _go_in())
	code_edit.grab_focus()
	_word(box, "들어가기", Vector2(262, 14 + font.get_height(26)), _go_in, 28.0)
	box.add_child(Say.new("같은 와이파이에 열린 방", Vector2(470, 2), 26.0))
	_parts.rooms = Control.new()
	_parts.rooms.position = Vector2(464, 6 + font.get_height(26))
	_parts.rooms.mouse_filter = Control.MOUSE_FILTER_IGNORE
	box.add_child(_parts.rooms)
	if _room:
		_room.close()
	_room = Room.new()
	_room.search()
	_show_rooms()


func _show_rooms() -> void:
	var box: Control = _parts.rooms
	for c in box.get_children():
		box.remove_child(c)
		c.queue_free()
	if _room.found.is_empty():
		box.add_child(Say.new("찾는 중이에요", Vector2(6, 4), 24.0, DIM))
		return
	var i := 0
	for ip: String in _room.found:
		if i >= 4:
			break
		var q: Dictionary = _room.found[ip]
		_word(box, "%s의 방  %d명" % [q.name, int(q.players)] + ("  경주 중" if q.racing else ""), Vector2(0, i * 44), func() -> void: _enter(ip), 30.0)
		i += 1


func _go_in() -> void:
	var ip := Room.decode(code_edit.text)
	if ip == "":
		notice("방 코드를 다시 확인해 주세요")
		return
	for k in _room.found: # 같은 와이파이의 방이면 집 안 주소로 들어간다
		if _room.found[k].code == Room.encode(ip):
			ip = k
	_enter(ip)


func _enter(ip: String) -> void:
	if _pending:
		return
	var l := Link.join(ip)
	if l.err != OK:
		notice("그 방에 들어갈 수 없어요")
		return
	var s := Session.join_room(l, {name = game.my_name, color = 0, ready = false})
	_pending = s
	_join_t = JOIN_WAIT
	notice("들어가는 중이에요")
	s.changed.connect(func() -> void:
		if _pending == s: # 방장이 받아 주었다
			_pending = null
			game.enter_room(s)
			open("lobby")
		else:
			_refresh())
	s.closed.connect(func(why: String) -> void:
		if _pending == s:
			_pending = null
			s.leave()
			notice(why))


# ───────── 대기실 ─────────

func _lobby() -> void:
	_shade(0.45)
	_word(_body, "나가기", Vector2(60, 40), func() -> void: game.leave_room(), 28.0)
	var top := _corner(0.5, 0.0)
	top.add_child(Say.new("방 코드", Vector2(0, 34), 30.0, WHITE, 1))
	_parts.code = Say.new("", Vector2(0, 34 + font.get_height(30) - (font.get_height(84) - 84.0) * 0.5), 84.0, YEL, 1, 12.0)
	_parts.code.gap = 6.0
	top.add_child(_parts.code)
	_parts.copy = _word(top, "복사", Vector2(0, 34 + font.get_height(30) + 22.0), func() -> void:
		DisplayServer.clipboard_set(game.ses.code)
		_parts.copy.set_label("복사했어요"), 28.0)
	var list := Control.new()
	list.position = Vector2(-210, 200)
	list.mouse_filter = Control.MOUSE_FILTER_IGNORE
	top.add_child(list)
	_parts.seats = []
	for i in Cfg.MAX_PLAYERS:
		var s := Seat.new()
		s.mouse_filter = Control.MOUSE_FILTER_IGNORE
		s.position = Vector2(0, i * 48)
		list.add_child(s)
		_parts.seats.append(s)
	_parts.count = _corner(0.0, 1.0)
	_parts.go = _corner(0.5, 1.0)
	_parts.kind = _corner(1.0, 1.0)
	_say_line()
	_refresh()


func _refresh() -> void:
	if page != "lobby" or game.ses == null:
		return
	var s: Session = game.ses
	_parts.code.put(s.code if s.code != "" else "...")
	_parts.copy.visible = s.code != ""
	_parts.copy.position.x = width(s.code, 84.0, 6.0) * 0.5 + 24.0
	var roster := []
	for q in s.players:
		var mine: bool = q.id == s.my_id
		var note: String = "방장" if q.id == 1 else ("준비!" if q.ready else "")
		if int(q.get("ms", 0)) > 0:
			note += ("  " if note != "" else "") + "핑 %d" % int(q.ms)
		roster.append([q.name, Geo.srgb(Cfg.RACER_COLORS[q.color]), YEL if mine else WHITE, note, PINK if q.id == 1 else (GREEN if q.ready else DIM)])
	var free := range(Cfg.RACER_COLORS.size()).filter(func(c): return s.players.all(func(q): return q.color != c))
	for i in s.total - s.players.size():
		roster.append([Cfg.AI_NAMES[i], Geo.srgb(Cfg.RACER_COLORS[free[i]]), BOT, "컴퓨터", PINK])
	for i in _parts.seats.size():
		var c: Seat = _parts.seats[i]
		c.visible = i < roster.size()
		if c.visible:
			c.who = roster[i][0]; c.color = roster[i][1]; c.fill = roster[i][2]; c.note = roster[i][3]; c.note_color = roster[i][4]
			c.queue_redraw()
	# 단추들은 달라졌을 때만 다시 만든다 (누르는 중에 사라지지 않게)
	var key := [s.players.size(), s.total, s.me.ready, s.racing, _reach]
	if _parts.get("key") == key:
		return
	_parts.key = key
	for k in ["count", "go", "kind"]:
		for c in _parts[k].get_children():
			_parts[k].remove_child(c)
			c.queue_free()
	var base := -54.0 - font.get_height(50) # 큰 숫자의 윗선. 나머지는 밑선을 맞춘다
	var asc := font.get_ascent(50)
	_parts.count.add_child(Say.new("달리는 수", Vector2(76, base + asc - font.get_ascent(26)), 26.0))
	var x := 76.0 + width("달리는 수", 26.0) + 10.0
	for n in range(maxi(2, s.players.size()) if s.is_host else s.total, (Cfg.MAX_PLAYERS if s.is_host else s.total) + 1):
		if n == s.total:
			_parts.count.add_child(Say.new(str(n), Vector2(x + 7.0, base), 50.0, YEL))
			x += width(str(n), 50.0) + 14.0
		else:
			var b := _word(_parts.count, str(n), Vector2(x + 1.0, base + asc - font.get_ascent(34) - 4.0), func() -> void:
				s.set_total(n)
				_refresh(), 34.0)
			x += b.size.x + 2.0
	var gy := -44.0 - font.get_height(64) - 8.0
	if s.is_host:
		_word(_parts.go, "출발!", Vector2(0, gy), func() -> void: s.start_race(), 64.0, YEL, 1)
	else:
		_word(_parts.go, "준비 취소" if s.me.ready else "준비", Vector2(0, gy), func() -> void:
			s.set_me(game.my_name, s.me.color, not s.me.ready)
			_refresh(), 64.0, YEL, 1)
	var lines := []
	if s.racing and not s.is_host and s.net == null:
		lines = ["지금 경주 중이에요", "다음 판부터 같이 달려요"]
	elif s.is_host and _reach != "":
		lines = [_reach]
	for i in lines.size():
		_parts.kind.add_child(Say.new(lines[i], Vector2(-60, -54.0 - (lines.size() - i) * 30.0), 22.0, DIM, 2, 5.0))


# ───────── 멈춤, 결과 ─────────

func _pause() -> void:
	_shade(0.62)
	var c := _corner(0.5, 0.5)
	var online: bool = game.ses != null
	c.add_child(Say.new("메뉴" if online else "잠깐 멈춤", Vector2(0, -210), 58.0, YEL, 1, 8.0))
	var items := [["계속하기", on_escape]]
	if not online:
		items.append(["다시 시작", game.start_solo])
	items.append(["소리 켜기" if game.muted else "소리 끄기", func() -> void:
		game.set_muted(not game.muted)
		open("pause")])
	items.append(["나가기", game.quit_race])
	for i in items.size():
		_word(c, items[i][0], Vector2(0, -110.0 + i * (font.get_height(46) + 14.0)), items[i][1], 46.0, WHITE, 1)


## 결과 (#end): 어두운 막 위에 제목, 순서와 기록, 내 통계. 아직 달리는 선수의 줄은 들어오는 대로 채워진다
func _end() -> void:
	_shade(0.62)
	var c := _corner(0.5, 0.5)
	var n: int = game.race.racers.size()
	var row := font.get_height(24) + 14.0
	var h1 := font.get_height(58)
	var y := -(h1 + 14.0 + row * n + 14.0 + 48.0 + 18.0 + font.get_height(26) + 20.0) * 0.5
	_parts.rank = Say.new("", Vector2(0, y), 58.0, YEL, 1, 8.0)
	c.add_child(_parts.rank)
	y += h1 + 14.0
	_parts.rows = []
	for i in n:
		var d := Seat.new()
		d.mouse_filter = Control.MOUSE_FILTER_IGNORE
		d.position = Vector2(-200, y + row * 0.5 - 24.0 * 0.62)
		d.scale = Vector2(0.62, 0.62)
		var a := Say.new("", Vector2(-172, y + 7.0), 24.0, WHITE, 0, 4.0)
		var b := Say.new("", Vector2(200, y + 7.0), 24.0, WHITE, 2, 4.0)
		for q in [d, a, b]:
			c.add_child(q)
		_parts.rows.append([d, a, b])
		y += row
	y += 14.0
	_parts.stats = [Say.new("", Vector2(0, y), 16.0, WHITE, 1, 3.0), Say.new("", Vector2(0, y + 24.0), 16.0, WHITE, 1, 3.0)]
	for q in _parts.stats:
		c.add_child(q)
	y += 48.0 + 18.0
	var wa := width("한 판 더", 26.0) + 12.0
	var wb := width("나가기", 26.0) + 12.0
	var x := -(wa + 26.0 + wb) * 0.5
	_word(c, "한 판 더", Vector2(x, y), game.again, 26.0, YEL, 0, 5.0)
	_word(c, "나가기", Vector2(x + wa + 26.0, y), game.quit_race, 26.0, WHITE, 0, 5.0)
	_fill_end()


func _fill_end() -> void:
	var race: Race = game.race
	var me := race.me
	_parts.rank.put("1위!" if me.rank == 1 else "%d위" % me.rank)
	var order := race.ranked()
	for i in order.size():
		var r: Racer = order[i]
		var w: Array = _parts.rows[i]
		if w[0].color != Geo.srgb(r.color):
			w[0].color = Geo.srgb(r.color)
			w[0].queue_redraw()
		w[1].put("%d위 %s" % [r.rank, r.name], YEL if r.me else WHITE)
		w[2].put(Hud.fmt(r.finish_t) if r.finished else "달리는 중")
	var s := me.stats
	_parts.stats[0].put("맞힌 공격 %d번 · 맞은 횟수 %d번 · 떨어짐 %d번 · 부순 장애물 %d개" % [s.landed, s.hits, me.falls, s.crushed])
	_parts.stats[1].put("가속 발판 %d번 · 소에 치임 %d번 · 부스터 %d번" % [s.boosts, s.cow_hits, s.nitros])


# ───────── 매 프레임 ─────────

func on_escape() -> void:
	match page:
		"title":
			if _joining:
				open("title")
		"sound": _close_sound()
		"":
			game.held = true
			open("pause")
		"pause":
			game.held = false
			open("")


func tick(dt: float) -> void:
	if page == "end":
		_fill_end()
	if _room:
		if game.ses and game.ses.is_host:
			_room.info = {version = Session.VERSION, code = code_text, name = game.my_name, players = game.ses.players.size(), total = game.ses.total, racing = game.ses.racing}
		if _room.poll(dt) and _joining and _parts.has("rooms"):
			_show_rooms()
	if _pending:
		_pending.poll(dt)
		if _pending:
			_pending.after_frame()
			_join_t -= dt
			if _join_t <= 0.0:
				_pending.leave()
				_pending = null
				notice("그 방을 찾지 못했어요")


func _exit_tree() -> void:
	if _thread:
		_thread.wait_to_finish()
	_close_port(_upnp)
