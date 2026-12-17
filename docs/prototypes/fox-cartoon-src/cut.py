# Cuts the sheets into RGBA pieces: white background out, anti-aliased edges kept as dark outline with soft alpha.
from PIL import Image
import numpy as np, json
from scipy import ndimage
OUTLINE = np.array([74, 40, 24], float)
def background(im):
    # Near-white paper connected to the edge of the sheet; the ink outline keeps the cream fur out of it.
    nw = (im.min(axis=2) > 236) & ((im.max(axis=2) - im.min(axis=2)) < 14)
    lab, n = ndimage.label(nw)
    border = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    return np.isin(lab, list(border))
def rgba(f):
    im = np.asarray(Image.open(f).convert('RGB')).astype(float)
    bg = background(im)
    fg = ~bg
    a = fg.astype(float)
    ring = bg & ndimage.binary_dilation(fg, iterations=2)
    dark = 255 - im.min(axis=2)
    # Light pixels at the edge are a blend of the outline and the white paper: make them outline with partial alpha.
    edge = fg & ~ndimage.binary_erosion(fg, iterations=3) & (im.min(axis=2) > 120)
    ring = ring | edge
    a[ring] = np.clip(dark[ring] / (255 - OUTLINE.min()), 0, 1)
    out = im.copy()
    out[ring] = OUTLINE
    return np.dstack([out, a * 255]).astype(np.uint8)
names = {
 'parts_sheet.png': ['head_open', 'head_closed', 'head_laugh', 'ear_far', 'ear_near', 'body', 'tail', 'leg_a', 'leg_b', 'leg_c', 'leg_d', 'assembled'],
 'poses_sheet.png': ['pose_stand', 'pose_walk', 'pose_sit', 'pose_laugh', 'pose_sleep'],
}
boxes = {}
for f, ns in names.items():
    R = rgba(f)
    a = R[..., 3] > 30
    lab, n = ndimage.label(ndimage.binary_opening(a, iterations=1))
    objs = ndimage.find_objects(lab); sizes = ndimage.sum(a, lab, range(1, n + 1))
    items = [(o, i + 1) for i, (o, s) in enumerate(zip(objs, sizes)) if s > 300]
    items.sort(key=lambda it: (it[0][0].start // 150, it[0][1].start))
    if f == 'poses_sheet.png': items.sort(key=lambda it: it[0][1].start); 
    order = ns if f == 'parts_sheet.png' else ['pose_stand', 'pose_walk', 'pose_sit', 'pose_sleep', 'pose_laugh']
    for (o, idx), name in zip(items, order):
        y0, y1, x0, x1 = o[0].start - 3, o[0].stop + 3, o[1].start - 3, o[1].stop + 3
        piece = R[y0:y1, x0:x1].copy()
        own = ndimage.binary_dilation(lab[y0:y1, x0:x1] == idx, iterations=3)
        piece[..., 3] = (piece[..., 3] * own).astype(np.uint8)
        Image.fromarray(piece).save(f'src_{name}.png')
        boxes[name] = [int(x0), int(y0), int(x1), int(y1)]
json.dump(boxes, open('boxes.json', 'w'), indent=1)
print(boxes)
