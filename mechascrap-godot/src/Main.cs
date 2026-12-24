// 들어가는 곳: 화면 층(게임, 오버레이, UI)을 쌓고 Game 을 만들어 매 프레임 돌린다. 원본의 page.html + ui.js start() 의 바깥 틀
//
//  층: World (3D 화면, Engine 이 붙인다) → Fx (오버레이 2D) → UI (UiRoot)
//  입력은 창 → UI → 게임 순서. 좌표는 모두 CSS 픽셀 (디바이스 픽셀 / dpr)
//  실행 인자 (`-- 이름`): golden 모양/표 비교, sim 흐름 비교 (src/dev/Sim.cs), enginetest 그리기 시험, noui 화면 없이 게임만.
//  autotest, bench, fps 는 Telemetry.cs 가 읽는다
using Godot;

namespace MechaScrap;

public partial class Main : Control
{
    public static Main inst;
    public Game game;
    UiRoot root; Ui ui; Node2D fxNode; Control world; bool failed;

    public override void _Ready()
    {
        inst = this;
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var args = OS.GetCmdlineUserArgs();
        if (args.Length > 0 && dev(args[0], args[1..])) return;

        Telemetry.boot();                                      // 저장소를 처음 읽기 전에
        GetTree().QuitOnGoBack = false;                        // 뒤로 가기는 아래 _Notification 이 받는다
        GetTree().AutoAcceptQuit = true;
        buildLayers();
        try { boot(noui: args.Contains("noui")); }
        catch (Exception e) { fail(e); }
    }

    // 개발용 실행. 처리했으면 true
    bool dev(string cmd, string[] rest)
    {
        switch (cmd)
        {
            case "play": AddChild(new Play(this, rest[0])); return false; // 평소처럼 켜고 입력을 넣는다
            case "golden": Golden.run(rest); GetTree().Quit(); return true;
            case "enginetest": AddChild(new EngineTest()); return true;
            case "uibench": AddChild(new UiBench(rest)); return true;
            case "uictx": AddChild(new UiCtxTest(rest)); return true;
            case "uidump": UiDump.run(this, () => { buildLayers(); return (world, overlay()); }, rest); return true;
            case "uitest": AddChild(new UiTest(rest)); return true;
            case "uiinput": AddChild(new UiInputTest(rest)); return true;
            case "sim": buildLayers(); try { Sim.run(world, overlay(), rest); } catch (Exception e) { GD.Print("sim ERR ", e); } GetTree().Quit(); return true;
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

    void boot(bool noui)
    {
        if (!noui)
        {
            root = new UiRoot(FileAccess.GetFileAsString("res://assets/ui/page.html")); AddChild(root);
            ui = new Ui(world, overlay());                     // 타이틀 띄우기, 패드, blur/숨김 때 멈추기까지 여기서 한다
            if (!OS.HasFeature("web")) ui.reload = () => Callable.From(restart).CallDeferred(); // 웹은 페이지를 다시 연다
            game = ui.game;                                    // 못 만들었으면 null (오류 창이 떠 있다)
            if (game != null) root.attach(game.engine);
            return;
        }
        // 화면(Ui.cs) 없이 돌릴 때 원본 ui.js 가 하던 최소한의 일
        var s = GetViewport().GetVisibleRect().Size; NullUi.makeDocument(s.X, s.Y);
        game = new Game(world, overlay(), new NullUi());
        Gamepad.installGamepad(game);
        var prev = game.engine.onUpdate; game.engine.onUpdate = (dt) => { game.pad.poll(dt); prev(dt); };
        game.freshScreen ??= (_, _) => false;
        Dom.addEventListener("blur", () => { if (!Telemetry.AUTOTEST) game.pause(true); });
        Dom.document.addEventListener("visibilitychange", () => { if (Dom.document.hidden) game.pause(true); });
        if (!Telemetry.AUTOTEST && !Telemetry.BENCH) game.prologue.title();
    }
    void fail(Exception e)
    {
        failed = true;
        Telemetry.error(e);
        GD.PrintErr(e);
    }

    public override void _Process(double dt)
    {
        if (game == null) { if (failed || ui != null) runTimers(); return; }
        // 원본에서는 타이머와 프레임이 따로 돌아서 한쪽이 터져도 다른 쪽은 이어진다
        try { runTimers(); } catch (Exception e) { report(e); }
        if (ui != null && !ui.running) return;
        try { game.engine.step(dt); } catch (Exception e) { report(e); }
        game.octx?.flush();
    }
    string lastErr;
    void report(Exception e) { Telemetry.error(e); var s = e.ToString(); if (s != lastErr) GD.PrintErr(lastErr = s); } // 매 프레임 같은 오류로 기록이 넘치지 않게

    // ---- 입력 ----
    public override void _Input(InputEvent ev)
    {
        try { if (root != null) root.input(ev); else if (game != null) gameInput(ev); } catch (Exception e) { report(e); }
    }
    // 화면 없이(noui) 돌 때만: 평소에는 UiRoot 가 #view 의 이벤트로 engine.input 에 전한다
    void gameInput(InputEvent ev)
    {
        var input = game.engine.input; double dpr = game.engine.dpr;
        switch (ev)
        {
            case InputEventKey k: input.key(k); break;
            case InputEventScreenTouch t:
                if (t.Pressed) input.pointerdown(t.Index, t.Position.X / dpr, t.Position.Y / dpr, true);
                else input.pointerup(t.Index, t.Canceled);
                break;
            case InputEventScreenDrag d: input.pointermove(d.Index, d.Position.X / dpr, d.Position.Y / dpr); break;
            // 터치가 흉내 낸 마우스(DeviceIdEmulation)는 위에서 이미 받았다
            case InputEventMouse m when m.Device == InputEvent.DeviceIdEmulation: break;
            case InputEventMouseMotion m: input.pointermove(Input.MOUSE, m.Position.X / dpr, m.Position.Y / dpr); break;
            case InputEventMouseButton b:
                if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { if (b.Pressed) input.wheel(b.ButtonIndex == MouseButton.WheelUp ? -100 : 100); }
                else if (b.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle) { if (b.Pressed) input.pointerdown(Input.MOUSE, b.Position.X / dpr, b.Position.Y / dpr, false); else input.pointerup(Input.MOUSE); }
                break;
        }
    }

    // ---- 앱 상태 ----
    //  포커스, 앱 숨김, 닫기는 UiRoot 가 받아 blur / visibilitychange / pagehide 로 바꾼다 (여기서 또 보내지 않는다)
    public override void _Notification(int what)
    {
        if (game == null) return;
        try
        {
            if (what == NotificationWMGoBackRequest) Mobile.backButton();
            else if (what == NotificationExitTree) dispose();
        }
        catch (Exception e) { report(e); }
    }

    /// location.reload() 자리: 게임과 화면을 버리고 저장을 새로 읽어 처음부터 만든다
    void restart()
    {
        dispose(); Dom.reset(); clearTimers(); root = null; ui = null;
        foreach (var n in new Godot.Node[] { world, fxNode }) { RemoveChild(n); n.QueueFree(); }
        buildLayers();
        try { boot(noui: false); } catch (Exception e) { fail(e); }
    }

    void dispose()
    {
        var g = game; game = null; if (g == null) return;
        g.sfx.dispose(); g.thumbs.dispose();
        g.engine.renderer.dispose();
    }
}
