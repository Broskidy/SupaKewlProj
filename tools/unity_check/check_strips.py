#!/usr/bin/env python3
"""Compares the hold strips the game builds (dumped by `SIMARGS="dumpstrips DIR" sim.sh`)
with the hand-drawn held_*.png pictures: nothing may be drawn that isn't in the drawing,
and the top arrow and the tail arrow must be intact."""
import glob, os, sys
import numpy as np
from PIL import Image

root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
d = sys.argv[1]
bad = 0
total = 0
for f in sorted(glob.glob(os.path.join(d, '*.strip'))):
    name = os.path.basename(f).split('_')[0].lower()
    tx = open(f).read().split('\n')
    w, h = map(int, tx[0].split())
    strip = np.frombuffer(bytes.fromhex(tx[1]), dtype=np.uint8).reshape(h, w, 4)[::-1]   # top row first
    art = np.array(Image.open(os.path.join(root, 'Assets/Resources/Attacks/held_%s.png' % name)).convert('RGBA'))
    h0 = art.shape[0]
    key = lambda a, r: a[r].tobytes()
    adj = set((key(art, r), key(art, r + 1)) for r in range(h0 - 1))
    total += 1
    problems = []
    if not (strip[:25] == art[:25]).all():
        problems.append('top arrow changed')
    tail = h0 - 40
    if not (strip[h - tail:] == art[h0 - tail:]).all():
        problems.append('tail arrow changed')
    for r in range(h - 1):
        if (key(strip, r), key(strip, r + 1)) not in adj:
            problems.append('new row pair at %d' % r)
            break
    if problems:
        bad += 1
        print('BAD', os.path.basename(f), problems)
print('%d strips checked, %d bad' % (total, bad))
sys.exit(1 if bad else 0)
