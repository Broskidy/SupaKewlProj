#!/usr/bin/env python3
"""Listens to 'Offbeat Theme' and writes tools/offbeat_theme_music.json: what the song plays, step by step.

The phase 1 charts are built from this file (phase1_music.py), so the attacks follow the notes you hear and
not just a metronome.  What it holds (all times are in 16th-note STEPS of the song, step 0 = 0.07 s, one
step = 0.1429 s, the same steps as offbeat_theme_beatmap.json):

  salience   how hard the song 'hits' on every step, all instruments together (0 .. ~1.5)
  impact     the same, but only the heavy stuff (kick, bass, clap): where the big accents are
  notes      every note a melodic instrument starts (step, midi pitch, strength, layer)
  holds      the SUSTAINED notes: a note that rings for 3 steps or more (step, length in steps, midi pitch,
             layer, weight) - these are the places where a hold arrow / long piano tile / slider belongs

layer = 'bass' (below G3), 'mid' (G#3 .. B4), 'lead' (C5 and up).

Needs:  pip install librosa basic-pitch onnxruntime resampy   (only to re-make the JSON; the charts only read it)
Run:    python3 -I tools/analyse_offbeat_theme.py
"""
import os, sys, json, subprocess, tempfile
import numpy as np
import scipy.ndimage as ndi

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
MP3 = os.path.join(ROOT, 'Assets/Resources/Music/OffbeatTheme.mp3')
OUT = os.path.join(HERE, 'offbeat_theme_music.json')

BP_FPS = 22050.0 / 256.0          # frames per second of basic-pitch's output
MIN_HOLD_S = 0.43                 # a sustained note rings at least this long (3 steps)


def layer_of(midi):
    return 'bass' if midi < 55 else ('mid' if midi < 72 else 'lead')


def load_grid():
    b = json.load(open(os.path.join(HERE, 'offbeat_theme_beatmap.json')))
    return np.array(b['times']), float(b['stepSeconds'])


def step_of(t, T, st):
    return int(round((t - T[0]) / st))


def main():
    import librosa
    T, st = load_grid()
    drums = json.load(open(os.path.join(HERE, 'offbeat_theme_drums.json')))
    K, S, C, H, B, M = [np.array(drums[k]) for k in ('kick', 'snare', 'clap', 'hat', 'bass', 'mid')]
    n_steps = len(T)

    tmp = tempfile.mkdtemp()
    wav = os.path.join(tmp, 'song.wav')
    subprocess.check_call(['ffmpeg', '-v', 'error', '-y', '-i', MP3, '-ac', '1', '-ar', '44100', wav])
    y, sr = librosa.load(wav, sr=44100, mono=True)

    # ---- 1. every note the song plays (basic-pitch: a neural note transcriber)
    from basic_pitch.inference import Model
    import basic_pitch
    from basic_pitch.inference import predict
    model = Model(os.path.join(os.path.dirname(basic_pitch.__file__), 'saved_models/icassp_2022/nmp.onnx'))
    out, _midi, events = predict(wav, model, onset_threshold=0.5, frame_threshold=0.3, minimum_note_length=60,
                                 minimum_frequency=40, maximum_frequency=2500, melodia_trick=True)
    note, onset = out['note'], out['onset']

    # ---- 2. salience of every step: how hard the whole song hits there (spectral flux, all bands)
    hop = 256
    oenv = librosa.onset.onset_strength(y=y, sr=sr, hop_length=hop, aggregate=np.median)
    ofps = sr / hop
    tt = np.arange(len(oenv)) / ofps
    sal = np.zeros(n_steps)
    for s in range(n_steps):
        m = (tt >= T[s] - 0.04) & (tt < T[s] + 0.04)
        if m.any():
            sal[s] = oenv[m].max()
    sal = sal / np.percentile(sal[:960], 95)

    impact = K + S + C + 0.5 * H + B + 0.5 * M

    # ---- 3. note starts: basic-pitch's note events, snapped to the step grid
    notes = {}
    for (t0, t1, midi, amp, _bend) in events:
        s = step_of(t0, T, st)
        if not (0 <= s < n_steps):
            continue
        off = t0 - T[s]
        if abs(off) > 0.06:
            continue                      # in between two steps: not a grid note
        key = (s, int(midi))
        w = float(amp)
        if key not in notes or notes[key]['w'] < w:
            notes[key] = dict(s=s, midi=int(midi), w=round(w, 3), layer=layer_of(midi))
    notes = sorted(notes.values(), key=lambda n: (n['s'], n['midi']))

    # ---- 4. sustained notes: runs of one pitch that keep ringing
    A = ndi.uniform_filter1d(note, size=3, axis=0)
    th, gap = 0.25, int(round(0.07 * BP_FPS))
    runs = []
    for p in range(A.shape[1]):
        mk = A[:, p] >= th
        if not mk.any():
            continue
        mk = ndi.binary_closing(mk, structure=np.ones(2 * gap + 1))
        lab, n = ndi.label(mk)
        for i in range(1, n + 1):
            idx = np.where(lab == i)[0]
            t0, t1 = idx[0] / BP_FPS, (idx[-1] + 1) / BP_FPS
            if t1 - t0 < MIN_HOLD_S:
                continue
            seg = A[idx[0]:idx[-1] + 1, p]
            runs.append(dict(t0=t0, t1=t1, midi=21 + p, mean=float(seg.mean()), peak=float(seg.max())))
    # the same note seen in several pitches (octave / vibrato / harmonic copies): keep the strongest of a cluster
    runs.sort(key=lambda r: -(r['mean'] * (r['t1'] - r['t0']) ** 0.5))
    kept = []
    for r in runs:
        dup = False
        for k in kept:
            ov = min(r['t1'], k['t1']) - max(r['t0'], k['t0'])
            if ov <= 0:
                continue
            short = min(r['t1'] - r['t0'], k['t1'] - k['t0'])
            same_layer = layer_of(r['midi']) == layer_of(k['midi'])
            near_pitch = abs(r['midi'] - k['midi']) <= 2 or (r['midi'] - k['midi']) % 12 == 0
            if ov >= 0.6 * short and (near_pitch or (same_layer and ov >= 0.85 * short)):
                dup = True
                break
        if not dup:
            kept.append(r)
    holds = []
    for r in sorted(kept, key=lambda r: r['t0']):
        s0, s1 = step_of(r['t0'], T, st), step_of(r['t1'], T, st)
        n = s1 - s0
        if n < 3 or not (0 <= s0 < n_steps):
            continue
        holds.append(dict(s=s0, n=n, midi=int(r['midi']), layer=layer_of(r['midi']),
                          w=round(r['mean'] * (n * st) ** 0.5, 3)))

    data = dict(
        note='What Offbeat Theme plays, step by step (see tools/analyse_offbeat_theme.py). Steps are the 16th notes of '
             'offbeat_theme_beatmap.json. layer: bass < G3 <= mid < C5 <= lead.',
        stepSeconds=st, t0=float(T[0]),
        salience=[round(float(x), 3) for x in sal],
        impact=[round(float(x), 3) for x in impact],
        notes=notes, holds=holds)
    json.dump(data, open(OUT, 'w'), separators=(',', ':'))
    print('wrote %s: %d steps, %d notes, %d holds (%.0f%% of them in the first 140 s)' % (
        OUT, n_steps, len(notes), len(holds), 100.0 * sum(1 for h in holds if h['s'] < 985) / max(1, len(holds))))


if __name__ == '__main__':
    main()
