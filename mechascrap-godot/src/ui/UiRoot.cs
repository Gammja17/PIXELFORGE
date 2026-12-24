// UI 의 뿌리: page.html 을 읽어 화면에 붙이고, Godot 입력을 브라우저의 포인터 / 키보드 / 클릭 이벤트로 바꾼다
//
//  만들기 (Main.cs)
//      var ui = new UiRoot(FileAccess.GetFileAsString("res://assets/ui/page.html"));   // 이때부터 Dom.document, innerWidth 를 쓸 수 있다
//      AddChild(world); AddChild(fxNode); AddChild(ui);                                // 그리는 순서: 게임 화면(#view) → 오버레이 2D(#fx) → UI
//      ui.attach(engine);                                                              // Ui (ui.js) 가 #view 에 이벤트를 걸기 전에. 크기와 dpr 도 engine 을 따른다
//  입력: Main._Input(ev) 에서 ui.input(ev) 만 부른다. engine.input 에는 attach 가 원본 input.js 처럼 #view 와 window 에 이벤트를 걸어 전해 준다 (따로 전하지 않는다)
//      돌려주는 값 = UI 가 가져갔나 (게임 화면(#view) 밖에서 일어난 일). attach 를 쓰지 않을 때 직접 거르는 용도
//      InputEvent 의 자리는 디바이스 픽셀 그대로 (UiRoot 가 dpr 로 나눈다)
//  프레임: 스스로 _Process 에서 돈다 (ProcessPriority 1000 이라 게임이 끝난 뒤). 크기 변화 → 'resize', 애니메이션 → 'animationend', 그리기
//  창 상태도 스스로 받는다: 포커스 → 'blur' / 'focus', 앱 숨김 → document.hidden 과 'visibilitychange', 닫기 → 'pagehide'
//  #view 와 #fx 는 이 엔진이 그리지 않는다 (자리만 있다). 다른 <canvas> 의 getContext("2d") 는 그 요소 자리에 그려진다
using Godot;
using System.Text;

namespace MechaScrap;

public partial class UiRoot : Node2D
{
    readonly Document document; Engine engine; readonly Ctx2D tip; readonly Rid tipItem;
    internal bool lastInputKey; JavaScriptObject visCb; internal double? clock; // clock: 시험용으로 애니메이션 시계를 멈춘다
    static readonly bool web = OS.HasFeature("web");
    static double now => Js.now();

    public UiRoot(string html)
    {
        Name = "UI"; ProcessPriority = 1000; Dom.root = this; Dom.document = document = new Document { coarse = Engine.touchDevice, reducedMotion = Reduced() };
        var s = ((SceneTree)Godot.Engine.GetMainLoop()).Root.GetVisibleRect().Size; SetSize((int)s.X, (int)s.Y, AutoDpr(), false); document.Load(html);
        tipItem = RenderingServer.CanvasItemCreate(); RenderingServer.CanvasItemSetParent(tipItem, GetCanvasItem()); RenderingServer.CanvasItemSetZIndex(tipItem, 100); RenderingServer.CanvasItemSetDefaultTextureFilter(tipItem, RenderingServer.CanvasItemTextureFilter.Nearest); tip = new Ctx2D(tipItem);
        // 숨으면 프레임이 멈추므로 브라우저가 부르는 그 자리에서 처리한다 (저장, 멈춤)
        if (web) { visCb = JavaScriptBridge.CreateCallback(Callable.From((Godot.Collections.Array _) => { if (Dom.root == this) Hide(JavaScriptBridge.Eval("document.hidden?1:0", true).AsInt32() == 1); })); JavaScriptBridge.GetInterface("document").Call("addEventListener", "visibilitychange", visCb); }
    }
    internal void Dispose2() { Close(); if (web) JavaScriptBridge.Eval("window.__mfta?.remove();window.__mfta=null", true); if (IsInstanceValid(this)) { GetParent()?.RemoveChild(this); QueueFree(); } }
    static bool Reduced() => web ? JavaScriptBridge.Eval("matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : 0", true).AsInt32() == 1 : DisplayServer.AccessibilityShouldReduceAnimation() == 1;
    static double AutoDpr() => Engine.forceDpr > 0 ? Engine.forceDpr : Math.min(3, OS.HasFeature("mobile") ? Math.max(1, DisplayServer.ScreenGetDpi() / 160.0) : Math.max(1, DisplayServer.ScreenGetScale()));

