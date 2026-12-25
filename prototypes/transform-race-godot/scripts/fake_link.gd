# PROTOTYPE - NOT FOR PRODUCTION
# 시험용 가짜 연결: 한 프로그램 안에서 여러 참가자를 돌린다. 시간도 가짜라서 실제보다 빨리 돌고 매번 같은 결과가 나온다.
class_name FakeLink
extends Link

var hub: Hub


class Hub:
	var now := 0.0
	var links := {}
	var rng := RandomNumberGenerator.new()
	var sent := 0
	var bytes := 0


static func make(h: Hub, id: int) -> FakeLink:
	var l := FakeLink.new()
	l.hub = h
	l.my_id = id
	l.is_host = id == 1
	h.links[id] = l
	return l


func connect_all() -> void:
	if not is_host:
		hub.links[1].joined.emit(my_id)
		joined.emit(1)


func poll() -> Array:
	var out := []
	var keep := []
	for h in _held:
		if h[0] <= hub.now:
			out.append(h)
		else:
			keep.append(h)
	_held = keep
	out.sort_custom(func(a, b): return a[0] < b[0])
	return out.map(func(h): return [h[2], h[3]])


func send(to: int, b: PackedByteArray, reliable: bool) -> void:
	for id in (hub.links.keys() if to == 0 else [to]):
		if id == my_id or not hub.links.has(id):
			continue
		var far: FakeLink = hub.links[id]
		var c: FakeLink = self if not is_host else far # 지연은 참가한 쪽에 적혀 있다
		hub.sent += 1
		hub.bytes += b.size()
		if not reliable and hub.rng.randf() < c.loss:
			continue
		var due := hub.now + c.lag * 0.5 + hub.rng.randf() * c.jitter
		if reliable:
			if hub.rng.randf() < c.loss:
				due += c.lag + 0.05
			due = maxf(due, far._last_due.get(my_id, 0.0))
			far._last_due[my_id] = due
		far._held.append([due, true, my_id, b, reliable])


func flush() -> void:
	pass


func close() -> void:
	hub.links.erase(my_id)
