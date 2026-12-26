# PROTOTYPE - NOT FOR PRODUCTION
# 조절 값. 브라우저판 main.js 의 CFG 를 숫자 그대로 옮겼다 (게임 수치는 전부 여기).
class_name Cfg
extends RefCounted

## 전체 빠르기: 모든 모습의 속도와 가속 효과에 곱한다 (브라우저판 CFG.pace). 2026-12-27 "속도감이 너무 떨어져": 1.3 -> 1.75 -> 2.0
const PACE := 2.0
const ACCEL := PACE / 1.75 # 표의 accel 은 1.75 때 정한 값이라 빨라진 만큼 같이 키운다
const GRAVITY := 22.0
const FALL_TIME := 1.0
const IMMUNE := 2.0
const STUN_SPEED := 0.6
## thump = 큰 동물의 발이 닿을 때 카메라가 내려앉는 거리(m), follow = 카메라가 따라붙는 빠르기
const CAM := {back = 4.5, back_big = 5.0, up = 2.5, up_big = 1.7, look = 7.0, fov = 64.0, fov_fast = 32.0, thump = 0.16, follow = 10.0}
const THROTTLE := {accel = 1.0 / 3.0, brake = 1.3, reverse = 0.7, coast = 0.1, reverse_speed = 0.45}
## 부스터: boost 는 PACE 를 곱해서 쓴다
const NITRO := {fill = 14.0, fill_slow = 20.0, boost = 12.0, time = 2.2, fov = 11.0, shake = 0.12, lines = 1.5}
## 드리프트 느낌 (브라우저판 DRIFT_FEEL): 시작할 때 폴짝 뛰고, 몸이 안쪽으로 크게 틀어지고, 카메라가 굽은 쪽을 본다
const DRIFT_FEEL := {hop = 3.4, yaw = 0.95, roll = 0.4, cam_turn = 0.16, cam_roll = 0.085, dust = 38.0, dust_out = 4.5, tint = 0.5}
## 생물: 불꽃을 내지 않고 발밑 흙먼지를 날린다. 부스터와 미니 터보 중에는 몸을 앞으로 숙인다
const LIVING := ["human", "rhino", "giraffe", "kangaroo", "elephant", "capybara", "goose", "trex"]
const LEAN := {nitro = 0.16, turbo = 0.08}
const RACE := {
	drift_min_v = 0.75, drift_bias = 0.06, bias_in = 0.3, bias_out = -0.16, drift_snap = 4.0, drift_slide = 0.0, drift_k = 0.003, drift_v = 1.0,
	t1 = 0.6, t2 = 1.2, t3 = 2.0, turbo1 = [0.15, 0.9], turbo2 = [0.22, 1.3], turbo3 = [0.3, 1.8],
	sparks = [0xf2ead8, 0x4fb8ff, 0xff8a2a, 0xc46bff], drift_nitro = 0.1, air = [0.45, 0.9],
	wall_decay = 0.3, wall_floor = 0.65, wall_floor_slow = 0.75, wall_back = 0.5,
	start_win = 0.3, start = [0.2, 1.5], cap = 1.6, assist_turn = 2.2, assist_edge = 2.2,
	draft_min = 3.0, draft_max = 20.0, draft_w = 2.6, draft_need = 0.7, draft = 0.12, sling = 0.18, sling_t = 1.4, draft_nitro = 0.05,
	ai_start = 0.35, ai_drift = 0.3,
	comeback = [0.0, 0.8, 2.0, 4.0], # 뒤처질수록 센 모습이 잘 나온다. 4명 기준이고 인원이 다르면 사이값을 쓴다
}

