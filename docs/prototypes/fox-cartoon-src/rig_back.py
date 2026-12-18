# The on-his-back sheet (back_sheet.png, cut by cut_back.py) for the rig: scales the pieces to the fox and writes
# rig_back.json: where the whole pictures stand and how the on-his-back puppet is put together.
from PIL import Image
import numpy as np, json
k = 0.975 / 0.86          # the first poses sheet's scale; the parts row of this sheet is drawn at that size
scale = {n: k for n in ['back_body', 'back_head_open', 'back_head_laugh', 'back_leg_3', 'back_leg_4', 'back_tail']}
# The top row is drawn smaller (its heads are two thirds the size), the front view a little larger.
scale.update({'back_side': k * 1.4, 'back_over': k * 1.4, 'front_stand': k * 0.92})
info = {}
for n, s in scale.items():
    p = Image.open(f'src_{n}.png'); p = p.resize((round(p.width * s), round(p.height * s)), Image.LANCZOS)
    p.save(f'part_{n}.png')
    a = np.asarray(p)[..., 3] > 128; rows = np.where(a.any(1))[0]
    info[n] = {'size': list(p.size), 'bottom': int(rows.max())}
# Where each whole picture's middle is, as a share of its width (the body, not the tail).
for n, mid in {'back_side': 0.6, 'back_over': 0.56, 'front_stand': 0.4}.items(): info[n]['middle'] = mid
# The puppet on his back, in the body piece's pixels: each piece's pivot (in its own pixels, before any mirroring),
# where that lands on the body, and its turn (degrees, clockwise). The tail is drawn mirrored.
info['puppet'] = {
    'body_middle': 144,
    'tail': {'pivot': [6, 48], 'at': [24, 92], 'deg': 6, 'mirrored': True},
    'far':  {'pivot': [34, 12], 'at': [104, 28], 'deg': 200},
    'near': {'pivot': [36, 12], 'at': [52, 40], 'deg': 150},
    'head': {'pivot': [66, 12], 'at': [262, 62], 'deg': -85},
}
json.dump(info, open('rig_back.json', 'w'), indent=1)
print(json.dumps({n: v for n, v in info.items() if n != 'puppet'}))
