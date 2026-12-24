// 누락 검사: 원본 JS 의 함수, 메서드, 상수, 클래스 이름이 C# 쪽에 모두 있는지 본다.  node tools/check-names.mjs [원본 폴더]
import fs from 'node:fs'; import path from 'node:path';
const HERE = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..'), SRC = process.argv[2] || path.resolve(HERE, '../mechaforge');
const walk = (d) => fs.readdirSync(d, { withFileTypes: true }).flatMap((e) => e.isDirectory() ? walk(path.join(d, e.name)) : [path.join(d, e.name)]);
const cs = walk(path.join(HERE, 'src')).filter((f) => f.endsWith('.cs') && !f.includes('/dev/')).map((f) => fs.readFileSync(f, 'utf8')).join('\n');
const have = new Set(cs.match(/[A-Za-z_][A-Za-z0-9_]*/g));
const files = [...fs.readdirSync(path.join(SRC, 'game')).filter((f) => f.endsWith('.js')).map((f) => 'game/' + f)];
let miss = 0;
for (const f of files) {
  const raw = fs.readFileSync(path.join(SRC, f), 'utf8'), s = raw.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:'"`])\/\/.*$/gm, '$1');
  const n = new Set();
  for (const m of s.matchAll(/\bfunction\s+(\w+)/g)) n.add(m[1]);
  for (const m of s.matchAll(/\bclass\s+(\w+)/g)) n.add(m[1]);
  for (const m of s.matchAll(/^\s+(?:static |async |get |set )*(\w+)\s*\([^()]*(?:\([^()]*\)[^()]*)*\)\s*\{/gm)) if (!['constructor', 'if', 'for', 'while', 'switch', 'catch', 'function', 'return'].includes(m[1])) n.add(m[1]);
  for (const m of s.matchAll(/^(?:export )?(?:const|let)\s+(\w+)/gm)) n.add(m[1]);
  for (const m of s.matchAll(/(?:const|let)\s+(\w+)\s*=\s*(?:async\s*)?(?:\([^)]*\)|\w+)\s*=>/g)) n.add(m[1]);
  const a = [...n].filter((x) => !have.has(x) && !have.has(x[0].toUpperCase() + x.slice(1)));
  // 화면에 나오는 우리말: 이어진 낱말 덩어리마다 (주석은 위에서 지웠다)
  const t = [...new Set(s.match(/[가-힣]+(?:[ ,!?.0-9]+[가-힣]+)*[!?.…]*/g) || [])].filter((w) => !cs.includes(w));
  if (a.length || t.length) { console.log(f, a.length ? '이름: ' + a.join(' ') : '', t.length ? '\n   글: ' + t.join(' | ') : ''); miss += a.length + t.length; }
}
console.log('파일', files.length, '없는 것', miss);
