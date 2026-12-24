// 무기/소품/세트/진행 표 비교가 함께 쓰는 받침 (src/dev/GoldenWeap.cs 와 짝)
import { geo, num } from './lib.mjs';
export const T = (s) => (s === undefined || s === null ? 'null' : `"${String(s).replaceAll(' ', '_')}"`);   // 글자는 빈칸까지 비교
export const V = (a) => (a ? [...a].map(num).join(' ') : 'null');
export const B = (b) => (b ? 'true' : 'false');
// 실제 도색 셋 + 막 고른 색 하나
export const TEST_PAINTS = {
  rx: { name: 'rx', main: [0.88, 0.86, 0.8], sub: [0.2, 0.22, 0.29], trim: [0.95, 0.42, 0.12], acc: [0.95, 0.42, 0.12], eye: [1, 0.6, 0.2] },
  sakura: { name: 'sakura', main: [0.96, 0.87, 0.9], sub: [0.9, 0.42, 0.6], trim: [0.36, 0.3, 0.46], acc: [1, 0.95, 0.6], eye: [0.5, 1, 0.8] },
  gold: { name: 'gold', main: [0.96, 0.76, 0.3], sub: [0.38, 0.26, 0.15], trim: [0.26, 0.21, 0.18], acc: [1, 0.95, 0.7], eye: [0.4, 1, 0.9] },
  odd: { name: 'odd', main: [0.11, 0.52, 0.93], sub: [0.74, 0.35, 0.16], trim: [0.27, 0.88, 0.49], acc: [0.61, 0.12, 0.83], eye: [0.05, 0.36, 0.77] },
};
export function weapon(o, k, m) {
  const ps = m.parts || [];
  o[k + '.geo'] = geo(m.geo); o[k + '.glow'] = geo(m.glow); o[k + '.muzzle'] = V(m.muzzle); o[k + '.blade'] = B(m.blade); o[k + '.parts'] = String(ps.length);
  for (const q of ps) for (const f of Object.keys(q)) if (!['geo', 'glow', 'pos', 'rot', 'spin', 'idle', 'fire', 'slide', 'recoilY', 'bob', 'drop', 'scan'].includes(f)) throw new Error(`모르는 칸 ${k} ${f}`);
  for (const f of Object.keys(m)) if (!['geo', 'glow', 'muzzle', 'blade', 'parts'].includes(f)) throw new Error(`모르는 칸 ${k} ${f}`);
  ps.forEach((q, i) => {
    o[`${k}.p${i}.geo`] = geo(q.geo); o[`${k}.p${i}.glow`] = geo(q.glow);
    o[`${k}.p${i}`] = `pos ${V(q.pos)} rot ${V(q.rot)} spin ${q.spin ?? 'null'} idle ${num(q.idle ?? 0)} fire ${num(q.fire ?? 0)} slide ${num(q.slide ?? 0)} recoilY ${num(q.recoilY ?? 0)} bob ${num(q.bob ?? 0)} drop ${num(q.drop ?? 0)} scan ${num(q.scan ?? 0)}`;
  });
}
