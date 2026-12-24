// PixelForge — 입력 (키보드 + 마우스 + 터치 가상 조이스틱). engine/input.js 이식
//
//  input.axis()        → (x, y)  이동 입력 (-1~1, y는 화면 위쪽이 +)
//  input.down("Space") → 키가 눌려 있는지. 키 이름은 브라우저 KeyboardEvent.key 와 같다 (글자는 소문자)
//  input.pressed("jump") → 이번 프레임에 눌렸는지 (키 "Space" 또는 trigger("jump"))
//  takeRotate/takeRotateV/takeZoom/takeTaps → 드래그, 핀치, 짧은 터치
using Godot;

namespace MechaScrap;

public class Stick { public bool active; public int? id; public double ox, oy, x, y, dead = 6, full = 38, reach = 42; } // dead 안은 떨림으로 보고 무시, full 부터 최고 속도, reach 를 넘으면 중심이 손가락을 따라온다

public class Input(Engine engine, bool stick = true)
{
    class Ptr { public double x, y, sx, sy, t, moved; public string role = "rotate"; }
    public bool useStick = stick;
    public HashSet<string> keys = [], justPressed = [];
    public double rotate, rotateV, zoom = 1;
    public Stick stick = new();
    public (double x, double y)? pad;                     // 게임패드 왼쪽 스틱 (gamepad.js)
    readonly Dictionary<int, Ptr> pointers = [];
    double pinchDist;
    List<(double x, double y)> taps = [];                 // 드래그 없이 짧게 누른 위치 (캔버스 기준 CSS 픽셀)

    public const int MOUSE = -1;                          // 마우스 포인터 번호

    public static string keyName(InputEventKey e)
    {
        var k = e.Keycode != Key.None ? e.Keycode : e.PhysicalKeycode;
        // 한글 자판에서도 되도록 글자 키는 자판 위치(물리 키)로 읽는다
        if (e.PhysicalKeycode is >= Key.A and <= Key.Z) k = e.PhysicalKeycode;
        return k switch
        {
            Key.Space => "Space", Key.Up => "ArrowUp", Key.Down => "ArrowDown", Key.Left => "ArrowLeft", Key.Right => "ArrowRight",
            Key.Enter or Key.KpEnter => "Enter", Key.Escape => "Escape", Key.Tab => "Tab", Key.Shift => "Shift", Key.Ctrl => "Control", Key.Alt => "Alt",
            Key.Backspace => "Backspace", Key.F3 => "F3",
            >= Key.A and <= Key.Z => ((char)('a' + (k - Key.A))).ToString(),
            >= Key.Key0 and <= Key.Key9 => ((char)('0' + (k - Key.Key0))).ToString(),
            >= Key.Kp0 and <= Key.Kp9 => ((char)('0' + (k - Key.Kp0))).ToString(),
            _ => k.ToString(),
        };
    }
    public List<Action<string, bool>> onKey = [];          // addEventListener('keydown'/'keyup') 자리: (키, 눌림)
    public void key(InputEventKey e)
    {
        var k = keyName(e);
        if (e.Pressed && !e.Echo) foreach (var f in onKey.ToArray()) f(k, true);
        if (!e.Pressed) foreach (var f in onKey.ToArray()) f(k, false);
        if (e.Pressed) keydown(k); else keys.Remove(k);
    }
    public void keydown(string k) { if (!keys.Contains(k)) justPressed.Add(k == "Space" ? "jump" : k); keys.Add(k); }
    public void blur() { keys.Clear(); releaseAll(); }
    public void wheel(double deltaY) => zoom *= Math.exp(deltaY * 0.0012);

    // 좌표는 모두 CSS 픽셀
    public void pointerdown(int id, double x, double y, bool isTouch)
    {
        var p = new Ptr { x = x, y = y, sx = x, sy = y, t = now() };
        if (useStick && isTouch && x < engine.canvas.clientWidth * 0.5 && !stick.active)
        {
            p.role = "stick";
            stick.active = true; stick.id = id; stick.ox = x; stick.oy = y; stick.x = stick.y = 0;
        }
        pointers[id] = p;
        updatePinch();
    }
    public void pointermove(int id, double x, double y)
    {
        if (!pointers.TryGetValue(id, out var p)) return;
        double dx = x - p.x, dy = y - p.y;
        p.moved += Math.abs(dx) + Math.abs(dy);
        p.x = x; p.y = y;
        if (p.role == "stick")
        {
            var S = stick; double ex = x - S.ox, ey = y - S.oy, l = Math.hypot(ex, ey);
            if (l > S.reach) { S.ox = x - (ex / l) * S.reach; S.oy = y - (ey / l) * S.reach; }   // 끌려오는 중심: 멀리 밀었어도 되돌리면 바로 반대로 간다
            double k = l < S.dead ? 0 : Math.min(1, (l - S.dead) / (S.full - S.dead)) / l;
            S.x = ex * k; S.y = -ey * k;
        }
        else if (rotatePointers().Count >= 2)
        {
            double d = pinch();
            if (pinchDist > 0 && d > 0) zoom *= pinchDist / d;
            pinchDist = d;
        }
        else { rotate += dx * 0.008; rotateV += dy * 0.008; }
    }
    public void pointerup(int id, bool cancel = false)
    {
        if (!pointers.TryGetValue(id, out var p)) return;
        if (p.role == "stick") { stick.active = false; stick.id = null; stick.x = stick.y = 0; }
        else if (!cancel && p.moved < 8 && now() - p.t < 350 && pointers.Count == 1) taps.Add((p.sx, p.sy));
        pointers.Remove(id);
        updatePinch();
    }
    // 앱을 바꾸거나 창이 멈추면 손가락을 뗀 것으로 친다 (돌아왔을 때 혼자 걷지 않게)
    public void releaseAll() { pointers.Clear(); stick.active = false; stick.id = null; stick.x = stick.y = 0; updatePinch(); }
    List<Ptr> rotatePointers() => pointers.Values.filter((p) => p.role == "rotate");
    double pinch() { var r = rotatePointers(); return r.Count >= 2 ? Math.hypot(r[0].x - r[1].x, r[0].y - r[1].y) : 0; }
    void updatePinch() => pinchDist = pinch();

    public bool down(string k) => keys.Contains(k);
    public bool pressed(string k) => justPressed.Contains(k);
    public void trigger(string k) => justPressed.Add(k);

    public (double x, double y) axis()
    {
        double x = 0, y = 0;
        if (down("a") || down("ArrowLeft")) x -= 1;
        if (down("d") || down("ArrowRight")) x += 1;
        if (down("w") || down("ArrowUp")) y += 1;
        if (down("s") || down("ArrowDown")) y -= 1;
        if (stick.active) { x += stick.x; y += stick.y; }
        if (pad is var (px, py)) { x += px; y += py; }
        double l = Math.hypot(x, y);
        if (l > 1) { x /= l; y /= l; }
        return (x, y);
    }
    public double takeRotate() { double r = rotate; rotate = 0; return r; }
    public double takeRotateV() { double r = rotateV; rotateV = 0; return r; }
    public double takeZoom() { double z = zoom; zoom = 1; return z; }
    public List<(double x, double y)> takeTaps() { var t = taps; taps = []; return t; }
    public void endFrame() => justPressed.Clear();
}
