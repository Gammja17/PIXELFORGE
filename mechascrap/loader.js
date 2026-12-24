// 고도 + .NET 웹 시작 코드. 엔진 기본 셸(Engine 클래스) 대신 쓴다.
const cfg = window.GODOT_BUILD, $ = id => document.getElementById(id);
const msg = t => { $('msg').textContent = t; };
const show = t => { const b = $('boot') || document.body.appendChild(Object.assign(document.createElement('div'), { id: 'boot', innerHTML: '<div id="msg"></div>' })); b.className = 'fail'; msg(t); };
const fail = e => { console.error(e); show(e && e.plain ? e.message : '게임을 불러오지 못했어요. 인터넷 연결을 확인하고 새로고침해 주세요.\n(' + (e && e.message || e) + ')'); };
const plain = t => Object.assign(new Error(t), { plain: true });
// 이 빌드가 쓰는 wasm 기능: exnref 예외 (크롬 137, 사파리 18.4, 파이어폭스 131 부터). SIMD 는 그보다 먼저 들어왔다
const EXNREF = new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 15, 1, 13, 0, 2, 105, 31, 64, 1, 3, 0, 11, 0, 11, 26, 11]);
function check() {
  const old = '이 브라우저에서는 게임을 열 수 없어요. 브라우저나 기기를 최신 버전으로 업데이트해 주세요.\n(크롬 137, 사파리·아이폰 18.4, 파이어폭스 131 이상)';
  if (typeof WebAssembly !== 'object' || !WebAssembly.validate(EXNREF) || typeof DecompressionStream !== 'function') throw plain(old);
  const gl = document.createElement('canvas').getContext('webgl2');
  if (!gl) throw plain('이 브라우저에서는 3D 화면(WebGL2)을 쓸 수 없어요. 브라우저 설정에서 하드웨어 가속을 켜거나 다른 브라우저로 열어 주세요.');
  gl.getExtension('WEBGL_lose_context')?.loseContext(); // 시험용 화면은 바로 돌려준다 (모바일은 개수 제한이 있다)
}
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
// 아이폰은 user-scalable=no 를 무시하므로 확대 손짓을 직접 막는다
for (const e of ['gesturestart', 'gesturechange', 'dblclick']) document.addEventListener(e, x => x.preventDefault(), { passive: false });
$('canvas').addEventListener('webglcontextlost', () => { console.warn('WebGL context lost'); show('화면이 꺼졌어요. 새로고침하면 다시 할 수 있어요.'); });

async function main() {
  check();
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
  msg('준비하는 중'); await new Promise(f => setTimeout(f, 30)); // 글이 먼저 그려지게 한 박자 쉰다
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
