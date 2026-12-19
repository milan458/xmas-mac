# Scales the snowman wardrobe pieces (eleventh batch) for the app: longest side 256 px, as wear_<name>.png.
# Usage: python3 make_wear.py <cut dir> <Resources/Toys>
import sys, glob, os
from PIL import Image
src, out = sys.argv[1], sys.argv[2]
for f in sorted(glob.glob(os.path.join(src, '*.png'))):
    im = Image.open(f).convert('RGBA')
    s = 256 / max(im.size)
    im = im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.LANCZOS)
    name = 'wear_' + os.path.basename(f)
    im.save(os.path.join(out, name), optimize=True)
    print(name, im.size)
