# PROTOTYPE - NOT FOR PRODUCTION
# 방 찾기: 방 코드(주소를 일곱 글자로 줄인 것)와, 같은 와이파이에서 열린 방 묻고 답하기.
class_name Room
extends RefCounted

const LETTERS := "23456789ABCDEFGHJKLMNPQRSTUVWXYZ" # 헷갈리는 0 1 I O 는 뺐다
const ASK_PORT := 24880
const ASK := "transform-race?"

var info := {} # 방장: 물어 오면 돌려줄 방 소개
var found := {} # 참가하는 사람: 주소 -> {name, players, total, racing, code, seen}

var _udp := PacketPeerUDP.new()
var _hosting := false
var _t := 0.0


## 주소 -> 방 코드. 32비트 주소에 확인 숫자 3비트를 붙였다
static func encode(ip: String) -> String:
	var p := ip.split(".")
	if p.size() != 4:
		return ""
	var n := 0
	for q in p:
		n = n * 256 + int(q)
	n = n * 8 + _check(n)
	var out := ""
	for i in 7:
		out = LETTERS[n % 32] + out
		n /= 32
	return out


static func _check(n: int) -> int:
	return (n ^ (n >> 5) ^ (n >> 11) ^ (n >> 17) ^ (n >> 23)) & 7


## 방 코드나 주소 -> 주소. 잘못 적었으면 ""
static func decode(text: String) -> String:
	var s := text.strip_edges().to_upper().replace(" ", "").replace("-", "")
	if s.is_valid_ip_address() and s.count(".") == 3:
		return s
	if s.length() != 7:
		return ""
	var n := 0
	for ch in s:
		var k := LETTERS.find(ch)
		if k < 0:
			return ""
		n = n * 32 + k
	if _check(n / 8) != n % 8:
		return ""
	n /= 8
	return "%d.%d.%d.%d" % [(n >> 24) & 255, (n >> 16) & 255, (n >> 8) & 255, n & 255]


## 방장: 같은 와이파이의 물음에 답한다
func open() -> void:
	_hosting = true
	_udp.bind(ASK_PORT)


## 참가하려는 사람: 열린 방을 찾는다
func search() -> void:
	_hosting = false
	_udp.bind(0)
	_udp.set_broadcast_enabled(true)
	_t = 0.0


func close() -> void:
	_udp.close()
	found.clear()


## 매 프레임. 찾은 방이 달라졌으면 true
func poll(dt: float) -> bool:
	var changed := false
	while _udp.is_bound() and _udp.get_available_packet_count() > 0:
		var b := _udp.get_packet()
		var ip := _udp.get_packet_ip()
		if _hosting:
			if b.get_string_from_utf8() == ASK:
				_udp.set_dest_address(ip, _udp.get_packet_port())
				_udp.put_packet(JSON.stringify(info).to_utf8_buffer())
			continue
		var q = JSON.parse_string(b.get_string_from_utf8())
		if q is Dictionary and q.get("version", "") == Session.VERSION and q.has("code"):
			var same := ""
			for k in found: # 같은 방이 두 주소로 보일 수 있다 (이 PC 에서 연 방)
				if found[k].code == q.code:
					same = k
			if same != "" and same != ip:
				ip = same
			q.seen = Time.get_ticks_msec()
			changed = changed or not found.has(ip) or found[ip].players != q.players or found[ip].racing != q.racing or found[ip].total != q.total
			found[ip] = q
	if _hosting:
		return false
	_t -= dt
	if _t <= 0.0:
		_t = 1.0
		for to in ["255.255.255.255", "127.0.0.1"]:
			_udp.set_dest_address(to, ASK_PORT)
			_udp.put_packet(ASK.to_utf8_buffer())
		for k in found.keys():
			if Time.get_ticks_msec() - int(found[k].seen) > 3500:
				found.erase(k)
				changed = true
	return changed
