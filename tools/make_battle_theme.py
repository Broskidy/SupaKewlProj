import numpy as np
from scipy.io import wavfile

SR = 44100
BPM = 150
BEAT = 60 / BPM            # 0.4 s
STEP = BEAT / 4            # 16th = 0.1 s
BAR = BEAT * 4             # 1.6 s
LEAD_IN = 0.2              # game's first arrow lands on the beat after this
BARS = 30
N = int((LEAD_IN + BARS * BAR + 1.0) * SR)
rng = np.random.default_rng(7)

def hz(m): return 440.0 * 2 ** ((m - 69) / 12)
def t_of(n): return np.arange(n) / SR

def pulse(f, n, duty):
    ph = (t_of(n) * f) % 1.0
    return np.where(ph < duty, 1.0, -1.0)

def tri(f, n):
    ph = (t_of(n) * f) % 1.0
    return 4 * np.abs(ph - 0.5) - 1

def env(n, a=0.003, d=0.08, s=0.6, r=0.03):
    e = np.ones(n)
    na, nd, nr = int(a*SR), int(d*SR), int(r*SR)
    na = max(1, min(na, n)); 
    e[:na] = np.linspace(0, 1, na)
    nd = min(nd, max(0, n - na))
    if nd: e[na:na+nd] = np.linspace(1, s, nd)
    e[na+nd:] = s
    nr = min(nr, n)
    if nr: e[-nr:] *= np.linspace(1, 0, nr)
    return e

mix = np.zeros(N)
def add(start_s, sig, vol):
    i = int(start_s * SR)
    j = min(N, i + len(sig))
    if i < N: mix[i:j] += sig[:j-i] * vol

def note(start, midi, dur, wave, vol, duty=0.5, **e):
    n = int(dur * SR)
    f = hz(midi)
    w = pulse(f, n, duty) if wave == "p" else tri(f, n)
    add(start, w * env(n, **e), vol)

def kick(start, vol=0.9):
    n = int(0.16 * SR); t = t_of(n)
    f = 45 + 110 * np.exp(-t * 35)
    ph = 2 * np.pi * np.cumsum(f) / SR
    add(start, np.sin(ph) * np.exp(-t * 18), vol)

def snare(start, vol=0.5):
    n = int(0.14 * SR); t = t_of(n)
    noise = rng.uniform(-1, 1, n) * np.exp(-t * 28)
    tone = np.sin(2 * np.pi * 190 * t) * np.exp(-t * 35) * 0.5
    add(start, noise + tone, vol)

def hat(start, vol=0.18, long=False):
    n = int((0.09 if long else 0.03) * SR); t = t_of(n)
    noise = rng.uniform(-1, 1, n)
    noise = np.diff(noise, prepend=0)          # crude high-pass
    add(start, noise * np.exp(-t * (30 if long else 90)), vol)

# chords: (bass root, tones for the arpeggio)
AM = (45, [57, 60, 64]); F = (41, [53, 57, 60]); C = (48, [60, 64, 67])
G = (43, [55, 59, 62]); E = (40, [52, 56, 59]); DM = (50, [57, 62, 65])
PROG = [AM, F, C, G]
TENSE = [AM, DM, E, E]

LEAD_A = {
 0: [69,0,0,72, 0,76,0,0, 74,0,72,0, 69,0,0,0],
 1: [72,0,0,77, 0,76,0,0, 72,0,69,0, 65,0,0,0],
 2: [72,0,0,76, 0,79,0,0, 76,0,72,0, 67,0,0,0],
 3: [71,0,0,74, 0,79,0,0, 77,0,74,0, 71,0,0,0],
}
LEAD_B = {
 0: [76]*8 + [72]*4 + [74]*4,
 1: [77]*8 + [72]*4 + [69]*4,
 2: [76]*8 + [79]*4 + [76]*4,
 3: [74]*8 + [71]*4 + [67]*4,
}

def bar_start(b): return LEAD_IN + b * BAR

def drums(b, kind):
    s = bar_start(b)
    for beat in range(4):
        t = s + beat * BEAT
        if kind in ("full", "drive"):
            kick(t)
            if kind == "drive": kick(t + BEAT * 0.5, 0.6)
            if beat in (1, 3): snare(t)
            hat(t); hat(t + BEAT * 0.5, 0.12)
        elif kind == "half":
            if beat in (0, 2): kick(t)
            if beat == 2: snare(t, 0.4)
            hat(t, 0.12); hat(t + BEAT * 0.5, 0.08)
        elif kind == "sparse":
            if beat == 0: kick(t, 0.7)
            hat(t + BEAT * 0.5, 0.1)
        elif kind == "intro":
            kick(t, 0.8) if beat in (0, 2) else None
            hat(t, 0.1)

