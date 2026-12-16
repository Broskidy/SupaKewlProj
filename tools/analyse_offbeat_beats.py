#!/usr/bin/env python3
"""Finds the BIG HITS of 'Offbeat Theme' (the drums, not the synths) and writes tools/offbeat_theme_beats.json.

The attacks of phase 1 must land on the beat you hear: the pulse of the track (every 4th sixteenth, step 1 mod 4)
and the big drum hits the track plays between the pulses (the heavy kicks).  They must NOT land on a synth note,
a hi-hat or a quiet 16th.  This script measures that from the audio itself:

  1. the song is split into a sustained part (synths, bass notes: smooth along time) and a PERCUSSIVE part
     (drums: smooth along frequency, a click in time) with a median-filter mask;
  2. for every 16th-note step it measures how hard the percussive part hits
        rel   all frequencies together, divided by how hard the pulse hits in the neighbourhood
              (1.0 = an ordinary beat of that passage, 1.5 = clearly louder)
        kick  the 35-140 Hz band alone: the kick drum (a sweep, so it counts as percussive)
  3. accents = the steps between the pulses that are big hits anyway: a heavy kick (kick >= 3.5) or a crack
     louder than the beat (rel >= 1.3), each the strongest of its neighbours.

File:  step         step numbers are the 16th notes of offbeat_theme_beatmap.json
       rel[step]    see above (0 .. ~4)
       kick[step]   see above (0 .. ~6.5)
       accents      sorted list of steps

Needs:  pip install librosa      (only to re-make the JSON; the charts only read it)
Run:    python3 -I tools/analyse_offbeat_beats.py
"""
import os, sys, json, subprocess, tempfile
import numpy as np
import scipy.ndimage as ndi

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
MP3 = os.path.join(ROOT, 'Assets/Resources/Music/OffbeatTheme.mp3')
OUT = os.path.join(HERE, 'offbeat_theme_beats.json')

SR, HOP, NFFT = 44100, 256, 2048
SECONDS = 146.0                    # a little more than the first 2:20
KICK_BIG = 3.5
CRACK_BIG = 1.3


def main():
    import librosa
    b = json.load(open(os.path.join(HERE, 'offbeat_theme_beatmap.json')))
    T = np.array(b['times'])
    n_steps = len(T)

    tmp = tempfile.mkdtemp()
    wav = os.path.join(tmp, 'song.wav')
    subprocess.check_call(['ffmpeg', '-v', 'error', '-y', '-t', str(SECONDS), '-i', MP3, '-ac', '1', '-ar', str(SR), wav])
    y, _ = librosa.load(wav, sr=SR, mono=True)

    S = np.abs(librosa.stft(y, n_fft=NFFT, hop_length=HOP))
    H = ndi.median_filter(S, size=(1, 31))        # smooth along time: the held sounds
    Pm = ndi.median_filter(S, size=(17, 1))       # smooth along frequency: the clicks
    P = S * (Pm ** 2) / (Pm ** 2 + (2.0 * H) ** 2 + 1e-12)
    fr = librosa.fft_frequencies(sr=SR, n_fft=NFFT)
    t = np.arange(P.shape[1]) * HOP / SR

    def flux(e):
        le = np.log1p(e * 50.0)
        return np.maximum(0, le - np.concatenate([[le[0]] * 3, le[:-3]]))

    broad = flux(np.sqrt((P ** 2).sum(0)))
    kick = flux(np.sqrt((P[(fr >= 35) & (fr < 140)] ** 2).sum(0)))

    def at(a, s, w=0.045):
        m = (t >= T[s] - w) & (t <= T[s] + w)
        return float(a[m].max()) if m.any() else 0.0

    BP = np.array([at(broad, s) for s in range(n_steps)])
    K = np.array([at(kick, s) for s in range(n_steps)])

    rel = np.zeros(n_steps)
    for s in range(n_steps):
        idx = [i for i in range(max(1, s - 24), min(n_steps, s + 25)) if i % 4 == 1]
        rel[s] = BP[s] / max(1e-6, float(np.median(BP[idx])))

    def top(a, s, r=1):
        return a[s] >= max(a[max(0, s - r):s + r + 1])

    acc = [s for s in range(2, n_steps - 2)
           if (K[s] >= KICK_BIG and top(K, s)) or (rel[s] >= CRACK_BIG and top(rel, s))]
    out = dict(
        note='How hard the DRUMS hit on every 16th-note step of Offbeat Theme (see tools/analyse_offbeat_beats.py). '
             'rel: all percussive sound / the pulse around it; kick: the kick drum; accents: the big hits between the pulses.',
        stepSeconds=b['stepSeconds'],
        rel=[round(float(v), 2) for v in rel],
        kick=[round(float(v), 2) for v in K],
        accents=acc)
    json.dump(out, open(OUT, 'w'))
    print('wrote %s: %d steps, %d accents (%d heavy kicks, %d loud cracks)' % (
        OUT, n_steps, len(acc), sum(1 for s in acc if K[s] >= KICK_BIG), sum(1 for s in acc if rel[s] >= CRACK_BIG)))


if __name__ == '__main__':
    main()
