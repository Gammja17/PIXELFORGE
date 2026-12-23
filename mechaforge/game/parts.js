// 메카 부품 정의 + 조립 (엔진 기본 도형을 merge 해서 부품 하나 = 메시 하나)
//
//  좌표 규칙: 메카의 앞 = 로컬 +Z, 위 = +Y. 부품 원점은 장착 지점.
//  격납고 부품: HEADS(머리) / FRAMES(상체 프레임) / LEGS(다리) / PAINTS(도색)
//  레벨업 부품: MODULES(몸통 모듈), 무기 외형은 WEAPON_MODELS
//  새 부품은 표에 항목 + build 함수만 추가하면 격납고/썸네일에 자동으로 나온다.

import { Geometry, Mesh, Node, Material } from '../engine/index.js';
import { setGeo, transcendGeo } from './sets.js';
import { DARK, GREY, STEEL, add, box, cbox, zcyl, zloft, put, fin, ring, loft, ik2 } from './shapes.js';
import { LEG_RIG, ARM_RIG, legGeo, hipsGeo, quadBodyGeo, spiderBodyGeo, treadGeo, tankBaseGeo, cleatGeo, hoverGeo, wheelGeo, bikeGeo, jetGeo, jetGlowGeo, armGeo, frameGeo, headGeo, fistGeo, frameExtra, ROTORS, ROTOR_Y, rotorGeo, rotorBladeGeo, rotorGlowGeo } from './mechgeo.js';
import { WEAPON_MODELS } from './weaponmodels.js';
import { evoModel } from './evomodels.js';
export { WEAPON_MODELS } from './weaponmodels.js';

// ---- 도색 ----
export const PAINTS = {
  rx:       { name: '상아와 주황', main: [0.88, 0.86, 0.8], sub: [0.2, 0.22, 0.29], trim: [0.95, 0.42, 0.12], acc: [0.95, 0.42, 0.12], eye: [1, 0.6, 0.2] },
  crimson:  { name: '진홍', main: [0.86, 0.3, 0.32], sub: [0.27, 0.13, 0.19], trim: [0.25, 0.22, 0.26], acc: [1, 0.75, 0.3], eye: [1, 0.35, 0.6] },
  olive:    { name: '양산형 그린', main: [0.42, 0.55, 0.36], sub: [0.24, 0.33, 0.24], trim: [0.68, 0.5, 0.3], acc: [0.85, 0.85, 0.75], eye: [1, 0.3, 0.45] },
  midnight: { name: '미드나이트', main: [0.2, 0.2, 0.27], sub: [0.36, 0.33, 0.48], trim: [0.92, 0.7, 0.25], acc: [0.98, 0.82, 0.35], eye: [0.4, 0.9, 1] },
  sakura:   { name: '사쿠라', main: [0.96, 0.87, 0.9], sub: [0.9, 0.42, 0.6], trim: [0.36, 0.3, 0.46], acc: [1, 0.95, 0.6], eye: [0.5, 1, 0.8] },
  transcend: { name: '초월', main: [0.95, 0.94, 0.9], sub: [0.85, 0.7, 0.3], trim: [0.3, 0.32, 0.5], acc: [1, 0.9, 0.5], eye: [0.6, 1, 1] },
  desert:   { name: '사막 위장', main: [0.8, 0.7, 0.5], sub: [0.56, 0.46, 0.3], trim: [0.34, 0.31, 0.26], acc: [0.92, 0.42, 0.2], eye: [1, 0.6, 0.2] },
  ace:      { name: '에이스 블루', main: [0.36, 0.56, 0.86], sub: [0.9, 0.92, 0.95], trim: [0.16, 0.2, 0.34], acc: [1, 0.84, 0.2], eye: [0.5, 1, 1] },
  stealth:  { name: '스텔스', main: [0.17, 0.18, 0.21], sub: [0.31, 0.33, 0.37], trim: [0.1, 0.1, 0.12], acc: [0.86, 0.16, 0.2], eye: [1, 0.2, 0.25] },
  toxic:    { name: '독성 네온', main: [0.26, 0.28, 0.26], sub: [0.56, 0.95, 0.2], trim: [0.68, 0.22, 0.84], acc: [0.95, 1, 0.3], eye: [0.7, 1, 0.2] },
  gold:     { name: '황금', main: [0.96, 0.76, 0.3], sub: [0.38, 0.26, 0.15], trim: [0.26, 0.21, 0.18], acc: [1, 0.95, 0.7], eye: [0.4, 1, 0.9] },
  boss:     { name: '타이탄', main: [0.3, 0.27, 0.36], sub: [0.55, 0.12, 0.2], trim: [0.16, 0.15, 0.19], acc: [0.95, 0.6, 0.2], eye: [1, 0.2, 0.3] },
  // 특수 도색: 주색 자리에 무늬, 3번부터는 움직인다 (engine/shaders.js paintPattern). 능력치는 없다
  tiger:    { name: '호랑이', main: [0.95, 0.56, 0.16], sub: [0.17, 0.15, 0.18], trim: [0.94, 0.9, 0.82], acc: [0.94, 0.9, 0.82], eye: [0.6, 1, 0.4], fx: { id: 1, a: [0.13, 0.11, 0.14], b: [0, 0, 0] } },
  camo:     { name: '숲 위장', main: [0.5, 0.56, 0.36], sub: [0.24, 0.27, 0.22], trim: [0.8, 0.72, 0.52], acc: [0.95, 0.5, 0.2], eye: [1, 0.7, 0.25], fx: { id: 2, a: [0.22, 0.3, 0.2], b: [0.72, 0.65, 0.46] } },
  circuit:  { name: '회로', main: [0.13, 0.17, 0.24], sub: [0.24, 0.29, 0.38], trim: [0.1, 0.12, 0.17], acc: [0.3, 0.95, 0.85], eye: [0.4, 1, 0.9], fx: { id: 3, a: [0.2, 0.95, 0.8], b: [0, 0, 0] } },
  magma:    { name: '용암', main: [0.2, 0.15, 0.16], sub: [0.32, 0.24, 0.25], trim: [0.13, 0.1, 0.11], acc: [1, 0.6, 0.2], eye: [1, 0.75, 0.3], fx: { id: 4, a: [1, 0.32, 0.08], b: [1, 0.82, 0.3] } },
  holo:     { name: '홀로그램', main: [0.8, 0.84, 0.95], sub: [0.3, 0.3, 0.44], trim: [0.94, 0.94, 0.98], acc: [1, 0.95, 0.75], eye: [1, 1, 1], fx: { id: 5, a: [0, 0, 0], b: [0, 0, 0] } },
  galaxy:   { name: '은하', main: [0.15, 0.13, 0.32], sub: [0.3, 0.24, 0.5], trim: [0.1, 0.09, 0.2], acc: [0.95, 0.75, 1], eye: [1, 0.8, 1], fx: { id: 6, a: [0.62, 0.26, 0.78], b: [1, 0.97, 0.85] } },
};
export const SPECIAL_PAINTS = ['tiger', 'camo', 'circuit', 'magma', 'holo', 'galaxy'];
// 도색 P 로 칠한 부품의 무늬 재질 값 (무늬가 없으면 null)
const patternOf = (P) => (P.fx ? P.fx.mat || (P.fx.mat = { id: P.fx.id, base: P.main, a: P.fx.a, b: P.fx.b }) : null);
export const HANGAR_PAINTS = ['rx', 'crimson', 'olive', 'midnight', 'sakura', 'desert', 'ace', 'stealth', 'toxic', 'gold'];

