#!/usr/bin/env python3
"""Builds the beat-locked battle stage for the Offbeat Theme.

  python3 tools/make_offbeat_stage.py            -> writes the stage asset and prints a fairness report

Everything is placed on the song's 16th-note step grid (tools/offbeat_theme_beatmap.json).
  1 step = 16th note (~0.143 s)   4 steps = 1 beat (~0.57 s)   64 steps = 1 phrase (~9.1 s)
Phrases start on step 16 + 64*m.  Edit PHRASES below to change what each phrase does.

"tb" is the beat time an attack is MEANT to land on: an arrow crosses the middle of
the arena on tb, an orb finishes on tb.

The fairness check simulates a player who is slower than the real one (4 u/s instead of 5)
and whose body is treated as bigger than it is, and confirms there is always a safe route
through every attack and into every orb on time.
"""
import json, os, sys
import numpy as np
from scipy.ndimage import binary_dilation

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 02 - Offbeat Theme.asset')

_bm = json.load(open(os.path.join(HERE, 'offbeat_theme_beatmap.json')))
TIMES = np.array(_bm['times'])
SONG_END = 140.8


def T(step):
    """Time in seconds of a (possibly fractional) 16th-note step."""
    return float(np.interp(step, np.arange(len(TIMES)), TIMES))


# ------------------------------------------------------------------ tunables
ROW_Y = [-3.0, -1.5, 0.0, 1.5, 3.0]                  # horizontal lanes
COL_X = [-5.1, -3.4, -1.7, 0.0, 1.7, 3.4, 5.1]       # vertical lanes
ARROW_SIZE = 1.0417
ORB_R = 1.0
rng = np.random.default_rng(7)

ATT = []   # attack dicts
ARENA = []  # arena changes: dict(label, time, cx, cy, w, h). Normal arena = centre (0,0), 12 x 7.
DEFAULT_ARENA = (0.0, 0.0, 12.0, 7.0)
BLACKOUT = 0.25      # seconds the screen is black before an arena change (stage setting)
WALL_INSET = (0.2, 0.19)    # how far inside the walls the player is stopped


def arena_change(label, step, cx, cy, w, h, blackout=True):
    """Snap the arena to a new rectangle on a 16th-note step. It may grow upwards into the
    space the dialogue box normally uses (top wall up to y = 5.8), never below y = -3.5."""
    assert abs(cx) + w / 2 <= 6.001 and cy - h / 2 >= -3.501 and cy + h / 2 <= 5.801
    ARENA.append(dict(label=label, time=T(step), cx=cx, cy=cy, w=w, h=h, blackout=blackout))



def arrow(name, tb, axis, lane, direction, speed, facing=0, ddr_lane=0):
    """axis 'h' = travels left/right along y=lane; 'v' = travels up/down along x=lane.
    direction +1 = towards +x / +y.  It crosses the arena middle exactly on tb."""
    ext = 7.2 if axis == 'h' else 4.4
    a = -ext * direction
    b = ext * direction
    p0 = (a, lane) if axis == 'h' else (lane, a)
    p1 = (b, lane) if axis == 'h' else (lane, b)
    start = tb - ext / speed
    ATT.append(dict(kind='arrow', name=name, start=start, dur=2 * ext / speed, speed=speed,
                    p0=p0, p1=p1, tb=tb, facing=facing, ddr=ddr_lane))


# ---- DDR lanes: four tight lanes, arrows rise to the grey arrow row and vanish with a flash.
# Same numbers as OffbeatReceptorRow.cs.  Lane 0..3 = left, down, up, right.
FACING = [2, 3, 1, 4]            # OffbeatArrowFacing: Up=1 Left=2 Down=3 Right=4
DDR = dict(pitch=1.2, size=1.0417, inset=0.75)      # the stage's DDR settings (written into the asset)
DDR_ARENA = dict(cx=0.0, top=3.5, bottom=-3.5)       # arena the lanes live in


