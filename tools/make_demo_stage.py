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

# Set GD_ONLY = False to put the blocks, orbs, sliders, DDR and piano sections back in.
GD_ONLY = True

if not GD_ONLY:
    # ------------------------------------------------------------ 1. blocks + orbs
    # (safeSide: 0 top, 1 bottom, 2 left, 3 right; colour: 2 red, 3 blue)
    t0 = t
    BLOCKS = [('Block, cut from the top', 0, -3.0, 1.0, 2, 0),
              ('Block, cut from the left', 2, 3.0, -1.0, 3, 0),
              ('Block, cut from the bottom', 1, 0.0, 1.5, 2, 0),
              ('Block, cut from the right', 3, -3.0, -1.5, 3, 0),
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
    keep = [a for a in sl['attacks'] if a['startTime'] < 17.0]
    delta = t - 2.0
    for a in keep:
        attacks.append(shifted(a, delta, 'Demo: '))
    t = max(a['startTime'] for a in attacks) + 7.0

    # ---------------------------------------------------------------------- 3. DDR
    ddr = load('Stage 03 - DDR Test')
    changes.append(change('DDR arena', t, 0, 1, 6, 9))
    ddr_keep = [a for a in ddr['attacks'] if a['startTime'] < 14.0]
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
    p_keep = [a for a in pi['attacks'] if a['startTime'] < 14.0]
    for a in p_keep:
        attacks.append(shifted(a, pdelta, 'Demo: '))
    t_end = max(a['startTime'] for a in p_keep) + pdelta + 1.7 + 1.5
    t = t_end        # straight into the next arena: one shift, not two


# ------------------------------------------------------------- 5. Geometry Dash
g.OBS.clear()
begin = t + BLACKOUT                    # the cube starts here
arr = begin + 2.0
T = g.TILE / g.SPEED


def at(kind, off, **kw):
    return g.add(kind, 0, at=arr + off, **kw)


at('Spike', 0.0); at('Spike', 1.2)
at('TinySpike', 2.5, tiles_w=3)
at('LittleSpikes', 4.0, tiles_w=3, variant=0)
at('MediumSpikes', 5.5, tiles_w=2, variant=1)
at('Block', 7.0); at('Spike', 7.9)
at('HalfBlock', 9.4, tiles_w=2)
at('Gap', 11.2, tiles_w=2)
at('JumpPad', 13.0); at('LittleSpikes', 13.9, tiles_w=3, variant=1)
at('Pylon', 15.2); at('Pylon', 15.55)
at('JumpOrb', 16.6, elev=1.6); at('Spike', 16.6)
# climbing pillars with spike carpet between them
cum = 18.6
for kind, w, hh, v in [('LittleSpikes', 3, 1, 0), ('Block', 2, 1, 0), ('MediumSpikes', 2, 1, 1),
                       ('Block', 2, 2, 0), ('LittleSpikes', 2, 1, 2), ('Block', 2, 3, 0),
                       ('LittleSpikes', 2, 1, 1), ('Block', 2, 2, 0), ('MediumSpikes', 2, 1, 0),
                       ('Block', 2, 1, 0)]:
    g.add(kind, 0, tiles_w=w, tiles_h=hh, variant=v, at=arr + cum + (w / 2) * T)
    cum += w * T
# ---- spaceship: portal in, a few gates and spike rows, portal out, a couple of cube spikes
tp = arr + cum + 1.4
g.add('PortalShip', 0, at=tp)
SP = tp + 2.0                                # first gate


def gate(off, floor_t, ceil_t, w=2):
    g.add('Block', 0, tiles_w=w, tiles_h=floor_t, at=SP + off)
    g.add('Block', 0, tiles_w=w, tiles_h=ceil_t, ceiling=True, at=SP + off)


gate(0.0, 1, 3)
gate(1.8, 3, 1)
gate(3.6, 2, 2)
g.add('Spike', 0, tiles_w=4, at=SP + 5.4)
g.add('Spike', 0, tiles_w=4, ceiling=True, at=SP + 5.4)
gate(7.2, 2, 3)
gate(9.0, 1, 1)
gate(10.8, 4, 1)
tq = SP + 12.6
g.add('PortalCube', 0, elev=1.4, at=tq)
g.add('Spike', 0, at=tq + 2.2)
g.add('Spike', 0, at=tq + 3.4)
last = max(o.arrival for o in g.OBS)
ok, when, widest = g.survivable(begin, last + 0.8)
print('Geometry Dash section clearable without a strike:', ok)
assert ok, 'GD demo section is not clearable (stuck at %.2f)' % when
changes.append(change('Geometry Dash strip', t, 0, 0, 12, 4.5, geometryDash=1, gdSpeed=6))
for o in sorted(g.OBS, key=lambda o: o.spawn):
    attacks.append(attack('Demo: GD ' + o.name, 4, o.spawn, 1, 0.0, o.elev, o.tw, o.th,
                          gdKind=o.kind, gdVariant=o.variant, gdCeiling=1 if o.ceiling else 0))
t_end = last + 1.2
changes.append(change('Back to the normal arena', t_end))
length = t_end + BLACKOUT + 3.0

attacks.sort(key=lambda a: a['startTime'])
changes.sort(key=lambda c: c['time'])

print('sections: %d attacks, %d arena changes, %.1f s long' % (len(attacks), len(changes), length))
assert length < m.SONG_END, 'longer than the song'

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
