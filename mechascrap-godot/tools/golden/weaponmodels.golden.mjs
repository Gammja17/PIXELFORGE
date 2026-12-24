import { load, geo, write } from './lib.mjs';
import { TEST_PAINTS, V, weapon } from './weaputil.mjs';
const M = await load('game/weaponmodels.js'), o = {};
o.ids = Object.keys(M.WEAPON_MODELS).join(' '); o.sig = Object.keys(M.SIG).join(' ');
for (const [k, c] of Object.entries(M.SIG)) o['SIG.' + k] = V(c);
o.saw1 = geo(M.sawBlade(0.34, 12, [0.5, 0.6, 0.7], [1, 0.9, 0.8])); o.saw2 = geo(M.sawBlade(0.8, 7, [0.9, 0.2, 0.7], [0.1, 0.9, 0.8], 0.11));
for (const [p, P] of Object.entries(TEST_PAINTS)) for (const [k, f] of Object.entries(M.WEAPON_MODELS)) weapon(o, `${p}.${k}`, f(P));
write('weaponmodels', o);
