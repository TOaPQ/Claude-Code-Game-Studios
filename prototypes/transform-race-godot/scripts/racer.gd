# PROTOTYPE - NOT FOR PRODUCTION
# 선수 한 명의 달리기 계산. 브라우저판 stepRacer() 를 식과 숫자 그대로 옮겼다.
# 세 가지로 움직인다:
#   사람이 모는 선수 (human)    카트식 조향, 버튼 드리프트 3단계와 미니 터보, 부스터, 점프, 공격
#   컴퓨터 선수                 Ai.control() 이 좌우 조향과 점프와 공격을 정한다
#   다른 사람 화면의 선수 (local = false)   계산하지 않고, 받은 상태를 지금 시각까지 이어 그린다
class_name Racer
extends RefCounted

var id := 0
var name := "나"
var color := 0xe5342b
var human := true # 사람이 모는가
var auto := false # 사람 자리지만 컴퓨터가 몬다 (시험용)
var local := true # 이 화면에서 계산하는가
var me := false # 카메라가 따라가는 선수인가
var peer := 1 # 온라인에서 이 선수를 계산하는 사람의 번호

var form := "human"
var F: Dictionary
var top := 0.0 # 이 모습의 최고 속도 (PACE 곱한 값)

# 자리와 속도
var s := 4.0
var u := 0.0
var y := 0.0
var lift := 0.0 # 점프대 오르막을 타고 있는 높이
var vy := 0.0
var u_vel := 0.0
var v := 0.0
var lat_v := 0.0
var thr := 0.0
var use_head := true # 머리 방향으로 달리는가 (사람). 컴퓨터 선수는 길을 따라가며 옆으로 움직인다
var head := 0.0
var face := 0.0
var turn_now := 0.0
var steer_now := 0.0
# 드리프트와 가속
var drifting := false
var turn_dir := 0.0
var drift_c := 0.0
var drift_in := 0.0
var drift_bias_now := 0.0
var drift_mix := 0.0
var gait_c := 0.0 # 그림의 걸음 수 (소수점 아래 = 걸음 안의 박자). 그리는 쪽(view.gd)이 채우고 발소리가 읽는다
var mark_t := 0.0
var turbo_t := 0.0
var turbo_amt := 0.0
var wall_k := 1.0
var wall_t := 0.0
var scrape_until := 0.0
var nitro := 0.0
var nitro_t := 0.0
var nitro_max := 1.0 # 이번 부스터의 전체 길이 (게이지 그림용)
var trail_t := 0.0
var lean_f := 0.0 # 앞으로 숙인 각도 (그림용)
var boost_t := 0.0 # 가속 발판
var surge := 0.0 # 변신 직후 가속
var burst_t := 0.0 # 통나무를 깨끗이 넘은 가속
var draft_t := 0.0 # 앞 선수 뒤에 붙어 있던 시간 (바람막이)
var draft_out := 0.0
var sling_t := 0.0
var mud := false
# 접지와 벽
var gq := 0.0 # 방금 꺾은 각. 버티는 힘만큼씩 도로 비워진다
var under := 0.0 # 꺾고 싶은데 못 꺾이는 정도 (0..1): 발이 바깥으로 밀린다
var crash_t := 0.0 # 벽에 박았거나 움찔해서 속도가 안 붙는 동안
var crash_cd := 0.0
var crashes := 0
var crash_n := 0 # 벽에 박는 장면이 나온 수 (온라인 상대까지). 소리가 이것을 본다
var bump := 0.0 # 부딪혀 비틀거리는 그림
var bump_sd := 1.0
# 맞고 때리기
var stun := 0.0
var immune := 0.0
var v_keep := 0.0
var spin := 0.0
var launched := false
var cd := 1.5 # 다음 공격까지
var cd_max := 0.8
var wind := 0.0 # 공격 예고 동작
var wind_t0 := 0.3 # 예고 동작의 전체 길이
var atk_to: Racer = null # 공격을 누른 순간 정한 상대
var hit_t := -99.0 # 마지막으로 선수의 공격에 맞은 때
var wind_form := ""
var sk_t := 0.0 # 공격 동작
var sk_form := ""
var atk_n := 0 # 지금까지 공격한 횟수 (소리가 본다)
var aim := 0.0
var dodge_t := 0.0
var dodge_cd := 0.0
var near_cd := 0.0
var fly := {} # 맞고 날아가는 중 {t, T, side, H, D, s0, land}
var fly_u := 0.0
var ride: Racer = null # 카피바라가 올라탄 상대
var ride_t := 0.0
var ridden_t := 0.0
# 그 밖
var fall := 0.0
var falls := 0
var air_t := 0.0
var air_ramp := false
var pop := 0.0
var cleared_log := false
var last_obst := -1
var next_gate := 0
var fork_side := 0.0
var skill_held := false
var finished := false
var finish_t := 0.0
var rank := 1
var lap := 1
var pace := 1.0
var ai := {}
var stats := {}

var race: Race
var track: Track
var fx: Fx
var sfx: Sfx


func _init(r: Race, index: int) -> void:
	race = r
	track = r.track
	fx = r.fx
	sfx = r.sfx
	id = index
	set_form("human", true)
	reset()


func set_form(key: String, silent: bool = false) -> void:
	form = key
	F = Cfg.form(key)
	top = Cfg.speed(key)
	if silent:
		return
	pop = Cfg.POP_T
	surge = Cfg.SURGE.time
	cd = minf(cd, 0.6)
	morph_fx()


## 변신하는 순간: 흰 조각과 내 색 조각이 터지고, 옆 선수가 밀린다
func morph_fx() -> void:
	var p := world_pos() + Vector3(0, 1, 0)
	fx.burst(p, 26, 0xffffff, 7, 0.4, 0.6)
	fx.burst(p, 14, color, 9, 0.3, 0.7)
	for o in race.racers:
		if o != self and o.local and o.fall <= 0.0 and absf(o.s - s) < 3.0 and absf(o.u - u) < 2.8:
			o.u_vel += (signf(o.u - u) if o.u != u else 1.0) * 9.0
	if me:
		race.flash(str(F.name) + "!", Color("f2b90f"))


func reset() -> void:
	var G := Cfg.GRID
	var col: float = id % int(G.row) - (G.row - 1) / 2.0
	s = G.s0 + (id % 2) * G.stagger + (G.back if race.racers.size() > int(G.row) and id < int(G.row) else 0.0)
	u = col * G.gap
	y = 0.0; lift = 0.0; vy = 0.0; u_vel = 0.0; v = 0.0; lat_v = 0.0; thr = 0.0; turn_now = 0.0; steer_now = 0.0
	drifting = false; turn_dir = 0.0; drift_c = 0.0; drift_in = 0.0; drift_bias_now = 0.0; drift_mix = 0.0
	mark_t = 0.0; turbo_t = 0.0; turbo_amt = 0.0; wall_k = 1.0; wall_t = 0.0; scrape_until = 0.0
	nitro = 0.0; nitro_t = 0.0; trail_t = 0.0; lean_f = 0.0; boost_t = 0.0; surge = 0.0; burst_t = 0.0; draft_t = 0.0; draft_out = 0.0; sling_t = 0.0; mud = false
	nitro_max = 1.0; gq = 0.0; under = 0.0; crash_t = 0.0; crash_cd = 0.0; crashes = 0; bump = 0.0; cd_max = Cfg.ATTACK.cd; atk_to = null; hit_t = -99.0
	stun = 0.0; immune = 0.0; v_keep = 0.0; spin = 0.0; launched = false; cd = 1.5; wind = 0.0; wind_form = ""; sk_t = 0.0; sk_form = ""; aim = 0.0
	dodge_t = 0.0; dodge_cd = 0.0; near_cd = 0.0; fly = {}; fly_u = 0.0; ride = null; ride_t = 0.0; ridden_t = 0.0
	fall = 0.0; falls = 0; air_t = 0.0; air_ramp = false; pop = 0.0; cleared_log = false; last_obst = -1; next_gate = 0; fork_side = 0.0
	skill_held = false; finished = false; finish_t = 0.0; lap = 1; rank = id + 1
	stats = {drifts = 0, turbos = 0, nitros = 0, scrape = 0.0, attacks = 0, landed = 0, hits = 0, crushed = 0, tripped = 0, boosts = 0, jumps = 0, cow_hits = 0, dodges = 0, shortcuts = 0, rides = 0, bolts = 0}
	use_head = human
	pace = 1.0 if human else race.rnd(0.97, 1.0)
	ai = Ai.fresh(self) if auto or not human else {}
	set_form("human", true)
	head = Course.road_a(s)
	face = head if use_head else 0.0


