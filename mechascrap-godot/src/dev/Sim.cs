// 흐름 비교(이식 쪽): 창 없이 게임을 시드 고정으로 돌리고 N프레임마다 상태 한 줄을 남긴다. tools/sim/drive.js 와 한 줄씩 짝이다 (한쪽만 고치지 말 것)
//  gdm --headless --path . -- sim <시나리오> [trace=a:b]  → build/sim/cs/<이름>.txt   (여러 개: tools/sim/cs.sh, 비교: tools/sim/cmp.py)
using System.Diagnostics;
using System.IO;
namespace MechaScrap;

public static class Sim
{
    const double DT = 1 / 60.0; const int EVERY = 10;
    // drive.js 의 Math.random 과 같은 식 + 부른 횟수
    class Rng : Random
    {
        public uint s = 1; public int calls;
        public override double NextDouble()
        {
            s = unchecked(s * 1664525u + 1013904223u); calls++;
            if (tr != null && F >= tr[0] && F <= tr[1])
            {
                var st = new StackTrace(2, true); var L = new List<string>();
                for (int i = 0; i < st.FrameCount && L.Count < 4; i++) { var fr = st.GetFrame(i); var m = fr.GetMethod(); if (m == null || m.DeclaringType == typeof(Math)) continue; L.Add($"{m.Name} {Path.GetFileName(fr.GetFileName() ?? "")}:{fr.GetFileLineNumber()}"); }
                traceOut.Add($"{F} {calls} {s} {string.Join(" < ", L)}");
            }
            return s / 4294967296.0;
        }
    }
    static int[] tr; static int F = -1; static readonly List<string> traceOut = [];
    static double vt;
    static int h(int f) => (int)(unchecked((uint)(f + 1) * 2654435761u) >> 16);
    static string i3(double v) { double q = Math.floor(v * 1000 + 0.5); return q == 0 ? "0" : double.IsFinite(q) ? q.ToString("0") : str(q); }

    public static Game run(Godot.Control world, Overlay overlay, string[] args)
    {
        var root = Godot.ProjectSettings.GlobalizePath("res://");
        var trace = args.FirstOrDefault((a) => a.StartsWith("trace="))?[6..];
        var all = JSON.parse(File.ReadAllText(root + "tools/sim/scenarios.json")) as List<object>;
        Directory.CreateDirectory(root + "build/sim/cs");
        foreach (var name in args.Where((a) => !a.Contains('=')))
        {
            var sc = all.Select(JSON.obj).First((q) => (string)q["name"] == name);
            tr = trace?.Split(':').Select(int.Parse).ToArray();
            var lines = one(world, overlay, sc);
            File.WriteAllLines(root + $"build/sim/cs/{name}.txt", lines);
            if (tr != null) File.WriteAllLines(root + $"build/sim/cs/{name}.trace", traceOut);
            break; // 정적 상태가 남으므로 한 번에 하나만
        }
        if (last != null) { last.thumbs.dispose(); last.engine.renderer.dispose(); } // 끝낼 때 그래픽 자원 돌려주기
        return last;
    }

