# PROTOTYPE - NOT FOR PRODUCTION
# 소리: 녹음된 소리와 음악(assets/sound), 그리고 신호음 같은 짧은 합성음.
# 규칙과 크기는 브라우저판 sound.js 를 그대로 옮겼다.
#   대부분의 소리는 watch() 가 매 프레임 선수들의 상태가 바뀐 것을 보고 낸다 (변신, 공격, 날아감, 착지, 발소리).
#   그래서 컴퓨터 선수도, 온라인으로 받은 다른 사람의 선수도 같은 소리가 난다.
#   남의 소리는 거리만큼 작고 옆으로 치우쳐 들린다. 음악, 드리프트, 부스터 바람, 바퀴 종은 나만 듣는다.
class_name Sfx
extends Node

## 소리 하나를 틀 때마다 (시험용). mine 이 false 면 남의 선수가 낸 소리
signal played(id: String, vol: float, pan: float, rate: float, mine: bool)

const RATE := 22050
const DIR := "res://assets/sound/"
const MUSIC := 0.34 # 음악은 효과음 아래에 깔린다
const VOL := {voice = 0.8, whoosh = 0.6, hit = 0.9, fly = 0.55, thud = 0.8, poof = 0.75, sit = 0.8, step_me = 0.3, step_other = 0.18, loop = 0.42, tier = 0.7, turbo = 0.75, ignite = 0.85, pad = 0.7, jump = 0.5, smash = 0.8, bell = 0.75, moo = 0.8, crowd = 0.5, result = 0.6}
const MASTER_DB := -6.0 # 다 겹치면 한계를 5.6 dB 넘어서 (8명 경주를 녹음해 잰 값) 전체를 그만큼 낮춘다. 소리끼리의 크기 비율은 그대로다
const NEAR := 6.0 # 남의 소리: 여기까지는 그대로
const FAR := 45.0 # 여기서 0
const OTHER := 0.7
const PAN := 0.5
const GAP := 0.08 # 같은 소리의 최소 간격
const VOICE_GAP := 1.2 # 한 선수의 울음소리 간격
const MAX_VOICES := 16 # 이만큼 울리고 있으면 발소리는 포기한다
const POOL := 32
const FADE := 0.15 # 이어지는 소리가 켜지고 꺼지는 시간
const DUCK := [0.55, 0.03, 0.2, 0.4] # 맞거나 부스터를 켤 때 음악을 줄이는 정도, 내려가는 시간, 머무는 시간, 돌아오는 시간
# 모습별 발소리: [소리, 한 주기에 나는 횟수, 빠르기 배수, 한 주기에 가는 거리 m (걸음 표와 같은 값)]
const STEP := {
	goose = ["fs_webbed", 2, 1.1, 3.4], capybara = ["fs_paws", 2, 1.05, 3.6], human = ["fs_sneaker", 2, 1.0, 4.0], kangaroo = ["fs_hop", 1, 1.0, 7.5],
	giraffe = ["fs_hoof", 2, 0.9, 5.3], rhino = ["fs_heavy", 2, 1.15, 4.6], elephant = ["fs_heavy", 2, 0.9, 3.9], trex = ["fs_heavy", 2, 0.75, 9.0],
}
const STEP_GAP := 0.1
const STEP_MIN := 0.14 # 이보다 잦으면 한 걸음 건너 한 번
const STEP_NEAR := 3 # 발소리를 내는 남의 선수 수
## 시작 화면의 "소리 듣기" 에 나오는 순서와 이름
const LIST := [
	["bgm_race", "배경 음악"], ["bgm_result", "결과 음악"],
	["vo_goose", "거위"], ["vo_capybara", "카피바라"], ["vo_human", "사람"], ["vo_kangaroo", "캥거루"], ["vo_giraffe", "기린"], ["vo_rhino", "코뿔소"], ["vo_elephant", "코끼리"], ["vo_trex", "티라노"],
	["fs_webbed", "물갈퀴 발"], ["fs_paws", "작은 발"], ["fs_sneaker", "운동화"], ["fs_hoof", "발굽"], ["fs_heavy", "무거운 발"], ["fs_hop", "깡충"],
	["atk_whoosh", "휘두르기"], ["hit_impact_a", "맞음 1"], ["hit_impact_b", "맞음 2"], ["fly_away", "날아감"], ["land_thud", "착지"], ["capy_sit", "올라타기"],
	["drift_loop", "드리프트"], ["drift_tier", "드리프트 단계"], ["turbo_burst", "미니 터보"], ["boost_ignite", "부스터"], ["boost_wind_loop", "부스터 바람"], ["boost_pad", "가속 발판"],
	["jump", "점프"], ["log_smash", "통나무"], ["rock_smash", "바위"], ["transform_poof", "변신"], ["lap_bell", "바퀴 종"], ["cow_moo", "소"], ["crowd_cheer", "환호"],
]
const LOOPED := ["bgm_race", "drift_loop", "boost_wind_loop"]


