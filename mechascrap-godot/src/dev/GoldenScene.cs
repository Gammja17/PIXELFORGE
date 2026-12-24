// 적 모델 / 구역 세트 / 방 배치 / 격납고 비교 덤프. tools/golden/{enemymodels,scenery,world,hangar}.golden.mjs 와 짝
namespace MechaScrap;

public static class GoldenScene
{
    static string num(double v) => Golden.num(v);
    static string geo(Geometry g) => Golden.geo(g);
    static string J(params IEnumerable<double> a) => a.map(num).join(" ");
    static string B(bool b) => b ? "1" : "0";

    [GoldenDump] static Obj<string> enemymodels()
    {
        var o = new Obj<string>();
        foreach (var (id, fn) in Enemymodels.ENEMY_MODELS)
        {
            var M = fn(); var L = M.limbs;
            o[id + ".g"] = geo(M.g); o[id + ".glow"] = geo(M.glow); o[id + ".bob"] = M.bob != null ? J(M.bob) : "null"; o[id + ".limbs"] = $"{L.length}";
            L.forEach((q, i) =>
            {
                var k = $"{id}.{i}"; o[k + ".geo"] = geo(q.geo);
                o[k] = $"{q.kind} {J(q.rate, q.amp, q.lift, q.wind, q.idle)} {B(q.mirror)} {q.at.length}";
                q.at.forEach((a, j) => { o[$"{k}.at{j}"] = J([.. a.p, a.yaw, a.s, a.ph]); });
            });
        }
        return o;
    }

    sealed class Room { public RoomCtx ctx; public List<(Geometry g, Geometry gl, RoomAnim o)> anims = []; }
    static Room room(string zone, double hx, double hz, double seed, int? nProps = null, bool landmark = true)
    {
        var r = new Room(); RoomCtx c = null;
        c = r.ctx = new RoomCtx
        {
            R = MathUtil.rng(seed), hx = hx, hz = hz, zone = zone, Z = ZONES[zone], depth = 3, reward = "part", geo = new(), glow = new(), colliders = [], lights = [], landmark = landmark, nProps = nProps,
            anim = (g, gl, p, fn) => r.anims.push((g, gl, new RoomAnim { position = p, fn = fn })),
            cover = (x, z) => { c.R.Next(); c.colliders.push(new Collider { x = x, z = z, r = 0.8, block = true, prop = c }); },
        };
        return r;
    }
    static string cols(List<Collider> l) => l.map((c) => J(c.x, c.z, c.r) + (c.block ? " b" : " -") + (c.prop != null ? " p" : " -")).join(" | ");
    static void dump(Obj<string> o, string k, Room r)
    {
        var ctx = r.ctx;
        o[k + ".geo"] = geo(ctx.geo); o[k + ".glow"] = geo(ctx.glow); o[k + ".col"] = $"{ctx.colliders.length} {cols(ctx.colliders)}";
        o[k + ".lights"] = $"{ctx.lights.length} " + ctx.lights.map((l) => J([.. l.position, .. l.color, l.radius, l.intensity])).join(" | ");
        o[k + ".anims"] = $"{r.anims.length}"; o[k + ".next"] = num(ctx.R.Next());
        r.anims.forEach((a, i) => { o[$"{k}.a{i}"] = geo(a.g) + " / " + geo(a.gl); foreach (var t in new double[] { 0, 1.3, 7.7 }) { a.o.fn(a.o, t, 0.016); o[$"{k}.a{i}@{str(t)}"] = J([.. a.o.position, .. a.o.rotation, .. a.o.scale]); } });
    }

