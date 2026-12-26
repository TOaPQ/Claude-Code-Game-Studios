# PROTOTYPE - NOT FOR PRODUCTION
# 변신 달리기 Godot 판: 화면과 진행. 메뉴(시작, 참가, 대기실) -> 세기 -> 경주 -> 결과.
# 규칙은 race.gd, 온라인은 session.gd 와 net_race.gd, 여기서는 카메라와 그림과 입력을 맡는다.
extends Node3D

const KEYMAP := {
	arrows = {name = "방향키형", up = [KEY_UP], down = [KEY_DOWN], left = [KEY_LEFT], right = [KEY_RIGHT], drift = [KEY_SHIFT], boost = [KEY_W], skill = [KEY_SPACE], attack = [KEY_A], look = [KEY_Q],
		keys = [["방향키", "달리기"], ["Shift 꾹 + 방향키", "드리프트, 떼면 가속"], ["A", "공격"], ["Space", "점프"], ["W", "부스터"]]},
	wasd = {name = "WASD형", up = [KEY_W], down = [KEY_S], left = [KEY_A], right = [KEY_D], drift = [KEY_SHIFT], boost = [KEY_E], skill = [KEY_SPACE], attack = [KEY_J], look = [KEY_Q],
		keys = [["W A S D", "달리기"], ["Shift 꾹 + A D", "드리프트, 떼면 가속"], ["클릭 / J", "공격"], ["Space", "점프"], ["E", "부스터"]]},
}
const SAVE_PATH := "user://settings.cfg"
const END_WAIT := 1.8 # 들어온 뒤 결과가 뜰 때까지

var world: World
var track: Track
var fx: Fx
var marks: Marks
var sfx: Sfx
var hud: Hud
var menu: Menu
var cam: Camera3D
var post_rect: ColorRect
var post_mat: ShaderMaterial
var race: Race
var views: Array[RacerView] = []
var pl: Racer # 카메라가 따라가는 선수
var ses: Session = null # 온라인 방 (혼자 달릴 때는 null)

var screen := "menu" # menu 출발선에 서 있는 메뉴 뒤 화면, race 경주, end 결과
var scheme := "arrows"
var assist := false
var post_on := true
var muted := false
var my_name: String = Cfg.NICKS.pick_random()
var total := Cfg.DEFAULT_TOTAL # 혼자 달릴 때 컴퓨터까지 합친 인원
var held := false # Esc 로 띄운 창이 떠 있다

var _cam_back := 0.0
var _cam_pos := Vector3.ZERO
var _cam_look := Vector3.ZERO
var _cam_ang := 0.0
var _cam_init := false
var _fly_w := 0.0
var _roll := 0.0
var _look_prev := false
var _post_speed := 0.0
var _post_t := 0.0
var _msg_t := 0.0
var _end_t := -1.0
var _bot: Bot
var _made := 0 # 미리 만들어 둔 모델 수


func _ready() -> void:
	_load_settings()
	world = World.new()
	world.name = "World"
	add_child(world)
	track = Track.new(world)
	track.name = "Track"
	add_child(track)
	sfx = Sfx.new()
	add_child(sfx)
	fx = Fx.new()
	fx.name = "Fx"
	add_child(fx)
	marks = Marks.new()
	marks.name = "Marks"
	add_child(marks)

	cam = Camera3D.new()
	cam.near = 0.3
	cam.far = 900.0
	cam.fov = Cfg.CAM.fov
	add_child(cam)
	cam.make_current()
	# 먹선: 화면을 덮는 네모 한 장
	var ink := MeshInstance3D.new()
	var qm := QuadMesh.new()
	qm.size = Vector2(2, 2)
	ink.mesh = qm
	var im := ShaderMaterial.new()
	im.shader = preload("res://shaders/ink.gdshader")
	im.render_priority = -100
	ink.material_override = im
	ink.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ink.extra_cull_margin = 16000.0
	ink.name = "Ink"
	cam.add_child(ink)

	# 화면 보정은 3D 위에, 글자는 그 위에
	var post_layer := CanvasLayer.new()
	post_layer.layer = 1
	add_child(post_layer)
	post_rect = ColorRect.new()
	post_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	post_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	post_mat = ShaderMaterial.new()
	post_mat.shader = preload("res://shaders/post.gdshader")
	post_rect.material = post_mat
	post_layer.add_child(post_rect)
	hud = Hud.new()
	hud.layer = 2
	add_child(hud)

	race = Race.new(track, fx, sfx)
	race.on_flash = flash
	race.on_me_finish = _on_me_finish
	race.on_strike = marks.strike
	for i in Cfg.MAX_PLAYERS:
		var v := RacerView.new(world)
		add_child(v)
		views.append(v)
	menu = Menu.new()
	menu.layer = 3
	menu.game = self
	add_child(menu)
	_bot = Bot.from_args(self)
	if _bot == null or not _bot.takes_over():
		show_menu()


