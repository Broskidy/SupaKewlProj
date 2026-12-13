#!/usr/bin/env python3
"""Synthesises the arena-change sound (original, retro): a click, a falling whistle, a low thud.
  python3 tools/make_arena_sound.py   ->  Assets/Resources/Sounds/ArenaChange.wav
Replace that file with any other sound (same name) and the game will use it."""
import os
import numpy as np, scipy.io.wavfile as wv, scipy.signal as sg
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SR = 44100
rng = np.random.default_rng(5)
n = int(0.95 * SR); t = np.arange(n) / SR
x = np.zeros(n)
# 1. click
k = int(0.045 * SR)
click = sg.sosfilt(sg.butter(2, [1500, 7000], 'band', fs=SR, output='sos'), rng.standard_normal(k)) * np.exp(-np.arange(k) / SR * 90)
x[:k] += 1.1 * click
# 2. falling whistle (square-ish, crushed): 1600 Hz down to 150 Hz over 0.6 s
d = 0.62; m = int(d * SR); tt = np.arange(m) / SR
f = 150 * (1600 / 150) ** (1 - tt / d)
ph = np.cumsum(f) / SR
sq = np.sign(np.sin(2 * np.pi * ph)) * 0.6 + np.sin(2 * np.pi * ph) * 0.4
sq = np.round(sq * 6) / 6                           # bit-crush for a retro grit
env = np.minimum(1, tt / 0.01) * (1 - tt / d) ** 0.7
x[int(0.03 * SR):int(0.03 * SR) + m] += 0.55 * sq * env
# 3. low thud as the arena lands
s0 = int(0.60 * SR); L = n - s0; tl = np.arange(L) / SR
thud = np.sin(2 * np.pi * (48 + 60 * np.exp(-tl * 30)) * tl) * np.exp(-tl * 9)
x[s0:] += 0.9 * thud
x = np.tanh(x * 1.2); x *= 0.85 / np.abs(x).max()
x[-int(0.02 * SR):] *= np.linspace(1, 0, int(0.02 * SR))
out = os.path.join(ROOT, 'Assets/Resources/Sounds/ArenaChange.wav')
wv.write(out, SR, (x * 32767).astype(np.int16))
print('wrote', out, round(len(x) / SR, 2), 's, peak', round(float(np.abs(x).max()), 2))
