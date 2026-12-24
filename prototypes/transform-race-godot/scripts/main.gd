# PROTOTYPE - NOT FOR PRODUCTION
# 변신 달리기 Godot 판 1단계: 사람 한 명이 숲길 고리를 세 바퀴 달린다 (달리기, 드리프트, 부스터).
# 장면은 전부 코드로 짠다. 브라우저판 main.js 의 step / render / 카메라 부분을 옮겼다.
extends Node3D

const KEYMAP := {
	arrows = {name = "방향키형", up = [KEY_UP], down = [KEY_DOWN], left = [KEY_LEFT], right = [KEY_RIGHT], drift = [KEY_SHIFT], boost = [KEY_W], skill = [KEY_SPACE], look = [KEY_Q],
		hint = "방향키 달리기   Shift 꾹 + 방향키 드리프트 (떼면 가속)   Space 점프   W 부스터\n출발 신호 직후 ↑ 로켓 출발"},
	wasd = {name = "WASD형", up = [KEY_W], down = [KEY_S], left = [KEY_A], right = [KEY_D], drift = [KEY_SHIFT], boost = [KEY_E], skill = [KEY_SPACE], look = [KEY_Q],
		hint = "WASD 달리기   Shift 꾹 + A D 드리프트 (떼면 가속)   Space 점프   E 부스터\n출발 신호 직후 W 로켓 출발"},
}
const SAVE_PATH := "user://settings.cfg"

const FOV_LIVE := true

var world: World
var fx: Fx
var sfx: Sfx
var hud: Hud
var cam: Camera3D
var post_rect: ColorRect
var post_mat: ShaderMaterial
var pl: Racer
var body: Node3D
var rig: Rig
var _last_pos := Vector3.ZERO
var _posed := false
var marker: MeshInstance3D

var state := "count"
var t := 0.0
var count := 3.0
var go_at := -1.0
var up_down_at := -1.0
var start_used := false
var assist := false
var shake := 0.0
var fov_kick := 0.0
var scheme := "arrows"
var post_on := true

var _cam_back := 0.0
var _cam_pos := Vector3.ZERO
var _cam_look := Vector3.ZERO
var _cam_ang := 0.0
var _cam_init := false
var _roll := 0.0
var _look_prev := false
var _post_speed := 0.0
var _post_t := 0.0
var _msg_t := 0.0
var _bot: Bot


func _ready() -> void:
	_load_settings()
	world = World.new()
	world.name = "World"
	add_child(world)
	sfx = Sfx.new()
	add_child(sfx)
	fx = Fx.new()
	fx.name = "Fx"
	add_child(fx)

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

	# 화면 보정은 3D 위에, HUD 는 그 위에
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

	pl = Racer.new(self)
	body = Node3D.new()
	add_child(body)
	rig = Rig.create("human", world, pl.color)
	body.add_child(rig)
	# 내 머리 위 노란 표시
	marker = MeshInstance3D.new()
	marker.mesh = Geo.mesh(Geo.xf(Geo.cone(0.28, 0.5, 4), Transform3D(Basis(Vector3(1, 0, 0), PI), Vector3.ZERO)))
	var mk := StandardMaterial3D.new()
	mk.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mk.albedo_color = Geo.srgb(World.COL.yellow)
	mk.disable_fog = true
	marker.material_override = mk
	marker.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	body.add_child(marker)

	_bot = Bot.from_args(self)
	reset_run()


func reset_run() -> void:
	fx.clear()
	pl.reset()
	state = "count"; t = 0.0; count = 3.0; go_at = -1.0; up_down_at = -1.0; start_used = false
	shake = 0.0; fov_kick = 0.0; _cam_init = false; _cam_ang = 0.0; _roll = 0.0; _post_speed = 0.0
	hud.show_hint(scheme, assist)
	hud.hide_end()


func flash(text: String, color: Color = Color.WHITE) -> void:
	hud.show_msg(text, color)
	_msg_t = 0.9


func on_finish() -> void:
	state = "end"
	sfx.go()
	hud.show_end(pl)


func _unhandled_key_input(e: InputEvent) -> void:
	var k := e as InputEventKey
	if k == null or not k.pressed or k.echo:
		return
	var code := k.physical_keycode
	if code in KEYMAP[scheme].up:
		up_down_at = t if state == "run" else -1.0
	match code:
		KEY_1: _set_scheme("arrows")
		KEY_2: _set_scheme("wasd")
		KEY_R: reset_run()
		KEY_T:
			assist = not assist
			flash("운전 보조 켜짐" if assist else "운전 보조 꺼짐")
			hud.show_hint(scheme, assist)
		KEY_M: sfx.muted = not sfx.muted
		KEY_P: post_on = not post_on
		KEY_F11:
			var w := get_window()
			w.mode = Window.MODE_WINDOWED if w.mode == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN
		KEY_ESCAPE: get_tree().quit()


