// 구역 세트: 벽 조각, 기둥, 소품, 랜드마크(움직이는 대형 구조물), 바닥 표식
//  styleFor(ctx) → { piece(x,z,yaw,len,h), pillar(x,z,h), props:[fn(x,z)], landmark(x,z), decals() }
//  ctx.anim(geo, glow, [x,y,z], (o, t, dt) => ...) : 움직이는 부분 (o.position / o.rotation 을 바꾼다)
//  키 큰 것은 화면 뒤쪽(-x, -z)에만 세운다. 앞쪽에 세우면 기체를 가린다

import { Geometry } from '../engine/index.js';
import { STEEL, GREY, DARK, BRASS, lit, add, loft, box, seg, pipe, put } from './shapes.js';

const TAU = Math.PI * 2;
const RUST = [0.56, 0.33, 0.22], SNOW = [0.92, 0.95, 0.99], WARN = [0.9, 0.72, 0.2], INK = [0.15, 0.15, 0.18];
const at = (x, z, yaw, dx, dz) => [x + Math.sin(yaw) * dz + Math.cos(yaw) * dx, z + Math.cos(yaw) * dz - Math.sin(yaw) * dx];

// 바닥에 붙는 납작한 조각 (빛을 받는 윗면만)
const Y0 = 0.018;
export const flat = (g, x, z, w, d, yaw, c, y = Y0) => {
  const P = (a, b) => { const [px, pz] = at(x, z, yaw, a * w / 2, b * d / 2); return [px, y, pz]; };
  g.quad(P(-1, 1), P(1, 1), P(1, -1), P(-1, -1), c);
};
export const flatDisc = (g, x, z, r0, r1, c, n = 24, a0 = 0, arc = TAU, y = Y0) => {
  for (let i = 0; i < n; i++) {
    const a = a0 + (i / n) * arc, b = a0 + ((i + 1) / n) * arc, P = (q, r) => [x + Math.sin(q) * r, y, z + Math.cos(q) * r];
    if (r0 > 0) g.quad(P(a, r0), P(a, r1), P(b, r1), P(b, r0), c); else g.tri([x, y, z], P(a, r1), P(b, r1), c);
  }
};

