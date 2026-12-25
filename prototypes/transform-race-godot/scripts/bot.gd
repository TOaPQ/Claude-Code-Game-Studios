# PROTOTYPE - NOT FOR PRODUCTION
# 시험용 자동 운전과 화면 찍기. 게임을 `-- --bot=race --total=8 --frames=600 --shots=120,300 --out=폴더` 처럼 띄우면
# 사람 대신 키를 누르고, 정한 프레임마다 화면을 저장하고, 끝나면 결과를 한 줄로 찍고 꺼진다.
#   혼자 빈 코스: tt0 tt1 tt2 브라우저판 timetrial.js 와 같은 운전, idle 아무것도 안 누름, hold 가속만, drift s=--at 부터 한쪽으로 드리프트를 끝까지 모은다
#   race  컴퓨터 선수들과 한 판 (--total=8 --seed=3)
#   host, join  온라인: 메뉴 단추를 실제로 눌러 방을 만들거나 들어간다 (--addr=127.0.0.1 --people=3 --total=8 --lag=100 --jitter=20 --loss=2 --games=1, --addr=lan 이면 목록에 뜬 방, --stay=1 이면 방이 닫혀도 다음 방을 기다린다, --mute=1)
#   menu  메뉴 화면만 찍는다 (--page=title)
class_name Bot
extends RefCounted

var game: Node
var mode := "race"
var frames := 600
var shots: Array[int] = []
var out := "user://shots"
var frame := 0
var log_every := 0
var at := 60.0
var args := {}
var _sh := false
var _done := false
var _driver := Driver.new()
var _wait := 0
var _games := 0
var _said := {}
var _end_n := 0
var _sounds: FileAccess = null


static func from_args(game_node: Node) -> Bot:
	var a := {}
	for q in OS.get_cmdline_user_args():
		if q.begins_with("--") and q.contains("="):
			a[q.substr(2, q.find("=") - 2)] = q.substr(q.find("=") + 1)
	if not a.has("bot"):
		return null
	var b := Bot.new()
	b.args = a
	b.game = game_node
	b.mode = a.bot
	if a.has("mute"):
		game_node.muted = true
	b.frames = int(a.get("frames", "600"))
	b.out = a.get("out", b.out)
	b.log_every = int(a.get("log", "0"))
	b.at = float(a.get("at", "60"))
	if a.has("post"):
		game_node.post_on = a.post != "0"
	if a.has("sounds"): # 난 소리를 모두 적는다: 때 이름 크기 좌우 빠르기 누구 동시에 울리는 수 내 자리
		b._sounds = FileAccess.open(a.sounds, FileAccess.WRITE)
		game_node.sfx.played.connect(func(id: String, vol: float, pan: float, rate: float, mine: bool) -> void:
			b._sounds.store_line("%.3f %s %.3f %.2f %.3f %s %d %.1f" % [game_node.race.t, id, vol, pan, rate, "me" if mine else "other", game_node.sfx.sounding(), game_node.pl.s]))
	if a.has("rawmix"): # 소리를 녹화해서 잴 때: 넘침 막이를 끄고 12 dB 낮춰서 얼마나 넘치는지 본다
		AudioServer.set_bus_effect_enabled(0, 0, false)
		AudioServer.set_bus_volume_db(0, -12.0)
	game_node.my_name = a.get("name", "나")
	game_node.total = int(a.get("total", str(Cfg.DEFAULT_TOTAL)))
	for x in str(a.get("shots", "")).split(",", false):
		b.shots.append(int(x))
	DirAccess.make_dir_recursive_absolute(b.out)
	return b


## 메뉴를 거치지 않고 바로 달리는가
func takes_over() -> bool:
	if mode in ["host", "join", "menu"]:
		return false
	if mode == "race":
		game.start_solo(int(args.get("seed", "3")))
		if args.has("form"): # 그 모습으로 바로 바꾼다
			game.pl.set_form(args.form, true)
	else:
		game.start_plain()
	return true


func input(dt: float) -> Dictionary:
	var r: Racer = game.race.me
	if mode in ["race", "host", "join"]:
		return _driver.input(r, dt)
	var i := {up = false, down = false, left = false, right = false, drift = false, boost = false, skill = false, attack = false, look = false}
	if mode == "idle":
		return i
	i.up = true
	if mode == "hold":
		return i
	if mode.begins_with("tt"):
		return _time_trial(i, r)
	# drift: 길 가운데를 향해 조향하다가 at 부터 드리프트
	var want := atan(Course.dcx(r.s + 6.0)) - clampf(r.u * 0.08, -0.5, 0.5)
	var err := wrapf(want - r.head, -PI, PI)
	i.right = err > 0.03
	i.left = err < -0.03
	if r.s > at and (r.drift_c < Cfg.RACE.t3 + 0.3 or not r.drifting):
		var k := Course.kappa(r.s + 2.0)
		if r.drifting or absf(k) >= 0.004:
			i.drift = r.s < at + 400.0
			var sg := signf(k) if not r.drifting else r.turn_dir
			i.right = sg > 0.0
			i.left = sg < 0.0
	return i


