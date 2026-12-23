// 첫 실행 튜토리얼 + 처음 겪는 일마다 한 번만 뜨는 팁. DOM/CSS 는 여기서 직접 만든다 (page.html 은 고치지 않음)
//
//  첫 출격(또는 격납고 '튜토리얼' 버튼): 출격 지점 방에서 문을 닫아 두고 단계별 훈련
//    이동 → 공격 → 대시 → 성장(결정 줍기 + 카드) → 특수기 (→ 변형 → 오버드라이브: 이미 열린 경우만) → 문 개방
//    단계 중에는 고철 벌레만 천천히 나오고, 체력은 절반 밑으로 안 떨어진다
//  평소 플레이: 노획 부품, 부품 상자, 중간 보스, 출구 문, 진화 카드, 오버드라이브 충전을 처음 볼 때 팁
//
//  기능 단계적 해금 (처음 하는 사람은 조작을 줄인다): 오버드라이브는 깊이 2(첫 수호자), 변형은 깊이 3 에 들어설 때
//  '새 기능' 알림과 함께 열린다. 격납고 고급 탭(계열/파일럿/위협/연구)은 첫 출격을 마치면 (ui.js 가 game.featOn('hangar') 를 본다).
//  진행 기록이 있던 저장은 처음부터 전부 열림. 세 번째 출격부터는 못 본 기능도 전부 연다.
//  첫 두 판(rookie)은 rooms.js 가 첫 구역과 첫 방 작전을 쉬운 것으로 고르고 깊이 2 까지 적 피해를 줄인다
//
//  rooms / pickups / enemies / player / weapons 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다 (runhooks.js 와 같은 방식)
//  저장: store 'tutorial' (끝냈거나 건너뜀), store 'tips' ({ id: 1 }), store 'feat' ({ od, mode, hangar: 1 = 열림 })

import { pixURL } from './icons.js';
import { PAD_KEY } from './gamepad.js';

const wrap = (obj, name, fn) => { const orig = obj[name].bind(obj); obj[name] = (...a) => fn(orig, ...a); };
const $ = (id) => document.getElementById(id);

// keys: 키보드/마우스, touch: 폰 버튼, btn: 반짝일 터치 버튼 id, feat: 그 기능이 열려 있을 때만 나오는 단계
const STEPS = [
  { id: 'move', title: '이동', text: '움직여 보기', keys: ['W', 'A', 'S', 'D'], touch: '왼쪽 화면 드래그', need: 8 },
  { id: 'attack', title: '공격', text: '벌레 5마리 처치', keys: ['J'], mouse: '마우스로 조준 + 왼쪽 클릭', touch: '공격 버튼 (자동 조준)', btn: 'atkbtn', need: 5 },
  { id: 'dash', title: '대시', text: '대시 중엔 무적. 2번!', keys: ['Space', 'Shift'], touch: '대시 버튼', btn: 'dashbtn', need: 2 },
  { id: 'grow', title: '성장', text: '결정을 모아 카드 고르기', keys: ['1', '2', '3'], mouse: '카드 클릭', touch: '카드 터치', need: 5 },
  { id: 'special', title: '특수기', text: '큰 한 방!', keys: ['K'], mouse: '오른쪽 클릭', touch: '특수 버튼', btn: 'spbtn' },
  { id: 'mode', feat: 'mode', title: '변형', text: '모드 바꾸기', keys: ['E', 'Tab'], touch: '초록 변형 버튼', btn: 'modebtn' },
  { id: 'od', feat: 'od', title: '오버드라이브', text: '8초간 거대화!', keys: ['Q'], touch: 'OD 버튼', btn: 'odbtn' },
];
const CARD = { title: '레벨 업!', text: '카드 1장 고르기', keys: ['1', '2', '3'], mouse: '카드 클릭', touch: '카드 터치' };
const TIPS = {
  salvage: { icon: 'i_pick', title: '부품 줍기', text: '빛기둥으로 다가가기' },
  crate: { icon: 'supply', title: '부품 상자', text: '3장 중 1장 고르기' },
  mid: { icon: 'boss', title: '중간 보스', text: '쓰러뜨려야 방이 끝나요', warn: true },
  door: { icon: 'i_door', title: '출구 고르기', text: '문 위 그림이 다음 보상' },
  evo: { icon: 'i_star', title: '진화!', text: '최대 레벨 무기 + 맞는 부품' },
  od: { icon: 'i_od', title: '오버드라이브', text: '8초간 거대화', keys: ['Q'], touch: '' },
  // 새 기능 해금 알림 (feat 이 열리는 순간)
  newOd: { tag: 'NEW', icon: 'i_od', title: '오버드라이브', text: '8초간 거대화', keys: ['Q'], touch: '', btn: 'odbtn', t: 6 },
  newMode: { tag: 'NEW', icon: 'i_fly', title: '변형', text: '누를 때마다 모드 전환', keys: ['E'], touch: '', btn: 'modebtn', t: 6 },
};
// 기능 → 열리는 깊이, 잠겨 있을 때 숨기는 HUD
const FEATS = { od: { depth: 2, tip: 'newOd' }, mode: { depth: 3, tip: 'newMode' } };