def ddr(name, tb, lane, speed=7.0, hold=0.0):
    """A lane arrow that reaches its grey arrow exactly on tb."""
    x = DDR_ARENA['cx'] + (lane - 1.5) * DDR['pitch']
    y0 = DDR_ARENA['bottom'] - 0.2
    y1 = DDR_ARENA['top'] - DDR['inset']
    L = y1 - y0
    ATT.append(dict(kind='arrow', name=name, start=tb - L / speed, dur=L / speed, speed=speed,
                    p0=(x, y0), p1=(x, y1), tb=tb, facing=FACING[lane], ddr=lane + 1,
                    size=DDR['size'], hr=DDR['size'] / 2 + 0.28, hold=hold))


def orb(name, tb, x, y, lead=1.4, color=1, r=ORB_R):
    ATT.append(dict(kind='orb', name=name, start=tb - lead, dur=lead, x=x, y=y, r=r, color=color, tb=tb))


def wave(name, tb, axis, direction, gap, speed):
    lanes = ROW_Y if axis == 'h' else COL_X
    for i, l in enumerate(lanes):
        if i != gap:
            arrow('%s %s%d' % (name, axis, i), tb, axis, l, direction, speed)


def walk(i, n, lo=0, hi=None, maxstep=1):
    hi = n - 1 if hi is None else hi
    j = i + int(rng.integers(-maxstep, maxstep + 1))
    return int(min(max(j, lo), hi))


# -------------------------------------------------------------------- phrases
def waves(step0, tb, tag, axis, every, count, speed, flip=4, g0=None, d0=1):
    """A run of walls with one gap. The gap lane wanders one lane at a time, but is held
    still when the direction flips (otherwise two opposing walls would cross with different
    gaps, leaving no safe lane where they meet).  Returns the gap lane of every wall."""
    n = 5 if axis == 'h' else 7
    g = n // 2 if g0 is None else g0
    d = d0
    gaps = []
    for k in range(count):
        if k > 0 and k % flip == 0:
            d = -d
        elif k > 0:
            g = walk(g, n)
        wave('%s %d' % (tag, k), tb(step0 + every * k), axis, d, g, speed)
        gaps.append(g)
    return gaps


def P0(step0, tb):    # rows every 2 beats
    waves(step0, tb, 'P0 row', 'h', 8, 8, 6.0, flip=4)


def P1(step0, tb):    # rows every beat
    waves(step0, tb, 'P1 row', 'h', 4, 16, 6.5, flip=8)


def ring(step0, tb, every=4, n=16, tag='ring', lead=1.4):
    a = rng.uniform(0, 6.28)
    for k in range(n):
        ang = a + k * 0.8
        orb('%s %d' % (tag, k), tb(step0 + every * k), 4.0 * np.cos(ang), 2.0 * np.sin(ang),
            lead, color=1 if k % 4 else 4)


def P2(step0, tb):    # orbs only: one on every beat, going round the arena
    ring(step0, tb, 4, 16, 'P2 orb')


def P3(step0, tb):    # orbs every 2 beats + columns on the in-between beats
    ring(step0, tb, 8, 8, 'P3 orb', lead=1.7)
    waves(step0 + 4, tb, 'P3 col', 'v', 8, 8, 6.0, flip=4)


def P4(step0, tb):    # rows on the beat, columns on the half-beat (every other beat)
    waves(step0, tb, 'P4 row', 'h', 4, 16, 6.5, flip=8)
    waves(step0 + 6, tb, 'P4 col', 'v', 8, 8, 6.5, flip=4)


def stream(step0, tb, every, n, tag, speed=7.0):
    for k in range(n):
        s = step0 + every * k
        if rng.random() < 0.5:
            arrow('%s %d' % (tag, k), tb(s), 'h', float(rng.choice(ROW_Y)), int(rng.choice([-1, 1])), speed)
        else:
            arrow('%s %d' % (tag, k), tb(s), 'v', float(rng.choice(COL_X)), int(rng.choice([-1, 1])), speed)


def P5(step0, tb):    # DDR stream on the 8ths + an orb every 2 beats
    stream(step0, tb, 2, 32, 'P5 arrow')
    ring(step0, tb, 8, 8, 'P5 orb', lead=1.7)


def P6(step0, tb):    # orb burst: hops left-right on the 8ths
    x = -0.9
    for k in range(30):
        orb('P6 orb %d' % k, tb(step0 + 2 * k), x, 1.6 * np.sin(k * 0.35), 1.0, color=3 if k % 2 else 1)
        x = -x


