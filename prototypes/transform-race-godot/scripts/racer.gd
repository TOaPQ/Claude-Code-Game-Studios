# PROTOTYPE - NOT FOR PRODUCTION
# 선수 한 명의 달리기 계산. 브라우저판 stepRacer() 의 플레이어 부분을 식과 숫자 그대로 옮겼다:
# 가속과 감속, 카트식 조향, 버튼 드리프트 3단계와 미니 터보, 부스터 게이지, 벽 긁기, 로켓 출발, 점프, 능선에서 떨어지기.
# (아직 안 옮긴 것: 상대 선수, 관문 변신, 공격, 장애물과 발판, 갈림길. 그래서 그 항들은 빠져 있다.)
class_name Racer
extends RefCounted

var form := "human"
var F: Dictionary
var top := 0.0 # 이 모습의 최고 속도 (PACE 곱한 값)
var color := 0xe5342b

# 자리와 속도
var s := 4.0
var u := 0.0
var y := 0.0
var vy := 0.0
var u_vel := 0.0
var v := 0.0
var lat_v := 0.0
var thr := 0.0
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
var skid_t := 0.0
var mark_t := 0.0
var turbo_t := 0.0
var turbo_amt := 0.0
var wall_k := 1.0
var wall_t := 0.0
var scrape_until := 0.0
var nitro := 0.0
var nitro_t := 0.0
var trail_t := 0.0
var lean_f := 0.0 # 앞으로 숙인 각도 (그림용)
# 그 밖
var stun := 0.0
var immune := 0.0
var fall := 0.0
var falls := 0
var air_t := 0.0
var skill_held := false
var finished := false
var finish_t := 0.0
var lap := 1
var stats := {drifts = 0, turbos = 0, nitros = 0, scrape = 0.0}

var game: Node # main.gd (상태, 효과, 소리)
var fx: Fx
var sfx: Sfx


func _init(game_node: Node) -> void:
	game = game_node
	fx = game_node.fx
	sfx = game_node.sfx
	set_form("human")
	reset()


func set_form(key: String) -> void:
	form = key
	F = Cfg.form(key)
	top = Cfg.speed(key)


func reset() -> void:
	s = 4.0; u = -5.4; y = 0.0; vy = 0.0; u_vel = 0.0; v = 0.0; lat_v = 0.0; thr = 0.0
	turn_now = 0.0; steer_now = 0.0
	drifting = false; turn_dir = 0.0; drift_c = 0.0; drift_in = 0.0; drift_bias_now = 0.0; drift_mix = 0.0
	skid_t = 0.0; mark_t = 0.0; turbo_t = 0.0; turbo_amt = 0.0; wall_k = 1.0; wall_t = 0.0; scrape_until = 0.0
	nitro = 0.0; nitro_t = 0.0; trail_t = 0.0; lean_f = 0.0; stun = 0.0; immune = 0.0; fall = 0.0; falls = 0; air_t = 0.0
	skill_held = false; finished = false; finish_t = 0.0; lap = 1
	stats = {drifts = 0, turbos = 0, nitros = 0, scrape = 0.0}
	head = atan(Course.dcx(s))
	face = head


func world_pos() -> Vector3:
	return Course.P(s, u, Course.ground_h(s, u) + y)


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
	sfx.beep("sawtooth", 300, 900, 0.25, 0.1)
	game.shake = maxf(game.shake, 0.12)
	stats.turbos += 1


func drift_fire() -> void:
	var R := Cfg.RACE
	if drift_c >= R.t1:
		turbo(R.turbo3 if drift_c >= R.t3 else (R.turbo2 if drift_c >= R.t2 else R.turbo1))
		stats.drifts += 1
	drift_c = 0.0


