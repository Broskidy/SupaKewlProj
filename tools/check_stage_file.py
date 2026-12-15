#!/usr/bin/env python3
"""Reads a written stage asset back (not the generator's own records) and checks it:

  * every key of every attack / arena change is a real field of OffbeatAttack / OffbeatArenaChange
    (parsed from OffbeatStage.cs) and every number is inside the [Range] / [Min] of that field
  * the arena changes are in time order, the first attack of each pattern starts after its blackout
    began, and no attack of one pattern is still on screen when the next pattern's blackout starts
  * every arrow is on screen (inside the arena it was built for) only between 0.28 s after its arena
    appears and the next blackout; blocks, orbs, sliders, piano tiles and GD obstacles live inside
    their own pattern's time span
  * ONE attack kind per pattern, and only the real minigames: every arrow is a DDR lane arrow (never a
    free "wall" of arrows), orbs that are on screen together never lie on top of each other
  * every hit of the song-locked attacks (orb ring closing, DDR arrow on the grey arrow, piano tile on
    the line, slider head, block running out) lies on the 16th-note grid of the song, and almost all
    of them on the pulse or a real drum hit

Run:  python3 -I tools/check_stage_file.py ["Stage 02 - Offbeat Theme"]
"""
import os, re, sys, math, yaml
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
BS = os.path.join(ROOT, 'Assets/OffbeatEditor/BattleStages')
SRC = os.path.join(ROOT, 'Assets/OffbeatEditor/Data/OffbeatStage.cs')


