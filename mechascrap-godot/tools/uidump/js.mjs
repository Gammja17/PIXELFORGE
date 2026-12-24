// 화면 글(HTML) 비교, 원본 쪽: 진짜 ui.js 를 브라우저에서 시드와 시계를 고정해 돌리고, 정한 순간마다 body 의 HTML 을 남긴다
//  node tools/uidump/js.mjs [시나리오...] → build/uidump/js/<이름>.json   (C# 쪽: src/dev/UiDump.cs, 비교: tools/uidump/cmp.py, 셋을 한 번에: tools/uidump.sh)
//  SHOT=1 이면 HTML 대신 그 순간의 화면을 build/uidump/shot/{js,cs}/<시나리오>-<이름>.png 로 찍는다
import fs from 'node:fs'; import http from 'node:http'; import path from 'node:path'; import { createRequire } from 'node:module';
const require = createRequire(import.meta.url); let chromium; try { ({ chromium } = require('playwright')); } catch { ({ chromium } = require('/opt/node-tools/node_modules/playwright')); }
const HERE = path.dirname(new URL(import.meta.url).pathname), ROOT = path.resolve(HERE, '../..');
const JSROOT = [process.env.MECHAFORGE, path.resolve(ROOT, '../mechaforge')].find((p) => p && fs.existsSync(p));
const want = process.argv.slice(2), all = JSON.parse(fs.readFileSync(path.join(HERE, 'scenarios.json'), 'utf8')).filter((s) => !want.length || want.includes(s.name));
const FULL = JSON.parse(fs.readFileSync(path.join(HERE, 'full.json'), 'utf8'));
const OUT = path.join(ROOT, 'build/uidump/js'); fs.mkdirSync(OUT, { recursive: true });
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json' };
const page0 = fs.readFileSync(path.join(JSROOT, 'game/page.html'), 'utf8').replace(/<script[\s\S]*?<\/script>/g, '') + '<style>*,*::before,*::after{animation:none!important;transition:none!important}</style>';
const srv = http.createServer((q, r) => {
  const u = decodeURIComponent(q.url.split('?')[0]);
  if (u === '/game/ui.html') { r.writeHead(200, { 'content-type': 'text/html; charset=utf-8' }); return r.end('<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1,viewport-fit=cover">' + page0); }
  if (u === '/drive.js') { r.writeHead(200, { 'content-type': 'text/javascript; charset=utf-8' }); return r.end(fs.readFileSync(path.join(HERE, 'drive.js'))); }
  if (u === '/files') { r.writeHead(200, { 'content-type': 'application/json' }); return r.end(JSON.stringify(fs.readdirSync(path.join(JSROOT, 'game')).filter((q) => q.endsWith('.js') && !q.includes('-data')))); }
  const f = path.join(JSROOT, path.normalize(u));
  if (!f.startsWith(JSROOT) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': (TYPES[path.extname(f)] || 'application/octet-stream') + '; charset=utf-8' }); r.end(fs.readFileSync(f));
}).listen(0, '127.0.0.1');
await new Promise((r) => srv.on('listening', r));
const br = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist'] });
for (const sc of all) {
  if (sc.storage === 'full') sc.storage = FULL;
  sc.shot = !!process.env.SHOT; const shots = path.join(ROOT, 'build/uidump/shot/js'); if (sc.shot) fs.mkdirSync(shots, { recursive: true });
  const [w, h] = sc.size, cx = await br.newContext({ viewport: { width: w, height: h }, deviceScaleFactor: 1, hasTouch: !!sc.touch, isMobile: !!sc.touch, locale: 'ko-KR', timezoneId: 'UTC' });
  const pg = await cx.newPage(), errs = [];
  pg.on('pageerror', (e) => errs.push(String(e.stack || e)));
  await pg.goto(`http://127.0.0.1:${srv.address().port}/game/ui.html`);
  let i = 0; const out = [];
  await pg.evaluate(async (sc) => { window.D = await import('/drive.js'); await D.init(sc); }, sc);
  while (i < sc.steps.length) { const st = sc.steps[i++]; if (st[0] === 'resize') await pg.setViewportSize({ width: st[1], height: st[2] }); const r = await pg.evaluate((st) => D.step(st), st).catch((e) => ({ err: e.message })); if (r?.err) errs.push(`${JSON.stringify(st)}: ${r.err}`); else if (r && sc.shot) { out.push(r); await pg.screenshot({ path: `${shots}/${sc.name}-${r.name}.png`, animations: 'allow' }); } else if (r) out.push(r); }
  if (!sc.shot) fs.writeFileSync(path.join(OUT, sc.name + '.json'), JSON.stringify(out));
  console.log('js', sc.name, out.length, errs.length ? 'ERR ' + errs.join('\n').slice(0, 900) : ''); await cx.close();
}
await br.close(); srv.close();
