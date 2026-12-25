# PROTOTYPE - NOT FOR PRODUCTION
# 간단한 합성음. 브라우저판 beep() 과 같은 식 (주파수와 크기가 지수로 줄어든다)으로 짧은 소리를 만들어 튼다.
class_name Sfx
extends Node

const RATE := 22050
var muted := false
var _cache := {}
var _players: Array[AudioStreamPlayer] = []
var _next := 0


func _ready() -> void:
	for i in 10:
		var p := AudioStreamPlayer.new()
		add_child(p)
		_players.append(p)


## type: "sine" "square" "sawtooth" "triangle", noise = true 면 걸러 낸 잡음
func beep(type: String, f0: float, f1: float, dur: float, vol: float = 0.15, noise: bool = false) -> void:
	if muted:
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
func jump() -> void: beep("square", 300, 620, 0.12, 0.07)
func fall() -> void: beep("sine", 700, 120, 0.7, 0.12)
func fire() -> void:
	beep("", 900, 80, 0.35, 0.4, true)
	beep("sine", 140, 40, 0.3, 0.3)
func land() -> void: beep("sine", 500, 900, 0.15, 0.1)
func throw() -> void: beep("triangle", 700, 300, 0.12, 0.1)
func hit() -> void:
	beep("sawtooth", 220, 60, 0.25, 0.14)
	beep("", 1800, 300, 0.2, 0.2, true)
func crush() -> void: beep("", 2500, 200, 0.25, 0.25, true)
func morph() -> void:
	beep("sine", 300, 1200, 0.3, 0.14)
	beep("triangle", 600, 1800, 0.35, 0.08)
func boom() -> void:
	beep("", 1400, 50, 0.7, 0.5, true)
	beep("sine", 90, 30, 0.6, 0.35)
func moo() -> void:
	beep("sawtooth", 165, 118, 0.75, 0.09)
	beep("sine", 330, 236, 0.75, 0.05)