// ---- 다리 (이동 방식) ----  anim: 애니메이션 종류(walk 걷기 / roll 궤도 / wheel 바퀴 / hover / jet), upperY: 허리 위 상체 높이
//  walk 는 step(걸음 속도), swing(다리 흔들림), bob(몸 들썩임)
export const LEGS = {
  walker:  { name: '2족 보행', tag: 'BIPED', desc: '균형형. 대시 2회.', hip: 1.13, anim: 'walk', step: 6, swing: 0.65, bob: 0.07, stats: { maxHp: 100, speed: 6.6, accel: 22, dashCharges: 2, dashCd: 1.1, armor: 0 } },
  reverse: { name: '역관절', tag: 'RAPTOR', desc: '민첩. 대시 거리가 길다.', hip: 1.12, anim: 'walk', step: 8, swing: 0.65, bob: 0.07, stats: { maxHp: 85, speed: 7.4, accel: 26, dashCharges: 2, dashCd: 0.9, armor: 0, dashSpeed: 31 } },
  treads:  { name: '무한궤도', tag: 'TANK', desc: '튼튼. 대시로 들이받아 피해.', hip: 0.78, anim: 'roll', stats: { maxHp: 150, speed: 5.1, accel: 16, dashCharges: 1, dashCd: 1.3, armor: 2, ram: 30, dashSpeed: 19 } },
  quad:    { name: '4족 보행', tag: 'QUAD', desc: '안정적. 넉백을 덜 받는다.', hip: 0.85, anim: 'walk', step: 6, swing: 0.4, bob: 0.03, upperY: 0.18, stats: { maxHp: 130, speed: 5.9, accel: 20, dashCharges: 2, dashCd: 1.2, armor: 1, knockResist: 0.5 } },
  hover:   { name: '호버', tag: 'HOVER', desc: '빠르고 미끄러진다. 대시 3회.', hip: 0.82, anim: 'hover', stats: { maxHp: 75, speed: 8.2, accel: 7, dashCharges: 3, dashCd: 0.85, armor: 0 } },
  wheels:  { name: '바이크', tag: 'BIKE', desc: '빠르게 질주. 대시로 들이받아 피해.', hip: 0.86, anim: 'wheel', stats: { maxHp: 90, speed: 8.0, accel: 15, dashCharges: 2, dashCd: 1.0, armor: 0, ram: 18, dashSpeed: 30 } },
  stomper: { name: '중역관절', tag: 'STOMP', desc: '육중한 새 다리. 들이받기, 넉백 저항.', hip: 1.2, anim: 'walk', step: 4.5, swing: 0.5, bob: 0.1, stats: { maxHp: 140, speed: 5.6, accel: 18, dashCharges: 2, dashCd: 1.25, armor: 2, ram: 20, knockResist: 0.4, dashSpeed: 22 } },
  spider:  { name: '6족 거미', tag: 'SPIDER', desc: '방향 전환이 빠르다. 대시 3회.', hip: 0.78, anim: 'walk', step: 10, swing: 0.35, bob: 0.02, upperY: 0.2, stats: { maxHp: 115, speed: 6.3, accel: 32, dashCharges: 3, dashCd: 1.15, armor: 1, knockResist: 0.3 } },
  tankbase: { name: '중전차', tag: 'MBT', desc: '최고 내구. 넉백을 거의 안 받는다.', hip: 0.9, anim: 'roll', stats: { maxHp: 175, speed: 4.7, accel: 14, dashCharges: 1, dashCd: 1.4, armor: 3, ram: 45, dashSpeed: 18, knockResist: 0.7 } },
  jet:     { name: '제트 추진', tag: 'JET', desc: '가장 빠르다. 대시 3회, 멀리 돌진.', hip: 0.6, anim: 'jet', stats: { maxHp: 70, speed: 8.8, accel: 11, dashCharges: 3, dashCd: 0.8, armor: 0, dashSpeed: 34 } },
  rotor:   { name: '쿼드로터', tag: 'ROTOR', desc: '날렵하게 떠다닌다. 급선회, 대시 3회.', hip: 0.94, anim: 'rotor', upperY: 0.08, stats: { maxHp: 72, speed: 7.8, accel: 18, dashCharges: 3, dashCd: 0.9, armor: 0, dashSpeed: 28 } },
};

// ---- 상체 프레임 ----  mods: 능력치 보정, slots: 무기 장착 위치, headY: 목 높이
export const FRAMES = {
  standard: { name: '스탠다드', tag: 'STD', desc: '기본형.', mods: {}, headY: 0.92, chestZ: 0.05,
    slots: { armR: [0.62, 0.2, 0.08], armL: [-0.62, 0.2, 0.08], shR: [0.6, 0.98, -0.04], shL: [-0.6, 0.98, -0.04], back: [0, 0.75, -0.4] } },
  light: { name: '경량', tag: 'LIGHT', desc: '속도 +10%, 대시 재충전 -10%, 체력 -15', mods: { hp: -15, speedMul: 1.1, dashCdMul: 0.9 }, headY: 0.86,
    slots: { armR: [0.5, 0.24, 0.08], armL: [-0.5, 0.24, 0.08], shR: [0.48, 0.9, -0.04], shL: [-0.48, 0.9, -0.04], back: [0, 0.7, -0.34] } },
  heavy: { name: '중장갑', tag: 'HEAVY', desc: '체력 +40, 방어 +1, 속도 -10%', mods: { hp: 40, armor: 1, speedMul: 0.9 }, headY: 1.0, chestZ: 0.15,
    slots: { armR: [0.8, 0.16, 0.08], armL: [-0.8, 0.16, 0.08], shR: [0.78, 1.06, -0.04], shL: [-0.78, 1.06, -0.04], back: [0, 0.8, -0.48] } },
  sniper: { name: '저격형', tag: 'SNIPE', desc: '피해 +8%, 치명타 +8%, 체력 -10', mods: { hp: -10, dmgMul: 0.08, crit: 0.08 }, headY: 0.94,
    slots: { armR: [0.58, 0.2, 0.08], armL: [-0.58, 0.2, 0.08], shR: [0.56, 0.98, -0.04], shL: [-0.56, 0.98, -0.04], back: [0, 0.75, -0.38] } },
  // fist: 빈 팔 슬롯에 붙는 모양 (기본 주먹 / pylon 날개 아래 미사일 / sponson 측면 기관총)
  egg: { name: '에그', tag: 'EGG', desc: '체력 +20, 대시 재충전 -5%', mods: { hp: 20, dashCdMul: 0.95 }, headY: 1.06, chestZ: 0.1,
    slots: { armR: [0.6, 0.24, 0.08], armL: [-0.6, 0.24, 0.08], shR: [0.54, 1.02, -0.04], shL: [-0.54, 1.02, -0.04], back: [0, 0.7, -0.46] } },
  ninja: { name: '닌자', tag: 'NINJA', desc: '속도 +15%, 치명타 +6%, 체력 -25', mods: { hp: -25, speedMul: 1.15, crit: 0.06 }, headY: 0.86, chestZ: -0.04,
    slots: { armR: [0.44, 0.26, 0.08], armL: [-0.44, 0.26, 0.08], shR: [0.42, 0.9, -0.04], shL: [-0.42, 0.9, -0.04], back: [0, 0.72, -0.3] } },
  tank: { name: '전차 포탑', tag: 'TURRET', desc: '체력 +30, 방어 +1, 피해 +5%, 속도 -8%', mods: { hp: 30, armor: 1, dmgMul: 0.05, speedMul: 0.92 }, headY: 0.82, chestZ: 0.22, fist: 'sponson',
    slots: { armR: [0.66, 0.34, 0.1], armL: [-0.66, 0.34, 0.1], shR: [0.36, 0.84, -0.14], shL: [-0.36, 0.84, -0.14], back: [0, 0.62, -0.84] } },
  fighter: { name: '전투기', tag: 'JET', desc: '속도 +12%, 대시 재충전 -15%, 체력 -20', mods: { hp: -20, speedMul: 1.12, dashCdMul: 0.85 }, headY: 0.68, fist: 'pylon',
    slots: { armR: [0.62, 0.3, 0.0], armL: [-0.62, 0.3, 0.0], shR: [0.82, 0.5, -0.3], shL: [-0.82, 0.5, -0.3], back: [0, 0.74, -0.55] } },
  // 진짜 전차 / 무인기. hatch: 머리 자리와 크기 [y, z, 배율] (배율 0 = 머리가 안 보임), off: 그 모듈을 몸통 모양에 맞춰 옮긴다
  fortress: { name: '쌍포 전차', tag: 'TWIN', desc: '체력 +70, 방어 +2, 속도 -20%', mods: { hp: 70, armor: 2, speedMul: 0.8 }, headY: 0.68, fist: 'sponson', sink: 0.1, hatch: [0.77, -0.2, 0.6], off: { reactor: [0, -0.02, -0.12], booster: [0, -0.3, -0.5] },
    slots: { armR: [0.84, 0.3, 0.14], armL: [-0.84, 0.3, 0.14], shR: [0.46, 0.76, -0.16], shL: [-0.46, 0.76, -0.16], back: [0, 0.6, -0.86], hpR: [0.72, 0.12, -0.5], hpL: [-0.72, 0.12, -0.5] } },
  drone: { name: '드론', tag: 'DRONE', desc: '속도 +10%, 회수 범위 +40%, 체력 -20', mods: { hp: -20, speedMul: 1.1, magnetMul: 1.4 }, headY: 0.56, fist: 'pod', hatch: [0.3, 0.3, 0], off: { reactor: [0, -0.1, -0.52], booster: [0, -0.34, -0.12] },
    slots: { armR: [0.36, -0.1, 0.1], armL: [-0.36, -0.1, 0.1], shR: [0.28, 0.56, -0.06], shL: [-0.28, 0.56, -0.06], back: [0, 0.56, -0.4], hpR: [0.3, 0.0, -0.36], hpL: [-0.3, 0.0, -0.36] } },
};