    // ---- 크기 ----
    /// 시험용: 크기를 고정한다 (디바이스 픽셀)
    public void fix(int w, int h, double dpr) { fixedSize = true; SetSize(w, h, dpr, true); }
    bool fixedSize; int W, H;
    void SetSize(int w, int h, double dpr, bool ev)
    {
        if (w == W && h == H && dpr == document.dpr) return; W = w; H = h; document.dpr = dpr; document.vw = w / dpr; document.vh = h / dpr; Safe(); if (ev) { document.Resized(); Dom.window.dispatchEvent(new DomEvent("resize") { isTrusted = true, bubbles = false }); Dom.Microtasks(); }
    }
    // env(safe-area-inset-*): 위 오른쪽 아래 왼쪽, CSS 픽셀
    void Safe()
    {
        var s = document.safe;
        if (web)
        {
            var v = JavaScriptBridge.Eval("(()=>{const d=document.createElement('div');d.style.cssText='position:fixed;visibility:hidden;padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left)';document.body.appendChild(d);const c=getComputedStyle(d),r=[c.paddingTop,c.paddingRight,c.paddingBottom,c.paddingLeft].map(parseFloat).join(' ');d.remove();return r})()", true).AsString().Split(' ');
            for (int i = 0; i < 4 && i < v.Length; i++) s[i] = double.TryParse(v[i], out double x) ? x : 0; return;
        }
        if (!OS.HasFeature("mobile")) return; var a = DisplayServer.GetDisplaySafeArea(); if (a.Size.X <= 0 || a.Size.Y <= 0) return; double d = document.dpr;
        s[0] = Math.max(0, a.Position.Y) / d; s[3] = Math.max(0, a.Position.X) / d; s[1] = Math.max(0, W - a.End.X) / d; s[2] = Math.max(0, H - a.End.Y) / d;
    }

    // ---- 프레임 ----
    public override void _Process(double dt)
    {
        if (Dom.root != this) return;
        if (engine != null) SetSize(engine.canvas.width, engine.canvas.height, engine.dpr, true); else if (!fixedSize) { var s = GetViewportRect().Size; SetSize((int)s.X, (int)s.Y, AutoDpr(), true); }
        // 웹: 캔버스가 포커스를 잃어도 글 상자로 옮겨 갔을 뿐이면 창의 blur 가 아니다. 어디로 갔는지는 다음 프레임에야 알 수 있다
        if (webBlur) { webBlur = false; if (JavaScriptBridge.Eval("document.hasFocus()?1:0", true).AsInt32() == 0) { blurred = true; Lost(); Win("blur"); } }
        Dom.Microtasks(); Scrolling(dt); document.Tick(clock ?? now / 1000); Dom.Microtasks(); document.Flush();
        if (document.focused is { } f && (!f.Rendered || f.cs.hiddenVis || f.disabled)) { document.focused = null; f.InvalidateState(); FocusChanged(f, null); } // 보이지 않게 된 요소는 포커스를 잃는다
        if (mouse.inside && (document.moved || document.paintTree) && now - hoverT > 80 && mouse.cap == null) { hoverT = now; Over(mouse, HitTest(mouse.x, mouse.y)); }
        Tips(); Cursor(); Native(); document.Paint(GetCanvasItem()); foreach (var c in document.canvases) c.CtxFlush(); Atlas.Upload();
    }
    double hoverT;
    public override void _Notification(int what)
    {
        if (Dom.root != this || document == null) return;
        switch ((long)what)
        {
            case NotificationApplicationFocusOut: case NotificationWMWindowFocusOut: if (blurred) break; if (web) { webBlur = true; break; } blurred = true; Lost(); Win("blur"); break;
            case NotificationApplicationFocusIn: case NotificationWMWindowFocusIn: webBlur = false; if (!blurred) break; blurred = false; Win("focus"); break;
            case NotificationApplicationPaused: Hide(true); break;
            case NotificationApplicationResumed: Hide(false); break;
            case NotificationWMMouseExit: MouseOut(); break;
            case NotificationWMCloseRequest: Win("pagehide"); break;
            case NotificationPredelete: if (tipItem.IsValid) RenderingServer.FreeRid(tipItem); break;
        }
    }
    bool blurred, webBlur; static void Win(string t) { Dom.window.dispatchEvent(new DomEvent(t) { isTrusted = true, bubbles = false }); Dom.Microtasks(); }
    void Hide(bool v) { if (document.hidden == v) return; document.hidden = v; document.dispatchEvent(new DomEvent("visibilitychange") { isTrusted = true }); if (v) Lost(); Win(v ? "pagehide" : "pageshow"); }
    void Lost() { foreach (var p in ptrs.Values.ToArray()) if (p.down) Cancel(p); space = null; }

    // ---- 게임 입력과 잇기 (원본 engine/input.js 의 이벤트) ----
    public void attach(Engine e)
    {
        engine = e; var inp = e.input; var view = document.getElementById("view"); SetSize(e.canvas.width, e.canvas.height, e.dpr, true); int at = 0;
        view.AddFirst("wheel", (q) => { q.preventDefault(); inp.wheel(q.deltaY); }, at++);
        view.AddFirst("pointerdown", (q) => { view.setPointerCapture(q.pointerId); inp.pointerdown(q.pointerId, q.clientX, q.clientY, q.pointerType != "mouse"); }, at++);
        view.AddFirst("pointermove", (q) => inp.pointermove(q.pointerId, q.clientX, q.clientY), at++);
        view.AddFirst("pointerup", (q) => inp.pointerup(q.pointerId), at++); view.AddFirst("pointercancel", (q) => inp.pointerup(q.pointerId, true), at++);
        at = 0;
        Dom.window.AddFirst("keydown", (q) => { if (q.el?.tagName is "INPUT" or "SELECT" or "TEXTAREA" or "BUTTON") return; var k = Key(q); inp.keydown(k); if (k is "Space" or "Tab" || k.StartsWith("Arrow")) q.preventDefault(); }, at++);
        Dom.window.AddFirst("keyup", (q) => inp.keys.Remove(Key(q)), at++); Dom.window.AddFirst("blur", (_) => inp.blur(), at++);
        static string Key(DomEvent q) => q.code == "Space" ? "Space" : q.key.Length == 1 ? q.key.ToLowerInvariant() : q.key;
    }

