// 흐름 비교(원본 쪽): 원본 JS 게임을 창 없는 브라우저에서 시드 고정으로 돌리고 N프레임마다 상태 한 줄을 남긴다
//  node tools/sim/js.mjs [시나리오 이름 일부...] [trace=이름] → build/sim/js/<이름>.txt   (C# 쪽: src/dev/Sim.cs, 비교: tools/sim/cmp.py)
//  - Math.random = tools/golden/lib.mjs 의 식, performance.now/setTimeout = 가짜 시계, dt 1/60 고정, 그리기는 카메라/월드 행렬 갱신만
//  - sin, pow 등은 브라우저와 .NET 의 끝자리가 달라서 양쪽 다 float 로 깎는다 (C# 의 Math.coarse)
//  - trace=a:b  프레임 a~b 의 난수 호출마다 값과 부른 곳을 <이름>.trace 에
import fs from 'node:fs'; import http from 'node:http'; import path from 'node:path'; import { createRequire } from 'node:module';
const require = createRequire(import.meta.url), { chromium } = require('playwright');
const HERE = path.dirname(new URL(import.meta.url).pathname), ROOT = path.resolve(HERE, '../..'), SRC = path.resolve(ROOT, '../mechaforge').replace(/\/$/, '');
const JSROOT = fs.existsSync(SRC) ? SRC : process.env.MECHAFORGE;
const args = process.argv.slice(2), trace = args.find((a) => a.startsWith('trace='))?.slice(6), want = args.filter((a) => !a.includes('='));
const all = JSON.parse(fs.readFileSync(path.join(HERE, 'scenarios.json'), 'utf8')).filter((s) => !want.length || want.some((w) => (w.endsWith('$') ? s.name === w.slice(0, -1) : s.name.includes(w))));
const OUT = path.join(ROOT, 'build/sim/js'); fs.mkdirSync(OUT, { recursive: true });
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json' };
const page0 = fs.readFileSync(path.join(JSROOT, 'game/page.html'), 'utf8').replace(/<script[\s\S]*?<\/script>/g, '');
const srv = http.createServer((q, r) => {
  const u = decodeURIComponent(q.url.split('?')[0]);
  if (u === '/game/sim.html') { r.writeHead(200, { 'content-type': 'text/html; charset=utf-8' }); return r.end('<!doctype html><meta charset=utf-8>' + page0); }
  if (u === '/drive.js') { r.writeHead(200, { 'content-type': 'text/javascript; charset=utf-8' }); return r.end(fs.readFileSync(path.join(HERE, 'drive.js'))); }
  const f = path.join(JSROOT, path.normalize(u));
  if (!f.startsWith(JSROOT) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': (TYPES[path.extname(f)] || 'application/octet-stream') + '; charset=utf-8' }); r.end(/^\/game\/(?!.*-data)/.test(u) && u.endsWith('.js') ? pows(fs.readFileSync(f, 'utf8')) : fs.readFileSync(f));
}).listen(0, '127.0.0.1');
await new Promise((r) => srv.on('listening', r));
// (식) ** n → __p((식), n): 브라우저의 ** 2 는 x * x 와 끝자리가 다를 수 있다
function pows(t) {
  for (let i; (i = t.search(/\) \*\* [0-9]/)) >= 0;) { let d = 0, j = i; for (; j >= 0; j--) { if (t[j] === ')') d++; else if (t[j] === '(' && --d === 0) break; } while (/[\w.$]/.test(t[j - 1])) j--; t = `${t.slice(0, j)}__p(${t.slice(j, i + 1)}, ${t[i + 5]})${t.slice(i + 6)}`; }
  return t;
}
const base = `http://127.0.0.1:${srv.address().port}`;
const exe = process.env.CHROME; // 없으면 playwright 기본
const br = await chromium.launch({ ...(exe ? { executablePath: exe } : {}), args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist'] });
async function run(sc) {
  const [w, h] = sc.size || [1280, 720];
  const cx = await br.newContext({ viewport: { width: w, height: h }, deviceScaleFactor: 1, hasTouch: !!sc.touch, isMobile: !!sc.touch });
  const pg = await cx.newPage(); const errs = [];
  pg.on('pageerror', (e) => errs.push(String(e.stack || e))); pg.on('console', (m) => { if (m.type() === 'error') errs.push(m.text()); });
  await pg.goto(`${base}/game/sim.html`);
  const t0 = Date.now();
  const r = await pg.evaluate(async ([sc, trace]) => { const m = await import('/drive.js'); return m.run(sc, trace); }, [sc, trace]).catch((e) => ({ lines: ['ERR ' + e.message], trace: [] }));
  fs.writeFileSync(path.join(OUT, sc.name + '.txt'), [...r.lines, ...errs.map((e) => 'ERR ' + e.replace(/\n/g, ' | '))].join('\n') + '\n');
  if (trace) fs.writeFileSync(path.join(OUT, sc.name + '.trace'), r.trace.join('\n') + '\n');
  console.log('js', sc.name, r.lines.length, 'lines', ((Date.now() - t0) / 1000).toFixed(1) + 's', errs.length ? 'ERR ' + errs[0].slice(0, 300) : '');
  await cx.close();
}
const q = [...all]; await Promise.all(Array.from({ length: Math.min(+process.env.JOBS || 3, q.length) }, async () => { while (q.length) await run(q.shift()); }));
await br.close(); srv.close();
