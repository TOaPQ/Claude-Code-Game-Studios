# PROTOTYPE - NOT FOR PRODUCTION
# 온라인 경주의 주고받기. 목표는 "렉 안 걸리고, 핑 차이가 최대한 안 나게" (사용자 2026-12-25).
#   1. 내 선수는 내 컴퓨터에서 바로 계산한다. 키를 누르면 핑과 상관없이 그 자리에서 움직인다.
#   2. 모두가 같은 경주 시계를 쓴다. 받은 상태에는 잰 시각이 적혀 있어서, 늦게 온 만큼 길을 따라 앞으로 보내 '지금' 자리에 그린다.
#   3. 새 상태가 와서 자리가 어긋나면 한 번에 옮기지 않고 0.1초 남짓에 걸쳐 부드럽게 맞춘다.
#   4. 공격은 때린 사람의 화면에서 닿았는지 보고, 피했는지는 맞은 사람의 컴퓨터가 정한다.
#      예고 동작과 타격이 같은 만큼 늦게 도착하므로 피할 수 있는 시간은 핑과 상관없이 0.3초 그대로다.
#   5. 결승 시각은 각자 자기 컴퓨터가 경주 시계로 잰다. 먼저 도착한 소식이 아니라 먼저 들어온 시각이 이긴다.
class_name NetRace
extends RefCounted

const SEND_EVERY := 1.0 / 30.0
const PREDICT_MAX := 0.7 # 소식이 이보다 오래 끊기면 그 뒤로는 천천히 멈춰 세운다 (초)
static var REL_FADE := 1.0 # 비스듬히 달리던 각이 길 방향으로 돌아오는 빠르기
static var VU_FADE := 0.6
static var ACU := 1.0 # 옆으로 빨라지는 정도를 이어 갈 때 얼마나 믿는가
static var ACU_LP := 30.0
static var FIX_RATE := 14.0 # 어긋난 자리를 맞추는 빠르기 (1/초)
const SNAP_S := 9.0 # 이보다 많이 어긋나면 바로 옮긴다 (m)
const SNAP_U := 7.0
const HIT_WAIT := 0.8 # 맞았다는 답을 기다리는 시간
const HIT_SLACK_S := 5.0 # 컴퓨터 선수의 공격: 맞은 쪽에서 볼 때 이보다 멀면 무효 (소식이 크게 늦은 경우)
const HIT_SLACK_U := 3.0
const HIT_SLACK_HUMAN := 40.0 # 사람의 공격: 때린 화면에 네모 표시가 떠 있었으면 맞는다. 터무니없이 먼 것만 막는다
const STRIKE_FAR := 25.0

enum F {DRIFT = 1, TURBO = 2, NITRO = 4, FALL = 8, FLY = 16, RIDE = 32, RIDDEN = 64, FIN = 128, HEAD = 256, LAUNCHED = 512, TURN_R = 1024, SPIN_R = 2048, BUMP = 4096}

var race: Race
var my_id := 1
var is_host := false
var number := 0 # 이 방의 몇 번째 판인가. 지난 판에서 늦게 온 소식을 버린다
## 보내기: func(to: int, m: Array) 믿을 수 있는 알림 (to = 0 이면 모두), func(to: int, b: PackedByteArray) 빠른 상태
var send_msg := Callable()
var send_state := Callable()
var ghosts := {} # 선수 번호 -> {snap, last_t, es, eu, ey, ...}
var peers: Array = [] # 방장만: 참가한 사람들
var log := {hits_sent = 0, hits_ok = 0, hits_dodged = 0, hits_late = 0, hits_no = 0, snaps = 0, off_s = [], off_u = []} # 시험용

var trail := {} # 내 선수가 지나온 자리 (맞았다는 알림을 그 순간의 자리로 따져 보려고 1초쯤 적어 둔다)
var _send_t := 0.0
var _flags := {}
var _relay := {} # 방장만: 이번 프레임에 다른 사람에게 넘길 상태 {from: [bytes]}


