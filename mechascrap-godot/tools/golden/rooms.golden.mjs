// 방 만들기(런 전체, 구역 x 배치 x 특수 방)와 방 진행(작전 6종, 위험 요소, 소품, 구역 기믹, 보상, 문)을 같은 씨앗으로 돌려 본다. src/dev/GoldenRooms.cs 와 짝
//  적의 AI, 피해, 폭발, 보스 스폰은 양쪽 똑같은 간단한 흉내로 갈아끼운다 (여기서 보는 것은 rooms / hazards / ops)
import { load, num, geo, write, seed } from './lib.mjs';
const G = globalThis, nop = () => {};
G.window ??= G; G.addEventListener ??= nop; G.location ??= { search: '' }; G.matchMedia ??= () => ({ matches: false });
{ const m = new Map(); G.localStorage = { get length() { return m.size; }, key: (i) => [...m.keys()][i] ?? null, getItem: (k) => (m.has(k) ? m.get(k) : null), setItem: (k, v) => m.set(k, String(v)), removeItem: (k) => m.delete(k), clear: () => m.clear() }; }
const { Rooms, ZONES } = await load('game/rooms.js'), { LAYOUTS } = await load('game/world.js'), { Fx } = await load('game/fx.js'), { Game } = await load('game/main.js'), { Enemies } = await load('game/enemies.js'), { Player } = await load('game/player.js'), { WeaponSystem } = await load('game/weapons.js'), { Scene } = await load('engine/index.js');
const o = {}, S = (v) => (v === null || v === undefined || v === '' ? 'null' : String(v).replaceAll(' ', '_')), N = (...a) => a.map((v) => num(v ?? 0)).join(' '), B = (v) => (v ? '1' : '0');
const sum = (L, f) => num(L.reduce((s, q, i) => s + f(q) * (1 + (i % 13) / 13), 0));
const inst = (m) => { let a = 0, b = 0; for (let i = 0; i < m.count; i++) { for (let k = 0; k < 16; k++) if (k % 4 !== 3) a += m.matrices[i * 16 + k] * (k + 1); for (let k = 0; k < 4; k++) b += m.colors[i * 4 + k] * (k + 1); } return `${m.count} ${num(a)} ${num(b)}`; };
const later = [], realTimeout = G.setTimeout; G.setTimeout = (fn, ms) => { later.push(fn); return later.length; };

