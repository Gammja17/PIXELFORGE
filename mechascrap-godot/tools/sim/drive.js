// 흐름 비교: 브라우저 안에서 도는 쪽. 이 파일의 step/line 은 src/dev/Sim.cs 와 한 줄씩 짝이다 (한쪽만 고치지 말 것)
const DT = 1 / 60, EVERY = 10;
let s = 1, calls = 0, tr = null, F = -1; const traceOut = [];
const M = Math, imul = M.imul, fr = M.fround;
Math.random = () => {
  s = (imul(s, 1664525) + 1013904223) >>> 0; calls++;
  if (tr && F >= tr[0] && F <= tr[1]) traceOut.push(`${F} ${calls} ${s} ${new Error().stack.split('\n').slice(2, 6).map((q) => q.trim().replace(/^at /, '').replace(/https?:\/\/[^/]+\/(game|engine)\//, '').replace(/[()]/g, '')).join(' < ')}`);
  return s / 4294967296;
};
for (const k of ['sin', 'cos', 'tan', 'asin', 'acos', 'atan', 'atan2', 'cbrt', 'exp', 'log', 'log2', 'log10', 'pow']) { const f = M[k]; Math[k] = (a, b) => fr(f(a, b)); }
Math.hypot = (a, b = 0, c = 0) => fr(M.sqrt(a * a + b * b + c * c));
window.__p = (a, n) => (n === 2 ? a * a : Math.pow(a, n));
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
// 가짜 시계
let vt = 0, tid = 0; const timers = [];
performance.now = () => vt;
window.setTimeout = (fn, ms = 0) => { timers.push({ id: ++tid, at: vt + (+ms || 0), fn, every: 0 }); return tid; };
window.setInterval = (fn, ms) => { timers.push({ id: ++tid, at: vt + ms, fn, every: ms }); return tid; };
window.clearTimeout = window.clearInterval = (id) => { const i = timers.findIndex((t) => t.id === id); if (i >= 0) timers.splice(i, 1); };
window.requestAnimationFrame = (fn) => setTimeout(() => fn(vt), 0);
function runTimers() {
  const due = timers.filter((q) => q.at <= vt).sort((a, b) => a.at - b.at || a.id - b.id);
  for (const q of due) { if (!timers.includes(q)) continue; if (q.every > 0) q.at = vt + q.every; else timers.splice(timers.indexOf(q), 1); q.fn(); }
}
const h = (f) => (imul(f + 1, 2654435761) >>> 0) >>> 16; // 프레임 번호에서 뽑는 값 (게임 난수와 따로)
const i3 = (v) => { const q = M.floor(v * 1000 + 0.5); return Object.is(q, -0) ? '0' : String(q); };