func start(r: Race) -> void:
	race = r
	race.net = self
	ghosts.clear()
	for q in race.racers:
		if not q.local:
			ghosts[q.id] = _new_ghost()


func _new_ghost() -> Dictionary:
	return {snap = null, last = null, last_t = -1e9, es = 0.0, eu = 0.0, ey = 0.0, guess_until = -1e9, pend_until = -1e9, tier = 0, fork = 0.0}


## 경주 시계로 지금
func clock() -> float:
	return race.t if race.state != "count" else -race.count


## 경주를 모두의 시계(now)까지 나아가게 한다. 화면이 한순간 멈췄더라도 뒤처진 만큼 여러 걸음에 나눠 따라잡는다
func advance_to(now: float, input: Callable) -> void:
	var left := now - clock()
	if left > 3.0: # 창을 오래 멈춰 두었다: 시계만 옮긴다
		if race.state == "count":
			race.count = maxf(0.001, race.count - left)
		else:
			race.t += left
		left = 0.0
	while left > 1e-5:
		var h := minf(left, 0.05)
		race.step(h, input.call(h))
		after_step(h)
		left -= h


func owner_of(id: int) -> int:
	return race.racers[id].peer


# ───────── 내 선수의 상태 보내기 ─────────

func _bits(r: Racer) -> int:
	return (F.DRIFT if r.drifting else 0) | (F.TURBO if r.turbo_t > 0.0 else 0) | (F.NITRO if r.nitro_t > 0.0 else 0) | (F.FALL if r.fall > 0.0 else 0) | (F.FLY if not r.fly.is_empty() else 0) \
		| (F.RIDE if r.ride else 0) | (F.RIDDEN if r.ridden_t > 0.0 else 0) | (F.FIN if r.finished else 0) | (F.HEAD if r.use_head else 0) | (F.LAUNCHED if r.launched else 0) | (F.TURN_R if r.turn_dir > 0.0 else 0) | (F.SPIN_R if r.spin > 0.0 else 0) | (F.BUMP if r.bump > 0.0 else 0)


## 상태 한 묶음: [1][판 번호][선수 수] 그리고 선수마다 잰 시각과 자리와 속도 (한 명에 38바이트)
func _pack(list: Array) -> PackedByteArray:
	var b := StreamPeerBuffer.new()
	b.put_u8(1)
	b.put_u8(number & 255)
	b.put_u8(list.size())
	for r: Racer in list:
		var bits := _bits(r)
		b.put_u8(r.id | (Cfg.size_rank(r.form) << 4))
		b.put_u8((r.drift_tier() if r.drifting else 0) | (int(r.drift_in) + 1) << 2 | (Cfg.size_rank(r.sk_form) + 1 if r.sk_t > 0.0 else 0) << 4)
		b.put_u16(bits)
		b.put_float(clock())
		b.put_float(r.s)
		b.put_16(clampi(roundi(r.u * 1000.0), -32767, 32767))
		b.put_16(clampi(roundi(r.y * 500.0), -32767, 32767))
		b.put_half(r.v)
		b.put_half(r.lat_v + r.u_vel)
		b.put_half(r.vy)
		b.put_16(roundi(wrapf(r.head - atan(Course.dcx(r.s)), -PI, PI) * 10000.0) if r.use_head else 0)
		b.put_half(r.steer_now)
		b.put_half(r.turn_now)
		b.put_half(r.get_meta("acc", 0.0))
		b.put_half(r.get_meta("acu", 0.0))
		b.put_u8(roundi(clampf(r.wind, 0.0, 1.0) * 255.0))
		b.put_u8(roundi(clampf(r.sk_t / 2.0, 0.0, 1.0) * 255.0))
		b.put_half(r.stun)
		b.put_half(r.immune)
		if bits & F.FALL:
			b.put_half(r.fall)
		if bits & F.FLY:
			for k in [r.fly.t, r.fly.T, r.fly.H, r.fly.D * r.fly.side, r.fly.land]:
				b.put_half(k)
		if bits & F.RIDE:
			b.put_u8(r.ride.id)
	return b.data_array


