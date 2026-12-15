#!/usr/bin/env python3
"""Converts Assets/Resources/Attacks/*.png and Assets/Resources/GD/*.png to simple raw files (width, height, RGBA rows
top first) that the stand-in Unity in stubs/ can load for sim.sh."""
import glob, os, struct, sys
from PIL import Image
import numpy as np

root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
out = os.environ.get('OFFBEAT_RES', '/tmp/offbeat_check/res')
os.makedirs(os.path.join(out, 'Attacks'), exist_ok=True)
n = 0
for f in glob.glob(os.path.join(root, 'Assets', 'Resources', 'Attacks', '*.png')):
    name = os.path.splitext(os.path.basename(f))[0]
    im = np.array(Image.open(f).convert('RGBA'))
    h, w, _ = im.shape
    with open(os.path.join(out, 'Attacks', name + '.raw'), 'wb') as fh:
        fh.write(struct.pack('<ii', w, h) + im.tobytes())
    n += 1
os.makedirs(os.path.join(out, 'GD'), exist_ok=True)
for f in glob.glob(os.path.join(root, 'Assets', 'Resources', 'GD', '*.png')):
    name = os.path.splitext(os.path.basename(f))[0]
    im = np.array(Image.open(f).convert('RGBA'))
    h, w, _ = im.shape
    with open(os.path.join(out, 'GD', name + '.raw'), 'wb') as fh:
        fh.write(struct.pack('<ii', w, h) + im.tobytes())
    n += 1
print(n, 'sprites ->', out)
