"""Writes 'Stage 06 - Geometry Dash Test' and PROVES it can be cleared.

The same physics as Assets/Scripts/OffbeatGdMode.cs is simulated here (gravity,
jump, landing, block sides, spike hit masks from the real sprites, pads, orbs,
pits). A search tries every way of holding / releasing W every 1/30 s and
checks that at least one way gets through the whole stage without a strike.
Hazard hits use the real PNG pixels in Assets/Resources/GD.

Run:  python3 -I tools/make_gd_test_stage.py
"""
import os, sys, math, bisect, uuid
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
import make_offbeat_stage as m              # beat map only (m.T)

ROOT = m.ROOT
# The song's beat (a straight-line fit through every measured 16th-note time): the floor glow pulses on it.
_slope, _icpt = np.polyfit(np.arange(len(m.TIMES)), m.TIMES, 1)
BEAT, BEAT_OFFSET = 4 * float(_slope), float(_icpt)
OUT = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 06 - Geometry Dash Test.asset')
REF = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 03 - DDR Test.asset')
GD = os.path.join(ROOT, 'Assets/Resources/GD')

# ---- constants: keep in step with OffbeatGdMode.cs
PPU = 48.0
TILE = 32 / 48
PS = 0.3
FLOOR_H = 0.5
SPEED = 6.0
# Cube: Geometry Dash's own jump (2.17 blocks high, 4.48 blocks long; a yellow pad throws 16/11.18 times as
# fast as a jump, an orb gives a jump's push), scaled to the stage speed. Same formulas as ApplyJumpPhysics.
JUMP_H_BLOCKS, JUMP_L_BLOCKS, PAD_POWER, ORB_POWER = 2.17, 4.48, 16 / 11.18, 1.0
_APEX = JUMP_H_BLOCKS * TILE
_AIR = JUMP_L_BLOCKS * TILE / SPEED
GRAV = 8 * _APEX / (_AIR * _AIR)
JUMP = 4 * _APEX / _AIR
PAD = JUMP * PAD_POWER
ORB = JUMP * ORB_POWER
# Ship: Geometry Dash's own numbers in blocks (see OffbeatGdMode.cs), scaled to the stage speed.
GD_BPS = 10.386
_K = 6.0 / GD_BPS                    # SPEED / GD_BPS  (SPEED is set below; 6.0 for every test stage)
SHIP_SC = 0.6                        # shipVerticalScale
SHIP_RISE, SHIP_FALL = 16.0 * _K * SHIP_SC, 12.8 * _K * SHIP_SC
SHIP_A = 46.0 * _K * _K / (32 / 48) * SHIP_SC
SHIP_PAD = 13 / 48 - 0.15
SHIP_HALF_W = 0.15
SHIP_HALF_H = 0.2
SHIP_HAZ = 0.09
PORTAL_W, PORTAL_H = 23 / 48, 76 / 48
LAND_TOL, SHIP_LAND_TOL, HIT_INSET, MIN_PIX, ORB_BUF = 0.1, 0.06, 0.04, 4, 0.08
ARENA = dict(cx=0.0, cy=0.0, w=12.0, h=4.5)
MINX, MAXX = -6.0, 6.0
MINY, MAXY = -2.25, 2.25
FLOOR_TOP = MINY + FLOOR_H
PX = MINX + 2.5
BLACKOUT = 0.25
H = 1 / 120.0
DECIDE = 4                                  # substeps per decision (1/30 s)

KIND = dict(Spike=0, TinySpike=1, LittleSpikes=2, MediumSpikes=3, Block=4, HalfBlock=5,
            JumpPad=6, JumpOrb=7, Pylon=8, Gap=9, PortalShip=10, PortalCube=11)
SPR = {0: ['spike'] * 3, 1: ['tinyspike'] * 3, 2: ['littlespike', 'littlespike1', 'littlespike2'],
       3: ['mediumspike', 'mediumspike1', 'mediumspike2']}
_masks = {}


def mask(name):
    if name not in _masks:
        a = np.array(Image.open(os.path.join(GD, 'gd_%s.png' % name)).convert('RGBA'))
        _masks[name] = a[:, :, 3] > 20
    return _masks[name]


class Ob:
    pass


OBS = []        # obstacles (dicts as objects)


