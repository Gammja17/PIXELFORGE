// 방 지형: 구역별 벽/기둥/소품 모양, 방 배치(레이아웃), 적 길찾기 흐름장
//
//  레이아웃은 원형 충돌체 줄(간격 1, 반경 0.62)로 벽을 만든다. 적은 rooms.clamp() 에서
//  벽에 밀릴 때 흐름장(Flow) 방향으로 벽을 따라 미끄러져 틈으로 돌아 나온다.
//  문 앞(반경 4.5)과 방 중앙(보상 상자, 반경 3.4)은 항상 비워 둔다.

import { angDiff } from './angle.js';
import { styleFor } from './scenery.js';

const TAU = Math.PI * 2;

// 방 종류별로 고를 수 있는 배치
export const LAYOUTS = {
  open:    { name: '개활지' },
  pillars: { name: '열주' },
  cross:   { name: '십자 회랑' },
  ring:    { name: '원형 투기장' },
  lanes:   { name: '삼중 통로' },
  bunkers: { name: '참호' },
  split:   { name: '전선' },
  courts:  { name: '네 안뜰' },
  islands: { name: '바위섬' },
  zigzag:  { name: '엇갈린 방벽' },
  spiral:  { name: '소용돌이' },
  gates:   { name: '관문' },
};

export function pickLayout(R, reward, prev) {
  if (reward === 'start' || reward === 'workshop') return 'open';
  if (reward === 'boss' || reward === 'guardian') return 'open'; // 수호자는 충돌체를 무시하고 움직인다
  const pool = Object.keys(LAYOUTS).filter((k) => k !== prev);
  return R.pick(pool);
}

