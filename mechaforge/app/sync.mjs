// dist/mecha.html 을 앱용 www/index.html 로 옮긴다. 먼저 상위 폴더에서 `node build.mjs`
//  앱에서는 필요 없는 것(홈 화면 설치, 서비스 워커, 링크 미리보기)은 뺀다. 외부 스크립트가 섞이면 멈춘다
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
const at = (p) => new URL(p, import.meta.url);
let html = readFileSync(at('../dist/mecha.html'), 'utf8');
html = html
  .replace(/<link rel="(manifest|apple-touch-icon)"[^>]*>\n?/g, '')
  .replace(/<meta (property="og:|name="twitter:|name="apple-|name="mobile-web-app)[^>]*>\n?/g, '')
  .replace(/<script>if \('serviceWorker' in navigator[\s\S]*?<\/script>\n?/, '');
if (/<script[^>]+src=|serviceWorker\.register|<link[^>]+href="https?:/.test(html)) throw new Error('앱에 들어가면 안 되는 외부 스크립트나 서비스 워커가 남아 있어요');
mkdirSync(at('./www'), { recursive: true });
writeFileSync(at('./www/index.html'), html);
console.log(`www/index.html ${(html.length / 1024).toFixed(0)}KB`);