func _unpack(data: PackedByteArray) -> Array:
	var b := StreamPeerBuffer.new()
	b.data_array = data
	b.get_u8()
	b.get_u8()
	var out := []
	for i in b.get_u8():
		if b.get_available_bytes() < 38:
			break
		var a := b.get_u8()
		var c := b.get_u8()
		var q := {id = a & 15, form = Cfg.SIZE_ORDER[clampi(a >> 4, 0, 7)], tier = c & 3, drift_in = float((c >> 2) & 3) - 1.0, sk_form = "" if c >> 4 == 0 else Cfg.SIZE_ORDER[clampi((c >> 4) - 1, 0, 7)]}
		q.bits = b.get_u16()
		q.t = b.get_float()
		q.s = b.get_float()
		q.u = b.get_16() / 1000.0
		q.y = b.get_16() / 500.0
		q.v = b.get_half()
		q.vu = b.get_half()
		q.vy = b.get_half()
		q.rel = b.get_16() / 10000.0
		q.steer = b.get_half()
		q.turn = b.get_half()
		q.acc = b.get_half()
		q.acu = b.get_half()
		q.wind = b.get_u8() / 255.0
		q.sk_t = b.get_u8() / 255.0 * 2.0
		q.stun = b.get_half()
		q.immune = b.get_half()
		q.fall = b.get_half() if q.bits & F.FALL else 0.0
		q.fly = {}
		if q.bits & F.FLY:
			var w := []
			for k in 5:
				w.append(b.get_half())
			q.fly = {t = w[0], T = w[1], H = w[2], side = signf(w[3]), D = absf(w[3]), land = w[4]}
			q.fly.s0 = q.s + Cfg.FLY.back * smoothstep(0.0, 1.0, 1.0 - w[0] / w[1]) # 맞은 자리
		q.ride = b.get_u8() if q.bits & F.RIDE else -1
		if is_finite(q.s) and is_finite(q.t):
			out.append(q)
	return out


## 경주 한 걸음 뒤에 부른다: 내 선수(방장은 컴퓨터 선수도)의 상태를 초당 30번, 달라진 것이 있으면 바로 보낸다
func after_step(dt: float) -> void:
	_send_t -= dt
	var urgent := false
	var mine := []
	for r in race.racers:
		if not r.local:
			continue
		var dv: float = r.v - float(r.get_meta("pv", r.v))
		if absf(dv) > 60.0 * dt: # 맞거나 벽에 박아 한순간에 바뀐 속도: 앞으로도 그렇게 줄어들 것으로 보면 안 된다
			dv = 0.0
			r.set_meta("acc", 0.0)
		r.set_meta("acc", lerpf(r.get_meta("acc", 0.0), clampf(dv / maxf(dt, 0.001), -30.0, 30.0), 1.0 - exp(-12.0 * dt)))
		r.set_meta("pv", r.v)
		var vu := r.lat_v + r.u_vel
		r.set_meta("acu", lerpf(r.get_meta("acu", 0.0), clampf((vu - float(r.get_meta("pvu", vu))) / maxf(dt, 0.001), -40.0, 40.0), 1.0 - exp(-ACU_LP * dt)))
		r.set_meta("pvu", vu)
		mine.append(r)
		var tr: Array = trail.get_or_add(r.id, [])
		tr.append(Vector3(r.s, r.u, clock()))
		if tr.size() > 90:
			tr.pop_front()
		var key := "%s%d%s%s%s" % [r.form, _bits(r), r.wind > 0.0, r.sk_t > 0.0, r.vy > 0.0]
		if _flags.get(r.id, "") != key:
			_flags[r.id] = key
			urgent = true
	if mine.is_empty():
		pass
	elif urgent or _send_t <= 0.0:
		_send_t = SEND_EVERY if urgent else maxf(_send_t + SEND_EVERY, 0.0)
		send_state.call(0 if is_host else 1, _pack(mine))
	if is_host and not _relay.is_empty(): # 참가한 사람들끼리의 상태를 넘겨 준다
		for to in peers:
			for from in _relay:
				if from != to:
					for b in _relay[from]:
						send_state.call(to, b)
		_relay.clear()


