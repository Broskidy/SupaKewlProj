"""Fairness proof for arrow / orb / DDR patterns of the phase 1 stage.

The question asked of every pattern is: from ANY spot in the arena at the moment the pattern
begins, is there a way through the whole pattern without being hit and while landing every orb?
It is answered by working BACKWARDS in time on a 0.1-unit grid:

    W[k] = the spots where the player can be at step k and still get through to the end

    W[last] = every safe spot
    W[k]    = (spots within one step of movement of W[k+1])  and  not inside a hazard at step k
              (and, for an orb landing at step k, only the spots inside the orb)

If W[0] is the whole arena, the pattern can be started from anywhere.  The size of W along the
way says how wide the player's safe corridor is (its narrowest moment is reported).
The proof uses a SLOWER player than the real one (4.4 units/s, the game gives 5.0) and a
fatter arrow hazard / thinner orb than the real shapes, so a pass leaves a margin.
"""
import numpy as np
from scipy.ndimage import binary_dilation, distance_transform_edt
import make_offbeat_stage as m

RES = 0.05           # grid cell (units); fine enough that a diagonal move is about as fast as a straight one
XS = np.round(np.arange(-5.8, 5.8 + 1e-9, RES), 4)
YS = np.round(np.arange(-3.31, 5.59 + 1e-9, RES), 4)
NY, NX = len(YS), len(XS)
GX, GY = np.meshgrid(XS, YS)

V = 4.4              # the fastest player speed a proof may assume (real: 5.0, 3.75 with Shift held)
_CUR = [V]           # the speed the proofs use right now (each pattern sets its own: slower = harder pattern)


def cur_v():
    return _CUR[0]


def set_v(v):
    _CUR[0] = v

DT = 0.05            # time step of the proof
HAZ = 0.72           # arrow hazard radius: arrow half-size 0.52 + player radius 0.15 + a little
ORB_RR = 0.85        # how close to an orb's centre the player must be when it lands (real: 1.0)
WALL_INSET = m.WALL_INSET

_discs = {}


def _disc(rad_units):
    r = int(np.ceil(rad_units / RES))
    key = round(rad_units, 3)
    if key not in _discs:
        yy, xx = np.mgrid[-r:r + 1, -r:r + 1]
        _discs[key] = (xx * xx + yy * yy) <= (rad_units / RES) ** 2 + 1e-9
    return _discs[key], r


def _stamp(layer, x, y, rad):
    """Marks every cell within rad of (x, y)."""
    d, r = _disc(rad)
    ix = int(round((x - XS[0]) / RES))
    iy = int(round((y - YS[0]) / RES))
    x0, x1 = max(0, ix - r), min(NX, ix + r + 1)
    y0, y1 = max(0, iy - r), min(NY, iy + r + 1)
    if x0 >= x1 or y0 >= y1:
        return
    layer[y0:y1, x0:x1] |= d[y0 - (iy - r):y1 - (iy - r), x0 - (ix - r):x1 - (ix - r)]


def rect_mask(rect):
    x0, x1, y0, y1 = rect
    return (GX >= x0 - 1e-9) & (GX <= x1 + 1e-9) & (GY >= y0 - 1e-9) & (GY <= y1 + 1e-9)


def player_rect(cx, cy, w, h, ceiling=None):
    """Where the player's centre can be inside an arena (centre cx,cy and size w x h)."""
    x0, x1 = cx - w / 2 + WALL_INSET[0], cx + w / 2 - WALL_INSET[0]
    y0, y1 = cy - h / 2 + WALL_INSET[1], cy + h / 2 - WALL_INSET[1]
    if ceiling is not None:
        y1 = min(y1, ceiling)
    return x0, x1, y0, y1


def hazards(arrows, t0, t1, dt=DT):
    """Danger map for every step: H[k] is the danger at time t0 + k*dt."""
    n = int(round((t1 - t0) / dt)) + 1
    H = np.zeros((n, NY, NX), dtype=bool)
    for a in arrows:
        p0, p1 = a['p0'], a['p1']
        L = float(np.hypot(p1[0] - p0[0], p1[1] - p0[1]))
        ux, uy = (p1[0] - p0[0]) / L, (p1[1] - p0[1]) / L
        hr = a.get('hr', HAZ)
        hold = a.get('hold', 0.0)
        extra = hold / a['speed'] if hold else 0.0
        k0 = max(0, int(np.floor((a['start'] - t0) / dt)))
        k1 = min(n - 1, int(np.ceil((a['start'] + a['dur'] + extra - t0) / dt)))
        for k in range(k0, k1 + 1):
            f = (t0 + k * dt - a['start']) * a['speed'] / L
            if f < 0:
                continue
            fh = min(f, 1.0)
            px, py = p0[0] + (p1[0] - p0[0]) * fh, p0[1] + (p1[1] - p0[1]) * fh
            if f <= 1 and not hold:
                _stamp(H[k], px, py, hr)
            if hold:
                tail = hold if f <= 1 else hold - (f - 1) * L
                d = 0.0
                while d <= max(tail, 0.0):
                    _stamp(H[k], px - ux * d, py - uy * d, hr * 0.6 if d > 0 else hr)
                    d += 0.25
    return H


