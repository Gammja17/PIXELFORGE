import { load, geo, num, write } from './lib.mjs';
const M = await load('game/mechgeo.js'), { PAINTS, LEGS, FRAMES, HEADS } = await load('game/parts.js');
const o = {}, v = (a) => a.map(num).join(' '), PT = ['rx', 'crimson', 'galaxy', 'boss'];
for (const [k, r] of Object.entries(M.LEG_RIG)) o['rig ' + k] = `${v([r.L1, r.L2, r.ankleY, r.z, r.stride, r.lift])} ${!!r.radial}`;
for (const [k, r] of Object.entries(M.ARM_RIG)) o['arm ' + k] = `${v([r.y, r.w])} ${!!r.ball} ${!!r.blade}`;
o.rotors = M.ROTORS.map(v).join(' | ') + ' ' + num(M.ROTOR_Y);
o.jetglow = geo(M.jetGlowGeo()); o.rotorglow = geo(M.rotorGlowGeo());
o['cleat s'] = geo(M.cleatGeo(0.5, 0.36, 1.1, 0.53, 0.16)); o['cleat b'] = geo(M.cleatGeo(0.62, 0.42, 1.5, 0.67, 0.2));
for (const p of PT) {
  const P = PAINTS[p];
  for (const l of Object.keys(M.LEG_RIG)) for (const s of ['thigh', 'shin', 'foot']) o[`${p} leg ${l} ${s}`] = geo(M.legGeo(l, s, P));
  for (const b of [false, true]) o[`${p} hips ${b}`] = geo(M.hipsGeo(P, b));
  for (const f of ['quadBodyGeo', 'spiderBodyGeo', 'treadGeo', 'tankBaseGeo', 'hoverGeo', 'bikeGeo', 'jetGeo', 'rotorGeo', 'rotorBladeGeo']) o[`${p} ${f}`] = geo(M[f](P));
  for (const b of [false, true]) o[`${p} wheel ${b}`] = geo(M.wheelGeo(P, b));
  for (const [k, A] of Object.entries(M.ARM_RIG)) for (const s of ['upper', 'fore']) for (const L of [0.31, 0.47]) o[`${p} armGeo ${k} ${s} ${num(L)}`] = geo(M.armGeo(s, P, A, L));
  for (const f of [...Object.keys(FRAMES), 'nope']) { o[`${p} frame ${f}`] = geo(M.frameGeo(f, P)); const x = M.frameExtra(f, P); o[`${p} extra ${f}`] = `${geo(x.glow)} / ${geo(x.gun)}`; }
  for (const h of [...Object.keys(HEADS), 'nope']) { const x = M.headGeo(h, P); o[`${p} head ${h}`] = `${geo(x.geo)} / ${geo(x.glow)} / ${v(x.glowColor)}`; }
  for (const k of ['', 'pylon', 'pod', 'sponson']) o[`${p} fist ${k}`] = geo(M.fistGeo(P, k));
}
write('mechgeo', o);
