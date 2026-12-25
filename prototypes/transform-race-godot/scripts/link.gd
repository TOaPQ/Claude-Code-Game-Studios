# PROTOTYPE - NOT FOR PRODUCTION
# 컴퓨터끼리의 연결 (ENet, UDP). 서버 없이 한 사람이 방을 열고 나머지가 그 주소로 들어온다. 매 프레임 poll() 을 부른다.
# lag, jitter, loss 를 주면 일부러 느리고 끊기는 연결을 흉내 낸다 (시험용).
class_name Link
extends RefCounted

const PORT := 24879
const CH_STATE := 1
const CH_MSG := 2

signal joined(id: int)
signal left(id: int)
signal failed

var my_id := 1
var is_host := false
var err := OK
var lag := 0.0 # 왕복 지연에 더할 시간 (초)
var jitter := 0.0
var loss := 0.0 # 상태 묶음이 사라질 확률 0..1

var _peer: ENetMultiplayerPeer
var _held: Array = [] # 일부러 붙잡아 둔 것 [때, 받는 쪽인가, 상대, 내용, 믿을 수 있는가]
var _last_due := {}
var _connecting := false
var _events: Array = [] # [들어왔는가, 상대]. ENet 이 도는 중에 연결을 닫으면 게임이 죽으므로, 다 돈 뒤에 알린다


static func host(port: int = PORT) -> Link:
	var l := Link.new()
	l.is_host = true
	l._peer = ENetMultiplayerPeer.new()
	l.err = l._peer.create_server(port, Cfg.MAX_PLAYERS - 1, 3)
	l._hook()
	return l


static func join(addr: String, port: int = PORT) -> Link:
	var l := Link.new()
	l._peer = ENetMultiplayerPeer.new()
	l.err = l._peer.create_client(addr, port, 3) if addr != "" else ERR_INVALID_PARAMETER
	l._connecting = l.err == OK
	l._hook()
	return l


func _hook() -> void:
	if err != OK:
		return
	_peer.peer_connected.connect(func(id: int) -> void:
		_connecting = false
		my_id = _peer.get_unique_id()
		# 지연이 흔들려도 ENet 이 상태 묶음을 스스로 버리지 않게 한다
		var p := _peer.get_peer(id)
		if p:
			p.throttle_configure(5000, 2, 0)
			p.set_timeout(0, 4000, 8000)
		_events.append([true, id]))
	_peer.peer_disconnected.connect(func(id: int) -> void: _events.append([false, id]))


static func _now() -> float:
	return Time.get_ticks_usec() / 1e6


## 도착한 것들 [[보낸 사람, 내용]]
func poll() -> Array:
	var out := []
	if _peer == null or err != OK:
		return out
	_peer.poll()
	while _peer != null and not _events.is_empty():
		var e: Array = _events.pop_front()
		if e[0]:
			joined.emit(e[1])
		else:
			left.emit(e[1])
	if _peer == null:
		return out
	if _connecting and _peer.get_connection_status() == MultiplayerPeer.CONNECTION_DISCONNECTED:
		_connecting = false
		failed.emit()
		return out
	while _peer != null and _peer.get_available_packet_count() > 0:
		var from := _peer.get_packet_peer()
		var ok := _peer.get_packet_channel() != CH_STATE
		var b := _peer.get_packet()
		if lag > 0.0 or loss > 0.0:
			_hold(true, from, b, ok)
		else:
			out.append([from, b])
	var now := _now()
	var keep := []
	for h in _held:
		if h[0] > now:
			keep.append(h)
		elif h[1]:
			out.append([h[2], h[3]])
		else:
			_put(h[2], h[3], h[4])
	_held = keep
	return out


func _hold(incoming: bool, id: int, b: PackedByteArray, reliable: bool) -> void:
	if not reliable and randf() < loss * 0.5: # 가는 길과 오는 길에 절반씩
		return
	var due := _now() + lag * 0.5 + randf() * jitter
	if reliable:
		if randf() < loss * 0.5:
			due += lag + 0.05 # 사라진 알림은 다시 보내느라 한 번 더 늦는다
		due = maxf(due, _last_due.get([incoming, id], 0.0)) # 알림은 순서를 지킨다
		_last_due[[incoming, id]] = due
	_held.append([due, incoming, id, b, reliable])


func send(to: int, b: PackedByteArray, reliable: bool) -> void:
	if _peer == null or err != OK or _peer.get_connection_status() != MultiplayerPeer.CONNECTION_CONNECTED:
		return
	if lag > 0.0 or loss > 0.0:
		_hold(false, to, b, reliable)
	else:
		_put(to, b, reliable)


func _put(to: int, b: PackedByteArray, reliable: bool) -> void:
	if _peer.get_connection_status() != MultiplayerPeer.CONNECTION_CONNECTED:
		return
	_peer.set_target_peer(to)
	_peer.transfer_mode = MultiplayerPeer.TRANSFER_MODE_RELIABLE if reliable else MultiplayerPeer.TRANSFER_MODE_UNRELIABLE
	_peer.transfer_channel = CH_MSG if reliable else CH_STATE
	_peer.put_packet(b)


## 이번 프레임에 쌓인 것을 다음 프레임까지 기다리지 않고 바로 내보낸다
func flush() -> void:
	if _peer and err == OK and _peer.host:
		_peer.host.flush()


func kick(id: int) -> void:
	if _peer:
		_peer.disconnect_peer(id)


func close() -> void:
	if _peer:
		var p := _peer
		_peer = null
		p.close()


## 이 PC 의 집 안 주소들
static func local_addresses() -> Array[String]:
	var out: Array[String] = []
	for a in IP.get_local_addresses():
		if a.count(".") == 3 and not a.begins_with("127.") and not a.begins_with("169.254."):
			out.append(a)
	out.sort_custom(func(a: String, b: String) -> bool: return a.begins_with("192.168.") and not b.begins_with("192.168."))
	return out


## 공유기에 포트를 열어 달라고 부탁한다 (UPnP). 몇 초 걸리므로 스레드에서 부른다. {ok, ip, u}
static func upnp_open(port: int = PORT) -> Dictionary:
	var u := UPNP.new()
	if u.discover(2000, 2, "InternetGatewayDevice") != UPNP.UPNP_RESULT_SUCCESS:
		return {ok = false, u = u}
	var gw := u.get_gateway()
	if gw == null or not gw.is_valid_gateway() or u.add_port_mapping(port, port, "TransformRace", "UDP", 0) != UPNP.UPNP_RESULT_SUCCESS:
		return {ok = false, u = u}
	return {ok = true, ip = u.query_external_address(), u = u}