func _set_scheme(v: String) -> void:
	scheme = v
	var cf := ConfigFile.new()
	cf.set_value("keys", "scheme", scheme)
	cf.save(SAVE_PATH)
	hud.show_hint(scheme, assist)


func _load_settings() -> void:
	var cf := ConfigFile.new()
	if cf.load(SAVE_PATH) == OK:
		var v: String = cf.get_value("keys", "scheme", "arrows")
		if KEYMAP.has(v):
			scheme = v


func _pressed(action: String) -> bool:
	for k in KEYMAP[scheme][action]:
		if Input.is_physical_key_pressed(k):
			return true
	return false


func read_input() -> Dictionary:
	if _bot:
		return _bot.input()
	return {up = _pressed("up"), down = _pressed("down"), left = _pressed("left"), right = _pressed("right"), drift = _pressed("drift"), boost = _pressed("boost"), skill = _pressed("skill"), look = _pressed("look")}


func _process(delta: float) -> void:
	var dt := minf(0.05, delta)
	var inp := read_input()
	_step(dt, inp)
	_render(dt, inp)
	if _bot:
		_bot.after_frame()


func _step(dt: float, inp: Dictionary) -> void:
	if state == "count":
		var before := ceili(count)
		count -= dt
		if ceili(count) < before and count > 0.0:
			sfx.tick()
		if count <= 0.0:
			state = "run"
			go_at = t
			hud.hide_hint()
			sfx.go()
			flash("출발!")
		else:
			hud.show_msg(str(ceili(count)), Color.WHITE)
	else:
		t += dt
	pl.step(dt, inp)
	if _msg_t > 0.0:
		_msg_t -= dt
		if _msg_t <= 0.0:
			hud.hide_msg()


func _pose(dt: float) -> void:
	var F := pl.F
	# 드리프트 중에는 몸이 진행 방향보다 안쪽으로 틀어진다
	var d := wrapf(pl.head + pl.drift_mix * pl.turn_dir * (Cfg.DRIFT_FEEL.yaw + pl.drift_in * 0.2) - pl.face, -PI, PI)
	pl.face += d * (1.0 - exp(-14.0 * dt))
	var wp := pl.world_pos()
	body.transform = Transform3D(Basis(Vector3.UP, Course.theta(wp) - pl.face), Course.warp(wp))
	# 걸음 박자용 속도: 지난 그림 뒤로 모델이 바라보는 쪽으로 실제로 나아간 거리에서 잰다 (순간이동은 버린다)
	var sp := absf(pl.v)
	var moved := body.position - _last_pos
	if dt > 0.00001 and _posed and Vector2(moved.x, moved.z).length() < 3.0:
		sp = absf(moved.dot(body.basis.z)) / dt
	_last_pos = body.position
	_posed = true
	var run := clampf(absf(pl.v) / 8.0, 0.0, 1.0)
	var air := minf(1.0, pl.y / 0.5) if pl.y > 0.05 and pl.stun <= 0.0 else 0.0
	var rx := 0.0
	var rz := -pl.steer_now * 0.12
	var py := 0.0
	# 생물의 부스터와 미니 터보: 몸을 앞으로 숙이고 힘껏 달린다
	var lean := 0.0
	if pl.living() and pl.stun <= 0.0:
		lean = Cfg.LEAN.nitro if pl.nitro_t > 0.0 else (Cfg.LEAN.turbo if pl.turbo_t > 0.0 else 0.0)
	pl.lean_f = lerpf(pl.lean_f, lean, 1.0 - exp(-8.0 * dt))
	rx -= pl.lean_f
	if pl.drift_mix > 0.01 and pl.stun <= 0.0:
		rz -= pl.turn_dir * Cfg.DRIFT_FEEL.roll * pl.drift_mix
		rx -= 0.08 * pl.drift_mix
	if pl.stun > 0.0 or pl.fall > 0.0:
		rx += (pl.fall if pl.fall > 0.0 else pl.stun) * 9.0
		py += 0.5
	var grounded := air <= 0.0 and pl.stun <= 0.0 and pl.fall <= 0.0
	rig.animate(sp, dt, run, air, 0.0, t, Vector2(rx, rz) if grounded else Vector2.ZERO)
	if grounded and absf(rx) + absf(rz) > 0.004: # 땅에 있을 때는 몸통 뼈가 기울어서 모델은 세워 둔다
		rx = 0.0
		rz = 0.0
	rig.transform = Transform3D(Basis.from_euler(Vector3(rx, 0, rz), EULER_ORDER_XYZ), Vector3(0, py, 0))
	body.visible = not (pl.immune > 0.0 and pl.fall <= 0.0 and int(pl.immune * 14.0) % 2 == 0 and pl.stun <= 0.0)
	marker.position.y = F.mk + 0.25 + sin(t * 5.0) * 0.06