// ---- 레이아웃 만들기 ----
//  ctx: { R, hx, hz, zone, Z, geo, glow, colliders, cover(x, z) }
export function buildLayout(kind, ctx) {
  const { R, hx, hz, colliders } = ctx;
  const st = styleFor(ctx);
  const a = Math.min(hx, hz);
  const doors = [[hx, 0], [-hx, 0], [0, hz], [0, -hz]];
  const ok = (x, z, m = 0.6) => Math.abs(x) < hx - 1.6 && Math.abs(z) < hz - 1.6 && Math.hypot(x, z) > 3.4 + m
    && doors.every(([dx, dz]) => Math.hypot(x - dx, z - dz) > 4.5 + m);
  const H = 1.25; // 벽 높이 (카메라가 기체를 가리지 않게 낮게)
  // 벽: (x0,z0)→(x1,z1) 을 1 간격 칸으로. gaps = [[t0,t1], ...] (0~1 비율) 는 비운다
  const wall = (x0, z0, x1, z1, gaps = []) => {
    const len = Math.hypot(x1 - x0, z1 - z0), n = Math.max(1, Math.round(len)), yaw = Math.atan2(x1 - x0, z1 - z0);
    for (let i = 0; i <= n; i++) {
      const t = i / n;
      if (gaps.some(([g0, g1]) => t > g0 && t < g1)) continue;
      const x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t;
      if (!ok(x, z)) continue;
      st.piece(x, z, yaw, len / n + 0.05, H);
      colliders.push({ x, z, r: 0.62, block: true });
    }
  };
  const pillar = (x, z, h = R.range(2.2, 3)) => { if (!ok(x, z, 0.9)) return; st.pillar(x, z, h); colliders.push({ x, z, r: 0.8, block: true }); };
  const covers = (n) => { for (let i = 0; i < n; i++) { const p = spot(ctx, ok, 3.0); if (p) ctx.cover(p[0], p[1]); } };

  if (kind === 'pillars') {
    // 바둑판 열주: 축(문으로 가는 길)은 비워 둔다
    //  간격은 넉넉하게, 싸움이 벌어지는 안쪽은 낮게 (키 큰 기둥이 줄줄이 서면 적과 기체를 가린다)
    const s = R.pick([6, 6.8]);
    for (let x = s / 2; x < hx - 2; x += s) for (let z = s / 2; z < hz - 2; z += s) for (const [sx, sz] of [[1, 1], [1, -1], [-1, 1], [-1, -1]]) pillar(sx * x, sz * z, Math.max(x / hx, z / hz) > 0.72 ? 2.6 : 1.6);
    covers(2 + ((R() * 2) | 0));
  } else if (kind === 'cross') {
    // 대각선 X 벽: 방이 문마다 하나씩 쐐기 넷으로 나뉘고, 중앙과 팔 끝의 틈으로만 오간다
    for (const [sx, sz] of [[1, 1], [1, -1], [-1, 1], [-1, -1]]) {
      const r0 = 4.4, r1 = a * 1.15, k = Math.SQRT1_2, g = R.range(0.35, 0.65);
      wall(sx * r0 * k, sz * r0 * k, sx * r1 * k, sz * r1 * k, R() < 0.6 ? [[g - 0.12, g + 0.12]] : []);
    }
    covers(2);
  } else if (kind === 'ring') {
    // 원형 벽: 문 방향 4곳 + 가끔 대각선이 뚫려 있다
    const rr = a * 0.55, gapA = 1.7 / rr, diag = R() < 0.5;
    const n = Math.round(TAU * rr);
    for (let i = 0; i < n; i++) {
      const ang = (i / n) * TAU;
      const off = (q) => Math.abs(angDiff(ang, q));
      if ([0, 1, 2, 3].some((q) => off(q * Math.PI / 2) < gapA)) continue;
      if (diag && [1, 3, 5, 7].some((q) => off(q * Math.PI / 4) < gapA * 0.8)) continue;
      const x = Math.cos(ang) * rr, z = Math.sin(ang) * rr;
      st.piece(x, z, -ang, TAU * rr / n + 0.05, H); // 접선 방향
      colliders.push({ x, z, r: 0.62, block: true });
    }
    // 바깥 고리에 기둥 몇 개
    for (let i = 0; i < 4; i++) { const ang = Math.PI / 4 + i * Math.PI / 2, r = a * 0.85; pillar(Math.cos(ang) * r, Math.sin(ang) * r); }
    covers(2);
  } else if (kind === 'lanes') {
    // 평행 벽 두 줄: 가운데 + 한쪽에 틈 → 세 통로
    const alongX = R() < 0.5, L = alongX ? hx : hz, c = (alongX ? hz : hx) * 0.42;
    for (const s of [-1, 1]) {
      const g = R() < 0.5 ? [0.12, 0.24] : [0.76, 0.88];
      const gaps = [[0.44, 0.56], g];
      if (alongX) wall(-L + 2, s * c, L - 2, s * c, gaps); else wall(s * c, -L + 2, s * c, L - 2, gaps);
    }
    covers(3);
  } else if (kind === 'bunkers') {
    // ㄱ자 참호 벽 여러 개 + 부서지는 엄폐물
    const n = 5 + ((R() * 3) | 0);
    for (let i = 0; i < n; i++) {
      const p = spot(ctx, ok, 3.5); if (!p) continue;
      const [x, z] = p, yaw = ((R() * 4) | 0) * (Math.PI / 2), l1 = R.range(2.2, 3.4), l2 = R.range(1.6, 2.6);
      const ux = Math.sin(yaw), uz = Math.cos(yaw);
      wall(x, z, x + ux * l1, z + uz * l1);
      wall(x, z, x + uz * l2, z - ux * l2);
    }
    covers(4 + ((R() * 3) | 0));
  } else if (kind === 'split') {
    // 전선: 입구 쪽(E,N)과 출구 쪽(W,S)을 가르는 대각 방벽. 중앙 + 두 곳만 뚫려 있다
    const g1 = R.range(0.14, 0.26), g2 = R.range(0.74, 0.86);
    wall(-(hx - 2), hz - 2, hx - 2, -(hz - 2), [[g1 - 0.06, g1 + 0.06], [0.43, 0.57], [g2 - 0.06, g2 + 0.06]]);
    covers(3);
  } else if (kind === 'courts') {
    // 네 모서리에 ㄱ자 안뜰: 방 가운데 십자길은 넓고, 안뜰은 입구 둘
    for (const [sx, sz] of [[1, 1], [1, -1], [-1, 1], [-1, -1]]) {
      const cx = hx * 0.36, cz = hz * 0.36, g = R.range(0.3, 0.6);
      wall(sx * cx, sz * cz, sx * (hx - 2), sz * cz, [[g, g + 0.26]]); wall(sx * cx, sz * (cz + 1), sx * cx, sz * (hz - 2), [[g, g + 0.26]]);
    }
    covers(3);
  } else if (kind === 'islands') {
    // 큰 덩어리 네댓 개: 돌아서 피할 섬
    const n = 4 + ((R() * 2) | 0);
    for (let i = 0; i < n; i++) { const p = spot(ctx, ok, 4); if (!p) continue; const y = R() < 0.5 ? 0 : Math.PI / 2, rows = 2 + ((R() * 2) | 0), hk = H * R.range(1, 1.35);
      for (let u = 0; u < rows; u++) for (let v = 0; v < 3; v++) { const du = (u - (rows - 1) / 2) * 0.92, dv = (v - 1) * 1.02, x = p[0] + Math.cos(y) * du + Math.sin(y) * dv, z = p[1] - Math.sin(y) * du + Math.cos(y) * dv; if (!ok(x, z)) continue; st.piece(x, z, y, 1.05, hk); colliders.push({ x, z, r: 0.62, block: true }); } }
    covers(2);
  } else if (kind === 'zigzag') {
    // 짧은 벽이 좌우로 엇갈려 S자 길을 만든다
    const alongX = R() < 0.5, L = alongX ? hx : hz, W2 = alongX ? hz : hx;
    // 벽 셋, 사이는 8칸 이상 (랜드마크가 끼어도 커진 기체가 지나간다)
    [-0.58, 0, 0.58].forEach((k, i) => { const s = i % 2 ? 1 : -1, c = k * L; if (alongX) wall(c, s * (W2 - 2), c, -s * W2 * 0.12); else wall(s * (W2 - 2), c, -s * W2 * 0.12, c); });
    covers(3);
  } else if (kind === 'spiral') {
    // 두 팔이 가운데서 감아 나가는 소용돌이
    const d = R() < 0.5 ? 1 : -1;
    for (const off of [Math.PI / 4, Math.PI * 1.25]) for (let i = 0, ang = 0; ang < 2.5; i++) {
      const r = 4.6 + ang * (a - 7) / 2.5, q = off + d * ang, x = Math.sin(q) * r, z = Math.cos(q) * r; ang += 1 / r;
      if (ok(x, z)) { st.piece(x, z, q + Math.PI / 2, 1.1, H); colliders.push({ x, z, r: 0.62, block: true }); }
    }
    covers(3);
  } else if (kind === 'gates') {
    // 네 방향 관문: 문에서 가운데로 오는 길목마다 기둥 한 쌍과 날개 벽
    for (const [ux, uz, L] of [[1, 0, hx], [-1, 0, hx], [0, 1, hz], [0, -1, hz]]) for (const s of [-1, 1]) {
      const r = L * 0.52, P = (w) => [ux * r + uz * s * w, uz * r + ux * s * w]; pillar(...P(2.4)); wall(...P(3.5), ...P(5.4));
    }
    covers(4);
  } else {
    covers(R() < 0.5 ? 2 : 0);
  }
  // 랜드마크: 화면 뒤쪽(-x, -z) 빈자리에 하나 (기체를 가리지 않게)
  if (ctx.landmark) for (let k = 0; k < 60; k++) {
    const x = -hx + R.range(3.4, hx * 0.75), z = -hz + R.range(3.4, hz * 0.75);
    if (ok(x, z, 1.6) && !colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + 3.3)) { st.landmark(x, z); break; }
  }
  // 구역 소품 (개활지는 많이, 구조물이 있는 방은 조금). 종류는 겹치지 않게 돌아가며
  const nProps = ctx.nProps ?? (kind === 'open' ? 6 + ((R() * 4) | 0) : 2 + ((R() * 3) | 0));
  for (let i = 0, j = (R() * 9) | 0; i < nProps; i++, j++) { const p = spot(ctx, ok, 3.1); if (p) st.props[j % st.props.length](p[0], p[1]); }
  st.decals();
  ctx.ok = ok;
  return st;
}

