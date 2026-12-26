# PROTOTYPE - NOT FOR PRODUCTION
"""브라우저판의 소리 파일을 Godot 에 맞게 옮긴다.

    V0=/mnt/project-files/transform-race/v0
    python3 tools/make_sounds.py $V0/sound-game-1226 $V0/sound-elevenlabs/loops-1226b $V0/sound assets/sound

차례대로 효과음(WAV) 폴더, 새로 다듬은 효과음(WAV) 폴더, 음악 폴더, 나올 폴더다. 둘째 폴더는 make_clips.py 가 만들고, 이름이 같으면 이쪽을 쓴다.

- 짧은 소리는 WAV 를 그대로 복사한다.
- 이어지는 소리(드리프트, 부스터 바람)는 끝 0.15 초를 처음과 겹쳐 섞어서, 그냥 반복해도 이음매가 없게 만든다.
- 음악은 Ogg 로 바꾼다. 달리기 음악은 150 BPM 44 마디 = 70.4 초에서 정확히 끊어 반복한다 (MP3 는 앞뒤에 빈 곳이 붙는다).
눈길 맵이 없어서 fs_snow 와 snowball_hit 은 빼 두었다. 필요한 것: numpy, ffmpeg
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
SKIP = ("fs_snow", "snowball_hit")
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


def main(effects, remade, music, dst):
    dst.mkdir(parents=True, exist_ok=True)
    clips = {f.stem: f for d in (effects, remade) for f in sorted(d.glob("*.wav"))}
    for name, f in clips.items():
        if name in LOOPS:
            write_wav(dst / f.name, seamless(read_wav(f)))
        elif name not in SKIP:
            shutil.copyfile(f, dst / f.name)
    for name, rel in MUSIC:
        cut = float((music / "mp3" / (name + ".dur")).read_text())
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-i", str(music / rel), "-af", f"atrim=end_sample={round(cut * RATE)}",
             "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", "5", str(dst / (name + ".ogg"))], check=True)


if __name__ == "__main__":
    main(*map(pathlib.Path, sys.argv[1:5]))
