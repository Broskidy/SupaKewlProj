"""Orb (osu circle) and DDR lane patterns for phase 1."""
import math
import numpy as np
from phase1_core import *

# playing area for orb centres (the orb must be inside the arena with the player's margin)
OX, OY = 5.0, 2.9


def reach(dt, v=None):
    """Furthest apart two orbs' centres can be so that a player of speed v, standing on the edge of
    the first (where it must be to get there in time), can still reach the second: the player only has
    to be within the orb radius of each centre."""
    v = ck.cur_v() if v is None else v
    return v * dt + 2 * ck.ORB_BUILD_R


def clip_to_arena(x, y, ox=OX, oy=OY):
    return min(max(x, -ox), ox), min(max(y, -oy), oy)


def step_towards(p, q, d):
    """The point d away from p in the direction of q (or q if it is nearer)."""
    dx, dy = q[0] - p[0], q[1] - p[1]
    L = math.hypot(dx, dy)
    if L <= d or L < 1e-9:
        return q
    return (p[0] + dx / L * d, p[1] + dy / L * d)


def orb_area(arena):
    """Where orb centres may go in this arena (half widths)."""
    cx, cy, w, h = arena
    return w / 2 - 0.9, h / 2 - 0.8


def orb_chain(seg, name, events, chooser, t0, lead=0.9, v=None, hard=1.0):
    """events = [(step, tag[, colour])].  chooser(i, prev_xy, step, tag) -> the spot the pattern wants
    next.  Each orb is put as far along the way to that spot as the proof still allows (so the pattern
    is as hard as it can be without becoming impossible), never further than `hard` x the greatest jump
    a player of speed v could make.  The proof starts at t0 with the player anywhere (the four corners
    of the arena are checked, which covers every spot).  Returns [(tb, x, y, tag)]."""
    v = ck.cur_v() if v is None else v
    out = []
    cx, cy, w, h = seg.arena
    ox, oy = orb_area(seg.arena)
    rect = arena_rect_of(seg.arena)
    chain = ck.OrbForward(rect, t0, v)
    prev, prev_t = (cx, cy), None

    def clip(p):
        return (min(max(p[0], cx - ox), cx + ox), min(max(p[1], cy - oy), cy + oy))

    for i, (s, tag, *rest) in enumerate(events):
        tb = T(s)
        color = rest[0] if rest else GREEN
        want = clip(chooser(i, prev, s, tag))
        full = math.hypot(want[0] - prev[0], want[1] - prev[1])
        top = full if prev_t is None else min(full, hard * reach(tb - prev_t, v))
        placed = None
        for f in (1.0, 0.92, 0.84, 0.76, 0.68, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1, 0.0):
            pos = clip(step_towards(prev, want, top * f))
            pos = (round(pos[0], 3), round(pos[1], 3))
            F = chain.probe(tb, pos[0], pos[1])
            if F is not None:
                chain.commit(tb, F)
                placed = pos
                break
        if placed is None:
            raise RuntimeError('orb %d at step %d cannot be placed' % (i, s))
        add_orb(seg, '%s %d' % (name, s), tb, placed[0], placed[1], lead, color)
        out.append((tb, placed[0], placed[1], tag))
        prev, prev_t = placed, tb
    return out


# ---- where the pattern wants the next orb
def ch_zig(arena, seed=0):
    ox, oy = orb_area(arena)
    cx, cy = arena[0], arena[1]
    pts = [(-ox, oy), (ox, -oy), (ox, oy), (-ox, -oy)]
    return lambda i, prev, s, tag: (cx + pts[i % 4][0], cy + pts[i % 4][1])


def ch_pendulum(arena):
    ox, oy = orb_area(arena)
    cx, cy = arena[0], arena[1]
    return lambda i, prev, s, tag: (cx + (-ox if i % 2 == 0 else ox), cy + (oy if (i // 2) % 2 == 0 else -oy))


def ch_orbit(arena, dtheta=70.0, phase=0.0):
    ox, oy = orb_area(arena)
    cx, cy = arena[0], arena[1]
    return lambda i, prev, s, tag: (cx + ox * math.cos(math.radians(phase + i * dtheta)),
                                    cy + oy * math.sin(math.radians(phase + i * dtheta)))


def ch_fig8(arena, dtheta=55.0):
    ox, oy = orb_area(arena)
    cx, cy = arena[0], arena[1]
    return lambda i, prev, s, tag: (cx + ox * math.sin(math.radians(i * dtheta)),
                                    cy + oy * math.sin(math.radians(2 * i * dtheta)))


def ch_random(arena, seed=0, far=0.5):
    ox, oy = orb_area(arena)
    cx, cy = arena[0], arena[1]
    rng = np.random.default_rng(seed)

    def f(i, prev, s, tag):
        best = None
        for _ in range(12):
            p = (cx + rng.uniform(-ox, ox), cy + rng.uniform(-oy, oy))
            d = math.hypot(p[0] - prev[0], p[1] - prev[1])
            if best is None or d > best[0]:
                best = (d, p)
            if d >= far * math.hypot(2 * ox, 2 * oy):
                return p
        return best[1]
    return f


def kind_colour(step):
    """Green for a kick, yellow for a snare: the colour tells which drum the orb belongs to."""
    return GREEN if rh.kind_of(step) == 'kick' else YELLOW


# ----------------------------------------------------------------------------- DDR
DDR_ARENA = (0.0, 1.0, 6.0, 9.0)
DDR_PITCH, DDR_SIZE, DDR_INSET = 1.45, 1.4, 0.85
DDR_TOP = DDR_ARENA[1] + DDR_ARENA[3] / 2          # 5.5
DDR_BOTTOM = DDR_ARENA[1] - DDR_ARENA[3] / 2       # -3.5
FACING = [2, 3, 1, 4]            # OffbeatArrowFacing for lanes left, down, up, right: Left=2 Down=3 Up=1 Right=4


def ddr_x(lane):
    return DDR_ARENA[0] + (lane - 1.5) * DDR_PITCH


def add_ddr(seg, name, tb, lane, speed, hold=0.0):
    x = ddr_x(lane)
    y0 = DDR_BOTTOM - 0.2
    y1 = DDR_TOP - DDR_INSET
    return add_arrow(seg, name, tb, (x, y0), (x, y1), speed, pc=(x, y1), facing=FACING[lane],
                     size=DDR_SIZE, ddr=lane + 1, hold=hold, hr=DDR_SIZE / 2 + 0.28,
                     box=(x - 1, x + 1, DDR_BOTTOM, DDR_TOP))


def build_orbs(seg, t_apply, t_end, level, chooser, name, who=None, min_gap=2, lead=0.9, hard=1.0,
               colour=None):
    from phase1_patterns import events_between
    cx, cy, w, h = seg.arena
    far = math.hypot(w / 2, h / 2)
    lo = t_apply + max(0.30 + lead, (far - ck.ORB_BUILD_R) / ck.cur_v() + 0.1)
    hi = t_end - 0.45
    steps = events_between(lo, hi, level, who or rh.LOW, min_gap)
    events = [(s, rh.kind_of(s), colour or kind_colour(s)) for s in steps]
    out = orb_chain(seg, name, events, chooser, t_apply, lead, ck.cur_v(), hard)
    seg.extra['kept'] = [(s, 0) for s in steps]
    seg.extra['wanted'] = len(steps)
    return out