    [GoldenDump] static Obj<string> scenery()
    {
        var o = new Obj<string>();
        var g = new Geometry(); Scenery.flat(g, 1, 2, 3, 4, 0.5, [0.2, 0.3, 0.4]); o["flat"] = geo(g); var d = new Geometry(); Scenery.flatDisc(d, 1, 2, 0, 2, [0.2, 0.3, 0.4]); Scenery.flatDisc(d, 1, 2, 1, 2, [0.5, 0.3, 0.4], 9, 0.3, 2, 0.1); o["flatDisc"] = geo(d);
        foreach (var zone in ZONES.keys) foreach (var seed in new[] { 1, 7, 42, 1234, 99991 })
        {
            void run(string k, Action<RoomStyle> fn) { var c = room(zone, 16, 15, seed); var S = Scenery.styleFor(c.ctx); fn(S); dump(o, $"{zone}.{seed}.{k}", c); }
            run("piece", (S) => { for (int i = 0; i < 6; i++) S.piece(i * 1.1 - 3, i - 2, i * 0.7, 1.05, 1.25); }); run("pillar", (S) => { S.pillar(-3, 4, 2.6); S.pillar(3, -4, 1.6); S.pillar(5, 5, 2.9); });
            int n = Scenery.styleFor(room(zone, 16, 15, 1).ctx).props.length; o[$"{zone}.props"] = $"{n}";
            for (int i = 0; i < n; i++) { int j = i; run($"prop{i}", (S) => { S.props[j](-4, -5); S.props[j](4, 5); }); }
            run("landmark", (S) => S.landmark(-7, -6)); run("decals", (S) => S.decals()); run("rock", (S) => { S.rock(1, 2, 0.7, null, 0.8); S.rock(3, 2, 0.5, [0.1, 0.2, 0.3], 1.1); });
        }
        return o;
    }

    [GoldenDump] static Obj<string> world()
    {
        var o = new Obj<string>(); var Z = ZONES.keys;
        foreach (var (k, v) in World.LAYOUTS) o["L." + k] = v.name;
        o["BODY"] = num(World.BODY);
        foreach (var rw in new[] { "start", "workshop", "boss", "guardian", "part", "elite" }) foreach (var prev in new[] { null, "open", "ring" }) { var R = MathUtil.rng(rw.Length * 31 + 5); o[$"pick.{rw}.{prev ?? "null"}"] = Enumerable.Range(0, 24).map((_) => World.pickLayout(R, rw, prev)).join(" "); }
        int n = 0;
        void flow(string k, Flow F, double hx, double hz)
        {
            double s = 0, q = 0; int m = 0; for (int i = 0; i < F.dist.Length; i++) if (F.dist[i] < 1e9) { s += F.dist[i] * (1 + (i % 97) / 97.0); m++; }
            for (int i = 0; i < F.solid.Length; i++) q += F.solid[i] * (1 + (i % 7));
            var ds = new List<string>(); for (double x = -hx - 0.5; x <= hx + 1; x += 1.7) for (double z = -hz - 0.5; z <= hz + 1; z += 1.7) { var d = F.dir(x, z); ds.push(d != null ? J(d) : "n"); }
            o[k] = $"{B(F.ready)} {F.nx} {F.nz} {str(q)} {m} {num(s)}"; o[k + ".dir"] = ds.join(" ");
        }
        foreach (var kind in World.LAYOUTS.keys) foreach (var (hx, hz) in new (double, double)[] { (15, 15), (17.9, 15.4), (15.7, 17.3), (16, 16), (9, 9) }) foreach (int seed in new[] { 3, 11, 777, 20251, 5551212, 987654321 })
        {
            var k = $"{kind}.{str(hx)}x{str(hz)}.{seed}"; var r = room(Z[n++ % Z.length], hx, hz, seed, seed == 11 ? 4 : null, seed != 11); var c = r.ctx;
            World.buildLayout(kind, c); dump(o, k, r);
            o[k + ".ok"] = new (double x, double z)[] { (0, 0), (5, 5), (-6, 4), (7, -7), (hx - 2, 4) }.map((p) => $"{(c.ok(p.x, p.z) ? 1 : 0) + (c.ok(p.x, p.z, 2) ? 1 : 0)}").join(" ");
            var sp = World.spot(c, c.ok, 2.2); o[k + ".spot"] = sp != null ? J(sp) : "null";
            c.colliders.push(new Collider { x = 0, z = 0, r = 0.75, prize = true });
            if (seed == 777) for (double t = -hz; t <= hz; t += 1) c.colliders.push(new Collider { x = 2, z = t, r = 0.62, block = true });
            var F = new Flow(); F.build(hx, hz, c.colliders); o[k + ".f.pre"] = F.dir(1, 1) == null ? "null" : "!"; F.update(0.016, hx - 2, 0.3); flow(k + ".f0", F, hx, hz);
            DoorInfo[] doors = [new() { x = -hx - 0.6, z = 0 }, new() { x = 0, z = -hz - 0.6 }]; int cut = World.ensurePaths(hx, hz, c.colliders, seed % 2 != 0 ? new() { x = hx + 0.6, z = 0 } : new() { x = 0, z = hz + 0.6 }, doors);
            o[k + ".cut"] = $"{cut} {cols(c.colliders)}";
            var q = c.colliders.find((e) => e.block) ?? new Collider { x = 3, z = 3, r = 1 }; F.unblock(q.x, q.z, q.r); F.update(0.1, -3, 2); flow(k + ".f1", F, hx, hz); F.update(0.2, -3.2, 5.1); flow(k + ".f2", F, hx, hz);
            o[k + ".cell"] = $"{F.cell(0, 0)} {F.cell(-hx, -hz)} {F.cell(hx + 3, 0)} {F.cell(4.5, -3.2)}";
        }
        return o;
    }

