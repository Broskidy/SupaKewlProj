"""Writes 'Stage 08 - Attack Demo': one short example of every attack, back to
back, so everything can be seen in one run. Real patterns come later.

Sections (each begins with a blackout arena change where the arena differs):
  1. Beat Saber blocks (4 safe sides + any-direction) and Osu orbs
  2. Osu sliders (+ orbs)            - taken from Stage 07
  3. DDR arrows                      - taken from Stage 03
  4. Piano Tiles                     - taken from Stage 05
  5. Geometry Dash                   - built here and PROVED clearable with
                                        the same simulator as Stage 06

Run:  python3 -I tools/make_demo_stage.py [--write]
"""
import os, sys, copy, uuid, yaml
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_offbeat_stage as m
import make_gd_test_stage as g

ROOT = m.ROOT
BS = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages')
OUT = os.path.join(BS, 'Stage 08 - Attack Demo.asset')
BLACKOUT = 0.25


def load(name):
    txt = open(os.path.join(BS, name + '.asset')).read()
    head, body = txt.split('--- !u!114 &11400000\n')
    return yaml.safe_load(body)['MonoBehaviour']


def attack(name, kind, start, dur, x=0.0, y=0.0, w=1.0, h=1.0, **kw):
    a = dict(attackName=name, attackType=kind, startTime=round(start, 4), duration=dur,
             movementStartDelay=0, position={'x': x, 'y': y}, size={'x': w, 'y': h},
             visibleOutsideArena=0, movementType=0, movementSpeed=3, path=[], straightPath=[],
             bounceOffWalls=0, maxBounces=5, rotationType=0, rotationSpeed=180,
             rotateDuringDelay=1, rotateDuringMovement=1, safeSide=0, anyDirection=0,
             circleRadius=1, colourSeconds=0, color=0, arrowFacing=0, ddrLaneNumber=0,
             pianoColumn=0, gdKind=0, gdVariant=0, gdCeiling=0, sliderShape=0, sliderRepeats=0)
    a.update(kw)
    return a


def change(label, time, cx=0.0, cy=0.0, w=12.0, h=7.0, **kw):
    c = dict(label=label, time=round(time, 4), blackout=1, center={'x': cx, 'y': cy},
             size={'x': w, 'y': h}, pianoBoard=0, pianoColumns=4, pianoRows=5,
             geometryDash=0, gdSpeed=6)
    c.update(kw)
    return c


def shifted(a, delta, prefix):
    a = copy.deepcopy(a)
    a['startTime'] = round(a['startTime'] + delta, 4)
    a['attackName'] = prefix + a['attackName']
    return a


attacks, changes = [], []
t = 1.0

# What the demo contains:
#   'piano'     - only the Piano Tiles section (with long tiles)
#   'ddr_piano' - the DDR section (with hold arrows) then the Piano Tiles section (with long tiles)
#   'gd'        - the long spaceship demo
#   'all'       - blocks + orbs, sliders, DDR, piano, then the Geometry Dash section
DEMO = 'all'

