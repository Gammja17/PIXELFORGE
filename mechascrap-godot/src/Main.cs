// 들어가는 곳: 화면 층(게임, 오버레이, UI)을 쌓고 Game 을 만들어 매 프레임 돌린다. 원본의 page.html + ui.js start() 의 바깥 틀
//
//  층: World (3D 화면, Engine 이 붙인다) → Fx (오버레이 2D) → UI (UiRoot)
//  입력은 창 → UI → 게임 순서. 좌표는 모두 CSS 픽셀 (디바이스 픽셀 / dpr)
//  실행 인자 (`-- 이름`): golden 모양/표 비교, sim 흐름 비교 (src/dev/Sim.cs), enginetest 그리기 시험
using Godot;

namespace MechaScrap;

public partial class Main : Control
{
    public static Main inst;
    public Game game;
    Node2D fxNode; Control world;
    bool focused = true;

    public override void _Ready()
    {
        inst = this;
        var args = OS.GetCmdlineUserArgs();
        if (args.Length > 0 && dev(args[0], args[1..])) return;

        GetTree().QuitOnGoBack = false;                       // 뒤로 가기는 아래 _Notification 이 받는다
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        buildLayers();
        boot();
    }

    // 개발용 실행. 처리했으면 true
    bool dev(string cmd, string[] rest)
    {
        switch (cmd)
        {
            case "golden": Golden.run(rest); GetTree().Quit(); return true;
            case "enginetest": AddChild(new EngineTest()); return true;
            case "sim": buildLayers(); Sim.run(world, overlay(), rest); GetTree().Quit(); return true;
        }
        return false;
    }

    void buildLayers()
    {
        world = new Control { Name = "World", MouseFilter = MouseFilterEnum.Ignore };
        world.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(world);
        fxNode = new Node2D { Name = "Fx" };
        AddChild(fxNode);
    }
    Overlay overlay() => new() { ctx = new Ctx2D(fxNode.GetCanvasItem()) };

    void boot()
    {
        IUi ui = new NullUi();
        game = new Game(world, overlay(), ui);
        if (!Telemetry.AUTOTEST && !Telemetry.BENCH) game.prologue.title();
    }

    public override void _Process(double dt)
    {
        if (game == null) return;
        runTimers();
        game.engine.step(dt);
        game.octx?.flush();
    }

    // ---- 입력 ----
    double dpr => game.engine.dpr;
    public override void _Input(InputEvent ev)
    {
        if (game == null) return;
        var input = game.engine.input;
        switch (ev)
        {
            case InputEventKey k: input.key(k); break;
            case InputEventScreenTouch t:
                if (t.Pressed) input.pointerdown(t.Index, t.Position.X / dpr, t.Position.Y / dpr, true);
                else input.pointerup(t.Index, t.Canceled);
                break;
            case InputEventScreenDrag d: input.pointermove(d.Index, d.Position.X / dpr, d.Position.Y / dpr); break;
            case InputEventMouseMotion m: input.pointermove(Input.MOUSE, m.Position.X / dpr, m.Position.Y / dpr); break;
            case InputEventMouseButton b:
                if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { if (b.Pressed) input.wheel(b.ButtonIndex == MouseButton.WheelUp ? -100 : 100); }
                else if (b.Pressed) input.pointerdown(Input.MOUSE, b.Position.X / dpr, b.Position.Y / dpr, false);
                else input.pointerup(Input.MOUSE);
                break;
        }
    }

    // ---- 앱 상태 ----
    public override void _Notification(int what)
    {
        if (game == null) return;
        switch ((long)what)
        {
            // visibilitychange (숨김) / blur
            case NotificationApplicationPaused: hidden(true); blur(); break;
            case NotificationApplicationResumed: hidden(false); break;
            case NotificationApplicationFocusOut: blur(); break;
            case NotificationWMGoBackRequest: goBack(); break;
            case NotificationWMCloseRequest: hidden(true); break;
            case NotificationExitTree: dispose(); break;
        }
    }
    void hidden(bool v) { }
    void blur() { game.pause(true); game.engine.input.blur(); }
    // 안드로이드 뒤로 가기: 닫을 창이 있으면 닫고 싸우는 중이면 멈춘다. 나갈 자리(격납고, 타이틀)에서는 끄지 않고 뒤로 보낸다 (game.back 이 false)
    void goBack() { if (game.back?.Invoke() == true) return; DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized); }

    void dispose()
    {
        var g = game; game = null;
        g.thumbs.dispose();
        g.engine.renderer.dispose();
    }
}
