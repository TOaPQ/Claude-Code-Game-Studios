# PROTOTYPE - NOT FOR PRODUCTION
# 경주 한 판의 규칙: 선수들, 순위, 신호, 공격 판정, 서로 밀기, 소 떼, 변신 뽑기.
# 화면과 소리가 없어도 돈다 (Race.headless). 온라인에서는 net 이 붙고, local 이 아닌 선수는 계산하지 않고 받은 상태를 따라간다.
class_name Race
extends RefCounted

var racers: Array[Racer] = []
var me: Racer = null # 카메라가 따라가는 선수
var track: Track
var fx: Fx
var sfx: Sfx
var net: NetRace = null
var rng: Geo.Rng

var state := "count" # count 세는 중, run 달리는 중, end 내 선수가 들어옴 (남은 선수는 계속 달린다)
var t := 0.0
var count := 3.0
var go_at := -1.0
var up_down_at := -1.0
var start_used := false
var assist := false
var shake := 0.0
var thump := 0.0 # 큰 동물의 발이 닿을 때 카메라가 내려앉는 정도
var fov_kick := 0.0
var hit_stop := 0.0
var on_flash := Callable()
var on_me_finish := Callable()
var on_strike := Callable() # (때린 선수, 맞은 선수)
var shown: Racer = null # 화면에 네모 표시가 떠 있는 상대 (Marks 가 정한다)


func _init(tr: Track, effects: Fx, sound: Sfx) -> void:
	track = tr
	fx = effects
	sfx = sound


## 화면 없이 규칙만 도는 판
static func headless() -> Race:
	var off := Fx.new()
	off.muted = true
	var quiet := Sfx.new()
	quiet.muted = true
	return Race.new(Track.new(null, false), off, quiet)


## roster: 출발 순서대로 [{name, color, human, local, me, peer}]
func setup(roster: Array, seed_value: int, plain: bool = false) -> void:
	rng = Geo.Rng.new(seed_value ^ 0x5bd1e995)
	track.build(seed_value, plain)
	racers.clear()
	me = null
	for i in roster.size():
		var q: Dictionary = roster[i]
		var r := Racer.new(self, i)
		r.name = q.name
		r.color = q.color
		r.human = q.get("human", false)
		r.auto = q.get("auto", false)
		r.local = q.get("local", true)
		r.me = q.get("me", false)
		r.peer = q.get("peer", 1)
		racers.append(r)
		if r.me:
			me = r
	for r in racers:
		r.reset()
	state = "count"; t = 0.0; count = 3.0; go_at = -1.0; up_down_at = -1.0; start_used = false
	shake = 0.0; thump = 0.0; fov_kick = 0.0; hit_stop = 0.0


func rnd(a: float = 1.0, b: float = INF) -> float:
	return rng.next() * a if b == INF else a + rng.next() * (b - a)


func flash(text: String, color: Color = Color.WHITE) -> void:
	if on_flash.is_valid():
		on_flash.call(text, color)


## 맞는 순간 아주 잠깐 멈춘다. 온라인에서는 모두의 시계가 같이 가야 해서 멈추지 않는다
func freeze(sec: float) -> void:
	if net == null:
		hit_stop = sec


## 내 화면에서 가까운 곳의 일인가 (소리와 흔들림)
func near(r: Racer, d: float) -> bool:
	return me != null and absf(r.s - me.s) < d


func shake_near(r: Racer, d: float, k: float) -> void:
	if near(r, d):
		shake = maxf(shake, k)


func step(dt: float, inp: Dictionary) -> void:
	if hit_stop > 0.0:
		hit_stop -= dt
		return
	if state == "count":
		var before := ceili(count)
		count -= dt
		if ceili(count) < before and count > 0.0:
			sfx.tick()
		if count <= 0.0:
			state = "run"
			go_at = t
			sfx.go()
			flash("출발!")
		else:
			flash(str(ceili(count)))
	else:
		t += dt
	update_ranks()
	for r in racers:
		if r.local:
			r.step(dt, inp)
		else:
			net.follow(r, dt)
	_interact()
	track.advance(dt)
	_herd_hits()


func update_ranks() -> void:
	var order := racers.duplicate()
	order.sort_custom(func(a: Racer, b: Racer) -> bool:
		if a.finished and b.finished:
			return a.finish_t < b.finish_t if a.finish_t != b.finish_t else a.id < b.id
		if a.finished != b.finished:
			return a.finished
		return a.s > b.s if a.s != b.s else a.id < b.id)
	for i in order.size():
		order[i].rank = i + 1


func ranked() -> Array[Racer]:
	var out := racers.duplicate()
	out.sort_custom(func(a: Racer, b: Racer) -> bool: return a.rank < b.rank)
	return out