def add(kind, arrival_step, tiles_w=1, tiles_h=1, elev=0.0, ceiling=False, variant=0, at=None):
    o = Ob()
    o.kind = KIND[kind]
    o.name = kind
    o.arrival = at if at is not None else m.T(arrival_step)
    o.ceiling, o.variant, o.tw, o.th, o.elev = ceiling, variant, tiles_w, tiles_h, elev
    if o.kind == 4: o.w, o.h = tiles_w * TILE, tiles_h * TILE
    elif o.kind == 5: o.w, o.h = tiles_w * TILE, TILE / 2
    elif o.kind == 9: o.w, o.h = tiles_w * TILE, FLOOR_H
    elif o.kind in (0, 1, 2, 3): o.w, o.h = tiles_w * TILE, TILE   # a carpet of spikes
    elif o.kind in (10, 11): o.w, o.h = PORTAL_W, PORTAL_H
    else: o.w, o.h = TILE, TILE
    e = elev * TILE
    if o.kind == 9: o.bottom = FLOOR_TOP - FLOOR_H
    elif ceiling: o.bottom = MAXY - e - o.h
    elif o.kind == 7: o.bottom = FLOOR_TOP + e - o.h / 2
    else: o.bottom = FLOOR_TOP + e
    o.x0 = MAXX + o.w / 2 + 0.05
    o.spawn = o.arrival - (o.x0 - PX) / SPEED           # time it appears
    o.masks = [mask(SPR[o.kind][(i * 2 + variant) % 3]) for i in range(tiles_w)] if o.kind in SPR else None
    o.id = len(OBS)
    OBS.append(o)
    return o


def xof(o, t):
    return o.x0 - SPEED * (t - o.spawn)


def hazard_hit(o, x, bl, br, bb, bt):
    if o.ceiling:
        r0 = math.floor((bb - o.bottom) * PPU); r1 = math.floor((bt - o.bottom) * PPU)
    else:
        top = o.bottom + TILE
        r0 = math.floor((top - bt) * PPU); r1 = math.floor((top - bb) * PPU)
    r0 = max(0, r0); r1 = min(31, r1)
    if r0 > r1:
        return False
    total = 0
    left0 = x - o.w / 2
    for i, mk in enumerate(o.masks):
        left = left0 + i * TILE
        c0 = max(0, math.floor((bl - left) * PPU)); c1 = min(31, math.floor((br - left) * PPU))
        if c0 > c1:
            continue
        total += int(mk[r0:r1 + 1, c0:c1 + 1].sum())
    return total >= MIN_PIX


_SHIP = None


def ship_shape():
    """Every opaque pixel of the ship picture as a point, per tilt bucket (-12..12 steps of 5 degrees);
    'inner' leaves out the outermost ring of pixels."""
    global _SHIP
    if _SHIP is None:
        a = np.array(Image.open(os.path.join(GD, 'gd_ship.png')).convert('RGBA'))[:, :, 3] > 20
        h, w = a.shape
        pad = np.pad(a, 1, constant_values=False)
        inner = a.copy()
        for dr in (-1, 0, 1):
            for dc in (-1, 0, 1):
                inner &= pad[1 + dr:1 + dr + h, 1 + dc:1 + dc + w]
        rr, cc = np.nonzero(a)
        lx = (cc + 0.5 - w / 2) / PPU
        ly = (h / 2 - (rr + 0.5)) / PPU
        im = inner[rr, cc]
        out = {}
        for b in range(-12, 13):
            rad = math.radians(b * 5)
            c, s_ = math.cos(rad), math.sin(rad)
            px = lx * c - ly * s_
            py = lx * s_ + ly * c
            out[b] = (px, py, px[im], py[im])
        _SHIP = out
    return _SHIP


def ship_bucket(vy):
    ang = max(-60.0, min(60.0, math.degrees(math.atan2(vy, SPEED))))
    return math.floor(ang / 5 + 0.5)


def ship_hits_solid(o, x, cy, bucket):
    return (PX + SHIP_HALF_W > x - o.w / 2 + 0.01 and PX - SHIP_HALF_W < x + o.w / 2 - 0.01 and
            cy + SHIP_HALF_H > o.bottom + 0.01 and cy - SHIP_HALF_H < o.bottom + o.h - 0.01)


def ship_hits_hazard(o, x, cy, bucket):
    return hazard_hit(o, x, PX - SHIP_HAZ, PX + SHIP_HAZ, cy - SHIP_HAZ, cy + SHIP_HAZ)


