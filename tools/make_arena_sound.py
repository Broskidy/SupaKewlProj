#!/usr/bin/env python3
"""Synthesises the arena-change sound: a deep, heavy 'shift' (no beeps, no whistle).
A low swell of rumble, a falling low tone, and a big soft thud as the arena lands.
  python3 tools/make_arena_sound.py   ->  Assets/Resources/Sounds/ArenaChange.wav
Replace that file with any other sound (same name) and the game will use it."""
import os
import numpy as np, scipy.io.wavfile as wv, scipy.signal as sg
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SR = 44100
rng = np.random.default_rng(5)
n = int(0.8 * SR); t = np.arange(n) / SR
x = np.zeros(n)

# 1. rumble: noise kept below ~300 Hz that swells up and then falls away
lp = sg.butter(4, 900, 'low', fs=SR, output='sos')
rum = sg.sosfilt(lp, rng.standard_normal(n))
rum /= np.abs(rum).max()
env = np.exp(-((t - 0.18) / 0.13) ** 2)            # peaks at 0.18 s
x += 0.9 * rum * env

# 2. a low tone that falls from 130 Hz to 48 Hz (soft sine, no grit)
d = 0.35; m = int(d * SR); tt = np.arange(m) / SR
f = 70 * (220 / 70) ** (1 - tt / d)
ph = np.cumsum(f) / SR
tone = np.tanh(2.2 * np.sin(2 * np.pi * ph))      # a little saturation adds harmonics laptop speakers can play
tenv = np.minimum(1, tt / 0.04) * (1 - tt / d) ** 1.2
s = int(0.02 * SR)
x[s:s + m] += 0.7 * tone * tenv

# 3. the heavy thud as the arena lands (~0.34 s): 40 Hz body that drops a little
s0 = int(0.25 * SR); L = n - s0; tl = np.arange(L) / SR
body = np.sin(2 * np.pi * (60 + 90 * np.exp(-tl * 22)) * tl)
thud = np.tanh(2.5 * body) * np.exp(-tl * 8.0)
# a short low-mid 'knock' on top of the thud, so the hit can be heard on small speakers
kn = int(0.06 * SR)
knock = sg.sosfilt(sg.butter(2, [120, 700], 'band', fs=SR, output='sos'), rng.standard_normal(L))
thud += 0.9 * knock * np.exp(-tl * 45)
x[s0:] += 1.0 * thud

x = np.tanh(x * 1.1); x *= 0.9 / np.abs(x).max()
x[-int(0.04 * SR):] *= np.linspace(1, 0, int(0.04 * SR))
out = os.path.join(ROOT, 'Assets/Resources/Sounds/ArenaChange.wav')
wv.write(out, SR, (x * 32767).astype(np.int16))

# report where the sound's energy is, so it can be checked without listening
spec = np.abs(np.fft.rfft(x)) ** 2; fr = np.fft.rfftfreq(len(x), 1 / SR)
cum = np.cumsum(spec) / spec.sum()
# what a laptop speaker (which can't play much below ~150 Hz) would still play
small = sg.sosfilt(sg.butter(4, 150, 'high', fs=SR, output='sos'), x)
print('kept on a small speaker (above 150 Hz): %.0f%% of the loudness' % (100 * np.sqrt((small ** 2).mean() / (x ** 2).mean())))
print('wrote', out, round(len(x) / SR, 2), 's, peak', round(float(np.abs(x).max()), 2))
print('energy centroid %d Hz; 90%% of energy below %d Hz; above 1 kHz: %.2f%%' % (
    (fr * spec).sum() / spec.sum(), fr[np.searchsorted(cum, 0.9)], 100 * spec[fr > 1000].sum() / spec.sum()))
