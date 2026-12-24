import { load, geo, write } from './lib.mjs';
const V = await load('game/vfxgeo.js'), o = {};
for (const [k, f] of Object.entries(V.SHOT_GEO)) o['shot ' + k] = geo(f());
for (const [k, f] of Object.entries(V.FLASH_GEO)) o['flash ' + k] = geo(f());
for (const k of ['missileGeo', 'harpoonGeo', 'linkGeo', 'drillGeo', 'flameTongue', 'shockGeo']) o[k] = geo(V[k]());
o.shock9 = geo(V.shockGeo(9));
write('vfxgeo', o);
