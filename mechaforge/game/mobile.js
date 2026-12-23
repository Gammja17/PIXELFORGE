// 폰에서 앱처럼 굴러가게 하는 것들
//  설정(저장 'mf-auto', 'mf-vib'): 자동 공격, 진동
//  화면을 벗어나면 소리도 끄기, 싸우는 동안 화면 꺼짐 막기, 뒤로 가기 = 창 닫기/일시정지

const wrap = (obj, name, fn) => { const orig = obj[name].bind(obj); obj[name] = (...a) => fn(orig, ...a); };
const $ = (id) => document.getElementById(id);
// 안드로이드 앱(app/, Capacitor)으로 감쌌을 때만 있다. 웹에서는 null
export const native = () => { const C = window.Capacitor; return C?.isNativePlatform?.() ? C.Plugins : null; };
const read = (k, d) => { try { const v = localStorage.getItem(k); return v === null ? d : v === '1'; } catch { return d; } };
const write = (k, v) => { try { localStorage.setItem(k, v ? '1' : '0'); } catch { /* 저장 불가 */ } };

// 뒤로 가기로 닫는 창: 위에 뜬 것부터 [화면, 누를 버튼]
const BACK = [['setbox', 'setclose'], ['savebox', 'saveclose'], ['credits', 'credclose'], ['achv', 'achclose'], ['paused', 'resume'], ['station', 'stleave'], ['result', 'tohangar']];

export function installMobile(game) {
  const g = game, p = g.player;

  // ---- 자동 공격: 닿는 곳에 적이 있으면 알아서 때린다 (weapons.js manual). 터치 기기는 기본 켬 ----
  g.autoAtk = read('mf-auto', g.touch);
  g.setAuto = (v) => { g.autoAtk = v; write('mf-auto', v); };

  // ---- 진동 (안드로이드만. 아이폰 브라우저에는 없는 기능) ----
  g.canBuzz = g.touch && !!navigator.vibrate;
  g.vib = read('mf-vib', true);
  g.setVib = (v) => { g.vib = v; write('mf-vib', v); if (v) g.buzz(30); };
  g.buzz = (ms) => { if (g.canBuzz && g.vib && !g.attract) try { navigator.vibrate(ms); } catch { /* 무시 */ } };
  wrap(p, 'hurt', (orig, ...a) => { const hp = p.hp, r = orig(...a); if (p.hp < hp) g.buzz(p.hp <= 0 ? [90, 40, 180] : 35); return r; });
  wrap(p, 'overdrive', (orig, ...a) => { const r = orig(...a); if (r) g.buzz(70); return r; });

  // ---- 소리: 다른 앱으로 가면 멈추고 돌아오면 잇는다 ----
  document.addEventListener('visibilitychange', () => { g.sfx.sleep(document.hidden); });
  addEventListener('pagehide', () => g.sfx.sleep(true));
  addEventListener('pageshow', () => g.sfx.sleep(false));

  // ---- 화면 꺼짐 막기: 판을 하는 동안만 ----
  let lock = null, asking = false;
  const wake = async () => {
    const want = !document.hidden && !['hangar', 'over', 'victory', 'paused'].includes(g.state) && !g.attract;
    if (!navigator.wakeLock || asking || want === !!lock) return;
    asking = true;
    try {
      if (want) { const l = lock = await navigator.wakeLock.request('screen'); l.addEventListener('release', () => { if (lock === l) lock = null; }); }
      else { const l = lock; lock = null; await l.release(); }
    } catch { lock = null; } finally { asking = false; }
  };
  if (g.touch) setInterval(wake, 4000);

  // ---- 뒤로 가기 (안드로이드 버튼, 가장자리 밀기) ----
  //  닫을 창이 있으면 닫고, 싸우는 중이면 멈춘다. 격납고와 타이틀에서는 원래대로 나간다
  g.back = () => {
    const top = BACK.find(([id]) => $(id) && !$(id).hidden);
    if (top) { $(top[1]).click(); return true; }
    if (g.state === 'play' && !g.attract) { g.pause(true); return true; }
    return !['hangar', 'play'].includes(g.state); // 카드 고르기, 장착 연출 등: 나가지지만 않게
  };
  const A = native()?.App;
  if (A) A.addListener('backButton', () => { if (!g.back()) A.minimizeApp(); }); // 앱: 나갈 자리에서는 끄지 않고 뒤로 보낸다
  else if (g.touch) {
    let armed = false;
    const arm = () => { if (armed) return; try { history.pushState({ mf: 1 }, ''); armed = true; } catch { /* 막힌 환경 */ } };
    addEventListener('pointerup', arm); // 손을 댄 뒤에 넣은 기록만 브라우저가 인정한다
    addEventListener('popstate', () => { armed = false; if (g.back()) arm(); else history.back(); });
  }
}