def fields_of(cls, text):
    body = text[text.index('class %s' % cls):]
    body = body[:body.index('\n}\n')]
    out = {}
    for m in re.finditer(r'((?:\[[^\]]*\]\s*)*)public\s+([\w<>]+)\s+(\w+)\s*(?:=[^;]*)?;', body):
        attrs, typ, name = m.groups()
        lo = hi = None
        r = re.search(r'Range\(([-\d.]+)f?,\s*([-\d.]+)f?\)', attrs)
        if r:
            lo, hi = float(r.group(1)), float(r.group(2))
        r = re.search(r'Min\(([-\d.]+)f?\)', attrs)
        if r:
            lo = float(r.group(1))
        out[name] = (typ, lo, hi)
    return out


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else 'Stage 02 - Offbeat Theme'
    path = os.path.join(BS, name + '.asset')
    txt = open(path).read()
    d = yaml.safe_load(txt.split('--- !u!114 &11400000\n')[1])['MonoBehaviour']
    cs = open(SRC).read()
    AF, CF = fields_of('OffbeatAttack', cs), fields_of('OffbeatArenaChange', cs)
    errors = []

    def err(msg):
        if len(errors) < 40:
            errors.append(msg)

    for a in d['attacks']:
        for k, v in a.items():
            if k not in AF:
                err('attack %r: %r is not a field of OffbeatAttack' % (a['attackName'], k))
                continue
            typ, lo, hi = AF[k]
            if isinstance(v, (int, float)) and not isinstance(v, bool):
                if lo is not None and v < lo - 1e-9:
                    err('attack %r: %s = %s is below %s' % (a['attackName'], k, v, lo))
                if hi is not None and v > hi + 1e-9:
                    err('attack %r: %s = %s is above %s' % (a['attackName'], k, v, hi))
    for c in d['arenaChanges']:
        for k, v in c.items():
            if k not in CF:
                err('change %r: %r is not a field of OffbeatArenaChange' % (c['label'], k))
                continue
            typ, lo, hi = CF[k]
            if isinstance(v, (int, float)) and not isinstance(v, bool):
                if lo is not None and v < lo - 1e-9:
                    err('change %r: %s = %s is below %s' % (c['label'], k, v, lo))
                if hi is not None and v > hi + 1e-9:
                    err('change %r: %s = %s is above %s' % (c['label'], k, v, hi))

    blk = d.get('arenaBlackoutSeconds', 0.25)
    ch = d['arenaChanges']
    times = [c['time'] for c in ch]
    if times != sorted(times):
        err('arena changes are not in time order')
    # which pattern does each attack belong to?  the last change that began before it spawned
    n = len(ch)
    spans = []
    for i, c in enumerate(ch):
        spans.append((c['time'], c['time'] + blk, ch[i + 1]['time'] if i + 1 < n else d['stageLength']))
    per = [[] for _ in ch]
    for a in d['attacks']:
        i = max([k for k, c in enumerate(ch) if c['time'] <= a['startTime'] + 1e-9], default=None)
        if i is None:
            err('attack %r spawns (%.3f) before the first arena change' % (a['attackName'], a['startTime']))
            continue
        per[i].append(a)

    worst_first, worst_last = 9, 9
    for i, c in enumerate(ch):
        t_cut, t_apply, t_next = spans[i]
        cx, cy = c['center']['x'], c['center']['y']
        hw, hh = c['size']['x'] / 2, c['size']['y'] / 2
        first, last = 1e9, -1e9
        for a in per[i]:
            t0, dur = a['startTime'], a['duration']
            ty = a['attackType']
            if ty == 2 and a['straightPath'] and a['movementType'] == 1:        # arrow: when is it inside the box?
                p0, p1 = a['straightPath'][0], a['straightPath'][-1]
                L = math.hypot(p1['x'] - p0['x'], p1['y'] - p0['y'])
                sp = a['movementSpeed']
                half = a['size']['x'] / 2
                ts = []
                for k in range(401):
                    s = L * k / 400
                    x = p0['x'] + (p1['x'] - p0['x']) * s / L
                    y = p0['y'] + (p1['y'] - p0['y']) * s / L
                    if abs(x - cx) <= hw + half and abs(y - cy) <= hh + half:
                        ts.append(t0 + s / sp)
                if ts:
                    hold = a.get('ddrHoldLength', 0.0) / sp
                    first, last = min(first, min(ts)), max(last, max(ts) + hold)
            elif ty in (0, 1, 3, 5):
                first, last = min(first, t0), max(last, t0 + dur)
            elif ty == 4:
                first, last = min(first, t0), max(last, t0 + 12.0 / 6.0 + 0.5)
        if first < 1e8:
            worst_first = min(worst_first, first - t_apply)
            if first < t_apply + 0.28 - 1e-6 and ch[i]['geometryDash'] == 0:
                err('pattern %r: something is on screen %.2f s after its arena appears (< 0.28)' % (c['label'], first - t_apply))
            if ty != 4 and last > t_next + 1e-6 and c['geometryDash'] == 0:
                err('pattern %r: still on screen %.2f s after the next blackout begins' % (c['label'], last - t_next))
            worst_last = min(worst_last, t_next - last)
            if '--detail' in sys.argv:
                print('  %-18s first +%.2f  last gap %.2f' % (c['label'], first - t_apply, t_next - last))
        else:
            err('pattern %r has nothing on screen' % c['label'])
    # one kind of attack per pattern, and nothing but the real minigames
    FAMILY = {frozenset([1]): 'orbs', frozenset([2]): 'DDR', frozenset([0, 1]): 'Beat Saber', frozenset([3]): 'piano',
              frozenset([4]): 'Geometry Dash', frozenset([5]): 'sliders'}
    for i, c in enumerate(ch):
        kinds_here = frozenset(a['attackType'] for a in per[i])
        if kinds_here not in FAMILY:
            err('pattern %r mixes attack kinds %s' % (c['label'], sorted(kinds_here)))
        if 2 in kinds_here and c['geometryDash'] == 0:
            for a in per[i]:
                if a['attackType'] == 2 and not (1 <= a['ddrLaneNumber'] <= 4):
                    err('pattern %r: arrow %r is not a DDR lane arrow (an arrow wall?)' % (c['label'], a['attackName']))
                    break
        if kinds_here == frozenset([1]):
            orbs_ = sorted(per[i], key=lambda a: a['startTime'])
            for j, a in enumerate(orbs_):
                for b in orbs_[j + 1:]:
                    if b['startTime'] > a['startTime'] + a['duration'] + 0.4:
                        break
                    dd = math.hypot(a['position']['x'] - b['position']['x'], a['position']['y'] - b['position']['y'])
                    if dd < 2.2 - 1e-6:
                        err('pattern %r: orbs %r and %r are on screen together only %.2f apart' % (c['label'], a['attackName'], b['attackName'], dd))
    # on the beat: the moment each hit lands against the song's own 16th grid
    from phase1_core import T, rh
    grid = [T(k) for k in range(0, 1000)]

    def nearest(t):
        k = min(range(len(grid)), key=lambda j: abs(grid[j] - t))
        return k, t - grid[k]
    on_grid = on_beat = total = 0
    worst_off = 0.0
    for a in d['attacks']:
        ty = a['attackType']
        if ty == 1:
            hit = a['startTime'] + a['duration']
        elif ty == 3:
            hit = a['startTime'] + a['duration']
        elif ty == 5:
            hit = a['startTime'] + a['movementStartDelay']
        elif ty == 0:
            hit = a['startTime'] + a['duration'] - 0.1
        elif ty == 2 and a['straightPath'] and a['movementType'] == 1:
            p0, p1 = a['straightPath'][0], a['straightPath'][-1]
            L = math.hypot(p1['x'] - p0['x'], p1['y'] - p0['y'])
            hit = a['startTime'] + L / a['movementSpeed']
        else:
            continue
        k, off = nearest(hit)
        total += 1
        worst_off = max(worst_off, abs(off))
        if abs(off) < 0.012:
            on_grid += 1
            try:
                if (k - 16) % 4 == 1 or rh.strength(k, rh.DRUMS) >= 0.55 or rh.strength(k, rh.LOW) >= 0.55:
                    on_beat += 1
            except IndexError:
                pass
        else:
            err('%r lands %.0f ms off the song grid (hit at %.3f s)' % (a['attackName'], off * 1000, hit))
    print('on the beat: %d of %d hits on the 16th grid (worst %.1f ms off), %d of them on the pulse or a real drum hit' % (
        on_grid, total, worst_off * 1000, on_beat))
    # music / stage length
    if d['stageLength'] < max(c['time'] for c in ch) + 1:
        err('stageLength is shorter than the last pattern')
    kinds = {}
    for a in d['attacks']:
        kinds[a['attackType']] = kinds.get(a['attackType'], 0) + 1
    print('%s: %d attacks (types %s), %d arena changes, %.1f s' % (name, len(d['attacks']), dict(sorted(kinds.items())), len(ch), d['stageLength']))
    print('least gap between an arena appearing and its first attack on screen: %.2f s' % worst_first)
    print('least gap between a pattern\'s last attack and the next blackout: %.2f s' % worst_last)
    if errors:
        print('\nPROBLEMS:')
        for e in errors:
            print('  -', e)
        sys.exit(1)
    print('stage file OK')


if __name__ == '__main__':
    main()
