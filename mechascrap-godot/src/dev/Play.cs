// 진짜 실행에 입력을 넣고 화면을 찍는다:  tools/run.sh 1280x720 -- play "wait 2; click #tstart; shot a; key W 1; tap 200 300; js boss"
//  그림은 build/play/<이름>.png. 터치로 넣으려면 맨 앞에 "touch"
using Godot;
namespace MechaScrap;

public partial class Play : Godot.Node
{
    readonly Queue<string[]> q = new(); double wait; bool touch; readonly Main m; double t0 = Js.now(); int frames; readonly List<Action> later = [];
    public Play(Main m, string script) { this.m = m; foreach (var s in script.Split(';')) { var a = s.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries); if (a.Length > 0) q.Enqueue(a); } if (q.Peek()[0] == "touch") { q.Dequeue(); touch = true; Engine.forceTouch = true; } if (q.Peek()[0] == "dpr") Engine.forceDpr = double.Parse(q.Dequeue()[1]); ProcessPriority = 2000; }
    double dpr => m.game?.engine.dpr ?? 1;
    void press(double x, double y, bool down, int id = 0)
    {
        var p = new Vector2((float)(x * dpr), (float)(y * dpr));
        if (touch) Godot.Input.ParseInputEvent(new InputEventScreenTouch { Index = id, Position = p, Pressed = down });
        else { if (down) Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p }); Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = p, GlobalPosition = p }); }
    }
    public override void _Process(double dt)
    {
        frames++; foreach (var a in later.ToArray()) a(); later.Clear();
        if ((wait -= dt) > 0) return;
        if (q.Count == 0) { GD.Print($"play 끝 {frames} 프레임 {(Js.now() - t0) / 1000:0.0}초"); GetTree().Quit(); return; }
        var s = q.Dequeue(); double N(int i) => double.Parse(s[i]); var g = m.game;
        try
        {
            switch (s[0])
            {
                case "wait": wait = N(1); break;
                case "click": { var e = Dom.document.querySelector(string.Join(" ", s[1..])); if (e == null) { GD.Print("없음 ", s[1]); break; } var r = e.getBoundingClientRect(); double x = r.left + r.width / 2, y = r.top + r.height / 2; press(x, y, true); wait = 0.05; q.reput(["up", $"{x}", $"{y}"]); break; }
                case "tap": press(N(1), N(2), true); wait = 0.05; q.reput(["up", s[1], s[2]]); break;
                case "down": press(N(1), N(2), true, s.Length > 3 ? (int)N(3) : 0); break;
                case "drag": { var p = new Vector2((float)(N(1) * dpr), (float)(N(2) * dpr)); if (touch) Godot.Input.ParseInputEvent(new InputEventScreenDrag { Index = s.Length > 3 ? (int)N(3) : 0, Position = p }); else Godot.Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p }); break; }
                case "up": press(N(1), N(2), false, s.Length > 3 ? (int)N(3) : 0); break;
                case "key": { var k = OS.FindKeycodeFromString(s[1]); Godot.Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true }); wait = s.Length > 2 ? N(2) : 0.05; q.reput(["keyup", s[1]]); break; }
                case "keyup": { var k = OS.FindKeycodeFromString(s[1]); Godot.Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false }); break; }
                case "shot": DirAccess.MakeDirRecursiveAbsolute("res://build/play"); GetViewport().GetTexture().GetImage().SavePng($"res://build/play/{s[1]}.png"); GD.Print("shot ", s[1], " ", g?.state, " ", frames); break;
                case "value": Dom.document.querySelector(s[1]).value = string.Join(" ", s[2..]); break;
                case "hangar": g.toHangar(); break;
                case "start": g.startRun(null); break;
                case "goto": g.rooms.depth = (int)N(1); g.nextRoom(s[2], "E", s.Length > 3 ? s[3] : null, s.Length > 4 ? s[4] : null); break;
                case "boss": g.debug.boss(); break;
                case "clear": g.debug.clear(); break;
                case "weapon": g.debug.weapon(s[1], s.Length > 2 ? (int)N(2) : 1); break;
                case "evo": g.debug.weapon(s[1], evo: true); break;
                case "level": g.debug.level((int)N(1)); break;
                case "od": g.debug.od(); break;
                case "god": g.player.hp = g.player.stats.maxHp = 1e6; break;
                case "sel": { var c = g.selection.copy(); c[s[1]] = s[2]; g.setSelection(c); break; }
                default: GD.Print("모르는 명령 ", s[0]); break;
            }
        }
        catch (Exception e) { GD.Print("play ERR ", string.Join(" ", s), " ", e); }
    }
}
static class QueueExt { public static void reput(this Queue<string[]> q, string[] first) { var a = q.ToArray(); q.Clear(); q.Enqueue(first); foreach (var x in a) q.Enqueue(x); } }
