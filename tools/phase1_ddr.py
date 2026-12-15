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
    if style == 'stairs':        # L D U R U D L ... : one arrow at a time walking across, a jump only on a big accent
        period = 2 * n_lanes - 2
        k = i % period
        lane = k if k < n_lanes else period - k
        if strong and i % 8 == 7:
            return [tuple(sorted({lane, n_lanes - 1 - lane}))]
        return [(lane,)]
    if style == 'trill':         # two neighbouring lanes alternate for a few beats, then the pair moves on
        pairs = [(0, 1), (2, 3), (1, 2), (0, 1), (2, 3), (1, 2), (0, 3), (1, 2)]
        a, b = pairs[(i // 4) % len(pairs)]
        return [((a, b)[i % 2],)]
    if style == 'jumpy':         # mostly single arrows, a two-arrow jump on every 4th beat
        singles = [0, 2, 1, 3, 1, 3, 0, 2]
        pairs = [(0, 3), (1, 2), (0, 2), (1, 3)]
        if i % 4 == 3:
            return [pairs[(i // 4) % len(pairs)]]
        return [(singles[i % len(singles)],)]
    if style == 'jumpy2':        # singles with a two-arrow jump on every 3rd beat, jumps that split the field in two halves
        singles = [0, 2, 1, 3, 1, 3, 0, 2]
        pairs = [(0, 3), (1, 2), (0, 2), (1, 3), (0, 1), (2, 3)]
        if i % 3 == 2:
            return [pairs[(i // 3) % len(pairs)]]
        return [(singles[i % len(singles)],)]
    if style == 'zig':
        return [((0, 3)[i % 2],)]
    if style == 'wide':
        order = [0, 2, 1, 3, 3, 1, 2, 0]
        return [(order[i % len(order)],)]
    raise ValueError(style)


OCC = 0.30        # arrows closer together than this (in time) count as 'at once' when lanes are counted
MAX_LANES = 2     # at most this many of the 4 lanes may be blocked at once (a hold blocks its lane the whole way)


def build_ddr(seg, t_apply, t_end, sp, level, style, name, hold_every=0, hold_len=(2.4, 3.2, 4.2),
              who=rh.LOW, min_gap=2, verbose=False, jumps_on_strong=True, max_lanes=MAX_LANES):
    seg.ceiling = DDR_CEILING
    longest = max(hold_len) if hold_every else 0.0
    lo, hi = ddr_window(sp, t_apply, t_end, longest)
    steps = events_between(lo, hi, level, who, min_gap)
    kept = []
    kept_full = []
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
            # lanes blocked around this beat: the new ones, arrows within OCC seconds, and holds still going by
            blocked = set(lanes)
            hold_end = {ln: tb + L_ / sp for ln, L_ in holds.items()}
            for (s_o, lanes_o, ends_o) in kept_full:
                t_o = T(s_o)
                for ln in lanes_o:
                    end_o = ends_o.get(ln, t_o)
                    if abs(t_o - tb) <= OCC or (t_o <= tb <= end_o + OCC) or (tb <= t_o <= max(tb, hold_end.get(ln, tb)) + OCC):
                        blocked.add(ln)
                if any(tb <= t_o <= e_ + OCC for e_ in hold_end.values()):
                    blocked |= set(lanes_o)
            if len(blocked) > max_lanes:
                continue
            n0 = len(seg.arrows)
            lane_adder(seg, tb, lanes, sp, '%s %d' % (name, s), holds)()
            r = check_arrows(seg, t_apply, tb + 1.6, verbose=False)
            if r['ok']:
                kept.append((s, lanes, bool(holds)))
                kept_full.append((s, lanes, {ln: tb + L_ / sp for ln, L_ in holds.items()}))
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
