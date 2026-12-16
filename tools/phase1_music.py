"""The song as the phase 1 charts see it: which steps to hit, and where the long notes are.

Everything here comes from the audio itself (offbeat_theme_drums.json: how hard each instrument hits on
every 16th-note step; offbeat_theme_music.json: the notes the song plays and the ones that keep ringing,
see analyse_offbeat_theme.py).  Nothing is invented: a chart that asks this module for 'the hits of bars
12-15' gets steps where the song really plays something, and 'the holds' are the notes that really ring.

  select(s0, s1, ...)    the steps to put an attack on.  The song's own hits, from ALL instruments (kick, snare,
                         clap, hat, bass, mids, leads), the strongest first, spread over the beats so the
                         chart follows the groove; `per_beat` says how busy (1 = one hit per beat, 2 = eighth
                         notes, 4 = every sixteenth), rests stay rests
  holds(s0, s1, ...)     the sustained notes: where a hold arrow / long piano tile / slider belongs
  pitch_rank(step, ...)  where the note on a step sits between the lowest and the highest note of a stretch
                         (0 = lowest, 1 = highest): lanes / columns / heights follow the melody with this
  show(s0, s1, steps)    a text picture of the song's drums with the chosen steps marked (for checking a chart)
"""
import json, os
import numpy as np
import phase1_rhythm as rh

HERE = os.path.dirname(os.path.abspath(__file__))
_M = json.load(open(os.path.join(HERE, 'offbeat_theme_music.json')))
SAL = np.array(_M['salience'])
IMP = np.array(_M['impact'])
NOTES = _M['notes']
HOLDS = _M['holds']
N = len(SAL)
STEP_S = _M['stepSeconds']

# how much each instrument counts when asking 'is this step a hit?'
WEIGHTS = dict(kick=1.0, snare=0.85, clap=0.8, hat=0.45, bass=0.9, mid=0.7)
LAYER_ON = {'bass': ('kick', 'bass'), 'drums': ('kick', 'snare', 'clap'), 'top': ('clap', 'hat', 'mid'),
            'all': tuple(WEIGHTS)}

# the hits the builders ask for right now (keyword arguments of select()); None = the old drum-only rhythm
ACTIVE = None


def use(**kw):
    """Switch on the hit selection for the pattern that is being built (use() with nothing switches it off)."""
    global ACTIVE
    ACTIVE = dict(kw) if kw else None


_NOTE_AT = {}
for _n in NOTES:
    _NOTE_AT.setdefault(_n['s'], []).append(_n)


def hit_score(s, who='all', pulse=0.2):
    """How much the song 'hits' on step s: 0 (nothing) .. ~1.6 (everything at once)."""
    if not (0 <= s < N):
        return 0.0
    if isinstance(who, str):
        who = LAYER_ON[who]
    best = max(WEIGHTS[k] * rh.S[k][s] for k in who)
    flux = min(float(SAL[s]), 1.5)
    sc = 0.7 * best + 0.3 * flux * (1.0 if best > 0.25 else 0.4)
    if (s - 1) % 4 == 0:
        sc += pulse * min(1.0, best)      # the beat of the track (step 1 of every 4), only where something sounds
    return sc


