// 효과를 글 대신 [아이콘 + 짧은 값] 으로: 카드, 격납고, 정비 기지, 일시정지가 같이 쓴다
//  chipify('체력 +40, 방어 +1, 속도 -10%')  → [['i_hp', '+40'], ['i_shield', '+1'], ['i_speed', '-10%', 'bad']]
//  weaponChips('mg', 1, 3)                 → 단계 사이에 바뀐 수치만 골라 보여준다

import { WEAPONS, EVOLUTIONS } from './weapons.js';

// 낱말 → 아이콘 (위에서부터 먼저 맞는 것). inv: 줄어드는 게 좋은 값
const WORDS = [
  [/대시 (재충전|충전 시간)|대시충전/, 'i_dash', true], [/특수기 재충전/, 'i_burst', true], [/경험치/, 'xp'], [/고철/, 'i_gear'], [/정비 포인트/, 'i_gear'], [/회수( 범위)?/, 'i_magnet'],
  [/받는 피해/, 'i_shield', true], [/(최대 )?체력|즉시 회복|회복량|수리( 키트)?/, 'i_hp'], [/방어/, 'i_shield'], [/넉백/, 'i_shield'], [/대시/, 'i_dash'], [/(이동 )?속도|기동/, 'i_speed'],
  [/치명타?( 확률)?/, 'i_range'], [/(모든 무기 )?(발사|휘두르기)[^+\-]*속도|연사|재장전|쿨/, 'i_rate'], [/사거리/, 'i_range'], [/관통/, 'i_pierce'], [/범위|굵기/, 'i_area'],
  [/물량|비트/, 'i_count'], [/오버드라이브/, 'i_od'], [/피해|화력/, 'i_dmg'], [/시간/, 'i_clock'], [/중간 보스|타이탄|수호자/, 'i_skull'], [/폭발/, 'i_bomb'],
];
export function chipify(text) {
  const out = [];
  for (const part of String(text).split(/[,.] ?(?=\D|$)/)) {
    const s = part.trim(); if (!s) continue;
    const num = s.match(/[+\-×]\s?\d+(\.\d+)?%?p?/), w = WORDS.find((q) => q[0].test(s));
    if (num && w) out.push([w[1], num[0], (num[0][0] === '-') !== !!w[2] ? 'bad' : '']);
    else out.push([w ? w[1] : '', s, w ? '' : 'text']);
  }
  return out;
}

// 무기: 레벨 표의 항목 → 아이콘. pct: 비율로, 아니면 개수로
const KEYS = [
  ['dmg', 'i_dmg', 1], ['cd', 'i_rate', 2], ['pellets', 'i_count'], ['count', 'i_count'], ['bits', 'i_count'], ['blades', 'i_count'], ['march', 'i_count'], ['beams', 'i_count'], ['shells', 'i_count'], ['bomblets', 'i_bomb'], ['waves', 'i_count'],
  ['chains', 'i_pierce'], ['bounce', 'i_pierce'], ['pierce', 'i_pierce'], ['burn', 'i_bomb', 1], ['aoe', 'i_area', 1], ['radius', 'i_area', 1], ['width', 'i_area', 1], ['size', 'i_area', 1], ['cone', 'i_area', 1],
  ['reach', 'i_range', 1], ['len', 'i_range', 1], ['arc', 'i_area', 1], ['dur', 'i_clock', 1], ['spin', 'i_rate', 1],
];
export function weaponChips(id, from, to, max = 3) {
  const W = WEAPONS[id], a = W.levels[from - 1], b = to === 'evo' ? EVOLUTIONS[id].stats : W.levels[to - 1], out = [], seen = new Set();
  for (const [k, ic, mode] of KEYS) {
    const x = a[k], y = b[k];
    if (y === undefined || x === y || seen.has(ic)) continue;
    let v;
    if (mode === 2) v = Math.round((x / y - 1) * 100); else if (mode) v = Math.round((y / (x || 1) - 1) * 100); else v = y - (x || 0);
    if (v <= 0 || (mode && v < 5)) continue;
    seen.add(ic); out.push([ic, mode ? `+${v}%` : `+${v}`, '', v / (mode ? 100 : 2)]);
  }
  return out.sort((p, q) => (q[0] === 'i_count') - (p[0] === 'i_count') || q[3] - p[3]).slice(0, max);
}

// 처음 얻는 부품: 무엇을 하는지 아주 짧게 (열두 글자 안팎)
export const SHORT = {
  mg: '빠른 연사', shotgun: '가까이서 산탄', missile: '유도 미사일', laser: '전부 꿰뚫는 빔', saber: '3단 베기', flamer: '불길, 화상', rod: '끌어당기는 채찍',
  saw: '몸 주위를 도는 톱날', tesla: '번개가 옮겨 감', mine: '지뢰 뿌리기', disc: '돌아오는 원반', stomp: '땅을 찍어 날리기', gravity: '빨아들이는 우물', gauss: '제일 센 적 저격', turret: '빙빙 도는 레이저',
  cluster: '흩어지는 포탄', ricochet: '튕기는 탄', cannon: '폭발하는 포탄', funnel: '알아서 쏘는 비트', harpoon: '작살로 꿰어 묶기', frost: '얼려서 부수기', drill: '파고드는 드릴',
  shield: '한 대 막아 주기', spike: '들이받아 피해', chain: '처치하면 폭발',
};
export const EVO_SHORT = {
  mg: '총열 4개, 관통', shotgun: '산탄마다 폭발', missile: '10발 일제 사격', laser: '빔 3줄', saber: '참격파가 날아감', funnel: '비트 8기', flamer: '푸른 불길', rod: '감전 채찍', saw: '톱날 8개', tesla: '번개 두 줄기',
  mine: '연쇄 폭발', disc: '원반 4개', stomp: '충격파 3겹', gravity: '블랙홀', gauss: '굵은 탄 3발', turret: '빔 4줄', cluster: '방을 뒤덮는 포격', ricochet: '끝없이 튕김', harpoon: '작살 5발', frost: '눈보라', drill: '드릴 4기', cannon: '폭발이 앞으로 행진',
};