def P7(step0, tb):    # rows each beat, orbs sit in the gap lane
    gaps = waves(step0, tb, 'P7 row', 'h', 4, 16, 6.5, flip=8)
    for k in range(1, 16, 2):
        orb('P7 orb %d' % k, tb(step0 + 4 * k + 4), float(rng.choice([-3.5, 3.5])), ROW_Y[gaps[min(k + 1, 15)]], 1.6, color=1)


def P8(step0, tb):    # columns each beat, orbs sit in the gap column
    gaps = waves(step0, tb, 'P8 col', 'v', 4, 16, 6.5, flip=8)
    for k in range(1, 16, 2):
        orb('P8 orb %d' % k, tb(step0 + 4 * k + 4), COL_X[gaps[min(k + 1, 15)]], float(rng.choice([-2.0, 2.0])), 1.6, color=1)


def P9(step0, tb):    # rows from both sides at once, a half-beat apart, same gap
    g = 2
    for k in range(8):
        g = walk(g, 5) if k % 2 == 0 else g
        wave('P9 L %d' % k, tb(step0 + 8 * k), 'h', 1, g, 6.5)
        wave('P9 R %d' % k, tb(step0 + 8 * k + 4), 'h', -1, g, 6.5)


def P10(step0, tb):   # faster stream, both axes
    stream(step0, tb, 2, 32, 'P10 arrow', 7.5)
    ring(step0 + 4, tb, 8, 8, 'P10 orb', lead=1.7)


def P11(step0, tb):   # crossfire: row + column wave together every 2 beats
    gr = waves(step0, tb, 'P11 row', 'h', 8, 8, 6.5, flip=4)
    gc = waves(step0, tb, 'P11 col', 'v', 8, 8, 6.5, flip=4)
    for k in range(8):
        orb('P11 orb %d' % k, tb(step0 + 8 * k + 4), COL_X[gc[k]], ROW_Y[gr[k]], 1.6, color=1)


def P12(step0, tb):   # orb on every beat + stray arrows on the half-beats
    ring(step0, tb, 4, 16, 'P12 orb', lead=1.4)
    stream(step0 + 2, tb, 4, 16, 'P12 arrow', 7.0)


def P13(step0, tb):   # rows, then columns, every other beat, orbs between
    waves(step0, tb, 'P13 row', 'h', 8, 8, 7.0, flip=4)
    waves(step0 + 4, tb, 'P13 col', 'v', 8, 8, 7.0, flip=4)
    for k in range(8):
        orb('P13 orb %d' % k, tb(step0 + 8 * k + 6), 3.5 * np.cos(k * 1.3), 1.8 * np.sin(k * 1.3), 1.4, color=4)


def P14(step0, tb):   # finale: faster rows and columns, one big orb to finish
    waves(step0, tb, 'P14 row', 'h', 4, 8, 7.0, flip=4)
    waves(step0 + 32, tb, 'P14 col', 'v', 4, 8, 7.0, flip=4)
    orb('P14 finale', tb(step0 + 62), 0.0, 0.0, 1.8, color=2, r=1.4)


def OPENER(tb):       # beats 2-3 of the intro: the very first thing the player sees
    wave('Opener 1', tb(8), 'h', 1, 2, 6.0)
    wave('Opener 2', tb(12), 'h', 1, 2, 6.0)


# Demo arena changes (label, step, centre x, centre y, width, height). Snaps on the beat.
# Only used on phrases that don't rely on the full width/height.
ARENA_PLAN = [
    ('Squeeze for the orb burst', 16 + 64 * 6, 0.0, 0.0, 8.0, 4.5),
    ('Back to normal', 16 + 64 * 7, 0.0, 0.0, 12.0, 7.0),
    ('Narrow for double rows', 16 + 64 * 9, 0.0, 0.0, 8.0, 7.0),
    ('Back to normal', 16 + 64 * 10, 0.0, 0.0, 12.0, 7.0),
]