## 부스터: 게이지가 가득 찼을 때만 터진다
func try_nitro() -> bool:
	if nitro < 1.0 or stun > 0.0 or fall > 0.0 or finished or game.state == "count":
		return false
	nitro = 0.0
	nitro_t = Cfg.NITRO.time
	if living(): # 발 양옆에서 흙먼지가 확 인다
		for sd in [-1.0, 1.0]:
			fx.burst(fx.behind(self, F.len * 0.6, sd * F.half, Course.ground_h(s, u) + y + 0.12), 4, fx.dust_color, 4, 0.3 * Fx.body_scale(F), 0.5, 0.25, null, "puff")
	else:
		_ignite_fx()
	sfx.fire()
	game.shake = maxf(game.shake, 0.45)
	game.fov_kick = 1.0
	stats.nitros += 1
	return true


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
		sfx.jump()
		return true
	return false


## inp: {up, down, left, right, drift, boost, skill} (눌렀는지)
func step(dt: float, inp: Dictionary) -> void:
	var R := Cfg.RACE
	immune = maxf(0.0, immune - dt)
	nitro_t = maxf(0.0, nitro_t - dt)
	var running: bool = game.state == "run" or game.state == "end"
	if fall > 0.0: # 절벽에서 떨어지는 중
		fall -= dt
		y -= (8.0 + (Cfg.FALL_TIME - fall) * 20.0) * dt
		u += u_vel * dt * 0.5
		if fall <= 0.0:
			fall = 0.0; head = atan(Course.dcx(s)); u = 0.0; y = 0.0; vy = 0.0; u_vel = 0.0; stun = 0.0
			immune = Cfg.IMMUNE
			v = top * 0.6
			fx.burst(world_pos() + Vector3(0, 1, 0), 14, 0xffffff, 5, 0.35, 0.5)
		return
	var fwd := 0.0
	if running and not finished:
		var T := Cfg.THROTTLE
		var sk: bool = inp.down
		var w: bool = inp.up or (game.assist and not sk)
		# 자동차식: 위 가속, 아래 감속, 다 줄면 후진, 손을 떼면 천천히 줄어든다
		if w and not sk:
			thr = minf(1.0, thr + (T.brake if thr < 0.0 else T.accel) * dt)
		elif sk and not w:
			thr = maxf(-1.0, thr - (T.brake if thr > 0.0 else T.reverse) * dt)
		else:
			thr -= signf(thr) * minf(absf(thr), T.coast * dt)
		fwd = thr
		# 카트식 조향: 달리는 방향을 꺾는다 (멈춰 있으면 거의 안 돈다, 후진 중엔 반대로)
		var turn := (1.0 if inp.right else 0.0) - (1.0 if inp.left else 0.0)
		turn_now = lerpf(turn_now, turn, 1.0 - exp(-10.0 * dt))
		var fast: bool = v > top * R.drift_min_v and stun <= 0.0
		var dk: bool = inp.drift
		# 버튼 드리프트 (마리오 카트, 카트라이더 방식): 방향키를 누른 채 드리프트 키를 누르고 있는 동안 모이고, 떼면 모은 만큼 터진다
		if not drifting and dk and turn != 0.0 and fast:
			drifting = true; turn_dir = turn; drift_c = 0.0; skid_t = 0.0
			if y <= 0.001: # 폴짝 뛰며 시작한다
				vy = Cfg.DRIFT_FEEL.hop
				y = 0.01
			sfx.beep("square", 420, 640, 0.07, 0.06)
			fx.burst(fx.behind(self, F.len * 0.7, -turn * F.half, Course.ground_h(s, u) + 0.25), 4, 0xf6f1e6, 3, 0.3 * Fx.body_scale(F), 0.45, 0.3, null, "puff")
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
		if game.assist and not drifting and v > 3.0 and Course.ridge(s) < 0.5:
			var lim: float = Course.half_w(s) - F.half - 0.3
			var out := signf(u) * (head - atan(Course.dcx(s)))
			if absf(u) > lim - R.assist_edge and out > -0.05:
				head -= signf(u) * minf(out + 0.12, R.assist_turn * dt)
		# 로켓 출발: 출발 신호 직후 0.3초 안에 새로 누르면
		if not game.start_used and game.go_at >= 0.0 and game.up_down_at >= game.go_at and game.up_down_at - game.go_at <= R.start_win:
			game.start_used = true
			turbo(R.start)
			thr = maxf(thr, 0.6)
		head += turn_now * F.turn * (1.0 - drift_mix) * clampf(absf(v) / 5.0, 0.15, 1.0) * (-1.0 if v < -0.5 else 1.0) * dt
		# 드리프트 중: 길을 따라 돌면서, 안쪽 키를 누르면 더 파고들고 바깥 키를 누르면 벌어진다
		if drift_mix > 0.01:
			var want: float = R.bias_in if drift_in > 0.0 else (R.bias_out if drift_in < 0.0 else R.drift_bias)
			drift_bias_now = lerpf(drift_bias_now, want, 1.0 - exp(-6.0 * dt))
			var d := wrapf(atan(Course.dcx(s)) + turn_dir * drift_bias_now - head, -PI, PI)
			head += d * (1.0 - exp(-R.drift_snap * dt)) * drift_mix
		head = wrapf(head, -PI, PI)
		if inp.boost:
			try_nitro()
		if inp.skill:
			if not skill_held:
				try_jump()
			skill_held = true
		else:
			skill_held = false
	if stun > 0.0:
		stun = maxf(0.0, stun - dt)
		fwd = maxf(fwd, 0.2)

	# 속도
	var target := 0.0
	if running and not finished:
		if fwd >= 0.0:
			target = (top + (Cfg.NITRO.boost * Cfg.PACE if nitro_t > 0.0 else 0.0) + top * (turbo_amt if turbo_t > 0.0 else 0.0)) * (R.drift_v if drifting else 1.0) * wall_k * fwd
		else:
			target = top * Cfg.THROTTLE.reverse_speed * fwd
		if stun > 0.0:
			target *= Cfg.STUN_SPEED
		target = minf(target, top * R.cap)
		if turbo_t > 0.0:
			turbo_t -= dt
			for sd in [-1.0, 1.0]:
				if living():
					if y <= 0.3 and fx.rand() < dt * 22.0:
						fx.burst(fx.behind(self, F.len * 0.8, sd * F.half * 0.9, Course.ground_h(s, u) + 0.1), 1, fx.dust_color, 2.5, 0.2 * Fx.body_scale(F), 0.4, 0.2, null, "puff")
				elif fx.rand() < dt * 55.0:
					fx.jet(self, 0xff8a1a, 0.36 * Fx.body_scale(F), 0.38, sd)
		if wall_t > 0.0:
			wall_t -= dt
			wall_k = maxf(R.wall_floor_slow if F.turn < 1.0 else R.wall_floor, wall_k - R.wall_decay * dt)
		else:
			wall_k = minf(1.0, wall_k + R.wall_back * dt)
	v += clampf(target - v, -40.0 * dt, F.accel * dt)
	if running: # 부스터 게이지
		if nitro_t <= 0.0 and v > top * 0.6 and stun <= 0.0:
			nitro = minf(1.0, nitro + dt / Cfg.NITRO.fill_slow)
		if nitro_t > 0.0:
			_nitro_fx(dt)
	var prev_s := s
	s = maxf(-30.0, s + v * cos(head) * dt)
	var s_vel := (s - prev_s) / dt
	if s <= -30.0 and v < 0.0:
		v = 0.0
		thr = maxf(thr, 0.0)
	# 좌우
	u_vel *= exp(-5.0 * dt)
	lat_v = v * sin(head) - Course.dcx(s) * s_vel
	u += (lat_v + u_vel) * dt
	var W := Course.half_w(s)
	var rg := Course.ridge(s)
	if drift_mix > 0.01:
		u -= turn_dir * R.drift_slide * drift_mix * (1.0 - rg) * dt
	if rg > 0.5:
		if absf(u) > W + 0.2 and y < 0.6:
			fall = Cfg.FALL_TIME
			falls += 1
			u_vel = signf(u) * 3.0
			sfx.fall()
			return
	else:
		var lim: float = W - F.half - 0.3 + rg * 1.5
		if absf(u) > lim: # 벽 긁기: 속도가 깎이고 방향이 길 쪽으로 돌아온다
			var sd := signf(u)
			u = sd * lim
			u_vel = 0.0
			if v > 4.0 and lat_v * sd > 0.5:
				wall_t = 0.12
				head += clampf(atan(Course.dcx(s)) - head, -1.0, 1.0) * minf(1.0, 2.5 * dt)
				if fx.rand() < dt * 35.0:
					fx.burst(Course.P(s, u + sd * F.half, Course.ground_h(s, u) + 0.4), 1, fx.dust_color if fx.rand() < 0.5 else 0x6fae4a, 4, 0.25, 0.4)
				if scrape_until <= game.t:
					scrape_until = game.t + 0.25
					sfx.beep("", 500, 200, 0.12, 0.08, true)
				stats.scrape += dt
	# 위아래
	air_t = air_t + dt if y > 0.0 else 0.0
	if y > 0.0 or vy > 0.0:
		vy -= Cfg.GRAVITY * dt
		y += vy * dt
		if y <= 0.0:
			y = 0.0
			vy = 0.0
	# 발 먼지
	if running and not finished and absf(v) > 6.0 and y <= 0.0 and fx.rand() < dt * 7.0:
		fx.burst(Course.P(s - F.len, u + fx.rand(-0.3, 0.3), Course.ground_h(s, u) + 0.1), 1, fx.dust_color, 2.2, 0.13 * Fx.body_scale(F), 0.45, 0.5)
	# 바퀴 수와 결승
	if running and not finished:
		var now_lap := mini(Course.LAPS, int(s / Course.LAP) + 1)
		if now_lap > lap:
			lap = now_lap
			game.flash("마지막 바퀴!" if lap == Course.LAPS else "%d바퀴째!" % lap, Color("ffd84a"))
		if s >= Course.LENGTH:
			finished = true
			finish_t = game.t
			game.on_finish()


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
	var tier := _tier(drift_c)
	var was := _tier(k0)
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
		sfx.beep("square", 560 + tier * 160, 840 + tier * 240, 0.08, 0.08)
		for sd in [-1.0, 1.0]:
			fx.glow_at(rear.call(sd, 0.2), R.sparks[tier], 1.2 * K, 0.18)
			if living():
				fx.burst(rear.call(sd, 0.15), 4, R.sparks[tier], 4, 0.2 * K, 0.4, 0.3, null, "puff")
			else:
				fx.burst(rear.call(sd, 0.2), 12, R.sparks[tier], 7, 0.1, 0.35, 1.1, null, "spark")
	skid_t -= dt
	if skid_t <= 0.0 and y <= 0.05:
		skid_t = 0.16
		sfx.beep("", 1500 + tier * 250, 1100, 0.14, 0.05, true)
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
	for i in 2: # 옆을 스쳐 지나가는 바람 줄기
		if fx.rand() < dt * 60.0:
			var p := fx.behind(self, -fx.rand(10, 26), (-1.0 if fx.rand() < 0.5 else 1.0) * fx.rand(1.6, 5), gy + fx.rand(0.4, 3.2))
			fx.burst(p, 1, 0xdff4ff, 0, 0.09, 0.3, 0, null, "spark")
			var q = fx.last("spark")
			if q:
				q.o = Vector3(-sin(head), 0, cos(head))
				q.len = fx.rand(2.5, 5)
				q.life = 0.3
				q.max = 0.3
				q.p = p