def run_substeps(state, t, held, keydown, near):
    """Advance one decision (DECIDE substeps). Returns (new_state, new_t) or None if a strike happens."""
    bottom, vy, grounded, used, buf, ship = state
    used = set(used)
    half = PS / 2
    if keydown:
        buf = ORB_BUF
    for _ in range(DECIDE):
        pad = SHIP_PAD if ship else 0.0
        tol = SHIP_LAND_TOL if ship else LAND_TOL
        if ship:
            vy = min(SHIP_RISE, max(-SHIP_FALL, vy + SHIP_A * ((1.5 if vy < 0 else 1.0) if held else -(1.2 if vy > 0 else 0.8)) * H))
        elif grounded and held:
            vy, grounded = JUMP + GRAV * H * 0.5, False     # (the half step makes up for gravity acting first)
        prev = bottom
        if not ship:
            vy -= GRAV * H
        bottom += vy * H
        buf = max(0.0, buf - H)
        t += H
        xs = [(o, xof(o, t)) for o in near if o.spawn <= t]
        land = -1e9
        over_gap = any(o.kind == 9 and x - o.w / 2 <= PX - half and x + o.w / 2 >= PX + half for o, x in xs)
        if ship or not over_gap:
            land = FLOOR_TOP
        for o, x in xs:
            if o.kind in (4, 5) and not o.ceiling and o.id not in used:
                lw = SHIP_HALF_W if ship else half
                if PX + lw > x - o.w / 2 + 0.01 and PX - lw < x + o.w / 2 - 0.01 and prev >= o.bottom + o.h - tol:
                    land = max(land, o.bottom + o.h)
        if land > -1e8:
            land += pad
        landed = False
        if vy <= 0 and bottom <= land and prev >= land - tol:
            bottom, vy, landed = land, 0.0, True
        grounded = landed
        if ship and bottom < FLOOR_TOP + pad:
            bottom = FLOOR_TOP + pad
            if vy < 0: vy = 0.0
            grounded = True
        if bottom + PS + pad > MAXY:
            bottom = MAXY - PS - pad
            if vy > 0: vy = 0.0
        if not ship and bottom < FLOOR_TOP - FLOOR_H - 0.1:
            return None                                   # fell in a hole: a strike
        bl, br, bb, bt = PX - half + HIT_INSET, PX + half - HIT_INSET, bottom + HIT_INSET, bottom + PS - HIT_INSET
        if ship:
            bucket = ship_bucket(vy)
            cy = bottom + PS / 2
        for o, x in xs:
            if o.id in used:
                continue
            k = o.kind
            if k in (4, 5):
                if ship:
                    if ship_hits_solid(o, x, cy, bucket):
                        return None
                elif PX + half > x - o.w / 2 + 0.01 and PX - half < x + o.w / 2 - 0.01 and bottom < o.bottom + o.h - 0.01 and bottom + PS > o.bottom + 0.01:
                    return None
            elif k in (0, 1, 2, 3):
                if ship:
                    if abs(x - PX) < o.w / 2 + SHIP_HAZ and ship_hits_hazard(o, x, cy, bucket):
                        return None
                elif abs(x - PX) < o.w / 2 + half and hazard_hit(o, x, bl, br, bb, bt):
                    return None
            elif k in (10, 11):
                if x <= PX:
                    used.add(o.id)
                    want = (k == 10)
                    if want != ship or (want and not ship):
                        ship = want
                        grounded = False
                        if ship:
                            vy = min(SHIP_RISE, max(-SHIP_FALL, vy))
                            bucket = ship_bucket(vy)           # (the rest of this substep treats the cube as a ship)
                            cy = bottom + PS / 2
                    # (a portal that changes nothing leaves the state alone)
            elif ship:
                pass                                       # pads and orbs don't work in the ship
            elif k == 6:
                if abs(x - PX) < TILE / 2 + half * 0.5 and bottom <= o.bottom + 6 / PPU + 0.02 and vy <= 0.5:
                    used.add(o.id); vy, grounded = PAD + GRAV * H * 0.5, False
            elif k == 7:
                cx, cy, r = x, o.bottom + o.h / 2, 0.30
                dx = max(abs(PX - cx) - half, 0.0); dy = max(abs(bottom + half - cy) - half, 0.0)
                if dx * dx + dy * dy <= r * r and buf > 0:
                    buf = 0.0; used.add(o.id); vy, grounded = ORB + GRAV * H * 0.5, False
    return (bottom, vy, grounded, frozenset(used), buf, ship), t


LAST_ROUTE = []
PRESS_OK = None     # None: any press is allowed. Else a function t -> bool: a new press (or a held key at
                    # that moment) is only allowed where it says True (used to prove a level is clearable on the beat)


