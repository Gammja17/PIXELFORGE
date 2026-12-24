#!/usr/bin/env python3
# build/golden/js 와 cs 를 비교: 숫자는 오차 허용, 글자는 그대로
import sys, os, glob
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../build/golden'); bad = 0; tot = 0
def rd(p): return dict(l.rstrip('\n').split(' = ', 1) for l in open(p, encoding='utf8') if ' = ' in l)
def same(a, b):
    A, B = a.split(), b.split()
    if len(A) != len(B): return False
    for x, y in zip(A, B):
        if x == y: continue
        try:
            u, v = float(x), float(y)
            if abs(u - v) > 2e-3 + 1e-5 * max(abs(u), abs(v)): return False
        except ValueError: return False
    return True
want = sys.argv[1:]
for f in sorted(glob.glob(R + '/js/*.txt')):
    n = os.path.basename(f)[:-4]
    if want and n not in want: continue
    c = f'{R}/cs/{n}.txt'
    if not os.path.exists(c): print('없음', n); bad += 1; continue
    a, b = rd(f), rd(c); miss = [k for k in a if k not in b]; extra = [k for k in b if k not in a]; diff = [k for k in a if k in b and not same(a[k], b[k])]
    tot += len(a); bad += len(miss) + len(extra) + len(diff); print(f'{n}: {len(a)}개, 빠짐 {len(miss)}, 남음 {len(extra)}, 다름 {len(diff)}')
    for k in miss[:8]: print('  빠짐', k)
    for k in extra[:8]: print('  남음', k)
    for k in diff[:8]: print('  다름', k, '\n    js', a[k][:300], '\n    cs', b[k][:300])
print('총', tot, '문제', bad); sys.exit(bad > 0)