## 동시에 울리는 자리 하나. 좌우를 따로 치우치게 하려고 자리마다 버스가 하나씩 있다
class Voice:
	var player: AudioStreamPlayer
	var panner: AudioEffectPanner
	var until := -1.0


## 선수 한 명의 지난 프레임 상태
class Seen:
	var r: Racer
	var fresh := true
	var form := ""
	var atk_n := 0
	var fly := false
	var ride := false
	var s := 0.0
	var walked := 0.0
	var voice_t := -9.0
	var step_t := -9.0


var muted := false:
	set(v):
		muted = v
		if _on:
			for b in ["Music", "Sfx"]:
				AudioServer.set_bus_mute(AudioServer.get_bus_index(b), v)

var _on := false # 소리를 낼 수 있다 (화면 없이 규칙만 도는 판에서는 꺼져 있다)
var _clock := 0.0
var _rng := RandomNumberGenerator.new() # 경주의 난수를 건드리지 않게 따로 쓴다
var _clips := {}
var _last := {} # 소리 -> 마지막으로 난 때
var _voices: Array[Voice] = []
var _loops := {} # 이어지는 소리 -> AudioStreamPlayer
var _duck_at := -9.0
var _smash_at := -9.0
var _ear: Racer = null
var _seen: Array[Seen] = []
var _state := ""
var _lap := 0
var _tier := 0
var _turbo_t := 0.0
var _finished := false
var _preview: AudioStreamPlayer
# 합성음
var _cache := {}
var _players: Array[AudioStreamPlayer] = []
var _next := 0


func _ready() -> void:
	for i in 10:
		var p := AudioStreamPlayer.new()
		add_child(p)
		_players.append(p)
	_bus("Music", "Master")
	_bus("Sfx", "Master")
	var lim := AudioEffectHardLimiter.new() # 여럿이 겹쳐도 찢어지지 않게
	lim.pre_gain_db = MASTER_DB
	lim.ceiling_db = -0.5
	AudioServer.add_bus_effect(0, lim)
	for q in LIST:
		var id: String = q[0]
		_clips[id] = load(DIR + id + (".ogg" if id.begins_with("bgm") else ".wav"))
	for id: String in LOOPED:
		var clip: AudioStream = _clips[id]
		if clip is AudioStreamWAV:
			clip.loop_mode = AudioStreamWAV.LOOP_FORWARD
			clip.loop_end = roundi(clip.get_length() * clip.mix_rate)
		else:
			clip.loop = true
		var p := AudioStreamPlayer.new()
		p.stream = clip
		p.bus = "Music" if id == "bgm_race" else "Sfx"
		p.volume_linear = 0.0
		add_child(p)
		_loops[id] = p
	for i in POOL:
		var q := Voice.new()
		q.player = AudioStreamPlayer.new()
		q.player.bus = "Voice%d" % i
		q.panner = AudioEffectPanner.new()
		AudioServer.add_bus_effect(_bus(q.player.bus, "Sfx"), q.panner)
		add_child(q.player)
		_voices.append(q)
	_preview = AudioStreamPlayer.new()
	add_child(_preview)
	_on = true
	muted = muted


func _bus(bus: String, send: String) -> int:
	var i := AudioServer.bus_count
	AudioServer.add_bus(i)
	AudioServer.set_bus_name(i, bus)
	AudioServer.set_bus_send(i, send)
	return i


# ───────── 녹음된 소리 ─────────