    [GoldenDump] static Obj<string> hangar()
    {
        var o = new Obj<string>(); var sc = new Scene(); var H = Hangar.buildHangar(sc); var ms = sc.children.map((m) => (Mesh)m);
        o["count"] = $"{ms.length}";
        ms.forEach((m, i) => { var M = m.material; o[$"m{i}"] = geo(m.geometry); o[$"m{i}.mat"] = $"{num(M.emissive)} {num(M.opacity)} {B(M.outline)} {B(M.castShadow)} {J(M.color)}"; });
        H.lights.forEach((l, i) => { o[$"light{i}"] = J([.. l.position, .. l.color, l.radius, l.intensity]); });
        Golden.seed(5); var ev = new List<string>();
        for (int k = 0; k < 60; k++)
        {
            double t = k * 0.417 + (k > 50 ? 1000 : 0); ev.Clear();
            H._update(t, k % 9 != 0 ? 0.016 : 0, (p, n, ramp, sp, li, up) => { ev.push("s " + J([.. p, n, .. ramp.flatMap((q) => q), .. sp, .. li, .. up])); Math.random(); }, (p, c, r, i, l) => ev.push("l " + J([.. p, .. c, r, i, l])));
            o[$"t{k}"] = ms.map((m) => J([.. m.position, .. m.rotation])).join(" | ") + " # " + J(ms[2].material.color); o[$"t{k}.fx"] = $"{ev.length} {ev.join(" | ")}";
            o[$"t{k}.drone"] = J([.. H.drone.position, .. H.drone.rotation]);
        }
        H.show(false); o["hide"] = ms.map((m) => B(m.visible)).join(""); H.show(true); o["show"] = ms.map((m) => B(m.visible)).join("");
        return o;
    }

