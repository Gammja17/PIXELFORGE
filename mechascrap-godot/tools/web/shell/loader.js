// 고도 + .NET 웹 시작 코드. 엔진 기본 셸(Engine 클래스) 대신 쓴다.
const cfg = window.GODOT_BUILD, $ = id => document.getElementById(id);
const msg = t => { $('msg').textContent = t; };
const fail = e => { console.error(e); msg('실행하지 못했어요\n' + (e && e.message || e)); };
const v = '?v=' + cfg.ver, base = new URL('.', import.meta.url);

// 받은 바이트 / 전체 바이트 (cfg.sizes: 파일 이름 → 풀린 크기)
const total = Object.values(cfg.sizes).reduce((a, b) => a + b, 0); let loaded = 0;
const tick = n => { loaded += n; $('fill').style.width = Math.min(100, loaded / total * 100).toFixed(1) + '%'; };
async function get(url, name, type) {
  let r;
  for (let i = 0; ; i++) {
    try { r = await fetch(url + (cfg.gz.includes(name) ? '.gz' : '') + v); if (r.ok) break; throw new Error(name + ' ' + r.status); }
    catch (e) { if (i >= 3) throw e; await new Promise(f => setTimeout(f, 800 * (i + 1))); }
  }
  let body = r.body;
  if (cfg.gz.includes(name)) body = body.pipeThrough(new DecompressionStream('gzip'));
  body = body.pipeThrough(new TransformStream({ transform(c, k) { tick(c.byteLength); k.enqueue(c); } }));
  return new Response(body, { headers: { 'content-type': type } });
}

// 화면이 숨으면 고도 루프(requestAnimationFrame)는 저절로 멈추지만 소리는 계속 나므로 같이 재우고, 돌아오면 깨운다.
// 게임에는 캔버스 blur/focus 로 알린다 (NotificationWMWindowFocusOut / In).
const ctxs = [];
for (const k of ['AudioContext', 'webkitAudioContext']) { const C = window[k]; if (C) window[k] = class extends C { constructor(...a) { super(...a); ctxs.push(this); } }; }
document.addEventListener('visibilitychange', () => {
  const hide = document.hidden; $('canvas').dispatchEvent(new Event(hide ? 'blur' : 'focus'));
  for (const c of ctxs) if (c.state !== 'closed') (hide ? c.suspend() : c.resume()).catch(() => {});
});
// 첫 손짓에서 소리 잠금 풀기 (iOS 는 touchend/click 안에서만 된다)
for (const e of ['pointerup', 'touchend', 'click', 'keydown']) addEventListener(e, () => { for (const c of ctxs) if (c.state === 'suspended' || c.state === 'interrupted') c.resume().catch(() => {}); }, { capture: true, passive: true });
addEventListener('contextmenu', e => e.preventDefault());

async function main() {
  if (!document.createElement('canvas').getContext('webgl2')) throw new Error('이 브라우저는 WebGL2를 지원하지 않아요');
  if (typeof WebAssembly !== 'object') throw new Error('WebAssembly 미지원 브라우저');
  performance.mark('g0');
  const pck = get(new URL('game.pck', base), 'game.pck', 'application/octet-stream').then(r => r.arrayBuffer());
  const { dotnet } = await import('./_framework/dotnet.js' + v);
  const canvas = $('canvas');
  const args = ['--main-pack', 'game.pck', ...cfg.args];
  const q = new URLSearchParams(location.search).getAll('arg'); if (q.length) args.push('--', ...q);
  const { getAssemblyExports, getConfig, runMain, Module } = await dotnet
    .withModuleConfig({
      canvas, thisProgram: 'game', noExitRuntime: false,
      print: (...a) => console.log(...a), printErr: (...a) => console.error(...a),
      locateFile: p => new URL(p.replace(/^godot\./, ''), base).href,
    })
    .withResourceLoader((type, name, uri) => {
      if (type === 'dotnetjs' || type === 'js-module-dotnet' || name.endsWith('.js')) return new URL('_framework/' + name + v, base).href;
      return get(new URL('_framework/' + name, base), name, name.endsWith('.wasm') ? 'application/wasm' : 'application/octet-stream');
    })
    .create();
  const exp = await getAssemblyExports(getConfig().mainAssemblyName);
  await runMain();
  performance.mark('g1');
  await Module.initFS(['/userfs']);
  Module.initConfig({
    pid: 0, canvas, canvasResizePolicy: 2, locale: (navigator.language || 'ko').replace('-', '_'), virtualKeyboard: false,
    godotPoolSize: 0, focusCanvas: true, debugPort: null, onExecute: null, onTerminatePID: null, onExit: c => console.log('exit', c),
  });
  Module.copyToFS('game.pck', await pck);
  window.GODOT_MODULE = Module;
  const rc = exp.LibGodot.Entry.WebMain(args);
  if (rc) throw new Error('engine start ' + rc);
  performance.mark('g2');
  const t = n => performance.getEntriesByName(n)[0].startTime | 0;
  window.GODOT_TIMES = { downloaded: t('g1'), started: t('g2') };
  $('boot').classList.add('off'); setTimeout(() => $('boot').remove(), 400); canvas.focus();
}
main().catch(fail);
