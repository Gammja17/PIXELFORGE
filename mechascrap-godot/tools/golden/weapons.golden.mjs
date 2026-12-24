// 무기 도형 + 무기 하나하나를 가짜 전장에서 같은 씨앗으로 돌려 본 상태 (src/dev/GoldenWeapons.cs 와 짝)
//  적의 hit/blast 와 player.hurt 는 적기만 한다. 조준, 찾기(each/nearest), 이펙트는 진짜를 쓴다
//  내보내지 않은 도형 함수도 보려고 원본을 build/golden/srcw 에 베껴 끝에 export 를 붙여 읽는다
import fs from 'node:fs';
import { geo, num, write, seed, SRC } from './lib.mjs';
const G = globalThis, nop = () => {};
G.window ??= G; G.addEventListener ??= nop; G.location ??= { search: '' }; G.matchMedia ??= () => ({ matches: false });
{ const m = new Map(); G.localStorage ??= { get length() { return m.size; }, key: (i) => [...m.keys()][i] ?? null, getItem: (k) => (m.has(k) ? m.get(k) : null), setItem: (k, v) => m.set(k, String(v)), removeItem: (k) => m.delete(k), clear: () => m.clear() }; }
const TMP = new URL('../../build/golden/srcw/', import.meta.url);
fs.rmSync(TMP, { recursive: true, force: true }); fs.mkdirSync(TMP, { recursive: true }); fs.writeFileSync(new URL('package.json', TMP), '{"type":"module"}');
for (const d of ['game', 'engine']) fs.cpSync(new URL(d, SRC), new URL(d, TMP), { recursive: true });
fs.appendFileSync(new URL('game/weapons.js', TMP), '\nexport const __w = { rodGeo, beamGeo, sawGeo, mineGeo, discGeo, haloGeo, shellGeo, smearGeo, isManual };\n');
fs.appendFileSync(new URL('game/enemies.js', TMP), '\nexport const __Grid = Grid;\n');
const load = (p) => import(new URL(p, TMP));
const { Shots, WeaponSystem, WEAPONS, EVOLUTIONS, slotArc, lvOf, __w } = await load('game/weapons.js'), { Enemies, __Grid } = await load('game/enemies.js'), { Player } = await load('game/player.js'), { Fx } = await load('game/fx.js'), { Game } = await load('game/main.js'), { buildMech } = await load('game/parts.js'), { PixelCamera, Scene } = await load('engine/index.js'), o = {};

// ---- 도형과 순수 함수 ----
for (const k of ['rodGeo', 'beamGeo', 'sawGeo', 'mineGeo', 'discGeo', 'haloGeo', 'shellGeo']) o[k] = geo(__w[k]());
for (const s of [0.05, 0.4, 1, 1.75]) for (const [i, c] of [[1, 1, 1], [1, 0.5, 0.12], [0.45, 0.68, 1]].entries()) for (const t of [0.13, 0.3, 0.4]) o[`smearGeo.${s}.${i}.${t}`] = geo(__w.smearGeo(s, c, t));
o['smearGeo.cache'] = __w.smearGeo(1.004, [1, 1, 1], 0.4) === __w.smearGeo(1, [1, 1, 1], 0.4);
for (const id of Object.keys(WEAPONS)) { for (const slot of ['armR', 'armL', 'shR', 'back', 'hpL']) o[`isManual.${id}.${slot}`] = __w.isManual({ id, slot }) + ' ' + slotArc(slot); for (const [lv, evo] of [[1, false], [3, false], [5, false], [5, true]]) { if (evo && !EVOLUTIONS[id]) continue; const W = Object.create(WeaponSystem.prototype); W.list = [{ id, slot: 'armR', level: lv, evo }]; o[`vk.${id}.${lv}.${evo}`] = `${num(W.vk(id))} ${num(W.vk('nope'))} ${num(W.vk(null))} ${W.primaryKind} ${W.specialName.replaceAll(' ', '_')} ${W.isManualId(id)}`; } }

