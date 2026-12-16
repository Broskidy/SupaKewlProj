#!/usr/bin/env python3
"""Try one pattern on its own: python3 -I tools/p1_try.py  (edit the TRY block).  Prints the chart against the song's
drums and runs the same fairness proof as the whole stage."""
import os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_phase1_stage import *
import phase1_music as pm


def try_one(cut, steps, arena, fn, vproof, name='try', key='try'):
    t_cut = T(cut)
    t_apply = t_cut + BLACKOUT
    t_end = T(cut + steps)
    seg = Seg(name, key, arena=arena)
    seg.cut, seg.steps, seg.t_cut, seg.t_apply, seg.t_end = cut, steps, t_cut, t_apply, t_end
    seg.changes_kw = {}
    seg.v = vproof
    ck.set_v(vproof)
    t0 = time.time()
    fn(seg, t_apply, t_end)
    print(report(seg), '  built in %.1f s' % (time.time() - t0))
    kept = [k[0] for k in seg.extra.get('kept', [])]
    print(pm.show(cut, cut + steps, kept))
    ok, line = verify(seg)
    print(name, 'OK' if ok else 'FAILED')
    print(line)
    return seg


if __name__ == '__main__':
    pass
