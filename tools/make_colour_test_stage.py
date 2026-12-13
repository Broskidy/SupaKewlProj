"""Writes 'Stage 04 - Colour Test': a short stage for the red/blue colour system.

Run:  python3 -I tools/make_colour_test_stage.py
Needs nothing but Python. Every orb is reachable from the middle of the arena
and every block has plenty of time to be reached while its colour is active
(checked below at the player's real speed of 5 units per second).
"""
import math, os, uuid

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 04 - Colour Test.asset')
REF = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 03 - DDR Test.asset')

GREEN, RED, BLUE, YELLOW = 1, 2, 3, 4          # OffbeatAttackColor
TOP, BOTTOM, LEFT, RIGHT = 0, 1, 2, 3          # OffbeatBlockSide
SPEED = 5.0                                    # player speed
COLOUR_SECONDS = 8.0

ATT = []


def orb(name, t, x, y, colour, dur=2.2, secs=COLOUR_SECONDS):
    ATT.append(dict(kind='orb', name=name, t=t, x=x, y=y, color=colour, dur=dur, secs=secs))


def block(name, t, x, y, colour, dur=6.0, any_dir=True, side=TOP, size=1.5):
    ATT.append(dict(kind='block', name=name, t=t, x=x, y=y, color=colour, dur=dur,
                    any=any_dir, side=side, size=size))


# ---- red: one orb, then three blocks to cut before it fades (any direction, then notched)
orb('Red orb 1', 1.0, -3.5, 0.0, RED)
block('Red block 1', 3.2, -1.0, 2.0, RED, any_dir=False, side=TOP)    # must go in through the top
block('Red block 2', 3.2, 1.5, 0.5, RED)
block('Red block 3', 3.2, 4.0, -1.5, RED)

# ---- no colour for a while: green and yellow circles do nothing special
orb('Yellow orb', 12.0, 3.0, 2.0, YELLOW, secs=0)
orb('Green orb', 14.0, -3.0, -2.0, GREEN, secs=0)

# ---- blue: same idea
orb('Blue orb 1', 16.0, 0.0, -2.0, BLUE)
block('Blue block 1', 18.2, -4.0, 1.0, BLUE)
block('Blue block 2', 18.2, 4.0, 1.5, BLUE)
block('Blue block 3', 18.2, 0.0, 2.2, BLUE, any_dir=False, side=LEFT)  # must go in from the left

# ---- swap: land red while still blue, then cut a red block
orb('Red orb 2', 24.0, -3.0, -2.0, RED)
block('Red block 4', 26.2, 3.0, 0.0, RED, dur=5.0)

LENGTH = 34.0


def check():
    """Can a player starting in the middle (or at the last orb) do every step in time?"""
    pos = (0.0, 0.0)
    t_pos = 0.0
    paint = None            # (colour, until)
    ok = True
    for a in sorted(ATT, key=lambda a: a['t']):
        if a['kind'] == 'orb':
            land = a['t'] + a['dur']
            need = math.dist(pos, (a['x'], a['y'])) - 1.0 + 0.0     # inside the circle (radius 1)
            have = land - max(a['t'], t_pos)
            if need / SPEED > have:
                print('  orb unreachable:', a['name'])
                ok = False
            if a['color'] in (RED, BLUE):
                paint = (a['color'], land + (a['secs'] or 6.0))
            pos, t_pos = (a['x'], a['y']), land
    # blocks: the player must be able to reach each one, in order, inside its colour window
    by_colour = {}
    for a in ATT:
        if a['kind'] == 'block':
            by_colour.setdefault(a['t'], []).append(a)
    for t0, group in sorted(by_colour.items()):
        orb_colour = group[0]['color']
        src = [o for o in ATT if o['kind'] == 'orb' and o['color'] == orb_colour and o['t'] + o['dur'] <= t0 + 1e-6]
        o = max(src, key=lambda o: o['t'])
        start = (o['x'], o['y'])
        until = o['t'] + o['dur'] + o['secs']
        clock = t0
        here = start
        for b in group:
            run = math.dist(here, (b['x'], b['y'])) + b['size'] * 1.3      # get there and cut across it
            clock += run / SPEED
            if clock > until or clock > b['t'] + b['dur'] - 0.1:
                print('  block too late:', b['name'], round(clock, 2), 'colour until', round(until, 2))
                ok = False
            here = (b['x'], b['y'])
        print('  %s blocks done at %.1fs, colour lasts until %.1fs' % (
            'red' if orb_colour == RED else 'blue', clock, until))
    return ok


def entry(a):
    s = ['  - attackName: %s' % a['name']]
    s.append('    attackType: %d' % (0 if a['kind'] == 'block' else 1))
    s.append('    startTime: %g' % a['t'])
    s.append('    duration: %g' % a['dur'])
    s.append('    movementStartDelay: 0')
    s.append('    position: {x: %g, y: %g}' % (a['x'], a['y']))
    size = a['size'] if a['kind'] == 'block' else 2.0
    s.append('    size: {x: %g, y: %g}' % (size, size))
    s += ['    visibleOutsideArena: 0', '    movementType: 0', '    movementSpeed: 3', '    path: []',
          '    straightPath: []', '    bounceOffWalls: 0', '    maxBounces: 5', '    rotationType: 0',
          '    rotationSpeed: 180', '    rotateDuringDelay: 1', '    rotateDuringMovement: 1']
    s.append('    safeSide: %d' % (a['side'] if a['kind'] == 'block' else 0))
    s.append('    anyDirection: %d' % (1 if a['kind'] == 'block' and a['any'] else 0))
    s.append('    circleRadius: 1')
    s.append('    colourSeconds: %g' % (a['secs'] if a['kind'] == 'orb' else 0))
    s.append('    color: %d' % a['color'])
    s += ['    arrowFacing: 0', '    ddrLaneNumber: 0']
    return '\n'.join(s)


def write():
    ref = open(REF).read()
    script = [l for l in ref.splitlines() if 'm_Script' in l][0].split('guid: ')[1].split(',')[0]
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
  m_Name: Stage 04 - Colour Test
  m_EditorClassIdentifier: Assembly-CSharp::OffbeatStage
  stageName: Colour Test
  stageLength: %g
  playerColours: 1
  musicResource: 
  musicOffset: 0
  arenaBlackoutSeconds: 1
  ddrLanePitch: 1.2
  ddrArrowSize: 1.0417
  ddrTopInset: 0.75
  arenaChanges: []
  attacks:
''' % (script, LENGTH)
    open(OUT, 'w').write(head + '\n'.join(entry(a) for a in sorted(ATT, key=lambda a: a['t'])) + '\n')
    meta = OUT + '.meta'
    if not os.path.exists(meta):
        m = open(REF + '.meta').read().splitlines()
        m = ['guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in m]
        open(meta, 'w').write('\n'.join(m) + '\n')
    print('wrote', OUT, len(ATT), 'attacks')


if __name__ == '__main__':
    print('colour test stage:', len(ATT), 'attacks, %.0f s' % LENGTH)
    good = check()
    print('reachable at player speed: %s' % ('yes' if good else 'NO'))
    if good:
        write()
