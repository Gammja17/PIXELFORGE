// PixelForge — 엔진 본체 (캔버스, 게임 루프, 편의 함수). engine/engine.js 이식
using Godot;

namespace MechaScrap;

/// 원본의 캔버스 자리. width/height 는 디바이스 픽셀, clientWidth/clientHeight 는 CSS 픽셀
public class Canvas { public int width = 1, height = 1; public double clientWidth = 1, clientHeight = 1; }

public class Engine
{
    public Canvas canvas = new();
    public Renderer renderer;
    public Scene scene = new();
    public PixelCamera camera = new();
    public Input input;
    public double pixelScale;             // 0이면 자동. 정수로 정하면 그 배율로 고정
    public double lines;                  // 자동 배율: 저해상도 세로 줄 수가 이 값에 가깝도록 정수 배율을 고른다
    public int coarser;                   // 자동 배율에서 성능 때문에 더 굵게 할 단계
    public double time, fps = 60;
    public Action<double> onUpdate;
    public double dpr = 1;                // 기기 배율 (CSS 픽셀 1칸 = 디바이스 픽셀 몇 칸). 최대 3

    public readonly Rid rootViewport;
    readonly ColorRect view; readonly ShaderMaterial up;

    /** root: 게임 화면을 붙일 노드 */
    public Engine(Godot.Control root, double lines = 0, double pixelScale = 0, bool stick = true)
    {
        this.lines = lines; this.pixelScale = pixelScale;
        step = _step;
        rootViewport = root.GetViewport().GetViewportRid(); renderer = new Renderer(rootViewport);
        input = new Input(this, stick);
        up = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/upscale.gdshader") };
        view = new ColorRect { Material = up, MouseFilter = Godot.Control.MouseFilterEnum.Ignore, Name = "View" };
        root.AddChild(view);
        RenderingServer.MaterialSetParam(up.GetRid(), "uImage", renderer.texture);
        resize();
    }

    // 저해상도 1칸 = 디바이스 픽셀 몇 칸. pixelScale(정수)을 직접 지정하면 그 값을 쓴다
    public int scale
    {
        get
        {
            if (pixelScale > 0) return System.Math.Max(1, Math.roundi(pixelScale));
            if (lines > 0) return System.Math.Max(1, Math.roundi(canvas.height / lines)) + coarser;
            return System.Math.Max(1, Math.roundi(3 * dpr));
        }
    }

    public Action onResize;
    public static bool? forceTouch;       // 시험용
    /// 원본의 matchMedia('(pointer: coarse)'): 손가락으로 쓰는 기기 (앱, 폰 브라우저)
    public static bool touchDevice => forceTouch ?? (coarse ??= OS.HasFeature("web") ? JavaScriptBridge.Eval("matchMedia('(pointer: coarse)').matches?1:0", true).AsInt32() == 1 : OS.HasFeature("mobile"));
    static bool? coarse;                  // 웹은 기기 이름이 아니라 브라우저에 직접 묻는다 (아이패드는 자기를 맥이라고 한다)
    public static double forceDpr;        // 시험용: 창 크기만으로 기기 배율을 흉내 낸다
    public void resize()
    {
        var s = view.GetViewport().GetVisibleRect().Size; int w = System.Math.Max(1, (int)s.X), h = System.Math.Max(1, (int)s.Y);
        double d = forceDpr > 0 ? forceDpr : Math.min(3, OS.HasFeature("mobile") ? Math.max(1, DisplayServer.ScreenGetDpi() / 160.0) : Math.max(1, DisplayServer.ScreenGetScale()));
        if (w == canvas.width && h == canvas.height && d == dpr && view.Size.X == w) return;
        dpr = d; canvas.width = w; canvas.height = h; canvas.clientWidth = w / d; canvas.clientHeight = h / d;
        view.Position = Vector2.Zero; view.Size = new Vector2(w, h);
        onResize?.Invoke();
    }

    // 한 프레임 진행 (테스트나 녹화할 때 직접 호출해도 됨)
    public Action<double> step;           // 갈아끼울 수 있다 (telemetry.js 가 앞뒤로 시간을 잰다)
    void _step(double dt)
    {
        dt = Math.max(0, Math.min(0.05, dt));
        time += dt;
        fps = fps * 0.95 + (dt > 0 ? 1 / dt : 60) * 0.05;
        resize();
        onUpdate?.Invoke(dt);
        foreach (var ps in scene.particles) ps.update(dt);
        renderer.render(scene, camera, canvas.width, canvas.height, scale, time);
        var m = up.GetRid();
        RenderingServer.MaterialSetParam(m, "uScale", (double)scale);
        RenderingServer.MaterialSetParam(m, "uOffset", new Vector2((float)(1 + camera.subpixel[0]), (float)(1 + camera.subpixel[1])));
        RenderingServer.MaterialSetParam(m, "uCanvas", new Vector2(canvas.width, canvas.height));
        input.endFrame();
    }
}