func world_pos() -> Vector3:
	return Course.P(s, u + fly_u, Course.ground_h(s, u) + y + lift)


## 생물은 불꽃을 내지 않는다
func living() -> bool:
	return form in Cfg.LIVING


## 짧은 가속 (드리프트, 출발)
func turbo(t: Array) -> void:
	turbo_amt = maxf(turbo_amt if turbo_t > 0.0 else 0.0, t[0])
	turbo_t = maxf(turbo_t, t[1])
	var p := world_pos() + Vector3(0, 0.4, 0)
	var K := Fx.body_scale(F)
	if living():
		fx.burst(p, 7, fx.dust_color, 6, 0.24 * K, 0.45, 0.25, null, "puff")
	else:
		fx.burst(p, 14, 0xffb23a, 8, 0.2 * K, 0.4, 1.0, null, "spark")
		fx.burst(p, 3, 0xfff2d8, 5, 0.16 * K, 0.35, 1.0, null, "puff")
	if me:
		race.shake = maxf(race.shake, 0.12)
	stats.turbos += 1


func drift_fire() -> void:
	var R := Cfg.RACE
	if drift_c >= R.t1:
		turbo(R.turbo3 if drift_c >= R.t3 else (R.turbo2 if drift_c >= R.t2 else R.turbo1))
		stats.drifts += 1
	drift_c = 0.0


## 부스터: 게이지가 가득 찼을 때만 터진다
func try_nitro() -> bool:
	if nitro < 1.0 or stun > 0.0 or fall > 0.0 or finished or race.state == "count":
		return false
	nitro = 0.0
	nitro_t += Cfg.NITRO.time
	nitro_max = nitro_t
	nitro_start_fx()
	if me:
		sfx.fire()
		race.shake = maxf(race.shake, 0.45)
		race.fov_kick = 1.0
	stats.nitros += 1
	return true


## 관문에 걸린 번개를 지나갔다: 모아 둔 게이지와 상관없이 그 자리에서 부스터가 터진다. 1등과 멀수록 길다
func take_bolt() -> void:
	var k := race.catch_gain(self)
	if k <= 0.0 or stun > 0.0 or fall > 0.0 or not fly.is_empty():
		return
	nitro_t = maxf(nitro_t, Cfg.CATCH_UP.time * k)
	nitro_max = nitro_t
	crash_t = 0.0
	stats.bolts += 1
	bolt_fx(k)
	if me:
		sfx.fire()
		race.shake = maxf(race.shake, 0.3)
		race.fov_kick = 1.0


func bolt_fx(k: float) -> void:
	var p := world_pos() + Vector3(0, 1.2, 0)
	fx.burst(p, 10 + roundi(k * 14.0), 0xffe14a, 11, 0.18, 0.45, 1.0, null, "spark")
	fx.burst(p, 8, 0xffe14a, 8, 0.24, 0.5)


## 벽에 쾅: 튕겨 나오고 한동안 느리다. sd = 벽이 있는 쪽
func crash_wall(sd: float) -> void:
	var C := Cfg.CRASH
	v *= C.keep
	crash_t = C.hold
	crash_cd = C.cd
	u_vel = -sd * C.back
	head = Course.road_a(s) - sd * 0.12
	gq = 0.0; drifting = false; drift_c = 0.0; turbo_t = 0.0; nitro_t = 0.0; sling_t = 0.0; boost_t = 0.0
	crashes += 1
	bump_sd = sd
	bump = C.bump
	crash_fx()
	if me:
		race.shake = maxf(race.shake, 0.6)
		race.freeze(0.06)


func crash_fx() -> void:
	crash_n += 1
	var p := Course.P(s, u + bump_sd * F.half, Course.ground_h(s, u) + 0.7)
	var K := Fx.body_scale(F)
	var m := Course.lap_s(s)
	var at_log := false # 굽이 바깥의 통나무 벽에 박으면 빨간 조각이 튄다
	for c in Course.corners:
		at_log = at_log or (c.sg == -bump_sd and m > c.a - 8.0 and m < c.b + 8.0)
	fx.burst(p, 16, 0xe0402c if at_log else fx.dust_color, 9, 0.3, 0.6)
	fx.burst(p, 10, 0xfff0d6, 8, 0.26, 0.6)
	fx.burst(p, 8, 0xf6f1e6, 6, 0.4 * K, 0.5, 0.4, null, "puff")
	fx.glow_at(p, 0xffffff, 3.0 * K, 0.12)


func nitro_start_fx() -> void:
	if living(): # 발 양옆에서 흙먼지가 확 인다
		for sd in [-1.0, 1.0]:
			fx.burst(fx.behind(self, F.len * 0.6, sd * F.half, Course.ground_h(s, u) + y + 0.12), 4, fx.dust_color, 4, 0.3 * Fx.body_scale(F), 0.5, 0.25, null, "puff")
	else:
		_ignite_fx()


## 부스터가 터지는 순간의 불꽃 (생물이 아닌 모습만)
func _ignite_fx() -> void:
	var gy := Course.ground_h(s, u) + y
	var K := Fx.body_scale(F)
	var p := fx.behind(self, F.len + 0.5, 0.0, gy + 0.3)
	# 터지는 순간: 큰 번쩍임, 둥글게 퍼지는 불똥과 연기 고리
	fx.glow_at(p, 0x8fdcff, 2.6 * K, 0.22)
	fx.glow_at(p, 0xffffff, 1.3 * K, 0.14)
	for i in 26:
		var a := i / 26.0 * TAU
		fx.burst(p, 1, 0x6fd6ff if i % 3 else 0xffffff, 0, 0.16, 0.4, 0, null, "spark")
		var q = fx.last("spark")
		if q:
			q.v = Vector3(cos(head) * cos(a) * 9.0 - sin(head) * 5.0, sin(a) * 9.0 + 2.0, sin(head) * cos(a) * 9.0 + cos(head) * 5.0)
	for i in 5: # 연기는 낮게, 옆으로 퍼진다
		var a := i / 4.0 * PI
		fx.burst(fx.behind(self, F.len + 0.4, cos(a) * 0.4, gy + 0.15), 1, 0xe8f6ff, 0, 0.28 * K, 0.45, 0, null, "puff")
		var q = fx.last("puff")
		if q:
			q.v = Vector3(cos(head) * cos(a) * 7.0, sin(a) * 1.2, sin(head) * cos(a) * 7.0)


func try_jump() -> bool:
	if F.jump > 0.0 and y <= 0.001 and stun <= 0.0 and fall <= 0.0:
		vy = F.jump
		y = 0.01
		if me:
			sfx.jump()
		return true
	return false