if DEMO in ('all', 'ddr_piano', 'piano'):
    if DEMO == 'all':
        # ------------------------------------------------------------ 1. blocks + orbs
        # (safeSide: 0 top, 1 bottom, 2 left, 3 right; colour: 2 red, 3 blue)
        t0 = t
        BLOCKS = [('Block, cut from the top', 0, -3.0, 1.0, 2, 0),
                  ('Block, cut from the left', 2, 3.0, -1.0, 3, 0),
                  ('Block, cut from the bottom', 1, 0.0, 1.5, 2, 0),
                  ('Any-direction block A', 0, -2.5, 0.0, 2, 1),
                  ('Any-direction block B', 0, 3.0, 1.0, 3, 1)]
        for i, (name, side, x, y, col, anyd) in enumerate(BLOCKS):
            attacks.append(attack('Demo: ' + name, 0, t0 + i * 4.5, 4.5, x, y, 1.5, 1.5,
                                  safeSide=side, color=col, anyDirection=anyd))
        t = t0 + len(BLOCKS) * 4.5 + 1.0
        for i, (x, y, col) in enumerate([(0, 0, 1), (-4, 2, 4), (4, -2, 2), (0, 2, 3), (-3, -2, 1)]):
            attacks.append(attack('Demo: Orb %d' % (i + 1), 1, t + i * 1.7, 1.5, x, y, 2, 2,
                                  circleRadius=1, color=col))
        t = t + 5 * 1.7 + 2.5

        # ------------------------------------------------------------------- 2. sliders
        sl = load('Stage 07 - Slider Test')
        keep = [a for a in sl['attacks'] if a['startTime'] < 11.0]
        delta = t - 2.0
        for a in keep:
            attacks.append(shifted(a, delta, 'Demo: '))
        t = max(a['startTime'] for a in attacks) + 7.0

    if DEMO != 'piano':
        # ---------------------------------------------------------------------- 3. DDR
        ddr = load('Stage 03 - DDR Test')
        changes.append(change('DDR arena', t, 0, 1, 6, 9))
        ddr_keep = [a for a in ddr['attacks'] if a['startTime'] < (60.0 if DEMO == 'ddr_piano' else 14.0)]
        if DEMO == 'ddr_piano':
            # hold-arrow test: a few plain arrows to start, then 8 hold arrows of
            # different lengths (every lane twice: left, right, down, up, right, left,
            # up, down), one every ~4.4 s. The shortest a hold can be is about 1.9
            # units for up/down and 2.1 for left/right (that is the drawing's own length).
            tmpl = [a for a in ddr_keep if a.get('ddrHoldLength', 0)][0]
            ddr_keep = [a for a in ddr_keep if a['startTime'] < 6.7]
            first_hold = max(a['startTime'] for a in ddr_keep) + 2.4
            LANE_X, LANE_FACE = [-2.175, -0.725, 0.725, 2.175], [2, 3, 1, 4]
            LANES = [0, 3, 1, 2, 3, 0, 2, 1]
            LENGTHS = [2.2, 3.0, 4.5, 2.5, 6.0, 3.5, 9.0, 5.0]
            for k, (lane, ln) in enumerate(zip(LANES, LENGTHS)):
                a = copy.deepcopy(tmpl)
                a['attackName'] = 'DDR hold %d (len %.1f)' % (k + 1, ln)
                a['startTime'] = round(first_hold + 4.4 * k, 4)
                a['straightPath'] = [{'x': LANE_X[lane], 'y': -3.7}, {'x': LANE_X[lane], 'y': 4.65}]
                a['arrowFacing'] = LANE_FACE[lane]
                a['ddrLaneNumber'] = lane + 1
                a['ddrHoldLength'] = ln
                ddr_keep.append(a)
        for a in ddr_keep:
            attacks.append(shifted(a, t, 'Demo: '))
        t_end = t + max(a['startTime'] for a in ddr_keep) + 3.0
        t = t_end        # straight into the next arena: one shift, not two

    # ------------------------------------------------------------------- 4. Piano
    pi = load('Stage 05 - Piano Tiles Test')
    pch = [c for c in pi['arenaChanges'] if c.get('pianoBoard')][0]
    pdelta = t - pch['time']
    c = copy.deepcopy(pch); c['time'] = round(pch['time'] + pdelta, 4); c['label'] = 'Piano board'
    changes.append(c)
    p_keep = [a for a in pi['attacks'] if a['startTime'] < (pch['time'] + (40.0 if DEMO == 'piano' else 30.0) if DEMO in ('ddr_piano', 'piano') else 14.0)]
    for a in p_keep:
        attacks.append(shifted(a, pdelta, 'Demo: '))
    t_end = max(a['startTime'] for a in p_keep) + pdelta + 1.7 + 1.5
    t = t_end        # straight into the next arena: one shift, not two


