// 빌드 (의존성 없음): ES 모듈을 한 파일로 묶는다.
//   dist/mecha.html           — 더블클릭으로 열리는 단일 HTML
//   dist/mecha.artifact.html  — claude.ai 아티팩트용 (문서 껍데기 없음: <title>, <style>, 마크업, <script>)
//   dist/mecha.webmanifest, dist/sw.js — 홈 화면 설치와 오프라인 실행
//   index.html                — 로컬 개발용 (모듈 그대로 로드)
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join, normalize } from 'node:path';
import { Script } from 'node:vm';

function bundle(entry) {
  const mods = new Map(), order = [], wants = [], gives = new Map();
  function load(path) {
    path = normalize(path);
    if (mods.has(path)) return;
    mods.set(path, null);
    let src = readFileSync(path, 'utf8');
    const deps = [], exportsList = [];
    const rel = (p) => normalize(join(dirname(path), p));
    const key = (p) => JSON.stringify(rel(p));
    src = src.replace(/^import\s+\*\s+as\s+(\w+)\s+from\s+'([^']+)';/gm, (_, n, p) => { deps.push(rel(p)); return `const ${n} = __m[${key(p)}];`; });
    src = src.replace(/^import\s*\{([^}]+)\}\s*from\s*'([^']+)';/gm, (_, names, p) => { deps.push(rel(p)); wants.push([path, rel(p), names.split(',').map((q) => q.trim().split(/\s+as\s+/)[0]).filter(Boolean)]); return `const {${names.replace(/(\w+)\s+as\s+(\w+)/g, '$1: $2')}} = __m[${key(p)}];`; });
    src = src.replace(/^export\s*\{([^}]+)\}\s*from\s*'([^']+)';/gm, (_, names, p) => {
      deps.push(rel(p));
      names.split(',').map((s) => s.trim()).filter(Boolean).forEach((n) => exportsList.push(`${n}: __m[${key(p)}].${n}`));
      return '';
    });
    src = src.replace(/^export\s*\*\s*from\s*'([^']+)';/gm, (_, p) => { deps.push(rel(p)); exportsList.push(`...__m[${key(p)}]`); return ''; });
    src = src.replace(/^export\s+(const|let|class|function)\s+(\w+)/gm, (_, kw, n) => { exportsList.push(n); return `${kw} ${n}`; });
    if (/^\s*(import|export)\s/m.test(src)) throw new Error(`${path}: 번들러가 처리하지 못한 import/export 구문이 있습니다`);
    gives.set(path, exportsList);
    deps.forEach(load);
    order.push(path);
    mods.set(path, `__m[${JSON.stringify(path)}] = (() => {\n${src}\nreturn { ${exportsList.join(', ')} };\n})();\n`);
  }
  load(entry);
  // 가져오는 이름이 실제로 나가는지 확인 (한 줄에 여러 개를 export const 하면 첫 이름만 나가므로 여기서 잡는다)
  const has = (p, n) => gives.get(p).some((e) => e === n || e.startsWith(`${n}:`) || (e.startsWith('...') && has(JSON.parse(e.slice(7, -1)), n)));
  for (const [from, p, names] of wants) for (const n of names) if (!has(p, n)) throw new Error(`${from}: '${n}' 이(가) ${p} 에서 나가지 않습니다 (export const 는 하나씩)`);
  return `(() => {\n'use strict';\nconst __m = {};\n${order.map((p) => mods.get(p)).join('\n')}})();\n`.replace(/<\/script/g, '<\\/script');
}

// 링크 미리보기(카카오톡, 디스코드, X)는 절대 주소만 읽는다. 그림은 dist/og.png (1200x630)
const SITE = 'https://gammja17.github.io/PIXELFORGE/mechaforge/dist/';

// 홈 화면에 설치해서 앱처럼 (전체 화면, 오프라인). 그림은 dist/icon-*.png
const PWA = `<link rel="manifest" href="mecha.webmanifest">
<link rel="apple-touch-icon" href="icon-180.png">
<meta name="mobile-web-app-capable" content="yes">
<meta name="apple-mobile-web-app-capable" content="yes">
<meta name="apple-mobile-web-app-title" content="메카스크랩">
<meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">`;
const SW_REG = `<script>if ('serviceWorker' in navigator && location.protocol === 'https:') addEventListener('load', () => navigator.serviceWorker.register('sw.js').catch(() => {}));</script>`;
const MANIFEST = {
  id: './mecha.html', name: '메카스크랩', short_name: '메카스크랩', description: '적의 부품을 뜯어 내 로봇에 다는 액션 로그라이크', lang: 'ko',
  start_url: './mecha.html', scope: './', display: 'fullscreen', display_override: ['fullscreen', 'standalone'], orientation: 'any',
  background_color: '#1b1d2a', theme_color: '#1b1d2a', categories: ['games', 'action'],
  icons: [
    { src: 'icon-192.png', sizes: '192x192', type: 'image/png', purpose: 'any' },
    { src: 'icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'any' },
    { src: 'icon-mask-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
  ],
};

function emit({ entry, page, out, dev }) {
  const html = readFileSync(page, 'utf8');
  const js = bundle(entry);
  new Script(js, { filename: `${out}.js` }); // 문법 검사 (같은 이름을 두 번 가져오는 실수 등). 실행하지는 않는다
  const head = html.match(/^[\s\S]*?<\/style>/)[0];
  const body = html.slice(head.length);
  const doc = (script, extra = '') => `<!doctype html>
<html lang="ko">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<meta name="description" content="메카를 조립해 떼거리를 쓸어버리는 도트 로그라이트. 방마다 보상을 고르고, 적 정예의 부품을 뜯어 내 기체에 단다.">
<meta name="theme-color" content="#1b1d2a">
<meta property="og:type" content="website">
<meta property="og:title" content="메카스크랩">
<meta property="og:description" content="적의 부품을 뜯어 내 로봇에 다는 액션 로그라이크. 설치 없이 바로 플레이.">
<meta property="og:url" content="${SITE}mecha.html">
<meta property="og:image" content="${SITE}og.png">
<meta property="og:image:width" content="1200">
<meta property="og:image:height" content="630">
<meta name="twitter:card" content="summary_large_image">
<link rel="icon" href="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10' shape-rendering='crispEdges'%3E%3Crect width='10' height='10' fill='%231b1d2a'/%3E%3Crect x='2' y='2' width='6' height='5' fill='%23e8e4f0'/%3E%3Crect x='3' y='4' width='4' height='1' fill='%23d9382e'/%3E%3Crect x='4' y='0' width='2' height='2' fill='%23f6c42f'/%3E%3Crect x='1' y='7' width='8' height='2' fill='%232c58c9'/%3E%3C/svg%3E">
${extra}
${head}
</head>
<body>
${body}
${script}
</body>
</html>
`;
  writeFileSync(`dist/${out}.html`, doc(`<script>\n${js}</script>\n${SW_REG}`, PWA));
  writeFileSync(`dist/${out}.artifact.html`, `${html}\n<script>\n${js}</script>\n`);
  writeFileSync(dev, doc(`<script type="module" src="./${entry}"></script>`));
  writeFileSync(`dist/${out}.webmanifest`, `${JSON.stringify(MANIFEST, null, 2)}\n`);
  writeFileSync('dist/sw.js', readFileSync('game/sw.js', 'utf8'));
  console.log(`${out}: ${(js.length / 1024).toFixed(1)}KB`);
}

mkdirSync('dist', { recursive: true });
emit({ entry: 'game/ui.js', page: 'game/page.html', out: 'mecha', dev: 'index.html' });
