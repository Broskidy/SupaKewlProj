"""Arrow patterns for phase 1.  Each one is a choreography (what the gaps do, beat by beat) and a
builder that keeps a wall only if the proof still finds a way through with it."""
import math
import numpy as np
from phase1_core import *


def wall_arrows(seg, axis, lanes, tb, gaps, speed, sign, name, shape='flat', delta=0.0):
    """One wall: an arrow in every lane except those in `gaps`.  axis 'h' = flies along x (rows),
    'v' = flies along y (columns).  sign +1 = towards +x / +y.
    shape: 'flat' all together; 'slash' lane i is `delta` seconds later than lane i-1 (a diagonal
    front sweeping across); 'chevron' the further a lane is from the gap, the later it comes (a V)."""
    ext = 7.2 if axis == 'h' else 4.4
    made = []
    g0 = min(gaps) if gaps else 0
    for i, c in enumerate(lanes):
        if i in gaps:
            continue
        a = -ext * sign
        b = ext * sign
        p0, p1 = ((a, c), (b, c)) if axis == 'h' else ((c, a), (c, b))
        off = 0.0
        if shape == 'slash':
            off = (i - len(lanes) / 2) * delta
        elif shape == 'chevron':
            off = abs(i - g0) * delta
        made.append(add_arrow(seg, '%s %d' % (name, i), tb + off, p0, p1, speed))
    return made


def build_walls(seg, axis, lanes, events, speed, name, t_lead=3.5, tail=1.8, reach=None,
                verbose=False):
    """events = list of (step, sign, [preferred gap lanes in order of preference], width).
    For each event the first gap choice for which the whole pattern so far is still winnable is kept;
    if there is none the event is dropped.  Returns the list of kept (step, sign, gaps)."""
    kept = []
    t_first = T(events[0][0])
    n = len(lanes)
    for ev in events:
        s, sign, prefs, width = ev[:4]
        shape, delta = (ev[4], ev[5]) if len(ev) > 4 else ('flat', 0.0)
        tb = T(s)
        order = []
        for p in prefs:
            order.append(p)
        # then the nearest alternatives to the first preference
        base = prefs[0]
        for d in range(1, n):
            for c in (base - d, base + d):
                if 0 <= c < n and c not in order:
                    order.append(c)
        done = None
        for g in order:
            gaps = {g + j for j in range(width)}
            if max(gaps) >= n:
                continue
            n_arr = len(seg.arrows)
            wall_arrows(seg, axis, lanes, tb, gaps, speed, sign, '%s %d' % (name, s), shape, delta)
            r = check_arrows(seg, t_first - t_lead, tb + tail, verbose=False)
            if r['ok']:
                done = g
                kept.append((s, sign, sorted(gaps), g != prefs[0]))
                break
            del seg.arrows[n_arr:]
            del seg.attacks[n_arr:]
        if done is None and verbose:
            print('    dropped wall at step', s)
    return kept


def contour_staircase(n, count, up=True, start=None):
    start = (0 if up else n - 1) if start is None else start
    return [min(max(start + (i if up else -i), 0), n - 1) for i in range(count)]


def contour_pendulum(n, count, phase=0):
    return [(0 if (i + phase) % 2 == 0 else n - 1) for i in range(count)]


def contour_zigzag(n, count, a=1, b=4):
    return [(a if i % 2 == 0 else b) for i in range(count)]


def contour_triangle(n, count, step=1):
    out, g, d = [], 0, 1
    for _ in range(count):
        out.append(g)
        if not 0 <= g + d * step <= n - 1:
            d = -d
        g += d * step
    return out