// ---- 머리 ----
export const HEADS = {
  vfin:   { name: '쐐기 투구', tag: 'WEDGE', desc: '대시 재충전 -10%', mods: { dashCdMul: 0.9 } },
  mono:   { name: '모노아이', tag: 'MONO', desc: '치명타 +5%', mods: { crit: 0.05 } },
  visor:  { name: '고글 바이저', tag: 'VISOR', desc: '회수 범위 +30%', mods: { magnetMul: 1.3 } },
  horned: { name: '뿔', tag: 'HORN', desc: '피해 +8%', mods: { dmgMul: 0.08 } },
  dome:   { name: '돔 센서', tag: 'DOME', desc: '회수 범위 +50%', mods: { magnetMul: 1.5 } },
  periscope: { name: '잠망경', tag: 'SCOPE', desc: '치명타 +8%', mods: { crit: 0.08 } },
  canopy: { name: '캐노피', tag: 'CANOPY', desc: '치명타 +3%, 대시 재충전 -6%', mods: { crit: 0.03, dashCdMul: 0.94 } },
  samurai: { name: '투구', tag: 'KABUTO', desc: '피해 +5%, 치명타 +3%', mods: { dmgMul: 0.05, crit: 0.03 } },
  skull:  { name: '해골', tag: 'SKULL', desc: '피해 +10%', mods: { dmgMul: 0.1 } },
};

// ---- 몸통 모듈 (레벨업으로 장착) ----
export const MODULES = {
  armor:   { name: '복합 장갑판', tag: 'ARMOR', max: 3, fx: (n) => [['i_hp', `+${n * 25}`], ['i_shield', `+${n}`]], desc: () => '최대 체력 +25, 방어 +1' },
  booster: { name: '백팩 부스터', tag: 'BOOST', max: 3, fx: (n) => [['i_speed', `+${n * 10}%`], ['i_dash', `-${n * 15}%`]], desc: () => '이동 속도 +10%, 대시 재충전 -15%' },
  reactor: { name: '리액터 코어', tag: 'CORE', max: 3, fx: (n) => [['i_rate', `+${n * 12}%`], ['i_burst', `-${n * 12}%`]], desc: () => '모든 무기 발사 속도 +12%, 특수기 재충전 -12%' },
  antenna: { name: '레이더 안테나', tag: 'RADAR', max: 3, fx: (n) => [['i_magnet', `+${n * 45}%`], ['xp', `+${n * 10}%`]], desc: () => '회수 범위 +45%, 경험치 +10%' },
  shield:  { name: '실드 발생기', tag: 'SHIELD', max: 3, fx: (n, l) => [['i_shield', `${[12, 9, 6][l - 1]}초마다`]], desc: (l) => `피격 1회 무효 (재충전 ${[12, 9, 6][l - 1] ?? 6}초)` },
  spike:   { name: '스파이크 견갑', tag: 'SPIKE', max: 3, fx: (n, l) => [['i_shield', `+${n}`], ['i_dash', `피해 ${l * 30}`]], salvage: true, desc: (l) => `중장 메카에서 뜯어낸 어깨 장갑. 방어 +${l}, 대시로 들이받으면 피해 ${l * 30}` },
};

const cache = new Map();
const cached = (key, fn) => { if (!cache.has(key)) cache.set(key, fn()); return cache.get(key); };

export const funnelBitGeo = (P) => cached('bit' + P.name, () => {
  const g = new Geometry();
  zloft(g, [[-0.24, 0.1, 0.08], [-0.1, 0.2, 0.12], [0.1, 0.14, 0.1], [0.38, 0.03, 0.04]], P.main);
  for (const s of [-1, 1]) fin(g, 0.26, 0.2, 0.04, P.sub, [s * 0.08, 0, -0.08], [-0.6, 0, -s * 1.35], 0.2, -0.1);
  cbox(g, 0.08, 0.05, 0.14, [0.45, 1, 0.95], [0, 0.07, 0.02]);
  return g;
});

