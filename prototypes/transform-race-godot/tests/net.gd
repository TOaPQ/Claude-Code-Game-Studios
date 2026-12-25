# PROTOTYPE - NOT FOR PRODUCTION
# 느리고 끊기는 연결 시험. 여러 참가자의 게임을 가짜 시간 위에서 한꺼번에 돌리고, 각자의 화면에 보인 남의 자리를 그 선수의 진짜 자리와 견준다.
#   godot --headless --path . res://tests/net.tscn -- --lag=100 --loss=2 --jitter=20 --peers=4 --total=4 --n=1 --seed=1
# lag = 왕복 지연(ms), loss = 사라지는 비율(%), jitter = 흔들림(ms). fps 를 주면 사람마다 화면 빠르기가 다르다 (--fps=60,144,30,60)
extends Node


class Peer:
	var ses: Session
	var race: Race
	var link: FakeLink
	var dt := 1.0 / 60.0
	var next := 0.0
	var driver := Driver.new()
	var bias := 0.0 # 이 컴퓨터 시계가 어긋난 정도
	var truth: Array = [] # [t, s, u, 상태]
	var seen := {} # 선수 번호 -> [[t, s, u, y, 상태]]
	var ranks: Array = []
	var clock_err: Array = []
	var end_order: Array = []


func _ready() -> void:
	var a := {lag = "100", loss = "0", jitter = "0", peers = "4", total = "4", n = "1", seed = "1", fps = "60,60,60,60,60,60,60,60"}
	for q in OS.get_cmdline_user_args():
		if q.begins_with("--") and q.contains("="):
			a[q.substr(2, q.find("=") - 2)] = q.substr(q.find("=") + 1)
	NetRace.REL_FADE = float(a.get("rel", NetRace.REL_FADE))
	NetRace.VU_FADE = float(a.get("vu", NetRace.VU_FADE))
	NetRace.ACU = float(a.get("acu", NetRace.ACU))
	NetRace.ACU_LP = float(a.get("lp", NetRace.ACU_LP))
	NetRace.FIX_RATE = float(a.get("fix", NetRace.FIX_RATE))
	for k in int(a.n):
		var r := _run(a, int(a.seed) + k)
		print(JSON.stringify(r))
	get_tree().quit()


func _run(a: Dictionary, seed_value: int) -> Dictionary:
	var hub := FakeLink.Hub.new()
	hub.rng.seed = seed_value * 977 + 13
	var n := int(a.peers)
	var fps: PackedStringArray = str(a.fps).split(",")
	var peers: Array[Peer] = []
	for i in n:
		var p := Peer.new()
		p.link = FakeLink.make(hub, i + 1)
		if i > 0:
			p.link.lag = float(a.lag) / 1000.0
			p.link.jitter = float(a.jitter) / 1000.0
			p.link.loss = float(a.loss) / 100.0
			p.bias = hub.rng.randf_range(-500, 500)
		p.dt = 1.0 / float(fps[i % fps.size()])
		p.next = hub.rng.randf() * p.dt
		var who := {name = "P%d" % (i + 1), color = i, ready = true}
		p.ses = Session.host_room(p.link, who) if i == 0 else Session.join_room(p.link, who)
		p.ses.local_clock = func() -> float: return hub.now + p.bias
		p.ses.started.connect(func(sd: int, roster: Array) -> void:
			p.race = Race.headless()
			p.race.setup(roster, sd)
			p.ses.net.start(p.race))
		peers.append(p)
	for p in peers:
		p.link.connect_all()
	var started := false
	var end := INF
	while hub.now < end:
		var p := peers[0]
		for q in peers:
			if q.next < p.next:
				p = q
		hub.now = p.next
		p.next += p.dt
		p.ses.poll(p.dt)
		if not started and hub.now > 4.0:
			for q in peers:
				if q.ses.is_host:
					for w in q.ses.players:
						w.ready = true
					q.ses.set_total(int(a.total))
					q.ses.start_race(seed_value)
			started = true
		if p.race:
			var race := p.race
			p.ses.net.advance_to(p.ses.race_now(), func(h: float) -> Dictionary: return p.driver.input(race.me, h))
			_log(p, peers[0].ses.t0, hub.now)
			if race.all_finished() and end == INF:
				end = hub.now + 1.5
			if race.t > 260.0:
				end = hub.now
		p.ses.after_frame()
	return _report(peers, hub, a, seed_value)


func _state(r: Racer) -> int:
	return (1 if not r.fly.is_empty() else 0) | (2 if r.fall > 0.0 else 0) | (4 if r.ride else 0) | (8 if r.stun > 0.0 else 0)


func _log(p: Peer, t0: float, now: float) -> void:
	var race := p.race
	var t := p.ses.net.clock()
	p.clock_err.append(p.ses.now() - now)
	for r in race.racers:
		var row := [t, r.s, r.u, r.y, _state(r)]
		if not p.seen.has(r.id):
			p.seen[r.id] = []
		p.seen[r.id].append(row)
	p.ranks.append([t, race.racers.map(func(r: Racer): return r.rank)])


