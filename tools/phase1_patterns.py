"""Arrow patterns for phase 1: walls with moving gaps (combs, slams, slashes, chevrons) and
pinwheels.  Every pattern is built event by event: for each hit the first choice for which the
fairness proof ('start anywhere, still a way through') holds is kept, otherwise the next choice is
tried, and if none works the hit is left out.  So what comes out is as hard as the choices ask for
and never impossible.
"""
import math
import numpy as np
from phase1_core import *

SIZE = ARROW
MARGIN = 0.06


# ------------------------------------------------------------------------------ timing helpers
def first_step(t):
    s = 0
    while T(s) < t:
        s += 1
    return s


def last_step(t):
    s = first_step(t)
    return s if T(s) <= t else s - 1


def wall_window(arena, axis, speed, t_apply, t_end, spread=0.0):
    """Earliest and latest time (seconds) a wall of this kind may cross the middle of the arena so
    that none of its arrows is on screen before the arena has appeared, or after the next cut."""
    cx, cy, w, h = arena
    half = (w if axis == 'h' else h) / 2 + SIZE / 2 + MARGIN
    return t_apply + 0.30 + half / speed + spread, t_end - 0.04 - half / speed - spread


def events_between(t_lo, t_hi, level, who=rh.LOW, min_gap=2):
    """The steps a pattern puts attacks on.  With a music spec switched on (phase1_music.use) these are the song's
    own hits from all instruments; without one, the old drum-only rhythm."""
    s0, s1 = first_step(t_lo), last_step(t_hi)
    import phase1_music as pm
    if pm.ACTIVE is not None:
        return pm.select(s0, s1 + 1, **pm.ACTIVE)
    return rh.rhythm(s0, s1 + 1, level, who, min_gap)


# ------------------------------------------------------------------------------ lanes and gaps
def lanes_for(arena, axis, n, pitch):
    """Lane coordinates (rows: y, columns: x) centred on the arena."""
    cx, cy, w, h = arena
    c = cy if axis == 'h' else cx
    return [round(c + (i - (n - 1) / 2) * pitch, 4) for i in range(n)]


