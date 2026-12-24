#!/usr/bin/env python3
"""흐름 비교: build/sim/{js,cs}/<이름>.txt 에서 처음 어긋난 프레임을 찾는다.
  python3 tools/sim/cmp.py [이름 일부...] [-v]
  exact = 상태 줄이 끝까지 똑같음 / near = 숫자가 조금(좌표 0.05, 합계 1%) 다르지만 난수와 개수는 같음 / DIFF = 난수나 개수가 어긋남"""
import json, os, re, sys
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
want = [a for a in sys.argv[1:] if a[0] != '-']; V = '-v' in sys.argv
def load(d, n):
    try: return open(f'{R}/build/sim/{d}/{n}.txt', encoding='utf8').read().split('\n')[:-1]
    except FileNotFoundError: return None
def hard(l):  # 난수, 개수: 글자 그대로 같아야 하는 것
    m = re.match(r'(\d+) (\S+) (\S+) \| rng (\d+ \d+) .* lv (\d+) chips (\d+) \| en (\d+) .* pend (\d+) \| sh (\d+) \S+ es (\d+) \S+ \| gems (\d+) \S+ items (\d+) parts (\d+) \| fx (\d+) \| kills (\d+)', l)
    return m.groups() if m else l
def frame(l): m = re.match(r'#? ?(\d+)', l); return int(m.group(1)) if m else -1
tot = {}
for s in json.load(open(f'{R}/tools/sim/scenarios.json')):
    n = s['name']
    if want and not any((n == q[:-1]) if q.endswith('$') else q in n for q in want): continue
    a, b = load('js', n), load('cs', n)
    if a is None or b is None: print(f'{n:16} -- 없음 {"js" if a is None else ""} {"cs" if b is None else ""}'); tot['none'] = tot.get('none', 0) + 1; continue
    soft = None; bad = None
    for i in range(max(len(a), len(b))):
        x = a[i] if i < len(a) else '(끝)'; y = b[i] if i < len(b) else '(끝)'
        if x == y: continue
        if soft is None: soft = i
        if hard(x) != hard(y): bad = i; break
    err = next((l for l in a + b if l.startswith('ERR')), None)
    last = max([frame(l) for l in a if l[0].isdigit()] or [0])
    k = 'exact' if soft is None else 'near' if bad is None else 'DIFF'
    tot[k] = tot.get(k, 0) + 1
    f = lambda i, L: frame(L[i]) if i is not None and i < len(L) else -1
    rooms = sum(' room ' in l for l in a)
    print(f'{n:16} {k:5} {last/60:6.1f}s 방 {rooms:2}' + ('' if soft is None else f'  처음 차이 {f(soft, a)/60:.1f}s (f{f(soft, a)})') + ('' if bad is None else f'  어긋남 {f(bad, a)/60:.1f}s (f{f(bad, a)})') + (f'  {err[:160]}' if err else ''))
    if (V or want) and soft is not None:
        for i in ([soft] if bad in (None, soft) else [soft, bad]):
            print('   js', a[i] if i < len(a) else '(끝)'); print('   cs', b[i] if i < len(b) else '(끝)')
print(tot)
