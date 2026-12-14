"""Writes 'Stage 07 - Slider Test' (Osu sliders) and checks it is fair.

The track builders here are the same maths as Assets/Scripts/OffbeatSlider.cs
(linear, perfect-circle arc, bezier with sharp corners, catmull). For every
slider the script checks:
  * the whole track stays inside the arena (with the player's inset),
  * the ball is slower than the player (5 u/s) so it can be followed,
  * the player can get from the end of one slider to the first circle of the
    next in time (at a safe 80% of full speed, plus a reaction margin).
It also draws preview_sliders.png (a Python redraw, not a Unity screenshot).

Run:  python3 -I tools/make_slider_test_stage.py [--write]
"""
import os, sys, math, uuid
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_offbeat_stage as m
from PIL import Image, ImageDraw

ROOT = m.ROOT
OUT = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 07 - Slider Test.asset')
REF = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 03 - DDR Test.asset')
STEP = 0.04
PLAYER_SPEED = 5.0
SAFE = 0.8
REACT = 0.3
APPROACH = 1.0
BALL_SPEED = 3.5
HEAD_SIZE = 1.5
ARENA = (-5.6, 5.6, -3.0, 3.0)   # track centres stay inside (the player is inset 0.2)


def lerp(a, b, k): return (a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k)
def dist(a, b): return math.hypot(a[0] - b[0], a[1] - b[1])


def add_line(r, a, b):
    n = max(1, math.ceil(dist(a, b) / STEP))
    for i in range(n + 1): r.append(lerp(a, b, i / n))


def arc_points(c):
    r = []
    if len(c) < 3:
        add_line(r, c[0], c[-1]); return r
    a, b, d = c[0], c[1], c[2]
    det = 2 * (a[0] * (b[1] - d[1]) + b[0] * (d[1] - a[1]) + d[0] * (a[1] - b[1]))
    if abs(det) < 1e-4:
        add_line(r, a, b); add_line(r, b, d); return r
    a2 = a[0] ** 2 + a[1] ** 2; b2 = b[0] ** 2 + b[1] ** 2; d2 = d[0] ** 2 + d[1] ** 2
    cx = (a2 * (b[1] - d[1]) + b2 * (d[1] - a[1]) + d2 * (a[1] - b[1])) / det
    cy = (a2 * (d[0] - b[0]) + b2 * (a[0] - d[0]) + d2 * (b[0] - a[0])) / det
    rad = dist((cx, cy), a)
    a0 = math.atan2(a[1] - cy, a[0] - cx); ae = math.atan2(d[1] - cy, d[0] - cx)
    cross = (b[0] - a[0]) * (d[1] - a[1]) - (b[1] - a[1]) * (d[0] - a[0])
    sweep = ae - a0
    if cross > 0:
        while sweep <= 0: sweep += 2 * math.pi
    else:
        while sweep >= 0: sweep -= 2 * math.pi
    n = max(4, math.ceil(abs(sweep) * rad / STEP))
    for i in range(n + 1):
        ang = a0 + sweep * i / n
        r.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    return r


def add_bezier(r, p):
    poly = sum(dist(p[i - 1], p[i]) for i in range(1, len(p)))
    n = max(4, math.ceil(poly / STEP))
    for i in range(n + 1):
        u = i / n
        tmp = list(p)
        for level in range(len(p) - 1, 0, -1):
            for k in range(level): tmp[k] = lerp(tmp[k], tmp[k + 1], u)
        r.append(tmp[0])


def bezier_points(c):
    r = []; seg = []; i = 0
    while i < len(c):
        seg.append(c[i])
        if i + 1 < len(c) and dist(c[i + 1], c[i]) < 1e-3:
            if len(seg) >= 2: add_bezier(r, seg)
            seg = [c[i]]; i += 1
        i += 1
    if len(seg) >= 2: add_bezier(r, seg)
    if not r: add_line(r, c[0], c[-1])
    return r


def catmull_points(c):
    r = []
    for i in range(len(c) - 1):
        p0 = c[max(i - 1, 0)]; p1 = c[i]; p2 = c[i + 1]; p3 = c[min(i + 2, len(c) - 1)]
        n = max(4, math.ceil(dist(p1, p2) / STEP))
        for k in range(n + 1):
            u = k / n; u2 = u * u; u3 = u2 * u
            r.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * u + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * u2
                                  + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * u3) for j in (0, 1)))
    return r


def track(shape, pts):
    if shape == 1: dense = arc_points(pts)
    elif shape == 2: dense = bezier_points(pts)
    elif shape == 3: dense = catmull_points(pts)
    else:
        dense = []
        for i in range(len(pts) - 1): add_line(dense, pts[i], pts[i + 1])
    L = sum(dist(dense[i - 1], dense[i]) for i in range(1, len(dense)))
    return dense, max(L, 0.2)


