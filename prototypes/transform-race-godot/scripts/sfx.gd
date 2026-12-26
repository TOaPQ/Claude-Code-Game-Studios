# PROTOTYPE - NOT FOR PRODUCTION
# 소리: 일레븐랩스로 뽑은 효과음과 음악(assets/sound). 합성한 전자음은 없다 (2026-12-26 모두 바꿨다).
# 규칙과 크기는 브라우저판 sound.js 를 그대로 옮겼다.
#   대부분의 소리는 watch() 가 매 프레임 선수들의 상태가 바뀐 것을 보고 낸다 (변신, 공격, 날아감, 착지, 발소리).
#   울음소리는 사용자가 빼라고 했다 (2026-12-26). 다시 넣지 말 것.
#   그래서 컴퓨터 선수도, 온라인으로 받은 다른 사람의 선수도 같은 소리가 난다.
#   음악: 메뉴, 경주, 결과(앞쪽 절반이면서 3등 안이면 이긴 음악, 아니면 진 음악). 단추 소리는 글자를 보고 네 가지로 나눈다.
#   남의 소리는 거리만큼 작고 옆으로 치우쳐 들린다. 음악, 드리프트, 부스터 바람, 바퀴 종은 나만 듣는다.
class_name Sfx
extends Node

## 소리 하나를 틀 때마다 (시험용). mine 이 false 면 남의 선수가 낸 소리
signal played(id: String, vol: float, pan: float, rate: float, mine: bool)

