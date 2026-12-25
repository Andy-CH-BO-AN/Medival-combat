"""Cuts what an angry crowd is heard by out of the CC0 recordings listed in Audio/ATTRIBUTION.md: single shouts,
swords leaving their scabbards, and the roar of many, which is laid together out of dozens of the shouts.
44.1 kHz mono, peak -1 dBFS, Ogg Vorbis. Needs numpy and ffmpeg.
Usage: cut-mob-sounds.py <folder with the downloads> <Assets/_Project/Audio/Clips>
The downloads folder holds the two unpacked packs, yell (yelling sounds.zip) and rpg (rpg_sound_pack.zip)."""
import os, subprocess, sys
from pathlib import Path
import numpy as np
src, out = Path(sys.argv[1]), Path(sys.argv[2]); SR = 44100
YELLS, BLADES = src / "yell" / "yelling sounds", src / "rpg" / "RPG Sound Pack" / "battle"


def load(path, slow=1.0, filters="highpass=f=90"):
    """Mono, without the silence round it; slow > 1 is deeper and longer: another man."""
    y = np.frombuffer(subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", str(path), "-af", filters, "-ac", "1", "-ar", str(int(SR * slow)),
                                      "-f", "f32le", "-"], check=True, capture_output=True).stdout, "<f4").astype(float)
    loud = np.flatnonzero(np.abs(y) > np.abs(y).max() * 0.03)
    return y[max(0, loud[0] - 200):loud[-1] + 2000]


def fade(y, before, after):
    y = y.copy(); a, b = int(before * SR), int(after * SR)
    y[:a] *= np.linspace(0, 1, a); y[len(y) - b:] *= np.linspace(1, 0, b) ** 1.5
    return y


def save(name, y):
    y = y / np.abs(y).max() * 10 ** (-1 / 20); path = out / name; path.parent.mkdir(exist_ok=True)
    subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-map_metadata", "-1",
                    "-fflags", "+bitexact", "-c:a", "libvorbis", "-q:a", "5", str(path)], input=y.astype("<f4").tobytes(), check=True)
    print(name, round(len(y) / SR, 2), "s, loudness", round(20 * np.log10(np.sqrt((y ** 2).mean())), 1), "dB")


for k, name in enumerate(("3yell1", "3yell2", "3yell10", "3yell14", "yell10", "yell2", "yell4", "yell12"), 1):
    save(f"Shout/shout_{k}.ogg", fade(load(YELLS / f"{name}.wav"), 0.004, 0.12))
for k, name in enumerate(("sword-unsheathe", "sword-unsheathe3", "sword-unsheathe5"), 1):
    save(f"SwordDraw/sword_draw_{k}.ogg", fade(load(BLADES / f"{name}.wav", filters="highpass=f=250"), 0.002, 0.08))

# The roar: many men some way off, each shouting when he likes, over a floor of the same shouts drawn long. It
# swells and dies away, so that one can take over from another.
rng = np.random.default_rng(7)
voices = [load(p) for p in sorted(YELLS.glob("*.wav")) if "grunt" not in p.name]
voices = [v / np.sqrt((v ** 2).mean()) for v in voices if len(v) > 0.35 * SR]
for k in (1, 2):
    seconds = 9.0
    y = np.zeros(int(seconds * SR))
    for _ in range(150):
        v = voices[rng.integers(len(voices))]
        rate = rng.uniform(0.80, 1.12)
        v = np.interp(np.arange(0, len(v) - 1, rate), np.arange(len(v)), v)
        near = rng.random() < 0.15
        if not near:  # far off the high notes are lost
            box = int(rng.integers(3, 9))
            v = np.convolve(v, np.ones(box) / box, "same")
        at = int(rng.uniform(0, len(y) - 0.5 * SR))
        n = min(len(v), len(y) - at)
        y[at:at + n] += fade(v, 0.05, 0.1)[:n] * (rng.uniform(0.5, 0.8) if near else rng.uniform(0.2, 0.6))
    # The walls give it back a little later.
    for late, much in ((0.043, 0.3), (0.071, 0.24), (0.127, 0.16), (0.211, 0.1)):
        d = int(late * SR)
        y[d:] += y[:-d] * much
    y = np.tanh(y / np.sqrt((y ** 2).mean()) * 0.42)
    save(f"MobRoar/mob_roar_{k}.ogg", fade(y, 1.4, 2.2))
