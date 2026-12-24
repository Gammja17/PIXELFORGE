// 격납고: 메시 전부, 조명, 여러 시각의 움직임과 용접 불꽃
import { load, geo, num, write, seed } from './lib.mjs';
const { buildHangar } = await load('game/hangar.js'), { Scene } = await load('engine/index.js'), o = {};
const sc = new Scene(), H = buildHangar(sc), J = (a) => a.map(num).join(' ');
o.count = sc.children.length;
sc.children.forEach((m, i) => { const M = m.material; o['m' + i] = geo(m.geometry); o[`m${i}.mat`] = `${num(M.emissive)} ${num(M.opacity)} ${M.outline ? 1 : 0} ${M.castShadow ? 1 : 0} ${J(M.color)}`; });
H.lights.forEach((l, i) => { o['light' + i] = J([...l.position, ...l.color, l.radius, l.intensity]); });
seed(5); let ev = [];
const fx = { shrapnel: (p, n, ramp, q) => { ev.push('s ' + J([...p, n, ...ramp.flat(), ...q.speed, ...q.life, ...q.up])); Math.random(); }, light: (p, c, r, i, l) => ev.push('l ' + J([...p, ...c, r, i, l])) };
for (let k = 0; k < 60; k++) {
  const t = k * 0.417 + (k > 50 ? 1000 : 0); ev = []; H.update(t, k % 9 ? 0.016 : 0, fx);
  o['t' + k] = sc.children.map((m) => J([...m.position, ...m.rotation])).join(' | ') + ' # ' + J(sc.children[2].material.color); o[`t${k}.fx`] = `${ev.length} ${ev.join(' | ')}`;
  o[`t${k}.drone`] = J([...H.drone.position, ...H.drone.rotation]);
}
H.show(false); o.hide = sc.children.map((m) => (m.visible ? 1 : 0)).join(''); H.show(true); o.show = sc.children.map((m) => (m.visible ? 1 : 0)).join('');
write('hangar', o);
