from PIL import Image, ImageDraw, ImageFilter
import numpy as np, json
from scipy import ndimage

full = np.asarray(Image.open('p_full.png')).astype(np.float32)   # 659 x 411, RGBA
H, W = full.shape[:2]
A = full[..., 3] / 255
yy, xx = np.mgrid[0:H, 0:W]

def feather(mask, r=3):
    return np.clip(ndimage.gaussian_filter(mask.astype(np.float32), r), 0, 1)

def side_of(poly, inside_left=True):
    """Mask of pixels left of a polyline (x below the line's x at that row)."""
    pts = sorted(poly, key=lambda p: p[1])
    xs = np.interp(np.arange(H), [p[1] for p in pts], [p[0] for p in pts])
    return xx < xs[:, None]

# Leg definitions (coordinates in the standing fox, 659 x 411).
split_front = side_of([(481, 280), (482, 370), (495, 378), (500, 392), (505, 411)])
split_hind = side_of([(295, 280), (295, 411)])
legs = {
  'hind_near':  dict(paw=(248, 378), region=split_hind & (xx > 215) & (yy >= 303), pivot=(268, 272), knee=(240, 338), ankle=(250, 392),
                     cap=((266, 284), 27, 30)),
  'hind_far':   dict(paw=(330, 370), region=(~split_hind) & (xx < 380) & (yy >= 303), pivot=(320, 280), knee=(302, 332), ankle=(336, 386),
                     cap=((320, 290), 26, 24)),
  'front_near': dict(paw=(468, 382), region=split_front & (xx > 420) & (yy >= 296), pivot=(462, 262), knee=(463, 338), ankle=(470, 396),
                     cap=((462, 282), 23, 26)),
  'front_far':  dict(paw=(508, 376), region=(~split_front) & (xx < 560) & (yy >= 296), pivot=(501, 266), knee=(501, 338), ankle=(508, 384),
                     cap=((501, 284), 21, 24)),
}

def save_piece(alpha, name, pad=2):
    a = np.clip(alpha, 0, 1) * A
    ys, xs = np.where(a > 0.01)
    x0, x1, y0, y1 = xs.min() - pad, xs.max() + pad + 1, ys.min() - pad, ys.max() + pad + 1
    out = full.copy(); out[..., 3] = a * 255
    Image.fromarray(out[y0:y1, x0:x1].astype(np.uint8)).save(f'part_{name}.png')
    return [int(x0), int(y0)]

meta = {'size': [W, H], 'ground': 403, 'parts': {}}
body = np.ones((H, W), np.float32)
for name, L in legs.items():
    # Keep only the leg itself: its largest connected piece below the cut.
    lab, n = ndimage.label(L['region'] & (A > 0.3))
    if n > 1:
        sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
        L['region'] = ndimage.binary_dilation(lab == (1 + int(np.argmax(sizes))), iterations=2) & L['region']
    (cx, cy), rx, ry = L['cap']
    cap = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1
    leg = feather(L['region'] | (cap & (yy < 303 + 4)), 1.2)
    leg = np.maximum(leg * (L['region'] | (yy < 303)), 0)
    leg = np.where(L['region'], 1.0, feather(cap, 2.5))
    leg = leg * ((A > 0) | L['region'])
    ky = L['knee'][1]
    upper = leg * np.clip((ky + 7 - yy) / 6, 0, 1)
    lower = leg * np.clip((yy - (ky - 7)) / 6, 0, 1) * L['region']
    meta['parts'][name + '_upper'] = {'origin': save_piece(upper, name + '_upper')}
    # The paw is its own piece so it can stay flat on the ground while the shin turns.
    jx, jy = L['paw']
    shin = lower * np.clip((jy + 5 - yy) / 6, 0, 1)
    paw = lower * np.clip((yy - (jy - 5)) / 6, 0, 1)
    meta['parts'][name + '_lower'] = {'origin': save_piece(shin, name + '_lower')}
    meta['parts'][name + '_paw'] = {'origin': save_piece(paw, name + '_paw'), 'pivot': [jx, jy], 'to': L['ankle']}
    meta['parts'][name + '_upper'].update(pivot=L['pivot'], to=L['knee'])
    meta['parts'][name + '_lower'].update(pivot=L['knee'], to=L['paw'])
    # A soft fringe of fur stays on the body below the cut, so a leg swung away leaves no hard edge.
    cut = 303 if name.startswith('hind') else 296
    body *= 1 - L['region'] * np.clip((yy - cut) / 16, 0, 1) * (yy >= 303)

# The tail and head come from their own pieces: take them off the body.
tail_cut = np.clip((xx - 247) / 8, 0, 1)
body *= tail_cut
head_zone = feather((xx > 452) & (yy < 150), 3)
body *= 1 - head_zone
# Drop any sliver of a leg left behind on the body.
lab, n = ndimage.label(body * A > 0.08)
if n > 1:
    sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
    body *= ndimage.binary_dilation(lab == (1 + int(np.argmax(sizes))), iterations=2)
meta['parts']['body'] = {'origin': save_piece(body, 'body', 0)}

# Sheet heads, scaled to 0.99, sit at (466, 2) in the standing fox.
for name in ('head_open', 'head_closed'):
    im = Image.open(f'p_{name}.png')
    im = im.resize((round(im.width * 0.99), round(im.height * 0.99)), Image.LANCZOS)
    im.save(f'part_{name}.png')
meta['parts']['head_open'] = {'origin': [466, 2], 'pivot': [538, 178]}
# The closed head: line it up with the open one by its outline.
o = np.asarray(Image.open('part_head_open.png'))[..., 3] > 128
c = np.asarray(Image.open('part_head_closed.png'))[..., 3] > 128
best = None
for dx in range(-12, 13):
    for dy in range(-12, 13):
        s = np.roll(np.roll(c, dy, 0), dx, 1)
        h_, w_ = min(o.shape[0], s.shape[0]), min(o.shape[1], s.shape[1])
        score = (o[:h_, :w_] ^ s[:h_, :w_]).sum()
        if best is None or score < best[0]: best = (score, dx, dy)
meta['parts']['head_closed'] = {'origin': [466 + best[1], 2 + best[2]], 'pivot': [538, 178]}

# Tail: the sheet tail, flipped so the base is on the left... no: base on the right in the sheet,
# tip on the left. We keep it as is and lay it along the chain from base (right end) to tip.
t = Image.open('p_tail.png')
t = t.resize((round(t.width * 0.95), round(t.height * 0.95)), Image.LANCZOS)
t.save('part_tail.png')
meta['parts']['tail'] = {'origin': None, 'attach': [252, 212]}
json.dump(meta, open('rig.json', 'w'), indent=1)
print(json.dumps(meta)[:900])