## 드리프트를 안 쓰면 벽에 박는다 (2026-12-27 사용자): 살짝 피하는 것(burst 라디안까지)은 예전처럼 빠르고, 그보다 계속 꺾으면
## 옆으로 버티는 힘 g (m/s2) 까지만 돈다. 최고 속도에서 도는 반지름 = v x v / g
const GRIP := {g = 9.8, burst = 0.36}
## 벽: 벽 쪽으로 vn (m/s) 보다 빠르게 닿으면 튕겨 나온다. 속도가 keep 배로 줄고 hold 초 동안 최고 속도의 cap 배를 못 넘는다
const CRASH := {vn = 3.6, keep = 0.33, hold = 1.1, cap = 0.36, back = 7.0, cd = 1.2, bump = 0.45}
## 컴퓨터 선수가 큰 굽이를 도는 법: 드리프트 / 속도를 줄여서 / 벽에 박기
const AI_BEND := {drift = 0.82, brake = 0.1, slow = 0.72}
## 뒤처졌을 때 따라잡는 길: 관문에 걸린 번개를 지나가면 그 자리에서 부스터가 터진다 (모아 둔 게이지는 그대로).
## 1등과의 거리 full m 이면 time 초, 더 멀면 최대 over 배. from m 안이면 번개가 없다
const CATCH_UP := {from = 8.0, full = 60.0, far = 150.0, over = 1.6, time = 2.0}

