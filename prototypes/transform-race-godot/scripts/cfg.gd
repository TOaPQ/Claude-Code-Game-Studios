# PROTOTYPE - NOT FOR PRODUCTION
# 조절 값. 브라우저판 main.js 의 CFG 를 숫자 그대로 옮겼다 (게임 수치는 전부 여기).
class_name Cfg
extends RefCounted

## 전체 빠르기: 모든 모습의 속도와 가속 효과에 곱한다 (브라우저판 CFG.pace)
const PACE := 1.3
const GRAVITY := 22.0
const FALL_TIME := 1.0
const IMMUNE := 2.0
const STUN_SPEED := 0.6
const CAM := {back = 5.4, back_big = 9.5, up = 2.7, up_big = 3.9, look = 7.0, fov = 62.0, fov_fast = 24.0}
const THROTTLE := {accel = 1.0 / 3.0, brake = 1.3, reverse = 0.7, coast = 0.1, reverse_speed = 0.45}
## 부스터: boost 는 PACE 를 곱해서 쓴다
const NITRO := {fill = 12.0, fill_slow = 20.0, boost = 8.0, time = 2.0, fov = 11.0, shake = 0.12, lines = 1.5}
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
}

## 모습별 값. speed 는 PACE 를 곱해서 쓴다. half = 몸 반폭, len = 몸 반길이(m), cam = 카메라가 물러나는 정도, ar = 걸음 빠르기
## 지금 달릴 수 있는 것은 사람뿐이고 나머지는 다음 단계에서 쓴다 (숫자는 미리 옮겨 둠).
const FORMS := {
	human = {turn = 1.7, name = "사람", speed = 13.5, accel = 22.0, steer = 8.4, jump = 7.5, half = 0.3, len = 0.35, mass = 1.0, cam = 0.0, mk = 2.4, ar = 0.95},
	rhino = {turn = 1.15, name = "코뿔소", speed = 14.05, accel = 12.0, steer = 6.3, jump = 0.0, half = 0.85, len = 1.9, mass = 12.0, cam = 0.45, mk = 2.7, ar = 0.55},
	giraffe = {turn = 1.3, name = "기린", speed = 13.8, accel = 15.0, steer = 7.0, jump = 0.0, half = 0.5, len = 1.2, mass = 6.0, cam = 0.95, mk = 5.9, ar = 0.42},
	kangaroo = {turn = 1.6, name = "캥거루", speed = 13.65, accel = 19.0, steer = 8.0, jump = 9.5, half = 0.4, len = 0.6, mass = 1.5, cam = 0.12, mk = 2.5, ar = 0.55},
	elephant = {turn = 0.95, name = "코끼리", speed = 14.15, accel = 9.0, steer = 5.5, jump = 0.0, half = 1.2, len = 2.8, mass = 20.0, cam = 0.85, mk = 4.3, ar = 0.3},
	capybara = {turn = 1.8, name = "카피바라", speed = 13.4, accel = 24.0, steer = 8.7, jump = 5.5, half = 0.33, len = 0.6, mass = 2.0, cam = 0.02, mk = 1.5, ar = 1.2},
	goose = {turn = 1.9, name = "거위", speed = 13.3, accel = 26.0, steer = 9.0, jump = 8.0, half = 0.25, len = 0.45, mass = 0.6, cam = 0.0, mk = 1.7, ar = 1.3},
	trex = {turn = 0.85, name = "티라노사우루스", speed = 14.25, accel = 8.0, steer = 5.0, jump = 0.0, half = 1.0, len = 3.6, mass = 25.0, cam = 1.25, mk = 6.0, ar = 0.3},
}
const RACER_COLORS := [0xe5342b, 0x19c7e0, 0xe03fb0, 0xf4f1e8]


static func form(key: String) -> Dictionary:
	return FORMS[key]


static func speed(key: String) -> float:
	return FORMS[key].speed * PACE
