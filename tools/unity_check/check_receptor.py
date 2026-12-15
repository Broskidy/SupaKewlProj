#!/usr/bin/env python3
"""Checks that the grey arrow of the DDR row lies exactly under each lane arrow.

The grey arrow and the lane arrows are the same shape but their pictures are centred
differently, so the game moves the grey one by GreyNudge (OffbeatReceptorRow.cs). This
reads the nudges from the script and the pictures from Assets/Resources/Attacks, puts the
two on top of each other the way Unity draws them (centres of the pictures on top of each
other, the grey one turned to face its lane and moved by the nudge) and fails if any
pixel of the grey arrow shows past the edge of the lane arrow, or the other way round.

    python3 -I tools/unity_check/check_receptor.py
"""
import re, sys, os
import numpy as np
from PIL import Image

root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
src = open(os.path.join(root, 'Assets/Scripts/OffbeatReceptorRow.cs')).read()
block = re.search(r'GreyNudge\s*=\s*\{(.*?)\};', src, re.S).group(1)
nudges = [(float(x), float(y)) for x, y in re.findall(r'new Vector2\(\s*([-\d.]+)f,\s*([-\d.]+)f\)', block)]
assert len(nudges) == 4, nudges

def alpha(name):
    return np.asarray(Image.open(os.path.join(root, 'Assets/Resources/Attacks/%s.png' % name)).convert('RGBA'))[:, :, 3] > 0

# half-pixel grid: every picture pixel becomes 2 x 2, so a half pixel nudge is one step.
# Both pictures have their pivot in the middle of the picture, which goes to (100, 100).
def on_canvas(mask):
    big = np.kron(mask.astype(np.uint8), np.ones((2, 2), np.uint8)) > 0
    c = np.zeros((200, 200), bool)
    h, w = big.shape
    c[100 - h // 2:100 - h // 2 + h, 100 - w // 2:100 - w // 2 + w] = big
    return c

grey = alpha('arrow_grey')
turns = {'left': 1, 'down': 2, 'up': 0, 'right': 3}       # quarter turns counter-clockwise
bad = 0
for lane, name in enumerate(['left', 'down', 'up', 'right']):
    nx, ny = nudges[lane]
    gc = on_canvas(np.rot90(grey, turns[name]))
    gc = np.roll(np.roll(gc, int(round(nx * 2)), axis=1), -int(round(ny * 2)), axis=0)   # y up = fewer rows
    ac = on_canvas(alpha('arrow_' + name))
    only_grey = int((gc & ~ac).sum()) // 4
    only_arrow = int((ac & ~gc).sum()) // 4
    status = 'ok' if only_grey == 0 and only_arrow == 0 else 'BAD'
    if status != 'ok':
        bad += 1
    print('%-5s nudge (%+.1f, %+.1f): grey pixels showing past the arrow: %d, arrow pixels past the grey: %d  %s' % (name, nx, ny, only_grey, only_arrow, status))
print('receptor alignment:', 'FAILED' if bad else 'all four lanes line up')
sys.exit(1 if bad else 0)
