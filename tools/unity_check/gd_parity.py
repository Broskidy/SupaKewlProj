"""Do the stage generator's jump physics and the real game code agree?

make_gd_test_stage.py proves a stage can be played without a strike, but it
does that with its own copy of the cube's physics.  This script asks both the
copy (Python) and the real OffbeatGdMode.cs (run frame by frame by gd_sim.sh)
which "jump now" frames get through each kind of obstacle, and fails if they
disagree by more than one frame (1/120 s, which is only floating point: C# adds
floats, Python doubles, and a few edges land exactly on each other).

    python3 -I tools/unity_check/gd_parity.py
"""
import os, subprocess, sys

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, '..'))
import make_gd_test_stage as g

g.DECIDE = 1
H = g.H

CASES = [  # label, python kind, tiles w, tiles h, variant, C# kind
    ('Spike', 'Spike', 1, 1, 0, 'Spike'),
    ('TinySpike', 'TinySpike', 1, 1, 0, 'TinySpike'),
    ('3 Spikes', 'Spike', 3, 1, 0, 'Spike'),
    ('LittleSpikes x3', 'LittleSpikes', 3, 1, 0, 'LittleSpikes'),
    ('MediumSpikes x2', 'MediumSpikes', 2, 1, 2, 'MediumSpikes'),
    ('Gap 3', 'Gap', 3, 1, 0, 'Gap'),
    ('Block 1x1', 'Block', 1, 1, 0, 'Block'),
    ('Block 1x2', 'Block', 1, 2, 0, 'Block'),
]


def python_frames(kind, tw, th, variant):
    g.OBS.clear()
    o = g.add(kind, 0, tiles_w=tw, tiles_h=th, variant=variant, at=0.0)
    arrival = (o.x0 - g.PX) / g.SPEED
    o.arrival, o.spawn = arrival, 0.0
    frames = int((arrival + 1.0) / H)
    safe = []
    for press in range(int((arrival - 0.9) / H), int((arrival + 0.1) / H) + 1):
        st, t, ok = (g.FLOOR_TOP, 0.0, True, frozenset(), 0.0, False), 0.0, True
        for f in range(frames):
            res = g.run_substeps(st, t, f == press, f == press, g.OBS)
            if res is None:
                ok = False
                break
            st, t = res
        if ok:
            safe.append(press)
    return safe


def csharp_frames(kind, tw, th, variant):
    out = subprocess.run([os.path.join(here, 'gd_sim.sh'), 'bitmap', kind, str(tw), str(th), str(variant)],
                         capture_output=True, text=True, cwd=here).stdout
    line = [l for l in out.splitlines() if l.startswith('safe frames:')]
    return [int(x) for x in line[0].split(':', 1)[1].split()] if line else []


bad = 0
for label, pk, tw, th, var, ck in CASES:
    a, b = python_frames(pk, tw, th, var), csharp_frames(ck, tw, th, var)
    same = bool(a) and bool(b) and abs(a[0] - b[0]) <= 1 and abs(a[-1] - b[-1]) <= 1 and abs(len(a) - len(b)) <= 1
    bad += 0 if same else 1
    print('%-18s python %3d..%-3d (%2d frames)  game %3d..%-3d (%2d frames)  %s' % (
        label, a[0] if a else -1, a[-1] if a else -1, len(a), b[0] if b else -1, b[-1] if b else -1, len(b),
        'same' if same else 'DIFFERENT'))
print('PARITY FAILURES: %d' % bad)
sys.exit(1 if bad else 0)
