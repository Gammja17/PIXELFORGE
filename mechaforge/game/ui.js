// UI 연결: HUD, 방 정보/문 표지, 격납고(부품 썸네일), 업그레이드 카드(그림), 결과 화면, 터치 버튼 (진입점)

import { native } from './mobile.js';
import { installGamepad } from './gamepad.js';
import { boot } from './main.js';
import { LEGS, FRAMES, HEADS, PAINTS, HANGAR_PAINTS, SPECIAL_PAINTS, MODULES, partPreview, buildMech } from './parts.js';
import { WEAPONS, weaponName, MAX_LEVEL, EVOLUTIONS, ARCS, ARC_FREE, slotArc } from './weapons.js';
import { computeStats, MODES, STAT_UPS } from './player.js';
import { ZONES, REWARDS, FACTIONS, ZONE_GIMMICK } from './rooms.js';
import { OPS } from './ops.js';
import { pixURL } from './icons.js';
import { Node, Mesh, Material } from '../engine/index.js';
import { RESEARCH, researchCost, exportSave, parseSave, applySave, saveSummary } from './meta.js';
import { THREATS, PILOTS, ACHIEVEMENTS, REWARD_PAINTS, runMods, threatScrapMul, rewardText } from './progress.js';
import { SETS, setProgress, setOf } from './sets.js';
import { applyStatMods } from './runhooks.js';
import { cardImage } from './upgrades.js';
import { chipify, weaponChips, SHORT, EVO_SHORT } from './chips.js';
import { BESTIARY, HINTS } from './bestiary.js';
import { FINAL_BOSSES } from './enemies.js';
import { ARCHETYPES, ARCH_IDS, archUnlocked, archStatMods } from './archetypes.js';
import { GALMURI } from './font-data.js';

// 도트 글꼴 (UI 를 게임 화면의 픽셀 느낌과 맞춘다)
try { const ff = new FontFace('Galmuri', `url(data:font/woff2;base64,${GALMURI})`, { weight: '100 900' }); document.fonts.add(ff); ff.load(); } catch { /* 글꼴 실패 시 기본 글꼴 */ }

const $ = (id) => document.getElementById(id);
const fmt = (t) => `${String(Math.floor(t / 60)).padStart(2, '0')}:${String(Math.floor(t % 60)).padStart(2, '0')}`;
const css = (c) => `rgb(${c.map((v) => Math.round(v * 255)).join(',')})`;
const KIND_KO = { weapon: '무기', module: '몸통 부품', stat: '시스템', heal: '정비' };
// 격납고 주무장 = 시작 무기 (런 중에는 고른 것만 강화 카드로 나온다)
const HANGAR_WEAPONS = ['saber', 'mg', 'shotgun', 'laser', 'missile', 'flamer', 'rod'];

// 잠김 자물쇠 (격납고 가격표)
const LOCK_SVG = '<svg viewBox="0 0 9 10" shape-rendering="crispEdges" aria-hidden="true"><path fill="currentColor" d="M2 0h5v1h1v3h1v6H0V4h1V1h1zm1 2v2h3V2z"/></svg>';

