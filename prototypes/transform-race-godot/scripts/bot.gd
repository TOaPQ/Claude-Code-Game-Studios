# PROTOTYPE - NOT FOR PRODUCTION
# 시험용 자동 운전과 화면 찍기. 게임을 `-- --bot=ace --frames=600 --shots=120,300 --out=폴더` 처럼 띄우면
# 사람 대신 키를 누르고, 정한 프레임마다 화면을 저장하고, 끝나면 결과를 한 줄로 찍고 꺼진다.
#   idle  아무것도 안 누름      hold  가속만      ace  코너에서 드리프트하고 부스터를 쓴다      drift  s=--at 부터 한쪽으로 드리프트를 끝까지 모은다
class_name Bot
extends RefCounted

var game: Node
var mode := "ace"
var frames := 600
var shots: Array[int] = []
var out := "user://shots"
var frame := 0
var log_every := 0
var at := 60.0
var _sh := false


static func from_args(game_node: Node) -> Bot:
	var args := {}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--") and a.contains("="):
			args[a.substr(2, a.find("=") - 2)] = a.substr(a.find("=") + 1)
	if not args.has("bot"):
		return null
	var b := Bot.new()
	b.game = game_node
	b.mode = args.bot
	b.frames = int(args.get("frames", "600"))
	b.out = args.get("out", b.out)
	b.log_every = int(args.get("log", "0"))
	b.at = float(args.get("at", "60"))
	if args.has("post"):
		game_node.post_on = args.post != "0"
	for x in str(args.get("shots", "")).split(",", false):
		b.shots.append(int(x))
	DirAccess.make_dir_recursive_absolute(b.out)
	return b


var _done := false

func input() -> Dictionary:
	var r: Racer = game.pl
	var i := {up = false, down = false, left = false, right = false, drift = false, boost = false, skill = false, look = false}
	if mode == "idle":
		return i
	i.up = true
	if mode == "hold":
		return i
	if mode.begins_with("tt"):
		return _time_trial(i, r)
	# 길 가운데를 향해 조향: 조금 앞의 길 방향에 맞추고 벗어난 만큼 되돌린다
	var want := atan(Course.dcx(r.s + 6.0)) - clampf(r.u * 0.08, -0.5, 0.5)
	var err := wrapf(want - r.head, -PI, PI)
	var k := Course.kappa(r.s + 4.0)
	if mode == "drift":
		if r.s > at and (r.drift_c < Cfg.RACE.t3 + 0.3 or not r.drifting):
			i.drift = r.s < at + 400.0
			var sg := signf(Course.kappa(r.s + 2.0)) if not r.drifting else r.turn_dir
			i.right = sg > 0.0
			i.left = sg < 0.0
			if not r.drifting and absf(Course.kappa(r.s + 2.0)) < 0.004:
				i.drift = false
				i.right = err > 0.03
				i.left = err < -0.03
			return i
		i.boost = r.s > at + 150.0
	if absf(k) >= 0.006 and r.v > r.top * 0.8:
		i.drift = true
		i.right = k > 0.0
		i.left = k < 0.0
		if r.drifting: # 안쪽 벽이 가까우면 바깥 키로 벌린다
			var lim: float = Course.half_w(r.s) - 1.5
			if r.u * r.turn_dir > lim * 0.5:
				i.right = r.turn_dir < 0.0
				i.left = r.turn_dir > 0.0
	else:
		i.right = err > 0.03
		i.left = err < -0.03
	i.boost = mode == "ace" and r.nitro >= 1.0 and absf(k) < 0.004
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
		print("f=%d t=%.2f s=%.1f u=%.2f v=%.2f head=%.3f drift=%s c=%.2f turbo=%.2f nitro=%.2f/%.2f wall=%.2f parts=%d" % [frame, game.t, r.s, r.u, r.v, r.head, r.drifting, r.drift_c, r.turbo_t, r.nitro, r.nitro_t, r.wall_k, game.fx.parts.size()])
	if frame in shots:
		await RenderingServer.frame_post_draw
		var img := game.get_viewport().get_texture().get_image()
		img.save_png("%s/f%05d.png" % [out, frame])
	if (frame >= frames or r.finished) and not _done:
		_done = true
		print("RESULT mode=%s frames=%d t=%.2f s=%.1f finished=%s finish_t=%.2f falls=%d drifts=%d turbos=%d nitros=%d scrape=%.2f" % [mode, frame, game.t, r.s, r.finished, r.finish_t, r.falls, r.stats.drifts, r.stats.turbos, r.stats.nitros, r.stats.scrape])
		if frame in shots:
			await RenderingServer.frame_post_draw
		game.get_tree().quit()
