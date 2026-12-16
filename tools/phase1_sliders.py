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


# ------------------------------------------------------------------------------ chains that flow
def _rot(p, deg):
    r = math.radians(deg)
    return (p[0] * math.cos(r) - p[1] * math.sin(r), p[0] * math.sin(r) + p[1] * math.cos(r))


def placed(name, head, rot, flip, scale):
    """The slider shape `name`, scaled to `scale` world units per shape unit, turned by `rot` degrees,
    flipped, with its head at `head`."""
    shape, pts, reps = SHAPES[name]
    rel = [(p[0] * scale - pts[0][0] * scale, p[1] * scale - pts[0][1] * scale) for p in pts]
    if flip:
        rel = [(-x, y) for x, y in rel]
    rel = [_rot(p, rot) for p in rel]
    return shape, [(round(head[0] + x, 3), round(head[1] + y, 3)) for x, y in rel], reps


def build_slider_flow(seg, t_apply, t_end, order, name, speed=3.9, scale=2.2, colours=(GREEN, YELLOW), seed=0,
                      min_track_gap=1.5, verbose=False):
    """Sliders the way osu maps them: each one starts close to where the last one ended, so you flow from
    one to the next; the next head's ring appears while you are still following the ball.
    order = list of slider shape names (each is tried at every turn / flip / hand-over spot)."""
    import random
    rng = random.Random(seed)
    assert speed <= TRACK_SPEED_MAX + 1e-9
    from phase1_patterns import first_step
    cx, cy, w, h = seg.arena
    far = math.hypot(w / 2, h / 2)
    prev_end, prev_time, prev_dense = None, t_apply, []
    made = []
    for k, nm in enumerate(order):
        cands = []
        if prev_end is None:
            heads = [(cx + dx * 0.9, cy + dy * 0.9) for dx in (-3.0, -1.5, 0.0, 1.5, 3.0) for dy in (-1.5, 0.0, 1.5)]
        else:
            heads = [(prev_end[0] + rho * math.cos(math.radians(psi)), prev_end[1] + rho * math.sin(math.radians(psi)))
                     for rho in (1.2, 1.7, 2.3) for psi in range(0, 360, 30)]
        for head in heads:
            for rot in range(0, 360, 30):
                for flip in (False, True):
                    shape, pts, reps = placed(nm, head, rot, flip, scale)
                    dense, L = sl.track(sl.SHAPES[shape], pts)
                    if not inside(dense, seg.arena):
                        continue
                    if prev_dense:
                        dmin = min(math.hypot(a[0] - b[0], a[1] - b[1]) for a in dense[::3] for b in prev_dense[::3])
                        if dmin < min_track_gap:
                            continue
                    else:
                        dmin = 0.0
                    total = L * (reps + 1) / speed
                    if not (0.55 <= total <= 3.4):
                        continue
                    cands.append((rng.random() + (0.15 if prev_end is not None and dist_(head, prev_end) < 2.4 else 0.0), shape, pts, reps, dense, L, total))
        if not cands:
            if verbose:
                print('    slider %s: no placement' % nm)
            continue
        cands.sort(key=lambda c: -c[0])
        done = False
        for (sc_, shape, pts, reps, dense, L, total) in cands[:40]:
            head = dense[0]
            if prev_end is None:
                need_t = t_apply + max(0.30 + APPROACH, (far - PROOF_R) / ck.cur_v() + 0.1)
            else:
                gap = max(0.0, dist_(prev_end, head) - PROOF_R - HEAD_R * 0.5) / ck.cur_v() + REACT
                need_t = prev_time + gap
            s = first_step(need_t)
            # the head lands on a step where the song really hits (a kick / snare / bass hit, or the pulse)
            while not (rh.strength(s, rh.LOW) >= 0.75 or ((s - 16) % 4 == 1 and rh.strength(s, rh.INST) >= 0.5)):
                s += 1
            hit = T(s)
            end = hit + total
            if end > t_end - 0.55:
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
            prev_end, prev_time, prev_dense = end_pos, end, dense
            done = True
            break
        if not done and verbose:
            print('    slider %s does not fit' % nm)
    if made:
        seg.vis = [made[0]['hit'] - APPROACH, made[-1]['end'] + 0.5]
    seg.extra['sliders'] = made
    seg.extra['kept'] = [(m_['step'], 0) for m_ in made]
    seg.extra['wanted'] = len(order)
    return made