export async function run(sc, trace) {
  tr = trace ? trace.split(':').map(Number) : null;
  localStorage.clear();
  const st = sc.storage || { 'mechaforge.tutorial': '1', 'mechaforge.prologue': '1', 'mf-meta': '{"v":3,"life":{"runs":5}}' };
  for (const k in st) localStorage.setItem(k, st[k]);
  const none = () => {}, ui = {};
  for (const k of ['banner', 'toast', 'enemyIntro', 'hurtFlash', 'fade', 'bossBar', 'roomInfo', 'onStart', 'onTitle', 'onHangar', 'levelUp', 'closeLevelUp', 'pause', 'result', 'launch', 'comboMilestone', 'comboEnd', 'station', 'cutin', 'frame']) ui[k] = none;
  const { boot } = await import('/game/main.js');
  s = 777; calls = 0;
  const g = boot(document.getElementById('view'), document.getElementById('fx'), ui); window.game = g;
  const lines = [`boot ${calls} ${s}`];
  g.engine.renderer.render = (scene, cam, cw, ch, scale) => { cam.update(M.ceil(cw / scale) + 2, M.ceil(ch / scale) + 2, ch / scale); scene.updateWorld(); };
  g.thumbs.get = () => ''; g.sfx.play = none; g.sfx.music = none; g.sfx.loop = none;
  s = sc.seed >>> 0; calls = 0;
  const p = g.player, R = g.rooms, en = g.enemies;
  const B = { room: -99, t: 0, exitT: 0, tick: 0, last: '' };

  const setup = () => {
    for (const k in sc.sel || {}) g.selection[k] = sc.sel[k];
    if (sc.title) { g.prologue.title(); return; }
    Object.assign(R.force, sc.force || {});
    g.startRun();
    begin();
  };
  const begin = () => {
    if (sc.boss) R.bossKind = sc.boss;
    if (tr) { const o = g.enemies.hit; g.enemies.hit = (e, d, x, z, k, q) => { if (F >= tr[0] && F <= tr[1]) traceOut.push(`${F} H ${e.type} ${e.x} ${e.z} ${e.hp} ${d} ${x} ${z}`); return o(e, d, x, z, k, q); }; } // trace 구간의 타격
    for (const [id, lv] of sc.weapons || []) g.debug.weapon(id, lv);
    for (const id in sc.mods || {}) { p.loadout.modules[id] = sc.mods[id]; } if (sc.mods) { p.rebuild(true); p.refreshStats(); }
    if (sc.level) g.debug.level(sc.level);
    if (sc.chips) g.chips = sc.chips;
    if (sc.goto) { R.depth = sc.goto[0]; g.nextRoom(sc.goto[1], 'E', sc.goto[2] || null, sc.goto[3] || null); }
  };
  const event = ([, kind, a, b, c]) => {
    if (kind === 'save') lines.push(`# ${F} save ${localStorage.getItem('mechaforge.run')?.replace(/(,null)+\],"time"/, '],"time"')}`); else if (kind === 'hangar') g.toHangar(); else if (kind === 'resume') lines.push(`# ${F} resume ${g.resume.label()} ${g.resume.start()}`);
    if (g.state !== 'play') return;
    if (kind === 'mid') en.spawnMid(a, R.hx * 0.4, -R.hz * 0.4); else if (kind === 'level') g.debug.level(a); else if (kind === 'cards') g.debug.cards(a); else if (kind === 'spawn') g.debug.spawn(a, b, c);
  };
  const control = (f) => {
    if (g.state === 'levelup') { if (f % 20 === 0 && g.choices?.length) { const i = h(f) % g.choices.length; lines.push(`# ${f} pick ${g.choices.map((c) => c.id + ':' + (c.level || '')).join(',')} -> ${i}`); g.pick(i); } return; }
    if (g.state === 'install') { if (h(g.level) % 2 && g.installer.t > 0.3) g.installer.skip(); return; }
    if (g.state === 'station') {
      if (f % 15) return;
      const L = g.stationParts(), q = L.filter((x) => x.canEvolve || x.level < x.max);
      if (g.chips > 0 && q.length) { const x = q[h(f) % q.length], act = x.canEvolve && g.chips > 1 ? 'evo' : x.level < x.max ? 'up' : 'repair'; lines.push(`# ${f} station ${act} ${x.id} ${g.stationAct(act, x.kind, x.id)}`); }
      else { if (L.length > 3 && h(f) % 3 === 0) lines.push(`# ${f} scrap ${L[L.length - 1].id} ${g.stationAct('scrap', L[L.length - 1].kind, L[L.length - 1].id)}`); g.closeStation(); }
      return;
    }
    if (g.state === 'paused') g.pause(false);
    if (g.state !== 'play' || g.attract) { if (!g.attract) g.botAxis = { x: 0, z: 0 }; return; }
    if (sc.keys) { keys(f); return; }
    if (B.room !== R.depth) { B.room = R.depth; B.t = 0; B.exitT = 0; B.tick = 0; }
    B.t += DT;
    let tx = null, tz = null, near = false;
    if (R.phase === 'exits' && R.doors.length) {
      const d = R.doors[h(R.depth * 7 + sc.seed) % R.doors.length]; tx = d.x * 1.4; tz = d.z * 1.4;
      B.exitT += DT;
      if (B.exitT > 6) { B.exitT = 0; g.nextRoom(d.reward, d.side === 'W' ? 'E' : 'N', d.op, d.zone); return; }
    } else if (R.prize && !R.prize.taken && R.prize.y === 0) { tx = R.prize.x; tz = R.prize.z; }
    else if (R.phase === 'fight' && R.op === 'control' && R.points?.[R.cp]) { tx = R.points[R.cp].x; tz = R.points[R.cp].z; }
    let best = null, bd = 1e9;
    for (const e of en.list) { if (e.dead || e.under) continue; const d = Math.hypot(e.x - p.x, e.z - p.z); if (d < bd) { bd = d; best = e; } }
    if (tx === null && best) { tx = best.x; tz = best.z; near = true; }
    let x = 0, z = 0;
    if (tx !== null) {
      const dx = tx - p.x, dz = tz - p.z, d = Math.hypot(dx, dz) || 1;
      if (near) { const k = d > 5 ? 1 : d < 3 ? -1 : 0, c = (f / 240 | 0) % 2 ? 0.8 : -0.8; x = (dx / d) * k - (dz / d) * c; z = (dz / d) * k + (dx / d) * c; }
      else if (d > 0.4) { x = dx / d; z = dz / d; }
    }
    if (f % 150 > 120) { const q = x; x = -z; z = q; } // 끼었을 때 벗어나게
    const l = Math.hypot(x, z);
    g.botAxis = l > 0.01 ? { x: x / l, z: z / l } : { x: 0, z: 0 };
    p.mouseActive = !!sc.mouse && !!best; if (p.mouseActive) p.mouseYaw = Math.atan2(best.x - p.x, best.z - p.z);
    g.btn.attack = f % 300 < 280; g.btn.attackPressed = f % 12 === 0;
    if (f % 140 === 70) g.btn.special = true;
    if (f % 95 === 40) g.btn.dash = true;
    if (f % 700 === 350) g.btn.mode = true;
    if (p.od >= 1) g.btn.overdrive = true;
    if (sc.god) { p.hp = p.stats.maxHp; p.invuln = Math.max(p.invuln, 0.2); }
    // 막히지 않게 돕기: 싸움이 길어지면 적에게 일정 피해
    if (sc.assist && R.phase === 'fight' && B.t > sc.assist && (B.tick -= DT) <= 0) {
      B.tick = 0.5; g.dmgSrc = 'autotest';
      for (const e of [...en.list]) if (!e.dead && !e.prop) en.hit(e, e.maxHp * (e.boss ? 0.07 : e.guard ? 0.1 : 0.45) + 1, 0, 0, 0, { quiet: true, noNum: true });
      g.dmgSrc = null;
    }
  };
  // 진짜 키보드 이벤트로: 이동 WASD, 공격 J, 특수기 K, 대시 Space, 오버드라이브 L
  const CODE = { ' ': 'Space' }, held = new Set();
  const key = (k, v) => { if (held.has(k) === v) return; if (v) held.add(k); else held.delete(k); window.dispatchEvent(new KeyboardEvent(v ? 'keydown' : 'keyup', { key: k, code: CODE[k] || '', bubbles: true })); };
  const keys = (f) => {
    const q = h((f / 40 | 0) + sc.seed);
    key('w', (q & 3) === 0); key('s', (q & 3) === 1); key('a', (q >> 2 & 3) === 0); key('d', (q >> 2 & 3) === 1);
    key('j', f % 200 < 170); key('k', f % 140 === 70); key(' ', f % 95 === 40); key('l', f % 300 === 299);
    if (sc.god) { p.hp = p.stats.maxHp; p.invuln = Math.max(p.invuln, 0.2); }
  };
  const line = (f) => {
    let n = 0, ex = 0, ez = 0, eh = 0; for (const e of en.list) { if (e.dead) continue; n++; ex += e.x; ez += e.z; eh += e.hp; }
    let a = 0, b = 0; for (const o of g.shots.list) a += o.x + o.z; for (const o of g.shots.enemyList) b += o.x + o.z;
    let gx = 0; for (const o of g.pickups.gems) gx += o.x + o.z; let pn = 0; for (const q of g.scene.particles) pn += q.list.length;
    return `${f} ${g.state} ${R.phase} | rng ${calls} ${s} | p ${i3(p.x)} ${i3(p.z)} ${i3(p.yaw)} hp ${i3(p.hp)} od ${i3(p.od)} | xp ${i3(g.xp)} lv ${g.level} chips ${g.chips} | en ${n} ${i3(ex)} ${i3(ez)} ${i3(eh)} pend ${en.pending.length} | sh ${g.shots.list.length} ${i3(a)} es ${g.shots.enemyList.length} ${i3(b)} | gems ${g.pickups.gems.length} ${i3(gx)} items ${g.pickups.items.length} parts ${g.pickups.parts.length} | fx ${pn} | kills ${g.stats?.kills ?? 0} dealt ${i3(g.stats?.dealt ?? 0)} taken ${i3(g.stats?.taken ?? 0)} | cam ${i3(g.engine.camera.target[0])} ${i3(g.engine.camera.target[2])}`;
  };
  // trace 구간: 모든 적과 탄을 끝자리까지
  const dump = (f) => {
    if (!tr || f < tr[0] || f > tr[1]) return;
    traceOut.push(`${f} P ${p.x} ${p.z} ${p.yaw} ${p.aimYaw} ${p.hp}`);
    en.list.forEach((e, i) => traceOut.push(`${f} E${i} ${e.type} ${e.x} ${e.y} ${e.z} ${e.hp} ${e.kx} ${e.kz}`));
    g.shots.list.forEach((o, i) => traceOut.push(`${f} S${i} ${o.x} ${o.y} ${o.z} ${o.vx} ${o.vz}`));
    g.shots.enemyList.forEach((o, i) => traceOut.push(`${f} B${i} ${o.x} ${o.z}`));
    g.pickups.gems.forEach((o, i) => traceOut.push(`${f} G${i} ${o.x} ${o.z}`));
  };
  const room = (f) => {
    const q = `${R.depth} ${R.reward} ${R.op || '-'} ${R.zone} ${R.layout || '-'} ${R.special || '-'} hx ${i3(R.hx)} ${i3(R.hz)} col ${R.colliders.length} doors ${R.doors.map((d) => d.side + d.reward + (d.op || '')).join('/')} haz ${en.list.length} w ${g.weapons.list.map((w) => `${w.id}@${w.slot}${w.level}${w.evo ? '*' : ''}`).join(',')} m ${Object.entries(p.loadout.modules || {}).map(([k, v]) => k + v).join(',')}`;
    const k = `${R.depth} ${R.zone} ${R.phase === 'exits'} ${g.weapons.list.length}`; if (k === B.last) return; B.last = k; lines.push(`# ${f} room ${q}`);
  };
  try {
    const N = M.round(sc.secs * 60); let overT = 0;
    for (let f = 0; f < N; f++) {
      F = f; vt += 1000 / 60; runTimers();
      if (f === 5) setup();
      if (f > 5 && sc.title && f === 240) g.startRun();
      if (f > 5) { for (const e of sc.events || []) if (e[0] === f) event(e); control(f); }
      g.engine.step(DT);
      if (f >= 5) room(f);
      dump(f);
      if (f > 5 && f % EVERY === 0) lines.push(line(f));
      if (['over', 'victory'].includes(g.state) && (overT += DT) > 0.5) { if (!sc.again) break; overT = 0; lines.push(`# ${f} again`); if (h(f) % 2) g.restart(); else { g.toHangar(); g.startRun(); } }
    }
    lines.push(`end ${g.state} scrap ${g.meta.scrap} best ${g.best.depth} life ${g.meta.data.life.runs}/${g.meta.data.life.wins} by ${Object.entries(g.stats?.byWeapon || {}).map(([k, v]) => `${k}:${i3(v)}`).join(',')}`);
  } catch (e) { lines.push(`ERR ${F} ${e.stack.split('\n').slice(0, 5).join(' | ')}`); }
  return { lines, trace: traceOut };
}