# ───────── 경주 규칙 (브라우저판 CFG, SIZE, RIDE, GATE_AT) ─────────
const MAX_PLAYERS := 8
const DEFAULT_TOTAL := 6 # 2026-12-27 "공격할 기회가 잘 안 오는 것 같은": 4명 -> 6명
## 한 바퀴 안에서 변신 관문이 서는 자리 (m). 사용자 2026-12-25 "일단 3개로 하자"
const GATE_AT := [186.0, 617.0, 929.0]
## 출발 줄: 앞줄 넷은 브라우저판과 같은 자리, 다섯째부터는 back 만큼 뒷줄
const GRID := {s0 = 4.0, stagger = 2.5, gap = 3.6, row = 4, back = 6.5} # 다섯 명부터는 앞줄 넷이 back 만큼 앞에 서고 뒷줄이 원래 자리에 선다
## 가속 발판: 밟으면 부스터가 nitro 초 동안 그대로 터진다 (2026-12-27 "밟아도 부스트급으로 이동 속도가 증가하나"). kick = 그 자리에서 붙는 속도 (m/s), add 는 PACE 를 곱해서 쓴다
const BOOST := {add = 7.0, time = 0.4, nitro = 1.1, kick = 7.0}
const SURGE := {add = 4.0, time = 1.0} # 변신 직후
const LAND_BURST := {add = 3.0, time = 1.0} # 사람이 통나무를 깨끗이 넘었을 때
const POP_T := 0.4
const MUD_SLOW := 0.55
const RAMP := {up = 5.5, per_speed = 0.2, min_speed = 7.0, height = 1.1}
const OBSTACLE_STUN := 0.5
const HERD := {every = [200.0, 280.0], cows = 7, speed = 6.5, rest = [1.0, 2.5], margin = 15.0, stun = 1.0, fling = 8.0, up = 5.0}
const SHORTCUT := {count = 6, hw = 2.6, boost_t = 2.4, low_mk = 2.0, jump_y = 0.5}
const FORK := {spots = [[1041.9, 1141.9]], fast = 1.0, wall = 0.5, signs = [-27.0, 3.0]} # fast = 빠른 쪽 (굽이 안쪽), signs = 갈라지는 곳에서 몇 m 에 표지판을 세우나
## 공격 (2026-12-27 "타겟 표시 뜨면은 그 상태에서 공격하면은 그냥 자동으로 때리게"): 바닥 표시는 없다. 네모 표시가 뜬 상대 하나는 누르면 무조건 맞는다.
## 범위는 몸 앞 reach m, 뒤 back m, 몸 옆으로 w0 (몸 앞) ~ w1 (끝) m (Race.in_zone). 컴퓨터 선수의 공격은 때리는 순간 lock m 넘게 벗어나 있으면 빗나가고, 뛰어서 피할 수도 있다.
## wind / ai_wind = 사람과 컴퓨터의 예고 시간, cd / cd_hit / ai_cd = 다시 쓸 수 있을 때까지 (빗나감 / 맞힘 / 컴퓨터), rest = 컴퓨터가 방금 맞은 선수를 봐주는 시간,
## hit_boost = 맞히면 부스터가 붙는 시간 (0 이면 꺼진다)
const ATTACK := {reach = 16.0, back = 5.0, w0 = 3.0, w1 = 4.5, lock = 3.0, stun = 0.7, fling = 6.0, up = 5.0, wind = 0.14, ai_wind = 0.5, cd = 0.8, cd_hit = 2.2, ai_cd = 3.5, rest = 20.0, hit_boost = 0.8}
## 컴퓨터 선수는 사람 근처에 모인다: 가장 가까운 사람과 d m 벌어지면 속도를 k 만큼 늦추거나 서두른다 (때릴 상대가 늘 가까이 있게)
const PACK := {k = 0.06, d = 50.0}
const FEEL := {stun_mul = 0.5, stun_min = 0.25, stun_max = 0.55, keep_v = 0.6, k_min = 0.7, k_max = 2.6, push_max = 16.0, up_max = 16.0, hit_stop = 0.09, wind = 0.3, dodge_t = 0.3, dodge_cd = 1.0, dodge_gain = 0.3, ai_dodge = 0.1, near_dist = 1.3, near_gain = 0.1, near_cd = 0.6}
## 공격에 맞으면 그 자리에서 바로 위로 솟았다가 멈춘 채 내려온다 (2026-12-27 "대각선이 아니라 위로"). height + height_k x (덩치 차이) = 높이, hang = 꼭대기에 머무는 정도.
## 카메라가 따라 올라간다: cam_rise = 몸 높이의 몇 배까지, cam_dist = [거리, 키마다 더], cam_over = 몸 가운데보다 얼마나 위
const FLY := {back = 0.0, time = 1.8, per_stun = 0.6, t_min = 1.6, t_max = 2.3, height = 11.0, height_k = 2.0, out = 0.0, hang = 2.4, cam_rise = 0.97, cam_dist = [1.8, 1.3], cam_over = 1.1}
## 날아가는 몸이 뼈 없이 뒤틀리는 모양 (2026-12-27 "뼈가 없는 것처럼 온몸이 막 뒤틀려가지고", How to Fish 의 죽는 장면). w = 두 물결의 빠르기, lag = 마디마다 늦는 정도,
## limb / twist / leg / knee = 흔들리는 폭, spin = 뒤집히는 빠르기, squash = 솟고 떨어질 때 늘어나는 정도, splat = 땅에 닿아 납작해졌다 돌아오는 시간
const FLAIL := {w = [13.5, 23.0], lag = 0.8, limb = 0.6, twist = 0.35, leg = 1.15, knee = 0.95, spin = 6.2, squash = 0.2, splat = 0.55}
## 카피바라는 맞힌 상대 위에 올라탄다. top = 올라앉는 높이
const RIDE := {time = 2.5, slow = 0.45, hop = 6.5, ahead = 1.2, nitro = 1.0, top = {goose = 0.7, capybara = 0.6, human = 1.7, kangaroo = 1.65, giraffe = 3.1, rhino = 1.8, elephant = 3.2, trex = 3.5}}
## 크기 순서 (작은 것부터). 클수록 덜 뽑히고, 큰 쪽이 때리면 더 멀리 날아가고, shrug 칸 이상 큰 상대는 날아가지 않고 움찔한다: 속도가 shrug_keep 배가 되고 shrug_slow 초 동안 못 올라간다
const SIZE_ORDER := ["goose", "capybara", "human", "kangaroo", "giraffe", "rhino", "elephant", "trex"]
const SIZE := {draw_w = [1.0, 0.9, 0.8, 0.7, 0.6, 0.5, 0.4, 0.3], fly_k = 0.05, fly_min = 0.75, fly_max = 1.25, shrug = 4, shrug_stun = 0.3, shrug_keep = 0.4, shrug_slow = 1.3}
const NITRO_HIT_GAIN := 0.3
const AI_NITRO_DELAY := 2.0
const AI_SKIP := 0.58
## 공격 동작의 길이 (초)
const SKILL_T := {human = 0.5, rhino = 0.7, giraffe = 0.75, kangaroo = 0.6, elephant = 0.8, capybara = 1.0, goose = 0.8, trex = 0.9}

