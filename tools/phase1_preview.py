"""Pictures of the phase 1 patterns (a Python redraw, NOT a Unity screenshot): a sheet of frames
from one pattern, with the proof's route drawn as a trail and the safe corridor tinted green."""
import math
from PIL import Image, ImageDraw
import phase1_check as ck

S = 36           # pixels per world unit


def _px(p, cx, cy, W, H):
    return (W / 2 + (p[0] - cx) * S, H / 2 - (p[1] - cy) * S)


def arrow_poly(x, y, ux, uy, size=1.04):
    """A small arrow shape pointing along (ux, uy)."""
    vx, vy = -uy, ux
    h = size / 2
    pts = [(h, 0), (0.1, h * 0.95), (0.1, h * 0.38), (-h, h * 0.38), (-h, -h * 0.38), (0.1, -h * 0.38), (0.1, -h * 0.95)]
    return [(x + ux * a + vx * b, y + uy * a + vy * b) for a, b in pts]


def frame(seg, t, route=None, W=None, t0=None, rect=None, w=12.0, h=7.0, cx=0.0, cy=0.0,
          extra=None):
    Wd, Hd = int(w * S), int(h * S)
    im = Image.new('RGB', (Wd, Hd), (0, 0, 0))
    d = ImageDraw.Draw(im)
    if W is not None and t0 is not None:
        k = int(round((t - t0) / ck.DT))
        if 0 <= k < W.shape[0]:
            ys, xs = W[k].nonzero()
            for yy, xx in zip(ys[::2], xs[::2]):
                x, y = ck.XS[xx], ck.YS[yy]
                px, py = _px((x, y), cx, cy, Wd, Hd)
                d.rectangle([px - 1, py - 1, px + 1, py + 1], fill=(0, 70, 0))
    for o in seg.orbs:
        lead = o.get('lead', 1.2)
        if o['tb'] - lead <= t <= o['tb'] + 0.2:
            px, py = _px((o['x'], o['y']), cx, cy, Wd, Hd)
            ring = 1 + 1.6 * max(0.0, (o['tb'] - t) / lead)
            col = {1: (60, 220, 90), 2: (230, 40, 40), 3: (50, 90, 255), 4: (240, 220, 40)}.get(o.get('color', 1), (200, 200, 200))
            d.ellipse([px - S, py - S, px + S, py + S], fill=tuple(c // 3 for c in col), outline=col)
            d.ellipse([px - ring * S, py - ring * S, px + ring * S, py + ring * S], outline=(255, 255, 255))
    for a in seg.arrows:
        L = math.hypot(a['p1'][0] - a['p0'][0], a['p1'][1] - a['p0'][1])
        f = (t - a['start']) * a['speed'] / L
        ux, uy = (a['p1'][0] - a['p0'][0]) / L, (a['p1'][1] - a['p0'][1]) / L
        hold = a.get('hold', 0.0)
        if 0 <= f <= 1 or (hold and 0 <= f and (f - 1) * L < hold):
            fh = min(f, 1.0)
            x, y = a['p0'][0] + (a['p1'][0] - a['p0'][0]) * fh, a['p0'][1] + (a['p1'][1] - a['p0'][1]) * fh
            if hold:
                tail = hold if f <= 1 else hold - (f - 1) * L
                p_a, p_b = _px((x, y), cx, cy, Wd, Hd), _px((x - ux * tail, y - uy * tail), cx, cy, Wd, Hd)
                d.line([p_a, p_b], fill=(200, 120, 255), width=int(0.5 * S))
            pts = [_px(p, cx, cy, Wd, Hd) for p in arrow_poly(x, y, ux, uy, a.get('size', 1.04))]
            d.polygon(pts, fill=a.get('fill', (255, 255, 255)))
    if extra:
        extra(d, t, cx, cy, Wd, Hd)
    if route is not None and t0 is not None:
        k = int(round((t - t0) / ck.DT))
        for j in range(max(0, k - 12), min(len(route), k + 1)):
            px, py = _px(route[j], cx, cy, Wd, Hd)
            d.ellipse([px - 2, py - 2, px + 2, py + 2], fill=(255, 0, 255))
        if 0 <= k < len(route):
            px, py = _px(route[k], cx, cy, Wd, Hd)
            r = 0.15 * S
            d.ellipse([px - r, py - r, px + r, py + r], fill=(212, 11, 219), outline=(255, 255, 255))
    d.rectangle([0, 0, Wd - 1, Hd - 1], outline=(255, 255, 255))
    d.text((5, 3), '%.2fs' % t, fill=(255, 255, 0))
    return im


def sheet(seg, times, path, route=None, W=None, t0=None, cols=4, **kw):
    ims = [frame(seg, t, route, W, t0, **kw) for t in times]
    w, h = ims[0].size
    rows = (len(ims) + cols - 1) // cols
    sh = Image.new('RGB', (cols * (w + 4), rows * (h + 4)), (30, 30, 40))
    for i, im in enumerate(ims):
        sh.paste(im, ((i % cols) * (w + 4), (i // cols) * (h + 4)))
    sh.save(path)
    return path