const DIR := "res://assets/sound/"
const MUSIC := 0.34 # 음악은 효과음 아래에 깔린다
const VOL := {whoosh = 0.6, hit = 0.9, fly = 0.55, thud = 0.8, poof = 0.75, sit = 0.8, step_me = 0.3, step_other = 0.18, loop = 0.42, tier = 0.7, turbo = 0.75, ignite = 0.85, pad = 0.7, jump = 0.5, smash = 0.8, bell = 0.75, moo = 0.8, result = 0.6, count = 0.35, go = 0.45, scrape = 0.3, hop = 0.25, sling = 0.5, fall = 0.55}
const MENU_MUSIC := 0.8 # 메뉴 음악은 경주 음악보다 조금 작게
const WIN_RANK := 3
## 단추 소리 [크기, 글자에 이 말이 있으면]. 없으면 click
const UI := {
	back = [0.3, ["돌아가기", "나가기", "취소"]],
	confirm = [0.4, ["혼자 달리기", "방 만들기", "출발", "다시", "참가", "들어가기", "한 판 더"]],
	click = [0.35, []],
	hover = [0.12, []],
}
const MASTER_DB := -2.5 # 전체 크기 (브라우저판과 같은 0.75배). 8명 경주를 녹음해 재면 다 겹쳐도 가장 큰 곳이 0 dB 를 넘지 않고, 평균은 -19 LUFS 쯤이다
const LIMIT_DB := -1.0 # 그래도 이보다 커지면 눌러 준다
const NEAR := 6.0 # 남의 소리: 여기까지는 그대로
const FAR := 45.0 # 여기서 0
const OTHER := 0.7
const PAN := 0.5
const GAP := 0.08 # 같은 소리의 최소 간격
const MAX_VOICES := 16 # 이만큼 울리고 있으면 발소리는 포기한다
const POOL := 32
const FADE := 0.15 # 이어지는 소리가 켜지고 꺼지는 시간
const DUCK := [0.55, 0.03, 0.2, 0.4] # 맞거나 부스터를 켤 때 음악을 줄이는 정도, 내려가는 시간, 머무는 시간, 돌아오는 시간
# 달리는 발소리: 그림의 다리가 땅에 닿는 순간마다 한 번. 다리별 박자는 걸음 표(Rig.RIGC 의 off)를 그대로 읽는다
## 모습마다 한 걸음짜리 소리가 몇 개 있나 (run_<모습>_<번호>)
const STEP_SETS := {goose = 4, capybara = 4, human = 4, kangaroo = 4, giraffe = 4, rhino = 4, elephant = 3, trex = 3}
## 모습별 크기 (dB). 작은 동물은 작게, 큰 동물은 크게
const STEP_DB := {goose = -6.0, capybara = -5.0, human = -4.0, kangaroo = -3.0, giraffe = -2.5, rhino = -1.5, elephant = -0.5, trex = 0.0}
const STEP_GAP := 0.035 # 한 선수의 발소리 사이 최소 간격
const STEP_RATE := 9.0 # 초당 발소리가 이보다 많아지면 거의 같이 딛는 발들은 첫 발만 낸다. 네 발이 고르게 딛는 코끼리는 한 발 걸러 낸다
const STEP_GROUP := 0.2 # 이 박자 안에 이어 딛는 발은 한 묶음
const STEP_LATE := [0.72, 0.13] # 앞 발소리 뒤 [둘째] 초 안에 이어지는 발은 [첫째] 배로 작게 (다그닥의 뒷박)
const STEP_FAST := [5.0, 0.6] # 초당 발소리가 [첫째]를 넘으면 그만큼 한 번을 작게, 가장 작게는 [둘째] 배
const LISTEN_STEPS := 2.5 # "소리 듣기" 에서 달리는 소리를 들려주는 시간
const STEP_NEAR := 3 # 발소리를 내는 남의 선수 수
## 시작 화면의 "소리 듣기" 에 나오는 순서와 이름
const LIST := [
	["bgm_menu", "메뉴 음악"], ["bgm_race", "경주 음악"], ["bgm_win", "이긴 음악"], ["bgm_lose", "진 음악"],
	["run_goose_1", "거위 달리기"], ["run_capybara_1", "카피바라 달리기"], ["run_human_1", "사람 달리기"], ["run_kangaroo_1", "캥거루 달리기"], ["run_giraffe_1", "기린 달리기"], ["run_rhino_1", "코뿔소 달리기"], ["run_elephant_1", "코끼리 달리기"], ["run_trex_1", "티라노 달리기"],
	["atk_whoosh", "휘두르기"], ["hit_impact_a", "맞음 1"], ["hit_impact_b", "맞음 2"], ["fly_away", "날아감"], ["land_thud", "착지"], ["capy_sit", "올라타기"],
	["drift_loop", "드리프트"], ["drift_tier", "드리프트 단계"], ["turbo_burst", "미니 터보"], ["boost_ignite", "부스터"], ["boost_wind_loop", "부스터 바람"], ["boost_pad", "가속 발판"],
	["jump", "점프"], ["log_smash", "통나무"], ["rock_smash", "바위"], ["transform_poof", "변신"], ["lap_bell", "바퀴 종"], ["cow_moo", "소"],
	["count_tick", "출발 셈"], ["count_go", "출발"], ["wall_scrape", "벽 긁힘"], ["sling_whoosh", "스쳐 지나감"], ["fall_slip", "떨어짐"], ["ui_click", "단추"], ["ui_hover", "단추에 올림"], ["ui_confirm", "시작 단추"], ["ui_back", "돌아가기 단추"],
]
const LOOPED := ["bgm_menu", "bgm_race", "drift_loop", "boost_wind_loop"]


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
	var crash := 0
	var ride := false
	var gait := 0.0
	var step_t := -9.0
	var step_k := 0


var muted := false:
	set(v):
		muted = v
		_set_buses()
var away := false: # 경주 화면이 아니다: 경주의 소리는 끄고 메뉴 음악과 단추 소리만 난다
	set(v):
		away = v
		_set_buses()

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
var _ui := {} # 단추 소리 -> AudioStreamPlayer
var _hush := false # "소리 듣기" 에서 하나라도 틀었으면 메뉴 음악을 쉰다
var _feet: Array[AudioStreamPlayer] = [] # "소리 듣기" 의 달리는 소리
var _walker := Seen.new()
var _walk_left := 0.0