static func _pct(a: Array, q: float) -> float:
	if a.is_empty():
		return 0.0
	a.sort()
	return a[mini(a.size() - 1, int(a.size() * q))]


static func _avg(a: Array) -> float:
	return 0.0 if a.is_empty() else a.reduce(func(x, y): return x + y, 0.0) / a.size()


func _report(peers: Array[Peer], hub: FakeLink.Hub, a: Dictionary, seed_value: int) -> Dictionary:
	var es := []
	var eu := []
	var fly_y := []
	var jerk := 0
	var back := 0
	var jump := 0
	var frames := 0
	var by_host := [[], []] # 방장이 본 오차, 참가자가 본 오차
	for p in peers:
		for r in p.race.racers:
			if r.local or r.peer == p.ses.my_id:
				continue
			var own: Peer = peers[r.peer - 1]
			var T: Array = own.seen[r.id]
			var S: Array = p.seen[r.id]
			var j := 1
			for i in range(1, S.size()):
				var q: Array = S[i]
				if q[0] < 0.5 or own.race.racers[r.id].finish_t > 0.0 and q[0] > own.race.racers[r.id].finish_t - 0.3:
					continue
				while j < T.size() - 1 and T[j][0] < q[0]:
					j += 1
				var A: Array = T[j - 1]
				var B: Array = T[j]
				var k := clampf((q[0] - A[0]) / maxf(1e-6, B[0] - A[0]), 0.0, 1.0)
				var ts: float = lerpf(A[1], B[1], k)
				var dt: float = q[0] - S[i - 1][0]
				if dt <= 1e-5:
					continue
				var vt: float = (B[1] - A[1]) / maxf(1e-6, B[0] - A[0])
				var vs: float = (q[1] - S[i - 1][1]) / dt
				frames += 1
				if vs < -0.5 and vt > 0.0:
					back += 1
				if absf(vs - vt) > 5.0:
					jerk += 1
				if absf(vs - vt) * dt > 1.0 and not (q[4] & 4) and not (S[i - 1][4] & 4):
					jump += 1
				if (q[4] | A[4]) & 7:
					fly_y.append(absf(lerpf(A[3], B[3], k) - q[3]))
				else:
					es.append(absf(ts - q[1]))
					eu.append(absf(lerpf(A[2], B[2], k) - q[2]))
					by_host[0 if p.ses.is_host else 1].append(es[-1])
	# 순위: 같은 시각에 방장과 참가자들의 화면에 보인 순위가 같은가
	var rank_same := 0
	var rank_all := 0
	var H: Array = peers[0].ranks
	for p in peers.slice(1):
		var j := 0
		for q in p.ranks:
			if q[0] < 1.0:
				continue
			while j < H.size() - 1 and H[j][0] < q[0]:
				j += 1
			rank_all += 1
			if H[j][1] == q[1]:
				rank_same += 1
	var final := []
	for p in peers:
		p.race.update_ranks()
		final.append(p.race.ranked().map(func(r: Racer): return "%d:%.3f" % [r.id, r.finish_t]))
	var same := final.all(func(f): return f == final[0])
	var L := {hits_sent = 0, hits_ok = 0, hits_dodged = 0, hits_late = 0, hits_no = 0, snaps = 0}
	var offs := []
	var offu := []
	for p in peers:
		for key in L:
			L[key] += p.ses.net.log[key]
		offs.append_array(p.ses.net.log.off_s)
		offu.append_array(p.ses.net.log.off_u)
	var per := []
	for p in peers:
		var r := p.race.me
		per.append({fin = snappedf(r.finish_t, 0.01), rank = r.rank, landed = r.stats.landed, hits = r.stats.hits})
	var secs: float = peers[0].race.t
	return {seed = seed_value, lag = a.lag, loss = a.loss, jitter = a.jitter, err_s = [_avg(es), _pct(es, 0.5), _pct(es, 0.95), _pct(es, 0.99), es.max() if es else 0.0].map(func(x): return snappedf(x, 0.001)), err_u = [_avg(eu), _pct(eu, 0.95), _pct(eu, 0.99)].map(func(x): return snappedf(x, 0.001)), fly_y = [snappedf(_avg(fly_y), 0.01), snappedf(_pct(fly_y, 0.95), 0.01)],
		err_host = snappedf(_avg(by_host[0]), 0.001), err_guest = snappedf(_avg(by_host[1]), 0.001), jerk = snappedf(100.0 * jerk / maxi(1, frames), 0.01), back = back, jump = jump, frames = frames,
		rank_same = snappedf(100.0 * rank_same / maxi(1, rank_all), 0.01), final_same = same, clock_ms = snappedf(1000.0 * _avg(peers.slice(1).map(func(p): return _avg(p.clock_err.slice(600).map(func(x): return absf(x))))), 0.1), log = L, off_s = snappedf(_pct(offs, 0.95), 0.01), off_u = snappedf(_pct(offu, 0.95), 0.01), per = per, kbps = snappedf(hub.bytes * 8.0 / 1000.0 / maxf(1.0, secs) / maxi(1, peers.size() - 1), 0.1)}
