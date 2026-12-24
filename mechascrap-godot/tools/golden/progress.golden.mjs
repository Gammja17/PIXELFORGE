import { load, num, write } from './lib.mjs';
import { T, V, B } from './weaputil.mjs';
const M = await load('game/progress.js'), { PAINTS, LEGS, FRAMES, HEADS } = await load('game/parts.js'), { WEAPONS } = await load('game/weapons.js'), { PIX } = await load('game/icons.js'), o = {};
const keysOk = (q, ok, n) => { for (const k of Object.keys(q)) if (!ok.includes(k)) throw new Error(`모르는 칸 ${n} ${k}`); };
const nums = (q) => Object.entries(q || {}).map(([k, v]) => `${k}:${num(v)}`).join(',');
o.threats = Object.keys(M.THREATS).join(' '); o.pilots = Object.keys(M.PILOTS).join(' '); o.THREAT_MAX = num(M.THREAT_MAX);
for (const [k, t] of Object.entries(M.THREATS)) { keysOk(t, ['name', 'max', 'pts', 'icon', 'desc'], k); o['threat.' + k] = `${T(t.name)} ${t.max} ${t.pts} ${t.icon} ${[0, 1, 2, 3].map((n) => T(t.desc(n))).join(' ')}`; }
for (const [k, p] of Object.entries(M.PILOTS)) { keysOk(p, ['name', 'role', 'icon', 'perk', 'flaw', 'stats', 'chips', 'healMul', 'scrapMul'], k); keysOk(p.stats, ['mul', 'add'], k); o['pilot.' + k] = `${T(p.name)} ${T(p.role)} ${p.icon} ${T(p.perk)} ${T(p.flaw)} mul ${nums(p.stats.mul)} | add ${nums(p.stats.add)} | ${num(p.chips ?? 0)} ${num(p.healMul ?? 0)} ${num(p.scrapMul ?? 0)}`; }
for (let s = 0; s <= 20; s++) o['scrapMul.' + s] = num(M.threatScrapMul(s));
const mods = (m) => { keysOk(m, ['threat', 'pilot', 'enemyHp', 'enemyDmg', 'density', 'bossHp', 'extraMids', 'roomTime', 'noKits', 'healMul', 'stats', 'chips', 'scrapMul'], 'mods'); return `${num(m.threat)} ${m.pilot} ${[m.enemyHp, m.enemyDmg, m.density, m.bossHp, m.extraMids, m.roomTime].map(num).join(' ')} ${B(m.noKits)} ${num(m.healMul)} mul ${nums(m.stats.mul)} | add ${nums(m.stats.add)} | ${num(m.chips)} ${num(m.scrapMul)}`; };
o['mods.none'] = mods(M.runMods()); o['mods.bad'] = mods(M.runMods({}, 'nobody')); o['score.none'] = num(M.threatScore());
const ids = Object.keys(M.THREATS);
for (const p of Object.keys(M.PILOTS)) {
  for (const id of ids) for (let n = 0; n <= 5; n++) { const sel = { [id]: n }; o[`mods.${p}.${id}.${n}`] = `${num(M.threatScore(sel))} ${mods(M.runMods(sel, p))}`; }
  for (let i = 0; i < 40; i++) { const sel = {}; ids.forEach((id, j) => { sel[id] = (i * (j + 3) + j * 5 + (i >> 2)) % 5; }); o[`mods.${p}.mix.${i}`] = `${num(M.threatScore(sel))} ${mods(M.runMods(sel, p))}`; }
}
const A = M.ACHIEVEMENTS; o.ach = A.map((a) => a.id).join(' ');
for (const a of A) { keysOk(a, ['id', 'icon', 'goal', 'name', 'desc', 'test', 'reward'], a.id); keysOk(a.reward, ['kind', 'id', 'n'], a.id); o['ach.' + a.id] = `${a.icon} ${T(a.goal)} ${T(a.name)} ${T(a.desc)} ${a.reward.kind} ${T(a.reward.id)} ${num(a.reward.n ?? 0)} ${T(M.rewardText(a.reward))}`; }
// 업적 판정: 값마다 경계 앞뒤 + 섞은 것
const legs = ['walker', 'jet'], weps = ['mg', 'saber'], arch = [null, 'striker', 'siege', 'carrier', 'bulwark'], boss = ['titan', 'bastion', 'ren'];
for (let i = 0; i < 240; i++) {
  const r = { win: i % 3 !== 0, kills: [0, 1999, 2000, 3000][i % 4], depth: i % 9, rooms: i % 8, level: i, combo: [0, 299, 300, 500][(i >> 1) % 4], mids: (i >> 2) % 7, evolved: (i >> 3 & 1) === 1, transcend: (i >> 4 & 1) === 1, sel: { legs: legs[i % 2], weapon: weps[(i >> 1) % 2], arch: arch[i % 5] ?? undefined }, boss: boss[(i >> 1) % 3], threat: i % 19, noKits: i % 5 === 1, pilot: 'ace', scrapMul: 1 };
  const L = { runs: i % 13, wins: 0, scrap: [0, 1499, 1500, 9000][i % 4], stationUps: (i >> 1) % 13, pilotWins: Object.fromEntries(['rookie', 'ace', 'scav', 'engineer'].slice(0, i % 5).map((k) => [k, 1])) };
  o['test.' + i] = A.map((a) => (a.test(r, L) ? 1 : 0)).join('');
}
o.REWARD_PAINTS = M.REWARD_PAINTS.join(' '); o.REWARD_ONLY = [...M.REWARD_ONLY].join(' ');
for (const [kind, t] of Object.entries({ legs: LEGS, frame: FRAMES, head: HEADS, weapon: WEAPONS, paint: PAINTS, pilot: M.PILOTS })) for (const id of [...Object.keys(t), '없는것']) o[`reward.${kind}.${id}`] = T(M.rewardText({ kind, id }));
for (const n of [0, 200, 1500, 12.5]) o['reward.scrap.' + n] = T(M.rewardText({ kind: 'scrap', n }));
for (const k of ['transcend', 'skyace', 'blade', 'veteran', 'inferno', 'boss', 'void']) { const p = PAINTS[k]; o['paint.' + k] = `${T(p.name)} ${V(p.main)} ${V(p.sub)} ${V(p.trim)} ${V(p.acc)} ${V(p.eye)} ${p.fx ? 1 : 0}`; }
for (const k of ['p_rookie', 'p_ace', 'p_engineer', 'p_berserker', 'p_scav', 't_swarm', 't_nokit', 't_clock', 'trophy', 'lock']) o['pix.' + k] = PIX[k].join('|');
write('progress', o);