## 브라우저판 timetrial.js 와 같은 운전 (tt0 드리프트 안 함 / tt1 드리프트만 / tt2 드리프트 + 부스터). 두 판의 기록을 나란히 비교하는 데 쓴다.
func _time_trial(i: Dictionary, p: Racer) -> Dictionary:
	var kp := (Course.dcx(p.s + 13.0) - Course.dcx(p.s + 11.0)) / 2.0
	var tu := clampf(kp * 1200.0, -5.0, 5.0)
	var want := atan(Course.dcx(p.s + 6.0)) - clampf((p.u - tu) * 0.07, -0.5, 0.5)
	var d := want - p.head
	var k0 := (Course.dcx(p.s + 4.0) - Course.dcx(p.s + 2.0)) / 2.0
	var sg := signf(k0) if absf(k0) >= 0.003 else 0.0
	i.boost = mode == "tt2"
	if mode != "tt0" and sg != 0.0 and p.drifting:
		var inn := p.u * sg < 2.0
		var outw := p.u * sg > 5.0
		i.right = inn if sg > 0.0 else outw
		i.left = inn if sg < 0.0 else outw
		i.drift = true
	elif mode != "tt0" and sg != 0.0 and p.u * sg < 4.0 and p.v > 0.8 * p.top and not _sh:
		i.right = sg > 0.0
		i.left = sg < 0.0
		i.drift = true
		_sh = true
	else:
		i.drift = false
		_sh = false
		i.right = d > 0.02
		i.left = d < -0.02
	return i


func after_frame() -> void:
	frame += 1
	var r: Racer = game.pl
	if log_every > 0 and frame % log_every == 0:
		print("f=%d t=%.2f s=%.1f u=%.2f v=%.2f %s rank=%d drift=%s c=%.2f turbo=%.2f nitro=%.2f/%.2f fps=%d ms=%.1f nodes=%d" % [frame, game.race.t, r.s, r.u, r.v, r.form, r.rank, r.drifting, r.drift_c, r.turbo_t, r.nitro, r.nitro_t, Engine.get_frames_per_second(), Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0, Performance.get_monitor(Performance.OBJECT_NODE_COUNT)])
	if frame in shots:
		_shot("f%05d" % frame)
	if args.has("shots") and mode not in ["host", "join"]: # 찍기 직전 몇 장만 그려서 빨리 끝낸다
		RenderingServer.render_loop_enabled = shots.any(func(x: int) -> bool: return frame >= x - 4 and frame <= x + 1) or frame >= frames - 1
	if args.has("endshot") and mode == "race" and game.menu.page == "end": # 결과 화면: 막 들어왔을 때와 모두 들어온 뒤
		RenderingServer.render_loop_enabled = true
		_end_n += 1
		if _end_n == 30:
			_shot("end_first")
	match mode:
		"host", "join": _online()
		"menu":
			if frame == 2:
				_page(args.get("page", "title"))
			if frame >= frames:
				_quit()
		_:
			if (frame >= frames or (r.finished and mode != "race") or (mode == "race" and game.menu.page == "end" and game.race.all_finished())) and not _done:
				print("RESULT mode=%s frames=%d t=%.2f s=%.1f finished=%s finish_t=%.2f falls=%d drifts=%d turbos=%d nitros=%d scrape=%.2f rank=%d landed=%d hits=%d" % [mode, frame, game.race.t, r.s, r.finished, r.finish_t, r.falls, r.stats.drifts, r.stats.turbos, r.stats.nitros, r.stats.scrape, r.rank, r.stats.landed, r.stats.hits])
				if _sounds:
					print("STATS ", r.stats)
				if args.has("endshot"):
					_shot("end_all")
				_quit()


## 메뉴 한 화면을 띄운다. 대기실은 연결 없이 사람만 채워 모양을 본다
func _page(p: String) -> void:
	if p.begins_with("lobby"):
		var l := Link.new()
		l.err = FAILED
		var s: Session = Session.host_room(l, {name = game.my_name, color = 0, ready = true})
		s.players.append({id = 2, name = "둘리", color = 1, ready = true, ms = 34})
		s.players.append({id = 3, name = "번개맨입니다요", color = 5, ready = false, ms = 118})
		s.total = 8
		s.is_host = p == "lobby"
		if not s.is_host:
			s.my_id = 2
			s.me = {name = "둘리", color = 1, ready = false}
		s.code = "TE294MH"
		game.enter_room(s)
		game.menu.open("lobby")
		if s.is_host:
			game.menu._set_code("203.0.113.77", "인터넷으로 어디서든 들어올 수 있어요")
	elif p == "join":
		game.menu.open("title")
		game.menu._open_join()
	else:
		game.menu.open(p)


