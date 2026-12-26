# PROTOTYPE - NOT FOR PRODUCTION
# 컴퓨터 선수의 운전. 브라우저판 aiControl() 을 그대로 옮겼다.
# 가속 발판과 지름길을 노리고, 진흙과 장애물과 소 떼를 피하고, 앞에 상대가 있으면 때린다.
class_name Ai
extends RefCounted


static func fresh(r: Racer) -> Dictionary:
	return {wander = 0.0, base = r.u, fork = 0.0, plan = {}, wait = r.race.rnd(1, 3), corner_t = 0.0, corner_s = 0.0, bend = {}, bend_mode = "", slow = false, started = false, nitro_wait = -1.0}


## 이 모습이 이 지름길을 쓸 수 있나
static func can_pass(F: Dictionary, type: String) -> bool:
	match type:
		"wall": return F.crush
		"beam": return F.mk <= Cfg.SHORTCUT.low_mk
	return F.jump > 0.0 or F.step_log


## 좌우 조향 (-1..1) 을 돌려준다. 점프와 공격은 안에서 바로 한다
static func control(r: Racer, dt: float) -> float:
	var a := r.ai
	var F := r.F
	var race := r.race
	var track := r.track
	var W := Course.half_w(r.s)
	var v := maxf(r.v, 6.0)
	var lim: float = W - F.half - 0.6
	var want_jump := false
	a.wander -= dt
	if a.wander <= 0.0:
		a.wander = race.rnd(1.5, 4)
		a.base = race.rnd(-1, 1) * (W - 2.5)
	var target: float = a.base
	if Course.ridge(r.s + 12.0) > 0.4:
		target = clampf(target, -W + 2.6, W - 2.6)
	# 갈림길: 한쪽을 골라 그 길 가운데로 간다
	var fk := 0.0
	var fast: float = track.fork.fast
	if track.in_fork(r.s, 30.0):
		if a.fork == 0.0:
			a.fork = r.fork_side if r.fork_side != 0.0 else (fast if race.rnd() < 0.55 else -fast)
		fk = r.fork_side if r.fork_side != 0.0 else a.fork
		if Course.lap_s(r.s) < track.fork.a or fk == fast:
			target = fk * (W + Cfg.FORK.wall) / 2.0
	else:
		a.fork = 0.0
	# 발판
	for i in range(track.pad_from(r.s), track.pads.size()):
		var p: Dictionary = track.pads[i]
		var d: float = p.s - r.s
		if d < 2.0:
			continue
		if d > 32.0:
			break
		if p.type == "boost" and absf(p.u - r.u) < d * 0.45 + 1.0:
			target = clampf(p.u, -lim, lim)
			break
		if p.type == "mud" and not F.crush and not F.mud_proof and absf(target - p.u) < p.hw + F.half + 0.4:
			target = _around(r, target, p.u - p.hw - F.half - 0.9, p.u + p.hw + F.half + 0.9, lim)
			break
	# 소 떼: 지나갈 때쯤 소가 있을 자리를 피한다 (꼬리 쪽으로 돌아간다)
	if not F.crush:
		for h in track.herds:
			if h.rest > 0.0:
				continue
			if h.along:
				var best = null
				var bd := 30.0
				for c in h.cows:
					var d: float = c.s - r.s
					if c.fly == 0.0 and d > 0.0 and d < bd and absf(c.u - target) < F.half + 2.0:
						bd = d
						best = c
				if best != null:
					target = _around(r, target, best.u - 3.2, best.u + 3.2, lim)
				continue
			var d: float = h.s - r.s
			if d < -5.0 or d > 30.0:
				continue
			var tm := maxf(0.0, d - 4.0) / v
			var lo := 1e9
			var hi := -1e9
			for c in h.cows:
				if c.fly != 0.0:
					continue
				var pu: float = c.u + h.dir * Cfg.HERD.speed * tm
				if absf(pu) < W + 3.0:
					lo = minf(lo, pu)
					hi = maxf(hi, pu)
			if lo > hi or target < lo - 2.4 or target > hi + 2.4:
				continue
			var tail: float = lo - 3.2 if h.dir > 0.0 else hi + 3.2
			var front: float = hi + 4.5 if h.dir > 0.0 else lo - 4.5
			if absf(tail) < lim:
				target = tail
			elif absf(front) < lim:
				target = front
	# 앞 장애물
	for i in range(track.obst_from(r.s), track.obst.size()):
		var o: Dictionary = track.obst[i]
		var d: float = o.s - r.s
		if d < 0.5 or not o.alive or i == r.last_obst:
			continue
		if d > 30.0:
			break
		var at: float = r.u if d < 12.0 else target
		if o.sc:
			var can := can_pass(F, o.type)
			if can and absf(o.u - r.u) < d * 0.5 + 1.5:
				target = clampf(o.u, -lim, lim)
				if o.type == "fence" and F.jump > 0.0 and d < v * (F.jump / Cfg.GRAVITY) * 0.9 + 0.3:
					want_jump = true
				break
			if can or F.crush or absf(at - o.u) > o.hw + F.half + 0.5:
				continue
			target = clampf(o.u - signf(o.u) * (o.hw + F.half + 1.2), -lim, lim)
			break
		if F.crush:
			break
		if o.type == "log" and F.step_log:
			continue
		if absf(at - o.u) > o.hw + F.half + 0.5:
			continue
		if not a.plan.has(i):
			a.plan[i] = race.rnd()
		if (o.type == "log" or F.jump > 9.0) and a.plan[i] < 0.86:
			if d < v * (F.jump / Cfg.GRAVITY) * (1.0 if o.type == "rock" else 0.9) + 0.3:
				want_jump = true
		else:
			var left: float = o.u - o.hw - F.half - 1.1
			var right: float = o.u + o.hw + F.half + 1.1
			target = _around(r, target, left, right, lim)
			if left <= -lim and right >= lim and o.type == "log":
				want_jump = d < v * 0.3
		break
	if fk != 0.0 and Course.lap_s(r.s) > track.fork.a - 12.0:
		var edge: float = Cfg.FORK.wall + F.half + 0.6
		target = maxf(target, edge) if fk > 0.0 else minf(target, -edge)
	if want_jump:
		r.try_jump()
	_attack(r, dt)
	return clampf((target - r.u) * 0.5, -1.0, 1.0)


