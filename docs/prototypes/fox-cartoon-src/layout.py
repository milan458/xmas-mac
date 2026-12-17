# Places every piece in the assembled fox's frame (330 x 309); writes layout.json and a check image.
from PIL import Image
import numpy as np, json
L = {
 # name: (scale, x, y) — from template matching against src_assembled.png, far legs placed by eye
 'tail':      (0.975, 1, 5),
 'leg_d':     (0.925, 112, 161),   # far hind
 'leg_b':     (0.925, 214, 163),   # far front
 'body':      (0.975, 88, 106),
 'leg_c':     (0.925, 76, 161),    # near hind
 'leg_a':     (0.925, 190, 163),   # near front
 'head_open': (0.975, 185, 16),
}
json.dump(L, open('layout.json', 'w'))
A = Image.open('src_assembled.png')
W, H = A.size
def compose(names, alpha_ref=0.0):
    o = Image.new('RGBA', (W, H), (60, 80, 110, 255))
    if alpha_ref:
        r = A.copy(); r.putalpha(r.getchannel('A').point(lambda v: int(v * alpha_ref))); o.alpha_composite(r)
    for n in names:
        s, x, y = L[n]; p = Image.open(f'src_{n}.png'); p = p.resize((round(p.width * s), round(p.height * s)), Image.LANCZOS)
        o.alpha_composite(p, (x, y))
    return o
c = compose(list(L))
ref = Image.new('RGBA', (W, H), (60, 80, 110, 255)); ref.alpha_composite(A)
o = Image.new('RGBA', (W * 2 + 10, H)); o.paste(ref, (0, 0)); o.paste(c, (W + 10, 0))
o.resize((o.width * 2, o.height * 2)).save('layout_check.png')
