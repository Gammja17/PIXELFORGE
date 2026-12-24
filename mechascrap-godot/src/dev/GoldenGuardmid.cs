// 예고선 풀(Hazards), 레이저 판정, 수호자 고르기. tools/golden/guardmid.golden.mjs 와 짝
using System.Runtime.CompilerServices;
namespace MechaScrap;

public static class GoldenGuardmid
{
    static T blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    [GoldenDump] static Obj<string> guardmid()
    {
        var o = new Obj<string>(); var H = new Hazards(new Scene()); V3[] C = [[1, 0.3, 0.3], [0.2, 0.5, 1]];
        o["pool"] = $"{H.lines.Count} {H.rings.Count}";
        for (int f = 0; f < 60; f++)
        {
            for (int i = 0; i < f; i++) { if (i % 3 == 0) H.line(i, f, i * 0.3, 5 + i, 0.2, C[i % 2], 0.4); else if (i % 3 == 1) H.ring(i, f, 1 + i * 0.1, C[i % 2]); else H.laser(i, f, f * 0.1, 9, 0.5, i % 2 == 0, f * 0.01); }
            H.flush();
            var L = H.lines.concat(H.rings); double s = 0; for (int i = 0; i < L.Count; i++) { var m = L[i]; if (m.visible) s += (m.position[0] + 2 * m.position[1] + 3 * m.position[2] + m.rotation[1] + m.scale[0] + 2 * m.scale[1] + 3 * m.scale[2] + m.material.opacity + m.material.color[0] + 2 * m.material.color[2]) * (1 + i / 88.0); }
            o["pool." + f] = $"{L.filter((m) => m.visible).Count} {Golden.num(s)}";
        }
        for (int i = 0; i < 400; i++) o["hit." + i] = Hazards.laserHits(Math.sin(i) * 6, Math.cos(i * 1.7) * 6, Math.sin(i * 0.3), 1, i * 0.21, 5, 0.9) ? "1" : "0";
        for (int i = 0; i < 60; i++) { var r = blank<Rooms>(); r.game = blank<Game>(); r.seed = i * 7919; r.path = [.. Enumerable.Range(0, i % 4).Select((_) => new PathStep { reward = "guardian" })]; o["pick." + i] = string.Join(' ', new[] { null, "worm", "crane", "hydra", "spider" }.Select((z) => Guardian.pickGuardian(r, z))); }
        return o;
    }
}
