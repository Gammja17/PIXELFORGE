// src/dev/UiCtxTest.cs 와 같은 그림을 진짜 canvas 로: node tools/uicmp/ctx.mjs <원본 mechaforge 폴더> 출력.png
import { createRequire } from 'module'; import fs from 'fs';
const { chromium } = createRequire(import.meta.url)('playwright'); const [src, out] = process.argv.slice(2);
const font = fs.readFileSync(src + '/assets/fonts/Galmuri11-Bold.woff2').toString('base64'), b = await chromium.launch(), p = await b.newPage({ viewport: { width: 600, height: 400 } });
await p.setContent(`<style>@font-face{font-family:Galmuri;src:url(data:font/woff2;base64,${font})}body{margin:0;background:#35506a}canvas{display:block}</style><canvas id=c width=600 height=400></canvas>`);
await p.evaluate(async () => {
  await document.fonts.load('12px Galmuri', '가a'); const c = document.getElementById('c').getContext('2d');
  c.clearRect(0, 0, 600, 400); let y = 10; for (const px of [12, 24, 15, 36]) { let x = 10; for (const b of ['top', 'middle', 'bottom', 'alphabetic']) { c.font = `${px}px Galmuri, sans-serif`; c.textBaseline = b; c.fillStyle = '#c33'; c.fillRect(x, y + 20, 120, 1); c.fillStyle = '#fff'; c.fillText('가AV 17.', x, y + 20); x += 145; } y += 50; }
  c.textAlign = 'center'; c.textBaseline = 'bottom'; c.font = '24px Galmuri, sans-serif'; c.fillStyle = '#ffd86a'; c.fillText('고철 71', 100, 260); c.textAlign = 'right'; c.fillText('고철 71', 250, 260);
  c.fillStyle = 'rgba(255, 0, 0, .5)'; c.beginPath(); c.arc(320, 250, 30, 0, 7); c.fill(); c.strokeStyle = '#fff'; c.lineWidth = 3; c.setLineDash([8, 6]); c.beginPath(); c.moveTo(380, 230); c.lineTo(560, 270); c.stroke(); c.setLineDash([]); c.beginPath(); c.arc(420, 330, 30, 0, 4); c.stroke();
  c.globalAlpha = 0.5; c.fillRect(20, 300, 60, 40); c.globalAlpha = 1; c.strokeRect(100, 300, 60, 40); c.save(); c.translate(250, 330); c.rotate(0.4); c.scale(1.5, 1); c.fillRect(-20, -10, 40, 20); c.restore(); c.fillRect(300, 320, 10, 10);
});
await p.screenshot({ path: out }); await b.close();
