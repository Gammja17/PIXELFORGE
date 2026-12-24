import { load, geo, write } from './lib.mjs';
import { TEST_PAINTS, T, V, B } from './weaputil.mjs';
const M = await load('game/sets.js'), o = {}, S = M.SETS;
o.ids = Object.keys(S).join(' ');
for (const [k, s] of Object.entries(S)) o['SETS.' + k] = `${T(s.name)} ${T(s.tag)} ${V(s.color)} ${s.parts.map((p) => p.join(':')).join(' ')} ${T(s.desc)}`;
o.TRANSCEND = `${T(M.TRANSCEND.name)} ${T(M.TRANSCEND.desc)}`;
for (const [p, P] of Object.entries(TEST_PAINTS)) for (const k of [...Object.keys(S), 'none']) for (const top of [undefined, 0.56, 1.06]) { const q = M.setGeo(k, P, top); o[`geo.${p}.${k}.${top ?? 'd'}`] = geo(q.geo) + ' / ' + geo(q.glow); }
for (const top of [undefined, 0.56, 0.68, 1.06]) { const q = M.transcendGeo(top); o[`transcend.${top ?? 'd'}`] = geo(q.geo) + ' / ' + geo(q.glow); }
for (const id of ['cannon', 'missile', 'spike', 'saber', 'shield', 'booster', 'laser', 'antenna', 'armor', 'funnel', 'mg', 'reactor', 'saw', '']) for (const kind of ['weapon', 'module', '']) o[`setOf.${kind}.${id}`] = String(M.setOf(kind, id));
// 무기 넷(진화 여부) x 모듈 조합
const W = ['cannon', 'missile', 'saber', 'laser', 'funnel', 'mg'], D = ['spike', 'shield', 'booster', 'antenna', 'armor', 'reactor'];
for (let n = 0; n < 4096; n += 7) {
  const ws = W.filter((_, i) => n >> i & 1).map((id, i) => ({ id, evo: (n >> (i + 3) & 1) === 1 })), modules = {}; D.forEach((id, i) => { if (n >> (i + 6) & 1) modules[id] = 1 + (i % 3); else if (i % 2) modules[id] = 0; });
  o['combo.' + n] = `[${M.activeSets({ modules }, ws).join(' ')}] ${Object.entries(M.setProgress({ modules }, ws)).map(([k, v]) => k + ':' + v.map(B).join(':')).join(' ')} ${B(M.canTranscend({ modules }, ws))}`;
}
o.nomod = M.activeSets({}, [{ id: 'cannon' }]).join(' ') + '|' + Object.values(M.setProgress({}, [{ id: 'cannon' }])).flat().map(B).join(' ');
write('sets', o);
