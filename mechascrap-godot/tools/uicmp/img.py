#!/usr/bin/env python3
"""그림 비교: python3 tools/uicmp/img.py build/uicmp 출력.png 장면이름...  (왼쪽 브라우저, 가운데 고도, 오른쪽 다른 곳). 이름 없이 부르면 다른 비율만"""
import sys, os
from PIL import Image, ImageChops
d, out, *names = sys.argv[1:]
def diff(a, b):
    m = ImageChops.difference(a, b); r, g, bl = m.split(); return ImageChops.lighter(ImageChops.lighter(r, g), bl).point(lambda v: 255 if v > 48 else 0)
if out == '-':
    r = []
    for f in sorted(os.listdir(d + '/ref')):
        if not f.endswith('.png') or names and not any(n in f for n in names) or not os.path.exists(d + '/out/' + f): continue
        a, b = (Image.open(f'{d}/{k}/{f}').convert('RGB') for k in ('ref', 'out'))
        if a.size != b.size: print(f, a.size, b.size); continue
        r.append((diff(a, b).histogram()[255] / (a.width * a.height) * 100, f))
    r.sort(reverse=True)
    for v, f in r[:40]: print(f'{v:6.2f}% {f}')
    print('평균 %.2f%%' % (sum(v for v, _ in r) / len(r)))
else:
    rows = []
    for n in names:
        a, b = (Image.open(f'{d}/{k}/{n}.png').convert('RGB') for k in ('ref', 'out')); w, h = a.size; s = Image.new('RGB', (w * 3, h)); s.paste(a, (0, 0)); s.paste(b, (w, 0)); s.paste(diff(a, b).convert('RGB'), (w * 2, 0)); rows.append(s)
    W = max(r.width for r in rows); H = sum(r.height for r in rows); s = Image.new('RGB', (W, H)); y = 0
    for r in rows: s.paste(r, (0, y)); y += r.height
    s.save(out)