def contour(kind, n, count, seed=0, **kw):
    """The gap lane for each of `count` walls."""
    rng = np.random.default_rng(seed)
    if kind == 'stair':       # up the lanes and back down again
        period = max(1, 2 * n - 2)
        return [(i % period) if (i % period) < n else period - (i % period) for i in range(count)]
    if kind == 'pendulum':
        return [(0 if i % 2 == 0 else n - 1) for i in range(count)]
    if kind == 'zigzag':
        a, b = kw.get('a', 1), kw.get('b', n - 2)
        return [(a if i % 2 == 0 else b) for i in range(count)]
    if kind == 'jump3':       # far, near, far, near...
        out, g = [], n // 2
        for i in range(count):
            g = (g + (n // 2 + 1)) % n if i % 2 == 0 else (g + 1) % n
            out.append(g)
        return out
    if kind == 'random':
        out, g = [], n // 2
        for i in range(count):
            choices = [c for c in range(n) if abs(c - g) >= max(1, n // 3)]
            g = int(rng.choice(choices)) if choices else int(rng.integers(n))
            out.append(g)
        return out
    raise ValueError(kind)


def wall_adder(seg, axis, lanes, tb, gaps, speed, sign, name, shape='flat', delta=0.0):
    """Returns a function that adds one wall (an arrow in every lane except `gaps`)."""
    cx, cy, w, h = seg.arena
    half = (w if axis == 'h' else h) / 2 + 1.6

    def go():
        g0 = min(gaps) if gaps else 0
        n = len(lanes)
        for i, c in enumerate(lanes):
            if i in gaps:
                continue
            if axis == 'h':
                p0, p1 = (cx - sign * half, c), (cx + sign * half, c)
            else:
                p0, p1 = (c, cy - sign * half), (c, cy + sign * half)
            off = 0.0
            if shape == 'slash':
                off = (i - (n - 1) / 2) * delta
            elif shape == 'chevron':
                off = abs(i - g0) * delta
            add_arrow(seg, '%s %d' % (name, i), tb + off, p0, p1, speed)
    return go


def incremental(seg, t0, events, tail, verbose=False):
    """events = [(step, [adder, adder, ...])].  Returns [(step, index of the adder kept)]."""
    kept = []
    for step, adders in events:
        done = False
        for k, adder in enumerate(adders):
            n0 = len(seg.arrows)
            adder()
            r = check_arrows(seg, t0, T(step) + tail, verbose=False)
            if r['ok']:
                kept.append((step, k))
                done = True
                break
            del seg.arrows[n0:]
            del seg.attacks[n0:]
        if not done and verbose:
            print('    dropped hit at step', step)
    return kept


def build_walls(seg, t_apply, t_end, axis, n, pitch, speed, level, gap_kind, name, sign=1,
                sign_fn=None, width=1, shape='flat', delta=0.0, who=rh.LOW, min_gap=2, seed=0,
                first_extra=0.0, verbose=False, **ckw):
    """A pattern of walls on the song's hits.  sign_fn(step, i) may choose the direction per wall."""
    lanes = lanes_for(seg.arena, axis, n, pitch)
    spread = abs(delta) * n / 2 if shape in ('slash', 'chevron') else 0.0
    lo, hi = wall_window(seg.arena, axis, speed, t_apply, t_end, spread)
    steps = events_between(lo + first_extra, hi, level, who, min_gap)
    gaps = contour(gap_kind, n - width + 1, len(steps), seed, **ckw)
    events = []
    for i, s in enumerate(steps):
        sg = sign_fn(s, i) if sign_fn else sign
        base = min(gaps[i], n - width)
        order = [base]
        for d in range(1, n):
            for c in (base - d, base + d):
                if 0 <= c <= n - width and c not in order:
                    order.append(c)
        adders = [wall_adder(seg, axis, lanes, T(s), set(range(g, g + width)), speed, sg,
                             '%s %d' % (name, s), shape, delta) for g in order]
        events.append((s, adders))
    cx, cy, w, h = seg.arena
    tail = (w if axis == 'h' else h) / 2 / speed + 0.9 + spread
    kept = incremental(seg, t_apply, events, tail, verbose)
    seg.extra['kept'] = kept
    seg.extra['wanted'] = len(steps)
    seg.hits = [T(s) for s, _ in kept]
    return kept


# ------------------------------------------------------------------------------ pinwheel
def spokes_adder(seg, tb, phi, n_sp, speed, name, offset=0.0, rotate_arrows=True):
    """n_sp arrows that fly through the arena's middle, evenly spread round the circle, the first
    pointing at angle phi (degrees).  offset > 0 shifts every spoke sideways (a swirl)."""
    cx, cy, w, h = seg.arena
    R = math.hypot(w / 2, h / 2) + 1.6

    def go():
        for k in range(n_sp):
            th = math.radians(phi + 360.0 * k / n_sp)
            ux, uy = math.cos(th), math.sin(th)
            vx, vy = -uy, ux
            c0 = (cx + vx * offset, cy + vy * offset)
            p0 = (c0[0] - ux * R, c0[1] - uy * R)
            p1 = (c0[0] + ux * R, c0[1] + uy * R)
            add_arrow(seg, '%s %d' % (name, k), tb, p0, p1, speed, pc=c0, rotate=rotate_arrows)
    return go


def build_pinwheel(seg, t_apply, t_end, n_sp, speed, level, name, turns=(1, -1, 0.5, -0.5, 0.25, -0.25),
                   offset=0.0, who=rh.LOW, min_gap=2, phi0=0.0, first_extra=0.0, verbose=False):
    cx, cy, w, h = seg.arena
    R = math.hypot(w / 2, h / 2) + 1.6
    t_in = R / speed                      # time from the rim to the middle
    lo = t_apply + 0.30 + t_in * 0.35 + first_extra
    hi = t_end - 0.04 - t_in * 0.75
    steps = events_between(lo, hi, level, who, min_gap)
    spacing = 360.0 / n_sp
    events, phi = [], phi0
    for i, s in enumerate(steps):
        adders = []
        for tn in turns:
            adders.append(spokes_adder(seg, T(s), phi + tn * spacing, n_sp, speed, '%s %d' % (name, s), offset))
        events.append((s, adders))
    tail = t_in * 0.85 + 0.2
    kept = []
    for step, adders in events:
        done = False
        for k, adder in enumerate(adders):
            n0 = len(seg.arrows)
            adder()
            r = check_arrows(seg, t_apply, T(step) + tail, verbose=False)
            if r['ok']:
                phi = phi + turns[k] * spacing
                kept.append((step, k))
                done = True
                break
            del seg.arrows[n0:]
            del seg.attacks[n0:]
        if not done and verbose:
            print('    dropped hit at step', step)
    seg.extra['kept'] = kept
    seg.extra['wanted'] = len(steps)
    seg.hits = [T(s) for s, _ in kept]
    return kept


# ------------------------------------------------------------------------------ rotating walls
def rot_wall_adder(seg, alpha, lanes, tb, gaps, speed, name, flip=False):
    """A wall of arrows flying along the direction `alpha` (degrees), in lanes spread sideways of that
    direction, one lane left open.  Every arrow crosses the line through the middle at tb."""
    cx, cy, w, h = seg.arena
    H = math.hypot(w / 2, h / 2) + 1.6
    th = math.radians(alpha + (180.0 if flip else 0.0))
    ux, uy = math.cos(th), math.sin(th)
    vx, vy = -uy, ux

    def go():
        for i, c in enumerate(lanes):
            if i in gaps:
                continue
            q = (cx + vx * c, cy + vy * c)
            p0 = (q[0] - ux * H, q[1] - uy * H)
            p1 = (q[0] + ux * H, q[1] + uy * H)
            add_arrow(seg, '%s %d' % (name, i), tb, p0, p1, speed, pc=q, rotate=True)
    return go


def build_rot_walls(seg, t_apply, t_end, n, pitch, speed, level, name, alpha0=0.0, turns=(30, -30, 60, -60, 15, -15),
                    width=1, gap_kind='stair', flip_fn=None, who=rh.LOW, min_gap=2, seed=0, verbose=False):
    """Walls whose direction turns from hit to hit (a windmill).  `turns` = the turn from one wall to
    the next, in order of preference; the first one for which the whole pattern is still possible wins."""
    cx, cy, w, h = seg.arena
    half = math.hypot(w / 2, h / 2) + SIZE / 2 + MARGIN
    lo = t_apply + 0.30 + half / speed
    hi = t_end - 0.04 - half / speed
    steps = events_between(lo, hi, level, who, min_gap)
    lanes = [round((i - (n - 1) / 2) * pitch, 4) for i in range(n)]
    gaps_seq = contour(gap_kind, n - width + 1, len(steps), seed)
    alpha = alpha0
    kept = []
    tail = half / speed + 0.2
    for i, s in enumerate(steps):
        flip = flip_fn(s, i) if flip_fn else False
        base = min(gaps_seq[i], n - width)
        done = False
        for tn in turns:
            order = [base] + [c for d in range(1, n) for c in (base - d, base + d) if 0 <= c <= n - width]
            for g in order[:4]:
                n0 = len(seg.arrows)
                rot_wall_adder(seg, alpha + tn, lanes, T(s), set(range(g, g + width)), speed, '%s %d' % (name, s), flip)()
                r = check_arrows(seg, t_apply, T(s) + tail, verbose=False)
                if r['ok']:
                    alpha += tn
                    kept.append((s, 0))
                    done = True
                    break
                del seg.arrows[n0:]
                del seg.attacks[n0:]
            if done:
                break
        if not done and verbose:
            print('    dropped hit at step', s)
    seg.extra['kept'] = kept
    seg.extra['wanted'] = len(steps)
    seg.hits = [T(s) for s, _ in kept]
    return kept
