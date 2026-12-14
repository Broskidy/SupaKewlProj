"""Writes 'Stage 09 - Pause And Glide Test': a short stage that tries the new pieces.

  0-10 s   arrows and orbs on the beat in the normal arena
  10 s     PAUSE: the music and attacks freeze, a dialogue box shows placeholder
           lines (Space / Enter / Z to go on), then the song carries on
  after    the arena slides around smoothly (no blackout) while attacks keep coming

Run:  python3 -I tools/make_break_test_stage.py [--write]
"""
import os, sys, tempfile, yaml
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_offbeat_stage as m

T = m.T
m.ATT.clear(); m.ARENA.clear()
BREAK_AT = T(16 + 64 * 1)          # a phrase boundary (11.47 s)

# before the pause: one row wave every 2 beats, orbs between
m.waves(16, T, 'pre row', 'h', 8, 8, 6.0, flip=4)
m.ring(16 + 4, T, 8, 8, 'pre orb', lead=1.7)
# after the pause: single arrows and orbs while the arena moves. (No full-width
# walls here: a wall's gap lane could be outside the shrunken arena.)
start = 16 + 64 * 1
m.stream(start, T, 4, 16, 'post arrow', 6.5)
m.ATT.sort(key=lambda a: a['start'])
end = T(16 + 64 * 2)

# (time, centre x, centre y, width, height, glide seconds)
GLIDES = [(T(start + 8), 2.0, 0.0, 8.0, 5.0, 1.5),
          (T(start + 24), -2.0, 0.5, 8.0, 5.0, 1.5),
          (T(start + 40), 0.0, 0.0, 12.0, 7.0, 1.5)]


def arena_at(t):
    """(centre x, centre y, w, h) of the gliding arena at time t (smoothstep, like the game)."""
    cur = (0.0, 0.0, 12.0, 7.0)
    for (gt, cx, cy, w, hh, gs) in GLIDES:
        if t <= gt:
            break
        f = min(1.0, (t - gt) / gs)
        f = f * f * (3 - 2 * f)
        cur = tuple(c + (n - c) * f for c, n in zip(cur, (cx, cy, w, hh)))
    return cur


# orbs inside whatever the arena is at that moment
for k in range(8):
    tb = T(start + 4 + 8 * k)
    cx, cy, w, hh = arena_at(tb)
    ang = k * 1.3
    m.orb('post orb %d' % k, tb, cx + 0.3 * w * np.cos(ang), cy + 0.3 * hh * np.sin(ang), 1.7, color=1)
m.ATT.sort(key=lambda a: a['start'])

tmp = os.path.join(tempfile.mkdtemp(), 'x.asset')
m.write(tmp, 'Pause And Glide Test', 'Stage 09 - Pause And Glide Test', end + 3.0)
txt = open(tmp).read()
head, body = txt.split('--- !u!114 &11400000\n')
d = yaml.safe_load(body)['MonoBehaviour']
d['breaks'] = [dict(time=round(BREAK_AT, 4),
                    lines=['* Placeholder line one.', '* And a second page. Press Space.'])]
d['arenaChanges'] = [dict(label='Glide %d' % i, time=round(t, 4), blackout=0,
                          center={'x': cx, 'y': cy}, size={'x': w, 'y': hh},
                          pianoBoard=0, pianoColumns=4, pianoRows=5, geometryDash=0,
                          gdSpeed=6, glideSeconds=gs)
                     for i, (t, cx, cy, w, hh, gs) in enumerate(GLIDES)]
print('attacks %d, break at %.2f s, %d glides, %.1f s long' % (
    len(d['attacks']), BREAK_AT, len(GLIDES), d['stageLength']))

if '--write' in sys.argv:
    out = os.path.join(m.ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 09 - Pause And Glide Test.asset')
    open(out, 'w').write('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\n' +
                         yaml.dump({'MonoBehaviour': d}, default_flow_style=None, sort_keys=False, width=10000))
    meta = out + '.meta'
    if not os.path.exists(meta):
        import uuid
        ref = open(os.path.join(m.ROOT, 'Assets/OffbeatEditor/BattleStages/Stage 03 - DDR Test.asset.meta')).read().splitlines()
        open(meta, 'w').write('\n'.join('guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in ref) + '\n')
    print('wrote', out)