## 상태가 도착했다
func on_state(from: int, data: PackedByteArray) -> void:
	if data.size() < 3 or data[1] != number & 255:
		return
	var list := _unpack(data)
	if is_host:
		for q in list:
			if q.id >= race.racers.size() or owner_of(q.id) != from:
				return # 남의 선수를 움직이려는 것은 버린다
		if not _relay.has(from):
			_relay[from] = []
		_relay[from].append(data)
	for q in list:
		if not ghosts.has(q.id):
			continue
		var g: Dictionary = ghosts[q.id]
		if q.t <= g.last_t:
			continue # 순서가 뒤바뀌어 늦게 온 것
		g.last_t = q.t
		g.last = q


# ───────── 남의 선수를 지금 자리에 그리기 ─────────

## 받은 상태 q 를 시각 now 까지 이어 간 자리
func predict(q: Dictionary, r: Racer, now: float) -> Dictionary:
	var age := maxf(0.0, now - q.t)
	if age > PREDICT_MAX:
		age = PREDICT_MAX + 0.4 * (1.0 - exp(-(age - PREDICT_MAX) / 0.4))
	var o := {s = q.s, u = q.u, y = q.y, v = q.v, rel = q.rel, age = age, fly_t = 0.0}
	var fly: Dictionary = q.fly
	if not fly.is_empty():
		var f := minf(age, fly.t)
		o.s = Racer.fly_s(fly.s0, (fly.t - f) / fly.T)
		o.u += (fly.land - o.u) * (1.0 - exp(-3.0 * f))
		o.fly_t = fly.t - age
		o.v = 0.0
		o.rel = 0.0
		if o.fly_t <= 0.0: # 받은 뒤에 이미 땅에 내렸다: 멈춘 데서 다시 붙는 중
			var g := -float(o.fly_t)
			o.v = r.F.accel * Cfg.ACCEL * g
			o.s += o.v * 0.5 * g
			o.y = 0.0
		return o
	if q.fall > 0.0:
		var f := minf(age, q.fall)
		o.y -= (8.0 + (Cfg.FALL_TIME - q.fall) * 20.0) * f + 10.0 * f * f
		o.u += q.vu * 0.5 * f
		return o
	# 길을 따라 짧게 나눠 나아간다
	var left := age
	while left > 1e-6:
		var h := minf(0.05, left)
		left -= h
		var th := atan(Course.dcx(o.s))
		o.v = clampf(o.v + q.acc * h * exp(-(age - left) / 0.25), minf(0.0, q.v), r.top * Cfg.RACE.cap)
		o.s += o.v * cos(th + o.rel) * h
		o.rel *= exp(-h / REL_FADE)
	o.u += q.vu * VU_FADE * (1.0 - exp(-age / VU_FADE)) + 0.5 * ACU * q.acu * pow(minf(age, 0.2), 2.0)
	var W := Course.half_w(o.s)
	if Course.ridge(o.s) < 0.5:
		o.u = clampf(o.u, -W + r.F.half + 0.3, W - r.F.half - 0.3)
	if q.y > 0.0 or q.vy > 0.0:
		var grav: float = Cfg.GRAVITY * (0.3 if r.F.glide and q.vy <= 0.0 else 1.0)
		o.y = maxf(0.0, q.y + q.vy * age - 0.5 * grav * age * age)
	return o