function setup(sd, { rookie = false, runs = 3, level = 1, dmgMul = 1, weapons = [] } = {}) {
  seed(sd); const log = [], w = (...a) => log.push(a.map((v) => (typeof v === 'number' ? num(v) : S(v))).join(':')), scene = new Scene();
  const g = Object.assign(Object.create(Game.prototype), { log, scene, engine: { gl: null }, state: 'play', time: 0, frame: 0, chips: 0, pendingCrates: 2, xpNeed: 56, level, rookieRun: rookie, stats: { kills: 0, byWeapon: {} }, seen: new Set(), meta: { data: { life: { runs } } },
    ui: new Proxy({}, { get: (t, n) => (...a) => { if (n === 'banner') w(n, a[0], B(a[1]), a[2]); else if (n === 'toast') w(n, a[0], a[1]); else w(n); } }), sfx: { play: (n, q = {}) => w('sfx', n, q.vol ?? 1, q.pitch ?? 1) },
    addXp: (v) => w('xp', v), offerCards: (k, t) => w('cards', k, t), victory: () => w('victory'), shots: { enemyList: [] }, pickups: { gems: [], gem: (x, z, v) => w('gem', x, z, v) } });
  g.fx = new Fx(scene);
  g.weapons = Object.assign(Object.create(WeaponSystem.prototype), { game: g, list: weapons.map(([lv, evo], i) => ({ id: 'mg', slot: 's' + i, level: lv, evo })) });
  const p = g.player = Object.assign(Object.create(Player.prototype), { game: g, r: 0.65, size: 1, dashT: 0, vx: 0, vz: 0, ex: 0, ez: 0, attackSlow: 0, stats: { dmgMul, maxHp: 100, flying: false }, mech: { root: {} } });
  p.hurt = (d, x, z) => { w('hurt', d, x, z); return true; }; p.heal = (v) => w('heal', v);
  const en = g.enemies = new Enemies(g), R = g.rooms = new Rooms(g);
  const die = (e) => { e.dead = true; g.stats.kills++; if (e.T.loot) e.T.loot(g, e); };
  en.hit = (e, dmg, dx, dz, kn, { noNum = false, stun = 0, launch = 0 } = {}) => { if (e.prop) { R.hazards.hitProp(e, dmg); return; } w('hit', dmg, dx, dz, kn, noNum ? 1 : 0, stun, launch); e.hp -= dmg; e.kx += dx * 0.1; e.kz += dz * 0.1; if (e.hp <= 0 && !e.boss && !e.dead) die(e); };
  en.blast = (x, z, r, dmg, hp = false, delay = 0.06) => { w('blast', x, z, r, dmg, hp ? 1 : 0, delay); en.each(x, z, r, (e) => en.hit(e, dmg, 0, 0, 1)); };
  let fake = -1;
  en.spawnMid = (k, x, z) => { w('mid', k, x, z); en.mids.push({ kind: k }); fake = 60; };
  en.spawnGuardian = (k) => { w('guardian', k); en.guardian = { dead: false, done: false }; fake = 100; };
  en.spawnBoss = (x, z) => { w('boss', x, z); en.boss = { boss: true, x, z, y: 0, r: 2, hp: 5000, maxHp: 5000, kx: 0, kz: 0, spawnT: 9, T: { dmg: 0, fly: 0 } }; fake = 100; };
  const tick = () => { if (fake >= 0 && --fake < 0) { en.mids = []; if (en.guardian) en.guardian.done = true; en.boss = null; } };
  return { g, p, en, R, w, log, die, tick };
}
const cols = (l) => l.map((c) => N(c.x, c.z, c.r) + (c.block ? ' b' : ' -') + (c.prop ? ' p' : ' -') + (c.prize ? ' z' : ' -')).join(' | ');
const mesh = (m) => `${N(...m.position, ...m.rotation, ...m.scale)} ${B(m.visible)} ${N(...m.material.color, m.material.emissive, m.material.opacity)} ${B(m.material.outline)}${B(m.material.castShadow)}`;
const light = (sc) => N(...sc.sun.direction, ...sc.sun.color, sc.sun.intensity, ...sc.ambientSky, ...sc.ambientGround, ...sc.skyColor, ...sc.fog.color);
function dumpRoom(k, { g, p, R }) {
  const H = R.hazards;
  o[k] = `${S(R.zone)} ${S(R.reward)} ${S(R.op)} ${S(R.special)} ${S(R.layout)} ${N(R.hx, R.hz, R.depth, R.duration, R.waveT, R.waves.length, R.pathCuts, R.k0)} ${S(R.phase)} ${B(R.shopped)} ${S(R.lastOp)} ${S(R.lastZone)} ${R.zones.join(',')} ${R.path.length} ${S(g.lowGrav > 1 ? 1 : 0)}`;
  o[k + '.doors'] = [...R.doors, R.entry].map((d) => `${d.side} ${S(d.reward)} ${S(d.op)} ${S(d.zone)} ${B(d.open)}${B(d.entry)} ${N(d.fade, d.x, d.z)} ${mesh(d.barrier)}`).join(' | ');
  o[k + '.col'] = `${R.colliders.length} ${cols(R.colliders)}`; o[k + '.lights'] = `${R.lights.length} ` + R.lights.map((l) => N(...l.position, ...l.color, l.radius, l.intensity)).join(' | ');
  o[k + '.n'] = `${R.meshes.length} ${R.anims.length}`; R.meshes.forEach((m, i) => { o[`${k}.m${i}`] = `${geo(m.geometry)} ${mesh(m)}`; });
  o[k + '.haz'] = H.list.map((h) => `${h.kind} ${N(h.t, h.x, h.z, h.r, h.period, h.warn, h.live, h.tickT, h.half, h.ux, h.uz, h.L, h.W, h.yaw, h.speed, h.off, ...(h.col || [0, 0, 0]))} ${N(...(h.segs || []).flat())} ${N(...(h.tiles || []).flat())}`).join(' | ') || '-';
  o[k + '.areas'] = H.areas.map((a) => N(a.x, a.z, a.r)).join(' | ') || '-'; o[k + '.props'] = H.props.map((e) => `${e.kind} ${N(e.x, e.z, e.r, e.hp, e.maxHp, e.yaw, e.mass, e.spawnT, e.fuse)}`).join(' | ') || '-';
  o[k + '.scene'] = light(g.scene); o[k + '.p'] = `${N(p.x, p.z, p.yaw, p.aimYaw, p.aimGoal)} ${R.prize ? N(R.prize.x, R.prize.z, R.prize.y, ...R.prize.col) : '-'}`; o[k + '.next'] = N(Math.random());
}
const scaleS = (k) => N(k.pw, k.hp, k.swarmHp, k.dmg, k.dens, k.xp, k.bul);

