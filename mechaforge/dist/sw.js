// 오프라인 실행 (build.mjs 가 dist/sw.js 로 복사한다)
//  게임 파일은 새 것을 먼저 찾고, 인터넷이 없거나 3초 넘게 느리면 저장해 둔 것을 쓴다. 새 버전은 받는 대로 바꿔 둔다.
const CACHE = 'mechaforge-1';
const FILES = ['mecha.html', 'mecha.webmanifest', 'icon-192.png', 'icon-512.png'];

self.addEventListener('install', (e) => { self.skipWaiting(); e.waitUntil(caches.open(CACHE).then((c) => c.addAll(FILES))); });
// 같은 주소(github.io)의 다른 게임 저장은 건드리지 않는다
self.addEventListener('activate', (e) => e.waitUntil(caches.keys()
  .then((ks) => Promise.all(ks.filter((k) => k.startsWith('mechaforge-') && k !== CACHE).map((k) => caches.delete(k))))
  .then(() => self.clients.claim())));

self.addEventListener('fetch', (e) => {
  const url = new URL(e.request.url), name = url.pathname.split('/').pop();
  if (e.request.method !== 'GET' || url.origin !== location.origin || !FILES.includes(name)) return;
  const net = fetch(e.request).then(async (r) => {
    if (r.ok) { const copy = r.clone(); await (await caches.open(CACHE)).put(name, copy); }
    return r;
  });
  e.waitUntil(net.catch(() => {})); // 저장해 둔 것으로 답했어도 새 버전은 끝까지 받아 둔다
  e.respondWith((async () => {
    const old = await caches.match(name, { cacheName: CACHE });
    if (!old) return net;
    return Promise.race([net.catch(() => old), new Promise((r) => { setTimeout(r, 3000, old); })]);
  })());
});