## 이 화면에서 계산하지 않는 선수를 한 걸음 움직인다
func follow(r: Racer, dt: float) -> void:
	var g: Dictionary = ghosts[r.id]
	var now := clock()
	r.pop = maxf(0.0, r.pop - dt)
	if g.last != null and g.last != g.snap:
		var q: Dictionary = g.last
		# 내가 때려서 먼저 날려 보낸 선수: 아직 맞기 전의 소식이면 기다린다
		if now < g.guess_until and q.fly.is_empty():
			q = {}
		if not q.is_empty():
			g.guess_until = -1e9
			if g.snap != null:
				var a := predict(g.snap, r, now)
				var b := predict(q, r, now)
				g.es += a.s - b.s
				g.eu += a.u - b.u
				g.ey += _y_of(g.snap, a) - _y_of(q, b)
				if absf(g.es) > SNAP_S or absf(g.eu) > SNAP_U:
					g.es = 0.0
					g.eu = 0.0
					log.snaps += 1
			_changed(r, g.snap, q)
			g.snap = q
	var q = g.snap
	if q == null:
		return
	var fade := exp(-FIX_RATE * dt)
	var floor_es: float = g.es - 0.7 * maxf(0.0, q.v) * dt # 앞서 그린 만큼 되돌릴 때도 뒤로 가지는 않게, 느려지기만 한다
	g.es = maxf(g.es * fade, floor_es) if g.es > 0.0 else g.es * fade
	g.eu *= fade
	g.ey *= fade
	var p := predict(q, r, now)
	var age: float = p.age
	var was_fly := not r.fly.is_empty()
	r.s = p.s + g.es
	r.u = p.u + g.eu
	r.v = p.v
	r.use_head = bool(q.bits & F.HEAD)
	r.head = atan(Course.dcx(r.s)) + (p.rel if r.use_head else 0.0)
	r.lat_v = q.vu * exp(-age / VU_FADE)
	r.u_vel = 0.0
	r.steer_now = q.steer
	r.turn_now = q.turn
	r.stun = maxf(0.0, q.stun - age)
	r.immune = maxf(0.0, q.immune - age)
	r.launched = bool(q.bits & F.LAUNCHED)
	r.spin = 1.0 if q.bits & F.SPIN_R else -1.0
	r.wind = maxf(0.0, q.wind - age)
	r.wind_t0 = Cfg.ATTACK.wind if r.human else Cfg.ATTACK.ai_wind
	r.bump = maxf(0.0, r.bump - dt)
	if r.wind > 0.0:
		r.wind_form = r.form
	r.sk_t = maxf(0.0, q.sk_t - age)
	r.sk_form = q.sk_form if q.sk_form != "" else r.sk_form
	r.fall = maxf(0.0, q.fall - age)
	r.ridden_t = 0.1 if q.bits & F.RIDDEN else 0.0
	r.fly = {}
	r.fly_u = 0.0
	r.lift = 0.0
	if p.fly_t > 0.0:
		r.fly = q.fly.duplicate()
		r.fly.t = p.fly_t
		r.fly_pose()
		r.stun = p.fly_t
		r.y = maxf(0.0, r.y + g.ey)
		r.fly_dust(dt)
	else:
		r.y = maxf(0.0, p.y + g.ey) if q.fall <= 0.0 else p.y + g.ey
	if was_fly and r.fly.is_empty():
		r.land_fx()
	r.ride = race.racers[q.ride] if q.ride >= 0 and q.ride < race.racers.size() and q.ride != r.id else null
	if r.ride: # 올라탄 상대에게 붙여 그린다: 내 화면의 그 선수 자리가 기준
		var o := r.ride
		r.s = o.s - o.F.len * 0.1
		r.u = o.u
		r.y = o.y + float(Cfg.RIDE.top[o.form])
		r.fly_u = o.fly_u
		r.v = o.v
		r.head = o.head
	# 보이는 것들
	r.drifting = bool(q.bits & F.DRIFT)
	r.turn_dir = 1.0 if q.bits & F.TURN_R else -1.0
	r.drift_in = q.drift_in
	r.drift_mix = lerpf(r.drift_mix, 1.0 if r.drifting else 0.0, 1.0 - exp(-10.0 * dt))
	r.turbo_t = 0.2 if q.bits & F.TURBO else 0.0
	r.nitro_t = 0.3 if q.bits & F.NITRO else 0.0
	if race.near(r, Fx.VIEW_FAR):
		if r.drifting and r.use_head:
			r.drift_fx(dt, q.tier, g.tier)
		elif r.drifting:
			r.ai_drift_fx(dt)
		if r.turbo_t > 0.0:
			r._turbo_fx(dt)
		if r.nitro_t > 0.0:
			r._nitro_fx(dt)
		r._foot_dust(dt)
	g.tier = q.tier if r.drifting else 0


