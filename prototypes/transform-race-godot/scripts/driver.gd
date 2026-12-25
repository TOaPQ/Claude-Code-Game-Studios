# PROTOTYPE - NOT FOR PRODUCTION
# 사람처럼 키를 누르는 자동 운전 (시험용). 어디로 갈지는 컴퓨터 선수의 눈(Ai.control)을 빌리고, 실제로는 좌우 키와 드리프트와 부스터 키를 누른다.
class_name Driver
extends RefCounted

var _drift_ok := true


func input(r: Racer, dt: float) -> Dictionary:
	var i := {up = true, down = false, left = false, right = false, drift = false, boost = false, skill = false, attack = false, look = false}
	if r.race.state == "count" or r.finished or r.stun > 0.0 or r.fall > 0.0 or not r.fly.is_empty() or r.ride:
		return i
	if r.ai.is_empty():
		r.ai = Ai.fresh(r)
	var want_u := r.u + Ai.control(r, dt) * 2.0 # 점프와 공격은 이 안에서 바로 한다
	var err := wrapf(atan(Course.dcx(r.s + 6.0)) + clampf((want_u - r.u) * 0.12, -0.5, 0.5) - r.head, -PI, PI)
	var k := Course.kappa(r.s + 3.0)
	var sg := signf(k) if absf(k) >= 0.004 else 0.0
	var room := (want_u - r.u) * sg # 굽은 쪽으로 더 가도 되는가
	i.boost = Course.ridge(r.s + 15.0) < 0.3
	if sg != 0.0 and (r.drifting or (room > -0.5 and r.v > 0.8 * r.top)) and Course.ridge(r.s) < 0.3:
		i.drift = true
		var inn := room > (0.0 if r.drifting else -1.0)
		i.right = inn == (sg > 0.0)
		i.left = not i.right
	else:
		i.right = err > 0.03
		i.left = err < -0.03
	return i
