"""Osu-style orb patterns for phase 1.

What an osu! map does, and what this module copies:
  * distance snapping: the further apart two circles are, the more time there is between them
    (here: as far as a player of the proof speed can still get, never closer than the circles are wide),
  * circles never lie on top of each other while they are on screen together,
  * a pattern is a SHAPE you can see and follow: streams that sweep across the field and bounce off
    its edges, zig-zags, triangles / squares / stars, spirals, big back-and-forth jumps - not a pile
    of circles in the middle.
The song decides WHEN (the real kick / snare hits); the shape decides WHERE.
"""
import math
import numpy as np
from phase1_core import *
from phase1_orbs import orb_area, kind_colour
from phase1_patterns import events_between

MIN_SEP = 2.2          # centres of two circles that are on screen together are at least this far apart
SHOW_AFTER = 0.40      # a circle stays on screen this long after it lands
ORB_BUILD_R = ck.ORB_BUILD_R


def reach(dt, v):
    return v * dt + 2 * ORB_BUILD_R


def _wrap(a):
    return (a + 180.0) % 360.0 - 180.0


# ------------------------------------------------------------------------------ the shapes
# A rule is (first_position, first_heading, next_heading(i, prev, heading, dt)) -> heading in degrees.
def make_rule(kind, arena, seed=0, **kw):
    rng = np.random.default_rng(seed)
    cx, cy, w, h = arena
    ox, oy = orb_area(arena)

    if kind == 'flow':                      # a smooth stream that curves a little now and then
        turns = kw.get('turns', (-35, -20, -10, 0, 0, 10, 20, 35))
        state = {'t': 0.0}

        def nxt(i, prev, hd, dt):
            state['t'] = 0.7 * state['t'] + 0.3 * float(rng.choice(turns))
            return hd + state['t'] * 0.5 + float(rng.choice(turns)) * 0.5
        return (cx - ox * 0.8, cy + oy * 0.5), -20.0, nxt

    if kind == 'zigzag':                    # left-right-left-right along a slowly turning line
        th = kw.get('angle', 62.0)
        base = {'h': kw.get('base', 0.0)}

        def nxt(i, prev, hd, dt):
            base['h'] += kw.get('drift', 6.0)
            return base['h'] + (th if i % 2 == 0 else -th)
        return (cx - ox * 0.85, cy), th, nxt

    if kind == 'poly':                      # triangles, squares, pentagons ... that turn a little each lap
        n = kw.get('n', 3)
        extra = kw.get('precess', 18.0)

        def nxt(i, prev, hd, dt):
            turn = 360.0 / n
            if i % n == 0:
                turn += extra
            return hd + turn * kw.get('dir', 1)
        return (cx - ox * 0.5, cy - oy * 0.4), 60.0, nxt

    if kind == 'star':                      # a five-pointed star in one go, over and over
        def nxt(i, prev, hd, dt):
            return hd + 144.0 * kw.get('dir', 1) + (12.0 if i % 5 == 0 else 0.0)
        return (cx, cy + oy * 0.7), -54.0, nxt

    if kind == 'spiral':                    # a circle that keeps drifting
        th = kw.get('angle', 52.0)

        def nxt(i, prev, hd, dt):
            return hd + th * kw.get('dir', 1)
        return (cx, cy - oy * 0.6), 0.0, nxt

    if kind == 'jumps':                     # back and forth across the whole field
        side = {'s': -1}

        def nxt(i, prev, hd, dt):
            side['s'] = 1 if prev[0] < cx else -1
            tx = cx + side['s'] * ox * rng.uniform(0.55, 1.0)
            ty = cy + rng.uniform(-oy, oy)
            return math.degrees(math.atan2(ty - prev[1], tx - prev[0]))
        return (cx - ox * 0.7, cy + oy * 0.3), 0.0, nxt

    if kind == 'bounce':                    # one straight line that bounces off the edges
        ang = kw.get('angle', 24.0)

        def nxt(i, prev, hd, dt):
            return hd
        return (cx - ox * 0.9, cy - oy * 0.8), ang, nxt

    raise ValueError(kind)


