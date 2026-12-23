// 타이틀 화면과 첫 출격 오프닝
//
//  타이틀(attract): 뒤에서 완성형 기체가 혼자 떼거리를 벤다. 첫 화면에서 무슨 게임인지 바로 보이게.
//  처음 하는 사람이 '출격'을 누르면 그 싸움을 그대로 넘겨받는다(solo): 완성형 기체를 25초쯤 직접 몬다.
//    → 타이탄이 머리 위로 떨어져 기체가 박살 난다(crash) → 설명서 한 장(story) → 기본 기체로 첫 방
//  한 번 본 사람은 '출격'이 바로 판을 시작한다.
//
//  여기서 벌어지는 일은 기록, 저장, 경험치, 보상에 남지 않는다 (startRun 을 거치지 않는다).
//  조작 안내 줄(coach)은 이동/공격/대시/특수기를 한 번씩 해 볼 때까지 첫 판에도 이어진다.
//  저장: store 'prologue' (봤거나 건너뜀), store 'coach' ({ move, hit, dash, sp: 1 })

import { pixURL } from './icons.js';
import { buildMech } from './parts.js';
import { NO_MODS } from './runhooks.js';
import { PAD_KEY } from './gamepad.js';

const wrap = (obj, name, fn) => { const orig = obj[name].bind(obj); obj[name] = (...a) => fn(orig, ...a); };
const $ = (id) => document.getElementById(id);

// 완성형 기체: 다 키우면 이렇게 된다
const HERO = {
  legs: 'walker', frame: 'standard', head: 'vfin', paint: 'rx',
  weapons: [{ id: 'saber', slot: 'armR', level: 5, evo: true }, { id: 'missile', slot: 'shR', level: 3 }, { id: 'funnel', slot: 'back', level: 3 }],
  modules: { booster: 2, armor: 2, reactor: 2 },
};
const SOLO = 24; // 넘겨받은 뒤 타이탄이 떨어질 때까지 (초)