## 한 번 나는 소리. o: rate 빠르기, jit 빠르기 흔들기, vjit 크기 흔들기, gap 같은 소리 최소 간격, low 자리가 없으면 포기, pan 좌우(-1..1), other 남의 소리
func play(id: String, vol: float, o: Dictionary = {}) -> void:
	var key := id + ("~" if o.get("other", false) else "") # 남의 소리 때문에 내 소리가 빠지지 않게 간격을 따로 잰다
	if muted or not _on or _clock - float(_last.get(key, -9.0)) < o.get("gap", GAP):
		return
	if o.get("low", false) and sounding() >= MAX_VOICES:
		return
	_last[key] = _clock
	var rate: float = o.get("rate", 1.0) * (1.0 + _rng.randf_range(-1.0, 1.0) * o.get("jit", 0.0))
	vol *= 1.0 + _rng.randf_range(-1.0, 1.0) * o.get("vjit", 0.0)
	var pan: float = o.get("pan", 0.0)
	var q := _voices[0]
	for w in _voices: # 빈자리, 없으면 가장 먼저 끝날 자리
		if w.until < q.until:
			q = w
	q.until = _clock + _clips[id].get_length() / rate
	# 브라우저의 좌우 나누기(양쪽 세기의 제곱 합이 일정)와 같은 크기가 되게 맞춘다. 한가운데 소리는 그쪽도 나누지 않는다
	var l := cos((pan + 1.0) * PI / 4.0) if pan != 0.0 else 1.0
	var r := sin((pan + 1.0) * PI / 4.0) if pan != 0.0 else 1.0
	q.panner.pan = (r - l) / (r + l)
	q.player.stream = _clips[id]
	q.player.pitch_scale = rate
	q.player.volume_linear = vol * (l + r) * 0.5
	q.player.play()
	played.emit(id, vol, pan, rate, not o.get("other", false))


## 코스 위 (s, u) 에서 나는 소리: 내 선수면 그대로, 남이면 거리만큼 작게
func at(id: String, s: float, u: float, mine: bool, vol: float, o: Dictionary = {}) -> void:
	if mine or _ear == null:
		play(id, vol, o)
		return
	var d := Vector2(s - _ear.s, u - _ear.u).length()
	if d >= FAR:
		return
	var k := (1.0 if d <= NEAR else 1.0 - (d - NEAR) / (FAR - NEAR)) * OTHER
	play(id, vol * k, o.merged({pan = clampf((u - _ear.u) / 9.0, -1.0, 1.0) * PAN, other = true}))


## 지금 울리고 있는 소리의 수
func sounding() -> int:
	var n := 0
	for q in _voices:
		if q.until > _clock:
			n += 1
	return n


## 음악을 잠깐 줄인다
func duck() -> void:
	_duck_at = _clock


func _duck_gain() -> float:
	var t := _clock - _duck_at
	if t < DUCK[1]:
		return lerpf(1.0, DUCK[0], t / DUCK[1])
	t -= DUCK[1] + DUCK[2]
	return lerpf(DUCK[0], 1.0, clampf(t / DUCK[3], 0.0, 1.0))


func _loop(id: String, want: bool, vol: float, dt: float) -> void:
	var p: AudioStreamPlayer = _loops[id]
	if want and not p.playing:
		p.play()
	if p.playing:
		p.volume_linear = move_toward(p.volume_linear, vol if want else 0.0, vol * dt / FADE)
		if not want and p.volume_linear <= 0.0:
			p.stop()