    // ---- 자리 찾기 ----
    /// (x, y) CSS 픽셀에 있는 가장 위의 요소. pointer-events: none 은 지나간다
    public Element elementFromPoint(double x, double y) => HitTest(x, y);
    Element HitTest(double x, double y)
    {
        document.Flush(); document.Reorder(GetCanvasItem()); var p = new Vector2((float)(x * document.dpr), (float)(y * document.dpr)); var o = document.order;
        for (int i = o.Count - 1; i >= 0; i--) { var e = o[i]; if (e.nodeType != 1 || !e.Rendered || e == document.documentElement) continue; if (e.Hit(p) is { } r) return r; }
        return document.body;
    }

    // ---- 포인터 ----
    class Ptr { public int id; public bool touch, down, inside, prevented, stopped; public double x, y, sx, sy, t; public int buttons, button; public Element cap, over, downEl, scroller, press; public bool scrolling; public double vy, ly, lt; }
    readonly Ptr mouse = new() { id = Input.MOUSE }; readonly Dictionary<int, Ptr> ptrs = [];
    Ptr Get(int id, bool touch) { if (!touch) { ptrs[mouse.id] = mouse; return mouse; } if (!ptrs.TryGetValue(id, out var p)) ptrs[id] = p = new Ptr { id = id, touch = true }; return p; }
    internal void Capture(int id, Element e) { if (!ptrs.TryGetValue(id, out var p) || !p.down || p.cap == e) return; var was = p.cap; p.cap = e; if (was != null && was != e) Send(p, "lostpointercapture", was); }
    internal void Removed(Element e)
    {
        foreach (var p in ptrs.Values) { if (p.cap != null && e.contains(p.cap)) p.cap = null; if (p.downEl != null && e.contains(p.downEl)) p.downEl = null; if (p.press != null && e.contains(p.press)) p.press = null; if (p.scroller != null && e.contains(p.scroller)) { p.scroller = null; p.scrolling = false; } while (p.over != null && e.contains(p.over)) { p.over.hovered = p.over.pressed = false; p.over = p.over.parent; } }
        if (space != null && e.contains(space)) space = null; if (fling != null && e.contains(fling)) fling = null; if (wheelEl != null && e.contains(wheelEl)) wheelEl = null; if (bar != null && e.contains(bar)) bar = null; if (tipEl != null && e.contains(tipEl)) tipEl = null;
    }
    DomEvent Ev(Ptr p, string t, double dx = 0, double dy = 0) => new(t) { isTrusted = true, clientX = p.x, clientY = p.y, movementX = dx, movementY = dy, pointerId = p.id, button = p.button, buttons = p.buttons, pointerType = p.touch ? "touch" : "mouse" };
    bool Send(Ptr p, string t, Element to, double dx = 0, double dy = 0, bool bubbles = true, Element rel = null) { var e = Ev(p, t, dx, dy); e.bubbles = bubbles; e.relatedTarget = rel; bool r = (to ?? document.body).dispatchEvent(e); Dom.Microtasks(); return r; }
    // 가리키는 요소가 바뀜: out / leave / over / enter. 마우스만 :hover
    void Over(Ptr p, Element e)
    {
        if (p.over == e) return; var was = p.over; p.over = e;
        if (!p.touch) { for (var q = was; q != null; q = q.parent) if (q.hovered && !(e != null && q.contains(e))) { q.hovered = false; q.InvalidateState(); } for (var q = e; q != null; q = q.parent) if (!q.hovered) { q.hovered = true; q.InvalidateState(); } }
        if (was != null && was.isConnected) { Send(p, "pointerout", was, rel: e); for (var q = was; q != null && !(e != null && q.contains(e)); q = q.parent) Send(p, "pointerleave", q, bubbles: false, rel: e); }
        if (e != null) { Send(p, "pointerover", e, rel: was); var l = new List<Element>(); for (var q = e; q != null && !(was != null && q.contains(was)); q = q.parent) l.Add(q); for (int i = l.Count - 1; i >= 0; i--) Send(p, "pointerenter", l[i], bubbles: false, rel: was); }
    }
    void Press(Ptr p, Element e)
    {
        if (p.press == e) return; for (var q = p.press; q != null; q = q.parent) if (q.pressed) { q.pressed = false; q.InvalidateState(); } p.press = e; for (var q = e; q != null; q = q.parent) if (!q.pressed) { q.pressed = true; q.InvalidateState(); }
    }
    void Down(Ptr p, double x, double y, int button)
    {
        p.x = x; p.y = y; p.button = button; lastInputKey = false; tipT = now; bool first = !p.down; p.buttons |= button == 0 ? 1 : button == 2 ? 2 : 4; var e = p.cap ?? HitTest(x, y);
        if (!p.touch && button == 0 && Bar(x, y)) return;
        if (first) { p.down = true; p.sx = x; p.sy = y; p.ly = y; p.lt = p.t = now; p.vy = 0; p.scrolling = p.stopped = false; Over(p, e); p.downEl = e; if (p.touch) { p.cap = e; p.scroller = Scroller(e); if (fling != null) { p.stopped = p.scroller == fling; fling = null; } } }
        if (button == 0) Press(p, e); p.prevented = !Send(p, first ? "pointerdown" : "pointermove", e);
        if (!p.touch && first) Focus(e); if (button == 2 && !p.touch) Send(p, "contextmenu", e);
    }
    void Focus(Element e) { for (; e != null; e = e.parent) if (e.tabIndex >= 0 || e.hasAttribute("tabindex")) { if (e.disabled) return; if (e == document.focused && document.focusVisible) document.SetFocus(e, false, true); else document.SetFocus(e, null, true); return; } document.SetFocus(null, false, true); }
    void Move(Ptr p, double x, double y)
    {
        double dx = x - p.x, dy = y - p.y; if (dx == 0 && dy == 0 && p.inside) return; p.x = x; p.y = y; p.inside = true; if (!p.touch) tipT = now;
        if (bar != null && !p.touch) { BarMove(y); return; }
        if (p.touch && p.down)
        {
            if (!p.scrolling && p.scroller != null && Math.abs(y - p.sy) > 10 && Math.abs(y - p.sy) > Math.abs(x - p.sx)) { p.scrolling = true; var t = p.cap ?? p.downEl; p.ly = y; p.lt = now; Press(p, null); Send(p, "pointercancel", t); p.cap = null; Over(p, null); p.downEl = null; return; }
            if (p.scrolling) { double t = now, d = y - p.ly, k = Math.max(1, t - p.lt); if (p.scroller != null) { p.scroller.ScrollTo(p.scroller.scrollY - d * document.dpr); } p.vy = p.vy * 0.4 + d / k * 0.6; p.ly = y; p.lt = t; return; }
        }
        var e = p.cap; if (e == null) e = HitTest(x, y); Over(p, e); p.button = -1; Send(p, "pointermove", e, dx, dy);
    }
    void Up(Ptr p, double x, double y, int button)
    {
        p.x = x; p.y = y; p.button = button; p.buttons &= ~(button == 0 ? 1 : button == 2 ? 2 : 4); if (bar != null && !p.touch) { bar = null; return; } if (!p.down) return;
        if (p.buttons != 0) { Send(p, "pointermove", p.cap ?? HitTest(x, y)); return; }
        p.down = false; if (p.scrolling) { if (p.scroller != null && now - p.lt < 60 && Math.abs(p.vy) > 0.05) { fling = p.scroller; flingV = -p.vy; } p.scrolling = false; Over(p, null); ptrs.Remove(p.id); return; }
        var cap = p.cap; var hit = HitTest(x, y); var to = cap ?? hit; bool on = to.isConnected; if (!on) to = document.body; Send(p, "pointerup", to); Press(p, null);
        if (cap != null) { p.cap = null; if (cap.isConnected) Send(p, "lostpointercapture", cap); }
        // 누른 곳과 뗀 곳의 가장 가까운 공통 조상이 클릭을 받는다
        Element c = null; if (button == 0 && on && p.downEl != null && !p.stopped) { if (p.touch) { hit = HitTest(x, y); c = p.downEl.contains(hit) || p.downEl.parent != null && p.downEl.closest("button, a") is { } b && b.contains(hit) ? p.downEl : null; } else { for (c = p.downEl; c != null && !c.contains(cap ?? hit); c = c.parent) { } } }
        p.downEl = null;
        if (c != null && c.isConnected) { if (p.touch && !p.prevented) Focus(c); if (c.isConnected) Click(c, Ev(p, "click")); }
        if (p.touch) { Over(p, null); ptrs.Remove(p.id); } else Over(p, HitTest(p.x, p.y));
    }
    void Cancel(Ptr p) { if (!p.down) return; p.down = false; p.buttons = 0; bar = null; Press(p, null); var t = p.cap ?? p.downEl; if (!p.scrolling && t != null && t.isConnected) { Send(p, "pointercancel", t); if (p.cap != null && t.isConnected) Send(p, "lostpointercapture", t); } p.cap = p.downEl = null; p.scrolling = false; if (p.touch) { Over(p, null); ptrs.Remove(p.id); } }