func _shot(name: String) -> void:
	await RenderingServer.frame_post_draw
	game.get_viewport().get_texture().get_image().save_png("%s/%s.png" % [out, name])


func _quit() -> void:
	if _done:
		return
	_done = true
	if game.ses:
		game.ses.leave()
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
	game.get_tree().quit()


# ───────── 온라인: 단추를 진짜 마우스로 누른다 ─────────

func _say(key: String, text: String) -> void:
	if not _said.has(key):
		_said[key] = true
		print("[%s] %s" % [args.get("name", mode), text])


func _press(label: String) -> bool:
	var b: Button = game.menu.button(label)
	if b == null or not b.is_visible_in_tree() or b.disabled:
		return false
	var c: Vector2 = b.get_global_transform_with_canvas() * (b.size * 0.5)
	c = game.get_viewport().get_final_transform() * c
	for down in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = MOUSE_BUTTON_LEFT
		e.pressed = down
		e.position = c
		e.global_position = c
		Input.parse_input_event(e)
	return true


func _online() -> void:
	if args.has("quitat") and game.screen == "race" and game.race.t > float(args.quitat) and not _said.has("quit"): # 달리다가 나간다
		_say("quit", "LEAVE t=%.1f" % game.race.t)
		_quit()
		return
	_wait -= 1
	if _wait > 0:
		return
	_wait = 12
	var m: Menu = game.menu
	var ses: Session = game.ses
	match m.page:
		"title":
			if m.code_edit and m.notice_text == "" and args.get("addr", "") == "lan": # 같은 와이파이의 방 목록에서 고른다
				if not m._room.found.is_empty():
					_say("lan", "FOUND " + JSON.stringify(m._room.found))
					_press(m._parts.rooms.get_child(0).label)
					_wait = 60
			elif m.code_edit and m.notice_text == "":
				m.code_edit.text = args.get("addr", "127.0.0.1")
				_press("들어가기")
				_wait = 60
			elif m.notice_text == "들어가는 중이에요":
				pass
			elif m.notice_text != "" and args.has("stay"): # 같이 달려 줄 창: 방이 닫히면 다음 방을 기다린다
				m.open("title")
				m.notice("")
			elif m.notice_text != "":
				print("[%s] NOTICE %s" % [args.get("name", mode), m.notice_text])
				_quit()
			else:
				_press("방 만들기" if mode == "host" else "참가하기")
		"lobby":
			if ses == null:
				return
			ses.link.lag = float(args.get("lag", "0")) / 1000.0
			ses.link.jitter = float(args.get("jitter", "0")) / 1000.0
			ses.link.loss = float(args.get("loss", "0")) / 100.0
			if mode == "join":
				if not ses.me.ready:
					_press("준비")
				return
			if ses.total != int(args.get("total", "4")):
				_press(args.get("total", "4"))
			elif ses.players.size() >= int(args.get("people", "2")) and not ses.racing and ses.players.all(func(q): return q.ready):
				_say("lobby%d" % _games, "START people=%d total=%d code=%s" % [ses.players.size(), ses.total, m.code_text])
				if args.has("lobbyshot"):
					_shot("lobby")
				_press("출발!")
				_wait = 60
		"end":
			if not game.race.all_finished():
				return
			_say("end%d" % _games, "END " + JSON.stringify(game.race.ranked().map(func(q: Racer): return [q.id, q.name, snappedf(q.finish_t, 0.001)])) + " log=" + JSON.stringify(_log()))
			if args.has("endshot"):
				_shot("end_%s" % args.get("name", mode))
			_games += 1
			if _games >= int(args.get("games", "1")):
				_wait = 100000
				game.get_tree().create_timer(3.0 if mode == "host" else 1.0).timeout.connect(_quit)
			else:
				_wait = 60
				_press("한 판 더")


func _log() -> Dictionary:
	var L: Dictionary = game.ses.net.log if game.ses and game.ses.net else {}
	return {sent = L.get("hits_sent", 0), ok = L.get("hits_ok", 0), late = L.get("hits_late", 0), snaps = L.get("snaps", 0), ms = roundi(game.ses.rtt * 1000.0) if game.ses else 0}
