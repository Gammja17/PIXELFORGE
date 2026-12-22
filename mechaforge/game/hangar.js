// 격납고: ㄱ자 벽으로 둘러싸인 정비고. 카메라는 +x+z 쪽에서 내려다보므로 벽과 키 큰 것은 -x, -z 쪽에만 둔다
//  buildHangar(scene) → { show(on), update(t, dt, fx), lights }

import { Geometry, Mesh, Material } from '../engine/index.js';
import { DARK, GREY, STEEL, BRASS, lit, add, loft, box, pipe, seg, vent } from './shapes.js';
import { flat, flatDisc } from './scenery.js';

const TAU = Math.PI * 2, W = -3.7, WARN = [0.92, 0.72, 0.2], INK = [0.13, 0.13, 0.17], CY = [0.4, 0.9, 1], OR = [1, 0.62, 0.25];

export function buildHangar(scene) {
  const g = new Geometry(), glow = new Geometry(), anims = [];
  const P1 = [0.3, 0.32, 0.4], P2 = [0.25, 0.27, 0.34];
  // 바닥: 큰 철판 + 이음새, 정비 구역 표시
  for (let i = -7; i <= 7; i++) for (let j = -7; j <= 7; j++) flat(g, i * 1.6, j * 1.6, 1.54, 1.54, 0, (i * 5 + j * 3) % 4 === 0 ? [0.25, 0.26, 0.32] : (i + j) & 1 ? [0.22, 0.23, 0.29] : [0.2, 0.21, 0.265], -0.01);
  flat(g, 0, 0, 30, 30, 0, [0.12, 0.12, 0.16], -0.03);
  for (let i = 0; i < 40; i++) { const a = (i / 40) * TAU; flatDisc(g, 0, 0, 2.5, 2.78, i & 1 ? WARN : INK, 1, a, TAU / 40, 0.004); }
  for (const s of [-1, 1]) for (let k = 0; k < 5; k++) { flat(g, 3.4 + k * 0.7, s * 0.9, 0.44, 0.08, 0, WARN, 0.004); flat(g, s * 0.9, 3.4 + k * 0.7, 0.08, 0.44, 0, WARN, 0.004); }
  // 승강대: 단이 진 팔각 받침, 나사, 안쪽 격자
add(g, Geometry.cylinder(2.02, 2.16, 0.12, 24, [0.33, 0.35, 0.42])); add(g, Geometry.cylinder(1.88, 1.96, 0.08, 24, [0.4, 0.42, 0.5]), [0, 0.12, 0]);
  add(g, Geometry.cylinder(1.5, 1.5, 0.015, 16, [0.46, 0.48, 0.56]), [0, 0.2, 0]); add(g, Geometry.cylinder(1.18, 1.18, 0.015, 16, [0.31, 0.33, 0.4]), [0, 0.21, 0]);
  for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU + TAU / 16; add(g, Geometry.cylinder(0.08, 0.08, 0.04, 6, GREY), [Math.sin(a) * 1.76, 0.2, Math.cos(a) * 1.76]); add(glow, box(0.5, 0.03, 0.05, CY), [Math.sin(a) * 1.62, 0.2, Math.cos(a) * 1.62], [0, a, 0]); }
  // 뒷벽 둘: 판넬, 기둥, 경고 띠, 환기구, 조명
  const wall = (T) => {
    const A = (geo, part, x, y, z = 0, r = 0) => (T ? add(geo, part, [W + z, y, x], [0, Math.PI / 2 + r, 0]) : add(geo, part, [x, y, W + z], [0, r, 0]));
    for (let i = -2; i <= 5; i++) {
      const x = i * 1.7;
      A(g, loft([[0, 1.62, 0.36], [0.5, 1.62, 0.36], [0.56, 1.62, 0.22], [2.5, 1.62, 0.22], [2.62, 1.62, 0.44], [2.9, 1.62, 0.44]], i & 1 ? P1 : P2), x, 0);
      A(g, box(1.66, 0.14, 0.4, i & 1 ? WARN : INK), x, 0.5); A(g, box(0.16, 2.9, 0.5, [0.38, 0.4, 0.48]), x + 0.85, 0);
      A(glow, box(1.1, 0.06, 0.06, i % 3 ? [0.9, 0.93, 1] : OR), x, 2.5, 0.2);
    }
  };
  wall(false); wall(true);
  const right = (geo, part, x, y, z = 0) => add(geo, part, [x, y, W + 0.2 + z]);              // 화면 오른쪽 벽
  const left = (geo, part, z, y, x = 0) => add(geo, part, [W + 0.2 + x, y, z], [0, Math.PI / 2, 0]); // 화면 왼쪽 벽
  // 오른쪽 벽: 무기 거치대 (총 셋), 공구판, 상태 화면
  right(g, box(1.5, 1.1, 0.06, [0.18, 0.19, 0.24]), 1.7, 0.95);
  for (let i = 0; i < 3; i++) { const y = 1.2 + i * 0.3, c = [[0.75, 0.78, 0.85], [0.35, 0.45, 0.7], [0.7, 0.35, 0.28]][i]; right(g, box(0.5, 0.15, 0.12, c), 1.5, y, 0.08); right(g, box(0.7, 0.07, 0.07, GREY), 2, y + 0.04, 0.08); right(g, box(0.06, 0.2, 0.16, DARK), 1.25, y - 0.02, 0.06); right(g, box(0.06, 0.2, 0.16, DARK), 2.15, y - 0.02, 0.06); }
  right(g, box(1.3, 0.9, 0.12, INK), 3.45, 1.1); right(glow, box(1.16, 0.76, 0.03, [0.08, 0.2, 0.28]), 3.45, 1.17, 0.07);
  for (let i = 0; i < 6; i++) right(glow, box(0.1, 0.1 + ((i * 7) % 5) * 0.09, 0.02, i === 3 ? OR : CY), 3.05 + i * 0.16, 1.25, 0.095);
  // 왼쪽 벽: 큰 출격문 (빗금 틀 + 접힌 판)
  left(g, box(2.4, 2.3, 0.1, [0.22, 0.24, 0.3]), 2.2, 0.05); for (let i = 0; i < 5; i++) left(g, box(2.3, 0.36, 0.1, i & 1 ? [0.36, 0.38, 0.46] : [0.32, 0.34, 0.42]), 2.2, 0.16 + i * 0.42, 0.06);
  for (const s of [-1, 1]) for (let k = 0; k < 6; k++) left(g, box(0.18, 0.38, 0.2, k & 1 ? WARN : INK), 2.2 + s * 1.28, 0.05 + k * 0.38, 0.06);
  left(glow, box(0.9, 0.14, 0.05, [1, 0.35, 0.3]), 2.2, 2.38, 0.1);
  // 배관과 케이블
  pipe(g, [[W + 0.34, 2.75, -3.2], [W + 0.34, 2.75, 5]], 0.07, BRASS); pipe(g, [[-3.2, 2.2, W + 0.34], [0.7, 2.2, W + 0.34], [0.7, 0.2, W + 0.34]], 0.06, STEEL);
  pipe(g, [[1.9, 0.04, -1], [2.5, 0.04, -1.9], [2.4, 0.04, -3], [2.9, 0.3, W + 0.3]], 0.05, INK); pipe(g, [[-1, 0.04, 1.9], [-1.9, 0.04, 2.3], [-3.1, 0.04, 1], [W + 0.3, 0.4, 0.7]], 0.045, [0.34, 0.2, 0.22]);
  // 정비 상자, 공구 수레, 드럼통, 부품 선반
  for (const [x, y, z, r, s, c] of [[4.2, 0, -2.2, 0.2, 1, [0.72, 0.5, 0.22]], [4.15, 0.62, -2.25, 0.5, 0.75, [0.5, 0.54, 0.4]], [5.1, 0, -1.9, -0.15, 0.9, [0.5, 0.54, 0.4]], [-2.6, 0, 4.3, 0.4, 1, [0.72, 0.5, 0.22]]]) { add(g, box(0.95, 0.62, 0.8, c), [x, y, z], [0, r, 0], [s, s, s]); for (const k of [-0.3, 0.3]) add(g, box(0.1, 0.64, 0.84, lit(c, 0.6)), [x + k * s * Math.cos(r), y, z - k * s * Math.sin(r)], [0, r, 0], [s, s, s]); }
  add(g, box(0.9, 0.1, 0.55, [0.8, 0.28, 0.24]), [3.1, 0.55, 1.9], [0, 0.5, 0]); add(g, box(0.86, 0.36, 0.5, [0.7, 0.24, 0.22]), [3.1, 0.18, 1.9], [0, 0.5, 0]); for (const [a, b] of [[-0.3, 0.1], [0.05, -0.05], [0.28, 0.12]]) add(g, box(0.08, 0.06, 0.3, GREY), [3.1 + a, 0.65, 1.9 + b], [0, a * 4, 0]);
  for (const [x, z] of [[-3, -3], [-2.45, -3.1]]) { add(g, Geometry.cylinder(0.26, 0.26, 0.72, 10, [0.44, 0.26, 0.26]), [x, 0, z]); add(g, Geometry.cylinder(0.27, 0.27, 0.1, 10, WARN), [x, 0.32, z]); }

  const mat = () => new Material(), gm = () => new Material({ emissive: 1, castShadow: false });
  const meshes = [scene.add(new Mesh(g, mat())), scene.add(new Mesh(glow, gm()))];
  const ringG = new Geometry(); flatDisc(ringG, 0, 0, 1.955, 2.025, CY, 32, 0, TAU, 0.13);
  const ring = scene.add(new Mesh(ringG, new Material({ emissive: 1, outline: false, castShadow: false }))); meshes.push(ring);
  const anim = (geo, gl, pos, fn) => { const o = { position: pos, rotation: [0, 0, 0], m: [] }; if (geo) o.m.push(scene.add(new Mesh(geo, mat()))); if (gl) o.m.push(scene.add(new Mesh(gl, gm()))); meshes.push(...o.m); anims.push([o, fn]); return o; };

  // 정비 팔 둘: 받침에서 어깨가 돌고, 위팔·아래팔이 기체 쪽으로 뻗어 용접한다
  const C = [0.9, 0.62, 0.2];
  const arms = [[-2.35, -0.7, 0], [0.6, -2.5, 2.4]].map(([x, z, ph]) => {
    add(g, loft([[0, 0.7, 0.7, 0.18], [0.3, 0.6, 0.6, 0.18], [0.36, 0.4, 0.4, 0.1]], STEEL), [x, 0, z]);
    const up = new Geometry(), lo = new Geometry(), lg = new Geometry();
    add(up, box(0.3, 0.3, 0.3, DARK), [0, -0.1, 0]); add(up, loft([[0, 0.24, 0.28], [0.6, 0.2, 0.22], [1.15, 0.18, 0.18]], C), [0, 0.1, 0]); seg(up, [0.14, 0.15, 0], [0.12, 1.05, 0], 0.05, 0.05, GREY);
    add(lo, box(0.26, 0.24, 0.24, DARK), [0, -0.12, 0]); add(lo, loft([[0, 0.2, 0.2], [0.75, 0.12, 0.12]], C), [0, 0.04, 0]); add(lo, box(0.2, 0.14, 0.2, DARK), [0, 0.76, 0]); add(lo, Geometry.cone(0.05, 0.2, 5, GREY), [0, 0.9, 0]); add(lg, box(0.05, 0.05, 0.05, CY), [0, 1.08, 0]);
    const yaw = Math.atan2(-x, -z), S = { x, z, yaw, ph, tip: [0, 0, 0], weld: false };
    S.up = anim(up, null, [x, 0.5, z], null); S.lo = anim(lo, lg, [x, 1, z], null);
    return S;
  });
  // 천장 크레인 갈고리와 떠다니는 정비 드론
  const hook = new Geometry(); add(hook, box(0.04, 3, 0.04, DARK), [0, 0.3, 0]); add(hook, box(0.3, 0.3, 0.2, WARN), [0, 0.05, 0]); pipe(hook, [[0, 0.05, 0], [0, -0.15, 0], [0.14, -0.26, 0], [0.2, -0.12, 0]], 0.035, GREY);
  anim(hook, null, [2.7, 1.9, -2.6], (o, t) => { o.rotation = [Math.sin(t * 1.1) * 0.05, 0.6, Math.sin(t * 0.8) * 0.06]; });
  const dr = new Geometry(), dg = new Geometry(); add(dr, loft([[0, 0.24, 0.3, 0.08], [0.12, 0.36, 0.4, 0.1], [0.24, 0.2, 0.26, 0.06]], [0.85, 0.87, 0.93])); for (const s of [-1, 1]) { add(dr, box(0.24, 0.05, 0.1, C), [s * 0.28, 0.12, 0]); add(dr, Geometry.cylinder(0.13, 0.13, 0.05, 8, DARK), [s * 0.42, 0.1, 0]); add(dg, Geometry.cylinder(0.09, 0.05, 0.04, 8, CY), [s * 0.42, 0.06, 0]); } add(dg, box(0.16, 0.07, 0.04, [0.4, 1, 0.6]), [0, 0.11, 0.2]);
  const drone = anim(dr, dg, [0, 2, 0], (o, t) => { const a = t * 0.35 + 2, r = 2.45; o.position = [Math.sin(a) * r, 1.75 + Math.sin(t * 1.7) * 0.14, Math.cos(a) * r]; o.rotation = [0.1, a + Math.PI / 2 + 0.4, Math.sin(t * 1.7) * 0.08]; });
  // 도는 환풍기 (오른쪽 벽)
  const fan = new Geometry(); for (let i = 0; i < 5; i++) add(fan, box(0.13, 0.36, 0.03, GREY), [Math.sin(i * TAU / 5) * 0.2, Math.cos(i * TAU / 5) * 0.2 - 0.18, 0], [0, 0.4, 0]);
  add(g, Geometry.cylinder(0.5, 0.5, 0.1, 12, INK), [-0.7, 1.5, W + 0.14], [Math.PI / 2, 0, 0]); anim(fan, null, [-0.7, 1.5, W + 0.3], (o, t) => { o.rotation = [0, 0, t * 4]; });

  const L1 = 1.22;
  return {
    drone,
    lights: [
      { position: [2.6, 3.6, 2.6], color: [1, 0.88, 0.7], radius: 7, intensity: 0.55 },
      { position: [-2.4, 2, -1], color: [0.4, 0.7, 1], radius: 6, intensity: 0.65 },
      { position: [3.2, 1.8, -2.6], color: [1, 0.65, 0.35], radius: 4.5, intensity: 0.7 },
    ],
    show(on) { for (const m of meshes) m.visible = on; },
    update(t, dt, fx) {
      ring.material.color = [1, 1, 1].map((v) => v * (0.75 + 0.25 * Math.sin(t * 3)));
      for (const [o, fn] of anims) if (fn) fn(o, t);
      for (const S of arms) {
        // 12초 주기: 다가와 용접하고 물러난다. 두 팔이 엇갈려 움직인다
        const c = ((t + S.ph * 2.5) % 12) / 12, reach = c < 0.15 ? c / 0.15 : c < 0.5 ? 1 : c < 0.65 ? 1 - (c - 0.5) / 0.15 : 0, k = reach * reach * (3 - 2 * reach);
        const yaw = S.yaw + Math.sin(t * 0.9 + S.ph) * 0.12, a = 0.15 + k * 0.42, b = a + 0.95 + (1 - k) * 0.9 + Math.sin(t * 2.3 + S.ph) * 0.03;
        const s = Math.sin(yaw), q = Math.cos(yaw), ex = S.x + s * Math.sin(a) * L1, ey = 0.5 + Math.cos(a) * L1, ez = S.z + q * Math.sin(a) * L1;
        S.up.rotation = [a, yaw, 0]; S.lo.position = [ex, ey, ez]; S.lo.rotation = [b, yaw, 0];
        const tip = [ex + s * Math.sin(b) * 1.1, ey + Math.cos(b) * 1.1, ez + q * Math.sin(b) * 1.1];
        if (c > 0.18 && c < 0.48 && dt > 0 && Math.sin(t * 9 + S.ph) > -0.2 && Math.random() < 0.6) {
          fx.shrapnel(tip, 2, [[1, 1, 1], [1, 0.9, 0.5], [1, 0.5, 0.15]], { speed: [1, 3.4], life: [0.2, 0.5], up: [0.5, 2.5] });
          if (Math.random() < 0.4) fx.light(tip, [0.7, 0.85, 1], 2.2, 0.8, 0.06);
        }
      }
      for (const [o] of anims) for (const m of o.m) { m.position = o.position; m.rotation = o.rotation; }
    },
  };
}
