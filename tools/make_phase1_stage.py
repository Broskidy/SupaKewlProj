#!/usr/bin/env python3
"""Writes 'Stage 02 - Offbeat Theme': PHASE 1, the whole Offbeat Theme (2:20) as a run of short,
abrupt patterns in the style of a Sans fight: the screen goes black, the box changes shape, a new
attack starts, and a few seconds later it all changes again.

Every pattern is ONE kind of attack (never mixed), lasts between 2 and 12 seconds, and ends before
the next blackout.  Every pattern is built on the song's own beat (hits come from the drums that
are actually playing, see phase1_rhythm.py) and is only kept where the fairness proof finds a way
through it (see phase1_check.py / phase1_blocks.py / make_gd_test_stage.py):

  arrows / DDR / orbs   a way through from ANY spot in the box, at a player 12% slower than the real one
  blocks                a route that cuts every block from the right side with the right colour,
                        lands every colour orb and never touches an uncut block
  sliders               every head reachable in time, the ball slower than the keys can follow
  piano                 every tile reachable from the last one in time
  geometry dash         the game's own jump / ship physics, simulated, finds a strike-free run

Run:  python3 -I tools/make_phase1_stage.py            (check only)
      python3 -I tools/make_phase1_stage.py --write    (also write the stage asset and point the scene at it)
"""
import os, sys, math, time, uuid, yaml
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from phase1_core import *
from phase1_patterns import *
from phase1_orbs import *
from phase1_ddr import build_ddr, DDR_ARENA as DDRA
from phase1_piano import build_piano, BOARD as PIANO_BOARD, check_piano
from phase1_sliders import build_sliders
from phase1_gd import build_cube, build_ship, GD_ARENA
from phase1_blocks import build_blocks

WIDE = (0.0, 0.0, 12.0, 7.0)
MID = (0.0, 0.0, 8.0, 5.0)
SMALL = (0.0, 0.0, 5.0, 5.0)
TALL = (0.0, 1.0, 5.0, 9.0)
NARROW = (0.0, 1.0, 4.0, 8.0)
SHORT = (0.0, 0.0, 12.0, 4.0)
SQUARE = (0.0, 0.0, 6.0, 6.0)
NORMAL_W = (0.0, 0.0, 8.0, 7.0)
FIRST_CUT = 17            # the first blackout: step 17 (the pulse step just after the song's first phrase starts)


# ------------------------------------------------------------------------------------------ the list
def seg_comb(seg, a, e):
    build_walls(seg, a, e, 'h', 6, 1.2, 9.0, 3, 'jump3', seg.name, sign=-1)


def seg_slam(seg, a, e):
    # a drum-fill roll: four walls on four 16ths in a row (level 5 = only steps with a real hit)
    build_walls(seg, a, e, 'v', 6, 1.25, 14.0, 5, 'jump3', seg.name, sign=1, min_gap=1)


def seg_hop(seg, a, e):
    build_orbs(seg, a, e, 4, ch_zig(seg.arena), seg.name)


def seg_needle(seg, a, e):
    build_walls(seg, a, e, 'v', 5, 0.9, 10.0, 4, 'jump3', seg.name, sign=-1)


def seg_ddr_run(seg, a, e):
    build_ddr(seg, a, e, 7.5, 3, 'mix', seg.name, hold_every=5)


def search_arrows(seg, a, e, tries):
    """Builds the pattern several ways (tries = list of functions that fill a fresh segment) and keeps the
    hardest one: the one that needs the fastest player, then the one with the most hits."""
    best = None
    for fn in tries:
        s2 = Seg(seg.name, seg.kind, arena=seg.arena)
        s2.v, s2.min_room = seg.v, seg.min_room
        try:
            fn(s2)
        except RuntimeError:
            continue
        rect = arena_rect_of(s2.arena, s2.ceiling)
        if not s2.arrows:
            continue
        vb = ck.vmin(s2.arrows, [], rect, a, e, best=True) or seg.v
        score = (round(vb, 1), len(s2.extra.get('kept', [])))
        if best is None or score > best[0]:
            best = (score, s2)
    seg.__dict__.update(best[1].__dict__)