## 짧은 예고 동작 뒤에 때린다 (상대가 보고 피할 수 있다)
func try_attack(to: Racer = null) -> bool:
	if cd > 0.0 or wind > 0.0 or stun > 0.0 or fall > 0.0 or finished or ride != null or race.state == "count":
		return false
	wind_t0 = Cfg.ATTACK.wind if human else Cfg.ATTACK.ai_wind
	wind = wind_t0
	wind_form = form
	if to == null and me and race.shown != null and race.shown.hittable(): # 화면에 네모 표시가 뜬 바로 그 상대
		to = race.shown
	atk_to = to if to != null else race.zone_target(self)
	return true


## 지금 때리면 맞는 상대인가
func hittable() -> bool:
	return not (immune > 0.0 or not fly.is_empty() or fall > 0.0 or finished or ride != null)


## 모습마다 동작만 다르고 판정은 같다. 사람은 정해 둔 상대를 무조건 맞히고, 컴퓨터는 상대가 아직 범위 안에 있어야 맞힌다
func do_attack() -> void:
	if cd > 0.0 or stun > 0.0 or fall > 0.0 or finished:
		return
	var A := Cfg.ATTACK
	var landed := false
	var o := atk_to
	if human and (o == null or not o.hittable()):
		o = race.zone_target(self)
	attack_fx()
	if o != null and (o.hittable() if human else race.in_zone(self, o, A.lock)):
		race.strike(self, o)
		var du := o.u - u
		if race.attack_hit(self, o, A.stun, signf(du if du != 0.0 else race.rnd(-1, 1)) * A.fling, A.up):
			landed = true
			if A.hit_boost > 0.0 and form != "capybara": # 맞히면 짧게 치고 나간다
				nitro_t = maxf(nitro_t, A.hit_boost)
				nitro_max = nitro_t
				if me:
					race.fov_kick = 1.0
	sk_t = Cfg.SKILL_T[form]
	sk_form = form
	cd_max = (A.cd_hit if landed else A.cd) if human else A.ai_cd
	cd = cd_max
	stats.attacks += 1


func attack_fx() -> void:
	atk_n += 1
	if atk_to != null:
		return
	var fs: float = s + F.len + 1.5
	fx.glow_at(Course.P(fs, u, Course.ground_h(fs, u) + 0.8), 0xffffff, 1.2 + F.half * 0.5, 0.1)


## 맞았다. by = 때린 선수 (소나 장애물이면 null), by_form = 때린 순간의 모습. 돌려주는 값: "" 안 맞음, "dodge" 피함, "shrug" 움찔, "ride" 카피바라가 올라탐, "fly" 날아감, "hit" 넘어짐
func hit(st: float, push: float, up: float, by: Racer, by_form: String = "") -> String:
	if immune > 0.0 or fall > 0.0 or finished or ride != null:
		return ""
	var E := Cfg.FEEL
	var sure := by != null and by.human # 사람이 네모 표시를 보고 누른 공격은 피할 수 없다. 컴퓨터 선수의 공격은 뛰어서 피할 수 있다
	if not sure and (dodge_t > 0.0 or (by != null and not human and race.rnd() < E.ai_dodge)): # 피했다: 잠깐 무적이고 부스터가 찬다
		dodge_t = 0.0
		immune = 0.6
		nitro = minf(1.0, nitro + E.dodge_gain)
		stats.dodges += 1
		u_vel += signf(push if push != 0.0 else race.rnd(-1, 1)) * 5.0
		fx.burst(world_pos() + Vector3(0, 1, 0), 10, 0xffffff, 7, 0.22, 0.4)
		if me:
			sfx.jump()
		return "dodge"
	if by != null and by_form == "":
		by_form = by.form
	var k: float = clampf(sqrt(Cfg.form(by_form).mass / F.mass), E.k_min, E.k_max) if by != null else 1.0 # 덩치 차이만큼 멀리 날아간다
	st = clampf(st * E.stun_mul, E.stun_min, E.stun_max)
	push = clampf(push * k, -E.push_max, E.push_max)
	up = minf(E.up_max, maxf(up, 4.0) * k) if up > 0.0 or k > 1.5 else 0.0
	v_keep = absf(v) * E.keep_v
	launched = k > 1.25 and up > 6.0
	stun = st
	immune = Cfg.IMMUNE
	u_vel += push
	if up > 0.0:
		vy = up
		y = maxf(y, 0.05)
	wind = 0.0
	spin = -1.0 if race.rnd() < 0.5 else 1.0
	stats.hits += 1
	if by != null:
		hit_t = race.t
	var out := "hit"
	var size_d := Cfg.size_diff(by_form, form) if by != null else 0
	if by != null and by_form == "capybara" and by.ride == null: # 카피바라: 날리지 않고 올라탄다
		ridden_t = Cfg.RIDE.time
		stun = 0.0; vy = 0.0; u_vel = 0.0; v_keep = 0.0; launched = false
		immune = Cfg.RIDE.time + 0.3
		out = "ride"
	elif by != null and size_d <= -int(Cfg.SIZE.shrug): # 훨씬 큰 상대는 날아가지 않고 움찔만 한다
		stun = Cfg.SIZE.shrug_stun
		vy = 0.0; launched = false; v_keep = 0.0; nitro_t = 0.0; turbo_t = 0.0
		v *= Cfg.SIZE.shrug_keep
		crash_t = Cfg.SIZE.shrug_slow
		out = "shrug"
	elif by != null: # 선수의 공격에 맞았다: 바로 위로 솟았다가 멈춘 채 떨어진다
		fly = fly_plan(st, push if push != 0.0 else spin, k, size_d)
		stun = fly.T
		immune = fly.T + Cfg.IMMUNE
		vy = 0.0; u_vel = 0.0; launched = false; drifting = false; drift_c = 0.0
		out = "fly"
	hit_fx()
	if me:
		race.shake = maxf(race.shake, 0.5)
		sfx.hit()
		race.freeze(E.hit_stop)
	return out


## 날아가는 길. 때린 사람의 화면에서도 같은 식으로 먼저 그려 본다 (NetRace.send_hit)
func fly_plan(st: float, push: float, k: float, size_d: int) -> Dictionary:
	var Y := Cfg.FLY
	var T: float = clampf(Y.time + st * Y.per_stun, Y.t_min, Y.t_max) * clampf(1.0 + Cfg.SIZE.fly_k * size_d, Cfg.SIZE.fly_min, Cfg.SIZE.fly_max)
	var W := Course.half_w(s)
	return {t = T, T = T, side = signf(push), H = Y.height + Y.height_k * minf(2.0, k), D = Y.out, s0 = s, land = clampf(u, -W + 2.0, W - 2.0)}


func hit_fx() -> void:
	var p := world_pos() + Vector3(0, 1, 0)
	fx.burst(p, 10, 0xfff2a0, 11, 0.13, 0.35, 1.0, null, "spark")
	if not fly.is_empty():
		fx.glow_at(p, 0xffffff, 5, 0.22)
		fx.glow_at(p, 0xffd84a, 3.2, 0.3)
		fx.burst(p, 16, 0xffd84a, 13, 0.16, 0.4, 1.0, null, "spark")
		race.shake_near(self, 60.0, 0.4)
	elif launched:
		fx.burst(p, 14, 0xffffff, 12, 0.3, 0.6)
		race.shake_near(self, 60.0, 0.35)


