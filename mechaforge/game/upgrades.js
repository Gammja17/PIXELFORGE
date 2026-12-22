// 업그레이드 카드: 무기 / 몸통 모듈 / 시스템(스탯) 중에서 뽑기 + 적용
//  kind 필터: 'part'(무기·모듈) / 'system'(스탯) / 'any'
//  각 카드에는 그림이 붙는다: 무기·모듈 = 엔진으로 렌더한 3D 픽셀 썸네일, 스탯 = 도트 아이콘

import { WEAPONS, MAX_LEVEL, EVOLUTIONS, ARCS, ARC_FREE, slotArc } from './weapons.js';
import { MODULES, SLOT_IDS, partPreview } from './parts.js';
import { STAT_UPS } from './player.js';
import { pixURL } from './icons.js';
import { weaponChips, SHORT, EVO_SHORT } from './chips.js';

// 카드 한 장이 이미 가진 부품을 올리는 단계 수. 카드가 드물게 나오는 대신 한 장이 크게 느껴지게 (main.js 의 xpNeedFor 와 짝)
export const CARD_STEP = 2;
// 레벨 업이 밀려 있으면 카드 한 번에 묶는다 (game.cardMul = 2): 올리는 단계도 두 배, 새 부품은 그만큼 높은 레벨로
let mul = 1;
const up = (lv, max) => Math.min(max, lv + CARD_STEP * mul), first = (max) => Math.min(max, 1 + CARD_STEP * (mul - 1));

// 시작 무기 1 + 런 무기 5 (판넬 비트 포함)
export const MAX_WEAPONS = 6;

// 무기를 놓을 빈 슬롯 (선호 슬롯 우선). 팔 무기 외에는 왼팔(armL)도 마지막 자리로 쓴다
const SLOT_ORDER = {
  arm: ['armR', 'armL', 'shR', 'shL'],
  shoulder: ['shR', 'shL', 'hpR', 'hpL', 'back', 'armL'],
  hip: ['hpR', 'hpL', 'shR', 'shL', 'back', 'armL'],
  back: ['back', 'hpL', 'hpR', 'shL', 'shR', 'armL'],
};
export function freeSlot(weapons, prefer) {
  const used = new Set(weapons.map((w) => w.slot));
  return (SLOT_ORDER[prefer] || SLOT_ORDER.arm).find((s) => !used.has(s) && SLOT_IDS.includes(s)) || null;
}
const SLOT_NAMES = { armR: '오른팔', armL: '왼팔', shR: '오른 어깨', shL: '왼 어깨', back: '등', hpR: '오른 허리', hpL: '왼 허리' };

export function rollChoices(game, kind = 'any', n = 3) {
  mul = game.cardMul || 1;
  const p = game.player, ws = game.weapons.list, mods = p.loadout.modules, ups = p.ups;
  const pool = [];
  if (kind !== 'system') {
    // 새 무기 후보: 시작 무기(격납고 전용)와 노획 무기(적에게서만)는 빼고, 후보가 많아도 카드가 무기로 도배되지 않게 가중치를 나눈다
    const fresh = ws.length < MAX_WEAPONS ? Object.keys(WEAPONS).filter((id) => !WEAPONS[id].starter && !WEAPONS[id].salvage && !ws.some((w) => w.id === id)) : [];
    const freshW = Math.min(3.2, 18 / (fresh.length || 1));
    for (const [id, W] of Object.entries(WEAPONS)) {
      const own = ws.find((w) => w.id === id);
      if (own) { if (own.level < MAX_LEVEL) { const to = up(own.level, MAX_LEVEL); pool.push({ kind: 'weapon', id, level: to, from: own.level, w: 5, name: W.name, tag: W.tag, desc: W.levels.slice(own.level, to).map((q) => q.up).join(', '), chips: weaponChips(id, own.level, to), slot: own.slot }); }; }
      else if (fresh.includes(id)) {
        const slot = freeSlot(ws, W.prefer);
        if (slot) pool.push({ kind: 'weapon', id, level: first(MAX_LEVEL), w: freshW, name: W.name, tag: W.tag, desc: W.desc, line: SHORT[id], isNew: true, slot });
      }
    }
    for (const [id, M] of Object.entries(MODULES)) {
      const lv = mods[id] || 0;
      if (M.salvage && !lv) continue;
      const to = lv ? up(lv, M.max) : first(M.max);
      if (lv < M.max) pool.push({ kind: 'module', id, level: to, from: lv, w: lv ? 2.5 : 3, name: M.name, tag: M.tag, desc: M.desc(to), chips: M.fx(to - lv, to), line: lv ? '' : SHORT[id], isNew: !lv });
    }
  }
  if (kind !== 'part') {
    for (const [id, U] of Object.entries(STAT_UPS)) {
      const lv = ups[id] || 0;
      const to = up(lv, U.max);
      if (lv < U.max) pool.push({ kind: 'stat', id, level: to, from: lv, w: kind === 'system' ? 3 : 1.6, name: U.name, tag: U.tag, desc: U.desc, chips: U.fx(to - lv), line: SHORT[id] });
    }
  }
  // 진화: 최대 레벨 + 필요한 몸통 부품 → 거의 확정으로 등장
  const evo = [];
  if (kind !== 'system') for (const w of ws) {
    const E = EVOLUTIONS[w.id];
    if (E && !w.evo && w.level >= MAX_LEVEL && mods[E.need]) evo.push({ kind: 'evolve', id: w.id, level: 0, name: E.name, tag: E.tag, desc: `${WEAPONS[w.id].name} 진화. ${E.desc}`, line: EVO_SHORT[w.id], chips: weaponChips(w.id, w.level, 'evo', 2), slot: w.slot, isEvo: true });
  }
  const out = evo.slice(0, 1);
  while (out.length < n && pool.length) {
    const sum = pool.reduce((s, c) => s + c.w, 0);
    let r = Math.random() * sum, i = 0;
    while ((r -= pool[i].w) > 0) i++;
    out.push(pool.splice(i, 1)[0]);
  }
  while (out.length < n) out.push({ kind: 'heal', id: 'repair', level: 0, name: '긴급 수리', tag: 'REPAIR', desc: '체력 50% 회복', chips: [['i_hp', '+50%']] });
  for (const c of out) {
    if (c.kind === 'evolve') { c.where = '무기 진화'; continue; }
    const arc = ARC_FREE.has(c.id) ? 'any' : slotArc(c.slot || '');
    c.where = c.kind === 'weapon' ? `${SLOT_NAMES[c.slot] || ''}${c.slot?.startsWith('arm') && WEAPONS[c.id].prefer === 'arm' ? ', 직접 조작' : arc === 'any' ? ', 자동 사격' : `, ${ARCS[arc].name}만 자동 사격 (피해 +${Math.round((ARCS[arc].dmg - 1) * 100)}%)`}` : c.kind === 'module' ? '몸통 부품' : c.kind === 'stat' ? '시스템 튜닝' : '정비';
  }
  return out;
}

