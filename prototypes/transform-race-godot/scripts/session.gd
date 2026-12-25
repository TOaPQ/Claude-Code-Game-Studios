# PROTOTYPE - NOT FOR PRODUCTION
# 방: 누가 들어와 있고, 준비했고, 언제 출발하는지. 방장의 것이 기준이고 나머지는 받아서 보여 준다.
# 경주 시계도 여기서 맞춘다: 방장의 시계를 기준으로 하고, 오가는 시간이 가장 짧았던 때의 값을 믿는다.
class_name Session
extends RefCounted

const VERSION := "race-2"
const START_DELAY := 4.0 # 출발 단추를 누르고 "출발!" 까지 (세기 3초 + 코스 만드는 시간)

signal changed # 방 안의 사람이나 설정이 바뀌었다
signal started(seed_value: int, roster: Array)
signal closed(why: String)

var link: Link
var is_host := false
var my_id := 1
var me := {name = "나", color = 0, ready = false}
var players: Array = [] # [{id, name, color, ready}] 들어온 순서, 첫째가 방장
var total := Cfg.DEFAULT_TOTAL # 컴퓨터까지 합친 인원
var racing := false # 방에서 경주가 벌어지고 있다 (방장이 정한다)
var number := 0 # 몇 번째 판인가
var code := "" # 방 코드 (방장이 알려 준다)
var t0 := 0.0 # 출발 신호의 방장 시각
var net: NetRace = null
var rtt := 0.0
var rtts := {} # 방장이 본 참가자들의 왕복 지연
var local_clock := func() -> float: return Time.get_ticks_usec() / 1e6

var _offset := 0.0
var _offset_goal := 0.0
var _synced := false
var _pings: Array = []
var _ping_t := 0.0
var _hello := false
var _rtt_n := 0
var _lobby_t := 0.0


static func host_room(l: Link, who: Dictionary) -> Session:
	var x := Session.new()
	x._setup(l, who)
	x.is_host = true
	x._synced = true
	x.players = [{id = 1, name = who.name, color = who.color, ready = true, ms = 0}]
	return x


static func join_room(l: Link, who: Dictionary) -> Session:
	var x := Session.new()
	x._setup(l, who)
	return x


func _setup(l: Link, who: Dictionary) -> void:
	link = l
	me = who
	link.joined.connect(_on_joined)
	link.left.connect(_on_left)
	link.failed.connect(func() -> void: closed.emit("그 방을 찾지 못했어요"))


func _on_joined(id: int) -> void:
	my_id = link.my_id
	if not is_host and id == 1:
		_hello = true
		msg(1, ["hello", VERSION, me.name, me.color])


func _on_left(id: int) -> void:
	if not is_host:
		if id == 1:
			closed.emit("방장이 방을 닫았어요")
		return
	players = players.filter(func(q): return q.id != id)
	rtts.erase(id)
	if net:
		net.peers.erase(id)
		for r in net.race.racers:
			if r.peer == id:
				net.take_over(r.id)
	_tell_lobby()


# ───────── 시계 ─────────

## 방장 시계로 지금 (초)
func now() -> float:
	return local_clock.call() + _offset


## 경주 시계: 출발 신호가 0, 그 전은 음수
func race_now() -> float:
	return now() - t0


func _tick_clock(dt: float) -> void:
	if is_host:
		return
	_ping_t -= dt
	if _ping_t <= 0.0 and _hello:
		_ping_t = 0.1 if _pings.size() < 8 else 0.5
		link.send(1, _bin(2, local_clock.call()), false)
	# 어긋난 만큼 시계를 아주 조금씩 돌린다 (경주 중에 시간이 튀지 않게)
	var d := _offset_goal - _offset
	if racing and absf(d) < 0.25:
		_offset += clampf(d, -0.03 * dt, 0.03 * dt)
	else:
		_offset = _offset_goal


static func _bin(kind: int, a: float, b: float = 0.0) -> PackedByteArray:
	var p := StreamPeerBuffer.new()
	p.put_u8(kind)
	p.put_double(a)
	p.put_double(b)
	return p.data_array


