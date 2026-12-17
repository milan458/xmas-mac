# Writes rig.json: piece positions, leg joints and centre lines, tail centre line, and the whole poses.
from PIL import Image
import numpy as np, json
from scipy import ndimage
L = json.load(open('layout.json'))
def centre(name):
    a = np.asarray(Image.open(f'src_{name}.png').resize(Image.open(f'part_{name}.png').size))[..., 3] > 128
    c = []
    for r in range(a.shape[0]):
        xs = np.where(a[r])[0]; c.append((xs.min() + xs.max()) / 2 if len(xs) else np.nan)
    c = np.array(c); idx = np.arange(len(c)); ok = ~np.isnan(c)
    c = np.interp(idx, idx[ok], c[ok])
    return ndimage.gaussian_filter1d(c, 6, mode='nearest').round(2).tolist()
rig = {'ground': 302, 'origin': [165, 302], 'parts': {}, 'legs': {}, 'poses': {}}
for n, (s, x, y) in L.items(): rig['parts'][n] = {'at': [x, y]}
for n in ['head_closed', 'head_laugh']: rig['parts'][n] = {'at': L['head_open'][1:]}
# joints along each leg, in the piece's own rows: top (shoulder or hip), knee (wrist or hock), ankle (top of the paw)
J = {'leg_a': (14, 84, 120, True, False, 0.25), 'leg_b': (14, 78, 110, True, True, 0.75),
     'leg_c': (16, 92, 122, False, False, 0.0), 'leg_d': (15, 84, 112, False, True, 0.5)}
for n, (t, k, an, front, far, gait) in J.items():
    rig['legs'][n] = {'top': t, 'knee': k, 'ankle': an, 'front': front, 'far': far, 'gait': gait, 'c': centre(n)}
rig['tail'] = {'base': 182, 'c': centre('tail')}
rig['neck'] = [245, 152]
# Whole poses from the poses sheet, scaled to the rig (its heads match at 0.86 of the parts sheet's 0.975).
k = 0.975 / 0.86
for n in ['pose_sit', 'pose_sleep']:
    p = Image.open(f'src_{n}.png'); p = p.resize((round(p.width * k), round(p.height * k)), Image.LANCZOS); p.save(f'part_{n}.png')
    a = np.asarray(p)[..., 3] > 128; rows = np.where(a.any(1))[0]; bot = rows.max()
    low = a[bot - 12:bot + 1]; cols = np.where(low.any(0))[0]
    rig['poses'][n] = {'size': list(p.size), 'bottom': int(bot), 'right': int(cols.max()), 'left': int(cols.min())}
# The sitting fox's head, for blinking and laughing on top of it.
rig['poses']['pose_sit']['head'] = [round(82 * k + 1.5), round(0 * k)]
# Take the sitting fox's own head off, so the head piece drawn over it is the only one.
p = Image.open('part_pose_sit.png'); a = np.asarray(p).astype(np.float32)
hd = np.asarray(Image.open('part_head_open.png'))[..., 3] > 20
hx, hy = rig['poses']['pose_sit']['head']; H_, W_ = hd.shape
m = np.zeros(a.shape[:2], bool); m[hy:hy + H_, hx:hx + W_] = hd[:a.shape[0] - hy, :a.shape[1] - hx]
m = ndimage.binary_dilation(m, iterations=3)
rows = np.where(hd.any(1))[0]; cut = hy + rows.max() - 30   # keep the chest under the ruff
m[cut:] = False
a[..., 3][m] = 0
Image.fromarray(a.astype(np.uint8)).save('part_pose_sit.png')
json.dump(rig, open('rig.json', 'w'))
print({k: v for k, v in rig['poses'].items()})
