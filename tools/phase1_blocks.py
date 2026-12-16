"""Beat Saber blocks for phase 1.

The blocks are cut by moving the player's body through them (see Assets/Scripts/DirectionalBlock.cs),
at any angle: a block is turned by `blockAngle` degrees and its safe side and cut turn with it.
Everything is checked by walking a planned route through a line-by-line copy of the block rules:
the route has to land every colour orb, cut every block from the right side and with the right
colour before its time runs out, and never touch an uncut block anywhere else.  The route uses the
slow proof speed, a reaction time after every block appears, and the eight directions the keys can
make (a cut goes along the eight-direction line nearest to the block's own direction).

A pattern is a chain of PHASES: a colour orb (red or blue, which is what the blocks need) and then
blocks of that colour.  A block is built only where such a route exists.
"""
import math, random
from phase1_core import *
from phase1_patterns import first_step

R = 0.15                     # player radius
REACT = 0.15                 # the player starts moving this long after a block / orb appears
ORB_R = ck.ORB_BUILD_R       # how close to an orb's middle the route lands
CLEAR = R + 0.12             # the route keeps this far from every block it is not cutting
RUN_IN = 0.25                # straight run before the safe side
EXIT_EXTRA = 0.12
DT = 1.0 / 60.0
MIN_CUT_FRACTION = 0.6
LEAD_MIN = 0.95


def turn(v, deg):
    r = math.radians(deg)
    c, s = math.cos(r), math.sin(r)
    return (v[0] * c - v[1] * s, v[0] * s + v[1] * c)