## 모습별 값. speed 는 PACE 를 곱해서 쓴다. half = 몸 반폭, len = 몸 반길이(m), cam = 카메라가 물러나는 정도, ar = 걸음 빠르기, mk = 머리 위 표시 높이
## crush = 장애물을 밟고 지나감, step_log = 통나무는 그냥 넘어감, mud_proof = 진흙에서 안 느려짐, glide = 길게 뜀, stun_mul = 부딪혀 넘어지는 시간 배수
const FORMS := {
	human = {turn = 1.7, name = "사람", speed = 13.5, accel = 26.0, steer = 8.4, jump = 7.5, half = 0.3, len = 0.35, mass = 1.0, cam = 0.0, mk = 2.4, ar = 0.95, crush = false, step_log = false, mud_proof = false, glide = false, stun_mul = 1.0},
	rhino = {turn = 1.3, name = "코뿔소", speed = 14.05, accel = 16.0, steer = 7.0, jump = 0.0, half = 0.85, len = 1.9, mass = 12.0, cam = 0.45, mk = 2.7, ar = 0.55, crush = false, step_log = false, mud_proof = false, glide = false, stun_mul = 1.0},
	giraffe = {turn = 1.4, name = "기린", speed = 13.8, accel = 19.0, steer = 7.4, jump = 0.0, half = 0.5, len = 1.2, mass = 6.0, cam = 0.95, mk = 5.9, ar = 0.42, step_log = true, stun_mul = 1.5, crush = false, mud_proof = false, glide = false},
	kangaroo = {turn = 1.6, name = "캥거루", speed = 13.65, accel = 23.0, steer = 8.0, jump = 9.5, half = 0.4, len = 0.6, mass = 1.5, cam = 0.12, mk = 2.5, ar = 0.55, crush = false, step_log = false, mud_proof = false, glide = false, stun_mul = 1.0},
	elephant = {turn = 1.2, name = "코끼리", speed = 14.15, accel = 13.0, steer = 6.6, jump = 0.0, half = 1.2, len = 2.8, mass = 20.0, cam = 0.85, mk = 4.3, ar = 0.3, crush = true, step_log = false, mud_proof = false, glide = false, stun_mul = 1.0},
	capybara = {turn = 1.8, name = "카피바라", speed = 13.4, accel = 28.0, steer = 8.7, jump = 5.5, half = 0.33, len = 0.6, mass = 2.0, cam = 0.02, mk = 1.5, ar = 1.2, mud_proof = true, stun_mul = 0.5, crush = false, step_log = false, glide = false},
	goose = {turn = 1.9, name = "거위", speed = 13.3, accel = 30.0, steer = 9.0, jump = 8.0, half = 0.25, len = 0.45, mass = 0.6, cam = 0.0, mk = 1.7, ar = 1.3, glide = true, crush = false, step_log = false, mud_proof = false, stun_mul = 1.0},
	trex = {turn = 1.1, name = "티라노사우루스", speed = 14.25, accel = 12.0, steer = 6.2, jump = 0.0, half = 1.0, len = 3.6, mass = 25.0, cam = 1.25, mk = 6.0, ar = 0.3, crush = true, step_log = false, mud_proof = false, glide = false, stun_mul = 1.0},
}
const RACER_COLORS := [0xe5342b, 0x19c7e0, 0xe03fb0, 0xf4f1e8, 0xff8c1a, 0x7b4fe0, 0x2fb84a, 0x2f6bff]
const COLOR_NAMES := ["빨강", "하늘", "분홍", "하양", "주황", "보라", "초록", "파랑"]
const NICKS := ["달리는감자", "졸린수달", "매운어묵", "빠른두부", "춤추는무", "용감한콩", "배고픈곰", "웃는오리"] # 이름을 안 적은 사람
const AI_NAMES := ["번개발", "김치전", "졸린곰", "새벽배송", "콩나물", "양말한짝", "옆집형"] # 임시


static func form(key: String) -> Dictionary:
	return FORMS[key]


static func speed(key: String) -> float:
	return FORMS[key].speed * PACE


static func size_rank(key: String) -> int:
	return SIZE_ORDER.find(key)


static func size_diff(a: String, b: String) -> int:
	return size_rank(a) - size_rank(b)


## 모습의 세기 0..1 (빠르고, 장애물을 밟고 가는 모습일수록 크다). 눈금은 브라우저판 20종의 가장 약한 값(거위)과 가장 센 값(사무실 의자)이다
const POWER_RANGE := [13.3 * PACE, 16.5 * PACE]


static func power(key: String) -> float:
	return (speed(key) + (1.2 if FORMS[key].crush else 0.0) - POWER_RANGE[0]) / (POWER_RANGE[1] - POWER_RANGE[0])