// ===== 모듈 외형 (상체 기준, 프레임 크기에 맞춰 sx 배율) =====
export function moduleGeo(id, level, P, F = FRAMES.standard) {
  const g = new Geometry(); let glow = null, glowColor = null;
  const sx = F.slots.shR[0], top = F.headY;
  const S2 = [-1, 1], cz = F.chestZ ?? 0; // cz: 프레임마다 다른 가슴 두께만큼 앞으로
  if (id === 'armor') {
    // 가슴/허리에 덧댄 두꺼운 장갑판 + 어깨 덮개
    for (const s of S2) {
      put(g, [[-0.05, 0.38, 0.5], [0.02, 0.48, 0.6], [0.1, 0.4, 0.5]], P.trim, [s * sx, top + 0.06, 0], [0, 0, -s * 0.14]);
      put(g, [[-0.24, 0.06, 0.34], [0, 0.1, 0.46], [0.2, 0.06, 0.38]], P.main, [s * sx * 0.72, 0.16, 0.02], [0, 0, s * 0.2]);
      if (level >= 2) for (const z of [-0.14, 0.12]) add(g, Geometry.cone(0.07, 0.24, 4, P.acc), [s * (sx + 0.04), top + 0.13, z], [0, 0, -s * 0.35]);
      if (level >= 2) put(g, [[0, 0.24, 0.05], [0.3, 0.3, 0.09]], P.sub, [s * sx * 0.38, 0.4, 0.4 + cz], [-0.08, s * 0.12, 0]);
    }
    if (level >= 3) { put(g, [[0, 0.24, 0.06], [0.12, 0.42, 0.12], [0.34, 0.36, 0.1]], P.trim, [0, 0.5, 0.42 + cz]); cbox(g, 0.2, 0.06, 0.06, P.acc, [0, 0.68, 0.5 + cz]); }
  } else if (id === 'booster') {
    glow = new Geometry(); glowColor = [1, 0.6, 0.2];
    const n = level >= 2 ? 4 : 2;
    put(g, [[0, 0.44, 0.2], [0.1, 0.62, 0.3], [0.44, 0.6, 0.3], [0.56, 0.36, 0.18]], STEEL, [0, 0.44, -0.44]);
    cbox(g, 0.4, 0.06, 0.1, P.acc, [0, 0.86, -0.58]);
    for (let i = 0; i < n; i++) {
      const x = n === 2 ? (i ? 0.19 : -0.19) : -0.27 + i * 0.18, out = Math.sign(x) * 0.12;
      add(g, Geometry.cylinder(0.07, 0.12, 0.26, 8, DARK), [x, 0.26, -0.5], [0.2, 0, out]); add(g, ring(0.125, 0.03, 0.04, 8, GREY), [x, 0.26, -0.5], [0.2, 0, out]);
      add(glow, Geometry.cone(0.09, 0.4, 6, [1, 0.62, 0.22]), [x, 0.3, -0.5], [Math.PI + 0.2, 0, out]); add(glow, Geometry.cone(0.045, 0.24, 5, [1, 0.95, 0.75]), [x, 0.29, -0.5], [Math.PI + 0.2, 0, out]);
    }
    if (level >= 3) for (const s of S2) { fin(g, 0.74, 0.34, 0.06, P.main, [s * 0.3, 0.7, -0.52], [-0.45, 0, -s * 0.95], 0.3, -0.16); fin(g, 0.5, 0.18, 0.06, P.sub, [s * 0.3, 0.58, -0.54], [-0.5, 0, -s * 1.35], 0.25, -0.1); }
  } else if (id === 'reactor') {
    glow = new Geometry(); glowColor = [0.4, 0.95, 1];
    const r = 0.13 + level * 0.02;
    add(glow, Geometry.cylinder(r * 0.72, r * 0.72, 0.05, 12, [0.2, 0.7, 0.9]), [0, 0.66, 0.4 + cz], [Math.PI / 2, 0, 0]);
    add(g, ring(r + 0.04, 0.05, 0.08, 12, GREY), [0, 0.66, 0.37 + cz], [Math.PI / 2, 0, 0]);
    for (let i = 0; i < 3; i++) { const a = (i / 3) * Math.PI * 2; cbox(g, 0.05, r, 0.05, P.acc, [Math.sin(a) * r * 0.75, 0.66 + Math.cos(a) * r * 0.75, 0.45 + cz], [0, 0, -a]); }
    if (level >= 2) for (const s of S2) { add(g, Geometry.cylinder(0.06, 0.06, 0.14, 8, STEEL), [s * sx, top - 0.02, 0.1]); add(glow, Geometry.cylinder(0.045, 0.045, 0.05, 8, [0.5, 1, 1]), [s * sx, top + 0.1, 0.1]); }
    if (level >= 3) for (const s of S2) cbox(glow, 0.04, 0.24, 0.04, [0.5, 1, 1], [s * 0.3, 0.6, 0.38 + cz], [0, 0, s * 0.3]);
  } else if (id === 'antenna') {
    add(g, Geometry.cylinder(0.02, 0.04, 0.7 + level * 0.15, 5, GREY), [0.16, top + 0.04, -0.1]); for (let i = 0; i <= level; i++) cbox(g, 0.16 - i * 0.03, 0.03, 0.03, P.acc, [0.16, top + 0.34 + i * 0.13, -0.1]);
    add(g, Geometry.cylinder(0.035, 0.04, 0.24, 6, STEEL), [-0.24, top, -0.12]);
    add(g, Geometry.cylinder(0.24, 0.05, 0.11, 10, P.main), [-0.24, top + 0.26, -0.08], [0.9, 0, 0.2]); add(g, Geometry.cylinder(0.015, 0.015, 0.2, 4, DARK), [-0.25, top + 0.3, -0.04], [0.9, 0, 0.2]);
    glow = new Geometry(); glowColor = [1, 0.3, 0.3];
    add(glow, box(0.07, 0.07, 0.07, [1, 0.3, 0.3]), [0.16, top + 0.72 + level * 0.15, -0.1]);
  } else if (id === 'spike') {
    // 중장 메카의 보라색 어깨 장갑 + 가시
    const V = [0.42, 0.32, 0.54];
    for (const s of S2) {
      put(g, [[-0.14, 0.4, 0.44], [0, 0.54, 0.62], [0.16, 0.46, 0.54], [0.26, 0.26, 0.32]], V, [s * (sx + 0.06), top + 0.1, 0], [0, 0, -s * 0.2]);
      put(g, [[-0.16, 0.46, 0.5], [-0.1, 0.5, 0.56]], P.acc, [s * (sx + 0.06), top + 0.1, 0], [0, 0, -s * 0.2]);
      for (let i = 0; i < Math.min(3, level + 1); i++) add(g, loft([[0, 0.15, 0.15, 0.5], [0.2, 0.09, 0.09, 0.5], [0.44, 0.01, 0.01, 0.5]], [0.86, 0.8, 0.72]), [s * (sx + 0.14), top + 0.26, -0.17 + i * 0.17], [(i - 1) * 0.25, 0, -s * 0.55]);
    }
  } else if (id === 'shield') {
    // 왼팔의 연 모양 방패
    const x = F.slots.armL[0] - 0.24, q = new Geometry();
    put(q, [[-0.62, 0.05, 0.06], [-0.2, 0.09, 0.46], [0.28, 0.1, 0.56], [0.46, 0.07, 0.3]], P.main);
    put(q, [[-0.44, 0.05, 0.08], [-0.16, 0.12, 0.28], [0.22, 0.13, 0.34], [0.34, 0.09, 0.18]], P.trim, [-0.02, 0, 0]);
    cbox(q, 0.05, 0.42, 0.06, P.acc, [-0.09, 0.02, 0]); cbox(q, 0.05, 0.06, 0.24, P.acc, [-0.09, 0.12, 0]);
    add(g, q, [x, 0.3, 0.12], [0, 0, 0.1]);
  }
  return { geo: g, glow, glowColor };
}

export const SLOT_IDS = ['armR', 'armL', 'shR', 'shL', 'back', 'hpR', 'hpL'];
export const SLOT_KIND = { armR: 'arm', armL: 'arm', shR: 'shoulder', shL: 'shoulder', back: 'back', hpR: 'hip', hpL: 'hip' };
// 허리 무기 자리: 프레임 표에 없으면 팔 위치에서 계산 (허리 옆, 약간 뒤)
const slotPos = (F, s) => F.slots[s] || (s === 'hpR' || s === 'hpL' ? [(s === 'hpR' ? 1 : -1) * F.slots.armR[0] * 0.78, 0.16, -0.32] : [0, 0, 0]);

/**
 * 로드아웃으로 메카를 조립한다.
 * loadout: { legs, frame, head, paint, weapons:[{id, slot}], modules:{id: level} }
 * 메시마다 partKey('w:슬롯', 'm:모듈') 를 달아 둔다 → 장착 연출에서 새 부품만 숨겼다가 날려 보냄
 */