func all_finished() -> bool:
	for r in racers:
		if not r.finished:
			return false
	return true


func on_finish(r: Racer) -> void:
	if net:
		net.tell_finish(r)
	if r.me:
		state = "end"
		if on_me_finish.is_valid():
			on_me_finish.call()


## 변신은 무작위 (지금 모습만 빼고). 작을수록 자주, 뒤처질수록 센 모습이 더 나온다
func pick_form(r: Racer) -> String:
	var C: Array = Cfg.RACE.comeback # 4명 기준 표. 인원이 다르면 순위를 0..3 으로 늘여 읽는다
	var x := (r.rank - 1.0) / maxf(1.0, racers.size() - 1.0) * (C.size() - 1.0)
	var i := mini(int(x), C.size() - 2)
	var b := lerpf(C[i], C[i + 1], x - i)
	var pool: Array[String] = []
	var w: Array[float] = []
	var sum := 0.0
	for f: String in Cfg.LIVING:
		if f != r.form:
			pool.append(f)
			w.append((1.0 + b * pow(maxf(0.0, Cfg.power(f)), 1.5)) * Cfg.SIZE.draw_w[Cfg.size_rank(f)])
			sum += w[-1]
	var pick := rnd(sum)
	for k in pool.size():
		pick -= w[k]
		if pick <= 0.0:
			return pool[k]
	return pool[-1]


# ───────── 때리고 부딪히기 ─────────

## r 의 공격 범위 안에 o 가 있는가. 사다리꼴이고, 머리 방향을 따라 돈다. pad m 만큼 넉넉하게 본다
func in_zone(r: Racer, o: Racer, pad: float = 0.0) -> bool:
	return zone_gap(r.F, r.s, r.u, r.head if r.use_head else Course.road_a(r.s), o.F, o.s, o.u, pad) == Vector2.ZERO and absf(o.y - r.y) < 5.0


## 범위에서 벗어난 거리 (앞뒤, 옆). 안에 있으면 둘 다 0
static func zone_gap(F: Dictionary, s: float, u: float, head: float, Fo: Dictionary, os: float, ou: float, pad: float = 0.0) -> Vector2:
	var A := Cfg.ATTACK
	if absf(os - s) > 60.0: # 지도에서는 옆 길이 가까울 수 있다
		return Vector2(INF, INF)
	var d := Course.P(os, ou, 0.0) - Course.P(s, u, 0.0)
	var ds := -d.z
	var dx := d.x
	var along := ds * cos(head) + dx * sin(head)
	var side := absf(dx * cos(head) - ds * sin(head))
	var L: float = F.len + A.reach
	return Vector2(maxf(0.0, maxf(-A.back - pad * 0.3 - along, along - (L + Fo.len * 0.7 + pad))),
		maxf(0.0, side - (F.half + lerpf(A.w0, A.w1, clampf(along / L, 0.0, 1.0)) + Fo.half + pad * 0.4)))


## 지금 때리면 맞을 상대: 가장 가까운 선수, 앞쪽 먼저. 이미 잡은 상대(keep)는 쉽게 바꾸지 않는다
func zone_target(r: Racer, keep: Racer = null) -> Racer:
	var best: Racer = null
	var bd := INF
	for o in racers:
		if o != r and o.hittable() and in_zone(r, o):
			var d := Vector2(o.s - r.s, o.u - r.u).length() + (4.0 if o.s < r.s else 0.0) - (3.0 if o == keep else 0.0)
			if d < bd:
				bd = d
				best = o
	return best


## 1등과의 거리로 정하는 번개 크기 (0 = 번개 없음, 1 = 부스터 하나, 최대 CATCH_UP.over)
func catch_gain(r: Racer) -> float:
	var C := Cfg.CATCH_UP
	var d := -r.s
	for o in racers:
		d = maxf(d, o.s - r.s)
	if d < C.from:
		return 0.0
	return lerpf(0.25, 1.0, (d - C.from) / (C.full - C.from)) if d <= C.full else lerpf(1.0, C.over, clampf((d - C.full) / (C.far - C.full), 0.0, 1.0))


## 때린 쪽에서 맞은 쪽으로 뻗는 줄기를 그린다 (Marks)
func strike(by: Racer, o: Racer) -> void:
	if on_strike.is_valid():
		on_strike.call(by, o)


## by 의 공격이 by 의 화면에서 o 에게 닿았다. o 를 계산하는 쪽이 맞았는지 피했는지 정한다. 맞은 것으로 보이면 true
func attack_hit(by: Racer, o: Racer, st: float, push: float, up: float) -> bool:
	if not o.local:
		return net.send_hit(by, o, st, push, up)
	var res := o.hit(st, push, up, by)
	hit_result(by, o, res)
	return res != "" and res != "dodge"


