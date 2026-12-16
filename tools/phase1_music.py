"""The song as the phase 1 charts see it: which steps to hit, and where the long notes are.

Everything here comes from the audio itself (offbeat_theme_beats.json: how hard the DRUMS hit on every 16th-note
step, see analyse_offbeat_beats.py; offbeat_theme_music.json: the notes the song plays and the ones that keep
ringing, see analyse_offbeat_theme.py).  Nothing is invented.

  select(s0, s1, ...)    the steps to put an attack on.  ONLY the beat you hear: the pulse of the track (every 4th
                         sixteenth) and the big drum hits between the pulses (the heavy kicks).  Never a synth note,
                         never a hi-hat, never a quiet sixteenth.  The strongest first, spread over the beats so the
                         chart follows the groove; `per_beat` says how busy (1 = one hit per beat, 1.5 = more),
                         rests stay rests
  long_notes(s0, s1)     the LONG notes: a note that rings for 3 seconds or more.  Hold arrows, long piano tiles
                         and sliders exist ONLY on these (a hold on a short note would make no sense)
  holds(s0, s1, ...)     any sustained notes, by length (the long_notes are the ones the charts use)
  pitch_rank(step, ...)  where the note on a step sits between the lowest and the highest note of a stretch
                         (0 = lowest, 1 = highest): lanes / columns / heights follow the melody with this
  show(s0, s1, steps)    a text picture of the beat with the chosen steps marked (for checking a chart)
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

_B = json.load(open(os.path.join(HERE, 'offbeat_theme_beats.json')))
REL = np.array(_B['rel'])            # how hard the drums hit on a step, 1.0 = an ordinary beat of that passage
KICK = np.array(_B['kick'])          # the kick drum alone
ACCENTS = set(_B['accents'])         # the big hits between the pulses (heavy kicks, cracks louder than the beat)

# the old instrument weights (the hit lists of the first charts); kept for the picture drawn by show()
WEIGHTS = dict(kick=1.0, snare=0.85, clap=0.8, hat=0.45, bass=0.9, mid=0.7)

# a note has to ring this many steps (3.0 s) to be a LONG note: only those get a hold arrow / long tile / slider
LONG_MIN_N = 21
LONG_MIN_W = 0.6

# the hits the builders ask for right now (keyword arguments of select()); None = the old drum-only rhythm
ACTIVE = None


def use(**kw):
    """Switch on the hit selection for the pattern that is being built (use() with nothing switches it off)."""
    global ACTIVE
    ACTIVE = dict(kw) if kw else None


_NOTE_AT = {}
for _n in NOTES:
    _NOTE_AT.setdefault(_n['s'], []).append(_n)


def is_pulse(s):
    return (s - 1) % 4 == 0


def hit_score(s, who=None, pulse=None):
    """How big a hit the song makes on step s: 0 = nothing worth an attack, ~0.85 = an ordinary beat of the
    track, up to 1.0 = a heavy kick / crack.  Only the pulse and the big drum hits count; a step with a synth
    note, a hi-hat or a quiet sixteenth scores 0."""
    if not (0 <= s < N):
        return 0.0
    sc = 0.0
    if is_pulse(s):
        sc = 0.30 + 0.55 * min(1.0, float(REL[s]) / 1.2)
    if s in ACCENTS:
        big = max(min(1.0, float(KICK[s]) / 6.0), min(1.0, (float(REL[s]) - 1.0) / 1.5))
        sc = max(sc, 0.62 + 0.38 * big)
    return sc


def select(s0, s1, per_beat=1.0, floor=0.5, gap=2, hi=0.95, extra=1, who=None, pulse=None, keep=()):
    """The steps s0 <= s < s1 an attack goes on, in time order.

    per_beat   attacks per beat on average (a beat = 4 steps).  The strongest steps win; a beat with only a
               rest in it stays empty (nothing below `floor`)
    gap        no two attacks closer than this many steps
    hi         a step at least this strong is kept even above the quota (an accent you must not miss), at
               most `extra` per beat
    keep       steps that are in no matter what
    """
    sc = {s: hit_score(s) for s in range(s0, s1)}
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


def long_notes(s0, s1, layers=('bass', 'mid', 'lead'), min_n=LONG_MIN_N, max_n=60, start_in=True):
    """The LONG notes (3 s or more, clearly audible) that start in [s0, s1): the only places a hold belongs.
    The head of a hold is an attack like any other, so it goes on the beat: a note that starts within two
    steps of a pulse is taken to start ON that pulse (the ear cannot tell a sustained bass note's start from
    the beat a 16th away), and it still ends where the note ends."""
    out = []
    for h in holds(s0 - 2, s1 + 2, layers, min_n=min_n, max_n=max_n, min_w=LONG_MIN_W, start_in=start_in):
        end = h['s'] + h['n']
        head = min((p for p in range(h['s'] - 2, h['s'] + 3) if is_pulse(p)), key=lambda p: (abs(p - h['s']), p))
        g = dict(h, s=head, n=end - head)
        if s0 <= g['s'] < s1:
            out.append(g)
    return out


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


def show(s0, s1, steps=(), cols=None):
    """A picture of steps s0..s1 (bars of 16 start at step 1 mod 16): the pulse, the big hits (kick / accents)
    and the chosen steps."""
    lines = []
    lines.append('PULSE ' + ''.join(('o' if is_pulse(s) else '.') + ('|' if (s - 1) % 16 == 15 else '')
                                    for s in range(s0, s1)))
    lines.append('BIG   ' + ''.join(('#' if s in ACCENTS else '.') + ('|' if (s - 1) % 16 == 15 else '')
                                    for s in range(s0, s1)))
    ch = set(steps)
    lines.append('CHART ' + ''.join(('X' if s in ch else '.') + ('|' if (s - 1) % 16 == 15 else '')
                                    for s in range(s0, s1)))
    return '\n'.join(lines)
