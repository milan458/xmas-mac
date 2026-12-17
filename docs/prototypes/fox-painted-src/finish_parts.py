# Runs after build_parts.py: fades the heads into the neck, then unbends the tail into a straight strip
# (base at x = 0, tip at the right) so the puppet can bend it along its spring chain.
from PIL import Image
import numpy as np, json
from scipy import ndimage
m = json.load(open('rig.json'))
for n in ('head_open', 'head_closed'):
    a = np.asarray(Image.open(f'part_{n}.png')).astype(np.float32)
    y = np.arange(a.shape[0])[:, None]; oy = m['parts'][n]['origin'][1]
    a[..., 3] *= np.clip((192 - (y + oy)) / 42, 0, 1)
    Image.fromarray(a.astype(np.uint8)).save(f'part_{n}.png')

t = np.asarray(Image.open('part_tail.png')).astype(np.float32)
al = t[..., 3] / 255; h, w = al.shape
cols = al.sum(axis=0)
xs = [x for x in range(w) if cols[x] > 20]
cy = np.array([(al[:, x] * np.arange(h)).sum() / cols[x] for x in xs])
cy = ndimage.gaussian_filter1d(cy, 8, mode='nearest')
xs = np.array(xs, float)
# Centre line from the base (right) to the tip (left), extended a little past both ends.
pts = np.stack([xs[::-1], cy[::-1]], 1)
d0 = pts[0] - pts[3]; d0 /= np.linalg.norm(d0); d1 = pts[-1] - pts[-4]; d1 /= np.linalg.norm(d1)
pts = np.vstack([pts[0] + d0 * 6, pts, pts[-1] + d1 * 14])
seg = np.linalg.norm(np.diff(pts, axis=0), axis=1); s = np.concatenate([[0], np.cumsum(seg)]); L = s[-1]
OUT_H = 156; half = OUT_H / 2
out_w = int(L)
ss = np.arange(out_w) + 0.5
cxs = np.interp(ss, s, pts[:, 0]); cys = np.interp(ss, s, pts[:, 1])
tx = np.gradient(cxs); ty = np.gradient(cys); tn = np.hypot(tx, ty); tx /= tn; ty /= tn
nx, ny = -ty, tx
off = np.arange(OUT_H) - half + 0.5
SX = cxs[None, :] + nx[None, :] * off[:, None]; SY = cys[None, :] + ny[None, :] * off[:, None]
pre = t.copy(); pre[..., :3] *= al[..., None]
res = np.zeros((OUT_H, out_w, 4), np.float32)
for c in range(4):
    res[..., c] = ndimage.map_coordinates(pre[..., c], [SY, SX], order=1, mode='constant', cval=0)
a = res[..., 3] / 255
res[..., :3] = np.where(a[..., None] > 0.004, res[..., :3] / np.maximum(a[..., None], 0.004), 0)
Image.fromarray(np.clip(res, 0, 255).astype(np.uint8)).save('part_tail.png')
m['parts']['tail'] = {'attach': [252, 212], 'width': out_w, 'height': OUT_H}
json.dump(m, open('rig.json', 'w'))
print('tail', out_w, OUT_H)