## 아슬아슬하게 스쳐 지나가면 부스터가 조금 찬다
func near_miss(p: Vector3) -> void:
	if near_cd > 0.0 or stun > 0.0 or fall > 0.0 or finished or immune > 0.0 or race.state != "run":
		return
	near_cd = Cfg.FEEL.near_cd
	nitro = minf(1.0, nitro + Cfg.FEEL.near_gain)
	if me:
		fx.burst(p, 8, 0x6fd6ff, 6, 0.22, 0.4)
		sfx.swish()


# ───────── 한 걸음 ─────────

## inp: {up, down, left, right, drift, boost, skill, attack} (눌렀는지). 컴퓨터 선수는 쓰지 않는다
func step(dt: float, inp: Dictionary) -> void:
	immune = maxf(0.0, immune - dt); cd = maxf(0.0, cd - dt); burst_t = maxf(0.0, burst_t - dt); surge = maxf(0.0, surge - dt)
	pop = maxf(0.0, pop - dt); boost_t = maxf(0.0, boost_t - dt); nitro_t = maxf(0.0, nitro_t - dt); sk_t = maxf(0.0, sk_t - dt)
	dodge_t = maxf(0.0, dodge_t - dt); dodge_cd = maxf(0.0, dodge_cd - dt); near_cd = maxf(0.0, near_cd - dt); ridden_t = maxf(0.0, ridden_t - dt)
	crash_t = maxf(0.0, crash_t - dt); crash_cd = maxf(0.0, crash_cd - dt); bump = maxf(0.0, bump - dt)
	if ride != null and _ride_step(dt):
		return
	if not fly.is_empty():
		_fly_step(dt)
		return
	if fall > 0.0:
		_fall_step(dt)
		return
	var R := Cfg.RACE
	var running: bool = race.state != "count"
	var fwd := 0.0
	var steer := 0.0
	if running and not finished:
		if human and not auto:
			fwd = _human(dt, inp)
		else:
			use_head = false
			head = Course.road_a(s)
			thr = minf(1.0, thr + Cfg.THROTTLE.accel * dt)
			fwd = thr
			steer = Ai.control(self, dt)
			steer = Ai.corner(self, dt, steer)
	if stun > 0.0:
		stun = maxf(0.0, stun - dt)
		steer = 0.0
		fwd = maxf(fwd, 0.2)
	if wind > 0.0:
		if stun > 0.0:
			wind = 0.0
		else:
			wind -= dt
			if wind <= 0.0:
				wind = 0.0
				if form == wind_form:
					do_attack()

	# 속도
	var target := 0.0
	if running and not finished:
		if fwd >= 0.0:
			var add := 0.0
			if burst_t > 0.0: add += Cfg.LAND_BURST.add
			if surge > 0.0: add += Cfg.SURGE.add
			if boost_t > 0.0: add += Cfg.BOOST.add
			if nitro_t > 0.0: add += Cfg.NITRO.boost
			var mul: float = (turbo_amt if turbo_t > 0.0 else 0.0) + (R.draft if draft_t >= R.draft_need else 0.0) + (R.sling if sling_t > 0.0 else 0.0)
			target = (top * pace * _pack_k() + add * Cfg.PACE + top * mul) * (R.drift_v if drifting else 1.0) * wall_k * (Cfg.MUD_SLOW if mud else 1.0) * (Cfg.RIDE.slow if ridden_t > 0.0 else 1.0) * fwd
		else:
			target = top * Cfg.THROTTLE.reverse_speed * fwd
		if stun > 0.0:
			target *= Cfg.STUN_SPEED
		target = minf(target, top * R.cap)
		if crash_t > 0.0:
			target = minf(target, top * Cfg.CRASH.cap)
		if ai.get("slow", false):
			target *= Cfg.AI_BEND.slow
		if turbo_t > 0.0:
			turbo_t -= dt
			_turbo_fx(dt)
		if sling_t > 0.0:
			sling_t -= dt
		if wall_t > 0.0:
			wall_t -= dt
			wall_k = maxf(R.wall_floor_slow if F.turn < 1.0 else R.wall_floor, wall_k - R.wall_decay * dt)
		else:
			wall_k = minf(1.0, wall_k + R.wall_back * dt)
		_draft_step(dt)
	v += clampf(target - v, -40.0 * dt, F.accel * Cfg.ACCEL * (2.0 if nitro_t > 0.0 else 1.0) * dt)
	if me and nitro_t <= 0.0 and stun <= 0.0 and not finished:
		_wind_fx(dt)
	if v_keep > 0.0: # 맞아도 멈추지 않고 속도만 깎인다
		if stun > 0.0:
			v = maxf(v, minf(v_keep, top))
		else:
			v_keep = 0.0
	if running: # 부스터 게이지
		if nitro_t <= 0.0 and v > top * 0.6 and stun <= 0.0:
			nitro = minf(1.0, nitro + dt / (Cfg.NITRO.fill_slow if human and not auto else Cfg.NITRO.fill) + (dt * R.draft_nitro if draft_t >= R.draft_need else 0.0))
		if nitro_t > 0.0:
			_nitro_fx(dt)
		if auto or not human:
			Ai.nitro(self, dt)
	var prev_s := s
	var road := Course.road_a(s)
	s = maxf(-30.0, s + v * (cos(head - road) if use_head else 1.0) / Course.per_m(s, u) * dt)
	var s_vel := (s - prev_s) / dt
	if s <= -30.0 and v < 0.0:
		v = 0.0
		thr = maxf(thr, 0.0)
	# 좌우
	u_vel *= exp(-5.0 * dt)
	steer_now = lerpf(steer_now, steer, 1.0 - exp(-12.0 * dt))
	lat_v = v * sin(head - road) if use_head else steer_now * F.steer
	u += (lat_v + u_vel) * dt
	var W := Course.half_w(s)
	var rg := Course.ridge(s)
	if use_head and drift_mix > 0.01: # 드리프트 중엔 바깥으로 밀린다 (능선에서는 안 밀림)
		u -= turn_dir * R.drift_slide * drift_mix * (1.0 - rg) * dt
	if track.in_fork(s): # 갈림길 가운데 울타리는 넘어갈 수 없다
		if fork_side == 0.0:
			fork_side = signf(u) if u != 0.0 else (-1.0 if race.rnd() < 0.5 else 1.0)
		var fl: float = Cfg.FORK.wall + F.half * 0.8
		if u * fork_side < fl:
			u = fork_side * fl
			if u_vel * fork_side < 0.0:
				u_vel = 0.0
	else:
		fork_side = 0.0
	if rg > 0.5:
		if absf(u) > W + 0.2 and y < 0.6:
			fall = Cfg.FALL_TIME
			falls += 1
			u_vel = signf(u) * 3.0
			if me:
				sfx.fall()
			return
	else:
		var lim: float = W - F.half - 0.3 + rg * 1.5
		if absf(u) > lim: # 세게 닿으면 박고, 스치면 긁는다: 속도가 깎이고 방향이 길 쪽으로 돌아온다
			var sd := signf(u)
			u = sd * lim
			u_vel = 0.0
			if use_head and v > 4.0 and lat_v * sd > Cfg.CRASH.vn and crash_cd <= 0.0:
				crash_wall(sd)
			elif use_head and v > 4.0 and lat_v * sd > 0.5:
				wall_t = 0.12
				head += clampf(wrapf(Course.road_a(s) - head, -PI, PI), -1.0, 1.0) * minf(1.0, 2.5 * dt)
				if fx.rand() < dt * 35.0:
					fx.burst(Course.P(s, u + sd * F.half, Course.ground_h(s, u) + 0.4), 1, fx.dust_color if fx.rand() < 0.5 else 0x6fae4a, 4, 0.25, 0.4)
				if scrape_until <= race.t:
					scrape_until = race.t + 0.25
					if me:
						sfx.scrape()
				stats.scrape += dt
	# 위아래
	air_t = air_t + dt if y > 0.0 else 0.0
	if y > 0.0 or vy > 0.0:
		vy -= Cfg.GRAVITY * (0.3 if F.glide and vy < 0.0 else 1.0) * dt
		y += vy * dt
		if y <= 0.0:
			_land()
	_pads(dt, prev_s)
	_obstacles(prev_s)
	_foot_dust(dt)
	# 변신 관문: 지금 모습만 빼고 무작위
	if next_gate < track.gates.size() and s >= track.gates[next_gate]:
		next_gate += 1
		if running:
			take_bolt()
		set_form(race.pick_form(self))
	# 바퀴 수와 결승
	if running and not finished:
		var now_lap := mini(Course.LAPS, int(s / Course.LAP) + 1)
		if now_lap > lap:
			lap = now_lap
			if me:
				race.flash("마지막 바퀴!" if lap == Course.LAPS else "%d바퀴째!" % lap, Color("ffd84a"))
		if s >= Course.LENGTH:
			finished = true
			finish_t = race.t - (clampf((s - Course.LENGTH) / maxf(s_vel, 1.0), 0.0, dt) if race.net else 0.0) # 온라인에서는 화면 빠르기가 달라도 공평하게 선을 넘은 순간을 잰다
			race.on_finish(self)