func _ready() -> void:
	_bus("Music", "Master")
	_bus("Sfx", "Master")
	var lim := AudioEffectHardLimiter.new() # 여럿이 겹쳐도 찢어지지 않게
	lim.pre_gain_db = MASTER_DB
	lim.ceiling_db = LIMIT_DB
	AudioServer.add_bus_effect(0, lim)
	var ids: Array = LIST.map(func(q: Array) -> String: return q[0])
	for form: String in STEP_SETS:
		for k in STEP_SETS[form]:
			ids.append(_step_id(form, k))
	for id: String in ids:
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
		p.bus = {bgm_menu = "Master", bgm_race = "Music"}.get(id, "Sfx")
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
	for kind: String in UI: # 메뉴에서는 효과음 버스가 꺼져 있어서 따로 튼다
		_ui[kind] = AudioStreamPlayer.new()
		_ui[kind].stream = _clips["ui_" + kind]
		_ui[kind].volume_linear = UI[kind][0]
		add_child(_ui[kind])
	for i in 8:
		_feet.append(AudioStreamPlayer.new())
		add_child(_feet[i])
	_on = true
	_set_buses()


func _set_buses() -> void:
	if _on:
		for b in ["Music", "Sfx"]:
			AudioServer.set_bus_mute(AudioServer.get_bus_index(b), muted or away)


func _bus(bus: String, send: String) -> int:
	var i := AudioServer.bus_count
	AudioServer.add_bus(i)
	AudioServer.set_bus_name(i, bus)
	AudioServer.set_bus_send(i, send)
	return i


# ───────── 녹음된 소리 ─────────

## 한 번 나는 소리. o: rate 빠르기, jit 빠르기 흔들기, vjit 크기 흔들기, gap 같은 소리 최소 간격, low 자리가 없으면 포기, pan 좌우(-1..1), other 남의 소리, key 간격을 함께 재는 이름
func play(id: String, vol: float, o: Dictionary = {}) -> void:
	if muted or away or not _on:
		return
	# 남의 소리 때문에 내 소리가 빠지지는 않는다. 내 소리가 방금 났으면 남의 같은 소리는 쉰다
	var key: String = o.get("key", id)
	var other: bool = o.get("other", false)
	var gap: float = o.get("gap", GAP)
	if _clock - float(_last.get(key, -9.0)) < gap or (other and _clock - float(_last.get("~" + key, -9.0)) < gap):
		return
	if o.get("low", false) and sounding() >= MAX_VOICES:
		return
	_last["~" + key if other else key] = _clock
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
	played.emit(id, vol, pan, rate, not other)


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
	_listen_steps(dt)
	var pl := race.me
	var run := race.state == "run" and not held
	_loop("bgm_menu", not on and not muted and not _hush, MUSIC * MENU_MUSIC, dt)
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
		_watch_racer(q, quiet, close, dt)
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
	if pl.finished and not _finished:
		play("bgm_win" if pl.rank <= clampi(race.racers.size() / 2, 1, WIN_RANK) else "bgm_lose", VOL.result * MUSIC)
	_finished = pl.finished
	_state = race.state


## 발소리를 낼 가까운 선수 몇 명
func _nearest(race: Race, pl: Racer) -> Array:
	var others: Array = race.racers.filter(func(r: Racer) -> bool: return r != pl)
	if others.size() > STEP_NEAR:
		others.sort_custom(func(a: Racer, b: Racer) -> bool: return absf(a.s - pl.s) < absf(b.s - pl.s))
		others.resize(STEP_NEAR)
	return others


