// 게임패드 (표준 배치). 원본은 브라우저의 Gamepad API, 여기는 Godot.Input 의 조이패드를 같은 번호로 바꿔 읽는다
//  전투: 왼쪽 스틱/십자 = 이동, 오른쪽 스틱 = 조준 + 사격, A = 대시, X/RT = 공격, B/RB = 특수기, Y = 변형, LB/LT = 오버드라이브, Start = 일시정지
//  메뉴: 십자/왼쪽 스틱 = 옮기기, A = 고르기, B = 닫기, Start = 출격/계속하기
//  마지막으로 만진 입력이 패드면 <html> 에 ui-pad 를 달고, 화면의 키 글자를 패드 글자로 바꾼다
//  game/gamepad.js 이식
using Godot;
using static MechaScrap.Dom;
namespace MechaScrap;

public class PadState
{
    public bool on, fire; public double? aim; public List<bool> prev = []; public string nav = "", screen; public double navT; public Element el; public double[] at;
    public Action<double> poll;                                   // ui 가 매 프레임 부른다
}
public static class Gamepad
{
    public const double DEAD = 0.22;
    static readonly Obj<string> HUD_KEYS = new() { ["dashline"] = "A", ["spline"] = "B", ["modeline"] = "Y", ["odline"] = "LB" };
    // 튜토리얼에서 쓰는 키 → 패드 글자
    public static readonly Obj<string> PAD_KEY = new() { ["1"] = "A", ["W"] = "L", ["J"] = "X", ["K"] = "B", ["SPACE"] = "A", ["Space"] = "A", ["E"] = "Y", ["Q"] = "LB" };
    // 위에 뜬 창부터
    static readonly string[] SCREENS = ["setbox", "savebox", "credits", "achv", "paused", "station", "levelup", "result", "story", "title", "hangar"];
    // 창마다 처음 고를 버튼, 닫기 버튼
    static readonly Obj<string> FIRST = new() { ["setbox"] = "setclose", ["title"] = "tstart", ["story"] = "storygo", ["hangar"] = "launch", ["paused"] = "resume", ["station"] = "stleave", ["result"] = "retry", ["achv"] = "achclose", ["credits"] = "credclose", ["savebox"] = "saveclose" };
    static readonly Obj<string> BACK = new() { ["setbox"] = "setclose", ["paused"] = "resume", ["achv"] = "achclose", ["credits"] = "credclose", ["savebox"] = "saveclose", ["station"] = "stleave" };
    static readonly Obj<double[]> DIRS = new() { ["l"] = [-1, 0], ["r"] = [1, 0], ["u"] = [0, -1], ["d"] = [0, 1] };

    // ---- 표준 배치 번호: 0 A, 1 B, 2 X, 3 Y, 4 LB, 5 RB, 6 LT, 7 RT, 8 Back, 9 Start, 10 LS, 11 RS, 12~15 십자 위/아래/왼/오른, 16 Guide ----
    //  6, 7 은 고도에서는 축이라 따로 읽는다 (Invalid 자리)
    static readonly JoyButton[] STD = [JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Y, JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.Invalid, JoyButton.Invalid,
        JoyButton.Back, JoyButton.Start, JoyButton.LeftStick, JoyButton.RightStick, JoyButton.DpadUp, JoyButton.DpadDown, JoyButton.DpadLeft, JoyButton.DpadRight, JoyButton.Guide];
    const double TRIGGER = 30 / 255.0;                            // 크롬이 방아쇠를 '눌림'으로 치는 깊이
    static List<bool> buttonsOf(int dev)
    {
        var r = new List<bool>();
        for (int i = 0; i < STD.Length; i++) r.Add(i == 6 ? Godot.Input.GetJoyAxis(dev, JoyAxis.TriggerLeft) > TRIGGER : i == 7 ? Godot.Input.GetJoyAxis(dev, JoyAxis.TriggerRight) > TRIGGER : Godot.Input.IsJoyButtonPressed(dev, STD[i]));
        return r;
    }
    // 쓸 패드: 배치를 아는 것 먼저 (원본은 단추가 10개 이상인 첫 번째). 없으면 -1
    static int findPad()
    {
        var all = Godot.Input.GetConnectedJoypads();
        foreach (int d in all) if (Godot.Input.IsJoyKnown(d)) return d;
        return all.Count > 0 ? all[0] : -1;
    }

