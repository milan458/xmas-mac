import base64, json, os
rig = json.load(open('rig.json'))
names = ['body', 'tail', 'leg_a', 'leg_b', 'leg_c', 'leg_d', 'head_open', 'head_closed', 'head_laugh', 'pose_sit', 'pose_sleep']
imgs = {n: 'data:image/png;base64,' + base64.b64encode(open(f'part_{n}.png', 'rb').read()).decode() for n in names}
html = open('template.html').read().replace('__RIG__', json.dumps(rig)).replace('__IMAGES__', json.dumps(imgs))
open('fox-cartoon.html', 'w').write(html); print(len(html) // 1024, 'KB')
