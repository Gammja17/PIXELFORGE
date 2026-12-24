// 기준 그림: 진짜 Chromium 에 page.html 을 (스크립트 없이) 띄우고 장면마다 모든 요소의 자리와 화면을 남긴다
//  node tools/uicmp/ref.mjs <원본 mechaforge 폴더> <출력 폴더> [화면...] [장면...]
import { createRequire } from 'module'; import fs from 'fs'; import path from 'path';
import { scenes, views } from './scenes.mjs';
const { chromium } = createRequire(import.meta.url)('playwright');
const [src, out, ...only] = process.argv.slice(2), AT = +(process.env.AT || 0); /* AT=밀리초: 애니메이션 도중 모습 */ fs.mkdirSync(out + '/tex', { recursive: true });
const html = fs.readFileSync(src + '/game/page.html', 'utf8'), font = fs.readFileSync(src + '/assets/fonts/Galmuri11-Bold.woff2').toString('base64');
fs.writeFileSync(out + '/scenes.json', JSON.stringify({ scenes, views }));
const icons = fs.readFileSync(src + '/game/icons.js', 'utf8').replace(/import .*\n/, '').replace(/export /g, '');
const names = new Set(); JSON.stringify(scenes).replace(/tex:([A-Za-z0-9가-힣_]+)/g, (m, n) => names.add(n));
const b1 = await chromium.launch(), b2 = await chromium.launch({ ignoreDefaultArgs: ['--hide-scrollbars'] });
// 그림 만들기
const p0 = await b1.newPage(); await p0.setContent('<body></body>');
const tex = await p0.evaluate(`(() => { ${icons}; const o = {};
  for (const n of ${JSON.stringify([...names])}) { const m = n.match(/^(.*)_(\\d+)$/);
    if (m[1].startsWith('th_')) { const c = document.createElement('canvas'), s = c.width = c.height = +m[2], x = c.getContext('2d'); let h = 7; for (const q of n) h = (h * 31 + q.charCodeAt(0)) >>> 0; const d = 22, k = s / d;
      for (let i = 0; i < 26; i++) { h = (h * 1664525 + 1013904223) >>> 0; x.fillStyle = 'hsl(' + (h % 360) + ' 45% ' + (35 + h % 40) + '%)'; const a = 3 + (h >>> 8) % 13, b = 3 + (h >>> 14) % 13; const w = 2 + (h >>> 20) % 5, g = 2 + (h >>> 24) % 5; x.fillRect(Math.round(a * k), Math.round(b * k), Math.round(w * k), Math.round(g * k)); } o[n] = c.toDataURL(); }
    else o[n] = pixURL(m[1], +m[2]); }
  return o; })()`);