const CSS = `
#tut, #tuttip { position: fixed; left: var(--tut-x, 50%); transform: translateX(-50%); z-index: 40; pointer-events: none; color: var(--paper, #ece8df);
  font-family: var(--font-body, sans-serif); text-align: center; width: max-content; max-width: var(--tut-w, min(560px, calc(100vw - 32px))); box-sizing: border-box; }
#tut { top: var(--tut-top, calc(var(--sat, 0px) + 112px)); padding: 4px 14px 6px; display: grid; gap: 4px; justify-items: center; }
#tut.low { top: auto; bottom: calc(var(--sab, 0px) + 10px); left: 50%; max-width: min(560px, calc(100vw - 32px)); }
#tut .th { display: flex; align-items: center; gap: 12px; width: 100%; justify-content: space-between; }
#tut .ts { font-family: var(--font-tech, monospace); font-size: 12px; font-weight: 700; letter-spacing: .16em; color: var(--cyan, #5fe0ff); white-space: nowrap; }
#tut .tx { pointer-events: auto; font: 700 13px var(--font-body, sans-serif); color: var(--paper, #ece8df); min-height: 30px; padding: 0 6px; white-space: nowrap; }
#tut b.tt { font-family: var(--font-tech, monospace), var(--font-body, sans-serif); font-size: 24px; font-weight: 800; line-height: 1.1; color: var(--accent, #ffc93d); text-shadow: 0 2px 0 #000; letter-spacing: .02em; }
#tut p, #tuttip p { margin: 0; font-size: 12px; font-weight: 700; line-height: 1.3; text-shadow: 0 2px 0 #000; }
#tut .tk, #tuttip .tk { display: flex; flex-wrap: wrap; gap: 6px 14px; justify-content: center; font-size: 12px; font-weight: 700; }
#tut .tk span, #tuttip .tk span { display: inline-flex; align-items: center; gap: 4px; white-space: nowrap; }
#tut .tk em, #tuttip .tk em { font-style: normal; font: 700 11px var(--font-tech, monospace); letter-spacing: .12em; color: var(--muted, #9a978f); margin-right: 2px; }
#tut .tk img { width: 20px; height: 20px; margin-left: 6px; }
#tut kbd, #tuttip kbd { font: 800 15px var(--font-tech, monospace); color: #15161b; background: var(--accent, #ffc93d); box-shadow: inset 0 -3px 0 #a87a10, 0 0 0 2px #000; padding: 1px 7px 3px; min-width: 14px; }
#tut .tb { display: block; width: 100%; max-width: 260px; height: 6px; background: #000; box-shadow: 0 0 0 1px #4a4c57; }
#tut .tb i { display: block; height: 100%; width: 0; background: var(--cyan, #5fe0ff); transition: width .15s steps(4); }
#tut.done b.tt { color: var(--cyan, #5fe0ff); }
#tut.pop { animation: tutpop .32s steps(4); }
@keyframes tutpop { 0% { transform: translateX(-50%) scale(.8); opacity: 0; } 100% { transform: translateX(-50%) scale(1); opacity: 1; } }
#tuttip { bottom: calc(var(--sab, 0px) + 150px); padding: 2px 16px 6px; display: grid; gap: 3px; justify-items: center; animation: tutpop .32s steps(4); }
#tuttip.low { top: auto !important; bottom: calc(var(--sab, 0px) + 10px); left: 50%; max-width: min(560px, calc(100vw - 32px)); }
#tuttip .tg { font: 800 12px var(--font-tech, monospace); letter-spacing: .2em; color: #15161b; background: var(--cyan, #5fe0ff); padding: 0 8px; }
#tuttip.warn .tg { background: var(--hp, #ff4d5e); }
#tuttip b { font-family: var(--font-tech, monospace), var(--font-body, sans-serif); font-size: 24px; font-weight: 800; color: var(--accent, #ffc93d); text-shadow: 0 2px 0 #000; }
#tuttip.warn b { color: var(--hp, #ff4d5e); }
#tutbtn { white-space: nowrap; }
#pad button.tut-glow, #skills .tut-glow { animation: tutglow .5s steps(2) infinite; }
@keyframes tutglow { 50% { box-shadow: 0 0 0 4px var(--accent, #ffc93d), 0 0 18px 6px var(--accent, #ffc93d); } }
@media (pointer: coarse) { #tuttip { bottom: auto; top: var(--tut-top, calc(var(--sat, 0px) + 84px)); } }
/* 낮은 화면 (폰 가로): 맨 위 HUD 사이 빈칸에 한 덩어리로. 제목 줄에 단계와 건너뛰기 */
#tut.compact { grid-template-columns: auto 1fr auto; grid-template-areas: "s t x" "p p p" "k k k" "b b b"; gap: 1px 8px; padding: 0 8px 3px; align-items: center; }
#tut.compact .th { display: contents; }
#tut.compact .ts { grid-area: s; font-size: 12px; letter-spacing: .08em; }
#tut.compact b.tt { grid-area: t; font-size: 24px; }
#tut.compact .tx { grid-area: x; min-height: 0; font-size: 12px; padding: 0 2px; border-image-width: 8px; border-width: 8px; }
#tut.compact p { grid-area: p; font-size: 12px; }
#tut.compact .tk { grid-area: k; font-size: 12px; gap: 2px 10px; }
#tut.compact kbd, #tuttip.compact kbd { font-size: 12px; padding: 0 5px 2px; }
#tut.compact .tb { grid-area: b; height: 4px; }
#tut.compact.low { top: calc(var(--sat, 0px) + 2px); bottom: auto; grid-template-columns: auto auto auto; grid-template-areas: "t p x"; }
#tut.compact.low .ts, #tut.compact.low .tk, #tut.compact.low .tb { display: none; }
#tuttip.compact { padding: 0 10px 3px; display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 0 10px; }
#tuttip.compact.low { top: calc(var(--sat, 0px) + 2px) !important; bottom: auto; }
#tuttip.compact.low .tk { display: none; }
#tuttip.compact b { font-size: 12px; } #tuttip.compact p { font-size: 12px; } #tuttip.compact .tk { font-size: 12px; }
#tuttip.new .tg { background: var(--accent, #ffc93d); }
/* 아직 안 열린 기능: 자리는 그대로 두고 감춘다 (HUD 배치가 흔들리지 않게) */
body.lock-od #odline, body.lock-od #odbtn, body.lock-mode #modeline, body.lock-mode #modebtn { visibility: hidden !important; }

`;

