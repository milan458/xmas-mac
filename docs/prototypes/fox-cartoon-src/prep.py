# Makes the rig's part_*.png: scales each piece to its layout scale and fades the joins into the body.
from PIL import Image
import numpy as np, json
L = json.load(open('layout.json'))
scale = {k: v[0] for k, v in L.items()}
for n in ['head_closed', 'head_laugh']: scale[n] = scale['head_open']
fade = {  # name: (top fade px, bottom fade px)
 'leg_a': (30, 0), 'leg_b': (26, 0), 'leg_c': (34, 0), 'leg_d': (30, 0),
 'head_open': (0, 18), 'head_closed': (0, 18), 'head_laugh': (0, 18),
}
for n, s in scale.items():
    p = Image.open(f'src_{n}.png'); p = p.resize((round(p.width * s), round(p.height * s)), Image.LANCZOS)
    a = np.asarray(p).astype(np.float32)
    if n in fade:
        al = a[..., 3] > 40; rows = np.where(al.any(axis=1))[0]; top, bot = rows.min(), rows.max()
        y = np.arange(a.shape[0])[:, None]
        t, b = fade[n]
        if t: a[..., 3] *= np.clip((y - top - 4) / t, 0, 1)
        if b: a[..., 3] *= np.clip((bot - 2 - y) / b, 0, 1)
    Image.fromarray(a.astype(np.uint8)).save(f'part_{n}.png')
print('ok')