def winning(H, rect, orbs, t0, dt=DT, speed=None):
    """W[k] for k = 0..n-1 (see the top of the file).  orbs = list of (t_land, x, y)."""
    speed = cur_v() if speed is None else speed
    n = H.shape[0]
    inside = rect_mask(rect)
    st, _ = _disc(speed * dt)
    land = {}
    for (t, x, y) in orbs:
        k = int(round((t - t0) / dt))
        if 0 <= k < n:
            land.setdefault(k, []).append((x, y))
    W = np.zeros((n, NY, NX), dtype=bool)

    def orb_mask(k):
        mk = None
        for (x, y) in land.get(k, []):
            mm = (GX - x) ** 2 + (GY - y) ** 2 <= ORB_RR ** 2
            mk = mm if mk is None else (mk & mm)
        return mk

    last = inside & ~H[n - 1]
    om = orb_mask(n - 1)
    W[n - 1] = last if om is None else (last & om)
    for k in range(n - 2, -1, -1):
        w = binary_dilation(W[k + 1], structure=st) & inside & ~H[k]
        om = orb_mask(k)
        if om is not None:
            w &= om
        W[k] = w
    return W


def route(W, rect, t0, dt=DT, speed=None, start=None, prefer=(0.0, 0.0)):
    """One concrete way through (for pictures and tests): a position for every step.
    Lazy: stays where it is when it can, otherwise moves the least it must."""
    speed = cur_v() if speed is None else speed
    n = W.shape[0]
    st, r = _disc(speed * dt)
    if start is None:
        ys, xs = np.nonzero(W[0])
        if len(xs) == 0:
            return None
        j = int(np.argmin((XS[xs] - prefer[0]) ** 2 + (YS[ys] - prefer[1]) ** 2))
        iy, ix = ys[j], xs[j]
    else:
        ix = int(round((start[0] - XS[0]) / RES))
        iy = int(round((start[1] - YS[0]) / RES))
        if not W[0][iy, ix]:
            return None
    path = [(float(XS[ix]), float(YS[iy]))]
    for k in range(1, n):
        if W[k][iy, ix]:
            path.append(path[-1])
            continue
        y0, y1 = max(0, iy - r), min(NY, iy + r + 1)
        x0, x1 = max(0, ix - r), min(NX, ix + r + 1)
        sub = W[k][y0:y1, x0:x1] & st[y0 - (iy - r):y1 - (iy - r), x0 - (ix - r):x1 - (ix - r)]
        ys, xs = np.nonzero(sub)
        if len(xs) == 0:
            return None
        yy, xx = ys + y0, xs + x0
        j = int(np.argmin((xx - ix) ** 2 + (yy - iy) ** 2))
        iy, ix = int(yy[j]), int(xx[j])
        path.append((float(XS[ix]), float(YS[iy])))
    return path


def analyse(arrows, orbs, rect, t0, t1, name='', dt=DT, speed=None, verbose=True, want_route=False):
    """Runs the proof.  Returns dict(ok, cover, tight, tight_t, route, H, W)."""
    speed = cur_v() if speed is None else speed
    H = hazards(arrows, t0, t1, dt)
    W = winning(H, rect, [(o['tb'], o['x'], o['y']) for o in orbs], t0, dt, speed)
    inside = rect_mask(rect)
    free0 = inside & ~H[0]
    cover = float(W[0].sum()) / max(1, int(free0.sum()))
    area = W.reshape(W.shape[0], -1).sum(1)
    # narrowest moment (ignore the last half second, where nothing is left to dodge)
    cut = max(1, W.shape[0] - int(0.5 / dt))
    k = int(np.argmin(area[:cut]))
    res = dict(ok=cover >= 0.999, cover=cover, tight=int(area[k]), tight_t=t0 + k * dt, H=H, W=W)
    if want_route:
        res['route'] = route(W, rect, t0, dt, speed)
    if verbose:
        print('  %-28s start-anywhere %5.1f%% | narrowest safe corridor %4d cells (%.2f u^2) at %.2fs | %d arrows, %d orbs'
              % (name, 100 * cover, area[k], area[k] * RES * RES, t0 + k * dt, len(arrows), len(orbs)))
    return res