    // game.pad 를 붙인다 (ui 가 Game 을 만든 뒤에 부른다). 'mf-pad' 이벤트는 window 로 보낸다 (Tutorial.cs 가 듣는다)
    public static void installGamepad(Game game)
    {
        Element D(string id) => document.getElementById(id); var root = document.documentElement;   // D: 원본의 $
        var S = new PadState();
        game.pad = S;

        void setOn(bool v)
        {
            if (S.on == v) return;
            S.on = v; root.classList.toggle("ui-pad", v);
            foreach (var (id, k) in HUD_KEYS) { var el = D(id)?.querySelector("kbd"); if (el != null) { if (string.IsNullOrEmpty(el.dataset["key"])) el.dataset["key"] = el.textContent; el.textContent = v ? k : el.dataset["key"]; } }
            dispatchEvent(new DomEvent("mf-pad")); // 튜토리얼 키 그림도 바꾸게
            if (!v) { focus(null); S.aim = null; game.engine.input.pad = null; if (S.fire) { S.fire = false; game.btn.attack = false; } }
        }
        addEventListener("keydown", (e) => { if (e.isTrusted) setOn(false); }, true);
        addEventListener("pointerdown", (e) => { if (e.isTrusted) setOn(false); }, true);
        addEventListener("pointermove", (e) => { if (e.isTrusted && e.pointerType == "mouse" && Math.abs(e.movementX) + Math.abs(e.movementY) > 6) setOn(false); }, true);

        // ---- 메뉴: 보이는 버튼 사이를 방향으로 옮긴다 ----
        void hover(Element el, string type) => el?.dispatchEvent(new DomEvent(type) { pointerType = "mouse", bubbles = false });
        void focus(Element el)
        {
            if (S.el == el) return;
            if (S.el != null) { S.el.classList.remove("padsel"); hover(S.el, "pointerleave"); }
            S.el = el;
            if (el != null) { el.classList.add("padsel"); el.scrollIntoView(); hover(el, "pointerenter"); }
        }
        List<Element> buttons(Element scr) => scr.querySelectorAll("button, a.btn").filter((b) => !b.disabled && b.getClientRects().Count > 0);
        double[] mid(Element el) { var r = el.getBoundingClientRect(); return [r.left + r.width / 2, r.top + r.height / 2]; }
        void move(List<Element> list, double[] dir)
        {
            if (S.el == null) return;
            double dx = dir[0], dy = dir[1];
            var at = mid(S.el); double x = at[0], y = at[1]; Element best = null; double bs = 1e9;
            foreach (var b in list)
            {
                if (b == S.el) continue;
                var bm = mid(b); double bx = bm[0], by = bm[1], f = (bx - x) * dx + (by - y) * dy, s = Math.abs((bx - x) * dy) + Math.abs((by - y) * dx);
                if (f < 4) continue;
                double c = f + s * 2.2; if (c < bs) { bs = c; best = b; }
            }
            if (best != null) { focus(best); game.sfx.play("hover"); }
        }

        void menu(Func<int, bool> edge, string dir, double dt)
        {
            var id = SCREENS.find((q) => D(q) != null && !D(q).hidden);
            if (id == null) { focus(null); S.screen = null; return; }
            var list = buttons(D(id));
            // 고른 버튼이 다시 그려져 사라졌으면 가장 가까운 자리의 버튼으로 잇는다
            if (S.screen != id) { S.screen = id; S.at = null; focus(D(FIRST[id]) ?? (list.Count > 0 ? list[0] : null)); }
            else if (S.el == null || !list.Contains(S.el))
            {
                var at = S.at; var best = list.Count > 0 ? list[0] : null; double bd = 1e9;
                if (at != null) foreach (var b in list) { var m = mid(b); double d = Math.hypot(m[0] - at[0], m[1] - at[1]); if (d < bd) { bd = d; best = b; } }
                focus(best);
            }
            if (S.el != null) S.at = mid(S.el);
            // 누르고 있으면 0.35초 뒤부터 이어서 옮긴다
            if (dir != S.nav) { S.nav = dir; S.navT = 0.35; if (dir != "") move(list, DIRS[dir]); }
            else if (dir != "" && (S.navT -= dt) <= 0) { S.navT = 0.11; move(list, DIRS[dir]); }
            if (game.freshScreen(D(id), edge(0) || edge(2))) return; // 뜬 직후의 연타는 무시
            if (edge(0) && S.el != null) { var el = S.el; el.focus(preventScroll: true); el.click(); }
            if (edge(1) && BACK[id] != null) D(BACK[id]).click();
            if (edge(9)) { if (id == "hangar") D(D("hresume").hidden ? "launch" : "hresume").click(); else if (id == "title") D("tstart").click(); else if (id == "paused") D("resume").click(); }
        }

        // ---- 진동: 화면 흔들림이 커지는 순간에만 (흔들림 끔이면 진동도 없음) ----
        double lastTr = 0;
        void rumble(int gp)
        {
            double t = game.fx.trauma;
            if (t > lastTr + 0.06) Godot.Input.StartJoyVibration(gp, (float)Math.min(1, t * 0.9), (float)Math.min(1, t * 1.3), (float)((90 + t * 160) / 1000)); // (약한 쪽, 강한 쪽, 초)
            lastTr = t;
        }

        // 매 프레임, 게임 업데이트 전에
        S.poll = (dt) =>
        {
            int gp = findPad();
            if (gp < 0) { if (S.on) { setOn(false); game.pause(true); } return; } // 패드가 빠지면 멈춘다
            var down = buttonsOf(gp); bool edge(int i) => down[i] && !(i < S.prev.Count && S.prev[i]);
            double[] stick(JoyAxis ax, JoyAxis ay) { double x = Godot.Input.GetJoyAxis(gp, ax), y = Godot.Input.GetJoyAxis(gp, ay), l = Math.hypot(x, y); if (l < DEAD) return null; double k = Math.min(1, (l - DEAD) / (0.95 - DEAD)) / l; return [x * k, y * k]; }
            var L = stick(JoyAxis.LeftX, JoyAxis.LeftY); var R = stick(JoyAxis.RightX, JoyAxis.RightY);
            double dx = (down[15] ? 1 : 0) - (down[14] ? 1 : 0), dy = (down[13] ? 1 : 0) - (down[12] ? 1 : 0);
            bool push(double[] v) => v != null && Math.hypot(v[0], v[1]) > 0.4; // 쏠린 스틱이 마우스 조작을 빼앗지 않게
            bool any = false; for (int i = 0; i < down.Count; i++) if (edge(i)) any = true;
            if (push(L) || push(R) || any) setOn(true);
            if (S.on)
            {
                bool play = game.state == "play" && !game.attract; var b = game.btn;
                double[] mv = dx != 0 || dy != 0 ? [dx, dy] : L;
                game.engine.input.pad = play && mv != null ? (mv[0], -mv[1]) : null;
                if (play)
                {
                    focus(null); S.screen = null;
                    if (document.activeElement?.tagName == "BUTTON") document.activeElement.blur();
                    S.aim = null;
                    if (R != null) { var d = game.engine.camera.groundDirection(R[0], -R[1]); S.aim = Math.atan2(d[0], d[2]); }
                    bool fire = down[2] || down[7] || R != null;
                    if (fire && !S.fire) b.attackPressed = true;
                    if (fire != S.fire) { S.fire = fire; b.attack = fire; }
                    if (edge(0)) b.dash = true;
                    if (edge(1) || edge(5)) b.special = true;
                    if (edge(3)) b.mode = true;
                    if (edge(4) || edge(6)) b.overdrive = true;
                    if (edge(9)) game.pause(true);
                    rumble(gp);
                }
                else
                {
                    S.aim = null;
                    if (S.fire) { S.fire = false; b.attack = false; }
                    if (game.state == "install") { if (edge(0) || edge(2)) b.attackPressed = true; }
                    else menu(edge, dx > 0 || (L != null && L[0] > 0.6) ? "r" : dx < 0 || (L != null && L[0] < -0.6) ? "l" : dy > 0 || (L != null && L[1] > 0.6) ? "d" : dy < 0 || (L != null && L[1] < -0.6) ? "u" : "", dt);
                }
            }
            S.prev = down;
        };
    }
}
