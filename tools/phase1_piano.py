"""Piano Tiles charts for phase 1.  The player has to be in a tile's column when it reaches the
bottom, and stay in it while a long tile slides past.  A chart is fair when, for every pair of tiles
in a row, the player (at the slow proof speed, with a reaction margin) can get from the first
column to the next in the time between them - from the very first tile on, wherever they start."""
import random
from phase1_core import *
from phase1_patterns import events_between

COLS, ROWS = 4, 4
COL_W, ROW_H = 1.26, 2.25
BOARD = (0.0, 1.0, COLS * COL_W, ROWS * ROW_H)      # the board arena: centre x, y, width, height
FALL = 1.7                                          # seconds from appearing to reaching the bottom
REACT = 0.12
BOARD_H = ROWS * ROW_H
MIN_SAME = ROW_H / (BOARD_H / FALL) + 0.02          # two tiles in one column: one tile height apart
HOLD_PER_ROW = ROW_H / (BOARD_H / FALL)             # seconds a long tile stays per extra row
MAX_EXTRA_ROWS = 9                                  # a long tile can be 10 rows tall (4.25 s)


def need(a, b):
    """Distance the player must cover to get from column a to inside column b."""
    if a == b:
        return 0.0
    return max(0.0, (abs(a - b) - 0.8) * COL_W + 0.1)


def reachable(a, b, dt):
    if a == b:
        return dt >= MIN_SAME
    return need(a, b) / ck.cur_v() + REACT <= dt


def piano_window(t_apply, t_end):
    """First arrival: the board has been showing for a moment and the first tile has fallen all the
    way (a tile may not appear before the board does).  Last arrival: leaves time for the tail."""
    return t_apply + 0.30 + FALL + 0.05, t_end - 0.45