## 카피바라가 상대 등에 실려 가는 중. 내릴 때가 되면 앞으로 폴짝 내리고 부스터가 찬다
func _ride_step(dt: float) -> bool:
	var o := ride
	var up: float = Cfg.RIDE.top[o.form]
	ride_t -= dt
	if ride_t <= 0.0 or not o.fly.is_empty() or o.fall > 0.0 or o.finished or finished:
		ride = null
		race.ride_over(o)
		s = o.s + o.F.len + F.len + Cfg.RIDE.ahead
		var W := Course.half_w(s) - 1.0
		u = clampf(o.u, -W, W)
		y = up
		vy = Cfg.RIDE.hop
		v = maxf(o.v, top)
		head = Course.road_a(s)
		immune = 0.8
		nitro = maxf(nitro, Cfg.RIDE.nitro)
		if me:
			sfx.jump()
		return false
	s = o.s - o.F.len * 0.1
	u = o.u
	y = lerpf(y, o.y + up, 1.0 - exp(-10.0 * dt))
	fly_u = o.fly_u
	v = o.v
	head = o.head if o.use_head else Course.road_a(s)
	face = o.face + (0.0 if o.use_head else Course.road_a(o.s)) # 상대가 바라보는 쪽을 그대로 본다
	if not use_head:
		face = wrapf(face - Course.road_a(s), -PI, PI)
	vy = 0.0; stun = 0.0; nitro_t = 0.0; turbo_t = 0.0; drifting = false; drift_c = 0.0; drift_mix = 0.0; u_vel = 0.0; lat_v = 0.0
	return true


## 맞고 날아가는 중: 조종할 수 없고, 위로 솟았다가 내려온다
func _fly_step(dt: float) -> void:
	fly.t -= dt
	s = fly_s(fly.s0, fly.t / fly.T)
	last_obst = -1
	u += (fly.land - u) * minf(1.0, 3.0 * dt)
	fly_pose()
	v = 0.0
	stun = maxf(fly.t, 0.01)
	head = Course.road_a(s)
	nitro_t = 0.0
	fly_dust(dt)
	if fly.t <= 0.0:
		fly = {}
		fly_u = 0.0
		y = 0.0; vy = 0.0; u_vel = 0.0; stun = 0.0; v_keep = 0.0
		immune = Cfg.IMMUNE
		land_fx()


## 날아가는 동안의 길 위 자리. left = 남은 시간의 비율 (1 = 막 맞음, 0 = 내려옴)
static func fly_s(s0: float, left: float) -> float:
	return maxf(-20.0, s0 - Cfg.FLY.back * smoothstep(0.0, 1.0, 1.0 - left))


## 날아가는 동안의 높이와 옆으로 벗어난 거리 (fly.t 로 정해진다)
func fly_pose() -> void:
	var a := 1.0 - pow(absf(2.0 * clampf(1.0 - fly.t / fly.T, 0.0, 1.0) - 1.0), Cfg.FLY.hang)
	y = fly.H * a
	fly_u = fly.side * fly.D * pow(maxf(a, 0.0), 0.8)


func fly_dust(dt: float) -> void:
	if 1.0 - fly.t / fly.T < 0.22 and fx.rand() < dt * 30.0:
		fx.burst(world_pos() - Vector3(0, 1.2, 0), 1, 0xffffff, 0.6, 0.22 + F.half * 0.15, 0.35, 0.2, null, "puff")


func land_fx() -> void:
	var p := world_pos() + Vector3(0, 0.3, 0)
	fx.burst(p, 12, 0xf6f1e6, 7, 0.5, 0.6, 0.3, null, "puff")
	fx.burst(p, 8, fx.dust_color, 6, 0.25, 0.5)
	if me:
		race.shake = maxf(race.shake, 0.45)


## 절벽에서 떨어지는 중
func _fall_step(dt: float) -> void:
	fall -= dt
	y -= (8.0 + (Cfg.FALL_TIME - fall) * 20.0) * dt
	u += u_vel * dt * 0.5
	if fall <= 0.0:
		fall = 0.0; head = Course.road_a(s); u = 0.0; y = 0.0; vy = 0.0; u_vel = 0.0; stun = 0.0
		immune = Cfg.IMMUNE
		v = top * 0.6
		fx.burst(world_pos() + Vector3(0, 1, 0), 14, 0xffffff, 5, 0.35, 0.5)