# ───────── 판 시작과 끝 ─────────

func _start(roster: Array, seed_value: int, plain: bool, net: NetRace, mode: String) -> void:
	fx.clear()
	race.net = null
	race.setup(roster, seed_value, plain)
	if net:
		net.start(race)
	pl = race.me if race.me else race.racers[0]
	for i in views.size():
		views[i].bind(race.racers[i] if i < race.racers.size() else null)
	screen = mode
	_end_t = -1.0
	_msg_t = 0.0
	_cam_init = false; _cam_ang = 0.0; _roll = 0.0; _post_speed = 0.0; _fly_w = 0.0
	race.assist = assist
	hud.reset()
	hide_msg()


## 메뉴 뒤 화면: 선수들이 출발선에 서 있다
func show_menu() -> void:
	held = false
	_start(_solo_roster(1), 1, false, null, "menu")
	menu.open("title")


## 혼자 달리기: 나머지는 컴퓨터
func start_solo(seed_value: int = -1) -> void:
	if seed_value < 0:
		seed_value = randi() & 0xffffff
	held = false
	menu.open("")
	_start(_solo_roster(seed_value), seed_value, false, null, "race")


func _solo_roster(seed_value: int) -> Array:
	var roster := Session.make_roster([{id = 1, name = my_name, color = 0}], total, seed_value)
	for q in roster:
		q.me = q.human
	return roster


## 컴퓨터 없이 빈 코스를 혼자 달린다 (기록 견주기용)
func start_plain() -> void:
	menu.open("")
	_start([{name = my_name, color = Cfg.RACER_COLORS[0], human = true, me = true}], 1, true, null, "race")


## 온라인 방에 들어갔다 (방장이거나 참가자)
func enter_room(s: Session) -> void:
	ses = s
	ses.started.connect(func(seed_value: int, roster: Array) -> void:
		held = false
		menu.open("")
		_start(roster, seed_value, false, ses.net, "race"))
	ses.closed.connect(func(why: String) -> void: leave_room(why))


func leave_room(why: String = "") -> void:
	if ses:
		var s := ses
		ses = null
		s.leave()
	menu.room_closed()
	race.net = null
	if screen != "menu":
		show_menu()
	menu.open("title")
	menu.notice(why)


## 결과 화면의 "한 판 더". 온라인이면 대기실로 간다. 아직 달리는 사람이 있으면 그 판은 뒤에서 마저 이어진다
func again() -> void:
	if ses == null:
		start_solo()
	else:
		ses.to_lobby()
		menu.open("lobby")


func quit_race() -> void:
	if ses:
		leave_room()
	else:
		show_menu()


func _on_me_finish() -> void:
	_end_t = END_WAIT


func flash(text: String, color: Color = Color.WHITE) -> void:
	if screen == "menu":
		return
	hud.show_msg(text, color)
	_msg_t = 0.9


func hide_msg() -> void:
	_msg_t = 0.0
	hud.hide_msg()


# ───────── 입력 ─────────

func _unhandled_key_input(e: InputEvent) -> void:
	var k := e as InputEventKey
	if k == null or not k.pressed or k.echo:
		return
	var code := k.physical_keycode
	if code == KEY_F11:
		var w := get_window()
		w.mode = Window.MODE_WINDOWED if w.mode == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN
		return
	if code == KEY_ESCAPE:
		menu.on_escape()
		return
	if screen == "menu" or held:
		return
	if code in KEYMAP[scheme].up:
		race.up_down_at = race.t if race.state == "run" else -1.0
	match code:
		KEY_1: set_scheme("arrows")
		KEY_2: set_scheme("wasd")
		KEY_R:
			if ses == null:
				start_solo()
		KEY_T:
			assist = not assist
			race.assist = assist
			flash("운전 보조 켜짐" if assist else "운전 보조 꺼짐")
		KEY_M: set_muted(not muted)
		KEY_P: post_on = not post_on


func set_scheme(v: String) -> void:
	scheme = v
	save_settings()
	flash("키 배치: " + KEYMAP[v].name)


func set_muted(v: bool) -> void:
	muted = v
	save_settings()


func save_settings() -> void:
	if _bot:
		return
	var cf := ConfigFile.new()
	cf.set_value("keys", "scheme", scheme)
	cf.set_value("me", "name", my_name)
	cf.set_value("sound", "muted", muted)
	cf.save(SAVE_PATH)


func _load_settings() -> void:
	var cf := ConfigFile.new()
	if cf.load(SAVE_PATH) == OK:
		var v: String = cf.get_value("keys", "scheme", "arrows")
		if KEYMAP.has(v):
			scheme = v
		my_name = Session.clean_name(str(cf.get_value("me", "name", my_name)))
		muted = bool(cf.get_value("sound", "muted", false))
	for q in OS.get_cmdline_user_args(): # 한 컴퓨터에 창을 여러 개 띄울 때 이름을 따로 준다
		if q.begins_with("--nick="):
			my_name = Session.clean_name(q.substr(7))


