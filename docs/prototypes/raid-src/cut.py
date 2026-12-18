# Splits the raid sheets into pieces: alpha > 24, dilate to merge nearby bits, label, sort by row then x.
import sys, json, numpy as np
from PIL import Image
from scipy import ndimage
src = sys.argv[1]; out = sys.argv[2]; names = sys.argv[3].split(','); dil = int(sys.argv[4]) if len(sys.argv) > 4 else 18
im = Image.open(src).convert('RGBA'); a = np.array(im)[:, :, 3]
mask = ndimage.binary_dilation(a > 24, iterations=dil)
lab, n = ndimage.label(mask)
boxes = []
for i, sl in enumerate(ndimage.find_objects(lab)):
    ys, xs = sl
    if (ys.stop - ys.start) * (xs.stop - xs.start) < 6000: continue
    boxes.append((ys.start, ys.stop, xs.start, xs.stop, i + 1))
rows = sorted(boxes, key=lambda b: b[0])
# group into rows by vertical centre
groups = []
for b in rows:
    c = (b[0] + b[1]) / 2
    for g in groups:
        if abs(g[0] - c) < 250: g[1].append(b); break
    else: groups.append([c, [b]])
ordered = [b for g in sorted(groups) for b in sorted(g[1], key=lambda b: b[2])]
print(len(ordered), 'pieces for', len(names), 'names')
arr = np.array(im)
info = {}
for name, (y0, y1, x0, x1, idx) in zip(names, ordered):
    piece = arr[y0:y1, x0:x1].copy()
    keep = lab[y0:y1, x0:x1] == idx
    piece[~keep, 3] = 0
    p = Image.fromarray(piece); bb = p.getbbox(); p = p.crop(bb)
    p.save(f'{out}/{name}.png'); info[name] = [x0 + bb[0], y0 + bb[1], p.width, p.height]
print(json.dumps(info))
