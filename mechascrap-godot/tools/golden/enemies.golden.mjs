// Enemies + Troops 를 같은 씨앗과 같은 순서로 돌려 본다 (src/dev/GoldenEnemies.cs 와 짝). 수호자와 중간 보스는 여기 넣지 않는다
import { load, num, write, seed } from './lib.mjs';
const G = globalThis, nop = () => {};
G.window ??= G; G.addEventListener ??= nop; G.location ??= { search: '' }; G.matchMedia ??= () => ({ matches: false });
{ const m = new Map(); G.localStorage ??= { get length() { return m.size; }, key: (i) => [...m.keys()][i] ?? null, getItem: (k) => (m.has(k) ? m.get(k) : null), setItem: (k, v) => m.set(k, String(v)), removeItem: (k) => m.delete(k), clear: () => m.clear() }; }
const { Fx } = await load('game/fx.js'), { Pickups } = await load('game/pickups.js'), { Game } = await load('game/main.js'), { PixelCamera } = await load('engine/index.js'), { Enemies, ENEMY_TYPES, AFFIXES } = await load('game/enemies.js');
const { Rooms } = await load('game/rooms.js'), { RoomHazards } = await load('game/hazards.js'), { Shots } = await load('game/weapons.js'), o = {}, DT = 1 / 60;
const sum = (L, f) => num(L.reduce((s, q, i) => s + f(q) * (1 + (i % 13) / 13), 0)), join = (L, f) => L.map(f).join(',') || '-';
// 크기 0 인 칸(원본은 NaN 이 되기도 한다)은 안 보이므로 뺀다
const inst = (m) => { let a = 0, b = 0, h = 0; for (let i = 0; i < m.count; i++) { const M = m.matrices.subarray(i * 16, i * 16 + 16); if (!(Math.abs(M[0]) + Math.abs(M[1]) + Math.abs(M[2]) > 0)) { h++; continue; } for (let k = 0; k < 16; k++) if (k % 4 !== 3) a += M[k] * (k + 1); for (let k = 0; k < 4; k++) b += m.colors[i * 4 + k] * (k + 1); } return `${m.count} ${h} ${num(a)} ${num(b)}`; };
const mesh = (L) => `${L.filter((m) => m.visible).length} ${sum(L.filter((m) => m.visible), (m) => m.position[0] + 2 * m.position[1] + 3 * m.position[2] + m.rotation[1] + m.scale[0] + m.scale[1] * 2 + m.scale[2] * 3 + m.material.color[0] + m.material.color[1] * 2 + m.material.color[2] * 3 + m.material.opacity)}`;
function world(n, depth, hx = 14, hz = 12) {
  seed(n); const scene = { particles: [], lights: [], n: 0, add(m) { this.n++; return m; }, remove() { this.n--; } }, log = [], w = (...a) => log.push(a.map((v) => (typeof v === 'number' ? num(v) : String(v).replaceAll(' ', '_'))).join(':'));
  const g = Object.assign(Object.create(Game.prototype), { scene, log, w, state: 'play', time: 0, frame: 0, chips: 0, slowT: 0, hitStopT: 0, comboT: 0, combo: 0, level: 4, lowGrav: 1, engine: { time: 0 }, stats: { kills: 0, dealt: 0 }, seen: new Set(['mite', 'drone']),
    ui: { toast: (t, i) => w('toast', t, i), banner: (t, a, i) => w('banner', t, a, i), enemyIntro: (t, b = false) => w('intro', t, b), bossBar: (k, name = null) => w('bar', k, name), comboMilestone: (m) => w('combo', m) }, sfx: { play: (s, q = {}) => w(s, q.vol ?? 1, q.pitch ?? 1) }, salvageChoice: () => null,
    weapons: { list: [] }, player: { x: 0, z: 0, vx: 0, vz: 0, ex: 0, ez: 0, r: 0.65, yaw: 0.4, aimYaw: 0.4, dashT: 0, dashId: 0, invuln: 0, slowK: 1, stats: { chain: 0.15, dmgMul: 1.2, ram: 30, flying: false }, loadout: { paint: 'rx', modules: {} }, addOd: (v) => w('od', v), hurt: (d, x, z) => { w('hurt', d, x, z); return Math.random() < 0.5; } } });
  const cam = new PixelCamera(); cam.yaw = Math.PI / 4; cam.pitch = 0.78; cam.distance = 60; cam.viewHeight = 9; cam.update(480, 270);
  g.fx = new Fx(scene); g.fx.camera = cam; g.pickups = new Pickups(g);
  g.shots = Object.assign(Object.create(Shots.prototype), { game: g, enemyList: [] });
  const R = g.rooms = Object.assign(Object.create(Rooms.prototype), { game: g, depth, hx, hz, colliders: [], doors: [], phase: 'fight', op: 'horde', bossKind: 'titan' });
  R.hazards = Object.assign(Object.create(RoomHazards.prototype), { game: g, rooms: R, props: [] });
  R.scale = () => ({ pw: 4, hp: 1.4, swarmHp: 1.2, dmg: 0.9, dens: 1, xp: 1.05, bul: 0.75 });
  const E = g.enemies = new Enemies(g); E.k = { ...R.scale(), ok: true };
  return { g, E, p: g.player, w, log };
}
function step({ g, E, p }, f) {
  g.time += DT; g.frame++; g.engine.time += DT; p.slowK = 1;
  const x = p.x, z = p.z; p.x = Math.sin(f * 0.011) * 5; p.z = Math.cos(f * 0.017) * 5; p.vx = (p.x - x) / DT; p.vz = (p.z - z) / DT; p.aimYaw = f * 0.013;
  p.dashT = f % 90 < 10 ? 0.1 : 0; if (f % 90 === 0) p.dashId++; p.stats.flying = f % 400 > 340;
  E.update(DT);
  const L = g.shots.enemyList; for (const s of L) { s.t += DT; s.life -= DT; s.x += s.vx * DT; s.z += s.vz * DT; } g.shots.enemyList = L.filter((s) => s.life > 0);
  g.fx.update(DT, DT); for (const q of g.scene.particles) q.update(DT);
}
function state({ g, E, log }) {
  const L = E.list, S = g.shots.enemyList, B = E.boss, W = E.wreck, one = (e) => `${e.state} ${num(e.x)} ${num(e.y)} ${num(e.z)} ${num(e.yaw)} ${num(e.hp)} ${num(e.maxHp)} ${num(e.st)} ${num(e.flash)} ${num(e.shots || 0)} ${sum(e.mech.meshes, (m) => m.material.emissive + m.material.color[0] + m.material.color[1])}`;
  const r = [`list ${L.length} ${join(L, (e) => e.type + '/' + e.state)}`, sum(L, (e) => e.x + 2 * e.y + 3 * e.z), sum(L, (e) => e.hp + (e.shield || 0)), sum(L, (e) => e.yaw), sum(L, (e) => e.cd + e.st + e.spawnT), sum(L, (e) => e.stun + e.flash + e.kx + e.kz + e.vy), sum(L, (e) => (e.vis ?? 1) + (e.rx || 0) + (e.ampT || 0) + (e.ice || 0) + (e.hops || 0)), sum(L, (e) => (e.gait || 0) + (e.mv || 0) + (e.wk || 0) + (e.wa || 0)),
    `shots ${S.length} ${sum(S, (s) => s.x + 2 * s.y + 3 * s.z + s.vx + s.vz + s.dmg + s.life)}`, `etc ${E.pending.length} ${E.blasts.length} ${E.tracks.length} ${E.strikes.length} ${g.chips} ${num(g.hitStopT)} ${num(g.slowT)} ${num(g.stats.kills)} ${num(g.stats.dealt)}`,
    `gems ${g.pickups.gems.length} ${sum(g.pickups.gems, (q) => q.x + q.z + q.value)} ${g.pickups.items.length}`, `boss ${B ? one(B) : '-'} ${W ? one(W.B) : '-'} ${num(E.warn.material.opacity)} ${mesh([E.warn])}`, `haz ${mesh(E.hazards.lines)} ${mesh(E.hazards.rings)}`,
    `inst ${[E.aura, E.bubble, E.marker, E.tele, E.teleLane, E.teleDisc].map(inst).join(' ')}`, `kin ${join(Object.keys(E.kin).sort(), (k) => k + E.kin[k])}`, `mesh ${Object.values(E.meshes).filter((M) => M.body.count).map((M) => [M.body, M.glow, ...M.limbs.map((q) => q.mesh)].map(inst).join(' ')).join(' ')}`,
    `fx ${['sparks', 'smoke', 'trail', 'px', 'pxr'].map((k) => g.fx[k].list.length + ' ' + sum(g.fx[k].list, (q) => q.p[0] + 2 * q.p[1] + 3 * q.p[2] + q.size + q.life)).join(' ')} ${g.fx.lights.length} ${num(g.fx.trauma)} ${inst(g.fx.debrisMesh)}`, `log ${log.splice(0).join(' ') || '-'}`, `rnd ${num(Math.random())}`];
  return r.join(' ');
}
const near = (q) => Math.max(-9, Math.min(9, q));
// ---- 종류마다 따로: 걷기, 공격, 맞기, 띄우기, 빙결 ----
const KIND = Object.keys(ENEMY_TYPES).filter((k) => !ENEMY_TYPES[k].part);
for (const [ti, type] of KIND.entries()) for (const depth of [1, 7]) {
  const W = world(100 + ti * 2 + depth, depth), { E } = W;
  for (let i = 0; i < 3; i++) { const e = E.spawn(type, Math.sin(ti + i * 2) * 7, Math.cos(ti + i * 2) * 7, { elite: i === 2 }); if (e) { e.spawnT = 0.6; e.cd = 0.5 + i * 0.3; } }
  if (type === 'medic' || type === 'amp') for (let i = 0; i < 4; i++) { const e = E.spawn('shield', i * 2 - 3, 4); e.hp *= 0.5; }
  for (let f = 0; f < 420; f++) {
    step(W, f);
    if (f % 50 === 20) E.each(W.p.x, W.p.z, 6, (e) => E.hit(e, 4 + f % 7, Math.sin(f), Math.cos(f), 3, { crit: f % 100 === 20, launch: f % 150 === 20 ? 6 : 0, stun: f % 200 === 70 ? 0.4 : 0 }));
    if (f === 250) for (const e of E.list) E.freeze(e, 0.8);
    if (f % 10 === 0) o[`one.${type}.${depth}.${f}`] = state(W);
  }
}
// ---- 특성마다 ----
for (const [ai, a] of Object.keys(AFFIXES).entries()) {
  const W = world(300 + ai, 6), { E } = W; for (const [i, t] of ['drone', 'tank', 'brute', 'mite'].entries()) E.spawn(t, i * 4 - 6, 6 - i, { elite: true, affix: i % 2 ? [a] : [a, 'shielded'] });
  for (let f = 0; f < 500; f++) {
    step(W, f); if (f % 25 === 0 && f % 200 < 100) for (const e of [...E.list]) E.hit(e, 14, 0, 0, 2, { quiet: f % 50 === 0 }); if (f === 440) E.detonateAll();
    if (f % 10 === 0) o[`affix.${a}.${f}`] = state(W);
  }
}
// ---- 떼: 무리 스폰, 섞인 적, 연쇄 폭발, 조준, 정리 ----
for (const depth of [0, 3, 6, 8]) {
  const W = world(500 + depth, depth), { g, E, p } = W; if (depth === 6) g.lowGrav = 2.2;
  for (let f = 0; f < 900; f++) {
    if (f % 60 === 0 && f < 600) { E.pack(f % 120 ? 'mite' : 'drone', near(f * 0.03 - 8), near(6 - f * 0.02), 14, 2.4, 0.1); E.queue(KIND[(f / 60 + depth * 3) % KIND.length], near(-6 + f * 0.01), -5, f % 180 === 0, 0.2); }
    step(W, f);
    if (f % 40 === 10) E.blast(p.x + 2, p.z, 3, 30, f % 80 === 10); if (f % 9 === 0) E.each(p.x, p.z, 3.4, (e) => E.hit(e, 9, e.x - p.x, e.z - p.z, 1.5, { quiet: true, noNum: f % 2 === 0 }));
    if (f % 30 === 0) { const e = E.nearest(p.x, p.z, f % 60 ? 6 : 1e9), e2 = E.nearest(p.x, p.z, 8, e); o[`near.${depth}.${f}`] = `${e ? e.type + ' ' + num(e.x) : '-'} ${e2 ? e2.type + ' ' + num(e2.x) : '-'} ${E.alive}`; }
    if (f === 780) E.detonateAll(); if (f % 10 === 0) o[`swarm.${depth}.${f}`] = state(W);
  }
  E.spawnBoss(1, 2); step(W, 901); E.clear(); o[`swarm.${depth}.clear`] = state(W) + ' ' + g.scene.n;
}
// ---- 적 탄 무늬 ----
{
  const W = world(700, 5), { E, p } = W;
  for (let f = 0; f < 480; f++) {
    if (f % 48 === 0) switch (f / 48) {
      case 0: E.fan(0, 0, 0.4, 5, 0.2, 6, 10); break; case 1: E.lay(1, 2, 0.8, 0.5, 5, 9); E.lay(1, 3, 0.8, 0.5, 5, 9, 'orb', 1.3); break; case 2: E.curve(0, 0, 1, 5, 9, 0.8, 1); break; case 3: E.burst(2, 1, 0.3, 5, 9, 0.3, 0.6, 8, 4); break;
      case 4: E.burst(2, 1, 0.3, 5, 9, 0.3, 0.6, 5, 4, { kind: 'shell', y: 1.2, aim: true, step: 0.3 }); break; case 5: E.converge(p.x, p.z, 7, 24, 3, 9); break; case 6: E.converge(p.x, p.z, 7, 24, 3, 9, 4, 0.5, 'shell'); break; case 7: E.strike(p.x, p.z, 2, 0.4, 14, 7); break; case 8: E.keep = 0.45; E.ring(0, 0, 20, 5, 9); E.keep = 1; break; case 9: E.ring(0, 0, 20, 5, 9, 'shell', 0.3, 0.8); break;
    }
    step(W, f); if (f % 4 === 0) o[`shots.${f}`] = state(W);
  }
}
// ---- 최종 보스: 두 번 쓰러질 때까지 ----
for (const [bi, kind] of ['titan', 'bastion', 'ren', 'nobody'].entries()) {
  const W = world(800 + bi, 8, 16, 15), { g, E } = W; g.rooms.bossKind = kind; E.spawnBoss(bi, -bi);
  for (let f = 0; f < 6600; f++) {
    step(W, f); const B = E.boss; if (B && f % 20 === 0) E.hit(B, B.maxHp * (B.reborn ? 0.007 : 0.0065), 0.6, 0.8, 5, { crit: f % 60 === 0, quiet: f % 40 === 0 }); if (f % 500 === 499) E.blast(B?.x ?? 0, B?.z ?? 0, 3, 40);
    if (f % 700 === 0) for (const e of [...E.list]) { e.hp = 0; E.kill(e); }
    if (f % 20 === 0 && f < 6600) o[`boss.${kind}.${f}`] = state(W);
  }
}
write('enemies', o);