PIN_TURNS = {'alt': (0.5, -0.5, 1, -1, 0.25, -0.25), 'spin': (0.2, 0.15, 0.1, -0.2, 0.3, -0.3),
             'hop': (1.5, -1.5, 2.5, -2.5, 0.5, -0.5), 'swing': (0.7, -0.7, 0.35, -0.35, 1.2, -1.2)}


def pinwheel_tries(seg, a, e, ns, speeds, offsets, turns, level=2):
    rng = np.random.default_rng(len(seg.name) + 7)
    combos = [(n, sp, off, tn) for n in ns for sp in speeds for off in offsets for tn in turns]
    rng.shuffle(combos)
    return [(lambda s2, c=c: build_pinwheel(s2, a, e, c[0], c[1], level, seg.name, turns=PIN_TURNS[c[3]],
                                             offset=c[2])) for c in combos[:9]]


def seg_windmill(seg, a, e):
    build_rot_walls(seg, a, e, 7, 1.1, 10.0, 3, seg.name, turns=(45, -45, 90, -90, 30, -30), gap_kind='jump3')


def seg_saber_flow(seg, a, e):
    ph = lambda c: dict(colour=c, n=4, style='flow', size=(1.5, 1.5))
    build_blocks(seg, a, e, [ph(RED), ph(BLUE), ph(RED), ph(BLUE)], seg.name, level=4, seed=11)


def seg_slash(seg, a, e):
    build_walls(seg, a, e, 'h', 6, 1.1, 8.0, 3, 'pendulum', seg.name, sign=1, shape='slash', delta=0.06)


def seg_gd_cube(seg, a, e):
    order = ['sp3|sp2|sp1', 'gap_sp|gap2', 'blk|sp1', 'carpet|sp1', 'orb|sp1', 'stair|sp2|sp1', 'sp3|sp2',
             'pad|sp1', 'half|sp1', 'gap3|gap2', 'tiny|sp1', 'medium|sp1', 'sp3|sp2', 'blk3|sp1', 'sp2|sp1',
             'pillars|blk', 'sp3|sp1', 'stair|sp1']
    build_cube(seg, a, e, order)


def seg_rise(seg, a, e):
    build_walls(seg, a, e, 'v', 8, 1.4, 10.0, 4, 'jump3', seg.name, sign=1)


def seg_sliders(seg, a, e):
    order = [('arc', False, False), ('zig', True, False), ('s_curve', False, True), ('line', True, False),
             ('wander', False, False), ('loop', True, True), ('corner', False, False), ('ping', False, True)]
    build_sliders(seg, a, e, order, seg.name, speed=3.9, shrink=0.85)


