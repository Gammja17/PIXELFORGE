#!/usr/bin/env python3
"""offsetParent / offset* / client* / scrollHeight 비교: python3 tools/uicmp/off.py build/uicmp [보일 줄 수] [이름에 든 글자...]"""
import sys, os, collections
d = sys.argv[1]; show = int(sys.argv[2]) if len(sys.argv) > 2 else 20; pat = sys.argv[3:]; tot = par = num = 0; w = []; col = collections.Counter()
N = ['left', 'top', 'width', 'height', 'clientW', 'clientH', 'scrollH']
for f in sorted(os.listdir(d + '/ref')):
    if not f.endswith('.off') or not all(p in f for p in pat) or not os.path.exists(d + '/out/' + f): continue
    a, b = ([[' '.join(y.split()) for y in x.split(' | ')] for x in open(f'{d}/{k}/{f}').read().splitlines()] for k in ('ref', 'out'))
    if [x[0] for x in a] != [x[0] for x in b]: w.append(f'{f}: 요소 목록이 다르다 {len(a)} / {len(b)}')
    for x, y in zip(a, b):
        if x[0] != y[0]: break
        tot += 1
        if x[1] != y[1]: par += 1; w.append(f'{f} {x[0]}: offsetParent {x[1]} / {y[1]}')
        e = [n for n, p, q in zip(N, x[2:], y[2:]) if abs(float(p) - float(q)) > 1]
        if e: num += 1; col.update(e); w.append(f'{f} {x[0]}: {e} {x[2:]} / {y[2:]}')
print('\n'.join(w[:show])); print(f'요소 {tot} 개: offsetParent 다름 {par}, 값이 1 넘게 다름 {num} {dict(col)}')
