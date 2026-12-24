// Fx, Pickups, Meta 를 같은 씨앗과 같은 순서로 돌려 본다 (src/dev/GoldenFxMeta.cs 와 짝)
import { load, num, write, seed } from './lib.mjs';
const G = globalThis, nop = () => {};
G.window ??= G; G.addEventListener ??= nop; G.location ??= { search: '' }; G.matchMedia ??= () => ({ matches: false });
{ const m = new Map(); G.localStorage = { get length() { return m.size; }, key: (i) => [...m.keys()][i] ?? null, getItem: (k) => (m.has(k) ? m.get(k) : null), setItem: (k, v) => m.set(k, String(v)), removeItem: (k) => m.delete(k), clear: () => m.clear() }; }
const { Fx } = await load('game/fx.js'), { Pickups } = await load('game/pickups.js'), M = await load('game/meta.js'), { Game } = await load('game/main.js'), { freeSlot } = await load('game/upgrades.js'), { PixelCamera } = await load('engine/index.js'), o = {};
const sum = (L, f) => num(L.reduce((s, q, i) => s + f(q) * (1 + (i % 13) / 13), 0));
const scene = () => ({ particles: [], lights: [], n: 0, add(m) { this.n++; return m; }, remove() { this.n--; } });
const inst = (m) => { let a = 0, b = 0; for (let i = 0; i < m.count; i++) { for (let k = 0; k < 16; k++) if (k % 4 !== 3) a += m.matrices[i * 16 + k] * (k + 1); for (let k = 0; k < 4; k++) b += m.colors[i * 4 + k] * (k + 1); } return `${m.count} ${num(a)} ${num(b)}`; };
function fxState(fx) {
  return [...['sparks', 'smoke', 'trail', 'px', 'pxr'].map((k) => { const L = fx[k].list; return `${k} ${L.length} ${sum(L, (q) => q.p[0] + 2 * q.p[1] + 3 * q.p[2])} ${sum(L, (q) => q.size + q.sizeEnd + q.life + q.emissive + q.gravity)} ${sum(L, (q) => (q.ramp ? q.ramp.reduce((s, c) => s + c[0] + 2 * c[1] + 3 * c[2], 0) : q.color[0] + q.colorEnd[2]))}`; }),
    `lights ${fx.lights.length} ${sum(fx.lights, (l) => l.position[0] + l.radius + l.intensity * 3 + l.age)}`, `trauma ${num(fx.trauma)}`, `num ${fx.numbers.length} ${sum(fx.numbers, (q) => q.p[0] + q.p[1] + q.p[2] + q.sum + q.life + (q.big ? 5 : 0))} ${fx.numbers.map((q) => q.text).join(',') || '-'}`,
    `debris ${inst(fx.debrisMesh)}`, `scorch ${inst(fx.scorch)}`, `flash ${Object.values(fx.flashMesh).map(inst).join(' ')}`, `shock ${inst(fx.shockMesh)}`].join(' ');
}
{ // ---- Fx: 프레임마다 다른 효과 ----
  seed(7); const s = scene(), fx = new Fx(s), cam = new PixelCamera(); cam.yaw = Math.PI / 4; cam.pitch = 0.78; cam.distance = 60; cam.viewHeight = 9; cam.update(480, 270); fx.camera = cam; let late = 0; const keys = [{}, {}, {}];
  const C = [[1, 0.6, 0.2], [0.4, 0.8, 1], [1, 1, 1], [0.9, 0.2, 0.7]], kinds = ['cross', 'fan', 'blast', 'ring', 'star', 'vent'], shapes = ['star4', 'star8', 'burst', 'hex', 'streak'];
  for (let f = 0; f < 420; f++) {
    const c = C[f % 4], x = Math.sin(f * 0.7) * 6, z = Math.cos(f * 0.31) * 6, P = [x, 1 + (f % 3) * 0.3, z];
    if (f === 100) fx.shakeScale = 1; if (f === 200) { fx.floor = [0.5, 0.3, 0.2]; fx.extraLights = [{ position: [0, 0, 0] }]; } if (f === 300) fx.clearMarks(); if (f === 330) fx.timeScale = 0.3;
    if (f < 380) switch (f % 21) {
      case 0: fx.flash(P, x, kinds[(f / 21 | 0) % 6], c, 1 + (f % 5) * 0.2, 0.1); break; case 1: fx.shock(x, z, 2 + (f % 4), c); break; case 2: fx.ring(x, 0.1, z, 1 + (f % 6), c, 0.1 + (f % 4) * 0.1); break;
      case 3: fx.shrapnel(P, 5, [c, [0, 0, 0]], { speed: [3, 4], dir: [1, -0.5], spread: 1 }); break; case 4: fx.fireball(P, 0.5 + (f % 4) * 0.4); break; case 5: fx.starPx(P, f % 2 ? 8 : 4, c, 1.5, 0.2, 0.3); break;
      case 6: fx.impact(P, c, 1 + (f % 3)); break; case 7: fx.slashArc(x, 1, z, 2.5, 0.4, -1.9, c, 0.16, -1, 3); break; case 8: fx.rise(x, z, 1.2, c, 12); break; case 9: fx.gather(P, 2, c); break;
      case 10: fx.explosion(x, 0.5, z, 0.5 + (f % 5) * 0.6, { color: c, debris: [0.2, 0.3, 0.4] }); break; case 11: fx.explosion(3, 0.5, 3, 1); fx.explosion(3, 0.5, 3.4, 1); fx.explosion(3.2, 0.5, 3, 1); fx.explosion(3, 0.5, 3, 1); break;
      case 12: fx.pop(x, 0.4, z); fx.pop(x, 0.4, z, c); break; case 13: fx.muzzle(P, [0.6, 0, 0.8]); fx.muzzle(P, [0, 0, 1], c, 2.5); break; case 14: fx.flare(P, shapes[(f / 21 | 0) % 5], c, 2.6, 0.3); fx.flare(P, 'star8', c, 1, 0.1, { rot: 0.5 }); break;
      case 15: fx.streaks(P, 4, c, { dir: [0.3, 0.9], spread: 0.6, speed: [8, 9] }); fx.streaks(P, 3, c); break; case 16: fx.hitSpark(P); fx.hitSpark(P, c, 9, [1, 0]); break; case 17: fx.dust(x, z, 3); break; case 18: fx.chunk(x, 1, z, c); fx.addTrauma(0.3); break;
      case 19: fx.after(0.2, () => { late++; fx.ring(0, 0, 0, 1, c); }); break; case 20: fx.scorchMark(x, z, 2); fx.scorchMark(x + 0.1, z, 2); break;
    }
    if (f < 380) { fx.number(P, 3 + (f % 40), { color: c, big: f % 3 === 0, key: f % 5 ? keys[f % 3] : null, pin: f % 31 === 0 }); fx.number(P, 0.3); }
    fx.update(1 / 60 * fx.timeScale, 1 / 60); for (const q of s.particles) q.update(1 / 60);
    if (f % 6 === 0) o['fx.' + f] = `${late} ${s.lights.length} ${fxState(fx)}`;
  }
}
{ // ---- Pickups ----
  seed(11); const s = scene(), log = [], w = (...a) => log.push(a.map((v) => (typeof v === 'number' ? num(v) : String(v).replaceAll(' ', '_'))).join(':'));
  const g = Object.assign(Object.create(Game.prototype), { chips: 0, slowT: 0, scene: s, state: 'play', time: 0, xp: 5, xpNeed: 56, pendingCrates: 0, player: { x: 0, z: 0, r: 0.65, stats: { magnet: 2.4, maxHp: 100 }, loadout: { paint: 'rx', modules: { armor: 1 } }, heal: (v) => w('heal', v) },
    weapons: { list: [{ id: 'saw', level: 4, slot: 'back' }, { id: 'mine', level: 5, slot: 'hpR' }], get(id) { return this.list.find((w) => w.id === id); } }, salvageInstall: (k, id, p) => w('install', k, id, ...p), addXp: (v) => w('xp', v), 
    ui: { toast: (t, i) => w('toast', t, i), banner: (t, a, i) => w('banner', t, i) }, sfx: { play: (n, q = {}) => w('sfx', n, q.vol ?? 1, q.pitch ?? 1) } });
  const fx = g.fx = new Fx(s), P = new Pickups(g), kinds = ['kit', 'magnet', 'core', 'crate'];
  for (let f = 0; f < 900; f++) {
    const p = g.player; p.x = Math.sin(f * 0.01) * 7; p.z = Math.cos(f * 0.013) * 7;
    if (f < 200) for (let i = 0; i < 3; i++) P.gem(Math.sin(f * 1.7 + i) * 9, Math.cos(f * 0.9 + i * 2) * 9, 1 + ((f + i) % 11) * 3);
    if (f % 40 === 0) P.drop(kinds[(f / 40) % 4], Math.sin(f) * 5, Math.cos(f) * 5);
    if (f % 90 === 30) for (const [k, id] of [['weapon', 'saw'], ['module', 'armor'], ['weapon', 'mine'], ['module', 'booster'], ['weapon', 'mg'], ['weapon', 'saw']]) w('salv', P.salvage(k, id, Math.sin(f * 3 + id.length) * 6, Math.cos(f * 2) * 6, 'elite', f % 180 === 30));
    if (f === 700) g.pendingCrates = 0; if (f === 500) g.state = 'install'; if (f === 560) g.state = 'play';
    P.update(1 / 60); fx.update(1 / 60, 1 / 60); for (const q of s.particles) q.update(1 / 60);
    if (f % 10 === 0) o['pick.' + f] = `${s.n} ${g.chips} ${g.slowT} ${g.pendingCrates} gems ${P.gems.length} ${sum(P.gems, (q) => q.x + q.y + q.z + q.value + q.t)} items ${P.items.length} ${sum(P.items, (q) => q.x + q.y + q.z + q.t)} parts ${P.parts.length} ${sum(P.parts, (q) => q.x + q.y + q.z + q.t + q.spin)} ${P.parts.map((q) => q.label.replaceAll(' ', '_') + q.badge.replaceAll(' ', '_')).join(',') || '-'} ${inst(P.gemMesh)} ${inst(P.frameMesh)} ${Object.values(P.itemMesh).map(inst).join(' ')} ${log.splice(0).join(' ') || '-'} ${sum(fx.sparks.list, (q) => q.p[0] + q.p[1])} ${fx.trail.list.length}`;
  }
  P.clear(); o['pick.clear'] = `${s.n} ${P.gems.length} ${P.items.length} ${P.parts.length}`;
}
for (let i = 0; i < 200; i++) { const all = ['armR', 'armL', 'shR', 'shL', 'back', 'hpR', 'hpL']; o['slot.' + i] = String(freeSlot(all.filter((q, j) => (i >> j) & 1).map((slot) => ({ slot })), ['arm', 'shoulder', 'hip', 'back', 'x'][i % 5])); }
{ // ---- Meta: 이전, 해금, 연구, 런 종료, 내보내기 / 가져오기 ----
  const canon = (v) => (Array.isArray(v) ? '[' + v.map(canon).join(',') + ']' : v && typeof v === 'object' ? '{' + Object.keys(v).sort().map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}' : JSON.stringify(v));
  const T = (v) => canon(JSON.parse(JSON.stringify(v))).replace(/"[^"]*"|\d{13}/g, (q) => (/^\d/.test(q) ? 'T' : q)).replace(/\\n/g, '').replaceAll(' ', '_');
  const RAW = ['{}', '[]', '3', '"x"', '{"scrap":120.7,"unlocked":{"legs:quad":true,"head:mono":false},"research":{"hp":2,"dmg":"3","xp":-4,"od":1.9}}', '{"v":0,"scrap":"77","bestThreat":"3","pilot":5,"threat":[1],"ach":null,"life":{"runs":"4","wins":-2,"scrap":null,"pilotWins":[1],"foo":{"a":[1,2,{"b":null}]}},"extra":"그대로 둔다"}',
    '{"v":7,"scrap":-5,"bestThreat":4,"pilot":"ace","unlocked":{"pilot:ace":true},"life":{"runs":3,"wins":1,"scrap":900,"stationUps":2,"pilotWins":{"rookie":1}},"ach":{"firstwin":5}}', '{"v":1.5,"scrap":1e21,"threat":{"armor":9,"nope":2}}', '{"scrap":0,"pilot":"ace"}', '{"scrap":0,"pilot":"nobody","life":{"wins":2}}'];
  RAW.forEach((r, i) => { o['migrate.' + i] = T(M.migrateMeta(JSON.parse(r))); localStorage.clear(); localStorage.setItem('mf-meta', r); const m = new M.Meta(); o['load.' + i] = `${T(m.data)} ${m.threat} ${m.achCount} ${m.pilot} ${T(JSON.parse(localStorage.getItem('mf-meta')))}`; });
  localStorage.clear(); localStorage.setItem('mf-meta', '{broken'); let m = new M.Meta(); o['load.broken'] = T(m.data);
  localStorage.clear(); m = new M.Meta(); m.data.life.pilotWins = {}; m.cycleThreat('armor'); o['meta.locked'] = T(m.data);
  for (let i = 0; i < 40; i++) {
    const r = { win: i % 4 === 3, kills: i * 97, depth: i % 9, rooms: i % 9, level: i, combo: i * 17, mids: i % 8, evolved: i % 3 === 0, transcend: i % 7 === 6, sel: { legs: i % 2 ? 'jet' : 'walker', weapon: i % 2 ? 'mg' : 'saber', arch: ['striker', 'siege', 'carrier', 'bulwark'][i % 4] }, boss: ['titan', 'bastion', 'ren'][i % 3], threat: (i * 5) % 17, noKits: i % 5 === 0, pilot: m.pilot, scrapMul: 1 + (i % 3) * 0.25 };
    const f = m.finishRun(r), kinds = Object.keys(M.PRICES), k = kinds[i % kinds.length], ids = Object.keys(M.PRICES[k]), id = ids[(i * 3) % ids.length];
    const a = [m.unlock(k, id), m.unlock(k, id), m.research(Object.keys(M.RESEARCH)[i % 6]), m.setPilot(['ace', 'scav', 'engineer', 'rookie', 'berserker'][i % 5]), m.unlock('pilot', 'ace')]; m.cycleThreat(['armor', 'swarm'][i % 2]); m.count('stationUps', 2); m.count('novel');
    o['run.' + i] = `${T(f)} ${a.join(',')} ${m.threat} ${m.achCount} ${T(m.ups())} ${T(m.data)}`;
  }
  localStorage.clear(); m = new M.Meta(); m.data.life.pilotWins = {}; m.migrateWin(); m.migrateWin(); o['migrateWin'] = T(m.data);
  localStorage.setItem('other', 'x'); localStorage.setItem('mf-mute', '1'); localStorage.setItem('mechaforge.best2', '{"depth":4,"win":false}'); localStorage.setItem('mechaforge.boss', 'titan');
  const e = M.exportSave(), txt = JSON.stringify(e); e.saved = ''; o['export'] = T({ ...e, keys: { ...e.keys, 'mf-meta': '' } }) + ' ' + T(JSON.parse(e.keys['mf-meta']));
  const bad = ['', 'x', '3', '{}', '{"game":"mechaforge"}', '{"game":"mechaforge","format":1.5}', '{"game":"mechaforge","format":2}', '{"game":"mechaforge","format":1}', '{"game":"mechaforge","format":1,"keys":[]}', '{"game":"mechaforge","format":1,"keys":{"mf-mute":1}}', '{"game":"mechaforge","format":1,"keys":{"zz":1}}', '{"game":"mechaforge","format":1,"keys":{"mf-meta":"{"}}', '{"game":"mechaforge","format":1,"keys":{"mf-meta":"[]"}}', '{"game":"mechaforge","format":1,"keys":{"mf-meta":"{\\"v\\":9}"}}',
    '  {"game":"mechaforge","format":1,"saved":4,"keys":{"zz":1,"mf-meta":"{\\"scrap\\":50,\\"research\\":{\\"hp\\":2}}","mechaforge.tips":"{\\"a\\":1}"}} \n', txt];
  bad.forEach((t, i) => { let r; try { const s = M.parseSave(t); if (i === bad.length - 1) s.saved = ''; r = `${T(s.saved)} ${T(s.summary)} ${Object.keys(s.keys).join(',')} ${T(JSON.parse(s.keys['mf-meta']))}`; } catch (err) { r = 'ERR ' + err.message.replaceAll(' ', '_'); } o['parse.' + i] = r; });
  M.applySave(M.parseSave(bad.at(-2))); const L = []; for (let i = 0; i < localStorage.length; i++) L.push(localStorage.key(i)); o['apply'] = L.sort().join(' ');
}
write('fxmeta', o);