    // 시험용 구역 표 (rooms.js ZONES 사본)
    static readonly Obj<Zone> ZONES = new()
    {
        ["desert"] = new() { name = "사막 폐허", sun = new() { dir = [0.55, 0.62, 0.35], color = [1, 0.78, 0.62], k = 0.72 }, sky = [0.22, 0.23, 0.38], gnd = [0.17, 0.13, 0.15], fog = [0.09, 0.08, 0.14], floor = [[0.62, 0.5, 0.41], [0.56, 0.43, 0.37], [0.5, 0.38, 0.34]], wall = [[0.5, 0.38, 0.34], [0.58, 0.44, 0.37], [0.44, 0.33, 0.32]], stone = [[0.62, 0.58, 0.55], [0.5, 0.47, 0.46]], pattern = "noise", edge = "rock", music = ("level1", 1), guardian = "worm", cover = "sandbag", haz = new() { ["mine"] = 4, ["barrel"] = 3 } },
        ["factory"] = new() { name = "폐공장", sun = new() { dir = [0.4, 0.75, 0.5], color = [0.85, 0.9, 1], k = 0.62 }, sky = [0.24, 0.27, 0.36], gnd = [0.16, 0.16, 0.18], fog = [0.06, 0.07, 0.1], floor = [[0.38, 0.4, 0.44], [0.33, 0.35, 0.39], [0.3, 0.31, 0.35]], wall = [[0.36, 0.38, 0.44], [0.3, 0.32, 0.37]], stone = [[0.2, 0.55, 0.55], [0.85, 0.45, 0.2]], pattern = "checker", edge = "box", lamp = [1, 0.55, 0.15], music = ("level2", 1), guardian = "crane", cover = "crate", haz = new() { ["belt"] = 2, ["barrel"] = 3, ["elec"] = 1 } },
        ["crystal"] = new() { name = "수정 협곡", sun = new() { dir = [0.3, 0.8, 0.5], color = [0.72, 0.78, 1], k = 0.66 }, sky = [0.32, 0.31, 0.5], gnd = [0.17, 0.15, 0.26], fog = [0.05, 0.04, 0.1], floor = [[0.36, 0.34, 0.5], [0.31, 0.3, 0.46], [0.28, 0.25, 0.41]], wall = [[0.34, 0.32, 0.48], [0.42, 0.38, 0.55]], stone = [[0.45, 0.95, 1], [1, 0.45, 0.9]], pattern = "noise", edge = "rock", shards = true, music = ("level3", 1), guardian = "crane", cover = "crystal", haz = new() { ["pylon"] = 2.5, ["mine"] = 1 } },
        ["foundry"] = new() { name = "용암 주조소", sun = new() { dir = [0.5, 0.6, 0.4], color = [1, 0.74, 0.56], k = 0.72 }, sky = [0.34, 0.25, 0.27], gnd = [0.22, 0.13, 0.12], fog = [0.1, 0.04, 0.03], floor = [[0.36, 0.31, 0.32], [0.31, 0.27, 0.29], [0.42, 0.27, 0.22]], wall = [[0.32, 0.28, 0.31], [0.4, 0.34, 0.34]], stone = [[1, 0.45, 0.12], [1, 0.7, 0.2]], pattern = "basalt", edge = "rock", embers = true, music = ("level2", 0.92), guardian = "crane", cover = "slag", haz = new() { ["lava"] = 4, ["belt"] = 1, ["barrel"] = 2 } },
        ["tundra"] = new() { name = "동토 설원", sun = new() { dir = [0.35, 0.7, 0.6], color = [0.85, 0.92, 1], k = 0.7 }, sky = [0.32, 0.36, 0.48], gnd = [0.24, 0.26, 0.32], fog = [0.12, 0.14, 0.2], floor = [[0.74, 0.78, 0.85], [0.68, 0.72, 0.8], [0.6, 0.65, 0.75]], wall = [[0.45, 0.52, 0.62], [0.55, 0.62, 0.72], [0.38, 0.42, 0.5]], stone = [[0.6, 0.8, 0.95], [0.75, 0.88, 0.98]], pattern = "snow", edge = "rock", music = ("level3", 0.9), guardian = "worm", cover = "iceblock", haz = new() { ["ice"] = 3, ["cryo"] = 2, ["barrel"] = 1 } },
        ["orbital"] = new() { name = "궤도 정거장", sun = new() { dir = [0.2, 0.9, 0.3], color = [0.8, 0.85, 1], k = 0.48 }, sky = [0.2, 0.22, 0.32], gnd = [0.1, 0.11, 0.16], fog = [0.02, 0.02, 0.05], floor = [[0.34, 0.36, 0.42], [0.29, 0.31, 0.37], [0.24, 0.26, 0.31]], wall = [[0.38, 0.4, 0.48], [0.32, 0.34, 0.42]], stone = [[0.3, 0.9, 1], [0.9, 0.35, 1]], pattern = "plates", edge = "box", lamp = [0.3, 0.9, 1], space = true, music = ("level1", 1.1), guardian = "crane", cover = "panel", haz = new() { ["elec"] = 2, ["belt"] = 1.5, ["plasma"] = 3 } },
    };
}