    /// 클릭 보내기와 기본 동작 (링크 열기, 파일 고르기). from 이 있으면 진짜 입력 (isTrusted)
    internal static void Click(Element e, DomEvent from)
    {
        for (var q = e; q != null; q = q.parent) if (q.disabled) return;
        var ev = from ?? new DomEvent("click") { pointerType = "" }; ev.type = "click"; if (!e.dispatchEvent(ev)) { Dom.Microtasks(); return; } Dom.Microtasks();
        if (e.closest("a[href]") is { } a) OS.ShellOpen(a.href); else if (e.tag == "input" && e.type == "file") Dom.root?.PickFile(e);
    }

    // ---- 스크롤 ----
    static Element Scroller(Element e) { for (; e != null; e = e.parent) if (e.Rendered && e.cs.scrollY && e.MaxScroll > 0.5) return e; return null; }
    Element fling, wheelEl, bar; double flingV, wheelTo, barOff; readonly List<Element> shown = [];
    internal void Scrolled(Element e) { e.barT = now; if (!shown.Contains(e)) shown.Add(e); }
    void Scrolling(double dt)
    {
        if (fling != null) { double y = fling.scrollY; if (!fling.Rendered) fling = null; else { fling.ScrollTo(y + flingV * dt * 1000 * document.dpr); flingV *= Math.exp(-dt * 3.2); if (Math.abs(flingV) < 0.02 || fling.scrollY == y) fling = null; } }
        if (wheelEl != null) { if (!wheelEl.Rendered) wheelEl = null; else { double d = wheelTo - wheelEl.scrollY; if (Math.abs(d) < 0.7) { wheelEl.ScrollTo(wheelTo); wheelEl = null; } else wheelEl.ScrollTo(wheelEl.scrollY + d * (1 - Math.exp(-dt * 22))); } }
        for (int i = shown.Count - 1; i >= 0; i--) { var e = shown[i]; double a = !e.Rendered ? 0 : System.Math.Clamp(1 - (now - e.barT - 600) / 250, 0, 1); if (a != e.barA) { e.barA = a; if (e.Rendered && e.sbw == 0) e.ForceRedraw(); } if (a <= 0) shown.RemoveAt(i); }
    }
    void Wheel(double x, double y, double dy)
    {
        mouse.x = x; mouse.y = y; var e = HitTest(x, y); mouse.button = 0; var ev = Ev(mouse, "wheel"); ev.deltaY = dy; bool go = e.dispatchEvent(ev); Dom.Microtasks(); tipT = now; if (!go || Scroller(e) is not { } s) return;
        fling = null; if (wheelEl != s) { wheelEl = s; wheelTo = s.scrollY; } wheelTo = System.Math.Clamp(wheelTo + dy * document.dpr, 0, s.MaxScroll); hoverT = 0;
    }
    // 마우스로 스크롤 막대 끌기. 막대 밖의 줄을 누르면 그쪽으로 한 쪽
    bool Bar(double x, double y)
    {
        if (Scroller(HitTest(x, y)) is not { } s || s.sbw <= 0) return false; var p = s.ScreenXf().AffineInverse() * new Vector2((float)(x * document.dpr), (float)(y * document.dpr)); if (p.X < s.lw - s.br - s.sbw || p.X > s.lw - s.br || p.Y < 0 || p.Y > s.lh) return false;
        var (a, b, _, _) = s.BarRect(); if (p.Y < a || p.Y > b) { double v = s.lh - s.bt - s.bb; s.ScrollTo(s.scrollY + (p.Y < a ? -v : v) * 0.875); } bar = s; barOff = p.Y - s.BarRect().y0; return true;
    }
    void BarMove(double y) { if (!bar.Rendered) { bar = null; return; } var p = bar.ScreenXf().AffineInverse() * new Vector2(0, (float)(y * document.dpr)); var (a, b, _, _) = bar.BarRect(); double r = bar.BarSpan - (b - a); if (r > 0) bar.ScrollTo((p.Y - barOff - bar.BarTop) / r * bar.MaxScroll); }