for (const n in tex) fs.writeFileSync(`${out}/tex/${n}.png`, Buffer.from(tex[n].split(',')[1], 'base64'));
for (const [vn, w, h, dpr, coarse] of views) {
  if (only.some((q) => views.some((v) => v[0] === q)) && !only.includes(vn)) continue;
  const cx = await (coarse ? b1 : b2).newContext({ viewport: { width: w, height: h }, deviceScaleFactor: dpr, hasTouch: !!coarse, isMobile: !!coarse });
  for (const sn in scenes) {
    if (only.some((q) => scenes[q]) && !only.includes(sn)) continue;
    const p = await cx.newPage();
    await p.setContent(`<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>@font-face{font-family:Galmuri;src:url(data:font/woff2;base64,${font});font-weight:100 900}</style></head><body>${html}</body></html>`);
    await p.evaluate(() => document.fonts.load('12px Galmuri', '가a'));
    const dump = await p.evaluate(async ({ ops, tex, coarse, AT }) => {
      const W = innerWidth, H = innerHeight, s = Math.min(W / 800, H / 450), R = document.documentElement, cl = R.classList;
      const uiz = Math.round(Math.min(1.8, s <= 1 ? 1 : 1 + (s - 1) * 0.55) * 10) / 10, lw = W / uiz, lh = H / uiz;
      R.style.setProperty('--uiz', uiz); R.style.setProperty('--hz', Math.max(1, Math.round(uiz * 0.8 * 10) / 10));
      cl.toggle('ui-short', lh <= 520); cl.toggle('ui-vshort', lh <= 410); cl.toggle('ui-narrow', lw <= 760); cl.toggle('ui-tiny', lw <= 520); cl.toggle('ui-portrait', H > W); cl.toggle('ui-touch', !!coarse);
      const st = document.createElement('style'); st.textContent = '#view{background:#35506a}'; document.head.append(st); // 배경을 정해 둔다
      const X = (v) => v.replace(/tex:([A-Za-z0-9가-힣_]+)/g, (m, n) => tex[n]).replace(/UIZ/g, uiz);
      const $ = (q) => q === 'body' ? document.body : /^[#.]/.test(q) ? document.querySelector(q) : document.getElementById(q);
      for (const [op, id, a, b] of ops) {
        if (op === 'body') { document.body.insertAdjacentHTML('beforeend', X(id)); continue; }
        const el = $(id); if (!el) throw new Error('없는 요소 ' + id);
        if (op === 'show') el.hidden = false; else if (op === 'hide') el.hidden = true; else if (op === 'touch') el.hidden = !coarse; else if (op === 'mouse') el.hidden = !!coarse;
        else if (op === 'cls') el.classList.toggle(a.slice(1), a[0] === '+'); else if (op === 'html') el.innerHTML = X(a); else if (op === 'text') el.textContent = a; else if (op === 'last') el.lastChild.textContent = a;
        else if (op === 'attr') el.setAttribute(a, X(b)); else if (op === 'style') el.style.setProperty(a, b); else if (op === 'prepend') el.insertAdjacentHTML('afterbegin', X(a)); else if (op === 'before') el.insertAdjacentHTML('beforebegin', X(a)); else if (op === 'scroll') el.scrollTop = a;
        else throw new Error(op);
      }
      await Promise.all([...document.images].filter((q) => q.src).map((q) => q.decode()));
      for (const [op, id, a] of ops) if (op === 'scroll') $(id).scrollTop = a;
      for (const a of document.getAnimations()) { const t = a.effect.getComputedTiming(); if (AT) { a.pause(); a.currentTime = AT; } else if (t.endTime === Infinity) { a.pause(); a.currentTime = 0; } else a.finish(); }
      const o = [];
      const f = (r) => [r.left, r.top, r.width, r.height].map((v) => Math.round(v * 100) / 100).join(' ');
      const name = (el) => el.tagName.toLowerCase() + (el.id ? '#' + el.id : '') + (typeof el.className === 'string' && el.className ? '.' + el.className.trim().replace(/\s+/g, '.') : '');
      const walk = (el, d) => { if (['STYLE', 'SCRIPT', 'META', 'TITLE', 'LINK'].includes(el.tagName) || el.closest('svg') && el.tagName !== 'svg') return;
        const vis = el.getClientRects().length > 0; o.push(`${d} ${name(el)} | ${vis ? f(el.getBoundingClientRect()) : '-'}`); if (!vis && getComputedStyle(el).display !== 'contents') return;
        for (const c of el.childNodes) if (c.nodeType === 1) walk(c, d + 1); else if (c.nodeType === 3 && c.data.trim()) { const r = document.createRange(); r.selectNodeContents(c); if (r.getClientRects().length) o.push(`${d + 1} "${c.data.trim().slice(0, 24).replace(/\s+/g, ' ')}" | ${f(r.getBoundingClientRect())}`); } };
      walk(document.body, 0);
      return o.join('\n') + '\n';
    }, { ops: scenes[sn], tex, coarse, AT });
    fs.writeFileSync(`${out}/${vn}.${sn}${AT ? '@' + AT : ''}.off`, await p.evaluate(() => { const n = (e) => !e ? 'null' : e.tagName.toLowerCase() + (e.id ? '#' + e.id : ''); return [...document.body.querySelectorAll('*')].filter((e) => !e.closest('svg') && !['STYLE','SCRIPT','META','TITLE','LINK'].includes(e.tagName) && e.getClientRects().length).map((e) => [n(e) + '.' + e.className, n(e.offsetParent), e.offsetLeft, e.offsetTop, e.offsetWidth, e.offsetHeight, e.clientWidth, e.clientHeight, e.scrollHeight].join(' | ')).join('\n'); }));
    await p.screenshot({ path: `${out}/${vn}.${sn}${AT ? '@' + AT : ''}.png`, scale: 'device' }); fs.writeFileSync(`${out}/${vn}.${sn}${AT ? '@' + AT : ''}.txt`, dump);
    await p.close();
  }
  await cx.close(); console.log(vn);
}
await b1.close(); await b2.close();
