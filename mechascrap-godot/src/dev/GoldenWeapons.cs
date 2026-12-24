// 무기 도형 + 무기 하나하나를 가짜 전장에서 같은 씨앗으로 돌려 본 상태. tools/golden/weapons.golden.mjs 와 짝
//  적의 hit/blast 와 player.hurt 는 적기만 한다. 조준, 찾기(each/nearest), 이펙트는 진짜를 쓴다
using System.Runtime.CompilerServices;
using static MechaScrap.Golden;
using static MechaScrap.Weapons;
namespace MechaScrap;

public static class GoldenWeapons
{
    static T blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static string sum<T>(IEnumerable<T> L, Func<T, double> f) { double s = 0; int i = 0; foreach (var q in L) s += f(q) * (1 + (i++ % 13) / 13.0); return num(s); }
    static string inst(InstancedMesh m)
    {
        double a = 0, b = 0;
        for (int i = 0; i < m.count; i++) { int o = i * 16; for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) a += m.buf[o + r * 4 + c] * (c * 4 + r + 1); for (int k = 0; k < 4; k++) b += m.buf[o + 12 + k] * (k + 1); }
        return $"{m.count} {num(a)} {num(b)}";
    }
    static string v3(V3 a) => num(a[0] + 2 * a[1] + 3 * a[2]);
    static string mesh(Mesh m) => m.visible ? $"{v3(m.position)} {v3(m.rotation)} {v3(m.scale)} {v3(m.material.color)} {num(m.material.opacity)}" : "-";
    static string B(bool b) => b ? "true" : "false";
    static string nums(params double[] a) => a.map(num).join(" ");
    class Opt { public double hit, size = 1; public int level = 3, frames = 200, n = 46; public bool auto, mouse, dash, enemyShots, oc, cut, fewer, mines; }

    static void world(Obj<string> o, string name, List<WeaponInst> list, Stats st = null, Opt opt = null)
    {
        opt ??= new(); seed(5); var scene = new Scene(); double[] log = [0, 0, 0, 0], sfx = [0, 0];
        var cam = new PixelCamera { yaw = Math.PI / 4, pitch = 0.78, distance = 60, viewHeight = 9 }; cam.update(480, 270, 270);
        var g = blank<Game>(); g.scene = scene; g.state = "play"; g.level = opt.level; g.autoAtk = opt.auto; g.engine = blank<Engine>(); g.engine.camera = cam; g.ctl = new(); g.rooms = blank<Rooms>(); g.rooms.hx = 12; g.rooms.hz = 10;
        int sn = 0; g.sfx = blank<Sound>(); g.sfx.play = (n, vol, pitch, _) => { sn++; sfx[0]++; sfx[1] += (n.Length + vol * 3 + pitch * 7) * (1 + (sn % 7) / 7.0); };
        var fx = g.fx = new Fx(scene); fx.camera = cam; var shots = g.shots = new Shots(g); var ws = g.weapons = new WeaponSystem(g);
        var en = g.enemies = blank<Enemies>(); en.game = g; en.list = []; en.grid = new Grid(); int hn = 0;
        void put(int k, params double[] a) { hn++; log[k]++; double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * (i + 1); log[3] += s * (1 + (hn % 11) / 11.0); }
        en.hit = (e, dmg, dx, dz, kn, crit, quiet, noNum, launch, stun) => { if (e.dead) return; put(0, e.i, dmg, dx, dz, kn, crit ? 1 : 0, quiet ? 1 : 0, noNum ? 1 : 0, launch, stun); e.hp -= dmg; if (!e.T.anchor) { e.x += dx * kn * 0.01; e.z += dz * kn * 0.01; } if (e.hp <= 0) e.dead = true; };
        en.blast = (x, z, r, dmg, hp, delay) => put(1, x, z, r, dmg, hp ? 1 : 0, delay);
        var loadout = new Loadout { legs = "walker", frame = "standard", head = "vfin", paint = "rx", weapons = list };
        var p = g.player = blank<Player>(); p.game = g; p.r = 0.65; p.hit = opt.hit; p.size = opt.size; p.yaw = 0.4; p.moveYaw = 0.4; p.dashDir = [0.6, 0.8]; p.sw = new(); p.mech = Parts.buildMech(loadout);
        p.stats = st ?? S(); p.hurt = (d, x, z) => { put(0, d, x, z); return hn % 3 != 0; };
        ws.reset(); ws.list = list;
        { var fire = ws.fire; ws.fire = (w, yaw, mul) => { g.dmgSrc = w.id; fire(w, yaw, mul); }; }   // Runhooks.cs 처럼 쏜 무기를 적는다 (연출 배율 vk 가 달라진다)
        EnemyType[] TYPES = [new() { mass = 1 }, new() { mass = 3 }, new() { mass = 8, anchor = true }, new() { mass = 1, mine = true }, new()];
        for (int i = 0; i < opt.n; i++) en.list.Add(new Enemy { i = i, T = TYPES[i % 11 == 10 ? 3 : i % 9 == 8 ? 2 : i % 5 == 4 ? 4 : i % 2], x = Math.sin(i * 2.4) * (1.5 + i * 0.22), z = Math.cos(i * 2.4) * (1.5 + i * 0.2), y = i % 6 == 0 ? 0.9 : 0, r = 0.35 + (i % 4) * 0.2, hp = 60 + (i * 37) % 200, spawnT = i % 13 == 12 ? 0.1 : 1, under = i % 17 == 16, ctrl = i % 19 == 18, mass = i % 7 == 6 ? 4 : 0 });
        for (int f = 0; f < opt.frames; f++)
        {
            double dt = f % 50 == 49 ? 0 : 1 / 60.0 * (f % 3 == 2 ? 1.4 : 1); g.frame = f; g.time += dt; g.engine.time = g.time;
            p.x = Math.sin(f * 0.02) * 2; p.z = Math.cos(f * 0.017) * 2 - 2; p.moveYaw = f * 0.03; p.moveMag = f % 80 < 40 ? 1 : 0; p.yaw = f * 0.021; if (opt.mouse) { p.mouseActive = f % 60 < 30; p.mouseYaw = -f * 0.05; }
            p.dashT = opt.dash && f % 45 < 8 ? 0.1 : 0; if (opt.dash && f % 45 == 0) p.dashId++;
            p.mech.root.position = [p.x, 0, p.z]; p.mech.root.rotation = [0, p.yaw, 0]; p.mech.root.updateWorld();
            foreach (var e in en.list) { e.x += Math.sin(f * 0.05 + e.i) * 0.03; e.z += Math.cos(f * 0.04 + e.i * 1.7) * 0.03; if (e.dead && (f + e.i) % 20 == 0) { e.dead = false; e.hp = 90; } }
            var all = en.list; var live = all.filter((e) => !e.dead); en.list = live; en.grid.clear(); foreach (var e in live) en.grid.insert(e);
            var ctl = g.ctl = new Ctl { attack = !opt.auto && f % 90 < 70, attackPressed = !opt.auto && f % 90 == 75, special = f % 95 == 40 };
            if (opt.enemyShots) for (int i = 0; i < 3; i++) { double a = f * 0.37 + i * 2.1; shots.enemyShot(p.x + Math.sin(a) * 6, 1, p.z + Math.cos(a) * 6, -Math.sin(a + 0.1) * 5, -Math.cos(a + 0.1) * 5, 5 + i, i != 0 ? "orb" : "shell"); }
            if (opt.mines && f < 40) shots.mine(new Mine { x0 = 0, z0 = 0, y0 = 1, x = f * 0.2 - 4, z = f * 0.1, dmg = 10, aoe = 2, chain = f % 2 == 0 });
            if (opt.fewer && f == 0) ws.syncBits();
            if (opt.oc && f % 25 == 0) ws.overclock(); if (f == 150 && opt.cut) { ws.cancelCombo(); shots.clear(); ws.hideSwings(); if (opt.fewer) ws.list[0].level = 1; ws.syncBits(); } if (f == 190 && opt.cut) ws.hideOrbitals();
            ws.update(dt, ctl); shots.update(dt); fx.update(dt, dt); foreach (var q in scene.particles) q.update(dt);
            en.list = all;
            if (f % 10 != 9) continue;
            var L = new List<string> { $"hit {log.map(num).join(" ")} sfx {sfx.map(num).join(" ")} src {g.dmgSrc ?? "null"} stop {num(g.hitStopT)}",
                $"p {nums(p.ex, p.ez, p.aimGoal, p.aimHold, p.attackSlow, p.recoil, p.sw.tiltK, p.sw.rel, p.sw.spin, p.sw.k, p.sw.dir)} {p.sw.slot} {(p.sw.fin ? 1 : 0)}{(p.sw.fist ? 1 : 0)}",
                $"ws {nums(ws.combo, ws.comboT, ws.swingLock, ws.specialT, ws.barrage, ws.artT ?? -1, ws.zapT ?? -1, ws.burns.Count, ws.waves.Count, ws.bitT)} {(ws.fistSwing != null ? num(ws.fistSwing.swing.Value) : "-")}" };
            foreach (var w in ws.list) L.Add($"w {w.id} {nums(w.cd, w.kick, w.pump, w.swing ?? -1, w.trackYaw, w.trackT ?? -9, w.fireT ?? -9, w.ocT ?? -9, w.ang, w.echo, w.again)}");
            L.Add($"burn {sum(ws.burns, (q) => q.Key.i + q.Value.t + q.Value.dps + q.Value.tick)} en {sum(all, (e) => e.x + e.z + e.hp + e.kx + e.kz + e.stun)}");
            L.Add($"sh {shots.list.Count} {sum(shots.list, (s) => s.x + s.y * 2 + s.z * 3 + s.vx + s.vz + s.dmg + s.life + s.pierce)} es {shots.enemyList.Count} {sum(shots.enemyList, (s) => s.x + s.z * 2 + s.life)} {num(shots.danger)}");
            L.Add($"fld {shots.mines.Count} {sum(shots.mines, (q) => q.x + q.z * 2 + q.t + q.dmg)} {shots.discs.Count} {sum(shots.discs, (q) => q.x + q.z * 2 + q.t + q.dmg)} {shots.wells.Count} {sum(shots.wells, (q) => q.x + q.z * 2 + q.t + q.dps)} {shots.lobs.Count} {sum(shots.lobs, (q) => q.x + q.z * 2 + q.t + q.dmg)} {shots.harpoons.Count} {sum(shots.harpoons, (q) => q.x + q.z * 2 + q.t + q.dmg)} {shots.drills.Count} {sum(shots.drills, (q) => q.x + q.z * 2 + q.t + q.dmg)}");
            L.Add("mesh " + shots.shotMesh.values.concat([shots.harpoonMesh, shots.linkMesh, shots.drillMesh, shots.missileMesh, shots.enemyCore, shots.enemyShell, shots.enemyMesh, shots.enemyShadow, shots.mineMesh, shots.haloMesh, shots.discMesh, shots.wellMesh, shots.wellCore, shots.lobMesh, ws.sawMesh]).map(inst).join(" "));
            L.Add("beam " + shots.beams.map((b) => mesh(b.m) + " " + mesh(b.core)).join(" ") + " tur " + ws.turretBeams.map((b) => mesh(b.m) + " " + mesh(b.core)).join(" ")); L.Add("smear " + ws.smears.map((s) => mesh(s.m)).join(" ")); L.Add("bits " + ws.bits.map((b) => $"{mesh(b.mesh)} {num(b.cd)}").join(" "));
            L.Add("slot " + list.map((w) => { var s = p.mech.slotInfo[w.slot]; return s != null ? v3(s.inner.scale) + " " + v3(s.inner.rotation) : "-"; }).join(" "));
            L.Add($"fx {new[] { fx.sparks, fx.smoke, fx.trail, fx.px, fx.pxr }.map((k) => $"{k.list.Count} {sum(k.list, (q) => q.p.x + 2 * q.p.y + 3 * q.p.z + q.size + q.life)}").join(" ")} {fx.lights.Count} {fx.flashes.Count} {fx.shocks.Count} {fx.numbers.Count} {num(fx.trauma)}"); L.Add("rnd " + num(Math.random()));
            o[$"{name}.{f}"] = L.join(" ");
        }
    }
    static Stats S(params string[] sets) => new() { dmgMul = 1.1, rateMul = 1, rangeMul = 1, areaMul = 1, crit = 0.2, specialCd = 1.1, sets = [.. sets] };
    static WeaponInst W(string id, string slot, int level = 1, bool evo = false) => new() { id = id, slot = slot, level = level, evo = evo };

    [GoldenDump] static Obj<string> weapons()
    {
        var o = new Obj<string>();
        // ---- 도형과 순수 함수 ----
        foreach (var (k, f) in new (string, Func<Geometry>)[] { ("rodGeo", rodGeo), ("beamGeo", beamGeo), ("sawGeo", sawGeo), ("mineGeo", mineGeo), ("discGeo", discGeo), ("haloGeo", haloGeo), ("shellGeo", shellGeo) }) o[k] = geo(f());
        V3[] C = [[1, 1, 1], [1, 0.5, 0.12], [0.45, 0.68, 1]];
        foreach (var s in new[] { 0.05, 0.4, 1, 1.75 }) for (int i = 0; i < 3; i++) foreach (var t in new[] { 0.13, 0.3, 0.4 }) o[$"smearGeo.{str(s)}.{i}.{str(t)}"] = geo(smearGeo(s, C[i], t));
        o["smearGeo.cache"] = B(smearGeo(1.004, [1, 1, 1], 0.4) == smearGeo(1, [1, 1, 1], 0.4));
        foreach (var id in WEAPONS.keys)
        {
            foreach (var slot in new[] { "armR", "armL", "shR", "back", "hpL" }) o[$"isManual.{id}.{slot}"] = B(isManual(new WeaponInst { id = id, slot = slot })) + " " + slotArc(slot);
            foreach (var (lv, evo) in new[] { (1, false), (3, false), (5, false), (5, true) }) { if (evo && !EVOLUTIONS.has(id)) continue; var q = blank<WeaponSystem>(); q.list = [W(id, "armR", lv, evo)]; o[$"vk.{id}.{lv}.{B(evo)}"] = $"{num(q.vk(id))} {num(q.vk("nope"))} {num(q.vk(null))} {q.primaryKind} {q.specialName.Replace(' ', '_')} {B(q.isManualId(id))}"; }
        }
        // ---- 전장 ----
        var HOME = new Obj<string> { ["arm"] = "armR", ["shoulder"] = "shR", ["hip"] = "hpR", ["back"] = "back" };
        foreach (var id in WEAPONS.keys) foreach (var (lv, evo) in new[] { (1, false), (5, false), (5, true) }) { if (evo && !EVOLUTIONS.has(id)) continue; var st = S(); if (evo) { st.areaMul = 1.3; st.rangeMul = 1.2; st.rateMul = 1.4; } world(o, $"run.{id}.{lv}{(evo ? "e" : "")}", [W(id, HOME[WEAPONS[id].prefer], lv, evo)], st, new() { cut = lv == 5 }); }
        { world(o, "fist", [], null, new() { size = 1.3, level = 6 }); var st = S(); st.autoFire = true; world(o, "fist.auto", [], st, new() { auto = true }); }
        world(o, "saber.blade", [W("saber", "armR", 4), W("mg", "armL", 3)], S("blade"), new() { dash = true, mouse = true }); world(o, "saber.photon", [W("saber", "armR", 5, true)], S("blade"), new() { auto = true });
        world(o, "rail", [W("laser", "armR", 5), W("gauss", "shR", 5)], S("railgun"), new() { oc = true }); world(o, "art", [W("cannon", "shR", 5, true), W("missile", "shL", 4), W("mg", "armR", 2)], S("artillery"), new() { oc = true });
        { var st = S("hive"); st.pierce = 2; world(o, "hive", [W("funnel", "back", 4), W("mg", "armR", 5, true)], st, new() { cut = true, enemyShots = true }); }
        { var st = S("blade", "artillery"); st.transcend = true; world(o, "zap", [W("rod", "armR", 5, true), W("saw", "hpR", 5, true), W("turret", "back", 5, true)], st, new() { dash = true, enemyShots = true, hit = 0.5, size = 1.4 }); }
        world(o, "arms.off", [W("shotgun", "shR", 5), W("laser", "shL", 3), W("flamer", "back", 4), W("saber", "hpR", 2), W("rod", "hpL", 2)], S(), new() { oc = true, enemyShots = true });
        { var st = S(); st.autoFire = true; st.rateMul = 2; world(o, "auto", [W("flamer", "armR", 3), W("shotgun", "armL", 3), W("drill", "hpR", 5), W("harpoon", "shR", 4), W("frost", "back", 5), W("ricochet", "hpL", 5)], st, new() { auto = true, frames = 300 }); }
        // 빈 방 (포격 자리, 지뢰 수명), 오래 도는 중력 우물, 비트 줄이기
        { var st = S("artillery"); st.transcend = true; world(o, "empty", [W("mine", "hpR", 5), W("gauss", "shR", 1)], st, new() { n = 0, frames = 1000, mines = true }); } world(o, "well", [W("gravity", "back", 5), W("gravity", "shR", 5, true)], S(), new() { frames = 600 });
        world(o, "bits", [W("funnel", "back", 5), W("mg", "shR", 4), W("cluster", "shL", 5)], S(), new() { cut = true, fewer = true, n = 12 });
        return o;
    }
}
