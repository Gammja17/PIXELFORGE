// 예고선 풀(Hazards), 레이저 판정, 수호자 고르기 (src/dev/GoldenGuardmid.cs 와 짝). 수호자/중간 보스/플레이어의 움직임은 합쳐서 돌리는 비교에서 본다
import { load, num, write } from './lib.mjs';
const { pickGuardian } = await load('game/guardians.js'), { Hazards, laserHits } = await load('game/midbosses.js'), o = {};
const H = new Hazards({ add: (m) => m }), C = [[1, 0.3, 0.3], [0.2, 0.5, 1]];
o.pool = `${H.lines.length} ${H.rings.length}`;
for (let f = 0; f < 60; f++) {
  for (let i = 0; i < f; i++) { if (i % 3 === 0) H.line(i, f, i * 0.3, 5 + i, 0.2, C[i % 2], 0.4); else if (i % 3 === 1) H.ring(i, f, 1 + i * 0.1, C[i % 2]); else H.laser(i, f, f * 0.1, 9, 0.5, i % 2 === 0, f * 0.01); }
  H.flush();
  const L = [...H.lines, ...H.rings]; o['pool.' + f] = `${L.filter((m) => m.visible).length} ${num(L.reduce((s, m, i) => s + (m.visible ? (m.position[0] + 2 * m.position[1] + 3 * m.position[2] + m.rotation[1] + m.scale[0] + 2 * m.scale[1] + 3 * m.scale[2] + m.material.opacity + m.material.color[0] + 2 * m.material.color[2]) * (1 + i / 88) : 0), 0))}`;
}
for (let i = 0; i < 400; i++) o['hit.' + i] = String(+laserHits(Math.sin(i) * 6, Math.cos(i * 1.7) * 6, Math.sin(i * 0.3), 1, i * 0.21, 5, 0.9));
for (let i = 0; i < 60; i++) o['pick.' + i] = ['', 'worm', 'crane', 'hydra', 'spider'].map((z) => pickGuardian({ game: {}, seed: i * 7919, path: Array.from({ length: i % 4 }, () => ({ reward: 'guardian' })) }, z || null)).join(' ');
write('guardmid', o);