// 카드 그림 (dataURL). 썸네일은 엔진으로 한 번 렌더한 뒤 캐시
export function cardImage(game, c) {
  const paint = game.player.loadout.paint;
  // 무기는 옆모습 (총 모양이 한눈에)
  const side = Math.PI / 2 + 0.4;
  if (c.kind === 'evolve') return game.thumbs.get(`e2-${c.id}-${paint}`, () => partPreview('evolve', c.id, paint), { size: 104, dots: 34, yaw: side });
  if (c.kind === 'weapon') return game.thumbs.get(`w2-${c.id}-${paint}`, () => partPreview('weapon', c.id, paint), { size: 104, dots: 34, yaw: side });
  if (c.kind === 'module') return game.thumbs.get(`m2-${c.id}-${paint}`, () => partPreview('module', c.id, paint), { size: 104, dots: 34 });
  if (c.kind === 'stat') return pixURL(c.id, 6);
  return pixURL('repair', 6);
}

// 적용 → 장착 연출 정보 반환 { mode: 'part'|'weld'|'tune', key }
export function applyChoice(game, c) {
  const p = game.player, lo = p.loadout;
  if (c.kind === 'evolve') {
    const w = game.weapons.get(c.id);
    w.evo = true; w.cd = 0.2;
    lo.weapons = game.weapons.list.map((q) => ({ id: q.id, slot: q.slot, evo: q.evo }));
    p.rebuild(false, 'w:' + w.slot);
    game.weapons.syncBits();
    return { mode: 'part', key: 'w:' + w.slot };
  }
  if (c.kind === 'weapon') {
    let w = game.weapons.get(c.id);
    if (w) { w.level = c.level; game.weapons.syncBits(); return { mode: 'weld', key: 'w:' + w.slot }; }
    const slot = freeSlot(game.weapons.list, WEAPONS[c.id].prefer);
    w = { id: c.id, level: c.level || 1, slot, cd: 0.3 };
    game.weapons.list.push(w);
    lo.weapons = game.weapons.list.map((q) => ({ id: q.id, slot: q.slot, evo: q.evo }));
    p.rebuild(false, 'w:' + slot);
    return { mode: 'part', key: 'w:' + slot };
  }
  if (c.kind === 'module') {
    const first = !lo.modules[c.id];
    lo.modules[c.id] = c.level;
    p.rebuild(false, 'm:' + c.id);
    return { mode: first ? 'part' : 'part', key: 'm:' + c.id };
  }
  if (c.kind === 'stat') {
    p.ups[c.id] = c.level;
    p.refreshStats();
    if (c.id === 'frame') p.heal(20 * (c.level - (c.from || 0)));
    return { mode: 'tune' };
  }
  p.heal(p.stats.maxHp * 0.5);
  return { mode: 'weld', key: null };
}
