// 폰에서 앱처럼 굴러가게 하는 것들
//  설정(저장 'mf-auto', 'mf-vib'): 자동 공격, 진동
//  화면을 벗어나면 소리도 끄기, 싸우는 동안 화면 꺼짐 막기, 뒤로 가기 = 창 닫기/일시정지
//
//  앱이 뒤로 가거나 돌아올 때, 끝날 때, 안드로이드 뒤로 가기는 Main.cs 의 _Notification 이 알려 준다:
//    ApplicationPaused → Mobile.setHidden(true)     ApplicationResumed → Mobile.setHidden(false)
//    WMCloseRequest    → Mobile.pagehide()          WMGoBackRequest    → Mobile.backButton()
//    (프로젝트 설정 application/config/quit_on_go_back = false 여야 backButton 이 뜻대로 된다)
//  웹에서는 고도가 이 알림을 주지 않으므로 installMobile 이 브라우저 이벤트를 직접 듣는다
//  game/mobile.js 이식
using Godot;
using static MechaScrap.Dom;

namespace MechaScrap;

public static class Mobile
{
    // 뒤로 가기로 닫는 창: 위에 뜬 것부터 [화면, 누를 버튼]
    public static readonly string[][] BACK = [["setbox", "setclose"], ["savebox", "saveclose"], ["credits", "credclose"], ["achv", "achclose"], ["paused", "resume"], ["station", "stleave"], ["result", "tohangar"]];

    static bool read(string k, bool d) { try { var v = localStorage.getItem(k); return v == null ? d : v == "1"; } catch { return d; } }
    static void write(string k, bool v) { try { localStorage.setItem(k, v ? "1" : "0"); } catch { /* 저장 불가 */ } }

    static readonly bool web = OS.HasFeature("web");
    static bool js(string code) { try { return JavaScriptBridge.Eval(code, true).AsBool(); } catch { return false; } }

    // ---- Main.cs 가 부르는 것 ----
    static Game game;
    /// 앱이 뒤로 갔다 / 돌아왔다 (원본의 document.hidden + visibilitychange). 같은 값이면 아무 일도 없다
    public static void setHidden(bool v)
    {
        if (document == null || document.hidden == v) return;
        document.hidden = v;
        document.dispatchEvent(new DomEvent("visibilitychange"));
    }
    /// 창이 닫힌다 (소리 끄기, 진행 중이던 판의 기록 남기기)
    public static void pagehide() => window.dispatchEvent(new DomEvent("pagehide"));
    public static void pageshow() => window.dispatchEvent(new DomEvent("pageshow"));
    /// 안드로이드 뒤로 가기. 앱: 나갈 자리에서는 끄지 않고 뒤로 보낸다
    public static void backButton()
    {
        if (game?.back?.Invoke() == true) return;
        try
        {
            if (Godot.Engine.HasSingleton("AndroidRuntime"))
            {
                var act = Godot.Engine.GetSingleton("AndroidRuntime").Call("getActivity").AsGodotObject();
                if (act != null) { act.Call("moveTaskToBack", true); return; }
            }
        }
        catch { /* 아래로 */ }
        (Godot.Engine.GetMainLoop() as SceneTree)?.Quit();
    }

    // ---- 웹: 브라우저 이벤트. 콜백은 들고 있어야 사라지지 않는다 ----
    static readonly List<JavaScriptObject> held = [];
    static void listen(string target, string type, Action fn)
    {
        var cb = JavaScriptBridge.CreateCallback(Callable.From((Godot.Collections.Array _) => { try { fn(); } catch (Exception e) { Telemetry.error(e, type); } }));
        held.Add(cb); JavaScriptBridge.GetInterface(target).Call("addEventListener", type, cb);
    }