SHAPES = dict(Linear=0, Arc=1, Bezier=2, Catmull=3)
COLOURS = dict(Green=1, Red=2, Blue=3, Yellow=4)
# (name, shape, absolute points, repeats, colour)
SLIDERS = [
    ('Straight', 'Linear', [(-4, -2), (0, -2)], 0, 'Green'),
    ('Arc', 'Arc', [(-1, 1), (1.5, 2.4), (4, 0.6)], 0, 'Blue'),
    ('Smooth S', 'Bezier', [(3.5, -2.3), (1.2, -0.3), (-1.2, -3.0), (-3.5, -1.0)], 0, 'Yellow'),
    ('Sharp corner', 'Bezier', [(-4, 2.2), (-2, 0.4), (-2, 0.4), (0, 2.4), (2, 0.4)], 0, 'Red'),
    ('Catmull', 'Catmull', [(1.0, -1.8), (3.2, -0.6), (3.6, 1.6), (1.4, 2.4), (-0.6, 1.0)], 0, 'Green'),
    ('Zigzag', 'Linear', [(-4, -2), (-2, 0), (-4, 1.6), (-2, 2.4)], 0, 'Blue'),
    ('Arc and back', 'Arc', [(0, 2.2), (2.2, 0), (0, -2.2)], 1, 'Yellow'),
    ('Back and forth', 'Linear', [(-3.5, 0), (3.5, 0)], 2, 'Red'),
    ('Long S', 'Bezier', [(-4.5, -2.2), (-2, 2.8), (2, -2.8), (4.5, 2.2)], 0, 'Green'),
]


# Orbs mixed in between the sliders: ('orb', x, y, colour)
ORB_TIME = 1.5
ORB_R = 1.0
ORBS_AFTER = {
    'Straight': [('orb', 3.0, -1.0, 'Yellow'), ('orb', -3.0, 1.8, 'Green')],
    'Arc': [('orb', -3.2, -1.8, 'Red')],
    'Sharp corner': [('orb', 4.0, -2.0, 'Blue')],
    'Zigzag': [('orb', 3.2, 1.0, 'Green'), ('orb', 0.0, -2.0, 'Yellow')],
    'Back and forth': [('orb', 0.0, 2.0, 'Red'), ('orb', -4.0, -2.0, 'Blue')],
}


def build():
    out = []
    t_free = m.T(16)             # nothing can be needed before this
    prev_end = None
    prev_time = t_free

    def place(first_pos, reach, floor_time):
        """Earliest beat the player can be at first_pos after the previous thing."""
        need = prev_time
        if prev_end is not None:
            need = prev_time + max(0.0, dist(prev_end, first_pos) - reach) / (PLAYER_SPEED * SAFE) + REACT
        step = 0
        while m.T(step) < max(need, floor_time):
            step += 1
        while step % 2: step += 1
        return m.T(step)

    for name, shape, pts, reps, colour in SLIDERS:
        dense, L = track(SHAPES[shape], pts)
        total = L * (reps + 1) / BALL_SPEED
        for p in dense:
            assert ARENA[0] <= p[0] <= ARENA[1] and ARENA[2] <= p[1] <= ARENA[3], (name, p)
        hit = place(dense[0], 0.6, t_free + APPROACH)
        end_pos = dense[-1] if reps % 2 == 0 else dense[0]
        out.append(dict(kind='slider', name=name, shape=shape, pts=pts, reps=reps, colour=colour,
                        hit=hit, start=hit - APPROACH, end=hit + total, length=L, dense=dense,
                        end_pos=end_pos))
        prev_end = end_pos; prev_time = hit + total

        for k, (_, ox, oy, ocol) in enumerate(ORBS_AFTER.get(name, [])):
            assert ARENA[0] <= ox <= ARENA[1] and ARENA[2] <= oy <= ARENA[3], (name, ox, oy)
            ohit = place((ox, oy), ORB_R * 0.8, prev_time)
            out.append(dict(kind='orb', name='%s orb %d' % (name, k + 1), x=ox, y=oy, colour=ocol,
                            hit=ohit, start=ohit - ORB_TIME, end=ohit, dense=[(ox, oy)], end_pos=(ox, oy)))
            prev_end = (ox, oy); prev_time = ohit
    return out