export function buildMech(loadout) {
  const P = PAINTS[loadout.transcend ? 'transcend' : loadout.paint] || PAINTS.rx;
  const L = LEGS[loadout.legs] || LEGS.walker;
  const F = FRAMES[loadout.frame] || FRAMES.standard;
  const headId = HEADS[loadout.head] ? loadout.head : 'vfin';
  const key = (k) => `${k}|${loadout.transcend ? 'transcend' : loadout.paint}`;
  const root = new Node('mech');
  const body = root.add(new Node('body'));
  const meshes = [], glows = [];
  const mk = (parent, geo, emissive = 0, partKey = null) => {
    const m = parent.add(new Mesh(geo, new Material({ emissive, gloss: emissive ? 0 : 0.5, pattern: emissive ? null : patternOf(P) })));
    m.partKey = partKey;
    (emissive > 0 ? glows : meshes).push(m);
    return m;
  };

  // 다리: 마디(허벅지/정강이/발)를 관절 노드로 잇는다. 자세는 animateMech 가 발 위치에서 거꾸로 푼다(ik2)
  //  바퀴는 legNodes 하나가 통째로 구른다
  const legNodes = [], cleats = [], rotors = [];
  const hip = L.hip, lid = LEGS[loadout.legs] ? loadout.legs : 'walker';
  const leg = (pos, k, fn) => { const n = body.add(new Node('leg')); n.position = pos; mk(n, cached(key(k), fn)); legNodes.push(n); };
  const R = LEG_RIG[lid];
  const jointed = (pos, rest, side) => {
    const n = body.add(new Node('leg')), thigh = n.add(new Node('thigh')), shin = thigh.add(new Node('shin')), foot = shin.add(new Node('foot'));
    n.position = pos; shin.position = [0, -R.L1, 0]; foot.position = [0, -R.L2, 0];
    for (const [node, part] of [[thigh, 'thigh'], [shin, 'shin'], [foot, 'foot']]) mk(node, cached(key(`${lid}-${part}`), () => legGeo(lid, part, P)));
    n.rig = { thigh, shin, foot, rest, side, ...R };
    legNodes.push(n);
  };
  let hips = null;
  if (R && !R.radial) {
    const big = lid === 'stomper';
    for (const s of [-1, 1]) jointed([s * (big ? 0.34 : 0.24), hip, 0], [0, -hip + R.ankleY, R.z], s);
    hips = body.add(new Node('hips')); hips.position = [0, hip, 0];
    mk(hips, cached(key(big ? 'hips-big' : 'hips'), () => hipsGeo(P, big)));
  } else if (lid === 'quad') {
    for (const [sx, sz] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) jointed([sx * 0.34, hip, sz * 0.32], [sx * 0.52, -hip + R.ankleY, sz * 0.46], sx);
    mk(body, cached(key('quadbody'), () => quadBodyGeo(P))).position = [0, hip, 0];
  } else if (lid === 'spider') {
    for (const [sx, sz] of [[-1, 1], [1, 1], [-1, 0], [1, 0], [-1, -1], [1, -1]]) jointed([sx * 0.28, hip, sz * 0.28], [sx * (sz ? 0.78 : 0.95), -hip + R.ankleY, sz * 0.62], sx);
    mk(body, cached(key('spiderbody'), () => spiderBodyGeo(P))).position = [0, hip, 0];
  } else if (lid === 'wheels') {
    for (const z of [0.62, -0.6]) leg([0, 0.34, z], 'wheel' + (z > 0 ? 'F' : 'R'), () => wheelGeo(P, z < 0));
    mk(body, cached(key('bike'), () => bikeGeo(P)));
  } else if (lid === 'treads') {
    mk(body, cached(key('treads'), () => treadGeo(P)));
    cleats.push(mk(body, cached('cleat-s', () => cleatGeo(0.5, 0.36, 1.1, 0.53, 0.16))), 0.16);
  } else if (lid === 'tankbase') {
    mk(body, cached(key('tankbase'), () => tankBaseGeo(P)));
    cleats.push(mk(body, cached('cleat-b', () => cleatGeo(0.62, 0.42, 1.5, 0.67, 0.2))), 0.2);
  } else if (lid === 'rotor') {
    mk(body, cached(key('rotor'), () => rotorGeo(P))); mk(body, cached('rotorglow', rotorGlowGeo), 0.95);
    for (const [x, z, dir] of ROTORS) {
      const n = body.add(new Node('rotor')); n.position = [x, ROTOR_Y + 0.05, z]; rotors.push({ node: n, dir });
      mk(n, cached(key('blade'), () => rotorBladeGeo(P)));
    }
  } else if (lid === 'jet') {
    mk(body, cached(key('jet'), () => jetGeo(P)));
    mk(body, cached('jetglow', jetGlowGeo), 0.95);
  } else {
    mk(body, cached(key('hover'), () => hoverGeo(P)));
    mk(body, cached('hoverglow', () => { const g = new Geometry(); add(g, Geometry.cylinder(0.5, 0.5, 0.05, 8, [0.5, 0.9, 1]), [0, 0.12, 0]); return g; }), 0.9);
  }

  // 상체 (조준 방향으로 따로 회전)
  const upper = body.add(new Node('upper'));
  upper.position = [0, hip + (L.upperY ?? 0.1) - (F.sink || 0), 0];   // sink: 포탑은 차체에 붙여 앉힌다
  mk(upper, cached(key('frame-' + (loadout.frame || 'standard')), () => frameGeo(loadout.frame, P)));
  const head = upper.add(new Node('head'));
  const H = F.hatch || [F.headY, 0, 1];   // 전차는 해치 위로 작게, 드론은 머리 없음
  head.position = [0, H[0], H[1]];
  const FX = cached(key('fx-' + loadout.frame), () => frameExtra(loadout.frame, P));
  if (FX.glow) mk(upper, FX.glow, 0.95);
  const gun = FX.gun ? mk(upper, FX.gun) : null;
  const hg = cached(key('head-' + headId), () => headGeo(headId, P));
  if (H[2]) { head.scale = [H[2], H[2], H[2]]; mk(head, hg.geo); mk(head, hg.glow, 1); }

  // 모듈
  for (const [id, lv] of Object.entries(loadout.modules || {})) {
    if (!lv) continue;
    const m = cached(key(`mod-${id}-${lv}-${loadout.frame}`), () => moduleGeo(id, lv, P, F));
    if (m.geo.vertexCount) mk(upper, m.geo, 0, 'm:' + id);
    if (m.glow) mk(upper, m.glow, 0.95, 'm:' + id);
  }

  // 무기 슬롯
  //  팔 달린 프레임은 손을 허벅지까지 내린다. 다리가 넓은 하체(궤도, 네발 등)는 부딪히지 않게 덜 내린다
  const A = ARM_RIG[FRAMES[loadout.frame] ? loadout.frame : 'standard'], drop = A ? (!R ? 0.14 : R.radial ? 0.07 : 0.38) : 0;
  const slotNodes = {}, slotInfo = {};
  for (const s of SLOT_IDS) { const n = upper.add(new Node(s)), q = slotPos(F, s); n.position = SLOT_KIND[s] === 'arm' ? [q[0], q[1] - drop, q[2] + drop * 0.3] : [...q]; slotNodes[s] = n; }
  for (const q of meshes) if (q.partKey === 'm:shield') q.position = [0, -drop, drop * 0.3];   // 방패는 왼팔을 따라간다
  if (F.off) for (const q of [...meshes, ...glows]) { const o = F.off[q.partKey?.slice(2)]; if (o && q.partKey[0] === 'm') q.position = [...o]; }
  const used = new Set();
  for (const w of loadout.weapons || []) {
    const model = cached(key((w.evo ? 'e-' : 'w-') + w.id), () => w.evo ? evoModel(w.id, P) : WEAPON_MODELS[w.id](P));
    const n = slotNodes[w.slot];
    if (!n) continue;
    used.add(w.slot);
    const inner = n.add(new Node('weapon'));
    if (w.slot.startsWith('sh') && w.id !== 'missile') inner.position = [0, 0.16, 0];
    // 무기는 기체보다 눈에 띄게 크게 (팔 1.15, 어깨/등/허리 1.3, 진화하면 더)
    const base = (w.evo ? (w.id === 'missile' || w.id === 'cannon' ? 1 : 1.25) : 1) * (w.slot.startsWith('arm') ? 1.15 : 1.3);
    inner.scale = [base, base, base];
    mk(inner, model.geo, 0, 'w:' + w.slot);
    const blade = model.glow ? mk(inner, model.glow, 0.9, 'w:' + w.slot) : null;
    const moving = (model.parts || []).map((q) => {
      const node = inner.add(new Node('moving'));
      node.position = [...q.pos]; if (q.rot) node.rotation = [...q.rot];
      if (q.geo) mk(node, q.geo, 0, 'w:' + w.slot);
      const gl = q.glow ? mk(node, q.glow, 0.9, 'w:' + w.slot) : null;
      return { ...q, node, gl, v: q.idle || 0, a: 0 };
    });
    slotInfo[w.slot] = { node: n, inner, muzzle: model.muzzle, blade: blade || moving.find((q) => q.gl)?.gl || null, base, moving };
  }
  // 팔: 어깨에서 손(무기 자리)까지 위팔 + 아래팔. 팔꿈치는 뒤로 굽는다
  const arms = [];
  if (A) for (const s of ['armR', 'armL']) {
    const S = slotNodes[s], home = [...S.position], hand = [home[0], home[1] + 0.02, home[2] - 0.04];
    const d = Math.hypot(A.y - hand[1], hand[2]), L1 = d * 0.55, L2 = d * 0.59;
    const n = upper.add(new Node('arm')), up = n.add(new Node('upperArm')), fore = up.add(new Node('foreArm'));
    n.position = [home[0], A.y, 0]; fore.position = [0, -L1, 0];
    mk(up, cached(key(`arm-u-${loadout.frame}-${drop}`), () => armGeo('upper', P, A, L1))); mk(fore, cached(key(`arm-f-${loadout.frame}-${drop}`), () => armGeo('fore', P, A, L2)));
    arms.push({ slot: s, side: s === 'armR' ? 1 : -1, node: n, up, fore, L1, L2, home, y: A.y });
  }
  for (const s of ['armR', 'armL']) if (!used.has(s)) mk(slotNodes[s], cached(key('fist-' + (F.fist || '')), () => fistGeo(P, F.fist)));

  // 세트 각성 / 초월 장식
  for (const sid of loadout.sets || []) {
    const s = cached(key(`set-${sid}-${loadout.frame}`), () => setGeo(sid, P, F.headY));
    if (s.geo.vertexCount) mk(upper, s.geo, 0, 'set:' + sid);
    if (s.glow.vertexCount) mk(upper, s.glow, 0.95, 'set:' + sid);
  }
  if (loadout.transcend) {
    const t = cached(`transcend-${loadout.frame}`, () => transcendGeo(F.headY));
    mk(upper, t.geo, 0, 'transcend'); mk(upper, t.glow, 1, 'transcend');
  }

  let bubble = null;
  if (loadout.modules?.shield) {
    bubble = root.add(new Mesh(cached('bubble', () => Geometry.icosphere(1.5, 1, [0.5, 0.9, 1])), new Material({ emissive: 0.8, rim: 0.9, castShadow: false, outline: false })));
    bubble.position = [0, 1.1, 0];
  }

  return {
    shield: [...meshes, ...glows].filter((q) => q.partKey === 'm:shield').map((q) => [q, [...q.position]]),
    root, body, upper, head, hips, legNodes, cleats, rotors, gun, arms, slotNodes, slotInfo, meshes, glows, bubble, hip, paint: P, legs: loadout.legs,
    muzzle(slot) {
      const si = slotInfo[slot];
      if (!si) return upper.worldPosition();
      const m = si.inner.world, p = si.muzzle;
      return [m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12], m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13], m[2] * p[0] + m[6] * p[1] + m[10] * p[2] + m[14]];
    },
  };
}