func _on_pong(sent: float, host_time: float) -> void:
	var t: float = local_clock.call()
	var trip := t - sent
	_pings.append([trip, host_time + trip * 0.5 - t])
	if _pings.size() > 24:
		_pings.pop_front()
	var best: Array = _pings[0]
	for q in _pings:
		if q[0] < best[0]:
			best = q
	rtt = lerpf(rtt, trip, 0.2) if _synced else trip
	_offset_goal = best[1]
	_rtt_n += 1
	if _rtt_n % 4 == 0:
		msg(1, ["rtt", snappedf(rtt, 0.001)])
	if not _synced:
		_offset = _offset_goal
	_synced = true


# ───────── 주고받기 ─────────

func msg(to: int, m: Array) -> void:
	if to != 0 and to != my_id and not is_host and to != 1: # 참가한 사람끼리는 방장을 거친다
		m = ["to", to, m]
		to = 1
	elif to == 0 and not is_host:
		m = ["all", m]
		to = 1
	link.send(to, var_to_bytes(m), true)


func _state(to: int, b: PackedByteArray) -> void:
	link.send(to, b, false)


## 매 프레임 한 번. 도착한 것을 처리한다
func poll(dt: float) -> void:
	for q in link.poll():
		var from: int = q[0]
		var b: PackedByteArray = q[1]
		if b.is_empty():
			continue
		match b[0]:
			1:
				if net:
					net.on_state(from, b)
			2: # 시계 맞추기: 물음
				if is_host and b.size() >= 9:
					link.send(from, _bin(3, b.decode_double(1), local_clock.call()), false)
			3:
				if not is_host and b.size() >= 17:
					_on_pong(b.decode_double(1), b.decode_double(9))
			_:
				var m = bytes_to_var(b)
				if m is Array and not m.is_empty() and m[0] is String:
					_on_msg(from, m)
	_tick_clock(dt)
	if is_host: # 대기실에 보이는 핑을 가끔 새로 알린다
		_lobby_t -= dt
		if _lobby_t <= 0.0:
			_lobby_t = 2.0
			if players.size() > 1:
				_tell_lobby()


func after_frame() -> void:
	link.flush()


func _on_msg(from: int, m: Array) -> void:
	match m[0]:
		"to":
			if is_host:
				if m[1] == my_id:
					_on_msg(from, m[2])
				else:
					link.send(m[1], var_to_bytes(["from", from, m[2]]), true)
		"all":
			if is_host:
				_on_msg(from, m[1])
				for q in players:
					if q.id != from and q.id != my_id:
						link.send(q.id, var_to_bytes(["from", from, m[1]]), true)
		"from":
			if not is_host and from == 1:
				_on_msg(m[1], m[2])
		"hello":
			if is_host:
				_welcome(from, m)
		"no":
			closed.emit(str(m[1]))
		"set":
			if is_host:
				for q in players:
					if q.id == from:
						q.name = clean_name(str(m[1]))
						q.color = _free_color(int(m[2]), from)
						q.ready = bool(m[3])
				_tell_lobby()
		"lobby":
			if not is_host:
				players = m[1]
				total = m[2]
				racing = m[3]
				code = m[4]
				for q in players:
					if q.id == my_id:
						me.color = q.color
						me.name = q.name
				changed.emit()
		"rtt":
			if is_host:
				rtts[from] = float(m[1])
				for q in players:
					if q.id == from:
						q.ms = roundi(rtts[from] * 1000.0)
		"start":
			if not is_host:
				t0 = m[2]
				number = m[4]
				_begin(m[1], m[3])
		"race": # 경주 안의 소식 (맞음, 들어옴, 부서짐)
			if net and m[1] == number:
				net.on_msg(from, m[2])


