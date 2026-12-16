"""Geometry Dash runs for phase 1.  Obstacles are laid on the song's beat; a piece is only kept when
the exact simulator of the game's cube / ship physics (make_gd_test_stage.survivable) still finds a
strike-free way through the whole run from the start."""
from phase1_core import *
import make_gd_test_stage as g
from phase1_patterns import first_step

GD_ARENA = (0.0, 0.0, 12.0, 4.5)


def local_beat(t0, t1):
    """The song's beat (a snare on every step 1, 5, 9 ...) as a straight line fitted through the real beat times
    between t0 and t1: (seconds per beat, time of a beat).  The song drifts up to 50 ms from one steady metronome over
    its whole length, so every section gets its own fit."""
    import numpy as np
    beats = [T(1 + 4 * k) for k in range(0, 260) if t0 - 1.0 <= T(1 + 4 * k) <= t1 + 1.0]
    idx = np.arange(len(beats))
    slope, icpt = np.polyfit(idx, beats, 1)
    return float(slope), float(icpt)


def gd_changes_kw(t0=None, t1=None):
    # the floor / background pulse is on the track's own beat: the snare of every bar line and beat, steps 1, 5, 9...
    if t0 is None:
        return dict(geometryDash=1, gdSpeed=6, gdBeatSeconds=round(g.BEAT, 5), gdBeatOffset=round(T(1), 4))
    beat, off = local_beat(t0, t1)
    return dict(geometryDash=1, gdSpeed=6, gdBeatSeconds=round(beat, 5), gdBeatOffset=round(off, 4))


def first_pulse_step(t):
    s = first_step(t)
    while (s - 16) % 4 != 1:
        s += 1
    return s


def finish(seg, begin, t_end, last, ok_info):
    """Turn the obstacles of g.OBS into attacks of the segment."""
    for o in sorted(g.OBS, key=lambda o: o.spawn):
        seg.attacks.append(attack('GD ' + o.name, 4, o.spawn, 1, 0.0, o.elev, o.tw, o.th,
                                  gdKind=o.kind, gdVariant=o.variant, gdCeiling=1 if o.ceiling else 0))
    seg.vis = [min(o.spawn for o in g.OBS), last + 0.8]
    seg.hits = [o.arrival for o in sorted(g.OBS, key=lambda o: o.arrival)]
    seg.extra['gd'] = ok_info
    seg.changes_kw = gd_changes_kw(begin, t_end)


def try_chunks(begin, limit, s_first, plan, verbose=False):
    """plan = list of lists of candidate chunks; a chunk is (width_in_steps, fn) where fn(step) adds
    obstacles.  For each entry the first candidate that keeps the run survivable (and fits before
    `limit`) is kept; the position advances by that chunk's width."""
    g.OBS.clear()
    s = s_first
    kept = []
    for cands in plan:
        done = False
        for (width, fn, label) in cands:
            n0 = len(g.OBS)
            fn(s)
            new = g.OBS[n0:]
            last = max(o.arrival for o in g.OBS)
            if last + 0.8 > limit:
                del g.OBS[n0:]
                continue
            ok, when, widest = g.survivable(begin, last + 0.8)
            if ok:
                kept.append((s, label))
                s += width
                done = True
                break
            del g.OBS[n0:]
        if not done:
            s += 4
            if verbose:
                print('    nothing fits at step', s)
    return kept


