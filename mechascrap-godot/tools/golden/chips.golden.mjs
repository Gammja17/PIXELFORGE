import { load, num, write } from './lib.mjs';
import { T } from './weaputil.mjs';
const M = await load('game/chips.js'), { WEAPONS, EVOLUTIONS, MAX_LEVEL } = await load('game/weapons.js'), P = await load('game/parts.js'), G = await load('game/progress.js'), { RESEARCH } = await load('game/meta.js'), { SETS } = await load('game/sets.js'), { BESTIARY } = await load('game/bestiary.js'), o = {};
const show = (c) => c.map((q) => q.map((v) => (typeof v === 'number' ? num(v) : T(v))).join(' ')).join(' | ') || '-';
// 원본에 나오는 설명 글 전부 + 글마다 규칙을 건드리는 것. 글 자체는 표에서 가져오므로 C# 쪽은 여기 적힌 text.N 을 읽는다
const texts = new Set();
for (const t of [P.LEGS, P.FRAMES, P.HEADS]) for (const q of Object.values(t)) texts.add(q.desc);
for (const [id, m] of Object.entries(P.MODULES)) for (let l = 0; l <= m.max + 1; l++) { let d; try { d = typeof m.desc === 'function' ? m.desc(l) : m.desc; } catch { continue; } if (d) texts.add(d); }
for (const w of Object.values(WEAPONS)) { texts.add(w.desc); for (const l of w.levels) if (l.up) texts.add(l.up); }
for (const e of Object.values(EVOLUTIONS)) texts.add(e.desc);
for (const p of Object.values(G.PILOTS)) { texts.add(p.perk); texts.add(p.flaw); texts.add(`${p.perk}, ${p.flaw}`); }
for (const t of Object.values(G.THREATS)) for (let n = 0; n <= 3; n++) texts.add(t.desc(n));
for (const a of G.ACHIEVEMENTS) { texts.add(a.desc); texts.add(a.goal); texts.add(G.rewardText(a.reward)); }
for (const r of Object.values(RESEARCH)) texts.add(r.desc);
for (const s of Object.values(SETS)) texts.add(s.desc);
for (const b of Object.values(BESTIARY)) { texts.add(b.what); texts.add(b.how); }
for (const t of ['', ' ', ',', '체력 +40, 방어 +1, 속도 -10%', '대시 재충전 -1.5초', '대시 재충전 +10%', '받는 피해 -20%', '받는 피해 + 20%', '비트 ×2', '1,500 고철', '고철 +1,500', '체력 +1.5p, 방어', '모든 무기 발사 속도 +12%', '휘두르기 속도 +5%', '발사+속도 -3', '알 수 없음 +3', '알 수 없음', '특수기 재충전 -10%.쿨 -3%', '끝.', '3.5. 피해 +2']) texts.add(t);
[...texts].forEach((t, i) => { o['text.' + i] = T(t); o['chipify.' + i] = show(M.chipify(t)); });
for (const id of Object.keys(WEAPONS)) for (let a = 1; a <= MAX_LEVEL; a++) {
  for (let b = 1; b <= MAX_LEVEL; b++) for (const max of [undefined, 1, 9]) o[`weapon.${id}.${a}.${b}.${max ?? 'd'}`] = show(M.weaponChips(id, a, b, max));
  if (EVOLUTIONS[id]) for (const max of [undefined, 9]) o[`weapon.${id}.${a}.evo.${max ?? 'd'}`] = show(M.weaponChips(id, a, 'evo', max));
}
o.short = Object.keys(M.SHORT).join(' '); o.evoShort = Object.keys(M.EVO_SHORT).join(' ');
for (const [k, v] of Object.entries(M.SHORT)) o['SHORT.' + k] = T(v);
for (const [k, v] of Object.entries(M.EVO_SHORT)) o['EVO_SHORT.' + k] = T(v);
write('chips', o);