func _y_of(q: Dictionary, p: Dictionary) -> float:
	if p.fly_t > 0.0:
		return q.fly.H * sin(PI * clampf(1.0 - p.fly_t / q.fly.T, 0.0, 1.0))
	return p.y


## 상태가 바뀐 순간의 효과
func _changed(r: Racer, a, q: Dictionary) -> void:
	if q.form != r.form:
		r.set_form(q.form, a == null)
	if a == null:
		return
	var up: int = q.bits & ~a.bits
	if up & F.NITRO:
		r.nitro_start_fx()
	if up & F.BUMP:
		r.bump = Cfg.CRASH.bump
		r.bump_sd = signf(q.u)
		r.crash_fx()
	if up & F.DRIFT and q.bits & F.HEAD:
		r.turn_dir = 1.0 if q.bits & F.TURN_R else -1.0
		r.drift_start_fx()
	if up & F.FLY:
		r.fly = q.fly
		r.hit_fx()
		r.fly = {}
		_strike_of(r)
	if q.sk_t > 0.0 and a.sk_t <= 0.0:
		r.atk_to = race.zone_target(r)
		r.attack_fx()


## 날아간 선수를 방금 때린 선수에게서 줄기를 그린다 (누가 때렸는지는 때린 두 사람의 화면만 안다: 나머지는 공격 동작 중인 가장 가까운 선수로 본다)
func _strike_of(o: Racer) -> void:
	var by: Racer = null
	for x in race.racers:
		if x != o and x.sk_t > 0.0 and absf(x.s - o.s) < STRIKE_FAR and (by == null or absf(x.s - o.s) < absf(by.s - o.s)):
			by = x
	if by:
		race.strike(by, o)


# ───────── 공격 ─────────

## 내 화면에서 남의 선수에게 닿았다: 그 선수를 계산하는 쪽에 알리고, 답이 오기 전에 먼저 날아가는 그림을 보여 준다
func send_hit(by: Racer, o: Racer, st: float, push: float, up: float) -> bool:
	var g: Dictionary = ghosts[o.id]
	var now := race.t
	if o.immune > 0.1 or o.fall > 0.0 or o.finished or now < g.pend_until or g.snap == null:
		return false
	g.pend_until = now + HIT_WAIT
	log.hits_sent += 1
	send_msg.call(owner_of(o.id), ["hit", by.id, o.id, st, push, up, by.form, snappedf(by.s, 0.01), snappedf(by.u, 0.01), snappedf(now, 0.001), snappedf(by.head if by.use_head else atan(Course.dcx(by.s)), 0.001)])
	var size_d := Cfg.size_diff(by.form, o.form)
	if by.form == "capybara" or size_d <= -int(Cfg.SIZE.shrug):
		return true
	var E := Cfg.FEEL
	var k := clampf(sqrt(by.F.mass / o.F.mass), E.k_min, E.k_max)
	var q: Dictionary = g.snap.duplicate()
	q.fly = o.fly_plan(clampf(st * E.stun_mul, E.stun_min, E.stun_max), push, k, size_d)
	q.merge({t = now, s = o.s, u = o.u, y = 0.0, v = o.v, rel = 0.0, fall = 0.0, stun = q.fly.T, immune = q.fly.T + Cfg.IMMUNE, ride = -1, wind = 0.0, bits = (int(q.bits) | F.FLY) & ~(F.DRIFT | F.NITRO | F.TURBO | F.RIDE)}, true)
	g.es = 0.0
	g.eu = 0.0
	g.guess_until = now + HIT_WAIT
	_changed(o, g.snap, q)
	g.snap = q
	return true