func _render(dt: float, inp: Dictionary) -> void:
	_pose(dt)
	var C := Cfg.CAM
	var F := pl.F
	var yv := 0.0 if pl.fall > 0.0 else pl.y * 0.4
	var sp := clampf((pl.v / pl.top - 0.4) / 0.85, 0.0, 1.0) # 그 모습의 최고 속도 대비 얼마나 빠른가
	_cam_back = lerpf(_cam_back, F.cam, 1.0 - exp(-3.0 * dt) if _cam_init else 1.0)
	# 빠를수록 낮고 가깝게: 바닥이 더 빨리 흐른다
	var cd: float = C.back + _cam_back * C.back_big - sp * 1.1
	var chh: float = C.up + _cam_back * C.up_big - sp * 0.45
	# 카메라는 달리는 방향 뒤를 따라 돈다
	var want_ang: float = pl.head + pl.drift_mix * pl.turn_dir * Cfg.DRIFT_FEEL.cam_turn # 드리프트 중에는 굽은 쪽을 본다
	var d := wrapf(want_ang - _cam_ang, -PI, PI)
	_cam_ang = want_ang if not _cam_init else _cam_ang + d * (1.0 - exp(-4.5 * dt))
	var lb: bool = inp.get("look", false)
	if lb != _look_prev:
		_look_prev = lb
		_cam_init = false
	var ang := _cam_ang + (PI if lb else 0.0)
	var ca := cos(ang)
	var sa := sin(ang)
	var px := Course.cx(pl.s) + pl.u
	var gy := Course.ground_h(pl.s, pl.u)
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
		_cam_pos = _cam_pos.lerp(want, 1.0 - exp(-7.0 * dt))
	var la: float = C.look + _cam_back * 4.0
	var look := Vector3(px + sa * la, gy + 1.1 + yv, -pl.s - ca * la)
	_cam_look = look if snap else _cam_look.lerp(look, 1.0 - exp(-9.0 * dt))
	var cp := _cam_pos
	if shake > 0.0:
		shake = maxf(0.0, shake - dt * 1.6)
		cp.x += (randf() - 0.5) * shake * 0.7
		cp.y += (randf() - 0.5) * shake * 0.7
	_roll = lerpf(_roll, -pl.turn_now * 0.025 * minf(1.0, absf(pl.v) / 12.0) - pl.drift_mix * pl.turn_dir * Cfg.DRIFT_FEEL.cam_roll, 1.0 - exp(-5.0 * dt))
	# 곧은 좌표에서 정한 자리와 보는 쪽을 고리 위로 옮긴다
	var th := Course.theta(cp)
	var dir := (_cam_look - cp).rotated(Vector3.UP, th)
	cam.global_transform = Transform3D(Basis.looking_at(dir, Vector3.UP) * Basis(Vector3(0, 0, 1), _roll), Course.warp(cp))
	if (pl.turbo_t > 0.0 or pl.nitro_t > 0.0) and state == "run":
		shake = maxf(shake, Cfg.NITRO.shake if pl.nitro_t > 0.0 else 0.06)
	# 부스터: 터지는 순간 살짝 당겼다가 시야가 확 넓어진다
	fov_kick = maxf(0.0, fov_kick - dt * 2.2)
	var boost_fov: float = Cfg.NITRO.fov * minf(1.0, pl.nitro_t / 0.5) if pl.nitro_t > 0.0 else (Cfg.NITRO.fov * 0.4 if pl.turbo_t > 0.0 else 0.0)
	var fov: float = C.fov + sp * C.fov_fast + boost_fov - fov_kick * 5.0
	# 속도와 부스터에 따라 시야가 넓어진다. 브라우저판은 이 줄이 주석에 묻혀 꺼져 있었고 (2026-12-24 확인) 그쪽도 되살리는 중.
	# FOV_LIVE 를 false 로 두면 62도에 고정된다.
	if FOV_LIVE:
		cam.fov = lerpf(cam.fov, fov, 1.0 - exp(-(9.0 if pl.nitro_t > 0.0 else 5.0) * dt))
	else:
		cam.fov = C.fov
	world.aim_sun(Course.theta(pl.world_pos()))
	fx.update(dt, cam.global_transform.basis)
	_post_speed = lerpf(_post_speed, maxf(sp, Cfg.NITRO.lines if pl.nitro_t > 0.0 else (0.85 if pl.turbo_t > 0.0 else 0.0)), 1.0 - exp(-6.0 * dt))
	_post_t += dt
	post_rect.visible = post_on
	post_mat.set_shader_parameter("speed", _post_speed)
	post_mat.set_shader_parameter("time", _post_t)
	hud.update_hud(pl, self)