# ----------------------------------------------------------------------------- cube run
def cube_chunks(width_scale=1.0):
    A = g.add
    sp1 = (8, lambda s: A('Spike', s), 'spike')
    sp2 = (12, lambda s: (A('Spike', s), A('Spike', s + 4)), 'double spike')
    sp3 = (12, lambda s: (A('Spike', s), A('Spike', s + 3), A('Spike', s + 6)), 'triple spike')
    tiny = (12, lambda s: A('TinySpike', s, tiles_w=3), 'tiny row')
    carpet = (12, lambda s: A('LittleSpikes', s, tiles_w=3, variant=0), 'carpet')
    medium = (12, lambda s: A('MediumSpikes', s, tiles_w=2, variant=1), 'medium spikes')
    blk = (12, lambda s: (A('Block', s), A('Spike', s + 4)), 'block + spike')
    blk3 = (12, lambda s: A('Block', s, tiles_w=3), 'long block')
    half = (12, lambda s: (A('HalfBlock', s, tiles_w=2), A('Spike', s + 6)), 'half block + spike')
    gap2 = (10, lambda s: A('Gap', s, tiles_w=2), 'gap')
    gap3 = (12, lambda s: A('Gap', s, tiles_w=3), 'wide gap')
    gap_sp = (14, lambda s: (A('Gap', s, tiles_w=2), A('Spike', s + 7)), 'gap + spike')
    pad = (14, lambda s: (A('JumpPad', s), A('LittleSpikes', s + 6, tiles_w=3, variant=1)), 'pad + spikes')
    orb = (12, lambda s: (A('JumpOrb', s, elev=1.6), A('Spike', s)), 'orb over spike')
    stair = (18, lambda s: (A('Spike', s), A('Block', s + 5), A('Gap', s + 11, tiles_w=2)), 'spike, block, gap')
    pillars = (36, lambda s: _scene(s, [('LittleSpikes', 3, 1, 0), ('Block', 2, 1, 0), ('MediumSpikes', 2, 1, 1),
                                         ('Block', 2, 2, 0), ('LittleSpikes', 2, 1, 2), ('Block', 2, 3, 0),
                                         ('LittleSpikes', 2, 1, 1), ('Block', 2, 2, 0), ('MediumSpikes', 2, 1, 0),
                                         ('Block', 2, 1, 0)]), 'climbing pillars')
    C = dict(sp1=sp1, sp2=sp2, sp3=sp3, tiny=tiny, carpet=carpet, medium=medium, blk=blk, blk3=blk3,
             half=half, gap2=gap2, gap3=gap3, gap_sp=gap_sp, pad=pad, orb=orb, stair=stair, pillars=pillars)
    if width_scale != 1.0:      # closer together: the exact simulator still has to find a strike-free run
        C = {k: (max(6, int(round(w * width_scale))), fn, lab) for k, (w, fn, lab) in C.items()}
    return C


def _scene(step, parts):
    t0 = T(step)
    cum = 0
    for kind, w, h, v in parts:
        g.add(kind, 0, tiles_w=w, tiles_h=h, variant=v, at=t0 + (cum + w / 2) * g.TILE / g.SPEED)
        cum += w


def build_cube(seg, t_apply, t_end, order, name='GD', verbose=False, width_scale=1.0):
    """order = list of chunk names (a name may be followed by fall-backs, e.g. 'sp3|sp2|sp1')."""
    C = cube_chunks(width_scale)
    begin = t_apply
    s_first = first_pulse_step(begin + 2.0)
    plan = [[C[n] for n in item.split('|')] for item in order]
    kept = try_chunks(begin, t_end - 0.05, s_first, plan, verbose)
    last = max(o.arrival for o in g.OBS)
    ok, when, widest = g.survivable(begin, last + 0.8)
    assert ok, 'GD cube run is not survivable'
    finish(seg, begin, t_end, last, dict(ok=ok, widest=widest, chunks=kept))
    return kept


# ----------------------------------------------------------------------------- ship run
def _gate(at, floor_t, ceil_t, w=2):
    g.add('Block', 0, tiles_w=w, tiles_h=floor_t, at=at)
    g.add('Block', 0, tiles_w=w, tiles_h=ceil_t, ceiling=True, at=at)


def _spikes(at, w=4):
    g.add('Spike', 0, tiles_w=w, at=at)
    g.add('Spike', 0, tiles_w=w, ceiling=True, at=at)


def build_ship(seg, t_apply, t_end, gates, name='GD ship', verbose=False, lead_in=2.2):
    """gates = list of entries; each entry is a list of candidates (kind, params, spacing seconds):
    ('gate', (floor, ceil, width)) or ('spikes', (width,)).  Candidates are tried in order."""
    begin = t_apply
    g.OBS.clear()
    tp = begin + lead_in
    g.add('PortalShip', 0, at=tp)
    x = tp + 2.2
    kept = []
    limit = t_end - 0.05
    for cands in gates:
        done = False
        for kind, params, spacing in cands:
            n0 = len(g.OBS)
            if kind == 'gate':
                _gate(x, *params)
            else:
                _spikes(x, *params)
            last = max(o.arrival for o in g.OBS)
            if last + 0.8 > limit:
                del g.OBS[n0:]
                continue
            ok, when, widest = g.survivable(begin, last + 0.8, beam=500)
            if ok:
                kept.append((kind, params, round(x - tp, 2)))
                x += spacing
                done = True
                break
            del g.OBS[n0:]
        if not done and verbose:
            print('    no gate fits at %.2f' % (x - tp))
    last = max(o.arrival for o in g.OBS)
    ok, when, widest = g.survivable(begin, last + 0.8, beam=700)
    assert ok, 'GD ship run is not survivable'
    finish(seg, begin, t_end, last, dict(ok=ok, widest=widest, chunks=kept))
    return kept
