"""Writes 'Stage 05 - Piano Tiles Test': the song, a Piano Tiles board and black
tiles on the beat (mostly 8th notes, some quarters, a few rests).

Run:  python3 -I tools/make_piano_test_stage.py
Fairness: for every pair of tiles in a row the player must be able to get from
the first column to the second in the time between them, at 4 units/second (the
real speed is 5), with a short reaction margin, and starting from a sensible
spot (a bit towards the next column from the middle of the first one).
"""
import os, random, sys, uuid
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_offbeat_stage as m            # for the beat map (m.T) only

ROOT = m.ROOT
OUT = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 05 - Piano Tiles Test.asset')
REF = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 03 - DDR Test.asset')

# The real game: 4 columns, 4 rows on screen, so every tile is a quarter of the
# board wide and a quarter of its height tall. On a 9:16 phone that makes a tile
# 1 : 1.78 (wide : tall). Our board is 9 tall, so it is 5.04 wide (4 x 1.26).
COLS, ROWS = 4, 4
COL_W, ROW_H = 1.26, 2.25                    # tile 1 : 1.79, board 5.04 wide, 9 tall
BOARD = dict(cx=0.0, cy=1.0, w=COLS * COL_W, h=ROWS * ROW_H)
FALL = 1.7                                   # seconds from appearing to reaching the bottom
BLACKOUT = 0.25
SPEED = 4.0                                  # conservative player speed
REACT = 0.15
FIRST_STEP, LAST_STEP = 48, 48 + 192         # three phrases of tiles

random.seed(7)


def need(a, b):
    """Distance the player must cover between standing on column a and being inside column b."""
    if a == b:
        return 0.0
    return max(0.0, (abs(a - b) - 0.8) * COL_W + 0.1)


# Two tiles in the same column must not overlap (the original never has them
# touching), so they need at least one tile-height of falling between them.
MIN_SAME = ROW_H / (BOARD['h'] / FALL) + 0.02


def reachable(a, b, dt):
    if a == b:
        return dt >= MIN_SAME    # staying put is fine, once the last tile has cleared
    return need(a, b) / SPEED + REACT <= dt


RHYTHMS = [([0], 32), ([0, 2], 48), ([2], 6), ([], 14)]


def pick_rhythm():
    r = random.uniform(0, sum(w for _, w in RHYTHMS))
    for pat, w in RHYTHMS:
        r -= w
        if r <= 0:
            return pat
    return [0]


def build():
    steps = []
    for beat_start in range(FIRST_STEP, LAST_STEP, 4):
        steps += [beat_start + k for k in pick_rhythm()]
    tiles = []
    prev = None
    run = 0
    for s in steps:
        t = m.T(s)
        if prev is None:
            col = random.randrange(COLS)
        else:
            dt = t - prev[1]
            cands = [c for c in range(COLS) if reachable(prev[0], c, dt)]
            # don't sit in one column for ever
            if run >= 2 and len(cands) > 1 and prev[0] in cands:
                cands.remove(prev[0])
            if not cands:
                continue          # no way to play it fairly: leave this tile out
            col = random.choice(cands)
        run = run + 1 if prev and col == prev[0] else 0
        tiles.append((s, t, col))
        prev = (col, t)
    return tiles


BOARD_H = ROWS * ROW_H
HOLD_PER_ROW = ROW_H / (BOARD_H / FALL)      # seconds a long tile stays on the bottom row, per extra row