    // ---- 키보드 ----
    Element space;
    static string KeyName(InputEventKey e, out string code)
    {
        var k = Input.keyName(e); code = k; if (k == "Space") return " "; bool sym = e.Unicode is > 32 and < 127;
        if (k.Length == 1 && char.IsAsciiLetter(k[0])) { code = "Key" + char.ToUpperInvariant(k[0]); return e.ShiftPressed ? k.ToUpperInvariant() : k; } if (k.Length == 1 && char.IsAsciiDigit(k[0])) { code = "Digit" + k; return sym ? ((char)e.Unicode).ToString() : k; }
        if (sym) return ((char)e.Unicode).ToString();
        return e.Keycode switch { Godot.Key.Bracketleft => "[", Godot.Key.Bracketright => "]", Godot.Key.Minus => "-", Godot.Key.Equal => "=", Godot.Key.Pageup => "PageUp", Godot.Key.Pagedown => "PageDown", Godot.Key.Meta => "Meta", _ => k };
    }
    void KeyEv(InputEventKey k)
    {
        var name = KeyName(k, out var code); var to = document.activeElement; if (k.Pressed && name is not ("Shift" or "Control" or "Alt" or "Meta")) lastInputKey = true;
        var ev = new DomEvent(k.Pressed ? "keydown" : "keyup") { isTrusted = true, key = name, code = code, repeat = k.Echo, shiftKey = k.ShiftPressed, ctrlKey = k.CtrlPressed, altKey = k.AltPressed, metaKey = k.MetaPressed };
        bool go = to.dispatchEvent(ev); Dom.Microtasks(); var f = document.focused;
        if (!k.Pressed) { if (name == " " && space is { } s) { space = null; Press(mouse, null); if (go && s == f && s.isConnected) Click(s, new DomEvent("click") { isTrusted = true, pointerType = "" }); } return; }
        if (!go || k.CtrlPressed || k.AltPressed || k.MetaPressed || f?.tag == "textarea" && name != "Tab") return;
        if (name == "Tab") { Tab(k.ShiftPressed ? -1 : 1); return; }
        if (f != null && f == to && (f.tag == "button" || f.tag == "a" && name == "Enter")) { if (name == "Enter") { Click(f, new DomEvent("click") { isTrusted = true, pointerType = "" }); return; } if (name == " ") { if (!k.Echo) { space = f; Press(mouse, f); } return; } }
        double d = name switch { "ArrowDown" => 40, "ArrowUp" => -40, "PageDown" or " " => 0.875, "PageUp" => -0.875, _ => 0 }; if (d != 0 && Scroller(f ?? document.body) is { } z) z.ScrollTo(z.scrollY + (Math.abs(d) < 1 ? d * (z.lh - z.bt - z.bb) : d * document.dpr));
    }
    void Tab(int d)
    {
        document.Flush(); var l = new List<Element>(); void Walk(Element e) { foreach (var c in e.kids) { if (c.nodeType != 1 || !c.Rendered) continue; if (c.tabIndex >= 0 && !c.disabled && !c.cs.hiddenVis) l.Add(c); Walk(c); } } Walk(document.body); if (l.Count == 0) return;
        int i = document.focused == null ? (d > 0 ? 0 : l.Count - 1) : (l.IndexOf(document.focused) + d + l.Count) % l.Count; document.SetFocus(l[i], true, false);
    }