func _pressed(action: String) -> bool:
	for k in KEYMAP[scheme][action]:
		if Input.is_physical_key_pressed(k):
			return true
	return action == "attack" and scheme == "wasd" and Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT)


func read_input(dt: float) -> Dictionary:
	if _bot and race.me:
		return _bot.input(dt)
	if screen == "menu" or held or menu.page == "lobby" or not get_window().has_focus():
		return {up = false, down = false, left = false, right = false, drift = false, boost = false, skill = false, attack = false, look = false}
	return {up = _pressed("up"), down = _pressed("down"), left = _pressed("left"), right = _pressed("right"), drift = _pressed("drift"), boost = _pressed("boost"), skill = _pressed("skill"), attack = _pressed("attack"), look = _pressed("look")}


# ───────── 매 프레임 ─────────

func _process(delta: float) -> void:
	if ses:
		ses.poll(delta)
	menu.tick(delta)
	var dt := minf(0.05, delta)
	var racing := screen != "menu" and menu.page != "lobby"
	sfx.muted = muted
	sfx.away = not racing
	fx.view_s = pl.s
	var inp := {}
	if ses and ses.net and race.net == ses.net:
		inp = read_input(dt)
		var before := race.t
		ses.net.advance_to(ses.race_now(), func(h: float) -> Dictionary: return inp if not _bot else read_input(h))
		dt = clampf(race.t - before, 0.0, 0.05) if race.state != "count" else dt
		if ses.racing and ses.is_host and race.all_finished():
			ses.race_over()
	elif screen == "menu":
		pass # 출발선에 서 있다
	elif not held:
		inp = read_input(dt)
		race.step(dt, inp)
	else:
		dt = 0.0
	_render(dt, inp)
	sfx.watch(delta, race, racing, held and race.net == null) # 그림이 발을 디딘 바로 그 프레임에 발소리가 나게 그린 뒤에 부른다
	if ses:
		ses.after_frame()
	_after(delta)
	if _bot:
		_bot.after_frame()


func _after(delta: float) -> void:
	if _msg_t > 0.0:
		_msg_t -= delta
		if _msg_t <= 0.0:
			hud.hide_msg()
	if _end_t > 0.0:
		_end_t -= delta
		if _end_t <= 0.0:
			screen = "end"
			if menu.page != "lobby":
				menu.open("end")
	# 여덟 명이 여덟 모습으로 변하는 모델을 틈틈이 하나씩 미리 만들어 둔다
	if _made < views.size() * Cfg.LIVING.size():
		views[_made % views.size()].make_form(Cfg.LIVING[_made / views.size()])
		_made += 1


# ───────── 그리기 ─────────

