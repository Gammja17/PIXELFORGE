// 탄, 총구 섬광, 충격 모양 (전부 앞 = +Z, 단위 크기). 색은 인스턴스 색으로 칠하므로 여기서는 밝기만 정한다

import { Geometry } from '../engine/index.js';
import { GREY, STEEL, BONE, BRASS, DARK, add, loft, box, zcyl, zloft, fin } from './shapes.js';

const W = [1, 1, 1], TAU = Math.PI * 2;
const make = (fn) => { const g = new Geometry(); fn(g); return g; };
const cone = (g, r, h, n, c, z, back = false) => add(g, Geometry.cone(r, h, n, c), [0, 0, z], [back ? -Math.PI / 2 : Math.PI / 2, 0, 0]);

// ---- 플레이어 탄. 길이 약 1, 반지름 약 0.5 를 기준으로 scale 로 맞춘다 ----
export const SHOT_GEO = {
  tracer: () => make((g) => { cone(g, 0.5, 0.35, 4, W, 0.15); cone(g, 0.5, 0.85, 4, [0.75, 0.6, 0.45], 0.15, true); }),                       // 예광탄: 앞은 짧고 꼬리가 긴 마름모
  pellet: () => make((g) => { add(g, Geometry.icosphere(0.5, 0, W)); cone(g, 0.36, 0.9, 5, [0.8, 0.5, 0.35], -0.1, true); }),              // 산탄: 동그란 쇠구슬 + 불꼬리
  gem: () => make((g) => { add(g, Geometry.cone(0.5, 0.55, 4, W)); add(g, Geometry.cone(0.5, 0.55, 4, [0.7, 0.7, 0.7]), [0, 0, 0], [Math.PI, 0, 0]); }), // 도탄: 도는 팔면체
  slug: () => make((g) => { zloft(g, [[-0.5, 0.7, 0.7, 0.5], [0.15, 0.8, 0.8, 0.5], [0.5, 0.3, 0.3, 0.5]], W); zcyl(g, 0.46, 0.14, [0.45, 0.3, 0.2], [0, 0, -0.36], 8); }), // 포탄
  shard: () => make((g) => { for (const [x, y, k, a] of [[0, 0, 1, 0], [0.28, -0.1, 0.6, 0.3], [-0.28, 0.05, 0.7, -0.3]]) { const q = new Geometry(); cone(q, 0.3, 0.9, 4, W, 0); cone(q, 0.3, 0.4, 4, [0.6, 0.75, 0.9], 0, true); add(g, q, [x, y, -Math.abs(a)], [0, a, 0], [k, k, k]); } }), // 얼음 조각
};
// 실물 탄 (자기 색 그대로)
export const missileGeo = () => make((g) => {
  zcyl(g, 0.075, 0.34, [0.92, 0.92, 0.95], [0, 0, -0.2], 6); cone(g, 0.075, 0.18, 6, [0.95, 0.25, 0.2], 0.14); zcyl(g, 0.085, 0.05, [0.95, 0.65, 0.15], [0, 0, 0.02], 6);
  for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.785, q = new Geometry(); add(q, box(0.12, 0.025, 0.14, [0.4, 0.42, 0.5]), [0.1, 0, -0.16]); add(g, q, [0, 0, 0], [0, 0, a]); }
});
export const harpoonGeo = () => make((g) => {
  zcyl(g, 0.05, 1.0, GREY, [0, 0, -0.7], 6); cone(g, 0.15, 0.46, 4, BONE, 0.24); for (const s of [-1, 1]) add(g, loft([[0, 0.05, 0.12], [0.34, 0.02, 0.03]], BONE), [s * 0.08, 0, 0.3], [-Math.PI / 2 - 0.1, 0, s * 0.55]);
  zcyl(g, 0.085, 0.12, [0.95, 0.4, 0.55], [0, 0, 0.12], 6); zcyl(g, 0.1, 0.06, STEEL, [0, 0, -0.72], 6);
});
export const linkGeo = () => make((g) => { add(g, box(0.13, 0.05, 0.24, [0.75, 0.76, 0.84])); }); // 사슬 고리 하나 (번갈아 90도 돌려 놓는다)
export const drillGeo = () => make((g) => {
  for (let i = 0; i < 4; i++) { const r = 0.42 - i * 0.1; cone(g, r, 0.3, 8, i % 2 ? [0.75, 0.52, 0.25] : [0.9, 0.9, 0.95], i * 0.2); }
  zcyl(g, 0.36, 0.3, [0.95, 0.62, 0.15], [0, 0, -0.32], 8); zcyl(g, 0.3, 0.1, DARK, [0, 0, -0.42], 8);
  for (let i = 0; i < 3; i++) { const q = new Geometry(); add(q, box(0.08, 0.1, 0.5, STEEL), [0, 0.34, 0.1], [0.42, 0, 0]); add(g, q, [0, 0, 0], [0, 0, (i / 3) * TAU]); }
});