def preview(items):
    sliders = [i for i in items if i['kind'] == 'slider']
    S = 60
    W, H = int(12 * S), int(7 * S)
    cols = 3
    rows = math.ceil(len(sliders) / cols)
    sheet = Image.new('RGB', (W * cols // 2, H * rows // 2 + 0), (8, 8, 12))
    for idx, s in enumerate(sliders):
        im = Image.new('RGB', (W, H), (0, 0, 0)); d = ImageDraw.Draw(im)
        d.rectangle([0, 0, W - 1, H - 1], outline=(255, 255, 255), width=3)
        R = HEAD_SIZE / 2 * S

        def px(p): return (W / 2 + p[0] * S, H / 2 - p[1] * S)
        for pass_r, col in ((R, (255, 255, 255)), (R - 3, (20, 40, 25))):
            for p in s['dense'][::2]:
                x, y = px(p); d.ellipse([x - pass_r, y - pass_r, x + pass_r, y + pass_r], fill=col)
        x, y = px(s['dense'][0]); d.ellipse([x - R, y - R, x + R, y + R], fill=(10, 230, 50), outline=(255, 255, 255), width=3)
        x, y = px(s['dense'][-1]); d.ellipse([x - R, y - R, x + R, y + R], outline=(255, 255, 255), width=2)
        d.text((12, 8), '%s  (%s, repeats %d, %.1fs)' % (s['name'], s['shape'], s['reps'], s['end'] - s['hit']), fill=(255, 255, 255))
        im = im.resize((W // 2, H // 2), Image.NEAREST)
        sheet.paste(im, ((idx % cols) * (W // 2), (idx // cols) * (H // 2)))
    sheet.save('/tmp/preview_sliders.png')


YAML_ATTACK = '''  - attackName: %(name)s
    attackType: 5
    startTime: %(start).4f
    duration: %(dur).3f
    movementStartDelay: %(approach)g
    position: {x: %(px).4f, y: %(py).4f}
    size: {x: %(hs)g, y: %(hs)g}
    visibleOutsideArena: 0
    movementType: 1
    movementSpeed: %(speed)g
    path: []
    straightPath:
%(pts)s
    bounceOffWalls: 0
    maxBounces: 5
    rotationType: 0
    rotationSpeed: 180
    rotateDuringDelay: 1
    rotateDuringMovement: 1
    safeSide: 0
    anyDirection: 0
    circleRadius: %(hr)g
    colourSeconds: 0
    color: %(colour)d
    arrowFacing: 0
    ddrLaneNumber: 0
    pianoColumn: 0
    gdKind: 0
    gdVariant: 0
    gdCeiling: 0
    sliderShape: %(shape)d
    sliderRepeats: %(reps)d'''


YAML_ORB = '''  - attackName: %(name)s
    attackType: 1
    startTime: %(start).4f
    duration: %(dur)g
    movementStartDelay: 0
    position: {x: %(x).4f, y: %(y).4f}
    size: {x: 2, y: 2}
    visibleOutsideArena: 0
    movementType: 0
    movementSpeed: 3
    path: []
    straightPath: []
    bounceOffWalls: 0
    maxBounces: 5
    rotationType: 0
    rotationSpeed: 180
    rotateDuringDelay: 1
    rotateDuringMovement: 1
    safeSide: 0
    anyDirection: 0
    circleRadius: 1
    colourSeconds: 0
    color: %(colour)d
    arrowFacing: 0
    ddrLaneNumber: 0
    pianoColumn: 0
    gdKind: 0
    gdVariant: 0
    gdCeiling: 0
    sliderShape: 0
    sliderRepeats: 0'''


def write(sliders):
    ref = open(REF).read()
    script = [l for l in ref.splitlines() if 'm_Script' in l][0].split('guid: ')[1].split(',')[0]
    length = sliders[-1]['end'] + 2.0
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
  m_Name: Stage 07 - Slider Test
  m_EditorClassIdentifier: Assembly-CSharp::OffbeatStage
  stageName: Slider Test
  stageLength: %.1f
  playerColours: 0
  musicResource: Music/OffbeatTheme
  musicOffset: 0
  arenaBlackoutSeconds: 0.25
  ddrLanePitch: 1.2
  ddrArrowSize: 1.0417
  ddrTopInset: 0.75
  arenaChanges: []
  attacks:
''' % (script, length)
    body = []
    for s in sliders:
        if s['kind'] == 'orb':
            body.append(YAML_ORB % dict(name=s['name'], start=s['start'], dur=ORB_TIME, x=s['x'], y=s['y'],
                                        colour=COLOURS[s['colour']]))
            continue
        p0 = s['pts'][0]
        rel = '\n'.join('    - {x: %.4f, y: %.4f}' % (p[0] - p0[0], p[1] - p0[1]) for p in s['pts'])
        body.append(YAML_ATTACK % dict(name=s['name'], start=s['start'], dur=APPROACH + s['end'] - s['hit'] + 0.5,
                                       approach=APPROACH, px=p0[0], py=p0[1], hs=HEAD_SIZE, speed=BALL_SPEED,
                                       pts=rel, hr=0.75, colour=COLOURS[s['colour']],
                                       shape=SHAPES[s['shape']], reps=s['reps']))
    open(OUT, 'w').write(head + '\n'.join(body) + '\n')
    meta = OUT + '.meta'
    if not os.path.exists(meta):
        mm = open(REF + '.meta').read().splitlines()
        open(meta, 'w').write('\n'.join('guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in mm) + '\n')
    print('wrote', OUT)


if __name__ == '__main__':
    sl = build()
    for s in sl:
        print('%-22s hit %6.2fs  ends %6.2fs' % (s['name'], s['hit'], s['end']))
    assert BALL_SPEED < PLAYER_SPEED * SAFE, 'ball too fast to follow'
    print('every track is inside the arena, the ball is slower than the player, and each next circle is reachable in time')
    preview(sl)
    if '--write' in sys.argv:
        write(sl)
