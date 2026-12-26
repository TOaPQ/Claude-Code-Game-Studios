# PROTOTYPE - NOT FOR PRODUCTION
"""일레븐랩스 원본에서 소리 8개를 다듬는다: 이어지는 소리 두 개와, 전자음으로 남아 있던 짧은 소리 여섯 개.

    python3 tools/make_clips.py <원본 mp3 폴더> <나올 폴더>

이어지는 소리 (드리프트, 부스터 바람): 일레븐랩스가 준 4 초짜리는 중간에 소리가 꺼지는 것이 많다 (드리프트 8 개가 모두 그렇다).
부스터는 2 초뿐이라 꺼지는 부분에 걸리면 아예 안 들린다. 그래서
- 원본에서 세기가 고른 구간만 잘라 쓰고 (TAKES 의 시작, 길이. 원본이 반복용이라 끝을 넘으면 처음으로 이어진다),
- 남은 출렁임을 느린 자동 음량으로 편 다음 (0.2 초 창. 자갈 튀는 결은 남는다),
- 평균 -17 dB 에 맞추고 -6 dB 위는 부드럽게 누른다 (다른 효과음을 다듬은 규칙과 같다).
나온 WAV 는 앞뒤 0.15 초를 겹쳐 반복하는 것을 전제로 한다 (make_sounds.py 가 겹쳐 둔다).

짧은 소리: 앞의 빈 곳을 자르고 최고점을 -1 dB 에 맞춘다 (다른 효과음과 같은 규칙). 4 개씩 뽑아 크기와 높이를 재서 골랐다.
출발 신호는 260 Hz 와 780 Hz 라 셋, 둘, 하나를 1.5배 빠르게 틀면(390 Hz) 출발음이 꼭 한 옥타브 위가 된다.
필요한 것: numpy, ffmpeg
"""
import pathlib
import subprocess
import sys
import wave

import numpy as np

RATE = 44100
LOOPS = {  # 이름: (원본, 시작 초, 길이 초)
    "drift_loop": ("drift_b2.mp3", 1.80, 2.35),
    "boost_wind_loop": ("wind_b3.mp3", 0.0, 4.0),
}
SHOTS = {  # 이름: (원본, 가장 긴 길이 초)
    "count_tick": ("count_1.mp3", 0.45),
    "count_go": ("go_1.mp3", 0.45),
    "ui_click": ("ui_1.mp3", 0.25),
    "wall_scrape": ("scrape_1.mp3", 0.4),
    "sling_whoosh": ("sling_1.mp3", 0.35),
    "fall_slip": ("fall_2.mp3", 0.5),
}
WINDOW = 0.2
PEAK_DB = -1.0
RMS_DB, LIMIT_DB = -17.0, -6.0


def load(path):
    cmd = ["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-af", "highpass=f=45:p=2", "-f", "f32le", "-"]
    return np.frombuffer(subprocess.run(cmd, capture_output=True, check=True).stdout, np.float32).astype(np.float64)


def envelope(x):
    n = int(WINDOW * RATE)
    pad = np.pad(x * x, n, mode="reflect")
    return np.sqrt(np.convolve(pad, np.hanning(n) / np.hanning(n).sum(), "same")[n:-n])


def level_range(x):
    """0.1 초 세기의 가장 큰 차이 (dB)"""
    n = RATE // 10
    e = 10 * np.log10((x[: len(x) // n * n].reshape(-1, n) ** 2).mean(1) + 1e-12)
    return e.max() - e.min()


def write_wav(path, x):
    with wave.open(str(path), "wb") as w:
        w.setparams((1, 2, RATE, 0, "NONE", ""))
        w.writeframes(np.round(x * 32767).astype(np.int16).tobytes())


def loop(raw, start, length):
    cut = np.roll(raw, -round(start * RATE))[: round(length * RATE)]
    x = cut / envelope(cut)
    x *= 10 ** (RMS_DB / 20) / np.sqrt((x * x).mean())
    top = 10 ** (LIMIT_DB / 20)
    return top * np.tanh(x / top), cut


def shot(raw, longest):
    loud = np.abs(raw) > np.abs(raw).max() * 0.03
    x = raw[max(0, int(np.argmax(loud)) - round(0.004 * RATE)):][: round(longest * RATE)].copy()
    fade_in, fade_out = round(0.002 * RATE), round(0.06 * RATE)
    x[:fade_in] *= np.linspace(0, 1, fade_in)
    x[-fade_out:] *= np.linspace(1, 0, fade_out)
    return x * 10 ** (PEAK_DB / 20) / np.abs(x).max()


def main(src, dst):
    dst.mkdir(parents=True, exist_ok=True)
    for name, (take, start, length) in LOOPS.items():
        raw = load(src / take)
        x, cut = loop(raw, start, length)
        write_wav(dst / (name + ".wav"), x)
        print(f"{name}: {len(x) / RATE:.2f} s, 세기 차이 원본 {level_range(raw):.0f} dB, 자른 구간 {level_range(cut):.0f} dB, 결과 {level_range(x):.1f} dB, "
              f"평균 {20 * np.log10(np.sqrt((x * x).mean())):.1f} dB, 최고 {20 * np.log10(np.abs(x).max()):.1f} dB")
    for name, (take, longest) in SHOTS.items():
        raw = load(src / take)
        x = shot(raw, longest)
        write_wav(dst / (name + ".wav"), x)
        print(f"{name}: {len(x) / RATE:.2f} s, 원본 최고 {20 * np.log10(np.abs(raw).max()):.1f} dB, 가장 큰 0.05초 평균 {20 * np.log10(np.sqrt(np.convolve(x * x, np.ones(2205) / 2205, 'same').max())):.1f} dB")


if __name__ == "__main__":
    main(*map(pathlib.Path, sys.argv[1:3]))
