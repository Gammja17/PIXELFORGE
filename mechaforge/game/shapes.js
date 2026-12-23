// 모델링 공용 도형: 모따기 상자, 단면을 이어 붙이는 loft, 관절 막대, 판, 통풍구
//  상자만으로 만들면 장난감 블록처럼 보인다. 모서리를 깎고(하이라이트가 생김) 위아래 폭을 다르게 하면 장갑판처럼 보인다.
//  좌표: 앞 = +Z, 위 = +Y

import { Geometry } from '../engine/index.js';

export const DARK = [0.2, 0.21, 0.26];
export const GREY = [0.58, 0.61, 0.67];
export const STEEL = [0.36, 0.38, 0.45];
export const GLASS = [0.26, 0.44, 0.64];
export const BONE = [0.9, 0.87, 0.78];
export const BRASS = [0.85, 0.62, 0.28];
export const lit = (c, k) => c.map((v) => Math.min(1, v * k));

export const add = (g, part, position = [0, 0, 0], rotation = [0, 0, 0], scale = [1, 1, 1]) => g.merge(part, { position, rotation, scale });

// 단면(모서리 깎은 사각형)을 아래에서 위로 이어 붙인 덩어리.
//  ring = [높이, 폭, 깊이, 모서리 깎기 0~1 (기본 .3), z 밀기, x 밀기]
export function loft(rings, c, { bands = null, caps = true } = {}) {
  const g = new Geometry();
  const R = rings.map(([y, w, d, ch = 0.3, z = 0, x = 0]) => {
    const a = w / 2, b = d / 2, k = Math.min(a, b) * ch;
    return [[a, -b + k], [a, b - k], [a - k, b], [-a + k, b], [-a, b - k], [-a, -b + k], [-a + k, -b], [a - k, -b]].map((p) => [p[0] + x, y, p[1] + z]);
  });
  for (let r = 0; r < R.length - 1; r++) {
    const A = R[r], B = R[r + 1], base = bands?.[r] || c;
    const flat = rings[r + 1][0] - rings[r][0] < 0.075;            // 얇은 띠 = 모따기 면: 위쪽은 밝게(닳은 모서리), 아래쪽은 어둡게
    const k = flat && !bands?.[r] ? (rings[r + 1][1] <= rings[r][1] ? 1.18 : 0.8) : 1;
    for (let i = 0; i < 8; i++) {
      const j = (i + 1) % 8, col = lit(base, k * (i % 2 ? 1.1 : 1));
      g.quad(A[j], A[i], B[i], B[j], col);
    }
  }
  if (caps) {
    const T = R[R.length - 1], D = R[0], tc = lit(bands?.[R.length - 2] || c, 1.06), dc = lit(bands?.[0] || c, 0.72);
    for (let i = 1; i < 7; i++) { g.tri(T[0], T[i + 1], T[i], tc); g.tri(D[0], D[i], D[i + 1], dc); }
  }
  return g;
}
// 바닥 중앙이 원점인 모따기 상자. 아주 작은 것은 그냥 상자
export function box(w, h, d, c) {
  const m = Math.min(w, h, d);
  if (m < 0.085) return Geometry.box(w, h, d, c);
  const b = Math.min(0.2 * m, 0.06), ch = b / (Math.min(w, d) / 2);
  return loft([[0, w - 2 * b, d - 2 * b, ch], [b, w, d, ch], [h - b, w, d, ch], [h, w - 2 * b, d - 2 * b, ch]], c);
}
export const cbox = (g, w, h, d, c, p, r) => {
  // 중심 기준 상자. 회전도 중심 기준
  const q = box(w, h, d, c); for (let i = 1; i < q.pos.length; i += 3) q.pos[i] -= h / 2;
  return add(g, q, p, r);
};
export const zcyl = (g, r, len, c, p, seg = 6) => add(g, Geometry.cylinder(r, r, len, seg, c), p, [Math.PI / 2, 0, 0]);
export const xcyl = (g, r, len, c, p, seg = 8) => add(g, Geometry.cylinder(r, r, len, seg, c), [p[0] - len / 2, p[1], p[2]], [0, 0, -Math.PI / 2]);
// 뒤(-Z)에서 앞(+Z)으로 이어 붙이는 loft: ring = [z, 폭, 높이, 깎기, y 밀기, x 밀기]
export const zloft = (g, rings, c, p = [0, 0, 0], r = null, o = {}) => {
  const q = new Geometry();
  add(q, loft(rings.map(([z, w, h, ch, y = 0, x = 0]) => [z, w, h, ch, -y, x]), c, o), [0, 0, 0], [Math.PI / 2, 0, 0]);
  return add(g, q, p, r || [0, 0, 0]);
};
export const put = (g, rings, c, p = [0, 0, 0], r = [0, 0, 0], o = {}) => add(g, loft(rings, c, o), p, r);
// a → b 를 잇는 막대
export function seg(g, a, b, w, d, c) {
  const dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2], len = Math.hypot(dx, dy, dz);
  add(g, box(w, len, d, c), a, [Math.atan2(dz, dy), 0, Math.asin(-dx / len)]);
}
// 휜 관: 점들을 가는 막대로 잇는다 (연료 호스, 동력선)
export function pipe(g, pts, r, c) { for (let i = 0; i < pts.length - 1; i++) seg(g, pts[i], pts[i + 1], r * 2, r * 2, c); }
// 끝이 뾰족해지는 판 (뿔, 지느러미): 원점에서 +Y 로 자란다
export const fin = (g, len, w, t, c, p, r, tip = 0.15, sweep = 0) => add(g, loft([[0, t, w, 0], [len, t * 0.5, w * tip, 0, sweep]], c), p, r);
// 통풍구: 어두운 바탕 + 가로 살
export function vent(g, w, h, p, r = [0, 0, 0], n = 3, c = GREY) {
  const q = new Geometry();
  cbox(q, w, h, 0.05, DARK, [0, 0, 0]);
  for (let i = 0; i < n; i++) cbox(q, w * 0.86, (h / n) * 0.42, 0.05, c, [0, ((i + 0.5) / n - 0.5) * h, 0.022], [-0.4, 0, 0]);
  add(g, q, p, r);
}
// 얇은 판 (날개/꼬리날개): pts = XZ 평면 볼록 다각형, t = 두께, 원점 높이가 판 중심
export function slab(pts, t, c) {
  const g = new Geometry(), n = pts.length;
  let a = 0;
  for (let i = 0; i < n; i++) { const p = pts[i], q = pts[(i + 1) % n]; a += p[0] * q[1] - q[0] * p[1]; }
  const ps = a > 0 ? [...pts].reverse() : pts, U = (p) => [p[0], t / 2, p[1]], D = (p) => [p[0], -t / 2, p[1]];
  for (let i = 1; i < n - 1; i++) { g.tri(U(ps[0]), U(ps[i]), U(ps[i + 1]), c); g.tri(D(ps[0]), D(ps[i + 1]), D(ps[i]), c); }
  for (let i = 0; i < n; i++) { const p = ps[i], q = ps[(i + 1) % n]; g.quad(D(p), D(q), U(q), U(p), lit(c, 1.12)); }
  return g;
}
export const mirror = (pts, s) => pts.map(([x, z]) => [s * x, z]);
export const ring = (r, t, h, seg, c) => {
  // 납작한 고리 (y=0~h)
  const g = new Geometry(), P = (a, q, y) => [Math.cos(a) * q, y, Math.sin(a) * q];
  for (let i = 0; i < seg; i++) {
    const a = (i / seg) * Math.PI * 2, b = ((i + 1) / seg) * Math.PI * 2, ri = r - t;
    g.quad(P(b, r, 0), P(a, r, 0), P(a, r, h), P(b, r, h), c); g.quad(P(a, ri, 0), P(b, ri, 0), P(b, ri, h), P(a, ri, h), c);
    g.quad(P(a, ri, h), P(b, ri, h), P(b, r, h), P(a, r, h), c); g.quad(P(b, ri, 0), P(a, ri, 0), P(a, r, 0), P(b, r, 0), c);
  }
  return g;
};