    // ---- Godot 입력 ----
    public bool input(InputEvent ev)
    {
        double d = document.dpr; bool Ui(Ptr p) { var e = p.cap ?? p.over; return e != null && e.id != "view" && e != document.body && e != document.documentElement; }
        switch (ev)
        {
            case InputEventKey k: { bool ui = document.activeElement.tagName is "INPUT" or "TEXTAREA" or "BUTTON"; KeyEv(k); return ui && k.Pressed; }
            case InputEventScreenTouch t:
            {
                var p = Get(t.Index, true); double x = t.Position.X / d, y = t.Position.Y / d; if (t.Pressed) { if (p.down) { Cancel(p); p = Get(t.Index, true); } Down(p, x, y, 0); return Ui(p); }
                bool r = Ui(p) || p.scrolling; if (t.Canceled) Cancel(p); else Up(p, x, y, 0); return r;
            }
            case InputEventScreenDrag g: { if (!ptrs.TryGetValue(g.Index, out var p) || !p.touch) return false; Move(p, g.Position.X / d, g.Position.Y / d); return Ui(p) || p.scrolling; }
            case InputEventMouse m when m.Device == InputEvent.DeviceIdEmulation: return false;
            case InputEventMouseMotion m: Get(mouse.id, false); Move(mouse, m.Position.X / d, m.Position.Y / d); return Ui(mouse);
            case InputEventMouseButton b:
            {
                Get(mouse.id, false); double x = b.Position.X / d, y = b.Position.Y / d; mouse.inside = true;
                // 웹의 Factor 는 브라우저 deltaY x 0.03 (고도 display_server_web.cpp). 브라우저 값으로 되돌린다
                if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { if (b.Pressed) Wheel(x, y, (b.ButtonIndex == MouseButton.WheelUp ? -1 : 1) * (web && b.Factor > 0 ? b.Factor / 0.03 : b.Factor > 0 ? b.Factor * 100 : 100)); return HitTest(x, y).id != "view"; }
                int n = b.ButtonIndex switch { MouseButton.Left => 0, MouseButton.Middle => 1, MouseButton.Right => 2, _ => -1 }; if (n < 0) return false; if (b.Pressed) { Down(mouse, x, y, n); return Ui(mouse); }
                bool r = Ui(mouse); Up(mouse, x, y, n); return r;
            }
            case InputEventPanGesture g: Wheel(g.Position.X / d, g.Position.Y / d, g.Delta.Y * 30); return true;
        }
        return false;
    }
    void MouseOut() { mouse.inside = false; if (!mouse.down) Over(mouse, null); }

    // ---- 커서와 말풍선 ----
    string curNow = "auto"; static readonly Dictionary<string, Image> curs = [];
    void Cursor()
    {
        if (document.coarse) return; if (!mouse.inside && curNow == "auto") return; var e = mouse.cap ?? mouse.over; var c = e != null && e.Rendered ? e.cs.cursor : "auto"; if (c == curNow) return;
        if (curNow.StartsWith("data:")) Godot.Input.SetCustomMouseCursor(null); if (curNow == "none") Godot.Input.MouseMode = Godot.Input.MouseModeEnum.Visible; curNow = c;
        if (c == "none") { Godot.Input.MouseMode = Godot.Input.MouseModeEnum.Hidden; return; }
        if (c.StartsWith("data:")) { if (!curs.TryGetValue(c, out var im)) { im = ImageUrl.Decode(c); curs[c] = im; } if (im != null) { Godot.Input.SetCustomMouseCursor(im, Godot.Input.CursorShape.Arrow, new Vector2(im.GetWidth() / 2, im.GetHeight() / 2)); Godot.Input.SetDefaultCursorShape(Godot.Input.CursorShape.Arrow); return; } }
        Godot.Input.SetDefaultCursorShape(c switch { "pointer" => Godot.Input.CursorShape.PointingHand, "grab" => Godot.Input.CursorShape.Drag, "grabbing" => Godot.Input.CursorShape.Drag, "text" => Godot.Input.CursorShape.Ibeam, "crosshair" => Godot.Input.CursorShape.Cross, "help" => Godot.Input.CursorShape.Help, _ => Godot.Input.CursorShape.Arrow });
    }
    Element tipEl; double tipT; bool tipOn;
    // title 속성: 마우스를 0.5초 멈추면
    void Tips()
    {
        Element e = null; if (mouse.inside && !mouse.down && !document.coarse) for (e = mouse.over; e != null && e.title == ""; e = e.parent) { } bool on = e != null && now - tipT > 500 && curNow != "none";
        if (on == tipOn && (!on || e == tipEl)) return; tipOn = on; tipEl = e; RenderingServer.CanvasItemClear(tipItem); if (!on) return;
        double d = Math.round(document.dpr), px = 12 * d; tip.font = $"{str(px)}px Galmuri"; double w = tip.measureText(e.title).width + 12 * d, h = 22 * d, x = Math.min(mouse.x * document.dpr, W - w - 2 * d), y = mouse.y * document.dpr + 20 * d; if (y + h > H) y = mouse.y * document.dpr - h - 4 * d;
        tip.fillStyle = "#14172b"; tip.fillRect(Math.round(x), Math.round(y), w, h); tip.fillStyle = "#f7f2e4"; tip.textBaseline = "middle"; tip.fillText(e.title, Math.round(x) + 6 * d, Math.round(y) + h / 2); tip.flush();
    }

