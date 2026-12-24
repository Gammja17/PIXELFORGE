import { load, write } from './lib.mjs';
import { TEST_PAINTS, weapon } from './weaputil.mjs';
const M = await load('game/evomodels.js'), { WEAPON_MODELS } = await load('game/weaponmodels.js'), o = {};
o.ids = Object.keys(M.EVO_ADD).join(' ');
for (const [p, P] of Object.entries(TEST_PAINTS)) for (const k of Object.keys(WEAPON_MODELS)) weapon(o, `${p}.${k}`, M.evoModel(k, P));
write('evomodels', o);
