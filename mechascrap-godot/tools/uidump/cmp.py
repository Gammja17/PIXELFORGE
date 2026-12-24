#!/usr/bin/env python3
# 화면 글 비교: build/uidump/js 와 cs. 태그, 클래스, 속성, 글은 그대로, 꾸미기(style)의 숫자는 오차 허용 (px 1.5, 그 밖 0.02)
#  python3 tools/uidump/cmp.py [시나리오...] [-v]
import sys, os, re, json, glob
from html.parser import HTMLParser
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../build/uidump'); V = '-v' in sys.argv; want = [a for a in sys.argv[1:] if a != '-v']
VOID = {'img', 'input', 'br', 'rect', 'path'} - {'rect', 'path'}
NUM = re.compile(r'-?\d+\.?\d*(?:e-?\d+)?')
def style(s):
    r = {}
    for q in re.split(r';(?![^(]*\))', s or ''):
        if ':' not in q: continue
        k, v = q.split(':', 1); k = k.strip(); v = re.sub(r'\s+', ' ', v.strip()).replace('"', "'"); r[k] = re.sub(r'\s*,\s*', ',', v)
    return r
class P(HTMLParser):
    def __init__(s): super().__init__(convert_charrefs=True); s.o = []; s.st = []; s.skip = 0
    def handle_starttag(s, t, a):
        if t in ('style', 'script'): s.skip += 1; return
        a = dict(a); i = a.pop('id', ''); c = ' '.join((a.pop('class', None) or '').split()); st = style(a.pop('style', ''));
        if t == 'canvas': a.pop('width', None); a.pop('height', None)
        path = '/'.join(s.st[-3:]); lab = t + ('#' + i if i else '')
        s.o.append((path + '/' + lab, 'el', c, tuple(sorted((k, v or '') for k, v in a.items())), st))
        if t not in VOID: s.st.append(lab + ('.' + c.split()[0] if c and not i else ''))
    def handle_startendtag(s, t, a): s.handle_starttag(t, a); (t not in VOID and s.st.pop())
    def handle_endtag(s, t):
        if t in ('style', 'script'): s.skip -= 1; return
        if t not in VOID and s.st: s.st.pop()
    def handle_data(s, d):
        d = re.sub(r'\s+', ' ', d).strip()
        if d and not s.skip: s.o.append(('/'.join(s.st[-3:]), 'tx', d, (), {}))
def parse(h): p = P(); p.feed(h); return p.o
def same(a, b):
    if a == b: return True
    try: return abs(float(a) - float(b)) <= 1e-9 * max(1, abs(float(a)))
    except (ValueError, TypeError): return False
def deep(v): # 저장: [키, JSON 글] 짝을 풀어 놓는다
    r = {}
    for k, q in v:
        try: r[k] = json.loads(q)
        except ValueError: r[k] = q
    return r
def jdiff(a, b, p=''):
    if isinstance(a, dict) and isinstance(b, dict): return [d for k in sorted(set(a) | set(b)) for d in ([f'{p}.{k}: {json.dumps(a.get(k, "없음"), ensure_ascii=False)[:120]} | {json.dumps(b.get(k, "없음"), ensure_ascii=False)[:120]}'] if (k in a) != (k in b) else jdiff(a[k], b[k], f'{p}.{k}'))]
    if isinstance(a, list) and isinstance(b, list): # 안 준 인수: 원본은 칸이 없고 이쪽은 null
        a, b = a[:], b[:]
        while a and a[-1] is None: a.pop()
        while b and b[-1] is None: b.pop()
    if isinstance(a, list) and isinstance(b, list) and len(a) == len(b): return [d for i in range(len(a)) for d in jdiff(a[i], b[i], f'{p}[{i}]')]
    if a == b or type(a) in (int, float) and type(b) in (int, float) and (abs(a - b) <= 1e-6 * max(1, abs(a)) or a > 1.7e12 and b > 1.7e12): return [] # 시각(ms)은 빼고
    return [f'{p}: {json.dumps(a, ensure_ascii=False)[:160]} | {json.dumps(b, ensure_ascii=False)[:160]}']