## 사람의 조작. 돌려주는 값은 앞으로 가려는 정도 (-1..1)
func _human(dt: float, inp: Dictionary) -> float:
	var R := Cfg.RACE
	var T := Cfg.THROTTLE
	use_head = true
	var sk: bool = inp.down
	var w: bool = inp.up or (race.assist and not sk)
	# 자동차식: 위 가속, 아래 감속, 다 줄면 후진, 손을 떼면 천천히 줄어든다
	if w and not sk:
		thr = minf(1.0, thr + (T.brake if thr < 0.0 else T.accel) * dt)
	elif sk and not w:
		thr = maxf(-1.0, thr - (T.brake if thr > 0.0 else T.reverse) * dt)
	else:
		thr -= signf(thr) * minf(absf(thr), T.coast * dt)
	var fwd := thr
	# 카트식 조향: 달리는 방향을 꺾는다 (멈춰 있으면 거의 안 돈다, 후진 중엔 반대로)
	var turn := (1.0 if inp.right else 0.0) - (1.0 if inp.left else 0.0)
	turn_now = lerpf(turn_now, turn, 1.0 - exp(-10.0 * dt))
	var fast: bool = v > top * R.drift_min_v and stun <= 0.0
	var dk: bool = inp.drift
	# 버튼 드리프트 (마리오 카트, 카트라이더 방식): 방향키를 누른 채 드리프트 키를 누르고 있는 동안 모이고, 떼면 모은 만큼 터진다
	if not drifting and dk and turn != 0.0 and fast:
		drifting = true; turn_dir = turn; drift_c = 0.0
		if y <= 0.001: # 폴짝 뛰며 시작한다
			vy = Cfg.DRIFT_FEEL.hop
			y = 0.01
		drift_start_fx()
	if drifting and (not dk or not fast):
		if not dk:
			drift_fire()
		drift_c = 0.0
		drifting = false
	drift_in = 0.0
	if drifting:
		_drift_step(dt, turn)
	drift_mix = lerpf(drift_mix, 1.0 if drifting else 0.0, 1.0 - exp(-10.0 * dt))
	# 운전 보조 (T): 벽에 닿기 전에 살짝 돌려 준다
	if race.assist and not drifting and v > 3.0 and Course.ridge(s) < 0.5:
		var lim: float = Course.half_w(s) - F.half - 0.3
		var out := signf(u) * wrapf(head - Course.road_a(s), -PI, PI)
		if absf(u) > lim - R.assist_edge and out > -0.05:
			head -= signf(u) * minf(out + 0.12, R.assist_turn * dt)
	# 로켓 출발: 출발 신호 직후 0.3초 안에 새로 누르면
	if not race.start_used and race.go_at >= 0.0 and race.up_down_at >= race.go_at and race.up_down_at - race.go_at <= R.start_win:
		race.start_used = true
		turbo(R.start)
		thr = maxf(thr, 0.6)
	_grip(turn_now * F.turn * (1.0 - drift_mix) * clampf(absf(v) / 5.0, 0.15, 1.0) * (-1.0 if v < -0.5 else 1.0) * dt, dt)
	# 드리프트 중: 길을 따라 돌면서, 안쪽 키를 누르면 더 파고들고 바깥 키를 누르면 벌어진다
	if drift_mix > 0.01:
		var want: float = R.bias_in if drift_in > 0.0 else (R.bias_out if drift_in < 0.0 else R.drift_bias)
		drift_bias_now = lerpf(drift_bias_now, want, 1.0 - exp(-6.0 * dt))
		var d := wrapf(Course.road_a(s) + turn_dir * drift_bias_now - head, -PI, PI)
		head += d * (1.0 - exp(-R.drift_snap * dt)) * drift_mix
	head = wrapf(head, -PI, PI)
	if inp.boost:
		try_nitro()
	if inp.skill:
		if not skill_held:
			try_jump()
			if dodge_cd <= 0.0 and stun <= 0.0: # 점프 키는 공격을 피하는 키이기도 하다. 못 뛰는 모습은 살짝 들썩인다
				dodge_t = Cfg.FEEL.dodge_t
				dodge_cd = Cfg.FEEL.dodge_cd
				if F.jump <= 0.0 and y <= 0.001:
					vy = 3.0
					y = 0.01
				fx.burst(world_pos() + Vector3(0, 0.6, 0), 5, 0xffffff, 4, 0.18, 0.25)
		skill_held = true
	else:
		skill_held = false
	if inp.get("attack", false):
		try_attack()
	return fwd


## 꺾으려는 각 dh 가운데 바닥이 버텨 주는 만큼만 돈다. 짧게 피하는 것(burst 까지)은 그대로 돈다
func _grip(dh: float, dt: float) -> void:
	var cap: float = Cfg.GRIP.g * (0.85 + 0.3 * clampf((F.turn - 0.85) / 1.05, 0.0, 1.0)) / maxf(absf(v), 4.0) * dt
	var want := absf(dh)
	var sg := signf(dh)
	if want > cap:
		dh = sg * maxf(cap, minf(want, Cfg.GRIP.burst - gq * sg))
	gq += dh
	gq -= signf(gq) * minf(absf(gq), cap)
	head += dh
	under = lerpf(under, 0.0 if drifting or want < 1e-6 else clampf(1.0 - absf(dh) / want, 0.0, 1.0), 1.0 - exp(-9.0 * dt))


## 컴퓨터 선수가 드리프트로 굽이를 도는 동안 바깥 발밑의 먼지
func ai_drift_fx(dt: float) -> void:
	if y <= 0.05 and race.near(self, 70.0) and fx.rand() < dt * 30.0:
		fx.burst(fx.behind(self, F.len * 0.8, -turn_dir * F.half, Course.ground_h(s, u) + 0.12), 1, fx.dust_color, 2, 0.24 * Fx.body_scale(F), 0.5, 0.2, null, "puff")


func drift_start_fx() -> void:
	if me:
		sfx.hop()
	fx.burst(fx.behind(self, F.len * 0.7, -turn_dir * F.half, Course.ground_h(s, u) + 0.25), 4, 0xf6f1e6, 3, 0.3 * Fx.body_scale(F), 0.45, 0.3, null, "puff")


## 바람막이: 앞 선수 바로 뒤 3~20 m 에 0.7초 붙어 있으면 빨라지고, 빠져나오면 한 번 더 튀어 나간다
func _draft_step(dt: float) -> void:
	var R := Cfg.RACE
	var in_zone := false
	for o in race.racers:
		if o == self or o.finished or o.fall > 0.0:
			continue
		var ds := o.s - s
		if ds >= R.draft_min and ds <= R.draft_max and absf(o.u - u) < R.draft_w:
			in_zone = true
			break
	if in_zone and v > top * 0.6:
		draft_t += dt
		draft_out = 0.0
		for i in (2 if me else 0): # 양옆으로 바람 줄기가 흐른다. 다 붙으면 하늘색으로 바뀌고 빨라진다
			if fx.rand() < dt * (70.0 if draft_t >= R.draft_need else 30.0):
				_streak(fx.behind(self, -fx.rand(3, 15), (-1.0 if fx.rand() < 0.5 else 1.0) * fx.rand(1.0, 2.4), Course.ground_h(s, u) + fx.rand(0.3, 2.4)), 0xbfeaff if draft_t >= R.draft_need else 0xffffff, 0.07, fx.rand(2, 4), 0.26)
	else:
		draft_out += dt
		if draft_out > 0.15:
			if draft_t >= R.draft_need:
				sling_t = R.sling_t
				if me:
					sfx.sling()
			draft_t = 0.0


## 땅에 내려앉는 순간
func _land() -> void:
	y = 0.0
	vy = 0.0
	if launched:
		launched = false
		fx.burst(world_pos(), 10, fx.dust_color, 6, 0.3, 0.5)
	if air_ramp: # 점프대에서 오래 떠 있을수록 센 가속
		air_ramp = false
		if stun <= 0.0:
			var A: Array = Cfg.RACE.air
			if air_t >= 1.5:
				turbo(Cfg.RACE.turbo3)
			elif air_t >= A[1]:
				turbo(Cfg.RACE.turbo2)
			elif air_t >= A[0]:
				turbo(Cfg.RACE.turbo1)
		fx.burst(world_pos(), 24 if F.crush else 8, fx.dust_color, 9 if F.crush else 4, 0.4 if F.crush else 0.22, 0.6)
		if F.crush and race.near(self, 40.0):
			sfx.crush()
			race.shake = maxf(race.shake, 0.4)
	if cleared_log and form == "human" and stun <= 0.0:
		burst_t = Cfg.LAND_BURST.time
		if me:
			sfx.swish()
		fx.burst(world_pos(), 8, fx.dust_color, 4, 0.22, 0.4)
	cleared_log = false