func _watch_racer(q: Seen, quiet: bool, close: Array, dt: float) -> void:
	var r := q.r
	var mine := r == _ear
	var flying := not r.fly.is_empty()
	if q.fresh or quiet:
		q.fresh = false
		q.form = r.form
		q.atk_n = r.atk_n
		q.fly = flying
		q.crash = r.crash_n
		q.ride = r.ride != null
		q.gait = r.gait_c
		return
	if r.form != q.form:
		q.form = r.form
		at("transform_poof", r.s, r.u, mine, VOL.poof, {gap = 0.1})
	if r.atk_n != q.atk_n:
		q.atk_n = r.atk_n
		at("atk_whoosh", r.s, r.u, mine, VOL.whoosh, {jit = 0.06})
	if flying != q.fly:
		q.fly = flying
		if flying:
			at(_impact(), r.s, r.u, mine, VOL.hit, {jit = 0.05, gap = 0.15, key = "hit"})
			at("fly_away", r.s, r.u, mine, VOL.fly, {jit = 0.04, gap = 0.3})
			if mine:
				duck()
		else:
			at("land_thud", r.s, r.u, mine, VOL.thud, {jit = 0.05})
	if r.crash_n != q.crash: # 벽에 박았다
		q.crash = r.crash_n
		at("land_thud", r.s, r.u, mine, VOL.thud, {jit = 0.05})
	if (r.ride != null) != q.ride:
		q.ride = r.ride != null
		if q.ride:
			at("capy_sit", r.s, r.u, mine, VOL.sit)
	_steps(q, mine, mine or r in close, dt)


func _step_id(form: String, k: int) -> String:
	return "run_%s_%d" % [form, k + 1]


## 발소리: 지난 프레임 뒤로 땅에 닿은 다리마다 한 번
func _steps(q: Seen, mine: bool, near: bool, dt: float) -> void:
	var r := q.r
	var from := q.gait
	var to := r.gait_c
	q.gait = to
	if not near or not STEP_SETS.has(r.form) or r.y > 0.03 or not r.fly.is_empty() or r.ride != null or r.fall > 0.0 or r.finished:
		return
	if to <= from or to - from > 0.5: # 서 있거나, 모습이 바뀌어 박자가 건너뛰었다
		return
	for v in _falls(q, r.form, from, to, dt):
		at(_step_id(r.form, q.step_k), r.s, r.u, mine, (VOL.step_me if mine else VOL.step_other) * v, {jit = 0.06, vjit = 0.2, gap = 0.03, low = true})


## 걸음 수가 from 에서 to 로 가는 사이에 땅에 닿은 발마다 그 소리의 크기 배수. 몇 번째 소리를 낼지는 q.step_k 에 남긴다
func _falls(q: Seen, form: String, from: float, to: float, dt: float) -> Array[float]:
	var out: Array[float] = []
	var off: Array = Rig.RIGC[form].gait.off
	var hz := (to - from) / maxf(dt, 0.001)
	var crowded := hz * off.size() > STEP_RATE
	var groups := 0
	for a: float in off:
		groups += int(_leads(a, off))
	for a: float in off:
		if floorf(to + a) <= floorf(from + a) or (crowded and not _leads(a, off)):
			continue
		var since := _clock - q.step_t
		if since < STEP_GAP:
			continue
		q.step_t = _clock
		var n: int = STEP_SETS[form]
		q.step_k = (q.step_k + _rng.randi_range(1, n - 1)) % n # 같은 소리를 연달아 내지 않는다
		var per := hz * (groups if crowded else off.size())
		var vol := db_to_linear(STEP_DB[form]) * clampf(sqrt(STEP_FAST[0] / maxf(per, 0.1)), STEP_FAST[1], 1.0)
		if since < STEP_LATE[1]:
			vol *= STEP_LATE[0]
		out.append(vol)
	return out


## 발소리가 너무 잦을 때도 소리를 낼 발인가: 묶음의 첫 발 (바로 앞에 딛는 발이 없다. off 가 클수록 먼저 딛는다).
## 네 발이 다 따로 딛으면 마주 보는 두 발만 (초당 열여섯 번이 되면 걸음이 뭉쳐 우르릉거리기만 한다)
func _leads(a: float, off: Array) -> bool:
	var first := func(x: float) -> bool:
		return not off.any(func(b: float) -> bool:
			var d := fposmod(b - x, 1.0)
			return d > 0.001 and d < STEP_GROUP)
	if off.size() == 4 and off.all(first):
		return fposmod(a, 0.5) < 0.01
	return first.call(a)