func _render(dt: float, inp: Dictionary) -> void:
	for v in views:
		if v.r:
			v.far = absf(v.r.s - pl.s) > 160.0
			v.pose(dt, race.t)
	var C := Cfg.CAM
	var F := pl.F
	var flying := not pl.fly.is_empty()
	var yv := 0.0 if pl.fall > 0.0 else pl.y * (Cfg.FLY.cam_rise if flying else 0.4)
	var sp := clampf((pl.v / pl.top - 0.4) / 0.85, 0.0, 1.0) # 그 모습의 최고 속도 대비 얼마나 빠른가
	# 내가 날아가는 동안 카메라가 몸 가까이 붙어 함께 솟아오른다
	var fw := pow(sin(PI * clampf(1.0 - pl.fly.t / pl.fly.T, 0.0, 1.0)), 0.6) if flying else 0.0
	_fly_w = lerpf(_fly_w, fw, 1.0 - exp(-6.0 * dt))
	_cam_back = lerpf(_cam_back, F.cam, 1.0 - exp(-3.0 * dt) if _cam_init else 1.0)
	# 빠를수록 낮고 가깝게: 바닥이 더 빨리 흐른다
	var cd: float = lerpf(C.back + _cam_back * C.back_big - sp * 1.45, Cfg.FLY.cam_dist[0] + F.mk * Cfg.FLY.cam_dist[1], _fly_w)
	var chh: float = lerpf(C.up + _cam_back * C.up_big - sp * 0.45, F.mk * 0.5 + Cfg.FLY.cam_over, _fly_w)
	# 카메라는 달리는 방향 뒤를 따라 돈다. 드리프트 중에는 굽은 쪽을 본다
	var want_ang: float = (pl.head if pl.use_head else atan(Course.dcx(pl.s))) + pl.drift_mix * pl.turn_dir * Cfg.DRIFT_FEEL.cam_turn
	_cam_ang = want_ang if not _cam_init else _cam_ang + wrapf(want_ang - _cam_ang, -PI, PI) * (1.0 - exp(-4.5 * dt))
	var lb: bool = inp.get("look", false)
	if lb != _look_prev:
		_look_prev = lb
		_cam_init = false
	var ang := _cam_ang + (PI if lb else 0.0)
	var ca := cos(ang)
	var sa := sin(ang)
	var px := Course.cx(pl.s) + pl.u
	var gy := Course.ground_h(pl.s, pl.u) + pl.lift
	var cxw := px - sa * cd
	var czw := -pl.s + ca * cd
	var cs := -czw
	var cu := cxw - Course.cx(cs)
	var want := Vector3(cxw, maxf(gy + chh, Course.ground_h(cs, cu) + 2.0) + yv, czw)
	var snap := not _cam_init
	if snap:
		_cam_pos = want
		_cam_init = true
	else:
		_cam_pos = _cam_pos.lerp(want, 1.0 - exp(-C.follow * dt))
	var la: float = C.look + _cam_back * 4.0
	var look := Vector3(px + sa * la, gy + 1.1 + yv, -pl.s - ca * la)
	if _fly_w > 0.01:
		look = look.lerp(pl.world_pos() + Vector3(0, F.mk * 0.5, 0), _fly_w)
	_cam_look = look if snap else _cam_look.lerp(look, 1.0 - exp(-9.0 * dt))
	var cp := _cam_pos
	race.thump *= exp(-11.0 * dt)
	cp.y -= race.thump * C.thump * clampf(absf(pl.v) / 14.0, 0.0, 1.0)
	if race.shake > 0.0:
		race.shake = maxf(0.0, race.shake - dt * 1.6)
		if screen != "menu":
			cp.x += (randf() - 0.5) * race.shake * 0.7
			cp.y += (randf() - 0.5) * race.shake * 0.7
	_roll = lerpf(_roll, -pl.turn_now * 0.025 * minf(1.0, absf(pl.v) / 12.0) - pl.drift_mix * pl.turn_dir * Cfg.DRIFT_FEEL.cam_roll, 1.0 - exp(-5.0 * dt))
	# 곧은 좌표에서 정한 자리와 보는 쪽을 고리 위로 옮긴다
	var th := Course.theta(cp)
	var dir := (_cam_look - cp).rotated(Vector3.UP, th)
	cam.global_transform = Transform3D(Basis.looking_at(dir, Vector3.UP) * Basis(Vector3(0, 0, 1), _roll), Course.warp(cp))
	if sp > 0.55 and not flying and race.state == "run": # 빠르면 화면이 잘게 떨린다
		race.shake = maxf(race.shake, 0.045 * sp)
	if (pl.turbo_t > 0.0 or pl.nitro_t > 0.0) and race.state == "run":
		race.shake = maxf(race.shake, Cfg.NITRO.shake if pl.nitro_t > 0.0 else 0.06)
	# 부스터: 터지는 순간 살짝 당겼다가 시야가 확 넓어진다
	race.fov_kick = maxf(0.0, race.fov_kick - dt * 2.2)
	var boost_fov: float = Cfg.NITRO.fov * minf(1.0, pl.nitro_t / 0.5) if pl.nitro_t > 0.0 else (Cfg.NITRO.fov * 0.4 if pl.turbo_t > 0.0 else 0.0)
	var fov: float = C.fov + sp * C.fov_fast + (4.0 if pl.surge > 0.0 else 0.0) + boost_fov - race.fov_kick * 5.0
	cam.fov = lerpf(cam.fov, fov, 1.0 - exp(-(9.0 if pl.nitro_t > 0.0 else 5.0) * dt))
	world.aim_sun(Course.theta(pl.world_pos()))
	track.update_view(dt, pl.s, race.t, fx)
	marks.update(dt, race, pl, cam.global_transform, screen == "race")
	fx.update(dt, cam.global_transform.basis)
	var lines := 0.0
	if pl.nitro_t > 0.0:
		lines = Cfg.NITRO.lines
	elif pl.surge > 0.0:
		lines = 1.0
	elif pl.turbo_t > 0.0 or pl.sling_t > 0.0:
		lines = 0.85
	elif pl.draft_t >= Cfg.RACE.draft_need:
		lines = 0.6
	_post_speed = lerpf(_post_speed, maxf(sp * 1.5, lines) * (0.0 if screen == "menu" else 1.0), 1.0 - exp(-6.0 * dt))
	_post_t += dt
	post_rect.visible = post_on
	post_mat.set_shader_parameter("speed", _post_speed)
	post_mat.set_shader_parameter("time", _post_t)
	hud.visible = screen == "race" and menu.page != "lobby"
	hud.update_hud(race, pl, _cam_ang)