def survivable(t_start, t_end, beam=700):
    """Searches every hold / release pattern (a decision every 1/30 s). When ship sections make
    the search wide, only a spread of `beam` states is kept per step; any route found is then
    replayed exactly (no rounding) so a True answer is always a real, strike-free run."""
    obs = sorted(OBS, key=lambda o: o.arrival)
    arr = [o.arrival for o in obs]
    start = (FLOOR_TOP, 0.0, True, frozenset(), 0.0, False)
    layer = {('s',): (start, False, None)}      # key -> (exact state, held, parent key)
    history = []
    n_steps = int((t_end - t_start) * 30)
    widest = 0

    def near_for(tt):
        lo = bisect.bisect_left(arr, tt - 0.6); hi = bisect.bisect_right(arr, tt + 1.0)
        return obs[lo:hi]

    for step in range(n_steps):
        tt = t_start + step / 30.0
        near = near_for(tt)
        nxt = {}
        press_ok = PRESS_OK is None or PRESS_OK(tt)
        for key, (st, prevheld, _) in layer.items():
            for held in (False, True):
                if held and not press_ok and not st[5]:
                    continue                      # (the ship is flown with the key held: never restricted)
                res = run_substeps(st, tt, held, held and not prevheld, near)
                if res is None:
                    continue
                st2, _t = res
                b, v, g, u, bf, sh = st2
                if sh:
                    k2 = (round(b / 0.06), round(v / 0.6), g, u, round(bf, 2), held, sh)
                else:
                    k2 = (round(b, 2), round(v, 1), g, u, round(bf, 2), held, sh)
                if k2 not in nxt:
                    nxt[k2] = (st2, held, key)
        if len(nxt) > beam:
            keys = sorted(nxt)
            stride = len(keys) / beam
            nxt = {keys[int(i * stride)]: nxt[keys[int(i * stride)]] for i in range(beam)}
        history.append(layer)
        layer = nxt
        widest = max(widest, len(layer))
        if not layer:
            return False, tt, widest
    # replay one surviving route exactly
    key = next(iter(layer))
    holds = []
    for lay_i in range(len(history) - 1, -1, -1):
        st, held, parent = layer[key]
        holds.append(held)
        layer, key = history[lay_i], parent
    holds.reverse()
    global LAST_ROUTE
    LAST_ROUTE = holds
    st, prevheld = start, False
    for step, held in enumerate(holds):
        tt = t_start + step / 30.0
        res = run_substeps(st, tt, held, held and not prevheld, near_for(tt))
        if res is None:
            return False, tt, widest
        st, prevheld = res[0], held
    return True, t_end, widest


# ------------------------------------------------------------------ the stage
def scene(step, parts):
    """Pieces laid side by side along the floor. parts = (kind, tiles_wide, tiles_high, variant).
    The first piece's left edge reaches the cube on the beat `step`."""
    t0 = m.T(step)
    cum = 0
    for kind, w, h, v in parts:
        add(kind, 0, tiles_w=w, tiles_h=h, variant=v, at=t0 + (cum + w / 2) * TILE / SPEED)
        cum += w
    return cum * TILE / SPEED


def build():
    """Obstacles on the beat. Step numbers are 16th notes; 4 steps = one beat (0.57 s)."""
    s = 40
    # A: ordinary spikes
    add('Spike', s); s += 8
    add('Spike', s); s += 8
    add('Spike', s); add('Spike', s + 4); s += 12
    # half spikes: a row of three is one obstacle and one combo
    add('TinySpike', s, tiles_w=3); s += 12
    add('TinySpike', s); s += 10
    # B: carpets of small spikes along the floor (mixed drawings), jumped like a gap
    add('LittleSpikes', s, tiles_w=3, variant=0); s += 12
    add('MediumSpikes', s, tiles_w=2, variant=2); s += 12
    add('MediumSpikes', s, tiles_w=2, variant=1); s += 12
    add('LittleSpikes', s, tiles_w=3, variant=2); add('Spike', s + 8); s += 16
    # C: blocks and half blocks to land on
    add('Block', s); add('Spike', s + 4); s += 12
    add('HalfBlock', s, tiles_w=2); add('Spike', s + 6); s += 12
    add('Block', s, tiles_w=3); s += 12
    # D: gaps
    add('Gap', s, tiles_w=2); s += 10
    add('Gap', s, tiles_w=3); s += 12
    add('Gap', s, tiles_w=2); add('Spike', s + 7); s += 14
    # E: pad and orb
    add('JumpPad', s); add('LittleSpikes', s + 6, tiles_w=3, variant=1); s += 14
    add('Pylon', s); add('Pylon', s + 3, variant=0); add('Block', s + 6, tiles_w=2, tiles_h=1); s += 14
    add('JumpOrb', s, elev=1.6); add('Spike', s); s += 12
    # F: all together
    add('Spike', s); add('Block', s + 5); add('Gap', s + 11, tiles_w=2); s += 18
    add('LittleSpikes', s, tiles_w=3, variant=1); add('Gap', s + 8, tiles_w=2); add('MediumSpikes', s + 16, tiles_w=3, variant=2); s += 22
    add('Spike', s); add('Spike', s + 4); add('Spike', s + 8); s += 12
    # G: climbing pillars with spike carpet on the floor between them
    scene(s, [('LittleSpikes', 3, 1, 0), ('Block', 2, 1, 0), ('MediumSpikes', 2, 1, 1),
              ('Block', 2, 2, 0), ('LittleSpikes', 2, 1, 2), ('Block', 2, 3, 0),
              ('LittleSpikes', 2, 1, 1), ('Block', 2, 2, 0), ('MediumSpikes', 2, 1, 0),
              ('Block', 2, 1, 0)])
    s += 36
    return s