def add_holds(tiles):
    """Makes some tiles long (hold). While a long tile slides past you must stay in its
    column, so the tiles after it must be reachable from the END of the hold; any that are
    not are left out.  Returns (step, time, column, extra rows)."""
    out = []
    n = 0
    for (s, t, c) in tiles:
        if out:
            ps, pt, pc, pe = out[-1]
            end = pt + pe * HOLD_PER_ROW
            gap = t - end
            if pc == c:
                if gap < MIN_SAME:
                    continue
            elif gap < need(pc, c) / SPEED + REACT:
                continue
        n += 1
        extra = 0
        if n % 6 == 4:
            extra = 1 + (n // 6) % 2      # 1 or 2 extra rows
        out.append((s, t, c, extra))
    return out


def check(tiles):
    worst = 9.0
    for (s0, t0, c0, e0), (s1, t1, c1, e1) in zip(tiles, tiles[1:]):
        t0 = t0 + e0 * HOLD_PER_ROW
        if c0 == c1:
            if t1 - t0 < MIN_SAME:
                return False, t1 - t0 - MIN_SAME
            continue
        slack = (t1 - t0) - (need(c0, c1) / SPEED + REACT)
        worst = min(worst, slack)
        if slack < 0:
            return False, worst
    return True, worst


def entry(a):
    return '\n'.join([
        '  - attackName: %s' % a['name'], '    attackType: 3',
        '    startTime: %.4f' % a['start'], '    duration: %g' % FALL,
        '    movementStartDelay: 0', '    position: {x: 0, y: 0}', '    size: {x: 1, y: 1}',
        '    visibleOutsideArena: 0', '    movementType: 0', '    movementSpeed: 3', '    path: []',
        '    straightPath: []', '    bounceOffWalls: 0', '    maxBounces: 5', '    rotationType: 0',
        '    rotationSpeed: 180', '    rotateDuringDelay: 1', '    rotateDuringMovement: 1',
        '    safeSide: 0', '    anyDirection: 0', '    circleRadius: 1', '    colourSeconds: 0',
        '    color: 0', '    arrowFacing: 0', '    ddrLaneNumber: 0',
        '    pianoColumn: %d' % a['col'],
        '    pianoExtraRows: %d' % a.get('extra', 0)])


def write(tiles):
    ref = open(REF).read()
    script = [l for l in ref.splitlines() if 'm_Script' in l][0].split('guid: ')[1].split(',')[0]
    begin = m.T(16)                                  # board change starts here (blackout), applies 1 s later
    apply_t = begin + BLACKOUT
    last_arrival = tiles[-1][1]
    end_begin = last_arrival + 1.0
    length = end_begin + BLACKOUT + 2.0
    first_start = tiles[0][1] - FALL
    assert first_start >= apply_t + 0.5, (first_start, apply_t)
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
  m_Name: Stage 05 - Piano Tiles Test
  m_EditorClassIdentifier: Assembly-CSharp::OffbeatStage
  stageName: Piano Tiles Test
  stageLength: %.1f
  playerColours: 0
  musicResource: Music/OffbeatTheme
  musicOffset: 0
  arenaBlackoutSeconds: %g
  ddrLanePitch: 1.2
  ddrArrowSize: 1.0417
  ddrTopInset: 0.75
  arenaChanges:
  - label: Piano board
    time: %.4f
    blackout: 1
    center: {x: %g, y: %g}
    size: {x: %g, y: %g}
    pianoBoard: 1
    pianoColumns: %d
    pianoRows: %d
  - label: Back to the normal arena
    time: %.4f
    blackout: 1
    center: {x: 0, y: 0}
    size: {x: 12, y: 7}
    pianoBoard: 0
    pianoColumns: 4
    pianoRows: 5
  attacks:
''' % (script, length, BLACKOUT, begin, BOARD['cx'], BOARD['cy'], BOARD['w'], BOARD['h'], COLS, ROWS, end_begin)
    body = '\n'.join(entry(dict(name='Tile %d' % i, start=t - FALL, col=c + 1, extra=e)) for i, (s, t, c, e) in enumerate(tiles)) + '\n'
    open(OUT, 'w').write(head + body)
    meta = OUT + '.meta'
    if not os.path.exists(meta):
        mm = open(REF + '.meta').read().splitlines()
        mm = ['guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in mm]
        open(meta, 'w').write('\n'.join(mm) + '\n')
    print('wrote', OUT, '| board applies at %.1fs, first tile arrives %.1fs, last %.1fs, stage %.1fs'
          % (apply_t, tiles[0][1], last_arrival, length))


if __name__ == '__main__':
    tiles = add_holds(build())
    ok, slack = check(tiles)
    from collections import Counter
    gaps = Counter(round(b[1] - a[1], 2) for a, b in zip(tiles, tiles[1:]))
    print('long tiles:', sum(1 for x in tiles if x[3]))
    print('tiles:', len(tiles), '| columns used:', sorted(Counter(c for _, _, c, _ in tiles).items()))
    print('gap sizes (s):', sorted(gaps.items())[:8])
    print('every tile reachable at 4 u/s:', ok, '| tightest slack %.2fs' % slack)
    if ok:
        write(tiles)
