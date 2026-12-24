using Godot;
namespace MechaScrap;

public partial class Main : Control
{
    Engine engine; int n; Node rig;
    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Length > 0 && args[0] == "golden") { Golden.run(args[1..]); GetTree().Quit(); return; }
        engine = new Engine(this, lines: 360);
        var sc = engine.scene; var cam = engine.camera;
        cam.pitch = 0.78; cam.viewHeight = 9; sc.fog.near = 70; sc.fog.far = 105; sc.fog.color = sc.skyColor = [0.07, 0.07, 0.1];
        engine.renderer.settings.clouds = false;
        sc.add(new Mesh(Geometry.box(12, 0.1, 12, [0.5, 0.45, 0.4]))).position = [0, -0.1, 0];
        rig = sc.add(new Node());
        rig.add(new Mesh(Geometry.box(1, 2, 1, [0.9, 0.3, 0.2]), new Material { gloss = 0.6 }));
        rig.add(new Mesh(Geometry.icosphere(0.8, 2, [0.3, 0.6, 1]))).position = [2, 0.8, 0];
        rig.add(new Mesh(Geometry.box(0.4, 0.4, 0.4, [1, 0.8, 0.3]), new Material { emissive = 1 })).position = [-2, 1, 0];
        var im = sc.add(new InstancedMesh(Geometry.cylinder(0.2, 0.3, 0.8), new Material(), 20));
        for (int i = 0; i < 10; i++) im.setAt(i, m4.fromTRS([i * 0.7 - 3, 0, 3], [0, i, 0], [1, 1, 1]), [i / 10.0, 1 - i / 10.0, 0.5], i % 3 == 0 ? 0.8 : 0);
        im.count = 10;
        for (int k = 1; k < 7; k++) { var q = rig.add(new Mesh(Geometry.box(.8, 1.2, .8, [.8, .2, .2]), new Material { gloss = .3, pattern = new Pattern { id = k, @base = [.8, .2, .2], a = [.1, .9, .8], b = [1, 1, .3] } })); q.position = [k * 1.1 - 4, 0, -3]; q.rotation = [0, k * .3, 0]; }
        rig.add(new Mesh(Geometry.icosphere(.7, 1, [.4, .9, 1]), new Material { emissive = .8, rim = .9, castShadow = false, outline = false })).position = [3.6, .8, 2];
        rig.add(new Mesh(Geometry.icosphere(.5, 1, [.9, .9, .3]), new Material { opacity = .55 })).position = [3.6, .6, 3.4];
        sc.particles.push(new ParticleSystem(100, [0, 0, 0], 0));
        for (int i = 0; i < 40; i++) sc.particles[0].emit(new Emit { position = [Math.sin(i * 3) * 3, 2 + Math.cos(i * 5) * .5, 2], life = 100, size = 1 + i % 5, color = [1, 0.5, 0.2], emissive = i % 2, hard = true });
        sc.lights.push(new Light { position = [-2, 1.5, 1], color = [1, 0.6, 0.2], radius = 4, intensity = 1 });
    }
    public override void _Process(double dt)
    {
        if (engine == null) return; runTimers(); engine.step(0);
        if (++n == 20) { GetViewport().GetTexture().GetImage().SavePng("user://t.png"); GD.Print(OS.GetUserDataDir(), " dc ", RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)); engine.renderer.dump("user://"); 
            var th = new Renderer(GetViewport().GetViewportRid(), true); th.setActive(false); var ts = new Scene(); ts.sun.direction = [.4, .8, .6]; ts.sun.intensity = .92; ts.sun.color = [1, .96, .9]; ts.ambientSky = [.6, .62, .77]; ts.ambientGround = [.4, .37, .41]; ts.fog = new Fog { color = [.13, .12, .18], near = 500, far = 600 };
            var c2 = new PixelCamera { yaw = Math.PI / 4 + .5, pitch = .42, distance = 30, snap = false, target = [0, .5, 0], viewHeight = 2 }; var nn = ts.add(new Node()); nn.add(new Mesh(Shapes.box(1, .8, .5, [.8, .3, .2]))); nn.add(new Mesh(Shapes.ring(.4, .1, .3, 8, [.3, .6, .9]))).position = [0, .8, 0];
            foreach (var (a, b) in new[] { ("a", 5), ("b", 3) }) { var t0 = now(); th.settings = engine.renderer.settings.copy(); th.settings.vignette = 0; th.settings.bloomStrength = 0; th.settings.shadowSize = 2; th.grab(ts, c2, 160, 160, b, engine.renderer).SavePng($"user://th{a}.png"); GD.Print("thumb ms ", now() - t0); }
            GetTree().Quit(); }
    }
}