func _welcome(id: int, m: Array) -> void:
	if m.size() < 4 or m[1] != VERSION:
		msg(id, ["no", "게임 버전이 달라요. 둘 다 최신 판으로 맞춰 주세요"])
		return
	if players.size() >= Cfg.MAX_PLAYERS:
		msg(id, ["no", "방이 가득 찼어요 (최대 %d명)" % Cfg.MAX_PLAYERS])
		return
	players.append({id = id, name = clean_name(str(m[2])), color = -1, ready = false, ms = 0})
	players[-1].color = _free_color(int(m[3]), id)
	total = maxi(total, players.size())
	_tell_lobby()


static func clean_name(s: String) -> String:
	s = s.strip_edges().replace("\n", " ").left(8)
	return s if s != "" else "이름없음"


func _free_color(want: int, id: int) -> int:
	var used := players.filter(func(q): return q.id != id).map(func(q): return q.color)
	want = clampi(want, 0, Cfg.RACER_COLORS.size() - 1)
	for k in Cfg.RACER_COLORS.size():
		var c := (want + k) % Cfg.RACER_COLORS.size()
		if c not in used:
			return c
	return want


func _tell_lobby() -> void:
	link.send(0, var_to_bytes(["lobby", players, total, racing, code]), true)
	changed.emit()


func set_code(c: String) -> void:
	code = c
	_tell_lobby()


## 내 이름, 색, 준비를 바꾼다
func set_me(nm: String, color: int, is_ready: bool) -> void:
	me.name = clean_name(nm)
	me.color = color
	me.ready = is_ready
	if is_host:
		players[0].name = me.name
		players[0].color = _free_color(color, 1)
		me.color = players[0].color
		_tell_lobby()
	else:
		msg(1, ["set", me.name, color, is_ready])


func set_total(n: int) -> void:
	total = clampi(n, maxi(2, players.size()), Cfg.MAX_PLAYERS)
	_tell_lobby()


func can_start() -> bool:
	return is_host


## 방장이 출발시킨다. 준비 표시는 알림일 뿐이고 언제든 출발할 수 있다 (브라우저판과 같게). 출발 줄은 매 판 섞는다
func start_race(seed_value: int = -1) -> void:
	if seed_value < 0:
		seed_value = randi() & 0xffffff
	var roster := make_roster(players, total, seed_value)
	racing = true
	number += 1
	for q in players:
		q.ready = q.id == 1
	t0 = now() + START_DELAY
	link.send(0, var_to_bytes(["start", seed_value, t0, roster, number]), true)
	_tell_lobby()
	_begin(seed_value, roster)


static func make_roster(people: Array, count: int, seed_value: int) -> Array:
	var out := []
	var colors := range(Cfg.RACER_COLORS.size())
	for q in people:
		out.append({name = q.name, color = Cfg.RACER_COLORS[q.color], human = true, peer = q.id})
		colors.erase(q.color)
	var i := 0
	while out.size() < count:
		out.append({name = Cfg.AI_NAMES[i], color = Cfg.RACER_COLORS[colors.pop_front()], human = false, peer = 1})
		i += 1
	var rng := Geo.Rng.new(seed_value ^ 0x3c6ef372)
	for k in range(out.size() - 1, 0, -1):
		var j := int(rng.next() * (k + 1))
		var tmp = out[k]
		out[k] = out[j]
		out[j] = tmp
	return out


func _begin(seed_value: int, roster: Array) -> void:
	racing = true
	me.ready = is_host
	net = NetRace.new()
	net.number = number
	net.my_id = my_id
	net.is_host = is_host
	net.send_msg = func(to: int, m: Array) -> void: msg(to, ["race", number, m])
	net.send_state = _state
	net.peers = players.map(func(q): return q.id).filter(func(id): return id != my_id)
	for q in roster:
		q.local = q.peer == my_id
		q.me = q.local and q.human
	started.emit(seed_value, roster)


## 결과 화면에서 대기실로: 다음 판도 뛸 준비가 됐다고 알린다. 다른 사람은 달리던 판을 끝까지 달린다
func to_lobby() -> void:
	set_me(me.name, me.color, true)


## 방장: 모두 들어왔다
func race_over() -> void:
	if is_host and racing:
		racing = false
		_tell_lobby()


func leave() -> void:
	link.close()
	net = null
	racing = false