def DDR_DEMO(base=16):
    """Short DDR test: a slow lane walk, an 8th-note run with jumps, then a jump chain."""
    # A: one arrow per beat, walking across the lanes
    for k in range(16):
        ddr('DDR A %d' % k, T(base + 4 * k), k % 4)
    # B: 8th notes, there and back, with a two-lane jump at the end of each run
    b = base + 64
    for g in range(4):
        for i, lane in enumerate([0, 1, 2, 3, 3, 2, 1]):
            ddr('DDR B %d.%d' % (g, i), T(b + 16 * g + 2 * i), lane, 7.5)
        ddr('DDR B %d.j1' % g, T(b + 16 * g + 14), 0, 7.5)
        ddr('DDR B %d.j2' % g, T(b + 16 * g + 14), 3, 7.5)
    # C: jump chain on the beat, outer pair then inner pair
    c = base + 128
    for k in range(8):
        for lane in ((0, 3) if k % 2 == 0 else (1, 2)):
            ddr('DDR C %d.%d' % (k, lane), T(c + 4 * k), lane, 7.5)
    # D: hold (freeze) arrows: the long bar blocks its lane; arrows run in the other lanes
    d0 = c + 4 * 8 + 8
    for k, (hl, others) in enumerate([(0, (2, 3)), (3, (0, 1)), (1, (2, 3)), (2, (0, 3))]):
        base = d0 + 24 * k
        ddr('DDR D %d hold' % k, T(base), hl, 7.5, hold=4.2)
        for j, ln in enumerate(others):
            ddr('DDR D %d.%d' % (k, j), T(base + 4 + 4 * j), ln, 7.5)
    return T(d0 + 24 * 4)


PHRASES = [P0, P1, P2, P3, P4, P5, P6, P7, P8, P9, P10, P11, P12, P13, P14]
PHRASE_START = lambda m: 16 + 64 * m


def build():
    ATT.clear()
    OPENER(T)
    for m, f in enumerate(PHRASES):
        f(PHRASE_START(m), T)
    ATT.sort(key=lambda a: a['start'])
    ARENA.clear()
    for lab, step, cx, cy, w, h in ARENA_PLAN:
        arena_change(lab, step, cx, cy, w, h)      # each one blacks out the screen first
    ARENA.sort(key=lambda a: a['time'])


def build_ddr():
    global SONG_END
    ATT.clear()
    ARENA.clear()
    # Tall arena (the dialogue box is moved out of the way during this phase), a bit wider,
    # arrows drawn at exactly 1x the sprite (25 px = 25/24 u) so the pixel art stays crisp; the four lanes still fill it and the sides are not a safe zone.
    DDR.update(pitch=1.45, size=25 / 24, inset=0.85)       # row hugs the top wall
    DDR_ARENA.update(cx=0.0, top=5.5, bottom=-3.5)
    global PLAYER_CEILING
    PLAYER_CEILING = DDR_ARENA['top'] - DDR['inset']
    end = DDR_DEMO(16)
    SONG_END = end + 2.0
    arena_change('Tall DDR arena', 0, 0.0, 1.0, 6.0, 9.0, blackout=False)
    ATT.sort(key=lambda a: a['start'])
    return SONG_END


# --------------------------------------------------------------- fairness
RES = 0.1
XS = np.arange(-5.8, 5.8001, RES)
YS = np.arange(-3.31, 5.6101, RES)
GX, GY = np.meshgrid(XS, YS)           # shape (ny, nx)


def disc_struct(rad_cells):
    r = int(np.ceil(rad_cells))
    yy, xx = np.mgrid[-r:r + 1, -r:r + 1]
    return (xx * xx + yy * yy) <= rad_cells * rad_cells + 1e-9


def arena_rect(t):
    """(minx, maxx, miny, maxy) of the arena walls at time t."""
    cx, cy, w, h = DEFAULT_ARENA
    for a in ARENA:
        if a['time'] + (BLACKOUT if a['blackout'] else 0.0) <= t:     # the arena changes AFTER the blackout
            cx, cy, w, h = a['cx'], a['cy'], a['w'], a['h']
    return cx - w / 2, cx + w / 2, cy - h / 2, cy + h / 2