# ----------------------------------------------------------------------------------- orb chains
# With only orbs to hit there is nothing to dodge, so the proof is exact and quick: the spots from
# which the rest of the chain can be done are convex, so 'a way through from ANY start spot' only
# has to be shown for the four corners of the arena.  Orbs are checked with a smaller radius while
# they are being placed (ORB_BUILD_R), which leaves the player room to spare on the real orb.
ORB_BUILD_R = 0.62


def dilate_edt(mask, r):
    """Every cell within r units of a cell of the mask."""
    if r <= 0 or not mask.any():
        return mask.copy()
    return distance_transform_edt(~mask) * RES <= r + 1e-9


class OrbForward:
    """Forward reachability from the four corners of the arena through a chain of orbs."""

    def __init__(self, rect, t0, speed=None, radius=ORB_BUILD_R):
        speed = cur_v() if speed is None else speed
        self.inside = rect_mask(rect)
        self.speed, self.r, self.t = speed, radius, t0
        x0, x1, y0, y1 = rect
        self.F = []
        for (px, py) in ((x0, y0), (x1, y0), (x0, y1), (x1, y1)):
            mk = np.zeros((NY, NX), dtype=bool)
            mk[int(round((py - YS[0]) / RES)), int(round((px - XS[0]) / RES))] = True
            self.F.append(mk)

    def probe(self, tb, x, y):
        """The new reachable sets if an orb lands at (x, y) at tb, or None if a corner start fails."""
        disc = ((GX - x) ** 2 + (GY - y) ** 2 <= self.r ** 2) & self.inside
        out = []
        for F in self.F:
            S = disc & dilate_edt(F, self.speed * (tb - self.t))
            if not S.any():
                return None
            out.append(S)
        return out

    def commit(self, tb, F):
        self.t, self.F = tb, F


def analyse_orbs(orbs, rect, t0, speed=None, radius=ORB_RR):
    """Exact check of a chain of orbs at the real-ish radius: can every start spot do it, and how
    small does the player's room get?  Returns dict(ok, cover, tight (cells), tight_t)."""
    speed = cur_v() if speed is None else speed
    inside = rect_mask(rect)
    seq = sorted(orbs, key=lambda o: o['tb'])
    W, nxt_t, areas = None, None, []
    for o in reversed(seq):
        disc = ((GX - o['x']) ** 2 + (GY - o['y']) ** 2 <= radius ** 2) & inside
        if W is not None:
            disc &= dilate_edt(W, speed * (nxt_t - o['tb']))
        W, nxt_t = disc, o['tb']
        areas.append((int(W.sum()), o['tb']))
    start = dilate_edt(W, speed * (nxt_t - t0)) & inside
    cover = float(start.sum()) / max(1, int(inside.sum()))
    tight = min(areas[:-1] or areas) if len(areas) > 1 else areas[0]
    return dict(ok=cover >= 0.999, cover=cover, tight=tight[0], tight_t=tight[1])


def vmin_orbs(orbs, rect, t0, lo=1.0, hi=None, iters=8, best=False):
    """Slowest player speed that can still do the chain (from any start, or the best start)."""
    hi = cur_v() if hi is None else hi

    def ok(v):
        r = analyse_orbs(orbs, rect, t0, v)
        return r['cover'] > 0 if best else r['ok']
    if not ok(hi):
        return None
    for _ in range(iters):
        mid = (lo + hi) / 2
        if ok(mid):
            hi = mid
        else:
            lo = mid
    return hi


def vmin(arrows, orbs, rect, t0, t1, lo=1.5, hi=None, iters=6, dt=DT, best=False):
    """The slowest player speed (units/s) that can still get through: from ANY start spot, or
    (best=True) from the best start spot, which says how fast the pattern itself makes you move."""
    hi = cur_v() if hi is None else hi
    H = hazards(arrows, t0, t1, dt)
    inside = rect_mask(rect)
    free0 = int((inside & ~H[0]).sum())
    olist = [(o['tb'], o['x'], o['y']) for o in orbs]

    def ok(v):
        W = winning(H, rect, olist, t0, dt, v)
        return W[0].any() if best else W[0].sum() >= 0.999 * free0

    if not ok(hi):
        return None
    for _ in range(iters):
        mid = (lo + hi) / 2
        if ok(mid):
            hi = mid
        else:
            lo = mid
    return hi
