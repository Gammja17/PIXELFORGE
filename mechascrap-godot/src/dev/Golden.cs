// 원본(JS)과 모양/표가 같은지 비교할 덤프. tools/golden/lib.mjs 와 짝. `-- golden [모듈...]` 로 실행 → build/golden/cs/*.txt
//  모듈별 덤프는 GoldenXxx.cs 에 [GoldenDump] 정적 메서드로: static Obj<string> xxx()
using System.IO;
using System.Reflection;
namespace MechaScrap;

[AttributeUsage(AttributeTargets.Method)] public class GoldenDump : Attribute { }
/// 시험용 난수: lib.mjs 의 Math.random 과 같은 식
public class SeedRandom(uint s) : Random { uint s = s; public override double NextDouble() { s = unchecked(s * 1664525u + 1013904223u); return s / 4294967296.0; } }

public static class Golden
{
    public static void seed(uint n) => Math.Rnd = new SeedRandom(n);
    public static string num(double v) { double q = Math.round(v * 1e4) / 1e4; return q == 0 ? "0" : q.ToString("0.####"); }
    public static string geo(Geometry g)
    {
        if (g == null) return "null";
        static string w(List<double> a) { var t = new double[3]; for (int i = 0; i < a.Count; i++) t[i % 3] += a[i] * (1 + ((i / 3) % 97) / 97.0); return t.map(num).join(" "); }
        return $"{g.vertexCount} | {w(g.pos)} | {w(g.nrm)} | {w(g.col)}";
    }
    public static string v(V3 q) => q.map(num).join(" ");
    public static void run(string[] want)
    {
        var dir = Godot.ProjectSettings.GlobalizePath("res://build/golden/cs"); Directory.CreateDirectory(dir);
        foreach (var t in typeof(Golden).Assembly.GetTypes())
            foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                if (m.GetCustomAttribute<GoldenDump>() != null && (want.Length == 0 || want.Contains(m.Name)))
                {
                    try { var o = (Obj<string>)m.Invoke(null, null); File.WriteAllText($"{dir}/{m.Name}.txt", string.Concat(o.Select((q) => $"{q.Key} = {q.Value}\n"))); Godot.GD.Print("golden ", m.Name, " ", o.Count); }
                    catch (Exception e) { Godot.GD.Print("golden ERR ", m.Name, " ", e.InnerException ?? e); }
                }
    }
    [GoldenDump] static Obj<string> shapes()
    {
        var o = new Obj<string>(); V3 C = [0.5, 0.6, 0.7];
        void G(string k, Func<Geometry, Geometry> fn) { var g = new Geometry(); o[k] = geo(fn(g) ?? g); }
        G("box", (_) => Shapes.box(1, 2, 0.7, C)); G("tiny", (_) => Shapes.box(1, 0.05, 0.7, C)); G("cbox", (g) => Shapes.cbox(g, 1, 0.5, 0.3, C, [1, 2, 3], [0.3, 0.2, 0.1]));
        G("zloft", (g) => Shapes.zloft(g, [[0, 1, 1], [1, 0.5, 0.6, 0.1, 0.2, 0.3]], C, [1, 0, 0], [0, 1, 0], bands: [new V3(1, 0, 0)]));
        G("seg", (g) => { Shapes.pipe(g, [[0, 0, 0], [1, 2, 3], [2, 2, 2]], 0.1, C); return g; }); G("fin", (g) => Shapes.fin(g, 1, 0.4, 0.1, C, [0, 1, 0], [1, 0, 0]));
        G("vent", (g) => { Shapes.vent(g, 1, 0.5, [0, 1, 0]); return g; }); G("slab", (_) => Shapes.slab([[0, 0], [1, 0], [1, 1], [0, 1]], 0.1, C)); G("ring", (_) => Shapes.ring(1, 0.2, 0.3, 8, C));
        G("plate", (g) => Shapes.plate(g, [[0, 0], [1, 0], [1, 1], [0.2, 1.2]], 0.2, C, [0, 1, 0], [0, 0.2, 0], rim: [1, 0, 0])); G("both", (g) => Shapes.both(g, (q) => Shapes.cbox(q, 0.2, 0.3, 0.4, C, [1, 0, 0])));
        G("nozzle", (g) => Shapes.nozzle(g, 0.3, 0.5, [0, 1, 0])); G("ico", (_) => Geometry.icosphere(0.5, 2, C, 0.3, 9, 0.7)); G("grid", (_) => Geometry.grid(4, 4, 6, 6, (x, z) => MathUtil.noise2(x, z)));
        o["ik2"] = v(Shapes.ik2(-0.8, 0.2, 0.5, 0.6, -1)); o["fbm3"] = num(MathUtil.fbm3(1.3, 2.7, -3.1)); var R = MathUtil.rng(42); o["rng"] = v([R.Next(), R.Next(), R.range(2, 5)]);
        return o;
    }
}
