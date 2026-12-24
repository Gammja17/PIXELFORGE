import { load, write } from './lib.mjs';
globalThis.document ??= {};
const { PIX } = await load('game/icons.js'); await load('game/progress.js'); await load('game/archetypes.js').catch(() => {});
write('icons', Object.fromEntries(Object.entries(PIX).map(([k, v]) => [k, v.join('/')])));
