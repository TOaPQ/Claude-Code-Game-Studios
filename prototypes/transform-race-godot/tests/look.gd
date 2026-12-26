# PROTOTYPE - NOT FOR PRODUCTION
# 장면 찍기: 게임을 그대로 띄워 정한 자리에 세우고 찍는다. 브라우저판 feelshot.js 와 같은 장면이라 두 판을 나란히 볼 수 있다.
#   godot --path . --rendering-driver opengl3 --fixed-fps 60 res://tests/look.tscn -- --out=폴더 drift:human zone:rhino ...
#   run 앞에 셋  at430 정한 자리 (한 바퀴 안의 m)  top 코스를 위에서  drift 큰 굽이 드리프트  corner 굽이 앞  crash 벽에 박은 순간  lock 네모 표시  strike 때린 순간  foe 상대가 나를 노림  fork 갈림길 표지판  fly30 맞은 뒤 30걸음째  bolt 관문의 번개  cam 카메라 거리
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
	p.head = Course.road_a(s)
	p.face = p.head
	_aim_gate(p)
	game._cam_init = false
	game._cam_ang = p.head


## 옮겨 놓은 자리 다음의 관문을 다음 관문으로 정한다 (안 그러면 지나온 관문을 한꺼번에 통과해 모습이 바뀐다)
func _aim_gate(p: Racer) -> void:
	p.next_gate = 0
	while p.next_gate < game.track.gates.size() and game.track.gates[p.next_gate] <= p.s:
		p.next_gate += 1


func _shoot(scene: String, form: String) -> void:
	game.total = 6
	game.start_solo(5)
	var race: Race = game.race
	race.state = "run"
	race.t = 5.0
	var p: Racer = game.pl
	p.set_form(form, true)
	bot.keys = {}
	var at := scene.begins_with("at")
	for r in race.racers:
		r.immune = 0.0
		r.cd = 99.0 if r != p else 0.0
		if r != p:
			r.s = 5.0
	if scene != "run" and not at:
		for o in game.track.obst:
			o.alive = false
			o.node.visible = false
	if not at:
		for h in game.track.herds:
			h.s = -9999.0
	var others := race.racers.filter(func(r: Racer) -> bool: return r != p)
	var L := Course.LAP
	var big: Array = Course.corners.filter(func(c: Dictionary) -> bool: return c.deg > 80.0)
	var n := 40
	var each := Callable()
	if at:
		_place(p, L + float(scene.substr(2)), 0.0)
		n = 10
		for i in others.size():
			others[i].s = p.s + 14.0 + i * 6.0
			others[i].u = (i - 1) * 2.6
			others[i].v = 20.0
	match scene:
		"top":
			await _top(form)
			return
		"run":
			_place(p, L + 392.0, 1.5)
			for i in others.size():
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
		"lock", "strike", "foe":
			_place(p, L + 392.0, 0.0)
			var o: Racer = others[0]
			o.set_form("trex" if scene == "foe" else "rhino", true)
			n = 30 if scene == "lock" else 33
			each = func(i: int) -> void:
				if scene == "foe": # 옆 뒤에서 나를 노린다
					o.s = p.s - 2.0
					o.u = 3.5
					o.cd = 0.0
					o.wind = 0.25
					o.wind_t0 = 0.5
					o.wind_form = o.form
					o.atk_to = p
				elif i < 26:
					o.s = p.s + p.F.len + 9.0
					o.u = 2.2
				o.v = p.v
				if scene == "strike" and i == 22:
					p.try_attack()
		"fork":
			_place(p, L + game.track.fork.a - 40.0, 0.0)
			n = 12
		"fly10", "fly30", "fly60", "fly100", "fly125", "fly132", "fly140": # 맞은 뒤 몇 걸음째
			_place(p, L + 392.0, 0.0)
			others[0].s = p.s - 4.0
			others[0].u = -1.5
			others[0].set_form("human", true)
			n = 6 + int(scene.substr(3))
			each = func(i: int) -> void:
				if i == 5:
					p.hit(Cfg.ATTACK.stun, Cfg.ATTACK.fling, Cfg.ATTACK.up, others[0])
		"cam": # 곧은 길을 그대로 달릴 때의 카메라 거리 (camdist.js)
			_place(p, L + 120.0, 0.0)
			n = 150
			each = func(_i: int) -> void:
				p.u = 0.0
				p.u_vel = 0.0
				p.head = Course.road_a(p.s)
				p.v = p.top
		"bolt":
			_place(p, L + 146.0, 0.0)
			n = 26
			for i in others.size():
				others[i].s = p.s + 70.0 + i * 9.0
	if scene in ["lock", "strike", "foe"]:
		each.call(0)
	for r in race.racers:
		_aim_gate(r)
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
	var g := p.world_pos()
	var c: Vector3 = game._cam_pos
	print("%s %s s %.2f v %.1f u %.2f dist %.2f height %.2f fov %.1f crashes %d drifting %s target %s" % [scene, form, p.s, p.v, p.u, Vector2(c.x - g.x, c.z - g.z).length(), c.y - g.y, game.cam.fov, p.crashes, p.drifting, race.zone_target(p) != null])
	get_viewport().get_texture().get_image().save_png("%s/%s_%s.png" % [out, scene, form])


## 코스 전체를 위에서 한 장 (mapshot.js top 과 같은 자리와 화각)
func _top(form: String) -> void:
	var a := Vector2(INF, INF)
	var b := -a
	for i in range(0, int(Course.LAP), 5):
		var q := Course.P(i, 0.0, 0.0)
		a = a.min(Vector2(q.x, q.z))
		b = b.max(Vector2(q.x, q.z))
	for i in 3:
		await get_tree().process_frame
	game.process_mode = Node.PROCESS_MODE_DISABLED
	game.hud.visible = false
	for q in game.find_children("*", "GeometryInstance3D", true, false): # 위에서는 안개와 구름이 땅을 가린다
		for m in [q.material_override] + ([q.mesh.surface_get_material(0)] if q is MeshInstance3D and q.mesh and q.mesh.get_surface_count() > 0 else []) + ([q.multimesh.mesh.surface_get_material(0)] if q is MultiMeshInstance3D and q.multimesh.mesh.get_surface_count() > 0 else []):
			if m is ShaderMaterial:
				m.set_shader_parameter("fog_density", 0.0)
		if q is MultiMeshInstance3D and q.multimesh.instance_count == 16 and q.material_override is StandardMaterial3D:
			q.visible = false
	var cam := Camera3D.new()
	add_child(cam)
	cam.fov = 40.0
	cam.near = 50.0
	cam.far = 2000.0
	cam.look_at_from_position(Vector3((a.x + b.x) / 2.0, 560.0, (a.y + b.y) / 2.0), Vector3((a.x + b.x) / 2.0, 0.0, (a.y + b.y) / 2.0), Vector3(0, 0, -1))
	cam.make_current()
	for i in 3:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/top_%s.png" % [out, form])