## 왼쪽(l)과 오른쪽(r2) 중 갈 수 있고 가까운 쪽으로 비켜 간다
static func _around(r: Racer, target: float, l: float, r2: float, lim: float) -> float:
	var ok_l := l > -lim
	var ok_r := r2 < lim
	if ok_l and (not ok_r or absf(r.u - l) < absf(r.u - r2)):
		return l
	return r2 if ok_r else target


## 공격: 범위 안에 상대가 있으면 쓰되 절반 남짓은 넘긴다. 방금 맞은 선수는 한동안 봐준다
static func _attack(r: Racer, dt: float) -> void:
	r.ai.wait -= dt
	if r.cd > 0.0 or r.ai.wait > 0.0:
		return
	var to: Racer = null
	var bd := INF
	for o in r.race.racers:
		if o != r and r.race.t - o.hit_t > Cfg.ATTACK.rest and o.hittable() and r.race.in_zone(r, o):
			var d := Vector2(o.s - r.s, o.u - r.u).length()
			if d < bd:
				bd = d
				to = o
	if to == null:
		return
	if r.race.rnd() < Cfg.AI_SKIP:
		r.ai.wait = 1.0
	else:
		r.try_attack(to)


## 큰 굽이마다 한 번 정한다: 드리프트로 돌기 / 속도를 줄여 돌기 / 벽에 박기. 조향을 고쳐 돌려준다.
## 코너를 다 돌면 드리프트한 것으로 치고 가끔 가속한다. 로켓 출발도 확률로 한다
static func corner(r: Racer, dt: float, steer: float) -> float:
	var R := Cfg.RACE
	var a := r.ai
	var c := Course.corner_at(r.s + r.v * 0.25)
	if not c.is_empty() and (c.deg < 40.0 or c.R >= Course.DRIFT_R):
		c = {}
	if not c.is_empty() and (a.bend.is_empty() or a.bend.a != c.a):
		var B := Cfg.AI_BEND
		var x := r.race.rnd()
		if c.deg < 80.0:
			a.bend_mode = "drift" if x < 0.6 else "run"
		else:
			a.bend_mode = "drift" if x < B.drift else ("brake" if x < B.drift + B.brake else "crash")
	a.bend = c
	var on: bool = not c.is_empty() and r.stun <= 0.0 and r.crash_t <= 0.0
	r.drifting = on and a.bend_mode == "drift" and r.v > r.top * 0.6
	if r.drifting:
		r.turn_dir = c.sg
		r.ai_drift_fx(dt)
	a.slow = on and a.bend_mode == "brake"
	r.drift_mix = lerpf(r.drift_mix, 1.0 if r.drifting else 0.0, 1.0 - exp(-8.0 * dt))
	if on and a.bend_mode == "crash": # 굽이 바깥으로 밀려나 벽에 박는다
		var lim: float = Course.half_w(r.s) - r.F.half - 0.35
		steer = -c.sg
		if -r.u * c.sg > lim:
			a.bend_mode = "done"
			r.crash_wall(-c.sg)
			r.u = -c.sg * lim
	var k := Course.kappa(r.s)
	var sg := signf(k) if absf(k) >= R.drift_k else 0.0
	if sg != 0.0 and sg == a.corner_s:
		a.corner_t += dt
	else:
		if a.corner_t >= R.t1 and r.race.rnd() < R.ai_drift and r.stun <= 0.0:
			r.turbo(R.turbo3 if a.corner_t >= R.t3 else (R.turbo2 if a.corner_t >= R.t2 else R.turbo1))
		a.corner_t = 0.0
		a.corner_s = sg
	if r.race.go_at >= 0.0 and not a.started:
		a.started = true
		if r.race.rnd() < R.ai_start:
			r.turbo(R.start)
	return steer


static func nitro(r: Racer, dt: float) -> void:
	if r.nitro < 1.0:
		return
	var a := r.ai
	if a.nitro_wait < 0.0:
		a.nitro_wait = r.race.rnd(0, Cfg.AI_NITRO_DELAY)
	a.nitro_wait = maxf(0.0, a.nitro_wait - dt)
	if a.nitro_wait <= 0.0 and Course.ridge(r.s + 15.0) < 0.3:
		r.try_nitro()
		a.nitro_wait = -1.0
