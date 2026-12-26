# PROTOTYPE - NOT FOR PRODUCTION
# 화면 없는 운전 시험. 물체도 관문도 없는 빈 코스를 정해진 방법으로 달려 기록과 벽에 박은 횟수를 잰다.
# 브라우저판 timetrial.js, cornertest.js 와 운전 방법이 같아서 두 판의 숫자를 나란히 견줄 수 있다 (README 의 표).
#   godot --headless --path . res://tests/drive.tscn                    세 가지 기록 (tt0 드리프트 안 함, tt1 드리프트만, tt2 드리프트 + 부스터)
#   godot --headless --path . res://tests/drive.tscn -- --corners       모습마다 두 바퀴: naive 가운데로만, full 바깥-안-바깥으로 크게, drift 굽이에서 드리프트
#   --log 를 붙이면 2초마다 자리를 찍는다
extends Node

const DT := 1.0 / 60.0
const WAYS := {naive = [7.0, 6.0, 0.18], full = [11.0, 12.0, 0.3], drift = [11.0, 6.0, 0.3]} # 앞을 보는 거리, 굽이 앞에서 바깥으로 벌리는 거리, 길에서 벗어나는 각의 한계


func _ready() -> void:
	var args := OS.get_cmdline_user_args()
	if "--corners" in args:
		for form in ["human", "elephant", "goose", "trex", "capybara", "rhino", "giraffe", "kangaroo"]:
			for way in WAYS:
				_corners(form, way)
	else:
		for mode in ["tt0", "tt1", "tt2"]:
			_time_trial(mode, "--log" in args)
	get_tree().quit()


func _alone(form: String) -> Race:
	var race := Race.headless()
	race.setup([{name = "me", color = 0xffffff, human = true, me = true}], 3, true)
	race.me.set_form(form, true)
	race.me.s += Cfg.GRID.back # 브라우저판 시험은 여섯 명이 설 때의 앞줄에서 출발한다
	return race


func _time_trial(mode: String, log_on: bool) -> void:
	var race := _alone("human")
	var p := race.me
	var bot := Bot.new()
	bot.mode = mode
	var n := 0
	while not p.finished and n < 60 * 200:
		n += 1
		if log_on and n % 120 == 1:
			print("%.2f %.2f %.2f %.2f %d" % [race.t, p.s, p.u, p.v, p.crashes])
		race.step(DT, bot._time_trial({up = true, down = false, left = false, right = false, drift = false, boost = false, skill = false, attack = false, look = false}, p))
	print("%s: t %.2f, drifts %d, turbos %d, nitros %d, scrape %.2f, crashes %d, falls %d" % [mode, race.t, p.stats.drifts, p.stats.turbos, p.stats.nitros, p.stats.scrape, p.crashes, p.falls])


func _corners(form: String, way: String) -> void:
	var race := _alone(form)
	var p := race.me
	race.state = "run"
	p.thr = 1.0
	var q: Array = WAYS[way]
	var n := 0
	while p.s < Course.LAP * 2.0 and n < 60 * 160:
		n += 1
		p.nitro = 0.0
		var m := Course.lap_s(p.s)
		var room: float = Course.half_w(p.s) - p.F.half - 1.1
		var c := {}
		var dd := 1e9
		for k in Course.corners: # 다음 (또는 지금 도는) 큰 굽이
			var d: float = k.a - m if m < k.b else 1e9
			if k.R < Course.DRIFT_R and d < dd:
				dd = d
				c = k
		var tu := 0.0
		if not c.is_empty() and way != "naive":
			if m < c.a - q[1]:
				tu = -c.sg * room * minf(1.0, 40.0 / maxf(1.0, dd))
			else:
				tu = (c.sg if m < (c.a + c.b) / 2.0 else -c.sg) * room
		var err: float = Course.road_a(p.s + q[0]) + clampf((tu - p.u) * 0.06, -q[2], q[2]) - p.head
		err = wrapf(err, -PI, PI)
		var i := {up = true, down = false, left = err < -0.02, right = err > 0.02, drift = false, boost = false, skill = false, attack = false, look = false}
		if way == "drift" and not c.is_empty() and c.deg > 40.0 and m > c.a - 5.0 and m < c.b - 3.0:
			var inn: bool = p.u * c.sg < 1.5 or not p.drifting
			var out: bool = p.u * c.sg > 4.0 and p.drifting
			i.drift = true
			i.right = inn if c.sg > 0.0 else out
			i.left = inn if c.sg < 0.0 else out
		race.step(DT, i)
	print("%s %s n=%d crashes=%d falls=%d scrape=%.2f turbos=%d" % [form, way, n, p.crashes, p.falls, p.stats.scrape, p.stats.turbos])
