#!/usr/bin/env python3
"""Writes 'Stage 02 - Offbeat Theme': PHASE 1, the whole Offbeat Theme (2:20) as a run of short,
abrupt patterns in the style of a Sans fight: the screen goes black, the box changes shape, a new
attack starts, and a few seconds later it all changes again.

Every pattern is ONE of the real minigames and nothing else - no invented attacks:

  Osu orbs      circles laid out as an osu map does it: a shape you can follow (flowing stream, zig-zag,
                triangle / square / star, spiral, big jumps), spread over the whole box, never on top of
                each other, one circle per real kick / snare hit
  Osu sliders   a chain of sliders, each one starting close to where the last one ended
  Beat Saber    blocks that appear on a beat and run out on a beat, in a flowing line, cut in the
                direction they point (tilted any amount), red and blue with colour orbs in between
  DDR           arrows rising through four lanes onto the grey arrows: mostly single steps (stairs,
                trills), a jump on an accent, holds
  Piano Tiles   tiles falling through four columns, long tiles held
  Geometry Dash the cube / the real obstacles on the beat grid

Each pattern is built on the song's own beat (hits come from the drums that are actually playing, see
phase1_rhythm.py) and is only kept where the fairness proof finds a way through it
(phase1_check.py / phase1_blocks.py / make_gd_test_stage.py):

  DDR / orbs   a way through from ANY spot in the box, at a player much slower than the real one
  blocks       a route that cuts every block from the right side with the right colour,
               lands every colour orb and never touches an uncut block
  sliders      every head reachable in time, the ball slower than the keys can follow
  piano        every tile reachable from the last one in time
  geometry     the game's own jump physics, simulated, finds a strike-free run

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
from phase1_sliders import build_slider_flow
from phase1_gd import build_cube, build_ship, GD_ARENA
from phase1_blocks import build_blocks
from phase1_osu import build_osu

WIDE = (0.0, 0.0, 12.0, 7.0)
MID = (0.0, 0.0, 8.0, 5.0)
SMALL = (0.0, 0.0, 5.0, 5.0)
TALL = (0.0, 1.0, 5.0, 9.0)
NARROW = (0.0, 1.0, 4.0, 8.0)
SHORT = (0.0, 0.0, 12.0, 4.0)
SQUARE = (0.0, 0.0, 6.0, 6.0)
NORMAL_W = (0.0, 0.0, 8.0, 7.0)
FIRST_CUT = 17            # the first blackout: step 17 (the pulse step just after the song's first phrase starts)


# ------------------------------------------------------------------------------------------ the builders
def osu(shape, level=4, min_gap=3, seed=0, lead=1.0, who=None, slack=1.0, **kw):
    def f(seg, a, e):
        build_osu(seg, a, e, shape, seg.name, level=level, min_gap=min_gap, seed=seed, lead=lead, who=who, slack=slack, **kw)
    return f


SLIDERS = ['arc', 'line', 's_curve', 'zig', 'loop', 'corner', 'wander', 'ping', 'star', 'long_s']


def sliders(order, speed=3.9, scale=2.2, seed=1):
    def f(seg, a, e):
        build_slider_flow(seg, a, e, order, seg.name, speed=speed, scale=scale, seed=seed)
    return f


def saber(n=5, seed=11, size=1.2, secs=7.5, first=RED):
    other = BLUE if first == RED else RED

    def f(seg, a, e):
        ph = lambda c: dict(colour=c, n=n, style='stream', size=(size, size), secs=secs)
        build_blocks(seg, a, e, [ph(first), ph(other), ph(first), ph(other), ph(first)], seg.name, level=1, min_gap=4,
                     seed=seed, attempts=2, beam=5)
    return f


def ddr(sp, style, level=3, hold_every=0, min_gap=2):
    def f(seg, a, e):
        build_ddr(seg, a, e, sp, level, style, seg.name, hold_every=hold_every, min_gap=min_gap)
    return f


def piano(level, style, seed=5, hold_every=0):
    def f(seg, a, e):
        build_piano(seg, a, e, level, style, seg.name, seed=seed, hold_every=hold_every)
    return f


GD_ORDER = ['sp3|sp2|sp1', 'gap_sp|gap2', 'blk|sp1', 'carpet|sp1', 'orb|sp1', 'stair|sp2|sp1', 'sp3|sp2',
            'pad|sp1', 'half|sp1', 'gap3|gap2', 'tiny|sp1', 'medium|sp1', 'sp3|sp2', 'blk3|sp1', 'sp2|sp1',
            'pillars|blk', 'sp3|sp1', 'stair|sp1']


def gd(shift=0, width_scale=0.8):
    def f(seg, a, e):
        order = GD_ORDER[shift:] + GD_ORDER[:shift]
        build_cube(seg, a, e, order * 2, width_scale=width_scale)
    return f


# (key, name, steps, arena, builder, proof speed).  The proof speed is the speed of the slowest player
# the pattern is still possible for (the real player moves at 5.0): a lower number is a harder pattern.
PLAN = [
    ('osu1', 'Kick stream', 48, WIDE, osu('flow', seed=1), 3.6),
    ('ddr1', 'DDR stairs', 40, DDRA, ddr(7.5, 'stairs', level=3), 3.5),
    ('saber1', 'Saber stream', 56, MID, saber(5, 11), 4.0),
    ('piano1', 'Piano stairs', 56, PIANO_BOARD, piano(4, 'stairs', 7, 6), 3.8),
    ('osu2', 'Zig-zag', 32, MID, osu('zigzag', seed=2), 3.7),
    ('sl1', 'Slider chain', 72, WIDE, sliders(SLIDERS[:7], 3.9, 2.2, 1), 3.9),
    ('gd1', 'GD cube', 56, GD_ARENA, gd(0), 4.4),
    ('ddr2', 'DDR trill', 40, DDRA, ddr(8.0, 'trill', level=4), 3.5),
    ('osu3', 'Big jumps', 40, MID, osu('jumps', level=4, min_gap=4, seed=3, smax=4.2), 3.9),
    ('saber2', 'Saber stream II', 64, WIDE, saber(5, 21, 1.2, 7.5, BLUE), 4.2),
    ('osu4', 'Burst', 24, SMALL, osu('bounce', level=3, min_gap=3, seed=4, lead=0.8), 4.0),
    ('piano2', 'Piano trill', 48, PIANO_BOARD, piano(4, 'trill', 9, 0), 4.0),
    ('ddr3', 'DDR jumps', 40, DDRA, ddr(8.0, 'jumpy2', level=4, hold_every=0), 3.5),
    ('sl2', 'Slider chain II', 48, MID, sliders(SLIDERS[2:9], 3.9, 1.5, 2), 4.1),
    ('osu5', 'Star', 40, SQUARE, osu('star', seed=5), 4.2),
    ('gd2', 'GD cube II', 72, GD_ARENA, gd(6, 0.8), 4.4),
    ('saber3', 'Saber stream III', 56, NORMAL_W, saber(5, 31, 1.2), 4.2),
    ('ddr4', 'DDR fast stairs', 48, DDRA, ddr(8.5, 'stairs', level=4, hold_every=6), 3.5),
    ('osu6', 'Spiral', 40, WIDE, osu('spiral', seed=6), 4.3),
    ('osu7', 'Finale', 40, WIDE, osu('flow', level=4, min_gap=3, seed=7), 4.4),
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
        r = ck.analyse(seg.arrows, [], rect, seg.t_apply, seg.t_end, verbose=False)
        vb = ck.vmin(seg.arrows, [], rect, seg.t_apply, seg.t_end, best=True)
        va = ck.vmin(seg.arrows, [], rect, seg.t_apply, seg.t_end)
        ok &= r['ok']
        msgs.append('arrows: start-anywhere %.1f%%, needs %s of 5.0 u/s (best start) / %s (worst start), narrowest room %.2f u^2' % (
            100 * r['cover'], '%.2f' % vb if vb else '>4.4', '%.2f' % va if va else '>4.4', r['tight'] * ck.RES ** 2))
    if seg.orbs and not seg.arrows and kind.startswith('osu'):
        r = ck.analyse_orbs(seg.orbs, rect, seg.t_apply)
        vb = ck.vmin_orbs(seg.orbs, rect, seg.t_apply, best=True)
        va = ck.vmin_orbs(seg.orbs, rect, seg.t_apply)
        ok &= r['ok']
        jumps = [math.hypot(x['x'] - y['x'], x['y'] - y['y']) for x, y in zip(seg.orbs[1:], seg.orbs)]
        msgs.append('orbs: %d, start-anywhere %s, needs %s / %s u/s, tightest room %.2f u^2, mean jump %.2f' % (
            len(seg.orbs), r['ok'], '%.2f' % vb if vb else '>4.4', '%.2f' % va if va else '>4.4',
            r['tight'] * ck.RES ** 2, sum(jumps) / max(1, len(jumps))))
    if kind.startswith('saber'):
        sl = seg.extra['slacks']
        msgs.append('blocks: %d cut by a planned route, %d colour orbs, tightest slack %.2f s, tilts %s' % (
            len(seg.extra['blocks']), len(seg.extra['orbs_b']), min(sl), sorted({int(round(b_.tilt)) for b_ in seg.extra['blocks']})))
    if kind.startswith('sl'):
        msgs.append('sliders: %d' % len(seg.extra['sliders']))
    if kind.startswith('piano'):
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
    d['recentrePlayerOnArenaChange'] = 1      # every new box starts with the player in its middle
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