export function installTutorial(game, store) {
  const g = game, p = g.player, en = g.enemies, rooms = g.rooms;
  const tips = store.get('tips', {});
  const life = () => g.meta.data.life;
  // 기능 해금 상태. 처음 켤 때 진행 기록(런, 고철, 최고 기록)이 있으면 전부 열린 채로 시작
  let feat = store.get('feat', null);
  if (!feat) {
    const L = life(), old = L.runs > 0 || L.wins > 0 || g.meta.data.scrap > 0 || store.get('best2', { depth: 0 }).depth > 0;
    feat = old ? { od: 1, mode: 1, hangar: 1 } : {};
    store.set('feat', feat);
  }
  g.featOn = (id) => !!feat[id] || (id === 'hangar' && life().runs > 0);
  // 첫 두 판은 초반을 쉽게 (rooms.js 가 본다). startRun 바로 전에 정한다
  g.rookieRun = false;
  const applyLocks = () => { for (const id in FEATS) document.body.classList.toggle('lock-' + id, !feat[id]); };
  function unlock(id, quiet = false) {
    if (feat[id]) return;
    feat[id] = 1; store.set('feat', feat);
    applyLocks();
    if (id === 'od') { tips.od = 1; store.set('tips', tips); p.od = 1; } // 열리자마자 한 번 써 보게 게이지를 채워 준다
    if (quiet || !FEATS[id]) return;
    tipQ = tipQ.filter((t) => t !== 'od');
    tipQ.unshift(FEATS[id].tip);
    g.sfx.play('ready');
  }
  let tut = null;        // 진행 중인 튜토리얼 { i, t, n, ... }
  let replay = false;    // 격납고 버튼으로 다시 보기
  let tipQ = [], tipT = 0, tipNow = null, frameN = 0;

  // ---- DOM ----
  const style = document.createElement('style'); style.textContent = CSS; document.head.appendChild(style);
  const panel = document.createElement('div'); panel.id = 'tut'; panel.className = 'pix dark'; panel.hidden = true;
  panel.innerHTML = '<div class="th"><span class="ts"></span><button type="button" class="tx btn">건너뛰기 ✕</button></div><b class="tt"></b><p></p><div class="tk"></div><span class="tb"><i></i></span>';
  const tipEl = document.createElement('div'); tipEl.id = 'tuttip'; tipEl.className = 'pix dark'; tipEl.hidden = true;
  document.body.append(panel, tipEl);
  const q = (s) => panel.querySelector(s);
  q('.tx').addEventListener('click', (e) => { e.stopPropagation(); finish(true); });

  const kbd = (k) => `<kbd>${k}</kbd>`;
  // 지금 쓰는 조작 장치 것만 보여 준다. 마우스는 그림으로
  const mouse = (S) => (S.mouse ? `<img class="px-img" alt="${S.mouse}" src="${pixURL(S.mouse === '오른쪽 클릭' ? 'i_mouseR' : 'i_mouseL', 2)}">` : '');
  // 패드로 놀면 첫 키만 패드 글자로 (나머지 키와 마우스 그림은 뺀다)
  const keyLine = (S) => (g.pad?.on ? `<span>${kbd(PAD_KEY[S.keys?.[0]] || S.keys?.[0] || '')}</span>` : g.touch ? (S.touch ? `<span>${S.touch}</span>` : '') : `<span>${(S.keys || []).map(kbd).join('')}${mouse(S)}</span>`);

  // 격납고: 출격 버튼 줄에 '튜토리얼' 버튼 (없으면 격납고 화면 아래에)
  const replayBtn = document.createElement('button');
  replayBtn.type = 'button'; replayBtn.className = 'btn'; replayBtn.id = 'tutbtn'; replayBtn.innerHTML = `<img class="px-img" alt="" src="${pixURL('i_help', 2)}">`; replayBtn.title = '튜토리얼'; replayBtn.setAttribute('aria-label', '튜토리얼'); replayBtn.classList.add('icb');
  replayBtn.addEventListener('click', () => { if (g.state === 'hangar') { replay = true; g.startRun(); } });
  const ach = $('achbtn');
  if (ach) ach.before(replayBtn);
  else { Object.assign(replayBtn.style, { position: 'fixed', left: '12px', bottom: '12px', zIndex: 30 }); ($('hangar') || document.body).appendChild(replayBtn); }

  // ---- 튜토리얼 진행 ----
  // 터치 버튼과 같은 역할의 데스크톱 스킬 슬롯도 같이 반짝임
  const SLOT = { dashbtn: 'dashline', spbtn: 'spline', modebtn: 'modeline', odbtn: 'odline' };
  const glow = (id) => { for (const b of document.querySelectorAll('.tut-glow')) b.classList.remove('tut-glow'); if (id) { $(id)?.classList.add('tut-glow'); $(SLOT[id])?.classList.add('tut-glow'); } };
  function show(S, i) {
    panel.classList.remove('done', 'low', 'pop'); void panel.offsetWidth; panel.classList.add('pop');
    q('.ts').textContent = `훈련 ${i + 1}/${tut.steps.length}`;
    q('.tt').textContent = S.title; q('p').textContent = S.text;
    q('.tk').innerHTML = keyLine(S);
    q('.tb').hidden = !S.need; q('.tb i').style.width = '0%';
    glow(g.touch ? S.btn : null);
  }
  addEventListener('mf-pad', () => { const S = panel.classList.contains('low') ? CARD : tut?.steps[tut.i]; if (S) q('.tk').innerHTML = keyLine(S); });
  function begin() {
    // 아직 안 열린 기능(변형, 오버드라이브)은 훈련에서 빼고, 열리는 순간 따로 알려 준다
    tut = { steps: STEPS.filter((S) => !S.feat || feat[S.feat]), i: -1, t: 0, n: 0, spawnT: 0, cardDone: false, lastX: p.x, lastZ: p.z };
    rooms.phase = 'tut'; // 'clear' 가 아니면 출격 지점 문이 열리지 않는다
    layout();
    next();
  }
  function next() {
    tut.i++; tut.t = 0; tut.n = 0;
    const S = tut.steps[tut.i];
    if (!S) { finish(false); return; }
    if (S.id === 'grow' && tut.cardDone) { next(); return; } // 벌레를 잡다가 이미 레벨 업 카드를 골랐으면 넘어감
    tut.kills = g.stats.kills; tut.dash = p.dashId; tut.mode = p.mode; tut.special = false;
    if (S.id === 'grow') dropGems(S.need);
    if (S.id === 'od') p.od = 1;
    show(S, tut.i);
    g.sfx.play('ready');
  }
  function finish(skipped) {
    if (!tut) return;
    tut = null; replay = false;
    store.set('tutorial', 1);
    glow(null);
    if (g.state === 'hangar') { panel.hidden = true; return; }
    if (rooms.phase === 'tut') { rooms.phase = 'clear'; en.detonateAll(); }
    if (skipped) { panel.hidden = true; return; }
    if (feat.od) { tips.od = 1; store.set('tips', tips); } // 훈련에서 이미 배움
    panel.classList.remove('pop'); void panel.offsetWidth; panel.classList.add('done', 'pop');
    q('.ts').textContent = 'TRAINING CLEAR'; q('.tt').textContent = '훈련 완료!'; q('p').textContent = '문을 지나 적을 쓸어버리고 기체를 키우세요';
    q('.tk').innerHTML = ''; q('.tb').hidden = true; q('.tx').hidden = true;
    g.sfx.play('clear');
    setTimeout(() => { if (!tut) panel.hidden = true; q('.tx').hidden = false; }, 2600);
  }
  // 경험치 결정: n 개를 모두 주우면 딱 레벨 업 하는 양
  function dropGems(n) {
    const v = Math.max(0.5, (g.xpNeed - g.xp) / (n * (p.stats.xpMul || 1)) + 0.05);
    for (let k = 0; k < n; k++) {
      const a = (k / n) * Math.PI * 2 + Math.random() * 0.4, r = 3.6 + Math.random() * 1.2;
      const x = Math.max(-rooms.hx + 1.5, Math.min(rooms.hx - 1.5, p.x + Math.cos(a) * r)), z = Math.max(-rooms.hz + 1.5, Math.min(rooms.hz - 1.5, p.z + Math.sin(a) * r));
      g.pickups.gem(x, z, v);
    }
  }
  // 연습 상대: 고철 벌레를 천천히, 몇 마리만
  function spawnMites(dt, keep) {
    tut.spawnT -= dt;
    if (tut.spawnT > 0 || en.list.length + en.pending.length >= keep) return;
    tut.spawnT = 1.4;
    const pt = rooms.spawnSpot(5);
    if (pt) en.pack('mite', pt[0], pt[1], 2 + (Math.random() < 0.5 ? 1 : 0), 1.2);
  }
  function step(dt) {
    const S = tut.steps[tut.i];
    if (!S) return;
    tut.t += dt;
    // 안전 장치: 체력 절반 밑으로 안 떨어짐
    if (p.hp < p.stats.maxHp * 0.5) p.hp = p.stats.maxHp * 0.5;
    let k = 0;
    if (S.id === 'move') {
      tut.n += Math.hypot(p.x - tut.lastX, p.z - tut.lastZ);
      k = tut.n / S.need;
    } else if (S.id === 'attack') {
      spawnMites(dt, 5);
      k = (g.stats.kills - tut.kills) / S.need;
    } else if (S.id === 'dash') {
      k = (p.dashId - tut.dash) / S.need;
    } else if (S.id === 'grow') {
      // 결정 줍기 → 레벨 업 카드 → 고르면 끝. 다 주웠는데 모자라면 채워 준다
      k = tut.cardDone ? 1 : Math.min(0.9, (tut.n / S.need) * 0.9);
      if (!tut.cardDone && !g.pickups.gems.length && g.pendingLevels <= 0) { if (tut.n >= S.need) g.addXp(g.xpNeed - g.xp + 0.01); else dropGems(S.need - tut.n); }
      if (tut.t > 6) for (const gem of g.pickups.gems) gem.pull = true; // 못 찾으면 끌어당겨 줌
    } else if (S.id === 'special') {
      spawnMites(dt, 4);
      k = tut.special ? 1 : 0;
    } else if (S.id === 'mode') {
      spawnMites(dt, 4);
      k = p.mode !== tut.mode ? 1 : 0;
    } else if (S.id === 'od') {
      spawnMites(dt, 6);
      if (p.od < 1 && p.odT <= 0) p.od = 1;
      k = p.odT > 0 ? 1 : 0;
    }
    tut.lastX = p.x; tut.lastZ = p.z;
    q('.tb i').style.width = `${Math.min(1, k) * 100}%`;
    if (k >= 1) { if ((tut.doneT = (tut.doneT || 0) + dt) > (S.id === 'mode' || S.id === 'od' ? 1.2 : 0.5)) { tut.doneT = 0; next(); } }
  }

  // ---- 팁 (처음 한 번만) ----
  function tip(id) {
    if (tips[id] || tut) return; // 훈련 중에는 팁 대신 훈련 안내
    tips[id] = 1; store.set('tips', tips);
    tipQ.push(id);
  }
  function showTip(id) {
    const T = TIPS[id];
    tipNow = id; tipT = T.t || 4.5;
    if (T.btn) glow(T.btn); // 새 기능: 그 버튼/슬롯을 반짝여서 어디 있는지 보여 준다
    tipEl.className = 'pix dark' + (T.warn ? ' warn' : '') + (T.tag === 'NEW' ? ' new' : '') + (g.state === 'levelup' ? ' low' : '') + (panel.classList.contains('compact') ? ' compact' : '');
    tipEl.innerHTML = `<img class="px-img" alt="" src="${pixURL(T.icon, 4)}"><div><b>${T.title}</b><p>${T.text}</p></div>${T.keys && (g.pad?.on || !g.touch) ? `<span class="tk">${keyLine(T)}</span>` : ''}`;
    tipEl.hidden = false;
    tipEl.style.animation = 'none'; void tipEl.offsetWidth; tipEl.style.animation = '';
  }

  // 자리 잡기: 보통은 HUD 가운데 방 정보(와 보스 체력) 바로 밑.
  //  낮은 화면(폰 가로)은 기체를 가리지 않게 맨 위 체력 상자와 처치 수 사이 빈칸에 작게
  function layout() {
    const box = (id) => { const el = $(id); return el && !el.hidden && el.offsetParent ? el.getBoundingClientRect() : null; };
    const st = document.body.style, compact = innerHeight < 520;
    panel.classList.toggle('compact', compact); tipEl.classList.toggle('compact', compact);
    // 데스크톱: 아래 줄(무기 슬롯, 스킬 슬롯, 오버드라이브 안내) 바로 위. 패널은 zoom(--uiz) 이 걸려 있어서 화면 px 를 zoom 으로 나눈다
    const z = parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--uiz')) || 1;
    let bot = innerHeight;
    for (const id of ['rack', 'skills']) { const el = $(id); if (el && !el.hidden && el.getClientRects().length) bot = Math.min(bot, el.getBoundingClientRect().top); } // 고정 위치라 offsetParent 가 없다
    // 무기 슬롯과 스킬 슬롯 사이 가운데가 비어 있으면 그 줄까지 내려서 기체 발밑을 가리지 않는다
    const rk = $('rack')?.getBoundingClientRect(), sk = $('skills')?.getBoundingClientRect(), need = (panel.offsetWidth || 220) * z / 2 + 14;
    if (bot < innerHeight && sk?.width && sk.left - innerWidth / 2 > need && innerWidth / 2 - (rk?.right || 0) > need) st.setProperty('--tut-bot', '10px');
    else if (bot < innerHeight) st.setProperty('--tut-bot', `${Math.round((innerHeight - bot + 10) / z)}px`); else st.removeProperty('--tut-bot');
    const hp = box('hpbox'), side = box('side'), xp = box('xprow');
    if (compact && hp && side && side.left - hp.right > 280) {
      st.setProperty('--tut-top', `${Math.round((xp?.bottom || 0) + 4)}px`);
      st.setProperty('--tut-x', `${Math.round((hp.right + side.left) / 2)}px`);
      st.setProperty('--tut-w', `${Math.round(side.left - hp.right - 12)}px`);
      return;
    }
    let top = 0;
    for (const id of ['roombox', 'boss']) { const r = box(id); if (r) top = Math.max(top, r.bottom); }
    for (const k of ['--tut-x', '--tut-w']) st.removeProperty(k);
    if (top) st.setProperty('--tut-top', `${Math.round(top + 10)}px`); else st.removeProperty('--tut-top');
  }

  // ---- 게임에 걸기 ----
  wrap(g, 'startRun', (orig, ...a) => {
    g.rookieRun = life().runs < 2;
    orig(...a);
    tipQ = []; tipNow = null; tipEl.hidden = true; panel.hidden = true; glow(null);
    if (life().runs >= 2) for (const id in FEATS) unlock(id); // 세 번째 출격부터는 아직 못 본 기능도 전부
    if (replay || !store.get('tutorial', 0)) begin();
  });
  wrap(g, 'toHangar', (orig, ...a) => {
    tut = null; replay = false; glow(null); panel.hidden = tipEl.hidden = true; tipQ = []; tipNow = null;
    orig(...a);
    // 첫 출격을 마치고 돌아오면 격납고 고급 탭이 열린다
    if (!feat.hangar && life().runs > 0) { feat.hangar = 1; store.set('feat', feat); g.ui.toast('새 탭 4개 열림', 'i_star'); }
  });
  // 깊이에 맞춰 기능 해금 (방에 들어선 순간)
  wrap(rooms, 'enter', (orig, ...a) => { orig(...a); for (const id in FEATS) if (!feat[id] && rooms.depth >= FEATS[id].depth) unlock(id); });
  wrap(rooms, 'update', (orig, dt) => { orig(dt); if (tut && g.state === 'play') step(dt); });
  wrap(g, 'addXp', (orig, v) => { orig(v); if (tut && tut.steps[tut.i]?.id === 'grow') tut.n++; });
  wrap(g, 'pick', (orig, i) => { const ok = g.state === 'levelup' && g.choices?.[i]; orig(i); if (tut && ok) tut.cardDone = true; });
  wrap(g.weapons, 'special', (orig, ...a) => { const r = orig(...a); if (tut) tut.special = true; return r; });
  wrap(g, 'offerCards', (orig, ...a) => { orig(...a); if (g.choices?.some((c) => c.kind === 'evolve' || c.isEvo)) tip('evo'); });
  wrap(g.pickups, 'salvage', (orig, ...a) => { const n = g.pickups.parts.length; orig(...a); if (g.pickups.parts.length > n) tip('salvage'); });
  wrap(g.pickups, 'drop', (orig, kind, ...a) => { orig(kind, ...a); if (kind === 'crate') tip('crate'); });
  wrap(en, 'spawnMid', (orig, ...a) => { const m = orig(...a); tip('mid'); return m; });
  wrap(rooms, 'openDoors', (orig, ...a) => { orig(...a); tip('door'); });
  wrap(p, 'addOd', (orig, ...a) => { const was = p.od >= 1; orig(...a); if (!was && p.od >= 1) tip('od'); });

  // 매 프레임: 보일지 말지, 팁 시간
  wrap(g, 'update', (orig, dt) => {
    orig(dt);
    const live = g.state === 'play' || g.state === 'levelup' || g.state === 'install' || g.state === 'transition';
    if (tut) {
      panel.hidden = !live;
      // 레벨 업 카드가 떠 있으면 카드 안내로 바꾸고 아래로 내림
      const card = g.state === 'levelup';
      if (card !== panel.classList.contains('low')) {
        panel.classList.toggle('low', card);
        if (card) { q('.tt').textContent = CARD.title; q('p').textContent = CARD.text; q('.tk').innerHTML = keyLine(CARD); q('.tb').hidden = true; glow(null); }
        else if (tut.steps[tut.i]) show(tut.steps[tut.i], tut.i);
      }
    }
    replayBtn.hidden = g.state !== 'hangar';
    if (live && ++frameN % 20 === 1) layout();
    if (!live) { tipEl.hidden = true; if (!tut) panel.hidden = true; return; }
    // 팁은 한 번에 하나, 훈련 안내(완료 표시 포함)가 떠 있으면 기다린다
    //  카드 화면에서는 진화 팁만 (카드 아래에), 나머지는 카드를 고른 뒤로 미룬다
    const cards = g.state === 'levelup';
    tipEl.classList.toggle('low', cards);
    if (cards) {
      if (tipNow !== 'evo' && tipQ.includes('evo')) { if (tipNow) tipQ.unshift(tipNow); tipQ = tipQ.filter((t) => t !== 'evo'); showTip('evo'); }
      tipEl.hidden = tipNow !== 'evo';
      if (tipNow === 'evo' && (tipT -= dt) <= 0) tipNow = null;
      return;
    }
    if (tipNow === 'door' && g.rooms.phase === 'fight') tipT = 0; // 다음 방 싸움이 시작되면 출구 안내는 치운다
    if (tipNow && (tipT -= dt) <= 0) { if (TIPS[tipNow].btn) glow(null); tipNow = null; }
    if (!tipNow && tipQ.length && panel.hidden && $('intro').hidden) showTip(tipQ.shift());
    tipEl.hidden = !tipNow;
  });

  // 테스트용: game.tutorial.reset() 후 출격하면 처음부터
  g.tutorial = {
    get active() { return !!tut; },
    get step() { return tut ? tut.steps[tut.i]?.id : null; },
    reset() { store.set('tutorial', 0); store.set('tips', {}); for (const k in tips) delete tips[k]; },
    skip() { finish(true); },
    feat, // 해금 상태 (읽기용). 새로 시작하는 사람으로 보려면 localStorage 를 지우고 다시 불러오기
  };
  applyLocks();
}