func on_msg(from: int, m: Array) -> void:
	match m[0]:
		"hit": # 내 선수가 맞았다고 한다: 무적인지, 피했는지는 여기서 정한다
			var by := race.racers[m[1]]
			var o := race.racers[m[2]]
			if not o.local:
				return
			var res := ""
			var then := _was_at(o, float(m[9]))
			var off := Race.zone_gap(Cfg.form(m[6]), float(m[7]), float(m[8]), float(m[10]), o.F, then.x, then.y, Cfg.ATTACK.lock)
			log.off_s.append(off.x)
			log.off_u.append(off.y)
			if (absf(then.x - float(m[7])) > HIT_SLACK_HUMAN) if by.human else (off.x > HIT_SLACK_S or off.y > HIT_SLACK_U):
				log.hits_late += 1
			else:
				res = o.hit(m[3], m[4], m[5], by, m[6])
				if res != "" and res != "dodge":
					race.strike(by, o)
				race.hit_result(by, o, res)
			send_msg.call(from, ["hitres", m[1], m[2], res])
		"hitres": # 내 공격의 결과
			var by := race.racers[m[1]]
			var o := race.racers[m[2]]
			var res: String = m[3]
			if ghosts.has(o.id):
				var g: Dictionary = ghosts[o.id]
				g.pend_until = race.t + 0.1
				if res != "fly" and g.guess_until > race.t: # 안 맞았다: 원래 자리로 돌아간다
					g.guess_until = -1e9
			if res == "dodge":
				log.hits_dodged += 1
			elif res == "":
				log.hits_no += 1
			else:
				log.hits_ok += 1
			race.hit_result(by, o, res)
		"fin":
			var r := race.racers[m[1]]
			if not r.local and not r.finished:
				r.finished = true
				r.finish_t = m[2]
		"cow":
			race.fling_cow(m[1], m[2], m[3])
		"break":
			var o: Dictionary = race.track.obst[m[1]]
			if o.alive:
				race.track.break_obst(o, race.fx)
				race.sfx.smash(o)


## 내 선수가 시각 t 에 있던 자리 (s, u)
func _was_at(o: Racer, t: float) -> Vector2:
	var tr: Array = trail.get(o.id, [])
	for i in range(tr.size() - 1, -1, -1):
		if tr[i].z <= t:
			return Vector2(tr[i].x, tr[i].y)
	return Vector2(o.s, o.u)


## 모두에게 알릴 일
func tell_finish(r: Racer) -> void:
	send_msg.call(0, ["fin", r.id, r.finish_t])


func tell_cow(hi: int, ci: int, vu: float) -> void:
	send_msg.call(0, ["cow", hi, ci, vu])


func tell_break(i: int) -> void:
	send_msg.call(0, ["break", i])


## 달리던 사람이 나갔다: 방장의 컴퓨터가 그 자리에서 이어 달린다
func take_over(id: int) -> void:
	var r := race.racers[id]
	if r.local or r.finished:
		return
	r.local = true
	r.human = false
	r.use_head = false
	r.peer = my_id
	r.ai = Ai.fresh(r)
	r.ai.started = true
	r.thr = 1.0
	r.next_gate = 0
	while r.next_gate < race.track.gates.size() and race.track.gates[r.next_gate] <= r.s:
		r.next_gate += 1
	r.lap = mini(Course.LAPS, int(maxf(0.0, r.s) / Course.LAP) + 1)
	ghosts.erase(id)