export function installPrologue(game, store) {
  const g = game, p = g.player, en = g.enemies, R = g.rooms;
  let demo = null, t = 0, spawnT = 0, dashT = 0, timer = 0;
  const seen = store.get('coach', {});
  // 예전부터 하던 사람(출격 기록이나 훈련 기록이 있음)에게는 오프닝도 조작 안내도 없다
  const veteran = () => (g.meta.data.life?.runs || 0) > 0 || !!store.get('tutorial', 0) || !!store.get('prologue', 0);
  if (veteran() && !store.get('coach', null)) Object.assign(seen, { move: 1, hit: 1, dash: 1, sp: 1 });

  const set = (v) => { demo = v; g.attract = v === 'title'; document.body.classList.toggle('attract', v === 'title'); document.body.classList.toggle('prologue', !!v); $('proskip').hidden = v !== 'solo'; };

  // ---- 무대: 넓은 방 하나, 완성형 기체, 끝없이 몰려오는 떼 ----
  function stage() {
    g.mods = NO_MODS; g.escorts = [];
    g.level = 7; g.xp = 0; g.xpNeed = 1e9; g.pendingLevels = g.pendingCrates = 0; g.cardT = g.installT = -99; g.chips = 0;
    g.time = 0; g.combo = g.comboT = 0;
    g.stats = { kills: 0, dealt: 0, taken: 0, bestCombo: 0, mids: 0, byWeapon: {} };
    g.seen = new Set(['mite', 'drone', 'bomber', 'tank', 'brute', 'titan']); // 소개 카드는 띄우지 않는다
    en.clear(); g.shots.clear(); g.pickups.clear();
    g.arch = 'striker';
    g.loadout = { ...HERO, modules: { ...HERO.modules }, weapons: HERO.weapons.map(({ id, slot, evo }) => ({ id, slot, evo })) };
    g.weapons.reset(); g.weapons.list = HERO.weapons.map((w) => ({ ...w, cd: 0.4 }));
    p.reset(g.loadout); p.size = p.baseSize;
    g.weapons.syncBits();
    g.hangar.show(false);
    Object.assign(R, { depth: 1, shopped: false, path: [], seed: 20260, zones: ['foundry', 'foundry', 'foundry'], bossKind: 'titan', lastLayout: null, lastSpecial: null });
    const was = { ...R.force };
    Object.assign(R.force, { layout: 'open', special: null, zone: 'foundry', op: 'survive' });
    R.enter('part', 'E');
    for (const k of ['layout', 'special', 'zone', 'op']) { if (k in was) R.force[k] = was[k]; else delete R.force[k]; }
    R.op = null; R.phase = 'tut'; // 문도 물결도 없는 방
    p.x = p.z = 0; p.place(); p.mech.root.visible = true;
    g.state = 'play'; t = spawnT = 0;
    for (let i = 0; i < 6; i++) wave(16, 0);
  }
  function wave(n, delay = 0.2) {
    const a = Math.random() * 6.28, r = 8 + Math.random() * 3, L = (v, h) => Math.max(2 - h, Math.min(h - 2, v));
    en.pack(Math.random() < 0.7 ? 'mite' : 'drone', L(p.x + Math.cos(a) * r, R.hx), L(p.z + Math.sin(a) * r, R.hz), n, 2.4, delay);
  }
  function feed(dt) {
    const keep = (g.touch ? 0.6 : 1) * (demo === 'title' ? 110 : 110 + Math.min(80, t * 5));
    if ((spawnT -= dt) > 0 || en.list.length + en.pending.length * 8 > keep) return;
    spawnT = 0.25; wave(18);
    if (demo === 'solo' && t > 6 && en.list.reduce((n, e) => n + (e.type === 'tank'), 0) < 3) { const s = R.spawnSpot(8); if (s) en.queue('tank', s[0], s[1]); }
    if (demo === 'solo' && t > 11 && en.list.reduce((n, e) => n + (e.type === 'brute'), 0) < 2) { const s = R.spawnSpot(8); if (s) en.queue('brute', s[0], s[1]); }
  }

  // ---- 타이틀 뒤 자동 조종: 가장 붐비는 쪽으로 파고들며 벤다 ----
  function drive(dt) {
    let sx = 0, sz = 0, best = null, bd = 1e9;
    for (const e of en.list) { if (e.dead) continue; const dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz) || 1; if (d < bd) { bd = d; best = e; } sx += dx / (d * d + 4); sz += dz / (d * d + 4); }
    const a = Math.atan2(sx - p.x * 0.05, sz - p.z * 0.05) + Math.sin(g.time * 0.9) * 0.8;
    g.botAxis = best ? { x: Math.sin(a), z: Math.cos(a) } : { x: 0, z: 0 };
    g.btn.attack = bd < 7; if (g.frame % 10 === 0) g.btn.attackPressed = true;
    if ((dashT -= dt) <= 0 && bd < 9) { dashT = 1.9; g.btn.dash = true; }
    if (g.weapons.specialT <= 0 && bd < 4 && g.time > 3) g.btn.special = true;
    p.hp = p.stats.maxHp;
  }

  function title() {
    set('title'); stage(); g.engine.camera.viewHeight = 9;
    g.sfx.music('title');
    g.ui.onTitle();
  }
  // 타이틀의 '출격'
  function start() {
    if (demo !== 'title') return;
    if (g.resume.start()) return; // 하던 판이 있으면 이어서
    if (veteran()) { g.startRun(); return; }
    set('solo');
    g.botAxis = null; g.btn.attack = false; t = 0; p.hp = p.stats.maxHp;
    g.sfx.music('level1');
    g.ui.onStart(); $('view').focus();
  }
  // 타이탄이 떨어진다: 표식 → 착지하는 순간 기체가 박살
  function crash() {
    demo = 'fall'; t = 0; $('proskip').hidden = true;
    g.ui.banner('머리 위!', true, 'i_warn');
    en.k = { ...R.scale(), ok: true };
    en.spawnBoss(p.x, p.z);
    document.body.classList.remove('bossing');
    g.slowMo(0.9);
  }
  function smash() {
    demo = 'crash'; t = 0;
    const B = en.boss, fx = g.fx;
    g.sfx.play('bigboom'); g.sfx.play('boom'); g.sfx.stopMusic();
    fx.explosion(p.x, 1.2, p.z, 3, { color: [0.6, 0.85, 1] }); fx.addTrauma(1);
    fx.ring(p.x, 0.15, p.z, 9, [1, 0.85, 0.6], 0.6);
    for (let i = 0; i < 16; i++) fx.chunk(p.x, 1.2, p.z, i % 3 ? p.mech.paint.main : p.mech.paint.sub || p.mech.paint.main, 11);
    p.mech.root.visible = false;
    for (const b of g.weapons.bits) b.mesh.visible = false;
    g.weapons.hideOrbitals();
    if (B) { B.st = -9; } // 내려앉은 채로 버틴다
    g.state = 'victoryWait'; // 적과 파편은 움직이고, 조작과 규칙은 멈춘 상태
    g.ui.bossBar(0);
    g.hitStop(0.18, true); g.slowMo(1.8);
  }
  // 설명서 한 장: 남은 건 기본 기체뿐
  function story() {
    demo = 'story'; g.state = 'victoryWait'; g.btn.attack = false; store.set('prologue', 1); store.set('tutorial', 1);
    const el = $('story'), sel = g.selection;
    const img = g.thumbs.get('story', () => buildMech({ legs: sel.legs, frame: sel.frame, head: sel.head, paint: sel.paint, weapons: [{ id: sel.weapon, slot: 'armR' }], modules: {} }).root, { size: 220, dots: 74, yaw: 0.6 });
    el.innerHTML = `<img class="px-img" alt="" src="${img}"><b>남은 건 이 기체뿐.</b><p>적의 부품을 뜯어서 다시 강해지자</p><button type="button" class="btn primary" id="storygo">출격</button>`;
    el.hidden = false;
    for (const id of ['hud', 'pad', 'skills', 'rack', 'banner']) $(id).hidden = true;
    $('storygo').addEventListener('click', leave);
    setTimeout(() => $('storygo')?.focus({ preventScroll: true, focusVisible: false }), 60);
    timer = 0;
  }
  function leave() { if (demo) g.startRun(); }
  $('proskip').addEventListener('click', () => { if (demo === 'solo') story(); });

  // ---- 조작 안내 줄 ----
  const KEYS = [
    ['move', '이동', ['WASD'], '왼쪽을 끌어서 이동', () => p.moveMag > 0.3 && !g.botAxis],
    ['hit', '공격', ['i_mouseL', 'J'], '빨간 단추로 공격',  () => g.ctl?.attack && g.stats?.kills > 2],
    ['dash', '대시', ['SPACE'], '화살표 단추로 대시', () => p.dashT > 0 && !g.botAxis],
    ['sp', '특수기', ['i_mouseR', 'K'], '폭발 단추로 특수기', () => g.ctl?.special],
  ];
  const PAD = { move: 'L', hit: PAD_KEY.J || 'X', dash: PAD_KEY.Space || 'A', sp: PAD_KEY.K || 'B' };
  const BTN = { hit: 'atkbtn', dash: 'dashbtn', sp: 'spbtn' };
  let drawn = '';
  function coach() {
    const el = $('coach'), on = g.state === 'play' && !g.attract && demo !== 'fall' && !g.tutorial?.active && !KEYS.every(([k]) => seen[k]);
    if (el.hidden === on) el.hidden = !on;
    if (!on) { if (drawn) { for (const id of Object.values(BTN)) $(id).classList.remove('tut-glow'); drawn = ''; } return; }
    let ch = false;
    for (const [k, , , , ok] of KEYS) if (!seen[k] && ok()) { seen[k] = 1; ch = true; }
    if (g.autoAtk) seen.hit = 1; // 자동 공격이면 가르칠 게 없다
    if (ch) { store.set('coach', seen); g.sfx.play('ready', { vol: 0.5 }); }
    // 폰: 아직 안 해 본 것 하나만 크게 + 그 단추를 반짝인다
    if (g.touch && !g.pad?.on) {
      const q = KEYS.find(([k]) => !seen[k]);
      if (drawn === (q?.[0] || '')) return;
      drawn = q?.[0] || ''; el.textContent = q?.[3] || '';
      for (const [k, id] of Object.entries(BTN)) $(id).classList.toggle('tut-glow', k === drawn);
      return;
    }
    const key = KEYS.map(([k]) => (seen[k] ? 1 : 0)).join('') + (g.pad?.on ? 'p' : '');
    if (key === drawn) return;
    drawn = key;
    const one = (k) => (k.startsWith('i_') ? `<img class="px-img" alt="" src="${pixURL(k, 2)}">` : `<kbd>${k}</kbd>`);
    el.innerHTML = KEYS.map(([k, name, keys]) => `<span class="${seen[k] ? 'ok' : ''}">${g.pad?.on ? one(PAD[k]) : keys.map(one).join('')}${name}</span>`).join('');
  }

  // ---- 게임에 걸기: 데모 중에는 기록과 보상이 없다 ----
  wrap(g, 'addXp', (orig, v) => { if (!demo) orig(v); });
  for (const k of ['gem', 'drop', 'salvage']) wrap(g.pickups, k, (orig, ...a) => { if (!demo) return orig(...a); });
  wrap(R, 'scale', (orig) => { const k = orig(); return demo ? { ...k, swarmHp: k.swarmHp * 5, hp: k.hp * 2 } : k; }); // 한 방에 다 사라지면 떼거리로 안 보인다
  wrap(g, 'pause', (orig, v) => { if (!demo || (demo === 'solo') || !v) orig(v); });
  wrap(g.sfx, 'play', (orig, ...a) => { if (demo !== 'title' || a[0] === 'select' || a[0] === 'click' || a[0] === 'hover') return orig(...a); });
  wrap(p, 'hurt', (orig, ...a) => {
    if (demo === 'title' || demo === 'fall') return false;
    const r = orig(...a);
    if (demo) p.hp = Math.max(p.hp, p.stats.maxHp * 0.4);
    return r;
  });
  wrap(g.fx, 'number', (orig, ...a) => { if (demo !== 'title') orig(...a); });
  wrap(g, 'gameOver', (orig) => { if (demo) p.hp = p.stats.maxHp * 0.4; else orig(); });
  const quit = () => { if (demo) { set(null); g.botAxis = null; g.btn.attack = false; $('story').hidden = true; en.clear(); g.slowT = 0; } };
  wrap(g, 'startRun', (orig, ...a) => { const first = !!demo && !veteran(); quit(); if (first) store.set('prologue', 1); orig(...a); });
  wrap(g, 'toHangar', (orig, ...a) => { quit(); orig(...a); });
  wrap(g, 'update', (orig, dt) => {
    if (demo === 'title') { drive(dt); if (g.engine.input.pressed('Enter') && document.activeElement?.tagName !== 'BUTTON') { start(); return; } }
    if (demo === 'fall') { g.botAxis = { x: 0, z: 0 }; g.btn.attack = false; }
    orig(dt);
    coach();
    if (!demo) return;
    if (g.state === 'play' || g.state === 'victoryWait') t += dt;
    if ((demo === 'title' || demo === 'solo') && g.state === 'play') feed(dt);
    if (demo === 'solo' && g.state === 'play' && t > SOLO) crash();
    else if (demo === 'fall') { document.body.classList.remove('bossing'); if (!en.boss || en.boss.state !== 'drop' || t > 4) smash(); }
    else if (demo === 'crash' && t > 2.6) story();
  });

  g.prologue = { title, start, skip: () => { if (demo === 'solo') story(); }, get state() { return demo; }, get t() { return t; }, set t(v) { t = v; } };
}
