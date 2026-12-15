"""Slider chains for phase 1 (osu sliders: land the head circle, then follow the ball along its
track).  The track maths is the same as Assets/Scripts/OffbeatSlider.cs (see
make_slider_test_stage.py).  A chain is fair when, for every slider,
  * the whole track stays inside the arena (with the player's inset),
  * the ball is slower than the player can track (8-direction keys: about 0.9 of the proof speed),
  * the player can reach the next head from where the last slider ended in time, at the slow proof
    speed and with a reaction margin - and the first head can be reached from any start spot.
"""
import math
from phase1_core import *
import make_slider_test_stage as sl

HEAD = 1.5                 # head / ball picture size
HEAD_R = 0.75              # radius the player must stay within
PROOF_R = 0.55             # radius used by the proof (leaves room to spare)
APPROACH = 1.0
REACT = 0.22
TRACK_SPEED_MAX = 0.9 * ck.V      # the ball may never be faster than this (3.96)

# slider shapes in arena-relative units (-1..1 on both axes); (shape, points, repeats)
SHAPES = dict(
    line=('Linear', [(-0.9, -0.55), (0.1, -0.55)], 0),
    arc=('Arc', [(-0.8, 0.2), (0.0, 0.9), (0.8, 0.1)], 0),
    s_curve=('Bezier', [(0.85, -0.75), (0.25, 0.05), (-0.3, -0.95), (-0.85, 0.0)], 0),
    corner=('Bezier', [(-0.9, 0.7), (-0.45, -0.55), (-0.45, -0.55), (0.0, 0.75), (0.45, -0.55)], 0),
    zig=('Linear', [(-0.85, -0.6), (-0.4, 0.1), (-0.85, 0.5), (-0.4, 0.9)], 0),
    loop=('Arc', [(0.0, 0.8), (0.55, 0.0), (0.0, -0.8)], 1),
    ping=('Linear', [(-0.8, 0.0), (0.8, 0.0)], 2),
    wander=('Catmull', [(0.2, -0.6), (0.75, -0.1), (0.8, 0.6), (0.3, 0.8), (-0.15, 0.2)], 0),
    star=('Linear', [(0.0, 0.85), (0.5, -0.75), (-0.8, 0.25), (0.8, 0.25), (-0.5, -0.75), (0.0, 0.85)], 0),
    long_s=('Bezier', [(-0.9, -0.8), (-0.4, 0.9), (0.4, -0.9), (0.9, 0.8)], 0),
)


def scaled(name, arena, flip_x=False, flip_y=False, shrink=1.0):
    shape, pts, reps = SHAPES[name]
    cx, cy, w, h = arena
    ax, ay = (w / 2 - 0.85) * shrink, (h / 2 - 0.8) * shrink
    out = []
    for (u, v) in pts:
        u = -u if flip_x else u
        v = -v if flip_y else v
        out.append((round(cx + u * ax, 3), round(cy + v * ay, 3)))
    return shape, out, reps


def inside(dense, arena):
    cx, cy, w, h = arena
    x0, x1, y0, y1 = cx - w / 2 + 0.6, cx + w / 2 - 0.6, cy - h / 2 + 0.6, cy + h / 2 - 0.6
    return all(x0 <= p[0] <= x1 and y0 <= p[1] <= y1 for p in dense)


def build_sliders(seg, t_apply, t_end, order, name, speed=3.5, colours=(GREEN, YELLOW), verbose=False,
                  pulse_only=True, shrink=1.0):
    """order = list of (shape name, flip_x, flip_y)."""
    assert speed <= TRACK_SPEED_MAX + 1e-9
    cx, cy, w, h = seg.arena
    far = math.hypot(w / 2, h / 2)
    prev_end, prev_time = None, t_apply
    made = []
    for k, (nm, fx, fy) in enumerate(order):
        shape, pts, reps = scaled(nm, seg.arena, fx, fy, shrink)
        dense, L = sl.track(sl.SHAPES[shape], pts)
        if not inside(dense, seg.arena):
            # shrink until it fits
            for sh in (0.92, 0.84, 0.76):
                shape, pts, reps = scaled(nm, seg.arena, fx, fy, sh)
                dense, L = sl.track(sl.SHAPES[shape], pts)
                if inside(dense, seg.arena):
                    break
        assert inside(dense, seg.arena), (nm, seg.arena)
        total = L * (reps + 1) / speed
        head = dense[0]
        if prev_end is None:
            need_t = t_apply + max(0.30 + APPROACH, (far - PROOF_R) / ck.cur_v() + 0.1)
        else:
            gap = max(0.0, sl.dist(prev_end, head) - PROOF_R - HEAD_R * 0.5) / ck.cur_v() + REACT
            need_t = prev_time + gap
        s = first = None
        from phase1_patterns import first_step
        s = first_step(need_t)
        while pulse_only and ((s - 16) % 4 != 1 or rh.strength(s, rh.INST) < 0.5):
            s += 1       # the song's own pulse, on a step where something is really played
        hit = T(s)
        end = hit + total
        if end > t_end - 0.55:
            if verbose:
                print('    slider %s does not fit (ends %.2f, limit %.2f)' % (nm, end, t_end - 0.55))
            continue
        end_pos = dense[-1] if reps % 2 == 0 else dense[0]
        col = colours[k % len(colours)]
        p0 = pts[0]
        rel = [{'x': round(p[0] - p0[0], 4), 'y': round(p[1] - p0[1], 4)} for p in pts]
        seg.attacks.append(attack('%s %s %d' % (name, nm, s), 5, hit - APPROACH, APPROACH + total + 0.5,
                                  p0[0], p0[1], HEAD, HEAD, movementStartDelay=APPROACH, movementType=1,
                                  movementSpeed=speed, straightPath=rel, circleRadius=HEAD_R, color=col,
                                  sliderShape=sl.SHAPES[shape], sliderRepeats=reps))
        made.append(dict(name=nm, step=s, hit=hit, end=end, length=L, reps=reps, head=head, tail=end_pos))
        seg.hits.append(hit)
        prev_end, prev_time = end_pos, end
    if made:
        seg.vis = [made[0]['hit'] - APPROACH, made[-1]['end'] + 0.5]
    seg.extra['sliders'] = made
    seg.extra['kept'] = [(m_['step'], 0) for m_ in made]
    seg.extra['wanted'] = len(order)
    return made
