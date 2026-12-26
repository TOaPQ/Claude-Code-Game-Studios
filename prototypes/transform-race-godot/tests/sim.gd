# PROTOTYPE - NOT FOR PRODUCTION
# 화면 없는 자동 경주. 브라우저판 balsim.js 와 같은 방식으로 여러 판을 돌려 기록, 선두 바뀜, 모습별 빠르기를 한 판에 한 줄씩 찍는다.
#   godot --headless --path . res://tests/sim.tscn -- --seed=1 --n=20 --players=6           --me 를 붙이면 첫 선수를 사람 자리로 친다 (운전은 컴퓨터가 한다)
extends Node

var _me := "--me" in OS.get_cmdline_user_args()


func _ready() -> void:
	var args := {seed = "1", n = "10", players = "6", dt = "0.033333333"}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--") and a.contains("="):
			args[a.substr(2, a.find("=") - 2)] = a.substr(a.find("=") + 1)
	for k in int(args.n):
		print(JSON.stringify(_run(int(args.seed) + k, int(args.players), float(args.dt))))
	get_tree().quit()


func _run(seed_value: int, players: int, dt: float) -> Dictionary:
	var race := Race.headless()
	var roster := []
	for i in players:
		roster.append({name = "c%d" % i, color = Cfg.RACER_COLORS[i], human = _me and i == 0, auto = _me and i == 0})
	race.setup(roster, seed_value)
	var lead := -1
	var changes := 0
	var laps := [] # 선두가 1바퀴, 2바퀴를 마친 순간의 순위
	var form := {}
	var flown := race.racers.map(func(_r): return 0) # 공격에 맞아 날아간 수
	while not race.all_finished() and race.t < 300.0:
		var before := race.racers.map(func(r: Racer): return [r.s, r.form, r.finished, r.fly.is_empty()])
		race.step(dt, {})
		if race.state == "count":
			continue
		var li := 0
		for i in players:
			var r := race.racers[i]
			if r.s > race.racers[li].s:
				li = i
			if before[i][3] and not r.fly.is_empty():
				flown[i] += 1
			if not r.finished:
				var f: String = before[i][1]
				if not form.has(f):
					form[f] = [0.0, 0.0]
				form[f][0] += r.s - before[i][0]
				form[f][1] += dt
		if laps.size() < 2 and race.racers[li].s > Course.LAP * (laps.size() + 1):
			race.update_ranks()
			laps.append(race.racers.map(func(r: Racer): return r.rank))
		if race.t > 5.0 and li != lead:
			if lead >= 0:
				changes += 1
			lead = li
	var sum := {}
	for key in race.racers[0].stats:
		sum[key] = 0
		for r in race.racers:
			sum[key] += r.stats[key]
	race.update_ranks()
	return {seed = seed_value, r1 = laps[0], r2 = laps[1], f = race.racers.map(func(r: Racer): return r.rank), crashes = race.racers.reduce(func(a, r): return a + r.crashes, 0), fin = race.racers.map(func(r: Racer): return snappedf(r.finish_t if r.finished else 999.0, 0.01)), changes = changes, flown = flown, form = form, stats = sum, falls = race.racers.reduce(func(a, r): return a + r.falls, 0)}
