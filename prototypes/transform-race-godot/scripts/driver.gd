# PROTOTYPE - NOT FOR PRODUCTION
# 사람처럼 키를 누르는 자동 운전 (시험용). 어디로 갈지는 컴퓨터 선수의 눈(Ai.control)을 빌리고, 실제로는 좌우 키와 드리프트와 부스터 키를 누른다.
class_name Driver
extends RefCounted


func input(r: Racer, dt: float) -> Dictionary:
	var i := {up = true, down = false, left = false, right = false, drift = false, boost = false, skill = false, attack = false, look = false}
	if r.race.state == "count" or r.finished or r.stun > 0.0 or r.fall > 0.0 or not r.fly.is_empty() or r.ride:
		return i
	if r.ai.is_empty():
		r.ai = Ai.fresh(r)
	var want_u := r.u + Ai.control(r, dt) * 2.0 # 점프와 공격은 이 안에서 바로 한다
	i.boost = Course.ridge(r.s + 15.0) < 0.3
	# 큰 굽이는 안쪽 키를 누른 채 드리프트로 돈다: 너무 파고들면 손을 떼고, 벽에 가까우면 바깥 키
	var c := Course.corner_at(r.s, 5.0)
	if not c.is_empty() and c.R < Course.DRIFT_R and Course.lap_s(r.s) < c.b - 3.0 and (r.drifting or r.v > 0.6 * r.top):
		var in_u: float = r.u * c.sg
		var inn := in_u < 1.5 or not r.drifting
		var out := in_u > 4.0 and r.drifting
		i.drift = true
		i.right = inn if c.sg > 0.0 else out
		i.left = inn if c.sg < 0.0 else out
		return i
	var err := wrapf(Course.road_a(r.s + 9.0) + clampf((want_u - r.u) * 0.08, -0.35, 0.35) - r.head, -PI, PI)
	i.right = err > 0.03
	i.left = err < -0.03
	return i
