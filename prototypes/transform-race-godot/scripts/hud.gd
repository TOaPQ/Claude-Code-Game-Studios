# PROTOTYPE - NOT FOR PRODUCTION
# 화면 글자와 게이지 (1단계용 간단한 것). 순위표, 지도, 캐릭터 카드는 상대 선수와 변신을 옮길 때 같이 옮긴다.
class_name Hud
extends CanvasLayer

const INK := Color("17122b")
const CREAM := Color("fff7e6")

var font: Font = preload("res://assets/fonts/Bagel.woff2")
var _lap: Label
var _time: Label
var _speed: Label
var _msg: Label
var _hint: Label
var _gauge_fill: ColorRect
var _gauge_back: ColorRect
var _gauge_text: Label
var _drift: Label
var _end: Label
var _root: Control


func _ready() -> void:
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)
	_lap = _label(34, 0.0, 0.0, Vector2(24, 14), 400, HORIZONTAL_ALIGNMENT_LEFT)
	_time = _label(26, 0.0, 0.0, Vector2(24, 60), 400, HORIZONTAL_ALIGNMENT_LEFT)
	_speed = _label(30, 1.0, 1.0, Vector2(-324, -74), 300, HORIZONTAL_ALIGNMENT_RIGHT)
	_msg = _label(72, 0.5, 0.0, Vector2(-500, 100), 1000, HORIZONTAL_ALIGNMENT_CENTER)
	_hint = _label(22, 0.5, 1.0, Vector2(-600, -230), 1200, HORIZONTAL_ALIGNMENT_CENTER)
	_drift = _label(28, 0.5, 1.0, Vector2(-250, -124), 500, HORIZONTAL_ALIGNMENT_CENTER)
	# 부스터 게이지
	_gauge_back = _rect(0.5, 1.0, Vector2(-163, -67), Vector2(326, 34), INK)
	_gauge_fill = _rect(0.5, 1.0, Vector2(-160, -64), Vector2(320, 28), Color("39a8ff"))
	_gauge_text = _label(22, 0.5, 1.0, Vector2(-160, -68), 320, HORIZONTAL_ALIGNMENT_CENTER)
	_end = _label(40, 0.5, 0.5, Vector2(-500, -110), 1000, HORIZONTAL_ALIGNMENT_CENTER)
	_end.visible = false


## 화면의 (ax, ay) 지점(0..1)에서 pos 만큼 떨어진 자리에 놓는다
func _pin(c: Control, ax: float, ay: float, pos: Vector2, size: Vector2) -> void:
	c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(c)
	c.anchor_left = ax
	c.anchor_right = ax
	c.anchor_top = ay
	c.anchor_bottom = ay
	c.offset_left = pos.x
	c.offset_top = pos.y
	c.offset_right = pos.x + size.x
	c.offset_bottom = pos.y + size.y


func _rect(ax: float, ay: float, pos: Vector2, size: Vector2, color: Color) -> ColorRect:
	var r := ColorRect.new()
	r.color = color
	_pin(r, ax, ay, pos, size)
	return r


func _label(size: int, ax: float, ay: float, pos: Vector2, width: float, align: int) -> Label:
	var l := Label.new()
	l.add_theme_font_override("font", font)
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", CREAM)
	l.add_theme_color_override("font_outline_color", INK)
	l.add_theme_constant_override("outline_size", maxi(6, size / 4))
	l.horizontal_alignment = align
	_pin(l, ax, ay, pos, Vector2(width, size * 1.5))
	return l


func show_msg(text: String, color: Color) -> void:
	_msg.text = text
	_msg.add_theme_color_override("font_color", color)
	_msg.visible = true


func hide_msg() -> void:
	_msg.visible = false


func show_hint(scheme: String, assist: bool) -> void:
	var km: Dictionary = get_parent().KEYMAP
	_hint.text = "키 배치  1 방향키형  2 WASD형   (지금: %s)\n%s\nQ 뒤 보기   T 운전 보조 %s   R 다시 시작   P 화면 보정   F11 전체 화면" % [km[scheme].name, km[scheme].hint, "켜짐" if assist else "꺼짐"]
	_hint.visible = true


func hide_hint() -> void:
	_hint.visible = false


func show_end(pl: Racer) -> void:
	_end.text = "완주!  %s\n드리프트 가속 %d번 · 부스터 %d번 · 떨어짐 %d번\nR 을 누르면 다시 달립니다" % [_fmt(pl.finish_t), pl.stats.drifts, pl.stats.nitros, pl.falls]
	_end.visible = true


func hide_end() -> void:
	_end.visible = false


func _fmt(sec: float) -> String:
	return "%d:%05.2f" % [int(sec / 60.0), fmod(sec, 60.0)]


func update_hud(pl: Racer, game: Node) -> void:
	_lap.text = "%d/%d 바퀴" % [pl.lap, Course.LAPS]
	_time.text = _fmt(pl.finish_t if pl.finished else game.t)
	_speed.text = "%d km/h" % int(absf(pl.v) * 3.6)
	var on := pl.nitro_t > 0.0
	var full := pl.nitro >= 1.0
	var k: float = pl.nitro_t / Cfg.NITRO.time if on else pl.nitro
	_gauge_fill.offset_right = _gauge_fill.offset_left + 320.0 * clampf(k, 0.0, 1.0)
	_gauge_fill.color = Color("ffc928") if on or full else Color("39a8ff")
	_gauge_text.text = "부스터!" if on else ("준비!" if full else "")
	var tier := pl.drift_tier()
	_drift.visible = pl.drifting
	_drift.text = ["드리프트", "드리프트 1단", "드리프트 2단", "드리프트 3단"][tier]
	_drift.add_theme_color_override("font_color", Geo.srgb(Cfg.RACE.sparks[tier]))
