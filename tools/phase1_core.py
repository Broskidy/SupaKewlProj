"""Building blocks shared by the phase 1 patterns: segments, attack records, arena changes.

A SEGMENT is one pattern: one kind of attack, in one arena, from its first attack appearing to its
last one leaving.  Segments never overlap in time (checked at the end), which is how the stage keeps
to 'one attack pattern at a time'.
"""
import os, sys, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import make_offbeat_stage as m
import phase1_rhythm as rh
import phase1_check as ck

T = m.T
ROOT = m.ROOT
BS = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages')

GREEN, RED, BLUE, YELLOW = 1, 2, 3, 4          # OffbeatAttackColor
TOP, BOTTOM, LEFT, RIGHT = 0, 1, 2, 3          # OffbeatBlockSide
ARROW = 1.0417                                  # arrow picture size (world units)
BLACKOUT = 0.25
NORMAL = (0.0, 0.0, 12.0, 7.0)                  # arena centre x, y and size


class Seg:
    """One pattern."""

    def __init__(self, name, kind, arena=NORMAL, **kw):
        self.name, self.kind, self.arena = name, kind, arena
        self.attacks = []           # yaml attack dicts
        self.arrows = []            # arrows for the proof (dicts: start,dur,speed,p0,p1,hr,hold)
        self.orbs = []              # orbs for the proof (dicts: tb,x,y)
        self.vis = [1e9, -1e9]      # first appearance, last disappearance (seconds)
        self.hits = []              # the times (s) of the moments the pattern is built around
        self.extra = {}             # kind-specific records for the checkers
        self.changes = []           # arena changes this segment needs (dicts in yaml form)
        self.ceiling = None         # DDR: the player can't go above the grey arrow row
        self.v = ck.V               # the proof speed of this pattern (slower = harder)
        self.min_room = 1.0         # least safe area (units^2) the proof may leave the player
        self.__dict__.update(kw)

    def see(self, a, b):
        self.vis[0] = min(self.vis[0], a)
        self.vis[1] = max(self.vis[1], b)

    def window(self):
        """(first appearance, last disappearance) of everything the segment kept."""
        a, b = 1e9, -1e9
        for r in self.arrows:
            if 'vis' in r:
                a, b = min(a, r['vis'][0]), max(b, r['vis'][1])
        for o in self.orbs:
            a, b = min(a, o['tb'] - o.get('lead', 1.2)), max(b, o['tb'] + 0.35)
        a, b = min(a, self.vis[0]), max(b, self.vis[1])
        return a, b


def attack(name, kind, start, dur, x=0.0, y=0.0, w=1.0, h=1.0, **kw):
    a = dict(attackName=name, attackType=kind, startTime=round(start, 4), duration=round(dur, 4),
             movementStartDelay=0, position={'x': round(x, 4), 'y': round(y, 4)}, size={'x': w, 'y': h},
             visibleOutsideArena=0, movementType=0, movementSpeed=3, path=[], straightPath=[],
             bounceOffWalls=0, maxBounces=5, rotationType=0, rotationSpeed=180,
             rotateDuringDelay=1, rotateDuringMovement=1, safeSide=0, anyDirection=0,
             circleRadius=1, colourSeconds=0, color=0, arrowFacing=0, ddrLaneNumber=0,
             pianoColumn=0, pianoExtraRows=0, gdKind=0, gdVariant=0, gdCeiling=0, sliderShape=0,
             sliderRepeats=0, sliderKeys=[], blockAngle=0)
    a.update(kw)
    return a


def change(label, time, cx=0.0, cy=0.0, w=12.0, h=7.0, **kw):
    c = dict(label=label, time=round(time, 4), blackout=1, center={'x': cx, 'y': cy},
             size={'x': w, 'y': h}, pianoBoard=0, pianoColumns=4, pianoRows=5,
             geometryDash=0, gdSpeed=6)
    c.update(kw)
    return c


def arena_rect_of(arena, ceiling=None):
    return ck.player_rect(arena[0], arena[1], arena[2], arena[3], ceiling)


