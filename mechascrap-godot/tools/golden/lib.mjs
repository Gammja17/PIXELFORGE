// 원본(JS)의 모양과 표를 한 줄씩 적어 C# 쪽(src/dev/Golden.cs)과 비교한다
//  node tools/golden/run.mjs [모듈...]  → build/golden/js/*.txt
import fs from 'node:fs';
const DIR = new URL('../../build/golden/js/', import.meta.url);
export const SRC = new URL('../../../mechaforge/', import.meta.url);
export const load = (p) => import(new URL(p, SRC));
let s = 1;
export const seed = (n) => { s = n >>> 0; };
Math.random = () => { s = (Math.imul(s, 1664525) + 1013904223) >>> 0; return s / 4294967296; };   // C# 의 SeedRandom 과 같은 식
const n6 = (v) => { const q = Math.round(v * 1e4) / 1e4; return Object.is(q, -0) ? '0' : String(q); };
// 정점 수 + 위치/법선/색의 가중합 (순서가 달라도 걸린다)
export const geo = (g) => { if (!g) return 'null'; const w = (a) => { const t = [0, 0, 0]; for (let i = 0; i < a.length; i++) t[i % 3] += a[i] * (1 + ((i / 3 | 0) % 97) / 97); return t.map(n6).join(' '); }; return `${g.vertexCount} | ${w(g.pos)} | ${w(g.nrm)} | ${w(g.col)}`; };
export const num = n6;
export function write(name, lines) { fs.mkdirSync(DIR, { recursive: true }); fs.writeFileSync(new URL(name + '.txt', DIR), Object.entries(lines).map(([k, v]) => `${k} = ${v}`).join('\n') + '\n'); console.log(name, Object.keys(lines).length); }