def build_piano(seg, t_apply, t_end, level, style, name, who=rh.LOW, min_gap=2, seed=0, hold_every=0,
                max_extra=2, verbose=False):
    rng = random.Random(seed)
    build_piano._dir = 1
    lo, hi = piano_window(t_apply, t_end - (max_extra * HOLD_PER_ROW if hold_every else 0))
    steps = events_between(lo, hi, level, who, min_gap)
    tiles = []          # (step, arrival, column 0..3, extra rows)
    prev = None         # (column, time the player is free again)
    run, k = 0, 0
    for i, s in enumerate(steps):
        tb = T(s)
        if prev is None:
            cands = [1, 2] if style != 'edge' else [0, 3]
            col = cands[i % 2]
        else:
            pc, free = prev
            dt = tb - free
            ok = [c for c in range(COLS) if reachable(pc, c, dt)]
            if not ok:
                continue
            if style == 'far':
                top = max(abs(c - pc) for c in ok)
                pool = [c for c in ok if abs(c - pc) == top]
            elif style == 'stairs':       # 1 2 3 4 3 2 1 ... one column at a time, bouncing off the edges
                dr = getattr(build_piano, '_dir', 1)
                want = pc + dr
                if want < 0 or want >= COLS:
                    dr = -dr
                    want = pc + dr
                build_piano._dir = dr
                pool = [want] if want in ok else ok
            elif style == 'trill':        # two neighbouring columns alternate for a bar, then the pair moves on
                a, b = ((0, 1), (2, 3), (1, 2), (0, 1), (2, 3), (1, 2), (0, 2), (1, 3))[(k // 8) % 8]
                want = b if pc == a else a
                pool = [want] if want in ok else ok
            elif style == 'edge':
                pool = [c for c in ok if c in (0, 3) and c != pc] or ok
            else:
                pool = ok
            if run >= 2 and len(pool) > 1 and pc in pool:
                pool = [c for c in pool if c != pc]
            col = rng.choice(pool)
        k += 1
        extra = 0
        if hold_every and k % hold_every == hold_every - 1:
            extra = 1 + (k // hold_every) % max_extra
            if tb + extra * HOLD_PER_ROW > t_end - 0.4:
                extra = 0
        run = run + 1 if prev and col == prev[0] else 0
        tiles.append((s, tb, col, extra))
        prev = (col, tb + extra * HOLD_PER_ROW)
    # attacks
    for (s, tb, col, extra) in tiles:
        a = attack('%s %d' % (name, s), 3, tb - FALL, FALL, 0, 0, 1, 1, pianoColumn=col + 1)
        if extra:
            a['pianoExtraRows'] = extra
        seg.attacks.append(a)
    seg.extra['tiles'] = tiles
    seg.extra['kept'] = [(s, 0) for s, _, _, _ in tiles]
    seg.extra['wanted'] = len(steps)
    seg.hits = [tb for _, tb, _, _ in tiles]
    if tiles:
        seg.vis = [tiles[0][1] - FALL, tiles[-1][1] + tiles[-1][3] * HOLD_PER_ROW + 0.3]
    seg.changes_kw = dict(pianoBoard=1, pianoColumns=COLS, pianoRows=ROWS)
    return tiles


def check_piano(tiles):
    """(ok, tightest slack in seconds) for a chart."""
    worst = 9.0
    for (s0, t0, c0, e0), (s1, t1, c1, e1) in zip(tiles, tiles[1:]):
        t0 = t0 + e0 * HOLD_PER_ROW
        if c0 == c1:
            if t1 - t0 < MIN_SAME:
                return False, t1 - t0 - MIN_SAME
            continue
        slack = (t1 - t0) - (need(c0, c1) / ck.cur_v() + REACT)
        worst = min(worst, slack)
        if slack < 0:
            return False, worst
    return True, worst


# ------------------------------------------------------------------------------------------ song-driven charts
def build_piano_song(seg, t_apply, t_end, name, mode='melody', hold_layers=('bass', 'mid', 'lead'), max_holds=4,
                     hold_min_n=21, hold_max_n=34, min_w=0.6, lane_layers=('bass', 'mid', 'lead'), seed=0, verbose=False):
    """A piano chart that plays the song: a tile on every hit the song makes (phase1_music.use must be switched on),
    the tiles that are notes that ring held for as long as the note rings, columns following the pitch of the
    notes (mode 'melody': low notes left, high notes right) or the instrument (mode 'drums')."""
    import phase1_music as pm
    from phase1_ddr import _dominant
    rng = random.Random(seed)
    step_s = pm.STEP_S
    lo, hi = piano_window(t_apply, t_end - 0.0)
    steps = events_between(lo, hi, 0, None, 0)
    s_lo, s_hi = steps[0] if steps else 0, steps[-1] if steps else 0
    from phase1_patterns import first_step, last_step
    H = pm.long_notes(first_step(lo), last_step(hi), hold_layers, min_n=hold_min_n, max_n=hold_max_n) if max_holds else []
    holds = {}
    for h in H:
        extra = max(1, min(MAX_EXTRA_ROWS, int(round(h['n'] * step_s / HOLD_PER_ROW))))
        if T(h['s']) + extra * HOLD_PER_ROW <= t_end - 0.4:
            holds[h['s']] = extra
    if len(holds) > max_holds:
        keep = sorted((h for h in H if h['s'] in holds), key=lambda h: -h['w'] * h['n'] ** 0.5)[:max_holds]
        holds = {h['s']: holds[h['s']] for h in keep}
    events = sorted(set(steps) | set(holds))
    ranks = pm.pitch_rank(events, lane_layers)
    tiles, prev, run = [], None, 0
    low_flip = 0
    for i, s in enumerate(events):
        tb = T(s)
        r = ranks[i]
        if mode == 'melody' and r is not None:
            want = min(COLS - 1, int(r * COLS))
        else:
            who = _dominant(s)
            if who in ('kick', 'bass'):
                want = (0, 3)[low_flip % 2]
                low_flip += 1
            elif who in ('snare', 'clap'):
                want = (1, 2)[rng.randrange(2)]
            else:
                want = rng.randrange(COLS)
        extra = holds.get(s, 0)
        if prev is None:
            col = want if 1 <= want <= 2 else (1 if want == 0 else 2)
        else:
            pc, free = prev
            dt = tb - free
            ok = [c for c in range(COLS) if reachable(pc, c, dt)]
            if not ok:
                if s in holds and verbose:
                    print('    hold at step', s, 'cannot be reached')
                holds.pop(s, None)
                continue
            col = min(ok, key=lambda c: (abs(c - want), rng.random()))
            if run >= 2 and len(ok) > 1 and col == pc:
                col = min((c for c in ok if c != pc), key=lambda c: abs(c - want))
        run = run + 1 if prev and col == prev[0] else 0
        tiles.append((s, tb, col, extra))
        prev = (col, tb + extra * HOLD_PER_ROW)
    for (s, tb, col, extra) in tiles:
        a = attack('%s %d' % (name, s), 3, tb - FALL, FALL, 0, 0, 1, 1, pianoColumn=col + 1)
        if extra:
            a['pianoExtraRows'] = extra
        seg.attacks.append(a)
    seg.extra['tiles'] = tiles
    seg.extra['kept'] = [(s, 0) for s, _, _, _ in tiles]
    seg.extra['wanted'] = len(events)
    seg.hits = [tb for _, tb, _, _ in tiles]
    if tiles:
        seg.vis = [tiles[0][1] - FALL, tiles[-1][1] + tiles[-1][3] * HOLD_PER_ROW + 0.3]
    seg.changes_kw = dict(pianoBoard=1, pianoColumns=COLS, pianoRows=ROWS)
    return tiles