def _inside_window(p0, p1, speed, tb, pc, half):
    """Seconds (before, after tb) during which a point travelling p0 -> p1 and passing pc at tb
    is inside the arena box [-half[0], half[0]] x [lo, hi]: returns (t_enter, t_leave)."""
    L = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    ux, uy = (p1[0] - p0[0]) / L, (p1[1] - p0[1]) / L
    s_c = (pc[0] - p0[0]) * ux + (pc[1] - p0[1]) * uy      # distance along the path of the point pc
    ts = []
    n = 200
    for i in range(n + 1):
        s = L * i / n
        x, y = p0[0] + ux * s, p0[1] + uy * s
        if half[0] <= x <= half[1] and half[2] <= y <= half[3]:
            ts.append(tb + (s - s_c) / speed)
    return (min(ts), max(ts)) if ts else (tb, tb)


def add_arrow(seg, name, tb, p0, p1, speed, pc=None, facing=0, rotate=False, size=ARROW,
              ddr=0, hold=0.0, hr=None, box=None):
    """An arrow that flies from p0 to p1 and passes the point pc exactly at time tb (default pc =
    the point of its path nearest the arena centre).  rotate=True turns it to point the way it flies
    (it then uses the 'right' picture and Follow Movement)."""
    L = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    ux, uy = (p1[0] - p0[0]) / L, (p1[1] - p0[1]) / L
    if pc is None:
        s_c = -(p0[0] * ux + p0[1] * uy)
        s_c = min(max(s_c, 0.0), L)
        pc = (p0[0] + ux * s_c, p0[1] + uy * s_c)
    s_c = (pc[0] - p0[0]) * ux + (pc[1] - p0[1]) * uy
    start = tb - s_c / speed
    dur = L / speed
    kw = dict(movementType=1, movementSpeed=speed, size={'x': size, 'y': size},
              straightPath=[{'x': round(p0[0], 4), 'y': round(p0[1], 4)},
                            {'x': round(p1[0], 4), 'y': round(p1[1], 4)}],
              arrowFacing=facing, ddrLaneNumber=ddr)
    if rotate:
        kw.update(arrowFacing=4, rotationType=2)
    if hold:
        kw['ddrHoldLength'] = round(hold, 4)
    seg.attacks.append(attack(name, 2, start, dur, 0, 0, size, size, **kw))
    rec = dict(start=start, dur=dur, speed=speed, p0=p0, p1=p1, hr=hr if hr is not None else ck.HAZ,
               hold=hold, tb=tb)
    seg.arrows.append(rec)
    # when is it on screen? (inside the arena box; default the normal arena)
    cx, cy, w, h = seg.arena
    bx = box or (cx - w / 2 - size / 2, cx + w / 2 + size / 2, cy - h / 2 - size / 2, cy + h / 2 + size / 2)
    a, b = _inside_window(p0, p1, speed, tb, pc, bx)
    rec['vis'] = (a, b + (hold / speed if hold else 0.0))
    return rec


def add_orb(seg, name, tb, x, y, lead=1.2, color=GREEN, secs=0.0):
    """An osu orb that lands (pops) at time tb."""
    seg.attacks.append(attack(name, 1, tb - lead, lead, x, y, 2.0, 2.0, circleRadius=1, color=color,
                              colourSeconds=secs))
    seg.orbs.append(dict(tb=tb, x=x, y=y, color=color, lead=lead))
    seg.hits.append(tb)


def check_arrows(seg, t0, t1, name=None, verbose=True, want_route=False):
    """Proof for a segment made of arrows (and orbs)."""
    rect = arena_rect_of(seg.arena, seg.ceiling)
    r = ck.analyse(seg.arrows, seg.orbs, rect, t0, t1, name or seg.name, verbose=verbose,
                   want_route=want_route)
    r['ok'] = r['ok'] and r['tight'] * ck.RES ** 2 >= seg.min_room
    return r


def rows_y(n, pitch):
    """y of n horizontal lanes `pitch` apart, centred on the arena."""
    return [round((i - (n - 1) / 2) * pitch, 4) for i in range(n)]