def in_black(t):
    """True while the screen is black (the player is safe, nothing can hurt them)."""
    return any(a['blackout'] and a['time'] <= t < a['time'] + BLACKOUT for a in ARENA)


PLAYER_CEILING = None     # while DDR lane arrows are active the grey row is a ceiling (y of the row)


def player_rect(t):
    x0, x1, y0, y1 = arena_rect(t)
    top = y1 - WALL_INSET[1]
    if PLAYER_CEILING is not None:
        top = min(top, PLAYER_CEILING)
    return x0 + WALL_INSET[0], x1 - WALL_INSET[0], y0 + WALL_INSET[1], top


def orb_candidates(o, t):
    """The intended spot first, then nearby spots on a lattice, nearest first.
    Only spots inside the arena at that moment."""
    x0, x1, y0, y1 = arena_rect(t)
    inside = lambda p: x0 + 0.4 <= p[0] <= x1 - 0.4 and y0 + 0.4 <= p[1] <= y1 - 0.4
    pts = [(o['x'], o['y'])]
    lat = [(x, y) for x in np.arange(-5.0, 5.01, 1.0) for y in np.arange(-3.0, 3.01, 1.0)]
    lat.sort(key=lambda p: (p[0] - o['x']) ** 2 + (p[1] - o['y']) ** 2)
    return [p for p in pts + lat if inside(p)]


def hazard_masks(dt, n, hazard_r):
    """Boolean danger map for every simulation step (arrows only)."""
    arrows = [a for a in ATT if a['kind'] == 'arrow']
    H = np.zeros((n, len(YS), len(XS)), dtype=bool)
    for a in arrows:
        L = np.hypot(a['p1'][0] - a['p0'][0], a['p1'][1] - a['p0'][1])
        hold = a.get('hold', 0.0)
        extra = hold / a['speed'] if hold else 0.0          # the tail keeps coming after the head is gone
        ux, uy = (a['p1'][0] - a['p0'][0]) / L, (a['p1'][1] - a['p0'][1]) / L
        k0 = max(0, int(a['start'] / dt))
        k1 = min(n - 1, int((a['start'] + a['dur'] + extra) / dt) + 1)
        for k in range(k0, k1 + 1):
            f = (k * dt - a['start']) * a['speed'] / L
            if f < 0:
                continue
            fh = min(f, 1.0)
            px = a['p0'][0] + (a['p1'][0] - a['p0'][0]) * fh
            py = a['p0'][1] + (a['p1'][1] - a['p0'][1]) * fh
            if f <= 1 and abs(px) < 6.8 and -4.2 < py < 6.6:
                H[k] |= (GX - px) ** 2 + (GY - py) ** 2 <= a.get('hr', hazard_r) ** 2
            if hold:
                tail = hold if f <= 1 else hold - (f - 1) * L
                d = 0.0
                while d <= tail:
                    qx, qy = px - ux * d, py - uy * d
                    if abs(qx) < 6.8 and -4.2 < qy < 6.6:
                        H[k] |= (GX - qx) ** 2 + (GY - qy) ** 2 <= (a.get('hr', hazard_r) * 0.6) ** 2
                    d += 0.25
    return H