{ // ---- 피해 보고 (타이머가 정말 도는지도) ----
  const s = setup(5); s.R.newRun(); s.R.force = { special: null }; s.g.stats.byWeapon = { mg: 10 }; s.R.enter('start'); s.R.enter('part', 'E', 'survive'); s.g.stats.byWeapon = { mg: 110, saw: 300, other: 900, laser: 50, none: 0 }; s.log.length = 0; s.R.dmgReport(); for (const f of later.splice(0)) f(); o.dmgReport = s.log.slice(-2).join(' ');
}
// ---- 런 전체: 문을 따라 끝까지 ----
for (let r = 0; r < 16; r++) {
  const s = setup(1000 + r * 77, { rookie: r % 5 === 0, runs: r, level: 1 + (r % 4) * 3, dmgMul: r % 3 ? 1 + r * 0.05 : 0, weapons: Array.from({ length: r % 5 }, (_, i) => [1 + ((i + r) % 5), i % 3 === 1]) }); const { R } = s;
  R.newRun(); o[`run${r}`] = `${R.seed} ${R.zones.join(' ')} ${R.bossKind} ${R.depth} ${localStorage.getItem('mechaforge.zones')} ${localStorage.getItem('mechaforge.boss')} ${num(R.power())}`;
  let d = { reward: 'start', side: 'S' };
  for (let i = 0; i <= R.last; i++) {
    R.enter(d.reward, d.side === 'W' ? 'E' : 'N', d.op, d.zone); const k = `run${r}.${i}`; dumpRoom(k, s); s.log.length = 0;
    o[k + '.k'] = `${scaleS(R.scale())} ${num(R.midHp(3.3))} ${num(R.guardHp())} mids ${N(...R.planMids())} exits ${R.rollExits(R.depth).join(' ')}`;
    if (i < R.last) d = R.doors[(r + i) % R.doors.length];
  }
}
// ---- 구역 x 배치, 특수 방 돌아가며 ----
{ const Z = Object.keys(ZONES), L = Object.keys(LAYOUTS), SP = [null, 'dark', 'storm', 'sandstorm', 'press', 'resonance', 'eruption', 'blizzard', 'lowgrav'], RW = ['part', 'system', 'supply', 'xp', 'elite', 'cargo', 'guardian', 'boss', 'workshop']; let n = 0; const s = setup(31); s.R.newRun();
  for (const zone of Z) for (const layout of L) { s.R.seed = 5000 + n * 13; s.R.depth = n % 8; s.R.force = { zone, layout, special: SP[n % 9] }; s.R.enter(RW[(n * 7) % 9], 'WSEN'[n % 4]); dumpRoom(`f.${zone}.${layout}`, s); s.log.length = 0; n++; } }