## 발판: 가속, 진흙, 점프대
func _pads(dt: float, prev_s: float) -> void:
	lift = 0.0
	mud = false
	var lo := minf(prev_s, s)
	var hi := maxf(prev_s, s)
	for i in range(track.pad_from(lo), track.pads.size()):
		var p: Dictionary = track.pads[i]
		if p.s < lo - 6.0:
			continue
		if p.s > hi + 6.0:
			break
		if absf(u - p.u) > p.hw + F.half * 0.5:
			continue
		var rel: float = s - p.s
		var inside: bool = absf(rel) < p.len
		match p.type:
			"boost":
				if inside and y < 0.4:
					if boost_t <= 0.0:
						v += Cfg.BOOST.kick
						stats.boosts += 1
						fx.burst(world_pos(), 10, World.COL.yellow, 6, 0.25, 0.5)
						fx.burst(world_pos(), 6, fx.dust_color, 6, 0.26 * Fx.body_scale(F), 0.45, 0.25, null, "puff")
						if me:
							sfx.pad()
							sfx.fire()
							race.shake = maxf(race.shake, 0.4)
							race.fov_kick = 1.0
					boost_t = Cfg.BOOST.time
					if nitro_t <= Cfg.BOOST.nitro:
						nitro_t = Cfg.BOOST.nitro
						nitro_max = nitro_t
			"mud":
				if inside and y < 0.15 and not F.crush and not F.mud_proof:
					mud = true
					if fx.rand() < dt * 25.0:
						fx.burst(world_pos(), 1, 0x4a2c1a, 4, 0.25, 0.5)
			"ramp": # 오르막을 타고 끝에서 날아오른다
				if y > 0.001 or vy > 0.0:
					continue
				var H: float = Cfg.RAMP.height
				if inside:
					lift = H * clampf((rel + p.len) / (p.len * 2.0), 0.0, 1.0)
				if prev_s < p.s + p.len and s >= p.s + p.len and prev_s > p.s - p.len - 1.0:
					var sv := (s - prev_s) / dt
					if sv > Cfg.RAMP.min_speed:
						y = H
						vy = Cfg.RAMP.up + sv * Cfg.RAMP.per_speed
						lift = 0.0
						air_ramp = true
						stats.jumps += 1
						if me:
							sfx.jump()


## 통나무, 바위, 지름길. 모습마다 다르게 푼다
func _obstacles(prev_s: float) -> void:
	var lo := minf(prev_s, s)
	var hi := maxf(prev_s, s)
	for i in range(track.obst_from(lo), track.obst.size()):
		var o: Dictionary = track.obst[i]
		if o.s < lo - 2.0:
			continue
		if o.s > hi + 2.0:
			break
		if not o.alive or i == last_obst:
			continue
		var depth: float = 0.55 if o.type == "log" else o.hw * 0.8
		if not (lo - depth <= o.s and hi + depth >= o.s):
			continue
		var gap := absf(u - o.u)
		if gap > o.hw + F.half * 0.7:
			if not F.crush and y < 0.5 and v > top * 0.5 and gap < o.hw + F.half * 0.7 + Cfg.FEEL.near_dist:
				near_miss(Course.P(o.s, o.u, Course.ground_h(o.s, o.u) + 0.8))
			continue
		if o.sc: # 지름길: 맞는 모습이면 지나가며 길게 가속, 아니면 걸려 넘어진다
			var ok: bool = F.crush if o.type == "wall" else (F.mk <= Cfg.SHORTCUT.low_mk and y < 0.7 if o.type == "beam" else F.step_log or y > Cfg.SHORTCUT.jump_y)
			if ok:
				last_obst = i
				boost_t = maxf(boost_t, Cfg.SHORTCUT.boost_t)
				stats.shortcuts += 1
				if o.type == "wall":
					race.break_obst(i, self)
				fx.burst(world_pos(), 14, World.COL.yellow, 8, 0.28, 0.5)
				if me:
					sfx.pad()
				continue
			if o.type == "beam" and y > 2.6:
				last_obst = i
				continue
		if F.crush:
			race.break_obst(i, self)
			stats.crushed += 1
			continue
		if o.type == "log":
			if F.step_log:
				last_obst = i
				continue
			if y > 0.5:
				cleared_log = true
				last_obst = i
				continue
		elif y > 1.25:
			last_obst = i
			continue
		last_obst = i
		stun = maxf(stun, Cfg.OBSTACLE_STUN * F.stun_mul)
		spin = 1.0
		v *= 0.35
		vy = 4.0
		y = maxf(y, 0.05)
		stats.tripped += 1
		fx.burst(world_pos() + Vector3(0, 0.8, 0), 8, fx.dust_color, 5, 0.25, 0.5)
		if me:
			sfx.hit()
			race.shake = maxf(race.shake, 0.3)


# ───────── 효과 (다른 사람 화면에서도 그대로 부른다) ─────────

func _foot_dust(dt: float) -> void:
	if race.state == "count" or finished or absf(v) <= 6.0 or y > 0.0 or fx.rand() >= dt * (22.0 if F.crush else 7.0):
		return
	var off: float = (-1.0 if fx.rand() < 0.5 else 1.0) * (F.half - 0.3) if F.crush else fx.rand(-0.3, 0.3)
	fx.burst(Course.P(s - F.len, u + off, Course.ground_h(s, u) + 0.1), 1, fx.dust_color, 2.2, (0.3 if F.crush else 0.13) * Fx.body_scale(F) * (0.55 if me else 1.0), 0.24 if me else 0.45, 0.5) # 내 먼지는 화면을 덮지 않게 작고 짧게


func _turbo_fx(dt: float) -> void:
	for sd in [-1.0, 1.0]:
		if living():
			if y <= 0.3 and fx.rand() < dt * 22.0:
				fx.burst(fx.behind(self, F.len * 0.8, sd * F.half * 0.9, Course.ground_h(s, u) + 0.1), 1, fx.dust_color, 2.5, 0.2 * Fx.body_scale(F), 0.4, 0.2, null, "puff")
		elif fx.rand() < dt * 55.0:
			fx.jet(self, 0xff8a1a, 0.36 * Fx.body_scale(F), 0.38, sd)


func _drift_step(dt: float, turn: float) -> void:
	var R := Cfg.RACE
	var k0 := drift_c
	var inn := 1.0 if turn == turn_dir else (-1.0 if turn == -turn_dir else 0.0)
	var on_bend: bool = Course.kappa(s) * turn_dir >= R.drift_k
	drift_in = inn
	# 커브에서, 그리고 안쪽으로 꺾고 있을 때 더 빨리 모인다
	if (on_bend or inn > 0.0) and y <= 0.05:
		drift_c += dt * ((1.3 if inn > 0.0 else 1.0) if on_bend else 0.5)
	if on_bend and nitro_t <= 0.0: # 드리프트가 부스터 게이지를 채운다
		nitro = minf(1.0, nitro + dt * R.drift_nitro)
	drift_fx(dt, _tier(drift_c), _tier(k0))