// ---- 전장 ----
const sum = (L, f) => num(L.reduce((s, q, i) => s + f(q) * (1 + (i % 13) / 13), 0));
const inst = (m) => { let a = 0, b = 0; for (let i = 0; i < m.count; i++) { for (let k = 0; k < 16; k++) if (k % 4 !== 3) a += m.matrices[i * 16 + k] * (k + 1); for (let k = 0; k < 4; k++) b += m.colors[i * 4 + k] * (k + 1); } return `${m.count} ${num(a)} ${num(b)}`; };
const v3 = (a) => num(a[0] + 2 * a[1] + 3 * a[2]), mesh = (m) => (m.visible ? [m.position, m.rotation, m.scale, m.material.color].map(v3).join(' ') + ' ' + num(m.material.opacity) : '-');
const TYPES = [{ mass: 1 }, { mass: 3 }, { mass: 8, anchor: true }, { mass: 1, mine: true }, {}];
function world(name, list, st = {}, opt = {}) {
  seed(opt.seed ?? 5); const scene = new Scene(), log = [0, 0, 0, 0], sfx = [0, 0];
  const cam = new PixelCamera(); cam.yaw = Math.PI / 4; cam.pitch = 0.78; cam.distance = 60; cam.viewHeight = 9; cam.update(480, 270);
  const g = Object.assign(Object.create(Game.prototype), { scene, state: 'play', time: 0, frame: 0, hitStopT: 0, slowT: 0, level: opt.level ?? 3, dmgSrc: null, autoAtk: !!opt.auto, attract: false, engine: { camera: cam, time: 0 }, ctl: { attack: false, attackPressed: false, special: false }, rooms: { hx: 12, hz: 10, hazards: {} } });
  let sn = 0; g.sfx = { play: (n, q = {}) => { sn++; sfx[0]++; sfx[1] += (n.length + (q.vol ?? 1) * 3 + (q.pitch ?? 1) * 7) * (1 + (sn % 7) / 7); } };
  const fx = g.fx = new Fx(scene); fx.camera = cam; const shots = g.shots = new Shots(g), ws = g.weapons = new WeaponSystem(g);
  const en = g.enemies = Object.create(Enemies.prototype); Object.assign(en, { game: g, list: [], grid: new __Grid(), boss: null, wreck: null }); let hn = 0;
  const put = (k, ...a) => { hn++; log[k]++; log[3] += a.reduce((s, v, i) => s + v * (i + 1), 0) * (1 + (hn % 11) / 11); };
  en.hit = (e, dmg, dx, dz, kn, { crit = false, quiet = false, noNum = false, launch = 0, stun = 0 } = {}) => { if (e.dead) return; put(0, e.id, dmg, dx, dz, kn, +crit, +quiet, +noNum, launch, stun); e.hp -= dmg; if (!e.T.anchor) { e.x += dx * kn * 0.01; e.z += dz * kn * 0.01; } if (e.hp <= 0) e.dead = true; };
  en.blast = (x, z, r, dmg, hp = false, delay = 0.06) => put(1, x, z, r, dmg, +hp, delay);
  const loadout = { legs: 'walker', frame: 'standard', head: 'vfin', paint: 'rx', weapons: list, modules: {}, sets: [], transcend: false };
  const p = g.player = Object.create(Player.prototype); Object.assign(p, { game: g, x: 0, z: 0, r: 0.65, hit: opt.hit ?? 0, size: opt.size ?? 1, yaw: 0.4, moveYaw: 0.4, moveMag: 0, mouseActive: false, mouseYaw: 0, ex: 0, ez: 0, dashT: 0, dashId: 0, dashDir: [0.6, 0.8], aimGoal: 0, aimHold: 0, attackSlow: 0, recoil: 0, sw: { t: 0, rel: 0, spin: 0, k: 1, dir: 1, fin: false, fist: false, slot: 'armR', tiltK: 0 }, mech: buildMech(loadout) });
  p.stats = { dmgMul: 1.1, rateMul: 1, rangeMul: 1, areaMul: 1, crit: 0.2, pierce: 0, specialCd: 1.1, autoFire: false, transcend: false, ...st, sets: new Set(st.sets || []) };
  p.hurt = (d, x, z) => { put(0, d, x, z); return hn % 3 !== 0; };
  ws.reset(); ws.list = list;
  { const fire = ws.fire; ws.fire = (w, yaw, mul) => { g.dmgSrc = w.id; fire.call(ws, w, yaw, mul); }; }   // runhooks.js 처럼 쏜 무기를 적는다 (연출 배율 vk 가 달라진다)
  for (let i = 0; i < (opt.n ?? 46); i++) en.list.push({ id: i, T: TYPES[i % 11 === 10 ? 3 : i % 9 === 8 ? 2 : i % 5 === 4 ? 4 : i % 2], x: Math.sin(i * 2.4) * (1.5 + i * 0.22), z: Math.cos(i * 2.4) * (1.5 + i * 0.2), y: i % 6 === 0 ? 0.9 : 0, r: 0.35 + (i % 4) * 0.2, hp: 60 + (i * 37) % 200, spawnT: i % 13 === 12 ? 0.1 : 1, dead: false, under: i % 17 === 16, ctrl: i % 19 === 18, kx: 0, kz: 0, stun: 0, mass: i % 7 === 6 ? 4 : 0 });
  for (let f = 0; f < (opt.frames ?? 200); f++) {
    const dt = f % 50 === 49 ? 0 : 1 / 60 * (f % 3 === 2 ? 1.4 : 1); g.frame = f; g.time += dt; g.engine.time = g.time;
    p.x = Math.sin(f * 0.02) * 2; p.z = Math.cos(f * 0.017) * 2 - 2; p.moveYaw = f * 0.03; p.moveMag = f % 80 < 40 ? 1 : 0; p.yaw = f * 0.021; if (opt.mouse) { p.mouseActive = f % 60 < 30; p.mouseYaw = -f * 0.05; }
    p.dashT = opt.dash && f % 45 < 8 ? 0.1 : 0; if (opt.dash && f % 45 === 0) p.dashId++;
    p.mech.root.position = [p.x, 0, p.z]; p.mech.root.rotation = [0, p.yaw, 0]; p.mech.root.updateWorld();
    for (const e of en.list) { e.x += Math.sin(f * 0.05 + e.id) * 0.03; e.z += Math.cos(f * 0.04 + e.id * 1.7) * 0.03; if (e.dead && (f + e.id) % 20 === 0) { e.dead = false; e.hp = 90; } }
    const live = en.list.filter((e) => !e.dead), all = en.list; en.list = live; en.grid.clear(); for (const e of live) en.grid.insert(e);
    const ctl = g.ctl = { attack: !opt.auto && f % 90 < 70, attackPressed: !opt.auto && f % 90 === 75, special: f % 95 === 40 };
    if (opt.enemyShots) for (let i = 0; i < 3; i++) { const a = f * 0.37 + i * 2.1; shots.enemyShot(p.x + Math.sin(a) * 6, 1, p.z + Math.cos(a) * 6, -Math.sin(a + 0.1) * 5, -Math.cos(a + 0.1) * 5, 5 + i, i ? 'orb' : undefined); }
    if (opt.mines && f < 40) shots.mine({ x0: 0, z0: 0, y0: 1, x: f * 0.2 - 4, z: f * 0.1, dmg: 10, aoe: 2, chain: f % 2 === 0 });
    if (opt.fewer && f === 0) ws.syncBits();
    if (opt.oc && f % 25 === 0) ws.overclock(); if (f === 150 && opt.cut) { ws.cancelCombo(); shots.clear(); ws.hideSwings(); if (opt.fewer) ws.list[0].level = 1; ws.syncBits(); } if (f === 190 && opt.cut) ws.hideOrbitals();
    ws.update(dt, ctl); shots.update(dt); fx.update(dt, dt); for (const q of scene.particles) q.update(dt);
    en.list = all;
    if (f % 10 === 9) o[`${name}.${f}`] = [`hit ${log.map(num).join(' ')} sfx ${sfx.map(num).join(' ')} src ${g.dmgSrc} stop ${num(g.hitStopT)}`,
      `p ${[p.ex, p.ez, p.aimGoal, p.aimHold, p.attackSlow, p.recoil, p.sw.tiltK, p.sw.rel, p.sw.spin, p.sw.k, p.sw.dir].map(num).join(' ')} ${p.sw.slot} ${+p.sw.fin}${+p.sw.fist}`,
      `ws ${[ws.combo, ws.comboT, ws.swingLock, ws.specialT, ws.barrage, ws.artT ?? -1, ws.zapT ?? -1, ws.burns.size, ws.waves.length, ws.bitT].map(num).join(' ')} ${ws.fistSwing ? num(ws.fistSwing.swing) : '-'}`,
      ...ws.list.map((w) => `w ${w.id} ${[w.cd, w.kick, w.pump ?? 0, w.swing ?? -1, w.trackYaw ?? 0, w.trackT ?? -9, w.fireT ?? -9, w.ocT ?? -9, w.ang ?? 0, w.echo ?? 0, w.again ?? 0].map(num).join(' ')}`),
      `burn ${sum([...ws.burns], ([e, b]) => e.id + b.t + b.dps + b.tick)} en ${sum(all, (e) => e.x + e.z + e.hp + e.kx + e.kz + e.stun)}`,
      `sh ${shots.list.length} ${sum(shots.list, (s) => s.x + s.y * 2 + s.z * 3 + s.vx + s.vz + s.dmg + s.life + s.pierce)} es ${shots.enemyList.length} ${sum(shots.enemyList, (s) => s.x + s.z * 2 + s.life)} ${num(shots.danger || 0)}`,
      `fld ${[shots.mines, shots.discs, shots.wells, shots.lobs, shots.harpoons, shots.drills].map((L) => `${L.length} ${sum(L, (q) => q.x + q.z * 2 + q.t + (q.dmg ?? q.dps))}`).join(' ')}`,
      'mesh ' + [...Object.values(shots.shotMesh), shots.harpoonMesh, shots.linkMesh, shots.drillMesh, shots.missileMesh, shots.enemyCore, shots.enemyShell, shots.enemyMesh, shots.enemyShadow, shots.mineMesh, shots.haloMesh, shots.discMesh, shots.wellMesh, shots.wellCore, shots.lobMesh, ws.sawMesh].map(inst).join(' '),
      'beam ' + shots.beams.map((b) => mesh(b.m) + ' ' + mesh(b.core)).join(' ') + ' tur ' + ws.turretBeams.map((b) => mesh(b.m) + ' ' + mesh(b.core)).join(' '), 'smear ' + ws.smears.map((s) => mesh(s.m)).join(' '), 'bits ' + ws.bits.map((b) => `${mesh(b.mesh)} ${num(b.cd)}`).join(' '),
      'slot ' + list.map((w) => { const s = p.mech.slotInfo[w.slot]; return s ? v3(s.inner.scale) + ' ' + v3(s.inner.rotation) : '-'; }).join(' '),
      `fx ${['sparks', 'smoke', 'trail', 'px', 'pxr'].map((k) => `${fx[k].list.length} ${sum(fx[k].list, (q) => q.p[0] + 2 * q.p[1] + 3 * q.p[2] + q.size + q.life)}`).join(' ')} ${fx.lights.length} ${fx.flashes.length} ${fx.shocks.length} ${fx.numbers.length} ${num(fx.trauma)}`, 'rnd ' + num(Math.random())].join(' ');
  }
}
const W = (id, slot, level = 1, evo = false) => ({ id, slot, level, cd: 0, ...(evo ? { evo } : {}) });
const HOME = { arm: 'armR', shoulder: 'shR', hip: 'hpR', back: 'back' };
for (const id of Object.keys(WEAPONS)) for (const [lv, evo] of [[1, false], [5, false], [5, true]]) { if (evo && !EVOLUTIONS[id]) continue; world(`run.${id}.${lv}${evo ? 'e' : ''}`, [W(id, HOME[WEAPONS[id].prefer], lv, evo)], evo ? { areaMul: 1.3, rangeMul: 1.2, rateMul: 1.4 } : {}, { cut: lv === 5 }); }
world('fist', [], {}, { size: 1.3, level: 6 }); world('fist.auto', [], { autoFire: true }, { auto: true });
world('saber.blade', [W('saber', 'armR', 4), W('mg', 'armL', 3)], { sets: ['blade'] }, { dash: true, mouse: true }); world('saber.photon', [W('saber', 'armR', 5, true)], { sets: ['blade'] }, { auto: true });
world('rail', [W('laser', 'armR', 5), W('gauss', 'shR', 5)], { sets: ['railgun'] }, { oc: true }); world('art', [W('cannon', 'shR', 5, true), W('missile', 'shL', 4), W('mg', 'armR', 2)], { sets: ['artillery'] }, { oc: true });
world('hive', [W('funnel', 'back', 4), W('mg', 'armR', 5, true)], { sets: ['hive'], pierce: 2 }, { cut: true, enemyShots: true }); world('zap', [W('rod', 'armR', 5, true), W('saw', 'hpR', 5, true), W('turret', 'back', 5, true)], { transcend: true, sets: ['blade', 'artillery'] }, { dash: true, enemyShots: true, hit: 0.5, size: 1.4 });
world('arms.off', [W('shotgun', 'shR', 5), W('laser', 'shL', 3), W('flamer', 'back', 4), W('saber', 'hpR', 2), W('rod', 'hpL', 2)], {}, { oc: true, enemyShots: true }); world('auto', [W('flamer', 'armR', 3), W('shotgun', 'armL', 3), W('drill', 'hpR', 5), W('harpoon', 'shR', 4), W('frost', 'back', 5), W('ricochet', 'hpL', 5)], { autoFire: true, rateMul: 2 }, { auto: true, frames: 300 });
// 빈 방 (포격 자리, 지뢰 수명), 오래 도는 중력 우물, 비트 줄이기
world('empty', [W('mine', 'hpR', 5), W('gauss', 'shR', 1)], { sets: ['artillery'], transcend: true }, { n: 0, frames: 1000, mines: true }); world('well', [W('gravity', 'back', 5), W('gravity', 'shR', 5, true)], {}, { frames: 600 });
world('bits', [W('funnel', 'back', 5), W('mg', 'shR', 4), W('cluster', 'shL', 5)], {}, { cut: true, fewer: true, n: 12 });
write('weapons', o);
