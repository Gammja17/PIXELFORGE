// 이어하기: 방에 들어설 때마다 판 상태를 저장하고, 앱이 꺼지거나 격납고로 나가도 그 방 처음부터 다시 시작한다
//  저장: store 'run' (localStorage 'mechaforge.run'). 지는 순간과 결과 정산 때 지운다. 새로 출격하면 덮어쓴다.
//  방 배치와 갈림길은 rooms.seed 로 정해지므로, 들어가기 직전의 방 상태(pre)와 enter 인자(args)만 있으면 같은 방이 나온다.
//  오프닝/타이틀(prologue.js), 훈련, 자동 테스트는 저장하지 않는다.

import { ZONES } from './rooms.js';
import { FINAL_BOSSES } from './enemies.js';
import { WEAPONS } from './weapons.js';
import { LEGS, FRAMES, HEADS, PAINTS, MODULES } from './parts.js';
import { ARCHETYPES } from './archetypes.js';

const V = 1; // 판 상태 형식. 바꾸면 올린다 (다른 버전의 저장은 버린다)
const ROOM_KEYS = ['depth', 'shopped', 'path', 'seed', 'zones', 'lastLayout', 'lastSpecial', 'lastOp', 'bossKind', 'lastZone'];
const GAME_KEYS = ['time', 'level', 'xp', 'xpNeed', 'pendingLevels', 'pendingCrates', 'chips', 'rookieRun', 'escortKills'];
const wrap = (obj, name, fn) => { const orig = obj[name].bind(obj); obj[name] = (...a) => fn(orig, ...a); };
const copy = (o) => JSON.parse(JSON.stringify(o));
const num = (v) => typeof v === 'number' && Number.isFinite(v);

function valid(s) {
  try {
    const L = s.loadout, R = s.pre;
    return s.v === V && [s.time, s.level, s.xp, s.xpNeed, s.chips, s.hp, R.depth, R.seed].every(num) && s.hp > 0 && s.xpNeed > 0
      && !!LEGS[L.legs] && !!FRAMES[L.frame] && !!HEADS[L.head] && !!PAINTS[L.paint]
      && Array.isArray(s.weapons) && s.weapons.every((w) => WEAPONS[w.id] && num(w.level) && w.level >= 1 && w.level <= WEAPONS[w.id].levels.length && typeof w.slot === 'string')
      && Object.keys(L.modules).every((k) => MODULES[k])
      && Array.isArray(R.zones) && R.zones.length > 0 && R.zones.every((z) => ZONES[z]) && !!FINAL_BOSSES[R.bossKind] && Array.isArray(R.path)
      && Array.isArray(s.args) && typeof s.args[0] === 'string' && !!ARCHETYPES[s.selection.arch || 'striker']
      && !!s.mods.stats.mul && !!s.stats && !!s.ups;
  } catch { return false; }
}

export function installResume(game, store) {
  const g = game, p = g.player, R = g.rooms;
  const off = /[?&](autotest|bench)\b/.test(location.search);
  let last = null; // 마지막 enter 의 { pre, args }

  wrap(R, 'enter', (orig, ...a) => {
    last = { pre: copy(Object.fromEntries(ROOM_KEYS.map((k) => [k, R[k] ?? null]))), args: a.map((v) => v ?? null) };
    orig(...a);
    if (g.state === 'transition') save(); // 문을 지나 들어온 방. 첫 방은 startRun 이 끝난 뒤에 저장한다
  });

  function save() {
    if (off || !last || g.prologue?.state || g.trainingRun && R.reward === 'start') return;
    const lo = p.loadout;
    store.set('run', {
      v: V, ...last, ...Object.fromEntries(GAME_KEYS.map((k) => [k, g[k] ?? 0])),
      selection: g.selection, mods: g.mods, stats: g.stats, seen: [...g.seen], escorts: g.escorts.length,
      loadout: { legs: lo.legs, frame: lo.frame, head: lo.head, paint: lo.paint, modules: lo.modules, sets: lo.sets || [], transcend: !!lo.transcend },
      weapons: g.weapons.list.map((w) => ({ id: w.id, slot: w.slot, level: w.level, evo: !!w.evo })),
      ups: { ...p.ups, _od: 0 }, hp: p.hp, od: p.odT > 0 ? 0 : p.od, revived: p.revived,
    });
  }
  const clear = () => store.set('run', null);
  function load() { const s = store.get('run', null); if (!s) return null; if (valid(s)) return s; clear(); return null; }

  // 저장한 판을 되살린다 (main.js startRun 이 첫 방 대신 부른다)
  g.restoreRun = (s) => {
    for (const k of GAME_KEYS) g[k] = s[k];
    g.rookieRun = !!s.rookieRun; g.stats = s.stats; g.seen = new Set(s.seen);
    const lo = g.loadout = { ...s.loadout, weapons: s.weapons.map((w) => ({ id: w.id, slot: w.slot, evo: w.evo })) };
    g.weapons.list = s.weapons.map((w) => ({ ...w, cd: 0.4 }));
    p.reset(lo); p.ups = { ...s.ups }; p.rebuild();
    for (const k of ROOM_KEYS) R[k] = s.pre[k];
    R.enter(...s.args.map((v) => v ?? undefined));
    g.archStart(); // 계열 규칙 켜기 (체력과 호위 드론은 처음 값이 되므로 뒤에서 되돌린다)
    if (g.escorts.length || s.escorts) g.escorts = Array.from({ length: Math.min(5, s.escorts) }, (_, i) => ({ a: i * 1.26, cd: 0.3 + i * 0.1, x: p.x, z: p.z, y: 1.6, t: 0 }));
    g.escortKills = s.escortKills;
    p.revived = !!s.revived; p.od = s.od || 0;
    p.hp = Math.min(p.stats.maxHp, s.hp); p.refreshStats();
    p.size = p.sizeGoal;
  };

  wrap(g, 'startRun', (orig, ...a) => { orig(...a); save(); });
  wrap(g, 'gameOver', (orig, ...a) => { orig(...a); if (g.state === 'dying') clear(); });
  wrap(g.meta, 'finishRun', (orig, ...a) => { const r = orig(...a); clear(); return r; });

  g.resume = {
    load, clear,
    start() { const s = load(); if (!s) return false; g.startRun(s); return true; },
    // 버튼에 붙이는 짧은 설명: '사막 4/9'
    label(s = load()) { if (!s) return ''; const d = s.pre.depth + 1; return `${s.args[0] === 'boss' ? '최종 보스' : ZONES[s.pre.zones[Math.min(s.pre.zones.length - 1, Math.floor(d / 3))]].name} ${d}/${R.last}`; },
  };
}