// 격납고/카드 썸네일용: 부품 하나만 담은 노드
// 카드와 정비소 그림: 기체에 붙은 모습은 작은 칸에서 다 똑같은 몸통으로 보여서, 그 부품만 크게 만든다
const MODULE_ICON = {
  // 세 겹으로 어긋나게 겹친 두꺼운 장갑판
  armor(g, w, P) {
    [[STEEL, -0.34, 0.22], [P.sub, 0, 0], [P.main, 0.34, -0.22]].forEach(([c, z, k]) => {
      put(g, [[-0.62, 0.62, 0.1], [-0.36, 0.98, 0.17], [0.4, 0.98, 0.17], [0.58, 0.7, 0.1]], c, [-k * 1.1, k * 0.7, z]);
    });
    for (const [x, y] of [[-0.34, 0.3], [0.34, 0.3], [-0.34, -0.3], [0.34, -0.3]]) add(g, Geometry.cylinder(0.075, 0.075, 0.07, 6, DARK), [0.24 + x, -0.15 + y, 0.4], [Math.PI / 2, 0, 0]);
    cbox(g, 0.94, 0.17, 0.06, P.trim, [0.24, -0.14, 0.43]);
  },
  // 고리에 갇힌 빛나는 노심
  reactor(g, w, P) {
    add(w, Geometry.icosphere(0.36, 1, [0.6, 1, 1]));
    add(g, ring(0.62, 0.13, 0.2, 14, STEEL), [0, 0, -0.1], [Math.PI / 2, 0, 0]);
    for (let i = 0; i < 6; i++) { const a = (i / 6) * Math.PI * 2; cbox(g, 0.2, 0.28, 0.32, i % 2 ? P.main : P.acc, [Math.sin(a) * 0.58, Math.cos(a) * 0.58, 0], [0, 0, -a]); }
    for (const z of [-0.26, 0.26]) add(w, ring(0.44, 0.05, 0.05, 14, [0.3, 0.8, 1]), [0, 0, z], [Math.PI / 2, 0, 0]);
    put(g, [[-0.1, 0.8, 0.5], [0.08, 0.6, 0.4]], DARK, [0, -0.76, 0]);
  },
  // 접시 안테나
  antenna(g, w, P) {
    put(g, [[-0.12, 0.62, 0.62], [0.04, 0.56, 0.56], [0.12, 0.34, 0.34]], P.sub, [0, -0.6, 0]);
    add(g, Geometry.cylinder(0.07, 0.1, 0.5, 6, STEEL), [0, -0.5, 0]);
    const R = [0.75, 0, 0.12], at = [0, 0.12, 0.04];
    const dish = new Geometry();
    for (const [r0, y0, r1, y1, k] of [[0.08, 0, 0.36, 0.07, 0.8], [0.36, 0.07, 0.62, 0.24, 1]]) for (let i = 0; i < 12; i++) {
      const a = (i / 12) * Math.PI * 2, b = ((i + 1) / 12) * Math.PI * 2, q = (r, y, t) => [Math.cos(t) * r, y, Math.sin(t) * r], c = (i % 3 ? P.main : GREY).map((v) => v * k);
      dish.quad(q(r0, y0, b), q(r0, y0, a), q(r1, y1, a), q(r1, y1, b), c); dish.quad(q(r0, y0 - 0.04, a), q(r0, y0 - 0.04, b), q(r1, y1 - 0.04, b), q(r1, y1 - 0.04, a), STEEL);
    }
    add(dish, ring(0.66, 0.05, 0.05, 12, P.trim), [0, 0.22, 0]); add(dish, Geometry.cylinder(0.03, 0.03, 0.5, 4, DARK));
    add(g, dish, at, R);
    const tip = new Geometry(); add(tip, Geometry.icosphere(0.1, 1, [1, 0.35, 0.3]), [0, 0.55, 0]); add(w, tip, at, R);
  },
  // 가시 견갑 한 짝
  spike(g, w, P) {
    const V = [0.42, 0.32, 0.54];
    put(g, [[-0.32, 0.9, 0.9], [0, 1.1, 1.1], [0.3, 0.9, 0.9], [0.48, 0.5, 0.5]], V);
    put(g, [[-0.44, 0.86, 0.86], [-0.3, 1.02, 1.02]], P.acc);
    for (const [x, z, h, r] of [[0, 0, 0.8, 0], [0.34, 0.1, 0.6, -0.5], [-0.34, 0.1, 0.6, 0.5], [0, 0.4, 0.55, 0]]) add(g, loft([[0, 0.24, 0.24, 0.5], [h * 0.45, 0.15, 0.15, 0.5], [h, 0.01, 0.01, 0.5]], [0.9, 0.85, 0.76]), [x, 0.3, z], [z > 0.3 ? 0.7 : 0, 0, r]);
  },
};

export function partPreview(kind, id, paint = 'rx') {
  const P = PAINTS[paint] || PAINTS.rx;
  const root = new Node('preview');
  const show = (geo, emissive = 0) => { if (geo && geo.vertexCount) root.add(new Mesh(geo, new Material({ emissive, gloss: emissive ? 0 : 0.5, pattern: emissive ? null : patternOf(P) }))); };
  if (kind === 'head') { const h = headGeo(id, P); show(h.geo); show(h.glow, 1); }
  else if (kind === 'frame') { const x = frameExtra(id, P); show(frameGeo(id, P)); show(x.gun); show(x.glow, 0.95); }
  else if (kind === 'legs') {
    const m = buildMech({ legs: id, paint, frame: 'standard', weapons: [], modules: {} });
    m.upper.visible = false; animateMech(m, {}, { move: 0, dt: 1e-4, t: 0, legs: id }); m.root.previewYaw = 0.7;
    return m.root;
  } else if (kind === 'weapon' || kind === 'evolve') { const w = kind === 'evolve' ? evoModel(id, P) : WEAPON_MODELS[id](P); show(w.geo); show(w.glow, 0.9); for (const q of w.parts || []) for (const [geo, e] of [[q.geo, 0], [q.glow, 0.9]]) if (geo) { const m = root.add(new Mesh(geo, new Material({ emissive: e, gloss: e ? 0 : 0.5 }))); m.position = [...q.pos]; if (q.rot) m.rotation = [...q.rot]; } }
  else if (kind === 'module' && MODULE_ICON[id]) { const g = new Geometry(), w = new Geometry(); MODULE_ICON[id](g, w, P); show(g); show(w, 0.95); }
  else if (kind === 'module') { const m = moduleGeo(id, Math.min(2, MODULES[id].max), P); show(m.geo); show(m.glow, 0.95); }
  // 납작한 칼날은 넓은 면이 보이게 돌리고, 긴 무기는 비스듬히 들어 그림 칸을 채운다
  const LONG = { saber: [-0.75, 0, 1.45], rod: [-0.6, 0, 0], laser: [-0.35, 0, 0], gauss: [-0.35, 0, 0], harpoon: [-0.35, 0, 0], mg: [-0.25, 0, 0] };
  if ((kind === 'weapon' || kind === 'evolve') && LONG[id]) { const tilt = new Node('tilt'); for (const c of [...root.children]) { root.remove(c); tilt.add(c); } tilt.rotation = LONG[id]; root.add(tilt); }
  root.previewYaw = kind === 'weapon' || kind === 'evolve' ? null : id === 'booster' ? 2.5 : id === 'shield' ? -0.9 : 0.6;
  return root;
}

