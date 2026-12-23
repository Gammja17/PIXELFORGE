// 게임패드 (표준 배치). 브라우저의 Gamepad API 만 쓴다
//  전투: 왼쪽 스틱/십자 = 이동, 오른쪽 스틱 = 조준 + 사격, A = 대시, X/RT = 공격, B/RB = 특수기, Y = 변형, LB/LT = 오버드라이브, Start = 일시정지
//  메뉴: 십자/왼쪽 스틱 = 옮기기, A = 고르기, B = 닫기, Start = 출격/계속하기
//  마지막으로 만진 입력이 패드면 <html> 에 ui-pad 를 달고, 화면의 키 글자를 패드 글자로 바꾼다

const DEAD = 0.22;
const HUD_KEYS = { dashline: 'A', spline: 'B', modeline: 'Y', odline: 'LB' };
// 튜토리얼에서 쓰는 키 → 패드 글자
export const PAD_KEY = { W: 'L', J: 'X', K: 'B', SPACE: 'A', Space: 'A', E: 'Y', Q: 'LB', 1: 'A' };
// 위에 뜬 창부터
const SCREENS = ['setbox', 'savebox', 'credits', 'achv', 'paused', 'station', 'levelup', 'result', 'story', 'title', 'hangar'];

export function installGamepad(game) {
  const $ = (id) => document.getElementById(id), root = document.documentElement;
  const S = { on: false, aim: null, prev: [], fire: false, nav: '', navT: 0, el: null, screen: null };
  game.pad = S;

  const setOn = (v) => {
    if (S.on === v) return;
    S.on = v; root.classList.toggle('ui-pad', v);
    for (const [id, k] of Object.entries(HUD_KEYS)) { const el = $(id)?.querySelector('kbd'); if (el) { el.dataset.key ||= el.textContent; el.textContent = v ? k : el.dataset.key; } }
    dispatchEvent(new Event('mf-pad')); // 튜토리얼 키 그림도 바꾸게
    if (!v) { focus(null); S.aim = null; game.engine.input.pad = null; if (S.fire) { S.fire = false; game.btn.attack = false; } }
  };
  addEventListener('keydown', (e) => { if (e.isTrusted) setOn(false); }, true);
  addEventListener('pointerdown', (e) => { if (e.isTrusted) setOn(false); }, true);
  addEventListener('pointermove', (e) => { if (e.isTrusted && e.pointerType === 'mouse' && Math.abs(e.movementX) + Math.abs(e.movementY) > 6) setOn(false); }, true);

  // ---- 메뉴: 보이는 버튼 사이를 방향으로 옮긴다 ----
  const hover = (el, type) => el?.dispatchEvent(new PointerEvent(type, { pointerType: 'mouse' }));
  function focus(el) {
    if (S.el === el) return;
    if (S.el) { S.el.classList.remove('padsel'); hover(S.el, 'pointerleave'); }
    S.el = el;
    if (el) { el.classList.add('padsel'); el.scrollIntoView({ block: 'nearest' }); hover(el, 'pointerenter'); }
  }
  const buttons = (scr) => [...scr.querySelectorAll('button, a.btn')].filter((b) => !b.disabled && b.getClientRects().length);
  const mid = (el) => { const r = el.getBoundingClientRect(); return [r.left + r.width / 2, r.top + r.height / 2]; };
  function move(list, dx, dy) {
    if (!S.el) return;
    const [x, y] = mid(S.el); let best = null, bs = 1e9;
    for (const b of list) {
      if (b === S.el) continue;
      const [bx, by] = mid(b), f = (bx - x) * dx + (by - y) * dy, s = Math.abs((bx - x) * dy) + Math.abs((by - y) * dx);
      if (f < 4) continue;
      const c = f + s * 2.2; if (c < bs) { bs = c; best = b; }
    }
    if (best) { focus(best); game.sfx.play('hover'); }
  }
  // 창마다 처음 고를 버튼
  const FIRST = { setbox: 'setclose', title: 'tstart', story: 'storygo', hangar: 'launch', paused: 'resume', station: 'stleave', result: 'retry', achv: 'achclose', credits: 'credclose', savebox: 'saveclose' };
  const BACK = { setbox: 'setclose', paused: 'resume', achv: 'achclose', credits: 'credclose', savebox: 'saveclose', station: 'stleave' };

  function menu(edge, dir, dt) {
    const id = SCREENS.find((q) => $(q) && !$(q).hidden);
    if (!id) { focus(null); S.screen = null; return; }
    const list = buttons($(id));
    // 고른 버튼이 다시 그려져 사라졌으면 가장 가까운 자리의 버튼으로 잇는다
    if (S.screen !== id) { S.screen = id; S.at = null; focus($(FIRST[id]) || list[0] || null); }
    else if (!S.el || !list.includes(S.el)) {
      const at = S.at; let best = list[0] || null, bd = 1e9;
      if (at) for (const b of list) { const [x, y] = mid(b), d = Math.hypot(x - at[0], y - at[1]); if (d < bd) { bd = d; best = b; } }
      focus(best);
    }
    if (S.el) S.at = mid(S.el);
    // 누르고 있으면 0.35초 뒤부터 이어서 옮긴다
    if (dir !== S.nav) { S.nav = dir; S.navT = 0.35; if (dir) move(list, ...DIRS[dir]); }
    else if (dir && (S.navT -= dt) <= 0) { S.navT = 0.11; move(list, ...DIRS[dir]); }
    if (game.freshScreen($(id), edge(0) || edge(2))) return; // 뜬 직후의 연타는 무시
    if (edge(0) && S.el) { const el = S.el; el.focus?.({ preventScroll: true }); el.click(); }
    if (edge(1) && BACK[id]) $(BACK[id]).click();
    if (edge(9)) { if (id === 'hangar') $($('hresume').hidden ? 'launch' : 'hresume').click(); else if (id === 'title') $('tstart').click(); else if (id === 'paused') $('resume').click(); }
  }
  const DIRS = { l: [-1, 0], r: [1, 0], u: [0, -1], d: [0, 1] };

  // ---- 진동: 화면 흔들림이 커지는 순간에만 (흔들림 끔이면 진동도 없음) ----
  let lastTr = 0;
  const rumble = (gp) => {
    const t = game.fx.trauma;
    if (t > lastTr + 0.06) gp.vibrationActuator?.playEffect?.('dual-rumble', { duration: 90 + t * 160, strongMagnitude: Math.min(1, t * 1.3), weakMagnitude: Math.min(1, t * 0.9) })?.catch?.(() => {});
    lastTr = t;
  };

  /** 매 프레임, 게임 업데이트 전에 */
  S.poll = (dt) => {
    let gp = null;
    try { for (const q of navigator.getGamepads?.() || []) if (q && q.connected && q.buttons.length >= 10) { gp = q; break; } } catch { /* 막힌 환경 */ }
    if (!gp) { if (S.on) { setOn(false); game.pause(true); } return; } // 패드가 빠지면 멈춘다
    const down = gp.buttons.map((b) => b.pressed || b.value > 0.5), edge = (i) => down[i] && !S.prev[i];
    const stick = (i) => { const x = gp.axes[i] || 0, y = gp.axes[i + 1] || 0, l = Math.hypot(x, y); if (l < DEAD) return null; const k = Math.min(1, (l - DEAD) / (0.95 - DEAD)) / l; return [x * k, y * k]; };
    const L = stick(0), R = stick(2);
    const dx = (down[15] ? 1 : 0) - (down[14] ? 1 : 0), dy = (down[13] ? 1 : 0) - (down[12] ? 1 : 0);
    const push = (v) => v && Math.hypot(v[0], v[1]) > 0.4; // 쏠린 스틱이 마우스 조작을 빼앗지 않게
    if (push(L) || push(R) || down.some((v, i) => v && !S.prev[i])) setOn(true);
    if (S.on) {
      const play = game.state === 'play' && !game.attract, b = game.btn;
      const mv = dx || dy ? [dx, dy] : L;
      game.engine.input.pad = play && mv ? { x: mv[0], y: -mv[1] } : null;
      if (play) {
        focus(null); S.screen = null;
        if (document.activeElement?.tagName === 'BUTTON') document.activeElement.blur();
        S.aim = null;
        if (R) { const d = game.engine.camera.groundDirection(R[0], -R[1]); S.aim = Math.atan2(d[0], d[2]); }
        const fire = !!(down[2] || down[7] || R);
        if (fire && !S.fire) b.attackPressed = true;
        if (fire !== S.fire) { S.fire = fire; b.attack = fire; }
        if (edge(0)) b.dash = true;
        if (edge(1) || edge(5)) b.special = true;
        if (edge(3)) b.mode = true;
        if (edge(4) || edge(6)) b.overdrive = true;
        if (edge(9)) game.pause(true);
        rumble(gp);
      } else {
        S.aim = null;
        if (S.fire) { S.fire = false; b.attack = false; }
        if (game.state === 'install') { if (edge(0) || edge(2)) b.attackPressed = true; }
        else menu(edge, dx > 0 || (L && L[0] > 0.6) ? 'r' : dx < 0 || (L && L[0] < -0.6) ? 'l' : dy > 0 || (L && L[1] > 0.6) ? 'd' : dy < 0 || (L && L[1] < -0.6) ? 'u' : '', dt);
      }
    }
    S.prev = down;
  };
}