    // ---- 글 상자: 진짜 입력칸을 위에 얹는다 (한글 입력기, 붙여 넣기, 화면 자판) ----
    TextEdit edit; Element area; string webRect; double webT;
    internal void FocusChanged(Element was, Element now) { if (!web && now?.tag == "textarea") Open(now); else if (area != null && !web && now != area) Close(); }
    void Open(Element e)
    {
        if (area == e) return; Close(); area = e; edit = new TextEdit { Text = e.value, WrapMode = TextEdit.LineWrappingMode.Boundary, ContextMenuEnabled = true }; int px = (int)Math.round(e.cs.px); foreach (var s in (string[])["normal", "focus", "read_only"]) edit.AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        edit.AddThemeFontOverride("font", GD.Load<Font>("res://assets/fonts/Galmuri11-Bold.ttf")); edit.AddThemeFontSizeOverride("font_size", px); edit.AddThemeColorOverride("font_color", e.cs.color); edit.AddThemeConstantOverride("line_spacing", (int)Math.round(e.cs.lineHeight - px * 14.0 / 12)); AddChild(edit);
        edit.TextChanged += () => { if (area == null) return; area.SetValueQuiet(edit.Text); area.dispatchEvent(new DomEvent("input") { isTrusted = true }); Dom.Microtasks(); }; e.ValueChanged = () => { if (edit != null && edit.Text != e.value) edit.Text = e.value; }; e.SelectAll = () => edit?.SelectAll(); e.nativeText = true; e.ForceRedraw(); PlaceEdit(); edit.GrabFocus();
    }
    void Close() { if (area == null) return; var a = area; area = null; a.nativeText = false; a.ValueChanged = a.SelectAll = null; if (a.Rendered) a.ForceRedraw(); edit?.QueueFree(); edit = null; }
    void PlaceEdit() { var e = area; var o = e.ScreenXf().Origin; var r = new Rect2(o + new Vector2((float)(e.bl + e.pl), (float)(e.bt + e.pt)), new Vector2((float)(e.lw - e.bl - e.br - e.pl - e.pr), (float)(e.lh - e.bt - e.bb - e.pt - e.pb))); if (edit.Position != r.Position) edit.Position = r.Position; if (edit.Size != r.Size) edit.Size = r.Size; }
    // 웹: 캔버스 위에 진짜 <textarea>. 보이는 동안만 있고 글은 0.1초마다 읽는다
    void Native()
    {
        if (!web) { if (area != null) { if (area.Rendered) PlaceEdit(); else document.SetFocus(null, false, true); } return; }
        Element t = null; foreach (var q in document.areas) if (q.Rendered && !q.cs.hiddenVis) t = q; if (t == null) { if (area != null) { area.nativeText = false; area.ValueChanged = area.SelectAll = null; area = null; webRect = null; JavaScriptBridge.Eval("window.__mfta?.remove()", true); } WebFile(); return; }
        var b = t.getBoundingClientRect(); double z = t.cs.zoom; var r = $"left:{str(b.left)}px;top:{str(b.top)}px;width:{str(b.width)}px;height:{str(b.height)}px;font-size:{str(t.cs.px / document.dpr)}px;line-height:{str(t.cs.lineHeight / document.dpr)}px;padding:{str((t.pt + t.bt) / document.dpr)}px {str((t.pl + t.bl) / document.dpr)}px";
        if (area != t)
        {
            area = t; t.nativeText = true; t.ForceRedraw(); t.ValueChanged = () => JavaScriptBridge.Eval($"if(window.__mfta)window.__mfta.value={Json.Stringify(t.value)}", true); t.SelectAll = () => JavaScriptBridge.Eval("window.__mfta?.select()", true);
            JavaScriptBridge.Eval($"(()=>{{window.__mfta?.remove();const t=window.__mfta=document.createElement('textarea');t.placeholder={Json.Stringify(t.placeholder)};t.value={Json.Stringify(t.value)};t.spellcheck=false;for(const k of ['keydown','keyup','keypress','paste','pointerdown','touchstart'])t.addEventListener(k,(e)=>e.stopPropagation());document.body.appendChild(t)}})()", true); webRect = null;
        }
        if (r != webRect) { webRect = r; JavaScriptBridge.Eval($"window.__mfta.style.cssText={Json.Stringify($"position:fixed;z-index:10;margin:0;border:0;outline:0;resize:none;background:transparent;box-sizing:border-box;color:#{t.cs.color.ToHtml(false)};font-family:monospace;" + r)}", true); }
        if (now - webT > 100) { webT = now; var v = JavaScriptBridge.Eval("window.__mfta?window.__mfta.value:''", true).AsString(); if (v != t.value) { t.SetValueQuiet(v); t.dispatchEvent(new DomEvent("input") { isTrusted = true }); } }
        WebFile();
    }

    // ---- 파일 고르기 ----
    Element picking; double pickT;
    void PickFile(Element e)
    {
        void Got(string name, string text) { e.files = [new DomFile { name = name, size = Encoding.UTF8.GetByteCount(text), read = () => text }]; e.dispatchEvent(new DomEvent("change") { isTrusted = true }); Dom.Microtasks(); }
        if (web) { picking = e; JavaScriptBridge.Eval($"(()=>{{window.__mff=null;const i=document.createElement('input');i.type='file';i.accept={Json.Stringify(e.getAttribute("accept") ?? "")};i.onchange=async()=>{{const f=i.files[0];if(f)window.__mff=JSON.stringify([f.name,await f.text()])}};i.click()}})()", true); return; }
        if (!DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile)) { Dom.Warn("파일 고르기 창이 없는 기기"); return; }
        DisplayServer.FileDialogShow("파일 고르기", "", "", false, DisplayServer.FileDialogMode.OpenFile, [], Callable.From((bool ok, string[] files, int _) => { if (!ok || files.Length == 0) return; var p = files[0]; var t = FileAccess.GetFileAsString(p); Got(p.GetFile(), t ?? ""); }));
    }
    void WebFile()
    {
        if (picking == null || now - pickT < 200) return; pickT = now; var s = JavaScriptBridge.Eval("window.__mff||''", true).AsString(); if (s == "") return; var e = picking; picking = null; JavaScriptBridge.Eval("window.__mff=null", true); var a = (Godot.Collections.Array)Json.ParseString(s); var text = a[1].AsString();
        e.files = [new DomFile { name = a[0].AsString(), size = Encoding.UTF8.GetByteCount(text), read = () => text }]; e.dispatchEvent(new DomEvent("change") { isTrusted = true }); Dom.Microtasks();
    }
}

public partial class Element
{
    internal double barT;
    /// 화면 점 p (디바이스 픽셀) 가 이 요소의 자기 자리에 닿으면 이벤트를 받을 요소를
    internal Element Hit(Vector2 p)
    {
        if (cs.hiddenVis && kids.Count == 0) return null; var m = ScreenXf(); if (Math.abs(m.Determinant()) < 1e-6) return null; var q = m.AffineInverse() * p; bool box = !cs.noEvents && !cs.hiddenVis && Inside(q);
        Element r = null; if (lines != null) r = Frags(this, q); if (r == null && (cs.isFlex || cs.isGrid)) foreach (var b in boxes) if (b.nodeType == 3 && b.lines != null) { r = Frags(b, q - new Vector2((float)b.lx, (float)b.ly)); if (r != null) break; }
        if (r == null && !box) return null;
        // 넘침 자르기와 clip-path 에 가려졌나
        if (cs.clipPath != null && !Clip(this, q)) return null;
        for (var c = this; c.lp != null; c = c.lp) { var g = c.lp; if (c.cs.position == Pos.Fixed && !g.cs.hasXf) { } if (!g.clipOn && g.cs.clipPath == null && !(g.cs.overflowSet && g.Radius)) continue; var z = g.ScreenXf().AffineInverse() * p; if (g.cs.clipPath != null && !Clip(g, z)) return null; if ((g.clipOn || g.Radius && g.cs.overflowSet) && !g.Inside(z)) return null; }
        return r ?? this;
    }
    internal bool Radius => cs.radius.pct != 0 || cs.radius.px != 0;
    bool Inside(Vector2 q) { if (q.X < 0 || q.Y < 0 || q.X >= lw || q.Y >= lh) return false; if (cs.radius.pct < 50) return true; double x = q.X / lw * 2 - 1, y = q.Y / lh * 2 - 1; return x * x + y * y <= 1; }
    static bool Clip(Element e, Vector2 q) { var c = e.cs.clipPath; return q.X >= c[3].Of(e.lw) && q.Y >= c[0].Of(e.lh) && q.X < e.lw - c[1].Of(e.lw) && q.Y < e.lh - c[2].Of(e.lh); }
    // 줄 안의 조각 (글자는 그 부모가 받는다)
    static Element Frags(Element e, Vector2 q)
    {
        foreach (var l in e.lines) foreach (var f in l.f) { if (f.s == null || q.X < f.x || q.X >= f.x + f.w) continue; var c = f.e.cs; if (q.Y < l.baseY - c.Asc || q.Y >= l.baseY + c.Desc || c.noEvents || c.hiddenVis) continue; return f.e.nodeType == 3 ? f.e.parent : f.e; }
        return null;
    }
}
