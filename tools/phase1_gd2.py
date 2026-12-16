"""Geometry Dash sections for phase 1, written phrase by phrase on the song's own hits.

A section is a script: 'a block hop pressed on step 193', 'stairs pressed on 209', 'the ship corridor from step
641 to 690'.  Every phrase is a recipe: a few obstacles placed so that a jump PRESSED on the song's hit (the
step the script names) carries the cube over them (the cube leaves the floor on the beat, lands a beat later).
The exact simulator of the game's cube / ship physics (make_gd_test_stage) then has to confirm two things:

  * the run can be cleared (some way of holding / releasing W gets through without a strike), and
  * it can be cleared pressing W ONLY on the song's hits (steps where the drums play, +-0.06 s): so the
    rhythm of the song really is the solution, not just an accident of the layout.

A recipe that does not pass is replaced by the next simpler one in its fall-back list.  The scenery is the real
game's: the floor glow and the background flash on the song's beat (the track's pulse), pylons hang from the
ceiling on the bar lines.
"""
from phase1_core import *
import make_gd_test_stage as g
from phase1_gd import first_pulse_step, finish, gd_changes_kw
import phase1_music as pm

TILE, SP = g.TILE, g.SPEED
LEAD = 0.25                          # a jump pressed on a hit carries the cube over what crosses it 0.25 s later
STEP = 0.142937


def hz(kind, p, w=1, h=1, elev=0.0, ceiling=False, variant=0, extra=0.0):
    return g.add(kind, 0, tiles_w=w, tiles_h=h, elev=elev, ceiling=ceiling, variant=variant, at=T(p) + LEAD + extra)


def _pad_carpet(p, v=0):
    g.add('JumpPad', 0, at=T(p))                       # the pad throws the cube up on the hit (no key needed)
    g.add('LittleSpikes', 0, tiles_w=4, variant=v, at=T(p) + 0.35)


def _orb_gap(p, v=0):
    g.add('Gap', 0, tiles_w=7, at=T(p) + 0.30 + 7 / 2 * TILE / SP)
    g.add('JumpOrb', 0, elev=-1.0, at=T(p) + 4 * STEP)  # jump before the edge, tap again in the orb (down in the pit) on the next beat


# name -> (function(step, variant), steps after the first press at which W is pressed again)
RECIPES = {
    'spike': (lambda p, v=0: hz('Spike', p), [0]),
    'double': (lambda p, v=0: hz('Spike', p, w=2), [0]),
    'triple': (lambda p, v=0: hz('Spike', p, w=3), [0]),
    'tiny3': (lambda p, v=0: hz('TinySpike', p, w=3), [0]),
    'carpet3': (lambda p, v=0: hz('LittleSpikes', p, w=3, variant=v), [0]),
    'carpet4': (lambda p, v=0: hz('LittleSpikes', p, w=4, variant=v), [0]),
    'medium2': (lambda p, v=0: hz('MediumSpikes', p, w=2, variant=1 + v % 2), [0]),
    'medium3': (lambda p, v=0: hz('MediumSpikes', p, w=3, variant=1 + v % 2), [0]),
    'half3': (lambda p, v=0: hz('HalfBlock', p, w=3), [0]),
    'gap3': (lambda p, v=0: hz('Gap', p, w=3), [0]),
    'gap4': (lambda p, v=0: hz('Gap', p, w=4), [0]),
    'block3': (lambda p, v=0: hz('Block', p, w=3), [0]),
    'block_spike': (lambda p, v=0: (hz('Block', p, w=3), hz('Spike', p + 7)), [0, 7]),
    'block_double': (lambda p, v=0: (hz('Block', p, w=3), hz('Spike', p + 8, w=2)), [0, 8]),
    'half_spike': (lambda p, v=0: (hz('HalfBlock', p, w=3), hz('Spike', p + 6)), [0, 6]),
    'stairs': (lambda p, v=0: (hz('Block', p, w=3), hz('Block', p + 8, w=3, h=2)), [0, 8]),
    'stairs4': (lambda p, v=0: (hz('Block', p, w=4), hz('Block', p + 8, w=4, h=2)), [0, 8]),
    'spike_gap_spike': (lambda p, v=0: (hz('Spike', p), hz('Gap', p + 4, w=2), hz('Spike', p + 8)), [0, 4, 8]),
    'hop2': (lambda p, v=0: (hz('Spike', p), hz('Spike', p + 4)), [0, 4]),
    'hop3': (lambda p, v=0: (hz('Spike', p), hz('Spike', p + 4), hz('Spike', p + 8)), [0, 4, 8]),
    'pad_carpet': (_pad_carpet, []),
    'orb_gap': (_orb_gap, [0, 4]),
}


def hit_windows(steps, before=0.06, after=0.07):
    ts = sorted(T(s) for s in steps)

    def ok(tt):
        import bisect
        i = bisect.bisect_left(ts, tt - after)
        return i < len(ts) and ts[i] <= tt + before
    return ok


def song_hits(s0, s1):
    """Every step of [s0, s1) where the drums really hit (kick / snare / clap), the places W may be pressed."""
    return [s for s in range(s0, s1) if max(pm.WEIGHTS[k] * pm.rh.S[k][s] for k in ('kick', 'snare', 'clap')) >= 0.45
            or (s - 1) % 4 == 0]


def _survivable(begin, last, beam=700, press=None):
    g.PRESS_OK = press
    try:
        return g.survivable(begin, last + 0.8, beam=beam)
    finally:
        g.PRESS_OK = None