def dist(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


class Blk:
    def __init__(self, name, cx, cy, w, h, tilt, any_dir, colour, spawn, deadline):
        self.name, self.cx, self.cy, self.w, self.h = name, cx, cy, w, h
        self.tilt, self.any, self.colour = tilt, any_dir, colour
        self.spawn, self.deadline = spawn, deadline

    @property
    def paint(self):
        return 'B' if self.colour in (BLUE, GREEN) else 'R'

    def local(self, p):
        return turn((p[0] - self.cx, p[1] - self.cy), -self.tilt)

    def world(self, loc):
        q = turn(loc, self.tilt)
        return (self.cx + q[0], self.cy + q[1])

    def near(self, p, m):
        """Is p within m of the block (a rounded-off rectangle test)?"""
        l = self.local(p)
        return abs(l[0]) < self.w / 2 + m and abs(l[1]) < self.h / 2 + m


class Orb:
    def __init__(self, name, x, y, tb, colour, secs, lead=0.9):
        self.name, self.x, self.y, self.tb, self.colour, self.secs, self.lead = name, x, y, tb, colour, secs, lead

    @property
    def paint(self):
        return 'B' if self.colour == BLUE else 'R'


# ----------------------------------------------------------------------------- the block rules
class Sim:
    """A copy of DirectionalBlock.TrackPlayer / TrackAnyDirection for one block."""

    def __init__(self, b):
        self.b = b
        self.state = 'out'              # out / cutting / done
        self.timer = b.deadline - b.spawn
        self.inside_dist = 0.0
        self.last_local = None
        self.entry_side = None
        self.result = None

    def side_of(self, l):
        hx, hy = self.b.w / 2, self.b.h / 2
        if abs(l[0]) / hx > abs(l[1]) / hy:
            return 'R' if l[0] > 0 else 'L'
        return 'T' if l[1] > 0 else 'B'

    def step(self, p, paint, dt):
        if self.state == 'done':
            return
        b = self.b
        self.timer -= dt
        if self.timer <= 0:
            self.state, self.result = 'done', 'strike: ran out of time'
            return
        l = b.local(p)
        hx, hy = b.w / 2, b.h / 2
        if b.any:
            self._any(l, paint, hx, hy)
            return
        axial, lateral, length, half = hy - l[1], l[0], 2 * hy, hx
        corridor = half - R
        touching = axial > -R and axial < length + R and abs(lateral) < half + R
        if self.state == 'out':
            if not touching:
                return
            if paint != b.paint:
                self.state, self.result = 'done', 'strike: wrong colour'
                return
            if self.side_of(l) != 'T':
                self.state, self.result = 'done', 'strike: wrong side'
                return
            if abs(lateral) > corridor:
                self.state, self.result = 'done', 'strike: clipped the corner'
                return
            self.state = 'cutting'
        if self.state == 'cutting':
            if axial >= length + R:
                self.state, self.result = 'done', 'cut'
                return
            if axial <= -R:
                self.state, self.result = 'done', 'strike: backed out'
                return
            if abs(lateral) > corridor:
                self.state, self.result = 'done', 'strike: hit the wall'

    def _any(self, l, paint, hx, hy):
        b = self.b
        inside = abs(l[0]) < hx and abs(l[1]) < hy
        if self.state == 'out':
            touching = abs(l[0]) < hx + R and abs(l[1]) < hy + R
            if not touching:
                return
            if paint != b.paint:
                self.state, self.result = 'done', 'strike: wrong colour'
                return
            if not inside:
                return
            self.entry_side = self.side_of(l)
            self.inside_dist, self.last_local, self.state = 0.0, l, 'cutting'
            return
        if inside:
            self.inside_dist += dist(l, self.last_local)
            self.last_local = l
            return
        needed = MIN_CUT_FRACTION * max(hx, hy) * 2
        if self.inside_dist >= needed and self.side_of(l) != self.entry_side:
            self.state, self.result = 'done', 'cut'
            return
        self.state, self.inside_dist = 'out', 0.0       # didn't count: try again (never strikes)


def simulate(knots, blocks, orbs, t_end=None, dt=DT):
    """Walk the route (knots = [(t, x, y)], straight lines between them) and return
    (ok, events).  ok = every block cut, every orb landed, no strike."""
    t0 = knots[0][0]
    t_end = t_end or knots[-1][0] + 0.5
    sims = [Sim(b) for b in blocks]
    ev = []
    paint, paint_until = None, -1.0
    orb_list = sorted(orbs, key=lambda o: o.tb)
    oi = 0
    k = 0
    n = int(round((t_end - t0) / dt)) + 1
    started = [False] * len(blocks)
    for f in range(n):
        t = t0 + f * dt
        while k + 1 < len(knots) and knots[k + 1][0] <= t:
            k += 1
        if k + 1 < len(knots):
            (ta, xa, ya), (tb_, xb, yb) = knots[k], knots[k + 1]
            u = 0.0 if tb_ <= ta else min(1.0, max(0.0, (t - ta) / (tb_ - ta)))
            p = (xa + (xb - xa) * u, ya + (yb - ya) * u)
        else:
            p = (knots[-1][1], knots[-1][2])
        while oi < len(orb_list) and orb_list[oi].tb <= t:
            o = orb_list[oi]
            oi += 1
            if dist(p, (o.x, o.y)) <= ORB_R:
                paint, paint_until = o.paint, o.tb + o.secs
                ev.append(('orb', o.name, t))
            else:
                ev.append(('MISSED ORB', o.name, t))
        if paint and t > paint_until:
            paint = None
        for i, s in enumerate(sims):
            b = blocks[i]
            if t < b.spawn or s.state == 'done':
                continue
            s.step(p, paint, dt)
            if s.state == 'done':
                ev.append((s.result, b.name, t))
    for s in sims:
        if s.state != 'done':
            ev.append(('never resolved', s.b.name, t_end))
    bad = [e for e in ev if e[0].startswith('strike') or e[0] in ('MISSED ORB', 'never resolved')]
    cuts = [e for e in ev if e[0] == 'cut']
    return (not bad and len(cuts) == len(blocks)), ev


# ----------------------------------------------------------------------------- planning
def free_segment(p, q, obstacles, step=0.04):
    n = max(1, int(dist(p, q) / step))
    for i in range(n + 1):
        x = (p[0] + (q[0] - p[0]) * i / n, p[1] + (q[1] - p[1]) * i / n)
        for b in obstacles:
            if b.near(x, CLEAR):
                return False
    return True


def leg(p, q, obstacles):
    """Shortest route from p to q around the blocks: (length, [waypoints]) or None."""
    if free_segment(p, q, obstacles):
        return dist(p, q), [q]
    nodes = [p, q]
    for b in obstacles:
        for sx, sy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
            nodes.append(b.world((sx * (b.w / 2 + CLEAR + 0.06), sy * (b.h / 2 + CLEAR + 0.06))))
    n = len(nodes)
    best = [1e9] * n
    prev = [-1] * n
    best[0] = 0.0
    done = [False] * n
    for _ in range(n):
        u = min((i for i in range(n) if not done[i]), key=lambda i: best[i], default=None)
        if u is None or best[u] >= 1e9:
            break
        done[u] = True
        if u == 1:
            break
        for v in range(n):
            if done[v]:
                continue
            d = best[u] + dist(nodes[u], nodes[v])
            if d < best[v] and free_segment(nodes[u], nodes[v], obstacles):
                best[v], prev[v] = d, u
    if best[1] >= 1e9:
        return None
    path, c = [], 1
    while c != -1:
        path.append(nodes[c])
        c = prev[c]
    path.reverse()
    return best[1], path[1:]


def cut_points(b, heading_pref=None):
    """Entry E and exit X of the straight 8-direction pass that cuts block b, and the heading used.
    Returns (E, X, heading_deg) or None when no eight-direction line cuts it cleanly."""
    if b.any:
        phi = heading_pref if heading_pref is not None else 0.0
        phi = round(phi / 45.0) * 45.0
        u = (math.cos(math.radians(phi)), math.sin(math.radians(phi)))
        ext = math.hypot(b.w, b.h) / 2
        E = (b.cx - u[0] * (ext + R + RUN_IN), b.cy - u[1] * (ext + R + RUN_IN))
        X = (b.cx + u[0] * (ext + R + EXIT_EXTRA), b.cy + u[1] * (ext + R + EXIT_EXTRA))
        return E, X, phi
    d = (math.sin(math.radians(b.tilt)), -math.cos(math.radians(b.tilt)))
    theta_d = math.degrees(math.atan2(d[1], d[0]))
    phi = round(theta_d / 45.0) * 45.0
    beta = phi - theta_d                                       # how far the 8-direction line is off
    beta = (beta + 180) % 360 - 180
    length, half = b.h, b.w / 2
    corridor = half - R
    # the line in the block's own frame: lateral = e0 + drift * axial, axial from -R to length + R.
    # Turning the heading by beta (anticlockwise) away from 'straight through' leans it by tan(beta).
    drift = math.tan(math.radians(beta))
    e0 = -drift * (length / 2)
    worst = abs(drift) * (length / 2 + R)
    if worst > corridor - 0.1:
        return None
    ax_e, ax_x = -R - RUN_IN, length + R + EXIT_EXTRA
    pe = (e0 + drift * ax_e, length / 2 - ax_e)
    px = (e0 + drift * ax_x, length / 2 - ax_x)
    return b.world(pe), b.world(px), phi


def plan(items, start, t0, speed=None):
    """items = ordered list of Orb / Blk.  Returns (ok, knots, slacks) with the route as timed
    points; ok is False when a deadline cannot be met or the route cannot avoid a block."""
    speed = ck.cur_v() if speed is None else speed
    knots = [(t0, start[0], start[1])]
    t, P = t0, start
    alive = [it for it in items if isinstance(it, Blk)]
    slacks = []
    nxt_cut = {}
    for idx, it in enumerate(items):
        # the next block's entry decides where on an orb's disc to wait
        if isinstance(it, Orb):
            nb = next((x for x in items[idx + 1:] if isinstance(x, Blk)), None)
            goal = cut_points(nb, _heading_from(it, nb))[0] if nb is not None else None
            cands = [(it.x, it.y)] + [(it.x + 0.45 * math.cos(a * math.pi / 4), it.y + 0.45 * math.sin(a * math.pi / 4))
                                      for a in range(8)]
            if goal is not None:
                cands.sort(key=lambda c: dist(c, P) + dist(c, goal))
            else:
                cands.sort(key=lambda c: dist(c, P))
            obst = [b for b in alive if items.index(b) > idx and b.spawn <= it.tb + 0.001]
            chosen = None
            for c in cands:
                if dist(c, (it.x, it.y)) > ORB_R - 0.1:
                    continue
                r = leg(P, c, obst)
                if r is None:
                    continue
                depart = max(t, it.tb - it.lead + REACT)
                if depart + r[0] / speed <= it.tb + 1e-9:
                    chosen = (c, r, depart)
                    break
            if chosen is None:
                return False, knots, slacks
            c, r, depart = chosen
            if depart > t:
                knots.append((depart, P[0], P[1]))
            tt = depart
            cur = P
            for wp in r[1]:
                tt += dist(cur, wp) / speed
                knots.append((tt, wp[0], wp[1]))
                cur = wp
            knots.append((it.tb, c[0], c[1]))          # wait inside the orb until it lands
            t, P = it.tb + 0.001, c
        else:
            cp = cut_points(it, _heading_from(P, it))
            if cp is None:
                return False, knots, slacks
            E, X, phi = cp
            obst = [b for b in alive if b.spawn <= it.deadline and b is not it and not _cut_before(items, b, it)]
            obst_all = obst + [it]
            depart = max(t, it.spawn + REACT)
            r = leg(P, E, [b for b in alive if b.spawn <= it.deadline and not _cut_before(items, b, it)])
            if r is None:
                return False, knots, slacks
            if depart > t:
                knots.append((depart, P[0], P[1]))
            tt = depart
            cur = P
            for wp in r[1]:
                tt += dist(cur, wp) / speed
                knots.append((tt, wp[0], wp[1]))
                cur = wp
            # the straight pass
            if not free_segment(E, X, obst):
                return False, knots, slacks
            t_cut_end = tt + dist(E, X) / speed
            knots.append((t_cut_end, X[0], X[1]))
            # time at which the cut is complete: the body is past the far edge
            done_at = t_cut_end - (EXIT_EXTRA) / speed
            slack = it.deadline - 0.08 - done_at
            slacks.append(slack)
            if slack < 0:
                return False, knots, slacks
            t, P = t_cut_end, X
    return True, knots, slacks


def _cut_before(items, b, it):
    """True when block b comes before `it` in the order (so it has been cut by then)."""
    return items.index(b) < items.index(it)


def _heading_from(frm, to):
    """The way the player is probably coming from, for any-direction blocks (towards the block)."""
    if isinstance(to, Blk):
        p = (frm.x, frm.y) if isinstance(frm, Orb) else frm
        return math.degrees(math.atan2(to.cy - p[1], to.cx - p[0]))
    return 0.0


# ----------------------------------------------------------------------------- building a pattern
LEAD_STEPS = (8, 12)          # a block appears on a beat and runs out 2 or 3 beats (8 / 12 sixteenths) later
TILT_STEP = 15.0


def _norm(a):
    return (a + 180.0) % 360.0 - 180.0


def tilt_for_dir(deg):
    """The blockAngle that makes a block's cut go along the world direction `deg`."""
    # cut direction d = (sin t, -cos t) = (cos(t - 90), sin(t - 90))  ->  t = deg + 90
    return _norm(deg + 90.0)


class Builder:
    def __init__(self, seg, t_apply, start, seed, size=(1.5, 1.5), style='rand', ring=None):
        self.seg, self.t0, self.start = seg, t_apply, start
        self.rng = random.Random(seed)
        self.items = []
        self.size = size
        self.style = style
        self.n_blocks = 0
        self.steps = []
        self.last = start
        self.last_heading = 0.0
        cx, cy, w, h = seg.arena
        self.rect = ck.player_rect(cx, cy, w, h)
        self.ax, self.ay = w / 2 - 1.1, h / 2 - 1.0
        self.cx, self.cy = cx, cy
        self.ring_phase = self.rng.uniform(0, 360)

    def inside(self, p, m=0.05):
        x0, x1, y0, y1 = self.rect
        return x0 + m <= p[0] <= x1 - m and y0 + m <= p[1] <= y1 - m

    # ----- candidates
    def orb_candidates(self, n=40):
        out = []
        for _ in range(n):
            ang = self.rng.uniform(0, 2 * math.pi)
            rad = self.rng.uniform(0.0, 1.0)
            p = (self.cx + self.ax * 0.9 * rad * math.cos(ang), self.cy + self.ay * 0.9 * rad * math.sin(ang))
            out.append((round(p[0], 3), round(p[1], 3)))
        return out

    def block_candidates(self, n=90, style=None):
        style = style or self.style
        out = []
        k = self.n_blocks
        tries = 0
        while len(out) < n and tries < n * 12:
            tries += 1
            w, h = self.size
            any_dir = False
            if style == 'ring':
                a = self.ring_phase + k * 52.0 + self.rng.uniform(-14, 14)
                rf = self.rng.uniform(0.55, 0.95)
                pos = (self.cx + self.ax * rf * math.cos(math.radians(a)), self.cy + self.ay * rf * math.sin(math.radians(a)))
                tang = a + 90.0 * (1 if self.rng.random() < 0.7 else -1)
                tilt = tilt_for_dir(tang + self.rng.choice([-30, -15, 0, 0, 15, 30]))
            elif style == 'cross':
                pos = (self.cx + self.rng.uniform(-1, 1) * self.ax, self.cy + self.rng.uniform(-1, 1) * self.ay)
                toward = math.degrees(math.atan2(self.cy - pos[1], self.cx - pos[0]))
                tilt = tilt_for_dir(toward + self.rng.choice([0, 180, 0, 180, 30, -30, 60, -60]))
            elif style == 'flow':
                ang = self.last_heading + (self.rng.uniform(-100, 100) if self.rng.random() < 0.65 else self.rng.uniform(-180, 180))
                dd = self.rng.uniform(1.5, 2.7)
                pos = (self.last[0] + dd * math.cos(math.radians(ang)), self.last[1] + dd * math.sin(math.radians(ang)))
                psi = ang + self.rng.choice([0, 0, 30, -30, 45, -45, 60, -60, 90, -90])
                tilt = tilt_for_dir(psi) + self.rng.choice([0, 0, 0, 7.5, -7.5])
            elif style == 'anyflow':
                ang = self.last_heading + (self.rng.uniform(-100, 100) if self.rng.random() < 0.65 else self.rng.uniform(-180, 180))
                dd = self.rng.uniform(1.4, 2.5)
                pos = (self.last[0] + dd * math.cos(math.radians(ang)), self.last[1] + dd * math.sin(math.radians(ang)))
                tilt = self.rng.choice([0, 15, 30, 45, 60, 75])
                any_dir = True
            elif style == 'stream':
                # a Beat Saber stream: the next block lies ahead of the last cut (or turns a little, or swings round
                # when the wall is near), about a beat's travel away, and is cut the way the player is already going
                pos = None
                for _ in range(8):
                    turn = self.rng.choice([0, 0, 0, 0, 15, -15, 30, -30, 45, -45, 60, -60, 90, -90, 135, -135, 180])
                    ang = self.last_heading + turn
                    dd = self.rng.uniform(1.85, 2.35)
                    q = (self.last[0] + dd * math.cos(math.radians(ang)), self.last[1] + dd * math.sin(math.radians(ang)))
                    if (self.cx - self.ax <= q[0] <= self.cx + self.ax and self.cy - self.ay <= q[1] <= self.cy + self.ay):
                        pos = q
                        break
                if pos is None:
                    continue
                tilt = tilt_for_dir(ang + self.rng.choice([0, 0, 0, 15, -15]))
            elif style == 'any':
                pos = (self.cx + self.rng.uniform(-1, 1) * self.ax, self.cy + self.rng.uniform(-1, 1) * self.ay)
                tilt = self.rng.choice([0, 15, 30, 45, 60, 75])
                any_dir = True
            else:   # rand: any angle in 15 degree steps (and some in between)
                pos = (self.cx + self.rng.uniform(-1, 1) * self.ax, self.cy + self.rng.uniform(-1, 1) * self.ay)
                tilt = self.rng.randrange(-180, 180, int(TILT_STEP))
                if self.rng.random() < 0.3:
                    tilt += self.rng.choice([-7.5, 7.5])
            if not (self.cx - self.ax - 0.4 <= pos[0] <= self.cx + self.ax + 0.4 and
                    self.cy - self.ay - 0.4 <= pos[1] <= self.cy + self.ay + 0.4):
                continue
            out.append((round(pos[0], 3), round(pos[1], 3), _norm(tilt), any_dir, (w, h)))
        return out

    # ----- placing
    def try_orb(self, tb, colour, secs=4.0):
        best = None
        for pos in self.orb_candidates():
            if dist(pos, self.last) > 0.75 * ck.cur_v() * 0.9 + ORB_R and self.items:
                continue
            o = Orb('orb', pos[0], pos[1], tb, colour, secs)
            ok, knots, sl = plan(self.items + [o], self.start, self.t0)
            if not ok:
                continue
            d = dist(pos, self.last)
            if best is None or d > best[0]:
                best = (d, o)
        if best is None:
            return False
        self.items.append(best[1])
        self.last = (best[1].x, best[1].y)
        return True

    def try_block(self, tb, colour, style=None, step=None):
        cands = []
        leads = [tb - T(step - k) for k in LEAD_STEPS] if step is not None else [0.95, 1.3]
        for (x, y, tilt, any_dir, (w, h)) in self.block_candidates(style=style):
            for lead in leads:
                b = Blk('blk', x, y, w, h, tilt, any_dir, colour, tb - lead, tb)
                cp = cut_points(b, 0.0 if any_dir else None)
                if cp is None:
                    continue
                if not (self.inside(cp[0]) and self.inside(cp[1], 0.0)):
                    continue
                if any(dist((x, y), (o.cx, o.cy)) < 1.8 and o.deadline > b.spawn for o in self.items if isinstance(o, Blk)):
                    continue
                ok, knots, sl = plan(self.items + [b], self.start, self.t0)
                if not ok or not sl or sl[-1] < 0.1:
                    continue
                cands.append((sl[-1] + 0.25 * (lead - LEAD_MIN), b, knots))
                break               # the shortest lead that works for this position
        cands.sort(key=lambda c: c[0])
        for score, b, knots in cands[:6]:
            ok, ev = simulate(knots, [x for x in self.items + [b] if isinstance(x, Blk)],
                              [x for x in self.items + [b] if isinstance(x, Orb)])
            if ok:
                self.items.append(b)
                self.n_blocks += 1
                prev = self.last
                self.last = (knots[-1][1], knots[-1][2])
                cp = cut_points(b, 0.0 if b.any else None)
                self.last_heading = cp[2] if cp else self.last_heading
                return True
        return False


def _clone(B):
    c = Builder.__new__(Builder)
    c.__dict__.update(B.__dict__)
    c.items = list(B.items)
    c.steps = list(B.steps)
    c.rng = random.Random()
    c.rng.setstate(B.rng.getstate())
    return c


def orb_options(B, tb, colour, k=3, secs=4.0):
    """Up to k different builders with a colour orb landed at tb (the far-apart spots first)."""
    found = []
    for pos in B.orb_candidates():
        if B.items and dist(pos, B.last) > 0.75 * ck.cur_v() * 0.9 + ORB_R:
            continue
        o = Orb('orb', pos[0], pos[1], tb, colour, secs)
        ok, knots, sl = plan(B.items + [o], B.start, B.t0)
        if ok:
            found.append((dist(pos, B.last), o))
    found.sort(key=lambda f: -f[0])
    out, used = [], []
    for d, o in found:
        if all(dist((o.x, o.y), u) > 1.2 for u in used):
            c = _clone(B)
            c.items.append(o)
            c.last = (o.x, o.y)
            out.append(c)
            used.append((o.x, o.y))
            if len(out) >= k:
                break
    return out


HARDEST = False      # False: among the routes that work, take the more comfortable one (the density is the challenge)


def block_options(B, tb, colour, style, step, k=4, hardest=None):
    """Up to k different builders with a block cut at tb (appears LEAD_STEPS before the beat), each one checked
    with the full block rules."""
    hardest = HARDEST if hardest is None else hardest
    cands = []
    leads = [tb - T(step - n) for n in LEAD_STEPS]
    for (x, y, tilt, any_dir, (w, h)) in B.block_candidates(style=style):
        for lead in leads:
            b = Blk('blk', x, y, w, h, tilt, any_dir, colour, tb - lead, tb)
            cp = cut_points(b, 0.0 if any_dir else None)
            if cp is None:
                continue
            if not (B.inside(cp[0]) and B.inside(cp[1], 0.0)):
                continue
            if any(dist((x, y), (o.cx, o.cy)) < 1.8 and o.deadline > b.spawn for o in B.items if isinstance(o, Blk)):
                continue
            ok, knots, sl = plan(B.items + [b], B.start, B.t0)
            if not ok or not sl or sl[-1] < 0.1:
                continue
            cands.append(((sl[-1] if hardest else -sl[-1]) + 0.25 * (lead - LEAD_MIN), b, knots))
            break
    cands.sort(key=lambda c: c[0])
    out = []
    for score, b, knots in cands[:max(k * 3, 8)]:
        if len(out) >= k:
            break
        ok, ev = simulate(knots, [x for x in B.items + [b] if isinstance(x, Blk)],
                          [x for x in B.items + [b] if isinstance(x, Orb)])
        if not ok:
            continue
        c = _clone(B)
        c.items.append(b)
        c.n_blocks += 1
        c.last = (knots[-1][1], knots[-1][2])
        cp = cut_points(b, 0.0 if b.any else None)
        c.last_heading = cp[2] if cp else c.last_heading
        out.append(c)
    return out


def _beam(seg, t_apply, phases, steps, start, seed, width=5, k=4):
    """Beam search over the beats of the pattern: at every beat the builder either leaves it out or puts in the next
    thing (the colour orb, then the blocks of that colour); the states with the most blocks are kept."""
    root = Builder(seg, t_apply, start, seed)
    beam = [(root, 0, 0, True)]
    for s in steps:
        tb = T(s)
        nxt = []
        for (B, pi, count, need_orb) in beam:
            nxt.append((B, pi, count, need_orb))
            if pi >= len(phases):
                continue
            ph = phases[pi]
            B.size = ph.get('size', (1.5, 1.5))
            if need_orb:
                for B2 in orb_options(B, tb, ph['colour'], 3, ph.get('secs', 7.5)):
                    B2.steps.append(s)
                    nxt.append((B2, pi, 0, False))
            else:
                for B2 in block_options(B, tb, ph['colour'], ph.get('style'), s, k):
                    B2.steps.append(s)
                    c2 = count + 1
                    if c2 >= ph['n']:
                        nxt.append((B2, pi + 1, 0, True))
                    else:
                        nxt.append((B2, pi, c2, False))

        def score(st):
            B_, pi_, count_, need_ = st
            n_orbs = sum(1 for x in B_.items if isinstance(x, Orb))
            return B_.n_blocks + 0.6 * n_orbs
        nxt.sort(key=lambda st: -score(st))
        beam = nxt[:width]
    best = max(beam, key=lambda st: st[0].n_blocks)[0]
    while best.items and isinstance(best.items[-1], Orb):       # an orb with no blocks after it is useless
        best.items.pop()
        best.steps.pop()
    return best


def _attempt(seg, t_apply, t_end, phases, level, who, min_gap, seed, start, steps):
    B = Builder(seg, t_apply, start, seed)
    pi, count, need_orb = 0, 0, True
    for s in steps:
        if pi >= len(phases):
            break
        ph = phases[pi]
        tb = T(s)
        B.size = ph.get('size', (1.5, 1.5))
        if need_orb:
            if B.try_orb(tb, ph['colour']):
                need_orb, count = False, 0
                B.steps.append(s)
        else:
            if B.try_block(tb, ph['colour'], ph.get('style'), step=s):
                B.steps.append(s)
                count += 1
                if count >= ph['n']:
                    need_orb, pi = True, pi + 1
    while B.items and isinstance(B.items[-1], Orb):      # an orb with no blocks after it is useless
        B.items.pop()
        B.steps.pop()
    return B


def build_blocks(seg, t_apply, t_end, phases, name, level=2, who=rh.LOW, min_gap=2, seed=0,
                 start=(0.0, 0.0), verbose=False, attempts=5, beam=0):
    """phases = [dict(colour=RED|BLUE, n=blocks, style='flow'|'ring'|'cross'|'any'|'anyflow'|'rand', size=(w,h))].
    Several random seeds are tried; the pattern with the most blocks is kept."""
    from phase1_patterns import events_between
    cx, cy, w, h = seg.arena
    far = math.hypot(w / 2, h / 2)
    lo = t_apply + 0.30 + 0.9 + 0.1          # the player starts in the middle of every new box (the route is planned from there)
    hi = t_end - 0.12
    steps = events_between(lo, hi, level, who, min_gap)
    best = None
    if beam:
        for k in range(attempts):
            B = _beam(seg, t_apply, phases, steps, start, seed + 101 * k, width=beam)
            nb = sum(1 for x in B.items if isinstance(x, Blk))
            if best is None or nb > best[0]:
                best = (nb, B)
    else:
        for k in range(attempts):
            B = _attempt(seg, t_apply, t_end, phases, level, who, min_gap, seed + 101 * k, start, steps)
            nb = sum(1 for x in B.items if isinstance(x, Blk))
            if best is None or nb > best[0]:
                best = (nb, B)
    B = best[1]
    assert best[0] > 0, 'no block could be placed'
    items = B.items
    # a trailing orb with no blocks after it is useless: drop it
    while items and isinstance(items[-1], Orb):
        items.pop()
    ok, knots, sl = plan(items, start, t_apply)
    blocks = [x for x in items if isinstance(x, Blk)]
    orbs = [x for x in items if isinstance(x, Orb)]
    sim_ok, ev = simulate(knots, blocks, orbs)
    assert ok and sim_ok, ('block route failed', [e for e in ev if e[0] != 'cut' and e[0] != 'orb'][:4])
    # attacks
    for o in orbs:
        seg.attacks.append(attack('%s orb %.2f' % (name, o.tb), 1, o.tb - o.lead, o.lead, o.x, o.y, 2.0, 2.0,
                                  circleRadius=1, color=o.colour, colourSeconds=o.secs))
    for i, b in enumerate(blocks):
        seg.attacks.append(attack('%s block %d' % (name, i + 1), 0, b.spawn, b.deadline - b.spawn + 0.1,
                                  b.cx, b.cy, b.w, b.h, safeSide=0, anyDirection=1 if b.any else 0,
                                  color=b.colour, blockAngle=round(b.tilt, 2)))
    seg.extra['route'] = knots
    seg.extra['blocks'] = blocks
    seg.extra['orbs_b'] = orbs
    seg.extra['slacks'] = sl
    seg.extra['kept'] = [(st, 0) for st in B.steps]
    seg.extra['wanted'] = len(steps)
    seg.hits = [b.deadline for b in blocks]
    seg.vis = [min([o.tb - o.lead for o in orbs] + [b.spawn for b in blocks]),
               max([o.tb + 0.35 for o in orbs] + [b.deadline for b in blocks])]
    return items