// ---- 총구 섬광: 무기 성격에 맞는 모양. 두세 프레임만 보인다 ----
const spike = (g, a, len, w, up = 0) => { const q = new Geometry(); add(q, loft([[0, w, w], [len * 0.35, w * 1.1, w * 1.1], [len, 0.01, 0.01]], W)); add(g, q, [0, 0, 0], [Math.PI / 2 - up, a, 0]); };
export const FLASH_GEO = {
  cross: () => make((g) => { spike(g, 0, 1, 0.2); for (const s of [-1, 1]) { spike(g, s * 0.95, 0.55, 0.14); spike(g, s * 0.4, 0.4, 0.12, 0.8); } }),          // 기관총: 앞으로 길고 옆으로 갈라진 불꽃
  fan: () => make((g) => { for (let i = -2; i <= 2; i++) spike(g, i * 0.32, 1 - Math.abs(i) * 0.12, 0.2); add(g, Geometry.icosphere(0.24, 0, W)); }),       // 산탄총: 부채꼴
  blast: () => make((g) => { spike(g, 0, 0.9, 0.34); for (const s of [-1, 1]) spike(g, s * 1.35, 0.75, 0.24); add(g, Geometry.icosphere(0.32, 0, W)); }),   // 포: 포구 제퇴기 옆으로 뿜는 T자
  ring: () => make((g) => { for (let i = 0; i < 10; i++) { const a = (i / 10) * TAU; add(g, box(0.36, 0.08, 0.08, W), [Math.cos(a) * 0.5, Math.sin(a) * 0.5, 0], [0, 0, a + Math.PI / 2]); } spike(g, 0, 0.7, 0.12); }), // 빔, 자기 가속: 고리
  star: () => make((g) => { for (let i = 0; i < 6; i++) spike(g, (i / 6) * TAU, i % 2 ? 0.45 : 0.85, 0.12, 0.2); }),                                         // 전기, 도탄: 별
  vent: () => make((g) => { for (let i = 0; i < 5; i++) spike(g, (i / 5) * TAU, 0.7, 0.18, 0.95); }),                                                        // 미사일, 박격포: 위로 뿜는 연기 구멍
};
export const flameTongue = () => make((g) => { add(g, loft([[0, 0.5, 0.5], [0.4, 0.7, 0.7], [1, 0.05, 0.05]], W), [0, 0, 0], [Math.PI / 2, 0, 0]); });
export const shockGeo = (n = 28) => make((g) => { for (let i = 0; i < n; i++) { const a = (i / n) * TAU, b = ((i + 1) / n) * TAU, P = (q, r, y) => [Math.sin(q) * r, y, Math.cos(q) * r]; g.quad(P(a, 0.93, 0.02), P(b, 0.93, 0.02), P(b, 1, 0.06), P(a, 1, 0.06), W); } }); // 바닥을 훑는 충격파 띠
