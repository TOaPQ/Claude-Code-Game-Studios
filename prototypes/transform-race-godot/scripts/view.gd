# PROTOTYPE - NOT FOR PRODUCTION
# 선수 한 명의 그림: 모습마다 뼈대 모델 하나, 몸의 기울기, 날아가고 넘어지는 자세, 깜빡임. 브라우저판 pose() 를 옮겼다.
class_name RacerView
extends Node3D

var r: Racer
var rig: Rig
var marker: MeshInstance3D # 내 머리 위 노란 표시

var far := false # 화면에서 아주 먼 선수는 뼈를 풀지 않는다

var _world: World
var _rigs := {}
var _last_pos := Vector3.ZERO
var _posed := false
var _feet: PackedInt32Array # 다리마다 지금까지 디딘 횟수


func _init(world: World) -> void:
	_world = world
	marker = MeshInstance3D.new()
	marker.mesh = Geo.mesh(Geo.xf(Geo.cone(0.28, 0.5, 4), Transform3D(Basis(Vector3(1, 0, 0), PI), Vector3.ZERO)))
	var mk := StandardMaterial3D.new()
	mk.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mk.albedo_color = Geo.srgb(World.COL.yellow)
	mk.disable_fog = true
	marker.material_override = mk
	marker.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(marker)
	visible = false


## 이 그림이 맡을 선수를 정한다 (모델은 다음 판에도 다시 쓴다). null 이면 쉰다
func bind(racer: Racer) -> void:
	r = racer
	visible = r != null
	if r == null:
		return
	for f in _rigs:
		_rigs[f].set_accent(r.color)
		_rigs[f].visible = false
	rig = null
	marker.visible = r.me
	_show_form()


func _show_form() -> void:
	if rig:
		rig.visible = false
	make_form(r.form)
	rig = _rigs[r.form]
	rig.visible = true
	_posed = false


## 그 모습의 모델을 미리 만들어 둔다 (변신하는 순간 화면이 멈칫하지 않게)
func make_form(form: String) -> void:
	if _rigs.has(form):
		return
	var n := Rig.create(form, _world, r.color if r else 0xffffff)
	n.visible = false
	add_child(n)
	_rigs[form] = n


