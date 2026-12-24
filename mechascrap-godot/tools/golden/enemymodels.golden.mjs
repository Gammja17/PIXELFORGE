// 적 모델 전부: 몸통, 발광, 부위(모든 칸), 들썩임
import { load, geo, num, write } from './lib.mjs';
const { ENEMY_MODELS } = await load('game/enemymodels.js'), o = {}, n = (v) => num(v || 0);
for (const [id, fn] of Object.entries(ENEMY_MODELS)) {
  const M = fn(), L = M.limbs || [];
  o[id + '.g'] = geo(M.g); o[id + '.glow'] = geo(M.glow); o[id + '.bob'] = M.bob ? M.bob.map(num).join(' ') : 'null'; o[id + '.limbs'] = L.length;
  L.forEach((q, i) => {
    const k = `${id}.${i}`; o[k + '.geo'] = geo(q.geo);
    o[k] = `${q.kind} ${[q.rate, q.amp, q.lift, q.wind, q.idle].map(n).join(' ')} ${q.mirror ? 1 : 0} ${q.at.length}`;
    q.at.forEach((a, j) => { o[`${k}.at${j}`] = [...a.p, a.yaw, a.s, a.ph].map(n).join(' '); });
  });
}
write('enemymodels', o);