/**
 * 두 마디 관절 풀이. 뼈는 -Y 로 뻗고 X 축으로 돈다.
 * (ty, tz) = 끝점, bend = 1 이면 무릎이 앞(+Z), -1 이면 뒤
 * → [윗마디 각도, 아랫마디 상대 각도, 아랫마디 절대 각도]
 */
export function ik2(ty, tz, L1, L2, bend = 1) {
  let d = Math.hypot(ty, tz) || 1e-4;
  const max = (L1 + L2) * 0.998, min = Math.abs(L1 - L2) * 1.02 + 0.02;
  if (d > max) { ty *= max / d; tz *= max / d; d = max; } else if (d < min) { ty *= min / d; tz *= min / d; d = min; }
  const a = Math.acos(Math.max(-1, Math.min(1, (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d))));
  const t0 = Math.atan2(-tz, -ty) - a * bend;
  const ky = -Math.cos(t0) * L1, kz = -Math.sin(t0) * L1;
  const abs = Math.atan2(-(tz - kz), -(ty - ky));
  return [t0, abs - t0, abs];
}

// 각진 장갑판: 외곽선(pts, XY 평면, 가운데에서 모든 꼭짓점이 보이는 모양)을 +Z 로 t 만큼 돌출하고 앞 모서리를 깎는다
//  rim 을 주면 깎인 면을 그 색으로 칠한다 (테두리 도색)
export function plate(g, pts, t, c, p = [0, 0, 0], r = [0, 0, 0], { bev = 0.03, rim = null } = {}) {
  let a = 0; const n = pts.length;
  for (let i = 0; i < n; i++) { const u = pts[i], v = pts[(i + 1) % n]; a += u[0] * v[1] - v[0] * u[1]; }
  const Q = a < 0 ? [...pts].reverse() : pts, cx = Q.reduce((s, v) => s + v[0], 0) / n, cy = Q.reduce((s, v) => s + v[1], 0) / n, q = new Geometry();
  const inn = (v) => { const dx = v[0] - cx, dy = v[1] - cy, d = Math.hypot(dx, dy) || 1, k = Math.max(0.2, 1 - (bev * 1.3) / d); return [cx + dx * k, cy + dy * k, t]; };
  const b = Math.max(0, t - bev);
  for (let i = 0; i < n; i++) {
    const u = Q[i], v = Q[(i + 1) % n], iu = inn(u), iv = inn(v), up = v[0] < u[0];   // 위쪽 모서리는 밝게, 아래쪽은 어둡게
    q.quad([u[0], u[1], 0], [v[0], v[1], 0], [v[0], v[1], b], [u[0], u[1], b], lit(rim || c, 0.82));
    q.quad([u[0], u[1], b], [v[0], v[1], b], iv, iu, lit(rim || c, up ? 1.15 : 0.85));
    q.tri([cx, cy, t], iu, iv, c); q.tri([cx, cy, 0], [v[0], v[1], 0], [u[0], u[1], 0], lit(c, 0.6));
  }
  return add(g, q, p, r);
}
// 좌우 대칭: 오른쪽(+X) 한쪽만 만들면 왼쪽까지 붙인다
export function both(g, fn) {
  const q = new Geometry(), m = new Geometry(); fn(q);
  const V = (A, i) => [-A[i * 3], A[i * 3 + 1], A[i * 3 + 2]], C = (i) => q.col.slice(i * 3, i * 3 + 3);
  for (let i = 0; i < q.vertexCount; i += 3) m.tri(V(q.pos, i), V(q.pos, i + 2), V(q.pos, i + 1), C(i), null, V(q.nrm, i));
  g.merge(q); g.merge(m); return g;
}
// 분사구: 바깥 통 + 안쪽 어두운 구멍 + 테. 원점에서 -Y 를 향한다
export function nozzle(g, r, len, p, rot = [0, 0, 0], c = STEEL, hot = [0.95, 0.55, 0.2]) {
  const q = new Geometry();
  add(q, Geometry.cylinder(r * 0.6, r, len, 8, c), [0, -len, 0]); add(q, ring(r * 1.08, r * 0.26, len * 0.24, 8, GREY), [0, -len, 0]);
  add(q, Geometry.cylinder(r * 0.8, r * 0.8, 0.012, 8, hot), [0, -len - 0.004, 0]);
  return add(g, q, p, rot);
}
