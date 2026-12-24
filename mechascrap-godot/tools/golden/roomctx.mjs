// scenery / world 덤프가 함께 쓰는 가짜 방 (rooms.js enter 의 ctx 와 같은 칸). C# 쪽은 GoldenScene.cs 의 Room
import { load, geo, num } from './lib.mjs';
export const { ZONES } = await load('game/rooms.js');
const { Geometry, rng } = await load('engine/index.js');
export function room(zone, hx, hz, seed, extra = {}) {
  const anims = [], ctx = { R: rng(seed), hx, hz, zone, Z: ZONES[zone], depth: 3, reward: 'part', geo: new Geometry(), glow: new Geometry(), colliders: [], lights: [], landmark: true,
    anim: (g, gl, position, fn) => anims.push({ g, gl, o: { position, rotation: [0, 0, 0], scale: [1, 1, 1] }, fn }),
    cover: (x, z) => { ctx.R(); ctx.colliders.push({ x, z, r: 0.8, block: true, prop: {} }); }, ...extra };
  ctx.anims = anims; return ctx;
}
export const cols = (l) => l.map((c) => [c.x, c.z, c.r].map(num).join(' ') + (c.block ? ' b' : ' -') + (c.prop ? ' p' : ' -')).join(' | ');
export function dump(o, k, ctx) {
  o[k + '.geo'] = geo(ctx.geo); o[k + '.glow'] = geo(ctx.glow); o[k + '.col'] = `${ctx.colliders.length} ${cols(ctx.colliders)}`;
  o[k + '.lights'] = `${ctx.lights.length} ` + ctx.lights.map((l) => [...l.position, ...l.color, l.radius, l.intensity].map(num).join(' ')).join(' | ');
  o[k + '.anims'] = ctx.anims.length; o[k + '.next'] = num(ctx.R());
  ctx.anims.forEach((a, i) => { o[`${k}.a${i}`] = geo(a.g) + ' / ' + geo(a.gl); for (const t of [0, 1.3, 7.7]) { a.fn(a.o, t, 0.016); o[`${k}.a${i}@${t}`] = [...a.o.position, ...a.o.rotation, ...a.o.scale].map(num).join(' '); } });
}