## 공격의 결과가 정해졌다
func hit_result(by: Racer, o: Racer, res: String) -> void:
	if o.local and res != "" and res != "dodge":
		o.v *= 0.6
	if not by.local or res == "" or res == "dodge":
		return
	by.nitro = minf(1.0, by.nitro + Cfg.NITRO_HIT_GAIN)
	by.stats.landed += 1
	if res == "ride" and by.ride == null:
		by.ride = o
		by.ride_t = Cfg.RIDE.time
		by.immune = Cfg.RIDE.time + 0.8
		by.y = maxf(by.y, 0.3)
		by.stats.rides += 1
	if by.me:
		sfx.hit()
		freeze(Cfg.FEEL.hit_stop * (1.4 if res == "fly" or o.launched else 1.0))


## 올라탄 카피바라가 내렸다
func ride_over(o: Racer) -> void:
	if o.local:
		o.ridden_t = 0.0


## 서로 밀기: 무거운 쪽이 이긴다. 각자 자기 컴퓨터의 선수만 밀린다
func _interact() -> void:
	for i in racers.size():
		for j in range(i + 1, racers.size()):
			var a := racers[i]
			var b := racers[j]
			if not a.local and not b.local:
				continue
			var ds := b.s - a.s
			var ln: float = a.F.len + b.F.len
			if absf(ds) > ln:
				continue
			if not a.fly.is_empty() or not b.fly.is_empty() or a.ride or b.ride or a.fall > 0.0 or b.fall > 0.0 or a.finished or b.finished:
				continue
			var du := b.u - a.u
			var reach: float = a.F.half + b.F.half + 0.25
			if absf(du) > reach:
				if absf(du) < reach + Cfg.FEEL.near_dist and absf(a.v - b.v) > 2.5:
					var q := a if a.v > b.v else b
					if q.local:
						q.near_miss(q.world_pos())
				continue
			if absf(a.y - b.y) > 1.4:
				continue
			var dir := signf(du) if du != 0.0 else -1.0
			var push: float = (reach - absf(du)) * 6.0
			var m: float = a.F.mass + b.F.mass
			if a.local:
				a.u_vel -= dir * push * b.F.mass / m
			if b.local:
				b.u_vel += dir * push * a.F.mass / m


## 소가 치고 지나간다. 코끼리와 티라노는 오히려 소를 날려 보낸다
func _herd_hits() -> void:
	var H := Cfg.HERD
	for hi in track.herds.size():
		var h: Dictionary = track.herds[hi]
		if h.rest > 0.0:
			continue
		for r in racers:
			if not r.local or r.fall > 0.0 or r.finished or absf(r.s - h.s) > (130.0 if h.along else 12.0):
				continue
			var F := r.F
			for ci in h.cows.size():
				var c: Dictionary = h.cows[ci]
				if c.fly != 0.0 or absf(r.s - c.s) > F.len + 0.7 or r.y > 1.6:
					continue
				var gap: float = absf(r.u - c.u)
				if gap > F.half + 1.25:
					if not F.crush and gap < F.half + 1.25 + Cfg.FEEL.near_dist and r.v > r.top * 0.5:
						r.near_miss(Course.P(c.s, c.u, Course.ground_h(c.s, c.u)))
					continue
				if F.crush:
					var vu: float = h.dir * 3.0 + (signf(c.u - r.u) if c.u != r.u else 1.0) * 7.0
					fling_cow(hi, ci, vu)
					if net:
						net.tell_cow(hi, ci, vu)
					if r.me:
						sfx.crush()
						sfx.moo()
						shake = maxf(shake, 0.25)
				elif r.hit(H.stun, ((signf(r.u - c.u) if r.u != c.u else 1.0) if h.along else h.dir) * H.fling, H.up, null) not in ["", "dodge"]:
					r.v *= 0.15 if h.along else 0.5
					r.stats.cow_hits += 1
					if r.me:
						sfx.moo()


func fling_cow(hi: int, ci: int, vu: float) -> void:
	track.fling_cow(hi, ci, vu)
	var c: Dictionary = track.herds[hi].cows[ci]
	fx.burst(Course.P(c.s, c.u, Course.ground_h(c.s, c.u)), 10, 0xffffff, 7, 0.3, 0.6)


func break_obst(i: int, by: Racer) -> void:
	var o: Dictionary = track.obst[i]
	if not o.alive:
		return
	track.break_obst(o, fx)
	sfx.smash(o)
	if net and by.local:
		net.tell_break(i)
