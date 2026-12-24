# 화면 비교: python3 tools/uidump/shots.py [시나리오] → 이름마다 평균 차이, 크게 다른 점 비율. 나란히 놓은 그림은 build/uidump/shot/diff/
import sys, os, numpy as np
from PIL import Image
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../build/uidump/shot'); os.makedirs(R + '/diff', exist_ok=True)
rows = []
for f in sorted(os.listdir(R + '/cs')):
    if sys.argv[1:] and not any(f.startswith(a + '-') for a in sys.argv[1:]): continue
    if not os.path.exists(f'{R}/js/{f}'): print('없음', f); continue
    a, b = (Image.open(f'{R}/{d}/{f}').convert('RGB') for d in ('js', 'cs'))
    if a.size != b.size: print('크기', f, a.size, b.size); continue
    x, y = np.asarray(a).astype(int), np.asarray(b).astype(int); d = np.abs(x - y).max(2)
    rows.append((d.mean(), (d > 40).mean() * 100, f)); w, h = a.size
    o = Image.new('RGB', (w * 2, h * 2) if w >= h else (w * 3, h)); o.paste(a, (0, 0)); o.paste(b, (w, 0)); o.paste(Image.fromarray(np.clip(d * 3, 0, 255).astype('uint8')), (0, h) if w >= h else (w * 2, 0)); o.save(f'{R}/diff/{f}')
for m, q, f in sorted(rows, reverse=True): print(f'{f:36} 평균 {m:6.2f}  >40 {q:5.2f}%')
