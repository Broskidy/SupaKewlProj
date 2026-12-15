"""The drums of 'Offbeat Theme', step by step, for the phase 1 generator.

offbeat_theme_drums.json holds, for every 16th-note step of the song (the same steps as
offbeat_theme_beatmap.json), how hard each part of the sound hits on that step
(1.0 = as hard as the song's 95th-percentile hit in that band).  The generator picks
the steps its attacks land on from here, so the attacks follow what is actually played
and not only a metronome.

What the numbers say about this song (measured from the audio):
  * the snare / clap / hat accent sits on step 1 of every 4 (1, 5, 9 ... counted from the
    start of a phrase at step 16), the next strongest accent on step 3;
  * the kick plays a 3-3-2 pattern around it (steps 0, 3, 6, 8, 11, 14 of each 16);
  * so 'on the beat' for this track is the odd steps, and the generator gives those a
    small bonus whenever two candidate steps are equally strong.
"""
import json, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
_D = json.load(open(os.path.join(HERE, 'offbeat_theme_drums.json')))
INST = ('kick', 'snare', 'clap', 'hat', 'bass', 'mid')
S = {k: np.array(_D[k], dtype=float) for k in INST}
N = len(S['kick'])

DRUMS = ('kick', 'snare')
LOW = ('kick', 'snare', 'bass')
ALL = INST


def strength(step, who=DRUMS):
    return float(max(S[w][step] for w in who))


def bonus(step):
    """Tie-breaker towards the track's own pulse (phrase-relative step 1 > 3 > 2 > 0)."""
    return {1: 0.30, 3: 0.18, 2: 0.06, 0: 0.0}[(step - 16) % 4]


def top(s0, s1, n, who=DRUMS, min_gap=2, floor=0.0):
    """The n strongest hits among steps s0 <= step < s1, no two closer than min_gap steps,
    returned in time order.  (Fewer if there are not enough hits above `floor`.)"""
    cand = sorted(range(s0, s1), key=lambda s: -(strength(s, who) + bonus(s)))
    out = []
    for s in cand:
        if len(out) >= n:
            break
        if strength(s, who) < floor:
            continue
        if all(abs(s - o) >= min_gap for o in out):
            out.append(s)
    return sorted(out)


def per_bar(s0, s1, n, who=DRUMS, min_gap=2, floor=0.0, bar=16):
    """top() applied to each 16-step bar separately, so a quiet bar still gets its hits."""
    out = []
    s = s0
    while s < s1:
        e = min(s + bar, s1)
        out += top(s, e, n, who, min_gap, floor)
        s = e
    return out


def on_hit_fraction(steps, who=INST, floor=0.5):
    """What share of the steps carry a hit of at least `floor` in any of the instruments."""
    if not steps:
        return 1.0
    return sum(1 for s in steps if strength(s, who) >= floor) / len(steps)


def pulse(s0, s1):
    """The track's own beat: step 1 of every 4 (counted from the phrase start at 16)."""
    return [s for s in range(s0, s1) if (s - 16) % 4 == 1]


def rhythm(s0, s1, level=2, who=LOW, min_gap=2):
    """A playable rhythm that follows the song: the pulse, plus the other hits that the kick /
    snare / bass really play (stronger than `th`), thinned so that no two are closer than
    min_gap steps.  level 1 = pulse only, 2 = + very strong hits, 3 = + strong, 4 = + clear ones,
    5 = only the clear hits (no forced pulse).  A pulse step on which nothing at all is played is left out."""
    th = {1: 9.9, 2: 1.0, 3: 0.75, 4: 0.55, 5: 0.55}[level]
    # the pulse, except where the song plays nothing on it (level 5 = no forced pulse: only real hits)
    keep = [] if level >= 5 else [s for s in pulse(s0, s1) if strength(s, INST) >= 0.5]
    extra = sorted((s for s in range(s0, s1) if s not in keep and strength(s, who) >= th),
                   key=lambda s: -strength(s, who))
    for s in extra:
        if all(abs(s - o) >= min_gap for o in keep):
            keep.append(s)
    return sorted(keep)


def kind_of(step):
    """'kick' or 'snare', whichever hits harder on this step (for mapping hits to sides)."""
    return 'kick' if S['kick'][step] >= S['snare'][step] else 'snare'
