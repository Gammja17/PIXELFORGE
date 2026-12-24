// 화면 글 비교: 브라우저 안에서 도는 쪽. step 의 갈래는 src/dev/UiDump.cs 와 한 줄씩 짝이다 (한쪽만 고치지 말 것)
const DT = 1 / 60, M = Math, imul = M.imul, fr = M.fround;
let s = 777, calls = 0;
Math.random = () => { s = (imul(s, 1664525) + 1013904223) >>> 0; calls++; return s / 4294967296; };
for (const k of ['sin', 'cos', 'tan', 'asin', 'acos', 'atan', 'atan2', 'cbrt', 'exp', 'log', 'log2', 'log10', 'pow']) { const f = M[k]; Math[k] = (a, b) => fr(f(a, b)); }
Math.hypot = (a, b = 0, c = 0) => fr(M.sqrt(a * a + b * b + c * c));
// sort(() => Math.random() - 0.5) 는 정렬 방법에 따라 난수를 뽑는 횟수가 다르다. 크롬 159 부터 짧은 배열의 방법이 바뀌었으므로, C# 쪽이 옮긴 예전 V8 방법(이어진 구간 + 이진 삽입)으로 맞춘다
const sort0 = Array.prototype.sort;
Array.prototype.sort = function (cmp) {
  const a = this, n = a.length; if (!cmp || n > 32) return sort0.call(a, cmp); if (n < 2) return a;
  let run = 2; const desc = cmp(a[1], a[0]) < 0;
  for (let i = 2; i < n; i++) { if (cmp(a[i], a[i - 1]) < 0 !== desc) break; run++; }
  if (desc) for (let i = 0, j = run - 1; i < j; i++, j--) [a[i], a[j]] = [a[j], a[i]];
  for (let q = run; q < n; q++) { let l = 0, r = q; const v = a[q]; while (l < r) { const m = l + ((r - l) >> 1); if (cmp(v, a[m]) < 0) r = m; else l = m + 1; } for (let k = q; k > l; k--) a[k] = a[k - 1]; a[l] = v; }
  return a;
};
let vt = 10000, tid = 0; const timers = [];
performance.now = () => vt;
window.setTimeout = (fn, ms = 0) => { timers.push({ id: ++tid, at: vt + (+ms || 0), fn, every: 0 }); return tid; };
window.setInterval = (fn, ms) => { timers.push({ id: ++tid, at: vt + ms, fn, every: ms }); return tid; };
window.clearTimeout = window.clearInterval = (id) => { const i = timers.findIndex((t) => t.id === id); if (i >= 0) timers.splice(i, 1); };
window.requestAnimationFrame = () => 0; // 프레임은 여기서 직접 넘긴다
Element.prototype.setPointerCapture = () => {};
function runTimers() { for (const q of timers.filter((q) => q.at <= vt).sort((a, b) => a.at - b.at || a.id - b.id)) { if (!timers.includes(q)) continue; if (q.every > 0) q.at = vt + q.every; else timers.splice(timers.indexOf(q), 1); q.fn(); } }
let g, god = false, SHOT = false, last = null, real = null; const urls = new Map();
export async function init(sc) {
  localStorage.clear(); for (const k in sc.storage) localStorage.setItem(k, sc.storage[k]);
  const I = await import('/game/icons.js');
  SHOT = sc.shot; if (!SHOT) { I.Thumbs.prototype.get = (key) => 'thumb:' + key; I.Thumbs.prototype.render = () => 'thumb:render'; }
  await import('/game/ui.js'); await document.fonts.load('12px Galmuri'); await document.fonts.ready;
  g = window.game; if (!g) throw new Error('game 없음');
  real = g.engine.renderer.render.bind(g.engine.renderer);
  g.engine.renderer.render = (...a) => { const [scene, cam, cw, ch, scale] = a; if (SHOT && scene !== g.engine.scene) return real(...a); last = a; cam.update(M.ceil(cw / scale) + 2, M.ceil(ch / scale) + 2, ch / scale); scene.updateWorld(); };
  g.sfx.play = g.sfx.music = g.sfx.loop = () => {};
  // 그림 주소 → 이름. 같은 그림을 쓰는 이름이 여럿이면 모두 (cmp.py 가 하나라도 맞으면 같다고 본다)
  const names = new Set(); for (const f of (await (await fetch('/files')).json())) for (const m of (await (await fetch('/game/' + f)).text()).matchAll(/[A-Za-z_][A-Za-z0-9_]*/g)) if (m[0].length < 16 && !(m[0] in {})) names.add(m[0]);
  const part = [1, 2, 3, 4, 5, 6].map((u) => I.pixURL('part', u));
  for (const n of names) for (let u = 1; u <= 6; u++) { const q = I.pixURL(n, u); if (q === part[u - 1] && n !== 'part' && n !== 'i_gear') { if (u === 1) break; continue; } urls.set(q, (urls.has(q) ? urls.get(q) + '|' : 'pix:') + n + u); }
}
const $ = (q) => { const e = document.querySelector(q); if (!e) throw new Error('없음 ' + q); return e; };
async function frame() { vt += 1000 / 60; runTimers(); await 0; if (god) { g.player.hp = g.player.stats.maxHp; g.player.invuln = M.max(g.player.invuln, 0.2); } g.engine.step(DT); await 0; }
function dump(name) {
  const html = document.body.outerHTML.replace(/src="([^"]*)"/g, (_, u) => `src="${urls.get(u) || (u.startsWith('data:') ? 'pix:?' : u)}"`);
  const sc = {}; for (const q of ['#opts', '#stparts', '#achlist']) sc[q] = M.round($(q).scrollTop);
  return { name, html, root: `${document.documentElement.className} | ${document.documentElement.getAttribute('style')}`, active: document.activeElement?.id || document.activeElement?.className || document.activeElement?.tagName, scroll: JSON.stringify(sc), value: $('#savetext').value,
    game: `${g.state} ${g.rooms.phase} rng ${calls} ${s} turn ${g.turn ?? 'null'} attack ${['attack','attackPressed','special','dash','overdrive','mode'].map((k) => !!g.btn[k]).join(' ')} sel ${['arch','head','frame','legs','weapon','paint'].map((k) => g.selection[k] ?? '').join(' ')} dots ${g.engine.pixelScale} ${g.engine.scale}`, store: JSON.stringify(Object.keys(localStorage).filter((k) => !k.includes('telemetry')).sort().map((k) => [k, localStorage[k]])) };
}
const ptr = (el, t, type, x, y, button, id) => el.dispatchEvent(new PointerEvent(t, { bubbles: true, cancelable: true, pointerId: id ?? 1, pointerType: type, clientX: x, clientY: y, button }));
export async function step([k, a, b, c, d, e, f]) {
  const R = g.rooms, p = g.player;
  switch (k) {
    case 'run': for (let i = 0; i < a; i++) await frame(); break;
    case 'dump': await 0; if (SHOT && last) { real(...last); return { name: a }; } return dump(a);
    case 'click': $(a).click(); break;
    case 'hover': $(a).dispatchEvent(new PointerEvent('pointerenter', { pointerType: 'mouse' })); break;
    case 'leave': $(a).dispatchEvent(new PointerEvent('pointerleave', { pointerType: 'mouse' })); break;
    case 'key': for (const t of ['keydown', 'keyup']) (document.activeElement || document.body).dispatchEvent(new KeyboardEvent(t, { key: a, bubbles: true, cancelable: true })); break;
    case 'value': $(a).value = b; break;
    case 'ptr': ptr($('#view'), a, b, c, d, e, f); break;
    case 'pad': { const r = $(b).getBoundingClientRect(); ptr($(a === 'pointerdown' ? b : '#atkbtn'), a, 'touch', r.left + r.width / 2, r.top + r.height / 2, 0, c); break; }
    case 'hangar': g.toHangar(); break;
    case 'title': g.prologue.title(); break;
    case 'sel': g.setSelection({ ...g.selection, [a]: b }); break;
    case 'start': g.startRun(); break;
    case 'god': god = true; break;
    case 'weapon': g.debug.weapon(a, b); break;
    case 'mod': p.loadout.modules[a] = b; p.rebuild(true); p.refreshStats(); break;
    case 'level': g.debug.level(a); break;
    case 'cards': g.debug.cards(a); break;
    case 'pick': g.pick(a); break;
    case 'chips': g.chips = a; break;
    case 'pause': g.pause(a); break;
    case 'hp': god = false; p.hp = p.stats.maxHp * a; break;
    case 'od': god = true; g.debug.od(); break;
    case 'combo': g.combo = a; g.comboT = 1.6; break;
    case 'clear': g.debug.clear(); break;
    case 'goto': R.depth = a; g.nextRoom(b, 'E', c, d); break;
    case 'boss': g.debug.boss(); break;
    case 'flush': for (let i = 0; i < 12 && g.state === 'levelup'; i++) { g.pick(0); for (let k = 0; k < 40; k++) await frame(); } break;
    case 'station': g.openStation(); break;
    case 'close': g.closeStation(); break;
    case 'force': R.force = a; break;
    case 'bossis': R.bossKind = a; break;
    case 'mid': g.enemies.spawnMid(a, p.x + 5, p.z - 4); break;
    case 'guard': g.enemies.spawnGuardian(a); break;
    case 'spawn': g.debug.spawn(a, b); break;
    case 'strip': g.weapons.list.length = 0; break;
    case 'victory': g.victory(); break;
    case 'over': god = false; if (g.state === 'levelup') g.pick(0); g.state = 'play'; g.gameOver(); break;
    case 'ui': g.ui[a](b, c, d, e); break;
    case 'resize': await new Promise((r) => { const ch = new MessageChannel(); ch.port1.onmessage = r; ch.port2.postMessage(0); }); break;
    default: throw new Error('모르는 단계 ' + k);
  }
  await 0; return null;
}
