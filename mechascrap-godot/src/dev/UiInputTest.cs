// UI 입력 시험: Godot 입력 이벤트를 만들어 UiRoot 에 넣고 브라우저와 같은 이벤트가 같은 순서로 나오는지 본다
//  tools/run.sh 1280x720 -- uiinput
using Godot;
using static MechaScrap.Dom;

namespace MechaScrap;

public partial class UiInputTest(string[] a) : Godot.Node
{
    readonly string[] args = a; UiRoot ui; int step, wait, bad; readonly List<string> log = [];
    static Element E(string id) => document.getElementById(id);
    public override void _Ready() { Start(false); }
    void Start(bool coarse) { Engine.forceTouch = coarse; ui = new UiRoot(FileAccess.GetFileAsString("res://assets/ui/page.html")); AddChild(ui); ui.fix(1280, 720, 1); foreach (var t in (string[])["pointerdown", "pointerup", "pointercancel", "click", "keydown", "blur", "resize", "wheel", "lostpointercapture"]) addEventListener(t, (e) => log.Add($"{t}:{(e.target is Element q ? q.id != "" ? "#" + q.id : q.tag : "window")}{(e.pointerType == "touch" ? "~" : "")}"), true); }
    void Check(string name, string want) { var got = string.Join(' ', log); log.Clear(); bool ok = got == want; if (!ok) bad++; GD.Print(ok ? "통과 " : "실패 ", name, ok ? "" : $"\n   기대 {want}\n   실제 {got}"); }
    void Is(string name, object got, object want) { bool ok = Equals(got, want); if (!ok) bad++; GD.Print(ok ? "통과 " : "실패 ", name, ok ? "" : $": 기대 {want}, 실제 {got}"); }
    static Vector2 Mid(Element e) { var r = e.getBoundingClientRect(); return new Vector2((float)(r.left + r.width / 2), (float)(r.top + r.height / 2)); }
    bool M(Vector2 p) => ui.input(new InputEventMouseMotion { Position = p }); bool B(Vector2 p, bool on, MouseButton b = MouseButton.Left) => ui.input(new InputEventMouseButton { Position = p, Pressed = on, ButtonIndex = b, Factor = 1 });
    bool T(int i, Vector2 p, bool on) => ui.input(new InputEventScreenTouch { Index = i, Position = p, Pressed = on }); bool D(int i, Vector2 p) => ui.input(new InputEventScreenDrag { Index = i, Position = p });
    bool K(Key k, bool on = true, bool shift = false) => ui.input(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = on, ShiftPressed = shift });
    public override void _Process(double dt)
    {
        if (wait-- > 0) return; wait = 2;
        switch (step++)
        {
            case 0: E("hangar").hidden = true; E("title").hidden = false; break;
            case 1:
            {
                var b = E("tstart"); var p = Mid(b); int n = 0; b.onclick = (_) => n++; Is("마우스 이동은 UI 가 가져감", M(p), true); Is(":hover", b.matches(":hover"), true); B(p, true); Is(":active", b.matches(":active"), true); Is("포커스", document.activeElement, b); Is(":focus-visible 아님", b.matches(":focus-visible"), false); B(p, false); Is(":active 끝", b.matches(":active"), false); Is("onclick", n, 1); Check("마우스 클릭", "pointerdown:#tstart pointerup:#tstart click:#tstart");
                B(p, true); M(new Vector2(640, 20)); B(new Vector2(640, 20), false); Is("밖에서 떼면 click 없음", n, 1); log.Clear();
                b.disabled = true; B(p, true); B(p, false); Is("disabled", n, 1); b.disabled = false; log.Clear();
                Is("빈 곳은 게임으로", M(new Vector2(640, 100)), false); b.focus(); K(Key.Enter); K(Key.Enter, false); Is("Enter", n, 2); K(Key.Space); Is("Space 는 뗄 때", n, 2); K(Key.Space, false); Is("Space", n, 3); log.Clear();
                K(Key.Tab); K(Key.Tab, false); Is("Tab", document.activeElement.id, "tbuild"); Is("Tab 은 :focus-visible", document.activeElement.matches(":focus-visible"), true); document.activeElement.blur(); log.Clear(); break;
            }
            case 2: { int n = 0; var b = E("tstart"); b.addEventListener("pointerdown", (e) => e.preventDefault()); b.onclick = (_) => n++; var p = Mid(b); T(0, p, true); T(1, Mid(E("tbuild")), true); T(1, Mid(E("tbuild")), false); T(0, p, false); Is("두 손가락", n, 1); Check("터치 두 개", "pointerdown:#tstart~ pointerdown:#tbuild~ pointerup:#tbuild~ lostpointercapture:#tbuild~ click:#tbuild~ pointerup:#tstart~ lostpointercapture:#tstart~ click:#tstart~"); break; }
            case 3: { E("title").hidden = true; E("credits").hidden = false; break; }
            case 4:
            {
                var s = E("credits").querySelectorAll("*").Find((q) => q.cs.scrollY && q.MaxScroll > 1); Is("스크롤 상자", s != null, true); if (s == null) break; var p = Mid(s); T(0, p, true); D(0, p - new Vector2(0, 20)); D(0, p - new Vector2(0, 60)); Is("끌어 스크롤", Math.round(s.scrollTop), 40.0); T(0, p - new Vector2(0, 60), false);
                Is("스크롤이면 pointercancel", log.Exists((q) => q.StartsWith("pointercancel")) && !log.Exists((q) => q.StartsWith("click")), true); log.Clear(); s.scrollTop = 0; B(p, true, MouseButton.WheelDown); wait = 40; break;
            }
            case 5: { var s = E("credits").querySelectorAll("*").Find((q) => q.cs.scrollY && q.MaxScroll > 1); Is("휠", s.scrollTop, 100.0); log.Clear(); var r = s.getBoundingClientRect(); var (y0, y1, x0, x1) = s.BarRect(); var p = new Vector2((float)(r.left + (x0 + x1) / 2), (float)(r.top + (y0 + y1) / 2)); B(p, true); M(p + new Vector2(0, 2000)); B(p, false); Is("막대 끌기", Math.abs(s.scrollY - s.MaxScroll) < 1, true); log.Clear(); break; }
            case 6: { E("credits").hidden = true; E("savebox").hidden = false; break; }
            case 7: { var t = E("savetext"); int n = 0; t.oninput = (_) => n++; var p = Mid(t); B(p, true); B(p, false); Is("글 상자 포커스", document.activeElement, t); ui.GetChild<TextEdit>(0).InsertTextAtCaret("붙여 넣은 글"); wait = 4; log.Clear(); break; }
            case 8: { var t = E("savetext"); Is("글 상자 값", t.value, "붙여 넣은 글"); t.value = "바꿈"; Is("코드로 바꿈", ui.GetChild<TextEdit>(0).Text, "바꿈"); E("savebox").hidden = true; wait = 3; break; }
            case 9: { Is("숨기면 포커스 잃음", document.activeElement, document.body); int n = 0; var d = document.createElement("div"); d.style.cssText = "position:fixed;left:0;top:0;width:20px;height:20px;background:red;animation:cpop .1s 1"; d.addEventListener("animationend", (e) => { n++; d.remove(); }); document.body.append(d); d.dataset["n"] = "1"; log.Clear(); wait = 30; break; }
            case 10: { Is("animationend", document.querySelector("[data-n]"), null); ui.fix(800, 360, 1); Check("크기", "resize:window"); Is("innerWidth", innerWidth, 800.0); break; }
            case 11:
            {
                ui.fix(1280, 720, 1); E("title").hidden = true; E("credits").hidden = false; document.Flush(); var s = E("credits").querySelectorAll("*").Find((q) => q.cs.scrollY && q.MaxScroll > 1); s.scrollTop = 120; ui.fix(900, 600, 1); var r = E("credits").firstElementChild.getBoundingClientRect(); Is("크기를 바꾸면 다시 배치", Math.abs(r.left + r.width / 2 - 450) < 1, true); Is("스크롤 자리는 그대로", s.scrollTop, 120.0); E("credits").hidden = true; log.Clear(); break;
            }
            case 12: { E("title").hidden = true; E("title").innerHTML = "<button id=hb>x</button>"; Is("숨은 단추는 포커스 못 받음", (E("hb").offsetParent, document.activeElement), ((Element)null, document.body)); int n = 0; addEventListener("zz", () => n++); reset(); ui = null; dispatchEvent(new DomEvent("zz")); Is("reset 뒤 이벤트 없음", n, 0); Start(true); break; }
            case 13: { E("hangar").hidden = true; E("title").hidden = false; var p = Mid(E("tstart")); int n = 0; E("tstart").onclick = (_) => n++; T(0, p, true); T(0, p, false); Is("reset 뒤 다시 만든 화면", n, 1); break; }
            case 14: GD.Print(bad == 0 ? "모두 통과" : $"실패 {bad}"); GetTree().Quit(); break;
        }
    }
}