    static Game last;
    static List<string> one(Godot.Control world, Overlay overlay, Obj<object> sc)
    {
        bool has(string k) => JSON.truthy(sc[k]);
        double num(string k) => JSON.num(sc[k]);
        var rng = new Rng();
        Js.clock = () => vt; Math.coarse = true; Math.Rnd = rng;
        if (sc["size"] is List<object> sz) world.GetTree().Root.Size = new Godot.Vector2I((int)JSON.num(sz[0]), (int)JSON.num(sz[1])); else world.GetTree().Root.Size = new Godot.Vector2I(1280, 720);
        Engine.forceTouch = has("touch"); Engine.forceDpr = 1;
        localStorage.path = $"user://sim_{sc["name"]}.json";
        foreach (var f in new[] { localStorage.path, localStorage.path + ".tmp" }) if (Godot.FileAccess.FileExists(f)) Godot.DirAccess.RemoveAbsolute(f);
        localStorage.reload();
        foreach (var (k, v) in sc.has("storage") ? JSON.obj(sc["storage"]) : new Obj<object>() { ["mechaforge.tutorial"] = "1", ["mechaforge.prologue"] = "1", ["mf-meta"] = "{\"v\":1,\"life\":{\"runs\":5}}" }) localStorage.setItem(k, (string)v);
        var size = world.GetTree().Root.Size; NullUi.makeDocument(size.X, size.Y);
        rng.s = 777; rng.calls = 0;
        var g = new Game(world, overlay, new NullUi());
        last = g;
        var lines = new List<string> { $"boot {rng.calls} {rng.s}" };
        g.engine.renderer.render = (scene, cam, cw, ch, scale, time) => { cam.update((int)Math.ceil((double)cw / scale) + 2, (int)Math.ceil((double)ch / scale) + 2, (double)ch / scale); scene.updateWorld(); };
        g.thumbs.off = true; g.sfx.play = (_, _, _, _) => { };
        rng.s = (uint)num("seed"); rng.calls = 0;
        var p = g.player; var R = g.rooms; var en = g.enemies; int seed = (int)num("seed");
        int bRoom = -99; double bT = 0, bExit = 0, bTick = 0; string bLast = "";

        void begin()
        {
            if (has("boss")) R.bossKind = (string)sc["boss"];
            if (tr != null) { var o = g.enemies.hit; g.enemies.hit = (e, d, x, z, k, crit, quiet, noNum, launch, stun) => { if (F >= tr[0] && F <= tr[1]) traceOut.Add($"{F} H {e.type} {e.x:R} {e.z:R} {e.hp:R} {d:R} {x:R} {z:R}"); o(e, d, x, z, k, crit, quiet, noNum, launch, stun); }; }
            foreach (var q in JSON.arr(sc["weapons"])) { var w = (List<object>)q; if (w[1] is string) g.debug.weapon((string)w[0], evo: true); else g.debug.weapon((string)w[0], (int)JSON.num(w[1])); }
            if (sc.has("mods")) { foreach (var (k, v) in JSON.obj(sc["mods"])) p.loadout.modules[k] = (int)JSON.num(v); p.rebuild(true); p.refreshStats(); }
            if (has("level")) g.debug.level((int)num("level"));
            if (has("chips")) g.chips = (int)num("chips");
            if (sc["goto"] is List<object> go) { R.depth = (int)JSON.num(go[0]); g.nextRoom((string)go[1], "E", go.Count > 2 ? go[2] as string : null, go.Count > 3 ? go[3] as string : null); }
        }
        void setup()
        {
            foreach (var (k, v) in JSON.obj(sc["sel"])) g.selection[k] = (string)v;
            if (has("title")) { g.prologue.title(); return; }
            foreach (var (k, v) in JSON.obj(sc["force"])) { if (k == "zone") R.force.zone = (string)v; else if (k == "layout") R.force.layout = (string)v; else if (k == "op") R.force.op = (string)v; else { R.force.special = (string)v; R.force.noSpecial = v == null; } }
            g.startRun(null);
            begin();
        }
        void evt(List<object> e)
        {
            var kind = (string)e[1];
            if (kind == "save") lines.Add($"# {F} save {localStorage.getItem("mechaforge.run")?.Replace(",null,null],\"time\"", "],\"time\"").Replace(",null],\"time\"", "],\"time\"")}"); else if (kind == "hangar") g.toHangar(); else if (kind == "resume") lines.Add($"# {F} resume {g.resume.label(null)} {(g.resume.start() ? "true" : "false")}");
            if (g.state != "play") return;
            if (kind == "mid") en.spawnMid((string)e[2], R.hx * 0.4, -R.hz * 0.4); else if (kind == "level") g.debug.level((int)JSON.num(e[2])); else if (kind == "cards") g.debug.cards((string)e[2]); else if (kind == "spawn") g.debug.spawn((string)e[2], (int)JSON.num(e[3]), JSON.num(e[4]));
        }
        var held = new HashSet<string>();
        void key(string k, bool v) { if (held.Contains(k) == v) return; if (v) { held.Add(k); g.engine.input.keydown(k == " " ? "Space" : k); } else { held.Remove(k); g.engine.input.keys.Remove(k == " " ? "Space" : k); } }
        void keys(int f)
        {
            int q = h(f / 40 + seed);
            key("w", (q & 3) == 0); key("s", (q & 3) == 1); key("a", (q >> 2 & 3) == 0); key("d", (q >> 2 & 3) == 1);
            key("j", f % 200 < 170); key("k", f % 140 == 70); key(" ", f % 95 == 40); key("l", f % 300 == 299);
            if (has("god")) { p.hp = p.stats.maxHp; p.invuln = Math.max(p.invuln, 0.2); }
        }
        void control(int f)
        {
            if (g.state == "levelup") { if (f % 20 == 0 && g.choices?.Count > 0) { int i = h(f) % g.choices.Count; lines.Add($"# {f} pick {string.Join(",", g.choices.Select((c) => c.id + ":" + (c.level != 0 ? c.level.ToString() : "")))} -> {i}"); g.pick(i); } return; }
            if (g.state == "install") { if (h(g.level) % 2 != 0 && g.installer.t > 0.3) g.installer.skip(); return; }
            if (g.state == "station")
            {
                if (f % 15 != 0) return;
                var L = g.stationParts(); var q = L.filter((w) => w.canEvolve || w.level < w.max);
                if (g.chips > 0 && q.Count > 0) { var w = q[h(f) % q.Count]; var act = w.canEvolve && g.chips > 1 ? "evo" : w.level < w.max ? "up" : "repair"; lines.Add($"# {f} station {act} {w.id} {(g.stationAct(act, w.kind, w.id) ? "true" : "false")}"); }
                else { if (L.Count > 3 && h(f) % 3 == 0) lines.Add($"# {f} scrap {L[^1].id} {(g.stationAct("scrap", L[^1].kind, L[^1].id) ? "true" : "false")}"); g.closeStation(); }
                return;
            }
            if (g.state == "paused") g.pause(false);
            if (g.state != "play" || g.attract) { if (!g.attract) g.botAxis = new Axis2(); return; }
            if (has("keys")) { keys(f); return; }
            if (bRoom != R.depth) { bRoom = R.depth; bT = 0; bExit = 0; bTick = 0; }
            bT += DT;
            double? tx = null, tz = null; bool near = false;
            if (R.phase == "exits" && R.doors.Count > 0)
            {
                var d = R.doors[h(R.depth * 7 + seed) % R.doors.Count]; tx = d.x * 1.4; tz = d.z * 1.4;
                bExit += DT;
                if (bExit > 6) { bExit = 0; g.nextRoom(d.reward, d.side == "W" ? "E" : "N", d.op, d.zone); return; }
            }
            else if (R.prize != null && !R.prize.taken && R.prize.y == 0) { tx = R.prize.x; tz = R.prize.z; }
            else if (R.phase == "fight" && R.op == "control" && R.cp < R.points.Count) { tx = R.points[R.cp].x; tz = R.points[R.cp].z; }
            Enemy best = null; double bd = 1e9;
            foreach (var e in en.list) { if (e.dead || e.under) continue; double d = Math.hypot(e.x - p.x, e.z - p.z); if (d < bd) { bd = d; best = e; } }
            if (tx == null && best != null) { tx = best.x; tz = best.z; near = true; }
            double x = 0, z = 0;
            if (tx != null)
            {
                double dx = tx.Value - p.x, dz = tz.Value - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1;
                if (near) { double k = d > 5 ? 1 : d < 3 ? -1 : 0, c = f / 240 % 2 != 0 ? 0.8 : -0.8; x = (dx / d) * k - (dz / d) * c; z = (dz / d) * k + (dx / d) * c; }
                else if (d > 0.4) { x = dx / d; z = dz / d; }
            }
            if (f % 150 > 120) { double q = x; x = -z; z = q; } // 끼었을 때 벗어나게
            double l = Math.hypot(x, z);
            g.botAxis = l > 0.01 ? new Axis2 { x = x / l, z = z / l } : new Axis2();
            p.mouseActive = has("mouse") && best != null; if (p.mouseActive) p.mouseYaw = Math.atan2(best.x - p.x, best.z - p.z);
            g.btn.attack = f % 300 < 280; g.btn.attackPressed = f % 12 == 0;
            if (f % 140 == 70) g.btn.special = true;
            if (f % 95 == 40) g.btn.dash = true;
            if (f % 700 == 350) g.btn.mode = true;
            if (p.od >= 1) g.btn.overdrive = true;
            if (has("god")) { p.hp = p.stats.maxHp; p.invuln = Math.max(p.invuln, 0.2); }
            // 막히지 않게 돕기: 싸움이 길어지면 적에게 일정 피해
            if (has("assist") && R.phase == "fight" && bT > num("assist") && (bTick -= DT) <= 0)
            {
                bTick = 0.5; g.dmgSrc = "autotest";
                foreach (var e in en.list.ToArray()) if (!e.dead && !e.prop) en.hit(e, e.maxHp * (e.boss ? 0.07 : e.guard != null ? 0.1 : 0.45) + 1, 0, 0, 0, quiet: true, noNum: true);
                g.dmgSrc = null;
            }
        }
        string line(int f)
        {
            int n = 0; double ex = 0, ez = 0, eh = 0; foreach (var e in en.list) { if (e.dead) continue; n++; ex += e.x; ez += e.z; eh += e.hp; }
            double a = 0, b = 0; foreach (var o in g.shots.list) a += o.x + o.z; foreach (var o in g.shots.enemyList) b += o.x + o.z;
            double gx = 0; foreach (var o in g.pickups.gems) gx += o.x + o.z; int pn = 0; foreach (var q in g.scene.particles) pn += q.list.Count;
            var cam = g.engine.camera;
            return $"{f} {g.state} {R.phase ?? "undefined"} | rng {rng.calls} {rng.s} | p {i3(p.x)} {i3(p.z)} {i3(p.yaw)} hp {i3(p.hp)} od {i3(p.od)} | xp {i3(g.xp)} lv {g.level} chips {g.chips} | en {n} {i3(ex)} {i3(ez)} {i3(eh)} pend {en.pending.Count} | sh {g.shots.list.Count} {i3(a)} es {g.shots.enemyList.Count} {i3(b)} | gems {g.pickups.gems.Count} {i3(gx)} items {g.pickups.items.Count} parts {g.pickups.parts.Count} | fx {pn} | kills {str(g.stats?.kills ?? 0)} dealt {i3(g.stats?.dealt ?? 0)} taken {i3(g.stats?.taken ?? 0)} | cam {i3(cam.target[0])} {i3(cam.target[2])}";
        }
        // trace 구간: 모든 적과 탄을 끝자리까지
        void dump(int f)
        {
            if (tr == null || f < tr[0] || f > tr[1]) return;
            string S(double v) => v == 0 ? "0" : v.ToString("R");
            traceOut.Add($"{f} P {S(p.x)} {S(p.z)} {S(p.yaw)} {S(p.aimYaw)} {S(p.hp)}");
            for (int i = 0; i < en.list.Count; i++) { var e = en.list[i]; traceOut.Add($"{f} E{i} {e.type} {S(e.x)} {S(e.y)} {S(e.z)} {S(e.hp)} {S(e.kx)} {S(e.kz)}"); }
            for (int i = 0; i < g.shots.list.Count; i++) { var o = g.shots.list[i]; traceOut.Add($"{f} S{i} {S(o.x)} {S(o.y)} {S(o.z)} {S(o.vx)} {S(o.vz)}"); }
            for (int i = 0; i < g.shots.enemyList.Count; i++) { var o = g.shots.enemyList[i]; traceOut.Add($"{f} B{i} {S(o.x)} {S(o.z)}"); }
            for (int i = 0; i < g.pickups.gems.Count; i++) { var o = g.pickups.gems[i]; traceOut.Add($"{f} G{i} {S(o.x)} {S(o.z)}"); }
        }
        void room(int f)
        {
            string or(string s) => string.IsNullOrEmpty(s) ? "-" : s;
            var q = $"{R.depth} {R.reward} {or(R.op)} {R.zone} {or(R.layout)} {or(R.special)} hx {i3(R.hx)} {i3(R.hz)} col {R.colliders.Count} doors {string.Join("/", R.doors.Select((d) => d.side + d.reward + d.op))} haz {en.list.Count} w {string.Join(",", g.weapons.list.Select((w) => $"{w.id}@{w.slot}{w.level}{(w.evo ? "*" : "")}"))} m {string.Join(",", p.loadout.modules.Select((m) => m.Key + m.Value))}";
            var k = $"{R.depth} {R.zone} {R.phase == "exits"} {g.weapons.list.Count}"; if (k == bLast) return; bLast = k; lines.Add($"# {f} room {q}");
        }
        try
        {
            int N = (int)Math.round(num("secs") * 60); double overT = 0;
            var events = JSON.arr(sc["events"]);
            for (int f = 0; f < N; f++)
            {
                F = f; vt += 1000 / 60.0; runTimers();
                if (f == 5) setup();
                if (f > 5 && has("title") && f == 240) g.startRun(null);
                if (f > 5) { foreach (var e in events) if (JSON.num(((List<object>)e)[0]) == f) evt((List<object>)e); control(f); }
                g.engine.step(DT);
                g.octx?.flush();
                if (f >= 5) room(f);
                dump(f);
                if (f > 5 && f % EVERY == 0) lines.Add(line(f));
                if (g.state is "over" or "victory" && (overT += DT) > 0.5) { if (!has("again")) break; overT = 0; lines.Add($"# {f} again"); if (h(f) % 2 != 0) g.restart(); else { g.toHangar(); g.startRun(null); } }
            }
            lines.Add($"end {g.state} scrap {str(g.meta.scrap)} best {g.best.depth} life {str(g.meta.data.life.runs)}/{str(g.meta.data.life.wins)} by {string.Join(",", (g.stats?.byWeapon ?? new()).Select((q) => $"{q.Key}:{i3(q.Value)}"))}");
        }
        catch (Exception e) { lines.Add($"ERR {F} {e.ToString().Replace("\n", " | ")}"); Godot.GD.Print("sim ERR ", sc["name"], " ", F, " ", e); }
        Godot.GD.Print("cs ", sc["name"], " ", lines.Count, " lines");
        return lines;
    }
}