def check(player_speed=4.0, hazard_r=0.80, orb_margin=0.2, dt=0.05, min_orb_cells=60,
          look=24, verbose=True):
    n = int((SONG_END + 2) / dt)
    H = hazard_masks(dt, n, hazard_r)
    struct = disc_struct(player_speed * dt / RES)
    orbs = sorted([a for a in ATT if a['kind'] == 'orb'], key=lambda a: a['tb'])
    for o in orbs:
        o['ix'], o['iy'] = o['x'], o['y']
    reach = (GX ** 2 + GY ** 2) <= 0.6 ** 2
    cur_rect = player_rect(0.0)
    oi = 0
    first_fail, fail_what, moved = None, '', 0
    worst, area_by_phrase = [], {}

    def survives(r, k):
        for j in range(look):
            r = binary_dilation(r, structure=struct) & ~H[min(n - 1, k + 1 + j)]
            if int(r.sum()) < 40:
                return False
        return int(r.sum()) >= 150

    for k in range(n):
        t = k * dt
        rect = player_rect(t)
        if rect != cur_rect:
            # The arena just snapped: anyone outside is pushed to the nearest spot inside.
            ys_i, xs_i = np.nonzero(reach)
            cxs = np.clip(XS[xs_i], rect[0], rect[1])
            cys = np.clip(YS[ys_i], rect[2], rect[3])
            reach = np.zeros_like(reach)
            reach[np.round((cys - YS[0]) / RES).astype(int), np.round((cxs - XS[0]) / RES).astype(int)] = True
            cur_rect = rect
        inside = (GX >= rect[0] - 1e-9) & (GX <= rect[1] + 1e-9) & (GY >= rect[2] - 1e-9) & (GY <= rect[3] + 1e-9)
        black = in_black(t)
        reach = binary_dilation(reach, structure=struct) & inside & (True if black else ~H[k])
        while oi < len(orbs) and orbs[oi]['tb'] <= t:
            o = orbs[oi]
            if in_black(o['tb']):          # nobody can be hurt while the screen is black
                oi += 1
                continue
            rr = max(0.2, o['r'] - orb_margin)
            best = None
            for (cx, cy) in orb_candidates(o, o['tb']):
                m = reach & ((GX - cx) ** 2 + (GY - cy) ** 2 <= rr ** 2)
                if int(m.sum()) >= min_orb_cells and survives(m, k):
                    best = (cx, cy, m)
                    break
            if best is None:
                first_fail, fail_what = t, 'orb ' + o['name']
                break
            o['x'], o['y'] = best[0], best[1]
            reach = best[2]
            oi += 1
        if first_fail is not None:
            break
        area = int(reach.sum())
        if area == 0:
            first_fail, fail_what = t, 'arrows'
            break
        if t > 0.5:
            worst.append((area, t))
            m = int(max(0, (t / 0.142937 - 16)) // 64)
            area_by_phrase[m] = min(area_by_phrase.get(m, 10 ** 9), area)
    worst.sort()
    if verbose:
        print('fairness: %s' % ('FAILED at t=%.2fs (%s)' % (first_fail, fail_what) if first_fail is not None
                                else 'every attack is survivable'))
        by = {}
        for o in orbs:
            if 'ix' in o:
                d = float(np.hypot(o['x'] - o['ix'], o['y'] - o['iy']))
                m = int(max(0, (o['tb'] / 0.142937 - 16)) // 64)
                by.setdefault(m, []).append(d)
        print('orbs moved from the intended spot (phrase: moved/total, avg distance):',
              {m: '%d/%d, %.1f' % (sum(x > 0.01 for x in v), len(v), np.mean(v)) for m, v in sorted(by.items())})
        print('tightest moments (cells @0.1u, time):', [(a, round(t, 1)) for a, t in worst[:5]])
    return first_fail, area_by_phrase


# ------------------------------------------------------------------- writer
def f(x):
    return ('%.4f' % x).rstrip('0').rstrip('.') if abs(x) > 1e-9 else '0'


def entry(a):
    s = []
    if a['kind'] == 'arrow':
        s.append('  - attackName: %s' % a['name'])
        s.append('    attackType: 2')
        s.append('    startTime: %s' % f(a['start']))
        s.append('    duration: %s' % f(a['dur']))
        s.append('    movementStartDelay: 0')
        s.append('    position: {x: 0, y: 0}')
        s.append('    size: {x: %s, y: %s}' % (f(a.get('size', ARROW_SIZE)), f(a.get('size', ARROW_SIZE))))
        s.append('    visibleOutsideArena: 0')
        s.append('    movementType: 1')
        s.append('    movementSpeed: %s' % f(a['speed']))
        s.append('    path: []')
        s.append('    straightPath:')
        s.append('    - {x: %s, y: %s}' % (f(a['p0'][0]), f(a['p0'][1])))
        s.append('    - {x: %s, y: %s}' % (f(a['p1'][0]), f(a['p1'][1])))
        s.append('    bounceOffWalls: 0')
        s.append('    maxBounces: 5')
        s.append('    rotationType: 0')
        s.append('    rotationSpeed: 180')
        s.append('    rotateDuringDelay: 1')
        s.append('    rotateDuringMovement: 1')
        s.append('    safeSide: 0')
        s.append('    circleRadius: 1')
        s.append('    color: 0')
        s.append('    arrowFacing: %d' % a.get('facing', 0))
        s.append('    ddrLaneNumber: %d' % a.get('ddr', 0))
        if a.get('hold'):
            s.append('    ddrHoldLength: %s' % f(a['hold']))
    else:
        s.append('  - attackName: %s' % a['name'])
        s.append('    attackType: 1')
        s.append('    startTime: %s' % f(a['start']))
        s.append('    duration: %s' % f(a['dur']))
        s.append('    movementStartDelay: 0')
        s.append('    position: {x: %s, y: %s}' % (f(a['x']), f(a['y'])))
        s.append('    size: {x: %s, y: %s}' % (f(2 * a['r']), f(2 * a['r'])))
        s.append('    visibleOutsideArena: 0')
        s.append('    movementType: 0')
        s.append('    movementSpeed: 3')
        s.append('    path: []')
        s.append('    straightPath: []')
        s.append('    bounceOffWalls: 0')
        s.append('    maxBounces: 5')
        s.append('    rotationType: 0')
        s.append('    rotationSpeed: 180')
        s.append('    rotateDuringDelay: 1')
        s.append('    rotateDuringMovement: 1')
        s.append('    safeSide: 0')
        s.append('    circleRadius: %s' % f(a['r']))
        s.append('    color: %d' % a['color'])
        s.append('    arrowFacing: 0')
        s.append('    ddrLaneNumber: 0')
    return '\n'.join(s)


def write(out=None, name='Offbeat Theme', asset='Stage 02 - Offbeat Theme', length=140.9, music=True):
    out = out or OUT
    # re-use the script guid already used by the existing stage assets
    ref = open(os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 01 - Introduction.asset')).read()
    guid = [l for l in ref.splitlines() if 'm_Script' in l][0].split('guid: ')[1].split(',')[0]
    head = '''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: GUID, type: 3}
  m_Name: ASSET
  m_EditorClassIdentifier: Assembly-CSharp::OffbeatStage
  stageName: NAME
  stageLength: LENGTH
  musicResource: MUSIC
  musicOffset: 0
  arenaBlackoutSeconds: BLACK
  ddrLanePitch: PITCH
  ddrArrowSize: ASIZE
  ddrTopInset: INSET
ARENA_BLOCK  attacks:
'''.replace('GUID', guid)
    if ARENA:
        ab = '  arenaChanges:\n' + ''.join(
            '  - label: %s\n    blackout: %d\n    time: %s\n    center: {x: %s, y: %s}\n    size: {x: %s, y: %s}\n'
            % (a['label'], 1 if a['blackout'] else 0, f(a['time']), f(a['cx']), f(a['cy']), f(a['w']), f(a['h'])) for a in ARENA)
    else:
        ab = '  arenaChanges: []\n'
    head = head.replace('BLACK', f(BLACKOUT)).replace('PITCH', f(DDR['pitch'])).replace('ASIZE', f(DDR['size'])).replace('INSET', f(DDR['inset']))
    head = head.replace('ARENA_BLOCK', ab).replace('ASSET', asset).replace('NAME', name)
    head = head.replace('LENGTH', '%.1f' % length).replace('MUSIC', 'Music/OffbeatTheme' if music else '')
    body = '\n'.join(entry(a) for a in ATT) + '\n'
    open(out, 'w').write(head + body)
    print('wrote', out, len(ATT), 'attacks')


if __name__ == '__main__':
    if '--ddr' in sys.argv:
        length = build_ddr()
        print('DDR demo: %d arrows, %.1f s' % (len(ATT), length))
        check()
        if '--write' in sys.argv:
            write(os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 03 - DDR Test.asset'),
                  'DDR Test', 'Stage 03 - DDR Test', length)
        sys.exit(0)
    build()
    nA = sum(a['kind'] == 'arrow' for a in ATT)
    print('attacks:', len(ATT), '(arrows %d, orbs %d)' % (nA, len(ATT) - nA))
    fail, _ = check()
    if '--write' in sys.argv:
        write()