## 미끄러지는 동안의 연기와 자국. tier = 모은 단계, was = 바로 전의 단계
func drift_fx(dt: float, tier: int, was: int) -> void:
	var R := Cfg.RACE
	var gy := Course.ground_h(s, u)
	# 뒷바퀴(뒷발) 두 곳. 드리프트 중 몸은 진행 방향보다 안쪽으로 틀어져 있으므로 '그려진 몸의 방향'(face) 기준으로 잡는다.
	# (진행 방향 기준으로 잡으면 연기가 몸 가운데 뒤, 배기구 자리에서 나온다: 2026-12-24 에 고친 것)
	var fc := face
	var half_off: float = maxf(F.half * 0.8, 0.28)
	var K := Fx.body_scale(F)
	var rear := func(sd: float, yy: float, back: float = 0.85) -> Vector3:
		return fx.behind(self, F.len * back, sd * half_off, gy + yy, fc)
	var bx := -sin(fc)
	var bz := cos(fc)
	var ox := cos(fc)
	var oz := sin(fc)
	if tier > was: # 단계가 오르는 순간: 번쩍 하고 불똥이 터진다
		for sd in [-1.0, 1.0]:
			fx.glow_at(rear.call(sd, 0.2), R.sparks[tier], 1.2 * K, 0.18)
			if living():
				fx.burst(rear.call(sd, 0.15), 4, R.sparks[tier], 4, 0.2 * K, 0.4, 0.3, null, "puff")
			else:
				fx.burst(rear.call(sd, 0.2), 12, R.sparks[tier], 7, 0.1, 0.35, 1.1, null, "spark")
	if y <= 0.05:
		mark_t -= dt
		if mark_t <= 0.0: # 바퀴 자국: 뒷바퀴마다 이어지는 띠
			mark_t = 0.05
			for sd in [-1.0, 1.0]:
				fx.skid(rear.call(sd, 0.1, 0.8), head, maxf(0.5, v * 0.075), maxf(0.2, F.half * 0.26), World.SKID, 4.0)
		for sd in [-1.0, 1.0]:
			if tier > 0:
				if fx.rand() < dt * 55.0: # 바퀴 닿는 곳이 단계 색으로 빛난다
					fx.glow_at(rear.call(sd, 0.12), R.sparks[tier], (0.34 + tier * 0.1 + fx.rand(0.14)) * K, 0.07)
				if not living() and fx.rand() < dt * (90.0 + tier * 40.0): # 작고 많은 불똥이 뒤 바깥으로 튄다
					fx.burst(rear.call(sd, 0.12), 1, 0xffffff if fx.rand() < 0.35 else R.sparks[tier], 5 + tier, 0.1 + tier * 0.015, 0.26 + tier * 0.04, 1.4, null, "spark")
					var q = fx.last("spark")
					if q:
						q.v.x += (bx * 1.2 + sd * ox * 0.5) * 2.2
						q.v.z += (bz * 1.2 + sd * oz * 0.5) * 2.2
			if fx.rand() < dt * Cfg.DRIFT_FEEL.dust: # 흙먼지: 미끄러지는 뒷발이 닿은 자리에서 생겨 커브 바깥쪽으로 날린다
				var smoke := 0xf6f1e6
				if tier > 0:
					var c := Geo.lin(0xf6f1e6).lerp(Geo.lin(R.sparks[tier]), Cfg.DRIFT_FEEL.tint).linear_to_srgb()
					smoke = (int(c.r * 255.0) << 16) | (int(c.g * 255.0) << 8) | int(c.b * 255.0)
				fx.burst(rear.call(sd, 0.12, 1.05), 1, smoke, 0.6, 0.26 * K, 0.6, 0.15, null, "puff")
				var q = fx.last("puff")
				if q:
					q.v.x += bx * 3.0 - turn_dir * ox * Cfg.DRIFT_FEEL.dust_out
					q.v.z += bz * 3.0 - turn_dir * oz * Cfg.DRIFT_FEEL.dust_out
					q.v.y += 1.2


func _tier(c: float) -> int:
	var R := Cfg.RACE
	return 3 if c >= R.t3 else (2 if c >= R.t2 else (1 if c >= R.t1 else 0))


func drift_tier() -> int:
	return _tier(drift_c) if drifting else 0


func _nitro_fx(dt: float) -> void:
	var gy := Course.ground_h(s, u)
	var k := minf(1.0, nitro_t / 0.4)
	for sd in [-1.0, 1.0]:
		if living(): # 불꽃 대신 발밑에서 흙먼지가 뒤 바깥으로 날린다
			if y <= 0.3 and fx.rand() < dt * 34.0:
				fx.burst(fx.behind(self, F.len * 0.8, sd * F.half * 0.9, gy + 0.1), 1, fx.dust_color, 1.5, 0.24 * Fx.body_scale(F), 0.5, 0.2, null, "puff")
				var dust = fx.last("puff")
				if dust:
					dust.v.x += -sin(head) * 4.0 + cos(head) * sd * 2.2
					dust.v.z += cos(head) * 4.0 + sin(head) * sd * 2.2
			continue
		if fx.rand() < dt * 90.0: # 가늘고 긴 불꽃 두 줄기를 몸 양옆으로 벌려 몸을 가리지 않게. 카메라가 4 m 뒤에 있어 2 m 남짓까지만 (더 길면 화면을 덮는다)
			fx.jet(self, 0x1f8cff, 0.56 * Fx.body_scale(F) * (0.6 + 0.4 * k) * fx.rand(0.85, 1.15), 0.45, sd * 1.5, 0.27, 0.85)
			if fx.rand() < 0.45: # 불꽃에서 뜯겨 뒤로 흩어지는 각진 조각
				fx.burst(fx.behind(self, F.len + 0.4, sd * F.half * 0.45, gy + y + 0.7), 1, 0xffffff if fx.rand() < 0.4 else 0x6fd0ff, 0, 0.17, 0.34, 0, null, "spark")
				var shard = fx.last("spark")
				if shard:
					var back := fx.rand(5, 10)
					var out: float = sd * fx.rand(0.5, 3.5)
					shard.v = Vector3(-sin(head) * back + cos(head) * out, fx.rand(3, 7), cos(head) * back + sin(head) * out)
		trail_t -= dt * 0.5
		if trail_t <= 0.0 and y <= 0.3: # 바닥에 남는 푸른 빛줄기
			fx.skid(fx.behind(self, F.len * 0.9, sd * F.half * 0.45, gy + 0.12), head, maxf(0.6, v * 0.06), 0.34, 0x7fd4ff, 0.55)
	if trail_t <= 0.0:
		trail_t = 0.04
	if not living() and fx.rand() < dt * 8.0:
		fx.glow_at(fx.behind(self, F.len + 0.4, 0.0, gy + y + 0.3), 0x4fb8ff, (0.6 + fx.rand(0.2)) * Fx.body_scale(F), 0.1)
	for i in (2 if me else 0): # 옆을 스쳐 지나가는 바람 줄기
		if fx.rand() < dt * 60.0:
			var p := fx.behind(self, -fx.rand(10, 26), (-1.0 if fx.rand() < 0.5 else 1.0) * fx.rand(1.6, 5), gy + fx.rand(0.4, 3.2))
			_streak(p, 0xdff4ff, 0.09, fx.rand(2.5, 5), 0.3)


## 그냥 달릴 때도 빠르면 바람 줄기가 얇게 스친다
func _wind_fx(dt: float) -> void:
	var w := (v / top - 0.75) * 4.0
	if w <= 0.0:
		return
	for i in 2:
		if fx.rand() < dt * 24.0 * minf(1.4, w):
			var p := fx.behind(self, -fx.rand(9, 24), (-1.0 if fx.rand() < 0.5 else 1.0) * fx.rand(2.4, 6), Course.ground_h(s, u) + fx.rand(0.3, 3.4))
			_streak(p, 0xffffff, 0.065, fx.rand(1.6, 3.4), 0.24)


## 컴퓨터 선수가 가장 가까운 사람에게 속도를 맞추는 배수
func _pack_k() -> float:
	if human:
		return 1.0
	var ref: Racer = null
	for o in race.racers:
		if o.human and not o.finished and (ref == null or absf(o.s - s) < absf(ref.s - s)):
			ref = o
	return 1.0 + clampf((ref.s - s) / Cfg.PACK.d, -1.0, 1.0) * Cfg.PACK.k if ref else 1.0


## 옆을 스쳐 지나가는 바람 줄기 하나
func _streak(p: Vector3, col: int, width: float, length: float, life: float) -> void:
	fx.burst(p, 1, col, 0, width, life, 0, null, "spark")
	var q = fx.last("spark")
	if q:
		q.o = Vector3(-sin(head), 0, cos(head))
		q.len = length
		q.life = life
		q.max = life
		q.p = p