function start() {
  let game;
  const coarse = matchMedia('(pointer: coarse)').matches;
  // UI 크기: 800x450 을 기준으로 큰 화면은 zoom 으로 키운다. 분기 클래스는 zoom 을 뺀 논리 크기 기준
  let uiz = 1;
  const layout = () => {
    const W = innerWidth, H = innerHeight;
    const s = Math.min(W / 800, H / 450);
    uiz = Math.round(Math.min(1.8, s <= 1 ? 1 : 1 + (s - 1) * 0.55) * 10) / 10;
    const lw = W / uiz, lh = H / uiz, cl = document.documentElement.classList;
    document.documentElement.style.setProperty('--uiz', uiz);
    cl.toggle('ui-short', lh <= 520); cl.toggle('ui-vshort', lh <= 410);
    cl.toggle('ui-narrow', lw <= 760); cl.toggle('ui-tiny', lw <= 520);
    cl.toggle('ui-portrait', H > W); cl.toggle('ui-touch', coarse);
  };
  layout();
  addEventListener('resize', () => { layout(); if (!$('boss').hidden) fitBoss(); });
  let bannerT = 0, toastT = 0, frameN = 0, cutT = 0, cutBusy = 0, lowOn = false;
  const introQ = []; let introOn = false;
  const icon = (name, u = 2) => (name ? `<img class="px-img" alt="" src="${pixURL(name, u)}">` : '');
  // [아이콘 + 짧은 값] 줄 (chips.js)
  const chipRow = (chips, u = 2) => (chips?.length ? `<span class="chips">${chips.map(([ic, v, cls]) => `<span class="ch2 ${cls || ''}">${icon(ic, u)}${v}</span>`).join('')}</span>` : '');
  // 적 모습 썸네일: 게임 속 모델을 그대로 그린다
  const enemyThumb = (type) => {
    // 수호자는 몸통 부위로, 최종 보스는 조립된 기체로 그린다
    type = { worm: 'wormHead', crane: 'craneCore', spider: 'spiderBody', hydra: 'hydraHead' }[type] || type;
    const boss = FINAL_BOSSES[type];
    if (boss) return game.thumbs.get('boss-' + type, () => { const n = buildMech(boss.build).root; n.previewYaw = 0.6; return n; }, { size: 56, dots: 56 });
    const M = game?.enemies.meshes[type];
    if (!M) return pixURL('boss', 5);
    return game.thumbs.get('en-' + type, () => {
      const n = new Node();
      n.add(new Mesh(M.body.geometry, new Material({ color: BESTIARY[type]?.tint || [1.1, 1.05, 1.1] })), new Mesh(M.glow.geometry, new Material({ emissive: 1 })));
      for (const q of M.limbs) for (const a of q.at) { const c = n.add(new Mesh(q.geo, new Material({ color: BESTIARY[type]?.tint || [1.1, 1.05, 1.1] }))); c.position = [...a.p]; c.rotation = [0, a.yaw || 0, 0]; if (q.mirror && a.s < 0) c.scale = [-1, 1, 1]; }
      n.previewYaw = 0.6;
      return n;
    }, { size: 56, dots: 56 });
  };
  function nextIntro() {
    const el = $('intro');
    // 팁이 떠 있으면 같은 자리라 기다린다. 전투가 아니면 버린다
    if (introQ.length && $('tuttip') && !$('tuttip').hidden) { introOn = true; el.hidden = true; setTimeout(nextIntro, 600); return; }
    const q = introQ.shift();
    if (!q) { introOn = false; el.hidden = true; return; }
    introOn = true;
    const { B, boss, type } = q, H = HINTS[type];
    el.className = boss ? 'boss' : '';
    el.innerHTML = `<img class="px-img face" alt="" src="${enemyThumb(type)}"><div><b>${B.name}</b>${H ? `<span class="hint">${icon(H[0])}${H[1]}</span>` : ''}</div>`;
    el.hidden = false; el.classList.remove('in'); void el.offsetWidth; el.classList.add('in');
    setTimeout(nextIntro, boss ? 4200 : 3000);
  }
  // ---- 알림 줄 (왼쪽 위, 체력 밑): 아이콘 + 짧은 말. 최대 3줄, 같은 말은 횟수만 올린다. 기체를 절대 가리지 않는다 ----
  const feed = [];
  let feedPush = 0;
  function pushFeed(text, ic) {
    const same = feed.find((f) => f.text === text);
    if (same) { same.n++; same.t = 2.6; same.el.lastChild.textContent = `×${same.n}`; same.el.classList.remove('in'); void same.el.offsetWidth; same.el.classList.add('in'); return; }
    const el = document.createElement('div');
    el.className = 'fl in'; el.innerHTML = `${icon(ic || 'i_star')}<span></span><em></em>`; el.children[1].textContent = text;
    $('feed').appendChild(el);
    feed.push({ text, el, t: 2.6, n: 1 });
    while (feed.length > 3) feed.shift().el.remove();
  }
  function tickFeed(dt) {
    for (let i = feed.length - 1; i >= 0; i--) { const f = feed[i]; f.t -= dt; f.el.classList.toggle('out', f.t < 0.3); if (f.t <= 0) { f.el.remove(); feed.splice(i, 1); } }
  }
  // 위쪽에 있는 판(HUD, 폰의 무기 칸과 훈련/팁 판) 중 가로로 [x0, x1] 과 겹치는 것들의 아래 끝 (화면 px)
  const topEdge = (ids, x0 = -1e9, x1 = 1e9) => {
    let t = $('hud').hidden ? 0 : $('hud').getBoundingClientRect().bottom;
    for (const id of ids) { const el = $(id); if (!el || el.hidden) continue; const r = el.getBoundingClientRect(); if (r.height && r.top < innerHeight * 0.5 && r.right > x0 && r.left < x1) t = Math.max(t, r.bottom); }
    return t;
  };
  // 보스 체력 막대: 좁은 가로 화면에서 내 체력/오른쪽 단추와 겹치면 그 사이 빈자리에 맞춘다
  const fitBoss = () => {
    const el = $('boss'); el.style.left = el.style.width = '';
    const b = el.getBoundingClientRect(), h = $('hpbox').getBoundingClientRect(), r = $('side').getBoundingClientRect();
    const L = h.right + 6, R = r.left - 6;
    if (b.top >= Math.max(h.bottom, r.bottom) - 2 || (b.left >= L && b.right <= R) || R - L < 90) return; // 아래 줄에 있거나 안 겹침
    const w = Math.min(b.width, R - L), x = Math.max(L + w / 2, Math.min(R - w / 2, innerWidth / 2));
    el.style.left = `${x / uiz}px`; el.style.width = `${w / uiz}px`;
  };
  const clearFeed = () => { for (const f of feed) f.el.remove(); feed.length = 0; bannerQ.length = 0; };
  const FIELD = new Set(['play', 'install', 'levelup', 'transition', 'dying']);
  // ---- 띠 배너 (위쪽): 한 번에 하나, 적어도 0.9초는 보이고 다음 것으로 ----
  const bannerQ = [];
  function showBanner({ text, warn, ic }) {
    const b = $('banner');
    b.innerHTML = `${icon(ic, 3)}<span></span>`; b.lastChild.textContent = text;
    b.classList.toggle('warn', warn); b.hidden = false;
    b.style.animation = 'none'; void b.offsetWidth; b.style.animation = '';
    bannerT = warn ? 2.2 : 1.7; bannerAge = 0;
  }
  let bannerAge = 9;
  $('hpicon').src = pixURL('heart', 2); $('killicon').src = pixURL('i_skull', 2); $('chipicon').src = pixURL('i_gear', 2);
  for (const [id, ic] of [['dashicon', 'i_dash'], ['skipicon', 'i_dash'], ['spicon', 'i_burst'], ['odicon', 'i_od']]) $(id).src = pixURL(ic, 3);
  for (const [id, ic] of [['bdash', 'i_dash'], ['bsp', 'i_burst'], ['bod', 'i_od'], ['batk', 'i_dmg']]) $(id).src = pixURL(ic, 4);
  const cutQueue = [];
  const doorEls = new Map();

  const ui = {
    banner(text, warn = false, ic = null) {
      if (!text) return;
      const q = { text, warn, ic };
      if (bannerT > 0 && bannerAge < 0.9) { bannerQ.push(q); if (bannerQ.length > 3) bannerQ.shift(); } else showBanner(q);
    },
    toast(text, ic = null) { if (FIELD.has(game?.state)) { pushFeed(text, ic); return; } const t = $('toast'); t.textContent = text; t.hidden = false; toastT = 1.6; },
    // 적 소개 카드: 처음 만난 적/보스의 컨셉, 공략, 노획 부품 (차례로 하나씩)
    enemyIntro(type, boss = false) {
      const B = BESTIARY[type];
      if (!B) return;
      if (introQ.length > 2) introQ.shift();
      introQ.push({ B, boss, type });
      if (!introOn) nextIntro();
    },
    hurtFlash() { const h = $('hurt'); h.classList.add('on'); setTimeout(() => h.classList.remove('on'), 200); },
    fade(on) { $('fade').classList.toggle('on', on); if (on) introQ.length = 0; }, // 지난 방의 적 소개가 다음 방까지 밀리지 않게
    bossBar(k, name) {
      const was = $('boss').hidden; $('boss').hidden = k <= 0;
      $('hud').classList.toggle('bossing', k > 0); document.body.classList.toggle('bossing', k > 0);
      if (name) $('bossname').textContent = name;
      if (k > 0 && was) fitBoss();
      $('bossfill').style.width = `${Math.max(0, k) * 100}%`;
    },
    roomInfo(rooms) {
      // 조작 안내 막대는 처음 두 방까지만 (그 뒤엔 화면만 가림)
      const Z = ZONES[rooms.zone];
      const O = OPS[rooms.op];
      $('roomname').textContent = `${Z.name} ${O?.name || REWARDS[rooms.reward]?.name || ''}`; // 화면 낭독기용
      const boss = rooms.reward === 'boss' || rooms.reward === 'guardian';
      $('opicon').src = pixURL(O?.icon || (boss ? 'boss' : REWARDS[rooms.reward]?.icon || 'part'), 2); $('opicon').dataset.base = O?.icon || '';
      $('oprow').style.setProperty('--oc', O?.color || (boss ? 'var(--pink)' : 'var(--accent)'));
      $('rwicon').hidden = !O; if (O) $('rwicon').src = pixURL(REWARDS[rooms.reward]?.icon || 'part', 2);
      $('optext').textContent = '';
      const path = $('roompath');
      path.innerHTML = '';
      for (let i = 0; i <= rooms.last; i++) {
        const el = document.createElement('i');
        if (i < rooms.depth) el.className = 'done';
        else if (i === rooms.depth) el.className = 'now';
        else if (i === rooms.last) el.className = 'boss';
        path.appendChild(el);
      }
      for (const el of doorEls.values()) el.remove();
      doorEls.clear();
    },
    onStart() {
      for (const id of ['hangar', 'result', 'paused', 'levelup', 'achv', 'credits', 'savebox', 'setbox', 'bayframe', 'title', 'story', 'station']) $(id).hidden = true;
      $('hud').hidden = false; $('boss').hidden = true;
      $('pad').hidden = !coarse; $('skills').hidden = coarse; 
      $('view').focus();
    },
    // 타이틀: 뒤에서는 자동 전투가 돈다 (prologue.js)
    onTitle() {
      ui.onStart(); $('hangar').hidden = true; $('title').hidden = false; showResume();
      setTimeout(() => $('tstart').focus({ preventScroll: true, focusVisible: false }), 50);
    },
    onHangar() {
      showResume();
      for (const id of ['hud', 'result', 'paused', 'setbox', 'credits', 'levelup', 'pad', 'skills', 'banner', 'skip', 'combo', 'cutin', 'station', 'rack', 'intro']) $(id).hidden = true;
      $('title').hidden = $('story').hidden = true; $('hangar').hidden = false; $('bayframe').hidden = false;
      for (const el of doorEls.values()) el.remove();
      doorEls.clear();
      renderHangar();
    },
    levelUp(choices, title) {
      $('luttl').textContent = title;
      const box = $('cards');
      box.innerHTML = '';
      choices.forEach((c, i) => {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'card'; b.dataset.kind = c.kind;
        // 무기 카드는 그 무기의 대표 색 (게임 속 탄 색과 같다)
        const wc = (c.kind === 'weapon' || c.kind === 'evolve') && WEAPONS[c.id]?.color;
        if (wc) b.style.setProperty('--cc', `rgb(${wc.map((v) => Math.round(v * 255)).join(',')})`);
        // 그림 → 이름 → 효과(아이콘 + 값) → 레벨 칸. 글은 새 부품일 때만 한 줄
        const max = c.kind === 'weapon' ? MAX_LEVEL : c.kind === 'module' ? MODULES[c.id]?.max : c.kind === 'stat' ? STAT_UPS[c.id]?.max : 0, from = c.from || 0;
        const badge = c.isEvo ? '<span class="badge evo">진화</span>' : c.isNew ? '<span class="badge">새 부품</span>' : max && c.level >= max ? '<span class="badge max">최대</span>' : '';
        const pipsHtml = max ? `<span class="lvpips">${Array.from({ length: max }, (_, k) => `<i class="${k < from ? 'on' : k < c.level ? 'up' : ''}"></i>`).join('')}</span>` : '';
        const man = c.kind === 'weapon' && c.slot?.startsWith('arm') && WEAPONS[c.id].prefer === 'arm';
        b.setAttribute('aria-label', `${i + 1}번: ${c.name}. ${c.desc}`); b.title = c.desc;
        b.innerHTML = `<div class="art"><img class="px-img" alt="" src="${c.img}">${coarse ? '' : `<kbd class="ckey">${i + 1}</kbd>`}${man ? `<span class="tag" title="직접 조작">${icon('i_mouseL', 2)}</span>` : ''}${badge}</div>`
          + `<div class="cbody"><b class="cname">${c.name}</b>${c.line ? `<span class="line">${c.line}</span>` : ''}${chipRow(c.chips, 3)}<div class="lvrow">${pipsHtml}${setLine(c)}</div></div>`;
        b.addEventListener('click', () => game.pick(i));
        box.appendChild(b);
      });
      $('levelup').hidden = false; $('pad').hidden = true; $('banner').hidden = true; $('toast').hidden = true;
      setTimeout(() => box.firstChild?.focus({ preventScroll: true, focusVisible: false }), 50);
    },
    closeLevelUp() { $('levelup').hidden = true; $('pad').hidden = !coarse; $('view').focus(); },
    pause(v) {
      $('paused').hidden = !v;
      if (!v) $('credits').hidden = $('setbox').hidden = true; // 일시정지에서 연 크레딧은 같이 닫는다
      document.body.classList.toggle('paused', !!v);
      $('pausenote').hidden = !game.resume.load() || !!game.prologue.state;
      if (v) $('pausebuild').dataset.chips = game.chips || 0;
      if (!v) $('view').focus();
      if (v) renderSets($('pausesets'));
      if (v) {
        // 지금 기체: 무기와 부품을 그림 + 레벨 칸으로, 경로는 구역 이름만
        const R = game.rooms, cur = Math.floor(Math.max(0, R.depth) / 3), A = ARCHETYPES[game.arch], mods = game.player.loadout.modules || {};
        const cell = (kind, id, lv, max, name, evo) => `<span class="pcell" title="${name}"><img class="px-img" alt="${name}" src="${cardImage(game, { kind, id })}">${evo ? icon('i_star', 2) : `<span class="lvpips">${Array.from({ length: max }, (_, k) => `<i class="${k < lv ? 'on' : ''}"></i>`).join('')}</span>`}</span>`;
        $('pausebuild').innerHTML = `<span class="proute">${A ? `<b>${A.name}</b>` : ''}${R.zones.map((z, i) => `<em class="${i === cur ? 'now' : i < cur ? 'done' : ''}">${i <= cur ? ZONES[z]?.name : '?'}</em>`).join('▸')}▸<em class="boss">${FINAL_BOSSES[R.bossKind]?.short || '타이탄'}</em><span class="ch2">${icon('i_gear', 2)}${game.chips || 0}</span></span>`
          + `<span class="pcells">${game.weapons.list.map((w) => cell(w.evo ? 'evolve' : 'weapon', w.id, w.level, MAX_LEVEL, weaponName(w), w.evo)).join('')}${Object.entries(mods).filter(([, v]) => v).map(([id, v]) => cell('module', id, v, MODULES[id].max, MODULES[id].name)).join('')}</span>`;
      }
    },
    result(s) {
      // 설명서 마지막 장: 이번에 조립한 기체 그림 + 완성/대파 도장. 숫자는 셋만
      $('restitle').textContent = s.win ? `${s.bossName || '타이탄'} 격파!` : `${s.zone}에서 멈췄다`;
      $('resstamp').textContent = s.win ? '완성' : '대파'; $('resstamp').className = s.win ? 'win' : '';
      const big = (n) => (n >= 1e6 ? `${(n / 1e6).toFixed(1)}M` : n >= 1e4 ? `${Math.round(n / 1e3)}K` : `${Math.round(n)}`);
      try { $('respic').src = game.thumbs.render(buildMech(game.player.loadout).root, 168, 84, 0.6); $('respic').hidden = false; } catch { $('respic').hidden = true; }
      $('resscrap').innerHTML = `${icon('i_gear', 3)}고철 +${s.scrap + s.bonus}<small>모은 고철 ${s.total}</small>`;
      const rows = [['i_door', '방', `${s.win ? s.last + 1 : s.depth}/${s.last + 1}`], ['i_skull', '처치', big(s.kills)], ['i_clock', '시간', fmt(s.time)]];
      if (s.threat) rows.push(['i_warn', s.newBest ? '위협 신기록' : '위협', s.threat]);
      $('resstats').innerHTML = rows.map(([ic, k, v]) => `<div class="stat"><img class="px-img" alt="" src="${pixURL(ic, 2)}"><b>${v}</b><span>${k}</span></div>`).join('');
      // 무기별 초당 피해 (상위 6개): 무기 그림 + 막대
      const top = s.dps.filter((q) => q.dps >= 1).slice(0, 4), max = top[0]?.dps || 1;
      const pic = (id) => { const w = game.weapons.get(id) || WEAPONS[id]; return w ? `<img class="px-img" alt="" src="${cardImage(game, { kind: w.evo ? 'evolve' : 'weapon', id })}">` : `<span class="ph">${icon(id === 'dash' ? 'i_dash' : id === 'escort' ? 'i_beacon' : 'i_burst', 2)}</span>`; };
      $('resdps').innerHTML = top.map((q) => `<div class="dpsrow">${pic(q.id)}<span>${q.name}</span><b>${Math.round(q.share * 100)}%</b><i><em style="width:${(q.dps / max) * 100}%"></em></i></div>`).join('');
      $('resach').innerHTML = s.achieved.map((a) => `<div class="achnew"><img class="px-img" alt="" src="${pixURL('trophy', 3)}"><div><b>${a.name}</b><small>${a.reward}</small></div></div>`).join('');
      // 새로 열린 기체 계열 알림
      let seen = []; try { seen = JSON.parse(localStorage.getItem('mechaforge.archSeen') || '[]'); } catch { /* 무시 */ }
      const fresh = ARCH_IDS.filter((id) => archUnlocked(game, id) && ARCHETYPES[id].unlock && !seen.includes(id));
      if (fresh.length) { try { localStorage.setItem('mechaforge.archSeen', JSON.stringify([...seen, ...fresh])); } catch { /* 무시 */ } $('resach').innerHTML += fresh.map((id) => `<div class="achnew"><img class="px-img" alt="" src="${pixURL(ARCHETYPES[id].icon, 3)}"><div><b>새 계열: ${ARCHETYPES[id].name}</b><small>${ARCHETYPES[id].rule}</small></div></div>`).join(''); }
      $('result').hidden = false;
      $('pad').hidden = true; $('skills').hidden = true; $('banner').hidden = true;
      setTimeout(() => $('retry').focus({ preventScroll: true, focusVisible: false }), 50);
    },
    // Enter 출격: 업적 창이 열려 있거나 방금 Enter 로 닫았으면 무시
    launch() { if (['achv', 'credits', 'savebox', 'setbox'].every((id) => $(id).hidden) && performance.now() - achClosedAt > 300) game.resume.start() || game.startRun(); },
    comboMilestone(m) { /* 숫자만 크게 */ const c = $('combo'); c.classList.remove('pop'); void c.offsetWidth; c.classList.add('pop', 'big'); setTimeout(() => c.classList.remove('big'), 600); },
    comboEnd() { $('combo').classList.add('fade'); },
    // 컷인: 화면을 가로지르는 띠 + 큰 글자 (진화, 오버드라이브)
    // 정비 드론 기지
    station(open) {
      $('station').hidden = !open;
      $('pad').hidden = open || !coarse;
      if (open) renderStation();
    },
    cutin(eng, ko, img, kind) {
      // 여러 개가 겹치면 순서대로 보여 준다
      if (performance.now() < cutBusy) { cutQueue.push([eng, ko, img, kind]); return; }
      cutBusy = performance.now() + 1350;
      setTimeout(() => { cutBusy = 0; const n = cutQueue.shift(); if (n) ui.cutin(...n); }, 1350);
      const el = $('cutin');
      el.className = kind; el.hidden = false;
      el.innerHTML = `${img ? `<img class="px-img" alt="" src="${img}">` : ''}<b>${ko}</b>`;
      void el.offsetWidth; el.classList.add('go');
      clearTimeout(cutT); cutT = setTimeout(() => { el.hidden = true; }, 1300);
    },
    frame(g) {
      const dt = 1 / 60;
      tickFeed(dt);
      if (g.frame % 60 === 0 && !$('boss').hidden && document.documentElement.classList.contains('ui-narrow')) fitBoss(); // 처치 수 자릿수가 늘면 다시
      bannerAge += dt;
      if (bannerT > 0 && (bannerT -= dt) <= 0) $('banner').hidden = true;
      if (bannerQ.length && (bannerT <= 0 || bannerAge > 0.9)) showBanner(bannerQ.shift());
      // 배너는 HUD(보스 체력 막대 포함) 바로 밑. banner 는 zoom 이 걸려 있어서 px 를 uiz 로 나눈다
      if (bannerT > 0) { const bw = $('banner').getBoundingClientRect(), hb = topEdge(['rack', 'tut', 'tuttip'], bw.left, bw.right); $('banner').style.top = `${(hb + 8) / uiz}px`; }
      if (toastT > 0 && (toastT -= dt) <= 0) $('toast').hidden = true;
      // 알림은 아래 줄(무기/스킬 슬롯, 오버드라이브 안내, 튜토리얼/팁) 위에 쌓는다. 없으면 CSS 기본 자리
      if (toastT > 0) {
        let b = innerHeight;
        for (const id of ['rack', 'skills', 'tut', 'tuttip', 'dashbtn']) { const el = $(id); if (el && !el.hidden && el.getClientRects().length) { const t = el.getBoundingClientRect().top; if (t > innerHeight * 0.5) b = Math.min(b, t); } } // 폰은 무기 칸이 위에 있다
        $('toast').style.bottom = b < innerHeight ? `${(innerHeight - b + 8) / uiz}px` : '';
      }
      // 알림 줄: 위쪽 판(보스 체력, 무기 칸이 위에 있는 폰)과 겹치지 않게 그 아래로
      if (feed.length) {
        let ft = topEdge(['rack', 'tut', 'tuttip']) + 6;
        // 띠 배너와 겹치면 배너 아래로 (배너가 사라져도 줄이 남아 있는 동안은 자리를 유지해 덜컹거리지 않게)
        if (bannerT > 0) { const b = $('banner').getBoundingClientRect(), fr = $('feed').getBoundingClientRect(); if (fr.right > b.left && ft < b.bottom && ft + fr.height > b.top) feedPush = b.bottom + 4; }
        ft = Math.max(ft, feedPush);
        $('feed').style.top = `${ft / uiz}px`;
      } else feedPush = 0;
      $('skip').hidden = g.state !== 'install';
      const s = g.engine.input.stick;
      $('stick').hidden = !s.active || g.state !== 'play';
      if (s.active) {
        $('stick').style.transform = `translate(${s.ox - 56}px, ${s.oy - 56}px)`;
        $('knob').style.transform = `translate(${s.x * 40}px, ${-s.y * 40}px)`;
      }
      $('callouts').hidden = g.state !== 'hangar';
      $('view').classList.toggle('grab', g.state === 'hangar');
      const p = g.player;
      // 체력 30% 미만: 체력 막대 깜빡임 + 화면 가장자리 붉게
      const low = (g.state === 'play' || g.state === 'install') && p.hp > 0 && p.hp < p.stats.maxHp * 0.3;
      if (low !== lowOn) { lowOn = low; $('hpbox').classList.toggle('low', low); $('lowhp').classList.toggle('on', low); }
      if (g.state === 'hangar') { if (feed.length) clearFeed(); drawCallouts(g); return; }
      drawDoors(g); drawPins(g); drawRack(g);
      const cb = $('combo');
      if (g.combo >= 5 && g.comboT > 0) {
        cb.hidden = false; cb.classList.remove('fade');
        if (cb.dataset.n !== String(g.combo)) { cb.dataset.n = g.combo; cb.firstChild.textContent = g.combo; cb.classList.remove('pop'); void cb.offsetWidth; cb.classList.add('pop'); }
        cb.lastChild.style.width = `${(g.comboT / 1.6) * 100}%`;
        cb.style.setProperty('--heat', Math.min(1, g.combo / 150));
      } else if (!cb.classList.contains('fade')) cb.hidden = true;
      const hpW = `${Math.max(0, p.hp / p.stats.maxHp) * 100}%`;
      $('hpfill').style.width = hpW; $('hplag').style.width = hpW;
      $('xpfill').style.width = `${Math.min(1, g.xp / g.xpNeed) * 100}%`;
      const sp = g.weapons.specialT / p.stats.specialCd;
      $('sppip').style.height = `${Math.max(0, sp) * 100}%`;
      $('spline').classList.toggle('ready', sp <= 0);
      $('spbtn').querySelector('i').style.height = `${sp * 100}%`;
      const md = p.mode;
      if ($('modeline').dataset.m !== md) { $('modeline').dataset.m = md; $('modeline').className = 'sk ' + md; $('modeicon').src = pixURL('i_' + md, 3); $('modebtnicon').src = pixURL('i_' + md, 3); $('modeline').title = MODES[md].name; }
      const odOn = p.odT > 0, odFull = p.od >= 1 && !odOn;
      $('odpip').firstChild.style.height = `${(odOn ? p.odT / 8 : p.od) * 100}%`;
      $('odline').classList.toggle('full', odFull); $('odline').classList.toggle('on', odOn);
      $('odbtn').hidden = !coarse || !odFull || g.state !== 'play';
      const R = g.rooms, oi = R.opInfo?.(), timed = !oi && R.phase === 'fight' && R.duration > 0;
      $('roomtime').hidden = !timed && !oi;
      if (oi) $('roomtime').firstChild.style.width = `${oi[0] * 100}%`;
      else if (timed) $('roomtime').firstChild.style.width = `${Math.min(1, R.roomT / R.duration) * 100}%`;
      if ((frameN & 7) === 0) {
        const done = !oi && R.phase !== 'fight' && $('opicon').dataset.base;
        $('optext').textContent = oi ? oi[1] : '';
        if (oi || done) { const want = pixURL(done ? 'i_ok' : oi[2] || $('opicon').dataset.base, 2); if ($('opicon').src !== want) $('opicon').src = want; }
      }
      if (++frameN % 6) return;
      $('chipline').lastChild.textContent = g.chips || 0; $('chipline').hidden = !(g.chips > 0);
      $('hptext').textContent = `${Math.max(0, Math.ceil(p.hp))} / ${Math.round(p.stats.maxHp)}`;
      $('odkey').textContent = odOn ? Math.ceil(p.odT) : '';
      $('xplv').textContent = `LV ${g.level}`;
      $('kills').lastChild.textContent = g.stats.kills;
      $('spline').title = g.weapons.specialName;
      const wrap = $('pipwrap');
      if (wrap.children.length !== p.stats.dashCharges) wrap.innerHTML = '<span class="pip"><i></i></span>'.repeat(p.stats.dashCharges);
      [...wrap.children].forEach((el, i) => { el.firstChild.style.width = i < p.charges ? '100%' : i === p.charges ? `${(p.chargeT / p.stats.dashCd) * 100}%` : '0%'; el.classList.toggle('full', i < p.charges); });
      $('shieldpip').hidden = !p.stats.shieldCd;
      $('shieldpip').classList.toggle('off', !p.shieldReady);
      $('dashline').classList.toggle('ready', p.charges > 0);
    },
  };

  // ---- 세트 표시 ----
  function setLine(c) {
    const s = setOf(c.kind === 'module' ? 'module' : c.kind === 'weapon' || c.kind === 'evolve' ? 'weapon' : '', c.id);
    if (!s) return '';
    const prog = setProgress(game.player.loadout, game.weapons.list)[s];
    return `<span class="setline" title="세트 ${SETS[s].name}">${icon('i_star', 2)}${prog.map((v) => `<i class="${v ? 'on' : ''}"></i>`).join('')}</span>`;
  }
  // 세트: 부품 그림 3개. 가진 것은 밝게, 없는 것은 어둡게
  function renderSets(box) {
    const g = game, prog = setProgress(g.player.loadout, g.weapons.list), on = g.player.loadout.sets || [];
    box.className = 'sets';
    box.innerHTML = Object.entries(SETS).map(([k, S]) => `<div class="set${on.includes(k) ? ' on' : ''}" title="${S.desc}"><b>${on.includes(k) ? icon('i_star', 2) : ''}${S.name}</b><span class="sp">${S.parts.map(([kind, id], i) => `<img class="px-img${prog[k][i] ? ' got' : ''}" alt="${(kind === 'weapon' ? WEAPONS : MODULES)[id].name}" title="${(kind === 'weapon' ? WEAPONS : MODULES)[id].name}" src="${cardImage(g, { kind, id })}">`).join('')}</span></div>`).join('');
  }
  // ---- 정비 기지 화면 ----
  function renderStation() {
    const g = game;
    $('stchips').innerHTML = `${icon('i_gear', 2)}${g.chips || 0}`; $('stchips').title = '정비 포인트';
    const box = $('stparts'), scroll = box.scrollTop; box.innerHTML = '';
    const paint = g.player.loadout.paint;
    for (const q of g.stationParts()) {
      const row = document.createElement('div'); row.className = 'strow';
      const pk = q.evo ? 'evolve' : q.kind;
      const img = g.thumbs.get(`st-${pk}-${q.id}-${paint}`, () => partPreview(pk, q.id, paint), { size: 44, dots: 22, ...(q.kind === 'weapon' ? { yaw: Math.PI / 2 + 0.4 } : {}) });
      // 이름 + 레벨 칸, 다음 단계 효과. 버튼은 아이콘 + 값
      const next = q.evo ? null : q.canEvolve ? weaponChips(q.id, q.level, 'evo', 3) : q.level < q.max ? (q.kind === 'weapon' ? weaponChips(q.id, q.level, q.level + 1) : MODULES[q.id].fx(1, q.level + 1)) : null;
      const want = q.kind === 'weapon' && !q.evo && q.need && q.level >= q.max && !q.canEvolve;
      row.innerHTML = `<img class="px-img" alt="" src="${img}"><div><b>${q.name}${q.evo ? icon('i_star', 2) : `<span class="lvpips">${Array.from({ length: q.max }, (_, k) => `<i class="${k < q.level ? 'on' : k === q.level ? 'up' : ''}"></i>`).join('')}</span>`}</b>${want ? `<span class="chips"><span class="ch2">${icon('i_star', 2)}진화 =</span><img class="px-img mini" alt="" src="${cardImage(g, { kind: 'module', id: q.need })}"><span class="ch2">${MODULES[q.need].name}</span></span>` : chipRow(next)}</div><div class="acts"></div>`;
      const acts = row.querySelector('.acts');
      const btn = (label, ic, val, cls, fn) => { const b = document.createElement('button'); b.type = 'button'; b.className = 'btn ' + cls; b.innerHTML = `${label}<span class="ch2">${icon('i_gear', 2)}${val}</span>`; b.addEventListener('click', fn); acts.appendChild(b); };
      if (q.canEvolve) btn('진화', 'i_star', -2, 'evo', () => { if (g.stationAct('evo', q.kind, q.id)) ui.cutin('EVOLUTION', q.name, img, 'evo'); renderStation(); });
      else if (!q.evo && q.level < q.max) btn('강화', 'i_ok', -1, '', () => { g.stationAct('up', q.kind, q.id); renderStation(); });
      btn(confirmScrap === q.kind + q.id ? '확인' : '분해', 'i_break', `+${q.level + (q.evo ? 2 : 0)}`, confirmScrap === q.kind + q.id ? 'scrap sure' : 'scrap', () => {
        if (confirmScrap !== q.kind + q.id) { confirmScrap = q.kind + q.id; renderStation(); return; }
        confirmScrap = null; g.stationAct('scrap', q.kind, q.id); renderStation();
      });
      box.appendChild(row);
    }
    if (!box.children.length) box.innerHTML = '<p class="note">장착된 부품이 없어요.</p>';
    box.scrollTop = scroll; // 누른 줄이 그 자리에 남게
    renderSets($('stsets'));
  }
  let confirmScrap = null;

  // 출구 문 위의 보상 표지 (하데스처럼 다음 방 보상을 미리 보여줌)
  // ---- 무기 슬롯 (아머드코어식): 장착 자리, 무기 그림, 레벨, 재장전 막대. 쏘는 순간 그 칸이 번쩍 ----
  const MORDER = ['armR', 'armL', 'shR', 'shL', 'back', 'hpR', 'hpL'];
  let rackKey = '', rackEls = [];
  function drawRack(g) {
    const box = $('rack'), on = g.state === 'play' || g.state === 'install';
    box.hidden = !on;
    if (!on) return;
    const ws = [...g.weapons.list].sort((a, b) => MORDER.indexOf(a.slot) - MORDER.indexOf(b.slot));
    const key = ws.map((w) => `${w.id}${w.level}${w.evo ? 'E' : ''}${w.slot}`).join('|');
    if (key !== rackKey) {
      rackKey = key; box.innerHTML = '';
      rackEls = ws.map((w) => {
        const W = WEAPONS[w.id], c = W.color || [1, 1, 1], el = document.createElement('div');
        el.className = 'rslot'; el.style.setProperty('--c', `rgb(${c.map((v) => Math.round(v * 255)).join(',')})`);
        const man = W.prefer === 'arm' && w.slot.startsWith('arm');
        el.title = `${weaponName(w)} Lv ${w.level}`;
        el.innerHTML = `<div class="in"><img class="px-img" alt="${W.name}" src="${cardImage(g, { kind: w.evo ? 'evolve' : 'weapon', id: w.id })}">${man ? `<img class="px-img man" alt="직접 조작" src="${pixURL('i_mouseL', 1)}">` : ''}`
          + `<span class="lvp">${w.evo ? icon('i_star', 1) : Array.from({ length: MAX_LEVEL }, (_, k) => `<i class="${k < w.level ? 'on' : ''}"></i>`).join('')}</span><span class="cd"><i></i></span><span class="evo"></span></div>`;
        box.appendChild(el);
        return { el, w, bar: el.querySelector('.cd i'), evo: el.querySelector('.evo') };
      });
    }
    for (const r of rackEls) {
      const w = r.w, W = WEAPONS[w.id], L = W.levels[Math.min(W.levels.length, w.level) - 1] || {};
      const k = W.passive ? 1 : w.id === 'funnel' ? 1 : L.cd ? Math.max(0, Math.min(1, 1 - (w.cd || 0) / L.cd)) : 1;
      r.bar.style.width = `${Math.round(k * 100)}%`;
      r.el.classList.toggle('fire', g.time - (w.fireT ?? -9) < 0.12);
      r.el.classList.toggle('ready', k >= 1);
      r.el.classList.toggle('oc', g.time - (w.ocT ?? -9) < 0.15);
      // 최대 레벨: 진화에 필요한 모듈 (있으면 진화 대기)
      const E = EVOLUTIONS[w.id], need = E && !w.evo && w.level >= MAX_LEVEL ? E.need : null, has = need && (g.player.loadout.modules || {})[need];
      const et = need ? (has ? 'EVO' : need) : '';
      if (r.et !== et) {
        r.et = et; r.el.classList.toggle('evoready', !!has); r.el.classList.toggle('evowant', !!need && !has);
        // 최대 레벨: 진화에 필요한 부품 그림 (+ 부품), 있으면 별
        r.evo.innerHTML = !et ? '' : has ? icon('i_star', 1) : `+<img class="px-img" alt="${MODULES[need]?.name}" src="${cardImage(g, { kind: 'module', id: need })}">`;
      }
    }
  }

  // 작전 목표 표지 (거점, 비콘, 황금 드론): 화면 밖이면 가장자리에 화살표로
  const pinEls = [];
  function drawPins(g) {
    const list = g.state === 'play' ? g.rooms.pins?.() || [] : [], dpr = g.engine.dpr, W = innerWidth, H = innerHeight;
    while (pinEls.length < list.length) { const el = document.createElement('div'); el.className = 'pin'; $('doors').appendChild(el); pinEls.push(el); }
    pinEls.forEach((el, i) => {
      const q = list[i];
      el.hidden = !q;
      if (!q) return;
      const s = g.project([q.x, q.y, q.z]);
      if (!s) { el.hidden = true; return; }
      const x = s[0] / dpr, y = s[1] / dpr, m = 22, cx = Math.min(W - m, Math.max(m, x)), cy = Math.min(H - m, Math.max(m + 60, y));
      const edge = cx !== x || cy !== y;
      el.style.setProperty('--c', q.color);
      el.textContent = edge ? (Math.abs(cy - y) > Math.abs(cx - x) ? (y < cy ? '▲' : '▼') : (x < cx ? '◀' : '▶')) : (q.label ? `▼ ${q.label}` : '▼');
      el.classList.toggle('edge', edge);
      el.style.transform = `translate(${Math.round(cx)}px, ${Math.round(cy)}px) translate(-50%, -100%)`;
    });
  }
  function drawDoors(g) {
    const R = g.rooms, dpr = g.engine.dpr;
    const show = (g.state === 'play' || g.state === 'install' || g.state === 'levelup') && R.doors?.length && R.phase !== 'fight' && !g.tutorial?.active; // 훈련 중엔 아직 못 가는 문을 감춘다
    const seen = new Set();
    // 표지가 HUD(위쪽 패널) 밑으로만 오게: HUD 아래 끝을 위쪽 한계로
    const hudB = show && !$('hud').hidden ? $('hud').getBoundingClientRect().bottom : 0;
    // 배너(출구 개방 등)가 떠 있는 동안 겹치는 표지는 옅게 (자리를 옮기면 기체를 가린다)
    const bn = show && !$('banner').hidden ? $('banner').getBoundingClientRect() : null;
    if (show) for (const d of R.doors) {
      const far = d.side === 'W' || d.side === 'S';
      const s = g.project([d.x, far ? 3.8 : 1.8, d.z]);
      if (!s) continue;
      const key = R.depth + d.side;
      seen.add(key);
      let el = doorEls.get(key);
      if (!el) {
        const rw = REWARDS[d.reward];
        el = document.createElement('div');
        el.className = 'door' + (d.reward === 'boss' ? ' boss' : '');
        const O = OPS[d.op];
        const ZN = d.zone && ZONES[d.zone];
        // 보상 그림 크게 + 작전 그림. 글은 이름만 (구역이 바뀌는 문은 구역 이름)
        const nm = d.reward === 'boss' ? FINAL_BOSSES[R.bossKind]?.short || rw.name : rw.name;
        el.title = `${nm}: ${rw.desc}`;
        el.innerHTML = `<img class="px-img big" alt="" src="${pixURL(rw.icon, 4)}"><b>${nm}</b>${O ? `<em class="opt" style="--c:${O.color}">${icon(O.icon, 2)}${O.name}</em>` : ''}${ZN ? `<i class="zonetag">${ZN.name}</i>` : ''}`;
        $('doors').appendChild(el);
        doorEls.set(key, el);
      }
      // 화면 밖이면 가장자리에 붙여서 방향을 알려준다
      const W = innerWidth, H = innerHeight, hw = (el.offsetWidth * uiz) / 2 + 6, top = hudB + el.offsetHeight * uiz + 8;
      let x = s[0] / dpr, y = s[1] / dpr;
      const cx = Math.min(W - hw, Math.max(hw, x)), low = coarse ? topEdge(['rack', 'tuttip'], cx - hw, cx + hw) + el.offsetHeight * uiz + 8 : 0, cy = Math.min(H - 8, Math.max(top, low, y));
      const edge = cx !== x || cy !== y;
      el.classList.toggle('edge', edge);
      el.dataset.dir = edge ? (Math.abs(cy - y) > Math.abs(cx - x) ? (y < cy ? '▲' : '▼') : (x < cx ? '◀' : '▶')) : '';
      el.style.transform = `translate(${Math.round(cx)}px, ${Math.round(cy)}px) scale(${uiz}) translate(-50%, -100%)`;
      const ew = el.offsetWidth * uiz, eh = el.offsetHeight * uiz;
      const under = bn && cx + ew / 2 > bn.left && cx - ew / 2 < bn.right && cy > bn.top && cy - eh < bn.bottom;
      el.style.opacity = under ? 0.15 : d.open ? 1 : 0.55;
    }
    for (const [k, el] of doorEls) if (!seen.has(k)) { el.remove(); doorEls.delete(k); }
  }

  try {
    game = boot($('view'), $('fx'), ui);
  } catch (e) {
    $('error').hidden = false; $('hangar').hidden = true;
    $('error-msg').textContent = e.message;
    console.error(e);
    return;
  }
  window.game = game;
  // 카드/무기 슬롯 썸네일을 격납고에서 미리 조금씩 만들어 둔다 (전투 중 처음 보는 부품 카드가 뜰 때 끊기지 않게)
  const prewarm = () => {
    if (game.state !== 'hangar') return setTimeout(prewarm, 1500);
    const todo = [...Object.keys(WEAPONS).flatMap((id) => [{ kind: 'weapon', id }, { kind: 'evolve', id }]), ...Object.keys(MODULES).map((id) => ({ kind: 'module', id }))];
    const step = () => { if (game.state !== 'hangar') return setTimeout(prewarm, 1500); const c = todo.shift(); if (!c) return; const L = game.player.loadout, worn = L.paint; try { L.paint = game.selection.paint; cardImage(game, c); } catch { /* 무시 */ } L.paint = worn; setTimeout(step, 90); };
    step();
  };
  setTimeout(prewarm, 1200);
  game.partPreview = partPreview; // 디버그: 부품 썸네일
  const { engine } = game;

  // ---- 격납고: 부품마다 3D 썸네일 ----
  const thumb = (kind, id) => game.thumbs.get(`h-${kind}-${id}-${game.selection.paint}`, () => partPreview(kind, id, game.selection.paint), { size: 52, dots: 26, yaw: kind === 'weapon' ? Math.PI / 2 + 0.4 : null });
  // 도색 칸: 색 견본 대신 그 색을 칠한 어깨와 가슴을 보여 준다
  const paintPic = (id) => game.thumbs.get(`h-coat-${id}`, () => partPreview('frame', 'standard', id), { size: 60, dots: 30 });
  const swatch = (id) => { const P = PAINTS[id]; return `linear-gradient(135deg, ${css(P.main)} 50%, ${css(P.sub)} 50%)`; };
  // 부품 칸: 그림 + 이름(두 줄까지). chip = 그림 위 왼쪽 위 표시 (잠김 가격, 업적)
  const opt = (name, pressed, onClick, img, sw, onHover, chip = '') => {
    const b = document.createElement('button');
    b.type = 'button'; b.className = 'opt';
    b.setAttribute('aria-pressed', String(pressed));
    b.innerHTML = `${img ? `<img class="px-img" alt="" src="${img}">` : `<i class="sw" style="background:${sw}"></i>`}<b>${name}</b>${chip}`;
    b.addEventListener('click', onClick);
    if (onHover) { b.addEventListener('pointerenter', (e) => { if (e.pointerType === 'mouse') onHover(true); }); b.addEventListener('pointerleave', () => onHover(false)); }
    return b;
  };
  // 부위 탭 (부품이 많아져서 머리/프레임도 5열)
  const TABS = [
    { key: 'arch', label: '계열', table: ARCHETYPES, ids: ARCH_IDS, arch: true },
    { key: 'head', label: '머리', table: HEADS, ids: Object.keys(HEADS) },
    { key: 'frame', label: '프레임', table: FRAMES, ids: Object.keys(FRAMES) },
    { key: 'legs', label: '다리', table: LEGS, ids: Object.keys(LEGS) },
    { key: 'weapon', label: '주무장', table: WEAPONS, ids: HANGAR_WEAPONS },
    { key: 'paint', label: '도색', table: PAINTS, ids: [...HANGAR_PAINTS, ...SPECIAL_PAINTS, ...REWARD_PAINTS] },
    { key: 'pilot', label: '파일럿', table: PILOTS, ids: Object.keys(PILOTS), pilot: true },
    { key: 'threat', label: '위협', table: THREATS, ids: Object.keys(THREATS), threat: true },
    { key: 'research', label: '연구', table: RESEARCH, ids: Object.keys(RESEARCH), research: true },
  ];
  // 첫 출격 전에는 고를 게 적게: 고급 탭은 첫 출격을 마치면 열린다 (tutorial.js game.featOn)
  const ADV_TABS = { arch: '기체 계열마다 시작 장비와 규칙이 달라요', pilot: '파일럿마다 장점과 단점이 있어요', threat: '적을 강하게 만들고 고철을 더 받는 설정', research: '모은 고철로 기체를 영구 강화해요' };
  const tabLocked = (key) => !!ADV_TABS[key] && game.featOn?.('hangar') === false;
  let tab = tabLocked('arch') ? 'weapon' : 'arch', confirmKey = null;
  // 업적 보상으로만 열리는 것: 어느 업적인지
  const achFor = (kind, id) => ACHIEVEMENTS.find((a) => a.reward.kind === kind && a.reward.id === id);
  const pips = (max, lv) => Array.from({ length: max }, (_, i) => `<i class="${i < lv ? 'on' : ''}"></i>`).join('');
  const descOf = (T, id) => T.key === 'weapon' ? (id === 'missile' ? '어깨 자동 사격 + 주먹 3단 콤보' : WEAPONS[id].desc) : T.key === 'paint' ? '기체 색상' : T.table[id].desc;
  // 능력치 막대: 모든 조합의 최소~최대 기준
  const STAT_DEFS = [
    ['내구', 'i_hp', (s) => s.maxHp, (v) => v],
    ['기동', 'i_speed', (s) => s.speed, (v) => v.toFixed(1)],
    ['장갑', 'i_shield', (s) => s.armor, (v) => v],
    ['화력', 'i_dmg', (s) => s.dmgMul, (v) => `×${v.toFixed(2)}`],
    ['치명', 'i_range', (s) => s.crit, (v) => `${Math.round(v * 100)}%`],
    ['대시', 'i_dash', (s) => s.dashCharges + 1 / s.dashCd, (v, s) => `×${s.dashCharges}`],
  ];
  const range = STAT_DEFS.map(() => [Infinity, -Infinity]);
  for (const l of Object.keys(LEGS)) for (const f of Object.keys(FRAMES)) for (const h of Object.keys(HEADS)) {
    const st = computeStats({ legs: l, frame: f, head: h, modules: {} }, {});
    STAT_DEFS.forEach(([, , get], i) => { const v = get(st); range[i][0] = Math.min(range[i][0], v); range[i][1] = Math.max(range[i][1], v); });
  }
  // 파일럿과 위협(취약 프레임)까지 반영한 출격 능력치
  const statsOf = (sel, pilot = game.meta.pilot) => applyStatMods(applyStatMods(computeStats({ legs: sel.legs, frame: sel.frame, head: sel.head, modules: {} }, {}), runMods(game.meta.threatSel, pilot).stats), archStatMods(sel.arch));
  function renderStats(preview, previewPilot = null) {
    const cur = statsOf(game.selection), pv = preview || previewPilot ? statsOf(preview || game.selection, previewPilot || game.meta.pilot) : null;
    $('statline').innerHTML = STAT_DEFS.map(([name, ic, get, fmtv], i) => {
      const [lo, hi] = range[i], k = (v) => Math.max(4, Math.min(100, 15 + 85 * ((v - lo) / (hi - lo || 1))));
      const v = get(cur), w = pv ? get(pv) : v;
      const cls = pv && w > v + 1e-6 ? 'up' : pv && w < v - 1e-6 ? 'down' : '';
      // 바뀌면: 겹치는 만큼은 평소 색, 늘거나 줄어드는 몫만 초록/빨강 칸으로
      const base = Math.min(k(v), k(w)), bar = cls ? `<em style="width:${base}%"></em><em class="d ${cls}" style="left:${base}%;width:${Math.max(3, Math.abs(k(w) - k(v)))}%"></em>` : `<em style="width:${k(w)}%"></em>`;
      return `<div class="sbar${cls ? ' ch' : ''}"><span>${icon(ic, 1)}${name}</span><i>${bar}</i><b class="${cls}">${fmtv(w, pv || cur)}${cls === 'up' ? '▲' : cls === 'down' ? '▼' : ''}</b></div>`;
    }).join('');
  }
  // ---- 부위 이름표: 기체 오른쪽에 세로로 늘어놓고 선으로 연결 ----
  const CALL = [
    { key: 'head', lbl: '머리', side: 1, at: (m) => m.head.worldPosition() },
    { key: 'weapon', lbl: '주무장', side: 1, at: (m, p) => m.slotNodes[p.loadout.weapons[0]?.slot || 'armR'].worldPosition() },
    { key: 'frame', lbl: '몸통', side: -1, at: (m) => v3add(m.upper.worldPosition(), [0, 0.25, 0]) },
    { key: 'legs', lbl: '다리', side: -1, at: (m) => { const r = m.root.worldPosition(); return [r[0], r[1] + m.hip * 0.45, r[2]]; } },
  ];
  const v3add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
  const callEls = {};
  // 격납고 배율: 다른 화면(uiz)보다 덜 키운다 (1600x900 → 1.3). page.html 의 --hz
  let hz = 1, hangRect = null; // 격납고 판 위치 (화면 크기나 탭이 바뀌면 다시 잰다)
  const hangLayout = () => { hz = Math.max(1, Math.round(uiz * 0.8 * 10) / 10); document.documentElement.style.setProperty('--hz', hz); hangRect = null; };
  hangLayout();
  addEventListener('resize', hangLayout);
  function drawCallouts(g) {
    const m = g.player.mech, dpr = g.engine.dpr;
    if (!m) return;
    const P = (pt) => { const s = g.project(pt); return s ? [s[0] / dpr, s[1] / dpr] : null; };
    const c0 = P([0, 0, 0]);
    if (!c0) return;
    // 카메라가 기체를 판 오른쪽 남은 공간 가운데로 옮길 수 있게 판이 가린 몫을 알려 준다
    if (!hangRect && !$('hangar').hidden) hangRect = $('hangar').querySelector('.modal').getBoundingClientRect();
    g.hangarInset = hangRect ? Math.min(0.6, hangRect.right / innerWidth) : 0;
    // 돌려 보기 안내: 발밑과 받침 고리(반지름 2) 앞쪽 끝 사이. 세로 화면이면 아래쪽 판에 가리지 않게 (turnhint 는 zoom 이 걸려 있어서 px 를 hz 로 나눈다)
    let foot = c0[1];
    for (let i = 0; i < 8; i++) { const r = P([Math.cos(i * Math.PI / 4) * 2.1, 0, Math.sin(i * Math.PI / 4) * 2.1]); if (r) foot = Math.max(foot, r[1]); }
    const th = $('turnhint'), tall = hangRect && innerHeight > innerWidth;
    if (!th.firstChild) th.innerHTML = `${icon('i_turn', 2)}돌려 보기`;
    // 세로 화면은 받침이 판에 가려 자리가 없으니 판 왼쪽 위 모서리에
    th.style.left = `${Math.round((tall ? hangRect.left : c0[0]) / hz)}px`;
    th.style.top = `${Math.round(tall ? (hangRect.top - 34 * hz) / hz : Math.min(c0[1] + (foot - c0[1]) * 0.62, innerHeight - 36 * hz) / hz)}px`;
  }
  let trying = null; // 입어보는 중인 잠긴 도색
  const tryOn = (id) => { trying = id; game.setSelection(game.selection, id); game.sfx.play('clank'); };
  function setTab(key) { tab = key; if (trying) { trying = null; game.setSelection(game.selection); } renderHangar(); }

  // ---- 격납고에서 드래그로 기체 돌리기 ----
  {
    const cv = $('view');
    let drag = null;
    cv.addEventListener('pointerdown', (e) => {
      if (game.state !== 'hangar') return;
      drag = { id: e.pointerId, x: e.clientX, turn: game.turn ?? 0.6, lx: e.clientX, lt: performance.now(), v: 0 };
      game.turnDrag = true; game.turnVel = 0; $('turnhint').hidden = true;
      cv.setPointerCapture?.(e.pointerId); cv.classList.add('grabbing');
    });
    cv.addEventListener('pointermove', (e) => {
      if (!drag || e.pointerId !== drag.id) return;
      game.turn = drag.turn + (e.clientX - drag.x) * 0.012;
      const now = performance.now(), dtm = Math.max(1, now - drag.lt);
      drag.v = drag.v * 0.6 + ((e.clientX - drag.lx) * 0.012 / (dtm / 1000)) * 0.4;
      drag.lx = e.clientX; drag.lt = now;
    });
    const end = (e) => {
      if (!drag || e.pointerId !== drag.id) return;
      game.turnDrag = false; game.turnVel = performance.now() - drag.lt < 80 ? Math.max(-8, Math.min(8, drag.v)) : 0;
      drag = null; cv.classList.remove('grabbing');
    };
    cv.addEventListener('pointerup', end); cv.addEventListener('pointercancel', end);
  }

  // 다시 그려도 부품 목록의 스크롤 위치는 그대로, 탭을 바꾸면 고른 부품이 보이게 가운데로
  let shownTab = null;
  function renderHangar() {
    const box = $('opts'), same = tab === shownTab, top = box.scrollTop;
    buildHangar();
    hangRect = null;
    // 칸에는 이름 글자를 안 보이니 title/aria-label 로
    for (const b of box.querySelectorAll('.opt')) { b.dataset.n = box.dataset.n; const n = b.querySelector('b')?.textContent; if (n) { b.setAttribute('aria-label', n); if (!b.title) b.title = n; } }
    if (same) { box.scrollTop = top; return; }
    shownTab = tab;
    const on = box.querySelector('[aria-pressed="true"]');
    box.scrollTop = on ? Math.max(0, on.offsetTop - (box.clientHeight - on.offsetHeight) / 2) : 0;
  }
  function buildHangar() {
    const sel = game.selection;
    renderRecord();
    const set = (k, v) => { trying = null; game.setSelection({ ...game.selection, [k]: v }); renderHangar(); };
    // 탭: 지금 장착한 부품 그림 + 부위 이름 (장착 부품 이름은 아래 설명 칸에)
    const tabs = $('tabs'); tabs.innerHTML = '';
    for (const T of TABS) {
      const b = document.createElement('button');
      b.type = 'button'; b.className = 'tab'; b.setAttribute('role', 'tab'); b.setAttribute('aria-selected', String(T.key === tab));
      const id = sel[T.key], M = game.meta;
      const face = (img, text) => { b.innerHTML = `${img}<span>${T.label}</span>`; b.setAttribute('aria-label', `${T.label}: ${text}`); b.title = `${T.label}: ${text}`; };
      const im = (src) => `<img class="px-img" alt="" src="${src}">`;
      if (tabLocked(T.key)) { face(im(pixURL('lock', 4)), '잠김: 첫 출격을 마치면 열려요'); b.classList.add('locked'); }
      else if (T.arch) face(im(pixURL(ARCHETYPES[sel.arch || 'striker'].icon, 4)), ARCHETYPES[sel.arch || 'striker'].name);
      else if (T.research) face(im(pixURL('power', 4)), `고철 ${M.scrap}`);
      else if (T.pilot) face(im(pixURL(PILOTS[M.pilot].icon, 4)), PILOTS[M.pilot].name);
      else if (T.threat) face(im(pixURL(M.threatOpen ? 'elite' : 'lock', 4)), M.threatOpen ? `${M.threat}점` : '잠김');
      else if (T.key === 'paint') face(`<i class="sw" style="background:${swatch(id)}"></i>`, PAINTS[id].name);
      else face(im(thumb(T.key, id)), T.table[id].name);
      b.addEventListener('click', () => { if (tabLocked(T.key)) ui.toast(`${T.label} 탭은 첫 출격을 마치면 열려요`); setTab(T.key); });
      tabs.appendChild(b);
    }
    const T = TABS.find((t) => t.key === tab), box = $('opts');
    box.className = 'opts'; box.dataset.n = String.fromCharCode(65 + TABS.indexOf(T));
    box.innerHTML = '';
    const M = game.meta;
    $('scrapline').innerHTML = `${icon('i_gear', 2)}${M.scrap}`; $('scrapline').title = '고철';
    // 설명 칸: 제목 + 아이콘 칩 (전체 글은 툴팁으로)
    const desc = (title, text, chips = chipify(text)) => { $('tabdesc').firstChild.textContent = title; $('tabdesc').lastChild.innerHTML = chipRow(chips); $('tabdesc').title = text; };
    if (tabLocked(T.key)) { desc(`${T.label}: 잠김`, `첫 출격 뒤에 열림`); renderStats(null); return; }
    const lockText = (kind, id) => { const a = achFor(kind, id); return a ? [['lock', a.desc, 'bad']] : [['lock', `고철 ${M.price(kind, id)}`, 'bad']]; };
    const showDesc = (id) => {
      if (T.research) { const lv = M.level(id), R = RESEARCH[id]; desc(R.name, R.desc, [...chipify(R.desc), lv >= R.max ? ['i_ok', '완료'] : ['i_gear', `${researchCost(id, lv)}`]]); return; }
      if (T.pilot) { const P = PILOTS[id]; const t = `${P.perk}${P.flaw ? `, ${P.flaw}` : ''}`; desc(`${P.role} ${P.name}`, t, [...(M.isUnlocked('pilot', id) ? [] : lockText('pilot', id)), ...(P.flaw ? chipify(t) : [['i_ok', '균형형']])]); return; }
      if (T.threat) {
        const best = M.bestThreat >= 0 ? `최고 격파 ${M.bestThreat}점` : '아직 격파 기록 없음';
        if (!M.threatOpen) { desc('위협 등급', '최종 보스를 한 번 격파하면 열려요. 적을 강하게 만들수록 고철 보상이 늘어나요.', [['lock', '최종 보스 1회 격파', 'bad'], ['i_gear', '고철 증가']]); return; }
        if (!id) { desc(`위협 ${M.threat}점`, `누를 때마다 단계가 올라가요. ${best}`, [['i_gear', `×${threatScrapMul(M.threat).toFixed(1)}`], ['trophy', best]]); return; }
        const H = THREATS[id], lv = M.threatRank(id);
        desc(`${H.name} ${lv}/${H.max}`, best, [[H.icon, H.desc(Math.max(1, lv)), 'bad'], ['i_warn', `위협 +${H.pts}`], ['i_gear', `×${threatScrapMul(M.threat).toFixed(1)}`]]);
        return;
      }
      desc(T.table[id].name, descOf(T, id), [...(M.isUnlocked(T.key, id) ? [] : lockText(T.key, id)), ...(T.key === 'weapon' ? [['i_dmg', SHORT[id]], ...(EVOLUTIONS[id] ? [['i_star', EVO_SHORT[id]]] : [])] : T.key === 'paint' ? (PAINTS[id].fx ? [['i_star', PAINTS[id].fx.id > 2 ? '움직이는 무늬' : '특수 무늬']] : []) : chipify(descOf(T, id)))]);
    };
    if (T.arch) {
      const cur = sel.arch || 'striker';
      const showA = (id) => { const A = ARCHETYPES[id], lock = !archUnlocked(game, id); desc(`${A.name} 계열: ${A.rule}`, `${A.ruleDesc}. 시작 장비: ${A.kitText}. 단점: ${A.flaw}`, [...(lock ? [['lock', A.unlock.text, 'bad']] : []), ...A.chips, ...chipify(A.flaw)]); };
      for (const id of T.ids) {
        const A = ARCHETYPES[id], locked = !archUnlocked(game, id);
        const el = opt(A.name, cur === id, () => {
          if (locked) { showA(id); ui.toast(`${A.unlock.text}하면 열려요`); return; }
          set('arch', id);
        }, pixURL(A.icon, 5), null, (on) => showA(on ? id : cur), locked ? `<span class="chip">${LOCK_SVG}${A.unlock.chip}</span>` : `<span class="chip rule">${A.rule}</span>`);
        if (locked) el.classList.add('locked', 'reward');
        box.appendChild(el);
      }
      showA(cur);
      renderStats(null);
      return;
    }
    if (T.pilot) {
      for (const id of T.ids) {
        const P = PILOTS[id], locked = !M.isUnlocked('pilot', id);
        const el = opt(P.name, M.pilot === id, () => {
          if (locked) { showDesc(id); ui.toast(`업적 '${achFor('pilot', id).name}'을 달성하면 합류해요`); return; }
          M.setPilot(id); renderHangar();
        }, pixURL(P.icon, 5), null, (on) => { renderStats(null, on ? id : null); showDesc(on ? id : M.pilot); }, locked ? `<span class="chip">${LOCK_SVG}업적</span>` : '');
        if (locked) el.classList.add('locked', 'reward');
        box.appendChild(el);
      }
      showDesc(M.pilot);
      renderStats(null);
      return;
    }
    if (T.threat) {
      for (const id of T.ids) {
        const H = THREATS[id], lv = M.threatRank(id);
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'opt lv' + (M.threatOpen ? '' : ' locked cant');
        b.setAttribute('aria-pressed', String(lv > 0));
        b.innerHTML = `<img class="px-img" alt="" src="${pixURL(H.icon, 4)}"><span class="rlv">${pips(H.max, lv)}</span><b>${H.name}</b><span class="chip${lv ? ' on' : ''}">${M.threatOpen ? (lv ? `+${lv * H.pts}점` : '끔') : LOCK_SVG}</span>`;
        b.addEventListener('click', () => {
          if (!M.threatOpen) { showDesc(id); ui.toast('최종 보스를 한 번 격파하면 열려요'); return; }
          M.cycleThreat(id); game.sfx.play('clank'); renderHangar(); showDesc(id);
        });
        b.addEventListener('pointerenter', () => showDesc(id));
        box.appendChild(b);
      }
      showDesc(null);
      renderStats(null);
      return;
    }
    if (T.research) {
      box.className = 'opts';
      for (const id of T.ids) {
        const R = RESEARCH[id], lv = M.level(id), done = lv >= R.max, cost = researchCost(id, lv);
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'opt lv' + (done ? '' : M.scrap < cost ? ' cant' : '');
        b.setAttribute('aria-pressed', String(done));
        b.innerHTML = `<img class="px-img" alt="" src="${pixURL(R.icon, 4)}"><span class="rlv">${pips(R.max, lv)}</span><b>${R.name}</b><span class="chip${done ? ' on' : ''}">${done ? '완료' : cost}</span>`;
        b.addEventListener('click', () => {
          if (!done && confirmKey !== 'r' + id) { confirmKey = 'r' + id; showDesc(id); ui.toast(M.scrap >= cost ? `한 번 더 누르면 연구 (고철 ${cost})` : `고철이 부족해요 (${cost} 필요)`); return; }
          confirmKey = null;
          if (M.research(id)) { game.sfx.play('clank'); game.setSelection(game.selection); } else game.sfx.play('hurt', { vol: 0.4 }); renderHangar(); showDesc(id); });
        b.addEventListener('pointerenter', () => showDesc(id));
        box.appendChild(b);
      }
      showDesc(T.ids[0]);
      renderStats(null);
      return;
    }
    // 잠긴 부품: 회색 + 가격. 누르면 고철로 해금
    const pick = (id) => () => {
      if (T.key === 'paint' && !M.isUnlocked('paint', id) && trying !== id) tryOn(id);
      const ach = !M.price(T.key, id) && achFor(T.key, id);
      if (!M.isUnlocked(T.key, id) && ach) { showDesc(id); ui.toast(`업적 '${ach.name}'을 달성하면 열려요`); return; }
      if (!M.isUnlocked(T.key, id)) {
        // 실수로 쓰지 않게: 처음 누르면 안내, 한 번 더 누르면 해금
        if (confirmKey !== T.key + id) { confirmKey = T.key + id; showDesc(id); ui.toast(T.key === 'paint' && M.scrap < M.price(T.key, id) ? '입어보는 중' : M.scrap >= M.price(T.key, id) ? `한 번 더 누르면 해금 (고철 ${M.price(T.key, id)})` : `고철이 부족해요 (${M.price(T.key, id)} 필요)`); return; }
        confirmKey = null;
        if (!M.unlock(T.key, id)) { game.sfx.play('hurt', { vol: 0.4 }); ui.toast(`고철이 부족해요 (${M.price(T.key, id)} 필요)`); return; }
        game.sfx.play('clank'); ui.toast(`${T.table[id].name} 해금!`);
      }
      set(T.key, id);
    };
    for (const id of T.ids) {
      const hover = (on) => { renderStats(on ? { ...sel, [T.key]: id } : null); showDesc(on ? id : sel[T.key]); };
      const locked = !M.isUnlocked(T.key, id), price = M.price(T.key, id), chip = locked ? `<span class="chip">${LOCK_SVG}${price || '업적'}</span>` : '';
      const el = T.key === 'paint'
        ? opt(PAINTS[id].name, sel.paint === id, pick(id), paintPic(id), null, (on) => showDesc(on ? id : sel.paint), chip)
        : opt(T.table[id].name, sel[T.key] === id, pick(id), thumb(T.key, id), null, T.key === 'weapon' ? (on) => showDesc(on ? id : sel.weapon) : hover, chip);
      if (T.key === 'paint') el.classList.add('coat');
      if (locked) { el.classList.add('locked', price ? 'buy' : 'reward'); if (M.scrap < price) el.classList.add('cant'); el.title = `${T.table[id].name}: ${price ? `고철 ${price}으로 해금` : '업적 보상'}`; }
      box.appendChild(el);
    }
    showDesc(sel[T.key]);
    renderStats(null);
  }
  // 격납고 아랫줄: 최고 기록 + 업적 버튼 + 출격 버튼의 위협 표시
  function renderRecord() {
    const b = game.best, M = game.meta;
    // 최고 기록: 그림 + 숫자만 (위협 등급 > 보스 격파 > 돌파한 방)
    const best = M.bestThreat > 0 ? ['i_warn', `위협 ${M.bestThreat}`] : b.win ? ['i_skull', '보스 격파'] : b.depth ? ['i_door', `방 ${b.depth}`] : null;
    $('besttext').innerHTML = best ? `<span title="최고 기록">최고 ${icon(best[0], 2)}${best[1]}</span>` : '';
    $('achbtn').innerHTML = `${icon('trophy', 2)}<span>${M.achCount}/${ACHIEVEMENTS.length}</span>`; $('achbtn').title = '업적'; $('achbtn').setAttribute('aria-label', `업적 ${M.achCount}/${ACHIEVEMENTS.length}`); $('achbtn').classList.add('icb');
    const go = game.resume.load() ? '새 판' : '출격';
    $('launch').innerHTML = M.threat ? `${go}<small>위협 ${M.threat}</small>` : go;
  }
  // ---- 업적 목록 ----
  function renderAch() {
    const M = game.meta;
    $('achcount').textContent = `${M.achCount}/${ACHIEVEMENTS.length}`;
    // 칸 하나 = 목표 그림 + 짧은 목표 → 보상 그림. 자세한 말은 고른 칸만 위 한 줄에
    const im = (src) => `<img class="px-img" alt="" src="${src}">`;
    const goalPic = (a) => { const [k, id] = a.icon.split(':'); return im(id ? thumb(k, id) : pixURL(k, 3)); };
    const prize = (rw) => rw.kind === 'scrap' ? `${im(pixURL('part', 2))}<u class="px">${rw.n}</u>` : rw.kind === 'paint' ? `<i class="sw" style="background:${swatch(rw.id)}"></i>` : im(rw.kind === 'pilot' ? pixURL(PILOTS[rw.id].icon, 3) : thumb(rw.kind, rw.id));
    const say = (a) => { $('achnote').innerHTML = `<b>${a.desc}</b><span>${icon(M.achieved(a.id) ? 'i_ok' : 'supply')}${rewardText(a.reward)}</span>`; };
    const list = $('achlist'); list.innerHTML = '';
    for (const a of ACHIEVEMENTS) {
      const done = M.achieved(a.id), b = document.createElement('button');
      b.type = 'button'; b.className = `achrow${done ? ' done' : ''}`;
      b.setAttribute('aria-label', `${a.name}: ${a.desc}. 보상 ${rewardText(a.reward)}${done ? '. 달성' : ''}`);
      b.innerHTML = `${goalPic(a)}<b>${a.goal}</b><em>${done ? im(pixURL('i_ok', 3)) : prize(a.reward)}</em>`;
      const pick = () => { for (const q of list.children) q.classList.toggle('sel', q === b); say(a); };
      b.addEventListener('click', pick); b.addEventListener('focus', pick); b.addEventListener('pointerenter', (e) => { if (e.pointerType === 'mouse') pick(); });
      list.appendChild(b);
    }
    $('achnote').innerHTML = `<b>목표를 이루면 보상이 열려요</b>`;
  }
  let achClosedAt = 0;
  const showAch = (v) => { $('achv').hidden = !v; if (!v) achClosedAt = performance.now(); if (v) { renderAch(); setTimeout(() => $('achclose').focus({ preventScroll: true, focusVisible: false }), 30); } };
  $('achbtn').addEventListener('click', () => showAch(true));
  $('achclose').addEventListener('click', () => showAch(false));

  // ---- 크레딧 (격납고, 일시정지) ----
  const showCred = (v) => { $('credits').hidden = !v; if (v) setTimeout(() => $('credclose').focus({ preventScroll: true, focusVisible: false }), 30); else achClosedAt = performance.now(); };
  for (const id of ['credhangar', 'credpause']) $(id).addEventListener('click', () => showCred(true));
  $('credclose').addEventListener('click', () => showCred(false));

  // ---- 저장 관리 (격납고): 내보내기 → 파일/클립보드, 가져오기 → 검증 → 확인 → 덮어쓰고 새로 고침 ----
  let pendingSave = null;
  const saveMsg = (t, cls = '') => { $('savemsg').textContent = t; $('savemsg').className = `note ${cls}`; };
  const sumText = (s) => `고철 ${s.scrap} · 해금 ${s.unlocks} · 업적 ${s.ach}/${s.achTotal}`;
  const showSave = (v) => {
    $('savebox').hidden = !v; pendingSave = null; $('saveconfirm').hidden = true; saveMsg('');
    if (!v) { achClosedAt = performance.now(); return; }
    game.meta.save();
    $('savesum').textContent = sumText(saveSummary(game.meta.data));
    setTimeout(() => $('saveclose').focus({ preventScroll: true, focusVisible: false }), 30);
  };
  $('savehangar').addEventListener('click', () => showSave(true));
  $('saveclose').addEventListener('click', () => showSave(false));
  for (const [id, ic] of [['savefile', 'i_out'], ['savecopy', 'i_out'], ['loadfile', 'i_in'], ['loadtext', 'i_in']]) $(id).insertAdjacentHTML('afterbegin', icon(ic, 2));
  $('savefile').addEventListener('click', async () => {
    const d = new Date(), p2 = (n) => String(n).padStart(2, '0');
    const name = `mechascrap-save-${d.getFullYear()}${p2(d.getMonth() + 1)}${p2(d.getDate())}-${p2(d.getHours())}${p2(d.getMinutes())}.json`;
    const N = native();
    if (N?.Filesystem && N.Share) { // 앱에서는 내려받기가 없다: 파일을 만들어 공유 창으로 보낸다
      try {
        const { uri } = await N.Filesystem.writeFile({ path: name, data: JSON.stringify(exportSave(), null, 1), directory: 'CACHE', encoding: 'utf8' });
        await N.Share.share({ title: '메카스크랩 저장', files: [uri] });
        saveMsg('저장 파일을 보냈어요. 잘 보관해 두세요.', 'ok');
      } catch (e) { if (!/cancel/i.test(e?.message || '')) saveMsg('파일을 보내지 못했어요. 복사를 써 보세요.', 'bad'); }
      return;
    }
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([JSON.stringify(exportSave(), null, 1)], { type: 'application/json' }));
    a.download = name;
    document.body.appendChild(a); a.click(); a.remove();
    setTimeout(() => URL.revokeObjectURL(a.href), 2000);
    saveMsg('저장 파일을 내려받았어요. 잘 보관해 두세요.', 'ok');
  });
  $('savecopy').addEventListener('click', async () => {
    const text = JSON.stringify(exportSave());
    try { await navigator.clipboard.writeText(text); saveMsg('클립보드에 복사했어요. 메모장 같은 곳에 붙여 넣어 보관하세요.', 'ok'); return; } catch { /* 아래 방법으로 */ }
    const t = $('savetext'); t.value = text; t.select();
    let ok = false; try { ok = document.execCommand('copy'); } catch { /* 무시 */ }
    saveMsg(ok ? '클립보드에 복사했어요. 메모장 같은 곳에 붙여 넣어 보관하세요.' : '자동 복사가 막혀 있어요. 위 칸에 든 글을 직접 복사해 두세요.', ok ? 'ok' : 'bad');
  });
  const offerSave = (text) => {
    $('saveconfirm').hidden = true; pendingSave = null;
    try { pendingSave = parseSave(text); } catch (e) { saveMsg(e.message, 'bad'); return; }
    const s = pendingSave.summary, when = pendingSave.saved ? new Date(pendingSave.saved).toLocaleString() : '날짜 모름';
    $('saveconfirmtext').textContent = `이 저장으로 덮어쓸까요? (${when})\n${sumText(s)} · 출격 ${s.runs}회, 승리 ${s.wins}회\n지금 진행(${$('savesum').textContent})은 지워지고 게임이 다시 시작돼요.`;
    saveMsg(''); $('saveconfirm').hidden = false;
    setTimeout(() => $('saveno').focus({ preventScroll: true, focusVisible: false }), 30);
  };
  $('loadtext').addEventListener('click', () => offerSave($('savetext').value));
  $('loadfile').addEventListener('click', () => $('loadinput').click());
  $('loadinput').addEventListener('change', async (e) => {
    const f = e.target.files?.[0]; e.target.value = '';
    if (!f) return;
    if (f.size > 4e6) { saveMsg('파일이 너무 커요. 메카스크랩 저장 파일이 맞는지 확인하세요.', 'bad'); return; }
    offerSave(await f.text());
  });
  $('saveno').addEventListener('click', () => { pendingSave = null; $('saveconfirm').hidden = true; saveMsg('가져오기를 취소했어요.'); });
  $('saveyes').addEventListener('click', () => {
    if (!pendingSave) return;
    try { applySave(pendingSave); } catch (e) { saveMsg(e.message, 'bad'); return; }
    location.reload(); // 메모리에 든 진행이 새 저장을 덮어쓰지 않게 바로 다시 읽는다
  });

  renderHangar();
  $('dots').hidden = coarse;
  $('launch').addEventListener('click', () => game.startRun());
  $('hresume').addEventListener('click', () => game.resume.start());
  $('tstart').addEventListener('click', () => game.prologue.start());
  $('tnew').addEventListener('click', () => { game.resume.clear(); game.prologue.start(); });
  $('tbuild').addEventListener('click', () => game.toHangar());

  // 하던 판이 있으면 '이어하기'가 큰 단추가 되고, 새로 시작하는 단추는 옆으로 물러난다
  function showResume() {
    const s = game.resume.load(), go = `이어하기<small>${game.resume.label(s)}</small>`;
    $('tstart').innerHTML = s ? go : '출격'; $('tnew').hidden = !s;
    $('hresume').textContent = '이어하기'; $('hresume').title = game.resume.label(s); $('hresume').hidden = !s;
    $('launch').classList.toggle('primary', !s);
  }

  // ---- 소리 ----
  // 메뉴 버튼은 그림으로: 이름은 말풍선(title)과 화면 읽기 이름으로만
  const iconBtn = (id, ic, label, text = '') => { const b = $(id); b.innerHTML = `${icon(ic, 2)}${text ? `<span>${text}</span>` : ''}`; b.title = label; b.setAttribute('aria-label', label); b.classList.add('icb'); };
  for (const id of ['credhangar', 'credpause']) iconBtn(id, 'i_info', '크레딧');
  iconBtn('savehangar', 'i_save', '저장 관리');
  iconBtn('quit', 'i_home', '격납고로', '격납고'); iconBtn('tohangar', 'i_home', '격납고로', '격납고');
  $('dots').querySelector('.dots-label').innerHTML = icon('i_dots', 2); $('dots').title = '도트 크기';
  const sndLabel = () => { for (const id of ['sndhangar', 'sndpause', 'sndtitle']) iconBtn(id, game.sfx.muted ? 'i_mute' : 'i_snd', game.sfx.muted ? '소리 꺼짐' : '소리 켜짐'); };
  for (const id of ['sndhangar', 'sndpause', 'sndtitle']) $(id).addEventListener('click', () => { game.sfx.setMuted(!game.sfx.muted); sndLabel(); });
  sndLabel();
  // 화면 흔들림 설정: 약하게(기본) → 끔 → 강하게
  const SHAKE = [['약하게', 0.45, 'i_shake1'], ['끔', 0, 'i_shake0'], ['강하게', 1, 'i_shake2']];
  let shakeI = 0;
  try { shakeI = Math.max(0, SHAKE.findIndex((s) => s[0] === localStorage.getItem('mf-shake'))); } catch { /* 무시 */ }
  const applyShake = () => { game.fx.shakeScale = SHAKE[shakeI][1]; try { localStorage.setItem('mf-shake', SHAKE[shakeI][0]); } catch { /* 무시 */ } };
  applyShake();

  // ---- 설정 창 ----
  const setRows = () => {
    const vol = (k, ic, name) => `<div class="setrow">${icon(ic, 2)}<span>${name}</span><button type="button" class="mini" data-vol="${k},-1" aria-label="${name} 줄이기">−</button><span class="vol" role="img" aria-label="${game.sfx.vols[k]}/5">${Array.from({ length: 5 }, (_, i) => `<i class="${i < game.sfx.vols[k] ? 'on' : ''}"></i>`).join('')}</span><button type="button" class="mini" data-vol="${k},1" aria-label="${name} 키우기">+</button></div>`;
    const tog = (k, ic, name, val, on, hint = '') => `<div class="setrow">${icon(ic, 2)}<span>${name}${hint ? `<small>${hint}</small>` : ''}</span><button type="button" class="btn ${on ? 'on' : ''}" data-set="${k}" aria-label="${name} ${val}">${val}</button></div>`;
    $('setrows').innerHTML = vol('sfx', 'i_snd', '효과음') + vol('music', 'i_music', '음악')
      + tog('auto', 'i_burst', '자동 공격', game.autoAtk ? '켬' : '끔', game.autoAtk, '적이 가까우면 알아서 공격')
      + (game.canBuzz ? tog('vib', 'i_vib', '진동', game.vib ? '켬' : '끔', game.vib) : '')
      + tog('shake', SHAKE[shakeI][2], '화면 흔들림', SHAKE[shakeI][0], shakeI !== 1);
  };
  const showSet = (v) => {
    $('setbox').hidden = !v; if (!v) { achClosedAt = performance.now(); return; }
    setRows(); setTimeout(() => $('setclose').focus({ preventScroll: true, focusVisible: false }), 30);
  };
  $('setrows').addEventListener('click', (e) => {
    const b = e.target.closest('button'); if (!b) return;
    const key = b.dataset.vol ? `[data-vol="${b.dataset.vol}"]` : `[data-set="${b.dataset.set}"]`;
    if (b.dataset.vol) {
      const [k, d] = b.dataset.vol.split(',');
      game.sfx.setVol(k, game.sfx.vols[k] + Number(d));
      if (game.sfx.muted) { game.sfx.setMuted(false); sndLabel(); } // 음량을 만졌으면 듣고 싶다는 뜻
    } else if (b.dataset.set === 'auto') game.setAuto(!game.autoAtk);
    else if (b.dataset.set === 'vib') game.setVib(!game.vib);
    else { shakeI = (shakeI + 1) % SHAKE.length; applyShake(); }
    setRows(); $('setrows').querySelector(key)?.focus({ preventScroll: true });
  });
  for (const id of ['sethangar', 'setpause']) { iconBtn(id, 'i_set', '설정'); $(id).addEventListener('click', () => showSet(true)); }
  $('setclose').addEventListener('click', () => showSet(false));
  let lastHover = null;
  document.addEventListener('click', (e) => { const b = e.target.closest?.('button'); if (b && !b.closest('#pad') && !b.classList.contains('card')) game.sfx.play(b.id === 'launch' || b.id === 'tstart' ? 'select' : 'click'); }, true);
  document.addEventListener('pointerover', (e) => { const b = e.target.closest?.('.opt, .tab, .card'); if (b && e.pointerType === 'mouse' && b !== lastHover) { lastHover = b; game.sfx.play('hover'); } });

  // ---- 버튼 ----
  $('strepair').innerHTML = `<span>수리</span>${icon('i_hp', 2)}<span>+40%</span>${icon('i_gear', 2)}<span>−1</span>`; $('strepair').classList.add('icb');
  $('strepair').addEventListener('click', () => { game.stationAct('repair'); renderStation(); });
  $('stleave').addEventListener('click', () => game.closeStation());
  $('pausebtn').addEventListener('click', () => game.pause(true));
  $('resume').addEventListener('click', () => game.pause(false));
  $('quit').addEventListener('click', () => game.toHangar());
  $('retry').addEventListener('click', () => game.restart());
  $('tohangar').addEventListener('click', () => game.toHangar());
  // 크레딧/저장 창이 위에 떠 있으면 Esc 는 그 창만 닫는다 (캡처 단계: 엔진 입력과 일시정지 해제까지 안 가게)
  addEventListener('keydown', (e) => {
    if (e.key !== 'Escape') return;
    const open = !$('setbox').hidden ? showSet : !$('credits').hidden ? showCred : !$('savebox').hidden ? showSave : null;
    if (open) { open(false); e.stopImmediatePropagation(); }
  }, true);
  addEventListener('keydown', (e) => {
    if (game.state === 'levelup' && /^[1-3]$/.test(e.key) && document.activeElement?.tagName === 'BUTTON') game.pick(Number(e.key) - 1);
    if (game.state === 'paused' && (e.key === 'Escape' || e.key === 'p') && document.activeElement?.tagName === 'BUTTON') game.pause(false);
    if (!$('achv').hidden && e.key === 'Escape') showAch(false);
  });
  // 싸우다 갑자기 뜨는 창(카드, 정비, 결과): 뜬 직후의 연타와 누르고 있던 키로는 골라지지 않게 한다
  // 잠긴 동안 또 누르면 0.35초씩 늘어난다 (뜬 뒤 1.5초까지만)
  const lock = new WeakMap();
  for (const id of ['levelup', 'station', 'result']) new MutationObserver(() => { if (!$(id).hidden) { const t = performance.now(); lock.set($(id), { t, until: t + 420 }); } }).observe($(id), { attributes: true, attributeFilter: ['hidden'] });
  game.freshScreen = (el, press = false) => {
    const L = lock.get(el?.closest?.('.screen')), t = performance.now();
    if (!L || t >= L.until) return false;
    if (press) L.until = Math.min(L.t + 1500, Math.max(L.until, t + 350));
    return true;
  };
  for (const ev of ['keydown', 'pointerdown']) addEventListener(ev, (e) => { if (e.isTrusted && !e.repeat) for (const id of ['levelup', 'station', 'result']) if (!$(id).hidden) game.freshScreen($(id), true); }, true);
  addEventListener('click', (e) => { if (e.isTrusted && game.freshScreen(e.target)) { e.preventDefault(); e.stopImmediatePropagation(); } }, true);
  addEventListener('keydown', (e) => { if (e.repeat && (e.key === ' ' || e.key === 'Enter') && e.target?.tagName === 'BUTTON') e.preventDefault(); }, true);
  document.addEventListener('visibilitychange', () => { if (document.hidden) game.pause(true); });
  if (!/autotest/.test(location.search)) addEventListener('blur', () => game.pause(true)); // 다른 창을 누르면 멈춘다
  // 그래픽 장치가 끊기면(폰에서 앱을 오래 바꿔 뒀을 때 등) 검은 화면 대신 다시 여는 버튼을 보여 준다
  $('view').addEventListener('webglcontextlost', (e) => {
    e.preventDefault(); game.pause(true); engine.stop();
    for (const q of document.querySelectorAll('.screen:not(#error)')) q.hidden = true;
    $('error').querySelector('h2').textContent = '화면이 끊겼어요';
    $('error').querySelectorAll('.note').forEach((q) => { q.hidden = true; });
    $('error').hidden = false; $('errreload').hidden = false; $('errreload').focus();
  });
  $('errreload').addEventListener('click', () => location.reload());

  // ---- 터치 버튼 (누르고 있으면 계속 공격) ----
  //  엄지를 떼지 않고 옆 단추로 밀어도 눌리고, 단추를 살짝 빗나간 터치(SLOP 안)는 가장 가까운 단추로 친다
  const SLOP = 18, B = game.btn;
  const PAD = {
    atkbtn: [() => { B.attack = true; B.attackPressed = true; }, () => { B.attack = false; }],
    spbtn: [() => { B.special = true; }], dashbtn: [() => { B.dash = true; }], odbtn: [() => { B.overdrive = true; }], modebtn: [() => { B.mode = true; }],
  };
  const held = new Map(); // 손가락 → 누르고 있는 단추
  const press = (id, key) => { release(id); held.set(id, key); $(key).classList.add('on'); PAD[key][0](); };
  const release = (id) => { const key = held.get(id); if (!key) return; held.delete(id); if ([...held.values()].includes(key)) return; $(key).classList.remove('on'); PAD[key][1]?.(); };
  const nearPad = (x, y, slop) => {
    let best = null, d0 = slop;
    for (const key in PAD) {
      const el = $(key); if (el.hidden) continue;
      const r = el.getBoundingClientRect(); if (!r.width || getComputedStyle(el).visibility === 'hidden') continue;
      const d = Math.hypot(x - r.left - r.width / 2, y - r.top - r.height / 2) - r.width / 2;
      if (d < d0) { d0 = d; best = key; }
    }
    return best;
  };
  const slide = (e) => { const cur = held.get(e.pointerId); if (!cur) return; const to = nearPad(e.clientX, e.clientY, 0); if (to && to !== cur) press(e.pointerId, to); };
  const lift = (e) => release(e.pointerId);
  for (const key in PAD) {
    const el = $(key);
    el.addEventListener('pointerdown', (e) => { e.preventDefault(); el.setPointerCapture?.(e.pointerId); press(e.pointerId, key); });
    el.addEventListener('pointermove', slide);
    for (const t of ['pointerup', 'pointercancel', 'lostpointercapture']) el.addEventListener(t, lift);
    el.addEventListener('contextmenu', (e) => e.preventDefault()); // 오래 눌러도 메뉴가 안 뜨게
  }
  $('view').addEventListener('pointerdown', (e) => { if (e.pointerType === 'mouse' || game.state !== 'play' || game.attract || engine.input.stick.id === e.pointerId) return; const key = nearPad(e.clientX, e.clientY, SLOP); if (key) press(e.pointerId, key); });
  $('view').addEventListener('pointermove', slide);
  for (const t of ['pointerup', 'pointercancel']) $('view').addEventListener(t, lift);
  addEventListener('blur', () => { for (const id of [...held.keys()]) release(id); });

  // ---- 마우스: 커서 방향 조준, 왼쪽 버튼 공격, 오른쪽 버튼 특수기 ----
  const canvas = $('view');
  let mx = 0, my = 0, mouseT = -10, mouseMode = false, inside = false, lastCur = null;
  // 게임 중 커서: 어느 배경에서도 보이는 굵은 조준경 (흰 테 + 검은 외곽 + 주황 중심)
  const CROSS = (() => {
    const ring = (c, w) => `<circle cx="16" cy="16" r="9" fill="none" stroke="${c}" stroke-width="${w}"/><path d="M16 1v8M16 23v8M1 16h8M23 16h8" stroke="${c}" stroke-width="${w}"/>`;
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" shape-rendering="crispEdges">${ring('#000', 5)}${ring('#fff', 2)}<rect x="14" y="14" width="4" height="4" fill="#ff8a1e" stroke="#000"/></svg>`;
    return `url("data:image/svg+xml,${encodeURIComponent(svg)}") 16 16, crosshair`;
  })();
  const updateAim = () => {
    const cam = engine.camera, p = game.player;
    const ray = cam.screenRay(mx, my, canvas.clientWidth, canvas.clientHeight, engine.scale, engine.dpr);
    const t = (1 - ray.origin[1]) / ray.dir[1];
    const hx = ray.origin[0] + ray.dir[0] * t, hz = ray.origin[2] + ray.dir[2] * t;
    p.mouseYaw = Math.atan2(hx - p.x, hz - p.z);
  };
  canvas.addEventListener('pointermove', (e) => { if (e.pointerType === 'mouse') { mx = e.offsetX; my = e.offsetY; mouseT = performance.now(); inside = true; } });
  canvas.addEventListener('pointerdown', (e) => {
    if (game.state === 'install') { game.installer.skip(); return; }
    if (e.pointerType !== 'mouse') return;
    mx = e.offsetX; my = e.offsetY; mouseT = performance.now(); inside = true; mouseMode = true;
    if (e.button === 0) { game.btn.attack = true; game.btn.attackPressed = true; }
    if (e.button === 2) game.btn.special = true;
  });
  addEventListener('pointerup', (e) => { if (e.pointerType === 'mouse' && e.button === 0) game.btn.attack = false; });
  canvas.addEventListener('pointerleave', () => { mouseT = -10; inside = false; });
  // 자동 도트: 전투 중 2.5초 넘게 42fps 를 밑돌면 한 단계 굵게 (최대 2단계)
  let slowT = 0;
  const watchFps = (dt) => {
    if (engine.pixelScale || engine.coarser >= 2 || game.state !== 'play' || document.hidden) { slowT = 0; return; }
    slowT = engine.fps < 42 ? slowT + dt : Math.max(0, slowT - dt * 2);
    if (slowT > 2.5) { engine.coarser++; slowT = -4; }
  };
  installGamepad(game);
  const prevUpdate = engine.onUpdate;
  engine.onUpdate = (dt, t) => {
    const p = game.player, inp = engine.input;
    // 마우스로 공격하면 커서가 화면 안에 있는 동안 계속 마우스 조준 (가만히 쏘고 있어도 방향이 안 튐).
    // 키보드(J/K)로 공격하면 자동 조준으로 돌아가고, 그때는 최근에 마우스를 움직였을 때만 마우스 조준
    if (inp.pressed('j') || inp.pressed('k')) mouseMode = false;
    p.mouseActive = !coarse && game.state === 'play' && !game.attract && (mouseMode ? inside : performance.now() - mouseT < 2500);
    const cur = game.pad.on ? 'none' : !coarse && !game.attract && (game.state === 'play' || game.state === 'install') ? CROSS : '';
    if (cur !== lastCur) { canvas.style.cursor = lastCur = cur; } // 격납고(grab)는 CSS 커서 그대로
    if (p.mouseActive) updateAim();
    game.pad.poll(dt);
    if (game.pad.on) { p.mouseActive = game.pad.aim !== null; if (p.mouseActive) p.mouseYaw = game.pad.aim; }
    watchFps(dt);
    prevUpdate(dt, t);
  };

  // ---- 도트 크기 ----
  //  0 = 자동 (화면 높이에 맞춤 + 느린 기기면 스스로 한 단계 굵게), 1~8 = 고정
  const showDots = () => { $('dot-val').textContent = engine.pixelScale ? `×${engine.pixelScale}` : '자동'; };
  const setDots = (v) => { engine.pixelScale = Math.max(0, Math.min(8, v)); try { localStorage.setItem('mechaforge.dots', JSON.stringify(engine.pixelScale)); } catch { /* 무시 */ } showDots(); };
  $('dot-minus').addEventListener('click', () => setDots(engine.scale - 1));
  $('dot-plus').addEventListener('click', () => setDots(engine.scale + 1));
  addEventListener('keydown', (e) => { if (e.target?.tagName === 'TEXTAREA') return; if (e.key === '['|| e.key === '-') setDots(engine.scale - 1); if (e.key === ']' || e.key === '=') setDots(engine.scale + 1); });
  showDots();

  if (!/[?&](autotest|bench)\b/.test(location.search)) game.prologue.title();
  engine.start();
}

if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
else start();