def dist_(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


# ------------------------------------------------------------------- sliders that keep time with the song
# The ball's progress through the track follows a smooth curve (a monotone cubic, eased to a near stop on every
# beat) through (seconds, fraction of the track) keys.  This is the same maths as KeyedProgress /
# BuildKeys in Assets/Scripts/OffbeatSlider.cs; unity_check/osu_bs_test.cs checks they agree.
KEY_FLOW = 0.3


def clean_keys(keys):
    """Time order, first key at (0, 0), later keys >10 ms after the last and never back along the track."""
    out = [(0.0, 0.0)]
    for (x, y) in sorted(keys, key=lambda k: k[0]):
        if x <= out[-1][0] + 0.01:
            continue
        out.append((x, max(out[-1][1], min(1.0, max(0.0, y)))))
    return out if len(out) >= 2 else None


def key_slopes(keys, flow=KEY_FLOW):
    n = len(keys)
    d = [(keys[i + 1][1] - keys[i][1]) / (keys[i + 1][0] - keys[i][0]) for i in range(n - 1)]
    m = [0.0] * n
    m[0], m[-1] = d[0], d[-1]
    for i in range(1, n - 1):
        m[i] = 0.0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i])
    return [v * flow for v in m]


def keyed_progress(keys, u, slopes=None):
    """Fraction of the track the ball has covered u seconds after it starts (keys from clean_keys)."""
    if slopes is None:
        slopes = key_slopes(keys)
    n = len(keys)
    if u <= keys[0][0]:
        return keys[0][1]
    if u >= keys[-1][0]:
        return keys[-1][1]
    i = 0
    while i < n - 2 and u > keys[i + 1][0]:
        i += 1
    h = keys[i + 1][0] - keys[i][0]
    t = (u - keys[i][0]) / h
    t2, t3 = t * t, t * t * t
    return ((2 * t3 - 3 * t2 + 1) * keys[i][1] + (t3 - 2 * t2 + t) * h * slopes[i] +
            (-2 * t3 + 3 * t2) * keys[i + 1][1] + (t3 - t2) * h * slopes[i + 1])


def key_peak_speed(keys, length, step=0.005):
    """The fastest the ball goes (world units per second) on a track `length` long."""
    sl = key_slopes(keys)
    peak, u, last = 0.0, 0.0, keys[0][1]
    end = keys[-1][0]
    while u < end:
        u = min(end, u + step)
        p = keyed_progress(keys, u, sl)
        peak = max(peak, (p - last) * length / step)
        last = p
    return peak


def note_keys(h, key_kw=None, min_x=0.3, min_apart=0.27, lean=0.65, accent=0.2, max_dur=None):
    """The beats a slider on the sustained note `h` lands on: (list of seconds after the head, list of
    fractions of the track) - the song's own hits while the note rings, the ball arriving at each exactly
    on it.  The share of the track between two beats grows with the time between them (to the power
    `lean`, so busy passages are quicker than calm ones) and a little more for an accent."""
    import phase1_music as pm
    s0, n = h['s'], h['n']
    dur = T(s0 + n) - T(s0)
    if max_dur is not None:
        dur = min(dur, max_dur)
    kw = dict(per_beat=1.3, floor=0.5, gap=2)
    kw.update(key_kw or {})
    hits = [e for e in pm.select(s0 + 1, s0 + n, **kw) if T(e) - T(s0) <= dur]
    xs = []
    for e in hits:
        x = T(e) - T(s0)
        if x < min_x or x > dur - min_x:
            continue
        if xs and x - xs[-1][0] < min_apart:
            if pm.hit_score(e) > pm.hit_score(xs[-1][1]):
                xs[-1] = (x, e)
            continue
        xs.append((x, e))
    times = [0.0] + [x for x, _ in xs] + [dur]
    shares = []
    for i in range(1, len(times)):
        dt = times[i] - times[i - 1]
        w = dt ** lean
        if i < len(times) - 1 and pm.IMP[xs[i - 1][1]] >= 3.4:
            w *= 1.0 + accent
        shares.append(w)
    tot = sum(shares)
    ys, acc = [0.0], 0.0
    for w in shares:
        acc += w / tot
        ys.append(min(1.0, acc))
    ys[-1] = 1.0
    return times, ys, [e for _, e in xs]