if DEMO in ('all', 'gd'):
    # ------------------------------------------------------------- 5. Geometry Dash
    g.OBS.clear()
    begin = t + BLACKOUT                    # the cube starts here
    arr = begin + 2.0
    T = g.TILE / g.SPEED


    def at(kind, off, **kw):
        return g.add(kind, 0, at=arr + off, **kw)


    SHIP_ONLY = True        # a long spaceship demo; set False for the cube + short ship version

    if not SHIP_ONLY:
        pass

    def gate(off, floor_t, ceil_t, w=2):
        g.add('Block', 0, tiles_w=w, tiles_h=floor_t, at=SP + off)
        g.add('Block', 0, tiles_w=w, tiles_h=ceil_t, ceiling=True, at=SP + off)


    def spikes(off, w=4):
        g.add('Spike', 0, tiles_w=w, at=SP + off)
        g.add('Spike', 0, tiles_w=w, ceiling=True, at=SP + off)


    tp = arr + 0.5
    g.add('PortalShip', 0, at=tp)
    SP = tp + 2.2
    x = 0.0
    # 1. warm-up: wide gaps
    for f, c in [(1, 2), (2, 1), (1, 2), (2, 1)]:
        gate(x, f, c); x += 2.0
    x += 0.6
    # 2. staircase up then down
    for f, c in [(1, 3), (2, 2), (3, 1), (2, 2), (1, 3)]:
        gate(x, f, c); x += 1.8
    x += 0.8
    # 3. spike rows with gates between
    spikes(x); x += 2.2
    gate(x, 2, 2); x += 2.0
    spikes(x, 6); x += 2.4
    gate(x, 3, 2); x += 2.2
    if DEMO == 'gd':
        # 4. a long tunnel
        gate(x, 2, 2, w=14); x += 3.4
        gate(x, 1, 3, w=10); x += 3.0
        # 5. slalom
        for f, c in [(1, 4), (4, 1), (1, 4), (4, 1), (2, 3), (3, 2)]:
            gate(x, f, c); x += 1.6
        x += 0.8
        # 6. columns: a pillar from the floor, then one from the ceiling
        for i in range(5):
            g.add('Block', 0, tiles_w=2, tiles_h=3, at=SP + x)
            x += 1.2
            g.add('Block', 0, tiles_w=2, tiles_h=3, ceiling=True, at=SP + x)
            x += 1.2
        x += 0.6
    # 7. tight finale: small gaps and spike rows
    for f, c in [(2, 3), (3, 2), (1, 4), (2, 3), (4, 1)]:
        gate(x, f, c); x += 1.8
    spikes(x, 3); x += 2.0
    gate(x, 2, 3); x += 2.0
    tq = SP + x + 0.6
    g.add('PortalCube', 0, elev=1.4, at=tq)
    g.add('Spike', 0, at=tq + 2.2)
    g.add('Spike', 0, at=tq + 3.4)
    last = max(o.arrival for o in g.OBS)
    ok, when, widest = g.survivable(begin, last + 0.8)
    print('Geometry Dash section clearable without a strike:', ok)
    assert ok, 'GD demo section is not clearable (stuck at %.2f)' % when
    changes.append(change('Geometry Dash strip', t, 0, 0, 12, 4.5, geometryDash=1, gdSpeed=6,
                          gdBeatSeconds=round(g.BEAT, 5), gdBeatOffset=round(g.BEAT_OFFSET, 4)))
    for o in sorted(g.OBS, key=lambda o: o.spawn):
        attacks.append(attack('Demo: GD ' + o.name, 4, o.spawn, 1, 0.0, o.elev, o.tw, o.th,
                              gdKind=o.kind, gdVariant=o.variant, gdCeiling=1 if o.ceiling else 0))
    t_end = last + 1.2
changes.append(change('Back to the normal arena', t_end))
length = t_end + BLACKOUT + 3.0

attacks.sort(key=lambda a: a['startTime'])
changes.sort(key=lambda c: c['time'])

print('sections: %d attacks, %d arena changes, %.1f s long' % (len(attacks), len(changes), length))
assert length < m.SONG_END, 'longer than the song (%.1f > %.1f)' % (length, m.SONG_END)

if '--write' in sys.argv:
    base = load('Stage 03 - DDR Test')
    d = {k: base[k] for k in base if k not in ('attacks', 'arenaChanges')}
    d['m_Name'] = 'Stage 08 - Attack Demo'
    d['stageName'] = 'Attack Demo'
    d['stageLength'] = round(length, 1)
    d['playerColours'] = 0
    d['arenaChanges'] = changes
    d['attacks'] = attacks
    head = ('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\n')
    body = yaml.dump({'MonoBehaviour': d}, default_flow_style=None, sort_keys=False, width=10000)
    open(OUT, 'w').write(head + body)
    meta = OUT + '.meta'
    if not os.path.exists(meta):
        ref = open(os.path.join(BS, 'Stage 03 - DDR Test.asset.meta')).read().splitlines()
        open(meta, 'w').write('\n'.join('guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in ref) + '\n')
    print('wrote', OUT)