export function styleFor(ctx) {
  const { zone, Z, R, geo, glow, colliders, lights, hx, hz } = ctx;
  const pick = (a) => a[(R() * a.length) | 0], rr = (a, b) => R.range(a, b);
  const block = (x, z, r) => colliders.push({ x, z, r, block: true });
  const row = (x, z, yaw, len, r) => { const n = Math.max(1, Math.round(len / (r * 1.3))); for (let i = 0; i < n; i++) { const t = n > 1 ? (i / (n - 1) - 0.5) * (len - r * 1.4) : 0; block(x + Math.sin(yaw) * t, z + Math.cos(yaw) * t, r); } };
  const rockAt = (x, z, r, col, sq = 0.8) => add(geo, Geometry.icosphere(r, 0, col || pick(Z.wall), { jitter: 0.3, seed: (R() * 1e6) | 0, squashY: sq }), [x, r * 0.3, z], [0, R() * 6, 0]);
  const light = (x, y, z, color, radius = 5, intensity = 0.7) => { if (lights.length < 5) lights.push({ position: [x, y, z], color, radius, intensity }); };
  // 위로 갈수록 좁아지는 다듬은 덩어리: [y, 폭, 깊이, 모따기]
  const block3 = (x, z, yaw, rings, c, g = geo, tilt = 0) => add(g, loft(rings, c), [x, 0, z], [0, yaw, tilt]);

  const S = {
    desert: {
      // 무너진 사암 성벽: 켜켜이 쌓인 돌, 흉벽, 부서진 단면
      piece(x, z, yaw, len, h) {
        const hh = h * rr(0.6, 1.08), c = pick(Z.stone);
        block3(x, z, yaw, [[0, 1.1, len, 0.02], [0.16, 1.1, len, 0.02], [0.2, 0.94, len, 0.02], [hh, 0.86, len, 0.02]], c);
        add(geo, box(0.96, 0.05, len, lit(c, 0.62)), [x, hh * 0.46, z], [0, yaw, 0]);
        if (R() < 0.45) block3(x, z, yaw, [[hh, 0.9, len * 0.46, 0.04], [hh + 0.26, 0.84, len * 0.42, 0.06]], lit(c, 1.1));
        else if (R() < 0.5) rockAt(...at(x, z, yaw, rr(0.7, 0.9) * (R() < 0.5 ? 1 : -1), 0), rr(0.16, 0.32), lit(c, 0.9));
      },
      // 세로 홈이 파인 신전 기둥. 셋 중 하나는 부러져 있다
      pillar(x, z, h) {
        const c = pick(Z.stone), broke = R() < 0.35, hh = broke ? h * 0.5 : h;
        block3(x, z, 0, [[0, 1.3, 1.3, 0.1], [0.24, 1.3, 1.3, 0.1], [0.32, 1.05, 1.05, 0.2]], lit(c, 0.85));
        add(geo, Geometry.cylinder(0.4, 0.46, hh - 0.3, 10, c), [x, 0.3, z]);
        for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU; add(geo, box(0.08, hh - 0.36, 0.08, lit(c, 0.65)), [x + Math.cos(a) * 0.41, 0.32, z + Math.sin(a) * 0.41], [0, -a, 0]); }
        if (broke) { add(geo, Geometry.cone(0.4, 0.3, 5, lit(c, 0.9)), [x + 0.06, hh, z], [0.3, 0, 0.2]); }
        else block3(x, z, 0, [[hh, 0.8, 0.8, 0.2], [hh + 0.14, 1.2, 1.2, 0.08], [hh + 0.36, 1.25, 1.25, 0.06]], lit(c, 1.08));
      },
      props: [
        // 갈비뼈가 드러난 거대 짐승 뼈
        (x, z) => { const y = R() * 3, B = [0.86, 0.8, 0.68]; for (let i = -2; i <= 2; i++) for (const s of [-1, 1]) { const [a, b] = at(x, z, y, 0, i * 0.62), [c, d] = at(x, z, y, s * 0.85, i * 0.62), [e, f] = at(x, z, y, s * 0.4, i * 0.62), k = 1.35 - Math.abs(i) * 0.2; pipe(geo, [[a, 0.15, b], [c, 0.5 * k, d], [e, 1.15 * k, f]], 0.07, B); } const [p, q] = at(x, z, y, 0, -1.6), [r, s] = at(x, z, y, 0, 1.6); pipe(geo, [[p, 0.12, q], [r, 0.12, s]], 0.1, lit(B, 0.9)); block3(r, s, y, [[0, 0.7, 0.7, 0.15], [0.45, 0.6, 0.8, 0.2], [0.62, 0.3, 0.4, 0.1]], B); row(x, z, y, 3, 0.7); },
        // 반쯤 묻힌 전차 잔해
        (x, z) => { const y = R() * 6; add(geo, loft([[0, 1.7, 2.4, 0.1], [0.5, 1.7, 2.6, 0.2], [0.72, 1.3, 2, 0.2]], RUST), [x, -0.12, z], [0.12, y, 0.1]); add(geo, loft([[0, 1, 1.1, 0.2], [0.42, 0.8, 0.9, 0.2]], lit(RUST, 0.8)), [x, 0.6, z], [0.1, y + 0.8, 0.12]); const [a, b] = at(x, z, y + 0.8, 0, 1.6); seg(geo, [x, 0.8, z], [a, 0.6, b], 0.16, 0.16, DARK); for (let i = 0; i < 3; i++) { const [c, d] = at(x, z, y, 0.95, i * 0.7 - 0.7); add(geo, Geometry.cylinder(0.3, 0.3, 0.2, 8, DARK), [c, 0.26, d], [0, y, Math.PI / 2]); } row(x, z, y, 2.4, 0.95); },
        // 선인장 무리
        (x, z) => { const G = [0.36, 0.5, 0.32]; for (const [dx, dz, h] of [[0, 0, 1.6], [0.7, 0.3, 0.9]]) { add(geo, Geometry.cylinder(0.17, 0.21, h, 7, G), [x + dx, 0, z + dz]); add(geo, Geometry.icosphere(0.17, 0, lit(G, 1.15)), [x + dx, h, z + dz]); if (h > 1) for (const s of [-1, 1]) pipe(geo, [[x + dx, 0.7 + s * 0.15, z + dz], [x + dx + s * 0.45, 0.75 + s * 0.15, z + dz], [x + dx + s * 0.45, 1.25 + s * 0.15, z + dz]], 0.1, G); } add(geo, Geometry.icosphere(0.09, 0, [1, 0.45, 0.6]), [x, 1.78, z]); block(x + 0.2, z + 0.1, 0.5); },
        (x, z) => { rockAt(x, z, rr(0.8, 1.2)); rockAt(x + 0.9, z + 0.5, 0.45); rockAt(x - 0.7, z + 0.7, 0.3); colliders.push({ x, z, r: 0.95 }); },
      ],
      // 석유 펌프: 보가 끄덕이고 추가 돈다
      landmark(x, z) {
        const y = Math.PI / 4, C = [0.72, 0.36, 0.22];
        block3(x, z, y, [[0, 1.9, 4, 0.06], [0.22, 1.9, 4, 0.06]], [0.5, 0.45, 0.42]);
        for (const s of [-1, 1]) for (const d of [-0.7, 0.7]) { const a = at(x, z, y, s * 0.55, d), b = at(x, z, y, s * 0.12, 0); seg(geo, [a[0], 0.2, a[1]], [b[0], 2.5, b[1]], 0.16, 0.16, C); }
        const q = at(x, z, y, 0, 1.45); block3(q[0], q[1], y, [[0.2, 1.1, 0.9, 0.1], [1, 1, 0.8, 0.15]], STEEL);
        const m = new Geometry(); add(m, box(0.24, 0.3, 3.8, C), [0, 0, 0]); add(m, loft([[0, 0.3, 0.3], [0.5, 0.34, 0.6], [1, 0.3, 0.3]], lit(C, 1.15)), [0, -0.45, -2]); add(m, box(0.5, 0.5, 0.5, DARK), [0, -0.1, 1.7]);
        ctx.anim(m, null, [x, 2.5, z], (o, t) => { o.rotation = [Math.sin(t * 1.3) * 0.24, y, 0]; });
        const w = new Geometry(); add(w, box(0.2, 0.9, 0.5, DARK), [0, -0.1, 0]); add(w, box(0.26, 0.4, 0.6, WARN), [0, 0.55, 0]); const e = at(x, z, y, 0.62, 1.45);
        ctx.anim(w, null, [e[0], 0.75, e[1]], (o, t) => { o.rotation = [t * 1.3, y, 0]; });
        const f = at(x, z, y, 0, -2.1); add(geo, Geometry.cylinder(0.16, 0.22, 0.9, 8, GREY), [f[0], 0, f[1]]); flatDisc(geo, f[0], f[1], 0, 1.3, [0.12, 0.1, 0.12], 14);
        row(x, z, y, 4.2, 1.1);
      },
      // 옛 도로 + 바퀴 자국 + 모래 언덕 물결
      decals() {
        const alongX = R() < 0.5, A = [0.36, 0.32, 0.33], L = (alongX ? hx : hz) * 2, off = rr(-3, 3);
        for (let t = -L / 2 + 1; t < L / 2 - 1; t += 1.9) { if (R() < 0.14) continue; const [px, pz] = alongX ? [t, off] : [off, t], w = 3.4 + rr(-0.3, 0.3); flat(geo, px, pz, alongX ? 1.95 : w, alongX ? w : 1.95, 0, lit(A, rr(0.94, 1.05))); if (R() < 0.7) flat(geo, px, pz, alongX ? 0.9 : 0.16, alongX ? 0.16 : 0.9, 0, [0.72, 0.62, 0.42], Y0 + 0.01); }
        for (let i = 0; i < 9; i++) { const x = rr(-hx + 2, hx - 2), z = rr(-hz + 2, hz - 2), y = 0.6 + rr(-0.2, 0.2); for (let k = 0; k < 3; k++) { const [a, b] = at(x, z, y, 0, k * 0.5); flat(geo, a, b, 2.4 - k * 0.5, 0.12, y, lit(Z.floor[0], 1.13)); } }
      },
    },

    factory: {
      // 프레스 가공 방벽: 골이 진 판, 위 경고 띠, 볼트 받침
      piece(x, z, yaw, len, h) {
        block3(x, z, yaw, [[0, 1.05, len, 0.01], [0.2, 1.05, len, 0.01], [0.26, 0.8, len, 0.01], [h - 0.12, 0.8, len, 0.01], [h, 0.92, len, 0.01]], pick(Z.wall));
        for (const s of [-1, 1]) { const [a, b] = at(x, z, yaw, s * 0.42, 0); add(geo, box(0.08, h * 0.62, len * 0.34, lit(Z.wall[0], 1.3)), [a, 0.28, b], [0, yaw, 0]); }
        for (const s of [-1, 1]) { const [a, b] = at(x, z, yaw, 0, s * len * 0.25); add(geo, box(0.94, 0.1, len * 0.5, s > 0 ? WARN : INK), [a, h, b], [0, yaw, 0]); }
      },
      // H 빔 기둥 + 경광등
      pillar(x, z, h) {
        block3(x, z, 0, [[0, 1.3, 1.3, 0.1], [0.2, 1.3, 1.3, 0.1]], WARN);
        for (const s of [-1, 1]) add(geo, box(0.86, h, 0.18, [0.42, 0.44, 0.5]), [x, 0.2, z + s * 0.36]);
        add(geo, box(0.2, h, 0.6, [0.32, 0.34, 0.4]), [x, 0.2, z]);
        for (let k = 0; k < 3; k++) add(geo, box(0.9, 0.08, 0.92, INK), [x, 0.6 + k * h * 0.28, z]);
        add(geo, box(1.05, 0.16, 1.05, [0.42, 0.44, 0.5]), [x, h + 0.2, z]); add(glow, Geometry.cylinder(0.14, 0.18, 0.2, 6, Z.lamp), [x, h + 0.36, z]);
      },
      props: [
        // 골판 컨테이너 (가끔 2단)
        (x, z) => { const y = R() < 0.5 ? 0 : Math.PI / 2, n = z < 0 && x < 0 && R() < 0.5 ? 2 : 1; for (let k = 0; k < n; k++) { const c = pick([[0.2, 0.5, 0.55], [0.82, 0.42, 0.2], [0.36, 0.5, 0.3], [0.62, 0.22, 0.24]]), yy = y + (k ? 0.12 : 0), b = 1.35 * k; add(geo, box(1.4, 1.3, 3, c), [x, b, z], [0, yy, 0]); for (let i = -4; i <= 4; i++) for (const s of [-1, 1]) { const [a, d] = at(x, z, yy, s * 0.71, i * 0.33); add(geo, box(0.06, 1.1, 0.12, lit(c, 0.7)), [a, b + 0.1, d], [0, yy, 0]); } for (const s of [-1, 1]) { const [a, d] = at(x, z, yy, 0, s * 1.51); add(geo, box(1.2, 1.1, 0.05, lit(c, 0.8)), [a, b + 0.1, d], [0, yy, 0]); add(geo, box(0.06, 1, 0.1, GREY), [a, b + 0.15, d], [0, yy, 0]); } } row(x, z, y, 3.2, 0.95); },
        // 파이프 더미
        (x, z) => { const y = R() * 3; for (const [d, h] of [[-0.62, 0.3], [0, 0.3], [0.62, 0.3], [-0.31, 0.82], [0.31, 0.82]]) { const [a, b] = at(x, z, y, d, -1.3); add(geo, Geometry.cylinder(0.3, 0.3, 2.6, 9, [0.5, 0.53, 0.58]), [a, h, b], [Math.PI / 2, y, 0]); const [e, f] = at(x, z, y, d, 1.32); add(geo, Geometry.cylinder(0.2, 0.2, 0.02, 9, INK), [e, h, f], [Math.PI / 2, y, 0]); } row(x, z, y, 2.8, 0.85); },
        // 발전기 + 도는 환풍기
        (x, z) => { block3(x, z, 0, [[0, 1.8, 1.8, 0.06], [0.2, 1.8, 1.8, 0.06], [0.24, 1.6, 1.6, 0.1], [1.2, 1.6, 1.6, 0.12], [1.36, 1.3, 1.3, 0.1]], [0.42, 0.45, 0.5]); add(glow, box(0.5, 0.3, 0.05, [0.3, 0.9, 0.6]), [x - 0.3, 0.7, z + 0.8]); add(geo, Geometry.cylinder(0.12, 0.12, 1.1, 7, GREY), [x - 0.5, 1.3, z - 0.4]); add(geo, Geometry.cylinder(0.52, 0.52, 0.1, 12, INK), [x + 0.12, 1.36, z]); const f = new Geometry(); for (let i = 0; i < 4; i++) add(f, box(0.16, 0.04, 0.46, GREY), [Math.sin(i * TAU / 4) * 0.24, 0, Math.cos(i * TAU / 4) * 0.24], [0, i * TAU / 4, 0.3]); ctx.anim(f, null, [x + 0.12, 1.5, z], (o, t) => { o.rotation = [0, t * 7, 0]; }); block(x, z, 1.05); },
        // 케이블 드럼
        (x, z) => { const y = R() * 3, C = [0.6, 0.44, 0.26]; for (const s of [-1, 1]) { const [a, b] = at(x, z, y, s * 0.45, 0); add(geo, Geometry.cylinder(0.75, 0.75, 0.12, 12, C), [a, 0.75, b], [0, y, Math.PI / 2]); } const [a, b] = at(x, z, y, 0.42, 0); add(geo, Geometry.cylinder(0.5, 0.5, 0.84, 12, INK), [a, 0.75, b], [0, y, Math.PI / 2]); block(x, z, 0.8); },
      ],
      // 맞물려 도는 거대 톱니와 유압 프레스
      landmark(x, z) {
        const gear = (r, n, c) => { const g = new Geometry(); add(g, Geometry.cylinder(r * 0.86, r * 0.86, 0.36, 18, c)); add(g, Geometry.cylinder(r * 0.5, r * 0.5, 0.42, 10, lit(c, 0.65))); add(g, Geometry.cylinder(r * 0.18, r * 0.18, 0.7, 8, WARN)); for (let i = 0; i < n; i++) { const a = (i / n) * TAU; add(g, box(r * 0.2, 0.34, r * 0.24, lit(c, 0.9)), [Math.sin(a) * r * 0.92, 0.01, Math.cos(a) * r * 0.92], [0, a, 0]); } return g; };
        block3(x, z, 0, [[0, 4.4, 3, 0.1], [0.3, 4.4, 3, 0.1]], [0.26, 0.27, 0.32]);
        ctx.anim(gear(1.35, 14, [0.6, 0.5, 0.34]), null, [x - 0.95, 0.3, z + 0.1], (o, t) => { o.rotation = [0, t * 0.7, 0]; });
        ctx.anim(gear(0.8, 8, [0.5, 0.53, 0.6]), null, [x + 1.15, 0.3, z + 0.3], (o, t) => { o.rotation = [0, -t * 0.7 * 14 / 8 + 0.2, 0]; });
        for (const s of [-1, 1]) add(geo, box(0.3, 3.2, 0.3, WARN), [x + 1.3 + s * 0.7, 0.3, z - 1]);
        add(geo, box(2, 0.5, 0.6, [0.42, 0.44, 0.5]), [x + 1.3, 3.2, z - 1]);
        const h = new Geometry(); add(h, box(1, 0.5, 0.5, STEEL)); add(h, Geometry.cylinder(0.12, 0.12, 1.4, 7, GREY), [0, 0.4, 0]); add(h, box(1.04, 0.1, 0.54, WARN), [0, 0.02, 0]);
        ctx.anim(h, null, [x + 1.3, 1, z - 1], (o, t) => { const k = t % 2.2; o.position = [x + 1.3, 0.5 + 1.3 * (k < 0.15 ? 1 - k / 0.15 : Math.min(1, Math.max(0, (k - 0.6) / 1.2))), z - 1]; });
        row(x, z, Math.PI / 2, 4.6, 1.3);
      },
      // 안전 통로, 번호, 배수구, 기름 얼룩
      decals() {
        const c = [0.72, 0.6, 0.22];
        for (const s of [-1, 1]) for (const [w, d, x, z] of [[hx * 2 - 5, 0.14, 0, s * 1.9], [0.14, hz * 2 - 5, s * 1.9, 0]]) flat(geo, x, z, w, d, 0, c);
        for (const [x, z, y] of [[hx - 4.5, 0, Math.PI / 2], [-hx + 4.5, 0, -Math.PI / 2], [0, hz - 4.5, 0], [0, -hz + 4.5, Math.PI]]) for (let k = 0; k < 2; k++) for (const s of [-1, 1]) { const [a, b] = at(x, z, y, s * 0.42, k * 0.8); flat(geo, a, b, 1.1, 0.24, y + s * 0.7, c, Y0 + 0.01); }
        for (let i = 0; i < 6; i++) { const x = rr(-hx + 3, hx - 3), z = rr(-hz + 3, hz - 3); if (i % 2) { flat(geo, x, z, 1.5, 1.5, 0, [0.2, 0.21, 0.25]); for (let k = -2; k <= 2; k++) flat(geo, x, z + k * 0.28, 1.3, 0.12, 0, [0.46, 0.48, 0.53], Y0 + 0.01); } else for (let k = 0; k < 3; k++) flatDisc(geo, x + rr(-0.7, 0.7), z + rr(-0.7, 0.7), 0, rr(0.4, 0.9), [0.17, 0.17, 0.21], 9, 0, TAU, Y0 + 0.004 * k); }
      },
    },

    crystal: {
      // 수정 능선: 각진 바위 + 한쪽으로 쏠린 수정 다발
      piece(x, z, yaw, len, h) {
        rockAt(x, z, rr(0.62, 0.8), null, 1); const c = pick(Z.stone);
        if (R() < 0.65) for (let k = 0; k < 3; k++) { const s = k - 1; add(glow, shard(0.13 + R() * 0.1, h * rr(0.8, 1.5), k === 1 ? c : lit(c, 0.7)), [x + s * 0.24, 0.1, z + rr(-0.2, 0.2)], [rr(-0.25, 0.25), R() * 6, -s * 0.35]); }
      },
      // 자라난 수정 기둥: 큰 것 하나에 작은 것 다섯
      pillar(x, z, h) {
        const c = pick(Z.stone); add(glow, shard(0.42, h * 1.15, c), [x, 0, z], [rr(-0.08, 0.08), R() * 6, rr(-0.08, 0.08)]);
        for (let k = 0; k < 5; k++) { const a = (k / 5) * TAU + R(); add(glow, shard(0.2, h * rr(0.35, 0.65), lit(c, 0.75)), [x + Math.sin(a) * 0.35, 0, z + Math.cos(a) * 0.35], [Math.cos(a) * 0.5, 0, -Math.sin(a) * 0.5]); }
        rockAt(x, z, 0.72, null, 0.5); light(x, 1.6, z, c, 4, 0.5);
      },
      props: [
        // 정동: 갈라진 바위 속 수정
        (x, z) => { const c = pick(Z.stone), y = R() * 6; for (const s of [-1, 1]) { const [a, b] = at(x, z, y, s * 0.62, 0); add(geo, Geometry.icosphere(0.85, 0, pick(Z.wall), { jitter: 0.22, seed: (R() * 1e6) | 0 }), [a, 0.35, b], [0, y, s * 0.3]); } for (let k = 0; k < 7; k++) add(glow, shard(0.11, rr(0.4, 0.95), k % 2 ? c : lit(c, 0.7)), [x + rr(-0.25, 0.25), 0.2, z + rr(-0.25, 0.25)], [rr(-0.5, 0.5), 0, rr(-0.5, 0.5)]); light(x, 1.2, z, c, 4, 0.6); colliders.push({ x, z, r: 1.15 }); },
        // 버섯 모양 발광 식물
        (x, z) => { const c = pick(Z.stone); for (const [dx, dz, h, r] of [[0, 0, 1.3, 0.62], [0.75, 0.3, 0.8, 0.42], [-0.5, 0.6, 0.6, 0.34]]) { pipe(geo, [[x + dx, 0, z + dz], [x + dx + 0.06, h * 0.5, z + dz], [x + dx, h, z + dz]], 0.07 + r * 0.05, [0.62, 0.6, 0.78]); add(geo, Geometry.cone(r, r * 0.6, 8, lit(c, 0.42)), [x + dx, h, z + dz]); add(glow, Geometry.cylinder(r * 0.8, r * 0.95, 0.05, 8, c), [x + dx, h - 0.05, z + dz]); } light(x, 1, z, c, 3.5, 0.5); block(x, z + 0.2, 0.7); },
        // 떠 있는 수정 조각과 받침 바위
        (x, z) => { const c = pick(Z.stone), g = new Geometry(); add(g, shard(0.34, 1.1, c)); add(g, shard(0.34, 0.6, lit(c, 0.7)), [0, 0, 0], [Math.PI, 0, 0]); rockAt(x, z, 0.7, null, 0.5); ctx.anim(null, g, [x, 1.3, z], (o, t) => { o.rotation = [0, t * 0.9, 0.12]; o.position = [x, 1.25 + Math.sin(t * 1.6 + x) * 0.18, z]; }); block(x, z, 0.75); },
        (x, z) => { rockAt(x, z, rr(0.8, 1.1), null, 1.1); rockAt(x + 0.8, z + 0.5, 0.4); add(glow, shard(0.12, 0.7, pick(Z.stone)), [x + 0.6, 0, z - 0.6], [0.3, 0, -0.3]); colliders.push({ x, z, r: 0.95 }); },
      ],
      // 공명석: 거대 수정 둘레로 고리와 조각이 돈다
      landmark(x, z) {
        const c = Z.stone[0], d = Z.stone[1];
        for (let i = 0; i < 9; i++) { const a = (i / 9) * TAU; rockAt(x + Math.sin(a) * 1.9, z + Math.cos(a) * 1.9, rr(0.4, 0.7)); }
        flatDisc(glow, x, z, 1.3, 1.42, lit(c, 0.8), 24); flatDisc(glow, x, z, 0.8, 0.86, lit(d, 0.8), 18);
        const m = new Geometry(); add(m, shard(0.8, 2.6, c)); add(m, shard(0.8, 1.1, lit(c, 0.65)), [0, 0, 0], [Math.PI, 0, 0]);
        ctx.anim(null, m, [x, 1.7, z], (o, t) => { o.position = [x, 1.7 + Math.sin(t * 0.9) * 0.2, z]; o.rotation = [0, t * 0.35, 0]; });
        const q = new Geometry(); for (let i = 0; i < 6; i++) { const a = (i / 6) * TAU; add(q, shard(0.13, 0.55, d), [Math.sin(a) * 1.7, Math.sin(i * 2) * 0.35, Math.cos(a) * 1.7], [0.3, a, 0]); }
        ctx.anim(null, q, [x, 1.6, z], (o, t) => { o.rotation = [0.12, -t * 0.8, 0]; });
        light(x, 2.2, z, c, 8, 1); block(x, z, 2.1);
      },
      // 바닥을 가르는 빛줄기, 이끼 웅덩이
      decals() {
        for (let i = 0; i < 6; i++) { let x = rr(-hx + 3, hx - 3), z = rr(-hz + 3, hz - 3), a = R() * TAU; const c = lit(pick(Z.stone), 0.5); for (let k = 0; k < 6; k++) { const l = rr(0.6, 1.3); flat(glow, x + Math.sin(a) * l / 2, z + Math.cos(a) * l / 2, 0.1 - k * 0.01, l, a, c); x += Math.sin(a) * l; z += Math.cos(a) * l; a += rr(-0.8, 0.8); } }
        for (let i = 0; i < 12; i++) flatDisc(geo, rr(-hx + 2, hx - 2), rr(-hz + 2, hz - 2), 0, rr(0.7, 1.9), pick([[0.24, 0.36, 0.5], [0.4, 0.3, 0.54], [0.2, 0.22, 0.4]]), 7, R() * 6, TAU, Y0 + 0.002 * i);
      },
    },

    foundry: {
      // 주철 방벽: 두꺼운 아랫단, 쇳물이 비치는 창살
      piece(x, z, yaw, len, h) {
        const hh = h * rr(0.88, 1.04); block3(x, z, yaw, [[0, 1.15, len, 0.02], [0.3, 1.1, len, 0.02], [0.4, 0.86, len, 0.02], [hh, 0.8, len, 0.02]], pick(Z.wall)); add(geo, box(0.95, 0.12, len, lit(Z.wall[1], 1.5)), [x, hh, z], [0, yaw, 0]);
        if (R() < 0.6) { add(glow, box(0.88, 0.26, len * 0.6, pick(Z.stone)), [x, 0.52, z], [0, yaw, 0]); for (let k = -1; k <= 1; k++) { const [a, b] = at(x, z, yaw, 0, k * len * 0.18); add(geo, box(0.94, 0.3, 0.07, Z.wall[0]), [a, 0.5, b], [0, yaw, 0]); } }
      },
      // 용광로 굴뚝
      pillar(x, z, h) {
        const c = pick(Z.wall); block3(x, z, 0, [[0, 1.5, 1.5, 0.3], [0.4, 1.4, 1.4, 0.3], [0.8, 1, 1, 0.3], [h, 0.8, 0.8, 0.24], [h + 0.2, 1, 1, 0.3]], c); for (const y of [0.9, h * 0.65]) add(geo, Geometry.cylinder(0.58, 0.58, 0.12, 8, BRASS), [x, y, z]);
        add(glow, Geometry.cylinder(0.36, 0.36, 0.05, 8, [1, 0.6, 0.18]), [x, h + 0.18, z]); add(glow, box(0.44, 0.34, 0.1, [1, 0.5, 0.14]), [x, 0.35, z + 0.72]); add(glow, box(0.1, 0.34, 0.44, [1, 0.5, 0.14]), [x + 0.72, 0.35, z]);
      },
      props: [
        // 쇳물 도가니 + 손잡이
        (x, z) => { add(geo, loft([[0, 1.1, 1.1, 0.35], [0.7, 1.7, 1.7, 0.5], [1.1, 1.8, 1.8, 0.5], [1.2, 1.9, 1.9, 0.5]], [0.36, 0.31, 0.3]), [x, 0, z]); add(glow, Geometry.cylinder(0.72, 0.72, 0.06, 10, [1, 0.62, 0.2]), [x, 1.17, z]); for (const s of [-1, 1]) { add(geo, box(0.24, 1.3, 0.24, STEEL), [x + s * 1.05, 0, z]); add(geo, box(0.3, 0.2, 0.3, BRASS), [x + s * 1.05, 1.1, z]); } light(x, 1.9, z, [1, 0.5, 0.2], 5, 0.8); block(x, z, 1.05); },
        // 갓 부은 주괴 더미
        (x, z) => { const y = R() * 3; for (let k = 0; k < 3; k++) for (let i = 0; i < 3 - k; i++) { const [a, b] = at(x, z, y, (i - (2 - k) / 2) * 0.7, 0); add(k === 2 ? glow : geo, loft([[0, 0.6, 1.6], [0.32, 0.46, 1.4]], k === 2 ? [1, 0.5, 0.16] : k ? [0.62, 0.34, 0.24] : [0.44, 0.38, 0.38]), [a, k * 0.33, b], [0, y, 0]); } block(x, z, 1); },
        // 모루와 큰 망치
        (x, z) => { const y = R() * 3; add(geo, loft([[0, 1, 1.2, 0.1], [0.2, 0.9, 1.1, 0.1], [0.4, 0.5, 0.7, 0.05], [0.6, 0.5, 0.7, 0.05], [0.72, 0.74, 1.7, 0.1], [1, 0.74, 1.8, 0.1]], [0.46, 0.44, 0.48]), [x, 0, z], [0, y, 0]); add(glow, box(0.24, 0.1, 0.9, [1, 0.55, 0.18]), [x, 1, z], [0, y, 0]); const [a, b] = at(x, z, y, 1.1, 0.2); seg(geo, [a, 0.1, b], [x, 1.35, z], 0.1, 0.1, [0.5, 0.34, 0.22]); add(geo, box(0.45, 0.42, 0.7, STEEL), [a, 0, b], [0, y, 0]); block(x, z, 0.95); },
        (x, z) => { rockAt(x, z, rr(0.85, 1.15)); rockAt(x + 0.9, z + 0.3, 0.4); add(glow, box(0.5, 0.06, 0.08, [1, 0.5, 0.15]), [x + 0.2, 0.62, z + 0.72], [0, 0, 0.4]); colliders.push({ x, z, r: 0.95 }); },
      ],
      // 고로: 기울었다 서는 큰 도가니에서 쇳물이 떨어진다
      landmark(x, z) {
        const C = [0.4, 0.33, 0.33];
        for (const s of [-1, 1]) { add(geo, loft([[0, 0.9, 1.3, 0.1], [0.4, 0.7, 1.1, 0.1], [2.7, 0.4, 0.5, 0.05]], STEEL), [x + s * 1.75, 0, z]); add(geo, Geometry.cylinder(0.24, 0.24, 0.5, 8, BRASS), [x + s * 1.75 + (s > 0 ? 0.25 : 0.25), 2.5, z], [0, 0, Math.PI / 2]); }
        const m = new Geometry(), e = new Geometry(); add(m, loft([[-1.4, 1, 1, 0.3], [-0.9, 2, 2, 0.55], [0.5, 2.3, 2.3, 0.6], [0.7, 2.5, 2.5, 0.6]], C)); add(m, box(0.7, 0.3, 0.6, C), [0, 0.42, 1.3]); add(m, box(2.45, 0.16, 2.45, BRASS), [0, -0.1, 0]); add(e, Geometry.cylinder(1, 1, 0.05, 12, [1, 0.62, 0.2]), [0, 0.68, 0]);
        ctx.anim(m, e, [x, 2.4, z], (o, t) => { o.rotation = [Math.max(0, Math.sin(t * 0.7)) * 0.42, 0, 0]; });
        const s = new Geometry(); add(s, box(0.3, 2.1, 0.22, [1, 0.72, 0.3])); ctx.anim(null, s, [x, 0.1, z + 1.75], (o, t) => { const k = Math.max(0, Math.sin(t * 0.7) - 0.35) * 1.5; o.scale = [Math.min(1, k * 1.6) + 0.001, 1, Math.min(1, k * 1.6) + 0.001]; });
        add(geo, loft([[0, 2.4, 1.6, 0.1], [0.4, 2.6, 1.8, 0.1]], lit(C, 0.8)), [x, 0, z + 1.7]); add(glow, box(2.1, 0.05, 1.3, [1, 0.55, 0.16]), [x, 0.38, z + 1.7]);
        light(x, 1.6, z + 2.2, [1, 0.5, 0.2], 8, 1.1); block(x, z, 1.5); block(x - 1.6, z, 0.9); block(x + 1.6, z, 0.9); block(x, z + 1.7, 1.3);
      },
      // 쇳물 홈(장식)과 격자 철판
      decals() {
        for (const s of [-1, 1]) { const z = s * hz * rr(0.5, 0.75); for (let x = -hx + 2; x < hx - 2; x += 1.6) { if (Math.abs(x) < 3) continue; flat(geo, x, z, 1.62, 0.62, 0, [0.16, 0.12, 0.13]); flat(glow, x, z, 1.62, 0.16 + 0.05 * Math.sin(x), 0, [0.7, 0.25, 0.08], Y0 + 0.01); } }
        for (let i = 0; i < 7; i++) { const x = rr(-hx + 3, hx - 3), z = rr(-hz + 3, hz - 3); flat(geo, x, z, 2.6, 2.6, 0, [0.33, 0.29, 0.31]); for (let k = -2; k <= 2; k++) { flat(geo, x + k * 0.5, z, 0.1, 2.4, 0, [0.46, 0.4, 0.41], Y0 + 0.01); } }
      },
    },

    tundra: {
      // 얼음 방벽: 투명한 켜 + 쌓인 눈 + 고드름
      piece(x, z, yaw, len, h) {
        const hh = h * rr(0.78, 1.05), c = pick([[0.52, 0.68, 0.84], [0.6, 0.76, 0.9], [0.45, 0.6, 0.78]]); block3(x, z, yaw, [[0, 1.1, len, 0.03], [hh * 0.5, 0.92, len, 0.03], [hh, 0.8, len, 0.03]], c); block3(x, z, yaw, [[hh - 0.04, 0.96, len + 0.04, 0.04], [hh + 0.16, 0.7, len, 0.1]], SNOW);
        const [a, b] = at(x, z, yaw, 0.6, 0); if (R() < 0.5) add(geo, Geometry.icosphere(0.4, 0, SNOW, { squashY: 0.5, jitter: 0.15, seed: (R() * 1e6) | 0 }), [a, 0.02, b]);
      },
      pillar(x, z, h) {
        for (let k = 0; k < 5; k++) { const a = (k / 5) * TAU, r = k ? 0.34 : 0; add(geo, shard(k ? 0.22 : 0.4, h * (k ? rr(0.4, 0.7) : 1.1), pick([[0.55, 0.74, 0.92], [0.68, 0.85, 0.97], [0.46, 0.62, 0.82]])), [x + Math.sin(a) * r, 0, z + Math.cos(a) * r], [Math.cos(a) * 0.3 * !!k, k, -Math.sin(a) * 0.3 * !!k]); }
        add(geo, Geometry.icosphere(0.85, 0, SNOW, { squashY: 0.3, jitter: 0.12, seed: (R() * 1e6) | 0 }), [x, 0.05, z]);
      },
      props: [
        // 눈 덮인 침엽수
        (x, z) => { const n = R() < 0.5 ? 2 : 1; for (let k = 0; k < n; k++) { const px = x + k * 1.1, pz = z + k * 0.5, s = k ? 0.7 : 1; add(geo, Geometry.cylinder(0.12 * s, 0.17 * s, 0.6, 6, [0.4, 0.3, 0.26]), [px, 0, pz]); for (let i = 0; i < 3; i++) { add(geo, Geometry.cone((0.85 - i * 0.2) * s, 0.8 * s, 7, [0.22, 0.42, 0.42]), [px, (0.4 + i * 0.5) * s, pz], [0, i, 0]); add(geo, Geometry.cone((0.6 - i * 0.15) * s, 0.5 * s, 7, SNOW), [px, (0.72 + i * 0.5) * s, pz], [0, i, 0]); } block(px, pz, 0.55 * s); } },
        // 얼어붙은 메카 잔해: 무릎 꿇은 몸통
        (x, z) => { const y = R() * 6, C = [0.42, 0.45, 0.54]; add(geo, loft([[0, 1.1, 0.8, 0.15], [0.5, 1.5, 1.1, 0.2], [0.9, 1.3, 0.9, 0.2]], C), [x, 0.05, z], [0.35, y, 0.15]); add(geo, loft([[0, 0.5, 0.5, 0.1], [0.4, 0.4, 0.45, 0.12]], lit(C, 1.25)), [x + Math.sin(y) * 0.35, 0.95, z + Math.cos(y) * 0.35], [0.5, y, 0]); add(glow, box(0.3, 0.07, 0.05, [1, 0.35, 0.3]), [x + Math.sin(y) * 0.68, 1.08, z + Math.cos(y) * 0.68], [0.5, y, 0]); const [a, b] = at(x, z, y, 1, 0.8); pipe(geo, [[x, 0.7, z], [a, 0.5, b], [a + Math.sin(y) * 0.8, 0.1, b + Math.cos(y) * 0.8]], 0.2, lit(C, 0.8)); add(geo, Geometry.icosphere(1, 0, SNOW, { squashY: 0.35, jitter: 0.15, seed: (R() * 1e6) | 0 }), [x - Math.sin(y) * 0.5, 0.1, z - Math.cos(y) * 0.5]); row(x, z, y, 2, 0.95); },
        // 탐사 텐트와 깃발
        (x, z) => { const C = [0.92, 0.46, 0.22]; add(geo, loft([[0, 2, 2.4, 0.1], [0.5, 1.8, 2.3, 0.1], [1.25, 0.3, 2.1, 0.05]], C), [x, 0, z]); add(geo, box(0.7, 0.8, 0.05, DARK), [x, 0, z + 1.18]); add(geo, box(0.4, 0.1, 2.2, SNOW), [x, 1.23, z]); add(geo, Geometry.cylinder(0.05, 0.05, 2, 5, GREY), [x + 1.3, 0, z + 0.9]); const f = new Geometry(); add(f, box(0.7, 0.4, 0.03, C), [0.38, 0, 0]); ctx.anim(f, null, [x + 1.3, 1.6, z + 0.9], (o, t) => { o.rotation = [0, Math.sin(t * 3) * 0.35, 0]; }); block(x, z, 1.25); },
        (x, z) => { rockAt(x, z, rr(0.8, 1.1), [0.44, 0.5, 0.6]); add(geo, Geometry.icosphere(0.75, 0, SNOW, { squashY: 0.35, jitter: 0.1, seed: (R() * 1e6) | 0 }), [x, 0.72, z]); colliders.push({ x, z, r: 0.95 }); },
      ],
      // 관측 기지: 도는 풍차와 깜빡이는 탑
      landmark(x, z) {
        add(geo, loft([[0, 3, 2.4, 0.3], [0.3, 3, 2.4, 0.3], [0.4, 2.6, 2, 0.4], [1.4, 2.5, 1.9, 0.5], [1.7, 1.8, 1.2, 0.5]], [0.78, 0.42, 0.3]), [x, 0, z]); add(geo, loft([[1.6, 2.2, 1.6, 0.5], [1.86, 1.5, 0.9, 0.4]], SNOW), [x, 0, z]);
        for (const s of [-1, 0, 1]) add(glow, box(0.42, 0.34, 0.06, [1, 0.85, 0.5]), [x + s * 0.7, 0.8, z + 1]); add(geo, box(0.06, 0.9, 0.6, DARK), [x + 1.29, 0.35, z]);
        add(geo, Geometry.cylinder(0.09, 0.16, 3.6, 6, GREY), [x - 1.9, 0, z - 0.4]); add(geo, box(0.3, 0.3, 0.6, [0.9, 0.9, 0.94]), [x - 1.9, 3.5, z - 0.4]);
        const w = new Geometry(); for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU; add(w, loft([[0, 0.1, 0.06], [0.3, 0.26, 0.05], [1.5, 0.08, 0.03]], [0.95, 0.95, 0.98]), [0, 0, 0], [0, 0, a]); } add(w, box(0.22, 0.22, 0.2, [0.9, 0.35, 0.25]), [0, -0.11, 0.02]); ctx.anim(w, null, [x - 1.9, 3.65, z + 0.02], (o, t) => { o.rotation = [0, 0, t * 2.2]; });
        const b = new Geometry(); add(b, Geometry.icosphere(0.14, 0, [1, 0.3, 0.3])); add(geo, Geometry.cylinder(0.03, 0.04, 1.6, 5, GREY), [x + 0.8, 1.7, z - 0.3]); ctx.anim(null, b, [x + 0.8, 3.35, z - 0.3], (o, t) => { const k = t % 1.4 < 0.25 ? 1 : 0.35; o.scale = [k, k, k]; });
        light(x, 1.2, z + 1.8, [1, 0.8, 0.5], 4, 0.35); block(x, z, 1.6); block(x - 1.9, z - 0.4, 0.4);
      },
      // 언 웅덩이(금 간 얼음), 발자국
      decals() {
        for (let i = 0; i < 5; i++) { const x = rr(-hx + 4, hx - 4), z = rr(-hz + 4, hz - 4), r = rr(1.4, 2.6); flatDisc(geo, x, z, 0, r, [0.5, 0.7, 0.88], 9, R() * 6); flatDisc(geo, x + 0.1, z + 0.1, 0, r * 0.75, [0.6, 0.79, 0.94], 8, R() * 6, TAU, Y0 + 0.008); for (let k = 0; k < 4; k++) { const a = R() * TAU; flat(geo, x + Math.sin(a) * r * 0.35, z + Math.cos(a) * r * 0.35, 0.06, r * 0.7, a, [0.86, 0.95, 1], Y0 + 0.016); } }
        for (let i = 0; i < 3; i++) { let x = rr(-hx + 3, hx - 3), z = rr(-hz + 3, hz - 3), a = R() * TAU; for (let k = 0; k < 9; k++) { const [p, q] = at(x, z, a, (k % 2 ? 1 : -1) * 0.3, 0); flat(geo, p, q, 0.26, 0.42, a, [0.56, 0.62, 0.76]); x += Math.sin(a) * 0.75; z += Math.cos(a) * 0.75; a += rr(-0.2, 0.2); } }
      },
    },

    orbital: {
      // 격벽: 단차 판넬 + 청록 띠 + 손잡이
      piece(x, z, yaw, len, h) {
        block3(x, z, yaw, [[0, 1.05, len, 0.01], [0.16, 1.05, len, 0.01], [0.24, 0.74, len, 0.01], [h - 0.3, 0.74, len, 0.01], [h - 0.2, 0.6, len, 0.01], [h, 0.6, len, 0.01]], pick(Z.wall)); add(glow, box(0.77, 0.07, len * 0.88, Z.stone[0]), [x, h - 0.42, z], [0, yaw, 0]);
        if (R() < 0.4) for (const s of [-1, 1]) { const [a, b] = at(x, z, yaw, s * 0.4, 0); add(geo, box(0.1, 0.36, len * 0.4, [0.62, 0.65, 0.74]), [a, 0.3, b], [0, yaw, 0]); }
      },
      // 전력 기둥: 떠 있는 고리
      pillar(x, z, h) {
        block3(x, z, 0, [[0, 1.4, 1.4, 0.4], [0.24, 1.4, 1.4, 0.4], [0.36, 1, 1, 0.3], [0.6, 0.7, 0.7, 0.2]], [0.46, 0.48, 0.57]); add(geo, Geometry.cylinder(0.3, 0.3, h - 0.6, 8, [0.36, 0.38, 0.46]), [x, 0.5, z]); block3(x, z, 0, [[h - 0.2, 0.7, 0.7, 0.2], [h, 1, 1, 0.3], [h + 0.2, 0.8, 0.8, 0.3]], [0.46, 0.48, 0.57]); add(glow, Geometry.cylinder(0.33, 0.33, h - 1.6, 8, lit(Z.stone[0], 0.6)), [x, 0.9, z]);
      },
      props: [
        // 제어 콘솔 + 홀로그램 구
        (x, z) => { add(geo, loft([[0, 1.9, 1, 0.1], [0.6, 1.8, 0.8, 0.1], [0.95, 1.9, 1.1, 0.1]], [0.44, 0.46, 0.56]), [x, 0, z]); for (const s of [-1, 0, 1]) add(glow, box(0.44, 0.04, 0.5, s ? Z.stone[0] : [1, 0.6, 0.25]), [x + s * 0.56, 0.95, z]); const g = new Geometry(); add(g, Geometry.icosphere(0.34, 1, lit(Z.stone[0], 0.7), { jitter: 0.05 })); add(g, box(1, 0.03, 0.06, Z.stone[1])); ctx.anim(null, g, [x, 1.65, z], (o, t) => { o.rotation = [0.3, t * 1.2, 0]; }); block(x, z, 1); },
        // 화물 포드
        (x, z) => { const y = R() * 3, [a, b] = at(x, z, y, 0, -1.2); add(geo, Geometry.cylinder(0.62, 0.62, 2.4, 10, [0.7, 0.72, 0.8]), [a, 0.66, b], [Math.PI / 2, y, 0]); for (const d of [-0.85, 0.85]) { const [c, e] = at(x, z, y, 0, d - 0.1); add(geo, Geometry.cylinder(0.68, 0.68, 0.2, 10, [0.3, 0.32, 0.4]), [c, 0.66, e], [Math.PI / 2, y, 0]); add(geo, box(1.2, 0.3, 0.24, DARK), [c, 0, e], [0, y, 0]); } const [p, q] = at(x, z, y, 0, -0.07); add(glow, Geometry.cylinder(0.64, 0.64, 0.14, 10, [1, 0.6, 0.2]), [p, 0.66, q], [Math.PI / 2, y, 0]); row(x, z, y, 2.6, 0.8); },
        // 배양 캡슐
        (x, z) => { block3(x, z, 0, [[0, 1.5, 1.5, 0.4], [0.3, 1.4, 1.4, 0.4], [0.4, 1.1, 1.1, 0.3]], [0.46, 0.48, 0.57]); add(glow, Geometry.cylinder(0.42, 0.42, 1.2, 9, lit(Z.stone[1], 0.42)), [x, 0.4, z]); for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.78; add(geo, box(0.12, 1.3, 0.12, [0.7, 0.72, 0.8]), [x + Math.sin(a) * 0.5, 0.36, z + Math.cos(a) * 0.5]); } block3(x, z, 0, [[1.6, 1.2, 1.2, 0.35], [1.85, 0.9, 0.9, 0.3]], [0.46, 0.48, 0.57]); light(x, 1.2, z, Z.stone[1], 4, 0.6); block(x, z, 0.8); },
        // 통신 안테나 접시
        (x, z) => { block3(x, z, 0, [[0, 1.2, 1.2, 0.3], [0.3, 1, 1, 0.3]], [0.42, 0.44, 0.52]); add(geo, Geometry.cylinder(0.12, 0.16, 0.9, 6, GREY), [x, 0.3, z]); const d = new Geometry(), e = new Geometry(); const D = dishGeo(0.85, [0.7, 0.73, 0.82], Z.stone[0]), tip = new Geometry(); add(d, D, [0, 0.1, 0], [0.85, 0, 0]); add(tip, Geometry.icosphere(0.11, 0, [1, 0.4, 0.4]), [0, 0.74, 0]); add(e, tip, [0, 0.1, 0], [0.85, 0, 0]); ctx.anim(d, e, [x, 1.15, z], (o, t) => { o.rotation = [0, Math.sin(t * 0.5) * 1.4, 0]; }); block(x, z, 0.75); },
      ],
      // 반응로: 고리 셋이 서로 다른 축으로 돈다
      landmark(x, z) {
        const c = Z.stone[0], d = Z.stone[1]; block3(x, z, 0, [[0, 3.6, 3.6, 1], [0.24, 3.6, 3.6, 1], [0.4, 2.8, 2.8, 0.8], [0.7, 1.6, 1.6, 0.5], [0.95, 1, 1, 0.3]], [0.44, 0.46, 0.56]);
        for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.785; put(geo, [[0, 0.5, 0.7, 0.1], [1, 0.36, 0.5, 0.1], [1.5, 0.16, 0.2]], [0.6, 0.63, 0.72], [x + Math.sin(a) * 1.75, 0.1, z + Math.cos(a) * 1.75], [-0.25, a, 0]); }
        const core = new Geometry(); add(core, Geometry.icosphere(0.55, 1, [0.8, 1, 1])); ctx.anim(null, core, [x, 2.1, z], (o, t) => { const k = 1 + Math.sin(t * 4) * 0.08; o.scale = [k, k, k]; });
        const hoop = (r, col) => { const g = new Geometry(), n = 18; for (let i = 0; i < n; i++) { const a = (i / n) * TAU; add(g, box(TAU * r / n * 1.02, 0.12, 0.14, i % 6 ? [0.66, 0.69, 0.78] : col), [Math.cos(a) * r, Math.sin(a) * r, 0], [0, 0, a + Math.PI / 2]); } return g; };
        ctx.anim(hoop(1.35, c), null, [x, 2.1, z], (o, t) => { o.rotation = [t * 0.8, t * 0.3, 0]; }); ctx.anim(hoop(1.02, d), null, [x, 2.1, z], (o, t) => { o.rotation = [0.6, -t * 1.1, t * 0.5]; });
        flatDisc(glow, x, z, 2.1, 2.2, lit(c, 0.8), 28); light(x, 2.2, z, c, 8, 1); block(x, z, 2);
      },
      // 착륙장 표식, 안내선, 바닥 조명
      decals() {
        const c = lit(Z.stone[0], 0.55); flatDisc(geo, 0, 0, 2.7, 2.95, [0.62, 0.65, 0.74], 32); for (let i = 0; i < 4; i++) flatDisc(glow, 0, 0, 3.15, 3.25, c, 6, i * TAU / 4 + 0.35, 0.87);
        for (const [x, z, y] of [[1, 0, Math.PI / 2], [-1, 0, -Math.PI / 2], [0, 1, 0], [0, -1, Math.PI]]) for (let d = 4.4; d < (x ? hx : hz) - 1.5; d += 1.3) flat(glow, x * d, z * d, 0.16, 0.6, y, c);
        for (let i = 0; i < 6; i++) { const x = Math.round(rr(-hx + 3, hx - 3)), z = Math.round(rr(-hz + 3, hz - 3)); flat(geo, x, z, 2, 2, 0, [0.46, 0.48, 0.57]); flat(geo, x, z, 1.76, 1.76, 0, [0.26, 0.28, 0.34], Y0 + 0.008); flat(geo, x, z, 1.2, 0.14, 0.785, WARN, Y0 + 0.016); }
      },
    },
  };
  return { ...S[zone], rock: rockAt };
}
// 오목한 접시 안테나: 안쪽으로 파인 판 + 테두리 + 세 다리로 받친 수신기 (+Y 를 바라본다)
function dishGeo(R, c, rim) {
  const g = new Geometry(), n = 14, P = (r, y, t) => [Math.cos(t) * r, y, Math.sin(t) * r], step = [[0.1, 0, 0.45], [0.5, 0.07, 0.72], [0.86, 0.24, 0.98], [1, 0.36, 0]];
  for (let k = 0; k < 3; k++) for (let i = 0; i < n; i++) {
    const a = (i / n) * TAU, b = ((i + 1) / n) * TAU, [r0, y0, q] = step[k], [r1, y1] = step[k + 1], col = lit(c, q * (i % 2 ? 1 : 0.9));
    g.quad(P(r0 * R, y0 * R, b), P(r0 * R, y0 * R, a), P(r1 * R, y1 * R, a), P(r1 * R, y1 * R, b), col); g.quad(P(r0 * R, y0 * R - 0.05, a), P(r0 * R, y0 * R - 0.05, b), P(r1 * R, y1 * R - 0.05, b), P(r1 * R, y1 * R - 0.05, a), STEEL);
    if (k === 2) g.quad(P(R * 1.02, y1 * R - 0.07, b), P(R * 1.02, y1 * R - 0.07, a), P(R * 1.02, y1 * R + 0.04, a), P(R * 1.02, y1 * R + 0.04, b), rim), g.quad(P(R * 0.94, y1 * R + 0.04, b), P(R * 1.02, y1 * R + 0.04, b), P(R * 1.02, y1 * R + 0.04, a), P(R * 0.94, y1 * R + 0.04, a), rim);
  }
  for (let i = 0; i < 3; i++) { const t = (i / 3) * TAU + 0.5; seg(g, P(R * 0.8, R * 0.24, t), [0, 0.7, 0], 0.045, 0.045, GREY); }
  add(g, Geometry.cylinder(0.16, 0.2, 0.2, 8, STEEL), [0, -0.16, 0]);
  return g;
}
// 수정/고드름: 가운데가 굵고 끝이 뾰족한 육각 결정 (바닥 y=0)
function shard(r, h, c) { const g = new Geometry(); add(g, Geometry.cylinder(r, r * 0.7, h * 0.62, 5, c, { caps: false })); add(g, Geometry.cone(r, h * 0.38, 5, lit(c, 1.25)), [0, h * 0.62, 0]); return g; }
