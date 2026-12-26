# PROTOTYPE - NOT FOR PRODUCTION
# 장면 찍기: 게임을 그대로 띄워 정한 자리에 세우고 찍는다. 브라우저판 feelshot.js 와 같은 장면이라 두 판을 나란히 볼 수 있다.
#   godot --path . --rendering-driver opengl3 --fixed-fps 60 res://tests/look.tscn -- --out=폴더 drift:human zone:rhino ...
#   run 앞에 셋  drift 큰 굽이 드리프트  corner 굽이 앞  crash 벽에 박은 순간  zone 범위에 상대  zone0 빈 범위  zonecd 다시 차는 중  foe 상대가 나를 노림  bolt 관문의 번개  cam 카메라 거리
extends Node

const MAIN := preload("res://main.tscn")


class Stage extends Bot:
	var keys := {}

	func takes_over() -> bool:
		return true

	func input(_dt: float) -> Dictionary:
		var i := {up = true, down = false, left = false, right = false, drift = false, boost = false, skill = false, attack = false, look = false}
		i.merge(keys, true)
		return i

	func after_frame() -> void:
		pass


var game: Node
var bot := Stage.new()
var out := "user://look"


func _ready() -> void:
	game = MAIN.instantiate()
	add_child(game)
	game.muted = true
	game._bot = bot
	var jobs: Array[String] = []
	for q in OS.get_cmdline_user_args():
		if q.begins_with("--out="):
			out = q.substr(6)
		else:
			jobs.append(q)
	DirAccess.make_dir_recursive_absolute(out)
	for j in jobs:
		await _shoot(j.get_slice(":", 0), j.get_slice(":", 1))
	get_tree().quit()


func _place(p: Racer, s: float, u: float) -> void:
	p.s = s
	p.u = u
	p.v = p.top
	p.thr = 1.0
	p.head = atan(Course.dcx(s))
	p.face = p.head
	p.next_gate = 0
	while p.next_gate < game.track.gates.size() and game.track.gates[p.next_gate] <= s:
		p.next_gate += 1
	game._cam_init = false
	game._cam_ang = p.head


func _shoot(scene: String, form: String) -> void:
	game.total = 4
	game.start_solo(5)
	var race: Race = game.race
	race.state = "run"
	race.t = 5.0
	var p: Racer = game.pl
	p.set_form(form, true)
	bot.keys = {}
	for r in race.racers:
		r.immune = 0.0
		r.cd = 99.0 if r != p else 0.0
		if r != p:
			r.s = 5.0
	if scene != "run":
		for o in game.track.obst:
			o.alive = false
			o.node.visible = false
	for h in game.track.herds:
		h.s = -9999.0
	var others := race.racers.filter(func(r: Racer) -> bool: return r != p)
	var L := Course.LAP
	var big: Array = Course.corners.filter(func(c: Dictionary) -> bool: return c.deg > 80.0)
	var n := 40
	var each := Callable()
	match scene:
		"run":
			_place(p, L + 217.0, 1.5)
			for i in 3:
				others[i].s = p.s + 14.0 + i * 6.0
				others[i].u = (i - 1) * 2.6
				others[i].v = 20.0
		"drift":
			var c: Dictionary = big[form.length() % 2]
			_place(p, L + c.a - 6.0, 0.0)
			n = 60
			bot.keys = {right = c.sg > 0.0, left = c.sg < 0.0}
			each = func(i: int) -> void: bot.keys.drift = i > 1
		"corner":
			_place(p, L + big[2].a - 26.0, 0.0)
			n = 26
		"crash":
			_place(p, L + big[0].a - 10.0, 0.0)
			n = 120
			each = func(i: int) -> void:
				bot.keys.right = big[0].sg > 0.0 and i > 8
				bot.keys.left = big[0].sg < 0.0 and i > 8
		"zone", "zone0", "zonecd", "foe":
			_place(p, L + 217.0, 0.0)
			for i in 3:
				others[i].set_form(["human", "kangaroo", "rhino"][i], true)
			p.cd = 1.7 if scene == "zonecd" else 0.0
			p.cd_max = 2.5
			n = 30
			each = func(_i: int) -> void:
				for i in 3:
					var gap: float = 22.0 + i * 5.0 if i > 0 else p.F.len + (11.0 if scene == "zone0" or scene == "zonecd" else 3.6)
					others[i].s = p.s + gap
					others[i].u = 0.6 if i == 0 else (i - 1.5) * 5.0
					others[i].v = p.v
				if scene == "foe":
					others[0].s = p.s - others[0].F.len - 3.0
					others[0].cd = 0.0
		"cam": # 곧은 길을 그대로 달릴 때의 카메라 거리 (camdist.js)
			_place(p, L + 120.0, 0.0)
			n = 150
			each = func(_i: int) -> void:
				p.u = 0.0
				p.u_vel = 0.0
				p.head = atan(Course.dcx(p.s))
				p.v = p.top
		"bolt":
			_place(p, L + 200.0, 0.0)
			n = 26
			for i in 3:
				others[i].s = p.s + 70.0 + i * 9.0
	for i in n:
		if each.is_valid():
			each.call(i)
		RenderingServer.render_loop_enabled = i >= n - 3
		await get_tree().process_frame
		if scene == "crash" and p.crashes > 0:
			break
	RenderingServer.render_loop_enabled = true
	for i in 3 if scene == "crash" else 1:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var g := p.world_pos() # 브라우저판과 같은 곧은 좌표에서 잰다
	var c: Vector3 = game._cam_pos
	print("%s %s s %.2f v %.1f u %.2f dist %.2f height %.2f fov %.1f crashes %d drifting %s target %s" % [scene, form, p.s, p.v, p.u, Vector2(c.x - g.x, c.z - g.z).length(), c.y - g.y, game.cam.fov, p.crashes, p.drifting, race.zone_target(p) != null])
	get_viewport().get_texture().get_image().save_png("%s/%s_%s.png" % [out, scene, form])