    // game.autoAtk, setAuto, canBuzz, vib, setVib, buzz, back 을 붙인다. native() 자리는 OS.HasFeature("mobile")
    public static void installMobile(Game game)
    {
        Mobile.game = game;
        var g = game; var p = g.player;
        Element D(string id) => document.getElementById(id);      // 원본의 $

        // ---- 자동 공격: 닿는 곳에 적이 있으면 알아서 때린다 (weapons.js manual). 터치 기기는 기본 켬 ----
        g.autoAtk = read("mf-auto", g.touch);
        g.setAuto = (v) => { g.autoAtk = v; write("mf-auto", v); };

        // ---- 진동 (안드로이드만. 아이폰 브라우저에는 없는 기능) ----
        g.canBuzz = g.touch && (web ? js("!!navigator.vibrate") : OS.HasFeature("mobile"));
        g.vib = read("mf-vib", true);
        g.setVib = (v) => { g.vib = v; write("mf-vib", v); if (v) g.buzz(30); };
        g.buzz = (ms) =>
        {
            if (!g.canBuzz || !g.vib || g.attract) return;
            // navigator.vibrate([떨기, 쉬기, 떨기, ...]). 고도는 한 번씩만 떨 수 있어 나눠서 부른다
            double at = 0;
            for (int i = 0; i < ms.Length; at += ms[i++])
            {
                if (i % 2 != 0) continue;
                int d = Math.roundi(ms[i]);
                if (at == 0) Godot.Input.VibrateHandheld(d); else setTimeout(() => Godot.Input.VibrateHandheld(d), at);
            }
        };
        { var orig = p.hurt; p.hurt = (dmg, dx, dz) => { double hp = p.hp; bool r = orig(dmg, dx, dz); if (p.hp < hp) { if (p.hp <= 0) g.buzz(90, 40, 180); else g.buzz(35); } return r; }; }
        { var orig = p.overdrive; p.overdrive = () => { bool r = orig(); if (r) g.buzz(70); return r; }; }

        // ---- 소리: 다른 앱으로 가면 멈추고 돌아오면 잇는다 ----
        document.addEventListener("visibilitychange", () => { g.sfx.sleep(document.hidden); });
        addEventListener("pagehide", () => g.sfx.sleep(true));
        addEventListener("pageshow", () => g.sfx.sleep(false));
        if (web)
        {
            listen("document", "visibilitychange", () => setHidden(js("document.hidden")));
            listen("window", "pagehide", pagehide);
            listen("window", "pageshow", pageshow);
        }

        // ---- 화면 꺼짐 막기: 판을 하는 동안만 ----
        //  웹의 고도는 화면 유지 기능이 없어서 navigator.wakeLock 을 직접 부른다. 숨겨지면 브라우저가 알아서 풀므로 돌아온 뒤 다시 건다
        bool locked = false;
        void keepOn(bool v)
        {
            if (!web) DisplayServer.ScreenSetKeepOn(v);
            else JavaScriptBridge.Eval(v
                ? "(() => { const w = window; if (!navigator.wakeLock || w._mfLock || w._mfAsk) return; w._mfAsk = 1; navigator.wakeLock.request('screen').then((l) => { w._mfLock = l; l.addEventListener('release', () => { if (w._mfLock === l) w._mfLock = null; }); }).catch(() => {}).finally(() => { w._mfAsk = 0; }); })()"
                : "(() => { const l = window._mfLock; window._mfLock = null; if (l) l.release().catch(() => {}); })()", true);
        }
        void wake()
        {
            bool want = !document.hidden && g.state is not ("hangar" or "over" or "victory" or "paused") && !g.attract;
            if (web) { if (want || locked) keepOn(want); locked = want; return; }   // 걸려 있으면 다시 걸지 않는다 (위의 _mfLock). 실패했으면 다음번에 또 해 본다
            if (want == locked) return;
            locked = want; keepOn(want);
        }
        if (g.touch) { if (!web) keepOn(false); setInterval(wake, 4000); } // 고도 앱은 처음에 '늘 켜 둠' 이라 꺼 놓고 시작한다

        // ---- 뒤로 가기 (안드로이드 버튼, 가장자리 밀기) ----
        //  닫을 창이 있으면 닫고, 싸우는 중이면 멈춘다. 격납고와 타이틀에서는 원래대로 나간다
        g.back = () =>
        {
            var top = BACK.find((q) => D(q[0]) != null && !D(q[0]).hidden);
            if (top != null) { D(top[1]).click(); return true; }
            if (g.state == "play" && !g.attract) { g.pause(true); return true; }
            return g.state is not ("hangar" or "play"); // 카드 고르기, 장착 연출 등: 나가지지만 않게
        };
        // 앱: Main.cs → backButton(). 웹의 폰: 기록을 하나 넣어 두고 뒤로 가기를 받는다
        if (web && g.touch)
        {
            bool armed = false;
            void arm() { if (armed) return; armed = js("(() => { try { history.pushState({ mf: 1 }, ''); return true; } catch { return false; } })()"); }
            listen("window", "pointerup", arm); // 손을 댄 뒤에 넣은 기록만 브라우저가 인정한다
            listen("window", "touchend", arm);  // 고도가 touchstart 를 막아 pointerup 이 안 오는 브라우저 대비
            listen("window", "popstate", () => { armed = false; if (g.back()) arm(); else JavaScriptBridge.Eval("history.back()", true); });
        }
    }
}
