import base64, json, glob, os
rig = json.load(open('rig.json'))
imgs = {}
for p in sorted(glob.glob('part_*.png')):
    k = os.path.basename(p)[5:-4]
    imgs[k] = 'data:image/png;base64,' + base64.b64encode(open(p, 'rb').read()).decode()
html = open('template.html').read().replace('__RIG__', json.dumps(rig)).replace('__IMAGES__', json.dumps(imgs))
open('fox-painted.html', 'w').write(html)
print(len(html) // 1024, 'KB')
