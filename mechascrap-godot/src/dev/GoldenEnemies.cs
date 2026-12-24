// Enemies + Troops 를 원본과 같은 씨앗, 같은 순서로 돌려 본다. tools/golden/enemies.golden.mjs 와 짝
using System.Reflection;
using System.Runtime.CompilerServices;
namespace MechaScrap;

public static class GoldenEnemies
{
    const double DT = 1 / 60.0;
    static string num(double v) => Golden.num(v);
    static string sum<T>(IReadOnlyList<T> L, Func<T, double> f) { double s = 0; for (int i = 0; i < L.Count; i++) s += f(L[i]) * (1 + (i % 13) / 13.0); return num(s); }
    static string join<T>(IReadOnlyList<T> L, Func<T, string> f) => L.Count > 0 ? string.Join(',', L.Select(f)) : "-";
    // 크기 0 인 칸(원본은 NaN 이 되기도 한다)은 안 보이므로 뺀다
    static string inst(InstancedMesh m)
    {
        double a = 0, b = 0; int h = 0;
        for (int i = 0; i < m.count; i++)
        {
            int o = i * 16; if (!(Math.abs(m.buf[o]) + Math.abs(m.buf[o + 4]) + Math.abs(m.buf[o + 8]) > 0)) { h++; continue; }
            for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) a += m.buf[o + r * 4 + c] * (c * 4 + r + 1); for (int k = 0; k < 4; k++) b += m.buf[o + 12 + k] * (k + 1);
        }
        return $"{m.count} {h} {num(a)} {num(b)}";
    }
    static string mesh(List<Mesh> L)
    {
        var V = L.FindAll((m) => m.visible);
        return $"{V.Count} {sum(V, (m) => m.position.x + 2 * m.position.y + 3 * m.position.z + m.rotation.y + m.scale.x + m.scale.y * 2 + m.scale.z * 3 + m.material.color.x + m.material.color.y * 2 + m.material.color.z * 3 + m.material.opacity)}";
    }
    static T blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    class World { public Game g; public Enemies E; public Player p; public List<string> log = []; public void w(params object[] a) => log.Add(string.Join(':', a.Select((v) => v is null ? "null" : v is string s ? s.Replace(' ', '_') : v is bool b ? (b ? "true" : "false") : num(Convert.ToDouble(v))))); }
    static World world(uint n, int depth, double hx = 14, double hz = 12)
    {
        Golden.seed(n); var W = new World(); var g = W.g = blank<Game>(); g.scene = new Scene(); g.state = "play"; g.level = 4; g.stats = new RunStats(); g.seen = ["mite", "drone"]; g.slowT = 0;
        g.engine = blank<Engine>();
        var ui = DispatchProxy.Create<IUi, UiLog>();
        ((UiLog)(object)ui).log = (m, a) => { switch (m) { case "toast": W.w("toast", a[0], a[1]); break; case "banner": W.w("banner", a[0], a[1], a[2]); break; case "enemyIntro": W.w("intro", a[0], a[1]); break; case "bossBar": W.w("bar", a[0], a[1]); break; case "comboMilestone": W.w("combo", a[0]); break; } };
        g.ui = ui; g.sfx = blank<Sound>(); g.sfx.play = (s, vol, pitch, _) => W.w(s, vol, pitch);
        g.weapons = blank<WeaponSystem>(); g.weapons.list = [];
        var p = W.p = g.player = blank<Player>(); p.r = 0.65; p.yaw = p.aimYaw = 0.4; p.slowK = 1; p.stats = new Stats { chain = 0.15, dmgMul = 1.2, ram = 30 }; p.loadout = new Loadout { paint = "rx" };
        p.addOd = (v) => W.w("od", v); p.hurt = (d, x, z) => { W.w("hurt", d, x, z); return Math.random() < 0.5; };
        var cam = new PixelCamera { yaw = Math.PI / 4, pitch = 0.78, distance = 60, viewHeight = 9 }; cam.update(480, 270, 270);
        g.fx = new Fx(g.scene) { camera = cam }; g.pickups = new Pickups(g); g.pickups.salvage = (_, _, _, _, _, _) => false;
        g.shots = blank<Shots>(); g.shots.game = g; g.shots.enemyList = [];
        var R = g.rooms = blank<Rooms>(); R.game = g; R.depth = depth; R.hx = hx; R.hz = hz; R.colliders = []; R.doors = []; R.phase = "fight"; R.op = "horde"; R.bossKind = "titan";
        R.hazards = blank<RoomHazards>(); R.hazards.game = g; R.hazards.rooms = R; R.hazards.props = [];
        R.scale = () => new EnemyScale { pw = 4, hp = 1.4, swarmHp = 1.2, dmg = 0.9, dens = 1, xp = 1.05, bul = 0.75 };
        W.E = g.enemies = new Enemies(g); W.E.k = R.scale();
        return W;
    }
    static void step(World W, int f)
    {
        var g = W.g; var E = W.E; var p = W.p;
        g.time += DT; g.frame++; g.engine.time += DT; p.slowK = 1;
        double x = p.x, z = p.z; p.x = Math.sin(f * 0.011) * 5; p.z = Math.cos(f * 0.017) * 5; p.vx = (p.x - x) / DT; p.vz = (p.z - z) / DT; p.aimYaw = f * 0.013;
        p.dashT = f % 90 < 10 ? 0.1 : 0; if (f % 90 == 0) p.dashId++; p.stats.flying = f % 400 > 340;
        E.update(DT);
        var L = g.shots.enemyList; foreach (var s in L) { s.t += DT; s.life -= DT; s.x += s.vx * DT; s.z += s.vz * DT; } g.shots.enemyList = L.FindAll((s) => s.life > 0);
        g.fx.update(DT, DT); foreach (var q in g.scene.particles) q.update(DT);
    }
    static string state(World W)
    {
        var g = W.g; var E = W.E; var L = E.list; var S = g.shots.enemyList; var B = E.boss; var K = E.wreck;
        string one(Enemy e) => $"{e.state} {num(e.x)} {num(e.y)} {num(e.z)} {num(e.yaw)} {num(e.hp)} {num(e.maxHp)} {num(e.st)} {num(e.flash)} {num(e.shots)} {sum(e.mech.meshes, (m) => m.material.emissive + m.material.color.x + m.material.color.y)}";
        string ps(string k, ParticleSystem q) => $"{q.list.Count} {sum(q.list, (a) => a.p.x + 2 * a.p.y + 3 * a.p.z + a.size + a.life)}";
        string[] r = [$"list {L.Count} {join(L, (e) => e.type + "/" + e.state)}", sum(L, (e) => e.x + 2 * e.y + 3 * e.z), sum(L, (e) => e.hp + e.shield), sum(L, (e) => e.yaw), sum(L, (e) => e.cd + e.st + e.spawnT), sum(L, (e) => e.stun + e.flash + e.kx + e.kz + e.vy), sum(L, (e) => (e.vis ?? 1) + e.rx + e.ampT + e.ice + e.hops), sum(L, (e) => (e.gait ?? 0) + e.mv + e.wk + e.wa),
            $"shots {S.Count} {sum(S, (s) => s.x + 2 * s.y + 3 * s.z + s.vx + s.vz + s.dmg + s.life)}", $"etc {E.pending.Count} {E.blasts.Count} {E.tracks.Count} {E.strikes.Count} {g.chips} {num(g.hitStopT)} {num(g.slowT)} {num(g.stats.kills)} {num(g.stats.dealt)}",
            $"gems {g.pickups.gems.Count} {sum(g.pickups.gems, (q) => q.x + q.z + q.value)} {g.pickups.items.Count}", $"boss {(B != null ? one(B) : "-")} {(K != null ? one(K.B) : "-")} {num(E.warn.material.opacity)} {mesh([E.warn])}", $"haz {mesh(E.hazards.lines)} {mesh(E.hazards.rings)}",
            "inst " + string.Join(' ', new[] { E.aura, E.bubble, E.marker, E.tele, E.teleLane, E.teleDisc }.Select(inst)), $"kin {join(E.kin.keys.OrderBy((k) => k, StringComparer.Ordinal).ToList(), (k) => k + E.kin[k])}",
            "mesh " + string.Join(' ', E.meshes.values.Where((M) => M.body.count > 0).Select((M) => string.Join(' ', new[] { M.body, M.glow }.Concat(M.limbs.Select((q) => q.mesh)).Select(inst)))),
            $"fx {ps("", g.fx.sparks)} {ps("", g.fx.smoke)} {ps("", g.fx.trail)} {ps("", g.fx.px)} {ps("", g.fx.pxr)} {g.fx.lights.Count} {num(g.fx.trauma)} {inst(g.fx.debrisMesh)}", $"log {(W.log.Count > 0 ? string.Join(' ', W.log) : "-")}", $"rnd {num(Math.random())}"];
        W.log.Clear(); return string.Join(' ', r);
    }
    static double near(double q) => Math.max(-9, Math.min(9, q));
    [GoldenDump] static Obj<string> enemies()
    {
        var o = new Obj<string>(); var KIND = Enemies.ENEMY_TYPES.keys.FindAll((k) => !Enemies.ENEMY_TYPES[k].part);
        // ---- 종류마다 따로: 걷기, 공격, 맞기, 띄우기, 빙결 ----
        for (int ti = 0; ti < KIND.Count; ti++) foreach (int depth in new[] { 1, 7 })
        {
            string type = KIND[ti]; var W = world((uint)(100 + ti * 2 + depth), depth); var E = W.E;
            for (int i = 0; i < 3; i++) { var e = E.spawn(type, Math.sin(ti + i * 2) * 7, Math.cos(ti + i * 2) * 7, elite: i == 2); if (e != null) { e.spawnT = 0.6; e.cd = 0.5 + i * 0.3; } }
            if (type is "medic" or "amp") for (int i = 0; i < 4; i++) { var e = E.spawn("shield", i * 2 - 3, 4); e.hp *= 0.5; }
            for (int n = 0; n < 420; n++)
            {
                int f = n; step(W, f);
                if (f % 50 == 20) E.each(W.p.x, W.p.z, 6, (e) => E.hit(e, 4 + f % 7, Math.sin(f), Math.cos(f), 3, crit: f % 100 == 20, launch: f % 150 == 20 ? 6 : 0, stun: f % 200 == 70 ? 0.4 : 0));
                if (f == 250) foreach (var e in E.list) E.freeze(e, 0.8);
                if (f % 10 == 0) o[$"one.{type}.{depth}.{f}"] = state(W);
            }
        }
        // ---- 특성마다 ----
        for (int ai = 0; ai < Enemies.AFFIXES.Count; ai++)
        {
            string a = Enemies.AFFIXES.keys[ai]; var W = world((uint)(300 + ai), 6); var E = W.E; string[] ts = ["drone", "tank", "brute", "mite"]; for (int i = 0; i < 4; i++) E.spawn(ts[i], i * 4 - 6, 6 - i, elite: true, affix: i % 2 != 0 ? [a] : [a, "shielded"]);
            for (int f = 0; f < 500; f++)
            {
                step(W, f); if (f % 25 == 0 && f % 200 < 100) foreach (var e in E.list.ToList()) E.hit(e, 14, 0, 0, 2, quiet: f % 50 == 0); if (f == 440) E.detonateAll();
                if (f % 10 == 0) o[$"affix.{a}.{f}"] = state(W);
            }
        }
        // ---- 떼: 무리 스폰, 섞인 적, 연쇄 폭발, 조준, 정리 ----
        foreach (int depth in new[] { 0, 3, 6, 8 })
        {
            var W = world((uint)(500 + depth), depth); var g = W.g; var E = W.E; var p = W.p; if (depth == 6) g.lowGrav = true;
            for (int n = 0; n < 900; n++)
            {
                int f = n;
                if (f % 60 == 0 && f < 600) { E.pack(f % 120 != 0 ? "mite" : "drone", near(f * 0.03 - 8), near(6 - f * 0.02), 14, 2.4, 0.1); E.queue(KIND[(f / 60 + depth * 3) % KIND.Count], near(-6 + f * 0.01), -5, f % 180 == 0, 0.2); }
                step(W, f);
                if (f % 40 == 10) E.blast(p.x + 2, p.z, 3, 30, f % 80 == 10); if (f % 9 == 0) E.each(p.x, p.z, 3.4, (e) => E.hit(e, 9, e.x - p.x, e.z - p.z, 1.5, quiet: true, noNum: f % 2 == 0));
                if (f % 30 == 0) { var e = E.nearest(p.x, p.z, f % 60 != 0 ? 6 : 1e9); var e2 = E.nearest(p.x, p.z, 8, e); o[$"near.{depth}.{f}"] = $"{(e != null ? e.type + " " + num(e.x) : "-")} {(e2 != null ? e2.type + " " + num(e2.x) : "-")} {E.alive}"; }
                if (f == 780) E.detonateAll(); if (f % 10 == 0) o[$"swarm.{depth}.{f}"] = state(W);
            }
            E.spawnBoss(1, 2); step(W, 901); E.clear(); o[$"swarm.{depth}.clear"] = state(W) + " " + g.scene.children.Count;
        }
        // ---- 적 탄 무늬 ----
        {
            var W = world(700, 5); var E = W.E; var p = W.p;
            for (int f = 0; f < 480; f++)
            {
                if (f % 48 == 0) switch (f / 48)
                {
                    case 0: E.fan(0, 0, 0.4, 5, 0.2, 6, 10); break; case 1: E.lay(1, 2, 0.8, 0.5, 5, 9); E.lay(1, 3, 0.8, 0.5, 5, 9, "orb", 1.3); break; case 2: E.curve(0, 0, 1, 5, 9, 0.8, 1); break; case 3: E.burst(2, 1, 0.3, 5, 9, 0.3, 0.6, 8, 4); break;
                    case 4: E.burst(2, 1, 0.3, 5, 9, 0.3, 0.6, 5, 4, kind: "shell", y: 1.2, aim: true, step: 0.3); break; case 5: E.converge(p.x, p.z, 7, 24, 3, 9); break; case 6: E.converge(p.x, p.z, 7, 24, 3, 9, 4, 0.5, "shell"); break; case 7: E.strike(p.x, p.z, 2, 0.4, 14, 7); break; case 8: E.keep = 0.45; E.ring(0, 0, 20, 5, 9); E.keep = 1; break; case 9: E.ring(0, 0, 20, 5, 9, "shell", 0.3, 0.8); break;
                }
                step(W, f); if (f % 4 == 0) o[$"shots.{f}"] = state(W);
            }
        }
        // ---- 최종 보스: 두 번 쓰러질 때까지 ----
        string[] BK = ["titan", "bastion", "ren", "nobody"];
        for (int bi = 0; bi < 4; bi++)
        {
            string kind = BK[bi]; var W = world((uint)(800 + bi), 8, 16, 15); var g = W.g; var E = W.E; g.rooms.bossKind = kind; E.spawnBoss(bi, -bi);
            for (int f = 0; f < 6600; f++)
            {
                step(W, f); var B = E.boss; if (B != null && f % 20 == 0) E.hit(B, B.maxHp * (B.reborn ? 0.007 : 0.0065), 0.6, 0.8, 5, crit: f % 60 == 0, quiet: f % 40 == 0); if (f % 500 == 499) E.blast(B?.x ?? 0, B?.z ?? 0, 3, 40);
                if (f % 700 == 0) foreach (var e in E.list.ToList()) { e.hp = 0; E.kill(e); }
                if (f % 20 == 0) o[$"boss.{kind}.{f}"] = state(W);
            }
        }
        return o;
    }
}
