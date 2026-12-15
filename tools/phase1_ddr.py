"""DDR charts for phase 1: arrows rise through four lanes to the grey arrows at the top.  The player
dodges them (touching one is a miss), so a chart is fair when the proof finds a way through."""
import math
from phase1_core import *
from phase1_orbs import DDR_ARENA, DDR_PITCH, DDR_SIZE, DDR_INSET, DDR_TOP, DDR_BOTTOM, FACING, ddr_x, add_ddr
from phase1_patterns import first_step, last_step, events_between

DDR_CEILING = DDR_TOP - DDR_INSET          # the player cannot go above the grey arrows


def ddr_window(sp, t_apply, t_end, hold=0.0):
    """Earliest / latest time an arrow may reach the grey arrows: none on screen before the arena
    appeared, none (not even a hold's tail) after the next cut."""
    rise = (DDR_CEILING - DDR_BOTTOM) / sp
    return t_apply + 0.30 + rise + 0.05, t_end - 0.04 - (hold / sp if hold else 0.0)


def lane_adder(seg, tb, lanes, sp, name, holds):
    def go():
        for ln in lanes:
            add_ddr(seg, '%s L%d' % (name, ln + 1), tb, ln, sp, holds.get(ln, 0.0))
    return go


def prefs_for(style, i, step, strong, n_lanes=4):
    """Preferred lane sets (tuples) for hit number i, best first."""
    if style == 'runs':
        period = 2 * n_lanes - 2
        k = i % period
        lane = k if k < n_lanes else period - k
        first = (lane,)
        if strong and i % 4 == 3:
            first = tuple(sorted({lane, n_lanes - 1 - lane}))
        return [first]
    if style == 'mix':
        seq = [(0,), (1,), (2, 3), (3,), (2,), (0, 1), (1,), (0, 3)]
        return [seq[i % len(seq)]]
    if style == 'jumps':
        pairs = [(0, 3), (1, 2), (0, 2), (1, 3), (0, 1), (2, 3), (1, 2), (0, 3)]
        return [pairs[i % len(pairs)]]
    if style == 'zig':
        return [((0, 3)[i % 2],)]
    if style == 'wide':
        order = [0, 2, 1, 3, 3, 1, 2, 0]
        return [(order[i % len(order)],)]
    raise ValueError(style)


def build_ddr(seg, t_apply, t_end, sp, level, style, name, hold_every=0, hold_len=(2.4, 3.2, 4.2),
              who=rh.LOW, min_gap=2, verbose=False, jumps_on_strong=True):
    seg.ceiling = DDR_CEILING
    longest = max(hold_len) if hold_every else 0.0
    lo, hi = ddr_window(sp, t_apply, t_end, longest)
    steps = events_between(lo, hi, level, who, min_gap)
    kept = []
    held_until = {0: -1e9, 1: -1e9, 2: -1e9, 3: -1e9}
    n_hold = 0
    for i, s in enumerate(steps):
        tb = T(s)
        strong = rh.strength(s, rh.DRUMS) >= 1.0 and jumps_on_strong
        pref = prefs_for(style, i, s, strong)[0]
        # all candidate lane sets: the preferred one, then single lanes by closeness
        cands = [pref]
        for d in range(0, 4):
            for ln in sorted(range(4), key=lambda l: (abs(l - pref[0]), l)):
                if (ln,) not in cands:
                    cands.append((ln,))
            break
        done = False
        for lanes in cands:
            holds = {}
            if hold_every and i % hold_every == hold_every - 1 and len(lanes) == 1:
                L = hold_len[n_hold % len(hold_len)]
                # a hold may not run into the next hit of the same lane or past the end
                if tb + L / sp <= t_end - 0.1 and tb >= held_until[lanes[0]]:
                    holds[lanes[0]] = L
            lane_ok = all(tb > held_until[ln] + 0.05 for ln in lanes)
            if not lane_ok:
                continue
            n0 = len(seg.arrows)
            lane_adder(seg, tb, lanes, sp, '%s %d' % (name, s), holds)()
            r = check_arrows(seg, t_apply, tb + 1.6, verbose=False)
            if r['ok']:
                kept.append((s, lanes, bool(holds)))
                for ln, L in holds.items():
                    held_until[ln] = tb + L / sp
                    n_hold += 1
                done = True
                break
            del seg.arrows[n0:]
            del seg.attacks[n0:]
        if not done and verbose:
            print('    dropped hit at step', s)
    seg.extra['kept'] = kept
    seg.extra['wanted'] = len(steps)
    seg.hits = [T(s) for s, _, _ in kept]
    return kept
