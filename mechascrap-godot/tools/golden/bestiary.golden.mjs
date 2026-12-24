import { load, write } from './lib.mjs';
import { T, V } from './weaputil.mjs';
const M = await load('game/bestiary.js'), o = {};
o.ids = Object.keys(M.BESTIARY).join(' '); o.hints = Object.keys(M.HINTS).join(' ');
for (const [k, b] of Object.entries(M.BESTIARY)) { o[k] = `${T(b.name)} ${T(b.role)} ${T(b.what)} ${T(b.how)} ${b.drop ? b.drop.join(':') : 'null'} ${V(b.tint)}`; if (Object.keys(b).some((q) => !['name', 'role', 'what', 'how', 'drop', 'tint'].includes(q))) throw new Error(k); }
for (const [k, h] of Object.entries(M.HINTS)) o['hint.' + k] = h.map(T).join(' ');
write('bestiary', o);