func pose(dt: float, t: float) -> void:
	if rig == null or rig.form != r.form:
		_show_form()
	var F := r.F
	# 드리프트 중에는 몸이 진행 방향보다 안쪽으로 틀어진다. 발이 밀릴 때(under)도 조금 틀어진다. 컴퓨터 선수는 옆으로 움직이는 만큼 고개를 돌린다
	if r.use_head:
		r.face += wrapf(r.head + r.drift_mix * r.turn_dir * (Cfg.DRIFT_FEEL.yaw + r.drift_in * 0.2) + r.under * r.turn_now * 0.3 - r.face, -PI, PI) * (1.0 - exp(-14.0 * dt))
	elif absf(r.v) + absf(r.lat_v) > 1.5:
		var want := atan2(r.lat_v + r.u_vel * 0.3, maxf(absf(r.v), 3.0) * (-1.0 if r.v < -0.5 else 1.0)) + r.drift_mix * r.turn_dir * Cfg.DRIFT_FEEL.yaw
		r.face += wrapf(want - r.face, -PI, PI) * (1.0 - exp(-(4.0 if F.mass >= 20.0 else 10.0) * dt))
	var wp := r.world_pos()
	var yaw := r.face if r.use_head else r.face + atan(Course.dcx(r.s))
	transform = Transform3D(Basis(Vector3.UP, Course.theta(wp) - yaw), Course.warp(wp))
	# 걸음 박자용 속도: 지난 그림 뒤로 모델이 바라보는 쪽으로 실제로 나아간 거리에서 잰다 (순간이동은 버린다)
	var sp := absf(r.v)
	var moved := position - _last_pos
	if dt > 0.00001 and _posed and Vector2(moved.x, moved.z).length() < 3.0:
		sp = absf(moved.dot(basis.z)) / dt
	_last_pos = position
	_posed = true
	var run := clampf((absf(r.v) if r.use_head else Vector2(r.v, r.lat_v).length()) / 8.0, 0.0, 1.0)
	var flying := not r.fly.is_empty()
	var tumbling := r.stun > 0.0 or r.fall > 0.0
	var in_air := r.y > 0.05
	var slide := smoothstep(0.0, 1.0, r.drift_mix) if not flying and not tumbling else 0.0 # 다리를 뻗은 정도
	var skid := rig.skid(slide, r.turn_dir if r.turn_dir != 0.0 else 1.0)
	var rot := Vector3(0.0, 0.0, 0.0 if r.form == "elephant" else -r.steer_now * 0.12)
	var pos := Vector3.ZERO
	# 생물의 부스터와 미니 터보: 몸을 앞으로 숙이고 힘껏 달린다
	var lean := 0.0
	if r.living() and r.stun <= 0.0:
		lean = Cfg.LEAN.nitro if r.nitro_t > 0.0 else (Cfg.LEAN.turbo if r.turbo_t > 0.0 else 0.0)
	r.lean_f = lerpf(r.lean_f, lean, 1.0 - exp(-8.0 * dt))
	rot.x -= r.lean_f
	if r.bump > 0.0: # 벽에 박고 비틀거린다
		var b: float = r.bump / Cfg.CRASH.bump
		rot.z += r.bump_sd * 0.5 * sin(b * PI * 2.2) * b
	if r.drift_mix > 0.01 and r.stun <= 0.0:
		rot.z -= r.turn_dir * (Cfg.DRIFT_FEEL.roll * r.drift_mix + skid.y)
		rot.x += skid.x - 0.08 * r.drift_mix
	var tilt := Vector2.ZERO
	if not flying and not tumbling and not in_air and absf(rot.x) + absf(rot.z) > 0.004: # 땅에 있을 때는 몸통 뼈가 기울고 모델은 세워 둔다
		tilt = Vector2(rot.x, rot.z)
		rot = Vector3.ZERO
	var side := r.spin if r.spin != 0.0 else 1.0
	var e := 0.0
	if flying: # 힘이 빠져 뒤로 젖혀진 채 천천히 뒤집힌다
		e = r.fly.T - r.fly.t
		rot.x += -1.25 * minf(1.0, e * 5.0) + Cfg.FLY.spin * e * 0.35 * side
		rot.z += Cfg.FLY.spin * e * side + 0.25 * sin(e * 5.0)
	elif r.launched and r.y > 0.2:
		rot.x += t * 13.0 * side
		rot.z += t * 7.0
	elif tumbling:
		var heavy: bool = F.mass >= 20.0
		rot.x += (r.fall if r.fall > 0.0 else r.stun) * (0.5 if heavy else 9.0) * side
		pos.y += 0.3 if heavy else 0.5
	if not far:
		rig.animate(sp, dt, run, t, tilt, r.drift_mix > 0.2 and not flying)
		r.gait_c = rig.steps()
		var winding := r.wind > 0.0 and r.wind_form == r.form
		var q: float = 1.0 - r.sk_t / Cfg.SKILL_T[r.form] if r.sk_t > 0.0 and r.sk_form == r.form else -1.0
		rig.skill(minf(1.0, r.y / 0.5) if in_air and r.stun <= 0.0 else 0.0, 1.0 - r.wind / r.wind_t0 if winding else 0.0, clampf(q, -1.0, 1.0), r.aim)
		if flying:
			rig.limp(e)
		rig.apply()
		if dt > 0.0:
			_footfall()
	rot.y = rig.off_yaw
	rig.transform = Transform3D(Basis.from_euler(rot, EULER_ORDER_XYZ), pos + rig.off_pos)
	var k := 1.0 + 0.55 * sin(r.pop / Cfg.POP_T * PI) if r.pop > 0.0 else 1.0
	if r.wind > 0.0:
		k *= 1.0 + 0.22 * sin((1.0 - r.wind / r.wind_t0) * PI)
	scale = Vector3.ONE * k
	# 무적인 동안 깜빡인다
	visible = not (r.immune > 0.0 and r.ride == null and r.ridden_t <= 0.0 and r.fall <= 0.0 and int(r.immune * 14.0) % 2 == 0 and r.stun <= 0.0)
	if marker.visible:
		marker.position.y = F.mk + 0.25 + sin(t * 5.0) * 0.06


## 발이 닿는 순간: 큰 동물은 발밑에서 흙이 튀고, 내가 큰 동물이면 카메라가 쿵쿵 내려앉는다
func _footfall() -> void:
	var big: float = clampf((r.F.mk - 2.2) / 3.5, 0.0, 1.0) + (0.35 if r.F.mass >= 12.0 else 0.0)
	if big <= 0.05 or not rig.stepping() or r.y > 0.05 or r.stun > 0.0 or r.ride:
		_feet.clear()
		return
	var now := rig.landed()
	if _feet.size() == now.size():
		for i in now.size():
			if now[i] == _feet[i]:
				continue
			if r.race.near(r, 60.0):
				var p := r.world_pos() + rig.foot_rest(i).rotated(Vector3.UP, -r.face) + Vector3(0, 0.12, 0)
				if not r.me:
					r.fx.burst(p, 2, r.fx.dust_color, 2.4, 0.22 + 0.2 * big, 0.4, 0.3, null, "puff")
				r.fx.burst(p, 4 if r.me else 2, r.fx.dust_color, 3.0 + 2.0 * big, 0.1 + 0.05 * big, 0.35, 0.8)
			if r.me:
				r.race.thump = maxf(r.race.thump, 0.45 + 0.4 * big)
	_feet = now
