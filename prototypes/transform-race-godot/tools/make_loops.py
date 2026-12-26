# PROTOTYPE - NOT FOR PRODUCTION
"""이어지는 소리 두 개(드리프트, 부스터 바람)를 일레븐랩스 원본에서 고르게 다듬는다.

    python3 tools/make_loops.py <원본 mp3 폴더> <나올 폴더>

일레븐랩스가 준 4 초짜리는 중간에 소리가 꺼지는 것이 많다 (드리프트 8 개가 모두 그렇다).
부스터는 2 초뿐이라 꺼지는 부분에 걸리면 아예 안 들린다. 그래서
- 원본에서 세기가 고른 구간만 잘라 쓰고 (TAKES 의 시작, 길이. 원본이 반복용이라 끝을 넘으면 처음으로 이어진다),
- 남은 출렁임을 느린 자동 음량으로 편 다음 (0.2 초 창. 자갈 튀는 결은 남는다),
- 평균 -17 dB 에 맞추고 -6 dB 위는 부드럽게 누른다 (다른 효과음을 다듬은 규칙과 같다).
나온 WAV 는 앞뒤 0.15 초를 겹쳐 반복하는 것을 전제로 한다 (make_sounds.py 가 겹쳐 둔다). 필요한 것: numpy, ffmpeg
"""
import pathlib
import subprocess
import sys
import wave

import numpy as np

RATE = 44100
TAKES = {  # 이름: (원본, 시작 초, 길이 초)
    "drift_loop": ("drift_b2.mp3", 1.80, 2.35),
    "boost_wind_loop": ("wind_b3.mp3", 0.0, 4.0),
}
WINDOW = 0.2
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


def main(src, dst):
    dst.mkdir(parents=True, exist_ok=True)
    for name, (take, start, length) in TAKES.items():
        raw = load(src / take)
        x = np.roll(raw, -round(start * RATE))[: round(length * RATE)]
        y = x / envelope(x)
        y *= 10 ** (RMS_DB / 20) / np.sqrt((y * y).mean())
        top = 10 ** (LIMIT_DB / 20)
        y = top * np.tanh(y / top)
        with wave.open(str(dst / (name + ".wav")), "wb") as w:
            w.setparams((1, 2, RATE, 0, "NONE", ""))
            w.writeframes(np.round(y * 32767).astype(np.int16).tobytes())
        print(f"{name}: {len(y) / RATE:.2f} s, 세기 차이 원본 {level_range(raw):.0f} dB, 자른 구간 {level_range(x):.0f} dB, 결과 {level_range(y):.1f} dB, "
              f"평균 {20 * np.log10(np.sqrt((y * y).mean())):.1f} dB, 최고 {20 * np.log10(np.abs(y).max()):.1f} dB")


if __name__ == "__main__":
    main(*map(pathlib.Path, sys.argv[1:3]))