func _impact() -> String:
	return "hit_impact_a" if _rng.randf() < 0.5 else "hit_impact_b"


## 장애물이 부서졌다 (누가 부쉈든). 코앞이면 더 크게
func smash(o: Dictionary) -> void:
	_smash_at = _clock
	var k := 1.4 if _ear and absf(o.s - _ear.s) < 4.0 else 1.0
	at("log_smash" if o.type == "log" else "rock_smash", o.s, o.u, false, VOL.smash * k, {jit = 0.05, gap = 0.1})


func tick() -> void: play("count_tick", VOL.count, {rate = 1.5}) # 출발음보다 꼭 한 옥타브 아래
func go() -> void: play("count_go", VOL.go)
func scrape() -> void: play("wall_scrape", VOL.scrape, {jit = 0.1, vjit = 0.15})
func hop() -> void: play("jump", VOL.hop, {rate = 1.3, jit = 0.05}) # 드리프트를 시작하는 작은 깡충
func sling() -> void: play("sling_whoosh", VOL.sling)
func swish() -> void: play("sling_whoosh", VOL.sling * 0.7, {rate = 1.3, jit = 0.05}) # 아슬아슬하게 스치거나 통나무를 넘고 착지할 때
func fall() -> void: play("fall_slip", VOL.fall)
func jump() -> void: play("jump", VOL.jump, {jit = 0.04})
func pad() -> void: play("boost_pad", VOL.pad)
func moo() -> void: play("cow_moo", VOL.moo, {gap = 2.0})
func hit() -> void:
	play(_impact(), VOL.hit, {jit = 0.05, gap = 0.15, key = "hit"})
	duck()
func fire() -> void:
	play("boost_ignite", VOL.ignite)
	duck()
func crush() -> void:
	if _clock - _smash_at >= 0.12: # 방금 장애물이 부서지는 소리가 났으면 겹치지 않는다
		play("rock_smash", 0.75, {jit = 0.05, gap = 0.12})


## 단추를 눌렀다. 글자를 보고 소리를 고른다
func press(label: String) -> void:
	for kind: String in ["back", "confirm"]:
		if UI[kind][1].any(func(w: String) -> bool: return label.contains(w)):
			_press(kind)
			return
	_press("click")


func hover() -> void:
	_press("hover")


func _press(kind: String) -> void:
	if not muted and _on:
		_ui[kind].play()
		played.emit("ui_" + kind, UI[kind][0], 0.0, 1.0, true)


## 하나씩 들어 보기. 음악과 이어지는 소리는 다시 누르면 꺼진다. 소리를 꺼 두었어도 난다
func listen(id: String) -> void:
	var again: bool = _preview.playing and _preview.stream == _clips[id] and id in LOOPED
	listen_stop()
	_hush = true
	if again:
		return
	if id.begins_with("run_"): # 한 걸음만 들으면 알 수 없어서, 그 동물이 제 속도로 달리는 소리를 들려준다
		_walker.form = id.get_slice("_", 1)
		_walk_left = LISTEN_STEPS
		return
	_preview.stream = _clips[id]
	_preview.volume_linear = MUSIC if id.begins_with("bgm") else 0.9
	_preview.play()


func listen_stop() -> void:
	_preview.stop()
	_walk_left = 0.0
	_hush = false


func _listen_steps(dt: float) -> void:
	if _walk_left <= 0.0:
		return
	_walk_left -= dt
	var from := _walker.gait
	_walker.gait += dt * Rig.pace(Rig.RIGC[_walker.form], Cfg.speed(_walker.form), 1.0)
	for v in _falls(_walker, _walker.form, from, _walker.gait, dt):
		var p: AudioStreamPlayer = _feet.pop_front()
		_feet.append(p)
		p.stream = _clips[_step_id(_walker.form, _walker.step_k)]
		p.volume_linear = 0.9 * v
		p.play()