/**
 * 메카 애니메이션 (플레이어/보스 공용)
 * st: 기체별 상태 { phase, k, ... }
 * o: { move(0~1), dt, t, legs, aimRel, lean:[앞, 옆], tuck(다리 접기 0~1), crouch(자세 낮추기 0~1), dir(몸 기준 이동 방향, 라디안),
 *      step(앞뒤로 벌려 딛기 -1~1), arms:{ armR: { yaw(어깨 돌림), reach(뻗기), lift(들기), flat(칼 각도는 따로 정함) } }, since(slot) }
 *  걷기: 발이 땅을 짚는 동안 몸 밑에서 뒤로 밀리고, 떼면 호를 그리며 앞으로 간다. 무릎은 ik2 가 푼다
 */
export function animateMech(m, st, o) {
  const L = LEGS[o.legs] || LEGS.walker, ln = o.lean || [0, 0], TAU = Math.PI * 2;
  const lim = (v, a) => Math.max(-a, Math.min(a, v));
  const ease = (a, b, r) => a + (b - a) * (1 - Math.exp(-r * o.dt));
  // 급출발/급정거에도 걸음과 기울기가 부드럽게 이어지도록 따라가는 값
  st.k = ease(st.k ?? 0, o.move, o.move > (st.k ?? 0) ? 14 : 9);
  st.lx = ease(st.lx ?? 0, ln[0], 9); st.lz = ease(st.lz ?? 0, ln[1], 9);
  // 가속도: 속도가 바뀌는 순간 몸이 뒤로 눌렸다 돌아온다 (용수철)
  const jerk = (o.move - (st.pm ?? o.move)) / Math.max(o.dt, 1e-3); st.pm = o.move;
  st.sv = (st.sv || 0) + (-(st.sx || 0) * 160 - (st.sv || 0) * 14 + lim(jerk, 12) * 1.6) * Math.min(o.dt, 0.033); st.sx = lim((st.sx || 0) + st.sv * Math.min(o.dt, 0.033), 0.3);
  const k = st.k, F = o.tuck || 0, C = o.crouch || 0, mz = Math.cos(o.dir || 0), mx = Math.sin(o.dir || 0) * 0.65, W = o.step || 0;
  const H = m.body.position[1]; // 지난 프레임의 몸 높이 (점프, 비행 포함): 팔이 뒤늦게 따라온다
  m.body.rotation[0] = m.body.rotation[2] = 0;
  let swing = 0, bodyY = 0;
  if (L.anim === 'walk') {
    st.phase = (st.phase || 0) + o.dt * (4 + L.step * k) * (k > 0.04 ? 1.25 : 0);
    const u = st.phase / TAU, n = m.legNodes, two = n.length === 2;
    // 2족: 좌우 번갈아 / 4족: 대각선 짝 / 6족: 삼각 보행
    const off = two ? [0, 0.5] : n.length === 4 ? [0, 0.5, 0.5, 0] : [0, 0.5, 0.5, 0, 0, 0.5];
    swing = Math.sin(st.phase);
    // 두 발이 엇갈리는 순간 몸이 가장 높고, 발을 딛는 순간 내려앉는다
    bodyY = -Math.cos(st.phase * 2) * L.bob * k - L.bob * 0.6 * k + (1 - k) * Math.sin(o.t * 2.2) * 0.012 - C * 0.16 - Math.abs(W) * 0.07;
    n.forEach((l, i) => {
      const r = l.rig;
      const c = (((u + off[i]) % 1) + 1) % 1, D = two ? 0.52 : 0.6;
      let z, up = 0, toe = 0;
      if (c < D) z = 1 - (c / D) * 2;                                         // 딛는 동안: 앞 → 뒤
      else { const q = (c - D) / (1 - D), e = q * q * (3 - 2 * q); z = -1 + e * 2; up = Math.sin(q * Math.PI); toe = Math.sin(q * Math.PI * 1.15 + 0.2) * (1 - q * 0.6); }
      const amp = r.stride * k * mz, side = z * r.stride * k * mx;   // 발은 몸이 보는 쪽이 아니라 실제로 가는 쪽으로 딛는다 (게걸음, 뒷걸음)
      let tx = r.rest[0] + (two ? r.side * (0.03 + C * 0.16) : r.rest[0] * C * 0.15) + side, ty = r.rest[1] + up * r.lift * k - bodyY, tz = r.rest[2] + z * amp + (two ? C * r.side * -0.2 + W * r.side * 0.34 : 0);
      if (F > 0) { const g = two ? [r.side * 0.04, -0.5 - r.side * 0.05, -0.5] : [r.rest[0] * 0.75, -0.22, r.rest[2] * 0.8 - 0.16]; tx += (g[0] - tx) * F; ty += (g[1] - ty) * F; tz += (g[2] - tz) * F; toe += F * 0.9; }
      if (r.radial) {
        l.rotation = [0, Math.atan2(tx, tz), 0];
        const [a, b, abs] = ik2(ty, Math.hypot(tx, tz), r.L1, r.L2, 1);
        r.thigh.rotation[0] = a; r.shin.rotation[0] = b; r.foot.rotation[0] = -abs;
      } else {
        l.rotation = [0, two ? r.side * (0.1 + C * 0.25) : 0, Math.atan2(tx, -ty)];
        const [a, b, abs] = ik2(ty, tz, r.L1, r.L2, 1);
        r.thigh.rotation[0] = a; r.shin.rotation[0] = b; r.foot.rotation[0] = -abs + toe * 0.7 * Math.max(k, F);
      }
    });
    m.body.position[1] = bodyY;
    if (two) { m.body.rotation[2] = swing * 0.035 * k; m.body.rotation[0] = st.lx * 0.5 - st.sx * 0.5; if (m.hips) { m.hips.rotation[1] = -swing * 0.16 * k; m.hips.rotation[2] = -swing * 0.05 * k; } }
  } else if (L.anim === 'roll') {
    st.roll = (st.roll || 0) + o.dt * k * 5 * (mz < 0 ? -1 : 1);
    if (m.cleats.length) m.cleats[0].position[2] = (((st.roll % m.cleats[1]) + m.cleats[1]) % m.cleats[1]) - m.cleats[1] / 2;
    m.body.position[1] = Math.sin(o.t * 34) * 0.012 * k + Math.sin(o.t * 26) * 0.004;
    m.body.rotation[0] = -st.sx * 0.5;                                          // 출발하면 코가 들리고 서면 숙는다
  } else if (L.anim === 'wheel') {
    st.roll = ((st.roll || 0) + o.dt * k * 22) % TAU;
    for (const l of m.legNodes) l.rotation[0] = st.roll;
    m.body.position[1] = Math.sin(o.t * 24) * 0.01 * k;
    m.body.rotation[2] = lim(st.lz * 1.8, 0.35); m.body.rotation[0] = -Math.max(0, st.sx) * 0.9;
  } else if (L.anim === 'rotor') {
    // 가는 쪽으로 기체째 기울고, 날개는 속도에 맞춰 돈다
    m.body.position[1] = 0.2 + Math.sin(o.t * 2.6) * 0.05 + Math.sin(o.t * 7.3) * 0.012;
    m.body.rotation[0] = lim(st.lx * 1.7 - st.sx * 0.4, 0.42); m.body.rotation[2] = lim(st.lz * 2, 0.45);
    for (const q of m.rotors) q.node.rotation[1] = (q.node.rotation[1] + o.dt * q.dir * (24 + k * 12)) % TAU;
  } else if (L.anim === 'jet') {
    // 떠서 기수를 숙이고 옆으로 뱅크
    m.body.position[1] = 0.24 + Math.sin(o.t * 4) * 0.05;
    m.body.rotation[0] = lim(st.lx * 1.2, 0.4); m.body.rotation[2] = lim(st.lz * 2.4, 0.6);
  } else {
    m.body.position[1] = 0.12 + Math.sin(o.t * 3) * 0.06;
    m.body.rotation[0] = st.lx * 1.2; m.body.rotation[2] = st.lz * 1.2;
  }
  // 상체: 조준 방향 + 걸음에 맞춘 비틀림. 머리는 몸이 흔들려도 조준 방향을 본다
  const tw = L.anim === 'walk' && m.legNodes.length === 2 ? swing * 0.14 * k : 0;
  m.upper.rotation[1] = (o.aimRel || 0) + tw; m.upper.rotation[2] = tw * 0.9; // 어깨도 걸음마다 한쪽씩 들썩인다
  m.head.rotation[1] = -tw + (1 - k) * Math.sin(o.t * 0.7) * 0.1; m.head.rotation[0] = (1 - k) * Math.sin(o.t * 1.1) * 0.03 + st.sx * 0.3;
  poseArms(m, st, o, { swing, k, F, H, anim: L.anim });
}

