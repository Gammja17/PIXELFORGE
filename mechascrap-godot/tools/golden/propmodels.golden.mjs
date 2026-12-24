import { load, geo, write } from './lib.mjs';
const M = await load('game/propmodels.js'), o = {};
o.props = Object.keys(M.PROP_MODELS).join(' '); o.items = Object.keys(M.ITEM_MODELS).join(' ');
for (const [k, f] of Object.entries(M.PROP_MODELS)) { const m = f(); o[`prop.${k}.g`] = geo(m.g); o[`prop.${k}.glow`] = geo(m.glow); if (Object.keys(m).some((q) => q !== 'g' && q !== 'glow')) throw new Error(k); }
for (const [k, f] of Object.entries(M.ITEM_MODELS)) o[`item.${k}`] = geo(f());
o.gem = geo(M.gemGeo());
write('propmodels', o);