def build_slider_song(seg, t_apply, t_end, name, layers=('bass', 'mid', 'lead'), min_n=21, max_n=40, min_w=0.6,
                      shapes=('arc', 's_curve', 'long_s', 'wander', 'zig', 'corner', 'star', 'line'), cap=3.6,
                      colours=(GREEN, YELLOW), seed=0, max_sliders=4, key_kw=None, min_len=2.4, max_len=14.0,
                      min_track_gap=1.2, verbose=False):
    """Sliders that ride the song's own long notes: the head lands where the note starts, the ball keeps going
    for as long as the note rings, and moves with the song's beats (see note_keys).  Every head is reachable
    in time from where the last slider ended and the ball never goes faster than the player can follow."""
    import random
    import phase1_music as pm
    from phase1_patterns import first_step, last_step
    rng = random.Random(seed)
    cx, cy, w, h_ = seg.arena
    first_hit = t_apply + 0.30 + APPROACH          # the player starts in the middle of a new box (it is recentred)
    s_lo, s_hi = first_step(first_hit), last_step(t_end - 0.55)
    H = pm.long_notes(s_lo, s_hi + 1, layers, min_n=min_n, max_n=max_n)
    H = [x for x in H if T(x['s']) + 1.3 + 0.6 <= t_end]
    if len(H) > max_sliders:      # the strongest notes, kept in time order
        H = sorted(sorted(H, key=lambda x: -x['w'] * x['n'] ** 0.5)[:max_sliders], key=lambda x: x['s'])
    made, prev_end, prev_time, prev_dense = [], None, t_apply + 0.28, []
    for k, note in enumerate(H):
        hit = T(note['s'])
        if hit < first_hit:
            continue
        # a slider that is followed closely by the next note stops riding early: the player needs time to get there
        room = min(T(H[k + 1]['s']) - 0.6 - hit if k + 1 < len(H) else 1e9, t_end - 0.5 - hit)
        if room < 1.3:
            continue
        room = None if room >= T(note['s'] + note['n']) - hit else room
        times, ys, hit_steps = note_keys(note, key_kw, max_dur=room)
        keys = clean_keys(list(zip(times, ys)))
        D = keys[-1][0]
        pk1 = key_peak_speed(keys, 1.0)
        Lmax = min(max_len, cap / pk1)
        cands = []
        for Lt in (0.92 * Lmax, 0.78 * Lmax, 0.64 * Lmax, 0.5 * Lmax, 0.4 * Lmax):
            if Lt < min_len:
                break
            for nm in shapes:
                shape0, pts0, reps0 = SHAPES[nm]
                if reps0:
                    continue
                dense1, L1 = sl.track(sl.SHAPES[shape0], [(a * 1.0, b * 1.0) for a, b in pts0])
                scale = Lt / L1
                if prev_end is None:
                    heads = [(cx + dx * 0.9, cy + dy * 0.9) for dx in (-3.0, -1.5, 0.0, 1.5, 3.0) for dy in (-1.2, 0.0, 1.2)]
                    reach_from = (cx, cy)
                else:
                    reach_from = prev_end
                    heads = [(prev_end[0] + rho * math.cos(math.radians(psi)), prev_end[1] + rho * math.sin(math.radians(psi)))
                             for rho in (1.2, 1.7, 2.3) for psi in range(0, 360, 30)]
                for head in heads:
                    for rot in range(0, 360, 30):
                        for flip in (False, True):
                            shape, pts, reps = placed(nm, head, rot, flip, scale)
                            dense, L = sl.track(sl.SHAPES[shape], pts)
                            if not inside(dense, seg.arena):
                                continue
                            if prev_dense:
                                dmin = min(math.hypot(a[0] - b[0], a[1] - b[1]) for a in dense[::3] for b in prev_dense[::3])
                                if dmin < min_track_gap:
                                    continue
                            gap = max(0.0, dist_(reach_from, dense[0]) - PROOF_R - HEAD_R * 0.5) / ck.cur_v() + REACT
                            if prev_time + gap > hit:
                                continue
                            cands.append((rng.random() + Lt / Lmax * 0.6, shape, pts, reps, dense, L))
            if len(cands) >= 12:
                break
        if not cands:
            if verbose:
                print('    slider on note at step %d: no placement' % note['s'])
            continue
        cands.sort(key=lambda c: -c[0])
        _, shape, pts, reps, dense, L = cands[0]
        peak = key_peak_speed(keys, L)
        assert peak <= cap + 0.02, (peak, cap)
        p0 = pts[0]
        rel = [{'x': round(p[0] - p0[0], 4), 'y': round(p[1] - p0[1], 4)} for p in pts]
        col = colours[k % len(colours)]
        seg.attacks.append(attack('%s %s %d' % (name, shape, note['s']), 5, hit - APPROACH, APPROACH + D + 0.5,
                                  p0[0], p0[1], HEAD, HEAD, movementStartDelay=APPROACH, movementType=1,
                                  movementSpeed=round(L / D, 3), straightPath=rel, circleRadius=HEAD_R, color=col,
                                  sliderShape=sl.SHAPES[shape], sliderRepeats=0,
                                  sliderKeys=[{'x': round(x, 4), 'y': round(y, 4)} for x, y in keys[1:]]))
        end_pos = dense[-1]
        made.append(dict(name=shape, step=note['s'], hit=hit, end=hit + D, length=L, reps=0, head=dense[0], tail=end_pos,
                         keys=keys, peak=peak, avg=L / D, midi=note['midi'], layer=note['layer'], beats=hit_steps))
        seg.hits.append(hit)
        seg.hits.extend(hit + x for x, _ in keys[1:-1])
        prev_end, prev_time, prev_dense = end_pos, hit + D, dense
    if made:
        seg.vis = [made[0]['hit'] - APPROACH, made[-1]['end'] + 0.5]
    seg.extra['sliders'] = made
    seg.extra['kept'] = [(m_['step'], 0) for m_ in made]
    seg.extra['wanted'] = len(H)
    return made
