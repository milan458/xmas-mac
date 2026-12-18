"""Scales the cut raid pieces for the app and writes raid_sprites.json.

Usage: python3 make_app_assets.py <cut pieces dir> <Resources/Toys dir>
Every frame of a character shares one scale, so the poses stay the same size. For each picture the JSON
gives its size in pixels and its anchor as a fraction of the picture (x from the left, y from the bottom):
for characters and trees the middle of the feet or base, for ornaments the top of the hanging loop.
"""
import json, sys
import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
groups = {
    'yeti': (330 / 483, ['walk1', 'walk2', 'windup', 'throw', 'axe_up', 'chop', 'smug', 'startled']),
    'thief': (300 / 542, ['tiptoe1', 'tiptoe2', 'tug', 'carry1', 'carry2', 'hit', 'flee1', 'flee2']),
    'tree2': (720 / 749, ['whole', 'felled', 'stump']),
    'orn': (128 / 483, ['bauble_red', 'bauble_gold', 'bauble_blue', 'bauble_green', 'star', 'bell', 'candycane',
                        'pinecone', 'gingerbread', 'robin', 'icicle', 'snowflake', 'heart', 'present']),
}
out = {}
for group, (scale, names) in groups.items():
    for name in names:
        key = f'{group}_{name}'
        im = Image.open(f'{src}/{key}.png').convert('RGBA')
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
        a = np.array(im)[:, :, 3] > 40
        h, w = a.shape
        if group == 'orn' and name != 'star':
            rows = np.where(a.any(axis=1))[0]
            top = rows[0]
            xs = np.where(a[top:top + 4].any(axis=0))[0]
            anchor = [float(xs.mean() / w), float(1 - top / h)]
        elif group == 'orn':
            anchor = [0.5, 0.0]  # the star sits on the tip
        else:
            band = a[int(h * 0.9):]
            xs = np.where(band.any(axis=0))[0]
            anchor = [float((xs.min() + xs.max()) / 2 / w), 0.0]
        im.save(f'{dst}/{key}.png', optimize=True)
        out[key] = {'size': [w, h], 'anchor': [round(anchor[0], 4), round(anchor[1], 4)]}
json.dump(out, open(f'{dst}/raid_sprites.json', 'w'), indent=1)
print(len(out), 'pictures')
