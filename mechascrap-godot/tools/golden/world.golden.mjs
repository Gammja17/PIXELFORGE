// 배치 전부 x 방 크기 x 씨앗, 배치 고르기, 길 보장, 흐름장
import { load, num, write } from './lib.mjs';
import { ZONES, room, dump, cols } from './roomctx.mjs';
const { LAYOUTS, pickLayout, buildLayout, ensurePaths, Flow, spot, BODY } = await load('game/world.js'), { rng } = await load('engine/index.js'), o = {}, Z = Object.keys(ZONES);
for (const [k, v] of Object.entries(LAYOUTS)) o['L.' + k] = v.name;
o.BODY = num(BODY);
for (const rw of ['start', 'workshop', 'boss', 'guardian', 'part', 'elite']) for (const prev of [null, 'open', 'ring']) { const R = rng(rw.length * 31 + 5); o[`pick.${rw}.${prev}`] = Array.from({ length: 24 }, () => pickLayout(R, rw, prev)).join(' '); }
let n = 0;
const flow = (k, F, hx, hz) => { let s = 0, m = 0; F.dist.forEach((d, i) => { if (d < 1e9) { s += d * (1 + (i % 97) / 97); m++; } }); const ds = []; for (let x = -hx - 0.5; x <= hx + 1; x += 1.7) for (let z = -hz - 0.5; z <= hz + 1; z += 1.7) { const d = F.dir(x, z); ds.push(d ? d.map(num).join(' ') : 'n'); } o[k] = `${F.ready ? 1 : 0} ${F.nx} ${F.nz} ${F.solid.reduce((a, b, i) => a + b * (1 + (i % 7)), 0)} ${m} ${num(s)}`; o[k + '.dir'] = ds.join(' '); };
for (const kind of Object.keys(LAYOUTS)) for (const [hx, hz] of [[15, 15], [17.9, 15.4], [15.7, 17.3], [16, 16], [9, 9]]) for (const seed of [3, 11, 777, 20251, 5551212, 987654321]) {
  const k = `${kind}.${hx}x${hz}.${seed}`, c = room(Z[n++ % Z.length], hx, hz, seed, seed === 11 ? { nProps: 4, landmark: false } : {});
  buildLayout(kind, c); dump(o, k, c);
  o[k + '.ok'] = [[0, 0], [5, 5], [-6, 4], [7, -7], [hx - 2, 4]].map(([x, z]) => (c.ok(x, z) ? 1 : 0) + (c.ok(x, z, 2) ? 1 : 0)).join(' ');
  const p = spot(c, c.ok, 2.2); o[k + '.spot'] = p ? p.map(num).join(' ') : 'null';
  c.colliders.push({ x: 0, z: 0, r: 0.75, prize: true });
  if (seed === 777) for (let t = -hz; t <= hz; t += 1) c.colliders.push({ x: 2, z: t, r: 0.62, block: true }); // 일부러 길을 막는다
  const F = new Flow(); F.build(hx, hz, c.colliders); o[k + '.f.pre'] = String(F.dir(1, 1)); F.update(0.016, hx - 2, 0.3); flow(k + '.f0', F, hx, hz);
  const doors = [{ x: -hx - 0.6, z: 0 }, { x: 0, z: -hz - 0.6 }], cut = ensurePaths(hx, hz, c.colliders, seed % 2 ? { x: hx + 0.6, z: 0 } : { x: 0, z: hz + 0.6 }, doors);
  o[k + '.cut'] = `${cut} ${cols(c.colliders)}`;
  const q = c.colliders.find((e) => e.block) || { x: 3, z: 3, r: 1 }; F.unblock(q.x, q.z, q.r); F.update(0.1, -3, 2); flow(k + '.f1', F, hx, hz); F.update(0.2, -3.2, 5.1); flow(k + '.f2', F, hx, hz);
  o[k + '.cell'] = [F.cell(0, 0), F.cell(-hx, -hz), F.cell(hx + 3, 0), F.cell(4.5, -3.2)].join(' ');
}
write('world', o);