def bass(b, chord, mode="eighths"):
    s = bar_start(b); root = chord[0]
    if mode == "eighths":
        for i in range(8):
            m = root if i % 4 != 3 else root + 12
            note(s + i * BEAT / 2, m, BEAT / 2 * 0.9, "t", 0.5, d=0.05, s=0.8)
    elif mode == "long":
        note(s, root, BAR * 0.95, "t", 0.5, d=0.5, s=0.7, r=0.05)
    elif mode == "pulse":
        for i in range(4):
            note(s + i * BEAT, root, BEAT * 0.6, "t", 0.5, d=0.1, s=0.5)

def arp(b, chord, vol=0.13, up=0):
    s = bar_start(b); tones = chord[1]
    for i in range(16):
        m = tones[i % 3] + 12 * ((i // 3) % 2) + up
        note(s + i * STEP, m, STEP * 0.9, "p", vol, 0.25, d=0.04, s=0.5)

def lead(b, table, idx, vol=0.2, duty=0.5, short=False):
    s = bar_start(b); line = table[idx]
    i = 0
    while i < 16:
        m = line[i]
        if m:
            j = i + 1
            while j < 16 and line[j] == 0 and not (table is LEAD_B and False): j += 1
            if table is LEAD_B:
                j = i + 1
                while j < 16 and line[j] == m: j += 1
            dur = (j - i) * STEP * (0.85 if not short else 0.6)
            note(s + i * STEP, m, dur, "p", vol, duty, d=0.1, s=0.7, r=0.04)
            i = j
        else:
            i += 1

def hi_run(b, chord, vol=0.15):
    s = bar_start(b); tones = chord[1]
    seq = [tones[0]+24, tones[1]+24, tones[2]+24, tones[1]+24]
    for i in range(8):
        note(s + i * BEAT / 2, seq[i % 4], BEAT / 2 * 0.8, "p", vol, 0.125, d=0.05, s=0.6)

for b in range(BARS):
    chord = PROG[b % 4]
    if b < 4:                                  # intro / Step A start
        drums(b, "intro"); bass(b, chord, "pulse"); arp(b, chord, 0.09 + 0.02 * b)
    elif b < 5:                                # Step A -> B build
        drums(b, "full"); bass(b, chord); arp(b, chord, 0.12)
    elif b < 11:                               # Step B (7.4 - 15.4 s)
        drums(b, "drive"); bass(b, chord); arp(b, chord, 0.1)
        lead(b, LEAD_A, b % 4, 0.2, 0.5)
    elif b < 17:                               # orbs (17.6 - 27 s)
        drums(b, "half"); bass(b, chord, "long"); arp(b, chord, 0.08, up=0)
        lead(b, LEAD_B, b % 4, 0.16, 0.25)
    elif b < 21:                               # blocks (28 - 33.6 s): tense
        c = TENSE[b % 4]
        drums(b, "sparse"); bass(b, c, "pulse"); arp(b, c, 0.07)
    elif b < 27:                               # finale (33.8 - 42 s)
        drums(b, "drive"); bass(b, chord); arp(b, chord, 0.1, up=12)
        lead(b, LEAD_A, b % 4, 0.2, 0.25); hi_run(b, chord, 0.08)
    else:                                      # outro
        c = AM if b == 29 else chord
        drums(b, "sparse" if b < 29 else "intro")
        bass(b, c, "long"); arp(b, c, 0.07)
        if b == 29:
            note(bar_start(b), 69, BAR * 0.9, "p", 0.18, 0.5, d=0.6, s=0.4)

# fade out the last 2 s, normalise, write
fade = int(2.0 * SR)
mix[-fade:] *= np.linspace(1, 0, fade)
mix = np.tanh(mix * 1.1)
mix = mix / np.max(np.abs(mix)) * 0.9
wavfile.write("offbeat_theme.wav", SR, (mix * 32767).astype(np.int16))
print("length", round(len(mix) / SR, 1), "s; bars", BARS, "peak", round(float(np.max(np.abs(mix))), 2))
