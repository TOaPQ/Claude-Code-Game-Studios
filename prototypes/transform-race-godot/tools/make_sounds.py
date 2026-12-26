# PROTOTYPE - NOT FOR PRODUCTION
"""브라우저판의 소리 파일을 Godot 에 맞게 옮긴다.

    V0=/mnt/project-files/transform-race/v0
    python3 tools/make_sounds.py assets/sound $V0/sound $V0/sound-game-1226 $V0/sound-elevenlabs/loops-1226b $V0/sound-game-1227

차례대로 나올 폴더, 음악 폴더, 효과음(WAV) 폴더들이다. 이름이 같으면 뒤의 폴더 것을 쓴다.
loops-1226b 는 make_clips.py 가 만들고, sound-game-1227 은 동물별 달리는 소리를 한 걸음씩 자른 것이다.

- 짧은 소리는 WAV 를 그대로 복사한다.
- 이어지는 소리(드리프트, 부스터 바람)는 끝 0.15 초를 처음과 겹쳐 섞어서, 그냥 반복해도 이음매가 없게 만든다.
- 달리는 발소리(run_)는 한 걸음만 남긴다. 한 클립에 다음 발이 섞여 있으면 그 앞에서 자르고, 여운을 빨리 줄인다.
  초당 열 번 넘게 딛는 동물이 있어서, 여운이 길면 걸음이 뭉쳐 우르릉거리는 한 소리가 된다.
- 음악은 Ogg 로 바꾼다. 달리기 음악은 150 BPM 44 마디 = 70.4 초에서 정확히 끊어 반복한다 (MP3 는 앞뒤에 빈 곳이 붙는다).
눈길 맵이 없어서 눈 소리는 빼 두었고, 환호와 예전 발소리(fs_)는 쓰지 않는다. 필요한 것: numpy, ffmpeg
"""
import pathlib
import shutil
import subprocess
import sys
import wave

import numpy as np

RATE = 44100
CROSSFADE = 0.15
LOOPS = ("drift_loop", "boost_wind_loop")
SKIP = ("fs_", "run_snow", "snowball_hit", "crowd_cheer")
STEP_HIT = 0.05  # 발소리: 가장 큰 순간이 이보다 늦으면 첫 발이 아니라서 쓰지 않는다 (초)
STEP_TAIL = 120.0  # 그 뒤로 여운을 줄이는 빠르기 (dB/초)
MUSIC = (("bgm_race", "mp3/bgm_race.mp3"), ("bgm_result", "wav/bgm_result.wav"))


def read_wav(path):
    with wave.open(str(path)) as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, RATE), path
        return np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64)


def write_wav(path, x):
    with wave.open(str(path), "wb") as w:
        w.setparams((1, 2, RATE, 0, "NONE", ""))
        w.writeframes(np.clip(np.round(x), -32768, 32767).astype(np.int16).tobytes())


def seamless(x):
    """끝부분을 처음에 겹친다. 바람 소리처럼 서로 다른 파형이라 세기(제곱)의 합이 일정하게 섞는다."""
    n = int(CROSSFADE * RATE)
    k = np.sin(np.linspace(0.0, np.pi / 2, n))
    out = x[: len(x) - n].copy()
    out[:n] = x[:n] * k + x[-n:] * np.sqrt(1.0 - k * k)
    return out


def one_step(x):
    """한 걸음만 남긴 소리. 첫 발이 가장 크지 않으면 None"""
    k = RATE // 100
    e = 10 * np.log10((x[: len(x) // k * k].reshape(-1, k) ** 2).mean(1) + 1e-3)
    if np.argmax(e) * 0.01 > STEP_HIT:
        return None
    low = hit = int(np.argmax(e))
    end = len(x)
    for i in range(hit, len(e)):
        if e[i] < e[low]:
            low = i
        elif e[low] < e[hit] - 10 and e[i] > e[low] + 8:  # 잦아들었다가 다시 커진다 = 다음 발
            end = (low + 1) * k
            break
    out = x[:end] * 10 ** (-np.maximum(np.arange(end) / RATE - STEP_HIT, 0.0) * STEP_TAIL / 20)
    out[-k:] *= np.linspace(1.0, 0.0, k)
    return out


def main(dst, music, *effects):
    dst.mkdir(parents=True, exist_ok=True)
    clips = {f.stem: f for d in effects for f in sorted(d.glob("*.wav"))}
    for name, f in clips.items():
        if name in LOOPS:
            write_wav(dst / f.name, seamless(read_wav(f)))
        elif name.startswith("run_") and not name.startswith(SKIP):
            step = one_step(read_wav(f))
            if step is None:
                print(f"{name}: 첫 발보다 뒤가 커서 뺐다")
            else:
                write_wav(dst / f.name, step)
        elif not name.startswith(SKIP):
            shutil.copyfile(f, dst / f.name)
    for name, rel in MUSIC:
        cut = float((music / "mp3" / (name + ".dur")).read_text())
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-i", str(music / rel), "-af", f"atrim=end_sample={round(cut * RATE)}",
             "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", "5", str(dst / (name + ".ogg"))], check=True)


if __name__ == "__main__":
    main(*map(pathlib.Path, sys.argv[1:]))