def _fits(limit, begin, press, kept, name, p, v, verbose):
    """Add the recipe; keep it if the run is still clearable (on the hits too)."""
    fn, presses = RECIPES[name]
    n0 = len(g.OBS)
    fn(p, v)
    last = max(o.arrival for o in g.OBS)
    if last + 0.8 > limit:
        del g.OBS[n0:]
        return False
    ok1 = _survivable(begin, last)[0]
    ok2 = ok1 and _survivable(begin, last, press=press)[0]
    if ok2:
        kept.append((p, name))
        return True
    del g.OBS[n0:]
    if verbose:
        print('    %s at %d: %s' % (name, p, 'not clearable' if not ok1 else 'not clearable on the hits'))
    return False


def pylon(p):
    """Scenery: a pylon hangs from the ceiling on the step p (it only decorates, nothing to jump)."""
    g.add('Pylon', 0, ceiling=True, at=T(p))


def build_gd_song(seg, t_apply, t_end, script, name='GD', verbose=False, hits=None, pylons=()):
    """script = list of (recipe or 'a|b|c' fall-backs, first step pressed [, variant]) or
    ('ship', first step, last step, dict(...)) or ('portal_cube', step)."""
    begin = t_apply
    limit = t_end - 0.05
    g.OBS.clear()
    kept = []
    if hits is None:
        hits = song_hits(first_pulse_step(begin), first_pulse_step(t_end))
    press = hit_windows(hits)
    for item in script:
        if item[0] == 'ship':
            _, s0, s1, kw = item
            ship_corridor(begin, limit, press, kept, s0, s1, verbose=verbose, **kw)
            continue
        if item[0] == 'portal_cube':
            g.add('PortalCube', 0, at=T(item[1]))
            last = max(o.arrival for o in g.OBS)
            ok = _survivable(begin, last, beam=700)[0]
            if not ok:
                g.OBS.pop()
            else:
                kept.append((item[1], 'portal_cube'))
            continue
        names, p = item[0].split('|'), item[1]
        v = item[2] if len(item) > 2 else 0
        done = False
        for nm in names:
            if _fits(limit, begin, press, kept, nm, p, v, verbose):
                done = True
                break
        if not done and verbose:
            print('    nothing fits at step', p)
    for p in pylons:
        if T(p) - (g.MAXX + 0.4 - g.PX) / g.SPEED >= begin:
            pylon(p)
    last = max(o.arrival for o in g.OBS)
    ok, when, widest = g.survivable(begin, last + 0.8, beam=700)
    assert ok, 'GD section is not survivable'
    finish(seg, begin, t_end, last, dict(ok=ok, widest=widest, chunks=kept))
    pressed = []
    for p, nm in kept:
        if nm in RECIPES:
            pressed.extend(p + d for d in RECIPES[nm][1])
    seg.extra['kept'] = [(p, 0) for p in sorted(set(pressed))]
    seg.extra['wanted'] = len([i for i in script if i[0] != 'ship' and i[0] != 'portal_cube']) + sum(
        1 for i in script if i[0] == 'ship')
    return kept


# ----------------------------------------------------------------------------- the ship corridor
def ship_corridor(begin, limit, press, kept, s0, s1, layers=('bass', 'mid'), spacing=4, gap=3, width=3, portal=True,
                  wave=8, follow=0.4, max_step=1, back_portal=False, verbose=False):
    """A cave with a gate every `spacing` steps from s0 to s1.  The gap between the floor block and the ceiling
    block moves up and down in a wave of `wave` gates, bent by the melody of `layers` (`follow` = how much; a high
    note pulls the gap up), by at most `max_step` tiles from one gate to the next.  The whole cave is tried
    at once; if the ship cannot fly it the moves are made smaller, then the end of the cave is cut off."""
    import math as _m
    total = 6                                   # the cave is six tiles high
    span = total - gap
    steps = list(range(s0, s1 + 1, spacing))
    ranks = pm.pitch_rank(steps, layers, reach=2)

    def contour(step_cap, wave_amp):
        out, last_r = [], 0.5
        for k, (s, r) in enumerate(zip(steps, ranks)):
            if r is None:
                r = last_r
            last_r = r
            w = 0.5 - 0.5 * _m.cos(2 * _m.pi * k / wave)            # starts low, goes up and down
            x = 0.5 + wave_amp * ((1 - follow) * (w - 0.5) + follow * (r - 0.5))
            want = int(round(max(0.0, min(1.0, x)) * span))
            if k == 0:
                want = 0
            elif out:
                want = max(out[-1] - step_cap, min(out[-1] + step_cap, want))
            out.append(want)
        return out

    def place(fts, upto):
        n0 = len(g.OBS)
        if portal:
            g.add('PortalShip', 0, at=T(s0) - 0.9)
        for s, ft in list(zip(steps, fts))[:upto]:
            ct = total - gap - ft
            if ft > 0:
                g.add('Block', 0, tiles_w=width, tiles_h=ft, at=T(s))
            if ct > 0:
                g.add('Block', 0, tiles_w=width, tiles_h=ct, ceiling=True, at=T(s))
        return n0

    for step_cap, amp in ((max_step, 1.0), (max_step, 0.7), (1, 0.5), (1, 0.0)):
        fts = contour(step_cap, amp)
        upto = len(steps)
        while upto >= 4:
            n0 = place(fts, upto)
            last = max(o.arrival for o in g.OBS)
            if last + 0.8 <= limit and _survivable(begin, last, beam=700)[0]:
                kept.append((s0, 'portal_ship'))
                for s, ft in list(zip(steps, fts))[:upto]:
                    kept.append((s, 'gate %d' % ft))
                if verbose:
                    print('    ship corridor: %d gates, moves <= %d, amplitude %.1f, heights %s' % (upto, step_cap, amp, fts[:upto]))
                return
            del g.OBS[n0:]
            upto -= 2
    if verbose:
        print('    ship corridor: nothing fits')