## 매 프레임: 선수 상태가 바뀐 것을 보고 소리를 낸다. on = 경주가 보이는 화면인가, held = 멈춰 있는가
func watch(dt: float, race: Race, on: bool, held: bool) -> void:
	if not _on:
		return
	_clock += dt
	var pl := race.me
	var run := race.state == "run" and not held
	var bgm: AudioStreamPlayer = _loops.bgm_race
	bgm.stream_paused = held and on
	if not held or not on:
		_loop("bgm_race", on and pl != null and race.state != "end" and not pl.finished, 1.0, dt)
	AudioServer.set_bus_volume_linear(AudioServer.get_bus_index("Music"), MUSIC * _duck_gain())
	if not on or pl == null:
		_loop("drift_loop", false, VOL.loop, dt)
		_loop("boost_wind_loop", false, VOL.loop, dt)
		_state = ""
		return
	_ear = pl
	if _seen.size() != race.racers.size() or _seen[0].r != race.racers[0]: # 새 판
		_seen.clear()
		for r in race.racers:
			var q := Seen.new()
			q.r = r
			_seen.append(q)
		_state = ""
		_finished = false
	var quiet := race.state == "count" or (_state != race.state and race.state != "run") # 출발 전에는 상태만 맞춰 둔다
	var close := _nearest(race, pl)
	for q in _seen:
		_watch_racer(q, quiet, close)
	# 내 선수만 듣는 소리
	var R := Cfg.RACE
	_loop("drift_loop", run and pl.drifting and pl.y <= 0.05 and not pl.finished, VOL.loop, dt)
	_loop("boost_wind_loop", run and pl.nitro_t > 0.0 and not pl.finished, VOL.loop, dt)
	var tier := 0
	if pl.drifting:
		tier = 3 if pl.drift_c >= R.t3 else (2 if pl.drift_c >= R.t2 else (1 if pl.drift_c >= R.t1 else 0))
	if tier > _tier and run:
		play("drift_tier", VOL.tier, {rate = pow(2.0, (tier - 1) * 3.0 / 12.0)})
	_tier = tier
	if pl.turbo_t > _turbo_t + 0.05 and run:
		play("turbo_burst", VOL.turbo, {jit = 0.04})
	_turbo_t = pl.turbo_t
	var lap := int(maxf(0.0, pl.s) / Course.LAP)
	if run and _state == "run" and lap > _lap and lap < Course.LAPS:
		play("lap_bell", VOL.bell)
	_lap = lap
	if _state == "count" and run:
		play("crowd_cheer", VOL.crowd, {gap = 5.0})
	if pl.finished and not _finished:
		play("crowd_cheer", VOL.crowd, {gap = 1.0})
		play("bgm_result", VOL.result * MUSIC)
	_finished = pl.finished
	_state = race.state


## 발소리를 낼 가까운 선수 몇 명
func _nearest(race: Race, pl: Racer) -> Array:
	var others: Array = race.racers.filter(func(r: Racer) -> bool: return r != pl)
	if others.size() > STEP_NEAR:
		others.sort_custom(func(a: Racer, b: Racer) -> bool: return absf(a.s - pl.s) < absf(b.s - pl.s))
		others.resize(STEP_NEAR)
	return others


func _watch_racer(q: Seen, quiet: bool, close: Array) -> void:
	var r := q.r
	var mine := r == _ear
	var flying := not r.fly.is_empty()
	if q.fresh or quiet:
		q.fresh = false
		q.form = r.form
		q.atk_n = r.atk_n
		q.fly = flying
		q.ride = r.ride != null
		q.s = r.s
		q.walked = 0.0
		return
	if r.form != q.form:
		q.form = r.form
		at("transform_poof", r.s, r.u, mine, VOL.poof, {gap = 0.1})
		_voice(q, mine)
	if r.atk_n != q.atk_n:
		q.atk_n = r.atk_n
		at("atk_whoosh", r.s, r.u, mine, VOL.whoosh, {jit = 0.06})
		_voice(q, mine)
	if flying != q.fly:
		q.fly = flying
		if flying:
			at(_impact(), r.s, r.u, mine, VOL.hit, {jit = 0.05, gap = 0.15})
			at("fly_away", r.s, r.u, mine, VOL.fly, {jit = 0.04, gap = 0.3})
			if mine:
				duck()
		else:
			at("land_thud", r.s, r.u, mine, VOL.thud, {jit = 0.05})
	if (r.ride != null) != q.ride:
		q.ride = r.ride != null
		if q.ride:
			at("capy_sit", r.s, r.u, mine, VOL.sit)
	# 발소리: 달린 거리로 박자를 잡는다
	var ds := r.s - q.s
	q.s = r.s
	if not STEP.has(r.form) or r.y > 0.03 or flying or r.ride != null or r.fall > 0.0 or r.finished:
		q.walked = 0.0
		return
	if ds > 0.0 and ds < 4.0:
		q.walked += ds
	var S: Array = STEP[r.form]
	var every: float = S[3] / S[1]
	if every / maxf(1.0, absf(r.v)) < STEP_MIN:
		every *= 2.0
	if q.walked < every:
		return
	q.walked = fmod(q.walked, every)
	if _clock - q.step_t < STEP_GAP or not (mine or r in close):
		return
	q.step_t = _clock
	at(S[0], r.s, r.u, mine, VOL.step_me if mine else VOL.step_other, {rate = S[2], jit = 0.08, vjit = 0.15, gap = 0.03, low = true})