def seg_pendulum(seg, a, e):
    build_walls(seg, a, e, 'h', 7, 1.0, 10.0, 4, 'pendulum', seg.name,
                sign_fn=lambda s, i: -1 if ((s - 16) // 16) % 2 == 0 else 1)


def seg_fig8(seg, a, e):
    build_orbs(seg, a, e, 4, ch_fig8(seg.arena), seg.name, who=rh.DRUMS)


def seg_piano(seg, a, e):
    build_piano(seg, a, e, 3, 'far', seg.name, seed=5, hold_every=6)


def seg_burst(seg, a, e):
    build_walls(seg, a, e, 'v', 6, 1.3, 10.0, 4, 'pendulum', seg.name, sign=-1, width=2)


def seg_marathon(seg, a, e):
    build_walls(seg, a, e, 'h', 6, 1.2, 10.0, 4, 'jump3', seg.name,
                sign_fn=lambda s, i: -1 if ((s - 16) // 16) % 2 == 0 else 1)


def seg_saber_rapid(seg, a, e):
    ph = lambda c: dict(colour=c, n=5, style='anyflow', size=(1.3, 1.3))
    build_blocks(seg, a, e, [ph(RED), ph(BLUE), ph(RED)], seg.name, level=4, seed=21)


def seg_windmill2(seg, a, e):
    build_rot_walls(seg, a, e, 6, 1.2, 10.5, 4, seg.name, turns=(30, 60, -30, -60, 90, -90), gap_kind='pendulum', alpha0=15)


def seg_ddr_jumps(seg, a, e):
    build_ddr(seg, a, e, 8.5, 4, 'jumps', seg.name, hold_every=5)


def seg_orbit(seg, a, e):
    build_orbs(seg, a, e, 4, ch_orbit(seg.arena, 70.0), seg.name)


def seg_chevron(seg, a, e):
    build_walls(seg, a, e, 'h', 6, 1.2, 9.0, 3, 'jump3', seg.name, sign=-1, shape='chevron', delta=0.05)


def seg_saber_ring(seg, a, e):
    ph = lambda c: dict(colour=c, n=3, style='ring', size=(1.4, 1.4))
    build_blocks(seg, a, e, [ph(BLUE), ph(RED), ph(BLUE), ph(RED)], seg.name, level=3, seed=31)


def seg_downpour(seg, a, e):
    build_walls(seg, a, e, 'v', 4, 1.2, 10.0, 4, 'jump3', seg.name, sign=-1)


def seg_finale(seg, a, e):
    build_rot_walls(seg, a, e, 8, 1.0, 11.0, 4, seg.name, turns=(30, -30, 60, -60, 90, -90), gap_kind='jump3')


# (key, name, steps, arena, builder, proof speed).  The proof speed is the speed of the slowest player
# the pattern is still possible for (the real player moves at 5.0): a lower number is a harder pattern.
PLAN = [
    ('comb', 'Comb', 32, WIDE, seg_comb, 3.8),
    ('slam', 'Slam', 16, MID, seg_slam, 3.8),
    ('hop', 'Kick hop', 72, WIDE, seg_hop, 3.8),
    ('needle', 'Needles', 24, NARROW, seg_needle, 3.8),
    ('ddr1', 'DDR run', 48, DDRA, seg_ddr_run, 3.8),
    ('wind1', 'Windmill', 28, SQUARE, seg_windmill, 3.8),
    ('saber1', 'Saber flow', 64, WIDE, seg_saber_flow, 3.9),
    ('slash', 'Slash', 24, NORMAL_W, seg_slash, 3.9),
    ('gd1', 'GD cube', 84, GD_ARENA, seg_gd_cube, 4.4),
    ('rise', 'Rise', 16, SHORT, seg_rise, 3.9),
    ('sliders', 'Slider chain', 72, WIDE, seg_sliders, 4.0),
    ('pend', 'Pendulum', 40, WIDE, seg_pendulum, 4.0),
    ('fig8', 'Snare figure 8', 24, MID, seg_fig8, 4.0),
    ('piano', 'Piano', 56, PIANO_BOARD, seg_piano, 4.0),
    ('burst', 'Burst', 16, SQUARE, seg_burst, 4.0),
    ('marathon', 'Marathon', 68, WIDE, seg_marathon, 4.1),
    ('saber2', 'Saber rapid', 32, MID, seg_saber_rapid, 4.1),
    ('wind2', 'Windmill II', 24, SQUARE, seg_windmill2, 4.1),
    ('ddr2', 'DDR jumps', 56, DDRA, seg_ddr_jumps, 4.1),
    ('orbit', 'Orbit', 32, WIDE, seg_orbit, 4.1),
    ('chev', 'Chevron', 40, WIDE, seg_chevron, 4.2),
    ('saber3', 'Saber ring', 40, WIDE, seg_saber_ring, 4.2),
    ('down', 'Downpour', 32, TALL, seg_downpour, 4.2),
    ('finale', 'Finale', 20, NORMAL_W, seg_finale, 4.3),
]
assert sum(p[2] for p in PLAN) == 960, sum(p[2] for p in PLAN)


# ------------------------------------------------------------------------------------------ build
def build_all(only=None, verbose=True):
    segs = []
    cut = FIRST_CUT
    for k, (key, name, steps, arena, fn, vproof) in enumerate(PLAN):
        t_cut = T(cut)
        t_apply = t_cut + BLACKOUT
        t_end = T(cut + steps)
        seg = Seg('%02d %s' % (k + 1, name), key, arena=arena)
        seg.cut, seg.steps, seg.t_cut, seg.t_apply, seg.t_end = cut, steps, t_cut, t_apply, t_end
        seg.changes_kw = {}
        seg.v = vproof
        ck.set_v(vproof)
        if only is None or key in only:
            t0 = time.time()
            fn(seg, t_apply, t_end)
            seg.built_in = time.time() - t0
            seg.report = report(seg)
            if verbose:
                print(seg.report)
        segs.append(seg)
        cut += steps
    return segs


def on_hit(seg):
    steps = [k[0] for k in seg.extra.get('kept', [])]
    if not steps:
        return None
    return rh.on_hit_fraction(steps)


def report(seg):
    a, b = seg.window()
    kept, want = len(seg.extra.get('kept', [])), seg.extra.get('wanted', 0)
    line = '%-18s %4.1fs  %-26s apply %6.2f  first %+.2f  last %+.2f  hits %d/%d' % (
        seg.name, seg.t_end - seg.t_cut, 'arena %gx%g@(%g,%g)' % (seg.arena[2], seg.arena[3], seg.arena[0], seg.arena[1]),
        seg.t_apply, a - seg.t_apply, seg.t_end - b, kept, want)
    oh = on_hit(seg)
    if oh is not None:
        line += '  on-hit %.0f%%' % (100 * oh)
    return line


# ------------------------------------------------------------------------------------------ proofs
def verify(seg):
    """Runs the full proof of a built segment and returns (ok, one line)."""
    kind = seg.kind
    ck.set_v(seg.v)
    rect = arena_rect_of(seg.arena, seg.ceiling)
    a, b = seg.window()
    msgs, ok = [], True
    if not seg.attacks:
        ok = False
        msgs.append('EMPTY: the pattern has no attacks')
    if a < seg.t_apply + 0.28:
        ok = False
        msgs.append('STARTS TOO EARLY (%.2f after the arena appears)' % (a - seg.t_apply))
    if b > seg.t_end + 1e-6:
        ok = False
        msgs.append('RUNS PAST THE NEXT CUT by %.2f s' % (b - seg.t_end))
    if seg.arrows:
        r = ck.analyse(seg.arrows, seg.orbs if kind not in ('hop', 'fig8', 'orbit') else [], rect, seg.t_apply, seg.t_end, verbose=False)
        vb = ck.vmin(seg.arrows, [], rect, seg.t_apply, seg.t_end, best=True)
        va = ck.vmin(seg.arrows, [], rect, seg.t_apply, seg.t_end)
        ok &= r['ok']
        msgs.append('arrows: start-anywhere %.1f%%, needs %s of 5.0 u/s (best start) / %s (worst start), narrowest room %.2f u^2' % (
            100 * r['cover'], '%.2f' % vb if vb else '>4.4', '%.2f' % va if va else '>4.4', r['tight'] * ck.RES ** 2))
    if seg.orbs and not seg.arrows:
        r = ck.analyse_orbs(seg.orbs, rect, seg.t_apply)
        vb = ck.vmin_orbs(seg.orbs, rect, seg.t_apply, best=True)
        va = ck.vmin_orbs(seg.orbs, rect, seg.t_apply)
        ok &= r['ok']
        jumps = [math.hypot(x['x'] - y['x'], x['y'] - y['y']) for x, y in zip(seg.orbs[1:], seg.orbs)]
        msgs.append('orbs: %d, start-anywhere %s, needs %s / %s u/s, tightest room %.2f u^2, mean jump %.2f' % (
            len(seg.orbs), r['ok'], '%.2f' % vb if vb else '>4.4', '%.2f' % va if va else '>4.4',
            r['tight'] * ck.RES ** 2, sum(jumps) / max(1, len(jumps))))
    if kind in ('saber1', 'saber2', 'saber3'):
        sl = seg.extra['slacks']
        msgs.append('blocks: %d cut by a planned route, %d colour orbs, tightest slack %.2f s, tilts %s' % (
            len(seg.extra['blocks']), len(seg.extra['orbs_b']), min(sl), sorted({int(round(b_.tilt)) for b_ in seg.extra['blocks']})))
    if kind == 'sliders':
        msgs.append('sliders: %d' % len(seg.extra['sliders']))
    if kind == 'piano':
        tiles = seg.extra['tiles']
        pok, slack = check_piano(tiles)
        ok &= pok
        msgs.append('piano: %d tiles (%d long), every tile reachable %s, tightest slack %.2f s' % (
            len(tiles), sum(1 for t in tiles if t[3]), pok, slack))
    if kind.startswith('gd'):
        info = seg.extra['gd']
        ok &= info['ok']
        msgs.append('gd: %d pieces, survivable %s' % (len(info['chunks']), info['ok']))
    return ok, '   ' + '; '.join(msgs)


# ------------------------------------------------------------------------------------------ write
OUT = os.path.join(BS, 'Stage 02 - Offbeat Theme.asset')
SCENE = os.path.join(ROOT, 'Assets/offbeat3.1.unity')
STAGE02_GUID = '5ac96000093541b3830a52950db4fa1c'      # from 'Stage 02 - Offbeat Theme.asset.meta' (kept as it is)


def load_asset(name):
    txt = open(os.path.join(BS, name + '.asset')).read()
    head, body = txt.split('--- !u!114 &11400000\n')
    return yaml.safe_load(body)['MonoBehaviour']


def assemble(segs):
    """All arena changes and attacks of the run, with the timing rules checked once more."""
    attacks, changes = [], []
    prev_end = 0.0
    for s in segs:
        a, b = s.window()
        assert a >= s.t_apply + 0.28 - 1e-6, '%s starts %.2f s after its arena appears' % (s.name, a - s.t_apply)
        assert b <= s.t_end + 1e-6, '%s runs %.2f s past the next blackout' % (s.name, b - s.t_end)
        assert a >= prev_end, '%s overlaps the pattern before it' % s.name
        prev_end = b
        cx, cy, w, h = s.arena
        changes.append(change(s.name, s.t_cut, cx, cy, w, h, **s.changes_kw))
        for at in s.attacks:
            assert at['startTime'] >= s.t_cut - 1e-6, '%s: an attack is spawned before its blackout' % s.name
            attacks.append(at)
    attacks.sort(key=lambda a: a['startTime'])
    changes.sort(key=lambda c: c['time'])
    return attacks, changes


def write_stage(segs):
    attacks, changes = assemble(segs)
    base = load_asset('Stage 03 - DDR Test')
    d = {k: base[k] for k in base if k not in ('attacks', 'arenaChanges')}
    d['m_Name'] = 'Stage 02 - Offbeat Theme'
    d['stageName'] = 'Offbeat Theme'
    d['stageLength'] = round(T(FIRST_CUT + 960) + 1.2, 1)
    d['musicResource'] = 'Music/OffbeatTheme'
    d['musicOffset'] = 0
    d['playerColours'] = 1
    d['arenaChanges'] = changes
    d['attacks'] = attacks
    head = '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\n'
    body = yaml.dump({'MonoBehaviour': d}, default_flow_style=None, sort_keys=False, width=10000)
    open(OUT, 'w').write(head + body)
    print('wrote %s: %d attacks, %d arena changes, %.1f s' % (os.path.basename(OUT), len(attacks), len(changes), d['stageLength']))
    # the scene plays this stage
    sc = open(SCENE).read()
    lines = sc.split('\n')
    hit = [i for i, l in enumerate(lines) if l.startswith('  stage: {fileID: 11400000, guid: ')]
    assert len(hit) == 1, hit
    lines[hit[0]] = '  stage: {fileID: 11400000, guid: %s, type: 2}' % STAGE02_GUID
    open(SCENE, 'w').write('\n'.join(lines))
    print('scene now plays Stage 02 (line %d)' % (hit[0] + 1))


def main():
    only = None
    if '--only' in sys.argv:
        only = sys.argv[sys.argv.index('--only') + 1].split(',')
    t0 = time.time()
    segs = build_all(only)
    bad = 0
    print()
    for s in segs:
        if only is not None and s.kind not in only:
            continue
        ok, line = verify(s)
        print(s.name, 'OK' if ok else 'FAILED')
        print(line)
        bad += 0 if ok else 1
    print('\n%d patterns, %d failed, built in %.0f s' % (len(segs), bad, time.time() - t0))
    if '--write' in sys.argv:
        if bad or only is not None:
            print('NOT written: %s' % ('some patterns failed' if bad else '--only builds a part of the run'))
        else:
            write_stage(segs)
    return segs, bad


if __name__ == '__main__':
    main()