// ---- 방 진행 ----
function fxState(fx) { return ['sparks', 'smoke', 'trail', 'px', 'pxr'].map((k) => { const L = fx[k].list; return `${L.length} ${sum(L, (q) => q.p[0] + 2 * q.p[1] + 3 * q.p[2])} ${sum(L, (q) => q.size + (q.sizeEnd ?? q.size) + q.life + q.emissive + q.gravity)} ${sum(L, (q) => (q.ramp ? q.ramp.reduce((s, c) => s + c[0] + 2 * c[1] + 3 * c[2], 0) : q.color[0] + q.colorEnd[2]))}`; }).join(' ') + ` ${fx.lights.length} ${sum(fx.lights, (l) => l.position[0] + l.radius + l.intensity * 3)} ${num(fx.trauma)}`; }
const SIMS = [
  ['desert', 'part', 'survive', null, 1, 'open'], ['desert', 'part', 'survive', 'sandstorm', 6, 'pillars'], ['factory', 'supply', 'survive', 'dark', 4, 'cross'], ['factory', 'xp', 'horde', 'press', 3, 'lanes'], ['crystal', 'system', 'control', 'resonance', 4, 'ring'],
  ['foundry', 'part', 'control', 'eruption', 7, 'bunkers'], ['tundra', 'part', 'sabotage', 'blizzard', 5, 'islands'], ['orbital', 'part', 'sabotage', 'lowgrav', 2, 'courts'], ['orbital', 'part', 'survive', 'storm', 7, 'open'], ['tundra', 'elite', 'duel', null, 6, 'split'],
  ['foundry', 'elite', 'duel', null, 3, 'zigzag'], ['desert', 'cargo', 'raid', null, 4, 'spiral'], ['crystal', 'cargo', 'raid', null, 1, 'gates'], ['factory', 'guardian', null, null, 2, 'open'], ['crystal', 'guardian', null, null, 5, 'open'], ['orbital', 'boss', null, null, 8, 'open'], ['foundry', 'start', null, null, 0, 'open'],
  ['foundry', 'part', 'survive', null, 7, 'gates'], ['tundra', 'xp', 'survive', null, 3, 'courts'], ['orbital', 'supply', 'horde', null, 6, 'spiral'], ['factory', 'part', 'control', null, 2, 'islands'], ['desert', 'part', 'horde', 'sandstorm', 3, 'open'], ['crystal', 'part', 'survive', null, 6, 'zigzag'], ['tundra', 'part', 'horde', 'storm', 5, 'pillars'],
];
SIMS.forEach(([zone, reward, op, special, depth, layout], n) => {
  const s = setup(700 + n * 31, { level: 1 + depth, dmgMul: 1 + depth * 0.1, weapons: [[3, false], [2, n % 2 === 1]] }), { g, p, en, R, w, log, die, tick } = s, dt = 0.05, k = `sim${n}`;
  R.newRun(); R.seed = 9000 + n * 101; R.depth = depth - 1; R.force = { zone, layout, special, op: op || undefined }; en.k = { ...R.scale() }; R.enter(reward, n % 2 ? 'N' : 'E'); dumpRoom(k, s); p.stats.flying = n % 7 === 5;
  const C = { p, g, dt };
  for (let f = 0; f < 1500; f++) {
    g.time += dt; g.frame++; if (f % 16 === 0) en.k = { ...R.scale() }; tick();
    // 플레이어: 돌아다니다가 거점, 보상, 문으로
    let tx = Math.sin(f * 0.021 + n) * R.hx * 0.8, tz = Math.cos(f * 0.017) * R.hz * 0.8; const P = R.prize, D = R.doors[n % R.doors.length];
    if (R.op === 'control' && R.phase === 'fight' && R.cp < 3 && f % 300 < 260) { tx = R.points[R.cp].x; tz = R.points[R.cp].z; }
    if (P && !P.taken && n % 5 !== 3) { tx = P.x; tz = P.z; } if (R.phase === 'exits') { const u = D.side === 'W'; tx = u && Math.abs(p.z) < 0.5 ? -R.hx - 3 : u ? -R.hx + 2.5 : 0; tz = u ? 0 : Math.abs(p.x) < 0.5 ? -R.hz - 3 : -R.hz + 2.5; }
    const dx = tx - p.x, dz = tz - p.z, d = Math.hypot(dx, dz) || 1, v = Math.min(6, d / dt); p.vx = dx / d * v; p.vz = dz / d * v; p.x += (p.vx + p.ex) * dt; p.z += (p.vz + p.ez) * dt; p.ex *= 0.8; p.ez *= 0.8; p.dashT = f % 97 < 5 ? 0.1 : 0; p.attackSlow = Math.max(0, p.attackSlow - dt); R.clamp(p, p.r, true);
    // 적: 예고된 것 중 몇 개만 스폰, 단순 추격
    if (f % 10 === 0) { for (const q of en.pending.slice(0, 3)) for (let i = 0; i < Math.min(2, q.n ?? 1); i++) { const e = en.spawn(q.type, q.x + i * 0.4, q.z, { elite: !!q.elite, affix: q.elite ? ['swift'] : null }); if (e) e.spawnT = 0.2; } en.pending = []; }
    en.grid.clear(); for (const e of en.list) en.grid.insert(e); R.hazards.insertProps(en.grid);
    for (const e of en.list) { if (e.dead) continue; e.spawnT += dt; const ex = p.x - e.x, ez = p.z - e.z, ed = Math.hypot(ex, ez) || 1; Object.assign(C, { dx: ex, dz: ez, d: ed, mx: ex / ed, mz: ez / ed, sp: e.speed }); if (e.type === 'cargo' || e.type === 'beacon') e.T.ai(en, e, C); e.x += (C.mx * C.sp + e.kx) * dt; e.z += (C.mz * C.sp + e.kz) * dt; e.kx *= 0.85; e.kz *= 0.85; e.stun = Math.max(0, e.stun - dt); R.clamp(e, e.r); e.x = Math.round(e.x * 1e6) / 1e6; e.z = Math.round(e.z * 1e6) / 1e6; } // 마지막 자리 오차가 부딪힐 때마다 커지지 않게 끊는다
    if (f % 9 === 4 && en.list.length > 2) { const e = en.list[f % en.list.length]; if (!e.dead) die(e); } if (en.list.length > 60) for (const e of en.list.slice(0, 20)) if (!e.dead && e.type !== 'beacon' && e.type !== 'cargo') die(e);
    if (R.op === 'horde' && f % 5 === 0) g.stats.kills += 25;
    // 적 탄
    if (f % 6 === 0) { const a = f * 0.37; g.shots.enemyList.push({ x: Math.sin(f) * 4, y: 1, z: Math.cos(f * 1.3) * 4, vx: Math.sin(a) * 7, vz: Math.cos(a) * 7 }); if (g.shots.enemyList.length > 30) g.shots.enemyList.shift(); } for (const q of g.shots.enemyList) { q.x += q.vx * dt; q.z += q.vz * dt; }
    const info = R.opInfo(), pins = R.pins(); R.update(dt); en.list = R.phase === 'fight' ? en.list.filter((e) => !e.dead) : [];
    g.fx.update(dt, dt); for (const q of g.scene.particles) q.update(dt);
    if (f % 15 === 0 || g.state !== 'play') {
      const H = R.hazards, X = `${k}.${f}`;
      o[X] = `${R.phase} ${N(R.acc, R.roomT, R.waveT, R.animT)} ${[...R.marks].join(',') || '-'} info ${info ? `${N(info[0])} ${S(info[1])} ${S(info[2])}` : '-'} pins ${pins.map((q) => `${N(q.x, q.y, q.z)} ${S(q.label)} ${q.color}`).join(' ') || '-'} doors ${R.doors.map((q) => `${N(q.fade, q.barrier.material.opacity)} ${B(q.barrier.visible)}`).join(' ')} prize ${R.prize ? `${N(R.prize.x, R.prize.y, R.prize.z, R.prize.t)} ${B(R.prize.taken)} ${mesh(R.prize.glow)}` : '-'} op ${N(R.target, R.cp, R.bDead, R.total, R.spawned, R.mids, R.midDone, R.nextT, R.caught, R.cargoTotal, ...(R.op === 'control' ? R.points.map((q) => q.fill) : []))} ${B(R.cpSlow)} n ${en.list.length} ${sum(en.list, (e) => e.x + 2 * e.z + e.hp * 0.01 + e.kx + e.stun)} col ${R.colliders.length} kills ${num(g.stats.kills)} chips ${g.chips}`;
      o[X + '.h'] = `${H.list.map((h) => `${N(h.t, h.tick, h.off)} ${B(h.on)} ${h.mesh ? N(...h.mesh.material.color) : '-'}`).join(' | ') || '-'} props ${H.props.length} ${sum(H.props, (e) => e.hp + e.fuse + e.flash)} strikes ${H.strikes.length} ${sum(H.strikes, (q) => q.x + q.z + q.t)} ${N(H.gust, H.gustT, H.windA, H.strikeT, H.reso, H.freezeT, H.ringR, H.dark)} inst ${Object.values(H.inst).map((I) => `${inst(I.body)} ${I.glow ? inst(I.glow) : '-'}`).join(' ')} ${inst(H.chev)} ${inst(H.band)}`;
      o[X + '.s'] = `${light(g.scene)} L ${R.lights.length} ${sum(R.lights, (l) => l.position[0] + l.position[2] + l.intensity)} p ${N(p.x, p.z, p.ex, p.ez, p.attackSlow)} fx ${fxState(g.fx)} shots ${g.shots.enemyList.length} rnd ${N(Math.random())}`;
      if (R.op === 'control') o[X + '.cp'] = R.cpMesh.map((m) => `${mesh(m.ring)} ${mesh(m.disc)} ${mesh(m.beam)}`).join(' | ');
      o[X + '.log'] = log.splice(0).join(' ') || '-';
    }
    if (g.state !== 'play') break;
  }
});
G.setTimeout = realTimeout;
write('rooms', o);