// 비어 있는 자리 하나 (다른 충돌체와 d 이상 떨어진 곳)
//  d = 다른 물체 겉면에서 새 물체 중심까지. 커진 기체(반지름 0.95)가 지나갈 틈이 남도록 물체 반지름 + 2 이상으로
export function spot(ctx, ok, d = 3) {
  const { R, hx, hz, colliders } = ctx;
  for (let k = 0; k < 40; k++) {
    const x = R.range(-hx + 2, hx - 2), z = R.range(-hz + 2, hz - 2);
    if (ok(x, z) && !colliders.some((c) => Math.hypot(c.x - x, c.z - z) < c.r + d)) return [x, z];
  }
  return null;
}

// ---- 길찾기 흐름장 ----
//  1칸 격자에서 플레이어 칸까지의 거리(다익스트라). 적은 막혔을 때만 이 방향을 따라 미끄러진다
export class Flow {
  build(hx, hz, colliders) {
    this.hx = hx; this.hz = hz;
    this.nx = Math.ceil(hx * 2) + 1; this.nz = Math.ceil(hz * 2) + 1;
    const N = this.nx * this.nz;
    this.solid = new Uint8Array(N);
    this.dist = new Float64Array(N).fill(1e9); // Float32 면 꺼낸 거리와 저장된 거리가 반올림으로 달라져 칸을 건너뛴다
    for (const c of colliders) {
      if (c.prize) continue;
      const rr = c.r + 0.3;
      for (let i = Math.max(0, Math.floor(c.x + hx - rr)); i <= Math.min(this.nx - 1, Math.ceil(c.x + hx + rr)); i++)
        for (let j = Math.max(0, Math.floor(c.z + hz - rr)); j <= Math.min(this.nz - 1, Math.ceil(c.z + hz + rr)); j++)
          if (Math.hypot(i + 0.5 - hx - c.x, j + 0.5 - hz - c.z) < rr) this.solid[i + j * this.nx] = 1;
    }
    // 테두리에 붙은 칸은 실제로 설 수 없다 (rooms.js clamp). 길로 치면 벽 끝과 테두리 사이로 가려다 구석에 낀다
    for (let i = 0; i < this.nx; i++) for (let j = 0; j < this.nz; j++) if (Math.abs(i + 0.5 - hx) > hx - 0.7 || Math.abs(j + 0.5 - hz) > hz - 0.7) this.solid[i + j * this.nx] = 1;
    this.ready = false; this.t = 0;
  }
  // 부서진 엄폐물 자리를 다시 길로
  unblock(x, z, r) {
    if (!this.solid) return;
    for (let i = Math.floor(x + this.hx - r - 1); i <= x + this.hx + r + 1; i++) for (let j = Math.floor(z + this.hz - r - 1); j <= z + this.hz + r + 1; j++)
      if (i >= 0 && j >= 0 && i < this.nx && j < this.nz && Math.hypot(i + 0.5 - this.hx - x, j + 0.5 - this.hz - z) < r + 0.3) this.solid[i + j * this.nx] = 0;
  }
  cell(x, z) {
    const i = Math.floor(x + this.hx), j = Math.floor(z + this.hz);
    return i < 0 || j < 0 || i >= this.nx || j >= this.nz ? -1 : i + j * this.nx;
  }
  update(dt, px, pz) {
    if (!this.solid || (this.t -= dt) > 0) return;
    this.t = 0.2;
    const { nx, nz, solid, dist } = this;
    dist.fill(1e9);
    const s = this.cell(px, pz);
    if (s < 0) return;
    // 이진 힙 다익스트라 (직선 1, 대각 1.41, 모서리 깎기 금지)
    const heap = [[0, s]]; dist[s] = 0;
    const push = (d, k) => { heap.push([d, k]); let i = heap.length - 1; while (i > 0) { const p = (i - 1) >> 1; if (heap[p][0] <= heap[i][0]) break; [heap[p], heap[i]] = [heap[i], heap[p]]; i = p; } };
    const pop = () => { const top = heap[0], last = heap.pop(); if (heap.length) { heap[0] = last; let i = 0; for (;;) { const l = i * 2 + 1, r = l + 1; let m = i; if (l < heap.length && heap[l][0] < heap[m][0]) m = l; if (r < heap.length && heap[r][0] < heap[m][0]) m = r; if (m === i) break; [heap[m], heap[i]] = [heap[i], heap[m]]; i = m; } } return top; };
    while (heap.length) {
      const [d, k] = pop();
      if (d > dist[k]) continue;
      const i = k % nx, j = (k / nx) | 0;
      for (let di = -1; di <= 1; di++) for (let dj = -1; dj <= 1; dj++) {
        if (!di && !dj) continue;
        const a = i + di, b = j + dj;
        if (a < 0 || b < 0 || a >= nx || b >= nz) continue;
        const q = a + b * nx;
        if (solid[q] || (di && dj && (solid[a + j * nx] || solid[i + b * nx]))) continue;
        const nd = d + (di && dj ? 1.414 : 1);
        if (nd < dist[q]) { dist[q] = nd; push(nd, q); }
      }
    }
    this.ready = true;
  }
  // (x,z) 에서 플레이어로 가는 다음 칸 방향 (단위 벡터) 또는 null
  dir(x, z) {
    if (!this.ready) return null;
    const k = this.cell(x, z);
    if (k < 0) return null;
    const { nx, nz, dist } = this, i = k % nx, j = (k / nx) | 0;
    let best = dist[k], bx = 0, bz = 0;
    for (let di = -1; di <= 1; di++) for (let dj = -1; dj <= 1; dj++) {
      const a = i + di, b = j + dj;
      if ((!di && !dj) || a < 0 || b < 0 || a >= nx || b >= nz) continue;
      const d = dist[a + b * nx] + (di && dj ? 0.414 : 0);
      if (d < best) { best = d; bx = di; bz = dj; }
    }
    if (!bx && !bz) return null;
    const l = Math.hypot(bx, bz);
    return [bx / l, bz / l];
  }
}