def select(s0, s1, per_beat=1.0, floor=0.5, gap=2, hi=1.1, extra=1, who='all', pulse=0.2, keep=()):
    """The steps s0 <= s < s1 an attack goes on, in time order.

    per_beat   attacks per beat on average (a beat = 4 steps).  The strongest steps win; a beat with only a
               rest in it stays empty (nothing below `floor`)
    gap        no two attacks closer than this many steps
    hi         a step at least this strong is kept even above the quota (an accent you must not miss), at
               most `extra` per beat
    keep       steps that are in no matter what
    """
    sc = {s: hit_score(s, who, pulse) for s in range(s0, s1)}
    wins = {}
    for s in range(s0, s1):
        wins.setdefault(s - (s % 4), []).append(s)
    ranked = []
    for b, idx in wins.items():
        idx = sorted(idx, key=lambda s: -sc[s])
        for r, s in enumerate(idx):
            if sc[s] >= floor:
                ranked.append((sc[s] - 0.45 * r, r, s, b))
    ranked.sort(key=lambda x: -x[0])
    want = per_beat * len(wins)
    chosen = list(keep)
    per_win = {}
    for s in chosen:
        per_win[s - (s % 4)] = per_win.get(s - (s % 4), 0) + 1
    n_quota = 0
    for pr, r, s, b in ranked:
        if s in chosen:
            continue
        if any(abs(s - o) < gap for o in chosen):
            continue
        accent = sc[s] >= hi and per_win.get(b, 0) < max(1, int(per_beat + 0.999)) + extra
        if n_quota < want or accent:
            chosen.append(s)
            per_win[b] = per_win.get(b, 0) + 1
            if not accent or n_quota < want:
                n_quota += 1
    return sorted(chosen)


def holds(s0, s1, layers=('bass', 'mid', 'lead'), min_n=4, max_n=40, min_w=0.25, start_in=True):
    """The sustained notes that start in [s0, s1) (and, with start_in=False, any that overlap it) as dicts
    s / n / midi / layer / w, longest and loudest first among overlaps removed: no two of the returned
    holds overlap in time."""
    cand = [h for h in HOLDS if h['layer'] in layers and min_n <= h['n'] <= max_n and h['w'] >= min_w and
            ((s0 <= h['s'] < s1) if start_in else (h['s'] < s1 and h['s'] + h['n'] > s0))]
    cand.sort(key=lambda h: -h['w'])
    out = []
    for h in cand:
        if all(h['s'] >= o['s'] + o['n'] or o['s'] >= h['s'] + h['n'] for o in out):
            out.append(h)
    return sorted(out, key=lambda h: h['s'])


def pitch_at(step, layers=('bass', 'mid', 'lead'), reach=1):
    """The midi pitch of the strongest note starting on (or just next to) `step` in these layers, or None."""
    best = None
    for d in range(0, reach + 1):
        for s in ({step} if d == 0 else {step - d, step + d}):
            for n in _NOTE_AT.get(s, ()):
                if n['layer'] in layers and (best is None or n['w'] > best['w']):
                    best = n
        if best is not None:
            return best['midi']
    for h in HOLDS:
        if h['layer'] in layers and h['s'] <= step < h['s'] + h['n']:
            return h['midi']
    return None


def pitch_rank(steps, layers=('bass', 'mid', 'lead'), reach=1):
    """For every step in `steps` where the song plays a note of these layers: 0..1 = where its pitch sits
    between the lowest and the highest note found for the whole list.  Steps with no note get None."""
    ps = [pitch_at(s, layers, reach) for s in steps]
    known = [p for p in ps if p is not None]
    if not known or max(known) == min(known):
        return [0.5 if p is not None else None for p in ps]
    lo, hi = min(known), max(known)
    return [None if p is None else (p - lo) / (hi - lo) for p in ps]


def show(s0, s1, steps=(), cols=('kick', 'snare', 'clap', 'hat', 'bass', 'mid')):
    """A picture of steps s0..s1 (bars of 16 start at step 1 mod 16): one row per instrument and the chosen steps."""
    lines = []
    for k in cols:
        a = rh.S[k]
        lines.append('%-5s ' % k + ''.join(('#' if a[s] >= 0.9 else ('+' if a[s] >= 0.5 else '.')) +
                                          ('|' if (s - 1) % 16 == 15 else '') for s in range(s0, s1)))
    ch = set(steps)
    lines.append('CHART ' + ''.join(('X' if s in ch else '.') + ('|' if (s - 1) % 16 == 15 else '')
                                    for s in range(s0, s1)))
    return '\n'.join(lines)
