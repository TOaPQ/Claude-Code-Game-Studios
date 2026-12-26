# PROTOTYPE - NOT FOR PRODUCTION
"""브라우저판의 음악과 단추 소리를 Godot 에 맞게 옮긴다 (2026-12-27 에 새로 뽑은 것).

    V0=/mnt/project-files/transform-race/v0
    python3 tools/make_music.py assets/sound $V0/sound-elevenlabs/music-1227 $V0/sound-game-1227b

차례대로 나올 폴더, 일레븐랩스 원본(MP3 128k) 폴더, 브라우저판이 쓰는 클립 폴더다.
어디를 잘라 쓸지는 브라우저판의 v0/src/musicloop.py 가 정했다 (마디 경계). 두 번 압축된 그 클립 대신, 같은 자리를 원본에서 찾아
같은 크기로 맞춰 쓴다. 음악 고리는 끝 0.12 초를 처음과 겹쳐 섞어서 그냥 반복하면 이어지게 만든다.
필요한 것: numpy, ffmpeg
"""
import pathlib
import subprocess
import sys
import wave

import numpy as np

RATE = 44100
CROSSFADE = 0.12  # musicloop.py 의 XF
LIMIT = 10 ** (-1 / 20)
LOOPS = ("bgm_menu", "bgm_race")
TUNES = ("bgm_win", "bgm_lose")
CLICKS = ("ui_click", "ui_hover", "ui_confirm", "ui_back")


def load(path, channels):
    cmd = ["ffmpeg", "-v", "error", "-i", str(path), "-ac", str(channels), "-ar", str(RATE), "-f", "f32le", "-"]
    x = np.frombuffer(subprocess.run(cmd, capture_output=True, check=True).stdout, np.float32)
    return x.reshape(-1, channels).astype(np.float64)


def find(raw, clip):
    """clip 이 raw 의 몇 번째 표본에서 시작하는지와 닮은 정도 (1 이면 같다)"""
    a, b = raw.mean(1), clip.mean(1)
    n = 1 << int(np.ceil(np.log2(len(a) + len(b))))
    c = np.fft.irfft(np.fft.rfft(a, n) * np.conj(np.fft.rfft(b, n)), n)
    at = int(np.argmax(c))
    at -= n if at > n // 2 else 0
    m = min(len(b), len(a) - max(at, 0))
    p, q = a[max(at, 0) : max(at, 0) + m], b[max(-at, 0) : max(-at, 0) + m]
    m = min(len(p), len(q))
    return at, float(np.corrcoef(p[:m], q[:m])[0, 1])


def soft(x):
    """-1 dB 위를 부드럽게 누른다 (musicloop.py 와 같은 식)"""
    return np.tanh(x / LIMIT) * LIMIT


def cut(name, raws, clips, channels):
    n = round(float((clips / (name + ".dur")).read_text()) * RATE)
    clip = load(clips / (name + ".mp3"), channels)[:n]
    best = max(((f, *find(load(f, channels), clip)) for f in sorted(raws.glob(name + "*.mp3"))), key=lambda q: q[2])
    f, at, like = best
    raw = load(f, channels)
    seg = np.zeros((n, channels))
    src = raw[max(at, 0) : at + n]
    seg[max(-at, 0) : max(-at, 0) + len(src)] = src
    want = np.sqrt((clip**2).mean())
    press = soft if channels == 2 else lambda x: x  # 단추 소리는 누르지 않은 클립이다
    for _ in range(12):  # 누른 뒤의 크기가 브라우저판과 같아지게
        seg = seg * want / np.sqrt((press(seg) ** 2).mean())
    print(f"{name}: {f.name} {at / RATE:.3f}초부터 {n / RATE:.3f}초, 브라우저판 클립과 닮은 정도 {like:.4f}")
    return press(seg)


def seamless(x):
    """끝부분을 처음에 겹친다 (서로 다른 파형이라 세기의 합이 일정하게)"""
    n = round(CROSSFADE * RATE)
    k = np.sin(np.linspace(0.0, np.pi / 2, n))[:, None]
    out = x[: len(x) - n].copy()
    out[:n] = x[:n] * k + x[-n:] * np.sqrt(1.0 - k * k)
    return out


def main(dst, raws, clips):
    for name in LOOPS + TUNES:
        x = cut(name, raws, clips, 2)
        x = seamless(x) if name in LOOPS else x
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-c:a", "libvorbis", "-q:a", "5", str(dst / (name + ".ogg"))],
            input=x.astype(np.float32).tobytes(), check=True)
    for name in CLICKS:
        x = cut(name, raws, clips, 1)[:, 0]
        with wave.open(str(dst / (name + ".wav")), "wb") as w:
            w.setparams((1, 2, RATE, 0, "NONE", ""))
            w.writeframes(np.clip(np.round(x * 32767), -32768, 32767).astype(np.int16).tobytes())


if __name__ == "__main__":
    main(*map(pathlib.Path, sys.argv[1:]))