// ---- 길 보장 ----
//  가장 커진 기체(반지름 BODY)가 입구에서 모든 문까지 갈 수 있는지 0.5칸 격자로 확인하고,
//  막혀 있으면 가장 짧은 길에 걸치는 충돌체를 뺀다 (모양은 남고 그 자리만 지나갈 수 있게 된다). 뺀 개수를 돌려준다
export const BODY = 0.95;
export function ensurePaths(hx, hz, colliders, from, doors) {
  const S = 0.5, nx = Math.floor((hx * 2) / S), nz = Math.floor((hz * 2) / S), N = nx * nz, solid = new Uint8Array(N);
  const X = (i) => (i + 0.5) * S - hx, Z = (j) => (j + 0.5) * S - hz, lx = hx - 0.3 - BODY, lz = hz - 0.3 - BODY;
  for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) if (Math.abs(X(i)) > lx || Math.abs(Z(j)) > lz) solid[i + j * nx] = 2; // 방 밖
  for (const c of colliders) {
    if (c.prop || c.prize) continue; // 부술 수 있는 것은 길을 막아도 된다
    const r = c.r + BODY;
    for (let j = Math.max(0, Math.floor((c.z - r + hz) / S)); j <= Math.min(nz - 1, (c.z + r + hz) / S); j++) for (let i = Math.max(0, Math.floor((c.x - r + hx) / S)); i <= Math.min(nx - 1, (c.x + r + hx) / S); i++) {
      const k = i + j * nx; if (!solid[k] && (X(i) - c.x) ** 2 + (Z(j) - c.z) ** 2 < r * r) solid[k] = 1;
    }
  }
  const cell = (p) => { const x = Math.max(-lx, Math.min(lx, p.x)), z = Math.max(-lz, Math.min(lz, p.z)); return Math.max(0, Math.min(nx - 1, Math.floor((x + hx) / S))) + Math.max(0, Math.min(nz - 1, Math.floor((z + hz) / S))) * nx; };
  // 막힌 칸은 40배 비싼 길로 치고 양동이 다익스트라 (거리는 정수)
  const dist = new Int32Array(N).fill(1e9), prev = new Int32Array(N).fill(-1), Q = [[cell(from)]]; dist[Q[0][0]] = 0;
  for (let d = 0; d < Q.length; d++) for (const k of Q[d] || []) {
    if (dist[k] !== d) continue;
    const i = k % nx;
    for (const q of [i > 0 ? k - 1 : -1, i < nx - 1 ? k + 1 : -1, k - nx, k + nx]) {
      if (q < 0 || q >= N || solid[q] === 2) continue;
      const nd = d + (solid[q] ? 40 : 1);
      if (nd < dist[q]) { dist[q] = nd; prev[q] = k; (Q[nd] ||= []).push(q); }
    }
  }
  let cut = 0;
  for (const D of doors) for (let k = cell(D); k >= 0; k = prev[k]) {
    if (solid[k] !== 1) continue;
    const x = X(k % nx), z = Z((k / nx) | 0);
    for (let c = colliders.length - 1; c >= 0; c--) { const o = colliders[c]; if (!o.prop && !o.prize && Math.hypot(o.x - x, o.z - z) < o.r + BODY) { colliders.splice(c, 1); cut++; } }
  }
  return cut;
}