func _voice(q: Seen, mine: bool) -> void:
	if _clock - q.voice_t < VOICE_GAP or not _clips.has("vo_" + q.r.form):
		return
	q.voice_t = _clock
	at("vo_" + q.r.form, q.r.s, q.r.u, mine, VOL.voice, {jit = 0.03, gap = 0.2})


func _impact() -> String:
	return "hit_impact_a" if _rng.randf() < 0.5 else "hit_impact_b"


## 장애물이 부서졌다 (누가 부쉈든). 코앞이면 더 크게
func smash(o: Dictionary) -> void:
	_smash_at = _clock
	var k := 1.4 if _ear and absf(o.s - _ear.s) < 4.0 else 1.0
	at("log_smash" if o.type == "log" else "rock_smash", o.s, o.u, false, VOL.smash * k, {jit = 0.05, gap = 0.1})


func jump() -> void: play("jump", VOL.jump, {jit = 0.04})
func pad() -> void: play("boost_pad", VOL.pad)
func moo() -> void: play("cow_moo", VOL.moo, {gap = 2.0})
func hit() -> void:
	play(_impact(), VOL.hit, {jit = 0.05, gap = 0.15})
	duck()
func fire() -> void:
	play("boost_ignite", VOL.ignite)
	duck()
func crush() -> void:
	if _clock - _smash_at >= 0.12: # 방금 장애물이 부서지는 소리가 났으면 겹치지 않는다
		play("rock_smash", 0.75, {jit = 0.05, gap = 0.12})


## 하나씩 들어 보기. 음악과 이어지는 소리는 다시 누르면 꺼진다. 소리를 꺼 두었어도 난다
func listen(id: String) -> void:
	var again: bool = _preview.playing and _preview.stream == _clips[id] and id in LOOPED
	_preview.stop()
	if again:
		return
	_preview.stream = _clips[id]
	_preview.volume_linear = MUSIC if id.begins_with("bgm") else 0.9
	_preview.play()


func listen_stop() -> void:
	_preview.stop()


# ───────── 합성음 ─────────
# 브라우저판 beep() 과 같은 식 (주파수와 크기가 지수로 줄어든다)

## type: "sine" "square" "sawtooth" "triangle", noise = true 면 걸러 낸 잡음
func beep(type: String, f0: float, f1: float, dur: float, vol: float = 0.15, noise: bool = false) -> void:
	if muted or not _on:
		return
	var key := "%s|%d|%d|%.2f|%.2f|%s" % [type, int(f0 / 20.0) * 20, int(f1 / 20.0) * 20, dur, vol, noise]
	if not _cache.has(key):
		_cache[key] = _make(type, f0, f1, dur, vol, noise)
	var p := _players[_next]
	_next = (_next + 1) % _players.size()
	p.stream = _cache[key]
	p.play()


func _make(type: String, f0: float, f1: float, dur: float, vol: float, noise: bool) -> AudioStreamWAV:
	var n := int(RATE * dur)
	var data := PackedByteArray()
	data.resize(n * 2)
	var ph := 0.0
	var lp := 0.0
	var rng := RandomNumberGenerator.new()
	rng.seed = 12345
	for i in n:
		var t := float(i) / n
		var f := f0 * pow(f1 / f0, t)
		var g := vol * pow(0.001 / vol, t)
		var v := 0.0
		if noise:
			var x := (rng.randf() * 2.0 - 1.0) * (1.0 - t)
			var a := clampf(TAU * f / RATE, 0.0, 1.0)
			lp += (x - lp) * a
			v = lp
		else:
			ph = fmod(ph + f / RATE, 1.0)
			match type:
				"square": v = 1.0 if ph < 0.5 else -1.0
				"sawtooth": v = ph * 2.0 - 1.0
				"triangle": v = 4.0 * absf(ph - 0.5) - 1.0
				_: v = sin(ph * TAU)
		data.encode_s16(i * 2, int(clampf(v * g, -1.0, 1.0) * 32767.0))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.data = data
	return w


func tick() -> void: beep("square", 440, 440, 0.12, 0.1)
func go() -> void: beep("square", 880, 880, 0.4, 0.12)
func fall() -> void: beep("sine", 700, 120, 0.7, 0.12)
func land() -> void: beep("sine", 500, 900, 0.15, 0.1)
