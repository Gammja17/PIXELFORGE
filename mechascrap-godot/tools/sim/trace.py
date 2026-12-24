#!/usr/bin/env python3
"""trace=a:b 로 남긴 build/sim/{js,cs}/<이름>.trace 에서 처음 다른 줄을 찾는다: python3 tools/sim/trace.py <이름> [보여 줄 개수]"""
import os, sys
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'build', 'sim'); n = sys.argv[1]; K = int(sys.argv[2]) if len(sys.argv) > 2 else 4
a, b = (open(f'{R}/{d}/{n}.trace', encoding='utf8').read().split('\n') for d in ('js', 'cs'))
def norm(l):
    q = l.split(' ')
    if len(q) > 1 and q[1].isdigit(): return tuple(q[:3])
    r = []
    for x in q:
        try: r.append(float(x))
        except ValueError: r.append(x)
    return tuple(r)
c = 0
for i in range(max(len(a), len(b))):
    x = a[i] if i < len(a) else '(끝)'; y = b[i] if i < len(b) else '(끝)'
    if norm(x) != norm(y):
        if c == 0:
            for j in range(max(0, i - 3), i): print('  같음 js', a[j][:300]); print('       cs', b[j][:300])
        print('js', x[:400]); print('cs', y[:400]); c += 1
        if c >= K: break
if not c: print('같음', len(a))
