#!/usr/bin/env python3
"""자리 비교: python3 tools/uicmp/cmp.py build/uicmp [보일 줄 수] [이름에 든 글자...]"""
import sys, os, collections
d = sys.argv[1]; show = int(sys.argv[2]) if len(sys.argv) > 2 else 5; pat = sys.argv[3:]
tot = bad = 0; per = []; kinds = collections.Counter()
for f in sorted(os.listdir(d + '/ref')):
    if not f.endswith('.txt') or not all(p in f for p in pat) or not os.path.exists(d + '/out/' + f): continue
    a = open(d + '/ref/' + f).read().splitlines(); b = open(d + '/out/' + f).read().splitlines(); n = 0; w = []; mx = 0
    if len(a) != len(b): w.append(f'  줄 수 {len(a)} / {len(b)}'); n += 1
    path = []
    for x, y in zip(a, b):
        nx, rx = x.rsplit(' | ', 1); ny, ry = y.rsplit(' | ', 1); dep = int(nx.split(' ', 1)[0]); path[dep:] = [nx.split(' ', 1)[1]]
        if nx != ny: w.append(f'  이름 {nx} / {ny}'); n += 1; break
        if rx == '-' or ry == '-': e = 0 if rx == ry or rx == '0 0 0 0' or ry == '0 0 0 0' else 999
        else: e = max(abs(float(p) - float(q)) for p, q in zip(rx.split(), ry.split()))
        mx = max(mx, e)
        if e > 1: n += 1; w.append(f'  {" > ".join(path[-3:])}: {rx} / {ry}'); kinds[path[-1]] += 1
    tot += len(a); bad += n; per.append((n, f[:-4], mx, w))
for n, f, mx, w in per:
    if n: print(f'{f}: {n} 개 (최대 {mx:.2f})'); print('\n'.join(w[:show]))
print(f'요소 {tot} 개 중 1px 넘게 다른 것 {bad} 개, 화면 {len(per)} 장'); print(kinds.most_common(12) if show else '')
