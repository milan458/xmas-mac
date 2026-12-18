"""Tenth batch (19 Dec 2026): the yeti with his loot sack and the raccoon hauling the tree.

Usage: python3 add_batch10.py <cut pieces dir> <Resources/Toys dir>
Scales the pieces like make_app_assets.py (same scale per character as the ninth batch) and adds them to
raid_sprites.json. The raccoon's hauling poses also get `grip`: where his raised fists are (fractions, y
from the bottom), which is where the app puts the tree's trunk.
"""
import json, sys
import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
groups = {
    'yeti': (330 / 483, ['stoop', 'stash', 'sack_walk1', 'sack_walk2', 'sack_run1', 'sack_run2', 'sack_gloat', 'laugh']),
    'thief': (300 / 542, ['haul1', 'haul2', 'haul3', 'haul_hit', 'startled', 'smug', 'run1', 'run2']),
}
path = f'{dst}/raid_sprites.json'
out = json.load(open(path))
for group, (scale, names) in groups.items():
    for name in names:
        key = f'{group}_{name}'
        im = Image.open(f'{src}/{key}.png').convert('RGBA')
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
        a = np.array(im)[:, :, 3] > 40
        h, w = a.shape
        band = a[int(h * 0.9):]
        xs = np.where(band.any(axis=0))[0]
        entry = {'size': [w, h], 'anchor': [round(float((xs.min() + xs.max()) / 2 / w), 4), 0.0]}
        if name.startswith('haul') and name != 'haul_hit':
            rows = np.where(a.any(axis=1))[0]
            top = rows[0]
            fist = a[top:top + int(h * 0.08)]
            fx = np.where(fist.any(axis=0))[0]
            entry['grip'] = [round(float(fx.mean() / w), 4), round(float(1 - (top + h * 0.05) / h), 4)]
        im.save(f'{dst}/{key}.png', optimize=True)
        out[key] = entry
for gone in ['thief_carry1', 'thief_carry2']:
    out.pop(gone, None)
json.dump(out, open(path, 'w'), indent=1)
print(len(out), 'pictures')
