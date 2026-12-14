#!/usr/bin/env python3
"""Packs the PNGs from render.js: site favicon.ico and apple-touch-icon, and the app's AppIcon.icns."""
import os
import shutil
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PNG = os.path.join(ROOT, 'design/logo/final/png')

fav = [Image.open(f'{PNG}/favicon-{s}.png') for s in (16, 32, 48)]
fav[2].save(os.path.join(ROOT, 'site/favicon.ico'), sizes=[(16, 16), (32, 32), (48, 48)], append_images=fav[:2])
shutil.copy(f'{PNG}/apple-touch-icon.png', os.path.join(ROOT, 'site/assets/brand/apple-touch-icon.png'))
shutil.copy(f'{PNG}/favicon-32.png', os.path.join(ROOT, 'site/assets/brand/favicon-32.png'))

# Each size of the .icns is its own rendering, not a downscale of the 1024.
icons = [Image.open(f'{PNG}/app-icon-{s}.png') for s in (16, 32, 64, 128, 256, 512, 1024)]
icons[-1].save(os.path.join(ROOT, 'Packaging/AppIcon.icns'), append_images=icons[:-1])
print('packed')