worst = [0, '']
def near(a, b, px=1.5):
    if a == b: return True
    if NUM.sub('#', a) != NUM.sub('#', b): return False
    for m, n in zip(NUM.finditer(a), NUM.finditer(b)):
        u, v = float(m[0]), float(n[0]); d = abs(u - v); tol = px if a[m.end():m.end() + 2] == 'px' else 0.02
        if d > tol: return False
        if d > worst[0]: worst[:] = [d, a + ' / ' + b]
    return True
def attr(a, b): # 그림 이름은 별명이 여럿일 수 있다
    a, b = dict(a), dict(b); u, v = a.pop('src', ''), b.pop('src', ''); return a == b and (u == v or u.startswith('pix:') and v[4:] in u[4:].split('|'))
def stdiff(a, b): return [f'{k}: {a.get(k)} | {b.get(k)}' for k in sorted(set(a) | set(b)) if a.get(k) is None or b.get(k) is None or not near(a[k], b[k])]
tot = bad = 0
for f in sorted(glob.glob(R + '/js/*.json')):
    n = os.path.basename(f)[:-5]
    if want and n not in want: continue
    try: A, B = json.load(open(f)), json.load(open(f'{R}/cs/{n}.json'))
    except Exception as e: print('없음', n, e); bad += 1; continue
    B = {q['name']: q for q in B}; ok = 0
    for a in A:
        tot += 1; b = B.get(a['name']); D = []
        if not b: D.append('빠짐')
        else:
            x, y = parse(a['html']), parse(b['html'])
            if [q[:2] for q in x] != [q[:2] for q in y]:
                import difflib
                fx, fy = [f'{q[0]} {q[1]} {q[2]}' for q in x], [f'{q[0]} {q[1]} {q[2]}' for q in y]
                D += ['구조 ' + l for l in difflib.unified_diff(fx, fy, lineterm='', n=0) if l[0] in '+-' and l[:3] not in ('+++', '---')]
            else:
                for p, q in zip(x, y):
                    if p[2] != q[2]: D.append(f'{p[0]} {"글" if p[1] == "tx" else "class"}: {p[2]!r} | {q[2]!r}')
                    if p[3] != q[3] and not attr(p[3], q[3]): D.append(f'{p[0]} 속성: {[k for k in p[3] if k not in q[3]]} | {[k for k in q[3] if k not in p[3]]}')
                    D += [f'{p[0]} style {d}' for d in stdiff(p[4], q[4])]
            for k in ('root', 'active', 'value', 'game', 'store'):
                if a[k] == b[k]: continue
                if k == 'active' and (a[k] or '').strip() == (b[k] or '').strip(): continue
                if k == 'game' and [same(u, v) for u, v in zip(a[k].split(), b[k].split())].count(False) == 0 and len(a[k].split()) == len(b[k].split()): continue
                if k == 'store': D += [f'store {d}' for d in jdiff(deep(json.loads(a[k])), deep(json.loads(b[k])))[:5]]; continue
                if k == 'root' and a[k].split(' | ')[0].split() == b[k].split(' | ')[0].split() and not stdiff(style(a[k].split(' | ')[1]), style(b[k].split(' | ')[1])): continue
                D.append(f'{k}: {a[k]} | {b[k]}')
            sa, sb = json.loads(a['scroll']), json.loads(b['scroll'])
            for k in sa:
                if abs(sa[k] - sb[k]) > 1.5: D.append(f'scroll {k}: {sa[k]} | {sb[k]}')
        if D: bad += 1; print(f'  다름 {n}.{a["name"]}: {len(D)}'); [print('     ', d[:420]) for d in (D if V else D[:6])]
        else: ok += 1
    print(f'{n}: {ok}/{len(A)} 같음')
print(f'총 {tot}, 문제 {bad}, 허용한 숫자 차이 최대 {worst[0]:.3f} ({worst[1][:120]})'); sys.exit(bad > 0)
