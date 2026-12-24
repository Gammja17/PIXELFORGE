import { load, geo, num, seed, write } from './lib.mjs';
const A = await load('game/parts.js'), { WEAPON_MODELS } = await load('game/weaponmodels.js'), { SETS } = await load('game/sets.js'), { EVO_ADD } = await load('game/evomodels.js');
const o = {}, v = (a) => (a ? [...a].map(num).join(' ') : 'null'), n0 = (x) => num(x || 0);
const S2 = (x) => x ?? 'null';
// ---- 표 ----
for (const [k, P] of Object.entries(A.PAINTS)) { if (['skyace', 'blade', 'veteran', 'inferno', 'void'].includes(k)) continue; o['paint ' + k] = `${P.name} ${['main', 'sub', 'trim', 'acc', 'eye'].map((c) => v(P[c])).join(' | ')} | ${P.fx ? `${P.fx.id} ${v(P.fx.a)} ${v(P.fx.b)}` : 'null'}`; }
o.special = A.SPECIAL_PAINTS.join(); o.hangar = A.HANGAR_PAINTS.join(); o.slotIds = A.SLOT_IDS.join(); o.slotKind = Object.entries(A.SLOT_KIND).map((q) => q.join(':')).join();
const mods = (m) => ['hp', 'armor', 'speedMul', 'dashCdMul', 'dmgMul', 'crit', 'magnetMul'].map((k) => n0(m[k])).join(' ');
for (const [k, L] of Object.entries(A.LEGS)) o['legs ' + k] = `${L.name} / ${L.tag} / ${L.desc} / ${L.anim} ${['hip', 'step', 'swing', 'bob'].map((q) => n0(L[q])).join(' ')} ${L.upperY === undefined ? 'null' : num(L.upperY)} ${['maxHp', 'speed', 'accel', 'dashCharges', 'dashCd', 'armor', 'dashSpeed', 'ram', 'knockResist'].map((q) => n0(L.stats[q])).join(' ')}`;
const vm = (m) => (m ? Object.entries(m).map(([k, p]) => `${k} ${v(p)}`).join(', ') : 'null');
for (const [k, F] of Object.entries(A.FRAMES)) o['frames ' + k] = `${F.name} / ${F.tag} / ${F.desc} / ${mods(F.mods)} / ${num(F.headY)} ${F.chestZ === undefined ? 'null' : num(F.chestZ)} ${S2(F.fist)} ${n0(F.sink)} ${v(F.hatch)} / ${vm(F.off)} / ${vm(F.slots)}`;
for (const [k, H] of Object.entries(A.HEADS)) o['heads ' + k] = `${H.name} / ${H.tag} / ${H.desc} / ${mods(H.mods)}`;
for (const [k, M] of Object.entries(A.MODULES)) { o['modules ' + k] = `${M.name} / ${M.tag} ${M.max} ${!!M.salvage}`; for (let l = 1; l <= 3; l++) { o[`modules ${k} desc ${l}`] = M.desc(l); for (let n = 1; n <= l; n++) o[`modules ${k} fx ${n} ${l}`] = M.fx(n, l).map((q) => q.join(':')).join(' | '); } }
o['modules shield desc 4'] = A.MODULES.shield.desc(4);
// ---- 모듈 모양 ----
for (const p of ['rx', 'midnight']) {
  const P = A.PAINTS[p]; o['bit ' + p] = geo(A.funnelBitGeo(P));
  for (const id of Object.keys(A.MODULES)) for (let l = 1; l <= 3; l++) for (const f of [undefined, ...Object.keys(A.FRAMES)]) { const m = A.moduleGeo(id, l, P, f && A.FRAMES[f]); o[`mod ${p} ${id} ${l} ${f}`] = `${geo(m.geo)} / ${geo(m.glow)} / ${v(m.glowColor)}`; }
}
// ---- 노드 그래프 덤프 ----
const W = (n) => v(n.world);
const mat = (m) => `${v(m.color)} ${num(m.emissive)} ${num(m.opacity)} ${num(m.rim)} ${num(m.gloss)} ${m.outline} ${m.castShadow} ${m.pattern ? `${m.pattern.id} ${v(m.pattern.base)} ${v(m.pattern.a)} ${v(m.pattern.b)}` : 'null'}`;
function tree(root, key) { root.updateWorld(); let i = 0; root.traverse((n) => { o[`${key} #${i++}`] = `${n.name || '-'} ${n.visible} ${W(n)}${n.geometry ? ` [${n.partKey ?? 'null'}] ${mat(n.material)} ${geo(n.geometry)}` : ''}`; }); }
function mech(m, key) {
  tree(m.root, key);
  o[key + ' info'] = [m.legs, num(m.hip), m.paint.name, !!m.hips, m.legNodes.length, m.cleats.length ? num(m.cleats[1]) : 'null', m.rotors.map((r) => num(r.dir)).join(), !!m.gun, m.meshes.length, m.glows.length, !!m.bubble, m.shield.map(([q, p]) => `${q.partKey} ${v(p)}`).join(',')].join(' ; ');
  o[key + ' keys'] = m.meshes.map((q) => q.partKey ?? '-').join() + ' ; ' + m.glows.map((q) => q.partKey ?? '-').join();
  for (const l of m.legNodes) if (l.rig) { const r = l.rig; o[`${key} rig ${m.legNodes.indexOf(l)}`] = `${v(r.rest)} ${v([r.side, r.L1, r.L2, r.ankleY, r.z, r.stride, r.lift])} ${!!r.radial} ${r.thigh.name} ${r.shin.name} ${r.foot.name}`; }
  for (const a of m.arms) o[`${key} arm ${a.slot}`] = `${v([a.side, a.L1, a.L2, a.y])} ${v(a.home)}`;
  for (const s of A.SLOT_IDS) { const q = m.slotInfo[s]; o[`${key} slot ${s}`] = `${v(m.slotNodes[s].position)} ${v(m.muzzle(s))} ` + (q ? `${num(q.base)} ${v(q.muzzle)} ${!!q.blade} ${q.moving.map((w) => `${num(w.v)} ${num(w.a)} ${!!w.gl}`).join(',')}` : 'null'); }
}
const legs = Object.keys(A.LEGS), frames = Object.keys(A.FRAMES), heads = Object.keys(A.HEADS), weapons = Object.keys(WEAPON_MODELS), paints = Object.keys(A.PAINTS).slice(0, 18), modIds = Object.keys(A.MODULES), sets = Object.keys(SETS), slots = A.SLOT_IDS;
const evo = Object.keys(EVO_ADD);
// 모든 프레임 x 모든 다리. 무기, 모듈, 머리, 도색, 세트는 차례로 돌린다
let c = 0;
const loadout = (l, f, k) => {
  const w = []; for (let i = 0; i < k % 8; i++) { const id = weapons[(k * 3 + i * 5) % weapons.length]; w.push({ id, slot: slots[(i + k) % 7], evo: (k + i) % 3 === 0 && evo.includes(id) }); }
  const m = {}; modIds.forEach((id, i) => { const lv = (k + i * 2) % 4; if ((k + i) % 2 === 0) m[id] = lv; });
  return { legs: l, frame: f, head: heads[k % heads.length], paint: paints[k % paints.length], weapons: w, modules: m, sets: k % 5 === 0 ? [sets[k % sets.length], sets[(k + 1) % sets.length]] : [], transcend: k % 11 === 0 };
};
for (const f of frames) for (const l of legs) { mech(A.buildMech(loadout(l, f, c)), `mech ${f} ${l}`); c++; }
// 무기마다 모든 슬롯 (진화 포함)
for (const id of weapons) for (const e of [false, true]) { if (e && !evo.includes(id)) continue; mech(A.buildMech({ legs: 'walker', frame: 'heavy', head: 'mono', paint: 'ace', weapons: slots.map((slot) => ({ id, slot, evo: e })), modules: {} }), `weapon ${id} ${e}`); }
// 이상한 값, 겹친 슬롯, 없는 슬롯
mech(A.buildMech({ legs: 'nope', frame: 'nope', head: 'nope', paint: 'nope', weapons: [{ id: 'mg', slot: 'zz' }, { id: 'laser', slot: 'armR' }, { id: 'saber', slot: 'armR' }], modules: { shield: 2 } }), 'odd');
mech(A.buildMech({ legs: 'walker', paint: 'boss', weapons: [{ id: 'laser', slot: 'armR' }, { id: 'missile', slot: 'shL' }], modules: { armor: 3, booster: 2, antenna: 1 } }), 'boss');
// ---- 카드 그림 ----
const prev = (kind, id, p) => { const r = A.partPreview(kind, id, p); o[`prev ${kind} ${id} ${p} yaw`] = r.previewYaw == null ? 'null' : num(r.previewYaw); tree(r, `prev ${kind} ${id} ${p}`); };
for (const p of ['rx', 'tiger']) {
  for (const id of heads) prev('head', id, p); for (const id of frames) prev('frame', id, p); for (const id of legs) prev('legs', id, p); for (const id of modIds) prev('module', id, p);
  for (const id of weapons) prev('weapon', id, p); for (const id of evo) prev('evolve', id, p);
}
// ---- 움직임 ----
const snap = (m, key) => { m.root.updateWorld(); let i = 0, acc = []; m.root.traverse((n) => { acc.push(v(n.position), v(n.rotation), W(n)); if (++i % 6 === 0) { o[`${key} ~${i / 6}`] = acc.join(' '); acc = []; } }); if (acc.length) o[`${key} ~end`] = acc.join(' '); };
c = 0;
for (const l of legs) for (const [f, extra] of [['standard', 0], ['fortress', 1], ['ninja', 2], ['heavy', 3]]) {
  const lo = { legs: l, frame: f, head: 'vfin', paint: 'rx', modules: f === 'fortress' ? { reactor: 1 } : { shield: 1 + (c % 3), booster: 2 }, weapons: [{ id: weapons[c % weapons.length], slot: 'armR' }, { id: weapons[(c + 7) % weapons.length], slot: 'shR' }, { id: weapons[(c + 11) % weapons.length], slot: 'back', evo: evo.includes(weapons[(c + 11) % weapons.length]) }, ...(extra > 1 ? [{ id: weapons[(c + 4) % weapons.length], slot: 'armL' }] : [])] };
  const m = A.buildMech(lo), st = { phase: 0 }; let t = 0;
  for (let i = 0; i < 240; i++) {
    const dt = i % 50 === 0 ? 0.06 : 1 / 60; t += dt; const s = Math.floor(i / 40);
    const move = [0, 1, 0.6, 1, 0, 0.8][s % 6], since = (slot) => ((t + (slot === 'armR' ? 0 : slot === 'shR' ? 0.4 : 0.9)) % 1.7);
    const q = { move, dt, t, legs: l, aimRel: Math.sin(t * 1.7) * 0.6, dir: s === 3 ? 2.4 : s === 2 ? -1 : 0 };
    if (s > 0) q.lean = [Math.sin(t) * 0.25, Math.cos(t * 1.3) * 0.25];
    if (extra !== 3) q.since = since;
    if (s === 4) { q.crouch = 0.7; q.step = 0.9; } if (s === 5) q.tuck = 0.8;
    if (s === 2 || s === 5) q.arms = { armR: { yaw: 0.4, reach: 0.3, lift: 0.24, flat: s === 2 }, armL: extra % 2 ? { yaw: -0.3, reach: -0.15, lift: 0.17 } : null };
    if (s === 3) for (const k of Object.keys(m.slotInfo)) m.slotInfo[k].inner.position[2] = -0.2 * Math.max(0, 1 - since(k) * 3);
    A.animateMech(m, st, q); A.animateWeapons(m, t, dt, since);
    if (i % 24 === 23 || i === 0) snap(m, `anim ${l} ${f} ${i}`);
  }
  o[`anim ${l} ${f} st`] = `${v([st.phase, st.k, st.lx, st.lz, st.pm, st.sv, st.sx, st.roll || 0, st.ah ?? 0, st.av ?? 0])} ${st.rarmR === undefined ? 'null' : num(st.rarmR)} ${st.rarmL === undefined ? 'null' : num(st.rarmL)} ${num(m.gunK || 0)} ${Object.values(m.slotInfo).map((q) => q.moving.map((w) => `${num(w.v)} ${num(w.a)}`).join()).join(' ; ')}`;
  c++;
}
write('parts', o);