# ------------------------------------------------------------------------------ placing
def osu_chain(seg, name, events, rule, t0, lead=1.0, v=None, slack=0.22, smin=2.25, smax=4.2, verbose=False):
    """events = [(step, kind, colour)].  Places one orb per event along the shape, as far from the
    last one as `snap` x (what a player of speed v can still reach), never closer than smin or
    further than smax, never overlapping another orb that is on screen with it, always inside the
    field - and only where the reachability proof (start anywhere) still holds."""
    v = ck.cur_v() if v is None else v
    cx, cy, w, h = seg.arena
    ox, oy = orb_area(seg.arena)
    rect = arena_rect_of(seg.arena)
    chain = ck.OrbForward(rect, t0, v)
    p0, hd, nxt = rule
    placed = []                 # (tb, x, y)
    prev, prev_tb = None, None
    out = []

    def alive(tb):
        return [(x, y) for (tbj, x, y) in placed if abs(tb - tbj) < lead + SHOW_AFTER]

    for i, (s, tag, colour) in enumerate(events):
        tb = T(s)
        if prev is None:
            # the first circle must be one a player can reach from ANY start spot in time: the shape's
            # starting point, pulled in towards the middle of the field as far as that takes
            spots = [(cx + f * (min(max(p0[0], cx - ox), cx + ox) - cx), cy + f * (min(max(p0[1], cy - oy), cy + oy) - cy), hd)
                     for f in (1.0, 0.85, 0.7, 0.55, 0.4, 0.25, 0.1, 0.0)]
        else:
            dt = tb - prev_tb
            # distance snapping: what the player covers in the time between the two beats (plus the little
            # play there is inside a circle) - a stream that is kept up for long cannot ask for more
            d = min(smax, max(smin, v * dt + slack))
            want = nxt(i, prev, hd, dt)
            spots = []
            for dd in (1.0, 0.94, 0.88, 0.82, 0.76, 0.7):
                ddist = max(smin, d * dd)
                for off in (0, 12, -12, 25, -25, 40, -40, 60, -60, 85, -85, 110, -110, 140, -140, 180):
                    a = want + off
                    px, py = prev[0] + ddist * math.cos(math.radians(a)), prev[1] + ddist * math.sin(math.radians(a))
                    # off the field: bounce (mirror the heading) before trying the other turns
                    if abs(px - cx) > ox + 1e-9 or abs(py - cy) > oy + 1e-9:
                        bx, by = math.cos(math.radians(a)), math.sin(math.radians(a))
                        if abs(px - cx) > ox:
                            bx = -bx
                        if abs(py - cy) > oy:
                            by = -by
                        a = math.degrees(math.atan2(by, bx))
                        px, py = prev[0] + ddist * bx, prev[1] + ddist * by
                        if abs(px - cx) > ox + 1e-9 or abs(py - cy) > oy + 1e-9:
                            continue
                    spots.append((px, py, a))
        spot = None
        for sp in spots:
            x, y = round(sp[0], 3), round(sp[1], 3)
            if any(math.hypot(x - ax, y - ay) < MIN_SEP for ax, ay in alive(tb)):
                continue
            F = chain.probe(tb, x, y)
            if F is None:
                continue
            chain.commit(tb, F)
            spot = (x, y, sp[2] if len(sp) > 2 else hd)
            break
        if spot is None:
            if verbose:
                print('    orb %d (step %d) cannot be placed - skipped' % (i, s))
            continue                  # a hit the player could not reach in time stays a rest; the next one is tried
        x, y, a = spot
        add_orb(seg, '%s %d' % (name, s), tb, x, y, lead, colour)
        placed.append((tb, x, y))
        out.append((s, tag, colour))
        prev, prev_tb, hd = (x, y), tb, a
    return out


def build_osu(seg, t_apply, t_end, shape, name, level=4, who=None, min_gap=4, lead=1.0, slack=0.22, seed=0,
              smin=2.25, smax=4.2, kind_colours=True, **shape_kw):
    """One osu pattern: the song's hits (level / who / min_gap as for the other patterns) laid out as `shape`."""
    cx, cy, w, h = seg.arena
    far = math.hypot(w / 2, h / 2)
    v = ck.cur_v()
    lo = t_apply + max(0.30 + lead, (far - ORB_BUILD_R) / v + 0.1)
    hi = t_end - 0.45
    steps = events_between(lo, hi, level, who or rh.LOW, min_gap)
    events = [(s, rh.kind_of(s), kind_colour(s) if kind_colours else GREEN) for s in steps]
    rule = make_rule(shape, seg.arena, seed, **shape_kw)
    kept = osu_chain(seg, name, events, rule, t_apply, lead, v, slack, smin, smax)
    seg.extra['kept'] = [(s, 0) for s, _, _ in kept]
    seg.extra['wanted'] = len(steps)
    return kept
