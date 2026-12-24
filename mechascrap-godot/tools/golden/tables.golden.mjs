// 게임플레이 파일의 모든 데이터 표를 끝까지 풀어 적는다 (src/dev/GoldenTables.cs 와 짝)
//  내보내지 않은 표도 보려고 원본을 build/golden/src 에 베껴 끝에 export 를 붙여 읽는다. 0, false, null, 빈 것은 양쪽 다 적지 않는다
import fs from 'node:fs';
import { num, write, SRC } from './lib.mjs';
export const TABLES = {
  weapons: 'WEAPONS MAX_LEVEL EVOLUTIONS FIST SPECIAL_NAMES ARCS ARC_FREE SWIVEL CHARGE',
  enemies: 'ENEMY_TYPES AFFIXES NO_BLINK MK1_STATES MK2_STATES HOT FINAL_BOSSES',
  rooms: 'ZONES RUN_ZONES REWARDS SPECIALS ZONE_GIMMICK CURVE ROOKIE FIRST TROOPS FACTIONS DOOR_HALF SIDE',
  player: 'STAT_UPS MODES MODE_ORDER', hazards: 'PROPS ZONE_SPECIAL', guardians: 'GUARDIAN_PARTS LEG_ANG HEAD_KIND HEAD_TINT', midbosses: 'MIDBOSS_TYPES MIDBOSS_KINDS HP',
  troops: 'TROOP_TYPES', pickups: 'GEM_TIERS ITEM_COLORS PART_COLORS', fx: 'FIRE SMOKE GLYPHS', upgrades: 'CARD_STEP MAX_WEAPONS SLOT_ORDER SLOT_NAMES', ops: 'OPS OP_TYPES CP_R',
  meta: 'PRICES RESEARCH META_VERSION SAVE_FORMAT', runhooks: 'NO_MODS', archetypes: 'ARCHETYPES ARCH_IDS', resume: 'V', mobile: 'BACK', tutorial: 'STEPS CARD TIPS FEATS', prologue: 'HERO SOLO',
  telemetry: 'PLAYTEST SURVEY_URL KEEP_RUNS KEEP_ERRORS BENCH_SEC LIVE', gamepad: 'DEAD HUD_KEYS PAD_KEY SCREENS', sound: 'DEF MUSIC_VOL', main: '',
};
// 브라우저 전역 흉내 (모듈 맨 위에서 쓰는 것만)
const nop = () => {}; const G = globalThis;
G.window ??= G; G.addEventListener ??= nop; G.location ??= { search: '' }; G.matchMedia ??= () => ({ matches: false });
{ const m = new Map(); G.localStorage = { get length() { return m.size; }, key: (i) => [...m.keys()][i] ?? null, getItem: (k) => (m.has(k) ? m.get(k) : null), setItem: (k, v) => m.set(k, String(v)), removeItem: (k) => m.delete(k), clear: () => m.clear() }; }
const TMP = new URL('../../build/golden/src/', import.meta.url);
export async function modules() {
  fs.rmSync(TMP, { recursive: true, force: true }); fs.mkdirSync(TMP, { recursive: true }); fs.writeFileSync(new URL('package.json', TMP), '{"type":"module"}');
  for (const d of ['game', 'engine']) fs.cpSync(new URL(d, SRC), new URL(d, TMP), { recursive: true, filter: (p) => !/node_modules/.test(p) });
  const extra = { weapons: 'lvOf weaponName slotArc', main: 'xpNeedFor', sound: '', upgrades: 'SLOT_ORDER' };
  for (const [f, t] of Object.entries(TABLES)) { const u = new URL(`game/${f}.js`, TMP); fs.appendFileSync(u, `\nexport const __t = { ${[...new Set(`${t} ${extra[f] || ''}`.split(' '))].filter(Boolean).join(', ')} };\n`); }
  const M = {}; for (const f of Object.keys(TABLES)) M[f] = await import(new URL(`game/${f}.js`, TMP)); return M;
}
const T = (s) => `"${s.replaceAll(' ', '_').replaceAll('\n', '\\n')}"`;
function dump(o, p, v) {
  if (v === undefined || v === null || v === false || v === 0 || v === '') return;
  if (v === true) o[p] = 'true'; else if (typeof v === 'number') o[p] = num(v); else if (typeof v === 'string') o[p] = T(v); else if (typeof v === 'function') o[p] = 'fn';
  else {
    if (v instanceof Set) v = [...v];
    if (Array.isArray(v)) {
      if (v.length && v.every((q) => typeof q === 'number')) { if (v.some((q) => q)) o[p] = v.map(num).join(' '); return; }
      if (v.length) o[p + '#'] = v.length; v.forEach((q, i) => dump(o, `${p}.${i}`, q)); return;
    }
    for (const [k, q] of Object.entries(v)) dump(o, `${p}.${k}`, q);
  }
}
if (process.argv[1].endsWith('run.mjs')) {
  const M = await modules(), o = {}, t = (f) => M[f].__t;
  // 원본의 줄임 표기를 C# 의 칸 이름으로
  t('rooms').TROOPS = t('rooms').TROOPS.map(([id, cost, n, plusDepth]) => ({ id, cost, n, plusDepth }));
  t('sound').DEF = Object.fromEntries(Object.entries(t('sound').DEF).map(([k, [files, vol, gap, max]]) => [k, { files, vol, gap, max }]));
  for (const B of [...Object.values(t('enemies').FINAL_BOSSES).flatMap((q) => [q.build, q.build2]), t('prologue').HERO]) for (const w of B.weapons) w.level ??= 1;   // WeaponInst.level 기본값
  for (const [f, names] of Object.entries(TABLES)) for (const n of names.split(' ').filter(Boolean)) {
    const v = t(f)[n], isObj = v && typeof v === 'object' && !Array.isArray(v) && !(v instanceof Set);
    if (isObj && !['FIST', 'ROOKIE', 'NO_MODS', 'CARD', 'HERO', 'PAD_KEY'].includes(n)) o[`${f}.${n}#keys`] = Object.keys(v).join(' ');   // 표의 순서도 뜻이 있다
    dump(o, `${f}.${n}`, v);
  }
  // 빈 글자와 없음을 가르는 곳, 지역 상수
  for (const [k, q] of Object.entries(t('tutorial').TIPS)) o[`tips.${k}.touch`] = q.touch === undefined ? 'null' : T(q.touch);
  // ---- 표 안의 함수와 딸린 셈 ----
  const chips = (a) => a.map((c) => c.map((s) => T(String(s))).join(' ')).join(' | ');
  for (const [k, U] of Object.entries(t('player').STAT_UPS)) for (let n = 1; n <= 5; n++) o[`fx.${k}.${n}`] = chips(U.fx(n));
  for (let d = -1; d <= 10; d++) o['curveAt.' + d] = num(M.rooms.curveAt(d).hp) + ' ' + num(M.rooms.curveAt(d + 0.6).swarm);
  for (const k of Object.keys(t('meta').RESEARCH)) for (let l = 0; l < 6; l++) o[`researchCost.${k}.${l}`] = num(M.meta.researchCost(k, l));
  for (let l = 1; l <= 30; l++) o['xpNeedFor.' + l] = num(t('main').xpNeedFor(l));
  for (const id of Object.keys(t('weapons').WEAPONS)) { const w = { id, slot: 'armR', level: 3 }; o['weaponName.' + id] = T(t('weapons').weaponName(w)); o['lvOf.' + id] = num(t('weapons').lvOf(w).dmg ?? 0); if (t('weapons').EVOLUTIONS[id]) { w.evo = true; o['evoName.' + id] = T(t('weapons').weaponName(w)); } }
  for (const id of Object.keys(t('archetypes').ARCHETYPES)) for (let i = 0; i < 6; i++) {
    const g = { meta: { data: { life: i ? { runs: i - 1 } : undefined } }, best: i ? { depth: i + 2 } : undefined }, p = i ? { siege: i % 2 === 1, hp: i * 25, stats: { maxHp: 110 } } : null;
    const m = M.archetypes.archStatMods(id, p), q = (x) => Object.entries(x).map(([k, v]) => `${k} ${num(v)}`).join(' ');
    o[`arch.${id}.${i}`] = `${M.archetypes.archUnlocked(g, id)} | ${q(m.mul)} | ${q(m.add)}`;
  }
  const { LEGS, FRAMES, HEADS } = await import(new URL('game/parts.js', TMP)), S = {}; let i = 0;
  for (const legs of Object.keys(LEGS)) for (const frame of [...Object.keys(FRAMES), '?']) for (const head of [...Object.keys(HEADS), '?']) {
    i++; const mode = [undefined, 'walk', 'fly', 'snipe', 'storm'][i % 5], ups = { power: i % 6, cooling: i % 4, servo: i % 3, frame: i % 5, focus: i % 4, field: i % 3, chain: i % 5, _lv: i % 13, _od: i % 7 === 0 ? 1 : 0, _mhp: i % 4, _mdmg: i % 6, _mmag: i % 3, _mxp: i % 5, _mode: mode };
    const lo = { legs, frame, head, modules: { armor: i % 4, booster: i % 3, spike: i % 3, reactor: i % 4, antenna: i % 3, shield: i % 4 }, sets: i % 3 ? [] : ['railgun'], transcend: i % 11 === 0 };
    const st = M.player.computeStats(lo, ups); st.sets = [...st.sets].join(',') || '-'; o['stats.' + i] = Object.entries(st).map(([k, v]) => `${k} ${typeof v === 'number' ? num(v) : v}`).join(' ');
  }
  write('tables', o);
}
