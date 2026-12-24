// 구역 세트: 벽/기둥/소품/랜드마크/바닥 표식을 하나씩, 씨앗 여러 개로
import { load, geo, num, write } from './lib.mjs';
import { ZONES, room, dump } from './roomctx.mjs';
const { styleFor, flat, flatDisc } = await load('game/scenery.js'), { Geometry } = await load('engine/index.js'), o = {};
{ const g = new Geometry(); flat(g, 1, 2, 3, 4, 0.5, [0.2, 0.3, 0.4]); o.flat = geo(g); const d = new Geometry(); flatDisc(d, 1, 2, 0, 2, [0.2, 0.3, 0.4]); flatDisc(d, 1, 2, 1, 2, [0.5, 0.3, 0.4], 9, 0.3, 2, 0.1); o.flatDisc = geo(d); }
for (const zone of Object.keys(ZONES)) for (const seed of [1, 7, 42, 1234, 99991]) {
  const run = (k, fn) => { const c = room(zone, 16, 15, seed), S = styleFor(c); fn(S, c); dump(o, `${zone}.${seed}.${k}`, c); };
  run('piece', (S) => { for (let i = 0; i < 6; i++) S.piece(i * 1.1 - 3, i - 2, i * 0.7, 1.05, 1.25); }); run('pillar', (S) => { S.pillar(-3, 4, 2.6); S.pillar(3, -4, 1.6); S.pillar(5, 5, 2.9); });
  const n = styleFor(room(zone, 16, 15, 1)).props.length; o[`${zone}.props`] = n;
  for (let i = 0; i < n; i++) run('prop' + i, (S) => { S.props[i](-4, -5); S.props[i](4, 5); });
  run('landmark', (S) => S.landmark(-7, -6)); run('decals', (S) => S.decals()); run('rock', (S) => { S.rock(1, 2, 0.7); S.rock(3, 2, 0.5, [0.1, 0.2, 0.3], 1.1); });
}
write('scenery', o);