/**
 * 팔: 손이 갈 자리를 정하면 어깨와 팔꿈치는 ik2 가 푼다
 *  걸음: 앞으로 나온 손은 올라가고 뒤로 간 손은 내려간다. 바퀴, 궤도, 비행 다리는 걸음이 없어서 떨림과 흔들림으로 대신한다
 *  출렁임: 몸이 오르내리면 팔은 용수철처럼 한 박자 늦게 따라온다
 *  쉴 때는 무기를 늘어뜨리고, o.since(slot)(마지막으로 쏜 뒤 초)이 짧거나 o.arms 가 있으면 들어 올려 겨눈다
 */
function poseArms(m, st, o, { swing, k, F, H, anim }) {
  if (!m.arms.length) return;
  const lim = (v, a) => Math.max(-a, Math.min(a, v)), dt = Math.min(o.dt, 0.033), t = o.t;
  if (st.ah === undefined || Math.abs(H - st.ah) > 0.6) { st.ah = H; st.av = 0; }
  st.av += ((H - st.ah) * 190 - st.av * 11) * dt; st.ah += st.av * dt;
  const off = lim(st.ah - H, 0.13), walk = anim === 'walk', rate = anim === 'roll' ? 6.5 : anim === 'wheel' ? 7.5 : 3.1;
  for (const a of m.arms) {
    const S = m.slotNodes[a.slot], si = m.slotInfo[a.slot], q = o.arms?.[a.slot], yw = q?.yaw || 0, rk = 'r' + a.slot;
    const hot = q || (o.since && o.since(a.slot) < 0.7) ? 1 : 0;
    const r = st[rk] = (st[rk] ?? hot) + (hot - (st[rk] ?? hot)) * (1 - Math.exp(-(hot ? 22 : 4) * o.dt));
    const calm = 1 - r * 0.65, rest = 1 - r;                                  // 겨누는 동안은 덜 흔들린다
    const g = walk ? swing * a.side * k * (m.legNodes.length === 2 ? 1 : 0.7) : Math.sin(t * rate + a.side * 1.3) * (0.22 + 0.4 * k);
    const breath = Math.sin(t * 2.1 + a.side * 0.5) * (1 - k * 0.7) * calm;
    const kick = si ? si.inner.position[2] : 0, up = si ? Math.min(0.45, Math.max(0, -kick)) : 0;
    let py = a.home[1] + off * (0.5 + 0.5 * calm) + breath * 0.04 + F * 0.05 + (q?.lift || 0), pz = a.home[2] + (q?.reach || 0) - st.sx * 0.3 - F * 0.12, pitch;
    if (si) {
      py += (g * 0.16 + Math.abs(g) * 0.05) * calm + r * 0.07 + up * 0.3; pz += g * 0.3 * calm + r * 0.05;
      pitch = -g * 0.42 * calm - off * 1.6 * calm - breath * 0.07 + rest * 0.2 - up * 0.8;
      if (q?.flat) pitch *= 1 - r; else if (q) pitch -= (q.lift || 0) * 1.1;
    } else {
      py += Math.max(0, g) * 0.32 + Math.abs(g) * 0.04; pz += g * 0.44;
      pitch = -g * 0.95 + 0.1 - off * 2 - (q?.lift || 0);
    }
    // 어깨에서 손까지: 팔 길이를 넘으면 당겨서 손이 팔에서 떨어지지 않게
    let y = py + 0.02 - a.y, z = pz - 0.04;
    const d = Math.hypot(y, z), max = (a.L1 + a.L2) * 0.99;
    if (d > max) { y *= max / d; z *= max / d; py = y - 0.02 + a.y; pz = z + 0.04; }
    const ab = a.side * (0.02 + Math.abs(g) * 0.05 + Math.abs(off) * 0.5 + breath * 0.02);   // 겨드랑이가 살짝 벌어진다
    S.position[0] = a.home[0] + Math.sin(yw) * pz - Math.sin(ab) * y; S.position[1] = py; S.position[2] = Math.cos(yw) * pz;
    S.rotation[1] = a.node.rotation[1] = yw; S.rotation[0] = pitch;
    const [x, e] = ik2(y, z + kick * 0.8, a.L1, a.L2, -1);
    a.up.rotation[0] = x; a.fore.rotation[0] = e; a.node.rotation[2] = a.side * 0.05 + ab;
    if (a.slot === 'armL' && m.shield) for (const [n, p0] of m.shield) n.position = [p0[0] + S.position[0] - a.home[0], p0[1] + py - a.home[1], p0[2] + S.position[2] - a.home[2]];
  }
}

/** 무기의 움직이는 부분: firing(slot) = 마지막으로 쏜 뒤 지난 시간(초) */
export function animateWeapons(m, t, dt, since) {
  // 전차 포신: 팔 무기를 쏠 때 뒤로 밀렸다 천천히 돌아온다 (연사 무기는 0.4초마다)
  if (m.gun) {
    m.gunK = Math.max(0, (m.gunK || 0) - dt * 2.5);
    if (!m.gunK && (['armR', 'armL'].some((s) => m.slotInfo[s] && since(s) < 0.08))) m.gunK = 1;
    m.gun.position[2] = -m.gunK * m.gunK * 0.26;
  }
  for (const slot in m.slotInfo) {
    const si = m.slotInfo[slot];
    if (!si.moving?.length) continue;
    const s = since(slot), hot = s < 0.22, rec = Math.max(0, 1 - s / 0.28), rr = rec * rec;
    for (const q of si.moving) {
      const n = q.node;
      if (q.spin) { const goal = hot ? q.fire : q.idle; q.v += (goal - q.v) * (1 - Math.exp(-(hot ? 18 : 2.6) * dt)); n.rotation[{ x: 0, y: 1, z: 2 }[q.spin]] = q.a = (q.a + q.v * dt) % (Math.PI * 2); }
      if (q.slide) n.position[2] = q.pos[2] - rr * q.slide;
      if (q.recoilY) n.position[1] = q.pos[1] - rr * q.recoilY;
      if (q.bob) n.position[1] = q.pos[1] + Math.sin(t * 3) * q.bob - (q.drop ? rr * q.drop : 0);
      if (q.scan) n.rotation[1] = hot ? 0 : Math.sin(t * 1.3) * q.scan;
    }
  }
}
