import fs from 'node:fs';
const want = process.argv.slice(2);
for (const f of fs.readdirSync(new URL('.', import.meta.url)).filter((f) => f.endsWith('.golden.mjs'))) if (!want.length || want.includes(f.split('.')[0])) await import('./' + f);
