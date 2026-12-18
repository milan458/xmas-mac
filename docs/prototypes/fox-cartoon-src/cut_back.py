# Cuts the on-his-back sheet (back_sheet.png, the owner's Gemini sheet of 18 Dec 2026) into src_*.png pieces,
# the same way cut.py cuts the first sheets.
from PIL import Image
import numpy as np, json
from scipy import ndimage
exec(open('cut.py').read().split('names = {')[0])   # background() and rgba()
order = [
 ['back_side', 'back_over', 'back_up', 'back_laugh', 'back_hug'],
 ['back_body', 'back_head_open', 'back_head_laugh', 'back_leg_1', 'back_leg_2', 'back_leg_3', 'back_leg_4', 'back_tail'],
 ['front_head', 'front_stand'],
]
R = rgba('back_sheet.png')
a = R[..., 3] > 30
lab, n = ndimage.label(ndimage.binary_opening(a, iterations=1))
objs = ndimage.find_objects(lab); sizes = ndimage.sum(a, lab, range(1, n + 1))
items = [(o, i + 1) for i, (o, s) in enumerate(zip(objs, sizes)) if s > 300]
rows = [[], [], []]
for it in items:
    cy = (it[0][0].start + it[0][0].stop) / 2
    rows[0 if cy < 240 else (1 if cy < 440 else 2)].append(it)
boxes = {}
for r, names in zip(rows, order):
    r.sort(key=lambda it: it[0][1].start)
    assert len(r) == len(names), (names, [(o[1].start, o[0].start) for o, _ in r])
    for (o, idx), name in zip(r, names):
        y0, y1, x0, x1 = o[0].start - 3, o[0].stop + 3, o[1].start - 3, o[1].stop + 3
        piece = R[y0:y1, x0:x1].copy()
        own = ndimage.binary_dilation(lab[y0:y1, x0:x1] == idx, iterations=3)
        piece[..., 3] = (piece[..., 3] * own).astype(np.uint8)
        Image.fromarray(piece).save(f'src_{name}.png')
        boxes[name] = [int(x0), int(y0), int(x1), int(y1)]
json.dump(boxes, open('boxes_back.json', 'w'), indent=1)
print(boxes)
