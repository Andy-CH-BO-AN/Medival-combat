"""Cuts the breath, broken-guard, gong and horn clips out of the CC0 recordings listed in
Audio/ATTRIBUTION.md: trims, filters and layers them, 44.1 kHz mono, peak -1 dBFS, Ogg Vorbis.
Needs numpy and ffmpeg. Usage: cut-cue-sounds.py <folder with the downloads> <Assets/_Project/Audio/Clips>
The downloads folder holds breathing20tired.wav (the site calls it "breathing tired.wav"), war_horns.wav and the two unpacked packs, z100
(100-CC0-SFX_0.zip) and zb (sfx_breaking_and_falling.zip)."""
import os, subprocess, sys
import numpy as np
src, out = sys.argv[1:]; SR = 44100

def load(name, filters='anull', start=0., end=None, slow=1.):
    """Mono samples from start to end (s of the original), filtered; slow > 1 plays it that much slower and lower."""
    y = np.frombuffer(subprocess.run(['ffmpeg', '-nostdin', '-v', 'error', '-i', os.path.join(src, name), '-af', filters,
        '-ac', '1', '-ar', str(int(SR * slow)), '-f', 'f32le', '-'], check=True, capture_output=True).stdout, '<f4').astype(float)
    rate = SR * slow
    return y[int(start * rate):None if end is None else int(end * rate)]

def fade(y, before, after):
    y = y.copy(); a, b = int(before * SR), int(after * SR)
    y[:a] *= np.linspace(0, 1, a); y[len(y) - b:] *= np.linspace(1, 0, b) ** 1.5
    return y

def mix(*layers):
    """Layers of (samples, gain in dB, start in s), each first brought to the same peak."""
    y = np.zeros(max(len(s) + int(t * SR) for s, _, t in layers))
    for s, gain, t in layers:
        y[int(t * SR):int(t * SR) + len(s)] += s / np.abs(s).max() * 10 ** (gain / 20)
    return y

def save(name, y):
    y = y / np.abs(y).max() * 10 ** (-1 / 20); path = os.path.join(out, name); os.makedirs(os.path.dirname(path), exist_ok=True)
    subprocess.run(['ffmpeg', '-nostdin', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-map_metadata', '-1',
        '-fflags', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', path], input=y.astype('<f4').tobytes(), check=True)
    print(name, round(len(y) / SR, 2))

# Breath: out, then in. The recording has a loud rumble below 300 Hz and hiss above.
clean = 'highpass=f=350:p=2,highpass=f=350:p=2,lowpass=f=7500'
for k, (a, turn, b) in enumerate(((.13, .6, 1.02), (1.27, 1.78, 2.2))):
    save(f'Breath/breath_{k + 1}.ogg', fade(np.concatenate((load('breathing20tired.wav', clean, a, turn), load('breathing20tired.wav', clean, turn, b) * 2.6)), .03, .12))
save('Breath/breath_3.ogg', fade(load('breathing20tired.wav', clean, 2.42, 3.08), .03, .15))
# A guard beaten down: a heavy slam under splitting wood and loose iron.
for k, (slam, wood, iron) in enumerate((('slam_02', 'wood_breaking_03', 'metal_falling_02'), ('slam_06', 'wood_breaking_04', 'metal_falling_04'), ('slam_03', 'wood_falling_02', 'metal_falling_05'))):
    save(f'GuardBreak/guard_break_{k + 1}.ogg', fade(mix((load(f'z100/{slam}.ogg'), 0, 0), (load(f'zb/bfh1_{wood}.ogg'), -3, .01), (load(f'zb/bfh1_{iron}.ogg'), -9, .03)), .001, .08))
# The gong of the arena: a small one slowed to the size of a man, a second under it.
save('Gong/gong.ogg', fade(mix((load('z100/gong_01.ogg', slow=1.6), 0, 0), (load('z100/gong_02.ogg', slow=1.9), -7, 0)), .001, .5))
# One horn blown once, slowed to a deeper horn.
save('Horn/horn.ogg', fade(load('war_horns.wav', 'highpass=f=70', .18, 2.38, slow=1.3), .05, .35))