def write(stage_len, first_spawn):
    ref = open(REF).read()
    script = [l for l in ref.splitlines() if 'm_Script' in l][0].split('guid: ')[1].split(',')[0]
    begin = m.T(16)
    end_begin = stage_len
    length = end_begin + BLACKOUT + 2.0
    head = '''%%YAML 1.1
%%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: %s, type: 3}
  m_Name: Stage 06 - Geometry Dash Test
  m_EditorClassIdentifier: Assembly-CSharp::OffbeatStage
  stageName: Geometry Dash Test
  stageLength: %.1f
  playerColours: 0
  musicResource: Music/OffbeatTheme
  musicOffset: 0
  arenaBlackoutSeconds: %g
  ddrLanePitch: 1.2
  ddrArrowSize: 1.0417
  ddrTopInset: 0.75
  arenaChanges:
  - label: Geometry Dash strip
    time: %.4f
    blackout: 1
    center: {x: %g, y: %g}
    size: {x: %g, y: %g}
    geometryDash: 1
    gdSpeed: %g
    gdBeatSeconds: %.5f
    gdBeatOffset: %.4f
  - label: Back to the normal arena
    time: %.4f
    blackout: 1
    center: {x: 0, y: 0}
    size: {x: 12, y: 7}
    geometryDash: 0
  attacks:
''' % (script, length, BLACKOUT, begin, ARENA['cx'], ARENA['cy'], ARENA['w'], ARENA['h'], SPEED, BEAT, BEAT_OFFSET, end_begin)
    body = []
    for o in sorted(OBS, key=lambda o: o.spawn):
        body.append('\n'.join([
            '  - attackName: %s' % o.name, '    attackType: 4', '    startTime: %.4f' % o.spawn,
            '    duration: 1', '    movementStartDelay: 0',
            '    position: {x: 0, y: %g}' % o.elev, '    size: {x: %d, y: %d}' % (o.tw, o.th),
            '    visibleOutsideArena: 0', '    movementType: 0', '    movementSpeed: 3', '    path: []',
            '    straightPath: []', '    bounceOffWalls: 0', '    maxBounces: 5', '    rotationType: 0',
            '    rotationSpeed: 180', '    rotateDuringDelay: 1', '    rotateDuringMovement: 1',
            '    safeSide: 0', '    anyDirection: 0', '    circleRadius: 1', '    colourSeconds: 0',
            '    color: 0', '    arrowFacing: 0', '    ddrLaneNumber: 0', '    pianoColumn: 0',
            '    gdKind: %d' % o.kind, '    gdVariant: %d' % o.variant,
            '    gdCeiling: %d' % (1 if o.ceiling else 0)]))
    open(OUT, 'w').write(head + '\n'.join(body) + '\n')
    meta = OUT + '.meta'
    if not os.path.exists(meta):
        mm = open(REF + '.meta').read().splitlines()
        mm = ['guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in mm]
        open(meta, 'w').write('\n'.join(mm) + '\n')
    print('wrote', OUT, len(OBS), 'obstacles')


if __name__ == '__main__':
    last_step = build()
    t_begin = m.T(16) + BLACKOUT
    first = min(o.spawn for o in OBS)
    print('Geometry Dash starts at %.2fs, first obstacle appears %.2fs, %d obstacles' % (t_begin, first, len(OBS)))
    assert first >= t_begin + 0.2, 'obstacles would spawn before Geometry Dash starts'
    last = max(o.arrival for o in OBS)
    ok, when, widest = survivable(t_begin, last + 0.8)
    print('clearable without a strike:', ok, '| searched to %.2fs | most states alive at once: %d' % (when, widest))
    if ok and '--write' in sys.argv:
        write(last + 1.0, first)
